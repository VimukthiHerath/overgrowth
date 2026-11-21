using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput), typeof(Health), typeof(PlayerMovement))]
public sealed class PlayerCombat : MonoBehaviour
{
    [SerializeField] Camera viewCamera;
    [SerializeField] HitscanWeapon[] slots;

    Health health;
    PlayerMovement movement;
    PlayerLook look;
    PlayerInteraction interaction;
    InputAction attack;
    InputAction reload;
    InputAction slotOne;
    InputAction slotTwo;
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
        foreach (HitscanWeapon weapon in slots)
            weapon.Initialize();
        Equip(0);
    }

    void OnEnable() => health.Died += OnDied;
    void OnDisable() => health.Died -= OnDied;
    void OnDestroy() => feedback.Dispose();

    void Start()
    {
        InputActionMap playerMap = GetComponent<PlayerInput>().actions.FindActionMap("Player", true);
        attack = playerMap.FindAction("Attack", true);
        reload = playerMap.FindAction("Reload", true);
        slotOne = playerMap.FindAction("WeaponSlotOne", true);
        slotTwo = playerMap.FindAction("WeaponSlotTwo", true);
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

        if (slotOne.WasPressedThisFrame())
            Equip(0);
        else if (slotTwo.WasPressedThisFrame())
            Equip(1);

        float now = Time.time;
        active.AdvanceReload(now);
        if (reload.WasPressedThisFrame())
            active.BeginReload(now);

        if (!attack.IsPressed())
            suppressAttack = false;

        if (attack.WasPressedThisFrame() && interaction != null && interaction.TryThrowHeld())
            suppressAttack = true;

        if (!suppressAttack && (attack.WasPressedThisFrame() || (active.automatic && attack.IsPressed())))
            Fire(now);
    }

    void Equip(int index)
    {
        if (index >= slots.Length || active == slots[index])
            return;

        active?.CancelReload();
        active = slots[index];
        foreach (HitscanWeapon weapon in slots)
            weapon.gameObject.SetActive(weapon == active);
    }

    void Fire(float now)
    {
        if (!active.TrySpendShot(now))
            return;

        Transform cameraPose = viewCamera.transform;
        Vector2 spread = Random.insideUnitCircle * Mathf.Tan(active.spreadDegrees * Mathf.Deg2Rad);
        Vector3 direction = (cameraPose.forward + cameraPose.right * spread.x + cameraPose.up * spread.y).normalized;
        RaycastHit? closest = null;
        foreach (RaycastHit hit in Physics.RaycastAll(cameraPose.position, direction, active.range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(transform) && (!closest.HasValue || hit.distance < closest.Value.distance))
                closest = hit;
        }

        feedback.Flash(active.transform.TransformPoint(0f, 0f, 0.65f), active.shotSound);
        look?.KickRecoil(active.recoilDegrees);
        SoundBus.Publish(new SoundEvent
        {
            Position = cameraPose.position,
            Loudness = active.loudness,
            Time = now,
            Kind = SoundKind.Gunshot,
            Source = Team.Player
        });

        if (closest.HasValue)
        {
            RaycastHit hit = closest.Value;
            feedback.Impact(hit);
            hit.collider.GetComponentInParent<Health>()?.TakeDamage(active.damage, hit.point);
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
    }

    void OnGUI()
    {
        if (active == null)
            return;

        const float margin = 16f;
        GUI.Box(new Rect(margin, Screen.height - 65f, 120f, 48f),
            $"Health\n{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Maximum)}");
        string status = active.IsReloading ? "  Reloading" : active.Ammo == 0 && active.Reserve > 0 ? "  [R] Reload" : "";
        GUI.Box(new Rect(Screen.width - 236f, Screen.height - 65f, 220f, 48f),
            $"{active.displayName}{status}\n{active.Ammo} / {active.Reserve}");

        Vector2 centre = new Vector2(Screen.width / 2f, Screen.height / 2f);
        GUI.DrawTexture(new Rect(centre.x - 6, centre.y - 1, 12, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(centre.x - 1, centre.y - 6, 2, 12), Texture2D.whiteTexture);
    }
}
