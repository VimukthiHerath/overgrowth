using System.Collections.Generic;
using UnityEngine;

public enum GuardActionType { 
    Chase, 
    Attack, 
    Investigate, 
    Search,
    Patrol 
}

public struct GuardAgentAction
{
    public GuardActionType Type;
    public Vector3 Target;
    public float Urgency;
    public string Reason;
}

public struct GuardPercept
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

public class GuardAI : MonoBehaviour
{
    [Header("Movement Settings")]
    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    public float turnSpeed = 120f;
    [SerializeField, Min(0f)] private float walkStartDuration = 0.25f;
    [SerializeField, Min(0.1f)] private float attackRange = 3f;
    [SerializeField] private NavGrid navGrid;
    [SerializeField, Min(0.1f)] private float replanInterval = 0.5f;

    [Header("Perception Settings")]
    public Transform playerTransform;
    public float visionRange = 15f;
    public float visionAngle = 60f;
    public float hearingRange = 25f;

    [Header("Patrol Settings")]
    public List<Transform> patrolPoints = new List<Transform>();
    public float patrolWaitTime = 3f;

    // Internal State
    private readonly List<Transform> hideSpots = new List<Transform>();
    private readonly List<Vector3> path = new List<Vector3>();
    private int pathIndex;
    private float replanTimer;
    private Vector3 plannedTarget;
    private int patrolIndex = 0;
    private GuardAgentAction action;

    [Header("Debug")]
    [Tooltip("Per-frame state logging floods the console and slows the editor. Turn on only when debugging.")]
    [SerializeField] private bool verboseLogs = false;
    public string CurrentActionName => action.Type.ToString();
    private readonly bool reachedTarget = false;

    //Animation
    private Animator animator;
    private static readonly int isWalking = Animator.StringToHash("isWalking");
    private static readonly int isRunning = Animator.StringToHash("isRunning");
    private static readonly int hasPistol = Animator.StringToHash("hasPistol");
    private static readonly int isShooting = Animator.StringToHash("isShooting");
    private static readonly int isLookingAround = Animator.StringToHash("isLookingAround");


    // Patrol Wait Logic Variables
    private float patrolWaitTimer = 0f;
    private bool isWaitingAtPatrol = false;
    private bool wasMoving = false;
    private float walkStartTimer = 0f;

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
    public float T = 6f;
    private float ArriveDist = 1.5f;


