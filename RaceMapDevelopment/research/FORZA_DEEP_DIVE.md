# Forza Deep Dive: Two Lessons for Office Chair Chaos

**Studied:** Forza Horizon (mainly Horizon 5 and 6) and Forza Motorsport (2023), plus real-circuit design writing that explains why Motorsport's tracks work.
**Access date for every source:** 2026-11-09
**Companion notes:** `research/games/forza-horizon-5.md` and `research/games/forza-motorsport-2023.md` hold course-by-course detail. This file does not repeat them. It extracts the design reasoning and turns it into rules.

## Limits of this research

- I cannot watch video and did not play these games. Everything comes from written sources.
- Many pages refused automated access. The source list at the end marks each one as "opened" or "search summary only". A search summary is weaker evidence, and I say so where it matters.
- Lap and race times below are labelled as casual estimates, benchmarks or records. No Forza Horizon time here is a world record.
- Described at the level of principles. No layout, corner sequence or asset should be copied from anything named here.

**Tags:** [VERIFIED] official or documented source. [RECORD] leaderboard or measured time. [OPINION] critic or player view, with whose. [INTERPRETATION] my design reading.

## The short version

**Horizon teaches arrival.** A race feels like a journey when the player sees a place before reaching it, feels the world change on the way, and finishes somewhere that means something. Length is not the cause. Horizon's own short sprints cross three or four environments.

**Motorsport teaches consequence.** A corner is interesting because of what it does to the next corner. Good circuits link corners so that one early decision is paid for or rewarded several seconds later.

**The biggest finding for chairs is about scale.** Measured chair numbers show three things that change how the Motorsport lessons apply:

1. A chair stops from full speed in 1.4 to 1.9 m, so car-style braking zones barely exist.
2. On the current 5.6 m lane, a plain 90-degree corner can be taken with almost no speed loss if the run-in is about 8 m. It is not really a corner.
3. A steady turn does not tip the chair in the baseline. Risk has to come from walls, thresholds and drops, not from turning hard.

Section 6 gives numbers for all of this.

---

## 1. Selection method

No authoritative "top" list of Forza tracks exists. I chose what to study using: popularity, reception, distinctiveness, level-design quality, spectacle, replayability, variety, influence and relevance to office-chair racing. I weighted **how much design reasoning is documented** and **chair relevance** above popularity, because a famous track with no written explanation teaches little when video is unavailable.

| # | Item studied | Main criteria | Written evidence |
|---|---|---|---|
| 1 | Horizon 5 Mexico biome map | Variety, influence, sense of place | Opened, official |
| 2 | Horizon 5 opening drive | Spectacle, journey in miniature | Opened, press |
| 3 | Horizon 5 point-to-point sprints | Variety in short distance | Opened, fan directory |
| 4 | Horizon 5 compact laps | Relevance to small spaces | Opened, fan directory |
| 5 | The Goliath (Horizon 5) | Fame, contrast case | Opened, guide |
| 6 | Showcase events (series) | Spectacle, presentation | Opened, critic |
| 7 | Horizon Rush (Horizon 6) | Replayability, relevance | Opened, developer via press |
| 8 | Horizon 4 compressed Britain | Use of geography | Search summary only |
| 9 | Maple Valley (Motorsport) | Series icon, deceptive difficulty | Opened, critic plus official |
| 10 | Fujimi Kaido (Motorsport) | Best developer documentation | Opened, official |
| 11 | Segment scoring (Motorsport) | How the game measures skill | Opened, press |
| 12 | Driving line and track-limit display | Line clarity | Search summary only |
| 13 | Corner priority theory | Sequencing | Opened, race school |
| 14 | A linked corner chain (Suzuka first sector) | Flow, consequence | Opened, driver account |
| 15 | A blind descending complex (Laguna Seca) | Risk, elevation | Opened, circuit's own page |
| 16 | FIA Appendix O | Width, gradient, starts | Opened, regulation text |
| 17 | FIA Karting licence criteria | Small-track proportions | Opened, regulation text |
| 18 | Overtaking design arguments | Overtaking | Opened, designer interviews and critics |
| 19 | McMillan's racing-track metrics | Game-specific geometry | Opened, published feature |

Items 13 to 19 are not Forza content. I found little written by Forza Motorsport's developers about why corners work, so these fill that gap. Real circuits appear only to illustrate general principles.

---

## 2. The Horizon lesson: place and journey

### 2.1 Environmental variety

- [VERIFIED] Horizon 5 has 11 biomes on a map about 1.5 times the size of Horizon 4's. Creative director Mike Brown framed the goal around diversity and contrast rather than size alone (S1).
- [VERIFIED] Each biome has its own driving identity as well as its own look. The sand desert offers dunes and long straights. Swamp shallows have mangrove roots that can be smashed through, changing the route. Farmland has fences to break. The canyon has hoodoo rock formations found nowhere else (S1).
- [VERIFIED] The official description says the canyon has more echoes than any other biome, and that the city echoes too (S1). So sound is part of a biome's identity.
- [VERIFIED] Seasons alter biomes differently. One lake dries up in winter and opens shortcuts (S1).
- [INTERPRETATION] A Horizon biome is a bundle: look, sound, surface, one signature prop behaviour. A chair map's "place" needs the same bundle. Recolouring a corridor does not count as a new place.

### 2.2 Long-distance landmarks

- [VERIFIED] The volcano is the only snow location and sits beside the living desert, and its summit route gives views far across the world (S1). The official text says it rewards players "by seeing way off into the horizon" (S2).
- [VERIFIED] In Forza Motorsport's fictional Fujimi Kaido, the neighbouring circuit is visible from the summit, road signs point to it, and at night its timing-tower beam can be seen (S3). Motorsport's own best sense-of-place example uses the Horizon trick.
- [VERIFIED] McMillan's track metrics argue that limited sightlines make players anxious and open views let them plan and feel in control. He notes that a climb hiding the road followed by an open descent creates what he calls "vista moments" (S9).
- [INTERPRETATION] A landmark does two jobs: it promises a future place and it orients the player. Indoors, the distance is shorter but the job is the same. Glass partitions, atriums, mezzanines and skybridges let a player see a place 10 seconds before reaching it.

