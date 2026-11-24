using System.Collections;
using UnityEngine;

// Gives a drone a weapon without touching its brain. While the pilot is tracking the player with a clear line,
// the drone first locks on (a short warning), then fires a visible bolt on a timer. Hits hurt the player's Health,
// and every shot is published on the SoundBus so guards and dogs can hear it.
[RequireComponent(typeof(DroneAgentPilot))]
public sealed class DroneGunfire : MonoBehaviour
{
    [SerializeField, Min(1f)] float range = 9f;
    [SerializeField, Min(0.1f)] float lockOnSeconds = 1.2f;     // warning time before the first shot
    [SerializeField, Min(0.1f)] float secondsBetweenShots = 1.5f;
    [SerializeField, Min(0f)] float damage = 5f;
    [SerializeField, Range(0f, 1f)] float hitChance = 0.7f;

    DroneAgentPilot pilot;
    Health ownHealth;
    Health playerHealth;
    Transform player;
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
    }

    // Keep the brain's own health value in step with the shared Health, so a hurt drone retreats.
    void OnDamaged(float damage, Vector3 from) => pilot.SetHealth01(ownHealth.Health01);

    void Start()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement == null) return;
        player = movement.transform;
        playerHealth = movement.GetComponent<Health>();
    }

    void Update()
    {
        if (player == null || playerHealth == null || !playerHealth.IsAlive) { trackingSince = -1f; return; }

        Vector3 muzzle = transform.position + Vector3.down * 0.15f;
        Vector3 target = player.position + Vector3.up * 1.0f;
        Vector3 to = target - muzzle;
        bool inRange = to.magnitude <= range;
        bool clear = inRange && pilot.Tracking &&
            !(Physics.Raycast(muzzle, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) &&
              !hit.transform.IsChildOf(player));

        if (!clear) { trackingSince = -1f; return; }
        if (trackingSince < 0f)
        {
            trackingSince = Time.time;
            GameAudio.PlayAt("lockOn", muzzle, 0.9f, 26f);   // the warning beep before it fires
        }
        if (Time.time - trackingSince < lockOnSeconds || Time.time < nextShot) return;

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
        StartCoroutine(ShowBolt(muzzle, hitPlayer ? target : target + Random.insideUnitSphere * 0.8f));
    }

    IEnumerator ShowBolt(Vector3 from, Vector3 to)
    {
        if (bolt == null)
        {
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
        bolt.SetPosition(0, from);
        bolt.SetPosition(1, to);
        bolt.enabled = true;
        yield return new WaitForSeconds(0.08f);
        if (bolt != null) bolt.enabled = false;
    }

    void OnDestroy()
    {
        if (bolt != null) Destroy(bolt.gameObject);
    }
}
