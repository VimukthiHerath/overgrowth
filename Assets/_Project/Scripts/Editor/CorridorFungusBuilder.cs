using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Corridor lights under the 3 m ceilings, each with a small fungus cluster on the nearest vertical wall face.
// Fixed seed. Stops without creating anything if Fungus_Corridor_* or CorridorFungus already exist.
public static class CorridorFungusBuilder
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\corridor_report.txt";
    const int Seed = 5150;
    const float LightY = 2.4f;

    static System.Random rng;
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // The corridors: each floor is a corridor leg; the centreline runs down its middle.
    static readonly string[] CorridorFloors =
    {
        "Airlock/Floor", "ShortRoute/Floor_East", "ShortRoute/Floor_North",
        "WestRoute/Floor_South", "WestRoute/Floor_North", "WestRoute/Floor_East",
    };

    [MenuItem("Tools/Build Corridor Fungus")]
    public static void Build()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name.StartsWith("Fungus_Corridor_") || t.name == "CorridorFungus")
            {
                Write($"An object named '{t.name}' already exists. Stopped; nothing created.");
                return;
            }
        var fungus = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Fungus.mat");
        if (fungus == null) { Write("M_Fungus not found. Stopped."); return; }
        var lighting = GameObject.Find("Lighting");
        if (lighting == null) { Write("No 'Lighting' parent. Stopped."); return; }

        Physics.SyncTransforms();
        rng = new System.Random(Seed);
        var sb = new StringBuilder();

        // Real doorway positions where the routes enter the atrium, read from the atrium walls.
        Bounds B(string p) => GameObject.Find(p).GetComponent<Collider>().bounds;
        var swW = B("Atrium/Wall_South_West"); var swE = B("Atrium/Wall_South_East");
        var wwL = B("Atrium/Wall_West_Lower"); var wwU = B("Atrium/Wall_West_Upper");
        float southGapCx = (swW.max.x + swE.min.x) / 2f, southFaceZ = swW.min.z;   // short route enters here
        float westGapCz = (wwL.max.z + wwU.min.z) / 2f, westFaceX = wwL.min.x;     // west route enters here
        sb.AppendLine($"Atrium doorways read from the scene: south gap X {swW.max.x:F2}..{swE.min.x:F2} (centre {southGapCx:F2}) at wall face Z {southFaceZ:F2}; " +
                      $"west gap Z {wwL.max.z:F2}..{wwU.min.z:F2} (centre {westGapCz:F2}) at wall face X {westFaceX:F2}");

        var points = new List<(string area, Vector3 p)>
        {
            ("Airlock",                  new Vector3(25f, LightY, 3f)),
            ("Short route, east leg",    new Vector3(31f, LightY, 3f)),
            ("Short route, north leg",   new Vector3(32.5f, LightY, 9f)),
            ("Short route, north leg",   new Vector3(32.5f, LightY, 15f)),
            ("West route, south leg",    new Vector3(18f, LightY, 3f)),
            ("West route, south leg",    new Vector3(12f, LightY, 3f)),
            ("West route, corner",       new Vector3(7.5f, LightY, 3f)),
            ("West route, north leg",    new Vector3(7.5f, LightY, 10f)),
            ("West route, north leg",    new Vector3(7.5f, LightY, 17f)),
            ("West route, north leg",    new Vector3(7.5f, LightY, 24f)),
            ("West route, corner",       new Vector3(7.5f, LightY, 28.5f)),
            ("West route, east leg",     new Vector3(12f, LightY, 28.5f)),
            // 1 m back from each atrium doorway, on the doorway's centreline
            ("Short route, atrium entry", new Vector3(southGapCx, LightY, southFaceZ - 1f)),
            ("West route, atrium entry",  new Vector3(westFaceX - 1f, LightY, westGapCz)),
        };

        var root = new GameObject("CorridorFungus").transform;
        root.position = Vector3.zero;

        int spheres = 0;
        for (int i = 0; i < points.Count; i++)
        {
            int n = i + 1;
            string tag = n.ToString("00");
            Vector3 want = points[i].p;
            Vector3 pos = SnapToCorridor(want, out bool moved, out string moveNote);
            sb.AppendLine($"Fungus_Corridor_{tag} [{points[i].area}]: asked {want} -> final {pos}" + (moved ? $"  MOVED: {moveNote}" : "  (inside a corridor, not moved)"));

            var go = new GameObject($"Fungus_Corridor_{tag}");
            go.transform.SetParent(lighting.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            ColorUtility.TryParseHtmlString("#3CFFB0", out var col);
            l.color = col; l.intensity = 2.5f; l.range = 8f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Baked;
            go.AddComponent<UniversalAdditionalLightData>();

            // Cluster on the nearest vertical wall face (equal walls: light n takes index (n-1) mod count).
            if (!NearestFace(pos, n, out var wall, out var onFace, out var normal, out float dist, out string tie))
            {
                sb.AppendLine($"    no wall within 4 m, no cluster for light {tag}");
                continue;
            }
            Vector3 t1 = Vector3.Cross(normal, Vector3.up).normalized;           // along the wall
            int want3 = rng.Next(3, 5), made = 0;
            for (int a = 0; a < 200 && made < want3; a++)
            {
                float d = R(0.1f, 0.25f);
                Vector3 c = onFace + t1 * R(-0.3f, 0.3f) + Vector3.up * R(-0.25f, 0.25f) + normal * 0.05f;
                if (c.y < wall.bounds.min.y + 0.2f || c.y > wall.bounds.max.y - 0.2f) continue;
                if (!FreeIgnoringWalls(c, d / 2f + 0.02f)) continue;
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = $"FungusCorr_{tag}_{(char)('a' + made)}";
                s.transform.SetParent(root, false);
                s.transform.position = c;
                s.transform.localScale = Vector3.one * d;
                s.layer = 0;
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.GetComponent<MeshRenderer>().sharedMaterial = fungus;
                GameObjectUtility.SetStaticEditorFlags(s, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
                made++;
            }
            spheres += made;
            sb.AppendLine($"    cluster: {made} spheres on {Path(wall.transform)} (face dist {dist:F2} m{tie}), normal {normal}, surface point {onFace}");
        }
        sb.AppendLine($"LIGHTS: {points.Count} (Fungus_Corridor_01..{points.Count:00}); CLUSTER SPHERES: {spheres} under CorridorFungus ({root.childCount} objects)");
        EditorSceneManager.MarkAllScenesDirty();
        Write(sb.ToString());
    }

    [MenuItem("Tools/Corridor Fungus - Bake Lighting")]
    public static void Bake() { Lightmapping.BakeAsync(); }

    // ---- corridor check: a point must be inside a corridor floor (inset 0.15); otherwise snap to the nearest centreline ----
    static Vector3 SnapToCorridor(Vector3 p, out bool moved, out string note)
    {
        moved = false; note = "";
        Vector3 best = p; float bestD = float.MaxValue;
        foreach (var path in CorridorFloors)
        {
            var b = GameObject.Find(path).GetComponent<Collider>().bounds;
            bool inside = p.x >= b.min.x + 0.15f && p.x <= b.max.x - 0.15f && p.z >= b.min.z + 0.15f && p.z <= b.max.z - 0.15f;
            if (inside) return p;
            Vector3 c;
            if (b.size.x >= b.size.z) c = new Vector3(Mathf.Clamp(p.x, b.min.x + 0.15f, b.max.x - 0.15f), p.y, b.center.z);
            else c = new Vector3(b.center.x, p.y, Mathf.Clamp(p.z, b.min.z + 0.15f, b.max.z - 0.15f));
            float d = Vector3.Distance(p, c);
            if (d < bestD) { bestD = d; best = c; }
        }
        moved = true; note = $"was outside every corridor; moved {bestD:F2} m to the nearest centreline";
        return best;
    }

    // ---- nearest vertical wall face (side faces only), ties broken by light number ----
    static bool NearestFace(Vector3 p, int lightNumber, out Collider best, out Vector3 point, out Vector3 normal, out float dist, out string tieNote)
    {
        best = null; point = default; normal = default; dist = 0; tieNote = "";
        var cands = new List<(Collider c, Vector3 pt, float d, Vector3 n)>();
        foreach (var c in Physics.OverlapSphere(p, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            string nm = c.gameObject.name;
            if (!(nm.StartsWith("Wall") || nm.StartsWith("Front_") || nm.StartsWith("Divider_"))) continue;
            if (!(c is BoxCollider bc) || !SideFace(bc, p, out var pt, out var n)) continue;
            float d = Vector3.Distance(p, pt);
            if (d < 1e-4f) continue;
            cands.Add((c, pt, d, n));
        }
        if (cands.Count == 0) return false;
        float minD = float.MaxValue; foreach (var x in cands) minD = Mathf.Min(minD, x.d);
        var tied = cands.FindAll(x => x.d <= minD + 1e-3f);
        tied.Sort((a, b) => a.n.x != b.n.x ? a.n.x.CompareTo(b.n.x) : a.n.z.CompareTo(b.n.z));
        int pick = (lightNumber - 1) % tied.Count;
        var top = tied[pick];
        if (tied.Count > 1) tieNote = $", tie between {tied.Count} equally near faces, light {lightNumber} takes index {pick}";
        best = top.c; point = top.pt; dist = top.d; normal = top.n;
        return true;
    }

    static bool SideFace(BoxCollider bc, Vector3 p, out Vector3 point, out Vector3 normal)
    {
        var b = bc.bounds;
        // Faces narrower than 0.8 m (the ends of thin walls) are skipped, and the point is kept 0.35 m inside
        // the face edges, so a cluster always sits fully on the wall instead of hanging past its end.
        const float inset = 0.35f;
        float y = Mathf.Clamp(p.y, b.min.y, b.max.y);
        float cx = b.size.x >= 0.8f ? Mathf.Clamp(p.x, b.min.x + inset, b.max.x - inset) : b.center.x;
        float cz = b.size.z >= 0.8f ? Mathf.Clamp(p.z, b.min.z + inset, b.max.z - inset) : b.center.z;
        bool xFacesOk = b.size.z >= 0.8f, zFacesOk = b.size.x >= 0.8f;       // x-faces run along z; z-faces run along x
        var faces = new (Vector3 pt, Vector3 n, bool outside, bool ok)[]
        {
            (new Vector3(b.min.x, y, cz), Vector3.left,    p.x <= b.min.x, xFacesOk),
            (new Vector3(b.max.x, y, cz), Vector3.right,   p.x >= b.max.x, xFacesOk),
            (new Vector3(cx, y, b.min.z), Vector3.back,    p.z <= b.min.z, zFacesOk),
            (new Vector3(cx, y, b.max.z), Vector3.forward, p.z >= b.max.z, zFacesOk),
        };
        point = default; normal = default; float best = float.MaxValue;
        for (int pass = 0; pass < 2 && best == float.MaxValue; pass++)
            foreach (var f in faces)
            {
                if (!f.ok) continue;
                if (pass == 0 && !f.outside) continue;
                float d = Vector3.Distance(p, f.pt);
                if (d < best) { best = d; point = f.pt; normal = f.n; }
            }
        return best < float.MaxValue;
    }

    static bool FreeIgnoringWalls(Vector3 p, float radius)
    {
        foreach (var c in Physics.OverlapSphere(p, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            string n = c.gameObject.name;
            if (n.StartsWith("Wall") || n.StartsWith("Front_") || n.StartsWith("Divider_") || n.StartsWith("Floor") || n.StartsWith("Ceiling_")) continue;
            return false;
        }
        return true;
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static void Write(string s) => System.IO.File.WriteAllText(ReportPath, s);
}
