using UnityEditor;
using UnityEngine;

// Adds Health, a floating health bar and a death behaviour to the enemy prefabs (dog, guard, drone),
// and gives the guard real gunfire. Safe to run again: existing components are reused.
public static class AgentFeedbackSetup
{
    static T Ensure<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static void Configure(string path, float maxHealth, float barHeight, bool flying, bool gunfire)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        var health = Ensure<Health>(root);
        var hso = new SerializedObject(health);
        hso.FindProperty("maxHealth").floatValue = maxHealth;
        hso.ApplyModifiedPropertiesWithoutUndo();

        var bar = Ensure<AgentHealthBar>(root);
        var bso = new SerializedObject(bar);
        bso.FindProperty("heightAboveOrigin").floatValue = barHeight;
        bso.ApplyModifiedPropertiesWithoutUndo();

        var death = Ensure<AgentDeath>(root);
        var dso = new SerializedObject(death);
        dso.FindProperty("flying").boolValue = flying;
        dso.ApplyModifiedPropertiesWithoutUndo();

        if (gunfire) Ensure<GuardGunfire>(root);

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"AgentFeedbackSetup: {path} -> health {maxHealth}, bar height {barHeight}, flying {flying}, gunfire {gunfire}");
    }

    [MenuItem("Tools/Agents - Add Health, Death and Health Bars")]
    public static void Run()
    {
        Configure("Assets/_Project/Prefabs/RobotDog.prefab", 60f, 1.1f, false, false);
        // The guard with GuardAI on it is the one in Assets/Prefab. Drones are built by DroneLevelSetup, so they get
        // the same components at scene load (see AgentFeedbackBootstrap).
        Configure("Assets/Prefab/Guard.prefab", 100f, 2.2f, false, true);
        AssetDatabase.SaveAssets();
    }
}
