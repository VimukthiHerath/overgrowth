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
        var trig = new GameObject("PickupZone");
        trig.transform.SetParent(root.transform, false);
        var tc = trig.AddComponent<BoxCollider>();
        tc.isTrigger = true; tc.center = new Vector3(0, 0.8f, 0); tc.size = new Vector3(2.6f, 1.6f, 2.2f);
        var rb = trig.AddComponent<Rigidbody>(); rb.isKinematic = true;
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

    [MenuItem("Tools/Build Ammo Crates")]
    public static void Run()
    {
        var prefab = BuildPrefab();
        var scene = SceneManager.GetActiveScene();
        var old = GameObject.Find("AmmoCrates");
        if (old != null) Object.DestroyImmediate(old);
        var parent = new GameObject("AmmoCrates");
        (string name, string marker)[] anchors =
        {
            ("Ammo_Start", "Markers/Spawns/PlayerSpawn"),
            ("Ammo_Atrium", "Markers/PatrolPoints/PatrolPoint_04"),
            ("Ammo_East", "Markers/PatrolPoints/PatrolPoint_05"),
            ("Ammo_Labs", "Markers/HideSpots/HideSpot_03"),
            ("Ammo_Lower", "Markers/Spawns/DogSpawn"),
            ("Ammo_Reactor", "Markers/Spawns/ReactorGoal"),
        };
        var sb = new StringBuilder();
        foreach (var a in anchors)
        {
            var mk = Marker(a.marker);
            if (mk == null) { sb.AppendLine(a.name + ": marker not found (" + a.marker + ")"); continue; }
            bool ok = false;
            foreach (float radius in new[] { 2.5f, 3f, 3.5f, 4f })
            {
                for (int k = 0; k < 8 && !ok; k++)
                {
                    float ang = k * 45f * Mathf.Deg2Rad;
                    Vector3 c = mk.Value + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * radius;
                    if (!NavMesh.SamplePosition(c, out var hit, 0.6f, NavMesh.AllAreas)) continue;
                    Vector3 pos = hit.position;
                    if (Mathf.Abs(pos.x - c.x) > 0.3f || Mathf.Abs(pos.z - c.z) > 0.3f) continue;
                    foreach (float yaw in new[] { 0f, 90f })
                    {
                        Physics.SyncTransforms();
                        var center = pos + Vector3.up * 0.4f;
                        var half = yaw == 90f ? new Vector3(0.55f, 0.3f, 0.8f) : new Vector3(0.8f, 0.3f, 0.55f);
                        if (Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Length > 0) continue;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                        go.name = a.name; go.transform.SetParent(parent.transform, false);
                        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                        sb.AppendLine(a.name + ": " + pos.ToString("F2") + " yaw " + yaw + " (anchor " + a.marker + ", r=" + radius + ")");
                        ok = true; break;
                    }
                }
                if (ok) break;
            }
            if (!ok) sb.AppendLine(a.name + ": NO valid spot found near " + a.marker);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("AmmoCrateBuilder:\n" + sb);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "ammo_report.txt"), sb.ToString());
    }
}
