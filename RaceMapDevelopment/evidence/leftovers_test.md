# Forgotten Leftovers test (2026-11-29 07:43)

Solo race, real human seat, touches simulated through the HUD widgets (ExecuteEvents). Time scale 1. Finished: all steps ran, 80.3 s real time.

| check | result | measured values |
|---|---|---|
| 1 Pickup in pool | PASS | LeftoversPickupPoints().Count = 2, first at (30.5, 0, -6) (lunchboxEveryNthRow 2) |
| 2 Collection + HUD | PASS | held = Leftovers 0.016 s after the teleport (held before: None); HUD: iconLeftovers.active = True, itemLabel.text = 'LEFTOVERS', itemBtn.active = True |
| 3 One-use activation + simultaneous steering | PASS | steer before press 1.00; held after press = None; State Eating at +0.013 s, Boosting at +0.321 s; min command.steer 0.5 s after press 1.00, 0.3 s after ITEM released 1.00 (need > 0.3) |
| 4 Exact duration (natural end) | FAIL | no natural end in 3 attempts: attempt 1 ended 'wipeout' after 416 fixed steps (Elapsed 8.320000 s); attempt 2 ended 'wipeout' after 444 fixed steps (Elapsed 8.880013 s); attempt 3 ended 'wipeout' after 443 fixed steps (Elapsed 8.860012 s) |
| 5 Boost effect | PASS | peak gasSpeedMultiplier 1.3500 (expected 1.35 +/- 0.01; data maxSpeedBonus 0.35), peak gasDriveAccel 3.4000 (expected cfg.driveAccel 3.4); max speed 8.45 m/s vs def.softSpeed 6.80 (x1.24, boosted soft top 9.18); 2500 frames sampled while Boosting |
| 6 No stacking | PASS | second Give ok; after the press: held = Leftovers, BoostsStarted 4 -> 4, Remaining 8.280 -> 7.960 s (0.320 s used in 0.3 s real), Generation 8 -> 8, State Boosting, peak gasSpeedMultiplier 1.3500 (limit 1.35) |
| 7 Braking during boost | PASS | speed 5.23 m/s at the start of the 1 s hold, 0.00 at the end (drop 5.23, need >= 1), min 0.00; command.brake true in 87/89 frames; boost kept Boosting through the hold. Gas drive is gated on !brake in ChairMotor; from outside it is inferred from the speed falling. |
| 8 Pause / resume | PASS | timeScale after TogglePause 0; Remaining 9.74000 before, 9.74000 / 9.74000 paused (+0.1 s / +1.6 s); audio isPlaying while paused False, time 0.2773 -> 0.2773; puffs ps.time 0.2864 -> 0.2864, particles 4 -> 4; HUD gas bar shown, seconds '10' -> '10'; resumed: Remaining 9.72000 decreasing, audio isPlaying True, within 0.021 s |
| 9a Cancel: wipeout | PASS | LastEndReason 'wipeout'; at +0.3 s: State Idle, motor gas x1 accel 0, audio isPlaying False, puffs 0 particles, emitting False, HUD gas bar hidden, visual scale (1.0000, 1.0000, 1.0000) vs (1.0000, 1.0000, 1.0000) before use; at +1.8 s: State Idle, Generation 13 -> 13; LeftoversBoost errors in the console during the case: 0 |
| 9b Cancel: manual reset | PASS | LastEndReason 'reset'; at +0.3 s: State Idle, motor gas x1 accel 0, audio isPlaying False, puffs 0 particles, emitting False, HUD gas bar hidden, visual scale (1.0000, 1.0000, 1.0000) vs (1.0000, 1.0000, 1.0000) before use; at +1.8 s: State Idle, Generation 15 -> 15; LeftoversBoost errors in the console during the case: 0 |
| 9c Cancel: race completion | PASS | LastEndReason 'finished'; at +0.3 s: State Idle, motor gas x1 accel 0, audio isPlaying False, puffs 0 particles, emitting False, HUD gas bar hidden, visual scale (1.0000, 1.0000, 1.0000) vs (1.0000, 1.0000, 1.0000) before use; at +1.8 s: State Idle, Generation 17 -> 17; LeftoversBoost errors in the console during the case: 0 |
| 9d Cancel: restart | PASS | LastEndReason 'teardown'; at +0.3 s: State destroyed, motor gone, audio destroyed, puffs destroyed, HUD gas bar hidden, visual gone with the rig; at +1.8 s: component destroyed; LeftoversBoost errors in the console during the case: 0; immediately after RestartCurrent: boost Idle ('teardown'), motor gas x1 accel 0; new match created (Countdown) |
| 9e Cancel: despawn (rig destroyed) | PASS | LastEndReason 'disabled'; at +0.3 s: State destroyed, motor gone, audio destroyed, puffs destroyed, HUD gas bar hidden, visual gone with the rig; at +1.8 s: component destroyed; LeftoversBoost errors in the console during the case: 0; LeftoversBoost destroyed, GasAudio destroyed, GasPuffs destroyed (RaceMatch component disabled just before the destroy so its own per-frame reads do not throw) |
| 9f Cancel: scene exit (quit) | PASS | LastEndReason 'teardown'; at +0.3 s: State destroyed, motor gone, audio destroyed, puffs destroyed, HUD gas bar hidden, visual gone with the rig; at +1.8 s: component destroyed; LeftoversBoost errors in the console during the case: 0; immediately after QuitCurrent: boost Idle ('teardown'), motor gas x1 accel 0; match gone; Sfx music boosted False, target rate 1.000, MusicRate 1.000 (the gas boost never drives the music) |
| 10a Other items: protein bar | PASS | boostMultiplier 1.600 at +0.014 s, 1.000 at +2.5 s; held now None |
| 10b Other items: paper stack | PASS | held None True; 'Paper' objects under RaceItems 0 -> 1, map.obstacles 6 -> 7 |
| 10c Other items: pen | PASS | held None after the press True; 'Pen' objects under RaceItems 0 before, max 1 seen in 0.5 s |
| 10d Protein + gas: gas cleanup keeps boostMultiplier | PASS | boostMultiplier 1.600 before Stop, 1.600 right after, 1.600 next frame (protein still running: True); gas after Stop x1 accel 0, LastEndReason 'test' |
| 11 Volume / mute | PASS | Audio.volume 0.0000 after 0.3 s at Sfx.Volume 0, 0.3400 0.3 s after restoring Sfx.Volume to 1; boost Boosting |
| 12 Save data untouched | PASS | 1071 bytes before, 1071 after, byte-identical (occ_save.json, read before the final quit) |

