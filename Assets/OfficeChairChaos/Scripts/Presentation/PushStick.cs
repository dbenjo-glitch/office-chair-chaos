using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// The rider's push pole: the visible effort behind every push. The pole is held in the dominant hand, and on
    /// every accepted push (ChairMotor.PushAccepted, fired from FixedUpdate in the same step as the push impulse) its
    /// tip is planted on a world floor point beside the knee and stays there like a punt or gondola pole while the chair
    /// rolls past it (the stick slides through the fist and changes angle), then lets go, is lifted and swung forward
    /// so it is back on the plant line, ready, when the next paced impulse fires (held just off the floor while the
    /// chair coasts, so it never skids along with the chair).
    /// Between pushes it stands at the stick side like a resting gondolier's pole, grip in the stick hand.
    ///
    /// The stick comes to the hand, not the hand to the stick (Nov 8 repair). The grip point is the measured palm
    /// (CharacterRig.HandWorld), at most GripSlack outward from it, in rest and stroke alike. Only the shaft's shape
    /// is solved: the chair is measured once per chair/wheel combination into lateral width grids (height x depth
    /// cells from its mesh vertices; the swivelling upper chair in the swivel's space, base and wheels in the root's
    /// space), the rider into three grids in the pelvis, spine and head bones' own spaces (from the skinned mesh's
    /// bind pose, so the armrest squeeze, the torso lurch and any rider scale are followed exactly; only the hand
    /// and the forearm next to the palm are left out). Every frame the shaft is sampled from tip to top (the part
    /// within GripBand of the grip is in the fist and not checked) and kept RestClearance outside both:
    ///  * rest: the forward lean and sideways tilt of the pole are searched (every SearchEvery frames, smoothed) for
    ///    the shape that leaves the least clearance violation with the grip in the hand;
    ///  * stroke: the plant line is chosen out far enough that the shaft from the hand clears the chair and the body
    ///    over the whole pinned range; a pinned tip never moves (the pin lets go instead), the lifted tip is pushed out
    ///    wherever the shaft from the hand would cut the chair or the body.
    /// What a shape still cannot clear is closed by a small arm-roll trim (SolveArmRoll), clamped to CharacterRig's
    /// own arm roll limits so the arm keeps its modelled shape; anything left is logged ("clip") for the lead.
    /// While the rider is thrown the stick stays in the hand and tumbles along.
    ///
    /// Joust: JoustMatch parents a "Lance" holder (with the LanceTip hit volume) to the rig root. The push stick is
    /// then hidden and this component puts the lance visual ("LanceVisual") in the rider's right hand every frame,
    /// pointing from the hand at the hit volume (so what you see hit is what scores; the aim may move up to
    /// LanceAimSlack inside the 0.4 m hit sphere to keep the lance off the rider and the chair). The arm is not
    /// driven for the lance. The hit volume itself never moves (gameplay unchanged).
    ///
    /// Stick per character (CharacterDefinition.stickId, empty = DefaultStickFor): C04 pointer (black rod with a
    /// pointing glove), C05 lance (Models/lance), C02 extendable reacher-grabber (held at the trigger, the shaft
    /// telescopes so the claw stays planted, and the claw pinches during the drive), everyone
    /// else a broom-handle pole. Models come from ContentRegistry prop entries (stick_pointer, stick_grabber,
    /// stick_broom, lance); a missing model falls back to a procedural primitive stick of the same kind.
    /// Pusher skins (via NextPusher): riders without a designated stick may swap the broom handle for one of the
    /// side-lying poles in Baked (rowing paddle, pool noodle, leaf blower), all gripped and stroked as a broom. The
    /// player's choice is SaveData.pusher (loadout PUSHER row); bots get a random skin (BotsWearSkins).
    ///
    /// Presentation only: nothing here touches physics. The stick has no colliders (removed with DestroyImmediate at
    /// build time); floor raycasts ignore the Chair and Ragdoll layers.
    /// Ordering: runs after CharacterRig and SeatAnimator (execution order 100), so the hand it grips is already posed
    /// this frame. The arm angles it writes into CharacterRig are applied on the next frame (one frame lag), which the
    /// arm-roll solve accounts for. Paused (timeScale 0) frames are skipped entirely, like CharacterRig does.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PushStick : MonoBehaviour
    {
        public enum Kind { Broom, Pointer, Grabber, Lance }

        public ChairRig rig;
        public Kind kind;
        public string stickId;
        public bool rightHanded = true;
        /// <summary>Visual length, floor tip to top (m).</summary>
        public float length = 1.42f;

        /// <summary>False while something else is in the hands (a joust lance: JoustMatch adds a "Lance" child to the
        /// rig root). CharacterRig then goes back to the foot-kick animation.</summary>
        public bool Shown { get; private set; } = true;

        /// <summary>True while the joust lance is held. PushStick does not drive the arm then (CharacterRig ignores
        /// the stick angles while the stick is hidden): the lance is placed in the hand wherever the arm is.</summary>
        public bool LanceInHand => !Shown && lanceVis;

        /// <summary>Debug (preview riders only): when >= 0, hold the stroke pose at this phase (0..1, drive ends at 0.55).</summary>
        [System.NonSerialized] public float debugPhase = -1f;
        /// <summary>Debug (preview riders only): stroke continuously, as if push were held.</summary>
        [System.NonSerialized] public bool debugCycle;

        /// <summary>Validation probe: true on frames where the stroke's tip is pinned to its world floor point (the
        /// drive). False while resting, recovering, thrown or jousting.</summary>
        public bool TipPinned => pinned;
#if UNITY_EDITOR
        /// <summary>Editor-only probe aid: why the last pin let go (reasons, then the numbers), and how many pins have
        /// let go since spawn.</summary>
        public string PinRelease { get; private set; } = "";
        public int PinReleases { get; private set; }
#endif
        /// <summary>Validation probe: the stroke phase s used this frame (0..DriveEnd drive, ..1 recovery, above 1
        /// ready / idle; -1 before the first posed frame and on thrown or jousting frames).</summary>
        public float StrokePhase { get; private set; } = -1f;
        /// <summary>Validation probe: the stick tip's world point (the visual's origin is the tip).</summary>
        public Vector3 TipWorld => visual ? visual.position : transform.position;
        /// <summary>Validation probe: floor height (world y) under the tip, by the same raycast the stroke uses
        /// (computed on demand, one raycast per read; gameplay never reads it).</summary>
        public float TipFloorY
        {
            get
            {
                Vector3 tp = TipWorld;
                Vector3 o = rig ? rig.transform.position : tp;
                float hy = rig && rig.characterVisual ? Hand(rightHanded).y : o.y + 0.7f;
                return FloorY(tp, o, hy);
            }
        }

        // ---- tuning (degrees / metres / seconds)
        const float DriveEnd = 0.55f;    // phase where the drive ends and the lift-and-recover starts
        const float ArmReach = -18f;     // stick arm pitch at the plant (reaching forward)
        const float ArmPull = 28f;       // stick arm pitch at the end of the drive (pulled back)
        /// <summary>Degrees kept free inside CharacterRig's live arm limits when the stroke's arm pitch range
        /// (ArmReach..ArmPull) is fitted into them (ArmRaiseLimitDeg 15 / ArmBackLimitDeg 20 by default, both
        /// tighter than -18..28): the stroke is scaled into the limits instead of the rig's hard clamp flattening its
        /// ends into a dead spot. The stick follows the hand either way.</summary>
        public static float StrokeLimitMargin = 3f;
        /// <summary>Scale of the stroke's arm pitch swing (ArmReach..ArmPull after the limit fit). The pinned tip and
        /// the stick sliding through the fist carry the visible push now, so the arm only follows the tip about half as
        /// far: every degree of arm pitch stretches the knee the hand is welded to (CharacterRig, ~0.2-0.35 cm/deg).</summary>
        public static float StrokeArmScale = DefStrokeArmScale;
        /// <summary>Fraction of the outward arm-roll trim limit allowed while the tip is pinned: the pinned stick
        /// changes its own angle instead, and a big outward roll tears the stick-side knee.</summary>
        public static float StrokePinRollScale = DefStrokePinRollScale;
        /// <summary>Push stroke only: the tip's lateral answers for the shaft from the floor up to this fraction of the
        /// way to the grip. Above it the shaft runs past the knee the hand rests on (every rider's palm is welded to a
        /// knee), where moving the tip barely moves the shaft: solving those samples by the tip divided by (1 - u)
        /// threw the planted tip 2-5 m out of reach, so the stick hung in the air. The grip offset and arm-roll trim
        /// (GripNeed) clear that part instead. 1 = the old behaviour.</summary>
        public static float StrokeLeverU = DefStrokeLeverU;
        /// <summary>Push stroke only: chair parts (armrests, seat edge) still push the tip out up to this fraction of the
        /// shaft (>= StrokeLeverU; the rider's own knee stops counting at StrokeLeverU). Higher = less armrest clipping
        /// but more strokes whose floor point ends out of reach (no plant).</summary>
        public static float StrokeChairLeverU = DefStrokeChairLeverU;
        /// <summary>A stick whose longest hold cannot reach the floor beside this rider on this chair (The Agent's hand
        /// held up at his clipboard, the knight's lance gripped below its guard, tall riders on the bar stool) is made
        /// longer, once, when the rig first measures the finished chair - only as much as the planted stroke needs, at
        /// most this factor. 1 = never.</summary>
        public static float MaxReachStretch = DefMaxReachStretch;
        const float DefMaxReachStretch = 1.5f;
        const float DefStrokeChairLeverU = 0.65f; // swept 0.6-0.8 on all 28 combos: best stick.body, 7 small armrest clips, 20/28 rigs plant
        const float DefStrokeArmScale = 0.5f, DefStrokePinRollScale = 0.5f, DefStrokeLeverU = 0.6f;
        static float ArmReachEff => -Mathf.Min(-ArmReach, Mathf.Max(0f, CharacterRig.ArmRaiseLimitDeg - StrokeLimitMargin));
        static float ArmPullEff => Mathf.Min(ArmPull, Mathf.Max(0f, CharacterRig.ArmBackLimitDeg - StrokeLimitMargin));
        const float ZFront = 0.02f;      // chair-local z of the fallback plant (beside the hip)
        const float ZBack = -0.6f;       // chair-local z behind the backrest: the preview's emulated drive end, the plant's back limit
        // ground-planted stroke (Nov 8, "the stick needs to push off the ground"): the tip is pinned to a world floor
        // point for the drive and the chair rolls past it; the stick slides through the fist and changes angle
        const float ZPlantFwd = 0.10f;   // preferred chair-local z of the plant (beside the knee: ~0.85 m pinned travel)
        const float ForwardPlantMin = 0.15f; // a hand at least this far ahead of the scanned plant may plant forward, under it
        const float ForwardPlantSpan = 0.25f; // forward plant: clearance scanned at hand z +- this; planted at most this far ahead
        const float PinTopSlack = 0.08f; // a planted stick may lean its top this far past the shoulder/face clearance band before letting go (a high hand: The Agent's clipboard hand let go after ~0.05 s)
        const float ZPinBack = -0.75f;   // the pin lets go once the plant falls this far behind (chair-local z)
        const float PinLatSlack = 0.15f; // ...or drifts this far sideways off the stroke line (swivel yaw, push yaw kick)
        const float PinReachPad = 0.02f; // ...or the hand-to-tip distance comes within this of the longest hold
        const float PinClearSlack = 0.03f; // ...or the shaft would need more than this extra outward to clear
        const float PinHoldPad = 0.03f;  // the plant is never closer to the hand than the shortest hold plus this
        const int PlantScanN = 5;        // clearance samples over the whole pinned range at the plant
        const float LiftMax = 0.18f;     // tip height at the top of the recovery arc (casters are cleared laterally)
        const float ReadyLift = 0.05f;   // ready tip height while the chair coasts (no skid along the floor)
        const float ReadyLiftSpeed = 0.3f; // chair speed (m/s) above which the ready tip is held off the floor
        const float ReadyLiftRate = 0.6f;  // how fast (m/s) the ready lift moves to its target (no pop)
        const float RollCapInRate = 6f, RollCapOutRate = 3f; // roll-limit factor ease (1/s): onto the pin cap fast, off slow
        const float IdleHold = 0.45f;    // how long the stick stays "ready" after the last push before resting
        const float PinchMax = 0.24f;    // grabber claw squeeze (fraction of its width)
        // grabber telescope: the hand stays on the trigger handle and the shaft extends or retracts so the claw stays
        // planted. Range (m) relative to the nominal length; the hand-to-tip distance a seated stroke needs runs from
        // about 0.7 m at the plant to about 1.05 m at the end of the drive.
        const float GrabberGripF = 0.87f; // trigger handle, fraction of the nominal length from the tip
        const float ExtMin = -0.13f, ExtMax = 0.3f;
        const float ClawCutF = 0.26f, HandleCutF = 0.53f; // grabber mesh bands (fraction of height): claw | shaft | handle
        const int SearchEvery = 6;        // rest shape / lance aim search runs every N frames (the result is smoothed)
        const float TopFacePad = 0.25f;   // extra depth band (m) for the soft "in front of the face" check above the grip
        const int NLean = 4, NTilt = 5;   // rest search grid (plus the preferred lean and tilt)

        // ---- play-mode tweakable tuning (reset each play session in ResetStatics)
        /// <summary>Rest: preferred forward lean of the pole from vertical (degrees, + = tip back / top forward,
        /// - = tip forward of the hand).</summary>
        public static float RestLeanDeg = DefRestLeanDeg;
        /// <summary>Rest: range of leans the shape search may use (degrees).</summary>
        public static float RestLeanMinDeg = DefRestLeanMinDeg, RestLeanMaxDeg = DefRestLeanMaxDeg;
        /// <summary>Rest: preferred sideways tilt (degrees, + = tip out wide on the floor and top leaning in toward the
        /// body, - = top splayed out).</summary>
        public static float RestTiltDeg = DefRestTiltDeg;
        /// <summary>Rest: range of sideways tilts the shape search may use (degrees).</summary>
        public static float RestTiltMinDeg = DefRestTiltMinDeg, RestTiltMaxDeg = DefRestTiltMaxDeg;
        /// <summary>Rest search costs (metres of clearance equivalent): per degree of tilt / lean away from the
        /// preferred one, per metre the hand would have to move out, per metre of clearance still violated after
        /// GripSlack and the arm-roll trim, per metre the pole top passes in front of the face/chest band, per metre
        /// the tip hangs above the floor.</summary>
        public static float RestTiltCost = DefRestTiltCost, RestLeanCost = DefRestLeanCost, RestReachCost = DefRestReachCost,
            RestClipCost = DefRestClipCost, RestFrontCost = DefRestFrontCost, RestHangCost = DefRestHangCost;
        /// <summary>Rest and stroke: gap (m) between the stick surface and the measured chair / rider surfaces.</summary>
        public static float RestClearance = DefRestClearance;
        /// <summary>Rest: tip height above the floor (m).</summary>
        public static float RestTipLift = DefRestTipLift;
        /// <summary>Rest: lowest hold on poles, as a fraction of the stick length from the tip (grabber: its telescope).</summary>
        public static float RestGripMinF = DefRestGripMinF;
        /// <summary>Stick arm pitch at rest (degrees, negative = hand forward and up a little).</summary>
        public static float RestArmPitch = DefRestArmPitch;
        /// <summary>Most outward arm roll the clearance trim may ask for (degrees). The roll is also always kept inside
        /// CharacterRig.ArmOutLimitDeg / ArmInLimitDeg (the rig's anti-stretch limits), read live.</summary>
        public static float RestArmRollMax = DefRestArmRollMax;
        /// <summary>How far (m) the stick's centre line may sit outward of the palm centre (inside the fist) to clear.</summary>
        public static float GripSlack = DefGripSlack;
        /// <summary>Push stroke only: how far (m) the stick may sit outward of the palm centre. The planted stroke passes
        /// the knee the palm rests on; held at the side of the fist the shaft clears it (preview stick.body at stroke
        /// 0.40: 28 -> 17 of 28 FAIL with 0.08 vs 0.04). The rest pose keeps GripSlack (a stick 8 cm off the palm at
        /// rest reads as not held).</summary>
        public static float StrokeGripSlack = DefStrokeGripSlack;
        const float DefStrokeGripSlack = 0.08f;
        /// <summary>Shaft within this distance (m) of the grip is in the fist and not clearance-checked (matches
        /// OCCValidation.HandExclude).</summary>
        public static float GripBand = DefGripBand;
        /// <summary>How quickly the arm roll follows the solved angle (1/s).</summary>
        public static float ArmRollResponse = DefArmRollResponse;
        /// <summary>How quickly the clearance line follows (1/s; moving out is 2.5x faster than moving in).</summary>
        public static float LineResponse = DefLineResponse;
        /// <summary>How quickly the rest lean/tilt and the lance aim offset follow the searched shape (1/s).</summary>
        public static float ShapeResponse = DefShapeResponse;
        /// <summary>Seconds over which the stick (re-seat) or the lance (thrown / re-seated) blends into its new pose.</summary>
        public static float ReseatBlend = DefReseatBlend;
        /// <summary>Joust: range of the grip's distance from the lance butt (m). The hand slides along the lance so the
        /// visible tip lands on the aim point.</summary>
        public static float LanceGripMinFromButt = DefLanceGripMinFromButt, LanceGripMaxFromButt = DefLanceGripMaxFromButt;
        /// <summary>Joust: lance half-thickness used for its clearance from the rider and chair (m).</summary>
        public static float LanceRadius = DefLanceRadius;
        /// <summary>Joust: how far (m) the visible aim may move off the LanceTip centre (outward / up) to keep the
        /// lance clear. Keep it below the 0.4 m hit sphere radius so what you see hit is what scores.</summary>
        public static float LanceAimSlack = DefLanceAimSlack;
        /// <summary>Joust: how far ahead of the grip (m) the lance is clearance-checked.</summary>
        public static float LanceReach = DefLanceReach;
        /// <summary>Rider grids: vertices within this distance (m) of a palm are left out (the hand itself), and
        /// arm-weighted vertices within RiderArmExclude (the forearm next to the grip).</summary>
        public static float RiderHandExclude = DefRiderHandExclude, RiderArmExclude = DefRiderArmExclude;
        /// <summary>One "[OCC stick]" / "[OCC lance]" line per stick about a second after spawn. Default: debug builds
        /// and the editor only.</summary>
        public static bool LogStick;
        const float DefRestLeanDeg = 12f, DefRestLeanMinDeg = -25f, DefRestLeanMaxDeg = 42f;
        const float DefRestTiltDeg = 6f, DefRestTiltMinDeg = -35f, DefRestTiltMaxDeg = 35f; // lead Nov 8: -35 lets the top splay out past the face
        const float DefRestTiltCost = 0.004f, DefRestLeanCost = 0.002f, DefRestReachCost = 1f, DefRestClipCost = 20f;
        const float DefRestFrontCost = 20f, DefRestHangCost = 2f; // lead Nov 8: 0.5 left broom heads / the lance bulb in front of faces (C01, C05)
        const float DefRestClearance = 0.04f, DefRestTipLift = 0.03f, DefRestGripMinF = 0.4f, DefRestArmPitch = -8f;
        const float DefRestArmRollMax = 22f, DefGripSlack = 0.04f, DefGripBand = 0.14f;
        const float DefArmRollResponse = 14f, DefLineResponse = 12f, DefShapeResponse = 6f, DefReseatBlend = 0.3f;
        const float DefLanceGripMinFromButt = 0.1f, DefLanceGripMaxFromButt = 0.6f, DefLanceRadius = 0.09f;
        const float DefLanceAimSlack = 0.3f, DefLanceReach = 1.2f;
        const float DefRiderHandExclude = 0.08f, DefRiderArmExclude = 0.2f;

        /// <summary>Menu preview: hold the stick arm still (no rest pitch, no roll trim) and fit the stick to the hand.</summary>
        public static bool MenuArmStill = true;
        /// <summary>Menu preview: how far (m) the resting stick may sit outward of the palm centre: the hand rests on a
        /// knee or hip, so the stick props against the outside of that leg beside the hand (see MenuRestClearance).
        /// Gameplay keeps GripSlack: its arm roll trim moves the hand out instead.</summary>
        public static float MenuGripSlack = 0.3f;
        /// <summary>Menu preview: a resting stick only changes to another rest shape when it is better by this much (search
        /// cost units; gameplay uses 0.005).</summary>
        public static float MenuShapeHysteresis = 0.25f;
        /// <summary>Menu preview: seconds after spawn during which the resting stick still searches its shape; then it is
        /// frozen (shape and grip offset) and rides with the planted hand.</summary>
        public static float MenuShapeSettle = 1.5f;
        float menuGripOff;
        /// <summary>Menu preview: clear gap (m) the resting stick keeps from the rider and chair. The menu's stick hands
        /// rest ON a knee or hip the mesh welds them to, so a shaft through the palm runs into that leg or under the
        /// elbow; the stick instead leans against the outside of the leg (propped, touching), its top beside the hand.
        /// Gameplay keeps RestClearance (its arm roll trim moves the hand out instead).</summary>
        public static float MenuRestClearance = 0.015f;
        bool MenuStill => MenuArmStill && rig && !rig.motor && debugPhase < 0f;
        /// <summary>Menu preview: solve the resting stick once against the real 3D rider skin and chair (MenuPropSolve)
        /// instead of the lateral clearance search. Off = the gameplay search with MenuGripSlack (debug A/B).</summary>
        public static bool MenuProp3D = true;
        bool menuSolved, menuProp;       // MenuPropSolve ran / found a shape (the rest shape is then frozen)
        float menuPropInside;            // diagnostics: rider + chair samples inside the chosen shape (0 = clear)
        /// <summary>Diagnostics: the menu prop solve found a shape, and how many samples were left inside it.</summary>
        public bool MenuPropActive => menuProp;
        public float MenuPropInside => menuPropInside;

        /// <summary>The rest pose's allowed grip offset: MenuGripSlack on a still menu preview, else GripSlack.</summary>
        float RestSlack => MenuArmStill && rig && !rig.motor && debugPhase < 0f ? MenuGripSlack : GripSlack;

        /// <summary>Per-rider extra outward offset of the stick line (m). Optional per-asset override; 0 = measured only.</summary>
        [System.NonSerialized] public float restOutsetExtra;

        Transform visual;                // tip at local origin, shaft along +Y; child of the character root
        Transform claw;                  // grabber: split claw mesh (scaled to pinch)
        Transform jawL, jawR;            // grabber: procedural jaws (rotated to pinch)
        Transform extShaft, extHandle;   // grabber: telescoping shaft (scaled along +Y) and the handle riding on top
        Vector3 handleBase, handleStep;  // handle local position at rest, and its offset per unit of extra shaft scale
        float shaftLen;                  // grabber: telescoping shaft length at rest (vis metres)
        bool canExtend;
        float extMax = ExtMax;           // grabber: longest telescope on this rig (FitReach may raise it past ExtMax)
        float ext;                       // current extension (m, negative = retracted)
        CharacterRig crig;
        float gripMin, gripMax;          // Spec hold band (m from the tip); read only through HoldRange (one range for all)
        float strokeDur = 0.42f;

        // stroke state
        float w;                          // 0 = resting at the side, 1 = stroking
        float strokeStart = -10f, engagedUntil = -10f;
        bool needPlant, hasPlant;
        Vector3 plantWorld;               // this stroke's tip point on the floor (world; the preview emulates a roll)
        bool pinned;                      // this frame: the tip is held exactly at plantWorld (the drive)
        bool pinDone;                     // this stroke's pin has let go: recovery runs from the release point
        bool tipFull;                     // this stroke pinned: tip and grip are the stroke's own until s = 1 (no
                                          // rest blend, so a release before w reaches 1 cannot pop the tip)
        float rollCapF = 1f;              // smoothed outward arm-roll limit factor (StrokePinRollScale while pinned)
        bool reachLogged;                 // the "floor out of reach" line was printed for this stick
        float plantZ;                     // chair-local z of this stroke's plant (and where recovery returns to)
        float relS = DriveEnd, relZ, relX, relPitch; // phase, chair-local z / lateral and arm pitch at the release
        float readyLift;                  // smoothed ready-pose tip lift (off the floor while coasting)
        float lastS = -1f;                // previous frame's phase (a phase that runs backwards re-plants)
        float strokeX;                    // lateral distance (m, along the stick side) of this stroke's plant
        float tipMinSm;                   // smoothed lowest clear tip lateral during the stroke
        float strokeLineSm;               // smoothed grip lateral the stroke shaft needs (roll target)
        float pinch;

        // placement
        float placedHold;                 // tip-to-grip distance of the last placement (m)
        float reseatT = 10f;              // time since the rider was re-seated (blends the stick axis)
        Vector3 reseatAxis = Vector3.up;

        // thrown-rider hold
        bool wasFlying;
        Vector3 flyPos; Quaternion flyRot;

        // joust detection and lance hold
        Transform joustLance, lanceVis, lanceButt, lanceTipT, lanceTipMark;
        int lastChildCount = -1;
        bool lanceInit, lanceWasSeated;
        Vector2 aimOffT, aimOffSm;        // searched / smoothed aim offset (outward, up) from the LanceTip centre
        float lanceBlendT = 10f;
        Vector3 lanceFromPos; Quaternion lanceFromRot = Quaternion.identity;
        float lanceBack, lanceMiss, lanceDist; // diagnostics

        // lazy event binding (Attach runs before the factory assigns rig.motor / rig.occupant)
        bool bound;
        ChairMotor boundMotor;
        Occupant boundOcc;

        // rest pose state
        bool restInit;
        bool reachFitted;          // FitReach ran (once per stick)
        float reachScale = 1f;     // FitReach's length factor (visual scale and clearance radius follow it)
        int reachGrows;            // times a real out-of-reach plant lengthened the stick (at most 2)
        float zReadySm;            // the ready / recovery target z, eased (ReadyZRate) between plantZ and the knee-side rest
        const float ReadyZRate = 1.8f;
        float xTipSm; bool xTipLive; // eased lateral of the unpinned stroke tip (breaks a grip-offset / clearance 2-frame loop)
        const float TipLatResponse = 12f;
        float ownK = 1f;           // blend of a pinned stroke's own tip over the rest pose (eases the first push from rest in)
        const float OwnBlendRate = 8f;
        /// <summary>How much FitReach lengthened this stick (1 = original length).</summary>
        public float ReachScale => reachScale;
        float leanT, tiltT, leanSm, tiltSm; // searched and smoothed rest shape (degrees)
        float restLineSm;                 // smoothed grip lateral the rest shaft needs (roll target)
        float restDz, restT;              // last rest shape: tip behind / out from the grip (m)
        float restResidual, restGripOff, restFront; // diagnostics
        int searchSlot;

        // arm roll trim
        float armRoll;                    // solved roll of the stick arm (degrees, + = out)
        bool rollWorks = true;            // false when the hand point does not follow the arm (placeholder hand)
        float lastBoneRoll = float.NaN;    // total roll the rig applied last frame (out-positive degrees)
        Vector3 lastHandLocal;
        float rollStuckDeg;               // degrees the bone turned without the palm following
        float rollRoom;                   // how much further out (m) the hand could still roll within the limits

        // measurements
        int attachFrame = -1;
        float attachTime;
        bool logged;
        int epoch = -1;
        ChairGrids chairGrids;
        bool riderDone;
        RiderGrids riderGrids;            // body width grids in the pelvis / spine / head bone spaces
        readonly Transform[] riderBones = new Transform[NGroups];
        bool riderBoxOk;
        Bounds riderBox;                  // fallback for riders without a usable skinned mesh: renderer bounds, root space

        // frame (chair frame on the floor plane, follows the seat swivel) for the current computation
        Vector3 fo, ff, frs;              // origin, flat forward, flat outward (toward the stick side)
        /// <summary>Cached matrices of a measuring space for this frame (no per-sample transform calls).</summary>
        struct Space { public Matrix4x4 w2l, l2w; public bool right; }
        Space spRoot, spSwivel, spCv;
        readonly Space[] spBone = new Space[NGroups];
        bool hasSwivel, riderOk;
        int farLeg = -1;                  // rider group of the leg on the far side (not queried)

        // shaft samples (no per-frame allocation): u along the shaft (0 = tip, 1 = grip), required lateral there
        // (negative infinity = nothing in the way or inside the grip band), and the soft "front of the face" lateral
        const int NS = 14;
        readonly float[] sU = new float[NS], sN = new float[NS], sW = new float[NS], sC = new float[NS];
        float lastChairNeed; // NeedAt's chair-only part of its last answer (the rider's own body excluded)

        // ---------------------------------------------------------------- statics

        class ClawSplit { public Mesh claw, shaft, handle; public Vector3 clawPivot, shaftPivot, handlePivot; }
        static readonly Dictionary<Mesh, ClawSplit> clawCache = new Dictionary<Mesh, ClawSplit>();
        static int groundMask; // 0 = not computed yet

        /// <summary>Width profile: for each (height, depth) cell of GridCell metres in some transform's space, the
        /// furthest point to the right (+x) and to the left (-x).</summary>
        class WidthGrid { public float y0, z0; public int ny, nz; public float[] right, left; }
        /// <summary>Chair width grids: the swivelling upper chair in the swivel's space, everything else (base, wheels,
        /// dolly, a chair without a swivel) in the rig root's space. Counts say how each mesh was measured.</summary>
        class ChairGrids { public WidthGrid low, up; public int vertexMeshes, boxMeshes; }
        /// <summary>Rider width grids in bone space, one per group (see GroupBone): pelvis (hips), spine (torso, belly),
        /// head, left leg, right leg, left arm, right arm. Hand and forearm next to the palm are left out.</summary>
        class RiderGrids { public readonly WidthGrid[] g = new WidthGrid[NGroups]; public int used, excluded; }
        const float GridCell = 0.05f;
        // CharacterRig's bone order: pelvis, spine, head, belly, legL, legR, armL, armR, crown
        const int ArmLBone = 6, ArmRBone = 7;
        // rider grid groups and the bone each one is measured in (pelvis, spine + belly, head + crown, legs, arms)
        const int NGroups = 7;
        static readonly int[] GroupBone = { 0, 1, 2, 4, 5, 6, 7 };
        static int GroupOf(int bone)
        {
            switch (bone)
            {
                case 0: return 0;
                case 2: case 8: return 2;
                case 4: return 3;
                case 5: return 4;
                case 6: return 5;
                case 7: return 6;
                default: return 1; // spine, belly
            }
        }
        static readonly Dictionary<Mesh, RiderGrids> riderCache = new Dictionary<Mesh, RiderGrids>();
        static readonly Dictionary<(ChairDefinition, WheelDefinition, bool, float), ChairGrids> chairCache =
            new Dictionary<(ChairDefinition, WheelDefinition, bool, float), ChairGrids>();
        static readonly List<MeshRenderer> mrBuf = new List<MeshRenderer>(64);
        static readonly List<Vector3> vBuf = new List<Vector3>(4096);
        static int cacheEpoch;

        // Enter Play Mode runs without a domain reload in this project, so statics survive between sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var kv in clawCache)
            {
                if (kv.Value == null) continue;
                FreeMesh(kv.Value.shaft);
                FreeMesh(kv.Value.claw);
                FreeMesh(kv.Value.handle);
            }
            clawCache.Clear();
            riderCache.Clear();
            chairCache.Clear();
            mrBuf.Clear();
            vBuf.Clear();
            cacheEpoch = 0;
            groundMask = 0;
            RestLeanDeg = DefRestLeanDeg; RestLeanMinDeg = DefRestLeanMinDeg; RestLeanMaxDeg = DefRestLeanMaxDeg;
            RestTiltDeg = DefRestTiltDeg; RestTiltMinDeg = DefRestTiltMinDeg; RestTiltMaxDeg = DefRestTiltMaxDeg;
            RestTiltCost = DefRestTiltCost; RestLeanCost = DefRestLeanCost; RestReachCost = DefRestReachCost;
            RestClipCost = DefRestClipCost; RestFrontCost = DefRestFrontCost; RestHangCost = DefRestHangCost;
            RestClearance = DefRestClearance; RestTipLift = DefRestTipLift; RestGripMinF = DefRestGripMinF;
            RestArmPitch = DefRestArmPitch; RestArmRollMax = DefRestArmRollMax; GripSlack = DefGripSlack; GripBand = DefGripBand; StrokeGripSlack = DefStrokeGripSlack; StrokeChairLeverU = DefStrokeChairLeverU; MaxReachStretch = DefMaxReachStretch; MenuArmStill = true; MenuGripSlack = 0.3f; MenuRestClearance = 0.015f; MenuShapeHysteresis = 0.25f; MenuShapeSettle = 1.5f;
            ArmRollResponse = DefArmRollResponse; LineResponse = DefLineResponse; ShapeResponse = DefShapeResponse;
            ReseatBlend = DefReseatBlend;
            LanceGripMinFromButt = DefLanceGripMinFromButt; LanceGripMaxFromButt = DefLanceGripMaxFromButt;
            LanceRadius = DefLanceRadius; LanceAimSlack = DefLanceAimSlack; LanceReach = DefLanceReach;
            RiderHandExclude = DefRiderHandExclude; RiderArmExclude = DefRiderArmExclude;
            StrokeLimitMargin = 3f;
            StrokeArmScale = DefStrokeArmScale; StrokePinRollScale = DefStrokePinRollScale; StrokeLeverU = DefStrokeLeverU;
            LogStick = Debug.isDebugBuild;
            NextPusher = null;
            BotsWearSkins = true;
        }

        /// <summary>Lead tool: forget the measured chair and rider grids (after editing chair or rider geometry, scale or
        /// the exclusion knobs in play mode). Live sticks re-measure on their next frame.</summary>
        public static void ClearCaches()
        {
            riderCache.Clear();
            chairCache.Clear();
            cacheEpoch++;
        }

        static void FreeMesh(Mesh m)
        {
            if (!m) return;
            if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m);
        }

        /// <summary>Floor raycast mask: everything except chairs (riders are on the Chair layer too), thrown riders
        /// and Ignore Raycast.</summary>
        static int GroundMask
        {
            get
            {
                if (groundMask != 0) return groundMask;
                int m = ~0;
                int chair = LayerMask.NameToLayer("Chair"), rag = LayerMask.NameToLayer("Ragdoll");
                if (chair >= 0) m &= ~(1 << chair);
                if (rag >= 0) m &= ~(1 << rag);
                m &= ~(1 << 2);
                groundMask = m;
                return m;
            }
        }

        /// <summary>Per-character default stick: the teacher's pointer, the knight's lance, Big Dave's reacher-grabber,
        /// a broom handle for everyone else.</summary>
        public static string DefaultStickFor(string characterId)
        {
            switch (characterId)
            {
                case "C04": return "stick_pointer";
                case "C05": return "lance";
                case "C02": return "stick_grabber";
                default: return "stick_broom";
            }
        }

        public static Kind KindFor(string id)
        {
            switch (id)
            {
                case "stick_pointer": return Kind.Pointer;
                case "stick_grabber": return Kind.Grabber;
                case "lance": return Kind.Lance;
                case "stick_paddle": case "stick_noodle": case "stick_blower": return Kind.Broom; // poles: broom grip and stroke
                default: return Kind.Broom;
            }
        }

        // ---- loadout pusher (the player's own rig only)
        /// <summary>Optional pusher skins, saved as SaveData.pusher. They apply only to riders WITHOUT a designated stick
        /// (those push with the broom handle by default, ""); riders with their own stick (grabber, pointer, lance, or a
        /// CharacterDefinition.stickId) always keep it. Cosmetic: every skin is gripped and stroked as a broom.</summary>
        public static readonly string[] PusherIds = { "", "stick_paddle", "stick_noodle", "stick_blower" };
        public static readonly string[] PusherNames = { "Broom handle", "Rowing paddle", "Pool noodle", "Leaf blower" };
        public static readonly string[] PusherBlurbs =
        {
            "The standard-issue broom handle.", "Row, row, row your chair.",
            "Soft, floppy, surprisingly effective.", "Points it at the floor. Looks busy."
        };
        /// <summary>Bots without a designated stick wear a random skin, so the skins show up in every race.</summary>
        public static bool BotsWearSkins = true;
        public static string RandomSkin() => PusherIds[Random.Range(0, PusherIds.Length)];

        /// <summary>The stick a character pushes with when no skin applies.</summary>
        public static string StickIdFor(CharacterDefinition ch) => ch && !string.IsNullOrEmpty(ch.stickId) ? ch.stickId : DefaultStickFor(ch ? ch.id : "");
        /// <summary>True when the character has their own stick (anything but the default broom handle): skins never replace it.</summary>
        public static bool HasDesignatedStick(CharacterDefinition ch) => ch && StickIdFor(ch) != "stick_broom";
        public static string StickDisplayName(string id)
        {
            switch (id)
            {
                case "stick_pointer": return "Pointer";
                case "stick_grabber": return "Grabber";
                case "lance": return "Lance";
                case "stick_paddle": return "Rowing paddle";
                case "stick_noodle": return "Pool noodle";
                case "stick_blower": return "Leaf blower";
                default: return "Broom handle";
            }
        }
        public static int PusherIndex(string id) => Mathf.Max(0, System.Array.IndexOf(PusherIds, id ?? ""));
        /// <summary>Stick id for the next Attach only (then cleared): GameRoot sets it to the saved pusher around building
        /// the player's rig and the menu preview, so bots, party phones and lineups keep their character's stick.
        /// Null / empty = the character's own.</summary>
        public static string NextPusher;

        /// <summary>Pushers whose models lie on their side as exported (Tripo, Nov 10; the older sticks are baked floor
        /// tip at the origin, shaft along +Y): rot stands the long axis up onto +Y, flip turns it end over end (the other
        /// end on the floor). Which end goes down is the lead's call after looking: tune rot / flip here. Length and
        /// clearance radius replace the broom's (the paddle blade and the blower body are wider than a handle).</summary>
        struct BakedStick { public string id; public Quaternion rot; public bool flip; public float length, radius, thin; }
        static readonly BakedStick[] Baked =
        {
            // long axis model Z (-0.49..0.49, 0.16 thin in Y): -90 on X maps +Z to +Y, so the -Z end is on the floor.
            // A double-bladed kayak paddle: either blade works as the floor end (checked in evidence/shots/email_sticks_*.png)
            new BakedStick { id = "stick_paddle", rot = Quaternion.Euler(-90f, 0f, 0f), flip = false, length = 1.45f, radius = 0.095f, thin = 0.8f },
            // long axis model X: 90 on Z maps +X to +Y, so the -X end is on the floor. The model is a fat, bowed tube
            // (0.8 x 0.66 across at 1.5 m): thin = 0.25 squeezes it across to a noodle about 7 cm thick. Paddle thin 0.8 and the
            // larger radii keep the blade and noodle off the rider at rest (evidence/luc_skin_rest_samples_*.txt)
            new BakedStick { id = "stick_noodle", rot = Quaternion.Euler(0f, 0f, 90f), flip = false, length = 1.5f, radius = 0.09f, thin = 0.25f },
            // unflipped the motor body sat on the floor with the nozzle up: flipped, the nozzle pushes and the hand holds the body
            new BakedStick { id = "stick_blower", rot = Quaternion.Euler(0f, 0f, 90f), flip = true, length = 1.15f, radius = 0.07f, thin = 1f },
        };

        static int BakedIndex(string id)
        {
            for (int i = 0; i < Baked.Length; i++) if (Baked[i].id == id) return i;
            return -1;
        }

        float radiusOverride;            // Baked clearance radius (0 = by kind)

        /// <summary>Length and the grip range (fractions of the length from the tip) per kind. The lance is held just
        /// below its guard, the poles anywhere along the upper shaft. The grabber's range here is only the fallback for
        /// a model whose shaft cannot telescope: normally the hand stays on the trigger handle and the shaft extends
        /// (Attach replaces the range with GrabberGripF * length + ExtMin..ExtMax).</summary>
        static void Spec(Kind k, out float len, out float gMinF, out float gMaxF)
        {
            switch (k)
            {
                case Kind.Pointer: len = 1.40f; gMinF = 0.5f; gMaxF = 0.9f; break;
                case Kind.Grabber: len = 1.0f; gMinF = 0.6f; gMaxF = 0.9f; break;
                case Kind.Lance: len = 1.62f; gMinF = 0.48f; gMaxF = 0.66f; break;
                default: len = 1.42f; gMinF = 0.5f; gMaxF = 0.9f; break;
            }
        }

        // ---------------------------------------------------------------- build

        /// <summary>Gives the rider their push stick. Call after the character (and its CharacterRig) is built.
        /// Returns null when the rig has no character root.</summary>
        public static PushStick Attach(ChairRig rig)
        {
            // consumed before any early return, so it can never leak onto the next (bot) rig
            string pick = NextPusher;
            NextPusher = null;
            if (!rig || !rig.characterVisual) return null;
            var ch = rig.characterDef;
            string id = StickIdFor(ch);
            // skins only replace the default broom handle, never a designated stick
            if (!string.IsNullOrEmpty(pick) && !HasDesignatedStick(ch) && System.Array.IndexOf(PusherIds, pick) > 0) id = pick;
            var ps = rig.gameObject.AddComponent<PushStick>();
            ps.rig = rig;
            ps.stickId = id;
            ps.kind = KindFor(id);
            ps.rightHanded = !(ch && ch.leftHanded);
            Spec(ps.kind, out ps.length, out float gMinF, out float gMaxF);
            int bi = BakedIndex(id);
            if (bi >= 0) { ps.length = Baked[bi].length; ps.radiusOverride = Baked[bi].radius; }
            ps.gripMin = ps.length * gMinF;
            ps.gripMax = ps.length * gMaxF;
            if (rig.chairDef) ps.strokeDur = Mathf.Clamp(rig.chairDef.pushInterval, 0.3f, 0.6f);
            ps.crig = rig.characterVisual.GetComponent<CharacterRig>();
            if (ps.crig) { ps.crig.stick = ps; ps.crig.stickRightArm = ps.rightHanded; }
            ps.visual = ps.BuildVisual(rig.characterVisual);
            if (ps.kind == Kind.Grabber && ps.canExtend)
            {
                // hand fixed on the trigger handle, the shaft telescopes to fit the hand-to-claw distance
                float g = ps.length * GrabberGripF;
                ps.gripMin = g + ExtMin;
                ps.gripMax = g + ps.extMax;
            }
            ps.attachFrame = Time.frameCount;
            ps.attachTime = Time.time;
            ps.searchSlot = (ps.GetHashCode() & 0x7fffffff) % SearchEvery;
            ps.PoseRest(); // sensible pose before the first LateUpdate (chair footprint estimate: wheels not built yet)
            ps.restInit = false; // the first LateUpdate measures the finished chair and snaps to it
            return ps;
        }

        Transform BuildVisual(Transform parent)
        {
            var vis = new GameObject("PushStick_" + stickId).transform;
            vis.SetParent(parent, false);
            var entry = ContentRegistry.Instance.PropEntryFor(stickId);
            GameObject model = entry != null ? entry.model : null;
            bool ok = model && BuildModel(model, vis);
            // the procedural pole is a plain broom handle: the Baked radius (paddle blade, blower body) does not apply
            if (!ok) { radiusOverride = 0f; BuildProcedural(vis); }
            return vis;
        }

        bool BuildModel(GameObject model, Transform vis)
        {
            var holder = new GameObject("Model").transform;
            holder.SetParent(vis, false);
            var inst = Object.Instantiate(model, holder);
            // immediate: a collider pending Destroy would still catch this frame's floor raycasts
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var it = inst.transform;
            it.localPosition = Vector3.zero;
            it.localRotation = Quaternion.identity;
            it.localScale = Vector3.one;
            // The Tripo sticks are baked floor tip at the origin, shaft along +Y. The lance is centred and lies along
            // +Z with its thin end at +Z and the wide guard and grip at -Z (measured from the mesh): stand it up thin
            // end down (Euler 90 on X maps +Z to -Y). Its PropEntry yaw belongs to JoustMatch, so it is ignored here.
            bool lance = kind == Kind.Lance;
            int bi = BakedIndex(stickId);
            if (lance) holder.localRotation = Quaternion.Euler(90f, 0f, 0f);
            else if (bi >= 0) holder.localRotation = Baked[bi].flip ? Quaternion.AngleAxis(180f, Vector3.forward) * Baked[bi].rot : Baked[bi].rot;
            bool centre = lance || bi >= 0; // stood-up models have no baked shaft axis: centre them like the lance
            var b = ModelFitter.LocalBounds(it, vis);
            if (b.size.y < 0.05f) { Object.Destroy(holder.gameObject); return false; }
            it.localScale = Vector3.one * (length / b.size.y);
            if (bi >= 0 && Baked[bi].thin > 0f && Baked[bi].thin != 1f)
            {
                // squeeze across the shaft only: the model axis that the holder stands up onto +Y keeps its scale
                Vector3 up = Quaternion.Inverse(holder.localRotation) * Vector3.up;
                float t = Baked[bi].thin;
                it.localScale = Vector3.Scale(it.localScale, new Vector3(Mathf.Abs(up.x) > 0.7f ? 1f : t, Mathf.Abs(up.y) > 0.7f ? 1f : t, Mathf.Abs(up.z) > 0.7f ? 1f : t));
            }
            b = ModelFitter.LocalBounds(it, vis);
#if UNITY_EDITOR
            if (bi >= 0 && LogStick && b.size.y < 2f * Mathf.Max(b.size.x, b.size.z))
                Debug.LogWarning("[OCC stick] " + stickId + ": stood up it measures " + b.size.ToString("F2") + " (expected tall along Y): check PushStick.Baked rot");
#endif
            // tip exactly at y = 0; keep the baked x/z of the sticks (their shaft axis), centre the lance and stood-up models
            holder.localPosition = new Vector3(centre ? -b.center.x : 0f, -b.min.y, centre ? -b.center.z : 0f);

            if (kind == Kind.Grabber)
            {
                var mf = inst.GetComponentInChildren<MeshFilter>();
                var mr = mf ? mf.GetComponent<MeshRenderer>() : null;
                // the split assumes the mesh's own +Y is the stick axis (true for the baked Tripo grabber: identity
                // root, uniform scale); anything else keeps the whole mesh and the sliding-grip fallback
                bool axisOk = mf && Vector3.Dot(vis.InverseTransformDirection(mf.transform.up).normalized, Vector3.up) > 0.99f;
                var split = axisOk && mr && mf.sharedMesh ? SplitGrabber(mf.sharedMesh) : null;
                if (split != null)
                {
                    // three parts re-centred on their cuts: scaling the claw's x/z pinches the jaws, scaling the shaft's
                    // y telescopes it, and the handle rides on top of the shaft
                    var mt = mf.transform;
                    claw = MakePart("Claw", mt, split.claw, split.clawPivot, mr);
                    extShaft = MakePart("Shaft", mt, split.shaft, split.shaftPivot, mr);
                    extHandle = MakePart("Handle", mt, split.handle, split.handlePivot, mr);
                    handleBase = split.handlePivot;
                    handleStep = new Vector3(0f, split.handlePivot.y - split.shaftPivot.y, 0f);
                    shaftLen = Vector3.Distance(vis.InverseTransformPoint(mt.TransformPoint(split.shaftPivot)),
                                                vis.InverseTransformPoint(mt.TransformPoint(split.handlePivot)));
                    canExtend = shaftLen > 0.05f;
                    mf.sharedMesh = null;
                    mr.enabled = false;
                }
            }
            return true;
        }

        static Transform MakePart(string name, Transform parent, Mesh mesh, Vector3 pivot, MeshRenderer like)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = like.sharedMaterials;
            r.shadowCastingMode = like.shadowCastingMode;
            r.receiveShadows = like.receiveShadows;
            return t;
        }

        /// <summary>Splits the grabber mesh into three height bands (measured on the Tripo grabber: the claw is the
        /// lowest 26 %, a thin plain shaft runs to 53 %, the pistol-grip handle and trigger fill the rest). Each part is a
        /// compact copy of its vertices re-centred on its cut, so its transform can pinch (claw), telescope (shaft) or
        /// ride along (handle). Triangles are assigned by centroid. Null when the mesh is not readable or has several
        /// submeshes (then the whole mesh is kept, nothing animates and the hand slides along the shaft instead).</summary>
        static ClawSplit SplitGrabber(Mesh src)
        {
            if (clawCache.TryGetValue(src, out var cached) && cached != null && cached.shaft && cached.claw && cached.handle) return cached;
            if (!src.isReadable || src.subMeshCount != 1) return null;
            var v = src.vertices;
            var nrm = src.normals;
            var uv = src.uv;
            var tri = src.triangles;
            var bb = src.bounds;
            float cut1 = bb.min.y + ClawCutF * bb.size.y, cut2 = bb.min.y + HandleCutF * bb.size.y;
            var clawT = new List<int>(tri.Length / 3);
            var shaftT = new List<int>(tri.Length / 3);
            var handleT = new List<int>(tri.Length);
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                float cy = (v[tri[i]].y + v[tri[i + 1]].y + v[tri[i + 2]].y) / 3f;
                var dst = cy < cut1 ? clawT : cy < cut2 ? shaftT : handleT;
                dst.Add(tri[i]); dst.Add(tri[i + 1]); dst.Add(tri[i + 2]);
            }
            if (clawT.Count < 90 || shaftT.Count < 90 || handleT.Count < 90) return null;

            var remap = new int[v.Length];
            bool hasN = nrm != null && nrm.Length == v.Length, hasU = uv != null && uv.Length == v.Length;
            var split = new ClawSplit();
            // the claw pinches about its own x/z centre; shaft and handle only need the cut height
            split.claw = ExtractPart(src.name + "_claw", v, nrm, uv, hasN, hasU, clawT, remap, cut1, true, out split.clawPivot);
            split.shaft = ExtractPart(src.name + "_shaft", v, nrm, uv, hasN, hasU, shaftT, remap, cut1, false, out split.shaftPivot);
            split.handle = ExtractPart(src.name + "_handle", v, nrm, uv, hasN, hasU, handleT, remap, cut2, false, out split.handlePivot);
            clawCache[src] = split;
            return split;
        }

        static Mesh ExtractPart(string name, Vector3[] v, Vector3[] nrm, Vector2[] uv, bool hasN, bool hasU,
                                List<int> tris, int[] remap, float cutY, bool centreXZ, out Vector3 pivot)
        {
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            var cv = new List<Vector3>();
            var cn = new List<Vector3>();
            var cu = new List<Vector2>();
            Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
            for (int i = 0; i < tris.Count; i++)
            {
                int k = tris[i];
                if (remap[k] >= 0) { tris[i] = remap[k]; continue; }
                remap[k] = cv.Count;
                cv.Add(v[k]);
                if (hasN) cn.Add(nrm[k]);
                if (hasU) cu.Add(uv[k]);
                lo = Vector3.Min(lo, v[k]); hi = Vector3.Max(hi, v[k]);
                tris[i] = remap[k];
            }
            pivot = centreXZ ? new Vector3((lo.x + hi.x) * 0.5f, cutY, (lo.z + hi.z) * 0.5f) : new Vector3(0f, cutY, 0f);
            for (int i = 0; i < cv.Count; i++) cv[i] -= pivot;

            var m = new Mesh { name = name };
            if (cv.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(cv);
            if (hasN) m.SetNormals(cn);
            if (hasU) m.SetUVs(0, cu);
            m.SetTriangles(tris, 0);
            if (!hasN) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Primitive stand-ins in the same convention (tip at the origin, shaft along +Y), styled so they read
        /// as the intended stick when a model is missing.</summary>
        void BuildProcedural(Transform vis)
        {
            float L = length;
            Color white = new Color(0.96f, 0.96f, 0.94f), black = new Color(0.08f, 0.08f, 0.09f);
            Color metal = new Color(0.74f, 0.76f, 0.8f), wood = new Color(0.72f, 0.52f, 0.3f);
            switch (kind)
            {
                case Kind.Pointer:
                {
                    // black rod with a white cartoon glove pointing at the floor
                    float r0 = 0.17f;
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, (r0 + L) * 0.5f, 0), new Vector3(0.024f, (L - r0) * 0.5f, 0.024f), black, true, "Rod");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L - 0.03f, 0), new Vector3(0.032f, 0.03f, 0.032f), metal, true, "Ferrule");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, 0.165f, 0), new Vector3(0.085f, 0.018f, 0.085f), white, true, "Cuff");
                    Mats.Prim(PrimitiveType.Sphere, vis, new Vector3(0, 0.1f, 0.005f), new Vector3(0.1f, 0.12f, 0.065f), white, true, "Palm");
                    Mats.Prim(PrimitiveType.Capsule, vis, new Vector3(0, 0.035f, 0.012f), new Vector3(0.028f, 0.035f, 0.028f), white, true, "Finger");
                    var thumb = Mats.Prim(PrimitiveType.Capsule, vis, new Vector3(0.045f, 0.1f, 0.02f), new Vector3(0.026f, 0.028f, 0.026f), white, true, "Thumb");
                    thumb.transform.localRotation = Quaternion.Euler(0, 0, 40f);
                    break;
                }
                case Kind.Grabber:
                {
                    // aluminium reacher: two jaws at the tip, black grip and red trigger at the top. The shaft sits
                    // under a pivot at its base (scaled along +Y to telescope); grip and trigger ride on a handle pivot
                    float j0 = 0.14f, hb = L - 0.16f, sl = hb - j0;
                    extShaft = new GameObject("Shaft").transform; extShaft.SetParent(vis, false); extShaft.localPosition = new Vector3(0, j0, 0);
                    extHandle = new GameObject("Handle").transform; extHandle.SetParent(vis, false); extHandle.localPosition = new Vector3(0, hb, 0);
                    handleBase = extHandle.localPosition;
                    handleStep = new Vector3(0f, sl, 0f);
                    shaftLen = sl;
                    canExtend = sl > 0.05f;
                    Mats.Prim(PrimitiveType.Cylinder, extShaft, new Vector3(0, sl * 0.5f, 0), new Vector3(0.03f, sl * 0.5f, 0.03f), metal, true, "Tube");
                    Mats.Prim(PrimitiveType.Cube, vis, new Vector3(0, j0, 0), new Vector3(0.07f, 0.03f, 0.04f), black, true, "JawHead");
                    jawL = new GameObject("JawL").transform; jawL.SetParent(vis, false); jawL.localPosition = new Vector3(-0.02f, j0, 0);
                    jawR = new GameObject("JawR").transform; jawR.SetParent(vis, false); jawR.localPosition = new Vector3(0.02f, j0, 0);
                    Mats.Prim(PrimitiveType.Cube, jawL, new Vector3(-0.012f, -0.065f, 0), new Vector3(0.018f, 0.13f, 0.045f), black, true, "Jaw");
                    Mats.Prim(PrimitiveType.Cube, jawR, new Vector3(0.012f, -0.065f, 0), new Vector3(0.018f, 0.13f, 0.045f), black, true, "Jaw");
                    Mats.Prim(PrimitiveType.Sphere, jawL, new Vector3(-0.004f, -0.13f, 0), Vector3.one * 0.035f, new Color(0.9f, 0.2f, 0.15f), true, "Pad");
                    Mats.Prim(PrimitiveType.Sphere, jawR, new Vector3(0.004f, -0.13f, 0), Vector3.one * 0.035f, new Color(0.9f, 0.2f, 0.15f), true, "Pad");
                    Mats.Prim(PrimitiveType.Cylinder, extHandle, new Vector3(0, L - 0.08f - hb, 0), new Vector3(0.045f, 0.08f, 0.045f), black, true, "Grip");
                    var trig = Mats.Prim(PrimitiveType.Cube, extHandle, new Vector3(0, L - 0.2f - hb, 0.045f), new Vector3(0.025f, 0.1f, 0.04f), new Color(0.85f, 0.15f, 0.12f), true, "Trigger");
                    trig.transform.localRotation = Quaternion.Euler(-15f, 0, 0);
                    break;
                }
                case Kind.Lance:
                {
                    // jousting lance standing on its blunt tip: white shaft with stripes, steel guard, leather grip
                    Color stripe = new Color(0.2f, 0.35f, 0.85f);
                    Mats.Prim(PrimitiveType.Sphere, vis, new Vector3(0, 0.035f, 0), Vector3.one * 0.07f, white, true, "Tip");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * 0.3f, 0), new Vector3(0.05f, L * 0.3f, 0.05f), white, true, "Shaft");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * 0.64f, 0), new Vector3(0.1f, L * 0.06f, 0.1f), white, true, "Cone");
                    for (int i = 0; i < 3; i++)
                        Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * (0.15f + i * 0.17f), 0), new Vector3(0.056f, 0.025f, 0.056f), stripe, true, "Stripe");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * 0.71f, 0), new Vector3(0.24f, 0.022f, 0.24f), metal, true, "Guard");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * 0.86f, 0), new Vector3(0.05f, L * 0.14f, 0.05f), new Color(0.45f, 0.28f, 0.14f), true, "Grip");
                    break;
                }
                default:
                {
                    // broom handle: wooden pole, black rubber floor cap, blue grip and a hang hole cap
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L * 0.5f, 0), new Vector3(0.034f, L * 0.5f, 0.034f), wood, true, "Pole");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, 0.03f, 0), new Vector3(0.048f, 0.03f, 0.048f), black, true, "Cap");
                    Mats.Prim(PrimitiveType.Cylinder, vis, new Vector3(0, L - 0.13f, 0), new Vector3(0.044f, 0.11f, 0.044f), new Color(0.2f, 0.45f, 0.9f), true, "Grip");
                    Mats.Prim(PrimitiveType.Sphere, vis, new Vector3(0, L, 0), Vector3.one * 0.045f, new Color(0.2f, 0.45f, 0.9f), true, "Top");
                    break;
                }
            }
            // the prims keep their colliders (Mats.Prim would only Destroy them at the end of the frame); drop them now
            // so the floor raycast of a stroke that starts this very frame cannot hit the stick itself
            foreach (var c in vis.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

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
            if (stretchMesh != null) foreach (var m in stretchMesh) if (m) Object.Destroy(m);
            if (crig && crig.stick == this) { crig.stick = null; crig.stickArmPitch = crig.stickArmRoll = 0f; }
            if (!bound) return;
            if (boundMotor) boundMotor.PushAccepted -= OnPush;
            if (boundOcc) boundOcc.Recovered -= OnRecovered;
            bound = false;
        }

        /// <summary>ChairMotor fires PushAccepted from FixedUpdate in the same step it applies the push impulse, so
        /// the stroke's drive (tip planted on the floor, swept back) starts exactly with the shove.</summary>
        void OnPush(ChairMotor m)
        {
            if (!Shown) return;
            StartStroke(Time.time);
            // skin feedback (blower puff, noodle boing, paddle swish): cosmetic, same push for every pusher
            if (PusherFx.HasFx(stickId) && rig && !rig.isPreview)
                PusherFx.OnStroke(stickId, TipWorld, -rig.transform.forward, transform, ref pusherFx);
        }
        ParticleSystem pusherFx;

        void StartStroke(float now)
        {
            // a push that lands while the previous stroke is still recovering restarts the drive from the front
            strokeStart = now;
            engagedUntil = now + strokeDur + IdleHold;
            needPlant = true;
        }

        void OnRecovered(Occupant o) => ResetMotion();

        /// <summary>Fresh stroke and roll state (re-seat, joust toggle). The rest shape is kept (it is smoothed from
        /// where it was, no snap); the arm was at roll 0 while thrown, so the trim eases out again from 0.</summary>
        void ResetMotion()
        {
            w = 0f;
            strokeStart = engagedUntil = -10f;
            hasPlant = needPlant = false;
            pinned = pinDone = tipFull = false;
            rollCapF = 1f;
            readyLift = 0f;
            lastS = -1f;
            pinch = 0f;
            armRoll = 0f;
            rollWorks = true; rollStuckDeg = 0f; lastBoneRoll = float.NaN;
        }

        // ---------------------------------------------------------------- per frame

        void LateUpdate()
        {
            if (!rig || !visual) return;
            TryBind();
            CheckJoust();
            float dt = Time.deltaTime;
            // paused (timeScale 0): CharacterRig does not pose the bones when dt is 0, so nothing here may integrate
            // either (the arm-roll trim would otherwise wind up against a hand that never moves)
            if (dt <= 0f) return;
            EnsureChair();
            if (!Shown)
            {
                pinned = tipFull = false; StrokePhase = -1f; // jousting: no stroke (the probe must not bin a stale phase)
                PoseLance(dt);
                return;
            }

            float now = Time.time;
            var motor = rig.motor;
            var occ = rig.occupant;
            bool preview = !motor;
            bool seated = !preview && occ && occ.Active && rig.characterVisual && rig.characterVisual.parent == rig.seat;

            if (!preview && !seated)
            {
                pinned = tipFull = false; // thrown: the stick tumbles with the arm, nothing is planted
                StrokePhase = -1f;
                HoldFlying();
                return;
            }
            if (wasFlying)
            {
                // re-seated: the stick swings from its tumbled direction into the seated pose, grip in the hand
                wasFlying = false;
                reseatT = 0f;
                reseatAxis = visual.up;
            }

            // engagement: stroking while push is held or a push landed recently, resting at the side otherwise
            float s, wTarget;
            bool holding = false;
            if (preview && debugPhase >= 0f)
            {
                s = debugPhase;
                wTarget = 1f;
            }
            else
            {
                if (preview && debugCycle && now - strokeStart >= strokeDur) StartStroke(now);
                holding = preview ? debugCycle : (motor.command.push && !motor.controlsLocked);
                wTarget = holding || now < engagedUntil ? 1f : 0f;
                s = (now - strokeStart) / strokeDur;
            }
            w = Mathf.MoveTowards(w, wTarget, dt * (wTarget > w ? 8f : 2.8f));
            StrokePhase = s;
            // chair speed decides whether the ready tip may touch the floor (a preview chair never moves). A push is
            // only "pending" while the next one is actually due (ChairMotor accepts one every pushInterval = strokeDur):
            // held push with the brake on, a tilted or airborne chair gets no push, s runs on past 1 and the ready tip
            // lifts instead of skidding along at chair speed
            float chairSpeed = preview ? 0f : motor.Speed;
            bool pending = holding && s < 1.15f && (preview || !motor.command.brake);

            SetFrame(rightHanded);
            Vector3 hand = Hand(rightHanded);
            if (!reachFitted && restInit) FitReach(hand);

            // rest pose (also the roll target while resting); skipped only while fully stroking
            bool needRest = w < 0.999f;
            Vector3 grip = hand, tip = hand - Vector3.up;
            float line = float.NegativeInfinity, pitch = RestArmPitch;
            if (needRest) line = RestPose(hand, dt, out grip, out tip);

            if (w > 0.001f)
            {
                StrokePose(s, dt, hand, preview, pending, chairSpeed, out Vector3 gripS, out Vector3 tipS, out float armPitch, out float lineS);
                if (needRest)
                {
                    // both poses hold the grip in the hand and keep the shaft outside the chair and body on the stick
                    // side, so blending them swings the stick around the outside instead of through the seat.
                    // A stroke that pinned is not blended (tipFull, until s = 1): its tip is on its floor point from
                    // the first frame of the first push (the rest tip is lifted and leans its own way, so a blend would
                    // slide it off the plant), and a release before w reaches 1 would otherwise pop the tip by
                    // (1 - w) of the rest-to-stroke gap. The grip is the stroke's too, so PlaceHeld places exactly the
                    // grip the pin's reach test measured (the two differ by at most GripSlack)
                    bool own = pinned || tipFull;
                    // the first push from rest eases from the rest pose onto its plant (a far-off rest tip - The Agent's,
                    // 1.35 m - used to teleport in one frame) and keeps easing after an early release, so nothing pops
                    if (own) ownK = Mathf.MoveTowards(ownK, 1f, OwnBlendRate * dt); else ownK = w;
                    grip = own ? Vector3.Lerp(grip, gripS, ownK) : Vector3.Lerp(grip, gripS, w);
                    tip = own ? Vector3.Lerp(tip, tipS, ownK) : Vector3.Lerp(tip, tipS, w);
                    line = LerpLat(line, lineS, w);
                }
                else { grip = gripS; tip = tipS; line = lineS; ownK = 1f; }
                pitch = Mathf.Lerp(RestArmPitch, armPitch, w);
            }
            else { hasPlant = false; pinned = tipFull = false; }

            // menu preview at rest (no debug stroke): the stick adapts to the resting hand instead of the arm being
            // posed for the stick. The rest arm pitch and roll trim lifted the stick hand off the knee it is welded to
            // and tore that knee and forearm 6-10 cm (menu audit Nov 8); CharacterRig keeps the hand planted there.
            if (preview && debugPhase < 0f && MenuArmStill)
            {
                armRoll = 0f; rollRoom = 0f;
                SetArm(0f, 0f);
            }
            else
            {
                SolveArmRoll(dt, line, rightHanded);
                // a long-lever hand (The Agent's clipboard) moves twice as far per degree and drags the knee its skin is
                // welded to: its arm angles are scaled down (CharacterRig.StickAngleScale; 1 for everyone else)
                SetArm(pitch * (crig ? crig.StickAngleScale : 1f), armRoll);
            }
            PlaceHeld(grip, tip, dt);

            // grabber: the claw grips the floor while the tip is pinned and opens when the pin lets go
            float pinchT = pinned ? 1f : 0f;
            pinch = Mathf.MoveTowards(pinch, pinchT, dt * (pinchT > 0f ? 12f : 10f));
            ApplyPinch();
            if (w <= 0.001f) LogOnce();
        }

        static float LerpLat(float a, float b, float t)
        {
            if (float.IsNegativeInfinity(a)) return b;
            if (float.IsNegativeInfinity(b)) return a;
            return Mathf.Lerp(a, b, t);
        }

        /// <summary>Hide the push stick while JoustMatch's lance is in the rider's hands. JoustMatch parents a "Lance"
        /// object to the rig root; the children are only rescanned when their count changes (no per-frame strings).</summary>
        void CheckJoust()
        {
            var t = rig.transform;
            if (!joustLance && t.childCount != lastChildCount)
            {
                lastChildCount = t.childCount;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c.name != "Lance") continue;
                    joustLance = c;
                    lanceVis = c.Find("LanceVisual");
                    lanceButt = lanceVis ? lanceVis.Find("LanceButt") : null;
                    lanceTipMark = lanceVis ? lanceVis.Find("LanceTipMark") : null;
                    lanceTipT = c.Find("LanceTip");
                    break;
                }
            }
            bool show = !joustLance;
            if (show == Shown) return;
            Shown = show;
            visual.gameObject.SetActive(show);
            SetArm(0f, 0f);
            if (show) lanceVis = lanceButt = lanceTipT = lanceTipMark = null;
            lanceInit = false; lanceWasSeated = false; lanceBlendT = 10f;
            ResetMotion();
            wasFlying = false;
            reseatT = 10f;
            logged = false;
        }

        void SetArm(float pitch, float roll) => SetArmFor(rightHanded, pitch, roll);

        void SetArmFor(bool right, float pitch, float roll)
        {
            if (!crig) return;
            crig.stickArmPitch = pitch;
            crig.stickArmRoll = roll;
            crig.stickRightArm = right;
        }

        /// <summary>Grabber telescope: stretch the shaft by ext metres and carry the handle (and the hand on it) up.</summary>
        void ApplyExtend()
        {
            if (!canExtend || !extShaft || !extHandle) return;
            float k = Mathf.Max(0.2f, 1f + ext / shaftLen);
            extShaft.localScale = new Vector3(1f, k, 1f);
            extHandle.localPosition = handleBase + handleStep * (k - 1f);
        }

        void ApplyPinch()
        {
            if (claw)
            {
                float k = 1f - PinchMax * pinch;
                claw.localScale = new Vector3(k, 1f, k);
            }
            if (jawL && jawR)
            {
                float open = Mathf.Lerp(16f, 2f, pinch); // jaws hang open, snap shut on the floor
                jawL.localRotation = Quaternion.Euler(0, 0, -open);
                jawR.localRotation = Quaternion.Euler(0, 0, open);
            }
        }

        /// <summary>Thrown rider: the stick stays in the hand and tumbles with the arm. On the first thrown frame
        /// CharacterRig has already dropped the stick arm's roll trim, so the stick is first moved so its grip point
        /// is back on the (unrolled) hand before its pose is recorded relative to the arm.</summary>
        void HoldFlying()
        {
            SetArm(0f, 0f);
            armRoll = 0f;
            lastBoneRoll = float.NaN;
            Transform space = crig ? crig.ArmBone(rightHanded) : null;
            if (!space) space = rig.characterVisual;
            if (!space) return;
            if (!wasFlying)
            {
                wasFlying = true;
                Vector3 gripNow = visual.position + visual.up * placedHold;
                visual.position += Hand(rightHanded) - gripNow;
                flyPos = space.InverseTransformPoint(visual.position);
                flyRot = Quaternion.Inverse(space.rotation) * visual.rotation;
            }
            visual.SetPositionAndRotation(space.TransformPoint(flyPos), space.rotation * flyRot);
        }

        Vector3 Hand(bool right)
        {
            if (crig) return crig.HandWorld(right);
            // placeholder rider (primitive body, no rig): just past the end of each arm capsule
            var cv = rig.characterVisual;
            return cv.TransformPoint(new Vector3(right ? 0.3f : -0.3f, 0.7f, 0.22f));
        }

        void PoseRest()
        {
            SetFrame(rightHanded);
            Vector3 hand = Hand(rightHanded);
            RestPose(hand, 0f, out Vector3 grip, out Vector3 tip);
            PlaceHeld(grip, tip, 0f);
        }

        /// <summary>Chair frame on the floor plane for one side: origin under the gas lift, flat forward of the seat
        /// swivel (the rider and the upper chair turn with it; the root when there is no swivel), flat outward. Also
        /// caches this frame's matrices of every measuring space.</summary>
        void SetFrame(bool right)
        {
            var rt = rig.transform;
            var sw = rig.swivel;
            fo = rt.position;
            if (sw) { var sp = sw.position; fo.x = sp.x; fo.z = sp.z; }
            Transform ft = sw ? sw : rt;
            Vector3 f = Vector3.ProjectOnPlane(ft.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(-ft.up, Vector3.up); // nose straight up or down
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            ff = f.normalized;
            frs = Vector3.Cross(Vector3.up, ff) * (right ? 1f : -1f);

            EnsureRider();
            CacheSpace(ref spRoot, rt);
            hasSwivel = sw;
            if (sw) CacheSpace(ref spSwivel, sw);
            var cv = rig.characterVisual;
            if (cv) CacheSpace(ref spCv, cv);
            riderOk = riderGrids != null;
            for (int b = 0; b < NGroups && riderOk; b++) riderOk = riderBones[b];
            farLeg = right ? 3 : 4; // the far-side leg never reaches the stick side
            if (riderOk) for (int b = 0; b < NGroups; b++) CacheSpace(ref spBone[b], riderBones[b]);
        }

        void CacheSpace(ref Space s, Transform t)
        {
            s.w2l = t.worldToLocalMatrix;
            s.l2w = t.localToWorldMatrix;
            Vector3 xr = s.l2w.GetColumn(0);
            s.right = Vector3.Dot(xr, frs) >= 0f;
        }

        float Lat(Vector3 p) => Vector3.Dot(p - fo, frs);
        float Fwd(Vector3 p) => Vector3.Dot(p - fo, ff);

        /// <summary>Floor height under p: cast from hand height so a desk edge or kerb beside the chair is found too.
        /// A miss falls back to the rig root's height (the chair stands on the floor there; the old 2 cm below sank a
        /// planted tip into the floor).</summary>
        /// <summary>The stroke's tip point sits this far above the floor: the tip transform is the end's centre, and the
        /// stick end (ferrule, broom head, claw) reaches about 2.5 cm below it, which sank into the floor when planted.</summary>
        const float TipGroundPad = 0.03f;

        static float FloorY(Vector3 p, Vector3 o, float handY)
        {
            float floorY = o.y;
            float top = Mathf.Max(handY, o.y + 0.3f) + 0.1f;
            if (Physics.Raycast(new Vector3(p.x, top, p.z), Vector3.down, out RaycastHit hit, top - o.y + 0.6f, GroundMask, QueryTriggerInteraction.Ignore)
                && hit.point.y > o.y - 0.5f && hit.point.y < o.y + 0.45f)
                floorY = hit.point.y;
            return floorY;
        }

        /// <summary>Visual half-thickness of the stick (m) for clearance: the lance's guard and the grabber's claw and
        /// handle are much wider than a broom handle.</summary>
        float StickRadius => (radiusOverride > 0f ? radiusOverride : kind == Kind.Lance ? 0.12f : kind == Kind.Broom ? 0.04f : 0.06f) * (stretchMf != null ? 1f : Mathf.Sqrt(reachScale));

        /// <summary>Visible length (m) when held d from the tip: the grabber's telescope fits d exactly.</summary>
        float StickLenFor(float d)
        {
            if (kind == Kind.Grabber && canExtend) return length + Mathf.Clamp(d - length * GrabberGripF, ExtMin, extMax);
            return length;
        }

        /// <summary>Hand-to-tip distances the hold allows (m): the grabber's telescope range, the knight's lance-stick
        /// below its guard, the poles anywhere from RestGripMinF up to their top grip.</summary>
        /// <summary>Once, after the finished chair and the rider are measured: the hold the planted stroke needs here (hand
        /// height above the floor, the clearance line around the hand's own z the way StrokePose scans it, the grip's
        /// StrokeGripSlack toward that line, the pin margins and ~0.25 m of pinned travel). A stick whose longest hold
        /// falls short is lengthened by up to MaxReachStretch: length, grip range, visual (scaled about its tip) and
        /// clearance radius together. The grabber telescopes instead and is left alone.</summary>
        void FitReach(Vector3 hand)
        {
            reachFitted = true;
            if (!visual || MaxReachStretch <= 1.001f || chairGrids == null) return;
            HoldRange(out float hMin, out float hMax);
            float xH = Lat(hand), zH = Fwd(hand), r = StickRadius;
            float fy = FloorY(fo + frs * xH + ff * ZPlantFwd, fo, hand.y);
            float h = hand.y - fy - TipGroundPad;
            if (h <= 0.1f) return;
            // the line near the hand's own z (where a reach-limited plant goes). A low estimate on purpose: a real
            // plant that still cannot reach lengthens the stick further (StrokePose, reachGrows), a high one cannot shrink
            float lo = xH;
            float z0 = Mathf.Clamp(zH, ZPinBack, 1.5f);
            for (int i = 0; i < 3; i++) lo = Mathf.Max(lo, PlantLo(hand, xH, z0 - 0.15f * i, fy, r));
            float dx = Mathf.Max(0f, lo - xH);
            float dxR = dx - Mathf.Min(dx, StrokeGripSlack);
            const float Travel = 0.35f; // half the pinned window
            float need = Mathf.Sqrt(h * h + dxR * dxR + Travel * Travel) + PinReachPad + PinHoldPad;
            if (need <= hMax) return;
            float sc = Mathf.Min(MaxReachStretch, need / Mathf.Max(0.1f, hMax));
            if (kind == Kind.Grabber) { GrowTelescope(need - hMax); HoldRange(out _, out float hNew); sc = hNew / Mathf.Max(0.1f, hMax); }
            else ScaleReach(sc);
#if UNITY_EDITOR
            if (LogStick) Debug.Log(string.Format("[OCC stick] {0}: floor needs a {1:0.00} m hold (hand {2:0.00} m up, {3:0.00} m out), longest was {4:0.00} m: stick x{5:0.00}",
                Who(), need, h, dx, hMax, sc));
#endif
        }

        /// <summary>Grabber: the telescope extends up to `more` metres further, keeping the longest hold within
        /// MaxReachStretch of the nominal one, so the claw reaches the floor from a tall seat. Only the shaft grows:
        /// claw and handle keep their size.</summary>
        void GrowTelescope(float more)
        {
            if (kind != Kind.Grabber || !canExtend || more <= 0f) return;
            float g = length * GrabberGripF;
            float cap = (g + ExtMax) * MaxReachStretch - g;
            extMax = Mathf.Min(cap, extMax + more);
            gripMax = g + extMax;
        }

        // reach stretch by deformation (poles and the lance, Nov 8 follow-up 4: the uniformly scaled lance stood up to
        // 0.4 m taller above the knight's hand at rest): a per-rig copy of each stick mesh is stretched along the stick
        // between stretchFoot and stretchCut (just under the lowest hold); everything above the cut (grip, guard, broom
        // head) only moves up, so it keeps its size and its height above the hand, and the tip end keeps its shape.
        const float StretchFootY = 0.08f;
        // the pointer's glove and cuff fill its lowest ~20% (measured on the Tripo mesh: radius 0.11-0.064 L there, shaft
        // 0.03 L; the procedural cuff tops out at 0.183 m): its stretch starts above them so the glove keeps its shape
        const float PointerFootF = 0.21f;
        float stretchFoot;               // vis-space bottom of the stretched band (fixed when the stretch is first set up)
        MeshFilter[] stretchMf; Mesh[] stretchSrc, stretchMesh;
        float stretchCut, stretchAdd;    // vis-space cut height, metres added below it so far
        /// <summary>Metres the reach fit added to the shaft below the hold by deformation (0 = none or scaled).</summary>
        public float ReachAdded => stretchAdd;

        bool StretchBelowHold(float add)
        {
            if (kind == Kind.Grabber || !visual || add <= 0f) return false;
            if (stretchMf == null)
            {
                var mfs = visual.GetComponentsInChildren<MeshFilter>(true);
                if (mfs.Length == 0) return false;
                foreach (var m in mfs) if (!m || !m.sharedMesh || !m.sharedMesh.isReadable) return false;
                HoldRange(out float dMin, out _);
                float cut = Mathf.Min(dMin * 0.9f, length * 0.8f);
                float foot = kind == Kind.Pointer ? Mathf.Max(StretchFootY, PointerFootF * length) : StretchFootY;
                if (cut < foot + 0.15f) return false;
                stretchCut = cut;
                stretchFoot = foot;
                stretchMf = mfs;
                stretchSrc = new Mesh[mfs.Length];
                stretchMesh = new Mesh[mfs.Length];
                for (int i = 0; i < mfs.Length; i++) stretchSrc[i] = mfs[i].sharedMesh;
            }
            stretchAdd += add;
            float y0 = stretchFoot, y1 = stretchCut, s = 1f + stretchAdd / (y1 - y0);
            var w2v = visual.worldToLocalMatrix;
            for (int i = 0; i < stretchMf.Length; i++)
            {
                var mf = stretchMf[i];
                if (!mf) continue;
                var src = stretchSrc[i];
                Matrix4x4 m = w2v * mf.transform.localToWorldMatrix, mi = m.inverse;
                var v = src.vertices;
                for (int k = 0; k < v.Length; k++)
                {
                    Vector3 p = m.MultiplyPoint3x4(v[k]);
                    if (p.y > y1) p.y += stretchAdd;
                    else if (p.y > y0) p.y = y0 + (p.y - y0) * s;
                    v[k] = mi.MultiplyPoint3x4(p);
                }
                if (!stretchMesh[i]) { stretchMesh[i] = Object.Instantiate(src); stretchMesh[i].name = src.name + "_reach"; }
                stretchMesh[i].vertices = v;
                stretchMesh[i].RecalculateBounds();
                mf.sharedMesh = stretchMesh[i];
            }
            return true;
        }

        /// <summary>Puts the original stick meshes back (ClearCaches re-fit, destroy).</summary>
        void UndoStretch()
        {
            if (stretchMf == null) return;
            for (int i = 0; i < stretchMf.Length; i++)
            {
                if (stretchMf[i]) stretchMf[i].sharedMesh = stretchSrc[i];
                if (stretchMesh[i]) Object.Destroy(stretchMesh[i]);
            }
            stretchMf = null; stretchSrc = stretchMesh = null; stretchAdd = 0f;
        }

        /// <summary>Lengthens the stick by factor f: the shaft below the hold is stretched (StretchBelowHold) when the
        /// meshes allow it, else length, grip range, visual about its tip and clearance radius scale together.</summary>
        void ScaleReach(float f)
        {
            if (f <= 1.0001f || !visual) return;
            if ((stretchMf != null || Mathf.Abs(reachScale - 1f) < 1e-4f) && StretchBelowHold((f - 1f) * length))
            {
                float add = (f - 1f) * length;
                reachScale *= f;
                length += add; gripMin += add; gripMax += add;
                return;
            }
            reachScale *= f;
            length *= f; gripMin *= f; gripMax *= f;
            // longer along the shaft (the visual's +Y), only sqrt(f) thicker: a longer pole, not a bigger one (the lance's
            // guard and the broom head would otherwise grow with it)
            float t = Mathf.Sqrt(f);
            visual.localScale = Vector3.Scale(visual.localScale, new Vector3(t, f, t));
        }

        void HoldRange(out float dMin, out float dMax)
        {
            if (kind == Kind.Grabber && canExtend)
            {
                float g = length * GrabberGripF;
                dMin = g + ExtMin; dMax = g + extMax;
            }
            else
            {
                dMax = gripMax;
                dMin = kind == Kind.Lance ? gripMin : Mathf.Min(length * RestGripMinF, dMax);
            }
        }

        /// <summary>Rest shaft shape for a grip h above the tip: dz = how far the tip sits behind the grip (lean; negative
        /// = in front), t = how far it sits out from it (tilt), d = the hold distance. When the shortest hold is longer
        /// than that, the tip moves further away along the same floor direction so the hold fits.</summary>
        static void ShapeFor(float leanDeg, float tiltDeg, float h, float dMin, out float dz, out float t, out float d)
        {
            dz = h * Mathf.Tan(Mathf.Clamp(leanDeg, -75f, 75f) * Mathf.Deg2Rad);
            t = h * Mathf.Tan(Mathf.Clamp(tiltDeg, -60f, 60f) * Mathf.Deg2Rad);
            d = Mathf.Sqrt(h * h + dz * dz + t * t);
            if (d < dMin)
            {
                float need = Mathf.Sqrt(Mathf.Max(0f, dMin * dMin - h * h));
                float hz = Mathf.Sqrt(dz * dz + t * t);
                if (hz > 1e-3f) { float k = need / hz; dz *= k; t *= k; }
                else dz = need;
                d = Mathf.Sqrt(h * h + dz * dz + t * t);
            }
        }

        /// <summary>Tip of a rest shape for the grip at hand (tip on the floor, h below the hand). A hold longer than
        /// dMax (tall seat) hangs the tip off the floor along the same line; hang = how high (m).</summary>
        void RestTip(Vector3 hand, float h, float lean, float tilt, float dMin, float dMax, out Vector3 tip, out float d, out float hang, out float dz, out float t)
        {
            ShapeFor(lean, tilt, h, dMin, out dz, out t, out d);
            tip = hand - Vector3.up * h - ff * dz + frs * t;
            hang = 0f;
            if (d > dMax)
            {
                Vector3 ax = (hand - tip) / d;
                tip = hand - ax * dMax;
                hang = (d - dMax) * h / d;
                d = dMax;
            }
        }

        /// <summary>Search cost of a rest shape (see the RestXxxCost knobs). Leaves the samples of that shape in sU/sN/sW.</summary>
        float RestCost(Vector3 hand, float xH, float h, float dMin, float dMax, float r, float lean, float tilt)
        {
            RestTip(hand, h, lean, tilt, dMin, dMax, out Vector3 tip, out float d, out float hang, out _, out _);
            SampleShaft(tip, hand, StickLenFor(d) / Mathf.Max(0.1f, d), r, true);
            float xT = Lat(tip);
            float v = Viol(xT, xH);
            float f = Viol(xT, xH, true);
            float c = RestTiltCost * Mathf.Abs(tilt - RestTiltDeg) + RestLeanCost * Mathf.Abs(lean - RestLeanDeg) + RestHangCost * hang;
            if (!float.IsNegativeInfinity(v))
                c += RestReachCost * Mathf.Max(0f, v) + RestClipCost * Mathf.Max(0f, v - RestSlack - rollRoom);
            if (!float.IsNegativeInfinity(f)) c += RestFrontCost * Mathf.Max(0f, f);
            return c;
        }

        /// <summary>Lean / tilt steps of MenuPropSolve, and its grip offset step (m).</summary>
        public static int MenuPropSteps = 12;
        public static float MenuPropOffStep = 0.015f;
        /// <summary>Most rider / chair sample points MenuPropSolve tests (each set is evenly thinned to this).</summary>
        public static int MenuPropMaxPts = 6000;
        /// <summary>Menu prop: the stick keeps this far (m) beyond the head's radius from the head centre, softly (cost
        /// MenuFaceCost per metre short): a broom head or lance bulb standing in front of the face hides it.</summary>
        public static float MenuFaceClear = 0.15f, MenuFaceCost = 10f;
        /// <summary>Menu prop: a stick further than MenuHoldReach (m) from the palm is not in the fist, so it must lean on
        /// something: some rider or chair point within MenuPropTouch (m) beyond its clearance (no stick standing alone).</summary>
        public static float MenuHoldReach = 0.06f, MenuPropTouch = 0.03f;
        /// <summary>Menu prop: when no shape within MenuGripSlack is clear (The Sports Crashout on the bar stool: elbows
        /// out over the knees), a second pass allows the stick this far (m) out from the palm.</summary>
        public static float MenuGripSlackWide = 0.45f;

        static readonly List<Vector3> propPts = new List<Vector3>();
        static readonly List<float> propPad = new List<float>();   // extra clearance per point (the head moves: MenuHeadMargin)
        /// <summary>Menu prop: extra clearance (m) around the head's vertices. The menu idle turns and tilts the head (up to
        /// ~18 deg, CharacterDefinition.menuLookDeg) while the stick stays frozen beside the planted hand.</summary>
        public static float MenuHeadMargin = 0.07f;
        static Mesh propBake;
        // uniform hash grid over propPts (counting sort): cell size gCell, gN cells per axis from gOrigin
        static int[] gStart, gIdx, gStamp;
        static int gQuery, gN;
        static Vector3 gOrigin;
        static float gCell;
        Vector3 propHeadC; float propHeadR; bool propHasHead;
        static Vector3[] propShapes;     // (lean, tilt, shape cost) candidates of MenuPropSolve
        static readonly System.Comparison<Vector3> ByShapeCost = (a, b) => a.z.CompareTo(b.z);

        /// <summary>
        /// Menu preview rest (Nov 9): the menu keeps every rider's modelled hands, ON a knee (Big Dave, The Agent, the
        /// knight...) or a hip (Ms. Chalk), and the mesh welds them there. The lateral search (RestPose) needs the whole
        /// shaft outside the rider's widest extent at each height - knees, elbows, the star base - so held in the palm the
        /// shaft ran through the thigh under it, and with a wide grip slack the stick stood 17-30 cm off the hand. This
        /// tests real geometry instead: the rider skin as it is posed now (baked) and the chair's meshes, against the whole
        /// stick with its measured thickness per section (MeasureSections + MenuRestClearance). Of the shapes with nothing
        /// inside, it keeps the one whose shaft passes closest to the palm (the stick held at the outer edge of the resting
        /// hand, leaning against the leg), then the gentlest lean / tilt, with the top kept off the face (MenuFaceClear).
        /// The fingers (HandFingerR around the palm) and the stick forearm near the hand are the hold itself and are not
        /// tested. Runs once per preview (the shape is then frozen); a hash grid keeps it to a few ms.
        /// </summary>
        bool MenuPropSolve(Vector3 hand, float h, float dMin, float dMax, float r, out float lean, out float tilt, out float off)
        {
            lean = leanSm; tilt = tiltSm; off = 0f;
            var smr = rig && rig.characterVisual ? rig.characterVisual.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (!smr || !smr.sharedMesh) return false;
            propPts.Clear(); propPad.Clear();
            const float HandFingerR = 0.05f, ForearmR = 0.14f, Reach = 2.2f;
            // rider: baked skin, minus the fist and the stick forearm near it
            if (!propBake) propBake = new Mesh { name = "OCC_PropBake", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            smr.BakeMesh(propBake, true);
            var bv = propBake.vertices;
            var bwt = smr.sharedMesh.boneWeights;
            var bones = smr.bones;
            int armIdx = -1, headIdx = -1;
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i]) continue;
                if (bones[i].name == (rightHanded ? "ArmR" : "ArmL")) armIdx = i;
                if (bones[i].name == "Head") headIdx = i;
            }
            var m = smr.transform.localToWorldMatrix; // BakeMesh(useScale: true) is in the renderer's full local space (measured Nov 9: 0.5 mm vs the CPU skin)
            int st = Mathf.Max(1, bv.Length / Mathf.Max(100, MenuPropMaxPts));
            Bounds hb = default; propHasHead = false;
            for (int i = 0; i < bv.Length; i += st)
            {
                Vector3 p = m.MultiplyPoint3x4(bv[i]);
                bool isHead = headIdx >= 0 && i < bwt.Length && bwt[i].boneIndex0 == headIdx && bwt[i].weight0 >= 0.5f;
                if (isHead)
                {
                    if (!propHasHead) { hb = new Bounds(p, Vector3.zero); propHasHead = true; } else hb.Encapsulate(p);
                }
                float dh = (p - hand).sqrMagnitude;
                if (dh > Reach * Reach || dh < HandFingerR * HandFingerR) continue;
                if (dh < ForearmR * ForearmR && armIdx >= 0 && i < bwt.Length)
                {
                    var b = bwt[i];
                    float wa = (b.boneIndex0 == armIdx ? b.weight0 : 0f) + (b.boneIndex1 == armIdx ? b.weight1 : 0f)
                             + (b.boneIndex2 == armIdx ? b.weight2 : 0f) + (b.boneIndex3 == armIdx ? b.weight3 : 0f);
                    if (wa >= 0.5f) continue;
                }
                propPts.Add(p); propPad.Add(isHead ? Mathf.Max(0f, MenuHeadMargin) : 0f);
            }
            if (propHasHead) { propHeadC = hb.center; propHeadR = 0.5f * Mathf.Max(hb.size.x, Mathf.Max(hb.size.y, hb.size.z)); }
            int riderN = propPts.Count;
            // chair: every readable mesh of the chair visual (not the rider, not this stick)
            if (rig.visualRoot)
            {
                var mfs = rig.visualRoot.GetComponentsInChildren<MeshFilter>();
                int total = 0;
                foreach (var mf in mfs) if (PropUsable(mf)) total += mf.sharedMesh.vertexCount;
                int cst = Mathf.Max(1, total / Mathf.Max(100, MenuPropMaxPts));
                foreach (var mf in mfs)
                {
                    if (!PropUsable(mf)) continue;
                    var v = mf.sharedMesh.vertices; var t = mf.transform;
                    for (int i = 0; i < v.Length; i += cst)
                    {
                        Vector3 p = t.TransformPoint(v[i]);
                        if ((p - hand).sqrMagnitude <= Reach * Reach) { propPts.Add(p); propPad.Add(0f); }
                    }
                }
            }
            if (propPts.Count == 0) return false;

            // the stick's real thickness per section, measured on the shown visual (tip at its origin, shaft along +Y)
            float clr = Mathf.Max(0f, MenuRestClearance);
            float secLen = 0f;
            propSec = visual ? MeasureSections(visual, visual.position, visual.up.normalized, SectionBins, out secLen) : null;
            float maxR = r;
            if (propSec != null)
            {
                bool any = false; float mx = 0f;
                foreach (var x in propSec) { if (x > 0f) any = true; mx = Mathf.Max(mx, x); }
                if (!any) propSec = null;
                else { for (int k = 0; k < propSec.Length; k++) propSec[k] += clr; maxR = mx; }
            }
            float rr = r + clr;
            BuildGrid(hand, Reach, Mathf.Max(0.1f, 2f * (maxR + clr + Mathf.Max(0f, MenuHeadMargin))));

            int n = Mathf.Max(3, MenuPropSteps);
            float lo = RestLeanMinDeg, hi = Mathf.Max(RestLeanMinDeg, RestLeanMaxDeg);
            float tlo = RestTiltMinDeg, thi = Mathf.Max(RestTiltMinDeg, RestTiltMaxDeg);
            float offMax = Mathf.Max(0f, MenuGripSlack), step = Mathf.Max(0.005f, MenuPropOffStep);
            float faceNeed = propHeadR + Mathf.Max(0f, MenuFaceClear);
            float bestScore = float.PositiveInfinity, bestInScore = float.PositiveInfinity; int bestIn = int.MaxValue; bool found = false;
            // shapes cheapest first, so the first clear one prunes most of the rest
            if (propShapes == null || propShapes.Length != n * n) propShapes = new Vector3[n * n];
            int ns = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float le = Mathf.Lerp(lo, hi, i / (float)(n - 1)), ti = Mathf.Lerp(tlo, thi, j / (float)(n - 1));
                    propShapes[ns++] = new Vector3(le, ti, RestTiltCost * Mathf.Abs(ti - RestTiltDeg) + RestLeanCost * Mathf.Abs(le - RestLeanDeg));
                }
            System.Array.Sort(propShapes, ByShapeCost);
            // pass 0 within MenuGripSlack; only if nothing there is clear, pass 1 further out (to MenuGripSlackWide)
            for (int pass = 0; pass < 2 && !found; pass++)
            {
                float oFrom = pass == 0 ? 0f : offMax + step;
                float oTo = pass == 0 ? offMax : Mathf.Max(offMax, MenuGripSlackWide);
                bestIn = int.MaxValue; bestInScore = float.PositiveInfinity;
            for (int si = 0; si < ns; si++)
                {
                    float le = propShapes[si].x, ti = propShapes[si].y;
                    if (found && propShapes[si].z >= bestScore) break;
                    RestTip(hand, h, le, ti, dMin, dMax, out Vector3 tip0, out float d, out float hang, out _, out _);
                    // the whole visual: a broom head or lance bulb reaches past the nominal length
                    float len = Mathf.Max(StickLenFor(d), secLen);
                    Vector3 ax = (hand - tip0) / Mathf.Max(0.01f, d);
                    float shape = propShapes[si].z + RestHangCost * hang;
                    for (float o = oFrom; o <= oTo + 1e-4f; o += step)
                    {
                        if (found && o + shape >= bestScore) break; // the face term is >= 0: nothing further out can win
                        Vector3 tip = tip0 + frs * o;
                        float face = 0f;
                        if (propHasHead)
                        {
                            Vector3 dc = propHeadC - tip;
                            float tc = Mathf.Clamp(Vector3.Dot(dc, ax), 0f, len);
                            face = MenuFaceCost * Mathf.Max(0f, faceNeed - (dc - ax * tc).magnitude);
                        }
                        float score = o + shape + face;
                        if (found && score >= bestScore) continue;
                        int inside = CountInside(tip, ax, len, rr * rr, 1); // clear or not: an unclear search falls back to the lateral rest anyway
                        if (inside == 0 && o > MenuHoldReach && !Touches(tip, ax, len, Mathf.Max(0.005f, MenuPropTouch))) continue; // would stand alone
                        if (inside == 0) { found = true; bestScore = score; bestIn = 0; lean = le; tilt = ti; off = o; continue; }
                        if (!found && (inside < bestIn || (inside == bestIn && score < bestInScore)))
                        { bestIn = inside; bestInScore = score; lean = le; tilt = ti; off = o; }
                    }
                }
            }
            menuPropInside = found ? 0 : bestIn;
            // nothing clear within MenuGripSlack: keep the lateral search's shape rather than a least-bad one through the body
            if (!found)
            {
#if UNITY_EDITOR
                if (LogStick) Debug.LogWarning("[OCC stick] " + Who() + ": menu prop found no clear shape (least " + bestIn + " samples inside); lateral rest kept");
#endif
                return false;
            }
