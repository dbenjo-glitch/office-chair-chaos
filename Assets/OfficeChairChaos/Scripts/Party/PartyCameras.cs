using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OCC
{
    /// <summary>
    /// OWNER: camera workstream. Shared-screen cameras for party matches (Jackbox style: one host screen, phones as
    /// controllers).
    /// - Race: 1 human = the normal full-screen chase camera; 2 humans = left/right split (top/bottom on a portrait
    ///   screen); 3-4 humans = 2x2 grid. With 3 humans the empty 4th cell is a top-down overview of the track with
    ///   coloured rider markers and the live standings. Every view is a FollowCamera (the main one plus clones), and
    ///   PartyViewLabels draws a name tag per view (name in the player's colour, place, lap, held item, "BACK IN 2").
    /// - Joust / Hot Seat: one arena camera on the main camera that frames every active rider from above the room
    ///   (smooth zoom; it always stays above the ceiling plane, whose quads face down and are back-face culled from
    ///   above, so it never clips through it) plus a strip of player chips along the bottom.
    /// - Results: the split collapses to the full-screen main view (GameRoot's winner orbit); the arena camera hands
    ///   over to the FollowCamera orbiting the winner.
    /// Teardown destroys every extra camera and restores the main camera as Setup found it. If the match is
    /// destroyed without a Teardown call, the driver tears down by itself on the next frame.
    /// </summary>
    public static class PartyCameras
    {
        public enum LayoutKind { None, Single, SideBySide, Stacked, Grid, Arena }

        /// <summary>One on-screen view. participant is null for the overview cell.</summary>
        public sealed class View
        {
            public Participant participant;
            public Camera cam;
            public FollowCamera follow;
            /// <summary>Normalized viewport rect (0..1, origin bottom-left), same as Camera.rect.</summary>
            public Rect rect;
            public bool isMain;
            public bool isOverview;
            internal ChairMotor kickMotor;
            internal System.Action<ChairMotor> kick;
        }

        /// <summary>Unused layer that only the overview camera renders (rider markers above the ceiling).</summary>
        public const int OverviewLayer = 30;
        /// <summary>Shadows in the 2x2 grid (3-4 scene renders per frame). Off by default to protect the host's frame rate.</summary>
        public static bool GridShadows;

        public static bool Active { get; private set; }
        public static LayoutKind Layout { get; private set; }
        public static bool IsSplit => Layout == LayoutKind.SideBySide || Layout == LayoutKind.Stacked || Layout == LayoutKind.Grid;
        public static bool IsArena => Layout == LayoutKind.Arena;
        /// <summary>True once the results phase collapsed the views back to the single main camera.</summary>
        public static bool Collapsed { get; private set; }
        public static IReadOnlyList<View> Views => views;
        public static MatchBase Match => match;

        static readonly List<View> views = new List<View>(4);
        static readonly List<Participant> humans = new List<Participant>(4);
        static readonly List<Transform> markers = new List<Transform>(8);
        static readonly List<Participant> markerOwners = new List<Participant>(8);
        static MatchBase match;
        static FollowCamera mainFollow;
        static Camera mainCam;
        static GameObject root;
        static PartyArenaCamera arena;
        static PartyViewLabels labels;
        static Camera overview;
        static float markerY;
        static int lastW, lastH;

        // main camera state saved by Setup, restored by Teardown
        static Rect savedRect;
        static float savedFov, savedBaseFov, savedDistance, savedHeight;
        static int savedMask;
        static bool savedShadows, shadowsTouched;
        static bool followDisabledByUs;
        static CameraClearFlags savedClear;
        static Color savedBg;
        static bool clearTouched;
        /// <summary>Backdrop for views that look down from above the room (arena, overview): beyond the walls there is
        /// nothing but sky, so a solid ink void reads as an intentional dollhouse set instead of a broken skybox.</summary>
        static readonly Color Backdrop = new Color(0.1f, 0.1f, 0.14f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            views.Clear(); humans.Clear(); markers.Clear(); markerOwners.Clear();
            match = null; mainFollow = null; mainCam = null; root = null; arena = null; labels = null; overview = null;
            Active = false; Layout = LayoutKind.None; Collapsed = false;
            markerY = 0f; lastW = lastH = 0;
            savedRect = new Rect(0, 0, 1, 1); savedFov = savedBaseFov = 62f; savedDistance = 5.8f; savedHeight = 2.9f;
            savedMask = ~0; savedShadows = true; shadowsTouched = false; followDisabledByUs = false;
            savedClear = CameraClearFlags.Skybox; savedBg = Color.black; clearTouched = false;
            GridShadows = false;
        }

        // ------------------------------------------------------------------ public API (contract)
        public static void Setup(MatchBase match, List<Participant> humans, FollowCamera mainFollow)
        {
            if (Active || PartyCameras.root) Teardown();
            if (!match || !mainFollow) return;
            var mc = mainFollow.GetComponent<Camera>();
            if (!mc) return;
            PartyCameras.match = match; PartyCameras.mainFollow = mainFollow; mainCam = mc;
            savedRect = mc.rect; savedFov = mc.fieldOfView; savedMask = mc.cullingMask;
            savedBaseFov = mainFollow.baseFov; savedDistance = mainFollow.distance; savedHeight = mainFollow.height;
            var ud = mc.GetUniversalAdditionalCameraData();
            savedShadows = ud ? ud.renderShadows : true; shadowsTouched = false;
            savedClear = mc.clearFlags; savedBg = mc.backgroundColor; clearTouched = false;
            followDisabledByUs = false;
            Collapsed = false;

            // views order: the primary human (match.human, whose pushes GameRoot already routes to the main follow
            // camera) first, then every other human with a chair, at most 4
            var hs = PartyCameras.humans;
            hs.Clear();
            if (match.human != null && match.human.rig && humans != null && humans.Contains(match.human)) hs.Add(match.human);
            if (humans != null)
                for (int i = 0; i < humans.Count && hs.Count < 4; i++)
                {
                    var h = humans[i];
                    if (h != null && h.rig && !hs.Contains(h)) hs.Add(h);
                }
            if (hs.Count == 0 && match.human != null && match.human.rig) hs.Add(match.human);

            root = new GameObject("PartyCameras");
            root.AddComponent<PartyCameraDriver>();
            labels = PartyViewLabels.Create(root.transform, match);
            Active = true;

            if (match.Mode == GameMode.Race) BuildRace();
            else BuildArena();

            lastW = Screen.width; lastH = Screen.height;
            ApplyLayout();
            Debug.Log("[OCC] PartyCameras: " + Layout + " for " + hs.Count + " human(s)");
        }

        public static void Teardown()
        {
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if ((object)v.kickMotor != null && v.kick != null) v.kickMotor.PushAccepted -= v.kick;
                v.kickMotor = null; v.kick = null;
            }
            views.Clear();
            markers.Clear(); markerOwners.Clear();
            humans.Clear();
            if (arena) Object.Destroy(arena);
            arena = null;
            if (root) Object.Destroy(root); // clones, overview camera, markers and labels all live under it
            root = null; labels = null; overview = null;

            if (mainCam)
            {
                mainCam.rect = savedRect;
                mainCam.cullingMask = savedMask;
                if (shadowsTouched) { var ud = mainCam.GetUniversalAdditionalCameraData(); if (ud) ud.renderShadows = savedShadows; }
                if (clearTouched) { mainCam.clearFlags = savedClear; mainCam.backgroundColor = savedBg; }
            }
            clearTouched = false;
            if (mainFollow)
            {
                mainFollow.baseFov = savedBaseFov; mainFollow.distance = savedDistance; mainFollow.height = savedHeight;
                // the arena camera disabled the chase camera: give it back while the match is still alive
                // (a destroyed match means GameRoot.EndMatch is switching it off anyway)
                if (followDisabledByUs && match && match.Phase != MatchPhase.Teardown) mainFollow.enabled = true;
            }
            if (mainCam && (!mainFollow || !mainFollow.enabled)) mainCam.fieldOfView = savedFov;
            shadowsTouched = false; followDisabledByUs = false;
            match = null; mainFollow = null; mainCam = null;
            Active = false; Layout = LayoutKind.None; Collapsed = false;
        }

        /// <summary>Screen-shake the view that shows this participant (no-op if none). In Joust / Hot Seat the
        /// shared arena camera shakes (softer, since everyone watches it).</summary>
        public static void Shake(Participant p, float amount)
        {
            if (!Active || p == null) return;
            if (Layout == LayoutKind.Arena)
            {
                if (arena && arena.enabled) arena.Shake(amount * 0.6f);
                else if (mainFollow && mainFollow.enabled) mainFollow.Shake(amount * 0.6f);
                return;
            }
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (v.participant == p && v.follow && v.cam && v.cam.enabled) { v.follow.Shake(amount); return; }
            }
        }

        /// <summary>The camera currently showing this participant's own view (null if none). For screen-space UI in
        /// split screen: Camera.WorldToScreenPoint already accounts for the view's rect.</summary>
        public static Camera CameraFor(Participant p)
        {
            if (!Active || p == null) return null;
            for (int i = 0; i < views.Count; i++)
                if (views[i].participant == p && views[i].cam && views[i].cam.enabled) return views[i].cam;
            return null;
        }

        // ------------------------------------------------------------------ build
        static void BuildRace()
        {
            int n = humans.Count;
            Layout = n == 0 ? LayoutKind.None : n == 1 ? LayoutKind.Single : n == 2 ? LayoutKind.SideBySide : LayoutKind.Grid;
            if (n == 0) return;
            // the overview markers live on their own layer that only the overview camera renders
            mainCam.cullingMask = savedMask & ~(1 << OverviewLayer);
            var mv = new View { participant = humans[0], cam = mainCam, follow = mainFollow, isMain = true };
            HookKick(mv, humans[0], mainFollow); // GameRoot unhooks its solo push juice in party, so every view is wired here
            views.Add(mv);
            if (mainFollow.target != humans[0].rig) mainFollow.SetTarget(humans[0].rig);
            for (int i = 1; i < n; i++) views.Add(MakeChaseView(humans[i], i));
            if (n == 3) views.Add(MakeOverview());
            if (Layout == LayoutKind.Grid && !GridShadows)
            {
                for (int i = 0; i < views.Count; i++)
                {
                    var ud = views[i].cam ? views[i].cam.GetUniversalAdditionalCameraData() : null;
                    if (ud) ud.renderShadows = false;
                }
                shadowsTouched = true;
            }
        }

        static void BuildArena()
        {
            Layout = LayoutKind.Arena;
            mainCam.rect = Full;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = Backdrop;
            clearTouched = true;
            // GameRoot may enable the chase camera after Setup; the arena camera keeps it off until results
            followDisabledByUs = true;
            if (mainFollow.enabled) mainFollow.enabled = false;
            arena = mainCam.gameObject.AddComponent<PartyArenaCamera>();
            arena.Init(match, mainFollow);
        }

        static View MakeChaseView(Participant p, int index)
        {
            var go = new GameObject("PartyCam_" + (index + 1));
            go.transform.SetParent(root.transform, false);
            var c = go.AddComponent<Camera>();
            c.CopyFrom(mainCam); // fov, clear flags, culling mask, clip planes, transform...
            c.depth = mainCam.depth + 1 + index;
            CopyUrp(mainCam, c);
            var f = go.AddComponent<FollowCamera>();
            f.distance = savedDistance; f.height = savedHeight; f.lookHeight = mainFollow.lookHeight;
            f.maxYawSpeed = mainFollow.maxYawSpeed; f.reducedShake = mainFollow.reducedShake; f.baseFov = savedBaseFov;
            f.ceiling = mainFollow.ceiling > 0f ? mainFollow.ceiling : (match.map != null ? match.map.ceilingHeight : 0f);
            f.SetTarget(p.rig);
            var v = new View { participant = p, cam = c, follow = f };
            HookKick(v, p, f);
            return v;
        }

        /// <summary>Push juice per view: the same small lurch the solo camera gets on every accepted push.
        /// Unhooked in Teardown.</summary>
        static void HookKick(View v, Participant p, FollowCamera f)
        {
            if (p == null || !p.rig || !p.rig.motor || !f) return;
            v.kickMotor = p.rig.motor;
            v.kick = _ => { if (f && f.enabled) f.Kick(0.07f); };
            v.kickMotor.PushAccepted += v.kick;
        }

        /// <summary>Top-down orthographic camera above the ceiling (the ceiling quads face down, so they are
        /// back-face culled from up here) with one coloured disc per rider on OverviewLayer.</summary>
        static View MakeOverview()
        {
            var map = match.map;
            Bounds b = AreaBounds(map);
            float floorY = map != null && map.root ? map.root.transform.position.y : 0f;
            float ceil = map != null && map.ceilingHeight > 0f ? floorY + map.ceilingHeight : 0f;
            float overviewY = ceil > 0f ? ceil + 4f : floorY + 14f;
            markerY = ceil > 0f ? ceil + 1.2f : floorY + 4f;

            var go = new GameObject("PartyOverview");
            go.transform.SetParent(root.transform, false);
            var c = go.AddComponent<Camera>();
            c.CopyFrom(mainCam);
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Backdrop;
            c.cullingMask = savedMask | (1 << OverviewLayer);
            c.nearClipPlane = 0.3f;
            c.farClipPlane = overviewY - floorY + 5f;
            c.depth = mainCam.depth + 8;
            CopyUrp(mainCam, c);
            var ud = c.GetUniversalAdditionalCameraData();
            if (ud) { ud.renderShadows = false; ud.renderPostProcessing = false; }
            go.transform.SetPositionAndRotation(new Vector3(b.center.x, overviewY, b.center.z), Quaternion.Euler(90f, 0f, 0f));
            overview = c;

            var markerRoot = new GameObject("OverviewMarkers").transform;
            markerRoot.SetParent(root.transform, false);
            for (int i = 0; i < match.participants.Count; i++)
            {
                var p = match.participants[i];
                if (p == null || !p.rig) continue;
                bool human = p.isHuman || p.IsPartyHuman;
                var m = new GameObject("Marker_" + p.id).transform;
                m.SetParent(markerRoot, false);
                Color col = p.partyPlayer != null ? p.partyPlayer.color : p.color;
                float d = human ? 2.6f : 1.7f;
                if (human) Disc(m, Vector3.down * 0.06f, d + 0.6f, Color.white);
                Disc(m, Vector3.zero, d, col);
                // heading nose: shows which way each rider is going
                var nose = Mats.Prim(PrimitiveType.Cube, m, new Vector3(0f, 0.02f, d * 0.55f), new Vector3(d * 0.32f, 0.05f, d * 0.45f), col, false, "Nose");
                Unlit(nose, col);
                Mats.SetLayerRecursive(m.gameObject, OverviewLayer);
                markers.Add(m); markerOwners.Add(p);
            }
            return new View { cam = c, isOverview = true };
        }

        static void Disc(Transform parent, Vector3 local, float diameter, Color c)
        {
            var g = Mats.Prim(PrimitiveType.Cylinder, parent, local, new Vector3(diameter, 0.03f, diameter), c, false, "Disc");
            Unlit(g, c);
        }

        static void Unlit(GameObject g, Color c)
        {
            var r = g.GetComponent<Renderer>();
            if (!r) return;
            r.sharedMaterial = Mats.Unlit(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Bounds AreaBounds(MapData map)
        {
            if (map != null && map.bounds.size.x > 1f && map.bounds.size.z > 1f) return map.bounds;
            var b = new Bounds(Vector3.zero, new Vector3(20f, 4f, 20f));
            if (map != null && map.centerline.Count > 0)
            {
                b = new Bounds(map.centerline[0], Vector3.one);
                for (int i = 1; i < map.centerline.Count; i++) b.Encapsulate(map.centerline[i]);
                b.Expand(6f);
            }
            return b;
        }

        static void CopyUrp(Camera src, Camera dst)
        {
            var s = src.GetUniversalAdditionalCameraData();
            var d = dst.GetUniversalAdditionalCameraData();
            if (!s || !d) return;
            d.renderPostProcessing = s.renderPostProcessing; // GameRoot turns post off on WebGL; clones must match
            d.antialiasing = s.antialiasing;
            d.antialiasingQuality = s.antialiasingQuality;
            d.renderShadows = s.renderShadows;
            d.stopNaN = s.stopNaN;
            d.dithering = s.dithering;
            d.volumeLayerMask = s.volumeLayerMask;
            d.requiresColorOption = s.requiresColorOption;
            d.requiresDepthOption = s.requiresDepthOption;
        }

        // ------------------------------------------------------------------ layout
        static readonly Rect Full = new Rect(0f, 0f, 1f, 1f);

        /// <summary>Viewport rects for the current screen. Re-run whenever the window size or orientation changes,
        /// so the split always matches the real aspect (no squashed views).</summary>
        static void ApplyLayout()
        {
            if (!Active) return;
            if (Layout == LayoutKind.SideBySide || Layout == LayoutKind.Stacked)
                Layout = Screen.width >= Screen.height ? LayoutKind.SideBySide : LayoutKind.Stacked;

            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                v.rect = Collapsed ? (v.isMain ? Full : new Rect(0f, 0f, 0f, 0f)) : CellRect(i);
                if (v.cam)
                {
                    v.cam.enabled = !Collapsed || v.isMain;
                    if (v.cam.enabled) v.cam.rect = v.rect;
                }
                // a collapsed clone stops chasing too (no overlap queries, no near-clip hides for a camera nobody sees);
                // its OnDisable releases anything it had hidden
                if (!v.isMain && v.follow) v.follow.enabled = !Collapsed;
                float aspect = ViewAspect(v.rect);
                if (v.follow) TuneFollow(v.follow, aspect, Collapsed);
                if (v.isOverview && v.cam && !Collapsed)
                {
                    Bounds b = AreaBounds(match ? match.map : null);
                    v.cam.orthographicSize = Mathf.Max(b.extents.z, b.extents.x / Mathf.Max(0.3f, aspect)) * 1.04f + 0.5f;
                }
            }
            if (Layout == LayoutKind.Arena && mainCam) mainCam.rect = Full;
            if (labels) labels.SetLayout(views, Collapsed ? LayoutKind.None : Layout, humans);
        }

        static Rect CellRect(int i)
        {
            switch (Layout)
            {
                case LayoutKind.SideBySide: return i == 0 ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f);
                case LayoutKind.Stacked: return i == 0 ? new Rect(0f, 0.5f, 1f, 0.5f) : new Rect(0f, 0f, 1f, 0.5f);
                case LayoutKind.Grid:
                    // 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right
                    float x = (i % 2) * 0.5f, y = i < 2 ? 0.5f : 0f;
                    return new Rect(x, y, 0.5f, 0.5f);
                default: return Full;
            }
        }

        static float ViewAspect(Rect r)
        {
            float w = Mathf.Max(1f, r.width * Screen.width), h = Mathf.Max(1f, r.height * Screen.height);
            return w / h;
        }

        /// <summary>A tall, narrow view (a 16:9 screen split left/right is about 0.9:1) gets a wider vertical FOV and
        /// a little more distance, so the road ahead stays in view instead of a cropped strip.</summary>
        static void TuneFollow(FollowCamera f, float aspect, bool restore)
        {
            if (restore || aspect >= 1.6f)
            {
                f.baseFov = savedBaseFov; f.distance = savedDistance; f.height = savedHeight;
                return;
            }
            f.baseFov = Mathf.Clamp(savedBaseFov + (1.6f - aspect) * 18f, savedBaseFov, savedBaseFov + 14f);
            f.distance = savedDistance * (aspect < 1.2f ? 1.08f : 1f);
            f.height = savedHeight;
        }

        // ------------------------------------------------------------------ per frame (PartyCameraDriver)
        internal static void Tick()
        {
            if (!Active) return;
            if (!match || match.Phase == MatchPhase.Teardown) { Teardown(); return; }
            if (Screen.width != lastW || Screen.height != lastH)
            {
                lastW = Screen.width; lastH = Screen.height;
                ApplyLayout();
            }
            if (!Collapsed && match.Phase == MatchPhase.Results) Collapse();
            if (!Collapsed && overview) UpdateMarkers();
        }

        /// <summary>Nov 29 QA: per-position camera ceiling for the split chase views. MakeChaseView copied the ceiling
        /// once, and RaceMatch.LateUpdate applies map.ceilingAt only to the main FollowCamera (from match.human, the
        /// main view's rider), so views 2-4 had no ceiling under Last Slice's collider-less raft panels or the
        /// Afterparty tunnel. Same rule as RaceMatch, from each view's own rider. Runs in the driver's Update, so the
        /// value is in place before the chase cameras' LateUpdate. Allocation-free.</summary>
        internal static void UpdateViewCeilings()
        {
            if (!Active || Collapsed || !match) return;
            var map = match.map;
            if (map == null || map.ceilingAt == null) return; // no per-position ceiling: the copy from MakeChaseView holds
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (v.isMain || v.isOverview || !v.follow || !v.follow.enabled) continue; // main view: RaceMatch updates it
                var p = v.participant;
                if (p == null || !p.rig) continue;
                v.follow.ceiling = map.ceilingAt(p.Pos);
            }
        }

        /// <summary>Results: one full-screen view for the finish celebration (GameRoot orbits the winner with the
        /// main follow camera; the arena camera hands over to it by itself).</summary>
        static void Collapse()
        {
            Collapsed = true;
            if (Layout != LayoutKind.Arena)
            {
                if (shadowsTouched && mainCam)
                {
                    var ud = mainCam.GetUniversalAdditionalCameraData();
                    if (ud) ud.renderShadows = savedShadows;
                }
                ApplyLayout();
                if (overview) overview.enabled = false;
            }
            else if (labels) labels.SetLayout(views, LayoutKind.None, humans);
        }

        static void UpdateMarkers()
        {
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                var p = markerOwners[i];
                if (!m) continue;
                if (p == null || !p.rig || p.eliminated) { if (m.gameObject.activeSelf) m.gameObject.SetActive(false); continue; }
                bool seated = p.Occ == null || p.Occ.State != OccupantState.Ejected;
                Vector3 pos = seated ? p.rig.transform.position : p.Occ.RagdollPosition;
                pos.y = markerY + (p.IsPartyHuman || p.isHuman ? 0.1f : 0f); // humans draw on top of bots
                Vector3 fwd = p.rig.transform.forward; fwd.y = 0f;
                Quaternion rot = fwd.sqrMagnitude > 0.001f ? Quaternion.LookRotation(fwd) : m.rotation;
                m.SetPositionAndRotation(pos, rot);
            }
        }

        /// <summary>Called by the arena camera when the follow camera takes over for the finish orbit, so Teardown
        /// does not treat the follow camera as still switched off by us.</summary>
        internal static void ArenaHandedOver() { followDisabledByUs = false; }
    }

    /// <summary>Runs PartyCameras.Tick() once per frame (late, after the chase cameras moved), and the split views'
    /// per-position ceilings in Update (before the chase cameras' LateUpdate).</summary>
    [DefaultExecutionOrder(900)]
    public class PartyCameraDriver : MonoBehaviour
    {
        void Update() { PartyCameras.UpdateViewCeilings(); } // Nov 29 QA: split views get map.ceilingAt too
        void LateUpdate() { PartyCameras.Tick(); }
    }

    /// <summary>
    /// Shared arena camera for Joust and Hot Seat parties, on the main camera (so Camera.main, nameplates and
    /// confetti keep working). Fixed view direction per mode (Joust: side-on to the lists; Hot Seat: high 3/4),
    /// framing every non-eliminated rider with a margin. Distance is solved from the frustum so everyone stays on
    /// screen: it zooms out fast (0.3 s) and back in slowly (0.9 s). The camera is kept at least 0.8 m above the
    /// ceiling plane: the ceiling and light panels are single-sided, downward-facing quads, so from above they are
    /// culled and the room reads as a dollhouse cut-away. Runs after FollowCamera and keeps it disabled.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PartyArenaCamera : MonoBehaviour
    {
        MatchBase match;
        FollowCamera follow;
        Camera cam;
        float yaw, pitch, fov, minDist;
        float floorY, ceilingY;
        Bounds area;
        Vector3 center, centerVel;
        float dist, distVel;
        bool snapped;
        float shake;
        public bool HandedOver { get; private set; }
        readonly List<Vector3> pts = new List<Vector3>(16);
        // dollhouse cut-away: renderers of the wall nearest the camera (and what hangs on it), switched off while the
        // arena shot runs and restored at the winner hand-over / on destroy
        readonly List<Renderer> cut = new List<Renderer>(32);
        readonly List<UnityEngine.Rendering.ShadowCastingMode> cutModes = new List<UnityEngine.Rendering.ShadowCastingMode>(32);
        readonly List<bool> cutForced = new List<bool>(32);
        // vertical framing band as fractions of the half-height: the player-chip strip covers the bottom ~12% of the
        // screen (PartyViewLabels), so riders are kept above 19% from the bottom and below 10% from the top
        const float FrameTop = 0.8f, FrameBottom = 0.62f;

        public void Init(MatchBase m, FollowCamera f)
        {
            match = m; follow = f; cam = GetComponent<Camera>();
            var map = m ? m.map : null;
            area = map != null && map.bounds.size.x > 1f ? map.bounds : new Bounds(Vector3.zero, new Vector3(30f, 10f, 30f));
            floorY = map != null && map.root ? map.root.transform.position.y : 0f;
            ceilingY = map != null && map.ceilingHeight > 0f ? floorY + map.ceilingHeight : 0f;
            yaw = 0f; pitch = 60f; fov = 50f; minDist = 12f;
            if (m && m.Mode == GameMode.Joust)
            {
                // side-on to the lane so both charging riders and the hit read clearly; steep enough that the far
                // wall still fills the top of the frame when the riders start 34 m apart
                pitch = 58f; minDist = 11f;
                if (map != null && map.spawns.Count >= 2)
                {
                    Vector3 lane = map.spawns[1].position - map.spawns[0].position; lane.y = 0f;
                    if (lane.sqrMagnitude > 0.01f)
                    {
                        Vector3 look = Vector3.Cross(Vector3.up, lane.normalized);
                        yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
                    }
                }
            }
            snapped = false;
            HandedOver = false;
            // Hot Seat looks across the room from outside its camera-side wall: a rider pinned against that wall (the
            // core of a scrum) would vanish behind it. Joust looks over a side wall 4 m beyond the lane, which never hides
            // a rider, and its near lane padding is a gameplay edge, so it keeps every wall.
            if (m && m.Mode != GameMode.Joust) CutNearWall(map);
        }

        /// <summary>Switch off the wall on the camera side plus anything mounted on it (windows, frames, wall art,
        /// clock, extinguisher): renderers whose bounds sit within 0.8 m of that wall plane and are either named *Wall
        /// or start above 0.3 m. Floor props and the skirting stay, so the cut-away still has a clean base edge.
        /// Shadow casters become ShadowsOnly (room lighting unchanged); non-casters are switched off.</summary>
        void CutNearWall(MapData map)
        {
            RestoreCut();
            if (map == null || !map.root) return;
            Vector3 side = new Vector3(-Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, -Mathf.Cos(yaw * Mathf.Deg2Rad)); // toward the camera
            float ext = Mathf.Abs(side.x) * area.extents.x + Mathf.Abs(side.z) * area.extents.z;
            Transform ceil = map.ceilingRoot ? map.ceilingRoot.transform : null;
            var rs = map.root.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (!r || !r.enabled || r.forceRenderingOff) continue;
                if (ceil && r.transform.IsChildOf(ceil)) continue;        // already invisible from above
                if (r.GetComponentInParent<ChairRig>()) continue;         // never a rider
                Bounds b = r.bounds;
                float proj = Vector3.Dot(b.center - area.center, side);
                if (proj < ext - 0.8f) continue;
                bool wall = r.gameObject.name.EndsWith("Wall", System.StringComparison.Ordinal);
                if (!wall && b.min.y < floorY + 0.3f) continue;
                cut.Add(r); cutModes.Add(r.shadowCastingMode);
                bool force = r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off;
                cutForced.Add(force);
                if (force) r.forceRenderingOff = true;
                else r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        void RestoreCut()
        {
            for (int i = 0; i < cut.Count; i++)
            {
                var r = cut[i];
                if (!r) continue;
                if (cutForced[i]) r.forceRenderingOff = false;
                else r.shadowCastingMode = cutModes[i];
            }
            cut.Clear(); cutModes.Clear(); cutForced.Clear();
        }

        void OnDestroy() { RestoreCut(); }

        public void Shake(float a)
        {
            if (follow && follow.reducedShake) a *= 0.5f;
            shake = Mathf.Max(shake, a);
        }

        void LateUpdate()
        {
            if (!match || !cam) return;
            if (match.Phase == MatchPhase.Results && TryHandOver()) return;
            if (follow && follow.enabled && !HandedOver) follow.enabled = false; // GameRoot may have re-enabled it

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 R = rot * Vector3.right, U = rot * Vector3.up, F = rot * Vector3.forward;

            GatherPoints();
            Vector3 c; float D;
            if (pts.Count == 0) { c = new Vector3(area.center.x, floorY + 1f, area.center.z); D = minDist * 1.5f; }
            else Solve(R, U, F, out c, out D);

            float dt = Time.deltaTime;
            if (!snapped) { center = c; dist = D; centerVel = Vector3.zero; distVel = 0f; snapped = true; }
            else if (dt > 0f)
            {
                center = Vector3.SmoothDamp(center, c, ref centerVel, 0.35f, Mathf.Infinity, dt);
                dist = Mathf.SmoothDamp(dist, D, ref distVel, D > dist ? 0.3f : 0.9f, Mathf.Infinity, dt);
            }
            // the smoothing lag must never let the camera sink into the ceiling plane
            if (ceilingY > 0f) dist = Mathf.Max(dist, MinDistForCeiling(center, F));

            Vector3 pos = center - F * dist;
            if (shake > 0f)
            {
                pos += Random.insideUnitSphere * shake * 0.35f;
                shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 2.5f);
            }
            transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }

        /// <summary>Every rider still in the game: the chair, or its ragdoll (clamped into the room) when ejected.</summary>
        void GatherPoints()
        {
            pts.Clear();
            var list = match.participants;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (p == null || p.eliminated || !p.rig) continue;
                bool seated = p.Occ == null || p.Occ.State != OccupantState.Ejected;
                Vector3 q = seated ? p.rig.transform.position : p.Occ.RagdollPosition;
                q.x = Mathf.Clamp(q.x, area.min.x - 1f, area.max.x + 1f);
                q.z = Mathf.Clamp(q.z, area.min.z - 1f, area.max.z + 1f);
                q.y = Mathf.Clamp(q.y, floorY, floorY + 3f);
                pts.Add(q);
            }
        }

        /// <summary>
        /// Centre = middle of the riders' extent in the view plane; distance = the smallest D where every rider's
        /// chair base and head (base + 2 m) fit inside 80% of the frustum width and inside the vertical band
        /// [-FrameBottom, +FrameTop] of the half-height (so nobody sits under the player chips at the bottom). The band
        /// is asymmetric, so the aim point is lowered by s = k T D (k = (FrameTop - FrameBottom) / 2): a point at view
        /// height y and depth z then needs (y + s) &lt;= FrameTop T (D + z) and (y + s) &gt;= -FrameBottom T (D + z).
        /// </summary>
        void Solve(Vector3 R, Vector3 U, Vector3 F, out Vector3 c, out float D)
        {
            float aspect = cam.aspect > 0.01f ? cam.aspect : 16f / 9f;
            float tanFull = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanFull * 0.8f * aspect;
            float aimK = (FrameTop - FrameBottom) * 0.5f;       // aim offset per unit of T * D
            float span = tanFull * (FrameTop + FrameBottom) * 0.5f; // effective half band once the aim is offset
            Vector3 o = pts[0];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < pts.Count; i++)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 q = pts[i] + Vector3.up * (k * 2f) - o;
                    float x = Vector3.Dot(q, R), y = Vector3.Dot(q, U);
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
            c = o + R * ((minX + maxX) * 0.5f) + U * ((minY + maxY) * 0.5f);
            D = minDist;
            for (int i = 0; i < pts.Count; i++)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 q = pts[i] + Vector3.up * (k * 2f) - c;
                    float x = Mathf.Abs(Vector3.Dot(q, R)), y = Vector3.Dot(q, U), z = Vector3.Dot(q, F);
                    D = Mathf.Max(D, x / tanH - z);
                    D = Mathf.Max(D, (y - FrameTop * tanFull * z) / span);     // top edge
                    D = Mathf.Max(D, (-y - FrameBottom * tanFull * z) / span); // bottom edge (above the chips)
                }
            D = Mathf.Min(D, 70f);
            // lower the aim so the riders sit in the band's middle, then keep clear of the ceiling (only ever farther)
            c -= U * (aimK * tanFull * D);
            if (ceilingY > 0f) D = Mathf.Max(D, MinDistForCeiling(c, F));
            D = Mathf.Min(D, 70f);
        }

        float MinDistForCeiling(Vector3 c, Vector3 F)
        {
            // camera y = c.y - F.y * D  (F.y < 0 when looking down): stay at least 0.8 m above the ceiling
            return (ceilingY + 0.8f - c.y) / Mathf.Max(0.2f, -F.y);
        }

        /// <summary>Results with a known winner: hand the main camera to the FollowCamera orbiting the winner (a
        /// smooth swoop down from the arena shot). On a draw the arena framing simply holds.</summary>
        bool TryHandOver()
        {
            if (HandedOver) return true;
            var r = GameRoot.LastResult;
            var w = r != null && r.matchId == match.MatchId ? r.winner : null;
            if (w == null || !w.rig || !follow) return false;
            HandedOver = true;
            RestoreCut(); // the low winner orbit needs the whole room back
            PartyCameras.ArenaHandedOver();
            follow.enabled = true;
            follow.SetTarget(w.rig, false);
            follow.Orbit(w.rig, 2.5f);
            enabled = false;
            return true;
        }
    }
}
