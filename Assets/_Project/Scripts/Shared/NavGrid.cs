using System;
using UnityEngine;

/// <summary>A world-aligned, ground-based grid shared by navigation services.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class NavGrid : MonoBehaviour
{
    [Header("Area (centred on this object's X/Z position)")]
    [SerializeField, Range(1, 200)] private int width = 20;
    [SerializeField, Range(1, 200)] private int depth = 20;
    [SerializeField, Min(0.1f)] private float cellSize = 1f;

    [Header("Ground sampling")]
    [SerializeField] private LayerMask groundMask = 1 << 6;
    [SerializeField, Min(0.1f)] private float probeHeight = 10f;
    [SerializeField, Min(0.1f)] private float probeDepth = 20f;
    [SerializeField, Range(0f, 60f)] private float maxSlope = 45f;

    [Header("Obstacle clearance above the floor")]
    [Tooltip("If set, only colliders under this object count as obstacles. Keep moving agents outside it.")]
    [SerializeField] private Transform obstacleRoot;
    [SerializeField] private Transform[] ignoredRoots = Array.Empty<Transform>();
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField, Min(0.1f)] private float clearanceHeight = 2f;
    [Tooltip("Additional clearance on each side of a cell. Zero tests the cell's full footprint.")]
    [SerializeField, Min(0f)] private float clearanceMargin;

    [Header("Scene view display")]
    [SerializeField] private bool showGrid = true;

    [NonSerialized] private bool[] walkable;
    [NonSerialized] private float[] groundHeights;
    [NonSerialized] private bool needsRebuild = true;
    [NonSerialized] private Vector3 builtPosition;

    public int Width => width;
    public int Depth => depth;
    public float CellSize => cellSize;
    public int BuildVersion { get; private set; }
    public int WalkableCount { get; private set; }
    public int BlockedCount => width * depth - WalkableCount;
    public bool IsBuilt => walkable != null && !needsRebuild && builtPosition == transform.position;

    private Vector3 Origin => transform.position - new Vector3(width * cellSize / 2f, 0, depth * cellSize / 2f);

    private void OnEnable() => needsRebuild = true;

    private void OnValidate()
    {
        width = Mathf.Clamp(width, 1, 200);
        depth = Mathf.Clamp(depth, 1, 200);
        cellSize = Mathf.Max(0.1f, cellSize);
        probeHeight = Mathf.Max(0.1f, probeHeight);
        probeDepth = Mathf.Max(0.1f, probeDepth);
        clearanceHeight = Mathf.Max(0.1f, clearanceHeight);
        clearanceMargin = Mathf.Max(0, clearanceMargin);
        // Physics queries run later on the main thread, not inside OnValidate.
        needsRebuild = true;
    }

    private void Update()
    {
        if (!IsBuilt) Rebuild();
    }

    public void SetObstacleRoot(Transform root)
    {
        obstacleRoot = root;
        needsRebuild = true;
    }

    public void SetIgnoredRoots(params Transform[] roots)
    { ignoredRoots = roots ?? Array.Empty<Transform>(); needsRebuild = true; }

    public bool InBounds(Vector2Int cell) =>
        cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < depth;

    public bool Walkable(Vector2Int cell)
    {
        if (!InBounds(cell)) return false;
        if (!IsBuilt) Rebuild();
        return walkable[cell.y * width + cell.x];
    }

    // Deliberately does not clamp: positions outside the map must stay out of bounds.
    public Vector2Int ToCell(Vector3 world)
    {
        Vector3 local = world - Origin;
        return new Vector2Int(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
    }

    // Returns the cell centre at floor height. The movement system adds the drone's hover offset.
    public Vector3 ToWorld(Vector2Int cell)
    {
        if (!InBounds(cell)) throw new ArgumentOutOfRangeException(nameof(cell));
        if (!IsBuilt) Rebuild();
        Vector3 centre = CellCentre(cell);
        centre.y = groundHeights[cell.y * width + cell.x];
        return centre;
    }

    [ContextMenu("Rebuild Grid")]
    public void Rebuild()
    {
        Physics.SyncTransforms();
        int count = width * depth;
        walkable = new bool[count];
        groundHeights = new float[count];
        WalkableCount = 0;
        builtPosition = transform.position;
        needsRebuild = false;

        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            int index = z * width + x;
            Vector3 centre = CellCentre(new Vector2Int(x, z));
            groundHeights[index] = transform.position.y;
            if (!Physics.Raycast(centre + Vector3.up * probeHeight, Vector3.down, out RaycastHit hit,
                    probeHeight + probeDepth, groundMask, QueryTriggerInteraction.Ignore)) continue;

            groundHeights[index] = hit.point.y;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;

            float halfWidth = cellSize * 0.5f + clearanceMargin - 0.005f;
            Vector3 halfExtents = new Vector3(halfWidth, clearanceHeight * 0.5f, halfWidth);
            Vector3 volumeCentre = new Vector3(centre.x, hit.point.y + 0.05f + halfExtents.y, centre.z);
            Collider[] overlaps = Physics.OverlapBox(volumeCentre, halfExtents, Quaternion.identity,
                obstacleMask.value & ~groundMask.value, QueryTriggerInteraction.Ignore);

            bool blocked = false;
            foreach (Collider collider in overlaps)
            {
                if (obstacleRoot != null && !collider.transform.IsChildOf(obstacleRoot)) continue;
                bool ignored = false;
                foreach (Transform root in ignoredRoots)
                    if (root != null && (collider.transform == root || collider.transform.IsChildOf(root)))
                    { ignored = true; break; }
                if (ignored) continue;
                blocked = true;
                break;
            }
            walkable[index] = !blocked;
            if (!blocked) WalkableCount++;
        }
        BuildVersion++;
    }

    private Vector3 CellCentre(Vector2Int cell) => Origin +
        new Vector3((cell.x + 0.5f) * cellSize, 0, (cell.y + 0.5f) * cellSize);

    private void OnDrawGizmos()
    {
        if (!showGrid || !IsBuilt) return;
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            int index = z * width + x;
            Vector3 centre = CellCentre(new Vector2Int(x, z));
            centre.y = groundHeights[index] + 0.04f;
            Gizmos.color = walkable[index] ? new Color(0.15f, 0.9f, 0.3f, 0.65f) : new Color(1, 0.2f, 0.15f, 0.8f);
            Gizmos.DrawWireCube(centre, new Vector3(cellSize * 0.95f, 0.02f, cellSize * 0.95f));
        }
    }
}
