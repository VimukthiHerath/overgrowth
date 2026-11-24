using System.IO;
using Overgrowth.Medic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class MedicSetup
{
    const string Root = "Assets/_Project/Medic";
    const string PrefabPath = Root + "/Prefabs/Medic.prefab";
    const string ScenePath = Root + "/Scenes/MedicDemo.unity";

    [MenuItem("Tools/Medic/Create demo assets")]
    public static void CreateDemoAssets()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Root + "/Prefabs");
        Directory.CreateDirectory(Root + "/Scenes");
        Directory.CreateDirectory(Root + "/Materials");
        AssetDatabase.Refresh();
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Medic.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = new Color(0.1f, 0.8f, 0.4f);
            AssetDatabase.CreateAsset(material, Root + "/Materials/Medic.mat");
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            var actor = MedicDemo.CreateActor("Medic", Vector3.zero, material);
            var agent = actor.AddComponent<NavMeshAgent>();
            agent.speed = 4f; agent.angularSpeed = 360f; agent.acceleration = 12f;
            agent.radius = 0.4f; agent.height = 2f;
            actor.AddComponent<MedicHealth>();
            actor.AddComponent<MedicAgent>();
            prefab = PrefabUtility.SaveAsPrefabAsset(actor, PrefabPath);
            Object.DestroyImmediate(actor);
        }
        if (File.Exists(ScenePath)) { Debug.Log("Medic assets already exist; preserving existing demo scene."); return; }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var demo = new GameObject("Medic Demo").AddComponent<MedicDemo>();
        demo.medicPrefab = prefab.GetComponent<MedicAgent>();
        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0, 28, -22);
        camera.transform.LookAt(Vector3.zero);
        camera.orthographic = true; camera.orthographicSize = 18f;
        camera.gameObject.AddComponent<AudioListener>();
        var light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.5f);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("Created medic prefab and playable MedicDemo scene.");
    }

    [MenuItem("Tools/Medic/Add companion for selected player")]
    public static void AddCompanion()
    {
        var player = Selection.activeGameObject;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (player == null || !player.scene.IsValid() || prefab == null)
        { Debug.LogWarning("Select the scene's player root. Create demo assets first if the medic prefab is missing."); return; }
        if (player.GetComponent<IMedicVitality>() == null)
        { Debug.LogWarning("Select a player with the existing combat Health component."); return; }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.scene);
        Undo.RegisterCreatedObjectUndo(instance, "Add medic companion");
        var agent = instance.GetComponent<NavMeshAgent>();
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        Vector3 position = player.transform.position + player.transform.right * 3f;
        if (NavMesh.SamplePosition(position, out var hit, 5f, filter)) position = hit.position;
        else Debug.LogWarning("No nearby NavMesh found. Bake navigation and place the medic on walkable ground.");
        instance.transform.position = position;
        var medic = instance.GetComponent<MedicAgent>();
        medic.followTarget = player.transform;
        medic.playerSupport = true;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = instance;
    }
}
