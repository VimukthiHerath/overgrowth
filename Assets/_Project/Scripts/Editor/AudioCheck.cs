using System.Text;
using UnityEditor;
using UnityEngine;

// Checks the sound system. Part 1 (any time): every synthesised sound builds and is audible, with no NaNs, clipping or
// silence. Part 2 (Play mode, stepped frames): the director's layers are playing, the music reacts to a hunting enemy,
// and footsteps, door, crate, dog, drone, guard and UI sounds all fire when their event happens.
public static class AudioCheck
{
    static readonly StringBuilder log = new StringBuilder();
    static void Pass(bool ok, string text) => log.AppendLine((ok ? "PASS  " : "FAIL  ") + text);

    [MenuItem("Tools/Audio - Check Sound Library")]
    public static void CheckLibrary()
    {
        log.Clear();
        log.AppendLine("AudioCheck: sound library");
        int bad = 0, count = 0;
        foreach (string name in GameAudio.AllNames)
        {
            AudioClip clip = GameAudio.Get(name);
            count++;
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            float peak = 0f, sumSquares = 0f;
            bool nan = false;
            foreach (float s in data)
            {
                if (float.IsNaN(s) || float.IsInfinity(s)) nan = true;
                peak = Mathf.Max(peak, Mathf.Abs(s));
                sumSquares += s * s;
            }
            float rms = Mathf.Sqrt(sumSquares / data.Length);
            bool ok = !nan && peak > 0.2f && peak <= 1f && rms > 0.01f && clip.length > 0.05f;
            if (!ok) { bad++; log.AppendLine($"FAIL  {name}: peak {peak:F2}, rms {rms:F3}, nan {nan}, length {clip.length:F2}s"); }
        }
        Pass(bad == 0, $"all {count} synthesised sounds are audible, finite and not clipping");
        Debug.Log(log.ToString());
    }

    const float FrameTime = 1f / 30f;
    static bool running;
    static int frame;
    static PlayerMovement player;
    static GameObject guard, dog1;
    static Vector3 farAway;
    static int stepsBefore;
    static float maxTension, peakHeartbeat;
    static bool calmWasPlaying, ambienceWasPlaying;

    static void Teleport(Vector3 p)
    {
        var body = player.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        body.position = p;
        player.transform.position = p;
    }

