using System;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace SmoothTalker.Compat;

internal static class FikaPing
{
    internal static System.Numerics.Vector3 ToNumerics(Vector3 point) => new(point.x, point.y, point.z);

    internal static bool BeforeSend(Player player, ref DateTime lastPingTime)
    {
        if (!Settings.Enabled.Value || !Settings.PingSuppressionEnabled.Value
            || Settings.PingSuppressionTrigger.Value == EPhraseTrigger.None)
            return true;

        var voice = Voicelines.For(player);
        var pings = voice?.Fika?.Pings;
        float now = Time.time;
        if (pings == null || !pings.HasActivePings(now))
            return true;

        try
        {
            // Fika uses a different aim ray in spectator mode. Leave those pings alone.
            if (FikaCompat.FreeCameraActive(Singleton<GameWorld>.Instance))
                return true;

            if (!Physics.Raycast(SourceRay(player), out var hit, FikaCompat.PingRange, FikaCompat.PingMask))
                return true;

            if (!pings.HasNearby(ToNumerics(hit.point), now) || !voice.TryConfirmPing())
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
        if (player.HandsController is Player.FirearmController controller && controller != null && controller.IsAiming)
            return new Ray(controller.FireportPosition, controller.WeaponDirection);

        Transform camera = player.CameraPosition;
        return new Ray(camera.position + camera.forward / 2f, player.LookDirection);
    }
}