### 2.3 Terrain transitions

- [VERIFIED] The Horizon 5 opening runs from a snowy volcano, to dusty tracks with an incoming dust storm, to jungle, then to the coast and the festival, in about eight minutes (S5). A second report says just under ten minutes (S6, search summary only).
- [VERIFIED, low confidence] A search summary attributes to art director Don Arceta a concern that biomes must blend naturally because players can see across much of the map (S7). I could not find this on any page I opened. Three pages I opened on the topic did not contain it (S1, S2, S8).
- [VERIFIED] Fujimi Kaido splits its route by altitude: tended village gardens, dense lower forest with tree tunnels, upper forest with wider views, then a dry treeless summit (S3). The article does not explain how zones blend.
- [INTERPRETATION] Two kinds of transition show up. A **gradient** change is slow and physical, like Fujimi's altitude. A **threshold** change is sudden and theatrical, like a plane drop or going underground. Interiors favour thresholds, because a door is a free, believable cut between places.

### 2.4 Route readability

- [VERIFIED] McMillan recommends separating corners with landmarks or iconic features so that players can memorise a circuit, calling these punctuation (S9).
- [VERIFIED] Fujimi Kaido has five tunnels, each with a mascot sign at its entrance identifying which tunnel you are in (S3).
- [VERIFIED, low confidence] A review aimed at deaf players lists waypoint markers, driving lines and race checkpoints as carried over between Horizon games (S10, search summary only).
- [OPINION: forum posters] Route Creator users warn that checkpoints get unreliable when a course crosses or doubles back on itself unless they are spaced far apart (S11, search summary only).
- [INTERPRETATION] Horizon can afford thin guidance because a real road tells you where to go. An office has no road. Floor colour, carpet edges, ceiling lights and signs must do that job. Any self-crossing chair map needs its route markers tested carefully.

### 2.5 Use of geography

- [VERIFIED, low confidence] Press coverage of Horizon 4 describes Britain as heavily condensed and stylised, with attractive regions stitched together; one outlet compared it to a greatest-hits album (S12, search summary only).
- [VERIFIED] Horizon 5 routes are built from the journey the land suggests. Directory entries describe a route from canyon through forest to coast (Canon Run, 4.9 mi), and one from jungle past ruins to swamp to beach (Gran Pantano Sprint, 5.9 mi, S22). Another drops from high ground to a river and ends in alternating hairpins (Jungle Descent, 4.7 mi) (S13).
- [INTERPRETATION] A building has a geography too, and it is vertical and functional: loading dock at the bottom, executive floor at the top; public lobby at the front, service corridors behind. Using it gives a route logic the player understands without being told.

### 2.6 Spectacular starts and finishes

- [VERIFIED] Horizon 5 opens with a vehicle leaping from a plane onto a snowy volcano, and ends the sequence at the Horizon Festival (S5).
- [VERIFIED] Named directory finishes are destinations: on top of a large bridge (The Marathon, 18.0 mi), at a jungle airstrip (Cruce Del Valle, 5.5 mi), at the festival itself (Festival Gatecrash, 5.0 mi) (S13).
- [VERIFIED] Tunnel Run goes underground in Guanajuato, then surfaces and crosses back through town, 3.5 mi (S13).
- [INTERPRETATION] A finish line should be a place you were trying to reach. A line painted across the floor of the room you started in is the weakest possible ending.

### 2.7 Sense of place

- [VERIFIED] Art director Don Arceta describes reference gathering and photogrammetry to make players feel present (S1).
- [VERIFIED] Turn 10 described Fujimi Kaido as "a love letter to Japan" (S3).
- [OPINION: GamingBolt, reviewing Horizon 6] Tokyo's recognisable landmarks give a strong sense of place, and the map's regions stay exciting to enter (S14).
- [OPINION: other Horizon 6 critics] Not all critics agree. One wrote that the game never quite immerses you in Japanese culture (S15, search summary only).
- [INTERPRETATION] Sense of place comes from specific things being in specific places. "An office" is generic. A cafeteria with one absurd vending machine, a named departmental rivalry and a noticeboard gag is a place. These are also cheap to build.

### 2.8 Freedom

- [VERIFIED] Horizon 5's arid-hills lake opens shortcuts when it dries, and swamp roots can be smashed to change the route (S1).
- [VERIFIED, low confidence] A Horizon 2 guide notes checkpoints can be far enough apart to cut across country (S16, search summary only).
- [INTERPRETATION] Horizon's freedom is mostly the freedom to choose **between checkpoints**. For a chair race, the useful version is a large room with two distant gates and no fixed path between them. That gives a free-choice moment without losing the player.

### 2.9 Event presentation

- [VERIFIED] Showcases pit a vehicle against something it should not be racing: trains, planes, hovercraft, balloons (S17). Horizon 5's list includes a cargo plane, a hovercraft, monster trucks and a jet fighter (S18, search summary only).
- [OPINION: Traxion] Their appeal is an unusual matchup, a dramatic setting and an iconic vehicle, with many building to a final dash (S17).
- [VERIFIED] Horizon 6 level design director Tom Dillow said telemetry showed most Showcases were played once and left, and that with those events "there's no incentive to return" (S19).
- [VERIFIED] Horizon Rush was the response: obstacle courses against a timer, replayable, co-op and competitive, and easy to learn but hard to perfect by Dillow's description. They are less spectacular than Showcases (S19).
- [VERIFIED] The Horizon 6 dockyard course runs from a rooftop through shipping containers, across an off-road section, to warehouses. The team drew courses on paper, built them first, then built each location around the course (S19).
- [OPINION: GamingBolt] Rush courses were well built and technically demanding, and Showcases remained a highlight (S14).
- [INTERPRETATION] This is the single most useful Horizon finding for us. A course in several small connected places, about the scale of a building, is what Playground itself chose for replayable events. And course first, setting second is the right order for a chair map too. Spectacle and replayability pull in different directions, so a map should be clear about which one it is buying.

