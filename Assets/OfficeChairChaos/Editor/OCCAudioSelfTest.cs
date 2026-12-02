using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Focused checks for the protein-bar music state and the chair sound decisions (OCC.MusicBoostState,
    /// OCC.ChairAudioRules), plus the pusher-skin rules (OCC.PushStick). The project has no Unity Test Framework, so,
    /// like QrSelfTest, this is a plain self-test: Tools/Office Chair Chaos/Audio Self Test, or Run(log) from code.
    /// </summary>
    public static class OCCAudioSelfTest
    {
        [MenuItem("Tools/Office Chair Chaos/Audio Self Test")]
        public static void RunFromMenu()
        {
            var log = new StringBuilder();
            bool ok;
            try { ok = Run(log); }
            catch (Exception e) { ok = false; log.Append("exception: " + e + "\n"); }
            if (ok) Debug.Log("[Audio Self Test] PASS\n" + log);
            else Debug.LogError("[Audio Self Test] FAIL\n" + log);
        }

        static int pass, fail;
        static StringBuilder L;

        static void Check(bool cond, string what)
        {
            if (cond) pass++; else fail++;
            L.Append(cond ? "  PASS " : "  FAIL ").Append(what).Append('\n');
        }

        static bool Near(float a, float b, float eps = 1e-3f) => Mathf.Abs(a - b) <= eps;

        static float Run(MusicBoostState s, float seconds, float dt = 1f / 60f)
        {
            float v = s.Current;
            if (!(dt > 0f)) return v; // a non-positive step would never finish
            int steps = Mathf.Min(100000, Mathf.CeilToInt(seconds / dt - 1e-4f));
            for (int i = 0; i < steps; i++) v = s.Step(dt);
            return v;
        }

        public static bool Run(StringBuilder log)
        {
            L = log; pass = 0; fail = 0;

            // ---------------- protein-bar music
            L.Append("MusicBoostState\n");
            var m = new MusicBoostState();
            Check(Near(m.Current, 1f) && Near(m.Target, 1f), "starts at normal speed");
            Check(m.BoostPitch >= 1.15f && m.BoostPitch <= 1.25f, "boost rate within 1.15..1.25 (" + m.BoostPitch + ")");
            m.Boost(true);
            Check(Near(m.Target, m.BoostPitch), "a boost raises the target");
            Check(m.Current < m.Target, "the change is eased, not instant");
            float up = Run(m, 0.25f);
            Check(Near(up, m.BoostPitch), "reaches the boost rate within 0.25 s (" + up.ToString("F3") + ")");
            m.Boost(true); // a second bar while boosted (stacked / refreshed)
            Check(Near(m.Target, m.BoostPitch), "a stacked bar does not compound (target " + m.Target.ToString("F3") + ")");
            Run(m, 1f);
            Check(Near(m.Current, m.BoostPitch), "stays at the boost rate while boosted, no runaway");
            m.Boost(false);
            Check(m.Boosted, "still boosted while one of two boosts remains");
            m.Boost(false);
            Check(!m.Boosted && Near(m.Target, 1f), "both ends return the target to normal");
            float mid = Run(m, 0.2f);
            Check(mid > 1.001f && mid < m.BoostPitch, "the return is gradual (" + mid.ToString("F3") + " after 0.2 s)");
            float down = Run(m, 1f);
            Check(Near(down, 1f), "back to normal within about 1 s (" + down.ToString("F3") + ")");
            m.Boost(false); m.Boost(false);
            Check(m.Boosts == 0 && Near(m.Target, 1f), "unpaired ends never go below zero");
            m.Boost(true);
            Check(m.Boosted, "and a later boost still works");
            m.Clear();
            Check(!m.Boosted, "Clear drops every boost (race teardown)");
            m.SetBase(1.12f); m.Boost(true);
            Check(Near(m.Target, 1.12f * m.BoostPitch), "final-lap base x boost multiply");
            m.Boost(false);
            Check(Near(m.Target, 1.12f), "boost end lands on the final-lap base, not 1.0");
            m.SetBase(1f); m.Snap();
            Check(Near(m.Current, 1f), "Snap jumps to the target");
            m.Boost(true); Run(m, 0.5f); m.Reset();
            Check(Near(m.Current, 1f) && !m.Boosted && Near(m.BasePitch, 1f), "Reset returns to a clean state");
            m.Boost(true); m.Step(-1f);
            Check(Near(m.Current, 1f), "a negative dt does nothing");
            m.Reset();

            // ---------------- chair sounds
            L.Append("ChairAudioRules\n");
            const float minDv = 1.6f;
            Check(ChairAudioRules.WallHitVolume(1.59f, minDv) == 0f, "wall hit: below threshold is silent");
            Check(ChairAudioRules.WallHitVolume(float.NaN, minDv) == 0f, "wall hit: NaN is silent");
            float v0 = ChairAudioRules.WallHitVolume(minDv, minDv), v1 = ChairAudioRules.WallHitVolume(4f, minDv), v2 = ChairAudioRules.WallHitVolume(30f, minDv);
            Check(Near(v0, 0.35f), "wall hit: just over the threshold is quiet (" + v0 + ")");
            Check(v1 > v0 && v2 >= v1, "wall hit: louder for harder hits");
            Check(Near(v2, 1f), "wall hit: capped at full volume");

            const float sp = 3.5f, slip = 2.2f, yaw = 1f;
            Check(!ChairAudioRules.SlideNow(true, true, true, 6f, 1.0f, 2f, sp, slip, yaw), "screech: an ordinary turn (little slip) is quiet");
            Check(!ChairAudioRules.SlideNow(true, true, true, 2f, 4f, 2f, sp, slip, yaw), "screech: too slow to screech");
            Check(!ChairAudioRules.SlideNow(true, true, true, 6f, 4f, 0.3f, sp, slip, yaw), "screech: sliding straight without yaw is quiet");
            Check(!ChairAudioRules.SlideNow(true, false, true, 6f, 4f, 2f, sp, slip, yaw), "screech: airborne is quiet");
            Check(!ChairAudioRules.SlideNow(false, true, true, 6f, 4f, 2f, sp, slip, yaw), "screech: not during results / teardown");
            Check(ChairAudioRules.SlideNow(true, true, true, 6f, 4f, -2f, sp, slip, yaw), "screech: a hard slide in either direction");
            bool sliding = false, fire; int fires = 0;
            float[] slips = { 3f, 3.5f, 2.5f, 1.6f, 2.4f, 1.0f, 3.0f };
            foreach (float s in slips)
            {
                bool now = ChairAudioRules.SlideNow(true, true, true, 6f, s, 2f, sp, slip, yaw);
                sliding = ChairAudioRules.NextSliding(sliding, now, true, true, s, slip, out fire);
                if (fire) fires++;
            }
            Check(fires == 2, "screech: one long drift fires once, a new slide after it settles fires again (" + fires + " fires)");
            sliding = ChairAudioRules.NextSliding(true, false, true, false, 3f, slip, out fire);
            Check(!sliding && !fire, "screech: leaving the ground clears the latch");
            Check(ChairAudioRules.EjectScreeches("impact") && ChairAudioRules.EjectScreeches("pen") && ChairAudioRules.EjectScreeches("rammed"), "screech: real wipeouts screech");
            Check(!ChairAudioRules.EjectScreeches("reset") && !ChairAudioRules.EjectScreeches("fell") && !ChairAudioRules.EjectScreeches("external"), "screech: resets and falls do not");

            ChairAudioRules.RollTarget(true, 0.2f, 0.4f, 8f, 0.35f, 0.85f, 1.15f, out float rv, out float rp);
            Check(rv == 0f && Near(rp, 0.85f), "roll: silent below the minimum speed");
            ChairAudioRules.RollTarget(true, 4f, 0.4f, 8f, 0.35f, 0.85f, 1.15f, out float rv1, out float rp1);
            ChairAudioRules.RollTarget(true, 8f, 0.4f, 8f, 0.35f, 0.85f, 1.15f, out float rv2, out float rp2);
            Check(rv1 > 0f && rv2 > rv1 && rp2 > rp1, "roll: louder and higher with speed");
            Check(Near(rv2, 0.35f) && Near(rp2, 1.15f), "roll: full volume and pitch at full speed");
            ChairAudioRules.RollTarget(false, 8f, 0.4f, 8f, 0.35f, 0.85f, 1.15f, out float rv3, out _);
            Check(rv3 == 0f, "roll: silent when not audible (airborne, sound off, match over)");

            // ---------------- pusher skins
            L.Append("Pusher skins\n");
            var reg = ContentRegistry.Instance;
            if (reg != null && reg.characters != null && reg.characters.Count > 0)
            {
                foreach (var ch in reg.characters)
                {
                    bool designated = PushStick.HasDesignatedStick(ch);
                    bool expect = ch.id == "C02" || ch.id == "C04" || ch.id == "C05" || (!string.IsNullOrEmpty(ch.stickId) && ch.stickId != "stick_broom");
                    Check(designated == expect, ch.id + " " + ch.displayName + ": " + (designated ? "own stick " + PushStick.StickIdFor(ch) : "skins allowed"));
                }
            }
            else Check(false, "ContentRegistry has characters");
            Check(PushStick.PusherIds[0] == "" && PushStick.PusherNames[0] == "Broom handle", "skin 0 is the default broom handle");
            Check(PushStick.PusherIds.Length == PushStick.PusherNames.Length && PushStick.PusherIds.Length == PushStick.PusherBlurbs.Length, "skin tables line up");
            foreach (var id in PushStick.PusherIds)
            {
                if (id == "") continue;
                var e = reg != null ? reg.PropEntryFor(id) : null;
                Check(e != null && e.model, id + " has a registered model");
            }
            Check(PushStick.PusherIndex("stick_broom") == 0 && PushStick.PusherIndex(null) == 0, "unknown or old saved skins fall back to the broom");

            L.Append("TOTAL pass " + pass + " fail " + fail + "\n");
            return fail == 0;
        }
    }
}
