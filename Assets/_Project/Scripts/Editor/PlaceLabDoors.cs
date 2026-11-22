using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Places the lab Door prefab in the remaining three lab doorways (the first one at X=14 already exists).
public static class PlaceLabDoors
{
    [MenuItem("Tools/Place Lab Doors")]
    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Interactables/Door.prefab");
        var scene = SceneManager.GetActiveScene();
        Transform parent = null; int placed = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Door" && PrefabUtility.IsPartOfPrefabInstance(t)) parent = t.parent;
        foreach (float x in new[] { 20f, 26f, 32f })
        {
            string n = "Door_X" + x;
            bool exists = false;
            foreach (var root in scene.GetRootGameObjects()) if (root.name == n) exists = true;
            if (exists) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = n;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 4.5f, 44f);
            placed++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("PlaceLabDoors: placed " + placed);
    }
}
