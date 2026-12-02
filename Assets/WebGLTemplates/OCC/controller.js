/*
 * Office Chair Chaos - phone controller (window.OCCController).
 *
 * Opened as <game page>#join=CODE. The phone never downloads the game: it connects to the host screen over
 * PeerJS (see party-host.js for the host side and the message contract) and only sends input.
 *
 * Screens: join (name) -> connecting -> lobby (rider picker + READY) -> pad (countdown / playing) -> results.
 * The host drives the phase with {"t":"state",...} messages; the phone keeps no game logic of its own.
 *
 * Input message, sent at 20 Hz while racing (and right away on any button change), 2 Hz keep-alive otherwise:
 *   {"t":"in","s":steer -1..1,"p":push 0/1,"b":brake 0/1,"l":lean -1..1,"br":brace count,"rc":reset count,"it":item count}
 * Tap buttons are COUNTERS so a late or repeated packet can never lose or double a press.
 *
 * Plain ES5, no frameworks. Keep this file free of triple braces and lines starting with "#"
 * (Unity's template preprocessor scans template files).
 */
(function () {
  'use strict';

  var VERSION = 1;
  var SEND_MS = 50;           // 20 Hz while racing
  var KEEPALIVE_MS = 500;     // otherwise (host drops a phone after 6 s of silence)
  var HOST_SILENCE_MS = 9000; // host sends a heartbeat every 2 s; this long without anything -> reconnect
  var CONNECT_TIMEOUT_MS = 12000;
  var GONE_LIMIT = 6;         // "room not found" this many times in a row after being in it (~20 s) -> the party ended
  var PARTY_OVER_MSG = 'The party ended. Enter the new code from the big screen.';

  // ---------------------------------------------------------------- storage (all optional: private mode may throw)
  function lsGet(k) { try { return window.localStorage.getItem(k); } catch (e) { return null; } }
  function lsSet(k, v) { try { window.localStorage.setItem(k, v); } catch (e) {} }
  function ssGet(k) { try { return window.sessionStorage.getItem(k); } catch (e) { return null; } }
  function ssSet(k, v) { try { window.sessionStorage.setItem(k, v); } catch (e) {} }
  function ssDel(k) { try { window.sessionStorage.removeItem(k); } catch (e) {} }

  function cleanName(v) {
    var s = String(v || '').replace(/[^A-Za-z0-9 _.!?'-]/g, '').replace(/\s+/g, ' ');
    return s.replace(/^\s+/, '').slice(0, 12);
  }
  function cleanLabel(v, max) { return String(v || '').replace(/[^ -~]/g, '').slice(0, max); } // printable ASCII
  function cleanCode(v) { return String(v || '').toUpperCase().replace(/[^A-Z]/g, '').slice(0, 4); }
  function makePid() {
    var chars = 'abcdefghijklmnopqrstuvwxyz0123456789', out = '';
    var buf = null;
    try { buf = new Uint32Array(16); window.crypto.getRandomValues(buf); } catch (e) { buf = null; }
    for (var i = 0; i < 16; i++) out += chars.charAt((buf ? buf[i] : Math.floor(Math.random() * 1e9)) % chars.length);
    return out;
  }
  function validColor(c) { return typeof c === 'string' && /^#[0-9A-Fa-f]{6}$/.test(c) ? c : '#FFC71A'; }
  function now() { return Date.now(); }

  function vibrate(ms) { try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) {} }

  // ---------------------------------------------------------------- state
  var root = null;
  var S = {
    code: '',
    name: '',
    char: '',
    pid: '',
    peer: null,
    conn: null,
    connected: false,     // data channel open
    welcomed: false,      // host accepted us (welcome received)
    everWelcomed: false,  // we were in the room at some point (drops then auto-reconnect)
    id: 0,
    color: '#FFC71A',
    roster: [],
    phase: 'lobby',
    mode: '',
    msg: '',
    item: 'none',
    ejected: 0,
    ready: false,
    full: false,
    leaving: false,
    retryTimer: 0,
    retries: 0,
    goneCount: 0,         // consecutive "room not found" after we were in the room
    lastHost: 0,
    lastSend: 0,
    joinError: '',
    screen: ''
  };
  var IN = { s: 0, p: 0, b: 0, ll: 0, lr: 0, br: 0, rc: 0, it: 0 };
  var lastSentKey = '';

  // ---------------------------------------------------------------- DOM helpers
  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined && text !== null) e.textContent = text;
    return e;
  }
  function clear(node) { while (node.firstChild) node.removeChild(node.firstChild); }

  var UI = {}; // references to live elements of the current screen

  function setPlayerColor(c) { if (root) root.style.setProperty('--occ-player', c); }

  // ---------------------------------------------------------------- screens
  function renderJoin() {
    S.screen = 'join';
    clear(root);
    UI = {};
    var scr = el('div', 'occ-scr occ-scr-center occ-scr-scroll');
    var form = el('div', 'occ-form');
    form.appendChild(el('div', 'occ-ctl-title', 'JOIN THE PARTY'));
    form.appendChild(el('div', 'occ-ctl-sub', 'Room code'));
    var code = el('input', 'occ-field');
    code.type = 'text'; code.maxLength = 4; code.value = S.code;
    code.setAttribute('autocapitalize', 'characters'); code.setAttribute('autocomplete', 'off');
    code.setAttribute('autocorrect', 'off'); code.setAttribute('spellcheck', 'false');
    code.style.textAlign = 'center'; code.style.letterSpacing = '0.3em'; code.style.fontSize = '30px';
    code.addEventListener('input', function () { var c = cleanCode(code.value); if (c !== code.value) code.value = c; });
    form.appendChild(code);

    var lbl = el('div', 'occ-field-label', 'YOUR NAME');
    form.appendChild(lbl);
    var name = el('input', 'occ-field');
    name.type = 'text'; name.maxLength = 12; name.value = S.name; name.placeholder = 'Name';
    name.setAttribute('autocomplete', 'nickname'); name.setAttribute('autocorrect', 'off'); name.setAttribute('spellcheck', 'false');
    name.addEventListener('input', function () { var n = cleanName(name.value); if (n !== name.value) name.value = n; });
    form.appendChild(name);

    var go = el('button', 'occ-btn occ-btn-yellow occ-btn-wide', 'JOIN');
    go.type = 'button';
    form.appendChild(go);
    var err = el('div', 'occ-err', S.joinError || '');
    form.appendChild(err);
    scr.appendChild(form);
    root.appendChild(scr);

    function submit() {
      var c = cleanCode(code.value);
      var n = cleanName(name.value).replace(/\s+$/, '');
      if (c.length !== 4) { err.textContent = 'The room code is 4 letters.'; return; }
      if (!n) { err.textContent = 'Type a name first.'; name.focus(); return; }
      S.code = c; S.name = n; S.joinError = '';
      lsSet('occ.name', n);
      try { if (location.hash !== '#join=' + c) history.replaceState(null, '', location.pathname + location.search + '#join=' + c); } catch (e) {}
      code.blur(); name.blur();
      tryFullscreen();
      begin();
    }
    go.addEventListener('click', submit);
    name.addEventListener('keydown', function (e) { if (e.key === 'Enter') submit(); });
    code.addEventListener('keydown', function (e) { if (e.key === 'Enter') name.focus(); });
    if (!S.name) setTimeout(function () { try { name.focus(); } catch (e) {} }, 300);
  }

  function renderConnecting(text) {
    if (S.screen === 'connecting' && UI.connText) { UI.connText.textContent = text; return; }
    S.screen = 'connecting';
    clear(root);
    UI = {};
    var scr = el('div', 'occ-scr occ-scr-center');
    scr.appendChild(el('div', 'occ-spinner'));
    scr.appendChild(el('div', 'occ-ctl-sub', 'ROOM'));
    scr.appendChild(el('div', 'occ-ctl-code', S.code));
    UI.connText = el('div', 'occ-ctl-sub', text);
    scr.appendChild(UI.connText);
    var cancel = el('button', 'occ-btn occ-btn-ghost', 'CANCEL');
    cancel.type = 'button';
    cancel.style.marginTop = '22px';
    cancel.addEventListener('click', function () { leave(''); });
    scr.appendChild(cancel);
    root.appendChild(scr);
    addOverlays();
  }

  function renderLobby() {
    S.screen = 'lobby';
    clear(root);
    UI = {};
    var scr = el('div', 'occ-scr');

    var head = el('div', 'occ-lobby-head');
    head.appendChild(el('div', 'occ-dot'));
    UI.lobbyName = el('div', 'occ-lobby-name', S.name);
    head.appendChild(UI.lobbyName);
    head.appendChild(el('div', 'occ-lobby-room', 'ROOM ' + S.code));
    var rename = el('button', 'occ-btn occ-btn-ghost occ-small-btn', 'RENAME');
    rename.type = 'button';
    // Inline overlay, never window.prompt(): a modal prompt blocks this page's JS, so the keep-alive stops and the
    // host drops the phone after 6 s of typing (and Android leaves fullscreen).
    rename.addEventListener('click', function () { openRename(); });
    head.appendChild(rename);
    var leaveBtn = el('button', 'occ-btn occ-btn-ghost occ-small-btn', 'LEAVE');
    leaveBtn.type = 'button';
    leaveBtn.addEventListener('click', function () { leave(''); });
    head.appendChild(leaveBtn);
    scr.appendChild(head);

    var body = el('div', 'occ-lobby-body');
    body.appendChild(el('div', 'occ-ctl-sub', 'Pick your rider'));
    var grid = el('div', 'occ-roster');
    UI.riders = [];
    var list = S.roster.slice();
    list.push({ id: '', name: 'RANDOM' });
    for (var i = 0; i < list.length; i++) {
      (function (r) {
        var b = el('button', 'occ-rider' + (r.id ? '' : ' occ-rider-random'), r.name || r.id);
        b.type = 'button';
        b.setAttribute('data-char', r.id);
        b.addEventListener('click', function () {
          S.char = r.id;
          lsSet('occ.char', r.id);
          S.ready = false;
          sendPick();
          updateLobby();
        });
        grid.appendChild(b);
        UI.riders.push(b);
      })(list[i]);
    }
    body.appendChild(grid);
    scr.appendChild(body);

    var foot = el('div', 'occ-lobby-foot');
    UI.readyMsg = el('div', 'occ-ready-msg', '');
    foot.appendChild(UI.readyMsg);
    UI.readyBtn = el('button', 'occ-btn occ-btn-ready occ-btn-wide', 'READY');
    UI.readyBtn.type = 'button';
    UI.readyBtn.addEventListener('click', function () {
      S.ready = !S.ready;
      sendPick();
      updateLobby();
      if (S.ready) vibrate(30);
    });
    foot.appendChild(UI.readyBtn);
    scr.appendChild(foot);

    root.appendChild(scr);
    addOverlays();
    updateLobby();
  }

  function openRename() {
    if (S.screen !== 'lobby' || UI.rename) return;
    var ov = el('div', 'occ-scr occ-scr-center occ-scr-scroll occ-rename');
    var form = el('div', 'occ-form');
    form.appendChild(el('div', 'occ-ctl-title', 'RENAME'));
    form.appendChild(el('div', 'occ-field-label', 'YOUR NAME (12 LETTERS MAX)'));
    var input = el('input', 'occ-field');
    input.type = 'text'; input.maxLength = 12; input.value = S.name; input.placeholder = 'Name';
    input.setAttribute('autocomplete', 'nickname'); input.setAttribute('autocorrect', 'off'); input.setAttribute('spellcheck', 'false');
    input.addEventListener('input', function () { var v = cleanName(input.value); if (v !== input.value) input.value = v; });
    form.appendChild(input);
    var row = el('div', 'occ-rename-row');
    var cancel = el('button', 'occ-btn occ-btn-ghost', 'CANCEL');
    cancel.type = 'button';
    var ok = el('button', 'occ-btn occ-btn-yellow', 'OK');
    ok.type = 'button';
    row.appendChild(cancel);
    row.appendChild(ok);
    form.appendChild(row);
    var err = el('div', 'occ-err', '');
    form.appendChild(err);
    ov.appendChild(form);

    function close() {
      try { input.blur(); } catch (e) {}
      if (ov.parentNode) ov.parentNode.removeChild(ov);
      if (UI.rename === ov) UI.rename = null;
    }
    function commit() {
      var n = cleanName(input.value).replace(/\s+$/, '');
      if (!n) { err.textContent = 'Type a name first.'; try { input.focus(); } catch (e) {} return; }
      close();
      if (n === S.name) return;
      S.name = n; lsSet('occ.name', n);
      if (UI.lobbyName) UI.lobbyName.textContent = n;
      sendPick();
      updateLobby();
    }
    ok.addEventListener('click', commit);
    cancel.addEventListener('click', close);
    input.addEventListener('keydown', function (e) {
      if (e.key === 'Enter') { e.preventDefault(); commit(); }
      else if (e.key === 'Escape') { e.preventDefault(); close(); }
    });
    UI.rename = ov;
    root.appendChild(ov);
    setTimeout(function () { try { input.focus(); input.select(); } catch (e) {} }, 50);
  }

  function updateLobby() {
    if (S.screen !== 'lobby') return;
    for (var i = 0; i < UI.riders.length; i++) {
      var b = UI.riders[i];
      b.classList.toggle('occ-sel', b.getAttribute('data-char') === S.char);
    }
    UI.readyBtn.textContent = S.ready ? 'NOT READY YET' : 'READY';
    UI.readyBtn.classList.toggle('occ-is-ready', S.ready);
    // The host's lobby line wins (e.g. "Watching this one - you are up next" for a Joust spectator, last result),
    // except where it lags behind a tap made on this phone a moment ago.
    var local = S.ready ? 'READY! Waiting for the host to start.' : '';
    var m = S.msg;
    if (m && !S.char && /^Pick a character/.test(m)) m = S.ready ? '' : 'Random rider. Press READY when you are set.';
    if (m && S.ready && /^Press READY/.test(m)) m = '';
    UI.readyMsg.textContent = m || local;
    if (UI.lobbyName) UI.lobbyName.textContent = S.name;
  }

  function renderResults() {
    S.screen = 'results';
    clear(root);
    UI = {};
    var scr = el('div', 'occ-scr occ-scr-center');
    scr.appendChild(el('div', 'occ-ctl-sub', S.mode ? S.mode.toUpperCase() + ' OVER' : 'ROUND OVER'));
    UI.resMsg = el('div', 'occ-big-msg', S.msg || 'Nice ride!');
    scr.appendChild(UI.resMsg);
    scr.appendChild(el('div', 'occ-ctl-sub', 'Back to the lobby in a moment.'));
    root.appendChild(scr);
    addOverlays();
  }

  // ---------------------------------------------------------------- the pad
  function renderPad() {
    S.screen = 'pad';
    clear(root);
    UI = {};
    var pad = el('div', 'occ-pad');
    UI.pad = pad;

    var top = el('div', 'occ-top');
    top.appendChild(el('div', 'occ-dot'));
    top.appendChild(el('div', 'occ-top-name', S.name));
    UI.msg = el('div', 'occ-top-msg', S.msg);
    top.appendChild(UI.msg);
    UI.mode = el('div', 'occ-top-mode', S.mode.toUpperCase());
    top.appendChild(UI.mode);
    pad.appendChild(top);

    // steering pad: horizontal drag relative to where the thumb landed, springs back on release
    var steer = el('div', 'occ-steer');
    steer.appendChild(el('div', 'occ-steer-track'));
    var arrows = el('div', 'occ-steer-arrows');
    arrows.appendChild(el('span', '', '<'));
    arrows.appendChild(el('span', '', '>'));
    steer.appendChild(arrows);
    var knob = el('div', 'occ-steer-knob');
    steer.appendChild(knob);
    steer.appendChild(el('div', 'occ-steer-label', 'STEER'));
    pad.appendChild(steer);
    bindSteer(steer, knob);

    UI.item = key(pad, 'occ-k occ-k-item occ-off', 'ITEM', 'tap to use', function () { IN.it++; vibrate(15); });
    // Hold-to-confirm: a stray tap (a thumb slipping off another button) must never knock a racing rider off.
    holdConfirm(pad, 'occ-k occ-k-reset', 'RESET', 'hold', RESET_HOLD_MS, function () { IN.rc++; vibrate(25); });
    hold(pad, 'occ-k occ-k-leanl', '< LEAN', null, function (on) { IN.ll = on ? 1 : 0; });
    hold(pad, 'occ-k occ-k-leanr', 'LEAN >', null, function (on) { IN.lr = on ? 1 : 0; });
    hold(pad, 'occ-k occ-k-brake', 'BRAKE', null, function (on) { IN.b = on ? 1 : 0; });
    key(pad, 'occ-k occ-k-brace', 'BRACE', null, function () { IN.br++; vibrate(20); });
    hold(pad, 'occ-k occ-k-push', 'PUSH', 'hold', function (on) { IN.p = on ? 1 : 0; if (on) vibrate(8); });

    root.appendChild(pad);
    addOverlays();
    updatePad();
  }

  function updatePad() {
    if (S.screen !== 'pad') return;
    UI.msg.textContent = S.msg;
    UI.mode.textContent = S.mode.toUpperCase();
    UI.pad.classList.toggle('occ-no-brace', S.mode !== 'Joust');
    UI.pad.classList.toggle('occ-ejected', !!S.ejected);
    var label = S.item === 'paper' ? 'PAPER STACK' : S.item === 'pen' ? 'PEN' : S.item === 'protein' ? 'PROTEIN BAR' : S.item === 'leftovers' ? 'LEFTOVERS' : '';
    UI.item.classList.toggle('occ-off', !label);
    if (label && UI.item.firstChild) UI.item.firstChild.nodeValue = label;
  }

  // A button that reports held / released. Pointer capture keeps the release on this button even if the thumb slides.
  function hold(parent, cls, label, sub, onChange) {
    var b = makeKey(cls, label, sub);
    var pointers = {};
    var count = 0;
    function set(on) { b.classList.toggle('occ-down', on); onChange(on); sendNow(); }
    b.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      try { b.setPointerCapture(e.pointerId); } catch (x) {}
      if (!pointers[e.pointerId]) { pointers[e.pointerId] = true; count++; }
      if (count === 1) set(true);
    });
    function up(e) {
      if (!pointers[e.pointerId]) return;
      delete pointers[e.pointerId]; count--;
      if (count <= 0) { count = 0; set(false); }
    }
    b.addEventListener('pointerup', up);
    b.addEventListener('pointercancel', up);
    b.addEventListener('lostpointercapture', up);
    b.occRelease = function () { pointers = {}; count = 0; b.classList.remove('occ-down'); onChange(false); };
    releasers.push(b.occRelease);
    parent.appendChild(b);
    return b;
  }

  // A button that fires once after being held for ms (fills while held; releasing early cancels). One fire per hold.
  var RESET_HOLD_MS = 600;
  function holdConfirm(parent, cls, label, sub, ms, onFire) {
    var b = makeKey(cls, label, sub);
    var pointers = {};
    var count = 0;
    var timer = 0;
    function disarm() {
      if (timer) { clearTimeout(timer); timer = 0; }
      b.classList.remove('occ-down');
      b.classList.remove('occ-arming');
    }
    b.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      try { b.setPointerCapture(e.pointerId); } catch (x) {}
      if (!pointers[e.pointerId]) { pointers[e.pointerId] = true; count++; }
      if (count !== 1) return;
      disarm();
      b.classList.add('occ-down');
      void b.offsetWidth; // restart the fill animation
      b.classList.add('occ-arming');
      timer = setTimeout(function () {
        timer = 0;
        b.classList.remove('occ-arming');
        onFire();
        sendNow();
      }, ms);
    });
    function up(e) {
      if (!pointers[e.pointerId]) return;
      delete pointers[e.pointerId]; count--;
      if (count <= 0) { count = 0; disarm(); }
    }
    b.addEventListener('pointerup', up);
    b.addEventListener('pointercancel', up);
    b.addEventListener('lostpointercapture', up);
    releasers.push(function () { pointers = {}; count = 0; disarm(); });
    parent.appendChild(b);
    return b;
  }

  // A tap button (fires on touch-down for zero latency).
  function key(parent, cls, label, sub, onTap) {
    var b = makeKey(cls, label, sub);
    b.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      b.classList.add('occ-down');
      onTap();
      sendNow();
    });
    var up = function () { b.classList.remove('occ-down'); };
    b.addEventListener('pointerup', up);
    b.addEventListener('pointercancel', up);
    b.addEventListener('pointerleave', up);
    parent.appendChild(b);
    return b;
  }

  function makeKey(cls, label, sub) {
    var b = el('button', cls);
    b.type = 'button';
    b.appendChild(document.createTextNode(label));
    if (sub) b.appendChild(el('small', '', sub));
    b.addEventListener('contextmenu', function (e) { e.preventDefault(); });
    return b;
  }

  var releasers = [];
  function releaseAll() {
    for (var i = 0; i < releasers.length; i++) { try { releasers[i](); } catch (e) {} }
    releasers = [];
    IN.s = 0; IN.p = 0; IN.b = 0; IN.ll = 0; IN.lr = 0;
    keysDown = {}; // a keyup lost while unfocused must not swallow the next press of that key
  }

  function bindSteer(area, knob) {
    var active = null, x0 = 0, range = 80;
    function apply(dx) {
      var v = Math.max(-1, Math.min(1, dx / range));
      if (Math.abs(v) < 0.06) v = 0; // small dead zone so a resting thumb does not drift
      IN.s = Math.round(v * 1000) / 1000;
      var travel = Math.max(0, area.clientWidth / 2 - knob.offsetWidth / 2 - 8);
      knob.style.transform = 'translate(calc(-50% + ' + Math.round(v * travel) + 'px), -50%)';
    }
    area.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      if (active !== null) return;
      active = e.pointerId;
      try { area.setPointerCapture(e.pointerId); } catch (x) {}
      x0 = e.clientX;
      // full lock at about a third of the pad width (min 50 px) so a small thumb move steers
      range = Math.max(50, Math.min(140, area.clientWidth * 0.32));
      apply(0);
      sendNow();
    });
    area.addEventListener('pointermove', function (e) {
      if (e.pointerId !== active) return;
      e.preventDefault();
      apply(e.clientX - x0);
    });
    function end(e) {
      if (e.pointerId !== active) return;
      active = null;
      apply(0);
      sendNow();
    }
    area.addEventListener('pointerup', end);
    area.addEventListener('pointercancel', end);
    area.addEventListener('lostpointercapture', end);
    releasers.push(function () { active = null; IN.s = 0; knob.style.transform = 'translate(-50%, -50%)'; });
  }

  // ---------------------------------------------------------------- overlays (reconnect banner, hit flash)
  function addOverlays() {
    UI.flash = el('div', 'occ-flash');
    root.appendChild(UI.flash);
    UI.banner = el('div', 'occ-ctl-banner occ-hidden', '');
    root.appendChild(UI.banner);
    updateBanner();
  }
  function updateBanner() {
    if (!UI.banner) return;
    var show = S.everWelcomed && !S.welcomed && !S.leaving && !S.full;
    UI.banner.textContent = 'Connection lost. Reconnecting...';
    UI.banner.classList.toggle('occ-hidden', !show);
  }
  function flash() {
    if (!UI.flash) return;
    UI.flash.classList.remove('occ-go');
    void UI.flash.offsetWidth; // restart the animation
    UI.flash.classList.add('occ-go');
  }

  // Ejection arrives both as state.ejected and as a buzz: one flash + one vibration per hit.
  var lastHit = 0;
  function hit(ms) {
    var t = now();
    if (t - lastHit < 400) return;
    lastHit = t;
    flash();
    vibrate(ms);
  }

  function render() {
    if (!root) return;
    var target;
    if (!S.welcomed && !S.everWelcomed) target = S.retryTimer || S.conn || S.peer ? 'connecting' : 'join';
    else if (S.phase === 'countdown' || S.phase === 'playing') target = 'pad';
    else if (S.phase === 'results') target = 'results';
    else target = 'lobby';

    if (target !== 'pad' && S.screen === 'pad') releaseAll();
    if (target === S.screen) {
      if (target === 'pad') updatePad();
      else if (target === 'lobby') updateLobby();
      else if (target === 'results' && UI.resMsg) UI.resMsg.textContent = S.msg || 'Nice ride!';
      updateBanner();
      return;
    }
    if (target === 'join') renderJoin();
    else if (target === 'connecting') renderConnecting('Joining...');
    else if (target === 'pad') { releaseAll(); renderPad(); }
    else if (target === 'results') renderResults();
    else renderLobby();
  }

  // ---------------------------------------------------------------- networking
  function sendRaw(obj) {
    var c = S.conn;
    if (!c || !S.connected) return false;
    try { if (c.open) { c.send(obj); return true; } } catch (e) {}
    return false;
  }

  function inputMsg() {
    return {
      t: 'in', s: IN.s, p: IN.p, b: IN.b, l: IN.lr - IN.ll,
      br: IN.br, rc: IN.rc, it: IN.it
    };
  }
  function sendNow() {
    if (!S.welcomed) return;
    var m = inputMsg();
    if (sendRaw(m)) { S.lastSend = now(); lastSentKey = JSON.stringify(m); }
  }
  // RANDOM goes over the wire as "random": an empty char would read as "no change" on the host side and leave the
  // previously picked rider in place. Any id that is not in the roster means "give me a free rider" to the game.
  function wireChar() { return S.char || 'random'; }
  function sendPick() { sendRaw({ t: 'pick', char: wireChar(), ready: S.ready ? 1 : 0, name: S.name }); }

  function onTick() {
    var t = now();
    if (S.connected && S.welcomed) {
      var playing = S.phase === 'countdown' || S.phase === 'playing';
      var m = inputMsg();
      var k = JSON.stringify(m);
      // 20 Hz while racing; otherwise only on change plus a keep-alive
      if ((playing && t - S.lastSend >= SEND_MS - 5) || k !== lastSentKey || t - S.lastSend >= KEEPALIVE_MS) {
        if (sendRaw(m)) { S.lastSend = t; lastSentKey = k; }
      }
    } else if (S.connected && t - S.lastSend >= KEEPALIVE_MS) {
      // Connected but not welcomed yet (the game has not answered): keep the host from timing us out.
      if (sendRaw({ t: 'ping' })) S.lastSend = t;
    }
    // dead-host watchdog: the host heartbeats every 2 s, the game sends state several times a second
    if (S.connected && S.lastHost && t - S.lastHost > HOST_SILENCE_MS) {
      lost('The host stopped answering.');
    }
  }

  function onHostData(raw) {
    var d = raw;
    if (typeof d === 'string') { try { d = JSON.parse(d); } catch (e) { return; } }
    if (!d || typeof d !== 'object') return;
    S.lastHost = now();
    switch (d.t) {
      case 'welcome':
        S.welcomed = true;
        S.everWelcomed = true;
        S.retries = 0;
        S.goneCount = 0;
        if (typeof d.id === 'number') S.id = d.id;
        S.color = validColor(d.color);
        setPlayerColor(S.color);
        if (d.roster && d.roster.length) {
          var r = [];
          for (var i = 0; i < d.roster.length && i < 32; i++) {
            var it = d.roster[i];
            if (it && typeof it.id === 'string') r.push({ id: it.id, name: cleanLabel(it.name, 24) || it.id });
          }
          S.roster = r;
        }
        if (S.char) {
          var ok = false;
          for (var j = 0; j < S.roster.length; j++) if (S.roster[j].id === S.char) ok = true;
          if (!ok) S.char = '';
        }
        ssSet('occ.joined', S.code);
        if (S.screen === 'lobby') S.screen = ''; // roster may have changed: rebuild
        render();
        if (S.ready) sendPick(); // reconnected while ready: tell the (possibly new) host record
        break;
      case 'state':
        var prevEjected = S.ejected;
        if (typeof d.phase === 'string') S.phase = d.phase;
        if (typeof d.mode === 'string') S.mode = cleanLabel(d.mode, 16);
        if (typeof d.msg === 'string') S.msg = cleanLabel(d.msg, 60);
        if (typeof d.item === 'string') S.item = d.item;
        S.ejected = d.ejected ? 1 : 0;
        if (S.ejected && !prevEjected) hit(220);
        if (!S.welcomed) { S.welcomed = true; S.everWelcomed = true; }
        S.goneCount = 0;
        render();
        break;
      case 'bye': // the host stopped the party (left party mode or re-hosted with a new code)
        partyOver(PARTY_OVER_MSG);
        break;
      case 'buzz':
        hit(Math.max(10, Math.min(1000, Number(d.ms) || 120)));
        break;
      case 'full':
        S.full = true;
        leave('That room is full (4 players max).');
        break;
      default: // "hb" and anything new: lastHost already refreshed
        break;
    }
  }

  function scheduleReconnect() {
    if (S.retryTimer || S.leaving || S.full) return;
    var delay = Math.min(5000, 700 * Math.pow(1.6, S.retries));
    S.retries++;
    S.retryTimer = setTimeout(function () { S.retryTimer = 0; connect(); }, delay);
  }

  function lost(reason) {
    var c = S.conn;
    S.conn = null;
    S.connected = false;
    S.welcomed = false;
    S.lastHost = 0;
    if (c) { try { c.close(); } catch (e) {} }
    if (S.leaving || S.full) return;
    if (!S.everWelcomed && S.retries >= 6) {
      // never got in: stop and let the player check the code
      giveUp(reason || 'Could not reach room ' + S.code + '. Check the code on the big screen.');
      return;
    }
    scheduleReconnect();
    render();
    updateBanner();
    if (S.screen === 'connecting') renderConnecting(S.everWelcomed ? 'Reconnecting...' : 'Still trying...');
  }

  // The room is gone for good: back to the join screen with the code editable, ready for the new code.
  function partyOver(msg) {
    var c = S.conn;
    S.conn = null;
    S.connected = false;
    S.welcomed = false;
    S.everWelcomed = false;
    S.lastHost = 0;
    S.goneCount = 0;
    if (c) { try { c.close(); } catch (e) {} }
    releaseAll();
    S.ready = false;
    S.phase = 'lobby';
    S.msg = '';
    S.item = 'none';
    S.ejected = 0;
    vibrate(60);
    giveUp(msg);
  }

  function giveUp(msg) {
    S.joinError = msg;
    destroyPeer();
    if (S.retryTimer) { clearTimeout(S.retryTimer); S.retryTimer = 0; }
    S.retries = 0;
    ssDel('occ.joined');
    S.screen = '';
    render();
  }

  function destroyPeer() {
    var p = S.peer;
    S.peer = null;
    if (p) { try { p.destroy(); } catch (e) {} }
  }

  function connect() {
    if (S.leaving || S.full) return;
    var loader = window.OCCLoadPeerJs;
    if (!loader) { giveUp('The page did not load completely. Reload it.'); return; }
    loader(function (err) {
      if (err) { giveUp(err); return; }
      if (S.leaving || S.full) return;
      var p = S.peer;
      if (p && !p.destroyed && p.open) { openConn(); return; }
      if (p && !p.destroyed && p.disconnected) { try { p.reconnect(); } catch (e) { destroyPeer(); } if (S.peer) return; }
      if (p && !p.destroyed) return; // still opening; its 'open' handler calls openConn
      var Ctor = window.OCCPeerCtor && window.OCCPeerCtor();
      if (!Ctor) { giveUp('Party networking is not available in this browser.'); return; }
      try {
        p = new Ctor({ config: { iceServers: window.OCCIce }, debug: 1 });
      } catch (e) {
        giveUp('This browser cannot join a party (WebRTC is missing).');
        return;
      }
      S.peer = p;
      // Watchdog: the signalling server never answered.
      setTimeout(function () { if (S.peer === p && !p.open && !S.connected) { destroyPeer(); lost(''); } }, CONNECT_TIMEOUT_MS);
      p.on('open', function () { if (S.peer === p) openConn(); });
      p.on('disconnected', function () {
        // Signalling dropped. An open data channel keeps working; reconnect signalling in the background.
        if (S.peer !== p || S.leaving) return;
        setTimeout(function () { if (S.peer === p && !p.destroyed && p.disconnected) { try { p.reconnect(); } catch (e) {} } }, 1000);
      });
      p.on('close', function () { if (S.peer === p) { S.peer = null; if (!S.connected) lost(''); } });
      p.on('error', function (e) {
        if (S.peer !== p) return;
        var type = (e && e.type) || '';
        if (type === 'peer-unavailable') {
          if (!S.everWelcomed) { lost('Room ' + S.code + ' was not found. Check the code on the big screen.'); if (S.retries >= 3) giveUp('Room ' + S.code + ' was not found. Check the code on the big screen.'); }
          else if (++S.goneCount >= GONE_LIMIT) partyOver(PARTY_OVER_MSG); // host page reloaded or closed: the room is gone
          else lost('');
          return;
        }
        if (type === 'browser-incompatible') { giveUp('This browser cannot join a party (no WebRTC).'); return; }
        // Signalling trouble (network, server-error, socket-*) does not touch an open data channel: keep playing,
        // the 'disconnected' handler reconnects signalling. Only rebuild when we are not connected anyway.
        if (S.connected) return;
        destroyPeer();
        lost('');
      });
    });
  }

  function openConn() {
    if (S.leaving || S.full || !S.peer) return;
    if (S.conn) { try { S.conn.close(); } catch (e) {} S.conn = null; }
    var c;
    try {
      c = S.peer.connect(window.OCCPeerPrefix + S.code, { serialization: 'json', reliable: true, metadata: { v: VERSION } });
    } catch (e) { lost(''); return; }
    if (!c) { lost(''); return; }
    S.conn = c;
    var opened = false;
    var timer = setTimeout(function () { if (!opened && S.conn === c) lost('Timed out joining room ' + S.code + '.'); }, CONNECT_TIMEOUT_MS);
    c.on('open', function () {
      if (S.conn !== c) return;
      opened = true;
      clearTimeout(timer);
      S.connected = true;
      S.lastHost = now();
      c.send({ t: 'hello', name: S.name, char: wireChar(), pid: S.pid, v: VERSION });
      if (S.screen === 'connecting') renderConnecting('Joined. Waiting for the host...');
    });
    c.on('data', function (d) { if (S.conn === c) onHostData(d); });
    c.on('close', function () { if (S.conn === c) lost(''); });
    c.on('error', function () { if (S.conn === c) lost(''); });
  }

  function begin() {
    S.leaving = false;
    S.full = false;
    S.retries = 0;
    renderConnecting('Joining...');
    connect();
    acquireWakeLock();
  }

  function leave(msg) {
    S.leaving = true;
    S.joinError = msg || '';
    releaseAll();
    if (S.retryTimer) { clearTimeout(S.retryTimer); S.retryTimer = 0; }
    var c = S.conn;
    S.conn = null; S.connected = false; S.welcomed = false; S.everWelcomed = false;
    if (c) { try { c.close(); } catch (e) {} }
    destroyPeer();
    ssDel('occ.joined');
    S.ready = false;
    S.phase = 'lobby';
    S.screen = '';
    S.leaving = false; // so a new JOIN works; S.full stays until the next begin()
    render();
  }

  // ---------------------------------------------------------------- phone niceties
  var wakeLock = null;
  function acquireWakeLock() {
    try {
      if (!navigator.wakeLock || document.visibilityState !== 'visible') return;
      navigator.wakeLock.request('screen').then(function (l) { wakeLock = l; }).catch(function () {});
    } catch (e) {}
  }
  function tryFullscreen() {
    try {
      var d = document.documentElement;
      var req = d.requestFullscreen || d.webkitRequestFullscreen;
      if (!req || document.fullscreenElement || !(window.OCCWeb && window.OCCWeb.isTouchDevice)) return;
      var p = req.call(d, { navigationUI: 'hide' });
      if (p && p.catch) p.catch(function () {});
    } catch (e) {}
  }

  function onVisibility() {
    if (document.visibilityState === 'visible') {
      acquireWakeLock();
      // Phones often kill the data channel while the screen is off: reconnect straight away.
      if (S.everWelcomed && !S.connected && !S.leaving && !S.full) {
        if (S.retryTimer) { clearTimeout(S.retryTimer); S.retryTimer = 0; }
        S.retries = 0;
        connect();
      }
    } else {
      // Going to the background: let go of every button so the chair does not keep pushing.
      if (S.screen === 'pad') { releaseAll(); renderPad(); }
      sendNow();
    }
  }

  // Desktop / laptop as a controller: keyboard works too.
  var keysDown = {};
  function onKey(e, down) {
    if (S.screen !== 'pad') return;
    var k = e.key;
    if (keysDown[k] === down) { if (down) e.preventDefault(); return; }
    keysDown[k] = down;
    var handled = true;
    switch (k) {
      case 'ArrowUp': case 'w': case 'W': case ' ': IN.p = down ? 1 : 0; break;
      case 'ArrowDown': case 's': case 'S': IN.b = down ? 1 : 0; break;
      case 'q': case 'Q': IN.ll = down ? 1 : 0; break;
      case 'e': case 'E': IN.lr = down ? 1 : 0; break;
      case 'ArrowLeft': case 'a': case 'A': IN.s = down ? -1 : (keysDown.ArrowRight || keysDown.d || keysDown.D ? 1 : 0); break;
      case 'ArrowRight': case 'd': case 'D': IN.s = down ? 1 : (keysDown.ArrowLeft || keysDown.a || keysDown.A ? -1 : 0); break;
      case 'f': case 'F': if (down) IN.br++; break;
      case 'x': case 'X': case 'Shift': if (down) IN.it++; break;
      case 'r': case 'R': if (down) IN.rc++; break;
      default: handled = false;
    }
    if (handled) { e.preventDefault(); sendNow(); }
  }

  // ---------------------------------------------------------------- entry point
  var started = false;
  var api = {
    // auto: join right away when a name is remembered (the landing card already asked for the code)
    start: function (container, code, auto) {
      if (started) return;
      started = true;
      root = container;
      S.code = cleanCode(code);
      S.name = cleanName(lsGet('occ.name') || '').replace(/\s+$/, '');
      S.char = lsGet('occ.char') || '';
      S.pid = lsGet('occ.pid') || '';
      if (!/^[A-Za-z0-9]{6,32}$/.test(S.pid)) { S.pid = makePid(); lsSet('occ.pid', S.pid); }
      setPlayerColor(S.color);

      setInterval(onTick, SEND_MS);
      document.addEventListener('visibilitychange', onVisibility);
      window.addEventListener('keydown', function (e) { onKey(e, true); });
      window.addEventListener('keyup', function (e) { onKey(e, false); });
      window.addEventListener('blur', function () { if (S.screen === 'pad') { releaseAll(); renderPad(); sendNow(); } });
      window.addEventListener('pagehide', function () { try { if (S.conn) S.conn.close(); } catch (e) {} });
      // No double-tap zoom, no long-press menus, no rubber-band scrolling on the pad.
      root.addEventListener('touchmove', function (e) {
        var t = e.target;
        while (t && t !== root) { if (t.classList && (t.classList.contains('occ-scr-scroll') || t.classList.contains('occ-lobby-body'))) return; t = t.parentNode; }
        e.preventDefault();
      }, { passive: false });
      root.addEventListener('dblclick', function (e) { e.preventDefault(); });

      // Reloaded the page mid-party with a name we know: rejoin straight away (same pid, so same player slot).
      if (S.code.length === 4 && S.name && (auto || ssGet('occ.joined') === S.code)) begin();
      else render();
    },
    code: function () { return S.code; }
  };

  window.OCCController = api;
})();
