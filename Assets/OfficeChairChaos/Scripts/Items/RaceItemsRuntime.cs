using System.Collections.Generic;
using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;

namespace OCC
{
    /// <summary>
    /// OWNER: items workstream. One per race (created by RaceItems.Setup). Owns every item box, paper stack and
    /// flying pen, and does all their per-frame work in one Update with plain distance checks (no trigger colliders:
    /// every item visual is collider-less on the Ignore Raycast layer, so bots' obstacle rays and the chairs' ground
    /// rays never see them). Zero allocations per frame; allocations only happen on pickup / use events.
    /// </summary>
    public class RaceItemsRuntime : MonoBehaviour
    {
        public static RaceItemsRuntime Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; penTrailMat = null; nextGiggle = 0f; }

        // ---- tuning ----
        const float BoxSize = 0.7f;            // cube edge (m)
        const float BoxHover = 0.62f;          // box centre height above the floor
        const float BoxRespawn = 6f;           // seconds after pickup
        const float PickupRadius = 1.25f;      // horizontal, chair origin to box centre
        const float RowSpacing = 2.6f;         // lateral spacing of the 3 boxes in a derived (fallback) row (lane half-width is 5.6 m)
        const float SpotSpacing = 3f;          // lateral spacing on the map's hand-placed itemSpots (the clearance the map checked)
        const float PaperBehind = 1.5f;        // drop distance behind the chair
        const float PaperRadius = 0.75f;       // slip footprint
        const float SlipSpeed = 2.5f;          // m/s: slower than this and you roll over the paper safely
        const float DropperImmunity = 1.5f;    // s
        const int MaxPapers = 4;               // readability cap; the oldest stack goes when a 5th is dropped (was 6)
        // stacks used to stay all match, so a long race filled the lane with spills that read as random litter.
        // ~one lap (178 m at ~7.5 m/s is ~24 s), then a short shrink-out; the bot obstacle goes when the shrink starts.
        const float PaperLife = 25f;           // s from the drop to gone
        const float PaperShrinkTime = 0.5f;    // s of scale-down at the end of PaperLife (harmless while shrinking)
        const float SlipGrace = 5f;            // s after a slip (covers the 2 s reset) when that rider can't slip on ANY stack
        const float SameStackGrace = 15f;      // s before the same stack can trip the same rider again (reset loop guard)
        const float PenLife = 5f;              // s of homing flight
        const float PenSpeed = 13f;            // m/s (chairs top out around 7-8 m/s, ~11 boosted)
        const float PenTurnDeg = 140f;         // deg/s: limited so a sharp dodge or a corner makes it miss
        const float PenHeight = 0.9f;          // flight height above the floor
        const float PenHitRadius = 0.85f;      // horizontal, pen to chair origin
        const float PenArmDelay = 0.12f;       // s of straight flight before homing kicks in

        static readonly Color Cardboard = new Color(0.72f, 0.53f, 0.32f);
        static readonly Color CardboardDark = new Color(0.55f, 0.39f, 0.22f);
        static readonly Color Tape = new Color(0.86f, 0.74f, 0.5f);
        static readonly Color PadColor = new Color(1f, 0.8f, 0.15f);
        static readonly Color LunchPad = new Color(0.55f, 0.85f, 0.25f);
        static readonly Color PenBlue = new Color(0.12f, 0.3f, 0.85f);
        static readonly Color Paper = new Color(0.97f, 0.97f, 0.94f);
        static readonly Color PaperShade = new Color(0.9f, 0.91f, 0.88f);
        static readonly Color Sticky = new Color(1f, 0.92f, 0.3f);
        static Material penTrailMat;

        class Box
        {
            public Vector3 pos;          // floor point under the box
            public Transform vis;        // the spinning box
            public float phase;
            public bool live = true;
            public float respawnAt;
            public float popT = 1f;      // 0..1 scale-in after respawn
            public ItemType fixedItem;   // None: a random roll. Leftovers: a visible lunchbox pickup that always gives it
            public Transform[] flaps;    // cardboard bits thrown on pickup
            public Vector3[] flapVel;
            public float debrisT = -1f;  // >= 0 while the bits fly
        }

        class PaperStack
        {
            public Transform tr;
            public Vector3 pos;
            public Participant dropper;
            public float droppedAt;
            public Vector3 obstacle;     // the (x, z, radius) entry added to map.obstacles so bots path around it
            public bool hasObstacle;
            public bool expiring;        // in its end-of-life shrink: no longer slips anyone, no longer a bot obstacle
            public readonly Dictionary<Participant, float> trippedAt = new Dictionary<Participant, float>();
        }

        class Pen
        {
            public Transform tr;
            public Vector3 pos;
            public Vector3 dir;          // horizontal unit
            public float speed;
            public float floorY;
            public Participant thrower;
            public Participant target;   // null: no one ahead, flies straight
            public float born;
        }

        RaceMatch match;
        MapData map;
        int groundMask;
        readonly List<ItemHolder> holders = new List<ItemHolder>();
        readonly List<Box> boxes = new List<Box>();
        readonly List<PaperStack> papers = new List<PaperStack>();
        readonly List<Pen> pens = new List<Pen>();
        readonly Dictionary<Participant, float> slipGraceUntil = new Dictionary<Participant, float>();
        bool tipShown;
        float tipClearAt = -1f;
        string itemTip; // the hint this system put on the tip line (cleared only while it is still showing)

        public IReadOnlyList<ItemHolder> Holders => holders;
        public RaceMatch Match => match;
        /// <summary>The race is on (countdown over, results not yet shown).</summary>
        public bool Running => match && match.Phase == MatchPhase.Running;

