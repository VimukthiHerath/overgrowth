using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Creates the initial test area once. Later uses open the saved scene without rebuilding it.
public static class MemberCSandboxSetup
{
    private const string ScenePath = "Assets/_Project/Scenes/Sandbox_MemberC.unity";
    private const string AssetFolder = "Assets/_Project/Scenes/Sandbox_MemberC_Assets";
    private const string DronePath = "Assets/_Project/Models/SecurityDrone.fbx";

    [MenuItem("Tools/OVERGROWTH/Show A-Star Path")]
    public static void ShowPath()
    {
        if (!OpenSandbox()) return;
        var preview = Object.FindAnyObjectByType<GridPathPreview>();
        if (preview == null) return;
        preview.SetDisplay(true);
        EditorUtility.SetDirty(preview);
        EditorSceneManager.SaveScene(preview.gameObject.scene);
    }

    [MenuItem("Tools/OVERGROWTH/Show Threat Map")]
    public static void ShowThreat() => ShowPath();

    [MenuItem("Tools/OVERGROWTH/Show Drone Decisions")]
    public static void ShowDroneDecisions()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Stop Play before configuring drone decisions."); return; }
        if (!OpenSandbox()) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ScenePath) return;
        GameObject drone = GameObject.Find("SecurityDrone");
        if (drone == null) { Debug.LogError("Sandbox drone is missing."); return; }
        DroneSandboxDriver driver = drone.GetComponent<DroneSandboxDriver>();
        if (driver == null) driver = drone.AddComponent<DroneSandboxDriver>();
        AudioSource audio = drone.GetComponent<AudioSource>();
        audio.playOnAwake = false;
        driver.Configure(Object.FindAnyObjectByType<NavGrid>(), Object.FindAnyObjectByType<ThreatMap>(),
            GameObject.Find("PatrolPoints_FutureTests")?.transform);
        var preview = Object.FindAnyObjectByType<GridPathPreview>();
        if (preview != null) { preview.SetDisplay(false); EditorUtility.SetDirty(preview); }
        EditorUtility.SetDirty(driver);
        EditorSceneManager.SaveScene(drone.scene);
        Selection.activeGameObject = drone;
        Debug.Log("Drone decisions configured and saved. " + driver.LastAction.Reason);
    }

    [MenuItem("Tools/OVERGROWTH/Open Member C Sandbox")]
    public static void Open() => OpenSandbox();

    private static bool OpenSandbox()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play mode before opening the Member C sandbox.");
            return false;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        if (File.Exists(ScenePath))
        {
            var existingScene = EditorSceneManager.OpenScene(ScenePath);
            EnsureGrid();
            return EditorSceneManager.SaveScene(existingScene);
        }

        GameObject droneAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DronePath);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (droneAsset == null || shader == null)
        {
            Debug.LogError("Sandbox requires the SecurityDrone model and the URP Lit shader.");
            return false;
        }

        if (!AssetDatabase.IsValidFolder(AssetFolder))
            AssetDatabase.CreateFolder("Assets/_Project/Scenes", "Sandbox_MemberC_Assets");

        Material floorMaterial = MaterialAsset("Floor", new Color(0.39f, 0.43f, 0.40f), shader);
        Material obstacleMaterial = MaterialAsset("Obstacles", new Color(0.29f, 0.32f, 0.35f), shader);
        Material referenceMaterial = MaterialAsset("PlayerReference", new Color(0.8f, 0.53f, 0.2f), shader);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.63f);
        RenderSettings.fog = false;

        Transform environment = new GameObject("Environment").transform;
        Primitive("Floor_20m_x_20m", PrimitiveType.Cube, new Vector3(0, -0.25f, 0),
            new Vector3(20, 0.5f, 20), floorMaterial, environment);
        Primitive("Wall_For_Pathfinding", PrimitiveType.Cube, new Vector3(-3, 2.5f, 1),
            new Vector3(1, 5, 7), obstacleMaterial, environment);
        Primitive("Crate_Low", PrimitiveType.Cube, new Vector3(4, 0.75f, 3),
            new Vector3(2, 1.5f, 2), obstacleMaterial, environment);
        Primitive("Pillar_Tall", PrimitiveType.Cube, new Vector3(4, 2.5f, -4),
            new Vector3(2, 5, 2), obstacleMaterial, environment);

        // A scale/visibility target only; it has no player controller or AI.
        Primitive("PlayerReference_Static_1.8m", PrimitiveType.Capsule, new Vector3(0, 0.9f, -4),
            new Vector3(0.7f, 0.9f, 0.7f), referenceMaterial, null);

        GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(droneAsset, scene);
        drone.name = "SecurityDrone";
        drone.transform.SetPositionAndRotation(new Vector3(0, 3.5f, 0), Quaternion.identity);
        drone.transform.localScale = Vector3.one * 0.5f;

        Transform patrolPoints = new GameObject("PatrolPoints_FutureTests").transform;
        Vector3[] points =
        {
            new Vector3(-6, 3.5f, -6), new Vector3(-6, 3.5f, 6),
            new Vector3(6, 3.5f, 6), new Vector3(6, 3.5f, -6)
        };
        for (int i = 0; i < points.Length; i++)
        {
            Transform point = new GameObject($"PatrolPoint_{i + 1:00}").transform;
            point.SetParent(patrolPoints);
            point.position = points[i];
        }

        Camera camera = Camera.main;
        camera.transform.position = new Vector3(15, 12, -17);
        camera.transform.LookAt(new Vector3(0, 1.5f, 0));
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100;
        camera.fieldOfView = 55;

        Light sun = Object.FindAnyObjectByType<Light>();
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        sun.intensity = 1.5f;
        sun.shadows = LightShadows.Soft;

        EnsureGrid();
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError("Could not save the Member C sandbox. The new scene is still open.");
            return false;
        }

        Selection.activeGameObject = drone;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.sceneLighting = true;
            view.LookAt(new Vector3(0, 1.5f, 0), Quaternion.Euler(35, -35, 0), 19, false);
            view.Repaint();
        }
        Debug.Log("Member C sandbox saved: floor, obstacles, drone, static scale reference and four future patrol markers. No AI is attached yet.");
        return true;
    }

    private static Material MaterialAsset(string name, Color color, Shader shader)
    {
        string path = $"{AssetFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.15f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void EnsureGrid()
    {
        GameObject floor = GameObject.Find("Environment/Floor_20m_x_20m");
        GameObject environment = GameObject.Find("Environment");
        if (floor == null || environment == null)
        {
            Debug.LogError("Sandbox Environment or Floor is missing; NavGrid was not configured.");
            return;
        }
        floor.layer = LayerMask.NameToLayer("Ground");
        NavGrid grid = Object.FindAnyObjectByType<NavGrid>();
        if (grid == null) grid = new GameObject("NavGrid").AddComponent<NavGrid>();
        grid.SetObstacleRoot(environment.transform);
        grid.Rebuild();
        EnsurePathPreview(grid);
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.drawGizmos = true;
            view.LookAt(grid.transform.position, Quaternion.Euler(90, 0, 0),
                Mathf.Max(grid.Width, grid.Depth) * grid.CellSize * 0.75f, true);
            view.Repaint();
        }
        Debug.Log($"Member C NavGrid: {grid.Width} x {grid.Depth}; {grid.WalkableCount} clear, {grid.BlockedCount} blocked.");
    }

    private static void EnsurePathPreview(NavGrid grid)
    {
        GameObject root = GameObject.Find("AStar_PathDemo");
        if (root == null) root = new GameObject("AStar_PathDemo");
        Transform start = root.transform.Find("Start_Cyan");
        if (start == null)
        {
            start = new GameObject("Start_Cyan").transform;
            start.SetParent(root.transform);
            start.position = new Vector3(-6.5f, 0, -0.5f);
        }
        Transform goal = root.transform.Find("Goal_Orange");
        if (goal == null)
        {
            goal = new GameObject("Goal_Orange").transform;
            goal.SetParent(root.transform);
            goal.position = new Vector3(1.5f, 0, -0.5f);
        }
        GridPathPreview preview = root.GetComponent<GridPathPreview>();
        if (preview == null) preview = root.AddComponent<GridPathPreview>();
        GameObject player = GameObject.Find("PlayerReference_Static_1.8m");
        ThreatMap threat = Object.FindAnyObjectByType<ThreatMap>();
        if (threat == null) threat = new GameObject("ThreatMap").AddComponent<ThreatMap>();
        threat.Configure(grid, player != null ? player.transform : null, GameObject.Find("Environment").transform);
        preview.Configure(grid, start, goal);
        preview.SetThreatMap(threat);
        Selection.activeGameObject = root;
        if (preview.Result != null)
            Debug.Log($"A-Star sandbox route: {preview.Result.Status}; {preview.Result.Cells.Length} cells; cost {preview.Result.Cost:F2}.");
        Debug.Log($"ThreatMap sandbox: {threat.VisibleCount} visible cells; {threat.ThreatCount} threatened cells.");
    }

    private static GameObject Primitive(string name, PrimitiveType type, Vector3 position,
        Vector3 scale, Material material, Transform parent)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent);
        item.transform.position = position;
        item.transform.localScale = scale;
        item.GetComponent<Renderer>().sharedMaterial = material;
        return item;
    }
}
