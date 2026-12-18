using System.Reflection;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using SmoothTalker.Compat;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Patches;

internal sealed class ShotAtPatch : ModulePatch
{
    private static float _nextAllowedTime;

    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(FlyingBulletSoundPlayer), nameof(FlyingBulletSoundPlayer.PlaySound));

    [PatchPostfix]
    private static void Postfix(Player ____player, Shot shot, Vector3 normal)
    {
        if (!Settings.ShotAtEnabled.Value)
            return;
        float magnitude = normal.magnitude;
        if (magnitude > Settings.ShotAtMaxDistance.Value)
            return;

        if (Voicelines.InCombat)
            return;

        if (!Voicelines.IsLocalPlayer(____player))
            return;

        if (IsFriendlyShot(shot) || IsGrenadeFragment(shot))
            return;

        float cooldown = Settings.ShotAtCooldown.Value;
        if (Time.time < _nextAllowedTime)
        {
            _nextAllowedTime = Time.time + cooldown;
            return;
        }

        Voicelines.TryPlayVoiceline(____player, Settings.ShotAtTrigger.Value, requireCombat: false);
        _nextAllowedTime = Time.time + cooldown;
    }

    private static bool IsFriendlyShot(Shot shot)
        => shot != null && FikaCompat.IsHumanPlayer(shot.PlayerProfileID);

    private static bool IsGrenadeFragment(Shot shot)
        => shot != null && (shot.Ammo is ThrowWeap || shot.Weapon is ThrowWeap);
}
