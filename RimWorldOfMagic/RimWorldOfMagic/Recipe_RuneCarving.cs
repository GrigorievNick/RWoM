using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;
using UnityEngine;
using HarmonyLib;

namespace TorannMagic
{
    public class Recipe_RuneCarving : Recipe_Surgery
    {
        protected virtual bool IsUpgradeOperation => false;
        protected virtual float ManaCostFactor => 1f;

		public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
		{
            if (!TM_Calc.HasRuneCarverOnMap(pawn.HostFaction ?? pawn.Faction, pawn.Map, true)) yield break;
            var existing = pawn.health.hediffSet.hediffs.Where(h => h.Part != null &&
                (h.def == TorannMagicDefOf.TM_RuneCarvedPartHD || h.def == TorannMagicDefOf.TM_ArcaneTatooPartHD))
                .Select(h => h.Part).ToHashSet();
            foreach (var part in pawn.health.hediffSet.GetNotMissingParts())
            {
                if (part.depth != BodyPartDepth.Outside || existing.Contains(part)) continue;
                if (part.IsCorePart || (part.coverageAbsWithChildren > part.coverageAbs && part.parent != null &&
                    (part.def.canSuggestAmputation || part.def.forceAlwaysRemovable))) yield return part;
            }
		}

		public override bool IsViolationOnPawn(Pawn pawn, BodyPartRecord part, Faction billDoerFaction)
		{
			if ((pawn.Faction == billDoerFaction || pawn.Faction == null) && !pawn.IsQuestLodger())
			{
				return false;
			}
			if (HealthUtility.PartRemovalIntent(pawn, part) == BodyPartRemovalIntent.Harvest)
			{
				return true;
			}
			return false;
		}

		public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
		{
			if (billDoer == null || bill?.recipe == null || part == null || pawn?.health?.hediffSet == null) return;
            var trial = ClassProgression.GolemancerTrials.CaptureRune(this, billDoer, pawn, part, bill);
            if (CheckRuneCarvingFail(billDoer, pawn, ingredients, part, bill, trial)) return;
            TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
			RunePart(pawn, billDoer, part);
			ClassProgression.GolemancerTrials.CompleteRune(trial);
		}

		public bool CheckRuneCarvingFail(Pawn surgeon, Pawn patient, List<Thing> ingredients, BodyPartRecord part, Bill bill)
		{
            return CheckRuneCarvingFail(surgeon, patient, ingredients, part, bill, null);
        }

