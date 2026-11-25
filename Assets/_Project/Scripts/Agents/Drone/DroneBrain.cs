using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class DroneSettings
{
    public float WatchDistance = 12;
    public float MinimumWatchRange;
    public float MaximumWatchRange; // Zero means the observation-only drone has no combat range limit.
    public float ThreatWeight = 8;
    public float ReplanInterval = 1;
    public float AlertInterval = 3;
    public float LoseSightDelay = 5;
    public float EvadeAngle = 30;
    public float FleeHealth = 0.3f;
    public float ArrivalDistance = 1.5f;
    public float WatchSeparation = 2.4f;
}

// Owned by an installer/session, not a global singleton; release claims when a drone is removed.
public sealed class WatchPointClaims
{
    private readonly Dictionary<object, Vector2Int> claims = new Dictionary<object, Vector2Int>();
    public int Count => claims.Count;
    public bool ClaimedByOther(object owner, Vector2Int cell, float separationCells = 0)
    {
        foreach (var entry in claims)
        {
            if (ReferenceEquals(entry.Key, owner)) continue;
            Vector2Int offset = entry.Value - cell;
            if (offset.sqrMagnitude <= separationCells * separationCells) return true;
        }
        return false;
    }
    public void Set(object owner, Vector2Int cell) => claims[owner] = cell;
    public void Release(object owner) => claims.Remove(owner);
}

/// <summary>Spotter decisions only. All world information arrives through data and IGridView.</summary>
public sealed class DroneBrain : IAgentBrain, IDisposable
{
    private readonly IGridView grid;
    private readonly int width, depth;
    private readonly float cellSize;
    private readonly Vector3[] patrol;
    private readonly DroneSettings settings;
    private readonly WatchPointClaims claims;
    private readonly object owner = new object();
    private Vector2Int[] pathCells = Array.Empty<Vector2Int>();
    private Vector3[] path = Array.Empty<Vector3>();
    private Vector3 target;
    private string mode = "Idle";
    private int patrolIndex;
    private float lastPlan = float.NegativeInfinity;
    private float nextAlert = float.NegativeInfinity;
    private float lastSeen = float.NegativeInfinity;
    private Vector3 playerAtPlan;
    private Vector3 lastObserved;
    private bool wasFaced;
    private int searchStep;
    public int PlanCount { get; private set; }

