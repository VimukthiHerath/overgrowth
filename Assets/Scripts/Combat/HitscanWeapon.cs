using UnityEngine;

[DisallowMultipleComponent]
public sealed class HitscanWeapon : MonoBehaviour
{
    public string displayName = "Pistol";
    [Min(1)] public int magazineSize = 12;
    [Min(0)] public int startingReserve = 48;
    [Min(0.1f)] public float shotsPerSecond = 4f;
    [Min(0f)] public float spreadDegrees = 0.45f;
    [Min(0f)] public float recoilDegrees = 1.3f;
    [Min(0.1f)] public float reloadSeconds = 1.1f;
    [Min(1f)] public float damage = 25f;
    [Min(1f)] public float range = 80f;
    [Range(0f, 1f)] public float loudness = 0.75f;
    public bool automatic;
    public AudioClip shotSound;

    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool IsReloading { get; private set; }

    float nextShotAt;
    float reloadEndsAt;

    // Runs for both slots before either model can be deactivated.
    public void Initialize()
    {
        Ammo = magazineSize;
        Reserve = startingReserve;
    }

    public void BeginReload(float now)
    {
        if (IsReloading || Ammo >= magazineSize || Reserve <= 0)
            return;

        IsReloading = true;
        reloadEndsAt = now + reloadSeconds;
    }

    public void AdvanceReload(float now)
    {
        if (!IsReloading || now < reloadEndsAt)
            return;

        int rounds = Mathf.Min(magazineSize - Ammo, Reserve);
        Ammo += rounds;
        Reserve -= rounds;
        IsReloading = false;
    }

    public void CancelReload() => IsReloading = false;

    // Used by ammo crates: adds reserve rounds up to a cap and never lowers an existing reserve.
    public void AddReserve(int rounds, int cap) => Reserve = Mathf.Max(Reserve, Mathf.Min(Reserve + rounds, cap));

    public bool TrySpendShot(float now)
    {
        if (IsReloading || Ammo <= 0 || now < nextShotAt)
            return false;

        Ammo--;
        nextShotAt = now + 1f / shotsPerSecond;
        return true;
    }
}
