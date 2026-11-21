using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

// Doors are movable, so they must not be baked into the NavMesh (a closed door would wall off the lab rooms).
public static class DoorNavSetup
{
    [MenuItem("Tools/Door Prefab - Exclude From NavMesh")]
    public static void Run()
    {
        const string p = "Assets/_Project/Prefabs/Interactables/Door.prefab";
        var root = PrefabUtility.LoadPrefabContents(p);
        var mod = root.GetComponent<NavMeshModifier>();
        if (mod == null) mod = root.AddComponent<NavMeshModifier>();
        mod.ignoreFromBuild = true;
        mod.applyToChildren = true;
        PrefabUtility.SaveAsPrefabAsset(root, p);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("DoorNavSetup: Door prefab excluded from NavMesh bake.");
    }
}
