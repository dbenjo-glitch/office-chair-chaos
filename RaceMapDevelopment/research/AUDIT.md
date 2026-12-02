# Research Audit

Independent sceptic pass over `research/games/` (20 files) and the five deep dives. All sources accessed 2026-11-09.

## 1. Result in brief

- All 25 files were read in full.
- 140 distinct cited URLs were fetched, spread across every file. 136 returned usable content and 4 did not (two FIA PDFs came back as undecodable data, one fan wiki returned 402, one leaderboard returned 403).
- No sampled URL was irrelevant to its topic. One cited page, the Re-Volt Steam guide, now shows a removal notice but still loads.
- Most sampled claims held up, including nearly all numbers (Guinness counts, staff ghosts, mkwrs records, Fujimi Kaido data, F1Laps times, GRID speedrun times, Trackmania rules).
- 26 claim groups were corrected in place across 17 files, plus several time-label clarifications, all listed in section 3. Three were real errors with design consequences: a DiRT 5 race tied to the wrong location, GTA's "flat out" misread as flat terrain, and a GRID reviewer's hypothetical reported as something done.
- About 88 `[VERIFIED...]` tags still rest partly on search excerpts or are marked low confidence. These are disclosed in their files, but they are not verified by the plain meaning of the tag. See section 5.

## 2. Method and limits

- Each file was read, then claims were picked that were load-bearing, numeric, or looked doubtful.
- Each URL was fetched with a targeted question asking whether specific claims were on the page.
- The fetch tool summarises pages through a small model, so a "yes" means the summary supports the claim, not that a person read the page.
- Long pages are read only to about 100,000 characters per fetch.
- I cannot watch video.
- **WebSearch was unavailable.** The one search attempted was refused because the shared session budget was used up. No claim could be cross-checked by a fresh search, so the audit relied on WebFetch alone.
- PDF tooling was not available, so the two FIA PDFs could not be re-read.

## 3. Corrections made in place

### Unsupported claims and wrong attributions

