using UnityEngine;

namespace OCC
{
    public struct BotGoal
    {
        public Vector3 point;
        public float desiredSpeed;
        public bool brace;
        public bool avoidChairs; // false when we *want* to hit chairs (Hot Seat pursuit, Jousting)
        /// <summary>The map lowered desiredSpeed for a hazard (belt, ramp, hairpin): brake to it even with a protein bar.</summary>
        public bool hardCap;
    }

    /// <summary>
    /// Bot driver. Produces ChairCommand through the same motor as the player. Difficulty changes reaction time
    /// and decision error only, never forces.
    ///
    /// Obstacle handling (Party Update, W8):
    /// - Look-ahead gap finder: the intended heading is spherecast; when it is blocked the bot fans out in 12 degree
    ///   steps on both sides and takes the first clear heading (sticky side, so it does not dither between two gaps
    ///   around a desk cluster). Walkable surfaces (ramps, floor) never count as obstacles.
    /// - Stuck detection: pushing (or turning on full lock) at low speed for 1.2 s starts an escape: reverse + brake
    ///   with a hard steer away from the nearest obstacle, then a short drive along the most open heading that still
    ///   points roughly at the goal.
    /// - Repeated stuck (2+ escapes within 10 s): <see cref="WaypointSkip"/> rises so goal providers can aim further
    ///   down the route, and the bot follows a local detour point past the blocker. 4 escapes in a row, or the old
    ///   "under 1 m in 8 s" progress check, asks the mode for a legal recovery (same as before).
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        public ChairMotor motor;
        public Occupant occupant;
        [Range(0, 1)] public float skill = 0.6f;
        /// <summary>Personality 0..1 (set per bot by GameRoot): racing line, chair avoidance, how hard chasers lead.</summary>
        [Range(0, 1)] public float aggression = 0.5f;
        /// <summary>Catch-up fairness set by the mode each decision: lowers decision accuracy / look-ahead only, never forces.</summary>
        [System.NonSerialized] public float skillPenalty;
        public float EffectiveSkill => Mathf.Clamp01(skill - skillPenalty);
        public System.Func<BotBrain, BotGoal> goalProvider;
        public bool RecoverRequested { get; set; }

        /// <summary>
        /// 0 normally; 1..3 for a few seconds after the bot got stuck repeatedly. Goal providers that walk a route
        /// (Race centreline) may add this to their look-ahead so the bot aims at a waypoint past the blocker.
        /// Purely advisory: providers that ignore it still get the local detour below.
        /// </summary>
        public int WaypointSkip => Time.time < skipUntil ? waypointSkip : 0;
        /// <summary>True while the bot is backing out of / driving away from a stuck spot (diagnostics, HUD debug).</summary>
        public bool Escaping => escape != EscapePhase.None;

        // tuning
        const float StuckSpeed = 0.6f;        // m/s: below this while pushing counts as "not getting anywhere"
        const float StuckTime = 1.2f;         // s of low-speed pushing before an escape
        const float RepeatWindow = 10f;       // s: escapes closer together than this count as "stuck repeatedly"
        const float GapStepDeg = 12f;         // fan step of the gap finder
        const int GapSteps = 6;               // +-72 degrees
        const float ProbeHeight = 0.55f;      // whisker centre height: covers desk slabs (0.69-0.75) and low boxes

        enum EscapePhase { None, Reverse, Drive }

        float nextDecision;
        float lastDecisionAt = -1f;
        float stuckTimer;
        float progressCheckAt;
        Vector3 progressFrom;
        float errorBias;
        float errorChange;
        int obstacleMask;
        int chairLayer = -1;
        bool started;

        // stuck / escape state
        float lowSpeedPushTime;
        int stuckEvents;
        float lastStuckAt = -100f;
        EscapePhase escape;
        float escapeUntil;
        float driveUntil;
        Vector3 escapeDir;
        bool hasDetour;
        Vector3 detourPoint;
        float detourUntil;
        int waypointSkip;
        float skipUntil;
        int gapSide;          // -1 / +1: side the gap finder preferred last time (sticky)
        float gapSideUntil;

        // scratch buffer for SphereCastNonAlloc (per instance, no per-decision allocation)
        readonly RaycastHit[] hits = new RaycastHit[8];

