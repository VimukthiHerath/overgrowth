using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds flat concrete ceiling slabs, one per enclosed zone (one per leg for the L-shaped routes).
// Each slab is 0.3 m thick with its bottom face exactly at that zone's wall-top height, read from the scene.
// Stops without creating anything if an object named "Ceilings" already exists.
public static class CeilingBuilder
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\ceiling_report.txt";
    const float Thickness = 0.3f;

    // name, a wall in the zone (its top gives the ceiling height), footprint x0 x1 z0 z1.
    // Footprints run wall-face to wall-face so every wall top is covered, and slabs meet edge to edge without overlapping.
    // Slabs stop at the face of the next zone's wall where a corridor enters it, so doorway openings are not covered.
    struct Zone
    {
        public string name, wall; public float x0, x1, z0, z1;
        public Zone(string n, string w, float a, float b, float c, float d) { name = n; wall = w; x0 = a; x1 = b; z0 = c; z1 = d; }
    }

    static readonly Zone[] Zones =
    {
        // ground level, wall top 3
        new Zone("Airlock",            "Airlock/Wall_north",                 21.85f, 28.15f,  -0.15f,  6.15f),
        new Zone("ShortRoute_East",    "ShortRoute/Wall_South",              28.15f, 34.15f,   1.35f,  4.65f),
        new Zone("ShortRoute_North",   "ShortRoute/Wall_East",               30.85f, 34.15f,   4.65f, 19.85f),
        new Zone("WestRoute_South",    "WestRoute/Wall_South_Leg_S",          5.85f, 21.85f,   1.35f,  4.65f),
        new Zone("WestRoute_North",    "WestRoute/Wall_North_Leg_W",          5.85f,  9.15f,   4.65f, 30.15f),
        new Zone("WestRoute_East",     "WestRoute/Wall_East_Leg_N",           9.15f, 14.85f,  26.85f, 30.15f),
        // atrium, wall top 12
        new Zone("Atrium",             "Atrium/Wall_East",                   14.85f, 35.15f,  19.85f, 40.15f),
        // labs, wall top 7.5. The hall ends at x 35.15, so the ramp down is left open.
        new Zone("LabsHall_WestEnd",   "Labs/Wall_South_W",                  10.85f, 15.00f,  39.85f, 44.15f),
        new Zone("LabsHall",           "Labs/Wall_South_W",                  15.00f, 35.15f,  40.15f, 44.15f),
        new Zone("LabsRoom1",          "Labs/Wall_North",                    10.85f, 17.15f,  44.15f, 52.15f),
        new Zone("LabsRoom2",          "Labs/Wall_North",                    17.15f, 23.15f,  44.15f, 52.15f),
        new Zone("LabsRoom3",          "Labs/Wall_North",                    23.15f, 29.15f,  44.15f, 52.15f),
        new Zone("LabsRoom4",          "Labs/Wall_North",                    29.15f, 35.15f,  44.15f, 52.15f),
        // lower level, wall top 2
        new Zone("Kennel",             "LowerLevel/Kennel_Wall_West",        48.85f, 57.85f,  28.15f, 40.85f),
        // starts at x 48.2, where the ramp's side walls end: x 47..48.2 is the ramp landing and stays open
        new Zone("Lower_Floor1",       "LowerLevel/Wall_1_North",            48.20f, 61.15f,  40.85f, 44.15f),
        new Zone("Lower_Floor2",       "LowerLevel/Wall_2_East",             57.85f, 61.15f,  28.15f, 40.85f),
        new Zone("Lower_Floor3",       "LowerLevel/Wall_3_South",            48.85f, 61.15f,  24.85f, 28.15f),
        new Zone("Lower_Floor4",       "LowerLevel/Wall_4_East",             48.85f, 52.15f,  14.15f, 24.85f),
        new Zone("Reactor",            "LowerLevel/Reactor_Wall_South",      45.85f, 61.15f,   3.85f, 14.15f),
    };

    [MenuItem("Tools/Build Ceilings")]
    public static void Build()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "Ceilings") { Write("An object named 'Ceilings' already exists. Stopped; nothing created."); return; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_Concrete.mat");
        if (mat == null) { Write("M_Concrete not found. Stopped."); return; }

        Physics.SyncTransforms();
        var sb = new StringBuilder();
        var root = new GameObject("Ceilings").transform;
        root.position = Vector3.zero;
        var mod = root.gameObject.AddComponent<NavMeshModifier>();
        mod.ignoreFromBuild = true;     // Mode: Remove Object
        mod.applyToChildren = true;
        sb.AppendLine($"NavMeshModifier on Ceilings: ignoreFromBuild={mod.ignoreFromBuild}, applyToChildren={mod.applyToChildren}");

        foreach (var z in Zones)
        {
            var wallGo = GameObject.Find(z.wall);
            if (wallGo == null) { sb.AppendLine($"{z.name}: reference wall '{z.wall}' NOT FOUND, skipped"); continue; }
            float wallTop = wallGo.GetComponent<Collider>().bounds.max.y;     // real wall-top height from the scene
            float w = z.x1 - z.x0, d = z.z1 - z.z0;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);             // keeps its BoxCollider
            g.name = "Ceiling_" + z.name;
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3((z.x0 + z.x1) / 2f, wallTop + Thickness / 2f, (z.z0 + z.z1) / 2f);
            g.transform.localScale = new Vector3(w, Thickness, d);
            g.layer = 0;                                                         // Default, not Ground
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            Physics.SyncTransforms();
            sb.AppendLine($"{g.name}: wall top (from {z.wall}) = {wallTop:F2}; slab Y {wallTop:F2}..{wallTop + Thickness:F2}; " +
                          $"X {z.x0:F2}..{z.x1:F2}, Z {z.z0:F2}..{z.z1:F2} ({w:F2} x {d:F2})");
        }
        sb.AppendLine($"CEILING OBJECTS: {root.childCount}");
        EditorSceneManager.MarkAllScenesDirty();
        Write(sb.ToString());
    }

    [MenuItem("Tools/Ceilings - Verify")]
    public static void Verify()
    {
        var sb = new StringBuilder();
        var root = GameObject.Find("Ceilings");
        if (root == null) { Write("No Ceilings object."); return; }
        Physics.SyncTransforms();
        var slabs = new List<Collider>();
        foreach (Transform t in root.transform) slabs.Add(t.GetComponent<Collider>());

        // 1. slabs must not overlap each other
        int overlaps = 0;
        for (int i = 0; i < slabs.Count; i++)
            for (int j = i + 1; j < slabs.Count; j++)
            {
                var a = slabs[i].bounds; var b = slabs[j].bounds;
                a.Expand(-0.02f); b.Expand(-0.02f);
                if (a.Intersects(b)) { overlaps++; sb.AppendLine($"  OVERLAP: {slabs[i].name} and {slabs[j].name}"); }
            }
        sb.AppendLine($"1. Slab-on-slab overlaps: {overlaps}");

        // 2. slabs must not intersect anything else in the scene
        int hits = 0;
        foreach (var s in slabs)
        {
            var b = s.bounds;
            foreach (var c in Physics.OverlapBox(b.center, b.extents - Vector3.one * 0.005f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(root.transform)) continue;
                hits++; sb.AppendLine($"  {s.name} intersects {Path(c.transform)}");
            }
        }
        sb.AppendLine($"2. Slab intersections with other colliders: {hits}");

        // 3. catwalk rule: no slab may sit below the catwalk walking surface inside the catwalk's footprint
        float catwalkTop = GameObject.Find("Catwalk/Walk_North").GetComponent<Collider>().bounds.max.y;
        int cat = 0;
        foreach (var n in new[] { "Catwalk/Walk_North", "Catwalk/Walk_East", "Catwalk/Ramp" })
        {
            var cb = GameObject.Find(n).GetComponent<Collider>().bounds;
            foreach (var s in slabs)
            {
                var sbnd = s.bounds;
                bool xz = sbnd.min.x < cb.max.x && sbnd.max.x > cb.min.x && sbnd.min.z < cb.max.z && sbnd.max.z > cb.min.z;
                if (xz && sbnd.min.y < catwalkTop) { cat++; sb.AppendLine($"  {s.name} is below the catwalk surface (Y {catwalkTop:F2}) under {n}"); }
            }
        }
        sb.AppendLine($"3. Slabs below the catwalk walking surface (Y {catwalkTop:F2}) in its footprint: {cat}");

        // 4. every wall top at ceiling height must be covered (sampled every 5 cm)
        int total = 0, covered = 0, hidden = 0; var gaps = new Dictionary<string, int>();
        foreach (var bc in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
        {
            string n = bc.gameObject.name;
            if (bc.transform.IsChildOf(root.transform)) continue;
            if (!(n.StartsWith("Wall") || n.StartsWith("Front_") || n.StartsWith("Divider_") || n.StartsWith("Kennel_Wall") || n.StartsWith("Reactor_Wall"))) continue;
            if (n == "Wall_North_Base") continue;                       // low sill under the doorway, not a wall top
            if (bc.transform.rotation != Quaternion.identity) continue;
            var b = bc.bounds;
            for (float x = b.min.x + 0.025f; x < b.max.x; x += 0.05f)
                for (float z = b.min.z + 0.025f; z < b.max.z; z += 0.05f)
                {
                    total++;
                    var p = new Vector3(x, b.max.y, z);
                    bool cov = false;
                    foreach (var s in slabs)
                    {
                        var sbnd = s.bounds;
                        if (Mathf.Abs(sbnd.min.y - b.max.y) < 0.02f && x >= sbnd.min.x && x <= sbnd.max.x && z >= sbnd.min.z && z <= sbnd.max.z) { cov = true; break; }
                    }
                    if (cov) { covered++; continue; }
                    // not under a slab: fine if the point is buried inside a taller wall
                    bool buried = false;
                    foreach (var c in Physics.OverlapSphere(p + Vector3.up * 0.03f, 0.005f, ~0, QueryTriggerInteraction.Ignore))
                        if (c != bc && !c.transform.IsChildOf(root.transform)) { buried = true; break; }
                    if (buried) { hidden++; continue; }
                    string key = Path(bc.transform);
                    gaps[key] = gaps.ContainsKey(key) ? gaps[key] + 1 : 1;
                }
        }
        sb.AppendLine($"4. Wall-top samples: {total}; covered by a slab {covered}; buried inside another wall {hidden}; UNCOVERED {total - covered - hidden}");
        foreach (var kv in gaps) sb.AppendLine($"  uncovered on {kv.Key}: {kv.Value} samples (~{kv.Value * 0.0025f:F3} m2)");

        sb.AppendLine("Ceiling heights (bottom..top), size:");
        foreach (var s in slabs)
        {
            var b = s.bounds;
            sb.AppendLine($"  {s.name,-26} Y {b.min.y:F2}..{b.max.y:F2}  X {b.min.x:F2}..{b.max.x:F2}  Z {b.min.z:F2}..{b.max.z:F2}  layer {s.gameObject.layer}");
        }
        Write(sb.ToString());
    }

    [MenuItem("Tools/Ceilings - Bake Lighting")]
    public static void Bake() { Lightmapping.BakeAsync(); }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static void Write(string s) => System.IO.File.WriteAllText(ReportPath, s);
}
