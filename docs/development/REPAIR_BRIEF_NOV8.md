# Office Chair Chaos - Rendering, Character, Asset & Physics Repair (owner's brief, Nov 8 2026)

Condensed from the owner's brief (the original was pasted into the lead's session; it was cut off in section 16).

## Owner's overall instructions
- Act as lead gameplay engineer, technical artist, rigging specialist, physics engineer and QA lead.
- Ground-up technical audit and repair of the existing Unity project. Investigate, diagnose, implement, test, iterate.
- Authorized to modify the project to fix the problems, preserving existing assets, with backups before destructive operations.
- Assume every visual, physics, collision, rigging and animation system may contain errors until inspected and verified.
- Do not fix character problems by hiding body parts, replacing models with capsules, shrinking arbitrarily or removing features.
  Preserve the intended designs. Primitives only as invisible collision proxies, diagnostics or internal physics parts.
- Fix root causes in shared systems first, but do not assume one common cause; per-asset configuration may be needed.
- Never claim a visual test passed without actually rendering it; record limitations instead.

## Project facts (lead's notes - differ from the brief's generic assumptions)
- Unity 6000.6.7f1, URP 17.6, targets WebGL (Unity Play + self-hosted party page) and Windows. Single scene Assets/Scenes/Main.unity;
  everything is built in code under Assets/OfficeChairChaos (GameRoot, MapBuilder, ChairFactory...).
- Characters C01-C07 are Tripo-generated STATIC meshes (no skeleton, no Animator, no Avatar, no animation clips). They are auto-skinned
  AT RUNTIME by Scripts/Presentation/CharacterRig.cs (pelvis/spine/head/belly/arm/leg bones, weights computed from the mesh) and posed
  procedurally with springs every frame. So "rig / bone weights / animation" problems live in CharacterRig.cs, not in import settings.
- Chairs H01-H04 are Tripo static meshes; SeatFit.cs measures cushion/backrest by raycasts; moulded casters are cut away and replaced by
  wheel models from WheelDefinition (W01-W07 cosmetics) via WheelVisuals.cs. ChairFactory.cs assembles chair + wheels + rider + stick.
- Push sticks: Models/stick_pointer, stick_grabber, stick_broom (tip at origin, shaft +Y) and the knight's lance; PushStick.cs.
- Physics: Physics/ChairMotor.cs (Rigidbody chair controller), Physics/Occupant.cs (rider seated/ejected/ragdoll state machine).
- Modes: Scripts/Modes RaceMatch, JoustMatch, HotSeatMatch (+ party mode). Bot regression: PlaytestLauncher.Launch("Race,HotSeat,Joust", 4, 4f).

## Owner-reported problems
1. Heads stretch / deform / elongate / partially separate when characters move (neck spikes, ribbons). Limbs elongate.
   After the Nov 5 re-import at higher detail, riders also render too big and some have a warped (blob) arm.
2. Characters pass through their chairs (embedded, seat/backrest/armrest penetration). The Loser floated in front of the seat.
3. Push sticks pass through characters, hands, torsos and chairs (the idle stick lay across the lap; on The Gamer the grip was in his face).
4. Wheels: possibly wrong orientation/pivot/scale/axes; casters should swivel to travel direction and spin from speed/radius incl. reverse;
   no floor clipping; cosmetic FX (neon trail, pirate splash, classic skid, hover, ball, snail slime, gravity particles) stay attached and
   never change gameplay physics.
5. Chair physics should be believable and playable: gradual acceleration, momentum, smooth braking, harder turning at speed, some lateral
   slide, weight transfer, mild wobble, distinct handling per chair, cosmetics don't change handling. Check transform vs Rigidbody mixing,
   double-applied forces, wrong deltaTime scaling, overlapping/self colliders, excessive angular velocity, ground contact assumptions,
   interpolation, CCD where justified.
6. Collisions: player vs player, vs own chair, chair vs chair, wheel vs ground, vs environment, stick vs own character / opponents,
   triggers vs physical, joust hit detection, hot seat transfer. No falling through ground, no explosive self-collision impulses.
7. Procedural motion: subtle lean into acceleration/turns/braking, stable torso, hands, legs, collision reactions - secondary to correct rigging.
8. The Unity Play / WebGL build looks especially bad. Compare Editor vs standalone vs WebGL; check skinning limits, shader stripping,
   quality settings, texture compression, culling/bounds, frame-rate dependence.
9. Test every character x chair x wheel x equipment x mode x state; build diagnostic tools (rig inspector, seating inspector, wheel
   inspector, collision debugger, screenshot/turntable capture) and automated validation; keep debug tools out of release behaviour.
10. Graphics quality: materials, normals, filtering, texture resolution, AA, shadows, LOD/culling/skinned bounds, camera clipping -
    without severe WebGL performance cost and without an art-style redesign.

## Lead's live evidence (Nov 8, captured mid-race in the editor with the CURRENT code, before this repair)
Images: C:/Users/David/AppData/Local/Temp/claude/7361b197e8d1deb8/55cc1479-d3e3-479d-b67b-135517294a79/scratchpad/motion/frame_00.png
and frame_01.png (4 racers; top/bottom rows are two camera angles per racer).
- The STICK-SIDE ARM stretches into a long smeared blob reaching toward the push stick (C01, C02 Big Dave, C06 rugby clearly; C07 too):
  the arm is being driven/rolled toward the stick grip beyond what its skin weights can follow (rig x stick interaction: PushStick's
  arm-roll solve + CharacterRig arm bones/weights). Arms must keep their length and shape; move the stick to the hand, not the hand to
  an unreachable stick.
- Riders look oversized relative to their chairs since the higher-detail re-import (Big Dave dwarfs the H01 chair).
- The new H01 mesh-back chair renders speckled/noisy (mesh holes texture) - likely texture/mip/alpha or normals; graphics workstream.
- Correction on the "speckled" H01 backrest: the speckles take the rider's shirt colour (cyan behind C01, orange behind C07, white
  behind C02) - it is the rider's BACK poking through / z-fighting with the backrest surface, i.e. a seating penetration (seat
  workstream), not a texture problem. Riders need a clear gap from the backrest at every height.
