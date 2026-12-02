# Future Map Editor: Feasibility Study

Office Chair Chaos, RaceMapDevelopment. Written 2026-11-09. This is a study. Nothing here has been built into the game, and Unity was not run.

Worked examples sit in [`map_schema_example/`](map_schema_example/): the schema, an allowlist catalog, one complete map ("Reply All"), and a checker you can run with `node verify_example.js`.

Research tags follow the rest of this folder. Source codes such as `S7` or `H1` are the IDs in [`research/UGC_RESEARCH.md`](research/UGC_RESEARCH.md), and `PHY` is [`CHAIR_PHYSICS_CONSTRAINTS.md`](CHAIR_PHYSICS_CONSTRAINTS.md). Effort numbers are my estimates and are labelled by how little I trust them.

---

## 1. The short answer

**Yes, it is feasible, and the order matters more than the idea.**

| Question | Answer |
|---|---|
| Can a map be pure data, with no user code? | Yes. The engine already builds every track at runtime from nodes and modules. `TrackCatalog.Register` already accepts new tracks. |
| What is the hardest part? | Bots, not the editor. Hot Desking's bot logic is custom C#, hard-wired to its own gate numbers. A user map has no custom C#, so every module must teach bots how to use it. |
| Can a checker alone prove a map is good? | No. It can prove a map is legal. Hot Desking, a layout drawn to these same limits, has six greybox runs in `evidence/track_hd_grey1-6.md` so far. In the first four, all 16 bot entries failed to finish, with 608 wipeouts logged in the first run alone. Hand-tuning brought that down to 19 wipeouts and 1 of 4 failing in the sixth. Only a real bot run finds that, and a player's map won't get a night of hand-tuning. |
| Should a phone editor come first? | No. Build the data format and loader first, because official maps get faster to make whether or not players ever get an editor. |
| Should Claude be in the game? | Not yet. Claude as an authoring tool for the team costs almost nothing and tests the whole idea. Inside the game it needs a backend, moderation and a per-request budget (section 4). |
| Should we build a sharing service? | Not until there is proof people make and replay maps. The service is cheap to store and expensive to run, because the real cost is moderators and legal duties. |

**Recommended order:** data format and loader, then Claude as a team tool, then a local phone editor, then share strings with no server, then a small hosted service, and only then the features that make a service feel alive. Section 14 has the phases, the effort, and the point where each one should be cancelled.

---

## 2. What the engine gives us, and what it doesn't

I read `Scripts/Maps/Tracks/` rather than trusting the summary of it. Findings that shape this study:

**Good news**
- `TrackPath.Build` turns nodes into one seamless floor. There are no internal seams, which matters because a 5 mm step stops a caster (`PHY`).
- `TrackCatalog.Entry` is just an id, a name, a blurb and a `Func<MapData>`. One generic "build from JSON" function plugs straight in.
- `FlameLane` timing is a pure function of the race clock. `ElevatorBank.BotHook` is already generic.
- Floor cross-section is flat by construction, so a user cannot author illegal banking at all.

**Traps a validator must know about**

| Trap in the code | Why it matters |
|---|---|
| `TrackPath.Build` silently shrinks a corner radius if its tangents don't fit between nodes. | A map claiming radius 8 may build as radius 3. The validator must check the radius that actually comes out. |
| Height eases between nodes as a smoothstep, with zero slope at every node. | Peak slope is 1.5 times the average. So a climb needs 12.2 m of run per metre of rise, and a descent needs 7.1 m. Every node is a flat landing, and a ramp cannot have a node halfway down it. |
| `TrackKit.Grid` clamps at the start of an open path. | A sprint needs 12 m of floor behind the start line or the back row of the grid piles onto one spot. |
| Two lift bays are about 10.2 m wide. | The lobby floor must be at least 5.3 m half width. Nothing in the node format says so on its own. |
| `TrackKit.AddGate` makes the respawn point the gate itself. | A gate placed inside a flame lane respawns riders into a fire, repeatedly and with great commitment. |

**Real gaps to close before any of this ships**

