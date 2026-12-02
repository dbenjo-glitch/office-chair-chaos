# User-Generated Track Research

Office Chair Chaos, RaceMapDevelopment. Compiled 2026-11-09. Facts and citations only. Architecture is proposed in a separate document.

## How to read this

**Tags.** [VERIFIED] means an official or documented source. [OPINION] means a player or critic view, and says whose. [INTERPRETATION] means my own reading. [RECORD] is not used, because no lap or race times are relevant to this topic.

**Provenance marks.** Each source in section 6 has a status:
- **read**: I fetched the page and read its text through the fetch tool's summary.
- **excerpt**: I saw only the search tool's summary of the result. The claim may be right, but I did not read the page myself. Treat these as weaker even when the publisher is official.
- **failed**: the fetch returned nothing usable.

**What I could not do.** I cannot watch video and I did not open any of these editors, so nothing here is hands-on. Rules change, and several sources are years old. Limits are stated as of the source's date, not as current.

**Research stopped early.** The session's web search allowance ran out partway through. I then only read pages that earlier searches had already surfaced. Section 5 lists what this left uncovered.

**Selection method.** No authoritative list exists. I chose systems by relevance to a phone and browser racing game, then by influence, by how clearly they answer the validation question, and by how much is documented. Popularity alone was not used. I added Geometry Dash, Fall Guys Creative and PolyTrack, which were not named in the brief, because they are mobile or browser games or have a documented publish gate.

## 1. Summary table

"Gate" means what a creator must do before others can play the track.

| System | Gate before publishing | Stated limits | Sharing and discovery | Moderation evidence | Status |
|---|---|---|---|---|---|
| Trackmania (Nadeo) | Validated map required for Map Review from the editor | Embedded items limited, number not verified | Clubs, Map Review, Track of the Day pipeline | Ubisoft may remove content without notice | verified |
| ManiaExchange (community) | Not verified | Not verified | Site search, awards, categories, API | Staff, modmail, site rules | verified |
| GTA Online Creator | Full test drive required (excerpt only) | 200 props, 20 dynamic props, 68 checkpoints | Publish to Social Club, Rockstar Verified badge | Not verified | partial |
| Hot Wheels Unleashed 2 | Full lap through all checkpoints | Segment length and start bounds, numbers not verified | Online publication, details not verified | Not verified | verified |
| Mario Kart (official) | No official editor in MK8 | n/a | n/a | n/a | verified for MK8 only |
| CTGP Revolution (fan mod) | Not verified | Not verified | Mod distribution, online via Wiimmfi | Not verified | excerpt only |
| Super Mario Maker 2 | Clear check, official wording not verified | 100 uploads per player | Not verified in this pass | Not verified | partial |
| Fall Guys Creative | Completed test run | Per-object budget, number not verified; timer up to 10 min | Share code, editorial playlists | A moderation step exists | verified |
| Geometry Dash | Normal-mode completion | Soft thresholds at 40,000 and 80,000 objects | Rated tabs, Hyped tab | Word filter, rate limits, moderators | verified |
| Forza Horizon 5 EventLab | Not verified | Prop budget, number not verified | Not verified | Word filter problems (excerpt) | partial |
| Gran Turismo 6 course maker | Test drive every section listed as a step | Section tracks barred from some modes | Community area (service ended) | Not verified | verified |
| ModNation Racers | Not verified | Not verified | Top lists in ModSpot | Not verified | verified |
| PolyTrack | Not verified | Not verified | Export code strings | Not verified | verified |
| Other mobile titles | Not verified | Not verified | Friends' tracks, random streams | Not verified | excerpt only |

Of 21 items in this document (14 systems above, 7 safety topics in section 3), 16 have their central claim supported by a page I read. The other 5 are GTA Online, CTGP, Super Mario Maker 2, EventLab and the other mobile titles.

## 2. Creation tools

### 2.1 Trackmania (2020), official

