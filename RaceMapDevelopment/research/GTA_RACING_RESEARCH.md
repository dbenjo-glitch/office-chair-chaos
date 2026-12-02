# GTA Online racing investigation

Dedicated research for Office Chair Chaos. Access date for every source: 2026-11-09.
Companion note, narrower and earlier: `research/games/gta-online-races.md` (covers Tour de Santos and Criminal Records, which are not repeated here as full course entries).

**Purpose.** Learn why these races work, then invent original workplace maps. Nothing here is a layout to copy. Tracks are described at the level of design principles.

**Scope.** This file is about individual races (jobs), not the GTA open world. The open world only matters as the backdrop that races borrow.

**Tags.** [VERIFIED] official or documented source. [RECORD] leaderboard, Guinness or measured figure. [OPINION] player or critic view, attributed. [INTERPRETATION] my design reading. "Not verified" means I looked and could not confirm it. Source codes (S1, S2...) are listed at the end.

**Quotation.** Everything is paraphrased. No direct quotes are used.

## Research limits, read first

- I cannot watch video. Every wiki race page has a map image I could not read, so **no turn-by-turn layout is claimed anywhere in this file**.
- **No race completion time or lap time was verified for any of the 12 courses.** Fields 11 and 12 say so. In-game leaderboards are not readable from the web, and players report them as polluted by cheating (see the time section).
- The wiki race pages (gta.wiki) are community-written and most stunt pages are marked as stubs. They are good for length, laps, checkpoints and branch positions, and poor for describing what a corner feels like.
- Blocked or partial sources: two Sportskeeda articles returned HTTP 405. The GamesRadar tips article and best-races article returned only a title, so I have only search excerpts of the tips piece. An earlier note records the GTA Fandom wiki returning HTTP 402 to automated fetches, so I did not use Fandom or the mirror front-ends for it. A GTA BOOM wiki page failed to resolve.
- The session's web-search budget ran out near the end. One planned search, to settle the Dockyard Autocross play count, could not be run.

## Selection method

No authoritative top list exists. I chose 12 courses to cover the brief's four areas, weighing these criteria roughly in this order:

1. **Relevance to office-chair racing** (compact laps, indoor analogues, route choice, level changes).
2. **Level-design quality and distinctiveness** (does the course have one clear idea?).
3. **Documentation** (is there enough written evidence to say anything honest?).
4. **Variety** across street, stunt and community.
5. **Popularity, reception and influence**, only where evidence exists.
6. **Spectacle and replayability**.

Honest bias: criterion 3 favours races with fuller wiki pages. It is not a claim that these are the best 12. Most official picks have no public popularity figure that I could find.

| # | Course | Group | Core idea | Popularity evidence |
|---|---|---|---|---|
| 1 | Street Race: Up Your Alley | Official street | Alley shortcuts off a compact loop | None found |
| 2 | Street Race: The Business End | Official street | Financial district with a construction-site cut | None found |
| 3 | Downtown Underground | Official land | Multi-level figure of eight | None found |
| 4 | Double Parking | Official land | Route threaded through two car parks | None found |
| 5 | Crossing Paths | Official land | Track crosses itself twice | None found |
| 6 | Dockyard | Official land | Racing between containers and cranes | None found |
| 7 | Stunt: Over and Under | Official stunt | Two stacked levels, branch on most of the lap | None found |
| 8 | Stunt: Splits | Official stunt | Short compact-car lap built on route choice | None found |
| 9 | Stunt: Wall Climb | Official stunt | Racing up the outside of a landmark | None found |
| 10 | Stunt: Racing Alley | Official stunt | Giant knockable props on open ground | None found |
| 11 | Obstacle What? | Community | Plain jumps and blockades | **Strong but dated:** Guinness, 2015 |
| 12 | Rocket Kars | Community | Extreme-altitude suspended course | **Curation only:** contest winner, no play count |

## Main findings

1. **The most useful GTA idea for chairs is the marked secondary route.** Street races attach harder, shorter side routes to a compact loop [VERIFIED, S4]. Measured on one track, the secondary line is about 10 percent shorter than the main line [VERIFIED as listed, S6].
2. **Branches take up a large share of the lap.** By checkpoint count, branches cover about 31 to 67 percent of the lap on the four races with published data (table in Section A) [INTERPRETATION, arithmetic from S5, S7, S15, S16].
3. **Spectacle fails in specific, nameable ways:** falling with no way back, speed systems that break jumps, and contact from other players (Section B).
4. **Rockstar treats pace as something to govern.** Its own guide pairs giant ramps with speed-up and slow-down props, and offers signs and audio cues to warn of what is coming [VERIFIED, S23].
5. **Theme is cheap and effective.** Many official races get their identity from a pointed location and a joke in the title or description (Section C) [VERIFIED for the examples, S1; INTERPRETATION for the effect].
6. **Popular is not the same as recommended.** Only one community job has strong third-party numbers, and that figure is from 2015 (Section C).

---

## Section A: official street races

Land races are the base mode and many of them are compact. Lap races range from 1.19 km upward, and the longest listed point-to-point (now removed) is 18.38 km [VERIFIED, S1]. The Street Race Series, added in July 2021, is the most relevant official format: 2 to 8 players, 3 laps by default, painted grid, and secondary routes on every track [VERIFIED, S4].

