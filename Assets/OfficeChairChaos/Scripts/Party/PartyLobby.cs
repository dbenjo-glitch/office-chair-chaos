using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OCC
{
    /// <summary>
    /// OWNER: party-lobby workstream. The shared-screen lobby (code-built uGUI, lives on GameRoot's current screen and
    /// dies with it): huge room code + QR on the left, the 4 seats, mode picker, "bots fill empty seats" and START on
    /// the right. Off the web (editor / Windows) the QR box explains that party mode runs in the web version and offers
    /// ADD TEST PHONE, which adds simulated phones so the whole flow can be tested without a network.
    /// Laid out on the 1920x1080 reference canvas inside one 1820x940 block that FitToScreen shrinks on short screens.
    /// </summary>
    public class PartyLobby : MonoBehaviour
    {
        PartySession session;
        System.Action<GameMode> onStart;
        System.Action onBack;

        Text codeText, codeCap, statusText, captionText, startNote, botsLabel, qrMissing;
        RawImage qrImage;
        GameObject qrBox, offlineBox, retryBtn;
        Button startBtn, botsBtn;
        Texture2D qrTex;
        string qrFor;                      // JoinUrl the current texture encodes
        readonly Image[] modeImgs = new Image[3];
        static readonly GameMode[] Modes = { GameMode.Race, GameMode.HotSeat, GameMode.Joust };
        float nextRefresh;

        class Seat { public Image bg, swatch; public Text name, character, ready, wins; }
        readonly Seat[] seats = new Seat[PartyBridge.MaxPlayers];

        static readonly Color SeatEmpty = new Color(1, 1, 1, 0.06f);
        static readonly Color SeatFull = new Color(1, 1, 1, 0.14f);
        static readonly Color Dim = new Color(0.8f, 0.82f, 0.88f);

        public static PartyLobby Build(RectTransform screen, PartySession session, System.Action<GameMode> onStart, System.Action onBack)
        {
            var lobby = screen.gameObject.AddComponent<PartyLobby>();
            lobby.session = session;
            lobby.onStart = onStart;
            lobby.onBack = onBack;
            lobby.BuildUi(screen);
            lobby.Refresh();
            return lobby;
        }

        void OnDestroy()
        {
            if (qrTex) Destroy(qrTex);
        }

        void BuildUi(RectTransform screen)
        {
            var root = UIKit.Rect("PartyLobby", screen).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1820, 940));
            FitToScreen.Add(root, new Vector2(1860, 980));

            // ---------------------------------------------------------- left: code + QR
            var left = UIKit.Rect("Left", root).Place(new Vector2(0, 1), Vector2.zero, new Vector2(760, 940));
            var head = UIKit.Label(left, "PARTY MODE", 60, UIKit.Accent, TextAnchor.UpperLeft);
            head.rectTransform.Place(new Vector2(0, 1), new Vector2(10, 0), new Vector2(740, 74));
            codeCap = UIKit.Label(left, "ROOM CODE", 28, Dim, TextAnchor.UpperLeft);
            codeCap.rectTransform.Place(new Vector2(0, 1), new Vector2(14, -82), new Vector2(400, 36));
            codeText = UIKit.Label(left, "----", 150, Color.white, TextAnchor.UpperLeft);
            codeText.rectTransform.Place(new Vector2(0, 1), new Vector2(6, -112), new Vector2(740, 170));
            codeText.GetComponent<Shadow>().effectDistance = new Vector2(5, -5);

            // QR on a white card (scanners want a light quiet zone even when the texture has one)
            var card = UIKit.Img(left, Color.white, null, "QrCard");
            card.rectTransform.Place(new Vector2(0, 1), new Vector2(10, -296), new Vector2(420, 420));
            qrBox = card.gameObject;
            var qrGo = UIKit.Rect("Qr", card.transform).Stretch(10);
            qrImage = qrGo.gameObject.AddComponent<RawImage>();
            qrImage.raycastTarget = false;
            qrImage.enabled = false;
            qrMissing = UIKit.Label(card.transform, "Opening the room...", 30, UIKit.Ink);
            qrMissing.rectTransform.Stretch(20); UIKit.NoShadow(qrMissing);

            // offline (editor / desktop): explain + test phones, in place of the QR
            var off = UIKit.Img(left, new Color(1, 1, 1, 0.08f), null, "Offline");
            off.rectTransform.Place(new Vector2(0, 1), new Vector2(10, -296), new Vector2(740, 420));
            offlineBox = off.gameObject;
            // A WebGL page without the OCC party page around it (e.g. Unity Play, which wraps the build in its own
            // frame) is still "the web version", so say what is actually missing there (lead check Nov 5).
            string offMsg = Application.platform == RuntimePlatform.WebGLPlayer
                ? "Phones can't join on this site: it runs the game without the party page.\nHost from the Office Chair Chaos party link instead, then friends scan the QR code.\n\nHere you can add test phones (driven by bots) to try the flow."
                : "Party mode runs in the web version.\nOpen the game link on a laptop or TV, then friends scan the QR code with their phones.\n\nHere you can add test phones (driven by bots) to try the flow.";
            var offText = UIKit.Label(off.transform, offMsg, 30, Color.white, TextAnchor.UpperLeft);
            offText.rectTransform.Place(new Vector2(0, 1), new Vector2(24, -20), new Vector2(692, 270));
            var add = UIKit.Button(off.transform, "ADD TEST PHONE", UIKit.Accent2, AddTestPhone, 38, Color.white);
            ((RectTransform)add.transform).Place(new Vector2(0, 0), new Vector2(24, 24), new Vector2(440, 100));

            captionText = UIKit.Label(left, "", 28, Color.white, TextAnchor.UpperLeft);
            captionText.rectTransform.Place(new Vector2(0, 1), new Vector2(14, -732), new Vector2(740, 120));
            statusText = UIKit.Label(left, "", 26, UIKit.Accent, TextAnchor.UpperLeft);
            statusText.rectTransform.Place(new Vector2(0, 1), new Vector2(14, -858), new Vector2(520, 70));
            var retry = UIKit.Button(left, "RETRY", UIKit.Paper, Retry, 30);
            ((RectTransform)retry.transform).Place(new Vector2(0, 1), new Vector2(540, -850), new Vector2(200, 76));
            retryBtn = retry.gameObject;

            // ---------------------------------------------------------- right: seats, mode, start
            var right = UIKit.Img(root, UIKit.Panel, null, "Right");
            right.rectTransform.Place(new Vector2(1, 1), Vector2.zero, new Vector2(1010, 940));
            var rt = right.rectTransform;
            UIKit.Label(rt, "PLAYERS", 34, UIKit.Accent2, TextAnchor.UpperLeft).rectTransform.Place(new Vector2(0, 1), new Vector2(30, -18), new Vector2(600, 44));
            for (int i = 0; i < seats.Length; i++)
            {
                var s = new Seat();
                s.bg = UIKit.Img(rt, SeatEmpty, null, "Seat" + i);
                s.bg.rectTransform.Place(new Vector2(0, 1), new Vector2(24, -70 - i * 112), new Vector2(962, 102));
                s.swatch = UIKit.Img(s.bg.transform, Color.white, null, "Swatch");
                s.swatch.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(22, 78));
                s.name = UIKit.Label(s.bg.transform, "", 40, Color.white, TextAnchor.UpperLeft);
                // columns (seat is 962 wide): name/character x 52-502, status x 512-792, wins x 804-944
                s.name.rectTransform.Place(new Vector2(0, 1), new Vector2(52, -8), new Vector2(450, 50));
                s.character = UIKit.Label(s.bg.transform, "", 26, Dim, TextAnchor.LowerLeft);
                s.character.rectTransform.Place(new Vector2(0, 0), new Vector2(52, 8), new Vector2(450, 36));
                s.character.horizontalOverflow = HorizontalWrapMode.Overflow; // open-seat hints run under the empty status column
                s.ready = UIKit.Label(s.bg.transform, "", 30, UIKit.Good, TextAnchor.MiddleRight);
                s.ready.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-170, 0), new Vector2(280, 50));
                s.ready.horizontalOverflow = HorizontalWrapMode.Overflow; // never break "RECONNECTING" mid-word
                s.wins = UIKit.Label(s.bg.transform, "", 30, UIKit.Accent, TextAnchor.MiddleRight);
                s.wins.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(140, 50));
                seats[i] = s;
            }

            UIKit.Label(rt, "MODE", 34, UIKit.Accent2, TextAnchor.UpperLeft).rectTransform.Place(new Vector2(0, 1), new Vector2(30, -526), new Vector2(400, 44));
            string[] names = { "RACE", "HOT SEAT", "JOUST" };
            for (int i = 0; i < 3; i++)
            {
                var m = Modes[i];
                var b = UIKit.Button(rt, names[i], UIKit.Paper, () => { session.mode = m; Refresh(); }, 38);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(24 + i * 324, -574), new Vector2(306, 96));
                modeImgs[i] = b.GetComponent<Image>();
            }

            botsBtn = UIKit.Button(rt, "", UIKit.Paper, () => { session.botsFill = !session.botsFill; Refresh(); }, 32);
            ((RectTransform)botsBtn.transform).Place(new Vector2(0, 1), new Vector2(24, -690), new Vector2(560, 84));
            botsLabel = botsBtn.GetComponentInChildren<Text>();

            var back = UIKit.Button(rt, "BACK", UIKit.Paper, () => onBack?.Invoke(), 40);
            ((RectTransform)back.transform).Place(new Vector2(0, 0), new Vector2(24, 24), new Vector2(240, 110));
            startNote = UIKit.Label(rt, "", 26, Dim, TextAnchor.MiddleRight);
            startNote.rectTransform.Place(new Vector2(1, 0), new Vector2(-24, 162), new Vector2(380, 72)); // above START, right of the bots toggle
            startBtn = UIKit.Button(rt, "START", UIKit.Accent, StartPressed, 60);
            ((RectTransform)startBtn.transform).Place(new Vector2(1, 0), new Vector2(-24, 24), new Vector2(420, 130));
        }

        void AddTestPhone()
        {
            int n = PartyBridge.Players.Count + 1;
            if (PartyBridge.AddSimulatedPlayer("Test " + n) == null) Sfx.Play2D("thud", 0.4f);
            Refresh();
        }

        void Retry()
        {
            PartyBridge.StopHosting();
            PartyBridge.StartHosting();
            qrFor = null;
            Refresh();
        }

        void StartPressed()
        {
            if (PartySession.ConnectedCount() == 0) return;
            onStart?.Invoke(session.mode);
        }

        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        /// <summary>Re-read the room and seats (5x per second; Text.text ignores unchanged strings).</summary>
        void Refresh()
        {
            if (!session) return;
            bool web = PartyBridge.Supported;
            string code = PartyBridge.RoomCode;
            codeText.text = string.IsNullOrEmpty(code) ? "----" : code;
            // off the web the placeholder code means nothing to anyone: show a plain "TEST ROOM" header instead
            codeCap.gameObject.SetActive(web);
            if (!web) codeText.text = "TEST ROOM";
            codeText.fontSize = web ? 150 : 96;

            // QR: rebuilt only when the join URL changes (room opened / reopened)
            string url = PartyBridge.JoinUrl;
            if (url != qrFor)
            {
                qrFor = url;
                if (qrTex) { Destroy(qrTex); qrTex = null; }
                if (!string.IsNullOrEmpty(url))
                {
                    try { qrTex = QrCode.Encode(url, 8, 4); }
                    catch (System.Exception e) { Debug.LogWarning("[OCC Party] QR encode failed: " + e.Message); qrTex = null; }
                }
                qrImage.texture = qrTex;
                qrImage.enabled = qrTex != null;
                qrMissing.gameObject.SetActive(qrTex == null);
            }
            if (qrTex == null)
                qrMissing.text = string.IsNullOrEmpty(url) ? "Opening the room..." : "QR code not available.\nUse the room code.";
            qrBox.SetActive(web);
            offlineBox.SetActive(!web);

            string shortUrl = ShortUrl(url);
            string codeHint = string.IsNullOrEmpty(code) ? "" : " (room code " + code + ")";
            if (!web) captionText.text = Application.platform == RuntimePlatform.WebGLPlayer ? "Test phones join instantly. Real phones need the party link." : "Test phones join instantly. Real phones need the web version.";
            else if (IsLocalOnly(url)) captionText.text = "Phones cannot reach localhost. Open this page at your PC's IP address (http://<PC IP>:port) to host.";
            else if (!Typeable(shortUrl)) captionText.text = "Scan the QR code with your phone camera to join" + codeHint + ".";
            else captionText.text = "Scan to join, or open " + shortUrl + " on your phone and enter the code.";
            captionText.fontSize = 28;

            string st = PartyBridge.Status ?? "";
            bool error = st.StartsWith("error");
            statusText.color = error ? UIKit.Danger : UIKit.Accent;
            statusText.text = !web ? "" : error ? "Could not open the room. Check the internet connection." : st == "ready" ? "Room open - phones can join" : "Opening the room...";
            retryBtn.SetActive(web && error);

            // seats
            var players = PartyBridge.Players;
            int connected = 0, ready = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                var s = seats[i];
                var p = i < players.Count ? players[i] : null;
                if (p != null)
                {
                    if (p.connected) { connected++; if (p.ready) ready++; }
                    s.bg.color = SeatFull;
                    s.swatch.color = p.color;
                    s.swatch.enabled = true;
                    s.name.color = p.color;
                    s.name.text = p.name;
                    string ch = PartySession.CharacterLabel(p);
                    if (PartySession.CharacterTaken(p)) ch += " (taken - random)";
                    else if (p.simulated) ch += "  (test phone)";
                    s.character.text = ch;
                    s.ready.text = !p.connected ? "RECONNECTING" : p.ready ? "READY" : "PICKING";
                    s.ready.color = !p.connected ? UIKit.Danger : p.ready ? UIKit.Good : Dim;
                    s.wins.text = p.wins == 1 ? "1 WIN" : p.wins + " WINS";
                }
                else
                {
                    s.bg.color = SeatEmpty;
                    s.swatch.enabled = false;
                    s.name.color = Dim;
                    s.name.text = "Open seat";
                    s.character.text = SeatHint();
                    s.ready.text = "";
                    s.wins.text = "";
                }
            }

            for (int i = 0; i < 3; i++)
                if (modeImgs[i]) modeImgs[i].color = Modes[i] == session.mode ? UIKit.Accent : UIKit.Paper;
            botsLabel.text = "BOTS FILL EMPTY SEATS: " + (session.botsFill ? "ON" : "OFF");

            startBtn.interactable = connected > 0;
            if (connected == 0) startNote.text = web ? "Waiting for a phone to join" : "Add a test phone to start";
            else if (session.mode == GameMode.Joust && connected > 2) startNote.text = "Joust is 1v1: the two with the fewest jousts ride";
            else if (session.mode == GameMode.Joust && connected == 1) startNote.text = "1 player: you joust a bot";
            else startNote.text = ready + " of " + connected + " ready";
        }

        string SeatHint()
        {
            if (session.mode == GameMode.Joust) return "Joust is 1v1 - others wait their turn";
            return session.botsFill ? "A bot rides here if nobody joins" : "Scan the QR code to take this seat";
        }

        /// <summary>
        /// Worth printing for people to type: short, and no long opaque path segment (the Unity Play iframe URL is
        /// play.unity3dusercontent.com/webgl/&lt;guid&gt;, which nobody can type, so only the QR is offered there).
        /// </summary>
        static bool Typeable(string shortUrl)
        {
            if (string.IsNullOrEmpty(shortUrl) || shortUrl.Length > 36) return false;
            foreach (var seg in shortUrl.Split('/')) if (seg.Length > 20) return false;
            return true;
        }

        /// <summary>True when the host page was opened on this machine only (localhost / loopback / a file), so the QR
        /// would send phones to an address they cannot reach.</summary>
        static bool IsLocalOnly(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            string u = url.ToLowerInvariant();
            return u.StartsWith("file:") || u.Contains("//localhost") || u.Contains("//127.") || u.Contains("//[::1]") || u.Contains("//0.0.0.0");
        }

        /// <summary>The page URL for humans to type: no scheme, no ?query, no #join fragment, no trailing slash.</summary>
        static string ShortUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            int hash = url.IndexOf('#');
            if (hash >= 0) url = url.Substring(0, hash);
            int query = url.IndexOf('?');
            if (query >= 0) url = url.Substring(0, query);
            if (url.StartsWith("https://")) url = url.Substring(8);
            else if (url.StartsWith("http://")) url = url.Substring(7);
            if (url.EndsWith("/index.html")) url = url.Substring(0, url.Length - 10);
            if (url.EndsWith("/")) url = url.Substring(0, url.Length - 1);
            return url;
        }
    }
}
