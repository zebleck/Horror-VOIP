using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using System.Threading.Tasks;

public class RelayQuickstart : MonoBehaviour
{
    [SerializeField] private UnityTransport transport;

    async void Awake()
    {
        await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Debug.Log("Signed in anonymously.");
        }

#if UNITY_EDITOR
        // If running in the editor, automatically start as host
        StartHost();
#endif
    }

    public async void StartHost()
    {
        Allocation alloc = await RelayService.Instance.CreateAllocationAsync(7);
        string joinCode = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
        Debug.Log($"JOIN CODE: {joinCode}");

        var data = new RelayServerData(alloc, "dtls");
        transport.SetRelayServerData(data);
        NetworkManager.Singleton.StartHost();
    }

    public async void StartClient(string joinCode)
    {
        JoinAllocation joinAlloc = await RelayService.Instance.JoinAllocationAsync(joinCode);
        var data = new RelayServerData(joinAlloc, "dtls");
        transport.SetRelayServerData(data);
        NetworkManager.Singleton.StartClient();
    }
}
