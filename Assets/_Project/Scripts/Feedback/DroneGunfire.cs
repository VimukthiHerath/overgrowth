using System.Collections;
using UnityEngine;

// Gives a drone a weapon without touching its brain. While the pilot is tracking the player with a clear line,
// the drone first locks on (a short warning), then fires a visible bolt on a timer. Hits hurt the player's Health,
// and every shot is published on the SoundBus so guards and dogs can hear it.
[RequireComponent(typeof(DroneAgentPilot))]
public sealed class DroneGunfire : MonoBehaviour
{
    [SerializeField, Min(1f)] float range = 9f;
    [SerializeField, Min(0f)] float minimumRange = 2f;
    public float MinimumRange => minimumRange;
    public float Range => range;
    [SerializeField, Min(0.1f)] float lockOnSeconds = 1.2f;     // warning time before the first shot
    [SerializeField, Min(0.1f)] float secondsBetweenShots = 1.5f;
    [SerializeField, Min(0f)] float damage = 5f;
    [SerializeField, Range(0f, 1f)] float hitChance = 0.7f;

    DroneAgentPilot pilot;
    Health ownHealth;
    Health playerHealth;
    Transform player;
    Collider playerBody;
    readonly RaycastHit[] shotHits = new RaycastHit[16];
    readonly Collider[] muzzleContacts = new Collider[12];
    float trackingSince = -1f;
    float nextShot;
    LineRenderer bolt;
    static Material boltMaterial;

    void Awake()
    {
        pilot = GetComponent<DroneAgentPilot>();
        ownHealth = GetComponent<Health>();
    }

    void OnEnable()
    {
        if (ownHealth == null) ownHealth = GetComponent<Health>();
        if (ownHealth != null) ownHealth.Damaged += OnDamaged;
    }

    void OnDisable()
    {
        if (ownHealth != null) ownHealth.Damaged -= OnDamaged;
        CancelLock();
    }

    // Keep the brain's own health value in step with the shared Health, so a hurt drone retreats.
    void OnDamaged(float damage, Vector3 from) => pilot.SetHealth01(ownHealth.Health01);

    void Start()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement == null) return;
        player = movement.transform;
        playerHealth = movement.GetComponent<Health>();
        playerBody = movement.GetComponent<Collider>();
    }

    void Update()
    {
        if (player == null || playerHealth == null || !playerHealth.IsAlive ||
            (ownHealth != null && !ownHealth.IsAlive) || !GameFlow.EnemiesMayAttack ||
            !pilot.Tracking)
        {
            CancelLock();
            return;
        }

        Vector3 muzzle = transform.position + Vector3.down * 0.15f;
        Vector3 target = playerBody != null ? playerBody.bounds.center : player.position;
        Vector3 to = target - muzzle;
        if (Vector3.ProjectOnPlane(to, Vector3.up).sqrMagnitude < minimumRange * minimumRange ||
            to.sqrMagnitude > range * range || !PlayerIsFirstHit(muzzle, target, player))
        {
            CancelLock();
            return;
        }

        if (trackingSince < 0f)
        {
            trackingSince = Time.time;
            GameAudio.PlayAt("lockOn", muzzle, 0.9f, 26f);   // the warning beep before it fires
        }
        if (Time.time - trackingSince < lockOnSeconds)
        {
            ShowAim(muzzle, target);   // a thin red laser while it locks on, so the warning is visible
            return;
        }
        if (Time.time < nextShot) return;

        nextShot = Time.time + secondsBetweenShots;
        GameAudio.PlayAt("zap", muzzle, 1f, 40f);
        bool hitPlayer = Random.value <= hitChance;
        SoundBus.Publish(new SoundEvent
        {
            Position = muzzle,
            Loudness = 0.6f,
            Time = Time.time,
            Kind = SoundKind.Gunshot,
            Source = Team.Security
        });
        if (hitPlayer) playerHealth.TakeDamage(damage, muzzle);
        Vector3 end = hitPlayer ? target : target + Random.insideUnitSphere * 0.8f;
        if (TryFirstHit(muzzle, end, out var contact)) end = contact.point;
        StartCoroutine(ShowBolt(muzzle, end));
    }

    void CancelLock()
    {
        trackingSince = -1f;
        if (firing)
        {
            StopAllCoroutines();
            firing = false;
        }
        if (bolt != null) bolt.enabled = false;
    }

    internal bool HasLiveSight(Transform target)
    {
        if (target == null || !target.TryGetComponent<Collider>(out var body)) return false;
        return PlayerIsFirstHit(transform.position + Vector3.down * .15f, body.bounds.center, target);
    }

    // An occluder containing the muzzle is not reported by a raycast.
    internal bool PlayerIsFirstHit(Vector3 muzzle, Vector3 target, Transform expectedPlayer)
    {
        int count = Physics.OverlapSphereNonAlloc(muzzle, .035f, muzzleContacts, ~0, QueryTriggerInteraction.Ignore);
        if (count == muzzleContacts.Length) return false;
        for (int i = 0; i < count; i++)
            if (!muzzleContacts[i].transform.IsChildOf(transform)) return false;

        return TryFirstHit(muzzle, target, out var hit) && hit.transform.IsChildOf(expectedPlayer);
    }

    bool TryFirstHit(Vector3 from, Vector3 to, out RaycastHit nearest)
    {
        nearest = default;
        Vector3 travel = to - from;
        float distance = travel.magnitude;
        if (distance < .001f) return false;
        Vector3 direction = travel / distance;
        RaycastHit[] results = shotHits;
        int count = Physics.RaycastNonAlloc(from, direction, results, distance, ~0, QueryTriggerInteraction.Ignore);
        if (count == results.Length)
        {
            results = Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            count = results.Length;
        }

        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = results[i];
            if (hit.transform.IsChildOf(transform) || hit.distance >= best) continue;
            nearest = hit;
            best = hit.distance;
        }
        return !float.IsPositiveInfinity(best);
    }

    bool firing;
    void EnsureBolt()
    {
        if (bolt != null) return;
        bolt = new GameObject("DroneBolt").AddComponent<LineRenderer>();
        bolt.transform.SetParent(transform, false);
        bolt.useWorldSpace = true;
        bolt.positionCount = 2;
        bolt.startWidth = 0.05f;
        bolt.endWidth = 0.02f;
        if (boltMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            boltMaterial = new Material(shader) { color = new Color(1f, 0.15f, 0.1f) };
        }
        bolt.sharedMaterial = boltMaterial;
    }

    void ShowAim(Vector3 from, Vector3 to)
    {
        EnsureBolt();
        bolt.startWidth = 0.015f; bolt.endWidth = 0.015f;
        bolt.SetPosition(0, from);
        bolt.SetPosition(1, to);
        bolt.enabled = true;
    }

    IEnumerator ShowBolt(Vector3 from, Vector3 to)
    {
        firing = true;
        EnsureBolt();
        bolt.startWidth = 0.05f; bolt.endWidth = 0.02f;
        bolt.SetPosition(0, from);
        bolt.SetPosition(1, to);
        bolt.enabled = true;
        yield return new WaitForSeconds(0.08f);
        if (bolt != null) bolt.enabled = false;
        firing = false;
    }

    void OnDestroy()
    {
        if (bolt != null) Destroy(bolt.gameObject);
    }
}
