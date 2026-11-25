using UnityEngine;
using UnityEngine.AI;

// Robot Dog body: the Unity side of the agent. Owns the NavMeshAgent and Animator, builds a percept
// a few times a second, asks DogBrain what to do and carries the action out. All decisions live in the brain.
[RequireComponent(typeof(NavMeshAgent))]
public class DogBody : MonoBehaviour
{
    [Header("Senses")]
    [SerializeField, Min(1f)] float sightRange = 14f;
    [SerializeField, Range(10f, 180f)] float sightHalfAngle = 80f;
    [Tooltip("Inside this distance the dog notices the player from any direction (nose / hearing).")]
    [SerializeField, Min(0f)] float closeSenseRange = 3f;
    [SerializeField, Min(0.05f)] float thinkInterval = 0.25f;
    [SerializeField] float eyeHeight = 0.6f;

    [Header("Movement")]
    [SerializeField, Min(0.5f)] float trackSpeed = 3f;
    [SerializeField, Min(0.5f)] float chaseSpeed = 5.5f;

    [Header("Attack")]
    [SerializeField, Min(0.5f)] float biteRange = 1.6f;
    [SerializeField, Min(0f)] float biteDamage = 6f;
    [SerializeField, Min(0.1f)] float biteCooldown = 1.3f;

    [Header("Wake-up")]
    [Tooltip("Dogs sleep in the kennel until the player reaches the lower level.")]
    [SerializeField] bool startAsleep = true;
    [SerializeField, Min(2f)] float wakeDistance = 16f;

    [Header("Debug")]
    [SerializeField] bool showPanel = true;

    NavMeshAgent agent;
    Animator animator;
    ScentMap scent;
    DogBrain brain;
    Transform player;
    Health playerHealth;
    float nextThink;
    float nextBite;
    float lastSeenTime = -999f;
    Vector3 lastKnown;
    string lastReason = "";
    bool asleep;
    bool hasRunParam, hasSleepParam;
    Health ownHealth;
    float shotUntil = -1f;

    public bool IsAsleep => asleep;
    public float LastBiteTime { get; private set; }   // read by the sound system
    public float LastBarkTime { get; private set; }

