using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("DogSetup: scent map added at " + go.transform.position);
    }
}
