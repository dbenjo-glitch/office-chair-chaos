# Design Principles for Office Chair Chaos

Thirty principles distilled from the research in this folder, each paired with an original office-chair translation. Nothing here is a layout to reproduce. Translations borrow the reason a thing works, and no route, sequence, name or set piece from any game.

## How to use this file

**Tags.** [VERIFIED] official or documented source. [RECORD] leaderboard or measured figure. [OPINION] player or critic view, with whose. [INTERPRETATION] design reading.

**Evidence rating.** **Strong** means a developer, official rulebook or several documented sources. **Medium** means documented facts with an inferred reason, or one good source. **Thin** means mostly opinion or inference. Every translation is [INTERPRETATION] and is a hypothesis to playtest.

**Citations.** Each citation names the research file and that file's source ID, for example `MK D1` or `FD S9`. Source prefixes are listed in the [source key](#source-key). URLs are at the end. All were accessed 2026-11-09.

**Physics.** Numbers in translations come from `PHY`, [CHAIR_PHYSICS_CONSTRAINTS.md](../CHAIR_PHYSICS_CONSTRAINTS.md), measured 2026-11-09 on a test floor. Confirm them on the real track. Where a game-file suggestion breaks those limits, the translation here replaces it.

**Limits.** No video was watched. The audit sampled 140 of about 480 URLs. About 88 [VERIFIED] tags rest on search excerpts or low confidence, so citations marked "excerpt" are leads.

## Evidence summary

| Rating | Principles |
|---|---|
| Strong | 1, 3, 4, 10, 13, 15, 18, 19, 22, 23, 24, 25, 26, 29, 30 |
| Medium | 2, 5, 6, 7, 8, 9, 11, 12, 14, 17, 20, 27, 28 |
| Thin | 16, 21 |

---

## A. Concept and process

### 1. Start from one phrase and one spatial axis

**Principle.** Before drawing a route, state the play experience in one short phrase and commit the map to one spatial character.

**Evidence (Strong).** The Mario Kart team picks an experience that fits a short phrase before designing a course [VERIFIED, `MK D1`, press report of an interview, original text not located]. Milestone fixed each environment as vertical or horizontal on purpose before fitting tracks [VERIFIED, `HW2 S1`, Francesco Riggi].

**Office-chair translation.** Write "the lift is leaving without you" first. Then commit: tight aisles converging on one lift lobby. Every room exists to feed that lobby, and the lift ride itself, 6 m in 3 s or longer (`PHY`), is the finish.

### 2. Prove it on empty geometry: line first, walls second, art last

**Principle.** Check that a plain moving version is fun before adding anything. Draw the driven line before the walls.

**Evidence (Medium).** Miyamoto's test, relayed by Konno: check if it is interesting once it moves [VERIFIED, `MK D2`]. Designers must base calculations on the actual trajectory and not the geometric layout [VERIFIED, `FD S38`, not re-checked in audit]. Playground drew courses first and built each location around them [VERIFIED, `FD S19`]. **Conflict:** Milestone designed environments first and fitted tracks to them [VERIFIED, `HW2 S1`]. The simplest races are the most played in GTA Online [RECORD, `GTA G1`, `GTA G7` excerpt], though early unlocks may explain part of that [INTERPRETATION].

**Office-chair translation.** Greybox a floor with no props and race the base push-and-corner lap at 4.5 m/s clean and 3.5 to 4 m/s casual (`PHY`). If that lap is dull, no printer gag will fix it. Line-first suits chairs because the physics limits are tight.

### 3. Prove every route with the most awkward chair

**Principle.** Require a full run through every branch before a route is accepted, using the vehicle most likely to fail. Then let play data choose what to build next.

**Evidence (Strong).** Hot Wheels validation requires a full lap with a large vehicle, catching unjumpable ramps and too-narrow tunnels [VERIFIED, `HW2 S1`]. Rockstar requires every route tested start to finish before publishing, and again after edits [VERIFIED, `GTA S23`; `UGC G1` notes this PDF was read through an excerpt]. Telemetry of player gathering inspired a whole expansion zone [VERIFIED, `BP S1`].

**Office-chair translation.** Run the bot suite with the 1.08 m Recliner for width and the 2.11 m Bar Stool for clearance, down every branch. Fail a route under 1.7 m or under 2.4 m overhead (`PHY`). Then heatmap where bots and players crash or linger, and let that pick the next map's feature.

---

## B. Length and structure

### 4. Size the race for the typical rider, not the expert

**Principle.** Set race length from the average player's result and hold slow players to a cap.

**Evidence (Strong).** Nadeo judges Weekly Grands lap length by the average player [VERIFIED, `RD S12`]. It also says beyond about 20 s can already be a lot for new players on a short map [VERIFIED, `RD S10`, `RD S11`]. Asphalt's standard event is about a minute or less [VERIFIED, `RD S18`, one trade source, pace unstated]. A median mobile session is 5 to 6 minutes [VERIFIED, `RD S21`, secondary]. The tier ranges are [INTERPRETATION], and the casual kart estimate beneath them is thin (`AUDIT` section 5).

