using System.Collections.Generic;
using UnityEngine;

sealed class CombatThrowable : MonoBehaviour
{
    const float BodyRadius = 0.11f;
    bool smoke;
    AudioClip burstSound;
    float burstAt;

    public static bool TryLaunch(Camera view, Transform owner, bool smoke, AudioClip burstSound)
    {
        Vector3 direction = (view.transform.forward + Vector3.up * 0.12f).normalized;
        Vector3 origin = view.transform.position;
        var blockers = Physics.SphereCastAll(origin, BodyRadius, direction, 0.65f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in blockers)
            if (!hit.collider.transform.IsChildOf(owner))
                return false;

        var projectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        projectile.name = smoke ? "Thrown smoke canister" : "Thrown grenade";
        projectile.transform.position = origin + direction * 0.65f;
        projectile.transform.localScale = Vector3.one * (BodyRadius * 2f);

        var renderer = projectile.GetComponent<Renderer>();
        var tint = new MaterialPropertyBlock();
        Color color = smoke ? Color.gray : new Color(0.25f, 0.32f, 0.13f);
        tint.SetColor("_BaseColor", color);
        tint.SetColor("_Color", color);
        renderer.SetPropertyBlock(tint);

        var body = projectile.AddComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = direction * 11f;
        var collider = projectile.GetComponent<Collider>();
        foreach (var ownCollider in owner.GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(collider, ownCollider);

        var payload = projectile.AddComponent<CombatThrowable>();
        payload.smoke = smoke;
        payload.burstSound = burstSound;
        payload.burstAt = Time.time + (smoke ? 1.2f : 2f);
        return true;
    }

    void Update()
    {
        if (Time.time < burstAt)
            return;

        GetComponent<Collider>().enabled = false;
        if (!smoke)
            ApplyGameDamage();

        ShotFeedback.ThrowableBurst(transform.position, smoke);
        if (burstSound != null)
            AudioSource.PlayClipAtPoint(burstSound, transform.position, smoke ? 0.55f : 0.85f);
        Destroy(gameObject);
    }

    void ApplyGameDamage()
    {
        const float radius = 4f;
        var recipients = new Dictionary<Health, float>();
        Vector3 origin = transform.position;
        foreach (var collider in Physics.OverlapSphere(origin, radius, Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
        {
            var health = collider.GetComponentInParent<Health>();
            if (health == null)
                continue;

            Vector3 point = collider.ClosestPoint(origin);
            if (Physics.Linecast(origin, point, out var blocker, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && blocker.collider.GetComponentInParent<Health>() != health)
                continue;

            float damage = Mathf.Lerp(90f, 10f, Vector3.Distance(origin, point) / radius);
            if (!recipients.TryGetValue(health, out float previous) || damage > previous)
                recipients[health] = damage;
        }

        foreach (var hit in recipients)
            hit.Key.TakeDamage(hit.Value, origin);
    }
}

