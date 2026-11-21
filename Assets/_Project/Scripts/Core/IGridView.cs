using UnityEngine;

// Exact grid-view surface described in the team handbook.
public interface IGridView
{
    bool InBounds(Vector2Int c);
    bool Walkable(Vector2Int c);
    float Visible(Vector2Int c);
    float Threat(Vector2Int c);
    Vector2Int ToCell(Vector3 world);
    Vector3 ToWorld(Vector2Int cell);
}
