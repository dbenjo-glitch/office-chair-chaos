# Test report (Nov 3-5 2026)

The newest results are in *Party Update (Nov 5)* at the end of this file.

Everything here was run in the Unity 6000.6.7f1 editor (Windows) through the bot harness. A bot of skill 0.3 / 0.6 / 0.9 sits in the player's seat and drives through the exact same command path as touch input. Matches ran at 4× time scale. Each suite rotates the player's chair through H01-H04 and the character through C01-C07. Raw logs: `Logs/playtest_report.txt`.

**Not tested:** a real phone (no Android/iOS build module installed), real human hands on a touchscreen, frame rate on mobile hardware.

## What was checked by hand

- Main menu, loadout/customize (character, chair, wheels, buy), settings, pause, results, rematch, menu return.
- The touch path: pressing the on-screen PUSH button through the EventSystem moved the chair at 4.2 m/s and advanced Training to step 2.
- Model orientation for all 4 chairs and 7 characters (lineup), and the lance orientation.
- Jousting results screen awarding +100 Chair Points once.

## Issues found by the bots, and fixes

| # | Found | Cause | Fix | After |
|---|---|---|---|---|
| 1 | Racers stuck 12× at the right-hand meeting table | Bots aimed at a centerline running through the table | Obstacle list per map; bots check whether their path segment crosses an obstacle; table moved off the line | 0-3 stuck events per 4 races |
| 2 | 20+ tip-overs per race | Full-lock steering at speed; wobble correction leaned the wrong way (sign bug) | Speed-scaled steering, fixed lean sign, ease off while wobbling | Tipping in races ≈ 0-1 per 4 races |
| 3 | Bar stool fell over by itself (21 sideways tips at low speed) | Push impulse applied at foot height under a 0.8 m center of mass; narrow 4-caster base | Push applied near the center of mass; stool CoM 0.68, support 0.30, upright 16 (Party Update, Nov 5: CoM 0.62, support 0.35, upright 22, warning 26 deg, eject 52 deg after 0.35 s, push offset 0.09 m; needs the bot A/B) | Stool now finishes races |
| 4 | Joust matches lasting 230 s, 17 knockouts on one side | Symmetric head-on hits: both riders knocked out → draw → repeat | Hit strength weighted by who brought the speed; a knockout needs an edge (faster charge, or brace vs no brace) | Matches 27-97 s, scores 3-0 to 3-2 |
| 5 | Joust bots stuck nose-to-nose in the middle (93 s stuck) | Both pushing, no momentum | Bots back off and line up a new charge; a timed-out round goes to whoever landed more lance hits | Final run: matches 26-51 s, no stuck time |
| 6 | Hot Seat: 16 "reset" recoveries, few transfers | Fleeing into the counter and corners; room too big | 8-direction open-space flee, holders slightly faster than fleers, room shrunk to 25 m, corners filled with props | Transfers 14 → 22 per 12 rounds |
| 7 | Recliner rider DNF with no crashes | Too slow | More push, less rolling drag; wider obstacle berth | Recliner riders now finish and can win (1:58 win at bot skill 0.9) |
| 8 | No physical chaos in Hot Seat bumps | Impact threshold unreachable chair-to-chair | Ram rule: a hard hit from a much faster chair throws the slower rider (bracing helps) | Rams now happen 2-3× per suite |
| 9 | HUD text wrapped / overlapped | Long names and messages | Best-fit labels, standings panel | Checked by screenshot |

Every elimination in Hot Seat landed exactly on the 25 s marks, and every match produced exactly one result.

## Performance (editor, PC quality level, 2560×1440 game view, race with 4 chairs)

| | Before | After |
|---|---|---|
| Triangles rendered (incl. shadows) | 428k | 245k |
| Draw calls | 261 | 139 |
| Editor FPS | ~55 | ~56 (editor-bound) |

Changes: interior cubicle desks swapped for simple boxes, and every map static-batched after it's built. All Tripo models are 3-14k triangles with 512-1024 px textures. Not yet measured on a phone; Android/iOS quality levels use the template's Mobile renderer, which is lighter still.

## Builds (final, Nov 4, 8:50-8:54 AM)

- **WebGL (browser / phone browser):** `Builds/WebGL`, 58 MB, 0 errors. Smoke test in Edge on the real GPU covered:
  - the menu showroom;
  - the first-time Training prompt;
  - the loadout and the race intro card;
  - a live race with the gate arrow, HUD and nameplates.
