using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Builds the AmmoCrate prefab from senul's MilitaryCrate model and places crates near gameplay markers.
public static class AmmoCrateBuilder
{
    const string PrefabPath = "Assets/_Project/Prefabs/AmmoCrate.prefab";
    static readonly (string slot, string mat, Color col, float metal, float smooth)[] Mats =
    {
        ("PROP_Olive", "M_Prop_Olive", new Color(0.28f, 0.33f, 0.18f), 0.2f, 0.35f),
        ("PROP_Dark_Metal", "M_Prop_DarkMetal", new Color(0.12f, 0.12f, 0.13f), 0.8f, 0.45f),
        ("PROP_Rubber", "M_Prop_Rubber", new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f),
    };

    static Material GetMat(string name, Color c, float metal, float smooth)
    {
        string path = "Assets/_Project/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject BuildPrefab()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/MilitaryCrate.fbx");
        var root = new GameObject("AmmoCrate");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            var slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
                foreach (var m in Mats)
                    if (slots[i] != null && slots[i].name.StartsWith(m.slot))
                        slots[i] = GetMat(m.mat, m.col, m.metal, m.smooth);
            r.sharedMaterials = slots;
        }
        // solid body (model is 1.268 x 0.645 x 0.753, ground-level pivot)
        var body = root.AddComponent<BoxCollider>();
        body.center = new Vector3(0, 0.3225f, 0); body.size = new Vector3(1.27f, 0.645f, 0.75f);
        var ac = root.AddComponent<AmmoCrate>();
        Transform lid = null;
        foreach (var t in visual.GetComponentsInChildren<Transform>(true)) if (t.name == "Lid_Hinge") lid = t;
        var so = new SerializedObject(ac);
        so.FindProperty("lidHinge").objectReferenceValue = lid;
        so.ApplyModifiedPropertiesWithoutUndo();
        Directory.CreateDirectory("Assets/_Project/Prefabs");
        var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return saved;
    }

    static Vector3? Marker(string path)
    {
        var g = GameObject.Find(path);
        return g != null ? g.transform.position : (Vector3?)null;
    }

    static bool Wall(Vector3 from, Vector3 dir, out Vector3 point)
    {
        point = default;
        float best = 40f; bool found = false;
        foreach (var h in Physics.RaycastAll(from, dir, 40f, ~0, QueryTriggerInteraction.Ignore))
            if (Mathf.Abs(h.normal.y) < 0.3f && h.distance < best) { best = h.distance; point = h.point; found = true; }
        return found;
    }

    [MenuItem("Tools/Build Ammo Crates")]
    public static void Run()
    {
        var prefab = BuildPrefab();
        var scene = SceneManager.GetActiveScene();
        var old = GameObject.Find("AmmoCrates");
        if (old != null) Object.DestroyImmediate(old);
        var parent = new GameObject("AmmoCrates");
        Physics.SyncTransforms();
        var spawn = Marker("Markers/Spawns/PlayerSpawn").Value;
        (string name, string marker)[] anchors =
        {
            ("Ammo_Start", "Markers/Spawns/PlayerSpawn"),
            ("Ammo_Atrium", "Markers/PatrolPoints/PatrolPoint_04"),
            ("Ammo_West", "Markers/PatrolPoints/PatrolPoint_02"),
            ("Ammo_Labs", "Markers/HideSpots/HideSpot_03"),
            ("Ammo_Lower", "Markers/Spawns/DogSpawn"),
            ("Ammo_Reactor", "Markers/Spawns/ReactorGoal"),
        };
        const float halfLong = 0.634f, halfShort = 0.376f, gap = 0.1f;
        var sb = new StringBuilder();
        foreach (var a in anchors)
        {
            var mk = Marker(a.marker);
            if (mk == null) { sb.AppendLine(a.name + ": marker not found"); continue; }
            Vector3 o = mk.Value + Vector3.up * 0.6f;
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            var pts = new Vector3[4]; var hitOk = new bool[4];
            for (int i = 0; i < 4; i++) hitOk[i] = Wall(o, dirs[i], out pts[i]);
            // candidate corners: one x-wall + one z-wall, sorted by distance from the marker
            var cands = new System.Collections.Generic.List<(int xi, int zi, float d)>();
            for (int xi = 0; xi < 2; xi++)
                for (int zi = 2; zi < 4; zi++)
                    if (hitOk[xi] && hitOk[zi])
                        cands.Add((xi, zi, Vector3.Distance(new Vector3(pts[xi].x, 0, pts[zi].z), new Vector3(o.x, 0, o.z))));
            cands.Sort((p, q) => p.d.CompareTo(q.d));
            bool ok = false;
            foreach (var c in cands)
            {
                if (ok) break;
                // two layouts: back against the z-wall (long side along X) or back against the x-wall (long side along Z)
                for (int layout = 0; layout < 2 && !ok; layout++)
                {
                    Vector3 xDir = dirs[c.xi], zDir = dirs[c.zi];
                    float xm = layout == 0 ? halfLong + gap : halfShort + gap;
                    float zm = layout == 0 ? halfShort + gap : halfLong + gap;
                    Vector3 pos = new Vector3(pts[c.xi].x - xDir.x * xm, mk.Value.y, pts[c.zi].z - zDir.z * zm);
                    if (!NavMesh.SamplePosition(pos, out var hit, 0.7f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.x - pos.x) > 0.3f || Mathf.Abs(hit.position.z - pos.z) > 0.3f) continue;
                    pos.y = hit.position.y;
                    // sit exactly on the floor under that spot
                    foreach (var fh in Physics.RaycastAll(pos + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                        if (fh.normal.y > 0.9f) { pos.y = Mathf.Min(pos.y, fh.point.y); break; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    go.name = a.name; go.transform.SetParent(parent.transform, false);
                    go.transform.SetPositionAndRotation(pos, Quaternion.identity);
                    // find the hinge side (rear) and turn it toward the wall the back sits against
                    Transform hinge = null;
                    foreach (var tr in go.GetComponentsInChildren<Transform>()) if (tr.name == "Lid_Hinge") hinge = tr;
                    Vector3 rear = hinge.position - pos; rear.y = 0;
                    Vector3 rearAxis = Mathf.Abs(rear.x) > Mathf.Abs(rear.z) ? new Vector3(Mathf.Sign(rear.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(rear.z));
                    Vector3 backWall = layout == 0 ? zDir : xDir;
                    float yaw = Vector3.SignedAngle(rearAxis, backWall, Vector3.up);
                    // long side must run along the back wall; if the model's long side is on the other axis, swap
                    go.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    Physics.SyncTransforms();
                    var bc = go.GetComponent<BoxCollider>();
                    var box = bc.bounds;
                    bool blocked = false;
                    foreach (var h in Physics.OverlapBox(box.center, box.extents - Vector3.one * 0.02f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (h.transform.root != go.transform.root && !h.transform.IsChildOf(go.transform)) blocked = true;
                    var path = new NavMeshPath();
                    bool reachable = NavMesh.CalculatePath(spawn, hit.position + (-backWall * 0f), NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                    if (blocked || !reachable) { Object.DestroyImmediate(go); continue; }
                    sb.AppendLine(a.name + ": " + pos.ToString("F2") + " yaw " + yaw.ToString("F0") + " layout " + layout + " (room of " + a.marker + ")");
                    ok = true;
                }
            }
            if (!ok) sb.AppendLine(a.name + ": NO valid corner found near " + a.marker);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("AmmoCrateBuilder: " + sb);
    }
}