| # | File | Was | Source showed | Change |
|---|---|---|---|---|
| 1 | `games/dirt-5.md`, Course 2 | Changing-snowfall race located at Henningsvaer | The review's Henningsvaer race is a separate, sunny opener. The snowy race is unnamed and unlocated | Heading and fields 1 and 3 rewritten, location "not verified" |
| 2 | `games/gta-online-races.md`, Criminal Records | Terrain "reported as flat", plus "flat loop" and "flat ground" in four places | "Flat" appears only in the phrase for full throttle. Terrain is not described | Elevation set to "not verified", the four derived phrases removed |
| 3 | `games/grid-legends.md`, game-wide | Reviewer built a backwards snowy night race, tagged [VERIFIED] | The reviewer offers it as a hypothetical | Reworded, tagged [OPINION] |
| 4 | `games/grid-legends.md`, Moscow field 10 | Grids spread out over a race, per Traxion | Traxion describes a condensed, jostling pack | Set to "not verified" |
| 5 | `games/re-volt.md`, SuperMarket 2 field 2 | Shortest track in the game, [VERIFIED] | Only a user comment on the page says so | Downgraded to [OPINION] |
| 6 | `games/re-volt.md`, Toys in the Hood field 14 | Basketball appears only on lap one, [VERIFIED] | Page says first lap and is silent on later laps | "Only" moved to [INTERPRETATION] |
| 7 | `games/mario-kart-world.md`, Toad's Factory fields 13, 14, 15 | Reversed Time Trial variant presented as part of the World version | The wiki ties it to a January 2009 Wii tournament | Narrowed to Wii only |
| 8 | `games/asphalt-legends-unite.md`, game-wide and register | Page comments call the time classes seconds | No comment says so. One uses a double-prime mark | Seconds marked as [INTERPRETATION] |
| 9 | `games/burnout-paradise.md`, Big Surf field 2 | Built after telemetry showed the pattern | Telemetry inspired the idea | Reworded |
| 10 | `games/need-for-speed-unbound.md`, Takeover field 14 | Drift events and Takedowns became repetitive | The review says the game overall turns repetitive late | Reworded |
| 11 | `games/trackmania-2020.md`, Deep Dip field 7 | Community plugin | Built by the event organisers | Reworded |
| 12 | `games/trackmania-2020.md`, Midnight Metropolis field 16 | 4,038 KB file | Page shows two numbers without saying which is which | Reworded |
| 13 | `games/trackmania-2020.md`, supporting evidence | Nadeo favours scenery and creative routes | The page says the feature is meant to highlight them. Its selection advice is about accessibility | Reworded |
| 14 | `games/forza-horizon-5.md`, Tunnel Run and Estadio | 2.0-mile length credited to Screen Rant | It comes from Guides4Gamers | Attribution fixed in both fields |
| 15 | `FORZA_DEEP_DIVE.md`, section 9 | Noted the error above as open | Now fixed | Note updated |
| 16 | `FORZA_DEEP_DIVE.md`, section 4.3 | Tilke point cited to S36 and S37 | S37 supports it directly, S36 only loosely | Citation narrowed |
| 17 | `games/forza-motorsport-2023.md`, Maple Valley field 4 | Turn 10's own description | Source is a tweet from the game's social account | Reworded |
| 18 | `games/gran-turismo-7.md`, Tokyo lap list | 1:25.578 was a Sports Soft event | Row shows only "SH", and no car | Car and tyre "not verified" |
| 19 | `GTA_RACING_RESEARCH.md`, Section B | 16 stunt races at launch cited to S22 | S22 says 15, S41 says 16 and gives 12 July 2016 | Conflict stated, citation fixed |
| 20 | `GTA_RACING_RESEARCH.md`, Rocket Kars field 14 | Playlist until 12 December | The year was 2016 | Year added |
| 21 | `RACE_DURATION_RESEARCH.md`, CTR caution | Page does not state lap count | Its introduction says three laps | Corrected |
| 22 | `MARIO_KART_DEEP_DIVE.md`, catalogue and 4.5 | Baby Park "unbanked", and Coconut Mall's escalator signaller with no version | Unbanked is Double Dash only (MK8 is slanted). The signaller is Wii only | Both scoped by version |
| 23 | `MARIO_KART_DEEP_DIVE.md`, section 8 | Second mkwrs row 25 to 30 seconds faster | About 17 to 33 seconds on the five rechecked rows | Range corrected |
| 24 | `games/crash-team-racing-nitro-fueled.md` | Tenerowicz ranking treated as a Nitro-Fueled list | It ranks 16 tracks and names no version | Caveat added |

### Tag downgrades and time labels

| # | File | Change |
|---|---|---|
| 25 | `games/gran-turismo-7.md` | Six DG-EDGE tips were tagged [VERIFIED]. They are a writer's race advice, now [OPINION] |
| 26 | `games/forza-horizon-5.md`, `FORZA_DEEP_DIVE.md` | Goliath's 15 minutes and Horizon Mexico's 1:15 lap were tagged "[VERIFIED] guide estimate, casual". The guides give no car class or pace, so now [OPINION]. The reader comment's range was also misquoted as 10:00 and is now 10:30 to 11:30 |
| also | `games/grid-legends.md` | Five places compared 35 to 46 second Indy laps with the chair lap without saying these are top speedrun times. Now labelled record pace |
| also | `games/trackmania-2020.md` | Two comparisons now say author-medal or author time |
| also | `games/asphalt-legends-unite.md` | The 90-second average lap now says pace is unstated |
| also | `games/re-volt.md` | 24-second lap now says the guide calls it average. Three leaderboard values marked "not verified at source" |
| also | `games/burnout-paradise.md` | Road Rule target times marked "not verified at source" |

## 4. Specific checks requested

**Record pace against typical pace.** After the edits above, every time figure I reviewed states its type or says the type is unknown. The Race Duration file and the Mario, Crash, F1 and GT7 files were already careful. Two standing cautions remain:

- GT7's DG-EDGE "best" laps are undefined on the source pages. The file already calls them near-top by inference.
- The mkwrs tables do not label speed class, and the 150cc reading remains an inference, as the files state.

**Long passages.**

- A scan of all 25 files found no quoted string of 15 words or more. The longest is 14 words, and that is a source article title. The longest actual quotation is 12 words.
- No source has more than one substantive direct quote.
- Spot checks on four sentences closely based on wiki and press pages found no run of 10 or more words matching the source (Mount Wario, Toys in the Hood, Sunshine Airport, Maple Valley).
- This is a sample, not proof, because the wiki-derived sections are close paraphrases. The Mario Kart deep dive already asks readers to re-check before reusing text publicly.

