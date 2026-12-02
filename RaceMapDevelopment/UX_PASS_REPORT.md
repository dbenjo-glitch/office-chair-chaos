# UX improvement pass (2026-11-22)

This pass covers the UX brief: input correctness, the menu hierarchy, race setup, onboarding, handling feedback, route guidance, the HUD, results, and control presets. It was built and tested in the Unity editor. **It has not been tried on a phone.** Published to Unity Play on 2026-11-22 at 19:20 as live build e892cc0d (same public link). It replaces cf249380, which is kept in `Builds/Office Chair Chaos_cf249380`.

Saves and unlocks are kept. New save fields get defaults when an older save loads (`SaveSystem.Load` fills them in). No existing field was renamed or removed. A backup of every script and editor file from before the pass is in `_baseline/ux_pass_2026-11-22/scripts_editor_before_ux.tgz`.

## What changed

### 1. Input, hints, text, safe areas

| Change | Where |
|---|---|
| Each touch control tracks its own pointer ids, so two fingers on PUSH, or one finger leaving while another stays, are handled correctly. Sliding a finger from BRAKE onto PUSH swaps the control without lifting. | `UI/TouchHoldAction.cs`, `UI/TouchHitArea.cs`, `UI/Hud.cs` |
| Stuck-input guard: an app pause, focus loss or pause menu releases every held control, the stick and the touch state. | `Hud.ReleaseAll` / `ReleaseHeldTouch`, `Input/PlayerInputAdapter.cs` |
| Stick rule: a diagonal steers, and only a clearly downward stick brakes (y < -0.7 and \|y\| > 1.4 \|x\|). | `Input/PlayerInputAdapter.cs` |
| Prompts follow the last device used (touch, keyboard or gamepad): "Hold PUSH", "Press X or Shift", and so on. Every tip, Training step and item hint uses them. | `Input/InputPrompts.cs` |
| HUD labels are ASCII only, and long text shrinks to fit (best fit, with a minimum size) instead of clipping. | `UI/UIKit.cs`, `UI/Hud.cs` |
| The safe-area root (existing `SafeAreaFitter`) now holds the HUD and every new menu screen, so notches and rounded corners are avoided. | `Core/GameRoot.cs` |

### 2. Menus, setup, garage, onboarding

| Change | Where |
|---|---|
| Main menu: QUICK RACE is the big primary card. It opens race setup on the last-used track, so the last race is **two taps** away (QUICK RACE, START), or one via RACE AGAIN on the results screen. (The last mode is saved as `lastMode` but not used yet: Quick Race is always a race.) Below it: Play With Friends, Other Modes (Jousting, Hot Seat), and Learn to Play (marked NEW until Training is done). Customize and Settings are secondary buttons. | `Core/MenuScreens.cs`, `UI/MenuKit.cs` |
| Race setup: a track preview image, laps, difficulty, the track's feature, a loadout summary with CHANGE LOADOUT, and START RACE. Joust setup works the same way. | `MenuScreens.ShowSetup`, `Maps/Tracks/TrackInfo.cs`, `Resources/TrackPreviews/*.png` (made by `Editor/OCCTrackPreviews.cs`) |
| Garage (Customize): chair, wheels and pusher with the chair-point balance. | `MenuScreens.ShowGarage` |
| Settings: a Touch Controls section for the preset, left-handed layout, size, opacity and edge inset, with a live preview. | `MenuScreens.ShowSettings`, `Input/ControlPrefs.cs` |
| Back: Android Back or Escape goes back one screen and pauses during a race. | `GameRoot.MenuBack` |
| Training takes about a minute in 7 steps: push, steer, brake, wobble/lean, fast turn, items, practice run. It uses the default chair. Each step highlights its control and shows a progress bar. A wipeout retries only that step. The items step gives you a real protein bar to use. | `Modes/TrainingMatch.cs` |

### 3. Handling feedback, route guidance, HUD

