using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class DryShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.DryShot));

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance)
    {
        if (!Settings.OutOfAmmoEnabled.Value)
            return;
        if (__instance.Item is not Weapon weapon)
            return;
        if (weapon.MalfState.State != Weapon.EMalfunctionState.None)
            return;

        Player player = __instance._player;
        if (!Voicelines.IsLocalPlayer(player))
            return;

        Voicelines.TryPlayVoiceline(player, Settings.OutOfAmmoTrigger.Value);
    }
}
