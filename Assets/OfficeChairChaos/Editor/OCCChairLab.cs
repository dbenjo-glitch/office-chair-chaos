using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>
    /// Measures what a chair can actually do (Play mode, editor only): straight-line speed, coasting, braking, turning,
    /// slopes, ledges, crests, drops, cross-slopes, corridor widths, and moving ground. Builds its own test ground far from
    /// everything, drives real ChairMotors through ChairCommand, and writes RaceMapDevelopment/evidence/chair_lab_*.md.
    /// Start: OCCChairLab.Run("tag"). Finished when _lab_done.txt appears.
    /// </summary>
    public static class OCCChairLab
    {
        public const string Dir = "C:/Users/David/Office Chair Chaos/RaceMapDevelopment/evidence";
        public static OCCChairLabRunner Run(string tag, string chairs = "H01,H02,H03,H04", float timeScale = 2f, string only = "")
        {
            Directory.CreateDirectory(Dir);
            var go = new GameObject("OCC_CHAIR_LAB");
            var r = go.AddComponent<OCCChairLabRunner>();
            r.tag = tag; r.chairIds = chairs.Split(','); r.scale = timeScale; r.only = only;
            r.StartCoroutine(r.Main());
            return r;
        }
    }

    public class OCCChairLabRunner : MonoBehaviour
    {
        public new string tag; public string[] chairIds; public float scale = 2f; public string only = "";
        bool Want(string t) => string.IsNullOrEmpty(only) || ("," + only + ",").Contains("," + t + ",");
        static readonly Vector3 O = new Vector3(4000f, 0f, 4000f);
        readonly StringBuilder md = new StringBuilder();
        Transform ground;
        ChairRig rig; ChairDefinition def;
        ChairMotor M => rig.motor;
        static readonly WaitForFixedUpdate Tick = new WaitForFixedUpdate();

        GameObject Box(Vector3 center, Vector3 size, string n = "b")
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = n; g.transform.SetParent(ground, false);
            g.transform.position = center; g.transform.localScale = size;
            return g;
        }

        // a ribbon strip along +z following a (z, y) polyline, width w, centred on x
        GameObject Strip(float x, Vector3 origin, List<Vector2> prof, float w, string n)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < prof.Count; i++)
            {
                v.Add(origin + new Vector3(x - w * 0.5f, prof[i].y, prof[i].x));
                v.Add(origin + new Vector3(x + w * 0.5f, prof[i].y, prof[i].x));
                if (i > 0) { int b = v.Count - 4; t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            var m = new UnityEngine.Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var g = new GameObject(n); g.transform.SetParent(ground, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            g.AddComponent<MeshCollider>().sharedMesh = m;
            return g;
        }

        // flat, circular transition, incline, circular transition, flat. Transition radius R.
        static List<Vector2> RampProfile(float deg, float flatIn, float len, float flatOut, float R)
        {
            var p = new List<Vector2>();
            float a = deg * Mathf.Deg2Rad;
            p.Add(new Vector2(0, 0)); p.Add(new Vector2(flatIn, 0));
            int seg = 16;
            float z = flatIn, y = 0;
            for (int i = 1; i <= seg; i++) { float th = a * i / seg; z = flatIn + R * Mathf.Sin(th); y = R * (1 - Mathf.Cos(th)); p.Add(new Vector2(z, y)); }
            z += Mathf.Cos(a) * len; y += Mathf.Sin(a) * len; p.Add(new Vector2(z, y));
            float z0 = z, y0 = y;
            for (int i = 1; i <= seg; i++) { float th = a * (1f - (float)i / seg); z = z0 + R * (Mathf.Sin(a) - Mathf.Sin(th)); y = y0 + R * (Mathf.Cos(th) - Mathf.Cos(a)); p.Add(new Vector2(z, y)); }
            p.Add(new Vector2(z + flatOut, y));
            return p;
        }

        void Log(string s) { md.AppendLine(s); }
        void Save() { File.WriteAllText(OCCChairLab.Dir + "/chair_lab_" + tag + ".md", md.ToString()); }

        void NewRig(string chairId)
        {
            if (rig) Destroy(rig.gameObject);
            var reg = ContentRegistry.Instance;
            def = reg.Chair(chairId);
            rig = ChairFactory.Build(def, reg.characters[1], reg.Wheel("W03"), O + Vector3.up * 0.05f, Quaternion.identity);
            rig.occupant.AutoEjectEnabled = true;
        }

        IEnumerator Place(Vector3 p, float yaw = 0f)
        {
            if (!rig.occupant.Active) rig.occupant.Recover(p, Quaternion.Euler(0, yaw, 0));
            var rb = M.Body;
            rb.position = p; rb.rotation = Quaternion.Euler(0, yaw, 0);
            rig.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            M.ClearMotion();
            M.command = ChairCommand.None;
            M.controlsLocked = false;
            yield return Tick; yield return Tick; yield return Tick;
        }

        // run up to a speed on the flat, heading +z from p
        IEnumerator RunUp(float speed, float maxT = 8f)
        {
            float t = 0;
            while (M.Speed < speed && t < maxT) { M.command = new ChairCommand { push = true }; t += Time.fixedDeltaTime; yield return Tick; }
            M.command = ChairCommand.None;
        }

        public IEnumerator Main()
        {
            Time.timeScale = scale;
            ground = new GameObject("LabGround").transform;
            ground.SetParent(transform, false);
            yield return null;
            Box(O + new Vector3(0, -0.5f, 400), new Vector3(600, 1, 1200), "Runway");
            Log("# Chair lab " + tag + " (" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")\n");
            Log("Driven through ChairCommand on a real ChairMotor, Physics step " + Time.fixedDeltaTime + " s, rider C02, wheels W03.\n");

            foreach (var id in chairIds)
            {
                NewRig(id);
                yield return Tick; yield return Tick;
                Log("\n## " + id + " " + def.displayName + "\n");
                Log("mass " + def.mass + ", caster radius " + def.supportRadius + ", comHeight " + def.comHeight + ", softSpeed " + def.softSpeed + ", pushImpulse " + def.pushImpulse + " every " + def.pushInterval + " s, maxYaw " + def.maxYawRate + ", lateralGrip " + def.lateralGrip + ", effective caster friction " + M.EffectiveCasterFriction.ToString("0.00") + ", stability ratio " + M.StabilityRatio.ToString("0.00") + ", impactEject dv " + def.impactEjectDeltaV + ", ejectAngle " + def.ejectAngle);
                var bb = BodyBounds();
                Log("Chair + rider footprint " + bb.size.x.ToString("0.00") + " x " + bb.size.z.ToString("0.00") + " m, height " + bb.size.y.ToString("0.00") + " m (collider bounds)\n");
                if (Want("straight")) { yield return Straight(); Save(); }
                if (Want("turns")) { yield return Turns(); Save(); }
                if (Want("drops")) { yield return Drops(); Save(); }
                if (Want("ledges")) { yield return Ledges(); Save(); }
            }
            // geometry tests with the balanced and the twitchy chair only
            foreach (var id in chairIds)
            {
                if (!(id == "H01" || id == "H04" || !string.IsNullOrEmpty(only))) continue;
                NewRig(id); yield return Tick; yield return Tick;
                Log("\n## Geometry tests, " + id + "\n");
                if (Want("probe")) { yield return Probe(); Save(); }
                if (Want("slopes")) { yield return Slopes(); Save(); }
                if (Want("kinks")) { yield return Kinks(); Save(); }
                if (Want("camber")) { yield return Camber(); Save(); }
                if (Want("corridors")) { yield return Corridors(); Save(); }
                if (Want("moving")) { yield return Moving(); Save(); }
            }
            Time.timeScale = 1f;
            if (rig) Destroy(rig.gameObject);
            File.WriteAllText(OCCChairLab.Dir + "/_lab_done.txt", "DONE " + System.DateTime.Now);
            Destroy(gameObject);
        }

        Bounds BodyBounds()
        {
            bool init = false; var b = new Bounds();
            foreach (var c in rig.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!init) { b = c.bounds; init = true; } else b.Encapsulate(c.bounds);
            }
            return b;
        }

        IEnumerator Straight()
        {
            yield return Place(O + new Vector3(-100, 0.03f, 0));
            float t = 0, dist = 0; var marks = new float[] { 1, 2, 3, 4, 5, 5.5f }; int mi = 0; var hit = new float[marks.Length];
            Vector3 last = M.Body.position; float avg = 0; int avgN = 0; float maxSp = 0;
            while (t < 16f)
            {
                M.command = new ChairCommand { push = true };
                t += Time.fixedDeltaTime; yield return Tick;
                dist += (M.Body.position - last).magnitude; last = M.Body.position;
                while (mi < marks.Length && M.Speed >= marks[mi]) { hit[mi] = t; mi++; }
                if (t > 11f) { avg += M.Speed; avgN++; }
                maxSp = Mathf.Max(maxSp, M.Speed);
            }
            var sb = new StringBuilder("Straight, push held: ");
            for (int i = 0; i < marks.Length; i++) sb.Append(marks[i] + " m/s at " + (hit[i] > 0 ? hit[i].ToString("0.0") + " s" : "never") + "; ");
            Log(sb + "cruise (11-16 s) " + (avg / Mathf.Max(1, avgN)).ToString("0.00") + " m/s, peak " + maxSp.ToString("0.00") + ", distance in 16 s " + dist.ToString("0") + " m.");
            float sp0 = M.Speed; M.command = ChairCommand.None; t = 0; dist = 0; float t2 = -1;
            last = M.Body.position;
            while (M.Speed > 0.3f && t < 40f) { t += Time.fixedDeltaTime; yield return Tick; dist += (M.Body.position - last).magnitude; last = M.Body.position; if (t2 < 0 && M.Speed < sp0 * 0.5f) t2 = t; }
            Log("Coast from " + sp0.ToString("0.0") + " m/s: half speed after " + t2.ToString("0.0") + " s, stopped after " + t.ToString("0.0") + " s and " + dist.ToString("0.0") + " m.");
            yield return Place(O + new Vector3(-100, 0.03f, 0));
            yield return RunUp(5f); sp0 = M.Speed; t = 0; dist = 0; last = M.Body.position;
            while (M.Speed > 0.4f && t < 6f) { M.command = new ChairCommand { brake = true }; t += Time.fixedDeltaTime; yield return Tick; dist += (M.Body.position - last).magnitude; last = M.Body.position; }
            M.command = ChairCommand.None;
            Log("Brake from " + sp0.ToString("0.0") + " m/s: " + t.ToString("0.00") + " s, " + dist.ToString("0.0") + " m.");
        }

        IEnumerator Turns()
        {
            Log("\nSteady turn (steer held, push held to keep speed):\n\n| entry m/s | steer | settled m/s | yaw rad/s | radius m | slip m/s | max tilt deg | ejected |\n|---|---|---|---|---|---|---|---|");
            foreach (var v in new[] { 2f, 3f, 4f, 5f, 6f })
                foreach (var st in new[] { 0.5f, 1f })
                {
                    yield return Place(O + new Vector3(-60, 0.03f, 60));
                    yield return RunUp(v);
                    float t = 0, sp = 0, yr = 0, sl = 0, mt = 0; int n = 0;
                    while (t < 5f && rig.occupant.Active)
                    {
                        M.command = new ChairCommand { steer = st, push = M.Speed < v, lean = M.Speed > 2.5f ? st * 0.8f : 0f };
                        t += Time.fixedDeltaTime; yield return Tick;
                        mt = Mathf.Max(mt, M.TiltDeg);
                        if (t > 2f) { sp += M.Speed; yr += Mathf.Abs(M.YawRate); sl += M.LateralSlip; n++; }
                    }
                    n = Mathf.Max(1, n);
                    float w = yr / n, u = sp / n;
                    Log("| " + v + " | " + st + " | " + u.ToString("0.0") + " | " + w.ToString("0.00") + " | " + (w > 0.05f ? (u / w).ToString("0.0") : "-") + " | " + (sl / n).ToString("0.0") + " | " + mt.ToString("0") + " | " + (rig.occupant.Active ? "no" : rig.occupant.LastEjectReason) + " |");
                    M.command = ChairCommand.None;
                }
            // U-turn from speed: how much distance and time a hairpin costs
            yield return Place(O + new Vector3(-60, 0.03f, 60));
            yield return RunUp(5f);
            float t0 = 0; Vector3 p0 = M.Body.position; Vector3 f0 = rig.transform.forward; float maxWide = 0;
            while (t0 < 6f && Vector3.Dot(rig.transform.forward, f0) > -0.97f && rig.occupant.Active)
            {
                M.command = new ChairCommand { steer = 1f, brake = M.Speed > 3.2f, lean = 0.8f, push = M.Speed < 2.5f };
                t0 += Time.fixedDeltaTime; yield return Tick;
                maxWide = Mathf.Max(maxWide, Mathf.Abs(Vector3.Dot(M.Body.position - p0, Vector3.Cross(Vector3.up, f0))));
            }
            M.command = ChairCommand.None;
            Log("\nHairpin from 5 m/s with braking: 180 deg in " + t0.ToString("0.0") + " s, lateral width used " + maxWide.ToString("0.0") + " m, exit " + M.Speed.ToString("0.0") + " m/s, ejected " + (!rig.occupant.Active));
        }

        IEnumerator Drops()
        {
            Log("\nDrop off a ledge at 4 m/s (flat ground below):\n\n| drop m | landed | ejected | peak tilt | impact dv |\n|---|---|---|---|---|");
            float x = -240;
            foreach (var h in new[] { 0.1f, 0.2f, 0.3f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f })
            {
                x += 14;
                var plat = Box(O + new Vector3(x, h * 0.5f, 340), new Vector3(8, h, 20), "Plat");
                yield return Tick;
                yield return Place(O + new Vector3(x, h + 0.03f, 331));
                ChairMotor.ResetPhysicsDiagnostics();
                yield return RunUp(4f, 3f);
                float t = 0, mt = 0;
                while (t < 4f && rig.occupant.Active)
                {
                    M.command = new ChairCommand { push = M.Speed < 4f && M.Body.position.z < O.z + 350f };
                    t += Time.fixedDeltaTime; yield return Tick; mt = Mathf.Max(mt, M.TiltDeg);
                }
                M.command = ChairCommand.None;
                Log("| " + h + " | " + (M.Body.position.z > O.z + 350f ? "yes" : "no") + " | " + (rig.occupant.Active ? "no" : rig.occupant.LastEjectReason) + " | " + mt.ToString("0") + " | " + ChairMotor.MaxImpactSeen.ToString("0.0") + " |");
                Destroy(plat);
                if (!rig.occupant.Active) { yield return Tick; }
            }
        }

        IEnumerator Ledges()
        {
            Log("\nSquare ledge (step UP) straight on:\n\n| height mm | at m/s | crossed | exit m/s | peak tilt | ejected | impact dv |\n|---|---|---|---|---|---|---|");
            float x = 60;
            foreach (var h in new[] { 0.005f, 0.01f, 0.015f, 0.02f, 0.03f, 0.05f, 0.08f, 0.12f })
                foreach (var v in new[] { 2f, 5f })
                {
                    x += 10;
                    var step = Box(O + new Vector3(x, h * 0.5f, 60), new Vector3(8, h, 30), "Step");
                    yield return Tick;
                    yield return Place(O + new Vector3(x, 0.03f, 45f - 22f));
                    yield return RunUp(v, 6f);
                    ChairMotor.ResetPhysicsDiagnostics();
                    float t = 0, mt = 0;
                    while (t < 9f && rig.occupant.Active && M.Body.position.z < O.z + 52f)
                    {
                        M.command = new ChairCommand { push = M.Speed < v };
                        t += Time.fixedDeltaTime; yield return Tick; mt = Mathf.Max(mt, M.TiltDeg);
                    }
                    M.command = ChairCommand.None;
                    Log("| " + (h * 1000f).ToString("0") + " | " + v + " | " + (M.Body.position.z >= O.z + 47f ? "yes" : "no") + " | " + M.Speed.ToString("0.0") + " | " + mt.ToString("0") + " | " + (rig.occupant.Active ? "no" : rig.occupant.LastEjectReason) + " | " + ChairMotor.MaxImpactSeen.ToString("0.0") + " |");
                    Destroy(step);
                }
        }

        IEnumerator Slopes()
        {
            Log("\nSlopes with 6 m transition radius, 24 m incline:\n\n| deg | standing start: height reached m (of total) | 5 m/s run-up: height reached, min m/s | downhill coast: exit m/s, peak tilt, ejected |\n|---|---|---|---|");
            float x = -200;
            foreach (var deg in new[] { 3f, 5f, 8f, 10f, 12f, 15f, 18f, 22f, 26f, 32f })
            {
                x += 12;
                var prof = RampProfile(deg, 30, 24, 40, 6);
                float topY = prof[prof.Count - 1].y;
                float baseZ = 420;
                var st = Strip(0, O + new Vector3(x, 0.001f, baseZ), prof, 8, "Ramp");
                yield return Tick; yield return Tick;
                // standing start at the bottom of the incline
                yield return Place(O + new Vector3(x, 0.04f, baseZ + 29));
                float t = 0, hMax = 0;
                while (t < 16f && rig.occupant.Active)
                {
                    M.command = new ChairCommand { push = true };
                    t += Time.fixedDeltaTime; yield return Tick;
                    hMax = Mathf.Max(hMax, M.Body.position.y - O.y);
                    if (M.Body.position.y - O.y > topY - 0.1f) break;
                }
                string a = hMax.ToString("0.0") + " / " + topY.ToString("0.0") + (rig.occupant.Active ? "" : " EJECT " + rig.occupant.LastEjectReason);
                M.command = ChairCommand.None;
                // run-up
                yield return Place(O + new Vector3(x, 0.04f, baseZ + 1));
                yield return RunUp(5f, 5f);
                t = 0; hMax = 0; float minV = 99;
                while (t < 14f && rig.occupant.Active)
                {
                    M.command = new ChairCommand { push = true };
                    t += Time.fixedDeltaTime; yield return Tick;
                    hMax = Mathf.Max(hMax, M.Body.position.y - O.y);
                    if (M.Body.position.z > O.z + baseZ + 31f) minV = Mathf.Min(minV, M.Speed);
                    if (M.Body.position.y - O.y > topY - 0.1f) break;
                }
                string b = hMax.ToString("0.0") + " / " + topY.ToString("0.0") + ", " + (minV > 90 ? "-" : minV.ToString("0.0")) + (rig.occupant.Active ? "" : " EJECT " + rig.occupant.LastEjectReason);
                M.command = ChairCommand.None;
                // downhill: start on the top plateau facing -z
                float zTop = prof[prof.Count - 1].x;
                yield return Place(O + new Vector3(x, topY + 0.04f, baseZ + zTop - 30f), 180f);
                t = 0; float mt = 0, peak = 0;
                while (t < 16f && rig.occupant.Active && M.Body.position.z > O.z + baseZ + 4f)
                {
                    M.command = new ChairCommand { push = M.Body.position.y - O.y > topY - 0.2f && M.Speed < 2f };
                    t += Time.fixedDeltaTime; yield return Tick; mt = Mathf.Max(mt, M.TiltDeg); peak = Mathf.Max(peak, M.Speed);
                }
                M.command = ChairCommand.None;
                Log("| " + deg + " | " + a + " | " + b + " | peak " + peak.ToString("0.0") + " m/s, tilt " + mt.ToString("0") + ", " + (rig.occupant.Active ? "ok" : "EJECT " + rig.occupant.LastEjectReason) + " |");
                Destroy(st);
                yield return Tick;
            }
        }

        IEnumerator Probe()
        {
            foreach (var deg in new[] { 8f, 12f })
            {
                var prof = RampProfile(deg, 30, 24, 40, 6);
                var st = Strip(0, O + new Vector3(-140, 0.001f, 420), prof, 8, "ProbeRamp");
                yield return Tick; yield return Tick;
                yield return Place(O + new Vector3(-140, 0.04f, 421));
                yield return RunUp(5f, 5f);
                Log("\nProbe ramp " + deg + " deg R 6, per step from the transition: t, z, y, tilt, speed, grounded, hits, angular x (rad/s), impact\n\n```");
                float t = 0; int n = 0; ChairMotor.ResetPhysicsDiagnostics();
                while (t < 5f && rig.occupant.Active && n < 90)
                {
                    M.command = new ChairCommand { push = true };
                    t += Time.fixedDeltaTime; yield return Tick;
                    float z = M.Body.position.z - (O.z + 420);
                    if (z > 28.5f)
                    {
                        n++;
                        var h = new StringBuilder();
                        foreach (var b in M.CasterHit) h.Append(b ? "1" : "0");
                        Log(t.ToString("0.00") + " z " + z.ToString("0.00") + " y " + (M.Body.position.y - O.y).ToString("0.000") + " tilt " + M.TiltDeg.ToString("0.0") + " v " + M.Speed.ToString("0.00") + " g " + M.GroundedCount + " " + h + " wx " + M.Body.angularVelocity.x.ToString("0.00") + " dv " + ChairMotor.MaxImpactSeen.ToString("0.0"));
                    }
                }
                Log("```\nend state active " + rig.occupant.Active + " reason " + rig.occupant.LastEjectReason);
                M.command = ChairCommand.None;
                Destroy(st); yield return Tick;
            }
        }

        IEnumerator Kinks()
        {
            Log("\nSharp kinks (no rounding) at 5.5 m/s. Up = floor bends up (concave), then a level top after a crest (convex):\n\n| kink deg | up: crossed, peak tilt, ejected | crest: air s, landing dv, ejected |\n|---|---|---|");
            float x = -200;
            foreach (var deg in new[] { 3f, 6f, 10f, 15f, 20f, 25f })
            {
                x += 12;
                float a = deg * Mathf.Deg2Rad;
                var p = new List<Vector2> { new Vector2(0, 0), new Vector2(30, 0), new Vector2(30 + Mathf.Cos(a) * 10, Mathf.Sin(a) * 10) };
                float y1 = p[2].y, z1 = p[2].x;
                p.Add(new Vector2(z1 + 30, y1));
                var st = Strip(0, O + new Vector3(x, 0.001f, 500), p, 8, "Kink");
                yield return Tick; yield return Tick;
                yield return Place(O + new Vector3(x, 0.04f, 501));
                yield return RunUp(5.5f, 7f);
                ChairMotor.ResetPhysicsDiagnostics();
                float t = 0, mt = 0, air = 0;
                bool crossed = false; string first = "";
                while (t < 8f && rig.occupant.Active)
                {
                    M.command = new ChairCommand { push = M.Speed < 5.5f };
                    t += Time.fixedDeltaTime; yield return Tick;
                    float z = M.Body.position.z - (O.z + 500);
                    mt = Mathf.Max(mt, M.TiltDeg);
                    if (!crossed && z > 40) { crossed = true; first = "yes, tilt " + mt.ToString("0"); mt = 0; }
                    if (z > z1 && M.GroundedCount == 0) air += Time.fixedDeltaTime;
                    if (z > z1 + 25) break;
                }
                M.command = ChairCommand.None;
                if (!crossed) first = "no";
                Log("| " + deg + " | " + first + (rig.occupant.Active ? "" : " EJECT " + rig.occupant.LastEjectReason) + " | air " + air.ToString("0.00") + ", dv " + ChairMotor.MaxImpactSeen.ToString("0.0") + ", tilt " + mt.ToString("0") + (rig.occupant.Active ? "" : ", EJECT " + rig.occupant.LastEjectReason) + " |");
                Destroy(st); yield return Tick;
            }
        }

        IEnumerator Camber()
        {
            Log("\nCross-slope (driving straight along a tilted plane, 3 m/s and 5 m/s):\n\n| roll deg | 3 m/s: drift m over 20 m, tilt | 5 m/s: drift, tilt | parked 3 s: slid m |\n|---|---|---|---|");
            float x = -220;
            foreach (var deg in new[] { 3f, 6f, 10f, 15f, 20f, 25f })
            {
                x += 40;
                var b = Box(O + new Vector3(x, -1f, 620), new Vector3(30, 2, 80), "Camber");
                b.transform.rotation = Quaternion.Euler(0, 0, deg);
                b.transform.position = O + new Vector3(x, -1f / Mathf.Cos(deg * Mathf.Deg2Rad), 620);
                yield return Tick; yield return Tick;
                var res = new string[3];
                for (int k = 0; k < 2; k++)
                {
                    float v = k == 0 ? 3f : 5f;
                    float yy = 0.05f;
                    yield return Place(O + new Vector3(x, yy, 590));
                    float t = 0, mt = 0, d = 0;
                    while (t < 8f && rig.occupant.Active && M.Body.position.z < O.z + 615f)
                    {
                        M.command = new ChairCommand { push = M.Speed < v };
                        t += Time.fixedDeltaTime; yield return Tick; mt = Mathf.Max(mt, M.TiltDeg); d = M.Body.position.x - (O.x + x);
                    }
                    M.command = ChairCommand.None;
                    res[k] = d.ToString("0.0") + ", tilt " + mt.ToString("0") + (rig.occupant.Active ? "" : " EJECT " + rig.occupant.LastEjectReason);
                }
                yield return Place(O + new Vector3(x, 0.05f, 590));
                Vector3 p0 = M.Body.position; float tt = 0;
                while (tt < 3f) { tt += Time.fixedDeltaTime; yield return Tick; }
                res[2] = (M.Body.position - p0).magnitude.ToString("0.00");
                Log("| " + deg + " | " + res[0] + " | " + res[1] + " | " + res[2] + " |");
                Destroy(b); yield return Tick;
            }
        }

        IEnumerator Corridors()
        {
            Log("\nCorridor width with a bot driving (12 m long, 1.2 m high walls, 3 tries, entry from 8 m before the mouth, offset 0.4 m):\n\n| width m | through (of 3) | mean s | wall scrapes |\n|---|---|---|---|");
            float x = 100;
            foreach (var w in new[] { 0.8f, 1f, 1.2f, 1.4f, 1.7f, 2f, 2.5f, 3f })
            {
                x += 14;
                var a = Box(O + new Vector3(x - w * 0.5f - 0.1f, 0.6f, 700), new Vector3(0.2f, 1.2f, 12), "W");
                var b = Box(O + new Vector3(x + w * 0.5f + 0.1f, 0.6f, 700), new Vector3(0.2f, 1.2f, 12), "W");
                yield return Tick;
                int ok = 0, scrapes = 0; float total = 0;
                var bot = rig.gameObject.AddComponent<BotBrain>();
                bot.motor = M; bot.occupant = rig.occupant; bot.skill = 0.7f; bot.aggression = 0.5f;
                Vector3 goal = O + new Vector3(x, 0, 712);
                bot.goalProvider = br => new BotGoal { point = M.Body.position.z < goal.z - 2f ? goal : goal + Vector3.forward * 20f, desiredSpeed = 5f, avoidChairs = false };
                for (int i = 0; i < 3; i++)
                {
                    yield return Place(O + new Vector3(x + (i - 1) * 0.4f, 0.04f, 686));
                    float t = 0; ChairMotor.ResetPhysicsDiagnostics();
                    while (t < 12f && M.Body.position.z < goal.z + 1f && rig.occupant.Active) { t += Time.fixedDeltaTime; yield return Tick; }
                    if (M.Body.position.z >= goal.z + 1f) { ok++; total += t; }
                    if (ChairMotor.MaxImpactSeen > 0.5f) scrapes++;
                }
                bot.enabled = false; Destroy(bot); M.command = ChairCommand.None;
                Log("| " + w + " | " + ok + " | " + (ok > 0 ? (total / ok).ToString("0.0") : "-") + " | " + scrapes + " |");
                Destroy(a); Destroy(b); yield return Tick;
            }
        }

        GameObject Deck(Vector3 c, Vector3 size, string n)
        {
            var g = Box(c, size, n);
            g.AddComponent<Rigidbody>().isKinematic = true;
            g.AddComponent<MovingSurface>();
            return g;
        }

        IEnumerator Moving()
        {
            Log("\nMoving ground (needs MovingSurface):\n");
            // belts: a chair parked on a belt, then driven against and with it
            Vector3 c0 = O + new Vector3(-200, 0, 780);
            foreach (var bs in new[] { 1f, 2f, 4f })
            {
                var b = Box(c0 + new Vector3(0, -0.5f, 0), new Vector3(8, 1, 40), "Belt");
                var ms = b.AddComponent<MovingSurface>(); ms.beltLocal = Vector3.forward * bs; ms.Register();
                yield return Tick;
                yield return Place(c0 + new Vector3(0, 0.03f, -15));
                float z0 = M.Body.position.z, t = 0;
                while (t < 3f) { t += Time.fixedDeltaTime; yield return Tick; }
                float carried = (M.Body.position.z - z0) / 3f;
                yield return Place(c0 + new Vector3(0, 0.03f, 15), 180f);
                t = 0; z0 = M.Body.position.z;
                while (t < 5f && M.Body.position.z > c0.z - 19f) { M.command = new ChairCommand { push = true }; t += Time.fixedDeltaTime; yield return Tick; }
                M.command = ChairCommand.None;
                float against = -(M.Body.position.z - z0) / t;
                Log("Belt " + bs + " m/s: parked chair carried at " + carried.ToString("0.00") + " m/s; pushing against it nets " + against.ToString("0.0") + " m/s over 5 s; ejected " + (!rig.occupant.Active));
                Destroy(b); yield return Tick;
            }
            // elevator: ride up at several speeds, then roll off
            foreach (var trav in new[] { 8f, 4f, 2f, 1.2f })
            {
                float H = 6f;
                c0 = O + new Vector3(-160, 0, 780);
                var deck = Box(c0 + new Vector3(0, -0.15f, 0), new Vector3(6, 0.3f, 6), "Lift");
                var rb = deck.AddComponent<Rigidbody>(); rb.isKinematic = true;
                deck.AddComponent<MovingSurface>();
                var e = deck.AddComponent<ElevatorDeck>();
                e.stopA = deck.transform.position; e.stopB = e.stopA + Vector3.up * H; e.travelSeconds = trav; e.dwellA = 1f; e.dwellB = 8f;
                var top = Box(c0 + new Vector3(0, H - 0.15f, 13), new Vector3(8, 0.3f, 20), "Landing");
                yield return Tick;
                yield return Place(c0 + new Vector3(0, 0.05f, 0));
                float t = 0, maxTilt = 0, maxGap = 0, minGap = 99; ChairMotor.ResetPhysicsDiagnostics();
                float rollT = 1f + trav + 0.8f; bool rolled = false;
                while (t < rollT + 4f && rig.occupant.Active)
                {
                    t += Time.fixedDeltaTime; yield return Tick;
                    maxTilt = Mathf.Max(maxTilt, M.TiltDeg);
                    float gap = M.Body.position.y - deck.transform.position.y - 0.15f;
                    if (t < rollT) { maxGap = Mathf.Max(maxGap, gap); minGap = Mathf.Min(minGap, gap); }
                    if (t > rollT) { M.command = new ChairCommand { push = true }; rolled = true; }
                    if (rolled && M.Body.position.z > c0.z + 12f) break;
                }
                M.command = ChairCommand.None;
                Log("Elevator " + H + " m in " + trav + " s: chair height above deck " + (minGap * 100f).ToString("0.0") + " to " + (maxGap * 100f).ToString("0.0") + " cm, peak tilt " + maxTilt.ToString("0") + ", impact dv " + ChairMotor.MaxImpactSeen.ToString("0.0") + ", rolled onto landing " + (M.Body.position.z > c0.z + 10f && M.Body.position.y > c0.y + H - 0.5f) + ", ejected " + (!rig.occupant.Active));
                Destroy(deck); Destroy(top); yield return Tick;
            }
            // horizontal shuttle
            foreach (var trav in new[] { 5f, 2.5f })
            {
                c0 = O + new Vector3(-120, 0, 780);
                var deck = Box(c0 + new Vector3(0, -0.15f, 0), new Vector3(6, 0.3f, 6), "Shuttle");
                var rb = deck.AddComponent<Rigidbody>(); rb.isKinematic = true;
                deck.AddComponent<MovingSurface>();
                var e = deck.AddComponent<ElevatorDeck>();
                e.stopA = deck.transform.position; e.stopB = e.stopA + Vector3.right * 12f; e.travelSeconds = trav; e.dwellA = 1f; e.dwellB = 1f;
                yield return Tick;
                yield return Place(c0 + new Vector3(0, 0.05f, 0));
                float t = 0, off = 0, mt = 0;
                while (t < 1f + trav + 0.5f && rig.occupant.Active)
                {
                    t += Time.fixedDeltaTime; yield return Tick;
                    off = Mathf.Max(off, Vector3.Distance(new Vector3(M.Body.position.x, 0, M.Body.position.z), new Vector3(deck.transform.position.x, 0, deck.transform.position.z)));
                    mt = Mathf.Max(mt, M.TiltDeg);
                }
                Log("Shuttle 12 m in " + trav + " s: max drift from deck centre " + off.ToString("0.00") + " m, tilt " + mt.ToString("0") + ", ejected " + (!rig.occupant.Active));
                Destroy(deck); yield return Tick;
            }
            // turntable
            foreach (var dps in new[] { 15f, 30f, 60f })
            {
                c0 = O + new Vector3(-80, 0, 780);
                var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                deck.transform.SetParent(ground, false);
                deck.transform.position = c0 + new Vector3(0, -0.15f, 0); deck.transform.localScale = new Vector3(14, 0.15f, 14);
                Destroy(deck.GetComponent<CapsuleCollider>());
                deck.AddComponent<MeshCollider>().convex = true;
                var rb = deck.AddComponent<Rigidbody>(); rb.isKinematic = true;
                deck.AddComponent<MovingSurface>();
                deck.AddComponent<TurntableDeck>().degreesPerSecond = dps;
                yield return Tick;
                yield return Place(c0 + new Vector3(4, 0.05f, 0));
                float t = 0, mt = 0, r0 = 4f, rMax = 4f;
                while (t < 6f && rig.occupant.Active)
                {
                    t += Time.fixedDeltaTime; yield return Tick;
                    mt = Mathf.Max(mt, M.TiltDeg);
                    rMax = Mathf.Max(rMax, Vector3.Distance(new Vector3(M.Body.position.x, 0, M.Body.position.z), new Vector3(c0.x, 0, c0.z)));
                }
                Log("Turntable " + dps + " deg/s, parked 4 m from centre: radius drifted to " + rMax.ToString("0.00") + " m in 6 s, tilt " + mt.ToString("0") + ", ejected " + (!rig.occupant.Active));
                Destroy(deck); yield return Tick;
            }
        }
    }
}
