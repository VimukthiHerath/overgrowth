using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
public sealed class PlayerInteraction : MonoBehaviour
{
    public Camera viewCamera;
    [Min(1f)] public float interactionDistance = 3f;
    [Min(1f)] public float carryDistance = 2.5f;
    public float throwSpeed = 10f;
    PhysicsProp held;
    PhysicsProp targetProp;
    PhysicsDoor targetDoor;
    bool savedGravity;
    float savedDamping;
    Vector3 previousPlayerPosition;
    string prompt;

    void Awake()
    {
        if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
        previousPlayerPosition = transform.position;
    }
    void Update()
    {
        targetProp = null; targetDoor = null; prompt = "";
        if (viewCamera == null) return;
        if (held != null) { prompt = "Hold E / gamepad north: release   |   Left click / gamepad west: throw"; return; }
        RaycastHit? nearest = null;
        foreach (var hit in Physics.RaycastAll(viewCamera.transform.position, viewCamera.transform.forward, interactionDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (!nearest.HasValue || hit.distance < nearest.Value.distance) nearest = hit;
        }
        if (!nearest.HasValue) return;
        targetDoor = nearest.Value.collider.GetComponentInParent<PhysicsDoor>();
        targetProp = nearest.Value.collider.GetComponentInParent<PhysicsProp>();
        if (targetDoor != null) prompt = "Hold E / gamepad north: " + (targetDoor.IsOpen ? "close" : "open") + " door";
        else if (targetProp != null) prompt = targetProp.canCarry ? "Hold E / gamepad north: pick up " + targetProp.displayName : "Walk into " + targetProp.displayName + " to push";
    }
    // Existing PlayerInput uses Send Messages; the action's Hold interaction performs once.
    public void OnInteract(InputValue value)
    {
        if (!value.isPressed || !isActiveAndEnabled) return;
        if (held != null) { Release(false); return; }
        // Refresh line of sight at the moment the hold action completes.
        Update();
        if (targetDoor != null) { targetDoor.Toggle(); return; }
        if (targetProp == null || !targetProp.canCarry || targetProp.Holder != null || targetProp.Body.isKinematic) return;
        held = targetProp;
        held.Holder = this;
        savedGravity = held.Body.useGravity;
        savedDamping = held.Body.linearDamping;
        held.Body.useGravity = false;
        held.Body.linearDamping = 4f;
    }
    public void OnAttack(InputValue value) { if (value.isPressed && held != null) Release(true); }
    void FixedUpdate()
    {
        bool teleported = Vector3.Distance(previousPlayerPosition, transform.position) > 3f;
        previousPlayerPosition = transform.position;
        if (held == null) return;
        if (teleported || viewCamera == null || Vector3.Distance(held.Body.position, viewCamera.transform.position) > 4f) { Release(false); return; }
        var body = held.Body;
        // A conservative enclosing sphere keeps the carry target away from walls.
        float radius = 0.05f;
        foreach (var col in held.GetComponentsInChildren<Collider>())
            if (!col.isTrigger) radius = Mathf.Max(radius, col.bounds.extents.magnitude);
        Vector3 origin = viewCamera.transform.position;
        Vector3 direction = viewCamera.transform.forward;
        float distance = carryDistance;
        foreach (var hit in Physics.SphereCastAll(origin, radius, direction, carryDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.attachedRigidbody == body) continue;
            distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.08f));
        }
        if (distance < radius + 0.6f) { Release(false); return; }
        Vector3 desiredVelocity = Vector3.ClampMagnitude((origin + direction * distance - body.worldCenterOfMass) * 10f, 6f);
        // Dynamic body: collisions remain enabled, including the player. No teleporting through walls.
        body.AddForce(Vector3.ClampMagnitude((desiredVelocity - body.linearVelocity) * 18f, 80f), ForceMode.Acceleration);
    }
    public void Release(bool throwing)
    {
        if (held == null) return;
        var prop = held; held = null; prop.Holder = null;
        var body = prop.Body;
        body.useGravity = savedGravity;
        body.linearDamping = savedDamping;
        body.linearVelocity = Vector3.zero;
        if (throwing && viewCamera != null) body.AddForce(viewCamera.transform.forward * throwSpeed, ForceMode.VelocityChange);
        body.WakeUp();
    }
    void OnDisable() { Release(false); }
    void OnApplicationFocus(bool focused) { if (!focused) Release(false); }
    void OnGUI()
    {
        if (viewCamera == null) return;
        GUI.Label(new Rect(Screen.width / 2f - 5, Screen.height / 2f - 12, 20, 25), "+");
        if (!string.IsNullOrEmpty(prompt)) GUI.Box(new Rect(Screen.width / 2f - 280, Screen.height * 0.75f, 560, 32), prompt);
    }
}
