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
    [Range(1, 12)] public int pellets = 1;
    public bool automatic;
    public AudioClip shotSound;
    [Range(10f, 90f)] public float aimFieldOfView = 48f;

    [SerializeField] GameObject modelPrefab;
    [SerializeField] float aimedModelHeight = -0.072f;
    [SerializeField] float muzzleOffset = 0.2f;

    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool IsReloading { get; private set; }
    public Vector3 MuzzlePosition => transform.TransformPoint(Vector3.forward * muzzleOffset);

    Vector3 restPosition;
    Quaternion restRotation;
    float viewKick;
    float nextShotAt;
    float reloadEndsAt;

    public void Initialize()
    {
        Ammo = magazineSize;
        Reserve = startingReserve;
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;

        if (modelPrefab == null)
            return;

        GameObject model = Instantiate(modelPrefab, transform, false);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        if (TryGetComponent<MeshRenderer>(out var placeholder))
            placeholder.enabled = false;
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

    public void AddReserve(int rounds, int cap) => Reserve = Mathf.Max(Reserve, Mathf.Min(Reserve + rounds, cap));

    public bool TrySpendShot(float now)
    {
        if (IsReloading || Ammo <= 0 || now < nextShotAt)
            return false;

        Ammo--;
        nextShotAt = now + 1f / shotsPerSecond;
        viewKick = Mathf.Min(0.11f, 0.02f + recoilDegrees * 0.018f);
        if (Ammo == 0)
            BeginReload(now);
        return true;
    }

    public void AnimateView(float now, float deltaTime, float aimBlend)
    {
        float reloadDip = IsReloading
            ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - (reloadEndsAt - now) / reloadSeconds))
            : 0f;
        Vector3 aimPosition = new Vector3(0f, aimedModelHeight, restPosition.z + 0.04f);
        transform.localPosition = Vector3.Lerp(restPosition, aimPosition, aimBlend) +
            new Vector3(0f, -0.21f * reloadDip, -viewKick);
        transform.localRotation = restRotation * Quaternion.Euler(35f * reloadDip - viewKick * 45f, 0f, 0f);
        viewKick = Mathf.MoveTowards(viewKick, 0f, deltaTime * 0.65f);
    }
}
