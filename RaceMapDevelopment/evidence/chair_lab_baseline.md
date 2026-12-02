# Chair lab baseline (2026-11-09 01:17)

Driven through ChairCommand on a real ChairMotor, Physics step 0.01999999 s, rider C02, wheels W03.


## H01 Mesh Office Chair

mass 90, caster radius 0.33, comHeight 0.55, softSpeed 6, pushImpulse 70 every 0.42 s, maxYaw 2.6, lateralGrip 6, effective caster friction 0.38, stability ratio 0.45, impactEject dv 2.6, ejectAngle 55
Chair + rider footprint 0.74 x 0.74 m, height 1.65 m (collider bounds)

Straight, push held: 1 m/s at 0.6 s; 2 m/s at 1.1 s; 3 m/s at 2.4 s; 4 m/s at 3.2 s; 5 m/s at never; 5.5 m/s at never; cruise (11-16 s) 4.49 m/s, peak 4.77, distance in 16 s 64 m.
Coast from 4.3 m/s: half speed after 2.3 s, stopped after 8.9 s and 13.2 m.
Brake from 4.4 m/s: 0.62 s, 1.4 m.

Steady turn (steer held, push held to keep speed):

| entry m/s | steer | settled m/s | yaw rad/s | radius m | slip m/s | max tilt deg | ejected |
|---|---|---|---|---|---|---|---|
| 2 | 0.5 | 2.3 | 0.92 | 2.5 | 0.5 | 1 | no |
| 2 | 1 | 1.4 | 2.05 | 0.7 | 0.8 | 1 | no |
| 3 | 0.5 | 2.9 | 1.21 | 2.4 | 1.2 | 1 | no |
| 3 | 1 | 1.4 | 1.88 | 0.7 | 0.7 | 1 | no |
| 4 | 0.5 | 2.7 | 1.15 | 2.3 | 1.2 | 1 | no |
| 4 | 1 | 1.4 | 1.85 | 0.7 | 0.7 | 1 | no |
| 5 | 0.5 | 2.5 | 1.12 | 2.3 | 1.1 | 1 | no |
| 5 | 1 | 1.3 | 1.95 | 0.7 | 0.6 | 1 | no |
| 6 | 0.5 | 2.5 | 1.12 | 2.3 | 1.1 | 1 | no |
| 6 | 1 | 1.3 | 1.95 | 0.7 | 0.6 | 1 | no |

Hairpin from 5 m/s with braking: 180 deg in 1.4 s, lateral width used 1.6 m, exit 1.0 m/s, ejected False

Drop off a ledge at 4 m/s (flat ground below):

| drop m | landed | ejected | peak tilt | impact dv |
|---|---|---|---|---|
| 0.1 | yes | no | 7 | 0.7 |
| 0.2 | yes | no | 11 | 0.9 |
| 0.3 | yes | no | 14 | 1.4 |
| 0.5 | yes | no | 18 | 2.0 |
| 0.75 | yes | impact | 22 | 2.6 |
| 1 | yes | impact | 25 | 3.2 |
| 1.5 | yes | impact | 29 | 4.2 |
| 2 | yes | impact | 33 | 4.3 |
| 3 | yes | impact | 38 | 5.7 |

Square ledge (step UP) straight on:

| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |
|---|---|---|---|---|---|---|
| 5 | 2 | no | 2.3 | 1 | no | 0.0 |
| 5 | 5 | no | 1.3 | 92 | tilt | 2.1 |
| 10 | 2 | no | 2.4 | 1 | no | 0.0 |
| 10 | 5 | no | 1.3 | 93 | tilt | 1.8 |
| 15 | 2 | no | 2.3 | 1 | no | 0.0 |
| 15 | 5 | no | 1.2 | 94 | tilt | 2.4 |
| 20 | 2 | no | 2.4 | 1 | no | 0.0 |
| 20 | 5 | no | 4.4 | 1 | impact | 3.1 |
| 30 | 2 | no | 2.3 | 1 | no | 0.0 |
| 30 | 5 | no | 1.5 | 91 | tilt | 1.9 |
| 50 | 2 | no | 2.4 | 1 | no | 0.0 |
| 50 | 5 | no | 4.4 | 1 | impact | 4.4 |
| 80 | 2 | no | 2.3 | 1 | no | 0.0 |
| 80 | 5 | no | 4.4 | 1 | impact | 4.3 |
| 120 | 2 | no | 2.3 | 1 | no | 0.0 |
| 120 | 5 | no | 4.4 | 1 | impact | 4.9 |

