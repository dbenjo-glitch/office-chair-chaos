> Drafted with AI (Claude), edited by the team.

# Office Chair Chaos: Production Plan

**Teletubbies:** David Benjo, Luc Fourie. Greenlight pitch on Nov 4, 2026. Showcase on Dec 2, 2026.

## Final scope (Dec 2): what we changed, and why

The build played at the showcase is the one on the Unity Play link in the README. This table compares it with the plan we pitched on Nov 4.

| Planned | What we changed | Why |
|---|---|---|
| Native Android and iOS apps (Play Store) | **Shipped as a web build on Unity Play.** It runs in phone browsers in landscape with touch controls. | Installing the Android/iOS build modules needs an admin prompt on our machine, and iOS needs a Mac. The browser build reaches the same phones with no install. |
| Unity's default web page | **A full-window web page** that fills any screen, with the HUD anchored from 4:3 to 21:9. | The first Unity Play link used Unity's fixed 960x600 page and looked squashed. Most people play the web build, so it had to look right. |
| Online multiplayer | **Replaced by local Party Mode.** Up to 4 phones join by room code or QR and act as controllers for one shared screen, with split screen for Race and an arena camera for Joust and Hot Seat. | Online netcode for a physics game was too big for the schedule. Party Mode gives the couch-party feel the game is built around, with no accounts or servers. |
| Party Mode on the public link | **Only works from a self-hosted copy** of the web build, not the Unity Play link. | Unity Play only serves the game files, not our phone controller page. Hosting it elsewhere was not worth the risk before the showcase. |
| Riders kick off the floor with their feet | **Push sticks:** a broom pole, a reacher-grabber, a pointer hand and the knight's lance. | Kicking looked stiff. Paddling with a stick reads better and gives each rider some personality. |
| Power-ups in Sprint 1 (Nov 11) | **Pulled in early (Nov 5)**: paper stack, homing pen and protein bar, plus the Forgotten Leftovers gas boost later. | Races between evenly matched chairs felt flat. Items create comebacks and the funny moments people talk about afterwards. |
| One race track (Overtime Circuit), with extra maps in "cut first" | **6 race tracks**: Hot Desking, Last Slice, Afterparty, The Mail Room and The Warehouse were added. | One track got repetitive fast. Each new track is a different office space with its own hazards, so repeat races stay fresh. |
| No tutorial | **Training mode and a UX pass**: menu flow, control presets and the results screen. | New players didn't know how to push or steer. Training teaches the controls before the first race, and the menu takes fewer taps to start. |
| Expansion roster (characters C08-C17, chairs H05-H12, wheels W08-W15) | **Dropped.** We kept 7 riders, 4 chairs and 7 wheel sets. | Each Tripo model also needs optimizing, fitting and seating checks. Polishing the existing ones mattered more. |
| A jointed ragdoll for wipeouts | **A thrown rider is one tumbling physics body.** | Time. The single tumbling body reads well at game speed, and the riders are auto-skinned AI models with only a few bones. |
| Zero-gravity "Gravity wheels" | **Cosmetic only** (floating particles and a glow), like every other wheel. | Real low gravity would make one cosmetic a gameplay advantage, which we ruled out: wheels never change handling. |
| Swivel-caster physics | **Not done.** The visible casters swivel, but the physics treats them as fixed rollers. | A full caster model would change how every chair handles and need a full bot retune. Found in the Nov 29 QA pass, too late for the showcase. |
| Testing on real phones, including a 4-phone party | **Tested with bot suites, simulated multitouch and headless browser runs instead.** We also added a QA pass for wheels sinking into the floor, camera clipping, race-position bugs and more. | No time for a device lab session, and small visual bugs made the game look broken at a glance. See `RaceMapDevelopment/QA_OVERHAUL_REPORT.md` for the fixes and what still needs a real device. |
| Recorded music and voice | **Mostly synthesized in code.** A few recorded clips (giggles, wall hits, the Leftovers fart) are in. | Time. Synthesized placeholders can be swapped for real clips without code changes. |

## Where we are (Nov 5)
- All 3 modes, plus Training, customization and the Chair Points economy, are playable offline as WebGL and Windows builds.
- Bot regression results (Nov 4): races finish in 1:38 to 2:16, Hot Seat eliminates someone every 25 s, jousts last 28 to 99 s, and there are 0 errors. See `TEST_REPORT.md`.
- **Party Update (Nov 5), in integration and testing:**
  - The first Unity Play link looked "smooshed and broken": Unity's default web page uses a fixed 960x600 canvas. A custom page now fills any window, and the HUD is anchored to work from 4:3 to 21:9.
  - **Party Mode** (Jackbox-style, not online multiplayer): the host screen shows a room code and a QR code, and up to 4 phones join as controllers. It has split screen for Race and an arena camera for Joust and Hot Seat.
  - **Push sticks:** riders now paddle off the floor with a stick instead of kicking with their feet.
  - **Power-ups** are in: paper stack, homing pen and protein bar.
  - **Put-off fixes:** bar stool stability, desk-stuck bots, the Hot Seat camera ending up inside a rider's head, the black Windows build (quality pin) and droopy seated poses.
  - Test results go in `TEST_REPORT.md` once the lead has run them.
