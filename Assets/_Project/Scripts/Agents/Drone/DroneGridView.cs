using System;
using UnityEngine;

// Adapts Member C's services to the handbook contract. The brain never accesses components itself.
public sealed class DroneGridView : IGridView
{
    private readonly NavGrid grid;
    private readonly ThreatMap threat;
    public DroneGridView(NavGrid grid, ThreatMap threat)
    { this.grid = grid ?? throw new ArgumentNullException(nameof(grid)); this.threat = threat; }
    public bool InBounds(Vector2Int c) => grid.InBounds(c);
    public bool Walkable(Vector2Int c) => grid.Walkable(c);
    public float Visible(Vector2Int c) => threat == null ? 0 : threat.Visible(c);
    public float Threat(Vector2Int c) => threat == null ? 0 : threat.Threat(c);
    public Vector2Int ToCell(Vector3 world) => grid.ToCell(world);
    public Vector3 ToWorld(Vector2Int cell) => grid.ToWorld(cell);
}
