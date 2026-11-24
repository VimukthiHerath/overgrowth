using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth.Medic
{
    [DisallowMultipleComponent]
    public sealed class MedicDroneTarget : MonoBehaviour
    {
        internal static readonly HashSet<MedicDroneTarget> Active = new();
        IMedicVitality vitality;
        float medicDamage;

        public bool IsAlive => vitality != null && vitality.IsAlive;

        void OnEnable()
        {
            vitality = GetComponent<IMedicVitality>();
            Active.Add(this);
        }

        void OnDisable() => Active.Remove(this);

        internal bool CanBeSuppressed => IsAlive &&
            MedicUtility.SupportDamage(vitality.Current, vitality.Maximum, medicDamage) > 0f;

        internal bool Suppress()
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
