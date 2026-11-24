using System;
using System.Collections.Generic;
using System.Text;
using Overgrowth.Medic;
using UnityEditor;
using UnityEngine;

// Plays the real game for a short scripted run and watches each agent's Animator, so "the animation is wired up" means
// the right animation state was actually reached: dog sleep, wake and run; guard walk; medic walk, run and shoot;
// and the death state of the guard, dog, medic and a drone.
public static class AgentAnimationCheck
{
    const float FrameTime = 1f / 30f;
    static bool running;
    static int frame;
    static readonly StringBuilder log = new StringBuilder();
    static readonly HashSet<string> seen = new HashSet<string>();

    static GameObject guard, dog1, dog2, droneGroup;
    static PlayerMovement player;
    static MedicAgent medic;
    static MedicAnimationDriver medicDriver;
    static DroneAgentPilot drone;
    static Health playerHealth;
    static Vector3 farAway;

    static void Pass(bool ok, string text) => log.AppendLine((ok ? "PASS  " : "FAIL  ") + text);

    static Animator AnimatorOf(Component c) => c != null ? c.GetComponentInChildren<Animator>() : null;
    static Animator AnimatorOf(GameObject g) => g != null ? g.GetComponentInChildren<Animator>() : null;

    static void Watch(string key, Animator a, params string[] states)
    {
        if (a == null || a.runtimeAnimatorController == null) return;
        foreach (string s in states)
            if (a.GetCurrentAnimatorStateInfo(0).IsName(s)) seen.Add(key + ":" + s);
    }

    static bool Saw(string key, string state) => seen.Contains(key + ":" + state);

    static void Teleport(Vector3 p)
    {
        var body = player.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        body.position = p;
        player.transform.position = p;
    }