| Gap | Size |
|---|---|
| `MapData.botHook` is a single delegate. `HotDeskingBots` picks lanes, closets and doors using literal gate numbers. It must become a composed list of per-module behaviours. | Largest single item |
| `HotRow.Steer` is close to generic. The island and door choices are not. | Medium |
| Hot Desking's wall gaps for Darren's Door are bespoke geometry (`BuildDoorAndInnerWall`). | Left out of format 1. Shortcuts are island slots only. |
| `WindField`, `ElevatorDeck` and `TurntableDeck` run on local clocks, not the race clock. | Small fix, needed for repeatable hazards |
| Race item rows (`MapData.itemSpots`) have no place in format 1. | Auto-place on clear straights, or race custom maps with items off at first |
| Wind and low gravity have no measured safe limits in `PHY`. | Schema caps are provisional until the chair lab tests them |
| Turntables are measured for a parked chair only, and a flush moving-deck edge "sometimes snagged" (`PHY`). | Marked provisional; the checker warns |

---

## 3. Option A: a simple phone-friendly editor

**Feasible, but it is the most expensive client work in this study, and it should not be the first thing built.**

### What it should be

A top-down route sketcher with a stamp palette, in landscape, one thumb at a time. A player should be able to make a playable map in about ten minutes on a bus, ideally while not being the bus driver.

| Stamp | Writes | Why this is a stamp |
|---|---|---|
| Straight | One node | Drag to set length, snaps to 0.5 m |
| Bend | Node with radius preset: sweeping 8 m, tight 6 m, brake 4 m | The radius cannot be typed wrong |
| Room | Node pair with a wider half width | "A room is a wide section" is a slider, not a concept |
| Long ramp down | Two nodes, length computed from the height | The player picks the drop and the game works out the run. An illegal slope cannot be drawn |
| Lift bank | Elevator module, wide lobby, new upper path, first gate | One tap builds what would otherwise be six rules to learn |
| Flame row, fan zone | Hazard module with preset clocks | Timings are picked from named patterns, not typed |
| Furniture slot | Island with a 1.8 m gap | The signature chair shortcut, made easy |
| Props and signs | Catalog pieces and approved phrases | Tap to place, snap to walls |

Two views cover the map: top-down plan, and a thin elevation strip along the bottom for heights. No free 3D camera while editing. It is a large build, it is awkward with thumbs, and it is where editors go to die.

### The rule that makes it pleasant

**Live validation in plain words, on the piece itself.** "The recliner will not fit through here." "This ramp needs 9 more metres." The same checker runs on every edit, so most errors can't be saved at all, and the stamps prevent most of the rest. Hot Wheels Unleashed 2's builder also works from fixed modules with limits built in [VERIFIED, H1].

### The test-drive loop

The feature that decides whether the editor feels good is how fast "Try it" turns the data into a drivable floor. It rebuilds meshes and `MeshCollider`s at runtime. On a low phone or in WebGL that could take seconds. This has not been measured, and it must be measured before committing to an editor. A slow loop kills the tool regardless of how nice the buttons are.

### Honest risks

- The screen is small, and the track needs placing to within a metre at 300 m scale.
- The bots are the difficulty ceiling. An editor can only offer what bots can use.
- Most players will never build anything. The editor needs to be justified by those who do and by the replay value they generate for others.
- The project currently cannot produce an Android build (no Android module installed, per project notes), so phone testing needs setting up first.

---

## 4. Option B: AI-assisted creation

Someone says "a sprint through a flooded basement archive with one big lift" and gets a map file made only of approved pieces.

**Feasible now as a team tool. Not yet sensible inside the game.**

### The trust model

Claude's output is treated exactly like a stranger's upload. **The prompt asks politely, and the validator enforces.** If Claude invents a `gold_toilet` prop, the allowlist rejects it. The model gets no tools except returning the map, so a prompt-injected request has nowhere to go: the worst outcome is a map that fails validation or a rude title that the word filter catches.

```text
Request -> Claude (schema + catalog + physics summary, cached)
        -> JSON -> full validator -> errors go back to Claude, at most 2 repairs
        -> bot run in the game -> human decides
```

### A finding that changes the plan

Claude's structured outputs can guarantee the shape of a response, but per the current API notes they don't support `minimum`, `maximum`, `minLength`, `maxLength` or complex array limits, and `oneOf` is not on the supported list (`anyOf` is). `map.schema.json` uses all of those on purpose. So:

- Generate a **simplified schema** from the real one for `output_config.format`: `anyOf` in place of `oneOf`, numeric limits removed.
- Put the limits in the prompt as guidance.
- Run the **full** validator afterwards. It is required anyway.

