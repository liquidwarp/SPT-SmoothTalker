# SmoothTalker patches

[Plugin.cs](../Plugin.cs) registers eight EFT hooks automatically through SPT's `PatchManager`. The four optional Fika hooks use `[IgnoreAutoPatch]` and are enabled only after their targets resolve. The reference client is SPT 5.0 BE `64eb88e` (EFT 1.3.5.1-48982). Fika signatures were checked against the `dev-5.0` source at `f34715a2`.

## EFT

| Target | Why this hook |
| --- | --- |
| [`Player.FirearmController.InitiateShot` prefix](../Patches/ShotFiredPatch.cs) | Starts the combat window before projectile processing, once per shot even for buckshot. Both `Shot` and `LauncherShot` call this helper directly. |
| [`Player.FirearmController.LaunchRocketShot` prefix](../Patches/ShotFiredPatch.cs) | `RocketLauncherFire.OnFireEvent` calls this method at RVA `0x7BE9F4`, bypassing `InitiateShot`. Rockets start the same combat window as gunfire. |
| [`Player.FirearmController.LaunchFlareGunShot` prefix](../Patches/ShotFiredPatch.cs) | Flare guns and single-use flares share this method. `FlareGunFire` and `OneOffGunFire` call it at RVAs `0x7986C1` and `0x7A7EEE` respectively. Both start the combat window. |
| [`BaseStatisticsManager.OnEnemyKill` postfix](../Patches/OnKillPatch.cs) | EFT has already checked the aggressor and rejected duplicate reports. Both local and Fika statistics managers inherit this method. The manager identifies the killer and the argument supplies the victim's role. |
| [`Player.FirearmController.BaseReloadOperation.Start(Callback)` postfix](../Patches/ReloadPatch.cs) | Runs once when a reload starts. Normal and quick magazine changes, internal magazines, cylinders and single/multi-barrel reloads share this path. The controller's `ReloadMag` can return early and Fika overrides it. |
| [`Player.FirearmController.DryShot` postfix](../Patches/DryShotPatch.cs) | Empty chambers, revolvers and underbarrel dry fire reach this method. Ignore weapon malfunctions. Fika calls the base method. |
| [`Player.BaseGrenadeHandsController.CreateAndRegisterGrenade` postfix](../Patches/GrenadeThrowPatch.cs) | High, low and quick throws converge here after a successful inventory operation. Despite `CallerCount(0)`, the native `ThrowGrenade` calls this method at RVA `0x7C2739` on this build. Cancelling a throw never creates a grenade. |
| [`FlyingBulletSoundPlayer.PlaySound` postfix](../Patches/ShotAtPatch.cs) | Read the listener from `__instance._player` and compare `shot.PlayerRaidId` with the `RaidId` of each player. The normal gives the offset from the camera. Later vignette code loses the shooter. Use the configured radius and exclude body hits, thrown grenade fragments, the local player and Fika humans. A call does not guarantee that EFT rendered a vignette. |

## Playback

[Voicelines](../Voicelines.cs) connects the living main player to [VoicePlayback](../VoicePlayback.cs). It supplies Unity's clock and EFT's speaker and checks player identity and health at playback. Unity equality keeps the same state for different managed wrappers of a single player. World disposal clears the local reference. A replacement player starts with fresh cooldowns and ping history.

- Shots fired while the master toggle is off do not start or extend the combat window.
- Combat Only applies to reloads, dry fire and credited kills. Kill Delay can exceed Combat Timeout. One delayed call can wait at a time. Playback checks the player again, including whether the same player is still alive.
- Zero delay plays immediately. The first delayed kill adds a reusable timer to the local player’s GameObject. While waiting, it checks the scaled `Time.time` deadline in `LateUpdate`. Deactivating the object, switching players or disposing the world cancels playback.
- The shared cooldown starts when EFT accepts a line. An unavailable voice bank, a busy speaker or a trigger set to `None` does not spend it.
- Shot At only runs outside combat. Each eligible near miss restarts its separate quiet period, even during cooldown.
- PMC Kill Voice covers USEC, BEAR and Raiders (`pmcBot`). Unrecognized roles use Other Kill Voice.

