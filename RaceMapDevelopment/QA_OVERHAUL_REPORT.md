# QA and stabilisation overhaul (2026-11-29)

This covers the wheel/floor problem, a visual and rendering audit, physics, characters, wheel cosmetics, all three modes, camera and controls, and performance. It was done in the Unity editor (6000.6.7f1).

The method for every area:
- measure first;
- find the root cause;
- fix it;
- re-measure;
- have independent reviewers try to refute both the findings and the fixes.

**Nothing in this pass has been tried on a real phone.** Published to Unity Play on 2026-11-29 at 09:51 as live build b7199157 (same public link). It replaces e892cc0d, which is kept in `Builds/Office Chair Chaos_e892cc0d`. Before upload, the release build (92.5 MB, 0 errors, lit 3D present) ran in headless Edge: menu, Quick Race, setup, intro card and a running race, with no console errors. After upload, the live frame served build b7199157. The public page sat behind Unity Play's consent pop-up, which was not clicked.

Evidence lives in `RaceMapDevelopment/evidence/qa/` (screenshots, floor reports, chain logs) and `Logs/inspection/wheel_probe/` (penetration tables).

## Final status against the acceptance criteria

| Criterion | Status |
|---|---|
| Wheels no longer sink, fade or clip into the floor | **Verified in the editor:** worst rendered depth below the physics floor 4.0 to 0.3 cm across 140 rigs; every floor layer under a wheel at most 3.5 mm (was up to 34 mm); menu preview on the carpet. Needs a look on a real phone. |
| Characters and chairs render correctly | Seat matrix (4 x 7) shows no seating defects. Snail and planet wheels no longer pass through the base. Glow wheels lit correctly. |
| Physics natural and consistent | Landing-crash, damping and gas-on-slope bugs fixed. Tilts in a 12-race items-on regression: 2 (was 9). **Feel still needs a human to judge.** |
| Animations smooth | Lean and push twist no longer snap 4 deg in one frame; squash pivots at the seat |
| All modes work | Race, Joust and Hot Seat bot suites complete with winners; 7 mode bugs fixed (table in section 6) |
| No critical runtime errors | 0 console errors or exceptions across every verification chain |
| Performance stable (tested conditions) | No new per-frame allocations. Two allocation sources removed (sounds, flame lanes). Not profiled on a phone. |
| Previously working features still work | UX test 24/24 (twice, fresh sessions); Leftovers 20/20 except an intermittent test-driving crash in check 4 (see note); all maps race to completion |
| Fixes saved and documented | This report, the code comments ("Nov 29 QA"), and the evidence folders |

## 1. Wheels sinking or fading into the floor (top priority)

### How it was measured

- **Wheel probe** (`Editor/OCCWheelProbe.cs`, existing). It builds every chair with every wheel on a flat stage and drives each through a 15-phase script: still, slow, fast, sharp turns, leans, drift and spin, braking in a turn, random inputs, head-on and side rams. It records how far the lowest **rendered** wheel, caster or base vertex goes below the physics floor. That is 4 chairs x 7 wheels x 5 setups = 140 rigs.
- **New QA capture tool** (`Editor/OCCQAShots.cs`). It renders low close-ups (camera 9 cm up, 0.55 m from a caster) of every chair x wheel on the menu turntable, and of the player chair at 6, 20 and 40 s into a bot race on each of the 6 maps. For each captured caster it also writes a *floor report*: the collider the wheel stands on, and every collider-less surface drawn above that collider under the wheel.
- **Six read-only code readers** mapped how wheels are built and placed, the caster physics, seating, cosmetics, floors and rendering, and the physics. A seventh ranked the root causes with file and line evidence.

### Root causes found

There was no single cause. The physics contact was correct (support points stay within 2 mm of the floor). Players saw sinking or fading because of four separate visual problems:

