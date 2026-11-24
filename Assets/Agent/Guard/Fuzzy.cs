using UnityEngine;

public static class Fuzzy
{
    public static float Up(float x, float a, float b) => Mathf.Clamp01((x - a) / (b - a));
    public static float Down(float x, float a, float b) => Mathf.Clamp01((b - x) / (b - a));
    public static float Tri(float x, float a, float b, float c) => Mathf.Max(0f, Mathf.Min((x - a) / (b - a), (c - x) / (c - b)));
    public static float Trap(float x, float a, float b, float c, float d)
    {
        if (x <= a || x >= d) return 0f;
        if (x >= b && x <= c) return 1f;
        if (x < b) return (b - a) > 1e-6f ? (x - a) / (b - a) : 1f;
        return (d - c) > 1e-6f ? (d - x) / (d - c) : 1f;
    }
    public static float And(float a, float b) => Mathf.Min(a, b);
    public static float Or(float a, float b) => Mathf.Max(a, b);
}