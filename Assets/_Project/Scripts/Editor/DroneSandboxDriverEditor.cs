using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DroneSandboxDriver))]
public sealed class DroneSandboxDriverEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var driver = (DroneSandboxDriver)target;
        EditorGUILayout.HelpBox(driver.LastAction.Reason ?? "Use Preview Decision or press Play.", MessageType.Info);
        EditorGUILayout.LabelField($"Player visible: {driver.CanSeePlayer}; runtime alerts: {driver.AlertCount}");
        EditorGUILayout.HelpBox("This test harness shows decisions and emits alert events/beeps. Member D's motor and the shared SoundBus are not connected yet. Watch distance is 6 m for this small sandbox; the brain default is 12 m.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
            if (GUILayout.Button("Preview Decision")) { driver.PreviewDecision(); SceneView.RepaintAll(); }
        if (Application.isPlaying) Repaint();
    }
}
