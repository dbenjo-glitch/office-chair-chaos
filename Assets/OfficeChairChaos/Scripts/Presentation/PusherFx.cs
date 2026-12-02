using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Per-skin feedback on each push stroke (PushStick.OnPush): the leaf blower puffs air and leaves out of its nozzle
    /// with a motor whoosh, the pool noodle boings, the rowing paddle swishes. Cosmetic only: the push itself (force,
    /// timing) is the same for every pusher, so a skin never changes how a chair handles.
    /// Sounds only for chairs near the camera (four chairs pushing twice a second would be a wall of noise).
    /// </summary>
    public static class PusherFx
    {
        public static bool Enabled = true;
        public static float SoundRange = 14f;   // m from the camera
        public static float BlowerVolume = 0.32f, BoingVolume = 0.3f, SwishVolume = 0.28f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled = true; SoundRange = 14f; BlowerVolume = 0.32f; BoingVolume = 0.3f; SwishVolume = 0.28f; }

        public static bool HasFx(string stickId) => stickId == "stick_blower" || stickId == "stick_noodle" || stickId == "stick_paddle";

        /// <summary>One stroke. tip = the stick's floor end, back = the direction the chair is pushed away from
        /// (opposite its travel), owner = the stick (holds the blower's particle system).</summary>
        public static void OnStroke(string stickId, Vector3 tip, Vector3 back, Transform owner, ref ParticleSystem blowerFx)
        {
            if (!Enabled || !HasFx(stickId)) return;
            var cam = Camera.main;
            bool near = cam && (cam.transform.position - tip).sqrMagnitude < SoundRange * SoundRange;
            switch (stickId)
            {
                case "stick_blower":
                    if (near) Sfx.Play("blower", tip, BlowerVolume, Random.Range(0.93f, 1.07f));
                    if (!blowerFx) blowerFx = MakeBlowerFx(owner);
                    if (blowerFx)
                    {
                        var t = blowerFx.transform;
                        t.position = tip + Vector3.up * 0.05f;
                        Vector3 dir = back; dir.y = 0f;
                        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
                        t.rotation = Quaternion.LookRotation((dir.normalized + Vector3.up * 0.35f).normalized, Vector3.up);
                        blowerFx.Emit(10);
                    }
                    break;
                case "stick_noodle":
                    if (near) Sfx.Play("boing", tip, BoingVolume, Random.Range(0.9f, 1.12f));
                    break;
                case "stick_paddle":
                    if (near) Sfx.Play("swish", tip, SwishVolume, Random.Range(0.92f, 1.08f));
                    break;
            }
        }

        /// <summary>A small world-space burst: dust puffs and leaf bits fanning out of the nozzle and settling.</summary>
        static ParticleSystem MakeBlowerFx(Transform owner)
        {
            if (!owner) return null;
            var go = new GameObject("BlowerFx");
            go.transform.SetParent(owner, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.6f;
            main.maxParticles = 60;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.82f, 0.74f), 0f), new GradientColorKey(new Color(0.42f, 0.62f, 0.2f), 0.35f),
                                 new GradientColorKey(new Color(0.85f, 0.5f, 0.15f), 0.7f), new GradientColorKey(new Color(0.55f, 0.35f, 0.18f), 1f) },
                         new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.9f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 22f; shape.radius = 0.03f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.Particle(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
