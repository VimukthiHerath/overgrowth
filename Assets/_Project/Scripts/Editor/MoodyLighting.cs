using System.Diagnostics;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class MoodyLighting
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\D--Unity-overgrowth\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\lighting_report.txt";
    const string SettingsPath = "Assets/_Project/Scenes/Greybox/LightingSettings.lighting";

    static readonly Color Fungus = Hex("#3CFFB0");
    static readonly Color Orange = Hex("#FF8A3C");

    static readonly (string name, Vector3 pos, Color col)[] PointLights =
    {
        ("Fungus_Light_01", new Vector3(20, 3, 25), default),
        ("Fungus_Light_02", new Vector3(30, 3, 35), default),
        ("Fungus_Light_03", new Vector3(20, 6, 39), default),
        ("Fungus_Light_04", new Vector3(34, 6, 34), default),
        ("Fungus_Light_05", new Vector3(17, 6, 42), default),
        ("Fungus_Light_06", new Vector3(29, 6, 42), default),
        ("Fungus_Light_07", new Vector3(54, 1.5f, 42.5f), default),   // lower level, Floor_1
        ("Fungus_Light_08", new Vector3(50.5f, 1.5f, 19.5f), default), // lower level, Floor_4
        ("Fungus_Light_09", new Vector3(53.5f, 1.5f, 34.5f), default), // kennel
        ("Fungus_Light_10", new Vector3(53.5f, 2f, 8f), Orange),       // reactor core
    };

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

    [MenuItem("Tools/Lighting 1 - Setup")]
    public static void Setup()
    {
        var sb = new StringBuilder();

        // Stop auto-baking so nothing bakes in the background while we edit.
        Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
        sb.AppendLine("GI workflow mode set to OnDemand.");

        // 1. Static flags
        int flagged = 0, total = 0;
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            var g = mr.gameObject;
            string path = Path(g.transform);
            if (path.StartsWith("Markers") || g.name == "NavMesh") continue;
            var f = GameObjectUtility.GetStaticEditorFlags(g);
            var want = f | StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic;
            if (want != f) { GameObjectUtility.SetStaticEditorFlags(g, want); flagged++; }
            total++;
        }
        sb.AppendLine($"Static (ContributeGI + BatchingStatic): {total} renderers now flagged ({flagged} newly changed this run).");

        // 2. Directional light
        var keep = GameObject.Find("Directional Light");
        var other = GameObject.Find("Directional Light (1)");
        if (keep != null)
        {
            var l = keep.GetComponent<Light>();
            l.color = Hex("#6F8F86");
            l.intensity = 0.3f;
            l.lightmapBakeType = LightmapBakeType.Baked;
            RenderSettings.sun = l;
            EditorUtility.SetDirty(l);
            sb.AppendLine("Directional Light: #6F8F86, intensity 0.3, Baked.");
        }
        else sb.AppendLine("COULD NOT FIND 'Directional Light'.");
        if (other != null) { other.SetActive(false); sb.AppendLine("'Directional Light (1)' disabled."); }

        // 3. Ambient
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#1A2A2A");
        sb.AppendLine("Ambient: Flat #1A2A2A.");

        // 4. Point lights
        var root = GameObject.Find("Lighting");
        if (root == null)
        {
            root = new GameObject("Lighting");
            root.transform.position = Vector3.zero;
        }
        int created = 0;
        foreach (var (name, pos, col) in PointLights)
        {
            var existing = root.transform.Find(name);
            if (existing != null) continue;
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col == default ? Fungus : col;
            l.intensity = 2f;
            l.range = 8f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Baked;
            go.AddComponent<UniversalAdditionalLightData>();
            created++;
        }
        sb.AppendLine($"Lighting root present; {created} point lights created.");

        // 5. Bloom
        var vol = GameObject.Find("Global Volume")?.GetComponent<Volume>();
        if (vol == null || vol.sharedProfile == null) sb.AppendLine("COULD NOT EDIT BLOOM: no Global Volume / profile.");
        else
        {
            var prof = vol.sharedProfile;
            if (!prof.TryGet(out Bloom bloom)) { bloom = prof.Add<Bloom>(true); sb.AppendLine("Bloom was missing; added."); }
            else sb.AppendLine($"Bloom existed (active={bloom.active}).");
            bloom.active = true;
            bloom.threshold.overrideState = true; bloom.threshold.value = 1f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.5f;
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            sb.AppendLine($"Bloom on profile '{prof.name}': threshold 1, intensity 0.5.");
        }
        var cam = Camera.main;
        if (cam != null && cam.TryGetComponent<UniversalAdditionalCameraData>(out var cd))
            sb.AppendLine($"Main Camera post-processing enabled: {cd.renderPostProcessing}");

        // 6a. Lighting settings
        if (!Lightmapping.TryGetLightingSettings(out var ls) || ls == null)
        {
            ls = new LightingSettings { name = "LightingSettings" };
            AssetDatabase.CreateAsset(ls, SettingsPath);
            Lightmapping.lightingSettings = ls;
            sb.AppendLine($"Created LightingSettings asset at {SettingsPath}.");
        }
        ls.bakedGI = true;
        ls.realtimeGI = false;
        ls.lightmapResolution = 8f;
        EditorUtility.SetDirty(ls);
        AssetDatabase.SaveAssets();
        sb.AppendLine($"LightingSettings: bakedGI on, realtimeGI off, resolution {ls.lightmapResolution}, lightmapper {ls.lightmapper}.");

        EditorSceneManager.MarkAllScenesDirty();
        System.IO.File.WriteAllText(ReportPath, sb.ToString());
        UnityEngine.Debug.Log("MoodyLighting setup done.");
    }

    [MenuItem("Tools/Lighting 2 - Bake")]
    public static void Bake()
    {
        SessionState.SetString("MoodyLighting.start", Stopwatch.GetTimestamp().ToString());
        SessionState.SetString("MoodyLighting.startTime", System.DateTime.Now.ToString("O"));
        bool ok = Lightmapping.BakeAsync();
        System.IO.File.WriteAllText(ReportPath.Replace("lighting_report", "bake_status"),
            $"BakeAsync started={ok} at {System.DateTime.Now:O}\n");
    }

    [MenuItem("Tools/Lighting 3 - Bake Status")]
    public static void Status()
    {
        var start = System.DateTime.Parse(SessionState.GetString("MoodyLighting.startTime", System.DateTime.Now.ToString("O")));
        System.IO.File.WriteAllText(ReportPath.Replace("lighting_report", "bake_status"),
            $"isRunning={Lightmapping.isRunning}, checkedAt={System.DateTime.Now:O}, elapsedSinceStart={(System.DateTime.Now - start).TotalSeconds:N1}s\n");
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}
