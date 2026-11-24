using UnityEngine;

public class SoundEmitter : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void OnClick()
    {
        SoundBusWithPosition.EmitSound(transform.position, 1.0f);
        Debug.Log("Player clicked! Emitted loud sound.");
    }
}
