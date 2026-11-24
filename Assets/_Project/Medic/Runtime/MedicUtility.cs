using System;

namespace Overgrowth.Medic
{
    public enum MedicAction { Idle, Follow, Heal, Retreat, DefendAndHeal }

    // Pure decision model: no scene objects, navigation, animation or frame timing.
    public static class MedicUtility
    {
        static float Unit(float value) => Math.Max(0f, Math.Min(1f, value));

        public static bool ShouldDefend(int nearbyDrones, float playerHealthFraction, int droneThreshold, float criticalHealth) =>
            nearbyDrones >= droneThreshold && playerHealthFraction > 0f && playerHealthFraction <= criticalHealth;

        public static float TreatmentAmount(float current, float maximum, float cap, float dose) =>
            current <= 0f ? 0f : Math.Max(0f, Math.Min(dose, maximum * Unit(cap) - current));

        public static float SupportDamage(float current, float maximum, float alreadyDealt)
        {
            float remainingBudget = maximum * 0.25f - alreadyDealt;
            float aboveFloor = current - maximum * 0.5f;
            return Math.Max(0f, Math.Min(Math.Min(5f, maximum * 0.05f), Math.Min(aboveFloor, remainingBudget)));
        }

        public static float Heal(float healthFraction, float pathDistance, float danger, bool available)
        {
            if (!available || healthFraction <= 0f || healthFraction >= 0.99f) return 0f;
            float need = 1f - Unit(healthFraction);
            float proximity = 1f / (1f + Math.Max(0f, pathDistance) / 10f);
            return Unit((0.25f + 0.75f * need * need) * proximity * (1f - 0.65f * Unit(danger)));
        }

        public static float Follow(float distance, float desiredDistance) =>
            distance <= desiredDistance ? 0f : 0.12f + 0.23f * Unit((distance - desiredDistance) / 15f);

        public static float Retreat(float danger, float healthFraction) =>
            Unit(danger) * (0.65f + 0.35f * (1f - Unit(healthFraction)));

        public static bool ShouldSwitch(float candidate, float current, float margin) =>
            current <= 0f || candidate > current + Math.Max(0f, margin);
    }
}
