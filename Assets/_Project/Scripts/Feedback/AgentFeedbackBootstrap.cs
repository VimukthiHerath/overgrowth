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
            if (!go.TryGetComponent<Health>(out var health))
            {
                health = go.AddComponent<Health>();
                health.Configure(60f);   // fragile, but not one shot from a pistol
                var bar = go.AddComponent<AgentHealthBar>();
                go.AddComponent<AgentDeath>().SetFlying(true);
                bar.SetHeight(1f);
            }

            if (go.GetComponent<DroneGunfire>() == null) go.AddComponent<DroneGunfire>();
            AddMedicTarget(go);
            AddHitFeedback(health);
        }
    }

    // Every enemy agent (anything with Health that is not the player) gets hit sounds and a hit flash.
    static void AddToAgents()
    {
        foreach (Health h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include))
        {
            AddHitFeedback(h);
            if (h.GetComponent<GuardAI>() != null || h.GetComponent<DogBody>() != null)
                AddMedicTarget(h.gameObject);
        }
    }

    static void AddMedicTarget(GameObject enemy)
    {
        if (!enemy.TryGetComponent<MedicCombatTarget>(out _)) enemy.AddComponent<MedicCombatTarget>();
    }

    static void AddHitFeedback(Health h)
    {
        if (h.GetComponent<PlayerMovement>() != null || h.GetComponent<AgentHitFeedback>() != null) return;
        var feedback = h.gameObject.AddComponent<AgentHitFeedback>();
        bool metal = h.GetComponent<DogBody>() != null || h.GetComponent<DroneAgentPilot>() != null;
        feedback.SetVoice(metal ? AgentHitFeedback.Voice.Metal : AgentHitFeedback.Voice.Body);
    }
}
