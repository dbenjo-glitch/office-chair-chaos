using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Editor-only per-frame probes for things the snapshot validation cannot see (Play mode). Each probe samples every
    /// editor update for a while and writes a plain-text summary file, so it can be started from a RunCommand and read
    /// back later.
    /// </summary>
    public static class OCCProbe
    {
        class StickRec
        {
            public ChairRig rig; public string name;
            public int frames, pinnedFrames, strokes; public bool wasPinned;
            public float pinnedTime, maxPinnedLift, minLift = float.MaxValue, sumPinnedSpeed, maxPinnedSpeed;
            public float coastFrames, coastSkidFrames; // moving > 0.3 m/s, not pinned, tip within 1 cm of the floor
            public Vector3 lastTip; public bool haveLast;
            public float maxSpeed;
        }

        static readonly List<StickRec> stick = new List<StickRec>();
        static double stickEnd;
        static string stickOut;
        static float lastT;

        /// <summary>Samples every live ChairRig whose name starts with prefix (and that has a shown PushStick) for
        /// seconds of game time, while the caller drives the chairs (e.g. motor.command push). Writes the summary to
        /// outPath: per rig the pinned share of frames, max tip lift on pinned frames, tip world speed on pinned frames,
        /// strokes seen and coast skid frames (tip on the floor while the chair moves and nothing is pinned).</summary>
        public static void StartStickProbe(string prefix, float seconds, string outPath)
        {
            stick.Clear();
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
                if (rig && rig.name.StartsWith(prefix) && rig.pushStick) stick.Add(new StickRec { rig = rig, name = rig.name });
            stickEnd = Time.time + seconds;
            stickOut = outPath;
            lastT = Time.time;
            EditorApplication.update -= StickTick;
            EditorApplication.update += StickTick;
        }

        static void StickTick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= StickTick; return; }
            float t = Time.time, dt = t - lastT;
            if (dt <= 0f) return;
            lastT = t;
            foreach (var r in stick)
            {
                if (!r.rig || !r.rig.pushStick) continue;
                var ps = r.rig.pushStick;
                Vector3 tip = ps.TipWorld;
                float lift = tip.y - ps.TipFloorY;
                float v = r.rig.motor ? r.rig.motor.Speed : 0f;
                r.frames++;
                r.minLift = Mathf.Min(r.minLift, lift);
                float spd = r.haveLast ? new Vector2(tip.x - r.lastTip.x, tip.z - r.lastTip.z).magnitude / dt : 0f;
                if (ps.TipPinned)
                {
                    if (!r.wasPinned) r.strokes++;
                    r.pinnedFrames++; r.pinnedTime += dt;
                    r.maxPinnedLift = Mathf.Max(r.maxPinnedLift, lift);
                    if (r.haveLast && r.wasPinned) { r.sumPinnedSpeed += spd; r.maxPinnedSpeed = Mathf.Max(r.maxPinnedSpeed, spd); }
                }
                else if (Mathf.Abs(v) > 0.3f)
                {
                    r.coastFrames++;
                    if (lift < 0.01f) r.coastSkidFrames++;
                }
                r.maxSpeed = Mathf.Max(r.maxSpeed, Mathf.Abs(v));
                r.wasPinned = ps.TipPinned; r.lastTip = tip; r.haveLast = true;
            }
            if (t < stickEnd) return;
            EditorApplication.update -= StickTick;
            var sb = new StringBuilder("rig | frames | pinned% | strokes | pinned s/stroke | max pinned lift cm | mean / max pinned tip speed m/s | min lift cm | coast frames | coast skid frames | max chair speed\n");
            foreach (var r in stick)
            {
                int moving = Mathf.Max(1, r.pinnedFrames - r.strokes);
                sb.Append(r.name).Append(" | ").Append(r.frames).Append(" | ").Append((100f * r.pinnedFrames / Mathf.Max(1, r.frames)).ToString("F0"))
                  .Append(" | ").Append(r.strokes).Append(" | ").Append((r.pinnedTime / Mathf.Max(1, r.strokes)).ToString("F2"))
                  .Append(" | ").Append((r.maxPinnedLift * 100f).ToString("F1")).Append(" | ").Append((r.sumPinnedSpeed / moving).ToString("F2")).Append(" / ").Append(r.maxPinnedSpeed.ToString("F2"))
                  .Append(" | ").Append((r.minLift == float.MaxValue ? 0f : r.minLift * 100f).ToString("F1")).Append(" | ").Append(r.coastFrames).Append(" | ").Append(r.coastSkidFrames)
                  .Append(" | ").Append(r.maxSpeed.ToString("F1")).Append('\n');
            }
            File.WriteAllText(stickOut, sb.ToString());
        }
    }
}
