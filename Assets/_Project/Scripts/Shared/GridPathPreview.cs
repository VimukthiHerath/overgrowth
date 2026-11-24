using System;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class GridPathPreview : MonoBehaviour
{
    [SerializeField] private NavGrid grid;
    [SerializeField] private Transform start;
    [SerializeField] private Transform goal;
    [SerializeField] private ThreatMap threatMap;
    [SerializeField] private bool avoidThreat = true;
    [SerializeField] private bool showPreview = true;
    [SerializeField, Min(0)] private float threatWeight = 8;
    [NonSerialized] private GridPathResult result;
    [NonSerialized] private GridPathResult directResult;
    [NonSerialized] private Vector3 startPosition, goalPosition;
    [NonSerialized] private int gridVersion = -1;
    [NonSerialized] private int threatVersion = -1;
    public GridPathResult Result => result;
    public GridPathResult DirectResult => directResult;
    public void SetDisplay(bool show) => showPreview = show;

    public void Configure(NavGrid map, Transform from, Transform to)
    {
        grid = map;
        start = from;
        goal = to;
        FindPath();
    }

    public void SetThreatMap(ThreatMap map)
    {
        threatMap = map;
        FindPath();
    }

    private void OnEnable() => result = null;
    private void OnValidate() { threatWeight = Mathf.Max(0, threatWeight); result = null; }

    private void Update()
    {
        if (grid == null || start == null || goal == null) return;
        if (result == null || !grid.IsBuilt || gridVersion != grid.BuildVersion ||
            startPosition != start.position || goalPosition != goal.position ||
            (threatMap != null && (!threatMap.IsReady || threatVersion != threatMap.Version))) FindPath();
    }

    [ContextMenu("Find Path")]
    public void FindPath()
    {
        result = null;
        directResult = null;
        if (grid == null || start == null || goal == null) return;
        if (!grid.IsBuilt) grid.Rebuild();
        startPosition = start.position;
        goalPosition = goal.position;
        gridVersion = grid.BuildVersion;
        if (threatMap != null && !threatMap.IsReady) threatMap.RefreshMap();
        threatVersion = threatMap == null ? -1 : threatMap.Version;
        directResult = AStarPathfinder.FindPath(grid.Width, grid.Depth, grid.ToCell(startPosition),
            grid.ToCell(goalPosition), grid.Walkable, grid.CellSize);
        result = avoidThreat && threatMap != null && threatMap.IsReady ?
            AStarPathfinder.FindPath(grid.Width, grid.Depth, grid.ToCell(startPosition), grid.ToCell(goalPosition),
                grid.Walkable, grid.CellSize, c => 1 + threatWeight * threatMap.Threat(c)) : directResult;
    }

    private void OnDrawGizmos()
    {
        if (!showPreview) return;
        if (start != null) { Gizmos.color = Color.cyan; Gizmos.DrawSphere(start.position + Vector3.up * 0.2f, 0.2f); }
        if (goal != null) { Gizmos.color = new Color(1, 0.6f, 0); Gizmos.DrawSphere(goal.position + Vector3.up * 0.2f, 0.2f); }
        if (grid == null || !grid.IsBuilt || gridVersion != grid.BuildVersion || result == null ||
            result.Status != GridPathStatus.Found) return;
        Gizmos.color = Color.yellow;
        if (directResult != null && directResult.Status == GridPathStatus.Found)
        {
            Gizmos.color = Color.gray;
            for (int i = 1; i < directResult.Cells.Length; i++)
                Gizmos.DrawLine(grid.ToWorld(directResult.Cells[i - 1]) + Vector3.up * 0.12f,
                    grid.ToWorld(directResult.Cells[i]) + Vector3.up * 0.12f);
        }
        Gizmos.color = Color.yellow;
        for (int i = 0; i < result.Cells.Length; i++)
        {
            Vector3 point = grid.ToWorld(result.Cells[i]) + Vector3.up * 0.15f;
            Gizmos.DrawSphere(point, 0.08f);
            if (i > 0) Gizmos.DrawLine(grid.ToWorld(result.Cells[i - 1]) + Vector3.up * 0.15f, point);
        }
    }
}
