using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>
    /// Visual before/after harness for "one body part moves, unrelated parts warp" (Play mode, editor only). For every
    /// MENU_ rig (OCCMenuAudit.Build) it holds the rig (CharacterRig disabled), moves ONE bone at a time through a normal
    /// range and renders, per pose, the textured rider and a heat map: every vertex coloured by how far it strays from
    /// moving rigidly with its own dominant bone (grey &lt; 3 mm, yellow ~1 cm, orange ~2 cm, red &gt;= 3 cm). A turning
    /// head should only colour the neck; a raised arm only the shoulder / armpit; a red knee or collar is the defect.
    /// Writes Logs/inspection/pose/&lt;tag&gt;/pose_&lt;rig&gt;.png (rows: textured 3/4, heat 3/4, heat side, heat back;
    /// columns: the poses) and pose.md with the per-pose numbers.
    /// </summary>
    public static class OCCPoseCompare
    {
        struct Pose { public string name, bone; public Vector3 euler; public Pose(string n, string b, float x, float y, float z) { name = n; bone = b; euler = new Vector3(x, y, z); } }

        static readonly Pose[] Poses =
        {
            new Pose("rest", "", 0, 0, 0),
            new Pose("head turn 30", "Head", 0, 30, 0),
            new Pose("head turn -30", "Head", 0, -30, 0),
            new Pose("head down 20", "Head", 20, 0, 0),
            new Pose("head tilt 15", "Head", 0, 0, 15),
            new Pose("L arm raise 25", "ArmL", -25, 0, 0),
            new Pose("R arm raise 25", "ArmR", -25, 0, 0),
            new Pose("R arm out 20", "ArmR", 0, 0, 20),
            new Pose("torso lean 15", "Spine", 15, 0, 0),
            new Pose("torso side 12", "Spine", 0, 0, 12),
            new Pose("L leg kick 20", "LegL", 20, 0, 0),
            new Pose("R leg kick 20", "LegR", 20, 0, 0),
        };

        static Material heatMat;

        static Material HeatMat()
        {
            if (heatMat) return heatMat;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            heatMat = new Material(sh) { name = "OCC_Heat" };
            if (heatMat.HasProperty("_BaseColor")) heatMat.SetColor("_BaseColor", Color.white);
            heatMat.SetFloat("_Cull", 0f); // two-sided
            return heatMat;
        }

        static Color Heat(float d)
        {
            float cm = d * 100f;
            if (cm < 0.3f) return new Color(0.72f, 0.74f, 0.78f);
            if (cm < 1f) return Color.Lerp(new Color(0.72f, 0.74f, 0.78f), new Color(1f, 0.95f, 0.2f), (cm - 0.3f) / 0.7f);
            if (cm < 2f) return Color.Lerp(new Color(1f, 0.95f, 0.2f), new Color(1f, 0.55f, 0.1f), cm - 1f);
            if (cm < 3f) return Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(0.9f, 0.05f, 0.05f), cm - 2f);
            return new Color(0.75f, 0f, 0.1f);
        }

        /// <summary>Renders the sheets for every MENU_ rig. Returns the folder.</summary>
        public static string Capture(string tag, int cell = 230)
        {
            string dir = Core.InspectionRoot + "/pose/" + tag;
            Directory.CreateDirectory(dir);
            var md = new StringBuilder();
            md.AppendLine("# Pose compare " + tag + " (" + Core.Stamp() + ")");
            md.AppendLine();
            md.AppendLine("Per pose: vertices straying > 1 cm / > 2 cm from rigid motion with their own bone, split into OWN (the moved bone and its children: joint bending) and FOREIGN (every other bone: unrelated geometry dragged along = the defect); worst foreign cm.");
            md.AppendLine();
            md.AppendLine("| rig | pose | own > 1 cm | foreign > 1 cm | foreign > 2 cm | worst foreign cm (bone) |");
            md.AppendLine("|---|---|---|---|---|---|");

            var camGo = new GameObject("POSE_CAP"); var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.33f, 0.36f, 0.42f);
            int w = cell, h = Mathf.RoundToInt(cell * 1.2f);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            var heatGo = new GameObject("POSE_HEAT"); var hmf = heatGo.AddComponent<MeshFilter>(); var hmr = heatGo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = HeatMat();
            var hmesh = new Mesh { name = "PoseHeat" }; hmesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; hmf.sharedMesh = hmesh;
            heatGo.SetActive(false);

            var rigs = new List<ChairRig>();
            foreach (var r in Object.FindObjectsByType<ChairRig>()) if (r && r.name.StartsWith(OCCMenuAudit.Prefix)) rigs.Add(r);
            rigs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var rig in rigs)
            {
                var smr = Core.RiderSkin(rig); var s = SkinSampler.For(smr);
                var crig = rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
                if (s == null || !crig) continue;
                bool was = crig.enabled; crig.enabled = false;
                var bones = smr.bones; var rest = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].localRotation;
                var tris = s.mesh.triangles;
                hmesh.Clear(); hmesh.vertices = new Vector3[s.verts.Length]; hmesh.triangles = tris;
                var colors = new Color[s.verts.Length];
                // rest pose reference (what every vertex looks like before the move)
                var restPos = (Vector3[])s.SkinCurrent(smr).Clone();
                var sheet = new Texture2D(w * Poses.Length, h * 4, TextureFormat.RGB24, false);
                Transform t = rig.transform;
                Vector3 c = t.position + Vector3.up * (0.8f + 0.5f * Mathf.Max(0f, rig.chairDef.seatHeight - 0.5f));
                Vector3 f = t.forward, rr = t.right;
                Vector3[] views = { (f + rr * 0.8f).normalized, (f + rr * 0.8f).normalized, rr, (-f + rr * 0.3f).normalized };
                for (int pi = 0; pi < Poses.Length; pi++)
                {
                    var pose = Poses[pi];
                    int bi = -1; for (int i = 0; i < bones.Length; i++) if (bones[i].name == pose.bone) bi = i;
                    int follow = 0;
                    if (bi >= 0)
                    {
                        bones[bi].localRotation = rest[bi] * Quaternion.Euler(pose.euler);
                        for (int i = 0; i < bones.Length; i++) if (bones[i] == bones[bi] || bones[i].IsChildOf(bones[bi])) follow |= 1 << i;
                    }
                    var pos = s.SkinCurrent(smr);
                    // deviation from moving rigidly with the dominant bone, measured against the rest pose
                    var cur = new Matrix4x4[bones.Length];
                    for (int i = 0; i < bones.Length; i++) cur[i] = bones[i].localToWorldMatrix;
                    var restM = new Matrix4x4[bones.Length];
                    if (bi >= 0)
                    {
                        var keep = bones[bi].localRotation; bones[bi].localRotation = rest[bi];
                        for (int i = 0; i < bones.Length; i++) restM[i] = bones[i].localToWorldMatrix;
                        bones[bi].localRotation = keep;
                    }
                    int own1 = 0, for1 = 0, for2 = 0; float worst = 0f; int worstB = -1;
                    var hv = new Vector3[pos.Length];
                    for (int v = 0; v < pos.Length; v++)
                    {
                        int d = s.dom[v];
                        Vector3 rigidNow = bi >= 0 ? cur[d].MultiplyPoint3x4(restM[d].inverse.MultiplyPoint3x4(restPos[v])) : restPos[v];
                        float dev = (pos[v] - rigidNow).magnitude;
                        colors[v] = Heat(dev);
                        hv[v] = pos[v];
                        if (dev > 0.01f) { if (((1 << d) & follow) != 0) own1++; else { for1++; if (dev > 0.02f) for2++; if (dev > worst) { worst = dev; worstB = d; } } }
                    }
                    md.AppendLine("| " + rig.name + " | " + pose.name + " | " + own1 + " | " + for1 + " | " + for2 + " | " + (worst * 100f).ToString("0.0") + (worstB >= 0 ? " (" + s.boneNames[worstB] + ")" : "") + " |");
                    // row 0: textured; rows 1-3: heat
                    for (int row = 0; row < 4; row++)
                    {
                        bool heat = row > 0;
                        if (heat)
                        {
                            hmesh.vertices = hv; hmesh.colors = colors; hmesh.RecalculateBounds(); hmesh.RecalculateNormals();
                            heatGo.SetActive(true); smr.enabled = false;
                        }
                        cam.transform.position = c + views[row] * 3.0f + Vector3.up * (row == 3 ? 0.6f : 0.25f);
                        cam.transform.LookAt(c);
                        cam.Render();
                        RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, w, h), 0, 0); shot.Apply(); RenderTexture.active = null;
                        sheet.SetPixels(pi * w, (3 - row) * h, w, h, shot.GetPixels());
                        if (heat) { heatGo.SetActive(false); smr.enabled = true; }
                    }
                    if (bi >= 0) bones[bi].localRotation = rest[bi];
                }
                sheet.Apply();
                File.WriteAllBytes(dir + "/pose_" + rig.name + ".png", sheet.EncodeToPNG());
                Object.Destroy(sheet);
                for (int i = 0; i < bones.Length; i++) bones[i].localRotation = rest[i];
                crig.enabled = was;
            }
            File.WriteAllText(dir + "/pose.md", md.ToString());
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(camGo); Object.Destroy(shot); Object.Destroy(heatGo); Object.Destroy(hmesh);
            Core.WriteMarker(dir + "/_done.txt", "DONE " + Core.Stamp() + " columns: " + PoseNames());
            return dir;
        }

        static string PoseNames() { var l = new List<string>(); foreach (var p in Poses) l.Add(p.name); return string.Join(" | ", l); }
    }
}
