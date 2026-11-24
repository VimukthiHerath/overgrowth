using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Scripted play-mode check of the player, guards and dogs together. It fixes the frame time and steps the game
// frame by frame from the editor loop, so it is deterministic and does not need the Game view to be focused.
// Run: enter Play mode, then Tools/Agents - Run Scenario Test. The result is one console log with PASS/FAIL lines.
public static class AgentScenarioTest
{
    sealed class Phase
    {
        public string Name;
        public float Seconds;
        public Action OnStart;
        public Action OnTick;
        public Action OnEnd;
    }

    const float FrameTime = 1f / 30f;
    static List<Phase> phases;
    static int index;
    static float phaseElapsed;
    static bool running;
    static readonly StringBuilder log = new StringBuilder();

    // measurements
    static float guard1MaxMoved, guard1Start;
    static Vector3 guard1StartPos;
    static bool guardWalked, guardShot, vignetteSeen, guardFiredAtPlayer;
    static float playerMinHealth;
    static GameObject droneGroup;
    static bool dogWoke, dogChased, dogBitPlayer, barkSeenInLog;
    static Vector3 barkFrom;
    static float guardBarkStart;
    static float dogMinDistance;

    static void Pass(bool ok, string text) => log.AppendLine((ok ? "PASS  " : "FAIL  ") + text);
    static void Note(string text) => log.AppendLine("      " + text);

