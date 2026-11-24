using System;
using UnityEngine;

public static class DroneBrainChecks
{
    private static int assertions;
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); assertions++; }

    private static Percept Seen(float time = 0) => new Percept
    {
        SelfPosition = new Vector3(10.5f, 3.5f, 15.5f), SelfHealth01 = 1,
        CanSeePlayer = true, PlayerPosition = new Vector3(15.5f, 0, 15.5f),
        PlayerForward = new Vector3(0, 0, 1), TimeNow = time
    };

    private static DroneBrain Brain(TestGrid grid, WatchPointClaims claims = null, Vector3[] patrol = null) =>
        new DroneBrain(grid, 30, 30, 1, patrol ?? new[] { new Vector3(2.5f, 0, 2.5f), new Vector3(25.5f, 0, 25.5f) },
            claims, new DroneSettings { WatchDistance = 6 });

    public static void Main()
    {
        var grid = new TestGrid();
        var claims = new WatchPointClaims();
        using (var brain = Brain(grid, claims))
        {
            Percept p = Seen();
            p.CanSeePlayer = false;
            AgentAction action = brain.Decide(p);
            Check(action.Type == ActionType.MoveTo && action.Reason.StartsWith("Patrol") && !action.Broadcast,
                "Unseen player must produce patrol without alerts.");
            Check(action.Path.Length > 0 && action.Target == new Vector3(2.5f, 0, 2.5f), "Patrol must supply a reachable path.");
            p = Seen();
            action = brain.Decide(p);
            Check(action.Broadcast && action.Path.Length > 0 && action.Reason.StartsWith("Shadow"), "First sight must plan and alert.");
            Check(action.Target.z < p.PlayerPosition.z, "Observation point should prefer behind the player.");
            Check(action.Target.y == 0 && action.Path[0].y == 0, "Motor handoff uses ground points, not a doubled hover offset.");
            Check(claims.Count == 1, "Chosen watch point must be claimed.");

            int plans = brain.PlanCount;
            p.TimeNow = 0.25f; p.PlayerForward = new Vector3(0, 0, -1);
            action = brain.Decide(p);
            Check(!action.Broadcast && brain.PlanCount == plans, "Player spinning must not cause every-think replanning or alert spam.");
            p.TimeNow = 1;
            brain.Decide(p);
            Check(brain.PlanCount == plans + 1, "Tracking must replan at one second.");
            p.TimeNow = 2.99f;
            Check(!brain.Decide(p).Broadcast, "Alert must not fire before three seconds.");
            p.TimeNow = 3;
            action = brain.Decide(p);
            Check(action.Broadcast, "Alert must repeat at three seconds.");

            Vector3 lastTarget = action.Target;
            p.TimeNow = 4; p.CanSeePlayer = false;
            p.PlayerPosition = new Vector3(float.NaN, float.NaN, float.NaN);
            p.PlayerForward = new Vector3(float.NaN, float.NaN, float.NaN);
            grid.ForbidLiveMap = true;
            action = brain.Decide(p);
            Check(!action.Broadcast && action.Type == ActionType.Investigate && action.Target == lastTarget,
                "Lost sight must follow cached information without live player/map leakage.");
            p.TimeNow = 8;
            action = brain.Decide(p);
            Check(action.Reason.StartsWith("Patrol") && !action.Broadcast && claims.Count == 0,
                "Five seconds after last sight, release the claim and return to patrol.");
            grid.ForbidLiveMap = false;

            p = Seen(9); p.SelfHealth01 = 0.2f;
            action = brain.Decide(p);
            Check(action.Type == ActionType.Retreat && !action.Broadcast && action.Target == new Vector3(2.5f, 0, 2.5f),
                "Low health must retreat to patrol start without alerts.");
            p.SelfHealth01 = 0;
            action = brain.Decide(p);
            Check(action.Type == ActionType.Idle && action.Path.Length == 0 && !action.Broadcast, "Disabled drone must stop.");
        }
        Check(claims.Count == 0, "Disposal must release watch claims.");

        using (var first = Brain(grid, claims))
        using (var second = Brain(grid, claims))
        {
            var a = first.Decide(Seen()); var b = second.Decide(Seen());
            Check(a.Target != b.Target && claims.Count == 2, "Two drones should claim different observation cells.");
        }
        Check(claims.Count == 0, "Removing both drones must clear their claims.");

        using (var noPatrol = Brain(grid, patrol: Array.Empty<Vector3>()))
        {
            Percept p = Seen(); p.CanSeePlayer = false;
            Check(noPatrol.Decide(p).Type == ActionType.Idle, "Missing patrol route must be handled safely.");
            p.SelfHealth01 = 0.2f;
            Check(noPatrol.Decide(p).Type == ActionType.Idle, "Retreat without a start must not throw.");
        }

        grid.Blocked[2, 2] = true;
        using (var skipBlocked = Brain(grid))
        {
            Percept p = Seen(); p.CanSeePlayer = false;
            Check(skipBlocked.Decide(p).Target == new Vector3(25.5f, 0, 25.5f), "Skip an unreachable patrol point.");
        }
        grid.Blocked[2, 2] = false;

        using (var reroute = Brain(grid))
        {
            Percept p = Seen();
            AgentAction action = reroute.Decide(p);
            Vector2Int block = grid.ToCell(action.Path[1]);
            grid.Blocked[block.x, block.y] = true;
            int before = reroute.PlanCount;
            p.TimeNow = 0.25f;
            action = reroute.Decide(p);
            Check(reroute.PlanCount == before + 1, "Invalidated route must replan immediately.");
            foreach (Vector3 point in action.Path) Check(grid.Walkable(grid.ToCell(point)), "Replanned route contains blocked cell.");
            grid.Blocked[block.x, block.y] = false;
        }

        var isolated = new TestGrid();
        for (int x = 0; x < 30; x++)
        for (int z = 0; z < 30; z++) isolated.Blocked[x, z] = true;
        isolated.Blocked[10, 15] = false;
        using (var stuck = Brain(isolated))
        {
            Percept p = Seen();
            AgentAction action = stuck.Decide(p);
            Check(action.Type == ActionType.Idle && action.Path.Length == 0 && action.Broadcast,
                "Unreachable observation points must produce a safe idle while still alerting on sight.");
            int plans = stuck.PlanCount;
            p.TimeNow = 0.25f;
            Check(!stuck.Decide(p).Broadcast && stuck.PlanCount == plans, "No-route retries must be throttled.");
        }

        grid.HideAll = true;
        using (var hidden = Brain(grid))
            Check(hidden.Decide(Seen()).Path.Length > 0, "No visible watch sample should still permit a reachable fallback.");
        Console.WriteLine($"PASS: {assertions} drone decision assertions (patrol, shadow, claims, alert timing, lost sight, retreat, disabled and blocked routes).");
    }

    private sealed class TestGrid : IGridView
    {
        public readonly bool[,] Blocked = new bool[30, 30];
        public bool ForbidLiveMap, HideAll;
        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < 30 && c.y < 30;
        public bool Walkable(Vector2Int c) => InBounds(c) && !Blocked[c.x, c.y];
        public float Visible(Vector2Int c)
        { if (ForbidLiveMap) throw new Exception("Brain read current visibility without sight."); return HideAll ? 0 : 1; }
        public float Threat(Vector2Int c)
        { if (ForbidLiveMap) throw new Exception("Brain read current threat without sight."); return 0; }
        public Vector2Int ToCell(Vector3 world) => new Vector2Int((int)Math.Floor(world.x), (int)Math.Floor(world.z));
        public Vector3 ToWorld(Vector2Int c) => new Vector3(c.x + 0.5f, 0, c.y + 0.5f);
    }
}
