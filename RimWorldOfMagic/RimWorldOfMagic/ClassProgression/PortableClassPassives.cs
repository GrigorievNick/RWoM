using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class PortableClassPassives
    {
        private static TMAbilityDef[] All => new[]
        {
            TorannMagicDefOf.TM_TechnoBit,
            TorannMagicDefOf.TM_EnchantedBody,
            TorannMagicDefOf.TM_RangerTraining,
            TorannMagicDefOf.TM_Shroud,
            TorannMagicDefOf.TM_BladeArt,
            TorannMagicDefOf.TM_Chi,
            TorannMagicDefOf.TM_PsionicAugmentation,
            TorannMagicDefOf.TM_CQC
        };

        private static bool IsMagicPassive(TMAbilityDef ability) =>
            ability != null && (ability == TorannMagicDefOf.TM_TechnoBit || ability == TorannMagicDefOf.TM_EnchantedBody);

        private static string Id(TMAbilityDef ability) =>
            (IsMagicPassive(ability) ? "M/" : "W/") + ability.defName;

        internal static bool IsPortable(TMAbilityDef ability) =>
            ability != null && (ability == TorannMagicDefOf.TM_TechnoBit
                || ability == TorannMagicDefOf.TM_EnchantedBody
                || ability == TorannMagicDefOf.TM_RangerTraining
                || ability == TorannMagicDefOf.TM_Shroud
                || ability == TorannMagicDefOf.TM_BladeArt
                || ability == TorannMagicDefOf.TM_Chi
                || ability == TorannMagicDefOf.TM_PsionicAugmentation
                || ability == TorannMagicDefOf.TM_CQC);

        internal static bool Has(Pawn pawn, TMAbilityDef ability)
        {
            var path = WandererLessons.Path(pawn);
            return ability != null && path?.Lessons?.Learned.Contains(Id(ability)) == true;
        }

        internal static IEnumerable<TMAbilityDef> Learned(Pawn pawn)
        {
            foreach (var ability in All)
                if (ability != null && Has(pawn, ability)) yield return ability;
        }

        internal static bool IsPortableFor(Pawn pawn, TMAbilityDef ability)
        {
            var path = WandererLessons.Path(pawn);
            if (path == null || ability == null) return false;
            if (IsMagicPassive(ability))
            {
                if ((path.Domain & DisciplineDomain.Magic) == 0) return false;
                if (ability == TorannMagicDefOf.TM_TechnoBit) return TorannMagicDefOf.TM_TechnoBitHD != null;
                if (ability == TorannMagicDefOf.TM_EnchantedBody) return TorannMagicDefOf.TM_EnchantedBodyHD != null;
                return false;
            }
            if ((path.Domain & DisciplineDomain.Might) == 0) return false;
            return ability == TorannMagicDefOf.TM_RangerTraining
                || (ability == TorannMagicDefOf.TM_Shroud && TorannMagicDefOf.TM_HateHD != null)
                || (ability == TorannMagicDefOf.TM_BladeArt && TorannMagicDefOf.TM_BladeArtHD != null)
                || (ability == TorannMagicDefOf.TM_Chi && TorannMagicDefOf.TM_ChiHD != null)
                || (ability == TorannMagicDefOf.TM_PsionicAugmentation && TorannMagicDefOf.TM_PsionicHD != null)
                || ability == TorannMagicDefOf.TM_CQC;
        }

        private static bool CanLearn(Pawn pawn, TMAbilityDef ability) =>
            IsPortableFor(pawn, ability) && !Has(pawn, ability);

        internal static IEnumerable<TMAbilityDef> FromCorpse(Pawn recipient, Pawn donor, bool magic)
        {
            if (magic)
            {
                var bit = TorannMagicDefOf.TM_TechnoBit;
                if (CanLearn(recipient, bit) && donor.GetCompAbilityUserMagic()?.LearnedTechnomancerAbility(bit) == true)
                    yield return bit;

                var enchanted = TorannMagicDefOf.TM_EnchantedBody;
                var mData = donor.GetCompAbilityUserMagic()?.ExistingMagicData;
                if (CanLearn(recipient, enchanted)
                    && (mData?.MagicPowersE.Any(p => p.learned && p.GetAbilityDef(0) == enchanted) == true
                        || ClassIdentity.IsEnchanter(donor)))
                    yield return enchanted;
                yield break;
            }

            var data = donor.GetCompAbilityUserMight()?.ExistingMightData;
            var ranger = TorannMagicDefOf.TM_RangerTraining;
            var shroud = TorannMagicDefOf.TM_Shroud;
            var bladeArt = TorannMagicDefOf.TM_BladeArt;
            var chi = TorannMagicDefOf.TM_Chi;
            var psi = TorannMagicDefOf.TM_PsionicAugmentation;
            var cqc = TorannMagicDefOf.TM_CQC;

            if (data != null && CanLearn(recipient, ranger) && data.MightPowersR.Any(power => power.learned && power.GetAbilityDef(0) == ranger))
                yield return ranger;
            if (CanLearn(recipient, shroud)
                && (data?.MightPowersDK.Any(power => power.learned && power.GetAbilityDef(0) == shroud) == true
                    || DeathKnightMartialPath.IsKnight(donor)))
                yield return shroud;
            if (CanLearn(recipient, bladeArt)
                && (data?.MightPowersB.Any(power => power.learned && power.GetAbilityDef(0) == bladeArt) == true
                    || BladeCareer.Path(donor) != null
                    || donor.story?.traits?.HasTrait(TorannMagicDefOf.Bladedancer) == true))
                yield return bladeArt;
            if (CanLearn(recipient, chi)
                && (data?.MightPowersM.Any(power => power.learned && power.GetAbilityDef(0) == chi) == true
                    || MonkMartialPath.Path(donor) != null
                    || donor.story?.traits?.HasTrait(TorannMagicDefOf.TM_Monk) == true))
                yield return chi;
            if (CanLearn(recipient, psi)
                && (data?.MightPowersP.Any(power => power.learned && power.GetAbilityDef(0) == psi) == true
                    || PsionicMartialPath.Path(donor) != null
                    || donor.story?.traits?.HasTrait(TorannMagicDefOf.TM_Psionic) == true))
                yield return psi;
            if (CanLearn(recipient, cqc)
                && (data?.MightPowersSS.Any(power => power.learned && power.GetAbilityDef(0) == cqc) == true
                    || SuperSoldierMartialPath.Path(donor) != null
                    || donor.story?.traits?.HasTrait(TorannMagicDefOf.TM_SuperSoldier) == true))
                yield return cqc;
        }

        internal static bool Learn(Pawn pawn, TMAbilityDef ability)
        {
            if (!CanLearn(pawn, ability)) return false;
            if (IsMagicPassive(ability))
            {
                var mData = pawn.GetCompAbilityUserMagic()?.MagicData;
                var list = ability == TorannMagicDefOf.TM_TechnoBit ? mData?.MagicPowersT : mData?.MagicPowersE;
                var owner = list?.FirstOrDefault(power => power.GetAbilityDef(0) == ability);
                if (owner == null) return false;
                owner.learned = true;
            }
            else
            {
                var data = pawn.GetCompAbilityUserMight()?.MightData;
                var powers = ability == TorannMagicDefOf.TM_Shroud ? data?.MightPowersDK
                    : ability == TorannMagicDefOf.TM_BladeArt ? data?.MightPowersB
                    : ability == TorannMagicDefOf.TM_Chi ? data?.MightPowersM
                    : ability == TorannMagicDefOf.TM_PsionicAugmentation ? data?.MightPowersP
                    : ability == TorannMagicDefOf.TM_CQC ? data?.MightPowersSS
                    : data?.MightPowersR;
                var owner = powers?.FirstOrDefault(power => power.GetAbilityDef(0) == ability);
                if (owner == null) return false;
                owner.learned = true;
            }
            WandererLessons.Path(pawn).EnsureLessons().RecordPassive(Id(ability));
            return true;
        }

        internal static void SyncFromEditor(Pawn pawn, TMAbilityDef ability, bool learned)
        {
            if (!IsPortable(ability)) return;
            var path = WandererLessons.Path(pawn);
            if (path == null) return;
            if (learned)
            {
                if (IsPortableFor(pawn, ability))
                {
                    path.EnsureLessons().RecordPassive(Id(ability));
                    Restore(pawn);
                }
            }
            else
            {
                path.Lessons?.ForgetPassive(Id(ability));
            }
        }

        internal static void ReadMatchingBook(Pawn pawn, ThingDef book)
        {
            if (book == null) return;
            var tech = ClassIdentity.Profile("rwom.technomancer");
            var ench = ClassIdentity.Profile("rwom.enchanter");
            TMAbilityDef ability = null;
            if (book == tech?.adeptBook || book == tech?.masterBook || book.defName == "BookOfMagitech")
                ability = TorannMagicDefOf.TM_TechnoBit;
            else if (book == ench?.adeptBook || book == ench?.masterBook || book.defName == "BookOfEnchanter")
                ability = TorannMagicDefOf.TM_EnchantedBody;
            else if (book.defName == "BookOfRanger") ability = TorannMagicDefOf.TM_RangerTraining;
            else if (book.defName == "BookOfDeathKnight") ability = TorannMagicDefOf.TM_Shroud;
            else if (book.defName == "BookOfBladedancer") ability = TorannMagicDefOf.TM_BladeArt;
            else if (book.defName == "BookOfMonk") ability = TorannMagicDefOf.TM_Chi;
            else if (book.defName == "BookOfPsionic") ability = TorannMagicDefOf.TM_PsionicAugmentation;
            else if (book.defName == "TM_SuperSoldierFieldManual") ability = TorannMagicDefOf.TM_CQC;
            if (CanLearn(pawn, ability) && Rand.Chance(.25f) && Learn(pawn, ability))
                Notify(pawn, ability);
        }

        internal static void Restore(Pawn pawn)
        {
            var path = WandererLessons.Path(pawn);
            if (path?.Lessons == null || pawn.Dead) return;
            if (Has(pawn, TorannMagicDefOf.TM_Shroud) && TorannMagicDefOf.TM_HateHD != null && TM_Calc.GetHateHediff(pawn) == null)
                pawn.health.AddHediff(TorannMagicDefOf.TM_HateHD);
            if (Has(pawn, TorannMagicDefOf.TM_TechnoBit) && TorannMagicDefOf.TM_TechnoBitHD != null
                && !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_TechnoBitHD))
                pawn.health.AddHediff(TorannMagicDefOf.TM_TechnoBitHD);
            if (Has(pawn, TorannMagicDefOf.TM_EnchantedBody) && TorannMagicDefOf.TM_EnchantedBodyHD != null
                && !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_EnchantedBodyHD))
                pawn.health.AddHediff(TorannMagicDefOf.TM_EnchantedBodyHD);
            if (Has(pawn, TorannMagicDefOf.TM_Chi) && TorannMagicDefOf.TM_ChiHD != null
                && !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ChiHD))
                pawn.health.AddHediff(TorannMagicDefOf.TM_ChiHD);
            if (Has(pawn, TorannMagicDefOf.TM_PsionicAugmentation) && TorannMagicDefOf.TM_PsionicHD != null
                && !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_PsionicHD))
                pawn.health.AddHediff(TorannMagicDefOf.TM_PsionicHD);
            if (Has(pawn, TorannMagicDefOf.TM_BladeArt) && TorannMagicDefOf.TM_BladeArtHD != null
                && !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_BladeArtHD))
            {
                int pwr = pawn.GetCompAbilityUserMight()?.ExistingMightData?.MightPowerSkill_BladeArt
                    ?.FirstOrDefault(x => x.label == "TM_BladeArt_pwr")?.level ?? 0;
                HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_BladeArtHD, 0.5f + pwr);
            }
        }

        internal static void Notify(Pawn pawn, TMAbilityDef ability)
        {
            Restore(pawn);
            Messages.Message("TM_CorpseChildLearnedPassive".Translate(ability.LabelCap), pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
