using UnityEngine;

public static class Fuzzy
{
    public static float Up(float x, float a, float b) => Mathf.Clamp01((x - a) / (b - a));
    public static float Down(float x, float a, float b) => Mathf.Clamp01((b - x) / (b - a));
    public static float Tri(float x, float a, float b, float c) => Mathf.Max(0f, Mathf.Min((x - a) / (b - a), (c - x) / (c - b)));
    public static float And(float a, float b) => Mathf.Min(a, b);
    public static float Or(float a, float b) => Mathf.Max(a, b);
}