## Fika

[FikaCompat](../Compat/FikaCompat.cs) checks the optional API at startup. The player list is required for Fika integration. Spotting and confirmation each have their own compatibility check. If either check fails, the plugin logs a warning and skips the affected hooks. Solo sessions without Fika allocate no Fika state. Ping history is created on first use.

Fika leaves the tutorial (`Sandbox_start`) to EFT. When binding the local player, SmoothTalker reads Fika's public `FikaBackendUtils.IsTutorial` property. A confirmed tutorial uses the same solo rules as a client without Fika, so Shot At works without a co-op roster. If the property is missing or the read fails, the co-op checks stay in effect.

In co-op, Enemy Spotted and Shot At stay silent if the player API is unavailable, the human list lacks the local player, or any entry is missing or has a zero raid ID. Both callouts also skip zero IDs and known humans before either cooldown changes.

Both Fika senders transmit the ping after `PlayerPing.Initialize` returns. The spotting postfix catches and logs callout failures at debug level so the sender can finish.

| Target | Why this hook |
| --- | --- |
| [`PingFactory.ReceivePing` postfix](../Compat/PingPatches.cs) | Only incoming markers enter [ping history](../Compat/PingHistory.cs). Expired entries are removed on receipt and before checking an outgoing ping. |
| [`PingFactory.PlayerPing.Initialize` postfix](../Compat/PingPatches.cs) | Fika supplies the player it actually marked in `userObject`. Received markers pass null. This avoids a second target lookup and a frame-wide suppression flag. |
| [`ClientPacketSender.SendPing` and `ServerPacketSender.SendPing` prefixes](../Compat/PingPatches.cs) | Fika creates the local marker and sends the packet in two independent implementations. Both need a prefix to stop both effects. |

[Confirmation](../Compat/FikaPing.cs) repeats Fika's aim ray only when there is an unexpired marker. Free-camera pings pass through. A successful confirmation updates the sender's ping timestamp and skips the original method. It uses Fika's cooldown, independently of the shared voice cooldown. Disabled or failed confirmations leave the ping intact.

## Verification

Run `./build.ps1 -Test`. [Playback tests](../Tests/VoicelineTests.cs) use a controlled clock and simulated speaker to check cancellation, rescheduling and managed allocations across 1,000 warmed delayed calls. [Compatibility tests](../Tests/ClientCompatibilityTests.cs) check the timer constructor, native bindings for all eight EFT targets, optional registration and Fika signatures when `Fika.Core.dll` is installed.

In a raid, verify these cases with the shared cooldown at zero so it cannot hide duplicate calls.

1. Fire before testing reloads or turn off Combat Only. Try a blocked reload, a quick reload and a loose-round reload. Cancel a prepared grenade, then throw high and low. Expect one call per completed throw or started reload.
2. Set Kill Delay above Combat Timeout. Kill once in combat, then wait without firing. Repeat after playback to verify timer reuse. Die or extract during another delay and check for silence, including at the next deployment.
3. With a Fika host and a joining client, mark a bot and a teammate. Confirm a marker inside its radius and repeat after expiry. A successful confirmation should produce one line and no new marker. Disable the mod or select `None` and verify the marker goes through.
4. Outside combat, check for one Shot At call on a nearby miss. Self shots, body hits, grenade fragments and shots from teammates should stay silent.
5. Check that the other client hears the line. Extract and start another raid to verify fresh cooldowns and marker history.
6. Enable Combat Only and set Combat Timeout to 15 seconds. Start each case outside combat. Score a rocket kill within the timeout and expect one kill line. Fire a flare gun and reload within the timeout, then repeat with a single-use flare and reload a different weapon. Expect one reload line in each case.
7. Outside combat, disable the mod, fire a shot, then re-enable and reload within the timeout. Expect silence.
