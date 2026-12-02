using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Core = OCC.EditorTools.OCCInspectCore;

namespace OCC.EditorTools
{
    /// <summary>
    /// Main-menu character audit (Play mode, editor only). Builds menu-preview rigs (ChairFactory.Build preview: true,
    /// exactly what GameRoot.RefreshPreview shows) named MENU_&lt;chair&gt;_&lt;char&gt; and:
    ///  * CrossTalk: holds the rig still (CharacterRig disabled), rotates ONE bone at a time through a normal range and
    ///    measures how far vertices that belong to OTHER bones (dominant weight) are dragged along, plus the worst edge
    ///    stretch the move causes. "Head turn pulls the shoulder" shows up as Head -> ArmL / Spine rows.
    ///  * Sheets: one contact sheet per rig with 8 views (front, back, left, right, two 3/4, elevated, menu camera) at
    ///    the live idle pose.
    /// Output: Logs/inspection/menu/&lt;tag&gt;/ (crosstalk.md, sheet_&lt;rig&gt;.png, _done.txt).
    /// </summary>
    public static class OCCMenuAudit
    {
        public const string Prefix = "MENU_";
        static readonly Vector3 Origin = new Vector3(6000f, 0f, 6000f);

        /// <summary>Destroys previous MENU_ rigs and builds one preview rig per chair x character (null = all).</summary>
        public static int Build(string chairs = "H01", string chars = null, string wheelId = "W03")
        {
            Clear();
            Core.MakeStage(Prefix + "STAGE", Origin + new Vector3(30f, 0f, 30f), 120f, 120f);
            var cl = Core.Chairs(string.IsNullOrEmpty(chairs) ? null : chairs.Split(','));
            var ch = Core.Characters(string.IsNullOrEmpty(chars) ? null : chars.Split(','));
            var wheel = Core.Wheel(string.IsNullOrEmpty(wheelId) ? "W03" : wheelId);
            int n = 0;
            for (int r = 0; r < cl.Count; r++)
                for (int c = 0; c < ch.Count; c++)
                {
                    var rig = ChairFactory.Build(cl[r], ch[c], wheel, Origin + new Vector3(c * 8f, 0f, r * 8f), Quaternion.Euler(0, 180f, 0), true);
                    rig.gameObject.name = Prefix + cl[r].id + "_" + ch[c].id;
                    n++;
                }
            return n;
        }

        public static void Clear()
        {
            foreach (var rig in Object.FindObjectsByType<ChairRig>()) if (rig && rig.name.StartsWith(Prefix)) Object.DestroyImmediate(rig.gameObject); // immediate: a rebuild in the same frame must not overlap the old rigs
            var st = GameObject.Find(Prefix + "STAGE"); if (st) Object.DestroyImmediate(st);
        }

        static string Dir(string tag)
        {
            var d = Core.InspectionRoot + "/menu/" + tag;
            Directory.CreateDirectory(d);
            return d;
        }

        // ------------------------------------------------------------------ cross-talk
        struct Test { public string bone; public Vector3 euler; public Test(string b, float x, float y, float z) { bone = b; euler = new Vector3(x, y, z); } }

        static readonly Test[] Tests =
        {
            new Test("Head", 0, 30, 0), new Test("Head", 0, -30, 0), new Test("Head", 20, 0, 0), new Test("Head", -15, 0, 0), new Test("Head", 0, 0, 15),
            new Test("ArmL", 20, 0, 0), new Test("ArmL", -20, 0, 0), new Test("ArmL", 0, 0, -15),
            new Test("ArmR", 20, 0, 0), new Test("ArmR", -20, 0, 0), new Test("ArmR", 0, 0, 15),
            new Test("Spine", 12, 0, 0), new Test("Spine", -10, 0, 0), new Test("Spine", 0, 0, 10),
            new Test("LegL", 15, 0, 0), new Test("LegR", 15, 0, 0), new Test("LegL", 0, 8, 0),
        };

