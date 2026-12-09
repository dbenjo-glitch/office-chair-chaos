# Office Chair Chaos

**AME 294 Games and AI · Capstone final game submission (Dec 2, 2026)**

| | |
|---|---|
| **Studio** | Teletubbies |
| **Members** | David Benjo, Luc Fourie |
| **Credit** | Split 50/50 between David Benjo and Luc Fourie (team decision, Dec 9) |
| **Game** | Office Chair Chaos |
| **Play in a browser** | **https://play.unity.com/en/games/00b46960-0535-4b1e-8c80-8c7c4f690df7/webgl** (desktop or phone, landscape) |
| **Trailer** | [`trailer/office_chair_chaos_trailer.mp4`](trailer/office_chair_chaos_trailer.mp4) (48 s, real gameplay) |
| **What we changed, and why** | [`PLAN.md`](PLAN.md) |
| **Design** | [`GDD.md`](GDD.md), [`DESIGN_DECISIONS.md`](DESIGN_DECISIONS.md) |
| **Write-up (Dec 9)** | [`REPORT.md`](REPORT.md): Part 1 Game Design Document (the shipped game), Part 2 Human Reflections |
| **Prompt archive** | [`PROMPT_LOG.md`](PROMPT_LOG.md) (every prompt P00 to P84, with full long prompts in [`docs/prompt-archive/`](docs/prompt-archive/)) |
| **Pitch (round 1)** | [`pitch/`](pitch/) (deck PDF and PPTX, speaker notes, poster) |

A mobile physics comedy game: race, joust and play hot potato on office chairs. You paddle the chair along with a push stick, fight the wobble, and fall out spectacularly.

### How to play (60 seconds)

1. Open the play link above. On a phone, hold it sideways.
2. Tap **LEARN TO PLAY** for a one-minute guided tutorial, or **QUICK RACE** to jump straight in.
3. **Push** to paddle forward, **steer**, and **brake** before corners. Watch the **WOBBLE** meter: if it says TIPPING!, ease off or lean into the turn, or you'll be thrown off the chair.
4. Grab cardboard **item boxes** for power-ups (paper stack trap, homing pen, protein bar, Forgotten Leftovers gas boost) and tap **ITEM** to use one.
5. Finish first. **OTHER MODES** has Chair Jousting (first to 3 knockouts; press BRACE just before the lances meet) and Hot Seat (pass the overheating seat by bumping someone).

| Action | Touch | Keyboard | Gamepad |
|---|---|---|---|
| Push | Hold **PUSH** | W / Space | Right trigger |
| Steer | Left stick | A / D | Left stick |
| Brake | **BRAKE** or stick down | S | Left trigger |
| Lean | **< LEAN / LEAN >** (automatic on the Simple preset) | Q / E | Shoulders |
| Use item | **ITEM** | X / Left Shift | East button |
| Brace (Joust) | **BRACE** | F | South button |
| Reset | Hold **RESET** | R | North button |
| Pause | **II** | Esc | Start |

**Run it locally instead:** open the project in Unity 6000.6.7f1 (URP) and press Play in `Assets/Scenes/Main.unity`. Builds are not stored in this repository; use the play link above, or build with **Tools ▸ Office Chair Chaos ▸ Build WebGL / Build Windows**.

**What's in the game now:**
- 6 race tracks: Overtime Circuit, Hot Desking, Last Slice, Afterparty, The Mail Room, The Warehouse.
- 3 modes plus Training: Chair Racing (you and 3 bots), Chair Jousting and Hot Seat.
- Customize: 7 riders, 4 chairs (mesh office chair, gaming chair, plush recliner, wooden bar stool), 7 wheel sets and push sticks. Chair Points buy wheels.
- Party Mode, where phones are the controllers. It needs a self-hosted copy of the web build (see *Host a party* below); the Unity Play link doesn't serve the phone controller page.

**Repository map:**
- `Assets/OfficeChairChaos/`: the game (scripts, data, models, audio).
- `Assets/OfficeChairChaos/Editor/`: build tools and the automated test harnesses.
- `RaceMapDevelopment/`: map research, design reports, playtest results and the QA reports (`UX_PASS_REPORT.md`, `QA_OVERHAUL_REPORT.md`, with before and after screenshots in `RaceMapDevelopment/evidence/qa/`).
- `docs/`: earlier repair briefs and screenshots.