        /// <summary>Floor points of the visible lunchbox pickups (editor tests; allocates).</summary>
        public List<Vector3> LeftoversPickupPoints()
        {
            var l = new List<Vector3>();
            for (int i = 0; i < boxes.Count; i++) if (boxes[i].fixedItem == ItemType.Leftovers) l.Add(boxes[i].pos);
            return l;
        }

        // =====================================================================================================
        // setup / teardown
        // =====================================================================================================

        public void Init(RaceMatch m)
        {
            Instance = this;
            match = m;
            map = m.map;
            int chairLayer = LayerMask.NameToLayer("Chair"), ragLayer = LayerMask.NameToLayer("Ragdoll");
            groundMask = ~0;
            if (chairLayer >= 0) groundMask &= ~(1 << chairLayer);
            if (ragLayer >= 0) groundMask &= ~(1 << ragLayer);
            groundMask &= ~(1 << 2); // Ignore Raycast (our own visuals, gate arrows)

            holders.Clear();
            foreach (var p in m.participants)
            {
                if (p == null || !p.rig) continue;
                var h = p.rig.GetComponent<ItemHolder>();
                if (!h) h = p.rig.gameObject.AddComponent<ItemHolder>();
                h.owner = p;
                h.held = ItemType.None;
                h.StopBoost();
                holders.Add(h);
                var gas = p.rig.GetComponent<LeftoversBoost>();
                if (!gas) gas = p.rig.gameObject.AddComponent<LeftoversBoost>();
                gas.owner = p;
                gas.Stop("new race");
                if (p.bot)
                {
                    // bots (incl. the playtest autopilot seat and simulated party phones) use items on their own
                    var bu = p.rig.GetComponent<BotItemUser>();
                    if (!bu) bu = p.rig.gameObject.AddComponent<BotItemUser>();
                    bu.owner = p; bu.holder = h; bu.enabled = true;
                }
            }
            BuildBoxes();
        }

        /// <summary>Destroy everything this race spawned and reset boosts. The ItemHolders die with their rigs.</summary>
        public void Shutdown()
        {
            for (int i = 0; i < holders.Count; i++)
            {
                if (!holders[i]) continue;
                holders[i].StopBoost(); holders[i].held = ItemType.None;
                var gas = holders[i].GetComponent<LeftoversBoost>();
                if (gas) gas.Stop("teardown");
            }
            Sfx.ClearMusicBoost(); // belt and braces: no boosted music survives the race
            holders.Clear();
            RemoveAllPaperObstacles(); // map.obstacles may outlive this race: never leave paper entries behind
            boxes.Clear(); papers.Clear(); pens.Clear(); slipGraceUntil.Clear();
            if (tipShown && tipClearAt > 0f && match) match.ClearTipLine(itemTip);
            match = null; map = null;
            if (Instance == this) Instance = null;
            Destroy(gameObject); // boxes, papers and pens are all children
        }

        void OnDestroy()
        {
            RemoveAllPaperObstacles(); // destroyed with the map root without Shutdown: still clean up
            if (Instance == this) Instance = null;
        }

        // =====================================================================================================
        // box placement: rows of 3 across the track at 3-4 points spread around the loop
        // =====================================================================================================

        void BuildBoxes()
        {
            // preferred: the map's hand-placed rows (on straights, clearance checked against every collider)
            if (map.itemSpots != null && map.itemSpots.Count > 0)
            {
                for (int r = 0; r < map.itemSpots.Count; r++)
                {
                    var spot = map.itemSpots[r];
                    Vector3 right = spot.rotation * Vector3.right; right.y = 0f;
                    right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
                    for (int j = -1; j <= 1; j++)
                    {
                        Vector3 p = spot.position + right * (j * SpotSpacing);
                        if (!Clear(p)) continue; // safety net only: the map already checked these
                        boxes.Add(BuildBox(Floor(p), (r * 3 + j + 1) * 1.37f, j == 0 && LunchboxRow(r) ? ItemType.Leftovers : ItemType.None));
                    }
                }
                return;
            }

            // fallback for maps without itemSpots: rows at fixed fractions of the racing line: the centreline if the map has one, else the gate positions
            var line = new List<Vector3>();
            if (map.centerline != null && map.centerline.Count >= 8) line.AddRange(map.centerline);
            else for (int i = 0; i < map.gates.Count; i++) line.Add(map.gates[i].pos);
            if (line.Count < 4) return;

            // start index = the line point nearest gate 0 (the start/finish line); index order = race direction
            int start = 0;
            if (map.gates.Count > 0)
            {
                float bd = float.MaxValue;
                for (int i = 0; i < line.Count; i++) { float d = (line[i] - map.gates[0].pos).sqrMagnitude; if (d < bd) { bd = d; start = i; } }
            }
            float loop = 0f;
            for (int i = 0; i < line.Count; i++) loop += Vector3.Distance(line[i], line[(i + 1) % line.Count]);
            float[] fractions = loop > 120f ? new[] { 0.14f, 0.38f, 0.62f, 0.86f } : new[] { 0.2f, 0.53f, 0.82f };

            for (int r = 0; r < fractions.Length; r++)
            {
                int baseIdx = start + Mathf.RoundToInt(fractions[r] * line.Count);
                // nudge the row forward along the line (up to ~6 points) until all 3 boxes clear the static obstacles
                int bestIdx = baseIdx, bestClear = -1;
                for (int k = 0; k < 7; k++)
                {
                    int idx = baseIdx + k * 1;
                    int clear = 0;
                    for (int j = -1; j <= 1; j++) if (Clear(RowPoint(line, idx, j))) clear++;
                    if (clear > bestClear) { bestClear = clear; bestIdx = idx; }
                    if (clear == 3) break;
                }
                for (int j = -1; j <= 1; j++)
                {
                    Vector3 p = RowPoint(line, bestIdx, j);
                    if (!Clear(p)) continue; // never put a box inside a desk or the meeting table
                    boxes.Add(BuildBox(Floor(p), (r * 3 + j + 1) * 1.37f, j == 0 && LunchboxRow(r) ? ItemType.Leftovers : ItemType.None));
                }
            }
        }