### 2.10 Horizon times

| Event | Time | Type |
|---|---|---|
| Horizon Mexico Circuit | About 1:15 per lap, 3 laps (S20) | [OPINION] Guide estimate, pace not stated (downgraded in audit) |
| The Goliath | About 15 min, one lap of about 34 mi (S21) | [OPINION] Guide estimate, car class and pace not stated (downgraded in audit) |
| The Goliath | 10:30 to 11:30 in a top-class car (S21) | [OPINION] One reader comment (start of range corrected in audit) |
| Opening sequence | About 8 min (S5), not a race | [VERIFIED] Press report |
| World records | Not verified | |

[VERIFIED] Compact events exist in the 1.2 to 2.5 mile range with 3 laps: Bola Ocho (figure-eight with a hill crossover), Cathedral (through and beneath narrow streets), Arch of Mulegé (through a landmark arch, ending on a riverbank straight) (S22). Their lap times are not verified.

---

## 3. How can a short office-chair race feel like a journey through several exciting places?

**Direct answer:** Stop measuring a journey in distance. Measure it in **places seen, places entered and one place reached**. A 1:45 race can hold 7 to 9 distinct places if each has its own look, sound, floor and one memorable behaviour, if each place shows the next one before you get there, and if the race ends somewhere the player spent the race looking at.

All of section 3 is [INTERPRETATION], built on the evidence in section 2.

### The arithmetic

- Horizon's opening spends about 2 minutes per place, by my division of about 8 minutes across 4 places (S5). A chair race cannot do that.
- At measured cruise speed (4.5 to 5.2 m/s), 10 to 14 seconds covers roughly 45 to 70 m. That is a room with a corridor, enough to establish a place and leave it.
- Under 8 seconds, a place tends to read as decoration. Over about 18 seconds, it starts to read as "the level".

### Eight moves that create the feeling

1. **Foreshadow every place.** Each section shows the next one through glass, a doorway, a stairwell void or a window. Horizon's volcano and Fujimi's distant circuit do this at kilometre scale. Indoors, 30 m of sightline buys about 6 to 7 seconds of anticipation.
2. **Change at least three things at each boundary.** Pick from floor material, light colour, ceiling height, width, room sound and prop family. Sound is cheap and Horizon treats it as a biome trait.
3. **Use doors as transitions.** Fire doors, elevator lobbies, airlocks and turnstiles are believable hard cuts. They let two very different art sets sit side by side.
4. **Compress, then release.** A corridor of 2.6 to 3 m opening into a tall room of 8 m or more creates a feeling of speed that the chair's physics cannot.
5. **Follow the building's logic.** Go from the loading dock upward, or from public areas to forbidden ones. A route with an implied story ("we are heading for the corner office") gives the whole race a direction.
6. **Reveal once, at a height change.** A short climb that hides the view, then a sudden open vista, is the indoor form of McMillan's vista moment.
7. **Make the finish a destination.** The player should have seen the finish place earlier from far away, or been told about it at the start.
8. **Give each place one behaviour that belongs to it.** Horizon's swamp has smashable roots. A server room could have cable bundles across the floor. A cafeteria could have trays and sliding chairs. Avoid five kinds of clutter everywhere.

### The format problem

Three laps of one loop works against a journey, because by lap 3 nothing is new. There are three ways to deal with it.

| Format | How it works | Journey strength | Best for |
|---|---|---|---|
| Point-to-point | One route, 7 to 9 places, about 1:45 | Strongest | Signature and finale maps |
| Growing lap | Lap 1 uses the core; later laps open new rooms or floors | Strong | Mid-game maps |
| Rich loop | 3 laps, 3 or 4 places per lap, each about 8 to 12 s | Moderate | Default, quick races |

For a rich loop, the race still needs a change over time. The building can react: lights go out in the last lap, sprinklers start, a door that was closed opens onto a final dash.

### A timing template for a 1:45 point-to-point race

This is a beat structure, not a map. Any workplace can fill it.

| Time | Beat | Purpose |
|---|---|---|
| 0:00 to 0:10 | Launch place, destination visible far away | Promise the ending |
| 0:10 to 0:22 | Wide room, easy sweeping turns | Spread the pack, teach the mood |
| 0:22 to 0:34 | Compressed service space | First contrast, tension |
| 0:34 to 0:48 | Release into the biggest room so far, free-choice crossing | Freedom moment |
| 0:48 to 1:00 | Technical chain of linked turns | Skill test |
| 1:00 to 1:10 | Quiet stretch with a view of the destination | Recovery, renewed promise |
| 1:10 to 1:25 | Strange place, the map's comic centrepiece | Memory |
| 1:25 to 1:40 | Final climb or run-up, overtaking space | Climax |
| 1:40 to 1:45 | Arrival at the destination | Payoff |

The quiet stretch at 1:00 is deliberate. 34BigThings' advice for Redout is to separate tense sections with recovery stretches so the pacing has room to breathe (S23).

### Spectacle, within reason

A race against something that is not a chair is a Showcase-style structure and can be applied freely: a floor-polishing machine, a mail cart on a fixed route, an elevator that the player races between floors. Use it for one-off events. Use timed, medal-based courses in several small connected places for replay value, as Horizon Rush does.

---

## 4. The Motorsport lesson: consequence

### 4.1 What Forza Motorsport itself shows