- Still open: real-phone testing, and a native Android/iOS build.

## Sprint milestones
| Milestone | Date | Goals |
|---|---|---|
| **Sprint 1** | Nov 11 | Fix bugs and balance (bar stool, desk-stuck bots, poses). Add **power-up item boxes** to races: a **paper stack** slip trap that lasts all race, a **homing pen** that follows the racer ahead for 5 s and knocks them off, and a **protein bar** that gives a 2 s speed boost. **Pulled in on Nov 5** along with Party Mode, push sticks and the full-window web page. What's left: confirm it all with bot regressions and real phones. |
| **Sprint 2** | Nov 25 | Put it online (Unity Play or web). Test on real phones, including a 4-phone party on school and home Wi-Fi. Do a performance pass (frame rate, triangle and texture budgets, split screen with 4 views). |
| **Showcase** | Dec 2 | Polished mobile build, a party-mode demo on the big screen (the audience scans the QR), plus the trailer (`pitch/office_chair_chaos_trailer.webm`). |

## Asset list
| Category | Count | Source |
|---|---|---|
| Characters (C01-C07) | 7 | Tripo AI, optimized with `Tools/TripoOptimizer` |
| Chairs (H01-H04) | 4 | Tripo AI |
| Wheel sets (W01-W07) | 7 | Tripo AI (plus Classic) |
| Office props (desk, copier, fridge, vending, plant, lance, ...) | ~13 | Tripo AI |
| Decor (trash cans, boxes, papers, ...) | various | CC0: Kenney, Quaternius via Poly Pizza |
| Maps: Overtime Circuit, Conference Clash, Break Room Panic | 3 | Built from code in Unity |
| Push sticks: pointer hand (C04), reacher-grabber (C02), broom pole (everyone else) | 3 | Tripo AI, about 5k triangles each. The knight (C05) reuses the Tripo lance. |
| Power-ups: item box, paper stack, pen, protein bar | 4 | Item box and paper stack reuse the CC0 `d_box_closed` and `d_papers` decor; pen and protein bar are built from primitives |
| Party controller page and QR code | 1 | Plain HTML/JS web page; the QR encoder is written in C# |
| SFX and music | full set | Synthesized in code |
| Trailer | 1 | Bot-played footage, title cards and synthesized music |

## Risk register
| # | Risk | Likelihood / Impact | Mitigation |
|---|---|---|---|
| 1 | **Tripo-made assets turn buggy or ugly when we condense them for the Play Store** (top risk) | Medium / High | Test on real devices early, set triangle and texture budgets per asset, keep the hi-res sources, and swap anything that breaks for a re-generation or a CC0 stand-in. Every model falls back to a primitive version if it is missing. |
| 2 | Physics balance across chairs (for example, the bar stool) | High / Medium | Bot suites rotate through every chair, tune per-chair center of mass and support, and add human playtests. |
| 3 | Mobile performance | Medium / High | Use the URP Mobile renderer, a 60 fps cap and a profiling pass in Sprint 2. |
| 4 | AI-generated code regressions | Medium / Medium | Run the bot regression suite (4x speed) after every change and track errors and match times. |
| 5 | Scope creep | High / Medium | Follow the must/should/cut-first list below. Nothing new goes in until the Must items are done. |
| 6 | Party phones can't connect (strict school or venue Wi-Fi blocks peer-to-peer links; the host tab sleeps) | Medium / High | The phones talk straight to the host browser tab (PeerJS with a public STUN server). The host keeps running in the background. Test on the showcase network before Dec 2, and have a phone hotspot as a fallback. |

## Scope
- **Must:** all 3 modes stable on real phones, and a web link that fills the screen without squashing.
- **Should:** power-ups (paper stack, homing pen, protein bar), Party Mode with up to 4 phones, push sticks, and more characters.
- **Could:** more push sticks per character (`docs/IDEAS.md`).
- **Cut first:** extra maps, the expansion roster (C08-C17, H05-H12, W08-W15) and online multiplayer. Party Mode is not online multiplayer: everyone plays in the same room on one screen.
