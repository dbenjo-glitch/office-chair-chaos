# Prompt Log: Office Chair Chaos

**Studio:** Teletubbies (David Benjo, Luc Fourie). ASU AME 294 "Games and AI", Capstone.

This is the prompt archive for Office Chair Chaos. It records the AI prompts we used to design, build, test, pitch and ship the game, from the first ChatGPT design session on Nov 3, 2026 to the Capstone Write-up on Dec 9, 2026.

- **Tools.** ChatGPT for the first design doc. Then Claude Code running Claude Opus, with the Unity MCP bridge (to drive the Unity editor), Tripo AI in Claude's browser (3D models), Chrome and Claude's in-app browser (Google Slides, Canvas, GitHub, Gmail), and Unity Play for the public web build.
- **Credit.** The team splits credit for everything in this log 50/50 between David Benjo and Luc Fourie (team decision, Dec 9). The **Who** line in each entry records who wrote the prompt text, as the sources show it.
- **Who.** David typed or pasted every prompt into Claude Code. Two of the long prompts were written by Luc and emailed to David, who pasted them in: the Forgotten Leftovers brief ([P63](#p63)) and the UI and controls brief ([P63b](#p63b)). Luc also sent the model and sound for P63 and the eight Tripo models placed in P64. See [Luc's contributions](#lucs-contributions).
- **IDs.** `P##` is the Nth prompt typed into Claude Code for this project, from P00 (Nov 3) to P84 (Dec 9). Short follow-ups ("continue", "Signed in") are folded into the entry they belong to. Messages sent while Claude was still working are listed in [Messages sent while Claude was working](#messages-sent-while-claude-was-working); the three long ones get their own IDs with a letter (P35b, P39b, P63b), so the other IDs stay the same. The [Full prompt index](#appendix-full-prompt-index) lists every ID.
- **Long prompts.** The full text of the long pasted prompts is in [`docs/prompt-archive/`](docs/prompt-archive/) (P08, P24, P29, P34, P35b, P36, P39b, P46, P52, P63, P63b, P66). Entries below quote the key lines.
- **How this log was made.** The entries were compiled on Dec 9 from the Claude Code session transcripts, not from memory. It replaces the short Nov 5 log, which paraphrased prompts and had some details wrong (noted in the entries).
- **Conventions.** Times are Arizona time. Quotes are verbatim, with typos kept. Square brackets mark redactions (links, emails, file paths).

Each entry gives the date, who, the tool, the craft, what we wanted, the prompt, what came back, and the decision (kept, changed or rejected). Failures are kept on purpose.

---

## Starred prompts

Five prompts that taught us the most. Each is marked ★ in its entry title too.

### ★ P08: exact rules for the power-ups (and the cost of one giant prompt)
[Entry](#p08). The power-up part worked because David gave exact numbers and rules, not vague wishes: the paper stack "lasts all game", the pen follows the player in front "for 5 seconds", and the protein bar boosts "for 2 seconds". He also gave a timed speaker split for the pitch. The deck and notes came back matching that split, and the pen (5 s homing) and protein bar (2 s boost) shipped in that form (README.md). The paper stack did not: [P31](#p31) made dropped stacks disappear after 25 s (`PaperLife = 25f` in `Items/RaceItemsRuntime.cs`), even though README.md still says it lasts the whole race. The lesson goes the other way too. One prompt held game fixes, three new features, a deck, a trailer and a publish, so the power-ups were the first thing dropped (P18) and only arrived on Nov 5 (P24).

### ★ P29: a bad prompt next to its better version
[Entry](#p29). **Bad version (P24, Nov 5):**
> the play link came out really bad. [...] i need this game to come out without being so smooshed and broken

Claude fixed the page layout, but seating, sticks and render quality stayed broken through P27 and P28.

**Better version (P29, Nov 8):** a pasted brief that named each problem, gave acceptance criteria, banned cover-ups and demanded browser proof:
> Do not fix character problems by simply hiding body parts, replacing models with capsules, shrinking everything arbitrarily, or removing features.

> Do not claim a browser issue is fixed merely because a Unity Editor test passes.

Why it worked: Claude found root causes instead of patching. The quality setting capped skinning at 2 bones per vertex while the code writes 4. Validation ran 554 pass, 0 fail, 28 rider-and-chair pairs were captured from 12 angles, and the build was published. The "do not shrink" rule also made Claude stop and ask, which gave David the P30 decision ("Yes, widen chairs").

### ★ P36: "make varified visual comparisons your measure of success"
[Entry](#p36). David's typed last line changed how the work was judged. Claude built one-bone pose sheets and heat maps for every character, with before and after images. Foreign-vertex moves went from 39,900 to 24,552. It also had to say what it could not fix: palms fused to knees in the Tripo models. When David then asked for a plan (P38), Claude corrected its own "27 of 28" claim.

### ★ P46: priorities and status words for Luc's feedback
[Entry](#p46). The brief turned Luc's playtest feedback into a priority order (P0 to P4) and four status words:
> Distinguish between implemented, tested in Editor, tested in WebGL, and published. Do not fabricate test results or claim successful deployment without evidence.

`RaceMapDevelopment/LUC_FEEDBACK_REPORT.md` reports every item with those words and names the blocked ones. Claude also reported that the brief's own premise was wrong (there were no music files), rather than pretending. P48 then shows the human design call made during the run: pushers as "optional object skins for the charchaters who dont have designated sticks".

### ★ P66: the wheels, first version and better version
[Entry](#p66). **First version (P34, Nov 8)** described the wheel problem as a physics bug in turns:
> Whenever the player turns sharply, leans sideways, drifts, or causes the chair to tilt, the wheels frequently clip through or sink below the floor.

Claude fixed the physics (worst wheel depth 9.4 cm to 0.2 cm), but the team still saw wheels sinking. **Better version (P66, Nov 29)** described what the humans saw, banned the cheap fix and required proof:
> Currently, the office chair wheels appear to fade, sink, or partially disappear into the floor.

> Do not simply raise the entire chair or artificially offset the wheel models to conceal the problem. Identify and correct the underlying issue.

> Do not claim a bug has been fixed unless it has been appropriately tested.

Why it worked: Claude measured before fixing. It found the physics contact was already correct and the sinking had four visual causes. Worst depth went from 4.0 cm to 0.3 cm across 140 test rigs, and the report includes the point where Claude's own first fix made things worse.

### Other bad-versus-better pairs
- **[P82 then P83](#p82):** "email the slide show to my self" was ambiguous, so it went to the wrong account and missed Luc. Naming the sender and both recipients got the email to Luc on the next try (only the subject line had to be retyped).
- **[P52](#p52) then [P54/P55](#p54):** P52 asked for a "Design Breakdown", so only a document came back. "did you implement the update?" then "Yes, start building" got the maps built.
- **A mid-turn request, then [P73](#p73):** at 2:56 PM on Dec 2, while Claude was working, David wrote "for this part, instead of putting what we cut and why, mention what we added and why ...", and PLAN.md was rewritten to "what we added and why". "/what we changed and why" (P73) brought back the cuts the assignment asks for.

---

## How we worked

In the team's words (Dec 9, typos fixed): the team brought the creativity and the idea of the game. We also brought the collaboration, and mixed our ideas together through communication. We also built the bones of the game by prompting the idea with ChatGPT before even sending it to Claude Code. Then we sent it to Claude Code, and every time we launched a new update we would playtest it and screenshot what went wrong, things to fix, etc.: things that the AI can't catch yet. And each playthrough we would note what creative elements stayed, what we want to add, and what Claude removed. Based off of that, we would create a new prompt to adjust the game to maintain the human touch, our creativity, as well as make sure it's working and fun.

You can see that loop in this log:
- **Playtest and screenshot:** "hes still not on the chair" ([P27](#p27)), "also the sticks are still goign throught the charachters hands" ([P35](#p35)), Luc's playtest emails ([P44](#p44), [P46](#p46)).
- **Note what Claude removed:** the power-ups dropped for time ([P08](#p08), [P18](#p18)), then brought back in [P24](#p24).
- **New prompt with rules:** the repair, warping and QA briefs ([P29](#p29), [P36](#p36), [P66](#p66)).
- **Human calls the AI could not make:** widen the chairs instead of shrinking riders ([P30](#p30)), pushers as skins ([P48](#p48)), the wheels card with no images because "as a human/ the developer i can tell" ([P77](#p77)).

---

## Pre-production (Nov 3)

<a id="chatgpt-nov3"></a>
### ChatGPT design doc
- **Date:** Nov 3, 2026 (time not recorded) · **Who:** the team (the team statement says "we" prompted the idea with ChatGPT; in P08 David writes "i started with chatgpt") · **Tool:** ChatGPT · **Craft:** game design, docs
- **Wanted:** To shape the idea into a design doc and build guide before handing it to Claude Code.
- **Prompt:** Not archived. The ChatGPT transcript is not among these sources. The old Nov 5 log paraphrased the session as "A design-doc session that shaped the concept, the three modes (racing, jousting, hot potato), the characters, chairs, wheels and economy, and the open design decisions."
- **What came back:** *Office Chair Chaos: Game design and Unity implementation guide* (v1.0), per the old log. It was a Google Doc, and P00 links to it. The pitch notes describe it as "one big step-by-step prompt, a design doc plus build instructions, for Claude Code to execute" (pitch/speaker-notes.md).
- **Decision:** Kept as the base of the build. Claude followed it in P00 and wrote down its own assumptions in DESIGN_DECISIONS.md. In P02 it left out the expansion roster because the design doc said to add it only in an approved batch.

---

## Build night and pitch (Nov 3 to 4)

<a id="p00"></a>
### P00 · The overnight build prompt
- **Date:** Nov 3, 2026, 11:47 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP and Tripo AI (in Claude's browser) · **Craft:** code, 3D art, level design, UX/UI, sound, build/publish
- **Wanted:** A working mobile prototype built overnight in a new Unity project. It should follow the design doc from the team's earlier ChatGPT session ([Pre-production](#chatgpt-nov3)), use the Unity MCP setup from the October Treadmill Mayhem project, and get its 3D models from Tripo.
- **Prompt:**
  > [link to the ChatGPT design doc in Google Docs]
  >
  > create this game over night, use as many tokens necessary assume anything you need to assume to conitnue, im going to go sleep, it doesnt fully need to be done by the morning but it should be a working prototype, remember this game is supposed to be a mobile game, work in unity to make it happen, create a new project, use the same method you used to connect to the treamill project game as to this game
  >
  > as far as tripo goes feel free to use as many tokens as necessary
- **What came back:** One turn with 889 tool calls. The result was a Unity 6 project (URP, landscape touch controls) with Chair Racing, Chair Jousting, Hot Seat and Training. It also had a menu, a loadout screen with a turntable, the Chair Points economy, settings, pause, results and rematch (README.md). Tripo made 7 characters, 4 chairs and 13 office props (P02 reply). Wheels and all sound were made in code. Claude recorded its own assumptions in DESIGN_DECISIONS.md: Gravity Wheels are cosmetic only, the platform is mobile, solo play is 1 human plus bots, and Farm State shipped as an original "The Agent". A bot harness played the modes at 4× speed and found 9 issues, which were fixed (TEST_REPORT.md table). Examples: racers stuck at a table, 20+ tip-overs per race from a steering sign bug, the bar stool falling over by itself, and 230 s joust stalemates. A late wall-impact rule ejects riders on a hard wall slam.
- **Decision:** Kept as the base of the game. It had a build-only failure: release builds drew **no 3D at all**. WebGL showed only UI over the sky colour, and the Windows build went black. URP shader stripping caused it. Claude fixed it, saw the lit geometry vanish again after a Play-mode-then-build run, and had a build go quiet for 30 minutes. At 6:45 AM it marked the 6:14 WebGL build as the verified-good one. Claude's reply also works to a "before 7" deadline. The old Nov 5 log paraphrases this as a "keep polishing until 7am" prompt, but no such typed prompt is in the transcript. Chain: P00 then P01 then P07 (build rendering).

<a id="p01"></a>
### P01 · "Up to 3x the usage"
- **Date:** Nov 4, 2026, 7:08 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** code, UX/UI, sound, build/publish
- **Wanted:** More work done, faster, by letting Claude use more of the plan.
- **Prompt:**
  > I see that yopu have barely used up any claude usage, im liberating you to use up to 3x the usage and speed in order to make the game even better and even fast
- **What came back:** Two reviews ran side by side, one against the design doc and one hunting bugs. Then three agents made changes in parallel, each on its own files. Fixes: RESET no longer re-ejects you in a loop, the stick ignores a second finger, a wipeout costs exactly +2 s, Hot Seat passes are re-checked, and auto-pause covers the countdown and tab switches. Added: vibration, a rolling sound and a tipping creak, a camera that widens at speed, slow-motion on big crashes, a next-checkpoint arrow, "CAN'T PASS BACK" tags, a "First time? Try Training" prompt, mode intro cards and wheel purchase confirmation. Foot pushes moved to centre-of-mass height, and the stool's worst joust dropped from 12 wipeouts to 6. Bots ran 16 matches with 0 errors (races 1:41 to 2:12, jousts 26 to 109 s). Final builds: WebGL 8:50 AM (58 MB) and Windows 8:54 AM (118 MB), both checked on the real GPU (TEST_REPORT.md, "Builds (final, Nov 4, 8:50-8:54 AM)" and "Morning pass"). The root cause of the blank 3D was found: the build depended on which quality level the editor was set to.
- **Decision:** Kept. Unity hung twice during the fix and left stray `_Recovery` scene files. Nothing was tested on a real phone. An Android build was blocked because Unity's Android module needs an admin install.

<a id="p02"></a><a id="p03"></a>
### P02, P03 · Asset check, then Tripo wheel models
- **Date:** Nov 4, 2026, 11:33 AM and 11:35 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Tripo AI (in Claude's browser) and Unity MCP · **Craft:** 3D art, code, level design
- **Wanted:** To know what was still missing, then to replace the placeholder wheels with real models.
- **Prompt:**
  > are all the assets in? (P02)

  > Tripo wheel models (P03)
- **What came back:** P02 gave an honest inventory. All 7 characters, 4 chairs and 13 props were real Tripo models. Wheels W01 to W07 were code-made shapes. Sound was all code-generated with no music, because "ElevenLabs didn't work" (no downloadable file). Characters were one fixed pose. The expansion roster was left out because the design doc said to add it only in an approved batch. About 715 Tripo credits were left. P03 (182 tool calls) produced 6 Tripo wheel models: Neon, Pirate Ship, Hoverboard, Spin Critter, Snail and Gravity orb, at about 3 to 4k triangles each. Classic Plastic keeps the chair's own casters. Each chair mesh is now scanned, the moulded casters are cut away, and the new wheels go where the casters were. In the same turn Claude also did three other things. It wrote `SeatFit` to measure cushion and backrest, so riders sit on the cushion and against the backrest (all 28 pairs checked by render). It auto-skinned characters with spring-driven lean, head lag and belly jiggle. And it added 13 CC0 decor models from Poly Pizza (Kenney, Quaternius, CreativeTrio) with no Tripo credits spent (TEST_REPORT.md, "Midday pass"; ASSET_CREDITS.md). The bot regression passed with 0 errors in 12 matches. The old Nov 5 log lists seating and CC0 decor as separate Nov 4 requests, but their text is not in the transcript extract.
- **Decision:** Kept. Failures along the way: re-processing the chair models made **the chairs disappear**, which was fixed by re-importing and updating meshes in place. The mesh chair got 4 wheels instead of 5 because the Tripo model only has 4 casters. Kenney's download link returned 403, and parallel Poly Pizza requests got throttled. Chain: P03 then P08 then P27 then P29 (seating kept coming back).

<a id="p04"></a><a id="p05"></a><a id="p06"></a><a id="p07"></a>
### P04 · The multi-agent team prompt (with P05, P06, P07)
- **Date:** Nov 4, 2026, 12:55 PM AZ (follow-ups at 1:13, 1:53 and 2:33 PM) · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) with parallel sub-agents, plus Unity MCP · **Craft:** code, 3D art, level design, UX/UI
- **Wanted:** A team of agents, each with a role, working at the same time.
- **Prompt:**
  > employ multiple agents to be workign on different things at the same time, lets have 1 or more agents employed to fixing and improving the chair design, lets have 1 or more agents employed to fixing and improving the charchater design, lets have 1 or more agents employed to fixing and improving the map design, lets have 1 or more agents employed to fixing and improving the gameplay, lets have 1 or more agents employed to fixing and improving the management of the other agents, lets have 1 or more agents employed to being a game developer professionak who oversees everything,

  Follow-ups: "i accidently closed the game, feel free to open it back up, continue" (P05), "continue" (P06), "continue working on the game" (P07).
- **What came back:** Claude gave each agent its own files. It kept the single Unity editor to itself and backed up the scripts first. A separate 41-agent code review finished at the same time. The director played the game and listed the top problems: grey rooms with no ceiling, no visible pushing, a camera that hid the track, joust hits that flipped chairs backwards, floating wheels, and flat wipeouts. 15 agents ran (director, manager, four builders, four reviews, four fix passes, a final audit). Their code compiled with 0 errors on the first try. Results: smoothed chairs, a seat that swivels, wheels on stems, leg kicks timed to pushes, a cartwheel wipeout, ceilings and textures, knockable clutter, 9 more CC0 models (22 in total), a higher camera, push "punch", a winner orbit with confetti and bot personalities. In P05 Claude reopened the closed editor and reconnected the MCP, and the agents were unaffected.
- **Decision:** Changed. The bot regression in P06 caught what the agents broke. **The chair agent's rounded colliders made the bar stool tip forward 25 times in 4 races.** An A/B run with box colliders showed 0 tips, so the boxes went back. Two heavy chairs **jammed lance to lance for up to 226 s**, so a joust referee now resets them after 4 s. A fog setting **removed all 3D from WebGL** and was reverted. The final run had 0 errors (races 1:38 to 2:16, jousts 28 to 99 s, 0 backward flips). WebGL (65 MB) rendered. In P07 the **Windows build showed a black 3D view**: Windows needs the "PC" quality level and WebGL needs "Mobile". The script fix was not yet made at the end of P07 (still open in P18). Chain: P00 then P01 then P07.

<a id="p08"></a>
### ★ P08 · Gameplay fixes, power-ups and the whole greenlight pitch in one prompt
- **Date:** Nov 4, 2026, 3:11 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless Edge for recording, and the Unity WebGL Publisher · **Craft:** code, pitch, trailer, docs, build/publish
- **Wanted:** Fix the seating and the race end, add three office-supply power-ups, and make the round 1 pitch: slides, trailer, speaker notes with a timed speaker split, and a Unity Play link.
- **Prompt:** Pasted long-form prompt. Key lines:
  > the charchters are droopy and back to being through the chairs, the loser needs to sit down as well. after you win a race, it should end there it shouldnt keep going for 25 seconds. lets also include random offic supplies that you can get in cardboard boxes while racing, for now lets start with a stack of papers you can drop behind you (this will cause players to slip off of there chairs if they fall on it, and lasts all game. lets also add a pen which when thrown will follow the player in front of you for 5 seconds and if it hits them they fall of of their chair, as well as a protein bar which gives you a speed boost for 2 seconds.
  >
  > Mention that i started with chatgpt, from their i created a big step by step prompt with instructions on assett generation and game creation for claude code to execute.
  >
  > top risk is that when we need to condense it for th eplaystore the assets made in tripo will be buggy or look ugly.
  >
  > For the notes and slides plan on me presenting 3:30 of it, and luc presenting 1:30 of it as, as of now im the only one who has worked on it and so i understand the game better.

  [full prompt](docs/prompt-archive/P08.md)
- **What came back:** 169 tool calls. Claude delivered a 6-slide deck as one offline HTML file plus a PDF, with the studio named "Red Rangers" as asked. It shot screenshots of all three modes, the Tripo lineup and the customize screen. The trailer showed bot-played gameplay from all three modes with title cards and music made in code: 44.4 s, 1280×720, 18 MB MP4. The speaker notes follow David's split (Luc: Studio and One Visual, then he leads the Ask; David: Game, Pipeline and Proof). The pipeline slide says the music was made in code by Claude, not ElevenLabs. The race now ends when you cross the line, and The Loser sits lower. Both fixes were in the code but not in a build until P19.
- **Decision:** Changed and partly dropped. **The power-ups were dropped to save time for the pitch** (P18). The Hot Seat still was **unusable because the camera was stuck inside another rider's head**, so a wide overhead shot replaced it. Claude stopped the Unity Play publish before it uploaded, so no link was made. A `sed` edit garbled slide 4. The trailer recording stalled whenever its browser tab was in the background. Claude warned that the agent had **estimated the dates** in the old PROMPT_LOG.md. Chains: P08 then P24 (power-ups shipped Nov 5); P08 then P27 then P29 (seating); P08 then P11 (studio name); P08 then P12 (trailer).

<a id="p09"></a><a id="p10"></a>
### P09, P10 · Trailer link and Google Slides
- **Date:** Nov 4, 2026, 4:05 PM and 4:09 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus the Google Drive connector and claude.ai artifacts · **Craft:** pitch
- **Wanted:** A clickable trailer on slide 3, the deck in Google's format, and a link to share.
- **Prompt:**
  > can you embed the link into slide 3 for the trailer. and can we do these slides in gogole docs (P09)

  > can you give me a link (P10)
- **What came back:** A `.pptx` (1.4 MB, all 44 parts checked) with a "PLAY TRAILER" button pointing at a new Drive folder. Claude could not upload to Drive because the Chrome extension was not connected. Making the folder public was left to David as a sharing decision. Each slide was a flat picture, so the text was not editable in Slides. For P10, Claude published the slideshow as a private claude.ai page with the trailer playing on slide 3.
- **Decision:** Changed. The Drive route needed manual steps. P12 then put the deck into native Google Slides.

<a id="p11"></a>
### P11 · Rename the studio to Teletubbies
- **Date:** Nov 4, 2026, 4:33 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** pitch, docs
- **Wanted:** The real team name, and equal credit on slide 1.
- **Prompt:**
  > Switch to Teletubbies as out team name. for what we have each done, just put the same things for both of us for now
- **What came back:** The studio became Teletubbies in every version of the deck and in GDD.md, PLAN.md and TEAM_POLICY.md. Slide 1 gave David and Luc identical "Co-founder" cards. Luc's script now says they share every channel. Claude's first edit **swallowed Luc's card**. Claude noticed, fixed it, and flagged that TEAM_POLICY.md still described the earlier role split.
- **Decision:** Kept. Chain: P08 then P11.

<a id="p12"></a><a id="p13"></a>
### P12, P13 · Replace the buggy trailer
- **Date:** Nov 4, 2026, 4:38 PM and 4:54 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus its in-app browser (Google Drive and Google Slides) · **Craft:** trailer, pitch
- **Wanted:** A clean trailer inside the slideshow.
- **Prompt:**
  > put the new trailer in it, its very buggy the trailer inside is right now (P12)

  > i opened the slideshwo back up (P13)
- **What came back:** Claude explained the cause. The slideshow held a low-bitrate copy made to fit a 15 MB per-file limit. It re-recorded at about 2.4 Mbps (about 14 MB) with the tab in front so no frames dropped. In 151 tool calls it uploaded the deck and trailer to Drive. It imported all 6 slides with speaker notes into a native Google Slides deck, inserted the trailer on slide 3 and resized it to the big frame. It updated the claude.ai slideshow too. In P13 Claude confirmed from the browser pane that the deck was open.
- **Decision:** Kept. Chain: P08 then P12. The final 48-second trailer in trailer/README.md came later.

<a id="p14"></a><a id="p15"></a><a id="p16"></a><a id="p17"></a>
### P14 to P17 · Play the trailer inside the slide (did not work)
- **Date:** Nov 4, 2026, 4:54 PM to 5:00 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus its in-app browser (Google Slides, YouTube Studio) · **Craft:** pitch, trailer
- **Wanted:** The trailer playing on slide 3 without sending viewers to Drive.
- **Prompt:**
  > can we embed the link without having it take us somehwere else (P14)

  > Yes, use YouTube (P15)

  > Skip YouTube (P16), then [Request interrupted by user] (P17)
- **What came back:** **The embed did not work.** Google Slides plays Drive videos through Google's player, which would not load in Claude's in-app browser. Clicking the video opened Drive instead, and "play automatically" was greyed out. Claude offered two options: test in normal Chrome, or upload to YouTube as unlisted. It asked first because that is a public upload. The YouTube route stopped at the "create a channel" screen, and David skipped it.
- **Decision:** Rejected. No channel was made and nothing was uploaded. The claude.ai slideshow was the version that played the trailer in-slide. Whether the Google Slides video played in David's own Chrome is unknown.

<a id="p18"></a>
### P18 · "How is the game right now"
- **Date:** Nov 4, 2026, 5:28 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** code, build/publish
- **Wanted:** An honest status check after the pitch work.
- **Prompt:**
  > how is the game right now
- **What came back:** Working: all modes plus Training, with 0 errors in the last bot run, and the WebGL build rendered. Known problems: the Windows build still showed a black 3D view, the race-end and Loser fixes were not in any build, and the riders only looked right again after a Unity restart, which had not been confirmed in a build. The bar stool tipped too easily, bots got stuck on desks, and the Hot Seat camera could end up inside a rider's head. **The power-ups were not in.** Nothing had been tested on a phone or online. Claude suggested fixing the Windows build first.
- **Decision:** David went straight to sharing the game instead (P19). Several of these known problems were also put on the Proof slide (pitch/speaker-notes.md).

<a id="p19"></a><a id="p20"></a><a id="p23"></a>
### P19, P20, P23 · Get a Unity Play link "as is"
- **Date:** Nov 4, 2026, 5:30 PM, 5:39 PM and 6:16 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP and the Unity WebGL Publisher · **Craft:** build/publish
- **Wanted:** A shareable play link, with a 30-minute time box.
- **Prompt:**
  > k, give me the unity play link as is right now just so i could share it, dont do it if you think it will take more than 30 minutes (P19)

  > I'll paste it (P20)

  > can you give me the play link please (P23)
- **What came back:** In about 10 minutes, one WebGL build (65 MB, 0 errors) was made. Claude checked the log first to confirm the lit shaders survived (8 variants), so the link would not show a blank 3D view. Then it uploaded the build to Unity Play as a public game. The build included the race-end and Loser fixes. **Claude could not read the URL back:** the publisher only opened it in David's default browser, and Claude's access to Chrome was read-only. In P23 Claude tried again, failed, and asked David to copy the address himself.
- **Decision:** Kept for the moment, then reported as a failure. The next day David wrote "the play link came out really bad" (P24). README.md says why: the old link used Unity's fixed 960×600 page, which squashed and cropped the game. Chain: P19 then P24.

<a id="p21"></a><a id="p22"></a>
### P21, P22 · How can a teammate work on the game too?
- **Date:** Nov 4, 2026, 6:07 PM and 6:11 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** docs, build/publish
- **Wanted:** A way for a teammate to work on the game and the Claude session from his own computer, even when David's PC is off.
- **Prompt:**
  > can i invite someone to collaborate with me on this game (P21)

  > like i want my friend to claude code this in unity and claude with me. i want to give him access to this chat from his account and be able to work on this chat and in the unity game from his computer even when my computer is offline (P22)
- **What came back:** Claude said the chat itself cannot be handed to another account. Cloud sessions have no Unity editor either. It proposed four steps: a shared GitHub repo with Git LFS, a `CLAUDE.md` handoff file with the hard-won fixes, the chat transcript in the repo, and the same Unity version (6000.6.7f1) plus Claude Code and the Unity MCP bridge on the teammate's machine. Its P21 reply named Luc as the collaborator.
- **Decision:** Not acted on in this range. David asked again on Nov 5 (P26). On Dec 2 David wrote "we havent made the github yet" (P70). Claude made the local repo in P70 and created and pushed the GitHub repo in P72. Chain: P21 then P26 then P69.

---

## Sprint 1 (Nov 5 to 11)

<a id="p24"></a><a id="p25"></a>
### P24 · Party Update: fix the "really bad" play link, add phone party mode and push sticks
- **Date:** Nov 5, 2026, 1:33 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, Tripo AI, headless browser for testing · **Craft:** code, UX/UI, 3D art, build/publish
- **Wanted:** A web build that is not squashed or broken. A Jackbox-style party mode (no online multiplayer) where players join from a link or QR code. A push stick so players can see the effort behind each push, with a different stick for each character. Also the fixes that had been put off.
- **Prompt:** (key lines; [full prompt](docs/prompt-archive/P24.md))
  > the play link came out really bad. incorporate the updates. dont make it online multiplayer, however make it a party game type thing like jackbox where you can put out a game link/qr code that people scan and use to get in the game. also log the additional idea of having like a stick that players push off the ground with which will be the way we can show the player that effort is being used to push the chair and thta it isnt just being pushed by nothing. [...] for the teacher id give here a pointer hand on a black rod, for the knight id give him like a lance that the prince from clash royale uses, for fat dave we could giv him an extendable reacher grabber. [...] implement 100 agents  and 3 ocntroller agents for this task. i need this game to come out without being so smooshed and broken, also implement prior updates we have been putting off
- **What came back:** The web page now fills the window at every shape tested, from 4:3 to ultrawide. Party Mode works with a room code, a QR code and phone controllers. In a test, a phone in a second headless browser joined over the internet relay, picked a rider, readied up and pushed the chair on the big screen. Split screen works for 2 to 4 players. Ms. Chalk got a pointer hand, the knight a lance, Big Dave a grabber, and everyone else a broom. The idea went into `docs/IDEAS.md`. Bot playtests caught two new bugs: riders kept slipping on the same paper stack (190 slips in 3 races, one bot fell 59 times), and a checkpoint reset spot sat inside a meeting table. After the fixes, races ran about 1:45 to 2:15. The build was 67 MB and went to the same Unity Play link.
- **Decision:** Kept. Failures: phones cannot join on the Unity Play link, because Unity Play runs the game inside its own page and ignores the custom page that holds the QR code and controller. The PARTY MODE screen on the uploaded build had wrong text. Claude's publish tool never started one build (the editor holds back delayed calls when it is in the background). The Windows black screen was not rechecked. The Party Update section of `TEST_REPORT.md` is still a table of TBD placeholders. Folded follow-up **P25** ("whats the current link so that i can share it with my friend."): Claude gave the same link and said party mode will not work there and the page is titled "WebGL". Chain: P24 then P28 then P29 (web build quality); P24 then P38 (party mode host still unsolved).

<a id="p26"></a>
### P26 · How a teammate can edit the game with his own AI
- **Date:** Nov 5, 2026, 6:45 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** docs
- **Wanted:** A way for a second person to work on the same Unity project with their own Claude or ChatGPT account.
- **Prompt:**
  > how can my friend edit the game as well through his own claude or chatgpt account?
- **What came back:** A step-by-step answer. The play link only runs the build, so the friend needs the project folder. Use a private GitHub repo (best for both editing) or a zip (one handoff), without `Library`, `Temp`, `Builds` and `Logs`. Install the same Unity version (6000.6.7f1). Claude Code can then read and edit the scripts, and the Unity MCP connection from the Unity AI Assistant package lets it drive the editor. ChatGPT tools can edit files but would not have the editor connection. The Unity Play link and Tripo stay tied to David's accounts.
- **Decision:** Kept as advice; no change to the game. The repo later became public on GitHub as `dbenjo-glitch/office-chair-chaos`. Chain: P21 and P22 (Nov 4, same question) then P26.

<a id="p27"></a>
### P27 · "hes still not on the chair"
- **Date:** Nov 5, 2026, 6:46 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** 3D art, code
- **Wanted:** The rider seated on the chair, from a screenshot David sent.
- **Prompt:**
  > hes still not on the chair
- **What came back:** Claude identified the rugby rider floating in front of the gaming chair's seat. It also saw in the screenshot that the stick's grip went through The Gamer's head. It started rendering every rider on every chair from three angles.
- **Decision:** Not fixed in this turn; the work carried into P28 and P29. Chain: P08 (Nov 4, "back to being through the chairs") then P27 then P29.

<a id="p28"></a>
### P28 · "is this the same link as yesterday" (render quality pass, then paused)
- **Date:** Nov 5, 2026, 6:48 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, Tripo AI · **Craft:** 3D art, build/publish
- **Wanted:** To know which build the shared link was running. The turn also carried on the seating and render-quality work.
- **Prompt:**
  > is this the same link as yesterday
- **What came back:** Claude found anti-aliasing (MSAA) off and set it to 4x. It set The Loser's model yaw from 180° to 90° so he faces forward. It generated a new office chair in Tripo with a proper 5-caster base (55 of 220 credits; 21k triangles). It re-imported the 7 riders at about 3.5x the detail (about 36k triangles instead of 10k) with textures twice as sharp. The resting stick now stood upright at the rider's side. Nothing was uploaded, so the link still ran the earlier build.
- **Decision:** Partly kept. Failure: the seating agents were stopped partway. After the higher-detail import, riders rendered too big and a few had a warped arm. These problems went into the P29 brief. Chain: P27 then P28 then P29.

<a id="p29"></a>
### ★ P29 · Full repair brief: rendering, characters, seating, sticks, wheels, physics, WebGL
- **Date:** Nov 8, 2026, 1:27 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** code, 3D art, build/publish
- **Wanted:** A ground-up audit and repair while David was away for about two hours. Problems: stretching heads, riders through chairs, sticks through bodies, wrong wheels, unstable physics, and a worse-looking Unity Play build.
- **Prompt:** Pasted long-form prompt (about 25,000 characters). Key lines ([full prompt](docs/prompt-archive/P29.md)):
  > I am leaving my computer for approximately two hours. Work autonomously and productively throughout the available session. Do not stop after identifying problems.

  > Every visual, physics, collision, rigging, and animation system may contain errors until it has been inspected and verified.

  > Do not fix character problems by simply hiding body parts, replacing models with capsules, shrinking everything arbitrarily, or removing features.

  > Do not claim a browser issue is fixed merely because a Unity Editor test passes.
- **What came back:** Claude saved the brief as `docs/development/REPAIR_BRIEF_NOV8.md`, took a backup and ran 7 parallel workstreams (29 agents), each with two independent reviews. Root causes and fixes (from `docs/development/REPAIR_REPORT_NOV8.md`):
  - **Stretching:** the characters have no skeleton. The game skins the static models at runtime, and the weight joins were hard-edged. The quality setting also capped skinning at 2 bones per vertex while the code writes 4. Claude smoothed the weights, limited the joint angles and set 4 bones on both quality levels.
  - **Seating:** the new SeatFit measures the backrest, cushion and armrests. All 28 rider-and-chair pairs sat with a 2 to 5 cm back gap.
  - **Sticks, wheels and physics:** sticks now stand upright beside the chair at rest. Casters swivel with travel. Angular velocity is capped, and lances no longer double-hit.
  - **Web build quality:** 2 shadow cascades and soft shadows.
  - **Testing:** static validation 554 pass, 0 fail. 28 pairs captured from 12 angles. Bot races 1:52 to 1:58. Published to the same link (build 90b7d75a).
- **Decision:** Kept. Failures named in the report: the automatic stretch check flags every rider (a false alarm from tiny triangles). Big riders were still wider than the armrests. The Windows build was not retested, and party mode still needed another host. Claude asked whether to widen the chairs or shrink the riders, because the brief said not to shrink. David answered in P30. Chain: P24 and P28 then P29.

<a id="p30"></a>
### P30 · "Yes, widen chairs"
- **Date:** Nov 8, 2026, 12:25 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** 3D art, code
- **Wanted:** Big riders to fit without shrinking them.
- **Prompt:**
  > Yes, widen chairs
- **What came back:** The office chair and recliner now stretch sideways for big riders only: up to 1.5x on the office chair and 1.6x on the recliner. The base, casters and wheels stay the same, and the stretch is visual only. For example, Big Dave gets 1.45x on the office chair and 1.35x on the recliner. Armrest overlap dropped from 380–1,560 cm³ to 0–108 cm³. Total validation failures went from 302 to 288. Published as build 6c5fdb57.
- **Decision:** Kept. Failure surfaced: the stricter in-game ray checks found problems the earlier "28/28 fitted" claim missed. The rugby player's and The Agent's lower backs went 1 to 4 cm into backrests, the rugby player hovered on the office chair, and some arms and thighs went into armrests. Chain: P29 then P30 then P31.

<a id="p31"></a>
### P31 · "Yes, fix backrests" (plus knees, stick on the ground, map props)
- **Date:** Nov 8, 2026, 4:24 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** code, 3D art, level design
- **Wanted:** The backrest failures fixed. The repair report's heading also records further notes from David during the run: "knees are bugging", "stick needs to push off the ground", "desks grounded, random props on the race way".
- **Prompt:**
  > Yes, fix backrests
- **What came back:** Most "backrest" failures were mislabelled; they were really flanks in armrest pads. Widening now continues until the armrests are clear. The rugby player's hip joint had been 14 cm below the seat, and that is fixed. Seat failures went from 22 to 12. Knee movement relative to the hips went from 12.4 cm to 1.7 cm. The stick tip now plants on the floor and stays still while the chair rolls past; 24 of 28 pairs plant. On maps, the 27 floating cubicle desks got side panels, 6 knockable props in the lane were removed and 5 moved to the walls, and dropped paper stacks expire after 25 s. Bot race wins dropped from about 2:00 to 1:40, and slip ejects from 57 to 18.
- **Decision:** Kept, with a trade-off stated plainly. Stick-to-chair failures rose from 15 to 22, because the planted stick grazes armrests by 1 to 3 cm. The Agent and the knight still could not reach the floor. Lowering the widening trigger for everyone was tried and rejected, because slim riders got 1.65 to 1.7x chairs. Chain: P30 then P31 then P32.

<a id="p32"></a>
### P32 · "Yes, fix those two" (The Agent's and the knight's sticks)
- **Date:** Nov 8, 2026, 6:20 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** code
- **Wanted:** The two riders whose sticks could not reach the floor to plant them too.
- **Prompt:**
  > Yes, fix those two
- **What came back:** The cause: The Agent's stick hand is on his clipboard about 0.75 m in front of him, and the knight can only hold his lance below its guard (1.07 m of reach). The stick now plants wherever the floor is reachable and gets longer only where needed. The knight's lance is 1.5x (about 2.4 m) on the bar stool. Now 27 of 28 pairs plant. An independent code review found four real issues, all fixed. Published as build 0c97b8f7.
- **Decision:** Kept. Still left: Big Dave's grabber could not reach from the bar stool, the knight's longer lance stood too tall at rest, and The Agent's knees still moved. Chain: P31 then P32 then P33.

<a id="p33"></a>
### P33 · "work on all of these."
- **Date:** Nov 8, 2026, 8:10 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** code
- **Wanted:** The three items left over from P32.
- **Prompt:**
  > work on all of these.
- **What came back:** Big Dave's grabber telescope now reaches the floor from the stool, so all 28 pairs plant. Only the shaft below the hand lengthens now, so the knight's lance top sits 0.76 to 0.86 m above his hand at rest instead of about 1.26 m. The Agent's knee movement went from 4.9–5.6 cm to 2.9–3.7 cm. A code review found that a lengthened pointer would stretch Ms. Chalk's glove; this was fixed and measured. Published as build d2abb012.
- **Decision:** Kept, partly solved. Claude stopped at about 3 cm on The Agent's knees, because the rest comes from the stick arm keeping the stick out of his body. In two bot races the player bot did not finish (also seen in earlier runs).

<a id="p34"></a>
### P34 · Physics brief: wheels sinking through the floor
- **Date:** Nov 8, 2026, 9:11 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** code
- **Wanted:** A real physics fix for wheels clipping through the floor in turns and leans, without losing the chaotic feel.
- **Prompt:** Pasted long-form prompt. Key lines ([full prompt](docs/prompt-archive/P34.md)):
  > Whenever the player turns sharply, leans sideways, drifts, or causes the chair to tilt, the wheels frequently clip through or sink below the floor.

  > Do not solve the problem by disabling leaning, removing tipping, locking every rotation axis, or forcing the chair to remain completely upright. The realistic, chaotic movement is part of the game's appeal.
- **What came back:** (Reported at the end of the P35 turn and in REPAIR_REPORT "Follow-up 5".) Root causes: the caster supports were soft raycast springs with no stop, so a lean sank the outer supports 7 to 9 cm. The supports also did not line up with the visible casters, and the floor paint was raised slabs. The fix uses stiff tyre springs plus one convex bump stop per caster, and floor paint became thin decals. Worst wheel depth went from 9.4 cm to 0.2 cm. During the run David also asked to rename the rugby player; he became "The Sports Crashout" (report: "owner request").
- **Decision:** Kept. Trade-off: chairs now skid in a hard turn instead of rolling over, which changes cornering grip a little. A one-line switch reverts it. Chain: P29 (wheels) then P34, and later P34 then [P66](#p66) (the wheels still looked sunk to the team).

<a id="p35"></a>
### P35 · "also the sticks are still goign throught the charachters hands"
- **Date:** Nov 8, 2026, 9:32 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** code, 3D art
- **Wanted:** Sticks that do not pass through hands.
- **Prompt:**
  > also the sticks are still goign throught the charachters hands
- <a id="p35b"></a>**Mid-turn brief (P35b):** at 9:41 PM, while Claude was working, David pasted a long brief that opens "OFFICE CHAIR CHAOS — COMPLETE MAIN MENU CHARACTER PHYSICS, ANIMATION, RIGGING, AND VISUAL QUALITY OVERHAUL" ([full prompt](docs/prompt-archive/P35b.md)). This is the "owner's menu brief" in Claude's report.
- **What came back:** The reply also covered a first main-menu pass, which it calls "the change of priorities". The report lists it as "Main menu character pass (owner's menu brief)". Resting hands are fused to the skin under them, and the stick arm, a shared torso sway, a leg drop and head glances were dragging that skin. In the menu, hands now stay planted, the stick arm is not posed, and each character got an idle personality (for example, Big Dave breathes deeply and the Salaryman slouches). Idle warping went from 9.7 cm to 2.6 cm worst. No hand points were inside a stick. Published as build d0fe96de (per the report).
- **Decision:** Partly kept. Failure: sticks now stood 16 to 30 cm beside the hands, not in them. The hands have no fingers to grip with. In races the stick still passed through the palm. Chain: P35 then P36.

<a id="p36"></a><a id="p37"></a>
### ★ P36 · Main-menu warping brief, with "verified visual comparisons" as the measure (folds P37)
- **Date:** Nov 8, 2026, 10:34 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser · **Craft:** 3D art, code, UX/UI
- **Wanted:** Characters in the main menu that do not warp, checked with real before-and-after images, while David slept.
- **Prompt:** Pasted long-form prompt plus a typed closing line. Key lines ([full prompt](docs/prompt-archive/P36.md)):
  > Characters are warping in ways that should be physically impossible. When one body part moves, completely unrelated body parts stretch, twist, distort, or move with it.

  > Do not fix the problem by: [...] Hiding broken body parts. [...] Shrinking characters to make distortion less noticeable.

  > make varified visual comparisons your measure of success. i want you to run through the night, if you need approval for somehting go with the recommeneded option as i cant click while im away
- **What came back:** (The work ran in the turn logged as **P37**, "[Request interrupted by user]".) Claude made one-bone pose sheets and heat maps for every character. Root cause: weight smoothing spread across contact points such as a hand resting on a knee. Foreign-vertex moves went from 39,900 to 24,552; for example, Ms. Chalk's arm poses went from 701 to 104. From David's screenshots, Ms. Chalk's legs through the bar stool were fixed (610 cm³ to 0), and the pointer through her body led to a new stick solver. Over 20 s of idle, 27 of 28 previews had no stick inside a body or chair. The hover wheels were turned 180° at David's request. Validation failures went from 288 to 270. Published as build 486c0d23.
- **Decision:** Kept. Failures stated in the report: on Big Dave, The Agent and the Crashout, palm and trousers are one surface in the Tripo models, so a raised arm drags the knee by 8 to 13 cm. That needs a model edit. Most sticks still lean 10 to 45 cm from the hand. Placing the stick costs about 50 ms (136 ms worst) when switching riders. Chain: P35 then P36; P36 then P38 (Claude corrects its own numbers).

<a id="p38"></a>
### P38 · "what do you think we should fix next in the next 6 hours"
- **Date:** Nov 9, 2026, 12:53 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** code (planning)
- **Wanted:** A plan for the next six hours.
- **Prompt:**
  > what do you think we should fix next in the next 6 hours
- **What came back:** First, Claude corrected its last report. The "27 of 28" stick figure came from a version before its final tweaks; one snapshot of the published build showed 2 of 28 with small overlaps. It also had not run bot races after moving stool riders up to 17 cm. Its plan: re-verify (45 min), separate the fused palms from the knees (3 h), fix party mode on the public link (1 h), then rebuild and publish. It noted that Tripo regeneration would cost credits and might change the characters' look.
- **Decision:** Plan accepted in P39, but most of it was parked when a new brief arrived (see P39). It is a useful example of the AI admitting an over-claim when asked to plan.

<a id="p39"></a>
### P39 · "Yes, start" (became the overnight race-map session)
- **Date:** Nov 9, 2026, 12:54 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, background research agents · **Craft:** level design, code
- <a id="p39b"></a>**Wanted:** At first, the P38 plan. A long race-map brief, **P39b**, then arrived during the run (pasted at 1:10 AM; [full prompt](docs/prompt-archive/P39b.md)). It opens "OFFICE CHAIR CHAOS — SIX-HOUR AUTONOMOUS RACING MAP RESEARCH, DESIGN, AND UNITY DEVELOPMENT SESSION". `OVERNIGHT_PROGRESS.md` says stick-hand separation and party mode "were next before this brief arrived", and the reports refer to the brief's parts up to "Part 21" (publishing off).
- **Prompt:**
  > Yes, start
- **What came back:** About 4 h 40 min of work (`RaceMapDevelopment/FINAL_REPORT.md`):
  - **Research:** written research on 20 games and 60 courses, plus GTA course notes and race-length targets (sprint 40–60 s, standard 60–90 s, spectacle 90–130 s).
  - **Designs:** 14 original map ideas, ranked by three judge agents.
  - **Maps:** three new playable maps with a track selector. Hot Desking: bots best 80.0 s, median 91.0 s. Last Slice: 55.2 / 68.5 s. Afterparty in Orbit: 89.7 / 98.0 s.
  - **Checks:** validation 554 pass, 0 fail. Not published.

  At 02:10 David saw that bots mistimed the elevator. Claude traced three causes and fixed them.
- **Decision:** Kept, not published. Afterparty in Orbit scored last (5.70), but it was built because the P39b brief asked for it, a party with a fire-breathing dragon and an elevator to space (`MAP_RANKINGS.md`: "The owner's headline idea"). Failures: the Last Slice lift still takes a median 20 s against about 11 s expected. Bots still burn on Hot Desking flames about 1.3 times per race. The research web-search budget ran out, and the audit found about 88 claims tagged as verified that rest on excerpts. No human drove the maps. Chain: P39 then P40 then P41.

<a id="p40"></a>
### P40 · "make the maps look nicer use assets from tripo, unity, and blender"
- **Date:** Nov 9, 2026, 11:05 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, browser pane (Tripo) · **Craft:** 3D art, level design
- **Wanted:** The three new maps dressed with real models.
- **Prompt:**
  > make the maps look nicer use assets from tripo, unity, and blender
- **What came back:** None of the three sources worked as asked. Blender was not installed, Unity's AI generators were not in the project, and Tripo was signed out. Claude dressed the maps with the existing Tripo props, free community models and Unity-made textures and effects. Hot Desking got bench desks and posters, Last Slice a pizza lobby, and Afterparty a disco hall and a starfield with Earth. It fixed signs that showed through walls. Bots finished in about the same times. Last Slice and Afterparty cost about 1.4 to 1.5 times the draw calls of Overtime Circuit. Before and after shots are in `RaceMapDevelopment/evidence/shots/` (`before_*`, `after2_*`).
- **Decision:** Kept. The Tripo hero models waited on David's sign-in (P41). Blender was offered (about 350 MB) and not taken up in this range.

<a id="p41"></a><a id="p42"></a><a id="p43"></a>
### P41 · "Signed in now": Tripo hero models (folds P42, P43)
- **Date:** Nov 9, 2026, 2:13 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Tripo AI in the browser pane, Unity MCP · **Craft:** 3D art, build/publish
- **Wanted:** The landmark models generated and placed.
- **Prompt:**
  > Signed in now
- **What came back:** Tripo was waiting for a 6-digit sign-in code, and Claude left that for David to enter. With 165 credits at 55 per model by default, Claude switched to a cheaper standard setting at 25 each (per `UNITY_IMPLEMENTATION_LOG.md`: H3.0, standard quality). It made six models: Gary the robot dragon, a DJ booth, a satellite, a giant pizza slice, a Chief Happiness Officer statue and fire extinguishers. That used 150 of 165 credits. All six faced sideways by default, so Claude turned them to face the right way and shrank the satellite to a sensible size. Validation: 602 pass, 0 fail.
- **Decision:** Kept. Failure: the seventh model (pizza box stack) was not affordable and kept its stand-in. Folded follow-ups: **P42** "Not yet" (do not publish), then **P43** "ok publish it". Published on Nov 9 at 14:59 as build e1d694aa, with the old build kept for rollback.

<a id="p44"></a><a id="p45"></a>
### P44 · Luc's email changes: sounds, pushers, cleaner props (folds P45)
- **Date:** Nov 10, 2026, 5:07 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser and browser pane · **Craft:** sound, 3D art, code, build/publish
- **Wanted:** The game updated from Luc's email (his Nov 9 email per `LUC_FEEDBACK_REPORT.md` and P46), and a new link.
- **Prompt:**
  > use this in the email to help you update it. then produce a new link
- **What came back:** (`UNITY_IMPLEMENTATION_LOG.md`, "Classmate email changes")
  - **Mesh chair:** the speckled texture became a clean charcoal, and the backrest holes were filled.
  - **Props:** the whiteboard and desk (with the "monitor in the back") were rebuilt cleanly at the same size.
  - **Sounds:** Luc's four sounds were wired in: giggle on paper-stack or pen hits, wall hit, a rolling loop that follows speed, and a tyre screech.
  - **Music:** it speeds up during a protein bar boost.
  - **Pushers:** a new PUSHER option with Rowing paddle, Pool noodle, Leaf blower and Broom handle.
  - **Testing:** in two bot races the sounds fired (47 screeches, 17 wall hits, 14 giggles). Build 86 MB, published as cfd0c926.
- **Decision:** Kept. Failures caught: the leaf blower came in upside down, the pool noodle was about half a metre thick, and the chair backrest had real holes. All were fixed. The new map idea and per-map music named in the email were not attached. Nobody had listened to the sound mix. Folded **P45** ("give me the link for the new build"): same link, now build cfd0c926. Chain: P44 then P46.

---

## Sprint 2 (Nov 12 to 25)

<a id="p46"></a><a id="p47"></a>
### ★ P46 · Luc feedback brief with priorities and status words (folds P47)
- **Date:** Nov 12, 2026, 1:23 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, Gmail connector, headless browser · **Craft:** sound, code, 3D art, level design, build/publish
- **Wanted:** Every point in Luc's follow-up feedback fixed and proven in the WebGL build.
- **Prompt:** Pasted long-form prompt quoting Luc. Key lines ([full prompt](docs/prompt-archive/P46.md)):
  > IMPORTANT: The map music has already been added to the project. Do not reimport, replace, or recreate it.

  > Luc reported: "None of the 3d objects that I loaded as things to push a chair with are in the new link."

  > Luc stated: "Also the music doesn't speed up when a protein bar is eaten."

  > Distinguish between implemented, tested in Editor, tested in WebGL, and published. Do not fabricate test results or claim successful deployment without evidence.
- **What came back:** Claude used the Gmail connector because the browser pane was signed out. It wrote pure logic classes for the music boost and the collision sounds and added a giggle cooldown. Folded **P47** ("im signed in now"): Claude read the class thread for Luc's latest message and found nothing newer. Results are in the P48 entry and in `RaceMapDevelopment/LUC_FEEDBACK_REPORT.md`, which uses the brief's exact status words.
- **Decision:** Kept. The brief's own premise was wrong: the project had no music files. Every map plays one code-generated track, and Claude reported this rather than pretending. Luc's map concept image was never attached, so it was marked "Blocked". Chain: P44 then P46 then P48.

<a id="p48"></a><a id="p49"></a><a id="p50"></a><a id="p51"></a>
### P48 · Pushers become optional skins for riders without their own stick (folds P49, P50, P51)
- **Date:** Nov 12, 2026, 1:28 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP, headless browser, browser pane · **Craft:** code, 3D art, sound, level design, build/publish
- **Wanted:** A design call made during the run: Luc's pushers as skins for riders who do not have a signature stick.
- **Prompt:**
  > apply the new push off objects as optional object skins for the charchaters who dont have designated sticks yet
- **What came back:**
  - **Why the pushers were "not in the link":** they were in the build but buried in Customize, and bots never used them.
  - **Pusher skins:** The Agent, The Salaryman, The Sports Crashout and The Gamer can swap the broom for the paddle, noodle or blower. Big Dave, Ms. Chalk and Sir Roundtable keep their locked sticks. Bots wear random skins, so pushers appeared in 6 of 8 test races. Each pusher gives feedback on a push (puff of air and leaves, boing, swish), and handling is identical for all.
  - **Clipping:** 0 failures in 256 checks. This needed a validator fix, because the checker had treated the paddle's thin shaft as wide as the blade.
  - **Music:** now ramps to x1.2 in about 0.2 s and eases back over about 0.7 s.
  - **Audio:** giggle cooldown 1.6 s. The audio self-test passes 51 of 51.
  - **Maps:** additions only on all four maps (signs, fans, a printer spewing paper, a "Head Office" station in orbit).
  - **Validation:** 1,510 pass, 265 fail (baseline 272 fail).
- **Decision:** Kept and published. Failures:
  - Slimming the paddle first made clipping worse (24 to 32 failures) before the fix.
  - A bug in Claude's own test code froze the editor. Claude had to force-close it, which signed the editor out, and the upload failed.
  - Folded **P49** ("Signed in"): still anonymous. **P50** ("Signed in"): Claude restarted the editor, and the upload went through as build 2bc674b4 at 15:17. The sign-in had not reached the editor because the Hub signed in after the editor started.
  - Folded **P51** ("i did it"): David accepted the Unity Play consent prompt himself. The live link then loaded to the main menu.
  - Nobody heard the protein-bar music speed-up in a browser, the mix was not checked by ear, and nothing was tested on a phone.

<a id="p52"></a><a id="p53"></a>
### P52 · Organic tracks: Mail Room, Warehouse and an Office retrofit (design only)
- **Date:** Nov 18, 2026, 2:04 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus). The prompt was drafted with ChatGPT; the paste still opens with the chatbot's own preface. Claude Code used parallel design subagents and published the result as a Claude document. · **Craft:** level design
- **Wanted:** A new track philosophy where the office itself sets the race path, with no painted track or artificial barriers. Also two new maps (Mail Room and Warehouse) and ideas for making the existing Office map feel like a real workspace.
- **Prompt:** Pasted long-form prompt. Key lines:
  > Here is a structured prompt ready to paste into Claude to overhaul your track design and build out the new maps for your chair racing game:
  >
  > Right now, our existing Office map feels too much like a traditional race track artificially placed inside an office. Instead, I want the actual environment itself to dictate the race path.
  >
  > Bullet Environmental Features: Incorporate elements like sorting tables, rolling mail carts, conveyor belts (acting as speed boosts or hazards), towering stacks of cardboard boxes (destructible obstacles), and pneumatic tube stations.
  >
  > Bullet Office Map Retrofit: A few quick suggestions on how to make our current Office map feel more like an organic workspace rather than a painted-on track

  [full prompt](docs/prompt-archive/P52.md)
- **Folded in:** P53 ("continue").
- **What came back:** Claude first measured the chair physics limits so the designs would stay buildable. Five designer agents and three judge agents then ran. The result was a design document, "Office Chair Chaos: Organic Tracks and Two New Maps". It had a design philosophy section, a Mail Room section, a Warehouse section, an Office retrofit section, top-down layout drawings for both new maps and build notes. Claude moved overlapping labels on the drawings after looking at them, and it removed an unsupported time estimate from the build order.
- **Decision:** Kept as the design. The prompt asked for a "Design Breakdown", so a document is what came back and none of it was built. P54 shows David noticing this gap. Chain: P52 then P54/P55 then P61/P62.

<a id="p54"></a><a id="p55"></a><a id="p56"></a>
### P54 · "did you implement the update?" and the go-ahead
- **Date:** Nov 18, 2026, 3:35 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** level design, code
- **Wanted:** To find out whether the design was in the game yet, and then to get it built.
- **Prompt:**
  > did you implement the update?

  then (P55, 3:36 AM):
  > Yes, start building
- **Folded in:** P55 ("Yes, start building") and P56 ("continue").
- **What came back:** Claude answered "No. So far I've only written the design document". The live link was still the Nov 12 build with Luc's fixes. Claude proposed an order of work: the Office retrofit first, then a rough Mail Room with chair-lab tests, then the Warehouse. Each step would get bot races, a browser test and David's OK. After the go-ahead, Claude wrote a compile helper and started four builder agents: the Overtime retrofit, a Hot Desking re-skin, the Mail Room and the Warehouse. Each draft had to pass a reviewer and compile with zero errors. Hot Desking passed review with no fixes.
- **Decision:** Kept. The human check here turned a design document into a build.

<a id="p57"></a><a id="p58"></a><a id="p59"></a>
### P57 · "why do we have to open this in cursor?" (tool-chain question)
- **Date:** Nov 18, 2026, 4:09 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** build/publish (tool chain)
- **Wanted:** To know why other software was opening and whether everything could happen inside Claude.
- **Prompt:**
  > why do we have to open this in cursor or another software, can we do this all in claude?

  then (P59):
  > disregard my last message
- **Folded in:** P58 (the interruption marker) and P59 ("disregard my last message").
- **What came back:** Claude explained the setup:
  - The Unity editor has to run, because Unity compiles the scripts, runs the physics for testing and makes the WebGL build. Claude drives it remotely through a connector.
  - David was only needed for account sign-ins (Unity, Tripo, Gmail), because Claude may not enter passwords.
  - Cursor was probably just the default Windows app for `.cs` files and was not part of the pipeline.
  - Skipping Unity would mean rebuilding the game in another engine.

  After "disregard", Claude went back to the build. The Office changes compiled and three bot races per map started.
- **Decision:** Question answered. David continued with the same tool chain.

<a id="p60"></a><a id="p61"></a><a id="p62"></a>
### P60 · Keep going for hours, then publish (Mail Room and Warehouse built and tested)
- **Date:** Nov 18, 2026, 4:14 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP; headless Edge for the release smoke test; Unity Play · **Craft:** level design, code, build/publish
- **Wanted:** The new maps and retrofit finished and polished, then published.
- **Prompt:**
  > okay, continue for the next few hours make sure the updates are completed and done well

  then (P61, 4:25 AM):
  > once done publish a new link/update the old link

  then (P62, 6:13 AM):
  > is it published yet?
- **Folded in:** P61 (219 tool calls in that turn) and P62.
- **What came back:**
  - **Regression checks.** Overtime ran 95–116 s with 0 wipeouts, in line with its earlier 94–111 s. Hot Desking had a 97.7 s median against 97.0 s before.
  - **Mail Room "Return to Sender" hairpin.** Bot races, a tilt logger and two independent code reviews (8 + 4 reviewer agents) found that bots kept tipping over there. The cause was a 0.3 m platform drop inside the turn. It twisted the floor quads into a "14 degree sawtooth", and splitting only some quads left T-junctions that caught the 2.5 cm caster spheres. Claude moved the drop to the straight before the hairpin, with a peak slope of about 3.6°.
  - **Blowback "burn loop".** Bots waiting at the blowback were burned every 7 s and respawned into it. Fixed.
  - **Hollow walls.** Bots were pushed through thin walls and got stuck behind them. Claude filled them with invisible solid boxes: 18 wedge slices behind the hairpins, and none of 3,416 lane samples hit them.
  - **Warehouse ramp lips.** Fixed by sinking the solids 4 cm. The Warehouse then had 0 wipeouts in 3 races.
  - **Publish.** Claude backed up the live build (`Builds/Office Chair Chaos_2bc674b4`, 87 MB), made a WebGL build and smoke-tested a Mail Room race in headless Edge with no console errors. It then published to the same Unity Play link as build cf249380.
  - **Final numbers.** Mail Room had 2 wipeouts in 3 races, 9 of 12 riders finished, median 105 s. The Warehouse is one 366 m lap.
- **Decision:** Kept and published. Claude reported one problem left on purpose: the conveyor belt still caused about one wipeout per three bot races on lap 1, because the belt is meant to be a hazard. It also said: "Nobody has played the new maps by hand yet, and I haven't tried them on a phone." Chain: P61's belt leftover then P64's bot speed caps on the belt.

<a id="p63"></a>
### P63 · Forgotten Leftovers gas-boost item
- **Date:** Nov 20, 2026, 4:59 PM AZ · **Who:** written by Luc Fourie (emailed to David on Nov 20, 1:50 PM, subject "tripo assets and prompt for fart", with the model and the sound attached); pasted by David · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** code, 3D art, sound, UX/UI
- **Wanted:** A new boost item, a rotten burrito lunchbox that gives a 10-second fart-propelled boost. Luc supplied the model (`rotten food 3d model.glb`) and the sound (an MP3); David downloaded them from Luc's email.
- **Prompt:** Pasted long-form prompt. Key lines:
  > Add a complete “Forgotten Leftovers” boost item to my existing Unity mobile chair racing game using these attached assets:
  >
  > - Forgotten_Leftovers_FBX.zip — textured rotten burrito lunchbox model.
  > - fart-boost-10s.wav — ten-second fart propulsion sound.
  >
  > - The character becomes gassy and continuously farts to propel the chair forward for exactly 10 seconds of active gameplay.
  > - Do not stack boost multipliers, duplicate activation, or extend the timer through repeated taps.
  >
  > VALIDATION
  > Verify collection, one-use activation, simultaneous steering, exact duration, braking during boost, no stacking, pause/resume, and cleanup after every cancellation path. Confirm other items still work.
  >
  > Identify anything that still needs testing on a real phone. Do not claim tests passed unless you ran them.
  >
  > i also downloaded in my files the files attached to this within th elast 10 minutes

  [full prompt](docs/prompt-archive/P63.md)
- **What came back:**
  - **Tooling trouble first.** The Unity connection offered no tools at first, and it turned out the Unity editor was not running. Claude launched it.
  - **Assets differed from the brief.** The zip held a GLB model and a 10.03 s MP3, not an FBX and a WAV. Claude used them as they came.
  - **Code.** Claude wrote `LeftoversBoost.cs` and `ForgottenLeftoversItem.cs`. It added a dedicated gas modifier in `ChairMotor` that never touches the protein bar's multiplier.
  - **Asset builder.** It reduces the 17,924-triangle model to LODs of 2,626 and 512 triangles.
  - **Pickups and roll.** There are visible lunchbox pickups in every second item row. The item is also in the random roll as a catch-up item (weight 0.08 for the leader, 0.22 for last place).
  - **HUD.** A lunchbox icon on the ITEM button and a GAS bar with a countdown.
  - **Tuning.** +35% top speed, 3.4 m/s² of drive, exactly 500 physics steps (10.000 s), fart volume 0.34 with fades.
  - **Where it departs from the brief, and why.** The project has no SFX mixer, so the sound follows the game's sound setting. The riders have no animation clips, so the "eating gesture" is a squash-and-chomp.
  - **Test.** The Play-mode test `OCCLeftoversTest` passed 20 of 20 checks (`RaceMapDevelopment/FORGOTTEN_LEFTOVERS.md`, `evidence/leftovers_test.md`). The work finished in the P64 session (the item is dated Nov 22).
- **Decision:** Kept, with the format changes noted above. Later fixes in P64 and P66 changed the gas boost. Chain: P63 then P64 (lean taper and bot no-boost zones) then P66 (taper measured against the floor, rider-only squash).

<a id="p63b"></a>
### P63b · Luc's UI, controls and first-minute brief (pasted while Claude was working)
- **Date:** Nov 22, 2026, 1:27 PM AZ · **Who:** written by Luc Fourie (emailed to David on Nov 19, 12:17 PM, subject "prompt for improved game user interface because it was too wordy"); pasted by David · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** UX/UI, controls, code
- **Wanted:** A clearer opening menu, a simpler race setup, easier two-thumb touch controls, a better first minute for new players, and a cleaner HUD, without losing the chair chaos.
- **Prompt:** Pasted long-form prompt. Key lines ([full prompt](docs/prompt-archive/P63b.md)):
  > Preserve the game’s identity: funny office-chair physics, pushing with a stick, wobbling through corners, collisions, and entertaining wipeouts. Make the controls easier to understand while keeping room for skill.
  >
  > Target: a returning player can start their last-used race in no more than two taps from the main menu.
  >
  > All prompts must match the active input method. On mobile, show “Tap the item button” or highlight that button instead of keyboard/controller instructions.
  >
  > Do not turn the chair into a conventional car or remove all instability. The goal is controllable chaos.
  >
  > Make Race Again the primary action, with Change Track and Menu secondary.
- **What came back:** The brief arrived while Claude was still on P63, so the work ran in the P64 session (see [P64](#p64)). Claude's UX pass, reported in `RaceMapDevelopment/UX_PASS_REPORT.md`, added a menu led by QUICK RACE, race setup with track previews, Training in 7 steps, touch presets (Classic, Simple, Easy) and a left-handed layout, multitouch fixes, hold-to-reset, a next-turn cue and a results screen with RACE AGAIN first. The UX test passed 24/24.
- **Decision:** Kept and published in [P65](#p65). Claude's first report said QUICK RACE starts in one tap; it is two, which meets the brief's own "no more than two taps" target, and Claude corrected the report. Nothing was tried on a real phone, which the brief asked to be stated.

<a id="p64"></a>
### P64 · Tripo props across the maps (plus the UX pass and item-tilt fixes)
- **Date:** Nov 22, 2026, 1:32 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP; the project's TripoOptimizer for the Tripo GLBs · **Craft:** 3D art, level design, UX/UI, code
- **Wanted:** The Tripo models in the attached zip placed on the maps that need them. The eight models are the ones Luc emailed to David on Nov 18 (subject "tripo assets"): mail cart, sorting workstation, conveyor belt, pneumatic mail station, pallet rack, pallet ramp, forklift and shipping crate.
- **Prompt:** (the attached file path is shortened here)
  > tripoassets.zip"
  > also incorporate these assets across maps which need them
- **What came back (402 tool calls):**
  - **Tripo props.** Eight models: conveyor, crate, forklift, mail cart, pallet rack, pallet ramp, sorting desk and tube station. Claude optimized them, registered them and placed them visual-only, with no colliders. These match features named in P52.
    - Mail Room: the mail cart on the Trolley Run, three tube stations, four conveyors on the shelving tops, and rack end frames with a crate.
    - Warehouse: the forklift model on the forklift crossings, crate stacks, and a despatch corner with sorting desks and pallet ramps. The sorting desks were first tried in the Mail Room, but they were hidden behind 1.5 m walls, so they moved here.
  - **UX pass.** In the same session Claude finished a UX pass based on "the UX brief", which is Luc's brief, [P63b](#p63b). The pass added:
    - a new menu hierarchy with QUICK RACE;
    - race setup with track previews;
    - Training in 7 steps;
    - touch presets (Classic, Simple, Easy) and a left-handed layout;
    - multitouch fixes, hold-to-reset and a next-turn cue.

    The UX test passed 24/24. Screenshots at 5 screen sizes found and fixed two display issues (`UX_PASS_REPORT.md`).
  - **Bot races.** 2 per map on all 6 maps, items on. New tip-overs came from speed items: Mail Room 7 in 5 races, Hot Desking 8 in 8. The fixes:
    - the gas drive now backs off from 5° of lean and is fully off by 15° (it was 12–30°);
    - new bot no-boost zones;
    - bot speed caps on the Mail Room belt (3.2 m/s) and ramp (3.6 m/s).

    After the fixes, the Mail Room had 0 tilts in 4 races and Hot Desking 3 in 8.
  - **Code review.** Six AI reviewers, with two skeptics per finding, found 3 real bugs, all fixed:
    - the Enter key stacked duplicate pop-ups;
    - crash tips stayed on screen after the finish;
    - protein-bar bots ignored the Mail Room speed caps.

    Retests: UX 24/24, Leftovers 20/20, 12 bot races with 0 tilts.
- **Decision:** Kept. Failures named plainly in the reply:
  - Claude broke its own rule by saving a test-script edit while Play mode was running.
  - Its report wrongly said QUICK RACE starts in one tap. It is two taps, and Claude corrected the report.
  - Last Slice lost more riders at the lift with items on. An A/B test showed the new braking rule was not the cause, so Claude left it alone.
  - Nothing had been tried on a phone.

<a id="p65"></a>
### P65 · Build and publish (UX, Leftovers and Tripo update)
- **Date:** Nov 22, 2026, 7:07 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP; headless Edge; Unity Play · **Craft:** build/publish
- **Wanted:** The Nov 22 work live on the public link.
- **Prompt:**
  > Build and publish
- **What came back:** Claude backed up the live build (`Builds/Office Chair Chaos_cf249380`) and launched the editor. The WebGL build was 92.5 MB with no errors. Claude also checked the build log for the earlier rendering problem where all the 3D disappeared in release builds; lit 3D was present. A headless smoke test ran the menu, race setup, the intro card and an Overtime race. The build was published to the same Unity Play link as e892cc0d. Claude did not click Unity Play's "I consent" pop-up, as David had asked before.
- **Decision:** Kept and published. Still not tested: a real phone, and Party Mode with phones joining. The phone-controller pages cannot run on Unity Play.

---

## Showcase polish (Nov 26 to Dec 2)

<a id="p66"></a>
### ★ P66 · QA overhaul: wheels sinking into the floor, and a full audit
- **Date:** Nov 29, 2026, 5:41 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP · **Craft:** code, 3D art
- **Wanted:** A root-cause fix for chair wheels that looked like they faded or sank into the floor, plus a full audit of rendering, physics, characters, wheel cosmetics, all three modes, the camera, controls and performance.
- **Prompt:** Pasted long-form prompt. Key lines:
  > Perform a comprehensive audit, debugging, and repair of the entire existing Unity game. Do not simply fix the most obvious bugs.
  >
  > 1. Fix the Wheels Clipping Into the Floor — Highest Priority
  > Currently, the office chair wheels appear to fade, sink, or partially disappear into the floor.
  >
  > Do not simply raise the entire chair or artificially offset the wheel models to conceal the problem. Identify and correct the underlying issue.
  >
  > One of the most important aspects of this game is that the chairs should behave like actual office chairs, rather than generic racing vehicles with office chair models placed on top.
  >
  > Do not claim a bug has been fixed unless it has been appropriately tested.

  [full prompt](docs/prompt-archive/P66.md)
- **What came back (217 tool calls):**
  - **The wheels.** The physics contact was already correct. The sinking the team saw had four visual causes:
    1. Floor art with no collider sat 3–34 mm above the real floor.
    2. Wheel shapes ignored chair tilt; the Hoverboard dug in by up to 4.0 cm.
    3. The menu chair stood 4 mm inside the turntable carpet.
    4. Wheels cast no shadows, and dust puffs covered them.

    All four were fixed. Across 140 test rigs (4 chairs × 7 wheels × 5 setups), the worst depth went from 4.0 cm to 0.3 cm. Every floor layer under a wheel is now at most 3.5 mm above the collider.
  - **22 other bugs fixed**, for example:
    - "WRONG WAY" showing on hairpins;
    - race positions freezing on bendy sections;
    - respawns behind walls;
    - Hot Seat reset spam;
    - a wrong Joust "BACK IN" countdown;
    - camera clipping;
    - gamepad pause;
    - landings throwing the rider off;
    - the gas boost cutting out on slopes;
    - Neon, Hoverboard and Gravity wheels not glowing.
  - **Tests.**
    - Tilts in a 12-race regression: 2, against 9 on Nov 22.
    - UX test: 24/24, twice.
    - Hot Seat and Joust bot matches: all finished with winners.
    - Console errors: 0.
  - **Report.** `RaceMapDevelopment/QA_OVERHAUL_REPORT.md`, with before and after shots in `evidence/qa/before` and `evidence/qa/after`, plus restore steps.
- **Decision:** Kept. Failures and open items named in the report:
  - Claude's first wheel fix made some ram rigs worse (up to 1.3 cm on H04). The probe caught it and Claude reworked the fix.
  - The second review found 8 problems in Claude's own changes, all fixed.
  - Claude saved scripts without checking whether a test chain was still running.
  - The Leftovers test passed 20/20 in only 5 of 10 runs. The failing check drives at full boost without braking and hits a wall; the same happens with the old physics.
  - Swivel-caster physics was not done.
  - "Whether the chairs feel right needs a person to play them."

  Chain: P34 then P66; P66 then P75/P77 (the wheel fix on the showcase slide).

<a id="p67"></a><a id="p68"></a>
### P67 · Build and publish the QA overhaul (refused, then signed in)
- **Date:** Nov 29, 2026, 8:06 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Unity MCP; headless Edge; Unity Play · **Craft:** build/publish
- **Wanted:** The QA overhaul live.
- **Prompt:**
  > Build and publish

  then (P68, 9:49 AM):
  > Signed in
- **Folded in:** P68.
- **What came back:** The build was 92.5 MB with 0 errors and lit 3D intact. It passed a headless run from the menu through Quick Race into a running race. **The publish was refused because the Unity editor was not signed in**, and Claude cannot sign in for the user. The live build was backed up (`Builds/Office Chair Chaos_e892cc0d`). After David signed in, Claude uploaded the existing build with no rebuild. The live link then served b7199157. The public page itself stayed behind Unity Play's consent pop-up, which Claude left alone.
- **Decision:** Kept and published after the human sign-in. Claude said real-phone play was still the main open check, "especially how the wheels look and how the chairs feel."

<a id="p69"></a><a id="p70"></a><a id="p71"></a><a id="p72"></a>
### P69 · Final game submission: build the GitHub repo
- **Date:** Dec 2, 2026, 2:42 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome (Canvas, GitHub); git; headless Edge for trailer recording · **Craft:** docs, build/publish, trailer
- **Wanted:** The "Capstone - Final Game Submission" done: a public GitHub repo, due 4:30 PM that day.
- **Prompt:**
  > go into my chrome, look at Capstone - Final Game Submission. do the github

  then (P70, 2:43 PM):
  > we havent made the github yet, i have the presentation from round 1 but thats it

  then (P71, 2:51 PM, and P72, 2:52 PM):
  > Signed in
- **Folded in:** P70, P71 and P72 (two "Signed in" replies).
- **What came back:**
  - Claude read the assignment on Canvas, which showed the studio as David and Luc Fourie.
  - **Local repo.** README with a submission header, PLAN.md, a `.gitignore` and the round 1 pitch materials: 1,137 files, 120 MB. Builds, backups and raw Tripo models were left out. Claude checked every file for passwords and keys and found none.
  - **The only trailer was too short.** It was the 7.6 s pitch teaser, and the assignment needs 30–60 s of gameplay.
  - **P71 failure.** The Chrome tab was on GitHub's sign-up page through "Continue with Google". That would have created a second, empty account. Claude's reload also moved the tab back to sign-in. David signed in properly.
  - **P72.** Claude created and pushed the public repo `dbenjo-glitch/office-chair-chaos` and checked it while signed out. It recorded a gameplay trailer from the web build in headless Edge.
    - No JavaScript hook could reach the bot autopilot, so Claude steered with keyboard input from a screen-reading script.
    - The first pushed take was 53.9 s. The browser had first misreported it as 10.2 s.
    - Take 4 replaced it at 45 s, without the "stuck-on-a-table stretch".
  - The PLAN.md final-scope section was rewritten to "what we added and why" (7 rows). The reply says "as you asked": David had asked for it at 2:56 PM while Claude was working (see [Messages sent while Claude was working](#messages-sent-while-claude-was-working)).
- **Decision:** Kept. Claude flagged two problems before 4:30:
  - PLAN.md no longer covered the assignment's "what you cut and why".
  - The GitHub one-line description had typos ("Luc Foure", "jost", "moels").

  The sources do not show whether the description was fixed. Chain: P72 then P73.

<a id="p73"></a>
### P73 · "/what we changed and why"
- **Date:** Dec 2, 2026, 3:10 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus); git · **Craft:** docs
- **Wanted:** The plan section reframed so it covers both changes and cuts.
- **Prompt:**
  > /what we changed and why
- **What came back:** PLAN.md's section became "What we changed, and why", one table with 14 rows: planned at the Nov 4 pitch, what changed, and why. It covers what was replaced (native apps to web build, online play to local Party Mode, kicking to push sticks), what was added (6 tracks, Training and the UX pass) and what was cut or not finished (expansion roster, ragdoll, zero-gravity wheels, swivel casters, real-phone testing, recorded music). The README was updated to match. Claude noted that `/what` is not a command and read the line as a request.
- **Decision:** Kept. This is the version in the repo. Chain: the P72 rewrite ("what we added") then P73 ("what we changed"), which brought back the cuts the assignment asks for.

<a id="p74"></a>
### P74 · "show me the completed one in chrome before you submit it"
- **Date:** Dec 2, 2026, 3:12 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome · **Craft:** docs
- **Wanted:** To review the repo himself before anything was submitted.
- **Prompt:**
  > show me the completed one in chrome before you submit it
- **What came back:** The repo opened in Chrome at the README. Its table shows the studio, members, game, Unity Play link, the 45 s trailer, PLAN.md, the design docs, the prompt log and the round 1 pitch. Claude repeated the About-description typos and confirmed nothing was submitted on Canvas.
- **Decision:** David held the submission for more changes (P75). This was a human review gate.

<a id="p75"></a><a id="p76"></a>
### P75 · New "since round 1" slide and a real trailer intro
- **Date:** Dec 2, 2026, 3:19 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) with a background deck workflow and an independent checker; headless browser capture · **Craft:** pitch, trailer
- **Wanted:** A pitch slide on what changed since round 1, and a trailer with a proper intro and a modes section.
- **Prompt:**
  > not yet, for the presentation, i want you to add a new slide satteing what we added or changed since last time, include the fact that we polisehd the game more, ensured that wheels didnt glitch through floors, added new maps, and added the leftover boost.
  >
  > also for the trailer, make the intro more trailer like with a proper intro, introducing... chaos, and then include for around to 10  to 15 seconds a slide showing that we have jousting, hot potatoe and party mode
- **Folded in:** P76 ("continue").
- **What came back:**
  - **Trailer, 48 s.**
    - 0–13 s: black-screen beats ("Every office has rules." … "race the office chairs."), then "INTRODUCING..." and "CHAOS." with a screen shake.
    - 13–31 s: live racing.
    - 31–44 s (about 13 s): Joust, Hot Seat ("hot potato on wheels") and Party Mode, then "PICK YOUR CHAOS".
    - 44–48 s: the end card.

    The Joust and Hot Seat panels are screenshots from the Nov 4 build, because driving those modes live was not practical. The Party Mode lobby comes from the current build (`trailer/README.md`).
  - **Deck.** A new slide 7 with four cards: polish, wheels fixed, new maps, Leftovers boost.
- **Decision:** The trailer was kept. Two slide problems followed. The wheel before-and-after images were barely visible, which led to P77 (the fix agent had also swapped a drawn diagram onto the wheels card). The slide came after "The Ask", which led to P78 ("Yes, move it").

<a id="p77"></a><a id="p78"></a>
### P77 · "its ok if the wheel before and afte ris barely visible"
- **Date:** Dec 2, 2026, 3:39 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) · **Craft:** pitch
- **Wanted:** The wheels card should simply state the fix, without trying to prove it with images.
- **Prompt:**
  > its ok if the wheel before and afte ris barely visible, just say we did it because we did, and as a human/ the developer i can tell. so just leave it in there. no need to include images for that part

  then (P78, 3:44 PM):
  > Yes, move it
- **Folded in:** P78 (moving the slide before "The Ask").
- **What came back:** The wheels card became text only: "Wheels used to sink or fade into the floor. Our Nov 29 QA pass fixed it at the root cause," with a large FIXED. The "extra · after 5:00" label came off. Claude updated `deck.html`, the PPTX (image slide plus notes), the PDF, `speaker-notes.md` and the self-contained HTML deck, and backed up the originals in `RaceMapDevelopment/_baseline/pitch_2026-12-02/`. After P78, the new slide is slide 6 and "The Ask" is slide 7. The talk grew to 5:30, and David's share went from 3:30 to 4:00.
- **Decision:** Kept. A human judgment call overrode the AI's evidence-first approach: David trusted what he saw as the developer. Chain: P66 then P75 then P77.

<a id="p79"></a><a id="p80"></a>
### P79 · Open the deck and trailer, then swap the trailer into the slides
- **Date:** Dec 2, 2026, 3:48 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome; a local preview server · **Craft:** pitch, trailer
- **Wanted:** To watch the new slides and trailer, then have the deck use the new trailer.
- **Prompt:**
  > in chrome open the new slide show and the traielr for me

  then (P80, 3:51 PM):
  > replace the old trailer with the new trailer in the slide show. and then we are good
- **Folded in:** P80.
- **What came back:** Chrome could not open local `file://` paths through the extension, so Claude served the folder on localhost. The PDF opened at slide 6 and the 48 s trailer in a second tab. For P80, slide 3 now plays the new 48 s trailer (1280×720) in the HTML deck, with the trailer's title card as the still image. The self-contained deck grew to about 62 MB and is not on GitHub. The PowerPoint "PLAY TRAILER" button now points to the trailer on GitHub. GitHub will not play a file that large in the page, so the button only opens a download page. Claude had not seen the button in PowerPoint itself. It recommended the HTML deck for the live talk.
- **Decision:** Kept, with a known limit: the PowerPoint button does not play the trailer inline.

<a id="p81"></a>
### P81 · "Yes, submit it"
- **Date:** Dec 2, 2026, 3:58 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome (Canvas) · **Craft:** build/publish (submission)
- **Wanted:** The repo link submitted on Canvas before 4:30 PM.
- **Prompt:**
  > Yes, submit it
- **What came back:** Claude first did the signed-out visibility check: the README, PLAN.md, trailer and Unity Play link all open. It then submitted https://github.com/dbenjo-glitch/office-chair-chaos as a Website URL. Canvas recorded Dec 2 at 3:59 PM, not late, for Group 2. Claude noted the next deadline: the Dec 9 Capstone Write-up (REPORT.md and PROMPT_LOG.md).
- **Decision:** Done. Claude only submitted after David's explicit yes, given after his own review in P74 and P79.

<a id="p82"></a><a id="p83"></a>
### P82 · Email the slide show (misread), then the corrected request
- **Date:** Dec 2, 2026, 4:04 PM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome (Gmail) · **Craft:** pitch
- **Wanted:** The deck and speaker notes sent so both presenters had them.
- **Prompt:**
  > email the slide show to my self. include the notes of the sldie show as well. like the same notes we had used before

  then (P83, 4:11 PM):
  > no i meant i want you to email it form [email] to [email] and luc
  >
  > im already logged into that email
- **Folded in:** P83.
- **What came back:**
  - **P82.** Claude sent the email to David's personal Gmail with three attachments: the PPTX with notes, the PDF and a 4-page speaker-notes PDF. The notes were also pasted into the body. Gmail could not attach the files from the repo folder at first. The trailer (34 MB) and the self-contained deck (62 MB) were over Gmail's 25 MB limit, so the email linked to GitHub instead.
  - **P83.** Claude sent from David's school account to David and Luc at 4:48 PM. The email had the game link, the repo link, the full notes and the same three attachments. The subject did not take on the first try and was retyped.
- **Decision:** The first try was rejected because it went to the wrong account and missed Luc; the second was kept. This is a clear bad-versus-better pair: "email … to my self" was ambiguous, and naming sender, recipients and Luc fixed it.

---

## Write-up (Dec 9)

<a id="p84"></a>
### P84 · Capstone Write-up
- **Date:** Dec 9, 2026, 1:59 AM AZ · **Who:** David Benjo · **Tool:** Claude Code (Claude Opus) plus Chrome (Canvas) · **Craft:** docs
- **Wanted:** The Capstone Write-up done: REPORT.md and PROMPT_LOG.md in the repo.
- **Prompt:** (the Canvas link is redacted)
  > go into [Canvas assignment link] and do it
- **What came back:** Claude began by pulling every prompt David typed into Claude Code for this project, with dates, "to build the prompt log from the real record instead of from memory." This log is the result.
- **Decision:** In progress when this entry was written.

---

<a id="lucs-contributions"></a>
## Luc's contributions

The team splits credit for the whole project 50/50 (team decision, Dec 9). This section lists only what the sources show Luc did. It does not put words in Luc's mouth.

- **Forgotten Leftovers (Nov 20).** Luc wrote the whole brief for the gas-boost item and emailed it to David with the rotten-food model and the fart sound attached. David pasted it in as [P63](#p63). The item shipped in the Nov 22 build.
- **UI, controls and first-minute brief (Nov 19).** Luc reviewed the build and wrote a brief on the menu, race setup, two-thumb controls, the HUD and Training. David pasted it in as [P63b](#p63b), and it became the Nov 22 UX pass.
- **Mail Room and Warehouse models (Nov 18).** Luc emailed the eight Tripo models (mail cart, sorting workstation, conveyor belt, pneumatic mail station, pallet rack, pallet ramp, forklift, shipping crate) that Claude placed on the two new maps in [P64](#p64).
- **Name ideas (Nov 19).** Luc suggested renaming the game, with "Chairborne" as his top pick and the tagline "Clock in. Roll out." The game is still called Office Chair Chaos.

- **Playtest feedback, Nov 9 email (used in [P44](#p44), Nov 10).** Luc said the mesh chair, the whiteboard and the "monitor in the back" looked generated. He asked for sounds, faster music on a protein bar, pushers, a new map idea and per-map music. Sources: `RaceMapDevelopment/UNITY_IMPLEMENTATION_LOG.md` ("Classmate email changes (2026-11-10)"), `RaceMapDevelopment/LUC_FEEDBACK_REPORT.md`.
- **Follow-up playtest (used in [P46](#p46), Nov 12).** He tested the public Unity Play link (P46: "This link is a reference to the build Luc tested"). `LUC_FEEDBACK_REPORT.md` says his pushers were already in the published Nov 10 build (cfd0c926), but only as a Customize option. He reported that the pushers were missing and the music did not speed up, and he asked for more map variety. P46 quotes him: "None of the 3d objects that I loaded as things to push a chair with are in the new link." and "Also the music doesn't speed up when a protein bar is eaten."
- **Pusher models.** P46 says "Luc provided the following models:" and lists a rowing paddle, a leaf blower and a foam pool noodle, each with a Google Drive link (not reproduced here). `ASSET_CREDITS.md` lists them as Tripo models "Supplied by a project teammate by email". They became the pusher skins in [P48](#p48).
- **Four sound effects.** P46 says "Luc supplied four MP3 sound effects in his November 9 email": chair rolling, tyre screech, giggle and wall hit. He also suggested when to use them (for example, "Luc suggested using this when players turn sharply, wipe out, or get bumped"). The originals are in `RaceMapDevelopment/_email_assets/`. `ASSET_CREDITS.md` lists them as AI-generated sound effects per their file names; the sources do not say which tool made them.
- **Map design input.** Luc mentioned a new map concept, but its reference image was never attached. `LUC_FEEDBACK_REPORT.md` marks it "Blocked".
- **Pitch and showcase roles.** In P08 David set Luc's presenting part at 1:30. `pitch/speaker-notes.md` assigns Luc slide 1 (Studio), slide 3 (One Visual) and slide 7 (The Ask, "Luc (+ David)"), about 1:30 of the 5:30 talk. The script was written with Claude, so it shows the assignment, not Luc's own words. The sources do not record the delivery itself.
- **Credit and team records.** In [P11](#p11) David asked for "the same things for both of us for now", and slide 1 gave David and Luc identical Co-founder cards. `TEAM_POLICY.md` gives Luc presentation and pitch, playtesting and feedback, and marketing, with the final say on presentation and marketing. The Canvas group lists the studio as David and Luc Fourie ([P69](#p69)), and the Dec 2 submission was a group submission ([P81](#p81)).
- **Kept in the loop.** On Dec 2 the final slide show, speaker notes, game link and repo link were emailed to Luc at 4:48 PM ([P82/P83](#p82)).
- **Tools.** In his reflection (REPORT.md, Dec 9) Luc says he made his assets with Tripo (3D models) and ElevenLabs (sound effects), describing what he wanted and choosing what fit the game.
- **Not shown by the sources:** how he drafted his briefs. P25 and P26 mention "my friend", but the sources do not say who that is.

### Luc's own prompts

Two long prompts in this log were written by Luc: [P63](#p63) (Forgotten Leftovers, emailed Nov 20) and [P63b](#p63b) (UI and controls, emailed Nov 19). Both full texts are in [`docs/prompt-archive/`](docs/prompt-archive/). David pasted them into Claude Code.

---

## Failures we kept

Failures stay in the log on purpose. Each line links to its entry.

**Builds and publishing**
- [P00](#p00): release builds drew no 3D (WebGL showed only UI, Windows went black); the geometry vanished again after a Play-mode-then-build run; a build hung for 30 minutes.
- [P01](#p01): Unity hung twice and left `_Recovery` files; no real-phone test; the Android module was missing.
- [P04](#p04): a fog setting removed all 3D from WebGL; the Windows build showed a black 3D view (wrong quality level), still open at P18.
- [P08](#p08): the first Unity Play publish was aborted.
- [P19](#p19): Claude could not read back the Unity Play URL; the page "came out really bad" (fixed 960×600 page).
- [P24](#p24): Party Mode cannot work on the Unity Play link; a publish build never started; wrong PARTY MODE text; TEST_REPORT rows left TBD.
- [P48](#p48): Claude's test code froze the editor, the force-close signed it out, and the upload failed; the sign-in did not reach the editor (P49).
- [P67](#p67): the publish was refused because the editor was signed out.

**Characters, seating and sticks**
- [P08](#p08): characters "droopy and back to being through the chairs"; Hot Seat camera inside a rider's head.
- [P27](#p27) and [P28](#p28): rider floating in front of the chair; stick grip through a head; the higher-detail import made riders too big, with warped arms.
- [P29](#p29): the automatic stretch check gave false alarms on every rider; big riders wider than the armrests.
- [P30](#p30): stricter checks showed the "28/28 fitted" claim had missed failures.
- [P31](#p31) to [P33](#p33): stick-to-chair failures rose from 15 to 22; some riders could not plant; a pointer-glove stretch bug; The Agent's knee still moves about 3 cm.
- [P35](#p35) and [P36](#p36): sticks stood 16 to 30 cm beside the hands; palms fused to knees in the Tripo models; a 50 to 136 ms hitch when switching riders.
- [P38](#p38): Claude's own "27 of 28" over-claim, corrected by Claude.

**Physics and wheels**
- [P04](#p04): the agents' rounded colliders made the bar stool tip 25 times in 4 races; jousts stalled for up to 226 s.
- [P34](#p34): hard turns now skid instead of rolling over (a handling trade-off).
- [P66](#p66): wheels visibly sank from four visual causes; Claude's first fix made some rigs worse; the review found 8 problems in Claude's changes; the Leftovers test failed one check in 5 of 10 runs; swivel casters not done.

**Maps and items**
- [P08](#p08) and [P18](#p18): the power-ups were dropped for time.
- [P24](#p24): paper-slip loop (190 slips in 3 races); a reset spot inside a meeting table.
- [P39](#p39): Last Slice lift too slow; bots burn on Hot Desking; the research web budget ran out and about 88 "verified" claims rest on excerpts; no human drove the maps.
- [P40](#p40) and [P41](#p41): Blender not installed, Unity AI generators missing, Tripo signed out; credits covered only 6 of 7 hero models.
- [P52](#p52): only a design document came back; nothing was built until David asked.
- [P60](#p60): hairpin tilts from twisted floor quads; a blowback "burn loop"; bots pushed through hollow walls; ramp lips; the conveyor belt left as a hazard.
- [P63](#p63): the Unity connection had no tools (editor not running); the assets did not match the brief; no SFX mixer or animation clips.
- [P64](#p64): speed items made chairs tip; Claude saved an edit during Play mode; a wrong "one tap" claim; 3 bugs found by review; Last Slice lost more riders with items on.

**Sound, models and feedback**
- [P44](#p44): leaf blower upside down, pool noodle half a metre thick, backrest full of holes; nobody listened to the mix.
- [P46](#p46): the brief said music existed, but none did; Luc's map concept never attached; the pushers were "not in the link".

**Pitch, trailer and submission**
- [P08](#p08): a `sed` edit garbled slide 4; the trailer recording stalled in a background tab; the agent estimated dates in the old prompt log.
- [P09](#p09): no Drive upload; flat, non-editable slides.
- [P11](#p11): Claude's edit swallowed Luc's slide 1 card (caught and restored).
- [P12](#p12): the in-slideshow trailer was "very buggy" (low bitrate).
- [P14](#p14): the in-slide embed did not work; the YouTube route was abandoned.
- [P21](#p21): a Claude Code chat cannot be shared to another account.
- [P69](#p69): the only trailer was 7.6 s; the GitHub sign-up trap; no JavaScript hook for the bots; a wrong trailer length; PLAN.md dropped the cuts; typos in the GitHub description.
- [P73](#p73): `/what` was not a command, so Claude had to guess.
- [P75](#p75): a drawn diagram on the wheels card; the new slide came after "The Ask".
- [P79](#p79): Chrome could not open local files; the PowerPoint trailer button cannot play inline and was never viewed in PowerPoint.
- [P82](#p82): the first email went to the wrong account and missed Luc; attachment and subject problems.

**Throughout:** nothing was tested on a real phone. After [P43](#p43) (Nov 9), when Claude started a Hot Desking race on the live build, the test browser could not play the live Unity Play page because of its consent pop-up (P44, P50, P65, P68), so those releases were played on identical local builds instead.

---

<a id="appendix-full-prompt-index"></a>
## Appendix: Full prompt index

Every prompt typed into Claude Code for this project. Times are Arizona time.

| ID | Date and time | One-line summary | Entry |
|---|---|---|---|
| P00 | Nov 3, 11:47 PM | Overnight build prompt with the ChatGPT design doc link | [P00](#p00) |
| P01 | Nov 4, 7:08 AM | "up to 3x the usage" morning pass | [P01](#p01) |
| P02 | Nov 4, 11:33 AM | "are all the assets in?" | [P02, P03](#p02) |
| P03 | Nov 4, 11:35 AM | "Tripo wheel models" | [P02, P03](#p02) |
| P04 | Nov 4, 12:55 PM | Multi-agent team prompt | [P04](#p04) |
| P05 | Nov 4, 1:13 PM | Reopen the closed editor and continue | [P04](#p04) |
| P06 | Nov 4, 1:53 PM | "continue" (bot regression catches agent bugs) | [P04](#p04) |
| P07 | Nov 4, 2:33 PM | "continue working on the game" (Windows black 3D) | [P04](#p04) |
| P08 | Nov 4, 3:11 PM | Fixes, power-ups and the full pitch package ★ | [P08](#p08) |
| P09 | Nov 4, 4:05 PM | Trailer link on slide 3, slides in Google format | [P09, P10](#p09) |
| P10 | Nov 4, 4:09 PM | "can you give me a link" | [P09, P10](#p09) |
| P11 | Nov 4, 4:33 PM | Rename the studio to Teletubbies | [P11](#p11) |
| P12 | Nov 4, 4:38 PM | Replace the buggy trailer in the slideshow | [P12, P13](#p12) |
| P13 | Nov 4, 4:54 PM | "i opened the slideshwo back up" | [P12, P13](#p12) |
| P14 | Nov 4, 4:54 PM | Embed the trailer without leaving the slide | [P14 to P17](#p14) |
| P15 | Nov 4, 4:59 PM | "Yes, use YouTube" | [P14 to P17](#p14) |
| P16 | Nov 4, 5:00 PM | "Skip YouTube" | [P14 to P17](#p14) |
| P17 | Nov 4, 5:00 PM | Request interrupted | [P14 to P17](#p14) |
| P18 | Nov 4, 5:28 PM | "how is the game right now" | [P18](#p18) |
| P19 | Nov 4, 5:30 PM | Unity Play link "as is", 30-minute time box | [P19, P20, P23](#p19) |
| P20 | Nov 4, 5:39 PM | "I'll paste it" | [P19, P20, P23](#p19) |
| P21 | Nov 4, 6:07 PM | Invite a collaborator | [P21, P22](#p21) |
| P22 | Nov 4, 6:11 PM | Let a friend work from his own computer | [P21, P22](#p21) |
| P23 | Nov 4, 6:16 PM | "can you give me the play link please" | [P19, P20, P23](#p19) |
| P24 | Nov 5, 1:33 PM | Party Update: full-window page, Party Mode, push sticks | [P24](#p24) |
| P25 | Nov 5, 6:30 PM | Current link to share | [P24](#p24) |
| P26 | Nov 5, 6:45 PM | How a friend can edit with his own AI | [P26](#p26) |
| P27 | Nov 5, 6:46 PM | "hes still not on the chair" | [P27](#p27) |
| P28 | Nov 5, 6:48 PM | "is this the same link as yesterday" | [P28](#p28) |
| P29 | Nov 8, 1:27 AM | Full repair brief ★ | [P29](#p29) |
| P30 | Nov 8, 12:25 PM | "Yes, widen chairs" | [P30](#p30) |
| P31 | Nov 8, 4:24 PM | "Yes, fix backrests" | [P31](#p31) |
| P32 | Nov 8, 6:20 PM | "Yes, fix those two" | [P32](#p32) |
| P33 | Nov 8, 8:10 PM | "work on all of these." | [P33](#p33) |
| P34 | Nov 8, 9:11 PM | Physics brief: wheels sinking in turns | [P34](#p34) |
| P35 | Nov 8, 9:32 PM | Sticks through the characters' hands | [P35](#p35) |
| P35b | Nov 8, 9:41 PM | Main-menu character overhaul brief (pasted mid-turn) | [P35b](#p35b) |
| P36 | Nov 8, 10:34 PM | Main-menu warping brief, verified visual comparisons ★ | [P36](#p36) |
| P37 | Nov 8, 10:34 PM | Request interrupted (the P36 work ran in this turn) | [P36](#p36) |
| P38 | Nov 9, 12:53 AM | Plan for the next 6 hours | [P38](#p38) |
| P39 | Nov 9, 12:54 AM | "Yes, start" (overnight race-map session) | [P39](#p39) |
| P39b | Nov 9, 1:10 AM | Six-hour race-map brief (pasted mid-turn) | [P39b](#p39b) |
| P40 | Nov 9, 11:05 AM | Make the maps look nicer | [P40](#p40) |
| P41 | Nov 9, 2:13 PM | "Signed in now": Tripo hero models | [P41](#p41) |
| P42 | Nov 9, 2:48 PM | "Not yet" (do not publish) | [P41](#p41) |
| P43 | Nov 9, 2:56 PM | "ok publish it" | [P41](#p41) |
| P44 | Nov 10, 5:07 PM | Update the game from Luc's email | [P44](#p44) |
| P45 | Nov 10, 6:23 PM | Link for the new build | [P44](#p44) |
| P46 | Nov 12, 1:23 PM | Luc feedback brief ★ | [P46](#p46) |
| P47 | Nov 12, 1:27 PM | "im signed in now" | [P46](#p46) |
| P48 | Nov 12, 1:28 PM | Pushers as optional skins | [P48](#p48) |
| P49 | Nov 12, 3:06 PM | "Signed in" | [P48](#p48) |
| P50 | Nov 12, 3:09 PM | "Signed in" | [P48](#p48) |
| P51 | Nov 12, 3:19 PM | "i did it" (consent accepted) | [P48](#p48) |
| P52 | Nov 18, 2:04 AM | Organic tracks design (Mail Room, Warehouse, retrofit) | [P52](#p52) |
| P53 | Nov 18, 2:25 AM | "continue" | [P52](#p52) |
| P54 | Nov 18, 3:35 AM | "did you implement the update?" | [P54](#p54) |
| P55 | Nov 18, 3:36 AM | "Yes, start building" | [P54](#p54) |
| P56 | Nov 18, 3:59 AM | "continue" | [P54](#p54) |
| P57 | Nov 18, 4:09 AM | Why open Cursor; can we do it all in Claude? | [P57](#p57) |
| P58 | Nov 18, 4:09 AM | Request interrupted | [P57](#p57) |
| P59 | Nov 18, 4:09 AM | "disregard my last message" | [P57](#p57) |
| P60 | Nov 18, 4:14 AM | Continue for the next few hours | [P60](#p60) |
| P61 | Nov 18, 4:25 AM | Publish once done | [P60](#p60) |
| P62 | Nov 18, 6:13 AM | "is it published yet?" | [P60](#p60) |
| P63 | Nov 20, 4:59 PM | Forgotten Leftovers gas-boost item (written by Luc) | [P63](#p63) |
| P63b | Nov 22, 1:27 PM | UI and controls brief (written by Luc; pasted mid-turn) | [P63b](#p63b) |
| P64 | Nov 22, 1:32 PM | Place the Tripo props zip across the maps | [P64](#p64) |
| P65 | Nov 22, 7:07 PM | "Build and publish" | [P65](#p65) |
| P66 | Nov 29, 5:41 AM | QA overhaul: wheels and full audit ★ | [P66](#p66) |
| P67 | Nov 29, 8:06 AM | "Build and publish" (refused, signed out) | [P67](#p67) |
| P68 | Nov 29, 9:49 AM | "Signed in" | [P67](#p67) |
| P69 | Dec 2, 2:42 PM | Do the GitHub for the final submission | [P69](#p69) |
| P70 | Dec 2, 2:43 PM | "we havent made the github yet" | [P69](#p69) |
| P71 | Dec 2, 2:51 PM | "Signed in" (sign-up page problem) | [P69](#p69) |
| P72 | Dec 2, 2:52 PM | "Signed in" (repo created, trailer recorded) | [P69](#p69) |
| P73 | Dec 2, 3:10 PM | "/what we changed and why" | [P73](#p73) |
| P74 | Dec 2, 3:12 PM | Show the repo in Chrome before submitting | [P74](#p74) |
| P75 | Dec 2, 3:19 PM | Since-round-1 slide and a new trailer intro | [P75](#p75) |
| P76 | Dec 2, 3:38 PM | "continue" | [P75](#p75) |
| P77 | Dec 2, 3:39 PM | Wheels card as text only | [P77](#p77) |
| P78 | Dec 2, 3:44 PM | "Yes, move it" | [P77](#p77) |
| P79 | Dec 2, 3:48 PM | Open the slideshow and trailer in Chrome | [P79](#p79) |
| P80 | Dec 2, 3:51 PM | Put the new trailer in the slideshow | [P79](#p79) |
| P81 | Dec 2, 3:58 PM | "Yes, submit it" | [P81](#p81) |
| P82 | Dec 2, 4:04 PM | Email the slide show to myself | [P82](#p82) |
| P83 | Dec 2, 4:11 PM | Corrected email: school account to David and Luc | [P82](#p82) |
| P84 | Dec 9, 1:59 AM | Capstone Write-up | [P84](#p84) |

<a id="messages-sent-while-claude-was-working"></a>
## Messages sent while Claude was working

Claude Code lets you type while it is busy. These messages were queued into the running turn, so the first pass of this log missed them. They are listed here verbatim (typos kept), with the entry whose turn they arrived in. The three long briefs sent this way have their own IDs: [P35b](#p35b), [P39b](#p39b) and [P63b](#p63b).

| Time (AZ) | Message | During |
|---|---|---|
| Nov 3, 11:55 PM | "i put both tripo and eleven labs in your browser" | [P00](#p00) |
| Nov 4, 12:44 AM | "continue, keep polishing dont stop until 7am" | [P00](#p00) |
| Nov 4, 7:07 AM | "how is eveything going?" | [P00](#p00) |
| Nov 4, 11:36 AM | "also fix how the charchaters sit on the chairs as thewy currently are sitting through thte chair" | [P03](#p02) |
| Nov 4, 11:36 AM | "also create animations for the charchters, allow them to feel more natural and comfortable, they are currently stiff, for the the knight, maybe when he turns his helment leans with it a bit too, stuff like that" | [P03](#p02) |
| Nov 4, 11:37 AM | "also polish out the desingn of the chairs, they are choppy and blocky and not veyr round on the wheels" | [P03](#p02) |
| Nov 4, 11:38 AM | "also when you change the wheels of the chairs, the plastic on es are currently staying and the new wheels are being put beside the plastic ones rather than replacing them, fix that" | [P03](#p02) |
| Nov 4, 11:51 AM | "for additonal assests to decorate the rooms use assets made by other people off of tripo or blender rather than wating tripo tokens" | [P03](#p02) |
| Nov 4, 2:25 PM | "in 20 minutes i will need you to pause work on the game" | [P06](#p04) |
| Nov 4, 2:35 PM | "take a 5 minute break" | [P07](#p04) |
| Nov 4, 3:13 PM | "also make a trailer, i need this all done within an hour. so if you think you wont be able to add the cardbaord box and powerups and do everyhting else at that time, then skip the cardbaord box and powerups for now" | [P08](#p08) |
| Nov 4, 3:32 PM | "ypu can skip the end race immedietly part, focus on the assignment for the next 30 minutes rather than the game, the game can look buggy for now, we can fix that later. give me the trailer, teh completed slideshow with the images and if at the end possible a unity play link" | [P08](#p08) |
| Nov 4, 3:38 PM | "make sure the trailer works, its included in the slideshow, it follows all the correct rubrics" | [P08](#p08) |
| Nov 4, 3:47 PM | "update the pitch to have the photos inside and the trailer" | [P08](#p08) |
| Nov 4, 3:51 PM | "for now skip on publishing it" | [P08](#p08) |
| Nov 4, 3:51 PM | "i need the slides done now, you have 15 minutes to get them done edited and good" | [P08](#p08) |
| Nov 4, 3:51 PM | "plus include the trailer" | [P08](#p08) |
| Nov 4, 4:05 PM | "i meant google slides" | [P09](#p09) |
| Nov 4, 4:09 PM | "i have 1 minute" | [P10](#p09) |
| Nov 4, 4:40 PM | "i also put my google drive access inside your web so take it straight to the web with the trailer inside already." | [P12](#p12) |
| Nov 5, 1:49 PM | "mute the sound you make so i dont need to hear it, just to clarify im not telling you to mute the game as a whole, rather just your web browser for the next few hours" | [P24](#p24) |
| Nov 5, 4:15 PM | "stop for now, we will continue later" | [P24](#p24) |
| Nov 5, 6:46 PM | "and all of the players are going through the chairs, and the rendering of each charachter is still smooshed or chopy" | [P27](#p27) |
| Nov 5, 6:47 PM | [screenshot] "and the stick is goign through all of them" | [P27](#p27) |
| Nov 5, 6:47 PM | [screenshot] "this chair is still rendered poorly and missing a wheel" | [P27](#p27) |
| Nov 5, 7:12 PM | "pause. i actually need to go right now" | [P28](#p28) |
| Nov 8, 4:38 PM | "the knees are bugging on the charahcter. the stick need to push off the ground." | [P31](#p31) |
| Nov 8, 4:40 PM | "fix the maps, the desks should be grounded to the ground. and on the race way there are random props thrown around" | [P31](#p31) |
| Nov 8, 9:30 PM | "also rename the rugby player, to "The Sports Crashout"" | [P34](#p34) |
| Nov 8, 10:36 PM | [screenshot] "this is a good example of somethign thats not right, her legs are through the chair and the stick is through her" | [P36](#p36) |
| Nov 8, 10:36 PM | [screenshot] "and the hover wheels should be attached diferently, roatted them 180 degrees horizontally" | [P36](#p36) |
| Nov 9, 2:02 AM | "the ai's you are using to test the game are not doing good at the levator, they arnt timing it well" | [P39](#p39) |
| Nov 10, 5:35 PM | "once you add the things discussed in the email, publish a new link" | [P44](#p44) |
| Nov 12, 3:19 PM | "i logged in" | [P51](#p48) |
| Nov 22, 1:30 PM | [the P63b UX brief pasted again, identical text] | [P63](#p63) |
| Nov 22, 1:31 PM | [the P63 Forgotten Leftovers brief pasted again] | [P63](#p63) |
| Nov 22, 1:32 PM | "like the mail room" | [P64](#p64) |
| Nov 22, 1:32 PM | "okay, i expect you to run for hours while im gone working on all of this" | [P64](#p64) |
| Dec 2, 2:56 PM | "for this part, instead of putting what we cut and why, mention what we added and why updated to show what you cut and why." | [P72](#p69) |
| Dec 2, 3:02 PM | "start first by filling in the repository" | [P72](#p69) |
| Dec 2, 4:46 PM | "do it again, also send the newest game link" | [P83](#p82) |
| Dec 9, 2:02 AM | "the team brought the creativity and the idea of the game. We also brought the collaboration and mixed our ideas together through communications. we also built the bones of the game through prompting the idea with cvhatgpt before even sending it ot claud ecode. then we sent it to cclaude code and every time we launched a new update we would play test it screenshot what went wrong, things to fix, etcc. thigst htat the ai cant catch yet. and each playthrough we would note what creative elements stayed, what we want to add, and what claude removed. and based off of that we would create new prompt to adjust the game to maintain the human touch, our creativity, as well as make sure its working and fun." | [P84](#p84) |
