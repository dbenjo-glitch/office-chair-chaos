> Drafted with AI (Claude), edited by the team.

# Office Chair Chaos: Production Plan

**Teletubbies:** David Benjo, Luc Fourie. Greenlight pitch on Nov 4, 2026. Showcase on Dec 2, 2026.

## Final scope (Dec 2): what we added, and why

The build played at the showcase is the one on the Unity Play link in the README.

| Added | Why |
|---|---|
| **Party Mode**: up to 4 phones join by room code or QR and act as controllers for one shared screen, with split screen for Race and an arena camera for Joust and Hot Seat | Online netcode for a physics game was too big for the schedule. Party Mode gives the couch-party feel the game is built around, with no accounts or servers. |
| **A full-window web page** that fills any screen, with the HUD anchored from 4:3 to 21:9 | The first Unity Play link used Unity's fixed 960x600 page and looked squashed. The web build is how most people play, so it had to look right. |
| **Push sticks** (a broom pole, a reacher-grabber, a pointer hand, the knight's lance) | Riders kicking off the floor with their feet looked stiff. Paddling with a stick reads better and gives each rider some personality. |
| **Power-ups**: paper stack, homing pen, protein bar, and later the Forgotten Leftovers gas boost | Races between evenly matched chairs felt flat. Items create comebacks and the funny moments people talk about afterwards. |
| **5 more race tracks**: Hot Desking, Last Slice, Afterparty, The Mail Room and The Warehouse | One race track got repetitive fast. Each new track is a different office space with its own hazards, so repeat races stay fresh. |
| **Training mode and a UX pass**: menu flow, control presets and the results screen | New players didn't know how to push or steer. Training teaches the controls before the first race, and the menu now takes fewer taps to start. |
| **A QA pass**: wheels sinking into the floor, camera clipping, race-position bugs, and more | Small visual and scoring bugs made the game look broken at a glance. Fixing them mattered more for the showcase than adding content. See `RaceMapDevelopment/QA_OVERHAUL_REPORT.md`. |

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
