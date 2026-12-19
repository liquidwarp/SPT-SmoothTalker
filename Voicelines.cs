using Comfort.Common;
using EFT;
using SmoothTalker.Compat;
using UnityEngine;

namespace SmoothTalker;

internal static class Voicelines
{
    private static Player _player;
    private static VoicePlayback _local;

    private static Player MainPlayer => Singleton<GameWorld>.Instantiated
        ? Singleton<GameWorld>.Instance.MainPlayer : null;

    internal static VoicePlayback Local => For(MainPlayer);

    internal static VoicePlayback For(Player player)
    {
        if (!IsCurrent(player))
            return null;

        if (!ReferenceEquals(_player, player))
            Bind(player);

        return _local;
    }

    private static bool IsCurrent(Player player)
        => player != null && player.IsYourPlayer && ReferenceEquals(player, MainPlayer)
           && player.HealthController?.IsAlive == true;

    private static void Bind(Player player)
    {
        if (_local == null)
            GameWorld.OnDispose += Clear;

        _player = player;
        _local = new VoicePlayback(static () => Time.time, Speak, FikaCompat.Create());

        // A delayed kill may resume after death or after the local player has changed.
        bool Speak(EPhraseTrigger trigger)
            => ReferenceEquals(player, _player) && IsCurrent(player) && player.Speaker != null
               && player.Speaker.Play(trigger, player.HealthStatus | ETagStatus.Combat,
                   demand: true, importance: 200) != null;
    }

    private static void Clear()
    {
        _player = null;
        _local = null;
    }
}