    void Start()
    {
        if (navGrid == null)
            navGrid = FindFirstObjectByType<NavGrid>();

        if (navGrid != null)
            navGrid.Rebuild();

        animator = GetComponent<Animator>();

        animator.SetBool(isWalking, false);
        animator.SetBool(isRunning, false);
        animator.SetBool(hasPistol, false);
        
        action.Type = GuardActionType.Patrol;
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

    void OnEnable() { SoundBusWithPosition.OnSoundEmitted += ReceiveSound; }
    void OnDisable() { SoundBusWithPosition.OnSoundEmitted -= ReceiveSound; }

    private void ReceiveSound(Vector3 pos, float loudness)
    {
        float dist = Vector3.Distance(transform.position, pos);
        if (Mathf.Abs(pos.y - transform.position.y) > 2.5f) return;   // a sound on another floor is not a place this guard can walk to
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

        GuardPercept p = new GuardPercept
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

                    return;
                }
            }
        }

        canSeePlayer = false;
        timeSinceSeen += Time.deltaTime;
    }

    private void Decide(in GuardPercept p)
    {
        if (p.CanSeePlayer)
        {
            action.Type = GuardActionType.Attack;
            action.Target = p.LastKnownPlayerPos;
            action.Urgency = 100f;
            action.Reason = "Visible: attack";
            return;
        }

        float c = Mathf.Exp(-p.TimeSinceSeen / T);

        float d = Vector3.Distance(p.SelfPosition, p.LastKnownPlayerPos);
        float dNorm = Mathf.Clamp01(d / visionRange);

        float soundDist = p.TimeSinceHeard < 999f && p.SoundLoudness > 0f ? Vector3.Distance(p.SelfPosition, p.SoundPosition) : float.MaxValue;
        float sNorm = Mathf.Clamp01(soundDist / hearingRange);
        float freshness = Mathf.Exp(-p.TimeSinceHeard / T);
        float intensity = Mathf.Clamp01(p.SoundLoudness * freshness);

        // Confidence sets
        float cLow = Fuzzy.Trap(c, 0.00f, 0.00f, 0.25f, 0.45f);
        float cMed = Fuzzy.Trap(c, 0.20f, 0.40f, 0.65f, 0.85f);
        float cHigh = Fuzzy.Trap(c, 0.60f, 0.85f, 1.00f, 1.00f);

        // Player distance sets
        float dNear = Fuzzy.Trap(dNorm, 0.00f, 0.00f, 0.30f, 0.50f);
        float dMid = Fuzzy.Trap(dNorm, 0.20f, 0.35f, 0.60f, 0.85f);
        float dFar = Fuzzy.Trap(dNorm, 0.65f, 0.90f, 1.00f, 1.00f);

        // Sound distance sets
        float sNear = Fuzzy.Trap(sNorm, 0.00f, 0.00f, 0.25f, 0.45f);
        float sMid = Fuzzy.Trap(sNorm, 0.15f, 0.30f, 0.60f, 0.85f);
        float sFar = Fuzzy.Trap(sNorm, 0.70f, 0.95f, 1.00f, 1.00f);

        // Sound intensity sets
        float nQuiet = Fuzzy.Trap(intensity, 0.00f, 0.00f, 0.20f, 0.40f);
        float nAud = Fuzzy.Trap(intensity, 0.15f, 0.30f, 0.55f, 0.75f);
        float nLoud = Fuzzy.Trap(intensity, 0.55f, 0.80f, 1.00f, 1.00f);

        // CHASE: "Confident AND close or heard a loud sound near AND the player is mid-range"
        float chase =
            Fuzzy.Or(
                Fuzzy.And(cHigh, dNear),
                Fuzzy.Or(
                    Fuzzy.And(cMed, Fuzzy.And(nLoud, sNear)),
                    Fuzzy.And(cHigh, Fuzzy.Or(dMid, dFar))
                )
            );

        // INVESTIGATE: "audible sound nearby"
        float investigate =
            Fuzzy.Or(
                Fuzzy.And(nAud, sNear),
                Fuzzy.Or(
                    Fuzzy.And(nLoud, Fuzzy.Or(sNear, sMid)),
                    Fuzzy.And(sMid, Fuzzy.Or(nAud, nLoud))
                )
            );

        // SEARCH: "low confidence + audible sound" or "audible + mid distance"
        float search =
            Fuzzy.Or(
                Fuzzy.And(cMed, dFar),
                Fuzzy.Or(
                    Fuzzy.And(cHigh, dFar),
                    Fuzzy.And(cMed, dMid)
                )
            );

        // PATROL: "nothing heard AND nothing seen" or "far away and quiet"
        float patrol =
            Fuzzy.Or(
                Fuzzy.And(cLow, nQuiet),
                Fuzzy.Or(
                    Fuzzy.And(cLow, dFar),
                    Fuzzy.And(nQuiet, sFar)
                )
            );

        float sum = chase + investigate + search + patrol + 1e-5f;
        float urgency = (chase * 90 + search * 60 + investigate * 40 + patrol * 15) / sum;

        string why = $"c={c:F2} dN={dNorm:F2} sN={sNorm:F2} i={intensity:F2} | " +
                     $"C{chase:F2} I{investigate:F2} S{search:F2} P{patrol:F2} u={urgency:F0}";

        float best = Mathf.Max(chase, investigate, search, patrol);

        float distToPreviousTarget = Vector3.Distance(p.SelfPosition, action.Target);
        bool reachedTarget = distToPreviousTarget <= ArriveDist;

        if (best < 1e-4f)
        {
            if ((action.Type == GuardActionType.Chase || action.Type == GuardActionType.Investigate) && reachedTarget)
            {
                action.Type = GuardActionType.Search;
                action.Target = lastKnownPlayerPos;
                action.Urgency = 40f;
                action.Reason = "Search after Chase/Investigate (no intel)";
                return;
            }

            if (action.Type != GuardActionType.Patrol && !reachedTarget) return;
            else if ( action.Type != GuardActionType.Patrol && reachedTarget)
            {
                action.Type = GuardActionType.Chase;
                action.Target = lastKnownPlayerPos;
                action.Urgency = 40f;
                action.Reason = "Search after Chase/Investigate (no intel)";
                return;
            }

            action.Type = GuardActionType.Patrol;
            action.Target = NextPatrolPoint();
            action.Urgency = 15f;
            action.Reason = "No intel: patrol";
            return;
        }

        if (chase >= best)
        {
            action.Type = GuardActionType.Chase;
            action.Target = playerTransform.position;
            action.Urgency = urgency;
            action.Reason = "Chase " + why;
        }
        else if (investigate >= best)
        {
            action.Type = GuardActionType.Investigate;
            action.Target = p.SoundPosition;
            action.Urgency = urgency;
            action.Reason = "Investigate " + why;
        }
        else if (search >= best)
        {
            action.Type = GuardActionType.Search;
            action.Target = ClosestHideSpot(p);
            action.Urgency = urgency;
            action.Reason = "Search " + why;
        }
        else
        {
            if ((action.Type == GuardActionType.Chase || action.Type == GuardActionType.Investigate) && reachedTarget)
            {
                action.Type = GuardActionType.Search;
                action.Target = ClosestHideSpot(p);
                action.Reason = "Searching After chasing/Investigating";
                return;
            }

            if (action.Type != GuardActionType.Patrol && !reachedTarget) return;

            action.Type = GuardActionType.Patrol;
            action.Target = NextPatrolPoint();
            action.Urgency = urgency;
            action.Reason = "Patrol " + why;
        }
    }

    private Vector3 ClosestHideSpot(in GuardPercept p)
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

    private void ExecuteAction(GuardAgentAction action)
    {
        if (isWaitingAtPatrol)
        {
            animator.SetBool(isWalking, false);
            animator.SetBool(isRunning, false);
            animator.SetBool(isShooting, false);
            animator.SetBool(isLookingAround, false);
            wasMoving = false;
            walkStartTimer = 0f;
            patrolWaitTimer -= Time.deltaTime;

            if (patrolWaitTimer <= 0f)
            {
                isWaitingAtPatrol = false;
                if (patrolPoints.Count > 0)
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Count;
            }
            return;
        }

        float speed = Mathf.Lerp(walkSpeed, runSpeed, action.Urgency / 100f);

        replanTimer -= Time.deltaTime;
        if (replanTimer <= 0f || Vector3.Distance(plannedTarget, action.Target) > ArriveDist)
        {
            ReplanAStar(action.Target);
            replanTimer = replanInterval;
        }

        if (action.Type == GuardActionType.Attack)
        {
            float distanceToPlayer = playerTransform != null
                ? Vector3.Distance(transform.position, playerTransform.position)
                : 0f;
            bool shouldMove = playerTransform != null && distanceToPlayer > attackRange;
            bool moving = shouldMove && FollowAStarPath(speed);

            if (moving)
            {
                if (!wasMoving)
                    walkStartTimer = walkStartDuration;

                walkStartTimer = Mathf.Max(0f, walkStartTimer - Time.deltaTime);
                bool running = action.Urgency > 50f && walkStartTimer <= 0f;
                animator.SetBool(isWalking, !running);
                animator.SetBool(isRunning, running);
                animator.SetBool(isShooting, false);
                animator.SetBool(isLookingAround, false);
            }
            else
            {
                animator.SetBool(isRunning, false);
                animator.SetBool(isWalking, false);
                animator.SetBool(isShooting, true);
                animator.SetBool(isLookingAround, false);
                walkStartTimer = 0f;
            }

            if (playerTransform != null)
            {
                Vector3 direction = playerTransform.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                {
                    Quaternion lookRotation = Quaternion.LookRotation(direction);
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation, lookRotation, turnSpeed * Time.deltaTime);
                }
            }
            wasMoving = moving;
            if (verboseLogs) Debug.Log("Attacking the player!");
        }
        else
        {
            animator.SetBool(isShooting, false);
            bool moving = FollowAStarPath(speed);

            if (moving && !wasMoving)
                walkStartTimer = walkStartDuration;
            else if (!moving)
                walkStartTimer = 0f;

            walkStartTimer = Mathf.Max(0f, walkStartTimer - (moving ? Time.deltaTime : 0f));
            bool running = moving && action.Urgency > 50f && walkStartTimer <= 0f;
            animator.SetBool(isWalking, moving && !running);
            animator.SetBool(isRunning, running);
            wasMoving = moving;
        }

        // Debug log to show the waiting status
        string stateInfo = isWaitingAtPatrol ? $" (Waiting: {patrolWaitTimer:F1}s)" : "";
        if (verboseLogs) Debug.Log($"<color=cyan>[{gameObject.name}]</color> {action.Type}{stateInfo} | {action.Reason} | {reachedTarget}");
    }

    private void ReplanAStar(Vector3 destination)
    {
        plannedTarget = destination;
        path.Clear();
        pathIndex = 0;

        if (navGrid == null)
        {
            path.Add(destination);
            return;
        }

        if (!navGrid.IsBuilt)
            navGrid.Rebuild();

        Vector2Int startCell = NearestWalkableCell(navGrid.ToCell(transform.position));
        Vector2Int goalCell = NearestWalkableCell(navGrid.ToCell(destination));

        GridPathResult result = AStarPathfinder.FindPath(
            navGrid.Width,
            navGrid.Depth,
            startCell,
            goalCell,
            navGrid.Walkable,
            navGrid.CellSize);

        if (result.Status != GridPathStatus.Found)
        {
            // No route on the grid (another floor, a sealed room): stay put rather than walking straight through walls.
            return;
        }

        for (int i = 0; i < result.Cells.Length; i++)
        {
            Vector3 point = navGrid.ToWorld(result.Cells[i]);
            point.y = transform.position.y;
            path.Add(point);
        }
    }

    private Vector2Int NearestWalkableCell(Vector2Int cell)
    {
        if (navGrid.InBounds(cell) && navGrid.Walkable(cell))
            return cell;

        for (int radius = 1; radius <= 10; radius++)
        {
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                Vector2Int candidate = new Vector2Int(cell.x + x, cell.y + z);
                if (navGrid.InBounds(candidate) && navGrid.Walkable(candidate))
                    return candidate;
            }
        }

        return cell;
    }

    private bool FollowAStarPath(float speed)
    {
        while (pathIndex < path.Count &&
               Vector3.Distance(transform.position, path[pathIndex]) <= ArriveDist)
        {
            pathIndex++;
        }

        if (pathIndex >= path.Count)
            return false;

        Vector3 direction = path[pathIndex] - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.01f)
            return false;

        transform.position += direction.normalized * speed * Time.deltaTime;

        Quaternion lookRotation = Quaternion.LookRotation(direction.normalized);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            lookRotation,
            turnSpeed * Time.deltaTime);

        return true;
    }
}