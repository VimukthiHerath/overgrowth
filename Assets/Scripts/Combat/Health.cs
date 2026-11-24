using System;
using UnityEngine;
using Overgrowth.Medic;

public sealed class Health : MonoBehaviour, IMedicVitality
{
    [SerializeField, Min(1)] float maxHealth = 100f;

    public event Action Died;
    // Raised after every hit that lands, with the damage dealt and where it came from (for HUD/vignette/health bars).
    public event Action<float, Vector3> Damaged;
    public float Current { get; private set; }
    public float Maximum => maxHealth;
    public float Health01 => Mathf.Clamp01(Current / maxHealth);
    public bool IsAlive => Current > 0f;

    void Awake() => RestoreFull();

    public void TakeDamage(float damage, Vector3 hitPoint)
    {
        if (!IsAlive || !float.IsFinite(damage) || damage <= 0f)
            return;

        Current = Mathf.Max(0f, Current - damage);
        Damaged?.Invoke(damage, hitPoint);
        if (!IsAlive)
            Died?.Invoke();
    }

    public float Heal(float amount)
    {
        if (!IsAlive || !float.IsFinite(amount) || amount <= 0f)
            return 0f;

        float restored = Mathf.Min(amount, maxHealth - Current);
        Current += restored;
        return restored;
    }

    void IMedicVitality.Damage(float amount) => TakeDamage(amount, transform.position);

    public void RestoreFull() => Current = maxHealth;

    // For agents assembled in code (drones): set the maximum and fill to it.
    public void Configure(float maximum)
    {
        maxHealth = Mathf.Max(1f, maximum);
        Current = maxHealth;
    }

#if UNITY_EDITOR
    [ContextMenu("Apply 25 Damage (Play Mode)")]
    void ApplyTestDamage()
    {
        if (Application.isPlaying)
            TakeDamage(25f, transform.position);
    }
#endif
}
