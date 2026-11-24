using System;
using UnityEngine;

// Shared entry point for world sounds described by Core/Contracts.cs (gunshots, dog barks, medic calls).
// The guard listens on its own SoundBusWithPosition (position + 0..1 loudness), so every published sound is
// forwarded there too. That way guards hear gunshots and barks without GuardAI having to change.
public static class SoundBus
{
    public static event Action<SoundEvent> Emitted;

    public static void Publish(SoundEvent sound)
    {
        Emitted?.Invoke(sound);
        SoundBusWithPosition.EmitSound(sound.Position, Mathf.Clamp01(sound.Loudness));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSubscribers() => Emitted = null;
}
