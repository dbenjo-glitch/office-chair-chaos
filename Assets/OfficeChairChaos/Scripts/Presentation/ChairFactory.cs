using UnityEngine;

namespace OCC
{
    /// <summary>References for a spawned chair + occupant.</summary>
    public class ChairRig : MonoBehaviour
    {
        public ChairMotor motor;
        public Occupant occupant;
        public WheelVisuals wheels;
        public Transform visualRoot;
        public Transform seat;
        public Transform characterVisual;
        public Transform headAnchor;
        public ChairDefinition chairDef;
        public CharacterDefinition characterDef;
        public WheelDefinition wheelDef;
        public bool isPreview;
        /// <summary>Upper-chair pivot on the gas lift (child of Visual). rig.seat is parented under it when present.
        /// Null for H03, placeholder chairs, or when the mesh split failed.</summary>
        public Transform swivel;
        /// <summary>The rider's push pole (visual only). Null when the rig has no character root.</summary>
        public PushStick pushStick;
        /// <summary>Sideways stretch of the chair visual for this rider (1 = as modelled; see SeatFit.SeatRiderWide).</summary>
        public float chairWiden = 1f;
    }

    public static class ChairFactory
    {
        /// <summary>Rounded capsule + 12-gon base colliders (true) or the original boxes (false). Boxes win: an A/B bot run
        /// (Nov 4) showed the rounded set tipped the bar stool forward 25x per 4 races vs 0x with boxes.</summary>
        public static bool roundColliders = false;

        /// <summary>A/B hook for bot playtests: when set, every non-preview chair is built from the definition this
        /// returns (e.g. PlaytestRunner.LegacyStool swaps H04 for an in-memory clone with the pre-Party-Update numbers).
        /// Never set in normal play. Reset each play session.</summary>
        public static System.Func<ChairDefinition, ChairDefinition> DefOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { DefOverride = null; roundColliders = false; }

