using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.FleshDevelopment
{
    public sealed class JobDriver_FleshDevour : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, errorOnFailed: errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => !FleshActions.CanActivate(pawn, FleshSkill.Devour) || !FleshActions.ValidTarget(pawn, job.targetA.Thing));
            this.FailOn(() => !job.playerForced && (FleshRepository.TryGet(pawn)?.AutoDevour != true
                || (job.targetA.Thing is Corpse c && !JobGiver_UndeadScavenge.EligibleForAutoDevour(pawn, FleshRepository.TryGet(pawn), c))));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(120, TargetIndex.A).WithProgressBarToilDelay(TargetIndex.A);
            var eat = ToilMaker.MakeToil("FleshDevour");
            eat.initAction = () =>
            {
                var state = FleshRepository.TryGet(pawn);
                if (!job.playerForced && (!JobGiver_UndeadScavenge.CanAct(pawn)
                    || !JobGiver_UndeadScavenge.NeedsCorpse(pawn, state)
                    || !job.targetA.Cell.InAllowedArea(pawn)
                    || !JobGiver_UndeadScavenge.EligibleForAutoDevour(pawn, state, job.targetA.Thing as Corpse)))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (!FleshActions.CompleteDevour(pawn, job.targetA.Thing)) EndJobWith(JobCondition.Incompletable);
            };
            eat.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return eat;
        }
    }
}