**Office-chair translation.** Use three tiers. Sprint 40 to 60 s, cap 65 s. Standard 60 to 90 s, cap 100 s. Cinematic 90 to 130 s, cap 140 s. The median bot or tester lands inside the range and the slowest 10 percent under the cap. Three 35 s laps total 105 s, which is cinematic length, so the current loop at two laps, about 70 s, fits the standard tier without changing the map.

### 5. Choose lap structure from the story you want to tell

**Principle.** Repeated laps teach a place. Non-repeating routes tell a journey. Pick deliberately and budget for what each costs.

**Evidence (Medium).** Mario Kart Tour's beta used 2 laps [VERIFIED, `RD S4`]. Speedstorm races are usually one or two laps [VERIFIED, `DS S3`]. Courses divided into sections replace laps, and Tokyo Blur gives each lap its own layout [VERIFIED, `MK S29`, `MK S30`, `MK S25`]. World's later cup races use a road plus one lap [VERIFIED, `MKW`]. A single long lap strained 60 fps on Wuhu Loop [VERIFIED, `MK S43`].

**Office-chair translation.** Default to a two-lap loop. Reserve one point-to-point per set: "Sixth Floor to Goods In", riding down long ramps of 12 degrees or less, each with rounded transitions of 6 m radius or more (`PHY`), and riding up by lift. Point-to-point costs more art per second, so keep it rare.

### 6. Give every lap its own reason, starting with lap one

**Principle.** A later lap should change something visible. The first lap must also have something active.

**Evidence (Medium).** CrossWorlds returns on lap three with new hazards, shortcuts or paths [VERIFIED, `SR Wiki`]. A reviewer marked down a barren first lap and hazards that arrive only late [OPINION, Simple Reviews, `SR SR`]. Moo Moo Meadows' cows reach the road only on later laps [VERIFIED, `MK S18`], and Grumble Volcano's track sinks over the race [VERIFIED, `MK S28`]. Conditions can worsen within a race [VERIFIED, `DiRT D9`].

**Office-chair translation.** "Evening Clean": on lap one a cleaner mops one marked outer lane while a mail trolley crosses the far corner. On lap two the wet strip is wider. On the final lap the lights drop to after-hours and a service door opens onto a shorter dash.

### 7. Put the showpiece late, then let the rider land

**Principle.** Place the main set piece in the later part of a lap or race, and leave a plain stretch before the line.

**Evidence (Medium).** Trackmania's Grand League maps placed a named creative section at the end of the lap [VERIFIED, `TM T11`]. Downtown Underground has a jump near the end of the lap [VERIFIED, `GTA S8`]. Mount Wario ends with a flourish and two turns [VERIFIED, `MK S29`]. Placement advice is [INTERPRETATION] (`MK` section 4.10), and the 55 to 75 percent figure in `RD` section 7 is unsourced.

**Office-chair translation.** In an 80 s race, put the paper storm in the print room at about 45 to 60 s. Finish with a wide, plain, 5 s run to the line. Do not put a high tip risk in the last corner, because a physics wipeout there feels unfair.

### 8. Spend spectacle on purpose, and keep extremes off the main route

**Principle.** Spectacle and replay pull apart. Use one capstone, keep tiny or brutal forms as side events, and never let them set the standard race.

**Evidence (Medium).** Telemetry showed most Forza Showcases were played once and left [VERIFIED, `FD S19`, Tom Dillow]. Rainbow Road is a low-depth, high-occasion finale [OPINION, `MKW` Simple Reviews]. Baby Park is ranked last by one outlet and fifth by another [OPINION, `MK S34`, `MK S36`]. Deep Dip's brutal format gained an easier companion [VERIFIED, `TM T3`].

**Office-chair translation.** One "All Hands" capstone tours every department at up to 130 s, cap 140 s. A small loop in the staff car park with a higher lap count is a side event. A one-life rooftop challenge sits beside the race and never inside it.

---

## C. Place and journey

### 9. Show the next place before the rider reaches it

**Principle.** A landmark seen in advance promises a place and orients the player.

**Evidence (Medium).** Horizon's volcano and Fujimi's visible neighbouring circuit do this at kilometre scale [VERIFIED, `FD S1`, `FD S3`]. McMillan links open sightlines to planning and control [VERIFIED, `FD S9`]. Landmarks bring players into a new area [VERIFIED, `MK D14`]. Application to interiors is [INTERPRETATION].

**Office-chair translation.** Glass partitions and an atrium show the boardroom from the first corridor. A 30 m sightline buys about 6 to 7 s of anticipation at chair speed (`FD` section 3). Riders pass beneath the finish area once before they ever reach it, on a mezzanine reached by lift.

### 10. Change several things at each threshold

**Principle.** A place is a bundle of look, sound, surface and one behaviour. Recolouring a corridor does not make a new place.

**Evidence (Strong).** Horizon biomes each have their own look, surface, prop behaviour and even echo [VERIFIED, `FD S1`]. Boo Cinema changes the whole colour treatment at a one-way passage [VERIFIED, `MKW`, `Boo`]. Greenland changes surface and mood within one map [VERIFIED, `AL S10`, pre-release].

