using System.Reflection;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Patches;

internal sealed class ShotAtPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(FlyingBulletSoundPlayer), nameof(FlyingBulletSoundPlayer.PlaySound));

    [PatchPostfix]
    private static void Postfix(Player ____player, Shot shot, Vector3 normal)
    {
        if (Settings.Enabled.Value && Settings.ShotAtEnabled.Value && IsNearMiss(shot, normal)
            && ____player != null && shot.PlayerProfileID != ____player.ProfileId)
            Voicelines.For(____player)?.ShotAt(shot.PlayerProfileID);
    }

    internal static bool IsNearMiss(Shot shot, Vector3 normal)
    {
        float range = Settings.ShotAtMaxDistance.Value;
        return shot != null && normal.sqrMagnitude <= range * range
            && shot.Ammo is not ThrowWeap && shot.Weapon is not ThrowWeap
            && shot.HittedBallisticCollider is not BodyPartCollider;
    }
}
