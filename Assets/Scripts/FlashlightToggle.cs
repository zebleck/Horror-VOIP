using UnityEngine;
using Unity.Netcode;

public class FlashlightToggle : NetworkBehaviour
{
    [Header("Flashlight Settings")]
    public KeyCode toggleKey = KeyCode.F;
    public Light flashlight;

    [Header("Audio Settings")]
    public AudioSource audioSource;
    public AudioClip toggleSound;

    private NetworkVariable<bool> isFlashlightOn = new NetworkVariable<bool>(true);

    void Awake()
    {
        if (flashlight == null)
        {
            flashlight = GetComponentInChildren<Light>();
        }
    }

    void Update()
    {
        if (IsOwner && Input.GetKeyDown(toggleKey))
        {
            ToggleFlashlightServerRpc();
        }

        if (flashlight != null)
        {
            flashlight.enabled = isFlashlightOn.Value;
        }
    }

    [ServerRpc]
    void ToggleFlashlightServerRpc()
    {
        isFlashlightOn.Value = !isFlashlightOn.Value;
        PlayToggleSoundClientRpc();
    }

    [ClientRpc]
    void PlayToggleSoundClientRpc()
    {
        if (toggleSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(toggleSound);
        }
    }
}