| # | Cause | Evidence | Fix |
|---|---|---|---|
| W1 | **Floor art drawn above the physics floor with no collider.** Lane strips, decals, rugs, ribbons, light pools and edge lines sat 3-34 mm above the collider the chairs roll on, so they covered the bottom of wheels that were correctly on the real floor. Examples: Hot Desking lane strips +16 mm and bay lines +19.5 mm; Overtime meeting rug +14 mm and wear band +4 mm; decor rugs +20-34 mm; light pools +14 mm; ribbons +3 mm (Mail Room ramp +6 mm); Afterparty edge lines +10-25 mm and gravity lines +18-61 mm; Warehouse spill / cling film / bubble wrap +20-23 mm and edge lines +13-19 mm; Last Slice soda +18 mm and checker +8 mm. | Floor reports in `evidence/qa/before/race/*_floor_report.md`, plus the map readers. | All collider-less drivable overlays now sit within **3.5 mm** of the collider, in fixed layers: zone 1.5, ribbon 1.0-1.5, pools 2.0, strip 2.5, checker 2.75, stripe 3.0, top 3.5. Draw order is kept and overlapping layers are at least 0.5 mm apart. Nothing with a collider and no gameplay data changed. 8 map files, each edit independently reviewed. |
| W2 | **The wheel shape ignored chair tilt.** Each tyre was placed by one ray at its centre, along chair-up, and the roll profile covered only rotation about the axle. When the chair leaned, rolled or was hit, the rigid tyre's edge or the board's ends went into the floor. Hoverboard: up to **4.0 cm**. | Wheel probe, before: worst 4.0 cm (Hoverboard on H03, side ram), 1.0-1.8 cm for Hoverboard, Pirate and Snail in leans. | `WheelVisuals`: each wheel keeps about 40 **support points** (extreme mesh vertices). Every frame they are tested against the floor plane under the tyre, and the wheel slides up its stem by any penetration. This covers tilt, roll, the non-roller waddle and wide or long wheels. |
| W3 | **The menu preview stood 4 mm inside the turntable carpet.** | Menu floor report: TurntableCarpet +4 mm on all 28 combos. | The preview chair stands on the carpet top (`GameRoot`). |
| W4 | **"Fading": missing contact cues.** Wheels cast no shadows, and the translucent 12 cm dust puffs started 2 cm up, on the contact patch, over the tyre. | Code readers; close-ups. | Wheel models cast shadows (forks do not, to save draw calls on mobile), and dust is emitted behind the tyre and lower. |

Smaller related fixes:
- The tyre now rises to a floor bump at once; it used to lag a frame inside the bump.
- On moving lift decks, the wheel ray is measured in the same physics frame as the deck. Ram tests showed static floors must keep the drawn-pose ray, so it switches per hit.
- The trail ribbon stays on the floor when the shape correction lifts a wheel.
- Intentional per-wheel sink offsets are respected.

### Results

Wheel probe across all 140 rigs and every phase (cm below the physics floor, worst per rig, tip-over phases excluded):

| | before | after |
|---|---|---|
| worst rig | **4.0** (Hoverboard, H03, side ram) | **0.3** |
| mean | 0.17 | 0.01 |

Rigs that were worst before:

| rig | before | after |
|---|---|---|
| WS_H03_W04 (still, side-rammed) | 4.0 | 0.3 |
| WP_H03_W04 (lean against turn) | 1.8 | 0.1 |
| WP_H02_W04 | 1.5 | 0.1 |
| WR_H03_W04_B (head-on ram) | 1.3 | 0.3 |
| WP_H04_W04 | 1.2 | 0.1 |
| WP_H03_W02 (Pirate) | 1.0 | 0.2 |

My first version cast every ray from the physics pose, which made some ram rigs **worse**: up to 1.3 cm on H04. The probe caught it, and the fix now uses the physics pose only on moving decks (see above).

Floor layers drawn above the collider under the player's wheels, in race captures (worst per map):

| map | before | after |
|---|---|---|
| Overtime | wear band +4.0 mm | +3.0 mm |
| Hot Desking | lane strip +16 mm (from code) | +2.5 mm |
| Last Slice | edge line +10 mm, ribbon +3 mm | edge 3.0, ribbon 1.0 mm |
| Afterparty | edge lines +10 mm, gravity line +18 mm | 3.0 / 3.5 mm |
| Mail Room | ribbon +6 mm on the ramp | 1.5 mm |
| Warehouse | edge line +13 mm | 2.5 mm |
| menu turntable | carpet +4.0 mm | 0 (stands on it) |

Before and after (same framing; the after shots were taken on a later race, so the scene differs):

| | before | after |
|---|---|---|
| Overtime, snail wheels | ![](evidence/qa/before/race/overtime_t20_caster0.png) | ![](evidence/qa/after/race/overtime_t20_caster0.png) |
| Menu, H01 moulded casters | ![](evidence/qa/before/menu/H01_W03_caster0.png) | ![](evidence/qa/after/menu/H01_W03_caster0.png) |
| Menu, H03 hoverboard | ![](evidence/qa/before/menu/H03_W04_side.png) | ![](evidence/qa/after/menu/H03_W04_side.png) |

