using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Runs a short real-physics activation check; leaves Play without saving runtime changes.</summary>
[InitializeOnLoad]
public static class DroneEncounterPlayCheck
{
    private const string Running="OVERGROWTH.DroneEncounterCheck";
    private const string Watching="OVERGROWTH.WatchDroneEncounter";
    private const string Walking="OVERGROWTH.CheckDroneFollowing";
    private const string Interactive="OVERGROWTH.PlayDroneTracking";
    private static double deadline;
    private static int stage;
    private static Vector3[] before;
    private static int floorIndex, leg;
    private static float legStart;
    private static int alertsAtStart;
    private static float travelAtStart;
    private static readonly Vector3[][] Walks =
    {
        new[] { new Vector3(25, 1, 3), new Vector3(32.5f, 1, 3), new Vector3(32.5f, 1, 18.5f), new Vector3(32.5f, 1, 30) },
        new[] { new Vector3(23, 5.5f, 42), new Vector3(15, 5.5f, 42) },
        new[] { new Vector3(52, .05f, 42.5f), new Vector3(59.5f, .05f, 42.5f), new Vector3(59.5f, .05f, 30) }
    };
    static DroneEncounterPlayCheck()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(!SessionState.GetBool(Running,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            { stage=0;deadline=EditorApplication.timeSinceStartup+.5;EditorApplication.update+=Tick; }
            if(state==PlayModeStateChange.EnteredEditMode)EditorApplication.update-=Tick;
        };
    }

    [MenuItem("Tools/OVERGROWTH/Verify Three Drone Activation")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        SessionState.SetBool(Watching, false);
        SessionState.SetBool(Walking, false);
        SessionState.SetBool(Interactive, false);
        StartCheck();
    }

