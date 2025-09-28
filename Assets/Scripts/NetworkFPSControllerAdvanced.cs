using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class NetworkFPSControllerAdvanced : NetworkBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 5f;
    public float runSpeed = 9f;
    public float crouchSpeed = 2f;
    public bool canRun = true;
    public KeyCode runKey = KeyCode.LeftShift;
    
    [Header("Jump Settings")]
    public float jumpStrength = 2f;
    public bool requireGroundedToJump = true;
    public LayerMask groundLayers = -1;
    public float groundCheckDistance = 0.1f;
    
    [Header("Crouch Settings")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public float crouchHeadPosition = 1f;
    public float standingHeadPosition = 1.6f;
    public float crouchTransitionSpeed = 10f;
    
    [Header("Look Settings")]
    public Transform cameraHolder;
    public float mouseSensitivity = 2f;
    public float lookSmoothness = 1.5f;
    public float maxLookAngle = 90f;

    [Header("Head Tracking")]
    public Transform headBone;
    public bool enableHeadTracking = true;
    public float headTrackingSmoothing = 5f;
    public float maxHeadAngleX = 60f;
    public float maxHeadAngleY = 45f;
    
    [Header("Network Settings")]
    public float sendRate = 15f;
    public float interpolationRate = 0.1f;
    
    private Rigidbody rb;
    private CapsuleCollider capsuleCollider;
    private Camera playerCamera;
    
    private NetworkVariable<Vector3> networkPosition = new NetworkVariable<Vector3>();
    private NetworkVariable<float> networkBodyRotationY = new NetworkVariable<float>();
    private NetworkVariable<float> networkHeadRotationX = new NetworkVariable<float>();
    private NetworkVariable<bool> networkIsRunning = new NetworkVariable<bool>();
    private NetworkVariable<bool> networkIsCrouching = new NetworkVariable<bool>();
    private NetworkVariable<bool> networkIsGrounded = new NetworkVariable<bool>();
    private NetworkVariable<Vector2> networkHeadRotation = new NetworkVariable<Vector2>();
    
    private Vector2 mouseLookVelocity;
    private Vector2 frameVelocity;
    private float lastSendTime;
    
    private bool isGrounded;
    private bool isCrouching;
    private bool isRunning;
    private float defaultColliderHeight;
    private float defaultColliderCenter;
    private float currentHeadPosition;
    
    public List<System.Func<float>> speedOverrides = new List<System.Func<float>>();
    
    public event System.Action OnJumped;
    public event System.Action OnCrouchStart, OnCrouchEnd;
    public event System.Action OnLanded;
    
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        
        capsuleCollider = GetComponent<CapsuleCollider>();
        defaultColliderHeight = capsuleCollider.height;
        defaultColliderCenter = capsuleCollider.center.y;
        
        if (cameraHolder == null)
        {
            cameraHolder = transform.Find("CameraHolder");
            if (cameraHolder == null)
            {
                GameObject camHolder = new GameObject("CameraHolder");
                camHolder.transform.parent = transform;
                camHolder.transform.localPosition = new Vector3(0, standingHeadPosition, 0);
                cameraHolder = camHolder.transform;
            }
        }
        
        currentHeadPosition = standingHeadPosition;
    }
    
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        if (IsOwner)
        {
            playerCamera = cameraHolder.GetComponentInChildren<Camera>();
            if (playerCamera == null)
            {
                GameObject camObj = new GameObject("PlayerCamera");
                camObj.transform.parent = cameraHolder;
                camObj.transform.localPosition = Vector3.zero;
                camObj.transform.localRotation = Quaternion.identity;
                playerCamera = camObj.AddComponent<Camera>();
                playerCamera.tag = "MainCamera";
                
                AudioListener audioListener = camObj.AddComponent<AudioListener>();
            }
            
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Camera remoteCam = cameraHolder.GetComponentInChildren<Camera>();
            if (remoteCam != null)
            {
                remoteCam.enabled = false;
            }
            
            AudioListener remoteListener = cameraHolder.GetComponentInChildren<AudioListener>();
            if (remoteListener != null)
            {
                remoteListener.enabled = false;
            }
        }
        
        networkPosition.Value = transform.position;
        networkBodyRotationY.Value = transform.eulerAngles.y;
        networkHeadRotationX.Value = 0f;
    }
    
    void Update()
    {
        if (IsOwner)
        {
            CheckGrounded();
            HandleMouseLook();
            HandleCrouch();
            HandleJump();
            
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? 
                    CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = !Cursor.visible;
            }
        }
        else
        {
            InterpolatePosition();
            InterpolateRotation();
            ApplyRemoteCrouch();
        }

        UpdateCameraHeight();
    }
    
    void FixedUpdate()
    {
        if (IsOwner)
        {
            HandleMovement();
        }
    }

    void LateUpdate()
    {
        if (IsOwner)
        {
            UpdateHeadRotation();
        }
        else
        {
            UpdateRemoteHeadRotation();
        }
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (!enableHeadTracking || headBone == null) return;

        Animator animator = GetComponent<Animator>();
        if (animator == null) return;

        if (IsOwner)
        {
            Vector3 lookDirection = new Vector3(
                Mathf.Clamp(mouseLookVelocity.x * 0.3f, -maxHeadAngleY, maxHeadAngleY),
                -Mathf.Clamp(mouseLookVelocity.y, -maxHeadAngleX, maxHeadAngleX),
                1f
            ).normalized;

            Vector3 lookAtPosition = headBone.position + transform.TransformDirection(lookDirection) * 2f;

            animator.SetLookAtWeight(1f, 0.6f, 1f, 1f, 0.8f);
            animator.SetLookAtPosition(lookAtPosition);
        }
        else
        {
            Vector2 remoteHeadRot = networkHeadRotation.Value;
            Vector3 lookDirection = new Vector3(
                Mathf.Clamp(remoteHeadRot.x * 0.3f, -maxHeadAngleY, maxHeadAngleY),
                -Mathf.Clamp(remoteHeadRot.y, -maxHeadAngleX, maxHeadAngleX),
                1f
            ).normalized;

            Vector3 lookAtPosition = headBone.position + transform.TransformDirection(lookDirection) * 2f;

            animator.SetLookAtWeight(1f, 0.6f, 1f, 1f, 0.8f);
            animator.SetLookAtPosition(lookAtPosition);
        }
    }
    
    void CheckGrounded()
    {
        Vector3 origin = transform.position + Vector3.up * 0.1f;
        bool wasGrounded = isGrounded;
        isGrounded = Physics.Raycast(origin, Vector3.down, groundCheckDistance + 0.1f, groundLayers);
        
        if (!wasGrounded && isGrounded)
        {
            OnLanded?.Invoke();
        }
        
        if (wasGrounded != isGrounded)
        {
            UpdateGroundedStateServerRpc(isGrounded);
        }
    }
    
    void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        
        Vector2 mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        Vector2 rawFrameVelocity = Vector2.Scale(mouseDelta, Vector2.one * mouseSensitivity);
        frameVelocity = Vector2.Lerp(frameVelocity, rawFrameVelocity, 1f / lookSmoothness);
        mouseLookVelocity += frameVelocity;
        mouseLookVelocity.y = Mathf.Clamp(mouseLookVelocity.y, -maxLookAngle, maxLookAngle);
        
        transform.localRotation = Quaternion.AngleAxis(mouseLookVelocity.x, Vector3.up);
        cameraHolder.localRotation = Quaternion.AngleAxis(-mouseLookVelocity.y, Vector3.right);
        
        if (Time.time - lastSendTime > 1f / sendRate)
        {
            UpdatePlayerStateServerRpc(transform.position, mouseLookVelocity.x, mouseLookVelocity.y);
            if (enableHeadTracking && headBone != null)
            {
                UpdateHeadRotationServerRpc(new Vector2(mouseLookVelocity.x, mouseLookVelocity.y));
            }
            lastSendTime = Time.time;
        }
    }
    
    void HandleCrouch()
    {
        bool shouldCrouch = Input.GetKey(crouchKey);
        
        if (shouldCrouch != isCrouching)
        {
            isCrouching = shouldCrouch;
            UpdateCrouchStateServerRpc(isCrouching);
            
            if (isCrouching)
            {
                OnCrouchStart?.Invoke();
                SetCrouchCollider(true);
            }
            else
            {
                if (CanStandUp())
                {
                    OnCrouchEnd?.Invoke();
                    SetCrouchCollider(false);
                }
                else
                {
                    isCrouching = true;
                }
            }
        }
    }
    
    bool CanStandUp()
    {
        float checkHeight = defaultColliderHeight - capsuleCollider.height;
        Vector3 checkOrigin = transform.position + Vector3.up * capsuleCollider.height;
        return !Physics.SphereCast(checkOrigin, capsuleCollider.radius, Vector3.up, out RaycastHit hit, checkHeight, groundLayers);
    }
    
    void SetCrouchCollider(bool crouched)
    {
        if (crouched)
        {
            capsuleCollider.height = defaultColliderHeight * 0.5f;
            capsuleCollider.center = new Vector3(0, capsuleCollider.height * 0.5f, 0);
        }
        else
        {
            capsuleCollider.height = defaultColliderHeight;
            capsuleCollider.center = new Vector3(0, defaultColliderCenter, 0);
        }
    }
    
    void UpdateCameraHeight()
    {
        float targetHeight = isCrouching || networkIsCrouching.Value ? crouchHeadPosition : standingHeadPosition;
        currentHeadPosition = Mathf.Lerp(currentHeadPosition, targetHeight, Time.deltaTime * crouchTransitionSpeed);
        
        Vector3 camPos = cameraHolder.localPosition;
        camPos.y = currentHeadPosition;
        cameraHolder.localPosition = camPos;
    }
    
    void HandleJump()
    {
        if (Input.GetButtonDown("Jump") && (!requireGroundedToJump || isGrounded) && !isCrouching)
        {
            PerformJumpServerRpc();
        }
    }
    
    void HandleMovement()
    {
        isRunning = canRun && Input.GetKey(runKey) && !isCrouching;
        
        float targetSpeed = isCrouching ? crouchSpeed : (isRunning ? runSpeed : walkSpeed);
        if (speedOverrides.Count > 0)
        {
            targetSpeed = speedOverrides[speedOverrides.Count - 1]();
        }
        
        Vector2 input = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        
        if (input.magnitude > 0.01f)
        {
            Vector3 moveDirection = transform.TransformDirection(new Vector3(input.x, 0, input.y)).normalized;
            Vector3 targetVelocity = moveDirection * targetSpeed;
            targetVelocity.y = rb.velocity.y;
            
            rb.velocity = targetVelocity;
            
            SendMovementServerRpc(rb.position, mouseLookVelocity.x, mouseLookVelocity.y, isRunning, isCrouching);
        }
        else if (Mathf.Abs(rb.velocity.x) > 0.01f || Mathf.Abs(rb.velocity.z) > 0.01f)
        {
            rb.velocity = new Vector3(0, rb.velocity.y, 0);
            SendMovementServerRpc(rb.position, mouseLookVelocity.x, mouseLookVelocity.y, isRunning, isCrouching);
        }
    }
    
    [ServerRpc]
    void SendMovementServerRpc(Vector3 position, float bodyRotY, float headRotX, bool running, bool crouching)
    {
        networkPosition.Value = position;
        networkBodyRotationY.Value = bodyRotY;
        networkHeadRotationX.Value = headRotX;
        networkIsRunning.Value = running;
        networkIsCrouching.Value = crouching;
    }
    
    [ServerRpc]
    void UpdatePlayerStateServerRpc(Vector3 position, float bodyRotY, float headRotX)
    {
        networkPosition.Value = position;
        networkBodyRotationY.Value = bodyRotY;
        networkHeadRotationX.Value = headRotX;
    }
    
    [ServerRpc]
    void UpdateCrouchStateServerRpc(bool crouching)
    {
        networkIsCrouching.Value = crouching;
        UpdateCrouchStateClientRpc(crouching);
    }
    
    [ClientRpc]
    void UpdateCrouchStateClientRpc(bool crouching)
    {
        if (!IsOwner)
        {
            SetCrouchCollider(crouching);
        }
    }
    
    [ServerRpc]
    void UpdateGroundedStateServerRpc(bool grounded)
    {
        networkIsGrounded.Value = grounded;
    }
    
    [ServerRpc]
    void PerformJumpServerRpc()
    {
        if (!requireGroundedToJump || networkIsGrounded.Value)
        {
            PerformJumpClientRpc();
        }
    }
    
    [ClientRpc]
    void PerformJumpClientRpc()
    {
        rb.AddForce(Vector3.up * 100 * jumpStrength);
        OnJumped?.Invoke();
    }
    
    void InterpolatePosition()
    {
        if (Vector3.Distance(transform.position, networkPosition.Value) > 0.01f)
        {
            transform.position = Vector3.Lerp(transform.position, networkPosition.Value, interpolationRate);
        }
    }
    
    void InterpolateRotation()
    {
        Quaternion targetBodyRotation = Quaternion.AngleAxis(networkBodyRotationY.Value, Vector3.up);
        transform.rotation = Quaternion.Lerp(transform.rotation, targetBodyRotation, interpolationRate * 2f);
        
        Quaternion targetHeadRotation = Quaternion.AngleAxis(-networkHeadRotationX.Value, Vector3.right);
        cameraHolder.localRotation = Quaternion.Lerp(cameraHolder.localRotation, targetHeadRotation, interpolationRate * 2f);
    }
    
    void ApplyRemoteCrouch()
    {
        if (networkIsCrouching.Value != isCrouching)
        {
            isCrouching = networkIsCrouching.Value;
            SetCrouchCollider(isCrouching);
        }
    }

    void UpdateHeadRotation()
    {
        if (!enableHeadTracking || headBone == null) return;
    }

    System.Collections.IEnumerator ForceHeadRotationNextFrame(Quaternion targetRotation)
    {
        yield return new WaitForEndOfFrame();
        if (headBone != null)
        {
            headBone.localRotation = Quaternion.Slerp(headBone.localRotation, targetRotation, 0.8f);
        }
    }

    void UpdateRemoteHeadRotation()
    {
        if (!enableHeadTracking || headBone == null) return;

        Vector2 remoteHeadRot = networkHeadRotation.Value;
        Vector3 targetHeadRotation = new Vector3(
            -Mathf.Clamp(remoteHeadRot.y, -maxHeadAngleX, maxHeadAngleX),
            Mathf.Clamp(remoteHeadRot.x * 0.3f, -maxHeadAngleY, maxHeadAngleY),
            0f
        );

        headBone.localRotation = Quaternion.Lerp(
            headBone.localRotation,
            Quaternion.Euler(targetHeadRotation),
            Time.deltaTime * headTrackingSmoothing
        );
    }

    [ServerRpc]
    void UpdateHeadRotationServerRpc(Vector2 headRotation)
    {
        networkHeadRotation.Value = headRotation;
    }

    public bool IsRunning() => networkIsRunning.Value;
    public bool IsCrouching() => networkIsCrouching.Value;
    public bool IsGrounded() => networkIsGrounded.Value;
    
    public bool IsMoving()
    {
        Vector3 horizontalVelocity = new Vector3(rb.velocity.x, 0, rb.velocity.z);
        return horizontalVelocity.magnitude > 0.1f;
    }
    
    void OnDrawGizmosSelected()
    {
        if (rb != null)
        {
            Vector3 origin = transform.position + Vector3.up * 0.1f;
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Gizmos.DrawLine(origin, origin + Vector3.down * (groundCheckDistance + 0.1f));
        }
    }
}