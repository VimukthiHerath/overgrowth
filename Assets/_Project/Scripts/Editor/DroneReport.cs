using System.Text;
using UnityEditor;
using UnityEngine;

// Play-mode report on where each drone is, whether it can be seen, and how far below the ceiling it flies.
public static class DroneReport
{
    [MenuItem("Tools/Drones - Report (Play Mode)")]
    public static void Report()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }
        var flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();
        var encounter = Object.FindAnyObjectByType<DroneEncounter>();
        if (encounter != null && !encounter.Activated) encounter.Activate();

        var sb = new StringBuilder("DroneReport\n");
        var cam = Camera.main;
        foreach (var d in Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include))
        {
            Vector3 p = d.transform.position;
            var renderers = d.GetComponentsInChildren<Renderer>(true);
            int enabledCount = 0; Bounds b = new Bounds(p, Vector3.zero);
            foreach (var r in renderers) { if (r.enabled && r.gameObject.activeInHierarchy) enabledCount++; b.Encapsulate(r.bounds); }
            bool ceiling = Physics.Raycast(p, Vector3.up, out RaycastHit up, 20f, ~0, QueryTriggerInteraction.Ignore);
            bool floor = Physics.Raycast(p, Vector3.down, out RaycastHit down, 20f, ~0, QueryTriggerInteraction.Ignore);
            string visual = d.transform.childCount > 0 ? d.transform.GetChild(0).name + " scale " + d.transform.GetChild(0).lossyScale : "none";
            foreach (var r in renderers) sb.AppendLine($"   renderer {r.GetType().Name} '{r.name}' enabled {r.enabled} activeSelf {r.gameObject.activeSelf} activeInHierarchy {r.gameObject.activeInHierarchy} layer {r.gameObject.layer} materials {r.sharedMaterials.Length} forceOff {r.forceRenderingOff}");
            var filters = d.GetComponentsInChildren<MeshFilter>(true);
            sb.AppendLine($"   mesh filters {filters.Length}; children: " + string.Join(", ", System.Array.ConvertAll(d.GetComponentsInChildren<Transform>(true), t => t.name)));
            sb.AppendLine($"{d.name}: active {d.gameObject.activeInHierarchy} pos {p:F1}, renderers {renderers.Length} (on {enabledCount}), model size {b.size:F2}, " +
                          $"ceiling {(ceiling ? up.distance.ToString("F1") + " m above (" + up.collider.name + ")" : "none")}, floor {(floor ? down.distance.ToString("F1") + " m below (" + down.collider.name + ")" : "none")}, visual {visual}");
        }
        Debug.Log(sb.ToString());
    }
}