## 5. Weaknesses left in place

- **Excerpt-only [VERIFIED] tags.** About 88 tags say low confidence or rest on a search excerpt. Heaviest are `burnout-paradise.md` (15), `UGC_RESEARCH.md` (12), `gran-turismo-7.md` (10), and `f1-25.md`, `forza-motorsport-2023.md` and `the-crew-motorfest.md` (7 each). A few of those were opened pages. Read these as leads. Most could not be re-tested because the fan wikis and several press sites still refuse automated access.
- **FIA figures in `FORZA_DEEP_DIVE.md`.** S38 and S42 could not be re-read. Rules 5, 6, 7 and 11 lean on them. They remain as the original researcher reported and are flagged in the source table.
- **Sampling.** 140 of about 480 distinct URLs were fetched. Many claims were not individually tested.
- **Casual times.** No game has a measured casual average. The 2:30 to 3:00 casual kart estimate that drives two duration tiers is still a thin inference.
- **Fetch summaries.** One known risk is that the summarising tool can misreport. Where a result looked surprising (Criminal Records, for example) I re-queried the page.

## 6. Games with fewer than three real courses

Every game file has three entries, so none falls short on paper. These files use something other than an individual course for some or all entries:

| File | True individual courses | What the entries actually are |
|---|---|---|
| `need-for-speed-unbound.md` | 0 | A four-race finale, an event type, and a set of 60 road segments |
| `hot-wheels-unleashed-2.md` | 0 | Three environments, each holding 10 tracks. No track is named |
| `asphalt-legends-unite.md` | 0 | Three location families. Route names only, no layouts |
| `the-crew-motorfest.md` | 0 | One randomised mode and two playlists. Trickshot's Hood is the one named event |
| `dirt-5.md` | 0 | Location-plus-event combinations. After correction, Course 2 has no known location |
| `burnout-paradise.md` | 1 | Coast to Coast, a time-trial system, and a whole island zone |
| `gta-online-races.md` | 3 | Courses are real, but Obstacle What? has almost no design data |

## 7. Missing genres

Covered: kart, arcade circuit, sim circuit, open world, off-road, banger racing, time attack with UGC, toy scale, mobile arcade.

Not covered by any game file:

- Anti-gravity or futuristic racing (F-Zero, Wipeout, Redout). One Redout developer article is cited only for pacing.
- Motorcycle racing and physics-based bike trials (MotoGP, Trials). Trials was considered and dropped.
- Top-down or micro-scale racing (Micro Machines style).
- Stage rally (EA WRC, DiRT Rally).
- Water racing (Wave Race, Riptide GP).
- Human-powered or downhill sports racing (Descenders, Riders Republic). This is the closest self-propelled analogue, and the only current evidence is GTA's Tour de Santos.
- Party obstacle racing has duration data for Fall Guys, but no course study.
- Rocket League, iRacing and Real Racing 3 are listed in the duration file as unresearched.

## 8. URLs fetched (accessed 2026-11-09)

Result codes: **ok** claims held; **chg** page read and a claim was changed; **fail** no usable content.

**games/trackmania-2020.md:** chg https://doc.trackmania.com/play/what-is-totd/ · ok https://en.wikipedia.org/wiki/Deep_Dip · ok https://traxion.gg/trackmanias-toughest-map-is-finally-conquered/ · chg https://www.superjumpmagazine.com/trackmania-deep-dip-ii-the-most-difficult-challenge-in-gaming-2/ · chg https://trackmania.exchange/maps/19387 · ok https://www.trackmania.com/news/2079 · ok https://ski-freak.github.io/site/notes/Posts/TM-Theory/TM-Theory---Nadeo-Campaign-Issues-Disambiguated

**games/re-volt.md:** chg https://www.revoltworld.net/dl/market2/ · ok https://www.revoltworld.net/dl/muse2/ · chg https://www.revoltworld.net/dl/nhood1/ · chg https://steamcommunity.com/sharedfiles/filedetails/?id=2842064840 · fail (403) https://www.speedrun.com/revolt/levels

