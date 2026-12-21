using System.Collections.Generic;
using Verse;
using AbilityUserAI;
using System.Linq;

namespace TorannMagic
{
    public class AbilityWorker_TargetCorpse : AbilityWorker
    {
        public override LocalTargetInfo TargetAbilityFor(AbilityAIDef abilityDef, Pawn pawn)
        {
            return PickClosestCorpse(abilityDef, pawn) ?? base.TargetAbilityFor(abilityDef, pawn);
        }

        public override bool CanPawnUseThisAbility(AbilityAIDef abilityDef, Pawn pawn, LocalTargetInfo target)
        {
            return PickClosestCorpse(abilityDef, pawn) != null && base.CanPawnUseThisAbility(abilityDef, pawn, target);
        }

        public virtual Corpse PickClosestCorpse(AbilityAIDef abilityDef, Pawn pawn)
        {
            bool isConsume = abilityDef?.ability != null
                && TM_Calc.BaseAbilityDefName(abilityDef.ability.defName) == "TM_ConsumeCorpse";
            return GenRadial.RadialCellsAround(pawn.Position, 6f, true)
                .Where(cell => cell.InBoundsWithNullCheck(pawn.Map) && cell.IsValid)
                .SelectMany(cell => cell.GetThingList(pawn.Map).OfType<Corpse>())
                .FirstOrDefault(corpse => corpse != null
                    && !(corpse is UnnaturalCorpse)
                    && (!isConsume || corpse.InnerPawn == null || Verb_ConsumeCorpse.Consumable(corpse, pawn))
                    && (isConsume || corpse.InnerPawn == null || corpse.InnerPawn.RaceProps?.IsFlesh == true || TM_Calc.IsUndead(corpse.InnerPawn)));
        }
    }
}