Tools and pieces
- [VERIFIED] The Nadeo Importer converts .fbx files into .Item.Gbx items that the map editor can browse, so creators can add custom meshes. Source T3.
- [VERIFIED] Items are embedded in the .Map.Gbx when a map is saved, and their icons are stripped because embeddable item size is limited. Source T4.

Validation
- [VERIFIED] To submit from the editor to Map Review, a map must be validated and have computed shadows. Only Race type maps qualify, and Club Access is required. Source T1.
- [VERIFIED, excerpt] A community tutorial describes validation as driving from start to finish in the editor, which sets the author time, then saving. The other medals are then set automatically and can be edited. The page is from the older ManiaExchange site, so it may describe an earlier game. Source T7.
- [VERIFIED, excerpt] The community wiki gives default medal formulas: gold is author time times 1.06, silver times 1.2, bronze times 1.5, each rounded up to the next second. It may not match every title or version. Source T6.
- Whether a map must be validated for ordinary club upload or room play: not verified.

Limits
- Total map size for online play: not verified. A search summary gave both 7168 KB and 6144 KB from community pages, and I could not tie either figure to a page I could read. Official docs confirm a limit exists but I found no number (T4).
- [OPINION, player eFFecT, 2020 forum post] Total embedded item size was 1 MB at that time. A Ubisoft staff reply forwarded the request and committed to nothing. Source T5. Current value: not verified.

Sharing, browsing, ratings
- [VERIFIED] Clubs can run a Track Uploads activity to share tracks publicly or with members only. Who may upload and any count limit are not stated. Source T2.
- [VERIFIED] Map Review servers ask players to rate maps on how well they would suit Cup of the Day, Weekly Shorts or Weekly Grands. Ratings are 5 stars, one vote per player, and a new vote overwrites the old one. Leaving the server removes your map from the queue. Sources T1, T8.
- [VERIFIED] Submitted maps may be chosen as Tracks of the Day, Weekly Shorts or Weekly Grands. Source T1. The actual selection criteria: not verified.

Moderation
- [VERIFIED] Ubisoft may remove user content without notice. Names may not be hateful or obscene and may not use copyrighted or trademarked characters, objects, products or pop-culture names. Sanctions range from a warning to a permanent ban. Using a modified game client or cheating tools is an offence. Source T9.

### 2.2 ManiaExchange and Item Exchange (community-run)

- [VERIFIED, excerpt] The operators describe the site as community-run and state no affiliation with Nadeo or Ubisoft. Source T10.
- [VERIFIED] Trackmania Exchange lists categories including Random Map, Tracks of the Day, Featured Maps, Collaborative Maps and Favorite Author Maps, with search pages for maps, mappacks, videos and users, plus a public API link. On the access date the site showed about 321,113 maps and 66,297 users. Moderators are reachable by modmail. Supporters can have their newest maps featured on the front page. Source T11.
- [VERIFIED, excerpt] A ManiaExchange rules page says players award a map to show they enjoyed it. A Python wrapper's docs show maps carry tags and an unlisted flag. Sources T12, T13.
- [VERIFIED] Item Exchange rules require content suitable for all ages, ban cheats, ban uploading other people's creations or modified versions without permission, ban generative AI for screenshots, and let staff edit, remove or hide content. They tell users to report problems to staff rather than police each other. Penalties are not listed. Source T14.
- The Trackmania Exchange map upload rules themselves: not verified. The rules page I fetched returned no rule text.
- [INTERPRETATION] A large part of Trackmania's browsing and rating happens on a third-party site the publisher does not run.

### 2.3 GTA Online Creator

Validation
- [VERIFIED, excerpt] Rockstar's Stunt Race guide says a race must be fully test-driven before it can be saved or published, that every route and checkpoint on divergent paths needs testing, and that changes after publishing need a new run-through. Publishing sends the race to Social Club. Source G1. I could not read the PDF text directly, so confirm before relying on this.
- [VERIFIED] A third-party guide also places testing before publishing and separates two outcomes: Save lets you invite players, while Publish puts the race on Social Club. Source G3.

