using UnityEngine;

// Sounds for the things in the level: hinged doors creak and clunk when they open and shut, and loose props thud when
// they hit something. Added to every door and prop at scene load.
public sealed class DoorSound : MonoBehaviour
{
    LabHingedDoor door;
    bool wasOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        foreach (var d in Object.FindObjectsByType<LabHingedDoor>(FindObjectsInactive.Include))
            if (d.GetComponent<DoorSound>() == null) d.gameObject.AddComponent<DoorSound>();
        foreach (var p in Object.FindObjectsByType<EnvironmentalProp>(FindObjectsInactive.Include))
            if (p.GetComponent<PropImpactSound>() == null) p.gameObject.AddComponent<PropImpactSound>();
    }

    void Awake() { door = GetComponent<LabHingedDoor>(); wasOpen = door != null && door.IsOpen; }

    void Update()
    {
        if (door == null || door.IsOpen == wasOpen) return;
        wasOpen = door.IsOpen;
        GameAudio.PlayAt(wasOpen ? "doorOpen" : "doorClose", transform.position, 1f, 24f);
    }
}

public sealed class PropImpactSound : MonoBehaviour
{
    float nextAllowed;

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (speed < 2.2f || Time.time < nextAllowed) return;
        nextAllowed = Time.time + 0.2f;
        GameAudio.PlayAt("propThud", collision.GetContact(0).point, Mathf.Clamp01(speed / 8f) * 0.9f + 0.2f, 22f, Random.Range(0.85f, 1.1f));
    }
}
