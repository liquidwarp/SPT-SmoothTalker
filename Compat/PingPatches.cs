using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Compat;

internal sealed class ReceivePingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(AccessTools.TypeByName("Fika.Core.Main.Factories.PingFactory"), "ReceivePing");

    [PatchPostfix]
    private static void Postfix(Vector3 location)
    {
        if (Settings.Enabled.Value && Settings.PingSuppressionEnabled.Value)
            Voicelines.Local?.Fika.Pings.Add(location, Time.time);
    }
}

internal sealed class PlayerPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(AccessTools.TypeByName("Fika.Core.Main.Factories.PingFactory+PlayerPing"), "Initialize");

    // Fika supplies a Player for outgoing markers and null for incoming ones.
    [PatchPostfix]
    private static void Postfix(object userObject)
    {
        if (!Settings.Enabled.Value || !Settings.EnemySpottedEnabled.Value
            || userObject is not Player target || target == null || target.IsYourPlayer)
            return;

        var voice = Voicelines.Local;
        if (voice == null || (Settings.EnemySpottedOutOfCombatOnly.Value && voice.InCombat)
            || voice.Fika.IsHumanPlayer(target.ProfileId))
            return;

        voice.Play(Settings.EnemySpottedTrigger.Value, requireCombat: false);
    }
}

internal sealed class ClientSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(AccessTools.TypeByName("Fika.Core.Main.PacketHandlers.ClientPacketSender"), "SendPing");

    [PatchPrefix]
    private static bool Prefix(Player ____player, ref DateTime ____lastPingTime)
        => FikaPing.BeforeSend(____player, ref ____lastPingTime);
}

internal sealed class ServerSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(AccessTools.TypeByName("Fika.Core.Main.PacketHandlers.ServerPacketSender"), "SendPing");

    [PatchPrefix]
    private static bool Prefix(Player ____player, ref DateTime ____lastPingTime)
        => FikaPing.BeforeSend(____player, ref ____lastPingTime);
}
