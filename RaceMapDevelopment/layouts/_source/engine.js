// Layout engine for the Office Chair Chaos map portfolio.
// Turns a turtle-style route description into measured geometry, rule checks and SVG drawings.
// Run with: node build.js (from this folder).
'use strict';
const D = Math.PI / 180;
const STEP = 0.25;

// Route helpers. T: positive degrees turn left, negative turn right.
const S = (len) => ({ t: 'S', len });
const T = (deg, r0, r1) => ({ t: 'T', deg, r0, r1: r1 === undefined ? r0 : r1 });
const R = (name, w, moves, o = {}) => ({ kind: 'sec', name, w, moves, ...o });
const LIFT = (name, rise, ride, wait, o = {}) => ({ kind: 'lift', name, rise, ride, wait, ...o });

const PEN = { squeeze: 0.3, pivot: 1.8, stop: 3.0, route: 0 };
const TIERS = {
  sprint: { label: 'Sprint', lo: 40, hi: 60, cap: 65 },
  standard: { label: 'Standard', lo: 60, hi: 90, cap: 100 },
  spectacle: { label: 'Spectacle', lo: 90, hi: 130, cap: 140 },
};

function lerpKeys(keys, f) {
  if (typeof keys === 'number') return keys;
  if (f <= keys[0][0]) return keys[0][1];
  for (let i = 1; i < keys.length; i++) {
    if (f <= keys[i][0]) {
      const [f0, v0] = keys[i - 1], [f1, v1] = keys[i];
      return v0 + (v1 - v0) * (f - f0) / (f1 - f0 || 1);
    }
  }
  return keys[keys.length - 1][1];
}

function moveLength(m) {
  if (m.t === 'S') return m.len;
  return Math.abs(m.deg) * D * (m.r0 + m.r1) / 2;
}

function build(map) {
  const st = map.start || [0, 0, 0, 0];
  let [x, z, hdeg, y] = st;
  let h = hdeg * D;
  const samples = [], lifts = [], secs = [];
  let s = 0;
  for (const part of map.route) {
    if (part.kind === 'lift') {
      const lf = { ...part, s, i: samples.length, y0: y, y1: y + part.rise, x0: x, z0: z, h0: h };
      if (part.to) { x = part.to[0]; z = part.to[1]; h = part.to[2] * D; }
      lf.x1 = x; lf.z1 = z;
      y += part.rise;
      lifts.push(lf);
      secs.push({ ...part, s0: s, s1: s, i0: samples.length, i1: samples.length, len: 0, y0: lf.y0, y1: lf.y1 });
      continue;
    }
    const len = part.moves.reduce((a, m) => a + moveLength(m), 0);
    const y0 = y, keys = part.yp || (part.y !== undefined ? [[0, y0], [1, part.y]] : [[0, y0], [1, y0]]);
    const i0 = samples.length, s0 = s;
    let done = 0;
    for (const m of part.moves) {
      const ml = moveLength(m), n = Math.max(1, Math.round(ml / STEP)), ds = ml / n;
      for (let k = 0; k < n; k++) {
        let rad = null;
        if (m.t === 'T') {
          const fm = (k + 0.5) / n, r = m.r0 + (m.r1 - m.r0) * fm;
          const dh = (ds / r) * Math.sign(m.deg);
          h += dh / 2; x += Math.cos(h) * ds; z += Math.sin(h) * ds; h += dh / 2;
          rad = r * Math.sign(m.deg);
        } else { x += Math.cos(h) * ds; z += Math.sin(h) * ds; }
        done += ds; s += ds;
        const f = done / len, yy = lerpKeys(keys, f);
        samples.push({ x, z, h, y: yy, s, sec: secs.length, rad, hwRaw: part.w / 2, f, ds, latRaw: lerpKeys(part.lat || 0, f) });
      }
    }
    y = lerpKeys(keys, 1);
    secs.push({ ...part, s0, s1: s, i0, i1: samples.length, len, y0, y1: y });
  }
  // Blend half width and racing-line offset across boundaries.
  const smooth = (key, out, win) => {
    const n = samples.length;
    const pre = new Float64Array(n + 1);
    for (let i = 0; i < n; i++) pre[i + 1] = pre[i] + samples[i][key];
    for (let i = 0; i < n; i++) {
      const a = Math.max(0, i - win), b = Math.min(n, i + win + 1);
      samples[i][out] = (pre[b] - pre[a]) / (b - a);
    }
  };
  smooth('hwRaw', 'hw', 6);
  smooth('latRaw', 'lat', 16);
  // Racing-line points and speeds.
  let t = 0, dl = 0;
  for (let i = 0; i < samples.length; i++) {
    const p = samples[i];
    p.lx = p.x - Math.sin(p.h) * p.lat; p.lz = p.z + Math.cos(p.h) * p.lat;
    let v = 4.5;
    if (p.rad !== null) {
      const re = p.rad > 0 ? Math.max(0.7, p.rad - p.lat) : Math.max(0.7, -p.rad + p.lat);
      v = Math.min(v, Math.sqrt(3.7 * re));
    }
    const prev = i > 0 ? samples[i - 1] : null;
    const afterLift = lifts.some((l) => l.i === i);
    const slope = prev && !afterLift ? (p.y - prev.y) / p.ds : 0;
    p.slope = slope;
    if (slope > Math.tan(2 * D)) v = Math.min(v, 4.0);
    const step = prev && !afterLift ? Math.hypot(p.lx - prev.lx, p.lz - prev.lz) : p.ds;
    p.v = v; t += step / v; p.t = t;
    if (prev && !afterLift) dl += step;
    p.dl = dl;
  }
  const res = { map, samples, lifts, secs, L: s };
  res.secByName = {};
  secs.forEach((c) => { res.secByName[c.name] = c; });
  res.at = (name, f) => {
    const c = res.secByName[name];
    if (!c) throw new Error(map.slug + ': no section ' + name);
    const i = Math.min(samples.length - 1, Math.max(c.i0, Math.round(c.i0 + (c.i1 - c.i0 - 1) * f)));
    return samples[i];
  };
  res.local = (name, f, lat) => {
    const p = res.at(name, f);
    return { x: p.x - Math.sin(p.h) * lat, z: p.z + Math.cos(p.h) * lat, p };
  };
  computeTimes(res);
  computeAlts(res);
  return res;
}

