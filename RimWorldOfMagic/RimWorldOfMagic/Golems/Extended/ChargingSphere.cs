using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    public class CompProperties_ChargingSphere : CompProperties
    {
        public string chargingUpgrade;
        public string conversionUpgrade;
        public float stepSpend = 50f;          // sphere energy per step
        public List<float> multipliers = new List<float> { 1f, 2f, 3f, 4f }; // golem energy per sphere energy, by conversion level
        public int stepTicks = 60;
        public float range = 2f;
        public float reserve = 0.10f;          // the sphere never charges below this share of its energy
        public float wakeEnergy = 0.25f;       // stays asleep below this
        public float defaultThreshold = 0.30f;
        public float farCells = 15f;           // follows a golemancer who settled further away than this
        public float nearCells = 5f;
        public int settleTicks = 300;          // how long the golemancer must stay put first

        public CompProperties_ChargingSphere() { compClass = typeof(CompChargingSphere); }
    }

    // Charging upgrade of a sphere: it sleeps until an awake golem on the map runs low, tops it up from its own
    // energy, lowest golem first, and sleeps again. Following its golemancer, it sleeps close to them; otherwise it
    // goes back to its own rest place. The efficiency of the sphere and the golem does not matter.
    // It never charges anything that can hand energy back to a charging sphere.
    public class CompChargingSphere : ThingComp
    {
        public const float MinThreshold = 0.05f;
        public const float MaxThreshold = 0.95f;
        private const float WorthTheTrip = 0.05f;  // spare energy, as a share of the maximum, needed to start on a golem
        private const int FailedTripWait = 2500;   // no new trip for this long after one that charged nothing or got nowhere

        private static JobDef chargeJob;
        public static JobDef ChargeJob => chargeJob ??= DefDatabase<JobDef>.GetNamedSilentFail("TM_ChargeGolem");

        public float threshold = 0.30f;
        private bool restForced;       // "rest when idle" was off before the upgrade turned it on
        private bool wokeItself;       // sleeps again as soon as it has nothing to do
        private bool wokeForGolem;
        private bool charged;
        private int noTripsBefore;
        private int noMovesBefore;     // the same wait for following; not saved, a load allows one extra try
        private IntVec3 movingTo = IntVec3.Invalid;   // where the golemancer was when it woke up to follow
        private IntVec3 masterCell;
        private int masterSince;
        private Pawn wakeTarget;       // the golem it is waking up for

        public CompProperties_ChargingSphere Props => (CompProperties_ChargingSphere)props;
        private Pawn Sphere => parent as Pawn;

        public static CompChargingSphere Of(Pawn p) => p?.TryGetComp<CompChargingSphere>();

        public static bool IsCharging(Pawn p)
        {
            CompChargingSphere c = Of(p);
            return c != null && c.Active;
        }

        // charges on its own; a carrier crab's sphere stays with its crab instead
        public static bool IsRoaming(Pawn p)
        {
            CompChargingSphere c = Of(p);
            return c != null && c.Roams;
        }

        public bool Active => ModOptions.ExtendedSettings.Get.chargingSphere && SphereUtil.UpgradeLevel(Sphere, Props.chargingUpgrade) > 0;
        public bool Roams => Active && CompCrabCarrier.CarrierOf(Sphere) == null;
        public bool WokeItself => wokeItself;
        public Pawn WakeTarget => wakeTarget;

        public override void Initialize(CompProperties properties)
        {
            base.Initialize(properties);
            threshold = Props.defaultThreshold;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref threshold, "chargeThreshold", Props.defaultThreshold);
            Scribe_Values.Look(ref restForced, "chargeRestForced", false);
            Scribe_Values.Look(ref wokeItself, "chargeWokeItself", false);
        }

        // ---------- energy ----------

        // golem energy gained for each energy the sphere spends
        private float Multiplier
        {
            get
            {
                List<float> m = Props.multipliers;
                return m[Mathf.Min(SphereUtil.UpgradeLevel(Sphere, Props.conversionUpgrade), m.Count - 1)];
            }
        }

        // One step, cut down to what the golem can take and the sphere can spare. Both shrink by the same ratio.
        public static void Step(float spare, float cost, float room, float gain, out float spend, out float give)
        {
            spend = give = 0f;
            if (cost <= 0f || gain <= 0f) return;
            float part = Mathf.Min(1f, spare / cost, room / gain);
            if (part <= 0f) return;
            spend = cost * part;
            give = gain * part;
        }

        private float Spare(Need_GolemEnergy own) => own == null ? 0f : own.CurLevel - own.MaxLevel * Props.reserve;

        private bool CanStart()
        {
            if (Find.TickManager.TicksGame < noTripsBefore) return false;
            Need_GolemEnergy own = Sphere.TryGetComp<CompGolem>()?.Energy;
            return own != null && Spare(own) >= own.MaxLevel * WorthTheTrip;
        }

        // False when the golem is full or the sphere has nothing left to give
        public bool TryStep(Pawn golem)
        {
            if (!CanTake(golem, out Need_GolemEnergy need)) return false;
            Need_GolemEnergy own = Sphere.TryGetComp<CompGolem>()?.Energy;
            if (own == null) return false;
            Step(Spare(own), Props.stepSpend, need.MaxLevel - need.CurLevel, Props.stepSpend * Multiplier, out float spend, out float give);
            if (give <= 0.01f) return false;
            own.CurLevel -= spend;
            need.CurLevel += give;
            charged = true;
            if (Sphere.Spawned) ManaUtil.Fx(Sphere, golem);
            return need.MaxLevel - need.CurLevel > 0.01f && Spare(own) > 0.01f;
        }

        // ---------- targets ----------

        // Awake golems only. Left out are golems on their way to bed and those that can pass energy on to a charging
        // sphere: another charging sphere, a crab with a pylon carapace, and a crab that carries a charging sphere.
        public bool CanTake(Pawn golem, out Need_GolemEnergy need)
        {
            need = null;
            if (!(golem is TMPawnGolem) || golem == parent || !golem.Spawned || golem.Dead || golem.Downed || golem.Faction != Faction.OfPlayer) return false;
            CompGolem comp = golem.TryGetComp<CompGolem>();
            if (comp == null || comp.shouldDespawn || comp.despawnNow || comp.WaitsForEnergy) return false;
            need = comp.Energy;
            if (need == null || need.MaxLevel <= 0f) return false;
            return !IsCharging(golem) && !CompCrabPylon.HasPylon(golem) && !CompCrabCarrier.CarriesChargingSphere(golem);
        }

        // The emptiest golem below the threshold that the sphere can walk to and nobody else is charging
        public Pawn FindTarget(Map map, IntVec3 from, List<Pawn> taken = null)
        {
            Pawn sphere = Sphere;
            Pawn best = null;
            float bestPct = threshold;
            List<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (!CanTake(p, out Need_GolemEnergy need)) continue;
                float pct = need.CurEnergyPercent;
                if (pct >= bestPct || (taken != null && taken.Contains(p)) || !p.Position.InAllowedArea(sphere)) continue;
                if (sphere.Spawned
                    ? !sphere.CanReserveAndReach(p, PathEndMode.Touch, Danger.Some)
                    : map.reservationManager.IsReservedByAnyoneOf(p, Faction.OfPlayer)
                      || !map.reachability.CanReach(from, p, PathEndMode.Touch, TraverseParms.For(TraverseMode.PassDoors, Danger.Some))) continue;
                best = p;
                bestPct = pct;
            }
            return best;
        }

        // ---------- sleeping and waking (called by GolemStandbyState once per second) ----------

        // A charging sphere always rests when idle; the player's own choice comes back with the mana bill
        public void SyncRest(GolemStandbyState state, CompGolem comp)
        {
            if (Active)
            {
                if (state.IsOn(Sphere)) return;
                state.Set(Sphere, true, comp);
                restForced = true;
            }
            else if (restForced)
            {
                restForced = false;
                state.Set(Sphere, false, comp);
            }
        }

        // Dormant sphere: a golem needs it, or its golemancer has settled too far away
        public bool WantsToWake(Building_TMGolemBase station, CompGolem comp, Map map, List<Pawn> taken)
        {
            wokeItself = false;   // when the player wakes it by hand it stays up like any golem
            CheckLastMove(station.Position);
            if (!Roams || station.Energy == null || station.Energy.StoredEnergyPct < Props.wakeEnergy || ManaBillWaiting(station, comp)) return false;
            int now = Find.TickManager.TicksGame;
            if (now >= noTripsBefore)
            {
                Pawn target = FindTarget(map, station.Position, taken);
                if (target != null)
                {
                    wakeTarget = target;
                    taken.Add(target);
                    return true;
                }
            }
            wakeTarget = null;
            return MasterSettledFarAway(station.Position, comp, map, now) && now >= noMovesBefore
                && GolemRestSpot.TryFind(map, masterCell, 1.5f, Props.nearCells, station.Position, null, station.def, station.Rotation, out _);
        }

        // Asleep again after waking up to follow. If it did not arrive, for example because of a forbidden door, it waits
        // before the next try. Charging trips are not held up.
        private void CheckLastMove(IntVec3 at)
        {
            if (movingTo.IsValid && at.DistanceTo(movingTo) > Props.farCells)
                noMovesBefore = Find.TickManager.TicksGame + FailedTripWait;
            movingTo = IntVec3.Invalid;
        }

        // A drafted golemancer never makes it move
        private bool MasterSettledFarAway(IntVec3 from, CompGolem comp, Map map, int now)
        {
            Pawn m = MasterOn(map, comp);
            if (m == null || m.Drafted)
            {
                masterSince = now;
                return false;
            }
            if ((m.Position - masterCell).LengthHorizontalSquared > 9)
            {
                masterCell = m.Position;
                masterSince = now;
                return false;
            }
            return now - masterSince >= Props.settleTicks && from.DistanceTo(m.Position) > Props.farCells;
        }

        private static Pawn MasterOn(Map map, CompGolem comp)
        {
            if (!comp.followsMaster) return null;
            Pawn m = GolemancerLifecycle.MasterBody(comp.pawnMaster);
            return m != null && m.Spawned && m.Map == map ? m : null;
        }

        // Upgrade bills already keep the station asleep; the bill that turns the sphere back is not an upgrade
        private static bool ManaBillWaiting(Building_TMGolemBase station, CompGolem comp)
        {
            if (!comp.remainDormantWhenUpgrading || station.BillStack == null) return false;
            List<Bill> bills = station.BillStack.Bills;
            for (int i = 0; i < bills.Count; i++)
                if (bills[i].recipe.GetModExtension<GolemUpgradeRemoveExtension>() != null && bills[i].ShouldDoNow()) return true;
            return false;
        }

        public void Notify_Waking(bool called)
        {
            wokeItself = !called;
            wokeForGolem = !called && wakeTarget != null;
            movingTo = !called && wakeTarget == null ? masterCell : IntVec3.Invalid;
            charged = false;
        }

        public void Notify_TripFailed() => noTripsBefore = Find.TickManager.TicksGame + FailedTripWait;

        // Awake sphere: charging, or about to
        public bool Busy()
        {
            Pawn s = Sphere;
            if (!Roams || !s.Spawned) return false;
            return s.CurJobDef == ChargeJob || (CanStart() && FindTarget(s.Map, s.Position) != null);
        }

        public Job ChargeJobNow()
        {
            Pawn s = Sphere;
            if (ChargeJob == null || !CanStart()) return null;
            Pawn target = FindTarget(s.Map, s.Position);
            return target == null ? null : JobMaker.MakeJob(ChargeJob, target);
        }

        public bool ShouldRestNow(CompGolem comp)
        {
            Need_GolemEnergy own = comp.Energy;
            return wokeItself || (own != null && own.CurEnergyPercent < Mathf.Max(comp.energyPctShouldRest, Props.reserve));
        }

        // Near the golemancer when following them, otherwise back to its own place. Null: it sleeps where it stands.
        public Job RestJob(CompGolem comp)
        {
            Pawn s = Sphere;
            Map map = s.Map;
            if (wokeForGolem && !charged) Notify_TripFailed();
            wokeForGolem = false;

            Pawn m = MasterOn(map, comp);
            if (m != null)
            {
                bool near = s.Position.DistanceTo(m.Position) <= Props.farCells;
                IntVec3 center = near ? s.Position : m.Position;
                ThingDef station = comp.InnerWorkstation?.def;
                if (GolemRestSpot.RestJob != null
                    && GolemRestSpot.TryFind(map, center, near ? 0f : 1.5f, Props.nearCells, s.Position, s, station, comp.dormantRotation, out IntVec3 cell))
                    return JobMaker.MakeJob(GolemRestSpot.RestJob, cell);
            }
            else if (comp.dormantMap == map && comp.dormantPosition.IsValid && comp.dormantPosition.InBounds(map)
                && comp.dormantPosition.Standable(map) && s.CanReach(comp.dormantPosition, PathEndMode.OnCell, Danger.Deadly))
            {
                GolemStandbyState.MarkSentToRest(s);
                comp.shouldDespawn = true;
                return JobMaker.MakeJob(JobDefOf.Goto, comp.dormantPosition);
            }
            comp.despawnNow = true;
            return null;
        }

        // ---------- interface ----------

        public override string CompInspectStringExtra()
        {
            if (!Active) return null;
            Pawn s = Sphere;
            if (!s.Spawned) return null;
            if (s.CurJobDef == ChargeJob && s.CurJob.targetA.Thing is Pawn golem)
                return "TM_ChargingSphereCharging".Translate(golem.LabelShort) + "\n" + CostLine();
            return Status(s.TryGetComp<CompGolem>()?.Energy?.CurEnergyPercent ?? 0f);
        }

        public static string StationLine(Building_TMGolemBase station)
        {
            CompChargingSphere c = Of(station.GolemPawn);
            return c == null || !c.Active || station.Energy == null ? null : c.Status(station.Energy.StoredEnergyPct);
        }

        private string Status(float energy)
        {
            string line = CompCrabCarrier.CarrierOf(Sphere) != null ? "TM_ChargingSphereCarried".Translate()
                : energy < Props.wakeEnergy ? "TM_ChargingSphereLow".Translate(Props.wakeEnergy.ToStringPercent())
                : "TM_ChargingSphereWaiting".Translate(threshold.ToStringPercent());
            return line + "\n" + CostLine();
        }

        private string CostLine() => "TM_ChargingSphereCost".Translate(Multiplier.ToString("0.#"));
    }

    // Slider on the sphere, awake or dormant: golems below this are charged
    public class Gizmo_ChargeThreshold : Gizmo
    {
        private readonly CompChargingSphere comp;

        public Gizmo_ChargeThreshold(CompChargingSphere comp)
        {
            this.comp = comp;
            Order = -99f;
        }

        public override float GetWidth(float maxWidth) => 200f;

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect outer = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawWindowBackground(outer);
            Rect inner = outer.ContractedBy(6f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 34f), "TM_ChargeThreshold".Translate(comp.threshold.ToStringPercent()));
            Text.Font = GameFont.Small;
            comp.threshold = Mathf.Clamp(Widgets.HorizontalSlider(new Rect(inner.x, inner.y + 38f, inner.width, 22f), comp.threshold,
                CompChargingSphere.MinThreshold, CompChargingSphere.MaxThreshold, true, null, null, null, 0.01f),
                CompChargingSphere.MinThreshold, CompChargingSphere.MaxThreshold);
            TooltipHandler.TipRegion(outer, "TM_ChargeThresholdDesc".Translate());
            return new GizmoResult(GizmoState.Clear);
        }
    }

    // Undrafted charging sphere: charge the emptiest golem, else go to sleep if it woke up on its own or runs low
    public class JobGiver_ChargingSphere : ThinkNode_JobGiver
    {
        private const int WaitTicks = 5;   // the energy arrives within two ticks of waking

        protected override Job TryGiveJob(Pawn pawn)
        {
            CompChargingSphere sphere = CompChargingSphere.Of(pawn);
            if (sphere == null || !sphere.Roams) return null;
            try
            {
                CompGolem comp = pawn.TryGetComp<CompGolem>();
                if (comp == null) return null;
                // Too early to choose: with the old energy value it would give up the trip it woke up for
                if (comp.WaitsForEnergy) return JobMaker.MakeJob(JobDefOf.Wait, WaitTicks);
                Job charge = sphere.ChargeJobNow();
                if (charge != null)
                {
                    comp.despawnNow = false;
                    return charge;
                }
                return sphere.ShouldRestNow(comp) && !comp.despawnNow ? sphere.RestJob(comp) : null;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("charging-sphere-ai", "Charging sphere AI failed; it stays with its golemancer instead.", e);
                return null;
            }
        }
    }

    // Stay within range of the golem, even while it walks, and charge it one step per second
    public class JobDriver_ChargeGolem : JobDriver
    {
        private const int GiveUpTicks = 1500;   // could not get close for this long

        private int sinceStep;
        private int outOfRange;

        private Pawn Golem => job.targetA.Thing as Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            CompChargingSphere sphere = CompChargingSphere.Of(pawn);
            this.FailOn(() => sphere == null || !sphere.Roams || !sphere.CanTake(Golem, out _));
            Toil charge = ToilMaker.MakeToil("TM_ChargeGolem");
            charge.tickAction = () =>
            {
                Pawn golem = Golem;
                if (!pawn.Position.InHorDistOf(golem.Position, sphere.Props.range) || !GenSight.LineOfSight(pawn.Position, golem.Position, pawn.Map))
                {
                    sinceStep = 0;
                    if (++outOfRange > GiveUpTicks)
                    {
                        sphere.Notify_TripFailed();
                        EndJobWith(JobCondition.Incompletable);
                    }
                    else if (!pawn.pather.Moving) pawn.pather.StartPath(golem, PathEndMode.Touch);
                    return;
                }
                outOfRange = 0;
                if (pawn.pather.Moving) pawn.pather.StopDead();
                pawn.rotationTracker.FaceTarget(golem);
                if (++sinceStep < sphere.Props.stepTicks) return;
                sinceStep = 0;
                if (!sphere.TryStep(golem)) EndJobWith(JobCondition.Succeeded);
            };
            charge.defaultCompleteMode = ToilCompleteMode.Never;
            yield return charge;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sinceStep, "chargeSinceStep", 0);
        }
    }
}