**games/forza-horizon-5.md:** ok https://guides4gamers.com/forza-horizon-5/pois/road-racing-events/ · ok https://guides4gamers.com/forza-horizon-5/pois/street-racing-events/ · ok https://guides4gamers.com/forza-horizon-5/pois/cross-country-racing-events/ · chg https://www.gosunoob.com/?p=195547 · chg https://screenrant.com/forza-horizon-5-best-races-run-first-guide/

**games/hot-wheels-unleashed-2.md:** ok https://www.gamedeveloper.com/design/a-closer-look-at-hot-wheels-unleashed-2---turbocharged-track-builder · ok https://www.thegamer.com/hot-wheels-unleashed-2-turbocharged-best-racetracks/ · ok https://gamerant.com/hot-wheel-unleashed-2-turbocharged-all-best-tracks/ · ok https://www.gamegrin.com/reviews/hot-wheels-unleashed-2-turbocharged-review/ · ok https://www.pcworld.com/article/2120790/hot-wheels-unleashed-2-turbocharged-review-not-just-for-kids.html · ok https://www.escapistmagazine.com/hot-wheels-unleashed-2-turbocharged-review/

**games/the-crew-motorfest.md:** ok https://80.lv/articles/interview-ubisoft-transformed-the-crew-motorfest-into-an-rc-playground · ok https://news.ubisoft.com/en-us/article/1bZH05WOTvTfDTYf6X9MUv/play-the-rc-frenzy-playlist-in-the-crew-motorfest-today · ok https://en.wikipedia.org/wiki/The_Crew_Motorfest · ok https://traxion.gg/the-crew-motorfests-rc-cars-expansion-arrives-6th-may/ · ok https://www.ubisoft.com/en-gb/game/the-crew/motorfest/news-updates/6ZJNOmbDRgPVJcP6VvMFeJ · ok https://www.nme.com/features/the-crew-motorfest-preview-3454536

**games/disney-speedstorm.md:** ok https://traxion.gg/disney-speedstorm-review/ · ok https://www.theloadout.com/disney-speedstorm/tracks

**games/asphalt-legends-unite.md:** chg https://apps.apple.com/us/story/id1441913825 · chg https://asphalt9.info/asphalt9/game-mode/tracks/ · ok https://mobilematters.gg/asphalt-9/asphalt-9-devs-reveal-new-greenland-track

**games/burnout-paradise.md:** ok https://www.thesixthaxis.com/2018/03/16/how-burnout-paradise-remastered-preserves-its-arcade-brilliance/ · ok https://www.playstationlifestyle.net/?p=24631 · chg https://en.wikipedia.org/wiki/Burnout_Paradise · fail (402) https://burnout.fandom.com/wiki/Road_Rules

**games/need-for-speed-unbound.md:** ok https://guides4gamers.com/need-for-speed-unbound/pois/speedruns/ · ok https://gamerant.com/need-for-speed-unbound-all-event-types-explained/ · chg https://digitaltrends.com/gaming/need-for-speed-unbound-review

**games/wreckfest.md:** ok https://pingperfect.com/knowledgebase/318/Wreckfest--List-of-maps.html · ok https://www.modsgaming.us/load/wreckfest/news/update_bug_fixes_tweaks_bonebreaker_valley/115-1-0-6168 · ok https://culturedvultures.com/?p=114376

**games/dirt-5.md:** chg https://hookedgamers.com/pc/dirt_5/review/article-2217.html · chg https://playday.one/2020/11/02/dirt-5-review-dirty-racing · ok https://www.worthplaying.com/article/2020/7/15/news/120627-dirt-5-all-reveals-features-and-game-modes-screens-trailer/

**games/gta-online-races.md:** ok https://www.guinnessworldrecords.com/world-records/449654-most-played-job-overall-in-grand-theft-auto-online · ok https://www.guinnessworldrecords.com/world-records/384854-most-popular-user-created-job-in-gta-online · chg https://gta.wiki/w/Criminal_Records · ok https://www.gtabase.com/gta-online/jobs/races/bike-races

