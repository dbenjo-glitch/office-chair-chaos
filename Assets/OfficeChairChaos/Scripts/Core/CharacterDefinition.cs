using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Cosmetic identity. Never changes physics.</summary>
    [CreateAssetMenu(menuName = "Office Chair Chaos/Character Definition")]
    public class CharacterDefinition : ScriptableObject
    {
        public string id = "C01";
        public string displayName = "The Agent";
        [TextArea] public string blurb = "";
        public Color shirtColor = Color.red;
        public Color skinColor = new Color(0.9f, 0.75f, 0.6f);
        public Color pantsColor = new Color(0.3f, 0.3f, 0.35f);
        public float bellyScale = 1f;
        public GameObject model;
        public float modelYaw = 0f;
        public float seatedHeight = 1.3f;
        public float forwardOffset = 0.12f;
        /// <summary>Push stick prop id (stick_pointer, stick_grabber, stick_broom, lance). Empty = the per-character
        /// default from PushStick.DefaultStickFor (C04 pointer, C05 lance, C02 grabber, everyone else the broom).
        /// A missing model falls back to a procedural stick of the same kind.</summary>
        [Tooltip("Push stick prop id. Empty = per-character default (PushStick.DefaultStickFor).")]
        public string stickId = "";
        /// <summary>Hold and stroke the push stick with the left hand.</summary>
        public bool leftHanded = false;
        /// <summary>Optional seating correction for this rider on every chair, added after the measured fit
        /// (SeatFit.SeatRider), in chair space: x right, y up, z forward (m). Zero = the measured pose.</summary>
        [Tooltip("Seat correction after the measured fit, chair space (x right, y up, z forward), metres. Zero = measured pose.")]
        public Vector3 seatOffset = Vector3.zero;

        [Header("Menu idle (showroom / character select only; gameplay is unaffected)")]
        [Tooltip("Side-to-side torso sway amplitude (deg).")]
        public float menuSwayDeg = 2.5f;
        [Tooltip("Sway period (s).")]
        public float menuSwayPeriod = 9f;
        [Tooltip("Breathing: chest pitch amplitude (deg).")]
        public float menuBreathDeg = 1.2f;
        [Tooltip("Breaths per minute.")]
        public float menuBreathRate = 16f;
        [Tooltip("Largest glance left / right (deg).")]
        public float menuLookDeg = 18f;
        [Tooltip("Seconds between glances (min .. max).")]
        public Vector2 menuLookInterval = new Vector2(2.2f, 5f);
        [Tooltip("Share of glances that return to straight ahead (0..1).")]
        public float menuLookCentre = 0.4f;
        [Tooltip("Constant torso posture: + slouches forward, - sits back (deg).")]
        public float menuPostureDeg = 0f;
        [Tooltip("Constant head tilt: + chin down (tired), - chin up (proud) (deg).")]
        public float menuHeadPitchDeg = 0f;
    }
}