- **Windows (desktop test):** `Builds/Windows/OfficeChairChaos.exe`, 118 MB, 0 errors. The menu renders (screenshot checked) and the player log has no exceptions.
- **Build rule (important):** URP's shader-variant stripping follows the editor's current quality level. Every build made while the editor was on "Mobile" rendered on both targets. Builds made on "PC" lost their 3D: WebGL drew only the UI and sky, and Windows went black. `BuildTools` now switches the editor to Mobile for the build and then restores it. Don't "fix" this by turning variant stripping off: every Lit variant then compiles for over an hour and the editor looks hung.

Build-only bugs found and fixed (none of these show up in the editor):

- **No 3D at all in release builds (both platforms).** URP's shader stripping removed resources that release players need. On Windows, the SSAO renderer feature threw every frame; on WebGL, only UI and the sky color drew. A development build rendered fine, which narrowed it down. Fix: removed the SSAO feature (too heavy for mobile anyway) and turned off "strip unused post-processing variants/resources", "strip runtime debug shaders" and "strip debug variants" in the URP global settings. The earlier 5 AM builds were affected; anything built before this fix should be thrown away.
- **Mobile quality level:** render scale 0.8 with FSR upscaling, but the upscaler shader isn't in WebGL builds. It now renders at native scale with linear upscaling, and HDR is off (cheaper on phones).
- **Black 3D view on WebGL:** URP post-processing shaders are missing there, so post-processing is turned off at runtime on WebGL.
- **Blank arrows and stars:** the built-in font has no symbol glyphs, so all UI text is plain ASCII.

## Morning pass (Nov 4, after 7 AM)

A design-doc gap review and a code bug review ran in parallel, and the fixes were split across files.

**Bugs fixed**
- RESET tapped while down was remembered and re-ejected you right after recovery, costing another +2 s, in a loop. Presses while down, during the countdown or while paused are now dropped.
- Virtual stick: a second finger used to re-centre or release it. It now follows only the finger that grabbed it. Hold buttons count fingers.
- Race penalty is now one rule: every wipeout costs +2 s exactly once, and RESET no longer adds a second penalty. The finish flash shows the real place.
- Hot Seat: a pass is re-checked when it's applied, so the seat can't go to a rider who was just knocked off.
- Training: an early crash no longer skips the "wipe out" step. The brake step no longer mentions a red line that doesn't exist.
- Teardown leaked an empty GameObject per match, and old bots could throw in the frame you hit Rematch. Slow-mo could not actually restart.
- Auto-pause now also covers the countdown and browser tab switches.

**Added (design doc gaps)**
- Haptics through one `Haptics.Pulse`: on phones natively, and in Android browsers through a WebGL plugin. They fire on GO, wipeouts, lance hits, and wobble entering the red.
- Rolling sound that follows speed, a creak plus buzz in the wobble danger zone, a wider camera FOV at speed, and a short slow-mo on big crashes in every mode.
- Race: a floating arrow points at the next gate, with a soft chime at each checkpoint.
- Hot Seat: "CAN'T PASS BACK TO X 1.2s", plus SAFE and countdown tags on nameplates.
- Jousting: a cooldown sweep on the BRACE button.
- "BACK IN 2..1" while you wait to be re-seated.
- Onboarding: a "First time? Try Training" prompt and a one-time 3-bullet intro card per mode.
- Wheel purchases now ask for confirmation. Results show progress toward the next wheel unlock.

**Physics:** foot pushes are now applied at the chair's centre-of-mass height. They used to be applied lower, which pitched tall chairs backward on every kick, and the bar stool kept tipping off its standing starts in Jousting. Stool backward tips dropped from 19 to 11 over 6 jousts, and its worst match went from 12 wipeouts to 6.

**Regression after all of this (bots, 4× speed):**
- Race (6): every race finished in 1:41-2:12, with penalties showing as +2 s per wipeout. The stool won one.
- Hot Seat (4): eliminations land exactly at 0:25 / 0:52 / 1:20, with 13 passes.
- Joust (6): matches ran 26-109 s.
- 0 console errors across all suites.

## Afternoon: multi-agent team pass (Nov 4)

A director (senior game developer), a manager, and chair, character, map and gameplay engineers worked in parallel, each on its own files. The director reviewed every area and the manager audited the integration. The lead then compiled (0 errors on the first try), merged an independent 41-agent code review, and ran the bot regressions.

