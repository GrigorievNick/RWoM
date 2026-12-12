using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class SpellMastery
    {
        // The job choice numbers are serialized. Append new choices without renumbering.
        internal sealed class Choice
        {
            internal readonly int Number;
            internal readonly string Id, Spell, Scroll;
            internal readonly string ClassId;
            internal readonly string AbilityDefName;
            internal readonly float DamageFactor;
            internal readonly float RadiusFactor;
            internal readonly float ManaCostFactor;
            internal readonly float CooldownFactor;

            internal int Magicyte => Scroll == null ? 200 : 100;

            internal Choice(
                int number,
                string id,
                string spell,
                string scroll,
                string classId = null,
                string abilityDefName = null,
                float damageFactor = 1f,
                float radiusFactor = 1f,
                float manaCostFactor = 1f,
                float cooldownFactor = 1f)
            {
                Number = number;
                Id = id;
                Spell = spell;
                Scroll = scroll;
                ClassId = classId;
                AbilityDefName = abilityDefName;
                DamageFactor = damageFactor;
                RadiusFactor = radiusFactor;
                ManaCostFactor = manaCostFactor;
                CooldownFactor = cooldownFactor;
            }

            internal TMAbilityDef Ability
            {
                get
                {
                    if (Spell == "rwom.tm_fireball") return TorannMagicDefOf.TM_Fireball;
                    if (Spell == "rwom.tm_heal") return TorannMagicDefOf.TM_Heal;
                    return !string.IsNullOrEmpty(AbilityDefName)
                        ? DefDatabase<TMAbilityDef>.GetNamedSilentFail(AbilityDefName)
                        : null;
                }
            }
        }

        internal static readonly Choice[] Choices =
        {
            // Original serialized choices 1..4 (NEVER renumber)
            new(1, "focus", "rwom.tm_fireball", null, "rwom.fire", "TM_Fireball", damageFactor: 1.25f),
            new(2, "reach", "rwom.tm_fireball", null, "rwom.fire", "TM_Fireball", radiusFactor: 1.25f),
            new(3, "depth", "rwom.tm_heal", "SpellOf_Heal", null, "TM_Heal", damageFactor: 1.25f),
            new(4, "breadth", "rwom.tm_heal", "SpellOf_Heal", null, "TM_Heal", radiusFactor: 1.25f, manaCostFactor: 0.85f),

            // Block 5 — SpellMastery 2.0 across 18 combat & specialized mages (5..40)
            new(5, "permafrost", "rwom.tm_blizzard", null, "rwom.ice", "TM_Blizzard", damageFactor: 1.25f),
            new(6, "whiteout", "rwom.tm_blizzard", null, "rwom.ice", "TM_Blizzard", radiusFactor: 1.30f, manaCostFactor: 0.80f),

            new(7, "arc_overload", "rwom.tm_lightningbolt", null, "rwom.lightning", "TM_LightningBolt", damageFactor: 1.25f),
            new(8, "storm_chain", "rwom.tm_lightningbolt", null, "rwom.lightning", "TM_LightningBolt", radiusFactor: 1.20f, cooldownFactor: 0.80f),

            new(9, "arcane_lance", "rwom.tm_magicmissile", null, "rwom.arcanist", "TM_MagicMissile", damageFactor: 1.30f),
            new(10, "astral_salvo", "rwom.tm_magicmissile", null, "rwom.arcanist", "TM_MagicMissile", manaCostFactor: 0.85f, cooldownFactor: 0.75f),

            new(11, "slag_shatter", "rwom.tm_meteor", null, "rwom.geomancer", "TM_Meteor", damageFactor: 1.35f, cooldownFactor: 0.85f),
            new(12, "ore_core", "rwom.tm_meteor", null, "rwom.geomancer", "TM_Meteor", manaCostFactor: 0.85f),

            new(13, "overclock_grid", "rwom.tm_technoturret", null, "rwom.technomancer", "TM_TechnoTurret", damageFactor: 1.25f, cooldownFactor: 0.85f),
            new(14, "fortified_shell", "rwom.tm_technoturret", null, "rwom.technomancer", "TM_TechnoTurret", manaCostFactor: 0.75f),

            new(15, "crimson_pyre", "rwom.tm_igniteblood", null, "rwom.bloodmage", "TM_IgniteBlood", damageFactor: 1.30f),
            new(16, "sanguine_siphon", "rwom.tm_igniteblood", null, "rwom.bloodmage", "TM_IgniteBlood", manaCostFactor: 0.85f, cooldownFactor: 0.85f),

            new(17, "soul_rend", "rwom.tm_deathbolt", null, "rwom.necromancer", "TM_DeathBolt", damageFactor: 1.30f),
            new(18, "grave_chill", "rwom.tm_deathbolt", null, "rwom.necromancer", "TM_DeathBolt", radiusFactor: 1.25f, manaCostFactor: 0.80f),

            new(19, "titan_binding", "rwom.tm_summonelemental", null, "rwom.summoner", "TM_SummonElemental", damageFactor: 1.25f),
            new(20, "planar_conduit", "rwom.tm_summonelemental", null, "rwom.summoner", "TM_SummonElemental", manaCostFactor: 0.75f, cooldownFactor: 0.80f),

            new(21, "ironthorn", "rwom.tm_briarpatch", null, "rwom.druid", "TM_BriarPatch", damageFactor: 1.30f),
            new(22, "verdant_bloom", "rwom.tm_briarpatch", null, "rwom.druid", "TM_BriarPatch", manaCostFactor: 0.80f, cooldownFactor: 0.80f),

            new(23, "spirit_surge", "rwom.tm_chainlightning", null, "rwom.shaman", "TM_ChainLightning", damageFactor: 1.25f),
            new(24, "totem_echo", "rwom.tm_chainlightning", null, "rwom.shaman", "TM_ChainLightning", manaCostFactor: 0.85f, cooldownFactor: 0.80f),

            new(25, "solar_lance", "rwom.tm_sunfire", null, "rwom.brightmage", "TM_Sunfire", damageFactor: 1.30f),
            new(26, "radiant_halo", "rwom.tm_sunfire", null, "rwom.brightmage", "TM_Sunfire", radiusFactor: 1.20f, manaCostFactor: 0.80f),

            new(27, "temporal_haste", "rwom.tm_acceleratetime", null, "rwom.chronomancer", "TM_AccelerateTime", cooldownFactor: 0.75f),
            new(28, "chrono_anchor", "rwom.tm_acceleratetime", null, "rwom.chronomancer", "TM_AccelerateTime", manaCostFactor: 0.75f),

            new(29, "abyssal_spike", "rwom.tm_shadowbolt", null, "rwom.warlock", "TM_ShadowBolt", damageFactor: 1.30f),
            new(30, "void_leech", "rwom.tm_shadowbolt", null, "rwom.warlock", "TM_ShadowBolt", manaCostFactor: 0.80f, cooldownFactor: 0.85f),

            new(31, "siren_pull", "rwom.tm_attraction", null, "rwom.succubus", "TM_Attraction", radiusFactor: 1.25f),
            new(32, "dread_charm", "rwom.tm_attraction", null, "rwom.succubus", "TM_Attraction", manaCostFactor: 0.80f, cooldownFactor: 0.75f),

            new(33, "entropy_surge", "rwom.tm_eyeofthestorm", null, "rwom.chaos", "TM_EyeOfTheStorm", damageFactor: 1.30f),
            new(34, "stabilized_flux", "rwom.tm_eyeofthestorm", null, "rwom.chaos", "TM_EyeOfTheStorm", manaCostFactor: 0.75f, cooldownFactor: 0.80f),

            new(35, "adamant_bastion", "rwom.tm_livingwall", null, "rwom.golemancer", "TM_LivingWall", damageFactor: 1.35f),
            new(36, "rune_artillery", "rwom.tm_livingwall", null, "rwom.golemancer", "TM_LivingWall", manaCostFactor: 0.85f, cooldownFactor: 0.80f),

            new(37, "sacred_purge", "rwom.tm_purify", null, "rwom.priest", "TM_Purify", radiusFactor: 1.25f),
            new(38, "gentle_grace", "rwom.tm_purify", null, "rwom.priest", "TM_Purify", manaCostFactor: 0.75f, cooldownFactor: 0.75f),

            new(39, "monsoon_blessing", "rwom.tm_weatherfertilerain", null, WeatherMageProgression.Id, "TM_WeatherFertileRain", radiusFactor: 1.25f),
            new(40, "tempest_fury", "rwom.tm_weatherfertilerain", null, WeatherMageProgression.Id, "TM_WeatherFertileRain", manaCostFactor: 0.80f, cooldownFactor: 0.80f)
        };

        private static List<MagicPower> ClassPowerList(MagicData data, string classId)
        {
            if (data == null || string.IsNullOrEmpty(classId)) return null;
            switch (classId)
            {
                case "rwom.fire": return data.MagicPowersIF;
                case "rwom.ice": return data.MagicPowersHoF;
                case "rwom.lightning": return data.MagicPowersSB;
                case "rwom.arcanist": return data.MagicPowersA;
                case "rwom.geomancer": return data.MagicPowersG;
                case "rwom.technomancer": return data.MagicPowersT;
                case "rwom.bloodmage": return data.MagicPowersBM;
                case "rwom.necromancer": return data.MagicPowersN;
                case "rwom.summoner": return data.MagicPowersS;
                case "rwom.druid": return data.MagicPowersD;
                case "rwom.shaman": return data.MagicPowersShaman;
                case "rwom.brightmage": return data.MagicPowersBrightmage;
                case "rwom.chronomancer": return data.MagicPowersC;
                case "rwom.warlock": return data.MagicPowersWD;
                case "rwom.succubus": return data.MagicPowersSD;
                case "rwom.chaos": return data.MagicPowersCM;
                case "rwom.golemancer": return data.MagicPowersGolemancer;
                case "rwom.priest": return data.MagicPowersPR;
                case "rwom.paladin": return data.MagicPowersP;
                case "rwom.weather": return data.MagicPowersWeather;
                default: return null;
            }
        }

        private static bool MatchesAbilityFamily(MagicPower power, TMAbilityDef target)
        {
            if (power == null || !power.learned || target == null || power.TMabilityDefs == null) return false;
            if (power.TMabilityDefs.Contains(target)) return true;
            string root = target.defName;
            return !string.IsNullOrEmpty(root)
                && power.TMabilityDefs.Any(a => a?.defName != null
                    && (a.defName == root || a.defName.StartsWith(root + "_", StringComparison.Ordinal)));
        }

        internal static bool Eligible(Pawn pawn, Choice choice, out ClassProgressionState state)
        {
            state = null;
            var ability = choice?.Ability;
            if (ability == null || !ClassIdentity.TryGetState(pawn, out state)
                || !state.Disciplines.Any(d => d?.Domain == DisciplineDomain.Magic
                    && (d.Stage == InitiationStage.Master || d.Stage == InitiationStage.Ascended))
                || ClassInitiation.HasLegacyClass(pawn)) return false;
            var comp = pawn.GetCompAbilityUserMagic();
            var data = comp?.ExistingMagicData;
            if (data == null) return false;
            if (choice.ClassId != "rwom.chaos" && state.Find("rwom.chaos")?.Chaos?.Contains(choice.Spell) == true) return false;

            if (ability == TorannMagicDefOf.TM_Heal)
                return comp.spell_Heal || (ClassIdentity.IsPaladin(pawn) && data.MagicPowersP.Any(p => p.learned && p.TMabilityDefs.Contains(ability)));
            if (ability == TorannMagicDefOf.TM_Fireball)
                return ClassIdentity.IsFireMage(pawn) && data.MagicPowersIF.Any(p => p.learned && p.TMabilityDefs.Contains(ability));

            if (string.IsNullOrEmpty(choice.ClassId)) return false;
            var discipline = state.Find(choice.ClassId);
            if (discipline == null || discipline.Domain != DisciplineDomain.Magic
                || (discipline.Stage != InitiationStage.Master && discipline.Stage != InitiationStage.Ascended))
                return false;

            if (choice.ClassId == "rwom.chaos")
                return data.AllMagicPowers.Any(p => MatchesAbilityFamily(p, ability));

            var powers = ClassPowerList(data, choice.ClassId);
            return powers != null && powers.Any(p => MatchesAbilityFamily(p, ability));
        }

        private static bool MatchesChoiceAbility(Choice choice, TMAbilityDef def)
        {
            if (choice == null || def == null) return false;
            var baseDef = choice.Ability;
            if (baseDef == null) return false;
            if (baseDef == def) return true;
            return !string.IsNullOrEmpty(baseDef.defName)
                && def.defName != null
                && def.defName.StartsWith(baseDef.defName + "_", StringComparison.Ordinal);
        }

        internal static string Active(Pawn pawn, PawnAbility owner)
        {
            if (pawn == null || owner?.Pawn != pawn || !(owner.AbilityUser is CompAbilityUserMagic magic)
                || !ClassIdentity.TryGetState(pawn, out var state)) return null;
            var tdef = owner.Def as TMAbilityDef;
            var choice = Choices.FirstOrDefault(c => MatchesChoiceAbility(c, tdef));
            var selected = state.Mastery(choice?.Spell);
            return selected != null && magic.AbilityData.Powers.Any(a => ReferenceEquals(a, owner))
                && Eligible(pawn, choice, out _) ? selected : null;
        }

        internal static Choice ActiveChoiceForDef(Pawn pawn, TMAbilityDef def)
        {
            if (pawn == null || def == null || !ClassIdentity.TryGetState(pawn, out var state)) return null;
            Choice firstMatch = Choices.FirstOrDefault(c => MatchesChoiceAbility(c, def));
            if (firstMatch == null) return null;
            string selectedId = state.Mastery(firstMatch.Spell);
            if (string.IsNullOrEmpty(selectedId)) return null;
            Choice active = Choices.FirstOrDefault(c => c.Spell == firstMatch.Spell && c.Id == selectedId);
            return active != null && Eligible(pawn, active, out _) ? active : null;
        }

        internal static float GetManaCostFactor(Pawn pawn, TMAbilityDef def)
            => ActiveChoiceForDef(pawn, def)?.ManaCostFactor ?? 1f;

        internal static float GetCooldownFactor(Pawn pawn, PawnAbility ability)
        {
            string id = Active(pawn, ability);
            if (string.IsNullOrEmpty(id)) return 1f;
            var tdef = ability?.Def as TMAbilityDef;
            Choice active = Choices.FirstOrDefault(c => c.Id == id && MatchesChoiceAbility(c, tdef));
            return active?.CooldownFactor ?? 1f;
        }

        internal static float GetDamageFactor(Pawn pawn, TMAbilityDef def)
            => ActiveChoiceForDef(pawn, def)?.DamageFactor ?? 1f;

        internal static float GetRadiusFactor(Pawn pawn, TMAbilityDef def)
            => ActiveChoiceForDef(pawn, def)?.RadiusFactor ?? 1f;
    }
}
