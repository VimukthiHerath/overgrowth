using UnityEngine;

// Gives the guard's "isShooting" animation real consequences, without touching GuardAI.
// While the guard's Animator is in the shooting state and the player is in range with a clear line,
// it fires on a timer: a hit chance that drops with distance, damage to the player's Health, and a gunshot
// sound on the SoundBus so other agents hear it.
[RequireComponent(typeof(Animator))]
public sealed class GuardGunfire : MonoBehaviour
{
    [SerializeField, Min(1f)] float range = 20f;
    [SerializeField, Min(0.1f)] float secondsBetweenShots = 1.1f;
    [SerializeField, Min(0f)] float damage = 8f;
    [SerializeField, Range(0f, 1f)] float closeHitChance = 0.8f;
    [SerializeField, Range(0f, 1f)] float farHitChance = 0.25f;
    [SerializeField] float muzzleHeight = 1.4f;
    [SerializeField] AudioClip shotSound;

    Animator animator;
    Health playerHealth;
    Transform player;
    float nextShot;
    static readonly int isShooting = Animator.StringToHash("isShooting");

    void Awake() => animator = GetComponent<Animator>();

    void Start()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement == null) return;
        player = movement.transform;
        playerHealth = movement.GetComponent<Health>();
    }

    void Update()
    {
        if (player == null || playerHealth == null || !playerHealth.IsAlive || !animator.GetBool(isShooting) || !GameFlow.EnemiesMayAttack) return;
        if (Time.time < nextShot) return;

        Vector3 muzzle = transform.position + Vector3.up * muzzleHeight;
        Vector3 target = player.position + Vector3.up * 1.0f;
        Vector3 to = target - muzzle;
        float distance = to.magnitude;
        if (distance > range) return;
        if (Physics.Raycast(muzzle, to.normalized, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore) &&
            !hit.transform.IsChildOf(player))
            return;   // something is in the way

        nextShot = Time.time + secondsBetweenShots;
        SoundBus.Publish(new SoundEvent
        {
            Position = muzzle,
            Loudness = 0.9f,
            Time = Time.time,
            Kind = SoundKind.Gunshot,
            Source = Team.Security
        });
        if (shotSound != null) AudioSource.PlayClipAtPoint(shotSound, muzzle, 0.8f);

        float chance = Mathf.Lerp(closeHitChance, farHitChance, Mathf.Clamp01(distance / range));
        if (Random.value <= chance)
            playerHealth.TakeDamage(damage, muzzle);
    }
}