        void Start() => InitMasks();

        void InitMasks()
        {
            if (started) return;
            started = true;
            obstacleMask = ~0;
            int rag = LayerMask.NameToLayer("Ragdoll"); if (rag >= 0) obstacleMask &= ~(1 << rag);
            obstacleMask &= ~(1 << 2); // Ignore Raycast
            chairLayer = LayerMask.NameToLayer("Chair");
        }

        void ResetStuckState()
        {
            lowSpeedPushTime = 0f;
            stuckTimer = 0f;
            escape = EscapePhase.None;
            hasDetour = false;
            lastDecisionAt = -1f; // first decision after a reset uses dt = 0 (no head start on the stuck timer)
            progressFrom = transform.position;
            progressCheckAt = Time.time + 4f;
        }

        void Update()
        {
            if (!motor || occupant == null) return;
            if (!started) InitMasks();
            if (!occupant.Active || goalProvider == null)
            {
                motor.command = ChairCommand.None;
                ResetStuckState(); // ejected / parked: start fresh after respawn
                return;
            }
            if (Time.time < nextDecision) return;
            nextDecision = Time.time + Mathf.Lerp(0.28f, 0.08f, skill);
            // real time since the last decision (decisions run at 4-12 Hz), clamped so a hitch can't trip "stuck"
            float dt = lastDecisionAt < 0f ? 0f : Mathf.Min(Time.time - lastDecisionAt, 0.4f);
            lastDecisionAt = Time.time;

            var goal = goalProvider(this);
            goal.desiredSpeed *= Mathf.Lerp(0.82f, 1f, (motor.def.statStability - 1) / 4f); // ease off on twitchy chairs
            Vector3 pos = transform.position;
            Vector3 fwd = transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            // countdown / respawn lock: nothing to detect, and the progress window must not count the wait
            if (motor.controlsLocked) ResetStuckState();

            // local detour after repeated stuck: drive to a point past the blocker before resuming the provider's goal
            if (hasDetour)
            {
                Vector3 dd = detourPoint - pos; dd.y = 0;
                if (dd.sqrMagnitude < 1.2f * 1.2f || Time.time > detourUntil) hasDetour = false;
                else { goal.point = detourPoint; goal.desiredSpeed = Mathf.Min(goal.desiredSpeed, 3.5f); }
            }

            Vector3 to = goal.point - pos; to.y = 0;
            float angle = Vector3.SignedAngle(fwd, to, Vector3.up);

            if (Time.time > errorChange)
            {
                errorChange = Time.time + Random.Range(0.6f, 1.6f);
                errorBias = Random.Range(-1f, 1f) * (1f - EffectiveSkill) * 18f;
            }
            angle += errorBias;

            float speed = motor.Speed;
            float radius = Mathf.Clamp(motor.def.bodyWidth * 0.5f, 0.25f, 0.42f);
            // skill penalty shortens the look-ahead a touch (fairness lever: decision quality only)
            float look = (2.5f + speed * 0.6f) * Mathf.Lerp(0.85f, 1.05f, EffectiveSkill);
            float preAvoidSpeed = goal.desiredSpeed;
            angle = SteerAroundObstacles(pos, fwd, angle, look, to.magnitude, radius, goal.avoidChairs, ref goal.desiredSpeed);

            var cmd = new ChairCommand();
            // softer steering at speed (full lock at 6 m/s throws you out), smarter bots soften more
            cmd.steer = Mathf.Clamp(angle / (35f + speed * Mathf.Lerp(2f, 6f, skill)), -1f, 1f);
            cmd.push = Mathf.Abs(angle) < 55f && speed < goal.desiredSpeed;
            // protein bar: don't brake off the boost (ChairMotor's boost drive stops while braking). Pushes are not
            // scaled, and a blocked heading (obstacle cap lowered desiredSpeed) still brakes at the normal threshold.
            float brakeAbove = goal.desiredSpeed;
            if (motor.Boosted && !goal.hardCap && goal.desiredSpeed >= preAvoidSpeed - 0.01f) brakeAbove *= motor.boostMultiplier;
            cmd.brake = speed > brakeAbove + 1.2f || (Mathf.Abs(angle) > 100f && speed > 2.2f);
            cmd.lean = speed > 2.5f ? cmd.steer * 0.8f : 0f;

            // --- escape manoeuvre overrides the normal drive ---
            if (escape == EscapePhase.Reverse)
            {
                if (Time.time >= escapeUntil) { escape = EscapePhase.Drive; driveUntil = Time.time + 0.9f; }
                else
                {
                    // motor.brake reverses once the chair is nearly stopped; steering yaws the seat while backing out
                    float ea = Vector3.SignedAngle(fwd, escapeDir, Vector3.up);
                    cmd.push = false; cmd.brake = true; cmd.lean = 0f;
                    cmd.steer = Mathf.Abs(ea) < 8f ? 0f : Mathf.Sign(ea);
                }
            }
            if (escape == EscapePhase.Drive)
            {
                if (Time.time >= driveUntil) escape = EscapePhase.None;
                else
                {
                    float ea = Vector3.SignedAngle(fwd, escapeDir, Vector3.up);
                    cmd.steer = Mathf.Clamp(ea / 35f, -1f, 1f);
                    cmd.push = Mathf.Abs(ea) < 60f && speed < 3f;
                    cmd.brake = false; cmd.lean = 0f;
                }
            }

            if (motor.Wobble01 > 0.5f)
            {
                // right side raised (tipping left) -> lean right, and stop kicking until it settles
                cmd.lean = Mathf.Clamp(Vector3.Dot(transform.right, Vector3.up) * 4f, -1, 1);
                if (skill > 0.4f) { cmd.push = false; cmd.steer *= 0.5f; }
            }

            DetectStuck(cmd, speed, dt, goal, pos, fwd, to);

            motor.command = cmd;
            if (goal.brace) motor.TryBrace();
        }

