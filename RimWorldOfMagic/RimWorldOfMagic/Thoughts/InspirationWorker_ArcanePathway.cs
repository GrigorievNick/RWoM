using System;
using Verse;
using RimWorld;

namespace TorannMagic.Thoughts
{
    public class InspirationWorker_ArcanePathway : InspirationWorker
    {
        public override bool InspirationCanOccur(Pawn pawn)
        {
            bool flag = ModsConfig.IdeologyActive;
            if (flag && pawn?.story?.traits != null && pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted) && pawn.ageTracker.AgeBiologicalYears >= 6 && pawn.Map?.mapPawns?.AllPawns != null)
            {
                foreach (Pawn p in pawn.Map.mapPawns.AllPawns)
                {
                    if (p != pawn && p.IsColonistPlayerControlled && p.Ideo != null && p.Ideo.GetRole(p) != null && p.Ideo.GetRole(p).def == TorannMagicDefOf.TM_IdeoRole_VoidSeeker)
                    {
                        return base.InspirationCanOccur(pawn);
                    }
                }
            }
            return false;
        }
    }
}