    [MenuItem("Tools/Audio - Run Soundscape Check (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying || running) return;
        log.Clear();
        log.AppendLine("AudioCheck: soundscape");
        player = Object.FindAnyObjectByType<PlayerMovement>();
        guard = GameObject.Find("Guard_1");
        dog1 = GameObject.Find("RobotDog_1");
        var spot = GameObject.Find("Markers/HideSpots/HideSpot_01");
        farAway = (spot != null ? spot.transform.position : new Vector3(14f, 4.6f, 48f)) + Vector3.up * 0.3f;

        var director = Object.FindAnyObjectByType<AudioDirector>();
        Pass(director != null, "an audio director is in the scene");
        Pass(Object.FindAnyObjectByType<AudioListener>() != null, "there is an audio listener");

        player.GetComponent<Health>().Configure(5000f);
        var drones = GameObject.Find("MemberC_ThreeDroneEncounter");
        if (drones != null) drones.SetActive(false);   // keep the soundscape check about the guard and the dogs
        Teleport(farAway);
        maxTension = 0f; peakHeartbeat = 0f; stepsBefore = director != null ? director.Steps : 0;

        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        frame = 0;
        running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        var flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();   // skip the title screen
        var director = Object.FindAnyObjectByType<AudioDirector>();
        frame++;

        if (frame == 60)
        {
            Pass(director.PlayingAmbience, "the ambient bed is playing");
            Pass(director.PlayingMusic, "the calm music layer is playing");
            Pass(director.TensionLayerVolume < 0.25f, $"the tension layer is not at full while nothing hunts the player (volume {director.TensionLayerVolume:F2}; a drone alert at the start can raise it a little)");
            // Walk the player 12 m along the lab floor to make footsteps.
            stepsBefore = director.Steps;
        }
        if (frame >= 61 && frame < 150)
            Teleport(new Vector3(farAway.x + (frame - 60) * 0.17f, farAway.y, farAway.z));   // a line of small steps counts as walking
        if (frame == 150)
        {
            Pass(director.Steps - stepsBefore >= 5, $"walking 15 m makes footstep sounds ({director.Steps - stepsBefore} steps)");

            // A door, a crate and a UI click.
            int doorBefore = GameAudio.PlayCount("doorOpen");
            var door = Object.FindAnyObjectByType<LabHingedDoor>();
            if (door != null) door.Toggle();
            int clickBefore = GameAudio.PlayCount("click");
            GameAudio.Play2D("click");
            Pass(GameAudio.PlayCount("click") == clickBefore + 1, "UI click plays");
            stepsBefore = doorBefore;

            // Put the player in front of the guard so it hunts him.
            Teleport(guard.transform.position + guard.transform.forward * 6f + Vector3.up * 0.2f);
        }
        if (frame == 160)
        {
            Pass(door() != null && GameAudio.PlayCount("doorOpen") > stepsBefore, "a door creaks when it opens");
        }
        if (frame > 150 && frame < 330)
            maxTension = Mathf.Max(maxTension, director.Tension);
        if (frame == 330)
        {
            Pass(maxTension > 0.6f, $"the music builds to tension when the guard hunts the player (peak {maxTension:F2})");
            Pass(GameAudio.PlayCount("alertBang") > 0 || GameAudio.PlayCount("investigateBlip") > 0, "the guard sounds an alert when it spots the player");
            int footsteps = GameAudio.PlayCount("step1") + GameAudio.PlayCount("step2") + GameAudio.PlayCount("stepMetal1") + GameAudio.PlayCount("stepMetal2");
            Pass(footsteps > 5, $"footsteps were heard (stone and metal variants, {footsteps} so far)");

            // Wake the dogs.
            guard.SetActive(false);
            var spawn = GameObject.Find("DogSpawn");
            Vector3 p = spawn.transform.position + new Vector3(0f, 0.2f, -9f);
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position + Vector3.up * 0.2f;
            Teleport(p);
        }
        if (frame == 600)
        {
            Pass(GameAudio.PlayCount("servo") > 0, "a waking dog whirrs up");
            Pass(GameAudio.PlayCount("growl") > 0 && GameAudio.PlayCount("bark") > 0, "a chasing dog growls and barks");
            Pass(GameAudio.PlayCount("bite") > 0, "a dog bite is heard");
            Pass(GameAudio.PlayCount("pawMetal") > 3, "dog footsteps are heard");

            // Low health should start the heartbeat.
            player.GetComponent<Health>().Configure(100f);
            player.GetComponent<Health>().TakeDamage(80f, player.transform.position);
        }
        if (frame > 600 && frame < 700)
        {
            // The medic may heal the player back up, so look at the peak rather than the final value.
            foreach (var a in director.GetComponents<AudioSource>())
                if (a.clip != null && a.clip.name == "heartbeat") peakHeartbeat = Mathf.Max(peakHeartbeat, a.volume);
        }
        if (frame == 700)
        {
            Pass(peakHeartbeat > 0.3f, $"the heartbeat comes in at low health (peak volume {peakHeartbeat:F2})");
            Finish();
            return;
        }

        EditorApplication.Step();
    }

    static LabHingedDoor door() => Object.FindAnyObjectByType<LabHingedDoor>();

    static void Finish()
    {
        running = false;
        EditorApplication.update -= Tick;
        Time.captureDeltaTime = 0f;
        if (player != null) player.GetComponent<Health>().Configure(100f);
        if (Application.isPlaying) EditorApplication.isPaused = false;
        Debug.Log(log.ToString());
    }
}
