using RimWorld;
using Verse;
namespace TorannMagic.ClassProgression
{
    // All three new books use explicit progression, never legacy random class grants.
    public sealed class CompUseEffect_EmpathBook : CompUseEffect
    {
        private bool Eligible(Pawn pawn)
        {
            if (ManaAllergy.HasManaAllergy(pawn)) return false;
            if (WandererLessons.Accepts(pawn, parent)) return true;
            if (parent?.def?.defName == "Torn_BookOfEmpathy")
                return ClassInitiation.CanUseFoundation(pawn, parent, "rwom.empath", out _)
                    || (ClassProgressionFeature.Enabled && ClassEnrollment.CanEnrollMage(pawn));
            if (parent?.def?.defName == "BookOfEmpathy")
                return ClassInitiation.CanUseFoundation(pawn, parent, "rwom.empath", out _)
                    || ClassInitiation.CanUseAdept(pawn, parent, out _)
                    || (ClassProgressionFeature.Enabled && ClassEnrollment.CanEnrollMage(pawn));
            return parent?.def?.defName == "TM_MasterTomeEmpath" && ClassInitiation.CanUseMaster(pawn, parent, out _);
        }
        private bool SoulEligible(Pawn soul)
            => ClassProgressionFeature.Enabled && soul != null && !ManaAllergy.HasManaAllergy(soul)
                && ClassIdentity.TryGetState(soul, out var state) && state.Disciplines.Count > 0
                && (WandererLessons.Accepts(soul, parent)
                    || (parent?.def?.defName == "BookOfEmpathy" && ClassInitiation.CanUseAdept(soul, parent, out _))
                    || (parent?.def?.defName == "TM_MasterTomeEmpath" && ClassInitiation.CanUseMaster(soul, parent, out _)));

        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
        {
            if (!ClassProgressionFeature.Enabled)
            {
                if (ManaAllergy.HasManaAllergy(pawn))
                    return (AcceptanceReport)ClassInitiation.GetMagicBookUnavailableReason(pawn, parent);
                return (parent?.def?.defName == "Torn_BookOfEmpathy" || parent?.def?.defName == "BookOfEmpathy")
                    && pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Gifted) == true
                    ? (AcceptanceReport)true : (AcceptanceReport)"TM_ProgressionBookUnavailable".Translate();
            }
            if (Eligible(pawn) || (SpiritHostActivities.Soul(pawn) is Pawn soul && SoulEligible(soul)))
                return (AcceptanceReport)true;
            var reasonSubject = SpiritHostActivities.Soul(pawn) is Pawn hostedSoul && ClassIdentity.TryGetState(hostedSoul, out _) ? hostedSoul : pawn;
            return (AcceptanceReport)ClassInitiation.GetMagicBookUnavailableReason(reasonSubject, parent);
        }
        public override void DoEffect(Pawn pawn)
        {
            if (!ClassProgressionFeature.Enabled)
            {
                if (!ManaAllergy.HasManaAllergy(pawn)
                    && (parent?.def?.defName == "Torn_BookOfEmpathy" || parent?.def?.defName == "BookOfEmpathy")
                    && pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Gifted) == true)
                {
                    ClassEnrollment.ConsumePotentials(pawn);
                    pawn.story.traits.GainTrait(new Trait(TorannMagicDefOf.TM_Empath, 0, false));
                    if (parent.def.defName == "BookOfEmpathy")
                        HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_Uncertainty, 0.2f);
                    parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                    return;
                }
                Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(pawn, parent), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!Eligible(pawn) && SpiritHostActivities.Soul(pawn) is Pawn soul && SoulEligible(soul))
            {
                if (!ClassInitiation.CompleteBook(soul, parent))
                    Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(soul, parent), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (!ClassIdentity.TryGetState(pawn, out _) && ClassEnrollment.CanEnrollMage(pawn)
                && (parent?.def?.defName == "Torn_BookOfEmpathy" || parent?.def?.defName == "BookOfEmpathy"))
                ClassEnrollment.TryEnrollMage(pawn);
            if (!Eligible(pawn) || !ClassInitiation.CompleteBook(pawn, parent))
                Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(pawn, parent), pawn, MessageTypeDefOf.RejectInput, false);
        }
    }
}
