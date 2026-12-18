namespace SmoothTalker;

internal sealed class VoiceTiming
{
    internal float LastShot = float.NegativeInfinity;
    internal float LastPlay = float.NegativeInfinity;
    private float _nextShotAt;

    internal bool InCombat(float now) => now - LastShot <= Settings.CombatTimeout.Value;

    internal bool CanTrigger(float now)
        => Settings.Enabled.Value && (!Settings.CombatOnly.Value || InCombat(now));

    internal bool CanPlay(float now, bool requireCombat)
        => (requireCombat ? CanTrigger(now) : Settings.Enabled.Value) && now - LastPlay >= Settings.Cooldown.Value;

    // Each eligible near miss restarts the quiet period, even during cooldown.
    internal bool TryShotAt(float now)
    {
        bool ready = now >= _nextShotAt;
        _nextShotAt = now + Settings.ShotAtCooldown.Value;
        return ready;
    }
}
