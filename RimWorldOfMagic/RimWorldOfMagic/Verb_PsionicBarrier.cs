using AbilityUser;
using TorannMagic.ClassProgression;
using Verse;
using Verse.AI;

namespace TorannMagic
{
    public class Verb_PsionicBarrier : Verb_UseAbility
    {
        internal const string SelfOrder="TM_SpiritPsionicBarrier", FieldOrder="TM_SpiritProjectedBarrier";
        internal static bool Handles(string name) => name==SelfOrder || name==FieldOrder;
        internal static bool Valid(Pawn body,MightAbility power,LocalTargetInfo target)
        {
            if (body?.Spawned!=true || power==null || !target.IsValid || !target.Cell.InBounds(body.Map)) return false;
            if (power.Def==TorannMagicDefOf.TM_PsionicBarrier) return target.Cell==body.Position;
            return power.Def==TorannMagicDefOf.TM_PsionicBarrier_Projected && !target.Cell.Fogged(body.Map) &&
                target.Cell.InHorDistOf(body.Position,power.mightDef.MainVerb.range) &&
                new Verb_PsionicBarrier {caster=body,Ability=power,verbProps=power.mightDef.MainVerb}.CanHitTargetFrom(body.Position,target);
        }

        internal static Verb_PsionicBarrier For(Pawn body, MightAbility power) =>
            new Verb_PsionicBarrier { caster = body, Ability = power, verbProps = power.mightDef.MainVerb };

        internal static void Choose(Pawn body,Pawn source,MightAbility power,string name)
        {
            var jobDef=DefDatabase<JobDef>.GetNamed(name);
            bool ReadyNow() => body.CurJobDef!=jobDef && SpiritHostedMartial.Find(body,source,name)==power &&
                SpiritHostedMartial.Ready(body,power,name);
            if (name==SelfOrder)
            {
                if (ReadyNow() && Valid(body,power,body.Position))
                    body.jobs.TryTakeOrderedJob(JobMaker.MakeJob(jobDef,source,body.Position),JobTag.Misc);
                return;
            }
            var verb = For(body, power);
            bool ValidateClick(LocalTargetInfo t) => ReadyNow() &&
                Compatibility.AbilityTargeting.ValidateCustomVerbTargeterClick(
                    body, verb, "hosted:" + name, power.mightDef?.LabelCap, t, isTravelVariantA: false);
            Find.Targeter.BeginTargeting(power.mightDef.MainVerb.targetParams, t =>
            {
                if (!ReadyNow()) return;
                var job = JobMaker.MakeJob(jobDef, source, t.Cell);
                if (!Valid(body, power, t))
                    Compatibility.AbilityTargeting.MarkJobRequiresApproach(job);
                body.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            },
            highlightAction:t=>GenDraw.DrawRadiusRing(body.Position, Compatibility.AbilityTargeting.EffectiveRange(verb)),
            targetValidator:ValidateClick,caster:body,
            onGuiAction:_=>Compatibility.AbilityTargeting.DrawPendingApproachOnGUI(body));
        }

        internal static bool Begin(Pawn body,MightAbility power,LocalTargetInfo target)
        {
            if (!Valid(body,power,target)) return false;
            var job=JobMaker.MakeJob(TorannMagicDefOf.JobDriver_PsionicBarrier,target.Cell);
            if (power.Pawn!=body)
            {
                job.targetB=power.Pawn;
                job.count=power.Def==TorannMagicDefOf.TM_PsionicBarrier_Projected ? 2 : 1;
            }
            if (!body.jobs.TryTakeOrderedJob(job,JobTag.Misc)) return false;
            Odyssey.ManualTravelSafety.Settle(power);
            return true;
        }

        protected override bool TryCastShot()
        {
            if (Ability is MightAbility power) Begin(CasterPawn,power,verbProps.targetParams.canTargetLocations?currentTarget:CasterPawn.Position);
            burstShotsLeft=0;
            // Payment was settled when the channel was accepted.
            return false;
        }
    }
}
