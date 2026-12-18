using System;
using System.Reflection;
using Comfort.Common;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace SmoothTalker.Compat;

internal static class FikaPing
{
    private static readonly Type Globals = AccessTools.TypeByName("Fika.Core.Main.Utils.FikaGlobals");
    private static readonly FieldInfo Range = AccessTools.Field(Globals, "PingRange");
    private static readonly FieldInfo Mask = AccessTools.Field(Globals, "PingMask");
    private static readonly Type FreeCamera = AccessTools.TypeByName("Fika.Core.Main.FreeCamera.FreeCameraController");
    private static readonly PropertyInfo Active = FreeCamera?.GetProperty("IsScriptActive");

    internal static bool BeforeSend(Player player, ref DateTime lastPingTime)
    {
        if (!Settings.Enabled.Value || !Settings.PingSuppressionEnabled.Value)
            return true;

        var voice = Voicelines.For(player);
        if (voice == null || !voice.Fika.Pings.Prune(Time.time))
            return true;

        try
        {
            // Only duplicate Fika's ray when there is a marker we could confirm.
            // A spectator camera has a different origin. Leave its pings alone.
            if (Range == null || Mask == null || Active == null)
                return true;

            var camera = Singleton<GameWorld>.Instance.GetComponent(FreeCamera);
            if (camera != null && (bool)Active.GetValue(camera))
                return true;

            if (!Physics.Raycast(SourceRay(player), out var hit, (int)Range.GetValue(null), (int)Mask.GetValue(null))
                || !voice.Fika.Pings.HasNearby(hit.point) || !voice.TrySpeak(Settings.PingSuppressionTrigger.Value))
                return true;

            lastPingTime = DateTime.Now;
            return false;
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogDebug($"Could not confirm ping ({ex.GetType().Name}).");
            return true;
        }
    }

    private static Ray SourceRay(Player player)
    {
        if (player.HandsController is Player.FirearmController controller && controller.IsAiming)
            return new Ray(controller.FireportPosition, controller.WeaponDirection);

        Transform camera = player.CameraPosition;
        return new Ray(camera.position + camera.forward / 2f, player.LookDirection);
    }
}
