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
        public float RestartBias = 0.7f;      // chance a restart lands near where the trail ended / player was last known
        public float AnchorRange = 8f;        // how far from that anchor a biased restart may land
        public float AnchorMaxAge = 30f;      // last-known position older than this is ignored
    }

    readonly ScentGrid grid;
    readonly Func<Vector3, Vector2Int> toCell;
    readonly Func<Vector2Int, Vector3> toWorld;
    readonly Settings cfg;
    readonly System.Random rng;

    float stuckSince = -1f;
    float lostSince = -1f;
    bool barked;
    Vector2Int lastTrailCell;
    bool hasTrail;

    // A widening jump (crossing a gap in the trail) is a commitment. Without one, the first step into the gap
    // lands on wiped scent, the plain climb sees stronger scent behind and turns back, and the dog dithers.
    Vector2Int jumpTarget;
    bool jumping;
    float jumpUntil;

    // Cells the body reported as unreachable (a stronger cell on the far side of a wall is a grid neighbour but not a
    // walkable one). They are skipped for a few seconds so the dog does not keep choosing the same dead end.
    readonly System.Collections.Generic.Dictionary<Vector2Int, float> rejected = new System.Collections.Generic.Dictionary<Vector2Int, float>();
    float now;
    public int Rejections { get; private set; }

    public void RejectTarget(Vector3 world, float seconds = 6f)
    {
        Vector2Int cell = toCell(world);
        rejected[cell] = now + seconds;
        Rejections++;
        if (jumping && jumpTarget == cell) jumping = false;
    }

    bool IsRejected(int x, int z) => rejected.TryGetValue(new Vector2Int(x, z), out float until) && until > now;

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
        now = p.TimeNow;
        // Eyes beat nose: a visible player is chased directly.
        // Being shot also counts: the dog turns on whoever hurt it, even if it cannot see them yet.
        if (p.CanSeePlayer || p.WasJustShot)
        {
            Reset();
            Mode = DogMode.Chase;
            return new AgentAction { Type = ActionType.Attack, Target = p.PlayerPosition, Reason = p.CanSeePlayer ? "sees player" : "was shot, turning on attacker" };
        }

        Vector2Int self = toCell(p.SelfPosition);
        float here = grid.Get(self.x, self.y);

        // Finish a jump in progress: keep going to the far side of the gap until we get there or give up.
        if (jumping)
        {
            bool arrived = Mathf.Abs(self.x - jumpTarget.x) <= 1 && Mathf.Abs(self.y - jumpTarget.y) <= 1;
            if (arrived || p.TimeNow > jumpUntil) jumping = false;
            else
            {
                Mode = DogMode.Widen;
                return new AgentAction { Type = ActionType.MoveTo, Target = toWorld(jumpTarget), Reason = "crossing the gap in the trail" };
            }
        }

        // Hill climbing, widening the neighbourhood one ring at a time.
        for (int r = 1; r <= cfg.MaxRadius; r++)
        {
            if (!grid.BestInRadius(self.x, self.y, r, Math.Max(here, cfg.MinScent), out int bx, out int bz, IsRejected))
                continue;

            if (r > 1)
            {
                Widenings++;
                Mode = DogMode.Widen;
                // Commit to the far side. Allow about a second per cell of the jump, plus a little slack.
                jumping = true;
                jumpTarget = new Vector2Int(bx, bz);
                jumpUntil = p.TimeNow + 1f + r * 1.0f;
            }
            else Mode = DogMode.Follow;
            Radius = r;
            lastTrailCell = new Vector2Int(bx, bz);
            hasTrail = true;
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
        // Biased restart: usually search near the last known player position (if recent), else where the
        // trail ended, otherwise anywhere near the dog. Still random, but not hopeless.
        Vector3 target;
        bool biased = rng.NextDouble() < cfg.RestartBias;
        if (biased && p.TimeSinceSeen < cfg.AnchorMaxAge && p.LastKnownPlayerPos != Vector3.zero)
            target = RandomWalkable(toCell(p.LastKnownPlayerPos), cfg.AnchorRange, p.SelfPosition);
        else if (biased && hasTrail)
            target = RandomWalkable(lastTrailCell, cfg.AnchorRange, p.SelfPosition);
        else
            target = RandomWalkable(self, cfg.RestartRange, p.SelfPosition);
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

    Vector3 RandomWalkable(Vector2Int centre, float rangeMetres, Vector3 fallback)
    {
        int range = Mathf.Max(1, Mathf.CeilToInt(rangeMetres));
        for (int attempt = 0; attempt < 40; attempt++)
        {
            int x = centre.x + rng.Next(-range, range + 1);
            int z = centre.y + rng.Next(-range, range + 1);
            if (grid.IsWalkable(x, z))
                return toWorld(new Vector2Int(x, z));
        }
        return fallback;
    }
}
