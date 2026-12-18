using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using EFT;
using HarmonyLib;

namespace SmoothTalker.Compat;

internal sealed class FikaCompat
{
    public const string Guid = "com.fika.core";

    private static MethodInfo _tryGetCoopHandler;
    private static PropertyInfo _humanPlayers;

    internal static bool Init()
    {
        if (!Chainloader.PluginInfos.ContainsKey(Guid))
            return false;

        var handler = AccessTools.TypeByName("Fika.Core.Main.Components.CoopHandler");
        _tryGetCoopHandler = handler?.GetMethod("TryGetCoopHandler", BindingFlags.Public | BindingFlags.Static);
        _humanPlayers = handler?.GetProperty("HumanPlayers");
        if (_tryGetCoopHandler != null && typeof(IReadOnlyList<Player>).IsAssignableFrom(_humanPlayers?.PropertyType))
            return true;

        Plugin.LogSource.LogWarning("Fika player list unavailable. Fika integration is disabled.");
        return false;
    }

    // CoopHandler keeps one live list for joins and extractions. Only retain it for this raid.
    private IReadOnlyList<Player> _players;
    internal readonly PingHistory Pings = new();

    private IReadOnlyList<Player> Players
    {
        get
        {
            if (_players != null || _tryGetCoopHandler == null || _humanPlayers == null)
                return _players;
            try
            {
                object[] args = [null];
                if ((bool)_tryGetCoopHandler.Invoke(null, args) && args[0] != null)
                    _players = _humanPlayers.GetValue(args[0]) as IReadOnlyList<Player>;
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogDebug($"Could not read Fika players ({ex.GetType().Name}).");
            }
            return _players;
        }
    }

    internal bool IsMultiplayer()
    {
        var players = Players;
        if (players == null)
            return false;

        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player != null && !player.IsYourPlayer && player.HealthController?.IsAlive == true)
                return true;
        }
        return false;
    }

    internal bool IsHumanPlayer(string profileId)
    {
        var players = Players;
        if (players == null)
            return false;

        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            if (player != null && player.ProfileId == profileId)
                return true;
        }
        return false;
    }
}