**Office-chair translation.** At a fire door, change at least three of these: floor material, light colour, ceiling height, width, room sound and prop family. Carpeted open plan through a door into a sealed-concrete archive with humming lights. Keep the drive surface one continuous mesh, and let deck edges only step down (`PHY`).

### 11. Compress, then release

**Principle.** Confinement followed by openness creates speed the vehicle does not have.

**Evidence (Medium).** Tunnel Run opens underground and bursts back to the surface [VERIFIED layout, `FH5 S3`; effect INTERPRETATION]. McMillan describes a climb that hides the road and then a sudden open descent as a vista moment [VERIFIED, `FD S9`]. One critic notes an extra tunnel hurt sightlines in a classic course [OPINION, Jalopnik, `GT7 Jal`].

**Office-chair translation.** A 3.5 m cable corridor, which is the main-route minimum (`PHY`), opens into an atrium at least 8 m wide. Allow no more than two corridors in a row before a reveal. Leave 2.4 m overhead at the lowest point.

### 12. Make the finish a place you were trying to reach

**Principle.** A finish line should be a destination the player has been shown.

**Evidence (Medium).** Horizon directory finishes name destinations such as a bridge top or the festival itself [VERIFIED, `FD S13`]. Paradise's races end at only eight places, which helped players learn the city [VERIFIED, `BP S6`, developer]. One reviewer found that repetitive [OPINION, `BP S11`, excerpt].

**Office-chair translation.** "Get to the Corner Office": the door is visible at the start line, on a sign in every corridor, and it opens at the finish. Allow 3 to 5 s of celebration, then a quick route to replay (`RD` section 7).

### 13. One room, one idea, and a name for it

**Principle.** Give each area one job and name it so the map is learnable.

**Evidence (Strong).** Twisted Mansion's rooms read by function [VERIFIED, `MK8 Twisted`]. SuperMarket 2 sequences open lanes, a slippery room and a timed door [VERIFIED, `RV S2`]. Fujimi's five tunnels each carry an identifying sign [VERIFIED, `FD S3`]. McMillan calls landmarks punctuation that lets players memorise a circuit [VERIFIED, `FD S9`].

**Office-chair translation.** Accounts holds one desk slalom. The Post Room holds one moving belt. Reception holds one U-turn around a large island. Number the fire doors "3 of 5", and name corners so a player can describe them to a friend, like "the Toner Hairpin".

### 14. The setting's own machinery is the mechanic

**Principle.** A theme alone does not make a course. Use what the place does, and let it carry on with its day while the race runs through it.

**Evidence (Medium).** Speedstorm's Factory rates poorly because much of it is plain road under factory dressing [OPINION, Herrera, `DS S2`]. Background objects were treated as untapped resources that became playable [VERIFIED, `MK D16`]. Re-Volt's stock hazards are everyday objects: doors and trolleys [VERIFIED, `RV S2`]. Factories justify cycling hazards with no extra fiction [INTERPRETATION, `MK` section 6.4].

**Office-chair translation.** The office does not know a race is happening. Colleagues stay on calls, the printer queue keeps moving, and automatic doors cycle on a visible timer. Every corridor gets one mechanical idea, and a background gag can graduate into a hazard on a later lap.

---

## D. Route and racing

### 15. Chain corners so that mistakes carry forward

**Principle.** A corner matters because the next one remembers it.

**Evidence (Strong).** Suzuka's opening S-bends leave no rest, and a mistake at one Degner corner hurts the next [VERIFIED, `F1 Suz`]. Corner-priority teaching ranks corners by what follows them, and karting advice accepts compromising one corner to get the next right [VERIFIED, `FD S29`, `FD S31`]. Designers place corners in pairs so a defensive line into one weakens the next [VERIFIED, `FD S33`]. CTR's stored speed is lost on impact, so clean driving compounds [VERIFIED, `CTR GA`].

**Office-chair translation.** Two opposite bends around desk clusters, under 2 s apart (`FD` Rule 2). An expert gives up a little on the first to carry a lean through the second. Use the measured radii: 6 m or more holds full speed, 4 m costs about 1 m/s, under 3 m is a braking corner (`PHY`).

### 16. Escape the right-angle trap

**Principle.** Offices tempt you into all-90-degree layouts, which can be stiff and, in wide lanes, barely count as corners.

**Evidence (Thin).** One writer's complaint about a popular course is that nearly every turn is a right angle [OPINION, Tenerowicz, `CTR Ten`, whose list names no game version]. Arithmetic on measured chair data shows a plain 90 in a wide lane costs almost no speed [INTERPRETATION, `FD` Rules 2 and 3].

**Office-chair translation.** Rotate desk rows, curve the reception wall and build U-turns of 120 to 180 degrees around islands. Allow 8 m for hairpins, because the Recliner needs the most room (`PHY`). Use a plain 90 only with a short run-in, an obstructed apex, or a linked corner close behind it.

### 17. Build passing around exits, and avoid processions

**Principle.** On a slow vehicle, passing comes from exit speed. Any narrow section needs a way to overtake.

