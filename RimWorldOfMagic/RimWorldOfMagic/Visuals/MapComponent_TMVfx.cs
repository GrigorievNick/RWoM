using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    public struct TM_VfxParticle
    {
        public Vector3 Pos;
        public Vector3 Vel;
        public float Age;
        public float MaxLife;
        public float Size;
        public float Drag;
        public Color Start;
        public Color Mid;
        public Color End;
    }

    public sealed class TM_VfxInstance
    {
        public int Id;
        public TM_VfxDef Def;
        public Vector3 Position;
        public Thing AttachedThing;
        public float DirectionDeg;
        public int Rank;
        public float ScaleMultiplier = 1f;
        public Color PrimaryTint = Color.white;
        public Color GlowTint = Color.white;
        public float Age;
        public bool Released;
        public uint Seed;
        public readonly float[] EmitterAccum;
        public readonly List<TM_VfxParticle> Particles = new List<TM_VfxParticle>(24);

        public TM_VfxInstance(int id, TM_VfxDef def)
        {
            Id = id;
            Def = def;
            Seed = (uint)(id * 2654435761u + 17u);
            EmitterAccum = new float[def?.layers?.Count ?? 0];
        }

        public float NextRand01()
        {
            uint x = Seed;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            Seed = x == 0 ? 1u : x;
            return (Seed & 0x00FFFFFFu) / (float)0x01000000u;
        }

        public float NextRange(float min, float max) => min + (max - min) * NextRand01();
    }

    public static class TM_VfxPlayer
    {
        public static Action<Map> OnDrawMapExtras;

        public static TM_VfxInstance PlayAt(
            Map map,
            string vfxDefName,
            Vector3 worldPos,
            Color primaryTint,
            Color glowTint,
            int rank = 0,
            float scale = 1f,
            float directionDeg = 0f,
            Thing attached = null)
        {
            if (map == null || string.IsNullOrEmpty(vfxDefName)) return null;
            if (Current.ProgramState != ProgramState.Playing) return null;

            TM_VfxDef def = DefDatabase<TM_VfxDef>.GetNamedSilentFail(vfxDefName);
            if (def == null) return null;

            var comp = map.GetComponent<MapComponent_TMVfx>();
            return comp?.Spawn(def, worldPos, primaryTint, glowTint, rank, scale, directionDeg, attached);
        }
    }

    /// <summary>
    /// Per-map declarative VFX timeline & dual-pass (Lit -> Post -> Add) renderer.
    /// Runs strictly on the main thread inside MapComponentUpdate; never touches Verse.Rand.
    /// </summary>
    public class MapComponent_TMVfx : MapComponent, IDisposable
    {
        private const int MaxActiveInstances = 96;
        private const int MaxParticlesPerInstance = 40;

        public void Dispose()
        {
            TM_GpuSkillVfxDirector.ClearMapResources(map);
        }

        private struct DrawCall
        {
            public Material Mat;
            public Mesh Mesh;
            public Matrix4x4 Matrix;
            public Color Color;
        }

        private readonly List<TM_VfxInstance> active = new List<TM_VfxInstance>(32);
        private readonly List<DrawCall> bucketLit = new List<DrawCall>(48);
        private readonly List<DrawCall> bucketPost = new List<DrawCall>(48);
        private readonly List<DrawCall> bucketAdd = new List<DrawCall>(64);
        private int nextId = 1;
        private float lastRealtime = -1f;

        public int ActiveInstanceCount => active.Count;

        public MapComponent_TMVfx(Map map) : base(map)
        {
        }

        public TM_VfxInstance Spawn(
            TM_VfxDef def,
            Vector3 worldPos,
            Color primaryTint,
            Color glowTint,
            int rank,
            float scale,
            float directionDeg,
            Thing attached)
        {
            if (def == null) return null;
            if (active.Count >= MaxActiveInstances)
                active.RemoveAt(0);

            var inst = new TM_VfxInstance(nextId++, def)
            {
                Position = worldPos,
                AttachedThing = attached,
                DirectionDeg = directionDeg,
                Rank = Mathf.Clamp(rank, 0, 3),
                ScaleMultiplier = Mathf.Clamp(scale, 0.25f, 4f) * TM_SchoolVisualProfile.RankScaleFactor(rank),
                PrimaryTint = primaryTint,
                GlowTint = glowTint
            };
            active.Add(inst);
            return inst;
        }

        public override void MapComponentUpdate()
        {
            if (!UnityData.IsInMainThread || Current.ProgramState != ProgramState.Playing)
                return;
            if (map == null || Find.CurrentMap != map)
                return;

            float now = Time.realtimeSinceStartup;
            float realDt = lastRealtime < 0f ? 0.016f : Mathf.Clamp(now - lastRealtime, 0f, 0.06f);
            lastRealtime = now;

            float rateMult = Find.TickManager != null && Find.TickManager.Paused
                ? 0f
                : Mathf.Clamp(Find.TickManager?.TickRateMultiplier ?? 1f, 0f, 3.5f);
            float dt = realDt * rateMult;

            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();

            // 1. Update & render active declarative TM_VfxDef instances
            bucketLit.Clear();
            bucketPost.Clear();
            bucketAdd.Clear();

            for (int i = active.Count - 1; i >= 0; i--)
            {
                TM_VfxInstance inst = active[i];
                if (inst.AttachedThing != null)
                {
                    if (inst.AttachedThing.Destroyed || !inst.AttachedThing.Spawned || inst.AttachedThing.Map != map)
                        inst.Released = true;
                    else
                        inst.Position = inst.AttachedThing.DrawPos;
                }

                inst.Age += dt;
                if (!inst.Released && inst.Def.loopEnd > inst.Def.loopStart && inst.Def.loopStart >= 0f && inst.Age >= inst.Def.loopEnd)
                {
                    float span = Mathf.Max(0.05f, inst.Def.loopEnd - inst.Def.loopStart);
                    inst.Age = inst.Def.loopStart + ((inst.Age - inst.Def.loopStart) % span);
                }

                bool finished = inst.Age >= inst.Def.duration && inst.Particles.Count == 0;
                if (finished)
                {
                    active.RemoveAt(i);
                    continue;
                }

                if (!inst.Position.ToIntVec3().Fogged(map) && !ShouldDeferToGpuShader(inst.Def))
                    EvaluateAndCollectDraws(inst, dt, intensity);
            }

            FlushBucket(bucketLit);
            FlushBucket(bucketPost);
            FlushBucket(bucketAdd);

            // 2. Step & render native Waylith GLSL 450 GPU VFX (Enhanced & Ultra tiers)
            TM_GpuSkillVfxDirector.StepAndDraw(map, dt, intensity);

            // 3. Draw [VFX-2] Warmup Circles/Telegraphs/Wakes & [VFX-3] Ground/Avatar layers
            TM_VfxPlayer.OnDrawMapExtras?.Invoke(map);

            // 3. Periodic idle texture cache eviction (180s)
            TM_VfxTextureCache.SweepIdleTextures(180f);
        }

        private static bool ShouldDeferToGpuShader(TM_VfxDef def)
        {
            if (def == null || !TM_WaylithShaderEngine.UseGpuShaders)
                return false;
            // Only suppress built-in sprite bursts/flights when Waylith GPU shaders are compiled & active
            if (TM_WaylithShaderEngine.PlumeEruptionMat == null)
                return false;
            string n = def.defName;
            return n == "TM_Vfx_CastBurst"
                || n == "TM_Vfx_SpellImpact"
                || n == "TM_Vfx_LightningImpact"
                || n == "TM_Vfx_HolyPulse"
                || n == "TM_Vfx_ReactionPop"
                || n == "TM_Vfx_BoltFlight"
                || n == "TM_Vfx_ShardFlight"
                || n == "TM_Vfx_LightningFlight";
        }

        private void EvaluateAndCollectDraws(TM_VfxInstance inst, float dt, float intensity)
        {
            var layers = inst.Def.layers;
            if (layers != null && inst.Age <= inst.Def.duration)
            {
                for (int l = 0; l < layers.Count; l++)
                {
                    TM_VfxLayerDef layer = layers[l];
                    if (layer == null || inst.Rank < layer.fromRank) continue;

                    TM_VfxElementDef el = layer.ResolvedElement ?? DefDatabase<TM_VfxElementDef>.GetNamedSilentFail(layer.element);
                    if (el == null) continue;

                    // Optional particle emitter on this layer
                    if (layer.emitter != null && dt > 0f && inst.Age <= layer.emitter.emitDuration)
                        StepEmitter(inst, l, layer, dt);

                    float op = Mathf.Clamp01(layer.OpacityTrack.Evaluate(inst.Age)) * Mathf.Clamp(intensity, 0.25f, 1.15f);
                    float sc = layer.ScaleTrack.Evaluate(inst.Age) * inst.ScaleMultiplier * (1f + inst.Rank * layer.perRankScale);
                    if (op <= 0.005f || sc <= 0.01f) continue;

                    int totalFrames = Mathf.Max(1, el.frames);
                    int frameIdx = totalFrames <= 1
                        ? 0
                        : (layer.loop
                            ? Mathf.FloorToInt(inst.Age * Mathf.Max(1f, layer.fps)) % totalFrames
                            : Mathf.Clamp(Mathf.FloorToInt((inst.Age / Mathf.Max(0.05f, inst.Def.duration)) * totalFrames), 0, totalFrames - 1));

                    Rect uv = TM_VfxTextureCache.GetFrameUvRect(frameIdx, el.gridCols, el.gridRows, totalFrames);
                    Mesh quad = TM_VfxTextureCache.RentQuadMesh(uv, el.pivot);

                    float alt = layer.plane == TM_VfxPlane.Ground
                        ? AltitudeLayer.MoteLow.AltitudeFor()
                        : AltitudeLayer.MoteOverhead.AltitudeFor();
                    Vector3 pos = new Vector3(inst.Position.x, alt + l * 0.0005f, inst.Position.z);

                    float rotY = (layer.alignToDirection ? inst.DirectionDeg : 0f) + inst.Age * layer.spin;
                    Vector3 baseScale = new Vector3(el.baseSize.x * sc, 1f, el.baseSize.y * sc);
                    if (layer.plane == TM_VfxPlane.Standing25D)
                        baseScale.z *= 0.38f;

                    Quaternion q = Quaternion.Euler(0f, rotY, 0f);
                    Color baseCol = layer.ParsedColor;
                    if (layer.usePrimaryTint)
                        baseCol *= inst.PrimaryTint;
                    baseCol.a *= op;

                    Material baseMat = TM_VfxTextureCache.GetMaterial(el.texPath, layer.mode);
                    if (baseMat != null)
                    {
                        var call = new DrawCall
                        {
                            Mat = baseMat,
                            Mesh = quad,
                            Matrix = Matrix4x4.TRS(pos, q, baseScale),
                            Color = baseCol
                        };
                        if (layer.mode == TM_VfxBlendMode.Lit) bucketLit.Add(call);
                        else if (layer.mode == TM_VfxBlendMode.Add) bucketAdd.Add(call);
                        else bucketPost.Add(call);
                    }

                    // Dual-Pass Wide Additive Glow (*_glow.png on 1.85x quad so bloom never clips!)
                    float glowAmt = Mathf.Clamp01(layer.GlowTrack.Evaluate(inst.Age)) * intensity * 0.78f;
                    if (!string.IsNullOrEmpty(el.glowTexPath) && glowAmt > 0.01f)
                    {
                        Material glowMat = TM_VfxTextureCache.GetMaterial(el.glowTexPath, TM_VfxBlendMode.Add);
                        if (glowMat != null)
                        {
                            Color gCol = layer.ParsedGlowColor;
                            if (layer.useGlowTint)
                                gCol *= inst.GlowTint;
                            gCol.a *= op * glowAmt;

                            Vector3 glowScale = new Vector3(baseScale.x * el.glowScale, 1f, baseScale.z * el.glowScale);
                            bucketAdd.Add(new DrawCall
                            {
                                Mat = glowMat,
                                Mesh = quad,
                                Matrix = Matrix4x4.TRS(pos + new Vector3(0f, 0.0002f, 0f), q, glowScale),
                                Color = gCol
                            });
                        }
                    }
                }
            }

            // Step & draw particles using TMVfx_SoftHalo
            if (inst.Particles.Count > 0)
            {
                Material sparkMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_SoftHalo", TM_VfxBlendMode.Add);
                Mesh sparkQuad = sparkMat != null ? TM_VfxTextureCache.RentQuadMesh(new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f)) : null;

                for (int p = inst.Particles.Count - 1; p >= 0; p--)
                {
                    TM_VfxParticle pt = inst.Particles[p];
                    pt.Age += dt;
                    if (pt.Age >= pt.MaxLife)
                    {
                        inst.Particles.RemoveAt(p);
                        continue;
                    }
                    float damp = Mathf.Clamp01(1f - pt.Drag * dt);
                    pt.Vel *= damp;
                    pt.Pos += pt.Vel * dt;
                    inst.Particles[p] = pt;

                    if (sparkMat != null && sparkQuad != null)
                    {
                        float k = pt.Age / pt.MaxLife;
                        Color c = TM_VfxTrack.EvaluateThreeStopColor(pt.Start, pt.Mid, pt.End, k);
                        c.a *= (1f - k) * Mathf.Clamp01(intensity) * 0.72f;
                        float sz = pt.Size * (1f - 0.45f * k);
                        bucketAdd.Add(new DrawCall
                        {
                            Mat = sparkMat,
                            Mesh = sparkQuad,
                            Matrix = Matrix4x4.TRS(
                                new Vector3(pt.Pos.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.004f, pt.Pos.z),
                                Quaternion.identity,
                                new Vector3(sz, 1f, sz)),
                            Color = c
                        });
                    }
                }
            }
        }

        private static void StepEmitter(TM_VfxInstance inst, int layerIdx, TM_VfxLayerDef layer, float dt)
        {
            TM_VfxEmitterDef em = layer.emitter;
            if (em == null || layerIdx >= inst.EmitterAccum.Length) return;

            float rate = em.rate * (1f + 0.15f * inst.Rank);
            inst.EmitterAccum[layerIdx] += rate * dt;
            while (inst.EmitterAccum[layerIdx] >= 1f)
            {
                inst.EmitterAccum[layerIdx] -= 1f;
                if (inst.Particles.Count >= MaxParticlesPerInstance) break;

                float ang = inst.NextRand01() * Mathf.PI * 2f;
                float rad = inst.NextRand01() * em.spreadRadius * inst.ScaleMultiplier;
                float spd = inst.NextRange(em.speedMin, em.speedMax);

                Color cMid = layer.usePrimaryTint ? Color.Lerp(em.ParsedMid, inst.PrimaryTint, 0.75f) : em.ParsedMid;
                Color cEnd = layer.useGlowTint ? Color.Lerp(em.ParsedEnd, inst.GlowTint, 0.80f) : em.ParsedEnd;

                inst.Particles.Add(new TM_VfxParticle
                {
                    Pos = inst.Position + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad),
                    Vel = new Vector3(Mathf.Cos(ang) * spd, 0f, Mathf.Sin(ang) * spd),
                    Age = 0f,
                    MaxLife = Mathf.Max(0.08f, inst.NextRange(em.lifeMin, em.lifeMax)),
                    Size = inst.NextRange(em.sizeMin, em.sizeMax) * Mathf.Sqrt(inst.ScaleMultiplier),
                    Drag = em.drag,
                    Start = em.ParsedStart,
                    Mid = cMid,
                    End = cEnd
                });
            }
        }

        private static void FlushBucket(List<DrawCall> calls)
        {
            if (calls.Count == 0) return;
            var block = TM_VfxTextureCache.SharedPropBlock;
            int colorId = TM_VfxTextureCache.ColorPropId;
            for (int i = 0; i < calls.Count; i++)
            {
                DrawCall c = calls[i];
                if (c.Mat == null || c.Mesh == null || c.Color.a <= 0.002f) continue;
                block.SetColor(colorId, c.Color);
                Graphics.DrawMesh(c.Mesh, c.Matrix, c.Mat, 0, null, 0, block);
            }
        }
    }
}