        private bool CheckRuneCarvingFail(Pawn surgeon, Pawn patient, List<Thing> ingredients, BodyPartRecord part, Bill bill, ClassProgression.GolemancerTrials.RuneSnapshot trial)
        {
			var owner = ClassProgression.GolemancerLifecycle.RuneOwner(surgeon);
			var comp = owner ?? surgeon?.GetCompAbilityUserMagic();
			if (bill.recipe.surgerySuccessChanceFactor >= 1f)
			{
				return false;
			}
						
			string reason;
            if (comp?.Mana != null)
            {
                bool canRuneCarve = owner != null;
                if(surgeon.skills.GetSkill(SkillDefOf.Artistic).TotallyDisabled)
                {
                    canRuneCarve = false;
                }
                if(surgeon.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled)
                {
                    canRuneCarve = false;
                }
				if (canRuneCarve)
				{
                    float manaNeeded = ClassProgression.GolemancerLifecycle.RuneCost(comp) * ManaCostFactor;
                    if (comp.Mana.CurLevel < manaNeeded)
					{
						comp.Mana.CurLevel = comp.Mana.CurLevel / 2;

						//TM_MedicalRecipesUtility.RestorePartAndSpawnAllPreviousParts(patient, part, patient.Position, patient.Map);
						reason = "TM_InsufficientManaForCarving".Translate(
							surgeon.LabelShort,
							(manaNeeded * 100f).ToString("#.#")
						);
						Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(), "LetterRuneCarvingFail".Translate(
							surgeon.LabelCap,
							this.recipe.defName,
							patient.Label,
							reason,
							surgeon.LabelShort
						), LetterDefOf.NegativeEvent, null, null);
						return true;
					}
					else // rune carving success chance is calculated by .7f * ([crafting] .75 + .025 * level) * ([artistic] .8 + .03 * level) - ([skill power] level * .05) + ([skill versatility] level * .1)
                    // a pawn with 12 crafting, 6 art, 1 skill power, and 2 skill efficiency will have a 87.03% chance of success
					{						
						float runeChance = surgeon.GetStatValue(TorannMagicDefOf.TM_RuneCarvingEfficiency);
						float num = bill.recipe.surgerySuccessChanceFactor * runeChance;
						int pwrVal = comp.MagicData.MagicPowerSkill_RuneCarving.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_RuneCarving_pwr").level;
						int verVal = comp.MagicData.MagicPowerSkill_RuneCarving.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_RuneCarving_ver").level;
						float successChance = num + (pwrVal * -.05f) + (verVal * .1f);
						float trialManaBefore = comp.Mana.CurLevel;
                        comp.Mana.CurLevel -= manaNeeded;
                        ClassProgression.GolemancerTrials.RecordRunePayment(trial, trialManaBefore, comp.Mana.CurLevel, manaNeeded);
						int xpGain = Mathf.RoundToInt(TorannMagicDefOf.TM_RuneCarving.manaCost * ManaCostFactor * 180 * comp.xpGain);
						comp.MagicUserXP += xpGain;
						MoteMaker.ThrowText(surgeon.DrawPos, surgeon.MapHeld, "XP +" + xpGain, -1f);
						if (Rand.Chance(successChance))
						{
							//successful
							FleckMaker.ThrowLightningGlow(patient.DrawPos, patient.Map, 1.5f);
							Effecter stoneskinEffecter = TorannMagicDefOf.TM_RuneCarving_EffecterED.Spawn();
							stoneskinEffecter.def.offsetTowardsTarget = FloatRange.Zero;
							stoneskinEffecter.Trigger(new TargetInfo(patient.Position, patient.Map, false), new TargetInfo(patient.Position, patient.Map, false));
							stoneskinEffecter.Cleanup();
							return false;
						}
						else
                        {
							reason = "TM_RuneCarvingFailed".Translate();
							Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(), "TM_RuneCarvingFailed".Translate(
								surgeon.LabelShort,
								patient.LabelShort,
								part.Label,
								(successChance * 100f).ToString("#.#")
							), LetterDefOf.NegativeEvent, null, null);
							return true;
                        }
					}
				}
				else
				{
					comp.Mana.CurLevel = comp.Mana.CurLevel / 2;
					reason = "TM_NoRuneCarvingSpell".Translate();
					Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(), "LetterRuneCarvingFail".Translate(
						surgeon.LabelCap,
						this.recipe.label,
						patient.Label,
						reason,
						surgeon.LabelShort,
						TorannMagicDefOf.TM_RuneCarving.manaCost * 100f
					), LetterDefOf.NegativeEvent, null, null);
					return true;
				}
			}
			reason = "TM_NotMagicUser".Translate();
			Find.LetterStack.ReceiveLetter("LetterLabelRuneCarvingFail".Translate(), "LetterRuneCarvingFail".Translate(
						surgeon.LabelCap,
						this.recipe.defName,
						patient.Label,
						reason,
						surgeon.LabelShort,
						TorannMagicDefOf.TM_RuneCarving.manaCost * 100f
				), LetterDefOf.NegativeEvent, null, null);
			return true;

		}

		public virtual void RunePart(Pawn pawn, Pawn carver, BodyPartRecord part)
		{
			var magic = ClassProgression.GolemancerLifecycle.RuneOwner(carver) ?? carver?.GetCompAbilityUserMagic();
            if (magic == null || pawn?.health?.hediffSet == null || part == null) return;
            int pwrVal = magic.MagicData.MagicPowerSkill_RuneCarving.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_RuneCarving_pwr")?.level ?? 0;
            float targetSeverity = .5f + pwrVal;
            HediffDef targetDef = part.IsCorePart ? TorannMagicDefOf.TM_ArcaneTatooPartHD : TorannMagicDefOf.TM_RuneCarvedPartHD;
            Hediff existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.Part == part && h.def == targetDef);

            if (part.IsCorePart && ModsConfig.IdeologyActive && pawn.style != null && (existing == null || pawn.style.BodyTattoo == null))
            {
                TattooDef tat = null;
                if (pawn.gender == Gender.Male)
                {
                    IEnumerable<TattooDef> tatoos = from cp in DefDatabase<TattooDef>.AllDefs
                                                    where (cp.styleGender == StyleGender.MaleUsually || cp.styleGender == StyleGender.Male) && cp.tattooType == TattooType.Body
                                                    select cp;
                    if (tatoos != null && tatoos.Any()) tat = tatoos.RandomElement();
                }
                else if (pawn.gender == Gender.Female)
                {
                    IEnumerable<TattooDef> tatoos = from cp in DefDatabase<TattooDef>.AllDefs
                                                    where (cp.styleGender == StyleGender.Female || cp.styleGender == StyleGender.FemaleUsually) && cp.tattooType == TattooType.Body
                                                    select cp;
                    if (tatoos != null && tatoos.Any()) tat = tatoos.RandomElement();
                }
                if ((pawn.gender != Gender.Female && pawn.gender != Gender.Male) || tat == null)
                {
                    IEnumerable<TattooDef> tatoos = from cp in DefDatabase<TattooDef>.AllDefs
                                                    where cp.tattooType == TattooType.Body
                                                    select cp;
                    if (tatoos != null && tatoos.Any()) tat = tatoos.RandomElement();
                }
                if (tat != null)
                {
                    pawn.style.BodyTattoo = tat;
                    pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                    PortraitsCache.SetDirty(pawn);
                }
            }

            if (existing != null)
            {
                existing.Severity = Mathf.Max(existing.Severity, targetSeverity);
                pawn.health.hediffSet.DirtyCache();
                return;
            }

            Hediff hd = HediffMaker.MakeHediff(targetDef, pawn, part);
            hd.Severity = targetSeverity;
			pawn.health.AddHediff(hd, part, null, null);
		}

		public virtual void ApplyThoughts(Pawn pawn, Pawn billDoer)
		{
		}

		public override string GetLabelWhenUsedOn(Pawn pawn, BodyPartRecord part)
		{
            if(part.IsCorePart)
            {
                return "TM_ArcaneTatoo".Translate();
            }
			return "TM_RuneCarving".Translate();
		}
	}

    public class Recipe_UpgradeRuneCarving : Recipe_RuneCarving
    {
        protected override bool IsUpgradeOperation => true;
        protected override float ManaCostFactor => 0.5f;

        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            if (pawn?.health?.hediffSet == null) yield break;
            int maxPwr = RuneCarvingSurgeryGuard.GetMaxRuneCarverPowerOnMap(pawn.HostFaction ?? pawn.Faction, pawn.Map, true);
            if (maxPwr <= 0) yield break;

            foreach (var part in pawn.health.hediffSet.GetNotMissingParts())
            {
                int existingRank = RuneCarvingSurgeryGuard.GetExistingRuneRank(pawn, part);
                if (existingRank >= 0 && existingRank < maxPwr)
                    yield return part;
            }
        }

        public override string GetLabelWhenUsedOn(Pawn pawn, BodyPartRecord part)
        {
            string baseLabel = part != null && part.IsCorePart
                ? Golems.GolemComponentOrderPlanner.Tr("TM_UpgradeArcaneTattoo", "upgrade arcane tattoo")
                : Golems.GolemComponentOrderPlanner.Tr("TM_UpgradeRuneCarving", "upgrade rune engraving");
            if (pawn != null && part != null)
            {
                int curRank = RuneCarvingSurgeryGuard.GetExistingRuneRank(pawn, part);
                int maxPwr = RuneCarvingSurgeryGuard.GetMaxRuneCarverPowerOnMap(pawn.HostFaction ?? pawn.Faction, pawn.Map, true);
                if (curRank >= 0 && maxPwr > curRank)
                    return $"{baseLabel} ({RuneCarvingSurgeryGuard.RankRoman(curRank)} → {RuneCarvingSurgeryGuard.RankRoman(maxPwr)})";
            }
            return baseLabel;
        }
    }

    public static class RuneCarvingSurgeryGuard
    {
        public static bool IsRuneCarvingRecipe(RecipeDef recipe)
        {
            if (recipe == null) return false;
            return recipe == TorannMagicDefOf.TM_RuneCarveBodyPart
                || recipe.defName == "TM_RuneCarveBodyPart"
                || recipe.defName == "TM_UpgradeRuneCarvedPart";
        }

        public static bool IsUpgradeRecipe(RecipeDef recipe)
            => recipe != null && recipe.defName == "TM_UpgradeRuneCarvedPart";

        public static int GetCarverPowerRank(CompAbilityUserMagic magic)
        {
            if (magic?.ExistingMagicData?.MagicPowerSkill_RuneCarving == null) return 0;
            return magic.ExistingMagicData.MagicPowerSkill_RuneCarving
                .FirstOrDefault(x => x.label == "TM_RuneCarving_pwr")?.level ?? 0;
        }

        public static int GetExistingRuneRank(Pawn patient, BodyPartRecord part)
        {
            if (patient?.health?.hediffSet?.hediffs == null || part == null) return -1;
            for (int i = 0; i < patient.health.hediffSet.hediffs.Count; i++)
            {
                Hediff h = patient.health.hediffSet.hediffs[i];
                if (h.Part == part && (h.def == TorannMagicDefOf.TM_RuneCarvedPartHD || h.def == TorannMagicDefOf.TM_ArcaneTatooPartHD))
                    return Mathf.Clamp(Mathf.FloorToInt(h.Severity), 0, 3);
            }
            return -1;
        }

        public static int GetMaxRuneCarverPowerOnMap(Faction faction, Map map, bool countSlaves = false)
        {
            if (faction == null || map?.mapPawns?.AllPawnsSpawned == null) return -1;
            int best = -1;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Faction != faction || p.IsPrisoner || (!countSlaves && p.IsSlave)) continue;
                var owner = ClassProgression.GolemancerLifecycle.RuneOwner(p);
                if (owner != null)
                {
                    int rank = GetCarverPowerRank(owner);
                    if (rank > best) best = rank;
                }
            }
            return best;
        }

        public static string RankRoman(int rank) => rank switch
        {
            0 => "I",
            1 => "II",
            2 => "III",
            _ => "IV"
        };

        private static bool IsSkillDisabled(Pawn surgeon, SkillDef skillDef)
        {
            if (skillDef == null || surgeon?.skills?.skills == null) return false;
            for (int i = 0; i < surgeon.skills.skills.Count; i++)
            {
                SkillRecord sr = surgeon.skills.skills[i];
                if (sr?.def == skillDef) return sr.TotallyDisabled;
            }
            return false;
        }

        [ThreadStatic]
        private static Pawn forcedBillPawn;

        [ThreadStatic]
        private static int forcedBillDepth;

        public static bool IsForcedFor(Pawn pawn)
            => pawn != null && (FloatMenuMakerMap.makingFor == pawn || (forcedBillDepth > 0 && forcedBillPawn == pawn));

        public static Pawn EnterForcedBill(Pawn pawn)
        {
            Pawn previous = forcedBillPawn;
            forcedBillPawn = pawn;
            forcedBillDepth++;
            return previous;
        }

        public static void ExitForcedBill(Pawn previous)
        {
            if (forcedBillDepth > 0) forcedBillDepth--;
            forcedBillPawn = previous;
        }

        public static bool CanPawnPerformRuneSurgery(Pawn surgeon, RecipeDef recipe, Bill bill, bool forced, out string failReason)
        {
            failReason = null;
            if (!IsRuneCarvingRecipe(recipe)) return true;

            if (surgeon?.RaceProps?.Humanlike != true || surgeon.skills == null)
            {
                failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_NotGolemancer", "requires Golemancer with Rune Carving");
                return false;
            }

            var magic = ClassProgression.GolemancerLifecycle.RuneOwner(surgeon);
            if (magic == null)
            {
                failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_NotGolemancer", "requires Golemancer with Rune Carving");
                return false;
            }

            if (IsSkillDisabled(surgeon, SkillDefOf.Artistic)
                || IsSkillDisabled(surgeon, SkillDefOf.Crafting))
            {
                failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_SkillDisabled", "Crafting and Artistic must be enabled");
                return false;
            }

            if (!forced)
            {
                if (surgeon.workSettings?.WorkIsActive(WorkTypeDefOf.Doctor) != true)
                {
                    failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_DoctorDisabled", "Doctor work must be enabled");
                    return false;
                }
                if (!recipe.PawnSatisfiesSkillRequirements(surgeon))
                {
                    failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_LowSkill", "does not meet skill requirements");
                    return false;
                }
                if (surgeon.health?.capacities == null
                    || !surgeon.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                    || !surgeon.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                {
                    failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_Incapable", "incapable of Manipulation or Moving");
                    return false;
                }
            }

            bool isUpgrade = IsUpgradeRecipe(recipe);
            if (isUpgrade && bill is Bill_Medical medBill && medBill.GiverPawn != null && medBill.Part != null)
            {
                int carverPwr = GetCarverPowerRank(magic);
                int existingRank = GetExistingRuneRank(medBill.GiverPawn, medBill.Part);
                if (existingRank < 0 || carverPwr <= existingRank)
                {
                    failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_RankTooLow", "rune is already at or above this Golemancer's rank");
                    return false;
                }
            }

            float manaNeeded = ClassProgression.GolemancerLifecycle.RuneCost(magic) * (isUpgrade ? 0.5f : 1f);
            if (magic.Mana == null || magic.Mana.CurLevel < manaNeeded)
            {
                failReason = Golems.GolemComponentOrderPlanner.Tr("TM_RuneGuard_InsufficientMana", "insufficient mana ({0} needed)", (manaNeeded * 100f).ToString("F0"));
                return false;
            }

            return true;
        }
    }
}
