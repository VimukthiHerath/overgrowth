using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth.Medic
{
    // Attach to an enemy root; this reports danger without owning the enemy's AI.
    public sealed class MedicThreat : MonoBehaviour
    {
        internal static readonly HashSet<MedicThreat> Active = new HashSet<MedicThreat>();
        public int team = 1;
        [Min(0.1f)] public float radius = 12f;
        [Range(0f, 1f)] public float strength = 1f;
        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);
        public float DangerAt(Vector3 position, int allyTeam)
        {
            var health = GetComponent<MedicHealth>();
            if (team == allyTeam || (health != null && !health.IsAlive)) return 0f;
            return strength * Mathf.Clamp01(1f - Vector3.Distance(position, transform.position) / Mathf.Max(0.1f, radius));
        }
    }
}
