# Chair physics constraints for track design

Measured on 2026-11-09 with `Assets/OfficeChairChaos/Editor/OCCChairLab.cs`, which drives real `ChairMotor`s through `ChairCommand`.
Raw output: `evidence/chair_lab_baseline.md` and `evidence/chair_lab_r2.md`. Physics step 0.02 s. These numbers come from a test
floor, so treat them as design limits, then confirm on the actual track.

## How the chair works (from the code)
- Dynamic Rigidbody on raycast caster springs, reach only about 8 mm. Frictionless convex "bump stops" sit at each wheel bottom.
- Pushes are impulses on a fixed cadence (0.38-0.46 s) that fade out near `softSpeed`. Steering is a yaw-rate target. Lean shifts the centre of mass.
- Caster grip is capped at 0.85 x static stability, so hard turns slide instead of rolling over.
- Rider is thrown by: over 55 deg tilt for 0.3 s, an impact delta-v above about 2.6 m/s (H01 and H02), a ram, or falling below y = -4.

## Measured performance
| Chair | Cruise, push held (m/s) | Peak | To 3 m/s | To 4 m/s | Coast from cruise | Brake from cruise | Footprint | Height with rider |
|---|---|---|---|---|---|---|---|---|
| H01 Mesh Office | 4.5 | 4.8 | 2.4 s | 3.2 s | stops in 13 m | 1.4 m, 0.6 s | 0.74 m | 1.65 m |
| H02 Gaming | 5.2 | 5.4 | 1.9 s | 2.7 s | stops in 22 m | 1.9 m, 0.7 s | 0.78 m | 1.67 m |
| H03 Recliner | 4.6 | 4.9 | 2.1 s | 3.0 s | stops in 15 m | 1.4 m, 0.6 s | 1.08 m | 1.65 m |
| H04 Bar Stool | 4.9 | 5.1 | 1.7 s | 2.5 s | stops in 17 m | 1.8 m, 0.7 s | 0.78 m | 2.11 m |

Riders stand about 1.65 m tall with the chair, so **sliding under desks is not possible**. Anything overhead needs at least 2.4 m clearance (the bar stool stands 2.11 m tall with its rider).
Bots in the existing race average about 5 m/s, with item boosts included.

## Design limits
| Feature | Rule | Evidence |
|---|---|---|
| Track speed for planning | 4.5 m/s average for a clean run; 3.5-4 m/s for a casual run with mistakes | cruise figures, bot races |
| Corner radius (centreline) | 6 m or more holds full speed; 4 m costs about 1 m/s; under 3 m is a braking corner | grip cap gives about 3.7 m/s^2, v^2 / r |
| Hairpin | Works with braking: 180 deg in 1.4-3.5 s using 1-6 m lateral width. The Recliner needs the most room. Allow 8 m | Hairpin rows |
| Racing width | 6 m or more where four chairs mix; 3.5 m minimum for a main-route section | 0.74-1.0 m chairs, 4 riders |
| Narrow passage / shortcut | 1.7 m or more runs clean; 1.2-1.4 m works with scrapes; 1.0 m or less is unreliable | Corridor table |
| Climb, pushing | 7 deg or less. 8 deg holds for H01 but 12 deg flips it under push (rear casters unload at about 0.4 m of height) | Slopes, Probe |
| Descent | 12 deg or less. Above 15-18 deg the chair bottoms out or throws the rider at the bottom | Slopes |
| Slope transitions | Rounded, radius 6 m or more. No sharp kinks: unrounded bends at 6 deg and above threw riders in several runs | Kinks |
| Square step UP | **Never.** Even 5 mm was not crossed, and at speed it trips or throws the rider | Ledge table |
| Step DOWN | 0.3 m or less is free. 0.5 m is survivable. 0.75 m or more throws H01 | Drops table |
| Jumps | Ramps launch poorly at these speeds. Landing delta-v above about 2.6 m/s throws H01, so landing drop must be under about 0.5 m | Drops, Kinks |
| Cross-slope (banking) | 6 deg or less for drivable banks. Parked chairs creep 0.3 m in 3 s at most | Camber table |
| Seams | One continuous mesh for the drive surface. Separate floor pieces must overlap downward only | Ledges |

## Moving ground
Added `MovingSurface` (Scripts/Maps/Tracks/MovingSurface.cs) and a relative-velocity term in `ChairMotor`, because caster friction previously used absolute velocity. With no moving ground on a map, the registry is empty and the code path is unchanged.
- **Elevators work well.** 6 m in 2 s or longer: chair stays within 1.1 cm of the deck, tilt 5-17 deg. 6 m in 1.2 s throws the rider. Use 3 s or more for a smooth ride.
- **Deck edges:** a flush edge sometimes snagged. Decks must stop a few mm above the landing floor at the exit, and a few mm below the floor at the entrance, so the chair only ever steps down.
- **Horizontal shuttles:** chairs roll freely, so they drift 1-10 m and roll off. Use only inside a walled pen, or not at all.
- **Conveyors along the direction of travel:** a free-rolling chair is carried at only about 0.3 x belt speed. Pushing against a 4 m/s belt still nets 0.5 m/s. Belts are a mild effect unless a chair sits sideways on them.
- **Turntables:** 30 deg/s or less is safe for a parked chair; 60 deg/s flung it in one run. Treat results as provisional and confirm in place.

## What this means for level design
1. Elevation is expensive to climb and cheap to descend, so go up by elevator and come down by long gentle ramps.
2. A chair covers about 4.5 m each second, so a 90 s race is about 350-400 m of track, including events.
3. Corners decide the race. Vary radius (a 6 m flowing bend, a 3 m braking corner, a wide 8 m hairpin) instead of adding length.
4. Chairs can do what cars cannot: spin in place (full lock radius 0.7 m at 1.3 m/s), stop within 2 m, and slip through 1.7 m gaps.
   Shortcuts should reward exactly this: a tight, slow, brave line through furniture.
5. Stairs, steps, and thresholds are forbidden unless they are decoration behind a wall.
