using System;
using System.Collections.Generic;
using UnityEngine;

// The game's synthesised sounds, generated once from small recipes (oscillators, noise and envelopes), so the game needs
// no extra audio files or licences. Combat audio (guns, reload, grenades) still comes from the CC0 clips in
// Assets/_Project/Audio/Combat. Everything here is mono at 22.05 kHz, which is plenty for effects and loops.
//
// Loops are built from sine waves whose frequencies are snapped to whole cycles per clip, and noise loops are
// cross-faded at the seam, so they repeat without clicks.
public static class GameAudio
{
    public const int Rate = 22050;

    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, int> played = new Dictionary<string, int>();

    // How many times each sound has been played this session. The audio check reads this.
    public static int PlayCount(string name) => played.TryGetValue(name, out int n) ? n : 0;
    public static IEnumerable<string> AllNames => Recipes.Keys;
    static void Count(string name) { played[name] = PlayCount(name) + 1; }

    public static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out AudioClip clip) && clip != null) return clip;
        if (!Recipes.TryGetValue(name, out Recipe r)) { Debug.LogWarning("GameAudio: no sound named " + name); return null; }
        clip = Build(name, r);
        clips[name] = clip;
        return clip;
    }

    // A one-off sound in the world. Linear rolloff so distant things really are quiet, unlike AudioSource.PlayClipAtPoint.
    public static AudioSource PlayAt(string name, Vector3 position, float volume = 1f, float maxDistance = 25f, float pitch = 1f)
    {
        AudioClip clip = Get(name);
        if (clip == null) return null;
        Count(name);
        var go = new GameObject("Sound_" + name);
        go.transform.position = position;
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = maxDistance;
        source.Play();
        UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        return source;
    }

    // A sound with no position: UI clicks, stingers, the player's own footsteps.
    public static AudioSource Play2D(string name, float volume = 1f, float pitch = 1f, bool ignorePause = false)
    {
        AudioClip clip = Get(name);
        if (clip == null) return null;
        Count(name);
        var go = new GameObject("Sound_" + name);
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = ignorePause;
        source.Play();
        UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        return source;
    }

    // A looping source on an existing object (ambience, music layers, hums).
    public static AudioSource Loop(GameObject host, string name, float volume, bool spatial, float maxDistance = 20f)
    {
        var source = host.AddComponent<AudioSource>();
        source.clip = Get(name);
        source.loop = true;
        source.volume = volume;
        source.spatialBlend = spatial ? 1f : 0f;
        if (spatial)
        {
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = maxDistance;
        }
        source.Play();
        Count(name);
        return source;
    }

    // ------------------------------------------------------------------------------------------------------------
    // Recipes

    sealed class Recipe
    {
        public float Seconds;
        public bool Loop;
        public Func<float, float, float> Sample;   // (time, noise) -> sample in roughly -1..1
        public float Gain = 0.8f;
        public float LowPass;                      // one-pole low-pass cut-off in Hz (0 = none)
    }

    static float Sin(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
    static float Saw(float f, float t) => 2f * (f * t - Mathf.Floor(f * t + 0.5f));
    static float Sq(float f, float t) => Sin(f, t) >= 0f ? 1f : -1f;
    static float Env(float t, float decay) => Mathf.Exp(-t * decay);
    static float Snap(float f, float seconds) => Mathf.Round(f * seconds) / seconds;   // whole cycles per loop
    static float Lerp(float a, float b, float k) => a + (b - a) * Mathf.Clamp01(k);

    static readonly Dictionary<string, Recipe> Recipes = new Dictionary<string, Recipe>
    {
        // ---- background ------------------------------------------------------------------------------------
        // A low machine drone with a slow swell and a breath of air: the facility's constant hum.
        ["ambience"] = new Recipe
        {
            Seconds = 16f, Loop = true, Gain = 0.7f, LowPass = 900f,
            Sample = (t, n) =>
            {
                float swell = 0.65f + 0.35f * Sin(Snap(0.0625f, 16f), t);
                float swell2 = 0.7f + 0.3f * Sin(Snap(0.125f, 16f), t + 1.3f);
                float tone = Sin(Snap(55f, 16f), t) * 0.5f + Sin(Snap(82.5f, 16f), t) * 0.28f * swell2 + Sin(Snap(110.25f, 16f), t) * 0.16f * swell;
                return tone * swell + n * 0.10f * swell2;
            }
        },
        // Calm music: a slow minor pad with a sub bass.
        ["musicCalm"] = new Recipe
        {
            Seconds = 24f, Loop = true, Gain = 0.65f, LowPass = 1400f,
            Sample = (t, n) =>
            {
                float a = 0.6f + 0.4f * Sin(Snap(1f / 12f, 24f), t);
                float b = 0.6f + 0.4f * Sin(Snap(1f / 8f, 24f), t + 0.9f);
                float c = 0.6f + 0.4f * Sin(Snap(1f / 6f, 24f), t + 2.1f);
                float pad = Sin(Snap(110f, 24f), t) * 0.34f * a + Sin(Snap(130.5f, 24f), t) * 0.26f * b + Sin(Snap(165f, 24f), t) * 0.22f * c
                          + Sin(Snap(220f, 24f), t) * 0.10f * b + Sin(Snap(55f, 24f), t) * 0.34f;
                return pad;
            }
        },
        // Tension music: a pulse and a dissonant interval. Fades in when enemies hunt the player.
        ["musicTension"] = new Recipe
        {
            Seconds = 16f, Loop = true, Gain = 0.75f, LowPass = 1800f,
            Sample = (t, n) =>
            {
                float beat = t % 0.5f;                 // 120 BPM
                float kick = Sin(Lerp(95f, 48f, beat * 6f), beat) * Env(beat, 9f) * 0.9f;
                float half = (t + 0.25f) % 0.5f;
                float tick = n * Env(half, 60f) * 0.22f;
                float drone = Sin(Snap(110f, 16f), t) * 0.22f + Sin(Snap(155.5f, 16f), t) * 0.20f + Sin(Snap(116.5f, 16f), t) * 0.14f;
                float rise = 0.4f + 0.6f * ((t % 8f) / 8f);
                return kick + tick + drone * rise;
            }
        },
        ["heartbeat"] = new Recipe
        {
            Seconds = 1f, Loop = true, Gain = 0.9f, LowPass = 220f,
            Sample = (t, n) =>
            {
                float a = Sin(58f, t) * Env(t, 22f);
                float tb = t - 0.27f;
                float b = tb >= 0f ? Sin(50f, tb) * Env(tb, 24f) * 0.8f : 0f;
                return a + b;
            }
        },
        ["reactorHum"] = new Recipe
        {
            Seconds = 4f, Loop = true, Gain = 0.7f, LowPass = 600f,
            Sample = (t, n) =>
            {
                float shimmer = 0.75f + 0.25f * Sin(Snap(0.5f, 4f), t);
                return (Sin(Snap(60f, 4f), t) * 0.5f + Sin(Snap(120f, 4f), t) * 0.28f + Sin(Snap(181f, 4f), t) * 0.14f) * shimmer + n * 0.04f;
            }
        },
        ["trickle"] = new Recipe
        {
            Seconds = 3f, Loop = true, Gain = 0.6f,
            Sample = (t, n) =>
            {
                float rate = Mathf.Abs(Sin(Snap(7f, 3f), t)) * Mathf.Abs(Sin(Snap(11f, 3f), t + 0.4f));
                return n * 0.35f * rate + n * 0.05f;
            }
        },
        ["droneHum"] = new Recipe
        {
            Seconds = 2f, Loop = true, Gain = 0.6f, LowPass = 2200f,
            Sample = (t, n) =>
            {
                float rotor = 0.7f + 0.3f * Sin(Snap(26f, 2f), t);
                return (Saw(Snap(170f, 2f), t) * 0.35f + Sin(Snap(340f, 2f), t) * 0.25f + n * 0.12f) * rotor;
            }
        },

        // ---- occasional ambience one-shots -----------------------------------------------------------------
        ["drip1"] = new Recipe { Seconds = 0.5f, Gain = 0.7f, Sample = (t, n) => Sin(Lerp(1500f, 800f, t * 14f), t) * Env(t, 22f) },
        ["drip2"] = new Recipe { Seconds = 0.5f, Gain = 0.7f, Sample = (t, n) => Sin(Lerp(1100f, 600f, t * 12f), t) * Env(t, 18f) },
        ["drip3"] = new Recipe { Seconds = 0.6f, Gain = 0.7f, Sample = (t, n) => (Sin(Lerp(900f, 480f, t * 10f), t) + 0.3f * Sin(1800f, t)) * Env(t, 15f) },
        ["creak"] = new Recipe
        {
            Seconds = 1.6f, Gain = 0.55f, LowPass = 1200f,
            Sample = (t, n) =>
            {
                float f = 150f + 70f * Mathf.Sin(t * 3.2f) + t * 30f;
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.6f) * Mathf.PI);
                return (Saw(f, t) * 0.5f + n * 0.12f) * env;
            }
        },
        ["rumble"] = new Recipe
        {
            Seconds = 3.5f, Gain = 0.9f, LowPass = 110f,
            Sample = (t, n) => (n * 0.8f + Sin(45f, t) * 0.5f) * Mathf.Sin(Mathf.Clamp01(t / 3.5f) * Mathf.PI)
        },

        // ---- movement and props ----------------------------------------------------------------------------
        ["step1"] = new Recipe { Seconds = 0.2f, Gain = 0.7f, LowPass = 500f, Sample = (t, n) => (n * 0.7f + Sin(90f, t) * 0.7f) * Env(t, 26f) },
        ["step2"] = new Recipe { Seconds = 0.2f, Gain = 0.7f, LowPass = 650f, Sample = (t, n) => (n * 0.7f + Sin(110f, t) * 0.6f) * Env(t, 28f) },
        ["stepMetal1"] = new Recipe { Seconds = 0.28f, Gain = 0.6f, LowPass = 3000f, Sample = (t, n) => (n * 0.4f + Sin(820f, t) * 0.35f + Sin(95f, t) * 0.5f) * Env(t, 24f) },
        ["stepMetal2"] = new Recipe { Seconds = 0.28f, Gain = 0.6f, LowPass = 3000f, Sample = (t, n) => (n * 0.4f + Sin(990f, t) * 0.3f + Sin(105f, t) * 0.5f) * Env(t, 26f) },
        ["splash"] = new Recipe { Seconds = 0.45f, Gain = 0.7f, LowPass = 2500f, Sample = (t, n) => n * Env(t, 7f) * (0.5f + 0.5f * Mathf.Sin(t * 60f)) },
        ["propThud"] = new Recipe { Seconds = 0.3f, Gain = 0.8f, LowPass = 500f, Sample = (t, n) => (n * 0.6f + Sin(70f, t)) * Env(t, 16f) },
        ["doorOpen"] = new Recipe
        {
            Seconds = 1.1f, Gain = 0.6f, LowPass = 1500f,
            Sample = (t, n) =>
            {
                float click = t < 0.04f ? n * 0.8f : 0f;
                float f = 120f + 90f * Mathf.Sin(t * 4f);
                float env = Mathf.Sin(Mathf.Clamp01((t - 0.05f) / 1.0f) * Mathf.PI);
                return click + (Saw(f, t) * 0.5f + n * 0.1f) * Mathf.Max(0f, env);
            }
        },
        ["doorClose"] = new Recipe
        {
            Seconds = 0.7f, Gain = 0.8f, LowPass = 1200f,
            Sample = (t, n) =>
            {
                float thud = (Sin(75f, t) * 0.9f + n * 0.4f) * Env(t, 14f);
                float latch = t > 0.28f ? (n * 0.5f + Sin(1400f, t) * 0.3f) * Env(t - 0.28f, 55f) : 0f;
                return thud * (t < 0.28f ? 0.4f : 1f) + latch;
            }
        },
        ["crateOpen"] = new Recipe
        {
            Seconds = 0.8f, Gain = 0.7f, LowPass = 3500f,
            Sample = (t, n) =>
            {
                float latch = t < 0.06f ? (n * 0.7f + Sin(1100f, t) * 0.4f) * Env(t, 40f) : 0f;
                float hinge = Saw(Lerp(330f, 520f, (t - 0.06f) * 2f), t) * 0.25f * Mathf.Sin(Mathf.Clamp01((t - 0.06f) / 0.7f) * Mathf.PI);
                return latch + Mathf.Max(0f, hinge);
            }
        },
        ["denied"] = new Recipe { Seconds = 0.3f, Gain = 0.5f, LowPass = 1200f, Sample = (t, n) => Sq(t < 0.14f ? 190f : 150f, t) * 0.5f * (t % 0.15f < 0.12f ? 1f : 0f) },
        ["heal"] = new Recipe
        {
            Seconds = 0.9f, Gain = 0.6f,
            Sample = (t, n) => (Sin(523f, t) * Env(t, 5f) + (t > 0.12f ? Sin(659f, t) * Env(t - 0.12f, 5f) : 0f) + (t > 0.24f ? Sin(784f, t) * Env(t - 0.24f, 4f) : 0f)) * 0.4f
        },

        // ---- agents ----------------------------------------------------------------------------------------
        ["growl"] = new Recipe
        {
            Seconds = 1.0f, Gain = 0.8f, LowPass = 900f,
            Sample = (t, n) =>
            {
                float f = 72f + 8f * Mathf.Sin(t * 30f);
                float env = Mathf.Sin(Mathf.Clamp01(t / 1f) * Mathf.PI);
                return (Saw(f, t) * 0.7f + n * 0.25f) * (0.6f + 0.4f * Mathf.Sin(t * 70f)) * env;
            }
        },
        ["bark"] = new Recipe
        {
            Seconds = 0.4f, Gain = 0.85f, LowPass = 3200f,
            Sample = (t, n) =>
            {
                float f = Lerp(260f, 130f, t * 4f);
                float ring = Sin(45f, t);
                return (Sq(f, t) * 0.5f * (0.6f + 0.4f * ring) + n * 0.25f * Env(t, 25f)) * Env(t, 7f);
            }
        },
        ["servo"] = new Recipe
        {
            Seconds = 1.2f, Gain = 0.45f, LowPass = 3000f,
            Sample = (t, n) =>
            {
                float f = 300f + 600f * Mathf.Sin(Mathf.Clamp01(t / 1.2f) * Mathf.PI);
                return (Sin(f, t) * 0.5f + Saw(f * 0.5f, t) * 0.2f) * Mathf.Sin(Mathf.Clamp01(t / 1.2f) * Mathf.PI);
            }
        },
        ["bite"] = new Recipe { Seconds = 0.25f, Gain = 0.9f, LowPass = 4000f, Sample = (t, n) => (n * 0.6f + Sin(1500f, t) * 0.4f + Sin(210f, t) * 0.5f) * Env(t, 22f) },
        ["pawMetal"] = new Recipe { Seconds = 0.12f, Gain = 0.5f, LowPass = 4000f, Sample = (t, n) => (n * 0.3f + Sin(1250f, t) * 0.35f) * Env(t, 50f) },
        ["zap"] = new Recipe { Seconds = 0.35f, Gain = 0.8f, LowPass = 5000f, Sample = (t, n) => (Sin(Lerp(2100f, 260f, t * 4f), t) * 0.6f + n * 0.25f * Env(t, 30f)) * Env(t, 9f) },
        ["lockOn"] = new Recipe { Seconds = 0.45f, Gain = 0.5f, Sample = (t, n) => Sin(t < 0.2f ? 1000f : 1400f, t) * 0.5f * ((t % 0.2f) < 0.12f ? 1f : 0f) },
        ["alertBang"] = new Recipe { Seconds = 0.5f, Gain = 0.75f, LowPass = 3500f, Sample = (t, n) => (t < 0.15f ? Sq(880f, t) : Sq(1320f, t)) * 0.4f * Env(t, 5f) },
        ["investigateBlip"] = new Recipe { Seconds = 0.4f, Gain = 0.5f, Sample = (t, n) => Sin(t < 0.18f ? 520f : 700f, t) * 0.5f * Env(t % 0.18f, 14f) },
        ["medicShot"] = new Recipe { Seconds = 0.25f, Gain = 0.6f, LowPass = 4000f, Sample = (t, n) => (Sin(Lerp(1500f, 400f, t * 6f), t) * 0.5f + n * 0.2f * Env(t, 40f)) * Env(t, 12f) },

        // ---- interface and game states ---------------------------------------------------------------------
        ["click"] = new Recipe { Seconds = 0.07f, Gain = 0.6f, Sample = (t, n) => (Sin(1800f, t) * 0.5f + n * 0.2f) * Env(t, 70f) },
        ["hitMarker"] = new Recipe { Seconds = 0.08f, Gain = 0.55f, Sample = (t, n) => Sin(2300f, t) * Env(t, 60f) },
        ["start"] = new Recipe
        {
            Seconds = 1.6f, Gain = 0.6f,
            Sample = (t, n) => (Sin(110f, t) * Env(t, 2f) * 0.5f + Sin(220f, t) * Env(t, 2.5f) * 0.3f + (t > 0.3f ? Sin(330f, t) * Env(t - 0.3f, 3f) * 0.3f : 0f)) * Mathf.Min(1f, t * 8f)
        },
        ["win"] = new Recipe
        {
            Seconds = 3.2f, Gain = 0.65f,
            Sample = (t, n) =>
            {
                float s = 0f;
                float[] notes = { 262f, 330f, 392f, 523f };
                for (int i = 0; i < notes.Length; i++)
                {
                    float tn = t - i * 0.22f;
                    if (tn >= 0f) s += (Sin(notes[i], tn) + 0.3f * Sin(notes[i] * 2f, tn)) * Env(tn, 1.4f) * 0.28f;
                }
                return s;
            }
        },
        ["lose"] = new Recipe
        {
            Seconds = 3.4f, Gain = 0.7f, LowPass = 900f,
            Sample = (t, n) =>
            {
                float f = Lerp(180f, 48f, t / 3f);
                return (Saw(f, t) * 0.45f + Sin(f * 0.5f, t) * 0.5f + n * 0.12f) * Env(t, 0.9f) * Mathf.Min(1f, t * 20f);
            }
        },
    };

    static AudioClip Build(string name, Recipe r)
    {
        int count = Mathf.CeilToInt(r.Seconds * Rate);
        var data = new float[count];
        var rng = new System.Random(name.GetHashCode());
        float lowPass = r.LowPass > 0f ? 1f - Mathf.Exp(-2f * Mathf.PI * r.LowPass / Rate) : 1f;
        float state = 0f;
        for (int i = 0; i < count; i++)
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float v = r.Sample(i / (float)Rate, noise);
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            state += (v - state) * lowPass;
            data[i] = state;
        }

        if (r.Loop)
        {
            // Cross-fade the end into the start so filtered noise repeats without a click.
            int fade = Mathf.Min(count / 4, Mathf.RoundToInt(0.25f * Rate));
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                int tail = count - fade + i;
                data[tail] = data[tail] * (1f - k) + data[i] * k;
            }
        }
        else
        {
            // Short fades at both ends stop non-looping sounds popping.
            int fade = Mathf.Min(count / 2, Mathf.RoundToInt(0.004f * Rate));
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] *= k;
                data[count - 1 - i] *= k;
            }
        }

        // Normalise to a consistent loudness, then apply the recipe's gain.
        float peak = 0.0001f;
        foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        float scale = r.Gain / peak;
        for (int i = 0; i < count; i++) data[i] *= scale;

        var clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
