# Chair lab r2 (2026-11-09 01:40)

Driven through ChairCommand on a real ChairMotor, Physics step 0.01999999 s, rider C02, wheels W03.


## H01 Mesh Office Chair

mass 90, caster radius 0.33, comHeight 0.55, softSpeed 6, pushImpulse 70 every 0.42 s, maxYaw 2.6, lateralGrip 6, effective caster friction 0.38, stability ratio 0.45, impactEject dv 2.6, ejectAngle 55
Chair + rider footprint 0.74 x 0.74 m, height 1.65 m (collider bounds)


Square ledge (step UP) straight on:

| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |
|---|---|---|---|---|---|---|
| 5 | 2 | no | 1.7 | 5 | no | 1.4 |
| 5 | 5 | no | 2.1 | 94 | tilt | 2.3 |
| 10 | 2 | no | 1.2 | 1 | no | 1.9 |
| 10 | 5 | no | 4.7 | 1 | impact | 3.3 |
| 15 | 2 | no | 1.2 | 1 | no | 1.9 |
| 15 | 5 | no | 4.7 | 1 | impact | 3.3 |
| 20 | 2 | no | 1.2 | 1 | no | 1.9 |
| 20 | 5 | no | 4.7 | 1 | impact | 3.3 |
| 30 | 2 | no | 2.7 | 1 | impact | 2.6 |
| 30 | 5 | no | 4.7 | 1 | impact | 4.7 |
| 50 | 2 | no | 2.7 | 1 | impact | 2.6 |
| 50 | 5 | no | 4.7 | 1 | impact | 4.7 |
| 80 | 2 | no | 2.7 | 1 | impact | 2.6 |
| 80 | 5 | no | 4.7 | 1 | impact | 4.7 |
| 120 | 2 | no | 1.1 | 10 | no | 1.6 |
| 120 | 5 | no | 4.7 | 1 | impact | 5.2 |

## Geometry tests, H01


Probe ramp 8 deg R 6, per step from the transition: t, z, y, tilt, speed, grounded, hits, angular x (rad/s), impact

