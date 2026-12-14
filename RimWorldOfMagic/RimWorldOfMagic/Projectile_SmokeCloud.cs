using AbilityUser;
using RimWorld;
using Verse;
using System.Linq;
using System;
using System.Collections.Generic;

namespace TorannMagic
{
	public class Projectile_SmokeCloud : Projectile_AbilityBase
	{
		protected override void Impact(Thing hitThing, bool blockedByShield = false)
		{
            Map map = base.Map;
            IntVec3 impactPos = base.Position;
			base.Impact(hitThing);
            if (map == null || !impactPos.InBounds(map))
            {
                return;
            }
			ThingDef def = this.def;
            Pawn p = launcher as Pawn;
            float explosionRadius = this.def.projectile.explosionRadius;
            if (p != null)
            {
                CompAbilityUserMagic compMagic = p.GetCompAbilityUserMagic();
                int cantripVer = compMagic?.MagicData?.MagicPowerSkill_Cantrips
                    ?.FirstOrDefault((MagicPowerSkill x) => x != null && x.label == "TM_Cantrips_ver")?.level ?? 0;
                int smokeVer = TM_Calc.GetSkillVersatilityLevel(p, TorannMagicDefOf.TM_SmokeCloud);
                if (Math.Max(cantripVer, smokeVer) >= 2)
                {
                    explosionRadius += 2f;
                }
                int cantripPwr = compMagic?.MagicData?.MagicPowerSkill_Cantrips
                    ?.FirstOrDefault((MagicPowerSkill x) => x != null && x.label == "TM_Cantrips_pwr")?.level ?? 0;
                int smokePwr = TM_Calc.GetSkillPowerLevel(p, TorannMagicDefOf.TM_SmokeCloud);
                if (Math.Max(cantripPwr, smokePwr) >= 1)
                {
                    List<Pawn> blindedPawns = TM_Calc.FindAllPawnsAround(map, impactPos, explosionRadius);
                    if (blindedPawns != null && blindedPawns.Count > 0)
                    {
                        for (int i = 0; i < blindedPawns.Count; i++)
                        {
                            Pawn victim = blindedPawns[i];
                            if (victim == null || victim.Dead) continue;
                            if (victim.Faction != null && victim.Faction.HostileTo(p.Faction))
                            {
                                HealthUtility.AdjustSeverity(victim, HediffDef.Named("TM_Blind"), .6f);
                            }
                            else if (victim.Faction != p.Faction)
                            {
                                HealthUtility.AdjustSeverity(victim, HediffDef.Named("TM_Blind"), .6f);
                                if (victim.RaceProps?.Animal == true && victim.mindState?.mentalStateHandler != null)
                                {
                                    if (Rand.Chance(.5f))
                                    {
                                        victim.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Manhunter);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            GenExplosion.DoExplosion(impactPos, map, explosionRadius, this.def.projectile.damageDef, this.launcher, this.def.projectile.GetDamageAmount(1,null), 0, SoundDefOf.Artillery_ShellLoaded, def, this.equipmentDef, null, null, 1f, 1, GasType.BlindSmoke, null, 255, false, null, 0f, 1, 0f, false);

		}		
	}	
}


