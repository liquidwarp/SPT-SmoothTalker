using System;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Compat;

internal sealed class ReceivePingPatch : ModulePatch
{
    private static readonly List<(Vector3 Position, float Expiry)> Pings = [];

    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(AccessTools.TypeByName("Fika.Core.Main.Factories.PingFactory"), "ReceivePing");

    [PatchPostfix]
    private static void Postfix(Vector3 location)
        => Pings.Add((location, Time.time + Settings.PingSuppressionExpiry.Value));

    internal static bool HasNearby(Vector3 point, float radius)
    {
        float now = Time.time;
        float radiusSquared = radius * radius;
        bool found = false;
        for (int i = Pings.Count - 1; i >= 0; i--)
        {
            var ping = Pings[i];
            if (ping.Expiry <= now)
                Pings.RemoveAt(i);
            else if ((point - ping.Position).sqrMagnitude <= radiusSquared)
                found = true;
        }
        return found;
    }
}

internal sealed class ClientSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(AccessTools.TypeByName("Fika.Core.Main.PacketHandlers.ClientPacketSender"), "SendPing");

    [PatchPrefix]
    private static bool Prefix(object __instance) => FikaPing.BeforeSend(__instance);

    [PatchPostfix]
    private static void Postfix(object __instance) => FikaPing.AfterSend(__instance);
}

internal sealed class ServerSendPingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(AccessTools.TypeByName("Fika.Core.Main.PacketHandlers.ServerPacketSender"), "SendPing");

    [PatchPrefix]
    private static bool Prefix(object __instance) => FikaPing.BeforeSend(__instance);

    [PatchPostfix]
    private static void Postfix(object __instance) => FikaPing.AfterSend(__instance);
}
