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
    private float _now;
    private VoicePlayback _voice;
    private readonly List<EPhraseTrigger> _spoken = [];

    [SetUp]
    public void Defaults()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
        {
            SaveOnConfigSet = false
        };
        Settings.Init(config);
        _now = 0;
        _spoken.Clear();
        _voice = Playback(FikaCompat.Create());
    }

    private VoicePlayback Playback(FikaCompat fika)
        => new(() => _now, trigger =>
        {
            _spoken.Add(trigger);
            return true;
        }, fika);

    private static Player Human(string id, bool local = false)
    {
        var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        // Unity's null check treats a zero cached pointer as destroyed. No native calls run here.
        typeof(UnityEngine.Object).GetField("m_CachedPtr", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(player, (IntPtr)1);
        player.Profile = (Profile)RuntimeHelpers.GetUninitializedObject(typeof(Profile));
        player.Profile.Id = id;
        player.IsYourPlayer = local;
        return player;
    }

    [Test]
    public void FirstActionHasNoPhantomShotOrCooldown()
    {
        Assert.That(_voice.InCombat, Is.False);
        Assert.That(_voice.TryPlayCombatLine(EPhraseTrigger.OnWeaponReload), Is.False);
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
        Settings.CombatOnly.Value = false;
        _now = 5;
        Assert.That(_voice.TryPlayCombatLine(EPhraseTrigger.OnWeaponReload), Is.True);
    }

    [Test]
    public void CombatIncludesTheDeadlineAndRestartsOnEachShot()
    {
        _voice.MarkShotFired();
        _now = 2;
        Assert.That(_voice.InCombat, Is.True);
        _now = 2.01f;
        Assert.That(_voice.InCombat, Is.False);
        _now = 3;
        _voice.MarkShotFired();
        _now = 5;
        Assert.That(_voice.InCombat, Is.True);
        Settings.CombatTimeout.Value = 1;
        Assert.That(_voice.InCombat, Is.False);
    }

    [Test]
    public void DelayedKillOutlastsCombatAndKeepsTheFirstCall()
    {
        Settings.KillDelay.Value = 6;
        _voice.MarkShotFired();
        var pending = _voice.Kill(EPhraseTrigger.EnemyDown);
        Assert.That(pending.MoveNext(), Is.True);
        Assert.That(pending.Current, Is.TypeOf<WaitForSeconds>());
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.Null);
        Assert.That(_spoken, Is.Empty);

        _now = 6;
        Assert.That(_voice.InCombat, Is.False);
        Assert.That(pending.MoveNext(), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.EnemyDown }));
    }

    [Test]
    public void DelayedKillChecksCooldownAtPlayback()
    {
        Settings.KillDelay.Value = 6;
        _voice.MarkShotFired();
        _voice.TryPlay(EPhraseTrigger.OnGrenade);
        var pending = _voice.Kill(EPhraseTrigger.EnemyDown);
        Assert.That(pending.MoveNext(), Is.True);
        _now = 5;
        Assert.That(_voice.TryPlay(EPhraseTrigger.Spreadout), Is.True);
        _now = 6;
        Assert.That(pending.MoveNext(), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.OnGrenade, EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void DisablingWhileWaitingDropsTheCallAndReleasesThePendingSlot()
    {
        Settings.KillDelay.Value = 1;
        _voice.MarkShotFired();
        var pending = _voice.Kill(EPhraseTrigger.EnemyDown);
        Assert.That(pending.MoveNext(), Is.True);
        Settings.Enabled.Value = false;
        _now = 1;
        Assert.That(pending.MoveNext(), Is.False);
        Assert.That(_spoken, Is.Empty);
        Settings.Enabled.Value = true;
        Settings.KillDelay.Value = 0;
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.Null);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.ScavDown }));
    }

    [Test]
    public void UnqualifiedKillCannotBeRescuedByALaterShot()
    {
        Settings.KillDelay.Value = 5;
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.Null);
        _voice.MarkShotFired();
        Assert.That(_voice.Kill(EPhraseTrigger.None), Is.Null);
        Assert.That(_spoken, Is.Empty);
    }

    [Test]
    public void ZeroCooldownAllowsTwoCallsAtTheSameTimeUnlessDisabled()
    {
        _voice.MarkShotFired();
        Settings.Cooldown.Value = 0;
        Assert.That(_voice.TryPlayCombatLine(EPhraseTrigger.OnWeaponReload), Is.True);
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
        Settings.Enabled.Value = false;
        Assert.That(_voice.TryPlayCombatLine(EPhraseTrigger.OnWeaponReload), Is.False);
        Assert.That(_voice.TryConfirmPing(), Is.False);
        Assert.That(_spoken, Has.Count.EqualTo(2));
    }

    [Test]
    public void RejectedLinesSpendNoCooldownAndCannotReplaceAPing()
    {
        var voice = new VoicePlayback(() => _now, trigger => trigger == EPhraseTrigger.OnGrenade);
        Assert.That(voice.TryPlay(EPhraseTrigger.OnWeaponReload), Is.False);
        Assert.That(voice.TryConfirmPing(), Is.False);
        Assert.That(voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
    }

    [Test]
    public void ConfirmationsNeitherUseNorRestartTheSharedCooldown()
    {
        _voice.TryPlay(EPhraseTrigger.OnGrenade);
        _now = 4;
        Assert.That(_voice.TryConfirmPing(), Is.True);
        Assert.That(_voice.TryPlay(EPhraseTrigger.ScavDown), Is.False);
        _now = 5;
        Assert.That(_voice.TryPlay(EPhraseTrigger.ScavDown), Is.True);
        Settings.PingSuppressionTrigger.Value = EPhraseTrigger.None;
        Assert.That(_voice.TryConfirmPing(), Is.False);
    }

    [Test]
    public void SoloDoesNotAllocateFikaStateOrPassTheMultiplayerCheck()
    {
        Assert.That(_voice.Fika, Is.Null);
        Settings.MultiplayerOnly.Value = true;
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.False);
        Assert.That(_voice.TryConfirmPing(), Is.False);
        Assert.That(_spoken, Is.Empty);
    }

    [Test]
    public void RepeatedNearMissesExtendOnlyTheirOwnCooldown()
    {
        _voice.ShotAt("bot");
        _now = 19;
        _voice.ShotAt("bot");
        _now = 20;
        _voice.ShotAt("bot");
        _now = 21;
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
        _now = 40;
        _voice.ShotAt("bot");
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.Spreadout, EPhraseTrigger.OnGrenade, EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void MissingFikaRosterSilencesSpottingAndNearMisses()
    {
        var voice = Playback(new FikaCompat());
        voice.EnemySpotted("unknown");
        voice.ShotAt("unknown");
        Assert.That(_spoken, Is.Empty);
        Assert.That(voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
    }

    [Test]
    public void CalloutsResumeWhenTheRosterIsReadyWithoutSpendingCooldown()
    {
        var players = new List<Player>();
        var voice = Playback(new FikaCompat(players));
        voice.ShotAt("unknown");
        players.Add(Human("teammate"));
        voice.EnemySpotted("unknown");
        players.Add(Human("local", local: true));
        voice.EnemySpotted("teammate");
        voice.ShotAt("teammate");
        voice.EnemySpotted(null);
        voice.ShotAt("");
        players.Add(Human(null));
        voice.EnemySpotted("bot");
        voice.ShotAt("bot");
        players.RemoveAt(players.Count - 1);
        Assert.That(_spoken, Is.Empty);

        voice.ShotAt("bot");
        _now = 5;
        voice.EnemySpotted("bot");
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.Spreadout, EPhraseTrigger.OnRepeatedContact }));
    }

    [Test]
    public void NearMissAndSpottingUseTheirOwnCombatRules()
    {
        _voice = Playback(new FikaCompat([Human("local", local: true)]));
        _voice.MarkShotFired();
        Settings.CombatOnly.Value = false;
        _voice.ShotAt("bot");
        _voice.EnemySpotted("bot");
        Assert.That(_spoken, Is.Empty);
        Settings.EnemySpottedOutOfCombatOnly.Value = false;
        _voice.EnemySpotted("bot");
        _now = 5;
        _voice.ShotAt("bot");
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.OnRepeatedContact, EPhraseTrigger.Spreadout }));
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
        Assert.That(pings.HasNearby(new Vector3(4, 5, 1), 9.99f), Is.True);
        Assert.That(pings.HasNearby(new Vector3(4, 5, 2), 9.99f), Is.False);
        Assert.That(pings.HasNearby(new Vector3(1, 1, 1), 10), Is.False);
        Assert.That(pings.HasActivePings(10), Is.False);
    }

    [Test]
    public void ReceivingAlonePrunesOldMarkersEvenWhenExpiryChanges()
    {
        var pings = new PingHistory();
        pings.Add(new Vector3(20, 0, 0), 1);
        Settings.PingSuppressionExpiry.Value = 1;
        pings.Add(new Vector3(40, 0, 0), 2);
        pings.Add(new Vector3(60, 0, 0), 3);
        Assert.That(pings.HasNearby(new Vector3(20, 0, 0), 3), Is.True);
        Assert.That(pings.HasNearby(new Vector3(40, 0, 0), 3), Is.False);
        Assert.That(pings.HasNearby(new Vector3(60, 0, 0), 3), Is.True);
    }
}
