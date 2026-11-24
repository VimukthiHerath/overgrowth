using UnityEngine;

public static class SoundBus
{
    // Event: Position of sound, Loudness (0 to 1)
    public static event System.Action<Vector3, float> OnSoundEmitted;

    public static void EmitSound(Vector3 position, float loudness)
    {
        OnSoundEmitted?.Invoke(position, loudness);
    }
}