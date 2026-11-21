using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FungusClusters
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\585474fdf4e68b73\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\fungus_report.txt";
    const string MaterialPath = "Assets/_Project/Materials/M_Fungus.mat";
    const float SearchRadius = 5f;     // nearest wall must be within this distance of the light
    const float SurfaceOffset = 0.05f; // clusters sit this far out from the wall surface
    const float LightOffset = 0.6f;    // the light is moved this far out from the wall surface
    const int Seed = 4242;

    [MenuItem("Tools/Fungus - Place Clusters")]
    public static void Place()
    {
        var sb = new StringBuilder();
        if (GameObject.Find("FungusClusters") != null)
        {
            Write(sb.AppendLine("'FungusClusters' already exists; nothing done."));
            return;
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null) { Write(sb.AppendLine("M_Fungus not found.")); return; }

        Physics.SyncTransforms();
        var root = new GameObject("FungusClusters").transform;
        root.position = Vector3.zero;
        // Mode "Remove Object" is ignoreFromBuild; with Apply To Children, a NavMesh bake never sees the decoration.
        var mod = root.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
        mod.ignoreFromBuild = true;
        mod.applyToChildren = true;
        sb.AppendLine($"NavMeshModifier on FungusClusters: ignoreFromBuild={mod.ignoreFromBuild}, applyToChildren={mod.applyToChildren}");

        int totalPrims = 0, placedLights = 0;
        for (int i = 1; i <= 9; i++)
        {
            string tag = i.ToString("00");
            var lightGo = GameObject.Find($"Lighting/Fungus_Light_{tag}");
            if (lightGo == null) { sb.AppendLine($"Fungus_Light_{tag}: NOT FOUND"); continue; }
            Vector3 lp = lightGo.transform.position;

            if (!NearestWall(lp, SearchRadius, i, out var col, out var cp, out var normal, out float dist, out string tieNote))
            {
                // The radius is NOT widened. The wider look below is for the report only.
                float far = NearestWallDistance(lp, 10f, out string farName);
                string farText = far == float.MaxValue ? "none within 10 m" : $"{farName}, {far:F2} m";
                sb.AppendLine($"Fungus_Light_{tag} at {lp}: SKIPPED, no wall within {SearchRadius} m (nearest: {farText}). Light not moved.");
                continue;
            }

            // Build tangent axes for scattering the cluster on the wall face.
            Vector3 t1 = Vector3.Cross(normal, Vector3.up);
            if (t1.sqrMagnitude < 1e-4) t1 = Vector3.Cross(normal, Vector3.right);
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(normal, t1).normalized;

            var rng = new System.Random(Seed + i);
            int count = rng.Next(4, 7); // 4 to 6
            var kinds = new StringBuilder();
            int made = 0;
            for (int k = 0; k < count; k++)
            {
                Vector3 pos = cp;
                bool onWall = false;
                for (int tries = 0; tries < 12 && !onWall; tries++)
                {
                    float a = (float)(rng.NextDouble() * 0.7 - 0.35);
                    float b = (float)(rng.NextDouble() * 0.7 - 0.35);
                    Vector3 cand = cp + t1 * a + t2 * b;
                    // Keep the point over the wall face: a short ray back into the wall must hit this collider.
                    var ray = new Ray(cand + normal * 0.3f, -normal);
                    onWall = col.Raycast(ray, out var h, 0.6f);
                    if (onWall) pos = h.point;
                }
                if (!onWall) continue;

                bool capsule = rng.NextDouble() < 0.5;
                float s = (float)(0.1 + rng.NextDouble() * 0.25); // 0.10 to 0.35
                var g = GameObject.CreatePrimitive(capsule ? PrimitiveType.Capsule : PrimitiveType.Sphere);
                g.name = $"Fungus_{tag}_{(char)('a' + made)}";
                g.transform.SetParent(root, false);
                g.transform.position = pos + normal * SurfaceOffset;
                g.transform.rotation = capsule
                    ? Quaternion.FromToRotation(Vector3.up, normal)
                    : Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, 0f);
                g.transform.localScale = Vector3.one * s;
                g.layer = 0;
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.GetComponent<MeshRenderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
                kinds.Append(capsule ? "capsule " : "sphere ");
                made++;
            }

            Vector3 newLight = cp + normal * LightOffset;
            lightGo.transform.position = newLight;
            EditorUtility.SetDirty(lightGo.transform);
            placedLights++;
            totalPrims += made;
            sb.AppendLine($"Fungus_Light_{tag}: wall = {Path(col.transform)} (dist {dist:F2} m{tieNote}), normal {normal}, " +
                          $"surface point {cp}, {made} primitives [{kinds.ToString().Trim()}], light {lp} -> {newLight}");
        }

        EditorSceneManager.MarkAllScenesDirty();
        sb.AppendLine($"Lights with clusters: {placedLights}; primitives created: {totalPrims}");
        Write(sb);
    }

    [MenuItem("Tools/Fungus - Bake Lighting")]
    public static void Bake()
    {
        Lightmapping.BakeAsync();
    }

    static bool IsWall(string n) =>
        n.StartsWith("Wall") || n.StartsWith("Front_") || n.StartsWith("Divider_") ||
        n.StartsWith("Kennel_Wall") || n.StartsWith("Reactor_Wall") || n.Contains("_Wall_");

    // Nearest wall collider (walls only) to point p within radius. Ties (within 1 mm) go to the lower name.
    static bool NearestWall(Vector3 p, float radius, int lightNumber, out Collider best, out Vector3 point,
                            out Vector3 normal, out float dist, out string tieNote)
    {
        best = null; point = default; normal = default; dist = float.MaxValue; tieNote = "";
        var hits = Physics.OverlapSphere(p, radius, ~0, QueryTriggerInteraction.Ignore);
        var cands = new List<(Collider c, Vector3 cp, float d, Vector3 n)>();
        foreach (var c in hits)
        {
            if (!IsWall(c.gameObject.name)) continue;
            // Vertical side faces only: ClosestPoint can land on a wall's top face, which is not a wall surface.
            if (!(c is BoxCollider bc) || !SideFace(bc, p, out var cp, out var n)) continue;
            float d = Vector3.Distance(p, cp);
            if (d < 1e-4f) continue; // light is on the face itself; no usable offset direction
            cands.Add((c, cp, d, n));
        }
        if (cands.Count == 0) return false;
        float minD = float.MaxValue;
        foreach (var x in cands) minD = Mathf.Min(minD, x.d);
        var tied = cands.FindAll(x => x.d <= minD + 1e-3f);
        // Equally near walls are put in a fixed order by face normal (x, then z), and the light number picks
        // one: light n takes index (n - 1) mod tieCount, so neighbouring lights alternate sides.
        tied.Sort((a, b) => a.n.x != b.n.x ? a.n.x.CompareTo(b.n.x) : a.n.z.CompareTo(b.n.z));
        int pick = (lightNumber - 1) % tied.Count;
        var top = tied[pick];
        if (tied.Count > 1)
        {
            var names = new List<string>();
            foreach (var x in tied) names.Add(Path(x.c.transform));
            tieNote = $", tie between {tied.Count} equally near walls [{string.Join(" | ", names)}], light {lightNumber} takes index {pick}";
        }
        best = top.c; point = top.cp; dist = top.d; normal = top.n;
        return true;
    }

    // Closest point on the four vertical side faces of an axis-aligned wall box, with that face's outward normal.
    // Prefers faces the point is on the outer side of; if the point is over the wall's footprint, any face qualifies.
    static bool SideFace(BoxCollider bc, Vector3 p, out Vector3 point, out Vector3 normal)
    {
        var b = bc.bounds;
        float y = Mathf.Clamp(p.y, b.min.y, b.max.y);
        float cx = Mathf.Clamp(p.x, b.min.x, b.max.x);
        float cz = Mathf.Clamp(p.z, b.min.z, b.max.z);
        var faces = new (Vector3 pt, Vector3 n, bool outside)[]
        {
            (new Vector3(b.min.x, y, cz), Vector3.left,    p.x <= b.min.x),
            (new Vector3(b.max.x, y, cz), Vector3.right,   p.x >= b.max.x),
            (new Vector3(cx, y, b.min.z), Vector3.back,    p.z <= b.min.z),
            (new Vector3(cx, y, b.max.z), Vector3.forward, p.z >= b.max.z),
        };
        point = default; normal = default;
        float best = float.MaxValue;
        for (int pass = 0; pass < 2 && best == float.MaxValue; pass++)
            foreach (var f in faces)
            {
                if (pass == 0 && !f.outside) continue;
                float d = Vector3.Distance(p, f.pt);
                if (d < best) { best = d; point = f.pt; normal = f.n; }
            }
        return best < float.MaxValue;
    }

    [MenuItem("Tools/Fungus - Report Lights")]
    public static void ReportLights()
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= 10; i++)
        {
            var g = GameObject.Find($"Lighting/Fungus_Light_{i:00}");
            sb.AppendLine(g == null ? $"Fungus_Light_{i:00}: NOT FOUND" : $"Fungus_Light_{i:00}: {g.transform.position:F2}");
        }
        var fc = GameObject.Find("FungusClusters");
        sb.AppendLine(fc == null ? "FungusClusters: absent" : $"FungusClusters: present, {fc.transform.childCount} children");
        Write(sb);
    }

    static float NearestWallDistance(Vector3 p, float radius, out string name)
    {
        name = "none within " + radius + " m";
        float best = float.MaxValue;
        foreach (var c in Physics.OverlapSphere(p, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!IsWall(c.gameObject.name)) continue;
            if (!(c is BoxCollider bc) || !SideFace(bc, p, out var sp, out _)) continue;
            float d = Vector3.Distance(p, sp);
            if (d < best) { best = d; name = Path(c.transform); }
        }
        return best;
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static void Write(StringBuilder sb) => System.IO.File.WriteAllText(ReportPath, sb.ToString());
}