```
2.80 z 28.53 y 0.004 tilt 0.5 v 4.64 g 5 11111 wx -0.02 dv 0.0
2.82 z 28.62 y 0.004 tilt 0.5 v 4.61 g 5 11111 wx -0.02 dv 0.0
2.84 z 28.71 y 0.004 tilt 0.5 v 4.58 g 5 11111 wx -0.01 dv 0.0
2.86 z 28.80 y 0.004 tilt 0.5 v 4.55 g 5 11111 wx 0.00 dv 0.0
2.88 z 28.89 y 0.004 tilt 0.5 v 4.52 g 5 11111 wx 0.01 dv 0.0
2.90 z 28.98 y 0.004 tilt 0.5 v 4.50 g 5 11111 wx 0.02 dv 0.0
2.92 z 29.07 y 0.003 tilt 0.5 v 4.47 g 5 11111 wx 0.02 dv 0.0
2.94 z 29.16 y 0.003 tilt 0.5 v 4.44 g 5 11111 wx 0.02 dv 0.0
2.96 z 29.25 y 0.003 tilt 0.5 v 4.41 g 5 11111 wx 0.01 dv 0.0
2.98 z 29.33 y 0.003 tilt 0.5 v 4.39 g 5 11111 wx 0.00 dv 0.0
3.00 z 29.42 y 0.003 tilt 0.5 v 4.36 g 5 11111 wx 0.00 dv 0.0
3.02 z 29.51 y 0.003 tilt 0.5 v 4.33 g 5 11111 wx -0.01 dv 0.0
3.04 z 29.59 y 0.003 tilt 0.5 v 4.31 g 5 11111 wx -0.01 dv 0.0
3.06 z 29.68 y 0.003 tilt 0.5 v 4.28 g 5 11111 wx 0.00 dv 0.0
3.08 z 29.76 y 0.003 tilt 0.5 v 4.26 g 5 11111 wx 0.00 dv 0.0
3.10 z 29.86 y 0.003 tilt 0.4 v 4.23 g 5 11111 wx -0.02 dv 0.0
3.12 z 29.95 y 0.004 tilt 0.4 v 4.77 g 5 11111 wx -0.08 dv 0.0
3.14 z 30.05 y 0.007 tilt 0.2 v 4.74 g 5 11111 wx -0.18 dv 0.0
3.16 z 30.15 y 0.010 tilt 0.2 v 4.71 g 5 11111 wx -0.31 dv 0.0
3.18 z 30.25 y 0.014 tilt 0.9 v 4.67 g 5 11111 wx -0.43 dv 0.0
3.20 z 30.35 y 0.020 tilt 1.7 v 4.64 g 5 11111 wx -0.55 dv 0.0
3.22 z 30.45 y 0.026 tilt 2.6 v 4.59 g 3 10011 wx -0.66 dv 0.0
3.24 z 30.55 y 0.034 tilt 3.7 v 4.55 g 5 11111 wx -0.62 dv 0.0
3.26 z 30.65 y 0.043 tilt 4.7 v 4.50 g 4 10111 wx -0.60 dv 0.0
3.28 z 30.75 y 0.054 tilt 5.7 v 4.44 g 5 11111 wx -0.54 dv 0.0
3.30 z 30.84 y 0.065 tilt 6.6 v 4.38 g 5 11111 wx -0.44 dv 0.0
3.32 z 30.93 y 0.076 tilt 7.1 v 4.32 g 5 11111 wx -0.27 dv 0.0
3.34 z 31.01 y 0.087 tilt 7.4 v 4.26 g 5 11111 wx -0.13 dv 0.0
3.36 z 31.10 y 0.098 tilt 7.6 v 4.21 g 5 11111 wx -0.07 dv 0.0
3.38 z 31.18 y 0.109 tilt 7.7 v 4.15 g 5 11111 wx 0.01 dv 0.0
3.40 z 31.26 y 0.121 tilt 7.6 v 4.09 g 5 11111 wx 0.04 dv 0.0
3.42 z 31.34 y 0.132 tilt 7.6 v 4.04 g 5 11111 wx 0.03 dv 0.0
3.44 z 31.41 y 0.143 tilt 7.5 v 3.99 g 5 11111 wx 0.02 dv 0.0
3.46 z 31.49 y 0.154 tilt 7.5 v 3.94 g 5 11111 wx 0.00 dv 0.0
3.48 z 31.57 y 0.165 tilt 7.5 v 3.89 g 5 11111 wx 0.00 dv 0.0
3.50 z 31.64 y 0.176 tilt 7.5 v 3.84 g 5 11111 wx 0.00 dv 0.0
3.52 z 31.73 y 0.188 tilt 7.5 v 3.79 g 5 11111 wx 0.00 dv 0.0
3.54 z 31.82 y 0.200 tilt 7.5 v 4.44 g 5 11111 wx 0.00 dv 0.0
3.56 z 31.91 y 0.212 tilt 7.5 v 4.39 g 5 11111 wx 0.00 dv 0.0
3.58 z 31.99 y 0.224 tilt 7.5 v 4.34 g 5 11111 wx 0.03 dv 0.0
3.60 z 32.08 y 0.237 tilt 7.5 v 4.29 g 5 11111 wx 0.01 dv 0.0
3.62 z 32.16 y 0.249 tilt 7.5 v 4.24 g 5 11111 wx -0.01 dv 0.0
3.64 z 32.24 y 0.260 tilt 7.5 v 4.19 g 5 11111 wx -0.02 dv 0.0
3.66 z 32.32 y 0.272 tilt 7.5 v 4.14 g 5 11111 wx -0.02 dv 0.0
3.68 z 32.40 y 0.283 tilt 7.5 v 4.09 g 5 11111 wx -0.01 dv 0.0
3.70 z 32.48 y 0.294 tilt 7.6 v 4.04 g 5 11111 wx 0.00 dv 0.0
3.72 z 32.56 y 0.305 tilt 7.6 v 3.99 g 5 11111 wx 0.01 dv 0.0
3.74 z 32.64 y 0.316 tilt 7.6 v 3.94 g 5 11111 wx 0.01 dv 0.0
3.76 z 32.72 y 0.327 tilt 7.5 v 3.88 g 5 11111 wx 0.01 dv 0.0
3.78 z 32.79 y 0.337 tilt 7.5 v 3.83 g 5 11111 wx 0.01 dv 0.0
3.80 z 32.87 y 0.348 tilt 7.5 v 3.78 g 5 11111 wx 0.01 dv 0.0
3.82 z 32.94 y 0.358 tilt 7.5 v 3.73 g 5 11111 wx 0.01 dv 0.0
3.84 z 33.01 y 0.368 tilt 7.5 v 3.68 g 5 11111 wx 0.01 dv 0.0
3.86 z 33.08 y 0.378 tilt 7.5 v 3.63 g 5 11111 wx 0.00 dv 0.0
3.88 z 33.16 y 0.388 tilt 7.5 v 3.58 g 5 11111 wx -0.01 dv 0.0
3.90 z 33.23 y 0.398 tilt 7.5 v 3.54 g 5 11111 wx 0.00 dv 0.0
3.92 z 33.29 y 0.407 tilt 7.5 v 3.49 g 5 11111 wx 0.00 dv 0.0
3.94 z 33.38 y 0.419 tilt 7.5 v 3.44 g 5 11111 wx 0.00 dv 0.0
3.96 z 33.46 y 0.431 tilt 7.5 v 4.15 g 5 11111 wx -0.01 dv 0.0
3.98 z 33.54 y 0.442 tilt 7.5 v 4.11 g 5 11111 wx -0.01 dv 0.0
4.00 z 33.62 y 0.453 tilt 7.5 v 4.06 g 5 11111 wx -0.02 dv 0.0
4.02 z 33.70 y 0.465 tilt 7.5 v 4.01 g 5 11111 wx -0.02 dv 0.0
4.04 z 33.78 y 0.476 tilt 7.6 v 3.96 g 5 11111 wx 0.00 dv 0.0
4.06 z 33.86 y 0.487 tilt 7.6 v 3.91 g 5 11111 wx 0.02 dv 0.0
4.08 z 33.93 y 0.497 tilt 7.6 v 3.86 g 5 11111 wx 0.01 dv 0.0
4.10 z 34.01 y 0.508 tilt 7.5 v 3.81 g 5 11111 wx 0.00 dv 0.0
4.12 z 34.08 y 0.518 tilt 7.5 v 3.76 g 5 11111 wx 0.00 dv 0.0
4.14 z 34.15 y 0.529 tilt 7.5 v 3.71 g 5 11111 wx 0.00 dv 0.0
4.16 z 34.23 y 0.539 tilt 7.5 v 3.66 g 5 11111 wx -0.01 dv 0.0
4.18 z 34.30 y 0.549 tilt 7.5 v 3.61 g 5 11111 wx -0.01 dv 0.0
4.20 z 34.37 y 0.559 tilt 7.6 v 3.57 g 5 11111 wx -0.01 dv 0.0
4.22 z 34.44 y 0.568 tilt 7.6 v 3.52 g 5 11111 wx -0.01 dv 0.0
4.24 z 34.51 y 0.578 tilt 7.6 v 3.47 g 5 11111 wx 0.00 dv 0.0
4.26 z 34.57 y 0.587 tilt 7.6 v 3.42 g 5 11111 wx 0.00 dv 0.0
4.28 z 34.64 y 0.597 tilt 7.6 v 3.37 g 5 11111 wx 0.00 dv 0.0
4.30 z 34.71 y 0.606 tilt 7.6 v 3.33 g 5 11111 wx 0.00 dv 0.0
4.32 z 34.77 y 0.615 tilt 7.6 v 3.28 g 5 11111 wx 0.01 dv 0.0
4.34 z 34.83 y 0.624 tilt 7.6 v 3.23 g 5 11111 wx 0.00 dv 0.0
4.36 z 34.91 y 0.635 tilt 7.6 v 3.19 g 5 11111 wx 0.01 dv 0.0
4.38 z 34.99 y 0.645 tilt 7.6 v 3.91 g 5 11111 wx 0.00 dv 0.0
4.40 z 35.06 y 0.656 tilt 7.6 v 3.86 g 5 11111 wx 0.01 dv 0.0
4.42 z 35.14 y 0.667 tilt 7.6 v 3.82 g 5 11111 wx 0.02 dv 0.0
4.44 z 35.21 y 0.677 tilt 7.5 v 3.77 g 5 11111 wx 0.02 dv 0.0
4.46 z 35.29 y 0.688 tilt 7.5 v 3.71 g 5 11111 wx 0.00 dv 0.0
4.48 z 35.36 y 0.698 tilt 7.5 v 3.67 g 5 11111 wx -0.01 dv 0.0
4.50 z 35.43 y 0.708 tilt 7.5 v 3.62 g 5 11111 wx -0.01 dv 0.0
4.52 z 35.50 y 0.718 tilt 7.6 v 3.57 g 5 11111 wx -0.01 dv 0.0
4.54 z 35.57 y 0.728 tilt 7.6 v 3.52 g 5 11111 wx 0.00 dv 0.0
4.56 z 35.64 y 0.737 tilt 7.6 v 3.47 g 5 11111 wx 0.01 dv 0.0
4.58 z 35.71 y 0.747 tilt 7.6 v 3.42 g 5 11111 wx 0.01 dv 0.0
```
end state active True reason 

