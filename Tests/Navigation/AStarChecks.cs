using System;
using System.Collections.Generic;
using UnityEngine;

// Standalone checks against the actual Unity Vector2Int assembly; no scene or fake engine types.
public static class AStarChecks
{
    private static int checks;
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Main()
    {
        var open = new bool[5, 3];
        var result = Run(open, new Vector2Int(0, 0), new Vector2Int(4, 2));
        Require(Math.Abs(result.Cost - (2 + 2 * Math.Sqrt(2))) < 0.0001, "Open grid must use diagonals optimally.");
        result = Run(open, new Vector2Int(2, 1), new Vector2Int(2, 1));
        Require(result.Cells.Length == 1 && result.Cost == 0, "Start equals goal.");
        result = Run(open, new Vector2Int(0, 0), new Vector2Int(4, 2), 2.5f);
        Require(Math.Abs(result.Cost - (2 + 2 * Math.Sqrt(2)) * 2.5) < 0.0001, "Cell size must scale route cost.");

        var corner = new bool[2, 2];
        corner[1, 0] = true;
        result = Run(corner, new Vector2Int(0, 0), new Vector2Int(1, 1));
        Require(result.Cost == 2, "Cannot graze the corner of one blocked square.");
        corner[0, 1] = true;
        Require(Run(corner, new Vector2Int(0, 0), new Vector2Int(1, 1)).Status == GridPathStatus.NoRoute,
            "Cannot cut diagonally through two obstacle corners.");

        var wall = new bool[7, 7];
        for (int z = 0; z < 7; z++) wall[3, z] = true;
        Require(Run(wall, new Vector2Int(1, 3), new Vector2Int(5, 3)).Status == GridPathStatus.NoRoute, "Solid wall.");
        wall[3, 6] = false;
        Require(Run(wall, new Vector2Int(1, 3), new Vector2Int(5, 3)).Status == GridPathStatus.Found, "Detour through wall gap.");

        Require(AStarPathfinder.FindPath(7, 7, new Vector2Int(3, 2), new Vector2Int(5, 3), c => !wall[c.x, c.y]).Status ==
            GridPathStatus.InvalidStart, "Blocked start must fail clearly.");
        Require(AStarPathfinder.FindPath(7, 7, new Vector2Int(1, 3), new Vector2Int(3, 2), c => !wall[c.x, c.y]).Status ==
            GridPathStatus.InvalidGoal, "Blocked destination must fail clearly.");
        Require(AStarPathfinder.FindPath(7, 7, new Vector2Int(-1, 0), new Vector2Int(1, 0), c => !wall[c.x, c.y]).Status ==
            GridPathStatus.InvalidStart, "Out-of-map start must not query array.");
        Require(AStarPathfinder.FindPath(7, 7, new Vector2Int(1, 0), new Vector2Int(7, 0), c => !wall[c.x, c.y]).Status ==
            GridPathStatus.InvalidGoal, "Out-of-map goal must not query array.");

        var empty = new bool[7, 5];
        var risk = new float[7, 5];
        for (int x = 0; x < 7; x++)
        for (int z = 0; z < 5; z++) risk[x, z] = z == 2 && x > 0 && x < 6 ? 9 : 1;
        result = Run(empty, new Vector2Int(0, 2), new Vector2Int(6, 2), 1, risk);
        Require(result.Cost > 6 && result.Cost < 10, "Must choose a longer safe detour over a short exposed strip.");
        for (int i = 1; i < result.Cells.Length - 1; i++)
            Require(risk[result.Cells[i].x, result.Cells[i].y] == 1, "Avoidable exposure remained in chosen route.");
        foreach (float invalid in new[] { 0.5f, -1f, float.NaN, float.PositiveInfinity })
        {
            bool rejected = false;
            try { AStarPathfinder.FindPath(2, 1, new Vector2Int(0, 0), new Vector2Int(1, 0), c => true, 1, c => invalid); }
            catch (ArgumentException) { rejected = true; }
            Require(rejected, "Invalid traversal multiplier must be rejected.");
        }

        var random = new System.Random(1729);
        for (int trial = 0; trial < 120; trial++)
        {
            var blocked = new bool[8, 7];
            for (int x = 0; x < 8; x++)
            for (int z = 0; z < 7; z++) blocked[x, z] = random.NextDouble() < 0.28;
            blocked[0, 0] = blocked[7, 6] = false;
            Run(blocked, new Vector2Int(0, 0), new Vector2Int(7, 6), trial % 2 == 0 ? 1 : 0.5f);
            var weights = new float[8, 7];
            for (int x = 0; x < 8; x++)
            for (int z = 0; z < 7; z++) weights[x, z] = random.NextDouble() < 0.35 ? 9 : 1;
            Run(blocked, new Vector2Int(0, 0), new Vector2Int(7, 6), 1, weights);
        }
        Console.WriteLine($"PASS: {checks} route cases match Dijkstra, plus blocked/outside endpoint checks.");
    }