**games/mario-kart-8-deluxe.md:** ok https://www.mariowiki.com/Baby_Park · ok https://www.mariowiki.com/Mount_Wario · ok https://www.mariowiki.com/Twisted_Mansion · ok https://www.shacknews.com/article/142580/mario-kart-8-deluxe-96-tracks-ranked · ok https://mkwrs.com/mk8dx/

**games/mario-kart-world.md:** ok https://www.mariowiki.com/Boo_Cinema · chg https://www.mariowiki.com/Toad%27s_Factory · ok https://www.mariowiki.com/Rainbow_Road_(Mario_Kart_World) · ok https://mkwrs.com/mkworld/ · ok https://www.gaming.net/all-courses-in-mario-kart-world-ranked · ok https://simplestreviews.blogspot.com/2025/07/mario-kart-world-tracks-ranked.html

**games/crash-team-racing-nitro-fueled.md:** ok https://gamesatlas.com/crash-team-racing/features/time-trials-in-crash-team-racing-nitro-fueled-all-n-tropy-oxide-ghost-times · ok https://whatculture.com/gaming/crash-team-racing-nitro-fueled-10-best-tracks?page=10 · chg https://brianner.squarespace.com/sport/ranking-all-16-crash-team-racing-tracks · ok https://www.pushsquare.com/news/2019/07/guide_ctr_nitro-fueled_-_where_to_find_all_shortcuts

**games/sonic-racing-crossworlds.md:** ok https://en.wikipedia.org/wiki/Sonic_Racing:_CrossWorlds · ok https://gameranx.com/features/id/553628/article/sonic-racing-crossworlds-all-red-star-ring-locations/ · ok https://simplestreviews.blogspot.com/2025/10 · ok https://www.watchmojo.com/articles/10-hardest-tracks-in-sonic-racing-crossworlds · ok https://allthings.how/sonic-racing-crossworlds-the-best-parts-from-tracks-to-gadgets/

**games/forza-motorsport-2023.md:** ok https://forza.net/news/forza-motorsport-fujimi-kaido · ok https://forza.net/events/featured-rivals-mobil-1-jamie-chadwick · ok https://traxion.gg/the-five-best-fictional-racetracks-of-all-time/ · chg https://www.gamingbolt.com/forza-motorsport-reveals-updated-maple-valley-raceway (cited in the file without www)

**games/grid-legends.md:** ok https://www.speedrun.com/api/v1/levels/592y8k7w/records · ok https://driver61.com/circuit-guide/brands-hatch-indy · ok https://en.wikipedia.org/wiki/Brands_Hatch · chg https://traxion.gg/grid-legends-review-a-return-to-form-with-caveats/ · ok https://gamingbolt.com/grid-legends-15-features-you-need-to-know · ok https://racinggames.gg/misc/grid-legends-tracks-which-locations-have-been-confirmed-so-far/ · ok https://racinggames.gg/misc/grid-legends-gameplay-first-look-at-gameplay-reveals-thrilling-racing-action/

**games/gran-turismo-7.md:** ok https://www.gran-turismo.com/us/news/00_4866094.html · chg https://www.dg-edge.com/database/tracks/tokyo-expressway-central-clockwise/354 · ok https://www.gran-turismo.com/gb/news/03_0014588.html · chg https://www.dg-edge.com/articles/news/gt7-daily-races-week-19-trial-mountain-yamagiwa-spa/678 · chg https://www.dg-edge.com/articles/news/gt7-daily-races-week-31-2026-tsukuba-trial-mountain-barcelona/712 · ok https://jalopnik.com/this-video-puts-gran-turismo-7s-grand-valley-transforma-1850150272

**games/f1-25.md:** ok https://www.f1laps.com/f1-25/leaderboard/monaco/ · ok https://www.f1laps.com/f1-25/average-lap-times/ · ok https://www.f1laps.com/f1-25/leaderboard/netherlands_reverse/ · ok https://www.carthrottle.com/news/f1-25-will-have-reverse-tracks · ok https://f1chronicle.com/circuit-de-monaco-technical-guide/ · ok https://www.autosport.com/f1/news/147294/zandvoort-banking-twice-as-steep-as-indianapolis · ok https://www.formula1.com/en/latest/article/circuit-guide-everything-you-need-to-know-about-the-suzuka-circuit.2BbgsRdkeux78UBGbmYiZV