        public static ChairRig Build(ChairDefinition chair, CharacterDefinition ch, WheelDefinition wheel, Vector3 pos, Quaternion rot, bool preview = false)
        {
            if (!preview && DefOverride != null && chair) chair = DefOverride(chair) ?? chair;
            var root = new GameObject("Chair_" + chair.id + "_" + ch.id);
            root.transform.SetPositionAndRotation(pos, rot);
            var rig = root.AddComponent<ChairRig>();
            rig.chairDef = chair; rig.characterDef = ch; rig.wheelDef = wheel;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            rig.visualRoot = visual;

            bool hasModel = chair.model != null;
            GameObject chairFit = null;
            if (hasModel) chairFit = ModelFitter.Fit(chair.model, visual, chair.visualHeight, chair.visualYaw, Vector3.zero);
            else BuildPlaceholderChair(chair, visual);
            var shape = chairFit ? SeatFit.Chair(chair, chairFit, visual) : null;
            // custom wheels replace the moulded plastic casters instead of sitting beside them
            bool customWheels = !hasModel || wheel.id != "W03";
            bool canCut = shape != null && shape.CanCutCasters;
            bool useNoCasters = hasModel && customWheels && canCut;
            MeshFilter chairMF = hasModel && chairFit ? chairFit.GetComponentInChildren<MeshFilter>() : null;

            var seat = new GameObject("Seat").transform;
            seat.SetParent(root.transform, false);
            seat.localPosition = new Vector3(0, chair.seatHeight, 0);
            rig.seat = seat;

            var charRoot = new GameObject("Character").transform;
            charRoot.SetParent(seat, false);
            charRoot.localPosition = new Vector3(0, -chair.seatHeight + chair.characterLift, 0);
            if (ch.model)
            {
                var charFit = ModelFitter.Fit(ch.model, charRoot, ch.seatedHeight, ch.modelYaw, Vector3.zero);
                // measured with charFit at its fitted pose under charRoot, which is never offset (placement offsets go on
                // charRoot), so SeatFit's and CharacterRig's per-rider caches hold the same shape whatever chair the
                // rider is spawned on first
                var body = SeatFit.Character(ch, charFit, charRoot);
                string tag = ch.id + "/" + chair.id; // same order as SeatFit.SeatNudge keys
                Vector3 p; // charRoot position in chair-root space
                if (shape != null && body != null)
                {
                    // measured fit of the whole rider against the whole chair (SeatFit.SeatRider)
                    // a rider wider than the armrests gets a widened copy of the chair (SeatFit.SeatRiderWide)
                    if (SeatFit.FitRiders && SeatFit.SeatRiderWide(chair, shape, body, tag, out var fit, out var used))
                    {
                        p = fit.root;
                        shape = used;
                        rig.chairWiden = used.widen;
                    }
                    else
                    {
                        p = SeatFit.LegacyRoot(shape, body);
                        if (SeatFit.FitRiders && SeatFit.LogFit) Debug.LogWarning("[OCC seat] " + tag + ": measured fit unavailable, single-point placement " + p.ToString("F3"));
                    }
                }
                else
                {
                    // placeholder / unreadable chair or rider mesh: the original fixed placement
                    p = new Vector3(0f, chair.characterLift, ch.forwardOffset);
                    if (SeatFit.LogFit) Debug.LogWarning("[OCC seat] " + tag + ": " + (shape == null ? "chair" : "rider") + " not measured, fixed placement");
                }
                // optional per-asset data overrides and the play-mode nudge. charRoot sits under Seat (identity rotation
                // at localPosition (0, seatHeight, 0)), so its local position is the chair-space position minus that.
                p += chair.riderOffset + ch.seatOffset + SeatFit.SeatNudgeFor(ch.id, chair.id);
                charRoot.localPosition = p - new Vector3(0f, chair.seatHeight, 0f);
                CharacterRig.Attach(rig, ch, charFit, charRoot);
            }
            else BuildPlaceholderCharacter(ch, charRoot);
            rig.characterVisual = charRoot;

            // chair meshes from the shape the rider was fitted against (widened for a wide rider)
            if (chairMF && shape != null)
            {
                // every variant carries welded, crease-aware smooth normals (round cushions, crisp star base).
                // Split chairs have neither full mesh; the swivel block below assigns base + upper instead.
                if (useNoCasters && shape.noCasterMesh) chairMF.sharedMesh = shape.noCasterMesh;
                else if (shape.smoothMesh) chairMF.sharedMesh = shape.smoothMesh;
                else if (shape.widen != 1f && !shape.upperMesh)
                    Debug.LogWarning("[OCC seat] " + chair.id + ": widened chair has no full mesh to show");
            }
            Vector3[] casterPts = canCut ? shape.casters : null;
            float casterSize = shape != null ? shape.casterSize : 0.1f;

            // seat swivel: the upper chair (and the rider on rig.seat) turns and rocks on the gas lift.
            // Presentation only; colliders, HeadAnchor and the lance stay on the root.
            if (chairMF && shape != null && shape.upperMesh)
            {
                Mesh baseM = useNoCasters ? shape.baseMeshNoCasters : shape.baseMesh;
                Mesh upperM = useNoCasters ? shape.upperMeshNoCasters : shape.upperMesh;
                if (baseM && upperM)
                {
                    var swivel = BuildSwivel(visual, chairMF, baseM, upperM, shape.splitPivot);
                    seat.SetParent(swivel, true);
                    rig.swivel = swivel;
                    root.AddComponent<ChairSway>().Init(rig, swivel); // binds to rig.motor lazily
                }
            }

            var head = new GameObject("HeadAnchor").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0, chair.seatHeight + 1.25f + chair.characterLift, 0);
            rig.headAnchor = head;

            // push pole in the rider's hand (under the character root, so a thrown rider keeps hold of it).
            // Built before the layer pass below so race chairs put it on the Chair layer with the rest of the rider.
            rig.pushStick = PushStick.Attach(rig);

            rig.wheels = root.AddComponent<WheelVisuals>();

            if (preview)
            {
                rig.isPreview = true;
                rig.wheels.Init(null, chair, wheel, customWheels, casterPts, casterSize);
                return rig;
            }

            // physics
            int chairLayer = LayerMask.NameToLayer("Chair");
            var rb = root.AddComponent<Rigidbody>();
            var slick = new PhysicsMaterial("chair") { dynamicFriction = 0.15f, staticFriction = 0.15f, bounciness = 0.25f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };

            // rounded body: glancing hits slide off instead of catching on box corners
            var bodyCol = new GameObject("BodyCollider");
            bodyCol.transform.SetParent(root.transform, false);
            float top = chair.seatHeight + 1.15f + chair.characterLift;
            var baseCol = new GameObject("BaseCollider");
            baseCol.transform.SetParent(root.transform, false);
            if (roundColliders)
            {
                var cap = bodyCol.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = chair.bodyWidth * 0.5f;
                cap.height = Mathf.Max(top - 0.25f, chair.bodyWidth);
                cap.center = new Vector3(0, (0.25f + top) * 0.5f, 0);
                cap.material = slick;
                // round star base: 12-sided convex prism
                var bmc = baseCol.AddComponent<MeshCollider>();
                bmc.convex = true; // set before the mesh so a dynamic body never sees a concave collider
                bmc.sharedMesh = BasePrism(chair.supportRadius + 0.04f);
                bmc.material = slick;
            }
            else
            {
                var box = bodyCol.AddComponent<BoxCollider>();
                box.center = new Vector3(0, (0.25f + top) * 0.5f, 0);
                box.size = new Vector3(chair.bodyWidth, top - 0.25f, chair.bodyWidth);
                box.material = slick;
                var bbox = baseCol.AddComponent<BoxCollider>();
                float d = chair.supportRadius * 2f + 0.08f;
                bbox.center = new Vector3(0, 0.16f, 0);
                bbox.size = new Vector3(d, 0.1f, d);
                bbox.material = slick;
            }

            // caster contact points (measured moulded casters, else the ring) and their bump stops: one frictionless
            // sphere per caster whose bottom is the wheel bottom (root y = 0). PhysX's contact keeps the wheels at the
            // floor when a load outgrows the caster springs; grip stays ChairMotor's (see ChairMotor caster contact).
            // (SeatFit measures in Visual space; Visual sits at the root, but keep the offset explicit)
            Vector3 vOff = visual.localPosition;
            Vector3[] measuredRoot = null;
            if (casterPts != null)
            {
                measuredRoot = new Vector3[casterPts.Length];
                for (int i = 0; i < casterPts.Length; i++) measuredRoot[i] = casterPts[i] + vOff;
            }
            Vector3[] supports = ChairMotor.CasterPoints(chair, measuredRoot);
            Collider[] stops = null;
            if (!ChairMotor.LegacyCasterSprings)
            {
                var frictionless = new PhysicsMaterial("caster") { dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };
                var stopRoot = new GameObject("CasterStops").transform;
                stopRoot.SetParent(root.transform, false);
                stops = new Collider[supports.Length];
                float r = Mathf.Max(0.005f, ChairMotor.BumpRadius);
                // the moulded casters' own convex shape when SeatFit measured them (a tilted chair then rests on the
                // caster's real rim, which a small sphere would let dip into the floor), else a sphere per caster
                var hulls = canCut && shape.casterHulls != null && shape.casterHulls.Length == supports.Length ? shape.casterHulls : null;
                for (int i = 0; i < supports.Length; i++)
                {
                    var go = new GameObject("Stop" + i);
                    go.transform.SetParent(stopRoot, false);
                    Collider col = null;
                    if (hulls != null && hulls[i] != null && hulls[i].Length >= 4) col = CasterHull(go, hulls[i], vOff);
                    if (!col)
                    {
                        var sc = go.AddComponent<SphereCollider>();
                        sc.radius = r;
                        sc.center = supports[i] + new Vector3(0f, r, 0f);
                        col = sc;
                    }
                    col.sharedMaterial = frictionless;
                    stops[i] = col;
                }
            }

            Mats.SetLayerRecursive(root, chairLayer);

            var motor = root.AddComponent<ChairMotor>();
            motor.Init(chair, supports);
            motor.SetBumpStops(stops);
            rig.motor = motor;
            var occ = root.AddComponent<Occupant>();
            occ.Init(motor, seat, charRoot);
            rig.occupant = occ;
            rig.isPreview = preview;
            rig.wheels.Init(motor, chair, wheel, customWheels, casterPts, casterSize);
            root.AddComponent<SeatAnimator>().Init(rig);
            root.AddComponent<ChairAudio>().Init(rig); // play chairs only: previews returned above, silent
            return rig;
        }

