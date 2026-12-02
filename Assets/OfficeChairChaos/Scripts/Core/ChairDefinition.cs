using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Physical handling for one chair. Characters and wheels never change these values.</summary>
    [CreateAssetMenu(menuName = "Office Chair Chaos/Chair Definition")]
    public class ChairDefinition : ScriptableObject
    {
        public string id = "H01";
        public string displayName = "Mesh Office Chair";
        [TextArea] public string blurb = "Balanced starter.";

        [Header("Mass and support")]
        public float mass = 90f;
        [Tooltip("Distance from the centre post to each caster (m).")]
        public float supportRadius = 0.33f;
        public int casterCount = 5;
        [Tooltip("Centre of mass height used by the simulation (m). Higher tips easier.")]
        public float comHeight = 0.55f;

        [Header("Foot push")]
        [Tooltip("Impulse per accepted push (N s). 70 at 90 kg = ~0.78 m/s.")]
        public float pushImpulse = 70f;
        public float pushInterval = 0.42f;
        [Tooltip("Pushes fade out near this speed (m/s). Slopes and hits can exceed it.")]
        public float softSpeed = 6f;

        [Header("Handling")]
        public float maxYawRate = 2.6f;
        public float steerGain = 8f;
        [Tooltip("How strongly the casters resist sliding sideways.")]
        public float lateralGrip = 6f;
        public float rollResistance = 0.25f;
        [Tooltip("Friction coefficient of the casters: lateral grip and rolling resistance per caster are capped at this x its normal load. Below the chair's tipping limit (support edge / CoM height) a hard turn slides instead of rolling it over.")]
        public float casterFriction = 0.9f;
        public float brakeDecel = 6f;
        public float leanTorque = 9f;
        [Tooltip("Bounded torque pulling the chair back upright while grounded.")]
        public float uprightTorque = 18f;

        [Header("Balance")]
        public float tipWarnAngle = 30f;
        public float ejectAngle = 55f;
        public float ejectHoldTime = 0.3f;
        [Tooltip("Velocity change from a single impact that throws the occupant (m/s).")]
        public float impactEjectDeltaV = 7f;

        // Per-chair balance helpers. The defaults reproduce the original simulation exactly, so only chairs that set
        // them (the bar stool) behave differently. Assets saved before these fields existed load the defaults.
        [Header("Balance assists (defaults = original behaviour)")]
        [Tooltip("Sideways offset of the push point from the centre line (m). Alternating pushes kick the yaw by this lever; smaller = calmer.")]
        public float pushSideOffset = 0.17f;
        [Tooltip("Pushes are refused above this tilt (deg), so a chair already going over is not shoved further.")]
        public float pushTiltLimit = 40f;
        [Tooltip("Max automatic centre-of-mass shift into a turn (m), reached at 0.5 g of cornering. The rider leans in by instinct. 0 = off.")]
        public float turnLeanAssist = 0f;
        [Tooltip("Upright assist strength (fraction of normal) while only ONE caster touches, e.g. a 4-caster chair rocking onto a corner. 0 = none.")]
        public float singleCasterAssist = 0f;

        [Header("Shape")]
        public float seatHeight = 0.5f;
        public float bodyWidth = 0.7f;
        public float bodyHeight = 1.35f;
        public float visualHeight = 1.15f;
        public float visualYaw = 0f;
        public float characterLift = 0f;
        [Tooltip("Rider correction for this chair after the measured seat fit, chair space (x right, y up, z forward), metres. Zero = measured pose.")]
        public Vector3 riderOffset = Vector3.zero;
        [Tooltip("Height below which the model's own casters are cut away when custom wheels are fitted (0 = 9% of visual height).")]
        public float casterCut = 0f;
        [Tooltip("Riders wider than this chair's armrests get a sideways-stretched chair, up to this factor (1 = never widen). Visual only: colliders and handling are unchanged.")]
        public float maxRiderWiden = 1f;
        [Tooltip("Chair-space height (m) where the per-rider widening starts; below it (base, casters, wheels) nothing moves. Full width 2 cm higher.")]
        public float widenFromY = 0f;
        public Color placeholderColor = new Color(0.2f, 0.2f, 0.22f);
        public GameObject model;

        [Header("Comparison bars (0-5, qualitative)")]
        public int statPush = 3, statTurn = 3, statStability = 3, statMass = 3;
    }
}