| Change | Where |
|---|---|
| The wobble meter shows words as well as colour: STEADY, WOBBLY, TIPPING! (pulsing). A warning appears before a wipeout. | `UI/Hud.cs`, `Modes/MatchBase.cs` |
| Reset is hold-to-reset (0.6 s ring) with a 3 s cooldown. It flashes "RESET +2s" and "RESET READY IN n". The camera snaps behind the rider on respawn, and the respawn point is clamped to the track. | `Modes/RaceMatch.cs`, `Presentation/FollowCamera.cs` |
| Wipeout text is combined into one line, and contextual tips appear (the first wobble, the first item). | `Modes/MatchBase.cs`, `Items/RaceItemsRuntime.cs` |
| Next-turn cue under the timer: an arrow plus "TURN 30 m" or "SHARP 15 m". Wrong way and missed checkpoint now say which way to go. The countdown states the objective. | `Hud.SetNextTurn`, `Modes/RaceMatch.cs` |
| Decluttered HUD: a compact standings list, a smaller dimmer timer, and the tip line under the timer. Empty panels are hidden. | `UI/Hud.cs` |

### 4. Polish, results, presets

| Change | Where |
|---|---|
| The results screen shows placement, time and a points breakdown. RACE AGAIN is the primary button, with CHANGE TRACK and MENU beside it. | `GameRoot.ShowResults` |
| Control presets: **Classic** (stick, PUSH, BRAKE, LEAN buttons), **Simple** (no LEAN buttons; lean is assisted from steering at speed) and **Easy** (auto-push; BRAKE stops it). | `Input/ControlPrefs.cs`, `Input/PlayerInputAdapter.cs`, `UI/Hud.cs` |
| Left-handed layout (mirrored), control size 0.8 to 1.3, opacity 0.35 to 1, and an edge inset. | same |
| Haptic pulses on entering TIPPING!, item use, wipeouts and push ticks. They respect the Vibration setting. Android and WebGL use the pulse length. A native iOS build gets one buzz for big or important cues only. iOS Safari ignores web vibration. | `Core/Haptics.cs` |

The later polish in this pass hides the info and timer panels while they are empty (Training countdown) and moves the wobble bar clear of its caption.

## What was tested (editor, Play mode)

| Test | Result | Evidence |
|---|---|---|
| `OCCUxTest`: 24 checks driving the real HUD widgets with simulated pointers. It covers two thumbs; two fingers on one button; slide-off/slide-on; the stick diagonal rule; focus loss and app pause; pause/resume; hold-to-reset with cooldown; the Simple, Easy and Classic presets; left-handed layout; prompt wording per device; the item tip; the next-turn cue; all 7 Training steps; a wipeout retry; the Training reward and results; and console errors. | **24/24 PASS**, 0 console errors (final run 15:13). The items step passes through a real ITEM tap and protein-bar boost, including after the forced wipeout retry. | `evidence/ux_test.md` |
| `OCCLeftoversTest` (item regression after the merge, and again after the gas taper change) | 20/20 PASS both times | `evidence/leftovers_test.md` |
| UI sweep rerun after the polish (16:05) | Training countdown has no empty panels; the WOBBLE caption is clear of its bar; race HUD unchanged | `evidence/shots/ui/` |
| UI screenshot sweep: every menu screen and 3 HUD presets plus Training, at 2400x1080, 1920x1080, 2560x1080, 1600x1200 and 1334x750 | 50 shots reviewed. No overlaps or clipped text on phone sizes. Two issues were found and fixed (see polish). | `evidence/shots/ui/` |
| Post-merge bot races, all 6 maps, items on | see below | `evidence/track_uxreg_*.md` |

### Post-merge bot races (items on, 4 bots, time scale 2)

The first pass ran 2 races per map, all 6 maps (`evidence/track_uxreg_*.md`). Every race completed with no exceptions, and 6 of 8 riders finished on every map (the field is run to the end, so DNFs are riders still out when the race closed). Warehouse, Overtime, Afterparty and Last Slice had only item wipeouts (slips, pen hits) plus fire on the Afterparty and Hot Desking fire rows. **Mail Room and Hot Desking showed new tilts: 4 each.**

Investigation used an eject logger with item state (`evidence/gasspy*.txt`) and per-chair tilt trails (`evidence/tilttrail.txt`, `fix2_log.txt`). Every tilt involved a speed item, and none came from the UX code:

