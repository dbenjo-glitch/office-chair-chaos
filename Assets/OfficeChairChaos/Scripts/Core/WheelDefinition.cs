using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Wheel appearance. No grip, mass or speed values live here.</summary>
    [CreateAssetMenu(menuName = "Office Chair Chaos/Wheel Appearance")]
    public class WheelDefinition : ScriptableObject
    {
        public string id = "W03";
        public string displayName = "Classic Plastic";
        [TextArea] public string blurb = "";
        public int price = 0;
        public Color wheelColor = Color.black;
        public Color emissive = Color.black;
        public bool trail;
        public Color trailColor = Color.cyan;
        public Color particleColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        public float particleSize = 0.12f;
        public bool floatyParticles;
        public float wheelScale = 1f;
        public WheelShape shape = WheelShape.Ball;
        [Header("Model (Tripo)")]
        public GameObject model;
        [Tooltip("Yaw that turns the model so its axle runs along local x (rolling direction +z).")]
        public float modelYaw = 0f;
        public float modelPitch = 0f;
        [Tooltip("Model size relative to the chair's moulded caster.")]
        public float modelSize = 1.6f;
        [Tooltip("Roll around the axle while moving (false for snails, boards).")]
        public bool spins = true;
        [Tooltip("Cosmetic only. Metres the wheel sinks into the floor (+) or floats above it (-); 0 = tyre bottom on the floor. " +
                 "For soft/spiky models whose bounds bottom is not the visual contact.")]
        public float contactInset = 0f;
        public string note = "";
    }

    public enum WheelShape { Ball, Disc, Board, Shell, Ship }
}