        // ------------------------------------------------------------------ steering

        /// <summary>
        /// Returns the steering angle (degrees from forward) after obstacle avoidance. If the intended heading is clear
        /// only light side-whisker repulsion is applied (keeps the bot off walls). If it is blocked, the gap finder picks
        /// the nearest clear heading, and the desired speed drops when the gap is tight or the turn is sharp.
        /// </summary>
        float SteerAroundObstacles(Vector3 pos, Vector3 fwd, float angle, float look, float goalDist, float radius, bool avoidChairs, ref float desiredSpeed)
        {
            // don't probe past the goal itself: a chase target or waypoint right in front of a wall must not read as blocked
            look = Mathf.Min(look, Mathf.Max(1.2f, goalDist - 0.3f));
            Vector3 origin = pos + Vector3.up * ProbeHeight;
            float clampedAngle = Mathf.Clamp(angle, -90f, 90f); // never probe behind us; a U-turn is a turn-in-place anyway
            Vector3 want = Quaternion.Euler(0, clampedAngle, 0) * fwd;
            float hitDist = Cast(origin, radius, want, look, avoidChairs, out bool chairAhead, out Rigidbody chairBody);

            if (hitDist >= look)
            {
                // clear: side whiskers keep a little air between us and walls / desk edges we are skimming
                float side = 0f;
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 d = Quaternion.Euler(0, i * 32f, 0) * fwd;
                    float sl = look * 0.6f;
                    float h = Cast(origin, radius * 0.9f, d, sl, avoidChairs);
                    if (h < sl) side += -i * (1f - h / sl) * 30f;
                }
                return angle + side;
            }