        /// <summary>Runs the one-bone-at-a-time test on every MENU_ rig and writes crosstalk.md. Returns the path.</summary>
        public static string CrossTalk(string tag, float foreignCm = 1.5f)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Menu cross-talk " + tag + " (" + Core.Stamp() + ")");
            sb.AppendLine();
            sb.AppendLine("One bone rotated alone (CharacterRig held). 'foreign' = vertices whose dominant bone is another bone (the tested bone's own skin and the vertices it shares with it are expected to move). Per test: foreign vertices moved > " + foreignCm + " cm (count / worst cm and where), and the worst edge stretch the move adds (x rest; > 1.4 = visible stretch).");
            sb.AppendLine();
            sb.AppendLine("| rig | test | foreign moved | worst foreign (bone, cm, height in body %, side) | worst edge stretch (edge's bones) |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
            {
                if (!rig || !rig.name.StartsWith(Prefix)) continue;
                var smr = Core.RiderSkin(rig); var s = SkinSampler.For(smr);
                var crig = rig.characterVisual ? rig.characterVisual.GetComponent<CharacterRig>() : null;
                if (s == null || !crig) { sb.AppendLine("| " + rig.name + " | - | no skin | | |"); continue; }
                bool was = crig.enabled; crig.enabled = false;
                var bones = smr.bones; var restRot = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) restRot[i] = bones[i].localRotation;
                var basePos = (Vector3[])s.SkinCurrent(smr).Clone(); // SkinCurrent reuses its buffer
                var root = rig.characterVisual;
                float yMin = float.MaxValue, yMax = float.MinValue;
                foreach (var p in basePos) { float y = root.InverseTransformPoint(p).y; yMin = Mathf.Min(yMin, y); yMax = Mathf.Max(yMax, y); }
                var baseLen = EdgeLens(s, basePos);
                foreach (var t in Tests)
                {
                    int bi = -1;
                    for (int i = 0; i < bones.Length; i++) if (bones[i].name == t.bone) bi = i;
                    if (bi < 0) continue;
                    bones[bi].localRotation = restRot[bi] * Quaternion.Euler(t.euler);
                    var pos = s.SkinCurrent(smr);
                    // the tested bone and its children (rotating the spine legitimately carries head and arms)
                    int follow = 0;
                    for (int i = 0; i < bones.Length; i++) if (bones[i] == bones[bi] || bones[i].IsChildOf(bones[bi])) follow |= 1 << i;
                    int moved = 0; float worst = 0f; int worstV = -1;
                    for (int v = 0; v < pos.Length; v++)
                    {
                        if (((1 << s.dom[v]) & follow) != 0) continue;
                        if (s.WeightOn(v, follow) > 0.2f) continue; // shares the moved bones: expected to follow
                        float d = (pos[v] - basePos[v]).magnitude;
                        if (d > foreignCm * 0.01f) moved++;
                        if (d > worst) { worst = d; worstV = v; }
                    }
                    var len = EdgeLens(s, pos);
                    float st = 1f; int se = -1, over = 0;
                    for (int e = 0; e < len.Length; e++)
                    {
                        if (baseLen[e] < 0.004f) continue;            // seam / sliver edges: ratios meaningless
                        float r = len[e] / baseLen[e];
                        float k = Mathf.Max(r, 1f / Mathf.Max(1e-3f, r));
                        if (k > 1.4f) over++;
                        if (k > st) { st = k; se = e; }
                    }
                    bones[bi].localRotation = restRot[bi];
                    string where = "-";
                    if (worstV >= 0)
                    {
                        var lp = root.InverseTransformPoint(basePos[worstV]);
                        where = s.boneNames[s.dom[worstV]] + " " + (worst * 100f).ToString("0.0") + " cm @" + ((lp.y - yMin) / Mathf.Max(0.01f, yMax - yMin) * 100f).ToString("0") + "% " + (lp.x > 0.03f ? "R" : lp.x < -0.03f ? "L" : "C");
                    }
                    string edge = se >= 0 ? "x" + st.ToString("0.00") + " (" + s.boneNames[s.dom[s.ea[se]]] + "-" + s.boneNames[s.dom[s.eb[se]]] + "), " + over + " edges > x1.4" : "-";
                    sb.AppendLine("| " + rig.name + " | " + t.bone + " " + t.euler.ToString("0") + " | " + moved + " | " + where + " | " + edge + " |");
                }
                for (int i = 0; i < bones.Length; i++) bones[i].localRotation = restRot[i];
                crig.enabled = was;
            }
            var path = Dir(tag) + "/crosstalk.md";
            File.WriteAllText(path, sb.ToString());
            return path;
        }

        static float[] EdgeLens(SkinSampler s, Vector3[] pos)
        {
            var l = new float[s.ea.Length];
            for (int e = 0; e < l.Length; e++) l[e] = (pos[s.ea[e]] - pos[s.eb[e]]).magnitude;
            return l;
        }

        // ------------------------------------------------------------------ live idle scan
        class IdleRec
        {
            public ChairRig rig; public SkinnedMeshRenderer smr; public SkinSampler s; public Transform[] bones;
            public Quaternion[] rest; public Vector3[] eMin, eMax; public float[] devMax; public int frames;
        }
        static readonly List<IdleRec> idle = new List<IdleRec>();
        static float idleEnd; static string idleTag;