    [MenuItem("Tools/Agents - Run Animation Check (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying || running) return;
        log.Clear(); seen.Clear();
        log.AppendLine("AgentAnimationCheck");

        player = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        playerHealth = player.GetComponent<Health>();
        guard = GameObject.Find("Guard_1");
        dog1 = GameObject.Find("RobotDog_1");
        dog2 = GameObject.Find("RobotDog_2");
        medic = UnityEngine.Object.FindAnyObjectByType<MedicAgent>();
        medicDriver = medic != null ? medic.GetComponent<MedicAnimationDriver>() : null;
        droneGroup = GameObject.Find("MemberC_ThreeDroneEncounter");
        var encounter = UnityEngine.Object.FindAnyObjectByType<DroneEncounter>();
        if (encounter != null && !encounter.Activated) encounter.Activate();   // drones wake at the atrium now, so wake them for this check
        foreach (var d in UnityEngine.Object.FindObjectsByType<DroneAgentPilot>(FindObjectsInactive.Include))
            if (d.gameObject.activeInHierarchy) { drone = d; break; }

        // A spot the medic can actually walk to, far from the dogs (the lab rooms are behind closed doors).
        var spot = GameObject.Find("Markers/PatrolPoints/PatrolPoint_05");
        farAway = (spot != null ? spot.transform.position : new Vector3(32.5f, 0.1f, 12f)) + Vector3.up * 0.3f;

        Pass(AnimatorOf(guard) != null && AnimatorOf(guard).runtimeAnimatorController != null, "guard has an animator controller");
        Pass(AnimatorOf(dog1) != null && AnimatorOf(dog1).runtimeAnimatorController != null, "dog has an animator controller");
        Pass(medic != null && AnimatorOf(medic) != null && AnimatorOf(medic).runtimeAnimatorController != null, "medic has an animator controller");
        Pass(medicDriver != null, "medic has the animation driver");

        playerHealth.Configure(5000f);
        if (droneGroup != null) droneGroup.SetActive(false);   // keep the drones out of the dog and medic checks
        Teleport(farAway);

        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        frame = 0;
        running = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        var flow = UnityEngine.Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();

        frame++;
        float t = frame * FrameTime;

        Watch("dog1", AnimatorOf(dog1.GetComponent<DogBody>()), "DogSleep", "DogWakeAnim", "DogIdleAnim", "DogWalkAnim", "DogRunAnim", "DogDying");
        Watch("guard", AnimatorOf(guard.GetComponent<GuardAI>()), "GuardWalkingAnim", "GuardDying", "GuardShootingAnim");
        if (medic != null) Watch("medic", AnimatorOf(medic), "Standing Idle", "Walking", "Running", "Shoot", "Dying");
        if (drone != null) Watch("drone", AnimatorOf(drone), "DroneAnim", "DeadDrone");

        // Phase 1 (0-8 s): player upstairs, dogs asleep, guard patrolling, the medic follows.
        if (frame == 240)
        {
            Pass(Saw("dog1", "DogSleep"), "dogs lie in the sleep animation while the player is far away");
            Pass(Saw("guard", "GuardWalkingAnim"), "guard plays its walking animation on patrol");
            Pass(Saw("medic", "Walking") || Saw("medic", "Running"), "medic walks or runs to follow the player");
            if (medic != null)
            {
                var nav = medic.GetComponent<UnityEngine.AI.NavMeshAgent>();
                log.AppendLine($"      medic at {medic.transform.position:F1}, player at {player.transform.position:F1}, action {medic.CurrentAction}, status '{medic.NavigationStatus}', agent enabled {nav.enabled} onNavMesh {nav.isOnNavMesh} velocity {nav.velocity:F2} followTarget {(medic.followTarget != null ? medic.followTarget.name : "none")} playerSupport {medic.playerSupport} medicEnabled {medic.enabled}");
            }
            Pass(!Saw("dog1", "DogWakeAnim"), "dogs do not wake while the player is upstairs");

            // Phase 2: wake the dogs.
            guard.SetActive(false);
            var spawn = GameObject.Find("DogSpawn");
            Vector3 p = spawn.transform.position + new Vector3(0f, 0.2f, -9f);
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position + Vector3.up * 0.2f;
            Teleport(p);
        }

        // Phase 3 (8-20 s): dogs wake, chase and run.
        if (frame == 600)
        {
            Pass(Saw("dog1", "DogWakeAnim"), "dog plays the wake-up animation when the player reaches its floor");
            Pass(Saw("dog1", "DogRunAnim"), "dog plays the run animation while chasing");

            // Phase 4: make the medic fire (the driver sees a new support shot).
            if (medicDriver != null)
                typeof(MedicAnimationDriver).GetField("lastShots", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(medicDriver, -1);
        }

        // Phase 5 (21-23 s): medic shoot seen, then kill everything and check the death states.
        if (frame == 690)
        {
            Pass(Saw("medic", "Shoot"), "medic plays the shoot animation when he fires");
            guard.SetActive(true);
            if (droneGroup != null) droneGroup.SetActive(true);
            dog1.GetComponent<Health>().TakeDamage(5000f, dog1.transform.position);
            guard.GetComponent<Health>().TakeDamage(5000f, guard.transform.position);
            if (medic != null && medic.GetComponent<MedicHealth>() != null) medic.GetComponent<MedicHealth>().Damage(5000f);
        }

        // Give the reactivated drone an actual flight animation update before killing it.
        if (frame == 720 && drone != null && drone.TryGetComponent<Health>(out var droneHealth))
            droneHealth.TakeDamage(5000f, drone.transform.position);

        if (frame == 900)
        {
            Pass(Saw("dog1", "DogDying"), "dog plays its dying animation");
            Pass(Saw("guard", "GuardDying"), "guard plays its dying animation");
            if (medic != null) Pass(Saw("medic", "Dying"), "medic plays his dying animation");
            if (drone != null)
            {
                Pass(Saw("drone", "DroneAnim"), "drone plays its flying state while alive");
                Pass(Saw("drone", "DeadDrone"), "drone plays its dead state");
            }
            else log.AppendLine("      (no active drone in the scene, drone death animation not checked)");
            Pass(dog1.GetComponent<AgentDeath>().IsDead && guard.GetComponent<AgentDeath>().IsDead, "dog and guard death behaviour ran");
            var dogAnimator = AnimatorOf(dog1);
            Pass(dogAnimator != null && dogAnimator.speed == 0f, "the dog's dying animation holds its last pose instead of looping");
            if (drone != null)
            {
                float lowest = float.MaxValue;
                foreach (var r in drone.GetComponentsInChildren<Renderer>()) if (r.enabled) lowest = Mathf.Min(lowest, r.bounds.min.y);
                if (Physics.Raycast(new Vector3(drone.transform.position.x, lowest + 0.3f, drone.transform.position.z), Vector3.down, out var floorHit, 3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float gap = lowest - floorHit.point.y;
                    Pass(gap > -0.06f && gap < 0.2f, $"the dead drone rests on the floor, not sunk into it (gap {gap:F2} m)");
                }
                else log.AppendLine("      (no floor found under the dead drone)");
            }
            // A dog with a death animation must not also be tipped over by the fallback.
            Pass(Vector3.Angle(dog1.transform.up, Vector3.up) < 30f, "dog did not topple over on top of its animation");
            Finish();
            return;
        }

        EditorApplication.Step();
    }

    static void Finish()
    {
        running = false;
        EditorApplication.update -= Tick;
        Time.captureDeltaTime = 0f;
        if (playerHealth != null) playerHealth.Configure(100f);
        if (Application.isPlaying) EditorApplication.isPaused = false;
        Debug.Log(log.ToString());
    }
}
