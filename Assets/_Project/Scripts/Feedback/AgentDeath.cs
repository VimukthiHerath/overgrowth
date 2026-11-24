using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Shared death behaviour for enemy agents. When Health reports death it:
//   1. switches the agent's AI scripts off,
//   2. plays the agent's own death animation if it has one (Animator bool "isAlive", used by the drone),
//      otherwise topples the body over procedurally,
//   3. lets flyers fall to the ground,
//   4. removes the colliders so the body cannot block the player, then removes the agent after a delay.
[RequireComponent(typeof(Health))]
public sealed class AgentDeath : MonoBehaviour
{
    [SerializeField] bool flying;                    // true for drones: fall instead of toppling
    [SerializeField, Min(0.1f)] float toppleSeconds = 0.7f;
    [SerializeField, Min(1f)] float removeAfterSeconds = 10f;
    [SerializeField] string aliveBoolParameter = "isAlive";
    [SerializeField] string DyingTrigger = "Dying";

    Health health;
    Animator animator;
    bool dead;

    public bool IsDead => dead;
    public void SetFlying(bool value) => flying = value;

    void Awake()
    {
        health = GetComponent<Health>();
        animator = GetComponentInChildren<Animator>();
    }

    void OnEnable() { if (health == null) health = GetComponent<Health>(); health.Died += OnDied; }
    void OnDisable() { if (health != null) health.Died -= OnDied; }

    void OnDied()
    {
        if (dead) return;
        dead = true;

        foreach (MonoBehaviour behaviour in GetComponentsInChildren<MonoBehaviour>())
            if (behaviour != this && !(behaviour is AgentHealthBar) && !(behaviour is Health))
                behaviour.enabled = false;

        var navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null && navAgent.isOnNavMesh) { navAgent.isStopped = true; navAgent.enabled = false; }

        bool hasDeathAnimation = animator != null && HasParameter(animator, DyingTrigger);
        if (hasDeathAnimation)
        {
            animator.SetBool(aliveBoolParameter, false);
            animator.SetTrigger(DyingTrigger);
        }
        else if (animator != null)
        {
            // Only touch parameters this controller actually has; each agent's animator is different.
            foreach (string parameter in new[] { "isWalking", "isRunning", "isSniffing", "isShooting", "isLookingAround" })
                if (HasParameter(animator, parameter))
                    animator.SetBool(parameter, false);
        }

        // The corpse must not block the player's movement or shots.
        foreach (Collider col in GetComponentsInChildren<Collider>())
            col.enabled = false;
        var body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic) { body.linearVelocity = Vector3.zero; body.isKinematic = true; }

        StartCoroutine(flying ? Fall() : Topple(!hasDeathAnimation));
        Destroy(gameObject, removeAfterSeconds);
    }

    static bool HasParameter(Animator a, string name)
    {
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.name == name) return true;
        return false;
    }

    IEnumerator Topple(bool rotate)
    {
        if (!rotate) yield break;
        Quaternion from = transform.rotation;
        Quaternion to = from * Quaternion.Euler(0f, 0f, 85f);
        Vector3 start = transform.position;
        for (float t = 0f; t < toppleSeconds; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / toppleSeconds, 2f);   // ease out
            transform.rotation = Quaternion.Slerp(from, to, k);
            transform.position = start + Vector3.down * 0.12f * k;
            yield return null;
        }
        transform.rotation = to;
    }

    IEnumerator Fall()
    {
        float speed = 0f;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            speed += 9.81f * Time.deltaTime;
            Vector3 step = Vector3.down * speed * Time.deltaTime;
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, step.magnitude + 0.3f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + Vector3.up * 0.1f;
                yield break;
            }
            transform.position += step;
            yield return null;
        }
    }
}
