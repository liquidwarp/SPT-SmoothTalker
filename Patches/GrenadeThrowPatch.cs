using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class GrenadeThrowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Player.BaseGrenadeHandsController),
            nameof(Player.BaseGrenadeHandsController.CreateAndRegisterGrenade));

    [PatchPostfix]
    private static void Postfix(Player.BaseGrenadeHandsController __instance, Grenade __result)
    {
        if (Settings.Enabled.Value && Settings.GrenadeEnabled.Value && __result != null)
            Voicelines.For(__instance._player)?.TryPlay(Settings.GrenadeTrigger.Value);
    }
}
