# Unity implementation log

What was built in Unity during the race map session, how it fits together, and what differs from the designs. Test results are in [PLAYTEST_RESULTS.md](PLAYTEST_RESULTS.md). The designs are in [SELECTED_LEVEL_DESIGNS.md](SELECTED_LEVEL_DESIGNS.md).

Nothing here was pushed or published. The live build stays 486c0d23. The project is not a git repository, so the recoverable baseline is `_baseline/pre_maps_2026-11-09_0112.tgz`.

## How race maps work now

Race maps are built by code at runtime, like the other maps. No new scene or prefab was added. `GameRoot.CreateMatch` calls `TrackCatalog.BuildSelected()` for Race mode. Overtime Circuit is still built by its original code and is still the default.

The player picks a track on the Race screen, on a selector that appears once the catalogue has more than one entry. The choice is saved in `PlayerPrefs` key `OCC_track`. Each track keeps its own best time (`OCC_best_<id>`).

## New files

| File | Purpose |
|---|---|
| `Scripts/Maps/Tracks/TrackKit.cs` | Track centreline (`TrackPath`), continuous drive surfaces, walls, strips (`Band`), paint, signs, gates |
| `Scripts/Maps/Tracks/TrackModules.cs` | `TrackRoute`, the `ElevatorBank` lift and its bot logic, `DeckBarrier`, `DeckHold` |
| `Scripts/Maps/Tracks/MovingSurface.cs` | Moving ground registry, `ElevatorDeck`, `TurntableDeck` |
| `Scripts/Maps/Tracks/TrackHazards.cs` | `FlameLane`, `WindField`, `LowGravityField`, decoration helpers |
| `Scripts/Maps/Tracks/TrackCatalog.cs` | The list of selectable tracks |
| `Scripts/Maps/Tracks/HotDeskingTrack.cs` | Hot Desking: track, lanes, boards, dressing, bot route |
| `Scripts/Maps/Tracks/LastSliceTrack.cs` | Last Slice: playable blockout and bot route |
| `Scripts/Maps/Tracks/AfterpartyTrack.cs` | Afterparty in Orbit: playable blockout and bot route |
| `Editor/OCCChairLab.cs` | Measures chair limits, wrote `evidence/chair_lab_*.md` |
| `Editor/OCCTrackProving.cs` | Editor-only test track with a lift |
| `Editor/OCCTrackTest.cs` | Runs bot races on one track and writes `evidence/track_*.md` |

## Changes to existing runtime code

| File | Change | Effect on existing maps |
|---|---|---|
| `Physics/ChairMotor.cs` | Friction is measured relative to moving ground | None. `MovingSurface.Any` is false on maps with no moving ground, so the velocity is zero |
| `Maps/MapBuilder.cs` | `MapData` gained `laps`, `pointToPoint`, `trackId`, `clHalfWidth`, `gateCl`, `botHook`, `ceilingAt`. `RaceGate.halfHeight` added. `Decor`, `Finish`, `Walls`, `Dress`, `Ceiling` and `Paint` made public | None. Defaults keep old behaviour |
| `Modes/RaceMatch.cs` | Laps from the map, sprint finish on the last gate, gate height check, per-track best time, bots search only between their last and next gate, `botHook` | Overtime re-tested: see PLAYTEST_RESULTS |
| `Core/GameRoot.cs` | Race mode builds from the catalogue, selector on the loadout screen, menu text | Selector only shows when more than one track exists |

## Hot Desking (primary)

Built to the node list and lane table in the designs, with these changes.

| Design said | Built | Why |
|---|---|---|
| Island north of the Cold Desks apex with a 2.2 m channel behind it | Island on the centreline of the apex | The ribbon has no floor north of the wall there. An island on the line still gives 2.7 m each side. A rider on either side passes G3. The north pocket is the obvious next addition if players want that route |
| Supply Closet slot 1.8 m wide | 2.2 m | On a curved slot of about 3 m radius, bots wedged on the island at 1.8 m. The 1.7 m rule was measured on straight gaps |
| Slot runs most of the bend | Island covers the second half of the bend | The island nose sat directly in line with the inside lane's exit |
| No columns | Round columns on the inner point of Facilities Bend and Working As Intended | The inner point of those two corners is a near-zero radius edge. Clipping it stopped a chair dead |
| Booking Board flips to RESERVED and shows the winner, confetti, facilities worker | Not built | Time. The boards and gantries work; the finish moment is a banner only |