**Evidence (Medium).** Monaco's passing is rare and usually needs a leader's mistake [VERIFIED, `F1 Mon`]. Tilke's recipe is a long straight followed by a sharp corner [VERIFIED, `FD S36`], and a critic disagrees about what comes before it [OPINION, `FD S39`]. Zandvoort's progressive banking lets two cars run together [VERIFIED, `F1 Aut`]. A better exit gains 0.33 to 0.45 s, banked within 8 to 12 m [INTERPRETATION, arithmetic on project measurements, `FD` section 5].

**Office-chair translation.** Tight corner, then 8 to 14 m of straight, then a wide entry. There is no out-braking, because chairs stop in 1.4 to 1.9 m (`PHY`). Each corridor gets a second width or a detour around a pillar.

### 18. Marked side routes: a little shorter, clearly harder

**Principle.** A good shortcut is visible, modestly shorter and costs skill or risk. Too many become noise.

**Evidence (Strong).** GTA Street Race secondary routes save seconds but are harder to drive [VERIFIED, `GTA S4`], and one measures about 10 percent shorter [VERIFIED as listed, `GTA S6`]. A typical Asphalt track has three or four shortcuts, on an average lap of about 90 s with pace unstated [VERIFIED, `AL S1`]. Mount Wario's cave line changes value with speed class [VERIFIED, `MK S29`]. Museum 2 contains a deliberate decoy [VERIFIED, `RV S3`].

**Office-chair translation.** One or two per 35 s lap, about 10 percent shorter. A gap between filing cabinets of 1.2 to 1.4 m works with scrapes, while 1.7 m runs clean (`PHY`), so the width itself sets the risk. A propped fire door with yellow tape is the single consistent sign. One carpet cut pays only above a set push speed. Include one decoy at most, across the whole game.

### 19. Forks must end at an unmistakable merge

**Principle.** A branch needs a clear start signal and a clear end landmark, and every route must rejoin.

**Evidence (Strong).** Electrodrome colour-codes routes and joins them on one platform [VERIFIED, `MK S31`]. Coconut Mall's levels meet at a fountain [VERIFIED, `MK S20`]. Rockstar's divergent checkpoints must merge before the finish [VERIFIED, `GTA S23`]. Splits uses colour-coded routes [VERIFIED, `GTA S16`]. Splitting up can leave a rider with no one to attack [OPINION, WatchMojo, `SR WM`; INTERPRETATION].

**Office-chair translation.** Two floor-tape colours matching a sign at the fork. Both branches end at a giant company mascot statue visible from either side, with similar exit speed so chairs do not collide at very different velocities. Keep a low partition between them so riders can see one another.

### 20. One crossing per lap, and always a visible one

**Principle.** A self-crossing track creates stories with no scripted hazard, but it needs sightlines and tested route markers.

**Evidence (Medium).** Reviewers single out crossings as the drama of the layout [OPINION, `WF W1`]. Crossing Paths is built on two self-crossings [VERIFIED, `GTA S12`]. Re-Volt and Wreckfest have shared two-way sections [VERIFIED, `RV S4`, `WF W4`]. Forum users warn that checkpoints get unreliable on self-crossing courses [OPINION, `FD S11`, excerpt].

**Office-chair translation.** A lift lobby where two corridors cross, with glass or open sightlines. Precede it with a corner so arrival speed is under full cruise, because impact above about 2.6 m/s can throw a rider (`PHY`). Chair-to-chair contact has not been measured, so test this first. Keep the checkpoint logic separate for each pass.

### 21. Use geometry to bring the pack back together

**Principle.** Spread-out racers stop interacting. Let the course regroup them.

**Evidence (Thin).** One critic says Speedstorm's Factory spreads riders and loses combat [OPINION, Herrera, `DS S2`]. Mudford's derby bowl has a concave centre [VERIFIED, `WF W6`, excerpt only]. The effect is [INTERPRETATION].

**Office-chair translation.** A lobby doors funnel, narrowing from a wide room to one door at about 15 degrees (`FD` Rule 7). Or a gently dished atrium with a cross-slope of 6 degrees or less (`PHY`), where free-rolling chairs drift together without scripting.

---

## E. Reading the course

### 22. The route is always clear, and the best choice is not

**Principle.** Players may be unsure which option is best. They should never be unsure where the course goes.

**Evidence (Strong).** Rockstar says to keep the next checkpoint easy to see, so skill decides and confusion does not [VERIFIED, `GTA S24`]. Nadeo disallows blind jumps and wants routes that read without signs [VERIFIED, `RD S10`]. Too many bends can hide a destination [VERIFIED, `MK D13`]. Asphalt removed art to keep courses readable [VERIFIED, `AL S1`]. Hidden turns reward memory in Pumpkin Mansion [OPINION, `SR ATH`], which is a poor fit on a small screen [INTERPRETATION].

**Office-chair translation.** Use real office wayfinding: exit signs, floor tape, lit lift indicators, and light spilling round corners. Show each decision about 3 s ahead, or 12 to 15 m (`FD` Rule 14). Remove desk clutter that blocks sightlines. Test floor markings from the low camera early, because a narrow chair can hide them.