**Summary: 19 PASS, 1 FAIL, 0 SKIP of 20 checks.** Console errors/exceptions during the run: 0; mentioning LeftoversBoost: 0.

## Harness notes

- Bot rigs are deactivated once each race is Running; the human's lap counter is held at 0; RaceMatch.TestRunFieldToEnd is on during the run.
- Between checks the stick (pointer 1) steers toward the next race gate; each fresh boost starts with the chair placed at the start of the longest gate-to-gate straight.
- Before each Give the held slot is cleared (the chair can drive through item boxes while cruising).
- [4.1 s] Match 99cf56: deactivated 3 bot rig(s) once Running (human alone on track).
- [4.1 s] Track 'overtime' (Overtime Circuit), chair H02 softSpeed 6.8 m/s, fixedDeltaTime 0.02 s, screen 2560x1440, EventSystem present.
- [4.1 s] Item data: pickup prefab loaded; duration 10 s, maxSpeedBonus 0.35, driveAccel 3.4, eat cue 0.3 s, ramp in/out 0.35/0.6 s, fart clip 'fart_boost' 10.06 s. Sfx.Volume at start 1.
- [13.5 s] Check 4 attempt 1 ended 'wipeout' after 416 fixed steps (Elapsed 8.320000 s): retried with a fresh boost.
- [24.9 s] Check 4 attempt 2 ended 'wipeout' after 444 fixed steps (Elapsed 8.880013 s): retried with a fresh boost.
- [48.5 s] 9a: after the automatic recovery the boost is Idle.
- [60.2 s] Match 9702e2: deactivated 3 bot rig(s) once Running (human alone on track).
- [68.6 s] Match 381f8d: deactivated 3 bot rig(s) once Running (human alone on track).
- [77.0 s] Match f9224d: deactivated 3 bot rig(s) once Running (human alone on track).
