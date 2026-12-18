using System.Collections;
using Comfort.Common;
using EFT;
using SmoothTalker.Compat;
using UnityEngine;

namespace SmoothTalker;

internal static class Voicelines
{
    private static bool _killVoicelinePending;
    private static float _lastPlayTime;
    private static float _lastShotTime;

    internal static bool InCombat
        => Time.time - _lastShotTime <= Settings.CombatTimeout.Value;

    internal static void MarkShotFired()
    {
        _lastShotTime = Time.time;
    }

    internal static void TryPlayKillVoiceline(EPhraseTrigger trigger)
    {
        if (!Settings.Enabled.Value)
            return;

        if (Plugin.Instance == null)
            return;

        if (_killVoicelinePending)
            return;

        if (Settings.KillDelay.Value <= 0f)
        {
            TryPlayKillVoicelineImmediate(trigger);
            return;
        }

        _killVoicelinePending = true;
        Plugin.Instance.StartCoroutine(DelayedKillVoicelineCoroutine(trigger));
    }

    internal static void TryPlayVoiceline(Player player, EPhraseTrigger trigger, bool requireCombat = true)
    {
        if (!Settings.Enabled.Value)
            return;

        if (Settings.MultiplayerOnly.Value && !FikaCompat.IsMultiplayer())
            return;

        if (requireCombat && Settings.CombatOnly.Value && !InCombat)
            return;

        if (Time.time - _lastPlayTime < Settings.Cooldown.Value)
            return;

        if (player == null || player.Speaker == null)
            return;

        player.Speaker.Play(
            trigger,
            player.HealthStatus | ETagStatus.Combat,
            true,
            200);

        _lastPlayTime = Time.time;
    }

    internal static void PlayPingSuppressionVoiceline(Player player)
    {
        if (player == null || player.Speaker == null)
            return;

        player.Speaker.Play(
            Settings.PingSuppressionTrigger.Value,
            player.HealthStatus | ETagStatus.Combat,
            true,
            200);
    }

    private static void TryPlayKillVoicelineImmediate(EPhraseTrigger trigger)
    {
        if (!Singleton<GameWorld>.Instantiated)
            return;

        Player mainPlayer = Singleton<GameWorld>.Instance.MainPlayer;
        if (mainPlayer == null)
            return;

        TryPlayVoiceline(mainPlayer, trigger, requireCombat: true);
    }

    private static IEnumerator DelayedKillVoicelineCoroutine(EPhraseTrigger trigger)
    {
        yield return new WaitForSeconds(Settings.KillDelay.Value);

        _killVoicelinePending = false;
        TryPlayKillVoicelineImmediate(trigger);
    }

    internal static bool IsLocalPlayer(Player player)
    {
        if (player == null || !Singleton<GameWorld>.Instantiated)
            return false;

        Player mainPlayer = Singleton<GameWorld>.Instance.MainPlayer;
        return mainPlayer != null && player.ProfileId == mainPlayer.ProfileId;
    }
}