Limits
- [VERIFIED] Title Update 1.43 raised the Creator limit from 150 props and 20 dynamic props to 200 props and 20 dynamic props. Source G4 reproduces the patch notes. The current limit in 2026: not verified.
- [VERIFIED, excerpt] An earlier change raised props from 100 to 150. Source G1.
- [VERIFIED, fan guide] Checkpoints are capped at 68. Source G5.
- [VERIFIED, older third-party guide] Maximum players is set between 2 and 16. Source G3.
- [VERIFIED, carried over from research/games/gta-online-races.md, not re-read in this pass] Minimum publishable race length is about 0.62 miles. Source G6.
- [VERIFIED, excerpt] One Stunt Race contest required at least 18 checkpoints and 118 props. That is a contest rule, not a publishing rule. Source G7.

Sharing and curation
- [VERIFIED] The best creations receive a Rockstar Verified badge. How they are chosen is not explained. Source G3.
- Job reporting, moderation and removal rules: not verified.

Known problems
- [VERIFIED] The GTA BOOM guide tells creators to use one large prop in place of several small ones and to add decoration last, because the prop cap binds. Source G5.

### 2.4 Hot Wheels Unleashed 2: Turbocharged

- [VERIFIED] Tracks use Mattel orange modules: basic pieces, special variants such as fire rings and cannons, and animated ones such as giant creatures. Stickers boost vehicles and breakable barriers slow them. Source H1.
- [VERIFIED] The flow is: choose an environment, place the start, lay the track, set the finish, validate. Tracks may be circuits or courses. Construction mode locks once a finish is placed or the track closes, and unlocks only when the last module is removed. Modify mode reshapes sections but must respect a maximum single-segment length. Source H1.
- [VERIFIED] Validation means completing a full lap through all checkpoints with the Tractor vehicle, which catches unjumpable ramps and tunnels too narrow for larger vehicles. Test mode is available from the pause menu at any time. Source H1.
- [VERIFIED] All official tracks were built in the same player-facing builder, under the same constraints. Environments were designed around the builder. Source H1.
- [VERIFIED, developer claim] The first game saw over half a million community tracks. Source H1.
- Numeric piece limits, browsing, ratings and moderation: not verified.

### 2.5 Mario Kart and fan tools

- [VERIFIED] In April 2014, Mario Kart 8 producer Hideki Konno said the team could not yet make an editor that would satisfy players or Nintendo, given how hard course design is. He left the door open. Source M1.
- Whether Mario Kart World has a track creator: not verified.
- [VERIFIED, excerpt] CTGP Revolution is a fan mod for Mario Kart Wii that added custom track slots in 2011 and moved online play to Wiimmfi in 2014, with 218 custom tracks playable online. Its team reportedly declined to add tracks new to Mario Kart 8 or Mario Kart Tour, citing legal concerns. Source M2. I could not re-read the page.
- [OPINION, unnamed fan wiki, excerpt] Community track packs influenced the Booster Course Pass. No confirmed link.

### 2.6 Super Mario Maker 2

- [VERIFIED] The upload cap went from 32 to 64 courses, then to 100 on 7 January 2020, marking more than 10 million playable courses. Source N1.
- [VERIFIED, excerpt] Once at the cap, players must delete uploaded courses to post more. Source N2.
- [OPINION, fan comment, excerpt] A creator says they must beat a course to post it. Source N3. Official wording of the clear check: not verified.
- Reporting and takedown rules: not verified.

### 2.7 Fall Guys Creative