| Feature in the brief | What is documented | What is not |
|---|---|---|
| **Intersections** | Crossing Paths crosses itself at two points on one avenue [VERIFIED, S12]. At least six official land races are described as figures of eight: Downtown Underground, Eight Figure Bonus, If I Were a Richman, Muscle In, Old Downtown, Taking Off [VERIFIED, S1]. | How often collisions happen at the crossings: not verified. |
| **Alleys** | Up the Back Alley runs compacts through tight alleyways, with a 4-player cap and Rank 25 unlock [VERIFIED, S11, S1]. Up Your Alley uses alleys as shortcuts [VERIFIED, S5]. | Alley widths: not verified. |
| **Parking structures** | Double Parking routes through two car parks [VERIFIED, S10]. The LSIA time trial starts in a multistorey car park [VERIFIED, S30]. A Pillbox Hill garage has a stunt jump on its roof [VERIFIED, S44]. | Whether any official race climbs a garage's internal ramps: not verified. |
| **Tunnels** | Green Machine is described as using tunnels [VERIFIED, S2]. Rockstar's enclosed tube props give 360-degree movement [VERIFIED, S23]. Downtown Underground's name implies below-grade running, but its page does not mention a tunnel [VERIFIED absence, S8]. | Any named street race built around a tunnel: not verified. |
| **Bridges and overpasses** | Bridge Too Far uses a freeway structure [VERIFIED, S2]. Bluffing passes under a pier and Lost and Found uses ramps and bridges [VERIFIED, S1]. | Bridge-specific race design: not verified. |
| **Traffic** | A host option from Off to Very High [VERIFIED, S29]. Rockstar's advice is to tell players in the description if traffic should be off [VERIFIED, S24]. | Which races are designed for traffic, and how the settings differ: not verified. |
| **Unexpected turns** | Rockstar's advice is the opposite of surprise: keep the next checkpoint easy to see, so skill decides rather than confusion, and place checkpoints just before the apex of tight corners [VERIFIED, S24]. | Specific surprise corners: not verified. |

**Reading.** Rockstar wants the player unsure which route is best, never unsure where the route goes [INTERPRETATION]. For chairs, this is the difference between a fair choice and a blind crash.

**Branch and checkpoint data** (arithmetic of mine, from S1 to S3, S5, S7, S15, S16, S17 to S21). It assumes listed lengths are per lap, which holds where a second source exists [S6], and that checkpoint counts are per lap.

| Race | Lap km | Checkpoints | Metres per checkpoint | Branch sections | Share of lap on branches |
|---|---|---|---|---|---|
| Up Your Alley | 2.46 | 26 | 95 | 3 | 31% |
| The Business End | 3.20 | 27 | 119 | 4 | 52% |
| Over and Under | 5.12 | 46 | 111 | 4 | 67% |
| Splits | 3.86 | 25 | 154 | 3 | 44% |
| Threading the Needle | 4.86 | 46 | 106 | none listed | n/a |
| Duel | 3.41 | 28 | 122 | two whole routes | not listed |
| Big M | 5.46 | 34 | 161 | two routes | not listed |
| Wall Climb | 6.41 | 38 | 169 | none listed | n/a |
| Racing Alley | 4.54 | 27 | 168 | none listed | n/a |

## Section B: stunt races

**What the mode is.** Stunt Races arrived with the Cunning Stunts update on 12 July 2016, with 16 at launch [VERIFIED, S41; S22 says 15 new races, so the count conflicts], built from new and existing props, for up to 16 players [VERIFIED, S22]. Adding one stunt prop to a land race automatically makes it a Stunt Race [VERIFIED, S23].

**Vocabulary, from Rockstar's guide and the wiki:**

- **Funnels, forks and chicanes** are track pieces for narrowing or splitting the field [VERIFIED, S23].
- **Raised tracks** add slopes, bumps and jumps above the ground [VERIFIED, S23].
- **Tubes** can circle towers or spiral downward, and take rotating gates and gaps [VERIFIED, S23]. Spinners have 2 gaps on hard and 4 on easy [VERIFIED, S22].
- **Giant ramps and quarter pipes** allow huge climbs, drops and wall rides. Rockstar warns creators to manage pace around them with speed and slowdown props [VERIFIED, S23].
- **Stoppers** at the top of drops slow the vehicle to prevent over-jumping [VERIFIED, S22].
- **Signs and PA audio cues** warn of turns, jumps and obstacles [VERIFIED, S23].
- **Stunt Targets** mark landing zones [VERIFIED, S23].
- **Dynamic props** such as giant bowling pins and footballs add chaos, and can pay RP for hitting them [VERIFIED, S23].
- **Secondary checkpoints** create divergent routes that must eventually merge before the finish [VERIFIED, S23].

**Level transitions.** Examples include a climb to cloud height followed by a long plunge (45°), a run up the outside of skyscrapers (Wall Climb), a corkscrew course above downtown with poor visibility (Downtown Loop), and a course passing through every level of the city (Threading the Needle) [VERIFIED, S2, S19]. Scale ranges from 2.78 km (Trench II) to 13.71 km (Plummet) [VERIFIED, S2].

**Community pacing advice.** GTA BOOM's guide says to put simple connecting track between flashy stunts, because a race that is all spectacle is tiring [VERIFIED as fan guidance, S25]. Rockstar's older advice agrees: use jumps sparingly, since badly placed ones disrupt flow [VERIFIED, S24].

### When spectacle becomes frustrating

| Failure | Evidence | Lesson for chairs |
|---|---|---|
| **Falling with no way back.** Most stunt sections are suspended, and a dropped player usually cannot rejoin | [OPINION, GamesRadar, search excerpt only, S27]. On Rocket Kars, falling is the most common way to die [VERIFIED as reported, S33] | Falling cannot be the normal failure. Use tips and spins that cost seconds, with immediate recovery [INTERPRETATION] |
| **Angled ramps throw vehicles off the track** | [OPINION, GamesRadar, excerpt, S27] | A chair lip should be square to the approach, or the angle should be the stated challenge [INTERPRETATION] |
| **Speed systems break jumps.** Slipstream overshoots them; catch-up penalties can stop the leader clearing long ones | [OPINION, Matt Gibbs, GTA BOOM, 2016, S26] | Never tune a set piece to a speed window that a catch-up system can move [INTERPRETATION] |
| **Catch-up punishes the leader** | [OPINION, Matt Gibbs, S26]. Hosts can now choose among catch-up settings, including Off [VERIFIED, S29] | If any assist is used, help trailing players and leave the leader alone [INTERPRETATION] |
| **Deliberate contact ruins runs** | [OPINION, Matt Gibbs, S26]. Non-Contact is now a race type, and Premium Stunt Races are non-contact [VERIFIED, S29, S22] | Bots should never camp a tipping hazard. Consider ghosting after a reset [INTERPRETATION] |
| **Hitting obstacles kills speed and lets rivals through** | [OPINION, GamesRadar, excerpt, S27] | This suits chairs well, but only if the obstacle was visible in time [INTERPRETATION] |
| **Harsh crashes drain the lobby** | Open-wheel, not stunt: Kotaku's Zack Zwiezen found most races ended with about half the starting field [OPINION, S28] | Keep attempts short, so the loser reaches the restart quickly [INTERPRETATION] |

