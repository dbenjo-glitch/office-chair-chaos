using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Marks colliders as ground that moves: an elevator deck, a platform, a turntable, or a conveyor belt (a still collider
    /// whose surface moves). ChairMotor's caster friction and spring damping work against the chair's velocity RELATIVE to
    /// this surface, so a chair rides along instead of the deck sliding out from under it. The registry is empty on maps
    /// without moving ground, and ChairMotor then behaves exactly as before.
    ///
    /// Drivers (ElevatorDeck and friends) move a kinematic Rigidbody in FixedUpdate and publish its velocity here. They run
    /// before ChairMotor (DefaultExecutionOrder), so the chair always reads this step's value. Nothing is ever parented to a
    /// moving deck: chairs stay free dynamic bodies.
    /// </summary>
    public class MovingSurface : MonoBehaviour
    {
        static readonly Dictionary<Collider, MovingSurface> ByCollider = new Dictionary<Collider, MovingSurface>();

        /// <summary>World velocity of the deck's origin (m/s).</summary>
        [System.NonSerialized] public Vector3 linear;
        /// <summary>World angular velocity about the deck's origin (rad/s).</summary>
        [System.NonSerialized] public Vector3 angular;
        /// <summary>Belt speed along the surface in local space (m/s); the collider itself does not move.</summary>
        public Vector3 beltLocal;

        readonly List<Collider> mine = new List<Collider>();

        /// <summary>A/B switch and quick test: false = moving ground is ignored.</summary>
        public static bool Enabled = true;
        public static bool Any => ByCollider.Count > 0 && Enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ByCollider.Clear(); Enabled = true; }

        /// <summary>Registers every collider under this object.</summary>
        public void Register()
        {
            mine.Clear();
            GetComponentsInChildren(true, mine);
            foreach (var c in mine) ByCollider[c] = this;
        }

        void OnEnable() => Register();

        void OnDisable()
        {
            foreach (var c in mine) if (c) ByCollider.Remove(c);
        }

        /// <summary>World velocity of the surface at p; zero for ordinary ground.</summary>
        public static Vector3 VelocityAt(Collider c, Vector3 p)
        {
            if (!c || !ByCollider.TryGetValue(c, out var s) || !s) return Vector3.zero;
            return s.linear + Vector3.Cross(s.angular, p - s.transform.position) + s.transform.TransformDirection(s.beltLocal);
        }
    }

    /// <summary>
    /// A deck on a kinematic Rigidbody that moves between stops with eased motion. Used for elevators, shuttles and swinging
    /// bridges. The motion is a pure function of time and phase, so every race sees the same timing (no randomness), and it
    /// can warn before it leaves: see <see cref="SecondsToNextMove"/>.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(Rigidbody), typeof(MovingSurface))]
    public class ElevatorDeck : MonoBehaviour
    {
        public Vector3 stopA, stopB;
        public float travelSeconds = 4f, dwellA = 3f, dwellB = 2f, phase;

        Rigidbody rb;
        MovingSurface surface;
        float clock;
        bool phaseApplied;
        /// <summary>Seconds until this deck is back at A and boarding (0 while it is boarding now).</summary>
        public float SecondsUntilBoarding { get; private set; }
        public float SecondsToNextMove { get; private set; }
        public bool AtA { get; private set; } = true;
        public bool Moving { get; private set; }

        public float Cycle => travelSeconds * 2f + dwellA + dwellB;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            surface = GetComponent<MovingSurface>();
        }

        static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f); // smootherstep: zero velocity and accel at both ends

        Vector3 PosAt(float t, out bool moving, out bool atA, out float toMove)
        {
            float c = Mathf.Repeat(t, Cycle);
            if (c < dwellA) { moving = false; atA = true; toMove = dwellA - c; return stopA; }
            c -= dwellA;
            if (c < travelSeconds) { moving = true; atA = false; toMove = 0f; return Vector3.Lerp(stopA, stopB, Ease(c / travelSeconds)); }
            c -= travelSeconds;
            if (c < dwellB) { moving = false; atA = false; toMove = dwellB - c; return stopB; }
            c -= dwellB;
            moving = true; atA = false; toMove = 0f;
            return Vector3.Lerp(stopB, stopA, Ease(c / travelSeconds));
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // read here, not in Awake: the builder sets phase after AddComponent, and Awake has already run by then
            if (!phaseApplied) { clock = phase; phaseApplied = true; }
            clock += dt;
            Vector3 next = PosAt(clock, out bool mv, out bool a, out float tm);
            Moving = mv; AtA = a; SecondsToNextMove = tm;
            float cyc = Mathf.Repeat(clock, Cycle);
            SecondsUntilBoarding = cyc < dwellA ? 0f : Cycle - cyc;
            surface.linear = (next - rb.position) / dt;
            rb.MovePosition(next);
        }
    }

    /// <summary>Kinematic turntable: constant yaw about its origin.</summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(Rigidbody), typeof(MovingSurface))]
    public class TurntableDeck : MonoBehaviour
    {
        public float degreesPerSecond = 30f;
        Rigidbody rb; MovingSurface surface;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
            surface = GetComponent<MovingSurface>();
        }

        void FixedUpdate()
        {
            surface.angular = Vector3.up * degreesPerSecond * Mathf.Deg2Rad;
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, degreesPerSecond * Time.fixedDeltaTime, 0f));
        }
    }
}