Forced tool choice is also rejected on the current Opus and Sonnet models, so use structured output or `tool_choice: auto` with a strict tool. Also handle `stop_reason: "refusal"` and `"max_tokens"`, since either can leave the output incomplete.

### What it costs

The schema and catalog total about 19 KB, or roughly 5,000 to 7,000 tokens, which caches well. A map is about 7 KB. Assume about 10,000 output tokens per attempt including thinking (an assumption, not a measurement).

| Model | Input / output, $ per million tokens | Rough cost per attempt |
|---|---|---|
| Claude Opus 5.5 | 4 / 20 (cache read 0.20) | about $0.20 |
| Claude Sonnet 5.5 | 2 / 10 (cache read 0.20) | about $0.10 |
| Claude Haiku 5.5 | 0.10 / 0.50 | about $0.01 |

Prices are from the Claude API reference cached 2026-10-06, so recheck them before budgeting. Which model is good enough is an open question that only a blind test can answer. With up to three attempts per map on Opus, one free generation per day for 10,000 daily players is $2,000 to $6,000 a day. That is the reason it stays out of the game for now, and it's also before counting the bot runs.

### What Claude will be bad at

Claude can make a legal map easily. Whether it's fun is the open question, and nothing in the pipeline can measure that except people. Expect competent, slightly samey loops until the prompt carries the design principles, and expect a few maps that are legal, drivable and profoundly boring, which is also a fair description of some real offices. A human stays in the loop for anything official.

### Where it goes

| Stage | How it works | Cost |
|---|---|---|
| Team tool (recommended first) | Claude Code or chat, with the schema pack, writes maps. The node checker validates them. The team races them | Tokens only |
| Share with creators | Publish the schema and catalog. Anyone uses any AI, then pastes a share string | Free. The validator does not care who typed it |
| In the game | Backend proxy (API keys never ship in a client), per-player limits, filter on prompts and titles | Phase 7, only with a real budget |

---

## 5. Asset catalog

The catalog ([`asset_catalog.json`](map_schema_example/asset_catalog.json)) is the entire vocabulary a map can use.

- **Stable ids.** `desk_standard` means that desk forever. An id is never renamed or reused. A piece can be retired (`retiredIn`) but its id still loads, showing a stand-in if the art is gone.
- **Ids are separate from engine names.** The catalog maps `desk_standard` to the engine's `desk`, so internal renames break nothing.
- **Each piece carries** footprint, height, budget cost and a kind: `solid`, `knockable` or `flat`. Twenty pieces are listed. Some sizes come from `MapBuilder.cs`, and those marked `estimate` need measuring from the imported models first.
- **Signs are phrases, not text.** A map says `please_stop_replying`, never the words. Nobody can write anything on a wall, which removes a whole category of moderation.
- **Catalog version in every map.** A client that doesn't have that version says "update the game" and declines politely.
- **Never add a piece to the catalog without bot behaviour and a physics check.** A chair cannot go under a desk, and a new prop must not invite one to try.

---

## 6. The map format

The full definition is [`map.schema.json`](map_schema_example/map.schema.json) (JSON Schema draft 2020-12). The example is [`example_map.json`](map_schema_example/example_map.json).

**Reply All:** "Someone hit Reply All, so the whole company is racing to the top floor to unsend it." Desks catch fire in the Auto-Reply Row, the lifts plead PLEASE STOP REPLYING, cooling fans shove you around the server aisle, and a long ramp called The Long Scroll takes you down to a giant UNSEND sign and some confetti. Standard tier, 312 m, about 77 s clean.

| Section | Holds | Notes |
|---|---|---|
| `formatVersion`, `catalogVersion` | Integers | Format changes get written migrations, always one-way forward |
| `meta` | id, title, one-liner, tier, origin, optional `remixOf` | Plain printable ASCII only. The game's font is already known to lack many glyphs on WebGL and phones |
| `route` | kind, laps, ordered paths of nodes | Node: id, x, y, z, half width, radius. Exactly what `TrackNode` takes |
| `modules` | `elevator_bank`, `island`, `turntable` | Elevators link two consecutive paths and take position from them |
| `hazards` | `flame_row`, `wind_zone`, `low_gravity` | Flame rows include their lanes, clocks and desk dividers |
| `checkpoints` | Ordered gates | A gate spans the local width automatically |
| `spawns`, `finish` | Line positions | A generated grid only. No free-form spawn points |
| `theme` | Base look, zones along the route | Theme changes at thresholds, as Principle 10 asks |
| `props`, `dress` | Catalog furniture; signs, disco floors, confetti, spinners | Dress has no colliders |

