using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Moving objects must not use the world-space triplanar shader (texture slides as they move).
// Crates get a UV-mapped URP Lit material; the lab door gets its own distinct material.
public static class MovableMaterials
{
    const string Dir = "Assets/_Project/Materials/";

    static Material Make(string name, Color color, float metallic, float smooth, Texture2D tex, Texture2D normal)
    {
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.SetTexture("_BaseMap", tex);
        if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Fix Movable Materials (crates + door)")]
    public static void Run()
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/RustMetal/_Color.jpg");
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/RustMetal/_NormalGL.jpg");
        var crate = Make("M_CrateMetal", Color.white, 0.6f, 0.35f, tex, nrm);
        // Door: dark teal painted steel, no texture, clearly different from the rust walls/crates.
        var door = Make("M_DoorSteel", new Color(0.10f, 0.32f, 0.36f), 0.7f, 0.55f, null, null);
        AssetDatabase.SaveAssets();

        int n = 0;
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Cover_Crate_") && t.TryGetComponent<MeshRenderer>(out var r))
                { r.sharedMaterial = crate; EditorUtility.SetDirty(r); n++; }

        string pp = "Assets/_Project/Prefabs/Interactables/Door.prefab";
        var pr = PrefabUtility.LoadPrefabContents(pp);
        int d = 0;
        foreach (var t in pr.GetComponentsInChildren<Transform>(true))
            if (t.name == "Steel panel" && t.TryGetComponent<MeshRenderer>(out var r))
            { r.sharedMaterial = door; d++; }
        PrefabUtility.SaveAsPrefabAsset(pr, pp);
        PrefabUtility.UnloadPrefabContents(pr);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("MovableMaterials: crates=" + n + " doorPanels=" + d);
    }
}