    private static GridPathResult Run(bool[,] blocked, Vector2Int start, Vector2Int goal, float size = 1, float[,] weights = null)
    {
        int width = blocked.GetLength(0), depth = blocked.GetLength(1);
        var result = AStarPathfinder.FindPath(width, depth, start, goal, c => !blocked[c.x, c.y], size,
            weights == null ? (Func<Vector2Int, float>)null : c => weights[c.x, c.y]);
        double expected = Dijkstra(blocked, start, goal, weights) * size;
        if (double.IsPositiveInfinity(expected))
            Require(result.Status == GridPathStatus.NoRoute && result.Cells.Length == 0 && float.IsPositiveInfinity(result.Cost),
                "Unreachable goal must return no partial or stale path.");
        else
        {
            Require(result.Status == GridPathStatus.Found, "Reachable goal was not found.");
            Require(Math.Abs(result.Cost - expected) < 0.0001, "A-Star route must have optimal cost.");
            Require(result.Cells[0] == start && result.Cells[result.Cells.Length - 1] == goal, "Route endpoints.");
            double cost = 0;
            for (int i = 0; i < result.Cells.Length; i++)
            {
                Vector2Int cell = result.Cells[i];
                Require(cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < depth && !blocked[cell.x, cell.y], "Route crossed blocked cell.");
                if (i == 0) continue;
                Vector2Int previous = result.Cells[i - 1];
                int dx = Math.Abs(cell.x - previous.x), dz = Math.Abs(cell.y - previous.y);
                Require(dx <= 1 && dz <= 1 && dx + dz > 0, "Route contains jump or repeated step.");
                if (dx == 1 && dz == 1)
                    Require(!blocked[previous.x, cell.y] && !blocked[cell.x, previous.y], "Route cuts obstacle corner.");
                cost += (dx + dz == 2 ? Math.Sqrt(2) : 1) * size * (weights == null ? 1 : weights[cell.x, cell.y]);
            }
            Require(Math.Abs(cost - result.Cost) < 0.0001, "Reported cost must equal actual route cost.");
        }
        checks++;
        return result;
    }

    // Independent reference: exhaustive minimum-distance selection, with no heuristic or heap.
    private static double Dijkstra(bool[,] blocked, Vector2Int start, Vector2Int goal, float[,] weights)
    {
        int width = blocked.GetLength(0), depth = blocked.GetLength(1);
        var distance = new double[width, depth];
        var remaining = new HashSet<Vector2Int>();
        for (int x = 0; x < width; x++)
        for (int z = 0; z < depth; z++)
        {
            distance[x, z] = double.PositiveInfinity;
            if (!blocked[x, z]) remaining.Add(new Vector2Int(x, z));
        }
        distance[start.x, start.y] = 0;
        while (remaining.Count > 0)
        {
            double best = double.PositiveInfinity;
            var current = new Vector2Int(-1, -1);
            foreach (Vector2Int cell in remaining)
                if (distance[cell.x, cell.y] < best) { best = distance[cell.x, cell.y]; current = cell; }
            if (double.IsPositiveInfinity(best)) return best;
            if (current == goal) return best;
            remaining.Remove(current);
            foreach (Vector2Int next in remaining)
            {
                int dx = Math.Abs(next.x - current.x), dz = Math.Abs(next.y - current.y);
                if (dx > 1 || dz > 1) continue;
                if (dx == 1 && dz == 1 && (blocked[current.x, next.y] || blocked[next.x, current.y])) continue;
                distance[next.x, next.y] = Math.Min(distance[next.x, next.y], best + (dx + dz == 2 ? Math.Sqrt(2) : 1) *
                    (weights == null ? 1 : weights[next.x, next.y]));
            }
        }
        return double.PositiveInfinity;
    }
}
