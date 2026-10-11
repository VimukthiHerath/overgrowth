using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RailingBuilder
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\D--Unity-overgrowth\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\railing_report.txt";
    const float Inset = 0.05f;   // posts sit just inside the walking surface edge
    const float MaxSpacing = 2f;

    static Transform root;
    static int count;
    static readonly StringBuilder Log = new StringBuilder();

    [MenuItem("Tools/Build Catwalk Railings")]
    public static void Build()
    {
        if (GameObject.Find("Railings") != null)
        {
            System.IO.File.WriteAllText(ReportPath, "'Railings' already exists; nothing created.");
            return;
        }

        var wn = GameObject.Find("Catwalk/Walk_North").transform;
        var we = GameObject.Find("Catwalk/Walk_East").transform;
        var rp = GameObject.Find("Catwalk/Ramp").transform;

        root = new GameObject("Railings").transform;
        root.position = Vector3.zero;
        count = 0;

        // ---- Walk_North, south edge (open air over the atrium) ----
        float yN = wn.position.y + wn.localScale.y / 2f;                      // walking surface
        float zSouth = wn.position.z - wn.localScale.z / 2f + Inset;           // just inside the south edge
        float xWest = wn.position.x - wn.localScale.x / 2f + Inset;            // wall face at west end
        float xCorner = we.position.x - we.localScale.x / 2f + Inset;          // where Walk_East's west edge begins
        Run("North", new Vector3(xWest, yN, zSouth), new Vector3(xCorner, yN, zSouth), includeStart: true);

        // ---- Walk_East, west edge (corner post already placed by North) ----
        float yE = we.position.y + we.localScale.y / 2f;
        float zEastEnd = we.position.z - we.localScale.z / 2f;                 // where the ramp meets the walkway
        Run("East", new Vector3(xCorner, yE, zSouth), new Vector3(xCorner, yE, zEastEnd), includeStart: false);

        // ---- Ramp, west edge, following the slope ----
        Vector3 fwd = rp.forward, up = rp.up, right = rp.right;
        float L = rp.localScale.z, W = rp.localScale.x, T = rp.localScale.y;
        Vector3 west = -right * (W / 2f - Inset);
        Vector3 bottom = rp.position - fwd * (L / 2f) + up * (T / 2f) + west;
        Vector3 top = rp.position + fwd * (L / 2f) + up * (T / 2f) + west;
        RampRun(bottom, top);

        Log.AppendLine($"Walk_North surface Y={yN:F3}; south edge z={zSouth - Inset:F2}; x {xWest - Inset:F2}..{xCorner - Inset:F2}");
        Log.AppendLine($"Walk_East west edge x={xCorner - Inset:F2}; z {zSouth - Inset:F2}..{zEastEnd:F2}");
        Log.AppendLine($"Ramp: slope {Mathf.Atan2(top.y - bottom.y, Mathf.Abs(top.z - bottom.z)) * Mathf.Rad2Deg:F2} deg; bottom {bottom}; top {top}");
        Log.AppendLine($"Railing objects created: {count}");
        EditorSceneManager.MarkAllScenesDirty();
        System.IO.File.WriteAllText(ReportPath, Log.ToString());
    }

    // Flat run: posts spaced <= 2 m, plus a top and mid rail.
    static void Run(string label, Vector3 a, Vector3 b, bool includeStart)
    {
        float len = Vector3.Distance(a, b);
        int segs = Mathf.CeilToInt(len / MaxSpacing);
        int idx = 1;
        for (int k = includeStart ? 0 : 1; k <= segs; k++)
        {
            Vector3 p = Vector3.Lerp(a, b, k / (float)segs);
            Make($"Post_{label}_{idx++:00}", p + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0.1f, 1f, 0.1f));
        }
        Rail($"Rail_{label}_Top", a + Vector3.up * 1.0f, b + Vector3.up * 1.0f);
        Rail($"Rail_{label}_Mid", a + Vector3.up * 0.5f, b + Vector3.up * 0.5f);
        Log.AppendLine($"{label}: length {len:F2} m, {idx - 1} posts (spacing {len / segs:F2} m)");
    }

    // Sloped run: posts stay vertical, rails are rotated to the slope. The top end is left to the
    // Walk_East run's last post so no post is duplicated at the ramp/walkway joint.
    static void RampRun(Vector3 bottom, Vector3 top)
    {
        float len = Vector3.Distance(bottom, top);
        int segs = Mathf.CeilToInt(len / MaxSpacing);
        for (int k = 0; k < segs; k++)
        {
            Vector3 p = Vector3.Lerp(bottom, top, k / (float)segs);
            Make($"Post_Ramp_{k + 1:00}", p + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0.1f, 1f, 0.1f));
        }
        Rail("Rail_Ramp_Top", bottom + Vector3.up * 1.0f, top + Vector3.up * 1.0f);
        Rail("Rail_Ramp_Mid", bottom + Vector3.up * 0.5f, top + Vector3.up * 0.5f);
        Log.AppendLine($"Ramp: slope length {len:F2} m, {segs} posts (spacing {len / segs:F2} m)");
    }

    static void Rail(string name, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        Make(name, (a + b) / 2f, Quaternion.LookRotation(d.normalized), new Vector3(0.1f, 0.1f, d.magnitude));
    }

    static void Make(string name, Vector3 pos, Quaternion rot, Vector3 scale)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(root, false);
        g.transform.SetPositionAndRotation(pos, rot);
        g.transform.localScale = scale;
        g.layer = 0; // Default, deliberately not Ground
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        count++;
    }

    [MenuItem("Tools/Build Kill Plane")]
    public static void BuildKillPlane()
    {
        var sb = new StringBuilder();
        if (GameObject.Find("KillPlane") != null) { System.IO.File.WriteAllText(ReportPath.Replace("railing", "killplane"), "KillPlane already exists."); return; }

        var safety = GameObject.Find("Safety");
        if (safety == null) { safety = new GameObject("Safety"); safety.transform.position = Vector3.zero; }

        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "KillPlane";
        g.transform.SetParent(safety.transform, false);
        g.transform.position = new Vector3(40, -20, 25);
        g.transform.localScale = new Vector3(300, 1, 300);

        Object.DestroyImmediate(g.GetComponent<MeshRenderer>());
        var bc = g.GetComponent<BoxCollider>();
        bc.isTrigger = true;

        var kp = g.AddComponent<KillPlane>();
        var spawn = GameObject.Find("Markers/Spawns/PlayerSpawn");
        kp.respawnPoint = spawn != null ? spawn.transform : null;
        EditorUtility.SetDirty(kp);
        EditorSceneManager.MarkAllScenesDirty();

        sb.AppendLine($"KillPlane at {g.transform.position}, scale {g.transform.localScale}, parent={g.transform.parent.name}");
        sb.AppendLine($"MeshRenderer present: {g.GetComponent<MeshRenderer>() != null}; trigger={bc.isTrigger}; respawnPoint={(kp.respawnPoint ? kp.respawnPoint.name : "NULL")}");
        System.IO.File.WriteAllText(ReportPath.Replace("railing", "killplane"), sb.ToString());
    }
}
