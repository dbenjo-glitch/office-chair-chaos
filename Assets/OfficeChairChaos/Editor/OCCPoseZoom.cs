using System.IO;
using UnityEngine;

namespace OCC.EditorTools
{
    /// <summary>Close-up textured before/after renders (Play mode, editor only). For every MENU_ rig: rows = views
    /// (3/4 right, 3/4 left), columns = rest + each (bone, euler) pose. Renders a CPU bake of the skinned mesh so the
    /// posed bones are what is drawn. Writes Logs/inspection/pose/zoom/&lt;rig&gt;_&lt;tag&gt;.png.</summary>
    public static class OCCPoseZoom
    {
        public static string Capture(string tag, string[] boneNames, Vector3[] eulers, float dist = 2.3f, int cell = 420)
        {
            string dir = OCCInspectCore.InspectionRoot + "/pose/zoom";
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("ZCAM"); var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.33f, .36f, .42f);
            int w = cell, h = cell; var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 }; cam.targetTexture = rt;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            int cols = boneNames.Length + 1;
            foreach (var r in Object.FindObjectsByType<ChairRig>())
            {
                if (!r || !r.name.StartsWith(OCCMenuAudit.Prefix)) continue;
                var smr = OCCInspectCore.RiderSkin(r); if (!smr || !r.characterVisual) continue;
                var crig = r.characterVisual.GetComponent<CharacterRig>(); bool was = crig && crig.enabled; if (crig) crig.enabled = false;
                var tmp = new Mesh(); tmp.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                var go = new GameObject("ZBAKE"); go.transform.SetParent(smr.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = tmp; go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false;
                var bones = smr.bones; var rest = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].localRotation;
                var sheet = new Texture2D(w * cols, h * 2, TextureFormat.RGB24, false);
                Transform t = r.transform;
                Vector3 c = t.position + Vector3.up * (0.75f + 0.5f * Mathf.Max(0f, r.chairDef.seatHeight - 0.5f));
                Vector3[] vs = { (t.forward + t.right * 0.8f).normalized, (t.forward - t.right * 0.8f).normalized };
                for (int row = 0; row < 2; row++)
                    for (int pi = 0; pi < cols; pi++)
                    {
                        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = rest[i];
                        if (pi > 0)
                            for (int i = 0; i < bones.Length; i++)
                                if (bones[i].name == boneNames[pi - 1]) bones[i].localRotation = rest[i] * Quaternion.Euler(eulers[pi - 1]);
                        smr.BakeMesh(tmp, true); tmp.RecalculateBounds(); // useScale true + the child under the renderer = its full local space
                        cam.transform.position = c + vs[row] * dist + Vector3.up * 0.2f; cam.transform.LookAt(c);
                        cam.Render();
                        RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, w, h), 0, 0); shot.Apply(); RenderTexture.active = null;
                        sheet.SetPixels(pi * w, (1 - row) * h, w, h, shot.GetPixels());
                    }
                sheet.Apply();
                File.WriteAllBytes(dir + "/" + r.name + "_" + tag + ".png", sheet.EncodeToPNG());
                Object.Destroy(sheet);
                for (int i = 0; i < bones.Length; i++) bones[i].localRotation = rest[i];
                if (crig) crig.enabled = was; smr.enabled = true;
                Object.DestroyImmediate(go); Object.Destroy(tmp);
            }
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(camGo); Object.Destroy(shot);
            return dir;
        }
    }
}
