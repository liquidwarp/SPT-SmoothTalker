using System.Reflection;
using Comfort.Common;
using EFT;
using HarmonyLib;
using SPT.Reflection.Patching;

namespace SmoothTalker.Patches;

internal sealed class OnKillPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
        => AccessTools.Method(typeof(Player), nameof(Player.OnBeenKilledByAggressor));

    [PatchPostfix]
    private static void Postfix(Player __instance, IPlayer aggressor)
    {
        if (aggressor == null || !Singleton<GameWorld>.Instantiated)
            return;

        Player mainPlayer = Singleton<GameWorld>.Instance.MainPlayer;
        if (mainPlayer == null)
            return;

        if (aggressor.ProfileId != mainPlayer.ProfileId)
            return;

        if (__instance.ProfileId == mainPlayer.ProfileId)
            return;

        WildSpawnType role = __instance.Profile.Info.Settings.Role;
        var trigger = IsScavRole(role) ? Settings.ScavVoiceTrigger.Value
            : IsPmcRole(role) ? Settings.PmcVoiceTrigger.Value
            : Settings.OtherKillVoiceTrigger.Value;
        Voicelines.TryPlayKillVoiceline(trigger);
    }

    private static bool IsScavRole(WildSpawnType role)
        => role == WildSpawnType.assault
           || role == WildSpawnType.marksman
           || role == WildSpawnType.assaultGroup
           || role == WildSpawnType.cursedAssault;

    private static bool IsPmcRole(WildSpawnType role)
        => role == WildSpawnType.pmcBEAR
           || role == WildSpawnType.pmcUSEC
           || role == WildSpawnType.pmcBot;
}