- **Chairs:** cushions and backrests are smoothed at runtime, while bases and legs stay crisp. The seat swivels and rocks on its gas lift. Wheels sit under the arm ends with a small stem, roll at a rate that matches their radius, and no longer strobe at speed.
- **Characters:** leg bones with foot kicks timed to each push; the knight's helmet leans about 22° in hard turns; the ragdoll cartwheels on wipeouts; per-character seat heights.
- **Maps:** ceilings, generated floor, wall and ceiling textures, zone floors on the race track, clocks, banners, wall art, knockable clutter, a furnished menu showroom, and 9 more CC0 models (22 total).
- **Gameplay:** joust shoves are mass-normalised and hit near the centre of mass, so no more backward flips; a camera that shows the road; push punch (camera lurch, haptics, speed streaks); a winner orbit with confetti; nameplate stacking; bot personalities.
- **Found by testing and fixed by the lead:**
  - The rounded chair colliders made the bar stool tip forward (25 tips per 4 races, 0 with boxes in an A/B run), so the box colliders are back.
  - A joust stall: two heavy chairs jammed lance-to-lance for up to 226 s. A referee now sends them back to their lines after 4 s.
  - Keeping fog in builds stripped every lit shader variant, leaving WebGL without 3D, so fog stripping is back to Automatic.
  - Decor "papers" were scaled to about 17 m, so the decor footprint is now capped. Kenney screens and laptops faced backwards. Seat caches went stale between play sessions.
- **Final regression (bots, 4×, 0 errors):**
  - Race 4/4 finished 1:38-2:16 with 2 tips.
  - Hot Seat eliminations at 0:25, 0:52 and 1:20, with 18 passes.
  - Joust 28-99 s with 0 backward tips.
- **Builds:**
  - WebGL 65 MB, verified rendering in headless Edge on the real GPU (menu showroom).
  - Windows 131 MB, player log has no exceptions; the screenshot capture was occluded, so its rendering was not visually checked.

## Midday pass (Nov 4): wheels, seating, motion, decor

- **Wheel models:** 6 new Tripo models (Neon, Pirate Ship, Hoverboard, Spin Critter, Snail, Gravity orb), each ~3-4k triangles. Classic Plastic still uses each chair's own casters.
- **Wheels now replace the casters instead of sitting beside them:** each chair mesh is scanned once. Everything below the caster line is cut away when other wheels are equipped, and the new wheels go exactly where the moulded casters were.
  - Caster counts found: mesh chair 4 (the Tripo model only has 4), gaming chair 5, recliner 4 (corner casters under the platform), stool 4.
- **Seating:** characters used to be placed at a fixed height, so they sank through the seat. The game now measures each chair's cushion top and backrest, and each character's bottom and back. The bottom rests on the cushion and the back touches the backrest. All 28 character/chair combinations were checked by render.
- **Smoother chairs:** the chair triangle budget went from 10k to 30k and the textures from 1024 to 2048. Gaming chair, recliner and stool are now about 19-21k triangles. The mesh chair's Tripo source only has 10k.
- **Character motion:** each character is auto-skinned at spawn to pelvis, spine, head and belly bones, which springs then drive:
  - the torso leans into turns, rocks back when accelerating and pitches forward when braking;
  - the head lags and overshoots; the knight's helmet sways the most and settles slowest;
  - the bellies of Big Dave and the knight jiggle on every push;
  - riders breathe and glance around when idle.
  - Skinning checked by render in a live race: no tears.
- **Decor:** 13 CC0 community models (Kenney, Quaternius, CreativeTrio via Poly Pizza) are on all four maps, with no Tripo credits spent. They include desk monitors and laptops, bookcases, bins, box stacks and scattered papers. Small items have no collider. See `ASSET_CREDITS.md`.

## Late polish (after the 4 AM regression)

