using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class ReloadPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player.FirearmController), nameof(Player.FirearmController.ReloadMag));

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance) => OnReload(__instance);

    internal static void OnReload(Player.FirearmController controller)
    {
        if (Settings.ReloadEnabled.Value && Voicelines.IsLocalPlayer(controller._player))
            Voicelines.TryPlayVoiceline(controller._player, Settings.ReloadTrigger.Value);
    }
}
