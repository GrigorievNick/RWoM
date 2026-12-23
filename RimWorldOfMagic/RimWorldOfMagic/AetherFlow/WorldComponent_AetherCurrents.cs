using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public enum AetherFrontKind : byte
    {
        None = 0,
        Surge = 1,          // High-density Aether Crest (Mana Surge)
        Drain = 2,          // Low-density Aether Hollow (Mana Drain)
        Storm = 3,          // Rotating Arcane Cyclone (Mana Storm + Wild Surge)
        ImpurityPlume = 4   // Drifting Necrotic / Void / Anima front
    }

    public struct WorldAetherSample
    {
        public float BaseLeylineStrength;      // 0..1.6f (>= 1.12f = Confluence Node)
        public float EffectiveDensity;         // 0.10f..2.80f (1.0f = 100% baseline)
        public Vector2 LocalWind2D;            // Projected (east -> x, north -> z) viscous drift speed
        public Vector3 SphereTangent3D;        // Unit-sphere tangent velocity for 3D globe streamlines
        public AetherFrontKind DominantFront;
        public int DominantImpuritySlot;       // -1 or 0..3
        public float DominantImpurityStrength; // 0..1f
        public bool IsConfluence => BaseLeylineStrength >= 1.12f;
        public bool IsDeadZone => BaseLeylineStrength <= 0.28f;
    }

    public sealed class AetherFrontSystem : IExposable
    {
        public int Id;
        public AetherFrontKind Kind;
        public Vector3 CenterDir = Vector3.up;      // Unit vector on planet sphere
        public Vector3 DriftAxis = Vector3.forward; // Rotation axis on sphere
        public float AngularSpeedRadPerHour = 0.018f;
        public float RadiusRad = 0.26f;             // Angular radius on unit sphere (~15 deg)
        public float Intensity = 0.65f;             // Density delta or storm amplitude
        public int ImpuritySlot = -1;
        public float ImpurityStrength = 0f;
        public int SpawnTick;
        public int ExpiryTick;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Id, "id", 0);
            Scribe_Values.Look(ref Kind, "kind", AetherFrontKind.Surge);
            Scribe_Values.Look(ref CenterDir, "center", Vector3.up);
            Scribe_Values.Look(ref DriftAxis, "axis", Vector3.forward);
            Scribe_Values.Look(ref AngularSpeedRadPerHour, "angSpeed", 0.018f);
            Scribe_Values.Look(ref RadiusRad, "radius", 0.26f);
            Scribe_Values.Look(ref Intensity, "intensity", 0.65f);
            Scribe_Values.Look(ref ImpuritySlot, "impSlot", -1);
            Scribe_Values.Look(ref ImpurityStrength, "impStr", 0f);
            Scribe_Values.Look(ref SpawnTick, "spawnTick", 0);
            Scribe_Values.Look(ref ExpiryTick, "expiryTick", 0);
        }

        public Vector3 DirectionAtOffsetTicks(int ticksOffset)
        {
            if (ticksOffset == 0 || Mathf.Abs(AngularSpeedRadPerHour) < 1e-6f)
                return CenterDir.normalized;
            float hours = ticksOffset / 2500f;
            float angleDeg = (AngularSpeedRadPerHour * hours) * Mathf.Rad2Deg;
            Vector3 axis = DriftAxis.sqrMagnitude > 1e-6f ? DriftAxis.normalized : Vector3.up;
            return (Quaternion.AngleAxis(angleDeg, axis) * CenterDir).normalized;
        }
    }

    public struct LeylineBelt
    {
        public Vector3 Normal;
        public float WaveFreq;
        public float WaveAmp;
        public float Phase;
        public float WidthRad;
        public float FlowSpeed;
    }

    /// <summary>
    /// Global planetary Leyline topography + moving barometric Aether Fronts &amp; Arcane Cyclones.
    /// Zero-bloat analytical spherical field + compact front list (Save Diet compliant).
    /// </summary>
    public sealed class WorldComponent_AetherCurrents : WorldComponent
    {
        private const int StepIntervalTicks = 250; // Smooth ~4-minute planetary advection steps
        private const int TargetActiveFronts = 9;

        private List<AetherFrontSystem> activeFronts = new List<AetherFrontSystem>();
        private int nextFrontId = 1;
        private int lastSteppedTick = -1;
        private int lastForecastAlertTick = -99999;

        private LeylineBelt[] cachedBelts;
        private int cachedBeltSeed = int.MinValue;
        private int presentationVersion;

        // UI state for World Forecast Preview slider (0..72 hours ahead when Astrolabe/Observatory is active)
        public static int ForecastLeadHours { get; set; }

        public int PresentationVersion => presentationVersion;
        public IReadOnlyList<AetherFrontSystem> ActiveFronts => activeFronts;

        public WorldComponent_AetherCurrents(World world) : base(world)
        {
        }

        public static WorldComponent_AetherCurrents Current =>
            Find.World?.components != null ? Find.World.GetComponent<WorldComponent_AetherCurrents>() : null;

        public override void FinalizeInit(bool fromLoad)
        {
            base.FinalizeInit(fromLoad);
            EnsureBelts();
            int now = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
            if (!fromLoad && activeFronts.Count == 0)
            {
                SeedInitialFronts(now);
            }
            else
            {
                PurgeAndRefillPlayableFronts(now);
            }
            presentationVersion++;
        }

        public bool TryGetPlayableCap(out Vector3 capCenter, out float capAngleDeg)
        {
            PlanetLayer surface = world?.grid?.Surface;
            if (surface != null && surface.ViewAngle > 0.5f && surface.ViewCenter.sqrMagnitude > 0.25f)
            {
                capCenter = surface.ViewCenter.normalized;
                capAngleDeg = Mathf.Clamp(surface.ViewAngle, 4f, 180f);
                return capAngleDeg < 179.5f;
            }

            if (world?.grid != null && world.grid.SurfaceViewAngle > 0.5f && world.grid.SurfaceViewCenter.sqrMagnitude > 0.25f)
            {
                capCenter = world.grid.SurfaceViewCenter.normalized;
                capAngleDeg = Mathf.Clamp(world.grid.SurfaceViewAngle, 4f, 180f);
                return capAngleDeg < 179.5f;
            }

            if (world?.info != null && world.info.planetCoverage > 0.01f && world.info.planetCoverage < 0.999f)
            {
                capAngleDeg = Mathf.Clamp(world.info.planetCoverage * 180f, 4f, 180f);
                float tilt = capAngleDeg > 45f ? Mathf.Max(90f - capAngleDeg, 0f) : 45f;
                capCenter = (Quaternion.AngleAxis(tilt, Vector3.right) * Vector3.back).normalized;
                return capAngleDeg < 179.5f;
            }

            capCenter = Vector3.back;
            capAngleDeg = 180f;
            return false;
        }

        public bool IsDirectionInPlayableWorld(Vector3 unitDir, float marginDeg = 0.75f)
        {
            if (unitDir.sqrMagnitude < 1e-5f) return false;
            if (!TryGetPlayableCap(out Vector3 capCenter, out float capAngleDeg))
                return true;
            return Vector3.Angle(capCenter, unitDir.normalized) <= (capAngleDeg + marginDeg);
        }

        public int GetTargetActiveFrontCount()
        {
            if (!TryGetPlayableCap(out _, out float capAngleDeg))
                return TargetActiveFronts;
            if (capAngleDeg < 22f) return 4;   // 5% tiny dev world
            if (capAngleDeg <= 65f) return 6;  // 30% standard world (all 6 strictly on playable continent!)
            if (capAngleDeg <= 115f) return 8; // 50% world
            return TargetActiveFronts;
        }

        public int PurgeAndRefillPlayableFronts(int now)
        {
            EnsureBelts();
            activeFronts ??= new List<AetherFrontSystem>();
            bool hasCap = TryGetPlayableCap(out _, out float capAngleDeg);
            float maxAllowedRadiusRad = hasCap
                ? Mathf.Clamp(capAngleDeg * Mathf.Deg2Rad * 0.36f, 0.055f, 0.32f)
                : 0.36f;

            int purged = 0;
            for (int i = activeFronts.Count - 1; i >= 0; i--)
            {
                var f = activeFronts[i];
                if (f == null
                    || (f.ExpiryTick > 0 && now >= f.ExpiryTick)
                    || !IsDirectionInPlayableWorld(f.CenterDir, marginDeg: 0.75f))
                {
                    activeFronts.RemoveAt(i);
                    purged++;
                    continue;
                }
                if (hasCap && f.RadiusRad > maxAllowedRadiusRad)
                    f.RadiusRad = maxAllowedRadiusRad;
                if (Mathf.Abs(f.AngularSpeedRadPerHour) < 0.016f)
                    f.AngularSpeedRadPerHour = 0.022f * Mathf.Sign(f.AngularSpeedRadPerHour == 0f ? 1f : f.AngularSpeedRadPerHour);
            }

            int targetCount = GetTargetActiveFrontCount();
            int salt = 0;
            while (activeFronts.Count < targetCount && salt < 16)
            {
                SpawnRandomFront(now, activeFronts.Count + (salt++) * 13);
            }

            if (purged > 0)
                presentationVersion++;
            return purged;
        }

        public override void WorldComponentTick()
        {
            if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.enableAetherFlow)
                return;

            int now = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
            if (lastSteppedTick >= 0 && now - lastSteppedTick < StepIntervalTicks)
                return;

            int elapsed = lastSteppedTick < 0 ? StepIntervalTicks : Mathf.Max(1, now - lastSteppedTick);
            lastSteppedTick = now;
            AdvanceGlobalFronts(now, elapsed);
        }

        public void AdvanceGlobalFronts(int now, int elapsedTicks)
        {
            EnsureBelts();
            if (activeFronts == null) activeFronts = new List<AetherFrontSystem>();

            for (int i = activeFronts.Count - 1; i >= 0; i--)
            {
                var f = activeFronts[i];
                if (f == null || (f.ExpiryTick > 0 && now >= f.ExpiryTick))
                {
                    activeFronts.RemoveAt(i);
                    continue;
                }
                f.CenterDir = f.DirectionAtOffsetTicks(elapsedTicks);

                // Retire fronts as soon as they exit the generated playable world map so they never wander in the dark void!
                if (!IsDirectionInPlayableWorld(f.CenterDir, marginDeg: 1.25f))
                {
                    activeFronts.RemoveAt(i);
                    continue;
                }

                // Gently steer drift axis toward local leyline stream so fronts ride the planetary currents!
                Vector3 leyVel = EvaluateBaseLeylineVelocity(f.CenterDir, out _);
                if (leyVel.sqrMagnitude > 1e-5f)
                {
                    Vector3 desiredAxis = Vector3.Cross(f.CenterDir, leyVel.normalized);
                    if (desiredAxis.sqrMagnitude > 1e-5f)
                        f.DriftAxis = Vector3.Slerp(f.DriftAxis.normalized, desiredAxis.normalized, 0.18f).normalized;
                }
            }

            int targetCount = GetTargetActiveFrontCount();
            int spawnGuard = 0;
            while (activeFronts.Count < targetCount && spawnGuard++ < 16)
            {
                SpawnRandomFront(now, activeFronts.Count + spawnGuard * 17);
            }

            presentationVersion++;
            CheckAstrolabeEarlyWarning(now);
        }

        public void InjectRegionalPerturbation(PlanetTile tile, AetherFrontKind kind, float intensity, int impuritySlot, float impurityStrength, int durationTicks = 90000)
        {
            if (!tile.Valid || world?.grid == null) return;
            Vector3 dir = world.grid.GetTileCenter(tile).normalized;
            if (dir.sqrMagnitude < 0.5f) return;
            EnsureBelts();
            Vector3 leyVel = EvaluateBaseLeylineVelocity(dir, out _);
            Vector3 axis = Vector3.Cross(dir, leyVel.sqrMagnitude > 1e-5f ? leyVel.normalized : Vector3.right);
            if (axis.sqrMagnitude < 1e-5f) axis = Vector3.up;

            int now = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
            activeFronts.Add(new AetherFrontSystem
            {
                Id = nextFrontId++,
                Kind = kind,
                CenterDir = dir,
                DriftAxis = axis.normalized,
                AngularSpeedRadPerHour = 0.014f,
                RadiusRad = 0.19f,
                Intensity = Mathf.Clamp(intensity, 0.15f, 1.40f),
                ImpuritySlot = impuritySlot,
                ImpurityStrength = Mathf.Clamp01(impurityStrength),
                SpawnTick = now,
                ExpiryTick = now + Mathf.Max(15000, durationTicks)
            });
            presentationVersion++;
        }

        public const float OrbitDensityMultiplier = 0.32f;
        public const float OrbitWindMultiplier = 0.55f;
        public const float OrbitImpurityMultiplier = 0.45f;
        public const float OrbitMinDensity = 0.08f;
        public const float OrbitMaxDensity = 0.58f;

        public static bool IsOrbitLayer(PlanetLayer layer)
        {
            try { return layer?.Def?.isSpace == true; }
            catch { return false; }
        }

        public static bool IsOrbitTile(PlanetTile tile)
        {
            try { return tile.Valid && tile.LayerDef?.isSpace == true; }
            catch { return false; }
        }

        public static WorldAetherSample ApplyOrbitAttenuation(WorldAetherSample s)
        {
            s.BaseLeylineStrength *= OrbitDensityMultiplier;
            s.EffectiveDensity = Mathf.Clamp(s.EffectiveDensity * OrbitDensityMultiplier, OrbitMinDensity, OrbitMaxDensity);
            s.LocalWind2D *= OrbitWindMultiplier;
            s.SphereTangent3D *= OrbitWindMultiplier;
            s.DominantImpurityStrength *= OrbitImpurityMultiplier;
            if (s.DominantImpurityStrength < 0.06f)
                s.DominantImpuritySlot = -1;
            // Orbital exosphere currents stay below 1.12f, so IsConfluence is naturally false.
            return s;
        }

        public WorldAetherSample SampleTile(PlanetTile tile, int ticksAhead = 0)
        {
            if (!tile.Valid || world?.grid == null)
                return DefaultSample();

            Vector3 center = world.grid.GetTileCenter(tile);
            if (center.sqrMagnitude < 1e-4f)
                return DefaultSample();

            if (IsOrbitTile(tile))
                return ApplyOrbitAttenuation(SampleDirection(center.normalized, ticksAhead));

            float biomeOffset = 0f;
            try
            {
                Tile wsTile = world.grid[tile];
                if (wsTile?.PrimaryBiome != null)
                {
                    string bn = wsTile.PrimaryBiome.defName ?? string.Empty;
                    if (wsTile.PrimaryBiome.inVacuum) biomeOffset -= 0.35f;
                    else if (bn.IndexOf("TemperateForest", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("Tropical", StringComparison.OrdinalIgnoreCase) >= 0)
                        biomeOffset += 0.08f;
                    else if (bn.IndexOf("IceSheet", StringComparison.OrdinalIgnoreCase) >= 0 || bn.IndexOf("ExtremeDesert", StringComparison.OrdinalIgnoreCase) >= 0)
                        biomeOffset -= 0.10f;
                }
                if (wsTile != null && wsTile.hilliness >= Hilliness.LargeHills)
                    biomeOffset += 0.06f; // Magicyte-bearing mountain roots conduct planetary aether
            }
            catch
            {
            }

            return SampleDirection(center.normalized, ticksAhead, biomeOffset);
        }

        public WorldAetherSample SampleDirection(Vector3 unitDir, int ticksAhead = 0, float biomeOffset = 0f)
        {
            EnsureBelts();
            unitDir = unitDir.sqrMagnitude > 1e-5f ? unitDir.normalized : Vector3.up;

            int now = (Verse.Current.Game?.tickManager?.TicksGame ?? 0) + ticksAhead;
            Vector3 tangentVel = EvaluateBaseLeylineVelocity(unitDir, out float leyStrength, now);
            float density = Mathf.Clamp(0.62f + leyStrength * 0.58f + biomeOffset, 0.25f, 1.95f);

            AetherFrontKind domFront = AetherFrontKind.None;
            float domFrontWeight = 0.08f;
            int domImpSlot = -1;
            float domImpStr = 0f;

            if (activeFronts != null)
            {
                for (int i = 0; i < activeFronts.Count; i++)
                {
                    var f = activeFronts[i];
                    if (f == null) continue;
                    if (f.ExpiryTick > 0 && now >= f.ExpiryTick && ticksAhead > 0) continue;

                    Vector3 fDir = f.DirectionAtOffsetTicks(ticksAhead);
                    float dot = Mathf.Clamp(Vector3.Dot(unitDir, fDir), -1f, 1f);
                    float angDist = Mathf.Acos(dot);
                    float windReach = Mathf.Max(0.05f, f.RadiusRad * 1.35f);
                    if (angDist >= windReach) continue;

                    // Outer barometric wind circulation reaches 1.35x front radius so passing fronts rotate regional winds!
                    float tw = 1f - (angDist / windReach);
                    float windBell = tw * tw * (3f - 2f * tw) * Mathf.Clamp(f.Intensity, 0.35f, 1.15f);
                    Vector3 radial = Vector3.ProjectOnPlane(unitDir - fDir, unitDir);
                    bool hasRadial = radial.sqrMagnitude > 1e-6f;
                    Vector3 radialDir = hasRadial ? radial.normalized : Vector3.zero;
                    Vector3 swirl = hasRadial ? Vector3.Cross(unitDir, radialDir) : Vector3.zero;

                    switch (f.Kind)
                    {
                        case AetherFrontKind.Storm:
                            if (hasRadial)
                                tangentVel += swirl * (windBell * 0.65f) - radialDir * (windBell * 0.18f);
                            break;
                        case AetherFrontKind.Surge:
                            // High-pressure anticyclonic outward breeze + gentle ridge rotation
                            if (hasRadial)
                                tangentVel += radialDir * (windBell * 0.28f) - swirl * (windBell * 0.20f);
                            break;
                        case AetherFrontKind.Drain:
                            // Low-pressure sink drawing ambient currents inward toward the hollow
                            if (hasRadial)
                                tangentVel += -radialDir * (windBell * 0.32f) + swirl * (windBell * 0.15f);
                            break;
                        case AetherFrontKind.ImpurityPlume:
                            Vector3 plumeDrift = Vector3.Cross(f.DriftAxis, fDir);
                            if (plumeDrift.sqrMagnitude > 1e-6f)
                                tangentVel += Vector3.ProjectOnPlane(plumeDrift.normalized * Mathf.Sign(f.AngularSpeedRadPerHour), unitDir) * (windBell * 0.24f);
                            break;
                    }

                    if (angDist >= f.RadiusRad) continue;

                    float t = 1f - (angDist / Mathf.Max(0.04f, f.RadiusRad));
                    float bell = t * t * (3f - 2f * t); // Smoothstep bell profile
                    float w = bell * f.Intensity;

                    switch (f.Kind)
                    {
                        case AetherFrontKind.Surge:
                            density += w * 0.85f;
                            break;
                        case AetherFrontKind.Drain:
                            density -= w * 0.72f;
                            break;
                        case AetherFrontKind.Storm:
                            density += w * 0.55f;
                            if (bell * 0.65f > domImpStr)
                            {
                                domImpSlot = TMAetherImpurityRegistry.SlotWildSurge;
                                domImpStr = Mathf.Clamp01(bell * 0.65f);
                            }
                            break;
                        case AetherFrontKind.ImpurityPlume:
                            if (f.ImpuritySlot >= 0 && bell * f.ImpurityStrength > domImpStr)
                            {
                                domImpSlot = f.ImpuritySlot;
                                domImpStr = Mathf.Clamp01(bell * f.ImpurityStrength);
                            }
                            break;
                    }

                    if (w > domFrontWeight)
                    {
                        domFrontWeight = w;
                        domFront = f.Kind;
                    }
                }
            }

            // Keep open-plain planetary leyline + Surge front density safely below the 215% Arcane Overload pain threshold
            // while allowing peak Surge veins (~200-206%) to naturally nucleate Wild Mana Crystal Blooms!
            density = Mathf.Clamp(density, 0.12f, 2.06f);

            // Project 3D spherical tangent velocity onto local map (East -> X, North -> Z) frame
            Vector3 north = Vector3.ProjectOnPlane(Vector3.up, unitDir);
            if (north.sqrMagnitude < 1e-5f)
                north = Vector3.ProjectOnPlane(Vector3.forward, unitDir);
            north.Normalize();
            Vector3 east = Vector3.Cross(north, unitDir).normalized;

            float vx = Vector3.Dot(tangentVel, east);
            float vz = Vector3.Dot(tangentVel, north);

            return new WorldAetherSample
            {
                BaseLeylineStrength = leyStrength,
                EffectiveDensity = density,
                LocalWind2D = new Vector2(vx, vz),
                SphereTangent3D = tangentVel,
                DominantFront = domFront,
                DominantImpuritySlot = domImpSlot,
                DominantImpurityStrength = domImpStr
            };
        }

        public static bool HasAstrolabeForecast(out Building provider)
        {
            provider = null;
            if (Verse.Current.ProgramState != ProgramState.Playing || Find.Maps == null) return false;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map m = Find.Maps[i];
                var comp = m?.GetComponent<MapComponent_AetherFlow>();
                if (comp != null && comp.TryGetActiveAstrolabeOrObservatory(out provider))
                    return true;
            }
            return false;
        }

        private void CheckAstrolabeEarlyWarning(int now)
        {
            if (now - lastForecastAlertTick < 30000) return; // At most once per 12h
            if (!HasAstrolabeForecast(out Building astrolabe) || astrolabe?.Map == null) return;

            PlanetTile homeTile = astrolabe.Map.Tile;
            if (!homeTile.Valid) return;

            WorldAetherSample nowSample = SampleTile(homeTile, 0);
            if (nowSample.DominantFront == AetherFrontKind.Storm || nowSample.DominantFront == AetherFrontKind.Drain)
                return;

            // Look 24 hours ahead (60,000 ticks)
            WorldAetherSample ahead = SampleTile(homeTile, 60000);
            if (ahead.DominantFront == AetherFrontKind.Storm || ahead.DominantFront == AetherFrontKind.Drain)
            {
                lastForecastAlertTick = now;
                string kindLabel = ahead.DominantFront == AetherFrontKind.Storm
                    ? "TM_AetherFront_Storm".TranslateSimple()
                    : "TM_AetherFront_Drain".TranslateSimple();
                Messages.Message(
                    "TM_AetherAstrolabeEarlyWarning".Translate(astrolabe.LabelCap, kindLabel),
                    new LookTargets(astrolabe),
                    MessageTypeDefOf.CautionInput,
                    historical: false);
            }
        }

        private Vector3 EvaluateBaseLeylineVelocity(Vector3 unitDir, out float totalStrength, int effectiveTicks = -1)
        {
            EnsureBelts();
            int tickVal = effectiveTicks >= 0 ? effectiveTicks : (Verse.Current.Game?.tickManager?.TicksGame ?? 0);
            float days = tickVal / 60000f;

            Vector3 vel = Vector3.zero;
            float sum = 0f;
            int activeBeltsOnTile = 0;

            for (int i = 0; i < cachedBelts.Length; i++)
            {
                ref readonly LeylineBelt b = ref cachedBelts[i];
                // Build orthonormal basis in belt's plane for travelling Rossby-wave harmonic meander!
                Vector3 refUp = Mathf.Abs(Vector3.Dot(b.Normal, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
                Vector3 u = Vector3.Cross(b.Normal, refUp).normalized;
                Vector3 v = Vector3.Cross(b.Normal, u).normalized;

                float lon = Mathf.Atan2(Vector3.Dot(unitDir, v), Vector3.Dot(unitDir, u));
                float latFromBelt = Mathf.Asin(Mathf.Clamp(Vector3.Dot(unitDir, b.Normal), -1f, 1f));

                float dynPhase = b.Phase + days * b.FlowSpeed * 3.4f;
                float rossbyFreq = b.WaveFreq + 1f;
                float rossbyPhase = -days * 1.55f + b.Phase * 0.7f;
                float meander = Mathf.Sin(lon * b.WaveFreq + dynPhase) * b.WaveAmp
                    + 0.075f * Mathf.Sin(lon * rossbyFreq + rossbyPhase);
                float meanderSlope = Mathf.Cos(lon * b.WaveFreq + dynPhase) * (b.WaveAmp * b.WaveFreq)
                    + 0.075f * rossbyFreq * Mathf.Cos(lon * rossbyFreq + rossbyPhase);

                float dist = Mathf.Abs(latFromBelt - meander);
                Vector3 baseTangent = Vector3.Cross(b.Normal, unitDir);
                Vector3 latTangent = Vector3.ProjectOnPlane(b.Normal, unitDir);
                Vector3 curvedTangent = Vector3.zero;
                if (baseTangent.sqrMagnitude > 1e-6f)
                {
                    float flowSign = Mathf.Sign(b.FlowSpeed);
                    Vector3 alongDir = baseTangent.normalized * flowSign;
                    Vector3 acrossDir = latTangent.sqrMagnitude > 1e-6f ? latTangent.normalized : Vector3.zero;
                    curvedTangent = (alongDir + acrossDir * (Mathf.Clamp(meanderSlope, -0.65f, 0.65f) * flowSign)).normalized;
                }

                float speedAbs = Mathf.Abs(b.FlowSpeed);
                if (dist < b.WidthRad)
                {
                    float t = 1f - (dist / b.WidthRad);
                    float ridge = t * t * (3f - 2f * t);
                    sum += ridge * 0.82f;
                    if (ridge > 0.35f) activeBeltsOnTile++;

                    if (curvedTangent.sqrMagnitude > 1e-6f)
                        vel += curvedTangent * (speedAbs * (0.45f + 0.75f * ridge));
                }
                else
                {
                    // Wide Gaussian outer skirt so neighbouring regions feel clear directional leyline trade winds
                    float skirt = Mathf.Exp(-(dist - b.WidthRad) * 2.4f);
                    sum += skirt * 0.14f;
                    if (curvedTangent.sqrMagnitude > 1e-6f)
                        vel += curvedTangent * (speedAbs * (0.14f + 0.32f * skirt));
                }
            }

            // Planetary Coriolis trade-drift baseline so open regions never stall at 0.01 c/s stagnant calm
            Vector3 zonal = Vector3.Cross(Vector3.up, unitDir);
            if (zonal.sqrMagnitude < 1e-4f)
                zonal = Vector3.Cross(Vector3.right, unitDir);
            float latBand = Mathf.Cos(unitDir.y * Mathf.PI * 1.35f);
            vel += zonal.normalized * (0.14f * (Mathf.Abs(latBand) < 0.25f ? Mathf.Sign(latBand + 0.01f) * 0.45f : latBand));

            // Guarantee a perceptible living breeze everywhere outside an exact cyclone eye cancellation
            float mag = vel.magnitude;
            if (mag < 0.15f)
            {
                Vector3 fallbackDir = mag > 1e-4f ? (vel / mag) : zonal.normalized;
                vel = fallbackDir * Mathf.Lerp(0.15f, 0.22f, Mathf.Clamp01(sum));
            }

            // Confluence bonus where 2+ planetary leylines cross!
            if (activeBeltsOnTile >= 2)
                sum += 0.34f * (activeBeltsOnTile - 1);

            totalStrength = Mathf.Clamp(sum, 0.10f, 1.70f);
            return vel;
        }

        private void EnsureBelts()
        {
            int seed = world?.info != null ? GenText.StableStringHash(world.info.seedString ?? "rwom") ^ world.info.Seed : 1337;
            if (cachedBelts != null && cachedBeltSeed == seed) return;
            cachedBeltSeed = seed;

            Rand.PushState(seed ^ 0x5A17E31);
            try
            {
                cachedBelts = new LeylineBelt[4];
                for (int i = 0; i < cachedBelts.Length; i++)
                {
                    Vector3 n = new Vector3(
                        Rand.Range(-1f, 1f),
                        Rand.Range(-0.85f, 0.85f),
                        Rand.Range(-1f, 1f));
                    if (n.sqrMagnitude < 1e-3f) n = Vector3.up;
                    cachedBelts[i] = new LeylineBelt
                    {
                        Normal = n.normalized,
                        WaveFreq = Rand.Range(2, 5),
                        WaveAmp = Rand.Range(0.08f, 0.17f),
                        Phase = Rand.Range(0f, Mathf.PI * 2f),
                        WidthRad = Rand.Range(0.22f, 0.34f),
                        FlowSpeed = Rand.Range(0.24f, 0.40f) * (i % 2 == 0 ? 1f : -1f)
                    };
                }
            }
            finally
            {
                Rand.PopState();
            }
        }

        private void SeedInitialFronts(int now)
        {
            int seed = (cachedBeltSeed ^ 0x2F91C3) + now;
            int targetCount = GetTargetActiveFrontCount();
            Rand.PushState(seed);
            try
            {
                for (int i = 0; i < targetCount; i++)
                {
                    SpawnRandomFront(now, i);
                }
            }
            finally
            {
                Rand.PopState();
            }
        }

        private static Vector3 SampleUniformSphericalCap(Vector3 capCenter, float maxAngleDeg)
        {
            if (maxAngleDeg >= 179.5f)
            {
                Vector3 full = Rand.UnitVector3;
                return full.sqrMagnitude > 0.25f ? full.normalized : Vector3.forward;
            }

            float cosMax = Mathf.Cos(Mathf.Clamp(maxAngleDeg, 1f, 179.5f) * Mathf.Deg2Rad);
            float cosTheta = Mathf.Lerp(cosMax, 1f, Rand.Value);
            float sinTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - cosTheta * cosTheta));
            float phi = Rand.Value * Mathf.PI * 2f;

            Vector3 refAxis = Mathf.Abs(Vector3.Dot(capCenter, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 u = Vector3.Cross(capCenter, refAxis).normalized;
            Vector3 v = Vector3.Cross(capCenter, u).normalized;
            return (capCenter * cosTheta + (u * Mathf.Cos(phi) + v * Mathf.Sin(phi)) * sinTheta).normalized;
        }

        private Vector3 PickPlayableFrontSpawnDirection(bool hasCap, Vector3 capCenter, float capAngleDeg, float speedRadPerHour)
        {
            PlanetLayer surface = world?.grid?.Surface;
            int tileCount = surface != null ? surface.TilesCount : 0;
            float maxSpawnAngleDeg = hasCap ? Mathf.Max(2.5f, capAngleDeg * 0.85f) : 180f;

            Vector3 bestDir = hasCap ? capCenter : Vector3.forward;
            float bestScore = float.NegativeInfinity;

            for (int c = 0; c < 12; c++)
            {
                Vector3 cand;
                bool isLand = false;
                if (tileCount > 0)
                {
                    int tid = Rand.Range(0, tileCount);
                    PlanetTile pt = surface.PlanetTileForID(tid);
                    try
                    {
                        Tile wsTile = world.grid[pt];
                        string bn = wsTile?.PrimaryBiome?.defName;
                        isLand = !string.IsNullOrEmpty(bn) && bn != "Ocean" && bn != "Lake";
                    }
                    catch
                    {
                    }
                    cand = world.grid.GetTileCenter(pt);
                    cand = cand.sqrMagnitude > 1e-4f ? cand.normalized : capCenter;
                    if (hasCap)
                    {
                        float ang = Vector3.Angle(capCenter, cand);
                        if (ang > maxSpawnAngleDeg && ang > 1e-3f)
                            cand = Vector3.Slerp(capCenter, cand, maxSpawnAngleDeg / ang).normalized;
                    }
                }
                else
                {
                    cand = SampleUniformSphericalCap(capCenter, maxSpawnAngleDeg);
                }

                // Prefer inhabited land & upwind/interior positions whose +24h trajectory stays deep inside the playable map
                // AND maintains clean angular separation from already-active fronts!
                Vector3 leyVel = EvaluateBaseLeylineVelocity(cand, out _);
                Vector3 axis = Vector3.Cross(cand, leyVel.sqrMagnitude > 1e-5f ? leyVel.normalized : Vector3.up);
                Vector3 dir24h = axis.sqrMagnitude > 1e-5f
                    ? (Quaternion.AngleAxis((speedRadPerHour * 24f) * Mathf.Rad2Deg, axis.normalized) * cand).normalized
                    : cand;

                float score = isLand ? 0.95f : 0f;
                if (hasCap)
                {
                    float futureAngle = Vector3.Angle(capCenter, dir24h);
                    // Strong bonus if +24h position is still well within playable map
                    score += (capAngleDeg - futureAngle) * 0.045f;
                }

                if (activeFronts != null && activeFronts.Count > 0)
                {
                    float minSepRad = Mathf.PI;
                    for (int i = 0; i < activeFronts.Count; i++)
                    {
                        var existing = activeFronts[i];
                        if (existing == null) continue;
                        float sep = Mathf.Acos(Mathf.Clamp(Vector3.Dot(cand, existing.CenterDir), -1f, 1f));
                        if (sep < minSepRad) minSepRad = sep;
                    }
                    score += Mathf.Min(minSepRad, 0.75f) * 2.2f;
                }

                score += Rand.Range(-0.08f, 0.08f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                }
            }

            return bestDir.sqrMagnitude > 0.25f ? bestDir.normalized : capCenter;
        }

        private void SpawnRandomFront(int now, int salt)
        {
            EnsureBelts();
            Rand.PushState((cachedBeltSeed ^ (now * 31)) + salt * 7919 + nextFrontId);
            try
            {
                bool hasCap = TryGetPlayableCap(out Vector3 capCenter, out float capAngleDeg);
                float angularSpeed = Rand.Range(0.019f, 0.036f);
                if (hasCap && capAngleDeg < 60f)
                {
                    // Regional drift (~25-42 deg/day on 30% world) so fronts & cyclones visibly cross the continent over 2-3 days!
                    angularSpeed *= Mathf.Clamp(0.45f + capAngleDeg / 140f, 0.45f, 0.90f);
                }

                Vector3 dir = PickPlayableFrontSpawnDirection(hasCap, capCenter, capAngleDeg, angularSpeed);

                Vector3 leyVel = EvaluateBaseLeylineVelocity(dir, out _);
                Vector3 axis = Vector3.Cross(dir, leyVel.sqrMagnitude > 1e-5f ? leyVel.normalized : Vector3.up);
                if (axis.sqrMagnitude < 1e-5f) axis = Vector3.right;

                int stormCount = 0, surgeCount = 0, drainCount = 0;
                if (activeFronts != null)
                {
                    for (int i = 0; i < activeFronts.Count; i++)
                    {
                        var af = activeFronts[i];
                        if (af == null) continue;
                        if (af.Kind == AetherFrontKind.Storm) stormCount++;
                        else if (af.Kind == AetherFrontKind.Surge) surgeCount++;
                        else if (af.Kind == AetherFrontKind.Drain) drainCount++;
                    }
                }

                float roll = Rand.Value;
                AetherFrontKind kind;
                int impSlot = -1;
                float impStr = 0f;

                // Guarantee at least one active Arcane Cyclone (Storm) on the playable map once >= 2 fronts exist
                if (stormCount == 0 && activeFronts != null && activeFronts.Count >= 2)
                {
                    kind = AetherFrontKind.Storm;
                    impSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    impStr = 0.70f;
                }
                else if (roll < 0.34f && surgeCount < 3)
                {
                    kind = AetherFrontKind.Surge;
                    if (Rand.Chance(0.45f)) { impSlot = TMAetherImpurityRegistry.SlotAnimaGrace; impStr = 0.45f; }
                }
                else if (roll < 0.62f && drainCount < 2)
                {
                    kind = AetherFrontKind.Drain;
                }
                else if (roll < 0.84f)
                {
                    kind = AetherFrontKind.Storm;
                    impSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    impStr = 0.70f;
                }
                else
                {
                    kind = AetherFrontKind.ImpurityPlume;
                    impSlot = Rand.Chance(0.5f) ? TMAetherImpurityRegistry.SlotNecrotic : TMAetherImpurityRegistry.SlotVoidHaze;
                    impStr = 0.60f;
                }

                float minRadius = 0.20f;
                float maxRadius = 0.34f;
                if (hasCap)
                {
                    float capRad = capAngleDeg * Mathf.Deg2Rad;
                    minRadius = Mathf.Clamp(capRad * 0.19f, 0.045f, 0.19f);
                    maxRadius = Mathf.Clamp(capRad * 0.31f, 0.070f, 0.30f);
                }

                activeFronts.Add(new AetherFrontSystem
                {
                    Id = nextFrontId++,
                    Kind = kind,
                    CenterDir = dir,
                    DriftAxis = axis.normalized,
                    AngularSpeedRadPerHour = angularSpeed,
                    RadiusRad = Rand.Range(minRadius, maxRadius),
                    Intensity = Rand.Range(0.48f, 0.92f),
                    ImpuritySlot = impSlot,
                    ImpurityStrength = impStr,
                    SpawnTick = now,
                    ExpiryTick = now + Rand.Range(120000, 360000) // 2 to 6 in-game days
                });
            }
            finally
            {
                Rand.PopState();
            }
        }

        private static WorldAetherSample DefaultSample()
        {
            return new WorldAetherSample
            {
                BaseLeylineStrength = 0.65f,
                EffectiveDensity = 1.00f,
                LocalWind2D = new Vector2(0.12f, 0.06f),
                SphereTangent3D = new Vector3(0.12f, 0f, 0.06f),
                DominantFront = AetherFrontKind.None,
                DominantImpuritySlot = -1,
                DominantImpurityStrength = 0f
            };
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref activeFronts, "TM_aetherFronts", LookMode.Deep);
            Scribe_Values.Look(ref nextFrontId, "TM_nextAetherFrontId", 1);
            Scribe_Values.Look(ref lastSteppedTick, "TM_lastAetherStepTick", -1);
            Scribe_Values.Look(ref lastForecastAlertTick, "TM_lastAetherForecastAlert", -99999);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                activeFronts ??= new List<AetherFrontSystem>();
            }
        }
    }
}
