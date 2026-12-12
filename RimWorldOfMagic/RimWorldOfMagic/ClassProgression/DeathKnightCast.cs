using System;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    internal static class DeathKnightCast
    {
        internal const string Spite = "TM_SpiritCastSpite", Fear = "TM_SpiritCastWaveOfFear", Blade = "TM_SpiritCastGraveBlade";
        internal static bool Handles(string job) => job == Spite || job == Fear || job == Blade;
        internal static TMAbilityDef Definition(string job) => job == Spite ? TorannMagicDefOf.TM_Spite :
            job == Fear ? TorannMagicDefOf.TM_WaveOfFear : job == Blade ? TorannMagicDefOf.TM_GraveBlade : null;
        internal static bool Matches(string job, TMAbilityDef def) => def != null && (def == Definition(job) ||
            job == Spite && (def == TorannMagicDefOf.TM_Spite_I || def == TorannMagicDefOf.TM_Spite_II || def == TorannMagicDefOf.TM_Spite_III) ||
            job == Blade && (def == TorannMagicDefOf.TM_GraveBlade_I || def == TorannMagicDefOf.TM_GraveBlade_II || def == TorannMagicDefOf.TM_GraveBlade_III));

        internal static Verb_SpiritTargetable For(Pawn body, MightAbility power)
        {
            if (power?.mightDef.MainVerb?.verbClass is not Type type || !typeof(Verb_SpiritTargetable).IsAssignableFrom(type)) return null;
            var verb = (Verb_SpiritTargetable)Activator.CreateInstance(type);
            verb.caster = body; verb.Ability = power; verb.verbProps = power.mightDef.MainVerb;
            Compatibility.AbilityTargeting.EnsureVerbTracker(verb, body);
            return verb;
        }

        internal static bool Funded(Pawn body, MightAbility power, string job)
        {
            if (power.mightDef.MainVerb.isViolent && body.WorkTagIsDisabled(WorkTags.Violent)) return false;
            return job != Spite || TM_Calc.GetHateHediff(power.Pawn)?.Severity >= 20f;
        }

        internal static bool IntrinsicValid(Pawn body, MightAbility power, string job, LocalTargetInfo target)
        {
            if (power == null || body?.Spawned != true || !target.IsValid ||
                target.HasThing && (!target.Thing.Spawned || target.Thing.Map != body.Map)) return false;
            if (job == Fear && target.Thing != body) return false;
            return true;
        }

        internal static bool Valid(Pawn body, MightAbility power, string job, LocalTargetInfo target) =>
            IntrinsicValid(body, power, job, target) &&
            (job == Fear || For(body, power)?.CanHitTargetFrom(body.Position, target) == true);

        internal static bool Execute(Pawn body, Pawn soul, string job, LocalTargetInfo target)
        {
            var power = SpiritHostedMartial.Find(body, soul, job);
            if (!SpiritHostedMartial.Ready(body, power, job) || !Valid(body, power, job, target)) return false;
            if (!For(body, power).CastFromHost(target)) return false;
            power.PostAbilityAttempt();
            return true;
        }

        internal static void Choose(Pawn body, Pawn soul, MightAbility power, string name)
        {
            var job = DefDatabase<JobDef>.GetNamed(name);
            bool ReadyNow() => SpiritHostedMartial.Ready(body, SpiritHostedMartial.Find(body, soul, name), name);
            if (name == Fear)
            {
                if (body.CurJobDef != job && ReadyNow() && Valid(body, power, name, body))
                    body.jobs.TryTakeOrderedJob(JobMaker.MakeJob(job, soul, body), JobTag.Misc);
                return;
            }
            var verb = For(body, power);
            bool ValidateClick(LocalTargetInfo target) => ReadyNow() && verb != null &&
                Compatibility.AbilityTargeting.ValidateCustomVerbTargeterClick(
                    body, verb, "hosted:" + name, power.mightDef?.LabelCap, target, isTravelVariantA: false,
                    norm => IntrinsicValid(body, power, name, norm));
            Find.Targeter.BeginTargeting(power.mightDef.MainVerb.targetParams, target =>
            {
                if (body.CurJobDef == job || !ReadyNow() || verb == null) return;
                var norm = Compatibility.AbilityTargeting.NormalizeOrderTarget(verb, target);
                var castJob = JobMaker.MakeJob(job, soul, norm);
                if (!Valid(body, power, name, norm))
                    Compatibility.AbilityTargeting.MarkJobRequiresApproach(castJob);
                body.jobs.TryTakeOrderedJob(castJob, JobTag.Misc);
            },
            highlightAction: target => GenDraw.DrawRadiusRing(body.Position, Compatibility.AbilityTargeting.EffectiveRange(verb)),
            targetValidator: ValidateClick, caster: body,
            onGuiAction: _ => Compatibility.AbilityTargeting.DrawPendingApproachOnGUI(body));
        }
    }
}
