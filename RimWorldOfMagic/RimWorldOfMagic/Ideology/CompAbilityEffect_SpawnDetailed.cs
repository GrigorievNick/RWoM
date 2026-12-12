using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;
using Verse.Sound;

namespace TorannMagic.Ideology
{
	public class CompAbilityEffect_SpawnDetailed : CompAbilityEffect
	{
		public new CompProperties_AbilitySpawnDetailed Props => (CompProperties_AbilitySpawnDetailed)props;

		public override bool HideTargetPawnTooltip => true;

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			Map map = this.parent?.pawn?.Map;
			if (Props.spawnThingDef != null && map != null)
            {
				AbilityUser.SpawnThings spawnables = new AbilityUser.SpawnThings();
				spawnables.def = Props.spawnThingDef;
				spawnables.spawnCount = Props.spawnCount;
				spawnables.temporary = Props.temporary;

				Building_TMElementalRift_Defenders thing = TM_Action.SingleSpawnLoop(this.parent.pawn, spawnables, target.Cell, map, Props.durationTicks, Props.temporary, false, this.parent.pawn.Faction, false, ThingDef.Named("BlocksMarble")) as Building_TMElementalRift_Defenders;
				if (thing != null)
				{
					thing.duration = Props.durationTicks;
				}
			}
		}

		public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
		{
			Map map = parent?.pawn?.Map;
			if (map == null || !target.Cell.InBounds(map))
			{
				return false;
			}
			if (ModsConfig.OdysseyActive && (map.Biome?.inVacuum == true || target.Cell.GetVacuum(map) >= 0.5f))
			{
				if (throwMessages)
				{
					Messages.Message("CannotUseReason".Translate("Vacuum".Translate()), target.ToTargetInfo(map), MessageTypeDefOf.RejectInput, historical: false);
				}
				return false;
			}
			if (target.Cell.Filled(map) || (target.Cell.GetFirstBuilding(map) != null && !Props.allowOnBuildings))
			{
				if (throwMessages)
				{
					Messages.Message("AbilityOccupiedCells".Translate(parent.def.LabelCap), target.ToTargetInfo(map), MessageTypeDefOf.RejectInput, historical: false);
				}
				return false;
			}
			if (Props.requiresLineOfSight && !GenSight.LineOfSight(this.parent.pawn.Position, target.Cell, map))
			{
				return false;
			}
			return true;
		}

	}
}