    [MenuItem("Tools/OVERGROWTH/Watch Drones In Environment")]
    public static void Watch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(Watching, true);
        SessionState.SetBool(Walking, false);
        SessionState.SetBool(Interactive, false);
        StartCheck();
    }

    [MenuItem("Tools/OVERGROWTH/Verify Drone Following %#F10")]
    public static void CheckFollowing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(Watching, false);
        SessionState.SetBool(Walking, true);
        SessionState.SetBool(Interactive, false);
        StartCheck();
    }

    [MenuItem("Tools/OVERGROWTH/Play Drone Tracking %#F9")]
    public static void PlayTracking()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(Watching, false);
        SessionState.SetBool(Walking, false);
        SessionState.SetBool(Interactive, true);
        StartCheck();
    }

    private static void StartCheck()
    {
        DroneLevelSetup.Open();
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=DroneLevelSetup.LevelPath)return;
        SessionState.SetBool(Running,true);
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if(EditorApplication.timeSinceStartup<deadline)return;
        try
        {
            var encounter=UnityEngine.Object.FindAnyObjectByType<DroneEncounter>();
            var drones=UnityEngine.Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include).OrderBy(d=>d.name).ToArray();
            var trigger=UnityEngine.Object.FindAnyObjectByType<DroneActivationTrigger>();
            Require(encounter!=null&&drones.Length==3&&trigger!=null,"Missing encounter objects.");
            if (stage == 3)
            {
                WalkFloor(encounter, drones);
                return;
            }
            if(stage==0)
            {
                Require(drones.Select(d => d.Sector).Distinct().Count() == 3, "The three drones must have separate floor maps.");
                // Confirm a prop cannot activate the player-only gate.
                var nonPlayer=new GameObject("Test_NonPlayer");var c=nonPlayer.AddComponent<BoxCollider>();
                Require(!encounter.IsPlayer(c),"Non-player incorrectly accepted.");UnityEngine.Object.Destroy(nonPlayer);
                before=drones.Select(d=>d.transform.position).ToArray();
                Rigidbody player=encounter.Player.GetComponent<Rigidbody>();
                Require(player!=null,"Real player Rigidbody missing.");
                player.position=trigger.transform.position;player.linearVelocity=Vector3.zero;
                if (SessionState.GetBool(Interactive, false))
                {
                    player.rotation = Quaternion.identity;
                    encounter.PlayerEyes.rotation = Quaternion.identity;
                }
                if (SessionState.GetBool(Walking, false))
                    encounter.Player.GetComponent<PlayerMovement>().enabled = false;
                if (SessionState.GetBool(Watching, false))
                    CreateViewingCamera();
                Physics.SyncTransforms();stage=1;deadline=EditorApplication.timeSinceStartup+2;return;
            }
            Require(encounter.Activated&&drones.All(d=>d.gameObject.activeInHierarchy),"Player entry did not activate exactly three drones.");
            Require(!encounter.Activate(),"Encounter activated a second time.");
            if (SessionState.GetBool(Walking, false))
            {
                floorIndex = 0;
                BeginFloor(encounter, drones);
                stage = 3;
                return;
            }
            Finish("PASS: airlock activated three independent floor patrols.");
        }
        catch(Exception e){Finish("FAIL: "+e.Message);Debug.LogException(e);}
    }
    private static void BeginFloor(DroneEncounter encounter, DroneAgentPilot[] drones)
    {
        var body = encounter.Player.GetComponent<Rigidbody>();
        body.position = Walks[floorIndex][0];
        body.linearVelocity = Vector3.zero;
        leg = 1;
        legStart = Time.time;
        travelAtStart = drones[floorIndex].TravelledDistance;
        alertsAtStart = drones[floorIndex].AlertCount;
        Physics.SyncTransforms();
        deadline = EditorApplication.timeSinceStartup + .5;
    }

    private static void WalkFloor(DroneEncounter encounter, DroneAgentPilot[] drones)
    {
        var body = encounter.Player.GetComponent<Rigidbody>();
        var pilot = drones[floorIndex];
        var route = Walks[floorIndex];
        if (leg < route.Length)
        {
            var delta = Vector3.ProjectOnPlane(route[leg] - body.position, Vector3.up);
            Require(Time.time - legStart < 12, "Player blocked walking to " + route[leg] + " on " + pilot.name);
            if (delta.magnitude > .25f)
            {
                Vector3 velocity = delta.normalized * Mathf.Min(5f, delta.magnitude * 6);
                body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.z);
                body.rotation = Quaternion.LookRotation(delta);
                return;
            }
            leg++;
            legStart = Time.time;
        }
        body.linearVelocity = new Vector3(0, body.linearVelocity.y, 0);
        if (leg < route.Length || Time.time - legStart < 2) return;
        // The drone is slower than the walking player and may have to clear a tunnel ceiling before closing in.
        if (Time.time - legStart < 6 &&
            (!pilot.Tracking || Vector3.Distance(body.position, pilot.transform.position) >= 8 ||
             (floorIndex == 0 && pilot.transform.position.y <= 3.2f))) return;
        Require(drones.Count(d => d.Tracking) == 1 && pilot.Tracking, "Expected only " + pilot.name + " to track at the end of the walk.");
        Require(Vector3.Distance(body.position, pilot.transform.position) < 8, pilot.name + " fell behind.");
        if (floorIndex == 0)
            Require(pilot.transform.position.y > 3.2f, "Entrance drone did not climb in the open atrium.");
        Require(pilot.transform.position.y > encounter.PlayerEyes.position.y + .4f,
            pilot.name + " is too close to the player's eye height.");
        foreach (var overlap in Physics.OverlapBox(pilot.transform.position, pilot.HalfExtents,
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            Require(overlap.transform.IsChildOf(pilot.transform.root),
                pilot.name + " overlaps " + overlap.name + " at its flight height.");
        Require(pilot.AlertCount > alertsAtStart && pilot.TravelledDistance - travelAtStart > 2,
            pilot.name + " did not physically follow and alert.");
        if (++floorIndex < Walks.Length) BeginFloor(encounter, drones);
        else Finish("PASS: raised drones followed on all three floors with eye and ceiling clearance. Entrance drone followed the tunnel bend and climbed in the atrium. Only the local drone tracked at each endpoint.");
    }

    private static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}

    private static void CreateViewingCamera()
    {
        foreach (Camera existing in UnityEngine.Object.FindObjectsByType<Camera>())
            existing.enabled = false;

        var cameraObject = new GameObject("Drone Demonstration Camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.transform.position = new Vector3(25, 2.6f, 1);
        camera.transform.LookAt(new Vector3(25, 1.4f, 3));
        camera.fieldOfView = 90;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 150;
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    private static void Finish(string result)
    {
        var drones = UnityEngine.Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include);
        var encounter = UnityEngine.Object.FindAnyObjectByType<DroneEncounter>();
        string details = $"Player position={encounter.Player.position:F2}\n" + string.Join("\n", drones.Select(drone =>
            $"{drone.name} position={drone.transform.position:F2} target={drone.PlannedTarget:F2} remaining={drone.RemainingWaypoints} alerts={drone.AlertCount} status={drone.Status}"));
        Directory.CreateDirectory("Temp/IntegrationChecks");
        File.WriteAllText("Temp/IntegrationChecks/drone-positions.txt", details);
        File.WriteAllText("Temp/IntegrationChecks/play-result.txt",result);
        Debug.Log(result);SessionState.SetBool(Running,false);EditorApplication.update-=Tick;
        bool keepWatching = (SessionState.GetBool(Watching, false) || SessionState.GetBool(Interactive, false)) && result.StartsWith("PASS:");
        SessionState.SetBool(Watching, false);
        SessionState.SetBool(Walking, false);
        SessionState.SetBool(Interactive, false);
        if (keepWatching) EditorApplication.ExecuteMenuItem("Window/General/Game");
        if (!keepWatching) EditorApplication.ExitPlaymode();
    }
}
