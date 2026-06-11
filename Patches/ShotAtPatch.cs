using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace SmoothTalker.Patches
{
    internal sealed class ShotAtPatch : ModulePatch
    {
        private static float _nextAllowedTime;

        protected override MethodBase GetTargetMethod()
            => AccessTools.Method(typeof(FlyingBulletSoundPlayer), "method_1");

        [PatchPostfix]
        private static void Postfix(FlyingBulletSoundPlayer __instance, EftBulletClass shot, Vector3 forward, Vector3 normal)
        { 
            if (!Settings.ShotAtEnabled.Value)
                return;
            float magnitude = normal.magnitude;
            if (magnitude > Settings.maximumDistanceShotAtVoiceline.Value)
                return;

            if (Helpers.InCombat)
                return;

            Player player = AccessTools.FieldRefAccess<FlyingBulletSoundPlayer, Player>(__instance, "player_0");
            if (!Helpers.IsLocalPlayer(player))
                return;

            if (IsFriendlyShot(shot) || IsGrenadeFragment(shot))
                return;

            float cooldown = Settings.ShotAtCooldown.Value;
            if (Time.time < _nextAllowedTime)
            {
                _nextAllowedTime = Time.time + cooldown;
                return;
            }

            //Vector3 shotOrigin = shot.MasterOrigin;
            //Vector3 playerPosition = player.Transform.position;
            //Transform cam = Camera.main.transform;
            //Vector3 cameraForward = cam.forward;

            //Vector3 directionFromPlayerToShotOrigin = (shotOrigin - playerPosition).normalized;
                        //Plugin.LogSource.LogInfo($"Shot vector {directionFromPlayerToShotOrigin}");

            //Next we need to compare both vectors to determine direction of the shot compared to where the player was looking when the bullet passed close to him


            Helpers.TryPlayVoiceline(player, Settings.ShotAtTrigger.Value, requireCombat: false);
            _nextAllowedTime = Time.time + cooldown;
        }

        private static bool IsFriendlyShot(EftBulletClass shot)
            => shot != null && FikaDetection.IsHumanPlayer(shot.PlayerProfileID);

        private static bool IsGrenadeFragment(EftBulletClass shot)
            => shot != null && (shot.Ammo is ThrowWeapItemClass || shot.Weapon is ThrowWeapItemClass);
    }
}