- [VERIFIED] Each track has a few timed zones. Inside one, the game scores the player from 1.0 to 10.0 against an estimate of what the car could do, and going off track can lower that score (S24). The source is a press guide, not an official manual.
- [VERIFIED, low confidence] A corner-focused practice system has the player re-run trickier corners against their own best (S25, search summary only).
- [VERIFIED, low confidence] The suggested line can be set to full, braking only or off, and a track-limit ribbon can be displayed (S26, search summary only). Forum users rate the ribbon highly for learning corners, and report the braking line can sometimes be wrong (S26).
- [VERIFIED] Turn 10 rebuilt Fujimi Kaido's surroundings but aimed to keep each of its 144 turns faithful to the older version, because fans valued the layout. Even pit lane placement was debated to protect it (S3).
- [OPINION: Traxion] Maple Valley is deceptive. Its long opening right-hander punishes impatience, small bumps act like chicanes at speed, and the last right-left-right can be one corner on a precise line. The grip limit always seems further away than it is (S27).
- [RECORD] Maple Valley full circuit target, 1:54.859 in a 1970 Corvette ZR-1, set by pro driver Jamie Chadwick for a Rivals event (S28). A benchmark, not a world record or casual time.
- [INTERPRETATION] A track's value is the sum of a few named, repeatable tests. Turn 10's refusal to touch Fujimi's corners shows how much a learned line is worth to players.

### 4.2 Corner sequencing

- [VERIFIED] Race schools commonly sort corners into three kinds: those leading onto a straight, those at the end of a straight, and those linking other corners. Priority goes to the first kind, then the second, then the third (S29).
- [VERIFIED] Where corners are linked, a driver may deliberately compromise the first corner to get the second right (S30, search summary only; S31 says the same for karts).
- [VERIFIED] Takuma Sato described one corner exit as setting the time for a whole sector, followed by a chain of bends requiring rhythm, where a mistake is hard to recover from (S32).
- [VERIFIED] F1 Chronicle describes designers placing corners in pairs so a defensive line into one weakens the next (S33).
- [INTERPRETATION] Sequencing is the design of delayed consequences. A corner matters because the next corner remembers it.

### 4.3 Risk and reward

- [VERIFIED] Laguna Seca's own page gives the Corkscrew a drop of 59 ft across about 450 ft of track, steepest at 18 percent (S34). Wikipedia cites its blind crest and apex on the uphill approach (S35, search summary only).
- [VERIFIED] Hermann Tilke has said it is hard to build error-provoking corners for F1, because top drivers rarely make the mistakes (S37; S36 says only that the drivers rarely err and his team looks for ways to let them).
- [VERIFIED] FIA guidance asks that gradient changes be avoided in high-speed braking, curved sections and where acceleration is strongest (S38).
- [VERIFIED] McMillan says narrow shoulders make clipping an edge a riskier choice, and missing a clipping point costs speed and creates a passing chance (S9).
- [INTERPRETATION] Real circuits avoid stacking hazards for safety reasons. Games can stack them on purpose, once, in a labelled place. A crest plus a drop plus a turn is the kind of combination the FIA steers away from, which is why it is memorable.

### 4.4 Racing-line clarity

- [VERIFIED] FIA Appendix O says the designer must base calculations on the actual trajectory of the fastest cars, not the geometric layout, noting that the real line shortens straights and lengthens curves (S38).
- [VERIFIED] McMillan describes entry, clipping and exit points giving a circuit a rhythm the player can memorise (S9).
- [OPINION: Sidepodcast] Drivers who can see a corner exit can plan a line, while blind exits force a guess about a rival's room (S39).
- [INTERPRETATION] Draw the racing line first and the walls afterwards. This matches both the FIA's instruction and Horizon 6's course-first process.

### 4.5 Corner radius

- [VERIFIED] McMillan: difficulty rises as the angle between entry, clipping and exit points grows more acute, or the distance between those points shrinks. Compound corners that tighten favour lighter cars, and those that open favour heavier, more powerful cars (S9).
- [VERIFIED] McMillan's heuristics for arcade tracks: keep speed variation within about 30 percent either side, and have corners tighten progressively (S9). His telemetry comparison found arcade tracks vary speed least and Gran Turismo 5 most (S9).
- Not verified: an FIA minimum corner radius. The only rule I found is a definition: for start-line purposes a corner is at least 45 degrees with a radius under 300 m (S38). A forum claim of a decreasing-radius rule (S40, search summary only) did not appear when I searched the 2023 text.
- [INTERPRETATION] Radius sets the speed. Deflection angle and what follows set the difficulty. Section 6 shows this holds strongly for chairs.

### 4.6 Braking zones

- [VERIFIED] Tilke's basic recipe for passing: "The simplest way is a long straight followed by a sharp corner" (S36). Tight corners and hairpins give a large braking zone (S39).
- [VERIFIED] F1 Chronicle says the important factor is the difference in speed going into a braking zone, more than corner count (S33).
- [INTERPRETATION] This does not transfer. See section 5. Chair braking takes about 0.7 seconds, so there is no zone to race in.

### 4.7 Track width

- [VERIFIED] FIA Appendix O: new permanent circuits should be at least 12 m wide. Width changes should be gradual, no more than 1 m per 20 m. The grid should be at least 15 m wide and stay so through the exit of the first corner (S38).
- [VERIFIED] Real circuits vary widely, for example 10 to 12 m at Monza and 14 to 22 m at Bahrain, usually wider at key passing points (S41).
- [VERIFIED] FIA karting licences require 6 to 8 m width, by grade (S42).
- [VERIFIED] McMillan suggests lanes of about 1.6 vehicle widths, shoulders of 50 to 75 percent of a vehicle's width, and notes that wider corners forgive more and let experts carry more speed (S9).
- [VERIFIED] RaceFans argues width is only one factor, with lines, wake and tyres mattering as much or more (S41).
- [OPINION: F1 Chronicle] Designers add width where cars must merge or enter fast corners (S33).