Built and working: three-lane rows on fixed race-clock timetables, overhead lane signals, two wall boards, the hop gaps, Supply Closet, Darren's Door, Cold Desks island, knockable clutter, room, signage and sticky notes. Visually checked from the chase camera (`evidence/hd_chase1.png`).

## Last Slice (secondary)

A playable blockout with no decoration beyond what it needs to read. A background agent drafted the file from the design; it compiled first time and I reviewed its behaviour through tests rather than line by line. Its notes: planter positions were not in the design and were chosen; the Suite west wall sits at x = 61.3; tape lines, flag poles, the inflatable slice and ceiling panels were skipped.

The lift timings differ from the design: dwell at the bottom 4.2 s (design 3.6) and at the top 3.4 s (design 2.2). See below.

## Afterparty in Orbit (third)

A playable blockout, ahead of the production plan-only scope in the rankings, because time allowed. A background agent drafted it and it ran on its first compile. Bots completed it in 89.7 to 110.9 s. It has the full route, nine gates, a three-bay lift to orbit, the low-gravity straight, the Spiral, disco tiles and Gary as a block dragon with two flame lanes.

Not built: DJ booth, snack table, Speaker Gap, Boardroom, Earth, space backdrop, drifting props. The low-gravity zone is two 45 degree boxes with a 1.7 m gap, because overlapping fields would double the lift. No phone test, which its production plan requires before dressing.

## Bugs found and fixed while building

| Symptom | Cause | Fix |
|---|---|---|
| Chairs fell through the whole map | A closed path's full length wrapped back to its start, so the floor was one zero-width strip | `TrackPath.Rings` treats full length as the last sample |
| Two corners had no floor at all | Quads on a tight corner have a near-zero inner edge, and the facing test used that edge | `MeshB.Quad` tests the diagonals |
| Chairs tipped near posts | A capsule collider's ball end overhung the chair base at floor level | Capsule caps now sit below the floor and above head height |
| Bots ran into the inner wall of tight corners | They aim far ahead, straight through the corner | `KeepAimOnFloor` pulls the aim back until the chord stays on the floor, and the turn radius caps speed |
| Bots burned at row entrances | Time to the row was measured in a straight line through the corner | Time measured along the route; only lanes reachable from here count |
| Bots caught mid-lane as it lit | They predicted the lane using their burst speed entering it | Predict using the pace through the lane, 3.2 to 3.9 m/s. Flame wipeouts fell from 74 to 30 in six races |
| Bots shuttled between lift doors | They re-picked the "soonest" door as each opened | Each rider picks one door and stays, choosing again only if it left without them |
| Riders rode the lift back down | The top stop left about 1.5 s to get off | Longer stops |
| Doors threw riders at 91 m/s | A collider switched on inside a chair | Soft push zones instead of solid bars |

## Design system notes for the next map

- Keep corner half width below radius, or the inner edge folds.
- Round every convex point a chair can reach.
- `FlameLane.raceClock = true` for any timetable that matters.
- Any new bot route should reuse `HotDeskingBots.KeepAimOnFloor`. It is currently private to that class; if a third map needs it, move it to `TrackModules`.

## Visual pass (after the race map session)

All three maps were dressed. Nothing was changed in routes, gates, flames, lifts, bots or colliders; a text comparison of nodes and gates against the previous code matched on all three maps. Before and after contact sheets are in `evidence/shots/` (`before_*`, `after2_*`), and release-build screenshots in `evidence/shots/release/`.

New files: `Scripts/Maps/Tracks/TrackDecor.cs` (models with no colliders, posters, room shells, light pools, beams, bunting, balloons, disco ball, star field, procedural Earth, tiled floor materials), `Resources/OCC_WorldText.shader` and `.mat` (sign text that respects depth and shows only its readable side), `Editor/OCCTrackShots.cs` (contact sheets from about the chase camera position).

Asset sources actually used: Tripo models already in the project (desk, filing, copier, vending, couch, coffee, watercooler, whiteboard, wet floor, cone, plant), the existing CC0 decor, and textures, materials and geometry made in Unity code. **No new Tripo, Blender or Unity-generated assets were added**: Tripo is signed out in the browser pane, Blender is not installed, and the Unity AI generators package is not in the project.

Hero slots are coded and show a primitive stand-in until a model with that id is registered: `hero_gary`, `hero_dj_booth`, `hero_satellite`, `hero_pizza_slice`, `hero_pizza_box`, `hero_extinguisher`, `hero_mascot`.