**MARIO_KART_DEEP_DIVE.md:** ok https://nintendoeverything.com/?p=83922 · ok https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-18-mario-kart-world-part-2 · ok https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-18-mario-kart-world-part-3 · ok https://www.nintendo.com/en-gb/News/2017/May/UK-fans-declare-Rainbow-Road-the-best-course-in-Mario-Kart-8-Deluxe--1221007.html · ok https://iwataasks.nintendo.com/interviews/3ds/mario-kart-7/1/1 · ok https://iwataasks.nintendo.com/interviews/3ds/mario-kart-7/0/1 · chg https://www.mariowiki.com/Coconut_Mall · ok https://www.mariowiki.com/Sunshine_Airport

**FORZA_DEEP_DIVE.md:** ok https://www.gamedeveloper.com/design/a-rational-approach-to-racing-game-track-design · fail (binary) https://www.fia.com/sites/default/files/appendix_o_2023_published_31.08.2023.pdf · fail (binary) https://www.fiakarting.com/sites/default/files/2025-11/Appendix%2013%20-%20Licence%20Criteria.pdf · ok https://gamingbolt.com/?p=640080 · ok https://news.xbox.com/en-us/2021/07/26/exploring-the-biomes-and-seasons-of-forza-horizon-5/ · chg https://www.racefans.net/?p=301972 · ok https://www.autosport.com/f1/feature/3027/driven-by-design-interview-with-hermann-tilke · ok https://weathertechraceway.com/pages/track-information

**GTA_RACING_RESEARCH.md:** ok https://gta.wiki/w/Street_Race_Series · ok https://gta.wiki/w/Street_Race_-_Up_Your_Alley · ok https://gta.wiki/w/Time_Trials · chg https://gta.wiki/w/Stunt_Races · chg https://www.gtabase.com/news/grand-theft-auto-v/gta-online-cunning-stunts-now-available · chg https://www.gtaboom.com/gta-online-stunt-race-creator-contest-winners-announced-04d7 · ok https://kotaku.com/gta-online-s-new-formula-1-races-are-cool-but-too-tough-1841958708 · ok https://gtalens.com/job/1UZwpDajtUG4hMLl3MRmqg

**RACE_DURATION_RESEARCH.md:** ok https://traxion.gg/asphalt-legends-adds-imsa-endurance-racing-mode/ · ok https://doc.trackmania.com/create/map-review/weekly-shorts-guidelines/ · ok https://doc.trackmania.com/create/map-review/weekly-grands-guidelines/ · ok https://doc.trackmania.com/play/how-to-play-cotd/ · ok https://gamedevreports.substack.com/p/gameanalytics-mobile-gaming-benchmarks · ok https://nintendolife.com/features/death-by-a-thousand-karts-can-we-race-all-96-mario-kart-8-deluxe-tracks-in-a-single-session · ok https://traxion.gg/your-guide-to-gran-turismo-7s-daily-races-w-c-4th-july-little-scamp/ · ok https://developer.android.com/google/play/vitals/launch-time · ok https://magnopus.com/blog/the-art-of-designing-a-memorable-race-track · ok https://e-enfance.org/en/mario-kart-tour/

**UGC_RESEARCH.md:** ok https://doc.trackmania.com/create/map-review/submit-your-map-to-map-review/ · ok https://www.gtabase.com/news/grand-theft-auto-v/title-updates/gta-v-title-update-1-43-notes-southern-s-a-super-sport-series · ok https://www.fallguys.com/news/introducing-fall-guys-creative · ok https://www.robtopgames.com/faq/en/answers/level/ · ok https://www.gran-turismo.com/gb/gt6/manual/coursemaker/application01.html · ok https://www.nintendolife.com/news/2014/04/mario_kart_8_producer_explains_the_absence_of_a_custom_track_creator · ok https://videogameschronicle.com/news/mario-maker-2-increases-course-limit-100 · ok https://mp1st.com/news/forza-horizon-5-update-for-march-8-includes-fixes-devs-issue-apology-for-eventlab-issue · ok https://ajv.js.org/security.html · ok https://gafferongames.com/post/floating_point_determinism/ · ok https://docs.unity.com/en-us/engine/current/manual/assets-and-media/assets-managing-runtime/assetbundles-section/asset-bundles-integrity
