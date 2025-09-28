using UnityEngine;
using UnityEngine.UI;

public class JoinButton : MonoBehaviour
{
    [SerializeField] private RelayQuickstart relayQuickstart;
    [SerializeField] private InputField joinCodeInputField;
    [SerializeField] private Button joinButton;

    void Awake()
    {
        if (joinButton != null)
        {
            joinButton.onClick.AddListener(OnJoinButtonClicked);
        }
    }

    private void OnJoinButtonClicked()
    {
        if (relayQuickstart != null && joinCodeInputField != null)
        {
            string joinCode = joinCodeInputField.text.Trim();
            if (!string.IsNullOrEmpty(joinCode))
            {
                relayQuickstart.StartClient(joinCode);
            }
            else
            {
                Debug.LogWarning("Join code is empty.");
            }
        }
        else
        {
            Debug.LogWarning("RelayQuickstart or InputField not assigned.");
        }
    }
}
