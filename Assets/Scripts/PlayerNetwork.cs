using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Rigidbody))]
public class PlayerRB : NetworkBehaviour
{
    public float moveSpeed = 5f;
    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true; // don't topple
    }

    void FixedUpdate()
    {
        if (!IsOwner) return; // only handle input for our local player

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        if (h != 0 || v != 0)
        {
            Vector3 move = new Vector3(h, 0, v).normalized;
            Debug.Log($"Client {NetworkManager.Singleton.LocalClientId} sending move: {move}");
            MovePlayerServerRpc(move);
        }
    }

    [ServerRpc]
    void MovePlayerServerRpc(Vector3 moveDirection)
    {
        Debug.Log($"Server received move from Client {OwnerClientId}: {moveDirection}");
        Vector3 newPos = rb.position + transform.TransformDirection(moveDirection) * moveSpeed * Time.fixedDeltaTime;
        rb.MovePosition(newPos);

        // Notify all clients of the new position
        UpdatePositionClientRpc(newPos);
    }

    [ClientRpc]
    void UpdatePositionClientRpc(Vector3 newPosition)
    {
        if (!IsOwner) // non-owners update their view of this player
        {
            Debug.Log($"Client {NetworkManager.Singleton.LocalClientId} updating position to: {newPosition}");
            rb.MovePosition(newPosition);
        }
    }
}
