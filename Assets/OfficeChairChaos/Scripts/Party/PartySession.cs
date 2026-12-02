using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// OWNER: party-lobby workstream. One Jackbox-style party (room open -> lobby -> matches -> lobby ...). Lives on a
    /// child of GameRoot from "PARTY MODE" until the host leaves the lobby. Every frame it pumps PartyBridge; it sends
    /// each phone a `welcome` (id, colour, character roster, room code) on every (re)join, a `state` line a few times per second
    /// (phase, mode, a short status like "2nd - Lap 2/3", held item, ejected) and a `buzz` when that phone's rider is
    /// thrown off. It also keeps the session settings (mode, bots fill) and the session-only joust rotation.
    /// Works with unscaled time so a paused host still keeps phones informed.
    /// </summary>
    [DefaultExecutionOrder(-100)] // pump the phones before RemotePlayerInput / BotBrain read input this frame
    public class PartySession : MonoBehaviour
    {
        public static PartySession Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        /// <summary>Lobby settings (session only, not saved).</summary>
        public GameMode mode = GameMode.Race;
        public bool botsFill = true;

        const float StateInterval = 0.25f;   // state line cadence per phone
        const float StateKeepAlive = 1f;     // resend an unchanged state at least this often
        const int BuzzEjectMs = 220;

        MatchBase match;                     // the party match being played (null in the lobby)
        string lastResultLine;               // "Winner: Sam" after a match, shown in the lobby until the next one
        float nextStateAt;
        string rosterJson;
        // Phones that got a welcome for their current connection. A reconnect brings the SAME PartyPlayer back with
        // the SAME id (PartyBridge revives it by the phone's pid), so this is cleared on PlayerJoined / PlayerLeft
        // rather than keyed on the id. (A silent connection swap inside the page is answered by the page itself,
        // which replays the last welcome, and never reaches C#.)
        readonly HashSet<PartyPlayer> welcomed = new HashSet<PartyPlayer>();
        readonly Dictionary<PartyPlayer, string> lastState = new Dictionary<PartyPlayer, string>();
        readonly Dictionary<PartyPlayer, float> lastStateAt = new Dictionary<PartyPlayer, float>();
        readonly Dictionary<PartyPlayer, int> joustPlays = new Dictionary<PartyPlayer, int>();
        readonly List<KeyValuePair<Occupant, System.Action<Occupant>>> ejectHooks = new List<KeyValuePair<Occupant, System.Action<Occupant>>>();
        readonly List<Participant> standings = new List<Participant>();
        readonly StringBuilder sb = new StringBuilder(256);

        /// <summary>The running session, created (and hosting started) on first use.</summary>
        public static PartySession Ensure(Transform parent)
        {
            if (Instance) return Instance;
            var go = new GameObject("PartySession");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<PartySession>();
            return Instance;
        }

        /// <summary>Leave party mode: closes the room (phones get disconnected) and destroys the session.</summary>
        public static void End()
        {
            if (!Instance) { PartyBridge.StopHosting(); return; }
            var s = Instance;
            s.UnbindMatch();
            PartyBridge.StopHosting();
            Instance = null;
            Destroy(s.gameObject);
        }

        void Awake()
        {
            // The host tab must keep simulating while phones connect / the TV tab is in the background.
            prevRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            PartyBridge.PlayerJoined += OnPlayerJoinedOrLeft;
            PartyBridge.PlayerLeft += OnPlayerJoinedOrLeft;
            PartyBridge.StartHosting();
        }

        void OnDestroy()
        {
            PartyBridge.PlayerJoined -= OnPlayerJoinedOrLeft;
            PartyBridge.PlayerLeft -= OnPlayerJoinedOrLeft;
            UnbindMatch();
            Application.runInBackground = prevRunInBackground; // solo keeps the build's own setting
            if (Instance == this) Instance = null;
        }

        bool prevRunInBackground;

        /// <summary>A join (first time or a reconnect) or a leave: the next Update sends a fresh welcome + state.</summary>
        void OnPlayerJoinedOrLeft(PartyPlayer p)
        {
            if (p == null) return;
            welcomed.Remove(p);
            lastState.Remove(p);
            nextStateAt = 0f;
        }

        void Update()
        {
            PartyBridge.Pump();
            var players = PartyBridge.Players;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                // test phones never pick: give them a free character so the lobby list and the match have one
                if (p.simulated && !IsValidCharacter(p.characterId)) p.characterId = FreeCharacterFor(p);
                // welcome once per connection: the set entry is cleared on every join / leave event (reconnects too)
                if (!p.simulated && p.connected && !welcomed.Contains(p))
                {
                    welcomed.Add(p);
                    SendWelcome(p);
                    lastState.Remove(p); // force a fresh state line right away
                    nextStateAt = 0f;
                }
            }
            if (Time.unscaledTime >= nextStateAt)
            {
                nextStateAt = Time.unscaledTime + StateInterval;
                SendStates();
            }
        }

        // ------------------------------------------------------------------ match binding

        /// <summary>GameRoot calls this right after a party match began: hooks ejection buzzes and the state feed.</summary>
        public void BindMatch(MatchBase m)
        {
            UnbindMatch();
            match = m;
            lastResultLine = null;
            if (m == null) return;
            foreach (var p in m.participants)
            {
                if (p.partyPlayer == null || p.Occ == null) continue;
                var pp = p;
                System.Action<Occupant> h = o => OnRiderEjected(pp);
                p.Occ.Ejected += h;
                ejectHooks.Add(new KeyValuePair<Occupant, System.Action<Occupant>>(p.Occ, h));
            }
            nextStateAt = 0f;
        }

        public void UnbindMatch()
        {
            foreach (var kv in ejectHooks) if (kv.Key) kv.Key.Ejected -= kv.Value;
            ejectHooks.Clear();
            match = null;
            nextStateAt = 0f;
        }

        /// <summary>Called on a party result: the winner's phone gets a win on the party scoreboard.</summary>
        public void RecordResult(MatchResult r)
        {
            if (r == null) return;
            var w = r.winner;
            if (w != null && w.partyPlayer != null)
            {
                w.partyPlayer.wins++;
                lastResultLine = "Last game: " + w.partyPlayer.name + " won";
            }
            else if (w != null) lastResultLine = "Last game: " + w.name + " won";
            else lastResultLine = r.draw ? "Last game: a draw" : null;
            if (match != null)
                foreach (var p in match.participants)
                    if (p.partyPlayer != null && !p.partyPlayer.simulated)
                        PartyBridge.Send(p.partyPlayer.id, p == w ? "{\"t\":\"buzz\",\"ms\":400}" : "{\"t\":\"buzz\",\"ms\":80}");
            nextStateAt = 0f;
        }

        void OnRiderEjected(Participant p)
        {
            if (match == null || match.Phase != MatchPhase.Running) return;
            var pp = p.partyPlayer;
            if (pp == null || pp.simulated || !pp.connected) return;
            PartyBridge.Send(pp.id, "{\"t\":\"buzz\",\"ms\":" + BuzzEjectMs + "}");
            lastState.Remove(pp); // push the "ejected" flag now rather than at the next tick
            nextStateAt = 0f;
        }

        // ------------------------------------------------------------------ who plays

        /// <summary>Connected phones in join order (real and simulated).</summary>
        public static int ConnectedCount()
        {
            int n = 0;
            var players = PartyBridge.Players;
            for (int i = 0; i < players.Count; i++) if (players[i].connected) n++;
            return n;
        }

        /// <summary>
        /// The phones that ride in the next match of this mode. Race / Hot Seat: everyone (max 4). Joust: the two with
        /// the fewest jousts this session (ties broken at random), and their joust count goes up.
        /// </summary>
        public List<PartyPlayer> PickPlayers(GameMode m)
        {
            var list = new List<PartyPlayer>();
            var players = PartyBridge.Players;
            for (int i = 0; i < players.Count && list.Count < PartyBridge.MaxPlayers; i++)
                if (players[i].connected) list.Add(players[i]);
            if (m != GameMode.Joust || list.Count <= 2)
            {
                if (m == GameMode.Joust) foreach (var p in list) joustPlays[p] = JoustPlays(p) + 1;
                return list;
            }
            // shuffle first so equal counts are a fair coin flip, then a stable sort by plays
            for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = list[i]; list[i] = list[j]; list[j] = t; }
            var sorted = new List<PartyPlayer>(list.Count);
            foreach (var p in list)
            {
                int k = sorted.Count;
                while (k > 0 && JoustPlays(sorted[k - 1]) > JoustPlays(p)) k--;
                sorted.Insert(k, p);
            }
            sorted.RemoveRange(2, sorted.Count - 2);
            foreach (var p in sorted) joustPlays[p] = JoustPlays(p) + 1;
            return sorted;
        }

        public int JoustPlays(PartyPlayer p) => p != null && joustPlays.TryGetValue(p, out int n) ? n : 0;

        /// <summary>The phone chose RANDOM (it sends char "random", deliberately not a roster id).</summary>
        public static bool IsRandomPick(string id) => id == "random";

        static bool IsValidCharacter(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var chars = ContentRegistry.Instance.characters;
            for (int i = 0; i < chars.Count; i++) if (chars[i] && chars[i].id == id) return true;
            return false;
        }

        /// <summary>A character no other phone in the room is using (random among the free ones).</summary>
        static string FreeCharacterFor(PartyPlayer self)
        {
            var chars = ContentRegistry.Instance.characters;
            var free = new List<string>();
            foreach (var c in chars)
            {
                if (!c) continue;
                bool taken = false;
                foreach (var p in PartyBridge.Players) if (p != self && p.characterId == c.id) { taken = true; break; }
                if (!taken) free.Add(c.id);
            }
            if (free.Count > 0) return free[Random.Range(0, free.Count)];
            return chars.Count > 0 && chars[0] ? chars[0].id : null;
        }

        /// <summary>
        /// True when a phone earlier in the room list already holds this phone's character. At match start the
        /// earlier phone keeps it and this one rides a random free character, so the lobby and the phone say so.
        /// </summary>
        public static bool CharacterTaken(PartyPlayer self)
        {
            if (self == null || !IsValidCharacter(self.characterId)) return false; // "random" / unpicked never clashes
            var players = PartyBridge.Players;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == self) return false;
                if (p.connected && p.characterId == self.characterId) return true;
            }
            return false;
        }

        /// <summary>Display name for a phone's character, or a hint while it is still picking.</summary>
        public static string CharacterLabel(PartyPlayer p)
        {
            if (p == null) return "";
            if (IsRandomPick(p.characterId)) return "Random rider";
            if (!IsValidCharacter(p.characterId)) return "picking a character...";
            var c = ContentRegistry.Instance.Character(p.characterId);
            return c ? c.displayName : "";
        }

        // ------------------------------------------------------------------ host -> phone messages

        void SendWelcome(PartyPlayer p)
        {
            if (rosterJson == null)
            {
                sb.Length = 0;
                sb.Append('[');
                bool first = true;
                foreach (var c in ContentRegistry.Instance.characters)
                {
                    if (!c) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":").Append(PartyBridge.JsonString(c.id)).Append(",\"name\":").Append(PartyBridge.JsonString(c.displayName)).Append('}');
                }
                sb.Append(']');
                rosterJson = sb.ToString();
            }
            sb.Length = 0;
            sb.Append("{\"t\":\"welcome\",\"id\":").Append(p.id)
              .Append(",\"color\":").Append(PartyBridge.JsonString(p.ColorHex))
              .Append(",\"roster\":").Append(rosterJson)
              .Append(",\"code\":").Append(PartyBridge.JsonString(PartyBridge.RoomCode)).Append('}');
            PartyBridge.Send(p.id, sb.ToString());
        }

        void SendStates()
        {
            var players = PartyBridge.Players;
            if (players.Count == 0) return;
            if (match != null && match.Mode == GameMode.Race) BuildRaceStandings();
            float now = Time.unscaledTime;
            for (int i = 0; i < players.Count; i++)
            {
                var pp = players[i];
                if (pp.simulated || !pp.connected) continue;
                string json = BuildState(pp);
                bool changed = !lastState.TryGetValue(pp, out string prev) || prev != json;
                if (!changed && lastStateAt.TryGetValue(pp, out float at) && now - at < StateKeepAlive) continue;
                lastState[pp] = json;
                lastStateAt[pp] = now;
                PartyBridge.Send(pp.id, json);
            }
        }

        Participant RiderOf(PartyPlayer pp)
        {
            if (match == null) return null;
            var parts = match.participants;
            for (int i = 0; i < parts.Count; i++) if (parts[i].partyPlayer == pp) return parts[i];
            return null;
        }

        string BuildState(PartyPlayer pp)
        {
            string phase = "lobby", msg, item = "none";
            int ejected = 0;
            GameMode m = match != null ? match.Mode : mode;
            var me = RiderOf(pp);
            if (match == null || me == null)
            {
                if (match != null) msg = "Watching this one - you are up next";
                else if (!IsValidCharacter(pp.characterId) && !IsRandomPick(pp.characterId)) msg = "Pick a character, then press READY";
                else if (CharacterTaken(pp)) msg = CharacterLabel(pp) + " is taken - pick another or go random";
                else if (!pp.ready) msg = "Press READY when you are set";
                else msg = lastResultLine != null ? lastResultLine + ". Next: " + ModeTitle(mode) : "Waiting for the host to start " + ModeTitle(mode);
            }
            else
            {
                switch (match.Phase)
                {
                    case MatchPhase.Load:
                    case MatchPhase.Countdown: phase = "countdown"; break;
                    case MatchPhase.Running: phase = "playing"; break;
                    default: phase = "results"; break;
                }
                ejected = me.Occ != null && me.Occ.State == OccupantState.Ejected ? 1 : 0;
                var holder = ItemHolder.For(me.rig);
                if (holder)
                {
                    switch (holder.held)
                    {
                        case ItemType.PaperStack: item = "paper"; break;
                        case ItemType.Pen: item = "pen"; break;
                        case ItemType.ProteinBar: item = "protein"; break;
                        case ItemType.Leftovers: item = "leftovers"; break;
                    }
                }
                msg = phase == "countdown" ? "Get ready! You are the " + ColorName(pp.slot) + " rider"
                    : phase == "results" ? (lastResultLine ?? "Match over")
                    : RunningMessage(me, ejected != 0);
            }
            sb.Length = 0;
            sb.Append("{\"t\":\"state\",\"phase\":\"").Append(phase)
              .Append("\",\"mode\":\"").Append(ModeKey(m))
              .Append("\",\"msg\":").Append(PartyBridge.JsonString(msg))
              .Append(",\"item\":\"").Append(item)
              .Append("\",\"ejected\":").Append(ejected).Append('}');
            return sb.ToString();
        }

        string RunningMessage(Participant me, bool ejected)
        {
            if (me.eliminated) return "OUT! Watch the chaos";
            if (ejected) return "WIPEOUT! Back in a sec";
            if (me.WrongWay) return "WRONG WAY! Turn around";
            switch (match.Mode)
            {
                case GameMode.Race:
                {
                    var race = match as RaceMatch;
                    int laps = race ? race.laps : 3;
                    int place = standings.IndexOf(me) + 1;
                    if (me.finished) return "FINISHED - " + Ordinal(place);
                    int lap = Mathf.Clamp(me.lap + 1, 1, laps);
                    return Ordinal(place) + " - Lap " + lap + "/" + laps;
                }
                case GameMode.HotSeat:
                {
                    var hs = match as HotSeatMatch;
                    if (!hs || hs.Holder == null) return "Dodge the hot seat!";
                    int secs = Mathf.CeilToInt(hs.HolderTimeLeft);
                    if (hs.Holder == me) return "HOT SEAT: " + secs + "s - BUMP SOMEONE!";
                    return "Run! " + hs.Holder.name + " has it (" + secs + "s)";
                }
                case GameMode.Joust:
                {
                    Participant opp = null;
                    foreach (var p in match.participants) if (p != me) { opp = p; break; }
                    if (opp == null) return "Charge! Tap BRACE before impact";
                    return "You " + me.roundWins + " - " + opp.roundWins + " " + opp.name + ". BRACE before impact!";
                }
            }
            return "";
        }

        /// <summary>Finished riders first (by time), then by race progress. Allocation-free insertion sort.</summary>
        void BuildRaceStandings()
        {
            standings.Clear();
            foreach (var p in match.participants)
            {
                int k = standings.Count;
                while (k > 0 && Ahead(p, standings[k - 1])) k--;
                standings.Insert(k, p);
            }
        }

        static bool Ahead(Participant a, Participant b)
        {
            if (a.finished != b.finished) return a.finished;
            if (a.finished) return a.finishTime < b.finishTime;
            return a.progress > b.progress;
        }

        static string Ordinal(int n)
        {
            if (n <= 0) return "-";
            if (n % 100 >= 11 && n % 100 <= 13) return n + "th";
            switch (n % 10) { case 1: return n + "st"; case 2: return n + "nd"; case 3: return n + "rd"; default: return n + "th"; }
        }

        public static string ModeKey(GameMode m) => m == GameMode.Joust ? "Joust" : m == GameMode.HotSeat ? "HotSeat" : "Race";
        public static string ModeTitle(GameMode m) => m == GameMode.Joust ? "Chair Jousting" : m == GameMode.HotSeat ? "Hot Seat" : "Chair Racing";
        static string ColorName(int slot) => slot == 0 ? "blue" : slot == 1 ? "red" : slot == 2 ? "green" : "yellow";
    }
}