            // blocked: fan out from the wanted heading, preferred (sticky) side first
            int pref = Time.time < gapSideUntil && gapSide != 0 ? gapSide : (angle >= 0f ? 1 : -1);
            float bestAngle = clampedAngle, bestDist = hitDist;
            bool found = false;
            for (int k = 1; k <= GapSteps && !found; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int sign = s == 0 ? pref : -pref;
                    float a = clampedAngle + sign * k * GapStepDeg;
                    Vector3 d = Quaternion.Euler(0, a, 0) * fwd;
                    float h = Cast(origin, radius, d, look, avoidChairs);
                    if (h >= look) { bestAngle = a; found = true; gapSide = sign; gapSideUntil = Time.time + 1.2f; break; }
                    if (h > bestDist) { bestDist = h; bestAngle = a; }
                }
            }

            // a moving chair ahead is not a wall: steer to the gap but keep racing pace, unless we are closing on it fast
            if (chairAhead)
            {
                float theirSpeed = chairBody != null ? Vector3.Dot(chairBody.linearVelocity, want) : 0f;
                if (motor.Speed - theirSpeed < 2f) return bestAngle;
            }

            // speed discipline: tight gap or a sharp correction means slow down so the turn actually happens
            float closeness = 1f - Mathf.Clamp01(hitDist / look);
            float turn = Mathf.Abs(bestAngle - clampedAngle);
            float cap = found ? Mathf.Lerp(7.5f, 3f, Mathf.Max(closeness, turn / 72f)) : Mathf.Lerp(3.2f, 1.8f, closeness);
            desiredSpeed = Mathf.Min(desiredSpeed, cap);
            return bestAngle;
        }

        /// <summary>Spherecast that ignores ourselves, walkable surfaces, and (optionally) other chairs. Returns the
        /// distance to the nearest blocking hit, or <paramref name="dist"/> when the way is clear.</summary>
        float Cast(Vector3 origin, float radius, Vector3 dir, float dist, bool avoidChairs)
            => Cast(origin, radius, dir, dist, avoidChairs, out _, out _);

        /// <summary>As above, and reports whether the nearest blocking hit is another chair (plus its body, if any).</summary>
        float Cast(Vector3 origin, float radius, Vector3 dir, float dist, bool avoidChairs, out bool nearestIsChair, out Rigidbody nearestBody)
        {
            nearestIsChair = false; nearestBody = null;
            int n = Physics.SphereCastNonAlloc(origin, radius, dir, hits, dist, obstacleMask, QueryTriggerInteraction.Ignore);
            float best = dist;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                // colliders overlapping the start sphere come back at distance 0 with point zero: no usable direction
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                if (!Blocks(h, avoidChairs)) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    nearestIsChair = chairLayer >= 0 && h.collider.gameObject.layer == chairLayer;
                    nearestBody = h.rigidbody;
                }
            }
            return best;
        }

        bool Blocks(RaycastHit h, bool avoidChairs)
        {
            if (h.collider == null) return false;
            if (motor.Body != null && h.rigidbody == motor.Body) return false;
            if (h.transform.IsChildOf(transform)) return false; // our own character / stick / decor
            if (h.normal.y > 0.6f) return false;                  // floor, ramps: drive over them
            if (!avoidChairs && h.collider.gameObject.layer == chairLayer) return false;
            return true;
        }

        // ------------------------------------------------------------------ stuck handling

        void DetectStuck(ChairCommand cmd, float speed, float dt, BotGoal goal, Vector3 pos, Vector3 fwd, Vector3 toGoal)
        {
            if (motor.controlsLocked) return;
            bool trying = goal.desiredSpeed > 1f;

            // fast check: pushing at low speed, or full-lock turning that isn't yawing (caught on a desk corner)
            if (escape == EscapePhase.None && trying)
            {
                bool pushingNowhere = cmd.push && !cmd.brake && speed < StuckSpeed && motor.GroundedCount >= 2;
                bool pinnedTurn = Mathf.Abs(cmd.steer) > 0.8f && speed < 0.4f && Mathf.Abs(motor.YawRate) < 0.25f;
                if (pushingNowhere || pinnedTurn) lowSpeedPushTime += dt;
                else if (speed > StuckSpeed * 1.5f) lowSpeedPushTime = 0f;
                else lowSpeedPushTime = Mathf.Max(0f, lowSpeedPushTime - dt * 0.5f);

                if (lowSpeedPushTime >= StuckTime)
                {
                    lowSpeedPushTime = 0f;
                    BeginEscape(pos, fwd, toGoal, goal.avoidChairs);
                }
            }
            else if (!trying) lowSpeedPushTime = 0f;

            // repeated escapes decay once the bot is moving freely again
            if (speed > 2.5f && Time.time - lastStuckAt > RepeatWindow) stuckEvents = 0;

            // slow backstop (kept from the original brain): under 1 m of progress in two 4 s windows -> recovery
            if (Time.time >= progressCheckAt)
            {
                float moved = Vector3.Distance(transform.position, progressFrom);
                stuckTimer = (trying && moved < 1f) ? stuckTimer + 4f : 0f;
                progressFrom = transform.position;
                progressCheckAt = Time.time + 4f;
                if (stuckTimer >= 4f && escape == EscapePhase.None) BeginEscape(pos, fwd, toGoal, goal.avoidChairs);
                if (stuckTimer >= 8f) { RecoverRequested = true; stuckTimer = 0f; stuckEvents = 0; }
            }
        }

        void BeginEscape(Vector3 pos, Vector3 fwd, Vector3 toGoal, bool avoidChairs)
        {
            stuckEvents = Time.time - lastStuckAt < RepeatWindow ? stuckEvents + 1 : 1;
            lastStuckAt = Time.time;

            // too many escapes in a row: the spot is a trap, let the mode do its legal recovery (race: reset penalty)
            if (stuckEvents >= 4)
            {
                RecoverRequested = true;
                stuckEvents = 0;
                escape = EscapePhase.None;
                return;
            }

            Vector3 goalDir = toGoal.sqrMagnitude > 0.01f ? toGoal.normalized : fwd;
            Vector3 lowOrigin = pos + Vector3.up * 0.25f;
            Vector3 midOrigin = pos + Vector3.up * 0.6f;
            const float probe = 3f;

            // 1) nearest obstacle in 12 directions (30 degrees apart); chairs included, we are stuck on whatever it is
            const int Dirs = 12;
            Vector3 nearestDir = Vector3.zero; float nearest = probe;
            for (int i = 0; i < Dirs; i++)
            {
                Vector3 d = Quaternion.Euler(0, i * (360f / Dirs), 0) * fwd;
                float h = Mathf.Min(Ray(lowOrigin, d, probe, true), Cast(midOrigin, 0.15f, d, probe, true));
                if (h < nearest) { nearest = h; nearestDir = d; }
            }

            // 2) most open heading that still points roughly at the goal and away from the blocker
            float bestScore = float.MinValue; Vector3 bestDir = -fwd; float bestFree = 0f;
            for (int i = 0; i < Dirs; i++)
            {
                Vector3 d = Quaternion.Euler(0, i * (360f / Dirs), 0) * fwd;
                float free = Mathf.Min(Ray(lowOrigin, d, probe, avoidChairs), Cast(midOrigin, 0.3f, d, probe, avoidChairs));
                float score = free / probe + Vector3.Dot(d, goalDir) * 0.6f;
                if (nearestDir != Vector3.zero && Vector3.Dot(d, nearestDir) > 0.5f) score -= 1f;
                if (score > bestScore) { bestScore = score; bestDir = d; bestFree = free; }
            }
            escapeDir = bestDir;

            // back out only when the blocker is in front of us; if we backed into it, just drive away
            bool blockerAhead = nearestDir == Vector3.zero || Vector3.Dot(nearestDir, fwd) > -0.2f;
            if (blockerAhead)
            {
                escape = EscapePhase.Reverse;
                escapeUntil = Time.time + Mathf.Lerp(1.1f, 0.75f, skill); // sharper bots commit to a shorter reverse
            }
            else
            {
                escape = EscapePhase.Drive;
                driveUntil = Time.time + 0.9f;
            }

            // stuck repeatedly: aim past this waypoint and follow a local detour along the open heading
            if (stuckEvents >= 2)
            {
                waypointSkip = Mathf.Min(stuckEvents - 1, 3);
                skipUntil = Time.time + 6f;
                hasDetour = true;
                detourPoint = pos + escapeDir * Mathf.Max(1.5f, bestFree * 0.8f) + goalDir * 1.5f;
                detourPoint.y = pos.y;
                detourUntil = Time.time + 3f;
            }
        }

        float Ray(Vector3 origin, Vector3 dir, float dist, bool avoidChairs)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, hits, dist, obstacleMask, QueryTriggerInteraction.Ignore);
            float best = dist;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (!Blocks(h, avoidChairs)) continue;
                if (h.distance < best) best = h.distance;
            }
            return best;
        }
    }
}
