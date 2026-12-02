// Checks example_map.json against map.schema.json, asset_catalog.json and the measured chair limits, then feeds it broken maps
// to prove each rule can actually fail. No dependencies. Run: node verify_example.js
// This is a feasibility check. It does not race a chair: only a bot run in the real game can prove a map is drivable.
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib'), crypto = require('crypto');
const here = (f) => path.join(__dirname, f);
const schema = JSON.parse(fs.readFileSync(here('map.schema.json'), 'utf8'));
const catalog = JSON.parse(fs.readFileSync(here('asset_catalog.json'), 'utf8'));
const exampleText = fs.readFileSync(here('example_map.json'), 'utf8');

// ---- limits (CHAIR_PHYSICS_CONSTRAINTS.md, RACE_DURATION_RESEARCH.md) ----
const L = {
  maxBytes: 65536, maxDepth: 12, climbDeg: 7, descentDeg: 12, verticalRadius: 6, radiusMin: 3, innerMargin: 0.4, mainWidth: 3.5, mixWidth: 6,
  mixLength: 40, gap: 1.7, flush: 0.25, overhead: 2.4, floorThick: 0.3, liftWait: 4, liftRide: 3, liftSpeed: 2, liftBarMargin: 0.75,
  deckW: 4.6, deckD: 4.6, deckGap: 0.5, cruise: 4.5, slowCruise: 3.5, grip: 3.7, startLoss: 2, boarding: 1.5, gridRow: 3.5, gridBack: 2.5, runUp: 12,
  gateGapMin: 6, gateGapMax: 70, mouthClear: 6,
  tiers: { sprint: [40, 60, 65], standard: [60, 90, 100], spectacle: [90, 130, 140] },
};

// ---- strict JSON reader: size, depth, duplicate keys (JSON.parse silently keeps the last duplicate) ----
function parseStrict(text) {
  if (Buffer.byteLength(text) > L.maxBytes) throw code('PARSE_SIZE', 'file too large');
  let i = 0;
  const ws = () => { while (' \t\r\n'.includes(text[i]) && i < text.length) i++; };
  const str = () => { const s = i; i++; while (text[i] !== '"') { if (i >= text.length) throw code('PARSE', 'open string'); if (text[i] === '\\') i++; i++; } i++; return JSON.parse(text.slice(s, i)); };
  const val = (d) => {
    if (d > L.maxDepth) throw code('PARSE_DEPTH', 'nested too deep');
    ws();
    const c = text[i];
    if (c === '{') {
      i++; const o = {}; ws();
      if (text[i] === '}') { i++; return o; }
      for (;;) {
        ws(); if (text[i] !== '"') throw code('PARSE', 'key expected at ' + i);
        const k = str();
        if (Object.prototype.hasOwnProperty.call(o, k)) throw code('PARSE_DUPLICATE', 'duplicate key ' + k);
        ws(); if (text[i++] !== ':') throw code('PARSE', 'colon expected');
        Object.defineProperty(o, k, { value: val(d + 1), enumerable: true, writable: true, configurable: true });
        ws(); const n = text[i++];
        if (n === '}') return o;
        if (n !== ',') throw code('PARSE', 'comma expected');
      }
    }
    if (c === '[') {
      i++; const a = []; ws();
      if (text[i] === ']') { i++; return a; }
      for (;;) { a.push(val(d + 1)); ws(); const n = text[i++]; if (n === ']') return a; if (n !== ',') throw code('PARSE', 'comma expected'); }
    }
    if (c === '"') return str();
    const m = /^(true|false|null|-?(0|[1-9]\d*)(\.\d+)?([eE][+-]?\d+)?)/.exec(text.slice(i, i + 40));
    if (!m) throw code('PARSE', 'bad value at ' + i);
    i += m[0].length;
    return JSON.parse(m[0]);
  };
  const v = val(0); ws();
  if (i !== text.length) throw code('PARSE', 'trailing text');
  return v;
}
function code(c, m) { const e = new Error(m); e.code = c; return e; }

// ---- small JSON Schema reader: knows only the keywords the schema uses, and refuses any other, so nothing is silently skipped ----
const KNOWN = new Set(['$schema', '$id', '$defs', 'title', 'description', '$ref', 'type', 'const', 'enum', 'properties', 'required', 'additionalProperties', 'items', 'minItems', 'maxItems', 'minimum', 'maximum', 'minLength', 'maxLength', 'pattern', 'oneOf', 'allOf']);
function checkKeywords(s, where) {
  if (Array.isArray(s)) return s.forEach((x, i) => checkKeywords(x, where + '/' + i));
  if (!s || typeof s !== 'object') return;
  for (const k of Object.keys(s)) {
    if (!KNOWN.has(k)) throw new Error('schema uses a keyword this checker does not implement: ' + k + ' at ' + where);
    if (k === 'properties' || k === '$defs') for (const p of Object.keys(s[k])) checkKeywords(s[k][p], where + '/' + k + '/' + p);
    else if (k === 'items' || k === 'oneOf' || k === 'allOf') checkKeywords(s[k], where + '/' + k);
  }
}
function typeOf(v) { return v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v; }
function schemaErrors(s, v, at, out) {
  if (s.$ref) { const name = s.$ref.replace('#/$defs/', ''); return schemaErrors(schema.$defs[name], v, at, out); }
  if ('const' in s && v !== s.const) out.push(at + ': must be ' + s.const);
  if (s.enum && !s.enum.includes(v)) out.push(at + ': not in allowed list');
  if (s.type) {
    const t = typeOf(v), ok = s.type === 'integer' ? Number.isInteger(v) : t === s.type;
    if (!ok) { out.push(at + ': expected ' + s.type); return; }
  }
  if (typeof v === 'number') {
    if (s.minimum !== undefined && v < s.minimum) out.push(at + ': below minimum');
    if (s.maximum !== undefined && v > s.maximum) out.push(at + ': above maximum');
  }
  if (typeof v === 'string') {
    if (s.minLength !== undefined && [...v].length < s.minLength) out.push(at + ': too short');
    if (s.maxLength !== undefined && [...v].length > s.maxLength) out.push(at + ': too long');
    if (s.pattern && !new RegExp(s.pattern).test(v)) out.push(at + ': bad characters');
  }
  if (Array.isArray(v)) {
    if (s.minItems !== undefined && v.length < s.minItems) out.push(at + ': too few items');
    if (s.maxItems !== undefined && v.length > s.maxItems) out.push(at + ': too many items');
    if (s.items) v.forEach((x, i) => schemaErrors(s.items, x, at + '/' + i, out));
  }
  if (typeOf(v) === 'object') {
    for (const r of s.required || []) if (!Object.prototype.hasOwnProperty.call(v, r)) out.push(at + ': missing ' + r);
    if (s.additionalProperties === false) for (const k of Object.keys(v)) if (!s.properties || !Object.prototype.hasOwnProperty.call(s.properties, k)) out.push(at + ': unknown field ' + k);
    if (s.properties) for (const k of Object.keys(s.properties)) if (Object.prototype.hasOwnProperty.call(v, k)) schemaErrors(s.properties[k], v[k], at + '/' + k, out);
  }
  if (s.allOf) s.allOf.forEach((x) => schemaErrors(x, v, at, out));
  if (s.oneOf) {
    let hits = 0; const inner = [];
    for (const x of s.oneOf) { const o = []; schemaErrors(x, v, at, o); if (!o.length) hits++; else inner.push(o); }
    if (hits !== 1) { const best = inner.sort((a, b) => a.length - b.length)[0] || []; out.push(at + ': matched ' + hits + ' shapes (need 1). ' + (best[0] || '')); }
  }
}

