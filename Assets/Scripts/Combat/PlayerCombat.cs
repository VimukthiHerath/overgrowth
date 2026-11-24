using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput), typeof(Health), typeof(PlayerMovement))]
public sealed class PlayerCombat : MonoBehaviour
{
    [SerializeField] Camera viewCamera;
    [SerializeField] HitscanWeapon[] slots;
    [SerializeField] AudioClip reloadSound;
    [SerializeField] AudioClip impactSound;
    [SerializeField] AudioClip throwSound;
    [SerializeField] AudioClip grenadeSound;
    [SerializeField] AudioClip smokeSound;

    Health health;
    PlayerMovement movement;
    PlayerLook look;
    PlayerInteraction interaction;
    InputAction attack;
    InputAction reload;
    InputAction aim;
    InputAction cycleEquipment;
    AudioSource weaponAudio;
    float hipFieldOfView;
    float aimBlend;
    int gunIndex;
    InputAction[] selectSlot;
    bool utilitySelected;
    bool smokeSelected;
    int grenades = 3;
    int smokeCanisters = 3;
    ShotFeedback feedback;
    HitscanWeapon active;
    bool respawnPending;
    bool suppressAttack;

    void Awake()
    {
        health = GetComponent<Health>();
        movement = GetComponent<PlayerMovement>();
        look = GetComponent<PlayerLook>();
        interaction = GetComponent<PlayerInteraction>();
        feedback = new ShotFeedback();
        hipFieldOfView = viewCamera.fieldOfView;
        weaponAudio = gameObject.AddComponent<AudioSource>();
        weaponAudio.playOnAwake = false;
        weaponAudio.spatialBlend = 0f;
        foreach (HitscanWeapon weapon in slots)
            weapon.Initialize();
        Equip(0);
    }

    void OnEnable() => health.Died += OnDied;
    void OnDisable()
    {
        health.Died -= OnDied;
        aimBlend = 0f;
        viewCamera.fieldOfView = hipFieldOfView;
    }
    void OnDestroy() => feedback?.Dispose();

    void Start()
    {
        InputActionMap playerMap = GetComponent<PlayerInput>().actions.FindActionMap("Player", true);
        attack = playerMap.FindAction("Attack", true);
        reload = playerMap.FindAction("Reload", true);
        aim = playerMap.FindAction("Aim", true);
        cycleEquipment = playerMap.FindAction("CycleEquipment", true);
        selectSlot = new[]
        {
            playerMap.FindAction("WeaponSlotOne", true),
            playerMap.FindAction("WeaponSlotTwo", true),
            playerMap.FindAction("WeaponSlotThree", true),
            playerMap.FindAction("WeaponSlotFour", true),
            playerMap.FindAction("WeaponSlotFive", true)
        };
    }

    void Update()
    {
        if (respawnPending)
        {
            Respawn(movement.spawnPoint);
            return;
        }

        if (!health.IsAlive)
            return;

        UpdateEquipmentSelection();

        float now = Time.time;
        if (!utilitySelected)
        {
            active.AdvanceReload(now);
            if (reload.WasPressedThisFrame() || active.Ammo == 0)
            {
                bool wasReloading = active.IsReloading;
                active.BeginReload(now);
                PlayReloadStart(wasReloading);
            }
        }

        bool aiming = !utilitySelected && !active.IsReloading && aim.IsPressed() &&
            (interaction == null || !interaction.IsCarrying);
        aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, Time.deltaTime * 9f);
        float aimedFov = Mathf.Min(hipFieldOfView, active.aimFieldOfView);
        viewCamera.fieldOfView = Mathf.Lerp(hipFieldOfView, aimedFov, aimBlend);
        if (!utilitySelected)
            active.AnimateView(now, Time.deltaTime, aimBlend);

        bool pressed = attack.WasPressedThisFrame();
        if (!attack.IsPressed())
            suppressAttack = false;
        if (pressed && interaction != null && interaction.TryThrowHeld())
            suppressAttack = true;
        if (suppressAttack)
            return;

