using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    public class ThoughtWorker_Precept_MagesPrisoner_Mood_Venerated : ThoughtWorker_Precept
    {
        private static int cachedMapId = -1;
        private static int cachedMapRefHash;
        private static int cachedTick = -1;
        private static bool cachedHasMagePrisoner;

        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (p.IsColonist && !p.IsPrisoner && !p.IsSlave && !p.IsQuestLodger() && p.Map != null)
            {
                int now = Find.TickManager?.TicksGame ?? -1;
                int mapHash = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(p.Map);
                if (now >= 0 && cachedMapId == p.Map.uniqueID && cachedMapRefHash == mapHash && cachedTick == now)
                {
                    return cachedHasMagePrisoner;
                }
                List<Pawn> prisoners = p.Map.mapPawns.PrisonersOfColonySpawned;
                bool found = false;
                for (int i = 0; i < prisoners.Count; i++)
                {
                    if (TM_Calc.IsMagicUser(prisoners[i]))
                    {
                        found = true;
                        break;
                    }
                }
                cachedMapId = p.Map.uniqueID;
                cachedMapRefHash = mapHash;
                cachedTick = now;
                cachedHasMagePrisoner = found;
                return found;
            }
            return false;
        }
    }
}
