using System.Text;
using UnityEditor;
using UnityEngine;

// Checks the guard never walks through walls or jumps. It fires sounds at the guard from awkward places (behind walls, on
// the floor above and below), for a minute of game time, and counts frames where the guard stands on a cell that is not
// walkable on its grid, or moves further in one frame than its top speed allows.
public static class GuardWallCheck
{
    const float FrameTime = 1f / 30f;
    static bool running;
    static int frame, offGrid, jumps, inWalls;
    static float worstStep;
    static Vector3 last;
    static GameObject guard, drones;
    static NavGrid grid;
    static PlayerMovement player;
    static readonly StringBuilder log = new StringBuilder();

    [MenuItem("Tools/Guards - Walls Check (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying || running) return;
        log.Clear();
        log.AppendLine("GuardWallCheck");
        guard = GameObject.Find("Guard_1");
        var gridGo = GameObject.Find("Guard_NavGrid");
        grid = gridGo != null ? gridGo.GetComponent<NavGrid>() : null;
        player = Object.FindAnyObjectByType<PlayerMovement>();
        if (guard == null || grid == null) { Debug.LogError("GuardWallCheck: guard or grid missing"); return; }
        var medicAgent = Object.FindAnyObjectByType<Overgrowth.Medic.MedicAgent>();
        var medicCollider = medicAgent != null ? medicAgent.GetComponentInChildren<Collider>() : null;
        log.AppendLine($"{(medicCollider != null && GuardWallBlocker.IgnoresCollider(medicCollider) ? "PASS" : "FAIL")}  the guard does not treat the medic as a wall (so they cannot block each other)");
        var wall = GameObject.Find("Atrium/Wall_South_West");
        var wallCollider = wall != null ? wall.GetComponent<Collider>() : null;
        log.AppendLine($"{(wallCollider != null && !GuardWallBlocker.IgnoresCollider(wallCollider) ? "PASS" : "FAIL")}  the guard still treats a real wall as solid");
        drones = GameObject.Find("MemberC_ThreeDroneEncounter");
        if (drones != null) drones.SetActive(false);

        var body = player.GetComponent<Rigidbody>();
        Vector3 away = new Vector3(14f, 4.9f, 48f);   // the player waits upstairs, out of the way
        body.position = away; player.transform.position = away;
        player.GetComponent<Health>().Configure(5000f);

        last = guard.transform.position;
        frame = offGrid = jumps = inWalls = 0; worstStep = 0f;
        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        var flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();
        frame++;

        // Every 2 seconds a noise from an awkward spot near the guard: same floor, above, below, through walls.
        if (frame % 60 == 0)
        {
            Vector3 g = guard.transform.position;
            Vector3[] spots =
            {
                g + new Vector3(9f, 0f, 0f), g + new Vector3(-9f, 0f, 0f), g + new Vector3(0f, 0f, 9f), g + new Vector3(0f, 0f, -9f),
                g + new Vector3(6f, 4.6f, 6f), g + new Vector3(-6f, -1.05f, -6f), g + new Vector3(12f, 0f, 12f)
            };
            Vector3 spot = spots[(frame / 60) % spots.Length];
            SoundBus.Publish(new SoundEvent { Position = spot, Loudness = 0.9f, Time = Time.time, Kind = SoundKind.Noise, Source = Team.Player });
        }

        Vector3 p = guard.transform.position;
        float step = new Vector2(p.x - last.x, p.z - last.z).magnitude;
        worstStep = Mathf.Max(worstStep, step);
        if (step > 0.6f) jumps++;
        last = p;
        Vector2Int cell = grid.ToCell(p);
        if (grid.InBounds(cell) && !grid.Walkable(cell)) offGrid++;
        foreach (Collider c in Physics.OverlapCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.4f, 0.22f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(guard.transform) || c.gameObject.layer == 6 || c.GetComponentInParent<Health>() != null) continue;
            inWalls++;
            break;
        }

        if (frame >= 1800)
        {
            log.AppendLine($"{(inWalls == 0 ? "PASS" : "FAIL")}  the guard never had its body inside a wall, prop or door ({inWalls} frames of {frame})");
            log.AppendLine($"      (it stood on a grid cell marked blocked for {offGrid} frames; cells next to walls are marked blocked, so that alone is not a problem)");
            log.AppendLine($"{(jumps == 0 ? "PASS" : "FAIL")}  the guard never jumped ({jumps} jumps, largest step {worstStep:F2} m per frame, top speed allows about 0.2)");
            Finish();
            return;
        }
        EditorApplication.Step();
    }

    static void Finish()
    {
        running = false;
        EditorApplication.update -= Tick;
        Time.captureDeltaTime = 0f;
        if (drones != null) drones.SetActive(true);
        if (player != null) player.GetComponent<Health>().Configure(100f);
        if (Application.isPlaying) EditorApplication.isPaused = false;
        Debug.Log(log.ToString());
    }
}
