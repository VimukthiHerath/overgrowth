using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ThreatMap))]
public sealed class ThreatMapEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var map = (ThreatMap)target;
        EditorGUILayout.HelpBox("Orange = visible and inside the player's view cone. Blue = visible but outside the cone. No fill = hidden, out of range or blocked. Samples are taken at drone height.", MessageType.Info);
        EditorGUILayout.LabelField($"{map.VisibleCount} visible cells; {map.ThreatCount} threatened cells");
        if (GUILayout.Button("Refresh Threat Map")) { map.RefreshMap(); SceneView.RepaintAll(); }
    }
}
