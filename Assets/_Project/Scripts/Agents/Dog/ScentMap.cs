using UnityEngine;
using UnityEngine.AI;

// Unity wrapper around ScentGrid. Samples the NavMesh to find walkable cells, reads Flooded-tagged
// colliders as scent-wiping water, lays the player's trail, decays it, and draws a debug heat-map.
[DisallowMultipleComponent]
public sealed class ScentMap : MonoBehaviour
{
    [Header("Area (this object's position is the centre; Y is the floor level of the dogs)")]
    [SerializeField, Range(4, 200)] int width = 60;
    [SerializeField, Range(4, 200)] int depth = 60;
    [SerializeField, Min(0.25f)] float cellSize = 1f;
    [SerializeField, Min(0.1f)] float floorTolerance = 1.5f;

    [Header("Scent")]
    [SerializeField, Min(0.5f)] float halfLife = 8f;
    [SerializeField, Min(0.05f)] float depositInterval = 0.25f;
    [SerializeField, Min(0f)] float floodWashSeconds = 4f;
    [SerializeField] string floodedTag = "Flooded";

    [Header("Debug")]
    [SerializeField] bool showHeatMap = true;

    ScentGrid grid;
    Transform player;
    float nextDeposit;
    float lastDecay;
    Collider[] water = System.Array.Empty<Collider>();
    // Cells under water, worked out once when the grid is built. Water does not move, so there is no need to
    // test every cell against every water collider each frame.
    readonly System.Collections.Generic.List<Vector2Int> waterCells = new System.Collections.Generic.List<Vector2Int>();
    float nextDecay;
    const float DecayStep = 0.1f;

    public ScentGrid Grid => grid;
    public float CellSize => cellSize;
    public bool IsReady => grid != null;

    Vector3 Origin => transform.position - new Vector3(width * cellSize * 0.5f, 0f, depth * cellSize * 0.5f);

    // Awake, so the grid exists before any DogBody.Start asks for it.
    void Awake() => Rebuild();

    void Start()
    {
        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;
    }

    [ContextMenu("Rebuild Scent Grid")]
    public void Rebuild()
    {
        grid = new ScentGrid(width, depth);
        int walkableCount = 0;
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            Vector3 c = CellCentre(x, z);
            if (NavMesh.SamplePosition(c, out NavMeshHit hit, floorTolerance, NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.x - c.x) <= cellSize * 0.5f &&
                Mathf.Abs(hit.position.z - c.z) <= cellSize * 0.5f)
            {
                grid.SetWalkable(x, z, true);
                walkableCount++;
            }
        }

        var found = new System.Collections.Generic.List<Collider>();
        foreach (GameObject go in GameObject.FindGameObjectsWithTag(floodedTag))
            foreach (Collider col in go.GetComponentsInChildren<Collider>())
                found.Add(col);
        water = found.ToArray();

        waterCells.Clear();
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
            if (grid.IsWalkable(x, z) && IsWaterAt(CellCentre(x, z)))
                waterCells.Add(new Vector2Int(x, z));

        lastDecay = Time.time;
        Debug.Log($"ScentMap: {walkableCount} walkable cells of {width * depth}, {water.Length} flooded colliders covering {waterCells.Count} cells.", this);
    }

    Vector3 CellCentre(int x, int z) => Origin + new Vector3((x + 0.5f) * cellSize, 0f, (z + 0.5f) * cellSize);

    public Vector2Int ToCell(Vector3 world)
    {
        Vector3 l = world - Origin;
        return new Vector2Int(Mathf.FloorToInt(l.x / cellSize), Mathf.FloorToInt(l.z / cellSize));
    }

    public Vector3 ToWorld(Vector2Int cell)
    {
        Vector3 c = CellCentre(cell.x, cell.y);
        c.y = transform.position.y;
        return c;
    }

    // True when the point is inside any flooded collider (checked on the horizontal plane).
    public bool IsWaterAt(Vector3 world)
    {
        foreach (Collider col in water)
        {
            if (col == null) continue;
            Bounds b = col.bounds;
            if (world.x >= b.min.x && world.x <= b.max.x && world.z >= b.min.z && world.z <= b.max.z)
                return true;
        }
        return false;
    }

    void Update()
    {
        if (grid == null) return;
        float now = Time.time;

        // Keep every cell under water washed out (precomputed list, so this is a handful of cells).
        foreach (Vector2Int c in waterCells)
            grid.SetFlooded(c.x, c.y, now + floodWashSeconds);

        if (player != null && now >= nextDeposit)
        {
            nextDeposit = now + depositInterval;
            Vector2Int c = ToCell(player.position);
            // Only lay scent when the player is on the dogs' floor, not on a level above or below it.
            if (Mathf.Abs(player.position.y - transform.position.y) <= 2.5f)
                grid.Deposit(c.x, c.y, now);
        }

        // Decay in 0.1 s steps rather than every frame: the field has 7000 cells and fading needs no finer timing.
        if (now >= nextDecay)
        {
            nextDecay = now + DecayStep;
            grid.Decay(now - lastDecay, halfLife, now);
            lastDecay = now;
        }
    }

    void OnDrawGizmos()
    {
        if (!showHeatMap || grid == null) return;
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            if (!grid.IsWalkable(x, z)) continue;
            Vector3 c = ToWorld(new Vector2Int(x, z)) + Vector3.up * 0.08f;
            float s = grid.Get(x, z);
            if (grid.IsFlooded(x, z, Time.time))
                Gizmos.color = new Color(0.2f, 0.5f, 1f, 0.5f);
            else if (s > 0f)
                Gizmos.color = new Color(1f, 0.3f + 0.7f * (1f - s), 0.05f, 0.35f + 0.5f * s);
            else
                continue;
            Gizmos.DrawCube(c, new Vector3(cellSize * 0.9f, 0.03f, cellSize * 0.9f));
        }
    }
}