function computeTimes(res) {
  const { map, samples, lifts, secs } = res;
  const drive = samples.length ? samples[samples.length - 1].t : 0;
  const liftT = lifts.reduce((a, l) => a + l.ride + l.wait, 0);
  const laps = map.laps || 1, startLoss = 2;
  res.drive = drive; res.liftT = liftT; res.total = res.L * laps;
  res.clean = drive * laps + liftT * laps + startLoss;
  res.casual = drive * laps * (4.5 / 3.75) + liftT * laps + startLoss;
  res.slow = drive * laps * (4.5 / 3.5) + liftT * laps + startLoss;
  // Time at each section on lap one of the clean run.
  let liftSoFar = 0;
  for (const c of secs) {
    if (c.kind === 'lift') {
      const before = c.i0 > 0 ? samples[c.i0 - 1].t : 0;
      c.t0 = startLoss + before + liftSoFar;
      liftSoFar += c.ride + c.wait;
      c.t1 = c.t0 + c.ride + c.wait;
    } else {
      const before = c.i0 > 0 ? samples[c.i0 - 1].t : 0;
      c.t0 = (c.i0 === 0 ? 0 : startLoss + before + liftSoFar);
      c.t1 = startLoss + samples[c.i1 - 1].t + liftSoFar;
    }
  }
  res.tAtSample = (i) => startLoss + samples[i].t + lifts.filter((l) => l.i <= i).reduce((a, l) => a + l.ride + l.wait, 0);
}

function computeAlts(res) {
  const { map, samples } = res;
  res.alts = (map.alts || []).map((a) => {
    const pts = a.pts.map(([sec, f, lat]) => (sec === 'xy' ? { x: f, z: lat, p: null } : res.local(sec, f, lat)));
    let len = 0;
    for (let i = 1; i < pts.length; i++) len += Math.hypot(pts[i].x - pts[i - 1].x, pts[i].z - pts[i - 1].z);
    const p0 = pts[0].p, p1 = pts[pts.length - 1].p;
    const iA = samples.indexOf(p0), iB = samples.indexOf(p1);
    const mainL = p1.dl - p0.dl, mainT = p1.t - p0.t;
    const pen = a.pen !== undefined ? a.pen : PEN[a.type];
    const altT = len / 4.5 + pen;
    return { ...a, pts, len, mainL, mainT, pen, savedM: mainL - len, savedS: mainT - altT, iA, iB };
  });
}

