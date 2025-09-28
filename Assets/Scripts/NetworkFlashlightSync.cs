using UnityEngine;
using Unity.Netcode;

public class NetworkFlashlightSync : NetworkBehaviour
{
    [Header("Flashlight Settings")]
    public Transform flashlightTransform;
    public bool syncRotation = true;
    public bool syncActiveState = true;
    
    private NetworkFPSControllerAdvanced controller;
    private Light flashlightLight;
    
    private NetworkVariable<bool> networkFlashlightActive = new NetworkVariable<bool>();
    private NetworkVariable<Quaternion> networkFlashlightRotation = new NetworkVariable<Quaternion>();
    
    void Awake()
    {
        controller = GetComponentInParent<NetworkFPSControllerAdvanced>();
        
        if (flashlightTransform == null)
        {
            flashlightTransform = transform;
        }
        
        flashlightLight = flashlightTransform.GetComponentInChildren<Light>();
    }
    
    void Update()
    {
        if (IsOwner)
        {
            // Handle flashlight toggle
            if (Input.GetKeyDown(KeyCode.F) && flashlightLight != null)
            {
                bool newState = !flashlightLight.enabled;
                flashlightLight.enabled = newState;
                UpdateFlashlightStateServerRpc(newState);
            }
            
            // Sync rotation - combine body Y rotation and head X rotation
            if (syncRotation && controller != null)
            {
                // Get the world rotation of the flashlight (body + head rotation combined)
                Quaternion worldRotation = flashlightTransform.rotation;
                UpdateFlashlightRotationServerRpc(worldRotation);
            }
        }
        else
        {
            // Apply synced rotation for remote players
            if (syncRotation)
            {
                flashlightTransform.rotation = Quaternion.Lerp(
                    flashlightTransform.rotation, 
                    networkFlashlightRotation.Value, 
                    Time.deltaTime * 10f
                );
            }
            
            // Apply synced active state
            if (syncActiveState && flashlightLight != null)
            {
                flashlightLight.enabled = networkFlashlightActive.Value;
            }
        }
    }
    
    [ServerRpc]
    void UpdateFlashlightStateServerRpc(bool isActive)
    {
        networkFlashlightActive.Value = isActive;
    }
    
    [ServerRpc]
    void UpdateFlashlightRotationServerRpc(Quaternion rotation)
    {
        networkFlashlightRotation.Value = rotation;
    }
}