- [VERIFIED] A test run must be completed before publishing, to prove the round can be done. A checklist lists required elements such as a start and a finish. Each object has a cost against a fixed budget. Source F1. The Epic help page describes the same order (excerpt, F2). The budget amount: not verified.
- [VERIFIED] Publishing generates a 16-digit Share Code. Friends play via a private Custom Show. Source F3. A later community thread mentions 12 digits, so the current length is not verified (excerpt).
- [VERIFIED] The studio chose rounds for official playlists using play analytics, community channels, originality, player count, difficulty and theme, and could hold good rounds in a backlog. Source F3.
- [VERIFIED] June 2023 notes extended the round timer to a 10-minute maximum. The same notes fixed: rounds that could not be re-published, a false "name in use" prompt, share codes that did not switch rounds, rounds failing to load, infinite loading, disconnects from certain rounds, and rounds that passed moderation but did not show as Published. Source F4.
- [INTERPRETATION] That last fix implies published rounds pass through a moderation step.
- Epic publishes Creator Rules for safe, respectful, age-appropriate content (excerpt, F5). The page returned HTTP 403, so its specific rules: not verified.

### 2.8 Geometry Dash (mobile and PC)

- [VERIFIED, community wiki] A level is verified only when completed in normal mode without a Start Position, with any user coins collected. Early versions allowed practice mode for this. Source D1.
- [VERIFIED] RobTop's FAQ says a level removed from the server cannot be re-uploaded unless it is copied and verified again. Source D2. Community sources say verification is required before upload (excerpt, D3).
- [VERIFIED, community wiki] The object cap rose from 4,000 at launch to 30,000, then 80,000. Update 2.2 removed the hard limit but kept thresholds at 40,000 and 80,000, which can be turned off. Source D1.
- [VERIFIED] Upload failures include a word filter on names and descriptions and a rate limit for too many uploads. Creators cannot delete levels with more than 1,000 downloads, as a guard against stolen accounts, and rated levels cannot be deleted at all. Source D2.
- [VERIFIED] RobTop picks rated levels with no fixed guidelines. Advisors and Moderators can send levels to him, and a Hyped tab lists sent levels for a week. Source D2.

### 2.9 Forza Horizon 5 EventLab

- [VERIFIED] A prop budget correction raised the apparent cost of existing events. It was meant to prevent crashes in very detailed events on devices with limited memory. Playground Games apologised on 8 March 2023 and cut some prop costs so that creators could get back under budget by editing. Source E1.
- [VERIFIED, excerpt] A February 2022 note says publishing Super7 events with both props and traffic was blocked. Source E2.
- [VERIFIED, excerpt] Microsoft said it would adjust its word filter after complaints. Source E3, which later returned 404.
- Publish validation, numeric budget and reporting of shared events: not verified.

### 2.10 Gran Turismo 6 course maker

- [VERIFIED] Tracks were made in a separate tablet app, sent to the game, loaded in an Importer, test-driven section by section, then saved as user tracks. The page lists the test drive as a step and does not say it is enforced. Section tracks, where start and finish differ, were barred from the Community area and some lobby modes. Source P1.
- [VERIFIED] The service has ended and created content can no longer be used in-game. Source P1.

### 2.11 ModNation Racers and LittleBigPlanet Karting

- [VERIFIED] Players painted a road over a terrain template, then edited terrain, props and time of day. Auto-populate could fill a track with items and ramps. Creators set a thumbnail for the online listing. The ModSpot listed Top Tracks and had a Hot Lap mode. Source R1.
- [VERIFIED] Sony announced online shutdown on 12 April 2018 for 10 July, then extended it to 10 October 2018. Source R1.
- [OPINION, critic, excerpt] One reviewer found the tool as shallow or deep as you want. Reviews also called LBP Karting's editor a reuse of ModNation's. Source R2.
- Remixing of downloaded tracks is reported only in search excerpts. Moderation: not verified.

### 2.12 PolyTrack (browser, desktop, Android)

