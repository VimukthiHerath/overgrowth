using Overgrowth.Medic;
using UnityEngine;
using UnityEngine.AI;

// Plays the medic's animations from what the medic is already doing, without touching his decision code:
// walking and running come from the NavMeshAgent's speed, shooting from his support-shot counter, and death from
// his health reaching zero.
[RequireComponent(typeof(MedicAgent))]
public sealed class MedicAnimationDriver : MonoBehaviour
{
    [SerializeField, Min(0.05f)] float walkSpeed = 0.2f;        // metres per second above which he walks
    [SerializeField, Range(0.3f, 1f)] float runFraction = 0.75f;  // share of top speed above which he runs
    [SerializeField, Min(0.1f)] float shootSeconds = 0.8f;

    MedicAgent medic;
    MedicHealth health;
    NavMeshAgent agent;
    Animator animator;
    int lastShots;
    float shootUntil;
    bool dead;
    bool hasWalk, hasRun, hasShoot, hasDying;

    public bool IsDead => dead;

    void Awake()
    {
        medic = GetComponent<MedicAgent>();
        health = GetComponent<MedicHealth>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        if (animator == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == "isWalking") hasWalk = true;
            if (p.name == "isRunning") hasRun = true;
            if (p.name == "isShooting") hasShoot = true;
            if (p.name == "Dying") hasDying = true;
        }
    }

    void OnEnable() { if (health != null) health.Changed += OnHealthChanged; }
    void OnDisable() { if (health != null) health.Changed -= OnHealthChanged; }

    void OnHealthChanged(float current)
    {
        if (current > 0f || dead) return;
        dead = true;
        if (animator != null && hasDying) animator.SetTrigger("Dying");
        if (agent != null && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
        if (medic != null) medic.enabled = false;   // a dead medic stops following, healing and shooting
    }

    void Update()
    {
        if (animator == null || dead) return;

        float speed = agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
        float top = agent != null ? Mathf.Max(agent.speed, 0.1f) : 3.5f;
        bool walking = speed > walkSpeed;
        bool running = walking && speed > top * runFraction;

        if (medic.SupportShots != lastShots)
        {
            lastShots = medic.SupportShots;
            shootUntil = Time.time + shootSeconds;
        }

        if (hasWalk) animator.SetBool("isWalking", walking);
        if (hasRun) animator.SetBool("isRunning", running);
        if (hasShoot) animator.SetBool("isShooting", Time.time < shootUntil);
    }
}
