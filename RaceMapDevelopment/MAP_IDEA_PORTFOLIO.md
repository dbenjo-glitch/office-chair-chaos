# Map Idea Portfolio

Fourteen original race maps for Office Chair Chaos, merged from 24 ideas across three design lenses. Each map turns a piece of workplace life into a racetrack, and each one can be described in one funny sentence.

Every number below comes from a route drawn in metres and checked against [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md). **None of these maps has been driven yet.** Times are estimates until a greybox is raced in Unity.

## The 14 maps at a glance

| # | Map | Tier and format | Track (m) | Clean (s) | Casual (s) | Lifts | Build difficulty |
|---|---|---|---|---|---|---|---|
| 1 | [Could've Been an Email](#1-couldve-been-an-email) | Sprint, point to point | 207 | 48 | 58 | 0 | 1 of 5 |
| 2 | [Hot Desking](#2-hot-desking) | Standard, 2 laps | 322 | 76 | 91 | 0 | 2 of 5 |
| 3 | [The Great Reorg](#3-the-great-reorg) | Standard, 3 laps | 309 | 78 | 93 | 0 | 2 of 5 |
| 4 | [Burnt Popcorn](#4-burnt-popcorn) | Sprint, point to point | 203 | 48 | 57 | 0 | 3 of 5 |
| 5 | [Last Slice](#5-last-slice) | Sprint, point to point | 180 | 49 | 57 | 1 | 2 of 5 |
| 6 | [The Merger](#6-the-merger) | Sprint, point to point | 206 | 48 | 57 | 0 | 3 of 5 |
| 7 | [Thermostat War](#7-thermostat-war) | Standard, 2 laps | 291 | 77 | 90 | 2 | 3 of 5 |
| 8 | [The Big Red Breaker](#8-the-big-red-breaker) | Standard, 2 laps | 325 | 77 | 92 | 0 | 3 of 5 |
| 9 | [Q3 Earnings](#9-q3-earnings) | Standard, point to point | 288 | 74 | 88 | 1 | 3 of 5 |
| 10 | [Mandatory Wellness](#10-mandatory-wellness) | Spectacle, point to point | 382 | 93 | 110 | 1 | 3 of 5 |
| 11 | [100 Years of Synergy](#11-100-years-of-synergy) | Spectacle, point to point | 408 | 99 | 118 | 1 | 4 of 5 |
| 12 | [Demolition Day](#12-demolition-day) | Spectacle, point to point | 442 | 102 | 122 | 0 | 4 of 5 |
| 13 | [Climbing the Corporate Ladder](#13-climbing-the-corporate-ladder) | Spectacle, point to point | 381 | 106 | 123 | 3 | 4 of 5 |
| 14 | [Afterparty in Orbit](#14-afterparty-in-orbit) | Spectacle, point to point | 439 | 110 | 129 | 1 | 5 of 5 |

Suggested build order is by difficulty: start with the 1s and 2s to prove the kit of parts, and save the 5 for last.

## What makes each one different

| Map | Setting | The thing only this map does |
|---|---|---|
| Could've Been an Email | Monday open plan | Teaching map. A U-turn around a conference table, no throw hazards |
| Hot Desking | Open plan on fire | Reading a lane-booking board: four-lane and three-lane flame rows on different clocks |
| The Great Reorg | Cubicle farm | The map changes: a knocked domino row opens a shortcut for everyone |
| Burnt Popcorn | Office block in a false alarm | Pure downhill momentum, and a green-or-red gamble on a descending lift |
| Last Slice | Lobby and open-plan floor | Free-choice room: one gate, no painted route, a dozen lines |
| The Merger | Two towers and skybridges at dusk | Zigzag descent across wind-blown glass bridges with three lines at every hairpin |
| Thermostat War | Two-climate office | Wind surfing, and a road that crosses above itself |
| The Big Red Breaker | Data centre at 3 am | Lap 2 rewrites the hazards, and a hot-or-cold fork you choose every lap |
| Q3 Earnings | Presentation at giant scale | The floor is literally a graph: humps, a lift as forecast, a plunge as the correction |
| Mandatory Wellness | Corporate spa | Calm as a threat: a breathing-exercise hazard and a turntable shortcut |
| 100 Years of Synergy | One building, six eras | Six looks in one route, each behind a fire door |
| Demolition Day | Condemned tower | A swinging wrecking ball and rolling blasts, then the whole map collapses |
| Climbing the Corporate Ladder | Tower climb to the roof | Three lifts as promotions, each floor richer, ending in rotor wash |
| Afterparty in Orbit | Party floor and an office in orbit | A mid-corner gravity line, a burning-sky descent and a robot dragon |

## How the numbers were made

- **Length** is measured along a drawn route: straights and arcs of real radius, not a guess. The source lives in `layouts/_source/` and can be rerun with `node doc.js`.
- **Clean run** uses 4.5 m/s, slowed in corners under 6 m radius (v = square root of 3.7 x radius) and to 4 m/s on real climbs, plus 2 s for the standing start and the lift rides with an average wait.
- **Casual run** uses 3.75 m/s. The **slowest** figure uses 3.5 m/s and is checked against the tier cap (sprint 65 s, standard 100 s, spectacle 140 s). Every map passes.
- A casual run on Hot Desking (91 s), The Great Reorg (93 s), The Big Red Breaker (92 s) goes a little past the top of its typical range, but stays under the hard cap. Trim these first if playtests run long.
- The research proposes a main set piece at 55-75 percent of the race. The Merger (83 percent), Thermostat War (83 percent), The Big Red Breaker (79 percent), Climbing the Corporate Ladder (77 percent) put theirs later on purpose, as a final-pressure piece. That timing guideline is unsourced, so playtests should judge it.
- **Descents are not sped up.** Chairs probably run faster downhill, but that is unmeasured, so downhill maps may come in a little quicker than shown.
- **Shortcut savings** are estimates, including a cost for the moves they need. A full stop, spin and go costs about 3 s (brake 0.6 s, spin about 0.5 s, then about 2 s of lost acceleration), and a slower pivot about 1.8 s. So a shortcut that needs a full stop must skip roughly 15 m or more to pay. Several source ideas failed this test and were rebuilt so they do skip that much.
- **Automatic checks** on every route: climbs 7 degrees or less, descents 12 degrees or less including at the inner edge of curves, widths, half width smaller than corner radius, lift speed, floors not overlapping, overhead clearance at crossings, and that laps close.

## Rules applied across the set

- Up by lift, down by long ramps. No stairs, no square steps up, and no jump with a landing drop over 0.5 m.
- Turntables are never on the main road, because the rim is both entry and exit and even a 5 mm lip stops a caster. Any turntable is a side option.
- Every hazard is warned, runs on a fixed clock and always leaves a free lane. Only a few can throw you.
- Shortcuts sit inside wide sections, separated by furniture, because the track is one centreline. Routes that leave the ribbon are flagged in their risks.
- Bots keep to the main line unless told otherwise. All race-position reactions are cosmetic.
- Originality: settings and gags are our own. No layout, name, character or course concept is taken from any game.

## Merged and dropped

| Final map | Built from | Taken from the second idea |
|---|---|---|
| Could've Been an Email | Could've Been an Email + Monday Morning Mayhem | The Table Turn and named timed zones |
| Hot Desking | Hot Desking | Kept nearly whole, with a better Supply Closet position |
| The Great Reorg | The Great Reorg + Cubicle Catastrophe | The three-lane fork. Sliding doors were cut |
| Burnt Popcorn | Burnt Popcorn + Fire Drill | The downhill spiral and toast lanes |
| Last Slice | Last Slice | Kept nearly whole |
| The Merger | The Merger | Shortened to stay inside the sprint cap |
| Thermostat War | Thermostat War | Lap shortened and the overpass geometry worked out |
| The Big Red Breaker | The Big Red Breaker + Hot Aisle, Cold Aisle | The hot-or-cold fork and status tower |
| Q3 Earnings | Q3 Earnings + both Quarterly Review ideas | Lift as bar chart, Correction ramp, splits as bars |
| Mandatory Wellness | Mandatory Wellness | Turntable moved off the main road |
| 100 Years of Synergy | 100 Years of Synergy + Buzzword Bingo | The Inside the Box gag in the 2024 era |
| Demolition Day | Demolition Day | Kept nearly whole |
| Climbing the Corporate Ladder | Climbing the Corporate Ladder + Golden Parachute | The roof reveal and the CEO one floor ahead |
| Afterparty in Orbit | Afterparty in Orbit + After-Hours Office Party + Gravity Free Trial | The robot dragon, and the mid-corner gravity line |

Dropped as separate maps: Monday Morning Mayhem, Cubicle Catastrophe, both Quarterly Reviews, Fire Drill, Hot Aisle Cold Aisle, Golden Parachute, After-Hours Office Party, Gravity Free Trial and Buzzword Bingo. Each was a near-duplicate of a stronger map, or, in the case of Buzzword Bingo, read as a list of jokes rather than a place.

---

## 1. Could've Been an Email

*You race across the office for a 9:00 meeting, reach the wrong room, and finish under a banner saying it could have been an email.*

![Top-down layout](layouts/could_have_been_an_email_top.svg)

**Layouts:** [top-down](layouts/could_have_been_an_email_top.svg), [height along the route](layouts/could_have_been_an_email_elevation.svg)

**Visual identity.** A bright open-plan floor at 8:59 on a Monday. Blue carpet, white light, one enormous wall clock visible through glass from the start line. Everything is clean and slightly passive-aggressive.

**Format and target time.** Point-to-point sprint on one floor, no lifts. This is the teaching map, so nothing on it can throw you. Sprint tier, track length about 207 m. Target clean run about 48 s, casual about 58 s, slowest about 62 s (cap 65 s), no lifts. The main set piece lands about 65 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-9 | 30 | Your Desk | Straight and wide so the pack sorts itself. The meeting-room clock ticks past 9:00 dead ahead. Sign: LATE. |
| 9-14 | 25 | Monday Deliveries | Full-speed right sweep. Stacks of everyone's online shopping sit on the inside line, ready to be knocked over. First contact happens here. |
| 14-20 | 24 | The Kitchen | A brown coffee spill covers the middle of the room, ringed by wet-floor signs nobody obeys. Dry floor along one wall. Sign: WHO DID NOT REFILL THIS. |
| 20-23 | 15 | Corridor of Apologies | A 4.5 m S-bend squeeze with framed mission statements. Compression before the release. |
| 23-26 | 13 | Copier Sweep | The room opens to 12 m around a copier bank. First shortcut is in plain sight, labelled OUT OF ORDER. |
| 26-37 | 50 | Room A | The Table Turn. A 180 around a giant conference table, past a row of seated dummies who never look up. Main set piece. |
| 37-45 | 35 | Walk of Shame | Screens along the wall read MOVED TO ROOM B, then ROOM B IS NOW ROOM C (IT IS NOT). Cones pinch the line. |
| 45-48 | 16 | Room B | The room opens, the banner appears, and one cold coffee cup sits on the table. |

**Signature moment.** You skid round the giant table in Room A, past the seated row of dummies, and the big screen reads MOVED TO ROOM B. The whole pack groans out of the far door for one last dash, and the finish arch reads THIS COULD HAVE BEEN AN EMAIL as confetti falls on nobody who cares.

**Shortcuts and alternate routes.**

- **A1 Copier Alley** (1.8 m wide). A 1.8 m slot between the out-of-order copier and the wall. Seen from the corridor, and taken at a brisk roll. Skips about 5 m. Worth about 1.0 s on a clean run.
- **A2 Agenda Item Two** (1.8 m wide). A 1.8 m gap between the two table halves, at right angles to the race. Cross the room instead of going round it. Skips about 22 m. Worth about 2.0 s on a clean run.

**Chair-only trick.** Sneak out of the meeting. Brake inside 2 m beside the table gap, spin 90 degrees on the spot, shoot through, then spin back and push. No car could do it, and it looks exactly like someone leaving a meeting early.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Coffee spill (low grip). Slides you, never throws you. | Big brown floor decal ringed by yellow wet-floor signs, visible from the corner before it. | Keep to the dry 3 m along the wall, or take it and steer gently. |

**Recovery areas.** Gates sit on flat floor at every room change. The corners are soft, the walls are padded by box stacks, and the widest run-off is the 12 m Copier Sweep right after the squeeze.

**Feasibility risks.** Lowest risk in the set. The table must have a solid collider to the floor, since chairs cannot pass under it. The table gap sits in a 3 m wall between the two legs of the U, so the gap needs a floor piece joined to the ribbon, or a slightly wider room. Check that the coffee decal reads from chair height on a phone.

**Implementation difficulty.** 1 of 5. Existing props, one low-gravity field used as a spill, signs. Good first build.

**Why you run it again.** Three named timed zones (Kitchen, Table Turn, Walk of Shame), so one good corner counts even in a bad race.

---

## 2. Hot Desking

*Management announced hot desking and nobody read the memo closely enough to learn the desks are literally on fire.*

![Top-down layout](layouts/hot_desking_top.svg)

**Layouts:** [top-down](layouts/hot_desking_top.svg), [height along the route](layouts/hot_desking_elevation.svg)

**Visual identity.** A cheerful open-plan floor with rows of pale desks, FLEXIBILITY IS A PERK posters, and a wall-sized Desk Booking board that glows green, amber and red. The fire is tasteful and on-brand.

**Format and target time.** Two-lap flat circuit, four left corners, no lifts. Standard tier, track length 2 laps of 161 m, 322 m in all. Target clean run about 76 s, casual about 91 s, slowest about 97 s (cap 100 s), no lifts. The main set piece lands about 69 percent of the way through the race.

**Route (lap 1).**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-10 | 38 | Home Straight | The Booking Board is dead ahead and teaches the colours before you need them: green free, amber booked, red burning. |
| 10-13 | 13 | Booking Corner | Full-speed left that spreads the pack across the width. |
| 13-18 | 20 | Hot Row A | Four 3 m lanes split by desks, with a 2 m hop gap halfway along. Lanes burn in pairs, so two lanes are always free. |
| 18-21 | 13 | Escape Bend | The calm exit from the fire. Supply Closet shortcut on the inside. |
| 21-29 | 36 | Cold Desks | Knockable laptops and boxes, a shallow chicane, and the race's overtaking room. Sign: PLEASE CLEAR YOUR DESK EACH EVENING. |
| 29-31 | 9 | Facilities Bend | Quick left that points you straight at the last burning row. |
| 31-37 | 26 | Hot Row B | Three lanes firing in order on a different clock, so memorising Row A does not solve it. Main set piece. |
| 37-39 | 6 | Working As Intended | A braking left past the facilities desk and its sign, then back to the line. |

**Later laps.** Lap 2 runs the same fixed flame clock, but you arrive at a different moment, so the free lane is different.

**Signature moment.** Four chairs arrive at a row of desks together. The booking board flips, the amber lanes start flashing, and the desks ignite across the row like a shift roster. Whoever guessed wrong sees a sticky note reading RESERVED: DARREN just before being thrown.

**Shortcuts and alternate routes.**

- **A1 Darren's Lane** (3.3 m wide). The inside lane of Row B points straight at the last corner, but it is the lane most often on fire. It only pays if you read the board. Skips about 3 m. Worth about 0.5 s on a clean run.
- **A2 Supply Closet** (1.8 m wide). A 1.8 m slot behind a filing-cabinet island on the inside of the bend, with knockable toner boxes in it. Skips about 6 m. Worth about 1.0 s on a clean run.

**Chair-only trick.** The panic hop. The 2 m gap halfway along each row is there for the rider who read it wrong: stop inside 2 m, swivel, slip sideways into the free lane and push on as the desks catch behind you. A car would need a three-point turn and a good lawyer.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Hot Row A flames. Four lanes, 12 s cycle: 2 s amber, 3 s burning, 7 s clear. Lanes 1 and 3 fire together, lanes 2 and 4 fire 6 s later. | The lane floor and the desk lamps turn amber, and the Booking Board shows it from 20 m out (about 4.4 s). | Pick a green lane on the board, or use the hop gap to change lanes halfway. |
| H2 | Hot Row B flames. Three lanes fire left to right every 3 s: 1.5 s amber, 1.5 s burning, 6 s clear. | Same amber floor and lamps. The order never changes, so it can be learned. | One lane is always clear. Enter a lane just after it stops burning. |

**Recovery areas.** A gate sits right before each row, so a thrown rider returns close by with 4 m of clear floor. Cold Desks and the Home Straight are the rest beats.

**Feasibility risks.** Seven flame lanes per lap is the main phone cost, so cap particles per lane. Paint the lane floor as well as lighting the lamp, or the warning will not read at 20 m. Bots need dodge instructions that pick a free lane and use the hop gap. A rider entering a lane late in its clear window can be caught mid-row, so the hop gap is the fairness valve and must stay open. Rows must be wide track sections with desks as dividers, not branches.

**Implementation difficulty.** 2 of 5. FlameLane already does this. New work is the board display and bot lane choice.

**Why you run it again.** The two rows run on different clocks, so the arrival time from Row A decides which lane is free at Row B. Fast laps plan ahead.

---

## 3. The Great Reorg

*The company is restructuring while you race, so whoever rams the marked cubicle wall knocks the whole department over like dominoes.*

![Top-down layout](layouts/the_great_reorg_top.svg)

**Layouts:** [top-down](layouts/the_great_reorg_top.svg), [height along the route](layouts/the_great_reorg_elevation.svg)

**Visual identity.** A beige sea of cubicles with chest-high partitions you can see over, and three departments painted on the floor: Sales red, Legal blue, IT green. Org-chart posters change meaning as the walls come down.

**Format and target time.** Three-lap compact flat circuit, no lifts. Short laps because the map changes as walls fall. Standard tier, track length 3 laps of 103 m, 309 m in all. Target clean run about 78 s, casual about 93 s, slowest about 100 s (cap 100 s), no lifts. The main set piece lands about 52 percent of the way through the race.

**Route (lap 1).**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-4 | 8 | Start Strip | Notice board shows the department colours. Sign: PLEASE BE AGILE. |
| 4-6 | 9 | First Left | Full-speed left at 6 m. The pack spreads. |
| 6-10 | 17 | Department Fork | Three lanes in one 14 m room. Sales is shortest and blocked by knockable boxes. Legal is long and clean. IT is a 1.8 m chair-only slot. |
| 10-12 | 5 | The Copier | A real braking corner where all three lanes merge in front of a landmark nobody can miss. |
| 12-14 | 9 | Aircon Border | Desk fans pulse left, then right, across a 4.5 m S-bend. Signs on either side read 24 DEGREES and 18 DEGREES. |
| 14-16 | 9 | Marketing Corner | The marked panel with the red sticky note lives here. Hit it and Marketing is restructured for everyone. |
| 16-26 | 39 | Cubicle Loop | A tight out-and-back around a block of cubicles, with the U-Turn Cubicle built into the middle of it. Overtaking room at both ends. |
| 26-27 | 6 | Back to Work | Braking left onto the start strip. |

**Later laps.** Laps 2 and 3 add The Restructure, if somebody has knocked the panels down.

**Signature moment.** On lap 1 someone hits the panel with the red sticky note. A whole row of cubicle walls topples over in sequence with a slow clatter, a big screen reads YOUR DEPARTMENT HAS BEEN RESTRUCTURED, and a brand new 1.8 m shortcut is open for everyone on lap 2.

**Shortcuts and alternate routes.**

- **A1 IT Gap** (1.8 m wide). A 1.8 m lane along the wall of the fork, free of boxes, if you can hold your line. Its door is colour-coded green. Skips about 4 m. Worth about 1.0 s on a clean run.
- **A2 The Restructure** (1.8 m wide). Closed at the start of the race. Once anyone knocks down the domino row, a 1.8 m gap through what used to be Marketing stays open for everyone for the rest of the race. Skips about 4 m. Worth about 0.5 s on a clean run.
- **A3 U-Turn Cubicle** (1.8 m wide). A 2.6 m cubicle with doors on adjacent walls, set in the block between the two legs of the loop. Skips about 14 m. Worth about 0.5 s on a clean run.

**Chair-only trick.** The U-Turn Cubicle. Roll in, stop within 2 m, spin on the spot, roll out the other door. It looks like someone quietly pretending to be busy, and it saves a whole loop of the block.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Aircon Border fans. Pulsing WindField, 3 s left, then 3 s right. Pushes you, never throws you. | Streamers on every fan, and the 24 and 18 DEGREES signs light up on the side about to blow. | Lean into it, or drive the middle of the S-bend during the changeover. |

**Recovery areas.** Gates at each end of the Cubicle Loop mean a mistake there costs very little. The Fork and the first left are wide, and the map is small, so the race is never far away.

**Feasibility risks.** A fallen panel lying flat is a ledge, and even a 5 mm step up stops a caster, so panels must fall away from the route or stop colliding with chairs once down. Keep them light so a hit stays under the 2.6 m/s impact limit. The gag needs knocked props to stay down between laps, so check they do not reset. Limit the domino row to about 8 panels on phones. I cut sliding walls from the source idea: moving walls could trap bots. Bots stay on the Legal line.

**Implementation difficulty.** 2 of 5. Mostly prop placement. New work is a domino trigger, a door-sized collision change, and keeping props down between laps.

**Why you run it again.** The first rider to open The Restructure helps everybody, so timing when to knock it is a real choice.

---

## 4. Burnt Popcorn

*Someone burned popcorn on the top floor, and the whole company is racing down to the car park to be ticked off by a man with a clipboard.*

![Top-down layout](layouts/burnt_popcorn_top.svg)

**Layouts:** [top-down](layouts/burnt_popcorn_top.svg), [height along the route](layouts/burnt_popcorn_elevation.svg)

**Visual identity.** An alarm-strobing office block in red and white, floor by floor. There is no actual fire anywhere on this map except one toaster row, and that is the joke. A tiny man in a hi-vis vest stands in the car park below, visible from the first window.

**Format and target time.** Point-to-point sprint, all downhill, 11 m of drop. One optional side lift. Merges the fire drill and burnt popcorn ideas. Sprint tier, track length about 203 m. Target clean run about 48 s, casual about 57 s, slowest about 61 s (cap 65 s), no lifts. The main set piece lands about 70 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-6 | 16 | Kitchenette | Start beside a smoking microwave. Sign: WHO DID THIS. |
| 6-11 | 21 | Open Plan | A full-speed right. Sprinklers have soaked a blue strip down the middle of the floor. Laptops people bravely saved are lying around to be knocked. |
| 11-19 | 36 | Ramp A | First time a chair feels fast. 8 degrees, 5 m drop, and a long rounded bottom. |
| 19-22 | 13 | Canteen Corner | A wide left around the kitchen island. Sheds ramp speed and shows the Pantry Slot. |
| 22-26 | 20 | Toast Lanes | Three 2.2 m lanes past a row of industrial toasters. One burns at a time in a fixed left, centre, right order. The map's only real fire. |
| 26-41 | 68 | The Spiral | One full turn down around the lift shaft, 6 m of drop. The inside is shorter and steeper, the outside longer and flatter. Speed builds without pushing, so it becomes a question of when not to push. Main set piece. |
| 41-44 | 14 | Lobby | Opens out. Knockable visitor sign-in stand and a queue of evacuees applauding sarcastically. |
| 44-48 | 16 | Car Park | Between painted bays to the muster point. Finish at the clipboard, which reads YOU WERE NOT ON THE LIST. |

**Signature moment.** The sign says DO NOT USE LIFT IN A FIRE. The light goes green. All four riders cram in anyway, the doors close, the alarm goes muffled, and everyone rides down facing the front in total silence with elevator music playing.

**Shortcuts and alternate routes.**

- **A1 Pantry Slot** (1.8 m wide). A 1.8 m gap between the kitchen island and the wall. Cuts the inside of the canteen corner. Skips about 4 m. Worth about 0.5 s on a clean run.
- **A2 Do Not Use Lift** (3 m wide). A side lift in the middle of the spiral, 6 m down in 3 s, under a big red sign. The cost includes stopping, spinning to face the door, and the doors. Green light only: on red you can wait up to 6 s and lose time. Skips about 48 m. Worth about 3.5 s on a clean run.

**Chair-only trick.** The lift door faces backwards relative to the ramp. Brake to a stop at the end of the landing and spin 180 on the spot to go in. The same spin lets the last rider in be first out, which is the most offensive thing you can do in a lift.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Sprinkler strip (low grip). | A blue shiny floor strip, with wet-floor signs and visible sprinkler spray from the door. | Either side of the strip is dry. Stay off it through the corner. |
| H2 | Toast Lanes. Three lanes on a 6 s cycle, one lane burning for 2 s at a time after a 1.5 s amber warning. | Toaster lights go amber and the lane floor glows. The exit from the Canteen gives about 4 s of view. | Two lanes are always free. Read the order, or wait a beat at the entry line. |
| H3 | Side lift on red. Not dangerous, just slow. | A status light beside the door, visible from the top of the toast lanes. | Skip it and ride the Spiral. |

**Recovery areas.** The Canteen Corner and the flat Lobby are the rest beats. Gate 4 sits halfway down the Spiral so a mid-helix throw does not cost 14 s. A recovered chair must be held still on the slope for a moment before release.

**Feasibility risks.** Downhill speed is the main unknown. Coast data suggests maybe 7-8 m/s at the bottom of an 8 degree, 36 m ramp, which is an estimate only, and must be measured. That is why every ramp has a long run-out. The side lift is the riskiest piece: it needs a deck going down, which was never measured, and a gate layout that accepts both paths. If it fails, cut the shortcut and keep the crammed lift as the required main-route gag on the last floor. The Spiral needs many nodes and clean ceilings where it overlaps itself. Rain particles must not hide floor paint on phones.

**Implementation difficulty.** 3 of 5. Spiral geometry and a descending side lift are new. Everything else exists.

**Why you run it again.** A pure momentum puzzle: where to stop pushing on the Spiral, whether the green light is worth the gamble, how much speed the toast timing lets you keep.

---

## 5. Last Slice

*Someone emailed the whole building "free pizza on 3", and it has become a war for the last slice.*

![Top-down layout](layouts/last_slice_top.svg)

**Layouts:** [top-down](layouts/last_slice_top.svg), [height along the route](layouts/last_slice_elevation.svg)

**Visual identity.** A warm orange lobby with a giant screen showing one slice of pizza, losing toppings. Upstairs, a huge open-plan floor packed with desk clusters, and at the far end, a kitchen counter with one box.

**Format and target time.** Point-to-point sprint, one lift with two bays, then a free-choice room. Sprint tier, track length about 180 m. Target clean run about 49 s, casual about 57 s, slowest about 61 s (cap 65 s), 1 lift per race (6 s of riding and waiting). The main set piece lands about 59 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-5 | 14 | Lobby Grid | The slice is on the big screen. Lift lights are visible from the grid. |
| 5-13 | 35 | Planter Field | Fixed planters offer a wide outer line or a tighter central line. Your first small decision. |
| 13-15 | 10 | Lift Lobby | Two staggered bays. Bay A is closer. Bay B's exit lines up better for the fast side of the room upstairs. |
| 15-21 | lift, 7 m up | The Pizza Elevator | Up one floor. Sign: THE PIZZA KNOWS YOU ARE COMING. |
| 21-37 | 68 | Open Plan Prairie | A 16 m wide L-shaped room with one gate at the far end and no painted route. Desk clusters form about a dozen possible lines. Main set piece. |
| 37-40 | 12 | Pizza Pinch | A 3.5 m corridor with smell-lines painted on the wall. Compression before the finish. |
| 40-42 | 9 | Kitchen Corner | Bursts out of the pinch into a full-speed left. |
| 42-49 | 31 | Kitchen Run | Right-left and a final straight to the counter. Confetti, and three colleagues look devastated. |

**Signature moment.** The Open Plan Prairie: riders stream out of two lift bays into a huge room with one gate on the far side and no painted route. Everyone commits to a different line through the desks and finds out at the merge who was right.

**Shortcuts and alternate routes.**

- **A1 Middle Management** (1.7 m wide). A chain of 1.7 m gaps between desk clusters, hugging the inside of the L. Clip one desk and you lose about 1.5 s. Skips about 14 m. Worth about 2.0 s on a clean run.
- **A2 Window Seat** (3 m wide). Long arcs along the outer glass wall, at full speed all the way. Slower on paper but the smart choice in traffic, and it dodges the soda. About 4 m longer than the main line.

**Chair-only trick.** Spin on the deck. The lift exit is at 90 degrees to the entry and the ride is 3.5 s of doing nothing, so experts rotate in place, roll to the front edge, and leave already aimed and moving. Also the only vehicle that can make a 1.7 m gap between desks a racing line.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Spilled soda (low grip) on the tempting inside of the main line, in the bend of the Prairie. | A fizzy orange floor decal and a knocked-over crate, in view from the lift. | Hold your line outside it, or commit to one of the routes round it. |

**Recovery areas.** Gates at the lift lobby and at both ends of the Prairie. The Prairie is so wide that a mistake rarely blocks anyone. Nothing on this map throws you.

**Feasibility risks.** Steering during deck motion has only been tested parked, so confirm spinning on a moving lift is stable. Deck edges need to step down at both landings. Four riders into two bays could jam, so test deck capacity. Bots follow one centreline through the Prairie and need placed dodges. Desks must stay low enough that lines are readable. About forty desks need instancing or simple primitives on phones.

**Implementation difficulty.** 2 of 5. One lift pair, many placed desks, bot route tuning.

**Why you run it again.** Route discovery. Players will keep finding a better chain of desk gaps, and the fixed desk layout means routes are worth sharing and arguing about.

---

## 6. The Merger

*Two companies who hate each other are merging today, so you zigzag down between their towers while both sides fight over the logo.*

![Top-down layout](layouts/the_merger_top.svg)

**Layouts:** [top-down](layouts/the_merger_top.svg), [height along the route](layouts/the_merger_elevation.svg)

**Visual identity.** Two glass towers at dusk joined by skybridges over a city. Tower A is grey and joyless. Tower B is a bright start-up of beanbags. The lower you get, the worse the decor clashes.

**Format and target time.** Point-to-point sprint, all downhill, no lifts, 17 m of drop across three glass skybridges. Sprint tier, track length about 206 m. Target clean run about 48 s, casual about 57 s, slowest about 61 s (cap 65 s), no lifts. The main set piece lands about 83 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-9 | 30 | Tower A Roof | A banner reading MERGER DAY unrolls. Tower B unrolls one with a different logo. The whole zigzag is visible below, like a map. |
| 9-17 | 36 | Bridge 1 | 9 degrees down over the city. Steady crosswind, shown by wind socks. |
| 17-22 | 25 | Tower B Floor | Beanbags and ping-pong, and a hairpin around a structural column. Three lines: wide, Vending Gap, or the pillar pivot. |
| 22-30 | 36 | Bridge 2 | Lower and louder. The wind now pulses, with socks and flapping banners giving the warning. |
| 30-36 | 25 | Tower A Lower | Lawyers' desks, half-swapped logos on everything, and a bonfire of old contracts burning across one lane. |
| 36-44 | 35 | Bridge 3 | Only 4 m wide, packed behind the glass on both sides with staff throwing confetti at each other. Main set piece. |
| 44-48 | 18 | Joint Atrium | Burst into a shared lobby under a half-hung ONE TEAM banner. Finish at reception, where two receptionists are refusing to speak to each other. |

**Signature moment.** Bridge three, the narrowest at 4 m, packed behind the glass on both sides with staff from each company hurling confetti at the other, while a warned gust shoves the pack sideways and the finish atrium opens up below you.

**Shortcuts and alternate routes.**

- **A1 Vending Gap** (1.8 m wide). A 1.8 m slot between two vending machines on the inside of the hairpin. Skips about 7 m. Worth about 1.5 s on a clean run.
- **A2 Mail Cart Cut** (1.7 m wide). A 1.7 m path between filing cabinets on the lower floor. It also skips the contract bonfire entirely. Skips about 7 m. Worth about 1.5 s on a clean run.

**Chair-only trick.** The Pillar Pivot. Brake right beside the Tower B column, spin on the spot around it, and aim down the next bridge. It takes the 180 in about 1.5 s instead of swinging out through 12 m of beanbags. Done badly, you hit the pillar in front of both companies.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Bridge 1 crosswind. Steady. | Wind socks at both ends, standing out straight. | Aim slightly upwind. The lee side is safer, the windward side is shorter. |
| H2 | Bridge 2 pulsing wind, fixed cycle. | Socks and banners flap about 1.5 s before each gust. | Hold the middle and ease off during the gust. |
| H3 | Contract bonfire, outer lane, fixed cycle: 1.5 s amber then 2 s burning. | The filing lamps go amber and the paper pile glows. | Use the inner lanes or the Mail Cart Cut. |
| H4 | Bridge 3 warned gust, a single push across the middle third. | Staff behind the glass all duck and a siren lamp spins. | Ease off. The bridge has full-height glass on both sides, so it cannot push you off. |

**Recovery areas.** Tower floors are flat and wide, and each has a gate. Bridge gates are at the top of each bridge, on the flat, so a recovered chair never starts on a slope.

**Feasibility risks.** Speed on 9 degree descents is unmeasured and may exceed cruise, which matters at the hairpins. Bridge ends need rounded transitions of radius 6 m or more, possibly more at speed. Bridges need full-height invisible collision behind the glass so nobody falls 17 m. Crosswind must never push a Recliner into a throw. If downhill runs too quick, add one more floor rather than more length on a bridge.

**Implementation difficulty.** 3 of 5. Three long ramps with wind and collision work. Mostly existing parts.

**Why you run it again.** Three different lines at each hairpin, ranked by nerve, and a short enough race that you restart without thinking.

---

## 7. Thermostat War

*Accounts wants it cold, Marketing wants it boiling, and the air conditioning has become a weather system you can surf.*

![Top-down layout](layouts/thermostat_war_top.svg)

**Layouts:** [top-down](layouts/thermostat_war_top.svg), [height along the route](layouts/thermostat_war_elevation.svg)

**Visual identity.** A two-floor office split by a temperature feud. Downstairs is icy blue with scarves and frost on the monitors. Upstairs is sweaty orange with desk fans and an inflatable palm. Passive-aggressive notes are taped to every vent.

**Format and target time.** Two-lap circuit with one low lift per lap. The return road crosses above the start straight, so you see the pack beneath you. Standard tier, track length 2 laps of 145 m, 291 m in all. Target clean run about 77 s, casual about 90 s, slowest about 95 s (cap 100 s), 1 lift per lap (5 s of riding and waiting). The main set piece lands about 83 percent of the way through the race.

**Route (lap 1).**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-6 | 16 | Accounts Straight | Start in the cold. The road you will ride later passes directly overhead. |
| 6-11 | 27 | Crosswind Room | Side fans pulse every 6 s. You have to aim upwind to arrive at the far door on line. |
| 11-13 | 5 | Lift Lobby | Two staggered bays with passive-aggressive thermostat notes. |
| 13-18 | lift, 3.2 m up | Mezzanine Lift | A short hop up to Marketing. The temperature display climbs 8 degrees on the way. |
| 18-22 | 22 | Couch Pit | A hairpin around a sunken-looking pit of beanbags, built from flat props on the floor level. |
| 22-30 | 35 | Overpass | The Vent Run begins. A tailwind lane down one side, pulsing on a fixed cycle shown by ceiling streamers. You cross above the start straight with the pack below. Main set piece. |
| 30-37 | 28 | Vent Ramp | A curving 6.5 degree ramp back down, tailwind still on the outside. |
| 37-39 | 13 | Bottom Corner | Enter from the tailwind lane and you need to brake. Enter from the calm lane and you can hold full push. |

**Later laps.** Lap 2 is identical in layout. Your arrival at each fan is not.

**Signature moment.** The Vent Run. Catch the gust at the top of the Overpass with the pack passing under you and you come off the bottom of the ramp faster than any chair should go. Then you have to survive the corner at the end of it.

**Shortcuts and alternate routes.**

- **A1 Thermostat Cupboard** (1.8 m wide). A 1.8 m gap at the corner of the Couch Pit. Only sensible when the local fan is off, because a gust there puts you in the wall. Skips about 10 m. Worth about 1.0 s on a clean run.
- **A2 Tailwind Lane** (3 m wide). Not shorter but faster, about 0.8 s on a good gust. The bill arrives at the Bottom Corner, where you carry too much speed. About the same length as the main line.

**Chair-only trick.** Crabbing. Casters roll any direction, so in the Crosswind Room you can face into the gust and let it carry you sideways across the room while still pushing toward the door. Only a chair can travel diagonally while facing somewhere else entirely.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Crosswind Room side fans, pulsing every 6 s. Pushes, never throws. | A vent light and moving streamers, 1.5 s before each pulse. | Aim upwind, or time the door for the gap between pulses. |
| H2 | Vent Run tailwind. Too much speed at the Bottom Corner. | Ceiling streamers show the phase from the top of the Overpass. | Use the calm right lane, or brake before the corner. |

**Recovery areas.** Gates on both sides of the lift and at the end of the ramp. The lift itself is a rest beat, and the Couch Pit is a wide, slow place to recollect.

**Feasibility risks.** Wind force must steer but never throw, because a side push at a low-grip moment could be harsh. Overspeed off the ramp must stay under the 2.6 m/s impact limit at the Bottom Corner. The crossing needs ribbon overlap in plan with clean ceilings, and exactly 2.9 m of clear air was chosen for the 2.11 m Bar Stool, so check camera clipping. Lifts on every lap risk breaking up the race, so test with four bots. Slow riders land near the 100 s cap, so the lap cannot grow. The crossing shape was checked as an office layout; do not let it drift toward any real circuit outline.

**Implementation difficulty.** 3 of 5. Wind and one low lift exist. The overpass needs the track builder to stack ribbons cleanly.

**Why you run it again.** Wind cycles are fixed, so riders learn to arrive at each fan in phase. The lift stagger changes your arrival by a few seconds, so each lap is a slightly different problem.

---

## 8. The Big Red Breaker

*Someone unplugged the internet and now the night janitor is racing IT to plug it back in.*

![Top-down layout](layouts/the_big_red_breaker_top.svg)

**Layouts:** [top-down](layouts/the_big_red_breaker_top.svg), [height along the route](layouts/the_big_red_breaker_elevation.svg)

**Visual identity.** A data centre at 3 am. Black rack canyons of blinking lights, blue tape on one side and red on the other, a frosted cold aisle, and a domed core with one absurdly large red breaker in the middle. A lone technician eats noodles on CCTV.

**Format and target time.** Two-lap flat circuit, with one shallow cable trench. Lap 1 is calm blue, lap 2 is red alarm with changed hazards. Merges the data centre lap and the hot-or-cold fork. Standard tier, track length 2 laps of 162 m, 325 m in all. Target clean run about 77 s, casual about 92 s, slowest about 98 s (cap 100 s), no lifts. The main set piece lands about 79 percent of the way through the race.

**Route (lap 1).**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-7 | 23 | Core Dome | Wide, forgiving start beside the unlit breaker. Monitors run the countdown as the lights die one by one. |
| 7-10 | 14 | Dome Curve | A long left around the core. Pack spreads out. |
| 10-18 | 34 | Rack Canyon | A 6 m main aisle between racks 3 m tall, with a 1.9 m side aisle visible through the gaps. |
| 18-21 | 9 | Patch Corner | Left at the end of the canyon. The dead-end row ends here. |
| 21-27 | 26 | Cooling Fork | Blue tape leads to the long Cold Aisle with a pulsing tailwind. Red tape leads to the short Hot Aisle where two lanes of flame take turns. A status tower shows the burn phase from 20 m out. |
| 27-29 | 9 | Cooling Tower | Both aisles merge at a huge humming cylinder ringed in lights. |
| 29-31 | 12 | Generator Hall | Huge spinners and electrical arcs across one lane at a time, warned by a rising hum and amber lamps. |
| 31-37 | 25 | Cable Trench | Dips 1 m at 4.5 degrees and climbs back, walled in rainbow cable bundles. Compression before the dome. |
| 37-39 | 9 | Back to Core | Left into the dome, and the breaker comes into view. |

**Later laps.** Lap 2: all lighting goes red, alarms start, Cold Aisle fans reverse, and the arc cycle tightens. At the end the dome narrows to a funnel at the lever.

**Signature moment.** The finish. The winner slams into the giant breaker lever and the whole map relights room by room in a wave racing away from the core, with every fan spinning up and every rack blinking at once. On the way there, lap 2 sends a red alarm wave running down Rack Canyon with you.

**Shortcuts and alternate routes.**

- **A1 Hot Aisle** (3.5 m wide). The marquee risk. Always optional, always warned, with a gate right before the fork so a mistake is cheap. If you are caught by the flames, it costs about 4 s. Skips about 4 m. Worth about 0.5 s on a clean run.
- **A2 Patch Panel Pivot** (1.7 m wide). A 1.9 m side aisle behind the racks ending at what looks like a dead end, then a 1.7 m gap through the patch panel. After the stop and spin it is about break-even on an empty track, but it skips the slalom traffic, so it is an overtaking tool. About 6 m shorter than the main line.

**Chair-only trick.** The dead-end row looks like a mistake until you stop in 2 m at the end, spin 90 degrees and slip out through the 1.7 m patch-panel gap. Only a chair turns that fast in that little space. Bonus: a brave rider can stop dead at the mouth of a burning lane, let it finish, then go.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Hot Aisle flames. Two lanes burn in turn on a 7 s cycle with a 1.5 s warning. | Status tower visible 20 m out shows the phase, and lane lamps turn amber. | Ease off for half a second to arrive in the gap, or take the Cold Aisle. |
| H2 | Cold Aisle fans. Tailwind on lap 1, reversed on lap 2. | Bright ceiling streamers point the way the air is moving. They flip on lap 2. | Lap 2 headwind makes the Hot Aisle tempting, which is the point. |
| H3 | Generator arcs across one half of the hall on a fixed cycle. Tightens on lap 2. | Rising hum and amber lamps before each arc. | The other half is always clear. Hugging the generator is shortest and also where the arcs are worst. |

**Recovery areas.** A gate sits right before the fork. The Dome Curve and Dome straight are wide rest beats. The trench has a gate at its end, on the flat.

**Feasibility risks.** Switching lighting, fan direction and hazard timing on lap 2 is a small new script tied to the lap counter, and it must stay fixed. Dark scenes are harder to read on phones, so the racing line needs bright floor strips and hazards must be self-lit. The room-by-room relight must be cheap, so use emissive material swaps. Reversed wind needs a clear visual or it reads as unfair. Bots take the Cold Aisle by default. Lane widths at 3.5 m total need testing with the 1.08 m Recliner.

**Implementation difficulty.** 3 of 5. Lap-based hazard script and a relight wave are new. Geometry is simple.

**Why you run it again.** The flame clock is fixed but your arrival is not, so the correct aisle depends on how your lap went.

---

## 9. Q3 Earnings

*The floor is this quarter's sales graph, so you ride projected growth up in a lift and the market correction down a ramp.*

![Top-down layout](layouts/q3_earnings_top.svg)

**Layouts:** [top-down](layouts/q3_earnings_top.svg), [height along the route](layouts/q3_earnings_elevation.svg)

**Visual identity.** A presentation that has escaped the boardroom. A huge analytics hall where the road is a bright line graph, axis ticks run along the walls, bar-chart towers stand 4-8 m tall, and banners read WE ARE ALL VERY EXCITED.

**Format and target time.** Point-to-point standard race, one lift. Merges the three separate quarterly-review ideas: the road as a graph, the lift as a bar chart, and your own splits on the big screen. Standard tier, track length about 288 m. Target clean run about 74 s, casual about 88 s, slowest about 93 s (cap 100 s), 1 lift per race (6 s of riding and waiting). The main set piece lands about 74 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-16 | 55 | Q1 Slow Start | A long 2 degree rise past knockable cones labelled TARGETS, which exist to be missed. Slide: AGENDA: 1. PANIC. |
| 16-31 | 64 | Q2 Volatility | Bar Chart Canyon. Rolling humps around colour-coded towers, then two BURN RATE flame lanes that alternate. |
| 31-34 | 14 | Forecast Lobby | The two lift bays are two giant glowing bars labelled FORECAST and ACTUAL. |
| 34-40 | lift, 6 m up | Growth Lift | Up 6 m. Sign: PROJECTED. ACTUAL is always a little lower. |
| 40-50 | 45 | The Peak | A glass mezzanine at the top of the graph with the whole route visible below. Confetti cannons and pulsing fans. Sign: STRONG HEADWINDS. |
| 50-61 | 51 | Q4 Correction | The floor drops away into a long red slope. 9 degrees down a wide sweep, while the wall-sized screen turns red and reads ANY QUESTIONS? Main set piece. |
| 61-64 | 12 | Brief Recovery | A gentle 4 degree bump with a sign saying exactly that. |
| 64-74 | 47 | Results | A last corner and a dash through the boardroom doors. Your split for each quarter stands as a bar on the big screen. Finish arch: EVERYONE IS FINE. |

**Signature moment.** The doors of the ACTUAL lift open at the peak of the graph. You crest it, the applause cuts off, the floor drops away into a long red slope marked CORRECTION, and the wall-sized screen turns red and reads ANY QUESTIONS?

**Shortcuts and alternate routes.**

- **A1 Off the Books** (1.8 m wide). A filing-cabinet island hides a 1.8 m lane along the wall, cutting the first hump. The main lane stays visible beside it. Skips about 4 m. Worth about 1.0 s on a clean run.
- **A2 Creative Accounting** (1.8 m wide). A 1.8 m gap between the two tallest decorative bars on the inside of the Correction sweep. Narrow at the fastest point on the map, so brave riders only. Skips about 4 m. Worth about 0.5 s on a clean run.

**Chair-only trick.** The Reclassification. Bars 3 and 4 in the canyon have a 1.7 m gap facing sideways that looks like a data error. Pull alongside, stop, spin 90 on the spot and shoot through. It saves almost nothing, but you have technically moved your results into a different column.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | BURN RATE flames. Two half-width lanes alternate on a fixed cycle with amber warning. | Amber lamps and a floor strip about 3 s before the lane burns. | One side is always free. Cross over at the changeover. |
| H2 | The Peak fans. Pulsing headwind that slows you but cannot throw you. | Streamers and a sign reading STRONG HEADWINDS. | Tuck in behind another rider, or accept it. |

**Recovery areas.** Gates on the flat before the lift, on The Peak, and at the bottom of the Correction. The Brief Recovery bump and the Results straight are the rest beats after the plunge.

**Feasibility risks.** Humps must keep every transition rounded, because even a 6 degree kink threw riders in testing. Reading a line graph from a low chair camera is hard, so paint a 1 m bright line along the centreline and keep the wall charts huge. Correction speed may reach 7 m/s or so by estimate, which is why it is a wide sweep with a runout. Live bars on the big screen are text and scale only, so keep any reaction to race position cosmetic. Bots must wait for the lift in both bays.

**Implementation difficulty.** 3 of 5. Graph-shaped floor with many rounded height changes. New work is the live splits screen.

**Why you run it again.** The results screen shows your four quarters as bars, so you can see exactly which quarter let the company down.

---

## 10. Mandatory Wellness

*HR has made relaxation compulsory and it will be enforced at speed.*

![Top-down layout](layouts/mandatory_wellness_top.svg)

**Layouts:** [top-down](layouts/mandatory_wellness_top.svg), [height along the route](layouts/mandatory_wellness_elevation.svg)

**Visual identity.** Pastel reception, a raked zen garden, a cedar sauna, a pale yoga hall, a harp-playing elevator, and an indoor waterfall the height of the room. The calm voice on the speakers gets steadily less calm.

**Format and target time.** Point-to-point at the short end of spectacle, one lift, one big free-choice room. Spectacle tier, track length about 382 m. Target clean run about 93 s, casual about 110 s, slowest about 117 s (cap 140 s), 1 lift per race (5 s of riding and waiting). The main set piece lands about 76 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-14 | 54 | Reception | A wide right around a bubbling fountain. Soft music, potted plants, and a sign reading PLEASE RELAX IN AN ORDERLY FASHION. |
| 14-33 | 81 | Zen Garden | A 16 m wide room with two far-apart gates and no fixed route. Painted raked lines lead around rocks and bonsai. Pick your own line. |
| 33-45 | 58 | Sauna | A warm cedar corridor. Steam vents follow a breathing exercise: lamps count in for four, hold, then the lane blasts for four. The hazard is literally the breathing app. |
| 45-52 | 31 | Yoga Hall | The road sweeps around a slow 20 deg/s turntable the size of the room. PA: BREATHE HARDER. |
| 52-60 | 36 | Lily Floor | Low gravity over a pale floor of giant lily pads, with wide bends because grip is loose. |
| 60-65 | lift, 6 m up | Ascension Lift | Harps, and a 3 s journey that feels like judgement. |
| 65-75 | 43 | Waterfall Ramp | An 8 degree descent beside an indoor waterfall, with mist and rainbow lights. Signs read LET GO, LET GO, LET GO NOW. Main set piece. |
| 75-82 | 33 | Mist Terrace | A long flat runout through the spray where the pack bunches and scatters. |
| 82-93 | 46 | Gong Court | The final squeeze between rows of knockable meditation cushions. The PA finally screams YOU ARE AT PEACE. Finish through the gong. |

**Signature moment.** The Waterfall Ramp: a long descent alongside an indoor waterfall the height of the room, while signs read LET GO, LET GO, LET GO NOW, ending with a dash to a finish line that runs through the ring of an eight-metre gong that booms for every rider.

**Shortcuts and alternate routes.**

- **A1 Rock Garden Line** (1.8 m wide). The straightest route between the two gates threads a 1.8 m gap between two boulders. Skips about 5 m. Worth about 1.0 s on a clean run.
- **A2 Hub of Calm** (3 m wide). Cross the turntable through its still centre rather than around the rim. Shorter, but it changes your heading. Skips about 14 m. Worth about 0.5 s on a clean run.
- **A3 Staff Towel Cut** (1.7 m wide). A 1.7 m side lane past the towel racks, skipping one steam vent. About the same length as the main line.

**Chair-only trick.** The turntable hub. Park on the still centre, spin the chair to face the exit gap and leave in a straight line. Everyone else goes round the outside. It is the one moment in the race where stopping completely is the fastest choice.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Steam vents (a FlameLane in steam form). Fixed 12 s breath: 4 s in, 4 s hold, 4 s blast, alternating sides. | Wall lamps count in for four, then hold. The PA calmly counts along. | Take the side that is exhaling. The other half is always clear. |
| H2 | Lily Floor low gravity. Looser grip, no throw. | The floor glows pale and a sign reads FEEL LIGHTER. | Lift off the push in the bends. They are 14 m radius for a reason. |
| H3 | Turntable, 20 deg/s. Optional. It nudges your heading if you cross it. | Painted spiral on the disc and a sign reading HUB OF CALM. | Stay on the main road around it. |

**Recovery areas.** Lots of it, as befits the theme. Gates at both ends of the Zen Garden, on the Sauna centreline, and on the flat before and after the ramp. Mist Terrace is a long, plain, deliberate recovery.

**Feasibility risks.** I moved the turntable off the main road because its rim is a lip that can stop a caster. The Hub of Calm needs a flush rim with a gentle lead-in, and 20 deg/s needs confirming in place, since 30 deg/s was only proven parked. A free-choice room needs clear gates, and bots need a sensible centreline through it. Painted raked sand must be flat. Waterfall is emissive planes and particles, so watch phone cost. The gong ring must be wider than the 6 m racing width, hence eight metres.

**Implementation difficulty.** 3 of 5. Turntable and low gravity exist. The steam lamp sequence and waterfall are small new work.

**Why you run it again.** The Zen Garden has no set line, and the Hub of Calm is a timing puzzle. Medal times reward people who stop being relaxed about it.

---

## 11. 100 Years of Synergy

*The new-hire orientation tour goes through a century of company history, and every decade hates the last one.*

![Top-down layout](layouts/hundred_years_of_synergy_top.svg)

**Layouts:** [top-down](layouts/hundred_years_of_synergy_top.svg), [height along the route](layouts/hundred_years_of_synergy_elevation.svg)

**Visual identity.** One building, six eras, separated by fire doors: a sepia 1926 typing pool, a smoky orange 1962 ad agency, a neon 1985 power office, a 2003 grey cubicle farm, a 2024 start-up of beanbags, and the blank white 2099. Each door has a giant year above it.

**Format and target time.** Point-to-point spectacle, one lift, one big ramp. Spectacle tier, track length about 408 m. Target clean run about 99 s, casual about 118 s, slowest about 126 s (cap 140 s), 1 lift per race (5 s of riding and waiting). The main set piece lands about 58 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-16 | 65 | 1926 Typing Pool | Desaturated sepia, brass lamps, typewriters clattering. Desk rows form three lanes and a wide first left. |
| 16-29 | 55 | 1962 Ad Agency | Orange carpet and smoke haze. Everyone is at lunch and has been since Tuesday. |
| 29-33 | 20 | Mail Tube | A pneumatic mail corridor where a tailwind gives the first burst of real speed. |
| 33-49 | 68 | 1985 Power Office | Neon grid floor and beige computers. A mainframe overheats and vents flame across one lane. |
| 49-54 | lift, 6 m up | IPO Lift | Signs count 1995, 1998, 1999, IPO, to the sound of champagne. The next shortcut is teased through the glass back wall. |
| 54-61 | 34 | Dot-Com Crash | The doors open at the top of the bubble and the floor is literally a 10 degree share-price graph plunging into the cubicles below. Main set piece. |
| 61-76 | 64 | 2003 Cubicle Farm | Grey partitions, falling paper and a crashing ticker. The main route loops all the way round a block of cubicles. |
| 76-85 | 37 | 2024 Start-Up | Beanbags to knock, ping-pong, kombucha taps, a neon sign reading HUSTLE, and a giant box you are told to think outside of. The most crowded the race has been. |
| 85-99 | 66 | 2099 | Everything is white and silent except a mild float of low gravity and one robot CEO. Finish at a glowing time capsule stamped with the winner's name for the year 2199. |

**Signature moment.** The Dot-Com Crash. The lift rises as the year counter and a stock price soar to the sound of champagne, the doors open at the top of the bubble, and the floor is literally a share-price graph plunging into the cubicle farm below.

**Shortcuts and alternate routes.**

- **A1 Typing Pool Gap** (1.8 m wide). A 1.8 m gap between the rows, skipping the wide first left. Skips about 4 m. Worth about 0.5 s on a clean run.
- **A2 Cubicle Cut** (1.7 m wide). A 1.7 m route straight through the partitions, with two square turns. Hard to read and very rewarding. Skips about 31 m. Worth about 4.0 s on a clean run.
- **A3 Inside the Box** (1.8 m wide). The sign says THINK OUTSIDE THE BOX, and this is a 1.8 m door straight through it. Doors are offset, so you stop inside and turn in total darkness. Costs about what it saves, and nobody can bump you in there. About 3 m shorter than the main line.

**Chair-only trick.** The Cubicle Cut makes two square turns in 4 m. A chair simply stops, spins and pushes, which is exactly how the office worker it is parodying leaves a cubicle.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Mail Tube tailwind. A speed gift with a bill: the next corner comes quickly. | Streamers and a whooshing sound, and a painted arrow on the floor. | Ease off before the 1985 door. |
| H2 | Mainframe vent flames across half the room on a fixed cycle. | Beige computers flash amber and the mainframe bleeps for 1.5 s. | The other half is always free. |
| H3 | Mild low gravity in 2099. Loose but safe. | The floor glows white and papers start floating. | Steer early. It is a straight, so it is mostly a feeling. |

**Recovery areas.** A gate at every fire door, which also makes each era feel like a stage. The long 2099 straight is the final plain stretch before the line.

**Feasibility risks.** Six looks means six material and sign sets, so strict re-use of props with colour changes. Fire doors must be flush openings with no threshold step. The crash ramp needs a long rounded run-out, as chairs may arrive fast. Low gravity on the final straight must be mild so the finish does not feel floaty. Check tailwind speed against the corner after it. The Cubicle Cut goes through the middle of a loop, so it needs a floor piece joined to the ribbon.

**Implementation difficulty.** 4 of 5. Six looks are the main cost. Mechanics all exist.

**Why you run it again.** The eras are quick and funny, and the Cubicle Cut is worth finding and hard to nail.

---

## 12. Demolition Day

*The building gets knocked down at five o'clock and your team's meeting has overrun.*

![Top-down layout](layouts/demolition_day_top.svg)

**Layouts:** [top-down](layouts/demolition_day_top.svg), [height along the route](layouts/demolition_day_elevation.svg)

**Visual identity.** A condemned tower with its outer walls already gone. A top-floor boardroom, gutted floors looking onto a dusty orange city, a collapsed floor slab, hazard tape everywhere, and countdown clocks spray-painted on the pillars.

**Format and target time.** Point-to-point spectacle, downhill by three ramps, no lifts, 18 m of total drop. Spectacle tier, track length about 442 m. Target clean run about 102 s, casual about 122 s, slowest about 131 s (cap 140 s), no lifts. The main set piece lands about 70 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-11 | 40 | Top Floor Boardroom | A huge table shapes the opening line, then double doors open onto the gutted floor. A whiteboard reads 5:00 DEMOLITION, circled twice and ignored. |
| 11-17 | 29 | Gutted Floor | One side of the building is missing, so the whole city is a wall of sky. Pillar slalom on the inside. |
| 17-27 | 43 | Ramp One | 8 degrees down. Countdown clocks on the pillars read 4:59, 4:58. |
| 27-43 | 68 | Wrecking Ball Hall | The ball swings through the outside half on a fixed 4 s rhythm, its path painted red on the floor. The safe inside lane is longer. |
| 43-53 | 47 | The Slab | An entire floor has fallen and now hangs at 10 degrees as a ramp, with snapped pipes and hanging lights. Rounded both ends. |
| 53-61 | 36 | Slab Landing | Long enough to shed slab speed and take a breath. |
| 61-81 | 88 | Sales Floor | Sales are still on the phone, oblivious, among knockable desks and boxes, while blasts fire down the room in a rolling sequence behind the pack, always leaving a warned open lane. Main set piece. |
| 81-94 | 57 | Front Doors | Last 8 degree ramp out through the front doors with dust rolling from behind. |
| 94-102 | 36 | The Plaza | Debris cones narrow the road to 3.5 m toward the safe line and the plunger. |

**Signature moment.** The race ends with a look back: as the leader crosses the safe line, the foreman presses the plunger, charges fire floor by floor from the top, and the tower you just raced through sinks into a dust cloud behind the podium.

**Shortcuts and alternate routes.**

- **A1 Pillar Slalom** (1.8 m wide). A 1.8 m route between damaged columns on the inside of the first bend. Skips about 3 m. Worth about 0.5 s on a clean run.
- **A2 Through the Arc** (3 m wide). The short line goes straight through the wrecking ball's painted path. Entirely about timing: mistime it and you are thrown. Skips about 3 m. Worth about 0.5 s on a clean run.
- **A3 Desk Row Dash** (1.7 m wide). A 1.7 m aisle through the Sales floor that shields you from the blasts, blocked by a single knockable box you must clip gently. About 2 m shorter than the main line.

**Chair-only trick.** Stop and go at the ball. A chair brakes from full speed in under 2 m, so you can park one chair-length from the red paint, wait a heartbeat, and go the instant the ball passes. A car has no version of this.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Wrecking ball. Fixed 4 s swing through the outer half. A hit throws you. | Its entire path is painted red on the floor, and a siren lamp fires before each swing. | Stay on the inside lane, or cross the paint right behind the ball. |
| H2 | Rolling blasts on the Sales Floor. FlameLanes in a timed chain, alternating sides, firing in order down the room. | Each blast zone has a floor stripe and a blinking charge box for 1.5 s. | There is always a warned open lane. Move to it, or take the Desk Row Dash. |

**Recovery areas.** Gates at every floor change, all on the flat. Slab Landing is a deliberate 36 m calm after the steepest moment. The open side of the building has a full-height invisible wall styled as hazard tape, so nobody falls out.

**Feasibility risks.** The pendulum is a new moving object, though a tuned spinner can likely do it, and a hit must throw reliably and read clearly. The open side needs an invisible full-height wall to prevent falls. The collapse finale must be off-track primitives sinking with particles, and has to run on phones. Rolling blasts need testing so that the pack cannot be trapped. Slab transitions need rounding of 6 m or more so it does not read as a jump.

**Implementation difficulty.** 4 of 5. Pendulum, blast chain and collapse finale are new. Long route with lots of art.

**Why you run it again.** Timing the ball is a skill that improves every run, and the collapse never stops being satisfying.

---

## 13. Climbing the Corporate Ladder

*Every lift is a promotion, the carpet gets thicker each floor, and at the top the CEO is flying off with your pension.*

![Top-down layout](layouts/corporate_ladder_top.svg)

**Layouts:** [top-down](layouts/corporate_ladder_top.svg), [height along the route](layouts/corporate_ladder_elevation.svg)

**Visual identity.** One tower, bottom to top: concrete Mailroom, beige Open Plan, marble Executive Suite, then a windy sunset Roof. The floor materials visibly improve as you get promoted. Banknote confetti follows the CEO, who is always one floor ahead in a glass lift.

**Format and target time.** Point-to-point spectacle, three lifts, four floors. Merges the corporate ladder and CEO escape ideas. Spectacle tier, track length about 381 m. Target clean run about 106 s, casual about 123 s, slowest about 131 s (cap 140 s), 3 lifts per race (18 s of riding and waiting). The main set piece lands about 77 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-21 | 85 | Mailroom | Rank: INTERN. Concrete, knockable mail carts and parcels, and pneumatic tube vents. Sign: START AT THE BOTTOM. |
| 21-27 | lift, 6 m up | Lift 1 | Glass, so you see the Mailroom shrink. Sign: PROMOTED TO JUNIOR ASSOCIATE. NO RAISE. |
| 27-34 | 30 | Open Plan | Beige, with two alternating flame lanes labelled PERFORMANCE IMPROVEMENT PLAN. One side is always free. |
| 34-37 | 13 | Cost Centre Corner | A wide right with a door marked FAMILY ONLY on the inside. |
| 37-49 | 53 | Back Office | Knockable monitors and a corridor of filing boxes. |
| 49-55 | lift, 6 m up | Lift 2 | Smooth jazz. Sign: PROMOTED TO SENIOR JUNIOR ASSOCIATE. |
| 55-62 | 30 | Boardroom Floor | A long conference table shapes the line. Thick rugs, polished marble strips and very quiet people. |
| 62-65 | 14 | Middle Management | A sweeping right past the Revolving Door of Middle Managers. |
| 65-79 | 61 | Fireplace Lounge | Rugs, armchairs, a wall-length aquarium, and giant fireplaces that blast across one lane at a time. |
| 79-85 | lift, 6 m up | Lift 3 | The roof opens and the lift rises straight out of the building into a sunset, with the helicopter dead ahead. Sign: PROMOTED TO VICE PRESIDENT OF VICE. |
| 85-95 | 45 | Roof Approach | Sunset, glass rails, and the CEO's chair being winched aboard as the doors open. |
| 95-106 | 50 | Helipad Spiral | One tightening turn around the pad with pulsing rotor wash marked by streamers and a warning beacon. Finish on the helipad itself, where the winner grabs the suitcase. Sign: CONGRATULATIONS, YOU NOW OWN THE DEBT. |

**Signature moment.** The third lift rises straight out of the building through an opening roof into a sunset, with the helicopter hovering dead ahead and the CEO's chair visibly being winched aboard as the doors open. You claw across the roof through rotor wash as the sign above the finish reads CONGRATULATIONS, YOU NOW OWN THE DEBT.

**Shortcuts and alternate routes.**

- **A1 Nepotism Door** (1.8 m wide). A 1.8 m door marked FAMILY ONLY through a cabinet island on the inside of the corner. Skips about 6 m. Worth about 1.0 s on a clean run.
- **A2 Revolving Door** (3 m wide). Four spinner arms at about 20 deg/s, 6 m across, beside the main corridor. Time it and you skip the corner. Mistime it and you go around with the managers. Skips about 5 m. Worth about 0.5 s on a clean run.

**Chair-only trick.** Join the Revolving Door. Stop dead in front of a wedge, roll in, and let the arm carry you round a quarter turn while you spin to face the exit. You are, for one brief moment, in middle management. Only a chair can sit still and be promoted sideways.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Performance Improvement Plan flames. Two lanes alternate, split by a low wall of desks. | Amber floor strip and a flashing HR lamp, 1.5 s before each burn. | One side is always free. |
| H2 | Fireplaces blast across one lane at a time on a fixed cycle. | Mantel lamps come on before each blast. | Take the other half of the room. |
| H3 | Rotor wash wind. Pulses, pushing you outward. Never throws you. | Streamers along the rail and a warning beacon on the pad. | Take the inside line between pulses. The rail is padded and full height. |

**Recovery areas.** Every lift is a rest, and every floor has a gate at its start. The Roof Approach is long and plain before the final spiral.

**Feasibility risks.** Three lift pairs is a lot of build, and lifts are about 17 percent of race time, so each ride needs something to watch: the rival lift, the rising view, the sign. Lifts bunch the pack, which erases a leader's work, so test whether staggered bays reward arriving first. Rugs must have no collider, since even a thin step stops a caster. The spinner arms must be off the main line, with the tip speed under the 2.6 m/s impact limit. Rotor wind must never push a chair into the rail hard enough to throw. Winching is simple but new scripted work.

**Implementation difficulty.** 4 of 5. Most lifts and art of any map except the finale. Mechanics exist.

**Why you run it again.** Bay choice, arriving first at the lift, and the Revolving Door give a skilled rider something to do on every floor.

---

## 14. Afterparty in Orbit

*The office party got so good that the elevator kept going, and now Accounting is in space.*

![Top-down layout](layouts/afterparty_in_orbit_top.svg)

**Layouts:** [top-down](layouts/afterparty_in_orbit_top.svg), [height along the route](layouts/afterparty_in_orbit_elevation.svg)

**Visual identity.** A disco-lit party floor, a buffet corridor, a carpeted low-gravity office ring above a giant Earth, a glowing re-entry ramp, then back to the same party, which has become much worse. It stays an office with walls and carpet in orbit, never a ribbon road in space.

**Format and target time.** Point-to-point spectacle, one tall lift. Merges the after-hours party, orbital office and gravity trial ideas. Spectacle tier, track length about 439 m. Target clean run about 110 s, casual about 129 s, slowest about 138 s (cap 140 s), 1 lift per race (8 s of riding and waiting). The main set piece lands about 73 percent of the way through the race.

**Route.**

| Time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-14 | 55 | Dance Floor | Disco tiles, confetti at the line, and one wide left around the DJ booth. Gary the robot dragon float sits asleep across the room. |
| 14-31 | 74 | Buffet Run | A corridor shaped by a long conference table of snacks with knockable punch bowls. Gary yawns one small warned flame down one lane, a safe preview of the finale. |
| 31-39 | lift, 12 m up | The Lift That Kept Going | Two staggered bays. The real rise is 12 m, but the floor sign counts 3, 4, 40, 400, ORBIT while the window backdrop swaps from city to stars. |
| 39-42 | 14 | Orbit Lobby | Normal gravity, carpet, and a sign: THEME: SPACE. BUDGET: ALSO SPACE. |
| 42-45 | 15 | Trial Expired | A sweeping bend that starts with normal grip and crosses a glowing floor line mid-corner into low gravity. Brake before the line. |
| 45-57 | 44 | Orbital Bend | A huge low-gravity bend with the Zero-G Boardroom walled off on the inside. Earth fills the windows, and papers and monitors drift. |
| 57-67 | 48 | Zero-G Straight | Low grip, floating office furniture, and the glow of the descent ahead. |
| 67-92 | 109 | Re-entry Ramp | A one-and-a-third-turn spiral down whose windows go from starry black to glowing orange as the chairs burn through the atmosphere. Confetti turns to sparks. Main set piece. |
| 92-110 | 80 | Party Has Escalated | Burst through a WELCOME BACK banner. Disco at full tilt, and Gary, now awake, straddles the final straight and breathes fire left, then right, on the DJ's beat. Finish across the DJ stage under a confetti blast. |

**Signature moment.** The re-entry ramp. Windows go from starry black to glowing orange as the chairs spiral down through the atmosphere, then you burst through a WELCOME BACK banner into the party, where Gary the robot dragon float is now awake.

**Shortcuts and alternate routes.**

- **A1 Speaker Stack Gap** (1.8 m wide). A 1.8 m gap between speaker towers that cuts the first turn. Seen on the way past, and costs a scrape if you are wide. Skips about 5 m. Worth about 1.0 s on a clean run.
- **A2 Zero-G Boardroom** (1.8 m wide). A walled meeting room on the inside of the bend with two 1.8 m doors set at 90 degrees to each other, with a table in the way. Skips about 15 m. Worth about 0.5 s on a clean run.
- **A3 Between Gary's Legs** (1.8 m wide). A 1.8 m wide, 2.6 m tall gap under the dragon that the flames never reach, but you must line it up exactly from 15 m out. About the same length as the main line.

**Chair-only trick.** Aim while you slide. Steering controls rotation and the casters roll any direction, so at the Trial Expired line you can point the chair at the corner exit while it is still sliding sideways, then push the moment it lines up. A car cannot do this without losing the line. A chair just spins.

**Hazards.**

| Mark | Hazard | Warning | How to avoid it |
|---|---|---|---|
| H1 | Gary's yawn. One small flame down one lane, warned, a preview only. | Gary's eye glows and the floor tile flashes amber. | The other lane is free. Teaches the finale safely. |
| H2 | Low gravity through the orbital floor. Grip roughly halves. | A glowing line across the floor, and signs. | Brake before the line. All low-grip corners are 14 m radius or wider. |
| H3 | Gary's fire. Left side, then right side, on the DJ's beat, with the centre gap always clear. | A full beat of warning lights on the floor, plain red tiles that never join the disco colours. | Go to the other side, or thread Between Gary's Legs. |

**Recovery areas.** The lift is a calm breath at about a third of the race. Gates at both ends of each big section and halfway down the spiral. The Orbit Lobby is normal gravity for one last moment of comfort.

**Feasibility risks.** Lift rise of 12 m in 6 s matches the tested rate of 2 m/s, but only 6 m has been measured. Speed on a 109 m descent is unmeasured, so test whether a 12 m radius holds. Low gravity probably halves grip, and that must be measured. The boardroom must be a walled part of a wide section, since the track is one centreline, and the gate must span both lines. Disco colour must not fight the warning colours on a phone, so keep lane tiles plain. Longest build in the set. Earth, particles and disco need a phone performance check.

**Implementation difficulty.** 5 of 5. The biggest map: long route, new spiral, set-dressing, and a primitive-built dragon.

**Why you run it again.** The grip boundaries are fixed lines, so learning exactly where to brake is a skill, and the boardroom is a very good reason to try again.