        static readonly System.Collections.Generic.Dictionary<Vector3[], Mesh> hullCache = new System.Collections.Generic.Dictionary<Vector3[], Mesh>();

        /// <summary>Convex bump-stop collider from one moulded caster's vertices (Visual space + offset = root space).
        /// The point cloud is cooked as a convex hull; the mesh is cached per point set (SeatFit caches the shapes).
        /// Null if cooking fails.</summary>
        static Collider CasterHull(GameObject go, Vector3[] pts, Vector3 offset)
        {
            if (!hullCache.TryGetValue(pts, out var m) || !m)
            {
                var v = new Vector3[pts.Length];
                for (int i = 0; i < v.Length; i++) v[i] = pts[i] + offset;
                var tri = new int[(v.Length - 2) * 3];
                for (int i = 0; i < v.Length - 2; i++) { tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = i + 2; }
                m = new Mesh { name = "CasterHull" };
                m.vertices = v;
                m.triangles = tri;
                m.RecalculateBounds();
                hullCache[pts] = m;
            }
            var mc = go.AddComponent<MeshCollider>();
            mc.convex = true; // before the mesh: a dynamic body never sees a concave collider
            mc.sharedMesh = m;
            if (!mc.sharedMesh) { Object.Destroy(mc); return null; }
            return mc;
        }

