# Race map session: final report

**Time.** Started 01:10, ended about 05:50 local, so about 4 hours 40 minutes, not the full six. I stopped because the planned work was done, and the remaining items need a person or a phone.

**Published or pushed:** nothing. The live build is still 486c0d23. The project is not a git repository; the backup of the project before this work is `_baseline/pre_maps_2026-11-09_0112.tgz`.

## The short version

- Three new races now run start to finish in Unity, chosen from a new selector on the Race screen. Overtime Circuit is unchanged and still the default.
- **Hot Desking** is the dressed map. **Last Slice** and **Afterparty in Orbit** are plain playable blockouts.
- **No human has driven any of them.** Times, difficulty and readability below are all from bots.
- Biggest open problems: the lift wait on Last Slice, and how often bots burn on Hot Desking.

## 1. Research summary

20 games and 60 courses, written up with sources and confidence labels. See [RESEARCH_INDEX.md](RESEARCH_INDEX.md), [TOP_20_RACING_GAMES.md](TOP_20_RACING_GAMES.md), [TOP_60_TRACKS.md](TOP_60_TRACKS.md) and 30 design rules in [research/DESIGN_PRINCIPLES.md](research/DESIGN_PRINCIPLES.md).

Limits: this was written research only. No video was watched and no game was played. The web search budget ran out partway. The audit found about 88 claims tagged as verified that actually rest on search excerpts or low confidence; they are disclosed in [research/AUDIT.md](research/AUDIT.md).

## 2. GTA Online research

Twelve course records covering street, stunt and community-made races, in [GTA_RACING_RESEARCH.md](GTA_RACING_RESEARCH.md). The main findings: marked secondary routes are the most useful idea for chairs, spectacle fails in specific nameable ways (falling with no way back, speed systems that break jumps, contact from other players), and a pointed location plus a joke gives a race its identity cheaply. The file states what is and is not known about course times.

## 3. Race duration

Chair races should run about a third to a half of comparison races. Used for every design: sprint 40 to 60 s (cap 65), standard 60 to 90 s (cap 100), spectacle 90 to 130 s (cap 140). See [RACE_DURATION_ANALYSIS.md](RACE_DURATION_ANALYSIS.md).

## 4. Map portfolio

Fourteen original workplace maps, each with a top-down and height drawing: [MAP_IDEA_PORTFOLIO.md](MAP_IDEA_PORTFOLIO.md).

## 5. Rankings

Three judges, seven weighted criteria: [MAP_RANKINGS.md](MAP_RANKINGS.md). Hot Desking 7.55 first, Last Slice 7.03 second. Afterparty in Orbit scored last at 5.70, mainly on difficulty, and was kept as the third pick because you named that personality.

## 6. Unity prototype

| Map | State | Length | Bot result (best / median of finishers) | Design target |
|---|---|---|---|---|
| Hot Desking | Dressed, playable | 2 laps, 149 m each | 80.0 / 91.0 s | clean 68.9, casual 82.3, cap 100 |
| Last Slice | Blockout | Sprint with lift | 55.2 / 68.5 s | clean 49.8, casual 57.8, cap 65 |
| Afterparty in Orbit | Blockout, blue sky placeholder | Spectacle sprint with lift, low gravity, dragon | 89.7 / 98.0 s | clean 97.0, casual 114.3, cap 140 |

The two lift maps' bots were watched closely because you called out the elevator timing. Three separate causes were found and fixed: bots shuttling between doors, riders not getting off at the top in time and riding back down, and bots aiming at a door they could not reach. Details are in [UNITY_IMPLEMENTATION_LOG.md](UNITY_IMPLEMENTATION_LOG.md). The lift is much better but not solved: on Last Slice the median crossing is 20 s against about 11 s expected.

## 7. Playtest and physics

Full list, separated into passed, failed, blocked and not tested: [PLAYTEST_RESULTS.md](PLAYTEST_RESULTS.md). Physics limits measured for the real chairs: [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md).

Key results: the validation suite passed (554 pass, 0 fail, 9 warnings). Regression on Overtime, Hot Seat and Joust passed. Simulated party races completed on Hot Desking and Last Slice. A local WebGL build of the first two maps succeeded and rendered correctly; Afterparty and the last Hot Desking bot change came after that build.

Not tested: a human player, a real phone, real party mode (blocked on Unity Play), usable frame rates.

## 8. Future map editor

Feasibility study and a small working schema only, as briefed: [FUTURE_MAP_EDITOR.md](FUTURE_MAP_EDITOR.md) and `map_schema_example/`. Maps are declarative data made of approved objects, with no user scripts or asset bundles. Its checker passes 59 of 59 cases. Nothing was built into the game.

## 9. Exact file changes

Everything is under `Assets/OfficeChairChaos/` unless noted.

| Change | Files |
|---|---|
| New runtime | `Scripts/Maps/Tracks/`: `TrackKit.cs`, `TrackModules.cs`, `MovingSurface.cs`, `TrackHazards.cs`, `TrackCatalog.cs`, `HotDeskingTrack.cs`, `LastSliceTrack.cs`, `AfterpartyTrack.cs` |
| Changed runtime | `Scripts/Maps/MapBuilder.cs`, `Scripts/Modes/RaceMatch.cs`, `Scripts/Core/GameRoot.cs`, `Scripts/Physics/ChairMotor.cs` |
| New editor tools | `Editor/OCCChairLab.cs`, `Editor/OCCTrackProving.cs`, `Editor/OCCTrackTest.cs` |
| Outside Assets | `RaceMapDevelopment/` (all documents and evidence), `Builds/RaceMapCheck/` (local check build, safe to delete) |

Earlier tonight's menu work (`CharacterRig.cs`, `SeatFit.cs`, `PushStick.cs`, `W04.asset`) was already published in 486c0d23 and is not part of this session.

## 10. Five highest-impact next actions

1. **Drive all three maps yourself, ideally on a phone.** Everything about difficulty and readability is a bot's opinion until then.
2. **Decide whether to publish.** If so, re-run the WebGL build, since Afterparty and the last bot change are not in the check build, and watch a burning row in the browser.
3. **Fix the Last Slice lift wait.** A proper queue per door should bring it down from 20 s toward 11 s and pull the race under its 65 s cap.
4. **Give Hot Desking its finish.** The Booking Board flipping to RESERVED with the winner's name, confetti, and the facilities worker are designed but not built.
5. **Give Afterparty its look.** Space backdrop, Earth, the disco and Gary dressed, then the phone test its production plan requires.

Parked from before this session: separating the fused palms from the thighs on the stick grip, and Party Mode on Unity Play, which needs another host such as itch.io or a clear message to players.
