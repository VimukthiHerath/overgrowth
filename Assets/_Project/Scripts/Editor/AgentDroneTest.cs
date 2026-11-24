using System.Text;
using UnityEditor;
using UnityEngine;

// Play-mode check of the drones in MemberC_DroneIntegration: they get health, a health bar and death behaviour,
// and a destroyed drone stops, falls and plays its death state. Same frame-stepping approach as AgentScenarioTest.
public static class AgentDroneTest
{
    const float FrameTime = 1f / 30f;
    static bool running;
    static int frame;
    static int deathFrame;
    static DroneAgentPilot[] drones;
    static float startY;
    static Vector3[] firstPositions;
    static float[] travelled;
    static Rigidbody playerBody;
    static Health playerHealth;
    static float lowestHealth;
    static bool vignetteSeen;
    static DamageVignette vignette;
    static readonly StringBuilder log = new StringBuilder();

    static void Pass(bool ok, string text) => log.AppendLine((ok ? "PASS  " : "FAIL  ") + text);

    [MenuItem("Tools/Agents - Run Drone Check (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying || running) return;
        log.Clear();
        log.AppendLine("AgentDroneTest");
        drones = Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include);
        Pass(drones.Length == 3, $"three drones in the scene (found {drones.Length})");
        foreach (var d in drones)
        {
            Pass(d.GetComponent<Health>() != null && d.GetComponent<AgentDeath>() != null && d.GetComponent<AgentHealthBar>() != null,
                d.name + " has health, death behaviour and a health bar");
        }
        if (drones.Length == 0) { Finish(); return; }
        var encounter = Object.FindAnyObjectByType<DroneEncounter>();
        if (encounter != null && !encounter.Activated) encounter.Activate();
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        playerBody = player != null ? player.GetComponent<Rigidbody>() : null;
        playerHealth = player != null ? player.GetComponent<Health>() : null;
        vignette = player != null ? player.GetComponent<DamageVignette>() : null;
        lowestHealth = playerHealth != null ? playerHealth.Current : 100f;
        vignetteSeen = false;
        foreach (var d in drones) Pass(d.GetComponent<DroneGunfire>() != null, d.name + " has a weapon");
        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        frame = 0;
        deathFrame = 0;
        running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        // The lose screen freezes time when the player dies; the tests want the world to keep running.
        var flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();
        frame++;
        if (frame == 1)
        {
            firstPositions = new Vector3[drones.Length];
            travelled = new float[drones.Length];
            for (int i = 0; i < drones.Length; i++) firstPositions[i] = drones[i].transform.position;
        }
        if (frame > 1 && deathFrame == 0)
            for (int i = 0; i < drones.Length; i++)
                travelled[i] = Mathf.Max(travelled[i], Vector3.Distance(firstPositions[i], drones[i].transform.position));
        if (frame == 200 && playerBody != null)
        {
            // The spawn is outside the encounter. Expose the player in the entrance tunnel after observing patrols.
            playerBody.position = new Vector3(32.5f, 1f, 17f);
            playerBody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        if (playerHealth != null)
        {
            lowestHealth = Mathf.Min(lowestHealth, playerHealth.Current);
            if (vignette != null && vignette.LastAlpha > 0.1f) vignetteSeen = true;
        }
        if (deathFrame == 0 && ((GameFlow.EnemiesMayAttack && vignetteSeen) || frame >= 1050))
        {
            for (int i = 0; i < drones.Length; i++)
                Pass(travelled[i] > 1f, $"{drones[i].name} patrols (moved up to {travelled[i]:F1} m from its start; status: {drones[i].Status})");
            Pass(playerHealth != null && lowestHealth < playerHealth.Maximum, $"a drone shoots the player when it tracks them (lowest health {lowestHealth:F0}, game time {flow?.Elapsed:F1}s)");
            Pass(vignetteSeen, "screen turns red when a drone hits the player");
            // Then destroy a drone and see what it does.
            deathFrame = frame;
            startY = drones[0].transform.position.y;
            drones[0].GetComponent<Health>().TakeDamage(1000f, drones[0].transform.position);
        }
        if (deathFrame > 0 && frame == deathFrame + 150) // 5 s later
        {
            var death = drones[0].GetComponent<AgentDeath>();
            Pass(death.IsDead, "destroyed drone ran its death behaviour");
            Pass(!drones[0].enabled, "destroyed drone's pilot AI is switched off");
            Pass(drones[0].transform.position.y < startY - 0.3f || startY < 0.8f, $"destroyed drone fell (y {startY:F1} -> {drones[0].transform.position.y:F1})");
            var anim = drones[0].GetComponentInChildren<Animator>();
            Pass(anim != null && !anim.GetBool("isAlive"), "death animation state selected (isAlive = false)");
            Pass(drones.Length < 2 || drones[1].enabled, "other drones keep working");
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
        if (Application.isPlaying) EditorApplication.isPaused = false;
        Debug.Log(log.ToString());
    }
}
