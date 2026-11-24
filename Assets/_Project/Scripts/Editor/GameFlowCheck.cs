using System.Text;
using UnityEditor;
using UnityEngine;

// Instant play-mode check of the game loop: win at the reactor, lose on death, pause, and that normal play is unaffected.
public static class GameFlowCheck
{
    [MenuItem("Tools/Game - Check Win And Lose (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }
        var sb = new StringBuilder("GameFlowCheck\n");
        void Pass(bool ok, string text) => sb.AppendLine((ok ? "PASS  " : "FAIL  ") + text);

        var flow = Object.FindAnyObjectByType<GameFlow>();
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        var goal = GameObject.Find("Markers/Spawns/ReactorGoal");
        Pass(flow != null, "game flow was added to the scene");
        if (flow == null || movement == null || goal == null) { Debug.Log(sb.ToString()); return; }

        var body = movement.GetComponent<Rigidbody>();
        Vector3 start = movement.transform.position;
        void Teleport(Vector3 p) { body.linearVelocity = Vector3.zero; body.position = p; movement.transform.position = p; }

        flow.ResetForTest();
        flow.Tick();
        Pass(flow.Current == GameFlow.State.Playing, "stays in play when the player is far from the reactor");

        Teleport(goal.transform.position + new Vector3(1f, 0.2f, 0f));
        flow.Tick();
        Pass(flow.Current == GameFlow.State.Won, "reaching the reactor wins the game");
        Pass(Time.timeScale == 0f, "the world freezes on the end screen");

        flow.ResetForTest();
        Teleport(start);
        movement.GetComponent<Health>().TakeDamage(1000f, start);
        Pass(flow.Current == GameFlow.State.Lost, "dying shows the lose screen");
        Pass(flow.Deaths == 1, "the death is counted");
        Pass(Time.timeScale == 0f, "the world freezes on the lose screen");

        flow.ResetForTest();
        movement.GetComponent<Health>().RestoreFull();
        Pass(flow.Current == GameFlow.State.Playing && Time.timeScale == 1f, "restart-in-place returns to normal play");

        Debug.Log(sb.ToString());
    }

    [MenuItem("Tools/Game - Check Supply Crate Heals (Play Mode)")]
    public static void CrateHeal()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        var crate = Object.FindAnyObjectByType<AmmoCrate>();
        var health = movement.GetComponent<Health>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(AmmoCrate).GetMethod("Update", flags).Invoke(crate, null);   // lets the crate find the player
        health.RestoreFull();
        health.TakeDamage(60f, movement.transform.position);
        float before = health.Current;
        typeof(AmmoCrate).GetMethod("Use", flags).Invoke(crate, null);
        bool ok = health.Current > before;
        Debug.Log($"CrateHealCheck: {(ok ? "PASS" : "FAIL")}  health {before:F0} -> {health.Current:F0} after opening a crate");
        health.RestoreFull();
    }

    [MenuItem("Tools/Agents - Check Drone Alert Reaches The Sound Bus (Play Mode)")]
    public static void DroneAlert()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }
        var encounter = Object.FindAnyObjectByType<DroneEncounter>();
        bool heard = false;
        bool heardByGuard = false;
        System.Action<SoundEvent> listener = e => heard = true;
        System.Action<Vector3, float> guardListener = (p, l) => heardByGuard = true;
        SoundBus.Emitted += listener;
        SoundBusWithPosition.OnSoundEmitted += guardListener;
        encounter.Broadcast(new Vector3(25f, 0f, 10f));
        SoundBus.Emitted -= listener;
        SoundBusWithPosition.OnSoundEmitted -= guardListener;
        Debug.Log($"DroneAlertCheck: sound bus {(heard ? "PASS" : "FAIL")}, guard's bus {(heardByGuard ? "PASS" : "FAIL")}");
    }
}
