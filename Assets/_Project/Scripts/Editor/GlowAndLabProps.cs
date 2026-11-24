using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Part 1: glowing hanging plants in the atrium ("GlowPlants").
// Part 2: furniture, moss, fungus, a short plant and a light in each of the four labs side rooms ("LabProps").
// Fixed seed, existing materials only. Stops without creating anything if either parent already exists.
public static class GlowAndLabProps
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\glow_lab_report.txt";
    const int Seed = 31337;
    const string Mats = "Assets/_Project/Materials/";

    static System.Random rng;
    static Material mMoss, mFungus, mRust, mConcrete;
    static readonly StringBuilder Log = new StringBuilder();
    static Transform glowRoot, labRoot;

    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // ===================================================================== entry points
    [MenuItem("Tools/Build Glow Plants and Lab Props")]
    public static void Build()
    {
        Log.Clear();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "GlowPlants" || t.name == "LabProps")
            {
                Write($"An object named '{t.name}' already exists. Stopped; nothing created.");
                return;
            }
        mMoss = Load("M_Moss"); mFungus = Load("M_Fungus"); mRust = Load("M_RustMetal"); mConcrete = Load("M_Concrete");
        if (mMoss == null || mFungus == null || mRust == null || mConcrete == null) { Write("A required material is missing. Stopped."); return; }

        Physics.SyncTransforms();
        rng = new System.Random(Seed);

        BuildGlowPlants();
        BuildLabProps();

        EditorSceneManager.MarkAllScenesDirty();
        Write(Log.ToString());
    }

    [MenuItem("Tools/Lab Props - Reachability Check")]
    public static void ReachCheck()
    {
        var sb = new StringBuilder();
        var rooms = FindRooms(sb);
        var start = GameObject.Find("Markers/Spawns/PlayerSpawn").transform.position;
        var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
        bool okStart = NavMesh.SamplePosition(start, out var s, 1f, filter);
        sb.AppendLine($"PlayerSpawn on NavMesh: {okStart}");
        if (!okStart) { Write(sb.ToString()); return; }
        foreach (var r in rooms)
        {
            float gc = (r.gx0 + r.gx1) / 2f;
            Check(sb, s.position, filter, $"Room {r.idx} doorway centre", new Vector3(gc, r.top + 0.1f, 44.0f));
            Check(sb, s.position, filter, $"Room {r.idx} just inside the door", new Vector3(gc, r.top + 0.1f, 45.2f));
            Check(sb, s.position, filter, $"Room {r.idx} HideSpot", r.hide);
        }
        Write(sb.ToString());
    }

    [MenuItem("Tools/Glow and Lab Props - Bake Lighting")]
    public static void Bake() { Lightmapping.BakeAsync(); }

    static void Check(StringBuilder sb, Vector3 from, NavMeshQueryFilter f, string label, Vector3 target)
    {
        bool on = NavMesh.SamplePosition(target, out var h, 1f, f);
        if (!on) { sb.AppendLine($"  {label} {target}: OFF the NavMesh"); return; }
        var path = new NavMeshPath();
        NavMesh.CalculatePath(from, h.position, f, path);
        sb.AppendLine($"  {label} {target}: on mesh, path {path.status}");
    }

    static Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat");
    static void Write(string s) => System.IO.File.WriteAllText(ReportPath, s);

    // ===================================================================== shared helpers
    static GameObject Make(Transform parent, string name, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale,
                           Material mat, bool keepBoxCollider)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, rot);
        g.transform.localScale = scale;
        g.layer = 0;
        if (!keepBoxCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
        else if (type == PrimitiveType.Cylinder)
        {
            Object.DestroyImmediate(g.GetComponent<Collider>());
            var bc = g.AddComponent<BoxCollider>();
            bc.size = new Vector3(1f, 2f, 1f);      // cylinder mesh is 1 x 2 x 1
        }
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        if (keepBoxCollider) Physics.SyncTransforms();
        return g;
    }

    // ===================================================================== PART 1: glow plants
    struct Face { public Bounds b; public Vector3 n; public float u0, u1; public bool alongX; }
    struct Clump { public int face; public float u, y, w; }
    struct RailClump { public int rail; public float s, w; }

    static int longMade, shortWall, shortRail, tipCount, bulbCount;

    static void BuildGlowPlants()
    {
        glowRoot = new GameObject("GlowPlants").transform;
        glowRoot.position = Vector3.zero;
        var mod = glowRoot.gameObject.AddComponent<NavMeshModifier>();
        mod.ignoreFromBuild = true;     // Mode: Remove Object
        mod.applyToChildren = true;
        Log.AppendLine($"GlowPlants NavMeshModifier: ignoreFromBuild={mod.ignoreFromBuild}, applyToChildren={mod.applyToChildren}");

        // Upper-wall faces inside the atrium, vertical faces only.
        var faces = new List<Face>();
        foreach (var n in new[] { "Wall_East", "Wall_North_W", "Wall_North_E", "Wall_North_Lintel", "Wall_West_Upper", "Wall_West_Lower", "Wall_South_West", "Wall_South_East" })
        {
            var g = GameObject.Find("Atrium/" + n);
            if (g == null) continue;
            var b = g.GetComponent<Collider>().bounds;
            bool alongX = b.size.x > b.size.z;
            Vector3 normal = alongX ? new Vector3(0, 0, Mathf.Sign(30f - b.center.z)) : new Vector3(Mathf.Sign(25f - b.center.x), 0, 0);
            float u0 = (alongX ? b.min.x : b.min.z) + 0.6f, u1 = (alongX ? b.max.x : b.max.z) - 0.6f;
            if (u1 > u0) faces.Add(new Face { b = b, n = normal, u0 = u0, u1 = u1, alongX = alongX });
        }
        float faceTotal = 0; foreach (var f in faces) faceTotal += f.u1 - f.u0;

        // Wall clumps: a handful of centres, each with an uneven weight, so plants gather instead of spacing out evenly.
        var clumps = new List<Clump>();
        for (int i = 0; i < 8; i++)
        {
            float pick = R(0, faceTotal), acc = 0; int fi = 0;
            for (int k = 0; k < faces.Count; k++) { acc += faces[k].u1 - faces[k].u0; if (pick <= acc) { fi = k; break; } }
            float w = R(0.15f, 1f); w *= w;
            clumps.Add(new Clump { face = fi, u = R(faces[fi].u0, faces[fi].u1), y = R(10.0f, 11.8f), w = w });
        }
        // Rail clumps along the three catwalk top rails.
        var rails = new List<(Transform t, Vector3 outward, float len)>();
        void AddRail(string p, Vector3 o) { var g = GameObject.Find(p); if (g != null) rails.Add((g.transform, o, g.transform.localScale.z)); }
        AddRail("Railings/Rail_North_Top", new Vector3(0, 0, -1));
        AddRail("Railings/Rail_East_Top", new Vector3(-1, 0, 0));
        AddRail("Railings/Rail_Ramp_Top", new Vector3(-1, 0, 0));
        float railTotal = 0; foreach (var r in rails) railTotal += r.len;
        var railClumps = new List<RailClump>();
        for (int i = 0; i < 5; i++)
        {
            float pick = R(0, railTotal), acc = 0; int ri = 0;
            for (int k = 0; k < rails.Count; k++) { acc += rails[k].len; if (pick <= acc) { ri = k; break; } }
            float w = R(0.15f, 1f); w *= w;
            railClumps.Add(new RailClump { rail = ri, s = R(-rails[ri].len / 2 + 0.5f, rails[ri].len / 2 - 0.5f), w = w });
        }

        longMade = shortWall = shortRail = tipCount = bulbCount = 0;
        int attempts;

        // 18 long plants (3-6 m, 0.05 wide) from the upper walls.
        for (attempts = 0; attempts < 4000 && longMade < 18; attempts++)
        {
            if (TryWallPlant(faces, clumps, longPlant: true, name: $"GlowPlant_L{longMade + 1:00}")) longMade++;
        }
        // 15 short plants (0.5-1.2 m, 0.04 wide) from the same walls.
        for (attempts = 0; attempts < 4000 && shortWall < 15; attempts++)
        {
            if (TryWallPlant(faces, clumps, longPlant: false, name: $"GlowPlant_S{shortWall + 1:00}")) shortWall++;
        }
        // 15 short plants from the catwalk railings.
        for (attempts = 0; attempts < 4000 && shortRail < 15; attempts++)
        {
            var rc = PickWeighted(railClumps);
            var rail = rails[rc.rail];
            float s = Mathf.Clamp(rc.s + R(-0.9f, 0.9f), -rail.len / 2 + 0.25f, rail.len / 2 - 0.25f);
            Vector3 top = rail.t.position + rail.t.forward * s + rail.outward * 0.1f;
            if (TryPlant($"GlowPlant_S{15 + shortRail + 1:00}", top, R(0.5f, 1.2f), 0.04f, false)) shortRail++;
        }
        if (longMade < 18) Log.AppendLine($"  SHORTFALL: long plants {longMade} of 18");
        if (shortWall < 15) Log.AppendLine($"  SHORTFALL: short wall plants {shortWall} of 15");
        if (shortRail < 15) Log.AppendLine($"  SHORTFALL: short rail plants {shortRail} of 15");
        Log.AppendLine($"GLOW PLANTS: long {longMade}, short {shortWall + shortRail} (walls {shortWall}, railings {shortRail}), " +
                       $"tips {tipCount}, extra stem bulbs {bulbCount}, objects under GlowPlants {glowRoot.childCount}");
    }

    static RailClump PickWeighted(List<RailClump> list)
    {
        float t = 0; foreach (var c in list) t += c.w;
        float p = R(0, t), a = 0;
        foreach (var c in list) { a += c.w; if (p <= a) return c; }
        return list[list.Count - 1];
    }

    static bool TryWallPlant(List<Face> faces, List<Clump> clumps, bool longPlant, string name)
    {
        float t = 0; foreach (var c in clumps) t += c.w;
        float p = R(0, t), a = 0; var cl = clumps[0];
        foreach (var c in clumps) { a += c.w; if (p <= a) { cl = c; break; } }
        var f = faces[cl.face];
        float u = Mathf.Clamp(cl.u + R(-1.0f, 1.0f), f.u0, f.u1);
        float yMin = Mathf.Max(f.b.min.y, 9.5f), yMax = Mathf.Min(f.b.max.y, 12f);
        if (yMax <= yMin) return false;
        float y = Mathf.Clamp(cl.y + R(-0.9f, 0.9f), yMin, yMax);
        Vector3 onWall = f.alongX
            ? new Vector3(u, y, f.n.z > 0 ? f.b.max.z : f.b.min.z)
            : new Vector3(f.n.x > 0 ? f.b.max.x : f.b.min.x, y, u);
        Vector3 top = onWall + f.n * 0.1f;                 // 0.1 m out from the vertical wall face
        return longPlant ? TryPlant(name, top, R(3.0f, 6.0f), 0.05f, true) : TryPlant(name, top, R(0.5f, 1.2f), 0.04f, false);
    }

    // A thin hanging cylinder with a glowing tip, and (for about half the long plants) one or two more bulbs on the stem.
    static bool TryPlant(string name, Vector3 top, float length, float width, bool longPlant)
    {
        var rot = Quaternion.Euler(R(-6f, 6f), 0, R(-6f, 6f));
        Vector3 up = rot * Vector3.up;
        Vector3 bottom = top - up * length;
        float stemR = width / 2f + 0.01f;
        if (Physics.CheckCapsule(top - up * 0.05f, bottom, stemR, ~0, QueryTriggerInteraction.Ignore)) return false;

        float tipD = R(0.12f, 0.25f);
        if (Physics.CheckSphere(bottom, tipD / 2f + 0.01f, ~0, QueryTriggerInteraction.Ignore)) return false;

        var bulbs = new List<(Vector3 pos, float d)>();
        if (longPlant && rng.NextDouble() < 0.5)
        {
            int n = rng.Next(1, 3);
            for (int i = 0; i < n; i++)
            {
                float d = R(0.12f, 0.25f);
                Vector3 pos = top - up * (length * R(0.25f, 0.85f));
                if (Physics.CheckSphere(pos, d / 2f + 0.01f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bulbs.Add((pos, d));
            }
        }

        // Cylinder primitive is 2 m tall at scale 1, so scale.y = length / 2.
        Make(glowRoot, name, PrimitiveType.Cylinder, top - up * (length / 2f), rot, new Vector3(width, length / 2f, width), mMoss, false);
        Make(glowRoot, name + "_tip", PrimitiveType.Sphere, bottom, Quaternion.identity, Vector3.one * tipD, mFungus, false);
        tipCount++;
        for (int i = 0; i < bulbs.Count; i++)
        {
            Make(glowRoot, $"{name}_bulb{i + 1}", PrimitiveType.Sphere, bulbs[i].pos, Quaternion.identity, Vector3.one * bulbs[i].d, mFungus, false);
            bulbCount++;
        }
        return true;
    }

    // ===================================================================== PART 2: lab props
    class Room
    {
        public int idx;
        public float x0, x1, z0, z1, top, wallTop;
        public float gx0, gx1;       // doorway gap in the Front_ wall row
        public Vector3 hide;
        public int props, moss, clusterSpheres, plantParts;
        public List<string> propNames = new List<string>();
    }

    static List<Room> FindRooms(StringBuilder log)
    {
        var rooms = new List<Room>();
        Bounds B(string p) => GameObject.Find(p).GetComponent<Collider>().bounds;
        var west = B("Labs/Wall_West"); var east = B("Labs/Wall_East_N"); var north = B("Labs/Wall_North");
        var floor = B("Labs/Floor");
        var d = new[] { B("Labs/Divider_1"), B("Labs/Divider_2"), B("Labs/Divider_3") };
        var fr = new[] { B("Labs/Front_1"), B("Labs/Front_2"), B("Labs/Front_3"), B("Labs/Front_4"), B("Labs/Front_5") };
        float[] xs0 = { west.max.x, d[0].max.x, d[1].max.x, d[2].max.x };
        float[] xs1 = { d[0].min.x, d[1].min.x, d[2].min.x, east.min.x };
        for (int i = 0; i < 4; i++)
        {
            var r = new Room
            {
                idx = i + 1, x0 = xs0[i], x1 = xs1[i], z0 = fr[1].max.z, z1 = north.min.z,
                top = floor.max.y, wallTop = north.max.y,
                gx0 = fr[i].max.x, gx1 = fr[i + 1].min.x,
                hide = GameObject.Find($"Markers/HideSpots/HideSpot_{i + 1:00}").transform.position
            };
            rooms.Add(r);
            log.AppendLine($"Room {r.idx}: X {r.x0:F2}..{r.x1:F2}, Z {r.z0:F2}..{r.z1:F2}, floor Y {r.top:F2}, wall top Y {r.wallTop:F2}, " +
                           $"doorway gap X {r.gx0:F2}..{r.gx1:F2}, HideSpot {r.hide}");
        }
        return rooms;
    }

    static void BuildLabProps()
    {
        labRoot = new GameObject("LabProps").transform;
        labRoot.position = Vector3.zero;
        var rooms = FindRooms(Log);
        var lighting = GameObject.Find("Lighting");
        foreach (var r in rooms)
        {
            Furnish(r);
            Moss(r);
            FungusClusterAndLight(r, lighting.transform);
            ShortPlant(r);
            Log.AppendLine($"ROOM {r.idx}: props {r.props} [{string.Join(", ", r.propNames)}], moss patches {r.moss}, " +
                           $"fungus cluster spheres {r.clusterSpheres}, wall-top plant parts {r.plantParts}");
        }
        Log.AppendLine($"LAB PROPS: objects under LabProps {labRoot.childCount}");
    }

    // ---- footprint maths (2D, yaw only) ----
    static void Axes(float yawDeg, out Vector2 ax, out Vector2 az)
    {
        float a = yawDeg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        ax = new Vector2(c, -s); az = new Vector2(s, c);
    }
    static bool InsideRoom(Room r, float cx, float cz, float hx, float hz, float yaw)
    {
        Axes(yaw, out var ax, out var az);
        float ex = Mathf.Abs(ax.x) * hx + Mathf.Abs(az.x) * hz, ez = Mathf.Abs(ax.y) * hx + Mathf.Abs(az.y) * hz;
        return cx - ex >= r.x0 - 1e-3f && cx + ex <= r.x1 + 1e-3f && cz - ez >= r.z0 - 1e-3f && cz + ez <= r.z1 + 1e-3f;
    }
    static float DistToObb(Vector2 p, float cx, float cz, float hx, float hz, float yaw)
    {
        Axes(yaw, out var ax, out var az);
        Vector2 l = p - new Vector2(cx, cz);
        float u = Vector2.Dot(l, ax), v = Vector2.Dot(l, az);
        float dx = Mathf.Max(Mathf.Abs(u) - hx, 0), dz = Mathf.Max(Mathf.Abs(v) - hz, 0);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
    static bool ObbOverlapsRect(float cx, float cz, float hx, float hz, float yaw, float rx0, float rx1, float rz0, float rz1)
    {
        Axes(yaw, out var ax, out var az);
        float ex = Mathf.Abs(ax.x) * hx + Mathf.Abs(az.x) * hz, ez = Mathf.Abs(ax.y) * hx + Mathf.Abs(az.y) * hz;
        if (cx + ex < rx0 || cx - ex > rx1 || cz + ez < rz0 || cz - ez > rz1) return false;     // AABB axes
        Vector2 rc = new Vector2((rx0 + rx1) / 2, (rz0 + rz1) / 2), rh = new Vector2((rx1 - rx0) / 2, (rz1 - rz0) / 2);
        foreach (var axis in new[] { ax, az })                                                   // OBB axes
        {
            float rad = Mathf.Abs(axis.x) * rh.x + Mathf.Abs(axis.y) * rh.y;
            float dist = Mathf.Abs(Vector2.Dot(rc - new Vector2(cx, cz), axis));
            float obb = (axis == ax) ? hx : hz;
            if (dist > rad + obb) return false;
        }
        return true;
    }
    // Rectangle in front of the doorway, from the wall line in to the hide spot, so the way to it stays clear.
    static bool InLane(Room r, float cx, float cz, float hx, float hz, float yaw) =>
        ObbOverlapsRect(cx, cz, hx, hz, yaw, r.gx0 - 0.15f, r.gx1 + 0.15f, r.z0 - 0.3f, r.hide.z);

    static bool PropOK(Room r, float cx, float cz, float hx, float hz, float yaw, float cy, float hy, Quaternion rot)
    {
        if (!InsideRoom(r, cx, cz, hx, hz, yaw)) return false;
        if (InLane(r, cx, cz, hx, hz, yaw)) return false;
        if (DistToObb(new Vector2(r.hide.x, r.hide.z), cx, cz, hx, hz, yaw) < 1.55f) return false;   // 1.5 m clear radius + margin
        return !Physics.CheckBox(new Vector3(cx, cy, cz), new Vector3(hx - 0.01f, hy - 0.01f, hz - 0.01f), rot, ~0, QueryTriggerInteraction.Ignore);
    }

    static void Furnish(Room r)
    {
        string P = $"R{r.idx}_";
        // Long lab table against a side wall, long axis along the wall.
        for (int a = 0; a < 300; a++)
        {
            float L = R(2.2f, 2.6f), depth = 0.8f, h = 0.85f;
            bool left = rng.NextDouble() < 0.5;
            float cx = left ? r.x0 + 0.05f + depth / 2 : r.x1 - 0.05f - depth / 2;
            float cz = R(r.z0 + 0.1f + L / 2, r.z1 - 0.1f - L / 2);
            if (!PropOK(r, cx, cz, depth / 2, L / 2, 0, r.top + h / 2, h / 2, Quaternion.identity)) continue;
            Add(r, "Table", PrimitiveType.Cube, new Vector3(cx, r.top + h / 2, cz), Quaternion.identity, new Vector3(depth, h, L), mRust);
            break;
        }
        // Overturned table: same size, rolled onto its side, away from the walls.
        for (int a = 0; a < 400; a++)
        {
            float L = R(2.2f, 2.6f), w = 0.8f, h = 0.85f;
            float yaw = R(0, 360), roll = R(82f, 98f);
            float cx = R(r.x0 + 0.8f, r.x1 - 0.8f), cz = R(r.z0 + 1.0f, r.z1 - 0.8f);
            float hx = L / 2, hz = h / 2;              // footprint after the roll: length x original height
            var rot = Quaternion.Euler(roll, yaw, 0);
            float cy = r.top + w / 2 + 0.02f;
            if (!PropOK(r, cx, cz, hx, hz, yaw, cy, w / 2, rot)) continue;
            Add(r, "TableOverturned", PrimitiveType.Cube, new Vector3(cx, cy, cz), rot, new Vector3(L, h, w), mRust);
            break;
        }
        // 2-3 shelves / cabinets along the back wall.
        int shelves = rng.Next(2, 4), madeShelves = 0;
        for (int a = 0; a < 600 && madeShelves < shelves; a++)
        {
            float W = R(1.0f, 1.6f), H = R(1.8f, 2.2f), D = R(0.4f, 0.5f);
            float cx = R(r.x0 + 0.1f + W / 2, r.x1 - 0.1f - W / 2), cz = r.z1 - 0.05f - D / 2;
            if (!PropOK(r, cx, cz, W / 2, D / 2, 0, r.top + H / 2, H / 2, Quaternion.identity)) continue;
            Add(r, madeShelves % 2 == 0 ? "Shelf" : "Cabinet", PrimitiveType.Cube, new Vector3(cx, r.top + H / 2, cz),
                Quaternion.identity, new Vector3(W, H, D), madeShelves % 2 == 0 ? mConcrete : mRust);
            madeShelves++;
        }
        // 2-3 crates and barrels against the walls.
        int cb = rng.Next(2, 4), madeCb = 0;
        for (int a = 0; a < 800 && madeCb < cb; a++)
        {
            bool barrel = rng.NextDouble() < 0.5;
            int side = rng.Next(3);                     // 0 left, 1 right, 2 back
            if (barrel)
            {
                float rad = R(0.28f, 0.35f), h = R(0.9f, 1.1f);
                float cx, cz;
                if (side == 0) { cx = r.x0 + 0.05f + rad; cz = R(r.z0 + 0.3f + rad, r.z1 - 0.1f - rad); }
                else if (side == 1) { cx = r.x1 - 0.05f - rad; cz = R(r.z0 + 0.3f + rad, r.z1 - 0.1f - rad); }
                else { cz = r.z1 - 0.05f - rad; cx = R(r.x0 + 0.1f + rad, r.x1 - 0.1f - rad); }
                if (!PropOK(r, cx, cz, rad, rad, 0, r.top + h / 2, h / 2, Quaternion.identity)) continue;
                Add(r, "Barrel", PrimitiveType.Cylinder, new Vector3(cx, r.top + h / 2, cz), Quaternion.identity, new Vector3(rad * 2, h / 2, rad * 2), mRust);
            }
            else
            {
                float s = R(0.6f, 0.9f);
                float cx, cz;
                if (side == 0) { cx = r.x0 + 0.05f + s / 2; cz = R(r.z0 + 0.3f + s / 2, r.z1 - 0.1f - s / 2); }
                else if (side == 1) { cx = r.x1 - 0.05f - s / 2; cz = R(r.z0 + 0.3f + s / 2, r.z1 - 0.1f - s / 2); }
                else { cz = r.z1 - 0.05f - s / 2; cx = R(r.x0 + 0.1f + s / 2, r.x1 - 0.1f - s / 2); }
                if (!PropOK(r, cx, cz, s / 2, s / 2, 0, r.top + s / 2, s / 2, Quaternion.identity)) continue;
                Add(r, "Crate", PrimitiveType.Cube, new Vector3(cx, r.top + s / 2, cz), Quaternion.identity, Vector3.one * s, madeCb % 2 == 0 ? mConcrete : mRust);
            }
            madeCb++;
        }
        // 3 pieces of rubble: tiny tilted cubes near the walls.
        int rub = 0;
        for (int a = 0; a < 800 && rub < 3; a++)
        {
            float sx = R(0.08f, 0.2f), sy = R(0.08f, 0.2f), sz = R(0.08f, 0.2f);
            float yaw = R(0, 360);
            var rot = Quaternion.Euler(R(-35f, 35f), yaw, R(-35f, 35f));
            float cx = R(r.x0 + 0.3f, r.x1 - 0.3f), cz = R(r.z0 + 0.6f, r.z1 - 0.3f);
            bool nearWall = cx - r.x0 < 0.9f || r.x1 - cx < 0.9f || r.z1 - cz < 0.9f;
            if (!nearWall) continue;
            float ext = 0.5f * Mathf.Max(sx, sy, sz) * 1.4f;
            // The space check uses an upright bounding box: a tilted box would dip into the floor and always fail.
            if (!PropOK(r, cx, cz, ext, ext, yaw, r.top + ext, ext, Quaternion.identity)) continue;
            Add(r, "Rubble", PrimitiveType.Cube, new Vector3(cx, r.top + ext, cz), rot, new Vector3(sx, sy, sz), mConcrete);
            rub++;
        }
    }

    static void Add(Room r, string kind, PrimitiveType type, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        r.props++;
        string name = $"R{r.idx}_{kind}_{r.props:00}";
        r.propNames.Add(kind);
        Make(labRoot, name, type, pos, rot, scale, mat, keepBoxCollider: true);
    }

    // ---- 5-6 moss patches per room ----
    static void Moss(Room r)
    {
        int want = rng.Next(5, 7), made = 0;
        var placed = new List<Vector3>();   // x, z, radius
        for (int a = 0; a < 2000 && made < want; a++)
        {
            float w = R(0.5f, 1.4f), d = R(0.5f, 1.4f), yaw = R(0, 360);
            float rad = 0.5f * Mathf.Sqrt(w * w + d * d);
            float cx = R(r.x0 + rad + 0.15f, r.x1 - rad - 0.15f), cz = R(r.z0 + rad + 0.15f, r.z1 - rad - 0.15f);
            if (r.x1 - r.x0 < 2 * (rad + 0.15f) || r.z1 - r.z0 < 2 * (rad + 0.15f)) continue;
            if (InLane(r, cx, cz, rad, rad, 0)) continue;
            if ((r.hide.x - cx) * (r.hide.x - cx) + (r.hide.z - cz) * (r.hide.z - cz) < (rad + 0.8f) * (rad + 0.8f)) continue;
            bool close = false;
            foreach (var p in placed) if ((p.x - cx) * (p.x - cx) + (p.y - cz) * (p.y - cz) < (rad + p.z + 0.05f) * (rad + p.z + 0.05f)) { close = true; break; }
            if (close) continue;
            if (Physics.CheckBox(new Vector3(cx, r.top + 0.3f, cz), new Vector3(w / 2 + 0.1f, 0.25f, d / 2 + 0.1f),
                                 Quaternion.Euler(0, yaw, 0), ~0, QueryTriggerInteraction.Ignore)) continue;
            Make(labRoot, $"R{r.idx}_Moss_{made + 1:00}", PrimitiveType.Cube, new Vector3(cx, r.top + 0.015f, cz),
                 Quaternion.Euler(0, yaw, 0), new Vector3(w, 0.02f, d), mMoss, false);
            placed.Add(new Vector3(cx, cz, rad));
            made++;
        }
        r.moss = made;
        if (made < want) Log.AppendLine($"  SHORTFALL: room {r.idx} moss {made} of {want}");
    }

    // ---- fungus cluster on a side wall, with a dim light 2 m up beside it ----
    static void FungusClusterAndLight(Room r, Transform lighting)
    {
        bool left = r.idx % 2 == 1;                       // rooms 1 and 3 use the left wall, 2 and 4 the right
        float faceX = left ? r.x0 : r.x1;
        Vector3 n = left ? Vector3.right : Vector3.left;
        float zc = 0, yc = 0;
        int made = 0, want = rng.Next(4, 6);
        bool found = false;
        for (int attempt = 0; attempt < 60 && !found; attempt++)
        {
            zc = R(r.z0 + 2.6f, r.z1 - 1.8f);
            yc = r.top + R(1.2f, 1.7f);
            // The cluster must not touch a prop. The wall it sits on is ignored, otherwise every sphere would "collide".
            found = FreeIgnoringWalls(new Vector3(faceX + n.x * 0.3f, yc, zc), 0.5f);
        }
        for (int a = 0; a < 200 && made < want; a++)
        {
            float d = R(0.1f, 0.3f);
            Vector3 pos = new Vector3(faceX + n.x * 0.05f, yc + R(-0.25f, 0.25f), zc + R(-0.3f, 0.3f));
            if (!FreeIgnoringWalls(pos, d / 2f + 0.02f)) continue;
            Make(labRoot, $"R{r.idx}_Fungus_{made + 1:00}", PrimitiveType.Sphere, pos, Quaternion.identity, Vector3.one * d, mFungus, false);
            made++;
        }
        r.clusterSpheres = made;
        if (made < want) Log.AppendLine($"  SHORTFALL: room {r.idx} fungus spheres {made} of {want}");

        // One dim baked point light, 2 m up the wall, 0.6 m out, beside the cluster.
        string lname = $"Fungus_Room_{r.idx:00}";
        if (lighting.Find(lname) == null)
        {
            var go = new GameObject(lname);
            go.transform.SetParent(lighting, false);
            go.transform.position = new Vector3(faceX + n.x * 0.6f, r.top + 2.0f, zc);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            ColorUtility.TryParseHtmlString("#3CFFB0", out var col);
            l.color = col; l.intensity = 1.5f; l.range = 7f;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Baked;
            go.AddComponent<UniversalAdditionalLightData>();
            Log.AppendLine($"  {lname}: {go.transform.position} (cluster on the {(left ? "west" : "east")} wall at Z {zc:F2})");
        }
    }

    static bool FreeIgnoringWalls(Vector3 p, float radius)
    {
        foreach (var c in Physics.OverlapSphere(p, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            string n = c.gameObject.name;
            if (n.StartsWith("Wall") || n.StartsWith("Front_") || n.StartsWith("Divider_") || n == "Floor") continue;
            return false;
        }
        return true;
    }

    // ---- one short plant hanging from the top of a high wall (the walls are 3 m high; there is no ceiling) ----
    static void ShortPlant(Room r)
    {
        for (int a = 0; a < 400; a++)
        {
            int wall = rng.Next(3);                         // 0 west wall, 1 east wall, 2 back wall
            float yTop = r.wallTop - 0.03f;
            Vector3 top;
            if (wall == 0) top = new Vector3(r.x0 + 0.1f, yTop, R(r.z0 + 0.8f, r.z1 - 0.8f));
            else if (wall == 1) top = new Vector3(r.x1 - 0.1f, yTop, R(r.z0 + 0.8f, r.z1 - 0.8f));
            else top = new Vector3(R(r.x0 + 0.8f, r.x1 - 0.8f), yTop, r.z1 - 0.1f);

            float length = R(0.5f, 1.2f);
            var rot = Quaternion.Euler(R(-6f, 6f), 0, R(-6f, 6f));
            Vector3 up = rot * Vector3.up, bottom = top - up * length;
            if (Physics.CheckCapsule(top - up * 0.05f, bottom, 0.03f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float tipD = R(0.12f, 0.25f);
            if (Physics.CheckSphere(bottom, tipD / 2f + 0.01f, ~0, QueryTriggerInteraction.Ignore)) continue;
            Make(labRoot, $"R{r.idx}_Plant", PrimitiveType.Cylinder, top - up * (length / 2f), rot, new Vector3(0.04f, length / 2f, 0.04f), mMoss, false);
            Make(labRoot, $"R{r.idx}_Plant_tip", PrimitiveType.Sphere, bottom, Quaternion.identity, Vector3.one * tipD, mFungus, false);
            r.plantParts = 2;
            return;
        }
        Log.AppendLine($"  SHORTFALL: room {r.idx} wall-top plant not placed");
    }
}
