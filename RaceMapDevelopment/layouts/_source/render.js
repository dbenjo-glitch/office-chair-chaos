// SVG drawing for the map portfolio: a top-down plan and a height-along-route chart for each map.
'use strict';
const COL = {
  ink: '#1f2933', soft: '#5f6c7b', floorA: '#e9edf2', floorB: '#dbe2ea', edge: '#8795a1', line: '#1864ab',
  alt: '#d9480f', gate: '#2b8a3e', lift: '#7048e8', prop: '#6b7480', fire: '#e03131', wind: '#1c7ed6',
  grip: '#12b886', move: '#f08c00', climb: '#e8590c', descent: '#0c8599', flat: '#868e96',
};
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const f1 = (n) => (Math.round(n * 10) / 10).toString();
const W = 800, H = 600;

function txt(x, y, s, o = {}) {
  const a = [`x="${f1(x)}"`, `y="${f1(y)}"`, `font-family="Arial, Helvetica, sans-serif"`, `font-size="${o.size || 11}"`, `fill="${o.fill || COL.ink}"`];
  if (o.anchor) a.push(`text-anchor="${o.anchor}"`);
  if (o.bold) a.push('font-weight="bold"');
  if (o.halo) a.push('stroke="#ffffff" stroke-width="3" paint-order="stroke" stroke-linejoin="round"');
  if (o.rot) a.push(`transform="rotate(${o.rot} ${f1(x)} ${f1(y)})"`);
  return `<text ${a.join(' ')}>${esc(s)}</text>`;
}
const textW = (s, size) => s.length * size * 0.56;

function header(res, kind) {
  const m = res.map;
  return [
    `<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" viewBox="0 0 ${W} ${H}">`,
    `<title>${esc(m.name)} ${kind}</title>`,
    `<rect x="0" y="0" width="${W}" height="${H}" fill="#ffffff"/>`,
    txt(20, 30, m.name, { size: 20, bold: true }),
  ];
}

function statsLine(res) {
  const m = res.map, laps = m.laps || 1;
  const fmt = laps > 1 ? `${laps} laps of ${Math.round(res.L)} m` : `${Math.round(res.L)} m point to point`;
  return `${fmt}, clean run about ${Math.round(res.clean)} s`;
}

