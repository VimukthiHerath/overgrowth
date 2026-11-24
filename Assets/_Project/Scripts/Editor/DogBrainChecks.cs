using UnityEditor;
using UnityEngine;

// Plain checks for the dog's scent grid and brain. Run from Tools/Dogs - Run Brain Checks.
public static class DogBrainChecks
{
    static int failures;

    static void Check(bool ok, string name)
    {
        if (!ok) { failures++; Debug.LogError("DogBrainChecks FAIL: " + name); }
    }

    static DogBrain MakeBrain(ScentGrid g, DogBrain.Settings s = null) =>
        new DogBrain(g, v => new Vector2Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.z)),
            c => new Vector3(c.x + 0.5f, 0f, c.y + 0.5f), s, 1);

    static ScentGrid Open(int w, int d)
    {
        var g = new ScentGrid(w, d);
        for (int z = 0; z < d; z++) for (int x = 0; x < w; x++) g.SetWalkable(x, z, true);
        return g;
    }

    static Percept At(int x, int z, float t, bool sees = false) => new Percept
    {
        SelfPosition = new Vector3(x + 0.5f, 0f, z + 0.5f), TimeNow = t, CanSeePlayer = sees,
        PlayerPosition = new Vector3(20.5f, 0f, 20.5f)
    };


    // Walks a player along a corridor with a flooded strip across it and lets the dog follow the trail.
    static void SimulateWaterCrossing(int waterWidth, bool expectArrive)
    {
        var g = Open(40, 5);
        for (int x = 15; x < 15 + waterWidth; x++)
            for (int z = 0; z < 5; z++) g.SetFlooded(x, z, 1e9f);
        var brain = MakeBrain(g);
        int dogX = 2, dogZ = 2, playerX = 2;
        const float dt = 0.25f;
        float t = 0f;
        int reversals = 0, lastDirection = 0;
        for (int step = 0; step < 600; step++, t += dt)
        {
            if (playerX < 36 && step % 2 == 0) playerX++;
            g.Deposit(playerX, 2, t);
            g.Decay(dt, 8f, t);
            int widenBefore = brain.Widenings;
            AgentAction a = brain.Decide(At(dogX, dogZ, t));
            if (a.Type == ActionType.MoveTo)
            {
                int tx = Mathf.FloorToInt(a.Target.x), tz = Mathf.FloorToInt(a.Target.z);
                int stepX = Mathf.Clamp(tx - dogX, -1, 1);
                if (stepX != 0 && lastDirection != 0 && stepX != lastDirection) reversals++;
                if (stepX != 0) lastDirection = stepX;
                dogX += stepX;
                dogZ += Mathf.Clamp(tz - dogZ, -1, 1);
            }
            if (dogX >= 34) break;
        }
        bool arrived = dogX >= 34;
        Debug.Log($"DogBrainChecks sim (water {waterWidth} wide): arrived={arrived} at {t:F1}s, widenings={brain.Widenings}, localMax={brain.LocalMaxHits}, restarts={brain.Restarts}, turned back {reversals}x");
        Check(arrived == expectArrive, $"water crossing {waterWidth} wide arrival == {expectArrive}");
        // Regression: the dog used to step into the water, climb back out, and repeat for half a minute.
        Check(!expectArrive || t < 30f, $"water {waterWidth} wide is crossed without dithering (arrived at {t:F1} s)");
        Check(reversals <= 4, $"water {waterWidth} wide: dog turned back {reversals} times (limit 4)");
    }

    [MenuItem("Tools/Dogs - Run Brain Checks")]
    public static void Run()
    {
        failures = 0;

        // Decay halves scent after one half-life.
        var g = Open(10, 10);
        g.Deposit(5, 5, 0f);
        g.Decay(8f, 8f, 8f);
        Check(Mathf.Abs(g.Get(5, 5) - 0.5f) < 0.01f, "decay halves in one half-life");

        // Deposit is a max, not a sum.
        g = Open(10, 10);
        g.Deposit(5, 5, 0f); g.Deposit(5, 5, 0.1f);
        Check(g.Get(5, 5) == 1f, "deposit does not stack");

        // Flooded cell holds no scent and rejects new deposits until it dries.
        g = Open(10, 10);
        g.SetFlooded(5, 5, 4f);
        g.Deposit(5, 5, 1f);
        Check(g.Get(5, 5) == 0f, "flooded cell stays empty");
        g.Deposit(5, 5, 5f);
        Check(g.Get(5, 5) == 1f, "dry cell takes scent again");

        // Hill climbing follows an increasing gradient.
        g = Open(12, 3);
        for (int x = 0; x < 12; x++) g.Deposit(x, 1, 0f, x / 12f + 0.05f, 0f);
        var brain = MakeBrain(g);
        AgentAction a = brain.Decide(At(3, 1, 0f));
        Check(a.Type == ActionType.MoveTo && Mathf.FloorToInt(a.Target.x) == 4, "climbs toward stronger cell");
        Check(brain.Mode == DogMode.Follow, "mode follow at radius 1");

        // Gap in the trail: radius widens to jump it.
        g = Open(12, 3);
        for (int x = 0; x <= 3; x++) g.Deposit(x, 1, 0f, 0.3f, 0f);
        for (int x = 6; x <= 9; x++) g.Deposit(x, 1, 0f, 0.8f, 0f);
        brain = MakeBrain(g);
        a = brain.Decide(At(3, 1, 0f));
        Check(a.Type == ActionType.MoveTo && Mathf.FloorToInt(a.Target.x) >= 6 && brain.Radius >= 3, "widens across a gap");
        Check(brain.Widenings == 1, "widening counted");

        // Local maximum: sniff first, then random restart.
        g = Open(30, 30);
        g.Deposit(15, 15, 0f);
        brain = MakeBrain(g);
        a = brain.Decide(At(15, 15, 0f));
        Check(a.Type == ActionType.Investigate && brain.Mode == DogMode.Sniff, "sniffs at local max");
        a = brain.Decide(At(15, 15, 2f));
        Check(a.Type == ActionType.MoveTo && brain.Mode == DogMode.Restart && brain.Restarts == 1, "random restart after sniff");
        Check(brain.LocalMaxHits == 1, "local max counted once");

        // Lost long enough: restart broadcasts a bark once.
        g = Open(30, 30);
        brain = MakeBrain(g);
        brain.Decide(At(5, 5, 0f));
        a = brain.Decide(At(5, 5, 2f));
        Check(!a.Broadcast, "no bark yet");
        brain.Decide(At(5, 5, 8f));              // sniffs again after the first restart
        a = brain.Decide(At(5, 5, 10f));         // second restart, lost for 10 s
        Check(a.Broadcast, "bark after lost too long");
        brain.Decide(At(5, 5, 12f));
        a = brain.Decide(At(5, 5, 14f));
        Check(!a.Broadcast, "bark only once per loss");

        // Seeing the player overrides scent.
        a = brain.Decide(At(5, 5, 15f, true));
        Check(a.Type == ActionType.Attack && brain.Mode == DogMode.Chase, "chases visible player");

        // Biased restart lands near the last known player position, not near the dog.
        g = Open(60, 60);
        var biasCfg = new DogBrain.Settings { RestartBias = 1f, AnchorRange = 8f, SniffSeconds = 0f };
        brain = MakeBrain(g, biasCfg);
        bool allNear = true;
        for (int i = 0; i < 20; i++)
        {
            Percept lost = At(50, 50, i * 2f);
            lost.LastKnownPlayerPos = new Vector3(10.5f, 0f, 10.5f);
            lost.TimeSinceSeen = 2f;
            brain.Decide(lost);
            a = brain.Decide(lost);
            if (Mathf.Abs(a.Target.x - 10.5f) > 9f || Mathf.Abs(a.Target.z - 10.5f) > 9f) allNear = false;
        }
        Check(allNear, "biased restart lands near last known position");

        SimulateWaterCrossing(2, true);
        SimulateWaterCrossing(3, true);

        // Being shot makes the dog attack even without sight.
        g = Open(30, 30);
        brain = MakeBrain(g);
        Percept shot = At(5, 5, 0f);
        shot.WasJustShot = true;
        a = brain.Decide(shot);
        Check(a.Type == ActionType.Attack && brain.Mode == DogMode.Chase, "turns on attacker when shot");

        if (failures == 0) Debug.Log("DogBrainChecks: all checks passed.");
    }
}
