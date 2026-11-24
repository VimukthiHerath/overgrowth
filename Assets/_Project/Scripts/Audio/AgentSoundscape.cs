using Overgrowth.Medic;
using UnityEngine;

// The sounds an enemy or companion makes, chosen from what the agent is doing, without touching its AI:
//   all walkers     footsteps timed to how far they move
//   dog             servo whirr on waking, growl and bark when it starts a chase, a bite snap, a bark when it calls for help
//   drone           a rotor hum that rises with speed
//   guard           a "?" blip when it starts investigating and a "!" when it opens fire
//   medic           a chime when he heals, a zap when he shoots
// Added to every agent at scene load by AgentSoundscape.Bootstrap.
public sealed class AgentSoundscape : MonoBehaviour
{
    enum Kind { Guard, Dog, Drone, Medic }

    Kind kind;
    DogBody dog;
    GuardAI guard;
    DroneAgentPilot drone;
    MedicAgent medic;
    MedicAnimationDriver medicDriver;
    Health health;
    AudioSource hum;

    Vector3 lastPosition;
    float stepDistance;
    int stepAlt;
    float nextGrowl;
    string lastGuardAction = "";
    bool wasAsleep = true;
    DogMode lastDogMode = DogMode.Sniff;
    float lastBite, lastBark;
    int lastTreatments, lastShots;
    bool dead;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        foreach (var d in Object.FindObjectsByType<DogBody>()) Attach(d.gameObject);
        foreach (var g in Object.FindObjectsByType<GuardAI>()) Attach(g.gameObject);
        foreach (var d in Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include)) Attach(d.gameObject);
        foreach (var m in Object.FindObjectsByType<MedicAgent>()) Attach(m.gameObject);
    }

    static void Attach(GameObject go)
    {
        if (go.GetComponent<AgentSoundscape>() == null) go.AddComponent<AgentSoundscape>();
    }

    void Awake()
    {
        dog = GetComponent<DogBody>();
        guard = GetComponent<GuardAI>();
        drone = GetComponent<DroneAgentPilot>();
        medic = GetComponent<MedicAgent>();
        health = GetComponent<Health>();
        medicDriver = GetComponent<MedicAnimationDriver>();
        kind = dog != null ? Kind.Dog : guard != null ? Kind.Guard : drone != null ? Kind.Drone : Kind.Medic;
        lastPosition = transform.position;
    }

    void OnEnable()
    {
        if (health != null) health.Died += OnDied;
    }

    void OnDisable()
    {
        if (health != null) health.Died -= OnDied;
        if (hum != null) hum.volume = 0f;
    }

    void OnDied()
    {
        dead = true;
        if (hum != null) Destroy(hum);
    }

    void Start()
    {
        // Only audible within 12 m: a warning that a drone is near, not background noise.
        if (kind == Kind.Drone) hum = GameAudio.Loop(gameObject, "droneHum", 0.6f, true, 12f);
        if (medic != null) { lastTreatments = medic.TreatmentsGiven; lastShots = medic.SupportShots; }
    }

    void Update()
    {
        if (dead || !isActiveAndEnabled) return;
        switch (kind)
        {
            case Kind.Dog: UpdateDog(); break;
            case Kind.Guard: UpdateGuard(); break;
            case Kind.Drone: UpdateDrone(); break;
            case Kind.Medic: UpdateMedic(); break;
        }
    }

    // Footsteps: one per `stride` metres actually moved, so they follow real speed (walk, run, standing still).
    void Footsteps(float stride, string[] sounds, float volume, float maxDistance)
    {
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0f;
        float d = moved.magnitude;
        if (d > 2f) { stepDistance = 0f; return; }   // a teleport or respawn
        stepDistance += d;
        if (stepDistance < stride) return;
        stepDistance = 0f;
        stepAlt = 1 - stepAlt;
        GameAudio.PlayAt(sounds[stepAlt % sounds.Length], transform.position, volume, maxDistance, Random.Range(0.92f, 1.08f));
    }

    void UpdateDog()
    {
        if (dog.IsAsleep) { lastPosition = transform.position; return; }

        if (wasAsleep)
        {
            wasAsleep = false;
            GameAudio.PlayAt("servo", transform.position, 0.8f, 24f);   // powering up
        }
        Footsteps(0.9f, new[] { "pawMetal", "pawMetal" }, 0.45f, 16f);

        DogMode mode = dog.Brain != null ? dog.Brain.Mode : DogMode.Sniff;
        if (mode != lastDogMode)
        {
            if (mode == DogMode.Chase && Time.time >= nextGrowl)
            {
                nextGrowl = Time.time + 5f;
                GameAudio.PlayAt("growl", transform.position, 0.9f, 26f, Random.Range(0.9f, 1.1f));
                GameAudio.PlayAt("bark", transform.position, 0.9f, 32f, Random.Range(0.9f, 1.1f));
            }
            lastDogMode = mode;
        }

        if (dog.LastBiteTime != lastBite)
        {
            lastBite = dog.LastBiteTime;
            GameAudio.PlayAt("bite", transform.position, 1f, 18f);
        }
        if (dog.LastBarkTime != lastBark)
        {
            lastBark = dog.LastBarkTime;
            GameAudio.PlayAt("bark", transform.position, 1f, 45f, 0.85f);   // the call for help is lower and carries further
        }
    }

    void UpdateGuard()
    {
        Footsteps(1.6f, new[] { "step1", "step2" }, 0.55f, 18f);

        string action = guard.CurrentActionName;
        if (action != lastGuardAction)
        {
            if (action == "Attack" || action == "Chase") GameAudio.PlayAt("alertBang", transform.position + Vector3.up * 1.6f, 0.9f, 30f);
            else if (action == "Investigate" || action == "Search") GameAudio.PlayAt("investigateBlip", transform.position + Vector3.up * 1.6f, 0.8f, 22f);
            lastGuardAction = action;
        }
    }

    void UpdateDrone()
    {
        if (hum == null) return;
        // The hum pitches up as the drone speeds up.
        float speed = (transform.position - lastPosition).magnitude / Mathf.Max(Time.deltaTime, 0.001f);
        lastPosition = transform.position;
        hum.pitch = Mathf.Lerp(hum.pitch, 0.9f + Mathf.Clamp(speed, 0f, 7f) * 0.05f, 4f * Time.deltaTime);
    }

    void UpdateMedic()
    {
        if (medicDriver != null && medicDriver.IsDead) return;
        Footsteps(1.5f, new[] { "step1", "step2" }, 0.4f, 16f);

        if (medic.TreatmentsGiven != lastTreatments)
        {
            lastTreatments = medic.TreatmentsGiven;
            GameAudio.PlayAt("heal", transform.position + Vector3.up, 0.9f, 20f);
        }
        if (medic.SupportShots != lastShots)
        {
            lastShots = medic.SupportShots;
            GameAudio.PlayAt("medicShot", transform.position + Vector3.up, 0.8f, 30f);
        }
    }
}
