using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth.Medic
{
    [DisallowMultipleComponent]
    public sealed class MedicHealth : MonoBehaviour, IMedicVitality
    {
        internal static readonly HashSet<MedicHealth> Active = new HashSet<MedicHealth>();
        [SerializeField, Min(1f)] float maximum = 100f;
        [SerializeField, Min(0f)] float current = 100f;
        [Tooltip("Only allies on the same team can receive healing.")]
        public int team;
        public float Current => current;
        public float Maximum => maximum;
        public float Fraction => current / maximum;
        public bool IsAlive => current > 0f;
        public event Action<float> Changed;

        void OnEnable() { Clamp(); Active.Add(this); }
        void OnDisable() => Active.Remove(this);
        void OnValidate() => Clamp();
        void Clamp() { maximum = Mathf.Max(1f, maximum); current = Mathf.Clamp(current, 0f, maximum); }

        public void Damage(float amount)
        {
            if (amount <= 0f || !IsAlive || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            current = Mathf.Max(0f, current - amount);
            Changed?.Invoke(current);
        }

        public float Heal(float amount)
        {
            if (amount <= 0f || !IsAlive || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
            float restored = Mathf.Min(amount, maximum - current);
            current += restored;
            if (restored > 0f) Changed?.Invoke(current);
            return restored;
        }
    }
}
