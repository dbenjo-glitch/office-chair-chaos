// Writes MAP_IDEA_PORTFOLIO.md from the same data that draws the layouts, so the numbers always agree.
'use strict';
const fs = require('fs');
const path = require('path');
const { TIERS } = require('./engine');
const { results } = require('./build');
const OUT = path.join(__dirname, '..', '..', 'MAP_IDEA_PORTFOLIO.md');
const r0 = (n) => Math.round(n);
const half = (n) => Math.round(n * 2) / 2;

const uniq = {
  could_have_been_an_email: ['Monday open plan', 'Teaching map. A U-turn around a conference table, no throw hazards'],
  hot_desking: ['Open plan on fire', 'Reading a lane-booking board: four-lane and three-lane flame rows on different clocks'],
  the_great_reorg: ['Cubicle farm', 'The map changes: a knocked domino row opens a shortcut for everyone'],
  burnt_popcorn: ['Office block in a false alarm', 'Pure downhill momentum, and a green-or-red gamble on a descending lift'],
  last_slice: ['Lobby and open-plan floor', 'Free-choice room: one gate, no painted route, a dozen lines'],
  the_merger: ['Two towers and skybridges at dusk', 'Zigzag descent across wind-blown glass bridges with three lines at every hairpin'],
  thermostat_war: ['Two-climate office', 'Wind surfing, and a road that crosses above itself'],
  the_big_red_breaker: ['Data centre at 3 am', 'Lap 2 rewrites the hazards, and a hot-or-cold fork you choose every lap'],
  q3_earnings: ['Presentation at giant scale', 'The floor is literally a graph: humps, a lift as forecast, a plunge as the correction'],
  mandatory_wellness: ['Corporate spa', 'Calm as a threat: a breathing-exercise hazard and a turntable shortcut'],
  hundred_years_of_synergy: ['One building, six eras', 'Six looks in one route, each behind a fire door'],
  demolition_day: ['Condemned tower', 'A swinging wrecking ball and rolling blasts, then the whole map collapses'],
  corporate_ladder: ['Tower climb to the roof', 'Three lifts as promotions, each floor richer, ending in rotor wash'],
  afterparty_in_orbit: ['Party floor and an office in orbit', 'A mid-corner gravity line, a burning-sky descent and a robot dragon'],
};

const L = [];
const push = (...a) => L.push(...a);
push('# Map Idea Portfolio', '');
push('Fourteen original race maps for Office Chair Chaos, merged from 24 ideas across three design lenses. Each map turns a piece of workplace life into a racetrack, and each one can be described in one funny sentence.', '');
push('Every number below comes from a route drawn in metres and checked against [CHAIR_PHYSICS_CONSTRAINTS.md](CHAIR_PHYSICS_CONSTRAINTS.md). **None of these maps has been driven yet.** Times are estimates until a greybox is raced in Unity.', '');

push('## The 14 maps at a glance', '');
push('| # | Map | Tier and format | Track (m) | Clean (s) | Casual (s) | Lifts | Build difficulty |', '|---|---|---|---|---|---|---|---|');
results.forEach((res, i) => {
  const m = res.map, laps = m.laps || 1;
  const fmt = `${TIERS[m.tier].label}, ${laps > 1 ? `${laps} laps` : 'point to point'}`;
  push(`| ${i + 1} | [${m.name}](#${i + 1}-${m.name.toLowerCase().replace(/[^a-z0-9 -]/g, '').replace(/ /g, '-')}) | ${fmt} | ${r0(res.total)} | ${r0(res.clean)} | ${r0(res.casual)} | ${res.lifts.length ? res.lifts.length * laps : 0} | ${m.diff[0]} of 5 |`);
});
push('');
push('Suggested build order is by difficulty: start with the 1s and 2s to prove the kit of parts, and save the 5 for last.', '');

push('## What makes each one different', '');
push('| Map | Setting | The thing only this map does |', '|---|---|---|');
results.forEach((res) => push(`| ${res.map.name} | ${uniq[res.map.slug][0]} | ${uniq[res.map.slug][1]} |`));
push('');

