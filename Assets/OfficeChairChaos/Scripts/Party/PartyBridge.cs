using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace OCC
{
    /// <summary>Latest controller state sent by one phone. Buttons that are taps are COUNTERS (edge = count changed),
    /// so a lost or late packet can never drop or double a press.</summary>
    public class PartyInputState
    {
        public float steer;      // -1..1
        public bool push;        // held
        public bool brake;       // held
        public float lean;       // -1..1
        // The three counters below only ever go up, for the whole life of the PartyPlayer (reconnects included).
        // PartyBridge adds the phone's per-packet increase to them, so a phone that reloads and restarts its own
        // counters at 0 never looks like a tap. Consumers just edge-detect on "count changed".
        public int braceCount;   // increments per BRACE tap
        public int recoverCount; // increments per RECOVER tap
        public int itemCount;    // increments per USE ITEM tap

        // Last raw counter values received from the phone (PartyBridge only). rawValid = false means the next "in"
        // packet only sets the baseline (after a join or reconnect the phone's numbers may start anywhere).
        internal int rawBrace, rawRecover, rawItem;
        internal bool rawValid;

        /// <summary>Release every held control (used when the phone disconnects). Counters are kept (they stay monotonic).</summary>
        public void ReleaseHeld()
        {
            steer = 0f; lean = 0f; push = false; brake = false;
        }

        /// <summary>The next "in" packet re-baselines the raw counters instead of counting as taps.</summary>
        internal void Rebaseline() { rawValid = false; }

        /// <summary>Fold the phone's raw counters into the monotonic ones. A drop (phone restarted) re-baselines.</summary>
        internal void ApplyRawCounters(int br, int rc, int it)
        {
            if (!rawValid)
            {
                rawBrace = br; rawRecover = rc; rawItem = it; rawValid = true;
                return;
            }
            if (br > rawBrace) braceCount += br - rawBrace;
            if (rc > rawRecover) recoverCount += rc - rawRecover;
            if (it > rawItem) itemCount += it - rawItem;
            rawBrace = br; rawRecover = rc; rawItem = it;
        }
    }

    /// <summary>One phone in the room (Jackbox style: the phone is only a controller, the game runs on the host screen).</summary>
    public class PartyPlayer
    {
        public int id;                 // assigned by the host transport, unique per room; a reconnecting phone (same pid) keeps it
        public string name = "Player";
        public string characterId;     // chosen on the phone, may be null until picked
        public bool connected = true;
        public bool ready;
        public Color color = Color.white;
        public int slot;               // 0..3 colour slot (blue, red, green, yellow); kept across a reconnect when free
        public int wins;               // party scoreboard (session only)
        public float lastSeen;         // Time.unscaledTime of the last message
        public readonly PartyInputState input = new PartyInputState();
        public bool simulated;         // editor/desktop test phone driven by a bot (no network)

        /// <summary>The colour as "#RRGGBB" for host-to-phone messages (welcome).</summary>
        public string ColorHex => "#" + ColorUtility.ToHtmlStringRGB(color);
    }

    /// <summary>
    /// OWNER: party-transport workstream. Host side of the phone-controller link. On WebGL it talks to the page's
    /// window.OCCParty (Assets/WebGLTemplates/OCC/party-host.js) through Plugins/WebGL/OCCParty.jslib, which uses PeerJS
    /// (WebRTC data channels, signalling via the free PeerJS cloud broker). Elsewhere (editor, Windows) Supported is false
    /// and only simulated phones can be added. Poll-based: PartySession calls Pump() once per frame.
    ///
    /// Reconnects: when a phone drops, PlayerLeft fires and the player leaves <see cref="Players"/>, but the PartyPlayer
    /// object is remembered for 90 s. The page gives a returning phone its old id (it keys on a per-phone pid kept in
    /// the phone's localStorage), so if a join with that id arrives in the window, the SAME object comes back (same id,
    /// colour, wins and character, even under a new name) and PlayerJoined fires again, so anything holding the
    /// reference (RemotePlayerInput, a Participant) simply resumes. Matching is by id only: a different phone that
    /// happens to use the same name is a new player. Tap counters stay monotonic across the reconnect.
    /// </summary>
    public static class PartyBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int OCCParty_Available();
        [DllImport("__Internal")] static extern void OCCParty_Host();
        [DllImport("__Internal")] static extern void OCCParty_Stop();
        [DllImport("__Internal")] static extern string OCCParty_Info();
        [DllImport("__Internal")] static extern string OCCParty_Poll();
        [DllImport("__Internal")] static extern void OCCParty_Send(int id, string json);
        [DllImport("__Internal")] static extern void OCCParty_Broadcast(string json);
#endif

        /// <summary>True on WebGL builds whose page provides window.OCCParty (the OCC template). False in the editor,
        /// on Windows/mobile builds, and on a WebGL build made with another template.</summary>
        public static bool Supported
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (supportedChecked == 0)
                {
                    int ok = 0;
                    try { ok = OCCParty_Available(); } catch { ok = 0; }
                    supportedChecked = ok != 0 ? 1 : 2;
                    if (ok == 0) Debug.LogWarning("[OCC Party] window.OCCParty not found on this page (not the OCC WebGL template); party mode is off.");
                }
                return supportedChecked == 1;
#else
                return false;
#endif
            }
        }

        public static bool IsHosting { get; private set; }
        public static string RoomCode { get; private set; } = "";   // 4 letters, e.g. "KMPT"
        public static string JoinUrl { get; private set; } = "";    // full URL encoded into the QR code (page URL + "#join=CODE")
        /// <summary>"off" | "connecting" | "ready" | "error: ..." on the web. Where Supported is false, StartHosting sets
        /// "local" (simulated phones only; RoomCode and JoinUrl are placeholders so the lobby and QR can be tested).</summary>
        public static string Status { get; private set; } = "off";
        /// <summary>True when phones (real or simulated) can join right now.</summary>
        public static bool IsReady => IsHosting && (Status == "ready" || Status == "local");
        public static readonly List<PartyPlayer> Players = new List<PartyPlayer>();
        public const int MaxPlayers = 4;

        public static event System.Action<PartyPlayer> PlayerJoined;
        public static event System.Action<PartyPlayer> PlayerLeft;
        public static event System.Action<PartyPlayer> PlayerUpdated; // name / character / ready changed
        /// <summary>RoomCode or JoinUrl changed (room opened, closed, or reopened after a broker error). Redraw the QR.</summary>
        public static event System.Action RoomChanged;

        // Slot colours: blue, red, green, yellow.
        static readonly Color32[] SlotColors =
        {
            new Color32(0x33, 0x99, 0xFF, 0xFF),
            new Color32(0xFF, 0x5A, 0x4D, 0xFF),
            new Color32(0x4D, 0xD9, 0x66, 0xFF),
            new Color32(0xFF, 0xCC, 0x33, 0xFF),
        };
        public static Color SlotColor(int slot) => SlotColors[Mathf.Clamp(slot, 0, SlotColors.Length - 1)];

        const float InfoInterval = 0.25f;     // how often Status/RoomCode are refreshed from the page
        const float GhostKeepSeconds = 90f;   // how long a dropped phone can come back as the same PartyPlayer
        // The page already retries the broker with the SAME code (so the QR stays valid). C# only forces a fresh room
        // (new code) when the page has been failing for a long time with nobody connected.
        const float ReopenAfterSeconds = 30f;
        const int MaxRetries = 3;
        const int MaxNameLength = 12;
        const int SimulatedIdBase = 1001;     // far above the page's ids, so they never clash
        const string CodeLetters = "ABCDEFGHJKLMNPRSTWXYZ"; // same alphabet as party-host.js (no I, O, Q, U, V)

        class Ghost { public PartyPlayer player; public float leftAt; }
        static readonly List<Ghost> ghosts = new List<Ghost>();
        static readonly Dictionary<PartyPlayer, string> baseNames = new Dictionary<PartyPlayer, string>();

        /// <summary>Union of every page-to-host event's fields. JsonUtility leaves absent fields untouched,
        /// so Clear() runs before every parse.</summary>
        [System.Serializable]
        class PartyEvent
        {
            public string t;
            public int id;
            public string name;
            public string @char;   // the field's real name is "char", which is what JsonUtility matches
            public float s, l;
            public int p, b, br, rc, it;
            public int ready;

            public void Clear()
            {
                t = null; id = 0; name = null; @char = null; s = 0f; l = 0f;
                p = 0; b = 0; br = 0; rc = 0; it = 0; ready = -1; // -1 = field absent
            }
        }

        [System.Serializable]
        class InfoMsg { public string status; public string code; public string joinUrl; public string error; }

        static readonly PartyEvent evt = new PartyEvent();
        static readonly InfoMsg info = new InfoMsg();
        static readonly StringBuilder scratch = new StringBuilder(256);
        static readonly List<string> eventJsons = new List<string>(16);
        static int supportedChecked;          // 0 = not yet, 1 = yes, 2 = no
        static float nextInfoAt;
        static float unhealthySince;          // 0 = ready (or not checked yet), else when the trouble started
        static int retries;
        static int nextSimId = SimulatedIdBase;
        static bool loggedMalformed;
        static int malformedCount;
        static bool loggedListenerError;

        /// <summary>How many page messages were skipped as malformed this session (only the first is logged).</summary>
        public static int MalformedCount => malformedCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsHosting = false; RoomCode = ""; JoinUrl = ""; Status = "off";
            Players.Clear(); ghosts.Clear(); baseNames.Clear(); eventJsons.Clear(); scratch.Length = 0;
            PlayerJoined = null; PlayerLeft = null; PlayerUpdated = null; RoomChanged = null;
            supportedChecked = 0; nextInfoAt = 0f; unhealthySince = 0f; retries = 0; nextSimId = SimulatedIdBase;
            loggedMalformed = false; malformedCount = 0; loggedListenerError = false;
        }

        // ---------------------------------------------------------------- hosting

        public static void StartHosting()
        {
            if (IsHosting) return;
            IsHosting = true;
            retries = 0; unhealthySince = 0f; nextInfoAt = 0f;
            if (Supported)
            {
                Status = "connecting";
#if UNITY_WEBGL && !UNITY_EDITOR
                try { OCCParty_Host(); } catch (System.Exception e) { Status = "error: " + e.Message; }
#endif
                RefreshInfo();
            }
            else
            {
                // Editor / desktop: no network. A placeholder code + URL lets the lobby and QR render for testing.
                Status = "local";
                SetRoom(RandomCode(), "");
            }
        }

        public static void StopHosting()
        {
            if (!IsHosting && Players.Count == 0) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Supported) { try { OCCParty_Stop(); } catch { } }