Probe ramp 12 deg R 6, per step from the transition: t, z, y, tilt, speed, grounded, hits, angular x (rad/s), impact

```
2.84 z 28.50 y 0.003 tilt 0.7 v 4.58 g 5 11111 wx 0.00 dv 0.0
2.86 z 28.59 y 0.003 tilt 0.7 v 4.55 g 5 11111 wx -0.01 dv 0.0
2.88 z 28.68 y 0.003 tilt 0.7 v 4.53 g 5 11111 wx -0.01 dv 0.0
2.90 z 28.77 y 0.003 tilt 0.7 v 4.50 g 5 11111 wx -0.01 dv 0.0
2.92 z 28.85 y 0.003 tilt 0.7 v 4.48 g 5 11111 wx -0.01 dv 0.0
2.94 z 28.94 y 0.003 tilt 0.7 v 4.45 g 5 11111 wx -0.01 dv 0.0
2.96 z 29.03 y 0.003 tilt 0.6 v 4.42 g 5 11111 wx 0.00 dv 0.0
2.98 z 29.11 y 0.003 tilt 0.6 v 4.40 g 5 11111 wx 0.00 dv 0.0
3.00 z 29.20 y 0.003 tilt 0.6 v 4.37 g 5 11111 wx 0.00 dv 0.0
3.02 z 29.28 y 0.003 tilt 0.6 v 4.34 g 5 11111 wx 0.00 dv 0.0
3.04 z 29.37 y 0.003 tilt 0.6 v 4.32 g 5 11111 wx 0.00 dv 0.0
3.06 z 29.45 y 0.003 tilt 0.5 v 4.29 g 5 11111 wx 0.00 dv 0.0
3.08 z 29.53 y 0.003 tilt 0.5 v 4.26 g 5 11111 wx 0.00 dv 0.0
3.10 z 29.63 y 0.003 tilt 0.5 v 4.24 g 5 11111 wx 0.00 dv 0.0
3.12 z 29.72 y 0.003 tilt 0.5 v 4.77 g 5 11111 wx -0.01 dv 0.0
3.14 z 29.81 y 0.003 tilt 0.4 v 4.75 g 5 11111 wx -0.01 dv 0.0
3.16 z 29.90 y 0.004 tilt 0.4 v 4.72 g 5 11111 wx -0.05 dv 0.0
3.18 z 30.00 y 0.005 tilt 0.4 v 4.69 g 5 11111 wx -0.11 dv 0.0
3.20 z 30.09 y 0.010 tilt 0.5 v 4.66 g 5 11111 wx -0.43 dv 0.0
3.22 z 30.19 y 0.013 tilt 1.0 v 4.63 g 3 10110 wx -0.66 dv 0.0
3.24 z 30.29 y 0.017 tilt 1.8 v 4.60 g 3 10110 wx -0.74 dv 0.0
3.26 z 30.39 y 0.023 tilt 2.7 v 4.57 g 3 10110 wx -0.85 dv 0.0
3.28 z 30.49 y 0.029 tilt 3.7 v 4.53 g 3 10110 wx -0.95 dv 0.0
3.30 z 30.57 y 0.042 tilt 4.8 v 4.49 g 3 10110 wx 0.28 dv 0.0
3.32 z 30.65 y 0.055 tilt 4.4 v 4.29 g 1 10000 wx -0.05 dv 0.0
3.34 z 30.74 y 0.067 tilt 4.5 v 4.26 g 1 10000 wx -0.38 dv 0.0
3.36 z 30.83 y 0.079 tilt 5.2 v 4.23 g 1 10000 wx -0.70 dv 0.0
3.38 z 30.92 y 0.091 tilt 6.2 v 4.19 g 2 10001 wx -0.89 dv 0.0
3.40 z 31.01 y 0.104 tilt 7.3 v 4.14 g 2 10001 wx -1.03 dv 0.0
3.42 z 31.10 y 0.116 tilt 8.5 v 4.08 g 2 10001 wx -1.12 dv 0.0
3.44 z 31.19 y 0.128 tilt 9.6 v 4.03 g 3 10011 wx -1.04 dv 0.0
3.46 z 31.27 y 0.141 tilt 10.7 v 3.98 g 3 10011 wx -0.65 dv 0.0
3.48 z 31.35 y 0.154 tilt 11.4 v 3.91 g 3 10011 wx -0.45 dv 0.0
3.50 z 31.43 y 0.168 tilt 12.1 v 3.85 g 3 10011 wx -0.15 dv 0.0
3.52 z 31.52 y 0.185 tilt 12.5 v 3.79 g 2 10010 wx -0.23 dv 0.0
3.54 z 31.61 y 0.202 tilt 13.3 v 4.45 g 2 10010 wx -0.40 dv 0.0
3.56 z 31.71 y 0.230 tilt 14.4 v 4.41 g 2 10010 wx -1.25 dv 0.0
3.58 z 31.80 y 0.254 tilt 16.2 v 4.16 g 1 00010 wx -1.25 dv 0.0
3.60 z 31.89 y 0.277 tilt 18.0 v 4.15 g 1 00010 wx -0.99 dv 0.0
3.62 z 31.98 y 0.297 tilt 19.6 v 4.12 g 1 00010 wx -0.75 dv 0.0
3.64 z 32.07 y 0.314 tilt 20.9 v 4.09 g 1 00010 wx -0.55 dv 0.0
3.66 z 32.15 y 0.330 tilt 22.1 v 4.07 g 1 00010 wx -0.34 dv 0.0
3.68 z 32.23 y 0.343 tilt 23.1 v 4.04 g 1 00010 wx -0.15 dv 0.0
3.70 z 32.30 y 0.353 tilt 24.1 v 4.01 g 1 00010 wx 0.03 dv 0.0
3.72 z 32.38 y 0.362 tilt 25.0 v 3.99 g 1 00010 wx 0.20 dv 0.0
3.74 z 32.45 y 0.369 tilt 25.9 v 3.96 g 1 00010 wx 0.37 dv 0.0
3.76 z 32.52 y 0.374 tilt 26.8 v 3.94 g 1 00010 wx 0.51 dv 0.0
3.78 z 32.58 y 0.377 tilt 27.9 v 3.92 g 1 00010 wx 0.66 dv 0.0
3.80 z 32.64 y 0.378 tilt 29.0 v 3.89 g 1 00010 wx 0.77 dv 0.0
3.82 z 32.71 y 0.377 tilt 30.3 v 3.87 g 1 00010 wx 0.90 dv 0.0
3.84 z 32.76 y 0.376 tilt 31.8 v 3.86 g 1 00010 wx 1.01 dv 0.0
3.86 z 32.82 y 0.373 tilt 33.5 v 3.84 g 1 00010 wx 1.10 dv 0.0
3.88 z 32.88 y 0.370 tilt 35.5 v 3.82 g 1 00010 wx 1.19 dv 0.0
3.90 z 32.93 y 0.365 tilt 37.7 v 3.81 g 1 00010 wx 1.27 dv 0.0
3.92 z 32.98 y 0.359 tilt 40.1 v 3.79 g 1 00010 wx 1.30 dv 0.0
3.94 z 33.04 y 0.351 tilt 42.8 v 3.78 g 0 00000 wx 1.28 dv 0.0
3.96 z 33.09 y 0.340 tilt 45.5 v 3.77 g 0 00000 wx 1.26 dv 0.0
3.98 z 33.15 y 0.327 tilt 48.3 v 3.77 g 0 00000 wx 1.24 dv 0.0
4.00 z 33.20 y 0.319 tilt 51.1 v 3.77 g 1 00001 wx 0.98 dv 0.0
4.02 z 33.25 y 0.309 tilt 54.7 v 3.73 g 0 00000 wx 0.97 dv 0.0
4.04 z 33.29 y 0.335 tilt 58.3 v 3.73 g 0 00000 wx -0.37 dv 1.8
4.06 z 33.33 y 0.360 tilt 62.5 v 3.22 g 0 00000 wx -0.36 dv 1.8
4.08 z 33.37 y 0.381 tilt 66.6 v 3.22 g 0 00000 wx -0.36 dv 1.8
4.10 z 33.41 y 0.399 tilt 70.5 v 3.21 g 0 00000 wx -0.35 dv 1.8
4.12 z 33.45 y 0.412 tilt 74.4 v 3.21 g 0 00000 wx -0.34 dv 1.8
4.14 z 33.49 y 0.421 tilt 78.2 v 3.21 g 0 00000 wx -0.34 dv 1.8
4.16 z 33.52 y 0.425 tilt 81.9 v 3.20 g 0 00000 wx -0.33 dv 1.8
4.18 z 33.56 y 0.425 tilt 85.5 v 3.20 g 0 00000 wx -0.33 dv 1.8
4.20 z 33.60 y 0.420 tilt 89.0 v 3.20 g 0 00000 wx -0.32 dv 1.8
4.22 z 33.65 y 0.384 tilt 92.4 v 3.19 g 0 00000 wx -2.22 dv 1.8
4.24 z 33.69 y 0.387 tilt 90.2 v 2.79 g 0 00000 wx 0.98 dv 1.8
4.26 z 33.74 y 0.382 tilt 91.0 v 2.58 g 0 00000 wx -0.30 dv 1.8
4.28 z 33.78 y 0.377 tilt 90.8 v 2.49 g 0 00000 wx -0.64 dv 1.8
4.30 z 33.82 y 0.374 tilt 90.8 v 2.46 g 0 00000 wx -0.46 dv 1.8
4.32 z 33.86 y 0.373 tilt 90.8 v 2.38 g 0 00000 wx -0.10 dv 1.8
4.34 z 33.90 y 0.373 tilt 90.8 v 2.28 g 0 00000 wx -0.04 dv 1.8
```
end state active False reason tilt

