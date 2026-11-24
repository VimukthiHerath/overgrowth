using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Moves the first drone's start (and its return-to-start patrol point) farther along the atrium, so it is not already
// close to the player when the encounter wakes up. Picks the nearest cell that the drone's own navigation grid
// reports as clear, so it cannot be placed inside a wall.
public static class DroneStartTune
{
    [MenuItem("Tools/Drones - Move First Drone Start Away")]
    public static void Run()
    {
        var encounter = Object.FindAnyObjectByType<DroneEncounter>();
        if (encounter == null) { Debug.LogError("DroneStartTune: no encounter in the scene."); return; }
        DroneAgentPilot pilot = null;
        foreach (var p in encounter.GetComponentsInChildren<DroneAgentPilot>(true))
            if (p.name.StartsWith("Drone 1")) pilot = p;
        if (pilot == null || pilot.Sector == null) { Debug.LogError("DroneStartTune: drone 1 or its grid is missing."); return; }

        NavGrid grid = pilot.Sector;
        grid.Rebuild();
        Vector2Int centre = grid.ToCell(new Vector3(30f, 0f, 34f));
        Vector2Int best = centre;
        bool found = false;
        for (int radius = 0; radius <= 24 && !found; radius++)
        for (int dz = -radius; dz <= radius && !found; dz++)
        for (int dx = -radius; dx <= radius && !found; dx++)
        {
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != radius) continue;
            var c = new Vector2Int(centre.x + dx, centre.y + dz);
            if (grid.InBounds(c) && grid.Walkable(c)) { best = c; found = true; }
        }
        if (!found) { Debug.LogError("DroneStartTune: no clear cell near the target."); return; }

        Vector3 ground = grid.ToWorld(best);
        Transform marker = pilot.transform.parent;
        marker.position = pilot.FlightPoint(ground);
        pilot.transform.localPosition = Vector3.zero;

        Transform route = encounter.transform.Find("PatrolRoute_1/ReturnToStart");
        if (route != null) route.position = ground;

        EditorSceneManager.MarkSceneDirty(pilot.gameObject.scene);
        EditorSceneManager.SaveScene(pilot.gameObject.scene);
        Debug.Log($"DroneStartTune: drone 1 now starts at {marker.position:F1} (ground {ground:F1}).");
    }
}
