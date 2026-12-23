using System;
using System.Linq;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    public enum TM_VisualSchool
    {
        Arcane = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Holy = 4,
        Shadow = 5,
        Blood = 6,
        Nature = 7,
        Chrono = 8,
        Mind = 9,
        Martial = 10
    }

    public readonly struct TM_VisualPalette
    {
        public readonly TM_VisualSchool School;
        public readonly Color Primary;
        public readonly Color Glow;
        public readonly string FlightVfxDefName;
        public readonly string ImpactVfxDefName;
        public readonly string AspectDefName;

        public TM_VisualPalette(TM_VisualSchool school, Color primary, Color glow, string flightVfx, string impactVfx, string aspectDefName = null)
        {
            School = school;
            Primary = primary;
            Glow = glow;
            FlightVfxDefName = flightVfx;
            ImpactVfxDefName = impactVfx;
            AspectDefName = aspectDefName;
        }
    }

    /// <summary>
    /// Classifies RWoM abilities, projectiles, and pawns into restrained, RimWorld-friendly
    /// visual palettes, resolves Rank 0..III scaling, and applies rare Elemental Visual Aspects.
    /// </summary>
    public static class TM_SchoolVisualProfile
    {
        public delegate bool AspectPaletteOverrideResolver(Pawn pawn, TM_VisualSchool school, out Color primary, out Color glow, out string aspectDefName);
        public static AspectPaletteOverrideResolver AspectOverrideHook;

        public static float EffectiveVfxIntensity()
            => ModOptions.Settings.Instance != null
                ? ModOptions.Settings.ClampVfxIntensity(ModOptions.Settings.Instance.vfxIntensity)
                : 0.85f;

        /// <summary>
        /// Tasteful Rank 0..III visual scale curve (1.00x -> 1.13x -> 1.26x -> 1.40x).
        /// Noticeable progression without screen-blinding bloat.
        /// </summary>
        public static float RankScaleFactor(int rank)
        {
            int r = Mathf.Clamp(rank, 0, 3);
            return 1f + r * 0.13f + (r == 3 ? 0.01f : 0f);
        }

        public static int ResolveAbilityRank(Pawn caster, TMAbilityDef ability)
        {
            if (caster == null || ability == null) return 0;

            int best = 0;

            // 1. Class Progression 2.0 FiniteSkillTrees
            try
            {
                string ownerId = FiniteSkillTrees.OwnerId(ability.defName);
                if (!string.IsNullOrEmpty(ownerId) && FiniteSkillTrees.Owns(caster, ownerId))
                {
                    int lines = FiniteSkillTrees.LineCount(ownerId);
                    for (int l = 0; l < lines; l++)
                        best = Mathf.Max(best, FiniteSkillTrees.Rank(caster, ownerId, l));
                }
            }
            catch
            {
                // Safe fallback if progression tables are uninitialized in isolated unit fixtures.
            }

            // 2. Classic / Hybrid MagicData
            var magic = caster.GetCompAbilityUserMagic();
            if (magic?.MagicData != null)
            {
                var mp = magic.MagicData.AllMagicPowers?.FirstOrDefault(p =>
                    p?.abilityDef == ability || (p?.TMabilityDefs != null && p.TMabilityDefs.Contains(ability)));
                if (mp != null)
                    best = Mathf.Max(best, mp.level);

                var pwr = magic.MagicData.GetSkill_Power(ability);
                if (pwr != null)
                    best = Mathf.Max(best, pwr.level);
            }

            // 3. Classic / Hybrid MightData
            var might = caster.GetCompAbilityUserMight();
            if (might?.MightData != null)
            {
                var wp = might.MightData.AllMightPowers?.FirstOrDefault(p =>
                    p?.abilityDef == ability || (p?.TMabilityDefs != null && p.TMabilityDefs.Contains(ability)));
                if (wp != null)
                    best = Mathf.Max(best, wp.level);

                var pwr = might.MightData.GetSkill_Power(ability);
                if (pwr != null)
                    best = Mathf.Max(best, pwr.level);
            }

            return Mathf.Clamp(best, 0, 3);
        }

        public static TM_VisualPalette ResolvePalette(Pawn caster, TMAbilityDef ability = null, ThingDef projectileDef = null)
        {
            TM_VisualSchool school = ClassifySchool(caster, ability, projectileDef);
            GetDefaultSchoolColors(school, out Color primary, out Color glow, out string flightDef, out string impactDef);

            string aspectId = null;
            if (caster != null && AspectOverrideHook != null &&
                AspectOverrideHook(caster, school, out Color ovPrimary, out Color ovGlow, out string ovId))
            {
                primary = ovPrimary;
                glow = ovGlow;
                aspectId = ovId;
            }

            return new TM_VisualPalette(school, primary, glow, flightDef, impactDef, aspectId);
        }

        public static TM_VisualSchool ClassifySchool(Pawn caster, TMAbilityDef ability = null, ThingDef projectileDef = null)
        {
            string key = ((ability?.defName ?? string.Empty) + " " + (projectileDef?.defName ?? string.Empty)).ToLowerInvariant();

            if (ability != null && (ability.staminaCost > 0f || ability.chiCost > 0f) && ability.manaCost <= 0f && ability.bloodCost <= 0f)
                return TM_VisualSchool.Martial;

            if (ability != null && ability.manaCost <= 0f && ability.bloodCost <= 0f && IsCustomFighterAbility(ability))
                return TM_VisualSchool.Martial;

            if (ability != null && ability.bloodCost > 0f)
                return TM_VisualSchool.Blood;

            if (ContainsAny(key, "quickreload", "tacticaldive", "gasgrenade", "fullmetaljacket", "volley", "bulletstorm", "blastingzone", "coverfire", "nanoseeker", "gunflame", "breakstep", "breachfire"))
                return TM_VisualSchool.Martial;

            if (ContainsAny(key, "fire", "flame", "ignite", "heat", "sunfire", "meteor", "scorch", "inferno", "ember", "blaze"))
                return TM_VisualSchool.Fire;
            if (ContainsAny(key, "ice", "frost", "snow", "blizzard", "hail", "cold", "freeze", "glacier"))
                return TM_VisualSchool.Ice;
            if (ContainsAny(key, "lightning", "storm", "thunder", "emp", "shock", "charge", "electro"))
                return TM_VisualSchool.Lightning;
            if (ContainsAny(key, "blood", "crimson", "rend", "hemogen"))
                return TM_VisualSchool.Blood;
            if (ContainsAny(key, "heal", "holy", "light", "purif", "ward", "bless", "prayer", "paladin", "shield", "valiant", "sunlight"))
                return TM_VisualSchool.Holy;
            if (ContainsAny(key, "death", "necro", "undead", "corpse", "lich", "shadow", "dark", "curse", "fog", "atrophy", "scorn"))
                return TM_VisualSchool.Shadow;
            if (ContainsAny(key, "druid", "nature", "thorn", "regrow", "poison", "earth", "stone", "boulder", "briar", "vine", "soothe", "beast"))
                return TM_VisualSchool.Nature;
            if (ContainsAny(key, "time", "chrono", "accelerate", "reverse", "recall", "prediction", "tech", "sabotage"))
                return TM_VisualSchool.Chrono;
            if (ContainsAny(key, "bard", "lullaby", "hymn", "concert", "finale", "empath", "calm", "kindle", "burden", "mind", "psionic"))
                return TM_VisualSchool.Mind;
            if (ContainsAny(key, "arrow", "shot", "sniper", "cleave", "slash", "blade", "strike", "grapple", "whirlwind", "charge"))
                return TM_VisualSchool.Martial;

            if (caster != null)
                return ClassifyPawnSchool(caster);

            return TM_VisualSchool.Arcane;
        }

        public static TM_VisualPalette ResolvePaletteForSchool(Pawn caster, TM_VisualSchool school)
        {
            GetDefaultSchoolColors(school, out Color primary, out Color glow, out string flightDef, out string impactDef);

            string aspectId = null;
            if (caster != null && AspectOverrideHook != null &&
                AspectOverrideHook(caster, school, out Color ovPrimary, out Color ovGlow, out string ovId))
            {
                primary = ovPrimary;
                glow = ovGlow;
                aspectId = ovId;
            }

            return new TM_VisualPalette(school, primary, glow, flightDef, impactDef, aspectId);
        }

        public static bool TryClassifyDisciplineSchool(string id, out TM_VisualSchool school)
        {
            school = TM_VisualSchool.Arcane;
            if (string.IsNullOrEmpty(id)) return false;

            switch (id)
            {
                case "rwom.arcanist":
                case "Arcanist":
                case "rwom.summoner":
                case "Summoner":
                case "rwom.enchanter":
                case "Enchanter":
                case "rwom.golemancer":
                case "TM_Golemancer":
                case "rwom.chaos":
                case "ChaosMage":
                    school = TM_VisualSchool.Arcane;
                    return true;
                case "rwom.fire":
                case "InnerFire":
                    school = TM_VisualSchool.Fire;
                    return true;
                case "rwom.ice":
                case "HeartOfFrost":
                    school = TM_VisualSchool.Ice;
                    return true;
                case "rwom.lightning":
                case "StormBorn":
                case "rwom.weather":
                case "TM_WeatherMage":
                case "rwom.shaman":
                case "TM_Shaman":
                    school = TM_VisualSchool.Lightning;
                    return true;
                case "rwom.priest":
                case "Priest":
                case "rwom.paladin":
                case "Paladin":
                case "rwom.brightmage":
                case "TM_Brightmage":
                    school = TM_VisualSchool.Holy;
                    return true;
                case "rwom.necromancer":
                case "Necromancer":
                case "Lich":
                case "rwom.shadow":
                case "rwom.shadowwalker":
                case "TM_TheShadow":
                case "rwom.warlock":
                case "Warlock":
                case "rwom.succubus":
                case "Succubus":
                    school = TM_VisualSchool.Shadow;
                    return true;
                case "rwom.bloodmage":
                case "BloodMage":
                    school = TM_VisualSchool.Blood;
                    return true;
                case "rwom.druid":
                case "Druid":
                case "rwom.geomancer":
                case "Geomancer":
                case "rwom.apothecary":
                case "TM_Apothecary":
                    school = TM_VisualSchool.Nature;
                    return true;
                case "rwom.chronomancer":
                case "Chronomancer":
                case "rwom.technomancer":
                case "Technomancer":
                    school = TM_VisualSchool.Chrono;
                    return true;
                case "rwom.bard":
                case "TM_Bard":
                case "rwom.empath":
                case "TM_Empath":
                case "rwom.psionic":
                case "TM_Psionic":
                    school = TM_VisualSchool.Mind;
                    return true;
                case "rwom.gladiator":
                case "Gladiator":
                case "rwom.bladedancer":
                case "Bladedancer":
                case "rwom.sniper":
                case "TM_Sniper":
                case "rwom.ranger":
                case "Ranger":
                case "rwom.commander":
                case "TM_Commander":
                case "rwom.deathknight":
                case "DeathKnight":
                case "rwom.monk":
                case "TM_Monk":
                case "rwom.faceless":
                case "Faceless":
                case "rwom.supersoldier":
                case "TM_SuperSoldier":
                case "rwom.gunslinger":
                case "TM_Gunslinger":
                    school = TM_VisualSchool.Martial;
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsCustomFighterAbility(TMAbilityDef ability)
        {
            if (ability == null) return false;
            try
            {
                var classes = TM_ClassUtility.CustomClasses;
                if (classes == null) return false;
                for (int i = 0; i < classes.Count; i++)
                {
                    var cc = classes[i];
                    if (cc == null || !cc.isFighter || cc.isMage) continue;
                    if (cc.classFighterAbilities != null && cc.classFighterAbilities.Contains(ability))
                        return true;
                    if (ability.learnItem != null && cc.learnableSkills != null && cc.learnableSkills.Contains(ability.learnItem))
                        return true;
                    if (ability.requiredHediff != null && cc.classHediff == ability.requiredHediff)
                        return true;
                }
            }
            catch
            {
                // Safe fallback in isolated unit fixtures without TM_CustomClasses initialized.
            }
            return false;
        }

        public static bool IsCustomFighterTrait(string traitDefName)
        {
            if (string.IsNullOrEmpty(traitDefName)) return false;
            try
            {
                var classes = TM_ClassUtility.CustomClasses;
                if (classes == null) return false;
                for (int i = 0; i < classes.Count; i++)
                {
                    var cc = classes[i];
                    if (cc == null || !cc.isFighter || cc.isMage) continue;
                    if (cc.classTrait != null && cc.classTrait.defName == traitDefName)
                        return true;
                }
            }
            catch
            {
                // Safe fallback in isolated unit fixtures.
            }
            return false;
        }

        public static TM_VisualSchool ClassifyPawnSchool(Pawn pawn)
        {
            if (pawn == null) return TM_VisualSchool.Arcane;

            if (ClassAuraPreference.TryResolveSelectedSchool(pawn, out TM_VisualSchool chosen))
                return chosen;

            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                foreach (var d in state.Disciplines)
                {
                    if (d?.ClassId == null) continue;
                    if (TryClassifyDisciplineSchool(d.ClassId, out TM_VisualSchool s))
                        return s;
                    if (d.Domain != DisciplineDomain.Magic && d.Domain != DisciplineDomain.WarriorMage)
                        return TM_VisualSchool.Martial;
                }
            }

            var traits = pawn.story?.traits;
            if (traits != null)
            {
                var all = traits.allTraits;
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        string defName = all[i]?.def?.defName;
                        if (TryClassifyDisciplineSchool(defName, out TM_VisualSchool s))
                            return s;
                        if (IsCustomFighterTrait(defName))
                            return TM_VisualSchool.Martial;
                    }
                }
            }

            var might = pawn.GetCompAbilityUserMight();
            var magic = pawn.GetCompAbilityUserMagic();
            if (might?.IsMightUser == true && magic?.IsMagicUser != true)
                return TM_VisualSchool.Martial;

            return TM_VisualSchool.Arcane;
        }

        public static void GetDefaultSchoolColors(
            TM_VisualSchool school,
            out Color primary,
            out Color glow,
            out string flightDef,
            out string impactDef)
        {
            flightDef = "TM_Vfx_BoltFlight";
            impactDef = "TM_Vfx_SpellImpact";

            switch (school)
            {
                case TM_VisualSchool.Fire:
                    primary = new Color(1.00f, 0.56f, 0.18f);
                    glow = new Color(0.96f, 0.34f, 0.08f);
                    break;
                case TM_VisualSchool.Ice:
                    primary = new Color(0.62f, 0.90f, 1.00f);
                    glow = new Color(0.22f, 0.68f, 0.96f);
                    flightDef = "TM_Vfx_ShardFlight";
                    break;
                case TM_VisualSchool.Lightning:
                    primary = new Color(0.72f, 0.88f, 1.00f);
                    glow = new Color(0.32f, 0.58f, 1.00f);
                    flightDef = "TM_Vfx_LightningFlight";
                    impactDef = "TM_Vfx_LightningImpact";
                    break;
                case TM_VisualSchool.Holy:
                    primary = new Color(1.00f, 0.94f, 0.64f);
                    glow = new Color(0.96f, 0.76f, 0.28f);
                    impactDef = "TM_Vfx_HolyPulse";
                    break;
                case TM_VisualSchool.Shadow:
                    primary = new Color(0.58f, 0.38f, 0.88f);
                    glow = new Color(0.26f, 0.82f, 0.52f);
                    break;
                case TM_VisualSchool.Blood:
                    primary = new Color(0.92f, 0.18f, 0.26f);
                    glow = new Color(0.66f, 0.06f, 0.14f);
                    break;
                case TM_VisualSchool.Nature:
                    primary = new Color(0.42f, 0.88f, 0.44f);
                    glow = new Color(0.18f, 0.66f, 0.28f);
                    break;
                case TM_VisualSchool.Chrono:
                    primary = new Color(0.42f, 0.94f, 0.88f);
                    glow = new Color(0.16f, 0.72f, 0.78f);
                    break;
                case TM_VisualSchool.Mind:
                    primary = new Color(0.98f, 0.68f, 0.44f);
                    glow = new Color(0.92f, 0.44f, 0.72f);
                    impactDef = "TM_Vfx_HolyPulse";
                    break;
                case TM_VisualSchool.Martial:
                    primary = new Color(0.94f, 0.76f, 0.42f);
                    glow = new Color(0.84f, 0.42f, 0.20f);
                    flightDef = "TM_Vfx_ShardFlight";
                    break;
                default: // Arcane
                    primary = new Color(0.76f, 0.52f, 1.00f);
                    glow = new Color(0.48f, 0.26f, 0.96f);
                    break;
            }
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }
    }
}
