using Overgrowth.Medic;
using UnityEngine;

// Drones are assembled in code by DroneLevelSetup, not from a prefab, so they are given the shared
// health, health bar and death behaviour when the scene loads.
public static class AgentFeedbackBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AddToDrones()
    {
        AddToAgents();

        // Keep guards solid: they move by setting their transform, so they need a rule that stops them entering walls.
        foreach (GuardAI guard in Object.FindObjectsByType<GuardAI>())
            if (!guard.TryGetComponent<GuardWallBlocker>(out _)) guard.gameObject.AddComponent<GuardWallBlocker>();

        // A drone that spots the player raises an alert; put it on the shared sound bus so guards, dogs and the medic hear it.
        foreach (DroneEncounter encounter in Object.FindObjectsByType<DroneEncounter>(FindObjectsInactive.Include))
        {
            encounter.AlertEmitted -= SoundBus.Publish;
            encounter.AlertEmitted += SoundBus.Publish;
        }

        foreach (DroneAgentPilot drone in Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include))
        {
            GameObject go = drone.gameObject;
            drone.SetFlightTuning(4f, 5f);   // the player walks at 5 m/s: a drone must not be able to swoop in on top of them
            if (go.GetComponent<Health>() != null) continue;

            go.AddComponent<Health>().Configure(60f);   // fragile, but not one shot from a pistol
            var bar = go.AddComponent<AgentHealthBar>();
            var death = go.AddComponent<AgentDeath>();


            death.SetFlying(true);
            if (go.GetComponent<DroneGunfire>() == null) go.AddComponent<DroneGunfire>();
            // The medic companion picks drones to suppress from MedicDroneTarget; it reads their shared Health.
            if (go.GetComponent<MedicDroneTarget>() == null) go.AddComponent<MedicDroneTarget>();
            bar.SetHeight(1.0f);
            AddHitFeedback(go.GetComponent<Health>());
        }
    }

    // Every enemy agent (anything with Health that is not the player) gets hit sounds and a hit flash.
    // Drones are handled first (they receive their Health above), so this runs again after them.
    static void AddToAgents()
    {
        foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include))
            AddHitFeedback(h);
    }

    static void AddHitFeedback(Health h)
    {
        if (h.GetComponent<PlayerMovement>() != null || h.GetComponent<AgentHitFeedback>() != null) return;
        var feedback = h.gameObject.AddComponent<AgentHitFeedback>();
        bool metal = h.GetComponent<DogBody>() != null || h.GetComponent<DroneAgentPilot>() != null;
        feedback.SetVoice(metal ? AgentHitFeedback.Voice.Metal : AgentHitFeedback.Voice.Body);
    }
}
