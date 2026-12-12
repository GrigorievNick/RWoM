using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    public sealed class JobDriver_WandererSurvey : JobDriver
    {
        private Pawn Learner => job?.targetC.Thing as Pawn ?? pawn;

        private static Pawn ResolveActor(Pawn wanderer)
        {
            if (wanderer == null || wanderer.Dead) return null;
            if (wanderer.Spawned) return SpiritRebirthActionPolicy.Marked(wanderer) ? null : wanderer;
            if (!SpiritRebirthState.TryGet(wanderer, out var state) || state.DepletionPending || !state.HasValidHost(wanderer)) return null;
            var host = state.Host;
            return host?.IsColonistPlayerControlled == true && WandererLessons.Path(host) == null
                && SpiritRebirthState.TryGetPossessingSpirit(host, out var held) && held == wanderer ? host : null;
        }

        private static string Trial(DisciplineProgress path) => path.Stage == InitiationStage.Foundation
            ? "rwom.wanderer.survey" : "rwom.wanderer.expedition";

        internal static bool Eligible(Pawn pawn)
        {
            var actor = ResolveActor(pawn);
            return actor?.Spawned == true && !actor.Dead && !actor.Downed && actor.IsColonistPlayerControlled
                && !pawn.Dead && ClassIdentity.TryGetState(pawn, out var state)
                && state.Find("rwom.wanderer") is DisciplineProgress path && !path.IsCorpseChild
                && (path.Stage == InitiationStage.Foundation || path.Stage == InitiationStage.Adept)
                && !(path.Lessons?.Remaining > 0) && !path.CompletedTrials.Contains(Trial(path));
        }

        private static bool Route(Pawn pawn, IntVec3 origin, IntVec3 goal)
            => origin.IsValid && goal.IsValid && (goal - origin).LengthHorizontalSquared >= (WandererLessons.Path(pawn)?.Stage == InitiationStage.Adept ? 576 : 144);

        internal static void SelectSite(Pawn pawn)
        {
            var actor = ResolveActor(pawn);
            if (actor?.Map == null) return;
            var mana = pawn.needs?.TryGetNeed(TorannMagicDefOf.TM_Mana);
            var stamina = pawn.needs?.TryGetNeed(TorannMagicDefOf.TM_Stamina);
            var route = ClassIdentity.Component(pawn).State.Vocation;
            if (((route & Vocation.Mage) != 0 && !Ready(mana)) || ((route & Vocation.Warrior) != 0 && !Ready(stamina)))
            {
                Messages.Message("TM_WandererSurveyInfo".Translate(), actor, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var map = actor.Map;
            bool Site(IntVec3 cell) => ResolveActor(pawn) == actor && Eligible(pawn) && actor.Map == map && Find.CurrentMap == map
                && cell.InBounds(map) && Route(pawn, actor.Position, cell) && !cell.Fogged(map)
                && cell.Standable(map) && !cell.IsForbidden(actor);
            Find.Targeter.BeginTargeting(new TargetingParameters {
                canTargetLocations = true, canTargetPawns = false, canTargetItems = false, canTargetBuildings = false,
                validator = target => Site(target.Cell)
            }, target => {
                if (Site(target.Cell) && actor.CanReserveAndReach(target.Cell, PathEndMode.OnCell, Danger.Some))
                {
                    var order = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_WandererSurvey"), target.Cell, actor.Position);
                    if (actor != pawn) order.targetC = pawn;
                    actor.jobs.TryTakeOrderedJob(order, JobTag.Misc);
                }
            });
        }

        private static bool Ready(Need resource)
            => resource != null && resource.MaxLevel > 0 && resource.CurLevel >= resource.MaxLevel * .1f;

        internal static bool Complete(Pawn pawn, IntVec3 origin, IntVec3 goal) => CompleteFrom(ResolveActor(pawn), pawn, origin, goal);

        internal static bool CompleteFrom(Pawn actor, Pawn learner, IntVec3 origin, IntVec3 goal)
        {
            learner ??= actor;
            if (actor == null || ResolveActor(learner) != actor || !Eligible(learner) || !Route(learner, origin, goal) || actor.Position != goal) return false;
            var mana = learner.needs?.TryGetNeed(TorannMagicDefOf.TM_Mana);
            var stamina = learner.needs?.TryGetNeed(TorannMagicDefOf.TM_Stamina);
            var state = ClassIdentity.Component(learner).State;
            bool useMana = (state.Vocation & Vocation.Mage) != 0;
            bool useStamina = (state.Vocation & Vocation.Warrior) != 0;
            if ((useMana && !Ready(mana)) || (useStamina && !Ready(stamina))) return false;
            var path = state.Find("rwom.wanderer");
            if (!path.RecordCompletedTrial(Trial(path))) return false;
            if (useMana) mana.CurLevel -= mana.MaxLevel * .1f;
            if (useStamina) stamina.CurLevel -= stamina.MaxLevel * .1f;
            return true;
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
            => ResolveActor(Learner) == pawn && Eligible(Learner) && Route(Learner, job.targetB.Cell, job.targetA.Cell)
                && pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => ResolveActor(Learner) != pawn || !Eligible(Learner) || job.targetA.Cell.IsForbidden(pawn));
            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            yield return Toils_General.Wait(180, TargetIndex.A).WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() => {
                if (!CompleteFrom(pawn, Learner, job.targetB.Cell, job.targetA.Cell))
                    EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