        /// <summary>Rows whose middle box is a visible lunchbox (always Forgotten Leftovers): every Nth row, from the Nth.</summary>
        static bool LunchboxRow(int row)
        {
            int n = ForgottenLeftoversItem.Load().lunchboxEveryNthRow;
            return n > 0 && (row + 1) % n == 0;
        }

        static Vector3 RowPoint(List<Vector3> line, int idx, int lane)
        {
            int n = line.Count;
            int i = ((idx % n) + n) % n;
            Vector3 f = line[(i + 1) % n] - line[(i - 1 + n) % n]; f.y = 0;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            return line[i] + right * (lane * RowSpacing);
        }

        /// <summary>True when p is clear of every static obstacle the bots path around (obstacles are x, z, radius).</summary>
        bool Clear(Vector3 p)
        {
            for (int i = 0; i < map.obstacles.Count; i++)
            {
                var o = map.obstacles[i];
                float dx = p.x - o.x, dz = p.z - o.y;
                float rr = o.z + 1.1f;
                if (dx * dx + dz * dz < rr * rr) return false;
            }
            if (map.bounds.size.sqrMagnitude > 0.01f && !map.bounds.Contains(new Vector3(p.x, map.bounds.center.y, p.z))) return false;
            return true;
        }

        /// <summary>Floor height under p (ignores chairs, ragdolls, our own visuals and anything well above p, like a
        /// desk top). Keeps p.y when nothing suitable is hit.</summary>
        Vector3 Floor(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, groundMask, QueryTriggerInteraction.Ignore)
                && hit.point.y < p.y + 0.5f)
                p.y = hit.point.y;
            return p;
        }

        Box BuildBox(Vector3 floorPos, float phase, ItemType fixedItem = ItemType.None)
        {
            var b = new Box { pos = floorPos, phase = phase, fixedItem = fixedItem };
            bool lunch = fixedItem == ItemType.Leftovers;

            // pickup pad on the floor so the row reads from a distance (sits above the lane dashes / overlays):
            // yellow under a mystery box, sickly green under a lunchbox
            Color padCol = lunch ? LunchPad : PadColor;
            var pad = Mats.Prim(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(1.3f, 0.004f, 1.3f), padCol, false, "ItemPad");
            pad.transform.position = floorPos + Vector3.up * 0.024f; // world space: don't assume the map root sits at the origin
            Finalise(pad, Mats.Unlit(padCol));

            var vis = new GameObject(lunch ? "LeftoversPickup" : "ItemBox").transform;
            vis.SetParent(transform, false);
            vis.position = floorPos + Vector3.up * BoxHover;
            var e = ContentRegistry.Instance.PropEntryFor("d_box_closed");
            var lunchPrefab = lunch ? ForgottenLeftoversItem.Prefab : null;
            if (lunchPrefab)
            {
                // the lunchbox prefab (2 LODs, one shared mesh set and material), centred on the pivot so it spins about its
                // middle. Its trigger box is switched off on this copy: the race finds pickups with its own distance check
                // (PickupRadius, like every box), and a trigger that moves every frame with the bob and spin only costs physics.
                var inst = Instantiate(lunchPrefab, vis, false);
                inst.name = "Lunchbox";
                var item = inst.GetComponent<ForgottenLeftoversItem>();
                if (item) item.enabled = false;
                foreach (var c in inst.GetComponentsInChildren<Collider>()) c.enabled = false;
                var bb = ModelFitter.LocalBounds(inst.transform, vis);
                inst.transform.localPosition = -bb.center;
            }
            else if (lunch)
            {
                // prefab not built yet: a procedural lunchbox (teal tub, darker lid, handle, a patch of mould) so it still reads
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, -0.06f, 0f), new Vector3(0.62f, 0.34f, 0.42f), new Color(0.2f, 0.62f, 0.6f), false, "Tub");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, 0.14f, 0f), new Vector3(0.66f, 0.08f, 0.46f), new Color(0.12f, 0.42f, 0.42f), false, "Lid");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, 0.24f, 0f), new Vector3(0.3f, 0.05f, 0.06f), new Color(0.9f, 0.85f, 0.7f), false, "Handle");
                Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0.18f, 0.2f, 0.12f), new Vector3(0.14f, 0.012f, 0.14f), new Color(0.62f, 0.68f, 0.22f), false, "Mould");
            }
            else if (e != null && e.model)
            {
                // the CC0 cardboard box, centred on the pivot so it spins about its middle
                var fit = ModelFitter.Fit(e.model, vis, BoxSize, e.yaw, new Vector3(0f, -BoxSize * 0.5f, 0f)).transform;
                var bb = ModelFitter.LocalBounds(fit, vis);
                float foot = Mathf.Max(bb.size.x, bb.size.z);
                if (foot > BoxSize * 1.4f && foot > 1e-4f)
                {
                    float k = BoxSize * 1.4f / foot;
                    fit.localScale *= k;
                    fit.localPosition = new Vector3(0f, -BoxSize * 0.5f * k, 0f);
                }
            }
            else
            {
                // procedural cardboard box: body, two taped seams and a darker flap line
                Mats.Prim(PrimitiveType.Cube, vis, Vector3.zero, Vector3.one * BoxSize, Cardboard, false, "Body");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, BoxSize * 0.5f, 0f), new Vector3(BoxSize * 0.18f, 0.012f, BoxSize * 1.01f), Tape, false, "TapeTop");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, 0f, BoxSize * 0.5f), new Vector3(BoxSize * 0.18f, BoxSize * 1.01f, 0.012f), Tape, false, "TapeFront");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, 0f, -BoxSize * 0.5f), new Vector3(BoxSize * 0.18f, BoxSize * 1.01f, 0.012f), Tape, false, "TapeBack");
                Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0f, BoxSize * 0.5f, 0f), new Vector3(BoxSize * 1.01f, 0.008f, 0.02f), CardboardDark, false, "Seam");
            }
            Finalise(vis.gameObject, null);
            b.vis = vis;

            // four cardboard bits thrown out on pickup (hidden until then)
            b.flaps = new Transform[4];
            b.flapVel = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                var f = Mats.Prim(PrimitiveType.Cube, transform, vis.position, new Vector3(0.3f, 0.02f, 0.3f), i % 2 == 0 ? Cardboard : CardboardDark, false, "BoxBit");
                Finalise(f, null);
                f.SetActive(false);
                b.flaps[i] = f.transform;
            }
            return b;
        }

        /// <summary>Ignore Raycast layer, no shadows, optional material override, recursively.</summary>
        static void Finalise(GameObject g, Material mat)
        {
            Mats.SetLayerRecursive(g, 2);
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                if (mat) r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = mat == null;
            }
        }

        // =====================================================================================================
        // per frame
        // =====================================================================================================

        void Update()
        {
            if (!match || map == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // paused
            float now = Time.time;
            bool running = match.Phase == MatchPhase.Running;
            UpdateBoxes(now, dt, running);
            ExpirePapers(now); // also after the finish, so nothing lingers on the podium lap
            if (running) UpdatePapers(now);
            UpdatePens(now, dt, running);
            if (tipClearAt > 0f && now >= tipClearAt) ClearTip();
        }

        void UpdateBoxes(float now, float dt, bool running)
        {
            for (int bi = 0; bi < boxes.Count; bi++)
            {
                var b = boxes[bi];
                if (b.debrisT >= 0f) AnimateDebris(b, dt);
                if (!b.live)
                {
                    if (now < b.respawnAt) continue;
                    b.live = true; b.popT = 0f;
                    b.vis.gameObject.SetActive(true);
                }
                // bob and spin (a slight tilt makes the spin read even on a cube)
                float t = now * 2.1f + b.phase;
                b.vis.position = b.pos + Vector3.up * (BoxHover + Mathf.Sin(t) * 0.1f);
                b.vis.rotation = Quaternion.Euler(10f, now * 75f + b.phase * 57f, 8f);
                if (b.popT < 1f)
                {
                    b.popT = Mathf.Min(1f, b.popT + dt / 0.35f);
                    float s = EaseOutBack(b.popT);
                    b.vis.localScale = Vector3.one * Mathf.Max(0.01f, s);
                }
                if (!running) continue;

                for (int i = 0; i < holders.Count; i++)
                {
                    var h = holders[i];
                    if (!h || h.held != ItemType.None) continue; // one item at a time: full hands pass through
                    var p = h.owner;
                    if (p == null || !p.rig || p.finished) continue;
                    var occ = p.Occ;
                    if (occ == null || !occ.Active) continue;
                    Vector3 d = p.Pos - b.pos;
                    if (d.y * d.y > 4f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude > PickupRadius * PickupRadius) continue;
                    Pickup(b, h, now);
                    break;
                }
            }
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float a = x - 1f;
            return 1f + c3 * a * a * a + c1 * a * a;
        }

        void Pickup(Box b, ItemHolder h, float now)
        {
            var p = h.owner;
            var item = b.fixedItem != ItemType.None ? b.fixedItem : RollItem(PlaceOf(p), holders.Count);
            h.Give(item);
            b.live = false;
            b.respawnAt = now + BoxRespawn;
            b.vis.gameObject.SetActive(false);
            // cardboard bits burst out of the box
            Vector3 fwd = Flat(p.rig.transform.forward);
            for (int i = 0; i < b.flaps.Length; i++)
            {
                var f = b.flaps[i];
                f.gameObject.SetActive(true);
                f.position = b.vis.position;
                f.rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f);
                f.localScale = new Vector3(0.3f, 0.02f, 0.3f);
                float a = i * Mathf.PI * 0.5f + Random.Range(-0.4f, 0.4f);
                b.flapVel[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(1.5f, 2.6f) + Vector3.up * Random.Range(2.5f, 4f) + fwd * 1.5f;
            }
            b.debrisT = 0f;
            Sfx.Play("coin", b.pos, 0.7f, 1.35f);
            Sfx.Play("click", b.pos, 0.6f, 0.7f); // cardboard rip

            // solo player feedback; party players see their item on their phone and view label
            if (!match.isParty && p == match.human && p.input && match.hud)
            {
                match.hud.Flash(ItemHolder.DisplayName(item) + "!", 0.9f);
                if (item == ItemType.Leftovers)
                {
                    // what this odd item does, every time it is picked up
                    tipShown = true;
                    itemTip = ForgottenLeftoversItem.Description;
                    match.SetTipLine(itemTip);
                    tipClearAt = now + 4f;
                }
                else if (!tipShown)
                {
                    tipShown = true;
                    // device-correct wording (follows the last input used, not the platform)
                    itemTip = "Got an item! " + InputPrompts.UseItem + " to use it.";
                    match.SetTipLine(itemTip);
                    tipClearAt = now + 5f;
                }
            }
        }

        void AnimateDebris(Box b, float dt)
        {
            b.debrisT += dt;
            const float life = 0.8f;
            float shrink = Mathf.Clamp01((life - b.debrisT) / 0.3f);
            for (int i = 0; i < b.flaps.Length; i++)
            {
                var f = b.flaps[i];
                b.flapVel[i].y -= 12f * dt;
                Vector3 np = f.position + b.flapVel[i] * dt;
                if (np.y < b.pos.y + 0.02f) { np.y = b.pos.y + 0.02f; b.flapVel[i] *= 0.5f; b.flapVel[i].y = 0f; }
                f.position = np;
                f.Rotate(540f * dt, 0f, 360f * dt, Space.Self);
                f.localScale = new Vector3(0.3f * shrink, 0.02f, 0.3f * shrink);
            }
            if (b.debrisT >= life)
            {
                b.debrisT = -1f;
                for (int i = 0; i < b.flaps.Length; i++) b.flaps[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Leaders mostly get paper (defend), the back of the pack mostly pens and protein (catch up).</summary>
        static ItemType RollItem(int place, int count)
        {
            float t = count > 1 ? Mathf.Clamp01((place - 1f) / (count - 1f)) : 0f; // 0 = leader, 1 = last
            float wPaper = Mathf.Lerp(0.5f, 0.12f, t);
            float wPen = Mathf.Lerp(0.2f, 0.48f, t);
            float wProtein = Mathf.Lerp(0.3f, 0.40f, t);
            var lo = ForgottenLeftoversItem.Load();
            float wLeft = Mathf.Max(0f, Mathf.Lerp(lo.rollWeightLeader, lo.rollWeightLast, t)); // a catch-up item, like the bar
            float r = Random.value * (wPaper + wPen + wProtein + wLeft);
            if (r < wPaper) return ItemType.PaperStack;
            if (r < wPaper + wPen) return ItemType.Pen;
            if (r < wPaper + wPen + wProtein) return ItemType.ProteinBar;
            return ItemType.Leftovers;
        }

        void ClearTip()
        {
            tipClearAt = -1f;
            if (match) match.ClearTipLine(itemTip); // never wipes a wipeout tip that replaced it
        }

        // =====================================================================================================
        // standings helpers (same ordering as RaceMatch: finished first by time, then race progress)
        // =====================================================================================================

        static bool Ahead(Participant a, Participant b)
        {
            if (a.finished != b.finished) return a.finished;
            if (a.finished) return a.finishTime < b.finishTime;
            return a.progress > b.progress;
        }

        /// <summary>1-based race place.</summary>
        public int PlaceOf(Participant p)
        {
            int place = 1;
            for (int i = 0; i < holders.Count; i++)
            {
                var h = holders[i];
                if (!h || h.owner == null || h.owner == p) continue;
                if (Ahead(h.owner, p)) place++;
            }
            return place;
        }

        /// <summary>The rider directly ahead in race order that is still racing (and seated, when requireActive). Null for the leader.</summary>
        public Participant NextAhead(Participant p, bool requireActive)
        {
            Participant best = null;
            for (int i = 0; i < holders.Count; i++)
            {
                var h = holders[i];
                if (!h) continue;
                var q = h.owner;
                if (q == null || q == p || q.finished || !q.rig) continue;
                if (requireActive && (q.Occ == null || !q.Occ.Active)) continue;
                if (q.progress <= p.progress) continue;
                if (best == null || q.progress < best.progress) best = q;
            }
            return best;
        }

        /// <summary>Is any seated rider within `range` metres behind p (and roughly in line, so a dropped stack can catch them)?</summary>
        public bool SomeoneBehind(Participant p, float range)
        {
            if (p == null || !p.rig) return false;
            Vector3 fwd = Flat(p.rig.transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            for (int i = 0; i < holders.Count; i++)
            {
                var h = holders[i];
                if (!h) continue;
                var q = h.owner;
                if (q == null || q == p || q.finished || !q.rig || q.Occ == null || !q.Occ.Active) continue;
                Vector3 d = q.Pos - p.Pos; d.y = 0f;
                if (d.sqrMagnitude > range * range) continue;
                if (Vector3.Dot(d, fwd) > -0.5f) continue;               // not behind
                if (Mathf.Abs(Vector3.Dot(d, right)) > 3f) continue;     // too far off to the side
                return true;
            }
            return false;
        }

        /// <summary>True when the racing line ahead of p is straight for ~15 m and p is heading along it.</summary>
        /// <summary>True when the rider is inside one of the map's noBoostZones, or will be within <paramref name="ahead"/> metres
        /// along its heading (bots hold speed items there).</summary>
        public bool NearNoBoostZone(Participant p, float ahead)
        {
            var z = map != null ? map.noBoostZones : null;
            if (z == null || z.Count == 0 || p == null || !p.rig) return false;
            Vector3 a = p.Pos, f = p.rig.transform.forward; f.y = 0f;
            Vector3 b = a + (f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.zero) * ahead;
            for (int i = 0; i < z.Count; i++)
            {
                var bz = z[i];
                a.y = bz.center.y; b.y = bz.center.y;
                if (bz.Contains(a) || bz.Contains(b) || bz.Contains((a + b) * 0.5f)) return true;
            }
            return false;
        }

        public bool OnStraight(Participant p)
        {
            var cl = map != null ? map.centerline : null;
            if (cl == null || cl.Count < 12 || p == null || !p.rig) return false;
            int n = cl.Count, best = 0; float bd = float.MaxValue;
            Vector3 pos = p.Pos;
            for (int i = 0; i < n; i++) { float d = (cl[i] - pos).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            // look ahead by distance rather than index so it works for any point density
            int far = best; float run = 0f;
            for (int k = 0; k < n && run < 15f; k++) { run += Vector3.Distance(cl[far], cl[(far + 1) % n]); far = (far + 1) % n; }
            Vector3 d0 = Flat(cl[(best + 1) % n] - cl[best]);
            Vector3 mid = Flat(cl[(far + n - 1) % n] - cl[(best + 1) % n]);
            Vector3 d1 = Flat(cl[far] - cl[(far + n - 1) % n]);
            if (Vector3.Angle(d0, d1) > 12f || Vector3.Angle(d0, mid) > 8f) return false;
            return Vector3.Dot(Flat(p.rig.transform.forward), d0) > 0.85f;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            float m = v.magnitude;
            return m > 1e-4f ? v / m : Vector3.forward;
        }

        // =====================================================================================================
        // using items
        // =====================================================================================================

        /// <summary>Racing, seated, not finished, controls unlocked.</summary>
        public bool CanUse(Participant p)
        {
            if (!match || p == null || !p.rig || p.finished) return false;
            if (match.Phase != MatchPhase.Running) return false;
            var occ = p.Occ; var m = p.Motor;
            return occ != null && occ.Active && m && !m.controlsLocked;
        }

        /// <summary>Called by ItemHolder.TryUse after the checks; the item has already left the holder.</summary>
        public void Use(Participant p, ItemHolder h, ItemType item)
        {
            switch (item)
            {
                case ItemType.PaperStack: DropPaper(p); break;
                case ItemType.Pen: ThrowPen(p); break;
                case ItemType.ProteinBar:
                    h.StartBoost(DrivesMusic(p));
                    Sfx.Play("whoosh", p.Pos, 0.8f, 1.25f);
                    Sfx.Play("push", p.Pos, 0.6f, 0.7f); // the crunchy bite
                    break;
                case ItemType.Leftovers:
                {
                    // eat: a squelchy bite now; the gas (and its sound) starts after the short eating cue
                    var gas = LeftoversBoost.For(p.rig);
                    if (gas) gas.TryStart(!match.isParty && p == match.human && p.input);
                    Sfx.Play("push", p.Pos, 0.55f, 0.55f);
                    break;
                }
            }
            if (!match.isParty && p == match.human && p.input)
            {
                Haptics.Pulse(item == ItemType.ProteinBar ? 50 : item == ItemType.Leftovers ? 30 : 25);
                if (tipClearAt > 0f) ClearTip();
            }
        }

        /// <summary>Whose protein boost speeds up the music: the solo human, or any human in party mode (same rule as
        /// RaceMatch's final-lap pitch). Bots never do.</summary>
        bool DrivesMusic(Participant p)
        {
            if (!match || p == null) return false;
            return match.isParty ? (p.isHuman || p.IsPartyHuman || p == match.human) : p == match.human;
        }

        /// <summary>A paper stack or pen got someone: a giggle at the victim.</summary>
        /// <summary>Seconds between giggles: the clip is 3 s long, and two hits in quick succession should not stack laughs.</summary>
        public static float GiggleCooldown = 1.6f;
        static float nextGiggle;

        static void Giggle(Participant victim)
        {
            if (Time.unscaledTime < nextGiggle) return;
            nextGiggle = Time.unscaledTime + GiggleCooldown;
            Sfx.Play("giggle", victim.Pos + Vector3.up * 1.2f, 0.9f, Random.Range(0.95f, 1.08f));
        }

        // ---- paper stack ----

        void DropPaper(Participant p)
        {
            Vector3 fwd = Flat(p.rig.transform.forward);
            Vector3 pos = Floor(p.Pos - fwd * PaperBehind); // the chair origin sits on the floor, so this is the fallback height
            if (papers.Count >= MaxPapers)
            {
                RemovePaperObstacle(papers[0]);
                if (papers[0].tr) Destroy(papers[0].tr.gameObject);
                papers.RemoveAt(0);
            }
            var ps = new PaperStack { pos = pos, dropper = p, droppedAt = Time.time, tr = BuildPaper(pos) };
            // register the stack as a static obstacle so RaceMatch's bot pathing steers around it
            if (map != null && map.obstacles != null)
            {
                ps.obstacle = new Vector3(pos.x, pos.z, PaperRadius);
                map.obstacles.Add(ps.obstacle);
                ps.hasObstacle = true;
            }
            papers.Add(ps);
            Sfx.Play("whoosh", pos, 0.45f, 1.7f); // paper flutter
        }

        void RemovePaperObstacle(PaperStack ps)
        {
            if (ps == null || !ps.hasObstacle) return;
            ps.hasObstacle = false;
            if (map == null || map.obstacles == null) return;
            // search from the end: paper entries are appended after the map's static obstacles
            int idx = map.obstacles.LastIndexOf(ps.obstacle);
            if (idx >= 0) map.obstacles.RemoveAt(idx);
        }

        void RemoveAllPaperObstacles()
        {
            for (int i = papers.Count - 1; i >= 0; i--) RemovePaperObstacle(papers[i]);
        }

        Transform BuildPaper(Vector3 floorPos)
        {
            var root = new GameObject("PaperStack").transform;
            root.SetParent(transform, false);
            root.position = floorPos;
            root.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var e = ContentRegistry.Instance.PropEntryFor("d_papers");
            if (e != null && e.model)
            {
                // the CC0 scattered-papers model as the spill underneath; it is nearly flat, so a height fit can blow
                // its footprint up to metres: clamp it to the slip footprint
                var fit = ModelFitter.Fit(e.model, root, 0.04f, e.yaw, new Vector3(0f, 0.022f, 0f)).transform;
                var bb = ModelFitter.LocalBounds(fit, root);
                float foot = Mathf.Max(bb.size.x, bb.size.z);
                float want = PaperRadius * 1.9f;
                if (foot > 1e-4f && (foot > want || foot < want * 0.5f))
                {
                    float k = want / foot;
                    fit.localScale = new Vector3(fit.localScale.x * k, fit.localScale.y, fit.localScale.z * k); // keep it flat
                }
            }
            else
            {
                // loose sheets fanned out around the stack (above the lane dashes, so no z-fighting)
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 1.7f + Random.Range(-0.3f, 0.3f);
                    var s = Mats.Prim(PrimitiveType.Cube, root, new Vector3(Mathf.Cos(a) * 0.45f, 0.026f + i * 0.002f, Mathf.Sin(a) * 0.45f), new Vector3(0.42f, 0.008f, 0.56f), i % 2 == 0 ? Paper : PaperShade, false, "Sheet");
                    s.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f);
                }
            }
            // the stack itself: a few slightly skewed reams, plus a sticky note on top so it reads at speed
            float y = 0.03f;
            for (int i = 0; i < 4; i++)
            {
                var ream = Mats.Prim(PrimitiveType.Cube, root, new Vector3(Random.Range(-0.03f, 0.03f), y + 0.02f, Random.Range(-0.03f, 0.03f)), new Vector3(0.5f, 0.04f, 0.66f), i % 2 == 0 ? Paper : PaperShade, false, "Ream");
                ream.transform.localRotation = Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f);
                y += 0.042f;
            }
            var note = Mats.Prim(PrimitiveType.Cube, root, new Vector3(0.08f, y + 0.004f, -0.1f), new Vector3(0.16f, 0.006f, 0.16f), Sticky, false, "StickyNote");
            note.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
            Finalise(root.gameObject, null);
            return root;
        }

        /// <summary>Age out dropped stacks: at PaperLife - PaperShrinkTime the stack stops being a hazard and its bot
        /// obstacle is removed (RemovePaperObstacle), it scales down, and at PaperLife it is destroyed and dropped from
        /// the list. Iterates backwards so RemoveAt is safe; no allocations.</summary>
        void ExpirePapers(float now)
        {
            for (int pi = papers.Count - 1; pi >= 0; pi--)
            {
                var ps = papers[pi];
                float age = now - ps.droppedAt;
                if (age < PaperLife - PaperShrinkTime) continue;
                if (!ps.expiring)
                {
                    ps.expiring = true;
                    RemovePaperObstacle(ps);
                }
                if (age >= PaperLife)
                {
                    if (ps.tr) Destroy(ps.tr.gameObject);
                    papers.RemoveAt(pi);
                    continue;
                }
                if (ps.tr)
                {
                    float k = Mathf.Clamp01((PaperLife - age) / PaperShrinkTime);
                    ps.tr.localScale = Vector3.one * (k * k);
                }
            }
        }

        void UpdatePapers(float now)
        {
            float reach = PaperRadius + 0.3f;
            for (int pi = 0; pi < papers.Count; pi++)
            {
                var ps = papers[pi];
                if (ps.expiring) continue;
                for (int i = 0; i < holders.Count; i++)
                {
                    var h = holders[i];
                    if (!h) continue;
                    var p = h.owner;
                    if (p == null || !p.rig || p.finished) continue;
                    var occ = p.Occ;
                    if (occ == null || !occ.Active) continue;                        // never hit an ejected rider
                    if (p == ps.dropper && now - ps.droppedAt < DropperImmunity) continue;
                    // Lead playtest Nov 5: a slipped rider is reset to the last gate, rolls back over the same stack and
                    // slips again (one bot fell 59 times in one race). Grace after any slip, and per stack.
                    if (slipGraceUntil.TryGetValue(p, out float graceEnd) && now < graceEnd) continue;
                    if (ps.trippedAt.TryGetValue(p, out float tripped) && now - tripped < SameStackGrace) continue;
                    Vector3 d = p.Pos - ps.pos;
                    if (d.y > 1f || d.y < -1f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude > reach * reach) continue;
                    var m = p.Motor;
                    if (!m || m.Speed < SlipSpeed) continue;                          // slow riders roll over it
                    ps.trippedAt[p] = now;
                    slipGraceUntil[p] = now + SlipGrace;
                    Slip(p, ps);
                }
            }
        }

        void Slip(Participant p, PaperStack ps)
        {
            Vector3 v = p.Motor.Body.linearVelocity; v.y = 0f;
            Vector3 dir = (v.sqrMagnitude > 0.01f ? v.normalized : Flat(p.rig.transform.forward)) * 2.5f + Vector3.up * 1.2f;
            Sfx.Play("squeak", ps.pos, 0.9f, 0.75f);
            // Occupant.Slip = Eject with reason "slip" plus a yaw spin on the empty chair (physics workstream helper)
            // giggle only when it actually threw someone else (the dropper slipping on their own stack is not a hit)
            if (p.Occ.Slip(dir) && p != ps.dropper) Giggle(p);
            if (ps.tr) ps.tr.Rotate(0f, Random.Range(-35f, 35f), 0f); // the stack gets scuffed, but stays until PaperLife
        }

        // ---- pen ----

        void ThrowPen(Participant p)
        {
            Vector3 fwd = Flat(p.rig.transform.forward);
            float floorY = p.Pos.y;
            var pen = new Pen
            {
                pos = p.Pos + fwd * 1.1f + Vector3.up * PenHeight,
                dir = fwd,
                floorY = floorY,
                thrower = p,
                target = NextAhead(p, true),
                born = Time.time,
            };
            var m = p.Motor;
            float forwardSpeed = m ? Mathf.Max(0f, Vector3.Dot(m.Body.linearVelocity, fwd)) : 0f;
            pen.speed = PenSpeed + forwardSpeed * 0.6f;
            pen.tr = BuildPen(pen.pos, fwd);
            pens.Add(pen);
            Sfx.Play("whoosh", pen.pos, 0.7f, 1.9f);
        }

        Transform BuildPen(Vector3 pos, Vector3 dir)
        {
            var root = new GameObject("Pen").transform;
            root.SetParent(transform, false);
            root.position = pos;
            root.rotation = Quaternion.LookRotation(dir);
            var body = new GameObject("Body").transform; // scaled ~1.6x a real pen so it reads at race distance
            body.SetParent(root, false);
            body.localScale = Vector3.one * 1.6f;
            Quaternion alongZ = Quaternion.Euler(90f, 0f, 0f);
            var barrel = Mats.Prim(PrimitiveType.Cylinder, body, Vector3.zero, new Vector3(0.045f, 0.13f, 0.045f), PenBlue, false, "Barrel");
            barrel.transform.localRotation = alongZ;
            var cone = Mats.Prim(PrimitiveType.Cylinder, body, new Vector3(0f, 0f, 0.15f), new Vector3(0.03f, 0.025f, 0.03f), new Color(0.8f, 0.82f, 0.85f), false, "Tip");
            cone.transform.localRotation = alongZ;
            Mats.Prim(PrimitiveType.Sphere, body, new Vector3(0f, 0f, 0.178f), Vector3.one * 0.016f, new Color(0.1f, 0.1f, 0.12f), false, "Point");
            var cap = Mats.Prim(PrimitiveType.Cylinder, body, new Vector3(0f, 0f, -0.14f), new Vector3(0.05f, 0.025f, 0.05f), new Color(0.08f, 0.15f, 0.5f), false, "Cap");
            cap.transform.localRotation = alongZ;
            Mats.Prim(PrimitiveType.Cube, body, new Vector3(0f, 0.028f, -0.09f), new Vector3(0.008f, 0.008f, 0.09f), new Color(0.8f, 0.82f, 0.85f), false, "Clip");
            Finalise(root.gameObject, null);

            if (!penTrailMat) penTrailMat = Mats.Trail(Color.white);
            var tgo = new GameObject("Trail");
            tgo.layer = 2;
            tgo.transform.SetParent(root, false);
            tgo.transform.localPosition = new Vector3(0f, 0f, -0.25f);
            var tr = tgo.AddComponent<TrailRenderer>();
            tr.sharedMaterial = penTrailMat;
            tr.time = 0.3f; tr.minVertexDistance = 0.1f;
            tr.startWidth = 0.09f; tr.endWidth = 0f;
            tr.startColor = new Color(0.45f, 0.65f, 1f, 0.8f);
            tr.endColor = new Color(0.45f, 0.65f, 1f, 0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            return root;
        }

        void UpdatePens(float now, float dt, bool running)
        {
            for (int i = pens.Count - 1; i >= 0; i--)
            {
                var pen = pens[i];
                float age = now - pen.born;
                if (!running || age > PenLife || !pen.tr) { KillPen(i, running); continue; }

                // homing: turn-rate limited toward the target's seat; lose the lock if they get thrown off
                var tgt = pen.target;
                bool locked = tgt != null && tgt.rig && !tgt.finished && tgt.Occ != null && tgt.Occ.Active;
                if (!locked) pen.target = null;
                float wantY = pen.floorY + PenHeight;
                if (locked && age > PenArmDelay)
                {
                    Vector3 to = tgt.Pos - pen.pos; to.y = 0f;
                    if (to.sqrMagnitude > 0.01f)
                        pen.dir = Vector3.RotateTowards(pen.dir, to.normalized, PenTurnDeg * Mathf.Deg2Rad * dt, 0f);
                    wantY = tgt.Pos.y + PenHeight;
                }
                pen.dir.y = 0f;
                pen.dir = pen.dir.sqrMagnitude > 1e-4f ? pen.dir.normalized : Vector3.forward;

                float step = pen.speed * dt;
                // walls, desks and big props stop it (chairs, ragdolls and our visuals are masked out)
                if (Physics.Raycast(pen.pos, pen.dir, out var hit, step + 0.2f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    Sfx.Play("click", hit.point, 0.8f, 1.4f);
                    KillPen(i, false);
                    continue;
                }
                pen.pos += pen.dir * step;
                pen.pos.y = Mathf.MoveTowards(pen.pos.y, wantY, 2f * dt);

                // any seated rider except the thrower can be hit (the homing target is just the likeliest)
                Participant victim = null;
                for (int k = 0; k < holders.Count; k++)
                {
                    var h = holders[k];
                    if (!h) continue;
                    var q = h.owner;
                    if (q == null || q == pen.thrower || !q.rig || q.finished) continue;
                    var occ = q.Occ;
                    if (occ == null || !occ.Active) continue;
                    Vector3 d = q.Pos - pen.pos;
                    if (pen.pos.y < q.Pos.y - 0.2f || pen.pos.y > q.Pos.y + 2.2f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude <= PenHitRadius * PenHitRadius) { victim = q; break; }
                }
                if (victim != null)
                {
                    Sfx.Play("hit", pen.pos, 1f, 1.1f);
                    victim.Occ.Eject(pen.dir * 3f + Vector3.up * 1.5f, "pen");
                    Giggle(victim); // victims are seated (checked above), so this hit always ejected
                    KillPen(i, false);
                    continue;
                }

                pen.tr.position = pen.pos;
                pen.tr.rotation = Quaternion.LookRotation(pen.dir) * Quaternion.Euler(0f, 0f, age * 900f); // spinning dart
            }
        }

        void KillPen(int i, bool fizzle)
        {
            var pen = pens[i];
            if (fizzle && pen.tr) Sfx.Play("click", pen.pos, 0.4f, 1.8f);
            if (pen.tr) Destroy(pen.tr.gameObject);
            int last = pens.Count - 1;
            pens[i] = pens[last];
            pens.RemoveAt(last);
        }
    }
}
