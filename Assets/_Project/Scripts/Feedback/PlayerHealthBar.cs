using UnityEngine;

// The player's health bar, bottom-left: a bordered bar that fills left to right, green to yellow to red, with the exact
// number on it. A pale trail shows how much was just lost, and the bar pulses when health is low.
// Added to the player at scene load, so it needs no scene edits. Replaces the plain "Health 100 / 100" text box.
[DisallowMultipleComponent]
public sealed class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] float width = 280f;
    [SerializeField] float height = 26f;
    [SerializeField] float margin = 18f;

    Health health;
    GameFlow flow;
    float shown = 1f;       // the fill the player sees (eases towards the real value)
    float trail = 1f;       // the pale "just lost" segment, which catches up slowly
    GUIStyle label;
    static Texture2D pixel;

    public float DisplayedFraction => shown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement != null && !movement.TryGetComponent<PlayerHealthBar>(out _))
            movement.gameObject.AddComponent<PlayerHealthBar>();
    }

    void Awake()
    {
        health = GetComponent<Health>();
        shown = trail = health != null ? health.Health01 : 1f;
    }

    void Start() => flow = Object.FindAnyObjectByType<GameFlow>();

    void Update()
    {
        if (health == null) return;
        float target = health.Health01;
        shown = Mathf.MoveTowards(shown, target, 1.5f * Time.unscaledDeltaTime);
        // The trail waits a moment, then drains down to the real value.
        if (trail < target) trail = target;
        else trail = Mathf.MoveTowards(trail, target, 0.35f * Time.unscaledDeltaTime);
    }

    void OnGUI()
    {
        if (health == null || Event.current.type != EventType.Repaint) return;
        if (flow == null) flow = Object.FindAnyObjectByType<GameFlow>();
        if (flow != null && flow.Current != GameFlow.State.Playing) return;
        if (pixel == null) pixel = Texture2D.whiteTexture;
        if (label == null)
            label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

        float x = margin, y = Screen.height - margin - height;
        Color old = GUI.color;

        // border and background
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(x - 3, y - 3, width + 6, height + 6), pixel);
        GUI.color = new Color(0.12f, 0.12f, 0.12f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, width, height), pixel);

        // the pale trail of what was just lost, then the real fill on top
        GUI.color = new Color(1f, 1f, 1f, 0.55f);
        GUI.DrawTexture(new Rect(x, y, width * Mathf.Clamp01(trail), height), pixel);

        float low = health.Health01 < 0.35f ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
        Color fill = shown > 0.5f ? Color.Lerp(new Color(0.95f, 0.8f, 0.15f), new Color(0.25f, 0.85f, 0.3f), (shown - 0.5f) * 2f)
                                  : Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.95f, 0.8f, 0.15f), shown * 2f);
        GUI.color = new Color(fill.r * low, fill.g * low, fill.b * low, 1f);
        GUI.DrawTexture(new Rect(x, y, width * Mathf.Clamp01(shown), height), pixel);

        // the number, with a shadow so it reads on any colour
        string text = $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Maximum)}";
        var rect = new Rect(x, y, width, height);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), text, label);
        GUI.color = Color.white;
        GUI.Label(rect, text, label);

        // a small caption above the bar
        var caption = new GUIStyle(label) { fontSize = 11, alignment = TextAnchor.MiddleLeft };
        GUI.color = new Color(0.85f, 0.95f, 0.9f, 0.9f);
        GUI.Label(new Rect(x, y - 18, 100, 16), "HEALTH", caption);
        GUI.color = old;
    }
}
