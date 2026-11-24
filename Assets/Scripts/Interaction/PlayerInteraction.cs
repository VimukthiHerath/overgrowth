using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
public sealed class PlayerInteraction : MonoBehaviour
{
    public Camera viewCamera;
    [Min(1f)] public float interactionDistance = 3f;
    [Min(1f)] public float carryDistance = 2.5f;
    public float throwSpeed = 10f;
    EnvironmentalProp held;
    public bool IsCarrying => held != null;
    EnvironmentalProp targetProp;
    LabHingedDoor targetDoor;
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
        targetDoor = nearest.Value.collider.GetComponentInParent<LabHingedDoor>();
        targetProp = nearest.Value.collider.GetComponentInParent<EnvironmentalProp>();
        if (targetDoor != null) prompt = "Hold E / gamepad north: " + (targetDoor.IsOpen ? "close" : "open") + " door";
        else if (targetProp != null) prompt = targetProp.canCarry ? "Hold E / gamepad north: pick up " + targetProp.displayName : "Walk into " + targetProp.displayName + " to push";
    }
    // Existing PlayerInput uses Send Messages; the action's Hold interaction performs once.
    public void OnInteract()
    {
        if (!isActiveAndEnabled) return;
        if (held != null) { Release(false); return; }
        // Refresh line of sight at the moment the hold action completes.
        Update();
        if (targetDoor != null) { targetDoor.Toggle(); return; }
        if (targetProp == null || !targetProp.isActiveAndEnabled || !targetProp.canCarry ||
            targetProp.Holder != null || targetProp.Body == null || targetProp.Body.isKinematic) return;
        held = targetProp;
        held.Holder = this;
        savedGravity = held.Body.useGravity;
        savedDamping = held.Body.linearDamping;
        held.Body.useGravity = false;
        held.Body.linearDamping = 4f;
    }
    public bool TryThrowHeld()
    {
        if (!isActiveAndEnabled || held == null)
            return false;

        Release(true);
        return true;
    }
    void FixedUpdate()
    {
        bool teleported = Vector3.Distance(previousPlayerPosition, transform.position) > 3f;
        previousPlayerPosition = transform.position;
        if (held == null) return;
        if (teleported || viewCamera == null)
        {
            Release(false);
            return;
        }

        Rigidbody body = held.Body;
        // Give the crate extra clearance above the slope ahead. A collision
        // pauses the crate's travel without ending the hold.
        Vector3 target = viewCamera.transform.position + transform.forward * carryDistance + Vector3.up * 0.35f;
        Vector3 travel = target - body.worldCenterOfMass;
        Vector3 clearTravel = LimitCarryTravel(body, travel);

        // If a low obstacle is in the way, lift before pulling forward. This
        // lets crates leave the foot of a ramp without sweeping through it.
        if (travel.y > 0.1f && clearTravel.sqrMagnitude < travel.sqrMagnitude * 0.25f)
            clearTravel = LimitCarryTravel(body, Vector3.up * travel.y);

        // Track faster than walking speed so the body can catch up after a step.
        Vector3 desiredVelocity = Vector3.ClampMagnitude(clearTravel * 12f, 10f);
        Vector3 acceleration = (desiredVelocity - body.linearVelocity) * 22f;
        body.AddForce(Vector3.ClampMagnitude(acceleration, 120f), ForceMode.Acceleration);
    }

    static Vector3 LimitCarryTravel(Rigidbody body, Vector3 travel)
    {
        float distance = travel.magnitude;
        if (distance < 0.001f)
            return Vector3.zero;

        Vector3 direction = travel / distance;
        // Sweep the actual rigidbody collider from its current position. Rails
        // and steps outside the crate's path no longer veto the entire carry.
        if (body.SweepTest(direction, out RaycastHit hit, distance, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(0f, hit.distance - 0.03f);

        return direction * distance;
    }

    public void Release(bool throwing)
    {
        if (held == null) return;
        var prop = held; held = null; prop.Holder = null;
        var body = prop.Body;
        body.useGravity = savedGravity;
        body.linearDamping = savedDamping;
        body.linearVelocity = Vector3.zero;
        if (throwing && viewCamera != null &&
            (body.worldCenterOfMass - viewCamera.transform.position).sqrMagnitude <= 25f)
        {
            body.AddForce(viewCamera.transform.forward * throwSpeed, ForceMode.VelocityChange);
        }
        body.WakeUp();
    }
    void OnDisable() { Release(false); }
    void OnGUI()
    {
        if (viewCamera == null) return;
        if (!TryGetComponent<PlayerCombat>(out var combat) || !combat.isActiveAndEnabled)
            GUI.Label(new Rect(Screen.width / 2f - 5, Screen.height / 2f - 12, 20, 25), "+");
        if (!string.IsNullOrEmpty(prompt)) GUI.Box(new Rect(Screen.width / 2f - 280, Screen.height * 0.75f, 560, 32), prompt);
    }
}
