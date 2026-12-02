# Selected Level Designs

The three maps picked in [MAP_RANKINGS.md](MAP_RANKINGS.md), each with every field a developer needs and a node list ready to type in.

| Slot | Map | Format | Race length | Clean | Casual | Slowest | Build stage |
|---|---|---|---|---|---|---|---|
| Primary | [Hot Desking](#1-hot-desking) | 2 laps | 298.8 m | 68.9 s | 82.3 s | 88.0 s | Polished vertical slice |
| Secondary | [Last Slice](#2-last-slice) | Sprint, 1 lift | 180.4 m | 49.8 s | 57.8 s | 61.2 s | Playable blockout |
| Third | [Afterparty in Orbit](#3-afterparty-in-orbit) | Spectacle, 1 lift | 389.9 m | 97.0 s | 114.3 s | 121.7 s | Production plan |

**Nothing here has been driven yet.** Every number comes from running these exact nodes through a line-by-line copy of `TrackPath.Build` (Scripts/Maps/Tracks/TrackKit.cs), sampled every 0.5 m. It is arithmetic, and a greybox must confirm it. Physics limits are from [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md).

## How to read the node lists

Node format is `new TrackNode(x, floorY, z, halfWidth, cornerRadius)`, in metres. These five facts about the kit shaped every list below.

1. **A slope is steeper in the middle than its average.** Height eases between nodes on a smoothstep curve, so the slope is zero at every node and peaks at **1.5 times the average** halfway along. Peak slope = atan(1.5 x height change / run). The foot of the ramp is rounded with radius L x L / (6 x height change).
2. **Every node is a flat spot.** A ramp with a node in the middle becomes two gentle ramps with a terrace between them. Afterparty's spiral uses that on purpose, with a flat apex at each corner.
3. **A corner silently shrinks if it would overlap a neighbour.** The tangent length is t = radius x tan(turn / 2). The kit reduces the radius only when t plus the neighbouring corner's t is longer than the leg between them. A collinear node has t = 0, so it is safe anywhere outside the arc. Each map has a corner table showing t against a stricter design margin of 0.49 x the shorter leg. The one deliberate exception is the funnel node before Working As Intended, which sits just outside the arc. None of these lists hit the real limit.
4. **Half width must stay under radius minus 0.4 along the whole arc,** or the inside edge of the floor folds over itself. Width eases between nodes (rule 5), so a wide neighbour drags width into the arc, and checking only the node's own value misses it. Hot Desking had two corners failing this until the review.
5. **Width also eases between nodes,** so a room's width needs nodes at both ends of the room, spaced by rule 3. Wall taper is kept under 25 degrees, because a wall strike at 4.5 m/s then stays under 4.5 x sin(25) = 1.9 m/s, below the 2.6 m/s throw limit.

**Lifts.** A lift joins two paths. `ElevatorBank.Build` is drive-through: Path A ends 2.32 m before the deck centre and Path B starts 2.32 m after it, on the same heading, as on the Proving Ground.

**Lift timing, and one correction to the brief.** Two bays do not quite hold the wait to 4 s at a 3 s ride. With the default dwell times (3.6 s at the bottom, 2.2 s at the top), the arithmetic is:

| Setup | Cycle = 2 x ride + 3.6 + 2.2 | Departure every (cycle / bays) | Average wait (half that + 0.7 s door close) | Worst wait (full gap + 0.7 s) |
|---|---|---|---|---|
| 3 s ride, 2 bays | 11.8 s | 5.9 s | 3.65 s | 6.6 s |
| **3 s ride, 3 bays (Last Slice)** | 11.8 s | 3.93 s | **2.67 s** | **4.63 s** |
| **3.5 s ride, 3 bays (Afterparty)** | 12.8 s | 4.27 s | **2.83 s** | **4.97 s** |

So both lift maps use three bays. `bays` is an existing parameter, but only two have ever been run, so test it. Do not shorten the 2.2 s top dwell: the exit only opens while more than 0.4 s remain, and a slow chair would ride back down. In bot testing on the Proving Ground (6.4 s between departures), waits ran from 3.5 s to 16 s, so bots need watching (`evidence/elevator_timing.txt`).

**Time model.**
- Drive time = distance / 4.5 m/s, slowed in corners tighter than 5.5 m radius (v = square root of 3.7 x radius).
- Add 2 s for the standing start. Add ride + average wait + 2 s restart for a lift, since a chair leaves the deck from a standstill.
- Casual = drive x 1.2 (3.75 m/s). Slowest = drive x 1.286 (3.5 m/s). Fixed costs are not scaled.
- The "time at 4.5 m/s" column in each node table is plain distance / 4.5, plus the lift after a lift. The track-length table under each list adds the start and corner losses.

**Flat maps use one collider.** Hot Desking and Last Slice are flat, so each floor is a single `TrackKit.Block` slab with a top at the floor height, and the ribbon is paint only. A single box has no seams, and shortcuts can leave the ribbon with no extra floor piece. Afterparty has a ramp, so it uses ribbons, and its shortcuts stay inside the ribbon width.

---

# 1. Hot Desking

**Build stage: PRIMARY, polished vertical slice.**

**Map name.** Hot Desking.

**One-sentence concept.** Management announced hot desking, and nobody read the memo closely enough to learn the desks are literally on fire.

**Visual identity.** A cheerful open-plan floor in pale birch and teal, with FLEXIBILITY IS A PERK posters, and desks arranged with terrible confidence. The fire is tasteful and on-brand. Two wall-sized Desk Booking boards glow green, amber and red, and each lane has its own lit sign above the entrance. It should look like a company that has a Chief Happiness Officer and no fire exit.

**Target duration.** Standard tier, 60 to 90 s. Clean 68.9 s, casual 82.3 s (about 85 s allowing 1.5 s per lap of flame hesitation), slowest 88.0 s (about 94 s with hesitation), under the 100 s cap. The portfolio version's casual run was 91 s, and this lap is 12 m shorter.

**Lap count.** Two laps of 149.4 m. Rolling through the line on lap 2.

**Intended skill level.** Beginner to finish, expert to win. Beginners can go through whichever lane is green. Experts plan the exit from Row A to arrive at Row B on the right beat, and gamble on Darren's Lane.

**Starting area.** A 10 m wide Home Straight. The line is at x = 20, with four chairs on a two-column grid behind it (`TrackKit.Grid` at s = 0, rows at 2.5 m and 6 m back). The first corner starts 18 m after the line, and Booking Board A is dead ahead on the far wall, teaching the colours before you need them: green is free, amber is booked, red is on fire.

**Route overview.** Times are a clean lap 1 in seconds from the green light.

| Clean time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-6 | 18 | Home Straight | Board A dead ahead. Pick a lane while everyone else is looking at each other |
| 6-9 | 12.6 | Booking Corner | Full-speed left, widening from 10 m to 13 m to spread the pack across three lanes |
| 9-13 | 20 | Hot Row A | Three 3.7 m lanes between desk rows, 16 m of flame zone. A 2 m hop gap halfway along. Sign: YOUR DESK IS WHEREVER YOU ARE BRAVE ENOUGH |
| 13-16 | 12.6 | Escape Bend | The calm exit, with the Supply Closet on the inside |
| 16-22 | 28.9 | Cold Desks | A shallow S around a desk island, 7 to 8 m wide. Knockable laptops and boxes. The race's overtaking room. Sign: PLEASE CLEAR YOUR DESK EACH EVENING |
| 22-24 | 8.7 | Facilities Bend | Quick left, with Board B ahead on the way in |
| 24-30 | 26.5 | Hot Row B | Three 3.5 m lanes, 13 m of flame zone, on a different clock. The inside lane is Darren's |
| 30-32 | 6.8 | Working As Intended | The one braking corner, 4 m radius, past the facilities desk and its sign |
| 32-35.5 | 15.5 | Back to the line | Widening dash to the lap line |

**Major turns.**

| Turn | Type | Why it matters |
|---|---|---|
| Booking Corner | 90 deg left, 8 m radius, full speed | Sorts the pack into lanes. You choose your lane here |
| Escape Bend | 90 deg left, 8 m radius, 13 m wide | Three lanes merge. Inner lane exit gives the Supply Closet |
| Cold Desks S | 22.6 / 45.2 / 22.6 deg at 6 m | Full speed, but the island makes you choose a side, and the wrong one traps you behind someone |
| Facilities Bend | 82.9 deg left, 6 m radius | Short run-up, so your entry line sets which lane you can reach |
| Working As Intended | 97.1 deg left, 4 m radius, about 3.85 m/s | The funnel from 12 m to 6.8 m. The only corner that makes you brake |

**Surface types.** One physical surface everywhere: a single flat slab, so grip never changes and the fire is the only thing to think about. Visually: teal carpet tile on the straights, pale birch "bookable" floor down each lane with the FlameLane warning strip painted full length, and grey polished tile at the Facilities Bend.

**Elevation changes.** None, on purpose. All eleven nodes have floor y = 0, so every slope is atan(0 / run) = 0 degrees. Reading fire is the difficulty, so nothing else competes with it.

**Major obstacles.**
- Desk divider rows, solid to the floor because chairs cannot go under desks. Row A has dividers at lateral -2.15 and +2.15, each 0.6 m wide: 7 m of desks, a 2 m hop gap, 7 m of desks. Row B has dividers at lateral -2.0 and +2.0, 0.5 m wide: 5.5 m, 2 m gap, 5.5 m.
- Filing-cabinet island inside the Escape Bend, forming the Supply Closet.
- Desk island beside the Cold Desks apex, on the north side: centre (23, 38.2), 6 m long by 1.6 m deep (x 20 to 26, z 37.4 to 39), solid to the floor. It stays at least 2.6 m clear of the centreline, so bots following the line never touch it. Its north side is a 2.2 m chair channel between the island and a back wall at z = 41.2, so the slab must reach z = 41.5 here.
- The facilities desk and Darren's Desk at the inside of the last corner.

**Environmental interactions.** Booking Board A hangs on the wall at (54, 1) facing the Home Straight, and Board B at (-4, 36) facing Cold Desks. Each is 12 m wide and 4 m tall, with three lane blocks that follow the FlameLane states. Knockable laptops, monitors, boxes and paper stacks along Cold Desks and on the divider desks (decoration on top, solid desk beneath). Knockable toner boxes inside the Supply Closet. Sticky notes reading RESERVED: DARREN turn up everywhere, including places Darren could not possibly have reached.

**Moving hazards.** Nothing physically moves on this map. There are six FlameLanes on fixed clocks, always warned and always leaving a free lane. A throw costs about 7 s (2 s penalty, restart, and the distance back to the gate).

| Lane | Lateral | Centre (x, z) | Yaw | Half extents (x, y, z) | Period | Warn | Burn | Phase | First burn (race clock) |
|---|---|---|---|---|---|---|---|---|---|
| A1, inside | -4.3 | 41.7, 20 | 0 | 1.85, 1.2, 8 | 10.5 | 2.5 | 2.0 | 5.7 | 7.3 s |
| A2, centre | 0 | 46, 20 | 0 | 1.85, 1.2, 8 | 10.5 | 2.5 | 2.0 | 2.2 | 0.3 s |
| A3, outside | +4.3 | 50.3, 20 | 0 | 1.85, 1.2, 8 | 10.5 | 2.5 | 2.0 | 9.2 | 3.8 s |
| B1, Darren's Lane | -4 | 6.50, 19.75 | 187.1 | 1.75, 1.2, 6.5 | 5.5 | 2.0 | 1.5 | 3.45 | 4.05 s |
| B2, centre | 0 | 2.53, 20.25 | 187.1 | 1.75, 1.2, 6.5 | 11 | 2.0 | 1.5 | 0.7 | 1.3 s |
| B3, outside | +4 | -1.44, 20.75 | 187.1 | 1.75, 1.2, 6.5 | 11 | 2.0 | 1.5 | 6.2 | 6.8 s |

*Is there always a safe lane? The arithmetic.* A lane is safe to enter from the end of its burn until the moment you would still be inside when it next lights. That window is period - burn - transit time. Lanes are staggered, so if the window is at least as long as the stagger, one lane is always open.

| Row | Stagger | Flame zone | Transit at 4.5 m/s | Window at 4.5 m/s | Transit at 3.5 m/s | Window at 3.5 m/s | Always a safe lane? |
|---|---|---|---|---|---|---|---|
| A | 3.5 s | 16 m | 3.56 s | 10.5 - 2 - 3.56 = 4.94 s | 4.57 s | 3.93 s | Yes, down to 3.2 m/s |
| B (lanes 2 and 3 only) | 5.5 s | 13 m | 2.89 s | 11 - 1.5 - 2.89 = 6.61 s | 3.71 s | 5.79 s | Yes, down to 3.25 m/s |

Darren's Lane is excluded from that proof on purpose: 5.5 - 1.5 - 2.89 = 1.11 s of opening in every 5.5 s.

*Amber is 2.5 s on Row A and 2.0 s on Row B* (Row B was 1.5 s in the portfolio).

*Lap 1 at clean pace.* You reach Row A at 9.7 s and leave at 13.3 s. A1 finished burning at 9.3 s, A2 burns from 10.8 s and A3 from 14.3 s. So the centre lane ignites while the pack splits left and right around it, which is the opening clip. On lap 2 you arrive at 43.1 s and only the inside lane is clean. Same clock, different answer.

**Shortcuts.** Both work because the floor is one slab.

| Route | Width | Line length (m) | Main line length (m) | Skips (m) | Alt time = length / speed + cost (s) | Main time (s) | Net gain (s) |
|---|---|---|---|---|---|---|---|
| Supply Closet | 1.8 m | 12.3 | 17.5 | 5.2 | 3.1 + 0.3 = 3.4 | 3.9 | 0.5 |
| Darren's Door | 2.0 m | 18.9 | 30.5 | 11.6 | 4.2 + 0.3 = 4.5 | 7.0 | 2.5 |

- **Darren's Door.** At the end of Darren's Lane, a 2 m gap in the funnel wall beside Darren's Desk, centred near (7, 11.5), cuts the corner: (5.69, 13.3) to (8.6, 9.8) to (13, 4.5) to (19, 0). It skips the only braking corner. It pays about 2.5 s, up from 0.5 s, so the judges' complaint is answered. But you can only use it from the lane that opens 1.11 s in every 5.5 s. A throw costs about 7 s, so it breaks even at 2.5 x p = 7 x (1 - p), or a success rate of about 74 percent.
- **Supply Closet.** A 1.8 m slot on the inside of the Escape Bend, at radius 2.9 m around (38, 28), 3.3 m/s through the bend. Full of knockable toner boxes. Modest, about 0.5 s, but it is available from the safest lane on lap 1.

**Chair-only trick.** The panic hop. If the lane goes amber on you, use the 2 m gap halfway along: stop inside 2 m, swivel, slip sideways into the free lane and push on as the desks catch behind you. A car would need a three-point turn and a good lawyer.

**Alternate routes.** Three lanes per row, per lap, with the hop gap between them, plus the two shortcuts. Cold Desks has two sides around the island.

**Overtaking areas.** The three-lane split into Row A, where a better read beats a faster chair. Cold Desks, 28.9 m at 7 to 8 m wide, the best place to pass. Facilities Bend entry. The Home Straight after the last corner, because exit speed from a 4 m corner turns into a pass over 15 m of widening floor.

**Recovery areas.** Cold Desks and the Home Straight are the rest beats. Each row has a gate 3.5 m before its flames, so a thrown rider returns next to the problem with time to read it.

**Checkpoints.** Hand-placed with `TrackKit.AddGate`, because the even spacing of `TrackKit.Route` would put a gate inside a flame zone. Gates span the full local width, so every lane counts, and both shortcuts cross every gate.

| Gate | Where | Path | path s (m) | x | y | z | Gate half width (half width + 0.5) |
|---|---|---|---|---|---|---|---|
| G0 | Start and lap line | A | 0.0 | 20.0 | 0.00 | 0.0 | 5.5 |
| G1 | Before Hot Row A, 3.5 m of clear floor to the flames | A | 31.0 | 46.0 | 0.00 | 8.5 | 7.0 |
| G2 | Escape Bend, after Row A | A | 56.8 | 43.7 | 0.00 | 33.7 | 7.0 |
| G3 | Cold Desks apex. Add it with `TrackRoute.AddGate` and widen 4.5, so it also covers the channel north of the island | A | 78.5 | 22.5 | 0.00 | 34.0 | 8.0 |
| G4 | Before Hot Row B, 3.5 m of clear floor to the flames | A | 101.1 | 3.8 | 0.00 | 30.3 | 6.0 |
| G5 | Row B exit, 1.1 m after the flames and before the funnel. Wide enough to catch riders heading for the Door | A | 118.8 | 1.6 | 0.00 | 12.7 | 6.5 |

**Respawn behaviour.** At the last gate passed, facing along the track, with the kit's 2 s penalty. No respawn pose is inside a flame zone. A rider respawning at G1 or G4 sees the row's colours immediately.

**Main spectacle.** The ignition ripple: the lanes light one after another across the row like a shift roster, as the Booking Board flips and four chairs commit. Whoever guessed wrong sees a sticky note reading RESERVED: DARREN just before being thrown. Biggest on lap 2 at Row A, 42 to 47 s, about 65 percent through the race, where only one lane is clean.

**Final racing section.** Lap 2: Row B from 57.9 s, with one last choice between a safe lane and Darren's. Then the funnel into Working As Intended, which has no flames, so nobody is thrown at the last corner by something they could not fix. Then 15 m of widening floor to the line. Darren's Door is the final gamble, and it is the most fun way to lose first place.

**Finish-line presentation.** A checkered line under a banner reading THANK YOU FOR YOUR FLEXIBILITY. The Booking Board flips every desk to RESERVED and displays the winner's name. Confetti from two emitters. A facilities worker walks up to a burning desk and places a wet-floor sign on it.

**Mobile performance considerations.**
- Flames: six lanes, but burn windows inside a row never overlap and the rows are on opposite sides of the room, so no more than two emitters are on at once. Cap each at about 40 particles. The portfolio's seven lanes could have had several burning at once.
- Reading on a phone: colour blocks do the work, and text is seasoning. Each lane has a 3.4 m wide sign above the entrance, about 10 degrees of view at 20 m, and the floor strip runs the full lane.
- Boards are six big quads and a few TextMeshes, updated only on state change.
- FlameLane uses a material property block per lane, which breaks batching for those renderers. That is about 12 draw calls, affordable.
- Combine desks into one static mesh per row. Knockable props stay separate, so limit them to about 30. No real-time lights on the map. Budget target, not yet measured: 60 draw calls.

**Required assets.** Existing: desk, monitor, laptop, boxes, filing cabinet, papers, cones, wet-floor signs, whiteboard, FlameLane, TextMesh signs, confetti. New: Booking Board display (two boards), lane entrance sign, floor warning-strip material, Darren's Desk with sticky note, slab and wall setup. New code is small: a board that reads FlameLane state, and a bot lane picker.

**Potential physics problems.**
- Set `raceClock = true` on every FlameLane, so it counts from the green light and not from when the object was created. Without it the schedule above is not repeatable. The field exists, and the portfolio build should be checked for it. With the race clock, lanes sit at their phase value during the countdown, so B1 (phase 3.45) shows as burning on the grid clock. Harmless, but check it reads as intended.
- Desks must be solid to the floor, including under the desktop. Riders are at least 1.65 m tall, so a chair wedged beneath a desk edge is a real risk.
- Funnel into the last corner: width tapers at atan(1.5 x 2.6 / 8.67) = 24.2 degrees, so a wall strike is about 4.5 x sin(24.2) = 1.84 m/s, under the 2.6 m/s limit. Four chairs arriving at once may still pile up.
- Darren's Door rejoins the Home Straight at about 37 degrees, 1 m before the line at (19, 0), across other riders' line. Chair-to-chair contact is not yet measured.
- Hop gap must be tested with the 1.08 m Recliner.
- Bots: use `FlameLane.ClearDuring(distance / speed, distance / speed + transit)` to choose a lane, and aim for a free one. They must not all pick the same one.
- Slab top must be exactly y = 0, and props must not add any lip on the driving line.

**Implementation difficulty.** 2 of 5. FlameLane exists. New work is the slab setup, the board and bot lane choice.

**Expected replayability.** High. The two rows run on different clocks (10.5 s and 11 s), so the way you exit Row A decides what is open at Row B, and a fixed clock means that plan can be learned. Timed segments for Row A, Cold Desks and Row B give people a target for a short session.

## Hot Desking node list

```csharp
var pathA = TrackPath.Build(new[] {
    new TrackNode(20f, 0f, 0f, 5f, 8f),   // Start line
    new TrackNode(46f, 0f, 0f, 6.5f, 8f),   // Booking Corner
    new TrackNode(46f, 0f, 36f, 6.5f, 8f),   // Escape Bend
    new TrackNode(29f, 0f, 36f, 4f, 6f),   // Cold Desks in
    new TrackNode(23f, 0f, 33.5f, 3.5f, 6f),   // Cold Desks apex
    new TrackNode(17f, 0f, 36f, 4f, 6f),   // Cold Desks out
    new TrackNode(4.5f, 0f, 36f, 5.2f, 6f),   // Facilities Bend
    new TrackNode(3f, 0f, 24f, 6f, 8f),   // Row B entry
    new TrackNode(1.65f, 0f, 13.2f, 6f, 8f),   // Row B exit
    new TrackNode(0.575f, 0f, 4.6f, 3.4f, 8f),   // Funnel end (collinear, sets the width before the corner)
    new TrackNode(0f, 0f, 0f, 3.4f, 4f),   // Working As Intended
}, closed: true);
```

| # | Section | Node | x | floor y | z | half width | corner radius | path s (m) | race distance (m) | time at 4.5 m/s (s) |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Home Straight | Start line | 20 | 0 | 0 | 5 | 8 (straight, unused) | 0.0 | 0.0 | 0.0 |
| 2 | Booking Corner | Booking Corner | 46 | 0 | 0 | 6.5 | 8 | 24.3 | 24.3 | 5.4 |
| 3 | Hot Row A, Escape Bend | Escape Bend | 46 | 0 | 36 | 6.5 | 8 | 56.8 | 56.8 | 12.6 |
| 4 | Cold Desks | Cold Desks in | 29 | 0 | 36 | 4 | 6 | 71.9 | 71.9 | 16.0 |
| 5 | Cold Desks | Cold Desks apex | 23 | 0 | 33.5 | 3.5 | 6 | 78.5 | 78.5 | 17.4 |
| 6 | Cold Desks | Cold Desks out | 17 | 0 | 36 | 4 | 6 | 84.6 | 84.6 | 18.8 |
| 7 | Facilities Bend | Facilities Bend | 4.5 | 0 | 36 | 5.2 | 6 | 96.3 | 96.3 | 21.4 |
| 8 | Hot Row B | Row B entry | 3 | 0 | 24 | 6 | 8 (straight, unused) | 107.5 | 107.5 | 23.9 |
| 9 | Hot Row B | Row B exit | 1.65 | 0 | 13.2 | 6 | 8 (straight, unused) | 118.4 | 118.4 | 26.3 |
| 10 | Last corner | Funnel end | 0.575 | 0 | 4.6 | 3.4 | 8 (straight, unused) | 127.0 | 127.0 | 28.2 |
| 11 | Last corner | Working As Intended | 0 | 0 | 0 | 3.4 | 4 | 130.5 | 130.5 | 29.0 |
| - | Lap closes | Back to node 1 | 20 | 0 | 0 | 5 | - | 149.4 | 149.4 | 33.2 per lap |

Closed loop: `closed: true`. Node 1 sits on a straight, so s = 0 is exactly the start line.

**Corner check.**

| Node | Turn | Radius | Tangent length t = r x tan(turn / 2) | Limit 0.49 x shorter neighbour leg | Half width vs radius | Speed limit (v = sqrt(3.7 x r), capped at 4.5) |
|---|---|---|---|---|---|---|
| Booking Corner | 90.0 deg | 8.0 m | 8.00 m | 12.74 m | 6.5 < 7.6 | 4.50 m/s |
| Escape Bend | 90.0 deg | 8.0 m | 8.00 m | 8.33 m | 6.5 < 7.6 | 4.50 m/s |
| Cold Desks in | 22.6 deg | 6.0 m | 1.20 m | 3.19 m | 4.0 < 5.6 | 4.50 m/s |
| Cold Desks apex | 45.2 deg | 6.0 m | 2.50 m | 3.19 m | 3.5 < 5.6 | 4.50 m/s |
| Cold Desks out | 22.6 deg | 6.0 m | 1.20 m | 3.19 m | 4.0 < 5.6 | 4.50 m/s |
| Facilities Bend | 82.9 deg | 6.0 m | 5.30 m | 5.93 m | largest on arc 5.47 < 5.6 | 4.50 m/s |
| Working As Intended | 97.1 deg | 4.0 m | 4.53 m | 2.27 m margin not used (rule 3); real limit 4.53 + 0 <= 4.64 m leg, so no shrink | largest on arc 3.54 < 3.6 | 3.85 m/s |

**Same-level check.** The ribbon never crosses itself. Measured between actual ribbon edges, parts of the route more than 20 m apart along it stay at least 7.5 m apart. The closest pass is the funnel and the Home Straight, s = 121 and s = 141.

**Slope check.** All heights are 0, so run and rise are trivial: atan(0 / L) = 0 degrees, against limits of 7 up and 12 down.

**Track length against target.**

| Step | Sum | Result |
|---|---|---|
| Lap length, from the kit | 2 x 149.38 m | 298.8 m |
| Target check | 60 to 90 s, less 2 s start, x 4.5 m/s | 261 to 396 m. 298.8 m fits |
| Base drive | 298.76 / 4.5 | 66.39 s |
| Corner loss | Only the 4 m corner is under 5.5 m: 0.25 s a lap x 2 | + 0.51 s = 66.90 s |
| Clean | 66.90 + 2 s start | **68.9 s** |
| Casual | 66.90 x 1.2 + 2 | **82.3 s** |
| Slowest | 66.90 x 1.286 + 2 | **88.0 s** (cap 100 s) |

---

# 2. Last Slice

**Build stage: SECONDARY, playable blockout.** In scope: geometry, three-bay lift, all sixteen pods, gates, bots on three lines, one low-grip spill, signs in plain text. Out of scope for now: the pizza screen animation, kitchen dressing and lighting pass.

**Map name.** Last Slice.

**One-sentence concept.** Someone emailed the whole building "free pizza on 3", and it has become a war for the last slice.

**Visual identity.** A warm terracotta lobby with a giant screen showing one slice of pizza that loses a topping every time someone passes a gate. Upstairs, a vast open-plan floor under low ceiling panels with a very large inflatable pizza slice hung over the far gate, visible from the lift doors. That answers the judges' "plain orange" note with one big silly landmark.

**Target duration.** Sprint tier, 40 to 60 s. Clean 49.8 s, casual 57.8 s, slowest 61.2 s, under the 65 s cap.

**Lap count or sprint format.** Point-to-point sprint, one lift, three bays.

**Intended skill level.** All levels. A beginner follows the middle of the room. Experts argue about routes.

**Starting area.** Lobby Grid: 14 m wide, polished floor, four chairs at `TrackKit.Grid` s = 12 on Path A. The first bend is 11 m after the line. The lift status lights are visible from the grid, so the first decision is made at the start.

**Route overview.** Clean-run times.

| Clean time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-4 | 11.1 | Lobby Grid | The slice is on the big screen, complete, for now |
| 4-10 | 24.3 | Planter Field | Fixed planters offer a wide outer line or a tighter central line through a left-right sweep |
| 10-12 | 11.8 | Lift Lobby | Three bays. Lamps: green boarding, amber leaving, red moving. Decks at 5.1 m spacing |
| 12-20 | lift, 4.2 m | The Pizza Elevator | 3 s ride. Sign: THE PIZZA KNOWS YOU ARE COMING |
| 20-35 | 65.9 | Open Plan Prairie | A 16 m wide L-shaped room with one far gate. Pods, a glass management suite and no compulsory route. Main set piece |
| 35-37 | 12 | Pizza Pinch | A 4.5 m corridor with smell-lines painted on the walls. Compression before the finish |
| 37-41 | 16.4 | Kitchen Corner | Bursts out into a full-speed right at 6 m radius |
| 41-50 | 38.8 | Kitchen Run | Shallow S and a final straight to the counter, with one box left on it |

**Major turns.**

| Turn | Type | Why it matters |
|---|---|---|
| Planter sweep | 32 deg left, then 32 deg right at 10 m | Full speed. Choosing a side here sets which bay you can reach |
| Prairie elbow | 90 deg left, 10 m radius, 16 m wide | The turn everyone argues about: through the Suite, round the middle, or round the windows |
| Kitchen Corner | 90 deg right, 6 m radius | Right at the end of the compression, so the exit counts |
| Kitchen S | 26.6 deg each way, 8 m radius | Last chance to get alongside |

**Surface types.** Two slabs, each one collider, so no seams. Lower: polished stone look. Upper: grey carpet tile with three optional coloured tape lines, explained below. The lift decks are the only moving surface. One low-grip soda spill. Pizza-box cardboard decals near the finish.

**Elevation changes.** One lift, 4.2 m up, a real office storey. Lift rate 4.2 m / 3 s = 1.4 m/s, below the tested 2 m/s. The portfolio's 7 m was above the tested 6 m, and nothing passes underneath, so nothing was gained by it. There are no ramps, so every driven slope is 0 degrees.

**Major obstacles.** Fixed planters in the lower room. Sixteen 3.2 x 1.6 m desk pods (listed below). A walled glass Management Suite occupying the inside of the L, x 61 to 84, z 18 to 38. The Pizza Pinch.

**Environmental interactions.** Knockable pizza boxes, a soda crate, paper and laptops on pods. The screen loses toppings as gates are passed, purely cosmetic and tied to no race position. Colleagues holding empty plates turn to watch you go by.

**Moving hazards.** The lift decks. Nothing else moves. One static hazard: a spilled soda on the main line at the Prairie elbow, a LowGravityField (lift 0.6) box at (88, 4.2, 14.5), half extents 2.5, 1, 2.5. It slides you and cannot throw you. A fizzy orange decal plus a knocked-over crate, in view from the lift. Go around it or steer gently through it.

**Shortcuts.**

| Route | Width | Line length (m) | Main line length (m) | Skips (m) | Alt time = length / speed + cost (s) | Main time (s) | Net gain (s) |
|---|---|---|---|---|---|---|---|
| Middle Management | 1.8 m | 41.4 | 53.5 | 12.1 | 9.2 + 0.9 = 10.1 | 11.9 | 1.8 |
| Window Seat | 3 m | 44.4 | 34.6 | -9.8 | 9.9 + 0.0 = 9.9 | 7.7 | -2.2 |

- **Middle Management.** Through the glass Management Suite on the inside of the L: approach (66, 10) to (68.2, 13), a 2.6 m door in the south face at (72, 18), straight along a 16.97 m diagonal aisle between six offices to a 2.6 m door in the east face at (84, 30), then to (92, 42). The doors are measured along the wall: you cross them at 45 degrees, so 2.6 m gives the same 1.8 m clear as the aisle, and a 1.8 m door would only give 1.27 m. Past a row of managers who do not look up. Saves about 1.8 s of a 49.8 s race. Hit a door frame and you give it all back.
- This replaces the portfolio's chain of inside desk gaps. Measured against the real ribbon, that line saved 0.5 s, because the room's centreline already takes most of the inside of the L.

**Chair-only trick.** Spin on the deck. The ride is 3 s of doing nothing, so experts rotate in place, roll to the front edge, and leave already aimed and moving. `DeckHold` only damps sliding, so spinning should work, but it has never been tested on a moving deck. Also the only vehicle that can treat a 1.8 m aisle as a racing line.

**Alternate routes.**
- **Window Seat.** Swing wide around the elbow at about lateral +4: (76, 10), (82, 6.5), (87, 6), round to (95.5, 14.5), (95.5, 24), (92, 33). Honest cost: about 2.2 s slower on an empty floor. It is the safe choice when the middle is full or you do not trust yourself around soda. Good for beginners. The portfolio claimed about 4 m extra, but drawing it on the real room gives 9.8 m.
- **Bay choice.** The bay at z = 4.9 exits on the window side and the bay at z = 15.1 on the Suite side, and each lines up better for the matching route.
- **Pod hopping.** The gaps between pods let you change your mind halfway across the room.
- Tape lines are optional and not a route: yellow is the middle, blue is Window Seat, red points at the Suite door. Bots use them too, so a viewer can see three lines being tried at once.

**Overtaking areas.** Planter Field. The first 10 m after the lift, when riders from three bays all arrive together. All of the Prairie. Kitchen Run after the corner, 38.8 m and 8 to 11 m wide.

**Recovery areas.** Lift Lobby and the flat Prairie. Nothing on this map throws you except your own collision, so recoveries should be rare. Gates at the lift lobby and at both ends of the Prairie, and none in the middle, since nothing here throws you.

**Checkpoints.**

| Gate | Where | Path | path s (m) | x | y | z | Gate half width (half width + 0.5) |
|---|---|---|---|---|---|---|---|
| G1 | Planter Field exit | A | 47.4 | 44.9 | 0.00 | 10.0 | 6.7 |
| G2 | Lift Lobby, just before the doors. Riders are recovered here if they fail below | A | 55.8 | 53.2 | 0.00 | 10.0 | 7.9 |
| G3 | Upstairs, just off the lift decks | B | 3.4 | 64.8 | 4.20 | 10.0 | 8.1 |
| G4 | The one far gate, in the funnel after all lines merge | B | 60.3 | 92.0 | 4.20 | 44.0 | 3.9 |
| G5 | Pizza Pinch exit | B | 77.9 | 92.0 | 4.20 | 61.5 | 2.8 |
| G6 | Kitchen S | B | 115.2 | 118.1 | 4.20 | 70.7 | 4.5 |
| G7 | Finish line at the counter | B | 133.2 | 136.1 | 4.20 | 70.5 | 6.2 |

G3 (index 2 in the gate list) is the gate to set as the elevator bank's `gateAfter`, so bots know to board. There is deliberately no gate in the Prairie itself: a gate at the elbow would miss riders inside the Suite. G4 spans the funnel after all three Prairie lines have merged, so any line counts.

**Respawn behaviour.** At the last gate passed, facing forward, with a 2 s penalty. A rider who fails upstairs comes back upstairs. A recovery at G2 will still need to board the next lift, which is punishment enough.

**Main spectacle.** The Open Plan Prairie: riders stream out of three lift bays into a huge room with one gate on the far side. Everyone commits to a different line, and they all find out at the merge who was right. Clean time 20 to 35 s, midpoint about 55 percent of the race.

**Final racing section.** The Pizza Pinch forces everybody into a 4.5 m queue, then the full-speed right, then a shallow S and 18 m of final straight, widening from 8 m to about 11 m, so nobody can block.

**Finish-line presentation.** A kitchen counter with one pizza box and one slice, and a checkered line in front. Confetti. On the screen the slice is now a single olive. Three colleagues look devastated. At blockout stage this is a sign and a box.

**Mobile performance considerations.**
- Pods are one combined static mesh with one material, plus 16 box colliders. The judges' concern was about forty separate desks.
- No particles other than confetti at the finish. No fire on this map, so it is the cheapest of the three.
- Keep pods about 0.75 m tall so sightlines stay open. Stand 2.2 m flag poles on pod corners in the tape colours, so routes show from the low camera. They sit on the pods and never over the driving line.
- The inflatable slice is one mesh and doubles as the route landmark.
- Budget target, not yet measured: 45 draw calls.

**Required assets.** Existing: desk, plant, vending, boxes, papers, monitors, TextMesh signs, ElevatorBank, ElevatorLamp, LowGravityField. New: desk pod mesh, glass suite panels, inflatable slice, tape-line paint. New code is small: a Prairie hook that gives bots one of three waypoint lists by rider id, in the style of `ElevatorBank.BotHook`.

**Potential physics problems.**
- Three bays have never been run. Check that four riders spread across decks and that the waiting line still works.
- The riders' spots on the deck, `Slot`, were designed for two bays and four riders, so check them with three.
- Exit side: chairs need to clear the deck within the 2.2 s top dwell.
- Riders may jam at the funnel: width tapers at atan(1.5 x 5.75 / 19) = 24.4 degrees, a wall strike of about 1.86 m/s, still under 2.6 m/s.
- The diagonal Suite aisle is 1.8 m clear, and the Recliner is 1.08 m, so it has 0.36 m each side. Test this first, including both 45 degree door crossings.
- Soda field on the main line will confuse bots unless they are told to dodge it.
- Overhead: the bar stool stands 2.11 m tall, so keep everything over the driving line at 2.4 m or higher, including the inflatable slice over G4. Ceiling panels must clear the flag poles, which reach 0.75 + 2.2 = 2.95 m.

**Implementation difficulty.** 2 of 5. Mostly placement, with one small bot hook and the three-bay test.

**Expected replayability.** High for a sprint. The layout is fixed, so routes are worth finding and arguing about. Bay choice, pod hopping and the Suite door give a fast player a real line to refine.

## Last Slice node list

```csharp
var pathA = TrackPath.Build(new[] {
    new TrackNode(0f, 0f, 0f, 7f, 8f),   // Back of grid
    new TrackNode(26f, 0f, 0f, 6f, 10f),   // Planter Field in
    new TrackNode(42f, 0f, 10f, 6f, 10f),   // Planter Field out
    new TrackNode(56.68f, 0f, 10f, 7.6f, 8f),   // Lift doors (Path A ends)
}, closed: false);
var pathB = TrackPath.Build(new[] {
    new TrackNode(61.32f, 4.2f, 10f, 7.6f, 8f),   // Lift exit (Path B starts)
    new TrackNode(92f, 4.2f, 10f, 8f, 10f),   // Prairie elbow
    new TrackNode(92f, 4.2f, 30.5f, 8f, 10f),   // Prairie far side
    new TrackNode(92f, 4.2f, 49.5f, 2.25f, 8f),   // Pizza Pinch in
    new TrackNode(92f, 4.2f, 61.5f, 2.25f, 8f),   // Pizza Pinch out
    new TrackNode(92f, 4.2f, 74.5f, 4.5f, 6f),   // Kitchen Corner
    new TrackNode(110f, 4.2f, 74.5f, 4f, 8f),   // Kitchen S in
    new TrackNode(118f, 4.2f, 70.5f, 4f, 8f),   // Kitchen S out
    new TrackNode(142f, 4.2f, 70.5f, 6f, 8f),   // Counter (finish +6 m)
}, closed: false);
```

| # | Section | Node | x | floor y | z | half width | corner radius | path s (m) | race distance (m) | time at 4.5 m/s (s) |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Lobby Grid | Back of grid | 0 | 0 | 0 | 7 | 8 (straight, unused) | 0.0 | -12.0 | before the line |
| 2 | Planter Field | Planter Field in | 26 | 0 | 0 | 6 | 10 | 25.9 | 13.9 | 3.1 |
| 3 | Planter Field | Planter Field out | 42 | 0 | 10 | 6 | 10 | 44.6 | 32.6 | 7.3 |
| 4 | Lift Lobby | Lift doors (Path A ends) | 56.68 | 0 | 10 | 7.6 | 8 (straight, unused) | 59.2 | 47.2 | 10.5 |
| LIFT | The Pizza Elevator | Deck centre, 3 bays, +x | 59 | 0 to 4.2 | 10 | decks 4.6 x 4.6 | ride 3 s | - | 47.2 | 10.5 to 18.2 (ride, average wait, restart) |
| 5 | Open Plan Prairie | Lift exit (Path B starts) | 61.32 | 4.2 | 10 | 7.6 | 8 (straight, unused) | 0.0 | 47.2 | 18.2 |
| 6 | Open Plan Prairie | Prairie elbow | 92 | 4.2 | 10 | 8 | 10 | 28.5 | 75.8 | 24.5 |
| 7 | Open Plan Prairie | Prairie far side | 92 | 4.2 | 30.5 | 8 | 10 (straight, unused) | 46.9 | 94.1 | 28.6 |
| 8 | Pizza Pinch | Pizza Pinch in | 92 | 4.2 | 49.5 | 2.25 | 8 (straight, unused) | 65.9 | 113.1 | 32.8 |
| 9 | Pizza Pinch | Pizza Pinch out | 92 | 4.2 | 61.5 | 2.25 | 8 (straight, unused) | 77.9 | 125.1 | 35.5 |
| 10 | Kitchen Corner | Kitchen Corner | 92 | 4.2 | 74.5 | 4.5 | 6 | 89.3 | 136.6 | 38.0 |
| 11 | Kitchen Run | Kitchen S in | 110 | 4.2 | 74.5 | 4 | 8 | 106.3 | 153.5 | 41.8 |
| 12 | Kitchen Run | Kitchen S out | 118 | 4.2 | 70.5 | 4 | 8 | 115.2 | 162.4 | 43.8 |
| 13 | Kitchen Run | Counter (finish +6 m) | 142 | 4.2 | 70.5 | 6 | 8 (straight, unused) | 139.1 | 186.4 | 49.1 |
| FIN | Finish line | Not a node, 133.1 m along Path B | 136.10 | 4.20 | 70.50 | 5.70 | - | 133.1 | 180.4 | 47.7 |

Lift call: `ElevatorBank.Build(root, new Vector3(59, 0, 10), Vector3.right, 4.2f, wall, deck, bar, bays: 3, travel: 3f, dwellBottom: 3.6f, dwellTop: 2.2f)`.

Slabs: lower floor x from -5 to 56.7, z from -8 to 20, top at y = 0. Upper floor x from 61.3 to 145, z from 0 to 82, top at y = 4.2. The upper slab must start at the deck edge, so the deck has room to rise.

**Desk pods.** Each is 3.2 x 1.6 m and 0.75 m tall, solid to the floor. M1 to M6 sit inside the Suite and form the 1.8 m diagonal aisle. Rotation is Unity's, clockwise seen from above, so -45 lays each long side along the aisle, which runs towards +x, +z.

| Pod | Centre x | Floor y | Centre z | Size x (long side when rotation 0) | Size z | Rotation about y (deg) |
|---|---|---|---|---|---|---|
| O1 | 71 | 4.2 | 3.5 | 3.2 | 1.6 | 0 |
| O2 | 77 | 4.2 | 3.5 | 3.2 | 1.6 | 0 |
| O3 | 83 | 4.2 | 3.5 | 3.2 | 1.6 | 0 |
| A1 | 74 | 4.2 | 12.9 | 3.2 | 1.6 | 0 |
| A2 | 80.5 | 4.2 | 12.9 | 3.2 | 1.6 | 0 |
| C1 | 89.1 | 4.2 | 23 | 1.6 | 3.2 | 0 |
| C2 | 89.1 | 4.2 | 28 | 1.6 | 3.2 | 0 |
| C3 | 89.1 | 4.2 | 33 | 1.6 | 3.2 | 0 |
| E1 | 98 | 4.2 | 18 | 1.6 | 3.2 | 0 |
| E2 | 98 | 4.2 | 25 | 1.6 | 3.2 | 0 |
| M1 | 73.2 | 4.2 | 21.6 | 3.2 | 1.6 | -45 |
| M2 | 76.8 | 4.2 | 25.2 | 3.2 | 1.6 | -45 |
| M3 | 80.4 | 4.2 | 28.8 | 3.2 | 1.6 | -45 |
| M4 | 76.2 | 4.2 | 19.8 | 3.2 | 1.6 | -45 |
| M5 | 79.2 | 4.2 | 22.8 | 3.2 | 1.6 | -45 |
| M6 | 82.2 | 4.2 | 25.8 | 3.2 | 1.6 | -45 |

Route clearance to the nearest pod, by checker: main centreline 2.10 m, Window Seat line 1.70 m, Middle Management 0.90 m each side, so its aisle is 1.8 m wide.

**Corner check.**

| Node | Turn | Radius | Tangent length t = r x tan(turn / 2) | Limit 0.49 x shorter neighbour leg | Half width vs radius | Speed limit (v = sqrt(3.7 x r), capped at 4.5) |
|---|---|---|---|---|---|---|
| Planter Field in | 32.0 deg | 10.0 m | 2.87 m | 9.25 m | 6.0 < 9.6 | 4.50 m/s |
| Planter Field out | 32.0 deg | 10.0 m | 2.87 m | 7.19 m | 6.0 < 9.6 | 4.50 m/s |
| Prairie elbow | 90.0 deg | 10.0 m | 10.00 m | 10.04 m | 8.0 < 9.6 | 4.50 m/s |
| Kitchen Corner | 90.0 deg | 6.0 m | 6.00 m | 6.37 m | 4.5 < 5.6 | 4.50 m/s |
| Kitchen S in | 26.6 deg | 8.0 m | 1.89 m | 4.38 m | 4.0 < 7.6 | 4.50 m/s |
| Kitchen S out | 26.6 deg | 8.0 m | 1.89 m | 4.38 m | 4.0 < 7.6 | 4.50 m/s |

**Same-level check.** The route never crosses itself. Edge to edge, separate parts of the route stay at least 6 m apart (across the Prairie elbow). The two paths do not overlap in plan at all: Path A stops at x = 56.68 and Path B starts at x = 61.32, with only the lift between them.

**Slope check.** Both paths are level: atan(0 / L) = 0 degrees, against limits of 7 up and 12 down. Height comes from the lift only.

**Track length against target.**

| Step | Sum | Result |
|---|---|---|
| Race distance | Path A 59.25 - 12 (grid) = 47.25 m, plus Path B 139.12 - 6 (run-off) = 133.12 m | 180.4 m |
| Target check | 40 to 60 s, less 9.67 s of fixed costs, x 4.5 m/s | 137 to 227 m. 180.4 m fits |
| Base drive | 180.37 / 4.5 | 40.08 s (no corner is tighter than 5.5 m, so no loss) |
| Lift | 3 s ride + 2.67 s average wait + 2 s restart | 7.67 s |
| Clean | 40.08 + 7.67 + 2 | **49.8 s** |
| Casual | 40.08 x 1.2 + 9.67 | **57.8 s** |
| Slowest | 40.08 x 1.286 + 9.67 | **61.2 s** (cap 65 s) |

---

# 3. Afterparty in Orbit

**Build stage: THIRD, production plan only.** Do not start this until Hot Desking and Last Slice are playing well. [MAP_RANKINGS.md](MAP_RANKINGS.md) explains why this map is here despite coming last in the scores. The plan is at the end of this section.

**Map name.** Afterparty in Orbit.

**One-sentence concept.** The office party got so good that the elevator kept going, and now Accounting is in space.

**Visual identity.** A disco-lit party floor with a robot dragon float, a buffet corridor, a carpeted office ring above a giant Earth, windows glowing orange on the way down, then the same party, which has become much worse. It stays an office with walls and carpet in orbit, and never turns into a ribbon road through space. The carpet in orbit is the whole joke.

**Target duration.** Spectacle tier, 90 to 130 s. Clean 97.0 s, casual 114.3 s, slowest 121.7 s, under the 140 s cap. The portfolio version's slowest run was 138 s.

**Lap count or sprint format.** Point-to-point, one lift of three bays.

**Intended skill level.** Everyone can finish, but the low-grip corners and the final dragon are for players who have already played the other maps. Not a first race.

**Starting area.** The Dance Floor: 14 m wide, disco tiles, four chairs on the grid at s = 12 on Path A. Confetti at the line. Gary the robot dragon float sits asleep across the room, visible during the first 8 s, where you will meet him again.

**Route overview.** Clean-run times.

| Clean time (s) | Metres | Room | What happens |
|---|---|---|---|
| 0-8 | 25.1 | Dance Floor | One wide left around the DJ booth |
| 8-16 | 37.5 | Buffet Run | A corridor shaped by a long conference table of snacks, with an S around the Punch Bowl. Gary yawns one small warned flame down one lane, a safe preview of the finale |
| 16-19 | 13.4 | Lift Lobby | Widens to 15 m for three bays. Sign: PARTY FLOOR AND ABOVE |
| 19-27 | lift, 6 m up | The Lift That Kept Going | Sign counts 3, 4, 40, 400, ORBIT. Window backdrop swaps from city to stars |
| 27-31 | 15.7 | Orbit Lobby | Normal gravity, carpet. Sign: THEME: SPACE. BUDGET: ALSO SPACE |
| 31-36 | 22.0 | Trial Expired | A sweeping right. A glowing line crosses the floor at the apex, and grip halves. Sign: YOUR FREE TRIAL OF GRAVITY HAS ENDED |
| 36-41 | 22.8 | Orbital Bend | Low-grip right with the Zero-G Boardroom walled off on the inside. Earth fills the windows |
| 41-52 | 49.4 | Zero-G Straight | Low grip, a gentle S past drifting monitors, and the glow of the descent ahead |
| 52-58 | 30.0 | Ramp Lead | Normal gravity returns. The floor begins to tilt. Windows start to warm |
| 58-79 | 91 | Re-entry Spiral | One full turn down at 14 m radius. Windows go from black to orange and confetti turns to sparks. Main set piece |
| 79-84 | 24 | WELCOME BACK Tunnel | Flat, narrow, and loud. Banner at the far end |
| 84-87 | 14.1 | Banner Corner | A wide right back into the party, through the banner |
| 87-97 | 45 | Party Has Escalated | Disco at full tilt. Gary, now awake, straddles the straight and breathes fire left, then right, on the beat. Finish on the DJ stage |

**Major turns.**

| Turn | Type | Why it matters |
|---|---|---|
| DJ Corner | 90 deg left, 9 m | Sorts the pack. Speaker Stack Gap on the inside |
| Punch Bowl S | 31 / 61.9 / 31 deg at 8 m | Full speed through an S that spreads riders across the table |
| Trial Expired | 90 deg right, 14 m, grip halves at the apex | The signature skill. Brake before the line, or point the chair at the exit while it slides |
| Orbital Bend | 81 deg right, 14 m, low grip | Long, drifting, Earth in the window |
| Re-entry Spiral | 4 x 90 deg left at 14 m | Choose when to stop pushing, since speed builds a little on each leg |
| Banner Corner | 90 deg right, 9 m | Taken at full speed, with whatever the descent gave you |

*Low-grip corner arithmetic.* The grip limit is about 3.7 m/s squared. With a LowGravityField of lift 0.5, grip falls by about half to 1.85 m/s squared, so v = square root of (1.85 x 14) = 5.09 m/s, above the 4.5 m/s cruise. So 14 m corners should hold full speed even at half grip. If real grip falls to a third, v = square root of (1.23 x 14) = 4.15 m/s, costing about 0.35 m/s through those corners. This must be measured.

**Surface types.** Party floor ribbon with disco tiles, which are visual only. Orbit level is carpet ribbon. Spiral is carpet with bright edge lines. The DJ stage is a painted area of the ribbon. All drive surfaces are ribbon mesh, one per path, with no seams.

**Elevation changes.** 6 m up by lift, at 6 m / 3.5 s = 1.71 m/s, below the tested 2 m/s. Then 6 m down over 110 m of ribbon, from Ramp Top to the Spiral 4 apex. The Ramp Lead drops 1.5 m and the Spiral drops 4.5 m in three 1.5 m legs. Full arithmetic is below. Peak descent is 5.59 degrees, 7.78 at the inside edge. There are no climbs.

**Major obstacles.** DJ booth island. The long snack table, solid to the floor. Gary's legs on the final straight. The Boardroom walls.

**Environmental interactions.** Knockable punch bowls, snack platters and party cups in the Buffet Run. Drifting monitors and papers in orbit, decorative and off the driving line. Confetti turns to sparks in the Spiral. A banner that tears when the leader goes through.

**Moving hazards.** All on fixed clocks. Nothing is random.

| Mark | Hazard | Detail | Warning | How to avoid it |
|---|---|---|---|---|
| H1 | Gary's Yawn | FlameLane on the straight before the Punch Bowl: centre (34, 15.5), yaw 0, half extents 1.5, 1.2, 4 (8 m long, lateral +2, z 11.5 to 19.5), period 8, warn 2, burn 2 | Eye glows, amber floor tile | The other side is free, 4.6 m wide. It teaches the finale |
| H2 | Low gravity | LowGravityField lift 0.5 from the Trial Expired apex to Ramp Top. Looser, cannot throw you | A glowing floor line and signs | Brake before the line. All corners are 14 m or wider |
| H3 | Gary's Fire | Two FlameLanes on the final straight: lateral -3.2 and +3.2, half extents 2.3, 1.2, 6, x from 20 to 32, period 8, warn 2, burn 2, phases 0 and 4 | A full beat of plain red floor tiles that never join the disco colours | Go to the other side, or thread Between Gary's Legs, which never burns |

Fairness: at 3.5 m/s the 12 m burn zone takes 3.43 s. Each side's window is 8 - 2 - 3.43 = 2.57 s, under the 4 s stagger, so a side lane is not always open. The centre gap always is. So there is always a free way through, though the free way is narrow.

**Shortcuts.**

| Route | Width | Line length (m) | Main line length (m) | Skips (m) | Alt time = length / speed + cost (s) | Main time (s) | Net gain (s) |
|---|---|---|---|---|---|---|---|
| Speaker Stack Gap | 1.8 m | 20.6 | 24.0 | 3.4 | 4.6 + 0.3 = 4.9 | 5.3 | 0.5 |
| Zero-G Boardroom | 1.8 m doors | 36.3 | 50.7 | 14.4 | 8.8 + 2.0 = 10.8 | 11.3 | 0.5 |
| Between Gary's Legs | 1.8 m | 16.0 | 16.0 | 0.0 | 3.6 + 0.3 = 3.9 | 3.6 | -0.3 |

- **Speaker Stack Gap.** A 1.8 m gap between speaker towers cutting DJ Corner. Seen on the way in. Costs a scrape if you are wide.
- **Zero-G Boardroom.** A walled meeting room on the inside of the bend, with two 1.8 m doors at 90 degrees to each other and a table in the way. Inside the ribbon's width, so no extra floor. Worth about 0.5 s, which is thin. It exists for the joke and the video.

**Chair-only trick.** Aim while you slide. Casters roll any direction and steering controls rotation, so at the Trial Expired line you can point the chair at the corner exit while it is still sliding sideways, then push the moment it lines up. A car cannot do this.

**Alternate routes.** Between Gary's Legs, a 1.8 m wide, 2.6 m tall gap under the dragon. It never burns but costs about 0.3 s in line-up. Inside or outside on the Spiral, with shorter and steeper on the inside. Bay choice at the lift.

**Overtaking areas.** Dance Floor exit. The Buffet Run's S. Zero-G Straight, where a clean exit from the bend pays off. Spiral outside line. The final 45 m with Gary, the last place where reading the fire beats a fast chair.

**Recovery areas.** The lift is a calm breath about a quarter of the way through the race. Orbit Lobby is normal gravity for one last moment of comfort. The WELCOME BACK tunnel is a flat rest after the spiral.

**Checkpoints.**

| Gate | Where | Path | path s (m) | x | y | z | Gate half width (half width + 0.5) |
|---|---|---|---|---|---|---|---|
| G1 | Buffet Run entry, 3.5 m of clear floor to the Yawn | A | 36.0 | 32.0 | 0.00 | 8.0 | 6.8 |
| G2 | Lift Lobby | A | 80.5 | 32.0 | 0.00 | 50.2 | 6.5 |
| G3 | Orbit Lobby, normal gravity | B | 7.8 | 32.0 | 6.00 | 70.2 | 8.4 |
| G4 | Orbital Bend exit | B | 68.8 | 64.5 | 6.00 | 72.3 | 6.6 |
| G5 | End of Zero-G Straight, on the flat at Ramp Top | B | 109.8 | 61.1 | 6.00 | 32.0 | 4.5 |
| G6 | Halfway round the Spiral, on the flat terrace at the Spiral 2 apex | B | 173.8 | 85.9 | 3.00 | -7.9 | 4.5 |
| G7 | Tunnel, flat, after the Spiral | B | 235.8 | 61.0 | 0.00 | -2.0 | 5.2 |
| G8 | Banner Corner exit | B | 275.9 | 45.0 | 0.00 | -30.0 | 6.7 |
| G9 | Finish line on the DJ stage | B | 313.9 | 7.0 | 0.00 | -30.0 | 7.5 |

G3 (index 2 in the gate list) is the gate to set as the lift's `gateAfter`.

**Respawn behaviour.** At the last gate passed, with a 2 s penalty, facing forward. All gates are on flat floor or on a terrace. G6 is on the flat apex at Spiral 2, so a rider thrown on the Spiral is not parked on a slope, where the constraints file warns a chair can creep.

**Main spectacle.** The Re-entry Spiral. Windows go from starry black to glowing orange as chairs spiral down through a one-storey atmosphere, then you burst through a WELCOME BACK banner into the party, where Gary is now awake. Clean time 58 to 79 s, midpoint about 70 percent of the race.

**Final racing section.** 45 m on the party floor. The lane choice comes from Gary's fire, two sides on an 8 s cycle, or the centre gap. Plain red warning tiles only, so the disco cannot hide them. No corner after Gary, so a good read carries straight to the line.

**Finish-line presentation.** A checkered line on the DJ stage. The biggest confetti blast in the game. The DJ points at the winner. A sign behind reads THE LIFT IS STILL GOING UP, and a tiny glowing dot climbs the window. Gary falls asleep again, mid-breath.

**Mobile performance considerations.** The riskiest map in the game on phones (mobile score 2.7). Budget targets, none measured yet: 90 draw calls, 150 live particles.
- **Earth** is one self-lit quad behind the windows, never a mesh with a real shader.
- **Disco floor.** Today's `TrackDress.DiscoGrid` makes one quad and one property block per tile, which could reach about 200 draw calls on these rooms. Replace it with one mesh split into four colour groups, four draw calls, and tiles stay plain colour.
- **Gary** is about 30 primitives combined into one mesh at build time, with one emissive material, plus two FlameLanes.
- Fire: only one FlameLane burns at a time on the finale, so one emitter.
- Drifting props: fewer than 12, using `Spinner` and no physics.
- Cut order if over budget: drifting props, then window colour animation, then disco floor to a slow two-colour swap, then Earth to a flat backdrop.

**Required assets.** Existing: desks, monitors, couch, vending, cones, FlameLane, LowGravityField, ElevatorBank, ElevatorLamp, Spinner, confetti, TextMesh signs. New: Gary built from primitives, speaker stacks, DJ booth, snack table, punch bowls, Earth quad, window backdrop swap, four-group disco mesh, tearing banner, the floor-counter sign.

**Potential physics problems.**
- Half grip has never been measured. See the production plan.
- Boardroom doors are 90 degrees apart and the shortcut cannot enter both square-on. Size them for the clear opening along the real line: a 45 degree crossing needs 2.6 m of door for 1.8 m clear. Same for Speaker Stack Gap if the line is not square to it.
- Overhead: keep the WELCOME BACK banner and any tunnel dressing at 2.4 m or higher, or make the banner trigger-only.
- The 91 m spiral is the descent most likely to surprise. Slope is gentle (3.7 degrees average) but speed builds over 20 s, and the terraces should help hold it down.
- Spiral overlaps itself in plan, 4.28 m apart at the closest, which leaves about 4 m of clear air under the floor above. Requires clean ceilings, and the camera must not poke through the floor above.
- Low-gravity fields end on a floor line. A chair crossing out mid-slide regains grip suddenly, so check for a snap.
- The 3-bay lift is the same risk as Last Slice, and that map tests it first.
- Gary's belly must have no collider below 2.6 m over the centre gap, and his legs must be solid to the floor.
- Recovering on the terrace G6 must hold still for a moment, even though it is flat at the apex.

**Implementation difficulty.** 5 of 5 as first pitched. About 4 of 5 after the cuts here: a real 6 m lift, a gentler spiral, and a named cut list. Still the longest build in the set.

**Expected replayability.** Moderate. The Trial Expired brake line and the Gary lanes reward repeat runs, and the fixed grip boundary is learnable. But spectacle maps are often played once, and judges rated it 5.7 on replay. Treat it as the headline event people show their friends, not as the map they grind.

## Afterparty in Orbit node list

```csharp
var pathA = TrackPath.Build(new[] {
    new TrackNode(0f, 0f, 0f, 7f, 8f),   // Back of grid
    new TrackNode(32f, 0f, 0f, 7f, 9f),   // DJ Corner
    new TrackNode(32f, 0f, 22f, 4f, 8f),   // Buffet in
    new TrackNode(38f, 0f, 32f, 4f, 8f),   // Punch Bowl apex
    new TrackNode(32f, 0f, 42f, 4f, 8f),   // Buffet out
    new TrackNode(32f, 0f, 57.68f, 7.6f, 8f),   // Lift doors (Path A ends)
}, closed: false);
var pathB = TrackPath.Build(new[] {
    new TrackNode(32f, 6f, 62.32f, 7.6f, 8f),   // Lift exit (Path B starts)
    new TrackNode(32f, 6f, 92f, 9f, 14f),   // Trial Expired
    new TrackNode(61f, 6f, 92f, 9f, 14f),   // Orbital Bend
    new TrackNode(67f, 6f, 58f, 4f, 16f),   // Zero-G kink
    new TrackNode(61f, 6f, 32f, 4f, 16f),   // Ramp top
    new TrackNode(61f, 4.5f, -12f, 4f, 14f),   // Spiral 1
    new TrackNode(90f, 3f, -12f, 4f, 14f),   // Spiral 2
    new TrackNode(90f, 1.5f, 17f, 4f, 14f),   // Spiral 3
    new TrackNode(61f, 0f, 17f, 4f, 14f),   // Spiral 4
    new TrackNode(61f, 0f, -30f, 6f, 9f),   // Banner Corner
    new TrackNode(2f, 0f, -30f, 7f, 8f),   // Finish (run-off +5 m)
}, closed: false);
```

| # | Section | Node | x | floor y | z | half width | corner radius | path s (m) | race distance (m) | time at 4.5 m/s (s) |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Dance Floor | Back of grid | 0 | 0 | 0 | 7 | 8 (straight, unused) | 0.0 | -12.0 | before the line |
| 2 | Dance Floor | DJ Corner | 32 | 0 | 0 | 7 | 9 | 29.8 | 17.8 | 4.0 |
| 3 | Buffet Run | Buffet in | 32 | 0 | 22 | 4 | 8 | 49.8 | 37.8 | 8.4 |
| 4 | Buffet Run | Punch Bowl apex | 38 | 0 | 32 | 4 | 8 | 61.2 | 49.2 | 10.9 |
| 5 | Buffet Run | Buffet out | 32 | 0 | 42 | 4 | 8 | 72.1 | 60.1 | 13.4 |
| 6 | Lift Lobby | Lift doors (Path A ends) | 32 | 0 | 57.68 | 7.6 | 8 (straight, unused) | 88.0 | 76.0 | 16.9 |
| LIFT | The Lift That Kept Going | Deck centre, 3 bays, +z | 32 | 0 to 6 | 60 | decks 4.6 x 4.6 | ride 3.5 s | - | 76.0 | 16.9 to 25.2 (ride, average wait, restart) |
| 7 | Orbit Lobby | Lift exit (Path B starts) | 32 | 6 | 62.32 | 7.6 | 8 (straight, unused) | 0.0 | 76.0 | 25.2 |
| 8 | Trial Expired, Orbital Bend | Trial Expired | 32 | 6 | 92 | 9 | 14 | 26.7 | 102.6 | 31.1 |
| 9 | Orbital Bend | Orbital Bend | 61 | 6 | 92 | 9 | 14 | 50.7 | 126.7 | 36.5 |
| 10 | Zero-G Straight | Zero-G kink | 67 | 6 | 58 | 4 | 16 | 83.0 | 158.9 | 43.6 |
| 11 | Zero-G Straight | Ramp top | 61 | 6 | 32 | 4 | 16 | 109.8 | 185.8 | 49.6 |
| 12 | Re-entry Spiral | Spiral 1 | 61 | 4.5 | -12 | 4 | 14 | 150.8 | 226.8 | 58.7 |
| 13 | Re-entry Spiral | Spiral 2 | 90 | 3 | -12 | 4 | 14 | 173.8 | 249.8 | 63.8 |
| 14 | Re-entry Spiral | Spiral 3 | 90 | 1.5 | 17 | 4 | 14 | 196.8 | 272.8 | 68.9 |
| 15 | Re-entry Spiral | Spiral 4 | 61 | 0 | 17 | 4 | 14 | 219.8 | 295.8 | 74.1 |
| 16 | Party Has Escalated | Banner Corner | 61 | 0 | -30 | 6 | 9 | 261.6 | 337.6 | 83.4 |
| 17 | Party Has Escalated | Finish (run-off +5 m) | 2 | 0 | -30 | 7 | 8 (straight, unused) | 318.9 | 394.9 | 96.1 |
| FIN | Finish line | Not a node, 313.9 m along Path B | 7.00 | 0.00 | -30.00 | 6.98 | - | 313.9 | 389.9 | 95.0 |

Lift call: `ElevatorBank.Build(root, new Vector3(32, 0, 60), Vector3.forward, 6f, wall, deck, bar, bays: 3, travel: 3.5f, dwellBottom: 3.6f, dwellTop: 2.2f)`.

**Corner check.**

| Node | Turn | Radius | Tangent length t = r x tan(turn / 2) | Limit 0.49 x shorter neighbour leg | Half width vs radius | Speed limit (v = sqrt(3.7 x r), capped at 4.5) |
|---|---|---|---|---|---|---|
| DJ Corner | 90.0 deg | 9.0 m | 9.00 m | 10.78 m | 7.0 < 8.6 | 4.50 m/s |
| Buffet in | 31.0 deg | 8.0 m | 2.22 m | 5.71 m | 4.0 < 7.6 | 4.50 m/s |
| Punch Bowl apex | 61.9 deg | 8.0 m | 4.80 m | 5.71 m | 4.0 < 7.6 | 4.50 m/s |
| Buffet out | 31.0 deg | 8.0 m | 2.22 m | 5.71 m | 4.0 < 7.6 | 4.50 m/s |
| Trial Expired | 90.0 deg | 14.0 m | 14.00 m | 14.21 m | 9.0 < 13.6 | 4.50 m/s |
| Orbital Bend | 80.0 deg | 14.0 m | 11.75 m | 14.21 m | 9.0 < 13.6 | 4.50 m/s |
| Zero-G kink | 23.0 deg | 16.0 m | 3.26 m | 13.07 m | 4.0 < 15.6 | 4.50 m/s |
| Ramp top | 13.0 deg | 16.0 m | 1.82 m | 13.07 m | 4.0 < 15.6 | 4.50 m/s |
| Spiral 1 | 90.0 deg | 14.0 m | 14.00 m | 14.21 m | 4.0 < 13.6 | 4.50 m/s |
| Spiral 2 | 90.0 deg | 14.0 m | 14.00 m | 14.21 m | 4.0 < 13.6 | 4.50 m/s |
| Spiral 3 | 90.0 deg | 14.0 m | 14.00 m | 14.21 m | 4.0 < 13.6 | 4.50 m/s |
| Spiral 4 | 90.0 deg | 14.0 m | 14.00 m | 14.21 m | 4.0 < 13.6 | 4.50 m/s |
| Banner Corner | 90.0 deg | 9.0 m | 9.00 m | 23.03 m | 6.0 < 8.6 | 4.50 m/s |

**Slope check.** Path A is level and Path B is level until Ramp Top. Peak = atan(1.5 x dy / L), from the kit's smoothstep. Worked example for a Spiral leg: atan(1.5 x 1.5 / 23.0) = atan(0.0978) = 5.59 degrees.

| From node to node | Run L (m) | Height change dy (m) | Average = atan(dy / L) | Peak = atan(1.5 x dy / L) | Peak at inner edge | Limit | Foot rounding = L^2 / (6 x dy) (needs 6 m or more) |
|---|---|---|---|---|---|---|---|
| Ramp top to Spiral 1 | 41.0 | -1.50 | 2.10 deg | 3.14 deg | 3.35 deg | descent 12 deg | 186.7 m |
| Spiral 1 to Spiral 2 | 23.0 | -1.50 | 3.73 deg | 5.59 deg | 7.78 deg | descent 12 deg | 58.7 m |
| Spiral 2 to Spiral 3 | 23.0 | -1.50 | 3.73 deg | 5.59 deg | 7.78 deg | descent 12 deg | 58.7 m |
| Spiral 3 to Spiral 4 | 23.0 | -1.50 | 3.73 deg | 5.59 deg | 7.78 deg | descent 12 deg | 58.7 m |

Limits: 12 degrees down, 7 up. Peak descent found by sampling the full path is 5.59 degrees on the centreline and 7.78 at the inside edge. There are no climbs. Every foot rounding is 58.7 m or larger, against a 6 m minimum.

**Same-level check.** Two parts of the route on the same level are never closer than 6.21 m. Path A and the finish straight, both on the party floor, have about 16 m of DJ stage between them. The Spiral does pass over itself, with 4.28 m or more of height between the floors there.

**Track length against target.**

| Step | Sum | Result |
|---|---|---|
| Race distance | Path A 87.97 - 12 = 75.97 m, plus Path B 318.92 - 5 = 313.92 m | 389.9 m |
| Target check | 90 to 130 s, less 10.33 s of fixed costs, x 4.5 m/s | 359 to 539 m. 389.9 m fits |
| Base drive | 389.89 / 4.5 | 86.64 s (no corner is tighter than 5.5 m, and half-grip 14 m corners stay above 4.5 m/s) |
| Lift | 3.5 s ride + 2.83 s average wait + 2 s restart | 8.33 s |
| Clean | 86.64 + 8.33 + 2 | **97.0 s** |
| Casual | 86.64 x 1.2 + 10.33 | **114.3 s** |
| Slowest | 86.64 x 1.286 + 10.33 | **121.7 s** (cap 140 s) |

*Descents are not sped up,* as in the portfolio. The Spiral may run a little quicker than shown.

## Afterparty production plan

Do the cheap tests first. Each one can kill or shrink the map before any art is made.

| Step | Work | Pass mark | If it fails |
|---|---|---|---|
| 0 | **Prerequisites.** Hot Desking and Last Slice playable. FlameLanes running on `raceClock`. Three-bay lift proven | Both maps pass the bot suite | Do not start |
| 1 | **Lift test.** 6 m in 3.5 s, three bays, four bots, on the Proving Ground | All board. No throw in 20 rides. Waits close to the table above | Go to two bays and shorten the sign gag |
| 2 | **Low-grip test.** A 14 m bend with LowGravityField lift 0.5, plus a floor-line crossing at the apex | Each chair holds 4 m/s or better and is not thrown crossing the line | Raise the radius, or use lift 0.35 |
| 3 | **Spiral test.** Just the four-corner spiral ribbon | Speed at the bottom measured. No throws in 20 runs. Recovery holds at G6 | Add a fifth leg to lower the slope, or cut the Spiral to a straight ramp with a single bend |
| 4 | **Greybox.** Full route with these nodes, gates, signs, no art | Clean 90 to 105 s, slowest under 140 s, all bots finish | Trim the Zero-G Straight first |
| 5 | **Phone test of the worst room.** Finale with a placeholder Gary, disco floor, confetti, on a real low-end phone and WebGL | Holds the target frame rate | Work down the cut list above |
| 6 | **Gary.** Primitive float, breathing on the beat, centre gap | Fire reads on a phone. Bots use the gap | Remove the centre gap and make the sides safer |
| 7 | **Dressing.** Lift gag, window colours, Earth, sound, finish | Fun on a first watch | Cut Boardroom gag and drifting props |

**What would make me stop.** If steps 2 and 5 both fail, this map should not ship as a race. It could be recut as a short one-off event, the lift gag and Gary alone in a party room, which is most of the laugh for a small part of the cost.


---

# Review findings

Sceptical pass on 2026-11-09. Every node list above was run through a line-by-line port of `TrackPath.Build` (sampled at 0.5 m), then checked for segment lengths, slope, corner radii, width and taper, self-crossing, overhead clearance, gate positions and duration. Nothing has been driven. Everything here is arithmetic against the kit's source and the measured chair limits.

**What held up.** All node lengths and lap totals. No corner shrinks in the kit. Every slope (peak 5.59 degrees on the centreline, 7.78 at the Spiral's inside edge, 3.1 on the Ramp Lead, none upward). Elevator arithmetic, lane fairness proofs at 3.5 and 4.5 m/s, the lap-by-lap flame story, and the Hot Desking and Afterparty times (68.9, 82.3, 88.0 and 97.0, 114.3, 121.7) all reproduce.

## What changed

| # | Map | Problem found | Fix applied |
|---|---|---|---|
| 1 | All | Rule 3 described a kit limit (0.49 x leg) that is not in the code. The kit shrinks a corner only if t plus the neighbour's t exceeds the leg, so a collinear node is safe outside the arc | Rule 3 rewritten. 0.49 x leg stays as a design margin in the tables |
| 2 | All | Rule 4 was only checked at the node. Width eases into the arc from neighbours | Rule 4 now says the whole arc |
| 3 | Hot Desking | **Working As Intended folded.** Half width reached 4.31 m at the arc entry against a 3.6 m limit on a 4 m radius | Row B exit node moved to (1.65, 13.2), collinear Funnel end node added at (0.575, 4.6), half width 3.4. Largest on arc is now 3.54. Funnel taper is 24.2 degrees. Lap length and every arc are unchanged |
| 4 | Hot Desking | Facilities Bend reached 5.67 on the arc exit, against a 5.6 limit | Half width 5.5 to 5.2. Largest on arc is now 5.47 |
| 5 | Hot Desking | Moving Row B's end shifts the flames, gates and door | Row B slid 3.2 m north. Lane centres, gates G4 and G5, Darren's Door route and its table all recalculated. Door now pays 2.5 s, break-even 74 percent |
| 6 | Hot Desking | At clean pace you enter A1 at 9.68 s with A1 burning until 9.70 s. The story needs A1 clean | Row A phases 5.7, 2.2, 9.2. A1 is clear by 0.4 s, and lap 2 still leaves only the inside lane clean |
| 7 | Hot Desking | Row B phases needed the same shift to keep their relation to the new flame position | Row B phases 3.45, 0.7, 6.2. Lanes 2 and 3 stay clear at clean pace |
| 8 | Hot Desking | Supply Closet main time was 4.0 s, should be 17.5 / 4.5 = 3.9 | Net gain 0.5 s, not 0.6 |
| 9 | Hot Desking | The Cold Desks island had no position. On a 7 m ribbon, an island in the corridor would have left under 3.5 m each side, and a rider on its far side would have missed G3 | Island placed north of the apex, 2.2 m channel behind it, G3 widened to half width 8 with `TrackRoute.AddGate` |
| 10 | Hot Desking | The G1 path value snapped to a sample 3.0 m from the flames, not 3.5 | s = 31.0 |
| 11 | Hot Desking | FlameLane clock notes were stale: `raceClock` already exists. `ClearDuring` also suits bots better than `DangerSoon` | Notes, difficulty and production plan updated |
| 12 | Hot Desking | Same-level figure used a centre-to-centre estimate | Replaced with true edge distance, 7.5 m |
| 13 | Last Slice | **Base drive arithmetic was wrong.** 180.37 / 4.5 is 40.08, not 40.04 | Clean 49.8, casual 57.8, slowest 61.2, all still in tier |
| 14 | Last Slice | **Pods M1 to M6 used rotation +45.** In Unity that lays the long side across the aisle and leaves 0.1 m of clearance | Rotation -45. Clearance is back to 0.9 m each side |
| 15 | Last Slice | Pods M4 and M6 stuck 0.5 m through the Suite's south and east walls | M4 to (76.2, 19.8), M6 to (82.2, 25.8) |
| 16 | Last Slice | **The 1.8 m Suite doors are crossed at 45 degrees**, so a chair only gets 1.27 m of opening | Doors widened to 2.6 m along the wall, 1.84 m clear |
| 17 | Last Slice | Text claimed the two paths overlap in plan near the lift. They do not | Same-level check rewritten |
| 18 | Last Slice | G4 path value snapped 0.5 m further along than its listed position | s = 60.3 |
| 19 | Afterparty | Gary's Yawn had no position, and G1 sat on the only straight long enough for it, so a respawn could land in the flames | Yawn fixed at centre (34, 15.5), 8 m long. G1 moved to s = 36.0, 3.5 m before it |
| 20 | Afterparty | Boardroom doors and overhead items had no notes | Risks added |

## What is still risky

- **Everything is unbuilt.** Corners at 3.85 m/s and the times above assume instant speed changes. Recovery from 3.85 to 4.5 m/s after Working As Intended may cost another 0.2 s per lap.
- **Three-bay lift.** Worst wait is 4.63 s on Last Slice and 4.97 s on Afterparty, above the brief's "about 4 s". Averages are 2.67 and 2.83 s. Bays above two have never been run.
- **Half grip** on Afterparty is unmeasured, and the whole map depends on it. The 14 m corners hold 4.5 m/s at half grip and about 4.15 m/s at a third, but only on paper.
- **Spiral speed.** Average slope gives about 0.64 m/s squared of pull, peak 0.96, against about 0.78 m/s squared of coasting drag, so a coasting chair should roughly hold speed. A pushing chair may run faster than planned. The floor above clears the tunnel by about 4.3 m (4.0 m after a 0.3 m slab).
- **Funnel into Working As Intended** takes 12 m to 6.8 m at 24.2 degrees, right at the 25 degree limit, with four chairs arriving together. A gaming chair at its 5.2 m/s cruise gets a 2.1 m/s wall strike, still under 2.6.
- **Darren's Door** pays 2.5 s now, a bit above the earlier 2.1 s. If players use it every lap, narrow it or add a cost.
- **Island and hop gaps** need testing with the 1.08 m Recliner. The 2.2 m Cold Desks channel and 1.8 m closet are tight for it.
- **Gate positions** in the tables are approximate. `AddGate` snaps to the next 0.5 m sample, so a gate can land up to 0.5 m further along than listed. Respawn clearance before flames is only 3.5 m, so check G1 and G4 in place.
- **Afterparty's Boardroom** shortcut could not be checked against G4, because the line through it is not specified. Confirm it crosses every gate.
