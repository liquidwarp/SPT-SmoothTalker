# SmoothTalker patches

[Plugin.cs](../Plugin.cs) registers six EFT hooks and four optional Fika hooks through SPT's `ModulePatch`. The targets below were checked against EFT 0.16.9.5-40743 and Fika 2.4.6.

## EFT

| Target | Why this hook |
| --- | --- |
| [`Player.FirearmController.InitiateShot` prefix](../Patches/ShotFiredPatch.cs) | Starts the combat window before projectile processing, once per shot even for buckshot. Fika calls the base method. |
| [`BaseStatisticsManager.OnEnemyKill` postfix](../Patches/OnKillPatch.cs) | EFT has already checked the aggressor and rejected duplicate reports. Both local and Fika statistics managers inherit this method. The manager identifies the killer and the argument supplies the victim's role. |
| [`Player.FirearmController.BaseReloadOperation.Start(Callback)` postfix](../Patches/ReloadPatch.cs) | Runs once when a reload starts. Normal and quick magazine changes, internal magazines, cylinders and single/multi-barrel reloads share this path. The controller's `ReloadMag` can return early and Fika overrides it. |
| [`Player.FirearmController.DryShot` postfix](../Patches/DryShotPatch.cs) | Empty chambers, revolvers and underbarrel dry fire reach this method. Ignore weapon malfunctions. Fika calls the base method. |
| [`Player.BaseGrenadeHandsController.CreateAndRegisterGrenade` postfix](../Patches/GrenadeThrowPatch.cs) | High, low and quick throws converge here after a successful inventory operation. Pulling the pin or cancelling a throw never creates a grenade. |
| [`FlyingBulletSoundPlayer.PlaySound` postfix](../Patches/ShotAtPatch.cs) | Provides both the shot and its offset from the camera. Later vignette code loses the shooter. Use the configured radius and exclude body hits, thrown grenade fragments, the local player and Fika humans. A call does not guarantee that EFT rendered a vignette. |

## Playback

[Voicelines](../Voicelines.cs) connects the living main player to [VoicePlayback](../VoicePlayback.cs). It supplies Unity's clock and EFT's speaker and checks player identity and health at playback. World disposal clears the local reference. A replacement player starts with fresh cooldowns and ping history.

- Combat Only applies to reloads, dry fire and credited kills. Kill Delay can exceed Combat Timeout. One delayed call can wait at a time. Playback checks the player again, including whether the same player is still alive.
- The shared cooldown starts when EFT accepts a line. An unavailable voice bank, a busy speaker or a trigger set to `None` does not spend it.
- Shot At only runs outside combat. Each eligible near miss restarts its separate quiet period, even during cooldown.
- The existing role mapping includes `pmcBot` with the two PMC roles. Unrecognized roles use Other Kill Voice.

## Fika

[FikaCompat](../Compat/FikaCompat.cs) checks the optional API at startup. The player list is required for Fika integration. Spotting and confirmation each have their own compatibility check. If either check fails, the plugin logs a warning and skips the affected hooks. Solo sessions without Fika allocate no Fika state. Ping history is created on first use.

With Fika installed, Enemy Spotted and Shot At stay silent until the human player list includes the local player and all entries have profile IDs. Missing target or shooter IDs also skip the callout. These checks run before either cooldown changes. A spotting exception is logged at debug level so Fika can finish sending the ping.

| Target | Why this hook |
| --- | --- |
| [`PingFactory.ReceivePing` postfix](../Compat/PingPatches.cs) | Only incoming markers enter [ping history](../Compat/PingHistory.cs). Expired entries are removed on receipt and before checking an outgoing ping. |
| [`PingFactory.PlayerPing.Initialize` postfix](../Compat/PingPatches.cs) | Fika supplies the player it actually marked in `userObject`. Received markers pass null. This avoids a second target lookup and a frame-wide suppression flag. |
| [`ClientPacketSender.SendPing` and `ServerPacketSender.SendPing` prefixes](../Compat/PingPatches.cs) | Fika creates the local marker and sends the packet in two independent implementations. Both need a prefix to stop both effects. |

[Confirmation](../Compat/FikaPing.cs) repeats Fika's aim ray only when there is an unexpired marker. Free-camera pings pass through. A successful confirmation updates the sender's ping timestamp and skips the original method. It uses Fika's cooldown, independently of the shared voice cooldown. Disabled or failed confirmations leave the ping intact.

## Verification

Run `./build.ps1 -Test` with the desired `-SPTPath`. [NUnit](../Tests/VoicelineTests.cs) drives the production playback methods and delayed-kill coroutine with a controlled clock and a simulated speaker. The [desktop CLR checks](../Tests/Test-PatchTargets.ps1) resolve the installed methods and hook arguments, check optional loading and validate the Fika API when present. Neither step launches Unity or installs the plugin.

In a raid, verify these cases with the shared cooldown at zero so it cannot hide duplicate calls.

1. Try a blocked reload, a quick reload and a loose-round reload. Cancel a prepared grenade, then throw high and low. Expect one call per completed throw or started reload.
2. Set Kill Delay above Combat Timeout. Kill once in combat, then wait without firing. Repeat and die before playback. Only the first case should speak.
3. With a Fika host and a joining client, mark a bot and a teammate. Confirm a marker inside its radius and repeat after expiry. A successful confirmation should produce one line and no new marker. Disable the mod or select `None` and verify the marker goes through.
4. Check that the other client hears the line. Extract and start another raid to verify fresh cooldowns and marker history.
