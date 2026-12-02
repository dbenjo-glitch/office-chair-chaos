# Office Chair Chaos - Greenlight Pitch: Speaker Notes

**Teletubbies** (David Benjo, Luc Fourie). ASU AME 294 "Games and AI", Capstone Greenlight Pitch.
5:00 hard stop. Paced at about 150 words per minute.

| # | Section | Time | Speaker | Target | Words |
|---|---------|------|---------|--------|-------|
| 1 | STUDIO | 0:00-0:30 | Luc | 0:30 | ~75 |
| 2 | THE GAME | 0:30-1:30 | David | 1:00 | ~150 |
| 3 | ONE VISUAL | 1:30-2:00 | Luc | 0:30 | ~75 |
| 4 | PIPELINE | 2:00-3:00 | David | 1:00 | ~150 |
| 5 | THE PROOF | 3:00-4:30 | David | 1:30 | ~220 |
| 6 | THE ASK | 4:30-5:00 | Luc (+ David) | 0:30 | ~70 |
| 7 | SINCE ROUND 1 | after slide 6 | David | 0:30 | ~70 |

David: 3:30 (about 520 words). Luc: 1:30 (about 220 words).
Slide 7 (what is new since round 1) comes after slide 6. David presents it (0:30, about 70 words).
Read the script word for word. If you are running long, skip the lines marked *(optional)*.

---

## Slide 1 - STUDIO (0:00-0:30)
**Speaker: Luc Fourie. Target 0:30 (~75 words).**

> Hi, we're Teletubbies. I'm Luc Fourie, and this is David Benjo. Our game is Office Chair Chaos.
>
> We share every channel between the two of us: design and chat direction, the AI pipeline that makes our code and 3D art, sound, the trailer, and playtesting.
>
> David, take it away.

*[Click to slide 2]*

---

## Slide 2 - THE GAME (0:30-1:30)
**Speaker: David Benjo. Target 1:00 (~150 words).**

> Thanks, Luc. Here's the game in one sentence: Race your way through the office, and battle it out in jousting and hot potato.
>
> It's a mobile party game, landscape and touch. You ride an office chair and push off the floor with your feet, and the physics fight back. You wobble, you tip over, you get launched.
>
> The core loop is push, steer, lean, and don't fall off.
>
> Reward: you win races and rounds, you earn Chair Points to unlock new wheels and chairs, and honestly, you get the laugh of a wipeout.
>
> Damage: tip over and you're ejected. That costs you two seconds in a race, the round in jousting, or the game in Hot Seat.
>
> End: three laps against three bots, first to three unseats, or last one cool.
>
> Our player is mobile users aged six to twenty-five. They download because the idea is funny. They stay because it's genuinely fun.

*[Click to slide 3, hand to Luc]*

---

## Slide 3 - ONE VISUAL (1:30-2:00)
**Speaker: Luc Fourie. Target 0:30 (~75 words).**

> *(Play the trailer on the big frame: it's muted, so just let it run behind you.)* This is our AI-made trailer, cut from real gameplay. Nothing here is a mockup: it's our playable prototype, running in Unity right now.
>
> On the right is the cast: seven characters, like Big Dave, Ms. Chalk and Sir Roundtable the knight. Four chairs, from a mesh office chair to a wooden bar stool. And seven wheel sets, like Pirate Ship, Hoverboard and Snail. You mix and match them with Chair Points you earn by playing.
>
> David, how did we make all this?

*[Click to slide 4, hand to David]*

---

## Slide 4 - PIPELINE (2:00-3:00)
**Speaker: David Benjo. Target 1:00 (~155 words).**

> Our engine is Unity 6, because one project exports to Android, iPhone and the web, and Claude can drive it directly. I started with ChatGPT to shape the design, then turned it into one big step-by-step prompt, a design doc plus build instructions, for Claude Code to execute.
>
> Claude used Tripo AI in its own browser to generate every character, chair, wheel set and office prop, then optimized them from two million triangles down to phone size.
>
> The key piece is MCP, the Model Context Protocol. It's a bridge that lets the AI run code inside the Unity editor. Through it, Claude built every map from code, wrote the chair physics, the three modes, the UI and the bots, then had bots playtest hundreds of matches at four times speed. *(optional)* For the last pass it ran a team of agents: a director, a producer, engineers and code reviewers.
>
> The music and sounds were made in code by Claude, not ElevenLabs, and Claude cut the trailer from bot-played footage.
>
> What stays human: the idea, the taste calls, play-feel, final balance, and this pitch.

*[Click to slide 5]*

---

## Slide 5 - THE PROOF (3:00-4:30)
**Speaker: David Benjo. Target 1:30 (~220 words).**

> So what's real? Everything here is playable offline right now: all three modes, plus training, customization and the Chair Points economy, as a browser build and a Windows build.
>
> We test it with bots. In our regression runs, races finish between one thirty-eight and two sixteen, Hot Seat knocks someone out exactly every twenty-five seconds, jousts last twenty-eight to ninety-nine seconds, and we get zero errors.
>
> What still needs work: the bar stool tips over too easily, bots sometimes get stuck on desks, jousts could stall, so we added a referee, and the seated poses need polish. Power-ups aren't in yet.
>
> Scope. Must: all three modes stable on real phones. Should: power-ups, like a paper-stack slip trap, a homing pen and a protein bar speed boost, plus more characters. Cut first: extra maps, the expansion roster, and online multiplayer.
>
> Sprint one, November eleventh: bugs, balance, power-ups. Sprint two, November twenty-fifth: put it online and test on real phones. December second: the showcase, with a polished mobile build and the trailer.
>
> Our top risk: when we shrink the AI-made assets for the Play Store, they could turn buggy or ugly. So we test on real devices early, budget triangles and textures per asset, keep the high-res sources, and swap anything that breaks for a cleaner re-generation or a free community model.

*[Click to slide 6, hand to Luc]*

---

## Slide 6 - THE ASK (4:30-5:00)
**Speaker: Luc Fourie leads (David adds one line). Target 0:30 (~70 words).**

> **Luc:** So that's Office Chair Chaos. We think the concept sells itself: people see someone jousting on an office chair and they want to try it. The game is built, it's playable, and phones are next.
>
> So our one question for the panel:
>
> **Do you think this game has a shot at generating revenue in the app store?**
>
> **David:** And if not yet, we'd love to know what would get it there. Thank you.

*[Stop. Hard stop at 5:00.]*

---

## Slide 7 - SINCE ROUND 1
**Speaker: David Benjo. Target 0:30 (~70 words).**

> Here's what's new since round one. First, we polished the game: a new menu flow, a Learn to Play training mode, control presets and a new results screen, plus a bug-fix pass.
>
> Second, wheels no longer sink or fade into the floor. We tracked that down and fixed it at the root cause.
>
> Third, five new race tracks, so six in total.
>
> And fourth, a new item, the Forgotten Leftovers. Grab them from the office fridge for a gas-powered boost.