### 4.8 Overtaking

- [VERIFIED] In 2010, Tilke favoured a slow corner before a straight, because modern downforce stops a following car staying close through fast corners. He said his "first priority is: is a good race possible there?" (S37).
- [OPINION: Sidepodcast] Disagrees: a mid-to-high speed corner before a straight keeps a chaser close, whereas hairpins before straights let cars bunch then pull apart (S39). It adds that hairpins allow a cutback if the attacker runs wide, and that outside walls remove that option (S39).
- [INTERPRETATION] Tilke and his critic disagree on the answer but agree on the question: what happens just before the straight (S37, S39).
- [VERIFIED] McMillan says alternating straights and corners gives slower cars catch-up chances (S9).
- [INTERPRETATION] The disagreement is about aerodynamic wake. Chairs have none, so the question gets simpler: only exit speed and position matter.

### 4.9 Flow between sections

- [VERIFIED] Tilke noted that a complex sequence needs long approach and exit distances to work (S37). FIA karting rules cap the longest straight at 150 to 200 m on circuits of at least 800 to 1100 m (S42), so about a fifth of the lap at most.
- [VERIFIED] McMillan treats straights as punctuation, and says straights should be arranged so a player cannot badly overshoot the ideal entry speed. Long straights into tight corners should be preceded by easier corners that shed speed (S9).
- [INTERPRETATION] Flow comes from each section delivering the player at the speed the next section expects.

### 4.10 How design reveals skill

- [VERIFIED] McMillan describes needle-threading corners, with a wide entry and a perceived narrow exit, used to make players feel skilled. He also separates actual difficulty from perceived difficulty (S9).
- [VERIFIED] Forza's segment zones score individual sections, and Rivals events compare whole laps (S24, S28).
- [INTERPRETATION] A track reveals skill when three things are true. The ideal action is visible. The result shows up soon afterward. And the difference between a good and bad attempt is big enough to feel. A short straight after a corner is the classic way to show the result.

---

## 5. Scale translation: car circuit to office chair

Measured chair figures come from the project's own `evidence/chair_lab_baseline.md` (2026-11-09, three chairs tested). The 5.6 m race lane and the 1:34 to 1:51 race range come from project notes. These figures will change whenever physics is tuned, so re-run the arithmetic if they do. [VERIFIED: project measurement.]

| Quantity | H01 Mesh | H02 Gaming | H03 Recliner |
|---|---|---|---|
| Footprint with rider | 0.74 m | 0.78 m | 1.08 m |
| Cruise speed, push held | 4.49 m/s | 5.18 m/s | 4.56 m/s |
| Time to 4 m/s | 3.2 s | 2.7 s | 3.0 s |
| Brake distance from cruise | 1.4 m | 1.9 m | 1.4 m |
| Brake time | 0.62 s | 0.74 s | 0.64 s |
| Coast to stop | 13.2 m | 22.1 m | 15.3 m |
| Radius at full steer | 0.7 m | 1.0 to 1.1 m | 2.2 to 2.8 m |
| Radius at half steer | 2.3 to 2.5 m | 3.0 to 3.8 m | 6.0 to 8.5 m |
| Settled speed at full steer | 1.3 to 1.4 m/s | 1.4 to 1.8 m/s | 2.3 to 2.8 m/s |
| Hairpin from 5 m/s, width used | 1.6 m | 2.2 m | 5.9 m |
| Hairpin exit speed | 1.0 m/s | 1.9 m/s | 2.8 m/s |
| Maximum tilt in a steady turn | 1 degree or less | 1 degree or less | 1 degree or less |
| Impact that ejects the rider | 2.6 m/s | 2.6 m/s | 3.4 m/s |
| Safe ledge drop at 4 m/s | up to 0.5 m | up to 0.5 m, 46 degree tilt at 0.5 | up to 0.5 m |
| Drop that ejects | 0.75 m | 0.75 m | 0.75 m |

What this means ([INTERPRETATION] unless tagged):

| Car-circuit idea | What happens at chair scale |
|---|---|
| Long braking zone | Barely exists. Stopping takes about two chair lengths and under 0.75 s |
| Late braking to pass | Almost no room to out-brake anyone |
| Aerodynamic wake | None. Any slipstream would have to be an invented game rule |
| Top-speed straight | 4 m/s is reached in 6 to 7 m. Long straights are just waiting |
| Exit speed | Survives and matters most |
| Tipping in corners | Not produced by steady turning in this baseline |
| Crest or drop | Strong, cheap risk, but small heights only |
| Width in car widths | A 5.6 m lane is 5.2 to 7.6 chairs wide, similar to the FIA's 6 car widths (12 m for a roughly 2 m car, S41) |

**The worth of a good exit.** I integrated the measured acceleration curves. A chair leaving a corner at 2.4 m/s instead of 1.4 m/s gains 0.33 to 0.45 seconds, which is about 2 m, roughly two chair lengths. Nearly all of that gain is banked within 8 to 12 m of straight. A longer straight adds almost nothing. This is my arithmetic, using linear interpolation between measured points. It is the most important number in this file for overtaking design.

---

## 6. Geometry and flow rules for a slow office chair

All rules here are [INTERPRETATION]: they combine the sources above with the chair measurements. Treat them as starting values for playtesting and bot runs. They use no real circuit's shape.

### 6.1 Corner speed by radius

The steady-turn data fits a lateral limit of about 3 m/s² (values ranged from about 2.1 to 3.9). The speed a chair can hold is therefore about the square root of 3 times the radius.