**Anchors are the key design choice.** Everything sits at a node plus an offset:

```json
{ "path": "upstairs", "node": "u2", "along": -6 }
```

Moving a node elsewhere doesn't throw every later prop off, which raw metres along the track would do. Node ids survive inserts, so undo and remix stay simple.

Left out of format 1 on purpose: branch paths, doors, per-lap changes, triggers, moving platforms, conveyors, jumps, and anything resembling logic.

---

## 7. Validation

Every map goes through all of this, in this order, cheapest first. Stages 1 to 6 run on the device and again on any server, since client checks can be bypassed [VERIFIED, S2].

| # | Stage | Catches | Where the rule comes from |
|---|---|---|---|
| 1 | Raw limits before parsing | Over 64 KiB, nesting over 12, duplicate keys, NaN | S2, S6 |
| 2 | Schema | Unknown fields (rejected everywhere), wrong types, capped arrays, ranges | S1, S2 |
| 3 | Allowlists | Any id not in that catalog version | S2 |
| 4 | References and connectivity | Dangling node ids, paths with no lift between them, circuits that don't close | Format rules |
| 5 | Physics limits | See below | `PHY` |
| 6 | Resource limits | Single piece budget, caps on particles, tiles, triangles | Section 11 |
| 7 | **Bot proof** | Everything a calculator can't see | Hot Desking evidence |
| 8 | Author finish | "Someone actually drove this" | Common gate across games [INTERPRETATION, UGC section 4] |

### Physics rules checked (stage 5)

| Rule | Limit |
|---|---|
| Climb, descent | 7 degrees up, 12 down, measured on the inside edge of corners too |
| Vertical rounding | Radius 6 m or more. Exact formula for the smoothstep: run squared over six times the rise |
| Corner radius | The radius that actually builds, 3 m or more. Under 6 m earns a warning. Half width must fit inside it |
| Width | 3.5 m everywhere, 6 m for the first 40 m after the start |
| Openings across the track | Each is 1.7 m or wider, or sealed. One clear span of about 3.5 m always remains |
| Overhead | 2.4 m over any floor. Signs and spinners checked. Ceilings at least 2.4 m |
| Stacked floors | 2.7 m apart vertically (2.4 m plus the floor itself), or not overlapping |
| Lifts | Up only, 3 s or longer, 2 m/s or less, worst wait 4 s or less, wide enough lobby, deck lines up, clear mouth, gates on both sides |
| Hazards | Warning at least 1.5 s, repeatable clock, cool time, on a straight, inside the floor. **A clear lane must exist for the full ride through at every moment**, checked by stepping the clocks |
| Checkpoints | In order, 6 to 70 m apart, and never with a respawn inside a hazard |
| Time | Clean run inside the tier, 3.5 m/s slow run under the cap |

### Stage 7: the bot proof

Proposed pass mark, to be tuned against official maps: the Recliner (widest) and the Bar Stool (tallest) both finish, along with two mid chairs, on two runs, under 1.3 times the tier cap, with no stuck detection and a wipeout rate no worse than official maps. A shortcut is tested separately by forcing bots down it, as `EveryoneUsesCloset` does today [INTERPRETATION, follows H1 and Principle 3]. Bots only ever prove the routes they were told to try, so a bot pass means "finishable", which is well short of "fun".

### Stage 8: the honest limit

A client can lie about finishing. A hacked client can claim an author time of 0.1 s, so a client-reported finish is a courtesy and cannot be proof. Anything public needs the bot proof to run on hardware we control.

### What the example run shows

`node verify_example.js` runs all of the above except stages 7 and 8. Results: the example passes, and 59 of 59 self-tests behaved, including 55 deliberately broken inputs each rejected for the expected reason. The very first run **rejected my own hand-written example** for a coffee machine poking through a wall, a 0.29 m gap beside a plant, and a sign through a ceiling. That is the argument for this whole section.

