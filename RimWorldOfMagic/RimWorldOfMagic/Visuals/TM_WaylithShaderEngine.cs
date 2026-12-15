using System;
using System.Collections.Generic;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// Central zero-allocation Waylith GLSL 450 shader manager, pre-warmer, Line-of-Sight occlusion surface builder,
    /// and pre-baked GPU ballistic particle (ejecta) mesh pool for RimWorld 1.7.
    /// Gracefully degrades to null/no-op in headless unit tests where ShaderDefs are not loaded.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TM_WaylithShaderEngine
    {
        // Uniform Property IDs
        public static readonly int PropEnds = Shader.PropertyToID("_Ends");
        public static readonly int PropState = Shader.PropertyToID("_State");
        public static readonly int PropStage = Shader.PropertyToID("_Stage");
        public static readonly int PropArc = Shader.PropertyToID("_Arc");
        public static readonly int PropGeom = Shader.PropertyToID("_Geom");
        public static readonly int PropStyle = Shader.PropertyToID("_Style");
        public static readonly int PropParams = Shader.PropertyToID("_Params");
        public static readonly int PropPrimary = Shader.PropertyToID("_Primary");
        public static readonly int PropGlow = Shader.PropertyToID("_Glow");
        public static readonly int PropSpellSig = Shader.PropertyToID("_SpellSig");
        public static readonly int PropMapParams = Shader.PropertyToID("_MapParams");
        public static readonly int PropSubParams = Shader.PropertyToID("_SubParams");
        public static readonly int PropStreamParams = Shader.PropertyToID("_StreamParams");

        public static readonly MaterialPropertyBlock SharedBlock = new MaterialPropertyBlock();

        private static Texture2D fluidJetsAtlas;
        private static Texture2D vortexPlumeAtlas;
        private static bool atlasesResolved;

        private static Material matGroundSanctuary;
        private static Material matArcaneSigil;
        private static Material matProjectileWake;
        private static Material matEnergyBeam;
        private static Material matMartialArc;
        private static Material matPlumeEruption;
        private static Material matEjecta;
        private static Material matAetherStream;
        private static Material matWorldAetherStream;

        private static Mesh unitUvQuad;
        private static Mesh[] ejectaMeshes;
        private static bool shadersPrewarmed;

        public static VfxQualityTier ActiveTier => Settings.EffectiveVfxQualityTier();
        public static bool UseGpuShaders => ActiveTier != VfxQualityTier.Classic;
        public static float TierShaderValue => ActiveTier == VfxQualityTier.Ultra ? 2.0f : 1.0f;

        public static Shader TryGetShader(string shaderDefName)
        {
            if (!UnityData.IsInMainThread) return null;
            ShaderDef def = DefDatabase<ShaderDef>.GetNamedSilentFail(shaderDefName);
            return def?.Shader;
        }

        private static void EnsureAtlases()
        {
            if (atlasesResolved || !UnityData.IsInMainThread) return;
            atlasesResolved = true;
            fluidJetsAtlas = ContentFinder<Texture2D>.Get("Vfx/Atlases/TM_FluidJetsAtlas", reportFailure: false) ?? BaseContent.BlackTex;
            vortexPlumeAtlas = ContentFinder<Texture2D>.Get("Vfx/Atlases/TM_VortexPlumeAtlas", reportFailure: false) ?? BaseContent.BlackTex;
        }

        public static Texture2D FluidJetsAtlas
        {
            get { EnsureAtlases(); return fluidJetsAtlas ?? BaseContent.BlackTex; }
        }

        public static Texture2D VortexPlumeAtlas
        {
            get { EnsureAtlases(); return vortexPlumeAtlas ?? BaseContent.BlackTex; }
        }

        public static Mesh UnitUvQuad
        {
            get
            {
                if (unitUvQuad != null) return unitUvQuad;
                unitUvQuad = new Mesh
                {
                    name = "TM_WaylithUnitUvQuad",
                    vertices = new[]
                    {
                        new Vector3(-0.5f, 0f, -0.5f),
                        new Vector3(-0.5f, 0f,  0.5f),
                        new Vector3( 0.5f, 0f,  0.5f),
                        new Vector3( 0.5f, 0f, -0.5f)
                    },
                    uv = new[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(0f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(1f, 0f)
                    },
                    colors32 = new[]
                    {
                        new Color32(255, 255, 255, 255),
                        new Color32(255, 255, 255, 255),
                        new Color32(255, 255, 255, 255),
                        new Color32(255, 255, 255, 255)
                    },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 }
                };
                unitUvQuad.RecalculateBounds();
                return unitUvQuad;
            }
        }

        public static Material GroundSanctuaryMat => GetOrBuildAtlasMat(ref matGroundSanctuary, "TM_Shader_GroundSanctuary", "_PlumeAtlas", VortexPlumeAtlas, 2902);
        public static Material ArcaneSigilMat => GetOrBuildAtlasMat(ref matArcaneSigil, "TM_Shader_ArcaneSigil", "_PlumeAtlas", VortexPlumeAtlas, 3108);
        public static Material ProjectileWakeMat => GetOrBuildAtlasMat(ref matProjectileWake, "TM_Shader_ProjectileWake", "_FlowAtlas", FluidJetsAtlas, 3152);
        public static Material EnergyBeamMat => GetOrBuildAtlasMat(ref matEnergyBeam, "TM_Shader_EnergyBeam", "_FlowAtlas", FluidJetsAtlas, 3154);
        public static Material MartialArcMat => GetOrBuildAtlasMat(ref matMartialArc, "TM_Shader_MartialArc", "_FlowAtlas", FluidJetsAtlas, 3156);
        public static Material PlumeEruptionMat => GetOrBuildAtlasMat(ref matPlumeEruption, "TM_Shader_PlumeEruption", "_PlumeAtlas", VortexPlumeAtlas, 3158);

        public static Material EjectaMat
        {
            get
            {
                if (!UnityData.IsInMainThread) return null;
                Shader sh = TryGetShader("TM_Shader_Ejecta");
                if (sh == null) return null;
                if (matEjecta == null || matEjecta.shader != sh)
                    matEjecta = new Material(sh) { name = "TM_Mat_Ejecta", renderQueue = 3164 };
                return matEjecta;
            }
        }

        public static Material GetAetherStreamMaterial(Texture2D ribbonTex, bool worldLayer)
        {
            if (!UnityData.IsInMainThread || ribbonTex == null) return null;
            string defName = worldLayer ? "TM_Shader_WorldAetherStream" : "TM_Shader_AetherStream";
            Shader sh = TryGetShader(defName);
            if (sh == null) return null;

            ref Material slot = ref (worldLayer ? ref matWorldAetherStream : ref matAetherStream);
            if (slot == null || slot.shader != sh)
            {
                slot = new Material(sh)
                {
                    name = worldLayer ? "TM_Mat_WorldAetherStream" : "TM_Mat_AetherStream",
                    renderQueue = worldLayer ? 3902 : 3626
                };
                slot.SetTexture("_RibbonTex", ribbonTex);
                slot.SetTexture("_FlowAtlas", FluidJetsAtlas);
            }
            else if (slot.GetTexture("_RibbonTex") != ribbonTex)
            {
                slot.SetTexture("_RibbonTex", ribbonTex);
            }
            return slot;
        }

        public static Material CreateAetherFieldMaterial(Texture2D fieldTex, Texture2D impTex)
        {
            if (!UnityData.IsInMainThread) return null;
            Shader sh = TryGetShader("TM_Shader_AetherField");
            if (sh == null) return null;
            var m = new Material(sh)
            {
                name = "TM_Mat_AetherFieldInstance",
                renderQueue = 3612
            };
            m.SetTexture("_FieldTex", fieldTex);
            m.SetTexture("_ImpurityTex", impTex);
            m.SetTexture("_FlowAtlas", FluidJetsAtlas);
            return m;
        }

        private static Material GetOrBuildAtlasMat(ref Material slot, string shaderDefName, string texUniform, Texture2D atlas, int queue)
        {
            if (!UnityData.IsInMainThread) return null;
            Shader sh = TryGetShader(shaderDefName);
            if (sh == null) return null;
            if (slot == null || slot.shader != sh)
            {
                slot = new Material(sh)
                {
                    name = "TM_Mat_" + shaderDefName,
                    renderQueue = queue
                };
                if (!string.IsNullOrEmpty(texUniform) && atlas != null)
                    slot.SetTexture(texUniform, atlas);
            }
            return slot;
        }

        /// <summary>
        /// Pre-warms Waylith SPIR-V pipeline compilation on the first map frame using tiny zero-alpha quads
        /// so the very first combat spell cast never incurs a shader compile hitch.
        /// </summary>
        public static void PrewarmIfNeeded(Vector3 cameraMapPos)
        {
            if (shadersPrewarmed || !UseGpuShaders || !UnityData.IsInMainThread) return;
            Material beam = EnergyBeamMat;
            if (beam == null) return;
            shadersPrewarmed = true;

            Matrix4x4 tiny = Matrix4x4.TRS(cameraMapPos, Quaternion.identity, new Vector3(0.05f, 1f, 0.05f));
            SharedBlock.Clear();
            SharedBlock.SetVector(PropPrimary, new Vector4(0f, 0f, 0f, 0f));

            Material[] mats = { GroundSanctuaryMat, ArcaneSigilMat, ProjectileWakeMat, beam, MartialArcMat, PlumeEruptionMat };
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null)
                    Graphics.DrawMesh(UnitUvQuad, tiny, mats[i], 0, null, 0, SharedBlock);
            }

            Material ej = EjectaMat;
            if (ej != null)
            {
                Mesh ejMesh = GetPooledEjectaMesh(0);
                if (ejMesh != null)
                    Graphics.DrawMesh(ejMesh, tiny, ej, 0, null, 0, SharedBlock);
            }
        }

        // =====================================================================
        // PRE-BAKED GPU BALLISTIC EJECTA & LIGHTNING FORK MESH POOL (ZERO CPU TICK)
        // =====================================================================

        public static Mesh GetPooledEjectaMesh(int seed)
        {
            if (!UnityData.IsInMainThread) return null;
            if (ejectaMeshes == null)
            {
                ejectaMeshes = new Mesh[6];
                for (int i = 0; i < ejectaMeshes.Length; i++)
                    ejectaMeshes[i] = BakeEjectaMesh(101 + i * 7919);
            }
            return ejectaMeshes[(seed & 0x7FFFFFFF) % ejectaMeshes.Length];
        }

        private static Mesh BakeEjectaMesh(int seed)
        {
            const int sparkCount = 420;
            const int chunkCount = 48;
            const int forkBranches = 8;
            const int forkSteps = 14;
            const int totalQuads = sparkCount + chunkCount + forkBranches * forkSteps;

            var verts = new Vector3[totalQuads * 4];
            var cols = new Color32[totalQuads * 4];
            var uvs = new Vector2[totalQuads * 4];
            var tris = new int[totalQuads * 6];

            var rng = new System.Random(seed);
            int cursor = 0;

            float Next() => (float)rng.NextDouble();

            void PushQuad(Vector2 a, Vector2 b, float delay, Color param)
            {
                int v = cursor * 4;
                int t = cursor * 6;
                Color32 c32 = param;
                for (int j = 0; j < 4; j++)
                {
                    Vector2 p = j < 2 ? a : b;
                    verts[v + j] = new Vector3(p.x, delay, p.y);
                    cols[v + j] = c32;
                    uvs[v + j] = new Vector2((j % 2) * 2 - 1, j < 2 ? -1f : 1f);
                }
                tris[t + 0] = v;
                tris[t + 1] = v + 1;
                tris[t + 2] = v + 2;
                tris[t + 3] = v + 2;
                tris[t + 4] = v + 1;
                tris[t + 5] = v + 3;
                cursor++;
            }

            // 1. Hot velocity-aligned sparks
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = Next() * Mathf.PI * 2f;
                float r = (0.12f + 0.88f * Mathf.Sqrt(Next())) * 0.65f;
                Vector2 p = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float delay = Next() * 0.22f;
                PushQuad(p, p, delay, new Color(0.10f, Next(), Next(), Next()));
            }

            // 2. Faceted chunks / shards / embers
            for (int i = 0; i < chunkCount; i++)
            {
                float ang = Next() * Mathf.PI * 2f;
                float r = (0.15f + 0.85f * Next()) * 0.72f;
                Vector2 p = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float delay = Next() * 0.18f;
                PushQuad(p, p, delay, new Color(0.62f, Next(), Next(), Next()));
            }

            // 3. Branching electric / arcane forks
            for (int b = 0; b < forkBranches; b++)
            {
                float baseAng = (b / (float)forkBranches) * Mathf.PI * 2f + (Next() - 0.5f) * 0.55f;
                Vector2 start = new Vector2(Mathf.Cos(baseAng), Mathf.Sin(baseAng)) * 0.18f;
                Vector2 end = new Vector2(Mathf.Cos(baseAng + (Next() - 0.5f) * 0.45f), Mathf.Sin(baseAng + (Next() - 0.5f) * 0.45f)) * (1.15f + Next() * 0.95f);
                float delay = Next() * 0.16f;
                Vector2 prev = start;
                for (int s = 1; s <= forkSteps; s++)
                {
                    float h = s / (float)forkSteps;
                    float jAng = Next() * Mathf.PI * 2f;
                    Vector2 jitter = new Vector2(Mathf.Cos(jAng), Mathf.Sin(jAng)) * (0.06f + Next() * 0.18f) * Mathf.Sin(h * Mathf.PI);
                    Vector2 cur = Vector2.Lerp(start, end, h) + jitter;
                    Vector2 dir = (cur - prev);
                    if (dir.sqrMagnitude > 1e-6f) dir.Normalize();
                    else dir = new Vector2(1f, 0f);

                    PushQuad(prev - dir * 0.03f, cur + dir * 0.03f, delay,
                        new Color(0.95f, 1f - 0.55f * h, 0.5f - 0.5f * dir.y, 0.5f + 0.5f * dir.x));
                    prev = cur;
                }
            }

            var mesh = new Mesh
            {
                name = "TM_WaylithEjecta_" + seed,
                vertices = verts,
                colors32 = cols,
                uv = uvs,
                triangles = tris,
                bounds = new Bounds(Vector3.zero, new Vector3(36f, 8f, 36f))
            };
            return mesh;
        }

        // =====================================================================
        // LINE-OF-SIGHT OCCLUSION SURFACE BUILDER FOR LARGE ULTRA AOE BLASTS
        // =====================================================================

        private static readonly List<Vector3> SightVerts = new List<Vector3>(1024);
        private static readonly List<Color32> SightCols = new List<Color32>(1024);
        private static readonly List<Vector2> SightUvs = new List<Vector2>(1024);
        private static readonly List<int> SightTris = new List<int>(4096);

        public static Mesh BuildSightOccludedSurface(Map map, Vector3 worldCenter, float reachRadius)
        {
            if (map == null || !UnityData.IsInMainThread) return null;
            IntVec3 originCell = worldCenter.ToIntVec3();
            if (!originCell.InBounds(map)) return null;

            int pad = Mathf.Clamp(Mathf.CeilToInt(reachRadius) + 2, 3, 18);
            int minX = Mathf.Max(0, originCell.x - pad);
            int maxX = Mathf.Min(map.Size.x - 1, originCell.x + pad);
            int minZ = Mathf.Max(0, originCell.z - pad);
            int maxZ = Mathf.Min(map.Size.z - 1, originCell.z + pad);

            int stride = (maxX - minX) + 1;
            int rows = (maxZ - minZ) + 1;
            if (stride < 2 || rows < 2) return null;

            SightVerts.Clear();
            SightCols.Clear();
            SightUvs.Clear();
            SightTris.Clear();

            float reachSq = (reachRadius + 2.2f) * (reachRadius + 2.2f);
            bool[] vis = new bool[stride * rows];

            for (int rz = 0; rz < rows; rz++)
            {
                int cz = minZ + rz;
                for (int rx = 0; rx < stride; rx++)
                {
                    int cx = minX + rx;
                    int i = rz * stride + rx;
                    IntVec3 cell = new IntVec3(cx, 0, cz);
                    float dx = (cx + 0.5f) - worldCenter.x;
                    float dz = (cz + 0.5f) - worldCenter.z;

                    bool clear = (dx * dx + dz * dz <= reachSq)
                              && !cell.Fogged(map)
                              && (cell == originCell || GenSight.LineOfSight(originCell, cell, map, skipFirstCell: true));
                    vis[i] = clear;

                    // Local offset relative to worldCenter so drawing at worldCenter places vertices in exact world XZ!
                    SightVerts.Add(new Vector3(dx, 0f, dz));
                    SightCols.Add(clear ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255));
                    SightUvs.Add(new Vector2(rx / (float)(stride - 1), rz / (float)(rows - 1)));

                    if (rx > 0 && rz > 0)
                    {
                        int i00 = i - stride - 1;
                        int i10 = i - stride;
                        int i01 = i - 1;
                        int i11 = i;
                        if (vis[i00] || vis[i10] || vis[i01] || vis[i11])
                        {
                            SightTris.Add(i00); SightTris.Add(i01); SightTris.Add(i11);
                            SightTris.Add(i00); SightTris.Add(i11); SightTris.Add(i10);
                        }
                    }
                }
            }

            if (SightTris.Count == 0) return null;

            var mesh = new Mesh
            {
                name = "TM_SightOccludedSurface"
            };
            mesh.SetVertices(SightVerts);
            mesh.SetColors(SightCols);
            mesh.SetUVs(0, SightUvs);
            mesh.SetTriangles(SightTris, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(pad * 2.5f, 4f, pad * 2.5f));
            return mesh;
        }
    }
}
