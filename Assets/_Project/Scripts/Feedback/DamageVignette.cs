using UnityEngine;

// Red screen feedback for the player: a flash on every hit, plus a slow pulse while health is low.
// Added to the player automatically at scene load, so it works in every scene.
[DisallowMultipleComponent]
public sealed class DamageVignette : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float lowHealthThreshold = 0.35f;
    [SerializeField, Min(0.1f)] float flashFade = 1.6f;      // flash alpha lost per second
    [SerializeField, Range(0f, 1f)] float maxAlpha = 0.85f;

    public float LastAlpha { get; private set; }   // how red the screen is right now, for checks

    Health health;
    Texture2D vignette;
    float flash;
    float deadFade;
    bool wasAlive = true;

    // Make sure the player has one without anyone having to add it to the scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var movement = Object.FindAnyObjectByType<PlayerMovement>();
        if (movement != null && movement.GetComponent<DamageVignette>() == null)
            movement.gameObject.AddComponent<DamageVignette>();
    }

    void Awake()
    {
        health = GetComponent<Health>();
        vignette = BuildTexture();
    }

    void OnEnable()
    {
        if (health == null) health = GetComponent<Health>();
        if (health != null) health.Damaged += OnDamaged;
    }

    void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
    }

    void OnDamaged(float damage, Vector3 from)
    {
        AgentHitFeedback.PlayPlayerHurt(transform.position);
        // A 10 point bite gives a clear flash; a big hit saturates it.
        flash = Mathf.Clamp01(flash + 0.35f + damage / Mathf.Max(1f, health.Maximum) * 2f);
    }

    void Update()
    {
        flash = Mathf.MoveTowards(flash, 0f, flashFade * Time.deltaTime);
        if (health == null) return;
        float low = health.IsAlive && health.Health01 < lowHealthThreshold ? 0.4f : 0f;
        LastAlpha = Mathf.Min(maxAlpha, Mathf.Max(flash * 0.9f, low));
        if (health.IsAlive && !wasAlive) deadFade = 0f;     // respawned
        wasAlive = health.IsAlive;
        deadFade = health.IsAlive ? 0f : Mathf.MoveTowards(deadFade, 1f, Time.deltaTime * 0.8f);
    }

    void OnGUI()
    {
        if (health == null || vignette == null || Event.current.type != EventType.Repaint) return;

        float low = 0f;
        if (health.IsAlive && health.Health01 < lowHealthThreshold)
        {
            float need = 1f - health.Health01 / lowHealthThreshold;               // 0 at threshold, 1 at zero health
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(3f, 7f, need));
            low = Mathf.Lerp(0.18f, 0.55f, need) * Mathf.Lerp(0.6f, 1f, pulse);
        }

        float alpha = Mathf.Min(maxAlpha, Mathf.Max(flash * 0.9f, low));
        if (alpha > 0.01f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.8f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        if (deadFade > 0f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.25f, 0f, 0f, 0.55f * deadFade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }

    // Transparent in the middle, opaque at the edges, so the centre of the screen stays readable.
    static Texture2D BuildTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41421f;   // 0 centre, 1 corner
            float a = Mathf.Clamp01((d - 0.35f) / 0.65f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * 0.5f + a * 0.5f));
        }
        tex.Apply();
        return tex;
    }
}
