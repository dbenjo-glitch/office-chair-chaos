# Idea log

Ideas we want to keep but haven't built yet. Nothing here is a promise. When an idea ships, move it into `GDD.md` and note the date here.

## Push sticks

**Why:** a chair that rolls forward with nobody visibly pushing looks like it is moving "by nothing". From the Party Update (Nov 5, 2026) every rider holds a stick and paddles off the floor with it, like punting a gondola: plant the tip behind and beside the chair, shove back, lift, swing forward, repeat. Every push the player makes now has a visible effort behind it.

**Rule of thumb:** sticks are cosmetic, like characters and wheels (the fairness model in `DESIGN_DECISIONS.md`). The "twist" on each idea below is a visual gag first. A gameplay twist would only go in as a small side-grade, or behind an optional party rule, and would need a bot A/B run before it ships.

### In the game now (Party Update)
| Character | Stick | Model | Notes |
|---|---|---|---|
| Ms. Chalk (C04) | Pointer hand on a black rod | `Models/stick_pointer.prefab` (Tripo) | The white glove hand is the floor tip, so she "points" at the floor on every stroke. |
| Sir Roundtable (C05) | Jousting lance, held like a punt pole (the user's reference: the lance the Prince carries in Clash Royale; ours is our own model) | `Models/lance.prefab` (Tripo, reused) | In Jousting the padded joust lance takes over. |
| Big Dave (C02) | Extendable reacher-grabber | `Models/stick_grabber.prefab` (Tripo) | The claw is the tip and grabs the floor on each stroke; the red trigger is the top. |
| Everyone else | Plain broom-handle push pole | `Models/stick_broom.prefab` (Tripo) | Placeholder until each character gets their own. |

If a model is missing the game builds a primitive version of the stick, so nothing breaks.

### Candidates per character
Pick one or two per character for the next pass. The user's own examples are marked **(user)**.

**The Agent (C01), insurance agent**
- Clipboard on a pole: the clipboard is the paddle blade, and a page flutters off on hard pushes.
- Folding umbrella, closed: it pops open as an air brake when you hold BRAKE.
- Giant rolled-up policy document: it unrolls a little more every lap, and the fine print trails behind.
- Telescoping tape measure: it shoots out on the stroke and snaps back with a zip sound.
- "WE'VE GOT YOU COVERED" yard sign on a stake: the sign spins when you turn hard.
- Extra-long pen on a chain: the chain rattles on every push.
- Mop: leaves a short wet streak, and the matching "wet floor" sign pops up behind you.

**Big Dave (C02)**
- Extendable reacher-grabber **(user)**: the jaws snap shut on the floor with each stroke.
- Back-scratcher: he scratches his back with it between pushes when idle.
- Pizza peel: a slice slides off on a big crash.
- Footlong sub on a skewer: he takes a bite on every lap.
- Extra-long BBQ tongs: they click twice per stroke.
- TV remote taped to a broom handle: pressing it "changes channel" (a quip pops up).
- Fishing rod with a donut on the line: the donut swings ahead of him like a carrot.
- Golf club (a putter): a tiny "fore!" quip when he passes someone.

**The Salaryman (C03)**
- Closed black umbrella: opens as a parasol and he naps under it on the results screen.
- Rolled-up newspaper: it slowly falls apart over the race.
- Keyboard on a pole: the keys clack on every stroke, and a "Ctrl+Z" quip pops up when he is reset.
- Train hand-strap on a pole: he hangs off it half-asleep while idle.
- Pillow on a stick: zero effort, maximum comfort; he dozes when stopped.
- Giant fountain pen: leaves an ink signature on the floor at the finish line.
- Coffee pot on a pole: it sloshes harder the faster he goes.
- Selfie stick: he takes a deadpan photo when he wins.

**Ms. Chalk (C04), schoolteacher**
- Pointer hand on a black rod **(user)**: in the game now.
- Giant pencil: the graphite tip draws a faint line on the floor, and an eraser on top "erases" it on RESET.
- Yardstick: it shows a "3.2 m!" tag on big pushes.
- Chalkboard eraser on a pole: a puff of chalk dust on every stroke.
- Whiteboard marker on a pole: leaves a short colored trail in her class color.
- Her chameleon's tongue: it shoots out, sticks to the floor and pulls her along (best gag, needs a custom animation).
- Hall pass on a stick: the "PASS" tag flips when she overtakes.
- Ruler with a bell on top: the bell rings on every lap.

**Sir Roundtable (C05), knight**
- Jousting lance, like the Prince's in Clash Royale **(user)**: in the game now.
- Banner pole with his family crest: the flag streams out at speed.
- Rubber halberd: it wobbles like jelly on every stroke.
- Turkey leg on a spear: he takes a bite when idle.
- Sword in its scabbard, used like a ski pole: it clanks on the floor.
- Herald's trumpet on a pole: it toots on GO and on a win.
- Mop with a helmet plume tied on: he calls it "the mop-lance".
- Pool cue: he "pockets" a rival on a Hot Seat pass.

**The Loser (C06), rugby player**
- Corner flag pole: the flag snaps sharply in hard turns.
- Rugby ball on a stick: he spikes it on the finish line.
- Hockey stick: the blade scrapes and throws a few sparks on big pushes.
- Cricket bat on a pole: a "howzat?" quip after a ram.
- Foam finger on a pole: it reads "#1" while he leads and "LOSER" when he doesn't.
- Kicking tee on a stick: he tries a kick at the finish and misses.
- Rowing oar: double-side strokes, like a canoe.

**The Gamer (C07)**
- Keyboard on a pole: RGB keys light up on each push, faster with speed.
- Giant arcade joystick: the ball top wiggles with his steering.
- Selfie stick with a ring light: it streams his wipeouts ("chat is spamming F").
- Guitar-controller neck: the colored buttons flash in time with the music.
- Glowing RGB tube: it cycles colors, and its glow fades while he waits to be re-seated.
- Microphone boom arm: he trash-talks (a quip) when he passes someone.
- Energy drink cans taped into a pole: one can falls off per lap.

### Any character (shared or unlockable)
- Mop: leaves a wet streak (pairs with the wet-floor sign prop).
- Plunger: it "thwucks" onto the floor and pops off with a sound.
- Paint roller: leaves a paint stripe in the player's party color, so you can see the race lines afterwards.
- Golf club: switches to a putter grip for tiny pushes at low speed.
- Ski poles: two short sticks, one per hand, for a double stroke.
- Canoe paddle: a wide blade with a splash puff on carpet.
- Umbrella: opens as a brake, closes on a push.
- Telescoping antenna: it extends with speed and boings back on a crash.

### Open questions
- Unlocks: sell sticks for Chair Points next to wheels, or tie one to each character's first win?
- Should a stick change the push rhythm (a long lance = slow, big strokes; a pencil = quick, short ones) without changing the pushing force?
- Party mode: let each phone pick its stick in the lobby once there is more than one per character.
- Model budget: about 5k triangles per stick, with the floor tip at local (0,0,0) and the shaft along +Y (the convention used for the first three). Use CC0 community models first where they fit, and save Tripo credits for character signature sticks.
