using System.Collections;
using NUnit.Framework;
using Overgrowth.Medic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

public class MedicIntegrationTests
{
    GameObject floor, allyObject, medicObject, enemy, wall;
    [UnityTearDown] public IEnumerator Cleanup()
    {
        Object.Destroy(medicObject); Object.Destroy(allyObject); Object.Destroy(enemy);
        Object.Destroy(wall); Object.Destroy(floor);
        yield return null;
    }

    void Build()
    {
        floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(0, -0.5f, 0);
        floor.transform.localScale = new Vector3(40, 1, 30);
        var surface = floor.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        allyObject = new GameObject("Ally");
        allyObject.transform.position = new Vector3(5, 0, 0);
        allyObject.AddComponent<MedicHealth>().Damage(60);
        medicObject = new GameObject("Medic");
        medicObject.transform.position = Vector3.zero;
        medicObject.AddComponent<NavMeshAgent>().speed = 6f;
        medicObject.AddComponent<MedicHealth>();
        var medic = medicObject.AddComponent<MedicAgent>();
        medic.followTarget = allyObject.transform;
    }

    [UnityTest] public IEnumerator MedicApproachesAndHealsWithCooldown()
    {
        Build();
        var medic = medicObject.GetComponent<MedicAgent>();
        float timeout = Time.time + 7f;
        while (medic.TreatmentsGiven == 0 && Time.time < timeout) yield return null;
        Assert.AreEqual(1, medic.TreatmentsGiven, "Medic must reach and treat its ally.");
        Assert.AreEqual(65, allyObject.GetComponent<MedicHealth>().Current);
        yield return new WaitForSeconds(0.5f);
        Assert.AreEqual(1, medic.TreatmentsGiven, "Cooldown prevents frame-by-frame healing.");
    }

    [UnityTest] public IEnumerator MedicRetreatsFromThreatAndStopsWhenDead()
    {
        Build();
        enemy = new GameObject("Threat");
        enemy.transform.position = Vector3.forward;
        enemy.AddComponent<MedicThreat>();
        var medic = medicObject.GetComponent<MedicAgent>();
        yield return new WaitForSeconds(0.4f);
        Assert.AreEqual(MedicAction.Retreat, medic.CurrentAction);
        yield return new WaitForSeconds(0.7f);
        Assert.Greater(Vector3.Distance(medicObject.transform.position, enemy.transform.position), 1.2f);
        medicObject.GetComponent<MedicHealth>().Damage(1000);
        yield return null;
        Assert.AreEqual(MedicAction.Idle, medic.CurrentAction);
        Assert.IsTrue(medicObject.GetComponent<NavMeshAgent>().isStopped);
    }

    [UnityTest] public IEnumerator UnreachableAndEnemyPatientsAreNotTreated()
    {
        Build();
        allyObject.transform.position = new Vector3(100, 0, 0);
        enemy = new GameObject("Wounded enemy");
        var enemyHealth = enemy.AddComponent<MedicHealth>();
        enemyHealth.team = 1; enemyHealth.Damage(90);
        yield return new WaitForSeconds(0.6f);
        Assert.Zero(medicObject.GetComponent<MedicAgent>().TreatmentsGiven);
        Assert.AreEqual(10, enemyHealth.Current);
    }

    [UnityTest] public IEnumerator WallBlocksTreatmentEvenInsideHealRange()
    {
        Build();
        allyObject.transform.position = new Vector3(2, 0, 0);
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(1, 1, 0);
        wall.transform.localScale = new Vector3(0.2f, 3, 10);
        // Isolate visibility: this wall is intentionally not baked into the navigation surface.
        medicObject.GetComponent<NavMeshAgent>().speed = 0f;
        Physics.SyncTransforms();
        yield return new WaitForSeconds(0.6f);
        Assert.Zero(medicObject.GetComponent<MedicAgent>().TreatmentsGiven);
    }
}
