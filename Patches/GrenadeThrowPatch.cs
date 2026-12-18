using System.Reflection;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class GrenadeHighThrowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player.GrenadeHandsController), nameof(Player.GrenadeHandsController.HighThrow));

    [PatchPostfix]
    private static void Postfix(Player.GrenadeHandsController __instance)
    {
        GrenadeThrowHelper.OnThrow(__instance);
    }
}

internal sealed class GrenadeLowThrowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player.GrenadeHandsController), nameof(Player.GrenadeHandsController.LowThrow));

    [PatchPostfix]
    private static void Postfix(Player.GrenadeHandsController __instance)
    {
        GrenadeThrowHelper.OnThrow(__instance);
    }
}

internal static class GrenadeThrowHelper
{
    public static void OnThrow(Player.GrenadeHandsController controller)
    {
        if (!Settings.GrenadeEnabled.Value)
            return;

        Player player = controller._player;
        if (!Voicelines.IsLocalPlayer(player))
            return;

        Voicelines.TryPlayVoiceline(player, Settings.GrenadeTrigger.Value, requireCombat: false);
    }
}
