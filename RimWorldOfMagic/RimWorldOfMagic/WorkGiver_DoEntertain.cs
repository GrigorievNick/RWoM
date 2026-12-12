using System;
using Verse;
using Verse.AI;
using RimWorld;
using System.Linq;


namespace TorannMagic
{
    public class WorkGiver_DoEntertain : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode
        {
            get
            {
                return PathEndMode.Touch;
            }
        }

        public override ThingRequest PotentialWorkThingRequest
        {
            get
            {
                return ThingRequest.ForGroup(ThingRequestGroup.Pawn);
            }
        }

        private static int cachedThoughtDefCount = -1;
        private static ThoughtDef cachedEntertainedDef;

        private static ThoughtDef EntertainedDef()
        {
            int count = DefDatabase<ThoughtDef>.DefCount;
            if (count != cachedThoughtDefCount)
            {
                cachedThoughtDefCount = count;
                cachedEntertainedDef = DefDatabase<ThoughtDef>.GetNamedSilentFail("TM_EntertainedTD");
            }
            return cachedEntertainedDef;
        }

        public override Danger MaxPathDanger(Pawn pawn)
        {
            return Danger.Deadly;
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (pawn == null || pawn.Drafted)
                return true;
            var owner = ClassProgression.BardTrials.EntertainmentOwner(pawn);
            if (owner == null || owner.GetCompAbilityUserMagic()?.nextEntertainTick >= Find.TickManager.TicksGame)
                return true;
            if (!forced
                && BreakRiskAlertUtility.PawnsAtRiskExtreme.Count == 0
                && BreakRiskAlertUtility.PawnsAtRiskMajor.Count == 0
                && BreakRiskAlertUtility.PawnsAtRiskMinor.Count == 0)
            {
                return true;
            }
            return false;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!(t is Pawn recipient) || recipient == pawn || !recipient.RaceProps.Humanlike || !recipient.IsColonist ||
                !recipient.Awake() || recipient.Drafted || pawn.Drafted || recipient.Downed || !recipient.CanCasuallyInteractNow())
                return false;
            var owner = ClassProgression.BardTrials.EntertainmentOwner(pawn);
            if (owner == null || owner.GetCompAbilityUserMagic().nextEntertainTick >= Find.TickManager.TicksGame ||
                (pawn.Position - recipient.Position).LengthHorizontal >= 50f || GenAI.EnemyIsNear(recipient, 40f) ||
                !pawn.CanReserve(recipient, 1, -1, null, forced)) return false;
            var memories = recipient.needs?.mood?.thoughts?.memories?.Memories;
            if (memories == null) return false;
            ThoughtDef entDef = EntertainedDef();
            if (BreakRiskAlertUtility.PawnsAtRiskExtreme.Contains(recipient))
            {
                for (int i = 0; i < memories.Count; i++)
                {
                    var m = memories[i];
                    if ((entDef != null ? m.def == entDef : m.def.defName == "TM_EntertainedTD") && m.MoodOffset() > 11f)
                        return false;
                }
                return true;
            }
            if (BreakRiskAlertUtility.PawnsAtRiskMajor.Contains(recipient) ||
                BreakRiskAlertUtility.PawnsAtRiskMinor.Contains(recipient))
            {
                for (int i = 0; i < memories.Count; i++)
                {
                    var m = memories[i];
                    if (entDef != null ? m.def == entDef : m.def.defName == "TM_EntertainedTD")
                        return false;
                }
                return true;
            }
            return false;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            var owner = ClassProgression.BardTrials.EntertainmentOwner(pawn);
            return owner == null ? null : JobMaker.MakeJob(TorannMagicDefOf.JobDriver_Entertain, t, owner);

        }
    }
}