- Impacts: walls and props now eject on a hard hit (calibrated: a full-speed wall slam measured 2.8-6.0 m/s of velocity change). Chair-vs-chair hits use only the ram rule, so bumping in Hot Seat stays playable. Verified: holding PUSH into a wall ejected the rider with reason "impact".
- Mode tips at the countdown, stat pips in the loadout (push, turn, stability, mass), floating name tags (the Hot Seat holder's tag is red and stays on screen), and a "NEW? START HERE" badge on Training.
- Training's wipeout step can now be finished with RESET and auto-advances after 25 s.
- Pause can no longer be opened on the results screen.
- Regression after the impact change: Race OK (1 impact ejection in 4 races), Hot Seat OK (19 transfers), Joust OK (matches 36-172 s; the long one was decided on points).

## Final regression (4:17-4:19 AM, 4 matches per mode, every chair)

- **Race:** all 4 matches finished (1:42-2:12); 7 tips, all on the bar stool; 0 recoveries.
- **Hot Seat:** 25 transfers in 12 elimination rounds; 3 stuck resets; eliminations exactly on the 25 s marks.
- **Joust:** matches 26-51 s, 6 lance knockouts and 6 tips, 0 stuck spots.

## Party Update (Nov 5)

**Status: waiting for the lead's test run.** Every `TBD` below is a placeholder; replace it with the measured result (or "not run"). Same bot harness and 4× speed as above unless a row says otherwise.

**What changed:** the full-window web page (no more fixed 960x600 canvas), Party Mode (one screen, up to 4 phones as controllers through a room code and QR), split-screen and arena cameras, push sticks, Race power-ups (paper stack, pen, protein bar), and the put-off fixes (bar stool stability, desk-stuck bots, a camera that could sit inside another rider's head, the black Windows build, droopy seated poses).

### Compile and errors
| Check | Result |
|---|---|
| Compile (`Tools/compile_check.sh` and the editor) | TBD |
| Console errors across all suites | TBD |

### Bot regression (4×, every chair)
| Suite | Before (Nov 4) | After | Notes |
|---|---|---|---|
| Race (4+ matches), finish times | 1:38-2:16 | TBD | Power-ups on. Note how often bots use items. |
| Race, stuck events on desks | 0-3 per 4 races | TBD | Stuck detection + reverse and waypoint skip. |
| Race, tips on the bar stool | 7 of 7 tips (final regression) | TBD | Stool stability change. Write the A/B numbers here. |
| Race, power-up knockouts (paper slips, pen hits) | n/a | TBD | |
| Hot Seat (4), elimination times and passes | 0:25 / 0:52 / 1:20, 18-25 passes | TBD | |
| Joust (4-6), match length and backward tips | 26-99 s, 0 backward tips | TBD | Knight's push lance hidden while jousting? TBD |

### Checked by hand
| Check | Result |
|---|---|
| Solo play unchanged (menus, controls, bot counts) with no party running | TBD |
| Main menu and lobby fit at 16:9, 16:10, 4:3 and 21:9 (bottom row no longer off-screen) | TBD |
| HUD at 1280x720 and smaller, ITEM button shows and hides correctly | TBD |
| Push sticks: `StickLineup.Show()`, the tip touches the floor on each stroke, rests across the lap when idle | TBD |
| Seated poses no longer droopy (lineup of all 7 characters) | TBD |
| Solo camera never inside another rider's head (Hot Seat bumps) | TBD |
| QR Self Test menu item passes | TBD |
| Party flow in the editor with ADD TEST PHONE (lobby, START, Race / Hot Seat / Joust, back to lobby, win counted) | TBD |
| Split screen with 2, 3 and 4 humans; Joust and Hot Seat arena camera keeps everyone in frame | TBD |
| Split-screen views keep their aspect at 16:9 and 16:10 (no stretched views; the empty 4th cell shows the leaderboard or overview) | TBD |

### Builds and link
| Check | Result |
|---|---|
| WebGL build (size, 0 errors, Mobile quality pin logged) | TBD |
| Windows build (PC quality pin logged, renders 3D, not black) | TBD |
| Web page fills the window at several sizes; fullscreen button; rotate-your-phone overlay | TBD |
| New Unity Play link (`Logs/play_url.txt`) | TBD |
| TV browser as host (not supported yet; the documented path is a laptop over HDMI or casting) | TBD |

### Real phones (not run yet unless filled in)
| Check | Result |
|---|---|
| Phone scans the QR and lands on the controller (no game download) | TBD |
| 4 phones in one party; inputs feel responsive | TBD |
| A phone drops and reconnects with the same name | TBD |
| Buzz and red flash on wipeout | TBD |
| Host tab in the background keeps running | TBD |
| School or venue Wi-Fi vs a phone hotspot | TBD |
| QR from a LAN-served host (PC IP, not localhost) opens the controller | TBD |
| Controller fits a small phone (about 360x640) in portrait and landscape: all buttons visible, none overlapping, no zoom or scroll | TBD |
| Phone opening the play link without `#join` shows the JOIN A PARTY / PLAY ON THIS DEVICE card; PLAY ON THIS DEVICE in landscape is not squashed; portrait shows the rotate overlay | TBD |
| Lobby code and QR readable and scannable from about 3 m on the host screen | TBD |
| Unity Play: the QR (the inner build URL, not play.unity.com) opens the controller on a phone on mobile data, and PeerJS loads from unpkg there | TBD |
| A phone named with angle brackets (for example `<size=300>Al`) shows as plain text in the lobby, name tags and results (no giant or coloured text) | TBD |
| Host page opened on `localhost`: the lobby warns that phones cannot reach it | TBD |
| Before judging the new link: hard reload or a private window (data caching keeps the old build in IndexedDB) | TBD |
