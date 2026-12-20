using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    public enum GolemRuneSlot { Torso, Arm, Leg }

    // On each golem rune recipe: which rune it carves (or that it scours) and on which kind of part
    public class GolemRuneExtension : DefModExtension
    {
        public HediffDef hediff;                 // null for a scour recipe
        public bool scour = false;
        public GolemRuneSlot slot = GolemRuneSlot.Torso;
        public int slotIndex = -1;               // scour: 0 = left / first, 1 = right / second
        public bool needsGolemEnergy = false;
    }

    public static class GolemRuneUtil
    {
        private static HashSet<HediffDef> runeDefs;

        // Hediffs that count as "a rune on this part": RoM's two plus every rune a golem rune recipe carves
        public static HashSet<HediffDef> RuneDefs
        {
            get
            {
                if (runeDefs == null)
                {
                    var defs = new HashSet<HediffDef>();
                    if (TorannMagicDefOf.TM_RuneCarvedPartHD != null) defs.Add(TorannMagicDefOf.TM_RuneCarvedPartHD);
                    if (TorannMagicDefOf.TM_ArcaneTatooPartHD != null) defs.Add(TorannMagicDefOf.TM_ArcaneTatooPartHD);
                    foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefs)
                    {
                        HediffDef h = r.GetModExtension<GolemRuneExtension>()?.hediff;
                        if (h != null) defs.Add(h);
                    }
                    runeDefs = defs;
                }
                return runeDefs;
            }
        }

        public static bool HasGolemEnergy(Pawn p) => p?.needs?.TryGetNeed<Need_GolemEnergy>() != null;

        public static bool PartHasRune(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || part == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
                if (hediffs[i]?.Part == part && RuneDefs.Contains(hediffs[i].def)) return true;
            return false;
        }

        public static bool IsSlot(Pawn pawn, BodyPartRecord part, GolemRuneSlot slot)
        {
            if (part == null || part.depth == BodyPartDepth.Inside) return false;
            switch (slot)
            {
                case GolemRuneSlot.Torso: return part == pawn.RaceProps.body.corePart;
                case GolemRuneSlot.Arm: return part.def.tags != null && part.def.tags.Contains(BodyPartTagDefOf.ManipulationLimbCore);
                case GolemRuneSlot.Leg: return part.def.tags != null && part.def.tags.Contains(BodyPartTagDefOf.MovingLimbCore);
            }
            return false;
        }

        // Parts of this kind that still exist, in body order (left before right)
        public static List<BodyPartRecord> PartsOf(Pawn pawn, GolemRuneSlot slot)
        {
            return pawn.health.hediffSet.GetNotMissingParts().Where(p => IsSlot(pawn, p, slot)).ToList();
        }

        public static int CarverLevel(Pawn carver, string label)
        {
            var skill = carver?.GetCompAbilityUserMagic()?.MagicData?.MagicPowerSkill_RuneCarving?
                .FirstOrDefault(s => s != null && s.label == label);
            return skill == null ? 0 : Mathf.Clamp(skill.level, 0, 3);
        }

        // A golemancer who learned Rune Carving and can do Crafting and Artistic
        public static bool IsRuneCarver(Pawn p)
        {
            try
            {
                var comp = p?.GetCompAbilityUserMagic();
                if (comp == null || !comp.IsMagicUser) return false;
                if (comp.customClass == null && !ClassProgression.ClassIdentity.IsGolemancer(p)) return false;
                var power = comp.MagicData?.MagicPowersGolemancer?.FirstOrDefault(x => x != null && x.abilityDef == TorannMagicDefOf.TM_RuneCarving);
                if (power == null || !power.learned) return false;
                if (p.skills == null) return false;
                return !p.skills.GetSkill(SkillDefOf.Artistic).TotallyDisabled && !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled;
            }
            catch { return false; }
        }

        // RoM's rune carving check (mana cost, success chance, XP), with effects at the workstation
        // so it works while the golem rests inside. On failure ingredients stay used, like RoM.
        public static bool RuneCarvingCheck(Pawn carver, Pawn golem, RecipeDef recipe, BodyPartRecord part, Thing where)
        {
            if (recipe.surgerySuccessChanceFactor >= 1f) return true;
            var comp = carver.GetCompAbilityUserMagic();
            TMAbilityDef ability = TorannMagicDefOf.TM_RuneCarving;
            if (!IsRuneCarver(carver) || comp?.Mana == null)
            {
                if (comp?.Mana != null) comp.Mana.CurLevel /= 2f;
                Fail(carver, golem, part, "TM_NoRuneCarvingSpell".Translate());
                return false;
            }
            int eff = CarverLevel(carver, "TM_RuneCarving_eff");
            int pwr = CarverLevel(carver, "TM_RuneCarving_pwr");
            int ver = CarverLevel(carver, "TM_RuneCarving_ver");
            float manaCost = ability.manaCost - eff * ability.efficiencyReductionPercent * ability.manaCost;
            if (comp.Mana.CurLevel < manaCost)
            {
                comp.Mana.CurLevel /= 2f;
                Fail(carver, golem, part, "TM_InsufficientManaForCarving".Translate(carver.LabelShort, (manaCost * 100f).ToString("#.#")));
                return false;
            }
            float chance = recipe.surgerySuccessChanceFactor * carver.GetStatValue(TorannMagicDefOf.TM_RuneCarvingEfficiency)
                           + pwr * -0.05f + ver * 0.1f;
            comp.Mana.CurLevel -= manaCost;
            comp.MagicUserXP += Mathf.RoundToInt(ability.manaCost * 180f * comp.xpGain);
            if (Rand.Chance(chance))
            {
                if (where?.Map != null) FleckMaker.ThrowLightningGlow(where.DrawPos, where.Map, 1.5f);
                return true;
            }
            Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(),
                "TM_RuneCarvingFailed".Translate(carver.LabelShort, golem.LabelShort, part?.Label ?? "", (chance * 100f).ToString("#.#")),
                LetterDefOf.NegativeEvent, new LookTargets(where ?? carver));
            return false;
        }

        private static void Fail(Pawn carver, Pawn golem, BodyPartRecord part, string reason)
        {
            Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(),
                "TM_GolemRuneFailed".Translate(carver.LabelShort, golem.LabelShort, part?.Label ?? "", reason),
                LetterDefOf.NegativeEvent, new LookTargets(carver));
        }

        public static void AddRune(Pawn golem, BodyPartRecord part, HediffDef rune, Pawn carver)
        {
            Hediff h = HediffMaker.MakeHediff(rune, golem, part);
            h.Severity = 0.5f + CarverLevel(carver, "TM_RuneCarving_pwr");
            golem.health.AddHediff(h, part);
        }

        public static int Scour(Pawn golem, BodyPartRecord part)
        {
            var toRemove = golem.health.hediffSet.hediffs.Where(h => h.Part == part && RuneDefs.Contains(h.def)).ToList();
            foreach (Hediff h in toRemove) golem.health.RemoveHediff(h);
            return toRemove.Count;
        }
    }

    // Rune carving / scouring as a bill on the golem's workstation while the golem rests inside,
    // like RoM's own golem upgrades (RoM keeps the golem dormant while bills are pending)
    public class Recipe_GolemRuneStation : RecipeWorker
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            try
            {
                Pawn golem = (thing as Building_TMGolemBase)?.GolemPawn;
                return golem != null && TargetPart(golem, recipe) != null;
            }
            catch { return false; }
        }

        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            yield break; // never offered as an operation on a pawn
        }

        // The part this bill would work on right now, or null
        public static BodyPartRecord TargetPart(Pawn golem, RecipeDef recipe)
        {
            var ext = recipe?.GetModExtension<GolemRuneExtension>();
            if (ext == null || golem?.health?.hediffSet == null) return null;
            if (ext.needsGolemEnergy && !GolemRuneUtil.HasGolemEnergy(golem)) return null;
            List<BodyPartRecord> parts = GolemRuneUtil.PartsOf(golem, ext.slot);
            if (ext.scour)
            {
                int i = Math.Max(0, ext.slotIndex);
                return i < parts.Count && GolemRuneUtil.PartHasRune(golem, parts[i]) ? parts[i] : null;
            }
            return parts.FirstOrDefault(p => !GolemRuneUtil.PartHasRune(golem, p));
        }

        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            Building_TMGolemBase station = null;
            try
            {
                station = billDoer?.CurJob?.GetTarget(TargetIndex.A).Thing as Building_TMGolemBase;
                Pawn golem = station?.GolemPawn;
                var ext = recipe.GetModExtension<GolemRuneExtension>();
                if (golem == null || ext == null)
                {
                    Refund(station, billDoer, ingredients, "TM_GolemRuneNoGolem".Translate());
                    return;
                }
                BodyPartRecord part = TargetPart(golem, recipe);
                if (part == null)
                {
                    Refund(station, billDoer, ingredients, "TM_GolemRuneNoPart".Translate(golem.LabelShort));
                    return;
                }
                if (ext.scour)
                {
                    GolemRuneUtil.Scour(golem, part);
                    Messages.Message("TM_GolemRuneScoured".Translate(golem.LabelShort, part.Label), station, MessageTypeDefOf.NeutralEvent);
                    return;
                }
                if (ext.hediff == null) return;
                if (!GolemRuneUtil.RuneCarvingCheck(billDoer, golem, recipe, part, station)) return;
                GolemRuneUtil.AddRune(golem, part, ext.hediff, billDoer);
                Messages.Message("TM_GolemRuneCarved".Translate(ext.hediff.label, golem.LabelShort, part.Label), station, MessageTypeDefOf.PositiveEvent);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("rune-station", "Golem rune bill failed; nothing was carved.", e);
            }
        }

        private static void Refund(Building_TMGolemBase station, Pawn billDoer, List<Thing> ingredients, string reason)
        {
            Thing where = (Thing)station ?? billDoer;
            if (where?.Map != null && ingredients != null)
            {
                IntVec3 cell = station != null ? station.InteractionCell : billDoer.Position;
                foreach (Thing ing in ingredients)
                {
                    if (ing?.def == null || ing.stackCount <= 0) continue;
                    Thing copy = ThingMaker.MakeThing(ing.def, ing.Stuff);
                    copy.stackCount = ing.stackCount;
                    GenPlace.TryPlaceThing(copy, cell, where.Map, ThingPlaceMode.Near);
                }
            }
            Messages.Message("TM_GolemRuneRefund".Translate(reason), where, MessageTypeDefOf.RejectInput);
        }
    }

    public static class GolemRunePatches
    {
        // Bill.PawnAllowedToStartAnew postfix: only a golemancer who knows Rune Carving starts a carving bill
        public static void PawnAllowed_Postfix(Bill __instance, Pawn p, ref bool __result)
        {
            try
            {
                if (!__result || p == null) return;
                var ext = __instance?.recipe?.GetModExtension<GolemRuneExtension>();
                if (ext == null || ext.scour) return;
                if (!GolemRuneUtil.IsRuneCarver(p))
                {
                    __result = false;
                    JobFailReason.Is("TM_GolemRuneNeedsCarver".Translate());
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("rune-pawn-allowed", "Golem rune carver check failed; anyone may start the bill.", e);
            }
        }
    }
}
