# Luc feedback pass (2026-11-12)

Status words used below: **implemented** (code in the project), **tested in Editor** (play mode, evidence file named), **tested in WebGL** (local release build in headless Edge on the real GPU), **published** (live on Unity Play and checked).

**Published** on 2026-11-12 at 15:17 to the same Unity Play link (https://play.unity.com/en/games/00b46960-0535-4b1e-8c80-8c7c4f690df7/webgl): the live frame now loads build 2bc674b4 (replaces cfd0c926, kept in Builds/Office Chair Chaos_cfd0c926). The first upload attempt failed because the editor was signed out; it went through after the owner signed in and the editor was restarted.

## Checklist

| # | Luc's item | Status | Evidence |
|---|---|---|---|
| 1 | Pushing objects missing from the link | Implemented, tested in Editor and WebGL | `luc_soundtap.txt` (pushers per race), `shots/luc_race_*.png`, `shots/release/luc_build_*.png` |
| 2 | Rowing paddle, leaf blower, pool noodle as pushers | Implemented, tested in Editor and WebGL | as above, `audio_selftest.txt` (models registered) |
| 3 | Mesh chair, whiteboard, monitor look generated | Done on Nov 10 (published in cfd0c926); rechecked in every map | `shots/luc_*.jpg`, `shots/email_after_*.png` |
| 4 | Giggle on ability hits | Implemented (Nov 10) + cooldown today; tested in Editor and WebGL | `luc_soundtap.txt` giggle 35 |
| 5 | Chair hitting a wall | Implemented (Nov 10); tested in Editor and WebGL | wallhit 25 |
| 6 | Chair rolling | Implemented (Nov 10); tested in Editor and WebGL | 14 to 25 loops started in the browser |
| 7 | Tyre screech on turns, wipeouts, bumps | Implemented (Nov 10); tested in Editor and WebGL | screech 125 |
| 8 | Music speeds up on a protein bar | Reworked today; tested in Editor; WebGL path verified indirectly | `luc_soundtap.txt` music rate lines, `audio_selftest.txt` |
| 9 | More map variety | Implemented on all four maps; tested in Editor (bots) and WebGL (Overtime) | `shots/luc_*.jpg`, `track_luc_*.md` |
| 10 | Luc's new map concept | **Blocked**: the reference image was never attached (Nov 9 email, ASU inbox checked again today) | none |
| 11 | Map music for each map | **Not in the project**: no music files exist under Assets. The game plays one code-generated track (`Sfx.SynthMusic`, "synth_music") on every map, or a clip registered with id "music" if one is added. The speed-up works on whichever is playing | `Assets/OfficeChairChaos/Audio` holds only giggle, roll, screech, wallhit |

## 1. Why the pushers were "not in the link", and the fix

The three models were in the published build (cfd0c926), but only as a choice on the Customize screen (PUSHER row, default "Signature"). Bots never used them, so a normal race showed none.

Now, per the owner's direction, they are **optional skins for riders without a designated stick**:
- Riders with their own stick keep it and the PUSHER row shows it locked: Big Dave (grabber), Ms. Chalk (pointer), Sir Roundtable (lance).
- The Agent, The Salaryman, The Sports Crashout and The Gamer push with the broom handle by default and may pick Rowing paddle, Pool noodle or Leaf blower.
- Bots without a designated stick wear a random skin (`PushStick.BotsWearSkins`), so every race shows some. In 8 test races the paddle, noodle and blower appeared on bots in 6.
- Each skin gives feedback on every push: the blower puffs air and leaves from its nozzle with a motor whoosh, the noodle boings, the paddle swishes (`PusherFx`). Handling is identical for all pushers (cosmetic), so no skin is an advantage.
- Leaf blower propulsion: not added as a force. The push already moves the chair; an extra force would change handling and racing balance, and the brief asked not to destabilise chair physics. The puff shows the "propulsion".
- Multiplayer: party mode shares one screen and each rig builds its own stick, so everyone sees every pusher; there is no networked state to sync.

Clearance (`luc_skin_rest_samples_c.txt`, 8 samples x 32 rigs: 4 riders x 4 pushers x chairs H01 and H04): 0 FAIL for the blower, noodle, paddle and broom. To get there:
- the paddle and noodle clearance radii were raised to their real thickness (9.5 and 9 cm);
- the noodle was slimmed to 25 % across and the paddle to 80 %;
- the validator now checks stick thickness per section (`OCCInspectCore.StickProfile`). It had been testing every stick as a cylinder as wide as its widest part, which flagged the paddle's thin shaft as passing through the arm.

## 2. Protein-bar music

- Event: `RaceItemsRuntime` uses a ProteinBar -> `ItemHolder.StartBoost(speedUpMusic)`; `speedUpMusic` is true only for the human rider (any human in party mode). The boost end (`StopBoost`, which every exit path goes through) releases it.
- State: `MusicBoostState` (AudioRules.cs). Target rate = base (1, or 1.12 on the final lap) x 1.2 while at least one boost is held. A count, so stacked or refreshed bars never compound, unpaired ends never go negative, `ClearMusicBoost` at teardown.
- Playback: `Sfx.MusicPitchDriver` eases the Music source toward the target every frame: up in about 0.2 s, back down over about 0.7 s. The track never restarts. Only the Music source changes; rolling, collisions and giggles are separate sources.
- Why it was missed before: the Nov 10 version jumped to x1.15 only for the 2 s boost, which is easy to miss. Now x1.2 with a ramp, measured in the Editor at 1.20 (and 1.34 on the final lap) then easing back to 1.12 or 1.0.
- `AudioSource.pitch` changes speed and pitch together; the project has no time-stretch.
- WebGL: Unity writes AudioSource.pitch changes to the browser's playbackRate. This was verified on the rolling loops: 1,470 rate writes, 0.85 to 1.11, on one chair. The music boost itself was not observed in the browser, because the automated test player did not eat a protein bar in those runs.

## 3. Sounds

| Sound | Trigger | Guards |
|---|---|---|
| roll (Luc's chair rolling) | one looping source per race chair, volume ~ sqrt(speed), pitch 0.85 to 1.15 | silent airborne, below 0.4 m/s, after the race and with sound off; fades in 0.4 s, out 0.2 s; random start point per chair; waits for WebGL decode |
| screech (tyre screech) | entering a hard slide (speed > 3.5 m/s, sideways slip > 2.2 m/s, yaw > 1 rad/s); a real wipeout (not reset/fall); being rammed or bumped by a faster chair (closing > 2.5 m/s) | one screech per slide (latch clears below 60 % slip), 0.8 s cooldown per chair, pitch 0.94 to 1.08 |
| wallhit (chair hits wall) | ChairMotor Impact on non-chair contact, volume from horizontal velocity change (1.6 m/s = quiet, +5 m/s = full) | 0.7 s cooldown per chair, so scraping along a wall plays once |
| giggle | a paper stack slips someone other than its dropper; a pen ejects a seated rider | 1.6 s global cooldown; played at the victim |

Audio goes through the existing `Sfx` pool (24 sources, per-id rate limit, `Sfx.Volume` from Settings). The decisions live in `ChairAudioRules` and are covered by `OCCAudioSelfTest` (51 checks, all pass, `evidence/audio_selftest.txt`). The project has no Unity Test Framework package, so this is a menu/self-test like `QrSelfTest`.

## 4. Map variety

Additions only, no route, gate, wall, collider, lift or bot change (diffs: 0 removed lines). Drafted by four parallel agents to scratch copies, each reviewed by a second agent, compiled with Unity's own compiler, then checked by bot races and screenshots.

| Map | Added |
|---|---|
| Overtime Circuit | zone boards (RECEPTION / HAPPY 25 YEARS, BRENDA!; MEETING ROOM B / BOOKED UNTIL 2031; OPEN PLAN; SERVICE CORRIDOR / LIGHT FAULT REPORTED 2019), named corner boards (COPIER CURVE, COUCH CORNER, VENDING BEND, WET FLOOR WHIRL), balloons, two ceiling fans, a flickering tube, a printer spewing paper |
| Hot Desking | hanging department signs, fire exit, facilities ticket, print room, ceiling fans, background life |
| Last Slice | route flags on the Prairie pods matching the tape lines, zone banners, Kitchen Corner turn cue, finish dressing |
| Afterparty | rotating HEAD OFFICE station in orbit (moved up and right today so it no longer stacks behind the lobby signs), Orbital Bend mast, return vehicle, altitude boards on the Spiral |

Bot races with items on, 2 per map (`track_luc_*.md`): every map completes; finishers 5 to 6 of 8; no new wipeout types. Medians are higher than the Nov 9 items-off runs because items add slips and pens.

## Files

New: `Scripts/Presentation/AudioRules.cs`, `Scripts/Presentation/PusherFx.cs`, `Editor/OCCAudioSelfTest.cs`.
Changed today: `Presentation/Sfx.cs`, `Presentation/ChairAudio.cs`, `Presentation/PushStick.cs`, `Items/RaceItemsRuntime.cs`, `Core/GameRoot.cs`, `Maps/MapBuilder.cs`, `Maps/Tracks/HotDeskingTrack.cs`, `LastSliceTrack.cs`, `AfterpartyTrack.cs`, `Editor/OCCInspectCore.cs`, `Editor/OCCValidation.cs`.
Unchanged: character, chair, prop assets, scenes, project settings. Backups: `_baseline/luc_2026-11-12/`, previous build `Builds/Office Chair Chaos_cfd0c926`.

## Validation

Full runtime suite: PASS 1510, FAIL 265, WARN 87 (Nov 8 baseline FAIL 272). Same categories: skin.stretch and stick poses, both pre-existing. New row: C06 seat.hover also fails on H04 (it already failed on H02 on Nov 10); C06's seat check is known to vary and nothing in seat fitting changed.

## Outstanding

1. Play the live link once by hand (the automated check confirms the new build id; the Unity Play page needs a consent click, so the live page itself was not played by the test browser).
2. Luc's map concept image and any real music files: not received.
3. Hear the mix with a person: volumes are set by numbers, not by ear.
4. A human protein-bar run in the browser to hear the music speed-up end to end.
5. Phone performance: not measured (no phone connected).
