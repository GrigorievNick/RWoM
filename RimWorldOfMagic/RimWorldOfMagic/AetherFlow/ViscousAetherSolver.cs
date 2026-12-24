using System;
using System.Threading;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public struct LocalAetherCellSample
    {
        public float Density;          // 0..3.0f (1.0f = 100% normal ambient aether)
        public float VelocityX;        // cells per step
        public float VelocityZ;        // cells per step
        public float Permeability;     // 0..1.0f (0 = sealed anti-magic wall/mountain)
        public bool HasDuct;
        public bool HasFilterGrate;
        public byte FilterGrateLevel;
        public bool HasPipeConduit;
        public float Impurity0;        // Necrotic Miasma
        public float Impurity1;        // Wild Surge
        public float Impurity2;        // Anima Grace
        public float Impurity3;        // Void Haze

        public float Speed => Mathf.Sqrt(VelocityX * VelocityX + VelocityZ * VelocityZ);

        public float GetImpurity(int slot)
        {
            return slot switch
            {
                0 => Impurity0,
                1 => Impurity1,
                2 => Impurity2,
                3 => Impurity3,
                _ => 0f
            };
        }

        public int DominantImpurity(out float strength)
        {
            int best = -1;
            strength = 0.02f;
            if (Impurity0 > strength) { strength = Impurity0; best = 0; }
            if (Impurity1 > strength) { strength = Impurity1; best = 1; }
            if (Impurity2 > strength) { strength = Impurity2; best = 2; }
            if (Impurity3 > strength) { strength = Impurity3; best = 3; }
            if (best < 0) strength = 0f;
            return best;
        }
    }

    /// <summary>
    /// Pure C# double-buffered 1:1 cell-accurate conservative Aether &amp; Impurity fluid solver.
    /// Models windward compression against cliffs/walls, leeward shadows, corner deflection, and micro-leyline channels.
    /// Designed for lock-free UI/Overlay reads and zero main-thread frame spikes.
    /// </summary>
    public sealed class ViscousAetherSolver
    {
        public const float MaxDensity = 3.00f;
        public const float MaxSpeedCellsPerStep = 0.64f;

        public readonly int Width;
        public readonly int Height;
        public readonly int CellCount;

        // Double-buffered simulation fields: [0] and [1], indexed by activeReadIndex
        private readonly float[][] densityBuf = new float[2][];
        private readonly float[][] velXBuf = new float[2][];
        private readonly float[][] velZBuf = new float[2][];
        private readonly float[][][] impBuf = new float[2][][];

        private volatile int activeReadIndex;
        private int completedSteps;

        // Topology & terrain resonance masks updated on main thread before a step starts
        public readonly float[] Permeability;
        public readonly float[] NaturalResonance; // 0.55..1.55 natural terrain & micro-leyline affinity (1.0 default)
        public readonly byte[] RoofMask;          // 0 = open sky, 1 = constructed/thin roof, 2 = overhead mountain
        public readonly byte[] DuctMask;          // 1 = TM_ArcaneDuct hidden floor/wall conduit
        public readonly byte[] FilterGrateMask;   // 1 = TM_AetherGrate (blocks harmful 0,1,3), 2 = TM_AetherFilteringWall (blocks ALL impurities 0..3)
        public readonly byte[] PipeConduitMask;   // 1 = TM_AetherConduit pressurized pump pipe

        /// <summary>
        /// Enabled on real colony maps so upwind borders inject undulating arcane stream filaments
        /// and downwind borders allow wakes/plumes to exit cleanly. Left false in synthetic unit-test boxes.
        /// </summary>
        public bool EnableNaturalStreamFilaments { get; set; }
        public int MapSeedSalt { get; set; } = 1337;

        public int CompletedSteps => completedSteps;
        public float[] ReadDensity => densityBuf[activeReadIndex];
        public float[] ReadVelX => velXBuf[activeReadIndex];
        public float[] ReadVelZ => velZBuf[activeReadIndex];
        public float[] ReadImpurity(int slot) => impBuf[activeReadIndex][slot];

        public ViscousAetherSolver(int width, int height, float initialDensity = 1.0f)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            CellCount = Width * Height;

            for (int b = 0; b < 2; b++)
            {
                densityBuf[b] = new float[CellCount];
                velXBuf[b] = new float[CellCount];
                velZBuf[b] = new float[CellCount];
                impBuf[b] = new float[TMAetherImpurityRegistry.ChannelCount][];
                for (int c = 0; c < TMAetherImpurityRegistry.ChannelCount; c++)
                    impBuf[b][c] = new float[CellCount];
            }

            Permeability = new float[CellCount];
            NaturalResonance = new float[CellCount];
            RoofMask = new byte[CellCount];
            DuctMask = new byte[CellCount];
            FilterGrateMask = new byte[CellCount];
            PipeConduitMask = new byte[CellCount];

            float clampedInit = Mathf.Clamp(initialDensity, 0f, MaxDensity);
            for (int i = 0; i < CellCount; i++)
            {
                Permeability[i] = 1.0f;
                NaturalResonance[i] = 1.0f;
                densityBuf[0][i] = clampedInit;
                densityBuf[1][i] = clampedInit;
            }
        }

        public int CellToIndex(int x, int z) => z * Width + x;

        public bool InBounds(int x, int z) => (uint)x < (uint)Width && (uint)z < (uint)Height;

        public LocalAetherCellSample SampleIndex(int idx)
        {
            if ((uint)idx >= (uint)CellCount) return default;
            int r = activeReadIndex;
            return new LocalAetherCellSample
            {
                Density = densityBuf[r][idx],
                VelocityX = velXBuf[r][idx],
                VelocityZ = velZBuf[r][idx],
                Permeability = Permeability[idx],
                HasDuct = DuctMask[idx] != 0,
                HasFilterGrate = FilterGrateMask[idx] != 0,
                FilterGrateLevel = FilterGrateMask[idx],
                HasPipeConduit = PipeConduitMask[idx] != 0,
                Impurity0 = impBuf[r][0][idx],
                Impurity1 = impBuf[r][1][idx],
                Impurity2 = impBuf[r][2][idx],
                Impurity3 = impBuf[r][3][idx]
            };
        }

        /// <summary>
        /// Direct main-thread injection/consumption into the current read buffer when no background step is running.
        /// </summary>
        public void AddDensityImmediate(int idx, float delta)
        {
            if ((uint)idx >= (uint)CellCount) return;
            if (Permeability[idx] <= 0.001f && DuctMask[idx] == 0) return;
            int r = activeReadIndex;
            densityBuf[r][idx] = Mathf.Clamp(densityBuf[r][idx] + delta, 0f, MaxDensity);
        }

        public void SetDensityImmediate(int idx, float value)
        {
            if ((uint)idx >= (uint)CellCount) return;
            int r = activeReadIndex;
            densityBuf[r][idx] = Mathf.Clamp(value, 0f, MaxDensity);
        }

        public float ConsumeDensityImmediate(int idx, float requested)
        {
            if ((uint)idx >= (uint)CellCount || requested <= 0f) return 0f;
            int r = activeReadIndex;
            float avail = densityBuf[r][idx];
            float taken = Mathf.Min(avail, requested);
            densityBuf[r][idx] = Mathf.Max(0f, avail - taken);
            return taken;
        }

        public void AddImpurityImmediate(int idx, int slot, float delta)
        {
            if ((uint)idx >= (uint)CellCount || (uint)slot >= TMAetherImpurityRegistry.ChannelCount) return;
            if (Permeability[idx] <= 0.001f && DuctMask[idx] == 0) return;
            int r = activeReadIndex;
            impBuf[r][slot][idx] = Mathf.Clamp01(impBuf[r][slot][idx] + delta);
        }

        public float ConsumeImpurityImmediate(int idx, int slot, float requested)
        {
            if ((uint)idx >= (uint)CellCount || (uint)slot >= TMAetherImpurityRegistry.ChannelCount || requested <= 0f)
                return 0f;
            int r = activeReadIndex;
            float avail = impBuf[r][slot][idx];
            float taken = Mathf.Min(avail, requested);
            impBuf[r][slot][idx] = Mathf.Max(0f, avail - taken);
            return taken;
        }

        public void AddVelocityImmediate(int idx, float dvx, float dvz)
        {
            if ((uint)idx >= (uint)CellCount) return;
            if (Permeability[idx] <= 0.001f && DuctMask[idx] == 0) return;
            int r = activeReadIndex;
            float vx = velXBuf[r][idx] + dvx;
            float vz = velZBuf[r][idx] + dvz;
            ClampSpeed(ref vx, ref vz, MaxSpeedCellsPerStep);
            velXBuf[r][idx] = vx;
            velZBuf[r][idx] = vz;
        }

        private const int SinLutSize = 1024;
        private const int SinLutMask = SinLutSize - 1;
        private const float RadToLutIndex = SinLutSize / (2f * Mathf.PI);
        private static readonly float[] SinLut = BuildSinLut();

        private static float[] BuildSinLut()
        {
            var lut = new float[SinLutSize];
            for (int i = 0; i < SinLutSize; i++)
                lut[i] = Mathf.Sin((i / (float)SinLutSize) * (2f * Mathf.PI));
            return lut;
        }

        private static float FastSin(float rad)
        {
            return SinLut[((int)(rad * RadToLutIndex)) & SinLutMask];
        }

        private static float FastCos(float rad)
        {
            return SinLut[((int)(rad * RadToLutIndex) + (SinLutSize >> 2)) & SinLutMask];
        }

        /// <summary>
        /// Executes one responsive conservative fluid transport + obstacle deflection + impurity annihilation step.
        /// Safe to execute on a worker thread while UI reads activeReadIndex.
        /// </summary>
        public void StepSimulation(
            float ambientBoundaryDensity,
            Vector2 globalWind2D,
            int globalImpuritySlot,
            float globalImpurityStrength,
            float viscositySetting = 1.0f)
        {
            int r = activeReadIndex;
            int w = 1 - r;

            float[] rhoR = densityBuf[r];
            float[] vxR = velXBuf[r];
            float[] vzR = velZBuf[r];
            float[][] impR = impBuf[r];

            float[] rhoW = densityBuf[w];
            float[] vxW = velXBuf[w];
            float[] vzW = velZBuf[w];
            float[][] impW = impBuf[w];

            float[] permArr = Permeability;
            float[] resArr = NaturalResonance;
            byte[] roofArr = RoofMask;
            byte[] ductArr = DuctMask;
            byte[] fgArr = FilterGrateMask;

            // Higher viscositySetting (0.4..2.5) increases thickness; 1.0 = lively, responsive default
            float clampedVisc = Mathf.Clamp(viscositySetting, 0.40f, 2.50f);
            float flowScale = Mathf.Clamp(1.0f / clampedVisc, 0.40f, 2.20f);
            float visc01 = Mathf.InverseLerp(0.40f, 2.50f, clampedVisc);
            float maxSpd = MaxSpeedCellsPerStep * Mathf.Lerp(0.65f, 1.35f, Mathf.InverseLerp(0.40f, 2.20f, flowScale));
            float maxSpdSq = maxSpd * maxSpd;

            // Responsive fluid constants: crisp eddies, canyon channeling, windward ridges & leeward wakes
            float inertia = Mathf.Lerp(0.95f, 0.85f, visc01);
            float viscosityLaplacian = Mathf.Lerp(0.07f, 0.22f, visc01);
            float pressureStiffness = 0.23f * flowScale;
            float windCoupling = 0.16f * flowScale;
            float diffusionRate = 0.036f * flowScale;
            float ductDiffusionRate = 0.30f * flowScale;
            float impDiff = diffusionRate * 0.45f;
            const float conservativeAdvScale = 0.50f;

            float bndRho = Mathf.Clamp(ambientBoundaryDensity, 0.05f, MaxDensity);
            float gWindX = Mathf.Clamp(globalWind2D.x * (1.28f * flowScale), -maxSpd, maxSpd);
            float gWindZ = Mathf.Clamp(globalWind2D.y * (1.28f * flowScale), -maxSpd, maxSpd);

            int width = Width;
            int height = Height;
            bool filaments = EnableNaturalStreamFilaments;
            float waveTime = completedSteps * 0.055f + (MapSeedSalt & 0x3FF) * 0.17f;
            float wt115 = waveTime * 1.15f;
            float wt095 = waveTime * 0.95f;
            float wt068 = waveTime * 0.68f;
            float wt072 = waveTime * 0.72f;
            float wt065 = waveTime * 0.65f;
            float meanderScale = 0.22f * flowScale;
            float openPlainCeiling = Mathf.Clamp(Mathf.Max(bndRho * 1.03f, 1.72f), 0.25f, 2.11f);
            float edgeNaturalCeiling = Mathf.Min(MaxDensity, openPlainCeiling);
            float invResSpan = 1f / (1.40f - 0.65f);

            float dec0 = TMAetherImpurityRegistry.GetSlot(0)?.decayPerStep ?? 0.00045f;
            float dec1 = TMAetherImpurityRegistry.GetSlot(1)?.decayPerStep ?? 0.00060f;
            float dec2 = TMAetherImpurityRegistry.GetSlot(2)?.decayPerStep ?? 0.00050f;
            float dec3 = TMAetherImpurityRegistry.GetSlot(3)?.decayPerStep ?? 0.00048f;
            float anRate0 = TMAetherImpurityRegistry.GetSlot(0)?.annihilationRate ?? 0.42f;
            float anRate3 = 0.22f;

            // 1. Momentum & Velocity Field Update with Tangential Obstacle Deflection & Leyline Channeling
            for (int z = 0; z < height; z++)
            {
                int row = z * width;
                bool isEdgeZ = z == 0 || z == height - 1;
                float z068 = z * 0.068f;
                float z095 = z * 0.095f;
                float z048 = z * 0.048f;
                float z066 = z * 0.066f;
                float z105 = z * 0.105f;
                for (int x = 0; x < width; x++)
                {
                    int idx = row + x;
                    float perm = permArr[idx];
                    bool hasDuct = ductArr[idx] != 0;

                    if (perm <= 0.001f && !hasDuct)
                    {
                        vxW[idx] = 0f;
                        vzW[idx] = 0f;
                        continue;
                    }

                    bool isEdge = isEdgeZ || x == 0 || x == width - 1;
                    if (isEdge && perm > 0.25f)
                    {
                        float resBoost = filaments ? Mathf.Lerp(0.75f, 1.35f, Mathf.Clamp01((resArr[idx] - 0.65f) * invResSpan)) : 1.0f;
                        float edgeWave = filaments
                            ? (1.0f + 0.24f * FastSin((x * 0.075f) - z068 + waveTime)
                                    + 0.12f * FastCos((x * 0.115f) + z095 - wt072))
                            : 1.0f;
                        float targetVx = Mathf.Clamp(gWindX * resBoost * edgeWave, -maxSpd, maxSpd);
                        float targetVz = Mathf.Clamp(gWindZ * resBoost * edgeWave, -maxSpd, maxSpd);
                        vxW[idx] = vxR[idx] + (targetVx - vxR[idx]) * 0.42f;
                        vzW[idx] = vzR[idx] + (targetVz - vzR[idx]) * 0.42f;
                        continue;
                    }

                    int idxL = x > 0 ? idx - 1 : idx;
                    int idxR = x + 1 < width ? idx + 1 : idx;
                    int idxD = z > 0 ? idx - width : idx;
                    int idxU = z + 1 < height ? idx + width : idx;

                    float pSelf = hasDuct ? 0.96f : perm;
                    float tmpP;
                    tmpP = ductArr[idxL] != 0 ? 0.96f : permArr[idxL];
                    float pL = pSelf < tmpP ? pSelf : tmpP;
                    tmpP = ductArr[idxR] != 0 ? 0.96f : permArr[idxR];
                    float pR = pSelf < tmpP ? pSelf : tmpP;
                    tmpP = ductArr[idxD] != 0 ? 0.96f : permArr[idxD];
                    float pD = pSelf < tmpP ? pSelf : tmpP;
                    tmpP = ductArr[idxU] != 0 ? 0.96f : permArr[idxU];
                    float pU = pSelf < tmpP ? pSelf : tmpP;

                    float rhoSelf = rhoR[idx];
                    // Pressure gradient force: accelerates from windward compression crests into low-density wakes/vortices
                    float dRhoX = (pL * (rhoR[idxL] - rhoSelf) + pR * (rhoSelf - rhoR[idxR])) * 0.5f;
                    float dRhoZ = (pD * (rhoR[idxD] - rhoSelf) + pU * (rhoSelf - rhoR[idxU])) * 0.5f;

                    float wSum = pL + pR + pD + pU;
                    float vxSelf = vxR[idx];
                    float vzSelf = vzR[idx];
                    float avgVx = vxSelf;
                    float avgVz = vzSelf;
                    if (wSum > 0.01f)
                    {
                        float invWSum = 1f / wSum;
                        avgVx = (pL * vxR[idxL] + pR * vxR[idxR] + pD * vxR[idxD] + pU * vxR[idxU]) * invWSum;
                        avgVz = (pL * vzR[idxL] + pR * vzR[idxR] + pD * vzR[idxD] + pU * vzR[idxU]) * invWSum;
                    }

                    // Dynamic windward ram compression into concave pockets & converging V/U-funnels:
                    float stiffX = pressureStiffness;
                    if (dRhoX * gWindX < -0.0001f)
                    {
                        int dx = gWindX > 0f ? x + 1 : x - 1;
                        int downX = gWindX > 0f ? idxR : idxL;
                        float linkX = gWindX > 0f ? pR : pL;
                        if (wSum <= 2.25f || (linkX > 0.5f && OpenNeighborConductivitySumFast(downX, dx, z, width, height, permArr, ductArr) <= 2.25f))
                            stiffX *= 0.22f;
                    }

                    float stiffZ = pressureStiffness;
                    if (dRhoZ * gWindZ < -0.0001f)
                    {
                        int dz = gWindZ > 0f ? z + 1 : z - 1;
                        int downZ = gWindZ > 0f ? idxU : idxD;
                        float linkZ = gWindZ > 0f ? pU : pD;
                        if (wSum <= 2.25f || (linkZ > 0.5f && OpenNeighborConductivitySumFast(downZ, x, dz, width, height, permArr, ductArr) <= 2.25f))
                            stiffZ *= 0.22f;
                    }

                    float vx = (vxSelf + (avgVx - vxSelf) * viscosityLaplacian) * inertia + dRhoX * stiffX;
                    float vz = (vzSelf + (avgVz - vzSelf) * viscosityLaplacian) * inertia + dRhoZ * stiffZ;

                    // Outdoor unroofed cells couple to planetary leyline drift, flowing faster along resonant micro-leyline veins
                    if (roofArr[idx] == 0 && perm > 0.45f)
                    {
                        float targetWindX = gWindX;
                        float targetWindZ = gWindZ;
                        if (filaments)
                        {
                            float res = resArr[idx];
                            float gustPulse = 1.0f + 0.14f * FastSin(x * 0.055f - z048 + wt115);
                            float channelSpeedMult = Mathf.Clamp((0.76f + (res - 0.80f) * 0.82f) * gustPulse, 0.62f, 1.56f);
                            float meander = meanderScale * (
                                0.65f * FastSin(x * 0.078f + z066 + wt095) +
                                0.35f * FastCos(x * 0.125f - z105 - wt068));
                            targetWindX = gWindX * channelSpeedMult - gWindZ * meander;
                            targetWindZ = gWindZ * channelSpeedMult + gWindX * meander;
                        }
                        vx += (targetWindX - vx) * windCoupling;
                        vz += (targetWindZ - vz) * windCoupling;
                    }

                    // Tangential corner & funnel-wing deflection: redirect blocked normal momentum laterally around walls & along V-funnels!
                    if (vx > 0f && pR < 0.08f)
                    {
                        float blocked = vx * (1f - pR);
                        vx *= pR;
                        float prefZ = (pU - pD) + (pU * (rhoSelf - rhoR[idxU]) - pD * (rhoSelf - rhoR[idxD])) * 0.8f;
                        float wingDeflect = Mathf.Abs(pU - pD) > 0.35f ? 0.72f : 0.48f;
                        if (prefZ > 0.01f) vz += blocked * wingDeflect;
                        else if (prefZ < -0.01f) vz -= blocked * wingDeflect;
                        else if (pU > 0.4f && pD > 0.4f)
                            vz += (((x + z) & 1) == 0 ? 1f : -1f) * blocked * 0.25f;
                    }
                    else if (vx < 0f && pL < 0.08f)
                    {
                        float blocked = (-vx) * (1f - pL);
                        vx *= pL;
                        float prefZ = (pU - pD) + (pU * (rhoSelf - rhoR[idxU]) - pD * (rhoSelf - rhoR[idxD])) * 0.8f;
                        float wingDeflect = Mathf.Abs(pU - pD) > 0.35f ? 0.72f : 0.48f;
                        if (prefZ > 0.01f) vz += blocked * wingDeflect;
                        else if (prefZ < -0.01f) vz -= blocked * wingDeflect;
                        else if (pU > 0.4f && pD > 0.4f)
                            vz += (((x + z) & 1) == 0 ? 1f : -1f) * blocked * 0.25f;
                    }

                    if (vz > 0f && pU < 0.08f)
                    {
                        float blocked = vz * (1f - pU);
                        vz *= pU;
                        float prefX = (pR - pL) + (pR * (rhoSelf - rhoR[idxR]) - pL * (rhoSelf - rhoR[idxL])) * 0.8f;
                        float wingDeflect = Mathf.Abs(pR - pL) > 0.35f ? 0.72f : 0.48f;
                        if (prefX > 0.01f) vx += blocked * wingDeflect;
                        else if (prefX < -0.01f) vx -= blocked * wingDeflect;
                        else if (pR > 0.4f && pL > 0.4f)
                            vx += (((x + z) & 1) == 0 ? 1f : -1f) * blocked * 0.25f;
                    }
                    else if (vz < 0f && pD < 0.08f)
                    {
                        float blocked = (-vz) * (1f - pD);
                        vz *= pD;
                        float prefX = (pR - pL) + (pR * (rhoSelf - rhoR[idxR]) - pL * (rhoSelf - rhoR[idxL])) * 0.8f;
                        float wingDeflect = Mathf.Abs(pR - pL) > 0.35f ? 0.72f : 0.48f;
                        if (prefX > 0.01f) vx += blocked * wingDeflect;
                        else if (prefX < -0.01f) vx -= blocked * wingDeflect;
                        else if (pR > 0.4f && pL > 0.4f)
                            vx += (((x + z) & 1) == 0 ? 1f : -1f) * blocked * 0.25f;
                    }

                    float condScale = hasDuct ? 1f : (0.35f + perm * 0.65f);
                    vx *= condScale;
                    vz *= condScale;
                    float sq = vx * vx + vz * vz;
                    if (sq > maxSpdSq && sq > 1e-8f)
                    {
                        float inv = maxSpd / Mathf.Sqrt(sq);
                        vx *= inv;
                        vz *= inv;
                    }

                    vxW[idx] = vx;
                    vzW[idx] = vz;
                }
            }

            // 2. Finite-Volume Conservative Density & 4-Channel Impurity Transport + Front Annihilation
            float[] i0R = impR[0], i1R = impR[1], i2R = impR[2], i3R = impR[3];
            float[] i0W = impW[0], i1W = impW[1], i2W = impW[2], i3W = impW[3];
            float gImp0 = globalImpuritySlot == 0 ? globalImpurityStrength : 0f;
            float gImp1 = globalImpuritySlot == 1 ? globalImpurityStrength : 0f;
            float gImp2 = globalImpuritySlot == 2 ? globalImpurityStrength : 0f;
            float gImp3 = globalImpuritySlot == 3 ? globalImpurityStrength : 0f;

            for (int z = 0; z < height; z++)
            {
                int row = z * width;
                bool isEdgeZ = z == 0 || z == height - 1;
                float z062 = z * 0.062f;
                float z118 = z * 0.118f;
                for (int x = 0; x < width; x++)
                {
                    int idx = row + x;
                    float perm = permArr[idx];
                    bool hasDuct = ductArr[idx] != 0;

                    if (perm <= 0.001f && !hasDuct)
                    {
                        rhoW[idx] = 0f;
                        i0W[idx] = 0f;
                        i1W[idx] = 0f;
                        i2W[idx] = 0f;
                        i3W[idx] = 0f;
                        continue;
                    }

                    bool isEdge = isEdgeZ || x == 0 || x == width - 1;
                    if (isEdge && perm > 0.25f)
                    {
                        float inwardDot =
                            (x == 0 ? gWindX : (x == width - 1 ? -gWindX : 0f)) +
                            (z == 0 ? gWindZ : (z == height - 1 ? -gWindZ : 0f));

                        if (filaments && inwardDot < -0.015f)
                        {
                            int inX = x == 0 ? Mathf.Min(1, width - 1) : (x == width - 1 ? Mathf.Max(0, width - 2) : x);
                            int inZ = z == 0 ? Mathf.Min(1, height - 1) : (z == height - 1 ? Mathf.Max(0, height - 2) : z);
                            int inIdx = inZ * width + inX;
                            rhoW[idx] = rhoR[idx] + (rhoR[inIdx] - rhoR[idx]) * 0.45f;
                            i0W[idx] = i0R[idx] + (i0R[inIdx] - i0R[idx]) * 0.45f;
                            i1W[idx] = i1R[idx] + (i1R[inIdx] - i1R[idx]) * 0.45f;
                            i2W[idx] = i2R[idx] + (i2R[inIdx] - i2R[idx]) * 0.45f;
                            i3W[idx] = i3R[idx] + (i3R[inIdx] - i3R[idx]) * 0.45f;
                        }
                        else
                        {
                            float targetBnd = bndRho;
                            if (filaments)
                            {
                                float wave = 1.0f
                                    + 0.22f * FastSin(x * 0.068f - z062 + waveTime)
                                    + 0.13f * FastCos(x * 0.135f + z118 - wt065);
                                targetBnd = Mathf.Clamp(bndRho * resArr[idx] * wave, 0.12f, edgeNaturalCeiling);
                            }
                            rhoW[idx] = rhoR[idx] + (targetBnd - rhoR[idx]) * 0.36f;
                            i0W[idx] = i0R[idx] + (gImp0 - i0R[idx]) * 0.25f;
                            i1W[idx] = i1R[idx] + (gImp1 - i1R[idx]) * 0.25f;
                            i2W[idx] = i2R[idx] + (gImp2 - i2R[idx]) * 0.25f;
                            i3W[idx] = i3R[idx] + (gImp3 - i3R[idx]) * 0.25f;
                        }
                        continue;
                    }

                    int idxL = x > 0 ? idx - 1 : idx;
                    int idxR = x + 1 < width ? idx + 1 : idx;
                    int idxD = z > 0 ? idx - width : idx;
                    int idxU = z + 1 < height ? idx + width : idx;

                    bool dSelf = hasDuct;
                    bool dL = ductArr[idxL] != 0;
                    bool dR = ductArr[idxR] != 0;
                    bool dD = ductArr[idxD] != 0;
                    bool dU = ductArr[idxU] != 0;

                    float pSelf = dSelf ? 0.96f : perm;
                    float nP;
                    nP = dL ? 0.96f : permArr[idxL];
                    float cL = pSelf < nP ? pSelf : nP;
                    nP = dR ? 0.96f : permArr[idxR];
                    float cR = pSelf < nP ? pSelf : nP;
                    nP = dD ? 0.96f : permArr[idxD];
                    float cD = pSelf < nP ? pSelf : nP;
                    nP = dU ? 0.96f : permArr[idxU];
                    float cU = pSelf < nP ? pSelf : nP;

                    float dRateL = (dSelf && dL) ? ductDiffusionRate : diffusionRate;
                    float dRateR = (dSelf && dR) ? ductDiffusionRate : diffusionRate;
                    float dRateD = (dSelf && dD) ? ductDiffusionRate : diffusionRate;
                    float dRateU = (dSelf && dU) ? ductDiffusionRate : diffusionRate;

                    float rho = rhoR[idx];
                    float diffRho =
                        cL * dRateL * (rhoR[idxL] - rho) +
                        cR * dRateR * (rhoR[idxR] - rho) +
                        cD * dRateD * (rhoR[idxD] - rho) +
                        cU * dRateU * (rhoR[idxU] - rho);

                    float rawUL = 0.5f * (vxW[idxL] + vxW[idx]);
                    float rawUR = 0.5f * (vxW[idx] + vxW[idxR]);
                    float rawVD = 0.5f * (vzW[idxD] + vzW[idx]);
                    float rawVU = 0.5f * (vzW[idx] + vzW[idxU]);

                    float uL = rawUL * cL;
                    float uR = rawUR * cR;
                    float vD = rawVD * cD;
                    float vU = rawVU * cU;

                    float inL = uL > 0f ? uL * rhoR[idxL] : 0f;
                    float inR = uR < 0f ? (-uR) * rhoR[idxR] : 0f;
                    float inD = vD > 0f ? vD * rhoR[idxD] : 0f;
                    float inU = vU < 0f ? (-vU) * rhoR[idxU] : 0f;
                    float fluxIn = inL + inR + inD + inU;

                    float outRate =
                        (uL < 0f ? (-uL) : 0f) +
                        (uR > 0f ? uR : 0f) +
                        (vD < 0f ? (-vD) : 0f) +
                        (vU > 0f ? vU : 0f);

                    float fluxOut = Mathf.Min(rho * 0.85f, outRate * rho * conservativeAdvScale);
                    float advDelta = fluxIn * conservativeAdvScale - fluxOut;

                    float cSum = cL + cR + cD + cU;
                    float maxSingleIn = Mathf.Max(Mathf.Max(inL, inR), Mathf.Max(inD, inU));
                    float multiAxisInflow = fluxIn - maxSingleIn;
                    float windIntoPocket = Mathf.Max(0f, gWindX * (cL - cR) + gWindZ * (cD - cU));
                    float pocketConfine = (cSum <= 2.25f && windIntoPocket > 0.015f)
                        ? Mathf.Clamp01((2.35f - cSum) / 1.25f) * Mathf.Clamp01(windIntoPocket / 0.14f)
                        : 0f;
                    float funnelConverge = (cSum <= 2.95f && multiAxisInflow > 0.012f)
                        ? Mathf.Clamp01(multiAxisInflow / 0.045f)
                        : 0f;
                    float pocketTrap01 = pocketConfine > funnelConverge ? pocketConfine : funnelConverge;

                    if (diffRho < 0f && pocketTrap01 > 0.01f)
                        diffRho *= (1.0f - pocketTrap01 * 0.74f);

                    float localHydroCeiling = openPlainCeiling + (2.48f - openPlainCeiling) * pocketTrap01;

                    if (bndRho <= 2.10f && advDelta > 0f)
                    {
                        float baseRho = rho + diffRho;
                        if (baseRho >= localHydroCeiling - 0.14f)
                        {
                            float headroom = Mathf.Clamp01((localHydroCeiling - baseRho) * (1f / 0.14f));
                            advDelta *= headroom;
                        }
                    }

                    float nextRho = rho + diffRho + advDelta;

                    if (roofArr[idx] == 0 && perm > 0.45f)
                    {
                        float plainTarget = bndRho * resArr[idx];
                        if (plainTarget > openPlainCeiling) plainTarget = openPlainCeiling;
                        if (pocketTrap01 > 0.05f && nextRho > plainTarget)
                        {
                            float ventRate = nextRho > localHydroCeiling ? 0.16f : (0.0075f + (0.0018f - 0.0075f) * pocketTrap01);
                            if (nextRho > localHydroCeiling)
                                nextRho = nextRho + (localHydroCeiling - nextRho) * ventRate;
                            else
                                nextRho = nextRho + (plainTarget - nextRho) * ventRate;
                        }
                        else
                        {
                            float relaxRate = (bndRho <= 2.10f && nextRho > localHydroCeiling) ? 0.18f : 0.0075f;
                            nextRho = nextRho + (plainTarget - nextRho) * relaxRate;
                        }
                    }

                    rhoW[idx] = nextRho < 0f ? 0f : (nextRho > MaxDensity ? MaxDensity : nextRho);

                    // Fast-skip impurity transport on completely clean 5-cell neighborhoods
                    float anyImp0 = i0R[idx] + i0R[idxL] + i0R[idxR] + i0R[idxD] + i0R[idxU];
                    float anyImp1 = i1R[idx] + i1R[idxL] + i1R[idxR] + i1R[idxD] + i1R[idxU];
                    float anyImp2 = i2R[idx] + i2R[idxL] + i2R[idxR] + i2R[idxD] + i2R[idxU];
                    float anyImp3 = i3R[idx] + i3R[idxL] + i3R[idxR] + i3R[idxD] + i3R[idxU];
                    if (anyImp0 + anyImp1 + anyImp2 + anyImp3 <= 0f)
                    {
                        i0W[idx] = 0f;
                        i1W[idx] = 0f;
                        i2W[idx] = 0f;
                        i3W[idx] = 0f;
                        continue;
                    }

                    byte fgSelf = fgArr[idx];
                    bool blockHarmfulSelf = fgSelf != 0;
                    bool blockAllImpSelf = fgSelf >= 2;
                    float roofDecayScale = roofArr[idx] != 0 ? 0.35f : 1.0f;

                    float hiL = 0f, hiR = 0f, hiD = 0f, hiU = 0f;
                    if (anyImp0 + anyImp1 + anyImp3 > 0f)
                    {
                        hiL = (blockHarmfulSelf || fgArr[idxL] != 0) ? 0f : cL;
                        hiR = (blockHarmfulSelf || fgArr[idxR] != 0) ? 0f : cR;
                        hiD = (blockHarmfulSelf || fgArr[idxD] != 0) ? 0f : cD;
                        hiU = (blockHarmfulSelf || fgArr[idxU] != 0) ? 0f : cU;
                    }

                    float n0 = anyImp0 > 0f
                        ? StepImpurityConservative(i0R, idx, idxL, idxR, idxD, idxU, hiL, hiR, hiD, hiU, rawUL, rawUR, rawVD, rawVU, conservativeAdvScale, impDiff, dec0 * roofDecayScale)
                        : 0f;
                    float n1 = anyImp1 > 0f
                        ? StepImpurityConservative(i1R, idx, idxL, idxR, idxD, idxU, hiL, hiR, hiD, hiU, rawUL, rawUR, rawVD, rawVU, conservativeAdvScale, impDiff, dec1 * roofDecayScale)
                        : 0f;
                    float n2 = 0f;
                    if (anyImp2 > 0f)
                    {
                        float anL = (blockAllImpSelf || fgArr[idxL] >= 2) ? 0f : cL;
                        float anR = (blockAllImpSelf || fgArr[idxR] >= 2) ? 0f : cR;
                        float anD = (blockAllImpSelf || fgArr[idxD] >= 2) ? 0f : cD;
                        float anU = (blockAllImpSelf || fgArr[idxU] >= 2) ? 0f : cU;
                        n2 = StepImpurityConservative(i2R, idx, idxL, idxR, idxD, idxU, anL, anR, anD, anU, rawUL, rawUR, rawVD, rawVU, conservativeAdvScale, impDiff, dec2 * roofDecayScale);
                    }
                    float n3 = anyImp3 > 0f
                        ? StepImpurityConservative(i3R, idx, idxL, idxR, idxD, idxU, hiL, hiR, hiD, hiU, rawUL, rawUR, rawVD, rawVU, conservativeAdvScale, impDiff, dec3 * roofDecayScale)
                        : 0f;

                    if (n2 > 0.001f && n0 > 0.001f)
                    {
                        float cancel = (n2 < n0 ? n2 : n0) * anRate0;
                        n2 -= cancel;
                        n0 -= cancel;
                    }
                    if (n2 > 0.001f && n3 > 0.001f)
                    {
                        float cancelVoid = (n2 < n3 ? n2 : n3) * anRate3;
                        n2 -= cancelVoid * 0.5f;
                        n3 -= cancelVoid;
                    }

                    if (blockHarmfulSelf)
                    {
                        n0 *= 0.15f;
                        n1 *= 0.15f;
                        n3 *= 0.15f;
                        if (blockAllImpSelf)
                            n2 *= 0.15f;
                    }

                    i0W[idx] = n0 < 0f ? 0f : (n0 > 1f ? 1f : n0);
                    i1W[idx] = n1 < 0f ? 0f : (n1 > 1f ? 1f : n1);
                    i2W[idx] = n2 < 0f ? 0f : (n2 > 1f ? 1f : n2);
                    i3W[idx] = n3 < 0f ? 0f : (n3 > 1f ? 1f : n3);
                }
            }

            Thread.MemoryBarrier();
            activeReadIndex = w;
            Interlocked.Increment(ref completedSteps);
        }

        private static float OpenNeighborConductivitySumFast(int idx, int x, int z, int width, int height, float[] permArr, byte[] ductArr)
        {
            float pA = ductArr[idx] != 0 ? 0.96f : permArr[idx];
            float pB;
            float s = 0f;
            int nIdx;
            nIdx = x > 0 ? idx - 1 : idx;
            pB = ductArr[nIdx] != 0 ? 0.96f : permArr[nIdx];
            s += pA < pB ? pA : pB;
            nIdx = x + 1 < width ? idx + 1 : idx;
            pB = ductArr[nIdx] != 0 ? 0.96f : permArr[nIdx];
            s += pA < pB ? pA : pB;
            nIdx = z > 0 ? idx - width : idx;
            pB = ductArr[nIdx] != 0 ? 0.96f : permArr[nIdx];
            s += pA < pB ? pA : pB;
            nIdx = z + 1 < height ? idx + width : idx;
            pB = ductArr[nIdx] != 0 ? 0.96f : permArr[nIdx];
            s += pA < pB ? pA : pB;
            return s;
        }

        private float EffectiveConductivity(int idxA, int idxB)
        {
            float pA = DuctMask[idxA] != 0 ? 0.96f : Permeability[idxA];
            float pB = DuctMask[idxB] != 0 ? 0.96f : Permeability[idxB];
            return pA < pB ? pA : pB;
        }

        private float OpenNeighborConductivitySum(int idx)
        {
            int x = idx % Width;
            int z = idx / Width;
            float s = 0f;
            s += EffectiveConductivity(idx, x > 0 ? idx - 1 : idx);
            s += EffectiveConductivity(idx, x + 1 < Width ? idx + 1 : idx);
            s += EffectiveConductivity(idx, z > 0 ? idx - Width : idx);
            s += EffectiveConductivity(idx, z + 1 < Height ? idx + Width : idx);
            return s;
        }

        private static float StepImpurityConservative(
            float[] src,
            int idx, int idxL, int idxR, int idxD, int idxU,
            float cL, float cR, float cD, float cU,
            float rawUL, float rawUR, float rawVD, float rawVU,
            float advScale,
            float diffRate,
            float decay)
        {
            float val = src[idx];
            float diff =
                cL * diffRate * (src[idxL] - val) +
                cR * diffRate * (src[idxR] - val) +
                cD * diffRate * (src[idxD] - val) +
                cU * diffRate * (src[idxU] - val);

            float uL = rawUL * cL;
            float uR = rawUR * cR;
            float vD = rawVD * cD;
            float vU = rawVU * cU;

            float inL = uL > 0f ? uL * src[idxL] : 0f;
            float inR = uR < 0f ? (-uR) * src[idxR] : 0f;
            float inD = vD > 0f ? vD * src[idxD] : 0f;
            float inU = vU < 0f ? (-vU) * src[idxU] : 0f;
            float fluxIn = inL + inR + inD + inU;

            float outRate =
                (uL < 0f ? (-uL) : 0f) +
                (uR > 0f ? uR : 0f) +
                (vD < 0f ? (-vD) : 0f) +
                (vU > 0f ? vU : 0f);

            float fluxOut = Mathf.Min(val * 0.85f, outRate * val * advScale);
            float adv = fluxIn * advScale - fluxOut;

            float next = (val + diff + adv) * (1f - decay);
            return next < 0.0001f ? 0f : next;
        }

        private static void ClampSpeed(ref float vx, ref float vz, float maxSpeed)
        {
            float sq = vx * vx + vz * vz;
            float maxSq = maxSpeed * maxSpeed;
            if (sq > maxSq && sq > 1e-8f)
            {
                float inv = maxSpeed / Mathf.Sqrt(sq);
                vx *= inv;
                vz *= inv;
            }
        }

        public byte[] ExportQuantizedDensityBytes(int stride = 2)
        {
            stride = Mathf.Max(1, stride);
            int qw = (Width + stride - 1) / stride;
            int qh = (Height + stride - 1) / stride;
            byte[] data = new byte[qw * qh];
            float[] src = ReadDensity;
            int k = 0;
            for (int qz = 0; qz < qh; qz++)
            {
                int z = Mathf.Min(Height - 1, qz * stride);
                for (int qx = 0; qx < qw; qx++)
                {
                    int x = Mathf.Min(Width - 1, qx * stride);
                    float v = Mathf.Clamp01(src[z * Width + x] / MaxDensity);
                    data[k++] = (byte)Mathf.RoundToInt(v * 255f);
                }
            }
            return data;
        }

        public void ImportQuantizedDensityBytes(byte[] data, int stride = 2)
        {
            if (data == null || data.Length == 0) return;
            stride = Mathf.Max(1, stride);
            int qw = (Width + stride - 1) / stride;
            int qh = (Height + stride - 1) / stride;
            if (data.Length != qw * qh) return;

            for (int z = 0; z < Height; z++)
            {
                int qz = Mathf.Min(qh - 1, z / stride);
                for (int x = 0; x < Width; x++)
                {
                    int qx = Mathf.Min(qw - 1, x / stride);
                    float rho = (data[qz * qw + qx] / 255f) * MaxDensity;
                    int idx = z * Width + x;
                    densityBuf[0][idx] = rho;
                    densityBuf[1][idx] = rho;
                }
            }
        }
    }
}
