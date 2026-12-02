# Research Index: Racing Track Study for Office Chair Chaos

Everything the track study produced, where it lives, what can and cannot be trusted, and what the audit found. Last assembled 2026-11-09.

**Status.** The study is complete as a written survey of 20 games and 60 courses or course-like items. It is a study set, not a verified ranking. No Unity project file was touched by this research.

## Start here

| If you want | Read |
|---|---|
| Rules for designing a map | [research/DESIGN_PRINCIPLES.md](research/DESIGN_PRINCIPLES.md) |
| The most relevant courses | [TOP_60_TRACKS.md, final section](TOP_60_TRACKS.md#the-17-courses-most-relevant-to-office-chair-racing) |
| What each game teaches | [TOP_20_RACING_GAMES.md](TOP_20_RACING_GAMES.md) |
| Race length targets | [research/RACE_DURATION_RESEARCH.md](research/RACE_DURATION_RESEARCH.md) |
| Hard limits the chair can drive | [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md) |
| How far to trust a claim | [Limitations](#limitations) and [research/AUDIT.md](research/AUDIT.md) |

## What exists and where

Paths are relative to `RaceMapDevelopment/`.

### Assembled deliverables

| File | Contents |
|---|---|
| [TOP_20_RACING_GAMES.md](TOP_20_RACING_GAMES.md) | Comparison of the 20 games, selection method, swaps, subgenre gaps |
| [TOP_60_TRACKS.md](TOP_60_TRACKS.md) | 60 entries in one format, 11 supplementary GTA courses, a catalogue of 18 Mario Kart items, 17 chair-relevant picks |
| [research/DESIGN_PRINCIPLES.md](research/DESIGN_PRINCIPLES.md) | 30 numbered principles, each cited and paired with an original chair translation |
| RESEARCH_INDEX.md | This file |

### Game files in `research/games/`

Each holds three course records in 17 fields, plus sources and lessons.

| File | Game | File | Game |
|---|---|---|---|
| [mario-kart-8-deluxe.md](research/games/mario-kart-8-deluxe.md) | Mario Kart 8 Deluxe | [forza-horizon-5.md](research/games/forza-horizon-5.md) | Forza Horizon 5 |
| [mario-kart-world.md](research/games/mario-kart-world.md) | Mario Kart World | [the-crew-motorfest.md](research/games/the-crew-motorfest.md) | The Crew Motorfest |
| [crash-team-racing-nitro-fueled.md](research/games/crash-team-racing-nitro-fueled.md) | CTR Nitro-Fueled | [burnout-paradise.md](research/games/burnout-paradise.md) | Burnout Paradise |
| [sonic-racing-crossworlds.md](research/games/sonic-racing-crossworlds.md) | Sonic Racing: CrossWorlds | [need-for-speed-unbound.md](research/games/need-for-speed-unbound.md) | Need for Speed Unbound |
| [disney-speedstorm.md](research/games/disney-speedstorm.md) | Disney Speedstorm | [gta-online-races.md](research/games/gta-online-races.md) | GTA Online |
| [hot-wheels-unleashed-2.md](research/games/hot-wheels-unleashed-2.md) | Hot Wheels Unleashed 2 | [dirt-5.md](research/games/dirt-5.md) | DiRT 5 |
| [re-volt.md](research/games/re-volt.md) | Re-Volt | [wreckfest.md](research/games/wreckfest.md) | Wreckfest |
| [trackmania-2020.md](research/games/trackmania-2020.md) | Trackmania (2020) | [f1-25.md](research/games/f1-25.md) | F1 25 |
| [asphalt-legends-unite.md](research/games/asphalt-legends-unite.md) | Asphalt Legends Unite | [forza-motorsport-2023.md](research/games/forza-motorsport-2023.md) | Forza Motorsport (2023) |
| [grid-legends.md](research/games/grid-legends.md) | GRID Legends | [gran-turismo-7.md](research/games/gran-turismo-7.md) | Gran Turismo 7 |

### Deep dives and audit in `research/`

| File | Contents |
|---|---|
| [MARIO_KART_DEEP_DIVE.md](research/MARIO_KART_DEEP_DIVE.md) | Developer statements D1 to D17, a course catalogue, principles, timing data, original map concepts |
| [FORZA_DEEP_DIVE.md](research/FORZA_DEEP_DIVE.md) | Horizon lessons on place, Motorsport lessons on consequence, a car-to-chair scale translation, 30 geometry rules |
| [GTA_RACING_RESEARCH.md](research/GTA_RACING_RESEARCH.md) | Street, stunt and community races, 12 course records, location translations, spectacle failures |
| [RACE_DURATION_RESEARCH.md](research/RACE_DURATION_RESEARCH.md) | Timing benchmarks, mobile session data, the three race-length tiers, a beat sheet |
| [UGC_RESEARCH.md](research/UGC_RESEARCH.md) | User-generated track systems, publish gates, moderation, safe import of user content |
| [AUDIT.md](research/AUDIT.md) | Independent sceptic pass with corrections and remaining weaknesses |

### Project data used by the research

| File | Contents |
|---|---|
| [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md) | Measured chair performance and design limits. Treat as design limits, then confirm on the real track |
| `evidence/chair_lab_baseline.md`, `evidence/chair_lab_r2.md` | Raw chair lab output |
| `layouts/` | Empty at the time of this index |

## Method

**Selection.** No authoritative top list exists. Games and courses were weighed on popularity, reception, distinctiveness, level-design quality, spectacle, replayability, variety, influence, and relevance to office-chair racing. Written documentation also shaped the set, because video could not be used, so well-documented games are over-represented.

**Tags.** [VERIFIED] official or documented source. [RECORD] leaderboard or measured time. [OPINION] attributed player or critic view. [INTERPRETATION] design reading. Records, developer ghosts and author medals are kept apart from casual pace.

**Assembly.** The four files in the top table were assembled only from the files in this project. No web pages were opened during assembly. Every URL they cite was checked to already exist in the research files, and every clock-format time was checked against the research text.

**Corpus size.** 26 research files, with 479 distinct URLs by text count (the audit says about 480). About 1,130 [VERIFIED], 80 [RECORD], 280 [OPINION] and 580 [INTERPRETATION] tags, and over 500 "not verified" statements. These counts are approximate because they include tag definitions.

## Limitations

### Inspection limits

- **No video was watched, and none could be.** No course, replay or first-person run was seen. Spatial feel, sightlines and real corner difficulty are inferred from written descriptions. Most Trackmania and many Asphalt route guides exist only as video.
- **No game was played**, and no editor was opened. The research is web and text only.
- **Maps could not be read.** GTA wiki race pages carry map images, so no turn-by-turn GTA layout is claimed.
- **Automated reading was often blocked.** Fan wikis returned HTTP 402, and many press and guide sites returned 403, including Fandom wikis, GTPlanet, several reviews and speedrun.com pages. These claims rest on search excerpts or are "not verified".
- **Fetched pages were summarised by a small model.** A supported claim means the summary supported it. Long pages were read only to about 100,000 characters per fetch.
- **Web search ran out** partway through the original runs, and during the audit. Planned lookups that did not happen are listed in the deep dives, section "gaps" or equivalent. No cross-check by new search was possible.
- **PDF reading was limited.** Two FIA PDFs could not be re-read by the audit, and the Rockstar guides returned binary data in the UGC research run.

### Data limits

- **No game has a measured casual average.** The 2:30 to 3:00 casual kart estimate that drives two duration tiers is a thin inference. The most useful single improvement would be stopwatching real casual play.
- **Records are not typical times.** Developer ghosts, author medals, pro benchmarks and leaderboard times are expert pace. Do not compare times across games.
- **Only part of the set is individual courses.** 40 of 60 entries are individual courses. The other 20 are venues, environments, playlists, event types, a zone or location-plus-event combinations. See [the breakdown](TOP_60_TRACKS.md#entry-kind-breakdown).
- **30 of 60 entries have no written time at all.** Of the 30 that have one, 3 are unconfirmed leaderboard values seen only in excerpts and 3 are nominal classes with an inferred unit.
- **Popularity is rarely measured.** Guinness counts for GTA Online are the best figures, and even those have early-unlock caveats and one is from 2015. Rankings conflict sharply between outlets.
- **Documentation bias.** Games with fuller wikis yielded more course facts. That is not evidence that they are better games.
- **Chair data is limited.** Measured on a test floor. Contact between chairs and several real-track conditions were not measured. Turntable results are provisional.
- **Subgenres missing.** Anti-gravity, motorcycles and trials, top-down, stage rally, water racing, human-powered sports racing, and course studies of party obstacle racing. See [TOP_20_RACING_GAMES.md](TOP_20_RACING_GAMES.md#subgenres-not-covered).

## Audit results

From [research/AUDIT.md](research/AUDIT.md). The audit was an independent pass over the 20 game files and five deep dives.

| Measure | Result |
|---|---|
| Files read in full | 25 of 25 |
| Distinct URLs fetched | 140 of about 480 |
| Usable fetches | 136 |
| Failed fetches | 4 (two FIA PDFs undecodable, one fan wiki 402, one leaderboard 403) |
| Irrelevant URLs found in the sample | 0 |
| Claim groups corrected in place | 26, across 17 files |
| Real errors with design consequences | 3 |
| [VERIFIED] tags resting on excerpts or low confidence | About 88 |
| Direct quotations of 15 words or more | 0 found (longest actual quotation 12 words) |

**The three errors with design consequences, all corrected:**

1. A DiRT 5 changing-snowfall race had been tied to a location the source does not give.
2. GTA's Criminal Records had been called flat terrain, from a phrase that meant full throttle.
3. A GRID Legends reviewer's hypothetical race had been reported as something done.

**What the audit left in place:**

- Excerpt-only [VERIFIED] tags, heaviest in Burnout Paradise (15), UGC (12) and Gran Turismo 7 (10), with 7 each in F1 25, Forza Motorsport and The Crew Motorfest. Read these as leads.
- FIA figures that feed Forza Rules 5, 6, 7 and 11 could not be re-read.
- 340 of about 480 URLs were not re-tested.
- GT7's DG-EDGE "best" laps are undefined at source and read as near-top. The mkwrs 150cc reading is an inference.

**Games with fewer than three true courses (audit section 6):** Need for Speed Unbound 0, Hot Wheels Unleashed 2 0, Asphalt Legends 0, The Crew Motorfest 0, DiRT 5 0, Burnout Paradise 1. GTA Online has 3, but Obstacle What? has almost no design data. This index also treats GRID Legends' Strada Alpina and Moscow as venues.

## Evidence strength by game

| Game | Single courses of 3 | Layout evidence | Time evidence |
|---|---|---|---|
| Mario Kart 8 Deluxe | 3 | Strong, Super Mario Wiki | Developer ghosts, records with inferred class |
| Mario Kart World | 3 | Strong for structure | Developer ghosts, records |
| CTR Nitro-Fueled | 3 | Thin, no layout source could be opened | Built-in ghosts |
| Sonic Racing: CrossWorlds | 3 | Partial | Low-confidence community times for one course |
| Disney Speedstorm | 3 | Medium, one critic through a mirror | None per circuit |
| Hot Wheels Unleashed 2 | 0 | Environment level only | None |
| Re-Volt | 3 | Strong, community pages | Weak, opinion and unconfirmed values |
| Trackmania (2020) | 3 | Rules strong, corner detail missing | Author and medal times |
| Asphalt Legends Unite | 0 | Route names only | Nominal classes, unit inferred |
| GRID Legends | 1 | One real circuit strong, two venues thin | Speedrun records for one layout |
| Forza Horizon 5 | 3 | Fan directory | Guide estimates only |
| The Crew Motorfest | 0 | Design approach strong, routes missing | One format length |
| Burnout Paradise | 1 | Mostly excerpts | Unconfirmed excerpts |
| Need for Speed Unbound | 0 | Structure only | None |
| GTA Online | 3 | Lengths and branches documented, routes missing | None for races |
| DiRT 5 | 0 | Event types only | One reviewer, campaign level |
| Wreckfest | 3 | Features documented, sequences missing | None |
| F1 25 | 3 | Strong, real circuits | Community laps |
| Forza Motorsport (2023) | 3 | One outstanding, one thin | Pro benchmarks on one course |
| Gran Turismo 7 | 3 | Good, some conflicting figures | Near-top laps |

## Conflicts and open questions

### Where the chair physics overrides an idea in the research

Several game-file and deep-dive suggestions predate or ignore the measurements in [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md). Use the physics figures.

| Idea in the research | Measured limit |
|---|---|
| Routes under desks ([The Crew file](research/games/the-crew-motorfest.md)) | Riders are about 1.65 m tall, so under-desk routes are not possible. Overhead clearance is 2.4 m or more |
| Door thresholds, kerbs, cable humps and rug seams that wobble a chair | Square steps up are never allowed, even 5 mm. Build every one as a smooth ramp |
| Stair-side climbs, staircases | Forbidden unless decoration behind a wall |
| Escalators and steep ramps | Climb at 7 degrees or less, descend at 12 degrees or less, with rounded transitions of 6 m radius or more |
| Conveyors that strongly shove chairs ([Mario Kart World file](research/games/mario-kart-world.md)) | Along the direction of travel a free-rolling chair rides at only about 0.3 times belt speed. Sideways is stronger |
| Banking, 18 degrees in the source, "low-angle" in lessons | Drivable cross-slope is 6 degrees or less |
| Jump ramps and drops | Ramps launch poorly at chair speed. Landing drop under about 0.5 m |
| Horizontal shuttles and moving platforms | Only inside a walled pen, or not at all |
| Reversing a map | Descents up to 12 degrees become climbs that can flip chairs, so reversible ramps must be 7 degrees or less |
| Riding along tables or counters ([Hot Wheels file](research/games/hot-wheels-unleashed-2.md)) | Needs a step-free ramp. Square lips are not crossed |
| Standard lane of 4.5 to 5.6 m and pinch of 2.6 to 3.0 m (Forza deep dive) | 6 m or more where four chairs mix, 3.5 m minimum on a main route. Treat narrower pinches as short and test them |
| Corner speed from about 3 m/s² lateral (Forza deep dive) | Constraints file uses about 3.7 m/s². 6 m radius holds full speed, 4 m costs about 1 m/s |
| Forza Rule 25: ramps and banking not measured | Since measured in the constraints file |
| Goliath-style finale at 2:30 to 3:00 ([Forza Horizon 5 file](research/games/forza-horizon-5.md)) | The duration research recommends a 140 s cap for cinematic races |

### Conflicts between sources

- **Baby Park laps:** seven per the wiki, eight per Shacknews.
- **Rainbow Road (World):** Gaming.net's four laps conflicts with every timed source.
- **The Goliath length:** 33.9 miles, 34 miles or 55 km, and one guide's 56 miles, probably kilometres mislabelled. Forum times were rejected as probably a different game.
- **CTR ghost table:** the page says 32 tracks and lists 36, with one duplicated row.
- **Gran Turismo 7 figures:** Grand Valley (official 5,099 m and 97 m, DG-EDGE 5.04 km and 57 m), Tokyo Expressway (4.41 km against 3.41 km), Grand Valley South (2,000 m against about 3.1 km).
- **GTA:** stunt races at launch 15 or 16; prop limit 150 in a fan guide against 200 in later patch notes; Double Parking's location; Downtown Underground's availability.
- **Rockstar's Stunt Race guide:** the GTA deep dive cites it as read, while the UGC research records the same PDF as excerpt only. Treat claims from it as excerpt-level until re-read.
- **Course-first or setting-first:** Playground built each location around a course, and Milestone designed environments first. Neither is settled. The chair limits favour line-first.
- **Tag use for CTR ghosts:** the duration file marks them [VERIFIED] documented targets and the game file marks them [RECORD]. Both say they are expert developer ghosts.
- **Asphalt track totals, GRID route counts and Deep Dip height** all differ by source.

### Worth doing next

1. Stopwatch a real casual sample of a few kart races, to replace the weakest number in the duration tiers.
2. Watch video, or have a person do so, for the 17 relevant courses, since sightlines and corner feel could not be assessed.
3. Re-read the excerpt-only claims that a principle depends on, especially the Rockstar guide and the FIA figures.
4. Add one human-powered or downhill game. It is the most relevant gap.
5. Measure chair-to-chair contact and reverse-direction behaviour before relying on crossings or reversed maps.