function topView(res) {
  const { map, samples, secs, lifts, alts } = res;
  const box = { x0: 20, y0: 56, x1: 596, y1: 572 };
  // Choose the orientation that gives the biggest drawing.
  const pts = [];
  samples.forEach((p, i) => { if (i % 4 === 0) { pts.push([p.x - Math.sin(p.h) * p.hw, p.z + Math.cos(p.h) * p.hw], [p.x + Math.sin(p.h) * p.hw, p.z - Math.cos(p.h) * p.hw]); } });
  const ext = (fn) => { let a = 1e9, b = -1e9, c = 1e9, d = -1e9; pts.forEach((p) => { const [u, v] = fn(p); a = Math.min(a, u); b = Math.max(b, u); c = Math.min(c, v); d = Math.max(d, v); }); return [a, b, c, d]; };
  const noRot = ([x, z]) => [x, z], rot = ([x, z]) => [z, -x];
  const bw = box.x1 - box.x0, bh = box.y1 - box.y0;
  const margin = 34;
  const scaleFor = (e) => Math.min((bw - margin * 2) / (e[1] - e[0]), (bh - margin * 2) / (e[3] - e[2]));
  const e0 = ext(noRot), e1 = ext(rot);
  const useRot = map.rotate !== undefined ? map.rotate : scaleFor(e1) > scaleFor(e0) * 1.08;
  const tf = useRot ? rot : noRot, e = useRot ? e1 : e0, sc = scaleFor(e);
  const cx = (box.x0 + box.x1) / 2 - sc * (e[0] + e[1]) / 2, cy = (box.y0 + box.y1) / 2 + sc * (e[2] + e[3]) / 2;
  const P = (x, z) => { const [u, v] = tf([x, z]); return [cx + sc * u, cy - sc * v]; };
  const pathOf = (arr, close) => 'M' + arr.map((q) => f1(q[0]) + ' ' + f1(q[1])).join('L') + (close ? 'Z' : '');
  const out = header(res, 'top-down layout');
  out.push(txt(20, 48, statsLine(res) + (lifts.length ? `, ${lifts.length} lift${lifts.length > 1 ? 's' : ''}` : ''), { size: 12, fill: COL.soft }));

  // Floors.
  secs.forEach((c, k) => {
    if (c.kind === 'lift') return;
    const L = [], Rr = [];
    const afterLiftSec = k > 0 && secs[k - 1].kind === 'lift';
    const a = afterLiftSec ? c.i0 : Math.max(0, c.i0 - 1);
    for (let i = a; i < c.i1; i += 2) {
      const p = samples[i];
      L.push(P(p.x - Math.sin(p.h) * p.hw, p.z + Math.cos(p.h) * p.hw));
      Rr.push(P(p.x + Math.sin(p.h) * p.hw, p.z - Math.cos(p.h) * p.hw));
    }
    const p = samples[c.i1 - 1];
    L.push(P(p.x - Math.sin(p.h) * p.hw, p.z + Math.cos(p.h) * p.hw));
    Rr.push(P(p.x + Math.sin(p.h) * p.hw, p.z - Math.cos(p.h) * p.hw));
    out.push(`<path d="${pathOf(L.concat(Rr.reverse()), true)}" fill="${k % 2 ? COL.floorB : COL.floorA}" stroke="${COL.edge}" stroke-width="1"/>`);
  });
  const quad = (sec, f0, f1, la, lb) => {
    const n = 14, A = [], B = [];
    for (let i = 0; i <= n; i++) {
      const f = f0 + (f1 - f0) * i / n;
      const q = res.local(sec, f, la), r = res.local(sec, f, lb);
      A.push(P(q.x, q.z)); B.push(P(r.x, r.z));
    }
    return A.concat(B.reverse());
  };
  (map.props || []).forEach(([sec, f0, f1, la, lb]) => {
    const poly = sec === 'xy' ? [P(f0, f1), P(la, f1), P(la, lb), P(f0, lb)] : quad(sec, f0, f1, la, lb);
    out.push(`<path d="${pathOf(poly, true)}" fill="${COL.prop}" stroke="#3e4650" stroke-width="0.6"/>`);
  });
  (map.zones || []).forEach((z) => {
    const c = { fire: COL.fire, wind: COL.wind, grip: COL.grip, move: COL.move }[z.kind];
    out.push(`<path d="${pathOf(quad(z.sec, z.f0, z.f1, z.la, z.lb), true)}" fill="${c}" fill-opacity="0.38" stroke="${c}" stroke-width="1"/>`);
  });
  // Alternate routes.
  alts.forEach((a) => {
    const q = a.pts.map((p) => P(p.x, p.z));
    out.push(`<path d="${pathOf(q)}" fill="none" stroke="${COL.alt}" stroke-width="2.4" stroke-dasharray="6 4" stroke-linecap="round" stroke-linejoin="round"/>`);
  });
  // Racing line by run, split at lifts.
  const breaks = [0, ...lifts.map((l) => l.i), samples.length];
  for (let b = 0; b + 1 < breaks.length; b++) {
    const arr = [];
    for (let i = breaks[b]; i < breaks[b + 1]; i += 2) arr.push(P(samples[i].lx, samples[i].lz));
    if (arr.length > 1) out.push(`<path d="${pathOf(arr)}" fill="none" stroke="${COL.line}" stroke-width="2.6" stroke-linejoin="round"/>`);
  }
  // Direction arrows.
  const arrowEvery = Math.max(26, res.L / 9);
  for (let d = arrowEvery * 0.6; d < res.L - 6; d += arrowEvery) {
    const i = samples.findIndex((p) => p.s >= d);
    if (i < 1) continue;
    const p = samples[i], [ax, ay] = P(p.lx, p.lz), n = samples[Math.min(samples.length - 1, i + 3)];
    const [bx, by] = P(n.lx, n.lz);
    const ang = Math.atan2(by - ay, bx - ax) * 180 / Math.PI;
    out.push(`<path d="M6 0L-5 -4.5L-5 4.5Z" fill="${COL.line}" transform="translate(${f1(ax)} ${f1(ay)}) rotate(${f1(ang)})"/>`);
  }
  // Gates.
  const gates = (map.gates || []).map(([sec, f]) => res.at(sec, f)).sort((a, b) => a.s - b.s);
  gates.forEach((p, i) => {
    const [ax, ay] = P(p.x - Math.sin(p.h) * p.hw, p.z + Math.cos(p.h) * p.hw);
    const [bx, by] = P(p.x + Math.sin(p.h) * p.hw, p.z - Math.cos(p.h) * p.hw);
    out.push(`<line x1="${f1(ax)}" y1="${f1(ay)}" x2="${f1(bx)}" y2="${f1(by)}" stroke="${COL.gate}" stroke-width="2.4"/>`);
    out.push(`<circle cx="${f1(ax)}" cy="${f1(ay)}" r="7" fill="${COL.gate}"/>`);
    out.push(txt(ax, ay + 3.5, i + 1, { size: 9, bold: true, fill: '#ffffff', anchor: 'middle' }));
  });
  // Label placement obstacles.
  const obstacles = [];
  samples.forEach((p, i) => { if (i % 6 === 0) { const [ax, ay] = P(p.x, p.z); obstacles.push({ cx: ax, cy: ay, r: p.hw * sc + 2 }); } });
  (map.props || []).forEach(() => {});
  const placed = [];
  const hitBox = (b) => {
    if (b.x0 < 6 || b.x1 > box.x1 + 9 || b.y0 < 54 || b.y1 > H - 8) return 1000;
    let bad = 0;
    placed.forEach((o) => { if (b.x0 < o.x1 && b.x1 > o.x0 && b.y0 < o.y1 && b.y1 > o.y0) bad += 200; });
    obstacles.forEach((o) => {
      const dx = Math.max(b.x0 - o.cx, 0, o.cx - b.x1), dy = Math.max(b.y0 - o.cy, 0, o.cy - b.y1);
      if (dx * dx + dy * dy < o.r * o.r) bad += 12;
    });
    return bad;
  };
  const placeLabel = (s, anchorPts, size, col, bold) => {
    const w = textW(s, size), h = size + 3;
    let best = null;
    for (const [pt, nx, ny, base] of anchorPts) {
      for (const dist of [0, 10, 22, 36, 54, 76, 100, 130]) {
        for (const sign of [1, -1]) {
          const px = pt[0] + sign * nx * (base + dist + 6), py = pt[1] + sign * ny * (base + dist + 6);
          const cxx = px + sign * nx * w / 2, cyy = py + sign * ny * h / 2;
          const b = { x0: cxx - w / 2, x1: cxx + w / 2, y0: cyy - h / 2, y1: cyy + h / 2 };
          const score = hitBox(b) + dist * 0.25;
          if (!best || score < best.score) best = { score, b, cxx, cyy, pt, base, dist };
        }
      }
    }
    placed.push(best.b);
    if (best.dist >= 22) {
      const ex = Math.max(best.b.x0, Math.min(best.pt[0], best.b.x1)), ey = Math.max(best.b.y0, Math.min(best.pt[1], best.b.y1));
      out.push(`<line x1="${f1(ex)}" y1="${f1(ey)}" x2="${f1(best.pt[0])}" y2="${f1(best.pt[1])}" stroke="${col}" stroke-width="0.7" stroke-opacity="0.7"/>`);
    }
    out.push(txt(best.cxx, best.cyy + size * 0.36, s, { size, fill: col, anchor: 'middle', halo: true, bold }));
  };
  // Hazard ids drawn in the zones.
  (map.zones || []).forEach((z) => {
    if (!z.id) return;
    const q = res.local(z.sec, (z.f0 + z.f1) / 2, (z.la + z.lb) / 2), [ax, ay] = P(q.x, q.z);
    out.push(txt(ax, ay + 3.5, z.id, { size: 10, bold: true, anchor: 'middle', halo: true }));
    placed.push({ x0: ax - 9, x1: ax + 9, y0: ay - 7, y1: ay + 7 });
  });
  // Start and finish.
  const first = samples[0], last = samples[samples.length - 1], laps = map.laps || 1;
  const flag = (p, label, fill) => {
    const [ax, ay] = P(p.x - Math.sin(p.h) * p.hw, p.z + Math.cos(p.h) * p.hw);
    const [bx, by] = P(p.x + Math.sin(p.h) * p.hw, p.z - Math.cos(p.h) * p.hw);
    out.push(`<line x1="${f1(ax)}" y1="${f1(ay)}" x2="${f1(bx)}" y2="${f1(by)}" stroke="${COL.ink}" stroke-width="4" stroke-dasharray="4 3"/>`);
    const r = label.length > 1 ? 13 : 9;
    out.push(`<circle cx="${f1(bx)}" cy="${f1(by)}" r="${r}" fill="${fill}" stroke="#ffffff" stroke-width="1.5"/>`);
    out.push(txt(bx, by + 4, label, { size: 10, bold: true, fill: '#ffffff', anchor: 'middle' }));
    placed.push({ x0: bx - r, x1: bx + r, y0: by - r, y1: by + r });
  };
  if (laps > 1) flag(first, 'S/F', COL.ink);
  else { flag(first, 'S', COL.gate); flag(last, 'F', COL.ink); }
  // Lifts.
  lifts.forEach((l) => {
    const [ax, ay] = P(l.x0, l.z0), [bx, by] = P(l.x1, l.z1);
    if (l.to) out.push(`<path d="M${f1(ax)} ${f1(ay)}L${f1(bx)} ${f1(by)}" stroke="${COL.lift}" stroke-width="1.6" stroke-dasharray="3 4" fill="none"/>`);
    [[ax, ay], [bx, by]].slice(0, l.to ? 2 : 1).forEach(([qx, qy]) => {
      out.push(`<rect x="${f1(qx - 8)}" y="${f1(qy - 8)}" width="16" height="16" fill="${COL.lift}" stroke="#ffffff" stroke-width="1.2"/>`);
      out.push(txt(qx, qy + 4, 'E', { size: 11, bold: true, fill: '#ffffff', anchor: 'middle' }));
      placed.push({ x0: qx - 9, x1: qx + 9, y0: qy - 9, y1: qy + 9 });
    });
  });
  // Room labels, then alternate-route labels.
  const anchorsFor = (i0, i1) => [0.5, 0.33, 0.67, 0.2, 0.8].map((fr) => {
    const i = Math.round(i0 + (i1 - 1 - i0) * fr), p = samples[i];
    const [ax, ay] = P(p.x, p.z), [lx, ly] = P(p.x - Math.sin(p.h), p.z + Math.cos(p.h));
    const nx = lx - ax, ny = ly - ay, nl = Math.hypot(nx, ny) || 1;
    return [[ax, ay], nx / nl, ny / nl, p.hw * sc];
  });
  secs.forEach((c) => {
    if (c.kind === 'lift') {
      const lab = `${c.lab || c.name} (+${f1(c.rise)} m, ${f1(c.ride)} s)`;
      const qx = P(c.x0 === undefined ? 0 : 0, 0);
      const l = lifts.find((v) => v.name === c.name), [ax, ay] = P(l.x0, l.z0);
      placeLabel(lab, [[[ax, ay], 0, 1, 10], [[ax, ay], 1, 0, 10], [[ax, ay], 0.7, 0.7, 10], [[ax, ay], -0.7, 0.7, 10]], 10.5, COL.lift, true);
      return;
    }
    placeLabel(c.lab || c.name, anchorsFor(c.i0, c.i1), 11, COL.ink, true);
  });
  alts.forEach((a) => {
    const mid = Math.floor(a.pts.length / 2);
    const u = a.pts[mid - (a.pts.length % 2 ? 0 : 1)], v = a.pts[mid];
    const [ax, ay] = P((u.x + v.x) / 2, (u.z + v.z) / 2);
    placeLabel(`${a.id} ${a.name} (${f1(a.w)} m)`, [[[ax, ay], 0, 1, 8], [[ax, ay], 1, 0, 8], [[ax, ay], 0.7, 0.7, 8], [[ax, ay], -0.7, 0.7, 8]], 10, COL.alt, false);
  });
  // Scale bar.
  const unit = sc * 20 > 110 ? 10 : 20;
  out.push(`<line x1="28" y1="582" x2="${f1(28 + sc * unit)}" y2="582" stroke="${COL.ink}" stroke-width="2"/>`);
  out.push(txt(28, 595, `${unit} m`, { size: 10, fill: COL.soft }));
  // Legend.
  out.push(`<rect x="608" y="56" width="178" height="${map.exploded || lifts.length ? 524 : 524}" fill="#f8f9fb" stroke="#ced4da"/>`);
  let y = 76;
  out.push(txt(618, y, 'Legend', { size: 13, bold: true }));
  y += 18;
  const leg = (draw, label) => { out.push(draw(y)); out.push(txt(650, y + 4, label, { size: 11 })); y += 19; };
  leg((v) => `<line x1="618" y1="${v}" x2="644" y2="${v}" stroke="${COL.line}" stroke-width="2.6"/>`, 'Racing line');
  leg((v) => `<line x1="618" y1="${v}" x2="644" y2="${v}" stroke="${COL.alt}" stroke-width="2.4" stroke-dasharray="6 4"/>`, 'Alternate route');
  leg((v) => `<g><line x1="622" y1="${v - 8}" x2="622" y2="${v + 8}" stroke="${COL.gate}" stroke-width="2.4"/><circle cx="634" cy="${v}" r="7" fill="${COL.gate}"/>${txt(634, v + 3.5, '#', { size: 9, bold: true, fill: '#fff', anchor: 'middle' })}</g>`, 'Checkpoint gate');
  leg((v) => `<g><circle cx="628" cy="${v}" r="8" fill="${COL.gate}"/>${txt(628, v + 3.5, 'S', { size: 9, bold: true, fill: '#fff', anchor: 'middle' })}</g>`, laps > 1 ? 'Start and finish' : 'Start');
  if (laps === 1) leg((v) => `<g><circle cx="628" cy="${v}" r="8" fill="${COL.ink}"/>${txt(628, v + 3.5, 'F', { size: 9, bold: true, fill: '#fff', anchor: 'middle' })}</g>`, 'Finish');
  if (lifts.length) leg((v) => `<g><rect x="620" y="${v - 8}" width="16" height="16" fill="${COL.lift}"/>${txt(628, v + 4, 'E', { size: 11, bold: true, fill: '#fff', anchor: 'middle' })}</g>`, 'Elevator');
  const kinds = new Set((map.zones || []).map((z) => z.kind));
  const lz = (k, c, label) => { if (kinds.has(k)) leg((v) => `<rect x="618" y="${v - 7}" width="26" height="14" fill="${c}" fill-opacity="0.38" stroke="${c}"/>`, label); };
  lz('fire', COL.fire, 'Fire hazard');
  lz('wind', COL.wind, 'Wind');
  lz('grip', COL.grip, 'Low grip');
  lz('move', COL.move, 'Moving hazard');
  if ((map.props || []).length) leg((v) => `<rect x="618" y="${v - 7}" width="26" height="14" fill="${COL.prop}"/>`, 'Furniture, island');
  leg((v) => `<rect x="618" y="${v - 7}" width="26" height="14" fill="${COL.floorA}" stroke="${COL.edge}"/>`, 'Drivable floor');
  y += 8;
  out.push(`<line x1="618" y1="${y - 8}" x2="776" y2="${y - 8}" stroke="#ced4da"/>`);
  const para = (s, opt = {}) => {
    const words = s.split(' '); let line = '';
    words.forEach((word) => {
      if ((line + ' ' + word).trim().length > 28) { out.push(txt(618, y + 4, line.trim(), { size: 11, fill: opt.fill || COL.soft })); y += 14; line = word; } else line += ' ' + word;
    });
    if (line.trim()) { out.push(txt(618, y + 4, line.trim(), { size: 11, fill: opt.fill || COL.soft })); y += 14; }
    y += 4;
  };
  para(`Tier: ${{ sprint: 'Sprint', standard: 'Standard', spectacle: 'Spectacle' }[map.tier]}`, { fill: COL.ink });
  para(`Track: ${Math.round(res.total)} m${laps > 1 ? ` (${laps} x ${Math.round(res.L)} m)` : ''}`, { fill: COL.ink });
  para(`Clean run: ${Math.round(res.clean)} s`, { fill: COL.ink });
  para(`Casual run: ${Math.round(res.casual)} s`, { fill: COL.ink });
  if (lifts.length) para(`Lift time: ${Math.round(res.liftT * laps)} s in all`, { fill: COL.ink });
  if (laps > 1) para('Drawing shows one lap.');
  if (lifts.some((l) => l.to)) para('Floors are drawn side by side so nothing hides. In the game they stack, joined by the lifts.');
  if (map.planNote) para(map.planNote);
  out.push('</svg>');
  return out.join('\n');
}