#endif
            IsHosting = false;
            Status = "off";
            // Copy first: a PlayerLeft listener may touch Players.
            var leaving = new List<PartyPlayer>(Players);
            Players.Clear();
            ghosts.Clear();
            baseNames.Clear();
            for (int i = 0; i < leaving.Count; i++)
            {
                leaving[i].connected = false;
                leaving[i].input.ReleaseHeld();
                Fire(PlayerLeft, leaving[i]);
            }
            SetRoom("", "");
        }

        /// <summary>Drain queued transport events (joins, leaves, input). Call once per frame. Never throws.</summary>
        public static void Pump()
        {
            if (!IsHosting) return;
            float now = Time.unscaledTime;
            try
            {
                for (int i = 0; i < Players.Count; i++)
                    if (Players[i].simulated) Players[i].lastSeen = now;
                PruneGhosts(now);
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!Supported) return;
                if (now >= nextInfoAt) { nextInfoAt = now + InfoInterval; RefreshInfo(); }
                MaybeRetry(now);
                string batch = null;
                try { batch = OCCParty_Poll(); } catch (System.Exception e) { LogMalformed("poll threw " + e.Message); }
                if (!string.IsNullOrEmpty(batch)) ProcessBatch(batch, now);
#endif
            }
            catch (System.Exception e)
            {
                // Belt and braces: a transport problem must never break the frame.
                eventJsons.Clear();
                LogMalformed("pump " + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Host to one phone. The JSON is passed through as-is. No-op for simulated phones and off the web.</summary>
        public static void Send(int playerId, string json)
        {
            if (string.IsNullOrEmpty(json) || playerId >= SimulatedIdBase) return; // simulated phones have no socket
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!Supported || !IsHosting) return;
            try { OCCParty_Send(playerId, json); } catch { }
#endif
        }

        /// <summary>Host to every connected phone. No-op off the web.</summary>
        public static void Broadcast(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!Supported || !IsHosting) return;
            try { OCCParty_Broadcast(json); } catch { }
#endif
        }

        /// <summary>Editor/desktop testing: add a fake phone (no network). Works on every platform (starts hosting if
        /// needed). Returns null when the room is full. Simulated phones are always ready and are meant to be driven by
        /// a BotBrain (their input stays zero).</summary>
        public static PartyPlayer AddSimulatedPlayer(string name)
        {
            if (Players.Count >= MaxPlayers) return null;
            if (!IsHosting) StartHosting();
            var p = new PartyPlayer
            {
                id = nextSimId++,
                simulated = true,
                ready = true,
                connected = true,
                lastSeen = Time.unscaledTime,
            };
            string baseName = CleanName(name, "Bot " + (Players.Count + 1));
            baseNames[p] = baseName;
            p.name = UniqueName(baseName, p);
            AssignSlot(p);
            Players.Add(p);
            Fire(PlayerJoined, p);
            return p;
        }

        /// <summary>Remove a player from the room (kick, or drop a simulated phone). Fires PlayerLeft. A real phone that
        /// is removed stays connected on the page, but its input and picks are ignored until it rejoins.</summary>
        public static void RemovePlayer(int playerId)
        {
            int i = IndexOf(playerId);
            if (i < 0) return;
            var p = Players[i];
            Players.RemoveAt(i);
            p.connected = false;
            p.input.ReleaseHeld();
            baseNames.Remove(p);
            Fire(PlayerLeft, p);
        }

        /// <summary>The live player with this id, or null.</summary>
        public static PartyPlayer Find(int playerId)
        {
            int i = IndexOf(playerId);
            return i >= 0 ? Players[i] : null;
        }

        /// <summary>Quote + escape a string for hand-built JSON messages (welcome roster, state msg).</summary>
        public static string JsonString(string s)
        {
            if (s == null) return "\"\"";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // ---------------------------------------------------------------- page status

        static void RefreshInfo()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string json = null;
            try { json = OCCParty_Info(); } catch { json = null; }
            if (string.IsNullOrEmpty(json)) return;
            info.status = null; info.code = null; info.joinUrl = null; info.error = null;
            try { JsonUtility.FromJsonOverwrite(json, info); }
            catch { LogMalformed("info " + Clip(json)); return; }
            string st = string.IsNullOrEmpty(info.status) ? "off" : info.status;
            string newStatus = st == "error" ? "error: " + (string.IsNullOrEmpty(info.error) ? "unknown" : info.error) : st;
            if (newStatus != Status)
            {
                Status = newStatus;
                if (st == "ready") { retries = 0; Debug.Log("[OCC Party] Room " + info.code + " open: " + info.joinUrl); }
                else if (st == "error") Debug.LogWarning("[OCC Party] " + Status);
            }
            if (st == "ready" || st == "connecting") SetRoom(info.code ?? "", info.joinUrl ?? "");
#endif
        }

        /// <summary>Last resort only. The page keeps retrying the broker with the same code on its own (its status flips
        /// between "connecting" and "error" while it does), so the QR on screen stays valid. Only when the room has not
        /// been ready for ReopenAfterSeconds, is in error right now and nobody real is connected does C# stop and
        /// reopen it (new code; the QR redraws via RoomChanged). That helps with terminal page errors (PeerJS failed to
        /// load, no code could be reserved). The lobby's manual RETRY covers the rest.</summary>
        static void MaybeRetry(float now)
        {
            if (Status == "ready") { unhealthySince = 0f; return; }
            if (unhealthySince <= 0f) { unhealthySince = now; return; }
            if (!Status.StartsWith("error", System.StringComparison.Ordinal)) return;
            if (retries >= MaxRetries || CountRealPlayers() > 0) return;
            if (now - unhealthySince < ReopenAfterSeconds) return;
            unhealthySince = now;
            retries++;
            Debug.Log("[OCC Party] Room still failing after " + ReopenAfterSeconds + " s; reopening it (attempt " + retries + "/" + MaxRetries + ")");
            Status = "connecting";
            // A fresh room restarts the page's ids at 1, so old ghosts could match a different phone: forget them.
            ghosts.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
            try { OCCParty_Stop(); OCCParty_Host(); } catch { }
#endif
        }

        static void SetRoom(string code, string url)
        {
            if (string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(code) && !Supported)
                url = "https://localhost/#join=" + code; // editor placeholder (QR testing only)
            if (code == RoomCode && url == JoinUrl) return;
            RoomCode = code; JoinUrl = url;
            var h = RoomChanged;
            if (h != null) { try { h(); } catch (System.Exception e) { LogListener(e); } }
        }

        // ---------------------------------------------------------------- events from the page

        static void ProcessBatch(string batch, float now)
        {
            SplitObjects(batch, eventJsons);
            for (int i = 0; i < eventJsons.Count; i++)
            {
                string one = eventJsons[i];
                evt.Clear();
                try { JsonUtility.FromJsonOverwrite(one, evt); }
                catch { LogMalformed(Clip(one)); continue; }
                if (string.IsNullOrEmpty(evt.t)) { LogMalformed(Clip(one)); continue; }
                switch (evt.t)
                {
                    case "join": OnJoin(now); break;
                    case "leave": OnLeave(now); break;
                    case "in": OnInput(now); break;
                    case "pick": OnPick(now); break;
                    default: break; // unknown event types are ignored (forward compatible)
                }
            }
            eventJsons.Clear();
        }

        static void OnJoin(float now)
        {
            int idx = IndexOf(evt.id);
            string baseName = CleanName(evt.name, null);
            if (idx >= 0)
            {
                // Duplicate join for a live id: treat it as an update.
                var live = Players[idx];
                live.lastSeen = now;
                if (ApplyNameAndChar(live, baseName, evt.@char)) Fire(PlayerUpdated, live);
                return;
            }
            if (Players.Count >= MaxPlayers)
            {
                // The page enforces 4 too; this catches real phones joining while simulated ones hold seats.
                Send(evt.id, "{\"t\":\"full\"}");
                return;
            }

            // Revive by id only: the page reuses an id solely for the same phone (pid), so this never hands one
            // person's colour, wins or rider to someone else, and it survives a name change.
            PartyPlayer p = null;
            for (int g = 0; g < ghosts.Count; g++)
                if (ghosts[g].player.id == evt.id) { p = ghosts[g].player; ghosts.RemoveAt(g); break; }
            bool reconnect = p != null;
            if (p == null) p = new PartyPlayer();
            p.input.Rebaseline(); // the phone's counters may restart at 0 (reload) or carry on: the first packet decides
            p.id = evt.id;
            p.connected = true;
            p.simulated = false;
            p.lastSeen = now;
            if (!reconnect) p.ready = false;
            if (baseName == null) baseName = "Player " + (Players.Count + 1);
            baseNames[p] = baseName;
            p.name = UniqueName(baseName, p);
            string ch = CleanId(evt.@char);
            if (ch != null) p.characterId = ch;
            AssignSlot(p);
            Players.Add(p);
            Debug.Log("[OCC Party] " + (reconnect ? "Reconnected: " : "Joined: ") + p.name + " (id " + p.id + ", " + (p.characterId ?? "no character") + ")");
            Fire(PlayerJoined, p);
        }

        static void OnLeave(float now)
        {
            int idx = IndexOf(evt.id);
            if (idx < 0) return;
            var p = Players[idx];
            Players.RemoveAt(idx);
            p.connected = false;
            p.input.ReleaseHeld();
            baseNames.Remove(p);
            // Remember it for a reconnect with the same id (replace any older ghost with that id).
            for (int g = ghosts.Count - 1; g >= 0; g--) if (ghosts[g].player.id == p.id) ghosts.RemoveAt(g);
            ghosts.Add(new Ghost { player = p, leftAt = now });
            Debug.Log("[OCC Party] Left: " + p.name + " (id " + p.id + ")");
            Fire(PlayerLeft, p);
        }

        static void OnInput(float now)
        {
            int idx = IndexOf(evt.id);
            if (idx < 0) return; // unknown or removed id
            var p = Players[idx];
            p.lastSeen = now;
            var inp = p.input;
            inp.steer = Clamp1(evt.s);
            inp.lean = Clamp1(evt.l);
            inp.push = evt.p != 0;
            inp.brake = evt.b != 0;
            inp.ApplyRawCounters(evt.br, evt.rc, evt.it); // monotonic: a phone restarting at 0 is never a tap
        }

        static void OnPick(float now)
        {
            int idx = IndexOf(evt.id);
            if (idx < 0) return;
            var p = Players[idx];
            p.lastSeen = now;
            bool changed = ApplyNameAndChar(p, CleanName(evt.name, null), evt.@char);
            if (evt.ready >= 0)
            {
                bool r = evt.ready != 0;
                if (r != p.ready) { p.ready = r; changed = true; }
            }
            if (changed) Fire(PlayerUpdated, p);
        }

        static bool ApplyNameAndChar(PartyPlayer p, string baseName, string rawChar)
        {
            bool changed = false;
            if (baseName != null)
            {
                string old;
                if (!baseNames.TryGetValue(p, out old) || old != baseName)
                {
                    baseNames[p] = baseName;
                    string unique = UniqueName(baseName, p);
                    if (unique != p.name) { p.name = unique; changed = true; }
                }
            }
            string ch = CleanId(rawChar);
            if (ch != null && ch != p.characterId) { p.characterId = ch; changed = true; }
            return changed;
        }

        // ---------------------------------------------------------------- helpers

        static int IndexOf(int id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].id == id) return i;
            return -1;
        }

        static int CountRealPlayers()
        {
            int n = 0;
            for (int i = 0; i < Players.Count; i++) if (!Players[i].simulated) n++;
            return n;
        }

        /// <summary>Keep the player's old slot if it is free (a reconnect has its colour set already), else take the
        /// lowest free one. Call before adding the player to Players.</summary>
        static void AssignSlot(PartyPlayer p)
        {
            bool hadSlot = p.color != Color.white && p.slot >= 0 && p.slot < SlotColors.Length;
            if (!hadSlot || SlotTaken(p.slot, p))
            {
                p.slot = 0;
                for (int s = 0; s < SlotColors.Length; s++) if (!SlotTaken(s, p)) { p.slot = s; break; }
            }
            p.color = SlotColor(p.slot);
        }

        static bool SlotTaken(int slot, PartyPlayer except)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i] != except && Players[i].slot == slot) return true;
            return false;
        }

        static void PruneGhosts(float now)
        {
            for (int g = ghosts.Count - 1; g >= 0; g--)
                if (now - ghosts[g].leftAt > GhostKeepSeconds) ghosts.RemoveAt(g);
        }

        /// <summary>Printable ASCII only (the UI font has no emoji or accents), trimmed, max 12 chars. Fallback when empty.</summary>
        static string CleanName(string raw, string fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            scratch.Length = 0;
            for (int i = 0; i < raw.Length && scratch.Length < MaxNameLength; i++)
            {
                char c = raw[i];
                // printable ASCII only, and no '<' / '>': uGUI Text parses rich text, so a phone named "<size=300>"
                // would blow up the lobby rows, name tags and results screen
                if (c >= 32 && c <= 126 && c != '<' && c != '>') scratch.Append(c);
            }
            string s = scratch.ToString().Trim();
            scratch.Length = 0;
            return s.Length > 0 ? s : fallback;
        }

        /// <summary>Character ids are short ASCII tokens like "C04". Null when empty or junk.</summary>
        static string CleanId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            scratch.Length = 0;
            for (int i = 0; i < raw.Length && scratch.Length < 32; i++)
            {
                char c = raw[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-') scratch.Append(c);
            }
            string s = scratch.ToString();
            scratch.Length = 0;
            return s.Length > 0 ? s : null;
        }

        /// <summary>Two phones both called "Sam" become "Sam" and "Sam 2" (so nameplates and results stay readable).</summary>
        static string UniqueName(string baseName, PartyPlayer self)
        {
            if (!NameTaken(baseName, self)) return baseName;
            for (int n = 2; n < 10; n++)
            {
                string candidate = baseName + " " + n;
                if (!NameTaken(candidate, self)) return candidate;
            }
            return baseName + " " + self.id;
        }

        static bool NameTaken(string name, PartyPlayer self)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i] != self && Players[i].name == name) return true;
            return false;
        }

        static string RandomCode()
        {
            var c = new char[4];
            for (int i = 0; i < 4; i++) c[i] = CodeLetters[Random.Range(0, CodeLetters.Length)];
            return new string(c);
        }

        static float Clamp1(float v) => float.IsNaN(v) ? 0f : Mathf.Clamp(v, -1f, 1f);

        /// <summary>
        /// Split a JSON array of objects into one string per top-level object, so a single malformed event only loses
        /// itself. String-aware (quotes and escapes). Outside strings, bare true/false become 1/0 so JsonUtility can
        /// read them into the int fields whichever form the page sends. A lone object (no array) also works.
        /// </summary>
        static void SplitObjects(string json, List<string> outList)
        {
            outList.Clear();
            int depth = 0, baseDepth = -1;
            bool inStr = false, esc = false, capturing = false;
            scratch.Length = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (baseDepth < 0)
                {
                    if (c == '[') { baseDepth = 1; depth = 1; continue; }
                    if (c != '{') continue; // leading whitespace or junk
                    baseDepth = 0; depth = 0;
                }
                if (inStr)
                {
                    if (capturing) scratch.Append(c);
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                    continue;
                }
                if (c == '"') { inStr = true; if (capturing) scratch.Append(c); continue; }
                if (c == '{' || c == '[')
                {
                    if (c == '{' && depth == baseDepth) { capturing = true; scratch.Length = 0; }
                    depth++;
                    if (capturing) scratch.Append(c);
                    continue;
                }
                if (c == '}' || c == ']')
                {
                    if (capturing) scratch.Append(c);
                    depth--;
                    if (capturing && depth == baseDepth) { outList.Add(scratch.ToString()); scratch.Length = 0; capturing = false; }
                    if (depth < baseDepth || (baseDepth == 0 && depth == 0)) break; // end of the outer array / lone object
                    continue;
                }
                if (!capturing) continue;
                if (c == 't' && string.CompareOrdinal(json, i, "true", 0, 4) == 0) { scratch.Append('1'); i += 3; continue; }
                if (c == 'f' && string.CompareOrdinal(json, i, "false", 0, 5) == 0) { scratch.Append('0'); i += 4; continue; }
                scratch.Append(c);
            }
            if (capturing) LogMalformed("truncated " + Clip(scratch.ToString()));
            scratch.Length = 0;
        }

        static void Fire(System.Action<PartyPlayer> handler, PartyPlayer p)
        {
            if (handler == null) return;
            try { handler(p); } catch (System.Exception e) { LogListener(e); }
        }

        static void LogListener(System.Exception e)
        {
            if (loggedListenerError) return;
            loggedListenerError = true;
            Debug.LogWarning("[OCC Party] A party event listener threw (logged once): " + e);
        }

        static void LogMalformed(string what)
        {
            malformedCount++;
            if (loggedMalformed) return;
            loggedMalformed = true;
            Debug.LogWarning("[OCC Party] Skipped a malformed party message (logged once, later ones are skipped silently): " + what);
        }

        static string Clip(string s) => s == null ? "null" : (s.Length > 160 ? s.Substring(0, 160) + "..." : s);
    }
}
