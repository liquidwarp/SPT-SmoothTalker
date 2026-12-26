using System;
using SmoothTalker.Compat;

namespace SmoothTalker;

// Keep Unity time and speech at the game boundary.
internal sealed class VoicePlayback(Func<float> clock, Func<EPhraseTrigger, bool> speak, FikaCompat fika = null)
{
    private float _lastShot = float.NegativeInfinity;
    private float _lastPlay = float.NegativeInfinity;
    private float _nextShotAt;
    private EPhraseTrigger _pendingKill = EPhraseTrigger.None;
    private float _killAt;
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

    // Only a newly scheduled line needs the timer. Check combat once, at credit.
    internal bool Kill(EPhraseTrigger trigger)
    {
        if (_pendingKill != EPhraseTrigger.None || !Settings.Enabled.Value || trigger == EPhraseTrigger.None || !CombatAllowed)
            return false;

        float delay = Settings.KillDelay.Value;
        if (delay > 0f)
        {
            _killAt = clock() + delay;
            _pendingKill = trigger;
            return true;
        }

        TryPlay(trigger);
        return false;
    }

    internal void CancelKill() => _pendingKill = EPhraseTrigger.None;

    // Keep ticking only while a line is pending. Time is scaled like WaitForSeconds.
    internal bool TickKill(float now)
    {
        if (_pendingKill == EPhraseTrigger.None)
            return false;
        if (now < _killAt)
            return true;

        var trigger = _pendingKill;
        CancelKill();
        if (Settings.Enabled.Value)
            TryPlay(trigger);
        return _pendingKill != EPhraseTrigger.None;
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
