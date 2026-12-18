# SmoothTalker patches

[Plugin registration](../Plugin.cs) enables seven EFT targets and four additional targets when [Fika](../Compat/FikaCompat.cs) is available. All use SPT's `ModulePatch`. The two senders each have both a prefix and a postfix, giving 13 hooks across 11 targets.

## EFT client

| Target | Hook | Purpose |
| --- | --- | --- |
| `Player.FirearmController.InitiateShot` | Postfix | [Record the local shot time](../Patches/ShotFiredPatch.cs) for the combat window. |
| `Player.OnBeenKilledByAggressor` | Postfix | [Select a kill call](../Patches/OnKillPatch.cs) by the victim's role when the local player is the aggressor. |
| `Player.FirearmController.ReloadMag` | Postfix | [Announce a magazine reload](../Patches/ReloadPatch.cs). |
| `Player.FirearmController.DryShot` | Postfix | [Announce dry fire](../Patches/DryShotPatch.cs) unless the weapon has malfunctioned. |
| `Player.GrenadeHandsController.HighThrow` | Postfix | [Announce an overhand throw](../Patches/GrenadeThrowPatch.cs). |
| `Player.GrenadeHandsController.LowThrow` | Postfix | [Announce an underhand throw](../Patches/GrenadeThrowPatch.cs). |
| `FlyingBulletSoundPlayer.PlaySound` | Postfix | [React to nearby shots](../Patches/ShotAtPatch.cs) outside combat. Exclude grenade fragments and human Fika teammates. |

[Voicelines](../Voicelines.cs) handles local player checks, playback, the shared cooldown and delayed kill calls. [Settings](../Settings.cs) defines the F12 entries.

## Optional Fika integration

| Target | Hook | Purpose |
| --- | --- | --- |
| `FikaClientFirearmController.ReloadMag` | Postfix | [Route the client override](../Compat/FikaReloadPatch.cs) through the EFT reload handler. |
| `PingFactory.ReceivePing` | Postfix | [Record the marker and expiry](../Compat/PingPatches.cs). |
| `ClientPacketSender.SendPing` | Prefix and postfix | [Handle outgoing pings](../Compat/PingPatches.cs) on a joining client. |
| `ServerPacketSender.SendPing` | Prefix and postfix | [Handle outgoing pings](../Compat/PingPatches.cs) on the host. |

[Ping handling](../Compat/FikaPing.cs) checks for a recent nearby marker before sending. A confirmation updates Fika's ping cooldown and skips the original method. The postfix skips enemy calls in the frame of a confirmation. Fika types are resolved by name so the plugin can load without Fika.

## Verification

Run `./build.ps1 -Test` to [check the installed assemblies](../Tests/Test-PatchTargets.ps1) without launching the game. The checks resolve target methods and hook parameters. They do not execute the patches.

In game, check a solo kill, reload and grenade throw with the combat filter on and off. In Fika, check a host and a joining client. Confirm a teammate's marker, ping an enemy and repeat after the marker expires. Verify that one confirmation produces one voice line and no duplicate marker.
