using NUnit.Framework;
using Overgrowth.Medic;
using UnityEngine;

public class MedicTests
{
    [Test] public void TriagePrioritizesCriticalPatientAtEqualDistance()
    { Assert.Greater(MedicUtility.Heal(0.2f, 4, 0, true), MedicUtility.Heal(0.7f, 4, 0, true)); }
    [Test] public void DistanceAndDangerReduceTreatmentUtility()
    {
        float safe = MedicUtility.Heal(0.3f, 2, 0, true);
        Assert.Greater(safe, MedicUtility.Heal(0.3f, 20, 0, true));
        Assert.Greater(safe, MedicUtility.Heal(0.3f, 2, 0.8f, true));
    }
    [Test] public void DeadFullAndCooldownPatientsAreIneligible()
    {
        Assert.Zero(MedicUtility.Heal(0, 0, 0, true));
        Assert.Zero(MedicUtility.Heal(1, 0, 0, true));
        Assert.Zero(MedicUtility.Heal(0.2f, 0, 0, false));
    }
    [Test] public void SevereThreatWinsOverHealingAndFollowing()
    {
        float retreat = MedicUtility.Retreat(0.95f, 0.4f);
        Assert.Greater(retreat, MedicUtility.Heal(0.1f, 2, 0.95f, true));
        Assert.Greater(retreat, MedicUtility.Follow(20, 3));
    }
    [Test] public void HysteresisRejectsSmallFluctuationsButReleasesInvalidAction()
    {
        Assert.IsFalse(MedicUtility.ShouldSwitch(0.52f, 0.5f, 0.06f));
        Assert.IsTrue(MedicUtility.ShouldSwitch(0.7f, 0.5f, 0.06f));
        Assert.IsTrue(MedicUtility.ShouldSwitch(0.1f, 0f, 0.06f));
    }
    [Test] public void FollowStopsWithinPersonalSpace()
    { Assert.Zero(MedicUtility.Follow(2, 3)); Assert.Greater(MedicUtility.Follow(10, 3), 0); }
    [Test] public void HealthClampsHealingAndDoesNotResurrect()
    {
        var actor = new GameObject("Health test");
        try
        {
            var hp = actor.AddComponent<MedicHealth>();
            hp.Damage(40); Assert.AreEqual(60, hp.Current);
            Assert.AreEqual(40, hp.Heal(200)); Assert.AreEqual(100, hp.Current);
            hp.Damage(-20); Assert.AreEqual(100, hp.Current);
            hp.Damage(1000); Assert.IsFalse(hp.IsAlive);
            Assert.Zero(hp.Heal(100)); Assert.Zero(hp.Current);
        }
        finally { Object.DestroyImmediate(actor); }
    }
}
