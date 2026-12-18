using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class ShotFiredPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.InitiateShot));

    // Record combat before EFT processes the projectile and any immediate damage.
    [PatchPrefix]
    private static void Prefix(Player.FirearmController __instance)
        => RecordShot(__instance);

    internal static void RecordShot(Player.FirearmController controller)
    {
        if (Settings.Enabled.Value)
            Voicelines.For(controller._player)?.MarkShotFired();
    }
}

// RocketLauncherFire bypasses InitiateShot and launches its own projectile.
internal sealed class RocketShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.LaunchRocketShot));

    [PatchPrefix]
    private static void Prefix(Player.FirearmController __instance)
        => ShotFiredPatch.RecordShot(__instance);
}

// FlareGunFire and OneOffGunFire share this path and both bypass InitiateShot.
internal sealed class FlareShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.LaunchFlareGunShot));

    [PatchPrefix]
    private static void Prefix(Player.FirearmController __instance)
        => ShotFiredPatch.RecordShot(__instance);
}
