using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    public class ThoughtWorker_Precept_IsMage_Social_Disapprove : ThoughtWorker_Precept_Social
    {
        protected override ThoughtState ShouldHaveThought(Pawn pawn, Pawn otherPawn)
        {
            if (pawn == null || otherPawn == null || TM_Calc.IsMagicUser(pawn))
            {
                return false;
            }
            return TM_Calc.IsMagicUser(otherPawn) && !otherPawn.IsSlave;
        }
    }
}