    public DroneBrain(IGridView grid, int width, int depth, float cellSize,
        IReadOnlyList<Vector3> patrolRoute, WatchPointClaims claims = null, DroneSettings settings = null)
    {
        this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
        if (width <= 0 || depth <= 0 || cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        this.width = width; this.depth = depth; this.cellSize = cellSize;
        this.settings = settings ?? new DroneSettings();
        if (this.settings.WatchDistance <= 0 || this.settings.ThreatWeight < 0 ||
            this.settings.ReplanInterval <= 0 || this.settings.AlertInterval < 3 ||
            this.settings.LoseSightDelay <= 0 || this.settings.ArrivalDistance <= 0 || this.settings.WatchSeparation < 0)
            throw new ArgumentException("Drone distances/timers must be positive, threat weight nonnegative, alerts at least 3 s apart.");
        this.claims = claims ?? new WatchPointClaims();
        patrol = new Vector3[patrolRoute == null ? 0 : patrolRoute.Count];
        for (int i = 0; i < patrol.Length; i++) patrol[i] = patrolRoute[i];
    }

    public AgentAction Decide(in Percept p)
    {
        if (p.SelfHealth01 <= 0) { ReleasePath(); return Idle(p, "Disabled", false); }
        if (p.SelfHealth01 < settings.FleeHealth)
        {
            claims.Release(owner);
            if (patrol.Length == 0) return Idle(p, "Retreat: no safe start assigned", false);
            if (NeedsPlan(p, "Retreat")) PlanTo(p, patrol[0], "Retreat", true);
            return path.Length > 0 ? Action(ActionType.Retreat, "Damaged: return to patrol start", false) :
                Idle(p, "Retreat blocked: no route", false);
        }

        if (!p.CanSeePlayer)
        {
            // Do not read live PlayerPosition, PlayerForward or ThreatMap while sight is lost.
            if (p.TimeNow - lastSeen < settings.LoseSightDelay && (mode == "Shadow" || mode == "Investigate"))
            {
                if (mode == "Shadow")
                {
                    // A player turning a corner disappears before a trailing watch point reaches the turn.
                    // Approach the last observed position using only the navigation grid.
                    PlanTo(p, lastObserved, "Investigate", false);
                }
                else if (p.TimeNow - lastPlan >= settings.ReplanInterval &&
                         (path.Length == 0 || !PathUsable() || Distance(p.SelfPosition, target) <= settings.ArrivalDistance))
                {
                    SearchNearLastSeen(p);
                }
                if (path.Length > 0)
                    return Action(ActionType.Investigate, "Lost sight: search around last seen position", false);
                return Idle(p, "Searching: no reachable search point yet", false);
            }
            claims.Release(owner);
            return Patrol(p);
        }

        searchStep = 0;
        lastSeen = p.TimeNow;
        lastObserved = p.PlayerPosition;
        bool broadcast = p.TimeNow >= nextAlert;
        if (broadcast) nextAlert = p.TimeNow + settings.AlertInterval;
        bool faced = Angle(p.PlayerForward, p.SelfPosition - p.PlayerPosition) < settings.EvadeAngle;
        if (NeedsPlan(p, "Shadow") || Distance(p.PlayerPosition, playerAtPlan) > 3 || (faced && !wasFaced))
            PickWatchPoint(p);
        wasFaced = faced;
        if (path.Length == 0) return Idle(p, "Player spotted; no reachable observation point", broadcast);
        float angle = Angle(p.PlayerForward, target - p.PlayerPosition);
        return Action(ActionType.MoveTo, $"Shadow: angle {angle:F0} degrees{(faced ? "; evade player view" : "")}{(broadcast ? "; ALERT" : "")}", broadcast);
    }

    private bool NeedsPlan(in Percept p, string desiredMode) => mode != desiredMode || (pathCells.Length > 0 && !PathUsable()) ||
        p.TimeNow - lastPlan >= settings.ReplanInterval;

    private void PickWatchPoint(in Percept p)
    {
        var candidates = new List<Candidate>();
        var sampled = new HashSet<Vector2Int>();
        // Additional distances keep observation goals available in narrow corridors.
        float[] radii = { 1, 1.5f, 2, .5f };
        foreach (float radius in radii)
        for (int k = 0; k < 16; k++)
        {
            double a = k * Math.PI * 2 / 16;
            Vector3 point = p.PlayerPosition + new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * settings.WatchDistance * radius;
            Vector2Int cell = grid.ToCell(point);
            if (!grid.InBounds(cell) || !grid.Walkable(cell) || !sampled.Add(cell)) continue;
            if (claims.ClaimedByOther(owner, cell, settings.WatchSeparation / cellSize)) continue;
            point = grid.ToWorld(cell);
            float distance = Distance(point, p.PlayerPosition);
            if (distance < settings.MinimumWatchRange ||
                (settings.MaximumWatchRange > 0f && distance > settings.MaximumWatchRange))
                continue;
            float score = 0.5f * Angle(p.PlayerForward, point - p.PlayerPosition) / 180f
                + 0.3f * grid.Visible(cell)
                + 0.2f * (1 - Math.Min(1, Distance(point, p.SelfPosition) / 30))
                - .3f * Math.Abs(radius - 1);
            candidates.Add(new Candidate(cell, point, score));
        }
        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        mode = "Shadow";
        lastPlan = p.TimeNow;
        playerAtPlan = p.PlayerPosition;
        PlanCount++;
        path = Array.Empty<Vector3>();
        pathCells = Array.Empty<Vector2Int>();
        claims.Release(owner);
        // Prefer keeping sight across the route before considering hidden detours.
        for (int pass = 0; pass < 2; pass++)
        foreach (Candidate candidate in candidates)
        {
            GridPathResult route = Route(p.SelfPosition, candidate.Cell, true, pass == 0);
            if (route.Status != GridPathStatus.Found) continue;
            SetPath(route, candidate.Point);
            claims.Set(owner, candidate.Cell);
            return;
        }
    }

    private void SearchNearLastSeen(in Percept p)
    {
        const int directions = 8;
        float radius = Math.Max(cellSize * 2f, settings.ArrivalDistance + cellSize);
        for (int attempt = 0; attempt < directions; attempt++)
        {
            double angle = (searchStep++ % directions) * Math.PI * 2 / directions;
            Vector3 point = lastObserved + new Vector3((float)Math.Cos(angle), 0, (float)Math.Sin(angle)) * radius;
            Vector2Int cell = grid.ToCell(point);
            if (!grid.InBounds(cell) || Distance(p.SelfPosition, grid.ToWorld(cell)) <= settings.ArrivalDistance)
                continue;

            PlanTo(p, point, "Investigate", false);
            if (path.Length > 0)
                return;
        }
        path = Array.Empty<Vector3>();
        pathCells = Array.Empty<Vector2Int>();
        lastPlan = p.TimeNow;
    }

    private AgentAction Patrol(in Percept p)
    {
        if (patrol.Length == 0) { ReleasePath(); return Idle(p, "Idle: no patrol route", false); }
        if (Distance(p.SelfPosition, patrol[patrolIndex]) < settings.ArrivalDistance)
        {
            patrolIndex = (patrolIndex + 1) % patrol.Length;
            mode = "Idle";
        }
        if (NeedsPlan(p, "Patrol"))
        {
            // Skip unavailable patrol points instead of sending a motor an invalid destination.
            for (int attempts = 0; attempts < patrol.Length; attempts++)
            {
                PlanTo(p, patrol[patrolIndex], "Patrol", false);
                if (path.Length > 0) break;
                patrolIndex = (patrolIndex + 1) % patrol.Length;
            }
        }
        return path.Length > 0 ? Action(ActionType.MoveTo, $"Patrol: point {patrolIndex + 1}", false) :
            Idle(p, "Patrol blocked: no reachable point", false);
    }

    private void PlanTo(in Percept p, Vector3 destination, string desiredMode, bool useThreat)
    {
        mode = desiredMode;
        lastPlan = p.TimeNow;
        PlanCount++;
        Vector2Int cell = grid.ToCell(destination);
        GridPathResult route = Route(p.SelfPosition, cell, useThreat);
        if (route.Status == GridPathStatus.Found) SetPath(route, grid.ToWorld(cell));
        else { pathCells = Array.Empty<Vector2Int>(); path = Array.Empty<Vector3>(); }
    }

    private GridPathResult Route(Vector3 start, Vector2Int goal, bool useThreat, bool keepSight = false)
    {
        Vector2Int startCell = grid.ToCell(start);
        return AStarPathfinder.FindPath(width, depth, startCell, goal,
            cell => grid.Walkable(cell) && (!keepSight || cell == startCell || grid.Visible(cell) > 0), cellSize,
            useThreat ? (Func<Vector2Int, float>)(cell => 1 + settings.ThreatWeight * grid.Threat(cell)) : null);
    }

    private void SetPath(GridPathResult route, Vector3 destination)
    {
        pathCells = route.Cells;
        path = new Vector3[pathCells.Length];
        for (int i = 0; i < path.Length; i++) path[i] = grid.ToWorld(pathCells[i]);
        target = destination;
    }

    private bool PathUsable()
    {
        if (pathCells.Length == 0) return false;
        for (int i = 0; i < pathCells.Length; i++)
        {
            Vector2Int cell = pathCells[i];
            if (!grid.InBounds(cell) || !grid.Walkable(cell)) return false;
            if (i == 0) continue;
            Vector2Int previous = pathCells[i - 1];
            if (previous.x != cell.x && previous.y != cell.y &&
                (!grid.Walkable(new Vector2Int(previous.x, cell.y)) || !grid.Walkable(new Vector2Int(cell.x, previous.y))))
                return false;
        }
        return true;
    }

    private AgentAction Action(ActionType type, string reason, bool broadcast) => new AgentAction
    { Type = type, Target = target, Path = path, Broadcast = broadcast, Reason = reason };

    private static AgentAction Idle(in Percept p, string reason, bool broadcast) => new AgentAction
    { Type = ActionType.Idle, Target = p.SelfPosition, Path = Array.Empty<Vector3>(), Broadcast = broadcast, Reason = reason };

    private void ReleasePath()
    { claims.Release(owner); path = Array.Empty<Vector3>(); pathCells = Array.Empty<Vector2Int>(); mode = "Idle"; }
    public void Dispose() => ReleasePath();

    private static float Distance(Vector3 a, Vector3 b)
    { double dx = a.x - b.x, dz = a.z - b.z; return (float)Math.Sqrt(dx * dx + dz * dz); }

    private static float Angle(Vector3 forward, Vector3 direction)
    {
        double length = Math.Sqrt((forward.x * forward.x + forward.z * forward.z) *
            (direction.x * direction.x + direction.z * direction.z));
        if (length < 0.00001) return 0;
        double dot = (forward.x * direction.x + forward.z * direction.z) / length;
        return (float)(Math.Acos(Math.Max(-1, Math.Min(1, dot))) * 180 / Math.PI);
    }

    private readonly struct Candidate
    {
        public readonly Vector2Int Cell;
        public readonly Vector3 Point;
        public readonly float Score;
        public Candidate(Vector2Int cell, Vector3 point, float score) { Cell = cell; Point = point; Score = score; }
    }
}
