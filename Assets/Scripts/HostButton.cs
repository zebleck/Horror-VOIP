using UnityEngine;
using UnityEngine.UI;
using System.Threading.Tasks;

public class HostButton : MonoBehaviour
{
    [SerializeField] private RelayQuickstart relayQuickstart;
    [SerializeField] private Button hostButton;
    [SerializeField] private Text joinCodeText;

    private void Awake()
    {
        if (hostButton != null)
        {
            hostButton.onClick.AddListener(OnHostButtonClicked);
        }
    }

    private async void OnHostButtonClicked()
    {
        if (relayQuickstart != null)
        {
            string joinCode = await StartHostAndGetJoinCode();
            if (joinCodeText != null)
            {
                joinCodeText.text = $"Join Code: {joinCode}";
            }
        }
        else
        {
            Debug.LogWarning("RelayQuickstart not assigned.");
        }
    }

    private async Task<string> StartHostAndGetJoinCode()
    {
        // Replicating logic from RelayQuickstart.StartHost, but capturing the join code
        var alloc = await Unity.Services.Relay.RelayService.Instance.CreateAllocationAsync(7);
        string joinCode = await Unity.Services.Relay.RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
        Debug.Log($"JOIN CODE: {joinCode}");

        var data = new Unity.Networking.Transport.Relay.RelayServerData(alloc, "dtls");
        relayQuickstart.GetComponent<Unity.Netcode.Transports.UTP.UnityTransport>().SetRelayServerData(data);
        Unity.Netcode.NetworkManager.Singleton.StartHost();

        return joinCode;
    }
}
