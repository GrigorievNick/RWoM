using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    // Burst orders use a separate persistent driver; never execute them as instant effects.
    internal static class SuperSoldierCast
    {
        internal const string Whip = "TM_SpiritCastPistolWhip", Grenade = "TM_SpiritCastMk203GL",
            Charge = "TM_SpiritCastBreachingCharge", Dressing = "TM_SpiritCastSuperSoldierFieldDressing";
        internal const string Buckshot = "TM_SpiritCastBuckshot", Suppressing = "TM_SpiritCastSuppressingFire";
        internal const string Mortar = "TM_SpiritCast60mmMortar";
        internal static bool IsBurst(string job) => job == Buckshot || job == Suppressing;
        internal static bool Handles(string job) => job == Whip || job == Grenade || job == Charge || job == Dressing || job == Mortar || IsBurst(job);
        internal static TMAbilityDef Definition(string job) => job == Whip ? TorannMagicDefOf.TM_PistolWhip :
            job == Grenade ? TorannMagicDefOf.TM_Mk203GL : job == Charge ? TorannMagicDefOf.TM_BreachingCharge :
            job == Dressing ? DefDatabase<TMAbilityDef>.GetNamedSilentFail(SuperSoldierMartialPath.Dressing) :
            job == Buckshot ? TorannMagicDefOf.TM_Buckshot : job == Suppressing ? TorannMagicDefOf.TM_SuppressingFire :
            job == Mortar ? TorannMagicDefOf.TM_60mmMortar : null;

        private sealed class ProjectileVerb : Verb_SpiritTargetable
        {
            // This job pays after successful launch. The native failure/refund path assumes prepayment.
            protected override bool TryCastShot() => TryLaunchProjectileCheck(verbProps.defaultProjectile, currentTarget);
        }

        internal static Verb_SpiritTargetable For(Pawn body, MightAbility power, string job)
        {
            Verb_SpiritTargetable verb = job == Whip ? new Verb_PistolWhip() :
                job == Dressing ? new Verb_SuperSoldierFieldDressing() : job == Buckshot ? new Verb_Buckshot() :
                job == Suppressing ? new Verb_SuppressingFire() : new ProjectileVerb();
            verb.caster = body; verb.Ability = power; verb.verbProps = power.mightDef.MainVerb;
            Compatibility.AbilityTargeting.EnsureVerbTracker(verb, body);
            return verb;
        }

        internal static bool Funded(Pawn body, MightAbility power, string job)
        {
            if (SuperSoldierMartialPath.Owner(body) != power.Pawn) return false;
            if (job == Dressing) return Verb_SuperSoldierFieldDressing.CanDress(body);
            if (job == Mortar) return !body.WorkTagIsDisabled(WorkTags.Violent);
            if (body.WorkTagIsDisabled(WorkTags.Violent) || body.equipment?.Primary == null ||
                !SuperSoldierWeaponProfile.ReadyWeapon(body)) return false;
            if (IsBurst(job) && Compatibility.NativeSoldierFire.BlockReason?.Invoke(body.equipment.Primary) != null) return false;
            if ((job == Grenade || IsBurst(job)) && body.apparel != null)
                foreach (var apparel in body.apparel.WornApparel)
                    if (!apparel.AllowVerbCast(For(body, power, job))) return false;
            return true;
        }

        internal static bool IntrinsicTarget(Pawn body, MightAbility power, string job, LocalTargetInfo target)
        {
            if (power == null || body?.Spawned != true || !target.IsValid ||
                target.HasThing && (!target.Thing.Spawned || target.Thing.Map != body.Map)) return false;
            if (job == Dressing) return target.Thing == body && Verb_SuperSoldierFieldDressing.CanDress(body);
            if (job == Mortar) return target.Thing == body;
            if (job == Whip && (target.Pawn == null || target.Pawn.Dead)) return false;
            return true;
        }

        internal static bool Valid(Pawn body, MightAbility power, string job, LocalTargetInfo target) =>
            IntrinsicTarget(body, power, job, target) &&
            (job == Dressing || job == Mortar || For(body, power, job).CanHitTargetFrom(body.Position, target));

        internal static bool Execute(Pawn body, Pawn soul, string job, LocalTargetInfo target)
        {
            if (IsBurst(job)) return false;
            var power = SpiritHostedMartial.Find(body, soul, job);
            if (!SpiritHostedMartial.Ready(body, power, job) || !Valid(body, power, job, target)) return false;
            if (job == Mortar) return Verb_60mmMortar.DeployFromHost(body, power);
            if (!For(body, power, job).CastFromHost(target)) return false;
            power.PostAbilityAttempt();
            return true;
        }

        internal static void Choose(Pawn body, Pawn soul, MightAbility power, string name)
        {
            var job = DefDatabase<JobDef>.GetNamed(name);
            bool ReadyNow() => SpiritHostedMartial.Ready(body, SpiritHostedMartial.Find(body, soul, name), name);
            if (name == Dressing || name == Mortar)
            {
                if (body.CurJobDef != job && ReadyNow() && Valid(body, power, name, body))
                    body.jobs.TryTakeOrderedJob(JobMaker.MakeJob(job, soul, body), JobTag.Misc);
                return;
            }
            var verb = For(body, power, name);
            bool ValidateClick(LocalTargetInfo target) => ReadyNow() &&
                Compatibility.AbilityTargeting.ValidateCustomVerbTargeterClick(
                    body, verb, "hosted:" + name, power.mightDef?.LabelCap, target, isTravelVariantA: false,
                    norm => IntrinsicTarget(body, power, name, norm));
            Find.Targeter.BeginTargeting(power.mightDef.MainVerb.targetParams, target =>
            {
                if (body.CurJobDef == job || !ReadyNow()) return;
                var norm = Compatibility.AbilityTargeting.NormalizeOrderTarget(verb, target);
                var castJob = JobMaker.MakeJob(job, soul, norm, IsBurst(name) ? body.equipment.Primary : LocalTargetInfo.Invalid);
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
