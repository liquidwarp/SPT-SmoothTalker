using System.Collections;
using Comfort.Common;
using EFT;
using SmoothTalker.Compat;
using UnityEngine;

namespace SmoothTalker;

internal sealed class Voicelines
{
    private static Voicelines _local;
    private readonly Player _player;
    private readonly VoiceTiming _timing = new();
    private bool _killPending;

    private Voicelines(Player player) => _player = player;

    internal static Voicelines Local => Singleton<GameWorld>.Instantiated
        ? For(Singleton<GameWorld>.Instance.MainPlayer) : null;

    internal static Voicelines For(Player player)
    {
        if (player == null || !player.IsYourPlayer || !Singleton<GameWorld>.Instantiated
            || player != Singleton<GameWorld>.Instance.MainPlayer || player.HealthController?.IsAlive != true)
            return null;

        if (_local == null)
            GameWorld.OnDispose += Clear;
        if (_local == null || !ReferenceEquals(_local._player, player))
            _local = new Voicelines(player);
        return _local;
    }

    private static void Clear() => _local = null;

    internal readonly FikaCompat Fika = new();

    internal bool InCombat => _timing.InCombat(Time.time);
    internal void MarkShotFired() => _timing.LastShot = Time.time;

    internal void Kill(EPhraseTrigger trigger)
    {
        // Combat qualifies the kill when credited, even if the delay exceeds Combat Timeout.
        if (_killPending || trigger == EPhraseTrigger.None || !_timing.CanTrigger(Time.time))
            return;

        float delay = Settings.KillDelay.Value;
        if (delay <= 0f)
        {
            Play(trigger, requireCombat: false);
            return;
        }

        _killPending = true;
        _player.StartCoroutine(DelayedKill(trigger, delay));
    }

    private IEnumerator DelayedKill(EPhraseTrigger trigger, float delay)
    {
        yield return new WaitForSeconds(delay);
        _killPending = false;
        if (ReferenceEquals(this, Local))
            Play(trigger, requireCombat: false);
    }

    internal void ShotAt(string shooter)
    {
        if (InCombat || shooter == _player.ProfileId || Fika.IsHumanPlayer(shooter))
            return;

        if (_timing.TryShotAt(Time.time))
            Play(Settings.ShotAtTrigger.Value, requireCombat: false);
    }

    internal void Play(EPhraseTrigger trigger, bool requireCombat = true)
    {
        float now = Time.time;
        if (_timing.CanPlay(now, requireCombat) && TrySpeak(trigger))
            _timing.LastPlay = now;
    }

    // A confirmation replaces a ping and uses Fika's own cooldown.
    internal bool TrySpeak(EPhraseTrigger trigger)
        => Settings.Enabled.Value && trigger != EPhraseTrigger.None && _player.Speaker != null
           && (!Settings.MultiplayerOnly.Value || Fika.IsMultiplayer())
           && _player.Speaker.Play(trigger, _player.HealthStatus | ETagStatus.Combat, true, 200) != null;
}
