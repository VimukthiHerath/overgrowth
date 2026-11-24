using UnityEditor;
using UnityEngine;

// One-off wiring for sounds that come from audio files rather than the synth: the guard fires the same CC0 pistol
// clip the player's pistol uses.
public static class AudioSetup
{
    [MenuItem("Tools/Audio - Wire Guard Gunshot")]
    public static void WireGuard()
    {
        const string prefabPath = "Assets/_Project/Prefabs/GuardAgent.prefab";
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Combat/PistolShot.wav");
        if (clip == null) { Debug.LogError("AudioSetup: PistolShot.wav not found."); return; }

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        var gunfire = root.GetComponent<GuardGunfire>();
        if (gunfire == null) { Debug.LogError("AudioSetup: the guard prefab has no GuardGunfire."); PrefabUtility.UnloadPrefabContents(root); return; }
        var so = new SerializedObject(gunfire);
        so.FindProperty("shotSound").objectReferenceValue = clip;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("AudioSetup: guard gunshot assigned (PistolShot.wav).");
    }
}
