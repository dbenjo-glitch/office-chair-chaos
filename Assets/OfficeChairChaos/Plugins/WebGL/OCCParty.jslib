// OWNER: party-transport workstream (W2). Thin bridge from C# (Scripts/Party/PartyBridge.cs) to the page's
// window.OCCParty host transport (Assets/WebGLTemplates/OCC/party-host.js, PeerJS data channels).
// Every call is guarded: a build made with another WebGL template (no party-host.js) must never throw into Unity.
// Strings going back to C# are allocated with _malloc + stringToUTF8; Unity's marshaller copies and frees them.
mergeInto(LibraryManager.library, {

  // Internal helper (not exported to C#): copy a JS string into the wasm heap, or return 0 (C# null) for none.
  $OCCParty_ToHeap: function (s) {
    if (s === null || s === undefined) return 0;
    s = String(s);
    var n = lengthBytesUTF8(s) + 1;
    var p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },

  // 1 when the page's host transport script is present, else 0.
  OCCParty_Available: function () {
    try { return (typeof window !== 'undefined' && typeof window.OCCParty !== 'undefined') ? 1 : 0; }
    catch (e) { return 0; }
  },

  OCCParty_Host: function () {
    try { if (typeof window.OCCParty !== 'undefined') window.OCCParty.host(); }
    catch (e) { console.warn('[OCC Party] host() failed', e); }
  },

  OCCParty_Stop: function () {
    try { if (typeof window.OCCParty !== 'undefined') window.OCCParty.stop(); }
    catch (e) { console.warn('[OCC Party] stop() failed', e); }
  },

  OCCParty_Info__deps: ['$OCCParty_ToHeap'],
  OCCParty_Info: function () {
    var s;
    try {
      if (typeof window.OCCParty !== 'undefined') s = window.OCCParty.info();
      else s = '{"status":"error","code":"","joinUrl":"","error":"party host script missing"}';
      if (typeof s !== 'string') s = JSON.stringify(s);
    } catch (e) {
      s = JSON.stringify({ status: 'error', code: '', joinUrl: '', error: 'info failed: ' + e });
    }
    return OCCParty_ToHeap(s);
  },

  // Returns the queued events as a JSON array string, or 0 (C# null) when nothing is queued, so an idle
  // room costs no heap allocation per frame on either side.
  OCCParty_Poll__deps: ['$OCCParty_ToHeap'],
  OCCParty_Poll: function () {
    try {
      if (typeof window.OCCParty === 'undefined') return 0;
      var s = window.OCCParty.poll();
      if (s === null || s === undefined) return 0;
      if (typeof s !== 'string') s = JSON.stringify(s);
      if (s.length <= 2) return 0; // "" or "[]"
      return OCCParty_ToHeap(s);
    } catch (e) {
      console.warn('[OCC Party] poll() failed', e);
      return 0;
    }
  },

  OCCParty_Send: function (id, json) {
    try { if (typeof window.OCCParty !== 'undefined') window.OCCParty.send(id, UTF8ToString(json)); }
    catch (e) { console.warn('[OCC Party] send() failed', e); }
  },

  OCCParty_Broadcast: function (json) {
    try { if (typeof window.OCCParty !== 'undefined') window.OCCParty.broadcast(UTF8ToString(json)); }
    catch (e) { console.warn('[OCC Party] broadcast() failed', e); }
  }
});
