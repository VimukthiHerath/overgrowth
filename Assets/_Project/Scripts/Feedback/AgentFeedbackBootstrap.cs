using Overgrowth.Medic;
using UnityEngine;

// Drones are assembled in code by DroneLevelSetup, not from a prefab, so they are given the shared
// health, health bar and death behaviour when the scene loads.
public static class AgentFeedbackBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AddToDrones()
    {
        foreach (DroneAgentPilot drone in Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include))
        {
            GameObject go = drone.gameObject;
            if (go.GetComponent<Health>() != null) continue;

            go.AddComponent<Health>().Configure(40f);   // fragile: a drone dies to a few shots
            var bar = go.AddComponent<AgentHealthBar>();
            var death = go.AddComponent<AgentDeath>();


            death.SetFlying(true);
            if (go.GetComponent<DroneGunfire>() == null) go.AddComponent<DroneGunfire>();
            // The medic companion picks drones to suppress from MedicDroneTarget; it reads their shared Health.
            if (go.GetComponent<MedicDroneTarget>() == null) go.AddComponent<MedicDroneTarget>();
            bar.SetHeight(1.0f);
        }
    }
}
