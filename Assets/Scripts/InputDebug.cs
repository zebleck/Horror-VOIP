using UnityEngine;

public class InputDebug : MonoBehaviour
{
    void Update()
    {
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        if (h != 0 || v != 0)
            Debug.Log($"Input: H={h}, V={v}");
    }
}