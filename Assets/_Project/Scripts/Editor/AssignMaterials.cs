using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AssignMaterials
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\material_report.txt";
    const string Dir = "Assets/_Project/Materials/";

    static readonly string[] SkipRoots = { "Player", "Markers", "Lighting", "Safety" };

    [MenuItem("Tools/Assign Level Materials")]
    public static void Apply()
    {
        var sb = new StringBuilder();
        var mats = new Dictionary<string, Material>();
        foreach (var n in new[] { "M_Concrete", "M_Moss", "M_RustMetal", "M_Water", "M_ReactorCore" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + n + ".mat");
            if (m == null) { File(sb.AppendLine($"MISSING material {n}.")); return; }
            mats[n] = m;
        }

        var counts = new Dictionary<string, int>();
        foreach (var k in mats.Keys) counts[k] = 0;
        var unmatched = new List<string>();
        var wrong = new List<string>();

        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            string path = Path(r.transform);
            string root = path.Split('/')[0];
            if (System.Array.IndexOf(SkipRoots, root) >= 0) continue;

            string target = Pick(root, r.gameObject.name);
            if (target == null)
            {
                unmatched.Add($"{path}  (material: {Names(r)})");
                continue;
            }
            r.sharedMaterial = mats[target];
            EditorUtility.SetDirty(r);
            counts[target]++;
            if (r.sharedMaterial != mats[target] || r.sharedMaterials.Length != 1)
                wrong.Add($"{path} slots={r.sharedMaterials.Length}");
        }

        EditorSceneManager.MarkAllScenesDirty();

        int total = 0;
        foreach (var kv in counts) { sb.AppendLine($"{kv.Key}: {kv.Value}"); total += kv.Value; }
        sb.AppendLine($"TOTAL assigned: {total}");
        sb.AppendLine($"Verification problems: {wrong.Count}");
        foreach (var w in wrong) sb.AppendLine("  " + w);
        sb.AppendLine($"Level renderers NOT matched by any rule: {unmatched.Count}");
        foreach (var u in unmatched) sb.AppendLine("  " + u);
        File(sb);
    }

    static string Pick(string root, string name)
    {
        if (root == "Railings") return "M_RustMetal";
        if (name.StartsWith("Cover_Crate")) return "M_RustMetal";
        if (name.StartsWith("Reactor_Wall_")) return "M_RustMetal";
        if (name == "ReactorCore") return "M_ReactorCore";
        if (name.StartsWith("Water_")) return "M_Water";
        if (root == "Catwalk" && (name == "Walk_North" || name == "Walk_East" || name == "Ramp")) return "M_RustMetal";
        if (root == "RampDown" && (name == "Ramp" || name.StartsWith("Side_"))) return "M_RustMetal";
        if (name.StartsWith("Floor") || name == "Kennel_Floor" || name == "Reactor_Floor") return "M_Concrete";
        if ((root == "Airlock" || root == "ShortRoute" || root == "WestRoute" || root == "Atrium")
            && name.StartsWith("Wall")) return "M_Concrete";
        if (root == "Labs" && (name.StartsWith("Wall") || name.StartsWith("Front_") || name.StartsWith("Divider_")))
            return "M_Concrete";
        if (root == "LowerLevel" && (name.StartsWith("Wall_") || name == "Kennel_Wall_West")) return "M_Moss";
        return null;
    }

    static string Names(Renderer r)
    {
        var parts = new List<string>();
        foreach (var m in r.sharedMaterials) parts.Add(m == null ? "null" : m.name);
        return string.Join(", ", parts);
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static void File(StringBuilder sb) => System.IO.File.WriteAllText(ReportPath, sb.ToString());
}
