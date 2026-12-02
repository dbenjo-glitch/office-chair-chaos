// Builds every layout SVG and prints the rule check. The portfolio text is written by doc.js.
'use strict';
const fs = require('fs');
const path = require('path');
const { build, validate } = require('./engine');
const { topView, elevationView } = require('./render');
const maps = [...require('./maps_a'), ...require('./maps_b')];
const OUT = path.join(__dirname, '..');
const results = [];
let problems = 0;
for (const m of maps) {
  const res = build(m);
  const warn = validate(res);
  results.push(res);
  fs.writeFileSync(path.join(OUT, `${m.slug}_top.svg`), topView(res));
  fs.writeFileSync(path.join(OUT, `${m.slug}_elevation.svg`), elevationView(res));
  const laps = m.laps || 1;
  console.log(`${m.slug}: L=${res.L.toFixed(0)}x${laps} clean=${res.clean.toFixed(1)} casual=${res.casual.toFixed(1)} slow=${res.slow.toFixed(1)} sig=${res.sigFrac ? (res.sigFrac * 100).toFixed(0) + '%' : 'n/a'}`);
  res.alts.forEach((a) => console.log(`   ${a.id} ${a.name} [${a.type}] alt=${a.len.toFixed(1)} main=${a.mainL.toFixed(1)} saved=${a.savedM.toFixed(1)}m net=${a.savedS.toFixed(2)}s`));
  warn.forEach((w) => { problems++; console.log('   WARN ' + w); });
}
console.log('problems', problems);
module.exports = { results };