The schema and example also pass Ajv 8 in strict mode, including the 2020-12 metaschema. **Not verified:** the JavaScript `TrackPath` port has not been compared against the C# output, and the map has never been raced, because Unity was out of scope here. The first job in Phase 0 is comparing the two on golden files.

---

## 8. Security

**The rule: a map is data. The game never runs anything a map contains.**

| Threat | Decision |
|---|---|
| User scripts | Never. There is no scripting field, and there will not be one. Apple 2.5.2 also restricts downloaded code [VERIFIED, S9]. |
| Asset bundles | Never accepted from users. Unity's own manual says not to allow it [VERIFIED, S7]. UnityEvents in a crafted object can reach many more methods than the Inspector shows [VERIFIED, S8]. Even official bundles need more than a CRC check [VERIFIED, S7]. |
| Uploaded meshes, textures, audio | Not in any phase of this plan. Pieces come from the catalog. |
| Types named by data | Parse into fixed C# classes, with no `TypeNameHandling` or equivalent [VERIFIED, S5]. Build by `switch` on an enum. No reflection, `SendMessage` or `Type.GetType` on anything from a map. |
| URLs and file paths | No such field exists. A map cannot ask the game to fetch or open anything. |
| Parser attacks | Check bytes and depth first [VERIFIED, S2]. Reject duplicate keys, which parsers treat differently [VERIFIED, S6]. |
| Share-string zip bomb | Cap inflated output at 64 KiB while decompressing, rather than after. |
| Odd numbers | NaN cannot be in JSON, but guard all values before they reach `Vector3` anyway. |
| Slow regex | Patterns in the schema are plain character classes, which avoids the backtracking problem [VERIFIED, S3]. |
| Lookalike characters | ASCII only in format 1, which avoids the Unicode normalisation work OWASP calls for [VERIFIED, S2]. |
| Map as denial of service | Budgets (section 11), plus a race time limit so a bad map just ends. |
| Prompt injection into Claude | Only a map can come out, and the map is validated. API keys stay on a server. |

Whether purely declarative map data counts as "code" under Apple 2.5.2 is **not addressed** by the text read [INTERPRETATION, UGC 3.4]. It probably doesn't, but ask before relying on that.

---

## 9. Moderation

Allowing maps to reach other players triggers duties. They apply from the moment content is shared inside the app.

**Required by the stores:** filtering of objectionable content, in-app reporting with timely response, blocking of abusive users, published contact details, terms accepted before uploading, ongoing moderation [VERIFIED, S9, S10]. No editor feature may go public without these.

**What we have going for us:** no uploaded art, no free text in the world, and a catalog we chose. Free text is only the title and one-liner.

**What still gets through:**
- Titles. A word filter is needed, and word filters have embarrassing false positives [VERIFIED excerpt, E3]. Add a trademark list, since Trackmania bans those names [VERIFIED, T9].
- **Track shapes.** A route or a field of plants can spell a word or draw something rude from above. No source found describes how any game detects this [UGC 3.5]. Plan on a rendered top-down thumbnail reviewed by a human, before a map is listed publicly, or at least after any report.
- Repeat offenders. Rate limits and a strike ladder [VERIFIED pattern, D2, T9].

**Workload, roughly:** at 100 uploads a day and 30 seconds per thumbnail, that's 50 minutes of a person's time every day, forever, including Christmas. Keep the upload cap low and let trust grow slowly.

**Research gaps that block a public launch:** the EU Digital Services Act, the UK Online Safety Act and children's privacy law (COPPA and equivalents) were not researched [UGC section 5]. A game about office chairs will have children playing it. **Get legal advice before Phase 5.**

---

## 10. Copyright

Not legal advice, and the research covers US law only.

- **Assets:** low risk, because players can only use our catalog. Our catalog's own licences stay on us (`ASSET_CREDITS.md`).
- **Names:** filter known game, brand and character names. Reject anything in the trademark list, and be ready for what slips through.
- **Layouts:** someone can recreate a famous course from another game out of desks. Filtering can't catch that reliably, so it falls to reports and takedowns.
- **For a hosted service, US safe harbour requires:** a registered designated agent, fast takedown on proper notice, a repeat infringer policy that is really applied, and a counter-notice process of 10 to 14 business days [VERIFIED, S11, S12].
- **Terms of service** must grant us a licence to host and display user maps.
- **AI maps:** the system prompt tells Claude not to reproduce named games' courses, but treat that as a courtesy and rely on filtering and reports. `meta.origin` records `ai_assisted`. Who owns an AI-assisted map was not researched and needs legal advice.