- **Mail Room:** boosted bots crossed the Returns Belt at up to 4.7 m/s and climbed the ramp at 5.7 m/s, then pitched over. The belt crossing was already a known weak spot (Nov 18 notes); boosts made it frequent. **Fix:** a new `MapData.noBoostZones` list. Bots never fire a protein bar or leftovers inside a zone or within 8 m of one. Mail Room marks the Returns Aisle, and bots there also cap speed at 3.2 m/s on the belt and 3.6 m/s on the ramp, braking above that, which cuts the item drives. Humans are not limited and can brake.
- **Hot Desking:** H01 mesh office chairs on gas tipped forward at the Working As Intended corner exit. **Fix:** the gas drive now backs off from 5 deg of lean and is fully off by 15 deg (it was 12 to 30 deg), so it never keeps shoving a chair that is already pitching.

| Map (items on) | Before the fixes | After the fixes |
|---|---|---|
| Mail Room | 7 tilts in 5 races | **0 tilts, 0 impacts, 0 resets in 4 races**; 12/16 finished, median 108.5 s (`track_fix2_mail_room.md`) |
| Hot Desking | 8 tilts in 8 races | 3 tilts in 8 races (`track_fix_hot_desking.md`, `track_fix2_hot_desking.md`) |

The remaining Hot Desking tilts are all at the same corner. The trail shows the chair lifting onto one caster in a full-lock turn after braking from 6.6 m/s; neither gas nor push was acting during the tip (fewer than 2 casters down disables both). The same corner tipped a bot once with items off on Nov 18. **Left as is:** a bot cornering tune, not an item or UX bug.

### Independent code review (after the fixes)

A read-only multi-agent review of everything changed today used 6 area reviewers. Two skeptics then tried to refute each finding. Of 7 findings, 3 were upheld by both, 2 split and 2 were refuted. All were fixed or corrected:

| Finding | Fix |
|---|---|
| Pressing Enter (keyboard or pad) under an intro or confirm card re-pressed the hidden START / BUY button and stacked duplicate cards | `ShowModal` now clears the EventSystem selection |
| A crash or wobble tip still showing when a solo race ended stayed on screen through the finish celebration | `MatchBase.Finish` clears a timed tip |
| The Mail Room belt and ramp speed caps did not brake a **protein-bar** bot: BotBrain raises its brake threshold 1.6x while boosted | New `BotGoal.hardCap`: when a map's bot hook lowers the speed, a boosted bot brakes to it too (`RaceMatch.BotHardCaps` is a test switch, on by default) |
| (split) `lastMode` is saved but never read | Comment corrected; Quick Race is always a race (this report's claim corrected too) |
| (split) Playtest-harness matches still write the save file | Predates this pass; not changed. The UX test restores the save file itself |

Verification after these fixes: UX test 24/24, Leftovers test 20/20, and 12 bot races (Mail Room, Hot Desking, Afterparty, Last Slice; items on) with **0 tilts**. The only Mail Room impact was the known belt east-wall bump, with no item involved. Last Slice lost more riders at the lift with items on, so I ran an A/B with the new braking rule off and on, 4 races each: 5 and 6 of 16 did not finish. The rule is not the cause.

Harness fixes made along the way (test-only, not game changes): the items step now waits for the ITEM button (the HUD notices a new item within 0.25 s) and taps again after a wipeout retry. A step's wording is checked against its first instruction, because the items step switches to a follow-up line once the bar is eaten.

## Needs a real device

None of these can be checked in the editor:

- **Real multitouch:** two thumbs at once, palm contact, slide-on with a real finger, and touches during a phone call or notification shade. The simulated pointers prove the logic, not the touchscreen.
- **Android Back** in the browser (WebGL) and in a native build.
- **Notch and rounded-corner safe areas** on actual phones in both landscape orientations, plus browser address-bar resizing.
- **Haptics** on Android Chrome, and in native Android and iOS builds. iOS Safari ignores web vibration, so web players on iPhone feel nothing.
- **Performance:** FPS, memory and heat on a mid-range phone with 4 riders and gas puffs.
- **Legibility and thumb comfort:** text size at arm's length, and whether the Simple preset's ITEM slot and the large-scale layouts are comfortable for real hands.
- **Rotation and resume:** turning the phone, and leaving and returning to the browser tab mid-race (pause should release every control).

Release check before publishing: the WebGL build (92.5 MB, 0 errors, ForwardLit 32 variants) was run in headless Edge (D3D11). The main menu, race setup with preview, intro card and an Overtime race (HUD, next-turn cue, standings) all worked, with no console errors. After publishing, the public page showed the new main menu and the frame served build e892cc0d. The consent pop-up on the Unity Play page was not clicked.
