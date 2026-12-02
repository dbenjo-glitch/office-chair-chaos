using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OCC.EditorTools
{
    /// <summary>
    /// Turns Tripo GLBs (often ~2M triangles + 4K PBR textures) into light mobile prefabs:
    /// loads the GLB from outside the project with glTFast, simplifies the mesh with Unity's built-in
    /// MeshLodUtility, keeps the base colour texture downscaled, and writes Models/&lt;id&gt;.prefab.
    /// </summary>
    public static class TripoOptimizer
    {
        public const string OutDir = "Assets/OfficeChairChaos/Models";
        const string GenDir = OutDir + "/Generated";
        public static string SourceDir = "";
        public static readonly List<string> Log = new List<string>();
        public static bool Busy;

        static int TargetTris(string id)
        {
            if (id.StartsWith("C")) return 40000; // riders are the stars: 14k read as lumpy/faceted (user, Nov 5)
            if (id.StartsWith("H")) return 30000; // chairs are seen up close: keep casters and curves round
            if (id.StartsWith("W")) return 4000;  // wheel sets: up to 8 per chair, tiny on screen
            if (id == "hero_gary") return 16000;  // the map's landmark, seen large at the finish
            if (id == "hero_extinguisher") return 3000;   // small, and there are several
            // Mail Room / Warehouse set pieces (Nov 22). Repeated ones are cheap: a map can show 10-20 at once
            if (id == "hero_crate") return 1500;          // stacked many times; a box needs few triangles
            if (id == "hero_pallet_rack") return 2500;    // repeated along the aisles
            if (id == "hero_pallet_ramp") return 3000;
            if (id == "hero_conveyor") return 3500;       // a few belt sections
            if (id == "hero_sorting_desk") return 4000;   // the sorting floor's tables
            if (id == "hero_mailcart") return 5000;       // the Trolley Run cart, seen moving up close
            if (id == "hero_tube_station") return 5000;   // the Tube Station landmark
            if (id == "hero_forklift") return 6000;       // the Warehouse's moving landmark
            if (id.StartsWith("hero_")) return 7000;
            return 5000;
        }

        static int TexSize(string id) => id.StartsWith("H") || id.StartsWith("C") ? 2048 : id.StartsWith("hero_") && id != "hero_extinguisher" ? 1024 : 512;

        public static async void RunAll(string sourceDir, string[] ids)
        {
            if (Busy) { Debug.LogWarning("[TripoOptimizer] already running"); return; }
            Busy = true; Log.Clear();
            try
            {
                Directory.CreateDirectory(GenDir);
                foreach (var id in ids)
                {
                    string path = Path.Combine(sourceDir, id + ".glb");
                    if (!File.Exists(path)) { Log.Add(id + ": missing source"); continue; }
                    try { await Process(id, path); }
                    catch (System.Exception e) { Log.Add(id + ": ERROR " + e.Message); Debug.LogException(e); }
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                Busy = false;
                Debug.Log("[TripoOptimizer] done\n" + string.Join("\n", Log));
            }
        }

        static async Task Process(string id, string path)
        {
            var settings = new ImportSettings { GenerateMipMaps = false, TexturesReadable = true };
            using var gltf = new GltfImport(deferAgent: new UninterruptedDeferAgent());
            bool ok = await gltf.LoadFile(path, null, settings);
            if (!ok) { Log.Add(id + ": glTF load failed"); return; }
            var meshes = gltf.Meshes == null ? null : System.Linq.Enumerable.ToArray(gltf.Meshes);
            if (meshes == null || meshes.Length == 0) { Log.Add(id + ": no mesh"); return; }
            var src = meshes[0];

            // --- simplify ---
            var work = Object.Instantiate(src);
            int srcTris = CountTris(work);
            Mesh outMesh;
            int target = TargetTris(id);
            if (srcTris > target * 1.3f)
            {
                MeshLodUtility.GenerateMeshLods(work, 16);
                outMesh = ExtractLod(work, target, out int chosenTris, out int lodIndex);
                Log.Add($"{id}: {srcTris} -> {chosenTris} tris (lod {lodIndex})");
            }
            else
            {
                outMesh = Compact(work, 0, (int)work.GetSubMesh(0).indexCount, 0);
                Log.Add($"{id}: kept {srcTris} tris");
            }
            Object.DestroyImmediate(work);
            if (id.StartsWith("H") || id.StartsWith("C"))
            {
                // chairs: weld UV seams and rebuild crease-aware smooth normals (normals only, no Taubin here;
                // the runtime SeatFit pass re-smooths idempotently)
                var smoothed = OCC.SeatFit.SmoothNormals(outMesh, 65f);
                Object.DestroyImmediate(outMesh);
                outMesh = smoothed;
                Log.Add(id + ": smooth normals rebuilt");
            }
            outMesh.name = id + "_mesh";
            outMesh.RecalculateBounds();
            // overwrite in place: replacing the asset file would leave the existing prefab pointing at nothing
            string meshPath = $"{GenDir}/{id}_mesh.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing) { EditorUtility.CopySerialized(outMesh, existing); existing.name = id + "_mesh"; EditorUtility.SetDirty(existing); outMesh = existing; }
            else AssetDatabase.CreateAsset(outMesh, meshPath);

            // --- base colour texture ---
            Texture2D baseTex = null;
            var mat = gltf.GetMaterial(0);
            if (mat)
            {
                foreach (var prop in mat.GetTexturePropertyNames())
                {
                    if (prop.ToLower().Contains("basecolor") || prop == "_BaseMap" || prop == "_MainTex")
                    {
                        var t = mat.GetTexture(prop) as Texture2D;
                        if (t) { baseTex = t; break; }
                    }
                }
            }
            if (!baseTex && gltf.TextureCount > 0) baseTex = gltf.GetTexture(0);
            Texture2D savedTex = null;
            if (baseTex)
            {
                int size = TexSize(id);
                var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(baseTex, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var small = new Texture2D(size, size, TextureFormat.RGB24, false, false);
                small.ReadPixels(new Rect(0, 0, size, size), 0, 0); small.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                string texPath = $"{GenDir}/{id}_albedo.jpg";
                File.WriteAllBytes(texPath, small.EncodeToJPG(90));
                Object.DestroyImmediate(small);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.maxTextureSize = size; ti.mipmapEnabled = true; ti.sRGBTexture = true;
                ti.SaveAndReimport();
                savedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            // --- material ---
            string matPath = $"{GenDir}/{id}_mat.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", savedTex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);

            // --- prefab ---
            var go = new GameObject(id);
            go.AddComponent<MeshFilter>().sharedMesh = outMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.On;
            PrefabUtility.SaveAsPrefabAsset(go, $"{OutDir}/{id}.prefab");
            Object.DestroyImmediate(go);
        }

        internal static int CountTris(Mesh m)
        {
            int n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += (int)m.GetSubMesh(s).indexCount / 3;
            return n;
        }

        internal static Mesh ExtractLod(Mesh m, int target, out int chosenTris, out int lodIndex)
        {
            var lods = m.GetLods(0);
            lodIndex = lods.Length - 1;
            for (int i = 0; i < lods.Length; i++)
            {
                if (lods[i].indexCount / 3 <= target) { lodIndex = i; break; }
            }
            var r = lods[lodIndex];
            chosenTris = (int)r.indexCount / 3;
            return Compact(m, (int)r.indexStart, (int)r.indexCount, 0);
        }

        /// <summary>Build a standalone mesh from a range of the index buffer, keeping only referenced vertices.</summary>
        internal static Mesh Compact(Mesh m, int indexStart, int indexCount, int submesh)
        {
            using var dataArr = Mesh.AcquireReadOnlyMeshData(m);
            var data = dataArr[0];
            int vcount = data.vertexCount;
            var pos = new NativeArray<Vector3>(vcount, Allocator.Temp);
            data.GetVertices(pos);
            bool hasN = data.HasVertexAttribute(VertexAttribute.Normal);
            bool hasUV = data.HasVertexAttribute(VertexAttribute.TexCoord0);
            var nrm = new NativeArray<Vector3>(hasN ? vcount : 0, Allocator.Temp);
            var uv = new NativeArray<Vector2>(hasUV ? vcount : 0, Allocator.Temp);
            if (hasN) data.GetNormals(nrm);
            if (hasUV) data.GetUVs(0, uv);

            var idx = new int[indexCount];
            if (data.indexFormat == IndexFormat.UInt32)
            {
                var src = data.GetIndexData<uint>();
                for (int i = 0; i < indexCount; i++) idx[i] = (int)src[indexStart + i];
            }
            else
            {
                var src = data.GetIndexData<ushort>();
                for (int i = 0; i < indexCount; i++) idx[i] = src[indexStart + i];
            }

            var remap = new Dictionary<int, int>();
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>();
            var tris = new int[indexCount];
            for (int i = 0; i < indexCount; i++)
            {
                int v = idx[i];
                if (!remap.TryGetValue(v, out int nv))
                {
                    nv = P.Count; remap[v] = nv;
                    P.Add(pos[v]);
                    if (hasN) N.Add(nrm[v]);
                    if (hasUV) U.Add(uv[v]);
                }
                tris[i] = nv;
            }
            pos.Dispose(); nrm.Dispose(); uv.Dispose();

            var mesh = new Mesh();
            mesh.indexFormat = P.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(P);
            if (hasN) mesh.SetNormals(N);
            if (hasUV) mesh.SetUVs(0, U);
            mesh.SetTriangles(tris, 0);
            if (!hasN) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