function validate(res) {
  const { map, samples, secs, lifts } = res, warn = [];
  const toDeg = (x) => Math.atan(x) / D;
  for (const c of secs) {
    if (c.kind === 'lift') {
      if (c.ride < 3) warn.push(`lift ${c.name}: ride ${c.ride}s under 3 s`);
      if (Math.abs(c.rise) / c.ride > 2.01) warn.push(`lift ${c.name}: ${(c.rise / c.ride).toFixed(2)} m/s above tested 2 m/s`);
      if (c.wait > 4) warn.push(`lift ${c.name}: wait above 4 s`);
      continue;
    }
    if (c.w < 3.5) warn.push(`${c.name}: width ${c.w} under 3.5 m`);
    for (let i = c.i0; i < c.i1; i++) {
      const p = samples[i];
      const sd = toDeg(p.slope);
      if (sd > 7.01) { warn.push(`${c.name}: climb ${sd.toFixed(1)} deg`); break; }
      if (sd < -12.01) { warn.push(`${c.name}: descent ${(-sd).toFixed(1)} deg`); break; }
      if (p.rad !== null) {
        const r = Math.abs(p.rad);
        if (p.hwRaw > r - 0.4) { warn.push(`${c.name}: half width ${p.hwRaw} too big for radius ${r.toFixed(1)}`); break; }
        if (r < 3) { warn.push(`${c.name}: radius ${r.toFixed(1)} under 3 m`); break; }
        const inner = toDeg(Math.abs(p.slope) * r / (r - p.hwRaw));
        if (p.slope > 0 && inner > 7.01) { warn.push(`${c.name}: inner edge climb ${inner.toFixed(1)} deg`); break; }
        if (p.slope < 0 && inner > 12.01) { warn.push(`${c.name}: inner edge descent ${inner.toFixed(1)} deg`); break; }
      }
    }
  }
  // Closure on lapped maps.
  if ((map.laps || 1) > 1 && !map.noClosure) {
    const a = samples[0], b = samples[samples.length - 1];
    const st = map.start || [0, 0, 0, 0];
    const gap = Math.hypot(b.x - st[0], b.z - st[1]);
    if (gap > 0.6) warn.push(`loop does not close, gap ${gap.toFixed(2)} m`);
    if (Math.abs(b.y - st[3]) > 0.05) warn.push(`loop height mismatch ${b.y}`);
  }
  // Same-level overlap.
  const stride = 8;
  outer: for (let i = 0; i < samples.length; i += stride) {
    const a = samples[i];
    for (let j = i + stride; j < samples.length; j += stride) {
      const b = samples[j];
      if (b.s - a.s < (a.hw + b.hw) * 1.8 + 1) continue;
      const adjacentLoop = (map.laps || 1) > 1 && samples[samples.length - 1].s - b.s + a.s < (a.hw + b.hw) * 1.8 + 1;
      if (adjacentLoop) continue;
      if (Math.abs(a.y - b.y) >= 2.7) continue;
      const d = Math.hypot(a.x - b.x, a.z - b.z);
      if (d < a.hw + b.hw + 0.25) {
        warn.push(`floors overlap: ${secs[a.sec].name} and ${secs[b.sec].name} at d=${d.toFixed(1)} dy=${Math.abs(a.y - b.y).toFixed(1)}`);
        break outer;
      }
    }
  }
  for (const a of res.alts) {
    if (a.w < 1.7) warn.push(`alt ${a.name}: width ${a.w}`);
    if (!a.off) {
      a.pts.forEach((pt, k) => {
        const lat = a.pts && map.alts.find((m) => m.id === a.id).pts[k][2];
        if (Math.abs(lat) > pt.p.hwRaw - a.w / 2 + 0.05) warn.push(`alt ${a.name}: point ${k} lat ${lat} outside half width ${pt.p.hwRaw}`);
      });
    }
    if (a.type !== 'route' && !(a.savedS > 0.2)) warn.push(`alt ${a.name}: net saving only ${a.savedS.toFixed(2)} s`);
    if (a.type !== 'route' && a.savedS > 4.5) warn.push(`alt ${a.name}: net saving high ${a.savedS.toFixed(2)} s`);
  }
  const tier = TIERS[map.tier];
  if (res.clean < tier.lo || res.clean > tier.hi) warn.push(`clean ${res.clean.toFixed(1)} outside ${tier.lo}-${tier.hi}`);
  if (res.slow > tier.cap) warn.push(`slow ${res.slow.toFixed(1)} above cap ${tier.cap}`);
  if (map.sig) {
    const c = res.secByName[map.sig];
    if (!c) warn.push('signature section missing: ' + map.sig);
    else {
      const laps = map.laps || 1, lapT = (res.clean - 2) / laps, mid = (c.t0 + c.t1) / 2 - 2;
      let bestFrac = null;
      for (let k = 0; k < laps; k++) {
        const frac = (2 + mid + k * lapT) / res.clean;
        if (bestFrac === null || Math.abs(frac - 0.65) < Math.abs(bestFrac - 0.65)) bestFrac = frac;
      }
      res.sigFrac = bestFrac;
    }
  }
  return warn;
}

module.exports = { D, S, T, R, LIFT, TIERS, build, validate };
