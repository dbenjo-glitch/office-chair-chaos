# Playtest results

All results come from bot races and scripted runs in the Unity editor, plus one local WebGL build. **No human has driven these maps.** Every number links to a file in `evidence/`.

Bots are not players. They read the flame clocks with deliberate errors and they aim along a centreline, so bot wipeout counts are a warning sign, not a measure of how fair a map feels.

"DNF" in these tables almost always means the race ended 30 s after the first bot finished, while that rider was still on course.

## Final numbers

| Map | Runs | Riders | Finished | Best | Median | Slowest | Target (design) | Wipeouts per rider |
|---|---|---|---|---|---|---|---|---|
| Hot Desking | `track_hd_final5` | 24 | 18 | 80.0 s | 91.0 s | 112.4 s | clean 68.9, casual 82.3, slowest 88.0, cap 100 | 1.29 |
| Last Slice | `track_ls_grey4` | 24 | 18 | 55.2 s | 68.5 s | 92.9 s | clean 49.8, casual 57.8, slowest 61.2, cap 65 | 0.08 |
| Afterparty in Orbit | `track_ap_grey1` | 16 | 10 | 89.7 s | 98.0 s | 110.9 s | clean 97.0, casual 114.3, slowest 121.7, cap 140 | 0.44 |

Hot Desking riders who finished with no wipeouts took 80.0 to 89.8 s (9 riders). That matches the casual target and is about 11 s slower than the clean target. The bots slow more than a good player needs to at the two tight corners.

Last Slice is over target by about 10 s at the median. The lift wait is the cause (see below).

## Results by chair

| Chair | Hot Desking: finished, best, wipeouts per rider | Last Slice: finished, best, wipeouts per rider |
|---|---|---|
| H01 | 3 of 6, 82.4 s, 1.3 | 6 of 6, 55.8 s, 0.2 |
| H02 | 3 of 5, 96.4 s, 2.4 | 3 of 5, 56.1 s, 0.2 |
| H03 | 3 of 4, 98.5 s, 2.3 | 2 of 6, 63.1 s, 0.0 |
| H04 | 9 of 9, 80.0 s, 0.2 | 7 of 7, 55.2 s, 0.0 |

H03 did worst and H04 best on Hot Desking. I did not establish why. The sample per chair is small, and chairs were assigned by the test harness without controlling for the bot's skill.

## PASSED

| Test | Evidence | Result |
|---|---|---|
| Normal race completes | `track_hd_final5`, `track_ls_grey4`, `track_ap_grey1` | All three maps complete from start to finish with 4 racers and laps counted correctly |
| Every shortcut | `track_hd_shortcuts2`, `hd_shortcut_counts.txt` | Supply Closet used 31 times, Darren's Door 30 times, with flames off and lanes forced. After this run the Door's bot speed and Cold Desks aim changed slightly; the last normal run had no wall wipeouts |
| Sharp turns | `track_hd_final5` | No tilts in 6 races after the fixes, and one impact (one tilt in the earlier `hd_final3`) |
| Wall collisions | `track_hd_final5`, `track_ls_grey4` | Largest impact 3.1 and 3.2 m/s (from 91 m/s for the doors before the fix). Glancing touches do not throw riders |
| Recovery and respawn | all runs | Riders return at the last gate and continue. 30 flame recoveries in `hd_final5` |
| Stuck detection | `track_hd_final5`, `track_ls_grey4` | No resets in those runs. Earlier runs found real ones at the closet and lift lobby, both fixed |
| Repeat runs | 28 races at the end of the session (6 Hot Desking, 6 Last Slice, 12 regression, 4 party). The regression and party races ran just before the last bot-pace change, which only affects bots on Hot Desking | No console errors at the end of the session |
| Different chairs | table above | All four chairs complete both maps |
| Simulated party race (2 phones plus bots) | `playtest_report_regression.txt` | Hot Desking and Last Slice complete through the party path. Afterparty was added after this run and was not party-tested |
| Hazards work | `track_hd_final5` | Flames follow a fixed timetable, throw riders, recovery works |
| Moving platform works | `track_ls_grey4`, `ls_lift_trace2.txt` | 23 of 24 riders crossed by lift; the other was still waiting when the race ended. No throws caused by the deck |
| Overtime Circuit unaffected | `playtest_report_regression.txt` | Winners 1:43 to 1:47, in line with the earlier baseline (1:43 to 1:55). HotSeat and Joust ran normally |
| Validation suite | `validation_final.md` | PASS 554, FAIL 0, WARN 9 |
| Track selector | `hd_selector.png`, WebGL run | Shows and switches, in the editor and in the WebGL build |
| WebGL build | `webgl_check.txt` | Local build succeeded with 0 errors. Board, banner, signs and room render correctly in a browser. Afterparty and the last Hot Desking bot-pace change came after this build |

## FAILED (works, but misses a target)

