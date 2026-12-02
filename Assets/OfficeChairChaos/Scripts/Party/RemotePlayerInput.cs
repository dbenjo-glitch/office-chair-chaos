using UnityEngine;

namespace OCC
{
    /// <summary>OWNER: party-lobby workstream. Drives one chair from one phone's PartyInputState (same ChairCommand
    /// path as PlayerInputAdapter). Simulated phones are driven by a BotBrain instead and leave this disabled.
    /// Tap buttons arrive as counters (PartyInputState); an edge is "the counter changed since last frame", so a lost
    /// or repeated packet never drops or doubles a press.</summary>
    public class RemotePlayerInput : MonoBehaviour
    {
        public ChairMotor motor;
        public Occupant occupant;
        public PartyPlayer player;
        public bool acceptInput = true;
        public bool RecoverRequested { get; private set; }
        public void ConsumeRecover() => RecoverRequested = false;

        /// <summary>Steering response: phones send at ~20 Hz, so raw values step; this smooths them over ~60 ms.</summary>
        public float steerSharpness = 16f;
        const float SteerDeadzone = 0.06f;
        /// <summary>No packet for this long (10 missed 20 Hz sends) = treat the phone's held input as released.</summary>
        const float StaleInputSeconds = 0.5f;

        ChairRig rig;
        PartyPlayer bound;          // the player whose counters lastBrace/lastRecover/lastItem refer to
        int boundId = int.MinValue; // ...and its transport id (a reconnect normally keeps both; this is only a safety net)
        int lastBrace, lastRecover, lastItem;
        float smoothSteer;

        void Awake() { rig = GetComponent<ChairRig>(); }

        void OnDisable()
        {
            if (motor) motor.command = ChairCommand.None;
            RecoverRequested = false;
        }

        /// <summary>Take the current counter values as the baseline (no edge fires for presses made before this).</summary>
        void Prime(PartyInputState s)
        {
            bound = player;
            boundId = player != null ? player.id : int.MinValue;
            if (s == null) return;
            lastBrace = s.braceCount; lastRecover = s.recoverCount; lastItem = s.itemCount;
        }

        /// <summary>A counter that changed is a tap, except a drop back to 0 (the phone restarted its counters).</summary>
        static bool Edge(int now, int last) => now != last && !(now == 0 && last > 0);

        void Update()
        {
            if (!motor) return;
            var s = player != null ? player.input : null;
            // A different phone, or the same PartyPlayer with a changed id (PartyBridge keeps counters monotonic across
            // a reconnect, so this is a safety net): re-baseline instead of firing a bogus edge.
            if (player != bound || (player != null && player.id != boundId)) Prime(s);

            // Stale input: during countdown/play a live phone sends at 20 Hz (PartyBridge stamps lastSeen on every
            // packet). A connection that dies without a close (Wi-Fi drop, browser killed) would otherwise keep the
            // last push/steer/lean held until the page's 6 s silence timeout.
            bool stale = player != null && !player.simulated && Time.unscaledTime - player.lastSeen > StaleInputSeconds;
            if (s == null || !player.connected || stale || !acceptInput || occupant == null || !occupant.Active || Time.timeScale == 0f)
            {
                motor.command = ChairCommand.None;
                smoothSteer = 0f;
                // Drop (never buffer) taps while seated-inactive / paused / disconnected, exactly like
                // PlayerInputAdapter: a buffered recover would re-fire right after auto-recovery.
                Prime(s);
                RecoverRequested = false;
                return;
            }

            bool brace = Edge(s.braceCount, lastBrace);
            bool recover = Edge(s.recoverCount, lastRecover);
            bool item = Edge(s.itemCount, lastItem);
            lastBrace = s.braceCount; lastRecover = s.recoverCount; lastItem = s.itemCount;

            float target = Mathf.Clamp(s.steer, -1f, 1f);
            if (Mathf.Abs(target) < SteerDeadzone) target = 0f;
            smoothSteer = Mathf.Lerp(smoothSteer, target, 1f - Mathf.Exp(-steerSharpness * Time.deltaTime));
            if (target == 0f && Mathf.Abs(smoothSteer) < 0.01f) smoothSteer = 0f;

            var cmd = new ChairCommand
            {
                steer = Mathf.Clamp(smoothSteer, -1f, 1f),
                push = s.push,
                brake = s.brake,
                lean = Mathf.Clamp(s.lean, -1f, 1f)
            };
            motor.command = cmd;
            if (brace) motor.TryBrace();
            if (item)
            {
                if (!rig) rig = GetComponent<ChairRig>();
                var holder = ItemHolder.For(rig);
                if (holder) holder.TryUse();
            }
            if (motor.controlsLocked) RecoverRequested = false; // countdown / respawn lock: drop, don't buffer
            else if (recover) RecoverRequested = true;
        }
    }
}
