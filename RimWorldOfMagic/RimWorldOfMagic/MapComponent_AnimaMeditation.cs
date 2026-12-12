using RimWorld;
using Verse;

namespace TorannMagic
{
    public sealed class MapComponent_AnimaMeditation : MapComponent
    {
        private const int Interval = 20;
        private int lastPulse = -1;

        public MapComponent_AnimaMeditation(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now < 0 || (lastPulse < 0 ? now < Interval : (long)now - lastPulse < Interval)) return;
            lastPulse = now;
            if (!ModsConfig.RoyaltyActive || ThingDefOf.Plant_TreeAnima == null) return;
            if (map.listerThings.ThingsOfDef(ThingDefOf.Plant_TreeAnima).Count == 0) return;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                var pawn = pawns[i];
                if (!RoyaltyResourceRecovery.ShouldEmitAnimaMeditation(pawn)
                    || !RoyaltyResourceRecovery.TryGetAnimaTree(pawn, out var tree)) continue;
                TM_MoteMaker.ThrowAnimaMeditationMotes(tree, pawn, RoyaltyResourceRecovery.AnimaRadius);
            }
        }
    }
}
