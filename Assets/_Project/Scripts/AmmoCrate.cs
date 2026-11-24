using System.Collections;
using Overgrowth.Medic;
using UnityEngine;
using UnityEngine.InputSystem;

// Loot box: aim at it from close range and press E. The lid opens and every weapon's reserve ammo is topped up.
// If the player is already full the crate stays closed. After use it is empty until it re-arms.
public sealed class AmmoCrate : MonoBehaviour
{
    [SerializeField] Transform lidHinge;
    [SerializeField, Range(0.1f, 3f)] float refillFraction = 1f;   // fraction of each weapon's starting reserve
    [SerializeField, Min(1f)] float rearmSeconds = 90f;
    [SerializeField, Min(0f)] float healAmount = 40f;      // supply crates also patch the player up
    [SerializeField] float openAngle = -100f;
    [SerializeField, Min(0.5f)] float useDistance = 2.5f;

    bool ready = true;
    float rearmAt;
    string message;
    float messageUntil;
    PlayerCombat player;
    Camera view;
    bool aimedAt;

    void Awake() => MedicNavigationBox.Register(gameObject);

    void Update()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerCombat>();
            if (player == null) return;
            view = player.GetComponentInChildren<Camera>();
        }

        aimedAt = false;
        if (view == null) return;
        Vector3 centre = transform.position + Vector3.up * 0.35f;
        Vector3 to = centre - view.transform.position;
        if (to.magnitude > useDistance || Vector3.Dot(view.transform.forward, to.normalized) < 0.7f) return;
        aimedAt = true;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            Use();
    }

    void Use()
    {
        if (!ready) { Say("Crate empty"); GameAudio.PlayAt("denied", transform.position, 0.8f, 12f); return; }
        int added = player.GrantAmmo(refillFraction);
        float healed = Heal();
        if (added <= 0 && healed <= 0f) { Say("Ammo and health full"); GameAudio.PlayAt("denied", transform.position, 0.8f, 12f); return; }
        Say((added > 0 ? "+" + added + " ammo" : "") + (added > 0 && healed > 0f ? "  " : "") + (healed > 0f ? "+" + Mathf.RoundToInt(healed) + " health" : ""));
        GameAudio.PlayAt("crateOpen", transform.position, 1f, 18f);
        if (healed > 0f) GameAudio.Play2D("heal", 0.8f);
        StartCoroutine(UseRoutine());
    }

    float Heal()
    {
        var health = player.GetComponent<Health>();
        if (health == null || !health.IsAlive || healAmount <= 0f) return 0f;
        return health.Heal(healAmount);
    }

    void Say(string text) { message = text; messageUntil = Time.time + 2f; }

    IEnumerator UseRoutine()
    {
        ready = false;
        yield return MoveLid(openAngle, 0.5f);
        yield return new WaitForSeconds(rearmSeconds);
        yield return MoveLid(0f, 0.5f);
        ready = true;
    }

    IEnumerator MoveLid(float target, float seconds)
    {
        if (lidHinge == null) yield break;
        Quaternion from = lidHinge.localRotation, to = Quaternion.Euler(target, 0f, 0f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            lidHinge.localRotation = Quaternion.Slerp(from, to, t / seconds);
            yield return null;
        }
        lidHinge.localRotation = to;
    }

    void OnGUI()
    {
        string text = Time.time <= messageUntil ? message : aimedAt ? (ready ? "[E] Open ammo crate" : "Crate empty") : null;
        if (text == null) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 110f, Screen.height * 0.62f, 220f, 34f), text, style);
    }
}
