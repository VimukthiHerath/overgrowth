using System.Collections;
using UnityEngine;

// Hit and death feedback for any agent with a Health: a short red flash on the model and a sound at its position.
// The sounds are synthesised once at start-up (no audio assets needed): a dull thump for people, a metallic clang for
// dogs and drones, and a longer falling tone when the agent dies.
[RequireComponent(typeof(Health))]
public sealed class AgentHitFeedback : MonoBehaviour
{
    public enum Voice { Body, Metal }

    [SerializeField] Voice voice = Voice.Body;
    [SerializeField, Range(0f, 1f)] float volume = 0.7f;
    [SerializeField, Min(0.02f)] float flashSeconds = 0.12f;
    [SerializeField] Color flashColor = new Color(1f, 0.15f, 0.1f);

    Health health;
    Renderer[] renderers;
    Coroutine flash;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int Color0 = Shader.PropertyToID("_Color");
    static AudioClip thump, clang, bodyDeath, metalDeath;

    public void SetVoice(Voice v) => voice = v;

    // The player's own 'I was hit' sound, so damage is heard as well as seen.
    public static void PlayPlayerHurt(Vector3 position)
    {
        EnsureClips();
        AudioSource.PlayClipAtPoint(thump, position, 1f);
    }

    void Awake()
    {
        health = GetComponent<Health>();
        renderers = GetComponentsInChildren<Renderer>();
        EnsureClips();
    }

    void OnEnable() { health.Damaged += OnDamaged; health.Died += OnDied; }
    void OnDisable() { if (health != null) { health.Damaged -= OnDamaged; health.Died -= OnDied; } }

    void OnDamaged(float damage, Vector3 from)
    {
        if (!health.IsAlive) return;   // the death sound covers the killing blow
        AudioSource.PlayClipAtPoint(voice == Voice.Metal ? clang : thump, transform.position + Vector3.up, volume);
        if (flash != null) StopCoroutine(flash);
        flash = StartCoroutine(Flash());
    }

    void OnDied()
    {
        AudioSource.PlayClipAtPoint(voice == Voice.Metal ? metalDeath : bodyDeath, transform.position + Vector3.up, volume);
    }

    IEnumerator Flash()
    {
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColor, flashColor);
            block.SetColor(Color0, flashColor);
            r.SetPropertyBlock(block);
        }
        yield return new WaitForSeconds(flashSeconds);
        foreach (Renderer r in renderers)
            if (r != null) r.SetPropertyBlock(null);
        flash = null;
    }

    // ---- procedural sounds -------------------------------------------------------------------------------

    static void EnsureClips()
    {
        if (thump != null) return;
        thump = Make("AgentThump", 0.14f, (t, n) => (Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.8f + n * 0.5f) * Mathf.Exp(-t * 28f));
        clang = Make("AgentClang", 0.30f, (t, n) =>
            (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1330f * t) * 0.35f + n * 0.25f) * Mathf.Exp(-t * 18f));
        bodyDeath = Make("AgentBodyDeath", 0.55f, (t, n) =>
            (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 55f, t / 0.55f) * t) * 0.8f + n * 0.25f) * Mathf.Exp(-t * 4f));
        metalDeath = Make("AgentMetalDeath", 0.70f, (t, n) =>
            (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(700f, 90f, t / 0.7f) * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1210f * t) * 0.25f * Mathf.Exp(-t * 14f) + n * 0.3f) * Mathf.Exp(-t * 3.5f));
    }

    static AudioClip Make(string name, float seconds, System.Func<float, float, float> sample)
    {
        const int rate = 22050;
        int count = Mathf.CeilToInt(seconds * rate);
        var data = new float[count];
        var rng = new System.Random(name.GetHashCode());
        for (int i = 0; i < count; i++)
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            data[i] = Mathf.Clamp(sample(i / (float)rate, noise), -1f, 1f) * 0.8f;
        }
        var clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