Render cost in the editor during a race (`evidence/shots/render_cost.txt`), draw calls / triangles drawn: Overtime 395 / 613k (the reference), Hot Desking 371 / 628k, Last Slice 604 / 720k, Afterparty 535 / 657k. Not measured on a phone.

## Tripo landmark models

Six models were generated on the owner's Tripo account by text prompt (H3.0, standard quality, 25 credits each, 150 of 165 credits used), reduced with `TripoOptimizer` and registered as props: `hero_gary` (9.1k triangles), `hero_pizza_slice`, `hero_dj_booth`, `hero_mascot`, `hero_satellite` (about 5k each) and `hero_extinguisher` (2.5k). Source GLBs are in `_tripo_source/`, licence notes in `ASSET_CREDITS.md`. All are visual only, with no colliders.

`hero_pizza_box` was not generated (15 credits left, 25 needed), so Last Slice's counter keeps its stand-in. Gary rides a thin parade deck on his original four collider legs; the legs and the safe gap between them did not move. The mascot stands on a plinth to clear the partition. Gary and the DJ booth use `TrackDecor.FullBright` to stay readable in the dark hall. Close-ups: `evidence/shots/hero_closeups.jpg`, `hero_views2.jpg`, final sheets `final_*.jpg`.

## Published

Published to Unity Play on 2026-11-09 at 14:59 at the owner's request, as live build e1d694aa (it replaces 486c0d23). The previous build is kept in `Builds/Office Chair Chaos_486c0d23`. Checked on the live build frame after publishing: `evidence/shots/release/live_hot_desking.png`.

## Classmate email changes (2026-11-10)

Requested by a teammate's email; all built and tested in this session.

