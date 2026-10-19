using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum ActionType { 
    Chase, 
    Attack, 
    Investigate, 
    Search,
    Patrol 
}

public struct AgentAction
{
    public ActionType Type;
    public Vector3 Target;
    public float Urgency;
    public string Reason;
}

public struct Percept
{
    public bool CanSeePlayer;
    public float TimeSinceSeen;
    public Vector3 LastKnownPlayerPos;
    public Vector3 SelfPosition;
    public bool HasSound;
    public Vector3 SoundPosition;
    public float SoundLoudness;
    public float TimeSinceHeard;
}

[RequireComponent(typeof(NavMeshAgent))]
public class GuardAI : MonoBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    public float turnSpeed = 120f;

    [Header("Perception Settings")]
    public Transform playerTransform;
    public float visionRange = 15f;
    public float visionAngle = 60f;
    public float hearingRange = 25f;

    [Header("Patrol Settings")]
    public List<Transform> patrolPoints = new List<Transform>();
    public float patrolWaitTime = 3f;

    // Internal State
    private NavMeshAgent agent;
    private readonly List<Transform> hideSpots = new List<Transform>();
    private int patrolIndex = 0;
    private AgentAction action;
    private bool reachedTarget = false;

    // Patrol Wait Logic Variables
    private float patrolWaitTimer = 0f;
    private bool isWaitingAtPatrol = false;

    // Perception Data
    private bool canSeePlayer = false;
    private float timeSinceSeen = 999f;
    private Vector3 lastKnownPlayerPos;
    private int lastCheckedSpot = -1;
    private bool hasSound = false;
    private Vector3 soundPosition;
    private float timeSinceHeard = 999f;
    private float soundLoudness = 0f;

    // Fuzzy Constants
    [Header("Fuzzy Constants")]
    public const float T = 6f;
    private const float ArriveDist = 1.5f;


    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;

        action.Type = ActionType.Patrol;
        action.Target = NextPatrolPoint();
        action.Urgency = 15f;
        action.Reason = "Starting Duty to Patrol the Area";

        GameObject hideSpotsParent = GameObject.Find("Markers/HideSpots");
        if (hideSpotsParent != null)
        {
            foreach (Transform hideSpot in hideSpotsParent.GetComponentsInChildren<Transform>())
            {
                if (hideSpot != hideSpotsParent.transform)
                    hideSpots.Add(hideSpot);
            }
        }
        else
        {
            Debug.LogWarning("No 'Markers/HideSpots' parent found in the scene.");
        }

        GameObject CoverSpotsParent = GameObject.Find("Markers/CoverPoints");
        if (CoverSpotsParent != null)
        {
            foreach (Transform coverSpot in CoverSpotsParent.GetComponentsInChildren<Transform>())
            {
                if (coverSpot != CoverSpotsParent.transform)
                    hideSpots.Add(coverSpot);
            }
        }
        else
        {
            Debug.LogWarning("No 'Markers/CoverPoints' parent found in the scene.");
        }
    }

    void OnEnable() { SoundBus.OnSoundEmitted += ReceiveSound; }
    void OnDisable() { SoundBus.OnSoundEmitted -= ReceiveSound; }

    private void ReceiveSound(Vector3 pos, float loudness)
    {
        float dist = Vector3.Distance(transform.position, pos);
        if (dist < hearingRange)
        {
            hasSound = true;
            soundPosition = pos;
            soundLoudness = loudness;
            timeSinceHeard = 0f;
        }

    }

    void FixedUpdate()
    {
        UpdatePerception();

        Percept p = new Percept
        {
            CanSeePlayer = canSeePlayer,
            TimeSinceSeen = timeSinceSeen,
            LastKnownPlayerPos = lastKnownPlayerPos,
            SelfPosition = transform.position,
            HasSound = hasSound,
            SoundPosition = soundPosition,
            SoundLoudness = soundLoudness,
            TimeSinceHeard = timeSinceHeard
        };

        Decide(p);

        ExecuteAction(action);
        timeSinceHeard += Time.deltaTime;
        hasSound = false;
    }

    private void UpdatePerception()
    {
        if (playerTransform == null) return;

        Vector3 dirToPlayer = playerTransform.position - transform.position;
        float dist = dirToPlayer.magnitude;

        if (dist < visionRange && Vector3.Angle(transform.forward, dirToPlayer) < visionAngle)
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up, dirToPlayer.normalized, out hit, dist))
            {
                if (hit.collider.CompareTag("Player"))
                {
                    canSeePlayer = true;
                    timeSinceSeen = 0f;
                    lastKnownPlayerPos = playerTransform.position;
                    lastCheckedSpot = -1;

                    agent.velocity = Vector3.zero;

                    return;
                }
            }
        }

        canSeePlayer = false;
        timeSinceSeen += Time.deltaTime;
    }

    private void Decide(in Percept p)
    {
        if (p.CanSeePlayer)
        {
            action.Type = ActionType.Attack;
            action.Target = p.LastKnownPlayerPos;
            action.Urgency = 100f;
            action.Reason = "Visible: attack";
            return;
        }

        float c = Mathf.Exp(-p.TimeSinceSeen / T);

        float n = 0f;
        if (p.TimeSinceHeard < 999f && p.SoundLoudness > 0f)
        {
            float soundFreshness = Mathf.Exp(-p.TimeSinceHeard / T);
            float distFalloff = Mathf.Clamp01(1f - Vector3.Distance(p.SelfPosition, p.SoundPosition) / hearingRange);
            n = Mathf.Clamp01(p.SoundLoudness * soundFreshness * distFalloff);
        }

        float d = Vector3.Distance(p.SelfPosition, p.LastKnownPlayerPos);

        // Confidence fuzzy sets
        float cLow = Fuzzy.Down(c, 0f, 0.4f);
        float cMed = Fuzzy.Tri(c, 0.2f, 0.5f, 0.8f);
        float cHigh = Fuzzy.Up(c, 0.6f, 1f);

        // Noise fuzzy sets
        float nQuiet = Fuzzy.Down(n, 0f, 0.3f);
        float nAud = Fuzzy.Tri(n, 0.2f, 0.45f, 0.7f);
        float nLoud = Fuzzy.Up(n, 0.55f, 0.85f);

        // Distance fuzzy sets
        float dNear = Fuzzy.Down(d, 5f, 10f);
        float dMid = Fuzzy.Tri(d, 5f, 12f, 20f);
        float dFar = Fuzzy.Up(d, 15f, 25f);

        // Fuzzy rules
        float chase =
            Fuzzy.Or(
                Fuzzy.And(cHigh, dNear),
                Fuzzy.Or(
                    Fuzzy.And(cMed, Fuzzy.And(nLoud, dMid)),
                    Fuzzy.And(cHigh, dMid)
                )
            );

        float investigate =
            Fuzzy.Or(
                Fuzzy.And(cLow, nAud),
                Fuzzy.Or(
                    Fuzzy.And(cMed, dMid),
                    Fuzzy.Or(
                        Fuzzy.And(cHigh, dFar),
                        Fuzzy.And(nLoud, dNear)
                    )
                )
            );

        float search =
            Fuzzy.Or(
                Fuzzy.And(cMed, nAud),
                Fuzzy.Or(
                    Fuzzy.And(cMed, dFar),
                    Fuzzy.And(nAud, dNear)
                )
            );

        float patrol =
            Fuzzy.Or(
                Fuzzy.And(cLow, nQuiet),
                Fuzzy.Or(
                    Fuzzy.And(cLow, dFar),
                    Fuzzy.And(nQuiet, dFar)
                )
            );

        float sum = chase + investigate + search + patrol + 1e-5f;
        float urgency = (chase * 90 + investigate * 60 + search * 40 + patrol * 15) / sum;
        string why = $"c={c:F2} n={n:F2} d={d:F0} | C{chase:F2} I{investigate:F2} S{search:F2} P{patrol:F2} u={urgency:F0}";

        float best = Mathf.Max(chase, investigate, search, patrol);

        float distToPreviousTarget = Vector3.Distance(p.SelfPosition, action.Target);
        reachedTarget = false;
        if (distToPreviousTarget <= ArriveDist)
        {
            reachedTarget = true;
        }

        if (best < 1e-4f)
        {
            if((action.Type == ActionType.Chase || action.Type == ActionType.Investigate) && reachedTarget)
            {
                action.Type = ActionType.Search;
                action.Target = ClosestHideSpot(p);
                action.Reason = "Searching After chasing/Investigating";
                return;
            }

            if (action.Type != ActionType.Patrol && !reachedTarget) return;

            action.Type = ActionType.Patrol;
            action.Target = NextPatrolPoint();
            action.Urgency = 15f;
            action.Reason = "No intel: patrol";
        } 
        else if (chase >= best)
        { 
            action.Type = ActionType.Chase;
            action.Target = playerTransform.position;
            action.Urgency = urgency;
            action.Reason = "Chase " + why;
        }
        else if (investigate >= best)
        {
            action.Type = ActionType.Investigate;
            action.Target = p.SoundPosition;
            action.Urgency = urgency;
            action.Reason = "Investigate " + why;
        }
        else if (search >= best)
        {
            action.Type = ActionType.Search;
            action.Target = ClosestHideSpot(p);
            action.Urgency = urgency;
            action.Reason = "Search " + why;
        }
        else
        {
            if ((action.Type == ActionType.Chase || action.Type == ActionType.Investigate) && reachedTarget)
            {
                action.Type = ActionType.Search;
                action.Target = ClosestHideSpot(p);
                action.Reason = "Searching After chasing/Investigating";
                return;
            }

            if (action.Type != ActionType.Patrol && !reachedTarget) return;

            action.Type = ActionType.Patrol;
            action.Target = NextPatrolPoint();
            action.Urgency = urgency;
            action.Reason = "Patrol " + why;
        };
    }

    private Vector3 ClosestHideSpot(in Percept p)
    {
        if (hideSpots.Count == 0) return transform.position;

        if (lastCheckedSpot >= 0 && Vector3.Distance(transform.position, hideSpots[lastCheckedSpot].position) < ArriveDist)
        {
            lastCheckedSpot = -1;
        }

        if (lastCheckedSpot >= 0)
            return hideSpots[lastCheckedSpot].position;

        int bestIndex = -1;
        float bestDist = float.MaxValue;

        for (int i = 0; i < hideSpots.Count; i++)
        {
            if (hideSpots.Count > 1 && i == lastCheckedSpot) continue;

            float d = Vector3.Distance(hideSpots[i].position, p.LastKnownPlayerPos);
            if (d < bestDist)
            {
                bestDist = d;
                bestIndex = i;
            }
        }

        if (bestIndex == -1) bestIndex = 0;

        lastCheckedSpot = bestIndex;
        return hideSpots[bestIndex].position;
    }

    private Vector3 NextPatrolPoint()
    {
        if (patrolPoints.Count == 0) return transform.position;

        if (Vector3.Distance(transform.position, patrolPoints[patrolIndex].position) < ArriveDist && !isWaitingAtPatrol)
        {
            isWaitingAtPatrol = true;
            patrolWaitTimer = patrolWaitTime;
        }

        return patrolPoints[patrolIndex].position;
    }

    private void ExecuteAction(AgentAction action)
    {

        if (isWaitingAtPatrol)
        {
            patrolWaitTimer -= Time.deltaTime;

            if (patrolWaitTimer <= 0f)
            {
                isWaitingAtPatrol = false;
                patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
                agent.isStopped = false;
            }
        }

        agent.speed = Mathf.Lerp(walkSpeed, runSpeed, action.Urgency / 100f);

        agent.SetDestination(action.Target);

        // Rotate towards movement (skip if we are stopped and waiting)
        if (agent.velocity.sqrMagnitude > 0.1f || canSeePlayer)
        {
            // Rotate towards the direction of movement, if canSeePlayer is true, rotate towards the player instead
            Quaternion lookRotation = Quaternion.LookRotation(agent.velocity.normalized);
            if (canSeePlayer)
            {
                lookRotation = Quaternion.LookRotation(playerTransform.position - transform.position);
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, turnSpeed * Time.deltaTime);
        }

        if (action.Type == ActionType.Attack)
        {
            Debug.Log("Attacking the player!");
        }

        // Debug log to show the waiting status
        string stateInfo = isWaitingAtPatrol ? $" (Waiting: {patrolWaitTimer:F1}s)" : "";
        Debug.Log($"<color=cyan>[{gameObject.name}]</color> {action.Type}{stateInfo} | {action.Reason} | {reachedTarget}");
    }
}