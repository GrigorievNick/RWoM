using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using UnityEngine.Rendering;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// 3D Planet Globe overlay layer rendering Leyline currents, Confluence nodes, barometric Aether Fronts,
    /// and animated spherical streamlines when World Mana Flow overlay is enabled.
    /// </summary>
    public sealed class WorldLayer_AetherCurrents : WorldDrawLayer
    {
        private const int ChunkSize = 2500;
        private const int GlobeStreamCount = 320;
        private const int StreamTrailNodes = 6;

        private static readonly float[] GlobeNodeWidthProfile =
        {
            0.24f,
            0.50f,
            0.74f,
            0.92f,
            1.15f, // Sleek directional lance head
            0.14f  // Leading tip
        };

        private struct GlobeParticle
        {
            public Vector3 Dir0, Dir1, Dir2, Dir3, Dir4, Dir5;
            public float Age;
            public float MaxAge;
            public bool Active;
        }

        private static readonly List<Vector3> TmpTileVerts = new List<Vector3>(8);
        private readonly List<int[]> chunkTileIds = new List<int[]>();
        private readonly List<Color32[]> chunkColors = new List<Color32[]>();
        private bool staticBuilt;
        private int lastUploadedVersion = -1;
        private int lastUploadedForecastHours = -1;
        private bool lastUploadedColorblind;

        private GlobeParticle[] globeParticles;
        private Mesh globeStreamMesh;
        private Material globeStreamMat;
        private Material globeTileMat;
        private bool globePrewarmed;
        private float lastStreamRealtime = -1f;
        private uint rng = 0x51A7F30Du;
        private int viewportCursor;

        private readonly List<Vector3> sVerts = new List<Vector3>(GlobeStreamCount * StreamTrailNodes * 2);
        private readonly List<Vector4> sUvs4 = new List<Vector4>(GlobeStreamCount * StreamTrailNodes * 2);
        private readonly List<Color32> sCols = new List<Color32>(GlobeStreamCount * StreamTrailNodes * 2);
        private readonly Vector3[] globeDirsBuf = new Vector3[StreamTrailNodes];
        private int globeBuiltStreamCount;
        private float globeAccum;
        private const float GlobeStepDt = 1f / 20f;
        private bool globeHasBuiltMesh;
        private Vector3[] sVertArr;
        private Vector4[] sUvArr;
        private Color32[] sColArr;
        private int[] sTriArr;

        public override bool Visible =>
            base.Visible
            && MapComponent_AetherFlow.ShowWorldManaOverlay
            && !WorldRendererUtility.WorldBackgroundNow
            && WorldRendererUtility.CurrentWorldRenderMode == WorldRenderMode.Planet
            && (ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow);

        public override IEnumerable Regenerate()
        {
            foreach (object item in base.Regenerate())
                yield return item;

            staticBuilt = false;
            lastUploadedVersion = -1;
            chunkTileIds.Clear();
            chunkColors.Clear();
        }

        public override void Render()
        {
            if (!Visible || planetLayer == null || planetLayer.TilesCount <= 0
                || WorldRendererUtility.CurrentWorldRenderMode != WorldRenderMode.Planet)
                return;

            if (ShouldRegenerate)
                RegenerateNow();

            var comp = WorldComponent_AetherCurrents.Current;
            if (comp == null) return;

            EnsureTileGeometry();
            int leadHours = WorldComponent_AetherCurrents.HasAstrolabeForecast(out _)
                ? WorldComponent_AetherCurrents.ForecastLeadHours
                : 0;
            bool cbNow = TMAetherImpurityRegistry.UseColorblindPalette;

            if (lastUploadedVersion != comp.PresentationVersion
                || lastUploadedForecastHours != leadHours
                || lastUploadedColorblind != cbNow)
            {
                lastUploadedVersion = comp.PresentationVersion;
                lastUploadedForecastHours = leadHours;
                lastUploadedColorblind = cbNow;
                UploadGlobeColors(comp, leadHours * 2500);
            }

            base.Render();
            DrawGlobeStreamlines(comp, leadHours * 2500);
        }

        private void EnsureTileGeometry()
        {
            if (staticBuilt) return;
            for (int i = 0; i < subMeshes.Count; i++)
                subMeshes[i]?.Clear(MeshParts.All);
            subMeshes.Clear();
            chunkTileIds.Clear();
            chunkColors.Clear();

            if (globeTileMat == null)
            {
                globeTileMat = new Material(WorldMaterials.VertexColorTransparent)
                {
                    name = "TM_WorldAetherTileMat",
                    color = Color.white,
                    renderQueue = 3524
                };
            }

            int total = planetLayer.TilesCount;
            float radius = planetLayer.Radius * 1.0035f;

            for (int start = 0; start < total; start += ChunkSize)
            {
                int end = Mathf.Min(total, start + ChunkSize);
                Mesh chunkMesh = new Mesh { name = "TM_WorldAetherChunk_" + subMeshes.Count };
                chunkMesh.MarkDynamic();
                LayerSubMesh sm = new LayerSubMesh(chunkMesh, globeTileMat);
                subMeshes.Add(sm);
                List<int> vertTileMap = new List<int>((end - start) * 6);

                for (int tid = start; tid < end; tid++)
                {
                    PlanetTile pt = planetLayer.PlanetTileForID(tid);
                    TmpTileVerts.Clear();
                    planetLayer.GetTileVertices(pt, TmpTileVerts);
                    if (TmpTileVerts.Count < 3) continue;

                    int vStart = sm.verts.Count;
                    for (int i = 0; i < TmpTileVerts.Count; i++)
                    {
                        sm.verts.Add(TmpTileVerts[i].normalized * radius);
                        sm.colors.Add(new Color32(0, 0, 0, 0));
                        vertTileMap.Add(tid);
                    }
                    for (int i = 1; i < TmpTileVerts.Count - 1; i++)
                    {
                        sm.tris.Add(vStart + i + 1);
                        sm.tris.Add(vStart + i);
                        sm.tris.Add(vStart);
                    }
                }

                if (sm.verts.Count > 65000) sm.mesh.indexFormat = IndexFormat.UInt32;
                if (sm.verts.Count > 0) sm.FinalizeMesh(MeshParts.All);
                chunkTileIds.Add(vertTileMap.ToArray());
                chunkColors.Add(new Color32[vertTileMap.Count]);
            }

            staticBuilt = true;
        }

        private void UploadGlobeColors(WorldComponent_AetherCurrents comp, int ticksAhead)
        {
            int total = planetLayer.TilesCount;
            Color32[] perTile = new Color32[total];
            WorldGrid grid = Find.WorldGrid;
            bool isOrbit = WorldComponent_AetherCurrents.IsOrbitLayer(planetLayer);

            for (int tid = 0; tid < total; tid++)
            {
                PlanetTile pt = planetLayer.PlanetTileForID(tid);
                Vector3 dir = grid.GetTileCenter(pt).normalized;
                WorldAetherSample s = comp.SampleDirection(dir, ticksAhead);
                if (isOrbit)
                    s = WorldComponent_AetherCurrents.ApplyOrbitAttenuation(s);

                Color c;
                float alpha;
                if (s.DominantFront == AetherFrontKind.Storm)
                {
                    Color stormTint = TMAetherImpurityRegistry.GetEffectiveOverlayColor(TMAetherImpurityRegistry.SlotWildSurge);
                    c = Color.Lerp(AetherOverlayDrawer.EvaluateDensityColor(s.EffectiveDensity), stormTint, 0.58f);
                    alpha = 0.62f;
                }
                else if (s.DominantFront == AetherFrontKind.ImpurityPlume && s.DominantImpuritySlot >= 0)
                {
                    Color ic = TMAetherImpurityRegistry.GetEffectiveOverlayColor(s.DominantImpuritySlot);
                    c = Color.Lerp(AetherOverlayDrawer.EvaluateDensityColor(s.EffectiveDensity), ic, Mathf.Clamp01(s.DominantImpurityStrength * 0.88f));
                    alpha = 0.56f;
                }
                else
                {
                    c = AetherOverlayDrawer.EvaluateDensityColor(s.EffectiveDensity);
                    float contrast = Mathf.Max(
                        Mathf.Clamp01(s.BaseLeylineStrength / 1.25f),
                        Mathf.Clamp01(Mathf.Abs(s.EffectiveDensity - 0.95f) * 1.15f));
                    alpha = Mathf.Lerp(0.26f, 0.56f, contrast);
                }

                if (isOrbit)
                    alpha *= 0.62f;

                perTile[tid] = new Color(c.r, c.g, c.b, alpha);
            }

            int subCount = Mathf.Min(subMeshes.Count, chunkTileIds.Count);
            for (int ch = 0; ch < subCount; ch++)
            {
                int[] mapIds = chunkTileIds[ch];
                Color32[] cols = chunkColors[ch];
                for (int v = 0; v < mapIds.Length; v++)
                    cols[v] = perTile[mapIds[v]];
                subMeshes[ch].mesh.colors32 = cols;
            }
        }

        private static Vector3 FollowSphericalSpacing(Vector3 leader, Vector3 follower, float maxAngleRad)
        {
            float dot = Mathf.Clamp(Vector3.Dot(leader, follower), -1f, 1f);
            float ang = Mathf.Acos(dot);
            if (ang <= maxAngleRad || ang < 1e-5f)
                return follower;
            return Vector3.Slerp(leader, follower, maxAngleRad / ang).normalized;
        }

        private bool IsOnGeneratedLayer(Vector3 unitDir, float extraDeg = 0f)
        {
            if (planetLayer == null || planetLayer.ViewAngle >= 179.5f || planetLayer.ViewCenter.sqrMagnitude < 0.25f)
                return true;
            return Vector3.Angle(planetLayer.ViewCenter.normalized, unitDir) <= (planetLayer.ViewAngle + extraDeg);
        }

        private float ComputeLayerBorderFade(Vector3 unitDir)
        {
            if (planetLayer == null || planetLayer.ViewAngle >= 179.5f || planetLayer.ViewCenter.sqrMagnitude < 0.25f)
                return 1f;
            float ang = Vector3.Angle(planetLayer.ViewCenter.normalized, unitDir);
            return Mathf.Clamp01((planetLayer.ViewAngle + 0.35f - ang) / 2.2f);
        }

        private bool TrySampleVisibleGlobeDirection(Camera cam, Vector3 sphereOrigin, float sphereRadius, Vector3 camDir, out Vector3 dir)
        {
            const int cols = 10;
            const int rows = 8;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                int bucket = (viewportCursor++) % (cols * rows);
                float u = ((bucket % cols) + NextFloat()) / cols;
                float v = ((bucket / cols) + NextFloat()) / rows;
                Ray ray = cam.ViewportPointToRay(new Vector3(Mathf.Lerp(0.02f, 0.98f, u), Mathf.Lerp(0.04f, 0.96f, v), 0f));
                Vector3 oc = ray.origin - sphereOrigin;
                float b = Vector3.Dot(oc, ray.direction);
                float c = Vector3.Dot(oc, oc) - sphereRadius * sphereRadius;
                float disc = b * b - c;
                if (disc >= 0f)
                {
                    float t = -b - Mathf.Sqrt(disc);
                    if (t > 0f)
                    {
                        Vector3 hit = ray.origin + ray.direction * t;
                        Vector3 hitDir = (hit - sphereOrigin).normalized;
                        if (IsOnGeneratedLayer(hitDir, extraDeg: -0.45f))
                        {
                            dir = hitDir;
                            return true;
                        }
                    }
                }
            }

            // Fallback: pick directly from generated tiles on this PlanetLayer that face the camera!
            int totalTiles = planetLayer != null ? planetLayer.TilesCount : 0;
            WorldGrid grid = Find.WorldGrid;
            if (totalTiles > 0 && grid != null)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    int tid = Mathf.Clamp((int)(NextFloat() * totalTiles), 0, totalTiles - 1);
                    Vector3 tileDir = grid.GetTileCenter(planetLayer.PlanetTileForID(tid));
                    if (tileDir.sqrMagnitude < 1e-4f) continue;
                    tileDir.Normalize();
                    if (Vector3.Dot(tileDir, camDir) > 0.06f)
                    {
                        dir = tileDir;
                        return true;
                    }
                }
            }
            else if (planetLayer == null || planetLayer.ViewAngle >= 179.5f)
            {
                Vector3 rnd = RandomUnitVector();
                dir = Vector3.Dot(rnd, camDir) < 0f ? -rnd : rnd;
                return true;
            }

            dir = Vector3.back;
            return false;
        }

        private void DrawGlobeStreamlines(WorldComponent_AetherCurrents comp, int ticksAhead)
        {
            Camera cam = Find.WorldCamera;
            if (cam == null) return;

            globeParticles ??= new GlobeParticle[GlobeStreamCount];
            if (globeStreamMesh == null)
            {
                globeStreamMesh = new Mesh { name = "TM_WorldAetherStreamMesh" };
                globeStreamMesh.MarkDynamic();
            }
            Texture2D activeRibbon = AetherStreamlineRenderer.GetOrBuildRibbonTexture();
            if (globeStreamMat == null)
            {
                Shader sh = ShaderDatabase.Transparent != null
                    ? ShaderDatabase.Transparent
                    : ShaderDatabase.MoteGlow;
                globeStreamMat = new Material(sh)
                {
                    mainTexture = activeRibbon,
                    color = new Color(1f, 1f, 1f, 0.86f),
                    renderQueue = 3900
                };
            }
            else if (globeStreamMat.mainTexture != activeRibbon)
            {
                globeStreamMat.mainTexture = activeRibbon;
            }

            float now = Time.realtimeSinceStartup;
            float dt = lastStreamRealtime < 0f ? 0.033f : Mathf.Clamp(now - lastStreamRealtime, 0f, 0.08f);
            lastStreamRealtime = now;

            Vector3 origin = planetLayer.Origin;
            float surfR = planetLayer.Radius;
            bool isOrbit = WorldComponent_AetherCurrents.IsOrbitLayer(planetLayer);
            Vector3 camOffset = cam.transform.position - origin;
            Vector3 camDir = camOffset.sqrMagnitude > 1e-4f ? camOffset.normalized : Vector3.back;
            float camAlt = Mathf.Max(40f, camOffset.magnitude - surfR);
            float zoomScale = Mathf.Clamp(camAlt / 360f, 0.28f, 1.55f);

            float r = surfR * 1.007f;
            float baseHalfW = surfR * 0.0022f * Mathf.Pow(zoomScale, 0.75f) * (isOrbit ? 0.78f : 1f);
            float nodeAngleRad = 0.015f * Mathf.Pow(zoomScale, 0.80f);
            float angularSpeedScale = 0.22f * Mathf.Pow(zoomScale, 0.65f) * (isOrbit ? WorldComponent_AetherCurrents.OrbitWindMultiplier : 1f);

            int subSteps = 0;
            if (!globePrewarmed)
            {
                globePrewarmed = true;
                subSteps = 14;
                dt = 0.04f;
                globeAccum = 0f;
                globeHasBuiltMesh = false;
            }
            else
            {
                globeAccum = Mathf.Min(0.15f, globeAccum + dt);
                while (globeAccum >= GlobeStepDt)
                {
                    globeAccum -= GlobeStepDt;
                    subSteps++;
                }
                dt = GlobeStepDt;
            }

            if (subSteps == 0 && globeHasBuiltMesh)
            {
                if (globeBuiltStreamCount > 0)
                {
                    if (Visuals.TM_WaylithShaderEngine.UseGpuShaders)
                    {
                        Material gpuGlobeMat = Visuals.TM_WaylithShaderEngine.GetAetherStreamMaterial(AetherStreamlineRenderer.GetOrBuildRibbonTexture(), worldLayer: true);
                        if (gpuGlobeMat != null)
                        {
                            var block = Visuals.TM_WaylithShaderEngine.SharedBlock;
                            block.Clear();
                            block.SetVector(Visuals.TM_WaylithShaderEngine.PropStreamParams,
                                new Vector4(now, Visuals.TM_WaylithShaderEngine.TierShaderValue, 0.92f, 0f));
                            Graphics.DrawMesh(globeStreamMesh, Matrix4x4.identity, gpuGlobeMat, WorldCameraManager.WorldLayer, cam, 0, block);
                            return;
                        }
                    }
                    Graphics.DrawMesh(globeStreamMesh, Matrix4x4.identity, globeStreamMat, WorldCameraManager.WorldLayer, cam);
                }
                return;
            }

            for (int step = 0; step < subSteps; step++)
            {
                for (int i = 0; i < GlobeStreamCount; i++)
                {
                    ref GlobeParticle p = ref globeParticles[i];
                    bool outOfView = false;
                    if (p.Active)
                    {
                        if (Vector3.Dot(p.Dir0, camDir) < 0.05f || !IsOnGeneratedLayer(p.Dir0, extraDeg: 0.35f))
                        {
                            outOfView = true;
                        }
                        else
                        {
                            Vector3 vp = cam.WorldToViewportPoint(origin + p.Dir0 * r);
                            if (vp.z <= 0f || vp.x < -0.10f || vp.x > 1.10f || vp.y < -0.10f || vp.y > 1.10f)
                                outOfView = true;
                        }
                    }

                    if (!p.Active || p.Age >= p.MaxAge || outOfView)
                    {
                        bool wasActive = p.Active;
                        if (!TrySampleVisibleGlobeDirection(cam, origin, surfR, camDir, out Vector3 startDir))
                        {
                            p.Active = false;
                            continue;
                        }
                        WorldAetherSample initS = comp.SampleDirection(startDir, ticksAhead);
                        Vector3 tang = Vector3.ProjectOnPlane(initS.SphereTangent3D, startDir);
                        Vector3 backStep = tang.sqrMagnitude > 1e-6f
                            ? tang.normalized * nodeAngleRad
                            : Vector3.Cross(startDir, Vector3.up).normalized * nodeAngleRad;

                        p.Dir0 = startDir;
                        p.Dir1 = (startDir - backStep).normalized;
                        p.Dir2 = (startDir - backStep * 2f).normalized;
                        p.Dir3 = (startDir - backStep * 3f).normalized;
                        p.Dir4 = (startDir - backStep * 4f).normalized;
                        p.Dir5 = (startDir - backStep * 5f).normalized;
                        p.MaxAge = 2.4f + NextFloat() * 2.0f;
                        p.Age = !wasActive ? NextFloat() * (p.MaxAge * 0.85f) : 0.02f;
                        p.Active = true;
                    }

                    WorldAetherSample sample = comp.SampleDirection(p.Dir0, ticksAhead);
                    Vector3 tangVel = Vector3.ProjectOnPlane(sample.SphereTangent3D, p.Dir0);
                    if (dt > 0.001f && tangVel.sqrMagnitude > 1e-6f)
                    {
                        Vector3 nextDir = (p.Dir0 + tangVel * (dt * angularSpeedScale)).normalized;
                        p.Dir0 = nextDir;
                        p.Dir1 = FollowSphericalSpacing(p.Dir0, p.Dir1, nodeAngleRad);
                        p.Dir2 = FollowSphericalSpacing(p.Dir1, p.Dir2, nodeAngleRad);
                        p.Dir3 = FollowSphericalSpacing(p.Dir2, p.Dir3, nodeAngleRad);
                        p.Dir4 = FollowSphericalSpacing(p.Dir3, p.Dir4, nodeAngleRad);
                        p.Dir5 = FollowSphericalSpacing(p.Dir4, p.Dir5, nodeAngleRad);
                        p.Age += dt;
                    }
                    else
                    {
                        p.Age += dt * 1.6f;
                    }
                }
            }

            sVerts.Clear();
            sUvs4.Clear();
            sCols.Clear();

            Vector3[] dirs = globeDirsBuf;
            for (int i = 0; i < GlobeStreamCount; i++)
            {
                ref readonly GlobeParticle p = ref globeParticles[i];
                if (!p.Active || Vector3.Dot(p.Dir0, camDir) < 0.05f || !IsOnGeneratedLayer(p.Dir0, extraDeg: 0.35f)) continue;
                if ((p.Dir0 - p.Dir5).sqrMagnitude < 1e-6f) continue;

                float lifeFade = Mathf.Sin(Mathf.Clamp01(p.Age / p.MaxAge) * Mathf.PI);
                float fade = lifeFade * ComputeLayerBorderFade(p.Dir0) * (isOrbit ? 0.74f : 1f);
                if (fade < 0.08f) continue;

                WorldAetherSample sample = comp.SampleDirection(p.Dir0, ticksAhead);
                if (isOrbit)
                    sample = WorldComponent_AetherCurrents.ApplyOrbitAttenuation(sample);
                int band;
                if (sample.DominantFront == AetherFrontKind.Storm)
                    band = AetherStreamlineRenderer.BandWildMagenta;
                else if (sample.DominantImpuritySlot >= 0 && sample.DominantImpurityStrength >= 0.10f)
                    band = AetherStreamlineRenderer.MapImpuritySlotToBand(sample.DominantImpuritySlot);
                else if (sample.EffectiveDensity >= 1.48f)
                    band = AetherStreamlineRenderer.BandSurgeSolarGold;
                else if (sample.EffectiveDensity >= 1.16f)
                    band = AetherStreamlineRenderer.BandLeylineViolet;
                else if (sample.EffectiveDensity < 0.50f)
                    band = AetherStreamlineRenderer.BandVacuumIndigo;
                else if (sample.EffectiveDensity < 0.82f)
                    band = AetherStreamlineRenderer.BandLowSapphire;
                else
                    band = AetherStreamlineRenderer.BandPureCyan;

                AetherStreamlineRenderer.GetBandVRange(band, out float v0Uv, out float v1Uv);
                float hwBase = baseHalfW * Mathf.Lerp(0.55f, 1.08f, fade);

                dirs[0] = p.Dir5;
                dirs[1] = p.Dir4;
                dirs[2] = p.Dir3;
                dirs[3] = p.Dir2;
                dirs[4] = p.Dir1;
                dirs[5] = p.Dir0;

                int baseV = sVerts.Count;
                for (int n = 0; n < StreamTrailNodes; n++)
                {
                    Vector3 d = dirs[n];
                    Vector3 tang = n == 0 ? (dirs[1] - dirs[0]) : (n == StreamTrailNodes - 1 ? (dirs[n] - dirs[n - 1]) : (dirs[n + 1] - dirs[n - 1]));
                    Vector3 side = Vector3.Cross(d, tang);
                    if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(d, Vector3.up);
                    float hw = hwBase * GlobeNodeWidthProfile[n];
                    side = side.normalized * hw;

                    Vector3 centerPos = origin + d * r;
                    float u = n / (float)(StreamTrailNodes - 1);
                    byte phaseB = (byte)((i * 41) & 255);
                    byte fadeB = (byte)Mathf.Clamp(Mathf.RoundToInt(lifeFade * ComputeLayerBorderFade(d) * 255f), 0, 255);
                    sVerts.Add(centerPos - side);
                    sVerts.Add(centerPos + side);
                    sUvs4.Add(new Vector4(u, v0Uv, 0f, 0f));
                    sUvs4.Add(new Vector4(u, v1Uv, 0f, 0f));
                    sCols.Add(new Color32(255, 0, phaseB, fadeB));
                    sCols.Add(new Color32(255, 255, phaseB, fadeB));
                }
            }

            int activeVerts = sVerts.Count;
            globeHasBuiltMesh = true;
            if (activeVerts == 0)
            {
                globeBuiltStreamCount = 0;
                return;
            }

            int vertsPerStream = StreamTrailNodes * 2;
            int activeStreams = activeVerts / vertsPerStream;
            int targetStreams = globeBuiltStreamCount;
            if (activeStreams > targetStreams || targetStreams > activeStreams + 96)
                targetStreams = ((activeStreams + 63) & ~63);

            int targetVerts = targetStreams * vertsPerStream;
            bool triDirty = targetStreams != globeBuiltStreamCount;
            if (targetVerts > activeVerts)
            {
                int pad = targetVerts - activeVerts;
                for (int k = 0; k < pad; k++)
                {
                    sVerts.Add(default);
                    sUvs4.Add(default);
                    sCols.Add(default);
                }
            }

            if (sVertArr == null || sVertArr.Length != targetVerts)
            {
                sVertArr = new Vector3[targetVerts];
                sUvArr = new Vector4[targetVerts];
                sColArr = new Color32[targetVerts];
            }
            sVerts.CopyTo(0, sVertArr, 0, targetVerts);
            sUvs4.CopyTo(0, sUvArr, 0, targetVerts);
            sCols.CopyTo(0, sColArr, 0, targetVerts);

            globeStreamMesh.SetVertices(sVertArr);
            globeStreamMesh.SetUVs(0, sUvArr);
            globeStreamMesh.SetColors(sColArr);

            if (triDirty)
            {
                globeBuiltStreamCount = targetStreams;
                int triCount = targetStreams * (StreamTrailNodes - 1) * 12;
                if (sTriArr == null || sTriArr.Length != triCount)
                {
                    sTriArr = new int[triCount];
                    int tIdx = 0;
                    for (int s = 0; s < targetStreams; s++)
                    {
                        int baseV = s * vertsPerStream;
                        for (int n = 0; n < StreamTrailNodes - 1; n++)
                        {
                            int v0 = baseV + n * 2;
                            sTriArr[tIdx++] = v0;
                            sTriArr[tIdx++] = v0 + 2;
                            sTriArr[tIdx++] = v0 + 1;
                            sTriArr[tIdx++] = v0 + 1;
                            sTriArr[tIdx++] = v0 + 2;
                            sTriArr[tIdx++] = v0 + 3;

                            sTriArr[tIdx++] = v0 + 1;
                            sTriArr[tIdx++] = v0 + 2;
                            sTriArr[tIdx++] = v0;
                            sTriArr[tIdx++] = v0 + 3;
                            sTriArr[tIdx++] = v0 + 2;
                            sTriArr[tIdx++] = v0 + 1;
                        }
                    }
                }
                globeStreamMesh.SetTriangles(sTriArr, 0, calculateBounds: true);
            }

            if (Visuals.TM_WaylithShaderEngine.UseGpuShaders)
            {
                Material gpuGlobeMat = Visuals.TM_WaylithShaderEngine.GetAetherStreamMaterial(AetherStreamlineRenderer.GetOrBuildRibbonTexture(), worldLayer: true);
                if (gpuGlobeMat != null)
                {
                    var block = Visuals.TM_WaylithShaderEngine.SharedBlock;
                    block.Clear();
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropStreamParams,
                        new Vector4(now, Visuals.TM_WaylithShaderEngine.TierShaderValue, 0.92f, 0f));
                    Graphics.DrawMesh(globeStreamMesh, Matrix4x4.identity, gpuGlobeMat, WorldCameraManager.WorldLayer, cam, 0, block);
                    return;
                }
            }

            Graphics.DrawMesh(globeStreamMesh, Matrix4x4.identity, globeStreamMat, WorldCameraManager.WorldLayer, cam);
        }

        private Vector3 RandomUnitVector()
        {
            float z = NextFloat() * 2f - 1f;
            float a = NextFloat() * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }

        private float NextFloat()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return (rng & 0x00FFFFFFu) / (float)0x01000000u;
        }
    }

    [StaticConstructorOnStartup]
    public static class AetherOverlayUI
    {
        private static Texture2D overlayIconTex;
        private static Texture2D iconFrontStorm;
        private static Texture2D iconFrontSurge;
        private static Texture2D iconFrontDrain;
        private static Texture2D iconFrontPlume;

        public static Texture2D GetFrontMarkerIcon(AetherFrontKind kind)
        {
            return kind switch
            {
                AetherFrontKind.Storm => iconFrontStorm ??= BuildProceduralFrontIcon(AetherFrontKind.Storm),
                AetherFrontKind.Surge => iconFrontSurge ??= BuildProceduralFrontIcon(AetherFrontKind.Surge),
                AetherFrontKind.Drain => iconFrontDrain ??= BuildProceduralFrontIcon(AetherFrontKind.Drain),
                _ => iconFrontPlume ??= BuildProceduralFrontIcon(AetherFrontKind.ImpurityPlume)
            };
        }

        private static Texture2D BuildProceduralFrontIcon(AetherFrontKind kind)
        {
            const int sz = 28;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false)
            {
                name = "TM_AetherFrontIcon_" + kind,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float py = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float pxN = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(pxN * pxN + py * py);
                    float ang = Mathf.Atan2(py, pxN);
                    float a = 0f;

                    if (kind == AetherFrontKind.Storm)
                    {
                        // 3-arm cyclone vortex spiral + eye ring
                        if (r > 0.16f && r < 0.92f)
                        {
                            float spiral = Mathf.Sin(ang * 3f - r * 7.2f);
                            float arm = Mathf.Clamp01((spiral - 0.20f) / 0.55f) * Mathf.Clamp01((0.94f - r) / 0.22f);
                            float eye = Mathf.Clamp01(1f - Mathf.Abs(r - 0.24f) / 0.09f);
                            a = Mathf.Max(arm, eye);
                        }
                    }
                    else if (kind == AetherFrontKind.Surge)
                    {
                        // 4-point sharp radiant diamond star crest (+)
                        float star = Mathf.Pow(Mathf.Abs(pxN), 0.62f) + Mathf.Pow(Mathf.Abs(py), 0.62f);
                        a = Mathf.Clamp01((0.92f - star) / 0.16f);
                    }
                    else if (kind == AetherFrontKind.Drain)
                    {
                        // Downward hollow chevron (V) inside dashed outer ring
                        float ring = Mathf.Abs(r - 0.80f) < 0.085f && Mathf.Sin(ang * 6f) > -0.15f ? 0.85f : 0f;
                        // py < 0 is bottom in Texture2D (y=0 at bottom in GUI.DrawTexture)
                        float vLine = Mathf.Abs(py - (-0.42f + Mathf.Abs(pxN) * 1.15f));
                        float chev = (Mathf.Abs(pxN) <= 0.56f && vLine < 0.14f) ? Mathf.Clamp01(1f - vLine / 0.14f) : 0f;
                        a = Mathf.Max(ring, chev);
                    }
                    else
                    {
                        // Hazard rotated diamond border + warning exclamation core (!)
                        float manhattan = Mathf.Abs(pxN) + Mathf.Abs(py);
                        float border = (manhattan <= 0.94f && manhattan >= 0.68f) ? 1f : 0f;
                        float bar = (Mathf.Abs(pxN) < 0.11f && py > -0.05f && py < 0.44f) ? 1f : 0f;
                        float dot = (Mathf.Abs(pxN) < 0.12f && Mathf.Abs(py + 0.30f) < 0.12f) ? 1f : 0f;
                        a = Mathf.Max(border, Mathf.Max(bar, dot));
                    }

                    px[y * sz + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        public static string FormatImpurityNatureTag(int slot)
        {
            string key = slot switch
            {
                TMAetherImpurityRegistry.SlotAnimaGrace => "TM_AetherNature_Beneficial",
                TMAetherImpurityRegistry.SlotWildSurge => "TM_AetherNature_Volatile",
                _ => "TM_AetherNature_Harmful"
            };
            string fallback = slot switch
            {
                TMAetherImpurityRegistry.SlotAnimaGrace => "Beneficial",
                TMAetherImpurityRegistry.SlotWildSurge => "Volatile",
                _ => "Harmful · Filterable"
            };
            return LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.TranslateSimple()
                : fallback;
        }

        private static void DrawColorblindQuickPill(Rect pillRect, Map localMap = null)
        {
            if (ModOptions.Settings.Instance == null) return;
            bool active = ModOptions.Settings.Instance.aetherColorblindPalette;
            Color bg = active ? new Color(0.24f, 0.44f, 0.68f, 0.95f) : new Color(0.13f, 0.17f, 0.22f, 0.88f);
            Color brd = active ? new Color(1.00f, 0.92f, 0.46f, 0.95f) : new Color(0.38f, 0.48f, 0.58f, 0.80f);
            Widgets.DrawBoxSolidWithOutline(pillRect, bg, brd);

            GameFont pf = Text.Font;
            TextAnchor pa = Text.Anchor;
            Color pc = GUI.color;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = active ? new Color(1.00f, 0.97f, 0.72f) : new Color(0.78f, 0.84f, 0.92f);
            string lbl = LanguageDatabase.activeLanguage != null && "TM_AetherBtn_CB".CanTranslate()
                ? "TM_AetherBtn_CB".TranslateSimple()
                : "CB";
            Widgets.Label(pillRect, lbl);
            GUI.color = pc;
            Text.Font = pf;
            Text.Anchor = pa;

            string tip = LanguageDatabase.activeLanguage != null && "TM_AetherColorblindPaletteDesc".CanTranslate()
                ? "TM_AetherColorblindPaletteDesc".Translate().Resolve()
                : "Toggle Colorblind-Safe Aether Palette (Cividis / Okabe-Ito high-contrast colors & dashed miasma patterns).";
            TooltipHandler.TipRegion(pillRect, tip);

            if (Widgets.ButtonInvisible(pillRect))
            {
                ModOptions.Settings.Instance.aetherColorblindPalette = !active;
                ModOptions.Controller.Instance?.WriteSettings();
                if (localMap != null)
                    MapComponent_AetherFlow.For(localMap)?.MarkFullTopologyDirty();
                if (PlanetLayer.Selected != null)
                    Find.World?.renderer?.SetDirty<WorldLayer_AetherCurrents>(PlanetLayer.Selected);
            }
        }

        public static Texture2D OverlayIcon
        {
            get
            {
                if (overlayIconTex != null) return overlayIconTex;
                overlayIconTex = ContentFinder<Texture2D>.Get("UI/tm_overlay_manaflow", reportFailure: false);
                if (overlayIconTex == null)
                    overlayIconTex = BuildProceduralOverlayIcon();
                return overlayIconTex;
            }
        }

        private static Texture2D BuildProceduralOverlayIcon()
        {
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false)
            {
                name = "TM_ProceduralManaFlowIcon",
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[sz * sz];
            Color badgeDark = new Color(0.08f, 0.13f, 0.22f, 0.98f);
            Color outerHalo = new Color(0.03f, 0.05f, 0.09f, 0.98f);
            Color goldRim = new Color(0.96f, 0.86f, 0.56f, 1.00f);

            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz;
                    float dx = Mathf.Max(0f, Mathf.Abs(nx - 0.5f) - 0.24f);
                    float dy = Mathf.Max(0f, Mathf.Abs(ny - 0.5f) - 0.24f);
                    float rDist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (rDist > 0.24f)
                    {
                        px[y * sz + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color bg = rDist > 0.20f ? outerHalo : (rDist > 0.155f ? goldRim : badgeDark);
                    float a = 0f;
                    for (int wave = -1; wave <= 1; wave++)
                    {
                        float cy = 0.5f + wave * 0.21f + Mathf.Sin(nx * Mathf.PI * 2f + wave * 0.8f) * 0.065f;
                        float d = Mathf.Abs(ny - cy);
                        if (d < 0.065f && nx > 0.17f && nx < 0.83f)
                            a = Mathf.Max(a, 1f - d / 0.065f);
                    }
                    Color streamCol = Color.Lerp(new Color(0.32f, 0.94f, 1.00f), new Color(0.92f, 0.68f, 1.00f), 1f - ny);
                    streamCol = Color.Lerp(streamCol, Color.white, a * 0.55f);
                    px[y * sz + x] = Color.Lerp(bg, streamCol, Mathf.Clamp01(a * 1.15f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private static bool defaultHotkeysChecked;

        public static void EnsureDefaultAetherHotkeysInitialized()
        {
            if (defaultHotkeysChecked) return;
            var settings = ModOptions.Settings.Instance;
            var prefs = KeyPrefs.KeyPrefsData;
            if (settings == null || prefs?.keyPrefs == null) return;

            defaultHotkeysChecked = true;
            if (settings.migratedAetherOverlayDefaultHotkeys) return;

            bool changed = false;
            changed |= TryAssignDefaultHotkeyIfUnbound(prefs, "TM_Key_ToggleAetherOverlay", KeyCode.F7);
            changed |= TryAssignDefaultHotkeyIfUnbound(prefs, "TM_Key_CycleAetherSubMode", KeyCode.F8);

            settings.migratedAetherOverlayDefaultHotkeys = true;
            if (changed)
            {
                try { KeyPrefs.Save(); } catch { }
            }
            try { settings.Write(); } catch { }
        }

        private static bool TryAssignDefaultHotkeyIfUnbound(KeyPrefsData prefs, string defName, KeyCode desiredKey)
        {
            KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(defName);
            if (kb == null) return false;
            if (!prefs.keyPrefs.ContainsKey(kb))
                prefs.keyPrefs[kb] = new KeyBindingData(kb.defaultKeyCodeA, kb.defaultKeyCodeB);

            KeyCode curA = prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.A);
            KeyCode curB = prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.B);
            if (curA != KeyCode.None || curB != KeyCode.None) return false;

            foreach (var kv in prefs.keyPrefs)
            {
                if (kv.Key == null || kv.Key == kb || kv.Value == null) continue;
                if (kv.Value.keyBindingA == desiredKey || kv.Value.keyBindingB == desiredKey)
                    return false;
            }

            prefs.SetBinding(kb, KeyPrefs.BindingSlot.A, desiredKey);
            return true;
        }

        public static string AppendHotkeyHint(string baseTooltip, string keyDefName)
        {
            KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(keyDefName);
            if (kb == null || kb.MainKey == KeyCode.None) return baseTooltip;
            return $"{baseTooltip} [{kb.MainKey.ToStringReadable()}]";
        }

        public static void CycleLocalOverlaySubMode(Map map)
        {
            if (map == null) return;
            var comp = MapComponent_AetherFlow.For(map);
            if (comp != null && !comp.IsOverlayEffectivelyVisible)
            {
                MapComponent_AetherFlow.ToggleLocalOverlayOrPlacementPreview(map);
                return;
            }

            MapComponent_AetherFlow.OverlaySubMode = MapComponent_AetherFlow.OverlaySubMode switch
            {
                AetherOverlaySubMode.FlowAndDensity => AetherOverlaySubMode.Impurities,
                AetherOverlaySubMode.Impurities => AetherOverlaySubMode.PermeabilityAndDucts,
                _ => AetherOverlaySubMode.FlowAndDensity
            };
        }

        public static string FormatCompassDirection(float vx, float vz)
        {
            float spd = Mathf.Sqrt(vx * vx + vz * vz);
            if (spd < 0.008f) return "TM_AetherDir_Calm".TranslateSimple();
            float ang = Mathf.Atan2(vz, vx) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            int oct = Mathf.RoundToInt(ang / 45f) % 8;
            return oct switch
            {
                0 => "TM_AetherDir_E".TranslateSimple(),
                1 => "TM_AetherDir_NE".TranslateSimple(),
                2 => "TM_AetherDir_N".TranslateSimple(),
                3 => "TM_AetherDir_NW".TranslateSimple(),
                4 => "TM_AetherDir_W".TranslateSimple(),
                5 => "TM_AetherDir_SW".TranslateSimple(),
                6 => "TM_AetherDir_S".TranslateSimple(),
                _ => "TM_AetherDir_SE".TranslateSimple()
            };
        }

        public static void DrawLocalMapOverlayHUD(Map map)
        {
            if (map == null) return;
            if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.enableAetherFlow) return;
            var comp = MapComponent_AetherFlow.For(map);
            if (comp == null) return;

            bool isPlacing = comp.IsPlacementPreviewRequestedNow;
            bool isVisible = comp.IsOverlayEffectivelyVisible;
            if (!isVisible && !isPlacing) return;

            if (!isVisible && isPlacing)
            {
                // Compact 1-button pill while building with Aether Flow muted so player can turn it back on anytime
                const float pillW = 196f;
                const float pillH = 28f;
                Rect pill = new Rect(UI.screenWidth - pillW - 14f, 112f, pillW, pillH);
                Widgets.DrawBoxSolidWithOutline(pill, new Color(0.08f, 0.12f, 0.16f, 0.90f), new Color(0.40f, 0.76f, 0.94f, 0.85f));
                GameFont pf = Text.Font;
                TextAnchor pa = Text.Anchor;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.86f, 0.96f, 1.00f);
                Widgets.Label(pill, "TM_AetherBuild_ShowFlow".TranslateSimple());
                GUI.color = Color.white;
                Text.Font = pf;
                Text.Anchor = pa;
                if (Widgets.ButtonInvisible(pill))
                {
                    MapComponent_AetherFlow.PlacementOverlayMuted = false;
                }
                return;
            }

            // 1. Compact Sub-Mode Selector & Color Legend Card (top-right, clear of colonist bar & alerts)
            DrawLocalLegendAndSubModeCard(map, comp, isPlacing);

            // 2. Vanilla Beauty/Temperature-style Floating Cell Readout beside mouse cursor!
            if (Find.WindowStack != null && !Find.WindowStack.MouseObscuredNow)
            {
                IntVec3 cell = UI.MouseCell();
                if (cell.InBounds(map) && !cell.Fogged(map))
                {
                    DrawHoveredCellReadout(cell, comp.SampleCell(cell));
                }
            }
        }

        private static void DrawLocalLegendAndSubModeCard(Map map, MapComponent_AetherFlow comp, bool isPlacing)
        {
            const float w = 328f;
            const float h = 98f;
            Rect card = new Rect(UI.screenWidth - w - 14f, 112f, w, h);

            Widgets.DrawWindowBackground(card);
            Rect inner = card.ContractedBy(8f);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            PlanetTile hudTile = Compatibility.TrueLevelsCompat.ResolveColonyGroundTile(map, out _);
            WorldAetherSample ws = WorldComponent_AetherCurrents.Current != null && hudTile.Valid
                ? WorldComponent_AetherCurrents.Current.SampleTile(hudTile, 0)
                : new WorldAetherSample { EffectiveDensity = 1f, BaseLeylineStrength = 0.65f };

            string tileTag = ws.IsConfluence
                ? "TM_AetherTile_Confluence".TranslateSimple()
                : (ws.IsDeadZone ? "TM_AetherTile_DeadZone".TranslateSimple() : "TM_AetherTile_Standard".TranslateSimple());

            float rightBtnsW = isPlacing ? 114f : 38f;
            float headerW = inner.width - rightBtnsW - 4f;
            GUI.color = new Color(0.82f, 0.92f, 1.00f);
            Widgets.Label(new Rect(inner.x, inner.y, headerW, 18f),
                "TM_AetherOverlay_Header".Translate(tileTag, Mathf.RoundToInt(ws.EffectiveDensity * 100f)));
            GUI.color = Color.white;

            Rect cbRect = new Rect(inner.xMax - 36f, inner.y - 1f, 36f, 19f);
            DrawColorblindQuickPill(cbRect, map);

            if (isPlacing)
            {
                Rect hideBtn = new Rect(cbRect.x - 76f, inner.y - 1f, 72f, 19f);
                Widgets.DrawBoxSolidWithOutline(hideBtn, new Color(0.16f, 0.22f, 0.28f, 0.92f), new Color(0.48f, 0.80f, 0.95f, 0.85f));
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(0.90f, 0.98f, 1.00f);
                Widgets.Label(hideBtn, "TM_AetherBuild_HideFlow".TranslateSimple());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.MiddleLeft;
                if (Widgets.ButtonInvisible(hideBtn))
                {
                    MapComponent_AetherFlow.ToggleLocalOverlayOrPlacementPreview(map);
                }
            }

            // 3 Sub-mode pills: [Flow & Density] [Impurities] [Ducts & Shielding]
            float btnW = (inner.width - 8f) / 3f;
            float btnY = inner.y + 22f;
            DrawSubModeButton(new Rect(inner.x, btnY, btnW, 24f), AetherOverlaySubMode.FlowAndDensity, "TM_AetherSubMode_Flow".TranslateSimple());
            DrawSubModeButton(new Rect(inner.x + btnW + 4f, btnY, btnW, 24f), AetherOverlaySubMode.Impurities, "TM_AetherSubMode_Impurities".TranslateSimple());
            DrawSubModeButton(new Rect(inner.x + (btnW + 4f) * 2f, btnY, btnW, 24f), AetherOverlaySubMode.PermeabilityAndDucts, "TM_AetherSubMode_Ducts".TranslateSimple());

            // 5-stop color legend bar
            float barY = btnY + 30f;
            const int stops = 24;
            float segW = inner.width / stops;
            for (int i = 0; i < stops; i++)
            {
                float rho = (i / (float)(stops - 1)) * 2.35f;
                Color c = AetherOverlayDrawer.EvaluateDensityColor(rho);
                Widgets.DrawBoxSolid(new Rect(inner.x + i * segW, barY, segW + 1f, 9f), c);
            }

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.80f, 0.84f, 0.90f);
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(inner.x, barY + 11f, 100f, 18f), "TM_AetherLegend_Vacuum".TranslateSimple());
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(inner.x + inner.width * 0.5f - 55f, barY + 11f, 110f, 18f), "TM_AetherLegend_Normal".TranslateSimple());
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(inner.xMax - 110f, barY + 11f, 110f, 18f), "TM_AetherLegend_Surge".TranslateSimple());

            GUI.color = Color.white;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }

        private static void DrawSubModeButton(Rect r, AetherOverlaySubMode mode, string label)
        {
            bool active = MapComponent_AetherFlow.OverlaySubMode == mode;
            Color prev = GUI.color;
            if (active)
                Widgets.DrawBoxSolidWithOutline(r, new Color(0.20f, 0.44f, 0.56f, 0.92f), new Color(0.55f, 0.90f, 1.00f));
            else
                Widgets.DrawBoxSolidWithOutline(r, new Color(0.12f, 0.15f, 0.20f, 0.85f), new Color(0.32f, 0.38f, 0.46f));

            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = active ? new Color(0.95f, 1.00f, 1.00f) : new Color(0.75f, 0.80f, 0.86f);
            Widgets.Label(r, label);
            GUI.color = prev;

            if (Widgets.ButtonInvisible(r))
            {
                MapComponent_AetherFlow.OverlaySubMode = mode;
            }
        }

        private static void DrawHoveredCellReadout(IntVec3 cell, LocalAetherCellSample s)
        {
            Vector2 mouse = Event.current.mousePosition;
            int pct = Mathf.RoundToInt(s.Density * 100f);
            float stepsPerSec = 60f / MapComponent_AetherFlow.FluidStepIntervalTicks;
            float cellsPerSec = s.Speed * stepsPerSec;
            string dir = FormatCompassDirection(s.VelocityX, s.VelocityZ);

            string line1;
            if (s.Permeability <= 0.001f && !s.HasDuct)
                line1 = "TM_AetherCursor_SealedBarrier".TranslateSimple();
            else if (pct <= 8)
                line1 = "TM_AetherCursor_Vacuum".Translate(pct);
            else
                line1 = "TM_AetherCursor_DensityFlow".Translate(pct, cellsPerSec.ToString("F2"), dir);

            string line2 = null;
            int domSlot = s.DominantImpurity(out float impStr);
            if (domSlot >= 0 && impStr >= 0.03f)
            {
                string impName = TMAetherImpurityRegistry.GetSlot(domSlot)?.LabelCap ?? "Miasma";
                line2 = "TM_AetherCursor_Impurity".Translate(impName, Mathf.RoundToInt(impStr * 100f))
                    + " [" + FormatImpurityNatureTag(domSlot) + "]";
            }
            else if (s.HasDuct)
            {
                line2 = "TM_AetherCursor_DuctActive".TranslateSimple();
            }
            else if (s.FilterGrateLevel >= 2)
            {
                line2 = "TM_AetherCursor_FilterWall".TranslateSimple();
            }
            else if (s.HasFilterGrate)
            {
                line2 = "TM_AetherCursor_FilterGrate".TranslateSimple();
            }

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;

            float w1 = Text.CalcSize(line1).x;
            float w2 = line2 != null ? Text.CalcSize(line2).x : 0f;
            float boxW = Mathf.Max(w1, w2) + 18f;
            float boxH = line2 != null ? 40f : 24f;

            float bx = Mathf.Min(mouse.x + 18f, UI.screenWidth - boxW - 8f);
            float by = Mathf.Max(8f, mouse.y - boxH - 8f);
            Rect box = new Rect(bx, by, boxW, boxH);

            Widgets.DrawBoxSolidWithOutline(box, new Color(0.07f, 0.10f, 0.14f, 0.90f), new Color(0.42f, 0.78f, 0.92f, 0.75f));
            GUI.color = Color.Lerp(AetherOverlayDrawer.EvaluateDensityColor(s.Density), Color.white, 0.45f);
            Widgets.Label(new Rect(box.x + 8f, box.y + 3f, box.width - 14f, 18f), line1);

            if (line2 != null)
            {
                GUI.color = domSlot >= 0
                    ? TMAetherImpurityRegistry.GetEffectiveStreamlineColor(domSlot)
                    : new Color(0.96f, 0.82f, 0.38f);
                Widgets.Label(new Rect(box.x + 8f, box.y + 20f, box.width - 14f, 18f), line2);
            }

            GUI.color = Color.white;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }

        private static void DrawWorldFrontMarkersOnGUI(WorldComponent_AetherCurrents wc, Rect hudCardRect, int leadTicks)
        {
            Camera cam = Find.WorldCamera;
            PlanetLayer layer = PlanetLayer.Selected;
            if (cam == null || layer == null || wc?.ActiveFronts == null) return;

            Vector3 origin = layer.Origin;
            float surfR = layer.Radius;
            Vector3 camOffset = cam.transform.position - origin;
            Vector3 camDir = camOffset.sqrMagnitude > 1e-4f ? camOffset.normalized : Vector3.back;
            int now = (Verse.Current.Game?.tickManager?.TicksGame ?? 0) + leadTicks;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;

            IReadOnlyList<AetherFrontSystem> fronts = wc.ActiveFronts;
            for (int i = 0; i < fronts.Count; i++)
            {
                AetherFrontSystem f = fronts[i];
                if (f == null || f.Kind == AetherFrontKind.None) continue;
                if (f.ExpiryTick > 0 && now >= f.ExpiryTick) continue;

                Vector3 fDir = f.DirectionAtOffsetTicks(leadTicks);
                // Front-hemisphere & playable-continent visibility gate (never draw floating badges in the ungenerated dark void!)
                if (Vector3.Dot(fDir, camDir) < 0.20f) continue;
                if (!wc.IsDirectionInPlayableWorld(fDir, marginDeg: 0.5f)) continue;
                if (layer.ViewAngle < 179.5f && layer.ViewCenter.sqrMagnitude > 0.25f
                    && Vector3.Angle(layer.ViewCenter.normalized, fDir) > (layer.ViewAngle + 0.5f))
                    continue;

                Vector3 vp = cam.WorldToViewportPoint(origin + fDir * (surfR * 1.008f));
                if (vp.z <= 0f || vp.x < 0.03f || vp.x > 0.97f || vp.y < 0.06f || vp.y > 0.95f)
                    continue;

                Vector2 guiPt = new Vector2(vp.x * UI.screenWidth, (1f - vp.y) * UI.screenHeight);

                string badgeText;
                Color accent;
                switch (f.Kind)
                {
                    case AetherFrontKind.Storm:
                        badgeText = LanguageDatabase.activeLanguage != null && "TM_AetherBadge_Storm".CanTranslate()
                            ? "TM_AetherBadge_Storm".TranslateSimple()
                            : "Cyclone";
                        accent = TMAetherImpurityRegistry.GetEffectiveStreamlineColor(TMAetherImpurityRegistry.SlotWildSurge);
                        break;
                    case AetherFrontKind.Surge:
                        badgeText = LanguageDatabase.activeLanguage != null && "TM_AetherBadge_Surge".CanTranslate()
                            ? "TM_AetherBadge_Surge".TranslateSimple()
                            : "Surge";
                        accent = Color.Lerp(AetherOverlayDrawer.EvaluateDensityColor(1.90f), Color.white, 0.25f);
                        break;
                    case AetherFrontKind.Drain:
                        badgeText = LanguageDatabase.activeLanguage != null && "TM_AetherBadge_Drain".CanTranslate()
                            ? "TM_AetherBadge_Drain".TranslateSimple()
                            : "Drain";
                        accent = Color.Lerp(AetherOverlayDrawer.EvaluateDensityColor(0.25f), new Color(0.62f, 0.80f, 1.00f), 0.45f);
                        break;
                    default:
                        string impLbl = f.ImpuritySlot >= 0
                            ? (TMAetherImpurityRegistry.GetSlot(f.ImpuritySlot)?.LabelCap ?? "Miasma")
                            : "Miasma";
                        badgeText = impLbl;
                        accent = TMAetherImpurityRegistry.GetEffectiveStreamlineColor(Mathf.Max(0, f.ImpuritySlot));
                        break;
                }

                float textW = Text.CalcSize(badgeText).x;
                float pillW = 22f + textW + 8f;
                const float pillH = 20f;
                Rect pill = new Rect(guiPt.x - pillW * 0.5f, guiPt.y - pillH * 0.5f, pillW, pillH);

                // Do not overlap the top-right HUD card or bottom menu bar
                if (pill.Overlaps(hudCardRect.ExpandedBy(6f)) || pill.yMax > UI.screenHeight - 42f)
                    continue;

                Widgets.DrawBoxSolidWithOutline(
                    pill,
                    new Color(0.05f, 0.08f, 0.12f, 0.86f),
                    new Color(accent.r, accent.g, accent.b, 0.92f));

                Texture2D icon = GetFrontMarkerIcon(f.Kind);
                if (icon != null)
                {
                    GUI.color = accent;
                    GUI.DrawTexture(new Rect(pill.x + 3f, pill.y + 2f, 16f, 16f), icon);
                }

                GUI.color = Color.Lerp(accent, Color.white, 0.35f);
                Widgets.Label(new Rect(pill.x + 21f, pill.y + 1f, textW + 4f, pillH - 2f), badgeText);

                if (Mouse.IsOver(pill))
                {
                    float daysLeft = f.ExpiryTick > now ? (f.ExpiryTick - now) / 60000f : 0.2f;
                    string durStr = daysLeft >= 1.0f
                        ? (daysLeft.ToString("F1") + "d")
                        : (Mathf.Max(1, Mathf.RoundToInt(daysLeft * 24f)) + "h");
                    string fullFront = f.Kind switch
                    {
                        AetherFrontKind.Surge => "TM_AetherFront_Surge".TranslateSimple(),
                        AetherFrontKind.Drain => "TM_AetherFront_Drain".TranslateSimple(),
                        AetherFrontKind.Storm => "TM_AetherFront_Storm".TranslateSimple(),
                        _ => "TM_AetherFront_Plume".TranslateSimple()
                    };
                    string tip = LanguageDatabase.activeLanguage != null && "TM_AetherWorld_MarkerTooltip".CanTranslate()
                        ? "TM_AetherWorld_MarkerTooltip".Translate(fullFront, durStr).Resolve()
                        : $"{fullFront} — Temporary moving weather front (drifts along leylines, dissipates in ~{durStr}).";
                    if (f.ImpuritySlot >= 0 && f.ImpurityStrength > 0.05f)
                    {
                        string impName = TMAetherImpurityRegistry.GetSlot(f.ImpuritySlot)?.LabelCap ?? "Miasma";
                        tip += "\n" + "TM_AetherCursor_Impurity".Translate(impName, Mathf.RoundToInt(f.ImpurityStrength * 100f))
                            + " [" + FormatImpurityNatureTag(f.ImpuritySlot) + "]";
                    }
                    TooltipHandler.TipRegion(pill, tip);
                }
            }

            GUI.color = prevColor;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }

        public static void DrawWorldGlobeOverlayHUD()
        {
            if (!MapComponent_AetherFlow.ShowWorldManaOverlay
                || WorldRendererUtility.CurrentWorldRenderMode != WorldRenderMode.Planet)
                return;
            var wc = WorldComponent_AetherCurrents.Current;
            if (wc == null) return;

            bool hasForecast = WorldComponent_AetherCurrents.HasAstrolabeForecast(out Building provider);
            if (!hasForecast)
                WorldComponent_AetherCurrents.ForecastLeadHours = 0;

            int leadTicks = WorldComponent_AetherCurrents.ForecastLeadHours * 2500;
            float cardW = 392f;
            float cardH = hasForecast ? 190f : 150f;
            Rect card = new Rect(UI.screenWidth - cardW - 14f, 24f, cardW, cardH);

            // Draw crisp geometric front markers on the 3D globe behind the HUD card!
            DrawWorldFrontMarkersOnGUI(wc, card, leadTicks);

            Widgets.DrawWindowBackground(card);
            Rect inner = card.ContractedBy(10f);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Text.Font = GameFont.Small;
            GUI.color = new Color(0.75f, 0.92f, 1.00f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width - 42f, 22f), "TM_AetherWorld_Title".TranslateSimple());
            GUI.color = Color.white;

            DrawColorblindQuickPill(new Rect(inner.xMax - 38f, inner.y + 1f, 38f, 20f));

            Text.Font = GameFont.Tiny;
            GUI.color = Color.white;

            PlanetTile selTile = Find.WorldSelector?.SelectedTile ?? PlanetTile.Invalid;
            if (!selTile.Valid)
                selTile = GenWorld.MouseTile();

            if (selTile.Valid)
            {
                WorldAetherSample s = wc.SampleTile(selTile, leadTicks);
                string frontStr = s.DominantFront switch
                {
                    AetherFrontKind.Surge => "TM_AetherFront_Surge".TranslateSimple(),
                    AetherFrontKind.Drain => "TM_AetherFront_Drain".TranslateSimple(),
                    AetherFrontKind.Storm => "TM_AetherFront_Storm".TranslateSimple(),
                    AetherFrontKind.ImpurityPlume => "TM_AetherFront_Plume".TranslateSimple(),
                    _ => "TM_AetherFront_Calm".TranslateSimple()
                };
                if (s.DominantFront != AetherFrontKind.None)
                {
                    string movTag = LanguageDatabase.activeLanguage != null && "TM_AetherFront_MovingTag".CanTranslate()
                        ? "TM_AetherFront_MovingTag".TranslateSimple()
                        : "temporary";
                    frontStr = $"{frontStr} ({movTag})";
                }

                string dir = FormatCompassDirection(s.LocalWind2D.x, s.LocalWind2D.y);
                Widgets.Label(new Rect(inner.x, inner.y + 24f, inner.width, 19f),
                    "TM_AetherWorld_TileReadout".Translate(Mathf.RoundToInt(s.EffectiveDensity * 100f), dir, frontStr));

                // Line 2: Explicit Dissolved Essence & Safety Nature (no color guessing!)
                if (s.DominantImpuritySlot >= 0 && s.DominantImpurityStrength >= 0.05f)
                {
                    string impName = TMAetherImpurityRegistry.GetSlot(s.DominantImpuritySlot)?.LabelCap ?? "Miasma";
                    string nature = FormatImpurityNatureTag(s.DominantImpuritySlot);
                    int impPct = Mathf.RoundToInt(s.DominantImpurityStrength * 100f);
                    GUI.color = TMAetherImpurityRegistry.GetEffectiveStreamlineColor(s.DominantImpuritySlot);
                    string essLine = LanguageDatabase.activeLanguage != null && "TM_AetherWorld_EssenceReadout".CanTranslate()
                        ? "TM_AetherWorld_EssenceReadout".Translate(impName, impPct, nature).ToString()
                        : $"Essence: {impName} ({impPct}%) — {nature}";
                    Widgets.Label(new Rect(inner.x, inner.y + 42f, inner.width, 18f), essLine);
                }
                else
                {
                    GUI.color = new Color(0.72f, 0.90f, 0.98f);
                    string pureLine = LanguageDatabase.activeLanguage != null && "TM_AetherWorld_PureEssence".CanTranslate()
                        ? "TM_AetherWorld_PureEssence".TranslateSimple()
                        : "Essence: Pure Mana (Clean)";
                    Widgets.Label(new Rect(inner.x, inner.y + 42f, inner.width, 18f), pureLine);
                }

                // Line 3: Permanent Magical Geography (Leyline Confluence / Stream / Calm)
                string leyStr = s.IsConfluence
                    ? "TM_AetherTile_Confluence".TranslateSimple()
                    : (s.IsDeadZone ? "TM_AetherTile_DeadZone".TranslateSimple() : "TM_AetherTile_Standard".TranslateSimple());
                GUI.color = s.IsConfluence ? new Color(1.00f, 0.92f, 0.56f) : new Color(0.78f, 0.84f, 0.92f);
                Widgets.Label(new Rect(inner.x, inner.y + 60f, inner.width, 18f),
                    "TM_AetherWorld_LeylineStatus".Translate(leyStr, Mathf.RoundToInt(s.BaseLeylineStrength * 100f)));
            }
            else
            {
                GUI.color = new Color(0.78f, 0.84f, 0.92f);
                Widgets.Label(new Rect(inner.x, inner.y + 28f, inner.width, 42f), "TM_AetherWorld_HoverHint".TranslateSimple());
            }

            float legendY = inner.y + 84f;
            if (hasForecast)
            {
                GUI.color = new Color(0.95f, 0.84f, 0.48f);
                int hrs = WorldComponent_AetherCurrents.ForecastLeadHours;
                Widgets.Label(new Rect(inner.x, inner.y + 82f, inner.width, 18f),
                    "TM_AetherWorld_ForecastSlider".Translate(hrs, provider?.LabelCap ?? "Astrolabe"));
                float nextHrs = Widgets.HorizontalSlider(new Rect(inner.x, inner.y + 100f, inner.width, 20f), hrs, 0f, 72f, roundTo: 3f);
                int rounded = Mathf.RoundToInt(nextHrs);
                if (rounded != hrs)
                {
                    WorldComponent_AetherCurrents.ForecastLeadHours = rounded;
                    Find.World?.renderer?.SetDirty<WorldLayer_AetherCurrents>(PlanetLayer.Selected);
                }
                legendY = inner.y + 124f;
            }

            // 5-stop live density color legend bar on the World HUD card (updates instantaneously with Colorblind Mode!)
            const int stops = 24;
            float segW = inner.width / stops;
            for (int i = 0; i < stops; i++)
            {
                float rho = (i / (float)(stops - 1)) * 2.35f;
                Color c = AetherOverlayDrawer.EvaluateDensityColor(rho);
                Widgets.DrawBoxSolid(new Rect(inner.x + i * segW, legendY, segW + 1f, 8f), c);
            }
            GUI.color = new Color(0.80f, 0.84f, 0.90f);
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.Label(new Rect(inner.x, legendY + 10f, 115f, 18f), "TM_AetherLegend_Vacuum".TranslateSimple());
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(inner.x + inner.width * 0.5f - 60f, legendY + 10f, 120f, 18f), "TM_AetherLegend_Normal".TranslateSimple());
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(inner.xMax - 115f, legendY + 10f, 115f, 18f), "TM_AetherLegend_Surge".TranslateSimple());

            GUI.color = Color.white;
            Text.Font = prevFont;
            Text.Anchor = prevAnchor;
        }
    }

    // ==================== Non-Destructive Harmony Hooks ====================

    [HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
    public static class AetherOverlay_PlaySettings_Patch
    {
        public static void Postfix(WidgetRow row, bool worldView)
        {
            if (row == null) return;
            if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.enableAetherFlow)
                return;

            AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();

            if (worldView)
            {
                bool prev = MapComponent_AetherFlow.ShowWorldManaOverlay;
                row.ToggleableIcon(
                    ref MapComponent_AetherFlow.ShowWorldManaOverlay,
                    AetherOverlayUI.OverlayIcon,
                    AetherOverlayUI.AppendHotkeyHint("TM_ToggleWorldManaFlowTooltip".Translate(), "TM_Key_ToggleAetherOverlay"),
                    SoundDefOf.Mouseover_ButtonToggle);
                if (prev != MapComponent_AetherFlow.ShowWorldManaOverlay && PlanetLayer.Selected != null)
                {
                    Find.World?.renderer?.SetDirty<WorldLayer_AetherCurrents>(PlanetLayer.Selected);
                }
            }
            else
            {
                var comp = Find.CurrentMap != null ? MapComponent_AetherFlow.For(Find.CurrentMap) : null;
                bool activeNow = comp != null ? comp.IsOverlayEffectivelyVisible : MapComponent_AetherFlow.ShowManaFlowOverlay;
                bool next = activeNow;
                row.ToggleableIcon(
                    ref next,
                    AetherOverlayUI.OverlayIcon,
                    AetherOverlayUI.AppendHotkeyHint("TM_ToggleLocalManaFlowTooltip".Translate(), "TM_Key_ToggleAetherOverlay"),
                    SoundDefOf.Mouseover_ButtonToggle);
                if (next != activeNow)
                {
                    MapComponent_AetherFlow.ToggleLocalOverlayOrPlacementPreview(Find.CurrentMap);
                }
            }
        }
    }

    [HarmonyPatch(typeof(MapInterface), nameof(MapInterface.MapInterfaceOnGUI_BeforeMainTabs))]
    public static class AetherOverlay_MapInterfaceOnGUI_Patch
    {
        private static KeyBindingDef cachedToggleKey;
        private static KeyBindingDef cachedCycleKey;
        private static bool keysResolved;

        public static void Postfix()
        {
            if (!AetherFlowToggleUtility.IsEnabled)
            {
                MapComponent_AetherFlow.ShowManaFlowOverlay = false;
                return;
            }
            if (Find.CurrentMap == null || WorldRendererUtility.CurrentWorldRenderMode == WorldRenderMode.Planet) return;

            if (Find.Selector?.SingleSelectedThing is Pawn selectedPawn)
            {
                AmbientAetherInfluenceUtility.EnsureOnPawn(selectedPawn);
            }

            AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();

            if (!keysResolved)
            {
                cachedToggleKey = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_ToggleAetherOverlay");
                cachedCycleKey = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_CycleAetherSubMode");
                keysResolved = true;
            }

            if (cachedToggleKey != null && cachedToggleKey.MainKey != KeyCode.None && cachedToggleKey.KeyDownEvent)
            {
                MapComponent_AetherFlow.ToggleLocalOverlayOrPlacementPreview(Find.CurrentMap);
                Event.current?.Use();
            }

            if (cachedCycleKey != null && cachedCycleKey.MainKey != KeyCode.None && cachedCycleKey.KeyDownEvent)
            {
                AetherOverlayUI.CycleLocalOverlaySubMode(Find.CurrentMap);
                Event.current?.Use();
            }

            var comp = MapComponent_AetherFlow.For(Find.CurrentMap);
            if (comp != null && (comp.IsOverlayEffectivelyVisible || comp.IsPlacementPreviewRequestedNow))
            {
                AetherOverlayUI.DrawLocalMapOverlayHUD(Find.CurrentMap);
            }
        }
    }

    [HarmonyPatch(typeof(WorldInterface), nameof(WorldInterface.WorldInterfaceOnGUI))]
    public static class AetherOverlay_WorldInterfaceOnGUI_Patch
    {
        private static KeyBindingDef cachedWorldToggleKey;
        private static bool worldKeyResolved;

        public static void Postfix()
        {
            if (!AetherFlowToggleUtility.IsEnabled)
            {
                MapComponent_AetherFlow.ShowWorldManaOverlay = false;
                return;
            }
            if (WorldRendererUtility.CurrentWorldRenderMode != WorldRenderMode.Planet) return;

            AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();

            if (!worldKeyResolved)
            {
                cachedWorldToggleKey = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_ToggleAetherOverlay");
                worldKeyResolved = true;
            }
            if (cachedWorldToggleKey != null && cachedWorldToggleKey.MainKey != KeyCode.None && cachedWorldToggleKey.KeyDownEvent)
            {
                MapComponent_AetherFlow.ShowWorldManaOverlay = !MapComponent_AetherFlow.ShowWorldManaOverlay;
                if (PlanetLayer.Selected != null)
                {
                    Find.World?.renderer?.SetDirty<WorldLayer_AetherCurrents>(PlanetLayer.Selected);
                }
                Event.current?.Use();
            }

            if (MapComponent_AetherFlow.ShowWorldManaOverlay)
            {
                AetherOverlayUI.DrawWorldGlobeOverlayHUD();
            }
        }
    }

    [HarmonyPatch(typeof(Building), nameof(Building.SpawnSetup))]
    public static class AetherTopology_BuildingSpawn_Patch
    {
        public static void Postfix(Building __instance, Map map)
        {
            MapComponent_AetherFlow.For(map)?.RegisterThing(__instance);
        }
    }

    [HarmonyPatch(typeof(Building), nameof(Building.DeSpawn))]
    public static class AetherTopology_BuildingDeSpawn_Patch
    {
        public static void Prefix(Building __instance, out (Map map, CellRect rect) __state)
        {
            __state = (__instance?.Map, __instance != null ? __instance.OccupiedRect() : default);
        }

        public static void Postfix(Building __instance, (Map map, CellRect rect) __state)
        {
            if (__state.map != null)
                MapComponent_AetherFlow.For(__state.map)?.UnregisterThing(__instance, __state.rect);
        }
    }

    [HarmonyPatch(typeof(Building_Door), "DoorOpen")]
    public static class AetherTopology_DoorOpen_Patch
    {
        public static void Postfix(Building_Door __instance)
        {
            if (__instance?.Map != null)
                MapComponent_AetherFlow.For(__instance.Map)?.MarkRectDirty(__instance.OccupiedRect());
        }
    }

    [HarmonyPatch(typeof(Building_Door), "DoorTryClose")]
    public static class AetherTopology_DoorClose_Patch
    {
        public static void Postfix(Building_Door __instance, bool __result)
        {
            if (__result && __instance?.Map != null)
                MapComponent_AetherFlow.For(__instance.Map)?.MarkRectDirty(__instance.OccupiedRect());
        }
    }

    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.BroadcastCompSignal), new[] { typeof(string) })]
    public static class AetherTopology_DoorSignal_Patch
    {
        public static void Postfix(ThingWithComps __instance, string signal)
        {
            if (__instance is Building_Door && __instance.Map != null && !string.IsNullOrEmpty(signal))
            {
                if (signal == "PowerTurnedOn"
                    || signal == "PowerTurnedOff"
                    || signal == "FlickedOn"
                    || signal == "FlickedOff"
                    || signal == "Breakdown"
                    || signal == "Repaired")
                {
                    MapComponent_AetherFlow.For(__instance.Map)?.MarkRectDirty(__instance.OccupiedRect());
                }
            }
        }
    }

    [HarmonyPatch(typeof(RoofGrid), nameof(RoofGrid.SetRoof))]
    public static class AetherTopology_RoofGrid_Patch
    {
        private static readonly AccessTools.FieldRef<RoofGrid, Map> MapField =
            AccessTools.FieldRefAccess<RoofGrid, Map>("map");

        public static void Postfix(RoofGrid __instance, IntVec3 c)
        {
            Map m = __instance != null ? MapField(__instance) : null;
            if (m != null)
                MapComponent_AetherFlow.For(m)?.MarkCellDirty(c);
        }
    }
}
