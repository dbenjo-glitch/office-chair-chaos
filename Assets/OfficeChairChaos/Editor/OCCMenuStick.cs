using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>Menu stick clearance report (Play mode, editor only): for every MENU_ rig, rider skin samples inside the
    /// stick (ignoring the fingers within HandGripRadius of the stick hand and the stick forearm within HandExclude, as
    /// OCCValidation does), chair vertices inside it, the closest gaps, and the stick hand's distance from the stick axis
    /// (is the stick at the hand). Writes Logs/inspection/menu/&lt;tag&gt;/sticks.md and returns the table.</summary>
    public static class OCCMenuStick
    {
        public static string Report(string tag)
        {
            var sb = new StringBuilder();
            sb.AppendLine("| rig | body samples inside | closest body cm (bone, % up) | chair verts inside | closest chair cm | hand to axis cm |");
            sb.AppendLine("|---|---|---|---|---|---|");
            var rigs = new List<ChairRig>();
            foreach (var r in Object.FindObjectsByType<ChairRig>()) if (r && r.name.StartsWith(OCCMenuAudit.Prefix)) rigs.Add(r);
            rigs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var rig in rigs)
            {
                if (!Core.StickAxis(rig, out var tip, out var axis, out float len, out float rad, out var vis)) { sb.AppendLine("| " + rig.name + " | no stick | | | | |"); continue; }
                var smr = Core.RiderSkin(rig); var s = smr ? SkinSampler.For(smr) : null;
                var crig = rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
                if (s == null || !crig) continue;
                var wq = s.SkinCurrent(smr);
                // real thickness per section (PushStick.MeasureSections); the widest-part radius overstates a thin shaft
                var sec = PushStick.MeasureSections(vis, tip, axis, PushStick.SectionBins, out float secLen);
                float SecR(float t) => secLen > 1e-3f ? sec[Mathf.Clamp(Mathf.FloorToInt(t / secLen * sec.Length), 0, sec.Length - 1)] : rad;
                bool right = rig.pushStick ? rig.pushStick.rightHanded : true;
                Vector3 hand = crig.HandWorld(right);
                int stickArm = s.BoneMask(right ? "ArmR" : "ArmL");
                float gr = OCCValidation.HandGripRadius, ex = OCCValidation.HandExclude;
                float minD = float.MaxValue; int pen = 0; string bone = "-"; float minT = 0f;
                for (int i = 0; i < wq.Length; i++)
                {
                    var p = wq[i]; float dh = (p - hand).sqrMagnitude;
                    if (dh < gr * gr) continue;
                    if (dh < ex * ex && s.WeightOn(i, stickArm) >= 0.5f) continue;
                    float d0 = Core.SegDist(p, tip, axis, len, out float t);
                    float d = d0 - SecR(t);
                    if (d < 0f) pen++;
                    if (d < minD) { minD = d; bone = s.DominantName(i); minT = t; }
                }
                int cpen = 0; float cmin = float.MaxValue;
                if (rig.visualRoot)
                    foreach (var mf in rig.visualRoot.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!mf.sharedMesh || !mf.sharedMesh.isReadable || (rig.characterVisual && mf.transform.IsChildOf(rig.characterVisual))) continue;
                        var v = mf.sharedMesh.vertices; int st = Mathf.Max(1, v.Length / 3000);
                        for (int i = 0; i < v.Length; i += st)
                        {
                            float d = Core.SegDist(mf.transform.TransformPoint(v[i]), tip, axis, len, out float tc) - SecR(tc);
                            if (d < 0f) cpen++;
                            if (d < cmin) cmin = d;
                        }
                    }
                float hd = Core.SegDist(hand, tip, axis, len, out _);
                sb.AppendLine("| " + rig.name + " | " + pen + " | " + (minD * 100f).ToString("0.0") + " (" + bone + ", " + (minT / Mathf.Max(0.01f, len) * 100f).ToString("0") + "%) | "
                              + cpen + " | " + (cmin * 100f).ToString("0.0") + " | " + (hd * 100f).ToString("0.0") + " |");
            }
            string dir = Core.InspectionRoot + "/menu/" + tag; Directory.CreateDirectory(dir);
            File.WriteAllText(dir + "/sticks.md", "# Menu stick clearance " + tag + " (" + Core.Stamp() + ")\n\n" + sb);
            return sb.ToString();
        }
    }
}