### 23. Warn, then act, and show it harmless first

**Principle.** A hazard needs a signal longer than the reaction window and a rule stable enough to learn.

**Evidence (Strong).** Nintendo repeatedly asked for more visible whitecaps so players could time jumps [VERIFIED, `MK D15`]. Vehicles on Toad's Turnpike signal lane changes [VERIFIED, `MK S22`]. Volcano chunks shake before they sink [VERIFIED, `MK S28`]. Rockstar offers signs and PA audio cues [VERIFIED, `GTA S23`].

**Office-chair translation.** A delivery robot sits parked with its beacon on during lap one. From lap two it chirps, flashes and then moves. Use a large silhouette change plus a sound, because a phone screen and a browser build make small cues unreliable.

### 24. Moving things should change the value of a line

**Principle.** The best moving objects make a decision. They offer as well as threaten. Fix their pattern for time trials.

**Evidence (Strong).** Super Bell Subway's boosts switch off while a train crosses [VERIFIED, `MK S24`]. Toad's Factory's tractors partly block panels [VERIFIED, `MK S19`]. Time Trials always use one fixed traffic set [VERIFIED, `MK S22`].

**Office-chair translation.** A cross-floor conveyor at a corner exit shifts a chair sideways and rewards the rider who reads it. Along the direction of travel a belt is mild, about 0.3 times belt speed (`PHY`). A mail trolley on a fixed route offers a clean floor strip only between its passes. Keep turntables at 30 degrees per second or less, and no horizontal shuttles outside a walled pen.

### 25. Floors are the skill language, at the rider's scale

**Principle.** Surfaces and tiny features are primary track design for a small vehicle. Add a new rule only where it earns its place.

**Evidence (Strong).** Trackmania uses a surface vocabulary of ice, plastic, wood and water [VERIFIED, `TM T2`]. SuperMarket 2 has an icy freezer floor [VERIFIED, `RV S2`], with a safe line along one wall [OPINION, `RV S6`]. Ubisoft's RC team treated curbs and fence gaps as real features and rebuilt physics for the scale [VERIFIED, `TC S7`]. A flat course's small crests still strongly affect car control [VERIFIED, `GT7 Trax`]. Anti-gravity was added only where effective [VERIFIED, `MK D7`].

**Office-chair translation.** Carpet, polished tile, a wet strip with a dry edge, and raised-floor grid, each obvious at phone size. One new rule-change zone per map. A square step up is forbidden, even 5 mm (`PHY`), so every cable cover and door strip is a smooth rounded ramp that wobbles the rider instead of stopping them.

---

## F. Failure and pacing

### 26. Failure is partial, cheap and always has a way back

**Principle.** A tumble should cost seconds, never the race, and no pocket of the map should strand a rider.

**Evidence (Strong).** Nadeo advises routes respawnable from every checkpoint [VERIFIED, `TM T1`]. Bugbear added ramps specifically so stranded drivers could get back [VERIFIED, `WF W3`]. Falling with no way back is a named frustration in stunt races [OPINION, GamesRadar, `GTA S27`, excerpt]. A failed landing that kills momentum outright drew complaint [OPINION, GameRant, `HW2 S6`].

**Office-chair translation.** Wobble, then slowdown, then tip, then a fast reset at the last checkpoint. Every desk pocket has an exit or an automatic reset. Falling below the track triggers an immediate respawn, and a tip is slapstick, not a punishment.

### 27. Raise difficulty by removing forgiveness, and slow riders before risk

**Principle.** Beginner maps have low punishment, not low content. Harder maps take away the safety. Give riders a rest after hard sections and a speed check before risky ones.

**Evidence (Medium).** The same structure reads very differently once walls become drops [OPINION, `CTR Hen`, `CTR Ten`]. Spinners have two gaps on hard and four on easy [VERIFIED, `GTA S22`]. Stoppers at the top of drops slow vehicles to prevent over-jumping [VERIFIED, `GTA S22`]. Simple connecting track between stunts is fan-guide advice [VERIFIED as fan guidance, `GTA S25`]. A Redout developer advises recovery stretches between tense sections [VERIFIED, `FD S23`].

**Office-chair translation.** The same floor plan runs with full-height partitions on easy and low rails on hard. A carpet strip before a ramp sheds speed. After each hard section, allow a 3 to 5 s sweep with a lean-to-collect row, so wobble settles and the stretch does not read as dead time.

### 28. Include one deliberately slow, careful beat

**Principle.** A short section where control replaces speed gives contrast and can be the tensest part of a race.

**Evidence (Medium).** Path Finder is built so control matters more than pace [VERIFIED, `DiRT D2`, `DiRT D4`]. That it creates tension is [INTERPRETATION].

**Office-chair translation.** A short loading ramp at 6 to 7 degrees with no rail on one side. That is the limit for climbing under push, and 12 degrees flips H01 (`PHY`), so the tension comes from staying just inside it. It lasts seconds, not a lap, and a fast corridor follows. Test each chair.

---

## G. Replay and content

### 29. One venue, many routes, and reversal is not free