// ---- track geometry: a line-for-line port of TrackPath.Build in TrackKit.cs ----
const norm2 = (a) => { const m = Math.hypot(a[0], a[1]) || 1; return [a[0] / m, a[1] / m]; };
const ease = (t) => t * t * (3 - 2 * t);
const clamp01 = (t) => Math.max(0, Math.min(1, t));
function buildPath(p) {
  const nodes = p.nodes, n = nodes.length, closed = p.closed, step = 0.5;
  const xz = (i) => { const q = nodes[((i % n) + n) % n]; return [q.x, q.z]; };
  const angle = (a, b) => Math.acos(Math.max(-1, Math.min(1, a[0] * b[0] + a[1] * b[1])));
  const plan = [], rad = [], nodeS = new Array(n + 1).fill(0), corners = [];
  let acc = 0, last = null;
  const add = (q, r) => { if (last) { const d = Math.hypot(q[0] - last[0], q[1] - last[1]); if (d < 1e-4) return; acc += d; } plan.push(q); rad.push(r); last = q; };
  const line = (a, b) => { const len = Math.hypot(b[0] - a[0], b[1] - a[1]), k = Math.max(1, Math.ceil(len / step)); for (let j = 0; j <= k; j++) add([a[0] + (b[0] - a[0]) * j / k, a[1] + (b[1] - a[1]) * j / k], Infinity); };
  const sub = (a, b) => [a[0] - b[0], a[1] - b[1]];
  const wantT = (i) => {
    if (!closed && (i <= 0 || i >= n - 1)) return 0;
    const an = angle(norm2(sub(xz(i), xz(i - 1))), norm2(sub(xz(i + 1), xz(i))));
    return an > 0.02 ? Math.max(0.5, nodes[((i % n) + n) % n].radius) * Math.tan(an * 0.5) : 0;
  };
  const first = closed ? 0 : 1, lastNode = closed ? n : n - 1;
  let cursor = closed ? [0, 0] : xz(0), closeStart = [0, 0];
  if (!closed) { add(cursor, Infinity); nodeS[0] = 0; }
  for (let i = first; i < lastNode; i++) {
    const pv = xz(i - 1), c = xz(i), nx = xz(i + 1);
    const a = norm2(sub(c, pv)), b = norm2(sub(nx, c)), ang = angle(a, b);
    const lenIn = Math.hypot(...sub(c, pv)), lenOut = Math.hypot(...sub(nx, c));
    let r = Math.max(0.5, nodes[i % n].radius);
    let t = ang > 0.02 ? r * Math.tan(ang * 0.5) : 0;
    const tp = wantT(i - 1), tn = wantT(i + 1);
    const maxT = Math.min(tp + t > lenIn ? lenIn * t / (tp + t) : t, tn + t > lenOut ? lenOut * t / (tn + t) : t);
    if (t > maxT) { t = maxT; r = ang > 0.02 ? t / Math.tan(ang * 0.5) : r; }
    if (ang > 0.02) corners.push({ node: nodes[i % n].id, stated: nodes[i % n].radius, effective: r, hw: nodes[i % n].halfWidth });
    const entry = [c[0] - a[0] * t, c[1] - a[1] * t], exit = [c[0] + b[0] * t, c[1] + b[1] * t];
    if (closed && i === first) closeStart = entry;
    if (!(closed && i === first)) line(cursor, entry); else add(entry, Infinity);
    const turn = Math.sign(a[0] * b[1] - a[1] * b[0]);
    if (ang > 0.02) {
      const nrm = [-a[1] * turn, a[0] * turn], centre = [entry[0] + nrm[0] * r, entry[1] + nrm[1] * r];
      const k = Math.max(2, Math.ceil(r * ang / step));
      let mid = -1; const r0 = sub(entry, centre);
      for (let j = 1; j <= k; j++) {
        const th = turn * ang * j / k, cs = Math.cos(th), sn = Math.sin(th);
        add([centre[0] + r0[0] * cs - r0[1] * sn, centre[1] + r0[0] * sn + r0[1] * cs], r);
        if (j === Math.floor(k / 2)) mid = acc;
      }
      nodeS[i] = mid >= 0 ? mid : acc;
    } else nodeS[i] = acc;
    cursor = exit;
  }
  if (closed) { line(cursor, closeStart); nodeS[n] = acc + nodeS[0]; } else { line(cursor, xz(n - 1)); nodeS[n - 1] = acc; }
  const pts = [], hw = [], s = [];
  let l = 0, seg = 0;
  const sum = plan.map((q, i) => { if (i > 0) l += Math.hypot(q[0] - plan[i - 1][0], q[1] - plan[i - 1][1]); return l; });
  plan.forEach((q, i) => {
    const sv = sum[i]; let y, w;
    if (closed) {
      const qs = sv < nodeS[0] ? sv + l : sv; seg = 0;
      while (seg < n - 1 && qs >= nodeS[seg + 1]) seg++;
      const e = ease(clamp01((qs - nodeS[seg]) / Math.max(0.01, nodeS[seg + 1] - nodeS[seg])));
      const A = nodes[seg], B = nodes[(seg + 1) % n];
      y = A.y + (B.y - A.y) * e; w = A.halfWidth + (B.halfWidth - A.halfWidth) * e;
    } else {
      while (seg < n - 2 && sv >= nodeS[seg + 1]) seg++;
      const e = ease(clamp01((sv - nodeS[seg]) / Math.max(0.01, nodeS[seg + 1] - nodeS[seg])));
      y = nodes[seg].y + (nodes[seg + 1].y - nodes[seg].y) * e; w = nodes[seg].halfWidth + (nodes[seg + 1].halfWidth - nodes[seg].halfWidth) * e;
    }
    pts.push([q[0], y, q[1]]); hw.push(w); s.push(sv);
  });
  const m = pts.length, fwd = [], right = [], slope = [];
  for (let i = 0; i < m; i++) {
    const A = closed ? pts[(i - 1 + m) % m] : pts[Math.max(i - 1, 0)], B = closed ? pts[(i + 1) % m] : pts[Math.min(i + 1, m - 1)];
    const d = [B[0] - A[0], B[1] - A[1], B[2] - A[2]], len = Math.hypot(...d) || 1, flat = Math.hypot(d[0], d[2]) || 1;
    fwd.push([d[0] / flat, d[2] / flat]); right.push([d[2] / flat, -d[0] / flat]);
    slope.push(Math.asin(Math.max(-1, Math.min(1, d[1] / len))) * 180 / Math.PI);
  }
  return { id: p.id, closed, pts, hw, s, fwd, right, slope, rad, nodeS, corners, Length: l, nodes, def: p };
}
function indexAt(P, sv) {
  sv = P.closed ? ((sv % P.Length) + P.Length) % P.Length : Math.max(0, Math.min(P.Length, sv));
  let lo = 0, hi = P.s.length - 1;
  while (lo < hi) { const mid = (lo + hi) >> 1; if (P.s[mid] < sv) lo = mid + 1; else hi = mid; }
  return lo;
}

