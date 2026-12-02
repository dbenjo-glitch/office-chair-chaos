# Design decisions taken overnight (all reversible)

The design doc marks most rules as proposals and lists five open decisions. You asked me to assume what I needed, so these are the working assumptions in the prototype. Each one is easy to change.

| Doc decision | What the prototype does | Where to change it |
|---|---|---|
| 1. Gravity Wheels | Cosmetic only (floating particles). The wheel's description and the shop note say "COSMETIC PREVIEW - zero gravity is an unresolved design decision". No zero-gravity modifier was built. | `DefaultContent.Wheels()` / W07 asset |
| 2. Platform | **Mobile** (your instruction overrides the doc's Windows proposal): landscape only, touch controls, safe-area UI, 60 fps cap. Keyboard and gamepad still work for testing. | `OCCSetup.Player()` |
| 3. Player count | Solo: 1 human + bots (3 in Racing and Hot Seat, 1 in Jousting). Party Mode (Nov 5): up to 4 humans on one screen, each using a phone as the controller. Bots can fill the empty seats in Racing and Hot Seat; Jousting stays 1v1 and picks the 2 players who have jousted least. This is local play on one screen, not online multiplayer. | `GameRoot.StartMatch` / party match start, `PartyLobby` |
| 4. Jousting / Hot Seat rules | Implemented exactly as the doc's proposed rules (section 4). | `JoustMatch.cs`, `HotSeatMatch.cs` |
| 5. Farm State identity | Shipped as **C01 "The Agent"**: an original neighbourhood insurance agent in a teal polo, not an imitation of the commercial character. | Character asset C01 |

Other choices:

- **Economy:** Chair Points as proposed (100 per match, +25 first win per session, 20 for training, all once per match ID). Wheel prices: Classic free, Neon and Snail 300, Pirate and Hoverboard 500, Spin Critter and Gravity 800. New saves start with 400 points so you can try a purchase. All 4 chairs are free loaners, as the doc recommends for playtesting.
- **Characters** are cosmetic, and every occupant has the same simulation mass. Chairs carry all the handling differences, per the doc's fairness model.
- **Ragdoll:** a single physics body that inherits chair velocity, not a jointed skeleton. The Tripo characters aren't rigged yet; Tripo's Rig tool could rig them later.
- **Maps** are code-built graybox layouts dressed with Tripo props (desks, water coolers, plants, vending machine, copier).
- **Push sticks** (Nov 5) are cosmetic, like characters and wheels: they show the effort behind each push but don't change the chair's handling. Candidate sticks are logged in `docs/IDEAS.md`.
- **Power-ups** (Nov 5) exist only in Racing, and you hold one at a time. Item odds depend on your place, so the leaders mostly get the defensive paper stack.
- **Bots** use the same `ChairCommand` path and motor as the player. Difficulty changes only reaction time, aim error and target speed.
