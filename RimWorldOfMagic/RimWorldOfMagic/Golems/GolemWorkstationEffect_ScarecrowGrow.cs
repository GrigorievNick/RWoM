using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

using Verse.Sound;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public class GolemWorkstationEffect_ScarecrowGrow : GolemWorkstationEffect
    {
        float growthPerEffectTick = .001f;

        public override void StartEffect(Building_TMGolemBase golem_building, TM_GolemUpgrade upgrade, float effectLevel = 1)
        {
            Map map = golem_building?.Map;
            if (map == null) return;
            IntVec3 center = golem_building.Position;
            int cellCount = GenRadial.NumCellsInRadius(6f);
            for (int i = 0; i < cellCount; i++)
            {
                IntVec3 cell = center + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map)) continue;
                Plant p = cell.GetPlant(map);
                if (p != null && p.Growth < 1f)
                {
                    p.Growth += (growthPerEffectTick * p.GrowthRate);
                }
            }
        }
    }
}