- [VERIFIED] The developer's page describes a built-in editor and exporting tracks to share with other players, on browser, desktop and Android. Source K1.
- [VERIFIED, third-party developer blog] A track can be shared as a single long string. Decoded, it is a list of parts with IDs, coordinates, rotations and height layers, covering roads and control points such as start, finish and checkpoints. Exact encoding is not described. Source K2.
- [VERIFIED, excerpt] Version 0.5.1 notes list a track author field, share button and search. Source K3.
- [OPINION, forum, excerpt] A player reported a track from an older version failing to import, and a developer reply said older tracks should still work. I could not tie this to one URL. Treat as a pointer only.

### 2.13 Other mobile and creation titles (excerpts unless noted)

- [VERIFIED, read] Hot Wheels Unlimited (mobile, 2020) lets players build tracks with loops and boosters, add hazards, and race friends' tracks. Source O1.
- Forever Drive (iOS) streamed user-made track segments at random (O2). Scalextric (iOS) had a track creator and Game Center play (O3). RaceLeague (PC Early Access) has an editor with online sharing (O4).
- Validation and moderation for all of these: not verified.

## 3. Safe import of declarative user content

### 3.1 JSON Schema

- [VERIFIED] Extra properties are allowed by default. `additionalProperties: false` rejects anything not declared. It only sees properties in the same subschema, so it can reject valid properties added via `allOf`, which is what `unevaluatedProperties` handles. `required` must be explicit. `maxProperties` and `propertyNames` bound object shape. Source S1.
- [VERIFIED] OWASP says to set required and additional properties explicitly, since listing a property neither requires it nor rejects unknown fields, and to apply schemas to nested objects with array length limits. Source S2.
- [VERIFIED] Ajv's guidance: schemas should be as trusted as code. Deep nesting can overflow the stack. Some regular expressions run in exponential time on short strings. `pattern` and `format` on large strings, and `uniqueItems` on large arrays, can be slow. It warns against `allErrors: true` in production. Following its steps does not guarantee safety. Source S3. Ajv is a JavaScript library, and equivalent guidance for C# validators was not verified.

### 3.2 Allowlists

- [VERIFIED] OWASP says to define what is accepted and reject the rest, and not to try detecting every malicious string. Check both syntax and semantic sense. Validate on the server even if the client checks too, because client checks can be bypassed. Source S2.
- [VERIFIED] Unity says an explicit allowlist of callable methods is stronger than a blocklist, which must keep up with bypasses. Source S4.
- [VERIFIED] Microsoft warns that deserializers accepting type names from data can be made to instantiate unexpected types, with effects up to running commands. Its first fix is `TypeNameHandling.None`. Source S5.

### 3.3 Bounds and resource limits

- [VERIFIED] OWASP says to apply size and parser limits such as nesting depth before parsing, enforce numeric ranges, string lengths and item counts, and reject invalid input rather than continue with partial data. Source S2.
- [VERIFIED] RFC 8259 lets implementations limit text size, nesting depth, number range and precision, and string length. NaN and Infinity are not valid JSON. Duplicate keys behave unpredictably across parsers. Integers within plus or minus 2^53 minus 1 interoperate exactly. Source S6.
- [VERIFIED] OWASP says to normalise Unicode under one consistent policy before validation, storage and comparison. Source S2.
- [VERIFIED] Game evidence for budgets: GTA's prop and checkpoint caps (2.3), Fall Guys' per-object budget (2.7), and EventLab's budget, which was tied directly to crashes on low-memory devices (2.9).
- [VERIFIED] Later changes to a budget can break existing content. EventLab creators had events pushed over budget by a correction. Source E1.

### 3.4 Why scripts and asset bundles are unsafe