// ---- the rule checks ----
function validate(map) {
  const errs = [], warns = [], stats = {};
  const err = (c, m) => errs.push({ code: c, msg: m });
  const bad = []; schemaErrors(schema, map, '', bad);
  if (bad.length) { bad.slice(0, 6).forEach((m) => err('SCHEMA', m)); return { errs, warns, stats }; }
  if (map.catalogVersion !== catalog.catalogVersion) err('CATALOG_VERSION', 'map needs catalog ' + map.catalogVersion);

  // numbers: at most 2 decimals, so every client hashes and rebuilds the same values
  const walk = (v, at) => {
    if (typeof v === 'number') { if (Math.abs(v * 100 - Math.round(v * 100)) > 1e-6) err('PRECISION', at + ' has more than 2 decimals'); }
    else if (Array.isArray(v)) v.forEach((x, i) => walk(x, at + '/' + i));
    else if (v && typeof v === 'object') Object.keys(v).forEach((k) => walk(v[k], at + '/' + k));
  };
  walk(map, '');

  // ids and allowlists
  const seen = new Set();
  const unique = (id, what) => { if (seen.has(id)) err('ID_DUPLICATE', what + ' ' + id); seen.add(id); };
  map.route.paths.forEach((p) => { unique(p.id, 'path'); p.nodes.forEach((n) => unique(n.id, 'node')); });
  map.modules.forEach((m) => unique(m.id, 'module'));
  map.hazards.forEach((h) => unique(h.id, 'hazard'));
  map.checkpoints.forEach((c) => unique(c.id, 'checkpoint'));
  map.theme.zones.forEach((z) => unique(z.id, 'zone'));
  const allow = (list, id, c) => { const ok = Array.isArray(list) ? list.includes(id) : Object.prototype.hasOwnProperty.call(list, id); if (!ok) err(c, 'not in catalog: ' + id); };
  allow(catalog.themes, map.theme.base, 'ALLOW_THEME');
  map.theme.zones.forEach((z) => allow(catalog.themes, z.theme, 'ALLOW_THEME'));
  map.route.paths.forEach((p) => { allow(catalog.floors, p.floor, 'ALLOW_FLOOR'); allow(catalog.walls, p.wall.style, 'ALLOW_WALL'); });
  map.modules.filter((m) => m.type === 'island').forEach((m) => allow(catalog.islandStyles, m.style, 'ALLOW_ISLAND'));
  map.props.forEach((p) => allow(catalog.props, p.kind, 'ALLOW_PROP'));
  map.dress.forEach((d) => {
    if (d.type === 'sign') allow(catalog.signs, d.phrase, 'ALLOW_SIGN');
    if (d.type === 'disco_floor') allow(catalog.palettes, d.palette, 'ALLOW_PALETTE');
    if (d.type === 'spinner') allow(catalog.spinners, d.kind, 'ALLOW_SPINNER');
  });
  if (errs.some((e) => e.code.startsWith('ALLOW') || e.code === 'ID_DUPLICATE' || e.code === 'CATALOG_VERSION')) return { errs, warns, stats };

  // geometry
  const P = {}; map.route.paths.forEach((p) => { P[p.id] = buildPath(p); });
  const paths = map.route.paths.map((p) => P[p.id]);
  const resolve = (a, what) => {
    const pa = P[a.path]; if (!pa) { err('REF', what + ': no path ' + a.path); return null; }
    const i = pa.nodes.findIndex((n) => n.id === a.node); if (i < 0) { err('REF', what + ': no node ' + a.node); return null; }
    const sv = pa.nodeS[i] + a.along;
    if (!pa.closed && (sv < -0.01 || sv > pa.Length + 0.01)) { err('ANCHOR_RANGE', what + ' is off the end of ' + a.path); return null; }
    return { P: pa, s: pa.closed ? ((sv % pa.Length) + pa.Length) % pa.Length : Math.max(0, Math.min(pa.Length, sv)) };
  };
  const rSpawn = resolve(map.spawns.at, 'spawns'), rFinish = resolve(map.finish.at, 'finish');
  const rCheck = map.checkpoints.map((c) => resolve(c.at, c.id));

  // chain the paths through elevators
  const lifts = map.modules.filter((m) => m.type === 'elevator_bank');
  const chain = [paths[0]], offsets = { [paths[0].id]: 0 };
  let cum = paths[0].Length;
  for (let i = 1; i < paths.length; i++) {
    const m = lifts.find((x) => x.fromPath === paths[i - 1].id && x.toPath === paths[i].id);
    if (!m) { err('CONNECTIVITY', 'no elevator from ' + paths[i - 1].id + ' to ' + paths[i].id); break; }
    offsets[paths[i].id] = cum + 1; chain.push(paths[i]); cum += paths[i].Length + 1;
  }
  if (map.route.kind === 'circuit') {
    if (paths.length === 1 && !paths[0].closed && !lifts.some((m) => m.fromPath === paths[0].id && m.toPath === paths[0].id)) err('CONNECTIVITY', 'circuit does not close');
    if (paths.length > 1 && !lifts.some((m) => m.fromPath === paths[paths.length - 1].id && m.toPath === paths[0].id)) err('CONNECTIVITY', 'circuit does not close through a lift');
  } else {
    if (paths.some((p) => p.closed)) err('CONNECTIVITY', 'point to point cannot use a closed path');
    if (map.route.laps !== 1) err('CONNECTIVITY', 'point to point must be 1 lap');
  }
  lifts.forEach((m) => { if (!P[m.fromPath] || !P[m.toPath]) err('REF', m.id + ': unknown path'); });
  if (lifts.some((m) => !paths.some((p, i) => i > 0 && p.id === m.toPath && paths[i - 1].id === m.fromPath) && !(map.route.kind === 'circuit' && m.toPath === paths[0].id))) err('CONNECTIVITY', 'an elevator joins paths out of order');
  if (errs.length) return { errs, warns, stats };

  // corners, width, slope
  const R2D = 180 / Math.PI;
  for (const pa of paths) {
    for (const c of pa.corners) {
      if (c.effective < c.stated * 0.95) err('RADIUS_CLAMPED', pa.id + ' ' + c.node + ': radius ' + c.stated + ' does not fit, only ' + c.effective.toFixed(1));
      if (c.effective < L.radiusMin) err('RADIUS_MIN', pa.id + ' ' + c.node);
      if (c.hw > c.effective - L.innerMargin) err('RADIUS_INNER_FOLD', pa.id + ' ' + c.node + ': half width folds the inside edge');
      if (c.effective < 6) warns.push(pa.id + ' ' + c.node + ': braking corner, radius ' + c.effective.toFixed(1));
    }
    for (let i = 0; i < pa.pts.length; i++) {
      if (pa.hw[i] * 2 < L.mainWidth - 1e-6) { err('WIDTH_MIN', pa.id + ' at ' + pa.s[i].toFixed(0)); break; }
    }
    let climb = 0, desc = 0, minV = Infinity;
    // height eases between nodes as a smoothstep, whose tightest vertical bend is exactly L*L/(6*rise)
    for (let i = 0; i + 1 < pa.nodes.length; i++) {
      const rise = Math.abs(pa.nodes[i + 1].y - pa.nodes[i].y), len = pa.nodeS[i + 1] - pa.nodeS[i];
      if (rise > 1e-6) minV = Math.min(minV, len * len / (6 * rise));
    }
    const m = pa.pts.length;
    for (let i = 0; i < m; i++) {
      const edgeFactor = isFinite(pa.rad[i]) ? pa.rad[i] / Math.max(0.5, pa.rad[i] - pa.hw[i]) : 1;
      const edge = Math.atan(Math.tan(pa.slope[i] / R2D) * edgeFactor) * R2D;
      climb = Math.max(climb, edge); desc = Math.min(desc, edge);
    }
    if (climb > L.climbDeg + 0.01) err('SLOPE_CLIMB', pa.id + ': climb ' + climb.toFixed(1) + ' deg');
    if (-desc > L.descentDeg + 0.01) err('SLOPE_DESCENT', pa.id + ': descent ' + (-desc).toFixed(1) + ' deg');
    if (minV < L.verticalRadius) err('SLOPE_ROUNDING', pa.id + ': vertical bend radius ' + minV.toFixed(1));
    stats['slope_' + pa.id] = climb.toFixed(1) + ' up, ' + (-desc).toFixed(1) + ' down';
  }

  // elevators
  const shafts = [];
  for (const m of lifts) {
    const A = P[m.fromPath], B = P[m.toPath];
    const end = A.pts[A.pts.length - 1], start = B.pts[0], f = A.fwd[A.fwd.length - 1], fb = B.fwd[0];
    const expect = [end[0] + f[0] * L.deckD, end[2] + f[1] * L.deckD];
    if (Math.hypot(start[0] - expect[0], start[2] - expect[1]) > 0.1) err('ELEVATOR_ALIGN', m.id + ': upper floor does not start past the deck');
    if (Math.acos(Math.max(-1, Math.min(1, f[0] * fb[0] + f[1] * fb[1]))) * R2D > 5) err('ELEVATOR_ALIGN', m.id + ': paths point different ways');
    const rise = start[1] - end[1];
    if (rise < 3) err('ELEVATOR_RISE', m.id + ': lifts go up by at least 3 m');
    if (rise / m.travelSeconds > L.liftSpeed + 0.01) err('ELEVATOR_SPEED', m.id + ': above 2 m/s');
    const cycle = m.travelSeconds * 2 + m.dwellBottom + m.dwellTop;
    const worst = Math.max(0, cycle / m.bays - m.dwellBottom) + L.liftBarMargin;
    if (worst > L.liftWait) err('ELEVATOR_WAIT', m.id + ': worst wait ' + worst.toFixed(1) + ' s');
    const bankHalf = m.bays * (L.deckW + L.deckGap) / 2 + 0.2;
    if (A.hw[A.hw.length - 1] < bankHalf) err('ELEVATOR_LOBBY', m.id + ': lobby narrower than the bank');
    m._wait = worst;
    const c = [end[0] + f[0] * L.deckD / 2, end[2] + f[1] * L.deckD / 2];
    shafts.push({ id: m.id, c, f, half: bankHalf, depth: L.deckD / 2 + 0.3, y0: end[1], y1: start[1] + 3.2, from: A.id, to: B.id });
  }

  // nothing overlaps: floors need room for a tall rider between levels, and lift shafts must stand clear
  outer: for (let a = 0; a < paths.length; a++) for (let b = a; b < paths.length; b++) {
    const PA = paths[a], PB = paths[b];
    for (let i = 0; i < PA.pts.length; i += 4) for (let j = (a === b ? i + 4 : 0); j < PB.pts.length; j += 4) {
      const reach = (PA.hw[i] + PB.hw[j]) * 1.8 + 1;
      if (a === b && PB.s[j] - PA.s[i] < reach) continue;
      if (a === b && PA.closed && PA.Length - PB.s[j] + PA.s[i] < reach) continue;
      const dy = Math.abs(PA.pts[i][1] - PB.pts[j][1]);
      if (dy >= L.overhead + L.floorThick) continue;
      if (Math.hypot(PA.pts[i][0] - PB.pts[j][0], PA.pts[i][2] - PB.pts[j][2]) < PA.hw[i] + PB.hw[j] + 0.25) { err('FLOOR_OVERLAP', PA.id + ' and ' + PB.id + ' near ' + PA.s[i].toFixed(0)); break outer; }
    }
  }
  for (const sh of shafts) for (const pa of paths) for (let i = 0; i < pa.pts.length; i += 2) {
    const nearEnd = (pa.id === sh.from && pa.Length - pa.s[i] < 8) || (pa.id === sh.to && pa.s[i] < 8);
    if (nearEnd || pa.pts[i][1] < sh.y0 - 2.7 || pa.pts[i][1] > sh.y1) continue;
    const dx = pa.pts[i][0] - sh.c[0], dz = pa.pts[i][2] - sh.c[1];
    const fw = Math.abs(dx * sh.f[0] + dz * sh.f[1]), rt = Math.abs(dx * sh.f[1] - dz * sh.f[0]);
    if (fw < sh.depth + pa.hw[i] && rt < sh.half + pa.hw[i]) { err('SHAFT_OVERLAP', sh.id + ' hits ' + pa.id); break; }
  }

  // hazard areas and solid blocks along the track
  const blocks = {}; paths.forEach((p) => { blocks[p.id] = []; });
  const danger = [], occupied = [];
  const inRange = (p, s0, s1, sv) => (p.closed && s1 > p.Length) ? (sv >= s0 || sv <= s1 - p.Length) : (sv >= s0 && sv <= s1);
  for (const h of map.hazards) {
    const r = resolve(h.at, h.id); if (!r) continue;
    const s0 = r.s, s1 = r.s + h.length, pa = r.P;
    if (!pa.closed && s1 > pa.Length) err('ANCHOR_RANGE', h.id + ' runs off the end');
    occupied.push({ P: pa, s0, s1, what: h.id });
    if (h.type === 'flame_row') {
      danger.push({ P: pa, s0, s1, what: h.id });
      const i0 = indexAt(pa, s0), i1 = indexAt(pa, s1);
      for (let i = i0; i <= i1; i++) {
        const dot = pa.fwd[i0][0] * pa.fwd[i][0] + pa.fwd[i0][1] * pa.fwd[i][1];
        if (Math.acos(Math.max(-1, Math.min(1, dot))) * R2D > 2) { err('HAZARD_NOT_STRAIGHT', h.id); break; }
      }
      const lanes = h.lanes;
      lanes.forEach((la, k) => {
        if (la.period < la.warn + la.burn + 2) err('HAZARD_TIMING', h.id + ' lane ' + k + ': no cool time');
        if (la.phase >= la.period) err('HAZARD_TIMING', h.id + ' lane ' + k + ': phase beyond period');
        if (Math.abs(la.lateral) + la.halfWidth > pa.hw[i0] + 1e-6 || Math.abs(la.lateral) + la.halfWidth > pa.hw[i1] + 1e-6) err('HAZARD_BOUNDS', h.id + ' lane ' + k + ' outside the floor');
      });
      // always one lane a rider can stay in for the whole ride through, at any moment
      const transit = h.length / L.cruise + 0.5;
      const period = Math.max(...lanes.map((l) => l.period));
      const burning = (la, t) => { const c = (((t + la.phase) % la.period) + la.period) % la.period; return c >= la.warn && c < la.warn + la.burn; };
      const span = lanes.reduce((a, l) => a * Math.round(l.period * 10), 1) > 6000 ? period * 40 : 600;
      let unavoidable = null;
      for (let t = 0; t < span && unavoidable === null; t += 0.05) {
        let anyClear = false;
        for (const la of lanes) { let clear = true; for (let u = 0; u <= transit && clear; u += 0.05) if (burning(la, t + u)) clear = false; if (clear) { anyClear = true; break; } }
        if (!anyClear) unavoidable = t;
      }
      if (unavoidable !== null) err('HAZARD_UNAVOIDABLE', h.id + ': no clear lane at t=' + unavoidable.toFixed(1));
      for (const d of h.dividers) {
        if (d.to <= d.from || d.to > h.length) err('HAZARD_BOUNDS', h.id + ': divider out of the row');
        blocks[pa.id].push({ s0: s0 + d.from, s1: s0 + d.to, a: d.lateral - d.width / 2, b: d.lateral + d.width / 2, what: h.id });
      }
      stats.flameLanes = (stats.flameLanes || 0) + lanes.length;
    } else {
      if (h.type === 'wind_zone' && (h.onSeconds > 0) !== (h.offSeconds > 0)) err('HAZARD_TIMING', h.id + ': set both on and off, or neither');
      if (h.type === 'wind_zone' && h.onSeconds > 0 && (h.onSeconds < 1 || h.offSeconds < 1)) err('HAZARD_TIMING', h.id + ': flickers too fast to read');
      if (h.type === 'low_gravity') for (let i = indexAt(pa, s0); i <= indexAt(pa, s1); i++) if (pa.rad[i] < 6) { err('HAZARD_LOWG_CORNER', h.id + ': tight corner while grip is reduced'); break; }
      danger.push({ P: pa, s0, s1, what: h.id, soft: true });
    }
  }
  for (const m of map.modules) {
    if (m.type === 'island') {
      const r = resolve(m.at, m.id); if (!r) continue;
      if (m.latTo <= m.latFrom) err('ISLAND_SHAPE', m.id);
      blocks[r.P.id].push({ s0: r.s, s1: r.s + m.length, a: m.latFrom, b: m.latTo, what: m.id });
      occupied.push({ P: r.P, s0: r.s, s1: r.s + m.length, what: m.id });
    }
    if (m.type === 'turntable') {
      const r = resolve(m.at, m.id); if (!r) continue;
      warns.push(m.id + ': turntable is provisional until its edge is proven');
      if (r.P.hw[indexAt(r.P, r.s)] < m.radius) err('HAZARD_BOUNDS', m.id + ' wider than the floor');
      danger.push({ P: r.P, s0: r.s - m.radius, s1: r.s + m.radius, what: m.id });
      occupied.push({ P: r.P, s0: r.s - m.radius, s1: r.s + m.radius, what: m.id });
    }
  }
  let propCost = 0;
  for (const p of map.props) {
    const r = resolve(p.at, p.kind); if (!r) continue;
    const c = catalog.props[p.kind]; propCost += c.cost;
    const th = p.yaw * Math.PI / 180, ca = Math.abs(Math.cos(th)), sa = Math.abs(Math.sin(th));
    const latHalf = (c.w * ca + c.d * sa) / 2, alongHalf = (c.w * sa + c.d * ca) / 2;
    const i = indexAt(r.P, r.s);
    if (Math.abs(p.lateral) + latHalf > r.P.hw[i] + 0.05) err('PROP_BOUNDS', p.kind + ' pokes through the wall');
    if (c.kind === 'solid') { blocks[r.P.id].push({ s0: r.s - alongHalf, s1: r.s + alongHalf, a: p.lateral - latHalf, b: p.lateral + latHalf, what: p.kind }); occupied.push({ P: r.P, s0: r.s - alongHalf, s1: r.s + alongHalf, what: p.kind }); }
  }

  // gaps across the track: every opening is chair-sized or sealed, and one lane stays open
  for (const pa of paths) {
    let reported = false;
    for (let i = 0; i < pa.pts.length && !reported; i += 2) {
      const sv = pa.s[i], hw = pa.hw[i];
      const here2 = blocks[pa.id].filter((b) => inRange(pa, b.s0, b.s1, sv)).sort((x, y) => x.a - y.a);
      if (!here2.length) continue;
      let edge = -hw, widest = 0;
      for (const b of [...here2, { a: hw, b: hw }]) {
        const g = b.a - edge;
        if (g > L.flush && g < L.gap - 1e-6) { err('GAP', pa.id + ' at ' + sv.toFixed(0) + ': opening of ' + g.toFixed(2) + ' m beside ' + (b.what || 'wall')); reported = true; break; }
        widest = Math.max(widest, g); edge = Math.max(edge, b.b);
      }
      if (!reported && widest < L.mainWidth - 0.21) { err('WIDTH_BLOCKED', pa.id + ' at ' + sv.toFixed(0) + ': only ' + widest.toFixed(2) + ' m open'); reported = true; }
    }
  }

  // start grid
  const ps = rSpawn.P, startS = rSpawn.s;
  const rows = Math.ceil(map.spawns.slots / 2);
  const backmost = L.gridBack + (rows - 1) * L.gridRow;
  if (!ps.closed && startS < Math.max(L.runUp, backmost + 1)) err('SPAWN_RUNUP', 'grid needs ' + L.runUp + ' m behind the line');
  for (let k = 0; k < rows; k++) {
    const q = startS - L.gridBack - k * L.gridRow, i = indexAt(ps, q);
    if (ps.hw[i] < map.spawns.halfSpan + 1) err('SPAWN_WIDTH', 'grid row ' + k + ' too close to the wall');
    const hit = [...danger, ...occupied].find((d) => d.P === ps && inRange(ps, d.s0, d.s1, ps.closed ? (q + ps.Length) % ps.Length : q));
    if (hit) err('SPAWN_BLOCKED', 'grid row ' + k + ' on ' + hit.what);
  }
  const mixEnd = startS + L.mixLength;
  for (let i = indexAt(ps, startS); i < ps.pts.length && ps.s[i] < mixEnd; i++) if (ps.hw[i] * 2 < L.mixWidth) { err('WIDTH_START', 'first ' + L.mixLength + ' m must be 6 m wide'); break; }

  // checkpoints in order, spaced, safe to recover at
  const firstIdx = (id) => chain.findIndex((p) => p.id === id);
  const prog = (r) => {
    const base = offsets[r.P.id];
    if (r.P.closed) return ((r.s - startS + r.P.Length) % r.P.Length);
    return base + r.s;
  };
  if (rCheck.includes(null) || !rSpawn || !rFinish) return { errs, warns, stats };
  const gatesAll = [...rCheck.map((r, i) => ({ r, id: map.checkpoints[i].id }))];
  for (let i = 1; i < gatesAll.length; i++) {
    const a = gatesAll[i - 1], b = gatesAll[i], d = prog(b.r) - prog(a.r);
    if (d <= 0) err('CHECKPOINT_ORDER', b.id + ' is not after ' + a.id);
    else if (d < L.gateGapMin) err('CHECKPOINT_SPACING', b.id + ' too close to ' + a.id);
    else if (d > L.gateGapMax) err('CHECKPOINT_SPACING', b.id + ' too far from ' + a.id);
  }
  if (Math.abs(prog(rCheck[0]) - prog(rSpawn)) > 1) err('CHECKPOINT_ORDER', 'first gate must be on the start line');
  gatesAll.forEach(({ r, id }) => {
    const hit = danger.find((d) => !d.soft && d.P === r.P && inRange(r.P, d.s0 - 1, d.s1 + 1, r.s));
    if (hit) err('RECOVERY_HAZARD', id + ' would respawn riders inside ' + hit.what);
  });
  for (const m of lifts) {
    const up = gatesAll.find((g) => g.r.P.id === m.toPath);
    if (!up || up.r.s > 16 + 1e-6) err('ELEVATOR_GATE', m.id + ': needs a gate within 16 m of the upper exit');
    const down = gatesAll.filter((g) => g.r.P.id === m.fromPath).pop();
    if (!down || P[m.fromPath].Length - down.r.s > 20) err('ELEVATOR_GATE', m.id + ': needs a gate in the lobby');
  }
  if (map.route.kind === 'point_to_point') {
    const d = prog(rFinish) - prog(rCheck[rCheck.length - 1]);
    if (d < L.gateGapMin || d > L.gateGapMax) err('FINISH_POSITION', 'finish is ' + d.toFixed(0) + ' m after the last gate');
  } else if (Math.abs(prog(rFinish) - prog(rSpawn)) > 1) err('FINISH_POSITION', 'a circuit finishes on the start line');

  // keep lift mouths clear so a waiting line of chairs has somewhere to stand
  for (const m of lifts) {
    const A = P[m.fromPath], B = P[m.toPath];
    occupied.forEach((o) => {
      if (o.P === A && o.s1 > A.Length - L.mouthClear) err('ELEVATOR_MOUTH', o.what + ' blocks the lobby of ' + m.id);
      if (o.P === B && o.s0 < L.mouthClear) err('ELEVATOR_MOUTH', o.what + ' blocks the exit of ' + m.id);
    });
  }

  // overhead clearance
  for (const d of map.dress) if (d.type === 'sign' || d.type === 'spinner') {
    const r = resolve(d.at, d.type); if (!r) continue;
    const hw = r.P.hw[indexAt(r.P, r.s)], onWall = Math.abs(d.lateral) >= hw - 0.05;
    const bottom = d.up - (d.height || 0) / 2;
    if (!onWall && bottom < L.overhead) err('CLEARANCE', d.type + ' ' + (d.phrase || d.kind) + ' hangs at ' + bottom.toFixed(2) + ' m');
    const ceil = r.P.def.ceilingHeight;
    if (ceil !== undefined && d.up + (d.height || 0) / 2 > ceil + 0.01) err('CLEARANCE', d.type + ' pokes through the ceiling');
  }
  for (const pa of paths) if (pa.def.ceilingHeight !== undefined && pa.def.ceilingHeight < 3) warns.push(pa.id + ': ceiling under 3 m may crowd the camera');

  // race time for the claimed tier
  const driveTime = (pa, s0, s1, v0) => {
    let t = 0;
    for (let i = 1; i < pa.pts.length; i++) {
      if (pa.s[i] <= s0 || pa.s[i] > s1) continue;
      let v = v0; if (isFinite(pa.rad[i])) v = Math.min(v, Math.sqrt(L.grip * pa.rad[i])); if (pa.slope[i] > 2) v = Math.min(v, 4);
      t += (pa.s[i] - pa.s[i - 1]) / v;
    }
    return t;
  };
  const run = (v0, slow) => {
    let t = 0, len = 0;
    paths.forEach((pa, k) => {
      let s0 = k === 0 ? startS : 0, s1 = k === paths.length - 1 ? rFinish.s : pa.Length;
      if (pa.closed) { s0 = 0; s1 = pa.Length; }
      t += driveTime(pa, s0, s1, v0); len += s1 - s0;
    });
    const lift = lifts.reduce((a, m) => a + m.travelSeconds + L.boarding + (slow ? m._wait : m._wait / 2), 0);
    return { t: (t + lift) * map.route.laps + L.startLoss, len: len * map.route.laps };
  };
  const clean = run(L.cruise, false), slow = run(L.slowCruise, true), tier = L.tiers[map.meta.tier];
  stats.length = clean.len.toFixed(0) + ' m'; stats.clean = clean.t.toFixed(1) + ' s'; stats.slow = slow.t.toFixed(1) + ' s';
  if (clean.t < tier[0] || clean.t > tier[1]) err('TIME_TIER', 'clean run ' + clean.t.toFixed(0) + ' s, tier wants ' + tier[0] + '-' + tier[1]);
  if (slow.t > tier[2]) err('TIME_CAP', 'slow run ' + slow.t.toFixed(0) + ' s, cap ' + tier[2]);

  // budget and resource caps
  const b = catalog.budget, pc = catalog.pieceCosts;
  let pts = propCost, disco = 0, confetti = 0;
  const count = (t) => map.hazards.filter((h) => h.type === t).length;
  map.modules.forEach((m) => { pts += pc[m.type]; });
  map.hazards.forEach((h) => { pts += h.type === 'flame_row' ? pc.flame_lane * h.lanes.length : pc[h.type]; });
  map.dress.forEach((d) => {
    if (d.type === 'sign') pts += pc.sign;
    if (d.type === 'spinner') pts += pc.spinner;
    if (d.type === 'confetti') { pts += pc.confetti; confetti++; }
    if (d.type === 'disco_floor') { const n = Math.ceil(d.length / d.tile) * Math.ceil(d.halfSpan * 2 / d.tile); disco += n; pts += n * pc.disco_tile; }
  });
  if (map.finish.celebration === 'confetti') confetti = Math.max(confetti, 1);
  let tris = 0;
  for (const pa of paths) {
    let k = 0, rings = 1;
    for (let i = 1; i < pa.pts.length; i++) {
      const dot = pa.fwd[k][0] * pa.fwd[i][0] + pa.fwd[k][1] * pa.fwd[i][1];
      if (Math.acos(Math.max(-1, Math.min(1, dot))) * R2D > 3 || Math.abs(pa.hw[i] - pa.hw[k]) > 0.08 || pa.s[i] - pa.s[k] > 5) { rings++; k = i; }
    }
    tris += rings * (2 + 12 + 4 + (pa.def.ceilingHeight !== undefined ? 2 : 0));
  }
  const over = (v, cap, c) => { if (v > cap) err(c, v + ' over the cap of ' + cap); };
  over(pts, b.maxPoints, 'BUDGET'); over(disco, b.maxDiscoTiles, 'BUDGET_DISCO'); over(stats.flameLanes || 0, b.maxFlameLanes, 'BUDGET_FLAME');
  over(count('wind_zone'), b.maxWindZones, 'BUDGET_WIND'); over(count('low_gravity'), b.maxLowGravityZones, 'BUDGET_LOWG');
  over(lifts.length, b.maxElevatorBanks, 'BUDGET_LIFTS'); over(map.modules.filter((m) => m.type === 'turntable').length, b.maxTurntables, 'BUDGET_TURNTABLE');
  over(confetti, b.maxConfetti, 'BUDGET_CONFETTI'); over(tris, b.maxTrackTriangles, 'BUDGET_TRIS');
  Object.assign(stats, { budget: pts + ' of ' + b.maxPoints, discoTiles: disco, trackTriangles: tris });
  void firstIdx;
  return { errs, warns, stats };
}