| Request | What was done | Where |
|---|---|---|
| Mesh chair (H01) looks generated | Albedo smoothed to a clean charcoal (it was speckled patchwork); 3,156 double-sided quads fill the holes in the backrest, fitted to the backrest surface | `Models/Generated/H01_albedo.jpg`, `H01_mesh.asset`; originals in `_baseline/textures` |
| Whiteboard looks generated | Rebuilt from primitives: aluminium frame, white board, marker tray, race-plan doodles both sides, legs and casters. Same bounds, so prop colliders do not change | `Models/whiteboard.prefab` |
| Monitor in the back looks generated | It was the Tripo desk's monitor (menu backdrop and maps). Desk rebuilt from primitives with a clean monitor showing a lap chart, keyboard, mug, papers, drawers. Same bounds | `Models/desk.prefab` |
| Giggle when an item hits someone | Paper stack slip (not the dropper's own) and pen hit play `giggle` at the victim | `Items/RaceItemsRuntime.cs` |
| Chair hitting a wall sound | `wallhit` on wall and prop impacts above 1.6 m/s horizontal change, 0.7 s cooldown per chair | `Presentation/ChairAudio.cs` |
| Chair rolling sound | One looping `roll` per play chair, volume and pitch follow ground speed, silent airborne and after the match. Replaces SeatAnimator's loop. Waits for the clip to decode (WebGL) | `Presentation/ChairAudio.cs` |
| Tyre screech on turns, wipeouts, bumps | `screech` once per slide on hard turns, on wipeouts (not resets or falls), when rammed or bumped by a faster chair; shared 0.8 s cooldown | `Presentation/ChairAudio.cs` |
| Faster music during protein bar | Music pitch x1.15 while a human rider is boosted, on top of the final-lap 1.12; restored when the boost ends or the rider finishes | `Presentation/Sfx.cs`, `Items/ItemHolder.cs`, `Modes/RaceMatch.cs` |
| Rowing paddle, leaf blower, pool noodle pushers | New PUSHER selector on the loadout (Signature, Broom handle, Rowing paddle, Pool noodle, Leaf blower), saved in `SaveData.pusher`, player's rig only. Models stood up per `PushStick.Baked`; the blower is flipped nozzle-down and the noodle slimmed to 30 % across | `Presentation/PushStick.cs`, `Core/GameRoot.cs`, `Core/SaveSystem.cs` |

Not done: the email mentioned a new map idea and per-map music, but neither was attached.

Published to Unity Play on 2026-11-10 at 18:17 as build cfd0c926 (replaces e1d694aa, kept in `Builds/Office Chair Chaos_e1d694aa`). Same public link.

## Luc feedback pass (2026-11-12)

Full write-up with the checklist, audio behaviour and evidence: [LUC_FEEDBACK_REPORT.md](LUC_FEEDBACK_REPORT.md). In short: pusher skins (paddle, noodle, blower) for riders without a designated stick, bots wear random skins, per-skin stroke feedback (PusherFx); protein-bar music eases to x1.2 (MusicBoostState); giggle cooldown; audio rules self-test; validator checks stick thickness per section; additions-only variety pass on all four maps. Built, browser-tested and published 2026-11-12 15:17 as build 2bc674b4 (same link).

## Organic track pass (2026-11-18)

Design: the Claude Doc "organic track" design (the environment sets the route; no painted track). Built in this session.

| Change | What was done | Where |
|---|---|---|
| New map: The Mail Room | 2 laps, three hairpins, Returns Belt, Franking Platform (0.3 m), Internal Express tailwind, Trolley Run, Tube Station blowback; shortcuts Small Parcels Aisle (human line), Signature Required hatch, Drop Box slot. Concrete floor, stocked-rack walls, no centre line | `Maps/Tracks/MailRoomTrack.cs` |
| New map: The Warehouse | 1 long lap (366 m): raised dock (+1.2 m), forklift crossings (timed lanes, visual forklift), Pallet Hump, Bay 3 ramp, Stock Take Gap, Crate Gap | `Maps/Tracks/WarehouseTrack.cs` |
| Textures | Procedural concrete (saw-cut panels) and a stocked rack face (uprights, beams, cartons, wrapped pallets) | `Maps/MapTextures.cs` |
| Overtime retrofit | Centre dashes, lane edges and chequer start removed; worn band, hazard-tape start, wayfinding signs, corner columns with noticeboards and coolers, furniture runs, named desk pods. Route, gates and bot data unchanged | `Maps/MapBuilder.cs` |
| Hot Desking retrofit | Walls re-skinned as fabric partitions with worktop caps and monitors; white edge paint removed | `Maps/Tracks/HotDeskingTrack.cs` |

Fixes found by bot races, a tilt logger and two independent code reviews (8 + 4 reviewer agents, each finding re-checked by a skeptic):

- Mail Room, Return to Sender: every version with the 0.3 m platform drop in or beside the hairpin tipped chairs (front, slow, mostly H01). The logger showed why: a floor quad across the full width, twisted where the floor drops in a turn, splits into a near-level triangle and a steep sliver (a 14 degree sawtooth). The platform now comes down on the straight Internal Express (x 24 to 17, 3.6 degree peak); the hairpin, slot and Sorting Floor are level, and the slot ramp and platform face are gone.
- Collider floors (`ExactFloor`) are split into the same number of strips across the width in every quad. Splitting only the twisted quads left T-junctions that the 2.5 cm caster spheres caught on (new tilts at the platform ramp crest).
- Hollow walls filled with invisible solid boxes (Pigeonhole Wall, platform-edge shelving, the wedge behind the two west hairpins), and the Trolley Run push acts only over the open floor (z 20.6 to 25.4). Bots had been shoved into the hollows and reset every 30 s.
- Tube Station: bots waiting for the blowback stopped with a target of 0, which only brakes to 1.2 m/s and then coasts about 4 m into the box; they burned every 7 s. They now hold with a negative target (brake to a stop) well short of x 22, at the hatch and on the main line.
- Returns Belt push ends 1.2 m short of the east wall: it pinned chairs on the wall (impacts and resets at (47.6, 13)).
- Warehouse: the Slope and Pallet Hump solids start 4 cm under the slab instead of 5 mm, which was inside the physics contact distance, so their end faces acted as lips (the earlier tilts at the slope foot and hump). Corridor and pocket rack walls get a texture sized to the wall (it was stretched 3.6 to 7 times); tall rack ends are capped.
- Overtime: corner column shafts stop at 1.8 m (no collider above 1.64 m, so the chase camera could clip them).
- Match teardown calls `Resources.UnloadUnusedAssets()` so each race's runtime meshes and uncached materials are freed (older leak, found by the review).

Belt push and tube timing were the last changes: the belt shove now ends 1.2 m short of the east wall (it still causes about one lap-1 reset or tilt per 3 races there, from pack crossings on the moving belt); bots held at the Tube Station time the crossing from a standing start (2 m/s).

Published to Unity Play on 2026-11-18 at 15:58 as live build cf249380 (replaces 2bc674b4, kept in `Builds/Office Chair Chaos_2bc674b4`). Same public link.

## Forgotten Leftovers, Tripo props, UX pass (2026-11-22)

Published to Unity Play on 2026-11-22 at 19:20 as live build e892cc0d (same public link). It replaces cf249380, which is kept in `Builds/Office Chair Chaos_cf249380`.

**Forgotten Leftovers** (boost item, from the user's GLB and MP3). It gives a 10 s gas boost: +35% top speed plus a forward drive that needs no PUSH. There are visible lunchbox pickups in every second item row, and it is also in the random item roll as a catch-up item. Full write-up: [FORGOTTEN_LEFTOVERS.md](FORGOTTEN_LEFTOVERS.md).

**Tripo props** (the 8 GLBs from tripoassets.zip, optimised with TripoOptimizer, registered in OCCSetup.PropDefaults, placed with `TrackDecor.Hero`, visual only with no colliders):

| Map | What was placed |
|---|---|
| Mail Room | The mail cart on the Trolley Run (amber lamp on top). Three pneumatic tube stations: one at the Tube Station riser, two on the north wall. Four conveyors on the shelving tops at z 27.5, carrying boxes. Pallet-rack end frames on the island blocks, with a shipping crate on top. Sorting desks were tried here but were hidden behind 1.5 m walls, so they moved to the Warehouse. |
| Warehouse | The forklift crossings use the forklift model (pallet, wrap, beacon, sign). Export Crates stack. A despatch corner with two sorting desks, two pallet jump ramps (as props) and a crate. |

**UX pass:** menu hierarchy, race setup with track previews, garage, settings with touch-control presets, Training in 7 steps, multitouch fixes, hold-to-reset with cooldown, next-turn cue, results breakdown. Full write-up: [UX_PASS_REPORT.md](UX_PASS_REPORT.md).

**Physics fixes found by the post-merge bot races.** With items on, Mail Room and Hot Desking showed new tilts. Tilt trails (`evidence/tilttrail.txt`) showed every one involved a speed item:

- Gas drive lean taper tightened. In `ChairMotor`, the gas drive now backs off from 5 deg of lean and is fully off by 15 deg; it used to run from 12 to 30 deg. The drive acts at the centre of mass, and caster drag at the floor turns it into a forward pitch. The mesh office chair (H01) was tipped forward at 2–3 m/s by gas that was still pushing at 20–25 deg (Hot Desking, exit of the Working As Intended corner).
- New `MapData.noBoostZones`: bots never fire a protein bar or leftovers inside a zone or within 8 m of one (`RaceItemsRuntime.NearNoBoostZone`, `BotItemUser`). Mail Room marks the Returns Aisle (x 40.5 to 49.5, z 7 to 27). Mail Room bots also cap their speed across the Returns Belt (3.2 m/s) and up the ramp to the Franking Platform (3.6 m/s). Boosted bots crossed the belt at 4.7 m/s and climbed the ramp at 5.7 m/s, then pitched over. Braking cuts both item drives, and the bot brakes above cap + 1.2 m/s, so a boosted bot slows to a safe speed. Humans keep the hazard and can brake themselves.

Result (items on): Mail Room 0 tilts in 4 races (was 7 in 5); Hot Desking 3 in 8 (was 8 in 8). See PLAYTEST_RESULTS.

Code review fixes (later on Nov 22): `GameRoot.ShowModal` clears the EventSystem selection (Enter no longer re-presses the button under a card). `MatchBase.Finish` clears a timed tip. New `BotGoal.hardCap`, set by `RaceMatch` when a map's bot hook lowers the speed, so protein-bar bots brake to map caps too; `RaceMatch.BotHardCaps` is a test switch. The `SaveData.lastMode` comment is corrected (the field is not read yet).

## QA and stabilisation overhaul (2026-11-29)

Full report: [QA_OVERHAUL_REPORT.md](QA_OVERHAUL_REPORT.md).

- Wheel sinking: floor art lowered to the collider on 8 map files (at most 3.5 mm), and WheelVisuals support-point contact. Worst depth 4.0 to 0.3 cm over 140 probe rigs.
- Physics: landings no longer eject riders, slow-motion damping fixed, gas taper measured against the floor.
- 22 bugs from two independent multi-agent reviews fixed: race wrong-way, progress, recovery through walls, Hot Seat reset spam, camera clipping, gamepad pause, allocations, and more.

Published 2026-11-29 09:51 as live build b7199157 (e892cc0d kept in Builds/).
