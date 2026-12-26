using System.Numerics;
using System.Reflection;
using BepInEx.Configuration;
using EFT;
using NUnit.Framework;
using SmoothTalker.Compat;
using SmoothTalker.Patches;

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
        _voice = Playback(null);
    }

    private VoicePlayback Playback(FikaCompat fika)
        => new(() => _now, trigger =>
        {
            _spoken.Add(trigger);
            return true;
        }, fika);

    private sealed class TestFika : FikaCompat
    {
        internal readonly List<(int RaidId, bool IsLocal)> Humans = [];
        protected override int HumanCount => Humans.Count;
        protected override (int RaidId, bool IsLocal) HumanAt(int index) => Humans[index];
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

    [TestCase(typeof(ShotFiredPatch), "Prefix")]
    [TestCase(typeof(RocketShotPatch), "Prefix")]
    [TestCase(typeof(FlareShotPatch), "Prefix")]
    [TestCase(typeof(ReloadPatch), "Postfix")]
    [TestCase(typeof(DryShotPatch), "Postfix")]
    [TestCase(typeof(OnKillPatch), "Postfix")]
    public void DisabledHooksReturnBeforeReadingTheGameInstance(Type patch, string method)
    {
        Settings.OutOfAmmoEnabled.Value = true;
        Settings.Enabled.Value = false;

        // A null instance makes any access to the native controller or player fail offline.
        var hook = patch.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic);
        Assert.DoesNotThrow(() => hook.Invoke(null, new object[hook.GetParameters().Length]));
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
        Assert.That(_voice.Kill(EPhraseTrigger.EnemyDown), Is.True);
        Settings.KillDelay.Value = 0;
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.False);
        Assert.That(_voice.TickKill(_now), Is.True);
        _now = 5.99f;
        Assert.That(_voice.TickKill(_now), Is.True);
        Assert.That(_spoken, Is.Empty);

        _now = 6;
        Assert.That(_voice.InCombat, Is.False);
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.EnemyDown }));
    }

    [Test]
    public void DelayedKillChecksCooldownAtPlayback()
    {
        Settings.KillDelay.Value = 6;
        _voice.MarkShotFired();
        _voice.TryPlay(EPhraseTrigger.OnGrenade);
        Assert.That(_voice.Kill(EPhraseTrigger.EnemyDown), Is.True);
        _now = 5;
        Assert.That(_voice.TryPlay(EPhraseTrigger.Spreadout), Is.True);
        _now = 6;
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.OnGrenade, EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void DisablingWhileWaitingDropsTheCallAndReleasesThePendingSlot()
    {
        _voice = new VoicePlayback(() =>
        {
            Assert.That(Settings.Enabled.Value, Is.True, "Disabled playback should skip the Unity clock.");
            return _now;
        }, trigger =>
        {
            _spoken.Add(trigger);
            return true;
        });
        Settings.KillDelay.Value = 1;
        _voice.MarkShotFired();
        Assert.That(_voice.Kill(EPhraseTrigger.EnemyDown), Is.True);
        Settings.Enabled.Value = false;
        _now = 1;
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_spoken, Is.Empty);
        Settings.Enabled.Value = true;
        Settings.KillDelay.Value = 0;
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.ScavDown }));
    }

    [Test]
    public void CancellationReleasesTheSlotAndReschedulingUsesANewDeadline()
    {
        Settings.KillDelay.Value = 3;
        _voice.MarkShotFired();
        Assert.That(_voice.Kill(EPhraseTrigger.EnemyDown), Is.True);
        _voice.CancelKill();
        _now = 1;
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.True);
        _now = 3;
        Assert.That(_voice.TickKill(_now), Is.True);
        _now = 4.1f;
        Assert.That(_voice.TickKill(_now), Is.False);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.ScavDown }));
    }

    [Test]
    public void RepeatedDelayedKillsReuseManagedState()
    {
        Settings.KillDelay.Value = 1;
        Settings.CombatOnly.Value = false;
        Settings.Cooldown.Value = 0;
        int played = 0;
        var voice = new VoicePlayback(() => _now, _ => { played++; return true; });
        void Cycle()
        {
            voice.Kill(EPhraseTrigger.EnemyDown);
            voice.TickKill(_now);
            voice.TickKill(++_now);
        }

        Cycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
            Cycle();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(played, Is.EqualTo(1001));
        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void UnqualifiedKillCannotBeRescuedByALaterShot()
    {
        Settings.KillDelay.Value = 5;
        Assert.That(_voice.Kill(EPhraseTrigger.ScavDown), Is.False);
        _voice.MarkShotFired();
        Assert.That(_voice.Kill(EPhraseTrigger.None), Is.False);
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
    public void DisabledConfirmationLeavesFikaInControl()
    {
        var lastPing = DateTime.MinValue;
        Settings.PingSuppressionTrigger.Value = EPhraseTrigger.None;
        Assert.That(FikaPing.BeforeSend(null, ref lastPing), Is.True);
        Assert.That(lastPing, Is.EqualTo(DateTime.MinValue));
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
    public void MultiplayerOnlyBlocksVoiceAndConfirmationsWithoutFika()
    {
        Settings.MultiplayerOnly.Value = true;
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.False);
        Assert.That(_voice.TryConfirmPing(), Is.False);
        Assert.That(_spoken, Is.Empty);
    }

    [Test]
    public void RepeatedNearMissesExtendOnlyTheirOwnCooldown()
    {
        _voice.ShotAt(42);
        _now = 19;
        _voice.ShotAt(42);
        _now = 20;
        _voice.ShotAt(42);
        _now = 21;
        Assert.That(_voice.TryPlay(EPhraseTrigger.OnGrenade), Is.True);
        _now = 40;
        _voice.ShotAt(42);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.Spreadout, EPhraseTrigger.OnGrenade, EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void SoloAllowsNearMissesButCannotSpotViaFika()
    {
        _voice.EnemySpotted(42);
        _voice.ShotAt(42);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void UncertainAndFriendlyCalloutsSpendNeitherCooldown()
    {
        var fika = new TestFika();
        var voice = Playback(fika);

        void CheckSilent(int raidId)
        {
            voice.EnemySpotted(raidId);
            voice.ShotAt(raidId);
            Assert.That(_spoken, Is.Empty);
        }

        CheckSilent(42);
        fika.Humans.Add((2, false));
        CheckSilent(42);
        fika.Humans.Add((1, true));
        CheckSilent(1);
        CheckSilent(2);
        CheckSilent(0);
        fika.Humans.Add(default);
        CheckSilent(42);

        fika.Humans.RemoveAt(2);
        voice.ShotAt(42);
        _now = 5;
        voice.EnemySpotted(42);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.Spreadout, EPhraseTrigger.OnRepeatedContact }));
    }

    [Test]
    public void NearMissAndSpottingUseTheirOwnCombatRules()
    {
        _voice = Playback(new TestFika { Humans = { (1, true) } });
        _voice.MarkShotFired();
        Settings.CombatOnly.Value = false;
        _voice.ShotAt(42);
        _voice.EnemySpotted(42);
        Assert.That(_spoken, Is.Empty);
        Settings.EnemySpottedOutOfCombatOnly.Value = false;
        _voice.EnemySpotted(42);
        _now = 5;
        _voice.ShotAt(42);
        Assert.That(_spoken, Is.EqualTo(new[] { EPhraseTrigger.OnRepeatedContact, EPhraseTrigger.Spreadout }));
    }

    [Test]
    public void NearMissIncludesTheConfiguredBoundary()
    {
        Assert.That(ShotAtPatch.InRange(25f), Is.True);
        Assert.That(ShotAtPatch.InRange(26f), Is.False);
    }

    private readonly record struct ShotDetails(bool GrenadeAmmo = false, bool GrenadeWeapon = false,
        bool HitBody = false) : ShotAtPatch.IShotDetails;

    [Test]
    public void NearMissExcludesBodyHitsAndGrenadeFragmentsFromEitherField()
    {
        Assert.That(ShotAtPatch.IsNearMiss(new ShotDetails()), Is.True);
        Assert.That(ShotAtPatch.IsNearMiss(new ShotDetails(HitBody: true)), Is.False);
        Assert.That(ShotAtPatch.IsNearMiss(new ShotDetails(GrenadeAmmo: true)), Is.False);
        Assert.That(ShotAtPatch.IsNearMiss(new ShotDetails(GrenadeWeapon: true)), Is.False);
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