// ---- identical bytes for identical maps: sort keys, fix number form ----
function canonical(v) {
  if (typeof v === 'number') return String(Math.round(v * 100) / 100);
  if (Array.isArray(v)) return '[' + v.map(canonical).join(',') + ']';
  if (v && typeof v === 'object') return '{' + Object.keys(v).sort().map((k) => JSON.stringify(k) + ':' + canonical(v[k])).join(',') + '}';
  return JSON.stringify(v);
}
const hashOf = (m) => crypto.createHash('sha256').update(canonical(m)).digest('hex');

// ---- run it ----
checkKeywords(schema, '#');
const example = parseStrict(exampleText);
const res = validate(example);
const canon = canonical(example), deflated = zlib.deflateRawSync(Buffer.from(canon), { level: 9 });
console.log('EXAMPLE:', example.meta.title, '-', example.meta.oneLiner);
console.log('errors:', res.errs.length ? res.errs : 'none');
console.log('warnings:', res.warns.length ? res.warns : 'none');
console.log('stats:', res.stats);
console.log('size: file ' + Buffer.byteLength(exampleText) + ' B, canonical ' + canon.length + ' B, deflated ' + deflated.length + ' B, share string ' + deflated.toString('base64url').length + ' chars');
console.log('sha256:', hashOf(example));