## H02 Gaming Chair

mass 98, caster radius 0.35, comHeight 0.62, softSpeed 6.8, pushImpulse 76 every 0.42 s, maxYaw 2, lateralGrip 4.5, effective caster friction 0.33, stability ratio 0.39, impactEject dv 2.6, ejectAngle 55
Chair + rider footprint 0.78 x 0.78 m, height 1.67 m (collider bounds)

Straight, push held: 1 m/s at 0.6 s; 2 m/s at 1.0 s; 3 m/s at 1.9 s; 4 m/s at 2.7 s; 5 m/s at 4.4 s; 5.5 m/s at never; cruise (11-16 s) 5.18 m/s, peak 5.44, distance in 16 s 73 m.
Coast from 5.4 m/s: half speed after 3.0 s, stopped after 12.6 s and 22.1 m.
Brake from 5.2 m/s: 0.74 s, 1.9 m.

Steady turn (steer held, push held to keep speed):

| entry m/s | steer | settled m/s | yaw rad/s | radius m | slip m/s | max tilt deg | ejected |
|---|---|---|---|---|---|---|---|
| 2 | 0.5 | 2.4 | 0.63 | 3.8 | 0.3 | 1 | no |
| 2 | 1 | 1.8 | 1.63 | 1.1 | 1.0 | 1 | no |
| 3 | 0.5 | 3.3 | 0.93 | 3.5 | 0.9 | 1 | no |
| 3 | 1 | 1.7 | 1.56 | 1.1 | 0.8 | 1 | no |
| 4 | 0.5 | 3.4 | 1.13 | 3.0 | 1.7 | 1 | no |
| 4 | 1 | 1.6 | 1.52 | 1.1 | 0.7 | 1 | no |
| 5 | 0.5 | 3.4 | 1.12 | 3.1 | 2.0 | 1 | no |
| 5 | 1 | 1.4 | 1.46 | 1.0 | 0.5 | 1 | no |
| 6 | 0.5 | 3.4 | 1.13 | 3.0 | 2.0 | 1 | no |
| 6 | 1 | 1.4 | 1.29 | 1.1 | 0.4 | 1 | no |

Hairpin from 5 m/s with braking: 180 deg in 1.8 s, lateral width used 2.2 m, exit 1.9 m/s, ejected False

Drop off a ledge at 4 m/s (flat ground below):

| drop m | landed | ejected | peak tilt | impact dv |
|---|---|---|---|---|
| 0.1 | yes | no | 9 | 0.7 |
| 0.2 | yes | no | 12 | 1.0 |
| 0.3 | yes | no | 16 | 1.6 |
| 0.5 | yes | no | 46 | 2.3 |
| 0.75 | yes | impact | 26 | 2.7 |
| 1 | yes | impact | 31 | 2.8 |
| 1.5 | yes | impact | 35 | 3.0 |
| 2 | yes | impact | 42 | 2.8 |
| 3 | yes | impact | 47 | 4.8 |

Square ledge (step UP) straight on:

| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |
|---|---|---|---|---|---|---|
| 5 | 2 | no | 2.4 | 1 | no | 0.0 |
| 5 | 5 | yes | 4.7 | 1 | no | 2.5 |
| 10 | 2 | no | 2.4 | 1 | no | 0.0 |
| 10 | 5 | yes | 4.7 | 1 | no | 2.5 |
| 15 | 2 | no | 2.4 | 1 | no | 0.0 |
| 15 | 5 | no | 5.2 | 1 | impact | 4.0 |
| 20 | 2 | no | 2.4 | 1 | no | 0.0 |
| 20 | 5 | no | 5.2 | 1 | impact | 4.5 |
| 30 | 2 | no | 2.4 | 1 | no | 0.0 |
| 30 | 5 | no | 5.2 | 1 | impact | 5.1 |
| 50 | 2 | no | 2.4 | 1 | no | 0.0 |
| 50 | 5 | no | 5.2 | 1 | impact | 5.1 |
| 80 | 2 | no | 2.4 | 1 | no | 0.0 |
| 80 | 5 | no | 5.2 | 1 | impact | 5.1 |
| 120 | 2 | no | 2.4 | 1 | no | 0.0 |
| 120 | 5 | no | 5.2 | 1 | impact | 5.8 |

## H03 Cushioned Recliner

mass 140, caster radius 0.5, comHeight 0.5, softSpeed 6, pushImpulse 118 every 0.46 s, maxYaw 1.9, lateralGrip 7, effective caster friction 0.49, stability ratio 0.57, impactEject dv 3.4, ejectAngle 58
Chair + rider footprint 1.08 x 1.08 m, height 1.65 m (collider bounds)

Straight, push held: 1 m/s at 0.6 s; 2 m/s at 1.1 s; 3 m/s at 2.1 s; 4 m/s at 3.0 s; 5 m/s at never; 5.5 m/s at never; cruise (11-16 s) 4.56 m/s, peak 4.85, distance in 16 s 65 m.
Coast from 4.5 m/s: half speed after 2.6 s, stopped after 10.0 s and 15.3 m.
Brake from 4.4 m/s: 0.64 s, 1.4 m.

Steady turn (steer held, push held to keep speed):

| entry m/s | steer | settled m/s | yaw rad/s | radius m | slip m/s | max tilt deg | ejected |
|---|---|---|---|---|---|---|---|
| 2 | 0.5 | 2.4 | 0.40 | 6.0 | 0.1 | 0 | no |
| 2 | 1 | 2.4 | 0.84 | 2.8 | 0.3 | 1 | no |
| 3 | 0.5 | 3.4 | 0.51 | 6.7 | 0.3 | 1 | no |
| 3 | 1 | 2.8 | 1.32 | 2.2 | 0.8 | 1 | no |
| 4 | 0.5 | 4.3 | 0.57 | 7.6 | 0.4 | 1 | no |
| 4 | 1 | 2.6 | 1.07 | 2.4 | 0.6 | 1 | no |
| 5 | 0.5 | 4.5 | 0.53 | 8.5 | 0.3 | 0 | no |
| 5 | 1 | 2.3 | 1.05 | 2.2 | 0.6 | 1 | no |
| 6 | 0.5 | 4.5 | 0.53 | 8.4 | 0.3 | 0 | no |
| 6 | 1 | 2.3 | 1.04 | 2.2 | 0.6 | 1 | no |

Hairpin from 5 m/s with braking: 180 deg in 3.5 s, lateral width used 5.9 m, exit 2.8 m/s, ejected False

Drop off a ledge at 4 m/s (flat ground below):

| drop m | landed | ejected | peak tilt | impact dv |
|---|---|---|---|---|
| 0.1 | yes | no | 9 | 0.2 |
| 0.2 | yes | no | 17 | 0.6 |
| 0.3 | yes | no | 21 | 0.5 |
| 0.5 | yes | no | 28 | 0.6 |
| 0.75 | yes | impact | 35 | 4.1 |
| 1 | yes | impact | 37 | 4.7 |
| 1.5 | yes | impact | 45 | 6.4 |
| 2 | yes | impact | 50 | 7.0 |
| 3 | yes | impact | 66 | 7.7 |

Square ledge (step UP) straight on:

| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |
|---|---|---|---|---|---|---|
| 5 | 2 | no | 2.4 | 0 | no | 0.0 |
| 5 | 5 | yes | 4.7 | 10 | no | 0.9 |
| 10 | 2 | no | 2.4 | 0 | no | 0.0 |
| 10 | 5 | yes | 3.9 | 18 | no | 1.6 |
| 15 | 2 | no | 2.4 | 0 | no | 0.0 |
| 15 | 5 | yes | 3.1 | 18 | no | 2.9 |
| 20 | 2 | no | 2.4 | 0 | no | 0.0 |
| 20 | 5 | no | 4.8 | 2 | impact | 3.8 |
| 30 | 2 | no | 2.4 | 0 | no | 0.0 |
| 30 | 5 | no | 4.4 | 0 | impact | 3.7 |
| 50 | 2 | no | 2.4 | 0 | no | 0.0 |
| 50 | 5 | no | 4.4 | 0 | impact | 3.7 |
| 80 | 2 | no | 2.4 | 0 | no | 0.0 |
| 80 | 5 | no | 4.4 | 0 | impact | 4.4 |
| 120 | 2 | no | 2.4 | 0 | no | 0.0 |
| 120 | 5 | no | 4.5 | 0 | impact | 5.0 |

## H04 Wooden Bar Stool

mass 80, caster radius 0.35, comHeight 0.62, softSpeed 6.3, pushImpulse 64 every 0.38 s, maxYaw 3.4, lateralGrip 6, effective caster friction 0.34, stability ratio 0.40, impactEject dv 2.2, ejectAngle 52
Chair + rider footprint 0.78 x 0.78 m, height 2.11 m (collider bounds)

Straight, push held: 1 m/s at 0.6 s; 2 m/s at 0.9 s; 3 m/s at 1.7 s; 4 m/s at 2.5 s; 5 m/s at 4.0 s; 5.5 m/s at never; cruise (11-16 s) 4.87 m/s, peak 5.11, distance in 16 s 70 m.
Coast from 4.9 m/s: half speed after 2.6 s, stopped after 10.3 s and 16.9 m.
Brake from 5.1 m/s: 0.72 s, 1.8 m.

Steady turn (steer held, push held to keep speed):

| entry m/s | steer | settled m/s | yaw rad/s | radius m | slip m/s | max tilt deg | ejected |
|---|---|---|---|---|---|---|---|
| 2 | 0.5 | 2.3 | 1.54 | 1.5 | 1.1 | 1 | no |
| 2 | 1 | 1.1 | 2.62 | 0.4 | 0.7 | 1 | no |
| 3 | 0.5 | 2.1 | 1.44 | 1.5 | 0.9 | 1 | no |
| 3 | 1 | 1.1 | 2.62 | 0.4 | 0.8 | 1 | no |
| 4 | 0.5 | 1.9 | 1.37 | 1.4 | 0.8 | 1 | no |
| 4 | 1 | 1.1 | 2.60 | 0.4 | 0.7 | 1 | no |
| 5 | 0.5 | 1.8 | 1.33 | 1.4 | 0.7 | 1 | no |
| 5 | 1 | 1.1 | 2.60 | 0.4 | 0.7 | 1 | no |
| 6 | 0.5 | 1.9 | 1.33 | 1.4 | 0.7 | 1 | no |
| 6 | 1 | 1.1 | 2.59 | 0.4 | 0.7 | 1 | no |

Hairpin from 5 m/s with braking: 180 deg in 1.0 s, lateral width used 1.0 m, exit 1.6 m/s, ejected False

Drop off a ledge at 4 m/s (flat ground below):

| drop m | landed | ejected | peak tilt | impact dv |
|---|---|---|---|---|
| 0.1 | yes | no | 11 | 0.3 |
| 0.2 | yes | no | 17 | 0.6 |
| 0.3 | yes | no | 25 | 0.7 |
| 0.5 | yes | no | 97 | 1.7 |
| 0.75 | yes | no | 98 | 2.0 |
| 1 | yes | impact | 41 | 2.3 |
| 1.5 | yes | impact | 45 | 3.0 |
| 2 | yes | impact | 53 | 3.5 |
| 3 | yes | no | 58 | 0.0 |

Square ledge (step UP) straight on:

| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |
|---|---|---|---|---|---|---|
| 5 | 2 | no | 2.2 | 0 | no | 0.0 |
| 5 | 5 | no | 4.7 | 0 | impact | 3.7 |
| 10 | 2 | no | 2.2 | 0 | no | 0.0 |
| 10 | 5 | no | 2.6 | 96 | tilt | 1.5 |
| 15 | 2 | no | 2.2 | 0 | no | 0.0 |
| 15 | 5 | no | 4.7 | 0 | impact | 3.6 |
| 20 | 2 | no | 2.2 | 0 | no | 0.0 |
| 20 | 5 | no | 4.7 | 0 | impact | 3.6 |
| 30 | 2 | no | 2.2 | 0 | no | 0.0 |
| 30 | 5 | no | 2.0 | 95 | tilt | 1.2 |
| 50 | 2 | no | 2.2 | 0 | no | 0.0 |
| 50 | 5 | no | 4.7 | 0 | impact | 4.6 |
| 80 | 2 | no | 2.2 | 0 | no | 0.0 |
| 80 | 5 | no | 4.7 | 0 | impact | 4.7 |
| 120 | 2 | no | 2.2 | 0 | no | 0.0 |
| 120 | 5 | no | 4.7 | 0 | impact | 5.2 |

## Geometry tests, H01


Slopes with 6 m transition radius, 24 m incline:

| deg | standing start: height reached m (of total) | 5 m/s run-up: height reached, min m/s | downhill coast: exit m/s, peak tilt, ejected |
|---|---|---|---|
| 3 | 1.2 / 1.3 | 0.1 / 1.3, 4.2 | peak 2.8 m/s, tilt 3, ok |
| 5 | 2.0 / 2.1 | 2.0 / 2.1, 3.0 | peak 2.8 m/s, tilt 5, ok |
| 8 | 3.1 / 3.5 | 0.4 / 3.5, 3.1 EJECT tilt | peak 4.2 m/s, tilt 8, ok |
| 10 | 1.8 / 4.3 | 0.4 / 4.3, 3.0 EJECT tilt | peak 5.0 m/s, tilt 10, ok |
| 12 | 1.2 / 5.3 | 0.4 / 5.3, 3.1 EJECT tilt | peak 5.8 m/s, tilt 12, ok |
| 15 | 0.5 / 6.6 | 0.4 / 6.6, 2.3 EJECT tilt | peak 6.3 m/s, tilt 25, ok |
| 18 | 0.5 / 8.0 | 1.5 / 8.0, 0.0 | peak 7.1 m/s, tilt 26, EJECT impact |
| 22 | 0.5 / 9.9 | 1.4 / 9.9, 0.0 | peak 7.9 m/s, tilt 126, EJECT impact |
| 26 | 0.5 / 11.7 | 1.3 / 11.7, 0.0 | peak 8.7 m/s, tilt 44, EJECT impact |
| 32 | 0.5 / 14.5 | 1.3 / 14.5, 0.0 | peak 9.7 m/s, tilt 95, EJECT tilt |

Sharp kinks (no rounding) at 5.5 m/s. Up = floor bends up (concave), then a level top after a crest (convex):

| kink deg | up: crossed, peak tilt, ejected | crest: air s, landing dv, ejected |
|---|---|---|
| 3 | yes, tilt 3 | air 0.00, dv 0.0, tilt 2 |
| 6 | no EJECT tilt | air 0.00, dv 0.7, tilt 94, EJECT tilt |
| 10 | yes, tilt 10 | air 0.00, dv 0.0, tilt 3 |
| 15 | no EJECT tilt | air 0.00, dv 1.9, tilt 98, EJECT tilt |
| 20 | no EJECT tilt | air 0.00, dv 0.8, tilt 105, EJECT tilt |
| 25 | no | air 0.00, dv 0.2, tilt 25 |

Cross-slope (driving straight along a tilted plane, 3 m/s and 5 m/s):

| roll deg | 3 m/s: drift m over 20 m, tilt | 5 m/s: drift, tilt | parked 3 s: slid m |
|---|---|---|---|
| 3 | 3.6, tilt 4 | 4.8, tilt 4 | 0.11 |
| 6 | 2.3, tilt 7 | 5.7, tilt 7 | 0.27 |
| 10 | -0.7, tilt 11 | -2.8, tilt 16 | 0.30 |
| 15 | -4.1, tilt 16 | -1.6, tilt 16 | 0.31 |
| 20 | -7.0, tilt 29 | -5.9, tilt 21 | 0.33 |
| 25 | -8.8, tilt 29 EJECT fell | -8.0, tilt 27 | 0.38 |

