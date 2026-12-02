using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Procedural body motion for the static Tripo character meshes. On spawn the mesh is auto-skinned to a small
    /// fixed skeleton (pelvis, spine, head, belly, two legs, two arms and a weightless "crown" kept for the bone layout)
    /// from measured landmarks (rigid head, shoulder-elbow-hand arm capsules, surface-smoothed, up to 4 influences; see Build), then
    /// springs drive the bones from the chair's motion within the pose limits: the stick arm strokes a PushStick on every
    /// push (or, when the stick is hidden, e.g. holding a joust lance, the feet kick the floor), the
    /// torso leans into turns and rocks with acceleration, the head and crown lag and overshoot (so a knight's helmet
    /// swings into the turn and settles), arms brace and flap when the chair wobbles, riders flail when thrown and
    /// plop back with a squash, and idle or showroom riders breathe, glance around and hold the stick upright at the
    /// stick side (PushStick's rest pose, gripped in the stick hand).
    /// Presentation only: nothing here touches physics.
    /// Ordering (50): after SeatAnimator and ChairSway (0), which tilt the rider root and the swivel in their
    /// LateUpdate, so the floor contact reads this frame's seat pitch; before PushStick (100), which grips the hand
    /// posed here.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class CharacterRig : MonoBehaviour
    {
        public class Profile
        {
            public float hipY, neckY, topY, backZ, frontZ, cx;
            public Vector3 pelvisPivot, spinePivot, headPivot, bellyPivot;
            public bool hasBelly;
            // added: limbs and crown (all in the character root's space)
            public Vector3 legLPivot, legRPivot, armLPivot, armRPivot, crownPivot;
            public float hipHalfW, shoulderHalfW;
            public bool hasArms;
            /// <summary>Lowest leg vertex of each side, relative to that leg's pivot (bone-local at rest).</summary>
            public Vector3 footL, footR;
            public bool hasFootL, hasFootR;
            /// <summary>Whole-mesh bounds in the character root's space.</summary>
            public Bounds rootBounds;
            /// <summary>Palm centre of each hand, relative to that arm's pivot (bone-local at rest). Where PushStick grips.</summary>
            public Vector3 handL, handR;
            public bool hasHandL, hasHandR;
            /// <summary>The palm rests on the front half of that thigh (see the hand-on-knee contact zone).</summary>
            public bool onKneeL, onKneeR;
            /// <summary>Thigh underside of each leg (character root space): the lowest leg vertex per 2.5 cm step forward
            /// of the hip joint, from just under the hip line to the thigh top. The stick rest drop's cushion cap tests
            /// them against the chair's cushion. Empty when none were found.</summary>
            public Vector3[] thighUnderL, thighUnderR;
        }

        // ---------------------------------------------------------------- push stick hooks
        /// <summary>The rider's push stick (PushStick.Attach sets it). While it is shown the legs stay planted:
        /// no foot kicks, no idle demo kicks, and only a small tall-seat leg drop.</summary>
        [System.NonSerialized] public PushStick stick;
        /// <summary>Stroke arm offsets (degrees), written by PushStick every frame and added straight onto the
        /// stick arm after its springs: PushStick already eases them, and the 0.42 s push cadence is faster than
        /// the arm spring could follow. Pitch + = hand back, roll + = hand out to that arm's side.</summary>
        [System.NonSerialized] public float stickArmPitch, stickArmRoll;
        [System.NonSerialized] public bool stickRightArm = true;
        /// <summary>The stick share of the arm angles that was ACTUALLY applied in the last posed frame (deg, same
        /// convention as stickArmPitch / stickArmRoll). It differs from what PushStick wrote when the arm limits clip it:
        /// the springs (wobble, brace, celebrate, flail) get their share first and the stick only gets the room left
        /// inside [-ArmRaiseLimitDeg, ArmBackLimitDeg] / [-ArmInLimitDeg, ArmOutLimitDeg]. PushStick's roll solver should
        /// use these as the "current" angles. StickPosedFrame = Time.frameCount of that pose (-1 = never; not updated
        /// on frames where the stick angles are ignored, e.g. while thrown).</summary>
        [System.NonSerialized] public float AppliedStickArmPitch, AppliedStickArmRoll;
        [System.NonSerialized] public int StickPosedFrame = -1;
        /// <summary>Tall-seat leg drop cap while the stick is in use. The full MaxRestPitch drop (38 deg on the bar
        /// stool) only existed so the kicking feet could reach the floor; with the stick doing the pushing it just
        /// made the thighs sag (the "droopy" seated pose), so stick riders keep their thighs near the seat line.</summary>
        public static float StickLegRestDeg = 12f;
        /// <summary>Stick riders' rest drop is also capped so the thigh underside near the cushion front edge never pitches
        /// more than CushionThighSink below the cushion top (or below where the fit already pressed it). Short-legged riders (C04 on H01 / H04)
        /// otherwise sank their thighs 5-12 cm into the seat to dangle their feet lower. False = the old cap only.</summary>
        public static bool StickLegCushionCap = true;
        /// <summary>How far (m) the thigh underside may pitch below the measured cushion top (SeatFit seatTop).</summary>
        public static float CushionThighSink = 0.01f;
        /// <summary>Thigh-underside samples already deeper than this (m) under the cushion top at rest are ignored by the
        /// cushion cap: they are tucked calves or a deep fit sink, not a thigh resting on the top.</summary>
        public static float CushionIgnoreDepth = 0.04f;
        /// <summary>Steering leg yaw (deg at full steer) while the stick is in use. The legs stay planted; the joust
        /// rider keeps the old 8 deg. Any yaw slides the knee under the welded hand and the thighs into the armrests.</summary>
        public static float StickLegYawDeg = 0f;
        /// <summary>Brake leg pitch (deg, + = thighs down) while the stick is in use. The joust rider keeps the old 12 deg;
        /// with the stick it sank the thighs ~7 cm into the cushion front and tore the hand-knee contact.</summary>
        public static float StickBrakeLegDeg = 0f;
        /// <summary>Stick riders: floor contact counter-rotates the leg (foot stays planted, hip end still) instead of
        /// lifting the whole leg bone, which creased the hip and bobbed the knee on every push lunge. The joust rider
        /// keeps the lift (it is the kick's foot sliding back along the floor). False = lift for everyone.</summary>
        public static bool StickFloorCounterRotate = true;
        /// <summary>Thigh-underside samples within this distance (m) behind the cushion front edge are the ones the
        /// cushion cap tests: that is where a leg pitch moves skin into the seat (near the hip pivot it barely moves).</summary>
        public static float CushionFrontBand = 0.10f;
        /// <summary>Build: the non-stick hand of a hand-on-knee rider (its palm lies on the front half of the thigh)
        /// rides the leg, fading in from the elbow end of the forearm to full at the palm (the stick hand only loses the
        /// skin below its forearm tube). Riders whose hands rest elsewhere (hips, clipboard) are not affected. Rebuild
        /// (ClearRigCache).</summary>
        public static bool NonStickHandRidesKnee = false; // off: baking the palm onto the leg tore the forearm whenever that arm flails, celebrates or wobbles (review, Nov 8); the knee fix comes from the leg changes and the below-forearm contact cut
        /// <summary>Build: inside the leg volume, arm weight fades out between these depths below the forearm (or upper
        /// arm) axis, as fractions of the MEASURED arm tube radius (not the inflated capsule radius), so the knee / thigh
        /// top under a resting hand stays on the leg while the forearm and palm themselves keep the arm. Skin inside the
        /// real tube is never cut. Rebuild (ClearRigCache).</summary>
        public static float ContactBelowFrom = 0.8f, ContactBelowTo = 1.4f;

        bool StickInUse => stick && stick.Shown;

        /// <summary>Character-root-space pivot at the lower back (centre line, backrest side, a little above the hip
        /// line). SeatAnimator tilts the whole rider about it so a lunge or twist never swings the back into the
        /// backrest. Zero before Attach finished.</summary>
        public Vector3 BackPivotLocal => prof != null ? new Vector3(prof.cx, prof.hipY + 0.15f, prof.backZ) : Vector3.zero;

        /// <summary>Arm bone (the stick follows it while the rider is thrown). Null before Attach finished.</summary>
        public Transform ArmBone(bool right) => right ? armR : armL;

        /// <summary>World position of a hand's palm. Uses the measured hand when the mesh has one, otherwise a point
        /// just outside the knee on that side (where the forearms of every seated Tripo pose rest).</summary>
        public Vector3 HandWorld(bool right)
        {
            var arm = right ? armR : armL;
            if (prof != null && arm && (right ? prof.hasHandR : prof.hasHandL))
                return arm.TransformPoint(right ? prof.handR : prof.handL);
            if (prof == null) return transform.position;
            var local = new Vector3(prof.cx + (right ? 1f : -1f) * (prof.hipHalfW + 0.06f), prof.hipY + 0.2f, prof.backZ + 0.5f);
            return transform.TransformPoint(local);
        }

        /// <summary>Long-lever hands (Nov 8 follow-up 4, The Agent: "knees still move 3-6 cm"). Resting hands are welded
        /// to the mesh under them by the smoothed weights (a knee, a clipboard lying on the knees), so whatever swings the
        /// hand drags that skin. A hand on a knee far from the spine (lever between HandLeverRef and HandLeverFull m
        /// from the spine pivot: The Agent 0.69-0.71, Big Dave 0.63-0.64; the others 0.17-0.47) moves about twice as
        /// far per degree of torso sway (steering roll and brake pitch, +-10 deg) or arm angle. Such an arm is aimed
        /// back at its modelled spot in the pelvis frame before its pose (HandAim; counter-rotating the lean alone did
        /// not help: the shoulder itself swings ~10 cm), and the push stick scales its arm angles by
        /// (HandLeverRef / lever)^2 (StickAngleScale). Measured: The Agent's stick-side knee 4.9-5.6 -> ~3 cm.</summary>
        public static float HandLeverRef = 0.5f, HandLeverFull = 0.65f;
        float leverL = -1f, leverR = -1f;

        /// <summary>Rest distance (m) from the spine pivot to that hand's palm; 0 without a measured hand.</summary>
        public float HandLever(bool right)
        {
            if (prof == null || !(right ? prof.hasHandR : prof.hasHandL)) return 0f;
            ref float c = ref (right ? ref leverR : ref leverL);
            if (c < 0f)
            {
                Vector3 h = (right ? prof.armRPivot : prof.armLPivot) + (right ? prof.handR : prof.handL);
                c = transform.TransformVector(h - prof.spinePivot).magnitude;
            }
            return c;
        }

        /// <summary>0 = normal arm, 1 = long-lever arm (aimed back at its rest spot, HandAim). Only hands that rest on a
        /// knee (Profile.onKnee*; The Agent's clipboard hands count) are welded to the skin that matters; a free hand
        /// (the knight's) is left alone.</summary>
        public float LeverCalm(bool right)
        {
            if (prof == null || !(right ? prof.onKneeR : prof.onKneeL)) return 0f;
            return Smooth(HandLeverRef, Mathf.Max(HandLeverRef + 0.01f, HandLeverFull), HandLever(right));
        }

        /// <summary>Parent-space rotation that turns the arm (at its rest rotation) so its palm points at the palm's
        /// modelled spot in the pelvis frame (the shoulder moves with the torso, the hand stays), blended by LeverCalm.
        /// Identity for normal arms. Applied before the arm pose, so springs and stick strokes still move the hand.</summary>
        /// <summary>Menu preview: every resting hand (on a knee, a hip, a clipboard) is held at its modelled spot while the
        /// torso breathes, sways and the stick is held (1 = fully planted, 0 = off). The menu audit measured the shared
        /// sway dragging those hands, and the knee / hip skin welded to them, 2-4 cm. Gameplay keeps LeverCalm only.</summary>
        public static float MenuHandPlant = 1f;
        /// <summary>Menu preview: keep the legs in the modelled sitting pose (no gameplay leg drop).</summary>
        public static bool MenuKeepModelLegs = true;

        Quaternion HandAim(bool right)
        {
            float g = LeverCalm(right);
            if (rig && !rig.motor && DebugPose == DebugPoseMode.None && prof != null && (right ? prof.hasHandR : prof.hasHandL))
                g = Mathf.Max(g, Mathf.Clamp01(MenuHandPlant));
            var arm = right ? armR : armL;
            if (g <= 0f || !arm || !pelvis) return Quaternion.identity;
            Vector3 hb = right ? prof.handR : prof.handL;
            Vector3 hRoot = (right ? prof.armRPivot : prof.armLPivot) + hb;
            // a hand resting on a knee stays on THAT knee (the leg's stick-mode drop / kicks move it); any other resting
            // hand (hips, a clipboard) stays put relative to the pelvis
            bool knee = right ? prof.onKneeR : prof.onKneeL;
            Transform leg = right ? legR : legL;
            Vector3 target = knee && leg
                ? leg.TransformPoint(hRoot - (right ? prof.legRPivot : prof.legLPivot))
                : pelvis.TransformPoint(hRoot - prof.pelvisPivot);
            Vector3 from = (right ? armRRest : armLRest) * hb;
            Vector3 to = arm.parent.InverseTransformPoint(target) - arm.localPosition;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), g);
        }

        /// <summary>Factor PushStick applies to its stick arm angles (pitch and the roll trim limit): 1 for a normal arm,
        /// (HandLeverRef / lever)^2 for a long-lever one on a knee.</summary>
        public float StickAngleScale
        {
            get
            {
                float lv = HandLever(stickRightArm);
                float q = Mathf.Clamp01(HandLeverRef / Mathf.Max(1e-3f, lv));
                return lv > 0f ? Mathf.Lerp(1f, q * q, LeverCalm(stickRightArm)) : 1f;
            }
        }

        /// <summary>Debug poses for still captures (Lineup.ShowPoses). Not named Pose: that would shadow UnityEngine.Pose.</summary>
        public enum DebugPoseMode { None, KickL, KickR, SteerLeftFast, Wobble, Flail, Celebrate }

        /// <summary>When not None, every rig holds the matching pose (verification captures only).</summary>
        public static DebugPoseMode DebugPose = DebugPoseMode.None;

        /// <summary>
        /// How far the arms swing up in a winning celebration (degrees). Live in normal play (GameRoot sends
        /// Celebrate at every match end). Kept moderate because forearms resting on the knees are partly leg-weighted;
        /// raise it only after a ShowPoses + DebugPose=Celebrate capture shows a larger value holds up. Nov 8: 70 tore a
        /// sheet between every hand and the knee it is modelled on; the arm limits below also cap it.
        /// </summary>
        public static float CelebrateArmDeg = 14f;

        /// <summary>Upper limit for the tall-seat feet rest drop (degrees). Lower it (e.g. 25) if H04 thighs cut the cushion.</summary>
        public static float MaxRestPitch = 38f;

        // ---------------------------------------------------------------- runtime pose limits
        // The Tripo riders are single fused shells: hands are welded to the knees/hips/clipboard and the arms to the
        // torso sides. Any arm angle beyond these pulls a sheet of stretched triangles between the hand and the knee
        // (and between the arm and the body), which is what read as "elongated limbs" / the blob arm. Everything that
        // drives the arms (springs, flail, celebrate, the push stick's stroke pitch and roll) is clamped here.

        // Limits are SOFT: targets are clamped to 1.5x the limit before the springs (no wind-up past it), and the
        // summed output goes through L * tanh(x / L) (never past L, no velocity kink at the limit). The push stick's
        // share of an arm angle is then hard-clamped into the room the springs leave, and what was actually applied
        // is published (AppliedStickArmPitch / AppliedStickArmRoll) for PushStick's solver.
        // Offline (Nov 8 meshes, smoothed weights, worst single-edge growth): ~0.2-0.35 cm per degree of arm angle,
        // ~0.25 cm per degree of spine lean; the defaults keep normal play under ~5-6 cm on the worst rider (C01).

        /// <summary>Arm pitch limits relative to the modelled pose (deg): raise = hand up/forward, back = hand back.</summary>
        public static float ArmRaiseLimitDeg = 15f, ArmBackLimitDeg = 20f;
        /// <summary>Arm roll limits relative to the modelled pose (deg): out = hand away from the body, in = toward it.
        /// PushStick's rest/stroke roll is clamped to ArmOutLimitDeg too (its stick line must be reachable within it).</summary>
        public static float ArmOutLimitDeg = 16f, ArmInLimitDeg = 10f;
        /// <summary>Spine (torso) lean limits relative to the pelvis (deg). The arms ride the spine while the hands are
        /// welded to the knees (pelvis/legs), so a big lean tears the hand-knee contact like an arm swing does.</summary>
        public static float SpineRollLimitDeg = 12f, SpinePitchLimitDeg = 12f;
        /// <summary>Head angle limits relative to the spine (deg). The head is rigid, so these only bound the neck bend.</summary>
        public static float HeadPitchLimitDeg = 30f, HeadYawLimitDeg = 40f, HeadRollLimitDeg = 25f;
        /// <summary>Leg pitch limit (deg, rest drop + kick + brake + flail).</summary>
        public static float LegPitchLimitDeg = 60f;
        /// <summary>Both arms raise by this much while ChairMotor.Braced (deg; was 25, which sat on the raise limit).</summary>
        public static float BracedArmDeg = 10f;
        /// <summary>Arms spread out by this much in a winning celebration (deg, on top of CelebrateArmDeg's raise).</summary>
        public static float CelebrateArmOutDeg = 8f;
        /// <summary>The crown (helmet / hair) no longer bends inside the head; this share of its lagging sway is added
        /// to the whole head instead, so the knight's helmet still swings into turns without tearing the face.</summary>
        public static float CrownToHead = 0.3f;
        /// <summary>Flail amplitudes while thrown (deg): arm swing, arm spread, leg kick.</summary>
        public static float FlailArmDeg = 20f, FlailSpreadDeg = 12f, FlailLegDeg = 25f;
        /// <summary>Longest spring integration step (s); longer frames are sub-stepped.</summary>
        public static float MaxSpringStep = 1f / 120f;
        /// <summary>Longest frame the rig integrates (s). Longer frames (a hitch) are cut to this; 0.1 keeps the motion
        /// real-time down to 10 fps (WebGL), where the old 0.05 cap made everything run in slow motion below 20 fps.</summary>
        public static float MaxFrameDt = 0.1f;

        class Skinned { public Mesh mesh; public Profile prof; public float builtHeight, builtYaw; public bool builtLeftHanded; }

        /// <summary>Use ChairMotor.LocalAccel (measured per physics step, low-passed, chair frame) for the torso's
        /// acceleration lean instead of a per-render-frame velocity difference (which depended on the frame rate:
        /// frames without a physics step read 0, frames with one a spike). False = the old per-frame difference (A/B).</summary>
        public static bool UseMotorAccel = true;
        /// <summary>Add the seat's own pitch (ChairSway's swivel dip + SeatAnimator's lunge, both rotate the whole rider)
        /// to the leg pitch the floor-contact lift (FloorPen) sees, so a braking dip never sinks the shoes into the floor.</summary>
        public static bool FloorPenFollowsSeatPitch = true;
        static readonly Dictionary<CharacterDefinition, Skinned> cache = new Dictionary<CharacterDefinition, Skinned>();
        /// <summary>Meshes dropped by ClearRigCache while live riders may still use them; freed in ResetStatics.</summary>
        static readonly List<Skinned> orphans = new List<Skinned>();

        // Enter Play Mode runs without a domain reload in this project, so statics survive between sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var kv in cache) DestroyMesh(kv.Value);
            cache.Clear();
            foreach (var sk in orphans) DestroyMesh(sk);
            orphans.Clear();
            DebugPose = DebugPoseMode.None;
            // tuning knobs back to their defaults each play session (no domain reload)
            StickLegRestDeg = 12f; CelebrateArmDeg = 14f; MaxRestPitch = 38f;
            StickLegCushionCap = true; CushionThighSink = 0.01f; CushionIgnoreDepth = 0.04f;
            StickLegYawDeg = 0f; StickBrakeLegDeg = 0f; StickFloorCounterRotate = true;
            NonStickHandRidesKnee = false; ContactBelowFrom = 0.8f; ContactBelowTo = 1.4f; CushionFrontBand = 0.10f;
            ArmRaiseLimitDeg = 15f; ArmBackLimitDeg = 20f; ArmOutLimitDeg = 16f; ArmInLimitDeg = 10f;
            SpineRollLimitDeg = 12f; SpinePitchLimitDeg = 12f;
            HeadPitchLimitDeg = 30f; HeadYawLimitDeg = 40f; HeadRollLimitDeg = 25f; LegPitchLimitDeg = 60f;
            BracedArmDeg = 10f; CelebrateArmOutDeg = 8f;
            CrownToHead = 0.3f; FlailArmDeg = 20f; FlailSpreadDeg = 12f; FlailLegDeg = 25f; MaxSpringStep = 1f / 120f; MaxFrameDt = 0.1f;
            NeckBand = 0.03f; NeckMinHeadHeight = 0.12f; NeckJumpRatio = 1.4f; NeckJumpMinFrac = 0.3f;
            NeckBlendBelow = 0.035f; NeckBlendAbove = 0.015f; HeadMaskPad = 0.03f; HeadFootFrac = 0.4f; HeadMaskWiden = 0.1f;
            NeckMaskPad = 0.08f; UseNeckHints = true; ShoulderDrop = 0.12f; ShoulderInset = 0.72f;
            ArmRadiusMin = 0.035f; ArmRadiusMax = 0.12f; HandRadiusMin = 0.07f; LimbFalloff = 0.35f;
            LegJointDepthFrac = 0.3f; LegTop = 0.22f; UseHandHints = true; WeightSmoothPasses = 12; LogBuild = Debug.isDebugBuild;
            UseMotorAccel = true; FloorPenFollowsSeatPitch = true;
            HandLeverRef = 0.5f; HandLeverFull = 0.65f; MenuHandPlant = 1f; MenuKeepModelLegs = true;
            ContactSafeSmoothing = true; ShoulderZoneFrac = 0.6f; LegZoneHandRadius = 0.045f; ContactFalloff = 0.08f;
        }

        /// <summary>Forgets the cached skinned meshes so changed build knobs (neck, arms, legs, hand hints, smoothing)
        /// apply to the next spawned riders. Live riders keep their current mesh; the dropped meshes are freed at the
        /// next play session start (ResetStatics).</summary>
        public static void ClearRigCache()
        {
            foreach (var kv in cache) if (kv.Value != null && kv.Value.mesh) orphans.Add(kv.Value);
            cache.Clear();
        }

        /// <summary>Frees a cached skinned mesh. Guarded: after a scene unload the mesh may already be gone.</summary>
        static void DestroyMesh(Skinned sk)
        {
            if (sk == null || !sk.mesh) return;
            if (Application.isPlaying) Object.Destroy(sk.mesh); else Object.DestroyImmediate(sk.mesh);
            sk.mesh = null;
        }

        // Fixed bone order for every instance (the shared skinned mesh's bindposes depend on it):
        // 0 Pelvis, 1 Spine, 2 Head, 3 Belly, 4 LegL, 5 LegR, 6 ArmL, 7 ArmR, 8 Crown
        const int BoneCount = 9;
        const float KickImpulse = 380f;   // deg/s added to the kicking leg's pitch spring (+X = foot down and back)
        const float KickHoldDeg = 20f;    // debug KickL/KickR hold angle, about the spring's natural peak
        const float CelebrateTime = 2.5f;

        Transform pelvis, spine, head, belly, legL, legR, armL, armR, crown;
        Quaternion spineRest, headRest, legLRest, legRRest, armLRest, armRRest, crownRest;
        Vector3 bellyRestScale, bellyRestPos, pelvisRestScale;
        Vector3 legLRestPos, legRRestPos;
        ChairRig rig;
        Profile prof;
        float headLag = 1f, headAmount = 1f, crownAmp = 0.6f;
        bool isC03, isC07;

        // springs (x = value, v = velocity)
        Vector2 sPitch, sRoll, hPitch, hRoll, hYaw, bJig;
        Vector2 hxPitch, hxRoll;          // expressive head (celebrate, flail whip, recover nod)
        Vector2 cPitch, cRoll;            // crown: helmet / hair lag
        Vector2 kickL, kickR, legYaw;     // legs
        Vector2 armLP, armRP, armLR, armRR; // arms pitch / roll
        Vector2 squash;
        Vector3 lastVel;
        Vector3 accF;                     // low-passed chair acceleration (world), so torso/crown pitch do not jitter
        float seed;
        float lookTarget, nextLook;

        // lazy event binding (Attach runs before the factory assigns rig.motor / rig.occupant)
        bool bound;
        ChairMotor boundMotor;
        Occupant boundOcc;

        // feet rest drop for tall seats
        bool restMeasured;
        float restPitch;
        // largest rest leg pitch (deg) that keeps both thighs' undersides on the cushion top (StickLegCushionCap)
        float cushionCap = float.MaxValue;

        // per-leg foot geometry for floor contact (pelvis-local units, measured once in MeasureRest):
        // a = foot depth below the leg pivot, len/phi0 = polar form of the foot offset, feet = rest foot height above the floor
        struct LegGeo { public bool ok; public float a, len, phi0, feet; }
        LegGeo geoL, geoR;

        // states
        float flailW, nextFlail, flailPT, flailRT;
        float nextDemoKick; bool demoLeft;
        bool celebrating, celWon, pendingCelebrate, pendingWon; float celStart;
        bool squashing; float squashStart;

        /// <summary>Converts the fitted character under <paramref name="charRoot"/> into an auto-skinned mesh and starts animating it.</summary>
        public static CharacterRig Attach(ChairRig rig, CharacterDefinition def, GameObject fitted, Transform charRoot)
        {
            var mf = fitted.GetComponentInChildren<MeshFilter>();
            var mr = mf ? mf.GetComponent<MeshRenderer>() : null;
            if (!mf || !mr || !mf.sharedMesh || !mf.sharedMesh.isReadable) return null;

            if (!cache.TryGetValue(def, out var sk) || sk == null || !sk.mesh
                || !Mathf.Approximately(sk.builtHeight, def.seatedHeight) || !Mathf.Approximately(sk.builtYaw, def.modelYaw)
                || sk.builtLeftHanded != def.leftHanded) // the weights favour the non-stick hand (NonStickHandRidesKnee)
            {
                var fresh = Build(mf, charRoot, def);
                if (fresh == null) return null;
                // the old mesh is only replaced when seatedHeight/modelYaw/leftHanded changed (editor tuning); live riders may
                // still use it, so it is freed at the next session start
                if (sk != null && sk.mesh) orphans.Add(sk);
                sk = fresh;
                cache[def] = sk;
            }
            var p = sk.prof;
            // the rider is already seated: ChairFactory placed charRoot from SeatFit.SeatRider before calling Attach
            // (the old FitToChair / armrest pelvis squeeze is gone: riders are never narrowed to dodge armrests).
            // Occupant and SeatAnimator capture charRoot's local pose after this returns.
            var go = mf.gameObject;
            var mats = mr.sharedMaterials;
            var shadow = mr.shadowCastingMode;
            Object.DestroyImmediate(mr);
            Object.DestroyImmediate(mf);

            // bones live in the character root's space so their rest pose matches the measured pivots
            Transform Bone(string n, Transform parent, Vector3 pivotInRoot)
            {
                var b = new GameObject(n).transform;
                b.SetParent(parent, false);
                b.position = charRoot.TransformPoint(pivotInRoot);
                b.rotation = charRoot.rotation;
                return b;
            }
            var r = charRoot.gameObject.AddComponent<CharacterRig>();
            r.rig = rig;
            r.prof = p;
            r.pelvis = Bone("Pelvis", charRoot, p.pelvisPivot);
            r.spine = Bone("Spine", r.pelvis, p.spinePivot);
            r.head = Bone("Head", r.spine, p.headPivot);
            r.belly = Bone("Belly", r.spine, p.bellyPivot);
            r.legL = Bone("LegL", r.pelvis, p.legLPivot);
            r.legR = Bone("LegR", r.pelvis, p.legRPivot);
            r.armL = Bone("ArmL", r.spine, p.armLPivot);
            r.armR = Bone("ArmR", r.spine, p.armRPivot);
            r.crown = Bone("Crown", r.head, p.crownPivot);
            r.spineRest = r.spine.localRotation; r.headRest = r.head.localRotation;
            r.legLRest = r.legL.localRotation; r.legRRest = r.legR.localRotation;
            r.legLRestPos = r.legL.localPosition; r.legRRestPos = r.legR.localPosition;
            r.armLRest = r.armL.localRotation; r.armRRest = r.armR.localRotation;
            r.crownRest = r.crown.localRotation;
            r.bellyRestScale = r.belly.localScale; r.bellyRestPos = r.belly.localPosition;
            r.pelvisRestScale = r.pelvis.localScale;

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMaterials = mats;
            smr.shadowCastingMode = shadow;
            var bones = new Transform[BoneCount] { r.pelvis, r.spine, r.head, r.belly, r.legL, r.legR, r.armL, r.armR, r.crown };
            // every instance has the same mesh-to-bone layout, so one shared skinned mesh serves all of them
            var mesh = sk.mesh;
            if (mesh.bindposeCount != BoneCount)
            {
                var bind = new Matrix4x4[BoneCount];
                for (int i = 0; i < BoneCount; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
                mesh.bindposes = bind;
            }
            smr.bones = bones;
            smr.rootBone = r.pelvis;
            smr.sharedMesh = mesh;
            // the weights carry up to 4 smoothed, renormalised influences; pin the renderer to 4 so the editor (its
            // current quality level is Mobile, skinWeights 2) and the WebGL build (BuildTools writes 4 into Mobile)
            // skin every vertex the same way. Truncating to 2 put hard weight jumps at the 3-bone zones (crotch,
            // forearm-on-knee) that tore under motion.
            smr.quality = SkinQuality.Bone4;
            smr.updateWhenOffscreen = false;
            // localBounds is in the root bone's space (pelvis: same axes as the character root, origin at its pivot);
            // padded for raised arms, kicks and the flail
            var rb = p.rootBounds;
            smr.localBounds = new Bounds(rb.center - p.pelvisPivot, rb.size + new Vector3(0.9f, 0.9f, 0.9f));

            // per-character personality
            switch (def.id)
            {
                case "C05": r.headLag = 0.55f; r.headAmount = 2.1f; r.crownAmp = 2.2f; break; // heavy helmet: slow, big sway
                case "C02": r.headLag = 0.8f; r.headAmount = 1.2f; break;
                case "C07": r.headLag = 1.2f; r.headAmount = 1.3f; r.crownAmp = 1.4f; break; // gamer bobs his hair
                case "C03": r.headLag = 1.1f; r.headAmount = 0.8f; break;                     // stiff salaryman
                case "C04": r.crownAmp = 1.2f; break;                                          // hair bun bounces
            }
            r.isC03 = def.id == "C03";
            r.isC07 = def.id == "C07";
            r.seed = Random.value * 10f;
            r.nextDemoKick = Time.time + Random.Range(0.2f, 0.9f);
            return r;
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        // ---------------------------------------------------------------- auto-skinning (Build)
        //
        // Every rider mesh is one fused Tripo shell (hands welded to knees, arms to the torso), so the weights are
        // built from landmarks instead of height/width slabs:
        //  * head: everything above the neck AND inside the head mask gets weight 1 on the head bone (face, hair,
        //    helmet, headphones move as one rigid piece); the neck blend sits BELOW the jaw. The neck is the narrowest
        //    band under the widest head band, ended by the shoulder jump (a helmet crest or hair bun on top no longer
        //    fools it); NeckHints overrides it where the scan cannot see a neck (C05's face sinks into the armour).
        //    The mask is the neck's own radius sideways at the neck line (so shoulders, a hood rim or a pet on the
        //    shoulder never follow the head), widening to the head footprint above it; front-back it is always the
        //    head's depth (chin and jaw stay in).
        //  * arms: a capsule chain shoulder -> elbow -> hand. Shoulder/elbow are measured; the hand comes from a
        //    per-character hint (snapped to the mesh and sanity-checked) or a fallback. Only the shoulder blends into
        //    the spine. No torso/belly/thigh slab rides along any more (the "blob arm").
        //  * legs: forward of the measured hip joint and below the thigh top.
        //  * the raw weights are then smoothed over the welded mesh surface (WeightSmoothPasses; the rigid head is
        //    kept), so a hand welded to a knee or a forearm welded to the torso bends over several edges instead of
        //    cracking along one edge, and every vertex keeps its 4 strongest influences (renormalised; the renderer
        //    is pinned to Bone4, see Attach).

        /// <summary>Band height (m) of the neck scan.</summary>
        public static float NeckBand = 0.03f;
        /// <summary>No neck is accepted within this distance (m) of the top (crests, buns, hair tufts).</summary>
        public static float NeckMinHeadHeight = 0.12f;
        /// <summary>A band this much wider than the narrowest band below the head is the shoulders.</summary>
        public static float NeckJumpRatio = 1.4f;
        /// <summary>...and it must also be at least this fraction of the whole body width.</summary>
        public static float NeckJumpMinFrac = 0.3f;
        /// <summary>Neck blend: head weight rises from neckY - below to neckY + above (m). Above it the head is rigid.</summary>
        public static float NeckBlendBelow = 0.035f, NeckBlendAbove = 0.015f; // below: 0.07 -> 0.035 (Nov 9: a head turn dragged collars, hoods and shoulder armour 4-7 cm)
        /// <summary>Padding (m) around the head footprint.</summary>
        public static float HeadMaskPad = 0.03f;
        /// <summary>The head footprint is measured above neckY + this fraction of the head height (so shoulder-level
        /// extras such as C04's pet or C07's hood rim do not widen it).</summary>
        public static float HeadFootFrac = 0.4f;
        /// <summary>Sideways, the head mask is the neck radius + NeckMaskPad (m) at the neck line and widens to the head
        /// footprint over HeadMaskWiden (m) above the neck blend.</summary>
        public static float NeckMaskPad = 0.08f, HeadMaskWiden = 0.1f;
        /// <summary>Use NeckHints (per-character neck heights where the scan cannot find the neck).</summary>
        public static bool UseNeckHints = true;
        /// <summary>Shoulder joint: this far (m) below the neck, at this fraction of the shoulder band's half width.</summary>
        public static float ShoulderDrop = 0.12f, ShoulderInset = 0.72f;
        /// <summary>Arm capsule radius limits (m; measured from the upper arm) and the minimum hand radius.</summary>
        public static float ArmRadiusMin = 0.035f, ArmRadiusMax = 0.12f, HandRadiusMin = 0.07f;
        /// <summary>Limb weight falls from 1 to 0 between 1 and 1 + LimbFalloff capsule radii.</summary>
        public static float LimbFalloff = 0.35f;
        /// <summary>Hip joint depth as a fraction from the back to the knee front; thigh top above the hip line (m).</summary>
        public static float LegJointDepthFrac = 0.3f, LegTop = 0.22f;
        /// <summary>Use the per-character hand hints (HandHints). Off = measured fallback only.</summary>
        public static bool UseHandHints = true;
        /// <summary>Passes of weight smoothing over the welded mesh (each: half own, half neighbour average). 0 = off.
        /// Offline (Nov 8 meshes) 12 passes cut the worst stroke stretch from 13-32 cm to 4-10 cm.</summary>
        public static int WeightSmoothPasses = 12;
        /// <summary>One "[OCC rig]" line per character build (editor / development builds only by default).</summary>
        public static bool LogBuild = false;

        /// <summary>
        /// Palm centre of each hand per character, [left, right], in fitted-model metres at the reference height
        /// (x from the model's centre line, y from its lowest point, z from its depth centre), w = the reference
        /// fitted height (seatedHeight the hint was measured at). Scaled by the actual fitted height and snapped to the
        /// mesh, so a changed seatedHeight keeps working. Measured from the Nov 5 meshes at HandHintYaw; characters not
        /// listed, or with a different modelYaw, use the measured fallback.
        /// </summary>
        static readonly Dictionary<string, Vector4[]> HandHints = new Dictionary<string, Vector4[]>
        {
            { "C01", new[] { new Vector4(-0.15f, 0.49f, 0.31f, 1.30f), new Vector4(0.15f, 0.49f, 0.31f, 1.30f) } }, // clipboard
            { "C02", new[] { new Vector4(-0.44f, 0.56f, 0.24f, 1.34f), new Vector4(0.44f, 0.56f, 0.24f, 1.34f) } }, // on knees
            { "C03", new[] { new Vector4(-0.16f, 0.41f, 0.10f, 1.24f), new Vector4(0.16f, 0.41f, 0.10f, 1.24f) } },
            { "C04", new[] { new Vector4(-0.15f, 0.45f, -0.03f, 1.18f), new Vector4(0.15f, 0.45f, -0.03f, 1.18f) } }, // on hips
            { "C05", new[] { new Vector4(-0.39f, 0.51f, 0.24f, 1.36f), new Vector4(0.39f, 0.51f, 0.24f, 1.36f) } },
            { "C06", new[] { new Vector4(-0.41f, 0.65f, 0.02f, 1.34f), new Vector4(0.28f, 0.60f, 0.24f, 1.34f) } }, // mesh is turned a little
            { "C07", new[] { new Vector4(-0.31f, 0.45f, 0.13f, 1.26f), new Vector4(0.31f, 0.45f, 0.13f, 1.26f) } },
        };
        /// <summary>The modelYaw the hand hints were measured at (Data/Characters/*.asset; C04 faces another way).</summary>
        static float HandHintYaw(string id) => id == "C04" ? 0f : 90f;

        /// <summary>Neck height per character where the width scan cannot see one: x = neck y above the lowest point at
        /// the reference fitted height y. C05 (knight): the face sits under the helmet brim and sinks straight into the
        /// armour, so the scan stops at the brim (1.06) and the helmet swivelled on a fixed face; 0.94 is the bottom
        /// of the jowls, so helmet + face turn together.</summary>
        static readonly Dictionary<string, Vector2> NeckHints = new Dictionary<string, Vector2>
        {
            { "C05", new Vector2(0.94f, 1.36f) },
        };

        /// <summary>Build-time spatial hash over the rest-pose vertices (no per-frame use).</summary>
        class VGrid
        {
            readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            readonly Vector3[] pts;
            readonly float cell;
            public VGrid(Vector3[] p, float c)
            {
                pts = p; cell = c;
                for (int i = 0; i < p.Length; i++)
                {
                    long k = Key(Mathf.FloorToInt(p[i].x / c), Mathf.FloorToInt(p[i].y / c), Mathf.FloorToInt(p[i].z / c));
                    if (!cells.TryGetValue(k, out var l)) { l = new List<int>(); cells[k] = l; }
                    l.Add(i);
                }
            }
            static long Key(int i, int j, int k) => ((long)(i + 4096) << 26) | ((long)(j + 4096) << 13) | (long)(k + 4096);
            /// <summary>Indices of the vertices within r of q (into the reused list).</summary>
            public void Near(Vector3 q, float r, List<int> res)
            {
                res.Clear();
                int x0 = Mathf.FloorToInt((q.x - r) / cell), x1 = Mathf.FloorToInt((q.x + r) / cell);
                int y0 = Mathf.FloorToInt((q.y - r) / cell), y1 = Mathf.FloorToInt((q.y + r) / cell);
                int z0 = Mathf.FloorToInt((q.z - r) / cell), z1 = Mathf.FloorToInt((q.z + r) / cell);
                float r2 = r * r;
                for (int i = x0; i <= x1; i++)
                    for (int j = y0; j <= y1; j++)
                        for (int k = z0; k <= z1; k++)
                        {
                            if (!cells.TryGetValue(Key(i, j, k), out var l)) continue;
                            foreach (int ix in l) if ((pts[ix] - q).sqrMagnitude <= r2) res.Add(ix);
                        }
            }
        }

        /// <summary>Centroid of the vertices within r of q; false when fewer than minCount are there.</summary>
        static bool Snap(VGrid g, Vector3[] pts, Vector3 q, float r, int minCount, List<int> tmp, out Vector3 c)
        {
            g.Near(q, r, tmp);
            c = q;
            if (tmp.Count < minCount) return false;
            Vector3 s = Vector3.zero;
            foreach (int i in tmp) s += pts[i];
            c = s / tmp.Count;
            return true;
        }

        /// <summary>Local tube radius around the axis point q (direction d): median over 8 sectors of the nearest
        /// surface vertex in a thin slab. cov = how many sectors have surface at all.</summary>
        static float TubeRadius(VGrid g, Vector3[] pts, Vector3 q, Vector3 d, float searchR, float slab, List<int> tmp, out int cov)
        {
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(d, u);
            var mins = new float[8];
            for (int i = 0; i < 8; i++) mins[i] = float.MaxValue;
            g.Near(q, searchR, tmp);
            foreach (int ix in tmp)
            {
                Vector3 o = pts[ix] - q;
                float along = Vector3.Dot(o, d);
                if (Mathf.Abs(along) > slab) continue;
                Vector3 op = o - d * along;
                float pl = op.magnitude;
                if (pl < 1e-6f) continue;
                float ang = Mathf.Atan2(Vector3.Dot(op, v), Vector3.Dot(op, u));
                int sct = Mathf.Clamp(Mathf.FloorToInt((ang + Mathf.PI) / (2f * Mathf.PI) * 8f), 0, 7);
                if (pl < mins[sct]) mins[sct] = pl;
            }
            var got = new List<float>(8);
            foreach (float m in mins) if (m < float.MaxValue) got.Add(m);
            cov = got.Count;
            if (cov == 0) return float.MaxValue;
            got.Sort();
            return got[got.Count / 2];
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b, out float t)
        {
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            t = l2 > 1e-9f ? Vector3.Dot(p - a, ab) / l2 : 0f;
            return (p - (a + ab * Mathf.Clamp01(t))).magnitude;
        }

        static Skinned Build(MeshFilter mf, Transform space, CharacterDefinition def)
        {
            var src = mf.sharedMesh;
            var verts = src.vertices;
            int n = verts.Length;
            var pts = new Vector3[n];
            var toSpace = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < n; i++) pts[i] = toSpace.MultiplyPoint3x4(verts[i]);

            var body = SeatFit.Character(def, mf.gameObject, space);
            if (body == null) return null;
            string id = def.id ?? "";
            float topY = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue, xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue;
            foreach (var p in pts)
            {
                topY = Mathf.Max(topY, p.y); yMin = Mathf.Min(yMin, p.y);
                zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z);
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            }
            float cx = (xMin + xMax) * 0.5f, zc = (zMin + zMax) * 0.5f, height = Mathf.Max(0.1f, topY - yMin);
            // hip line = the seat underside on the centre line (SeatFit's seatY, the height the fit rests on the cushion).
            // body.hipY (5th percentile of the rear 40%) catches tucked calves: on C06 it sat 21 cm below his bottom, so
            // the pelvis / leg pivots ended up at his shins and his knees folded around them; on C07 it sat 12 cm high.
            float hipY = !float.IsNaN(body.seatY) && body.seatY > yMin ? body.seatY : body.hipY, backZ = body.backZ;

            // ---- neck: scanning down, the narrowest band under the widest head band; the shoulder jump ends the head
            float band = Mathf.Max(0.01f, NeckBand), fullW = xMax - xMin;
            float maxW = 0f, minSince = float.MaxValue, minY = float.NaN;
            bool neckFound = false;
            for (float y = topY - band; y > hipY + 0.25f; y -= band)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var p in pts) if (p.y >= y && p.y < y + band) { if (p.x < lo) lo = p.x; if (p.x > hi) hi = p.x; }
                if (hi < lo) continue;
                float w = hi - lo;
                if (y < topY - NeckMinHeadHeight && !float.IsNaN(minY) && w > NeckJumpRatio * minSince && w > NeckJumpMinFrac * fullW) { neckFound = true; break; }
                if (w >= maxW) { maxW = w; minSince = w; minY = y; }
                else if (w <= minSince) { minSince = w; minY = y; }
            }
            float neckY = neckFound ? minY : topY - 0.4f * (topY - hipY);
            string neckSrc = neckFound ? "scan" : "(fallback)";
            if (UseNeckHints && NeckHints.TryGetValue(id, out var nh) && nh.y > 0.1f)
            {
                neckY = yMin + nh.x * height / nh.y;
                neckSrc = "hint";
            }
            // head footprint, from the upper part of the head only
            float footY = neckY + Mathf.Max(0.04f, HeadFootFrac * (topY - neckY));
            float hx0 = float.MaxValue, hx1 = float.MinValue, hz0 = float.MaxValue, hz1 = float.MinValue;
            foreach (var p in pts)
                if (p.y > footY) { hx0 = Mathf.Min(hx0, p.x); hx1 = Mathf.Max(hx1, p.x); hz0 = Mathf.Min(hz0, p.z); hz1 = Mathf.Max(hz1, p.z); }
            if (hx1 < hx0) { hx0 = cx - 0.1f; hx1 = cx + 0.1f; hz0 = zc - 0.1f; hz1 = zc + 0.1f; }
            float hcx = (hx0 + hx1) * 0.5f, hcz = (hz0 + hz1) * 0.5f;
            float hrx = (hx1 - hx0) * 0.5f + HeadMaskPad, hrz = (hz1 - hz0) * 0.5f + HeadMaskPad;
            float neckZ = 0f; int nzc = 0;
            foreach (var p in pts) if (p.y >= neckY && p.y < neckY + band && Mathf.Abs(p.x - hcx) < hrx) { neckZ += p.z; nzc++; }
            neckZ = nzc > 0 ? neckZ / nzc : hcz;

            var grid = new VGrid(pts, 0.04f);
            var tmp = new List<int>(512);
            // neck radius: median nearest surface around the neck axis (the neck itself, not a hood or collar around it)
            float neckR = TubeRadius(grid, pts, new Vector3(hcx, neckY + band * 0.5f, neckZ), Vector3.up, 0.3f, band * 0.5f, tmp, out int neckCov);
            float nrx = neckCov >= 6 ? Mathf.Clamp(neckR + NeckMaskPad, 0.04f, Mathf.Min(hrx, hrz)) : Mathf.Min(hrx, hrz);

            // hip width (just above the seat, rear part only so the knees do not count)
            float hLo = float.MaxValue, hHi = float.MinValue;
            foreach (var p in pts)
                if (Mathf.Abs(p.y - (hipY + 0.05f)) < 0.04f && p.z < backZ + 0.35f) { hLo = Mathf.Min(hLo, p.x); hHi = Mathf.Max(hHi, p.x); }
            float hipHalfW = hHi > hLo ? (hHi - hLo) * 0.5f : 0.12f;

            var S = new Vector3[2]; var E = new Vector3[2]; var H = new Vector3[2]; var Hc = new Vector3[2]; var J = new Vector3[2];
            var rA = new float[2]; var rH = new float[2]; var hasHand = new bool[2]; var handSrc = new string[2];
            var kneeZ = new float[2]; // knee front per side (for the hand-on-knee test below)
            float shoulderHalfW = 0f;
            Vector4[] hints = null;
            bool hintsOk = UseHandHints && HandHints.TryGetValue(id, out hints) && hints != null && hints.Length == 2
                           && Mathf.Abs(Mathf.DeltaAngle(def.modelYaw, HandHintYaw(id))) < 1f;
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1f : 1f;
                // shoulder joint
                float ySh = neckY - ShoulderDrop, ext = 0f;
                foreach (var p in pts) if (Mathf.Abs(p.y - ySh) < 0.03f) ext = Mathf.Max(ext, s * (p.x - cx));
                float zs = 0f; int zn = 0;
                foreach (var p in pts) if (Mathf.Abs(p.y - ySh) < 0.03f && s * (p.x - cx) > 0.6f * ext) { zs += p.z; zn++; }
                S[k] = new Vector3(cx + s * ShoulderInset * ext, ySh, zn > 0 ? zs / zn : neckZ);
                shoulderHalfW = Mathf.Max(shoulderHalfW, ext);
                float r0 = Mathf.Clamp(0.28f * ext, 0.045f, 0.10f); // elbow inset (the validated prototype's clamp)
                // hand hint first (snapped to the mesh; checked below once the elbow is known)
                Vector3 hand = Vector3.zero;
                bool got = false;
                handSrc[k] = "none";
                if (hintsOk)
                {
                    Vector4 h4 = hints[k];
                    float sc = h4.w > 0.1f ? height / h4.w : 1f;
                    var hp = new Vector3(cx + h4.x * sc, yMin + h4.y * sc, zc + h4.z * sc);
                    if (Snap(grid, pts, hp, 0.08f, 10, tmp, out hand)) { got = true; handSrc[k] = "hint"; }
                }
                else if (UseHandHints && HandHints.ContainsKey(id)) handSrc[k] = "yaw-mismatch";
                // elbow: the outermost point between the hip line and the shoulder
                float lmax = 0f;
                foreach (var p in pts) if (p.y > hipY + 0.12f && p.y < ySh - 0.08f) lmax = Mathf.Max(lmax, s * (p.x - cx));
                float ey = 0f, ez = 0f; int en = 0;
                foreach (var p in pts) if (p.y > hipY + 0.12f && p.y < ySh - 0.08f && s * (p.x - cx) > lmax - 0.02f) { ey += p.y; ez += p.z; en++; }
                E[k] = new Vector3(cx + s * (lmax - r0), en > 0 ? ey / en : ySh - 0.2f, en > 0 ? ez / en : S[k].z);
                // true arm radius: the upper arm's tube radius between shoulder and elbow
                Vector3 down = (E[k] - S[k]).normalized;
                float rs = 0f; int rc = 0;
                for (int f = 0; f < 3; f++)
                {
                    float rr = TubeRadius(grid, pts, Vector3.Lerp(S[k], E[k], 0.4f + 0.15f * f), down, 0.2f, 0.02f, tmp, out int cov);
                    if (cov >= 6) { rs += rr; rc++; }
                }
                rA[k] = rc > 0 ? Mathf.Clamp(rs / rc, ArmRadiusMin, ArmRadiusMax) : r0;
                rH[k] = Mathf.Max(rA[k] * 1.15f, HandRadiusMin);
                // a hint that snapped onto the wrong surface (other side, below the hips, beyond the arm's reach) is
                // rejected: a forearm capsule running to a thigh is exactly the blob arm
                if (got)
                {
                    float se = (E[k] - S[k]).magnitude, eh = (hand - E[k]).magnitude;
                    bool ok = s * (hand.x - cx) > 0.02f && hand.y > hipY - 0.05f && hand.y < ySh && eh <= Mathf.Max(1.8f * se, 0.3f) + rH[k];
                    if (!ok) { got = false; handSrc[k] = "rejected"; }
                }
                if (!got)
                {
                    // fallback: straight ahead of the elbow (forward and down). Not validated offline: check the log.
                    float reach = Mathf.Clamp(1.3f * (E[k] - S[k]).magnitude, 0.15f, 0.45f);
                    var guess = E[k] + new Vector3(0f, -0.35f, 1f).normalized * reach;
                    if (Snap(grid, pts, guess, 0.08f, 10, tmp, out hand)) { got = true; handSrc[k] += "(fallback)"; }
                }
                hasHand[k] = got;
                if (got)
                {
                    // the capsule ends at the snapped palm (as validated offline); the grip point PushStick uses sits a
                    // little back toward the elbow
                    Hc[k] = hand;
                    H[k] = Vector3.MoveTowards(hand, E[k], 0.03f);
                }
                else { Hc[k] = E[k]; H[k] = E[k]; }

                // leg: feet = lowest points on this side, knee front = forward-most point above them, hip joint behind it
                float fy = float.MaxValue;
                foreach (var p in pts) if (s * (p.x - cx) > 0.02f && p.y < fy) fy = p.y;
                Vector3 fs = Vector3.zero; int fn = 0;
                foreach (var p in pts) if (s * (p.x - cx) > 0.02f && p.y < fy + 0.05f) { fs += p; fn++; }
                Vector3 foot = fn > 0 ? fs / fn : new Vector3(cx + s * 0.15f, yMin, zc);
                float kz = float.MinValue;
                foreach (var p in pts)
                    if (s * (p.x - cx) > 0.03f && Mathf.Abs(p.x - foot.x) < 0.15f && p.y > yMin + 0.12f && p.y < hipY + 0.2f && p.z > kz) kz = p.z;
                if (kz == float.MinValue) kz = backZ + 0.45f;
                kneeZ[k] = kz;
                J[k] =new Vector3(cx + s * 0.45f * hipHalfW, hipY + 0.08f, backZ + LegJointDepthFrac * (kz - backZ));
            }

            var prof = new Profile
            {
                hipY = hipY, neckY = neckY, topY = topY, backZ = backZ, frontZ = zMax, cx = cx,
                pelvisPivot = new Vector3(cx, hipY + 0.05f, backZ + 0.15f),
                spinePivot = new Vector3(cx, hipY + 0.12f, backZ + 0.12f),
                headPivot = new Vector3(hcx, neckY - 0.02f, neckZ),
                hasBelly = def.bellyScale > 1.3f,
                legLPivot = J[0], legRPivot = J[1],
                armLPivot = S[0], armRPivot = S[1],
                // the crown bone is kept for the bone layout but carries no vertices: head, face and hair are rigid
                crownPivot = new Vector3(hcx, neckY + 0.5f * (topY - neckY), neckZ),
                hipHalfW = hipHalfW, shoulderHalfW = shoulderHalfW, hasArms = shoulderHalfW >= 0.08f,
            };
            var bmin = new Vector3(xMin, yMin, zMin);
            var bmax = new Vector3(xMax, topY, zMax);
            prof.rootBounds = new Bounds((bmin + bmax) * 0.5f, bmax - bmin);
            float bellyY = hipY + 0.3f * (neckY - hipY);
            prof.bellyPivot = new Vector3(cx, bellyY, backZ + 0.18f);

            // ---- raw weights (9 per vertex, bone order as in Attach)
            var W = new float[n * BoneCount];
            var rigid = new bool[n];
            float footLY = float.MaxValue, footRY = float.MaxValue;
            // the stick hand (k = 1 right unless the rider is left-handed: PushStick.Attach's rightHanded)
            int stickK = def.leftHanded ? 0 : 1;
            // hand-on-knee per arm: the palm lies on the front half of the thigh (between the hip joint and the knee
            // front) and inside the leg mask's height (it fades out over LegTop .. LegTop + 0.14). Hands on the hips
            // (C04) come out false; The Agent's clipboard hands (C01: the clipboard lies on his knees) come out true,
            // as do Big Dave's (measured Nov 8; the knight's right hand is false).
            var onKnee = new bool[2];
            for (int k = 0; k < 2; k++)
                onKnee[k] = hasHand[k] && Hc[k].z > J[k].z + 0.5f * (kneeZ[k] - J[k].z) && Hc[k].y < hipY + LegTop + 0.14f;
            prof.onKneeL = onKnee[0]; prof.onKneeR = onKnee[1];
            // thigh underside samples per leg (see Profile.thighUnderL): lowest leg vertex per step forward of the hip joint
            const int UnderBins = 24;
            const float UnderStep = 0.025f;
            var under = new Vector3[2 * UnderBins];
            var underOk = new bool[2 * UnderBins];
            var shZone = new float[2];
            for (int k = 0; k < 2; k++) shZone[k] = ShoulderZoneFrac * (E[k] - S[k]).magnitude + rA[k];
            for (int i = 0; i < n; i++)
            {
                var p = pts[i];
                // head: above the neck AND inside the head mask -> rigid. Sideways the mask is the neck at the neck
                // line, widening to the head footprint above; front-back it is the head's depth throughout
                float wid = Smooth(neckY + NeckBlendAbove, neckY + NeckBlendAbove + Mathf.Max(0.001f, HeadMaskWiden), p.y);
                float mrx = Mathf.Lerp(nrx, hrx, wid);
                float ex = (p.x - hcx) / mrx, ezz = (p.z - hcz) / hrz;
                float wHead = Smooth(neckY - NeckBlendBelow, neckY + NeckBlendAbove, p.y) * (1f - Smooth(1f, 1.3f, Mathf.Sqrt(ex * ex + ezz * ezz)));
                // leg masks (raw, before anything takes its share; the arms below need them for the contact zone):
                // forward of the hip joint and under the thigh top
                float side = Smooth(-0.03f, 0.03f, p.x - cx); // 0 = left (-x), 1 = right (+x)
                float legTopFade = 1f - Smooth(hipY + LegTop, hipY + LegTop + 0.14f, p.y);
                // ...or clearly below the seat underside wherever it is front to back: calves tucked back under the
                // seat (C06) lie behind the hip joint and were left on the pelvis, so the knee tore between a moving
                // thigh and a still shin. The bottom itself (down to ~5 cm under the hip line, cushion sink) stays torso.
                float below = 1f - Smooth(hipY - 0.12f, hipY - 0.05f, p.y);
                float legL = Mathf.Max(Smooth(J[0].z - 0.04f, J[0].z + 0.12f, p.z), below) * legTopFade * (1f - side);
                float legR = Mathf.Max(Smooth(J[1].z - 0.04f, J[1].z + 0.12f, p.z), below) * legTopFade * side;
                float legAny = legL + legR; // <= 1 (the side split sums to 1)
                // arms: capsule chain shoulder -> elbow -> hand, blended only around the shoulder
                float armL = 0f, armR = 0f;
                for (int k = 0; k < 2; k++)
                {
                    float t2 = 0f;
                    float d1 = SegDist(p, S[k], E[k], out float t1) / rA[k];
                    // inside the leg volume the forearm / hand capsule uses the real tube thickness (>= LegZoneHandRadius)
                    // instead of the inflated hand radius (>= 7 cm), which swallowed the kneecap under a resting hand:
                    // a raised arm dragged the knee up to 14 cm (pose harness, Nov 9)
                    float rHk = legAny > 0f ? Mathf.Lerp(rH[k], Mathf.Max(LegZoneHandRadius, rA[k] * 1.15f), Mathf.Clamp01(legAny)) : rH[k];
                    float d2 = hasHand[k] ? SegDist(p, E[k], Hc[k], out t2) / Mathf.Max(0.01f, Mathf.Min(rH[k], rHk)) : float.MaxValue;
                    float dn = Mathf.Min(d1, d2);
                    float shoulder = d1 <= d2 ? Smooth(-0.35f, 0.3f, t1) : 1f;
                    float nearSh = 1f - Smooth(0.8f * shZone[k], shZone[k], (p - S[k]).magnitude);
                    float fall = Mathf.Lerp(Mathf.Min(ContactFalloff, LimbFalloff), LimbFalloff, nearSh);
                    float a = (1f - Smooth(1f, 1f + fall, dn)) * shoulder;
                    if (a > 0f && legAny > 0f)
                    {
                        // hand-on-knee contact zone: the hand capsule (>= 7 cm radius) swallowed the knee cap and thigh
                        // top under a resting forearm, so every stick stroke and torso lean dragged a patch of knee with
                        // the arm. Inside the leg volume, skin BELOW the nearest arm axis point goes back to the leg; the
                        // forearm and palm above it keep the arm. The band is measured from the REAL tube surface (rA, up
                        // to the hand's 1.15x at the palm end), not the inflated capsule radius (rH >= 7 cm): measured in
                        // rH it started inside the forearm and split it lengthwise on every stroke.
                        bool fore = d2 < d1;
                        float tc2 = Mathf.Clamp01(t2);
                        Vector3 cp = fore ? Vector3.Lerp(E[k], Hc[k], tc2) : Vector3.Lerp(S[k], E[k], Mathf.Clamp01(t1));
                        float cr = fore ? rA[k] * Mathf.Lerp(1f, 1.15f, tc2) : rA[k];
                        float cFrom = Mathf.Max(0f, ContactBelowFrom) * cr;
                        float underArm = Smooth(cFrom, Mathf.Max(cFrom + 0.001f, ContactBelowTo * cr), cp.y - p.y);
                        float outTube = Smooth(0.85f * cr, 1.1f * cr, (p - cp).magnitude); // never cut skin inside the tube
                        a *= 1f - legAny * underArm * outTube;
                        // the non-stick hand of a hand-on-knee rider has no reason to leave the knee it is modelled on:
                        // it rides the leg, graded along the forearm (elbow end stays arm, palm end follows the leg) so
                        // the stretch spreads over the whole forearm instead of a short band at the elbow
                        if (NonStickHandRidesKnee && fore && k != stickK && onKnee[k]) a *= 1f - legAny * Smooth(0.25f, 0.8f, tc2);
                    }
                    if (k == 0) armL = a; else armR = a;
                }
                float rem = 1f - wHead;
                float wAL = armL * rem, wAR = armR * rem, aSum = wAL + wAR;
                if (aSum > rem && aSum > 0f) { wAL *= rem / aSum; wAR *= rem / aSum; aSum = rem; }
                rem -= aSum;
                // thigh underside (raw mask, so the skin under a resting hand counts too). Only the thigh band: calves
                // tucked under the seat (C06) or a hanging hand deeper than the cap's ignore depth below the hip line
                // (= the seat underside here) would otherwise win the bin and hide the thigh above them
                if (p.y >= hipY - Mathf.Max(0.02f, CushionIgnoreDepth) && p.y <= hipY + LegTop)
                    for (int k = 0; k < 2; k++)
                    {
                        if ((k == 0 ? legL : legR) <= 0.5f) continue;
                        int ub = Mathf.FloorToInt((p.z - J[k].z) / UnderStep);
                        if (ub < 0 || ub >= UnderBins) continue;
                        int uix = k * UnderBins + ub;
                        if (!underOk[uix] || p.y < under[uix].y) { under[uix] = p; underOk[uix] = true; }
                    }
                float wLL = legL * rem, wLR = legR * rem, lSum = wLL + wLR;
                if (lSum > rem && lSum > 0f) { wLL *= rem / lSum; wLR *= rem / lSum; lSum = rem; }
                rem -= lSum;
                // torso remainder: pelvis -> spine by height, belly in front
                float up = Smooth(hipY + 0.06f, hipY + 0.3f, p.y);
                float wSpine = rem * up, wPel = rem * (1f - up), wBelly = 0f;
                if (prof.hasBelly)
                {
                    float fwd = Smooth(backZ + 0.22f, backZ + 0.4f, p.z);
                    float vert = 1f - Smooth(0.08f, 0.28f, Mathf.Abs(p.y - bellyY));
                    wBelly = Mathf.Min(wSpine, fwd * vert * 0.85f * rem);
                    wSpine -= wBelly;
                }
                int o = i * BoneCount;
                W[o] = wPel; W[o + 1] = wSpine; W[o + 2] = wHead; W[o + 3] = wBelly;
                W[o + 4] = wLL; W[o + 5] = wLR; W[o + 6] = wAL; W[o + 7] = wAR; W[o + 8] = 0f;
                rigid[i] = wHead >= 0.999f;

                if (wLL > 0.5f && p.y < footLY) { footLY = p.y; prof.footL = p - prof.legLPivot; prof.hasFootL = true; }
                if (wLR > 0.5f && p.y < footRY) { footRY = p.y; prof.footR = p - prof.legRPivot; prof.hasFootR = true; }
            }
            if (hasHand[0]) { prof.handL = H[0] - S[0]; prof.hasHandL = true; }
            if (hasHand[1]) { prof.handR = H[1] - S[1]; prof.hasHandR = true; }
            prof.thighUnderL = PackUnder(under, underOk, 0, UnderBins);
            prof.thighUnderR = PackUnder(under, underOk, 1, UnderBins);

            // ---- smooth over the welded surface, then keep the 4 strongest (renormalised)
            int[] tris = null;
            try { tris = src.triangles; } catch (System.Exception) { tris = null; }
            int passes = tris != null && tris.Length >= 3 ? Mathf.Max(0, WeightSmoothPasses) : 0;
            var raw = passes > 0 && ContactSafeSmoothing ? (float[])W.Clone() : null;
            if (passes > 0) SmoothWeights(pts, tris, W, rigid, passes);
            if (raw != null)
            {
                var zone = new float[2];
                for (int k = 0; k < 2; k++) zone[k] = shZone[k];
                LimitContactBleed(W, raw, pts, S, zone, n);
            }
            var bw = new BoneWeight[n];
            int maxInf = 0;
            for (int i = 0; i < n; i++)
            {
                bw[i] = Top4(W, i * BoneCount, out int inf);
                if (inf > maxInf) maxInf = inf;
            }

            var mesh = Object.Instantiate(src);
            mesh.name = src.name + "_skinned";
            mesh.boneWeights = bw;
            if (LogBuild)
                Debug.Log("[OCC rig] " + id + ": " + n + " verts, max " + maxInf + " influences (Bone4), smoothed " + passes
                          + " passes, neckY " + neckY.ToString("F3") + " " + neckSrc + ", neck mask " + nrx.ToString("F2")
                          + " -> head " + hrx.ToString("F2") + "x" + hrz.ToString("F2")
                          + ", arm r " + rA[0].ToString("F3") + "/" + rA[1].ToString("F3")
                          + ", elbow " + E[0].ToString("F2") + "/" + E[1].ToString("F2")
                          + ", hands " + handSrc[0] + "/" + handSrc[1]
                          + " L" + Hc[0].ToString("F2") + " R" + Hc[1].ToString("F2") + ", hipJoint z " + J[1].z.ToString("F2")
                          + ", stick " + (stickK == 1 ? "R" : "L") + ", onKnee L" + onKnee[0] + " R" + onKnee[1]
                          + ", thigh underside " + prof.thighUnderL.Length + "/" + prof.thighUnderR.Length);
            return new Skinned { mesh = mesh, prof = prof, builtHeight = def.seatedHeight, builtYaw = def.modelYaw, builtLeftHanded = def.leftHanded };
        }

        /// <summary>Smoothing only blends weights across real joints (Nov 9, menu deformation pass). The surface smoothing
        /// runs over the whole welded Tripo shell, which also welds non-joints together: a hand resting on a knee, a belly
        /// lying on the thighs, hands on the hips, a forearm along the flank. Across those it spread arm weight into the
        /// knee, leg weight into the belly, and so on - a raised arm lifted the thigh under the hand (pose harness heat
        /// maps). After smoothing, a vertex may gain weight only from its raw dominant bone's anatomical neighbours; from
        /// any other bone it keeps at most its raw (geometric) weight, the excess going back to its dominant bone. Arm and
        /// torso count as neighbours only near the shoulder (ShoulderZoneFrac of the upper arm plus its radius).</summary>
        public static bool ContactSafeSmoothing = true;
        public static float ShoulderZoneFrac = 0.6f;
        /// <summary>Smallest forearm / hand capsule radius (m) inside the leg volume (see the arm capsule).</summary>
        public static float LegZoneHandRadius = 0.045f;
        /// <summary>Arm weight falloff (capsule radii) away from the shoulder: where a forearm or hand lies on a thigh, belly
        /// or flank the meshes are welded, and the 0.35-radius shoulder falloff there handed up to half the arm weight to
        /// the skin it rests on (a raised arm lifted the thigh 9-15 cm). Off the shoulder the arm-to-body change is a
        /// contact, so it is kept to a narrow seam; the shoulder itself keeps LimbFalloff.</summary>
        public static float ContactFalloff = 0.08f;

        // anatomical neighbours per bone, bone order Pelvis Spine Head Belly LegL LegR ArmL ArmR Crown
        static readonly int[] JointNeighbours =
        {
            (1 << 1) | (1 << 3) | (1 << 4) | (1 << 5),                                   // Pelvis: spine, belly, legs
            (1 << 0) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5) | (1 << 6) | (1 << 7),  // Spine: pelvis, head, belly, legs (lap crease), arms (shoulders)
            (1 << 1),                                                                    // Head: spine (neck)
            (1 << 0) | (1 << 1),                                                         // Belly: torso only (not the thighs it rests on)
            (1 << 0) | (1 << 1),                                                         // LegL: hip
            (1 << 0) | (1 << 1),                                                         // LegR: hip
            (1 << 1),                                                                    // ArmL: shoulder
            (1 << 1),                                                                    // ArmR: shoulder
            0,                                                                           // Crown
        };

        static void LimitContactBleed(float[] W, float[] raw, Vector3[] pts, Vector3[] S, float[] shoulderZone, int n)
        {
            for (int i = 0; i < n; i++)
            {
                int o = i * BoneCount;
                int d = 0; float best = -1f;
                for (int b = 0; b < BoneCount; b++) if (raw[o + b] > best) { best = raw[o + b]; d = b; }
                float moved = 0f;
                for (int b = 0; b < BoneCount; b++)
                {
                    if (b == d || W[o + b] <= raw[o + b]) continue;
                    bool ok = (JointNeighbours[d] & (1 << b)) != 0;
                    // arm <-> torso only at the shoulder (a forearm along the flank or on the belly is a contact)
                    if (ok && d == 1 && (b == 6 || b == 7)) ok = (pts[i] - S[b - 6]).magnitude < shoulderZone[b - 6];
                    if (ok && (d == 6 || d == 7) && b == 1) ok = (pts[i] - S[d - 6]).magnitude < shoulderZone[d - 6];
                    if (ok) continue;
                    moved += W[o + b] - raw[o + b];
                    W[o + b] = raw[o + b];
                }
                W[o + d] += moved;
            }
        }

        /// <summary>The found thigh-underside samples of one leg (k = 0 left, 1 right), front-to-back order kept.</summary>
        static Vector3[] PackUnder(Vector3[] under, bool[] ok, int k, int bins)
        {
            int cnt = 0;
            for (int b = 0; b < bins; b++) if (ok[k * bins + b]) cnt++;
            var res = new Vector3[cnt];
            int w = 0;
            for (int b = 0; b < bins; b++) if (ok[k * bins + b]) res[w++] = under[k * bins + b];
            return res;
        }

        /// <summary>
        /// Laplacian smoothing of the raw weights over the mesh surface (build time only). Vertices at the same
        /// position (UV/normal seams, the Tripo welds) are merged first so the smoothing crosses seams and both sides
        /// keep identical weights. Each pass: half own weights, half the neighbour average. Rigid-head vertices keep
        /// their weights (the head stays one rigid piece); everything else, including the neck, blends.
        /// </summary>
        static void SmoothWeights(Vector3[] pts, int[] tris, float[] W, bool[] rigid, int passes)
        {
            int n = pts.Length;
            var rep = new int[n];
            var weld = new Dictionary<long, int>(n);
            for (int i = 0; i < n; i++)
            {
                // 0.1 mm grid (fitted space is metres, well inside +-100 m)
                long kx = Mathf.RoundToInt(pts[i].x * 1e4f) + (1L << 20), ky = Mathf.RoundToInt(pts[i].y * 1e4f) + (1L << 20), kz = Mathf.RoundToInt(pts[i].z * 1e4f) + (1L << 20);
                long key = (kx << 42) | (ky << 21) | kz;
                if (weld.TryGetValue(key, out int r)) rep[i] = r; else { weld[key] = i; rep[i] = i; }
            }
            // CSR adjacency between representatives (an edge shared by two triangles counts twice)
            var deg = new int[n + 1];
            for (int t = 0; t + 2 < tris.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = rep[tris[t + e]], b = rep[tris[t + (e + 1) % 3]];
                    if (a != b) { deg[a]++; deg[b]++; }
                }
            var start = new int[n + 1];
            for (int i = 0; i < n; i++) start[i + 1] = start[i] + deg[i];
            var fill = new int[n];
            System.Array.Copy(start, fill, n);
            var adj = new int[start[n]];
            for (int t = 0; t + 2 < tris.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = rep[tris[t + e]], b = rep[tris[t + (e + 1) % 3]];
                    if (a != b) { adj[fill[a]++] = b; adj[fill[b]++] = a; }
                }
            // a welded group is rigid if any member is
            var fixedRep = new bool[n];
            for (int i = 0; i < n; i++) if (rigid[i]) fixedRep[rep[i]] = true;

            const int B = BoneCount;
            var cur = W;
            var nxt = new float[W.Length];
            var sum = new float[B];
            for (int it = 0; it < passes; it++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (rep[i] != i) continue;
                    int o = i * B, d = start[i + 1] - start[i];
                    if (fixedRep[i] || d == 0) { for (int b = 0; b < B; b++) nxt[o + b] = cur[o + b]; continue; }
                    for (int b = 0; b < B; b++) sum[b] = 0f;
                    for (int j = start[i]; j < start[i + 1]; j++)
                    {
                        int q = adj[j] * B;
                        for (int b = 0; b < B; b++) sum[b] += cur[q + b];
                    }
                    float inv = 0.5f / d;
                    for (int b = 0; b < B; b++) nxt[o + b] = 0.5f * cur[o + b] + sum[b] * inv;
                }
                var sw = cur; cur = nxt; nxt = sw;
            }
            // seam duplicates take their representative's result; the result goes back into W
            for (int i = 0; i < n; i++)
            {
                int o = i * B, q = rep[i] * B;
                for (int b = 0; b < B; b++) W[o + b] = cur[q + b];
            }
        }

        /// <summary>The (up to) 4 strongest influences of one vertex, renormalised to sum to 1; weights at or below
        /// 0.001 are dropped. count = influences kept.</summary>
        static BoneWeight Top4(float[] w, int off, out int count)
        {
            int i0 = -1, i1 = -1, i2 = -1, i3 = -1;
            for (int b = 0; b < BoneCount; b++)
            {
                float v = w[off + b];
                if (v <= 1e-3f) continue;
                if (i0 < 0 || v > w[off + i0]) { i3 = i2; i2 = i1; i1 = i0; i0 = b; }
                else if (i1 < 0 || v > w[off + i1]) { i3 = i2; i2 = i1; i1 = b; }
                else if (i2 < 0 || v > w[off + i2]) { i3 = i2; i2 = b; }
                else if (i3 < 0 || v > w[off + i3]) { i3 = b; }
            }
            if (i0 < 0) { count = 1; return new BoneWeight { boneIndex0 = 0, weight0 = 1f }; }
            float w0 = w[off + i0], w1 = i1 >= 0 ? w[off + i1] : 0f, w2 = i2 >= 0 ? w[off + i2] : 0f, w3 = i3 >= 0 ? w[off + i3] : 0f;
            float s = w0 + w1 + w2 + w3;
            count = 1 + (i1 >= 0 ? 1 : 0) + (i2 >= 0 ? 1 : 0) + (i3 >= 0 ? 1 : 0);
            return new BoneWeight
            {
                boneIndex0 = i0, weight0 = w0 / s,
                boneIndex1 = Mathf.Max(0, i1), weight1 = w1 / s,
                boneIndex2 = Mathf.Max(0, i2), weight2 = w2 / s,
                boneIndex3 = Mathf.Max(0, i3), weight3 = w3 / s,
            };
        }

        /// <summary>Damped spring, sub-stepped so the result does not depend on the frame rate (WebGL frames can be
        /// 50 ms long; one big explicit step overshoots and then gets clamped into a visible snap).</summary>
        static void Spring(ref Vector2 s, float target, float k, float damp, float dt)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / Mathf.Max(0.001f, MaxSpringStep)), 1, 12);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                float a = k * (target - s.x) - damp * s.y;
                s.y += a * h;
                s.x += s.y * h;
            }
        }

        /// <summary>Soft limit: about x for small x, approaches +-lim smoothly and never passes it (lim * tanh(x / lim)).</summary>
        static float SoftLimit(float x, float lim)
        {
            if (lim <= 1e-3f) return 0f;
            return lim * (float)System.Math.Tanh(x / lim);
        }

        /// <summary>Asymmetric soft limit: positive values toward +pos, negative toward -neg (both magnitudes).</summary>
        static float SoftLimit(float x, float neg, float pos) => x >= 0f ? SoftLimit(x, Mathf.Max(0f, pos)) : -SoftLimit(-x, Mathf.Max(0f, neg));

        /// <summary>Spring target clamp: 1.5x the limit, so the spring never winds up far past what the soft limit shows.</summary>
        static float TargetClamp(float x, float neg, float pos) => Mathf.Clamp(x, -1.5f * Mathf.Max(0f, neg), 1.5f * Mathf.Max(0f, pos));

        // ---------------------------------------------------------------- events

        void TryBind()
        {
            if (bound || !rig || !rig.motor) return;
            boundMotor = rig.motor;
            boundMotor.PushAccepted += OnPush;
            boundOcc = rig.occupant;
            if (boundOcc) boundOcc.Recovered += OnRecovered;
            bound = true;
        }

        void OnDestroy()
        {
            if (!bound) return;
            if (boundMotor) boundMotor.PushAccepted -= OnPush;
            if (boundOcc) boundOcc.Recovered -= OnRecovered;
            bound = false;
        }

        void OnPush(ChairMotor m)
        {
            if (StickInUse)
            {
                // the stick does the pushing (PushStick drives the stick arm): legs stay planted, the torso just
                // lurches forward and toward the stick side with the stroke
                bJig.y += 1.6f;
                sPitch.y += 25f;
                sRoll.y += stickRightArm ? 20f : -20f;
                return;
            }
            // the foot that pushed swings down and back, the opposite arm counter-swings a little. Not the arm holding
            // a joust lance: that swing made the lance's grip end wag on alternate pushes.
            bool lance = stick && stick.LanceInHand;
            if (m.LastPushLeft) { kickL.y += KickImpulse; if (!(lance && stickRightArm)) armRP.y -= 90f; }
            else { kickR.y += KickImpulse; if (!(lance && !stickRightArm)) armLP.y -= 90f; }
            bJig.y += 2.2f;
            sPitch.y += 0.6f;
        }

        void OnRecovered(Occupant o)
        {
            // plop back into the seat: squash, overshoot, settle, plus a little nod
            squash.x = -0.12f; squash.y = 0f;
            squashing = true;
            squashStart = Time.time;
            hxPitch.y += 140f;
            lastVel = Vector3.zero; accF = Vector3.zero;
            if (pendingCelebrate) StartCelebrate(pendingWon);
        }

        /// <summary>
        /// CONTRACT (gameplay calls it via SendMessage("Celebrate", won)): a 2.5 s win or lose pose.
        /// While the rider is thrown it is remembered and played after the re-seat. Calling it again restarts it.
        /// </summary>
        public void Celebrate(bool won)
        {
            if (!spine) return;
            // an eliminated rider never re-seats (Occupant.Recover early-outs), so nothing would ever play it
            if (rig && rig.occupant && rig.occupant.State == OccupantState.Eliminated) { pendingCelebrate = false; return; }
            bool away = rig && rig.occupant && (!rig.occupant.Active || transform.parent != rig.seat);
            if (away) { pendingCelebrate = true; pendingWon = won; return; }
            StartCelebrate(won);
        }

        void StartCelebrate(bool won)
        {
            pendingCelebrate = false;
            celebrating = true;
            celWon = won;
            celStart = Time.time;
            hxPitch.y += won ? -80f : 60f;
        }

        // ---------------------------------------------------------------- rest pose

        void MeasureRest()
        {
            restMeasured = true;
            restPitch = 0f;
            if (!rig || prof == null) return;
            float best = 0f;
            geoL = default; geoR = default;
            if (prof.hasFootL && legL) { geoL = MeasureLeg(legL, legLRestPos, legLRest, prof.footL); best = Mathf.Max(best, RestDropFor(geoL)); }
            if (prof.hasFootR && legR) { geoR = MeasureLeg(legR, legRRestPos, legRRest, prof.footR); best = Mathf.Max(best, RestDropFor(geoR)); }
            restPitch = best;
            cushionCap = float.MaxValue;
            if (best > 0f)
            {
                if (legL) cushionCap = Mathf.Min(cushionCap, CushionCapFor(legL, legLRestPos, legLRest, prof.legLPivot, prof.thighUnderL, best));
                if (legR) cushionCap = Mathf.Min(cushionCap, CushionCapFor(legR, legRRestPos, legRRest, prof.legRPivot, prof.thighUnderR, best));
            }
            if (LogBuild)
                Debug.Log("[OCC rig] rest " + (rig.characterDef ? rig.characterDef.id : "?") + " on " + (rig.chairDef ? rig.chairDef.id : "?")
                          + ": restPitch " + restPitch.ToString("F1") + " cushionCap "
                          + (cushionCap == float.MaxValue ? "none" : cushionCap.ToString("F1"))
                          + " -> stick rest " + Mathf.Min(restPitch, Mathf.Max(0f, StickLegRestDeg), StickLegCushionCap ? cushionCap : float.MaxValue).ToString("F1"));
        }

        /// <summary>
        /// Largest leg pitch (deg, 0..maxDeg, 0.5 deg steps) at which none of this leg's thigh-underside samples that rest
        /// in the cushion's front band (CushionFrontBand behind its front edge) drops more than CushionThighSink below
        /// the lower of its own rest height and the cushion top. maxDeg when the chair's cushion was not measured.
        /// Spawn-time only (MeasureRest). The cushion is measured in chair-root space at the swivel's rest pose and turns
        /// with the swivel, so the samples are taken in the swivel's frame (rest offset added back), not the root's.
        /// </summary>
        float CushionCapFor(Transform leg, Vector3 restPos, Quaternion restRot, Vector3 pivot, Vector3[] under, float maxDeg)
        {
            if (under == null || under.Length == 0 || !rig || !rig.chairDef) return maxDeg;
            var ci = SeatFit.Cached(rig.chairDef);
            if (ci == null || float.IsNaN(ci.cushFront) || float.IsNaN(ci.cushRear)) return maxDeg;
            var par = leg.parent;
            if (!par) return maxDeg;
            Transform frame = rig.swivel ? rig.swivel : rig.transform;
            Vector3 frameOff = rig.swivel ? rig.swivel.localPosition : Vector3.zero; // the Visual sits at identity under the root
            float sink = Mathf.Max(0f, CushionThighSink);
            float bandRear = Mathf.Max(ci.cushRear, ci.cushFront - Mathf.Max(0.01f, CushionFrontBand));
            float cap = maxDeg;
            foreach (var u in under)
            {
                Vector3 off = u - pivot;
                Vector3 rest = frameOff + frame.InverseTransformPoint(par.TransformPoint(restPos + restRot * off));
                // only the front band: past the front edge the thigh is free to drop, and near the hip pivot a pitch
                // barely moves it (the fit itself seats every rider SeatSink into the cushion, so testing those samples
                // against the bare cushion top made the cap 0 for everyone)
                if (rest.z < bandRear || rest.z > ci.cushFront) continue;
                if (rest.y < ci.seatTop - Mathf.Max(0f, CushionIgnoreDepth)) continue;  // a calf / deep sink, not the top
                // never more than CushionThighSink below the lower of the sample's rest height and the cushion top: a
                // thigh above the top may come down to it (minus the sink), one the fit already pressed in may sink
                // that much further, never more
                float allowed = (rest.y - Mathf.Min(rest.y, ci.seatTop)) + sink;
                for (float th = 0.5f; th <= cap + 1e-3f; th += 0.5f)
                {
                    Vector3 q = frameOff + frame.InverseTransformPoint(par.TransformPoint(restPos + restRot * (Quaternion.Euler(th, 0f, 0f) * off)));
                    if (rest.y - q.y > allowed) { cap = th - 0.5f; break; }
                }
                if (cap <= 0f) return 0f;
            }
            return Mathf.Max(0f, cap);
        }

        /// <summary>
        /// Foot geometry of one leg at its REST pose (independent of whatever the springs did earlier), in pelvis-local
        /// units so it matches the bone's localPosition. The floor is the chair root's y = 0.
        /// </summary>
        LegGeo MeasureLeg(Transform leg, Vector3 restPos, Quaternion restRot, Vector3 off)
        {
            var g = new LegGeo();
            var par = leg.parent;
            if (!par) return g;
            // chair-space height (rig.seat may sit under a swivel, so never use seat-local heights)
            float feetChair = rig.transform.InverseTransformPoint(par.TransformPoint(restPos + restRot * off)).y;
            // chair-space length of one pelvis-local unit, to convert the height into the bone's units
            float unit = rig.transform.InverseTransformVector(par.TransformVector(Vector3.up)).magnitude;
            if (unit < 1e-4f) return g;
            g.a = -off.y;                              // foot below the leg pivot
            float b = off.z;                           // and in front of it
            g.len = Mathf.Sqrt(g.a * g.a + b * b);
            g.phi0 = Mathf.Atan2(b, g.a);              // foot angle from straight down, + = forward
            g.feet = feetChair / unit;
            g.ok = g.len >= 0.05f && g.a > 0f;
            return g;
        }

        /// <summary>Leg pitch that lowers a dangling foot toward the floor (tall seats such as the bar stool).</summary>
        static float RestDropFor(LegGeo g)
        {
            if (!g.ok || g.feet <= 0.12f) return 0f;
            float wantCos = Mathf.Clamp((g.a + g.feet - 0.06f) / g.len, -1f, 1f);
            float theta = g.phi0 - Mathf.Acos(wantCos); // swinging down and back by theta drops the foot as needed
            return Mathf.Clamp(theta * Mathf.Rad2Deg, 0f, Mathf.Max(0f, MaxRestPitch));
        }

        /// <summary>
        /// How far the foot would sink below the floor at total leg pitch <paramref name="thDeg"/> (+X = down and back).
        /// The leg bone is lifted by this so the foot slides back along the floor (a push) instead of sinking into it.
        /// </summary>
        static float FloorPen(in LegGeo g, float thDeg)
        {
            if (!g.ok) return 0f;
            float drop = g.len * Mathf.Cos(g.phi0 - thDeg * Mathf.Deg2Rad) - g.a;
            // clearance never below 0: a model whose feet already touch (or dip into) the floor at rest is not
            // lifted at rest, only by the extra drop of the kick
            return Mathf.Max(0f, drop - Mathf.Max(0f, g.feet - 0.02f));
        }

        /// <summary>
        /// Leg pitch (deg) to take back so the foot just touches the floor at total pitch <paramref name="thDeg"/>
        /// instead of sinking (0 when it does not sink; negative for a foot behind the hip pivot, which sinks when the
        /// leg pitches back). Rotating the leg about its hip pivot keeps the hip end where it is, where FloorPen's lift
        /// moved the whole bone (and the hip crease) up and down. Same floor clearance rule as FloorPen.
        /// </summary>
        static float FloorCounterRot(in LegGeo g, float thDeg)
        {
            if (!g.ok || FloorPen(g, thDeg) <= 0f) return 0f;
            float c = (g.a + Mathf.Max(0f, g.feet - 0.02f)) / g.len;
            if (c >= 1f) return 0f;
            // the foot sinks for pitches within phi0 +- half; theta = 0 is clear by construction, so the touching pitch
            // is the edge on the rest side
            float half = Mathf.Acos(Mathf.Max(-1f, c)) * Mathf.Rad2Deg, phi = g.phi0 * Mathf.Rad2Deg;
            float edge = phi >= 0f ? phi - half : phi + half;
            return thDeg - edge;
        }

        // ---------------------------------------------------------------- animation

        void LateUpdate()
        {
            if (!spine) return;
            float dt = Mathf.Min(Time.deltaTime, Mathf.Max(0.01f, MaxFrameDt));
            if (dt <= 0f) return;
            TryBind();
            if (!restMeasured && rig && rig.seat && transform.parent == rig.seat) MeasureRest();

            float now = Time.time;
            float t = now + seed;
            var mode = DebugPose;
            var motor = rig ? rig.motor : null;
            var occ = rig ? rig.occupant : null;
            Rigidbody rag = occ ? occ.RagdollBody : null;
            if (pendingCelebrate && occ && occ.State == OccupantState.Eliminated) pendingCelebrate = false;
            bool flailing = rag && (occ.State == OccupantState.Ejected || occ.State == OccupantState.Eliminated);
            bool seated = motor && occ && occ.Active && transform.parent == rig.seat;
            bool preview = !motor;
            Vector3 angVel = flailing ? rag.angularVelocity : Vector3.zero;
            if (mode == DebugPoseMode.Flail)
            {
                flailing = true;
                angVel = new Vector3(Mathf.Sin(t * 2.3f) * 6f, Mathf.Sin(t * 1.3f) * 2f, Mathf.Cos(t * 1.7f) * 6f);
            }
            if (flailing) seated = false;

            float pitchT = 0f, rollT = 0f, headYawT = 0f;
            float hxPitchT = 0f, hxRollT = 0f;
            bool useStick = StickInUse;
            float legRest = useStick ? Mathf.Min(restPitch, Mathf.Max(0f, StickLegRestDeg)) : restPitch;
            if (useStick && StickLegCushionCap) legRest = Mathf.Min(legRest, cushionCap); // thighs stay on the cushion
            // menu preview: the modelled sitting pose. The gameplay leg drop (feet toward the floor) pitched The Agent's
            // legs 8 deg away from his hips and the clipboard lying across his knees (menu audit Nov 8)
            if (!motor && DebugPose == DebugPoseMode.None && MenuKeepModelLegs) legRest = 0f;
            float legLT = legRest, legRT = legRest, legYawT = 0f;
            float armLPT = 0f, armRPT = 0f, armOutT = 0f, armRRaise = 0f;
            float wob = 0f, yawRate = 0f, speed = 0f, accZ = 0f;
            // flail strength: full while tumbling, reaching 0 (truly limp, no twitching) once the thrown body is at rest
            float flailAmt = 0f;
            if (flailing)
            {
                float motion = angVel.magnitude + (rag != null ? rag.linearVelocity.magnitude : 6f);
                flailAmt = mode == DebugPoseMode.Flail ? 1f : Mathf.Clamp01((motion - 0.3f) * 0.3f);
            }

            if (seated)
            {
                var vel = motor.Body.linearVelocity;
                Vector3 accLocal;
                if (UseMotorAccel)
                {
                    // measured once per physics step and low-passed there (chair frame): frame-rate independent
                    accLocal = motor.LocalAccel;
                    lastVel = vel;
                }
                else
                {
                    var acc = Vector3.ClampMagnitude((vel - lastVel) / dt, 40f); lastVel = vel;
                    // frames without a physics step give 0, frames with one give a spike: low-pass it
                    accF = Vector3.Lerp(accF, acc, 1f - Mathf.Exp(-12f * dt));
                    accLocal = motor.transform.InverseTransformDirection(accF);
                }
                accZ = accLocal.z;
                yawRate = motor.YawRate;
                speed = motor.Speed;
                // inertia: speeding up pushes the torso back, braking throws it forward
                pitchT += Mathf.Clamp(-accZ * 2.2f, -14f, 14f);
                // lean into the turn like a rider, more at speed
                rollT += Mathf.Clamp(yawRate * speed * 3.2f, -16f, 16f);
                rollT += motor.command.lean * 9f;
                headYawT = Mathf.Clamp(motor.command.steer * 18f + yawRate * 5f, -28f, 28f);
                if (motor.Braced) { pitchT += 14f; armLPT -= BracedArmDeg; armRPT -= BracedArmDeg; }
                wob = motor.Wobble01;
                if (wob > 0.4f) rollT += Mathf.Sin(t * 22f) * (wob - 0.4f) * 18f;
                if (speed < 0.4f) headYawT += IdleLook(t);
                // feet: dig in when braking, point into the steer. Not with the stick: the legs stay planted (the brake
                // pitch sank the thighs into the cushion, the yaw slid the knees under the hands and into the armrests)
                if (motor.command.brake) { float bk = useStick ? StickBrakeLegDeg : 12f; legLT += bk; legRT += bk; }
                legYawT = (useStick ? StickLegYawDeg : 8f) * Mathf.Clamp(motor.command.steer, -1f, 1f);
            }
            else if (flailing)
            {
                lastVel = Vector3.zero; accF = Vector3.zero;
                if (now >= nextFlail)
                {
                    nextFlail = now + 0.25f;
                    flailPT = Random.Range(-28f, 28f);
                    flailRT = Random.Range(-28f, 28f);
                }
                pitchT = flailPT * flailAmt; rollT = flailRT * flailAmt;
                headYawT = flailRT * 0.6f * flailAmt;
                // the head whips against the tumble
                var avL = transform.InverseTransformDirection(angVel);
                hxPitchT = Mathf.Clamp(-avL.x * 5f, -35f, 35f);
                hxRollT = Mathf.Clamp(avL.z * 5f, -35f, 35f);
                bJig.y += Mathf.Sin(t * 17f) * Mathf.Min(angVel.magnitude, 10f) * dt * 8f;
                legLT = legRT = legRest * 0.5f;
            }
            else
            {
                lastVel = Vector3.zero; accF = Vector3.zero;
                headYawT = preview && mode == DebugPoseMode.None ? MenuLook() : IdleLook(t);
                if (preview)
                {
                    // showroom / lineup rider: idle kicks and a lazy sway so the character feels alive
                    // (a rider holding a push stick stands it upright at the stick side instead: no kicks)
                    if (mode == DebugPoseMode.None && now >= nextDemoKick && !useStick)
                    {
                        nextDemoKick = now + 0.9f;
                        demoLeft = !demoLeft;
                        if (demoLeft) kickL.y += KickImpulse; else kickR.y += KickImpulse;
                        bJig.y += 1.2f;
                    }
                    if (mode == DebugPoseMode.None)
                    {
                        // per-character menu idle (CharacterDefinition.menu*): sway, posture. The old shared ±6 deg sway
                        // dragged every resting hand off its knee / hip / clipboard (menu audit Nov 8)
                        var cd = rig ? rig.characterDef : null;
                        float sway = cd ? cd.menuSwayDeg : 2.5f, per = cd ? Mathf.Max(1f, cd.menuSwayPeriod) : 9f;
                        rollT += Mathf.Sin(t * 2f * Mathf.PI / per) * sway;
                        pitchT += cd ? cd.menuPostureDeg : 0f;
                        hxPitchT += cd ? cd.menuHeadPitchDeg : 0f;
                    }
                }
            }

            // wobble: arms flap out to keep balance; the gamer grabs his headphones
            if (wob > 0.6f) armOutT += (wob - 0.6f) * 60f;
            if (isC07 && wob > 0.7f) armRRaise = 70f;

            // debug poses for captures
            bool forceSteer = false;
            switch (mode)
            {
                case DebugPoseMode.KickL: legLT = legRest + KickHoldDeg; legRT = legRest; break;
                case DebugPoseMode.KickR: legRT = legRest + KickHoldDeg; legLT = legRest; break;
                case DebugPoseMode.SteerLeftFast:
                    rollT = -16f; headYawT = -20f; legYawT = useStick ? -StickLegYawDeg : -8f; forceSteer = true; break;
                case DebugPoseMode.Wobble:
                    wob = 1f; armOutT = 24f;
                    rollT += Mathf.Sin(t * 22f) * 0.6f * 18f;
                    if (isC07) armRRaise = 70f;
                    break;
            }

            // celebrate / sulk
            float celEnv = 0f, celE = 0f; bool celW = false; bool nap = false;
            if (mode == DebugPoseMode.Celebrate) { celEnv = 1f; celE = 0.6f; celW = true; }
            else if (celebrating && !flailing)
            {
                celE = now - celStart;
                if (celE >= CelebrateTime) celebrating = false;
                else
                {
                    celEnv = Mathf.Clamp01(celE / 0.15f) * Mathf.Clamp01((CelebrateTime - celE) / 0.4f);
                    celW = celWon;
                    nap = celWon && isC03 && celE > 1.5f;
                }
            }
            else if (flailing) celebrating = false;
            if (celEnv > 0f)
            {
                float bounce = Mathf.Sin(celE * 12f);
                if (celW)
                {
                    // the salaryman's "heroic nap": cheers, then nods off
                    float n = nap ? Mathf.Clamp01((celE - 1.5f) / 0.5f) : 0f;
                    float up = celEnv * (1f - n);
                    armLPT -= CelebrateArmDeg * up; armRPT -= CelebrateArmDeg * up;
                    armOutT += CelebrateArmOutDeg * up;
                    hxPitchT -= (18f + bounce * 5f) * up;
                    pitchT -= (6f + bounce * 3f) * up;
                    // both knees pop up together (0..-10 deg, in phase): the old opposite bounce put 20 deg between two
                    // knees that touch across the centre blend, and its downward half sank the thighs into the cushion
                    float kneePop = (0.5f * bounce - 0.5f) * 10f * up;
                    legLT += kneePop; legRT += kneePop;
                    hxPitchT += 32f * n * celEnv;
                    pitchT += 8f * n * celEnv;
                }
                else
                {
                    hxPitchT += 25f * celEnv;
                    pitchT += 12f * celEnv;
                    armLPT += 6f * celEnv; armRPT += 6f * celEnv;
                }
            }

            // breathing (menu preview: the character's own rate and depth)
            float breathe = Mathf.Sin(t * 1.7f);
            float breathDeg = 1.2f;
            if (preview && mode == DebugPoseMode.None && rig && rig.characterDef)
            {
                breathe = Mathf.Sin(t * 2f * Mathf.PI * Mathf.Max(4f, rig.characterDef.menuBreathRate) / 60f);
                breathDeg = rig.characterDef.menuBreathDeg;
            }
            pitchT += breathe * breathDeg;

            Spring(ref sPitch, TargetClamp(pitchT, SpinePitchLimitDeg, SpinePitchLimitDeg), 60f, 9f, dt);
            Spring(ref sRoll, TargetClamp(rollT, SpineRollLimitDeg, SpineRollLimitDeg), 70f, 10f, dt);
            // the torso lean actually shown (soft-limited; push impulses can still kick the spring past the limit)
            float spP = SoftLimit(sPitch.x, SpinePitchLimitDeg), spR = SoftLimit(sRoll.x, SpineRollLimitDeg);
            // head follows the torso late and overshoots a little: helmet/hair sway
            float k = 45f * headLag, d = 6.5f * Mathf.Sqrt(headLag);
            Spring(ref hPitch, -spP * 0.45f + breathe * 0.8f, k, d, dt);
            Spring(ref hRoll, spR * 0.55f * headAmount, k, d, dt);
            Spring(ref hYaw, headYawT, 30f, 8f, dt);
            Spring(ref hxPitch, hxPitchT, 70f, 7f, dt);
            Spring(ref hxRoll, hxRollT, 70f, 7f, dt);
            Spring(ref bJig, 0f, 140f, 7f, dt);

            // crown (helmet / hair): slow, underdamped, swings past the head into the turn and settles. It no longer
            // bends inside the head (that sheared faces); CrownToHead of it is added to the rigid head below.
            // crownAmp is a gain INTO the clamp: +-22 roll / +-14 pitch
            float crownRollT = spR * 0.9f + yawRate * speed * 2.5f;
            if (forceSteer) crownRollT = -22f;
            float crownPitchT = -accZ * 1.5f;
            float ck = 22f * headLag;
            Spring(ref cPitch, Mathf.Clamp(crownPitchT * crownAmp, -14f, 14f), ck, 4f, dt);
            Spring(ref cRoll, Mathf.Clamp(crownRollT * crownAmp, -22f, 22f), ck, 4f, dt);

            // legs and arms
            Spring(ref kickL, legLT, 140f, 13f, dt);
            Spring(ref kickR, legRT, 140f, 13f, dt);
            Spring(ref legYaw, legYawT, 60f, 10f, dt);
            // arm targets clamped near the limits (pitch: - = raise; roll: right arm + = out, left arm - = out)
            Spring(ref armLP, TargetClamp(armLPT, ArmRaiseLimitDeg, ArmBackLimitDeg), 90f, 11f, dt);
            Spring(ref armRP, TargetClamp(armRPT - armRRaise, ArmRaiseLimitDeg, ArmBackLimitDeg), 90f, 11f, dt);
            Spring(ref armLR, TargetClamp(-armOutT, ArmOutLimitDeg, ArmInLimitDeg), 90f, 11f, dt);
            Spring(ref armRR, TargetClamp(armOutT + (armRRaise > 0f ? 15f : 0f), ArmInLimitDeg, ArmOutLimitDeg), 90f, 11f, dt);

            flailW = Mathf.MoveTowards(flailW, flailAmt, dt * 5f);
            float legOsc = Mathf.Sin(t * 11f) * FlailLegDeg * flailW;
            float armOsc = Mathf.Sin(t * 9f + 1.3f) * FlailArmDeg * flailW;
            float armSpread = FlailSpreadDeg * (1f + 0.7f * Mathf.Sin(t * 13f)) * flailW;
            float flap = wob > 0.6f ? Mathf.Sin(t * 44f) * (wob - 0.6f) * 24f : 0f; // ~7 Hz balance flap

            spine.localRotation = spineRest * Quaternion.Euler(spP, 0f, -spR);
            // head counter-rotates part of the torso tilt, then lags/overshoots on top. The head (face, hair, helmet)
            // is one rigid piece, so the crown's lagging sway is added to the whole head instead of bending inside it.
            float hp = hPitch.x * headAmount + hxPitch.x + cPitch.x * CrownToHead;
            float hr = hRoll.x - spR * 0.35f + hxRoll.x + cRoll.x * CrownToHead;
            float hy = hYaw.x * 0.8f;
            hp = SoftLimit(hp, HeadPitchLimitDeg);
            hy = SoftLimit(hy, HeadYawLimitDeg);
            hr = SoftLimit(hr, HeadRollLimitDeg);
            head.localRotation = headRest * Quaternion.Euler(hp, hy, -hr);
            crown.localRotation = crownRest; // carries no vertices any more (kept for the fixed bone layout)
            float thL = SoftLimit(kickL.x + legOsc, LegPitchLimitDeg);
            float thR = SoftLimit(kickR.x - legOsc, LegPitchLimitDeg);
            legL.localRotation = legLRest * Quaternion.Euler(thL, legYaw.x, 0f);
            legR.localRotation = legRRest * Quaternion.Euler(thR, legYaw.x, 0f);
            // floor contact: the hip-pivot swing would push the foot down into the floor. Kicking riders lift the leg
            // bone by the penetration (the foot slides back along the floor, the knee rises a little: a push); stick
            // riders counter-rotate the leg instead (see StickFloorCounterRotate)
            if (flailing)
            {
                legL.localPosition = legLRestPos;
                legR.localPosition = legRRestPos;
            }
            else
            {
                // the seat's own pitch (swivel dip, SeatAnimator lunge) rotates the whole rider, feet included
                float seatPitch = 0f;
                if (FloorPenFollowsSeatPitch && rig)
                {
                    if (rig.swivel) seatPitch += Mathf.DeltaAngle(0f, rig.swivel.localEulerAngles.x);
                    if (transform.parent == rig.seat) seatPitch += Mathf.DeltaAngle(0f, transform.localEulerAngles.x);
                }
                // the debug kick poses keep the lift even with the stick shown: OCCInspection / Lineup.ShowPoses capture
                // them to test the kick, which the counter-rotation would cancel for feet that already touch the floor
                bool debugKick = mode == DebugPoseMode.KickL || mode == DebugPoseMode.KickR;
                if (useStick && StickFloorCounterRotate && !debugKick)
                {
                    // stick rider: rotate the leg back about the hip until the foot just touches (foot planted, hip end
                    // and the leg/pelvis blend still) instead of lifting the whole bone on every push lunge
                    float cL = FloorCounterRot(geoL, thL + seatPitch), cR = FloorCounterRot(geoR, thR + seatPitch);
                    if (cL != 0f) legL.localRotation = legLRest * Quaternion.Euler(thL - cL, legYaw.x, 0f);
                    if (cR != 0f) legR.localRotation = legRRest * Quaternion.Euler(thR - cR, legYaw.x, 0f);
                    legL.localPosition = legLRestPos;
                    legR.localPosition = legRRestPos;
                }
                else
                {
                    // joust / kicking rider: the lift IS the kick's foot sliding back along the floor
                    legL.localPosition = legLRestPos + Vector3.up * FloorPen(geoL, thL + seatPitch);
                    legR.localPosition = legRRestPos + Vector3.up * FloorPen(geoR, thR + seatPitch);
                }
            }
            // arms: the springs, flail and balance flap first, soft-limited (pitch: - = raise, + = back; "out" = hand
            // away from the body on either side, so the left arm's bone roll is -out)
            float raiseLim = Mathf.Max(0f, ArmRaiseLimitDeg), backLim = Mathf.Max(0f, ArmBackLimitDeg);
            float outLim = Mathf.Max(0f, ArmOutLimitDeg), inLim = Mathf.Max(0f, ArmInLimitDeg);
            float pL = SoftLimit(armLP.x + armOsc, raiseLim, backLim);
            float pR = SoftLimit(armRP.x - armOsc, raiseLim, backLim);
            float oL = SoftLimit(-armLR.x + armSpread + flap, inLim, outLim);
            float oR = SoftLimit(armRR.x + armSpread + flap, inLim, outLim);
            // then the push stick stroke / lance hold on the stick arm (already eased by PushStick, so added after the
            // springs), hard-clamped into the room left, and published so PushStick's solver knows what was applied.
            // The joust lance hides the stick (Shown false) but PushStick still drives the arm (LanceInHand).
            if (stick && (stick.Shown || stick.LanceInHand) && !flailing)
            {
                float pBase = stickRightArm ? pR : pL, oBase = stickRightArm ? oR : oL;
                float sp = Mathf.Clamp(stickArmPitch, -raiseLim - pBase, backLim - pBase);
                float sr = Mathf.Clamp(stickArmRoll, -inLim - oBase, outLim - oBase);
                if (stickRightArm) { pR += sp; oR += sr; } else { pL += sp; oL += sr; }
                AppliedStickArmPitch = sp;
                AppliedStickArmRoll = sr;
                StickPosedFrame = Time.frameCount;
            }
            // long-lever hands (see HandLeverRef) are aimed back at their modelled spot in the pelvis frame before the
            // arm pose: the torso sway then no longer carries them (and the knees their skin is welded to) along
            Quaternion aimL = flailing ? Quaternion.identity : HandAim(false);
            Quaternion aimR = flailing ? Quaternion.identity : HandAim(true);
            armL.localRotation = aimL * armLRest * Quaternion.Euler(pL, 0f, -oL);
            armR.localRotation = aimR * armRRest * Quaternion.Euler(pR, 0f, oR);

            float j = Mathf.Clamp(bJig.x, -0.4f, 0.4f) * 0.06f;
            belly.localScale = bellyRestScale * (1f + j) + new Vector3(0, -j, 0) * 0.5f;
            belly.localPosition = bellyRestPos + new Vector3(0, j * 0.05f, j * 0.08f);

            if (squashing)
            {
                Spring(ref squash, 0f, 260f, 14f, dt);
                float s = squash.x;
                pelvis.localScale = new Vector3(pelvisRestScale.x * (1f - s * 0.5f), pelvisRestScale.y * (1f + s), pelvisRestScale.z * (1f - s * 0.5f));
                if (now - squashStart > 0.3f && Mathf.Abs(squash.x) < 0.002f && Mathf.Abs(squash.y) < 0.03f)
                {
                    squashing = false;
                    squash = Vector2.zero;
                    pelvis.localScale = pelvisRestScale; // exact rest scale
                }
                // the plop squashes the seat (hips/thighs) only: a non-uniform scale on the pelvis would otherwise
                // reach the spine, arms and head and shear the rigid head as the spine rolls
                CancelPelvisScale();
            }
        }

        /// <summary>Gives the spine the inverse of the pelvis scale, so pelvis squash/squeeze stays in the hips and
        /// thighs and never shears the torso, arms or head (exact at rest, within a few % at the spine's lean angles).</summary>
        void CancelPelvisScale()
        {
            if (!pelvis || !spine) return;
            var ps = pelvis.localScale;
            spine.localScale = new Vector3(1f / Mathf.Max(0.01f, ps.x), 1f / Mathf.Max(0.01f, ps.y), 1f / Mathf.Max(0.01f, ps.z));
        }

        System.Random menuRng;

        /// <summary>Menu preview glance: the character's own range, rhythm and how often it looks back to the front
        /// (CharacterDefinition.menuLook*). Deterministic per character (seeded by its id), so a preview behaves the same
        /// every time it is shown.</summary>
        float MenuLook()
        {
            var cd = rig ? rig.characterDef : null;
            if (menuRng == null) menuRng = new System.Random(cd ? cd.id.GetHashCode() : 7);
            if (Time.time > nextLook)
            {
                Vector2 iv = cd ? cd.menuLookInterval : new Vector2(2.2f, 5f);
                float range = cd ? cd.menuLookDeg : 18f, centre = cd ? cd.menuLookCentre : 0.4f;
                nextLook = Time.time + Mathf.Lerp(iv.x, Mathf.Max(iv.x, iv.y), (float)menuRng.NextDouble());
                lookTarget = menuRng.NextDouble() < centre ? 0f : Mathf.Lerp(-range, range, (float)menuRng.NextDouble());
            }
            return lookTarget;
        }

        float IdleLook(float t)
        {
            if (Time.time > nextLook)
            {
                nextLook = Time.time + Random.Range(1.8f, 4.5f);
                lookTarget = Random.value < 0.4f ? 0f : Random.Range(-30f, 30f);
            }
            return lookTarget + Mathf.Sin(t * 0.6f) * 3f;
        }
    }
}