| Test | Evidence | Result | Next step |
|---|---|---|---|
| Hot Desking bot wipeouts | `track_hd_final5`, `track_hd_final4` | 1.3 per rider, nearly all flames, down from 3.1 once the bots used a realistic lane pace. Row B accounts for most, and riders are nearly always caught mid-lane as it lights | Human test first. If people also burn often, widen the warn time or shorten burns |
| Lift wait, Last Slice | `track_ls_grey4` | Median split across the lift 20.3 s, best 8 s, worst 51.7 s. Design expected about 11 s. Waiting bots still lose time at the doors | Add a third boarding cue, or let bots queue per door |
| Last Slice duration | `track_ls_grey4` | Median 68.5 s, over the 65 s sprint cap | Fix the lift first; the rest of the lap is on pace |
| Hot Desking clean time | `track_hd_final5` | Best 80.0 s against a 68.9 s target | Check with a human lap. Bots brake early at the two tight corners on purpose |

## BLOCKED

| Test | Why |
|---|---|
| Real party mode with phones | `PartyBridge.Supported` is false on Unity Play, so only the simulated phone path could run |
| Real phone performance | No phone was connected in this session |

## NOT TESTED

| Test | Note |
|---|---|
| A human driving either map | Needed most. Timing, readability and difficulty are all judged by bots here |
| Dedicated maximum-speed run | Chair top speeds were measured in the chair lab, not on these tracks |
| Longest possible route | Not scripted |
| Flame particles in WebGL | The build ran but the test rider never reached a burning row. They use the same material as effects already in the published build |
| Frame rate in WebGL | Measured, but the browser pane was throttled, so the numbers (median 30 ms frame, spikes to 1.2 s) are not usable |
| Last Slice and Afterparty decoration | Both are blockouts by design. Afterparty's sky is a blue placeholder, not space |

## After the visual pass

Four bot races per map on the dressed versions. Smaller samples than the runs above, so differences of a few seconds are noise.

| Map | Run | Finished | Best | Median | Wipeouts |
|---|---|---|---|---|---|
| Hot Desking | `track_hd_dressed` | 9 of 16 | 81.8 s | 97.0 s | fire 34, impact 1, rammed 1 |
| Last Slice | `track_ls_dressed` | 11 of 16 | 55.5 s | 65.0 s | tilt 1, reset 1 |
| Afterparty in Orbit | `track_ap_dressed` | 12 of 16 | 90.9 s | 108.0 s | fire 4, reset 1 |

Largest impacts 3.4, 3.0 and 2.6 m/s. No console errors. A release WebGL build (`webgl_dressed.txt`: succeeded, 0 errors, 83 MB) ran Hot Desking and Afterparty on the real GPU in headless Edge and rendered the rooms, signs and disco correctly. Not checked in that build: the orbit section, Last Slice, and burning flames, because the test rider stayed at the start line. Still not tested by a human or on a phone.

## After adding the Tripo models

Validation: PASS 602, FAIL 0, WARN 9 (`validation_heroes.md`). Two bot races on Afterparty (`track_ap_heroes`): 6 of 8 finished, best 94.8 s, 2 flame wipeouts, largest impact 2.5 m/s. Hot Desking and Last Slice were not re-raced, because the only additions there are models without colliders. Release WebGL build succeeded (`webgl_heroes.txt`, 0 errors, 87 MB) and rendered Hot Desking and Afterparty's start areas on the real GPU, including the DJ booth. Gary, the pizza slice and the satellite were checked in the editor only; the release test rider stays at the start line.

## After the classmate email changes (2026-11-10)

| Test | Evidence | Result |
|---|---|---|
| Sounds fire in a race | `email_soundtap.txt` (2 Hot Desking races, items on, 193 s) | screech 47, wallhit 17, giggle 14, roll loop running on every chair. No console errors |
| Music speeds up on a protein bar | `email_musictap.txt` | pitch 1.12 (final lap) to 1.288 during the boost, back to 1.12 when it ended, 1.0 at the next countdown |
| Pusher selector and models | `shots/email_loadout_*.png`, `email_race_blower_*.png`, `email_sticks_*.png` | Row shows and saves; paddle, noodle and blower held in the menu and in a race |
| Prop and chair look | `shots/email_before_props.png`, `email_after_props.png`, `email_after_h01.png` | Clean whiteboard and desk; no see-through holes left in the H01 backrest |
| Validation (Play mode, full runtime suite) | `Logs/inspection/validation.md` | PASS 1517, FAIL 268, WARN 77, the same failure set as the Nov 8 runtime runs (272 to 300 FAIL). New: H01 sticks graze the filled backrest by 2 to 7 mm at rest (C03, C04); one C06 + H02 hover check (that chair was not changed) |
| WebGL build | local headless Edge, `shots/release/email_build*.png` | Succeeded, 0 errors, 86 MB; race runs; 14 rolling loops and 7 one-shot clips started in the browser's audio engine |
| Live page | Unity Play frame | Now serves build cfd0c926. Not played on the live page: it asks for a consent click |