const clone = () => JSON.parse(exampleText);
const node = (m, id) => m.route.paths.flatMap((p) => p.nodes).find((n) => n.id === id);
const cp = (m, id) => m.checkpoints.find((c) => c.id === id);
const haz = (m, id) => m.hazards.find((h) => h.id === id);
const mod = (m, id) => m.modules.find((h) => h.id === id);
const lift = (m) => mod(m, 'lifts_main');
const tests = [
  ['unknown top-level field', 'SCHEMA', (m) => { m.onLoad = 'x'; }],
  ['a script module type', 'SCHEMA', (m) => { m.modules.push({ id: 'evil', type: 'run_script', code: 'x' }); }],
  ['a prop carrying a download url', 'SCHEMA', (m) => { m.props[0].assetUrl = 'https://example.invalid/bundle'; }],
  ['non-ASCII title', 'SCHEMA', (m) => { m.meta.title = 'Réply All'; }],
  ['flame with too little warning', 'SCHEMA', (m) => { haz(m, 'auto_reply_row').lanes[0].warn = 0.2; }],
  ['elevator ride under 3 s', 'SCHEMA', (m) => { lift(m).travelSeconds = 2; }],
  ['turntable at 60 deg/s', 'SCHEMA', (m) => { m.modules.push({ id: 'tt', type: 'turntable', at: { path: 'ground', node: 'g3', along: 10 }, radius: 3, degreesPerSecond: 60 }); }],
  ['too many props', 'SCHEMA', (m) => { for (let i = 0; i < 200; i++) m.props.push(m.props[3]); }],
  ['wrong catalog version', 'CATALOG_VERSION', (m) => { m.catalogVersion = 2; }],
  ['prop not in the catalog', 'ALLOW_PROP', (m) => { m.props[0].kind = 'gold_toilet'; }],
  ['sign with an unapproved phrase', 'ALLOW_SIGN', (m) => { m.dress[0].phrase = 'anything_i_like'; }],
  ['duplicate id', 'ID_DUPLICATE', (m) => { cp(m, 'cp_bend').id = 'cp_lobby'; }],
  ['three decimals', 'PRECISION', (m) => { node(m, 'g3').x = 10.123; }],
  ['anchor names a missing node', 'REF', (m) => { cp(m, 'cp_bend').at.node = 'nope'; }],
  ['anchor off the end', 'ANCHOR_RANGE', (m) => { cp(m, 'cp_lobby').at.along = 40; }],
  ['climb too steep', 'SLOPE_CLIMB', (m) => { node(m, 'g3').y = 6; node(m, 'g4').y = 6; node(m, 'u0').y = 12; node(m, 'u1').y = 12; node(m, 'u2').y = 12; }],
  ['descent too steep', 'SLOPE_DESCENT', (m) => { node(m, 'u3').z = 60; }],
  ['short dip with a sharp crest', 'SLOPE_ROUNDING', (m) => { const p = m.route.paths[1].nodes; p.splice(5, 0, { id: 'd1', x: 96, y: 0.4, z: 4, halfWidth: 4.5, radius: 8 }, { id: 'd2', x: 96, y: 0, z: 0.7, halfWidth: 4.5, radius: 8 }); }],
  ['radius that does not fit', 'RADIUS_CLAMPED', (m) => { node(m, 'g3').radius = 30; }],
  ['corner tighter than the width allows', 'RADIUS_INNER_FOLD', (m) => { node(m, 'g3').radius = 4; }],
  ['track too narrow', 'SCHEMA', (m) => { node(m, 'g3').halfWidth = 1.2; }],
  ['start section too narrow', 'WIDTH_START', (m) => { node(m, 'g0').halfWidth = 2.5; node(m, 'g1').halfWidth = 2.5; }],
  ['lifts do not line up', 'ELEVATOR_ALIGN', (m) => { node(m, 'u0').x = 20; }],
  ['lift wait over 4 s', 'ELEVATOR_WAIT', (m) => { lift(m).dwellBottom = 2; lift(m).dwellTop = 6; }],
  ['lift faster than 2 m/s', 'ELEVATOR_SPEED', (m) => { for (const id of ['u0', 'u1', 'u2']) node(m, id).y = 12; node(m, 'u3').y = 6; node(m, 'u4').y = 6; node(m, 'u5').y = 6; }],
  ['lobby narrower than the bank', 'ELEVATOR_LOBBY', (m) => { node(m, 'g4').halfWidth = 4; }],
  ['lift going down', 'ELEVATOR_RISE', (m) => { for (const p of m.route.paths[0].nodes) p.y = 8; }],
  ['prop in the lift lobby', 'ELEVATOR_MOUTH', (m) => { m.props.push({ kind: 'plant_pot', at: { path: 'ground', node: 'g4', along: -2 }, lateral: 4.8, yaw: 0 }); }],
  ['no gate after the lift', 'ELEVATOR_GATE', (m) => { cp(m, 'cp_top').at.along = 18; }],
  ['two paths with no lift', 'CONNECTIVITY', (m) => { m.modules = m.modules.filter((x) => x.type !== 'elevator_bank'); }],
  ['circuit that never closes', 'CONNECTIVITY', (m) => { m.route.kind = 'circuit'; m.route.laps = 2; m.finish.at = m.spawns.at; }],
  ['ramp driven through the ground floor', 'FLOOR_OVERLAP', (m) => { node(m, 'u3').x = 46; node(m, 'u3').z = 20; node(m, 'u2').x = 46; }],
  ['flames with one shared clock', 'HAZARD_UNAVOIDABLE', (m) => { haz(m, 'auto_reply_row').lanes.forEach((l) => { l.phase = 1; }); }],
  ['flames on a corner', 'HAZARD_NOT_STRAIGHT', (m) => { haz(m, 'auto_reply_row').at.along = 0; }],
  ['flame lane through the wall', 'HAZARD_BOUNDS', (m) => { haz(m, 'auto_reply_row').lanes[2].lateral = 8; }],
  ['wind flickering every half second', 'HAZARD_TIMING', (m) => { haz(m, 'cooling_fans').onSeconds = 0.5; }],
  ['opening of 1.2 m', 'GAP', (m) => { mod(m, 'cable_tray_slot').latTo = 3.8; }],
  ['a desk across the corridor', 'WIDTH_BLOCKED', (m) => { for (const lat of [-2.2, 2.4]) m.props.push({ kind: 'desk_standard', at: { path: 'ground', node: 'g3', along: 14 }, lateral: lat, yaw: 0 }); }],
  ['prop through the wall', 'PROP_BOUNDS', (m) => { m.props[0].lateral = 7; }],
  ['checkpoints out of order', 'CHECKPOINT_ORDER', (m) => { const a = cp(m, 'cp_row_in').at; cp(m, 'cp_row_in').at = cp(m, 'cp_row_out').at; cp(m, 'cp_row_out').at = a; }],
  ['gates too far apart', 'CHECKPOINT_SPACING', (m) => { m.checkpoints = m.checkpoints.filter((c) => c.id !== 'cp_ramp_mid' && c.id !== 'cp_ramp_foot'); }],
  ['respawn point inside the flames', 'RECOVERY_HAZARD', (m) => { cp(m, 'cp_row_in').at.along = 12; }],
  ['grid with no run-up', 'SPAWN_RUNUP', (m) => { m.spawns.at.along = 6; m.checkpoints[0].at.along = 6; }],
  ['grid on a hazard', 'SPAWN_BLOCKED', (m) => { m.hazards.push({ id: 'g_wind', type: 'wind_zone', at: { path: 'ground', node: 'g0', along: 5 }, length: 6, lateral: 0, halfSpan: 3, direction: 'left', accel: 1, onSeconds: 0, offSeconds: 0 }); }],
  ['low hanging sign', 'CLEARANCE', (m) => { m.dress[0].up = 2.2; }],
  ['finish behind the last gate', 'FINISH_POSITION', (m) => { m.finish.at = { path: 'upstairs', node: 'u4', along: 8 }; }],
  ['wrong tier claimed', 'TIME_TIER', (m) => { m.meta.tier = 'sprint'; }],
  ['over the piece budget', 'BUDGET', (m) => { for (let i = 0; i < 110; i++) m.props.push({ kind: 'vending_machine', at: { path: 'upstairs', node: 'u5', along: -30 }, lateral: 3, yaw: 0 }); }],
  ['too many disco tiles', 'BUDGET_DISCO', (m) => { m.dress.push({ type: 'disco_floor', at: { path: 'upstairs', node: 'u4', along: 10 }, length: 40, tile: 1.5, halfSpan: 10, palette: 'party_neon', beat: 1 }); }],
];
const textTests = [
  ['duplicate key', 'PARSE_DUPLICATE', '{"a":1,"a":2}'],
  ['NaN', 'PARSE', '{"a":NaN}'],
  ['depth bomb', 'PARSE_DEPTH', '['.repeat(60) + ']'.repeat(60)],
  ['huge file', 'PARSE_SIZE', '"' + 'x'.repeat(70000) + '"'],
  ['trailing text', 'PARSE', '{} {}'],
  ['__proto__ key stays data', 'SCHEMA', '{"__proto__":{"polluted":1}}'],
];
let failed = 0;
const report = (name, expect, got, detail) => {
  const pass = got.includes(expect);
  if (!pass) { failed++; console.log('  FAIL', name, '- expected', expect, 'got', got.join(', ') || 'no error', detail || ''); }
};
for (const [name, expect, f] of tests) { const m = clone(); f(m); report(name, expect, validate(m).errs.map((e) => e.code)); }
for (const [name, expect, text] of textTests) {
  let got = [];
  try { const v = parseStrict(text); got = validate(v).errs.map((e) => e.code); } catch (e) { got = [e.code || 'THROW:' + e.message]; }
  report(name, expect, got);
}
if (({}).polluted !== undefined) { failed++; console.log('  FAIL prototype polluted'); }

