using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    // A master tome is never a legacy class-granting book.
    public sealed class CompUseEffect_MasterTome : CompUseEffect
    {
        private bool DirectEligible(Pawn pawn)
            => !ManaAllergy.HasManaAllergy(pawn)
                && (WandererLessons.Accepts(pawn, parent) || ClassInitiation.CanUseMaster(pawn, parent, out _));

        private bool SoulEligible(Pawn soul)
            => soul != null && !ManaAllergy.HasManaAllergy(soul)
                && ClassIdentity.TryGetState(soul, out var state) && state.Disciplines.Count > 0
                && DirectEligible(soul);

        private Pawn ResolveLearner(Pawn actor)
        {
            if (DirectEligible(actor)) return actor;
            if (SpiritHostActivities.Soul(actor) is Pawn soul && SoulEligible(soul)) return soul;
            return actor;
        }

        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
        {
            var learner = ResolveLearner(pawn);
            if (DirectEligible(learner))
                return (AcceptanceReport)true;
            var reasonSubject = SpiritHostActivities.Soul(pawn) is Pawn hostedSoul && ClassIdentity.TryGetState(hostedSoul, out _) ? hostedSoul : pawn;
            return (AcceptanceReport)ClassInitiation.GetMagicBookUnavailableReason(reasonSubject, parent);
        }

        public override void DoEffect(Pawn pawn)
        {
            var learner = ResolveLearner(pawn);
            if (!DirectEligible(learner) || !ClassInitiation.CompleteBook(learner, parent))
                Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(learner, parent), pawn, MessageTypeDefOf.RejectInput, false);
        }
    }
}
