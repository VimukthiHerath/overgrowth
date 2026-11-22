using UnityEngine;
using UnityEngine.InputSystem;


public class PlayerLook : MonoBehaviour
{
    public float mouseSensitivity = 5f;
    public Transform cam;
    
    private float xRotation = 0f;
    private Vector2 lookInput;
    float recoil;

    public void KickRecoil(float degrees) => recoil = Mathf.Min(recoil + degrees, 10f);

    public void ResetAim()
    {
        recoil = 0f;
        xRotation = 0f;
        cam.localRotation = Quaternion.identity;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Update is called once per frame
    void Update()
    {
        handleMouseLook();
        
    }

    public void OnLook(InputValue value)
    {
        lookInput = value.Get<Vector2>();
    }


    void handleMouseLook()
    {
        float mouseX = lookInput.x * mouseSensitivity * Time.deltaTime;
        float mouseY = lookInput.y * mouseSensitivity * Time.deltaTime;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);
        cam.localRotation = Quaternion.Euler(Mathf.Clamp(xRotation - recoil, -90f, 90f), 0f, 0f);
        recoil = Mathf.MoveTowards(recoil, 0f, 12f * Time.deltaTime);
        transform.Rotate(Vector3.up * mouseX);
    }
}
