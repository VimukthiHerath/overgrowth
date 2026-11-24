using System;
using UnityEditor;
using UnityEngine;

public static class ThreatMapChecks
{
    [MenuItem("Tools/OVERGROWTH/Check Threat Map")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Stop Play before running ThreatMap checks."); return; }

        // Temporary geometry far from the level: exercise Unity physics without editing user objects.
        var root = new GameObject("ThreatMap_Checks_Temporary") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            Vector3 offset = new Vector3(10000, 0, 10000);
            var environment = new GameObject("Environment");
            environment.transform.SetParent(root.transform);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(environment.transform);
            floor.layer = LayerMask.NameToLayer("Ground");
            floor.transform.position = offset + new Vector3(0, -0.25f, 0);
            floor.transform.localScale = new Vector3(20, 0.5f, 20);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(environment.transform);
            wall.transform.position = offset + new Vector3(-3, 2.5f, 1);
            wall.transform.localScale = new Vector3(1, 5, 7);

            var observer = new GameObject("Observer");
            observer.transform.SetParent(root.transform);
            observer.transform.position = offset + new Vector3(0, 0.9f, -4);
            var gridObject = new GameObject("Grid");
            gridObject.transform.SetParent(root.transform);
            gridObject.transform.position = offset;
            NavGrid grid = gridObject.AddComponent<NavGrid>();
            grid.SetObstacleRoot(environment.transform);
            grid.Rebuild();
            ThreatMap map = gridObject.AddComponent<ThreatMap>();
            map.Configure(grid, observer.transform, environment.transform);
            Vector2Int front = grid.ToCell(offset + new Vector3(0.5f, 0, 0.5f));
            Vector2Int behind = grid.ToCell(offset + new Vector3(0.5f, 0, -8.5f));
            Vector2Int hidden = grid.ToCell(offset + new Vector3(-6.5f, 0, 0.5f));
            Vector2Int blocked = grid.ToCell(offset + new Vector3(-2.5f, 0, 0.5f));
            Check(map.Visible(front) == 1 && map.Threat(front) == 1, "Visible cell in front must be threatened.");
            Check(map.Visible(behind) == 1 && map.Threat(behind) == 0, "Visible cell behind must be safe.");
            Check(map.Visible(hidden) == 0 && map.Threat(hidden) == 0, "Wall must occlude a cell at drone height.");
            Check(!grid.Walkable(blocked) && map.Visible(blocked) == 0, "Blocked cell must not be selected.");
            Check(map.Threat(new Vector2Int(-1, 0)) == 0, "Out-of-bounds query must be safe.");

            observer.transform.rotation = Quaternion.Euler(0, 180, 0);
            map.RefreshMap();
            Check(map.Threat(front) == 0 && map.Threat(behind) == 1, "Turning must update the threat cone.");
            wall.transform.position += Vector3.right * 50;
            grid.Rebuild();
            map.RefreshMap();
            Check(map.Visible(hidden) == 1, "Moving an occluder must expose the formerly hidden cell.");
            observer.transform.position += Vector3.right * 100;
            map.RefreshMap();
            Check(map.VisibleCount == 0 && map.ThreatCount == 0, "Out-of-range cells must lose stale visibility.");
            Debug.Log("PASS: ThreatMap Unity physics checks: front/behind, wall occlusion, blocked cells, bounds, turning, moved wall and range.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            Physics.SyncTransforms();
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("ThreatMap check failed: " + message);
    }
}
