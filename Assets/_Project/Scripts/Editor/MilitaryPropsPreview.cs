using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class MilitaryPropsPreview
{
    private const string ScenePath = "Assets/_Project/Scenes/MilitaryProps_Preview.unity";
    private const string MaterialFolder = "Assets/_Project/Materials/MilitaryProps";

    [MenuItem("Tools/OVERGROWTH/Show Military Props")]
    public static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogWarning("Stop Play before opening the props preview."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP Lit is required.");
        Folder(MaterialFolder);
        Folder("Assets/_Project/Prefabs");
        string[] names = { "PROP_Olive", "PROP_Dark_Metal", "PROP_Rubber", "PROP_Lens" };
        Color[] colors = { new Color(.30f,.34f,.23f), new Color(.12f,.14f,.15f),
            new Color(.045f,.05f,.045f), new Color(.035f,.10f,.13f) };
        float[] metallic = { .15f,.65f,0,.45f }, smoothness = { .28f,.55f,.1f,.82f };
        Material[] materials = names.Select((n,i) => Material(n, shader, colors[i], metallic[i], smoothness[i])).ToArray();
        Import("MilitaryCrate", new Vector3(1.268f,.645f,.753f), 1528, materials, names,
            new[] { "Lid_Hinge" }, new[] { Vector3.right });
        Import("SecurityCamera", new Vector3(.261f,.3835f,.605f), 1024, materials, names,
            new[] { "Camera_Pan", "Camera_Tilt" }, new[] { Vector3.forward, Vector3.right });
        AssetDatabase.SaveAssets();
        if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
        else
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f,.58f,.63f);
            RenderSettings.fog = false;
            Primitive("Floor", new Vector3(0,-.05f,0), new Vector3(6,.1f,5), materials[1]);
            Primitive("Camera_Mounting_Wall", new Vector3(1.15f,1.1f,-.25f), new Vector3(.85f,2.2f,.10f), materials[0]);
            Instance("MilitaryCrate", new Vector3(-.8f,0,0));
            GameObject openCrate = Instance("MilitaryCrate", new Vector3(-.8f,0,-1.1f));
            openCrate.name = "MilitaryCrate_Open_Preview";
            openCrate.GetComponentsInChildren<Transform>().Single(t => t.name == "Lid_Hinge").Rotate(-100,0,0,Space.Self);
            Instance("SecurityCamera", new Vector3(1.15f,1.7f,-.17f));
            var human = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            human.name = "HumanReference_Static_1.8m";
            human.transform.position = new Vector3(.3f,.9f,.8f);
            human.transform.localScale = new Vector3(.6f,.9f,.6f);
            human.GetComponent<Renderer>().sharedMaterial = materials[0];
            Camera camera = Camera.main;
            camera.transform.position = new Vector3(3.3f,2.7f,4.5f);
            camera.transform.LookAt(new Vector3(0,.8f,-.15f));
            camera.fieldOfView = 46;
            Light sun = UnityEngine.Object.FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(45,-35,0);
            sun.intensity = 1.5f;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        Selection.activeGameObject = GameObject.Find("MilitaryCrate");
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.LookAt(new Vector3(0,.8f,0),Quaternion.Euler(25,35,0),4,false);
            view.sceneLighting = true;
            view.Repaint();
        }
        Debug.Log("PASS: crate and camera dimensions, UVs, triangles and independent moving pivots. Prefabs and preview saved.");
    }

    private static void Import(string name, Vector3 expected, int triangleCount, Material[] materials,
        string[] names, string[] pivots, Vector3[] axes)
    {
        string path = $"Assets/_Project/Models/{name}.fbx";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.preserveHierarchy = true;
        importer.importCameras = importer.importLights = importer.importAnimation = false;
        importer.globalScale = 1;
        for (int i=0;i<names.Length;i++)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),names[i]),materials[i]);
        importer.SaveAndReimport();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),scene);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform,false);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if ((bounds.size-expected).magnitude>.003f) throw new InvalidOperationException(name+" size mismatch: "+bounds.size);
            int triangles=0;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh=filter.sharedMesh;
                if (!mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) throw new InvalidOperationException(name+" missing UVs.");
                for (int i=0;i<mesh.subMeshCount;i++) triangles+=(int)mesh.GetIndexCount(i)/3;
            }
            if (triangles!=triangleCount) throw new InvalidOperationException(name+" triangles: "+triangles);
            Transform[] transforms=root.GetComponentsInChildren<Transform>();
            for (int i=0;i<pivots.Length;i++)
            {
                Transform pivot=transforms.Single(t=>t.name==pivots[i]);
                MeshFilter moving=pivot.GetComponentInChildren<MeshFilter>();
                Vector3 point=moving.transform.TransformPoint(moving.sharedMesh.bounds.max);
                var fixedParts=transforms.Where(t=>t!=pivot&&!t.IsChildOf(pivot)).ToArray();
                var before=fixedParts.Select(t=>t.localToWorldMatrix).ToArray();
                Quaternion rest=pivot.localRotation;
                pivot.Rotate(axes[i],35,Space.Self);
                if (Vector3.Distance(point,moving.transform.TransformPoint(moving.sharedMesh.bounds.max))<.01f)
                    throw new InvalidOperationException(pivot.name+" does not move its mesh.");
                for(int j=0;j<fixedParts.Length;j++)
                    for(int k=0;k<16;k++) if(Mathf.Abs(fixedParts[j].localToWorldMatrix[k]-before[j][k])>.00001f)
                        throw new InvalidOperationException(pivot.name+" moves fixed parts.");
                pivot.localRotation=rest;
            }
            Directory.CreateDirectory("Temp/MilitaryPropsChecks");
            File.WriteAllText($"Temp/MilitaryPropsChecks/{name}.txt",$"PASS: {bounds.size}; {triangles} triangles; UVs; pivots {string.Join(", ",pivots)}");
            string prefab=$"Assets/_Project/Prefabs/{name}.prefab";
            if(!File.Exists(prefab)) PrefabUtility.SaveAsPrefabAsset(root,prefab);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static GameObject Instance(string name, Vector3 position)
    {
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{name}.prefab"));
        obj.name=name; obj.transform.position=position; return obj;
    }
    private static void Primitive(string name,Vector3 position,Vector3 scale,Material material)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;
        obj.transform.position=position;obj.transform.localScale=scale;obj.GetComponent<Renderer>().sharedMaterial=material;
    }
    private static Material Material(string name,Shader shader,Color color,float metal,float smoothness)
    {
        string path=$"{MaterialFolder}/{name}.mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m!=null)return m;
        m=new Material(shader){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smoothness);
        AssetDatabase.CreateAsset(m,path);return m;
    }
    private static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        string parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }
}
