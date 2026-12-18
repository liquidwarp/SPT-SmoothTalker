using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class DryShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.FirearmController), nameof(Player.FirearmController.DryShot));

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance)
    {
        if (Settings.Enabled.Value && Settings.OutOfAmmoEnabled.Value
            && __instance.Item?.MalfState.State == Weapon.EMalfunctionState.None)
            Voicelines.For(__instance._player)?.TryPlayCombatLine(Settings.OutOfAmmoTrigger.Value);
    }
}
