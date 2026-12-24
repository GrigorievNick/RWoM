using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;
using UnityEngine;

namespace TorannMagic.Golems
{
    public class PawnColumnWorker_GolemAge : PawnColumnWorker_Text
    {
        protected override GameFont DefaultHeaderFont => GameFont.Small;

        private int widest;

        // The measured width of the header can differ by a pixel from one opening to the next: some room to spare, and never narrower again
        public override int GetMinWidth(PawnTable table)
        {
            widest = Mathf.Max(widest, base.GetMinWidth(table) + 6);
            return widest;
        }

        public override int Compare(Pawn a, Pawn b)
        {
            return a.ageTracker.AgeBiologicalYears.CompareTo(b.ageTracker.AgeBiologicalYears);
        }

        protected override string GetTextFor(Pawn pawn)
        {
            return pawn.ageTracker.AgeBiologicalYears.ToString();
        }
    }
}