**Principle.** Cut several races from one built place and retheme it. But budget a reversal like a new map, and change something, because players notice reuse.

**Evidence (Strong).** Asphalt sells one location at up to four length classes [VERIFIED, `AL S3`]. Big Valley lists six layouts [VERIFIED, `WF W2`]. Made in Japan redresses existing roads [VERIFIED, `TC S13`]. Codemasters said reversing a track took work comparable to a new circuit [VERIFIED, `F1 CT`]. Reviewers complained about repeated locales and reused layouts [OPINION, `DiRT D8`; `GRID` search summary].

**Office-chair translation.** Build one headquarters greybox, and shut doors to cut 45, 75 and 115 s routes through it. Bring it back as "Night Shift" with one new rule. Ramps must be 7 degrees or less to reverse at all, because descents up to 12 degrees become climbs that flip chairs (`PHY`). Door decks that step down in one direction also need re-cutting.

### 30. Score named moments, and give everyone a target

**Principle.** A few timed, named sections and tiered medals give every skill level a goal and add replay with no new geometry.

**Evidence (Strong).** Forza scores a few named zones per track [VERIFIED, `FD S24`, press guide]. Unbound's Speed Runs have three stars plus a Rival tier [VERIFIED, `NFS S12`]. A Trackmania medal ladder spreads across about 50 percent of author time [RECORD, `TM T8`]. GT7's lap challenge rewards being within 3, 5 and 10 percent of the fastest time [VERIFIED, `GT7 Trax`]. Trackmania's default medal multipliers are 1.06, 1.2 and 1.5 [VERIFIED, excerpt, `UGC T6`].

**Office-chair translation.** Two or three named segments per map, such as "Accounts Corridor", each with its own best time and ghost. Bronze, silver and gold are set as percentages over one reference run for each chair, with a named coworker as the rival tier. Add a style score for knock-overs and spin chains as a separate lens on the same floor.

---

## Source key

| Prefix | File |
|---|---|
| MK | [MARIO_KART_DEEP_DIVE.md](MARIO_KART_DEEP_DIVE.md) |
| FD | [FORZA_DEEP_DIVE.md](FORZA_DEEP_DIVE.md) |
| GTA | [GTA_RACING_RESEARCH.md](GTA_RACING_RESEARCH.md), and [gta-online-races.md](games/gta-online-races.md) for G-numbered sources |
| RD | [RACE_DURATION_RESEARCH.md](RACE_DURATION_RESEARCH.md) |
| UGC | [UGC_RESEARCH.md](UGC_RESEARCH.md) |
| AUDIT | [AUDIT.md](AUDIT.md) |
| PHY | [CHAIR_PHYSICS_CONSTRAINTS.md](../CHAIR_PHYSICS_CONSTRAINTS.md) |
| MK8 | [mario-kart-8-deluxe.md](games/mario-kart-8-deluxe.md) |
| MKW | [mario-kart-world.md](games/mario-kart-world.md) |
| CTR | [crash-team-racing-nitro-fueled.md](games/crash-team-racing-nitro-fueled.md) |
| SR | [sonic-racing-crossworlds.md](games/sonic-racing-crossworlds.md) |
| DS | [disney-speedstorm.md](games/disney-speedstorm.md) |
| HW2 | [hot-wheels-unleashed-2.md](games/hot-wheels-unleashed-2.md) |
| RV | [re-volt.md](games/re-volt.md) |
| TM | [trackmania-2020.md](games/trackmania-2020.md) |
| AL | [asphalt-legends-unite.md](games/asphalt-legends-unite.md) |
| GRID | [grid-legends.md](games/grid-legends.md) |
| FH5 | [forza-horizon-5.md](games/forza-horizon-5.md) |
| TC | [the-crew-motorfest.md](games/the-crew-motorfest.md) |
| BP | [burnout-paradise.md](games/burnout-paradise.md) |
| NFS | [need-for-speed-unbound.md](games/need-for-speed-unbound.md) |
| DiRT | [dirt-5.md](games/dirt-5.md) |
| WF | [wreckfest.md](games/wreckfest.md) |
| F1 | [f1-25.md](games/f1-25.md) |
| GT7 | [gran-turismo-7.md](games/gran-turismo-7.md) |

## URLs of cited sources (all accessed 2026-11-09)

