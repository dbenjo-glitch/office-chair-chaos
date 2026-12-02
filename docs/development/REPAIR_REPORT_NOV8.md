# Repair report - Nov 8 2026

Brief: `docs/development/REPAIR_BRIEF_NOV8.md`. Work: 7 file-disjoint workstreams (rig, seating, stick, wheels, physics,
tools, WebGL render), each implemented, reviewed by 2 independent reviewers (correctness lens + regression lens), fixed,
then integrated; the lead verified in the Unity editor and in a WebGL build. Full agent reports:
`C:/Users/David/AppData/Local/Temp/claude/7361b197e8d1deb8/55cc1479-d3e3-479d-b67b-135517294a79/scratchpad/repair_reports.md`.
Pre-repair backup: same scratchpad, `backup_pre_repair_nov8/`.

## What was wrong and what changed

| Problem | Root cause found | Fix | Verified how |
|---|---|---|---|
| Heads / necks / limbs stretching | Runtime auto-skinning (CharacterRig) used hard weight cracks between bones, unlimited spine/arm angles, and the editor's Mobile quality level capped skinning at **2 bones per vertex** while the rig writes 4 (proven with a probe: Bone4 renderer quality is still capped by QualitySettings.skinWeights) | 12-pass weight smoothing, rigid head with a measured neck mask, soft-limited spine/arm/head springs, frame-rate-safe filters; **QualitySettings skinWeights = 4 on Mobile and PC** (saved in ProjectSettings) | Pose captures (7 poses x 7 riders + turntables): heads, necks, faces and arms keep shape; `Logs/inspection/poses/` |
| Riders inside / in front of chairs | Rider placed by matching one backrest point to one body point; no armrest/cushion measurement; per-id hack for C06; C06 modelYaw was 180 | SeatFit measures backrest/wing surface per height slice, cushion surface and armrests; FitRider fits the whole vertex cloud; hack removed; C06 yaw 90 | Seat-fit table: all 28 rider x chair pairs fitted, back gap 2-5 cm, none at search edge; 12-view matrix captures |
| Stick through bodies / face | Idle stick lay on the line between both hands (across the lap); arm-roll solve drove arms beyond what the skin could follow; pause bug froze the arm roll | Upright rest pose outside the measured chair and rider, strong face-avoidance (lead tuned: front cost 20, top may splay 35 deg), stroke scaled into the rig's arm limits, lance held at the hand | Matrix front/rear views, motion lanes (push/turn/brake/reverse) |
| Wheels | Casters measured per chair; swivel/spin hierarchy rebuilt | Mount -> swivel (trails velocity of that caster point, hysteresis, reverse flip) -> axle spin from rolling speed / radius; FX stay on their wheel; cosmetics do not touch physics | Motion captures, validation wheel rows |
| Physics | Audit: unbounded angular velocity, depenetration spikes, frame-dependent accel read, trigger lance tips double-hitting | maxAngularVelocity 15, depenetration 2, interpolation + continuous dynamic, accel sampled per physics step, lance/props ignore trigger hits | Bot regression below (peak tilt 12 deg, max impact dv 7.3) |
| Unity Play looked worse | Build used Mobile level: 2-bone skinning, 1024 shadows, 1 cascade, no soft shadows, MSAA off (fixed Nov 5) | Build-time upgrade (restored after build): aniso forced, 2048 shadows, 2 cascades, soft shadows; 4-bone skinning now permanent; browser paces frames on WebGL | Build log: ForwardLit 16 variants, cascades + soft shadows kept; headless Edge render of the build; live Unity Play loads the new build |

## Test matrix (summary)
- Static validation (Edit mode): **554 PASS, 0 FAIL, 9 WARN** (decor props that use vertex colours, no UVs - expected). `Logs/inspection/validation.md`, `validation_matrix.csv`.
- Character x chair: 7 x 4 = 28 combos, wheel W03, 12 views each (front, rear, left, right, 4 diagonals, elevated, low, head, hips): `Logs/inspection/matrix/`.
- Poses: 7 riders x 7 states (None, SteerLeftFast, Wobble, Flail, Celebrate, KickL, KickR) + 12-step turntables on H01: `Logs/inspection/poses/`.
  Note: the automatic stretch metric reports FAIL for every rider because it divides by sub-millimetre sliver edges left by mesh
  decimation; the rendered images show no visible stretching. Treat that column as noise until the metric ignores tiny edges.
- Motion: 7 riders accelerating, turning both ways, braking, reversing, coasting + head-on and T-bone collisions: `Logs/inspection/motion/`.
- Bot regression (`Logs/playtest_report.txt`, block "LEAD RUN NOV8-B"), items on:
  - Race: winners 1:52-1:58, max ejects per rider 6-7, eject reasons slip 21 / pen 15 / impact 6 / reset 3 / rammed 1, peak tilt 12.3 deg.
  - Hot Seat: normal 80 s rounds, 7 transfers.
  - Joust: all matches decided, 7 lance unseats.