push('## How the numbers were made', '');
push('- **Length** is measured along a drawn route: straights and arcs of real radius, not a guess. The source lives in `layouts/_source/` and can be rerun with `node doc.js`.');
push('- **Clean run** uses 4.5 m/s, slowed in corners under 6 m radius (v = square root of 3.7 x radius) and to 4 m/s on real climbs, plus 2 s for the standing start and the lift rides with an average wait.');
push('- **Casual run** uses 3.75 m/s. The **slowest** figure uses 3.5 m/s and is checked against the tier cap (sprint 65 s, standard 100 s, spectacle 140 s). Every map passes.');
const overCasual = results.filter((r) => r.casual > TIERS[r.map.tier].hi + 0.5).map((r) => `${r.map.name} (${r0(r.casual)} s)`);
if (overCasual.length) push(`- A casual run on ${overCasual.join(', ')} goes a little past the top of its typical range, but stays under the hard cap. Trim these first if playtests run long.`);
const lateSig = results.filter((r) => r.sigFrac > 0.76).map((r) => `${r.map.name} (${r0(r.sigFrac * 100)} percent)`);
if (lateSig.length) push(`- The research proposes a main set piece at 55-75 percent of the race. ${lateSig.join(', ')} put theirs later on purpose, as a final-pressure piece. That timing guideline is unsourced, so playtests should judge it.`);
push('- **Descents are not sped up.** Chairs probably run faster downhill, but that is unmeasured, so downhill maps may come in a little quicker than shown.');
push('- **Shortcut savings** are estimates, including a cost for the moves they need. A full stop, spin and go costs about 3 s (brake 0.6 s, spin about 0.5 s, then about 2 s of lost acceleration), and a slower pivot about 1.8 s. So a shortcut that needs a full stop must skip roughly 15 m or more to pay. Several source ideas failed this test and were rebuilt so they do skip that much.');
push('- **Automatic checks** on every route: climbs 7 degrees or less, descents 12 degrees or less including at the inner edge of curves, widths, half width smaller than corner radius, lift speed, floors not overlapping, overhead clearance at crossings, and that laps close.', '');

push('## Rules applied across the set', '');
push('- Up by lift, down by long ramps. No stairs, no square steps up, and no jump with a landing drop over 0.5 m.');
push('- Turntables are never on the main road, because the rim is both entry and exit and even a 5 mm lip stops a caster. Any turntable is a side option.');
push('- Every hazard is warned, runs on a fixed clock and always leaves a free lane. Only a few can throw you.');
push('- Shortcuts sit inside wide sections, separated by furniture, because the track is one centreline. Routes that leave the ribbon are flagged in their risks.');
push('- Bots keep to the main line unless told otherwise. All race-position reactions are cosmetic.');
push('- Originality: settings and gags are our own. No layout, name, character or course concept is taken from any game.', '');

push('## Merged and dropped', '');
push('| Final map | Built from | Taken from the second idea |', '|---|---|---|');
[
  ["Could've Been an Email", 'Could\'ve Been an Email + Monday Morning Mayhem', 'The Table Turn and named timed zones'],
  ['Hot Desking', 'Hot Desking', 'Kept nearly whole, with a better Supply Closet position'],
  ['The Great Reorg', 'The Great Reorg + Cubicle Catastrophe', 'The three-lane fork. Sliding doors were cut'],
  ['Burnt Popcorn', 'Burnt Popcorn + Fire Drill', 'The downhill spiral and toast lanes'],
  ['Last Slice', 'Last Slice', 'Kept nearly whole'],
  ['The Merger', 'The Merger', 'Shortened to stay inside the sprint cap'],
  ['Thermostat War', 'Thermostat War', 'Lap shortened and the overpass geometry worked out'],
  ['The Big Red Breaker', 'The Big Red Breaker + Hot Aisle, Cold Aisle', 'The hot-or-cold fork and status tower'],
  ['Q3 Earnings', 'Q3 Earnings + both Quarterly Review ideas', 'Lift as bar chart, Correction ramp, splits as bars'],
  ['Mandatory Wellness', 'Mandatory Wellness', 'Turntable moved off the main road'],
  ['100 Years of Synergy', '100 Years of Synergy + Buzzword Bingo', 'The Inside the Box gag in the 2024 era'],
  ['Demolition Day', 'Demolition Day', 'Kept nearly whole'],
  ['Climbing the Corporate Ladder', 'Climbing the Corporate Ladder + Golden Parachute', 'The roof reveal and the CEO one floor ahead'],
  ['Afterparty in Orbit', 'Afterparty in Orbit + After-Hours Office Party + Gravity Free Trial', 'The robot dragon, and the mid-corner gravity line'],
].forEach((row) => push(`| ${row.join(' | ')} |`));
push('');
push('Dropped as separate maps: Monday Morning Mayhem, Cubicle Catastrophe, both Quarterly Reviews, Fire Drill, Hot Aisle Cold Aisle, Golden Parachute, After-Hours Office Party, Gravity Free Trial and Buzzword Bingo. Each was a near-duplicate of a stronger map, or, in the case of Buzzword Bingo, read as a list of jokes rather than a place.', '');

