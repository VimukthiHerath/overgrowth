using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
public sealed class LabHingedDoor : MonoBehaviour
{
    public float openAngle = 95f;
    public bool IsOpen { get; private set; }
    HingeJoint hinge;
    void Awake()
    {
        hinge = GetComponent<HingeJoint>();
        // A reusable prefab may be placed away from its authoring position.
        if (hinge.connectedBody == null)
        {
            hinge.autoConfigureConnectedAnchor = false;
            hinge.connectedAnchor = transform.TransformPoint(hinge.anchor);
        }
        Apply();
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
