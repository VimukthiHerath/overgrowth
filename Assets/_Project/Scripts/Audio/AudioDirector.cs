using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Runs the whole soundscape for a scene: the ambient bed, the calm and tension music layers, random drips and creaks,
// water trickle and the reactor hum at their places, the player's footsteps, a heartbeat at low health, a hit marker
// when the player damages something, and the win, lose and pause stingers. Added automatically to any scene that has
// a player, so it needs no scene edits.
public sealed class AudioDirector : MonoBehaviour
{
    [Header("Levels")]
    [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.38f;
    [SerializeField, Range(0f, 1f)] float musicVolume = 0.30f;
    [SerializeField, Range(0f, 1f)] float tensionVolume = 0.38f;
    [SerializeField, Min(0.1f)] float stride = 1.7f;               // metres between footsteps

    // Background sound is off by default: it was distracting. Set true to bring the soundscape back.
    public static bool PlayBackground = false;

    public float Tension { get; private set; }
    public int Steps { get; private set; }
    public bool Muted { get; private set; }
    // "Playing" here means set up and running, not AudioSource.isPlaying, which also reads false while the editor is paused.
    public bool PlayingAmbience => ambience != null && ambience.clip != null && ambience.loop && ambience.enabled && ambience.volume > 0f && !AudioListener.pause;
    public bool PlayingMusic => calm != null && calm.clip != null && calm.loop && calm.enabled && calm.volume > 0f && !AudioListener.pause;
    public float TensionLayerVolume => tension != null ? tension.volume : 0f;

    AudioSource ambience, calm, tension, heartbeat;
    PlayerMovement player;
    Health playerHealth;
    GameFlow flow;
    ScentMap scent;
    Rigidbody playerBody;
    Vector3 lastStepPos;
    float stepDistance;
    int stepAlternate;
    float nextOneShot;
    float nextScan;
    float tensionTarget;
    float hitMarkerUntil;
    bool lastKill;
    GameFlow.State lastState = GameFlow.State.Playing;
    bool introPlayed;

    readonly List<GuardAI> guards = new List<GuardAI>();
    readonly List<DogBody> dogs = new List<DogBody>();
    readonly List<DroneAgentPilot> drones = new List<DroneAgentPilot>();
    readonly HashSet<Health> watched = new HashSet<Health>();
    static Texture2D pixel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Object.FindAnyObjectByType<PlayerMovement>() == null) return;
        if (Object.FindAnyObjectByType<AudioDirector>() != null) return;
        new GameObject("AudioDirector").AddComponent<AudioDirector>();
    }

    void Start()
    {
        player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            playerHealth = player.GetComponent<Health>();
            playerBody = player.GetComponent<Rigidbody>();
            lastStepPos = player.transform.position;
        }
        flow = Object.FindAnyObjectByType<GameFlow>();
        scent = Object.FindAnyObjectByType<ScentMap>();

        // No background music, ambience or loops: only sounds that answer something the player or an enemy does.
        // (The sound recipes remain in GameAudio, but nothing plays them continuously.)
        if (!PlayBackground) { nextOneShot = float.MaxValue; RefreshAgents(); return; }

        ambience = GameAudio.Loop(gameObject, "ambience", ambienceVolume, false);
        calm = GameAudio.Loop(gameObject, "musicCalm", musicVolume, false);
        tension = GameAudio.Loop(gameObject, "musicTension", 0f, false);
        heartbeat = GameAudio.Loop(gameObject, "heartbeat", 0f, false);

        // Places in the world that make a sound all the time.
        foreach (GameObject water in GameObject.FindGameObjectsWithTag("Flooded"))
            GameAudio.Loop(water, "trickle", 0.5f, true, 14f);
        GameObject goal = GameObject.Find("Markers/Spawns/ReactorGoal");
        if (goal != null)
        {
            var hum = new GameObject("ReactorHum");
            hum.transform.position = goal.transform.position + Vector3.up * 1.2f;
            GameAudio.Loop(hum, "reactorHum", 0.9f, true, 26f);
        }

        nextOneShot = Time.time + 4f;
        RefreshAgents();
    }

    void RefreshAgents()
    {
        guards.Clear(); dogs.Clear(); drones.Clear();
        guards.AddRange(Object.FindObjectsByType<GuardAI>());
        dogs.AddRange(Object.FindObjectsByType<DogBody>());
        drones.AddRange(Object.FindObjectsByType<DroneAgentPilot>());

        // Listen for the player damaging anything, for the hit marker.
        foreach (Health h in Object.FindObjectsByType<Health>())
        {
            if (h == playerHealth || watched.Contains(h)) continue;
            watched.Add(h);
            h.Damaged += OnEnemyDamaged;
            h.Died += OnEnemyDied;
        }
        if (flow == null) flow = Object.FindAnyObjectByType<GameFlow>();
    }

    void OnEnemyDamaged(float damage, Vector3 from)
    {
        hitMarkerUntil = Time.unscaledTime + 0.18f;
        lastKill = false;
        GameAudio.Play2D("hitMarker", 0.8f);
    }

    void OnEnemyDied()
    {
        hitMarkerUntil = Time.unscaledTime + 0.35f;
        lastKill = true;
    }

    void OnDestroy()
    {
        foreach (Health h in watched)
            if (h != null) { h.Damaged -= OnEnemyDamaged; h.Died -= OnEnemyDied; }
    }

    void Update()
    {
        if (player == null) return;
        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 2f; RefreshAgents(); }

        HandleKeys();
        HandleGameState();
        if (flow != null && flow.Current != GameFlow.State.Playing) return;

        if (PlayBackground)
        {
            UpdateTension();
            UpdateHeartbeat();
            UpdateOneShots();
        }
        UpdateFootsteps();
    }

    void HandleKeys()
    {
        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
        {
            Muted = !Muted;
            AudioListener.volume = Muted ? 0f : 1f;
        }
    }

    void HandleGameState()
    {
        if (flow == null) return;
        GameFlow.State state = flow.Current;
        if (state == lastState) return;

        bool endScreen = state == GameFlow.State.Won || state == GameFlow.State.Lost;
        // The title keeps the ambience playing; pause and the end screens freeze the world's sound.
        AudioListener.pause = state == GameFlow.State.Paused || endScreen;
        if (endScreen)
        {
            if (tension != null) tension.volume = 0f;
            if (calm != null) calm.volume = 0f;
            GameAudio.Play2D(state == GameFlow.State.Won ? "win" : "lose", 1f, 1f, true);
        }
        else if (state == GameFlow.State.Playing || state == GameFlow.State.Title)
        {
            AudioListener.pause = false;
            if (calm != null) calm.volume = musicVolume;
        }
        lastState = state;
    }

    // Enemy hunting the player raises tension; the music crossfades from calm to the pulse and back.
    void UpdateTension()
    {
        tensionTarget = 0f;
        foreach (GuardAI g in guards)
            if (g != null && g.isActiveAndEnabled)
            {
                string a = g.CurrentActionName;
                if (a == "Attack" || a == "Chase") tensionTarget = 1f;
                else if (a == "Search" || a == "Investigate") tensionTarget = Mathf.Max(tensionTarget, 0.45f);
            }
        foreach (DogBody d in dogs)
            if (d != null && d.isActiveAndEnabled && !d.IsAsleep && d.Brain != null && d.Brain.Mode == DogMode.Chase) tensionTarget = 1f;
        foreach (DroneAgentPilot d in drones)
            if (d != null && d.isActiveAndEnabled && d.Tracking) tensionTarget = Mathf.Max(tensionTarget, 0.8f);

        float rate = tensionTarget > Tension ? 1.2f : 0.25f;   // rises fast, falls slowly
        Tension = Mathf.MoveTowards(Tension, tensionTarget, rate * Time.deltaTime);
        tension.volume = Tension * tensionVolume;
        calm.volume = musicVolume * (1f - 0.7f * Tension);
        ambience.volume = ambienceVolume * (1f - 0.3f * Tension);
    }

    void UpdateHeartbeat()
    {
        float low = playerHealth != null && playerHealth.IsAlive && playerHealth.Health01 < 0.35f ? 1f - playerHealth.Health01 / 0.35f : 0f;
        heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, low * 0.9f, 2f * Time.deltaTime);
        heartbeat.pitch = 1f + low * 0.35f;
    }

    // One footstep every `stride` metres moved on the ground. Splashes through water, rings on the lab's metal floor.
    void UpdateFootsteps()
    {
        Vector3 pos = player.transform.position;
        Vector3 moved = pos - lastStepPos;
        lastStepPos = pos;
        moved.y = 0f;
        float step = moved.magnitude;
        if (step > 3f) { stepDistance = 0f; return; }   // a teleport or respawn, not walking

        // Use the player's own ground check (the same one that lets them jump), so footsteps match what the game thinks.
        bool grounded = player.groundCheck != null
            ? Physics.CheckSphere(player.groundCheck.position, player.groundDistance, player.groundMask, QueryTriggerInteraction.Ignore)
            : Physics.Raycast(pos + Vector3.up * 0.2f, Vector3.down, 1.4f, ~0, QueryTriggerInteraction.Ignore);
        if (!grounded) return;

        stepDistance += step;
        if (stepDistance < stride) return;
        stepDistance = 0f;
        Steps++;

        // Footsteps carry. Guards that are close enough hear them and come to investigate, so taking another route does not
        // make the player invisible. (Not during the spawn grace period.)
        if (GameFlow.EnemiesMayAttack)
            SoundBus.Publish(new SoundEvent { Position = pos, Loudness = 0.5f, Time = Time.time, Kind = SoundKind.Noise, Source = Team.Player });

        bool inWater = scent != null && scent.IsWaterAt(pos);
        bool metal = pos.y > 3.5f;
        stepAlternate = 1 - stepAlternate;
        string name = inWater ? "splash" : (metal ? "stepMetal" : "step") + (stepAlternate + 1);
        GameAudio.Play2D(name, inWater ? 0.55f : 0.5f, Random.Range(0.92f, 1.08f));
    }

    // Distant drips, creaks and rumbles that make the place feel big and old.
    void UpdateOneShots()
    {
        if (Time.time < nextOneShot) return;
        nextOneShot = Time.time + Random.Range(3.5f, 9f);

        Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(6f, 16f);
        Vector3 at = player.transform.position + new Vector3(dir.x, Random.Range(0f, 2f), dir.y);
        float roll = Random.value;
        if (roll < 0.55f) GameAudio.PlayAt("drip" + Random.Range(1, 4), at, 0.7f, 22f, Random.Range(0.9f, 1.1f));
        else if (roll < 0.85f) GameAudio.PlayAt("creak", at, 0.5f, 28f, Random.Range(0.8f, 1.1f));
        else GameAudio.PlayAt("rumble", at, 0.6f, 40f);
    }

    // A small X around the crosshair when the player hurts something, bigger and red on a kill.
    void OnGUI()
    {
        if (Time.unscaledTime > hitMarkerUntil || (flow != null && flow.Current != GameFlow.State.Playing)) return;
        if (pixel == null) pixel = Texture2D.whiteTexture;
        Vector2 c = new Vector2(Screen.width / 2f, Screen.height / 2f);
        float size = lastKill ? 15f : 10f;
        Color old = GUI.color;
        GUI.color = lastKill ? new Color(1f, 0.2f, 0.15f) : Color.white;
        Matrix4x4 m = GUI.matrix;
        foreach (float angle in new[] { 45f, -45f })
        {
            GUIUtility.RotateAroundPivot(angle, c);
            GUI.DrawTexture(new Rect(c.x - size, c.y - 1.5f, size * 2f, 3f), pixel);
            GUI.matrix = m;
        }
        GUI.color = old;
    }
}