---

*The sections below are the original project README, kept for reference. Some details predate the final build.*

Built overnight from the design doc *Office Chair Chaos: Game design and Unity implementation guide* (v1.0, Nov 3 2026).

- **Engine:** Unity 6000.6.7f1, URP (Mobile renderer asset available), new Input System, uGUI
- **Target:** mobile, landscape, touch controls (keyboard and gamepad also work in the editor)
- **Entry scene:** `Assets/Scenes/Main.unity`. Press Play.

## What's playable

| Mode | Rules (design doc section 4, all marked as proposals) |
|---|---|
| **Chair Racing** | You + 3 bots, 3 laps of the *Overtime Circuit* office loop. Ordered directional checkpoints, wrong-way warning, recovery at the last checkpoint with a +2 s penalty, 30 s finish window then DNF. Power-up boxes on the track (see below). |
| **Chair Jousting** | 1v1 vs a bot in *Conference Clash*, first to 3. Padded lance with a standardized reach; hit strength comes from closing speed. BRACE (0.35 s window, 2 s cooldown) halves an incoming hit. Double knockout and 30 s timeout are draws; two timeouts in a row start sudden death on a shorter lane. |
| **Hot Seat** | 4-player contact tag in *Break Room Panic*. Bump someone to pass the overheating seat. 25 s timer that is preserved on transfer; expiry eliminates the holder. 1 s transfer cooldown, 1.5 s return immunity, expiry beats a same-tick transfer, falls keep the hazard. Eliminated players spectate. |
| **Training** | Push, steer, brake, lean, wipe out, recover. |
| **Party Mode** | Jackbox-style: one screen runs the game, and up to 4 phones join as controllers by scanning a QR code. Race, Hot Seat or Joust. It is not online multiplayer. See *Host a party* below. |

Also included:

- Main menu, and a customize/loadout screen with a 3D turntable preview: 7 characters, 4 chairs, 7 cosmetic wheel sets.
- An earnable **Chair Points** economy: 100 per match, +25 for the first win per session, 20 for training, granted once per match ID.
- Wheel purchases.
- Settings: bot difficulty, sound, reduced camera shake, vibration.
- Pause, results (with confetti when you win, and your best race time), and rematch.
- A "NEW? START HERE" badge on Training until your first match.
- Wipeout quips, camera shake and phone vibration when you're thrown out of your chair. The "ram rule" means a much faster chair hitting you hard can throw you out; bracing helps.
- **Push sticks:** every rider paddles off the floor with a stick, like a gondola pole, so you can see the effort behind each push. Ms. Chalk has a pointer hand on a black rod, Sir Roundtable a jousting lance, Big Dave an extendable reacher-grabber, and everyone else a broom-handle pole. More ideas are in `docs/IDEAS.md`.
- **Race power-ups** in cardboard boxes (hold one at a time):
  - **paper stack:** dropped behind you, it stays for 25 s (at most 4 on the track), and anyone who rides over it fast slips off;
  - **pen:** thrown forward, it homes in on the rider ahead for 5 s, and a hit knocks them off;
  - **protein bar:** a 2 s speed boost.
- A procedural chiptune music loop and synthesized sound effects (placeholders, replaceable without code).

## Try it without opening Unity

- **Play link (Unity Play):** the newest link is written to `Logs/play_url.txt` when the lead publishes. The page now fills the whole browser window at any size; the old link used Unity's fixed 960x600 page, which squashed and cropped the game. A corner button goes fullscreen. A phone held upright is asked to rotate.
- **Windows:** double-click `Builds/Windows/OfficeChairChaos.exe` (keyboard, mouse or gamepad; click the on-screen buttons to try the touch layout).
- **Browser / phone browser:** `Builds/WebGL` needs to be served over HTTP, not opened as a file. From the project folder run `npx http-server Builds/WebGL -p 8080` (or any static server), then open `http://localhost:8080`. A phone on the same Wi-Fi can open `http://<your-PC-IP>:8080`. It shows a choice between **JOIN A PARTY** and **PLAY ON THIS DEVICE** (touch controls, landscape). To host a party from this local build, open the host tab at `http://<your-PC-IP>:8080` as well, not `localhost`. The QR code and join link point at the same address the host page was opened from, and a phone cannot reach the PC's `localhost`. The Unity Play link does not have this problem.

## Host a party