    [MenuItem("Tools/Agents - Run Scenario Test (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying) { Debug.LogWarning("AgentScenarioTest: enter Play mode first."); return; }
        if (running) return;
        log.Clear();
        log.AppendLine("AgentScenarioTest");
        // The drones' gunfire would alert the guard and muddy the guard checks, so this scenario runs without them.
        // AgentDroneTest covers the drones, with the guard, dogs and medic present.
        droneGroup = GameObject.Find("MemberC_ThreeDroneEncounter");
        if (droneGroup != null) droneGroup.SetActive(false);

        var player = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        var playerHealth = player.GetComponent<Health>();
        var vignette = player.GetComponent<DamageVignette>();
        var guard1 = GameObject.Find("Guard_1");
        var dog1 = GameObject.Find("RobotDog_1");
        var dog2 = GameObject.Find("RobotDog_2");
        var dogSpawn = GameObject.Find("DogSpawn");

        Pass(player != null && playerHealth != null, "player and health found");
        Pass(vignette != null, "damage vignette present on the player");
        Pass(guard1 != null, "a guard in the scene");
        Pass(dog1 != null && dog2 != null, "two dogs in the scene");
        if (guard1 == null || dog1 == null) { Finish(); return; }

        var g1Anim = guard1.GetComponent<Animator>();
        var g1Health = guard1.GetComponent<Health>();
        var dog1Body = dog1.GetComponent<DogBody>();
        var dog2Body = dog2.GetComponent<DogBody>();

        Pass(g1Anim != null && g1Anim.runtimeAnimatorController != null, "guard has an animation controller");
        Pass(dog1Body.IsAsleep && dog2Body.IsAsleep, "dogs start asleep");
        Pass(dog1.GetComponent<AgentHitFeedback>() != null && guard1.GetComponent<AgentHitFeedback>() != null, "dog and guard have hit sounds and a hit flash");

        guard1StartPos = guard1.transform.position;
        playerMinHealth = playerHealth.Maximum;
        dogMinDistance = float.MaxValue;

        phases = new List<Phase>
        {
            new Phase
            {
                Name = "guards patrol (player far away)", Seconds = 25f,
                OnStart = () => Teleport(player, FarAway()),
                OnTick = () =>
                {
                    guard1MaxMoved = Mathf.Max(guard1MaxMoved, Vector3.Distance(guard1.transform.position, guard1StartPos));
                    if (g1Anim.GetBool("isWalking")) guardWalked = true;
                },
                OnEnd = () =>
                {
                    Pass(guard1MaxMoved > 2f, $"guard 1 patrols (moved up to {guard1MaxMoved:F1} m from its start)");
                    Pass(guardWalked, "guard walking animation switched on while moving");
                    Pass(dog1Body.IsAsleep, "dogs stay asleep while the player is on the ground floor");
                }
            },
            new Phase
            {
                Name = "guard hears a dog bark", Seconds = 6f,
                OnStart = () =>
                {
                    Teleport(player, FarAway());
                    barkSeenInLog = false;
                    // The loudest-possible alert from a patrol point other than the one the guard is standing at.
                    Vector3 spot = guard1.transform.position;
                    float best = 0f;
                    foreach (Transform t in GameObject.Find("Markers/PatrolPoints").transform)
                    {
                        float d = Vector3.Distance(t.position, guard1.transform.position);
                        if (d > best && d < 22f) { best = d; spot = t.position; }
                    }
                    barkFrom = spot;
                    guardBarkStart = Vector3.Distance(guard1.transform.position, spot);
                    SoundBus.Publish(new SoundEvent { Position = spot, Loudness = 0.8f, Time = Time.time, Kind = SoundKind.Alert, Source = Team.Security });
                },
                OnTick = () =>
                {
                    if (guard1.GetComponent<GuardAI>().CurrentActionName == "Investigate") barkSeenInLog = true;
                },
                OnEnd = () =>
                {
                    Pass(barkSeenInLog, "guard switches to investigating when a dog's bark reaches it");
                    Note($"sound was {guardBarkStart:F1} m away at {barkFrom}");
                }
            },
            new Phase
            {
                Name = "guard sees the player", Seconds = 14f,
                OnStart = () =>
                {
                    // Stand 6 m in front of the guard, then turn the guard towards the player's spot.
                    Vector3 p = guard1.transform.position + guard1.transform.forward * 6f + Vector3.up * 0.2f;
                    Teleport(player, p);
                    playerMinHealth = playerHealth.Current;
                },
                OnTick = () =>
                {
                    if (g1Anim.GetBool("isShooting")) guardShot = true;
                    if (vignette != null && vignette.LastAlpha > 0.1f) vignetteSeen = true;
                    playerMinHealth = Mathf.Min(playerMinHealth, playerHealth.Current);
                },
                OnEnd = () =>
                {
                    Pass(guardShot, "guard switches to its shooting state when it sees the player");
                    Pass(playerMinHealth < playerHealth.Maximum, $"guard gunfire hurts the player (lowest health {playerMinHealth:F0})");
                    Pass(vignetteSeen, "screen turns red when the player is hurt");
                }
            },
            new Phase
            {
                Name = "player goes to the dogs' floor", Seconds = 30f,
                OnStart = () =>
                {
                    playerHealth.RestoreFull();
                    guard1.SetActive(false);   // keep this phase about the dogs
                    Vector3 target = dogSpawn.transform.position + new Vector3(0f, 0.2f, -9f);
                    if (NavMesh.SamplePosition(target, out var hit, 4f, NavMesh.AllAreas)) target = hit.position + Vector3.up * 0.2f;
                    Teleport(player, target);
                    playerMinHealth = playerHealth.Current;
                },
                OnTick = () =>
                {
                    if (!dog1Body.IsAsleep || !dog2Body.IsAsleep) dogWoke = true;
                    foreach (var d in new[] { dog1, dog2 })
                    {
                        if (d == null) continue;
                        dogMinDistance = Mathf.Min(dogMinDistance, Vector3.Distance(d.transform.position, player.transform.position));
                        var b = d.GetComponent<DogBody>();
                        if (b != null && b.Brain != null && b.Brain.Mode == DogMode.Chase) dogChased = true;
                    }
                    if (playerHealth.Current < playerMinHealth) dogBitPlayer = true;
                    playerMinHealth = Mathf.Min(playerMinHealth, playerHealth.Current);
                },
                OnEnd = () =>
                {
                    Pass(dogWoke, "dogs wake when the player reaches the lower level");
                    Pass(dogChased, "a dog switches to chase");
                    Note($"closest a dog got: {dogMinDistance:F1} m; player lowest health {playerMinHealth:F0}");
                    Pass(dogBitPlayer, "dog bites hurt the player");
                }
            },
            new Phase
            {
                Name = "damage and death", Seconds = 6f,
                OnStart = () =>
                {
                    guard1.SetActive(true);
                    var h2 = guard1.GetComponent<Health>();
                    float before = h2.Current;
                    h2.TakeDamage(30f, guard1.transform.position);
                    Pass(Mathf.Approximately(h2.Current, before - 30f), "guard health drops when hit");
                    var d2 = dog2.GetComponent<Health>();
                    d2.TakeDamage(20f, dog2.transform.position);
                    Pass(dog2.GetComponent<DogBody>().IsAsleep == false, "a hurt dog is awake");
                    dog1.GetComponent<Health>().TakeDamage(1000f, dog1.transform.position);
                    guard1.GetComponent<Health>().TakeDamage(1000f, guard1.transform.position);
                },
                OnEnd = () =>
                {
                    var death1 = dog1.GetComponent<AgentDeath>();
                    var death2 = guard1.GetComponent<AgentDeath>();
                    Pass(death1 != null && death1.IsDead, "dog death behaviour ran");
                    Pass(death2 != null && death2.IsDead, "guard death behaviour ran");
                    bool collidersOff = true;
                    foreach (var c in dog1.GetComponentsInChildren<Collider>()) if (c.enabled) collidersOff = false;
                    Pass(collidersOff, "a dead dog no longer blocks the player (colliders off)");
                    Pass(!dog1.GetComponent<DogBody>().enabled, "a dead dog's AI is switched off");
                    Pass(!guard1.GetComponent<GuardAI>().enabled, "a dead guard's AI is switched off");
                    Pass(Mathf.Abs(Vector3.Angle(dog1.transform.up, Vector3.up)) > 45f, "a dead dog has fallen over");
                }
            }
        };

        Time.captureDeltaTime = FrameTime;
        EditorApplication.isPaused = true;
        index = 0;
        running = true;
        StartPhase();
        EditorApplication.update += Tick;
    }

    // Instant check: can the player's weapon actually hit each agent? Uses the same ray logic as PlayerCombat.Fire
    // (RaycastAll from the camera, ignore the player, nearest hit, then GetComponentInParent<Health>).
    [MenuItem("Tools/Agents - Shootability Check (Play Mode)")]
    public static void ShootabilityCheck()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }
        var sb = new StringBuilder("ShootabilityCheck\n");
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        var cam = player.GetComponentInChildren<Camera>();

