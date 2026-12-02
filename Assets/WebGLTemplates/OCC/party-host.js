/*
 * Office Chair Chaos - party host transport (window.OCCParty).
 *
 * Jackbox style: the game runs on ONE screen (this page). Phones open the same page with "#join=CODE" and become
 * controllers over a WebRTC data channel (PeerJS; the free PeerJS cloud broker only does the signalling).
 * Nothing here talks to the game directly: Plugins/WebGL/OCCParty.jslib calls these functions from C#
 * (PartyBridge), which POLLS for events once per frame.
 *
 *   OCCParty.host()            start hosting (picks a 4-letter room code, retries if the id is taken)
 *   OCCParty.stop()            stop hosting, close every phone
 *   OCCParty.info()            -> JSON string {"status":"off|connecting|ready|error","code":"KMPT","joinUrl":"...","error":""}
 *   OCCParty.poll()            -> JSON string array of queued events, then clears the queue:
 *                                 {"t":"join","id":3,"name":"Sam","char":"C04"}
 *                                 {"t":"leave","id":3}
 *                                 {"t":"pick","id":3,"char":"C02","name":"Sam","ready":1}
 *                                 {"t":"in","id":3,"s":-0.4,"p":1,"b":0,"l":0,"br":2,"rc":0,"it":1}  (latest only)
 *   OCCParty.send(id, json)    host -> one phone (json string, passed through)
 *   OCCParty.broadcast(json)   host -> every phone
 *
 * The host page itself also sends {"t":"hb"} (heartbeat, every 2 s) and {"t":"bye"} (from stop(): the party ended).
 * A phone that picks RANDOM sends char "random"; the game treats any id that is not in the roster as "random rider".
 *
 * Phone -> host messages: {"t":"hello","name","char","pid","v":1}, {"t":"in",...}, {"t":"pick","char","ready","name"?}.
 * "pid" is a random per-phone id (kept in the phone's localStorage) so a phone that drops and reconnects gets its
 * old player id back. If the old connection is still around (network switch) the new one silently replaces it and
 * the last "welcome"/"state" messages are replayed, so the game sees no leave/join at all.
 *
 * Plain ES5, no frameworks. Keep this file free of triple braces and lines starting with "#" (Unity's template
 * preprocessor scans template files).
 */