        if (utilitySelected)
        {
            if (pressed)
                ThrowUtility();
        }
        else if (pressed || (active.automatic && attack.IsPressed()))
        {
            Fire(now);
        }
    }

    void UpdateEquipmentSelection()
    {
        for (int index = 0; index < selectSlot.Length; index++)
        {
            if (!selectSlot[index].WasPressedThisFrame())
                continue;

            if (index < slots.Length)
                Equip(index);
            else
                EquipUtility(utilitySelected ? !smokeSelected : smokeSelected);
            return;
        }

        if (!cycleEquipment.WasPerformedThisFrame())
            return;

        float scroll = cycleEquipment.ReadValue<float>();
        if (Mathf.Abs(scroll) < 0.01f)
            return;

        // Scroll through the four firearms, then grenade and smoke.
        int count = slots.Length + 2;
        int current = utilitySelected ? slots.Length + (smokeSelected ? 1 : 0) : gunIndex;
        int next = (current + (scroll > 0f ? 1 : -1) + count) % count;
        if (next < slots.Length)
            Equip(next);
        else
            EquipUtility(next == slots.Length + 1);
    }

    void PlayReloadStart(bool wasReloading)
    {
        if (!wasReloading && active.IsReloading && reloadSound != null)
            weaponAudio.PlayOneShot(reloadSound, 0.55f);
    }

    void Equip(int index)
    {
        if (index >= slots.Length)
            return;

        if (active != slots[index])
            active?.CancelReload();
        utilitySelected = false;
        gunIndex = index;
        active = slots[index];
        foreach (HitscanWeapon weapon in slots)
            weapon.gameObject.SetActive(weapon == active);
    }

    void EquipUtility(bool smoke)
    {
        active.CancelReload();
        active.gameObject.SetActive(false);
        utilitySelected = true;
        smokeSelected = smoke;
    }

    void ThrowUtility()
    {
        if ((smokeSelected ? smokeCanisters : grenades) <= 0 ||
            !CombatThrowable.TryLaunch(viewCamera, transform, smokeSelected, smokeSelected ? smokeSound : grenadeSound))
            return;

        if (throwSound != null)
            weaponAudio.PlayOneShot(throwSound, 0.55f);
        if (smokeSelected)
            smokeCanisters--;
        else
            grenades--;
    }

    void Fire(float now)
    {
        bool wasReloading = active.IsReloading;
        if (!active.TrySpendShot(now))
            return;

        Transform cameraPose = viewCamera.transform;
        if (active.shotSound != null)
            weaponAudio.PlayOneShot(active.shotSound, 0.7f);
        feedback.Flash(active.MuzzlePosition, cameraPose.rotation);
        PlayReloadStart(wasReloading);
        look?.KickRecoil(active.recoilDegrees);
        SoundBus.Publish(new SoundEvent
        {
            Position = cameraPose.position,
            Loudness = active.loudness,
            Time = now,
            Kind = SoundKind.Gunshot,
            Source = Team.Player
        });

        RaycastHit? primaryImpact = null;
        float closestToAim = float.PositiveInfinity;
        float spreadRadius = Mathf.Tan(active.spreadDegrees * Mathf.Deg2Rad) * Mathf.Lerp(1f, 0.55f, aimBlend);
        for (int i = 0; i < active.pellets; i++)
        {
            Vector2 spread = Random.insideUnitCircle * spreadRadius;
            Vector3 direction = (cameraPose.forward + cameraPose.right * spread.x + cameraPose.up * spread.y).normalized;
            RaycastHit? closest = null;
            foreach (RaycastHit hit in Physics.RaycastAll(cameraPose.position, direction, active.range,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(transform) && (!closest.HasValue || hit.distance < closest.Value.distance))
                    closest = hit;
            }

            if (!closest.HasValue)
                continue;

            RaycastHit impact = closest.Value;
            // A shotgun still damages per pellet, but shows one impact near the centre of the pattern.
            if (spread.sqrMagnitude < closestToAim)
            {
                primaryImpact = impact;
                closestToAim = spread.sqrMagnitude;
            }
            impact.collider.GetComponentInParent<Health>()?.TakeDamage(active.damage, impact.point);
        }

        if (primaryImpact is RaycastHit visibleImpact && visibleImpact.collider != null)
        {
            if (impactSound != null)
                AudioSource.PlayClipAtPoint(impactSound, visibleImpact.point, 0.45f);
            feedback.Impact(visibleImpact);
        }
    }

    void OnDied()
    {
        active.CancelReload();
        respawnPending = true;
    }

    // Ammo crates call this. Returns how many reserve rounds were actually added (0 = already full).
    public int GrantAmmo(float fractionOfStartingReserve, int capMultiplier = 3)
    {
        int added = 0;
        foreach (HitscanWeapon weapon in slots)
        {
            int before = weapon.Reserve;
            weapon.AddReserve(Mathf.CeilToInt(weapon.startingReserve * fractionOfStartingReserve), weapon.startingReserve * capMultiplier);
            added += weapon.Reserve - before;
        }

        // Grenades and smoke canisters: +2 each per crate, capped at 5.
        int utilityRefill = Mathf.CeilToInt(2f * fractionOfStartingReserve);
        int newGrenades = Mathf.Max(grenades, Mathf.Min(grenades + utilityRefill, 5));
        int newSmoke = Mathf.Max(smokeCanisters, Mathf.Min(smokeCanisters + utilityRefill, 5));
        added += (newGrenades - grenades) + (newSmoke - smokeCanisters);
        grenades = newGrenades;
        smokeCanisters = newSmoke;
        return added;
    }

    public void Respawn(Transform spawn)
    {
        respawnPending = false;
        if (spawn == null)
        {
            Debug.LogError("Player respawn needs a PlayerSpawn transform.", this);
            return;
        }

        active.CancelReload();
        suppressAttack = attack != null && attack.IsPressed();
        interaction?.Release(false);
        movement.RespawnAt(spawn);
        look?.ResetAim();
        health.RestoreFull();
        aimBlend = 0f;
        viewCamera.fieldOfView = hipFieldOfView;
    }

    void OnGUI()
    {
        if (active == null)
            return;

        const float margin = 16f;
        GUI.Box(new Rect(margin, Screen.height - 65f, 120f, 48f),
            $"Health\n{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Maximum)}");
        string status = active.IsReloading ? "  Reloading" : active.Ammo == 0 ? "  No ammo" : "";
        string equipment = utilitySelected
            ? $"{(smokeSelected ? "Smoke" : "Grenade")} selected  [5] Switch\nGrenade {grenades}   /   Smoke {smokeCanisters}"
            : $"{active.displayName}{status}\nMagazine {active.Ammo}   /   Reserve {active.Reserve}";
        GUI.Box(new Rect(Screen.width - 260f, Screen.height - 65f, 244f, 48f), equipment);

        Vector2 centre = new Vector2(Screen.width / 2f, Screen.height / 2f);
        GUI.DrawTexture(new Rect(centre.x - 6, centre.y - 1, 12, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(centre.x - 1, centre.y - 6, 2, 12), Texture2D.whiteTexture);
    }
}
