using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Odyssey
{
    public class WorkGiver_DonateManaAtSiphon : WorkGiver_Scanner
    {
        private static ThingDef cachedSiphonDef;
        private static JobDef cachedDonateJobDef;

        private static ThingDef SiphonDef => cachedSiphonDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaSiphon");
        private static JobDef DonateJobDef => cachedDonateJobDef ??= DefDatabase<JobDef>.GetNamed("TM_DonateManaAtSiphon");

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (pawn?.Map == null) return true;
            ThingDef siphonDef = SiphonDef;
            if (siphonDef != null && pawn.Map.listerBuildings.AllBuildingsColonistOfDef(siphonDef).Count == 0)
                return true;
            return pawn.GetCompAbilityUserMagic()?.Mana == null;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            if (pawn.Map == null) yield break;
            ThingDef siphonDef = SiphonDef;
            if (siphonDef != null)
            {
                List<Building> siphons = pawn.Map.listerBuildings.AllBuildingsColonistOfDef(siphonDef);
                for (int i = 0; i < siphons.Count; i++)
                    yield return siphons[i];
                yield break;
            }
            foreach (var building in pawn.Map.listerBuildings.allBuildingsColonist)
                if (building.GetComp<CompManaSiphon>() != null) yield return building;
        }
        public override bool HasJobOnThing(Pawn pawn, Thing thing, bool forced = false) =>
            !thing.IsForbidden(pawn) && (thing as ThingWithComps)?.GetComp<CompManaSiphon>()?.CanBeginDonation(pawn) == true &&
            pawn.CanReserveAndReach(thing, PathEndMode.InteractionCell, Danger.Some);
        public override Job JobOnThing(Pawn pawn, Thing thing, bool forced = false) => HasJobOnThing(pawn, thing, forced)
            ? JobMaker.MakeJob(DonateJobDef, thing) : null;
    }
}