Corridor width with a bot driving (12 m long, 1.2 m high walls, 3 tries, entry from 8 m before the mouth, offset 0.4 m):

| width m | through (of 3) | mean s | wall scrapes |
|---|---|---|---|
| 0.8 | 0 | - | 0 |
| 1 | 0 | - | 0 |
| 1.2 | 0 | - | 0 |
| 1.4 | 0 | - | 0 |
| 1.7 | 0 | - | 0 |
| 2 | 0 | - | 0 |
| 2.5 | 0 | - | 0 |
| 3 | 0 | - | 0 |

Moving ground (needs MovingSurface):

Belt 1 m/s: parked chair carried at 0.29 m/s; pushing against it nets 2.5 m/s over 5 s; ejected False
Belt 2 m/s: parked chair carried at 0.58 m/s; pushing against it nets 1.9 m/s over 5 s; ejected False
Belt 4 m/s: parked chair carried at 1.16 m/s; pushing against it nets 0.5 m/s over 5 s; ejected False
Elevator 6 m in 8 s: chair height above deck 0.0 to 1.1 cm, peak tilt 6, impact dv 0.8, rolled onto landing False, ejected False
Elevator 6 m in 4 s: chair height above deck 0.0 to 1.1 cm, peak tilt 5, impact dv 0.6, rolled onto landing False, ejected False
Elevator 6 m in 2 s: chair height above deck 0.0 to 1.1 cm, peak tilt 17, impact dv 0.9, rolled onto landing False, ejected False
Elevator 6 m in 1.2 s: chair height above deck 0.0 to 181.7 cm, peak tilt 57, impact dv 10.2, rolled onto landing False, ejected True
Shuttle 12 m in 5 s: max drift from deck centre 0.89 m, tilt 1, ejected False
Shuttle 12 m in 2.5 s: max drift from deck centre 6.32 m, tilt 53, ejected True
Turntable 15 deg/s, parked 4 m from centre: radius drifted to 4.23 m in 6 s, tilt 0, ejected False
Turntable 30 deg/s, parked 4 m from centre: radius drifted to 5.36 m in 6 s, tilt 0, ejected False
Turntable 60 deg/s, parked 4 m from centre: radius drifted to 8.36 m in 6 s, tilt 87, ejected True

## Geometry tests, H04


Slopes with 6 m transition radius, 24 m incline:

| deg | standing start: height reached m (of total) | 5 m/s run-up: height reached, min m/s | downhill coast: exit m/s, peak tilt, ejected |
|---|---|---|---|
| 3 | 1.2 / 1.3 | 1.2 / 1.3, 4.2 | peak 2.8 m/s, tilt 3, ok |
| 5 | 2.0 / 2.1 | 2.0 / 2.1, 3.8 | peak 3.0 m/s, tilt 5, ok |
| 8 | 3.4 / 3.5 | 3.4 / 3.5, 2.6 | peak 4.5 m/s, tilt 8, ok |
| 10 | 4.2 / 4.3 | 4.3 / 4.3, 1.3 | peak 5.4 m/s, tilt 10, ok |
| 12 | 2.3 / 5.3 | 3.7 / 5.3, 0.1 | peak 6.1 m/s, tilt 12, ok |
| 15 | 0.9 / 6.6 | 2.5 / 6.6, 0.0 | peak 7.2 m/s, tilt 15, ok |
| 18 | 0.7 / 8.0 | 2.1 / 8.0, 0.0 | peak 8.2 m/s, tilt 18, ok |
| 22 | 0.6 / 9.9 | 1.8 / 9.9, 0.0 | peak 9.4 m/s, tilt 22, ok |
| 26 | 0.6 / 11.7 | 1.7 / 11.7, 0.0 | peak 10.4 m/s, tilt 26, ok |
| 32 | 0.6 / 14.5 | 1.2 / 14.5, 0.0 | peak 10.9 m/s, tilt 80, EJECT tilt |

