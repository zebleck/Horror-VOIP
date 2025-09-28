using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody))]
public class NetworkFPSController : NetworkBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 5f;
    public float runSpeed = 9f;
    public bool canRun = true;
    public KeyCode runKey = KeyCode.LeftShift;
    
    [Header("Look Settings")]
    public Transform cameraHolder;
    public float mouseSensitivity = 2f;
    public float lookSmoothness = 1.5f;
    public float maxLookAngle = 90f;
    
    [Header("Network Settings")]
    public float sendRate = 15f;
    public float interpolationRate = 0.1f;
    
    private Rigidbody rb;
    private Camera playerCamera;
    
    private NetworkVariable<Vector3> networkPosition = new NetworkVariable<Vector3>();
    private NetworkVariable<float> networkBodyRotationY = new NetworkVariable<float>();
    private NetworkVariable<float> networkHeadRotationX = new NetworkVariable<float>();
    private NetworkVariable<bool> networkIsRunning = new NetworkVariable<bool>();
    
    private Vector2 mouseLookVelocity;
    private Vector2 frameVelocity;
    private float lastSendTime;
    
    public List<System.Func<float>> speedOverrides = new List<System.Func<float>>();
    
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        
        if (cameraHolder == null)
        {
            cameraHolder = transform.Find("CameraHolder");
            if (cameraHolder == null)
            {
                GameObject camHolder = new GameObject("CameraHolder");
                camHolder.transform.parent = transform;
                camHolder.transform.localPosition = new Vector3(0, 1.6f, 0);
                cameraHolder = camHolder.transform;
            }
        }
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
            HandleMouseLook();
            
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
        }
    }
    
    void FixedUpdate()
    {
        if (IsOwner)
        {
            HandleMovement();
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
            lastSendTime = Time.time;
        }
    }
    
    void HandleMovement()
    {
        bool isRunning = canRun && Input.GetKey(runKey);
        
        float targetSpeed = isRunning ? runSpeed : walkSpeed;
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
            
            SendMovementServerRpc(rb.position, mouseLookVelocity.x, mouseLookVelocity.y, isRunning);
        }
        else if (Mathf.Abs(rb.velocity.x) > 0.01f || Mathf.Abs(rb.velocity.z) > 0.01f)
        {
            rb.velocity = new Vector3(0, rb.velocity.y, 0);
            SendMovementServerRpc(rb.position, mouseLookVelocity.x, mouseLookVelocity.y, isRunning);
        }
    }
    
    [ServerRpc]
    void SendMovementServerRpc(Vector3 position, float bodyRotY, float headRotX, bool isRunning)
    {
        networkPosition.Value = position;
        networkBodyRotationY.Value = bodyRotY;
        networkHeadRotationX.Value = headRotX;
        networkIsRunning.Value = isRunning;
    }
    
    [ServerRpc]
    void UpdatePlayerStateServerRpc(Vector3 position, float bodyRotY, float headRotX)
    {
        networkPosition.Value = position;
        networkBodyRotationY.Value = bodyRotY;
        networkHeadRotationX.Value = headRotX;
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
    
    public bool IsRunning()
    {
        return networkIsRunning.Value;
    }
    
    public bool IsMoving()
    {
        Vector3 horizontalVelocity = new Vector3(rb.velocity.x, 0, rb.velocity.z);
        return horizontalVelocity.magnitude > 0.1f;
    }
}