const goodMaps = [
  ['low gravity on a straight', (m) => { m.hazards.push({ id: 'zero_g', type: 'low_gravity', at: { path: 'upstairs', node: 'u4', along: 12 }, length: 12, lateral: 0, halfSpan: 4, lift: 0.5 }); }],
  ['a provisional turntable', (m) => { m.modules.push({ id: 'tt', type: 'turntable', at: { path: 'upstairs', node: 'u4', along: 14 }, radius: 2, degreesPerSecond: 20 }); }],
  ['moving a node leaves later anchors valid', (m) => { node(m, 'g2').x = 47; node(m, 'g1').x = 47; }],
];
for (const [name, f] of goodMaps) { const m = clone(); f(m); const r = validate(m); if (r.errs.length) { failed++; console.log('  FAIL should pass:', name, r.errs); } }

const shuffled = (v) => { if (Array.isArray(v)) return v.map(shuffled); if (v && typeof v === 'object') { const o = {}; Object.keys(v).reverse().forEach((k) => { o[k] = shuffled(v[k]); }); return o; } return v; };
if (hashOf(shuffled(example)) !== hashOf(example)) { failed++; console.log('  FAIL hash depends on key order'); }

const total = tests.length + textTests.length + goodMaps.length + 1;
if (res.errs.length) failed++;
console.log('self-tests: ' + (total - (failed - (res.errs.length ? 1 : 0))) + ' of ' + total + ' behaved as expected');
console.log(failed ? 'RESULT: FAILED' : 'RESULT: example passes, and every broken map was rejected for the expected reason');
process.exit(failed ? 1 : 0);