**Conflict to note.** The wiki's general page says slipstream is disabled in Non-Contact, while its stunt page lists Premium Stunt Races as non-contact with slipstream on, as of August 2016 [VERIFIED as written, S29, S22]. The rules may have changed. Not resolved.

## Section C: community-created jobs

**Scale.** Players had created over 2.5 million jobs by February 2014 [VERIFIED as reported, S24]. Only a tiny fraction can be widely played, so discovery and curation matter as much as creation [INTERPRETATION].

**Evidence ladder, strongest first.**

| Tier | What it means | Examples | Caveats |
|---|---|---|---|
| **1. Audited popularity** | Third-party figures | Obstacle What?: 28.6 million plays, 5.1 million likes, 10 March 2015 [RECORD, S32] | Eleven years old. I cannot confirm it still leads |
| **2. Rockstar curation** | Picked by the publisher | 2016 contest winners [VERIFIED, S33]. Verified batches such as 4 Way Madness and Twists And Twirls, 2014 [VERIFIED, S40]. Community Race Series playlist, launched August 2025 at triple rewards [VERIFIED, S39] | Shows staff taste. No play counts. The S39 report names no tracks |
| **3. Community statistics** | Measured by a fan database, small sample | Most Plays 2022, PC jobs created that year: Los Santos Karting: Funky Docks, by TheRemy, 2.45k plays. Most Replayed: TheRemy's Vinewood Racetrack Oval, 2.19 replays per player. Highest Rating: YBH IDEKA City Run, 95.3% [RECORD, S36, S37] | One platform, one year. Small numbers next to Tier 1 |
| **4. One-off recommendations** | A writer's favourites | Rapid Vapid Rally, Colour Trip, Chaps Racetrack: picked explicitly on the author's enjoyment [OPINION, Toby Hogg, S35]. Terminal 66 and Little Seoul Raceway [OPINION, Sportskeeda, search excerpt only, S46] | **Not evidence of popularity** |
| **Unresolved** | Conflicting | Dockyard Autocross, credited to OpalescentFalcon. One search summary attached 1.7 million plays and 448K likes to it; a second search said the article's figures belong to other entries [S45] | Play figure: **not verified** |

**Popularity context.** The most-played job overall is Rockstar's own Tour de Santos, at 505.3 million plays on 30 March 2026 [RECORD, S31]. It is not comparable with a 2015 figure for a player job. Official jobs also benefit from early unlocks and on-map placement [INTERPRETATION].

**Creative patterns with written evidence.**

