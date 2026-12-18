using System.Reflection;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Patches;

internal sealed class ShotAtPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(FlyingBulletSoundPlayer), nameof(FlyingBulletSoundPlayer.PlaySound));

    [PatchPostfix]
    private static void Postfix(FlyingBulletSoundPlayer __instance, Shot shot, Vector3 normal)
    {
        if (!Settings.Enabled.Value || !Settings.ShotAtEnabled.Value || shot == null || !InRange(normal.sqrMagnitude))
            return;

        Player player = __instance._player;
        int shooter = shot.PlayerRaidId;
        if (player == null || shooter == player.RaidId || !IsNearMiss(new ShotDetails(shot)))
            return;

        Voicelines.For(player)?.ShotAt(shooter);
    }

    internal interface IShotDetails
    {
        bool GrenadeAmmo { get; }
        bool GrenadeWeapon { get; }
        bool HitBody { get; }
    }

    // Keep native reads lazy. The struct constraint avoids boxing on each shot.
    private readonly struct ShotDetails(Shot shot) : IShotDetails
    {
        public bool GrenadeAmmo => shot.Ammo is ThrowWeap;
        public bool GrenadeWeapon => shot.Weapon is ThrowWeap;
        public bool HitBody => shot.HittedBallisticCollider is BodyPartCollider;
    }

    internal static bool IsNearMiss<T>(T shot) where T : struct, IShotDetails
        => !shot.GrenadeAmmo && !shot.GrenadeWeapon && !shot.HitBody;

    internal static bool InRange(float distanceSquared)
    {
        float range = Settings.ShotAtMaxDistance.Value;
        return distanceSquared <= range * range;
    }
}