- [VERIFIED] Unity's manual says AssetBundles cannot contain executable code, but altered serialized data might exploit vulnerabilities in application code or the runtime. For user content it says: "Don't allow users to upload binary AssetBundle files directly." Instead, require source assets and build bundles yourself so filtering can be applied. Source S7.
- [VERIFIED] Unity's blog says to treat downloaded bundles like any other downloaded software, and names AnimationEvent, UnityEvent and SendMessage as ways to call arbitrary methods. Source S4.
- [VERIFIED, security researcher] Include Security showed serialized UnityEvents can point to many more methods than the Inspector offers, and demonstrated harmful actions on Windows from a crafted object. Other reachable methods could delete save data or quit the game. The author advises avoiding third-party bundles and warns that sanitizing does not cover every attack. Source S8.
- [VERIFIED] Unity's CRC check is presented as corruption detection. Unity does not claim it proves authenticity. Source S7.
- [INTERPRETATION] A CRC is not a cryptographic hash, so a deliberate attacker could recompute it after altering a file.
- [VERIFIED] Apple guideline 2.5.2 bars apps from downloading or running code that adds or changes features. Guideline 4.7 permits HTML5 and JavaScript mini-games only with conditions such as filtering, reporting, blocking and an index of software. Source S9.
- [INTERPRETATION] Whether purely declarative track data falls under 2.5.2 is not addressed in the text I read.
- Real incidents of malicious mods or custom-game exploits were planned for this section and not researched: not verified. See section 5.

### 3.5 Content moderation requirements

- [VERIFIED] Apple 1.2 requires filtering of objectionable material, reporting with timely responses, blocking of abusive users, and published contact details. Failure can lead to removal. 1.2.1 allows creator content if moderated, says it cannot change the app's core features, and requires identifying content above the app's age rating. Source S9.
- [VERIFIED] Google Play requires users to accept terms before creating or uploading, in-app reporting of content and users, ongoing moderation suited to the content, and blocking for one-on-one or public features. Source S10.
- [VERIFIED] Game patterns found: word filters and rate limits (Geometry Dash), a moderation step (Fall Guys), staff removal and reporting (Item Exchange), a name rule against trademarks (Trackmania).
- [INTERPRETATION] Track geometry can also be offensive, for example by spelling words or drawing shapes when seen from above. I found no source describing how any game detects this: not verified.

### 3.6 Copyright handling (United States only, not legal advice)

- [VERIFIED] 17 U.S.C. 512(c) limits liability for material stored at a user's direction if the provider has no actual or obvious knowledge of infringement, gets no direct financial benefit where it can control the activity, removes material quickly on proper notice, and has a designated agent published on its service and filed with the Copyright Office. Source S11.
- [VERIFIED] 512(i) requires adopting, reasonably implementing and telling users about a repeat infringer policy. 512(g) has the provider notify the user and, after a counter notice, restore material between 10 and 14 business days unless the complainant reports a lawsuit. Source S11.
- [VERIFIED] CRS adds that willful blindness can count as knowledge and that the repeat infringer process need not work perfectly. Source S12, dated March 2020.
- [VERIFIED] Game practice: Trackmania bans trademarked names (T9), Item Exchange bans re-uploading others' work (T14).
- Takedown tooling, EU, UK and children's privacy obligations: not verified.

### 3.7 Determinism for multiplayer

- [VERIFIED] Deterministic lockstep needs the same initial state, same inputs and same time step, with bit-exact results, and a whole-state checksum can detect divergence. Bandwidth scales with input size rather than object count. A late input stalls everyone. Source S13.
- [VERIFIED] Floating point determinism is conditional. Across machines it needs the same executable, compiler and architecture plus controlled floating point settings. Results can differ across compilers, architectures and even debug and release builds. Trig functions can differ between implementations. Physics solvers with CPU-dependent iteration counts break sync. The author treats the question as open. Source S14.
- Determinism guarantees of Unity's physics: not verified in this pass.
- [INTERPRETATION] These sources concern simulation. Track data also has to be identical on every client, and RFC 8259's number and duplicate-key notes (3.3) bear on that.

## 4. Patterns across the evidence ([INTERPRETATION] throughout)

