using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Places one guard on the ground floor of Greybox with a navigation grid and patrol routes from the markers.
public static class GuardSetup
{
    const string AgentPrefabPath = "Assets/_Project/Prefabs/GuardAgent.prefab";

    // Neither existing guard prefab is complete: Assets/Prefab/Guard has GuardAI but no animation controller,
    // Assets/_Project/Prefabs/Guard has the controller but no GuardAI. Combine them into a new prefab and leave both alone.
    static GameObject BuildGuardAgentPrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Guard.prefab");
        if (model == null) return null;
        var wrapper = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(wrapper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        // The source prefab is a wrapper object whose real model sits in a child with a large local offset.
        // Use that child as the root so the Animator, collider and GuardAI all live on the same object.
        Transform child = wrapper.transform.Find("Guard");
        GameObject root = child != null ? child.gameObject : wrapper;
        if (child != null) { child.SetParent(null); Object.DestroyImmediate(wrapper); }
        root.name = "GuardAgent";
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        // The guard moves itself over the NavGrid, so the old NavMeshAgent and dynamic physics body must not fight it.
        var nav = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (nav != null) Object.DestroyImmediate(nav);
        var body = root.GetComponent<Rigidbody>();
        if (body != null) { body.isKinematic = true; body.useGravity = false; }
        if (root.GetComponent<GuardAI>() == null) root.AddComponent<GuardAI>();

        var health = root.GetComponent<Health>() ?? root.AddComponent<Health>();
        var hso = new SerializedObject(health);
        hso.FindProperty("maxHealth").floatValue = 100f;
        hso.ApplyModifiedPropertiesWithoutUndo();
        var bar = root.GetComponent<AgentHealthBar>() ?? root.AddComponent<AgentHealthBar>();
        var bso = new SerializedObject(bar);
        bso.FindProperty("heightAboveOrigin").floatValue = 2.2f;
        bso.ApplyModifiedPropertiesWithoutUndo();
        if (root.GetComponent<AgentDeath>() == null) root.AddComponent<AgentDeath>();
        if (root.GetComponent<GuardGunfire>() == null) root.AddComponent<GuardGunfire>();

        var saved = PrefabUtility.SaveAsPrefabAsset(root, AgentPrefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    [MenuItem("Tools/Guards - Place Guards In Greybox")]
    public static void Place()
    {
        var prefab = BuildGuardAgentPrefab();
        var markers = GameObject.Find("Markers/PatrolPoints");
        if (prefab == null || markers == null) { Debug.LogError("GuardSetup: Guard prefab or Markers/PatrolPoints missing."); return; }

        var old = GameObject.Find("Guards");
        if (old != null) Object.DestroyImmediate(old);
        var oldGrid = GameObject.Find("Guard_NavGrid");
        if (oldGrid != null) Object.DestroyImmediate(oldGrid);

        // Ground floor grid. Rays start only 3 m above the floor so the lab level above is never sampled.
        var gridGo = new GameObject("Guard_NavGrid");
        gridGo.transform.position = new Vector3(22f, 0.1f, 22f);
        var grid = gridGo.AddComponent<NavGrid>();
        var gso = new SerializedObject(grid);
        gso.FindProperty("width").intValue = 50;
        gso.FindProperty("depth").intValue = 50;
        gso.FindProperty("cellSize").floatValue = 1f;
        gso.FindProperty("probeHeight").floatValue = 3f;
        gso.FindProperty("probeDepth").floatValue = 6f;
        gso.FindProperty("showGrid").boolValue = false;
        gso.ApplyModifiedPropertiesWithoutUndo();

        var points = new List<Transform>();
        foreach (Transform t in markers.transform) points.Add(t);
        points.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var player = Object.FindAnyObjectByType<PlayerMovement>();

        var parent = new GameObject("Guards");
        int[][] routes = { new[] { 3, 4, 0, 1, 2 } };   // start at the atrium's north, far from the spawn   // one guard, as agreed with Shamim
        for (int i = 0; i < routes.Length; i++)
        {
            var guard = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            guard.name = "Guard_" + (i + 1);
            guard.transform.SetParent(parent.transform, false);
            Transform start = points[routes[i][0]];
            guard.transform.SetPositionAndRotation(start.position, Quaternion.identity);

            var ai = guard.GetComponent<GuardAI>();
            var so = new SerializedObject(ai);
            so.FindProperty("hearingRange").floatValue = 18f;   // hears footsteps and shots within 18 m
            so.FindProperty("navGrid").objectReferenceValue = grid;
            so.FindProperty("playerTransform").objectReferenceValue = player != null ? player.transform : null;
            var list = so.FindProperty("patrolPoints");
            list.arraySize = routes[i].Length;
            for (int k = 0; k < routes[i].Length; k++)
                list.GetArrayElementAtIndex(k).objectReferenceValue = points[routes[i][k]];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("GuardSetup: placed " + routes.Length + " guard(s), grid built, " + points.Count + " patrol points.");
    }
}
