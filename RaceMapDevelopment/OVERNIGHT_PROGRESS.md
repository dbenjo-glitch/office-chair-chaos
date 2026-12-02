# Overnight progress (six-hour race map session)

Session start: 2026-11-09 01:10 local (clock read from `date` at the first project inspection).
Target end of budget: about 07:10 local.

## Baseline
- The project is NOT a git repository (`git status` fails). No git history to protect, and none was created.
- Recoverable baseline: `RaceMapDevelopment/_baseline/pre_maps_2026-11-09_0112.tgz`
  (Scripts, Editor, Data, Scenes, WebGLTemplates, Plugins, ProjectSettings, docs).
- Publishing is off for this session (brief, Part 21). The live build stays 486c0d23.

## Parked work
Stick-hand separation (cutting fused palms from thighs) and the Party Mode fix on Unity Play were next before this
brief arrived. They need the same single Unity editor, so they wait until after the map session.

## Milestones
- 01:12 Earlier verification list closed: bot suite passed (all races finished, no new tipping, no console errors), 20 s idle on
  published code: 0 stick-in-body on 28/28, 3/28 stick-chair touches under 2 cm; WebGL switch pause median 33 ms, worst 143 ms.
- 01:15 Research workflow started in the background.
- 02:10 Research complete (20 games, GTA, Mario Kart, Forza, durations, UGC). Chair lab done. Track kit, moving ground, sprint rules built.
- 02:10 Owner noticed bots mistime the elevator. Trace found: decks were accidentally in lockstep (fixed), solid door bars snapping on threw riders (replaced by soft push zones), bots overshot their waiting spot and pinned themselves on the shaft wall (fixed, being re-tested).
- 02:36 Elevator bots verified on the test track: 6 races, all riders boarded, best elevator split about 12 s, typical 18 s, no door crashes (largest impact 3.6 m/s, was 91). Evidence: evidence/track_proving_elev6.md. Fixes: stagger the decks, soft doors, commit-and-stick boarding, waiting line, measure to threshold, frictionless shaft walls.
- 03:04 Design workflow finished: rankings and detailed designs for Hot Desking (primary), Last Slice (secondary), Afterparty in Orbit (plan only).
- 03:05-04:10 Hot Desking built greybox first, then dressed. Found and fixed: closed paths drew a zero-length floor (mesh bug), a winding bug that left the two tightest corners with no floor, ball-ended posts tipping chairs, bots cutting through inner walls and misreading flame timing.
- 04:10 Hot Desking bots finish; times and wipeouts in evidence/track_hd_final1.md.
- 04:14 Last Slice first test: bots finish (evidence/track_ls_grey1.md).
- 05:06 Validation suite: PASS 554, FAIL 0, WARN 9 (evidence/validation_final.md).
- 05:12 Regression on published modes passed: Race on Overtime, HotSeat, Joust (evidence/playtest_report_regression.txt). Overtime winners 1:43-1:47.
- 05:14 Track selector confirmed on the Race screen (evidence/hd_selector.png).
- 05:19 Final Hot Desking run (evidence/track_hd_final4.md): every wipeout was fire, none from walls or corners.
- 05:27 Local WebGL check build succeeded (evidence/webgl_check.txt). Not published.
- 05:31 Simulated party races completed on Hot Desking and Last Slice.
- 05:41 Final Hot Desking run: 18 of 24 finished, 30 flame wipeouts, down from 74 (evidence/track_hd_final5.md).
- 05:48 Afterparty in Orbit blockout completed by bots, 89.7 to 110.9 s (evidence/track_ap_grey1.md).
- 05:50 Session ended. Actual time about 4 h 40 min. See FINAL_REPORT.md.