1. Proof that a track can be finished is the most common gate: Hot Wheels, Fall Guys, Geometry Dash, Trackmania's review route and, per excerpts, GTA.
2. A single budget is more common than many separate piece rules, and it exists for performance.
3. Discovery is usually curated by people plus play data rather than left to raw listing: Rockstar Verified, Track of the Day, Fall Guys playlists, RobTop's ratings.
4. Sharing can be as light as a string (PolyTrack) or a code (Fall Guys), without a browsing service.
5. Hosted content dies with the service: GT6 and ModNation both lost it.

## 5. Gaps and limits of this research

- Web search allowance ran out. Not researched: real malware or exploit incidents in mods and custom games, Steam Workshop rules, UEFN and Roblox moderation, EU Digital Services Act, UK Online Safety Act, children's privacy law, Unity physics determinism, Trials and Far Cry editors, canonical JSON hashing.
- Rockstar's two PDF guides came back as binary, and no PDF text tool was available. The Rockstar support page timed out.
- Epic help pages and GTPlanet returned 403. Some Trackmania wiki and ManiaExchange pages returned only a title or index. The English Wikipedia CTGP page and the Gfinity page returned 404.
- The fetch of Include Security's second article was refused by a safety filter, so it is not used beyond its existence.
- Every "read" source was read through a summarising fetch tool, so exact wording should be checked before quoting in anything public.
- No numbers here are confirmed as current for 2026.

## 6. Sources (all accessed 2026-11-09)

