using System;
using UnityEngine;

public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1)] float maxHealth = 100f;

    public event Action Died;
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
