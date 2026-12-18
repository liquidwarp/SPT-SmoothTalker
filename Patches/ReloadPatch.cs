using System.Reflection;
using Comfort.Common;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using Reload = EFT.Player.FirearmController.BaseReloadOperation;

namespace SmoothTalker.Patches;

internal sealed class ReloadPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(Reload), nameof(Reload.Start), [typeof(Callback)]);

    [PatchPostfix]
    private static void Postfix(Reload __instance)
    {
        if (Settings.Enabled.Value && Settings.ReloadEnabled.Value)
            Voicelines.For(__instance.Player)?.TryPlayCombatLine(Settings.ReloadTrigger.Value);
    }
}
