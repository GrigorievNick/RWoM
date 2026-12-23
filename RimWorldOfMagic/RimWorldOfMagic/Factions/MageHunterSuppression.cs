using System.Linq;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Factions
{
    public sealed class Building_MageHunterSuppressor : Building
    {
        internal const string DefName = "TM_MageHunterSuppressorDevice";
        private const float Radius = 7f;
        private const int WarningTicks = 180;
        private const int CycleTicks = 600;
        private const int PulseTicks = 150;
        private const int Lifetime = 3600;
        private int deployedAt = -1;

        internal static bool PulseAt(int deployed, int now)
        {
            int elapsed = now - deployed;
            return deployed >= 0 && elapsed >= WarningTicks && elapsed < Lifetime
                && (elapsed - WarningTicks) % CycleTicks < PulseTicks;
        }

        internal static bool Covers(IntVec3 center, IntVec3 cell) => cell.InHorDistOf(center, Radius);

        internal bool Blocks(Pawn pawn, int now)
            => Spawned && Faction != null && pawn.Faction != null && Faction.HostileTo(pawn.Faction)
                && pawn.Map == Map && PulseAt(deployedAt, now) && Covers(Position, pawn.Position);

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (deployedAt < 0) deployedAt = Find.TickManager.TicksGame;
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned) return;
            int now = Find.TickManager.TicksGame;
            if (now - deployedAt >= Lifetime)
            {
                Destroy(DestroyMode.Vanish);
                return;
            }
            if (PulseAt(deployedAt, now) && !PulseAt(deployedAt, now - 1))
            {
                FleckMaker.ThrowLightningGlow(Position.ToVector3Shifted(), Map, 2f);
                if (AetherFlow.AetherFlowToggleUtility.IsEnabled)
                {
                    var flow = AetherFlow.MapComponent_AetherFlow.For(Map);
                    var solver = flow?.Solver;
                    if (solver != null)
                    {
                        foreach (IntVec3 c in GenRadial.RadialCellsAround(Position, Radius * 0.6f, true))
                        {
                            if (!solver.InBounds(c.x, c.z)) continue;
                            solver.AddImpurityImmediate(solver.CellToIndex(c.x, c.z), AetherFlow.TMAetherImpurityRegistry.SlotVoidHaze, 0.08f);
                        }
                    }
                }
            }
        }

        public override string GetInspectString()
        {
            var initial = base.GetInspectString();
            return (initial.NullOrEmpty() ? "" : initial + "\n")
                + (PulseAt(deployedAt, Find.TickManager.TicksGame) ? "TM_MageHunterPulseActive" : "TM_MageHunterPulseWaiting").Translate();
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            if (Spawned) GenDraw.DrawRadiusRing(Position, Radius);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref deployedAt, "mageHunterDeployedAt", -1);
        }
    }

    internal static class MageHunterSuppression
    {
        internal const string Operator = "TM_MageHunterSuppressor";
        internal const string Vanguard = "TM_MageHunterVanguard";

        internal static bool Deploy(Pawn pawn)
        {
            var map = pawn.Map;
            var spot = GenAdj.CellsAdjacent8Way(pawn).FirstOrFallback(cell =>
                cell.InBounds(map) && cell.Standable(map) && cell.GetThingList(map).Count == 0, IntVec3.Invalid);
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(Building_MageHunterSuppressor.DefName);
            if (!spot.IsValid || def == null) return false;
            var device = ThingMaker.MakeThing(def);
            device.SetFaction(pawn.Faction);
            GenSpawn.Spawn(device, spot, map);
            Messages.Message("TM_MageHunterSuppressorPlaced".Translate(), device, MessageTypeDefOf.ThreatBig, false);
            return true;
        }

        internal static bool IsBlockedByDevice(Pawn caster)
        {
            if (caster?.Spawned != true || caster.Map == null) return false;
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(Building_MageHunterSuppressor.DefName);
            if (def == null) return false;
            int now = Find.TickManager?.TicksGame ?? 0;
            foreach (var thing in caster.Map.listerThings.ThingsOfDef(def))
                if (thing is Building_MageHunterSuppressor device && device.Blocks(caster, now)) return true;
            return false;
        }

        internal static bool Blocks(Pawn caster, PawnAbility ability)
        {
            if (caster?.Spawned != true || ability?.Def is not TMAbilityDef spell
                || !(ability.AbilityUser is CompAbilityUserMagic || spell.manaCost > 0f || spell.bloodCost > 0f)) return false;
            return IsBlockedByDevice(caster);
        }

        internal static float EquipmentResistance(Pawn pawn)
        {
            if (pawn.Faction?.def?.defName != ReclaimedFactions.Hunters || pawn.apparel == null) return 0f;
            string[] armors;
            float resistance;
            switch (pawn.kindDef?.defName)
            {
                case Vanguard:
                    armors = new[] { "Apparel_PlateArmor", "AncientMail", "Apparel_TribalA" };
                    resistance = .35f;
                    break;
                case Operator:
                    armors = new[] { "Apparel_FlakVest", "Apparel_PlateArmor", "AncientMail", "Apparel_Jacket", "Apparel_TribalA" };
                    resistance = .25f;
                    break;
                case RaidStrategyWorker_MageHunterRaid.Tracker:
                    armors = new[] { "Apparel_Duster", "Apparel_Cape", "Apparel_Jacket", "Apparel_TribalA" };
                    resistance = .18f;
                    break;
                default:
                    return 0f;
            }
            return pawn.apparel.WornApparel.Any(item => item?.def != null && armors.Contains(item.def.defName)) ? resistance : 0f;
        }
    }

    [HarmonyPatch(typeof(PawnAbility), nameof(PawnAbility.CanCastPowerCheck))]
    internal static class MageHunterSuppressedGizmo
    {
        static void Postfix(PawnAbility __instance, ref bool __result, ref string reason)
        {
            if (!__result || !MageHunterSuppression.Blocks(__instance.Pawn, __instance)) return;
            __result = false;
            reason = "TM_MageHunterPulseBlocksMagic".Translate();
        }
    }
}