- **Route choice as the whole concept.** Meuy's Grand Line is built around many alternate routes, so players effectively choose their own path [VERIFIED as reported, S33].
- **A visual identity for memorability.** The creator of Black and Yellow aimed for a distinctive look so the track would be remembered [VERIFIED as reported, S33].
- **Mood shift within one race.** Love Canyon opens on scenery and then turns prop-heavy [VERIFIED as reported, S33].
- **A level transition as the hook.** Colour Trip uses one huge jump up to a raised colourful platform, with areas joined by tunnels [OPINION, Toby Hogg's description, S35].
- **Karting and compact formats.** GTALens collections include karting tracks and a rallycross club whose selections have laps under 1 mile and a joker lap costing 1 to 3 seconds, on about 60/40 asphalt and dirt [VERIFIED as listed, S36]. A joker lap is a mandatory longer detour, in the rallycross sense [INTERPRETATION].
- **Restraint.** Chaps Racetrack is recommended as a pure racing track with no stunts [OPINION, Toby Hogg, S35]. Players making their own content do not all want spectacle [INTERPRETATION].
- **Unexpected interactions.** Knockable props and RP for hitting them turn props into toys and leave debris for the next racer [VERIFIED for the feature, S23; INTERPRETATION for the effect].

**Thematic storytelling, mostly official.** Identity often comes from a location paired with a joke, costing no extra geometry [INTERPRETATION]. Listed examples: a sedan race past coffee shops (Caffeine Rush), a commute from a bank tower to the hills (Home In The Hills), tight laps in the financial district (Stock Market Crash), and a route ending at the airport (Business Trip) [VERIFIED, S1].

**Production rule worth copying.** A stunt race cannot be published until every route has been tested from start to finish, and any later edit requires a retest [VERIFIED, S23]. The same rule suits branch testing with the bot harness [INTERPRETATION]. The 2016 contest also set a floor of 18 checkpoints and 118 props [VERIFIED, S34].

## Section D: iconic locations and corporate translations

Corporate columns are original proposals, all [INTERPRETATION]. They borrow the function of the place, never its layout.

| Location type | GTA evidence | Why it suits racing | Corporate level idea | Chair-specific twist |
|---|---|---|---|---|
| **Business district** | Pillbox Hill is the financial centre [VERIFIED, S44]. Stock Market Crash, Panic Stations and The Business End race there [VERIFIED, S1, S3] | Dense blocks give short, readable corners | Open-plan sales floor with crossing aisles and a central atrium | Aisles cross, like Crossing Paths. Rival chairs meet side-on, where narrow footprints are most tippable |
| **Parking garages** | Double Parking [VERIFIED, S10]. Multistorey LSIA time-trial start [VERIFIED, S30]. Roof jump on a Pillbox garage [VERIFIED, S44] | Natural stacked levels, pillars, painted lanes | Staff car park under head office, climbing to ground-floor reception | A long, gentle spiral is a real gravity event on casters. Speed humps act as wobble tests |
| **Industrial areas** | Field Trip through oil fields and junkyards; Smoke Up Your Asphalt by a power station [VERIFIED, S1, S2] | Irregular clutter, strong silhouettes | Plant room and facilities basement with pipe runs and boiler bays | Cable covers and grated floors as surfaces that shake casters |
| **Airports** | Taking Off is a figure of eight on runways [VERIFIED, S14]. Taxiing has corners by a fuel tanker; Under the Wing circles a terminal [VERIFIED, S1] | Huge openness contrasted with tight terminals | Corporate travel desk and glass concourse, with luggage belts and queue barriers | Moving walkways that aid or oppose pushing. Retractable belt barriers as adjustable chicanes |
| **Rooftops** | Wall Climb up a landmark exterior [VERIFIED, S18]. Spinner loops around a tower [VERIFIED, S2]. A dedicated official rooftop race: not verified | Exposure gives instant drama | Executive roof terrace with planters, vents and a helipad | Keep the drama, remove the fall: glazed balustrades and a wind gust that nudges chairs |
| **Docks** | Dockyard [VERIFIED, S13]. Around the Docks and Over the Bridge [VERIFIED, S2]. Port has container terminal and warehouses [VERIFIED, S43] | Stacked boxes form canyons, cranes move overhead | Goods-in bay and archive store with pallet and shelving canyons | Sliding racking and pallet trucks as moving walls, sized for a chair |
| **Construction sites** | The Business End cuts through one [VERIFIED, S3]. Mile High Club is an unfinished tower in Pillbox Hill, though its page names no race there [VERIFIED, S42] | Unfinished surfaces justify ramps and barriers | Half-refitted floor with plastic sheeting, exposed floor voids, boards as ramps | Board ramps are single-file. Dust sheets block sightlines, so warnings must be visible first |
| **Storm drain** (bonus) | Down the Drain has fast loops and hairpins; Storm Drain time trial rewards precision [VERIFIED, S1, S30] | A long channel with a curved section | Service corridor with a shallow drainage cross-slope | Cross-slope turns lean into a skill. Very chair-specific |

---

## Course records

Fields 1 to 17 as requested. Lengths are from S1, S2 or S3 unless noted.

### Course 1: Street Race: Up Your Alley

1. **Course name.** Street Race: Up Your Alley [VERIFIED, S5].
2. **Why selected.** The clearest official example of alley shortcuts on a compact lap [INTERPRETATION].
3. **Environment and visual theme.** Downtown-edge streets in Textile City, Mission Row and Strawberry, with a joking description about what alleys hold [VERIFIED, S5, S6]. Spectators and parked cars line street-race circuits [VERIFIED, S4].
4. **Layout and progression.** 26 checkpoints, 2.46 km lap [VERIFIED, S3, S5]. Turn sequence: not verified.
5. **Signature moments.** Alleyway shortcuts in Mission Row [VERIFIED, S5]. Painted grid and a person starting the race [VERIFIED, S4].
6. **Major obstacles.** Spectators and parked cars, with no penalty beyond lost time [VERIFIED, S4].
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** Secondary routes between checkpoints 5 to 8, 12 to 14 and 18 to 21 [VERIFIED, S5]. Secondary line 2.22 km against 2.47 km, about 10.1 percent shorter [VERIFIED as listed, S6].
9. **How it creates speed or tension.** Every branch poses a repeated risk question, and the answer changes with traffic position [INTERPRETATION].
10. **How it separates skilled players.** Series shortcuts save seconds but are usually harder to drive [VERIFIED, S4]. Knowing which ones pay off for your line separates players [INTERPRETATION].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Lap race, default 3 laps, host can set up to 99; 2 to 8 players [VERIFIED, S4, S6].
14. **Replayability characteristics.** Three branch decisions per lap across three laps [VERIFIED for counts, S4, S5]. Tuner-class vehicles change which shortcuts work [INTERPRETATION].
15. **What Office Chair Chaos can learn.** Same 3-lap default as our current race. Add one or two side routes around 10 percent shorter that demand a tighter, more tippable line [INTERPRETATION]. For a roughly 35-second lap, a 31 percent branch share is about 11 seconds [INTERPRETATION, arithmetic].
16. **What would NOT translate.** Street width and spectators lining a road. Hitting people for no penalty is wrong for an office. A chair needs narrow gaps relative to its own stance, not car-sized alleys [INTERPRETATION].
17. **Sources and confidence.** S3, S4, S5, S6. High for format and branches. Layout not verified. Times not verified.

### Course 2: Street Race: The Business End

1. **Course name.** Street Race: The Business End [VERIFIED, S7].
2. **Why selected.** Combines two brief topics, the business district and a construction site [VERIFIED, S3].
3. **Environment and visual theme.** Pillbox Hill, Alta, Legion Square and Mission Row, themed on reckless contractors [VERIFIED, S3, S7].
4. **Layout and progression.** 27 checkpoints, 3.2 km [VERIFIED, S3, S7]. Turn sequence: not verified.
5. **Signature moments.** A cut through a construction site [VERIFIED, S3]. Exact position: not verified.
6. **Major obstacles.** Not verified on the page. Series-wide spectators and parked cars [VERIFIED, S4].
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** Secondary routes between checkpoints 2 to 6, 8 to 11, 11 to 15 and 21 to 24 [VERIFIED, S7]. Checkpoint 11 joins two consecutive branch sections [INTERPRETATION].
9. **How it creates speed or tension.** Branches cover about 52 percent of the lap, so the race is a chain of decisions [INTERPRETATION, arithmetic]. Sportskeeda called it a good challenge for aggressive drivers [OPINION, search excerpt only, S47].
10. **How it separates skilled players.** Back-to-back branches reward planning two choices ahead [INTERPRETATION].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Lap race, 2 to 8 players; series default is 3 laps [VERIFIED, S4, S7].
14. **Replayability characteristics.** Four branch sections give many route combinations [INTERPRETATION].
15. **What Office Chair Chaos can learn.** Build a refit floor where a half-finished zone is the tempting shorter option. Use the story to justify why the short route is rougher [INTERPRETATION].
16. **What would NOT translate.** Four branch sections would be too many on a short chair lap and costly to balance on phones. Heavy machinery scale does not fit indoors [INTERPRETATION].
17. **Sources and confidence.** S3, S4, S7. High for location and branches. Page is a stub. Times not verified.

### Course 3: Downtown Underground

1. **Course name.** Downtown Underground [VERIFIED, S8].
2. **Why selected.** A compact figure of eight using several vertical levels in a corporate district [VERIFIED, S8].
3. **Environment and visual theme.** Downtown Los Santos and Little Seoul, satirised as a business and surveillance hub [VERIFIED, S8].
4. **Layout and progression.** Figure of eight across multiple levels, 3.09 km lap [VERIFIED, S1, S8]. Level order: not verified.
5. **Signature moments.** A jump near the end of the lap [VERIFIED, S8].
6. **Major obstacles.** Not verified.
7. **Elevation changes.** Multiple levels stated. Heights: not verified [VERIFIED, S8].
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** Placing the jump near the end of the lap creates a final moment each lap [INTERPRETATION].
10. **How it separates skilled players.** Not verified.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Lap race, 1 to 8 players, Rank 8. Default laps: not verified [VERIFIED, S1, S8].
14. **Replayability characteristics.** Wide class list, including Compacts through Super [VERIFIED, S8]. Reappears as a Hao's Special Works variant on newer consoles [VERIFIED, S8].
15. **What Office Chair Chaos can learn.** A figure of eight lets one floor be used twice at different heights, which is efficient to build and to render. An end-of-lap feature gives each lap a closing beat [INTERPRETATION].
16. **What would NOT translate.** Road-scale level changes. Stairs and fast drops are out for casters, so a chair needs ramps, lifts or goods hoists [INTERPRETATION].
17. **Sources and confidence.** S1, S8. High for concept. **Conflict:** S8 says it was removed in 2024, while S1 still lists it as active. Times not verified.

### Course 4: Double Parking

1. **Course name.** Double Parking [VERIFIED, S10].
2. **Why selected.** The most direct official car-park race I could document [INTERPRETATION].
3. **Environment and visual theme.** Urban car parks [VERIFIED, S10]. **Location conflict:** the wiki infobox and S1 say Vespucci Canals, while the wiki's body text says Little Seoul [VERIFIED as written, S1, S10].
4. **Layout and progression.** A simple lap through two parking lots, 1.88 km [VERIFIED, S1, S10].
5. **Signature moments.** Entering and leaving the lots [INTERPRETATION]. Specifics: not verified.
6. **Major obstacles.** Not verified.
7. **Elevation changes.** Not verified. Whether either lot is multi-storey: not verified.
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** Fast road linked to confined lots creates an open-tight-open rhythm [INTERPRETATION].
10. **How it separates skilled players.** Not verified.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Lap race, 1 to 8 players, Rank 1, Compacts and Motorcycles. Default laps: not verified [VERIFIED, S10].
14. **Replayability characteristics.** Low barrier and small vehicles [VERIFIED, S10]. Long-term appeal: not verified.
15. **What Office Chair Chaos can learn.** Limit a tight course to small vehicles, as here, which fits chairs naturally. Use bays and painted lines for readable lane choices [INTERPRETATION].
16. **What would NOT translate.** Speed of a compact or bike between lots. A chair crossing open road would just feel slow, so connect the zones with short corridors instead [INTERPRETATION].
17. **Sources and confidence.** S1, S10. Medium, thin detail. Location conflict is open. Times not verified.

### Course 5: Crossing Paths

1. **Course name.** Crossing Paths [VERIFIED, S12].
2. **Why selected.** Direct written evidence of a race built on intersections [VERIFIED, S12].
3. **Environment and visual theme.** South Los Santos, around Davis [VERIFIED, S12].
4. **Layout and progression.** 2.96 km lap crossing itself at two points on Davis Avenue [VERIFIED, S1, S12].
5. **Signature moments.** The two crossings [VERIFIED, S12].
6. **Major obstacles.** Other racers at the crossings [INTERPRETATION]. S1 calls these busy intersections [VERIFIED, S1].
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** With up to 30 players, the leaders can meet the back of the pack at the crossing [INTERPRETATION].
10. **How it separates skilled players.** Timing a crossing through visible rivals [INTERPRETATION]. Not verified by a written source.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Lap race, 1 to 30 players, Rank 15. Described for coupes, but the infobox lists many classes [VERIFIED, S1, S12]. Default laps: not verified.
14. **Replayability characteristics.** Crossing outcomes differ each race, because they depend on the pack [INTERPRETATION].
15. **What Office Chair Chaos can learn.** One crossing in a short lap may be the cheapest source of chaos we can add. Side-on contact also suits our tip physics. Test it with the varied-skill bots [INTERPRETATION].
16. **What would NOT translate.** 30 players. Blind high-speed T-bones. Chairs need a slower meeting with clear sightlines across the junction [INTERPRETATION].
17. **Sources and confidence.** S1, S12. High for the crossing concept. Effects are interpretation. Times not verified.

### Course 6: Dockyard

1. **Course name.** Dockyard [VERIFIED, S13].
2. **Why selected.** A location with strong identity and natural canyons [INTERPRETATION].
3. **Environment and visual theme.** Jetsam Terminal at the Port of Los Santos, with containers, gantry cranes and a joke about union workers [VERIFIED, S13].
4. **Layout and progression.** 3.4 km lap weaving between containers and cranes [VERIFIED, S1, S13]. Turn sequence: not verified.
5. **Signature moments.** Passing container stacks and cranes [VERIFIED, S1].
6. **Major obstacles.** Containers and crane structures [VERIFIED, S1].
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** Tall stacks hide what lies ahead and frame long straights [INTERPRETATION].
10. **How it separates skilled players.** Not verified.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified. Context only: a different docks route, Elysian Island II, has a time-trial par of 1:50.0 [VERIFIED, S30]. A par is a target set for a solo run. It is neither a typical race time nor a record.
13. **Laps or race format.** Lap race, 1 to 8 players, Rank 18. Default laps: not verified [VERIFIED, S13].
14. **Replayability characteristics.** Almost all classes allowed [VERIFIED, S13]. Docks are popular with creators too, judging by many player-made dockyard jobs in a database search [VERIFIED as a search result, S45].
15. **What Office Chair Chaos can learn.** Racking or pallet canyons give strong landmarks from cheap repeated meshes, which helps phone performance. An archive store could reuse the idea [INTERPRETATION].
16. **What would NOT translate.** Road-width lanes between containers. Shipping-yard scale. Chairs need canyons only slightly wider than the chair, with soft bumpers [INTERPRETATION].
17. **Sources and confidence.** S1, S13, S30. Medium. Times not verified.

### Course 7: Stunt: Over and Under

1. **Course name.** Stunt: Over and Under [VERIFIED, S15].
2. **Why selected.** The clearest documented use of two stacked levels and heavy branching [INTERPRETATION].
3. **Environment and visual theme.** Above the Pacific edge, Terminal and Cypress Flats, an industrial and maritime backdrop [VERIFIED, S15].
4. **Layout and progression.** Two-level lap course, 46 checkpoints, 5.12 km [VERIFIED, S2, S15].
5. **Signature moments.** The level split itself [VERIFIED, S15]. Specific stunts: not verified.
6. **Major obstacles.** Props are marked on the map, but none are named [VERIFIED absence, S15].
7. **Elevation changes.** Two levels. Heights: not verified [VERIFIED, S15].
8. **Shortcuts or alternate routes.** Two route options between checkpoints 1 to 10, 15 to 21, 23 to 30 and 30 to 39 [VERIFIED, S15]. Route differences: not verified.
9. **How it creates speed or tension.** Riders can see rivals on the other level, so every choice is visibly compared [INTERPRETATION].
10. **How it separates skilled players.** Not verified. Branches on about 67 percent of the lap suggest route knowledge is a big factor [INTERPRETATION, arithmetic].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Default 2 laps, 1 to 16 players, Motorcycles, Rank 1 [VERIFIED, S15].
14. **Replayability characteristics.** Many route permutations [INTERPRETATION].
15. **What Office Chair Chaos can learn.** A mezzanine over an open-plan floor gives two readable routes from one space, and riders can see each other. Rockstar's rule applies: branches must merge before the finish [VERIFIED, S23; INTERPRETATION for the mezzanine].
16. **What would NOT translate.** A 5 km lap, bike speed, and 67 percent branching, which would be a large balance and bot-AI burden on a roughly 35-second chair lap [INTERPRETATION].
17. **Sources and confidence.** S2, S15. High for structure. Stub page. Times not verified.

### Course 8: Stunt: Splits

1. **Course name.** Stunt: Splits [VERIFIED, S16].
2. **Why selected.** Short lap, modest compact car, and route choice as the identity [VERIFIED, S16].
3. **Environment and visual theme.** Cypress Flats, Elysian Island, El Burro Heights and the Pacific edge [VERIFIED, S16]. Colour-coded routes [VERIFIED, S16].
4. **Layout and progression.** 25 checkpoints, 3.86 km [VERIFIED, S2, S16]. Sequence: not verified.
5. **Signature moments.** Choosing inside or outside, and red or yellow [VERIFIED, S16].
6. **Major obstacles.** Not verified.
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** Two routes between checkpoints 6 to 9, 11 to 14 and 15 to 20 [VERIFIED, S16].
9. **How it creates speed or tension.** A short gap between branch sections gives little time to recover from a wrong call [INTERPRETATION].
10. **How it separates skilled players.** Not verified. Learning which colour fits which line is the likely skill [INTERPRETATION].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Default 2 laps, 1 to 16 players, Compacts, Rank 1 [VERIFIED, S16]. Ran as a Premium Race in the Brioso at launch [VERIFIED, S41].
14. **Replayability characteristics.** Choosing a low-power car puts the focus on route rather than top speed [INTERPRETATION].
15. **What Office Chair Chaos can learn.** Colour-coding routes is cheap and instantly readable. Use two carpet or floor-tape colours that match the signs at each fork [INTERPRETATION].
16. **What would NOT translate.** Raised track with drop-offs. Inside and outside lines at compact-car width. A chair lane split needs clear physical separation [INTERPRETATION].
17. **Sources and confidence.** S2, S16, S41. High for branching. Stub page. Times not verified.

### Course 9: Stunt: Wall Climb

1. **Course name.** Stunt: Wall Climb [VERIFIED, S18].
2. **Why selected.** A single, instantly explainable set piece on a corporate landmark [INTERPRETATION].
3. **Environment and visual theme.** Above Los Santos, going up the exterior of the Union Depository [VERIFIED, S18]. Union Depository is a headquarters in the financial district [VERIFIED, S44].
4. **Layout and progression.** 38 checkpoints, 6.41 km lap [VERIFIED, S2, S18]. Sequence: not verified.
5. **Signature moments.** The turbo-assisted climb up the building [VERIFIED, S18].
6. **Major obstacles.** Not verified.
7. **Elevation changes.** Very large, by description. Heights: not verified [VERIFIED, S18].
8. **Shortcuts or alternate routes.** None listed [VERIFIED absence, S18].
9. **How it creates speed or tension.** Boost carries the climb, so a slow entry risks failing the wall [INTERPRETATION].
10. **How it separates skilled players.** Not verified.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Default 2 laps, 1 to 16 players, Super, Rank 1. Added 28 February 2017 [VERIFIED, S18].
14. **Replayability characteristics.** Not verified.
15. **What Office Chair Chaos can learn.** The idea, not the wall. A chair could ride a glass lift, a window-cleaner cradle or a goods hoist up the outside of a building. Name the level after that one moment [INTERPRETATION]. Giant ramps need speed and slowdown props around them, per Rockstar [VERIFIED, S23].
16. **What would NOT translate.** Wall-riding, turbo boost and vertical grip. A caster chair cannot do this physically, even in a comic game, without breaking the fantasy [INTERPRETATION].
17. **Sources and confidence.** S2, S18, S44. Medium. Times not verified.

### Course 10: Stunt: Racing Alley

1. **Course name.** Stunt: Racing Alley [VERIFIED, S20].
2. **Why selected.** Playful, knockable props in a simple open setting [INTERPRETATION].
3. **Environment and visual theme.** Sandy Shores airfield with oversized bowling pins, and a joke about fragile sports cars [VERIFIED, S20].
4. **Layout and progression.** 27 checkpoints, 4.54 km lap [VERIFIED, S2, S20]. Sequence: not verified.
5. **Signature moments.** Giant bowling pins [VERIFIED, S20].
6. **Major obstacles.** Pins slow the vehicle when hit and can be knocked over [VERIFIED, S22].
7. **Elevation changes.** Not verified.
8. **Shortcuts or alternate routes.** None listed [VERIFIED absence, S20].
9. **How it creates speed or tension.** Knocked pins move, so the leader changes the track for those following [INTERPRETATION].
10. **How it separates skilled players.** Avoiding pins, since hitting obstacles costs speed [OPINION, GamesRadar excerpt, S27].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Default 2 laps, 1 to 16 players, Sports, Rank 1 [VERIFIED, S20].
14. **Replayability characteristics.** Prop positions differ once disturbed [INTERPRETATION].
15. **What Office Chair Chaos can learn.** Scaled-up everyday objects are funny and readable. Use knockable items such as water coolers, cone stacks or cardboard towers, placed so that scattered debris wobbles the next chair without blocking it [INTERPRETATION]. Cap dynamic objects for phones. GTA caps them at 20 per race, as reported [VERIFIED as fan guidance, S25].
16. **What would NOT translate.** Airfield scale. High-speed impacts that merely slow a car would tip a chair completely, so light objects need gentler physics [INTERPRETATION].
17. **Sources and confidence.** S2, S20, S22, S27. Medium. Stub page. Times not verified.

### Course 11: Obstacle What?

1. **Course name.** Obstacle What?, by GSXR01570 [RECORD, S32].
2. **Why selected.** The only community job with strong independent popularity figures [RECORD, S32].
3. **Environment and visual theme.** Not verified.
4. **Layout and progression.** A race with many obstacles including jumps and barricades [VERIFIED, S32]. Route and length: not verified.
5. **Signature moments.** Not verified.
6. **Major obstacles.** Jumps and barricades [VERIFIED, S32].
7. **Elevation changes.** Jumps stated. Amounts: not verified.
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** Not verified.
10. **How it separates skilled players.** Not verified.
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Race. Details: not verified.
14. **Replayability characteristics.** 28.6 million plays and 5.1 million likes at 10 March 2015 [RECORD, S32]. Plays do not explain why it was popular [INTERPRETATION].
15. **What Office Chair Chaos can learn.** A plain concept can hold a large audience, so a simple obstacle-course map is a safe early build [INTERPRETATION].
16. **What would NOT translate.** Large jumps. Unknown layout means nothing specific can be carried across [INTERPRETATION].
17. **Sources and confidence.** S32 only. High for the record, very low for design detail. Dated.

### Course 12: Rocket Kars

1. **Course name.** Rocket Kars, by Slimjim171 [VERIFIED as reported, S33].
2. **Why selected.** Community example of extreme suspension, and the clearest documented frustration case [INTERPRETATION]. Popularity: **curation only**, no play count found.
3. **Environment and visual theme.** Suspended very high above Mount Chiliad [VERIFIED as reported, S33].
4. **Layout and progression.** Big jumps and long straights, broken by sudden hairpins [VERIFIED as reported, S33]. Sequence and length: not verified.
5. **Signature moments.** Possibly the highest-altitude race in the game, as reported [VERIFIED as reported, S33]. That superlative is unconfirmed.
6. **Major obstacles.** The void beside the track [VERIFIED as reported, S33].
7. **Elevation changes.** Very high altitude. Figures: not verified.
8. **Shortcuts or alternate routes.** Not verified.
9. **How it creates speed or tension.** Long straights build speed into a hairpin, with a fatal drop beside it [INTERPRETATION].
10. **How it separates skilled players.** Braking in time. Falling is the most common way to die [VERIFIED as reported, S33].
11. **Approximate race completion time.** Not verified.
12. **Approximate lap time.** Not verified.
13. **Laps or race format.** Not verified.
14. **Replayability characteristics.** Winners were added to a Rockstar Verified playlist available until 12 December 2016 [VERIFIED as reported, S33]. Long-term plays: not verified.
15. **What Office Chair Chaos can learn.** Sudden hairpins after long straights test braking anticipation, a good skill check once adapted. A chair equivalent is a long glide followed by a sharp turn where the rider must stick-brake and lean [INTERPRETATION].
16. **What would NOT translate.** Open-air suspension and instant death by falling. For a chair game on phones, frequent falls would mean frequent restarts, which is the failure mode in Section B [INTERPRETATION].
17. **Sources and confidence.** S33, S34. Medium, one fan-site report of Rockstar's announcement. No popularity data. Times not verified.

---

## Times: what is and is not known

| Item | Value | Type | Note |
|---|---|---|---|
| 12 selected courses | Not verified | n/a | No written lap or race time found |
| Storm Drain time trial | 0:38.5 par | [VERIFIED, S30] Official solo target | Shortest listed par. Not a race, not a record |
| Mount Gordo time trial | 0:46.3 par | [VERIFIED, S30] Official solo target | Short technical climb |
| Casino time trial | 1:00.0 par | [VERIFIED, S30] Official solo target | |
| Maze Bank Arena time trial | 1:17.8 par | [VERIFIED, S30] Official solo target | City straight |
| LSIA time trial | 1:43.4 par | [VERIFIED, S30] Official solo target | Starts in a multistorey car park |
| Elysian Island II time trial | 1:50.0 par | [VERIFIED, S30] Official solo target | Docks to pier |
| End to End time trial | 4:09.5 par | [VERIFIED, S30] Official solo target | Longest listed par |
| Open-wheel races | About 10 laps, 15 to 20 minutes | [OPINION, Zack Zwiezen, Kotaku, S28] | Different format, casual estimate |
| Criminal Records | 21-second lap | Single forum anecdote, **not verified** [S38] | 2015. Implies about 204 km/h average over 1.19 km [INTERPRETATION, arithmetic] |
| In-game world records | Unreliable | [OPINION, Steam players, S38] | Players report impossible times, such as 0.043 seconds. Do not use |

**Reading.** Par times show that Rockstar's solo challenges run from under a minute to about four minutes. That makes our 1:45 race a normal length by this series' standard [INTERPRETATION]. Par times are not comparable to a chair lap, because the vehicles and distances differ.

## Translation rules: creativity, not vehicle behaviour

All [INTERPRETATION].

**Carry across:**

- Marked, harder, slightly shorter side routes.
- Crossings and figures of eight that make use of the same floor twice.
- One named set piece per level.
- Colour-coded branch signage.
- Calm track between set pieces.
- Warnings before hazards, by sign and sound.
- Knockable everyday props.
- Jokes in names and descriptions.
- Testing every route before release.

**Change completely:**

| GTA element | Why it fails on a chair | Chair version |
|---|---|---|
| Top-speed straights | Speed comes from pushes and slopes | Glide sections where rhythm of pushes matters |
| Big jumps and landings | Small casters and a narrow base tip over | Door sills, cable covers, shallow lips |
| Wall rides and loops | No grip or boost to support them | Lifts, hoists, conveyors that carry the rider |
| Slipstream | Depends on high-speed aerodynamics | Omit it, or use a push from a rival as the contact mechanic |
| Leader-penalty catch-up | Criticised in GTA, and would disturb lean and tip balance | Help trailing players only, if at all |
| Falling as failure | Long restarts on phones | Tip, spin, quick recovery |
| Road-scale cornering | Chairs turn on the spot | Corners test lean, swivel and wobble |
| 16 to 30 players | Corridors clog and phones struggle | Small fields suited to corridor width |

**Candidate experiments for the map team.** Original proposals to test with the bots, not findings:

1. Basement car-park spiral up to reception, with one shorter inner lane.
2. Sales-floor figure of eight with a single sightline-friendly crossing.
3. Refit floor with a dust-sheet shortcut that is rougher but shorter.
4. Archive canyons with one set of sliding racks.
5. Mezzanine split where riders can see the other route.

## What is still not verified

- Any race or lap time for the 12 courses.
- Turn-by-turn layouts, which appear only on map images and in video.
- Current community play rankings. In-game and Social Club figures were not accessible.
- Dockyard Autocross's play count.
- Whether the Old Downtown and Downtown Underground removals are current, since S1 and the wiki disagree.
- How the traffic settings differ in practice.
- Which community tracks currently feature in the Community Race Series.

## Sources (all accessed 2026-11-09)

Fetched and read unless marked.

- S1: https://www.gtabase.com/gta-online/jobs/races/land-races
- S2: https://www.gtabase.com/gta-online/jobs/races/stunt-races
- S3: https://www.gtabase.com/gta-online/jobs/races/street-race-series-tuners
- S4: https://gta.wiki/w/Street_Race_Series
- S5: https://gta.wiki/w/Street_Race_-_Up_Your_Alley
- S6: https://gtalens.com/job/1UZwpDajtUG4hMLl3MRmqg
- S7: https://gta.wiki/w/Street_Race_-_The_Business_End
- S8: https://gta.wiki/w/Downtown_Underground
- S9: https://gta.wiki/w/Old_Downtown (figure of eight around two towers; wiki says no longer available, S1 lists it as active)
- S10: https://gta.wiki/w/Double_Parking
- S11: https://gta.wiki/w/Up_the_Back_Alley
- S12: https://gta.wiki/w/Crossing_Paths
- S13: https://gta.wiki/w/Dockyard
- S14: https://gta.wiki/w/Taking_Off
- S15: https://gta.wiki/w/Over_and_Under
- S16: https://gta.wiki/w/Splits
- S17: https://gta.wiki/w/Duel
- S18: https://gta.wiki/w/Wall_Climb
- S19: https://gta.wiki/w/Stunt_-_Threading_the_Needle
- S20: https://gta.wiki/w/Racing_Alley
- S21: https://gta.wiki/w/Big_M
- S22: https://gta.wiki/w/Stunt_Races
- S23: https://media.rockstargames.com/rockstargames/img/global/news/upload/GTAO_StuntRaceGuide.pdf (official Rockstar Stunt Race Creator Guide)
- S24: https://www.videogamer.com/news/gta-5-players-have-created-over-2-5-million-gta-online-jobs-creator-guide-and-tips-released (20 February 2014, reporting Rockstar's creator tips)
- S25: https://www.gtaboom.com/GTA_Online_Stunt_Race_Creator_Guide (fan guide)
- S26: https://www.gtaboom.com/GTA_Online_Cunning_Stunts:_Proposed_Tweaks (Matt Gibbs, 20 July 2016)
- S27: https://www.gamesradar.com/grand-theft-auto-online-cunning-stunts-tips (**search excerpt only**, article body not readable)
- S28: https://kotaku.com/gta-online-s-new-formula-1-races-are-cool-but-too-tough-1841958708 (Zack Zwiezen, 27 February 2020)
- S29: https://gta.wiki/w/Races_in_GTA_Online
- S30: https://gta.wiki/w/Time_Trials
- S31: https://www.guinnessworldrecords.com/world-records/449654-most-played-job-overall-in-grand-theft-auto-online
- S32: https://www.guinnessworldrecords.com/world-records/384854-most-popular-user-created-job-in-gta-online
- S33: https://www.gtaboom.com/gta-online-stunt-race-creator-contest-winners-announced-04d7 (fan-site report of Rockstar's announcement)
- S34: https://www.igrandtheftauto.com/gta5/news/verified-creator-stunt-races-contest
- S35: https://racinggames.gg/article/gta-online-races-best-player-made-tracks-rapid-vapid-rally-colour-trip-chaps-racetrack (Toby Hogg, 2020, updated 2022)
- S36: https://gtalens.com/collections/featured
- S37: https://gtalens.com/collection/4XM6O-most-plays-2022 (description only; job list did not load)
- S38: https://steamcommunity.com/app/271590/discussions/0/617335934150832036 (forum thread, anecdotal)
- S39: https://www.thexboxhub.com/gta-online-celebrates-its-community-with-triple-rewards-on-a-new-player-made-race-series/
- S40: https://www.engadget.com/2014-01-25-rockstar-verifies-ten-more-fan-crafted-jobs-for-gta-online.html
- S41: https://www.gtabase.com/news/grand-theft-auto-v/gta-online-cunning-stunts-now-available
- S42: https://gta.wiki/w/Mile_High_Club
- S43: https://gta.wiki/w/Port_of_South_Los_Santos
- S44: https://gta.wiki/w/Pillbox_Hill
- S45: https://sportskeeda.com/gta/gta-online-best-player-created-jobs (**search excerpts only**, HTTP 405 on fetch, and the two excerpts conflict). Dockyard-named GTALens jobs seen in the same search results, for example https://gtalens.com/job/qMAPY7rEeUWvo-7Tnlbsag
- S46: https://sportskeeda.com/gta/5-best-community-series-races-gta-online-september-15-21 (**search excerpt only**, HTTP 405 on fetch)
- S47: https://sportskeeda.com/gta/a-list-street-race-series-gta-online (**search excerpt only**, not fetched; the excerpt was credited to Sportskeeda, and this is the most likely of the Sportskeeda pages in that result set, so treat the attribution as unconfirmed)
