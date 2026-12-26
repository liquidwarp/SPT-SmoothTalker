using Comfort.Common;
using EFT;
using SmoothTalker.Compat;
using UnityEngine;

namespace SmoothTalker;

internal static class Voicelines
{
    // Play takes this native nullable by value. Reuse its wrapper across calls.
    private static readonly Il2CppSystem.Nullable<int> Importance = 200;
    private static Player _player;
    private static VoicePlayback _local;
    private static KillTimer _timer;

    private static Player MainPlayer
    {
        get
        {
            var world = Singleton<GameWorld>.Instance;
            return world != null ? world.MainPlayer : null;
        }
    }

    internal static VoicePlayback Local => For(MainPlayer);

    internal static void Kill(Player player, EPhraseTrigger trigger)
    {
        if (For(player)?.Kill(trigger) != true)
            return;

        // The default zero delay never adds a component. Subsequent delays reuse it.
        if (_timer == null)
            _timer = player.gameObject.AddComponent<KillTimer>();
        else
            _timer.enabled = true;

        // An already inactive object cannot deliver OnDisable for this request.
        if (_timer == null || !_timer.isActiveAndEnabled)
            _local.CancelKill();
    }

    internal static VoicePlayback For(Player player)
    {
        if (!IsCurrent(player))
            return null;

        if (_player != player)
            Bind(player);

        return _local;
    }

    // Unity equality compares the native players, even through different managed wrappers.
    private static bool IsCurrent(Player player)
        => player != null && player.IsYourPlayer && player == MainPlayer && player.HealthController?.IsAlive == true;

    private static void Bind(Player player)
    {
        if (_local == null)
            GameWorld.OnDispose += Clear;
        else
            Clear();

        _player = player;
        _local = new VoicePlayback(static () => Time.time, Speak, FikaCompat.Create());

        // A delayed kill may resume after death or after the local player has changed.
        bool Speak(EPhraseTrigger trigger)
            => player == _player && IsCurrent(player) && player.Speaker is { } speaker
               && speaker.Play(trigger, player.HealthStatus | ETagStatus.Combat,
                   demand: true, importance: Importance) != null;
    }

    private static void Clear()
    {
        if (_timer != null)
            _timer.enabled = false;
        _timer = null;
        _player = null;
        _local = null;
    }

    // Injected components reuse their original managed instance. Check it directly
    // so a previous player's timer cannot consume or cancel the new player's call.
    private sealed class KillTimer(System.IntPtr pointer) : MonoBehaviour(pointer)
    {
        private void LateUpdate()
        {
            if (!object.ReferenceEquals(this, _timer) || !_local.TickKill(Time.time))
                enabled = false;
        }

        private void OnDisable()
        {
            if (object.ReferenceEquals(this, _timer))
                _local.CancelKill();
        }
    }
}