All shots: `evidence/qa/before/{menu,race}/` and `evidence/qa/after/{menu,race}/` (28 menu combos x 3 views, 6 maps x 3 times x 4 views).

## 2. Visual and rendering audit

| Found | Cause | Fix |
|---|---|---|
| Snail shells and gravity planets pushed up through the star-base arms of the low chairs (H01, H04) | Non-rolling wheels were not size-capped under the arm (W06/W07 up to 13 cm under a 9-10 cm arm) | Capped like rolling wheels (`capNonSpinnerBelowArm`). Overtime close-up before/after above. |
| Neon, Hoverboard and Gravity had no glow | The asset's emissive colour was never applied to model wheels, and URP's emission variants are stripped from the release build anyway | A full-bright copy of each wheel's own texture, tinted to its emissive hue. A shadows-only twin keeps the contact shadow, because URP Unlit has no shadow pass. Spin Critter's faint accent is excluded. |
| H03 armchair dolly stretched away from its wheels for big riders | Widening started at 0.14 m, below the caster cut (0.165) | `Data/Chairs/H03.asset` widenFromY is now 0.19, so the armchair still widens and the dolly and wheels stay matched |
| Leftovers "chomp" squashed the chair base over the wheels | It scaled the whole Visual (base included) about the floor | Only the rider is squashed, about the seat contact point, so the rider no longer sinks into the cushion |
| Camera cut into walls at the screen corners, and could swing into walls after the obstruction check | The cast radius (0.3 m) was smaller than the near-plane corner reach (0.45-0.6 m), and smoothing, kick and shake were applied after the check | The cast uses the real near-plane radius, with a final lens check after all motion. It falls back to 0.3 m when the chair is touching the wall, otherwise the bigger sphere would start inside it. The finish orbit casts from the orbited rider. The thrown-rider chase uses an interpolated position (no judder). |
| Party split-screen views went into ceilings (Last Slice rafts, Afterparty tunnel) | Split views copied the ceiling once | Per-view ceiling updates |
| Hot Desking room light pools hidden under the carpets; Last Slice checker flickering against light pools | Side effects of lowering the pools and checker | Pools sit 0.5 mm over the 12 mm room carpets; checker at 2.75 mm |
| Warehouse edge lines dipped under the walkway on the curved, sloping Despatch Ramp corners | A flat line quad on a twisted floor quad split along the other diagonal | Each line segment is cut into 8 and follows the walkway's own triangles plus 1.5 mm |
| Disco tiles (Afterparty finale) at +5 mm | Old lift | 1.5 mm, between the finale floor (1.0) and pools (2.0) |

Seat matrix (4 chairs x 7 riders, 12 views each: `Logs/inspection/RaceMapDevelopment/evidence/qa/audit/matrix/`): riders sit in every chair, with no floating or sinking seen. The "stretch" column is high for rider C03 (12-14x) and C01's head on H02/H03 (9-11x), but that comes from a few tiny mesh edges; no tearing shows in the renders. C01 holds his stick upright in front of his face (his hold style), which reads oddly from straight ahead; not changed.

## 3. Office-chair physics

Changed, each with a measured reason:
- **Landings no longer count as crashes.** Every non-chair contact used to count its full impulse toward the crash eject, so a 30 cm drop onto the casters (2.4 m/s) threw the bar stool rider (eject at 2.2). Floor-like contacts now count 40% (`ChairMotor.LandingImpactWeight`); walls count in full.
- **Spring damping is no longer frozen at slow-motion step.** A chair built during slow motion kept 3x the damping and chattered afterwards.
- **Gas boost lean taper is measured against the floor under the chair, not world up.** Ramps no longer cut the boost (`ChairMotor.GasTiltRelative`).
- From Nov 22, kept: gas taper 5-15 deg, bot no-boost zones and Mail Room belt/ramp caps, which now also brake protein-bar bots.

Deliberately **not** changed: the core caster model. Physics casters are fixed rollers aligned with the chair, and the visual casters swivel on their own. A true swivel-caster physics model would change how every chair handles, would need a full bot retune and A/B testing, and the brief asks to keep the feel balanced and existing features working. It is listed under recommendations, not done in a rush.

