using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(NavGrid))]
public sealed class NavGridEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var grid = (NavGrid)target;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Green = clear floor. Red = blocked or missing floor. This is a ground map; drone hover is added by the movement system.", MessageType.Info);
        if (grid.IsBuilt)
            EditorGUILayout.LabelField($"{grid.Width} × {grid.Depth} cells: {grid.WalkableCount} clear, {grid.BlockedCount} blocked");
        if (GUILayout.Button("Rebuild Grid"))
        {
            grid.Rebuild();
            SceneView.RepaintAll();
        }
        if (GUILayout.Button("View Grid From Above"))
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
                view.LookAt(grid.transform.position, Quaternion.Euler(90, 0, 0),
                    Mathf.Max(grid.Width, grid.Depth) * grid.CellSize * 0.75f, true);
        }
    }
}
