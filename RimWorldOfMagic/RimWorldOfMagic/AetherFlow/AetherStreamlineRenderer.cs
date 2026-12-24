using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// Renders expressive, curved, directional mana streamlines on the Local Map
    /// (and provides the 10-band high-contrast color ribbon atlas for World Globe streamlines).
    /// Each segment of every streamline samples its local cell's density & dissolved impurity,
    /// so streams visibly change color when crossing Filtering Walls, entering Crucible exhaust rooms,
    /// climbing windward leyline crests, or dropping into leeward shadows.
    /// </summary>
    [StaticConstructorOnStartup]
    public sealed class AetherStreamlineRenderer
    {
        public const int BandCount = 10;
        public const int BandVacuumIndigo = 0;      // < 45% depleted / vacuum wake
        public const int BandLowSapphire = 1;       // 45%..80% calm trough
        public const int BandPureCyan = 2;          // 80%..118% normal pure mana
        public const int BandLeylineViolet = 3;     // 118%..158% concentrated leyline / windward crest
        public const int BandSurgeSolarGold = 4;    // > 158% pressurized sanctum / high confluence
        public const int BandNecroticEmerald = 5;   // Necrotic Miasma (toxic lime-emerald)
        public const int BandWildMagenta = 6;       // Wild Surge / Crucible exhaust / Mana storm (electric magenta)
        public const int BandAnimaTealGold = 7;     // Anima Grace (warm mint-gold)
        public const int BandVoidCrimson = 8;       // Void Haze (deep crimson-red)
        public const int BandDuctAmber = 9;         // Arcane Duct / Conduit flow (amber-copper)

        // Backwards-compatible alias for external callers
        public const int BandSurgeVioletGold = BandSurgeSolarGold;
        public const int BandDuctGold = BandDuctAmber;

        private const int MinParticles = 220;
        private const int MaxParticles = 520;
        private const int TrailNodes = 7; // 6 curved segments
        private const float StepDt = 1f / 20f;

        private static readonly float[] NodeWidthProfile =
        {
            0.24f, // Slender tail tip (n=0)
            0.48f, // Tail body (n=1)
            0.70f, // Mid-tail (n=2)
            0.88f, // Mid-body (n=3)
            0.98f, // Neck (n=4)
            1.18f, // Sleek lance head (n=5)
            0.14f  // Sharp leading point (n=6 = Head)
        };

        private struct StreamParticle
        {
            public Vector2 Head;
            public Vector2 P1, P2, P3, P4, P5, P6;
            public float NodeSpacing;
            public float Age;
            public float MaxAge;
            public bool Active;
        }

        private readonly int width;
        private readonly int height;
        private readonly StreamParticle[] particles;

        private Mesh ribbonMesh;
        private Material ribbonMat;
        private bool prewarmed;
        private static Texture2D sharedRibbonTexStandard;
        private static Texture2D sharedRibbonTexColorblind;

        private readonly List<Vector3> verts = new List<Vector3>(MaxParticles * (TrailNodes - 1) * 4);
        private readonly List<Vector4> uvs4 = new List<Vector4>(MaxParticles * (TrailNodes - 1) * 4);
        private readonly List<Color32> cols32 = new List<Color32>(MaxParticles * (TrailNodes - 1) * 4);
        private readonly Vector2[] ptsBuf = new Vector2[TrailNodes];
        private readonly Vector2[] normalsBuf = new Vector2[TrailNodes];

        private int builtTriQuadCount;
        private bool hasBuiltMesh;
        private AetherOverlaySubMode lastBuiltSubMode;
        private float lastBuiltCamSize = -1f;
        private int lastBuiltSolverStep = -1;
        private bool lastBuiltColorblind;
        private Vector3[] vertArrCache;
        private Vector4[] uvArrCache;
        private Color32[] colArrCache;
        private int[] triArrCache;

        private float lastRealtime = -1f;
        private float accum;
        private uint rngState = 0x9E3779B9u;
        private int spawnCursor;

        public AetherStreamlineRenderer(int width, int height)
        {
            this.width = width;
            this.height = height;
            particles = new StreamParticle[MaxParticles];
        }

        public static void GetBandVRange(int band, out float vMin, out float vMax)
        {
            int b = Mathf.Clamp(band, 0, BandCount - 1);
            float step = 1f / BandCount;
            float pad = step * 0.15f;
            vMin = b * step + pad;
            vMax = (b + 1) * step - pad;
        }

        /// <summary>
        /// Evaluates which visual color band a local mapmana stream segment should display.
        /// Purely deterministic and testable headlessly.
        /// </summary>
        public static int EvaluateLocalStreamBand(LocalAetherCellSample sample, AetherOverlaySubMode subMode)
        {
            int domImp = sample.DominantImpurity(out float impStr);

            if (subMode == AetherOverlaySubMode.Impurities)
            {
                if (domImp < 0 || impStr < 0.025f) return -1;
                return MapImpuritySlotToBand(domImp);
            }

            if (sample.HasDuct || sample.HasPipeConduit)
            {
                if (domImp >= 0 && impStr >= 0.07f)
                    return MapImpuritySlotToBand(domImp);
                return BandDuctAmber;
            }

            // Any meaningful dissolved impurity (>= 7.5%) colors the flowing mana stream directly!
            if (domImp >= 0 && impStr >= 0.075f)
            {
                return MapImpuritySlotToBand(domImp);
            }

            if (sample.Density >= 1.58f) return BandSurgeSolarGold;
            if (sample.Density >= 1.18f) return BandLeylineViolet;
            if (sample.Density < 0.45f) return BandVacuumIndigo;
            if (sample.Density < 0.80f) return BandLowSapphire;
            return BandPureCyan;
        }

        public static int MapImpuritySlotToBand(int slot)
        {
            return slot switch
            {
                TMAetherImpurityRegistry.SlotNecrotic => BandNecroticEmerald,
                TMAetherImpurityRegistry.SlotWildSurge => BandWildMagenta,
                TMAetherImpurityRegistry.SlotAnimaGrace => BandAnimaTealGold,
                _ => BandVoidCrimson
            };
        }

        public static Texture2D GetOrBuildRibbonTexture()
            => GetOrBuildRibbonTexture(TMAetherImpurityRegistry.UseColorblindPalette);

        public static Texture2D GetOrBuildRibbonTexture(bool colorblind)
        {
            ref Texture2D slotTex = ref (colorblind ? ref sharedRibbonTexColorblind : ref sharedRibbonTexStandard);
            if (slotTex != null) return slotTex;

            const int tw = 128;
            const int rowsPerBand = 16;
            const int th = BandCount * rowsPerBand; // 128x160 RGBA32

            Color[] bandBody = colorblind
                ? new[]
                {
                    new Color(0.10f, 0.24f, 0.62f), // 0: Vacuum Cobalt (<45%)
                    new Color(0.22f, 0.48f, 0.82f), // 1: Low Cerulean (45-80%)
                    new Color(0.46f, 0.74f, 0.94f), // 2: Pure Sky-Ice (80-118%)
                    new Color(0.88f, 0.82f, 0.44f), // 3: Leyline Sand-Gold (118-158%)
                    new Color(1.00f, 0.96f, 0.66f), // 4: Surge Ivory-Yellow (>158%)
                    new Color(0.94f, 0.44f, 0.02f), // 5: Necrotic Okabe-Ito Vermilion-Orange (dashed!)
                    new Color(0.70f, 0.42f, 0.98f), // 6: Wild Surge Periwinkle-Violet (pulsed!)
                    new Color(0.48f, 0.92f, 1.00f), // 7: Anima Grace Brilliant Ice-White Sky (smooth!)
                    new Color(0.18f, 0.15f, 0.30f), // 8: Void Haze Deep Obsidian-Slate with bright silver core (notched!)
                    new Color(0.98f, 0.86f, 0.28f), // 9: Duct / Pipe Bright Lemon-Gold
                }
                : new[]
                {
                    new Color(0.14f, 0.28f, 0.92f), // 0: Vacuum Indigo (<45%)
                    new Color(0.10f, 0.52f, 1.00f), // 1: Low Sapphire (45-80%)
                    new Color(0.04f, 0.86f, 1.00f), // 2: Pure Sky-Cyan (80-118%)
                    new Color(0.58f, 0.24f, 1.00f), // 3: Leyline Amethyst-Violet (118-158%)
                    new Color(1.00f, 0.72f, 0.06f), // 4: Surge Solar-Gold (>158%)
                    new Color(0.14f, 0.92f, 0.24f), // 5: Necrotic Toxic Emerald-Lime
                    new Color(0.98f, 0.12f, 0.84f), // 6: Wild Surge Electric Magenta
                    new Color(0.16f, 0.96f, 0.72f), // 7: Anima Grace Mint-Turquoise
                    new Color(0.94f, 0.10f, 0.22f), // 8: Void Haze Deep Crimson
                    new Color(1.00f, 0.50f, 0.08f), // 9: Duct / Pipe Amber-Copper
                };

            Color[] bandCore = colorblind
                ? new[]
                {
                    new Color(0.34f, 0.52f, 0.88f), // 0: Cobalt core
                    new Color(0.52f, 0.74f, 0.96f), // 1: Cerulean core
                    new Color(0.84f, 0.94f, 1.00f), // 2: Sky-Ice core
                    new Color(0.98f, 0.94f, 0.72f), // 3: Sand-Gold core
                    new Color(1.00f, 1.00f, 0.90f), // 4: Brilliant White-Yellow core
                    new Color(1.00f, 0.76f, 0.30f), // 5: Vermilion core
                    new Color(0.90f, 0.78f, 1.00f), // 6: Periwinkle core
                    new Color(0.96f, 1.00f, 1.00f), // 7: Pure Ice-White Anima core
                    new Color(0.90f, 0.92f, 1.00f), // 8: Crisp Silver-White Void core inside dark obsidian rim
                    new Color(1.00f, 0.96f, 0.68f), // 9: Lemon-Gold core
                }
                : new[]
                {
                    new Color(0.42f, 0.58f, 1.00f), // 0: Indigo core
                    new Color(0.44f, 0.78f, 1.00f), // 1: Sapphire core
                    new Color(0.58f, 0.98f, 1.00f), // 2: Cyan core
                    new Color(0.84f, 0.56f, 1.00f), // 3: Amethyst core
                    new Color(1.00f, 0.94f, 0.52f), // 4: Solar Gold core
                    new Color(0.66f, 1.00f, 0.42f), // 5: Necrotic acid-lime core
                    new Color(1.00f, 0.56f, 0.96f), // 6: Wild magenta core
                    new Color(1.00f, 0.92f, 0.46f), // 7: Anima warm golden core inside turquoise rim!
                    new Color(1.00f, 0.42f, 0.48f), // 8: Void scarlet core
                    new Color(1.00f, 0.84f, 0.36f), // 9: Amber core
                };

            slotTex = new Texture2D(tw, th, TextureFormat.RGBA32, mipChain: false)
            {
                name = colorblind ? "TM_ColorblindAetherStreamlineTex" : "TM_VividMultiColorAetherStreamlineTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[tw * th];
            for (int b = 0; b < BandCount; b++)
            {
                Color bodyCol = bandBody[b];
                Color coreCol = bandCore[b];
                Color rimCol = (colorblind && b == BandVoidCrimson)
                    ? new Color(0.06f, 0.05f, 0.10f)
                    : new Color(bodyCol.r * 0.24f, bodyCol.g * 0.24f, bodyCol.b * 0.28f);

                for (int ry = 0; ry < rowsPerBand; ry++)
                {
                    int y = b * rowsPerBand + ry;
                    float ny = Mathf.Abs((ry + 0.5f) / rowsPerBand * 2f - 1f); // 0 at center, 1 at edge
                    float crossFade = Mathf.Pow(Mathf.Clamp01(1f - ny), 0.78f);
                    float coreHot = Mathf.Pow(Mathf.Clamp01(1f - ny), 2.4f);

                    // Dark outer rim (ny > 0.62) makes colored streams pop crisply over bright overlay cells!
                    Color crossRgb = ny > 0.62f
                        ? Color.Lerp(bodyCol, rimCol, Mathf.InverseLerp(0.62f, 1.0f, ny))
                        : Color.Lerp(bodyCol, coreCol, coreHot * 0.78f);

                    for (int x = 0; x < tw; x++)
                    {
                        float u = (x + 0.5f) / tw;
                        float along = u < 0.86f
                            ? Mathf.Pow(u / 0.86f, 0.82f)
                            : Mathf.Clamp01((1f - u) / 0.14f);
                        float headAccent = u > 0.72f ? Mathf.Sin(Mathf.Clamp01((u - 0.72f) / 0.28f) * Mathf.PI) * 0.22f : 0f;

                        // In Colorblind Mode, bake distinct dash/dot patterns along U for hazardous/volatile miasma bands!
                        float dashMask = 1f;
                        if (colorblind && u < 0.82f)
                        {
                            if (b == BandNecroticEmerald)
                            {
                                // Bold 3-dash hazard segments
                                dashMask = Mathf.Repeat(u * 3.5f, 1f) < 0.26f ? 0.20f : 1.0f;
                            }
                            else if (b == BandWildMagenta)
                            {
                                // Rapid 5-bead electric pulse train
                                dashMask = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f));
                            }
                            else if (b == BandVoidCrimson)
                            {
                                // Alternating dark/bright double-notch hazard bars
                                float ph = Mathf.Repeat(u * 4.5f, 1f);
                                dashMask = (ph > 0.32f && ph < 0.58f) ? 0.16f : 1.0f;
                            }
                        }

                        float alpha = Mathf.Clamp01(crossFade * along * dashMask * 1.08f);
                        Color c = Color.Lerp(crossRgb, coreCol, headAccent);
                        px[y * tw + x] = new Color(c.r, c.g, c.b, alpha);
                    }
                }
            }

            slotTex.SetPixels32(px);
            slotTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return slotTex;
        }

        private void EnsureResources()
        {
            if (ribbonMesh == null)
            {
                ribbonMesh = new Mesh { name = "TM_AetherStreamlinesMesh" };
                ribbonMesh.MarkDynamic();
            }
            Texture2D activeTex = GetOrBuildRibbonTexture();
            if (ribbonMat == null)
            {
                Shader sh = ShaderDatabase.Transparent != null
                    ? ShaderDatabase.Transparent
                    : ShaderDatabase.MoteGlow;
                ribbonMat = new Material(sh)
                {
                    name = "TM_AetherStreamlineMat",
                    mainTexture = activeTex,
                    color = new Color(1f, 1f, 1f, 0.88f),
                    renderQueue = 3625
                };
            }
            else if (ribbonMat.mainTexture != activeTex)
            {
                ribbonMat.mainTexture = activeTex;
            }
        }

        public void Draw(MapComponent_AetherFlow comp, CellRect viewRect)
        {
            var solver = comp?.Solver;
            if (solver == null) return;

            EnsureResources();
            CellRect clamped = viewRect;
            clamped.minX = Mathf.Clamp(clamped.minX - 3, 0, width - 1);
            clamped.maxX = Mathf.Clamp(clamped.maxX + 3, 0, width - 1);
            clamped.minZ = Mathf.Clamp(clamped.minZ - 3, 0, height - 1);
            clamped.maxZ = Mathf.Clamp(clamped.maxZ + 3, 0, height - 1);
            if (clamped.Width <= 1 || clamped.Height <= 1) return;

            int area = clamped.Width * clamped.Height;
            int targetCount = Mathf.Clamp(area / 7, MinParticles, MaxParticles);

            if (!prewarmed)
            {
                prewarmed = true;
                for (int s = 0; s < 22; s++)
                    StepParticles(solver, clamped, targetCount, StepDt);
                hasBuiltMesh = false;
            }

            float now = Time.realtimeSinceStartup;
            if (lastRealtime < 0f)
            {
                lastRealtime = now;
                accum = StepDt;
            }
            else
            {
                accum = Mathf.Min(0.15f, accum + Mathf.Max(0f, now - lastRealtime));
                lastRealtime = now;
            }

            bool stepped = false;
            while (accum >= StepDt)
            {
                accum -= StepDt;
                StepParticles(solver, clamped, targetCount, StepDt);
                stepped = true;
            }

            float camSizeNow = Find.CameraDriver != null ? Find.CameraDriver.RootSize : 18f;
            AetherOverlaySubMode subNow = MapComponent_AetherFlow.OverlaySubMode;
            bool cbNow = TMAetherImpurityRegistry.UseColorblindPalette;
            bool needRebuild = !hasBuiltMesh
                || stepped
                || subNow != lastBuiltSubMode
                || cbNow != lastBuiltColorblind
                || solver.CompletedSteps != lastBuiltSolverStep
                || Mathf.Abs(camSizeNow - lastBuiltCamSize) > 0.25f;

            if (needRebuild)
            {
                BuildMesh(comp.map, solver, targetCount, camSizeNow, subNow);
                lastBuiltSubMode = subNow;
                lastBuiltCamSize = camSizeNow;
                lastBuiltSolverStep = solver.CompletedSteps;
                lastBuiltColorblind = cbNow;
                hasBuiltMesh = true;
            }

            DrawCachedMesh();
        }

        private static Vector2 FollowNodeAtArcSpacing(Vector2 leader, Vector2 follower, float spacing)
        {
            Vector2 diff = follower - leader;
            float sq = diff.sqrMagnitude;
            if (sq <= spacing * spacing || sq < 1e-8f)
                return follower;
            return leader + diff * (spacing / Mathf.Sqrt(sq));
        }

        private void StepParticles(ViscousAetherSolver solver, CellRect view, int count, float dt)
        {
            float[] vxArr = solver.ReadVelX;
            float[] vzArr = solver.ReadVelZ;
            float[] rhoArr = solver.ReadDensity;
            float[] permArr = solver.Permeability;
            byte[] ductArr = solver.DuctMask;

            const float visualSpeedScale = 16.5f;

            for (int i = 0; i < count; i++)
            {
                ref StreamParticle p = ref particles[i];
                if (!p.Active || p.Age >= p.MaxAge || !Contains2D(view, p.Head))
                {
                    RespawnParticle(ref p, view, vxArr, vzArr, rhoArr, permArr, ductArr, randomizeAge: !p.Active);
                    if (!p.Active) continue;
                }

                Vector2 vel = SampleEffectiveVelocity(p.Head, vxArr, vzArr, rhoArr);
                float spd = vel.magnitude;
                if (spd < 0.004f)
                {
                    p.Age += dt * 1.8f;
                    continue;
                }

                Vector2 next = p.Head + vel * (visualSpeedScale * dt);
                int cx = Mathf.Clamp((int)next.x, 0, width - 1);
                int cz = Mathf.Clamp((int)next.y, 0, height - 1);
                int idx = cz * width + cx;
                if ((permArr[idx] <= 0.14f && ductArr[idx] == 0) || rhoArr[idx] < 0.05f)
                {
                    p.Age = p.MaxAge;
                    continue;
                }

                float targetSpacing = Mathf.Clamp(0.42f + spd * 1.35f, 0.42f, 0.94f);
                p.NodeSpacing = Mathf.Lerp(p.NodeSpacing, targetSpacing, 0.25f);
                p.Head = next;
                p.P1 = FollowNodeAtArcSpacing(p.Head, p.P1, p.NodeSpacing);
                p.P2 = FollowNodeAtArcSpacing(p.P1, p.P2, p.NodeSpacing);
                p.P3 = FollowNodeAtArcSpacing(p.P2, p.P3, p.NodeSpacing);
                p.P4 = FollowNodeAtArcSpacing(p.P3, p.P4, p.NodeSpacing);
                p.P5 = FollowNodeAtArcSpacing(p.P4, p.P5, p.NodeSpacing);
                p.P6 = FollowNodeAtArcSpacing(p.P5, p.P6, p.NodeSpacing);
                p.Age += dt;
            }
        }

        private void RespawnParticle(
            ref StreamParticle p,
            CellRect view,
            float[] vxArr,
            float[] vzArr,
            float[] rhoArr,
            float[] permArr,
            byte[] ductArr,
            bool randomizeAge)
        {
            p.Active = false;
            const int gridCols = 8;
            const int gridRows = 6;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                int bucket = (spawnCursor++) % (gridCols * gridRows);
                int gx = bucket % gridCols;
                int gz = bucket / gridCols;
                float rx = view.minX + ((gx + NextFloat()) / gridCols) * view.Width;
                float rz = view.minZ + ((gz + NextFloat()) / gridRows) * view.Height;

                int ix = Mathf.Clamp((int)rx, 0, width - 1);
                int iz = Mathf.Clamp((int)rz, 0, height - 1);
                int idx = iz * width + ix;

                if (permArr[idx] <= 0.14f && ductArr[idx] == 0) continue;
                if (rhoArr[idx] < 0.07f) continue;

                Vector2 pos = new Vector2(rx, rz);
                Vector2 vel = SampleEffectiveVelocity(pos, vxArr, vzArr, rhoArr);
                float spd = vel.magnitude;
                if (spd < 0.004f) continue;

                float spacing = Mathf.Clamp(0.42f + spd * 1.35f, 0.42f, 0.94f);
                p.NodeSpacing = spacing;
                p.Head = pos;

                Vector2 cur = pos;
                Vector2 fallbackDir = vel / spd;
                p.P1 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);
                p.P2 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);
                p.P3 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);
                p.P4 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);
                p.P5 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);
                p.P6 = StepBackwardAlongField(ref cur, fallbackDir, spacing, vxArr, vzArr, rhoArr, permArr, ductArr);

                p.MaxAge = 2.2f + NextFloat() * 1.9f;
                p.Age = randomizeAge ? NextFloat() * (p.MaxAge * 0.85f) : 0.02f;
                p.Active = true;
                return;
            }
        }

        private Vector2 StepBackwardAlongField(
            ref Vector2 cur,
            Vector2 fallbackDir,
            float spacing,
            float[] vxArr,
            float[] vzArr,
            float[] rhoArr,
            float[] permArr,
            byte[] ductArr)
        {
            Vector2 v = SampleEffectiveVelocity(cur, vxArr, vzArr, rhoArr);
            Vector2 dir = v.sqrMagnitude > 1e-5f ? v.normalized : fallbackDir;
            Vector2 cand = cur - dir * spacing;
            int ix = Mathf.Clamp((int)cand.x, 0, width - 1);
            int iz = Mathf.Clamp((int)cand.y, 0, height - 1);
            int idx = iz * width + ix;
            if (permArr[idx] > 0.14f || ductArr[idx] != 0)
                cur = cand;
            else
                cur = Vector2.Lerp(cur, cand, 0.15f);
            return cur;
        }

        private Vector2 SampleEffectiveVelocity(Vector2 pos, float[] vxArr, float[] vzArr, float[] rhoArr)
        {
            Vector2 v = SampleBilinearVelocity(pos, vxArr, vzArr);
            if (v.sqrMagnitude >= 0.0012f)
                return v;

            int ix = Mathf.Clamp((int)pos.x, 0, width - 1);
            int iz = Mathf.Clamp((int)pos.y, 0, height - 1);
            float rho = rhoArr[iz * width + ix];
            if (rho < 0.10f) return v;

            float angle = Mathf.Sin(pos.x * 0.34f) * 1.5f + Mathf.Cos(pos.y * 0.34f) * 1.5f;
            Vector2 swirl = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (0.055f * Mathf.Clamp(rho, 0.35f, 1.6f));
            return v + swirl;
        }

        private void BuildMesh(Map map, ViscousAetherSolver solver, int count, float camSize, AetherOverlaySubMode subMode)
        {
            verts.Clear();
            uvs4.Clear();
            cols32.Clear();

            float y = AltitudeLayer.MetaOverlays.AltitudeFor() + 0.05f;
            float baseHalfWidth = Mathf.Clamp(0.098f * Mathf.Sqrt(camSize / 14f), 0.072f, 0.185f);

            FogGrid fog = map?.fogGrid;
            Vector2[] pts = ptsBuf;
            Vector2[] normals = normalsBuf;

            for (int i = 0; i < count; i++)
            {
                ref readonly StreamParticle p = ref particles[i];
                if (!p.Active) continue;

                int hx = Mathf.Clamp((int)p.Head.x, 0, width - 1);
                int hz = Mathf.Clamp((int)p.Head.y, 0, height - 1);
                int hIdx = hz * width + hx;
                if (fog != null && fog.IsFogged(hIdx)) continue;
                if ((p.Head - p.P6).sqrMagnitude < 0.08f) continue;

                float life01 = Mathf.Clamp01(p.Age / Mathf.Max(0.1f, p.MaxAge));
                float fade = Mathf.Sin(life01 * Mathf.PI);
                if (fade <= 0.08f) continue;

                LocalAetherCellSample headSample = solver.SampleIndex(hIdx);
                float speedBoost = Mathf.Lerp(0.88f, 1.28f, Mathf.Clamp01(headSample.Speed * 2.5f));
                float hwBase = baseHalfWidth * Mathf.Lerp(0.58f, 1.08f, fade) * speedBoost;

                pts[0] = p.P6;
                pts[1] = p.P5;
                pts[2] = p.P4;
                pts[3] = p.P3;
                pts[4] = p.P2;
                pts[5] = p.P1;
                pts[6] = p.Head;

                for (int n = 0; n < TrailNodes; n++)
                {
                    Vector2 tangent;
                    if (n == 0) tangent = pts[1] - pts[0];
                    else if (n == TrailNodes - 1) tangent = pts[n] - pts[n - 1];
                    else tangent = pts[n + 1] - pts[n - 1];

                    if (tangent.sqrMagnitude < 1e-6f) tangent = new Vector2(1f, 0f);
                    else tangent.Normalize();

                    float hw = hwBase * NodeWidthProfile[n];
                    normals[n] = new Vector2(-tangent.y, tangent.x) * hw;
                }

                // Per-segment color band sampling: each segment reflects the exact local mana density & impurity at that point!
                byte phaseByte = (byte)((i * 37) & 255);
                byte fadeByte = (byte)Mathf.Clamp(Mathf.RoundToInt(fade * 255f), 0, 255);
                Color32 c0 = new Color32(255, 0, phaseByte, fadeByte);
                Color32 c1 = new Color32(255, 255, phaseByte, fadeByte);

                for (int n = 0; n < TrailNodes - 1; n++)
                {
                    Vector2 mid = (pts[n] + pts[n + 1]) * 0.5f;
                    int mx = Mathf.Clamp((int)mid.x, 0, width - 1);
                    int mz = Mathf.Clamp((int)mid.y, 0, height - 1);
                    int mIdx = mz * width + mx;
                    if (fog != null && fog.IsFogged(mIdx)) continue;

                    LocalAetherCellSample segSample = solver.SampleIndex(mIdx);
                    int band = EvaluateLocalStreamBand(segSample, subMode);
                    if (band < 0) continue;

                    GetBandVRange(band, out float v0Uv, out float v1Uv);
                    float u0 = n / (float)(TrailNodes - 1);
                    float u1 = (n + 1) / (float)(TrailNodes - 1);

                    verts.Add(new Vector3(pts[n].x - normals[n].x, y, pts[n].y - normals[n].y));
                    verts.Add(new Vector3(pts[n].x + normals[n].x, y, pts[n].y + normals[n].y));
                    verts.Add(new Vector3(pts[n + 1].x - normals[n + 1].x, y, pts[n + 1].y - normals[n + 1].y));
                    verts.Add(new Vector3(pts[n + 1].x + normals[n + 1].x, y, pts[n + 1].y + normals[n + 1].y));

                    uvs4.Add(new Vector4(u0, v0Uv, 0f, 0f));
                    uvs4.Add(new Vector4(u0, v1Uv, 0f, 0f));
                    uvs4.Add(new Vector4(u1, v0Uv, 0f, 0f));
                    uvs4.Add(new Vector4(u1, v1Uv, 0f, 0f));

                    cols32.Add(c0);
                    cols32.Add(c1);
                    cols32.Add(c0);
                    cols32.Add(c1);
                }
            }

            int activeVerts = verts.Count;
            if (activeVerts == 0)
            {
                if (builtTriQuadCount > 0)
                {
                    builtTriQuadCount = 0;
                    ribbonMesh.Clear();
                }
                return;
            }

            // Pad to cached fixed high-water mark so index buffer (SetTriangles) is uploaded ONCE instead of every frame.
            int activeQuads = activeVerts >> 2;
            int targetQuads = builtTriQuadCount;
            if (activeQuads > targetQuads)
            {
                // Grow in coarse buckets (512 quads) to minimize SetTriangles rebuilds while zooming.
                targetQuads = ((activeQuads + 511) & ~511);
            }
            else if (targetQuads > activeQuads + 1024)
            {
                targetQuads = ((activeQuads + 511) & ~511);
            }

            int targetVerts = targetQuads << 2;
            bool triDirty = targetQuads != builtTriQuadCount;
            if (targetVerts > activeVerts)
            {
                int pad = targetVerts - activeVerts;
                for (int k = 0; k < pad; k++)
                {
                    verts.Add(default);
                    uvs4.Add(default);
                    cols32.Add(default);
                }
            }

            if (vertArrCache == null || vertArrCache.Length != targetVerts)
            {
                vertArrCache = new Vector3[targetVerts];
                uvArrCache = new Vector4[targetVerts];
                colArrCache = new Color32[targetVerts];
            }
            verts.CopyTo(0, vertArrCache, 0, targetVerts);
            uvs4.CopyTo(0, uvArrCache, 0, targetVerts);
            cols32.CopyTo(0, colArrCache, 0, targetVerts);

            ribbonMesh.SetVertices(vertArrCache);
            ribbonMesh.SetUVs(0, uvArrCache);
            ribbonMesh.SetColors(colArrCache);

            if (triDirty)
            {
                builtTriQuadCount = targetQuads;
                int triCount = targetQuads * 6;
                if (triArrCache == null || triArrCache.Length != triCount)
                {
                    triArrCache = new int[triCount];
                    for (int q = 0; q < targetQuads; q++)
                    {
                        int vIdx = q << 2;
                        int tIdx = q * 6;
                        // Single-sided +Y facing winding for flat top-down map camera
                        triArrCache[tIdx] = vIdx;
                        triArrCache[tIdx + 1] = vIdx + 1;
                        triArrCache[tIdx + 2] = vIdx + 2;
                        triArrCache[tIdx + 3] = vIdx + 1;
                        triArrCache[tIdx + 4] = vIdx + 3;
                        triArrCache[tIdx + 5] = vIdx + 2;
                    }
                }
                ribbonMesh.SetTriangles(triArrCache, 0, calculateBounds: true);
            }
        }

        private void DrawCachedMesh()
        {
            if (builtTriQuadCount <= 0 || ribbonMesh == null) return;

            if (Visuals.TM_WaylithShaderEngine.UseGpuShaders)
            {
                Material gpuMat = Visuals.TM_WaylithShaderEngine.GetAetherStreamMaterial(GetOrBuildRibbonTexture(), worldLayer: false);
                if (gpuMat != null)
                {
                    var block = Visuals.TM_WaylithShaderEngine.SharedBlock;
                    block.Clear();
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropStreamParams,
                        new Vector4(Time.realtimeSinceStartup, Visuals.TM_WaylithShaderEngine.TierShaderValue, 0.94f, 0f));
                    Graphics.DrawMesh(ribbonMesh, Matrix4x4.identity, gpuMat, 0, null, 0, block);
                    return;
                }
            }

            Graphics.DrawMesh(ribbonMesh, Matrix4x4.identity, ribbonMat, 0);
        }

        private Vector2 SampleBilinearVelocity(Vector2 pos, float[] vxArr, float[] vzArr)
        {
            float fx = Mathf.Clamp(pos.x - 0.5f, 0f, width - 1.001f);
            float fz = Mathf.Clamp(pos.y - 0.5f, 0f, height - 1.001f);
            int x0 = (int)fx;
            int z0 = (int)fz;
            int x1 = Mathf.Min(width - 1, x0 + 1);
            int z1 = Mathf.Min(height - 1, z0 + 1);
            float tx = fx - x0;
            float tz = fz - z0;

            int i00 = z0 * width + x0;
            int i10 = z0 * width + x1;
            int i01 = z1 * width + x0;
            int i11 = z1 * width + x1;

            float vx = Mathf.Lerp(Mathf.Lerp(vxArr[i00], vxArr[i10], tx), Mathf.Lerp(vxArr[i01], vxArr[i11], tx), tz);
            float vz = Mathf.Lerp(Mathf.Lerp(vzArr[i00], vzArr[i10], tx), Mathf.Lerp(vzArr[i01], vzArr[i11], tx), tz);
            return new Vector2(vx, vz);
        }

        private static bool Contains2D(CellRect r, Vector2 p)
            => p.x >= r.minX && p.x <= r.maxX + 1f && p.y >= r.minZ && p.y <= r.maxZ + 1f;

        private float NextFloat()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0x00FFFFFFu) / (float)0x01000000u;
        }
    }
}