| ID | URL | Status |
|---|---|---|
| T1 | https://doc.trackmania.com/create/map-review/submit-your-map-to-map-review/ | read |
| T2 | https://doc.trackmania.com/club/activities/track-uploads/ | read |
| T3 | https://doc.trackmania.com/create/nadeo-importer/ | read |
| T4 | https://doc.trackmania.com/create/nadeo-importer/06-how-to-add-an-icon-to-my-item | read |
| T5 | https://devtrackers.gg/trackmania/p/d1a1abc6-suggestion-increase-or-remove-limit-of-total-item-embedding-size-in-maps | read |
| T6 | https://wiki.trackmania.io/content-creation/map-editor | excerpt (fetch returned title only) |
| T7 | https://tm.mania-exchange.com/s/ft/1049 | excerpt (fetch returned index only) |
| T8 | https://doc.trackmania.com/create/map-review/what-is-map-review/ | read |
| T9 | https://doc.trackmania.com/general/code-of-conduct | read |
| T10 | https://trackmania.exchange/s/ft/13 | excerpt, one of several TMX results; exact page not confirmed |
| T11 | https://trackmania.exchange/about | read |
| T12 | https://tm.mania.exchange/home/rules | excerpt |
| T13 | https://py-trackmaniaio.readthedocs.io/en/latest/trackmania.tmx.html | excerpt |
| T14 | https://item.exchange/rules | read |
| G1 | https://media.rockstargames.com/rockstargames/img/global/news/upload/GTAO_StuntRaceGuide.pdf | excerpt (direct fetch returned binary) |
| G2 | https://media.rockstargames.com/rockstargames/img/global/news/upload/GTAO_Race_Creator_Guide.pdf | failed (binary); not used for claims |
| G3 | https://www.gamepressure.com/gtaonline/race-creator/zd5c1d | read |
| G4 | https://www.gtabase.com/news/grand-theft-auto-v/title-updates/gta-v-title-update-1-43-notes-southern-s-a-super-sport-series | read |
| G5 | https://www.gtaboom.com/GTA_Online:_Stunt_Race_Creator_Guide_Part_2 | read |
| G6 | https://gta.wiki/w/Races_in_GTA_Online | from sibling note, not re-read |
| G7 | https://www.gtaboom.com/gta-online-stunt-creator-contest-announced-df8a | excerpt |
| H1 | https://www.gamedeveloper.com/design/a-closer-look-at-hot-wheels-unleashed-2---turbocharged-track-builder | read |
| M1 | https://www.nintendolife.com/news/2014/04/mario_kart_8_producer_explains_the_absence_of_a_custom_track_creator | read |
| M2 | https://en.wikipedia.org/wiki/CTGP_Revolution | excerpt (fetch returned 404) |
| N1 | https://videogameschronicle.com/news/mario-maker-2-increases-course-limit-100 | read |
| N2 | https://www.shacknews.com/article/112685/how-many-levels-can-you-upload-in-super-mario-maker-2 | excerpt |
| N3 | Fan comment in search results, URL not tied | excerpt, pointer only |
| F1 | https://www.ggrecon.com/guides/fall-guys-creative-mode/ | read |
| F2 | https://www.epicgames.com/help/fall-guys-c-202300000001638/a202300000016845 | excerpt (fetch 403) |
| F3 | https://www.fallguys.com/news/introducing-fall-guys-creative | read |
| F4 | https://www.fallguys.com/en-US/news/june-2023-patch-notes | read |
| F5 | https://www.epicgames.com/help/fall-guys-c-202300000001638/fall-guys-creative-c-202300000001729/fall-guys-creative-creator-rules-a202300000015353 | excerpt (fetch 403) |
| D1 | https://geometrydash.wiki.gg/wiki/Level_Editor | read |
| D2 | https://www.robtopgames.com/faq/en/answers/level/ | read |
| D3 | https://www.mobygames.com/game/70600 | excerpt |
| E1 | https://mp1st.com/news/forza-horizon-5-update-for-march-8-includes-fixes-devs-issue-apology-for-eventlab-issue | read |
| E2 | https://support.forza.net/hc/en-us/articles/4416846799251-FH5-Release-Notes-February-1st-2022 | excerpt |
| E3 | https://www.gfinityesports.com/forza-horizon-5/microsoft-promise-to-fix-word-filter/ | excerpt (fetch 404) |
| P1 | https://www.gran-turismo.com/gb/gt6/manual/coursemaker/application01.html | read |
| R1 | https://en.wikipedia.org/wiki/ModNation_Racers | read |
| R2 | https://gamechronicles.com/littlebigplanet-karting-review-playstation-3/ | excerpt |
| K1 | https://kodub.itch.io/polytrack | read |
| K2 | https://dev.to/jasonguo/we-built-a-track-analyzer-and-2d-route-trainer-for-polytrack-170g | read |
| K3 | https://www.kodub.com/updates | excerpt |
| O1 | https://www.pocketgamer.com/hot-wheels-unlimited/hot-wheels-unlimited-is-a-racing-game-for-ios-and-android-that-allows-players-to | read |
| O2 | https://www.appspy.com/forever-drive-review | excerpt |
| O3 | https://toucharcade.com/games/scalextric | excerpt |
| O4 | https://racinggames.gg/article/raceleague-lets-you-create-and-share-your-own-tracks | excerpt |
| S1 | https://json-schema.org/understanding-json-schema/reference/object | read |
| S2 | https://cheatsheetseries.owasp.org/cheatsheets/Input_Validation_Cheat_Sheet.html | read |
| S3 | https://ajv.js.org/security.html | read |
| S4 | https://unity.com/blog/engine-platform/upm-dependency-confusion-assetbundle-security-in-the-editor | read |
| S5 | https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2326 | read |
| S6 | https://www.rfc-editor.org/rfc/rfc8259.txt | read |
| S7 | https://docs.unity.com/en-us/engine/current/manual/assets-and-media/assets-managing-runtime/assetbundles-section/asset-bundles-integrity | read |
| S8 | https://blog.includesecurity.com/2021/06/hacking-unity-games-malicious-unity-game-objects/ | read |
| S9 | https://developer.apple.com/app-store/review/guidelines/ | read |
| S10 | https://support.google.com/googleplay/android-developer/answer/9876937 | read |
| S11 | https://www.law.cornell.edu/uscode/text/17/512 | read |
| S12 | https://www.everycrsreport.com/reports/IF11478.html | read |
| S13 | https://gafferongames.com/post/deterministic_lockstep/ | read |
| S14 | https://gafferongames.com/post/floating_point_determinism/ | read |
