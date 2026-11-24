using UnityEngine;
using UnityEngine.AI;
using Overgrowth.Medic;

[RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
public sealed class LabHingedDoor : MonoBehaviour, IMedicDoor
{
    public float openAngle = 95f;
    public bool IsOpen { get; private set; }
    HingeJoint hinge;
    public Vector3 DoorwayCenter { get; private set; }
    public Vector3 DoorwayNormal { get; private set; }
    public float SwingReach { get; private set; }
    void Awake()
    {
        hinge = GetComponent<HingeJoint>();
        // A reusable prefab may be placed away from its authoring position.
        if (hinge.connectedBody == null)
        {
            hinge.autoConfigureConnectedAnchor = false;
            hinge.connectedAnchor = transform.TransformPoint(hinge.anchor);
        }
        DoorwayCenter = transform.position;
        DoorwayNormal = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        RegisterNavigationObstacle();
        Apply();
    }

    void RegisterNavigationObstacle()
    {
        if (!TryGetComponent<BoxCollider>(out var leaf))
            return;

        if (!TryGetComponent<NavMeshObstacle>(out var obstacle))
            obstacle = gameObject.AddComponent<NavMeshObstacle>();

        // The leaf is intentionally excluded from the bake. Carve its live
        // position so a commanded but obstructed door still blocks navigation.
        Vector3 arm = leaf.center - hinge.anchor;
        float reachX = (Mathf.Abs(arm.x) + leaf.size.x * .5f) * Mathf.Abs(transform.lossyScale.x);
        float reachZ = (Mathf.Abs(arm.z) + leaf.size.z * .5f) * Mathf.Abs(transform.lossyScale.z);
        SwingReach = new Vector2(reachX, reachZ).magnitude;

        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = leaf.center;
        obstacle.size = leaf.size;
        obstacle.carvingMoveThreshold = 0.05f;
        obstacle.carveOnlyStationary = false;
        obstacle.carving = true;
    }

    void OnEnable() => MedicDoorways.Register(this);
    void OnDisable() => MedicDoorways.Unregister(this);

    public void RequestOpen()
    {
        if (!IsOpen)
            Toggle();
    }

    public void Toggle() { IsOpen = !IsOpen; Apply(); }
    void Apply()
    {
        var spring = hinge.spring;
        spring.spring = 90f;
        spring.damper = 25f;
        spring.targetPosition = IsOpen ? openAngle : 0f;
        hinge.spring = spring;
        hinge.useSpring = true;
        GetComponent<Rigidbody>().WakeUp();
    }
}
