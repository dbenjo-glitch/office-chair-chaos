# Prompt Log

This log records the AI prompts used to plan, build and pitch Office Chair Chaos. Entries are short paraphrases, and **full transcripts are available on request**. The log keeps growing until the Dec 2 showcase.

| Date | Tool | Prompt (paraphrased) | Result |
|---|---|---|---|
| Nov 3, 2026 | ChatGPT | A design-doc session that shaped the concept, the three modes (racing, jousting, hot potato), the characters, chairs, wheels and economy, and the open design decisions. | *Office Chair Chaos: Game design and Unity implementation guide* (v1.0). |
| Nov 3 (overnight) | Claude Code | The big build prompt: "create this game over night", as a **mobile game** in **Unity**, and **use Tripo** for the 3D models. It was one long, step-by-step prompt with the design doc and build instructions. | Unity 6 project, maps built from code, chair physics, 3 modes, UI, and Tripo-generated characters, chairs and props. |
| Nov 4 (early morning) | Claude Code | The polishing prompt: "keep polishing until 7am". | Bug fixes from the bot playtests, balance, menus and juice (quips, shake, vibration). |
| Nov 4 | Claude Code | The scale-up prompt: OK to use about 3x the usage and run parallel agents on separate files. | Work fanned out across parallel agents. |
| Nov 4 | Claude Code + Tripo | Wheel models: generate and fit the 7 cosmetic wheel sets. | W01-W07 wheel sets in the loadout. |
| Nov 4 | Claude Code | Seating and animation: seat the characters properly on the chairs and add riding and wipeout motion. | Seated poses (still need polish). |
| Nov 4 | Claude Code | CC0 decor: dress the office maps with free community models and credit them. | Kenney and Quaternius decor via Poly Pizza, listed in `ASSET_CREDITS.md`. |
| Nov 4 | Claude Code | The multi-agent team prompt: run a director, a manager/producer, chair, character, map and gameplay engineer agents, and code reviewers. | Coordinated polish pass and the bot regression suite (`TEST_REPORT.md`). |
| Nov 4 | Claude Code | The pitch prompt: make the slides, the trailer, speaker notes with a timed speaker split, and a Unity Play link. | `pitch/pitch-deck.pdf`, `pitch/office_chair_chaos_trailer.webm` and `pitch/speaker-notes.md`. |
| Nov 5 | Claude Code + Tripo | The Party Update prompt: the play link "came out really bad", so fix the squashed page. Add a Jackbox-style party game (no online multiplayer) where people scan a link or QR code to join. Log the push-stick idea (riders paddle off the floor so the effort shows), with a pointer hand on a black rod for the teacher, a lance like the Clash Royale prince's for the knight, and a reacher-grabber for Big Dave. Make or reuse Tripo models, add the put-off updates, use 100 agents and 3 controller agents, and publish a new play link. | Full-window web page, Party Mode with phone controllers and QR join, push sticks (3 new Tripo models plus the reused lance), Race power-ups, the put-off fixes, and `docs/IDEAS.md`. Test results: `TEST_REPORT.md`. |

## Next entries
Sprint 1 (finish testing the Party Update and balance), Sprint 2 (real-phone and 4-phone party testing), and the showcase build.