        /// <summary>Lets the MENU_ rigs idle for seconds (CharacterRig live, exactly as in the menu) and records per bone
        /// its motion range (local Euler relative to the first frame) and per vertex the largest deviation from moving
        /// rigidly with its dominant bone (= the skin bending / stretching). Writes idle.md when done.</summary>
        public static void IdleScan(string tag, float seconds)
        {
            idle.Clear(); idleTag = tag;
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
            {
                if (!rig || !rig.name.StartsWith(Prefix)) continue;
                var smr = Core.RiderSkin(rig); var s = SkinSampler.For(smr); if (s == null) continue;
                var r = new IdleRec { rig = rig, smr = smr, s = s, bones = smr.bones };
                int nb = r.bones.Length;
                r.rest = new Quaternion[nb]; r.eMin = new Vector3[nb]; r.eMax = new Vector3[nb];
                for (int i = 0; i < nb; i++) { r.rest[i] = r.bones[i].localRotation; r.eMin[i] = Vector3.one * 999f; r.eMax[i] = -Vector3.one * 999f; }
                r.devMax = new float[s.verts.Length];
                idle.Add(r);
            }
            idleEnd = Time.time + seconds;
            EditorApplication.update -= IdleTick; EditorApplication.update += IdleTick;
        }

        static void IdleTick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= IdleTick; return; }
            foreach (var r in idle)
            {
                if (!r.rig) continue;
                var pos = r.s.SkinCurrent(r.smr);
                int nb = r.bones.Length;
                var m = new Matrix4x4[nb];
                for (int i = 0; i < nb; i++)
                {
                    m[i] = r.bones[i].localToWorldMatrix * r.s.bind[i];
                    var e = (Quaternion.Inverse(r.rest[i]) * r.bones[i].localRotation).eulerAngles;
                    for (int a = 0; a < 3; a++) if (e[a] > 180f) e[a] -= 360f;
                    r.eMin[i] = Vector3.Min(r.eMin[i], e); r.eMax[i] = Vector3.Max(r.eMax[i], e);
                }
                for (int v = 0; v < pos.Length; v++)
                {
                    float d = (pos[v] - m[r.s.dom[v]].MultiplyPoint3x4(r.s.verts[v])).magnitude;
                    if (d > r.devMax[v]) r.devMax[v] = d;
                }
                r.frames++;
            }
            if (Time.time < idleEnd) return;
            EditorApplication.update -= IdleTick;
            var sb = new StringBuilder();
            sb.AppendLine("# Menu idle scan " + idleTag + " (" + Core.Stamp() + ")");
            sb.AppendLine();
            sb.AppendLine("Per bone: motion range during the idle (local Euler deg relative to the first frame; x pitch, y yaw, z roll) and the skin deviation of the vertices it dominates from moving rigidly with it (max / p99 cm, vertices > 1 cm). Rigid parts (head, helmet, headphones, hair, pets) should read ~0.");
            sb.AppendLine();
            sb.AppendLine("| rig | bone | range x | range y | range z | dev max cm | dev p99 cm | verts > 1 cm | worst at (height %, side) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var r in idle)
            {
                if (!r.rig) continue;
                var root = r.rig.characterVisual;
                var basePos = r.s.SkinCurrent(r.smr);
                float yMin = float.MaxValue, yMax = float.MinValue;
                foreach (var p in basePos) { float y = root.InverseTransformPoint(p).y; yMin = Mathf.Min(yMin, y); yMax = Mathf.Max(yMax, y); }
                for (int b = 0; b < r.bones.Length; b++)
                {
                    var list = new List<float>(); int over = 0, wv = -1; float wd = 0f;
                    for (int v = 0; v < r.devMax.Length; v++)
                    {
                        if (r.s.dom[v] != b) continue;
                        float d = r.devMax[v]; list.Add(d); if (d > 0.01f) over++;
                        if (d > wd) { wd = d; wv = v; }
                    }
                    if (list.Count == 0) continue;
                    list.Sort();
                    float p99 = list[Mathf.Min(list.Count - 1, (int)(list.Count * 0.99f))];
                    string at = "-";
                    if (wv >= 0) { var lp = root.InverseTransformPoint(basePos[wv]); at = ((lp.y - yMin) / Mathf.Max(0.01f, yMax - yMin) * 100f).ToString("0") + "% " + (lp.x > 0.03f ? "R" : lp.x < -0.03f ? "L" : "C"); }
                    var rx = r.eMax[b] - r.eMin[b];
                    sb.AppendLine("| " + r.rig.name + " | " + r.s.boneNames[b] + " (" + list.Count + ") | " + rx.x.ToString("0.0") + " | " + rx.y.ToString("0.0") + " | " + rx.z.ToString("0.0") + " | " + (wd * 100f).ToString("0.0") + " | " + (p99 * 100f).ToString("0.0") + " | " + over + " | " + at + " |");
                }
            }
            File.WriteAllText(Dir(idleTag) + "/idle.md", sb.ToString());
            Core.WriteMarker(Dir(idleTag) + "/idle_done.txt", "DONE " + Core.Stamp());
        }

        /// <summary>One overview per chair: a row per character (front, right side, 3/4 front-right, back) of the MENU_
        /// rigs on that chair. Returns the folder.</summary>
        public static string Overview(string tag, int cell = 260)
        {
            string dir = Dir(tag);
            var byChair = new SortedDictionary<string, List<ChairRig>>();
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
            {
                if (!rig || !rig.name.StartsWith(Prefix) || !rig.chairDef) continue;
                if (!byChair.TryGetValue(rig.chairDef.id, out var l)) byChair[rig.chairDef.id] = l = new List<ChairRig>();
                l.Add(rig);
            }
            var camGo = new GameObject("MENU_CAP"); var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 32f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.6f, 0.64f, 0.7f);
            int w = cell, h = Mathf.RoundToInt(cell * 1.15f);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            foreach (var kv in byChair)
            {
                var rigs = kv.Value; rigs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                var sheet = new Texture2D(w * 4, h * rigs.Count, TextureFormat.RGB24, false);
                for (int row = 0; row < rigs.Count; row++)
                {
                    Transform t = rigs[row].transform;
                    Vector3 c = t.position + Vector3.up * (0.75f + 0.25f * Mathf.Max(0f, rigs[row].chairDef.seatHeight - 0.5f) * 2f);
                    Vector3 f = t.forward, r = t.right;
                    Vector3[] dirs = { f, r, (f + r).normalized, -f };
                    for (int v = 0; v < 4; v++)
                    {
                        cam.transform.position = c + dirs[v] * 3.5f + Vector3.up * 0.2f;
                        cam.transform.LookAt(c);
                        cam.Render();
                        RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, w, h), 0, 0); shot.Apply(); RenderTexture.active = null;
                        sheet.SetPixels(v * w, (rigs.Count - 1 - row) * h, w, h, shot.GetPixels());
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(dir + "/overview_" + kv.Key + ".png", sheet.EncodeToPNG());
                Object.Destroy(sheet);
            }
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(camGo); Object.Destroy(shot);
            Core.WriteMarker(dir + "/_overview_done.txt", "DONE " + Core.Stamp());
            return dir;
        }

        // ------------------------------------------------------------------ contact sheets
        static readonly string[] ViewNames = { "front", "back", "left", "right", "3/4 front-L", "3/4 front-R", "elevated", "menu cam" };

        /// <summary>One 4x2 contact sheet per MENU_ rig (8 views, live idle pose). Returns the folder.</summary>
        public static string Sheets(string tag, int cell = 360)
        {
            string dir = Dir(tag);
            var camGo = new GameObject("MENU_CAP"); var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 32f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.6f, 0.64f, 0.7f);
            int w = cell, h = Mathf.RoundToInt(cell * 1.15f);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            foreach (var rig in Object.FindObjectsByType<ChairRig>())
            {
                if (!rig || !rig.name.StartsWith(Prefix)) continue;
                var sheet = new Texture2D(w * 4, h * 2, TextureFormat.RGB24, false);
                Transform t = rig.transform;
                Vector3 c = t.position + Vector3.up * 0.85f;
                Vector3 f = t.forward, r = t.right;
                Vector3[] dirs = { f, -f, -r, r, (f - r).normalized, (f + r).normalized, (f * 0.6f + Vector3.up).normalized, Vector3.zero };
                for (int v = 0; v < 8; v++)
                {
                    if (v < 7)
                    {
                        float dist = v == 6 ? 3.6f : 3.4f;
                        cam.transform.position = c + dirs[v] * dist + (v == 6 ? Vector3.zero : Vector3.up * 0.15f);
                        cam.transform.LookAt(c);
                        cam.fieldOfView = 32f;
                    }
                    else
                    {
                        // GameRoot's menu camera relative to the showroom (rig at the showroom origin)
                        Vector3 pos = t.position + new Vector3(-1.25f, 1.45f, -3.6f);
                        Vector3 look = t.position + new Vector3(-0.9f, 0.85f, 0f);
                        cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos);
                        cam.fieldOfView = 62f;
                    }
                    cam.Render();
                    RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, w, h), 0, 0); shot.Apply(); RenderTexture.active = null;
                    int ox = (v % 4) * w, oy = (1 - v / 4) * h;
                    sheet.SetPixels(ox, oy, w, h, shot.GetPixels());
                }
                sheet.Apply();
                File.WriteAllBytes(dir + "/sheet_" + rig.name + ".png", sheet.EncodeToPNG());
                Object.Destroy(sheet);
            }
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(camGo); Object.Destroy(shot);
            Core.WriteMarker(dir + "/_done.txt", "DONE " + Core.Stamp() + " views: " + string.Join(", ", ViewNames));
            return dir;
        }
    }
}
