using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GroundLayer
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\D--Unity-overgrowth\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\ground_report.txt";

    static readonly string[] Keys = { "Floor", "Ramp", "Walk_", "Water_" };

    [MenuItem("Tools/Assign Ground Layer")]
    public static void Apply()
    {
        var sb = new StringBuilder();
        int layer = EnsureLayer("Ground", sb);
        if (layer < 0) { File.Write(sb); return; }

        int changed = 0, already = 0, skippedParents = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            var g = t.gameObject;
            if (!Matches(g.name)) continue;
            if (t.childCount > 0)
            {
                skippedParents++;
                sb.AppendLine($"  skipped parent object: {Path(t)} ({t.childCount} children)");
                continue;
            }
            if (g.layer == layer) { already++; continue; }
            g.layer = layer; // not recursive
            EditorUtility.SetDirty(g);
            changed++;
            sb.AppendLine($"  {Path(t)} -> Ground");
        }

        EditorSceneManager.MarkAllScenesDirty();
        sb.AppendLine($"Ground layer = {layer}; changed={changed}, alreadyGround={already}, skippedParents={skippedParents}");
        File.Write(sb);
    }

    static bool Matches(string n)
    {
        if (n.StartsWith("Cover_Crate")) return true;
        foreach (var k in Keys) if (n.Contains(k)) return true;
        return false;
    }

    static int EnsureLayer(string name, StringBuilder sb)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 0; i < 32; i++)
            if (layers.GetArrayElementAtIndex(i).stringValue == name)
            {
                sb.AppendLine($"Layer '{name}' already exists at {i}.");
                return i;
            }
        for (int i = 8; i < 32; i++)
        {
            var e = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(e.stringValue))
            {
                e.stringValue = name;
                tm.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                sb.AppendLine($"Created layer '{name}' at {i}.");
                return i;
            }
        }
        sb.AppendLine("No free user layer slot (8-31).");
        return -1;
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static class File
    {
        public static void Write(StringBuilder sb) =>
            System.IO.File.WriteAllText(ReportPath, sb.ToString());
    }
}
