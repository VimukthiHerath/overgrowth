using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the "Overgrowth" decoration: moss patches, hanging vines and wall growth, all from primitives
// using the existing M_Moss material. Fixed seed. Stops without creating anything if "Overgrowth" exists.
public static class OvergrowthBuilder
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\overgrowth_report.txt";
    const string MaterialPath = "Assets/_Project/Materials/M_Moss.mat";
    const int Seed = 9001;

    struct Zone { public float x0, x1, z0, z1; public Zone(float a, float b, float c, float d) { x0 = a; x1 = b; z0 = c; z1 = d; } }
    struct Region { public Zone z; public float top; public Region(Zone zone, float t) { z = zone; top = t; } }
    struct Disc { public float x, z, r; }

    // Doorways and landings kept free of moss (xz rectangles, margins included).
    static readonly Zone[] Doorways =
    {
        new Zone(14.5f, 17.8f, 26f, 31f),        // atrium west door to WestRoute
        new Zone(30.2f, 35.5f, 19.5f, 22.8f),    // atrium south door to ShortRoute
        new Zone(32.5f, 35.5f, 21.5f, 31.8f),    // catwalk ramp footprint
        new Zone(22.2f, 27.8f, 39.9f, 44.2f),    // atrium north doorway, labs side
        new Zone(12.5f, 15.5f, 42.6f, 44.5f),    // labs side-room doorways
        new Zone(18.5f, 21.5f, 42.6f, 44.5f),
        new Zone(24.5f, 27.5f, 42.6f, 44.5f),
        new Zone(30.5f, 33.5f, 42.6f, 44.5f),
        new Zone(33f, 35.5f, 40f, 44.5f),        // labs ramp-down exit
        new Zone(46.5f, 50f, 40.5f, 44.5f),      // lower level ramp landing
        new Zone(52f, 57f, 27f, 30f),            // kennel doorway
        new Zone(48.5f, 52.5f, 12.5f, 15.5f),    // reactor doorway
        new Zone(48.5f, 52.5f, 24f, 26.8f),      // Floor_3 to Floor_4 opening
        new Zone(48.7f, 52.3f, 17.7f, 22.3f),    // Water_3
        new Zone(56.4f, 61f, 24.7f, 28.3f),      // Water_2
        new Zone(57.7f, 61f, 32.7f, 37.3f),      // Water_1
    };

    static System.Random rng;
    static Transform root;
    static Material moss;
    static int count;
    static readonly StringBuilder Log = new StringBuilder();

    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    [MenuItem("Tools/Build Overgrowth")]
    public static void Build()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "Overgrowth")
            {
                Write("An object named 'Overgrowth' already exists. Stopped; nothing created.");
                return;
            }
        moss = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (moss == null) { Write("M_Moss not found. Stopped."); return; }

        Physics.SyncTransforms();
        rng = new System.Random(Seed);
        mossIndex = vineIndex = growthIndex = 0;
        Log.Clear();
        root = new GameObject("Overgrowth").transform;
        root.position = Vector3.zero;
        var mod = root.gameObject.AddComponent<NavMeshModifier>();
        mod.ignoreFromBuild = true;   // Mode: Remove Object
        mod.applyToChildren = true;
        Log.AppendLine($"NavMeshModifier on Overgrowth: ignoreFromBuild={mod.ignoreFromBuild}, applyToChildren={mod.applyToChildren}");

        var markers = new List<Vector3>();
        var mk = GameObject.Find("Markers");
        if (mk != null) foreach (var t in mk.GetComponentsInChildren<Transform>()) if (t != mk.transform) markers.Add(t.position);

        // ---- 1. Moss patches: 40 = atrium 14 + labs hall 10 + lower level 16 ----
        var placed = new List<Disc>();
        int mossAtrium = Moss("atrium", 14, new List<Region> { new Region(new Zone(15f, 35f, 21f, 37f), FloorTop("Atrium/Floor")) }, markers, placed);
        int mossLabs = Moss("labs hall", 10, new List<Region> { new Region(new Zone(12.2f, 33.5f, 40.9f, 43.2f), FloorTop("Labs/Floor")) }, markers, placed);
        var lower = new List<Region>();
        foreach (var n in new[] { "Floor_1", "Floor_2", "Floor_3", "Floor_4", "Kennel_Floor", "Reactor_Floor" })
        {
            var b = GameObject.Find("LowerLevel/" + n).GetComponent<Collider>().bounds;
            lower.Add(new Region(new Zone(b.min.x, b.max.x, b.min.z, b.max.z), b.max.y));
        }
        int mossLower = Moss("lower level", 16, lower, markers, placed);
        int mossTotal = mossAtrium + mossLabs + mossLower;
        // The labs hall is a narrow strip; if it cannot take its share, the atrium takes the remainder so the total stays 40.
        if (mossTotal < 40)
        {
            int extra = Moss("atrium (top-up)", 40 - mossTotal, new List<Region> { new Region(new Zone(15f, 35f, 21f, 37f), FloorTop("Atrium/Floor")) }, markers, placed);
            Log.AppendLine($"  Top-up: {extra} extra moss patches placed in the atrium to make up the shortfall");
            mossAtrium += extra;
            mossTotal += extra;
        }
        Log.AppendLine($"MOSS PATCHES: {mossTotal} (atrium {mossAtrium}, labs hall {mossLabs}, lower level {mossLower})");

        // ---- 2. Hanging vines: 30 = railings 15 + atrium upper walls 15 ----
        int vRail = VinesFromRails(15);
        int vWall = VinesFromAtriumWalls(15);
        Log.AppendLine($"HANGING VINES: {vRail + vWall} (railings {vRail}, atrium upper walls {vWall})");

        // ---- 3. Wall growth: 20 = lower level 10 + labs 10 ----
        int gLower = WallGrowth("lower level", 10, WallColliders("LowerLevel"));
        int gLabs = WallGrowth("labs", 10, WallColliders("Labs"));
        Log.AppendLine($"WALL GROWTH: {gLower + gLabs} (lower level {gLower}, labs {gLabs})");
        Log.AppendLine($"TOTAL objects under Overgrowth: {root.childCount}");

        EditorSceneManager.MarkAllScenesDirty();
        Write(Log.ToString());
    }

    // ---------- moss ----------
    static int Moss(string area, int want, List<Region> regions, List<Vector3> markers, List<Disc> placed)
    {
        float totalArea = 0;
        foreach (var r in regions) totalArea += (r.z.x1 - r.z.x0) * (r.z.z1 - r.z.z0);
        int made = 0;
        for (int attempt = 0; attempt < 4000 && made < want; attempt++)
        {
            float w = R(0.5f, 2.0f), d = R(0.5f, 2.0f);
            float rad = 0.5f * Mathf.Sqrt(w * w + d * d);
            float pick = R(0, totalArea), acc = 0;
            Region reg = regions[0];
            foreach (var r in regions) { acc += (r.z.x1 - r.z.x0) * (r.z.z1 - r.z.z0); if (pick <= acc) { reg = r; break; } }
            float xa = reg.z.x0 + rad + 0.15f, xb = reg.z.x1 - rad - 0.15f, za = reg.z.z0 + rad + 0.15f, zb = reg.z.z1 - rad - 0.15f;
            if (xb <= xa || zb <= za) continue;
            float cx = R(xa, xb), cz = R(za, zb), yaw = R(0, 360);

            bool bad = false;
            foreach (var dz in Doorways)
            {
                float nx = Mathf.Clamp(cx, dz.x0, dz.x1), nz = Mathf.Clamp(cz, dz.z0, dz.z1);
                if ((cx - nx) * (cx - nx) + (cz - nz) * (cz - nz) < (rad + 0.1f) * (rad + 0.1f)) { bad = true; break; }
            }
            if (bad) continue;
            foreach (var m in markers)
                if (Mathf.Abs(m.y - reg.top) < 2f && (m.x - cx) * (m.x - cx) + (m.z - cz) * (m.z - cz) < (rad + 0.8f) * (rad + 0.8f)) { bad = true; break; }
            if (bad) continue;
            foreach (var p in placed)
                if ((p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz) < (rad + p.r + 0.05f) * (rad + p.r + 0.05f)) { bad = true; break; }
            if (bad) continue;
            // Walls, crates, ramps, the reactor core, water slabs: anything solid just above the floor.
            if (Physics.CheckBox(new Vector3(cx, reg.top + 0.3f, cz), new Vector3(w / 2 + 0.1f, 0.25f, d / 2 + 0.1f),
                                 Quaternion.Euler(0, yaw, 0), ~0, QueryTriggerInteraction.Ignore)) continue;

            Make($"Moss_{++mossIndex:00}", PrimitiveType.Cube, new Vector3(cx, reg.top + 0.015f, cz),
                 Quaternion.Euler(0, yaw, 0), new Vector3(w, 0.02f, d));
            placed.Add(new Disc { x = cx, z = cz, r = rad });
            made++;
        }
        if (made < want) Log.AppendLine($"  SHORTFALL: moss {area} placed {made} of {want}");
        return made;
    }
    static int mossIndex, vineIndex, growthIndex;

    // ---------- vines ----------
    static int VinesFromRails(int want)
    {
        var rails = new List<(Transform t, Vector3 outward, float len)>();
        void Add(string path, Vector3 outward) { var g = GameObject.Find(path); if (g != null) rails.Add((g.transform, outward, g.transform.localScale.z)); }
        Add("Railings/Rail_North_Top", new Vector3(0, 0, -1));
        Add("Railings/Rail_East_Top", new Vector3(-1, 0, 0));
        Add("Railings/Rail_Ramp_Top", new Vector3(-1, 0, 0));
        float total = 0; foreach (var r in rails) total += r.len;
        int made = 0;
        for (int attempt = 0; attempt < 2000 && made < want; attempt++)
        {
            float pick = R(0, total), acc = 0; var rail = rails[0];
            foreach (var r in rails) { acc += r.len; if (pick <= acc) { rail = r; break; } }
            float s = R(-rail.len / 2 + 0.25f, rail.len / 2 - 0.25f);
            Vector3 top = rail.t.position + rail.t.forward * s + rail.outward * 0.1f;
            if (TryVine(top)) made++;
        }
        if (made < want) Log.AppendLine($"  SHORTFALL: vines from railings placed {made} of {want}");
        return made;
    }

    static int VinesFromAtriumWalls(int want)
    {
        var walls = new List<(Bounds b, Vector3 n, float u0, float u1, bool alongX)>();
        foreach (var n in new[] { "Wall_East", "Wall_North_W", "Wall_North_E", "Wall_North_Lintel", "Wall_West_Upper", "Wall_West_Lower", "Wall_South_West", "Wall_South_East" })
        {
            var g = GameObject.Find("Atrium/" + n);
            if (g == null) continue;
            var b = g.GetComponent<Collider>().bounds;
            bool alongX = b.size.x > b.size.z;
            Vector3 normal = alongX ? new Vector3(0, 0, Mathf.Sign(30f - b.center.z)) : new Vector3(Mathf.Sign(25f - b.center.x), 0, 0);
            float u0 = (alongX ? b.min.x : b.min.z) + 0.6f, u1 = (alongX ? b.max.x : b.max.z) - 0.6f;
            if (u1 > u0) walls.Add((b, normal, u0, u1, alongX));
        }
        float total = 0; foreach (var w in walls) total += w.u1 - w.u0;
        int made = 0;
        for (int attempt = 0; attempt < 2000 && made < want; attempt++)
        {
            float pick = R(0, total), acc = 0; var wall = walls[0];
            foreach (var w in walls) { acc += w.u1 - w.u0; if (pick <= acc) { wall = w; break; } }
            float u = R(wall.u0, wall.u1);
            float yMax = Mathf.Min(wall.b.max.y, 12f), yMin = Mathf.Max(wall.b.min.y, 9.5f);
            if (yMax <= yMin) continue;
            float y = R(yMin, yMax);
            Vector3 onWall = wall.alongX
                ? new Vector3(u, y, wall.n.z > 0 ? wall.b.max.z : wall.b.min.z)
                : new Vector3(wall.n.x > 0 ? wall.b.max.x : wall.b.min.x, y, u);
            if (TryVine(onWall + wall.n * 0.1f)) made++;
        }
        if (made < want) Log.AppendLine($"  SHORTFALL: vines from atrium walls placed {made} of {want}");
        return made;
    }

    // A thin vertical cylinder hanging from 'top' with a small random tilt. Returns false (nothing created) if it would hit anything.
    static bool TryVine(Vector3 top)
    {
        float h = R(1.0f, 3.0f);
        var rot = Quaternion.Euler(R(-8f, 8f), 0, R(-8f, 8f));
        Vector3 up = rot * Vector3.up;
        Vector3 a = top - up * 0.05f, b = top - up * (h - 0.05f);
        if (Physics.CheckCapsule(a, b, 0.02f, ~0, QueryTriggerInteraction.Ignore)) return false;
        // Cylinder primitive is 2 m tall at scale 1, so scale.y = h / 2 gives a vine h metres long and 0.04 m wide.
        Make($"Vine_{++vineIndex:00}", PrimitiveType.Cylinder, top - up * (h / 2f), rot, new Vector3(0.04f, h / 2f, 0.04f));
        return true;
    }

    // ---------- wall growth ----------
    static List<BoxCollider> WallColliders(string rootName)
    {
        var list = new List<BoxCollider>();
        var g = GameObject.Find(rootName);
        foreach (var bc in g.GetComponentsInChildren<BoxCollider>())
        {
            string n = bc.gameObject.name;
            if (n.StartsWith("Wall") || n.StartsWith("Front_") || n.StartsWith("Divider_") ||
                n.StartsWith("Kennel_Wall") || n.StartsWith("Reactor_Wall")) list.Add(bc);
        }
        return list;
    }

    static int WallGrowth(string area, int want, List<BoxCollider> walls)
    {
        var centres = new List<Vector3>();
        int made = 0;
        for (int attempt = 0; attempt < 6000 && made < want; attempt++)
        {
            var b = walls[rng.Next(walls.Count)].bounds;
            int face = rng.Next(4); // 0 -x, 1 +x, 2 -z, 3 +z
            bool xFace = face < 2;
            Vector3 n = face == 0 ? Vector3.left : face == 1 ? Vector3.right : face == 2 ? Vector3.back : Vector3.forward;
            float u0 = xFace ? b.min.z : b.min.x, u1 = xFace ? b.max.z : b.max.x;
            float w = R(0.1f, 0.4f), h = R(0.8f, 2.5f);
            if (u1 - u0 < w + 0.5f || b.size.y < h + 0.3f) continue;   // vertical faces only, and big enough
            float u = R(u0 + w / 2 + 0.25f, u1 - w / 2 - 0.25f);
            float y = R(b.min.y + h / 2 + 0.15f, b.max.y - h / 2 - 0.15f);
            Vector3 onFace = xFace ? new Vector3(face == 0 ? b.min.x : b.max.x, y, u)
                                   : new Vector3(u, y, face == 2 ? b.min.z : b.max.z);
            var rot = Quaternion.LookRotation(n, Vector3.up);          // thin axis (local z) along the wall normal
            if (Physics.CheckBox(onFace + n * 0.14f, new Vector3(w / 2, h / 2, 0.08f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
            Vector3 c = onFace + n * 0.02f;
            bool close = false;
            foreach (var o in centres) if ((o - c).sqrMagnitude < 0.36f) { close = true; break; }
            if (close) continue;
            Make($"WallGrowth_{++growthIndex:00}", PrimitiveType.Cube, c, rot, new Vector3(w, h, 0.03f));
            centres.Add(c);
            made++;
        }
        if (made < want) Log.AppendLine($"  SHORTFALL: wall growth {area} placed {made} of {want}");
        return made;
    }

    // ---------- shared ----------
    static float FloorTop(string path) => GameObject.Find(path).GetComponent<Collider>().bounds.max.y;

    static void Make(string name, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.SetPositionAndRotation(pos, rot);
        g.transform.localScale = scale;
        g.layer = 0;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = moss;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        count++;
    }

    static void Write(string text) => System.IO.File.WriteAllText(ReportPath, text);

    [MenuItem("Tools/Overgrowth - Bake Lighting")]
    public static void Bake() { Lightmapping.BakeAsync(); }
}
