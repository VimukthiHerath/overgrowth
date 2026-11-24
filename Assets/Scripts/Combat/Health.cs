using System;
using UnityEngine;

public sealed class Health : MonoBehaviour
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

    public void RestoreFull() => Current = maxHealth;

#if UNITY_EDITOR
    [ContextMenu("Apply 25 Damage (Play Mode)")]
    void ApplyTestDamage()
    {
        if (Application.isPlaying)
            TakeDamage(25f, transform.position);
    }
#endif
}
