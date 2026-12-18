using System.Collections.Generic;
using UnityEngine;

namespace SmoothTalker.Compat;

internal sealed class PingHistory
{
    private readonly List<(Vector3 Position, float Expiry)> _pings = [];

    internal void Add(Vector3 point, float now)
    {
        Prune(now);
        _pings.Add((point, now + Settings.PingSuppressionExpiry.Value));
    }

    internal bool Prune(float now)
    {
        for (int i = _pings.Count - 1; i >= 0; i--)
            if (_pings[i].Expiry <= now)
                _pings.RemoveAt(i);
        return _pings.Count != 0;
    }

    internal bool HasNearby(Vector3 point)
    {
        float radius = Settings.PingSuppressionRadius.Value;
        foreach (var ping in _pings)
            if ((point - ping.Position).sqrMagnitude <= radius * radius)
                return true;
        return false;
    }
}
