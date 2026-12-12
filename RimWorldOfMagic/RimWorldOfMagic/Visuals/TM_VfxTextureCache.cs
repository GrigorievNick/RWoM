using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// Main-thread lazy texture, material & pooled quad-mesh cache for TM_VfxDef.
    /// Evicts idle material wrappers after 180s to keep memory footprint lean.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TM_VfxTextureCache
    {
        private sealed class CachedEntry
        {
            public Texture2D Texture;
            public Material MatLit;
            public Material MatPost;
            public Material MatAdd;
            public float LastUsedRealtime;
        }

        private static readonly Dictionary<string, CachedEntry> Entries = new Dictionary<string, CachedEntry>(StringComparer.Ordinal);
        private static readonly List<string> EvictScratch = new List<string>();
        private static readonly List<Mesh> QuadPool = new List<Mesh>(64);
        private static int quadPoolFrame = -1;
        private static int quadPoolUsed = 0;
        private static float lastSweepRealtime = 0f;

        public static readonly int ColorPropId = Shader.PropertyToID("_Color");
        public static readonly MaterialPropertyBlock SharedPropBlock = new MaterialPropertyBlock();

        static TM_VfxTextureCache()
        {
        }

        public static int CachedTextureCount => Entries.Count;

        public static Rect GetFrameUvRect(int frameIndex, int cols, int rows, int totalFrames)
        {
            cols = Mathf.Max(1, cols);
            rows = Mathf.Max(1, rows);
            totalFrames = Mathf.Max(1, totalFrames);
            int f = ((frameIndex % totalFrames) + totalFrames) % totalFrames;
            int col = f % cols;
            int row = (f / cols) % rows;
            float uw = 1f / cols;
            float vh = 1f / rows;
            return new Rect(col * uw, 1f - (row + 1) * vh, uw, vh);
        }

        public static Texture2D GetTexture(string texPath)
        {
            if (string.IsNullOrEmpty(texPath) || !UnityData.IsInMainThread)
                return null;

            float now = Time.realtimeSinceStartup;
            if (Entries.TryGetValue(texPath, out CachedEntry entry) && entry.Texture != null)
            {
                entry.LastUsedRealtime = now;
                return entry.Texture;
            }

            Texture2D loaded = ContentFinder<Texture2D>.Get(texPath, reportFailure: false);
            if (loaded == null) return null;

            Entries[texPath] = new CachedEntry
            {
                Texture = loaded,
                LastUsedRealtime = now
            };
            return loaded;
        }

        public static Material GetMaterial(string texPath, TM_VfxBlendMode mode)
        {
            if (string.IsNullOrEmpty(texPath) || !UnityData.IsInMainThread)
                return null;

            Texture2D tex = GetTexture(texPath);
            if (tex == null) return null;

            CachedEntry entry = Entries[texPath];
            entry.LastUsedRealtime = Time.realtimeSinceStartup;

            switch (mode)
            {
                case TM_VfxBlendMode.Lit:
                    if (entry.MatLit == null)
                        entry.MatLit = CreateUnpooledMaterial(tex, ShaderDatabase.Transparent, "TMVfx_Lit_" + tex.name);
                    return entry.MatLit;
                case TM_VfxBlendMode.Add:
                    if (entry.MatAdd == null)
                        entry.MatAdd = CreateUnpooledMaterial(tex, ShaderDatabase.MoteGlow, "TMVfx_Add_" + tex.name);
                    return entry.MatAdd;
                default:
                    if (entry.MatPost == null)
                        entry.MatPost = CreateUnpooledMaterial(tex, ShaderDatabase.TransparentPostLight ?? ShaderDatabase.Transparent, "TMVfx_Post_" + tex.name);
                    return entry.MatPost;
            }
        }

        private static Material CreateUnpooledMaterial(Texture2D tex, Shader shader, string name)
        {
            var mat = new Material(shader ?? ShaderDatabase.Transparent)
            {
                name = name,
                mainTexture = tex
            };
            return mat;
        }

        /// <summary>
        /// Borrows a reusable XZ-plane quad mesh with custom UV sub-rect & pivot for this rendered frame.
        /// </summary>
        public static Mesh RentQuadMesh(Rect uvRect, Vector2 pivot)
        {
            if (Time.frameCount != quadPoolFrame)
            {
                quadPoolFrame = Time.frameCount;
                quadPoolUsed = 0;
            }

            Mesh m;
            if (quadPoolUsed < QuadPool.Count)
            {
                m = QuadPool[quadPoolUsed++];
            }
            else
            {
                m = new Mesh { name = "TM_VfxQuad_" + QuadPool.Count };
                m.vertices = new Vector3[4];
                m.uv = new Vector2[4];
                m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                QuadPool.Add(m);
                quadPoolUsed++;
            }

            float x0 = -pivot.x;
            float x1 = 1f - pivot.x;
            float z0 = -pivot.y;
            float z1 = 1f - pivot.y;

            m.vertices = new[]
            {
                new Vector3(x0, 0f, z0),
                new Vector3(x0, 0f, z1),
                new Vector3(x1, 0f, z1),
                new Vector3(x1, 0f, z0)
            };
            m.uv = new[]
            {
                new Vector2(uvRect.xMin, uvRect.yMin),
                new Vector2(uvRect.xMin, uvRect.yMax),
                new Vector2(uvRect.xMax, uvRect.yMax),
                new Vector2(uvRect.xMax, uvRect.yMin)
            };
            m.RecalculateBounds();
            return m;
        }

        public static void SweepIdleTextures(float maxIdleSeconds = 180f)
        {
            if (!UnityData.IsInMainThread || Entries.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            if (now - lastSweepRealtime < 30f) return;
            lastSweepRealtime = now;

            EvictScratch.Clear();
            foreach (var kv in Entries)
            {
                if (now - kv.Value.LastUsedRealtime > maxIdleSeconds)
                    EvictScratch.Add(kv.Key);
            }

            for (int i = 0; i < EvictScratch.Count; i++)
            {
                string key = EvictScratch[i];
                if (Entries.TryGetValue(key, out CachedEntry e))
                {
                    if (e.MatLit != null) UnityEngine.Object.Destroy(e.MatLit);
                    if (e.MatPost != null) UnityEngine.Object.Destroy(e.MatPost);
                    if (e.MatAdd != null) UnityEngine.Object.Destroy(e.MatAdd);
                    Entries.Remove(key);
                }
            }
        }
    }
}
