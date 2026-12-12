using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic
{
    public class CompProperties_MagicyteGrowthPower : CompProperties_Power
    {
        public CompProperties_MagicyteGrowthPower()
        {
            compClass = typeof(CompMagicyteGrowthPower);
        }
    }

    /// <summary>
    /// Supplies virtual power to an Arcane Growth Vat directly from its CompRefuelable
    /// (RawMagicyte) so Building_GrowthVat runs natively in medieval / off-grid colonies
    /// without electricity or industrial components.
    /// </summary>
    public class CompMagicyteGrowthPower : CompPowerTrader
    {
        private CompRefuelable refuelable;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            DetachFromPowerNet();
            refuelable = parent.GetComp<CompRefuelable>();
            PowerOutput = 0f;
            SyncPowerState();
        }

        private void DetachFromPowerNet()
        {
            if (parent?.Map?.powerNetManager != null)
            {
                parent.Map.powerNetManager.Notify_ConnectorDespawned(this);
            }
            connectParent = null;
        }

        public override void CompTick()
        {
            SyncPowerState();
        }

        public override void ReceiveCompSignal(string signal)
        {
            if (signal == "FlickedOn" || signal == "FlickedOff" || signal == "Refueled" || signal == "RanOutOfFuel")
            {
                SyncPowerState();
            }
        }

        public void SyncPowerState()
        {
            if (parent == null || parent.Destroyed) return;
            if (connectParent != null || PowerNet != null)
            {
                DetachFromPowerNet();
            }
            refuelable ??= parent.GetComp<CompRefuelable>();
            bool shouldBeOn = FlickUtility.WantsToBeOn(parent) && refuelable != null && refuelable.HasFuel;
            PowerOutput = 0f;
            if (PowerOn != shouldBeOn)
            {
                PowerOn = shouldBeOn;
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            return Enumerable.Empty<Gizmo>();
        }

        public override string CompInspectStringExtra()
        {
            // CompRefuelable already displays the magicyte fuel status; suppress
            // vanilla's "Not connected to power" inspect line.
            return null;
        }
    }

    public class Building_ArcaneGrowthVat : Building_GrowthVat
    {
        private CompMagicyteGrowthPower magicytePower;
        private CompRefuelable magicyteFuel;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            magicytePower = GetComp<CompMagicyteGrowthPower>();
            magicyteFuel = GetComp<CompRefuelable>();
            magicytePower?.SyncPowerState();
        }

        protected override void Tick()
        {
            magicyteFuel ??= GetComp<CompRefuelable>();
            base.Tick();
            if (Working && magicyteFuel != null && magicyteFuel.HasFuel)
            {
                magicyteFuel.Notify_UsedThisTick();
            }
        }
    }

    /// <summary>
    /// Vanilla WorkGiver_HaulToGrowthVat only scans ThingDefOf.GrowthVat.
    /// This scanner extends the exact same embryo + nutrition hauling behavior to TM_ArcaneGrowthVat.
    /// </summary>
    public class WorkGiver_HaulToArcaneGrowthVat : WorkGiver_HaulToGrowthVat
    {
        internal static ThingDef cachedArcaneVatDef;
        internal static ThingDef ArcaneVatDef => cachedArcaneVatDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("TM_ArcaneGrowthVat");

        public override ThingRequest PotentialWorkThingRequest
        {
            get
            {
                var def = ArcaneVatDef;
                return def != null ? ThingRequest.ForDef(def) : ThingRequest.ForUndefined();
            }
        }
    }

    /// <summary>
    /// Vanilla HumanEmbryo.BestAvailableGrowthVat only queries AllBuildingsColonistOfDef(ThingDefOf.GrowthVat),
    /// so embryos could never auto-select or be implanted into an Arcane Growth Vat.
    /// </summary>
    [HarmonyPatch(typeof(HumanEmbryo), "BestAvailableGrowthVat")]
    internal static class Patch_HumanEmbryo_BestAvailableArcaneGrowthVat
    {
        private static void Postfix(HumanEmbryo __instance, ref Building_GrowthVat __result)
        {
            if (__result != null || __instance == null || !ModsConfig.BiotechActive) return;
            var map = __instance.MapHeld;
            if (map?.listerBuildings == null) return;
            var arcaneDef = WorkGiver_HaulToArcaneGrowthVat.ArcaneVatDef;
            if (arcaneDef == null) return;

            Building_GrowthVat best = null;
            int bestDist = int.MaxValue;
            foreach (var b in map.listerBuildings.AllBuildingsColonistOfDef(arcaneDef))
            {
                if (b is not Building_GrowthVat vat) continue;
                if (vat.Working || vat.selectedEmbryo != null || vat.SelectedPawn != null) continue;
                int dist = __instance.PositionHeld.DistanceToSquared(vat.Position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = vat;
                }
            }
            if (best != null) __result = best;
        }
    }
}