1. Open the play link on a **laptop or desktop browser** (Chrome or Edge) with a keyboard or mouse. For a TV, plug the laptop into the TV with HDMI or cast the tab; smart-TV browsers are not tested and may not run the game. Click **PARTY MODE** on the main menu.
2. The lobby shows a big **4-letter room code** and a **QR code**. Friends scan the QR with their phone camera. They can also open the play link on their phone, tap **JOIN A PARTY** and type the code.
3. On the phone, type a name, pick a character and tap **READY**. Up to 4 phones can join. The phone only loads a small controller page, never the 70 MB game.
4. On the host screen, pick **Race**, **Hot Seat** or **Joust**, choose whether bots fill the empty seats, and press **START**.
5. After each match everyone goes back to the lobby, and the winner gets a win next to their name. Phones that drop reconnect by themselves with the same name.

How it looks: Race uses split screen (left/right for 2 players, a 2x2 grid for 3-4 players). Joust and Hot Seat use one arena camera that keeps everyone in frame. Joust takes the 2 players who have jousted the least.

**Phone controller:** a steering pad under the left thumb (drag left/right; it springs back), a big **PUSH** (hold), **BRAKE**, **BRACE**, **LEAN L / R** and **USE ITEM** (only shown when you hold an item). The top shows your place or status ("2nd - Lap 2/3", "HOT SEAT: 4s"). The phone flashes red and vibrates when you get thrown off.