| Citation | URL |
|---|---|
| MK D1 (MK S1) | <https://nintendoeverything.com/?p=83922> |
| MK D2 (MK S2) | <https://nintendoeverything.com/?p=78619> |
| MK D7 (MK S7) | <https://www.nintendolife.com/news/2014/05/interview_mario_kart_8_director_kosuke_yabuki_on_key_features_of_the_wii_us_blockbuster_release> |
| MK D13 (MK S12) | <https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-18-mario-kart-world-part-2> |
| MK D14 (MK S14) | <https://nintendosoup.com/nintendo-explains-how-courses-were-placed-in-the-world-of-mario-kart-world/> |
| MK D15, D16 (MK S13) | <https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-18-mario-kart-world-part-3> |
| MK S18 | <https://www.mariowiki.com/Moo_Moo_Meadows> |
| MK S19 | <https://www.mariowiki.com/Toad%27s_Factory> |
| MK S20 | <https://www.mariowiki.com/Coconut_Mall> |
| MK S22 | <https://www.mariowiki.com/Toad%27s_Turnpike> |
| MK S24 | <https://www.mariowiki.com/Super_Bell_Subway> |
| MK S25 | <https://www.mariowiki.com/Tokyo_Blur> |
| MK S28 | <https://www.mariowiki.com/Grumble_Volcano> |
| MK S29 | <https://www.mariowiki.com/Mount_Wario> |
| MK S30 | <https://www.mariowiki.com/Wuhu_Loop> |
| MK S31 | <https://www.mariowiki.com/Electrodrome> |
| MK S34 | <https://www.shacknews.com/article/142580/mario-kart-8-deluxe-96-tracks-ranked> |
| MK S36 | <https://inverse.com/article/31099-mario-kart-8-deluxe-top-10-best-tracks-ranked-courses-mount-wario-baby-park> |
| MK S43 | <https://nintendoeverything.com/iwata-asks-mario-kart-7-volume-2-details/> |
| MK8 Twisted | <https://www.mariowiki.com/Twisted_Mansion> |
| MKW | <https://www.mariowiki.com/Mario_Kart_World> |
| MKW Boo | <https://www.mariowiki.com/Boo_Cinema> |
| MKW Simple Reviews | <https://simplestreviews.blogspot.com/2025/07/mario-kart-world-tracks-ranked.html> |
| FD S1 | <https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/> |
| FD S3 | <https://forza.net/news/forza-motorsport-fujimi-kaido> |
| FD S9 | <https://www.gamedeveloper.com/design/a-rational-approach-to-racing-game-track-design> |
| FD S11 | <https://forums.forza.net/t/route-creator-feature-tips-and-help/77281?page=15> |
| FD S13 | <https://guides4gamers.com/forza-horizon-5/pois/street-racing-events/> |
| FD S19 | <https://gamingbolt.com/?p=640080> |
| FD S23 | <https://34bigthings.com/a-word-on-racetrack-design/> |
| FD S24 | <https://www.ginx.tv/en/?p=54970> |
| FD S29 | <https://www.allenbergracingschools.com/expert-advice/race-tracks-three-corners-types/> |
| FD S31 | <https://www.silverstone.co.uk/index.php/news/karting-explained-racing-line> |
| FD S33 | <https://f1chronicle.com/how-are-formula-1-race-tracks-designed> |
| FD S36 | <https://www.racefans.net/?p=301972> |
| FD S38 | <https://www.fia.com/sites/default/files/appendix_o_2023_published_31.08.2023.pdf> |
| FD S39 | <https://sidepodcast.com/post/tinkering-with-tilkes-circuits> |
| GTA S4 | <https://gta.wiki/w/Street_Race_Series> |
| GTA S6 | <https://gtalens.com/job/1UZwpDajtUG4hMLl3MRmqg> |
| GTA S8 | <https://gta.wiki/w/Downtown_Underground> |
| GTA S12 | <https://gta.wiki/w/Crossing_Paths> |
| GTA S16 | <https://gta.wiki/w/Splits> |
| GTA S22 | <https://gta.wiki/w/Stunt_Races> |
| GTA S23 | <https://media.rockstargames.com/rockstargames/img/global/news/upload/GTAO_StuntRaceGuide.pdf> |
| GTA S24 | <https://www.videogamer.com/news/gta-5-players-have-created-over-2-5-million-gta-online-jobs-creator-guide-and-tips-released> |
| GTA S25 | <https://www.gtaboom.com/GTA_Online_Stunt_Race_Creator_Guide> |
| GTA S27 | <https://www.gamesradar.com/grand-theft-auto-online-cunning-stunts-tips> |
| GTA G1, G7 | <https://www.guinnessworldrecords.com/world-records/449654-most-played-job-overall-in-grand-theft-auto-online> |
| RD S4 | <https://toucharcade.com/?p=253096> |
| RD S10 | <https://doc.trackmania.com/create/map-review/weekly-shorts-guidelines/> |
| RD S11 | <https://www.trackmania.com/news/8560?lang=en> |
| RD S12 | <https://doc.trackmania.com/create/map-review/weekly-grands-guidelines/> |
| RD S18 | <https://traxion.gg/asphalt-legends-adds-imsa-endurance-racing-mode/> |
| RD S21 | <https://gamedevreports.substack.com/p/gameanalytics-mobile-gaming-benchmarks> |
| UGC T6 | <https://wiki.trackmania.io/content-creation/map-editor> |
| CTR GA | <https://gamesatlas.com/crash-team-racing/features/advanced-turbo-and-boosting-guide-for-crash-team-racing-nitro-fueled> |
| CTR Ten | <https://brianner.squarespace.com/sport/ranking-all-16-crash-team-racing-tracks> |
| CTR Hen | <https://whatculture.com/gaming/crash-team-racing-nitro-fueled-10-best-tracks?page=10> |
| SR Wiki | <https://en.wikipedia.org/wiki/Sonic_Racing:_CrossWorlds> |
| SR SR | <https://simplestreviews.blogspot.com/2025/10> |
| SR WM | <https://www.watchmojo.com/articles/10-hardest-tracks-in-sonic-racing-crossworlds> |
| SR ATH | <https://allthings.how/sonic-racing-crossworlds-the-best-parts-from-tracks-to-gadgets/> |
| DS S2 | <https://dopppuce.pages.dev/posts/all-disney-speedstorm-tracks-ranked-from-savage-to-beautiful> (mirror of the Twinfinite article, which returned 403) |
| DS S3 | <https://traxion.gg/disney-speedstorm-review/> |
| HW2 S1 | <https://www.gamedeveloper.com/design/a-closer-look-at-hot-wheels-unleashed-2---turbocharged-track-builder> |
| HW2 S6 | <https://gamerant.com/hot-wheel-unleashed-2-turbocharged-all-best-tracks/> |
| RV S2 | <https://www.revoltworld.net/dl/market2/> |
| RV S3 | <https://www.revoltworld.net/dl/muse2/> |
| RV S4 | <https://www.revoltworld.net/dl/nhood1/> |
| RV S6 | <https://steamcommunity.com/sharedfiles/filedetails/?id=2842064840> |
| TM T1 | <https://doc.trackmania.com/play/what-is-totd/> |
| TM T2 | <https://en.wikipedia.org/wiki/Trackmania_(2020_video_game)> |
| TM T3 | <https://en.wikipedia.org/wiki/Deep_Dip> |
| TM T8 | <https://trackmania.exchange/api/maps?count=5&name=Midnight%20Metropolis&fields=MapId,Name,Length,Authors,AwardCount,Tags,Difficulty,Medals.Author,Medals.Gold,Medals.Silver,Medals.Bronze,Laps,TrackValue> |
| TM T11 | <https://www.trackmania.com/news/2079> |
| AL S1 | <https://apps.apple.com/us/story/id1441913825> |
| AL S3 | <https://asphalt9.info/asphalt9/game-mode/tracks/> |
| AL S10 | <https://mobilematters.gg/asphalt-9/asphalt-9-devs-reveal-new-greenland-track> |
| GRID | <https://trueachievements.com/n48794/grid-legends-review> and <https://www.gtplanet.net/grid-legends-review-20220225/> (both search summary only; the file does not say which) |
| FH5 S3 | <https://guides4gamers.com/forza-horizon-5/pois/street-racing-events/> |
| TC S7 | <https://80.lv/articles/interview-ubisoft-transformed-the-crew-motorfest-into-an-rc-playground> |
| TC S13 | <https://www.thesixthaxis.com/2023/07/19/the-crew-motorfest-preview-beta/> |
| BP S1 | <https://en.wikipedia.org/wiki/Burnout_Paradise> |
| BP S6 | <https://www.thesixthaxis.com/2018/03/16/how-burnout-paradise-remastered-preserves-its-arcade-brilliance/> |
| BP S11 | <https://www.psu.com/review/2782/Burnout-Paradise-Review> (candidate page, exact attribution unconfirmed) |
| NFS S12 | <https://guides4gamers.com/need-for-speed-unbound/pois/speedruns/> |
| DiRT D2 | <https://www.worthplaying.com/article/2020/7/15/news/120627-dirt-5-all-reveals-features-and-game-modes-screens-trailer/> |
| DiRT D4 | <https://gamingbolt.com/dirt-5-gameplay-video-highlights-off-road-path-finder-events> |
| DiRT D8 | <https://playday.one/2020/11/02/dirt-5-review-dirty-racing> |
| DiRT D9 | <https://hookedgamers.com/pc/dirt_5/review/article-2217.html> |
| WF W1 | <https://culturedvultures.com/?p=114376> |
| WF W2 | <https://pingperfect.com/knowledgebase/318/Wreckfest--List-of-maps.html> |
| WF W3 | <https://www.motorsport-total.com/games/news/wreckfest-massives-juni-update-mit-vielen-verbesserungen-17062802> |
| WF W4 | <https://www.modsgaming.us/load/wreckfest/news/update_bug_fixes_tweaks_bonebreaker_valley/115-1-0-6168> |
| WF W6 | <https://gamespot.com/articles/wreckfest-season-1-ends-with-new-free-tracks-and-t/1100-6479449/> |
| F1 Mon | <https://f1chronicle.com/circuit-de-monaco-technical-guide/> |
| F1 Suz | <https://www.formula1.com/en/latest/article/circuit-guide-everything-you-need-to-know-about-the-suzuka-circuit.2BbgsRdkeux78UBGbmYiZV> |
| F1 Aut | <https://www.autosport.com/f1/news/147294/zandvoort-banking-twice-as-steep-as-indianapolis> |
| F1 CT | <https://www.carthrottle.com/news/f1-25-will-have-reverse-tracks> |
| GT7 Jal | <https://jalopnik.com/this-video-puts-gran-turismo-7s-grand-valley-transforma-1850150272> |
| GT7 Trax | <https://traxion.gg/gran-turismo-7s-lap-time-challenge-2nd-16th-november-the-mid-night-club/> |
