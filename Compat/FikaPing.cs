using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using UnityEngine;

namespace SmoothTalker.Compat;

internal static class FikaPing
{
    private static float _range;
    private static int _mask;

    private static int _suppressedFrame = -1;

    internal static bool BeforeSend(object sender)
    {
        if (!Settings.PingSuppressionEnabled.Value)
            return true;

        try
        {
            if (!TryRaycast(sender, out Player player, out RaycastHit hit)
                || !ReceivePingPatch.HasNearby(hit.point, Settings.PingSuppressionRadius.Value))
                return true;

            // A confirmation consumes Fika's ping cooldown without sending another marker.
            AccessTools.Field(sender.GetType(), "_lastPingTime")?.SetValue(sender, DateTime.Now);
            _suppressedFrame = Time.frameCount;
            Voicelines.PlayPingSuppressionVoiceline(player);
            return false;
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogDebug($"Could not confirm ping ({ex.GetType().Name}).");
            return true;
        }
    }

    internal static void AfterSend(object sender)
    {
        if (!Settings.EnemySpottedEnabled.Value || _suppressedFrame == Time.frameCount)
            return;
        if (Settings.EnemySpottedOutOfCombatOnly.Value && Voicelines.InCombat)
            return;

        try
        {
            if (TryRaycast(sender, out Player player, out RaycastHit hit)
                && IsEnemyPlayerPing(hit.collider.gameObject, player))
                Voicelines.TryPlayVoiceline(player, Settings.EnemySpottedTrigger.Value, requireCombat: false);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogDebug($"Could not check ping target ({ex.GetType().Name}).");
        }
    }

    private static bool TryRaycast(object instance, out Player player, out RaycastHit hit)
    {
        InitRaycast();

        FieldInfo playerField = AccessTools.Field(instance.GetType(), "_player");
        player = playerField?.GetValue(instance) as Player;
        if (player == null || !player.HealthController.IsAlive)
        {
            hit = default;
            return false;
        }

        return Physics.Raycast(GetSourceRay(player), out hit, _range, _mask);
    }

    private static bool IsEnemyPlayerPing(GameObject hitGameObject, Player localPlayer)
    {
        if (LayerMask.LayerToName(hitGameObject.layer) != "Player")
            return false;

        if (!hitGameObject.TryGetComponent(out Player pingedPlayer))
            return false;

        if (pingedPlayer.ProfileId == localPlayer.ProfileId)
            return false;

        return !FikaCompat.IsHumanPlayer(pingedPlayer.ProfileId);
    }

    private static void InitRaycast()
    {
        if (_range > 0f && _mask != 0)
            return;

        Type globalsType = AccessTools.TypeByName("Fika.Core.Main.Utils.FikaGlobals");
        _range = globalsType != null ? Convert.ToSingle(AccessTools.Field(globalsType, "PingRange")?.GetValue(null)) : 0f;
        _mask = globalsType != null ? (int)(AccessTools.Field(globalsType, "PingMask")?.GetValue(null) ?? 0) : 0;

        if (_range <= 0f)
            _range = 1000f;
        if (_mask == 0)
            _mask = Physics.DefaultRaycastLayers;
    }

    private static Ray GetSourceRay(Player player)
    {
        if (player.HandsController is Player.FirearmController controller && controller.IsAiming)
            return new Ray(controller.FireportPosition, controller.WeaponDirection);

        Transform cameraPosition = player.CameraPosition;
        return new Ray(cameraPosition.position + cameraPosition.forward / 2f, player.LookDirection);
    }
}
