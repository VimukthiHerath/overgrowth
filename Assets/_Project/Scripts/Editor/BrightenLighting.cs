using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class BrightenLighting
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\brighten_report.txt";

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    [MenuItem("Tools/Brighten Lighting")]
    public static void Apply()
    {
        var sb = new StringBuilder();

        // 1. Fungus_Light_01..09 (10, the reactor light, is left alone)
        for (int i = 1; i <= 9; i++)
        {
            var go = GameObject.Find($"Lighting/Fungus_Light_{i:00}");
            if (go == null) { sb.AppendLine($"Fungus_Light_{i:00}: NOT FOUND"); continue; }
            var l = go.GetComponent<Light>();
            string before = $"intensity {l.intensity}, range {l.range}";
            l.intensity = 4f;
            l.range = 10f;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.shadows = LightShadows.None;
            EditorUtility.SetDirty(l);
            sb.AppendLine($"Fungus_Light_{i:00}: {before} -> intensity {l.intensity}, range {l.range}, {l.lightmapBakeType}, shadows {l.shadows}");
        }
        var l10 = GameObject.Find("Lighting/Fungus_Light_10").GetComponent<Light>();
        sb.AppendLine($"Fungus_Light_10 (untouched): intensity {l10.intensity}, range {l10.range}, colour #{ColorUtility.ToHtmlStringRGB(l10.color)}, {l10.lightmapBakeType}");

        // 2. Ambient and sun
        sb.AppendLine($"Ambient before: mode {RenderSettings.ambientMode}, #{ColorUtility.ToHtmlStringRGB(RenderSettings.ambientLight)}");
        RenderSettings.ambientLight = Hex("#2B4040");
        sb.AppendLine($"Ambient after:  mode {RenderSettings.ambientMode}, #{ColorUtility.ToHtmlStringRGB(RenderSettings.ambientLight)}");
        var sun = GameObject.Find("Directional Light").GetComponent<Light>();
        string sunBefore = sun.intensity.ToString();
        sun.intensity = 0.6f;
        EditorUtility.SetDirty(sun);
        sb.AppendLine($"Directional Light: intensity {sunBefore} -> {sun.intensity}");

        // 3. Fill lights
        var lighting = GameObject.Find("Lighting");
        var f2 = GameObject.Find("LowerLevel/Floor_2").transform.position;
        var f3 = GameObject.Find("LowerLevel/Floor_3").transform.position;
        var fills = new (string name, Vector3 pos)[]
        {
            ("Fungus_Fill_01", new Vector3(25, 3, 30)),
            ("Fungus_Fill_02", new Vector3(25, 3, 24)),
            ("Fungus_Fill_03", new Vector3(23, 6, 42)),
            ("Fungus_Fill_04", f2 + Vector3.up * 1.5f),
            ("Fungus_Fill_05", f3 + Vector3.up * 1.5f),
        };
        foreach (var (name, pos) in fills)
        {
            if (lighting.transform.Find(name) != null) { sb.AppendLine($"{name}: already exists, skipped"); continue; }
            var go = new GameObject(name);
            go.transform.SetParent(lighting.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Hex("#3CFFB0");
            l.intensity = 1.5f;
            l.range = 10f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Baked;
            go.AddComponent<UniversalAdditionalLightData>();
            sb.AppendLine($"{name}: created at {go.transform.position}, point, #{ColorUtility.ToHtmlStringRGB(l.color)}, intensity {l.intensity}, range {l.range}, {l.lightmapBakeType}, shadows {l.shadows}");
        }
        sb.AppendLine($"Floor_2 position {f2}, Floor_3 position {f3} (fills 04/05 are 1.5 m above these object centres)");

        EditorSceneManager.MarkAllScenesDirty();
        System.IO.File.WriteAllText(ReportPath, sb.ToString());
    }
}
