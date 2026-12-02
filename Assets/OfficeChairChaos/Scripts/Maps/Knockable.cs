using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Small clutter (cones, boxes, bins, bottles) that a moving chair sends flying.
    /// Until it is hit the prop is only a trigger, so it can never slow or stop a chair. When hit it switches its whole
    /// hierarchy to the "Ragdoll" layer, which GameRoot sets to ignore the Chair layer, so the flying prop can never push
    /// a chair either. All chair, bot and camera queries use QueryTriggerInteraction.Ignore and exclude Ragdoll.
    /// The launch is capped (a short hop, biased away from the racing lane when the map supplies an outward direction),
    /// and a fired prop is never left lying around: once it comes to rest (or MaxFlightTime after the hit) it shrinks
    /// away, is put back at its spawn pose as an unfired trigger, and grows back in. So knocks read as a splash, the lane
    /// never fills with debris that chairs ghost through, and the dressing is intact for the next lap.
    /// No Update: everything happens in one OnTriggerEnter plus a few short InvokeRepeatings (no allocations).
    /// </summary>
    public class Knockable : MonoBehaviour
    {
        public float triggerRadius = 0.45f;
        public float knockMass = 3f;
        public float minSpeed = 1.5f;

        // ---- launch and clean-up tuning (same on every map) ----
        // The old launch was the chair's full velocity x 1.1 + 2.5 m/s up, uncapped: a boosted chair threw a prop
        // ~12 m/s, 5-10 m down the track, where it lay in the lane for 20 s and could tunnel the 0.25 m partitions.
        const float LaunchCarry = 0.6f;          // share of the chair's horizontal velocity the prop takes
        const float MaxLaunchSpeed = 4f;         // m/s, horizontal cap (with friction it stops within ~2-3 m)
        const float LaunchUp = 2f;               // m/s, a visible hop (~0.4 s in the air)
        const float OutwardPush = 1.5f;          // m/s added along `outward` (away from the racing line), inside the cap
        const float LaunchSpin = 6f;             // rad/s, random tumble at launch
        const float MaxSpin = 10f;               // rad/s, maxAngularVelocity
        const float SpinDamping = 0.5f;          // angularDamping, so it stops tumbling quickly
        const float MaxDepenetration = 3f;       // m/s, no violent pop out of a wall or another prop
        const float Friction = 0.8f;             // grippy, so a landed prop stops instead of sliding into the lane
        const float FirstRestCheck = 0.6f;       // s after the hit before "at rest" can be true (it is still in the air)
        const float RestCheckInterval = 0.25f;   // s
        const float RestSpeed = 0.2f;            // m/s, linear speed below which the prop counts as settled
        const float RestSpin = 1f;               // rad/s, angular speed below which the prop counts as settled
        const float MaxFlightTime = 3f;          // s after the hit: shrink away even if still moving (never freeze it)
        const float HiddenTime = 1.5f;           // s spent fully shrunk at the spawn spot before it grows back
        const float HiddenScale = 0.01f;         // not 0: a zero-scaled transform makes degenerate collider shapes
        const int ScaleSteps = 10;
        const float ScaleInterval = 0.05f;       // 10 x 0.05 = 0.5 s shrink, 0.5 s grow
        const float ArmRetry = 0.25f;            // s between re-arm attempts while a chair sits on the spawn spot

        // Shared by every knockable (created once). Domain reload is off: cleared each play session.
        static PhysicsMaterial propMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { propMat = null; }

        SphereCollider trigger;
        BoxCollider box;
        Rigidbody body;
        bool fired;
        float firedAt;
        Vector3 outward;
        int scaleStep;
        Vector3 spawnPos;
        Quaternion spawnRot;
        Vector3 spawnScale;
        int spawnLayer;
        int chairMask;

        void Awake()
        {
            int chairLayer = LayerMask.NameToLayer("Chair");
            chairMask = chairLayer >= 0 ? 1 << chairLayer : 0;
            var b = ModelFitter.LocalBounds(transform, transform);
            float midY = b.size.y > 0.01f ? b.center.y : 0.3f;
            trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = triggerRadius;
            trigger.center = new Vector3(0f, midY, 0f);

            // the solid box exists from the start but stays disabled until the hit (and again after every reset)
            if (!propMat) propMat = new PhysicsMaterial("knockable") { dynamicFriction = Friction, staticFriction = Friction, bounciness = 0.1f, frictionCombine = PhysicsMaterialCombine.Maximum };
            box = gameObject.AddComponent<BoxCollider>();
            if (b.size.sqrMagnitude > 1e-6f)
            {
                box.center = b.center;
                box.size = new Vector3(Mathf.Max(0.05f, b.size.x), Mathf.Max(0.05f, b.size.y), Mathf.Max(0.05f, b.size.z));
            }
            else
            {
                box.center = new Vector3(0f, 0.15f, 0f);
                box.size = Vector3.one * 0.3f;
            }
            box.sharedMaterial = propMat;
            box.enabled = false;

            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = true;
            body.interpolation = RigidbodyInterpolation.None;

            spawnPos = transform.localPosition;
            spawnRot = transform.localRotation;
            spawnScale = transform.localScale;
            spawnLayer = gameObject.layer;
        }

        /// <summary>Map-specific setup, called by MapBuilder right after AddComponent. radius: trigger radius (m), so a
        /// prop near the lane edge can keep its trigger outside the painted line. outwardDir: horizontal direction away
        /// from the racing line (zero = no bias, e.g. arenas without a track).</summary>
        public void Configure(float radius, Vector3 outwardDir)
        {
            triggerRadius = radius;
            if (trigger) trigger.radius = radius;
            outwardDir.y = 0f;
            outward = outwardDir.sqrMagnitude > 1e-6f ? outwardDir.normalized : Vector3.zero;
        }

        void OnTriggerEnter(Collider other)
        {
            if (fired) return;
            if (other.isTrigger) return;
            var rb = other.attachedRigidbody;
            if (rb == null || rb == body) return;
            if (rb.GetComponent<ChairMotor>() == null) return;
            Vector3 v = rb.linearVelocity;
            if (v.magnitude <= minSpeed) return;
            fired = true;
            firedAt = Time.time;

            int rag = LayerMask.NameToLayer("Ragdoll");
            if (rag >= 0) Mats.SetLayerRecursive(gameObject, rag);
            trigger.enabled = false;
            box.enabled = true;

            body.isKinematic = false; // dynamic first: continuous modes other than speculative are invalid on kinematic bodies
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.detectCollisions = true;
            body.mass = knockMass;
            // the body was created while only the trigger sphere was enabled (triggers add no mass), so recompute the
            // centre of mass and inertia from the box now, or it could tumble about its base pivot with a default tensor
            body.ResetCenterOfMass();
            body.ResetInertiaTensor();
            body.maxAngularVelocity = MaxSpin;
            body.maxDepenetrationVelocity = MaxDepenetration;
            body.angularDamping = SpinDamping;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            Vector3 flat = new Vector3(v.x, 0f, v.z) * LaunchCarry + outward * OutwardPush;
            flat = Vector3.ClampMagnitude(flat, MaxLaunchSpeed);
            body.linearVelocity = flat + Vector3.up * LaunchUp;
            body.angularVelocity = Random.insideUnitSphere * LaunchSpin;
            Sfx.Play("thud", transform.position, 0.4f, 1.3f);

            InvokeRepeating(nameof(CheckRest), FirstRestCheck, RestCheckInterval);
        }

        /// <summary>Start the shrink-and-reset once the prop is at rest, or MaxFlightTime after the hit at the latest.
        /// It keeps simulating while it shrinks: a moving prop is never frozen in place.</summary>
        void CheckRest()
        {
            if (!body) return;
            bool still = body.linearVelocity.sqrMagnitude < RestSpeed * RestSpeed && body.angularVelocity.sqrMagnitude < RestSpin * RestSpin;
            if (!still && Time.time - firedAt < MaxFlightTime) return;
            CancelInvoke(nameof(CheckRest));
            scaleStep = 0;
            InvokeRepeating(nameof(ShrinkStep), 0f, ScaleInterval);
        }

        /// <summary>One step of the scale-down (InvokeRepeating, no Update, no allocations). Ends in ResetToSpawn.</summary>
        void ShrinkStep()
        {
            scaleStep++;
            if (scaleStep >= ScaleSteps)
            {
                CancelInvoke(nameof(ShrinkStep));
                ResetToSpawn();
                return;
            }
            float k = 1f - (float)scaleStep / ScaleSteps;
            transform.localScale = spawnScale * Mathf.Max(HiddenScale, k * k);
        }

        /// <summary>Back to the unfired state at the spawn pose: kinematic, trigger only, original layer. Grows back in
        /// after HiddenTime and re-arms when fully grown.</summary>
        void ResetToSpawn()
        {
            if (body)
            {
                body.linearVelocity = Vector3.zero;   // while still dynamic (setting velocity on a kinematic body warns)
                body.angularVelocity = Vector3.zero;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete; // before kinematic, see OnTriggerEnter
                body.isKinematic = true;
            }
            if (box) box.enabled = false;
            transform.localPosition = spawnPos;
            transform.localRotation = spawnRot;
            transform.localScale = spawnScale * HiddenScale;
            Mats.SetLayerRecursive(gameObject, spawnLayer);
            scaleStep = 0;
            InvokeRepeating(nameof(GrowStep), HiddenTime, ScaleInterval);
        }

        void GrowStep()
        {
            scaleStep++;
            float k = Mathf.Clamp01((float)scaleStep / ScaleSteps);
            transform.localScale = spawnScale * Mathf.Max(HiddenScale, k * (2f - k)); // ease out
            if (scaleStep < ScaleSteps) return;
            CancelInvoke(nameof(GrowStep));
            transform.localScale = spawnScale;
            TryArm();
        }

        /// <summary>Re-enable the trigger, unless a chair is sitting on the spawn spot: enabling a trigger that overlaps a
        /// chair fires OnTriggerEnter on the next step, so a chair hugging the wall would knock, reset and re-knock the
        /// same prop in a loop. Retries every ArmRetry until the spot is clear (allocation-free query).</summary>
        void TryArm()
        {
            if (chairMask != 0 && trigger
                && Physics.CheckSphere(transform.TransformPoint(trigger.center), triggerRadius, chairMask, QueryTriggerInteraction.Ignore))
            {
                Invoke(nameof(TryArm), ArmRetry);
                return;
            }
            if (trigger) trigger.enabled = true;
            fired = false;
        }
    }
}
