using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class GrenadeThrowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.BaseGrenadeHandsController),
            nameof(Player.BaseGrenadeHandsController.CreateAndRegisterGrenade));

    [PatchPostfix]
    private static void Postfix(Player.BaseGrenadeHandsController __instance, Grenade __result)
    {
        if (Settings.GrenadeEnabled.Value && __result != null)
            Voicelines.For(__instance._player)?.Play(Settings.GrenadeTrigger.Value, requireCombat: false);
    }
}
