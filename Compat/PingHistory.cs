using System.Collections.Generic;
using System.Numerics;

namespace SmoothTalker.Compat;

internal sealed class PingHistory
{
    private readonly List<(Vector3 Position, float Expiry)> _pings = [];

    internal void Add(Vector3 point, float now)
    {
        Prune(now);
        _pings.Add((point, now + Settings.PingSuppressionExpiry.Value));
    }

    private void Prune(float now)
    {
        for (int i = _pings.Count - 1; i >= 0; i--)
            if (_pings[i].Expiry <= now)
                _pings.RemoveAt(i);
    }

    internal bool HasActivePings(float now)
    {
        Prune(now);
        return _pings.Count != 0;
    }

    internal bool HasNearby(Vector3 point, float now)
    {
        float radius = Settings.PingSuppressionRadius.Value;
        foreach (var ping in _pings)
            if (ping.Expiry > now && Vector3.DistanceSquared(point, ping.Position) <= radius * radius)
                return true;
        return false;
    }
}
