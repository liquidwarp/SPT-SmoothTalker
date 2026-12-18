using System.Reflection;
using EFT;
using HarmonyLib;
using SmoothTalker.Patches;
using SPT.Reflection.Patching;

namespace SmoothTalker.Compat;

internal sealed class FikaReloadPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(
            AccessTools.TypeByName("Fika.Core.Main.ClientClasses.HandsControllers.FikaClientFirearmController"),
            nameof(Player.FirearmController.ReloadMag));

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance) => ReloadPatch.OnReload(__instance);
}
