using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Creates a separate playable copy of dev's Greybox with Member C's encounter.</summary>
public static class DroneLevelSetup
{
    public const string LevelPath="Assets/_Project/Scenes/MemberC_DroneIntegration.unity";
    private const string RootName="MemberC_ThreeDroneEncounter";

    [MenuItem("Tools/OVERGROWTH/Open Three Drone Level")]
    public static void Open()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Stop Play first.");return;}
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(!File.Exists(LevelPath)&&!AssetDatabase.CopyAsset("Assets/_Project/Scenes/Greybox.unity",LevelPath))
            throw new InvalidOperationException("Could not copy the updated Greybox level.");
        var scene=EditorSceneManager.OpenScene(LevelPath);
        if(GameObject.Find(RootName)!=null)
        {
            UpdateNavigation();
            Selection.activeGameObject=GameObject.Find(RootName);
            FrameLevel();return;
        }
        var movement=UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        if(movement==null)throw new InvalidOperationException("The dev level has no PlayerMovement.");
        Transform player=movement.transform;
        Camera playerCamera=player.GetComponentInChildren<Camera>(true);
        if(playerCamera==null)throw new InvalidOperationException("Player camera is missing.");
        // The animation branch may already contain a demonstration drone in this level.
        // Disable only that model's own root in this copied scene, so the encounter has three active drones.
        foreach(var animator in UnityEngine.Object.FindObjectsByType<Animator>())
            if(animator.runtimeAnimatorController!=null && animator.runtimeAnimatorController.name=="SecurityDrone" &&
                animator.transform.root.name.Contains("SecurityDrone"))
                animator.transform.root.gameObject.SetActive(false);
        var root=new GameObject(RootName);
        var encounter=root.AddComponent<DroneEncounter>();
        var navigation=new GameObject("Atrium_Drone_NavGrid");navigation.transform.SetParent(root.transform);
        navigation.transform.position=new Vector3(25,0,30);
        var grid=navigation.AddComponent<NavGrid>();
        var config=new SerializedObject(grid);
        config.FindProperty("width").intValue=26;config.FindProperty("depth").intValue=26;
        config.FindProperty("cellSize").floatValue=.75f;
        config.FindProperty("probeHeight").floatValue=3;
        config.FindProperty("probeDepth").floatValue=6;
        config.FindProperty("clearanceHeight").floatValue=4.2f;
        config.FindProperty("clearanceMargin").floatValue=.45f;
        config.FindProperty("showGrid").boolValue=false;
        config.ApplyModifiedPropertiesWithoutUndo();
        grid.SetIgnoredRoots(player,root.transform);grid.Rebuild();
        var threat=navigation.AddComponent<ThreatMap>();
        var threatConfig=new SerializedObject(threat);
        threatConfig.FindProperty("eyeOffset").floatValue=0;
        threatConfig.FindProperty("droneHeight").floatValue=3.5f;
        threatConfig.FindProperty("showOverlay").boolValue=false;
        threatConfig.ApplyModifiedPropertiesWithoutUndo();
        threat.SetIgnoredRoots(root.transform);
        threat.Configure(grid,playerCamera.transform,null);

        Vector3[] desired={new Vector3(18,0,35),new Vector3(25,0,36),new Vector3(32,0,35)};
        var starts=new GameObject("Drone_Start_Markers").transform;starts.SetParent(root.transform);
        var agents=new DroneAgentPilot[3];
        var used=new System.Collections.Generic.HashSet<Vector2Int>();
        for(int i=0;i<3;i++)
        {
            Vector3 start=NearestStart(grid,desired[i],used);used.Add(grid.ToCell(start));
            Transform marker=Marker(starts,$"DroneStart_{i+1}",start+Vector3.up*3.5f);
            var body=new GameObject($"Drone_{i+1}");body.transform.SetParent(root.transform);
            body.transform.position=marker.position;
            // Each start marker owns its own drone; moving a marker moves its start placement.
            body.transform.SetParent(marker,true);
            GameObject visual=Model("SecurityDrone",body.transform,Vector3.zero,.5f);
            var animator=visual.AddComponent<Animator>();
            animator.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animation/SecurityDrone.controller");
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var collider=body.AddComponent<SphereCollider>();collider.radius=.7f;
            var routeRoot=new GameObject($"PatrolRoute_{i+1}").transform;routeRoot.SetParent(root.transform);
            Vector3 alternate=NearestStart(grid,start+new Vector3(i==2?-3:3,0,-3),null);
            Transform[] patrol={Marker(routeRoot,"ReturnToStart",start),Marker(routeRoot,"PatrolPoint",alternate)};
            agents[i]=body.AddComponent<DroneAgentPilot>();agents[i].Configure(visual.transform,patrol);
            body.SetActive(false);
        }
        encounter.Configure(player,playerCamera.transform,grid,threat,agents);
        var trigger=new GameObject("Activate_Drones_Player_Only");trigger.transform.SetParent(root.transform);
        trigger.transform.position=new Vector3(32.5f,1.5f,22);
        var box=trigger.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(3.4f,3,2);
        trigger.AddComponent<DroneActivationTrigger>().Configure(encounter);