function elevationView(res) {
  const { map, samples, secs, lifts } = res;
  const out = header(res, 'height along the route');
  const laps = map.laps || 1;
  out.push(txt(20, 48, `Floor height along the route${laps > 1 ? ' (one lap, all laps match)' : ''}. ${statsLine(res)}.`, { size: 12, fill: COL.soft }));
  const box = { x0: 70, x1: 770, y0: 92, y1: 340 };
  let yMin = Math.min(0, ...samples.map((p) => p.y)), yMax = Math.max(...samples.map((p) => p.y), ...lifts.map((l) => l.y1));
  const flatMap = yMax - yMin < 0.2;
  if (flatMap) { yMin = -1; yMax = 3; }
  const pad = Math.max(1, (yMax - yMin) * 0.14);
  const ya = flatMap ? yMin : Math.floor(yMin - (yMin < 0 ? 0.5 : 0)), yb = Math.ceil(yMax + pad);
  const X = (s) => box.x0 + (s / res.L) * (box.x1 - box.x0);
  const Y = (v) => box.y1 - ((v - ya) / (yb - ya)) * (box.y1 - box.y0);
  // Grid.
  const stepY = yb - ya <= 4 ? 1 : yb - ya <= 10 ? 2 : yb - ya <= 22 ? 4 : 5;
  const firstTick = Math.ceil(ya / stepY) * stepY;
  for (let v = firstTick; v <= yb; v += stepY) {
    out.push(`<line x1="${box.x0}" y1="${f1(Y(v))}" x2="${box.x1}" y2="${f1(Y(v))}" stroke="#e3e7ec"/>`);
    out.push(txt(box.x0 - 8, Y(v) + 4, v, { size: 11, anchor: 'end', fill: COL.soft }));
  }
  out.push(txt(18, (box.y0 + box.y1) / 2, 'Floor height (m)', { size: 12, fill: COL.soft, rot: -90, anchor: 'middle' }));
  out.push(`<line x1="${box.x0}" y1="${box.y1}" x2="${box.x1}" y2="${box.y1}" stroke="${COL.edge}"/>`);
  out.push(`<line x1="${box.x0}" y1="${box.y0}" x2="${box.x0}" y2="${box.y1}" stroke="${COL.edge}"/>`);
  // Section bands and labels.
  secs.forEach((c, k) => {
    if (c.kind === 'lift') return;
    if (k % 2) out.push(`<rect x="${f1(X(c.s0))}" y="${box.y0}" width="${f1(X(c.s1) - X(c.s0))}" height="${box.y1 - box.y0}" fill="#f5f7fa"/>`);
  });
  for (let v = firstTick; v <= yb; v += stepY) out.push(`<line x1="${box.x0}" y1="${f1(Y(v))}" x2="${box.x1}" y2="${f1(Y(v))}" stroke="#e3e7ec"/>`);
  secs.forEach((c) => {
    if (c.kind === 'lift') return;
    const mid = X((c.s0 + c.s1) / 2);
    out.push(`<line x1="${f1(X(c.s0))}" y1="${box.y1}" x2="${f1(X(c.s0))}" y2="${box.y1 + 6}" stroke="${COL.edge}"/>`);
    out.push(txt(mid, box.y1 + 20, c.lab || c.name, { size: 10.5, anchor: 'end', rot: -38 }));
  });
  // Smoothed profile drawn in slope colours, split at lifts.
  const breaks = [0, ...lifts.map((l) => l.i), samples.length];
  for (let b = 0; b + 1 < breaks.length; b++) {
    const a = breaks[b], z = breaks[b + 1];
    if (z <= a) continue;
    const ys = [];
    const win = 8;
    for (let i = a; i < z; i++) {
      const lo = Math.max(a, i - win), hi = Math.min(z - 1, i + win);
      let t = 0; for (let j = lo; j <= hi; j++) t += samples[j].y;
      ys.push(t / (hi - lo + 1));
    }
    const area = [`M${f1(X(samples[a].s))} ${box.y1}`];
    for (let i = 0; i < ys.length; i += 2) area.push(`L${f1(X(samples[a + i].s))} ${f1(Y(ys[i]))}`);
    area.push(`L${f1(X(samples[z - 1].s))} ${f1(Y(ys[ys.length - 1]))}L${f1(X(samples[z - 1].s))} ${box.y1}Z`);
    out.push(`<path d="${area.join('')}" fill="#dee7f0" fill-opacity="0.75"/>`);
    let run = [], cur = null;
    const flush = () => {
      if (run.length > 1) out.push(`<polyline points="${run.map((r) => f1(r[0]) + ',' + f1(r[1])).join(' ')}" fill="none" stroke="${cur}" stroke-width="3.2" stroke-linejoin="round" stroke-linecap="round"/>`);
    };
    for (let i = 0; i < ys.length; i++) {
      const p = samples[a + i], sl = i ? (ys[i] - ys[i - 1]) / p.ds : 0;
      const c = sl > 0.008 ? COL.climb : sl < -0.008 ? COL.descent : COL.flat;
      if (c !== cur) { if (cur) { flush(); run = run.slice(-1); } cur = c; }
      run.push([X(p.s), Y(ys[i])]);
    }
    flush();
  }
  // Slope call-outs from section data.
  const taken = [];
  lifts.forEach((l) => {
    taken.push([X(l.s) + (X(l.s) < box.x1 - 130 ? 60 : -60), Y((l.y0 + l.y1) / 2)]);
    taken.push([X(l.s) + (X(l.s) < box.x1 - 130 ? 60 : -60), Y((l.y0 + l.y1) / 2) + 14]);
  });
  secs.forEach((c) => {
    if (c.kind === 'lift') return;
    const keys = c.yp || [[0, c.y0], [1, c.y1]];
    for (let i = 1; i < keys.length; i++) {
      const dy = keys[i][1] - keys[i - 1][1], dl = (keys[i][0] - keys[i - 1][0]) * c.len;
      if (Math.abs(dy) < 0.1) continue;
      if (c.yp && i !== 2 && keys.length > 4) continue;
      const deg = Math.atan(Math.abs(dy) / dl) * 180 / Math.PI;
      const sMid = c.s0 + (keys[i][0] + keys[i - 1][0]) / 2 * c.len, yMid = (keys[i][1] + keys[i - 1][1]) / 2;
      const px = X(sMid), wText = 72;
      const gatesPx = (map.gates || []).map(([sec, f]) => res.at(sec, f)).map((g) => [X(g.s), Y(g.y) - 16]);
      const clear = (cy) => !taken.some((q) => Math.abs(q[0] - px) < wText && Math.abs(q[1] - cy) < 15)
        && !gatesPx.some((g) => Math.abs(g[0] - px) < wText / 2 + 9 && Math.abs(g[1] - cy) < 15);
      const candidates = [-14, -30, -46, -62, 18, 34];
      let cy = Y(yMid) + candidates[0];
      for (const off of candidates) { if (clear(Y(yMid) + off) && Y(yMid) + off > box.y0 + 6 && Y(yMid) + off < box.y1 - 4) { cy = Y(yMid) + off; break; } }
      taken.push([px, cy]);
      out.push(txt(px, cy, `${dy > 0 ? 'up' : 'down'} ${deg.toFixed(1)} deg`, { size: 10.5, bold: true, anchor: 'middle', fill: dy > 0 ? COL.climb : COL.descent, halo: true }));
    }
  });
  // Lifts.
  lifts.forEach((l) => {
    const px = X(l.s), y0 = Y(l.y0), y1 = Y(l.y1);
    out.push(`<line x1="${f1(px)}" y1="${f1(y0)}" x2="${f1(px)}" y2="${f1(y1 + 8)}" stroke="${COL.lift}" stroke-width="4"/>`);
    out.push(`<path d="M${f1(px)} ${f1(y1)}L${f1(px - 7)} ${f1(y1 + 11)}L${f1(px + 7)} ${f1(y1 + 11)}Z" fill="${COL.lift}"/>`);
    const right = px < box.x1 - 130;
    out.push(txt(px + (right ? 10 : -10), (y0 + y1) / 2, `Lift +${f1(l.rise)} m`, { size: 11, bold: true, anchor: right ? 'start' : 'end', fill: COL.lift, halo: true }));
    out.push(txt(px + (right ? 10 : -10), (y0 + y1) / 2 + 14, `${f1(l.ride)} s ride, ${f1(l.wait)} s avg wait`, { size: 10.5, anchor: right ? 'start' : 'end', fill: COL.lift, halo: true }));
  });
  (map.altLifts || []).forEach((a) => {
    const c0 = res.at(a.from[0], a.from[1]), c1 = res.at(a.to[0], a.to[1]);
    out.push(`<path d="M${f1(X(c0.s))} ${f1(Y(c0.y))}L${f1(X(c1.s))} ${f1(Y(c1.y))}" fill="none" stroke="${COL.lift}" stroke-width="2" stroke-dasharray="6 4"/>`);
    out.push(txt((X(c0.s) + X(c1.s)) / 2, (Y(c0.y) + Y(c1.y)) / 2 + 18, a.label, { size: 10.5, anchor: 'middle', fill: COL.lift, halo: true }));
  });
  // Gates on the profile.
  const gates = (map.gates || []).map(([sec, f]) => res.at(sec, f)).sort((a, b) => a.s - b.s);
  gates.forEach((p, i) => {
    const px = X(p.s), py = Y(p.y) - 16;
    out.push(`<circle cx="${f1(px)}" cy="${f1(py)}" r="7" fill="${COL.gate}"/>`);
    out.push(txt(px, py + 3.5, i + 1, { size: 9, bold: true, fill: '#ffffff', anchor: 'middle' }));
  });
  if (flatMap) out.push(txt((box.x0 + box.x1) / 2, Y(1.4), 'Flat all the way: every metre of this map is at floor height 0.', { size: 13, anchor: 'middle', fill: COL.soft }));
  // Distance and time axis.
  const dStep = res.L > 300 ? 50 : res.L > 120 ? 25 : 20;
  for (let d = 0; d <= res.L + 0.1; d += dStep) {
    out.push(txt(X(d), box.y1 + 112, d, { size: 10.5, anchor: 'middle', fill: COL.soft }));
    out.push(`<line x1="${f1(X(d))}" y1="${box.y1 + 98}" x2="${f1(X(d))}" y2="${box.y1 + 103}" stroke="${COL.edge}"/>`);
  }
  out.push(txt((box.x0 + box.x1) / 2, box.y1 + 128, 'Distance along the route (m)', { size: 12, fill: COL.soft, anchor: 'middle' }));
  // Legend strip.
  const ly = 502;
  out.push(`<rect x="20" y="${ly - 16}" width="760" height="84" fill="#f8f9fb" stroke="#ced4da"/>`);
  out.push(txt(32, ly + 2, 'Legend', { size: 13, bold: true }));
  const items = [
    [`<line x1="X0" y1="Y0" x2="X1" y2="Y0" stroke="${COL.flat}" stroke-width="3.2"/>`, 'Flat floor'],
    [`<line x1="X0" y1="Y0" x2="X1" y2="Y0" stroke="${COL.climb}" stroke-width="3.2"/>`, 'Climb (7 deg limit)'],
    [`<line x1="X0" y1="Y0" x2="X1" y2="Y0" stroke="${COL.descent}" stroke-width="3.2"/>`, 'Descent (12 deg limit)'],
    [`<line x1="X0" y1="Y0" x2="X1" y2="Y0" stroke="${COL.lift}" stroke-width="4"/>`, 'Elevator'],
  ];
  items.forEach(([d, label], i) => {
    const x0 = 100 + i * 170;
    out.push(d.replace(/X0/g, x0).replace(/X1/g, x0 + 26).replace(/Y0/g, ly - 2));
    out.push(txt(x0 + 32, ly + 2, label, { size: 11 }));
  });
  out.push(`<circle cx="107" cy="${ly + 22}" r="7" fill="${COL.gate}"/>`);
  out.push(txt(107, ly + 25.5, '#', { size: 9, bold: true, fill: '#fff', anchor: 'middle' }));
  out.push(txt(120, ly + 26, 'Checkpoint gate', { size: 11 }));
  const notes = [
    `Highest floor ${f1(Math.max(...samples.map((p) => p.y), ...lifts.map((l) => l.y1)))} m. ` + (lifts.length ? `${lifts.length} lift${lifts.length > 1 ? 's' : ''}, ${Math.round(res.liftT)} s per ${laps > 1 ? 'lap' : 'race'}.` : 'No lifts.'),
    map.elevNote || 'All slope changes are rounded at radius 6 m or more, drawn here as gentle curves.',
  ];
  out.push(txt(270, ly + 26, notes[0], { size: 11, fill: COL.soft }));
  out.push(txt(32, ly + 50, notes[1], { size: 11, fill: COL.soft }));
  out.push('</svg>');
  return out.join('\n');
}

module.exports = { topView, elevationView };
