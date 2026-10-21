using System;
using System.Collections.Generic;
using UnityEngine;

public enum GridPathStatus { Found, InvalidStart, InvalidGoal, NoRoute }

public sealed class GridPathResult
{
    public GridPathStatus Status { get; }
    public Vector2Int[] Cells { get; }
    public float Cost { get; }
    public int ExpandedCells { get; }

    internal GridPathResult(GridPathStatus status, Vector2Int[] cells, float cost, int expanded)
    {
        Status = status;
        Cells = cells;
        Cost = cost;
        ExpandedCells = expanded;
    }
}

// Plain C#: no scene lookups, physics queries or movement. The caller supplies the map.
public static class AStarPathfinder
{
    private const float Diagonal = 1.41421356237f;

    public static GridPathResult FindPath(int width, int depth, Vector2Int start, Vector2Int goal,
        Func<Vector2Int, bool> walkable, float cellSize = 1f,
        Func<Vector2Int, float> traversalMultiplier = null)
    {
        if (width <= 0 || depth <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (walkable == null) throw new ArgumentNullException(nameof(walkable));
        if (cellSize <= 0 || float.IsNaN(cellSize) || float.IsInfinity(cellSize))
            throw new ArgumentOutOfRangeException(nameof(cellSize));

        bool CanEnter(int x, int z) => x >= 0 && z >= 0 && x < width && z < depth &&
            walkable(new Vector2Int(x, z));
        if (!CanEnter(start.x, start.y)) return Failure(GridPathStatus.InvalidStart, 0);
        if (!CanEnter(goal.x, goal.y)) return Failure(GridPathStatus.InvalidGoal, 0);

        int count = checked(width * depth);
        var costs = new float[count];
        var parents = new int[count];
        var closed = new bool[count];
        for (int i = 0; i < count; i++) { costs[i] = float.PositiveInfinity; parents[i] = -1; }

        int startIndex = start.y * width + start.x;
        int goalIndex = goal.y * width + goal.x;
        var open = new MinHeap();
        costs[startIndex] = 0;
        open.Push(new Entry(startIndex, 0, Estimate(start.x, start.y, goal, cellSize)));
        int expanded = 0;

        while (open.Count > 0)
        {
            Entry current = open.Pop();
            if (closed[current.Index] || current.Cost > costs[current.Index]) continue;
            closed[current.Index] = true;
            expanded++;
            if (current.Index == goalIndex)
            {
                var path = new List<Vector2Int>();
                for (int i = goalIndex; i != -1; i = parents[i])
                    path.Add(new Vector2Int(i % width, i / width));
                path.Reverse();
                return new GridPathResult(GridPathStatus.Found, path.ToArray(), costs[goalIndex], expanded);
            }

            int x = current.Index % width;
            int z = current.Index / width;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                int nx = x + dx, nz = z + dz;
                if (!CanEnter(nx, nz)) continue;
                bool diagonal = dx != 0 && dz != 0;
                // A diagonal must not squeeze between two blocked cell corners.
                if (diagonal && (!CanEnter(x + dx, z) || !CanEnter(x, z + dz))) continue;
                int next = nz * width + nx;
                if (closed[next]) continue;
                float multiplier = traversalMultiplier == null ? 1f : traversalMultiplier(new Vector2Int(nx, nz));
                // Costs must remain at least the geometric distance for octile h to be admissible.
                if (multiplier < 1 || float.IsNaN(multiplier) || float.IsInfinity(multiplier))
                    throw new ArgumentException("Traversal multipliers must be finite and at least one.", nameof(traversalMultiplier));
                float cost = current.Cost + cellSize * (diagonal ? Diagonal : 1f) * multiplier;
                if (cost >= costs[next]) continue;
                costs[next] = cost;
                parents[next] = current.Index;
                open.Push(new Entry(next, cost, Estimate(nx, nz, goal, cellSize)));
            }
        }
        return Failure(GridPathStatus.NoRoute, expanded);
    }

    // Octile distance: the cheapest remaining distance on an empty eight-direction grid.
    private static float Estimate(int x, int z, Vector2Int goal, float size)
    {
        int dx = Math.Abs(x - goal.x), dz = Math.Abs(z - goal.y);
        return size * (Math.Max(dx, dz) + (Diagonal - 1f) * Math.Min(dx, dz));
    }

    private static GridPathResult Failure(GridPathStatus status, int expanded) =>
        new GridPathResult(status, Array.Empty<Vector2Int>(), float.PositiveInfinity, expanded);

    private readonly struct Entry
    {
        public readonly int Index;
        public readonly float Cost, Heuristic;
        public Entry(int index, float cost, float heuristic)
        { Index = index; Cost = cost; Heuristic = heuristic; }
    }

    // A binary heap keeps selection fast as the grid grows. Older entries are skipped when popped.
    private sealed class MinHeap
    {
        private readonly List<Entry> entries = new List<Entry>();
        public int Count => entries.Count;
        private static bool Before(Entry a, Entry b)
        {
            int compare = (a.Cost + a.Heuristic).CompareTo(b.Cost + b.Heuristic);
            return compare < 0 || (compare == 0 && a.Heuristic < b.Heuristic);
        }

        public void Push(Entry entry)
        {
            entries.Add(entry);
            int index = entries.Count - 1;
            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (!Before(entry, entries[parent])) break;
                entries[index] = entries[parent];
                index = parent;
            }
            entries[index] = entry;
        }

        public Entry Pop()
        {
            Entry first = entries[0], last = entries[entries.Count - 1];
            entries.RemoveAt(entries.Count - 1);
            if (entries.Count == 0) return first;
            int index = 0;
            while (index * 2 + 1 < entries.Count)
            {
                int child = index * 2 + 1;
                if (child + 1 < entries.Count && Before(entries[child + 1], entries[child])) child++;
                if (!Before(entries[child], last)) break;
                entries[index] = entries[child];
                index = child;
            }
            entries[index] = last;
            return first;
        }
    }
}
