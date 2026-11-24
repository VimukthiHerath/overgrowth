namespace Overgrowth.Medic
{
    // Implemented by combat Health and by the isolated medic demonstration.
    public interface IMedicVitality
    {
        float Current { get; }
        float Maximum { get; }
        bool IsAlive { get; }
        float Heal(float amount);
        void Damage(float amount);
    }
}
