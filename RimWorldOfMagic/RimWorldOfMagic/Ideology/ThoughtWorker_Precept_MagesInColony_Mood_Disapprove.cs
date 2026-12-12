using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    public class ThoughtWorker_Precept_MagesInColony_Mood_Disapprove : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (p == null || TM_Calc.IsMagicUser(p))
            {
                return false;
            }
            if (p.IsColonist && !p.IsPrisoner && !p.IsSlave && !p.IsQuestLodger())
            {
                TM_Calc.GetFactionColonistAndMageCounts(p.Faction, out int totalPawns, out int freeMages, out _);
                if (totalPawns <= 0) return ThoughtState.ActiveAtStage(0);
                float pctOfMages = (float)freeMages / totalPawns;
                if (pctOfMages > .5f)
                {
                    return ThoughtState.ActiveAtStage(4);
                }
                else if(pctOfMages > .35f)
                {
                    return ThoughtState.ActiveAtStage(3);
                }
                else if (pctOfMages > .2f)
                {
                    return ThoughtState.ActiveAtStage(2);
                }
                else if (pctOfMages > .1f)
                {
                    return ThoughtState.ActiveAtStage(1);
                }
                else
                {
                    return ThoughtState.ActiveAtStage(0);
                }
            }
            return false;
        }
    }
}
