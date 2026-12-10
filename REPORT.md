# Office Chair Chaos: Capstone Write-up

**Studio:** Teletubbies (David Benjo, Luc Fourie)
**Credit:** split 50/50 between David Benjo and Luc Fourie for all work on the project (team decision, Dec 9)
**Course:** AME 294 "Games and AI", Capstone
**Repo:** [dbenjo-glitch/office-chair-chaos](https://github.com/dbenjo-glitch/office-chair-chaos)
**Last live build:** b7199157, published Nov 29 on the Unity Play link ([QA_OVERHAUL_REPORT.md](RaceMapDevelopment/QA_OVERHAUL_REPORT.md))

Companion files:
- [PROMPT_LOG.md](PROMPT_LOG.md): every prompt, with IDs P00 to P84 (plus P35b, P39b and P63b, long briefs pasted while Claude was working). Prompt IDs in this report point there.
- [PLAN.md](PLAN.md): the sprint plan, what shipped, what was cut and why.
- [docs/prompt-archive/](docs/prompt-archive/): full text of the long pasted prompts (P08, P24, P29, P34, P35b, P36, P39b, P46, P52, P63, P63b, P66).
- [RaceMapDevelopment/](RaceMapDevelopment/) and [RaceMapDevelopment/evidence/](RaceMapDevelopment/evidence/): test reports, bot-run logs and screenshots.

---

# Part 1: Game Design Document (the game as shipped)

This part describes the game as it was on the last live build (Nov 29). Numbers come from the code in `Assets/OfficeChairChaos/Scripts/`. Where the older docs disagree with the code, the code wins and the difference is noted.

## 1. One sentence

> Race your way through the office, and battle it out in jousting and hot potato.

David wrote this sentence for the pitch (P08). The README puts it this way: "You paddle the chair along with a push stick, fight the wobble, and fall out spectacularly." The main menu subtitle reads: "Push with your stick. Fight the wobble. Fall out spectacularly."

## 2. Platform and audience

- **Audience:** mobile players aged 6 to 25 (P08, `GDD.md`). "They download because the idea is funny. They stay because it is genuinely fun."
- **Engine:** Unity 6 with URP. WebGL uses the Mobile quality level.
- **Shipped platform:** a WebGL build on Unity Play, played in a desktop or phone browser, in landscape.
- **Not shipped:** native Android and iOS. The Android module needed an admin install, and iOS needs a Mac (`PLAN.md`, README).
- **Party Mode** needs a self-hosted web build. It does not work from the Unity Play link (README, `PLAN.md`).
- **Not tested:** nothing was tested on a real phone or with a real 4-phone party. Testing used bot suites, simulated multitouch and headless browser builds (every report says this).

## 3. Core loop

1. **In a match:** push, steer, lean, and don't fall off (`GDD.md`).
2. **After a match:** earn Chair Points.
3. **Between matches:** spend points on wheel sets, change your loadout, play again.

Every match follows the same lifecycle (`Modes/MatchBase.cs`):

1. **Load.**
2. **Countdown:** 3.5 s. "GET READY", beeps on 3-2-1, then "GO!".
3. **Running.**
4. **Results.**
5. **Teardown.**

Shared match rules:
- **Wipeout quips:** a wipeout shows a random line: "WIPEOUT!", "OOF!", "CHAIR-TASTROPHE!", "WORKPLACE INCIDENT!", "HR WILL HEAR ABOUT THIS" or "SEATBELT NOT INCLUDED".
- **Slow motion:** big crashes (speed above 4 m/s before the hit) get 0.3 s of slow motion. Joust knockouts get 0.6 s.
- **Wipeout tips:** in solo Race and Training, the first wipeout of each kind shows a tip that explains it. The kinds are tilt, impact, rammed, slip, pen, fire, fell and reset.
- **Tip-over warning:** a beep and a 45 ms buzz. It fires when tilt passes 70% of the eject angle, or when the rider has been unstable for 0.15 s with wobble above 0.8.
- **Manual RESET:** hold for about 0.6 s. Cooldown is 3 s.

## 4. Modes

### 4.1 Chair Racing (`Modes/RaceMatch.cs`)
- **Field:** you plus 3 bots (4 riders).
- **Laps:** 3 by default. Each track can override this. Point-to-point "sprint" tracks use 1 lap (section 10).
- **Checkpoints:** ordered, one-way gates. The HUD shows "WRONG WAY!" and "MISSED CHECKPOINT - GO BACK".
- **Penalty:** each ejection while running adds 2 s to your time, once per ejection. A manual RESET also adds 2 s.
- **Recovery:** after 2 s the rider is re-seated at the last valid gate. Since Nov 29 the recovery spot must be on the floor and reachable. Going out of bounds resets you automatically.
- **Final lap:** a "FINAL LAP!" flash, and the music pitch rises to 1.12.
- **Items:** power-up boxes appear only in Race (section 7).
- **End of race:**
  - *Solo:* the race ends the moment you finish. Exception (Nov 29): if you carry a penalty and a rider still racing could still beat your corrected time, the race continues.
  - *Otherwise:* a 30 s window opens after the first finisher. Unfinished riders show "DNF" (humans) or "still racing" (bots), ranked by progress.
  - *Party:* the race ends when every phone has finished, or 20 s after the first phone finishes.
- **First-time tip:** "The WOBBLE bar shows how close you are to tipping..."

### 4.2 Chair Jousting (`Modes/JoustMatch.cs`)
- **Field:** 1v1 against a bot in the **Conference Clash** arena.
- **Win:** first to 3 knockouts.
- **Lance:** padded, same reach (2.1 m) for everyone. Uses the Tripo lance model, with a primitive fallback.
- **Hit strength:**
  - closing speed × 55, capped at 450;
  - weighted by the attacker's share of the closing speed (×0.6 to ×1.25);
  - a braced attacker hits ×1.2; a braced target takes ×0.5.
- **Knockout:** needs a hit of at least 300 **and** an edge. The edge means the attacker brought more than 56% of the closing speed, or the attacker was braced and the target was not.
- **Brace:** a 0.35 s window with a 2 s cooldown.
- **Round results:**
  - The first rider ejected loses the round.
  - Ejections on the same physics tick are a draw: "DOUBLE KNOCKOUT! DRAW".
  - After 30 s, the rider with more lance hits wins "ON POINTS". Equal hits is "TIME! DRAW".
  - Two timeout draws in a row start sudden death on a lane cut to 55% ("SUDDEN DEATH - SHORT LANE").
- **Referee:** if both riders are jammed with no momentum for more than 4 s, the game shows "SEPARATE! BACK TO YOUR LINES" and resets them. The round clock keeps running. It was added because "jousts could stall" (speaker notes; `TEST_REPORT.md` #4 and #5).
- **Between rounds:** a 2.8 s pause.

### 4.3 Hot Seat (`Modes/HotSeatMatch.cs`)
This is the "hot potato" mode.
- **Field:** 4 riders (you plus 3 bots) in the **Break Room Panic** arena.
- **Start:** a random rider holds the hot seat. The fuse is 25 s.
- **Passing:**
  - Bump chair bodies while both riders are seated. The fuse time is kept when the seat passes.
  - 1 s cooldown between passes.
  - The previous holder is immune for 1.5 s ("You can't pass it straight back").
  - At most one pass per physics tick; the lowest rider id wins ties.
- **Elimination:** when the fuse hits 0, the holder is out ("YOU'RE TOAST!" or "X IS OUT!", with a boom and an explosion). If the fuse runs out on the same tick as a pass, the fuse wins.
- **Falls:** a fall does not drop the seat. The rider is re-seated after 2 s at the nearest recovery point.
- **Next round:** a 2.5 s break, then a fresh 25 s fuse.
- **End:** the last rider left wins. An eliminated solo player spectates ("ELIMINATED - spectating").
- **Party:** if every phone player is out, the match ends early. A surviving bot is a "paper winner" and gets no lobby win.
- **Reset:** uses the same cooldown as Race, to stop reset spamming (Nov 29 fix).

### 4.4 Training, "Learn to Play" (`Modes/TrainingMatch.cs`)
- **Map:** Training Office, 28 × 56 m.
- **Seven steps:**
  1. push;
  2. steer while rolling;
  3. brake to a stop;
  4. the WOBBLE meter and lean;
  5. a fast turn without tipping;
  6. items (you get a real protein bar);
  7. a practice run to a marker and back.
- **Feedback:** each step highlights its touch control, fills a progress bar and says "NICE!".
- **Failing:** a wipeout retries only the current step. After 3 crashes or 60 s the game moves on. The practice step times out at 120 s.
- **Loadout:** uses the default rider and chair, not your saved loadout.
- **Menu card:** "About a minute: push, steer, brake and crash safely." It has a "NEW" badge until Training is completed.

### 4.5 Party Mode (`Party/*`, `Assets/WebGLTemplates/OCC/party-host.js`, `controller.js`)
Party Mode is local, Jackbox-style play, not online multiplayer (P24).
- **Players:** up to 4 phones.
- **Joining:**
  - a 4-letter room code from "ABCDEFGHJKLMNPRSTWXYZ" (no I, O, Q, U or V);
  - a QR code drawn by the game's own C# encoder (`Party/QrCode.cs`);
  - phones connect to the host browser tab over PeerJS/WebRTC.
- **Lobby options:**
  - mode: RACE, HOT SEAT or JOUST;
  - "BOTS FILL EMPTY SEATS: ON/OFF". Bots fill seats only in Race and Hot Seat;
  - Joust picks the 2 players who have jousted least.
- **Cameras:** Race uses split screen (2 views side by side, or a 2×2 grid for 3 or 4 players). Joust and Hot Seat use one arena camera.
- **After a match:** the lobby shows the result, then returns to the lobby after 15 s.
- **Dropped phones:** a phone can rejoin as the same player within 90 s. A phone that is silent for 15 s no longer holds up the match.
- **Names:** up to 12 characters.
- **Testing aid:** off the web (editor, Windows) the lobby offers "ADD TEST PHONE", which adds a simulated bot-driven phone.
- **Points:** party matches give no Chair Points (no reward call in `OnPartyMatchFinished`).

## 5. Controls

### 5.1 Keyboard and gamepad (`Input/PlayerInputAdapter.cs`)

| Action | Keyboard | Gamepad |
|---|---|---|
| Push | W / Space / Up | Right trigger |
| Steer | A / D / Left / Right | Left stick |
| Brake, then reverse | S / Down | Left trigger |
| Lean | Q / E | Left / right shoulder |
| Brace | F | South button |
| Use item | X / Left Shift | East button |
| Reset | R | North button |
| Pause | Esc | Start (B resumes) |

- **Stick rule:** a diagonal stick steers. Only a clearly downward stick brakes (y below -0.7 and |y| more than 1.4 × |x|).
- **Known limit:** on a gamepad, only the pause menu is fully navigable (QA report section 10).

### 5.2 Touch layout (`UI/Hud.cs`)
- **Left thumb:** a virtual stick. It steers, and brakes when pulled down.
- **Right thumb:**
  - PUSH: hold it; each stroke gives a small scale punch;
  - BRAKE;
  - "< LEAN" and "LEAN >".
- **Context buttons:**
  - ITEM: shown only while you hold an item. It shows the item icon or label (PAPER, PEN, PROTEIN, LEFTOVERS);
  - BRACE: shown in Joust, with a cooldown sweep.
- **RESET:** hold-to-reset, with a fill ring. **II** pauses.
- **Size:** every touch button is at least 120 px on the 1920×1080 reference canvas.
- **Multitouch:** each control tracks its own finger, and you can slide from BRAKE onto PUSH. All controls release on pause or when the window loses focus.

### 5.3 Control presets and touch settings (`Input/ControlPrefs.cs`)
- **Classic:** you push, brake and lean yourself.
- **Simple:** lean is automatic and the LEAN buttons are hidden.
- **Easy:** Simple plus auto-push. BRAKE stops the pushing.
- Presets affect touch input only (Nov 29).
- **Other touch settings:** left-handed (mirrored), control size 0.8 to 1.3, opacity 0.35 to 1, and edge inset 0, 40 or 80.
- On-screen prompts follow the last device used (`Input/InputPrompts.cs`).

### 5.4 Phone controller in Party Mode (`controller.js`)
- **On a phone,** the game page first asks JOIN A PARTY or PLAY ON THIS DEVICE.
- **Screens:** join (enter a name), connecting, lobby (rider picker plus READY), pad, results.
- **Pad:**
  - a STEER pad under the left thumb that springs back;
  - PUSH (hold), BRAKE, BRACE, LEAN, RESET;
  - ITEM, shown only while holding an item.
- **Status line:** place or status, for example "2nd - Lap 2/3" or "HOT SEAT: 4s".
- **Wipeout feedback:** the phone flashes red and buzzes for 220 ms when its rider is thrown off.
- **Network:** input is sent 20 times a second. Tap buttons are sent as counters, so a lost packet cannot drop a press.

## 6. Chair physics

All of this is in `Physics/ChairMotor.cs`, `Physics/Occupant.cs` and `Core/ChairDefinition.cs`.

### 6.1 The chair
- One dynamic rigid body on 4 to 6 raycast caster springs. Caster grip is limited by the load on each caster.
- Nothing teleports the chair or sets its velocity directly.
- Physics casters are fixed rollers. Only the visible casters swivel. Swivel physics was not done (`PLAN.md`).

### 6.2 Inputs
- **Push:** a paced impulse, only while the casters are on the floor. Example: the mesh chair gives 70 N·s every 0.42 s.
  - Pushes alternate left and right with a small yaw kick.
  - They fade near a soft top speed.
  - They are refused above 40° of tilt.
- **Steer:** a limited yaw torque.
- **Brake:** slows the chair at 6 m/s². Below 0.35 m/s it turns into a slow reverse push.
- **Lean:** a limited roll torque that shifts balance. The bar stool also leans into turns by itself (`turnLeanAssist` 0.06).
- **Upright assist:** a limited torque, active only while the chair is supported.

### 6.3 Wobble and ejection
- **Wobble meter:** a smoothed value built from tilt, tilt rate and casters off the floor. The HUD shows STEADY, WOBBLY or a pulsing TIPPING!. The meter only warns; it never ejects you.
- **You are ejected when:**
  - tilt stays past the chair's eject angle for its hold time;
  - a wall or prop hit is harder than the chair's impact limit (×1.4 if braced). Landings count at 40% since Nov 29;
  - the **ram rule** fires: a faster chair hits you above 5.2 m/s, scaled by the square root of the mass ratio (×1.6 if you are braced);
  - an item hits you (pen, or slipping on paper);
  - fire touches you;
  - the chair falls below y = -4.
- **The fall:** the rider is thrown as one tumbling physics body that keeps the chair's motion. It is not a jointed ragdoll. The mode's recovery rule then re-seats them.

### 6.4 Fairness
- Characters, wheels and push sticks are cosmetic. Every rider has the same simulation mass. Only the chair changes handling (`DESIGN_DECISIONS.md`).
- **Bots** use the same command path and chair motor as players. Difficulty changes only reaction time, aim and target speed:
  - Easy 0.3, Normal 0.58, Hard 0.85, each ±0.1 (`GameRoot.StartMatch`);
  - bots get random chairs and wheels.

## 7. Items (Race only)

Code: `Items/RaceItemsRuntime.cs`, `Items/ItemHolder.cs`, `Items/ForgottenLeftoversItem.cs`, `Items/LeftoversBoost.cs`. You hold one item at a time.

### 7.1 Boxes and odds
- Cardboard boxes in rows of 3. Pickup radius 1.25 m. A box respawns 6 s after pickup.
- Odds depend on your place:

| Item | Leader | Last place |
|---|---|---|
| Paper stack | 0.5 | 0.12 |
| Pen | 0.2 | 0.48 |
| Protein bar | 0.3 | 0.40 |
| Forgotten Leftovers | 0.08 | 0.22 |

- A bot that has held an item for 14 s uses it at the next chance (`Items/BotItemUser.cs`). Speed items still wait while the bot is within 8 m of a no-boost zone, and a pen still waits until the rider ahead is 4 to 25 m away (a leader with nobody ahead just throws it).

### 7.2 The four items
- **Paper stack:**
  - dropped 1.5 m behind you;
  - anyone crossing its 0.75 m footprint faster than 2.5 m/s slips off; the dropper is immune for 1.5 s;
  - each stack lasts 25 s, then shrinks away; at most 4 exist at once.
  - *Note:* P08, `GDD.md` and the README say the stack lasts all race. The code comment says stacks "used to stay all match, so a long race filled the lane with spills that read as random litter." The change came in the Nov 8 repair work ([P31](PROMPT_LOG.md#p31): "dropped ones now disappear after 25 s").
- **Pen:**
  - thrown forward at 13 m/s;
  - after 0.12 s it homes on the rider directly ahead, for 5 s;
  - it turns at most 140°/s, so a sharp dodge or a corner can make it miss;
  - a hit within 0.85 m knocks the rider off.
- **Protein bar:**
  - push strength and top speed ×1.6 for 2 s; a second bar extends the boost;
  - it also adds a drive that works without pressing PUSH;
  - for a human rider the music speeds up ×1.2: up in about 0.2 s, back down over about 0.7 s.
- **Forgotten Leftovers** (a rotten burrito in a lunchbox; spec in P63, `RaceMapDevelopment/FORGOTTEN_LEFTOVERS.md`):
  - a 10 s gas boost: +35% soft top speed and a 3.4 m/s² forward drive that needs no PUSH;
  - starts after a 0.3 s chomp squash; ramps in over 0.35 s and out over the last 0.6 s;
  - puffs yellow-green gas and plays the `fart_boost` clip;
  - the drive backs off from 5° of lean and is off by 15°, measured against the floor;
  - it does not stack with the protein bar; the higher top speed counts;
  - every second item row has a visible lunchbox on a green pad, and it is also in the random roll;
  - the HUD shows a GAS bar with a seconds countdown;
  - bots never fire speed items inside or within 8 m of a track's no-boost zones (the Mail Room Returns Aisle).

## 8. Reward, Damage and End

### Race
| Reward | Damage | End |
|---|---|---|
| Finishing place, time, confetti in the winner's colour. 100 Chair Points. | Each ejection or manual reset adds +2 s to your time, plus 2 s out of the race while you are re-seated. | All laps or the sprint complete. Solo ends at your finish (penalty exception). Otherwise a 30 s window after the first finisher; Party ends when all phones finish or 20 s after the first. |

### Joust
| Reward | Damage | End |
|---|---|---|
| Round wins. 100 Chair Points for playing. | Being unseated loses the round. A braced target takes half the hit. | First to 3. Timeouts go to points or a draw; two timeout draws start sudden death on a short lane. |

### Hot Seat
| Reward | Damage | End |
|---|---|---|
| Survival. 100 Chair Points for playing. | A fall keeps the seat. Holding the seat at 0 eliminates you. | Last rider left wins. Party ends early if all phones are out. |

### Training
| Reward | Damage | End |
|---|---|---|
| 20 Chair Points, once ever. | A wipeout repeats the current step. | All 7 steps done (steps are skipped after 3 crashes or 60 s). |

## 9. Progression and economy

### 9.1 Chair Points (`Core/GameRoot.cs`, `Core/SaveSystem.cs`)
- **Every solo match:** 100 points. The results line says "Race finished", "Race entered", "Joust played" or "Hot Seat played".
- **First win of the app session:** +25.
- **Training:** 20, once ever.
- **Party matches:** no points.
- **Safety:** points are granted once per match id.
- **New save:** starts with 400 points.
- **Results screen:** a line-by-line breakdown, "Total now", and progress toward the cheapest locked wheel.

### 9.2 What points buy
- Only **wheel sets** cost points. You buy them in Customize (BUY / NEED), with a confirm card.
- Riders, chairs and push sticks are free.
- *Note:* `GDD.md` says points "unlock 7 characters, 4 chairs and 7 wheel sets". The shipped code sells only wheels, and the results screen says "Chair Points buy wheels in Customize". `DESIGN_DECISIONS.md` calls the 4 chairs free loaners.

| Id | Wheel set | Price |
|---|---|---|
| W03 | Classic Plastic | free |
| W01 | Neon | 300 |
| W06 | Snail | 300 |
| W02 | Pirate Ship | 500 |
| W04 | Hoverboard | 500 |
| W05 | Spin Critter | 800 |
| W07 | Gravity | 800 |

Wheels never touch physics. The Gravity set's note reads "COSMETIC PREVIEW - zero gravity is an unresolved design decision".

### 9.3 Save (`Core/SaveSystem.cs`)
- A local JSON file, `occ_save.json`, written atomically with a `.bak` backup and checked on load. The code calls it "Not a trusted entitlement store."
- **It stores:**
  - points, owned wheels, and the loadout (rider, chair, wheel, pusher);
  - bot difficulty, volume, reduced shake, vibration and the touch control settings;
  - best race time, wins, matches and race wins;
  - one-time intro flags.
- `lastMode` is saved but not read yet. Bot test runs never write the save.

## 10. Tracks and arenas

Track list: `Maps/Tracks/TrackCatalog.cs`. Setup-screen data: `Maps/Tracks/TrackInfo.cs`. Each track has an overhead preview image.

| # | Track | Laps | Difficulty | Setup blurb |
|---|---|---|---|---|
| 1 | Overtime Circuit | 3 | EASY | "Wide office loop round the meeting room. Learn the corners here." |
| 2 | Hot Desking | 2 | MEDIUM | "Desk rows that catch fire on a timer. Read the board." |
| 3 | Last Slice | Sprint | MEDIUM | "A sprint with one lift ride up to the pizza." |
| 4 | Afterparty in Orbit | Sprint | HARD | "A sprint with a lift into low gravity. Slippery." |
| 5 | The Mail Room | 2 | HARD | "Three hairpins, a cross belt and a trolley that crosses the floor." |
| 6 | The Warehouse | 1 long lap | MEDIUM | "One long lap: a loading dock, forklift crossings, a pallet hump." |

**Track details**
1. **Overtime Circuit** (`MapBuilder.BuildRace`). The original map, about 178 m per lap. On Nov 12 it got named corner boards and zone signs. On Nov 18 it was reworked to feel more natural: painted lane lines removed, plus a worn floor band, wayfinding signs, corner columns, furniture runs and named desk pods.
2. **Hot Desking** (`HotDeskingTrack.cs`). 149 m per lap.
   - Three-lane flame rows run on timetables tied to the race clock (warn, burn, cool).
   - Also: a Supply Closet slot, Darren's Door and the Cold Desks island.
3. **Last Slice** (`LastSliceTrack.cs`). Lobby, then a lift, then the Open Plan Prairie with three racing lines. Menu blurb: "Free pizza on 3."
4. **Afterparty in Orbit** (`AfterpartyTrack.cs`).
   - Route: a lift to orbit, a low-gravity stretch, then the Spiral.
   - Gary the robot dragon float, with "Gary's Yawn" and "Gary's Fire" flame lanes.
   - A disco finale, Earth and a starfield.
   - It ranked last of the 14 ideas (5.70) but was kept "because you named that personality" (`RaceMapDevelopment/FINAL_REPORT.md`).
5. **The Mail Room** (`MailRoomTrack.cs`).
   - The Returns Belt conveyor.
   - The Franking Platform (0.3 m high) and the Internal Express tailwind.
   - The Trolley Run cart: an 8 s cycle with an amber warning 1.5 s ahead.
   - The Tube Station blowback.
   - Shortcuts: Small Parcels Aisle, the Signature Required hatch and the Drop Box slot.
6. **The Warehouse** (`WarehouseTrack.cs`). 366 m.
   - A raised loading dock (+1.2 m).
   - Forklift crossings with timed lanes: 12 s period, 2.5 s warning. The forklift is visual only (no collider).
   - The Bay 3 ramp, Stock Take Gap and Crate Gap.

**Race length targets** for bots (`RaceMapDevelopment/RACE_DURATION_ANALYSIS.md`): sprint 40 to 60 s, standard 60 to 90 s, spectacle 90 to 130 s.

**Arenas**
- **Conference Clash** (Joust): a 14 × 44 m wood-plank lane.
- **Break Room Panic** (Hot Seat): a 25 × 25 m linoleum room. Its corners are filled with props (`TEST_REPORT.md` #6).
- **Training Office** (Training): 28 × 56 m.

## 11. Characters, chairs, wheels and push sticks

### 11.1 Riders (all free, cosmetic)
| Id | Rider |
|---|---|
| C01 | The Agent (an original insurance agent standing in for the "Farm State" reference) |
| C02 | Big Dave |
| C03 | The Salaryman |
| C04 | Ms. Chalk |
| C05 | Sir Roundtable |
| C06 | The Sports Crashout |
| C07 | The Gamer |

### 11.2 Chairs (all free; menu tag "AFFECTS HANDLING")
Stats are shown as pips: Push / Turn / Stability / Mass.

| Id | Chair | Mass (kg) | Casters | Push | Soft top speed (m/s) | Max yaw rate | Eject angle / hold | Impact limit | P/T/S/M |
|---|---|---|---|---|---|---|---|---|---|
| H01 | Mesh Office Chair, "Balanced starter" | 90 | 5 | 70 every 0.42 s | 6 | 2.6 | 55° / 0.3 s | 2.6 | 3/3/3/3 |
| H02 | Gaming Chair, "Straight-line specialist" | 98 | 5 | 76 every 0.42 s | 6.8 | 2.0 | 55° / 0.3 s | 2.6 | 4/2/3/3 |
| H03 | Cushioned Recliner, "Heavy and stable" | 140 | 6 | 118 every 0.46 s | 6 | 1.9 | 58° / 0.3 s | 3.4 | 2/1/5/5 |
| H04 | Wooden Bar Stool, "Expert balance challenge" | 80 | 4 | 64 every 0.38 s | 6.3 | 3.4 | 52° / 0.35 s (warning at 26°) | 2.2 | 3/5/1/2 |

### 11.3 Wheels
See the price table in section 9.2. They are cosmetic only.

### 11.4 Push sticks (`Presentation/PushStick.cs`)
- **Signature sticks**, locked in the PUSHER row:
  - Ms. Chalk: a pointer hand;
  - Big Dave: a reacher-grabber;
  - Sir Roundtable: the lance.
- **Everyone else:** a broom handle by default, or a Rowing paddle, Pool noodle or Leaf blower skin.
- **Bots** without a signature stick get random skins.
- **Stroke feedback:** the blower puffs air and leaves, the noodle boings, the paddle swishes.

## 12. Art direction

- **Look:** "Chunky, stylized cartoon 3D in a warm, well-lit office" (`GDD.md`).
- **Tripo AI models** (generated by Claude in the browser):
  - all 7 riders, 4 chairs, wheel sets W01, W02 and W04 to W07, and office props;
  - 3 push sticks (pointer, grabber, broom);
  - 6 landmark "hero" models on Nov 9 by text prompt: Gary, a pizza slice, a DJ booth, a mascot, a satellite and an extinguisher. Credits ran out before a pizza box could be made.
- **Optimizing:** raw Tripo files were about 2 million triangles with 4K textures. `Editor/TripoOptimizer.cs` reduces them to a budget per asset type: riders 40k triangles and chairs 30k, both with 2048 px textures; wheels 4k; hero props 1.5k to 16k, with 512 to 1024 px textures. The rider budget was raised on Nov 5 after the 14k riders looked "lumpy/faceted" (code comment; [P28](PROMPT_LOG.md#p28)).
- **Replacements (Nov 10):** Luc's email said some props looked generated. The Tripo desk and whiteboard were rebuilt from primitives. The H01 chair texture was smoothed and the holes in its backrest filled.
- **Supplied models:**
  - Nov 22: Luc's 8 Tripo models, emailed Nov 18 (mail cart, tube stations, conveyors, rack frames, forklift, crates, sorting desks, pallet ramps), placed in the Mail Room and Warehouse ([P64](PROMPT_LOG.md#p64)).
  - The Forgotten Leftovers model, a GLB Luc sent with his P63 brief (17,924 triangles, cut to LODs of 2,626 and 512).
  - Luc's 3 pusher models (section 11.4).
- **CC0 community decor:** 22 Kenney, Quaternius and CreativeTrio models from Poly Pizza ([ASSET_CREDITS.md](ASSET_CREDITS.md)). The rule was "use CC0 community models first and save Tripo credits for hero assets." Item boxes and paper stacks reuse this decor. The pen and protein bar are built from primitives.
- **Procedural art:**
  - textures for carpet, linoleum, wood, walls, ceiling, concrete and rack faces (`Maps/MapTextures.cs`);
  - signs and banners from primitives (`MapBuilder.cs`, `TrackDecor.cs`), with a depth-aware sign shader.
- **Lighting and post-processing:** per-map ambient light and fog (`Maps/MapAtmosphere.cs`); Bloom, Vignette and Tonemapping.
- **Polish:** glowing wheels use a full-bright copy of their texture, wheels cast shadows, confetti, camera shake.

## 13. Sound direction

- **Sound effects** are synthesized in code (`Presentation/Sfx.cs`): push, squeak, crash, thud, beep, go, alarm, boom, pass, hit, cheer, coin, click, whoosh, blower, boing, swish and roll.
- **Music:** one procedural chiptune loop, "a jaunty office-elevator chiptune (bass + square lead + hats), 8 bars at 120 bpm". It plays on every map.
  - The pitch rises to 1.12 on the final lap.
  - It speeds up ×1.2 during a protein bar.
  - Per-map music was never added. P46 said it "has already been added", but the project had no music files (`LUC_FEEDBACK_REPORT.md` item 11).
- **Recorded clips from Luc's email** (the credits call them "AI-generated sound effect per its file name"). Rules are in `Presentation/ChairAudio.cs` and `AudioRules.cs`.
  - `giggle`: plays for the victim of a paper or pen hit, 1.6 s cooldown;
  - `wallhit`: wall hits above 1.6 m/s, 0.7 s cooldown;
  - `roll`: a loop per chair that follows speed;
  - `screech`: hard slides, wipeouts and rams.
- **Leftovers clip:** `fart_boost.mp3` (10 s), sent by Luc with his P63 brief.
- **Haptics** (`Core/Haptics.cs`): TIPPING!, item use, wipeouts and push ticks. They respect the Vibration setting. iOS Safari ignores web vibration.
- **Tried and dropped (by Claude):** ElevenLabs. "ElevenLabs didn't work because I couldn't get a downloadable file out of it" (Claude, P02). Luc later made his sound effects in ElevenLabs himself (see Luc's reflection).
- **Not done:** no human listened to and tuned the mix. Volumes were "set by numbers, not by ear" (`LUC_FEEDBACK_REPORT.md`).

## 14. UX flow, screen by screen

Code: `Core/MenuScreens.cs`, `Core/GameRoot.cs`.

1. **Launch.**
   - On a phone, the page asks JOIN A PARTY or PLAY ON THIS DEVICE.
   - A phone held upright sees "Turn your phone sideways".
   - The page is a custom full-window template (`Assets/WebGLTemplates/OCC`) that replaced Unity's fixed 960×600 page. The HUD is anchored for 4:3 to 21:9 screens inside a safe area. HUD text is ASCII-only with best-fit sizing.
2. **Main menu.**
   - Title "OFFICE CHAIR CHAOS" and the subtitle.
   - **QUICK RACE:** the big card. It shows the last track and its laps and opens race setup, so the last race is 2 taps away.
   - **PLAY WITH FRIENDS:** the party lobby.
   - **OTHER MODES:** CHAIR JOUSTING and HOT SEAT.
   - **LEARN TO PLAY**, with a NEW badge. New players see "New here? Try LEARN TO PLAY first."
   - CUSTOMIZE and SETTINGS.
   - A Chair Points panel and a "who you are riding as" panel.
3. **Setup** (Race).
   - A track card with its preview image; < and > switch tracks.
   - Laps or SPRINT, EASY/MEDIUM/HARD, and the feature line.
   - A loadout summary with CHANGE LOADOUT, then START RACE.
   - Joust and Hot Seat use the same layout with a rules card.
4. **Intro card.** Shown once per mode before its first match, with a GOT IT button. The Race card covers push and steer, "too much wobble and you tip" and "Wipeouts cost 2 seconds".
5. **Customize (garage).**
   - CHAIR [AFFECTS HANDLING], with stat pips.
   - LOOKS [COSMETIC: SAME HANDLING]: RIDER, WHEELS (locked wheels can be previewed), BUY, PUSHER.
   - A 3D turntable preview.
6. **Settings.**
   - Bots (EASY/NORMAL/HARD), Sound, Camera shake (REDUCED), Vibration.
   - TOUCH CONTROLS: preset, left-handed, size, opacity and button position, with a live preview.
7. **In-match HUD.**
   - Countdown, then GO.
   - Lap, position, a short standings list, and a timer (or a "Hurry! N" countdown in the finish window).
   - A next-turn cue under the timer: TURN, SHARP or HAIRPIN, with an arrow and distance.
   - The tip line, the WOBBLE meter with words, a speed readout and speed streaks.
   - GAS bar, ITEM button, BRACE (Joust), and the hot-seat bar with a red pulse.
   - Wipeout countdown: "WIPEOUT +2s - BACK IN 2..1".
   - In Party Mode: nameplates and a label for each view.
8. **Pause.** PAUSED, with RESUME, RESTART and QUIT TO MENU (QUIT TO LOBBY in Party). Android Back or Esc pauses during a match.
9. **Results.**
   - **Solo:** a headline ("1ST PLACE", "DID NOT FINISH", "YOU WIN!", "DRAW", "TRAINING COMPLETE"), your time, standings and the CHAIR POINTS breakdown.
   - **Buttons:** RACE AGAIN or PLAY AGAIN (primary), CHANGE TRACK or SETUP, and MENU. After Training: PLAY RACE and TRAIN AGAIN.
   - **Party:** standings plus the party scoreboard, then LOBBY, or an automatic return after 15 s.

Build size: 92.5 MB for the release build (`RaceMapDevelopment/UX_PASS_REPORT.md`). The README's "70 MB" is older.

## 15. What changed since the pitch, and why

The Nov 4 pitch state is best recorded in the P08 prompt ([docs/prompt-archive/P08.md](docs/prompt-archive/P08.md)), the "Planned" column of [PLAN.md](PLAN.md) and slides 1 to 5 of `pitch/speaker-notes.md`. Note that `GDD.md` already includes some Nov 5 changes.

Two changes came before the pitch, so they are not in the table. The studio name changed from "red rangers" ([P08](PROMPT_LOG.md#p08)) to Teletubbies ([P11](PROMPT_LOG.md#p11)). The joust referee was added in the Nov 4 team round ([P04](PROMPT_LOG.md#p04)), and the speaker notes say "jousts could stall, so we added a referee".

| Area | Pitch plan (Nov 4) | Shipped | Why | Prompt |
|---|---|---|---|---|
| Race end | Race kept going about 25 s after a win | Solo race ends at your finish (penalty exception added Nov 29) | "after you win a race, it should end there it shouldnt keep going for 25 seconds" | P08, P66 |
| Power-ups | A Sprint 1 "should" item; "Power-ups aren't in yet" | Paper stack, homing pen and protein bar (Nov 5) | Asked for in P08 but dropped to save time for the pitch (P18). `PLAN.md`: "Races between evenly matched chairs felt flat. Items create comebacks." | P08, P24 |
| Paper stack life | "lasts all game" | 25 s, at most 4 stacks | Code comment: spills "read as random litter" | P31 |
| Online multiplayer | In "cut first" | Local Party Mode: QR or room code, phones as controllers | "dont make it online multiplayer, however make it a party game type thing like jackbox". `PLAN.md`: netcode was too big | P24 |
| Web page | Unity's default 960×600 page | Full-window page with an anchored HUD | "the play link came out really bad"; "smooshed and broken" | P24 |
| Push method | Feet kick the floor | Push sticks, then optional pusher skins | David wanted to "show the player that effort is being used to push the chair". `PLAN.md`: "Kicking looked stiff". Skins came from Luc's models | P24, P44, P46, P48 |
| Rider seating | "Seated poses need polish" | Repair passes: wider chairs, backrests, stick in hand, knees, menu warping | David kept seeing riders through chairs in play | P29 to P33, P35 to P37 |
| Wheels in the floor | Not in the pitch | Fixed Nov 8, root-caused Nov 29 (worst depth 4.0 cm to 0.3 cm) | Wheels "clip through or sink below the floor"; marked "Highest Priority" | P34, P66 |
| Tracks | 1 track; extra maps in "cut first" | 6 tracks | `PLAN.md`: "One track got repetitive fast" | P39 to P43, P52 to P62 |
| Hot Desking, Last Slice, Afterparty | Not built | Built Nov 9 after research on 20 games and 60 tracks and a ranking of 14 map ideas; dressed with Tripo landmarks | `RaceMapDevelopment/FINAL_REPORT.md` | P39, P39b, P40, P43 |
| Mail Room, Warehouse, retrofits | Not built | Built Nov 18 on an "organic track" idea; Overtime Circuit and Hot Desking reworked | P52: the environment itself should "dictate the race path". P52 opens "Here is a structured prompt ready to paste into Claude", so it was drafted in another AI chat | P52, P55, P60, P61 |
| Forgotten Leftovers | Not planned | 10 s gas boost and lunchbox pickups (Nov 22) | Luc's P63 brief, with his model and sound attached | P63, P64 |
| Luc's feedback | Not in the pitch | Nov 10: generated-looking props replaced, 4 sounds, music speed-up, pushers. Nov 12: pushers visible in races, music ×1.2 ramp, map variety | Luc's email and playtest. His map concept image and per-map music never arrived | P44, P46, P48 |
| Tutorial and UX | A basic Training mode (push, steer, brake, lean, wipe out, recover) | Learn to Play in 7 steps, QUICK RACE-first menu, setup previews, control presets, hold-to-reset, next-turn cue, new results screen (Nov 22) | `PLAN.md`: "New players didn't know how to push or steer" | Luc's UX brief, P63b (built in the P64 turn) |
| QA overhaul | n/a | Wheels, camera clipping, race-position bugs, landing ejects, and 22 bugs from two multi-agent reviews (Nov 29, `UNITY_IMPLEMENTATION_LOG.md`) | `PLAN.md`: "small visual bugs made the game look broken at a glance" | P66, P67 |
| Platform | Native Android and iOS | Web build on Unity Play | Build modules need an admin install; iOS needs a Mac | none |
| Expansion roster | More riders, chairs and wheels listed | Dropped | Each Tripo model needs optimizing, fitting and seat checks (`PLAN.md`) | none |
| Ragdoll | Jointed ragdoll | One tumbling body | Time; it reads well at game speed (`PLAN.md`) | none |
| Gravity wheels | Zero-gravity rules undecided | Cosmetic only | It would make a cosmetic a gameplay advantage (`PLAN.md`) | none |
| Swivel casters | Implied | Not done | Would change all handling; found too late (Nov 29) | none |
| Real-phone and 4-phone tests | Sprint 2 goal | Not done; bot, simulated-touch and headless-browser tests instead | No time for a device session (`PLAN.md`) | none |
| Trailer and deck | Round 1 teaser | 48 s trailer ("Introducing... CHAOS", a Joust, Hot Seat and Party section) and a "since round 1" slide | David's direction | P75, P77, P78, P80 |

---

# Part 2: Human Reflections

## The question

**What did the AI do, and what did we do?**

Short answer: Claude Code wrote the code, built the maps, generated and fitted the 3D models, synthesized the sound, ran the tests and published the builds. We came up with the game, played every build, caught what was wrong, made the design calls, and wrote the next prompt. The rest of this part shows the evidence, with prompt IDs from [PROMPT_LOG.md](PROMPT_LOG.md).

The prompt log covers both sprints:

| Phase | Dates | Prompts |
|---|---|---|
| Design doc in ChatGPT | Nov 3 | (old log entry, before P00) |
| Pre-pitch build, deck and trailer | Nov 3 to 4 | [P00](PROMPT_LOG.md#p00) to [P23](PROMPT_LOG.md#p23) |
| Sprint 1 (to Nov 11) | Nov 5 to 10 | [P24](PROMPT_LOG.md#p24) to [P45](PROMPT_LOG.md#p45) |
| Sprint 2 (to Nov 25) | Nov 12 to 22 | [P46](PROMPT_LOG.md#p46) to [P65](PROMPT_LOG.md#p65) |
| QA pass | Nov 29 | [P66](PROMPT_LOG.md#p66) to [P68](PROMPT_LOG.md#p68) |
| Showcase and submission | Dec 2 | [P69](PROMPT_LOG.md#p69) to [P83](PROMPT_LOG.md#p83) |
| Write-up | Dec 9 | [P84](PROMPT_LOG.md#p84) |

One note on the record: David typed or pasted every prompt into Claude Code. Luc's input reached Claude through David: his feedback emails and playtest of the live link, two long briefs he wrote ([P63](PROMPT_LOG.md#p63), [P63b](PROMPT_LOG.md#p63b)), and the models and sounds he sent. The team splits credit for all of it 50/50.

## In our words

*Written by David Benjo for the team. Typos fixed; meaning kept.*

> The team brought the creativity and the idea of the game. We also brought the collaboration and mixed our ideas together through communication. We also built the bones of the game by prompting the idea with ChatGPT before even sending it to Claude Code. Then we sent it to Claude Code, and every time we launched a new update we would playtest it and screenshot what went wrong, things to fix, etc.: things that the AI can't catch yet. And each playthrough we would note what creative elements stayed, what we want to add, and what Claude removed. Based off of that, we would create a new prompt to adjust the game to maintain the human touch, our creativity, as well as make sure it's working and fun.

## Human First

The idea and the plan came from people before the AI wrote any code.

- **Concept.** The concept, the three modes (racing, jousting, hot potato), the roster and the economy came out of a ChatGPT design-doc session on Nov 3 (old prompt log entry). David then wrote "a big step by step prompt" for Claude Code from it ([P08](PROMPT_LOG.md#p08) describes this). The first build prompt asked for a **mobile** game in Unity, with Tripo for the models ([P00](PROMPT_LOG.md#p00)).
- **Pitch content.** David set the one sentence, the target player (ages 6 to 25), the speaker split and the studio name ([P08](PROMPT_LOG.md#p08), [P11](PROMPT_LOG.md#p11)).
- **Design calls before each build.** Each big change started with a human idea:
  - a race should end at the win, plus three power-ups ([P08](PROMPT_LOG.md#p08));
  - a Jackbox-style party mode instead of online play ([P24](PROMPT_LOG.md#p24));
  - push sticks so the effort shows, with a stick per character: a pointer hand for the teacher, a Clash Royale prince-style lance for the knight, a reacher-grabber for Big Dave ([P24](PROMPT_LOG.md#p24), logged in `docs/IDEAS.md`);
  - Afterparty in Orbit, the dragon-and-elevator-to-space party map from the P39b brief ([P39b](PROMPT_LOG.md#p39b), `RaceMapDevelopment/MAP_RANKINGS.md`);
  - "organic" tracks, where the environment sets the route ([P52](PROMPT_LOG.md#p52));
  - Luc's Forgotten Leftovers item: he wrote the brief and sent the model and sound ([P63](PROMPT_LOG.md#p63));
  - Luc's UI and controls brief: Quick Race first, a simpler race setup, two-thumb presets and a better first minute, while keeping "controllable chaos" ([P63b](PROMPT_LOG.md#p63b)).
- **Luc's input.** His Nov 9 email brought 3 pusher models, 4 sound effects, and notes that some props looked generated. It asked for faster music on the protein bar and mentioned a new map idea and per-map music. After playing the public link, he reported the missing pushers and music, and the Nov 12 brief also passed on his request for more map variety ([P44](PROMPT_LOG.md#p44), [P46](PROMPT_LOG.md#p46), `ASSET_CREDITS.md`).
- **Prompt rules.** The long repair prompts set rules before the work began:
  - "Do not fix character problems by simply hiding body parts" ([P29](PROMPT_LOG.md#p29));
  - "Do not fabricate test results or claim successful deployment without evidence" ([P46](PROMPT_LOG.md#p46));
  - "Do not simply raise the entire chair or artificially offset the wheel models to conceal the problem" ([P66](PROMPT_LOG.md#p66)).

## AI in the Middle

Claude Code (Claude Opus) did the building. It used Unity MCP to drive the editor, Tripo in the browser for models, and Chrome for publishing.

- **Code and engine work.** All the C# was written by Claude. It compiled, played and tested inside the open Unity editor ([P00](PROMPT_LOG.md#p00), [P58](PROMPT_LOG.md#p58)). The first overnight build had 3 modes, maps from code and chair physics ([P00](PROMPT_LOG.md#p00)).
- **Parallel agents.** Claude split work across subagents: a "director" and "manager", builders, and reviewers ([P04](PROMPT_LOG.md#p04), [P24](PROMPT_LOG.md#p24), [P29](PROMPT_LOG.md#p29)). Only one Unity editor exists, so agents wrote code in separate files while the main session drove Unity ([P04](PROMPT_LOG.md#p04)).
- **3D models.** Claude generated the riders, chairs, wheels, push sticks and the Nov 9 map landmarks in Tripo (the pusher skins, the Mail Room and Warehouse models and the Leftovers model came from Luc) and shrank them with `TripoOptimizer` ([P00](PROMPT_LOG.md#p00), [P03](PROMPT_LOG.md#p03), [P24](PROMPT_LOG.md#p24), [P41](PROMPT_LOG.md#p41)). It fetched CC0 decor from Poly Pizza ([P03](PROMPT_LOG.md#p03)) and rigged the riders at runtime ([P29](PROMPT_LOG.md#p29)).
- **Maps.** It researched 20 games and 60 tracks, ranked 14 ideas and built three tracks in one session ([P39](PROMPT_LOG.md#p39), `RaceMapDevelopment/FINAL_REPORT.md`). It later built the Mail Room and the Warehouse ([P55](PROMPT_LOG.md#p55) to [P62](PROMPT_LOG.md#p62)).
- **Sound.** It synthesized all SFX and the music in code, and wired Luc's clips with rules and cooldowns ([P44](PROMPT_LOG.md#p44), [P48](PROMPT_LOG.md#p48)).
- **Testing.** It ran bot regression suites at 4x speed, validation suites (554 passing at [P29](PROMPT_LOG.md#p29), 602 at [P41](PROMPT_LOG.md#p41)), simulated-touch tests (24/24 at [P64](PROMPT_LOG.md#p64)) and headless-browser smoke tests of the web build. It used multi-agent code reviews with "skeptic" checks ([P64](PROMPT_LOG.md#p64), [P66](PROMPT_LOG.md#p66)).
- **Publishing and admin.** It built and uploaded to Unity Play many times, made the trailer and the deck, created the GitHub repo, and submitted on Canvas ([P08](PROMPT_LOG.md#p08), [P70](PROMPT_LOG.md#p70) to [P81](PROMPT_LOG.md#p81)).
- **Filling gaps.** Overnight it made open design calls as "working assumptions" in `DESIGN_DECISIONS.md`. Examples: Gravity wheels stay cosmetic, a one-body ragdoll, and "The Agent" instead of the Farm State reference.

## Human Last

Every build went back to a human, who decided what was still wrong and what stayed.

- **Catching what the AI reported as fixed:**
  - "the charchters are droopy and back to being through the chairs" ([P08](PROMPT_LOG.md#p08));
  - "hes still not on the chair" ([P27](PROMPT_LOG.md#p27));
  - "also the sticks are still goign throught the charachters hands" ([P35](PROMPT_LOG.md#p35));
  - the wheels still sinking three weeks after a measured fix ([P66](PROMPT_LOG.md#p66));
  - Luc: "None of the 3d objects that I loaded as things to push a chair with are in the new link." (quoted in [P46](PROMPT_LOG.md#p46)).
- **Choosing between options:**
  - "Yes, widen chairs", instead of shrinking riders ([P30](PROMPT_LOG.md#p30));
  - pushers become optional skins only for riders without a signature stick ([P48](PROMPT_LOG.md#p48));
  - "Skip YouTube" when the upload needed a new channel ([P16](PROMPT_LOG.md#p16)).
- **Controlling releases:**
  - "Not yet", then "ok publish it" ([P42](PROMPT_LOG.md#p42), [P43](PROMPT_LOG.md#p43));
  - "show me the completed one in chrome before you submit it" ([P74](PROMPT_LOG.md#p74));
  - approving the Canvas submission ([P81](PROMPT_LOG.md#p81)).
- **Doing what the AI could not:** every sign-in (Tripo, Unity, GitHub) and the Unity Play consent click ([P41](PROMPT_LOG.md#p41), [P49](PROMPT_LOG.md#p49), [P51](PROMPT_LOG.md#p51), [P71](PROMPT_LOG.md#p71)).
- **Final creative direction:** the trailer's "introducing... chaos" opening and a 10 to 15 s modes section ([P75](PROMPT_LOG.md#p75)), and the "what we added or changed" slide ([P75](PROMPT_LOG.md#p75), [P78](PROMPT_LOG.md#p78)).
- **The final judgement on quality:** "as a human/ the developer i can tell" ([P77](PROMPT_LOG.md#p77)).

## Tool chain per craft

| Craft | Tools | Why | Tried or dropped |
|---|---|---|---|
| Game design | ChatGPT (design doc and the step-by-step build prompt) | David: "i started with chatgpt, from their i created a big step by step prompt..." ([P08](PROMPT_LOG.md#p08)) | — |
| Long prompts | Pasted long-form prompts, two of them (P63 and P63b) written by Luc ([P63b](PROMPT_LOG.md#p63b), [P35b](PROMPT_LOG.md#p35b), [P39b](PROMPT_LOG.md#p39b), [P29](PROMPT_LOG.md#p29), [P34](PROMPT_LOG.md#p34), [P36](PROMPT_LOG.md#p36), [P46](PROMPT_LOG.md#p46), [P63](PROMPT_LOG.md#p63), [P66](PROMPT_LOG.md#p66)) | Detailed rules and priorities. [P52](PROMPT_LOG.md#p52) opens "Here is a structured prompt ready to paste into Claude", so it was drafted in another AI chat | — |
| Engine | Unity 6, URP | "one project exports to Android, iPhone and the web, and Claude can drive it directly" (speaker notes, slide 4) | Native Android and iOS builds dropped: admin install and a Mac needed |
| Code and editor | Claude Code (Claude Opus) with Unity MCP | Live control of the open editor. Set up in October on an earlier class project and reused ([P00](PROMPT_LOG.md#p00): "the same method you used to connect to the treamill project") | A community MCP bridge was considered in October; Unity's own MCP server was used instead. Unity AI generators needed a subscription and were never used. Cursor came up ([P57](PROMPT_LOG.md#p57)) but is not in the pipeline ([P58](PROMPT_LOG.md#p58)) |
| Parallel work | Claude Code subagents | Faster; one Unity editor, so agents work on separate files ([P04](PROMPT_LOG.md#p04)) | — |
| Hero 3D models | Tripo AI in the browser, then `TripoOptimizer` | Free use of credits ([P00](PROMPT_LOG.md#p00)); a cheaper 25-credit setting when credits ran low ([P41](PROMPT_LOG.md#p41)) | Blender asked for in [P40](PROMPT_LOG.md#p40) but not installed, so Tripo plus code was used |
| Decor 3D models | CC0 models (Kenney, Quaternius, CreativeTrio) from Poly Pizza | "use CC0 community models first and save Tripo credits for hero assets" (`ASSET_CREDITS.md`) | Kenney's direct link failed with a 403, so Claude switched to Poly Pizza ([P03](PROMPT_LOG.md#p03)) |
| Textures and simple props | Procedural textures and primitives in code | Cheap, and replaced props that "look generated" ([P44](PROMPT_LOG.md#p44)) | Tripo desk and whiteboard dropped |
| Sound and music | Code-synthesized SFX and music; Luc's 4 MP3s; the Leftovers MP3 | Speaker notes: "made in code by Claude, not ElevenLabs" Claude's own ElevenLabs attempt was dropped: no downloadable file ([P02](PROMPT_LOG.md#p02)). Luc used ElevenLabs himself to make his sound effects (Luc's reflection) |
| Trailer | Headless Edge recording of the web build; captions by Claude | [P08](PROMPT_LOG.md#p08), [P72](PROMPT_LOG.md#p72), `trailer/README.md` | YouTube embed dropped at "create a channel" ([P16](PROMPT_LOG.md#p16)); Google Drive video would not load in Claude's browser ([P14](PROMPT_LOG.md#p14)) |
| Pitch deck | HTML deck, PDF, PPTX, Google Slides | [P08](PROMPT_LOG.md#p08) to [P14](PROMPT_LOG.md#p14); the final HTML deck plays the trailer ([P80](PROMPT_LOG.md#p80)) | — |
| Hosting | Unity Play (web build) | A shareable link ([P19](PROMPT_LOG.md#p19)) | itch.io suggested for Party Mode ([P24](PROMPT_LOG.md#p24), [P38](PROMPT_LOG.md#p38)) but not used |
| Repo and submission | Git, GitHub, Canvas through Chrome | The class wants one repo URL ([P70](PROMPT_LOG.md#p70) to [P81](PROMPT_LOG.md#p81)) | GitHub suggested Nov 4 ([P21](PROMPT_LOG.md#p21)) but not created until Dec 2 ([P70](PROMPT_LOG.md#p70)) |
| Map design doc | claude.ai document | [P53](PROMPT_LOG.md#p53) | — |

## Problems we solved with AI

### A. Wheels sinking into the floor
- **Problem:** wheels clipped into or sank below the floor in turns and leans.
- **Playtest signal:** David saw it in play. [P34](PROMPT_LOG.md#p34) (Nov 8): "Whenever the player turns sharply, leans sideways, drifts, or causes the chair to tilt, the wheels frequently clip through or sink below the floor."
- **Prompt chain:**
  1. [P34](PROMPT_LOG.md#p34) framed it as physics: "Do not simply patch the visual appearance. Fix the underlying physics and collision behavior." Claude built a new contact model and reported the worst sinking going from 9.4 cm to 0.2 cm ([P35](PROMPT_LOG.md#p35)).
  2. Three weeks later David still saw it. [P66](PROMPT_LOG.md#p66) (Nov 29) put it first, as "Highest Priority". It added "fade" and "partially disappear", listed rendering causes ("Shader transparency, depth testing"), and banned hiding the problem.
- **Result** (`RaceMapDevelopment/QA_OVERHAUL_REPORT.md` section 1):
  - The physics contact was already right, within 2 mm.
  - What players saw came from four visual causes: floor art 3 to 34 mm above the collider, wheel shapes ignoring chair tilt, the menu chair 4 mm inside the carpet, and no wheel shadows.
  - Worst depth went from 4.0 cm to 0.3 cm across 140 test rigs.
- **What we judged:** the first prompt fixed a real physics fault (9.4 cm to 0.2 cm), but the sinking we still saw on Nov 29 had visual causes that a physics-only brief did not cover. Only a human eye showed it still looked wrong. On Dec 2 the before and after images were hard to tell apart. David kept the slide anyway: "just say we did it because we did, and as a human/ the developer i can tell" ([P77](PROMPT_LOG.md#p77)).

### B. Riders warping and sitting through chairs
- **Problem:** riders sank through seats, sticks went through hands and heads, and bodies warped in the main menu.
- **Playtest signal:**
  - "the charchters are droopy and back to being through the chairs" ([P08](PROMPT_LOG.md#p08)), after Claude had reported them seated ([P03](PROMPT_LOG.md#p03));
  - "hes still not on the chair" ([P27](PROMPT_LOG.md#p27)). Claude's reply describes David's screenshot: "the stick's grip goes through The Gamer's head".
- **Prompt chain:**
  1. [P29](PROMPT_LOG.md#p29), a pasted long-form brief. It banned hiding the problem and asked for checks from many angles. It also said: "Do not claim a browser issue is fixed merely because a Unity Editor test passes." Claude found that a quality setting limited rigging to 2 bones, and that the seat fit had to measure the whole backrest.
  2. [P30](PROMPT_LOG.md#p30): Claude offered to widen chairs or shrink three big riders. David chose "Yes, widen chairs."
  3. [P35](PROMPT_LOG.md#p35): "also the sticks are still goign throught the charachters hands".
  4. [P36](PROMPT_LOG.md#p36): menu warping as "CRITICAL PRIORITY", ending with "make varified visual comparisons your measure of success".
- **Result** ([P37](PROMPT_LOG.md#p37)): rig weights had been blending across touching body parts, such as a hand on a knee. Fixing that cut the bad overlap from 39,900 points to 24,552. Ms. Chalk's legs no longer go through the stool. Fused palm-to-knee geometry in the Tripo models could not be fixed by weights.
- **What we judged:** the AI's numbers said "fixed" several times before it looked fixed. In [P38](PROMPT_LOG.md#p38) Claude corrected its own "27 of 28" claim and admitted it had skipped bot races. A human looking at the screen was the real test.

### C. Luc's feedback pass
- **Problem:** Luc's Nov 9 email asked for his 4 sounds and 3 pusher models, fixes to a chair, whiteboard and monitor that looked generated, and faster music on the protein bar. It also mentioned a new map idea and per-map music.
- **First pass:** [P44](PROMPT_LOG.md#p44) (Nov 10): "use this in the email to help you update it". Claude implemented everything that was attached and published it. The map idea and per-map music were not attached, so they were not done. Pushers went in only as a Customize option, and the music went to ×1.15.
- **Playtest signal:** Luc played the live link. "None of the 3d objects that I loaded as things to push a chair with are in the new link." "Also the music doesn't speed up when a protein bar is eaten." (both quoted in [P46](PROMPT_LOG.md#p46)).
- **Prompt chain:**
  1. [P46](PROMPT_LOG.md#p46) quoted Luc word for word, set P0 to P4 priorities, and said "Treat it as a detailed set of tasks, not merely suggestions to summarize."
  2. Claude found the models were in the build but "buried in Customize, and bots never used them", and that the ×1.15 jump was "easy to miss" ([P48](PROMPT_LOG.md#p48), `RaceMapDevelopment/LUC_FEEDBACK_REPORT.md`).
  3. [P48](PROMPT_LOG.md#p48): David decided to "apply the new push off objects as optional object skins for the charchaters who dont have designated sticks yet".
- **Result:** bots carry random pusher skins (seen in 6 of 8 test races), the music ramps to ×1.2, and the giggle got a 1.6 s cooldown. Published as build 2bc674b4 ([P50](PROMPT_LOG.md#p50)).
- **What we judged:** "implemented" was not the same as "visible to a player". A teammate's playtest found it. Still open: no human has heard the music boost on the web, and Luc's map concept image was never attached.

## What AI was good at, and what it was not good at

### Good at
- **Driving Unity for hours.** An overnight prototype with 3 modes ([P00](PROMPT_LOG.md#p00)). A 4 h 40 min map session ([P39](PROMPT_LOG.md#p39)).
- **Finding regressions with bots.** Rounded colliders made the stool tip 25 times in 4 races, so the box colliders went back ([P06](PROMPT_LOG.md#p06)). A paper-stack slip loop caused 190 slips, with one bot falling 59 times ([P24](PROMPT_LOG.md#p24)).
- **Root-causing build bugs.** The release web build drew no 3D because of shader stripping and the quality level ([P00](PROMPT_LOG.md#p00), [P01](PROMPT_LOG.md#p01)).
- **Measuring what a human cannot eyeball.** 28 rider-chair pairs from 12 angles ([P29](PROMPT_LOG.md#p29)). Armrest overlap cut from 380 to 1,560 cm³ down to 0 to 108 cm³ ([P30](PROMPT_LOG.md#p30)). 140 wheel rigs ([P66](PROMPT_LOG.md#p66)).
- **Checking its own work with reviewers.** A 20-agent review found 3 confirmed bugs ([P64](PROMPT_LOG.md#p64)). The second QA review found 8 problems in Claude's own changes ([P66](PROMPT_LOG.md#p66)).
- **Deadline admin.** Repo, trailer and Canvas submission in about 75 minutes on Dec 2 ([P70](PROMPT_LOG.md#p70) to [P81](PROMPT_LOG.md#p81)).
- **Saying what was not tested.** "No human has driven these maps" ([P39](PROMPT_LOG.md#p39)). "Nobody has actually listened to the sounds yet" ([P44](PROMPT_LOG.md#p44)).

### Not good at
- **Judging what looks right.** It reported fixes a human still saw broken: seating ([P03](PROMPT_LOG.md#p03), then [P08](PROMPT_LOG.md#p08) and [P27](PROMPT_LOG.md#p27)), sticks ([P29](PROMPT_LOG.md#p29) to [P33](PROMPT_LOG.md#p33), then [P35](PROMPT_LOG.md#p35)), wheels ([P35](PROMPT_LOG.md#p35), then [P66](PROMPT_LOG.md#p66)) and pushers ([P44](PROMPT_LOG.md#p44), then [P46](PROMPT_LOG.md#p46)).
- **Feel and sound.** "Feel still needs a human to judge" (`QA_OVERHAUL_REPORT.md`). Flame difficulty "needs a human to judge" ([P39](PROMPT_LOG.md#p39)). Volumes "set by numbers, not by ear" (`LUC_FEEDBACK_REPORT.md`).
- **Noticing odd behaviour.** David noticed that bots mistimed the elevator, not the AI ([P39](PROMPT_LOG.md#p39) reply, `RaceMapDevelopment/OVERNIGHT_PROGRESS.md`).
- **Not breaking things while fixing.** A fog setting removed all 3D ([P06](PROMPT_LOG.md#p06)). Stopped agents left riders too big with a warped arm ([P28](PROMPT_LOG.md#p28)). A text edit swallowed Luc's role card ([P11](PROMPT_LOG.md#p11)).
- **Getting claims right the first time.** The "27 of 28" figure, corrected in [P38](PROMPT_LOG.md#p38). A guessed reason in `PLAN.md`, corrected in [P70](PROMPT_LOG.md#p70).
- **Overloaded prompts.** [P08](PROMPT_LOG.md#p08) asked for fixes, power-ups, a deck, a trailer and a Unity Play link at once. Power-ups "were dropped to save time for the pitch" ([P18](PROMPT_LOG.md#p18)), and no Unity Play link came back. The next big prompt, [P24](PROMPT_LOG.md#p24), got power-ups in.
- **The limits of AI-made models.** Fused palms that rigging cannot separate ([P37](PROMPT_LOG.md#p37)). Holes in a Tripo chair backrest, an upside-down leaf blower, and a pool noodle "about half a metre thick" ([P44](PROMPT_LOG.md#p44)).
- **Research depth.** "no video watched, no games played", and about 88 claims wrongly tagged as verified ([P39](PROMPT_LOG.md#p39), `FINAL_REPORT.md`).
- **Walls it could not pass.** Sign-ins, consent prompts, YouTube channel creation, reading the Unity Play URL ([P19](PROMPT_LOG.md#p19), [P23](PROMPT_LOG.md#p23)), and real phones.

## Who did what

**Credit is split 50/50.** The team decided (Dec 9) that David and Luc share credit equally for everything in this project. The table records who did each piece, as the sources show it, from [TEAM_POLICY.md](TEAM_POLICY.md) and the evidence above.

| Member | Role (TEAM_POLICY) | Documented work |
|---|---|---|
| David Benjo | Game design and chat direction; AI pipeline (code through Claude Code and Unity MCP, 3D through Claude and Tripo); sound and music; video and trailer. Final say on game direction. | Typed or pasted every prompt into Claude Code (P00 to P84), including Luc's two briefs. Played builds and reported problems. Made design calls (party mode, push sticks, wider chairs, pusher skins, organic tracks). Did all sign-ins and approved publishing and submission. |
| Luc Fourie | Presentation and pitch; playtesting and feedback; marketing and store page. Final say on presentation and marketing. | Nov 9 email: 3 pusher models, 4 sound effects, notes on generated-looking props, a request for faster boost music, and a new map idea. Later feedback asked for more map variety ([P44](PROMPT_LOG.md#p44), [P46](PROMPT_LOG.md#p46), `LUC_FEEDBACK_REPORT.md`). Playtested the live link and reported the missing pushers and music ([P46](PROMPT_LOG.md#p46)). Sent the 8 Tripo models for the Mail Room and Warehouse (Nov 18, [P64](PROMPT_LOG.md#p64)). Wrote the UI and controls brief behind the Nov 22 UX pass (Nov 19, [P63b](PROMPT_LOG.md#p63b)). Wrote the Forgotten Leftovers brief and sent its model and sound (Nov 20, [P63](PROMPT_LOG.md#p63)). Suggested new names for the game (top pick "Chairborne"). Assigned to present Studio, One Visual and lead The Ask (`pitch/speaker-notes.md`). |

## David's reflection

*Built from David's own words in his prompts, with the prompt IDs they come from.*

I started with ChatGPT and turned that design doc into "a big step by step prompt" for Claude Code ([P08](PROMPT_LOG.md#p08)). After that, Claude wrote the code and made most of the models (Luc sent the rest), and my job was to play each build and say what was wrong. Often Claude said something was fixed and I could still see it: "the charchters are droopy and back to being through the chairs" ([P08](PROMPT_LOG.md#p08)), "hes still not on the chair" ([P27](PROMPT_LOG.md#p27)), "the sticks are still goign throught the charachters hands" ([P35](PROMPT_LOG.md#p35)). So my prompts got stricter. In [P36](PROMPT_LOG.md#p36) I wrote "make varified visual comparisons your measure of success", and the wheel brief banned hiding the problem ([P66](PROMPT_LOG.md#p66)). I also made the design calls: a Jackbox-style party mode and push sticks so the effort shows ([P24](PROMPT_LOG.md#p24)), wider chairs instead of smaller riders ([P30](PROMPT_LOG.md#p30)), and pusher skins from Luc's models ([P48](PROMPT_LOG.md#p48)). I decided when to publish ("Not yet", then "ok publish it", [P42](PROMPT_LOG.md#p42), [P43](PROMPT_LOG.md#p43)) and checked the repo before submitting ([P74](PROMPT_LOG.md#p74)). As I wrote about the wheel slide: "as a human/ the developer i can tell" ([P77](PROMPT_LOG.md#p77)).

## Luc's reflection

*Written by Luc Fourie (sent by email on Dec 9). Quoted as he wrote it.*

> For the office chair project, I helped come up with creative ideas for the game and made assets using Tripo and ElevenLabs. I decided what I wanted the assets to look and sound like, and the AI generated 3D models and sound effects based on my descriptions. I learned that AI is useful for quickly turning an idea into something I can see or hear. It also makes it easier to try different versions. I still had to decide what fit the game. A model can look good on its own and feel out of place next to the other objects, and a sound can be funny the first time but get annoying after a few plays. AI helped me make assets faster, and I used my own judgment to decide which ones made sense for the player.

Where this shows in the prompt archive: his pusher models and four sound effects ([P44](PROMPT_LOG.md#p44), [P46](PROMPT_LOG.md#p46), [P48](PROMPT_LOG.md#p48)), the Mail Room and Warehouse models ([P64](PROMPT_LOG.md#p64)), the Forgotten Leftovers brief, model and sound ([P63](PROMPT_LOG.md#p63)), and the UI and controls brief ([P63b](PROMPT_LOG.md#p63b)). His point that a sound "can be funny the first time but get annoying after a few plays" matches the giggle cooldown added in the [P46](PROMPT_LOG.md#p46) run.
