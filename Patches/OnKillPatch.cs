using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class OnKillPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.DeclaredMethod(typeof(BaseStatisticsManager), nameof(BaseStatisticsManager.OnEnemyKill));

    [PatchPostfix]
    private static void Postfix(BaseStatisticsManager __instance, WildSpawnType role)
    {
        if (!Settings.Enabled.Value)
            return;

        Player player = __instance.Player;
        var delayed = Voicelines.For(player)?.Kill(TriggerFor(role));
        if (delayed != null)
            player.StartCoroutine(delayed);
    }

    internal static EPhraseTrigger TriggerFor(WildSpawnType role) => role switch
    {
        WildSpawnType.assault or WildSpawnType.marksman or WildSpawnType.assaultGroup or WildSpawnType.cursedAssault
            => Settings.ScavVoiceTrigger.Value,
        WildSpawnType.pmcBEAR or WildSpawnType.pmcUSEC or WildSpawnType.pmcBot
            => Settings.PmcVoiceTrigger.Value,
        _ => Settings.OtherKillVoiceTrigger.Value
    };
}
