using System;
using UnityEngine;

public enum DogMode { Follow, Widen, Sniff, Restart, Chase }

// Robot Dog brain: plain C# class, no scene lookups (no GameObject.Find / GetComponent / Animator / Rigidbody).
// Local search on a fading scent trail:
//   1. hill climbing: step to the strongest neighbouring cell if it beats the current cell;
//   2. expanding neighbourhood: if no neighbour is better (local maximum or broken trail) widen the radius;
//   3. random restart: if widening finds nothing, sniff briefly then jump to a random walkable cell.
// A trail wiped by flood water looks like a local maximum, so the same escape logic recovers from it.
public sealed class DogBrain : IAgentBrain
{
    public sealed class Settings
    {
        public int MaxRadius = 4;             // widest neighbourhood the nose can search
        public float SniffSeconds = 1.5f;     // pause at a local maximum before restarting
        public float RestartRange = 12f;      // metres: how far a random restart may land from the dog
        public float BarkAfterLostSeconds = 6f;
        public float MinScent = 0.02f;        // cells weaker than this are ignored
    }

    readonly ScentGrid grid;
    readonly Func<Vector3, Vector2Int> toCell;
    readonly Func<Vector2Int, Vector3> toWorld;
    readonly Settings cfg;
    readonly System.Random rng;

    float stuckSince = -1f;
    float lostSince = -1f;
    bool barked;

    // Counters for the debug panel and viva demo.
    public DogMode Mode { get; private set; } = DogMode.Sniff;
    public int Radius { get; private set; } = 1;
    public int LocalMaxHits { get; private set; }
    public int Widenings { get; private set; }
    public int Restarts { get; private set; }

    public DogBrain(ScentGrid grid, Func<Vector3, Vector2Int> toCell, Func<Vector2Int, Vector3> toWorld,
        Settings settings = null, int seed = 0)
    {
        this.grid = grid;
        this.toCell = toCell;
        this.toWorld = toWorld;
        cfg = settings ?? new Settings();
        rng = new System.Random(seed);
    }

    public AgentAction Decide(in Percept p)
    {
        // Eyes beat nose: a visible player is chased directly.
        if (p.CanSeePlayer)
        {
            Reset();
            Mode = DogMode.Chase;
            return new AgentAction { Type = ActionType.Attack, Target = p.PlayerPosition, Reason = "sees player" };
        }

        Vector2Int self = toCell(p.SelfPosition);
        float here = grid.Get(self.x, self.y);

        // Hill climbing, widening the neighbourhood one ring at a time.
        for (int r = 1; r <= cfg.MaxRadius; r++)
        {
            if (!grid.BestInRadius(self.x, self.y, r, Math.Max(here, cfg.MinScent), out int bx, out int bz))
                continue;

            if (r > 1) { Widenings++; Mode = DogMode.Widen; } else Mode = DogMode.Follow;
            Radius = r;
            Reset();
            return new AgentAction
            {
                Type = ActionType.MoveTo,
                Target = toWorld(new Vector2Int(bx, bz)),
                Reason = r == 1 ? "climb to stronger scent" : $"trail broke, widened to radius {r}"
            };
        }

        // Local maximum: nothing stronger within MaxRadius.
        Radius = cfg.MaxRadius;
        if (stuckSince < 0f) { stuckSince = p.TimeNow; LocalMaxHits++; }
        if (lostSince < 0f) lostSince = p.TimeNow;

        if (p.TimeNow - stuckSince < cfg.SniffSeconds)
        {
            Mode = DogMode.Sniff;
            return new AgentAction { Type = ActionType.Investigate, Target = p.SelfPosition, Reason = "local maximum, sniffing" };
        }

        // Random restart.
        Restarts++;
        Mode = DogMode.Restart;
        stuckSince = -1f;
        Vector3 target = RandomWalkable(self, p.SelfPosition);
        bool bark = !barked && p.TimeNow - lostSince >= cfg.BarkAfterLostSeconds;
        if (bark) barked = true;
        return new AgentAction { Type = ActionType.MoveTo, Target = target, Broadcast = bark, Reason = "random restart" };
    }

    void Reset()
    {
        stuckSince = -1f;
        lostSince = -1f;
        barked = false;
    }

    Vector3 RandomWalkable(Vector2Int self, Vector3 fallback)
    {
        int range = Mathf.Max(1, Mathf.CeilToInt(cfg.RestartRange));
        for (int attempt = 0; attempt < 40; attempt++)
        {
            int x = self.x + rng.Next(-range, range + 1);
            int z = self.y + rng.Next(-range, range + 1);
            if (grid.IsWalkable(x, z) && (x != self.x || z != self.y))
                return toWorld(new Vector2Int(x, z));
        }
        return fallback;
    }
}
