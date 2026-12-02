using System.Collections.Generic;
using UnityEngine;

namespace OCC
{
    /// <summary>Finds the chairs inside a box each physics step without allocating. Trigger-free, so no layer setup is needed.</summary>
    public static class ChairQuery
    {
        static readonly Collider[] Buf = new Collider[32];
        static readonly List<ChairMotor> Found = new List<ChairMotor>(8);
        static int chairMask = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { chairMask = -1; }

        public static List<ChairMotor> InBox(Vector3 center, Vector3 half, Quaternion rot)
        {
            if (chairMask < 0) { int l = LayerMask.NameToLayer("Chair"); chairMask = l >= 0 ? 1 << l : ~0; }
            Found.Clear();
            int n = Physics.OverlapBoxNonAlloc(center, half, Buf, rot, chairMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var rb = Buf[i].attachedRigidbody;
                if (!rb) continue;
                var m = rb.GetComponent<ChairMotor>();
                if (m && !Found.Contains(m)) Found.Add(m);
            }
            return Found;
        }
    }

    /// <summary>A fan or vent: pushes chairs in the box along a direction. Can pulse on a fixed, repeatable cycle.</summary>
    public class WindField : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(3, 1.5f, 6);
        public Vector3 accelLocal = Vector3.forward * 2.5f;
        public float onSeconds, offSeconds; // both 0 = always on
        float clock;
        public bool Blowing { get; private set; } = true;

