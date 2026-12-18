using System;
using System.Collections;
using System.Reflection;
using BepInEx.Bootstrap;
using EFT;
using HarmonyLib;

namespace SmoothTalker.Compat;

internal static class FikaCompat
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
        if (_tryGetCoopHandler != null && _humanPlayers != null)
            return true;

        Plugin.LogSource.LogWarning("Fika player list unavailable. Fika integration is disabled.");
        return false;
    }

    // Only reflect the optional Fika API. Its human players derive from EFT.Player.
    private static IList GetHumanPlayers()
    {
        if (_tryGetCoopHandler == null || _humanPlayers == null)
            return null;

        object[] args = [null];
        if ((bool)_tryGetCoopHandler.Invoke(null, args) && args[0] != null)
            return _humanPlayers.GetValue(args[0]) as IList;

        return null;
    }

    internal static bool IsMultiplayer()
    {
        try
        {
            var players = GetHumanPlayers();
            if (players == null)
                return false;

            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i] as Player;
                if (player != null && !player.IsYourPlayer && player.HealthController?.IsAlive == true)
                    return true;
            }
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogDebug($"Could not check Fika multiplayer state ({ex.GetType().Name}).");
        }
        return false;
    }

    internal static bool IsHumanPlayer(string profileId)
    {
        try
        {
            var players = GetHumanPlayers();
            if (players == null)
                return false;

            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i] as Player;
                if (player != null && player.ProfileId == profileId)
                    return true;
            }
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogDebug($"Could not identify Fika player ({ex.GetType().Name}).");
        }
        return false;
    }
}
