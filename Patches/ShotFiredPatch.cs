using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

// Tracks the last time the local player fired a shot.
internal sealed class ShotFiredPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.InitiateShot));

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance)
    {
        Player player = __instance._player;
        if (!Voicelines.IsLocalPlayer(player))
            return;

        Voicelines.MarkShotFired();
    }
}