        // Place the crate and dog graphics. Dog AI is owned by Member A.
        var props=new GameObject("MemberC_Placed_Models").transform;
        Model("MilitaryCrate",props,new Vector3(17,0,23),1);
        Model("RobotDog",props,new Vector3(32,0,32),1);
        foreach(Camera camera in UnityEngine.Object.FindObjectsByType<Camera>())
            if(!camera.transform.IsChildOf(player))camera.enabled=false;
        Physics.SyncTransforms();grid.Rebuild();threat.RefreshMap();
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Integration scene was not saved.");
        UpdateNavigation();
        Selection.activeGameObject=trigger;
        FrameLevel();
        Debug.Log($"Three-drone level saved. {grid.WalkableCount} clear cells. Start at the airlock to activate the floor patrols. Starts and trigger are editable.");
    }

    [MenuItem("Tools/OVERGROWTH/Update Drone Navigation")]
    public static void UpdateNavigation()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var encounter = UnityEngine.Object.FindAnyObjectByType<DroneEncounter>();
        if (encounter == null || encounter.gameObject.scene.path != LevelPath) return;
        var pilots = encounter.GetComponentsInChildren<DroneAgentPilot>(true);
        if (pilots.Length != 3) throw new InvalidOperationException("Expected three drone pilots.");
        if (pilots.All(pilot => pilot.Sector != null))
        {
            foreach (var pilot in pilots)
            {
                var options = new SerializedObject(pilot.Sight);
                options.FindProperty("droneHeight").floatValue = 3.5f;
                options.ApplyModifiedPropertiesWithoutUndo();
                var sphere = pilot.GetComponent<SphereCollider>();
                if (sphere != null) UnityEngine.Object.DestroyImmediate(sphere);
                var box = pilot.GetComponent<BoxCollider>();
                if (box == null) box = pilot.gameObject.AddComponent<BoxCollider>();
                box.size = pilot.HalfExtents * 2;
                Vector3 ground = pilot.Sector.ToWorld(pilot.Sector.ToCell(pilot.transform.position));
                pilot.transform.parent.position = pilot.FlightPoint(ground);
                pilot.transform.localPosition = Vector3.zero;
                pilot.Sight.SetFlightPointSampler(pilot.FlightPoint);
                pilot.Sight.RefreshMap();
            }
            EditorSceneManager.MarkSceneDirty(encounter.gameObject.scene);
            EditorSceneManager.SaveScene(encounter.gameObject.scene);
            return;
        }
        var starts = encounter.transform.Find("Drone_Start_Markers");
        SetupSector(encounter, starts, 1, "Entrance tunnels", encounter.Grid, new Vector3(20, 0, 20),
            64, 84, 1.8f, new Vector3(23.5f, 0, 3.5f), new Vector3(32.5f, 0, 14), 3);
        SetupSector(encounter, starts, 2, "Upper labs", null, new Vector3(23, 4.5f, 45),
            50, 30, 1.9f, new Vector3(25, 4.5f, 42), new Vector3(17, 4.5f, 42), 3);
        SetupSector(encounter, starts, 3, "Basement", null, new Vector3(54, -1, 24),
            34, 82, 1.6f, new Vector3(58.5f, -1, 42.5f), new Vector3(59.5f, -1, 31), 3);
        var trigger = encounter.GetComponentInChildren<DroneActivationTrigger>();
        trigger.transform.position = new Vector3(25, 1.3f, 3);
        trigger.GetComponent<BoxCollider>().size = new Vector3(5.8f, 2.6f, 5.8f);
        EditorSceneManager.MarkSceneDirty(encounter.gameObject.scene);
        if (!EditorSceneManager.SaveScene(encounter.gameObject.scene))
            throw new IOException("Could not save the three floor assignments.");
    }

    private static void SetupSector(DroneEncounter encounter, Transform starts, int number, string label,
        NavGrid grid, Vector3 centre, int width, int depth, float hover, Vector3 start, Vector3 end, float watch)
    {
        if (grid == null)
        {
            var map = new GameObject(label + " navigation");
            map.transform.SetParent(encounter.transform);
            grid = map.AddComponent<NavGrid>();
        }
        grid.name = label + " navigation";
        grid.transform.position = centre;
        var config = new SerializedObject(grid);
        config.FindProperty("width").intValue = width;
        config.FindProperty("depth").intValue = depth;
        config.FindProperty("cellSize").floatValue = .5f;
        // Sample only this storey, even where a catwalk crosses another floor.
        config.FindProperty("probeHeight").floatValue = .45f;
        config.FindProperty("probeDepth").floatValue = .4f;
        config.FindProperty("clearanceHeight").floatValue = hover + .7f;
        config.FindProperty("clearanceMargin").floatValue = .45f;
        config.FindProperty("showGrid").boolValue = false;
        config.ApplyModifiedPropertiesWithoutUndo();
        grid.SetIgnoredRoots(encounter.Player, encounter.transform);
        grid.Rebuild();
        var sight = grid.GetComponent<ThreatMap>() ?? grid.gameObject.AddComponent<ThreatMap>();
        var options = new SerializedObject(sight);
        options.FindProperty("droneHeight").floatValue = hover;
        options.FindProperty("eyeOffset").floatValue = 0;
        options.FindProperty("showOverlay").boolValue = false;
        options.ApplyModifiedPropertiesWithoutUndo();
        sight.SetIgnoredRoots(encounter.transform);
        sight.Configure(grid, encounter.PlayerEyes, null);
        var marker = starts.Find("DroneStart_" + number);
        var pilot = marker.GetComponentInChildren<DroneAgentPilot>(true);
        pilot.name = "Drone " + number + " - " + label;
        pilot.AssignSector(grid, sight, watch);
        Vector3 ground = NearestStart(grid, start, null);
        marker.position = ground + Vector3.up * hover;
        pilot.transform.localPosition = Vector3.zero;
        var route = encounter.transform.Find("PatrolRoute_" + number);
        route.Find("ReturnToStart").position = ground;
        route.Find("PatrolPoint").position = NearestStart(grid, end, null);
        EditorUtility.SetDirty(pilot);
    }

    private static void FrameLevel()
    {
        SceneView view=SceneView.lastActiveSceneView;
        if(view==null)return;
        view.LookAt(new Vector3(25,2,30),Quaternion.Euler(55,-30,0),24,false);
        view.sceneLighting=true;view.Repaint();
    }

    private static Vector3 NearestStart(NavGrid grid,Vector3 desired,System.Collections.Generic.HashSet<Vector2Int> used)
    {
        float best=float.PositiveInfinity;Vector3 found=default;bool any=false;
        for(int z=0;z<grid.Depth;z++)for(int x=0;x<grid.Width;x++)
        {
            var cell=new Vector2Int(x,z);if(!grid.Walkable(cell)||(used!=null&&used.Contains(cell)))continue;
            Vector3 point=grid.ToWorld(cell);
            if(Mathf.Abs(point.y-desired.y)>.25f)continue;
            float distance=(point-desired).sqrMagnitude;
            if(distance<best){best=distance;found=point;any=true;}
        }
        if(!any||best>16)throw new InvalidOperationException("No clear drone start near "+desired+". Move the requested marker or inspect the grid.");
        return found;
    }

    private static Transform Marker(Transform parent,string name,Vector3 position)
    { var marker=new GameObject(name).transform;marker.SetParent(parent);marker.position=position;return marker; }

    private static GameObject Model(string name,Transform parent,Vector3 position,float scale)
    {
        string path=$"Assets/_Project/Models/{name}.fbx";
        GameObject asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(asset==null)throw new InvalidOperationException("Model failed to import: "+path);
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(asset);
        obj.name=name;obj.transform.SetParent(parent,false);obj.transform.localPosition=position;obj.transform.localScale*=scale;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        const string folder="Assets/_Project/Materials/DroneIntegration";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/_Project/Materials","DroneIntegration");
        foreach(Renderer renderer in obj.GetComponentsInChildren<Renderer>())
        {
            Material[] mats=renderer.sharedMaterials;
            for(int i=0;i<mats.Length;i++)
            {
                if(mats[i]==null)continue;
                string matName=mats[i].name.Replace(" (Instance)","");string matPath=$"{folder}/{matName}.mat";
                Material mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if(mat==null)
                {
                    mat=new Material(shader){name=matName};
                    string key=matName.ToLowerInvariant();
                    Color color=key.Contains("olive")?new Color(.3f,.34f,.23f):key.Contains("glass")||key.Contains("lens")?
                        new Color(.035f,.10f,.13f):key.Contains("rubber")?new Color(.045f,.05f,.045f):new Color(.12f,.14f,.15f);
                    mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.25f);AssetDatabase.CreateAsset(mat,matPath);
                }
                mats[i]=mat;
            }
            renderer.sharedMaterials=mats;
        }
        return obj;
    }
}
