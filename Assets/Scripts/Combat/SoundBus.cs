using System;
using UnityEngine;

// Shared entry point for world sounds described by Core/Contracts.cs.
// Two ways in and two ways out, so every agent can use the one bus:
//   Publish(SoundEvent)         <- combat, dogs      Emitted            -> agents that want the full event
//   EmitSound(position, level)  <- SoundEmitter      OnSoundEmitted     -> GuardAI (position and 0..1 loudness)
// Publishing a SoundEvent also raises OnSoundEmitted, so guards hear gunshots and dog barks.
public static class SoundBus
{
    public static event Action<SoundEvent> Emitted;
    public static event Action<Vector3, float> OnSoundEmitted;

    public static void Publish(SoundEvent sound)
    {
        Emitted?.Invoke(sound);
        OnSoundEmitted?.Invoke(sound.Position, Mathf.Clamp01(sound.Loudness));
    }

    public static void EmitSound(Vector3 position, float loudness) => Publish(new SoundEvent
    {
        Position = position,
        Loudness = loudness,
        Time = Time.time,
        Kind = SoundKind.Noise,
        Source = Team.Player
    });

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSubscribers()
    {
        Emitted = null;
        OnSoundEmitted = null;
    }
}
