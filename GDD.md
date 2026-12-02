# Office Chair Chaos: Game Design Document (one page)

**Studio:** Teletubbies (David Benjo, Luc Fourie). ASU AME 294 "Games and AI", Capstone.
**Platform:** Mobile, landscape, touch. Unity 6, URP. Also playable as WebGL and Windows builds, plus a party mode where phones are the controllers.

## One sentence
Race your way through the office, and battle it out in jousting and hot potato.

## Core loop
**Push, steer, lean, and don't fall off.** You ride an office chair and paddle it along with a push stick, planting it on the floor like a gondola pole, so you can see the effort behind every push. The physics fight back: you wobble, tip over and get launched. Play a match, earn Chair Points, unlock wheels and chairs, then play again.

**Modes**
- **Chair Racing:** 3 laps of the Overtime Circuit against 3 bots, with power-up boxes on the track.
- **Chair Jousting:** 1v1 with a padded lance, first to 3 unseats. BRACE halves an incoming hit.
- **Hot Seat:** hot potato for 4 players. Bump someone to pass the overheating seat. Whoever holds it when the 25 s timer runs out is eliminated.
- **Training:** push, steer, brake, lean, wipe out and recover.
- **Party Mode (Jackbox-style, not online multiplayer):** one laptop runs the game (on its own screen, or on a TV over HDMI or casting) and shows a room code and a QR code. Up to 4 friends scan it, and each phone becomes a controller (the phone never downloads or draws the game). Pick Race, Hot Seat or Joust in the lobby. Bots can fill the empty seats in Race and Hot Seat; Joust picks the 2 players who have jousted least. Race uses split screen, and Joust and Hot Seat use one arena camera that keeps everyone in frame. The lobby counts wins between matches.

## Controls (touch)
| Control | Action |
|---|---|
| Left virtual stick | Steer and brake |
| PUSH | Plant the push stick and shove (paced strokes) |
| BRAKE | Slow down |
| LEAN left / right | Shift your weight to fight the wobble or take corners |
| BRACE | Joust guard (short window, cooldown) |
| ITEM | Use the held power-up (Racing only, hidden when you have none) |
| RESET | Recover to the last checkpoint |
| Pause | Pause menu |

**Party controller (phone):** a steering pad under the left thumb, a big PUSH button, BRAKE, BRACE, LEAN L/R and USE ITEM. The phone shows your place or status, and it flashes red and buzzes when you get thrown off.

## Power-ups (Racing)
Cardboard item boxes sit in rows of 3 across the track at a few points on each lap. A box comes back 6 s after someone takes it, and you can hold one item at a time. Leaders mostly get paper; the back of the pack mostly gets pens and protein.
- **Paper stack:** dropped behind you, and it stays all race. Anyone who rides over it fast slips and falls off.
- **Pen:** thrown forward. It homes in on the rider directly ahead for 5 s (it can miss), and a hit knocks them off.
- **Protein bar:** a 2 s speed boost.

## Push sticks
Every character has a stick. Ms. Chalk has a pointer hand on a black rod, Sir Roundtable a jousting lance, Big Dave an extendable reacher-grabber, and everyone else a broom-handle pole for now. The stick plants on the floor behind the chair, sweeps back on each push, then swings forward again. When idle, the rider rests it across their lap. Sticks are cosmetic, like characters and wheels. More stick ideas for each character are in `docs/IDEAS.md`.

## Reward / Damage / End
- **Reward:** win races and rounds and earn **Chair Points** (100 per match, +25 for your first win each session) to unlock 7 characters, 4 chairs and 7 wheel sets. Plus the laugh of a good wipeout.
- **Damage:** tip over, get hit by a pen, or slip on a paper stack, and you are ejected. That costs **+2 s** in a race, the **round** in jousting, or the **game** in Hot Seat.
- **End:** finish 3 laps (Racing), land 3 unseats first (Jousting), or be the last one holding a cool seat (Hot Seat). A party race ends when every phone player has finished, or 20 s after the first one does.

## Target player
Mobile players aged 6 to 25. They download because the idea is funny. They stay because it is genuinely fun to play, and they bring it out at parties because everyone can join from their own phone.

## Art direction
Chunky, stylized cartoon 3D in a warm, well-lit office. Tripo AI generated the characters, chairs, wheel sets, office props and push sticks, which we then optimized for phones. CC0 community decor from Kenney and Quaternius (via Poly Pizza) fills in the rooms and supplies the item boxes. See `ASSET_CREDITS.md`.

## Sound direction
Bright, comedic and arcade-like. Claude synthesized every sound effect and the trailer music in code. We tried ElevenLabs but did not use it. The in-game music is a procedural chiptune loop.
