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
	public class CompAbilityEffect_StartEvent : CompAbilityEffect
	{
		public new CompProperties_AbilityStartEvent Props => (CompProperties_AbilityStartEvent)props;

		public override bool HideTargetPawnTooltip => true;

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			Map map = target.Pawn?.Map ?? parent?.pawn?.Map;
			if (map == null) return;
			if (Props.incidentDef != null)
            {
				Building_TMMagicCircleBase.TryGenerateIncident(Props.incidentDef, map);
            }
			if (Props.gameConditionDef != null)
            {
				Building_TMMagicCircleBase.TryGenerateMapCondition(Props.gameConditionDef, map);
            }
		}

		public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
		{
			Pawn pawn = target.Pawn ?? parent?.pawn;
			Map map = pawn?.Map;
			if (pawn == null || map == null)
			{
				return false;
			}
			if (ModsConfig.OdysseyActive && (map.Biome?.inVacuum == true || pawn.Position.GetVacuum(map) >= 0.5f))
			{
				if (throwMessages)
				{
					Messages.Message("CannotUseReason".Translate("Vacuum".Translate()), pawn, MessageTypeDefOf.RejectInput, historical: false);
				}
				return false;
			}
			if (Props.incidentDef == null && Props.gameConditionDef == null)
            {
				Log.Error("No event found to start");
				return false;
            }
			return true;
		}
		
	}
}
