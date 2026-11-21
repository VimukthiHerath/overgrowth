using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Player Spawn")]
    public Transform spawnPoint;

    [Header("Player Movement")]
    public float moveSpeed = 5f;
    public float jumpForce = 10f;

    [Header("Ground Check")]
    public Transform groundCheck;
    public float groundDistance = 0.4f;
    public LayerMask groundMask;

    const float BarricadePushSpeed = 1.8f;
    const float BarricadePushAcceleration = 16f;

    Rigidbody body;
    Vector2 moveInput;
    bool jumpRequested;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    void Start()
    {
        if (spawnPoint == null)
            spawnPoint = GameObject.Find("Markers/Spawns/PlayerSpawn")?.transform;

        if (spawnPoint == null)
        {
            Debug.LogError("Could not find Markers/Spawns/PlayerSpawn in the scene.", this);
            return;
        }

        RespawnAt(spawnPoint);
    }

    public void RespawnAt(Transform spawn)
    {
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = spawn.position;
        body.rotation = spawn.rotation;
        transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        jumpRequested = false;
    }

    void FixedUpdate()
    {
        Vector2 input = Vector2.ClampMagnitude(moveInput, 1f);
        Vector3 direction = transform.right * input.x + transform.forward * input.y;
        body.linearVelocity = new Vector3(direction.x * moveSpeed, body.linearVelocity.y, direction.z * moveSpeed);

        if (!jumpRequested)
            return;

        jumpRequested = false;
        if (body.linearVelocity.y <= 0.1f && HasGroundSupport())
            body.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
    }

    bool HasGroundSupport()
    {
        if (groundCheck == null)
            return false;

        const float probeRadius = 0.25f;
        const float probeClearance = 0.08f;
        Vector3 origin = groundCheck.position + Vector3.up * (probeRadius + probeClearance);
        int layers = groundMask.value | 1; // Include static floors on the Default layer.
        foreach (var hit in Physics.SphereCastAll(origin, probeRadius, Vector3.down,
                     groundDistance + probeClearance, layers, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody == null && hit.normal.y >= 0.55f)
                return true;
        }

        return false;
    }

    void OnCollisionStay(Collision collision)
    {
        Rigidbody obstacle = collision.rigidbody;
        if (obstacle == null || !obstacle.TryGetComponent<EnvironmentalProp>(out var prop) ||
            prop.canCarry || obstacle.isKinematic)
            return;

        Vector3 wish = transform.right * moveInput.x + transform.forward * moveInput.y;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(normal.y) > 0.45f)
                continue;

            Vector3 push = -Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            float input = Vector3.Dot(wish, push);
            if (input <= 0.1f)
                continue;

            float speed = Vector3.Dot(obstacle.linearVelocity, push);
            if (speed < BarricadePushSpeed)
                obstacle.AddForce(push * (BarricadePushAcceleration * Mathf.Clamp01(input)), ForceMode.Acceleration);
            return;
        }
    }

    void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    void OnJump()
    {
        if (isActiveAndEnabled)
            jumpRequested = true;
    }

    void OnDisable()
    {
        moveInput = Vector2.zero;
        jumpRequested = false;
    }
}
