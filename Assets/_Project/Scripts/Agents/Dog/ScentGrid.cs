using System;

// Plain C# scent field. No Unity types, so it can be reasoned about and tested on its own.
// Each walkable cell holds a scent strength in [0,1]. Scent is laid by the player, decays
// exponentially with a half-life, and is wiped (and held at zero) inside flooded cells.
public sealed class ScentGrid
{
    public readonly int Width;
    public readonly int Depth;

    readonly bool[] walkable;
    readonly float[] scent;
    readonly float[] floodedUntil;   // time until which a cell stays washed out; 0 = not flooded

    public ScentGrid(int width, int depth)
    {
        if (width < 1 || depth < 1) throw new ArgumentOutOfRangeException();
        Width = width;
        Depth = depth;
        walkable = new bool[width * depth];
        scent = new float[width * depth];
        floodedUntil = new float[width * depth];
    }

    public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;
    int Index(int x, int z) => z * Width + x;

    public void SetWalkable(int x, int z, bool value)
    {
        if (InBounds(x, z)) walkable[Index(x, z)] = value;
    }

    public bool IsWalkable(int x, int z) => InBounds(x, z) && walkable[Index(x, z)];

    // A flooded cell is walkable but cannot hold scent until `until`.
    public void SetFlooded(int x, int z, float until)
    {
        if (!InBounds(x, z)) return;
        int i = Index(x, z);
        floodedUntil[i] = until;
        scent[i] = 0f;
    }

    public bool IsFlooded(int x, int z, float now) =>
        InBounds(x, z) && floodedUntil[Index(x, z)] > now;

    public float Get(int x, int z) => InBounds(x, z) && walkable[Index(x, z)] ? scent[Index(x, z)] : 0f;

    // Player lays scent: full strength in the cell, a weaker spill into the 4 neighbours so the trail is
    // continuous even when the player cuts across a cell corner.
    public void Deposit(int x, int z, float now, float strength = 1f, float spill = 0.5f)
    {
        Add(x, z, strength, now);
        Add(x + 1, z, strength * spill, now);
        Add(x - 1, z, strength * spill, now);
        Add(x, z + 1, strength * spill, now);
        Add(x, z - 1, strength * spill, now);
    }

    void Add(int x, int z, float amount, float now)
    {
        if (!IsWalkable(x, z) || IsFlooded(x, z, now)) return;
        int i = Index(x, z);
        scent[i] = Math.Min(1f, Math.Max(scent[i], amount));   // max, not sum: standing still must not build a hill
    }

    // Exponential decay: strength halves every `halfLife` seconds. Flooded cells are held at zero.
    public void Decay(float dt, float halfLife, float now)
    {
        float keep = (float)Math.Pow(0.5, dt / halfLife);
        for (int i = 0; i < scent.Length; i++)
        {
            if (floodedUntil[i] > now) { scent[i] = 0f; continue; }
            scent[i] *= keep;
            if (scent[i] < 0.01f) scent[i] = 0f;   // below the dog's nose threshold
        }
    }

    public void Clear() => Array.Clear(scent, 0, scent.Length);

    // Highest-scent neighbour within `radius` cells (Chebyshev ring search). Returns false if every cell
    // in range is no stronger than `above`. Ties are broken by the nearer cell.
    public bool BestInRadius(int x, int z, int radius, float above, out int bx, out int bz, Func<int, int, bool> exclude = null)
    {
        bx = x; bz = z;
        float best = above;
        float bestDist = float.MaxValue;
        bool found = false;
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            if (dx == 0 && dz == 0) continue;
            if (exclude != null && exclude(x + dx, z + dz)) continue;   // e.g. a cell the NavMesh says cannot be reached
            float s = Get(x + dx, z + dz);
            float d = dx * dx + dz * dz;
            if (s > best || (found && s == best && s > above && d < bestDist))
            {
                best = s; bestDist = d; bx = x + dx; bz = z + dz; found = true;
            }
        }
        return found;
    }
}