Corridor width with a bot driving (12 m long, 1.2 m high walls, 3 tries, entry from 8 m before the mouth, offset 0.4 m):

| width m | through (of 3) | mean s | wall scrapes |
|---|---|---|---|
| 0.8 | 2 | 7.9 | 1 |
| 1 | 2 | 7.9 | 1 |
| 1.2 | 3 | 9.1 | 2 |
| 1.4 | 3 | 9.0 | 2 |
| 1.7 | 3 | 7.9 | 0 |
| 2 | 3 | 7.8 | 0 |
| 2.5 | 3 | 7.8 | 0 |
| 3 | 3 | 7.8 | 0 |

Moving ground (needs MovingSurface):

Belt 1 m/s: parked chair carried at 0.29 m/s; pushing against it nets 2.4 m/s over 5 s; ejected False
Belt 2 m/s: parked chair carried at 0.58 m/s; pushing against it nets 1.9 m/s over 5 s; ejected False
Belt 4 m/s: parked chair carried at 1.16 m/s; pushing against it nets 0.5 m/s over 5 s; ejected False
Elevator 6 m in 8 s: chair height above deck 0.0 to 1.1 cm, peak tilt 2, impact dv 0.4, rolled onto landing True, ejected False
Elevator 6 m in 4 s: chair height above deck 0.0 to 1.1 cm, peak tilt 5, impact dv 0.8, rolled onto landing False, ejected False
Elevator 6 m in 2 s: chair height above deck 0.0 to 1.1 cm, peak tilt 5, impact dv 0.8, rolled onto landing False, ejected False
Elevator 6 m in 1.2 s: chair height above deck 0.0 to 181.7 cm, peak tilt 5, impact dv 0.8, rolled onto landing False, ejected False
Shuttle 12 m in 5 s: max drift from deck centre 2.64 m, tilt 1, ejected False
Shuttle 12 m in 2.5 s: max drift from deck centre 10.63 m, tilt 1, ejected False
Turntable 15 deg/s, parked 4 m from centre: radius drifted to 4.00 m in 6 s, tilt 0, ejected False
Turntable 30 deg/s, parked 4 m from centre: radius drifted to 4.00 m in 6 s, tilt 0, ejected False
Turntable 60 deg/s, parked 4 m from centre: radius drifted to 4.00 m in 6 s, tilt 0, ejected False
