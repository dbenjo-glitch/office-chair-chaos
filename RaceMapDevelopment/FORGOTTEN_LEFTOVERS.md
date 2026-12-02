# Forgotten Leftovers (boost item)

Added 2026-11-22. A rotten burrito in a lunchbox. Eat it for a 10-second gas boost.

## Using it in the game

It is on by default whenever race items are on. There are two ways to get it:

1. **Visible lunchbox pickups.** In every second row of item boxes, the middle box becomes a lunchbox. It spins on a green pad instead of a yellow one, and it always gives Forgotten Leftovers. To change how often this happens, set `lunchboxEveryNthRow` on the pickup prefab: 0 turns the lunchboxes off, 1 puts one in every row.
2. **Random item boxes.** It is part of the normal item roll. Its weight rises from `rollWeightLeader` (0.08) for the leader to `rollWeightLast` (0.22) for last place, so it works as a catch-up item like the protein bar.

When you pick it up, the slot fills, the ITEM button shows the lunchbox picture with the label LEFTOVERS, and a tip reads "Forgotten Leftovers - Eat for a 10-second boost." for 4 s.

## Tuning

All tuning lives on `Assets/OfficeChairChaos/Resources/Items/ForgottenLeftoversPickup.prefab`, on the `ForgottenLeftoversItem` component in the root's Inspector:

| Field | Default | Meaning |
|---|---|---|
| durationSeconds | 10 | Seconds of active gameplay. Pauses don't count. |
| maxSpeedBonus | 0.35 | Adds 35% to the soft top speed. |
| driveAccel | 3.4 | Forward push in m/s², with no PUSH needed. It tapers off near the boosted top speed. |
| rampInSeconds / rampOutSeconds | 0.35 / 0.6 | The push fades in at the start, and fades out within the last 0.6 s, so the boost is fully gone at exactly 10 s. |
| eatCueSeconds | 0.3 | The chomp squash before the gas starts. |
| fartClip / fartVolume | fart_boost / 0.34 | Volume sits under the race beeps and cheer (0.6–0.8) and over the music (0.22). |
| fadeIn / fadeOut | 0.06 / 0.35 s | Short volume fades so the sound doesn't click. |
| puffsPerSecond / maxPuffs / puffColor | 18 / 40 / yellow-green | Gas puffs: one pooled particle system per rider. |

## Rebuilding the assets

Run **Tools > Office Chair Chaos > Build Forgotten Leftovers** in the editor. It reads `RaceMapDevelopment/_tripo_source/forgotten_leftovers.glb` and builds:

- two LODs from 17,924 triangles: 2,626 and 512;
- a 1,024 px albedo texture and one shared URP Lit material;
- the prefab, with a trigger box collider and an LODGroup;
- the HUD icon;
- the audio import settings.

It keeps any tuning you changed in the Inspector. The report goes to `evidence/leftovers_build.txt`.

## Code

| File | What it does |
|---|---|
| `Scripts/Items/LeftoversBoost.cs` | The boost on each rider. It runs eat cue → 500 physics steps → idle, and handles pause, cancellation, audio and puffs. |
| `Scripts/Items/ForgottenLeftoversItem.cs` | Data on the prefab: tuning, the clip, and loading with defaults. |
| `Scripts/Physics/ChairMotor.cs` | The dedicated modifier, `gasSpeedMultiplier` / `gasDriveAccel`. It never touches the protein bar's `boostMultiplier`, and the two items never stack: the higher top speed counts. |
| `Scripts/Items/RaceItems.cs`, `RaceItemsRuntime.cs`, `ItemHolder.cs`, `BotItemUser.cs` | The item type, its place in the pickup pool, the lunchbox pickups, using the item, and bots. |
| `Scripts/UI/Hud.cs` | The ITEM button icon and label, and the GAS bar with a seconds countdown above the speed readout. |
| `Scripts/Party/*`, `WebGLTemplates/OCC/controller.js` | Party labels (`leftovers` / LEFTOVERS). |
| `Editor/LeftoversAssetBuilder.cs`, `Editor/OCCLeftoversTest.cs` | The asset builder, and the Play-mode test (Tools > Office Chair Chaos > Test Forgotten Leftovers). |

## Differences from the brief, and why

- **No SFX mixer:** the project doesn't have one, so the fart's dedicated AudioSource follows the game's sound setting (`Sfx.Volume`, which is 0 when muted).
- **Asset formats:** the zip held a GLB, not an FBX package, and a 10.03 s MP3, not a WAV. They were used as they came.
- **Collider:** pickups are found by the race's own distance check (the same 1.25 m radius as every item box). The prefab's trigger box is switched off on the spinning race copy, because a trigger moving every frame only costs physics time.
- **Eating gesture:** the riders have no animation clips, so the eating gesture is a squash-and-chomp of the chair and rider visuals.

## Tested (Unity editor, 2026-11-22)

The Play-mode test passed 20 of 20 checks (`evidence/leftovers_test.md`):

- pickup and HUD icon;
- one use with simultaneous stick steering;
- exactly 500 steps (10.000 s), with momentum kept at the end;
- +35% speed and 3.4 m/s² of drive;
- no stacking;
- braking during the boost;
- pause and resume of the timer, sound, puffs and HUD together;
- cleanup after wipeout, manual reset, finishing, restart, despawn and quitting;
- the protein bar, paper and pen still work;
- mute;
- the save file left unchanged.

Bot races with items on ran 2 per map on 4 maps. Wipeouts during a boost were 7 item hits and 1 wall impact, with no tilt-overs.

## Needs a real phone

- How the boost feels under a thumb, and whether 3.4 m/s² is "noticeably powerful" but still controllable.
- The vibration pulse (60 ms) on Android and iOS.
- Sound balance on phone speakers.
- How readable the GAS bar and lunchbox icon are on a small screen.
- The cost of the puffs' overdraw on a mid-range GPU.

## Change after the post-merge bot races (2026-11-22, later)

Bot races with items on showed gas-boosted chairs tipping: H01 mesh office chairs at a Hot Desking corner exit, and boosted bots on the Mail Room belt and ramp. Two changes:

- **Gas drive lean taper.** The drive now backs off from 5 deg of lean and is fully off by 15 deg; it used to run from 12 to 30 deg (`ChairMotor`).
- **Bot no-boost zones.** `MapData.noBoostZones` marks places where bots don't fire a speed item. Mail Room marks the Returns Aisle.

`OCCLeftoversTest` reran afterwards: 20/20 PASS. A human player's boost is unchanged except for the taper.
