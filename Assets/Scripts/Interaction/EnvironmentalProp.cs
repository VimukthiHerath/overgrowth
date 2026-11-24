using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class EnvironmentalProp : MonoBehaviour
{
    public bool canCarry = true;
    public string displayName = "prop";
    public Rigidbody Body { get; private set; }
    public PlayerInteraction Holder { get; set; }
    void Awake() { Body = GetComponent<Rigidbody>(); }
    void OnDisable() { if (Holder != null) Holder.Release(false); }
}