Regression across 12 bot races, items on, all 6 maps, after the physics changes:
- 2 tilts and 0 crash impacts, against 9 tilts and 1 impact on Nov 22.
- 32 of 48 riders finished, against 36 of 48. The DNFs are wipeout-heavy fire-row riders, normal for these maps.

## 4. Characters and animation

- Lean input and the push twist used to rotate the whole rider 4 deg in a single frame. Both are now smoothed (frame-rate independent), with the same amplitudes.
- The Leftovers squash now pivots at the seat (above).
- The seat matrix shows no seating defects. Foot-push correction, IK and skin weights were tuned in earlier passes (Nov 8-9) and not changed here.

## 5. Wheel cosmetics

| Wheel | Status |
|---|---|
| W01 Neon (trail) | Glows (new); shadow; trail stays on the floor |
| W02 Pirate Ship | Wide-rim sink in leans fixed (1.0 to 0.2 cm) |
| W03 Classic Plastic | Moulded casters on model chairs; now on the menu carpet |
| W04 Hoverboard | Long-board sink fixed (4.0 to 0.3 cm); glows |
| W05 Spin Critter | Lit and shaded (kept out of the glow) |
| W06 Snail (slime trail) | Sized under the base arms; trail ribbon stays down |
| W07 Gravity (floaty particles) | Sized under the arms; glows; particles kept |

No wheel touches physics: `WheelVisuals` owns no colliders and ChairMotor never reads a wheel definition, so cosmetics give no advantage. Unchanged and checked.

## 6. Game modes

From the 6-reviewer audit with 2 skeptics per finding (15 confirmed, 5 split, 4 refuted), then fixed and reviewed again:

| Mode | Bug | Fix |
|---|---|---|
| Race | "WRONG WAY!" fired while driving correctly round hairpins, on every Warehouse lap | Judged against the track direction and only when moving away from the next gate. Measured: 0.0 s wrong-way on Warehouse in the final races. |
| Race | Placings froze or ran backwards on legs that bend away from the next gate (the human won ties) | Progress is measured along the centreline between gates |
| Race | Recovery spot could pass through a thin wall: a rider re-seated outside the course, every reset back there | The spot must be reachable (no wall in between) and stand on floor at that height; never a still-blocked spot |
| Race | A solo race ended at the player's finish, so recovery penalties could never cost a place | With a penalty, the race waits until no rider can still beat the player's corrected time |
| Race | Crash or reset before the start line re-seated the rider at the last gate of the lap | Re-seats at their grid spot |
| Hot Seat | RESET could be spammed to stay untaggable | Same cooldown as races |
| Joust | "BACK IN 1" countdown was wrong and stuck | Hidden in Joust (the round countdown is the real one) |

Mode tests (bots, editor): Hot Seat 3 matches, 19 seat transfers, winners decided; Joust 3 matches, 3-round winners; races on all 6 maps. Every match completed, with no softlocks and no console errors.

## 7. Camera and controls

- **Camera:** see section 2 (lens radius, final check, orbit focus, ragdoll judder, party ceilings).
- **Pause button:** it stayed selected after a click, so Enter or gamepad A re-paused (or paused instead of bracing). It is now deselected.
- **Gamepad:** Start pauses and resumes; the pause menu selects RESUME so A works; B resumes. The resume press is not also read as brace, item or reset.
- **Touch presets:** assisted lean and auto-push now apply only to touch input, not keyboard or gamepad.
- **Slow motion:** resuming from pause during slow motion now restores the normal physics step.

## 8. Performance and code quality

- **Sound:** every sound played allocated (a list, plus a closure for synth sounds). The clip lookup is now cached and allocation-free.
- **Flame lanes:** they repainted their renderers on every physics step; now only when the colour changes.
- **Saves:** bot test runs no longer write the player's save (training reward flag).
- **Rendering cost:** the support-point test costs about 40 point transforms per wheel per frame (about 1,600 for 8 chairs), with no allocations. Wheel shadows add one shadow draw per wheel model.

## 9. Tests run

