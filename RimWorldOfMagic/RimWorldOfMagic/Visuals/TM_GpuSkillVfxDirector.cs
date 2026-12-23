using System;
using System.Collections.Generic;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// 10 Distinct GPU Shader Impact / Hit Geometries rendered by TM_PlumeEruption.frag.glsl.
    /// Combined with deterministic per-spell symmetry, chirality, directional aim, and palette tuning
    /// so every RWoM spell has a recognizable, bespoke visual hit effect.
    /// </summary>
    public enum TM_GpuImpactMode
    {
        ExplosivePlume = 0,       // 3D Navier-Stokes rising mushroom plume + shockwave + smoke (Fireball, Meteor, Corpse Explosion)
        DirectionalBolt = 1,      // Anisotropic directional cleave/shatter cone along flight vector (Shadow Bolt, Firebolt, Icebolt, Shots)
        DimensionalRift = 2,      // Vertical/tilted void slit pinching shut at origin & slicing open at arrival (Shadow Step, Blink, Phase)
        SoulBindingHalo = 3,      // Counter-rotating Lissajous twin-soul rings + glowing heart-knots (Soul Bond, Brands, Mana Siphon, Empathy)
        NecroCryptAwaken = 4,     // Etched necromantic star-polygon seal + upward-spiraling corpse soul-wisps (Raise Undead, Consume Corpse)
        RadiantLotusBloom = 5,    // Unfolding sacred lotus petals + rising golden/emerald light motes (Heal, Purify, Regenerate, Medigel, Balm)
        SummonPortalGate = 6,     // Double rotating geometric rune cogs + vertical materialization curtain (Summon Demon/Elemental/Minion/Totem)
        CrystalEarthSpikes = 7,   // Faceted radial crystal/stone/thorn spires erupting outward (Snap Freeze, Encase, Briar Patch, Earthen Hammer)
        TemporalSonicRipple = 8,  // Concentric clockwork / acoustic / psionic standing-wave rings & dial hands (Time Mark, Recall, Hymns)
        ContractingHexClaw = 9,   // Inward-clamping curved thorn/curse talons + boiling miasma pool (Death Mark, Atrophy, Ignite, Poison, Scorn)
        HighVoltageLichtenberg = 10, // Piecewise-angular radial Lichtenberg ground lightning spiderweb + dielectric flash (Lightning Bolt, Thunder)
        AbyssalFearShockwave = 11,   // Sweeping dark dread eclipse + jagged nightmare wraith-claw shockfront + glowing dread eyes (Wave of Fear)
        VerdantRainCanopy = 12,      // Slanted falling magical raindrop shafts + expanding puddle ripples + golden-green life spores (Fertile Rain)
        AuroraSkyCurtain = 13,       // Undulating celestial Aurora Borealis draperies (+twist) or synoptic wind-front streamlines (-twist)
        PhantomMirageShroud = 14,    // Dissolving mirage afterimage rings & crescent shadow-cloak folds (Invisibility, Blur, Shroud, Shapeshift, Possess)
        AlchemicalChiMandala = 15    // Sacred counter-rotating alchemy/meridian mandala + helical energy ribbons (Chi, Meditate, Transmutate, Enchant, Runes)
    }

    /// <summary>
    /// Continuous multi-second GPU Zone / Storm / Cloud / Portal / Dome modes rendered by TM_ArcaneSigil.frag.glsl.
    /// </summary>
    public enum TM_GpuZoneMode
    {
        ShieldDome = 4,              // Protective Hex / Psionic / Kinetic / Mana Shield Bubble
        SwirlingStormVortex = 5,     // Blizzard, Dirt Devil, Spirit Storm, Psionic Storm, Eye of the Storm, Lightning Cloud
        BillowingShroudCloud = 6,    // Smoke Cloud, Veil of Shadows, Toxic Poison Miasma, Necrotic Fog of Torment
        ChronoGravityDome = 7,       // Chronostatic Field, Accelerate Time, Attraction, Repulsion, Psychic Shock
        DimensionalPortalVortex = 8, // Wayfarer/Arcanist Portal, Scroll Portal, Elemental Rift, Active Magic Circle Ritual
        RadiantTotemNode = 9         // Spirit of Light, Shaman Totems, Sunlight Pillar, Arcane Power Node, Mana Mine, Pylon
    }

    public struct TM_SpellVisualSignature
    {
        public TM_GpuImpactMode Mode;
        public float Symmetry;
        public float Twist;
        public Color Primary;
        public Color Glow;
        public bool EmitBallisticEjecta;
        public float RadiusFactor;
        public float DurationFactor;
    }

    /// <summary>
    /// Universal & Spell-Individualized GPU Shader VFX Director for all RWoM Magic & Martial skills (RimWorld 1.7 Waylith).
    /// Respects the 3-tier setting:
    /// - Classic: no-op (existing sprite/texture pipeline runs unchanged).
    /// - Enhanced: smooth anti-aliased GPU shader pulses, wakes, beams, tethers, crescent arcs & bespoke spell hit shapes.
    /// - Ultra: full Navier-Stokes fluid plasma, pseudo-3D vortex plumes, LoS-occluded blasts, soul-wisps & GPU ballistic ejecta.
    /// </summary>
    public static class TM_GpuSkillVfxDirector
    {
        private const int MaxPlumes = 64;
        private const int MaxBeams = 48;
        private const int MaxArcs = 48;
        private const int MaxEjecta = 48;
        private const int MaxZones = 48;

        private sealed class ActivePlume
        {
            public Map Map;
            public Vector3 Center;
            public float Radius;
            public float Age;
            public float Duration;
            public TM_VisualSchool School;
            public TM_GpuImpactMode ImpactMode;
            public float DirRad;
            public float Symmetry;
            public float Twist;
            public Color Primary;
            public Color Glow;
            public float AlphaScale;
            public float Seed;
            public Mesh SightMesh; // Optional LoS-occluded mesh for large Ultra blasts; destroyed on expiry
        }

        private struct ActiveBeam
        {
            public Map Map;
            public Vector3 Start;
            public Vector3 End;
            public Thing TrackStart;
            public Thing TrackEnd;
            public float Age;
            public float HoldDuration;
            public float WidthScale;
            public float Mode; // 0 = lance/arc, 1 = 3D sky-pillar, 2 = ethereal braided soul/mana tether
            public TM_VisualSchool School;
            public int Rank;
            public Color Primary;
            public Color Glow;
            public float Seed;
        }

        private struct ActiveArc
        {
            public Map Map;
            public Vector3 Center;
            public Thing TrackCenter;
            public float Radius;
            public float AimRad;
            public float ArcSpan;
            public float Age;
            public float Duration;
            public Color Primary;
            public Color Glow;
            public float Seed;
        }

        private struct ActiveEjecta
        {
            public Map Map;
            public Vector3 Center;
            public float Age;
            public float Duration;
            public float Scale;
            public float GravityFactor;
            public TM_VisualSchool School;
            public Color Primary;
            public Color Glow;
            public int Seed;
        }

        private struct ActiveZone
        {
            public Map Map;
            public int KeyId;
            public Vector3 Center;
            public Thing TrackAnchor;
            public bool EndWhenAnchorVanishes;
            public float Radius;
            public float Age;
            public float Duration;
            public TM_GpuZoneMode Mode;
            public float SubRank;
            public Color Primary;
            public Color Glow;
            public float AlphaScale;
            public bool UnderPawns;
            public float TimeOffset;
        }

        private static readonly List<ActivePlume> Plumes = new List<ActivePlume>(32);
        private static readonly List<ActiveBeam> Beams = new List<ActiveBeam>(24);
        private static readonly List<ActiveArc> Arcs = new List<ActiveArc>(24);
        private static readonly List<ActiveEjecta> Ejecta = new List<ActiveEjecta>(24);
        private static readonly List<ActiveZone> Zones = new List<ActiveZone>(24);

        private static int lastCastPawnId = -1;
        private static int lastCastTick = -1;
        private static string lastCastDefName = string.Empty;

        private static int lastExplosionTick = -1;
        private static IntVec3 lastExplosionCell = IntVec3.Invalid;
        private static int explosionsInCurrentTick = 0;
        private static int lastSightOcclusionMeshTick = -999;

        private static int lastProjImpactTick = -1;
        private static int lastProjImpactId = -1;

        public static Vector3 SafeDrawPos(Thing t)
        {
            if (t == null) return Vector3.zero;
            if (t is Pawn p && p.Drawer?.tweener == null)
                return p.Position.ToVector3Shifted();
            try { return t.DrawPos; }
            catch { return t.Position.ToVector3Shifted(); }
        }

        public static Vector3 SafeMapCenter(Map map)
        {
            if (map?.info == null) return Vector3.zero;
            return map.Center.ToVector3Shifted();
        }

        public static void ClearMapResources(Map map)
        {
            for (int i = Plumes.Count - 1; i >= 0; i--)
            {
                if (Plumes[i].Map == map || map == null)
                {
                    if (Plumes[i].SightMesh != null)
                        UnityEngine.Object.Destroy(Plumes[i].SightMesh);
                    Plumes.RemoveAt(i);
                }
            }
            if (map == null)
            {
                Beams.Clear();
                Arcs.Clear();
                Ejecta.Clear();
                Zones.Clear();
                return;
            }
            Beams.RemoveAll(b => b.Map == map);
            Arcs.RemoveAll(a => a.Map == map);
            Ejecta.RemoveAll(e => e.Map == map);
            Zones.RemoveAll(z => z.Map == map);
        }

        // =====================================================================
        // DETERMINISTIC PER-SPELL VISUAL FINGERPRINTING
        // =====================================================================

        private static uint ComputeSpellHash(string baseDefName)
        {
            if (string.IsNullOrEmpty(baseDefName)) return 2166136261u;
            uint h = 2166136261u;
            for (int i = 0; i < baseDefName.Length; i++)
            {
                char c = char.ToLowerInvariant(baseDefName[i]);
                h ^= c;
                h *= 16777619u;
            }
            return h;
        }

        private static Color ShiftSpellTint(Color c, Color accent, uint hash, float maxBlend = 0.22f)
        {
            float t = ((hash >> 5) & 31u) / 31f;
            float blend = (t - 0.35f) * maxBlend;
            if (blend >= 0f)
                return Color.Lerp(c, accent, blend);
            return Color.Lerp(c, new Color(c.r * 0.85f + 0.12f * c.b, c.g * 0.92f, Mathf.Min(1f, c.b * 1.12f + 0.08f * c.r), 1f), -blend);
        }

        public static bool IsLaserBeamProjectile(ThingDef projDef)
        {
            if (projDef == null) return false;
            if (projDef is ProjectileDef_AbilityLaser) return true;
            Type tc = projDef.thingClass;
            return tc != null && typeof(Projectile_AbilityLaser).IsAssignableFrom(tc);
        }

        public static bool IsVisibleTravelingProjectile(ThingDef projDef)
        {
            if (projDef == null || projDef.defName == "Projectile_Default")
                return false;

            // JecsLite laser beams (Laser_LightningBolt, Laser_Thunderbolt, Laser_BlackThunder, Laser_FrostRay)
            // stay parked at launcher.Position and render a beam to destination — they are NOT flying bullets!
            if (IsLaserBeamProjectile(projDef))
                return false;

            Type tc = projDef.thingClass;
            if (tc != null && (tc.Name.StartsWith("FlyingObject_", StringComparison.Ordinal) || typeof(FlyingObject_ShadowBolt).IsAssignableFrom(tc)))
                return true;

            string tex = projDef.graphicData?.texPath;
            if (string.IsNullOrEmpty(tex))
                return false;
            return tex.IndexOf("invis", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static TM_SpellVisualSignature ResolveSpellSignature(
            TMAbilityDef abilityDef,
            ThingDef projOrWeaponDef,
            TM_VisualPalette basePal,
            bool isProjectileHit)
        {
            string rawName = abilityDef?.defName ?? projOrWeaponDef?.defName ?? "TM_Generic";
            string baseName = TM_Calc.BaseAbilityDefName(rawName);
            string key = baseName.ToLowerInvariant();
            uint h = ComputeSpellHash(baseName);

            float defaultSym = 4f + (h % 6u); // 4..9
            float chirality = ((h >> 3) & 1u) == 0u ? 1f : -1f;
            float freq = 0.78f + (((h >> 8) & 15u) / 15f) * 0.72f; // 0.78..1.50
            Color prim = ShiftSpellTint(basePal.Primary, basePal.Glow, h, 0.20f);
            Color glow = ShiftSpellTint(basePal.Glow, Color.white, h >> 4, 0.16f);

            var sig = new TM_SpellVisualSignature
            {
                Mode = isProjectileHit ? TM_GpuImpactMode.DirectionalBolt : TM_GpuImpactMode.ExplosivePlume,
                Symmetry = defaultSym,
                Twist = chirality * freq,
                Primary = prim,
                Glow = glow,
                EmitBallisticEjecta = false,
                RadiusFactor = 1.0f,
                DurationFactor = 1.0f
            };

            // 1. Necromantic Crypt & Corpse Awakening (Raise Undead, Consume Corpse, Fog of Torment, Lich Form)
            if (HasAny(key, "raiseundead", "consumecorpse", "fogoftorment", "lichform", "deathretaliation", "undead"))
            {
                sig.Mode = TM_GpuImpactMode.NecroCryptAwaken;
                sig.Symmetry = key.Contains("raiseundead") ? 5f : 6f; // Pentagram for Raise Undead, Hexagram for Consume/Fog
                sig.Primary = key.Contains("raiseundead")
                    ? new Color(0.22f, 0.92f, 0.56f) // Spectral crypt-emerald
                    : new Color(0.42f, 0.86f, 0.34f);
                sig.Glow = new Color(0.68f, 0.38f, 1.00f); // Necromantic amethyst soul-glow
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.12f;
                sig.DurationFactor = 1.35f;
                return sig;
            }

            // 2. Dimensional Rift / Shadow Step / Blink / Phase / Teleport
            if (HasAny(key, "shadowstep", "shadowstrike", "shadowwalk", "blink", "transpose", "foldreality", "lightskip", "teleport", "phasestrike", "passage"))
            {
                sig.Mode = TM_GpuImpactMode.DimensionalRift;
                sig.Symmetry = 4f;
                sig.Twist = Mathf.Abs(sig.Twist); // positive at arrival; caller flips negative for departure slit
                if (key.Contains("shadow"))
                {
                    sig.Primary = new Color(0.46f, 0.18f, 0.86f);
                    sig.Glow = new Color(0.86f, 0.42f, 1.00f);
                }
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 0.95f;
                sig.DurationFactor = 0.88f;
                return sig;
            }

            // 3. Soul / Mind / Blood / Brand Binding Halo (Soul Bond, Brands, Transfer/Siphon Mana, Empathy, Dominate)
            if (HasAny(key, "soulbond", "brand", "transfermana", "siphonmana", "spiritdrain", "empathy", "dominate", "discord", "charm", "mindkiller", "symbiosis", "animalfriend", "guardianspirit"))
            {
                sig.Mode = TM_GpuImpactMode.SoulBindingHalo;
                sig.Symmetry = key.Contains("soulbond") ? 4f : (3f + (h % 5u));
                if (key.Contains("soulbond"))
                {
                    // Crimson-violet Demonkin Soul Bond palette (distinct from pure void purple!)
                    sig.Primary = new Color(0.92f, 0.24f, 0.58f);
                    sig.Glow = new Color(1.00f, 0.66f, 0.88f);
                }
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 0.92f;
                sig.DurationFactor = 1.20f;
                return sig;
            }

            // 4. Radiant Heal / Purify / Blessing Lotus Bloom
            if (HasAny(key, "heal", "purify", "curedisease", "regenerate", "regrow", "mending", "balm", "medigel", "elixir", "firstaid", "herbal", "shieldother", "bestow", "inspire", "rayofhope", "soothe", "bliss", "clarity", "resurrect"))
            {
                sig.Mode = TM_GpuImpactMode.RadiantLotusBloom;
                sig.Symmetry = key.Contains("purify") ? 8f : (key.Contains("regenerate") ? 5f : (6f + (h % 3u) * 2f));
                sig.EmitBallisticEjecta = false;
                if (key.Contains("mending"))
                {
                    // Warm gold-amber arcane weave shimmer localized on caster and mended equipment target
                    sig.Primary = new Color(0.96f, 0.80f, 0.44f);
                    sig.Glow = new Color(1.00f, 0.94f, 0.72f);
                    sig.RadiusFactor = 0.86f;
                    sig.DurationFactor = 0.92f;
                }
                else
                {
                    sig.RadiusFactor = 1.04f;
                    sig.DurationFactor = 1.15f;
                }
                return sig;
            }

            // 5. Arcane Summoning Gate & Totems
            if (HasAny(key, "summon", "totem", "turret", "sentinel", "pylon", "poppi", "wolves", "elemental", "golem", "sprites", "technobit"))
            {
                sig.Mode = TM_GpuImpactMode.SummonPortalGate;
                sig.Symmetry = 6f + (h % 4u) * 2f;
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.10f;
                sig.DurationFactor = 1.25f;
                return sig;
            }

            // 5b. Wave of Fear / Dread Howl — expanding nightmare wraith shockwave + glowing dread eyes
            if (HasAny(key, "waveoffear", "fearwave", "fear", "dread", "terrify"))
            {
                sig.Mode = TM_GpuImpactMode.AbyssalFearShockwave;
                sig.Symmetry = 14f;
                sig.Primary = new Color(0.56f, 0.14f, 0.86f);
                sig.Glow = new Color(0.98f, 0.20f, 0.42f);
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.0f;
                sig.DurationFactor = 1.45f;
                return sig;
            }

            // 5c. Fertile Rain / Magical Rain / Sovereign Sky — falling rain shafts, puddle ripples & verdant life spores
            if (HasAny(key, "fertilerain", "rainmaker", "healingrain", "sovereignsky"))
            {
                sig.Mode = TM_GpuImpactMode.VerdantRainCanopy;
                sig.Symmetry = 8f;
                sig.Primary = new Color(0.14f, 0.82f, 0.66f);
                sig.Glow = new Color(0.62f, 1.00f, 0.46f);
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.35f;
                sig.DurationFactor = 1.85f;
                return sig;
            }

            // 5c-2. Aurora Borealis & Synoptic Weather Fronts (Aurora, Warm Front, Cool Front, Clear Skies, Disperse Fallout, Alter Storm)
            if (HasAny(key, "aurora", "warmfront", "coolfront", "clearskies", "dispersefallout", "alterstorm"))
            {
                sig.Mode = TM_GpuImpactMode.AuroraSkyCurtain;
                sig.Symmetry = 6f;
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.32f;
                sig.DurationFactor = 1.75f;
                if (key.Contains("aurora"))
                {
                    sig.Twist = 1.25f; // Positive twist -> Aurora Borealis vertical sky curtains!
                    sig.Primary = new Color(0.18f, 0.92f, 0.68f);
                    sig.Glow = new Color(0.68f, 0.42f, 1.00f);
                }
                else if (key.Contains("warmfront"))
                {
                    sig.Twist = -1.25f; // Negative twist -> Synoptic wind-front streamlines!
                    sig.Primary = new Color(1.00f, 0.62f, 0.22f);
                    sig.Glow = new Color(1.00f, 0.88f, 0.46f);
                }
                else if (key.Contains("coolfront"))
                {
                    sig.Twist = -1.25f;
                    sig.Primary = new Color(0.34f, 0.78f, 1.00f);
                    sig.Glow = new Color(0.84f, 0.96f, 1.00f);
                }
                else
                {
                    // Clear Skies / Disperse Fallout / Alter Storm
                    sig.Twist = -1.45f;
                    sig.Primary = new Color(0.56f, 0.88f, 1.00f);
                    sig.Glow = new Color(1.00f, 0.95f, 0.68f);
                }
                return sig;
            }

            // 5d. High-Voltage Lightning / Thunder / Forked / Chain Lightning — radial Lichtenberg ground spiderweb
            if (basePal.School == TM_VisualSchool.Lightning
                || HasAny(key, "lightning", "thunder", "thundaga", "overcharge", "electro", "volt", "eyeofthestorm", "amp"))
            {
                sig.Mode = TM_GpuImpactMode.HighVoltageLichtenberg;
                sig.Symmetry = 7f + (h % 4u);
                bool hasCustomAspect = !string.IsNullOrEmpty(basePal.AspectDefName);
                if (key.Contains("blackthunder") && !hasCustomAspect)
                {
                    sig.Primary = new Color(0.54f, 0.22f, 0.98f);
                    sig.Glow = new Color(0.95f, 0.48f, 1.00f);
                }
                else if (!hasCustomAspect)
                {
                    sig.Primary = new Color(0.28f, 0.72f, 1.00f);
                    sig.Glow = new Color(0.84f, 0.97f, 1.00f);
                }
                sig.EmitBallisticEjecta = true;
                sig.RadiusFactor = (key.Contains("lightningbolt") || key.Contains("thundaga") || key.Contains("thunderstrike")) ? 1.48f : 1.24f;
                sig.DurationFactor = 1.08f;
                return sig;
            }

            // 5e. Stealth, Mirage, Illusion, Shapeshift & Spirit Possession Cloak
            if (HasAny(key, "invisibility", "blur", "shroud", "shadowslayer", "refraction", "disguise", "mimic", "reversal",
                "polymorph", "shapeshift", "possess", "spiritpossession", "distortspirit", "nightshade", "veilofshadows",
                "shadowcall", "facelessecho", "fade") || key == "tm_shadow")
            {
                sig.Mode = TM_GpuImpactMode.PhantomMirageShroud;
                sig.Symmetry = 6f;
                if (HasAny(key, "shroud", "shadow", "nightshade", "veil"))
                {
                    sig.Primary = new Color(0.42f, 0.20f, 0.82f);
                    sig.Glow = new Color(0.76f, 0.56f, 0.98f);
                }
                else if (HasAny(key, "refraction", "blur", "invisibility"))
                {
                    sig.Primary = new Color(0.54f, 0.86f, 1.00f);
                    sig.Glow = new Color(0.92f, 0.97f, 1.00f);
                }
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.08f;
                sig.DurationFactor = 1.22f;
                return sig;
            }

            // 6. Crystalline / Earth / Frost / Thorn Spikes
            if (HasAny(key, "snapfreeze", "freeze", "frostray", "freezingwinds", "wintersfury", "cooler", "encase", "earthen",
                "earthern", "briar", "stoneskin", "livingwall", "fertilelands", "hail", "iceshard", "dirtdevil", "wetground", "dryground"))
            {
                sig.Mode = TM_GpuImpactMode.CrystalEarthSpikes;
                sig.Symmetry = basePal.School == TM_VisualSchool.Ice ? 6f : (5f + (h % 5u));
                sig.EmitBallisticEjecta = basePal.School == TM_VisualSchool.Ice || key.Contains("hammer");
                sig.RadiusFactor = 1.05f;
                return sig;
            }

            // 7. Temporal / Acoustic / Gravity / Tactical Aura Ripples
            if (HasAny(key, "time", "recall", "chrono", "prediction", "lullaby", "entertain", "hymn", "ballad", "sabotage",
                "overdrive", "mechanite", "emp", "blankmind", "calm", "moveout", "rally", "alert", "holdtheline", "workcrew",
                "operationevac", "operationaid", "provisioneraura", "taskmasteraura", "commanderaura", "suppressiveaura",
                "kineticcrucible", "attraction", "repulsion", "psychicshock", "callanimals", "manashield", "psionicbarrier",
                "technoshield", "heatshield") || key == "tm_shield")
            {
                sig.Mode = TM_GpuImpactMode.TemporalSonicRipple;
                sig.Symmetry = basePal.School == TM_VisualSchool.Chrono ? 12f : (4f + (h % 5u) * 2f);
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.08f;
                sig.DurationFactor = 1.10f;
                return sig;
            }

            // 8. Contracting Hex / Curse / Venom / Ignite / Soul-Drain Claw
            if (HasAny(key, "atrophy", "deathmark", "mark", "curse", "hex", "poison", "venom", "ignite", "scorn", "burden",
                "fadeemotions", "harvestpassion", "bloodshield", "bloodgift", "taunt", "spite", "conviction", "traitthief", "lifesteal"))
            {
                sig.Mode = TM_GpuImpactMode.ContractingHexClaw;
                sig.Symmetry = 4f + (h % 4u) * 2f; // 4, 6, 8, 10 claws
                if (key.Contains("poison") || key.Contains("venom"))
                {
                    sig.Primary = new Color(0.36f, 0.92f, 0.22f);
                    sig.Glow = new Color(0.76f, 1.00f, 0.36f);
                }
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.0f;
                return sig;
            }

            // 8b. Radiant Medical / Light / Blessing Support
            if (HasAny(key, "antitoxin", "goldenhour", "fielddressing", "medicalsupply", "emergency", "combatdrugs",
                "traitinfuse", "createlight", "magelight", "sunlight", "equalize", "spiritoflight"))
            {
                sig.Mode = TM_GpuImpactMode.RadiantLotusBloom;
                sig.Symmetry = 6f + (h % 3u) * 2f;
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.04f;
                sig.DurationFactor = 1.12f;
                return sig;
            }

            // 8c. Alchemical / Chi Meridian / Enchantment / Rune & Martial Stance Mandala
            if (HasAny(key, "chi", "meditate", "mindoverbody", "meridian", "transmutate", "enchant", "runecarving",
                "sigilsurge", "sigildrain", "bloodforblood", "cauterize", "heater", "powernode", "chaostradition",
                "alterfate", "cantrips", "wanderercraft", "wayfarercraft", "gearrepair", "nanostimulant", "technoweapon",
                "psionicaugmentation", "incitepassion", "enrage", "burningfury", "fightersfocus", "fortitude",
                "thickskin", "strongback", "heavyblow", "legion", "magicwardrobe", "teachmagic", "teachmight",
                "fieldtraining", "training", "spec"))
            {
                sig.Mode = TM_GpuImpactMode.AlchemicalChiMandala;
                sig.Symmetry = 8f;
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 1.06f;
                sig.DurationFactor = 1.18f;
                return sig;
            }

            // 9. Explosive AoE Detonation vs Directional Bolt / Piercing Shot vs Default Sacred Mandala
            float projExpR = projOrWeaponDef?.projectile?.explosionRadius ?? 0f;
            bool isSmokeOrUtility = HasAny(key, "smokecloud", "extinguish", "dismiss");
            bool isBigExplosion = !isSmokeOrUtility && (projExpR >= 1.6f || HasAny(key,
                "fireball", "firestorm", "meteor", "explosion", "corpseexplosion", "snowball", "blizzard",
                "lightningstorm", "psionicblast", "psionicstorm", "spiritstorm", "lightburst", "sunfire",
                "orbital", "wrath", "grenade", "mortar", "bomb", "flask", "mk203", "breaching"));

            if (isBigExplosion)
            {
                sig.Mode = TM_GpuImpactMode.ExplosivePlume;
                sig.EmitBallisticEjecta = true;
                return sig;
            }

            if (isProjectileHit || HasAny(key, "bolt", "missile", "claw", "arrow", "shot", "bullet", "lance", "knife", "buckshot", "suppressing", "snipe", "antiarmor", "breakthrough", "volley", "bulletstorm", "blastingzone", "fullmetaljacket", "coverfire", "breachfire", "gunflame", "reload"))
            {
                sig.Mode = TM_GpuImpactMode.DirectionalBolt;
                if (key.Contains("shadowbolt"))
                {
                    sig.Symmetry = 4f; // Twin swept obsidian void-scythes
                    sig.Primary = new Color(0.62f, 0.16f, 0.96f);
                    sig.Glow = new Color(0.96f, 0.42f, 0.88f);
                    sig.RadiusFactor = 1.18f;
                }
                else if (key.Contains("fireclaw"))
                {
                    sig.Symmetry = 6f; // 3-talon fiery claw rake
                    sig.RadiusFactor = 1.15f;
                }
                else if (key.Contains("icebolt"))
                {
                    sig.Symmetry = 10f; // 5 razor frost needles
                }
                else if (key.Contains("magicmissile") || key.Contains("arcanebolt"))
                {
                    sig.Symmetry = 8f; // 4-point arcane prism lance
                }
                sig.EmitBallisticEjecta = true;
                return sig;
            }

            if (basePal.School == TM_VisualSchool.Martial)
            {
                // Physical/Martial utility skills should not spawn a glowing arcane mandala.
                sig.Mode = TM_GpuImpactMode.DirectionalBolt;
                sig.EmitBallisticEjecta = false;
                sig.RadiusFactor = 0.65f;
                sig.DurationFactor = 0.55f;
                return sig;
            }

            // Non-explosive utility/stance fallback: clean Alchemical/Arcane Mandala instead of a fake bomb plume!
            sig.Mode = TM_GpuImpactMode.AlchemicalChiMandala;
            sig.EmitBallisticEjecta = false;
            return sig;
        }

        // =====================================================================
        // SPAWN PRIMITIVES
        // =====================================================================

        public static void SpawnPlume(
            Map map,
            Vector3 center,
            float radius,
            float duration,
            TM_VisualSchool school,
            Color primary,
            Color glow,
            float alphaScale = 1f,
            bool useLosOcclusion = false,
            TM_GpuImpactMode impactMode = TM_GpuImpactMode.ExplosivePlume,
            float dirDeg = 0f,
            float symmetry = 6f,
            float twist = 1f)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            if (Plumes.Count >= MaxPlumes)
            {
                if (Plumes[0].SightMesh != null && UnityData.IsInMainThread)
                    UnityEngine.Object.Destroy(Plumes[0].SightMesh);
                Plumes.RemoveAt(0);
            }

            float clampedR = Mathf.Clamp(radius, 0.50f, 14f);
            int curTick = Find.TickManager?.TicksGame ?? 0;
            Mesh sightMesh = null;
            if (useLosOcclusion
                && impactMode == TM_GpuImpactMode.ExplosivePlume
                && clampedR >= 2.1f
                && Plumes.Count < 10
                && Mathf.Abs(curTick - lastSightOcclusionMeshTick) >= 3
                && TM_WaylithShaderEngine.ActiveTier == ModOptions.VfxQualityTier.Ultra
                && UnityData.IsInMainThread)
            {
                lastSightOcclusionMeshTick = curTick;
                sightMesh = TM_WaylithShaderEngine.BuildSightOccludedSurface(map, center, clampedR * 1.45f);
            }

            float worldRad = (90f - dirDeg) * Mathf.Deg2Rad;
            uint hash = (uint)(center.x * 73856093f) ^ (uint)(center.z * 19349663f) ^ (uint)((Find.TickManager?.TicksGame ?? 1) * 83492791);
            Plumes.Add(new ActivePlume
            {
                Map = map,
                Center = center,
                Radius = clampedR,
                Age = 0f,
                Duration = Mathf.Clamp(duration, 0.20f, 4.5f),
                School = school,
                ImpactMode = impactMode,
                DirRad = worldRad,
                Symmetry = Mathf.Clamp(symmetry, 2f, 14f),
                Twist = Mathf.Abs(twist) < 0.1f ? 1f : twist,
                Primary = primary,
                Glow = glow,
                AlphaScale = Mathf.Clamp(alphaScale, 0.15f, 1.5f),
                Seed = (hash & 1023u) * 0.037f,
                SightMesh = sightMesh
            });
        }

        public static void SpawnBeam(
            Map map,
            Vector3 start,
            Vector3 end,
            float holdDuration,
            float widthScale,
            TM_VisualSchool school,
            int rank,
            Color primary,
            Color glow,
            Thing trackStart = null,
            Thing trackEnd = null,
            bool skyPillar = false,
            bool soulTether = false,
            bool forkedLightning = false)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            if (Beams.Count >= MaxBeams)
                Beams.RemoveAt(0);

            uint hash = (uint)(start.x * 19349663f) ^ (uint)(end.z * 83492791f) ^ (uint)(Find.TickManager?.TicksGame ?? 7);
            Beams.Add(new ActiveBeam
            {
                Map = map,
                Start = start,
                End = end,
                TrackStart = trackStart,
                TrackEnd = trackEnd,
                Age = 0f,
                HoldDuration = Mathf.Clamp(holdDuration, 0.12f, 6.0f),
                WidthScale = Mathf.Clamp(widthScale, 0.22f, 4.0f),
                Mode = forkedLightning ? 3f : (soulTether ? 2f : (skyPillar ? 1f : 0f)),
                School = school,
                Rank = Mathf.Clamp(rank, 0, 3),
                Primary = primary,
                Glow = glow,
                Seed = (hash % 89u) + 1f
            });
        }

        public static void SpawnLightningDischarge(
            Map map,
            Vector3 casterPos,
            Vector3 targetPos,
            int rank,
            Color primary,
            Color glow,
            bool includeSkyThunderbolt,
            bool includeCasterArc,
            float craterRadius = 1.90f,
            Thing trackCaster = null,
            Thing trackTarget = null)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            float rankScale = TM_SchoolVisualProfile.RankScaleFactor(rank);
            if (includeCasterArc && (targetPos - casterPos).sqrMagnitude > 0.25f)
            {
                SpawnBeam(
                    map, casterPos, targetPos,
                    holdDuration: includeSkyThunderbolt ? 0.44f : 0.36f,
                    widthScale: (includeSkyThunderbolt ? 1.06f : 0.90f) * rankScale,
                    school: TM_VisualSchool.Lightning,
                    rank: rank,
                    primary: primary,
                    glow: glow,
                    trackStart: trackCaster,
                    trackEnd: trackTarget,
                    forkedLightning: true);
            }

            if (includeSkyThunderbolt)
            {
                Vector3 skyA = targetPos + new Vector3(0.85f, 0f, 14.5f);
                SpawnBeam(
                    map, skyA, targetPos,
                    holdDuration: 0.46f,
                    widthScale: 1.08f * rankScale,
                    school: TM_VisualSchool.Lightning,
                    rank: rank,
                    primary: primary,
                    glow: glow,
                    trackEnd: trackTarget,
                    forkedLightning: true);

                Vector3 skyB = targetPos + new Vector3(-1.45f, 0f, 11.8f);
                SpawnBeam(
                    map, skyB, targetPos + new Vector3(-0.35f, 0f, 0.25f),
                    holdDuration: 0.28f,
                    widthScale: 0.62f * rankScale,
                    school: TM_VisualSchool.Lightning,
                    rank: rank,
                    primary: primary,
                    glow: glow,
                    forkedLightning: true);
            }

            float finalR = Mathf.Clamp(craterRadius * rankScale, 1.15f, 3.8f);
            SpawnPlume(
                map, targetPos, finalR, 0.78f, TM_VisualSchool.Lightning, primary, glow,
                alphaScale: 1.06f, useLosOcclusion: false,
                impactMode: TM_GpuImpactMode.HighVoltageLichtenberg,
                dirDeg: 0f, symmetry: includeSkyThunderbolt ? 9f : 7f, twist: 1.2f);
            SpawnEjecta(map, targetPos, Mathf.Clamp(finalR * 0.68f, 0.80f, 2.1f), TM_VisualSchool.Lightning, primary, glow, 0.90f);
        }

        public static void SpawnWaveOfFearVfx(Map map, Vector3 center, float gameplayRadius, float durationSeconds, int rank = 1)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            float r = Mathf.Clamp(gameplayRadius, 4.5f, 12.5f);
            float dur = Mathf.Clamp(durationSeconds, 1.10f, 2.60f);
            Color prim = new Color(0.36f, 0.14f, 0.68f);
            Color glow = new Color(0.76f, 0.64f, 0.98f);

            SpawnPlume(
                map, center, r, dur, TM_VisualSchool.Shadow, prim, glow,
                alphaScale: 1.10f, useLosOcclusion: false,
                impactMode: TM_GpuImpactMode.AbyssalFearShockwave,
                dirDeg: 0f, symmetry: 5f, twist: 1.0f);
        }

        public static void SpawnFertileRainCanopyVfx(Map map, Vector3 casterPos, int pwrRank = 1, int verRank = 1, bool ambientPatchOnly = false)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            Color prim = new Color(0.20f, 0.82f, 0.62f);
            Color glow = new Color(0.54f, 0.90f, 1.00f);

            if (ambientPatchOnly)
            {
                SpawnPlume(
                    map, casterPos, 2.85f, 2.25f, TM_VisualSchool.Nature, prim, glow,
                    alphaScale: 0.88f, useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.VerdantRainCanopy,
                    dirDeg: 0f, symmetry: 8f, twist: 1.0f);
                return;
            }

            // Wide organic storm-cloud shower canopy (no orbital laser beam and no additive clover blobs!)
            float mainR = Mathf.Clamp(7.6f + 0.60f * verRank + 0.35f * pwrRank, 7.2f, 10.5f);
            SpawnPlume(
                map, casterPos, mainR, 3.80f, TM_VisualSchool.Nature, prim, glow,
                alphaScale: 1.05f, useLosOcclusion: false,
                impactMode: TM_GpuImpactMode.VerdantRainCanopy,
                dirDeg: 0f, symmetry: 8f, twist: 1.0f);
        }

        public static void SpawnMartialArc(
            Map map,
            Vector3 center,
            float radius,
            float aimDeg,
            float arcSpanRad,
            float duration,
            Color primary,
            Color glow,
            Thing trackCenter = null)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            if (Arcs.Count >= MaxArcs)
                Arcs.RemoveAt(0);

            float worldRad = (90f - aimDeg) * Mathf.Deg2Rad;
            uint hash = (uint)(center.x * 39916801f) ^ (uint)((Find.TickManager?.TicksGame ?? 3) * 479001599);

            Arcs.Add(new ActiveArc
            {
                Map = map,
                Center = center,
                TrackCenter = trackCenter,
                Radius = Mathf.Clamp(radius, 0.75f, 8.5f),
                AimRad = worldRad,
                ArcSpan = Mathf.Clamp(arcSpanRad, 0.6f, 6.28318f),
                Age = 0f,
                Duration = Mathf.Clamp(duration, 0.20f, 1.8f),
                Primary = primary,
                Glow = glow,
                Seed = (hash & 511u) * 0.041f
            });
        }

        public static void SpawnEjecta(
            Map map,
            Vector3 center,
            float scale,
            TM_VisualSchool school,
            Color primary,
            Color glow,
            float duration = 1.15f)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            if (Ejecta.Count >= MaxEjecta)
                Ejecta.RemoveAt(0);

            int seed = (int)(center.x * 73f + center.z * 137f) ^ (Find.TickManager?.TicksGame ?? 11);
            float grav = (school == TM_VisualSchool.Lightning || school == TM_VisualSchool.Holy || school == TM_VisualSchool.Arcane)
                ? 0.55f
                : 1.0f;

            Ejecta.Add(new ActiveEjecta
            {
                Map = map,
                Center = center,
                Age = 0f,
                Duration = Mathf.Clamp(duration, 0.45f, 2.2f),
                Scale = Mathf.Clamp(scale, 0.40f, 4.2f),
                GravityFactor = grav,
                School = school,
                Primary = primary,
                Glow = glow,
                Seed = seed
            });
        }

        // =====================================================================
        // IMMEDIATE-MODE HELPERS FOR PERSISTENT PROJECTILES, BEAMS, SLASHES & DASHES
        // =====================================================================

        public static bool TryDrawImmediateBeam(
            Vector3 worldStart,
            Vector3 worldEnd,
            float ageSeconds,
            float releaseSeconds,
            float widthScale,
            bool skyPillar,
            TM_VisualSchool school,
            int rank,
            Color primary,
            Color glow,
            int seedId,
            float explicitMode = -1f)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || !UnityData.IsInMainThread)
                return false;
            Material mat = TM_WaylithShaderEngine.EnergyBeamMat;
            if (mat == null) return false;

            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            Vector3 delta = worldEnd - worldStart;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.05f)
            {
                delta = Vector3.forward * 0.1f;
                dist = 0.1f;
            }

            Vector3 mid = (worldStart + worldEnd) * 0.5f;
            mid.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.02f;
            float modeVal = explicitMode >= 0f ? explicitMode : (skyPillar ? 1f : 0f);
            float wMult = modeVal > 2.5f ? 10.0f : 6.5f;
            float minQuadW = modeVal > 2.5f ? 9.0f : 5.5f;
            float quadW = Mathf.Max(minQuadW, widthScale * wMult);
            float quadL = dist + Mathf.Max(6.5f, widthScale * wMult);
            Matrix4x4 trs = Matrix4x4.TRS(mid, Quaternion.LookRotation(delta / dist), new Vector3(quadW, 1f, quadL));

            var block = TM_WaylithShaderEngine.SharedBlock;
            block.Clear();
            block.SetVector(TM_WaylithShaderEngine.PropEnds, new Vector4(worldStart.x, worldStart.z, worldEnd.x, worldEnd.z));
            block.SetVector(TM_WaylithShaderEngine.PropState, new Vector4(
                Mathf.Max(0.18f, ageSeconds),
                releaseSeconds,
                Mathf.Max(0.22f, widthScale),
                modeVal));
            block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(
                TM_WaylithShaderEngine.TierShaderValue,
                (float)school,
                TM_SchoolVisualProfile.RankScaleFactor(rank),
                (seedId & 127) + 1f));
            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(primary.r, primary.g, primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(glow.r, glow.g, glow.b, 1f));

            Graphics.DrawMesh(MeshPool.plane10, trs, mat, 0, null, 0, block);
            return true;
        }

        public static bool TryDrawImmediateWake(
            Vector3 tailWorld,
            Vector3 headWorld,
            float widthScale,
            Color primary,
            Color glow,
            int seedId)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || !UnityData.IsInMainThread)
                return false;
            Material mat = TM_WaylithShaderEngine.ProjectileWakeMat;
            if (mat == null) return false;

            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            Vector3 delta = headWorld - tailWorld;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.08f)
            {
                tailWorld = headWorld - Vector3.forward * 0.65f;
                delta = headWorld - tailWorld;
                delta.y = 0f;
                dist = delta.magnitude;
            }

            Vector3 mid = (tailWorld + headWorld) * 0.5f;
            mid.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.015f;
            float quadW = Mathf.Max(3.6f, widthScale * 4.2f);
            float quadL = dist + Mathf.Max(3.2f, widthScale * 3.6f);
            Matrix4x4 trs = Matrix4x4.TRS(mid, Quaternion.LookRotation(delta / dist), new Vector3(quadW, 1f, quadL));

            var block = TM_WaylithShaderEngine.SharedBlock;
            block.Clear();
            block.SetVector(TM_WaylithShaderEngine.PropEnds, new Vector4(tailWorld.x, tailWorld.z, headWorld.x, headWorld.z));
            block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(
                TM_WaylithShaderEngine.TierShaderValue,
                Mathf.Max(0.35f, widthScale),
                Time.realtimeSinceStartup,
                (seedId & 127) + 1f));
            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(primary.r, primary.g, primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(glow.r, glow.g, glow.b, 1f));

            Graphics.DrawMesh(MeshPool.plane10, trs, mat, 0, null, 0, block);
            return true;
        }

        public static bool TryDrawImmediateShieldDome(
            Vector3 centerWorld,
            float diameter,
            Color primary,
            Color glow,
            float alpha = 0.72f)
        {
            return TryDrawImmediateZone(centerWorld, Mathf.Max(0.45f, diameter * 0.5f), TM_GpuZoneMode.ShieldDome, 2.0f, primary, glow, alpha, underPawns: false);
        }

        public static bool TryDrawImmediateZone(
            Vector3 centerWorld,
            float radius,
            TM_GpuZoneMode mode,
            float subRank,
            Color primary,
            Color glow,
            float alpha = 0.80f,
            bool underPawns = false,
            float timeOffset = 0f)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || !UnityData.IsInMainThread)
                return false;
            Material mat = underPawns ? TM_WaylithShaderEngine.GroundSanctuaryMat : TM_WaylithShaderEngine.ArcaneSigilMat;
            if (mat == null) return false;

            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            float r = Mathf.Clamp(radius, 0.40f, 16f);
            Vector3 pos = centerWorld;
            pos.y = underPawns
                ? (AltitudeLayer.Terrain.AltitudeFor() + 0.014f)
                : (AltitudeLayer.MoteOverhead.AltitudeFor() + 0.018f);

            var block = TM_WaylithShaderEngine.SharedBlock;
            block.Clear();
            block.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(pos.x, pos.z, r, 0f));
            block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(
                TM_WaylithShaderEngine.TierShaderValue,
                (float)mode,
                Time.realtimeSinceStartup + timeOffset,
                subRank));
            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(primary.r, primary.g, primary.b, Mathf.Clamp(alpha * intensity, 0.05f, 1.25f)));
            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(glow.r, glow.g, glow.b, 1f));

            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(r * 2.45f, 1f, r * 2.45f)), mat, 0, null, 0, block);
            return true;
        }

        /// <summary>
        /// Spawns or refreshes (by keyId when keyId != 0) a multi-second GPU storm, shroud cloud, chrono/gravity dome, or portal vortex.
        /// </summary>
        public static void SpawnPersistentZone(
            Map map,
            Vector3 center,
            float radius,
            float durationSeconds,
            TM_GpuZoneMode mode,
            float subRank,
            Color primary,
            Color glow,
            float alphaScale = 0.90f,
            bool underPawns = false,
            Thing trackAnchor = null,
            bool endWhenAnchorVanishes = false,
            int keyId = 0)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;

            float clampedR = Mathf.Clamp(radius, 0.55f, 16f);
            float clampedDur = Mathf.Clamp(durationSeconds, 0.50f, 90f);

            if (keyId != 0)
            {
                for (int i = 0; i < Zones.Count; i++)
                {
                    if (Zones[i].Map == map && Zones[i].KeyId == keyId)
                    {
                        ActiveZone existing = Zones[i];
                        existing.Center = center;
                        existing.Radius = clampedR;
                        existing.Duration = Mathf.Max(existing.Duration, existing.Age + clampedDur);
                        existing.TrackAnchor = trackAnchor;
                        Zones[i] = existing;
                        return;
                    }
                }
            }

            if (Zones.Count >= MaxZones)
                Zones.RemoveAt(0);

            uint hash = (uint)(center.x * 2654435761f) ^ (uint)(center.z * 83492791f) ^ (uint)(keyId != 0 ? keyId : (Find.TickManager?.TicksGame ?? 5));
            Zones.Add(new ActiveZone
            {
                Map = map,
                KeyId = keyId,
                Center = center,
                TrackAnchor = trackAnchor,
                EndWhenAnchorVanishes = endWhenAnchorVanishes,
                Radius = clampedR,
                Age = 0f,
                Duration = clampedDur,
                Mode = mode,
                SubRank = subRank,
                Primary = primary,
                Glow = glow,
                AlphaScale = Mathf.Clamp(alphaScale, 0.15f, 1.35f),
                UnderPawns = underPawns,
                TimeOffset = (hash & 255u) * 0.13f
            });
        }

        // =====================================================================
        // UNIVERSAL & SPELL-INDIVIDUALIZED ABILITY, PROJECTILE & EXPLOSION DISPATCH
        // =====================================================================

        public static IntVec3 ResolveTargetCell(LocalTargetInfo target, Vector3 fallbackPos)
        {
            if (target.IsValid)
            {
                if (target.HasThing && target.Thing != null && target.Thing.Spawned)
                    return target.Thing.Position;
                return target.Cell;
            }
            return fallbackPos.ToIntVec3();
        }

        public static bool ShouldEmitSupportTetherBeam(Map map, IntVec3 startCell, IntVec3 endCell, float dist, string abilityKey, float maxDist = 28f)
        {
            if (map == null || dist > maxDist)
                return false;
            if (!string.IsNullOrEmpty(abilityKey) && abilityKey.IndexOf("mending", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
            if (!startCell.InBounds(map) || !endCell.InBounds(map))
                return false;
            if (startCell == endCell || startCell.AdjacentTo8WayOrInside(endCell))
                return true;
            return GenSight.LineOfSight(startCell, endCell, map, skipFirstCell: true);
        }

        public static void NotifyAbilityActivated(Pawn caster, TMAbilityDef abilityDef, LocalTargetInfo target)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;
            if (caster == null || !caster.Spawned || caster.Map == null || abilityDef == null)
                return;

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            string defName = abilityDef.defName ?? string.Empty;
            if (caster.thingIDNumber == lastCastPawnId && nowTick == lastCastTick && defName == lastCastDefName)
                return;

            lastCastPawnId = caster.thingIDNumber;
            lastCastTick = nowTick;
            lastCastDefName = defName;

            Map map = caster.Map;
            int rank = TM_SchoolVisualProfile.ResolveAbilityRank(caster, abilityDef);
            float rankScale = TM_SchoolVisualProfile.RankScaleFactor(rank);
            ThingDef defaultProj = abilityDef.MainVerb?.defaultProjectile;
            TM_VisualPalette basePal = TM_SchoolVisualProfile.ResolvePalette(caster, abilityDef, defaultProj);
            TM_SpellVisualSignature sig = ResolveSpellSignature(abilityDef, defaultProj, basePal, isProjectileHit: false);

            Vector3 origin = SafeDrawPos(caster);
            bool hasTarget = target.IsValid;
            Vector3 dest = hasTarget
                ? (target.HasThing && target.Thing.Spawned ? SafeDrawPos(target.Thing) : target.Cell.ToVector3Shifted())
                : origin;
            Vector3 diff = dest - origin;
            diff.y = 0f;
            float dist = diff.magnitude;
            float aimDeg = dist > 0.1f ? Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg : caster.Rotation.AsAngle;

            string key = TM_Calc.BaseAbilityDefName(defName).ToLowerInvariant();
            bool hasTravelingProjectile = IsVisibleTravelingProjectile(defaultProj);

            // 1. Martial / Melee Slash, Spin, Ambush & Stance Skills
            bool isSlashOrSpin = HasAny(key, "cleave", "slash", "blade", "whirlwind", "rend", "tiger", "tempest", "grapple", "palm", "kick", "flurry", "pommel", "sweep", "maneuver", "cqc", "pistolwhip")
                || (HasAny(key, "strike") && !HasAny(key, "orbital", "lightning", "phasestrike", "shadowstrike", "thunderstrike"));
            bool isFullSpin = HasAny(key, "spin", "whirlwind", "overwhelm", "nova", "concert", "finale", "sweep");

            if (isSlashOrSpin)
            {
                float arcR = (isFullSpin ? 2.15f : 1.75f) * rankScale;
                float span = isFullSpin ? 6.28318f : 2.45f;
                Vector3 slashCenter = (!isFullSpin && dist > 0.4f && dist < 3.5f) ? Vector3.Lerp(origin, dest, 0.45f) : origin;
                SpawnMartialArc(map, slashCenter, arcR, aimDeg, span, isFullSpin ? 0.58f : 0.42f, sig.Primary, sig.Glow, isFullSpin ? caster : null);
                SpawnEjecta(map, slashCenter, 0.65f * rankScale, basePal.School, sig.Primary, sig.Glow, 0.68f);
                return;
            }

            // 1b. Personal / Projected Protective Shields (Mana Shield, Psionic Barrier, Kinetic Shield, Paladin Shield, Heat Shield)
            if (HasAny(key, "manashield", "psionicbarrier", "technoshield", "heatshield") || key == "tm_shield")
            {
                Thing shieldAnchor = (target.HasThing && target.Thing.Spawned && target.Thing.Map == map) ? target.Thing : caster;
                Vector3 shieldPos = SafeDrawPos(shieldAnchor);
                float domeR = (key.Contains("projected") ? 2.85f : 1.28f) * rankScale;
                SpawnPersistentZone(
                    map, shieldPos, domeR, 2.40f, TM_GpuZoneMode.ShieldDome, 2.0f, sig.Primary, sig.Glow,
                    alphaScale: 0.88f, underPawns: false, trackAnchor: shieldAnchor, endWhenAnchorVanishes: true,
                    keyId: shieldAnchor.thingIDNumber ^ 0x51E1D);
                SpawnPlume(
                    map, shieldPos, domeR * 1.05f, 0.62f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 0.90f, impactMode: TM_GpuImpactMode.TemporalSonicRipple, dirDeg: aimDeg, symmetry: 8f, twist: 1f);
                return;
            }

            // 2. Visible traveling projectiles (Shadow Bolt, Firebolt, Fireball, Icebolt, Arrows, Shots):
            // Only emit a compact muzzle/hand release pulse at the caster; the actual impact effect triggers when the projectile hits!
            if (hasTravelingProjectile)
            {
                Vector3 muzzle = dist > 0.2f ? (origin + (diff / dist) * 0.42f) : origin;
                bool isBallistic = basePal.School == TM_VisualSchool.Martial && defaultProj?.projectile?.damageDef == DamageDefOf.Bullet;
                if (isBallistic)
                    return; // Rely on the weapon's own muzzle flash & sound instead of magical hand flares.
                SpawnPlume(
                    map, muzzle, 0.65f * rankScale, 0.28f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: basePal.School == TM_VisualSchool.Martial ? 0.38f : 0.62f, useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.DirectionalBolt, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
                return;
            }

            // 2b. JecsLite Laser Beam abilities (Laser_LightningBolt, Kure's Laser_Thunderbolt / Laser_BlackThunder, Laser_FrostRay):
            // The live beam + target sky-thunderbolt/Lichtenberg crash are driven directly by Patch_ProjectileAbilityLaser_Vfx!
            if (IsLaserBeamProjectile(defaultProj))
            {
                SpawnPlume(
                    map, origin, 0.82f * rankScale, 0.34f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 0.85f, useLosOcclusion: false,
                    impactMode: sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg ? TM_GpuImpactMode.HighVoltageLichtenberg : TM_GpuImpactMode.DirectionalBolt,
                    dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
                return;
            }

            // 2c. Wave of Fear & Dread Howls: Projectile_WaveOfFear spawns the exact Hate-scaled wave on Impact;
            // non-Projectile_WaveOfFear fear spells spawn it right here!
            if (sig.Mode == TM_GpuImpactMode.AbyssalFearShockwave)
            {
                if (defaultProj?.thingClass != typeof(Projectile_WaveOfFear))
                {
                    float fearR = Mathf.Max(5.2f * rankScale, abilityDef.MainVerb?.TargetAoEProperties?.range ?? 0f);
                    SpawnWaveOfFearVfx(map, dist > 1.2f ? dest : origin, fearR, 1.55f, rank);
                }
                return;
            }

            // 2d. Fertile Rain & Magical Rain-Calling Canopy
            if (sig.Mode == TM_GpuImpactMode.VerdantRainCanopy)
            {
                // WeatherMageEffects.TryApply spawns FertileRain directly with exact pwr/ver ranks; guard against duplicate same-tick spawn
                if (defName != WeatherMageProgression.FertileRain)
                {
                    SpawnFertileRainCanopyVfx(map, dist > 1.2f ? dest : origin, rank, rank);
                }
                return;
            }

            // 2e. Aurora Borealis & Synoptic Weather Fronts (Warm Front, Cool Front, Aurora, Clear Skies, Disperse Fallout, Alter Storm)
            if (sig.Mode == TM_GpuImpactMode.AuroraSkyCurtain)
            {
                float frontR = Mathf.Clamp(6.8f * rankScale, 6.2f, 10.2f);
                Vector3 weatherCenter = dist > 1.2f ? dest : origin;
                SpawnPlume(
                    map, weatherCenter, frontR, 3.60f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 1.04f, useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.AuroraSkyCurtain, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
                return;
            }

            // 3. Dimensional Rift / Shadow Step / Shadow Strike / Blink / Phase Strike / Teleport / Sprint
            if (sig.Mode == TM_GpuImpactMode.DimensionalRift || HasAny(key, "leap", "dash", "charge", "sprint", "safetrail"))
            {
                // Origin imploding void/aether tear pinching shut (negative twist)
                SpawnPlume(
                    map, origin, 1.05f * rankScale * sig.RadiusFactor, 0.48f * sig.DurationFactor,
                    basePal.School, sig.Primary, sig.Glow, alphaScale: 0.92f, useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.DimensionalRift, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: -Mathf.Abs(sig.Twist));

                if (dist > 0.9f)
                {
                    // Subtle fleeting phantom slip-thread (NOT a heavy laser beam!)
                    SpawnBeam(map, origin, dest, 0.14f, 0.28f * rankScale, basePal.School, rank, sig.Primary, sig.Glow, soulTether: true);
                    // Arrival slicing-open dimensional slit (positive twist)
                    SpawnPlume(
                        map, dest, 1.22f * rankScale * sig.RadiusFactor, 0.56f * sig.DurationFactor,
                        basePal.School, sig.Primary, sig.Glow, alphaScale: 0.98f, useLosOcclusion: false,
                        impactMode: TM_GpuImpactMode.DimensionalRift, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: Mathf.Abs(sig.Twist));

                    // Ambush strike skills (Shadow Strike, Phase Strike) add a lethal arrival crescent cleave!
                    if (HasAny(key, "strike", "charge"))
                    {
                        SpawnMartialArc(map, dest, 1.65f * rankScale, aimDeg, 2.35f, 0.38f, sig.Primary, sig.Glow);
                    }
                }
                return;
            }

            float aoeRadius = abilityDef.MainVerb?.TargetAoEProperties != null && abilityDef.MainVerb.TargetAoEProperties.range > 0
                ? abilityDef.MainVerb.TargetAoEProperties.range
                : (defaultProj?.projectile?.explosionRadius ?? 0f);

            // 4. Soul Bond / Mana Transfer / Siphon / Brands / Mind & Blessing Links
            IntVec3 targetCell = ResolveTargetCell(target, dest);
            if (sig.Mode == TM_GpuImpactMode.SoulBindingHalo)
            {
                SpawnPlume(
                    map, origin, 0.78f * rankScale, 0.48f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 0.72f, impactMode: TM_GpuImpactMode.SoulBindingHalo, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: -sig.Twist);

                if (dist >= 0.8f)
                {
                    if (ShouldEmitSupportTetherBeam(map, caster.Position, targetCell, dist, key))
                    {
                        SpawnBeam(
                            map, origin, dest,
                            holdDuration: 0.62f,
                            widthScale: 0.62f * rankScale,
                            school: basePal.School,
                            rank: rank,
                            primary: sig.Primary,
                            glow: sig.Glow,
                            trackStart: caster,
                            trackEnd: target.HasThing ? target.Thing : null,
                            soulTether: true);
                    }

                    float bindR = Mathf.Max(1.08f * rankScale * sig.RadiusFactor, aoeRadius * 0.85f);
                    SpawnPlume(
                        map, dest, bindR, 0.82f * sig.DurationFactor, basePal.School, sig.Primary, sig.Glow,
                        alphaScale: 0.96f, impactMode: TM_GpuImpactMode.SoulBindingHalo, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
                }
                return;
            }

            // 5. Offensive Channeled Lances / Electric Arcs / Frost Rays (high-energy beam Mode 0 or Forked Lightning Mode 3)
            bool isLightningArc = basePal.School == TM_VisualSchool.Lightning || sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg;
            bool isOffensiveBeam = dist >= 1.2f && (isLightningArc || HasAny(key, "lightning", "thunder", "shock", "smite", "lance", "beam", "ray"));
            if (isOffensiveBeam && !HasAny(key, "storm", "cloud", "totem", "trap", "rune"))
            {
                // Persistent beam projectiles (LightLance, Sunfire, HolyWrath, ChainLightning) draw their own beam; avoid duplicate beam on those
                Type projClass = defaultProj?.thingClass;
                bool hasDedicatedBeamClass = projClass == typeof(Projectile_LightLance)
                    || projClass == typeof(Projectile_Lightning)
                    || projClass == typeof(Projectile_ChainLightning);

                if (isLightningArc && !hasDedicatedBeamClass)
                {
                    bool skyCrash = HasAny(key, "lightningbolt", "blackthunder", "thundaga", "thunderstrike", "smite");
                    SpawnLightningDischarge(
                        map, origin, dest, rank, sig.Primary, sig.Glow,
                        includeSkyThunderbolt: skyCrash,
                        includeCasterArc: true,
                        craterRadius: skyCrash ? 2.25f : 1.75f,
                        trackCaster: caster,
                        trackTarget: target.HasThing ? target.Thing : null);
                    return;
                }

                if (!hasDedicatedBeamClass)
                {
                    SpawnBeam(
                        map, origin, dest,
                        holdDuration: 0.38f,
                        widthScale: 0.68f * rankScale,
                        school: basePal.School,
                        rank: rank,
                        primary: sig.Primary,
                        glow: sig.Glow,
                        trackStart: caster,
                        trackEnd: target.HasThing ? target.Thing : null);
                }

                float hitR = Mathf.Max(1.15f * rankScale * sig.RadiusFactor, aoeRadius);
                SpawnPlume(
                    map, dest, hitR, 0.62f * sig.DurationFactor, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 0.95f, impactMode: sig.Mode, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
                if (sig.EmitBallisticEjecta)
                    SpawnEjecta(map, dest, Mathf.Clamp(hitR * 0.60f, 0.60f, 2.0f), basePal.School, sig.Primary, sig.Glow, 0.85f);
                return;
            }

            // 6. Radiant Heals / Purify / Blessings cast on an ally at range -> gentle spirit tether (only with clear LoS) + lotus bloom
            if (sig.Mode == TM_GpuImpactMode.RadiantLotusBloom && dist >= 1.1f && ShouldEmitSupportTetherBeam(map, caster.Position, targetCell, dist, key))
            {
                SpawnBeam(
                    map, origin, dest,
                    holdDuration: 0.44f,
                    widthScale: 0.48f * rankScale,
                    school: basePal.School,
                    rank: rank,
                    primary: sig.Primary,
                    glow: sig.Glow,
                    trackStart: caster,
                    trackEnd: target.HasThing ? target.Thing : null,
                    soulTether: true);
            }

            // 7. Sky-Calls (Weather, Storms, Blizzard, Meteor, Sunfire, Wrath, Orbital) — never for physical/Martial skills (e.g. Bulletstorm)
            bool isWeatherRitual = key.StartsWith("tm_weather", StringComparison.Ordinal);
            bool isSkyCall = basePal.School != TM_VisualSchool.Martial
                && (isWeatherRitual || HasAny(key, "storm", "blizzard", "rain", "weather", "front", "aurora", "meteor", "sunfire", "wrath", "orbital", "moon"));
            float targetR = (aoeRadius > 0.5f
                ? Mathf.Clamp(aoeRadius, 1.25f, 10f)
                : ((isWeatherRitual ? 5.6f : (dist > 0.6f ? 1.32f : 1.18f)) * rankScale)) * sig.RadiusFactor;

            if (isSkyCall)
            {
                Type projClass = defaultProj?.thingClass;
                bool hasDedicatedPillar = projClass == typeof(Projectile_Sunfire)
                    || projClass == typeof(Projectile_HolyWrath)
                    || projClass == typeof(Projectile_OrbitalStrike)
                    || projClass == typeof(Projectile_BloodMoon);

                if (!hasDedicatedPillar)
                {
                    Vector3 skyTop = dest + new Vector3(0f, 0f, Mathf.Clamp(targetR * 2.5f, 5.5f, 14f));
                    SpawnBeam(map, skyTop, dest, 0.52f, Mathf.Clamp(targetR * 0.42f, 0.60f, 1.80f), basePal.School, rank, sig.Primary, sig.Glow, skyPillar: true);
                }
            }

            // Physical/Martial non-explosive utility/stance casts (Quick Reload, Tactical Dive, Sniper Focus, etc.)
            // should not spawn glowing golden arcane cast rings or sacred mandalas.
            if (basePal.School == TM_VisualSchool.Martial && sig.Mode != TM_GpuImpactMode.ExplosivePlume && aoeRadius < 1.2f)
                return;

            // Subtle caster release ring when casting at a remote cell/target
            if (dist > 1.2f)
            {
                SpawnPlume(
                    map, origin, 0.72f * rankScale, 0.34f, basePal.School, sig.Primary, sig.Glow,
                    alphaScale: 0.58f, useLosOcclusion: false,
                    impactMode: sig.Mode == TM_GpuImpactMode.ExplosivePlume ? TM_GpuImpactMode.TemporalSonicRipple : sig.Mode,
                    dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);
            }

            Vector3 effectCenter = (dist > 0.6f || aoeRadius > 0.5f || isSkyCall) ? dest : origin;
            float dur = Mathf.Clamp((0.58f + targetR * 0.11f) * sig.DurationFactor, 0.52f, 1.85f);

            SpawnPlume(
                map, effectCenter, targetR, dur, basePal.School, sig.Primary, sig.Glow,
                alphaScale: 0.96f,
                useLosOcclusion: sig.Mode == TM_GpuImpactMode.ExplosivePlume && targetR >= 2.2f,
                impactMode: sig.Mode,
                dirDeg: aimDeg,
                symmetry: sig.Symmetry,
                twist: sig.Twist);

            if (sig.EmitBallisticEjecta)
            {
                SpawnEjecta(map, effectCenter, Mathf.Clamp(targetR * 0.55f, 0.60f, 2.5f), basePal.School, sig.Primary, sig.Glow, 0.95f);
            }
        }

        public static void NotifyProjectileImpact(
            Map map,
            Vector3 pos,
            TM_VisualPalette pal,
            int rank,
            float impactScale,
            TMAbilityDef abilityDef = null,
            ThingDef projDef = null,
            float flightAngleDeg = 0f,
            int projectileId = -1)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders) return;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (projectileId > 0 && projectileId == lastProjImpactId && Mathf.Abs(now - lastProjImpactTick) <= 1)
                return;

            IntVec3 cell = pos.ToIntVec3();
            // Skip if GenExplosion.DoExplosion already spawned a full-radius blast at this exact cell & tick
            if (now == lastExplosionTick && (cell - lastExplosionCell).LengthHorizontalSquared <= 2)
                return;

            if (projectileId > 0)
            {
                lastProjImpactId = projectileId;
                lastProjImpactTick = now;
            }

            TM_SpellVisualSignature sig = ResolveSpellSignature(abilityDef, projDef, pal, isProjectileHit: true);
            bool isBullet = pal.School == TM_VisualSchool.Martial && projDef?.projectile?.damageDef == DamageDefOf.Bullet;
            float rankScale = TM_SchoolVisualProfile.RankScaleFactor(rank);
            float r = Mathf.Clamp(1.12f * impactScale * rankScale * sig.RadiusFactor * (isBullet ? 0.60f : 1f), isBullet ? 0.45f : 0.80f, 6.5f);
            float dur = Mathf.Clamp((0.46f + r * 0.13f) * sig.DurationFactor * (isBullet ? 0.60f : 1f), 0.28f, 1.55f);

            SpawnPlume(
                map, pos, r, dur, pal.School, sig.Primary, sig.Glow,
                alphaScale: isBullet ? 0.42f : 0.96f,
                useLosOcclusion: sig.Mode == TM_GpuImpactMode.ExplosivePlume && r >= 2.2f,
                impactMode: sig.Mode,
                dirDeg: flightAngleDeg,
                symmetry: sig.Symmetry,
                twist: sig.Twist);

            if (sig.EmitBallisticEjecta)
            {
                SpawnEjecta(map, pos, Mathf.Clamp(r * 0.60f, 0.55f, 2.3f), pal.School, sig.Primary, sig.Glow, 0.88f);
            }
        }

        public static void NotifyRWoMExplosion(
            Map map,
            IntVec3 center,
            float radius,
            DamageDef damType,
            Thing instigator,
            ThingDef weapon,
            ThingDef projectile,
            GasType? gasType = null,
            ThingDef postSpawnDef = null)
        {
            if (map == null || !TM_WaylithShaderEngine.UseGpuShaders || Current.ProgramState != ProgramState.Playing)
                return;
            if (!center.InBounds(map) || center.Fogged(map))
                return;

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            if (nowTick != lastExplosionTick)
            {
                explosionsInCurrentTick = 0;
            }
            // Merge multi-damage-pass explosions on the exact same cell in the exact same tick (e.g. LightningBlast EMP+Stun+Bomb)
            // while allowing ring/cluster explosions on neighboring cells (Overwhelm, Fireball sub-clusters, Fireclaw), capped per tick!
            if (nowTick == lastExplosionTick && (center - lastExplosionCell).LengthHorizontalSquared <= 1)
                return;
            if (explosionsInCurrentTick >= 4)
                return;

            string dName = damType?.defName ?? string.Empty;
            string wName = weapon?.defName ?? string.Empty;
            string pName = projectile?.defName ?? string.Empty;
            string postName = postSpawnDef?.defName ?? string.Empty;
            Thing lineageOrigin = ClassLineageCombat.Current.Origin;
            Pawn caster = instigator as Pawn;

            // Only emit RWoM magical shader detonations for actual RWoM spell/weapon/golem definitions or active RWoM lineage casts!
            // Never hijack vanilla or modded non-RWoM explosions (firefoam, extinguishers, vanilla EMP grenades, CE ammo)
            // merely because the instigator pawn happens to have magic or might unlocked.
            bool isRWoM = dName.StartsWith("TM_", StringComparison.Ordinal)
                       || dName.StartsWith("Iceshard", StringComparison.Ordinal)
                       || wName.StartsWith("TM_", StringComparison.Ordinal)
                       || wName.StartsWith("SeerRing_", StringComparison.Ordinal)
                       || pName.StartsWith("Projectile_", StringComparison.Ordinal)
                       || pName.StartsWith("FlyingObject_", StringComparison.Ordinal)
                       || pName.StartsWith("Laser_", StringComparison.Ordinal)
                       || pName.StartsWith("TM_", StringComparison.Ordinal)
                       || postName == "Fog_Shadows"
                       || lineageOrigin != null
                       || instigator is Golems.TMPawnGolem;
            if (!isRWoM) return;

            lastExplosionTick = nowTick;
            lastExplosionCell = center;
            explosionsInCurrentTick++;

            Vector3 worldPos = center.ToVector3Shifted();
            float r = Mathf.Clamp(radius, 1.1f, 12f);

            // 0. Extinguish & EMP utility pulses: render a crisp, lightweight non-occluded wave ring without
            // full-screen Navier-Stokes fireballs, GenSight raycast meshes, or blinding faceted shard ejecta!
            bool isExtinguishBlast = damType == DamageDefOf.Extinguish
                || pName.IndexOf("Extinguish", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isExtinguishBlast && pName.IndexOf("Snowball", StringComparison.OrdinalIgnoreCase) < 0)
            {
                SpawnPlume(
                    map, worldPos, Mathf.Clamp(r * 0.72f, 1.4f, 4.2f), 0.52f,
                    TM_VisualSchool.Ice,
                    new Color(0.56f, 0.88f, 0.98f),
                    new Color(0.84f, 0.97f, 1.00f),
                    alphaScale: 0.58f,
                    useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.TemporalSonicRipple,
                    dirDeg: 0f, symmetry: 6f, twist: 0.85f);
                return;
            }

            bool isPureEmpPulse = (damType == DamageDefOf.EMP || pName.Equals("Projectile_EMP", StringComparison.OrdinalIgnoreCase))
                && pName.IndexOf("LightningStorm", StringComparison.OrdinalIgnoreCase) < 0
                && pName.IndexOf("LightningCloud", StringComparison.OrdinalIgnoreCase) < 0;
            if (isPureEmpPulse)
            {
                SpawnPlume(
                    map, worldPos, Mathf.Clamp(r * 0.78f, 1.6f, 5.2f), 0.58f,
                    TM_VisualSchool.Lightning,
                    new Color(0.38f, 0.76f, 1.00f),
                    new Color(0.76f, 0.94f, 1.00f),
                    alphaScale: 0.68f,
                    useLosOcclusion: false,
                    impactMode: TM_GpuImpactMode.TemporalSonicRipple,
                    dirDeg: 0f, symmetry: 8f, twist: 1.15f);
                return;
            }

            // 1. Veil of Shadows & Smoke Cloud: spawn a persistent billowing dark-umbral GPU shroud instead of a fiery bomb flash!
            if (postName == "Fog_Shadows" || pName.IndexOf("VeilOfShadow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                float dur = (postSpawnDef?.gas != null && postSpawnDef.gas.expireSeconds.max > 1f)
                    ? postSpawnDef.gas.expireSeconds.max
                    : 11.5f;
                SpawnPersistentZone(
                    map, worldPos, Mathf.Max(2.8f, r), dur,
                    TM_GpuZoneMode.BillowingShroudCloud, subRank: 1.0f,
                    primary: new Color(0.40f, 0.22f, 0.80f), glow: new Color(0.74f, 0.58f, 0.98f),
                    alphaScale: 1.05f, underPawns: false,
                    keyId: (center.x * 397) ^ (center.z * 7919) ^ 0x7E11);
                return;
            }

            if (pName.IndexOf("SmokeCloud", StringComparison.OrdinalIgnoreCase) >= 0
                || (gasType == GasType.BlindSmoke && dName.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) < 0 && dName.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) < 0))
            {
                SpawnPersistentZone(
                    map, worldPos, Mathf.Max(2.8f, r), 13.0f,
                    TM_GpuZoneMode.BillowingShroudCloud, subRank: 0.0f,
                    primary: new Color(0.52f, 0.56f, 0.64f), glow: new Color(0.78f, 0.82f, 0.90f),
                    alphaScale: 1.02f, underPawns: false,
                    keyId: (center.x * 397) ^ (center.z * 7919) ^ 0x5A0C);
                return;
            }

            if (pName.IndexOf("FogOfTorment", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                SpawnPersistentZone(
                    map, worldPos, Mathf.Max(2.6f, r), 3.6f,
                    TM_GpuZoneMode.BillowingShroudCloud, subRank: 3.0f,
                    primary: new Color(0.32f, 0.86f, 0.46f), glow: new Color(0.72f, 0.36f, 1.00f),
                    alphaScale: 0.96f, underPawns: false,
                    keyId: (center.x * 397) ^ (center.z * 7919) ^ 0xF067);
                return;
            }

            if (pName.IndexOf("PoisonFlask", StringComparison.OrdinalIgnoreCase) >= 0 || gasType == GasType.ToxGas)
            {
                SpawnPersistentZone(
                    map, worldPos, Mathf.Max(2.4f, r), 9.5f,
                    TM_GpuZoneMode.BillowingShroudCloud, subRank: 2.0f,
                    primary: new Color(0.32f, 0.92f, 0.24f), glow: new Color(0.76f, 1.00f, 0.38f),
                    alphaScale: 0.95f, underPawns: false,
                    keyId: (center.x * 397) ^ (center.z * 7919) ^ 0x9015);
            }

            TMAbilityDef abil = (lineageOrigin as Projectile_AbilityBase)?.localAbilityDef as TMAbilityDef;
            TM_VisualPalette pal = ResolveExplosionPalette(caster, abil, projectile ?? weapon, damType);
            TM_SpellVisualSignature sig = ResolveSpellSignature(abil, projectile ?? weapon, pal, isProjectileHit: false);

            // True explosions force ExplosivePlume unless the ability has a dedicated crystal/necro/ripple/lichtenberg signature
            TM_GpuImpactMode expMode = (sig.Mode == TM_GpuImpactMode.CrystalEarthSpikes
                || sig.Mode == TM_GpuImpactMode.TemporalSonicRipple
                || sig.Mode == TM_GpuImpactMode.NecroCryptAwaken
                || sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg)
                ? sig.Mode
                : TM_GpuImpactMode.ExplosivePlume;

            Vector3 casterPosForAim = caster != null && caster.Spawned ? SafeDrawPos(caster) : worldPos;
            float aimDeg = caster != null && caster.Spawned
                ? Mathf.Atan2(worldPos.x - casterPosForAim.x, worldPos.z - casterPosForAim.z) * Mathf.Rad2Deg
                : 0f;

            SpawnPlume(
                map, worldPos, r, Mathf.Clamp(0.62f + r * 0.13f, 0.65f, 2.10f), pal.School, sig.Primary, sig.Glow,
                alphaScale: 1.0f, useLosOcclusion: expMode == TM_GpuImpactMode.ExplosivePlume && r >= 2.1f,
                impactMode: expMode, dirDeg: aimDeg, symmetry: sig.Symmetry, twist: sig.Twist);

            if (expMode == TM_GpuImpactMode.ExplosivePlume || sig.EmitBallisticEjecta)
            {
                SpawnEjecta(map, worldPos, Mathf.Clamp(r * 0.55f, 0.70f, 3.0f), pal.School, sig.Primary, sig.Glow, Mathf.Clamp(0.85f + r * 0.08f, 0.85f, 1.65f));
            }
        }

        private static TM_VisualPalette ResolveExplosionPalette(Pawn caster, TMAbilityDef ability, ThingDef projOrWeapon, DamageDef damType)
        {
            string tag = ((damType?.defName ?? "") + " " + (projOrWeapon?.defName ?? "")).ToLowerInvariant();
            if (tag.Contains("necro") || tag.Contains("miasma"))
                return new TM_VisualPalette(TM_VisualSchool.Shadow, new Color(0.20f, 0.92f, 0.34f), new Color(0.58f, 1.00f, 0.44f), null, null);
            if (tag.Contains("void"))
                return new TM_VisualPalette(TM_VisualSchool.Shadow, new Color(0.92f, 0.14f, 0.28f), new Color(0.56f, 0.12f, 0.88f), null, null);
            if (damType == DamageDefOf.Flame || damType == DamageDefOf.Burn)
                return TM_SchoolVisualProfile.ResolvePalette(caster, ability, projOrWeapon).School == TM_VisualSchool.Fire
                    ? TM_SchoolVisualProfile.ResolvePalette(caster, ability, projOrWeapon)
                    : new TM_VisualPalette(TM_VisualSchool.Fire, new Color(1.00f, 0.52f, 0.16f), new Color(1.00f, 0.82f, 0.42f), null, null);
            if (damType == DamageDefOf.Frostbite || tag.Contains("ice") || tag.Contains("snow") || tag.Contains("frost"))
                return new TM_VisualPalette(TM_VisualSchool.Ice, new Color(0.58f, 0.90f, 1.00f), new Color(0.24f, 0.72f, 1.00f), null, null);
            if (damType == DamageDefOf.EMP || tag.Contains("lightning") || tag.Contains("shock"))
                return new TM_VisualPalette(TM_VisualSchool.Lightning, new Color(0.68f, 0.86f, 1.00f), new Color(0.32f, 0.58f, 1.00f), null, null);

            return TM_SchoolVisualProfile.ResolvePalette(caster, ability, projOrWeapon);
        }

        // =====================================================================
        // PER-FRAME STEP & GPU RENDER (CALLED BY MapComponent_TMVfx)
        // =====================================================================

        public static void StepAndDraw(Map map, float dt, float intensity)
        {
            if (map == null || !UnityData.IsInMainThread) return;
            if (!TM_WaylithShaderEngine.UseGpuShaders)
            {
                if (Plumes.Count > 0 || Beams.Count > 0 || Arcs.Count > 0 || Ejecta.Count > 0 || Zones.Count > 0)
                    ClearMapResources(null);
                return;
            }

            if (Find.CameraDriver != null)
                TM_WaylithShaderEngine.PrewarmIfNeeded(Find.CameraDriver.MapPosition.ToVector3Shifted());

            float tierVal = TM_WaylithShaderEngine.TierShaderValue;
            float now = Time.realtimeSinceStartup;
            var block = TM_WaylithShaderEngine.SharedBlock;

            // 0. Continuous Multi-Second Storms, Volumetric Smoke/Shadow Shrouds, Chrono/Gravity Domes & Shields
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                ActiveZone zn = Zones[i];
                if (zn.Map != map) continue;
                zn.Age += dt;
                if (zn.TrackAnchor != null)
                {
                    if (zn.TrackAnchor.Spawned && zn.TrackAnchor.Map == map)
                        zn.Center = zn.TrackAnchor.DrawPos;
                    else if (zn.EndWhenAnchorVanishes && zn.Duration - zn.Age > 0.55f)
                        zn.Duration = zn.Age + 0.55f;
                }

                if (zn.Age >= zn.Duration)
                {
                    Zones.RemoveAt(i);
                    continue;
                }
                Zones[i] = zn;

                if (zn.Center.ToIntVec3().Fogged(map)) continue;
                float fadeIn = Mathf.Clamp01(zn.Age / 0.32f);
                float fadeOut = Mathf.Clamp01((zn.Duration - zn.Age) / 0.80f);
                float envAlpha = zn.AlphaScale * fadeIn * fadeOut;
                TryDrawImmediateZone(zn.Center, zn.Radius, zn.Mode, zn.SubRank, zn.Primary, zn.Glow, envAlpha, zn.UnderPawns, zn.TimeOffset);
            }

            // 1. Spell Impact Geometries, Plumes, Rifts, Soul Halos, Crypt Seals & Lotus Blooms
            Material plumeMat = TM_WaylithShaderEngine.PlumeEruptionMat;
            for (int i = Plumes.Count - 1; i >= 0; i--)
            {
                ActivePlume pl = Plumes[i];
                if (pl.Map != map) continue;
                pl.Age += dt;
                if (pl.Age >= pl.Duration)
                {
                    if (pl.SightMesh != null)
                        UnityEngine.Object.Destroy(pl.SightMesh);
                    Plumes.RemoveAt(i);
                    continue;
                }
                if (plumeMat == null || pl.Center.ToIntVec3().Fogged(map)) continue;

                float life01 = Mathf.Clamp01(pl.Age / pl.Duration);
                float alpha = Mathf.Clamp(intensity * pl.AlphaScale, 0.20f, 1.25f);
                Vector3 drawPos = new Vector3(pl.Center.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.022f, pl.Center.z);

                block.Clear();
                block.SetVector(TM_WaylithShaderEngine.PropStage, new Vector4(pl.Center.x, pl.Center.z, life01, pl.Radius));
                block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, (float)pl.School, now, pl.Seed));
                block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(pl.Primary.r, pl.Primary.g, pl.Primary.b, alpha));
                block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(pl.Glow.r, pl.Glow.g, pl.Glow.b, 1f));
                block.SetVector(TM_WaylithShaderEngine.PropSpellSig, new Vector4((float)pl.ImpactMode, pl.DirRad, pl.Symmetry, pl.Twist));

                if (pl.SightMesh != null)
                {
                    Graphics.DrawMesh(pl.SightMesh, Matrix4x4.Translate(drawPos), plumeMat, 0, null, 0, block);
                }
                else
                {
                    float extent = pl.Radius * 4.8f + 3.2f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(drawPos, Quaternion.identity, new Vector3(extent, 1f, extent)), plumeMat, 0, null, 0, block);
                }
            }

            // 2. Channeled / Instant Energy Beams, Sky Pillars & Ethereal Soul Tethers
            Material beamMat = TM_WaylithShaderEngine.EnergyBeamMat;
            for (int i = Beams.Count - 1; i >= 0; i--)
            {
                ActiveBeam bm = Beams[i];
                if (bm.Map != map) continue;
                bm.Age += dt;
                if (bm.TrackStart != null && bm.TrackStart.Spawned && bm.TrackStart.Map == map)
                    bm.Start = bm.TrackStart.DrawPos;
                if (bm.TrackEnd != null && bm.TrackEnd.Spawned && bm.TrackEnd.Map == map)
                    bm.End = bm.TrackEnd.DrawPos;

                float rel = bm.Age > bm.HoldDuration ? (bm.Age - bm.HoldDuration) : -1f;
                if (rel >= 0.25f)
                {
                    Beams.RemoveAt(i);
                    continue;
                }
                Beams[i] = bm;

                if (beamMat == null) continue;
                TryDrawImmediateBeam(bm.Start, bm.End, bm.Age + 0.16f, rel, bm.WidthScale, bm.Mode > 0.5f && bm.Mode < 1.5f, bm.School, bm.Rank, bm.Primary, bm.Glow, (int)bm.Seed, explicitMode: bm.Mode);
            }

            // 3. Martial Crescent Slashes & Blade Cyclones
            Material arcMat = TM_WaylithShaderEngine.MartialArcMat;
            for (int i = Arcs.Count - 1; i >= 0; i--)
            {
                ActiveArc ar = Arcs[i];
                if (ar.Map != map) continue;
                ar.Age += dt;
                if (ar.TrackCenter != null && ar.TrackCenter.Spawned && ar.TrackCenter.Map == map)
                    ar.Center = ar.TrackCenter.DrawPos;

                if (ar.Age >= ar.Duration)
                {
                    Arcs.RemoveAt(i);
                    continue;
                }
                Arcs[i] = ar;

                if (arcMat == null || ar.Center.ToIntVec3().Fogged(map)) continue;

                float life01 = Mathf.Clamp01(ar.Age / ar.Duration);
                Vector3 pos = new Vector3(ar.Center.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.025f, ar.Center.z);
                float extent = ar.Radius * 3.1f + 1.2f;

                block.Clear();
                block.SetVector(TM_WaylithShaderEngine.PropArc, new Vector4(ar.Center.x, ar.Center.z, ar.Radius, ar.AimRad));
                block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, ar.ArcSpan, life01, ar.Seed));
                block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(ar.Primary.r, ar.Primary.g, ar.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
                block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(ar.Glow.r, ar.Glow.g, ar.Glow.b, 1f));

                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(extent, 1f, extent)), arcMat, 0, null, 0, block);
            }

            // 4. Zero-CPU GPU Ballistic Ejecta (Sparks, Shards & Forks)
            Material ejMat = TM_WaylithShaderEngine.EjectaMat;
            for (int i = Ejecta.Count - 1; i >= 0; i--)
            {
                ActiveEjecta ej = Ejecta[i];
                if (ej.Map != map) continue;
                ej.Age += dt;
                if (ej.Age >= ej.Duration)
                {
                    Ejecta.RemoveAt(i);
                    continue;
                }
                Ejecta[i] = ej;

                if (ejMat == null || ej.Center.ToIntVec3().Fogged(map)) continue;
                Mesh ejMesh = TM_WaylithShaderEngine.GetPooledEjectaMesh(ej.Seed);
                if (ejMesh == null) continue;

                Vector3 pos = new Vector3(ej.Center.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.03f, ej.Center.z);
                block.Clear();
                block.SetVector(TM_WaylithShaderEngine.PropParams, new Vector4(ej.Age, tierVal, ej.Scale, (float)ej.School));
                block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(ej.Primary.r, ej.Primary.g, ej.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.20f)));
                block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(ej.Glow.r, ej.Glow.g, ej.Glow.b, ej.GravityFactor));

                Graphics.DrawMesh(ejMesh, Matrix4x4.Translate(pos), ejMat, 0, null, 0, block);
            }
        }

        private static bool HasAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                    return true;
            return false;
        }
    }

    /// <summary>
    /// Hooks Verse.Explosion.StartExplosion directly so BOTH GenExplosion.DoExplosion AND all manual
    /// GenSpawn.Spawn(ThingDefOf.Explosion) -> StartExplosion calls (Fireclaw, Overwhelm, LightningCloud,
    /// Fireball/Snowball/Icebolt clusters, Teleport, Wands, SeerRings, FlyingObject_Advanced_Icebolt/DemonFlight)
    /// emit GPU shader plumes and persistent smoke/shadow shrouds!
    /// </summary>
    [HarmonyPatch(typeof(Explosion), nameof(Explosion.StartExplosion))]
    internal static class Patch_Explosion_StartExplosion_WaylithGpuVfx
    {
        private static void Postfix(Explosion __instance)
        {
            if (__instance == null || __instance.Map == null) return;
            TM_GpuSkillVfxDirector.NotifyRWoMExplosion(
                __instance.Map,
                __instance.Position,
                __instance.radius,
                __instance.damType,
                __instance.instigator,
                __instance.weapon,
                __instance.projectile,
                __instance.postExplosionGasType,
                __instance.postExplosionSpawnThingDef);
        }
    }
}
