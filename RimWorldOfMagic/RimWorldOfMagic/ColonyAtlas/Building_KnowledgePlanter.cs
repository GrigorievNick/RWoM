using RimWorld;
using TorannMagic.AetherFlow;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    /// <summary>
    /// Insulated 2x2 arcane stone-and-magicyte planter basin allowing Trees of Knowledge
    /// (and Frost Trees of Knowledge) to be cultivated on Sea Ice, Ice Sheets, deserts,
    /// and orbital Odyssey gravships. Works with Raw Magicyte or Wood fuel even when
    /// Aether Flow is disabled; when Aether Flow is enabled and fueled, gently stabilizes
    /// local root Aether density so sheltered trees do not wither from neighboring drain.
    /// </summary>
    public sealed class Building_KnowledgePlanter : Building_PlantGrower
    {
        public const string DefName = "TM_KnowledgePlanter";
        private const float StabilizedDensityFloor = 0.65f;
        private const float AetherTopUpPerRareTick = 0.045f;

        private CompRefuelable refuelComp;
        private CompFlickable flickComp;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            refuelComp = GetComp<CompRefuelable>();
            flickComp = GetComp<CompFlickable>();
        }

        public bool IsThermalAndArcaneActive =>
            Spawned && (flickComp == null || flickComp.SwitchIsOn) && (refuelComp == null || refuelComp.HasFuel);

        protected override void Tick()
        {
            base.Tick();
            if (!this.IsHashIntervalTick(250))
                return;
            StabilizeLocalAether();
        }

        public override void TickRare()
        {
            base.TickRare();
            StabilizeLocalAether();
        }

        private void StabilizeLocalAether()
        {
            if (!IsThermalAndArcaneActive || Map == null)
                return;

            if (AetherFlowToggleUtility.IsEnabled)
            {
                var flow = MapComponent_AetherFlow.For(Map);
                var solver = flow?.Solver;
                if (solver != null && solver.InBounds(Position.x, Position.z))
                {
                    int idx = solver.CellToIndex(Position.x, Position.z);
                    float cur = solver.ReadDensity[idx];
                    if (cur < StabilizedDensityFloor)
                    {
                        solver.AddDensityImmediate(idx, UnityEngine.Mathf.Min(AetherTopUpPerRareTick, StabilizedDensityFloor - cur));
                    }
                }
            }
        }
    }
}