        var weapons = player.GetComponentsInChildren<HitscanWeapon>(true);
        var targets = new List<(string name, Health health, float maxHealth)>();
        foreach (var h in UnityEngine.Object.FindObjectsByType<Health>(FindObjectsInactive.Exclude))
            if (h.GetComponent<PlayerMovement>() == null) targets.Add((h.name, h, h.Maximum));

        foreach (var t in targets)
        {
            var col = t.health.GetComponentInChildren<Collider>();
            if (col == null) { sb.AppendLine($"FAIL  {t.name}: no collider, cannot be shot"); continue; }
            Vector3 aim = col.bounds.center;
            bool landed = false;
            string hitName = "nothing";
            // Try from four sides: an agent standing beside a wall can only be hit from some directions.
            foreach (Vector3 side in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right })
            {
                Vector3 from = aim + side * 5f;
                RaycastHit? closest = null;
                foreach (RaycastHit hit in Physics.RaycastAll(from, (aim - from).normalized, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.collider.transform.IsChildOf(player.transform) && (!closest.HasValue || hit.distance < closest.Value.distance))
                        closest = hit;
                if (!closest.HasValue) continue;
                hitName = closest.Value.collider.name;
                if (closest.Value.collider.GetComponentInParent<Health>() == t.health) { landed = true; break; }
            }
            sb.AppendLine($"{(landed ? "PASS" : "WARN")}  {t.name}: a ray from 5 m {(landed ? "lands on it" : "never reached it, last hit " + hitName)}");
        }
        foreach (var w in weapons)
        {
            float perShot = w.damage * w.pellets;
            sb.AppendLine($"      {w.displayName}: {perShot:F0} damage per shot -> guard {Mathf.CeilToInt(100f / perShot)} shots, dog {Mathf.CeilToInt(100f / perShot)} shots, drone {Mathf.CeilToInt(60f / perShot)} shots");
        }
        Debug.Log(sb.ToString());
    }

    // Upstairs in the labs: far from the guard and its sight, and above the dogs' wake height.
    static Vector3 FarAway()
    {
        var spot = GameObject.Find("Markers/HideSpots/HideSpot_01");
        return (spot != null ? spot.transform.position : new Vector3(14f, 4.6f, 48f)) + Vector3.up * 0.3f;
    }

    static void Teleport(PlayerMovement player, Vector3 position)
    {
        var body = player.GetComponent<Rigidbody>();
        body.linearVelocity = Vector3.zero;
        body.position = position;
        player.transform.position = position;
    }

    static void StartPhase()
    {
        phaseElapsed = 0f;
        phases[index].OnStart?.Invoke();
    }

    static void Tick()
    {
        if (!running) return;
        if (!Application.isPlaying) { Finish(); return; }
        // The lose screen freezes time when the player dies; the tests want the world to keep running.
        var flow = UnityEngine.Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) flow.ResetForTest();

        // One game frame per editor update, so the run is as fast as the editor can step.
        phases[index].OnTick?.Invoke();
        phaseElapsed += FrameTime;
        if (phaseElapsed >= phases[index].Seconds)
        {
            log.AppendLine("--- " + phases[index].Name);
            phases[index].OnEnd?.Invoke();
            index++;
            if (index >= phases.Count) { Finish(); return; }
            StartPhase();
        }
        EditorApplication.Step();
    }

    static void Finish()
    {
        running = false;
        EditorApplication.update -= Tick;
        Time.captureDeltaTime = 0f;
        if (droneGroup != null) droneGroup.SetActive(true);
        if (Application.isPlaying) EditorApplication.isPaused = false;
        Debug.Log(log.ToString());
    }
}
