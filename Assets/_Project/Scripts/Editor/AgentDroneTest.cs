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
    static DroneAgentPilot[] drones;
    static float startY;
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
        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        frame = 0;
        running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        frame++;
        if (frame == 150) // 5 s of patrol
        {
            startY = drones[0].transform.position.y;
            drones[0].GetComponent<Health>().TakeDamage(1000f, drones[0].transform.position);
        }
        if (frame == 300) // 5 s later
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
