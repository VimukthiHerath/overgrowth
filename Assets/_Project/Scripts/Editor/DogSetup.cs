using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Adds the dog scent map to the Greybox scene, centred over the lower level.
public static class DogSetup
{
    [MenuItem("Tools/Dogs - Add Scent Map")]
    public static void AddScentMap()
    {
        var existing = Object.FindFirstObjectByType<ScentMap>();
        GameObject go = existing != null ? existing.gameObject : new GameObject("DogScentMap");
        if (existing == null) go.AddComponent<ScentMap>();
        var spawn = GameObject.Find("DogSpawn");
        float y = spawn != null ? spawn.transform.position.y : -0.95f;
        go.transform.position = new Vector3(40f, y, 25f);
        var so = new SerializedObject(go.GetComponent<ScentMap>());
        so.FindProperty("width").intValue = 100;
        so.FindProperty("depth").intValue = 70;
        // The dogs' floor, the ground floor, the labs, and two steps between them so ramps are covered.
        float[] floors = { -0.95f, 0.1f, 1.6f, 3.1f, 4.6f };
        var heights = so.FindProperty("floorHeights");
        heights.arraySize = floors.Length;
        for (int i = 0; i < floors.Length; i++) heights.GetArrayElementAtIndex(i).floatValue = floors[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("DogSetup: scent map added at " + go.transform.position);
    }

    [MenuItem("Tools/Dogs - Place Dogs")]
    public static void PlaceDogs()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/RobotDog.prefab");
        var spawn = GameObject.Find("DogSpawn");
        if (prefab == null || spawn == null) { Debug.LogError("DogSetup: RobotDog prefab or DogSpawn missing."); return; }
        var old = GameObject.Find("Dogs");
        if (old != null) Object.DestroyImmediate(old);
        var parent = new GameObject("Dogs");
        Vector3[] offsets = { new Vector3(-1.5f, 0, 0), new Vector3(1.5f, 0, 0) };
        for (int i = 0; i < offsets.Length; i++)
        {
            var dog = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            dog.name = "RobotDog_" + (i + 1);
            dog.transform.SetParent(parent.transform, false);
            Vector3 pos = spawn.transform.position + offsets[i];
            if (NavMesh.SamplePosition(pos, out var hit, 2f, NavMesh.AllAreas)) pos = hit.position;
            dog.transform.SetPositionAndRotation(pos, Quaternion.identity);
            var agent = dog.GetComponent<NavMeshAgent>();
            if (agent == null) agent = dog.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f; agent.height = 0.9f; agent.acceleration = 12f; agent.angularSpeed = 360f;
            agent.stoppingDistance = 0.3f;
            if (dog.GetComponent<DogBody>() == null) dog.AddComponent<DogBody>();
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("DogSetup: placed " + offsets.Length + " dogs at the kennel.");
    }
}
