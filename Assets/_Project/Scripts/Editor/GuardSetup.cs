using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Places two guards on the ground floor of Greybox with a navigation grid and patrol routes from the markers.
public static class GuardSetup
{
    [MenuItem("Tools/Guards - Place Guards In Greybox")]
    public static void Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Guard.prefab");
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
        int[][] routes = { new[] { 0, 1, 2, 3, 4 }, new[] { 3, 4, 0, 1, 2 } };
        for (int i = 0; i < routes.Length; i++)
        {
            var guard = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            guard.name = "Guard_" + (i + 1);
            guard.transform.SetParent(parent.transform, false);
            Transform start = points[routes[i][0]];
            guard.transform.SetPositionAndRotation(start.position, Quaternion.identity);

            var ai = guard.GetComponent<GuardAI>();
            var so = new SerializedObject(ai);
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
        Debug.Log("GuardSetup: placed 2 guards, grid built, " + points.Count + " patrol points.");
    }
}
