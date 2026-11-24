using UnityEditor;
using UnityEngine;

// Checks the player's health bar exists and tracks real health: it eases down when hurt and back up when healed.
public static class HealthBarCheck
{
    static bool running;
    static int frame;
    static PlayerHealthBar bar;
    static Health health;
    static string result = "";

    [MenuItem("Tools/Game - Check Health Bar (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying || running) return;
        var player = Object.FindAnyObjectByType<PlayerMovement>();
        health = player.GetComponent<Health>();
        bar = player.GetComponent<PlayerHealthBar>();
        result = "HealthBarCheck\n" + (bar != null ? "PASS" : "FAIL") + "  the player has a health bar\n";
        if (bar == null) { Debug.Log(result); return; }
        health.RestoreFull();
        Time.captureDeltaTime = 1f / 30f;
        EditorApplication.isPaused = true;
        frame = 0; running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        var flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();
        frame++;
        if (frame == 5) health.TakeDamage(60f, health.transform.position);
        if (frame == 150)
        {
            bool ok = Mathf.Abs(bar.DisplayedFraction - health.Health01) < 0.05f;
            result += $"{(ok ? "PASS" : "FAIL")}  the bar drops to match damage (health {health.Health01:F2}, bar {bar.DisplayedFraction:F2})\n";
            health.RestoreFull();
        }
        if (frame == 300)
        {
            bool ok = bar.DisplayedFraction > 0.95f;
            result += $"{(ok ? "PASS" : "FAIL")}  the bar refills when health is restored (bar {bar.DisplayedFraction:F2})\n";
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
        Debug.Log(result);
    }
}
