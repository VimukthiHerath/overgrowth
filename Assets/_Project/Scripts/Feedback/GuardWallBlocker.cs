using UnityEngine;

// The guard moves itself by setting its transform along a grid path, so nothing stops it clipping through wall corners.
// This keeps it solid: after every frame it checks whether the move would push the guard's body into level geometry, and
// if so slides it along the wall (or holds it) instead. It does not change the guard's decisions or path.
public sealed class GuardWallBlocker : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float radius = 0.3f;
    [SerializeField, Min(0.5f)] float height = 1.6f;
    [SerializeField, Min(0.01f)] float skin = 0.02f;

    Vector3 last;
    readonly RaycastHit[] hits = new RaycastHit[8];

    void OnEnable() => last = transform.position;

    void LateUpdate()
    {
        Vector3 now = transform.position;
        Vector3 delta = now - last;
        delta.y = 0f;
        if (delta.sqrMagnitude < 1e-8f || delta.sqrMagnitude > 25f) { last = now; return; }   // still, or a teleport

        if (!Blocked(last, delta))
        {
            last = now;
            return;
        }

        // Try sliding along each axis, longest first, then give up and stay.
        Vector3 xOnly = new Vector3(delta.x, 0f, 0f), zOnly = new Vector3(0f, 0f, delta.z);
        Vector3 first = Mathf.Abs(delta.x) >= Mathf.Abs(delta.z) ? xOnly : zOnly;
        Vector3 second = first == xOnly ? zOnly : xOnly;
        Vector3 chosen = Vector3.zero;
        if (first.sqrMagnitude > 0f && !Blocked(last, first)) chosen = first;
        else if (second.sqrMagnitude > 0f && !Blocked(last, second)) chosen = second;

        Vector3 corrected = last + chosen;
        corrected.y = now.y;
        transform.position = corrected;
        last = corrected;
    }

    // Things the guard walks 'through' rather than treating as walls: walkable surface, the player, and every other agent
    // (the medic, dogs, drones, other guards). Treating the medic as a wall made the guard and the medic block each other
    // head-on in a corridor, because the medic's own movement already refuses to walk into the guard.
    public static bool IgnoresCollider(Collider c)
    {
        if (c == null) return true;
        if (c.gameObject.layer == 6) return true;                                              // the Ground layer is walkable surface
        if (c.GetComponentInParent<Health>() != null) return true;                             // player, dogs, drones, guards
        if (c.GetComponentInParent<Overgrowth.Medic.MedicHealth>() != null) return true;       // the medic has his own health type
        if (c.GetComponentInParent<Overgrowth.Medic.MedicAgent>() != null) return true;
        return false;
    }

    // Would a body at `from` moving by `move` hit a wall, prop or door? Floors, agents and the player do not count.
    bool Blocked(Vector3 from, Vector3 move)
    {
        float distance = move.magnitude + skin;
        Vector3 bottom = from + Vector3.up * (radius + 0.25f);       // above the floor, so steps and ramps do not block
        Vector3 top = from + Vector3.up * Mathf.Max(radius + 0.3f, height - radius);
        int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, move.normalized, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i].collider;
            if (c == null || c.transform.IsChildOf(transform)) continue;
            if (IgnoresCollider(c)) continue;
            if (Mathf.Abs(hits[i].normal.y) > 0.7f) continue;           // floors and ceilings
            return true;
        }
        return false;
    }
}