#if UNITY_EDITOR
            if (LogStick) Debug.Log(string.Format("[OCC stick] {0}: menu prop {1} lean {2:0} tilt {3:0} grip {4:0.000} m out ({5} rider + {6} chair samples{7})",
                Who(), found ? "clear" : "LEAST INSIDE", lean, tilt, off, riderN, propPts.Count - riderN, found ? "" : ", " + bestIn + " inside"));
#endif
            return true;
        }

        /// <summary>Counting-sort hash grid of propPts (cell size cell, a cube of +-reach around c).</summary>
        static void BuildGrid(Vector3 c, float reach, float cell)
        {
            gCell = cell;
            gN = Mathf.Clamp(Mathf.CeilToInt(2f * reach / cell) + 1, 1, 96);
            gOrigin = c - Vector3.one * reach;
            int cells = gN * gN * gN;
            if (gStart == null || gStart.Length < cells + 1) { gStart = new int[cells + 1]; gStamp = new int[cells]; }
            System.Array.Clear(gStart, 0, cells + 1);
            if (gIdx == null || gIdx.Length < propPts.Count) gIdx = new int[Mathf.Max(propPts.Count, 1024)];
            var cellOf = new int[propPts.Count];
            for (int i = 0; i < propPts.Count; i++) { int k = CellOf(propPts[i]); cellOf[i] = k; if (k >= 0) gStart[k + 1]++; }
            for (int k = 0; k < cells; k++) gStart[k + 1] += gStart[k];
            var fill = new int[cells];
            System.Array.Copy(gStart, fill, cells);
            for (int i = 0; i < propPts.Count; i++) if (cellOf[i] >= 0) gIdx[fill[cellOf[i]]++] = i;
            System.Array.Clear(gStamp, 0, cells);
            gQuery = 0;
        }

        static int CellOf(Vector3 p)
        {
            Vector3 q = (p - gOrigin) / gCell;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z);
            if (x < 0 || y < 0 || z < 0 || x >= gN || y >= gN || z >= gN) return -1;
            return (z * gN + y) * gN + x;
        }

        /// <summary>Whether any propPts point lies within band (m) outside the stick's clearance surface (it leans on it).</summary>
        bool Touches(Vector3 tip, Vector3 ax, float len, float band)
        {
            var sec = propSec;
            int nb = sec != null ? sec.Length : 0;
            if (gStart == null) return false;
            if (++gQuery == int.MaxValue) { System.Array.Clear(gStamp, 0, gStamp.Length); gQuery = 1; }
            float r0 = Mathf.Max(0.02f, StickRadius + MenuRestClearance);
            int steps = Mathf.CeilToInt(len / gCell);
            for (int s = 0; s <= steps; s++)
            {
                Vector3 q = (tip + ax * Mathf.Min(len, s * gCell) - gOrigin) / gCell;
                int cx = Mathf.FloorToInt(q.x), cy = Mathf.FloorToInt(q.y), cz = Mathf.FloorToInt(q.z);
                for (int z = cz - 1; z <= cz + 1; z++)
                {
                    if (z < 0 || z >= gN) continue;
                    for (int y = cy - 1; y <= cy + 1; y++)
                    {
                        if (y < 0 || y >= gN) continue;
                        for (int x = cx - 1; x <= cx + 1; x++)
                        {
                            if (x < 0 || x >= gN) continue;
                            int k = (z * gN + y) * gN + x;
                            if (gStamp[k] == gQuery) continue;
                            gStamp[k] = gQuery;
                            for (int e = gStart[k]; e < gStart[k + 1]; e++)
                            {
                                int pi = gIdx[e];
                                Vector3 d = propPts[pi] - tip;
                                float t = Mathf.Clamp(Vector3.Dot(d, ax), 0f, len);
                                float rs = (nb > 0 ? sec[Mathf.Clamp(Mathf.FloorToInt(t / Mathf.Max(0.01f, len) * nb), 0, nb - 1)] : r0) + propPad[pi] + band;
                                if ((d - ax * t).sqrMagnitude < rs * rs) return true;
                            }
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>Points of propPts inside the stick tip + ax * [0, len] (per-section radius propSec, else sqrt(rr2));
        /// stops counting at cap. Walks the grid cells along the segment (cell >= the stick's diameter).</summary>
        int CountInside(Vector3 tip, Vector3 ax, float len, float rr2, int cap)
        {
            int c = 0;
            var sec = propSec;
            int nb = sec != null ? sec.Length : 0;
            if (gStart == null) return 0;
            if (++gQuery == int.MaxValue) { System.Array.Clear(gStamp, 0, gStamp.Length); gQuery = 1; }
            float stepT = gCell; // a point within half a cell of the axis is then within 0.71 cell of a sample: +-1 cell covers it
            int steps = Mathf.CeilToInt(len / stepT);
            for (int s = steps; s >= 0; s--) // from the top: hits are mostly at the knee / hip under the hand
            {
                Vector3 q = (tip + ax * Mathf.Min(len, s * stepT) - gOrigin) / gCell;
                int cx = Mathf.FloorToInt(q.x), cy = Mathf.FloorToInt(q.y), cz = Mathf.FloorToInt(q.z);
                for (int z = cz - 1; z <= cz + 1; z++)
                {
                    if (z < 0 || z >= gN) continue;
                    for (int y = cy - 1; y <= cy + 1; y++)
                    {
                        if (y < 0 || y >= gN) continue;
                        for (int x = cx - 1; x <= cx + 1; x++)
                        {
                            if (x < 0 || x >= gN) continue;
                            int k = (z * gN + y) * gN + x;
                            if (gStamp[k] == gQuery) continue;
                            gStamp[k] = gQuery;
                            for (int e = gStart[k]; e < gStart[k + 1]; e++)
                            {
                                int pi = gIdx[e];
                                Vector3 d = propPts[pi] - tip;
                                float t = Mathf.Clamp(Vector3.Dot(d, ax), 0f, len);
                                float rs = nb > 0 ? sec[Mathf.Clamp(Mathf.FloorToInt(t / Mathf.Max(0.01f, len) * nb), 0, nb - 1)] : Mathf.Sqrt(rr2);
                                rs += propPad[pi];
                                float lim = rs * rs;
                                if ((d - ax * t).sqrMagnitude < lim && ++c >= cap) return c;
                            }
                        }
                    }
                }
            }
            return c;
        }

        /// <summary>Editor diagnostics for MenuPropSolve: re-solves now (without applying) and counts the samples inside
        /// the stick as it is actually shown (visual tip and axis) and as the solve would place it.</summary>
        public string DebugProp()
        {
            var crigD = rig && rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
            if (!crigD || !visual) return "no rig";
            SetFrame(rightHanded);
            Vector3 hand = crigD.HandWorld(rightHanded);
            float r = StickRadius;
            float floorY = FloorY(hand - ff * restDz + frs * restT, fo, hand.y);
            float h = Mathf.Max(0.05f, hand.y - (floorY + RestTipLift));
            HoldRange(out float dMin, out float dMax);
            bool ok = MenuPropSolve(hand, h, dMin, dMax, r, out float l, out float t, out float o);
            RestTip(hand, h, l, t, dMin, dMax, out Vector3 tip0, out float d, out _, out _, out _);
            Vector3 ax = (hand - tip0) / Mathf.Max(0.01f, d);
            float rr = r + Mathf.Max(0f, MenuRestClearance);
            int inSolve = CountInside(tip0 + frs * o, ax, StickLenFor(d), rr * rr, int.MaxValue);
            int inShown = CountInside(visual.position, visual.up, StickLenFor(d), rr * rr, int.MaxValue);
            return "solve ok " + ok + " lean " + l.ToString("0") + " tilt " + t.ToString("0") + " off " + o.ToString("0.000") + " pts " + propPts.Count
                 + " | current leanSm " + leanSm.ToString("0") + " tiltSm " + tiltSm.ToString("0") + " gripOff " + restGripOff.ToString("0.000") + " menuProp " + menuProp
                 + " | inside solve " + inSolve + " shown " + inShown + " | tip solve " + (tip0 + frs * o).ToString("F2") + " shown " + visual.position.ToString("F2")
                 + " axis solve " + ax.ToString("F2") + " shown " + visual.up.ToString("F2") + " hand " + hand.ToString("F2");
        }

        /// <summary>The stick's real thickness along its length: the largest distance of its mesh vertices from the axis
        /// (tip + axis * t) in each of bins equal sections of the measured length (returned). The single StickRadius /
        /// widest-part radius overstates a thin shaft beside a knee by the claw, guard or broom head width.</summary>
        public static float[] MeasureSections(Transform vis, Vector3 tip, Vector3 axis, int bins, out float length)
        {
            length = 0f;
            var r = new float[Mathf.Max(1, bins)];
            if (!vis) return r;
            var mfs = vis.GetComponentsInChildren<MeshFilter>();
            var tmp = new List<Vector2>();
            foreach (var mf in mfs)
            {
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable || !mf.gameObject.activeInHierarchy) continue;
                var v = mf.sharedMesh.vertices; var t = mf.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 d = t.TransformPoint(v[i]) - tip;
                    float a = Vector3.Dot(d, axis);
                    tmp.Add(new Vector2(a, (d - axis * a).magnitude));
                    if (a > length) length = a;
                }
            }
            if (length <= 1e-3f) return r;
            foreach (var p in tmp)
            {
                int b = Mathf.Clamp(Mathf.FloorToInt(p.x / length * r.Length), 0, r.Length - 1);
                if (p.y > r[b]) r[b] = p.y;
            }
            return r;
        }

        public static int SectionBins = 24;
        float[] propSec;

        bool PropUsable(MeshFilter mf) => mf && mf.sharedMesh && mf.sharedMesh.isReadable
            && !(rig.characterVisual && mf.transform.IsChildOf(rig.characterVisual)) && !(visual && mf.transform.IsChildOf(visual));


        /// <summary>
        /// Resting at the stick side, like a gondolier leaning on a pole: the grip in the stick hand, the tip just off
        /// the floor. Searches (every SearchEvery frames, then smoothed) the forward lean and the sideways tilt with
        /// the least clearance violation (see RestCost) with the grip held at the palm. The stick never leaves the
        /// hand for clearance: the grip may sit at most GripSlack outward of the palm, and the returned line (the
        /// grip lateral this shape would need to be fully clear) is only a trim target for the arm roll.
        /// </summary>
        float RestPose(Vector3 hand, float dt, out Vector3 grip, out Vector3 tip)
        {
            float xH = Lat(hand);
            float r = StickRadius;
            float floorY = FloorY(hand - ff * restDz + frs * restT, fo, hand.y);
            float tipY = floorY + RestTipLift;
            float h = Mathf.Max(0.05f, hand.y - tipY);
            HoldRange(out float dMin, out float dMax);

            // menu preview: the hand is planted, so once settled the stick keeps its shape and grip offset and simply rides
            // with the hand and the seat (re-solving every frame against the swaying body swung some sticks ~1 m)
            // menu preview: once the reach is fitted, one exact 3D solve (MenuPropSolve) replaces the search and freezes
            if (MenuStill && MenuProp3D && !menuSolved && reachFitted && restInit)
            {
                menuSolved = true;
                if (MenuPropSolve(hand, h, dMin, dMax, r, out float pl, out float pt, out float po))
                {
                    menuProp = true;
                    leanT = leanSm = pl; tiltT = tiltSm = pt;
                    menuGripOff = po; restLineSm = xH + po;
                }
            }
            if (!MenuStill) menuProp = false;
            bool menuFrozen = menuProp || (MenuArmStill && rig && !rig.motor && debugPhase < 0f && restInit && Time.time - attachTime > MenuShapeSettle);
            if (!menuFrozen && (!restInit || (Time.frameCount + searchSlot) % SearchEvery == 0))
            {
                float best = float.PositiveInfinity, bl = RestLeanDeg, bt = RestTiltDeg;
                float lo = RestLeanMinDeg, hi = Mathf.Max(RestLeanMinDeg, RestLeanMaxDeg);
                float tlo = RestTiltMinDeg, thi = Mathf.Max(RestTiltMinDeg, RestTiltMaxDeg);
                for (int i = 0; i <= NLean; i++)
                {
                    for (int j = 0; j <= NTilt; j++)
                    {
                        // i == NLean / j == NTilt: the preferred lean / tilt itself
                        float lean = i < NLean ? Mathf.Lerp(lo, hi, i / (float)(NLean - 1)) : Mathf.Clamp(RestLeanDeg, lo, hi);
                        float tilt = j < NTilt ? Mathf.Lerp(tlo, thi, j / (float)(NTilt - 1)) : Mathf.Clamp(RestTiltDeg, tlo, thi);
                        float c = RestCost(hand, xH, h, dMin, dMax, r, lean, tilt);
                        if (c < best) { best = c; bl = lean; bt = tilt; }
                    }
                }
                // hysteresis: keep the current target unless the new one is clearly better (no flicking between shapes)
                float cur = restInit ? RestCost(hand, xH, h, dMin, dMax, r, leanT, tiltT) : float.PositiveInfinity;
                // (menu preview: a much wider margin. Two shapes of nearly equal cost made the knight's lance swing ~0.7 m
                // between them every 3.5 s as the seat's idle sway crossed zero, menu audit Nov 8)
                float hyst = MenuArmStill && rig && !rig.motor && debugPhase < 0f ? MenuShapeHysteresis : 0.005f;
                if (!restInit || best < cur - hyst) { leanT = bl; tiltT = bt; }
            }
            if (!restInit || dt <= 0f) { leanSm = leanT; tiltSm = tiltT; }
            else
            {
                float k = 1f - Mathf.Exp(-ShapeResponse * dt);
                leanSm += (leanT - leanSm) * k;
                tiltSm += (tiltT - tiltSm) * k;
            }

            // exact clearance of the smoothed shape (continuous in the shape, so the stick glides instead of snapping)
            RestTip(hand, h, leanSm, tiltSm, dMin, dMax, out tip, out float d, out _, out float dzS, out float tS);
            SampleShaft(tip, hand, StickLenFor(d) / Mathf.Max(0.1f, d), r, true);
            float xT = Lat(tip);
            float v = Viol(xT, xH);
            restFront = Viol(xT, xH, true);
            // nothing in the way: the line relaxes inside the hand (the roll trim then returns to 0)
            float line = float.IsNegativeInfinity(v) ? xH - 0.5f : xH + v;
            if (!restInit || dt <= 0f) restLineSm = line;
            else if (!menuFrozen)
            {
                float k = 1f - Mathf.Exp(-(line > restLineSm ? 2.5f : 1f) * LineResponse * dt);
                restLineSm += (line - restLineSm) * k;
            }
            restInit = true;

            float gOff = Mathf.Clamp(restLineSm - xH, 0f, Mathf.Max(0f, RestSlack));
            if (menuFrozen) gOff = menuGripOff; else menuGripOff = gOff;
            grip = hand + frs * gOff;
            tip += frs * gOff;
            restGripOff = gOff;
            restResidual = float.IsNegativeInfinity(v) ? 0f : Mathf.Max(0f, v - gOff);
            restDz = dzS; restT = tS;
            return restLineSm;
        }

        /// <summary>
        /// Stroke pose at phase s, a punt off the floor (Nov 8: "the stick needs to push off the ground"):
        ///  * plant (StartStroke): the tip's world point on the floor beside the knee (ZPlantFwd; ZFront when the knee,
        ///    a caster or the base pushes the line out there), on a lateral line (strokeX) that clears the chair and the
        ///    rider over the whole pinned range, never closer to the hand than the shortest hold and, where the floor
        ///    can be reached at all, moved back toward the hand until it is inside the longest hold (else logged once);
        ///  * drive (pinned): the tip IS that world point every frame. The chair rolls past it, the stick slides through
        ///    the fist (the hold length changes) and changes its angle, and the arm pitch follows the tip's chair-local z
        ///    at StrokeArmScale. No sweep, no clamps, no reach slide, no lateral re-push. The pin lets go when the plant
        ///    falls behind ZPinBack, drifts PinLatSlack off the line (swivel yaw), comes within PinReachPad of the
        ///    longest hold (or inside the shortest), the shaft below the fist would need more than PinClearSlack extra
        ///    outward (or the part above it would swing that far in), or the drive phase ends. A knight's lance used as
        ///    a push stick has the shortest hold, so it lets go earliest. Recovery starts from the release point
        ///    clamped to the pin's limits;
        ///  * recovery (release .. 1): from the release point and phase the tip lifts in an arc (LiftMax) back to the
        ///    plant line;
        ///  * ready (s >= 1): on the plant line, ReadyLift off the floor while the chair coasts with no push pending
        ///    (a planted tip would skid along at chair speed), on the floor at a standstill or with the next push due.
        /// A preview rider (no motor) never moves, so its pin emulates the chair rolling past (the old 0.62 m schedule)
        /// to give the debugPhase / Lineup poses a drive. Outside the pin the grip is the hand (at most GripSlack out),
        /// the tip is pushed out wherever the shaft below the hand would cut the chair or the rider and kept in where
        /// the part above the hand would swing into the head. line = the grip lateral the actual shaft needs to be
        /// fully clear (arm-roll trim target). Floor height comes from a raycast.
        /// </summary>
        void StrokePose(float s, float dt, Vector3 hand, bool preview, bool pushPending, float chairSpeed,
                        out Vector3 grip, out Vector3 tip, out float armPitch, out float line)
        {
            float xH = Lat(hand), zH = Fwd(hand);
            float r = StickRadius;
            HoldRange(out float hMin, out float hMax);
            float reachP = ArmReachEff * StrokeArmScale, pullP = ArmPullEff * StrokeArmScale;
            // any stroke pose without this stroke's plant (holding push before the first accepted push, after GO, a
            // joust toggle, airborne...) measures one first, so the ready tip never sits under the seat; a phase that
            // runs backwards without a new push (a preview's debugPhase moved back) re-plants too
            if (!hasPlant || s + 1e-4f < lastS) needPlant = true;
            lastS = s;
            if (s >= 1f) tipFull = false; // stroke over: w is 1 by now (strokeDur >= 0.3 s > the 0.125 s ramp)

            // the ready tip leaves the floor while the chair coasts (it would otherwise skid along at chair speed)
            // (also while the next push is pending: between the stroke end and the next accepted push the tip used to
            // sit on the floor and skid ~0.2 s per cycle; the plant then taps down from ReadyLift, like a punt pole)
            float liftT = chairSpeed > ReadyLiftSpeed ? ReadyLift : 0f;
            readyLift = dt > 0f ? Mathf.MoveTowards(readyLift, liftT, ReadyLiftRate * dt) : liftT;

            if (needPlant)
            {
                float fy = FloorY(fo + frs * xH + ff * ZPlantFwd, fo, hand.y);
                // this stroke's line: no further in than the hand, and far enough out that the shaft from the hand
                // down to the floor clears the chair and the rider over the whole pinned range (the chair rolls past a
                // fixed floor point, so every chair-local z from the plant back to ZPinBack is passed)
                float lo = xH;
                for (int i = 0; i < PlantScanN; i++)
                    lo = Mathf.Max(lo, PlantLo(hand, xH, Mathf.Lerp(ZFront, ZPinBack, i / (float)(PlantScanN - 1)), fy, r));
                // beside the knee (more pinned travel) unless something there would push the line further out
                float loF = Mathf.Max(xH, PlantLo(hand, xH, ZPlantFwd, fy, r));
                if (loF > lo + PinClearSlack) plantZ = ZFront;
                else { plantZ = ZPlantFwd; lo = Mathf.Max(lo, loF); }
                strokeX = lo;
                float zSel = plantZ; // the clearance-scanned plant: the reach fit below never moves it further forward
                // never closer to the hand than the shortest hold (the grabber's telescope, the lance stick below its
                // guard): PlaceHeld would otherwise slide the tip off the plant. Further back only shortens the pin.
                float h = hand.y - fy, dx = strokeX - xH, dzP = plantZ - zH, needD = hMin + PinHoldPad + Mathf.Max(0f, StrokeGripSlack); // the grip sits up to StrokeGripSlack toward the plant: keep the GRIP past the shortest hold
                float side2 = h * h + dx * dx;
                if (side2 + dzP * dzP < needD * needD)
                    plantZ = zH - Mathf.Sqrt(Mathf.Max(0f, needD * needD - side2));
                // ...and never so far from it that the pin would let go by reach on its first frame (a high hand with
                // a short longest hold: the lance stick on a tall chair, a wide line). That stroke would be all
                // recovery arc and never touch the floor. The margin covers the grip's GripSlack offset from the hand.
                float maxD = hMax - PinReachPad - PinHoldPad;
                // reach is measured from the grip, which sits up to StrokeGripSlack out toward the line (the release test
                // uses the grip too): the knight's lance stick reached a hip-side plant only by that margin
                float dxR = Mathf.Max(0f, dx - Mathf.Clamp(dx, 0f, StrokeGripSlack));
                float side2R = h * h + dxR * dxR;
                if (maxD > needD)
                {
                    dzP = plantZ - zH;
                    if (side2R + dzP * dzP > maxD * maxD && zH > zSel + ForwardPlantMin)
                    {
                        // forward plant: a hand held far in front of the hip (The Agent's clipboard hand, 0.7-0.8 m
                        // forward) cannot reach a floor point beside the hip. Plant ahead, under the hand, where the
                        // floor is in reach, and let the chair roll over it; the line is re-scanned for that range.
                        float loFw = xH;
                        for (int i = 0; i < 3; i++)
                            loFw = Mathf.Max(loFw, PlantLo(hand, xH, zH + (1 - i) * ForwardPlantSpan, fy, r));
                        float dxF = loFw - xH, dxFR = Mathf.Max(0f, dxF - Mathf.Clamp(dxF, 0f, StrokeGripSlack));
                        float sideF = h * h + dxFR * dxFR;
                        if (sideF < maxD * maxD)
                        {
                            float qF = Mathf.Sqrt(maxD * maxD - sideF);
                            lo = Mathf.Max(lo, loFw);
                            strokeX = loFw; dx = dxF; side2 = h * h + dx * dx;
                            dxR = dxFR; side2R = sideF;
                            // under the hand (planted further ahead, the stick leans back and its top swings into the
                            // rider's face), but never closer than the shortest hold allows (the guard above)
                            plantZ = zH - Mathf.Sqrt(Mathf.Max(0f, needD * needD - side2));
                            zSel = plantZ;
                            dzP = plantZ - zH;
                        }
                    }
                    if (side2R + dzP * dzP > maxD * maxD)
                    {
                        if (side2R < maxD * maxD)
                        {
                            float q = Mathf.Sqrt(maxD * maxD - side2R);
                            // the floor is only in reach between zH - q and zH + q. The chair rolls forward, so the plant
                            // slides back through that window: plant at its FRONT edge (the back edge let go by reach on
                            // the next frame) when the line still clears the chair and rider there and in the middle
                            // never ahead of the hand (the top above the fist would lean into the face), never inside the
                            // shortest hold
                            float zFront = zH - Mathf.Sqrt(Mathf.Max(0f, needD * needD - side2));
                            float loW = Mathf.Max(PlantLo(hand, xH, zFront, fy, r), PlantLo(hand, xH, zH, fy, r));
                            if (zFront > zSel && loW <= strokeX + PinClearSlack)
                                plantZ = zFront;
                            else
                                plantZ = Mathf.Clamp(dzP >= 0f ? zH + q : zH - q, ZBack, zSel);
                            dzP = plantZ - zH;
                        }
                        if (side2R + dzP * dzP > maxD * maxD && reachGrows < 2)
                        {
                            // FitReach measured from the rest pose; this real plant needs more (a stool's wider line):
                            // lengthen to what it needs, within MaxReachStretch (the grabber telescopes further).
                            // Takes effect from the next stroke.
                            float needHold = Mathf.Sqrt(side2R + 0.35f * 0.35f) + PinReachPad + PinHoldPad;
                            if (kind == Kind.Grabber) GrowTelescope(needHold - hMax);
                            else if (reachScale < MaxReachStretch - 1e-3f)
                                ScaleReach(Mathf.Min(MaxReachStretch / reachScale, needHold / Mathf.Max(0.1f, hMax)));
                            reachGrows++;
                        }
                        if (side2R + dzP * dzP > maxD * maxD && LogStick && !reachLogged)
                        {
                            // once per stick (one string): the lead sees which combos cannot reach the floor
                            reachLogged = true;
                            Debug.Log(string.Format("[OCC stick] {0}: floor out of reach at the plant (hand {1:0.00} m above the floor, {2:0.00} m out of the line, longest hold {3:0.00} m): no pinned drive",
                                Who(), h, dx, hMax));
                        }
                    }
                }
                plantZ = Mathf.Max(plantZ, ZBack);
                tipMinSm = lo;
                plantWorld = fo + frs * strokeX + ff * plantZ;
                plantWorld.y = FloorY(plantWorld, fo, hand.y) + TipGroundPad;
                pinned = s < DriveEnd;
                pinDone = !pinned;
                if (pinned) tipFull = true;
                if (!pinned)
                {
                    // no drive left at this phase (push held before the first accepted push...): recover as if from a
                    // full drive, then wait ready on the plant line
                    relS = DriveEnd; relZ = ZBack; relX = strokeX; relPitch = pullP;
                }
                if (!hasPlant) strokeLineSm = float.NegativeInfinity;
                if (!hasPlant) zReadySm = plantZ;
                hasPlant = true;
                needPlant = false;
            }

            float gOff = float.IsNegativeInfinity(strokeLineSm) ? 0f : Mathf.Clamp(strokeLineSm - xH, 0f, Mathf.Max(0f, StrokeGripSlack));
            grip = hand + frs * gOff;
            float xG = xH + gOff;
            Vector3 p = plantWorld;
            armPitch = reachP;

            if (pinned)
            {
                if (preview)
                {
                    // a preview chair stands still: emulate it rolling past the plant (the old 0.62 m schedule)
                    float zE = Mathf.Lerp(plantZ, ZBack, Ease(Mathf.Clamp01(s / DriveEnd)));
                    Vector3 q = fo + frs * strokeX + ff * zE;
                    q.y = FloorY(q, fo, hand.y) + TipGroundPad;
                    plantWorld = q;
                }
                p = plantWorld;
                float zc = Fwd(p), xc = Lat(p);
                xTipSm = xc; xTipLive = true;
                float dist = Vector3.Distance(grip, p);
                float hd = Mathf.Max(0.1f, dist);
                SampleShaft(p, grip, StickLenFor(hd) / hd, r, false);
                TipRange(xG, out float loP, out float hiP, StrokeLeverU);
                bool clipP = !float.IsNegativeInfinity(loP) && loP > xc + PinClearSlack;
                // the part above the fist swings in toward the shoulder / face as a far-out tip is held (the lance
                // stick's guard most). Below-grip clearance still wins where the two bounds conflict (as in the sweep)
                bool clipTop = !float.IsPositiveInfinity(hiP) && xc > hiP + PinTopSlack
                    && (float.IsNegativeInfinity(loP) || hiP >= loP);
                // the arm follows where the tip actually is (not the phase), at reduced amplitude (knee stretch)
                armPitch = Mathf.Lerp(reachP, pullP, Mathf.InverseLerp(plantZ, ZPinBack, zc));
                if (s >= DriveEnd || zc < ZPinBack || Mathf.Abs(xc - strokeX) > PinLatSlack
                    || dist > hMax - PinReachPad || dist < hMin || clipP || clipTop)
                {
                    // let go here: recovery starts from this point and phase (a phase far past the drive end is a
                    // preview phase jump or a frame hitch: recover from the drive end so the arc is where it belongs).
                    // The recorded point is kept inside the pin's own limits: a long frame at speed (20 fps at 8 m/s
                    // is 0.4 m) or a teleport would otherwise start the recovery far behind or beside the chair
#if UNITY_EDITOR
                    // editor-only probe aid: why and when this pin let go (read by OCCProbe / RunCommand diagnostics)
                    PinRelease = (s >= DriveEnd ? "phase " : "") + (zc < ZPinBack ? "back " : "") + (Mathf.Abs(xc - strokeX) > PinLatSlack ? "lateral " : "")
                                 + (dist > hMax - PinReachPad ? "reach " : "") + (dist < hMin ? "minHold " : "") + (clipP ? "clipBelow " : "") + (clipTop ? "clipTop " : "")
                                 + "| s " + s.ToString("F2") + " z " + zc.ToString("F2") + " plantZ " + plantZ.ToString("F2") + " dist " + dist.ToString("F2")
                                 + " hold " + hMin.ToString("F2") + ".." + hMax.ToString("F2") + " x " + xc.ToString("F2") + " line " + strokeX.ToString("F2")
                                 + " lo " + loP.ToString("F2") + " hi " + hiP.ToString("F2");
                    PinReleases++;
#endif
                    pinned = false;
                    pinDone = true;
                    relS = s - DriveEnd > 0.1f ? DriveEnd : s;
                    relZ = Mathf.Clamp(zc, ZPinBack, Mathf.Max(plantZ, zH));
                    relX = Mathf.Clamp(xc, strokeX - PinLatSlack, strokeX + PinLatSlack);
                    relPitch = armPitch;
                }
                else
                {
                    // no lateral re-push while pinned; keep the clearance line warm for the release
                    float targetP = float.IsNegativeInfinity(loP) ? xG - 1f : loP;
                    float kp = dt > 0f ? 1f - Mathf.Exp(-(targetP > tipMinSm ? 2.5f : 1f) * LineResponse * dt) : 1f;
                    tipMinSm += (targetP - tipMinSm) * kp;
                }
            }

            if (!pinned)
            {
                float x, z, lift;
                // a plant forward under a high hand (The Agent) stands the stick upright through the fist, its head in
                // front of the face: only hold it there while the next push is due; otherwise rest it back beside the knee
                float zReadyT = pushPending ? plantZ : Mathf.Min(plantZ, ZPlantFwd);
                zReadySm = dt > 0f ? Mathf.MoveTowards(zReadySm, zReadyT, ReadyZRate * dt) : zReadyT; // no single-frame jump
                float zReady = zReadySm;
                if (s < 1f && pinDone)
                {
                    float u = Mathf.Clamp01((s - relS) / Mathf.Max(1e-3f, 1f - relS));
                    float e = Ease(u), arc = Mathf.Sin(u * Mathf.PI);
                    z = Mathf.Lerp(relZ, zReady, e);
                    x = Mathf.Lerp(relX, strokeX, e) + arc * 0.06f; // swing a little wide on the way forward
                    lift = arc * LiftMax + e * readyLift;           // lands at the ready height
                    armPitch = Mathf.Lerp(relPitch, reachP, e);
                }
                else
                {
                    z = zReady; x = strokeX; lift = readyLift; armPitch = reachP; // ready for the next push
                }

                p = fo + frs * x + ff * z;
                p.y = FloorY(p, fo, hand.y) + TipGroundPad + lift;
                FitHold(grip, ref p);

                // clearance of the shaft as it now runs (tip to hand and on above it)
                float hd = Mathf.Max(0.1f, Vector3.Distance(grip, p));
                SampleShaft(p, grip, StickLenFor(hd) / hd, r, false);
                TipRange(xG, out float lo2, out float hi2, StrokeLeverU);
                float target = float.IsNegativeInfinity(lo2) ? xG - 1f : lo2;
                float kk = dt > 0f ? 1f - Mathf.Exp(-(target > tipMinSm ? 2.5f : 1f) * LineResponse * dt) : 1f;
                tipMinSm += (target - tipMinSm) * kk;
                float xt = Lat(p);
                // below-grip clearance wins over the top (a planted tip that cuts the seat is worse than a top near the head)
                float xNew = Mathf.Max(tipMinSm, Mathf.Min(xt, hi2));
                // eased: the grip offset follows the line this shaft needs and the clearance bounds follow the grip, which
                // could flip the tip ~0.4 m sideways every other frame (rugby player, office chair)
                if (!xTipLive || dt <= 0f) xTipSm = xNew;
                else xTipSm += (xNew - xTipSm) * (1f - Mathf.Exp(-TipLatResponse * dt));
                xTipLive = true;
                xNew = xTipSm;
                if (Mathf.Abs(xNew - xt) > 1e-4f)
                {
                    p += frs * (xNew - xt);
                    float dist = Vector3.Distance(grip, p);
                    if (dist > hMax + 0.02f) p = grip + (p - grip) / dist * hMax; // out of reach: hang from the hand
                }
            }

            // the grip lateral this exact shaft needs (both below and above the hand): the arm-roll trim target
            float need = GripNeed(Lat(p));
            line = need;
            if (float.IsNegativeInfinity(need)) strokeLineSm = float.NegativeInfinity;
            else if (float.IsNegativeInfinity(strokeLineSm) || dt <= 0f) strokeLineSm = need;
            else strokeLineSm += (need - strokeLineSm) * (1f - Mathf.Exp(-(need > strokeLineSm ? 2.5f : 1f) * LineResponse * dt));
            if (!float.IsNegativeInfinity(strokeLineSm)) line = strokeLineSm;
            tip = p;
        }

        /// <summary>Plant scan: the lowest tip lateral that keeps the shaft from the hand down to a floor point at
        /// chair-local z (tip on the hand's lateral) clear of the chair and the rider. Negative infinity when nothing is
        /// near. Overwrites the shaft samples.</summary>
        float PlantLo(Vector3 hand, float xH, float z, float fy, float r)
        {
            Vector3 t0 = fo + frs * xH + ff * z;
            t0.y = fy;
            float dist = Mathf.Max(0.1f, Vector3.Distance(hand, t0));
            SampleShaft(t0, hand, StickLenFor(dist) / dist, r, false);
            TipRange(xH, out float a, out _, StrokeLeverU);
            return a;
        }

        /// <summary>The hand holds the shaft somewhere in HoldRange from the tip (the same range PlaceHeld enforces, so
        /// the two never fight): keep the tip's height and lateral line and slide it along the chair's forward axis
        /// until the distance fits (the grabber's range is its telescope, so the claw stays where it was planted); when
        /// even that cannot fit, hang it from the hand. Never applied to a pinned tip (the pin lets go first).</summary>
        void FitHold(Vector3 hand, ref Vector3 p)
        {
            HoldRange(out float hMin, out float hMax);
            Vector3 d = p - hand;
            float dist = d.magnitude;
            float want = Mathf.Clamp(dist, hMin, hMax);
            if (Mathf.Abs(want - dist) <= 1e-4f) return;
            float xh = Lat(hand), zh = Fwd(hand);
            float lat = Lat(p), dx = lat - xh, dh = hand.y - p.y;
            float rem = want * want - dx * dx - dh * dh;
            if (dh > 0f && rem >= 0f)
            {
                float zp = Fwd(p);
                float sgn = zp <= zh ? -1f : 1f;
                float y = p.y;
                p = fo + frs * lat + ff * (zh + sgn * Mathf.Sqrt(rem));
                p.y = y;
            }
            else p = hand + (dist > 1e-4f ? d / dist : Vector3.down) * want;
        }

        /// <summary>Puts the stick through the grip with its tip toward tip, keeping the hold distance inside the
        /// stick's hold range (a too-long hold hangs the tip off the floor, a too-short one moves the tip further away
        /// along the floor), fits the grabber's telescope to the hold, blends the axis after a re-seat.</summary>
        void PlaceHeld(Vector3 grip, Vector3 tip, float dt)
        {
            // the one hold range FitHold and the pin's release use too (HoldRange's dMin is never above gripMin, so
            // the former min with gripMin was a no-op)
            HoldRange(out float hMin, out float hMax);
            Vector3 a = grip - tip;
            float hold = a.magnitude;
            Vector3 axis = hold > 1e-4f ? a / hold : Vector3.up;
            if (hold > hMax) hold = hMax;
            else if (hold < hMin)
            {
                Vector3 hz = tip - grip;
                float dy = hz.y;
                hz.y = 0f;
                float hm = hz.magnitude;
                float need = Mathf.Sqrt(Mathf.Max(0f, hMin * hMin - dy * dy));
                Vector3 dirH = hm > 1e-3f ? hz / hm : -ff;
                a = grip - (grip + dirH * need + Vector3.up * dy);
                hold = Mathf.Max(hMin, a.magnitude);
                axis = a.sqrMagnitude > 1e-8f ? a.normalized : Vector3.up;
            }
            if (reseatT < ReseatBlend)
            {
                reseatT += dt;
                float e = Ease(Mathf.Clamp01(reseatT / Mathf.Max(0.01f, ReseatBlend)));
                axis = Vector3.Slerp(reseatAxis, axis, e).normalized;
            }
            if (kind == Kind.Grabber && canExtend)
            {
                ext = Mathf.Clamp(hold - length * GrabberGripF, ExtMin, extMax);
                ApplyExtend();
            }
            Place(grip, axis, hold);
        }

        /// <summary>
        /// Small arm-roll trim (about the arm bone's own z axis, which is how CharacterRig applies stickArmRoll) that
        /// moves the palm toward the lateral line targetLat, never pulling it in past its natural (roll 0) pose.
        /// Exact per frame from the measured shoulder and palm: lateral(D) = c0 + A cos D + B sin D. The total roll is
        /// kept inside CharacterRig's own limits (ArmInLimitDeg / ArmOutLimitDeg, read live from the posed bone, so
        /// the rig's clamp never silently eats the request) and the request inside RestArmRollMax; when the line is
        /// out of reach the trim simply stops at the limit (the stick is in the hand anyway). A hand point that does
        /// not move although the bone did (CharacterRig's knee fallback) switches the trim off; so does
        /// CharacterRig.DebugPose Flail (the rig ignores the stick angles then). Sets rollRoom for the rest search.
        /// </summary>
        void SolveArmRoll(float dt, float targetLat, bool right)
        {
            Transform arm = crig ? crig.ArmBone(right) : null;
            float inLim = Mathf.Max(0f, CharacterRig.ArmInLimitDeg);
            float outRig = Mathf.Max(0f, CharacterRig.ArmOutLimitDeg);
            float outLim = Mathf.Min(Mathf.Max(0f, RestArmRollMax), outRig);
            // a pinned stick changes its own angle instead; a big outward roll on the knee-welded hand tears the knee.
            // Held for the whole stroke that pinned (tipFull, recovery included) and eased in / out, so held push
            // does not pump the limit between the pinned and the full value at stroke frequency (cyclic knee stretch)
            float capT = pinned || tipFull ? Mathf.Clamp01(StrokePinRollScale) : 1f;
            rollCapF = Mathf.MoveTowards(rollCapF, capT, dt * (capT < rollCapF ? RollCapInRate : RollCapOutRate));
            outLim *= rollCapF * (crig ? crig.StickAngleScale : 1f); // long-lever hand: fewer degrees for the same reach
            float want = 0f;
            rollRoom = 0f;
            bool ignored = CharacterRig.DebugPose == CharacterRig.DebugPoseMode.Flail;
            if (arm && rollWorks && !ignored && !float.IsNegativeInfinity(targetLat))
            {
                float side = right ? 1f : -1f;
                float cur = crig.stickArmRoll;
                Vector3 hand = Hand(right);
                float handLat = Lat(hand);
                // the roll CharacterRig actually applied this frame (out-positive; bone rest rotation is identity and
                // its local Euler is (pitch, 0, roll)), springs and clamp included
                float rTot = side * Mathf.DeltaAngle(0f, arm.localEulerAngles.z);
                Vector3 S = arm.position, v = hand - S, a = arm.forward;
                Vector3 vPar = a * Vector3.Dot(v, a), vPerp = v - vPar;
                // follow check, in the character root's space (chair motion cancels): when the bone really turned by
                // dB the palm must have moved about |vPerp| dB. A palm that stays put (CharacterRig's knee fallback)
                // collects the turned degrees; ~8 of them switch the trim off. Clamped requests do not count (the
                // bone did not turn), so the rig's limits can never trip this.
                Vector3 hl = rig.characterVisual ? spCv.w2l.MultiplyPoint3x4(hand) : hand;
                if (!float.IsNaN(lastBoneRoll))
                {
                    float dB = Mathf.Abs(rTot - lastBoneRoll);
                    float expect = vPerp.magnitude * dB * Mathf.Deg2Rad;
                    if (expect > 0.002f) rollStuckDeg = (hl - lastHandLocal).magnitude < 0.1f * expect ? rollStuckDeg + dB : 0f;
                }
                lastBoneRoll = rTot; lastHandLocal = hl;
                if (rollStuckDeg > 8f) rollWorks = false;
                else
                {
                    // allowed change of the request (out-positive degrees): the rig's clamp on the total and our own
                    float dLo = Mathf.Min(0f, Mathf.Max(-inLim - rTot, -inLim - cur));
                    float dHi = Mathf.Max(0f, Mathf.Min(outRig - rTot, outLim - cur));
                    want = cur;
                    Vector3 vPerp90 = Quaternion.AngleAxis(90f, a) * vPerp;
                    float c0 = Lat(S + vPar);
                    float A = Vector3.Dot(vPerp, frs), B = Vector3.Dot(vPerp90, frs);
                    float R = Mathf.Sqrt(A * A + B * B);
                    if (R > 1e-4f)
                    {
                        float phi = Mathf.Atan2(B, A);
                        // hand lateral for a request change dDeg (bone change side * dDeg about arm.forward)
                        float LatFor(float dDeg) { float D = side * dDeg * Mathf.Deg2Rad; return c0 + A * Mathf.Cos(D) + B * Mathf.Sin(D); }
                        float lat0 = LatFor(-cur); // natural pose (no stick roll)
                        float goal = Mathf.Max(targetLat, lat0);
                        float k = (goal - c0) / R;
                        float Db;
                        if (k >= 1f) Db = phi; // out of reach: as far out as the arm goes (clamped below)
                        else
                        {
                            float ac = Mathf.Acos(Mathf.Max(k, -1f));
                            float d1 = Mathf.DeltaAngle(0f, (phi - ac) * Mathf.Rad2Deg), d2 = Mathf.DeltaAngle(0f, (phi + ac) * Mathf.Rad2Deg);
                            Db = (Mathf.Abs(d1) < Mathf.Abs(d2) ? d1 : d2) * Mathf.Deg2Rad;
                        }
                        float dReq = Mathf.Clamp(side * Mathf.DeltaAngle(0f, Db * Mathf.Rad2Deg), dLo, dHi);
                        want = cur + dReq;
                        // how much further out the palm could still go within the limits
                        float bestLat = Mathf.Max(handLat, Mathf.Max(LatFor(dLo), LatFor(dHi)));
                        float dStar = side * Mathf.DeltaAngle(0f, phi * Mathf.Rad2Deg);
                        if (dStar >= dLo && dStar <= dHi) bestLat = Mathf.Max(bestLat, c0 + R);
                        rollRoom = Mathf.Max(0f, bestLat - handLat);
                    }
                }
            }
            want = Mathf.Clamp(want, -inLim, outLim);
            armRoll = Mathf.Lerp(armRoll, want, 1f - Mathf.Exp(-ArmRollResponse * dt));
        }

        // ---------------------------------------------------------------- joust lance

        /// <summary>Visible lance length from the butt marker to the tip marker (m).</summary>
        float LanceLen => lanceButt && lanceTipMark ? Mathf.Max(0.5f, lanceTipMark.localPosition.z - lanceButt.localPosition.z) : 2.1f;

        /// <summary>Hand-to-butt distance for a hand-to-aim distance: the hand slides along the lance so its visible
        /// tip lands on the aim point, within the grip range.</summary>
        float LanceBack(float dist)
        {
            float lo = Mathf.Max(0f, LanceGripMinFromButt);
            return Mathf.Clamp(LanceLen - dist, lo, Mathf.Max(lo, LanceGripMaxFromButt));
        }

        /// <summary>Largest clearance violation (m) of a lance held at hand and aimed at aim, from the butt to LanceReach
        /// ahead of the grip (the part in the fist excluded). Negative infinity when nothing is near.</summary>
        float LanceViol(Vector3 hand, Vector3 aim)
        {
            Vector3 d = aim - hand;
            float dist = d.magnitude;
            Vector3 dir = dist > 0.05f ? d / dist : ff;
            float back = LanceBack(dist);
            float span = back + Mathf.Max(0.2f, LanceReach), step = span / (NS - 1);
            float halfH = Mathf.Abs(dir.y) * step * 0.5f + LanceRadius + 0.02f;
            float pad = Mathf.Abs(Vector3.Dot(dir, ff)) * step * 0.5f + LanceRadius + 0.02f;
            float add = RestClearance + LanceRadius;
            float viol = float.NegativeInfinity;
            for (int k = 0; k < NS; k++)
            {
                float sk = -back + step * k;
                if (Mathf.Abs(sk) < GripBand) continue;
                Vector3 p = hand + dir * sk;
                float n = NeedAt(p.y, Fwd(p), halfH, pad, pad, out _);
                if (float.IsNegativeInfinity(n)) continue;
                viol = Mathf.Max(viol, n + add - Lat(p));
            }
            return viol;
        }

        /// <summary>
        /// Joust: the lance visual in the rider's right hand (the lance and its hit volume are on the right), pointing
        /// from the grip at the LanceTip hit volume, which stays where JoustMatch put it (scoring unchanged). The aim
        /// may move up to LanceAimSlack outward / up inside the hit sphere when the straight line would cut the rider
        /// or the chair (searched every SearchEvery frames, smoothed). The hand slides along the lance so the visible
        /// tip lands on the aim. The arm is not driven. While the rider is thrown the lance goes back to its holder
        /// pose on the chair, like its hit volume; both changes blend over ReseatBlend.
        /// </summary>
        void PoseLance(float dt)
        {
            if (!lanceVis || !joustLance) return;
            var motor = rig.motor;
            var occ = rig.occupant;
            bool seated = !motor || (occ && occ.Active && rig.characterVisual && rig.characterVisual.parent == rig.seat);
            Vector3 tPos = Vector3.zero;
            Quaternion tRot = Quaternion.identity;
            if (seated)
            {
                SetFrame(true);
                Vector3 hand = Hand(true);
                Vector3 aim0 = lanceTipT ? lanceTipT.position : joustLance.TransformPoint(new Vector3(0f, 0f, 2.1f));
                if (!lanceInit || (Time.frameCount + searchSlot) % SearchEvery == 0)
                {
                    float slack = Mathf.Max(0f, LanceAimSlack);
                    float best = float.PositiveInfinity;
                    Vector2 bo = Vector2.zero;
                    for (int a = 0; a < 4; a++)
                        for (int b = 0; b < 3; b++)
                        {
                            var o = new Vector2(slack * a / 3f, slack * b / 2f);
                            if (o.magnitude > slack + 1e-4f) continue;
                            float c = LanceCost(hand, aim0, o);
                            if (c < best) { best = c; bo = o; }
                        }
                    float cur = lanceInit ? LanceCost(hand, aim0, aimOffT) : float.PositiveInfinity;
                    if (!lanceInit || best < cur - 0.003f) aimOffT = bo;
                    if (!lanceInit) aimOffSm = aimOffT;
                    lanceInit = true;
                }
                aimOffSm = Vector2.Lerp(aimOffSm, aimOffT, 1f - Mathf.Exp(-ShapeResponse * dt));
                Vector3 aim = aim0 + frs * aimOffSm.x + Vector3.up * aimOffSm.y;
                Vector3 d = aim - hand;
                float dist = d.magnitude;
                Vector3 dir = dist > 0.05f ? d / dist : ff;
                float back = LanceBack(dist);
                var rot = Quaternion.LookRotation(dir, joustLance.up);
                float gz = (lanceButt ? lanceButt.localPosition.z : 0f) + back;
                Vector3 pos = hand - rot * new Vector3(0f, 0f, gz);
                tPos = joustLance.InverseTransformPoint(pos);
                tRot = Quaternion.Inverse(joustLance.rotation) * rot;
                lanceBack = back; lanceDist = dist;
                lanceMiss = Vector3.Distance(hand + dir * (LanceLen - back), aim0);
            }
            if (seated != lanceWasSeated)
            {
                lanceWasSeated = seated;
                lanceBlendT = 0f;
                lanceFromPos = lanceVis.localPosition;
                lanceFromRot = lanceVis.localRotation;
                if (!seated) lanceInit = false;
            }
            if (lanceBlendT < ReseatBlend)
            {
                lanceBlendT += dt;
                float e = Ease(Mathf.Clamp01(lanceBlendT / Mathf.Max(0.01f, ReseatBlend)));
                tPos = Vector3.Lerp(lanceFromPos, tPos, e);
                tRot = Quaternion.Slerp(lanceFromRot, tRot, e);
            }
            lanceVis.localPosition = tPos;
            lanceVis.localRotation = tRot;

            if (seated && !logged && LogStick && Time.time - attachTime > 1.2f)
            {
                logged = true;
                Vector3 hand = Hand(true);
                Vector3 aim = (lanceTipT ? lanceTipT.position : joustLance.TransformPoint(new Vector3(0f, 0f, 2.1f)))
                              + frs * aimOffSm.x + Vector3.up * aimOffSm.y;
                float v = LanceViol(hand, aim);
                Debug.Log(string.Format("[OCC lance] {0}: grip {1:0.00} m from the butt, hand-to-aim {2:0.00} m, visible tip {3:0.00} m from the LanceTip centre (hit radius 0.4), aim offset out {4:0.00} up {5:0.00}, clip {6:0.00} m",
                    Who(), lanceBack, lanceDist, lanceMiss, aimOffSm.x, aimOffSm.y, float.IsNegativeInfinity(v) ? 0f : Mathf.Max(0f, v)));
            }
        }

        float LanceCost(Vector3 hand, Vector3 aim0, Vector2 o)
        {
            float v = LanceViol(hand, aim0 + frs * o.x + Vector3.up * o.y);
            return (float.IsNegativeInfinity(v) ? 0f : 20f * Mathf.Max(0f, v)) + 0.1f * o.magnitude;
        }

        string Who()
        {
            string c = rig.characterDef ? rig.characterDef.id : "?";
            string h = rig.chairDef ? rig.chairDef.id : "?";
            return c + " on " + h;
        }

        void LogOnce()
        {
            if (logged || !LogStick || Time.time - attachTime < 1.2f) return;
            logged = true;
            float handLat = Lat(Hand(rightHanded));
            string chair = chairGrids == null ? "estimate" : chairGrids.vertexMeshes + " meshes by vertex, " + chairGrids.boxMeshes + " by bounds";
            string rider = riderGrids != null ? "bone grids (" + riderGrids.used + " verts, " + riderGrids.excluded + " hand/forearm left out)" : riderBoxOk ? "bounds" : "none";
            Debug.Log(string.Format("[OCC stick] {0} ({1}, {2}): hand {3:0.00} m out, clear line {4:0.00} (grip off palm {5:0.00}, clip {6:0.00}, front {7:0.00}), roll {8:0} deg (limit {9:0}, room {10:0.00}{11}), lean {12:0} tilt {13:0} deg, hold {14:0.00} m, chair {15}, rider {16}",
                Who(), kind, rightHanded ? "R" : "L", handLat, restLineSm, restGripOff, restResidual,
                float.IsNegativeInfinity(restFront) ? 0f : Mathf.Max(0f, restFront), armRoll,
                Mathf.Min(RestArmRollMax, CharacterRig.ArmOutLimitDeg), rollRoom, rollWorks ? "" : ", trim off",
                leanSm, tiltSm, placedHold, chair, rider));
        }

        // ---------------------------------------------------------------- clearance geometry

        /// <summary>Samples the shaft from the tip (u = 0) through the grip (u = 1) up to u = uTop into sU / sN: sN is
        /// the lateral the shaft must reach there (chair or rider extent + RestClearance + radius + restOutsetExtra),
        /// negative infinity where nothing is in the way or within GripBand of the grip (in the fist). With wide, sW
        /// holds the same above the grip for a depth band widened by TopFacePad (the soft "pole top in front of the
        /// face" check), negative infinity elsewhere.</summary>
        void SampleShaft(Vector3 tip, Vector3 grip, float uTop, float radius, bool wide)
        {
            uTop = Mathf.Clamp(uTop, 1f, 4f);
            Vector3 seg = grip - tip;
            float segLen = Mathf.Max(0.05f, seg.magnitude);
            float du = uTop / (NS - 1);
            float bandU = Mathf.Max(0f, GripBand) / segLen;
            float halfH = Mathf.Abs(seg.y) * du * 0.5f + 0.02f;
            float pad = Mathf.Abs(Vector3.Dot(seg, ff)) * du * 0.5f + radius + 0.02f;
            float add = (MenuStill ? MenuRestClearance : RestClearance) + radius + restOutsetExtra;
            float ty = tip.y, tz = Fwd(tip), gy = grip.y, gz = Fwd(grip);
            for (int k = 0; k < NS; k++)
            {
                float u = du * k;
                sU[k] = u;
                if (Mathf.Abs(u - 1f) < bandU) { sN[k] = sW[k] = sC[k] = float.NegativeInfinity; continue; }
                bool top = wide && u > 1f;
                float n = NeedAt(ty + (gy - ty) * u, tz + (gz - tz) * u, halfH, pad, top ? pad + TopFacePad : pad, out float nw);
                sN[k] = float.IsNegativeInfinity(n) ? n : n + add;
                sC[k] = float.IsNegativeInfinity(lastChairNeed) ? lastChairNeed : lastChairNeed + add;
                sW[k] = top && !float.IsNegativeInfinity(nw) ? nw + add : float.NegativeInfinity;
            }
        }

        /// <summary>Largest clearance violation (m, signed: negative = clear by that much) of the sampled shaft with the
        /// tip at lateral xT and the grip at xG. front: the soft face-band samples instead. Negative infinity when
        /// nothing is near.</summary>
        float Viol(float xT, float xG, bool front = false)
        {
            var arr = front ? sW : sN;
            float best = float.NegativeInfinity;
            for (int k = 0; k < NS; k++)
            {
                float n = arr[k];
                if (float.IsNegativeInfinity(n)) continue;
                float v = n - (xT + (xG - xT) * sU[k]);
                if (v > best) best = v;
            }
            return best;
        }

        /// <summary>For the samples with the grip at lateral xG: the lowest tip lateral that keeps the shaft below the
        /// grip clear and the highest that keeps the part above the grip clear (a tip far out swings the top in).</summary>
        void TipRange(float xG, out float lo, out float hi, float maxU = 1f)
        {
            lo = float.NegativeInfinity; hi = float.PositiveInfinity;
            for (int k = 0; k < NS; k++)
            {
                float n = sN[k];
                if (float.IsNegativeInfinity(n)) continue;
                float u = sU[k];
                // above maxU only the chair counts (the rider's knee under the fist is the grip's job, see StrokeLeverU)
                if (u < 1f) { float nn = u <= maxU ? n : (maxU < 1f && u <= Mathf.Max(maxU, StrokeChairLeverU)) ? sC[k] : float.NegativeInfinity; if (!float.IsNegativeInfinity(nn)) lo = Mathf.Max(lo, (nn - xG * u) / (1f - u)); }
                else if (u > 1f) hi = Mathf.Min(hi, (xG * u - n) / (u - 1f));
            }
        }

        /// <summary>For the samples with the tip at lateral xT: the lowest grip lateral that keeps every sample clear
        /// (the tip sample itself does not depend on the grip). Negative infinity when nothing is near.</summary>
        float GripNeed(float xT)
        {
            float best = float.NegativeInfinity;
            for (int k = 0; k < NS; k++)
            {
                float n = sN[k], u = sU[k];
                if (float.IsNegativeInfinity(n) || u < 0.05f) continue;
                float g = (n - xT * (1f - u)) / u;
                if (g > best) best = g;
            }
            return best;
        }

        /// <summary>Furthest chair or rider surface (lateral, current frame) in a band of +-halfH height and +-pad depth
        /// around world height y and frame depth z; wide = the same for a +-padW depth band. Negative infinity when
        /// nothing is there.</summary>
        /// <summary>Editor diagnostics: the current rest shape's shaft samples (u from tip 0 to grip 1 and above), the
        /// lateral each must reach (need, m) and the shaft's lateral there with the grip at the hand, plus the binding one.</summary>
        public string DebugRestSamples()
        {
            var crigD = rig && rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
            if (!crigD) return "no rig";
            Vector3 hand = crigD.HandWorld(rightHanded);
            float xH = Lat(hand), r = StickRadius;
            float floorY = FloorY(hand - ff * restDz + frs * restT, fo, hand.y);
            float h = Mathf.Max(0.05f, hand.y - floorY - RestTipLift);
            HoldRange(out float dMin, out float dMax);
            RestTip(hand, h, leanSm, tiltSm, dMin, dMax, out Vector3 tip, out float d, out _, out _, out _);
            SampleShaft(tip, hand, StickLenFor(d) / Mathf.Max(0.1f, d), r, true);
            float xT = Lat(tip);
            var sb = new System.Text.StringBuilder();
            sb.Append("lean " + leanSm.ToString("0") + " tilt " + tiltSm.ToString("0") + " d " + d.ToString("0.00") + " len " + StickLenFor(d).ToString("0.00") + " r " + r.ToString("0.00") + " xH " + xH.ToString("0.00") + " xT " + xT.ToString("0.00") + " gOff " + restGripOff.ToString("0.00") + "\n");
            for (int k = 0; k < NS; k++)
            {
                if (float.IsNegativeInfinity(sN[k])) continue;
                float lat = xT + (xH - xT) * sU[k];
                float y = tip.y + (hand.y - tip.y) * sU[k] - fo.y;
                sb.Append("  u " + sU[k].ToString("0.00") + " y " + y.ToString("0.00") + " need " + sN[k].ToString("0.00") + " shaft " + lat.ToString("0.00") + " viol " + (sN[k] - lat).ToString("0.00") + "\n");
            }
            return sb.ToString();
        }

        float NeedAt(float y, float z, float halfH, float pad, float padW, out float wide)
        {
            Vector3 p = fo + ff * z;
            p.y = y;
            float best = float.NegativeInfinity, bestW = float.NegativeInfinity;
            if (chairGrids != null)
            {
                GridLat(chairGrids.low, ref spRoot, p, halfH, pad, padW, ref best, ref bestW);
                if (chairGrids.up != null && hasSwivel) GridLat(chairGrids.up, ref spSwivel, p, halfH, pad, padW, ref best, ref bestW);
            }
            else if (rig.chairDef)
            {
                // only before the finished chair has been measured (Attach runs before the wheels exist)
                float yl = y - fo.y;
                if (yl < rig.chairDef.seatHeight + 0.35f)
                {
                    float e = Mathf.Max(rig.chairDef.supportRadius, rig.chairDef.bodyWidth * 0.5f);
                    best = Mathf.Max(best, e); bestW = Mathf.Max(bestW, e);
                }
            }
            lastChairNeed = best;
            if (riderOk)
            {
                for (int b = 0; b < NGroups; b++)
                    if (b != farLeg && riderGrids.g[b] != null) GridLat(riderGrids.g[b], ref spBone[b], p, halfH, pad, padW, ref best, ref bestW);
            }
            else if (riderBoxOk && rig.characterVisual)
            {
                Vector3 q = spCv.w2l.MultiplyPoint3x4(p);
                float e = spCv.right ? riderBox.max.x : -riderBox.min.x;
                float l = Lat(spCv.l2w.MultiplyPoint3x4(new Vector3(spCv.right ? e : -e, q.y, q.z)));
                best = Mathf.Max(best, l); bestW = Mathf.Max(bestW, l);
            }
            wide = bestW;
            return best;
        }

        void GridLat(WidthGrid g, ref Space s, Vector3 p, float halfH, float pad, float padW, ref float best, ref float bestW)
        {
            if (g == null) return;
            Vector3 q = s.w2l.MultiplyPoint3x4(p);
            QueryGrid(g, q.y - halfH, q.y + halfH, q.z - pad, q.z + pad, q.z - padW, q.z + padW, s.right, out float eN, out float eW);
            if (!float.IsNegativeInfinity(eW))
            {
                float l = Lat(s.l2w.MultiplyPoint3x4(new Vector3(s.right ? eW : -eW, q.y, q.z)));
                if (l > bestW) bestW = l;
            }
            if (!float.IsNegativeInfinity(eN))
            {
                float l = Lat(s.l2w.MultiplyPoint3x4(new Vector3(s.right ? eN : -eN, q.y, q.z)));
                if (l > best) best = l;
            }
        }

        /// <summary>Measures the finished chair once per chair definition / wheel set / swivel layout (cached): every
        /// enabled MeshRenderer on the rig except the rider (seat subtree), this stick and a joust lance. Readable
        /// meshes (SeatFit's runtime chair parts, primitives) by vertex, others by their transformed bounds. The
        /// swivelling upper chair is measured in the swivel's own space, so its yaw never widens the result.</summary>
        void EnsureChair()
        {
            if (epoch != cacheEpoch)
            {
                // ClearCaches: re-measure the chair and the rider
                epoch = cacheEpoch;
                // the reach fit was measured against the old grids: undo it so FitReach re-fits on the next frame
                if (stretchMf != null)
                {
                    float add = stretchAdd;
                    UndoStretch();
                    length -= add; gripMin -= add; gripMax -= add;
                }
                else if (reachScale > 1.0001f)
                {
                    float inv = 1f / reachScale, ti = Mathf.Sqrt(inv);
                    length *= inv; gripMin *= inv; gripMax *= inv;
                    if (visual) visual.localScale = Vector3.Scale(visual.localScale, new Vector3(ti, inv, ti));
                }
                reachScale = 1f; reachFitted = false; reachGrows = 0; menuSolved = menuProp = false;
                if (kind == Kind.Grabber && canExtend) { extMax = ExtMax; gripMax = length * GrabberGripF + extMax; }
                chairGrids = null;
                riderDone = false;
            }
            if (chairGrids != null) return;
            var key = (rig.chairDef, rig.wheelDef, rig.swivel != null, rig.chairWiden);
            if (chairCache.TryGetValue(key, out chairGrids) && chairGrids != null) return;
            chairGrids = BuildChairGrids();
            chairCache[key] = chairGrids;
        }

        ChairGrids BuildChairGrids()
        {
            var rt = rig.transform;
            var sw = rig.swivel;
            var g = new ChairGrids { low = NewChairGrid(), up = sw ? NewChairGrid() : null };
            rig.GetComponentsInChildren(false, mrBuf);
            for (int i = 0; i < mrBuf.Count; i++)
            {
                var mr = mrBuf[i];
                if (!mr || !mr.enabled) continue;
                var t = mr.transform;
                if (rig.seat && t.IsChildOf(rig.seat)) continue;
                if (rig.characterVisual && t.IsChildOf(rig.characterVisual)) continue;
                if (visual && t.IsChildOf(visual)) continue;
                if (UnderLance(t, rt)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf ? mf.sharedMesh : null;
                if (!mesh) continue;
                bool upper = sw && t.IsChildOf(sw);
                var space = upper ? sw : rt;
                var grid = upper ? g.up : g.low;
                Matrix4x4 m = space.worldToLocalMatrix * t.localToWorldMatrix;
                if (mesh.isReadable)
                {
                    mesh.GetVertices(vBuf);
                    for (int j = 0; j < vBuf.Count; j++) AddPoint(grid, m.MultiplyPoint3x4(vBuf[j]));
                    g.vertexMeshes++;
                }
                else
                {
                    var b = mesh.bounds;
                    Vector3 lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), hi = -lo;
                    for (int c = 0; c < 8; c++)
                    {
                        var cp = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                        var q = m.MultiplyPoint3x4(cp);
                        lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
                    }
                    AddBox(grid, lo, hi);
                    g.boxMeshes++;
                }
            }
            mrBuf.Clear();
            vBuf.Clear();
            return g;
        }

        static bool UnderLance(Transform t, Transform root)
        {
            for (var c = t; c && c != root; c = c.parent)
                if (c.parent == root && c.name == "Lance") return true;
            return false;
        }

        static WidthGrid NewChairGrid()
        {
            // fixed extents (m, in the measuring space): y -1..3.5, z -2..2
            var g = new WidthGrid { y0 = -1f, z0 = -2f, ny = 90, nz = 80 };
            g.right = new float[g.ny * g.nz];
            g.left = new float[g.ny * g.nz];
            for (int i = 0; i < g.right.Length; i++) g.right[i] = g.left[i] = float.NegativeInfinity;
            return g;
        }

        static void AddPoint(WidthGrid g, Vector3 p)
        {
            int iy = Mathf.Clamp(Mathf.FloorToInt((p.y - g.y0) / GridCell), 0, g.ny - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt((p.z - g.z0) / GridCell), 0, g.nz - 1);
            int k = iy * g.nz + iz;
            if (p.x > g.right[k]) g.right[k] = p.x;
            if (-p.x > g.left[k]) g.left[k] = -p.x;
        }

        static void AddBox(WidthGrid g, Vector3 lo, Vector3 hi)
        {
            int iy0 = Mathf.Clamp(Mathf.FloorToInt((lo.y - g.y0) / GridCell), 0, g.ny - 1);
            int iy1 = Mathf.Clamp(Mathf.FloorToInt((hi.y - g.y0) / GridCell), 0, g.ny - 1);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt((lo.z - g.z0) / GridCell), 0, g.nz - 1);
            int iz1 = Mathf.Clamp(Mathf.FloorToInt((hi.z - g.z0) / GridCell), 0, g.nz - 1);
            for (int iy = iy0; iy <= iy1; iy++)
                for (int iz = iz0; iz <= iz1; iz++)
                {
                    int k = iy * g.nz + iz;
                    if (hi.x > g.right[k]) g.right[k] = hi.x;
                    if (-lo.x > g.left[k]) g.left[k] = -lo.x;
                }
        }

        /// <summary>Measures the rider once per skinned mesh (cached; the bind pose is shared by every instance) into
        /// width grids in the pelvis, spine and head bones' spaces, so queries follow the posed bones (torso lurch,
        /// head turn), the armrest pelvis squeeze and any scale on or above the character root. Riders without a
        /// usable skinned mesh fall back to renderer bounds in the character root's space.</summary>
        void EnsureRider()
        {
            if (riderDone) return;
            riderDone = true;
            riderGrids = null;
            riderBoxOk = false;
            for (int b = 0; b < NGroups; b++) riderBones[b] = null;
            var cv = rig.characterVisual;
            if (!cv) return;
            var smr = crig ? crig.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            var mesh = smr ? smr.sharedMesh : null;
            if (mesh && mesh.isReadable)
            {
                var bones = smr.bones;
                if (bones != null && bones.Length >= 9)
                {
                    if (!riderCache.TryGetValue(mesh, out riderGrids) || riderGrids == null)
                    {
                        riderGrids = BuildRiderGrids(mesh, PalmInSpine(false), PalmInSpine(true));
                        riderCache[mesh] = riderGrids;
                    }
                    if (riderGrids != null)
                    {
                        for (int b = 0; b < NGroups; b++) riderBones[b] = bones[GroupBone[b]];
                        return;
                    }
                }
            }
            // placeholder rider (primitive body) or unreadable mesh: renderer bounds in the root's space
            float mnx = float.MaxValue, mxx = float.MinValue;
            foreach (var rd in cv.GetComponentsInChildren<Renderer>())
            {
                if (visual && rd.transform.IsChildOf(visual)) continue;
                if (!(rd is MeshRenderer) && !(rd is SkinnedMeshRenderer)) continue;
                var bb = rd.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? bb.min.x : bb.max.x, (i & 2) == 0 ? bb.min.y : bb.max.y, (i & 4) == 0 ? bb.min.z : bb.max.z);
                    float x = cv.InverseTransformPoint(c).x;
                    if (x < mnx) mnx = x;
                    if (x > mxx) mxx = x;
                }
            }
            if (mnx <= mxx)
            {
                riderBox = new Bounds(new Vector3((mnx + mxx) * 0.5f, 0f, 0f), new Vector3(mxx - mnx, 0f, 0f));
                riderBoxOk = true;
            }
        }

        /// <summary>A palm in the spine bone's bind space: the arm bone's rest rotation relative to the spine is identity,
        /// so it is the arm pivot plus the palm's arm-local offset (CharacterRig.HandWorld). Far away when unknown.</summary>
        Vector3 PalmInSpine(bool right)
        {
            var arm = crig ? crig.ArmBone(right) : null;
            if (!arm) return Vector3.one * 1e4f;
            return arm.localPosition + arm.InverseTransformPoint(crig.HandWorld(right));
        }

        static RiderGrids BuildRiderGrids(Mesh mesh, Vector3 palmL, Vector3 palmR)
        {
            var v = mesh.vertices;
            var bw = mesh.boneWeights;
            var bp = mesh.bindposes;
            if (bw == null || bw.Length != v.Length || bp == null || bp.Length < 9 || v.Length == 0) return null;
            int n = v.Length;
            var grp = new sbyte[n];
            var pts = new Vector3[n];
            var lo = new Vector2[NGroups];
            var hi = new Vector2[NGroups];
            for (int g = 0; g < NGroups; g++) { lo[g] = new Vector2(float.MaxValue, float.MaxValue); hi[g] = new Vector2(float.MinValue, float.MinValue); }
            float he2 = RiderHandExclude * RiderHandExclude, ae2 = RiderArmExclude * RiderArmExclude;
            var rg = new RiderGrids();
            for (int i = 0; i < n; i++)
            {
                var b = bw[i];
                int bi = b.weight0 >= b.weight1 ? b.boneIndex0 : b.boneIndex1;
                Vector3 qs = bp[1].MultiplyPoint3x4(v[i]);
                float d2 = Mathf.Min((qs - palmL).sqrMagnitude, (qs - palmR).sqrMagnitude);
                bool arm = bi == ArmLBone || bi == ArmRBone;
                if (d2 < he2 || (arm && d2 < ae2)) { grp[i] = -1; rg.excluded++; continue; }
                int g = GroupOf(bi);
                Vector3 q = g == 1 ? qs : bp[GroupBone[g]].MultiplyPoint3x4(v[i]);
                grp[i] = (sbyte)g;
                pts[i] = q;
                lo[g] = Vector2.Min(lo[g], new Vector2(q.y, q.z));
                hi[g] = Vector2.Max(hi[g], new Vector2(q.y, q.z));
                rg.used++;
            }
            for (int g = 0; g < NGroups; g++)
            {
                if (lo[g].x > hi[g].x) continue;
                var wg = new WidthGrid { y0 = lo[g].x, z0 = lo[g].y };
                wg.ny = Mathf.Min(400, Mathf.FloorToInt((hi[g].x - lo[g].x) / GridCell) + 1);
                wg.nz = Mathf.Min(400, Mathf.FloorToInt((hi[g].y - lo[g].y) / GridCell) + 1);
                wg.right = new float[wg.ny * wg.nz];
                wg.left = new float[wg.ny * wg.nz];
                for (int i = 0; i < wg.right.Length; i++) wg.right[i] = wg.left[i] = float.NegativeInfinity;
                rg.g[g] = wg;
            }
            for (int i = 0; i < n; i++)
            {
                int g = grp[i];
                if (g < 0 || rg.g[g] == null) continue;
                AddPoint(rg.g[g], pts[i]);
            }
            if (rg.used == 0) return null;
            return rg;
        }

        /// <summary>Furthest extent to one side over the cells of a height band and two depth bands (narrow inside wide).</summary>
        static void QueryGrid(WidthGrid g, float yLo, float yHi, float zLo, float zHi, float zLoW, float zHiW, bool right, out float bestN, out float bestW)
        {
            bestN = bestW = float.NegativeInfinity;
            int iy0 = Mathf.Max(0, Mathf.FloorToInt((yLo - g.y0) / GridCell));
            int iy1 = Mathf.Min(g.ny - 1, Mathf.FloorToInt((yHi - g.y0) / GridCell));
            int izw0 = Mathf.Max(0, Mathf.FloorToInt((zLoW - g.z0) / GridCell));
            int izw1 = Mathf.Min(g.nz - 1, Mathf.FloorToInt((zHiW - g.z0) / GridCell));
            int izn0 = Mathf.FloorToInt((zLo - g.z0) / GridCell);
            int izn1 = Mathf.FloorToInt((zHi - g.z0) / GridCell);
            var arr = right ? g.right : g.left;
            for (int iy = iy0; iy <= iy1; iy++)
            {
                int row = iy * g.nz;
                for (int iz = izw0; iz <= izw1; iz++)
                {
                    float x = arr[row + iz];
                    if (x > bestW) bestW = x;
                    if (iz >= izn0 && iz <= izn1 && x > bestN) bestN = x;
                }
            }
        }

        /// <summary>Stick +Y along the axis through the grip, tip hold metres below it; its +Z faces the rider's
        /// forward so the glove, claw and trigger face a stable way.</summary>
        void Place(Vector3 grip, Vector3 axis, float hold)
        {
            var cv = rig.characterVisual;
            Vector3 fwd = Vector3.ProjectOnPlane(cv.forward, axis);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(cv.up, axis);
            if (fwd.sqrMagnitude < 1e-4f) return;
            visual.SetPositionAndRotation(grip - axis * hold, Quaternion.LookRotation(fwd.normalized, axis));
            placedHold = hold;
        }

        static float Ease(float u) => u * u * (3f - 2f * u);
    }
}