results.forEach((res, i) => {
  const m = res.map, laps = m.laps || 1, tier = TIERS[m.tier];
  push('---', '', `## ${i + 1}. ${m.name}`, '', `*${m.one}*`, '');
  push(`![Top-down layout](layouts/${m.slug}_top.svg)`, '');
  push(`**Layouts:** [top-down](layouts/${m.slug}_top.svg), [height along the route](layouts/${m.slug}_elevation.svg)`, '');
  push(`**Visual identity.** ${m.look}`, '');
  const size = laps > 1 ? `${laps} laps of ${r0(res.L)} m, ${r0(res.total)} m in all` : `about ${r0(res.L)} m`;
  const liftTxt = res.lifts.length ? `${res.lifts.length} lift${res.lifts.length > 1 ? 's' : ''} per ${laps > 1 ? 'lap' : 'race'} (${r0(res.liftT)} s of riding and waiting)` : 'no lifts';
  push(`**Format and target time.** ${m.fmt} ${tier.label} tier, track length ${size}. Target clean run about ${r0(res.clean)} s, casual about ${r0(res.casual)} s, slowest about ${r0(res.slow)} s (cap ${tier.cap} s), ${liftTxt}. The main set piece lands about ${r0(res.sigFrac * 100)} percent of the way through the race.`, '');
  push(`**Route${laps > 1 ? ' (lap 1)' : ''}.**`, '');
  push('| Time (s) | Metres | Room | What happens |', '|---|---|---|---|');
  res.secs.forEach((c) => {
    const len = c.kind === 'lift' ? `lift, ${c.rise} m up` : r0(c.len);
    push(`| ${r0(c.t0)}-${r0(c.t1)} | ${len} | ${c.name} | ${c.beat} |`);
  });
  push('');
  if (m.lapNote) push(`**Later laps.** ${m.lapNote}`, '');
  push(`**Signature moment.** ${m.sigText}`, '');
  push('**Shortcuts and alternate routes.**', '');
  res.alts.forEach((a) => {
    let extra;
    if (a.type === 'route') {
      const d = r0(a.savedM);
      extra = Math.abs(d) < 2 ? 'About the same length as the main line.' : `About ${Math.abs(d)} m ${d > 0 ? 'shorter' : 'longer'} than the main line.`;
    } else {
      const net = half(a.savedS);
      extra = `Skips about ${r0(a.savedM)} m. Worth about ${net > 0 ? net.toFixed(1) + ' s' : 'a few tenths of a second'} on a clean run.`;
    }
    push(`- **${a.id} ${a.name}** (${a.w} m wide). ${a.text} ${extra}`);
  });
  push('');
  push(`**Chair-only trick.** ${m.trick}`, '');
  push('**Hazards.**', '');
  push('| Mark | Hazard | Warning | How to avoid it |', '|---|---|---|---|');
  m.hazards.forEach((h) => push(`| ${h.join(' | ')} |`));
  push('');
  push(`**Recovery areas.** ${m.recovery}`, '');
  push(`**Feasibility risks.** ${m.risks}`, '');
  push(`**Implementation difficulty.** ${m.diff[0]} of 5. ${m.diff[1]}`, '');
  push(`**Why you run it again.** ${m.replay}`, '');
});

fs.writeFileSync(OUT, L.join('\n'));
console.log('written', OUT, L.length, 'lines');
