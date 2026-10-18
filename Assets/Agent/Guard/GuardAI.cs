using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum ActionType { MoveTo, Attack, Investigate, Patrol }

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
    private List<Transform> hideSpots = new List<Transform>();
    private List<Vector3> patrolRoute = new List<Vector3>();
    private int currentSpot = -1;
    private int patrolIndex = 0;

    // --- NEW: Patrol Wait Logic Variables ---
    private float patrolWaitTimer = 0f;
    private bool isWaitingAtPatrol = false;

    // Perception Data
    private bool canSeePlayer = false;
    private float timeSinceSeen = 999f;
    private Vector3 lastKnownPlayerPos;
    private bool hasSound = false;
    private Vector3 soundPosition;
    private float soundLoudness = 0f;

    // Fuzzy Constants
    private const float T = 6f, SearchRadius = 30f, ArriveDist = 1.5f;

    // Anti-Oscillation
    private ActionType lastActionType = ActionType.Patrol;
    private float actionCooldown = 0f;
    private const float MIN_ACTION_TIME = 1.5f;
    private Vector3 lastTarget = Vector3.zero;

    public static class SquadMemory
    {
        public static readonly HashSet<int> CheckedSpots = new HashSet<int>();
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;

        foreach (Transform pt in patrolPoints)
            patrolRoute.Add(pt.position);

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
    }

    // Uncomment if you add SoundBus later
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
        }
    }

    void Update()
    {
        UpdatePerception();

        if (actionCooldown > 0) actionCooldown -= Time.deltaTime;

        Percept p = new Percept
        {
            CanSeePlayer = canSeePlayer,
            TimeSinceSeen = timeSinceSeen,
            LastKnownPlayerPos = lastKnownPlayerPos,
            SelfPosition = transform.position,
            HasSound = hasSound,
            SoundPosition = soundPosition,
            SoundLoudness = soundLoudness
        };

        AgentAction action = Decide(p);

        // Anti-Oscillation override
        if (action.Type != lastActionType)
        {
            if (actionCooldown <= 0f || action.Type == ActionType.Attack)
            {
                lastActionType = action.Type;
                actionCooldown = MIN_ACTION_TIME;
            }
            else
            {
                action.Type = lastActionType;
            }
        }

        // --- NEW: If the guard is waiting at a patrol point, force it to stop moving ---
        if (isWaitingAtPatrol && action.Type == ActionType.Patrol)
        {
            agent.isStopped = true;
            action.Urgency = 0f; // Drop urgency to 0 so speed is 0
        }
        else
        {
            agent.isStopped = false;
        }

        ExecuteAction(action);

        hasSound = false;
        soundLoudness = 0f;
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

                    SquadMemory.CheckedSpots.Clear();
                    currentSpot = -1;
                    return;
                }
            }
        }

        canSeePlayer = false;
        timeSinceSeen += Time.deltaTime;
    }

    private AgentAction Decide(in Percept p)
    {
        if (p.CanSeePlayer)
        {
            return new AgentAction { 
                Type = ActionType.Attack, 
                Target = p.LastKnownPlayerPos, 
                Urgency = 100f, 
                Reason = "Visible: attack" 
            };
        }

        float c = Mathf.Exp(-p.TimeSinceSeen / T);
        float n = 0f;
        if (p.HasSound)
            n = Mathf.Clamp01(p.SoundLoudness * (1f - Vector3.Distance(p.SelfPosition, p.SoundPosition) / hearingRange));

        float d = Vector3.Distance(p.SelfPosition, p.LastKnownPlayerPos);

        float cLow = Fuzzy.Down(c, 0f, 0.4f), cMed = Fuzzy.Tri(c, 0.2f, 0.5f, 0.8f), cHigh = Fuzzy.Up(c, 0.6f, 1f);
        float nQuiet = Fuzzy.Down(n, 0f, 0.3f), nAud = Fuzzy.Tri(n, 0.2f, 0.45f, 0.7f), nLoud = Fuzzy.Up(n, 0.55f, 0.85f);
        float dNear = Fuzzy.Down(d, 5f, 10f), dMid = Fuzzy.Tri(d, 5f, 12f, 20f), dFar = Fuzzy.Up(d, 15f, 25f);

        float chase = Fuzzy.Or(cHigh, Fuzzy.And(cMed, nQuiet));
        float investigate = Fuzzy.Or(nLoud, Fuzzy.Or(Fuzzy.And(cMed, nAud), Fuzzy.And(cLow, nAud)));
        float search = Fuzzy.And(Fuzzy.And(cLow, nQuiet), Fuzzy.Or(dNear, dMid));
        float patrol = Fuzzy.And(Fuzzy.And(cLow, nQuiet), dFar);

        if (p.TimeSinceSeen > 999f && n < 0.3f) patrol = 1f;

        float sum = chase + investigate + search + patrol + 1e-5f;
        float urgency = (chase * 90 + investigate * 60 + search * 40 + patrol * 15) / sum;
        string why = $"c={c:F2} n={n:F2} d={d:F0} | C{chase:F2} I{investigate:F2} S{search:F2} P{patrol:F2} u={urgency:F0}";

        float best = Mathf.Max(Mathf.Max(chase, investigate), Mathf.Max(search, patrol));

        if (best == investigate && p.HasSound)
            return new AgentAction { 
                Type = ActionType.Investigate, 
                Target = p.SoundPosition, 
                Urgency = urgency, 
                Reason = "Investigate " + why 
            };

        if (best == chase)
            return new AgentAction { 
                Type = ActionType.MoveTo, 
                Target = p.LastKnownPlayerPos, 
                Urgency = urgency, 
                Reason = "Chase " + why 
            };

        if (best == search)
            return new AgentAction { 
                Type = ActionType.MoveTo, 
                Target = NextHideSpot(p), 
                Urgency = urgency, 
                Reason = "Search " + why 
            };

        return new AgentAction { 
            Type = ActionType.Patrol, 
            Target = NextPatrolPoint(p), 
            Urgency = urgency, 
            Reason = "Patrol " + why 
        };
    }

    private Vector3 NextHideSpot(in Percept p)
    {
        var done = SquadMemory.CheckedSpots;
        if (hideSpots.Count == 0) return p.SelfPosition;

        if (currentSpot >= 0 && Vector3.Distance(p.SelfPosition, hideSpots[currentSpot].position) < ArriveDist)
        {
            done.Add(currentSpot);
            currentSpot = -1;
        }

        if (currentSpot >= 0 && !done.Contains(currentSpot))
            return hideSpots[currentSpot].position;

        if (done.Count >= hideSpots.Count) done.Clear();

        float bestU = float.MinValue;
        int bestIndex = -1;

        for (int i = 0; i < hideSpots.Count; i++)
        {
            if (done.Contains(i)) continue;

            float distToPlayer = Vector3.Distance(hideSpots[i].position, p.LastKnownPlayerPos);
            if (distToPlayer > SearchRadius) continue;

            float u = 0.5f * (1f - distToPlayer / SearchRadius)
                    + 0.2f * (1f - Vector3.Distance(hideSpots[i].position, p.SelfPosition) / SearchRadius);

            if (u > bestU)
            {
                bestU = u;
                bestIndex = i;
            }
        }

        if (bestIndex == -1)
        {
            for (int i = 0; i < hideSpots.Count; i++)
            {
                if (!done.Contains(i))
                {
                    bestIndex = i;
                    break;
                }
            }
        }

        if (bestIndex == -1) bestIndex = 0;

        currentSpot = bestIndex;
        return hideSpots[currentSpot].position;
    }

    private Vector3 NextPatrolPoint(in Percept p)
    {
        if (patrolRoute.Count == 0) return p.SelfPosition;

        if (Vector3.Distance(p.SelfPosition, patrolRoute[patrolIndex]) < ArriveDist)
        {
            if (!isWaitingAtPatrol)
            {
                isWaitingAtPatrol = true;
                patrolWaitTimer = patrolWaitTime;
            }
            else
            {
                // We are already waiting. Tick the timer down.
                patrolWaitTimer -= Time.deltaTime;

                // If the timer hits zero, move to the next point
                if (patrolWaitTimer <= 0f)
                {
                    isWaitingAtPatrol = false;
                    patrolIndex = (patrolIndex + 1) % patrolRoute.Count;
                }
            }
        }

        return patrolRoute[patrolIndex];
    }

    private void ExecuteAction(AgentAction action)
    {
        // If we are waiting, force speed to 0
        if (isWaitingAtPatrol && action.Type == ActionType.Patrol)
        {
            agent.speed = 0f;
        }
        else
        {
            agent.speed = Mathf.Lerp(walkSpeed, runSpeed, action.Urgency / 100f);
        }

        // Only recalculate path if the target moved, or it's a new action
        if (Vector3.Distance(action.Target, lastTarget) > 0.5f || action.Type != lastActionType)
        {
            agent.SetDestination(action.Target);
            lastTarget = action.Target;
        }

        // Rotate towards movement (skip if we are stopped and waiting)
        if (agent.velocity.sqrMagnitude > 0.1f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(agent.velocity.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, turnSpeed * Time.deltaTime);
        }

        if (action.Type == ActionType.Attack)
        {
            Debug.Log("Attacking the player!");
        }

        // Debug log to show the waiting status
        string stateInfo = isWaitingAtPatrol ? $" (Waiting: {patrolWaitTimer:F1}s)" : "";
        Debug.Log($"<color=cyan>[{gameObject.name}]</color> {action.Type}{stateInfo} | {action.Reason}");
    }
}