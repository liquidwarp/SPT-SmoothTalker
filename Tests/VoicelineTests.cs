using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using NUnit.Framework;
using SmoothTalker.Compat;
using SmoothTalker.Patches;
using UnityEngine;

namespace SmoothTalker.Tests;

public sealed class VoicelineTests
{
    [SetUp]
    public void Defaults()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
        {
            SaveOnConfigSet = false
        };
        Settings.Init(config);
    }

    [Test]
    public void FirstActionHasNoPhantomShotOrCooldown()
    {
        var timing = new VoiceTiming();
        Assert.That(timing.InCombat(0), Is.False);
        Assert.That(timing.CanPlay(0, requireCombat: true), Is.False);
        Assert.That(timing.CanPlay(0, requireCombat: false), Is.True);
        Settings.CombatOnly.Value = false;
        Assert.That(timing.CanPlay(0, requireCombat: true), Is.True);
    }

    [Test]
    public void CombatIncludesTheDeadlineAndRestartsOnEachShot()
    {
        var timing = new VoiceTiming { LastShot = 10 };
        Assert.That(timing.InCombat(12), Is.True);
        Assert.That(timing.InCombat(12.01f), Is.False);
        timing.LastShot = 12;
        Assert.That(timing.InCombat(14), Is.True);
        Settings.CombatTimeout.Value = 1;
        Assert.That(timing.InCombat(14), Is.False);
    }

    [Test]
    public void DelayedKillCanOutlastCombatButStillRespectsPlaybackCooldown()
    {
        var timing = new VoiceTiming { LastShot = 10, LastPlay = 9 };
        Assert.That(timing.CanTrigger(11), Is.True);
        Assert.That(timing.CanTrigger(13), Is.False);
        Assert.That(timing.CanPlay(13, requireCombat: false), Is.False);
        Assert.That(timing.CanPlay(14, requireCombat: false), Is.True);
        Settings.Enabled.Value = false;
        Assert.That(timing.CanPlay(15, requireCombat: false), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ZeroCooldownAllowsTwoCallsAtTheSameTimeUnlessDisabled(bool requireCombat)
    {
        var timing = new VoiceTiming { LastShot = 10, LastPlay = 10 };
        Settings.Cooldown.Value = 0;
        Assert.That(timing.CanPlay(10, requireCombat), Is.True);
        Settings.Enabled.Value = false;
        Assert.That(timing.CanPlay(10, requireCombat), Is.False);
    }

    [Test]
    public void NearMissIncludesTheConfiguredBoundaryAndExcludesBodyHits()
    {
        var shot = new Shot();
        Assert.That(ShotAtPatch.IsNearMiss(shot, new Vector3(3, 4, 0)), Is.True);
        Assert.That(ShotAtPatch.IsNearMiss(shot, new Vector3(3, 4, 1)), Is.False);
        shot.HittedBallisticCollider = (BodyPartCollider)RuntimeHelpers.GetUninitializedObject(typeof(BodyPartCollider));
        Assert.That(ShotAtPatch.IsNearMiss(shot, new Vector3(1, 0, 0)), Is.False);
    }

    [Test]
    public void GrenadeFragmentsAreExcludedFromEitherShotField()
    {
        var grenade = (ThrowWeap)RuntimeHelpers.GetUninitializedObject(typeof(ThrowWeap));
        var offset = new Vector3(1, 0, 0);
        Assert.That(ShotAtPatch.IsNearMiss(new Shot { Ammo = grenade }, offset), Is.False);
        Assert.That(ShotAtPatch.IsNearMiss(new Shot { Weapon = grenade }, offset), Is.False);
    }

    [Test]
    public void SoloWithoutFikaHasNoTeammates()
    {
        var fika = new FikaCompat();
        Assert.That(fika.IsMultiplayer(), Is.False);
        Assert.That(fika.IsHumanPlayer("bot"), Is.False);
    }

    [Test]
    public void RepeatedNearMissesExtendOnlyTheirOwnCooldown()
    {
        var timing = new VoiceTiming();
        Assert.That(timing.TryShotAt(0), Is.True);
        Assert.That(timing.TryShotAt(19), Is.False);
        Assert.That(timing.TryShotAt(20), Is.False);
        Assert.That(timing.CanPlay(21, requireCombat: false), Is.True);
        Assert.That(timing.TryShotAt(40), Is.True);
    }

    [TestCase(WildSpawnType.pmcBEAR, EPhraseTrigger.EnemyDown)]
    [TestCase(WildSpawnType.pmcUSEC, EPhraseTrigger.EnemyDown)]
    [TestCase(WildSpawnType.pmcBot, EPhraseTrigger.EnemyDown)]
    [TestCase(WildSpawnType.assault, EPhraseTrigger.ScavDown)]
    [TestCase(WildSpawnType.marksman, EPhraseTrigger.ScavDown)]
    [TestCase(WildSpawnType.assaultGroup, EPhraseTrigger.ScavDown)]
    [TestCase(WildSpawnType.cursedAssault, EPhraseTrigger.ScavDown)]
    [TestCase(WildSpawnType.bossKilla, EPhraseTrigger.GoodWork)]
    [TestCase(WildSpawnType.followerBully, EPhraseTrigger.GoodWork)]
    [TestCase((WildSpawnType)10000, EPhraseTrigger.GoodWork)]
    public void KillUsesVictimRole(WildSpawnType role, EPhraseTrigger expected)
        => Assert.That(OnKillPatch.TriggerFor(role), Is.EqualTo(expected));

    [Test]
    public void KillSelectionFollowsLiveConfiguration()
    {
        Settings.PmcVoiceTrigger.Value = EPhraseTrigger.None;
        Settings.ScavVoiceTrigger.Value = EPhraseTrigger.Roger;
        Assert.That(OnKillPatch.TriggerFor(WildSpawnType.pmcUSEC), Is.EqualTo(EPhraseTrigger.None));
        Assert.That(OnKillPatch.TriggerFor(WildSpawnType.marksman), Is.EqualTo(EPhraseTrigger.Roger));
    }

    [Test]
    public void ConfirmationUsesThreeDimensionalDistanceAndExcludesExpiredMarkers()
    {
        var pings = new PingHistory();
        pings.Add(new Vector3(1, 1, 1), 5);
        Assert.That(pings.Prune(9.99f), Is.True);
        Assert.That(pings.HasNearby(new Vector3(4, 5, 1)), Is.True);
        Assert.That(pings.HasNearby(new Vector3(4, 5, 2)), Is.False);
        Assert.That(pings.Prune(10), Is.False);
        Assert.That(pings.HasNearby(new Vector3(1, 1, 1)), Is.False);
    }

    [Test]
    public void ReceivingAlonePrunesOldMarkersEvenWhenExpiryChanges()
    {
        var pings = new PingHistory();
        pings.Add(new Vector3(20, 0, 0), 1);
        Settings.PingSuppressionExpiry.Value = 1;
        pings.Add(new Vector3(40, 0, 0), 2);
        pings.Add(new Vector3(60, 0, 0), 3);
        Assert.That(pings.HasNearby(new Vector3(20, 0, 0)), Is.True);
        Assert.That(pings.HasNearby(new Vector3(40, 0, 0)), Is.False);
        Assert.That(pings.HasNearby(new Vector3(60, 0, 0)), Is.True);
    }
}
