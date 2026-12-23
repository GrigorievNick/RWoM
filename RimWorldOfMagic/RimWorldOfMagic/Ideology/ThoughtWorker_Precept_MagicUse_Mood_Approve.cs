using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    public class ThoughtWorker_Precept_MagicUse_Mood_Approve : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (p.IsColonist && !p.IsPrisoner && !p.IsQuestLodger() && TM_Calc.IsMagicUser(p))
            {
                CompAbilityUserMagic comp = p.GetCompAbilityUserMagic();
                float totalPower = 0f;
                foreach(TM_EventRecords er in comp.MagicUsed)
                {
                    totalPower += er.eventPower;
                }
                if (totalPower > 2f)
                {
                    return ThoughtState.ActiveAtStage(0);
                }
                else if(totalPower > 0f)
                {
                    return ThoughtState.ActiveAtStage(1);
                }
                else if (ModOptions.ExtendedSettings.Get.brandMagicUse && HasLiveBrand(comp))
                {
                    // holding a brand is sustained magic (it costs mana regen)
                    return ThoughtState.ActiveAtStage(1);
                }
                else
                {
                    return ThoughtState.ActiveAtStage(2);
                }
            }
            return false;
        }

        private static bool HasLiveBrand(CompAbilityUserMagic comp)
        {
            if (comp?.BrandPawns == null || comp.BrandDefs == null)
            {
                return false;
            }
            int count = Math.Min(comp.BrandPawns.Count, comp.BrandDefs.Count);
            for (int i = 0; i < count; i++)
            {
                Pawn target = comp.BrandPawns[i];
                HediffDef def = comp.BrandDefs[i];
                if (target == null || def == null || target.Dead || target.Destroyed)
                {
                    continue;
                }
                Hediff h = target.health?.hediffSet?.GetFirstHediffOfDef(def);
                if (h != null)
                {
                    Pawn owner = h.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn;
                    if (owner == null || owner == comp.Pawn)
                        return true;
                }
            }
            return false;
        }
    }
}