| Line radius | Speed held | Loss from cruise | Name | Use |
|---|---|---|---|---|
| 8 m or more | Cruise | None | Sweep | Flowing sections, H03 needs about 8.4 m |
| 4 to 7 m | 3.5 to 4.6 m/s | Up to about 30% | Lean corner | The main corner type |
| 2 to 3.5 m | 2.4 to 3.2 m/s | 35 to 50% | Tight corner | One or two per lap |
| Under 1.5 m | 2 m/s or less | 55 to 70% | Pivot | Rare events only |

**Rule 1.** Keep most of a lap within McMillan's 30 percent band, meaning a line radius of about 4 m or more. Full-lock pivots are punctuation, not vocabulary.

### 6.2 Width and deflection decide difficulty

The biggest arc a chair can drive through a corner, from outside edge to inside apex to outside edge, is the inner radius plus usable width divided by (1 minus the cosine of half the deflection angle). Usable width is the lane width minus the chair's footprint. This is ordinary geometry and it assumes enough run-in.

Line radius in metres, 0.5 m inner radius, for H02 (H03 is about 5 to 15 percent lower):

| Lane width | 60 deg turn | 90 deg | 120 deg | 150 deg | 180 deg |
|---|---|---|---|---|---|
| 3.0 m | 17.1 | 8.1 | 4.9 | 3.5 | 2.7 |
| 4.5 m | 28.3 | 13.2 | 7.9 | 5.5 | 4.2 |
| 5.6 m | 36.5 | 17.0 | 10.1 | 7.0 | 5.3 |
| 8.0 m | 54.4 | 25.2 | 14.9 | 10.2 | 7.7 |

For a 90-degree corner, the arc needs a run-in and run-out about equal to its radius. In practice the room will set the limit, not the width.

**Rule 2. A 90-degree corner in a wide lane is not a corner.** With 8 m of run-in, a 3 m lane already allows an 8 m arc, which is full cruise. Most offices are all 90-degree corners, so this is the main trap in the setting. To make a right angle matter, do one of these:
- cut run-in and run-out to under 5 m
- narrow the lane to under about 3 m
- link it to another corner within about 2 seconds
- obstruct the apex or the exit with a prop

**Rule 3. Prefer deflection of 120 to 180 degrees for skill corners.** Use U-turns around islands (desk clusters, pillars, a reception pod). They are the corners a wide lane cannot flatten.

**Rule 4. Build wide U-turn bays.** A wide arc round a 180 in a 5.6 m lane gives about 3.9 m/s by the model, against the measured 1.0 to 2.8 m/s when turned tightly. That difference is an expert's exit gain. As a floor, H03 needs about 7 m across just to complete the turn from speed (5.9 m of path plus its footprint), H02 about 3 m and H01 about 2.3 m. The fast wide arc needs about 11 to 12 m across, meaning two standard lanes around a small island. Build for that, and light chairs get a tight inside line that heavy chairs cannot use.

### 6.3 Width targets

| Zone | Width | In chair widths (H01 to H03) | Purpose |
|---|---|---|---|
| Pinch | 2.6 to 3.0 m | 2.4 to 4.1 | Single file, tension. Keep brief |
| Standard | 4.5 to 5.6 m | 4.2 to 7.6 | Default race lane |
| Battle | 7 to 9 m | 6.5 to 12 | Passing, free choice |
| Start zone | At least 7 m through first corner exit | 6.5 or more | Start without jamming |

**Rule 5.** Do not go under about 3.5 m where two H03 chairs must get past each other. That is two of McMillan's 1.6-vehicle lanes with no shoulders. With his shoulders it becomes 4.5 to 5.1 m for H03 and 3.1 to 3.7 m for the lighter chairs.

**Rule 6.** Keep the start zone about 25 percent wider than the standard lane through the first corner's exit. This is the FIA's ratio of 15 m to 12 m.

**Rule 7. Funnel with a shallow angle.** At 15 degrees, a chair at cruise that hits the funnel wall takes an impact of about 1.2 m/s, well below the ejection value. Going from 5.6 m to 3 m at 15 degrees takes about 5 m of length. The FIA's taper of 1 m in 20 m does not fit in a building, and chairs do not need it.

### 6.4 Walls and impact

**Rule 8.** Ignoring any bounce, a wall strike at cruise reaches the ejection value at about 30 to 35 degrees for H01 and H02, and about 48 degrees for H03. Outer walls on the race line should present strikes shallower than about 25 degrees. Bounce would make real strikes harsher, so test this.

**Rule 9.** Use outer walls deliberately. Sidepodcast notes that walls on the outside remove the cutback option (S39). A soft outer zone, such as a rug or a low bumper, keeps the cutback alive.

### 6.5 Straights

**Rule 10. Straights of 8 to 14 m after a priority corner.** The exit gain is fully banked by then.

**Rule 11. Longest straight no more than about 20 percent of a lap.** That is the FIA karting proportion. A 35-second lap is roughly 120 m at my assumed 3.4 m/s average speed, so the limit is about 25 m, or 5 to 6 seconds. Longer than that, the player only presses push.

**Rule 12. First corner 12 to 20 m after the start.** Chairs need 6 to 7 m to reach 4 m/s, and the extra distance sorts the pack before contact.

### 6.6 Decisions and telegraphing

**Rule 13. Five to seven meaningful decisions per 35-second lap, about one every 5 to 7 seconds.** For comparison, Maple Valley's 12 turns in Chadwick's benchmark come to one every 9.6 seconds, but a phone race with quick sessions can run denser. Fujimi Kaido has a turn every 115 m and Maple Valley every 401 m, by my arithmetic. Maple Valley's 12 turns and 4.81 km are from the companion file.

**Rule 14. Show each decision about 3 seconds ahead, which is 12 to 15 m.** Braking takes 0.7 s, so the player's problem is reading the corner, not stopping for it.

**Rule 15. Replace the braking zone with a commit marker.** Give each skill corner a visible object or floor mark that says "last point to choose your line", placed 3 to 5 m before the apex. That is what the player will actually race against.