(function () {
  'use strict';

  var PEER_PREFIX = 'occ-chaos-';
  var LETTERS = 'ABCDEFGHJKLMNPRSTWXYZ'; // A-Z without I, O, Q, U, V (no look-alikes, fewer accidental words)
  var MAX_PLAYERS = 4;
  var SILENCE_MS = 6000;    // no message from a phone for this long -> it left
  var HELLO_MS = 8000;      // a connection that never says hello is closed
  var HEARTBEAT_MS = 2000;  // host -> phone keep-alive so phones can tell a dead host from a quiet one
  var MAX_ID_TRIES = 10;
  var PEERJS_URLS = [
    'https://unpkg.com/peerjs@1.5.4/dist/peerjs.min.js',
    'https://cdn.jsdelivr.net/npm/peerjs@1.5.4/dist/peerjs.min.js' // fallback mirror, same version
  ];
  // Google STUN plus the free PeerJS TURN relays (the same ones PeerJS 1.5.4 uses by default). Passing iceServers
  // replaces PeerJS's defaults, so without the TURN entry phones on mobile data / CGNAT / strict Wi-Fi could not
  // reach the host at all. controller.js reads this same list (window.OCCIce), so both ends agree.
  var ICE = [
    { urls: 'stun:stun.l.google.com:19302' },
    { urls: 'stun:stun1.l.google.com:19302' },
    { urls: ['turn:eu-0.turn.peerjs.com:3478', 'turn:us-0.turn.peerjs.com:3478'], username: 'peerjs', credential: 'peerjsp' }
  ];

  function now() { return Date.now(); }

  // ---------------------------------------------------------------- PeerJS loader (shared with controller.js)
  var peerJsState = 'none'; // none | loading | ok | failed
  var peerJsWaiters = [];
  function peerCtor() {
    if (typeof window.Peer === 'function') return window.Peer;
    if (window.peerjs && typeof window.peerjs.Peer === 'function') return window.peerjs.Peer;
    return null;
  }
  function loadPeerJs(cb) {
    if (peerCtor()) { peerJsState = 'ok'; cb(null); return; }
    peerJsWaiters.push(cb);
    if (peerJsState === 'loading') return;
    peerJsState = 'loading';
    var idx = 0;
    function finish(err) {
      peerJsState = err ? 'failed' : 'ok';
      var w = peerJsWaiters; peerJsWaiters = [];
      for (var i = 0; i < w.length; i++) { try { w[i](err); } catch (e) {} }
    }
    function tryNext() {
      if (idx >= PEERJS_URLS.length) { finish('Could not load the party network library (PeerJS). Check the internet connection.'); return; }
      var s = document.createElement('script');
      s.src = PEERJS_URLS[idx++];
      s.async = true;
      s.onload = function () { if (peerCtor()) finish(null); else tryNext(); };
      s.onerror = function () { tryNext(); };
      document.head.appendChild(s);
    }
    tryNext();
  }
  window.OCCLoadPeerJs = loadPeerJs;
  window.OCCPeerCtor = peerCtor;
  window.OCCIce = ICE;
  window.OCCPeerPrefix = PEER_PREFIX;

  // ---------------------------------------------------------------- sanitising (everything from phones is untrusted)
  function cleanName(v, fallback) {
    // ASCII only: the game's UI font has no glyphs beyond basic Latin on WebGL.
    var s = (typeof v === 'string' ? v : '').replace(/[^A-Za-z0-9 _.!?'-]/g, '').replace(/\s+/g, ' ');
    s = s.replace(/^\s+|\s+$/g, '').slice(0, 12);
    return s || fallback;
  }
  function cleanChar(v) { return (typeof v === 'string' && /^[A-Za-z0-9_]{1,16}$/.test(v)) ? v : ''; }
  function cleanPid(v) { return (typeof v === 'string' && /^[A-Za-z0-9]{6,32}$/.test(v)) ? v : ''; }
  function num(v, lo, hi) {
    v = Number(v);
    if (!isFinite(v)) return 0;
    v = Math.max(lo, Math.min(hi, v));
    return Math.round(v * 1000) / 1000;
  }
  function bit(v) { return v ? 1 : 0; }
  function counter(v) { v = Math.floor(Number(v)); return isFinite(v) && v > 0 ? v % 1000000 : 0; }
  function parse(d) {
    if (typeof d === 'string') { try { d = JSON.parse(d); } catch (e) { return null; } }
    return (d && typeof d === 'object' && typeof d.t === 'string') ? d : null;
  }

  // ---------------------------------------------------------------- state
  var S;
  function resetState() {
    S = {
      want: false,        // host() was called and stop() was not
      status: 'off',
      code: '',
      error: '',
      peer: null,
      idTries: 0,
      retryTimer: 0,
      retries: 0,
      tick: 0,
      lastBeat: 0,
      players: {},        // id -> { id, pid, name, char, ready, conn, lastSeen, lastWelcome, lastState }
      byPid: {},          // pid -> id (kept after a leave so a reconnecting phone gets its id back)
      nextId: 1,
      queue: [],          // join / leave / pick events, in order
      inputs: {}          // id -> latest "in" event (coalesced: only the newest matters, buttons are counters)
    };
  }
  resetState();

  function randomCode() {
    var out = '';
    var buf = null;
    try { buf = new Uint32Array(4); window.crypto.getRandomValues(buf); } catch (e) { buf = null; }
    for (var i = 0; i < 4; i++) {
      var r = buf ? buf[i] : Math.floor(Math.random() * 4294967296);
      out += LETTERS.charAt(r % LETTERS.length);
    }
    return out;
  }

  function joinUrl() {
    if (!S.code) return '';
    return location.origin + location.pathname + location.search + '#join=' + S.code;
  }

  function activeCount() {
    var n = 0;
    for (var k in S.players) if (Object.prototype.hasOwnProperty.call(S.players, k)) n++;
    return n;
  }

  function sendTo(conn, obj) {
    try { if (conn && conn.open) conn.send(obj); } catch (e) {}
  }

  function closeQuietly(conn, delayMs) {
    if (!conn) return;
    if (conn.occ) conn.occ.quiet = true; // its close must not emit a leave
    var doClose = function () { try { conn.close(); } catch (e) {} };
    if (delayMs) setTimeout(doClose, delayMs); else doClose();
  }

  function dropPlayer(id) {
    var rec = S.players[id];
    if (!rec) return;
    delete S.players[id];
    delete S.inputs[id];
    S.queue.push({ t: 'leave', id: id });
  }

  function uniqueName(name, selfId) {
    var base = name, n = 2, taken = true;
    while (taken) {
      taken = false;
      for (var k in S.players) {
        if (!Object.prototype.hasOwnProperty.call(S.players, k)) continue;
        var p = S.players[k];
        if (p.id !== selfId && p.name.toLowerCase() === name.toLowerCase()) { taken = true; break; }
      }
      if (taken) { name = base.slice(0, 10) + ' ' + n; n++; }
    }
    return name;
  }

  // ---------------------------------------------------------------- phone connections
  function onConnection(conn) {
    conn.occ = { id: 0, quiet: false, closed: false, t0: now() };
    conn.on('data', function (d) { onData(conn, d); });
    conn.on('close', function () { onClose(conn); });
    conn.on('error', function () { onClose(conn); });
    setTimeout(function () { if (!conn.occ.id && !conn.occ.closed) closeQuietly(conn); }, HELLO_MS);
  }

  function onClose(conn) {
    if (!conn.occ || conn.occ.closed) return;
    conn.occ.closed = true;
    if (conn.occ.quiet || !conn.occ.id) return;
    var rec = S.players[conn.occ.id];
    if (rec && rec.conn === conn) dropPlayer(rec.id);
  }

  function onHello(conn, d) {
    if (conn.occ.id) return; // already introduced
    var pid = cleanPid(d.pid);
    var name = cleanName(d.name, 'Player');
    var ch = cleanChar(d.char);
    var knownId = pid ? (S.byPid[pid] || 0) : 0;

    // Same phone, new connection while the old one is still registered: swap it in silently.
    if (knownId && S.players[knownId]) {
      var old = S.players[knownId];
      if (old.conn && old.conn !== conn) closeQuietly(old.conn);
      old.conn = conn;
      old.lastSeen = now();
      conn.occ.id = knownId;
      var nm = uniqueName(name, knownId);
      if (nm !== old.name || (ch && ch !== old.char)) {
        old.name = nm;
        if (ch) old.char = ch;
        S.queue.push({ t: 'pick', id: knownId, char: old.char, name: old.name, ready: old.ready });
      }
      if (old.lastWelcome) sendTo(conn, old.lastWelcome);
      if (old.lastState) sendTo(conn, old.lastState);
      return;
    }

    if (activeCount() >= MAX_PLAYERS) {
      sendTo(conn, { t: 'full' });
      closeQuietly(conn, 500); // give the message time to flush before closing
      return;
    }

    var id = knownId || S.nextId++;
    var rec = {
      id: id, pid: pid, name: uniqueName(name, id), char: ch, ready: 0, conn: conn,
      lastSeen: now(), lastWelcome: null, lastState: null
    };
    S.players[id] = rec;
    if (pid) S.byPid[pid] = id;
    conn.occ.id = id;
    S.queue.push({ t: 'join', id: id, name: rec.name, char: rec.char });
  }

  function onData(conn, raw) {
    if (!conn.occ || conn.occ.closed) return;
    var d = parse(raw);
    if (!d) return;
    if (d.t === 'hello') { onHello(conn, d); return; }
    var id = conn.occ.id;
    var rec = id ? S.players[id] : null;
    if (!rec || rec.conn !== conn) return;
    rec.lastSeen = now();
    if (d.t === 'in') {
      S.inputs[id] = {
        t: 'in', id: id,
        s: num(d.s, -1, 1), p: bit(d.p), b: bit(d.b), l: num(d.l, -1, 1),
        br: counter(d.br), rc: counter(d.rc), it: counter(d.it)
      };
    } else if (d.t === 'pick') {
      if (typeof d.name === 'string') rec.name = uniqueName(cleanName(d.name, rec.name), id);
      if (typeof d.char === 'string') rec.char = cleanChar(d.char);
      rec.ready = bit(d.ready);
      S.queue.push({ t: 'pick', id: id, char: rec.char, name: rec.name, ready: rec.ready });
    }
    // anything else ("ping", unknown) only refreshes lastSeen
  }

  // ---------------------------------------------------------------- timers
  function onTick() {
    if (!S.want) return;
    var t = now();
    var ids = [];
    for (var k in S.players) if (Object.prototype.hasOwnProperty.call(S.players, k)) ids.push(S.players[k].id);
    for (var i = 0; i < ids.length; i++) {
      var rec = S.players[ids[i]];
      if (!rec) continue;
      if (t - rec.lastSeen > SILENCE_MS) {
        closeQuietly(rec.conn);
        dropPlayer(rec.id);
      }
    }
    if (t - S.lastBeat >= HEARTBEAT_MS) {
      S.lastBeat = t;
      for (var k2 in S.players) if (Object.prototype.hasOwnProperty.call(S.players, k2)) sendTo(S.players[k2].conn, { t: 'hb' });
    }
  }

  // ---------------------------------------------------------------- peer (signalling)
  function destroyPeer() {
    var p = S.peer;
    S.peer = null;
    if (p) { try { p.destroy(); } catch (e) {} }
  }

  function scheduleRetry(delay) {
    if (S.retryTimer || !S.want) return;
    S.retryTimer = setTimeout(function () {
      S.retryTimer = 0;
      if (!S.want) return;
      S.retries++;
      var p = S.peer;
      if (p && !p.destroyed && p.open && !p.disconnected) {
        // The peer is fine (the error was about something else): the room is up, report it as such.
        S.status = 'ready'; S.error = ''; S.retries = 0;
      } else if (p && !p.destroyed && p.disconnected) {
        // Signalling dropped but the peer object (and every open phone connection) is still alive.
        try { p.reconnect(); } catch (e) { destroyPeer(); openPeer(); }
      } else if (!p || p.destroyed) {
        openPeer(); // same code, so the QR on screen stays valid
      }
    }, delay);
  }

  function openPeer() {
    var Ctor = peerCtor();
    if (!Ctor) { S.status = 'error'; S.error = 'PeerJS is not available.'; return; }
    S.status = 'connecting';
    var p;
    try {
      p = new Ctor(PEER_PREFIX + S.code, { config: { iceServers: ICE }, debug: 1 });
    } catch (e) {
      S.status = 'error'; S.error = 'Could not start party networking: ' + (e && e.message ? e.message : e);
      scheduleRetry(5000);
      return;
    }
    S.peer = p;
    p.on('open', function () {
      if (S.peer !== p) return;
      S.status = 'ready'; S.error = ''; S.retries = 0; S.idTries = 0;
    });
    p.on('connection', function (conn) {
      if (S.peer !== p || !S.want) { try { conn.close(); } catch (e) {} return; }
      onConnection(conn);
    });
    p.on('disconnected', function () {
      if (S.peer !== p || !S.want) return;
      S.status = 'connecting';
      scheduleRetry(1500);
    });
    p.on('close', function () {
      if (S.peer !== p || !S.want) return;
      S.peer = null;
      S.status = 'connecting';
      scheduleRetry(2000);
    });
    p.on('error', function (err) {
      if (S.peer !== p) return;
      var type = (err && err.type) || '';
      if (type === 'unavailable-id') {
        // Someone already hosts this code (or a ghost of ours): pick a new one.
        destroyPeer();
        if (++S.idTries > MAX_ID_TRIES) { S.status = 'error'; S.error = 'Could not reserve a room code.'; return; }
        S.code = randomCode();
        openPeer();
        return;
      }
      // Per-connection failures: PeerJS reports a phone's failed WebRTC negotiation (common without TURN) through
      // the Peer itself. The room is still up, so they must not touch the host status or the retry count.
      if (type === 'peer-unavailable' || type === 'webrtc') return;
      if (type === 'browser-incompatible' || type === 'ssl-unavailable' || type === 'invalid-key' || type === 'invalid-id') {
        S.status = 'error';
        S.error = type === 'browser-incompatible' ? 'This browser cannot host a party (no WebRTC).' : 'Party networking failed (' + type + ').';
        return;
      }
      // network, server-error, socket-error, socket-closed: keep trying with the same code
      S.error = (err && err.message) ? String(err.message) : type;
      S.status = S.retries >= 4 ? 'error' : 'connecting';
      scheduleRetry(S.retries >= 4 ? 5000 : 2500);
    });
  }

  // ---------------------------------------------------------------- public API
  var api = {
    version: 1,

    host: function () {
      if (S.want) return; // already hosting / connecting
      S.want = true;
      S.status = 'connecting';
      S.error = '';
      S.code = randomCode();
      S.idTries = 0;
      S.retries = 0;
      if (!S.tick) S.tick = setInterval(onTick, 1000);
      loadPeerJs(function (err) {
        if (!S.want) return;
        if (err) { S.status = 'error'; S.error = err; return; }
        openPeer();
      });
    },

    stop: function () {
      var players = S.players;
      for (var k in players) {
        if (!Object.prototype.hasOwnProperty.call(players, k)) continue;
        // Tell the phone the party is over (it returns to its join screen), then close once that has flushed.
        sendTo(players[k].conn, { t: 'bye' });
        closeQuietly(players[k].conn, 300);
      }
      if (S.retryTimer) clearTimeout(S.retryTimer);
      if (S.tick) clearInterval(S.tick);
      // Destroying the peer tears down every data channel at once, so wait a moment for the "bye" to go out.
      // Its handlers already ignore it (S.peer is no longer this peer), and a new host() picks a new code.
      var oldPeer = S.peer;
      S.peer = null;
      if (oldPeer) setTimeout(function () { try { oldPeer.destroy(); } catch (e) {} }, 350);
      resetState();
    },

    info: function () {
      return JSON.stringify({ status: S.status, code: S.code, joinUrl: joinUrl(), error: S.error || '' });
    },

    poll: function () {
      // Run the silence check here too: timers are throttled in background tabs, the game loop is not (runInBackground).
      onTick();
      if (!S.queue.length) {
        var any = false;
        for (var k in S.inputs) if (Object.prototype.hasOwnProperty.call(S.inputs, k)) { any = true; break; }
        if (!any) return '[]';
      }
      var out = S.queue;
      for (var k2 in S.inputs) if (Object.prototype.hasOwnProperty.call(S.inputs, k2)) out.push(S.inputs[k2]);
      S.queue = [];
      S.inputs = {};
      return JSON.stringify(out);
    },

    send: function (id, json) {
      var rec = S.players[id];
      if (!rec) return;
      var obj = parse(json);
      if (obj) {
        if (obj.t === 'welcome') rec.lastWelcome = obj;
        else if (obj.t === 'state') rec.lastState = obj;
        sendTo(rec.conn, obj);
      } else if (typeof json === 'string') {
        sendTo(rec.conn, json); // not JSON we understand: pass through untouched
      }
    },

    broadcast: function (json) {
      var obj = parse(json);
      for (var k in S.players) {
        if (!Object.prototype.hasOwnProperty.call(S.players, k)) continue;
        var rec = S.players[k];
        if (obj && obj.t === 'state') rec.lastState = obj;
        sendTo(rec.conn, obj || json);
      }
    },

    // Debug helpers (browser console): OCCParty.players()
    players: function () {
      var out = [];
      for (var k in S.players) {
        if (!Object.prototype.hasOwnProperty.call(S.players, k)) continue;
        var p = S.players[k];
        out.push({ id: p.id, name: p.name, char: p.char, ready: p.ready, silentMs: now() - p.lastSeen });
      }
      return out;
    }
  };

  window.OCCParty = api;

  // Free the room id quickly when the host tab goes away.
  window.addEventListener('pagehide', function () { if (S.want) { try { destroyPeer(); } catch (e) {} } });
})();
