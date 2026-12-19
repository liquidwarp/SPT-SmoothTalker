using System;
using System.Collections;
using SmoothTalker.Compat;

namespace SmoothTalker;

// Keep Unity time, speech and coroutine waits at the game boundary.
internal sealed class VoicePlayback(Func<float> clock, Func<EPhraseTrigger, bool> speak,
    Func<float, object> wait, FikaCompat fika = null)
{
    private float _lastShot = float.NegativeInfinity;
    private float _lastPlay = float.NegativeInfinity;
    private float _nextShotAt;
    private bool _killPending;
    internal readonly FikaCompat Fika = fika;

    internal bool InCombat => clock() - _lastShot <= Settings.CombatTimeout.Value;
    private bool CombatAllowed => !Settings.CombatOnly.Value || InCombat;

    internal void MarkShotFired() => _lastShot = clock();

    internal bool TryPlayCombatLine(EPhraseTrigger trigger) => CombatAllowed && TryPlay(trigger);

    internal bool TryPlay(EPhraseTrigger trigger)
    {
        float now = clock();
        if (now - _lastPlay < Settings.Cooldown.Value || !TrySpeak(trigger))
            return false;

        _lastPlay = now;
        return true;
    }

    // Confirmations use Fika's ping cooldown and leave the shared voice cooldown alone.
    internal bool TryConfirmPing()
        => Settings.PingSuppressionEnabled.Value && TrySpeak(Settings.PingSuppressionTrigger.Value);

    private bool TrySpeak(EPhraseTrigger trigger)
        => Settings.Enabled.Value && trigger != EPhraseTrigger.None
           && (!Settings.MultiplayerOnly.Value || Fika?.HasLivingTeammate() == true)
           && speak(trigger);

    // Only delayed kills need a coroutine. Check combat once, when the kill is credited.
    internal IEnumerator Kill(EPhraseTrigger trigger)
    {
        if (_killPending || !Settings.Enabled.Value || trigger == EPhraseTrigger.None || !CombatAllowed)
            return null;

        float delay = Settings.KillDelay.Value;
        if (delay > 0f)
        {
            _killPending = true;
            return DelayedKill(trigger, delay);
        }

        TryPlay(trigger);
        return null;
    }

    private IEnumerator DelayedKill(EPhraseTrigger trigger, float delay)
    {
        yield return wait(delay);
        _killPending = false;
        if (Settings.Enabled.Value)
            TryPlay(trigger);
    }

    internal void ShotAt(int shooterId)
    {
        if (!Settings.Enabled.Value || !Settings.ShotAtEnabled.Value || InCombat || Fika?.IsNonHumanPlayer(shooterId) == false)
            return;

        // Each eligible near miss restarts the quiet period, including suppressed ones.
        float now = clock();
        bool ready = now >= _nextShotAt;
        _nextShotAt = now + Settings.ShotAtCooldown.Value;
        if (ready)
            TryPlay(Settings.ShotAtTrigger.Value);
    }

    internal void EnemySpotted(int targetId)
    {
        if (!Settings.EnemySpottedEnabled.Value || (Settings.EnemySpottedOutOfCombatOnly.Value && InCombat)
            || Fika?.IsNonHumanPlayer(targetId) != true)
            return;

        TryPlay(Settings.EnemySpottedTrigger.Value);
    }
}
