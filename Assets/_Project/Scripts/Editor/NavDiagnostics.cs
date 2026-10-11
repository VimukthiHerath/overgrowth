using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class NavDiagnostics
{
    const string ReportPath =
        @"C:\Users\vimuk\AppData\Local\Temp\claude\D--Unity-overgrowth\ad71afcc-2d9d-4b90-bdbe-3df40d64038d\scratchpad\nav_report.txt";

    static readonly string[] Points =
    {
        "Markers/Spawns/PlayerSpawn", "Markers/Spawns/DogSpawn", "Markers/Spawns/ReactorGoal",
        "Markers/PatrolPoints/PatrolPoint_01", "Markers/PatrolPoints/PatrolPoint_02",
        "Markers/PatrolPoints/PatrolPoint_03", "Markers/PatrolPoints/PatrolPoint_04",
        "Markers/PatrolPoints/PatrolPoint_05",
        "Markers/CoverPoints/CoverPoint_01", "Markers/CoverPoints/CoverPoint_02",
        "Markers/CoverPoints/CoverPoint_03", "Markers/CoverPoints/CoverPoint_04",
        "Markers/HideSpots/HideSpot_01", "Markers/HideSpots/HideSpot_02",
        "Markers/HideSpots/HideSpot_03", "Markers/HideSpots/HideSpot_04",
        "Markers/HideSpots/HideSpot_05", "Markers/HideSpots/HideSpot_06",
    };

    [MenuItem("Tools/Nav Bake (write asset)")]
    public static void Bake()
    {
        var surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (surface == null) { Debug.LogWarning("No NavMeshSurface in scene."); return; }
        Unity.AI.Navigation.Editor.NavMeshAssetManager.instance.StartBakingSurfaces(new Object[] { surface });
        EditorSceneManager.MarkAllScenesDirty();
    }

    // Bakes without the scene's Player capsule (its MeshRenderer would otherwise be baked in as an
    // obstacle at the spawn). The Player is only deactivated for the bake; RestorePlayer undoes that.
    [MenuItem("Tools/Nav Bake without Player (start)")]
    public static void BakeWithoutPlayer()
    {
        var player = GameObject.Find("Player");
        var surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (player != null)
        {
            SessionState.SetBool("NavBake.playerWasActive", player.activeSelf);
            player.SetActive(false);
        }
        Unity.AI.Navigation.Editor.NavMeshAssetManager.instance.StartBakingSurfaces(new Object[] { surface });
    }

    [MenuItem("Tools/Nav Bake without Player (restore Player)")]
    public static void RestorePlayer()
    {
        var player = GameObject.Find("Player");
        if (player == null)
        {
            // Inactive objects are not found by GameObject.Find; search the scene roots.
            foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (r.name == "Player") player = r;
        }
        if (player != null) player.SetActive(SessionState.GetBool("NavBake.playerWasActive", true));
        EditorSceneManager.MarkAllScenesDirty();
    }

    [MenuItem("Tools/Nav Diagnostics (report)")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (surface == null) { Report(sb, "No NavMeshSurface in scene."); return; }

        sb.AppendLine($"Surface on '{surface.name}': agentTypeID={surface.agentTypeID}, collect={surface.collectObjects}, " +
                      $"useGeometry={surface.useGeometry}, defaultArea={surface.defaultArea}, " +
                      $"layerMask={surface.layerMask.value}, navMeshData={(surface.navMeshData ? surface.navMeshData.name : "null")}");
        var tri = NavMesh.CalculateTriangulation();
        sb.AppendLine($"PRE-BAKE triangulation: verts={tri.vertices.Length}, tris={tri.indices.Length / 3}");

        // Geometry inventory
        int renderers = 0, navStatic = 0, excludedByLayer = 0, modifierIgnore = 0, noRenderer = 0;
        foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            var g = go.gameObject;
            bool isGeo = g.name.StartsWith("Floor") || g.name.Contains("Ramp") || g.name.StartsWith("Walk_")
                         || g.name.StartsWith("Kennel_Floor") || g.name.StartsWith("Reactor_Floor");
            if (!isGeo) continue;
            var mr = g.GetComponent<MeshRenderer>();
            var flags = GameObjectUtility.GetStaticEditorFlags(g);
            bool nav = (flags & StaticEditorFlags.NavigationStatic) != 0;
            bool layerOut = (surface.layerMask.value & (1 << g.layer)) == 0;
            var mod = g.GetComponentInParent<NavMeshModifier>();
            bool ign = mod != null && mod.ignoreFromBuild;
            if (mr == null) noRenderer++; else renderers++;
            if (nav) navStatic++;
            if (layerOut) excludedByLayer++;
            if (ign) modifierIgnore++;
            sb.AppendLine($"  {GetPath(g.transform)}: renderer={(mr != null)}, navStatic={nav}, layer={g.layer}, " +
                          $"layerExcluded={layerOut}, modifierIgnore={ign}, pos={g.transform.position}, scale={g.transform.lossyScale}");
        }
        sb.AppendLine($"Walkable-candidate summary: withRenderer={renderers}, withoutRenderer={noRenderer}, " +
                      $"navStatic={navStatic}, layerExcluded={excludedByLayer}, modifierIgnore={modifierIgnore}");

        sb.AppendLine($"navMeshData asset path: {AssetDatabase.GetAssetPath(surface.navMeshData)}");

        // Point sampling
        var filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = NavMesh.AllAreas };
        sb.AppendLine("SamplePosition (radius 1.0):");
        foreach (var p in Points)
        {
            var go = GameObject.Find(p);
            if (go == null) { sb.AppendLine($"  {p}: NOT FOUND"); continue; }
            bool hit = NavMesh.SamplePosition(go.transform.position, out var h, 1.0f, filter);
            sb.AppendLine($"  {go.name} {go.transform.position}: {(hit ? "YES -> " + h.position : "NO")}");
        }

        // Connectivity
        sb.AppendLine("Paths:");
        PathCheck(sb, "PlayerSpawn", "ReactorGoal", filter);
        PathCheck(sb, "PlayerSpawn", "DogSpawn", filter);

        // Reachability of every point from PlayerSpawn
        sb.AppendLine("Reachability from PlayerSpawn:");
        var start = GameObject.Find("Markers/Spawns/PlayerSpawn");
        NavMesh.SamplePosition(start.transform.position, out var sp, 1.0f, filter);
        foreach (var p in Points)
        {
            var go = GameObject.Find(p);
            if (go == null || !NavMesh.SamplePosition(go.transform.position, out var ep, 1.0f, filter)) continue;
            var path = new NavMeshPath();
            NavMesh.CalculatePath(sp.position, ep.position, filter, path);
            var last = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : Vector3.zero;
            sb.AppendLine($"  {go.name}: {path.status}, lastCorner={last}");
        }

        Report(sb, null);
    }

    static void PathCheck(StringBuilder sb, string a, string b, NavMeshQueryFilter filter)
    {
        var ga = GameObject.Find("Markers/Spawns/" + a);
        var gb = GameObject.Find("Markers/Spawns/" + b);
        if (ga == null || gb == null) { sb.AppendLine($"  {a}->{b}: missing object"); return; }
        bool ha = NavMesh.SamplePosition(ga.transform.position, out var pa, 1.0f, filter);
        bool hb = NavMesh.SamplePosition(gb.transform.position, out var pb, 1.0f, filter);
        if (!ha || !hb) { sb.AppendLine($"  {a}->{b}: endpoint off NavMesh (start={ha}, end={hb})"); return; }
        var path = new NavMeshPath();
        bool ok = NavMesh.CalculatePath(pa.position, pb.position, filter, path);
        var lastC = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : Vector3.zero;
        sb.AppendLine($"  {a}->{b}: calc={ok}, status={path.status}, corners={path.corners.Length}, lastCorner={lastC}");
    }

    static string GetPath(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    static void Report(StringBuilder sb, string error)
    {
        if (error != null) sb.AppendLine(error);
        System.IO.File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("NavDiagnostics report written.");
    }
}