        void FixedUpdate()
        {
            clock += Time.fixedDeltaTime;
            if (onSeconds > 0f) Blowing = Mathf.Repeat(clock, onSeconds + offSeconds) < onSeconds;
            if (!Blowing) return;
            Vector3 a = transform.TransformDirection(accelLocal);
            foreach (var m in ChairQuery.InBox(transform.position, halfExtents, transform.rotation))
                if (!m.controlsLocked) m.Body.AddForce(a, ForceMode.Acceleration);
        }
    }

    /// <summary>
    /// Reduced gravity: lifts chairs in the box by a fraction of their weight. Caster grip falls with the load, so chairs drift and
    /// float without any special control scheme; turning simply gets looser and bumps carry further.
    /// </summary>
    public class LowGravityField : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(10, 4, 20);
        [Range(0f, 0.95f)] public float lift = 0.6f;

        void FixedUpdate()
        {
            float g = Physics.gravity.magnitude;
            foreach (var m in ChairQuery.InBox(transform.position, halfExtents, transform.rotation))
                m.Body.AddForce(Vector3.up * g * lift, ForceMode.Acceleration);
        }
    }

    /// <summary>
    /// A blast of fire down one lane on a fixed cycle: warning (floor strip glows), burn (rider thrown), cool-down. The timing is a
    /// pure function of the race clock, so every race plays the same and a player can learn it. At least one lane is always safe
    /// when several jets run in opposite phase. Particle count is capped for phones.
    /// </summary>
    public class FlameLane : MonoBehaviour
    {
        public Vector3 halfExtents = new Vector3(1.6f, 1.2f, 6f);
        public float period = 7.5f, warn = 1.6f, burn = 1.6f, phase;
        /// <summary>Count from the green light instead of from when the map was built, so the timetable is the same every race.</summary>
        public bool raceClock;
        public Renderer warnStrip;
        public Renderer glow;
        public Color coolColor = new Color(0.25f, 0.08f, 0.05f), warnColor = new Color(1f, 0.55f, 0.05f), hotColor = new Color(1f, 0.2f, 0.05f);
        ParticleSystem fx;
        float clock;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock mpb;
        // Nov 29 QA: the colour last written to the renderers, so a constant Cool/Burn (or a pre-race Warn) colour is not re-uploaded every physics step
        Color paintedColor;
        bool painted;
        public enum State { Cool, Warn, Burn }
        public State Now { get; private set; }

        public void Init(ParticleSystem particles) { fx = particles; mpb = new MaterialPropertyBlock(); painted = false; }

        /// <summary>True when this lane is burning now or will be within the next 'margin' seconds.</summary>
        public bool DangerSoon(float margin)
        {
            float c = Mathf.Repeat(clock + phase, period), burnStart = warn, burnEnd = warn + burn;
            if (c >= burnStart && c < burnEnd) return true;
            float until = burnStart - c;
            if (until < 0f) until += period;
            return until < margin;
        }

        /// <summary>True when no burn overlaps the window from 'from' to 'to' seconds from now.</summary>
        public bool ClearDuring(float from, float to)
        {
            float c = Mathf.Repeat(clock + phase, period);
            for (float start = warn - c - period; start < to; start += period)
                if (start + burn > from && start < to) return false;
            return true;
        }

        /// <summary>How long until this lane stays clear for a whole ride of 'ride' seconds (0 when that is true now).</summary>
        public float SecondsToClearRun(float ride)
        {
            float c = Mathf.Repeat(clock + phase, period);
            for (float start = warn - c - period; start < period * 2f; start += period)
                if (start + burn > 0f && start < ride) return Mathf.Max(0f, start + burn);
            return 0f;
        }

        public bool Contains(Vector3 p)
        {
            Vector3 q = transform.InverseTransformPoint(p);
            return Mathf.Abs(q.x) <= halfExtents.x && Mathf.Abs(q.z) <= halfExtents.z;
        }

        void Paint(Renderer r, Color c)
        {
            if (!r) return;
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }

        void FixedUpdate()
        {
            if (raceClock)
            {
                var match = GameRoot.Instance ? GameRoot.Instance.CurrentMatch : null;
                clock = match != null && match.Phase == MatchPhase.Running ? match.Clock : 0f;
            }
            else clock += Time.fixedDeltaTime;
            float c = Mathf.Repeat(clock + phase, period);
            State s = c < warn ? State.Warn : c < warn + burn ? State.Burn : State.Cool;
            // Nov 29 QA: the old guard `s != Now || mpb != null` was always true after Init, so both renderers were repainted every step.
            // Now the colour is still worked out every step (identical visuals) but only written when it differs from the last one painted.
            if (mpb != null)
            {
                float pulse = 0.6f + 0.4f * Mathf.Sin(clock * 16f);
                Color col = s == State.Warn ? Color.Lerp(coolColor, warnColor, pulse) : s == State.Burn ? hotColor : coolColor;
                if (!painted || col != paintedColor)
                {
                    Paint(warnStrip, col); Paint(glow, col);
                    paintedColor = col; painted = true;
                }
            }
            if (s != Now)
            {
                if (fx) { if (s == State.Burn) fx.Play(); else fx.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
                if (s == State.Burn) Sfx.Play("thud", transform.position, 0.5f, 0.6f);
                Now = s;
            }
            if (s != State.Burn) return;
            foreach (var m in ChairQuery.InBox(transform.position + Vector3.up * halfExtents.y, halfExtents, transform.rotation))
            {
                var occ = m.GetComponent<Occupant>();
                if (occ && occ.Active && occ.AutoEjectEnabled) occ.Eject(Vector3.up * 2f + transform.forward * 2f, "fire");
            }
        }
    }

    /// <summary>Cycles a renderer's colour through a palette on a beat (disco floors, party lights). Uses property blocks.</summary>
    public class BeatColor : MonoBehaviour
    {
        public Color[] palette;
        public float beat = 0.5f, offset;
        Renderer r; MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        int shown = -1;

        void Awake() { r = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock(); }

        void Update()
        {
            if (palette == null || palette.Length == 0 || !r) return;
            int i = Mathf.FloorToInt((Time.time + offset) / beat) % palette.Length;
            if (i == shown) return;
            shown = i;
            mpb.SetColor(ColorId, palette[i]);
            r.SetPropertyBlock(mpb);
        }
    }

    /// <summary>Slowly spins or bobs a decoration (mirror balls, planets, floating furniture). Visual only.</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 degreesPerSecond = new Vector3(0, 20, 0);
        public float bobHeight, bobPeriod = 4f;
        Vector3 home; float t0;
        void Start() { home = transform.localPosition; t0 = Random.value * 10f; }
        void Update()
        {
            transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
            if (bobHeight > 0f) transform.localPosition = home + Vector3.up * Mathf.Sin((Time.time + t0) * Mathf.PI * 2f / bobPeriod) * bobHeight;
        }
    }

    /// <summary>Elevator status light: green while boarding, amber just before leaving, red while moving.</summary>
    public class ElevatorLamp : MonoBehaviour
    {
        public ElevatorDeck deck;
        public float amberSeconds = 1.2f;
        public Renderer[] lamps;
        MaterialPropertyBlock mpb;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        void Awake() { mpb = new MaterialPropertyBlock(); }

        void Update()
        {
            if (!deck || lamps == null) return;
            Color c = deck.Moving ? new Color(0.9f, 0.1f, 0.1f) : deck.AtA ? (deck.SecondsToNextMove < amberSeconds ? new Color(1f, 0.7f, 0.05f) : new Color(0.1f, 0.9f, 0.25f)) : new Color(0.9f, 0.1f, 0.1f);
            mpb.SetColor(ColorId, c);
            foreach (var l in lamps) if (l) l.SetPropertyBlock(mpb);
        }
    }
}
