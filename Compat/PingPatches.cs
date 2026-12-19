using System;
using System.Reflection;
using EFT;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Compat;

internal sealed class ReceivePingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => FikaCompat.ReceivePing;

    [PatchPostfix]
    private static void Postfix(Vector3 location)
    {
        if (Settings.Enabled.Value && Settings.PingSuppressionEnabled.Value)
            Voicelines.Local?.Fika?.Pings.Add(location, Time.time);
    }
}

internal sealed class PlayerPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => FikaCompat.PlayerPing;

    // Fika supplies a Player for outgoing markers and null for incoming ones.
    [PatchPostfix]
    private static void Postfix(object userObject)
    {
        // Fika sends the packet after Initialize returns. A failed callout must not abort the ping.
        try
        {
            if (userObject is Player target && target != null && !target.IsYourPlayer)
                Voicelines.Local?.EnemySpotted(target.ProfileId);
        }
        catch (Exception ex)
        {
            Plugin.LogSource?.LogDebug($"Could not announce spotted enemy ({ex.GetType().Name}).");
        }
    }
}

internal sealed class ClientSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => FikaCompat.ClientSendPing;

    [PatchPrefix]
    private static bool Prefix(Player ____player, ref DateTime ____lastPingTime)
        => FikaPing.BeforeSend(____player, ref ____lastPingTime);
}

internal sealed class ServerSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => FikaCompat.ServerSendPing;

    [PatchPrefix]
    private static bool Prefix(Player ____player, ref DateTime ____lastPingTime)
        => FikaPing.BeforeSend(____player, ref ____lastPingTime);
}