    public DogBrain Brain => brain;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.name == "isRunning") hasRunParam = true;
                if (p.name == "isSleeping") hasSleepParam = true;
            }
        ownHealth = GetComponent<Health>();
        // The brain hands over a new nearby target every think tick; braking to a stop before each hop would make the
        // dog crawl, so let it run through them.
        agent.autoBraking = false;

        // The NavMeshAgent is the only thing that should move the dog. A dynamic Rigidbody with gravity fights it:
        // it keeps accelerating downwards while the agent holds the dog on the NavMesh, which made dogs stall.
        var body = GetComponent<Rigidbody>();
        if (body != null)
        {
            body.isKinematic = true;
            body.useGravity = false;
        }
    }

    void OnEnable()
    {
        if (ownHealth == null) ownHealth = GetComponent<Health>();
        if (ownHealth != null) ownHealth.Damaged += OnShot;
    }

    void OnDisable()
    {
        if (ownHealth != null) ownHealth.Damaged -= OnShot;
    }

    // Being hurt wakes the dog and tells it where the attacker is for a few seconds.
    void OnShot(float damage, Vector3 from)
    {
        asleep = false;
        shotUntil = Time.time + 4f;
    }

    void Start()
    {
        scent = FindFirstObjectByType<ScentMap>();
        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.transform;
            playerHealth = movement.GetComponent<Health>();
        }

        if (scent == null) { Debug.LogError("DogBody needs a ScentMap in the scene.", this); enabled = false; return; }
        asleep = startAsleep;
        brain = new DogBrain(scent.Grid, scent.ToCell, scent.ToWorld, null, name.GetHashCode());
    }

    void Update()
    {
        if (brain == null || player == null) return;
        if (asleep)
        {
            // The player's height relative to the kennel floor decides when the lower level wakes up.
            // Wake when the player comes close on the dogs' level (not by height: the player's pivot sits above the floor).
            Vector3 away = player.position - transform.position;
            bool nearby = new Vector2(away.x, away.z).magnitude < wakeDistance && away.y < 3.5f;
            if (nearby) asleep = false;
            else
            {
                if (animator != null)
                {
                    animator.SetBool("isWalking", false);
                    animator.SetBool("isSniffing", false);
                    if (hasRunParam) animator.SetBool("isRunning", false);
                    if (hasSleepParam) animator.SetBool("isSleeping", true);   // lying down, powered off
                }
                return;
            }
        }
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + thinkInterval;
            Think();
        }

        bool moving = agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.1f;
        if (animator != null)
        {
            animator.SetBool("isWalking", moving);
            animator.SetBool("isSniffing", brain.Mode == DogMode.Sniff && !moving);
            if (hasRunParam) animator.SetBool("isRunning", moving && agent.speed >= chaseSpeed - 0.1f);   // chasing = running
            if (hasSleepParam) animator.SetBool("isSleeping", false);                                     // awake: plays the wake-up
        }

        TryBite();
    }

    // The last grid target we sent the NavMeshAgent to, so the next think tick can check it was reachable.
    bool targetToCheck;
    Vector3 checkedTarget;

    void CheckLastTarget()
    {
        if (!targetToCheck || agent.pathPending) return;
        targetToCheck = false;
        float straight = Vector3.Distance(transform.position, checkedTarget);
        bool unreachable = agent.pathStatus != NavMeshPathStatus.PathComplete ||
                           (agent.hasPath && agent.remainingDistance > straight * 3f + 3f);   // a long way round a wall
        if (unreachable) brain.RejectTarget(checkedTarget);
    }

    void Think()
    {
        CheckLastTarget();
        bool sees = CanSeePlayer();
        if (sees) { lastSeenTime = Time.time; lastKnown = player.position; }

        var percept = new Percept
        {
            SelfPosition = transform.position,
            SelfHealth01 = 1f,
            CanSeePlayer = sees,
            WasJustShot = Time.time < shotUntil,
            PlayerPosition = player.position,
            PlayerForward = player.forward,
            LastKnownPlayerPos = lastKnown,
            TimeSinceSeen = Time.time - lastSeenTime,
            PlayerHealth01 = playerHealth != null ? playerHealth.Health01 : 1f,
            TimeNow = Time.time
        };

        AgentAction action = brain.Decide(percept);
        lastReason = action.Reason;
        agent.speed = action.Type == ActionType.Attack ? chaseSpeed : trackSpeed;

        switch (action.Type)
        {
            case ActionType.Attack:
            case ActionType.MoveTo:
                agent.isStopped = false;
                agent.SetDestination(action.Target);
                if (action.Type == ActionType.MoveTo) { targetToCheck = true; checkedTarget = action.Target; }
                break;
            case ActionType.Investigate:
            case ActionType.Idle:
                agent.isStopped = true;
                agent.ResetPath();
                break;
        }

        if (action.Broadcast)
        {
            LastBarkTime = Time.time;
            // Lost the trail for a while: bark so guards know something is out there.
            SoundBus.Publish(new SoundEvent
            {
                Position = transform.position,
                Loudness = 0.8f,
                Time = Time.time,
                Kind = SoundKind.Alert,
                Source = Team.Security
            });
        }
    }

    bool CanSeePlayer()
    {
        if (ScentMap.NoseOnly) return false;   // demo switch: scent only
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.0f;
        Vector3 to = target - eye;
        if (to.magnitude > sightRange) return false;
        bool closeBy = to.magnitude <= closeSenseRange && Mathf.Abs(to.y) < 2.2f;
        if (!closeBy && Vector3.Angle(transform.forward, to) > sightHalfAngle) return false;
        if (Physics.Raycast(eye, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
            return hit.transform.IsChildOf(player);
        return true;
    }

    void TryBite()
    {
        if (playerHealth == null || !playerHealth.IsAlive || Time.time < nextBite || !GameFlow.EnemiesMayAttack) return;
        if ((player.position - transform.position).magnitude > biteRange) return;
        nextBite = Time.time + biteCooldown;
        LastBiteTime = Time.time;
        playerHealth.TakeDamage(biteDamage, player.position);
    }

    void OnGUI()
    {
        if (!showPanel || brain == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.2f);
        if (sp.z <= 0f || sp.z > 25f) return;
        string text = asleep ? "asleep" : $"{brain.Mode}  r{brain.Radius}\nmax {brain.LocalMaxHits}  wide {brain.Widenings}  restart {brain.Restarts}\n{lastReason}";
        GUI.Box(new Rect(sp.x - 90f, Screen.height - sp.y - 50f, 180f, 48f), text);
    }
}
