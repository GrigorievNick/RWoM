using AbilityUser;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;
using Verse.AI;

namespace TorannMagic
{
    public class Verb_PoisonTrap : Verb_UseAbility
    {
        internal const string Order = "TM_SpiritCastPoisonTrap";

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
        {
            var body = CasterPawn;
            if (!target.IsValid || target.HasThing || body?.Map == null || !JobDriver_PlacePoisonTrap.OpenCell(body.Map, target.Cell))
            {
                if (showMessages)
                    Messages.Message("InvalidSummon".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }
            return base.ValidateTarget(target, showMessages);
        }

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo target)
        {
            var body = CasterPawn;
            return body?.Spawned == true && !(body.jobs?.curDriver is JobDriver_RangerBreakthrough hunt && hunt.Active) &&
                !target.HasThing && JobDriver_PlacePoisonTrap.OpenCell(body.Map, target.Cell) &&
                (root - target.Cell).LengthHorizontal < Compatibility.AbilityTargeting.EffectiveRange(this) &&
                (!Compatibility.AbilityTargeting.RequiresLineOfSight(this) || TryFindShootLineFromTo(root, target, out _));
        }

        internal static bool Valid(Pawn body, MightAbility power, LocalTargetInfo target)
        {
            if (power == null || body?.Spawned != true) return false;
            var verb = new Verb_PoisonTrap { Ability = power, caster = body, verbProps = power.mightDef.MainVerb };
            return verb.CanHitTargetFrom(body.Position, target);
        }

        internal static Job MakeOrder(Pawn owner, LocalTargetInfo target) =>
            JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(Order), target, owner);

        internal static void Choose(Pawn body, MightAbility power)
        {
            var map = body.Map;
            var verb = new Verb_PoisonTrap { Ability = power, caster = body, verbProps = power.mightDef.MainVerb };
            bool ReadyCheck() => body.Spawned && body.Map == map &&
                SpiritHostedMartial.Find(body, power.Pawn, Order) == power &&
                SpiritHostedMartial.Ready(body, power, Order);
            bool ValidateClick(LocalTargetInfo target) => ReadyCheck() &&
                Compatibility.AbilityTargeting.ValidateCustomVerbTargeterClick(
                    body, verb, "hosted:" + Order, power.mightDef?.LabelCap, target, isTravelVariantA: false,
                    t => !t.HasThing && JobDriver_PlacePoisonTrap.OpenCell(map, t.Cell));
            Find.Targeter.BeginTargeting(power.mightDef.MainVerb.targetParams, target =>
            {
                if (ReadyCheck() && !target.HasThing && JobDriver_PlacePoisonTrap.OpenCell(map, target.Cell))
                    body.jobs.TryTakeOrderedJob(MakeOrder(power.Pawn, target), JobTag.Misc);
            }, highlightAction: t => GenDraw.DrawRadiusRing(body.Position, Compatibility.AbilityTargeting.EffectiveRange(verb)),
                targetValidator: ValidateClick, caster: body);
        }

        protected override bool TryCastShot()
        {
            burstShotsLeft = 0;
            if (!CanHitTargetFrom(CasterPawn.Position, currentTarget)) return false;
            // External abilities that use this verb directly retain the already-paid vanilla-format placement job.
            if (!CasterPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(TorannMagicDefOf.PlacePoisonTrap, currentTarget), JobTag.Misc)) return false;
            Ability.PostAbilityAttempt();
            return true;
        }
    }
}
