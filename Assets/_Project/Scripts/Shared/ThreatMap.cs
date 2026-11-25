using System;
using UnityEngine;

/// <summary>Samples visibility and player-facing threat at drone height above each ground cell.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class ThreatMap : MonoBehaviour
{
    [SerializeField] private NavGrid grid;
    [Tooltip("Use the player/camera transform during integration. The sandbox uses the orange reference capsule.")]
    [SerializeField] private Transform observer;
    [SerializeField] private Transform obstacleRoot;
    [SerializeField] private Transform[] ignoredRoots = Array.Empty<Transform>();
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private float eyeOffset = 0.7f;
    [SerializeField, Min(0)] private float droneHeight = 3.5f;
    [SerializeField, Min(0.1f)] private float range = 30;
    [SerializeField, Range(1, 179)] private float fieldOfView = 90;
    [SerializeField, Min(0.1f)] private float refreshInterval = 0.5f;
    [SerializeField] private bool showOverlay = true;

    [NonSerialized] private bool[] visible, threatened;
    [NonSerialized] private RaycastHit[] hits = new RaycastHit[16];
    [NonSerialized] private int gridVersion = -1;
    [NonSerialized] private double nextRefresh;
    [NonSerialized] private Vector3 sampledPosition;
    [NonSerialized] private Quaternion sampledRotation;
    [NonSerialized] private bool dirty = true;
    private Func<Vector3, Vector3> flightPointSampler;
    public void SetFlightPointSampler(Func<Vector3, Vector3> sampler)
    {
        flightPointSampler = sampler;
        dirty = true;
    }

    public int Version { get; private set; }
    public int VisibleCount { get; private set; }
    public int ThreatCount { get; private set; }
    public Transform Observer => observer;
    public float DroneHeight => droneHeight;
    public bool IsReady => grid != null && observer != null && grid.IsBuilt && visible != null &&
        visible.Length == grid.Width * grid.Depth && gridVersion == grid.BuildVersion && !dirty;

    public void Configure(NavGrid map, Transform player, Transform obstacles)
    {
        grid = map;
        observer = player;
        obstacleRoot = obstacles;
        RefreshMap();
    }

    public void SetIgnoredRoots(params Transform[] roots)
    { ignoredRoots=roots??Array.Empty<Transform>(); dirty=true; }

    private void OnEnable() => dirty = true;
    private void OnValidate()
    {
        range = Mathf.Max(0.1f, range);
        droneHeight = Mathf.Max(0, droneHeight);
        fieldOfView = Mathf.Clamp(fieldOfView, 1, 179);
        refreshInterval = Mathf.Max(0.1f, refreshInterval);
        dirty = true;
    }

    private void Update()
    {
        if (grid == null || observer == null) return;
        bool editMoved = !Application.isPlaying &&
            (sampledPosition != observer.position || sampledRotation != observer.rotation);
        if (!IsReady || editMoved || Time.realtimeSinceStartupAsDouble >= nextRefresh) RefreshMap();
    }

    public float Visible(Vector2Int cell) => IsReady && grid.InBounds(cell) && visible[cell.y * grid.Width + cell.x] ? 1 : 0;
    public float Threat(Vector2Int cell) => IsReady && grid.InBounds(cell) && threatened[cell.y * grid.Width + cell.x] ? 1 : 0;

    public bool CanSeePlayerFrom(Vector3 position, float sightRange)
    {
        if (observer == null) return false;
        Vector3 eyes = observer.position + Vector3.up * eyeOffset;
        Vector3 delta = position - eyes;
        float distance = delta.magnitude;
        return distance <= sightRange && (distance <= 0.001f || !HasOccluder(eyes, delta / distance, distance, ObserverBody()));
    }

    [ContextMenu("Refresh Threat Map")]
    public void RefreshMap()
    {
        if (grid == null || observer == null)
        {
            visible = threatened = null;
            VisibleCount = ThreatCount = 0;
            dirty = true;
            return;
        }
        if (!grid.IsBuilt) grid.Rebuild();
        Physics.SyncTransforms();
        int count = grid.Width * grid.Depth;
        if (visible == null || visible.Length != count)
        {
            visible = new bool[count];
            threatened = new bool[count];
        }
        if (hits == null) hits = new RaycastHit[16];
        Array.Clear(visible, 0, count);
        Array.Clear(threatened, 0, count);
        VisibleCount = ThreatCount = 0;
        Vector3 eyes = observer.position + Vector3.up * eyeOffset;
        Vector3 forward = observer.forward;
        Transform body = ObserverBody();
        float cosHalfAngle = Mathf.Cos(fieldOfView * 0.5f * Mathf.Deg2Rad);

        for (int z = 0; z < grid.Depth; z++)
        for (int x = 0; x < grid.Width; x++)
        {
            var cell = new Vector2Int(x, z);
            if (!grid.Walkable(cell)) continue;
            Vector3 ground = grid.ToWorld(cell);
            Vector3 flightPoint = flightPointSampler == null ? ground + Vector3.up * droneHeight : flightPointSampler(ground);
            Vector3 delta = flightPoint - eyes;
            float distance = delta.magnitude;
            if (distance > range) continue;
            Vector3 direction = distance > 0.001f ? delta / distance : forward;
            if (HasOccluder(eyes, direction, distance, body)) continue;
            int index = z * grid.Width + x;
            visible[index] = true;
            VisibleCount++;
            threatened[index] = Vector3.Dot(forward, direction) >= cosHalfAngle;
            if (threatened[index]) ThreatCount++;
        }
        sampledPosition = observer.position;
        sampledRotation = observer.rotation;
        gridVersion = grid.BuildVersion;
        nextRefresh = Time.realtimeSinceStartupAsDouble + refreshInterval;
        dirty = false;
        Version++;
    }

    private Transform ObserverBody()
    {
        // The scene root can also own walls and floors. Exclude only the
        // player body (or the observer object in a standalone test).
        return observer.GetComponentInParent<Rigidbody>() is Rigidbody body ? body.transform : observer;
    }

    private bool HasOccluder(Vector3 eyes, Vector3 direction, float distance, Transform observerBody)
    {
        if (distance <= 0.001f) return false;
        int count = Physics.RaycastNonAlloc(eyes, direction, hits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
        // A full buffer is not guaranteed to contain the nearest hits. Never silently miss a wall.
        RaycastHit[] candidates = hits;
        if (count == hits.Length)
        {
            candidates = Physics.RaycastAll(eyes, direction, distance, obstacleMask, QueryTriggerInteraction.Ignore);
            count = candidates.Length;
        }
        for (int i = 0; i < count; i++)
        {
            Transform hit = candidates[i].transform;
            if (hit.IsChildOf(observerBody)) continue;
            bool ignored=false;
            foreach(Transform root in ignoredRoots)
                if(root!=null&&(hit==root||hit.IsChildOf(root))){ignored=true;break;}
            if(ignored)continue;
            if (obstacleRoot == null || hit.IsChildOf(obstacleRoot)) return true;
        }
        return false;
    }

    private void OnDrawGizmos()
    {
        if (!showOverlay || !IsReady) return;
        for (int z = 0; z < grid.Depth; z++)
        for (int x = 0; x < grid.Width; x++)
        {
            int index = z * grid.Width + x;
            if (!visible[index]) continue;
            Gizmos.color = threatened[index] ? new Color(1, 0.35f, 0.05f, 0.45f) : new Color(0, 0.7f, 1, 0.2f);
            Gizmos.DrawCube(grid.ToWorld(new Vector2Int(x, z)) + Vector3.up * 0.065f,
                new Vector3(grid.CellSize * 0.8f, 0.015f, grid.CellSize * 0.8f));
        }
        Vector3 origin = observer.position + Vector3.up * 0.05f;
        Gizmos.color = new Color(1, 0.35f, 0.05f);
        Vector3 forward = Vector3.ProjectOnPlane(observer.forward, Vector3.up).normalized;
        Gizmos.DrawLine(origin, origin + forward * 3);
        Gizmos.DrawLine(origin, origin + Quaternion.AngleAxis(-fieldOfView / 2, Vector3.up) * forward * 4);
        Gizmos.DrawLine(origin, origin + Quaternion.AngleAxis(fieldOfView / 2, Vector3.up) * forward * 4);
    }
}