        /// <summary>Measure, smooth and split every chair model once (SeatFit caches per definition) so the first spawn
        /// of each chair type does not hitch mid-race. Call during boot or a loading screen; repeat calls are cheap
        /// (cache hits). Example: ChairFactory.PrewarmChairs(ContentRegistry.Instance.chairs).</summary>
        public static void PrewarmChairs(System.Collections.Generic.IList<ChairDefinition> chairs)
        {
            if (chairs == null || chairs.Count == 0) return;
            // stays active: SeatFit raycasts against a temporary collider, which an inactive object would ignore
            var tmp = new GameObject("OCC_ChairPrewarm");
            tmp.transform.position = new Vector3(0f, -500f, 0f);
            try
            {
                for (int i = 0; i < chairs.Count; i++)
                {
                    var c = chairs[i];
                    if (!c || !c.model) continue;
                    var space = new GameObject("Visual_" + c.id).transform;
                    space.SetParent(tmp.transform, false);
                    var fit = ModelFitter.Fit(c.model, space, c.visualHeight, c.visualYaw, Vector3.zero);
                    SeatFit.Chair(c, fit, space);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC chairs] prewarm failed: " + e.Message); }
            finally
            {
                if (Application.isPlaying) Object.Destroy(tmp);
                else Object.DestroyImmediate(tmp);
            }
        }

        /// <summary>Measure every rider and solve every rider x chair seat fit up front (SeatFit caches them), so the first
        /// spawn of a new combination does not spend its time mid-countdown (desktop: ~15-30 ms per rider, ~10-40 ms per
        /// combination; WebGL slower). Chairs must be measured first (PrewarmChairs). Synchronous: prefer
        /// <see cref="PrewarmSeatsRoutine"/> at runtime. Repeat calls are cache hits.</summary>
        public static void PrewarmSeats(System.Collections.Generic.IList<ChairDefinition> chairs, System.Collections.Generic.IList<CharacterDefinition> characters)
        {
            if (chairs == null || characters == null || !SeatFit.FitRiders) return;
            for (int i = 0; i < characters.Count; i++)
            {
                var body = PrewarmRider(characters[i]);
                if (body == null) continue;
                for (int j = 0; j < chairs.Count; j++) PrewarmCombo(chairs[j], characters[i], body);
            }
        }

        /// <summary>Time-sliced <see cref="PrewarmSeats"/>: one rider measure or one rider x chair fit per frame. Start it
        /// after PrewarmChairs once the menu is up, e.g. StartCoroutine(ChairFactory.PrewarmSeatsRoutine(reg.chairs,
        /// reg.characters)). A spawn that needs a combination first simply computes it then (same result).</summary>
        public static System.Collections.IEnumerator PrewarmSeatsRoutine(System.Collections.Generic.IList<ChairDefinition> chairs, System.Collections.Generic.IList<CharacterDefinition> characters)
        {
            if (chairs == null || characters == null) yield break;
            for (int i = 0; i < characters.Count; i++)
            {
                if (!SeatFit.FitRiders) yield break;
                var body = PrewarmRider(characters[i]);
                if (body == null) continue;
                yield return null;
                for (int j = 0; j < chairs.Count; j++)
                {
                    if (PrewarmCombo(chairs[j], characters[i], body)) yield return null;
                }
            }
        }

        /// <summary>Measures one rider (cache hit when already measured). The temporary model lives for this call only.</summary>
        static SeatFit.CharInfo PrewarmRider(CharacterDefinition ch)
        {
            if (!ch || !ch.model) return null;
            var space = new GameObject("OCC_SeatPrewarm_" + ch.id).transform;
            space.position = new Vector3(0f, -520f, 0f);
            try
            {
                var fit = ModelFitter.Fit(ch.model, space, ch.seatedHeight, ch.modelYaw, Vector3.zero);
                return SeatFit.Character(ch, fit, space);
            }
            catch (System.Exception e) { Debug.LogWarning("[OCC seat] prewarm of " + ch.id + " failed: " + e.Message); return null; }
            finally
            {
                if (Application.isPlaying) Object.Destroy(space.gameObject);
                else Object.DestroyImmediate(space.gameObject);
            }
        }

        /// <summary>Solves one rider x chair fit when the chair is measured. True when it did work (not a cache hit).</summary>
        static bool PrewarmCombo(ChairDefinition chair, CharacterDefinition ch, SeatFit.CharInfo body)
        {
            var shape = chair ? SeatFit.Cached(chair) : null;
            if (shape == null || SeatFit.TryGetFit(chair, ch, out _)) return false;
            try { SeatFit.SeatRiderWide(chair, shape, body, ch.id + "/" + chair.id, out _, out _); }
            catch (System.Exception e) { Debug.LogWarning("[OCC seat] prewarm of " + ch.id + "/" + chair.id + " failed: " + e.Message); }
            return true;
        }

        /// <summary>Split the fitted chair: the base mesh stays on the fitted MeshFilter, the upper mesh goes on a new
        /// "Upper" object under Visual/Swivel at exactly the same world pose, so nothing moves at spawn.</summary>
        static Transform BuildSwivel(Transform visual, MeshFilter fitted, Mesh baseM, Mesh upperM, Vector3 pivot)
        {
            var swivel = new GameObject("Swivel").transform;
            swivel.SetParent(visual, false);
            swivel.localPosition = pivot; // the measured gas-lift centre, so the column top never orbits off-centre
            swivel.localRotation = Quaternion.identity;

            var upper = new GameObject("Upper");
            var ut = upper.transform;
            ut.SetParent(swivel, false);
            var ft = fitted.transform;
            ut.SetPositionAndRotation(ft.position, ft.rotation);
            Vector3 ls = ft.lossyScale, ps = swivel.lossyScale;
            ut.localScale = new Vector3(SafeDiv(ls.x, ps.x), SafeDiv(ls.y, ps.y), SafeDiv(ls.z, ps.z));
            upper.AddComponent<MeshFilter>().sharedMesh = upperM;
            var mr = upper.AddComponent<MeshRenderer>();
            var src = fitted.GetComponent<MeshRenderer>();
            if (src)
            {
                mr.sharedMaterials = src.sharedMaterials;
                mr.shadowCastingMode = src.shadowCastingMode;
                mr.receiveShadows = src.receiveShadows;
            }
            fitted.sharedMesh = baseM;
            return swivel;
        }

        static float SafeDiv(float a, float b) => Mathf.Abs(b) > 1e-6f ? a / b : a;

        static readonly System.Collections.Generic.Dictionary<float, Mesh> basePrisms = new System.Collections.Generic.Dictionary<float, Mesh>();

        /// <summary>Cached 12-sided prism for the convex base collider: y 0.11..0.21, 24 verts, 44 tris.</summary>
        static Mesh BasePrism(float radius)
        {
            if (basePrisms.TryGetValue(radius, out var cached) && cached) return cached;
            const int S = 12;
            const float y0 = 0.11f, y1 = 0.21f;
            var v = new Vector3[S * 2];
            for (int i = 0; i < S; i++)
            {
                float a = i * Mathf.PI * 2f / S;
                float x = Mathf.Sin(a) * radius, z = Mathf.Cos(a) * radius;
                v[i] = new Vector3(x, y1, z);       // top ring
                v[S + i] = new Vector3(x, y0, z);   // bottom ring
            }
            var t = new int[(S * 2 + (S - 2) * 2) * 3];
            int k = 0;
            for (int i = 0; i < S; i++)
            {
                int j = (i + 1) % S;
                // sides, outward-facing (Unity clockwise winding)
                t[k++] = i; t[k++] = S + j; t[k++] = j;
                t[k++] = i; t[k++] = S + i; t[k++] = S + j;
            }
            for (int i = 1; i < S - 1; i++)
            {
                t[k++] = 0; t[k++] = i; t[k++] = i + 1;               // top cap
                t[k++] = S; t[k++] = S + i + 1; t[k++] = S + i;       // bottom cap
            }
            var m = new Mesh { name = "OCC_BasePrism" };
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateBounds();
            basePrisms[radius] = m;
            return m;
        }

        static void BuildPlaceholderChair(ChairDefinition c, Transform v)
        {
            Color col = c.placeholderColor;
            Color metal = new Color(0.55f, 0.56f, 0.6f);
            float sh = c.seatHeight;
            switch (c.id)
            {
                case "H03": // recliner on platform
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(0, 0.12f, 0), new Vector3(1.05f, 0.1f, 1.05f), metal);
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(0, sh - 0.1f, 0.02f), new Vector3(0.9f, 0.35f, 0.85f), col);
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(0, sh + 0.45f, -0.36f), new Vector3(0.9f, 0.85f, 0.25f), col);
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(-0.45f, sh + 0.12f, 0), new Vector3(0.2f, 0.35f, 0.85f), col * 0.9f);
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(0.45f, sh + 0.12f, 0), new Vector3(0.2f, 0.35f, 0.85f), col * 0.9f);
                    break;
                case "H04": // bar stool
                    Mats.Prim(PrimitiveType.Cylinder, v, new Vector3(0, sh, 0), new Vector3(0.45f, 0.04f, 0.45f), col);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 2f + Mathf.PI / 4f;
                        var leg = Mats.Prim(PrimitiveType.Cube, v, new Vector3(Mathf.Sin(a) * 0.17f, sh * 0.5f + 0.05f, Mathf.Cos(a) * 0.17f), new Vector3(0.05f, sh - 0.05f, 0.05f), col * 0.85f);
                        leg.transform.localRotation = Quaternion.Euler(Mathf.Cos(a) * 6f, 0, -Mathf.Sin(a) * 6f);
                    }
                    Mats.Prim(PrimitiveType.Cylinder, v, new Vector3(0, 0.3f, 0), new Vector3(0.42f, 0.015f, 0.42f), col * 0.8f);
                    break;
                default:
                    Mats.Prim(PrimitiveType.Cylinder, v, new Vector3(0, sh * 0.5f + 0.05f, 0), new Vector3(0.06f, sh * 0.5f - 0.05f, 0.06f), metal);
                    for (int i = 0; i < c.casterCount; i++)
                    {
                        float a = (i / (float)c.casterCount) * Mathf.PI * 2f + Mathf.PI / c.casterCount;
                        var leg = Mats.Prim(PrimitiveType.Cube, v, new Vector3(Mathf.Sin(a) * c.supportRadius * 0.5f, 0.1f, Mathf.Cos(a) * c.supportRadius * 0.5f), new Vector3(0.05f, 0.04f, c.supportRadius), metal * 0.7f);
                        leg.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                    }
                    Mats.Prim(PrimitiveType.Cylinder, v, new Vector3(0, sh, 0), new Vector3(0.55f, 0.06f, 0.52f), col);
                    float backH = c.id == "H02" ? 0.95f : 0.65f;
                    Mats.Prim(PrimitiveType.Capsule, v, new Vector3(0, sh + 0.12f + backH * 0.5f, -0.27f), new Vector3(0.52f, backH * 0.5f, 0.08f), col);
                    if (c.id == "H02")
                    {
                        Mats.Prim(PrimitiveType.Cube, v, new Vector3(-0.27f, sh + 0.55f, -0.22f), new Vector3(0.08f, 0.7f, 0.12f), Color.black);
                        Mats.Prim(PrimitiveType.Cube, v, new Vector3(0.27f, sh + 0.55f, -0.22f), new Vector3(0.08f, 0.7f, 0.12f), Color.black);
                    }
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(-0.3f, sh + 0.22f, 0), new Vector3(0.05f, 0.04f, 0.35f), Color.black);
                    Mats.Prim(PrimitiveType.Cube, v, new Vector3(0.3f, sh + 0.22f, 0), new Vector3(0.05f, 0.04f, 0.35f), Color.black);
                    break;
            }
        }

        public static void BuildPlaceholderCharacter(CharacterDefinition c, Transform t)
        {
            // Seated stick-figure placeholder; base at the floor, facing +z.
            float hip = 0.55f;
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(-0.12f, 0.24f, 0.42f), new Vector3(0.13f, 0.48f, 0.13f), c.pantsColor);
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(0.12f, 0.24f, 0.42f), new Vector3(0.13f, 0.48f, 0.13f), c.pantsColor);
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(-0.12f, hip, 0.2f), new Vector3(0.15f, 0.14f, 0.48f), c.pantsColor);
            Mats.Prim(PrimitiveType.Cube, t, new Vector3(0.12f, hip, 0.2f), new Vector3(0.15f, 0.14f, 0.48f), c.pantsColor);
            Mats.Prim(PrimitiveType.Capsule, t, new Vector3(0, hip + 0.35f, -0.02f), new Vector3(0.42f, 0.33f, 0.3f), c.shirtColor);
            if (c.bellyScale > 1.05f)
                Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0, hip + 0.22f, 0.12f), Vector3.one * 0.32f * c.bellyScale, c.id == "C02" ? c.skinColor : c.shirtColor);
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0, hip + 0.82f, 0), Vector3.one * 0.28f, c.skinColor);
            Mats.Prim(PrimitiveType.Capsule, t, new Vector3(-0.27f, hip + 0.35f, 0.1f), new Vector3(0.1f, 0.22f, 0.1f), c.shirtColor);
            Mats.Prim(PrimitiveType.Capsule, t, new Vector3(0.27f, hip + 0.35f, 0.1f), new Vector3(0.1f, 0.22f, 0.1f), c.shirtColor);
            switch (c.id)
            {
                case "C03": Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, hip + 0.45f, 0.14f), new Vector3(0.05f, 0.3f, 0.02f), Color.black); break;
                case "C04":
                    Mats.Prim(PrimitiveType.Cylinder, t, new Vector3(0, hip + 1.0f, -0.08f), new Vector3(0.03f, 0.12f, 0.03f), Color.yellow).transform.localRotation = Quaternion.Euler(0, 0, 70);
                    Mats.Prim(PrimitiveType.Capsule, t, new Vector3(0.22f, hip + 0.62f, 0), new Vector3(0.08f, 0.1f, 0.18f), new Color(0.3f, 0.8f, 0.3f));
                    break;
                case "C05": Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, hip + 0.95f, 0), new Vector3(0.3f, 0.12f, 0.3f), new Color(0.7f, 0.72f, 0.76f)); break;
                case "C06": Mats.Prim(PrimitiveType.Cube, t, new Vector3(0, hip + 0.1f, 0.14f), new Vector3(0.44f, 0.08f, 0.05f), new Color(0.45f, 0.25f, 0.1f)); break;
                case "C07":
                    Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0, hip + 0.9f, -0.02f), Vector3.one * 0.36f, new Color(0.08f, 0.06f, 0.05f));
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(-0.17f, hip + 0.82f, 0), new Vector3(0.06f, 0.14f, 0.14f), new Color(0.1f, 0.4f, 1f));
                    Mats.Prim(PrimitiveType.Cube, t, new Vector3(0.17f, hip + 0.82f, 0), new Vector3(0.06f, 0.14f, 0.14f), new Color(0.1f, 0.4f, 1f));
                    break;
            }
        }
    }
}