**Rule 16. Choose line and landmark together.** Place a distinct object at every apex and exit. McMillan's punctuation idea and Fujimi's mascot signs both show this is cheap.

### 6.7 Sequencing and flow

**Rule 17. Identify one priority corner per section.** It is the one leading to the longest straight. Polish it most.

**Rule 18. Link corners so the first must be sacrificed.** Two opposite turns close together work well. An expert takes the first slowly to take the second fast, and a novice does the reverse.

**Rule 19. Tighten through a sequence, and end on a straight or an open room.** McMillan's progressive tightening suits arcade racing and gives the player a clear escalating pattern.

**Rule 20. Use the chair differences.** Tightening chains favour light chairs like H01, opening corners favour H03 (McMillan's weight finding, S9). Include both in one lap so no chair owns the map.

**Rule 21. Rest after each hard section.** At least one sweep or straight, 3 to 5 seconds, before the next test.

### 6.8 Elevation and floor changes

**Rule 22.** Main-line drops no higher than 0.3 m. Optional risk drops up to 0.5 m. Never 0.75 m or above on a path players are meant to survive. Peak tilt at 0.5 m reached 46 degrees for H02.

**Rule 23.** Do not combine a drop with a turn on the default line. Keep such combinations for one optional, labelled risk route, as section 4.3 discusses.

**Rule 24. Bevel every floor edge.** The lab's square-ledge test, shown for H01 and H02, reports no crossing at 2 m/s at any height from 5 mm. At 5 m/s H01 tips on a 5 mm ledge. The 2 m/s rows keep their speed yet report "not crossed", which may be a test artefact, so check before relying on them. Either way, square lips on the racing line are risky.

**Rule 25.** Ramp slopes and banking were not in the lab baseline. Test these before designing around them.

### 6.9 Passing and scoring

**Rule 26. Build passing around exits.** Tight corner, then 8 to 14 m of straight, then a corner with room on the inside.

**Rule 27.** Follow a passing straight with a wide entry so a chair alongside has a real line. Mid-corner width matters more than straight width.

**Rule 28. Name two or three timed zones per map.** Forza scores a few zones per track, and a named zone gives a mobile player a goal that fits one short session.

**Rule 29. Keep layouts stable once they are good.** Change decoration or seasons, not the line. Turn 10 treated Fujimi's corners as something players owned.

**Rule 30. Line first, walls second, art last.** The FIA and Horizon 6's team agree on the first part, and it saves rebuilding art.

---

## 7. What does not translate

All [INTERPRETATION].

- Very long distance and sustained cruising. The Goliath's roughly 15 minutes would be exhausting on a phone.
- Grand vistas at real scale. Indoors, a vista is a 30 to 60 m view, and it still works.
- Car-style braking, wake and slipstream, as covered in section 5.
- Steep gradients. Fujimi's grade above 23 degrees (S3) is not a useful target for a chair on casters.
- Complete open-world freedom. Unbounded choice loses players on a phone. Bounded choice between two gates keeps the benefit.
- Real-world cultural tourism. Horizon's sense of place comes from a real country. Ours must come from invented, specific and funny workplaces.

## 8. Originality guardrails

- Use principles only: linkage, compression, foreshadowing, destination finishes. These are general design ideas.
- Do not reproduce any named corner sequence, circuit outline or set piece. No figure-eight that mimics a known circuit's shape, no mimic of a known descending complex.
- Use fictional brands and original signage. The companion file records Turn 10 doing this with vending machines in Fujimi Kaido.
- Showcase-style "race a strange vehicle" is a broad concept, but the vehicle, setting and script must be ours.

## 9. Gaps and not verified

- World-record times for Horizon events: not verified.
- Lap times for the compact Horizon laps: not verified.
- Horizon 5 "biomes must blend" statement from Don Arceta: search summary only, not found on opened pages.
- Horizon 4 map compression process: only press descriptions, and I could not open them. No developer account found.
- Horizon 6 map size: figures I saw conflict, and I found no official number. I use none here.
- Forza Motorsport official documentation for segment scoring, the suggested line, and track limits: not found. Coverage is from press and forum sources.
- FIA minimum corner radius and any decreasing-radius rule: not found in the 2023 Appendix O text.
- Kart widths and exact F1 car length: not checked. The "2 m car" figure is from RaceFans (S41).
- Companion-file correction, applied in the audit: the 2.0-mile length for Horizon Mexico Circuit comes from Guides4Gamers (S22). The Screen Rant page gives a lap time but no distance (S20).
- Chair data: three chairs only, one rider and one wheel set, in one lab run. Ramps, banking, bounce and contact between chairs were not measured.

## 10. Sources (all accessed 2026-11-09)

"Opened" means I fetched the page. "Search summary" means I saw only a search engine's summary of it.

| ID | Source | URL | Status |
|---|---|---|---|
| S1 | Xbox Wire, FH5 biomes and seasons | https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/ | Opened |
| S2 | Forza.net, FH5 biomes and seasons | https://forza.net/news/exploring-forza-horizon-5-biomes-and-seasons | Opened |
| S3 | Forza.net, Fujimi Kaido article | https://forza.net/news/forza-motorsport-fujimi-kaido | Opened |
| S4 | Unused (merged into S9) | | |
| S5 | TheSixthAxis, FH5 first eight minutes | https://www.thesixthaxis.com/?p=385367 | Opened |
| S6 | GamesRadar, FH5 intro | https://www.gamesradar.com/why-the-stunning-forza-horizon-5-intro-sequence-took-six-months-to-create | Search summary (body truncated) |
| S7 | Search result set for FH5 biomes (statement attributed to Arceta, page not identified); nearest listed: VGChartz | https://www.vgchartz.com/article/449957/forza-horizon-5-features-11-unique-biomes-new-gameplay-and-screenshots-released/ | Search summary |
| S8 | Final Weapon, FH5 biomes | https://finalweapon.net/2021/07/26/forza-horizon-5-features-11-unique-biomes-with-season-transitions-and-dynamic-weather/ | Opened |
| S9 | Luke McMillan, A Rational Approach to Racing Game Track Design, 2011; staff summary at https://www.gamedeveloper.com/design/feature-the-fundamentals-of-arcade-style-racing-track-design | https://www.gamedeveloper.com/design/a-rational-approach-to-racing-game-track-design | Opened (both) |
| S10 | Can I Play That, FH4 deaf review | https://caniplaythat.com/?p=440 | Search summary |
| S11 | Forza forums, Route Creator tips | https://forums.forza.net/t/route-creator-feature-tips-and-help/77281?page=15 | Search summary |
| S12 | GTPlanet, FH4 full map | https://gtplanet.net/heres-the-full-forza-horizon-4-map-covered-in-snow | Search summary (fetch refused) |
| S13 | Guides4Gamers, FH5 street racing events | https://guides4gamers.com/forza-horizon-5/pois/street-racing-events/ | Opened |
| S14 | GamingBolt, FH6 review | https://gamingbolt.com/forza-horizon-6-review-tokyo-drift | Opened |
| S15 | Forza Horizon 6 review round-up (critic statement, page not identified); nearest listed: CogConnected | https://cogconnected.com/?p=386045 | Search summary |
| S16 | Prima Games, FH2 beginner tips | https://primagames.com/featured/forza-horizon-2-beginners-tips-lets-hit-road | Search summary |
| S17 | Traxion, best Forza Horizon showcases | https://traxion.gg/the-best-showcase-events-in-forza-horizon/ | Opened |
| S18 | MapMaster, FH5 Showcase guide | https://mapmaster.io/games/forza-horizon-5-playstation/guides/Showcase | Search summary |
| S19 | GamingBolt, FH6 Horizon Rush and Tom Dillow | https://gamingbolt.com/?p=640080 | Opened |
| S20 | Screen Rant, FH5 races to run first | https://screenrant.com/forza-horizon-5-best-races-run-first-guide/ | Opened |
| S21 | GosuNoob, FH5 Goliath | https://www.gosunoob.com/?p=195547 | Opened |
| S22 | Guides4Gamers, FH5 road racing events | https://guides4gamers.com/forza-horizon-5/pois/road-racing-events/ | Opened |
| S23 | 34BigThings, A word on racetrack design | https://34bigthings.com/a-word-on-racetrack-design/ | Opened |
| S24 | Ginx, Forza Motorsport segment score | https://www.ginx.tv/en/?p=54970 | Opened |
| S25 | GamingBolt, corner mastery | https://gamingbolt.com/forza-motorsport-will-feature-a-more-social-corner-mastery-system-with-leaderboards | Search summary |
| S26 | Forza forums, driving lines and track limits; also https://forums.forza.net/t/braking-line-hard-to-see/536967 | https://forums.forza.net/t/make-transparency-size-of-driving-lines-and-track-limits-adjustable/640654 | Search summary |
| S27 | Traxion, best fictional racetracks | https://traxion.gg/the-five-best-fictional-racetracks-of-all-time/ | Opened |
| S28 | Forza.net, Featured Rivals, Jamie Chadwick | https://forza.net/events/featured-rivals-mobil-1-jamie-chadwick | Opened |
| S29 | Allen Berg Racing Schools, three corner types | https://www.allenbergracingschools.com/expert-advice/race-tracks-three-corners-types/ | Opened |
| S30 | Racing line, Wikipedia mirror | https://www.wikiwand.com/en/articles/Racing_line | Search summary |
| S31 | Silverstone, karting racing line | https://www.silverstone.co.uk/index.php/news/karting-explained-racing-line | Opened |
| S32 | Crash.net, Takuma Sato lap of Suzuka | https://www.crash.net/f1/feature/50259/1/takuma-satos-lap-of-suzuka | Opened |
| S33 | F1 Chronicle, how F1 tracks are designed | https://f1chronicle.com/how-are-formula-1-race-tracks-designed | Opened |
| S34 | WeatherTech Raceway Laguna Seca, track information | https://weathertechraceway.com/pages/track-information | Opened |
| S35 | Wikipedia, Laguna Seca | https://en.wikipedia.org/wiki/Laguna_Seca | Search summary |
| S36 | RaceFans, Tilke on rules and overtaking, 2015 | https://www.racefans.net/?p=301972 | Opened |
| S37 | Autosport, interview with Hermann Tilke, 2010 | https://www.autosport.com/f1/feature/3027/driven-by-design-interview-with-hermann-tilke | Opened |
| S38 | FIA, Appendix O 2023, sections 7.2 to 7.7 | https://www.fia.com/sites/default/files/appendix_o_2023_published_31.08.2023.pdf | Opened, text extracted. Audit re-fetch returned undecodable PDF data, so figures were not re-checked |
| S39 | Sidepodcast, Tinkering with Tilke's circuits | https://sidepodcast.com/post/tinkering-with-tilkes-circuits | Opened |
| S40 | Autosport forums, corners and FIA rules | https://forums.autosport.com/topic/192055-corners-that-technically-break-fia-rules | Search summary |
| S41 | RaceFans, F1 circuit widths | https://www.racefans.net/?p=292224 | Opened |
| S42 | FIA Karting, Appendix 13 licence criteria | https://www.fiakarting.com/sites/default/files/2025-11/Appendix%2013%20-%20Licence%20Criteria.pdf | Opened, text extracted. Audit re-fetch returned undecodable PDF data, so figures were not re-checked |

Project data (not web sources): `RaceMapDevelopment/evidence/chair_lab_baseline.md`; project notes for the 5.6 m race lane and the race time range.
