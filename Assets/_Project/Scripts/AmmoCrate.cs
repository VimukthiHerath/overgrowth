using System.Collections;
using UnityEngine;

// Loot box: walk up to it and it opens and refills reserve ammo for every weapon the player carries.
// If the player is already full the crate stays closed. After use it re-arms after a cooldown.
public sealed class AmmoCrate : MonoBehaviour
{
    [SerializeField] Transform lidHinge;
    [SerializeField, Range(0.1f, 3f)] float refillFraction = 1f;   // fraction of each weapon's starting reserve
    [SerializeField, Min(1f)] float rearmSeconds = 90f;
    [SerializeField] float openAngle = -100f;

    bool ready = true;
    string message;
    float messageUntil;

    void OnTriggerStay(Collider other)
    {
        if (!ready) return;
        var combat = other.GetComponentInParent<PlayerCombat>();
        if (combat == null || !combat.isActiveAndEnabled) return;

        int added = combat.GrantAmmo(refillFraction);
        if (added <= 0)
        {
            Say("Ammo full");
            return;
        }
        Say("+" + added + " ammo");
        StartCoroutine(UseRoutine());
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
        if (Time.time > messageUntil) return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
        GUI.Box(new Rect(Screen.width / 2f - 90f, Screen.height * 0.62f, 180f, 34f), message, style);
    }
}
