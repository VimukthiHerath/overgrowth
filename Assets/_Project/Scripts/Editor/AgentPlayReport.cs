using System.Text;
using UnityEditor;
using UnityEngine;

// Play-mode helpers for checking the agents together. Run while the game is playing.
public static class AgentPlayReport
{
    [MenuItem("Tools/Agents - Report (Play Mode)")]
    public static void Report()
    {
        if (!Application.isPlaying) { Debug.LogWarning("AgentPlayReport: enter Play mode first."); return; }
        var sb = new StringBuilder($"AgentPlayReport (time {Time.time:F1}s, fixed {Time.fixedTime:F1}s, scale {Time.timeScale}, frame {Time.frameCount})\n");
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            var h = player.GetComponent<Health>();
            sb.AppendLine($"Player pos {player.transform.position:F1} health {h.Current:F0}/{h.Maximum:F0}");
        }
        foreach (var g in Object.FindObjectsByType<GuardAI>(FindObjectsInactive.Include))
        {
            var h = g.GetComponent<Health>();
            var a = g.GetComponent<Animator>();
            string anim = a != null && a.runtimeAnimatorController != null
                ? $"walk={a.GetBool("isWalking")} run={a.GetBool("isRunning")} shoot={a.GetBool("isShooting")} look={a.GetBool("isLookingAround")}"
                : "NO CONTROLLER";
            sb.AppendLine($"{g.name} pos {g.transform.position:F1} health {(h != null ? h.Current : -1):F0} {anim}");
        }
        foreach (var d in Object.FindObjectsByType<DogBody>(FindObjectsInactive.Include))
        {
            var h = d.GetComponent<Health>();
            string mode = d.IsAsleep ? "asleep" : d.Brain != null ? $"{d.Brain.Mode} r{d.Brain.Radius} max{d.Brain.LocalMaxHits} wide{d.Brain.Widenings} restart{d.Brain.Restarts}" : "no brain";
            sb.AppendLine($"{d.name} pos {d.transform.position:F1} health {(h != null ? h.Current : -1):F0} {mode}");
        }
        foreach (var dr in Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include))
        {
            var h = dr.GetComponent<Health>();
            sb.AppendLine($"{dr.name} pos {dr.transform.position:F1} health {(h != null ? h.Current : -1):F0}");
        }
        Debug.Log(sb.ToString());
    }

    // Moves the player next to a named object (for quick scenarios). Uses the rigidbody so physics agrees.
    static void TeleportPlayerTo(Vector3 position)
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player == null) return;
        var body = player.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        body.position = position;
        player.transform.position = position;
    }

    [MenuItem("Tools/Agents - Scenario: Stand In Front Of Guard 1 (Play Mode)")]
    public static void NearGuard()
    {
        var g = GameObject.Find("Guard_1");
        if (!Application.isPlaying || g == null) return;
        Vector3 p = g.transform.position + g.transform.forward * 6f + Vector3.up * 0.2f;
        TeleportPlayerTo(p);
        Debug.Log("AgentPlayReport: player moved 6 m in front of Guard_1 at " + p);
    }

    [MenuItem("Tools/Agents - Scenario: Go To Dogs' Floor (Play Mode)")]
    public static void ToDogs()
    {
        var spawn = GameObject.Find("DogSpawn");
        if (!Application.isPlaying || spawn == null) return;
        TeleportPlayerTo(spawn.transform.position + new Vector3(0f, 0.3f, -12f));
        Debug.Log("AgentPlayReport: player moved to the lower level, 12 m from the kennel.");
    }

    [MenuItem("Tools/Agents - Scenario: Hurt Every Agent 30 (Play Mode)")]
    public static void HurtAll()
    {
        if (!Application.isPlaying) return;
        foreach (var h in Object.FindObjectsByType<Health>(FindObjectsInactive.Exclude))
        {
            if (h.GetComponent<PlayerMovement>() != null) continue;
            h.TakeDamage(30f, h.transform.position);
        }
        Debug.Log("AgentPlayReport: every non-player Health took 30 damage.");
    }

    [MenuItem("Tools/Agents - Scenario: Kill Dog 1 (Play Mode)")]
    public static void KillDog()
    {
        var d = GameObject.Find("RobotDog_1");
        if (!Application.isPlaying || d == null) return;
        d.GetComponent<Health>().TakeDamage(1000f, d.transform.position);
        Debug.Log("AgentPlayReport: RobotDog_1 killed.");
    }

    [MenuItem("Tools/Agents - Scenario: Damage Player 40 (Play Mode)")]
    public static void HurtPlayer()
    {
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        if (!Application.isPlaying || player == null) return;
        player.GetComponent<Health>().TakeDamage(40f, player.transform.position + Vector3.forward);
        Debug.Log("AgentPlayReport: player took 40 damage.");
    }
}
