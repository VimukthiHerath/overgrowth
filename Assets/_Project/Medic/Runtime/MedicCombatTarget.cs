using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth.Medic
{
    [DisallowMultipleComponent]
    public sealed class MedicCombatTarget : MonoBehaviour
    {
        internal static readonly HashSet<MedicCombatTarget> Active = new();
        IMedicVitality vitality;
        Collider body;
        float medicDamage;

        public bool IsAlive => vitality != null && vitality.IsAlive;
        internal Vector3 AimPoint => body != null && body.enabled ? body.bounds.center : transform.position;

        void OnEnable()
        {
            vitality = GetComponent<IMedicVitality>();
            body = GetComponent<Collider>();
            Active.Add(this);
        }

        void OnDisable() => Active.Remove(this);

        internal bool CanTakeSupportDamage => IsAlive &&
            MedicUtility.SupportDamage(vitality.Current, vitality.Maximum, medicDamage) > 0f;

        internal bool TakeSupportHit()
        {
            if (!IsAlive)
                return false;

            float amount = MedicUtility.SupportDamage(vitality.Current, vitality.Maximum, medicDamage);
            if (amount <= 0f)
                return false;

            medicDamage += amount;
            vitality.Damage(amount);
            return true;
        }
    }
}