---

## 11. Mobile limits

No device measurements exist yet, so every number below is a **starting proposal to be replaced by real measurements on the weakest supported phone**. The biggest risks are build time and memory, since download size is trivial: Reply All is 7 KB raw and about 1.5 KB compressed.

| Limit | Starting cap | Why |
|---|---|---|
| Single piece budget | 1000 points | One budget is the common pattern, and it exists for performance [INTERPRETATION, UGC 4]. Reply All uses 260 |
| Generated track triangles | 60,000 | Reply All estimates 4,510 before props. There's a lot of room, and it may be set lower |
| Props | 120 | GTA caps at 200 props [VERIFIED, G4], on far stronger hardware |
| Flame lanes | 9 | Each caps at 40 particles, so 360 at worst |
| Disco tiles | 120 | Each is a GameObject with its own `Update`. Worth converting to one mesh before raising this |
| Checkpoints | 24 | |
| File size | 64 KiB | |
| Map build time | Under 3 s on a low phone | **Unmeasured** |

Budgets need a plan for change. Forza EventLab raised prop costs later, pushing existing events over budget, and had to apologise [VERIFIED, E1]. Our rule: **a published map is checked against the budget it was published under.** Costs may later fall, and may only rise for new maps.

Also expect limits from `MeshCollider` cooking on WebGL's single thread, browser storage for saved maps, and the lack of an Android build today.

---

## 12. Multiplayer determinism

Don't attempt lockstep on these chairs. Rigid bodies, caster springs and PhysX across phones and browsers won't stay identical, and floating point is only deterministic under conditions we can't meet across devices [VERIFIED, S14]. Unity physics determinism specifically wasn't verified.

Party mode, per the project notes, runs one simulation on a host with phones as controllers. In that mode, only the host needs the map, so custom maps work with no extra effort.

If true online play ever exists, the host or server should be authoritative, and determinism applies only to the map:

| Requirement | Status |
|---|---|
| Same map on every client | SHA-256 of a canonical form (sorted keys, numbers to 2 decimals), compared at join. Implemented in the checker |
| Numbers read the same everywhere | Limited to 2 decimals, within the range JSON handles exactly [VERIFIED, S6] |
| Same hazard timing | `FlameLane` with `raceClock` is good. **`WindField`, `ElevatorDeck` and `TurntableDeck` need moving onto the match clock** |
| Same geometry | Rebuilt per client with float maths, so tiny differences are possible. Harmless with an authoritative host |
| Knockable props | Not synchronised. Cosmetic online, or host-owned |
| Random visuals | `Spinner` and `BeatColor` are visual only, so they need not match |
| Map versions | The join handshake compares format version, catalog version and hash, and fetches the map if needed |

---

## 13. A future sharing service

**Start without one.** A share string carries a whole map in about 2,000 characters (Reply All, deflated and base64url encoded), which fits in a message. PolyTrack shares tracks this way [VERIFIED, K2]. It costs nothing to run. Maps also outlive any server, which matters, because GT6's and ModNation's creations died with their services [VERIFIED, P1, R1]. Export stays available forever, whatever else gets built.

Whether sharing strings that are pasted from outside the app triggers the store UGC rules was not established. Check that before Phase 4 ships.

When a service is justified:

| Feature | Plan | The catch |
|---|---|---|
| Upload | Authenticated, re-validated on the server, bot proof queued, then listed. Upload cap per player, as in Mario Maker 2 [VERIFIED, N1] | Bot runs need a headless Linux build on our hardware |
| Browse | Newest, Most Played, Staff Picks | Staff picks matter: discovery is usually people plus data [INTERPRETATION, UGC 4] |
| Rate | 1 vote per player, can be changed, only after finishing the map, as in Trackmania's Map Review pattern [VERIFIED, T8] | Vote rings. Weight by account age |
| Favourite | Saved to the account | Simple |
| Search | Title, tier, tags from a fixed list | No free-text tags |
| Times | Per-map best times, per map hash | **Forgeable** (section 7). Server re-simulation isn't possible across devices. Launch as personal bests and friends only |
| Trending | Finishes in the last 7 days, decayed, weighted by distinct players | Finishing counts more than starting, so bait titles lose |
| Report | Reasons list, one tap, hides the map for that player right away | Feeds the moderation queue. Must exist on day one |