Not tested: a human listening to the mix, phones.

## Luc feedback pass (2026-11-12)

See [LUC_FEEDBACK_REPORT.md](LUC_FEEDBACK_REPORT.md). Audio self-test 51/51 PASS. 8 bot races (2 per map, items on) complete with sounds, music rate and pushers logged (`luc_soundtap.txt`). Pusher clearance 0 FAIL over 256 rig samples (`luc_skin_rest_samples_c.txt`). Validation PASS 1510 FAIL 265 (baseline 272). WebGL: built (86.3 MB, 0 errors), races render, sounds start, pitch writes reach the browser.

## Organic track pass (2026-11-18)

Bot races at time scale 2, 4 riders. Evidence in `evidence/track_<tag>.md`; tilt and wall-breach trails in `evidence/spy5.txt`, `spy6.txt`, `spy8.txt`.

| Map | Run (final code) | Result |
|---|---|---|
| Mail Room, items off | `mr8` (3 races) | 9/12 finished, median 105.2 s. Wipeouts: 1 blowback, 1 belt reset |
| Mail Room, shortcuts forced | `mr8_cuts` (2 races) | 6/8 finished, median 101.9 s. 1 tilt on the belt, 1 rammed. No blowback burns |
| Mail Room, items on | `mr6_items`, `mr7_items` (2 + 2 races, before the last two fixes) | No hairpin tilts, no burn loops. Slips and pen hits from items; belt resets (since reduced); one chair behind the west hairpin wall (since filled; 0 of 3,416 lane samples touch the fill) |
| Warehouse, items off | `wh6` (3 races) | 9/12 finished, median 85.9 s, 0 wipeouts (before the fix: 1-2 tilts per run at the slope foot and hump) |
| Warehouse, items on | `wh6_items` (1 race) | 2/4 finished; slips and pen hits from items, 1 chair-chair impact at the slope foot |
| Overtime (regression) | `reg_overtime`, `reg_ot6` | 0 wipeouts, median 102.1 / 103.2 s (baseline 95-116 s) |
| Hot Desking (regression) | `reg_hot`, `reg_hot6` | Fire alarm wipeouts only (13 and 7; baseline 21), median 103.3 / 105.6 s |

How the Mail Room got there: `mr_fix1` to `mr_fix4` show the hairpin tilts moving with the platform drop each time it moved (1, 6, 7, 5 tilts); the logger traced them to the twisted floor quads, then to T-junctions; moving the drop to the Express straight (`mr6`) removed them.

WebGL: built 15:51 (87 MB). Headless Edge (D3D11): menu renders, a Mail Room race starts and runs (clock, standings, HUD), no console errors. Live frame serves build cf249380.

Not tested: a human playing the new maps, phones, the Unity Play page itself (it asks for a consent click).

## Forgotten Leftovers, Tripo props, UX pass (2026-11-22)

Editor, Play mode. Details: [UX_PASS_REPORT.md](UX_PASS_REPORT.md), [FORGOTTEN_LEFTOVERS.md](FORGOTTEN_LEFTOVERS.md).

- `OCCUxTest`: 24/24 PASS, 0 console errors. Covers simulated multitouch on the real HUD widgets, all presets, left-handed layout, hold-to-reset, the 7 Training steps including the protein bar and a wipeout retry, and the Training reward.
- `OCCLeftoversTest`: 20/20 PASS before the UX merge and after it (rerun after the gas taper change: see below).
- UI screenshot sweep at 5 screen sizes: no overlaps on phone sizes. Fixed: empty info and timer panels during the Training countdown, and the WOBBLE caption touching its bar.
- Bot races, items on, all 6 maps (`track_uxreg_*`): every race completed. New tilts on Mail Room and Hot Desking were traced to speed items (`tilttrail.txt`, `fix2_log.txt`). After the fixes (bot no-boost zones and speed caps on the Mail Room belt and ramp; gas drive off by 15 deg of lean), Mail Room had 0 tilts in 4 races (was 7 in 5) and Hot Desking 3 in 8 (was 8 in 8; the rest are a cornering tip at one corner, also seen with items off).

- Code review (6 reviewers, 2 skeptics per finding): 3 confirmed bugs fixed (Enter stacking modals, a tip staying up after the finish, protein-bar bots ignoring the Mail Room caps). Afterwards: UX 24/24, Leftovers 20/20, 12 bot races on 4 maps with 0 tilts. Last Slice A/B of the new bot braking rule (4 races each): 5 and 6 of 16 did not finish, no difference (`track_ab_*_last_slice.md`).

Not tested: real phones (multitouch, notch, haptics, performance), a human player.

WebGL: built 19:10 (92.5 MB, 0 errors). Headless Edge (D3D11): menu, race setup, intro card and an Overtime race all run, no console errors. Published as live build e892cc0d; the public page shows the new main menu.
