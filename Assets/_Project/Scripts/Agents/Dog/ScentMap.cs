using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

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
    [Tooltip("Heights the trail can run over: the dogs' floor (-0.95), the ground floor (0.1), the labs (4.6) and two steps between them so the ramps are covered. A cell is walkable if the NavMesh has a surface within floorTolerance of any of them.")]
    [SerializeField] float[] floorHeights = { -0.95f, 0.1f, 1.6f, 3.1f, 4.6f };

    [Header("Scent")]
    [SerializeField, Min(0.5f)] float halfLife = 8f;
    [SerializeField, Min(0.05f)] float depositInterval = 0.25f;
    [SerializeField, Min(0f)] float floodWashSeconds = 4f;
    [SerializeField] string floodedTag = "Flooded";

    [Header("Debug")]
    [SerializeField] bool showHeatMap = true;

    ScentGrid grid;
    // The floor height each cell sits at. Set from the NavMesh when the grid is built and updated whenever the player
    // lays scent there, so a dog is sent to the right floor when the trail climbs a ramp or crosses under a catwalk.
    float[] cellY;
    Transform player;
    float nextDeposit;
    float lastDecay;
    Collider[] water = System.Array.Empty<Collider>();
    // Cells under water, worked out once when the grid is built. Water does not move, so there is no need to
    // test every cell against every water collider each frame.
    readonly System.Collections.Generic.List<Vector2Int> waterCells = new System.Collections.Generic.List<Vector2Int>();
    float nextDecay;
    const float DecayStep = 0.1f;

    // Demo switch (press N): dogs ignore their eyes and follow only the scent, so the trail, the water and the
    // search behaviour can be shown without the dog simply chasing the player on sight.
    public static bool NoseOnly { get; private set; }

    public ScentGrid Grid => grid;
    public float CellSize => cellSize;
    public bool IsReady => grid != null;

    Vector3 Origin => transform.position - new Vector3(width * cellSize * 0.5f, 0f, depth * cellSize * 0.5f);

    // Awake, so the grid exists before any DogBody.Start asks for it.
    void Awake()
    {
        NoseOnly = false;   // every play session starts with normal senses
        Rebuild();
    }

    void Start()
    {
        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;
    }

    [ContextMenu("Rebuild Scent Grid")]
    public void Rebuild()
    {
        grid = new ScentGrid(width, depth);
        cellY = new float[width * depth];
        int walkableCount = 0;
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            cellY[z * width + x] = transform.position.y;
            Vector3 c = CellCentre(x, z);
            foreach (float floorY in floorHeights)
            {
                c.y = floorY;
                if (NavMesh.SamplePosition(c, out NavMeshHit hit, floorTolerance, NavMesh.AllAreas) &&
                    Mathf.Abs(hit.position.x - c.x) <= cellSize * 0.5f &&
                    Mathf.Abs(hit.position.z - c.z) <= cellSize * 0.5f)
                {
                    grid.SetWalkable(x, z, true);
                    cellY[z * width + x] = hit.position.y;
                    walkableCount++;
                    break;   // the lowest floor with a surface here wins until the player lays scent on another
                }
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
            if (grid.IsWalkable(x, z) && IsWaterAt(ToWorld(new Vector2Int(x, z))))
                waterCells.Add(new Vector2Int(x, z));

        lastDecay = Time.time;
        Debug.Log($"ScentMap: {walkableCount} walkable cells of {width * depth}, {water.Length} flooded colliders covering {waterCells.Count} cells.", this);
    }

    bool OnAKnownFloor(float y)
    {
        foreach (float f in floorHeights) if (Mathf.Abs(y - f) <= 2.5f) return true;
        return false;   // above or below every floor: a fall, not a trail
    }

    // The nearest floor height, so cell heights stay at real floor levels while the player is on a ramp.
    float SnapToFloor(float y)
    {
        float best = floorHeights[0];
        foreach (float f in floorHeights) if (Mathf.Abs(y - f) < Mathf.Abs(y - best)) best = f;
        return Mathf.Abs(y - best) <= 0.8f ? best : y;   // on a ramp (between floors) keep the real height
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
        c.y = cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < depth ? cellY[cell.y * width + cell.x] : transform.position.y;
        return c;
    }

    // True when the point is over a flooded collider on the same storey.
    public bool IsWaterAt(Vector3 world)
    {
        foreach (Collider col in water)
        {
            if (col == null) continue;
            Bounds b = col.bounds;
            if (world.x >= b.min.x && world.x <= b.max.x && world.z >= b.min.z && world.z <= b.max.z &&
                world.y >= b.min.y - 1f && world.y <= b.max.y + 1.5f)   // same storey only
                return true;
        }
        return false;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) NoseOnly = !NoseOnly;
        if (grid == null) return;
        float now = Time.time;

        // Keep every cell under water washed out (precomputed list, so this is a handful of cells).
        foreach (Vector2Int c in waterCells)
            grid.SetFlooded(c.x, c.y, now + floodWashSeconds);

        if (player != null && now >= nextDeposit)
        {
            nextDeposit = now + depositInterval;
            Vector2Int c = ToCell(player.position);
            // The trail runs over every floor the grid knows about, so a player who climbs to the labs is still trackable.
            if (c.x >= 0 && c.y >= 0 && c.x < width && c.y < depth && OnAKnownFloor(player.position.y))
            {
                grid.Deposit(c.x, c.y, now);
                // Remember which floor the trail is on in this cell and its neighbours.
                float y = player.position.y;
                foreach (Vector2Int d in new[] { Vector2Int.zero, Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    int nx = c.x + d.x, nz = c.y + d.y;
                    if (nx >= 0 && nz >= 0 && nx < width && nz < depth && grid.IsWalkable(nx, nz))
                        cellY[nz * width + nx] = SnapToFloor(y);
                }
            }
        }

        // Decay in 0.1 s steps rather than every frame: the field has 7000 cells and fading needs no finer timing.
        if (now >= nextDecay)
        {
            nextDecay = now + DecayStep;
            grid.Decay(now - lastDecay, halfLife, now);
            lastDecay = now;
        }
    }

    void OnGUI()
    {
        if (!NoseOnly) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
        GUI.color = new Color(1f, 0.85f, 0.3f);
        GUI.Label(new Rect(16f, 40f, 520f, 28f), "DOG DEMO: nose only (dogs ignore sight).  N to switch off", style);
        GUI.color = Color.white;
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