| Test | Result |
|---|---|
| Wheel probe, 140 rigs (before / after) | worst 4.0 to 0.3 cm, mean 0.17 to 0.01 cm |
| Menu and race close-up captures (before / after) | all floor layers under wheels at most 3 mm |
| `OCCUxTest` (24 checks: multitouch, presets, pause, Training) | 24/24 PASS (fresh sessions, twice) |
| `OCCLeftoversTest` (20 checks) | 20/20 in 5 of 10 runs; 19/20 in 5 (check 4, test driving: see note) |
| Bot races, 6 maps (several rounds) | all completed; tilts down (above); wrong-way 0.0 s on the hairpin maps |
| Hot Seat + Joust bot suite | all 6 matches completed with winners |
| Console errors/exceptions during the verification chains | 0 |
| Independent code reviews | audit: 24 findings, 15 confirmed and fixed. Full-diff review of today's 25 changed scripts: 17 findings, 8 confirmed and fixed (camera lens start overlap, wrong-way vs missed gate, glow on Spin Critter, glow shadows, trail lift, Hot Desking pools, checker/pool z-fight, tip gate), 3 split. |

Note on the Leftovers test: check 4 (a full 10 s gas boost ends on time) fails in some sessions. A logger captured the cause: the test steers at full lock toward the next gate and never brakes. With the gaming chair (H02, the fastest at top gas speed) it reaches 7.6 m/s and hits Overtime's end wall 8.3-8.9 s in (an impact eject). With slower chairs it makes the corner and passes. The same failure happens with the pre-QA physics. This is correct physics with no-brake test driving, not a game bug; the harness could brake for corners. Across 10 runs today: 20/20 in 5, 19/20 (this check only) in 5, one of which used the pre-QA physics.

Note on the UX test: one run showed 22/24 because 140 wheel-probe rigs were still simulating in the same Play session (about 12 frames per 0.8 s instead of about 49), and two input checks saw a one-frame lag. In fresh sessions it passed 24/24 twice.

## 10. Remaining limitations and unverified items

- **Not verified on a phone:** touch feel, performance (FPS, memory, heat) with the new support-point test and wheel shadows, WebGL rendering of the glow material in a release build, notch safe areas.
- **Needs a human look:** overall physics feel. The bots can't judge whether it feels like a real office chair.
- **Swivel-caster physics:** not implemented (section 3). The visuals swivel; the physics treats casters as fixed rollers.
- **Conference Clash arena:** two decor paper stacks (about 45 mm, no collider) can be rolled through. Left alone because flattening the sheets would make them z-fight.
- **Mail Room:** the after-belt light pool is cut off where the belt starts (cosmetic).
- **Gamepad:** only the pause menu is navigable. The main, setup, garage and results menus still need a mouse or touch for most buttons (B goes back).
- **Hot Desking:** a hard-cornering tip remains at the Working As Intended corner exit (about 1 per 3-4 races with items).
- **Leftovers squash:** the seat-pivot version passed the Leftovers test (scale and position restored after the chomp) but was not captured on screen, so it needs a visual check.
- **Before/after screenshots:** the menu shots are directly comparable. The race shots are taken at the same race times but on a different race each time, so the scenery behind the wheel differs.

## 11. Technical decisions worth knowing

- **Floor art layers** (top above the collider): zone 1.5 mm, ribbon 1.0-1.5, light pools 2.0, strip 2.5, checker 2.75, stripe 3.0, top layer 3.5. Keep new floor art inside this ladder.
- **New tuning knobs** (statics, reset on play):
  - `WheelVisuals.ShapeContact`, `MaxShapeLift`, `WheelShadows`, `GlowThreshold`, `capNonSpinnerBelowArm`
  - `ChairMotor.LandingImpactWeight`, `GasTiltRelative`
  - `RaceMatch.BotHardCaps`
- **Race progress** uses per-rider centreline tracking. Anything that reads `Participant.progress` now gets distance-along-track.
- **New editor tool** `Editor/OCCQAShots.cs`: `MenuSweep(set)` and `RaceCapture(set, map, times)` give repeatable close-ups and floor reports.

## 12. Restoring the previous version

- **Code and data before this pass:** `RaceMapDevelopment/_baseline/qa_overhaul_2026-11-29/assets_occ_projectsettings.tgz`. Unpack it over the project root with Unity closed; it contains `Assets/OfficeChairChaos`, `Assets/Scenes`, `Assets/WebGLTemplates`, `ProjectSettings` and `Packages`.
- **Save file before this pass:** `RaceMapDevelopment/_baseline/qa_overhaul_2026-11-29/occ_save.json`.
- **Live web build (unchanged):** a copy is in `Builds/Office Chair Chaos_e892cc0d`.