**Good to know:**
- Phones connect straight to the host browser tab (PeerJS, WebRTC). Both the host and the phones need internet. Some school or venue Wi-Fi blocks these peer links; a phone hotspot is the fallback.
- Hosting from a local build: open the host page at your PC's IP address, not `localhost`, or the QR code will point phones at an address they cannot reach (see "Browser / phone browser" above). The lobby shows a warning when it is opened on `localhost`.
- Keep the host tab open and on screen. The game keeps running if the tab only loses focus (a host who clicks into another window doesn't freeze everyone), but browsers stop drawing a minimised tab or one behind another tab, and the match pauses until it is visible again.
- Party Mode only runs in the web version. In the editor or the Windows build, the lobby says so and offers **ADD TEST PHONE**, which adds simulated (bot-driven) players so the whole flow can be tested without phones.

## Controls

| Action | Touch | Keyboard | Gamepad |
|---|---|---|---|
| Push (paced stick strokes) | Hold **PUSH**, or stick up | W / Space / ↑ | Right trigger |
| Steer | Left virtual stick | A / D | Left stick |
| Brake, then reverse | **BRAKE** or pull the stick down | S | Left trigger |
| Lean | **< LEAN / LEAN >** | Q / E | Shoulders |
| Brace (Jousting) | **BRACE** | F | South button |
| Use item (Racing) | **ITEM** (shown while you hold one) | X / Left Shift | East button |
| Reset (legal recovery) | **RESET** | R | North button |
| Pause | **II** | Esc | |

## How the chair works (design doc section 3)

`ChairMotor` is a single dynamic Rigidbody with 4-6 raycast caster supports (spring + damper), caster friction inside a friction cone, and paced push impulses (70 N·s every 0.42 s for the mesh chair) that alternate left and right. Pushes only happen with the chair on the floor and fade near a soft speed limit. On screen, each accepted push is one stroke of the rider's push stick: the tip plants on the floor behind and beside the chair and sweeps back. Steering, lean and an upright assist are bounded torques; nothing teleports the chair or sets its velocity. A filtered wobble meter (green, yellow, red) warns before tipping. The occupant ejects after tilting past ~55° for 0.3 s (the bar stool: 52° for 0.35 s, wobble warning at 26°), on a hard hit against a wall or prop (a full-speed wall slam does it; the threshold is per chair: stool 2.2, mesh/gaming 2.6, recliner 3.4 m/s of velocity change), when rammed by a much faster chair (the ram rule, which bracing resists), or when hit by a pen or slipping on a paper stack. The character is then thrown as a physics body that inherits the chair's motion (a stand-in for a jointed ragdoll) and is re-seated by the mode's recovery rule. The protein bar raises the push strength and the speed limit for 2 s (`ChairMotor.boostMultiplier`).

Characters, wheels and push sticks are cosmetic only. Chairs carry all the handling differences (`Assets/OfficeChairChaos/Data/Chairs/*.asset`, tune them live).

## Art and audio

- **3D models:** 4 chairs, 7 characters and 10 props (desk, water cooler, plant, vending machine, copier, fridge, traffic cone, wet-floor sign, padded jousting lance) were generated in Tripo for this project, then simplified for mobile. The raw files are about 2M triangles with 4K textures. The mesh chair used Tripo Retopology (10k triangles); the rest were simplified in-editor with Unity's built-in `MeshLodUtility` to 3-14k triangles with 512-1024 px textures. See `Editor/TripoOptimizer.cs`. Raw GLBs are not in the project.
- **Push sticks:** 3 more Tripo models (`stick_pointer`, `stick_grabber`, `stick_broom`, about 5k triangles each), plus the reused lance for the knight. In every stick mesh the floor tip sits at the local origin and the shaft runs up +Y. `StickLineup.Show()` in Play mode lines them all up.
- **Teammate assets:** Luc Fourie sent the 3 pusher models, 4 sound effects, the 8 Mail Room and Warehouse models, and the Forgotten Leftovers model and sound. See `ASSET_CREDITS.md`.
- **Power-ups:** the item boxes and paper stacks reuse the CC0 `d_box_closed` and `d_papers` decor, and the pen and protein bar are built from primitives.
- Tripo exports face different directions, so each chair and character asset has a `visualYaw` / `modelYaw` that was set by eye from a lineup (`Lineup.Show()` in Play mode).
- **Missing models fall back** to code-built placeholder shapes automatically, so nothing breaks if a prefab is removed.
- **Audio:** placeholder sounds are synthesized in code (`Sfx.cs`). Drop real clips into `Assets/OfficeChairChaos/Audio/` named `<id>_anything.wav/mp3` (ids: push, squeak, crash, thud, hit, beep, go, alarm, boom, pass, cheer, coin, click, music) and run **Tools ▸ Office Chair Chaos ▸ Relink Models And Audio**.

## Editor tools

- **Tools ▸ Office Chair Chaos ▸ Setup Everything**: layers (Chair, Ragdoll), landscape-only player settings, content assets, materials, the Main scene and build settings. Idempotent; it keeps your tuning.
- **Tools ▸ Office Chair Chaos ▸ Relink Models And Audio**: picks up `Models/<id>.prefab` and audio by file name.
- **Tools ▸ Office Chair Chaos ▸ Build WebGL / Build Windows**: each build pins its own quality level (WebGL on Mobile, Windows on PC) and uses the custom full-window web page (`Assets/WebGLTemplates/OCC`).
- **`PlayPublish.BuildAndPublish()`**: builds WebGL, uploads it to Unity Play, and writes the new link to `Logs/play_url.txt` (and to the console as `[OCC PLAY URL]`).
- **Tools ▸ Office Chair Chaos ▸ QR Self Test**: checks the built-in QR encoder against known patterns.
- **Playtest harness**: `PlaytestRunner.Run(GameMode.Race, 3, 4f)` puts a bot in the player's seat and runs matches back to back. It logs results and stuck spots and never touches the real save.

## Not done yet / known limits

- **No native phone build yet:** the Android and iOS build modules aren't installed in Unity Hub (installing them needs an admin prompt). Add *Android Build Support* (with OpenJDK and SDK/NDK) to 6000.6.7f1 in Unity Hub, then use File ▸ Build Profiles ▸ Android. Landscape lock, bundle ID `com.tunacanstudios.officechairchaos`, and the Mobile quality level are already set. iOS needs a Mac or a cloud build. Until then, the WebGL build runs in a phone browser.
- **Party Mode** needs the web build and internet on every device, and it hasn't been tested with 4 real phones yet (see `TEST_REPORT.md`).
- Ragdoll is a single tumbling body, not a jointed skeleton. Characters are auto-skinned at spawn to a few bones (pelvis, spine, head, belly) with procedural push, lean and wobble motion; there is no hand-made rig yet.
- Gravity wheels are cosmetic only. The real zero-gravity rules are an unresolved design decision (doc section 3), and the UI says so.
- Online multiplayer, expansion roster (C08-C17, H05-H12, W08-W15) and progression beyond wheel unlocks are out of scope for this prototype. Party Mode is local: everyone plays in the same room on one screen.
- "The Agent" (C01) is an original insurance-agent design standing in for the Farm State reference, per the doc's legal notes.
