using UnityEngine;

// Floating health bar for any enemy agent that has a Health component.
// Shown for a few seconds after the agent is hurt, and whenever the player is aiming close to it.
[RequireComponent(typeof(Health))]
public sealed class AgentHealthBar : MonoBehaviour
{
    [SerializeField] float heightAboveOrigin = 1.4f;
    [SerializeField, Min(1f)] float showSeconds = 4f;
    [SerializeField, Min(1f)] float maxDistance = 25f;
    [SerializeField] string label = "";

    public void SetHeight(float metres) => heightAboveOrigin = metres;

    Health health;
    float visibleUntil;
    static Texture2D pixel;

    void Awake() => health = GetComponent<Health>();
    void OnEnable() { if (health == null) health = GetComponent<Health>(); health.Damaged += OnDamaged; }
    void OnDisable() { if (health != null) health.Damaged -= OnDamaged; }
    void OnDamaged(float damage, Vector3 from) => visibleUntil = Time.time + showSeconds;

    void OnGUI()
    {
        if (health == null || !health.IsAlive || Time.time > visibleUntil) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 world = transform.position + Vector3.up * heightAboveOrigin;
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z <= 0.2f || sp.z > maxDistance) return;

        if (pixel == null) pixel = Texture2D.whiteTexture;
        float width = Mathf.Clamp(120f / Mathf.Max(1f, sp.z * 0.35f), 40f, 110f);
        float x = sp.x - width / 2f;
        float y = Screen.height - sp.y;

        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(x - 1, y - 1, width + 2, 8), pixel);
        float f = health.Health01;
        GUI.color = Color.Lerp(new Color(0.9f, 0.1f, 0.1f), new Color(0.2f, 0.9f, 0.3f), f);
        GUI.DrawTexture(new Rect(x, y, width * f, 6), pixel);
        GUI.color = Color.white;
        if (!string.IsNullOrEmpty(label))
            GUI.Label(new Rect(x, y - 18, width + 40, 18), label);
        GUI.color = old;
    }
}