- WebGL: built (83 MB), served locally, headless Edge host + phone controller: phone joined, readied, raced and pushed. Live Unity Play
  link serves the new build (build id 90b7d75a-...).
- Standalone (Windows) build: not re-tested this session.

## Follow-up: per-rider chair widening (owner chose "widen chairs")
Big riders were wider than the H01 office chair's and H03 recliner's armrests (seat-fit side overlap 380-1560 cm3). Riders are not
shrunk; instead `SeatFit.SeatRiderWide` stretches the chair sideways for that rider:
- Only above `ChairDefinition.widenFromY` (H01 0.34 m, above the gas lift; H03 0.14 m, above the dolly's casters), with a 2 cm ramp, so
  the base, casters and wheel mounts never move. Limit `maxRiderWiden` (H01 1.5, H03 1.6); H02 / H04 never widen (1.0).
- The widening is chosen from the measured overlap in 5% steps, the rider is re-fitted against the widened solid columns, and the
  widened meshes (normals / tangents follow the stretch) are built once per chair x step and shared. Trial steps keep no meshes.
- Visual only: colliders, mass and handling are the same for every rider. PushStick re-measures the widened chair (cache key has the width).

| pair | widen | side overlap before -> after (cm3) | fit |
|---|---|---|---|
| H01 / C01 The Agent | 1.30 | 749 -> 40 | clear, back gap 2 cm |
| H01 / C02 Big Dave | 1.45 | 1066 -> 53 | clear, back gap 3 cm |
| H01 / C05 knight | 1.50 | 743 -> 37 | least-penetration (52 cm3 at the lumbar pad; was already speckling there before widening) |
| H01 / C06 rugby | 1.45 | 379 -> 32 | clear, back gap 2 cm |
| H03 / C01 The Agent | 1.50 | 1114 -> 0 | clear (was least-penetration before) |
| H03 / C02 Big Dave | 1.35 | 1557 -> 108 | clear, back gap 2 cm |
| H03 / C05 knight | 1.40 | 1292 -> 107 | clear, back gap 2 cm |
| H03 / C06 rugby | 1.25 | 626 -> 48 | clear, back gap 4 cm |
Other riders and chairs are unchanged (widen 1.00). Captures: `Logs/inspection/Logs/inspection/matrix_widen/`.

Verification of the widening:
- Runtime validation (Play mode, all 28 combos) with vs without widening (`Logs/inspection/validation_widen_on.md` vs
  `Logs/inspection/Logs/inspection/val_nowiden/validation.md`): seat checks on the 8 widened pairs went from 24 PASS / 6 WARN / 10 FAIL
  to 27 / 5 / 8. Total FAIL 302 -> 288; the rest of the difference is run-to-run noise in the live stick checks.
- The runtime validation also shows FAILs that were there before widening and are NOT fixed. The earlier "28/28 fitted" claim came
  from the seat-fit metric; these mesh ray checks are stricter:
  - seat.back_clearance / back_through for C01 on H01 and C06 rugby on H01 / H03: the low back is 1-4 cm into the backrest by ray test.
  - C06 on H01: seat.hover "no seat under bottom points".
  - C02 on H01 and C06 on H03: seat.penetration FAIL (arms or thighs 2-5 cm into armrest or cushion edges).
  - skin.stretch: every rider (known false positive, see below). stick.body: stick touching the rider's body in many combos.
- Bot regression A/B (`Logs/playtest_report.txt`, blocks NOV8-W = widening on, NOV8-W0 = widening off, 4 matches per mode each):
  all races finished, Hot Seat 12 / 17 transfers, every Joust decided. Slip ejects (57 on / 66 off) are item noise, not the widening.
- WebGL rebuilt (83 MB, ForwardLit 16, cascades + soft shadows) and published: the public link now serves build 6c5fdb57.

## Follow-up 2: "backrest" failures, knees, stick, maps (owner: "fix backrests", then "knees are bugging", "stick needs to push off the ground", "desks grounded, random props on the race way")

### What the backrest failures really were
The runtime ray checks blamed the backrest, but measuring each failing vertex (chair-space position, which surface it hit, which way
that surface faces) showed:
- C01 The Agent / C06 rugby on H01: 6-7 flank vertices about 34 cm out to the side and 18-20 cm above the seat, in the front of the
  ARMREST pads (close-ups confirmed the pad inside the belly). Not the backrest.
- C06 on H03: bottom vertices about 1 cm into the cushion top (the allowed 2 cm sink) counted as "through the backrest".
- The genuine one: C04 Ms. Chalk on H01, the chameleon's tail on her shoulder going 5 cm into the mesh backrest.
The checks now say where the worst sample is (x, height, which way the surface faces) and ignore by-design cushion sink (still judged by
seat.penetration with its 3 cm cushion tolerance).

### Fixes
- Widening keeps going once a chair is widened: trigger stays at 150 cm3 of armrest overlap, but a widened chair now steps on until
  the overlap is under 10 cm3 (H01 limit 1.5 -> 1.6). Lowering the trigger for everyone was tried and rejected: slim riders whose
  forearms rest on the armrests got 1.65-1.7x chairs and C07 got worse.
- Rider rig hip line: CharacterRig used SeatFit's hipY (5th percentile of the rear 40% of the mesh), which caught tucked calves.
  C06's pelvis pivot sat 14 cm BELOW the seat (his left calf was skinned to the pelvis: the hover FAIL and torn knees), C07's 12 cm
  too high. It now uses the seat underside on the centre line (seatY); all 7 riders: pelvis 5-7 cm, leg pivots 7-10 cm above the seat.
- Leg weights: vertices clearly below the seat underside are legs even when they sit behind the hip joint (tucked calves).
- C04 Ms. Chalk: seatOffset z +0.04 (her thighs are shorter than the cushions are deep): H02 and H03 seat checks all pass.

### Measured (rest pose, all 28 rider x chair pairs, OCCValidation.CheckRigs)
| stage | seat FAIL | seat WARN |
|---|---|---|
| before (widening as published) | 18 | 14 |
| + widening finish target | 14 | 12 |
| + hip line + below-seat legs | 10 | 12 |
| + knee weights, C04 offset, hover check samples the buttocks | 8 | 9 |

Widening now chosen (finish target): H01 C01 1.40, C02 1.60, C05 1.55 (still least-penetration, 55 cm3 lumbar), C06 1.60;
H03 C01 1.30, C02 1.45, C05 1.55, C06 1.35. (The earlier table listed H03/C01 as 1.50; the run actually used 1.30.)

### Knees ("the knees are bugging")
Causes found (two read-only investigations + reviews, then measured): (1) the hip-line bug above (C06's calf on the pelvis bone);
(2) every rider's palm is welded to a knee, so the forearm skin zone covered the knee and every 29 deg stick stroke dragged it;
(3) in stick mode the legs still yawed 8 deg with steering, pitched 12 deg on brake, and the whole leg bone was lifted 2-5 cm on every
push (FloorPen). Fixes (CharacterRig): leg wins the contact zone under the forearm, the non-stick hand rides the knee, no steering
yaw / brake pitch in stick mode, floor contact by counter-rotating the leg about the hip, stick rest drop capped by the cushion,
celebrate bounce in phase, [DefaultExecutionOrder(50)]; PushStick: stroke arm pitch follows the planted tip at half amplitude, arm-roll
trim halved while planted.
Measured live (14 physical rigs, push + weave + brake, knee-front skin in pelvis space): mean worst-knee travel **12.4 cm -> 1.7 cm**.
Left: The Agent 3-5 cm (his clipboard, held in both hands, rests on his knees).

### Stick pushes off the ground
The old stroke swept the tip along a fixed 0.62 m path (skating at low speed, dragged at cruise), and its clearance maths divided by
(1 - u) for shaft samples next to the fist: the knee under the palm threw the tip 2-5 m out of reach, so the stick hung in the air
(the "forward through the air" look in the motion captures). New stroke (PushStick): the tip is planted on the floor beside the knee
and held still in the world while the chair rolls past (stick slides through the fist), released on reach / lateral drift / clearance
/ phase, lifted on recovery and kept 5 cm up while coasting (no skidding). Clearance for the planted stroke counts the rider only on
the lower 60% of the shaft and the chair up to 65% (swept 0.6-0.8 on all 28 combos), the stick may sit 8 cm out of the palm in the
stroke only, and the tip point sits 3 cm up so the stick end rests on the floor.
Measured live (28 physical rigs, 3 s held push, per frame): **20 of 28 rider x chair combos plant** (24 after the review fix below); while planted the tip is on the
floor (0.0 cm) and still in the world (0.00 m/s), 0.12-0.23 s per stroke. Not planting: The Agent (stick hand at chest height behind
the clipboard), Sir Roundtable (short lance-stick hold), and some stool combos (tall seat) - they keep the lifted stroke.
Validation (runtime, 28 combos): stick.floor FAIL 5 -> 0; stick.body 103 FAIL + 29 WARN -> 123 + 13; stick.chair 15 + 6 -> 22 + 4
(mostly Ms. Chalk and the Salaryman: the planted shaft grazes armrest / seat edges by 1-3 cm). That is the cost of a stick that
actually reaches the floor; documented, not hidden.

### Maps ("desks should be grounded", "random props thrown around on the race way")
- Overtime Circuit's 27 cubicle desks were 6 cm slabs at 0.69-0.75 m with nothing under them (9 had a partition through them): each
  now has two side panels to the floor and a modesty panel; the partition moved behind the z = 0 row. Measured: legs min.y 0.000.
- Tripo props were grounded on their single lowest vertex (other feet up to 9 cm up): Prop() now levels each by the per-quadrant foot
  gap, capped at min(5 cm, 5% of height).
- Race clutter: 11 knockable props sat 5.7-5.8 m off the centreline with triggers 0.25-0.35 m inside the 5.6 m lane edge, were
  launched at 1.1x chair speed with no cap, lay in the lane for 20 s and were never reset. Now: the 6 inner-edge ones are removed (no
  room before the partitions), the 5 outer ones stand flush to the wall with triggers outside the lane; a hit launches them at most
  4 m/s, biased outward, then they shrink away and reset to their spot (measured: back at full size 2.9 s after a 3 m/s hit).
  Two decor paper piles and the corner cones that sat inside the lane, plus plants / copier / couch / wet-floor sign near the line, were
  moved to the walls; the whiteboard on the top wall stood side-on 2 m across the lane line (turned to face the track). Dropped paper
  stacks (an item) now expire after 25 s, max 4. A dev-build check warns about any prop inside the lane (none after the fixes).
- All four maps build; the 12 spinning item boxes are deliberate pickups and unchanged.

### Regression
- Runtime validation total FAIL 288 (widening run) -> 300; by check as above (seat 22 -> 12, stick.floor 5 -> 0, stick.body / chair
  up as described; skin.stretch unchanged false positives).
- Bot suite (`Logs/playtest_report.txt`, block NOV8-K): race winners 1:37-1:43 (were 1:53-2:11), slip ejects 18 (57), no stuck spots;
  Hot Seat 10 transfers; every Joust decided (Joust stuck time noisy as in earlier runs).
- Captures: `Logs/inspection/Logs/inspection/matrix_final/`, `motion_final/`.
- New Editor tools: `OCCValidation.CheckRigs(prefix, checkPrefix)` (rest-pose rows for named rigs in ~1 s), `OCCProbe.StartStickProbe`
  (per-frame stick tip stats), PushStick editor-only `PinRelease` / `PinReleases`.
- Independent review (3 lenses, each finding adversarially verified): 2 confirmed and fixed before the build - (1) baking the
  non-stick palm onto the knee would tear that forearm in flail / celebrate / wobble poses: NonStickHandRidesKnee is now off;
  (2) the plant's shortest-hold margin ignored the 8 cm stroke grip offset, so some pins let go on their first frame: the margin now
  includes it. After both: **24 of 28 combos plant the stick**, knee travel still 1.7 cm mean (only The Agent > 2.5 cm, clipboard).
  4 other findings were refuted (e.g. the widening search cost runs in the boot prewarm behind the menu).
- WebGL rebuilt (83 MB, ForwardLit 16, cascades + soft shadows, 0 errors) and published: the public link serves build ed15a164.

## Follow-up 3: The Agent's and the knight's sticks reach the floor (owner: "Yes, fix those two")
Measured why they could not plant: The Agent's stick hand is on his clipboard, 0.86-0.93 m up and 0.7-0.8 m in FRONT of the hip
(1.37 m up on the stool); the knight's lance can only be held below its guard (longest hold 1.07 m) and his armour plus the 1.55x
chair need a line ~1.0 m out. Changes (PushStick):
- A reach-limited plant goes to the FRONT edge of the window the floor is in reach (it used to go to the back edge and let go on the
  next frame), and a hand far ahead of the hip plants under the hand (never ahead of it: the stick would lean back into the face).
  Both keep the shortest-hold margin. The reach test counts the grip's 8 cm stroke offset toward the line.
- Sticks that still cannot reach are lengthened once per rig (FitReach, when the rig first measures its chair), and again (at most
  twice) if a real plant is still out of reach - only as much as needed, at most 1.5x, along the shaft (thickness only sqrt):
  measured knight lance x1.1-1.2 on H01-H03, x1.5 (about 2.4 m) on the bar stool; The Agent's broom x1.3 on the stool only.
- Between pushes the ready pose rests beside the knee unless a push is due (an under-hand plant otherwise held the broom head in
  front of The Agent's face), eased (no single-frame jump); the unplanted tip's sideways position is eased (it flip-flopped ~0.4 m
  every other frame on the rugby player); the first push from rest eases onto its plant (The Agent's used to teleport 1.35 m).
- Independent review (2 lenses, adversarial verify): 4 confirmed and fixed (ready jump, min-hold under the hand, re-fit after
  ClearCaches, editor stick radius with the stretch). Also guarded an unrelated Nameplates index error seen once in a bot run.
Measured live (28 physical rigs): **27 of 28 combos plant** (only Big Dave's telescoping grabber on the stool does not). The Agent
13-39% of push frames planted on all four chairs, the knight 22-38%; planted tips 0.0 cm off the floor pad and 0.00 m/s; no
sideways flip-flops; captures `Logs/inspection/Logs/inspection/motion_reach3_H01/`, `motion_reach3_H04/`.
Regression: runtime validation FAIL 298 (published build 300; seat 12, stick.floor 0); bot suite NOV8-R2 all races finished
(1:40-1:50), Hot Seat 9 transfers, every Joust decided, no console errors. WebGL rebuilt (renders lit in headless Edge) and published:
build 0c97b8f7.

## Follow-up 4: Big Dave's grabber, the knight's lance at rest, The Agent's knees (owner: "work on all of these")
- **Big Dave's grabber on the bar stool** could not reach the floor: its telescope stopped at +0.3 m and the reach fit skipped
  grabbers. Now (PushStick.GrowTelescope) the telescope itself extends further on that rig, only as far as needed and at most to
  1.5x the longest nominal hold; claw and handle keep their size. Reset with the other reach fits on ClearCaches.
- **The knight's lance stood up to ~0.4 m taller at rest**: the reach fit scaled the whole visual, so the guard and plume above
  his hand grew too. Lengthening is now a stretch of a per-rig copy of the stick mesh only between 8 cm above the tip and just
  under the lowest hold (PushStick.StretchBelowHold); everything above it (grip, guard, plume, broom head) only moves up, keeps its
  size, and the stick keeps its thickness. Applies to every lengthened pole (The Agent's broom on the stool too). Measured at rest:
  the lance top is 0.76-0.86 m above the knight's hand on all four chairs, the stool's 1.5x included (uniform 1.5x was ~1.26 m).
- **The Agent's knees** (3-6 cm): traced per frame. The leg bone never moves; the knee-front skin carries ~35% stick-arm weight
  from the weight smoothing (his clipboard hands are welded to his knees by design, so the skin bends instead of tearing), and his
  hands sit 0.7 m from the spine pivot (most riders 0.2-0.5 m), so the torso's +-10 deg steering roll / brake pitch and the stick
  arm angles swing them twice as far. Zeroing the stroke's arm swing alone changed nothing (5.3 cm); counter-rotating the lean
  alone changed nothing either (the shoulder itself swings ~10 cm). Fix (CharacterRig): hands that rest on a knee and sit far from
  the spine (lever 0.5 -> 0.65 m: The Agent fully, Big Dave ~fully, the knight's left hand partly) are aimed back at their modelled
  spot in the pelvis frame before the arm pose (HandAim), and PushStick scales that arm's stick angles by (0.5 / lever)^2.
  Measured live (28 rigs, push + weave + brake): The Agent's stick-side knee **4.9-5.6 -> 2.9-3.7 cm**, Big Dave 1.2-1.8 ->
  0.7-1.2 cm, everyone else unchanged.
Measured live (28 physical rigs): **28 of 28 combos plant** (Big Dave on the stool 21-24% of push frames). Validation (runtime, two
runs): FAIL 289 / 294 (was 298; seat.hover 2 -> 0; stick rows move by a few between runs; no new skin.stretch rows).
Independent review (read-only, findings self-refuted where possible): 1 confirmed and fixed - the stretch band started 8 cm up,
inside Ms. Chalk's pointer glove and cuff (its lowest ~20%), so a lengthened pointer stretched the glove; the pointer's band now
starts at 0.21 x its length (measured: glove profile identical to an unlengthened pointer). Refuted: matrix spaces under the
lance's rotated holder, repeated lengthening, ClearCaches ordering, mesh leaks, grabber handle offset, HandAim spaces/sign, the
roll solver's follow check, other riders.
Bot suite NOV8-F4: all four races won in 1:40-1:49 (two player bots DNF on H03 / H04, as in several earlier runs; nothing changed
here touches physics), ejects pen 14 / slip 18 (17 / 19 before), Hot Seat 20 transfers, every Joust decided, no console errors.
WebGL rebuilt (83 MB, ForwardLit 16; renders lit in headless Edge) and published: build d2abb012.

## Follow-up 5: wheels sinking through the floor (owner's physics brief)
Root causes (measured, plus a 5-auditor read-only workflow with adversarial verification):
1. PHYSICAL. ChairMotor's caster supports were soft raycast springs (K 3200·m/90, 80 mm reach, static sag 46-69 mm) with no
   stop: a support bottomed at only 1.16-1.74x its static load, so any lean or turn rolled the chair 13-18 deg and sank the outer
   supports 7-9 cm under the floor until the base box (11 cm up) caught the chair. Spring force also pushed along the chair's up
   axis, not the floor normal.
2. PHYSICAL/VISUAL. The supports sat on an even ring that did not match the visible casters (H01/H02 24-48 deg out of phase,
   H03 six phantom supports at r 0.50 vs four casters at 0.42), so a tilt dropped visible casters outside the support polygon.
3. VISUAL. Moulded casters hovered 1.1-3.4 cm at rest; custom tyres could only slide up to "root plane on the floor"; floor
   paint (zones, lane lines, stripes) were collider-less 1-2 cm slabs above the physics floor (tyres always looked sunk).
Fix (one contact model, ChairMotor + ChairFactory): supports at the measured caster patches; stiff tyre springs (6 mm sag, the
stiffest stable at 50 Hz, damping 0.6, force along the floor normal, wheels rest 2 mm up); behind them one frictionless convex
bump stop per caster built from the moulded caster's own vertices (SeatFit.casterHulls; spheres as fallback) so PhysX contact
stops a caster AT the floor when a load outgrows its spring; grip uses spring + bump-stop load (from contact impulses). Rigid
casters tip by lifting, so caster grip is capped at 0.85x each chair's static stability ratio (support edge / CoM height:
H01 0.45 g, H02 0.39, H03 0.57, H04 0.40) - a hard turn now drifts instead of flipping - and the rider's lean torque fades out
by 8 deg of lift. Legacy springs kept behind ChairMotor.LegacyCasterSprings (A/B). Maps: floor paint is now <=3.5 mm decals;
the Training ramp starts flush; the 12 cm bumps are rounded humps. Debug gizmos: ChairMotor.ShowContactGizmos.
Measured (Editor/OCCWheelProbe.Scenario, 4 chairs x moulded + custom wheels, 22 driving phases + head-on and side rams):
worst visible wheel depth 9.4 -> 0.2 cm, support points 9.3 -> 0.2 cm, no chair tips in any driving phase (only the forced
shove). Bot suite NOV8-WP: races 1:43-1:47, all player bots finished, ejects as before, Hot Seat 11 transfers, every Joust
decided; monitor over every match: 29/40 chairs never > 5 mm, every > 1 cm case was a chair on its side or mid-impact.

## Main menu character pass (owner's menu brief; gameplay left as is)
How the preview works: GameRoot.RefreshPreview -> ChairFactory.Build(preview) (no Rigidbody / motor / occupant); the root is
yawed by GameRoot (turntable), ChairSway rocks the seat, CharacterRig (runtime auto-skinned 9-bone rig, no Animator/Avatar/IK)
animates the rider, PushStick places the stick. One writer per transform (no conflicts). Measured with new tools
(Editor/OCCMenuAudit: one-bone cross-talk test, live idle skin-deviation scan, contact sheets, per-chair overviews):
- Root causes of the warping: (a) the stick arm was posed for the stick even at rest (pitch -8, roll trim to 16 deg) while that
  hand is welded to a knee by the smoothed weights: right knee / forearm torn 6-10 cm on every rider; (b) a shared +-6 deg torso
  sway dragged every resting hand (knee, hip, clipboard) and the skin under it 2-4 cm; (c) the gameplay leg drop (The Agent 8 deg)
  pulled thighs away from the hips and bent his clipboard; (d) head glances to 30 deg bent the knight's helmet / gorget.
- Fixes (preview only unless noted): resting hands are held at their modelled spot (CharacterRig.HandAim: on-knee hands follow
  their knee, others the pelvis; MenuHandPlant); the stick arm is not posed and the stick adapts to the hand (PushStick
  MenuArmStill, MenuGripSlack 0.3 m so it stands clear of knee / armrest); legs keep the modelled pose (MenuKeepModelLegs);
  per-character idle profiles on CharacterDefinition (menuSway / Breath / Look / Posture / HeadPitch): Agent relaxed, Dave heavy
  breathing, Salaryman slouched chin-down, Ms. Chalk composed quick glances, knight proud and stiff, Crashout restless leaning
  in, Gamer forward lean eyes down; the stick's rest shape freezes 1.5 s after a preview spawns (two near-equal shapes swung the
  lance ~0.7 m every 3.5 s); GameRoot builds at the turntable yaw (no 180 deg first frame) and skips rebuilds when nothing changed.
- Measured (all 28 rider x chair previews): worst idle skin deviation 9.7 -> 2.6 cm (p99 <= 2.2; Ms. Chalk <= 0.6); 0 hand /
  forearm vertices inside any stick; stick tip worst single-frame move 54 -> 0.5 cm; switch stress (50 switches, one per frame):
  1 preview at a time, 0 non-finite transforms, 0 yaw jumps, no mesh leak; 60 s idle: 0.00 cm root drift. Runtime validation
  FAIL 294 -> 273 (stick.body.rest 26 -> 5). WebGL build checked headless: menu, Customize, character switching all render. Published: build d0fe96de.
- Renamed C06 to "The Sports Crashout" (owner request).

## Critical pass: main-menu warping (owner brief, night of Nov 8-9; measure = verified visual before/after)
Evidence lives in `Logs/inspection/pose/<before|after2|after3>/pose_MENU_H01_C0x.png` (+ `pose.md`): per character, 12
one-bone poses (head turn / nod / tilt, each arm raise, arm out, torso lean / side, each leg kick); rows = textured 3/4
view and heat maps (3/4, side, back) colouring every vertex by how far it strays from moving rigidly with its own bone.
Close-ups: `pose/zoom/`. Menu sheets: `menu/chalk_before2` vs `menu/chalk_after2`, overviews `menu/prop3d_v6`,
hover wheels `menu/hover/hover_yaw90.png` vs `hover_yaw270.png`.

Root causes found and repaired (no hiding, shrinking, static images or locked joints):
1. **Weight smoothing crossed contacts.** The 12 Laplacian passes run over the welded Tripo shell, which also welds a hand
   resting on a knee, a belly on the thighs, a forearm on the flank. Arm weight leaked into knees and leg weight into bellies,
   so raising an arm lifted the thigh under the hand (red knee in the heat maps). CharacterRig now limits smoothing to real
   joints (`ContactSafeSmoothing` / `LimitContactBleed`: a vertex may gain weight only from its bone's anatomical
   neighbours; arm <-> torso only inside the shoulder zone).
2. **Arm capsule too fat inside the leg volume** (the >= 7 cm hand radius swallowed the kneecap): `LegZoneHandRadius` 4.5 cm.
3. **Arm weight falloff of 0.35 radii everywhere**: now 0.08 away from the shoulder (`ContactFalloff`); the shoulder keeps 0.35.
4. **Neck blend reached 7 cm below the neck** and dragged collars / the knight's gorget on head turns: 3.5 cm.
   Measured (foreign vertices > 1 cm, all 12 poses, 7 riders): 39,900 -> 24,552. Arm poses: Agent 2354 -> 683, Big Dave 1776
   -> 803, Salaryman 1158 -> 277, Ms. Chalk 701 -> 104, knight 1929 -> 608, Crashout 1805 -> 936, Gamer 1334 -> 319. Head
   poses: Ms. Chalk 470 -> 106, Salaryman 729 -> 480. Menu idle (all 28 previews, 20 s): worst skin deviation 2.6 cm (Ms.
   Chalk <= 0.5 cm).
5. **Ms. Chalk's legs through the bar stool** (owner screenshot): the seat fit weights lower-leg overlap at 0.05 because
   gameplay poses the legs, so stool riders sat centred with their shins through the seat rim (610 cm3). With no backrest
   nothing holds a rider back, so on backrest-less seats legs now count fully (`SeatFit.StoolLegWeight` 1): she sits 17 cm
   further forward with her shins in front of the rim (0 cm3), bottom still on the seat (323 cm2 contact). Salaryman 111 -> 0,
   Crashout 270 -> 3, Gamer 459 -> 0. Backrest chairs are unchanged (A/B: weighting legs there pushed riders into backrests).
6. **Sticks through / beside the hands in the menu** (owner screenshot: pointer through Ms. Chalk). My previous pass let the
   resting stick sit up to 30 cm outside the palm (MenuGripSlack 0.3): sticks floated beside hands. Held in the palm (4 cm)
   instead, the shaft ran through the thigh the hand is welded to (37-1244 skin samples inside). The rest search only knows
   lateral extents (knees, elbows, the star base, all projected sideways), so it cannot see that a shaft can pass beside a
   knee. New `PushStick.MenuPropSolve` (preview only, once per spawn): tests candidate lean / tilt / grip offsets against the
   real baked skin and chair meshes with the stick's measured thickness per section, keeps the clear one nearest the palm, a
   stick more than 6 cm off the palm must lean on the body or chair (no stick standing alone), the head gets +7 cm for the idle
   head turns and the broom head / lance bulb is kept off the face. Over 20 s of menu idle, 27 of 28 rider x chair previews
   never have a skin or chair sample inside the stick (the 28th grazes one sample at 0.0 cm); before: 0 inside but 17-30 cm off
   the hand, or in the hand but 37-1244 samples inside. If nothing is clear (none found) the old search is kept.
7. **Hover wheels** (owner: "rotate them 180 degrees"): W04 modelYaw 90 -> 270. The pod has lit ends at both ends and is
   centred on its stem, so the change is subtle; before/after renders in `menu/hover/`.
8. Found on the way: `SkinnedMeshRenderer.BakeMesh(m, useScale: true)` pairs with the renderer's full localToWorld (0.5 mm vs
   the CPU skin); the close-up tool used the other pairing and is fixed.

Not fixable by weights (verified in close-ups `pose/zoom/MENU_H01_C02_fall35.png` vs `_fall08.png`): where a palm is modelled
fused into the trousers (Big Dave, The Agent, the Crashout), lifting that hand off the knee either drags the knee along (soft
weights) or stretches a sheet of trouser (sharp seam): worst 8-13 cm on a 25 deg arm raise. The menu keeps those hands planted, so
it is not visible there; separating them needs the model edited (or a re-generated asset with the hands off the knees).

Validation (runtime, all combos): FAIL 288 -> 270 vs the 12:38 baseline (stick.body.rest 53 -> 33, seat.penetration 9 -> 3,
seat.back_* 10 -> 3, stick.floor 5 -> 0). The stroke-phase stick rows rose versus that baseline from earlier follow-ups, not
from tonight's skinning (A/B with the old skinning: FAIL 272, same stroke rows). WebGL build checked headless (menu, Customize,
Ms. Chalk on the bar stool) and published: live build 486c0d23 (was d0fe96de).

## Known remaining issues
1. The knight on H01 still touches the lumbar pad slightly (55 cm3, least-penetration fit at 1.55x).
2. (Follow-up 4: Big Dave's grabber now reaches the floor from the stool; the lengthened lance no longer stands taller above the
   hand.) The Agent's stick-side knee still moves ~3-3.7 cm (was 5-6). Not traced further; the remaining arm motion on that hand
   is the stick's own (roll trim 0-8 deg, stroke pitch), which keeps the stick out of his body.
2a. The planted stick grazes armrest / seat edges by 1-3 cm on some combos (stick.chair 15 -> 22 FAIL), mostly Ms. Chalk.
2b. Remaining seat FAILs (12 in the runtime run): leg / thigh contact with cushion fronts (C04 on H04, C03 / C06 on H01 / H03), the
   gaming chair (H02, never widened) armrest at The Agent's flank, C06's hover sampling on H02 / H03.
3. Party mode still needs a host that serves the custom page (Unity Play ignores it); see earlier notes.
4. Stretch metric false positives (above).
5. Windows standalone not rebuilt/tested.
6. Menu sticks (Nov 9 pass): in the fist for The Agent (1.5-4.5 cm off the palm) and Ms. Chalk on the stool (10-12 cm), elsewhere
   leaning against the leg / chair beside the resting hand (10-30 cm; the Crashout on the bar stool 45 cm). Fingers are not rigged,
   so a real grip around a stick would need the hands re-modelled. Two of 28 previews graze by < 1.5 cm. The 3D solve runs once
   per preview spawn: ~53 ms mean, 136 ms worst in the editor (one short hitch when switching rider / chair in Customize).
6a. Hand-on-knee riders (Big Dave, The Agent, the Crashout): palm and trousers are one fused surface in the Tripo meshes, so a
   raised arm drags or stretches the knee (8-13 cm at 25 deg). Planted in the menu; needs an asset edit to fix properly.
7. Physics: caster grip is now capped by stability (hard turns drift); gameplay stick still goes through the palm (grip <= 4 cm).

## Tools added
- `Tools/Office Chair Chaos/Inspection/...` menu, or from code: `OCC.EditorTools.OCCInspection.CaptureMatrix()`, `CapturePoses()`,
  `CaptureMotion()` (Play mode, queued jobs, write `_done.txt`), `OCC.EditorTools.OCCValidation.RunAll()`.
  All Editor-only; runtime logs are gated on debug builds.
- Menu warping pass (Play mode, after `OCCMenuAudit.Build(chairs, chars, wheel)`): `OCCPoseCompare.Capture(tag)` (one-bone pose
  sheets + heat maps), `OCCPoseZoom.Capture(tag, bones, eulers)` (textured close-ups of a CPU bake), `OCCMenuStick.Report(tag)`
  (stick vs skin / chair with the stick's measured thickness per section, hand-to-axis distance), `PushStick.DebugProp()` /
  `DebugRestSamples()` (why a stick sits where it does).
