using UnityEngine;
using Unity.Netcode;

[DefaultExecutionOrder(100)] // Runs after Animator
public class HeadLookController : NetworkBehaviour
{
    [Header("Head Tracking Settings")]
    public Transform headBone;
    public Transform neckBone; // Optional neck bone
    public NetworkFPSControllerAdvanced fpsController;

    [Header("Rotation Limits")]
    public float maxHeadAngleX = 60f; // Up/Down
    public float maxHeadAngleY = 45f; // Left/Right
    public float maxNeckAngleX = 30f; // Neck pitch (if using neck)
    public float maxNeckAngleY = 20f; // Neck yaw (if using neck)

    [Header("Smoothing")]
    public float headSmoothing = 15f;
    public bool enableHeadTracking = true;

    private Quaternion originalHeadRotation;
    private Quaternion originalNeckRotation;
    private Vector2 currentLookRotation;
    private Vector2 targetLookRotation;

    void Start()
    {
        if (headBone != null)
            originalHeadRotation = headBone.localRotation;

        if (neckBone != null)
            originalNeckRotation = neckBone.localRotation;

        if (fpsController == null)
            fpsController = GetComponent<NetworkFPSControllerAdvanced>();
    }

    void LateUpdate()
    {
        if (!enableHeadTracking || headBone == null || fpsController == null) return;

        // This runs AFTER the Animator has finished
        ApplyHeadRotation();
    }

    void ApplyHeadRotation()
    {
        if (IsOwner)
        {
            // Get mouse look from FPS controller
            float mouseX = fpsController.mouseSensitivity * Input.GetAxis("Mouse X");
            float mouseY = fpsController.mouseSensitivity * Input.GetAxis("Mouse Y");

            targetLookRotation.y += mouseY;  // Only track vertical (pitch)
            targetLookRotation.y = Mathf.Clamp(targetLookRotation.y, -maxHeadAngleX, maxHeadAngleX);

            // Smooth the rotation
            currentLookRotation.y = Mathf.Lerp(currentLookRotation.y, targetLookRotation.y, Time.deltaTime * headSmoothing);

            // Apply rotation to neck first (if available)
            if (neckBone != null)
            {
                float neckPitch = Mathf.Clamp(currentLookRotation.y * 0.5f, -maxNeckAngleX, maxNeckAngleX);

                neckBone.localRotation = originalNeckRotation * Quaternion.Euler(neckPitch, 0, 0);

                // Rest goes to head
                float headPitch = Mathf.Clamp(currentLookRotation.y * 0.5f, -maxHeadAngleX, maxHeadAngleX);

                headBone.localRotation = originalHeadRotation * Quaternion.Euler(headPitch, 0, 0);
            }
            else
            {
                // All rotation goes to head
                float headPitch = Mathf.Clamp(currentLookRotation.y, -maxHeadAngleX, maxHeadAngleX);

                headBone.localRotation = originalHeadRotation * Quaternion.Euler(headPitch, 0, 0);
            }

            // Send to network
            if (IsServer)
            {
                UpdateHeadRotationClientRpc(currentLookRotation);
            }
            else
            {
                UpdateHeadRotationServerRpc(currentLookRotation);
            }
        }
        else
        {
            // Apply networked rotation for remote players
            ApplyNetworkedRotation();
        }
    }

    void ApplyNetworkedRotation()
    {
        // This will be populated from network
        if (neckBone != null)
        {
            float neckPitch = Mathf.Clamp(currentLookRotation.y * 0.5f, -maxNeckAngleX, maxNeckAngleX);

            neckBone.localRotation = originalNeckRotation * Quaternion.Euler(neckPitch, 0, 0);

            float headPitch = Mathf.Clamp(currentLookRotation.y * 0.5f, -maxHeadAngleX, maxHeadAngleX);

            headBone.localRotation = originalHeadRotation * Quaternion.Euler(headPitch, 0, 0);
        }
        else
        {
            float headPitch = Mathf.Clamp(currentLookRotation.y, -maxHeadAngleX, maxHeadAngleX);

            headBone.localRotation = originalHeadRotation * Quaternion.Euler(headPitch, 0, 0);
        }
    }

    [ServerRpc]
    void UpdateHeadRotationServerRpc(Vector2 rotation)
    {
        currentLookRotation = rotation;
        UpdateHeadRotationClientRpc(rotation);
    }

    [ClientRpc]
    void UpdateHeadRotationClientRpc(Vector2 rotation)
    {
        if (!IsOwner)
        {
            currentLookRotation = Vector2.Lerp(currentLookRotation, rotation, Time.deltaTime * headSmoothing);
        }
    }

    public void ResetHeadRotation()
    {
        if (headBone != null)
            headBone.localRotation = originalHeadRotation;

        if (neckBone != null)
            neckBone.localRotation = originalNeckRotation;

        currentLookRotation = Vector2.zero;
        targetLookRotation = Vector2.zero;
    }

    void OnDisable()
    {
        ResetHeadRotation();
    }
}