Sharp kinks (no rounding) at 5.5 m/s. Up = floor bends up (concave), then a level top after a crest (convex):

| kink deg | up: crossed, peak tilt, ejected | crest: air s, landing dv, ejected |
|---|---|---|
| 3 | yes, tilt 3 | air 0.00, dv 0.0, tilt 1 |
| 6 | yes, tilt 9 EJECT impact | air 0.42, dv 5.1, tilt 46, EJECT impact |
| 10 | yes, tilt 11 | air 0.02, dv 0.2, tilt 9 |
| 15 | no | air 0.00, dv 0.0, tilt 15 |
| 20 | no | air 0.00, dv 0.2, tilt 20 |
| 25 | no EJECT tilt | air 0.00, dv 0.8, tilt 69, EJECT tilt |

Cross-slope (driving straight along a tilted plane, 3 m/s and 5 m/s):

| roll deg | 3 m/s: drift m over 20 m, tilt | 5 m/s: drift, tilt | parked 3 s: slid m |
|---|---|---|---|
| 3 | 0.4, tilt 3 | 0.6, tilt 3 | 0.12 |
| 6 | -1.0, tilt 6 | -0.3, tilt 6 | 0.24 |
| 10 | -2.8, tilt 14 | -3.0, tilt 10 | 0.28 |
| 15 | -3.4, tilt 26 | -5.0, tilt 16 | 0.28 |
| 20 | -1.8, tilt 93 EJECT tilt | -5.1, tilt 24 | 0.28 |
| 25 | -1.1, tilt 28 EJECT impact | -2.5, tilt 85 EJECT tilt | 0.43 |

Corridor width with a bot driving (12 m long, 1.2 m high walls, 3 tries, entry from 8 m before the mouth, offset 0.4 m):

| width m | through (of 3) | mean s | wall scrapes |
|---|---|---|---|
| 0.8 | 0 | - | 0 |
| 1 | 0 | - | 0 |
| 1.2 | 0 | - | 0 |
| 1.4 | 0 | - | 0 |
| 1.7 | 0 | - | 0 |
| 2 | 0 | - | 0 |
| 2.5 | 0 | - | 0 |
| 3 | 0 | - | 0 |

Moving ground (needs MovingSurface):

Belt 1 m/s: parked chair carried at 0.26 m/s; pushing against it nets 2.9 m/s over 5 s; ejected False
Belt 2 m/s: parked chair carried at 0.52 m/s; pushing against it nets 2.3 m/s over 5 s; ejected False
Belt 4 m/s: parked chair carried at 1.05 m/s; pushing against it nets 0.9 m/s over 5 s; ejected False
Elevator 6 m in 8 s: chair height above deck 0.0 to 1.1 cm, peak tilt 6, impact dv 0.7, rolled onto landing True, ejected False
Elevator 6 m in 4 s: chair height above deck 0.0 to 1.1 cm, peak tilt 5, impact dv 0.4, rolled onto landing True, ejected False
Elevator 6 m in 2 s: chair height above deck 0.0 to 1.1 cm, peak tilt 4, impact dv 1.0, rolled onto landing True, ejected False
Elevator 6 m in 1.2 s: chair height above deck 0.0 to 181.7 cm, peak tilt 7, impact dv 0.5, rolled onto landing True, ejected False
Shuttle 12 m in 5 s: max drift from deck centre 0.97 m, tilt 1, ejected False
Shuttle 12 m in 2.5 s: max drift from deck centre 6.56 m, tilt 66, ejected True
Turntable 15 deg/s, parked 4 m from centre: radius drifted to 4.28 m in 6 s, tilt 0, ejected False
Turntable 30 deg/s, parked 4 m from centre: radius drifted to 5.52 m in 6 s, tilt 0, ejected False
Turntable 60 deg/s, parked 4 m from centre: radius drifted to 8.61 m in 6 s, tilt 81, ejected True
