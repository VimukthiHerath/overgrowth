using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GridPathPreview))]
public sealed class GridPathPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var preview = (GridPathPreview)target;
        GridPathResult result = preview.Result;
        string status = result == null ? "Assign Grid, Start and Goal." :
            result.Status == GridPathStatus.Found ?
            $"Route found: {result.Cells.Length} cells, cost {result.Cost:F2}, {result.ExpandedCells} cells explored." :
            $"{result.Status}: no route drawn. Check the endpoint cells and obstacles.";
        EditorGUILayout.HelpBox(status, result != null && result.Status != GridPathStatus.Found ? MessageType.Warning : MessageType.Info);
        EditorGUILayout.HelpBox("Cyan = start; orange = goal; yellow = chosen route; grey = shortest route ignoring threat. Threatened floor cells are orange. This preview does not move the drone.", MessageType.Info);
        if (GUILayout.Button("Rebuild Grid and Find Path"))
        {
            var map = serializedObject.FindProperty("grid").objectReferenceValue as NavGrid;
            if (map != null) map.Rebuild();
            var threat = serializedObject.FindProperty("threatMap").objectReferenceValue as ThreatMap;
            if (threat != null) threat.RefreshMap();
            preview.FindPath();
            SceneView.RepaintAll();
        }
    }
}
