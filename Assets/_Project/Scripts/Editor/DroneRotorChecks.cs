using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Checks the model in an isolated preview scene, leaving saved levels untouched.
public static class DroneRotorChecks
{
    private const string ModelPath = "Assets/_Project/Models/SecurityDrone.fbx";
    private static readonly string[] RotorNames = { "Rotor_LF", "Rotor_LB", "Rotor_RF", "Rotor_RB" };

    [Serializable]
    private sealed class RotorReport
    {
        public string name;
        public Vector3 spinAxisLocal;
        public bool centered, independent;
    }

    [Serializable]
    private sealed class ModelReport
    {
        public Vector3 sizeMetres;
        public int meshCount, triangles;
        public bool allMeshesHaveUVs, sandboxReferencesIntact;
        public RotorReport[] rotors;
    }

    [MenuItem("Tools/OVERGROWTH/Check Drone Rotors")]
    public static void Check()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Stop Play before checking the drone model."); return; }
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (!importer.preserveHierarchy)
        {
            importer.preserveHierarchy = true;
            importer.SaveAndReimport();
        }
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset == null) throw new InvalidOperationException("SecurityDrone.fbx is missing.");
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new ModelReport { allMeshesHaveUVs = true, rotors = new RotorReport[4] };
        try
        {
            var drone = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            Transform[] transforms = drone.GetComponentsInChildren<Transform>(true);
            MeshFilter[] filters = drone.GetComponentsInChildren<MeshFilter>(true);
            report.meshCount = filters.Length;
            foreach (var filter in filters)
            {
                Mesh mesh = filter.sharedMesh;
                report.allMeshesHaveUVs &= mesh.HasVertexAttribute(VertexAttribute.TexCoord0);
                for (int i = 0; i < mesh.subMeshCount; i++) report.triangles += (int)mesh.GetIndexCount(i) / 3;
            }
            Renderer[] renderers = drone.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Drone geometry is missing.");
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            report.sizeMetres = bounds.size;
            Require((bounds.size - new Vector3(2.7057824f, 0.8425f, 2.3657823f)).magnitude < 0.002f,
                "Imported dimensions do not match the Blender source.");
            Require(filters.Length == 8 && report.triangles == 1336 && report.allMeshesHaveUVs,
                "Expected four body meshes, four propellers, 1336 triangles and UVs.");
            for (int i = 0; i < RotorNames.Length; i++)
            {
                Transform pivot = transforms.SingleOrDefault(t => t.name == RotorNames[i]);
                Require(pivot != null, "Missing " + RotorNames[i]);
                MeshFilter[] blades = pivot.GetComponentsInChildren<MeshFilter>(true);
                Require(blades.Length == 1, pivot.name + " must control only its own blade.");
                Transform blade = blades[0].transform;
                Bounds localBounds = blades[0].sharedMesh.bounds;
                bool centered = Vector3.Distance(blade.TransformPoint(localBounds.center), pivot.position) < 0.001f;
                Require(centered, pivot.name + " is not centered on its propeller.");
                Quaternion rest = pivot.localRotation;
                // Derive the local spin axis from the imported model's physical vertical.
                Vector3 axis = pivot.InverseTransformDirection(Vector3.up).normalized;
                Transform[] unaffected = transforms.Where(t => t != pivot && !t.IsChildOf(pivot)).ToArray();
                Matrix4x4[] before = unaffected.Select(t => t.localToWorldMatrix).ToArray();
                Vector3 sample = blade.TransformPoint(localBounds.max);
                Vector3 position = pivot.position;
                pivot.Rotate(axis, 37, Space.Self);
                bool stable = unaffected.Select((t, j) => MatrixClose(t.localToWorldMatrix, before[j])).All(v => v);
                bool moved = Vector3.Distance(blade.TransformPoint(localBounds.max), sample) > 0.01f;
                bool stillCentered = Vector3.Distance(pivot.position, position) < 0.00001f;
                pivot.localRotation = rest;
                report.rotors[i] = new RotorReport { name = pivot.name, spinAxisLocal = axis,
                    centered = centered, independent = stable && moved && stillCentered };
                Require(report.rotors[i].independent, pivot.name + " does not rotate independently.");
            }

            // Open the saved sandbox additively for inspection; do not save or edit it.
            const string sandboxPath = "Assets/_Project/Scenes/Sandbox_MemberC.unity";
            var sandbox = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(sandboxPath);
            bool opened = !sandbox.IsValid() || !sandbox.isLoaded;
            if (opened) sandbox = EditorSceneManager.OpenScene(sandboxPath, OpenSceneMode.Additive);
            try
            {
                var existing = sandbox.GetRootGameObjects().SingleOrDefault(o => o.name == "SecurityDrone");
                report.sandboxReferencesIntact = existing != null &&
                    existing.GetComponent<DroneSandboxDriver>() != null &&
                    RotorNames.All(n => existing.GetComponentsInChildren<Transform>(true).Any(t => t.name == n));
                Require(report.sandboxReferencesIntact, "Sandbox drone or its driver/model reference needs repair.");
                Require((existing.transform.localScale - Vector3.one * 0.5f).magnitude < 0.0001f,
                    "Sandbox drone scale changed.");
            }
            finally { if (opened) EditorSceneManager.CloseScene(sandbox, true); }
            Debug.Log("PASS: four independent drone rotors, centered pivots, 8 meshes, 1336 triangles, UVs, correct size and sandbox references.");
            Selection.activeObject = asset;
        }
        finally
        {
            Directory.CreateDirectory("Temp/DroneRotorFix");
            File.WriteAllText("Temp/DroneRotorFix/unity-check.json", JsonUtility.ToJson(report, true));
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static bool MatrixClose(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 0.00001f) return false;
        return true;
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