A rough data model: `Map` (id, hash, format, catalog, author, status, thumbnail), `Proof` (hash, bot result, build version), `Play`, `Rating`, `Favourite`, `Report`, `Strike`. Storage is a rounding error: 100,000 maps at 7 KB is 700 MB. The bill is people.

Don't pick a backend yet. Options such as Unity Gaming Services or a small serverless stack were not compared here.

---

## 14. Phased plan

Effort is in focused working days for one developer working with Claude. Confidence falls quickly as you read down, and phases 4 onwards are educated guesses.

| Phase | What ships | Effort | Confidence | Continue only if |
|---|---|---|---|---|
| **0. Data-driven maps** | C# validator, golden-file check against `TrackPath`, generic JSON builder, per-module bot behaviours, match-clock hazards. Reply All racing in the game from JSON, dev-only | 10 to 20 days | Medium. Bots are the risk | Bots finish Reply All at about the rate they finish official maps |
| **1. Claude as a team tool** | Prompt pack, simplified output schema, repair loop, batch of 20 maps, blind rating against human layouts | 2 to 4 days | Fairly high | Team rates a useful share of them worth playing |
| **2. Faster official maps** | Port the selected level designs to JSON. Measure the build time on real phones. Android build set up | 5 to 10 days | Medium | Measured build time is acceptable |
| **3. Phone editor, local only** | Stamps, live validation, test drive, undo, autosave, local bot proof. No sharing at all | 25 to 45 days | Low | Playtesters finish a map in about 15 minutes and want to make another |
| **4. Share strings** | Export and import, static re-validation on import, name filter. No server | 3 to 6 days | Medium | Check store rules first. Players really do swap codes |
| **5. Minimal hosted service** | Accounts, upload, server validation and bot proof, browse newest, report, block, takedown, admin tools, terms, legal setup | 35 to 70 days, plus legal costs and permanent moderator time | Low | A clear reason, usually demand seen in Phase 4 |
| **6. Living community** | Rating, favourites, search, trending, staff picks, personal and friend times | 15 to 30 days | Low | Enough maps exist to need sorting |
| **7. Claude in the game** | Backend proxy, per-player limits, prompt filtering, cost dashboard | 8 to 15 days, plus per-use spend | Low | A budget has been agreed |
| **8. Online multiplayer on custom maps** | Hash handshake, map fetch, host authority | Can't estimate | None | Online multiplayer exists at all |

**Reaching a public service (through Phase 5) is roughly 80 to 155 working days,** and that's before moderation, which never ends. The first three phases, around 15 to 35 days, pay for themselves through official map production even if players never see an editor. Stopping there is a perfectly respectable outcome.

---

## 15. What not to build yet

- **User scripts, logic blocks, triggers or events.** Not now, and probably never.
- **User-uploaded models, textures, audio or asset bundles.** Never in this plan.
- **Free text on signs in the world.**
- **The hosted service, before share strings show demand.**
- **In-game Claude**, before the team tool has proven useful and a budget exists.
- **Public leaderboards on user maps.** Times can be faked and it's not worth pretending otherwise.
- **Branch paths and door shortcuts**, until generic wall-cutting and generic bot routing exist. Island slots are enough at first.
- **Free 3D camera editing on phones.**
- **New physics features for the editor's sake**, such as moving platforms, jumps, stairs or conveyors. The measured limits already rule most of them out.
- **More catalog pieces than the bots understand.**
- **Remix chains, creator profiles, follows, seasons or revenue sharing.** Those are problems to have after a community exists.
- **Lockstep multiplayer.**

---

## 16. Open questions

1. How long does it take to build a map at runtime on a low phone and in WebGL? Nothing can be decided about the editor before this is known.
2. How many bot-hours does a map need before "finishable" is trustworthy? The Hot Desking runs suggest many.
3. Is Claude's output fun, or merely legal? A blind test will say.
4. What are safe limits for wind and low gravity? They are unmeasured.
5. Do the app stores treat declarative maps and pasted codes as UGC? Ask them.
6. What do EU, UK and children's privacy rules require? Ask a lawyer.
7. Will players build anything at all? Most won't. Phase 3's playtest is the cheapest honest way to find out.
