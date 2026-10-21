using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Member C's model preview only. The dog's brain and motor belong to the other roles.
public static class RobotDogPreview
{
    private const string ModelPath = "Assets/_Project/Models/RobotDog.fbx";
    private const string PrefabPath = "Assets/_Project/Prefabs/RobotDog.prefab";
    private const string MaterialFolder = "Assets/_Project/Materials/RobotDog";
    private const string ScenePath = "Assets/_Project/Scenes/RobotDog_Preview.unity";
    private const string PreviewFolder = "Assets/_Project/Scenes/RobotDog_Preview_Assets";

    [Serializable]
    private sealed class ImportReport
    {
        public Vector3 sizeMetres;
        public float feetHeight;
        public int meshCount, triangles, jointPivots;
        public bool allMeshesHaveUVs, forwardIsPositiveZ;
    }

    [MenuItem("Tools/OVERGROWTH/Show Robot Dog")]
    public static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Stop Play before opening the robot dog preview."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ModelPath))
        { Debug.LogError("RobotDog.fbx has not been exported yet."); return; }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) { Debug.LogError("Robot dog preview needs URP Lit."); return; }
        EnsureFolder(MaterialFolder);
        EnsureFolder(PreviewFolder);
        EnsureFolder("Assets/_Project/Prefabs");
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.preserveHierarchy = true;
        importer.globalScale = 1;
        string[] names = { "RD_Matte_Olive", "RD_Dark_Metal", "RD_Rubber_Black", "RD_Sensor_Glass" };
        Color[] colors = { new Color(0.30f, 0.34f, 0.23f), new Color(0.12f, 0.14f, 0.15f),
            new Color(0.045f, 0.05f, 0.045f), new Color(0.06f, 0.11f, 0.14f) };
        float[] metallic = { 0.15f, 0.65f, 0, 0.35f };
        float[] smoothness = { 0.22f, 0.52f, 0.1f, 0.77f };
        for (int i = 0; i < names.Length; i++)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), names[i]),
                MaterialAsset(MaterialFolder, names[i], shader, colors[i], metallic[i], smoothness[i]));
        importer.SaveAndReimport();

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var validationScene = EditorSceneManager.NewPreviewScene();
        try
        {
            var instance = new GameObject("RobotDog");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, validationScene);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, validationScene);
            // Keep the imported axis conversion under an identity gameplay root.
            visual.name = "Visual";
            visual.transform.SetParent(instance.transform, false);
            var filters = instance.GetComponentsInChildren<MeshFilter>(true);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Robot dog has no imported geometry.");
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var report = new ImportReport { sizeMetres = bounds.size, feetHeight = bounds.min.y,
                meshCount = filters.Length, allMeshesHaveUVs = true };
            foreach (var filter in filters)
            {
                Mesh mesh = filter.sharedMesh;
                report.allMeshesHaveUVs &= mesh.HasVertexAttribute(VertexAttribute.TexCoord0);
                for (int i = 0; i < mesh.subMeshCount; i++) report.triangles += (int)mesh.GetIndexCount(i) / 3;
            }
            Transform lens = null;
            foreach (var part in instance.GetComponentsInChildren<Transform>(true))
            {
                if (part.name.EndsWith("_Hip") || part.name.EndsWith("_Knee") || part.name.EndsWith("_Foot")) report.jointPivots++;
                if (part.name == "RD_Camera_Lens") lens = part;
            }
            report.forwardIsPositiveZ = lens != null && lens.position.z > bounds.center.z;
            Directory.CreateDirectory("Temp/RobotDogChecks");
            File.WriteAllText("Temp/RobotDogChecks/import.json", JsonUtility.ToJson(report, true));
            if (Mathf.Abs(bounds.size.y - 0.86f) > 0.02f || Mathf.Abs(bounds.min.y) > 0.01f ||
                !report.allMeshesHaveUVs || !report.forwardIsPositiveZ || report.jointPivots != 12)
                throw new InvalidOperationException("Robot dog import needs correction. See Temp/RobotDogChecks/import.json.");
            if (!File.Exists(PrefabPath)) PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Debug.Log($"Robot dog checked: {bounds.size.x:F2} m wide, {bounds.size.z:F2} m long, {bounds.size.y:F2} m tall; " +
                $"{report.triangles} triangles; UVs and 12 leg pivots present; faces Unity +Z.");
        }
        finally { EditorSceneManager.ClosePreviewScene(validationScene); }

        if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
        else
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.63f);
            RenderSettings.fog = false;
            var floor = MaterialAsset(PreviewFolder, "Floor", shader, new Color(0.36f, 0.39f, 0.37f), 0, 0.1f);
            var human = MaterialAsset(PreviewFolder, "HumanReference", shader, new Color(0.8f, 0.53f, 0.2f), 0, 0.15f);
            Primitive("Floor", PrimitiveType.Cube, new Vector3(0, -0.05f, 0), new Vector3(7, 0.1f, 6), floor);
            Primitive("HumanReference_Static_1.8m", PrimitiveType.Capsule, new Vector3(-0.85f, 0.9f, 0),
                new Vector3(0.6f, 0.9f, 0.6f), human);
            var dog = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            dog.name = "RobotDog";
            dog.transform.position = new Vector3(0.65f, 0, 0);
            Camera camera = Camera.main;
            camera.transform.position = new Vector3(3.1f, 2.2f, 4);
            camera.transform.LookAt(new Vector3(-0.15f, 0.75f, 0));
            camera.fieldOfView = 43;
            camera.nearClipPlane = 0.05f;
            Light light = UnityEngine.Object.FindAnyObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(45, -35, 0);
            light.intensity = 1.5f;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = GameObject.Find("RobotDog");
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.sceneLighting = true;
            view.LookAt(new Vector3(-0.15f, 0.75f, 0), Quaternion.Euler(20, 35, 0), 4, false);
            view.Repaint();
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Material MaterialAsset(string folder, string name, Shader shader, Color color, float metallic, float smoothness)
    {
        string path = $"{folder}/{name}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void Primitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.position = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
    }
}
