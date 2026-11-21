using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

sealed class ShotFeedback : IDisposable
{
    const int MaximumMarks = 64;
    readonly Queue<GameObject> marks = new();
    readonly Material scorch;
    readonly Material flash;
    readonly Material dust;
    readonly Mesh disc;

    public ShotFeedback()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        scorch = MakeMaterial(shader, new Color(0.07f, 0.055f, 0.04f));
        flash = MakeMaterial(shader, new Color(1f, 0.63f, 0.12f) * 2f);
        dust = MakeMaterial(shader, new Color(0.65f, 0.53f, 0.38f));
        disc = MakeDisc();
    }

    public void Flash(Vector3 position, AudioClip sound)
    {
        if (sound != null)
            AudioSource.PlayClipAtPoint(sound, position);

        if (flash == null)
            return;

        var spark = new GameObject("Muzzle flash");
        spark.transform.position = position;
        var light = spark.AddComponent<Light>();
        light.color = new Color(1f, 0.6f, 0.15f);
        light.range = 2f;
        light.intensity = 3f;
        var glow = CreateMark("Muzzle glow", flash, spark.transform);
        glow.transform.localScale = Vector3.one * 0.12f;
        // Two perpendicular faces make the flash visible off-axis.
        glow.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var side = CreateMark("Muzzle glow side", flash, spark.transform);
        side.transform.localScale = glow.transform.localScale;
        side.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        Object.Destroy(spark, 0.045f);
    }

    public void Impact(RaycastHit hit)
    {
        if (scorch == null)
            return;

        while (marks.Count >= MaximumMarks)
            Object.Destroy(marks.Dequeue());

        var mark = CreateMark("Bullet-hole decal", scorch, null);
        mark.transform.SetPositionAndRotation(hit.point + hit.normal * 0.006f, Quaternion.LookRotation(hit.normal));
        mark.transform.localScale = Vector3.one * 0.05f;
        mark.transform.SetParent(hit.collider.transform, true);
        marks.Enqueue(mark);
        Object.Destroy(mark, 20f);

        var burst = new GameObject("Bullet impact");
        burst.transform.SetPositionAndRotation(hit.point + hit.normal * 0.018f, Quaternion.LookRotation(hit.normal));
        var particles = burst.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.055f);
        main.gravityModifier = 0.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = 0;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.01f;
        shape.angle = 45f;
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = dust;
        particles.Play();
        particles.Emit(8);
        Object.Destroy(burst, 0.3f);
    }

    GameObject CreateMark(string name, Material material, Transform parent)
    {
        var mark = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        mark.transform.SetParent(parent, false);
        mark.GetComponent<MeshFilter>().sharedMesh = disc;
        var renderer = mark.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return mark;
    }

    static Material MakeMaterial(Shader shader, Color color)
    {
        if (shader == null)
            return null;

        var material = new Material(shader);
        material.color = color;
        return material;
    }

    static Mesh MakeDisc()
    {
        const int sides = 12;
        var vertices = new Vector3[sides + 1];
        var triangles = new int[sides * 3];

        for (int i = 0; i < sides; i++)
        {
            float angle = i * (2f * Mathf.PI / sides);
            float radius = i % 2 == 0 ? 0.5f : 0.4f;
            vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            triangles[3 * i] = 0;
            triangles[3 * i + 1] = i + 1;
            triangles[3 * i + 2] = (i + 1) % sides + 1;
        }

        var mesh = new Mesh { name = "Impact disc", vertices = vertices, triangles = triangles };
        mesh.RecalculateNormals();
        return mesh;
    }

    public void Dispose()
    {
        while (marks.Count > 0)
            Object.Destroy(marks.Dequeue());
        Object.Destroy(scorch);
        Object.Destroy(flash);
        Object.Destroy(dust);
        Object.Destroy(disc);
    }
}
