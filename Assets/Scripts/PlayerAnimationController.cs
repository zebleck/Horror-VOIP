using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationController : NetworkBehaviour
{
    [Header("Animation Settings")]
    public bool smoothTransitions = true;
    public float transitionSpeed = 5f;

    private Animator animator;
    public NetworkFPSControllerAdvanced fpsController;

    private bool wasMoving;
    private bool wasRunning;
    private bool wasCrouching;
    private bool wasGrounded;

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
        if (animator == null || fpsController == null) return;

        UpdateMovementAnimations();
        UpdateStateAnimations();
    }

    void UpdateMovementAnimations()
    {
        bool isMoving = fpsController.IsMoving();
        bool isRunning = fpsController.IsRunning();
        bool isCrouching = fpsController.IsCrouching();
        bool isGrounded = fpsController.IsGrounded();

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

        float targetSpeed = GetCurrentSpeed();
        if (smoothTransitions)
        {
            float currentSpeed = animator.GetFloat(SpeedHash);
            float newSpeed = Mathf.Lerp(currentSpeed, targetSpeed, Time.deltaTime * transitionSpeed);
            animator.SetFloat(SpeedHash, newSpeed);
        }
        else
        {
            animator.SetFloat(SpeedHash, targetSpeed);
        }
    }

    void UpdateStateAnimations()
    {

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
        }
    }

    void HandleLand()
    {
        if (animator != null)
        {
            animator.SetTrigger(LandTriggerHash);
        }
    }

    void HandleCrouchStart()
    {
        if (animator != null)
        {
            animator.SetTrigger(CrouchStartHash);
        }
    }

    void HandleCrouchEnd()
    {
        if (animator != null)
        {
            animator.SetTrigger(CrouchEndHash);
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