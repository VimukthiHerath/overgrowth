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

            Vector3 lastTarget = p.PlayerPosition;
            p.TimeNow = 4; p.CanSeePlayer = false;
            p.PlayerPosition = new Vector3(float.NaN, float.NaN, float.NaN);
            p.PlayerForward = new Vector3(float.NaN, float.NaN, float.NaN);
            grid.ForbidLiveMap = true;
            action = brain.Decide(p);
            Check(!action.Broadcast && action.Type == ActionType.Investigate && action.Target == lastTarget,
                "Lost sight must follow cached information without live player/map leakage.");
            p.TimeNow = 5.1f;
            p.SelfPosition = lastTarget;
            action = brain.Decide(p);
            Check(!action.Broadcast && action.Type == ActionType.Investigate && action.Target != lastTarget &&
                (action.Target - lastTarget).sqrMagnitude <= 16f,
                "On reaching the last-seen point, search a reachable nearby cell without reading the hidden player.");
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

        using (var first = Brain(grid, claims))
        using (var second = Brain(grid, claims))
        using (var third = Brain(grid, claims))
        {
            var agents = new[] { first, second, third };
            for (int turn = 0; turn < 8; turn++)
            {
                Percept percept = Seen(turn * 2);
                double angle = turn * Math.PI / 4;
                percept.PlayerForward = new Vector3((float)Math.Sin(angle), 0, (float)Math.Cos(angle));
                var targets = new Vector3[3];
                for (int i = 0; i < agents.Length; i++)
                {
                    AgentAction action = agents[i].Decide(percept);
                    Check(action.Path.Length > 0, "Each of three drones needs a reachable observation point.");
                    targets[i] = action.Target;
                    for (int j = 0; j < i; j++)
                    {
                        Vector3 offset = targets[i] - targets[j];
                        Check(offset.sqrMagnitude > 2.4f * 2.4f,
                            "Three drones must retain physical spacing as the player turns.");
                    }
                }
            }
        }
        Check(claims.Count == 0, "Three-drone claims must clear on disposal.");

        var narrow = new TestGrid();
        for (int x = 0; x < 30; x++)
        for (int z = 0; z < 30; z++) narrow.Blocked[x, z] = true;
        narrow.Blocked[10, 15] = false;
        narrow.Blocked[9, 15] = false;
        using (var first = Brain(narrow, claims))
        using (var second = Brain(narrow, claims))
        {
            Check(first.Decide(Seen()).Path.Length > 0, "The only free observation point should be reachable.");
            Check(second.Decide(Seen()).Type == ActionType.Idle,
                "A second drone must wait when the only destination is reserved.");
        }

        using (var tracking = Brain(grid))
        {
            Percept p = Seen();
            AgentAction initial = tracking.Decide(p);
            int plans = tracking.PlanCount;
            p.TimeNow = .25f;
            p.PlayerPosition += new Vector3(4, 0, 0);
            AgentAction moved = tracking.Decide(p);
            Check(tracking.PlanCount == plans + 1 && moved.Target != initial.Target,
                "Moving the player more than 3 m must immediately update the observation goal.");
        }

        using (var armed = new DroneBrain(grid, 30, 30, 1, null, settings:
                   new DroneSettings { WatchDistance = 6, MinimumWatchRange = 3, MaximumWatchRange = 7 }))
        {
            Percept p = Seen();
            AgentAction approach = armed.Decide(p);
            float offset = (approach.Target - p.PlayerPosition).magnitude;
            Check(approach.Path.Length > 0 && offset >= 3f && offset <= 7f,
                "Armed drones should approach an observation point inside their attack band.");
        }

        using (var evading = Brain(grid))
        {
            Percept p = Seen();
            evading.Decide(p);
            int plans = evading.PlanCount;
            p.TimeNow = .25f;
            p.PlayerForward = new Vector3(-1, 0, 0);
            evading.Decide(p);
            Check(evading.PlanCount == plans + 1, "Turning towards a drone must trigger immediate evasion.");
            p.TimeNow = .5f;
            evading.Decide(p);
            Check(evading.PlanCount == plans + 1, "Holding the same aim must keep replanning bounded.");
        }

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

        var obscured = new TestGrid();
        for (int x = 11; x <= 19; x++)
        for (int z = 11; z <= 14; z++) obscured.Occluded[x, z] = true;
        using (var visibleRoute = Brain(obscured))
        {
            AgentAction action = visibleRoute.Decide(Seen());
            Check(action.Path.Length > 0, "A sight-preserving route should be available around the obstruction.");
            foreach (Vector3 point in action.Path)
                Check(obscured.Visible(obscured.ToCell(point)) > 0,
                    "A tracking drone should preserve sight when a reachable visible route exists.");
        }
        Console.WriteLine($"PASS: {assertions} drone decision assertions (patrol, shadow, claims, alert timing, lost sight, retreat, disabled and blocked routes).");
    }

    private sealed class TestGrid : IGridView
    {
        public readonly bool[,] Blocked = new bool[30, 30];
        public readonly bool[,] Occluded = new bool[30, 30];
        public bool ForbidLiveMap, HideAll;
        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < 30 && c.y < 30;
        public bool Walkable(Vector2Int c) => InBounds(c) && !Blocked[c.x, c.y];
        public float Visible(Vector2Int c)
        { if (ForbidLiveMap) throw new Exception("Brain read current visibility without sight."); return HideAll || Occluded[c.x, c.y] ? 0 : 1; }
        public float Threat(Vector2Int c)
        { if (ForbidLiveMap) throw new Exception("Brain read current threat without sight."); return 0; }
        public Vector2Int ToCell(Vector3 world) => new Vector2Int((int)Math.Floor(world.x), (int)Math.Floor(world.z));
        public Vector3 ToWorld(Vector2Int c) => new Vector3(c.x + 0.5f, 0, c.y + 0.5f);
    }
}
