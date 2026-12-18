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
        => Voicelines.For(__instance._player)?.MarkShotFired();
}
