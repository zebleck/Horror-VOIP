using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationController : NetworkBehaviour
{
    [Header("Animation Settings")]
    public bool smoothTransitions = true;
    public float transitionSpeed = 5f;

    [Header("Visibility Settings")]
    public bool hideModelForOwner = true;

    private Animator animator;
    public NetworkFPSControllerAdvanced fpsController;

    private NetworkVariable<bool> networkIsMoving = new NetworkVariable<bool>();
    private NetworkVariable<bool> networkIsRunning = new NetworkVariable<bool>();
    private NetworkVariable<bool> networkIsCrouching = new NetworkVariable<bool>();
    private NetworkVariable<bool> networkIsGrounded = new NetworkVariable<bool>();
    private NetworkVariable<float> networkSpeed = new NetworkVariable<float>();

    private bool wasMoving;
    private bool wasRunning;
    private bool wasCrouching;
    private bool wasGrounded;
    private float wasSpeed;

    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int JumpTriggerHash = Animator.StringToHash("Jump");
    private static readonly int LandTriggerHash = Animator.StringToHash("Land");
    private static readonly int CrouchStartHash = Animator.StringToHash("CrouchStart");
    private static readonly int CrouchEndHash = Animator.StringToHash("CrouchEnd");

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (fpsController != null)
        {
            fpsController.OnJumped += HandleJump;
            fpsController.OnLanded += HandleLand;
            fpsController.OnCrouchStart += HandleCrouchStart;
            fpsController.OnCrouchEnd += HandleCrouchEnd;
        }

        if (hideModelForOwner && IsOwner)
        {
            SetModelVisibility(false);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (fpsController != null)
        {
            fpsController.OnJumped -= HandleJump;
            fpsController.OnLanded -= HandleLand;
            fpsController.OnCrouchStart -= HandleCrouchStart;
            fpsController.OnCrouchEnd -= HandleCrouchEnd;
        }

        base.OnNetworkDespawn();
    }

    void Update()
    {
        if (animator == null) return;

        if (IsOwner && fpsController != null)
        {
            UpdateOwnerAnimations();
        }
        else
        {
            UpdateRemoteAnimations();
        }
    }

    void UpdateOwnerAnimations()
    {
        bool isMoving = fpsController.IsMoving();
        bool isRunning = fpsController.IsRunning();
        bool isCrouching = fpsController.IsCrouching();
        bool isGrounded = fpsController.IsGrounded();
        float currentSpeed = GetCurrentSpeed();

        if (isMoving != wasMoving)
        {
            animator.SetBool(IsMovingHash, isMoving);
            UpdateAnimationStateServerRpc(isMoving, isRunning, isCrouching, isGrounded, currentSpeed);
            wasMoving = isMoving;
        }

        if (isRunning != wasRunning)
        {
            animator.SetBool(IsRunningHash, isRunning);
            UpdateAnimationStateServerRpc(isMoving, isRunning, isCrouching, isGrounded, currentSpeed);
            wasRunning = isRunning;
        }

        if (isCrouching != wasCrouching)
        {
            animator.SetBool(IsCrouchingHash, isCrouching);
            UpdateAnimationStateServerRpc(isMoving, isRunning, isCrouching, isGrounded, currentSpeed);
            wasCrouching = isCrouching;
        }

        if (isGrounded != wasGrounded)
        {
            animator.SetBool(IsGroundedHash, isGrounded);
            UpdateAnimationStateServerRpc(isMoving, isRunning, isCrouching, isGrounded, currentSpeed);
            wasGrounded = isGrounded;
        }

        if (Mathf.Abs(currentSpeed - wasSpeed) > 0.1f)
        {
            UpdateAnimationStateServerRpc(isMoving, isRunning, isCrouching, isGrounded, currentSpeed);
            wasSpeed = currentSpeed;
        }

        float targetSpeed = currentSpeed;
        if (smoothTransitions)
        {
            float animSpeed = animator.GetFloat(SpeedHash);
            float newSpeed = Mathf.Lerp(animSpeed, targetSpeed, Time.deltaTime * transitionSpeed);
            animator.SetFloat(SpeedHash, newSpeed);
        }
        else
        {
            animator.SetFloat(SpeedHash, targetSpeed);
        }
    }

    void UpdateRemoteAnimations()
    {
        bool isMoving = networkIsMoving.Value;
        bool isRunning = networkIsRunning.Value;
        bool isCrouching = networkIsCrouching.Value;
        bool isGrounded = networkIsGrounded.Value;
        float currentSpeed = networkSpeed.Value;

        if (isMoving != wasMoving)
        {
            animator.SetBool(IsMovingHash, isMoving);
            wasMoving = isMoving;
        }

        if (isRunning != wasRunning)
        {
            animator.SetBool(IsRunningHash, isRunning);
            wasRunning = isRunning;
        }

        if (isCrouching != wasCrouching)
        {
            animator.SetBool(IsCrouchingHash, isCrouching);
            wasCrouching = isCrouching;
        }

        if (isGrounded != wasGrounded)
        {
            animator.SetBool(IsGroundedHash, isGrounded);
            wasGrounded = isGrounded;
        }

        if (smoothTransitions)
        {
            float animSpeed = animator.GetFloat(SpeedHash);
            float newSpeed = Mathf.Lerp(animSpeed, currentSpeed, Time.deltaTime * transitionSpeed);
            animator.SetFloat(SpeedHash, newSpeed);
        }
        else
        {
            animator.SetFloat(SpeedHash, currentSpeed);
        }
    }


    float GetCurrentSpeed()
    {
        if (!fpsController.IsMoving()) return 0f;

        if (fpsController.IsCrouching()) return fpsController.crouchSpeed;
        if (fpsController.IsRunning()) return fpsController.runSpeed;
        return fpsController.walkSpeed;
    }

    void HandleJump()
    {
        if (animator != null)
        {
            animator.SetTrigger(JumpTriggerHash);
            if (IsOwner)
            {
                TriggerAnimationServerRpc("Jump");
            }
        }
    }

    void HandleLand()
    {
        if (animator != null)
        {
            animator.SetTrigger(LandTriggerHash);
            if (IsOwner)
            {
                TriggerAnimationServerRpc("Land");
            }
        }
    }

    void HandleCrouchStart()
    {
        if (animator != null)
        {
            animator.SetTrigger(CrouchStartHash);
            if (IsOwner)
            {
                TriggerAnimationServerRpc("CrouchStart");
            }
        }
    }

    void HandleCrouchEnd()
    {
        if (animator != null)
        {
            animator.SetTrigger(CrouchEndHash);
            if (IsOwner)
            {
                TriggerAnimationServerRpc("CrouchEnd");
            }
        }
    }

    [ServerRpc]
    void UpdateAnimationStateServerRpc(bool isMoving, bool isRunning, bool isCrouching, bool isGrounded, float speed)
    {
        networkIsMoving.Value = isMoving;
        networkIsRunning.Value = isRunning;
        networkIsCrouching.Value = isCrouching;
        networkIsGrounded.Value = isGrounded;
        networkSpeed.Value = speed;
    }

    [ServerRpc]
    void TriggerAnimationServerRpc(string triggerName)
    {
        TriggerAnimationClientRpc(triggerName);
    }

    [ClientRpc]
    void TriggerAnimationClientRpc(string triggerName)
    {
        if (!IsOwner && animator != null)
        {
            int triggerHash = Animator.StringToHash(triggerName);
            animator.SetTrigger(triggerHash);
        }
    }

    void SetModelVisibility(bool visible)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in renderers)
        {
            renderer.enabled = visible;
        }

        SkinnedMeshRenderer[] skinnedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer renderer in skinnedRenderers)
        {
            renderer.enabled = visible;
        }
    }

    public void ToggleModelVisibility()
    {
        if (IsOwner)
        {
            bool currentlyVisible = GetComponentInChildren<Renderer>()?.enabled ?? true;
            SetModelVisibility(!currentlyVisible);
        }
    }

    public void SetAnimationParameter(string parameterName, bool value)
    {
        if (animator != null)
        {
            animator.SetBool(parameterName, value);
        }
    }

    public void SetAnimationParameter(string parameterName, float value)
    {
        if (animator != null)
        {
            animator.SetFloat(parameterName, value);
        }
    }

    public void SetAnimationParameter(string parameterName, int value)
    {
        if (animator != null)
        {
            animator.SetInteger(parameterName, value);
        }
    }

    public void TriggerAnimation(string triggerName)
    {
        if (animator != null)
        {
            animator.SetTrigger(triggerName);
        }
    }
}