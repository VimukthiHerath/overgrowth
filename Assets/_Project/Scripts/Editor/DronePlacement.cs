using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Brings Member C's three-drone encounter into the real Greybox level. The encounter is assembled in code into a
// copy scene (MemberC_DroneIntegration). This clones that finished object tree into Greybox and re-points
// everything that referred to the copy scene's player (Unity cannot keep references across scenes).
public static class DronePlacement
{
    const string DroneScenePath = DroneLevelSetup.LevelPath;
    const string RootName = "MemberC_ThreeDroneEncounter";

    [MenuItem("Tools/Drones - Place Three Drones In Greybox")]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play first."); return; }
        Scene greybox = SceneManager.GetActiveScene();
        if (!greybox.path.EndsWith("Greybox.unity")) { Debug.LogError("DronePlacement: open Greybox first."); return; }

        var old = GameObject.Find(RootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        var movement = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        Transform player = movement.transform;
        Transform eyes = player.GetComponentInChildren<Camera>(true).transform;

        Scene droneScene = EditorSceneManager.OpenScene(DroneScenePath, OpenSceneMode.Additive);
        GameObject source = null;
        foreach (GameObject root in droneScene.GetRootGameObjects())
            if (root.name == RootName) source = root;
        if (source == null)
        {
            EditorSceneManager.CloseScene(droneScene, true);
            Debug.LogError("DronePlacement: the encounter was not found in the drone scene. Run Tools/OVERGROWTH/Open Three Drone Level first.");
            return;
        }

        SceneManager.SetActiveScene(greybox);
        GameObject copy = UnityEngine.Object.Instantiate(source);
        copy.name = RootName;
        SceneManager.MoveGameObjectToScene(copy, greybox);
        EditorSceneManager.CloseScene(droneScene, true);

        var encounter = copy.GetComponent<DroneEncounter>();
        var pilots = copy.GetComponentsInChildren<DroneAgentPilot>(true);

        // Re-point the player references, then rebuild each floor's grid and sight map against Greybox's geometry.
        foreach (NavGrid grid in copy.GetComponentsInChildren<NavGrid>(true))
        {
            grid.SetIgnoredRoots(player, copy.transform);
            grid.Rebuild();
        }
        foreach (ThreatMap sight in copy.GetComponentsInChildren<ThreatMap>(true))
        {
            sight.Configure(sight.GetComponent<NavGrid>(), eyes, null);
            sight.SetIgnoredRoots(copy.transform);
        }
        encounter.Configure(player, eyes, encounter.Grid, encounter.ThreatMap, pilots);
        Physics.SyncTransforms();
        foreach (DroneAgentPilot pilot in pilots)
        {
            pilot.Sight.SetFlightPointSampler(pilot.FlightPoint);
            pilot.Sight.RefreshMap();
        }

        EditorSceneManager.MarkSceneDirty(greybox);
        EditorSceneManager.SaveScene(greybox);
        Debug.Log($"DronePlacement: placed {pilots.Length} drones in Greybox ({string.Join(", ", Array.ConvertAll(pilots, p => p.name))}).");
    }
}
