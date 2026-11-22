using System;
using UnityEngine;

// Shared entry point for world sounds described by Core/Contracts.cs.
public static class SoundBus
{
    public static event Action<SoundEvent> Emitted;

    public static void Publish(SoundEvent sound) => Emitted?.Invoke(sound);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSubscribers() => Emitted = null;
}
