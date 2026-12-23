using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public static class DemonWeaknessUtility
    {
        public const float WeaknessDamageMultiplier = 1.35f;
        public const float FlameQuenchPerDamage = 0.03f;

        private static readonly HashSet<string> WeaknessDamageDefNames = new HashSet<string>
        {
            "TM_Holy",
            "TM_BurningLight",
            "RayofHope",
            "TM_BlazingPower",
            "Frostbite",
            "FrostRay",
            "Snowball",
            "Iceshard",
            "TM_HailDD",
            "TM_Blizzard_Small",
            "TM_Blizzard_Large",
            "TM_Enchanted_Ice",
            "TM_FreezingWindsDD"
        };

        public static bool IsDemonDef(ThingDef def)
            => def != null && (def.defName == "TM_DemonR" || def.defName == "TM_LesserDemonR");

        public static bool IsDemonWeaknessDamage(DamageDef def)
        {
            if (def == null) return false;
            if (WeaknessDamageDefNames.Contains(def.defName)) return true;
            return def.armorCategory != null && def.armorCategory.defName == "Light";
        }

        public static void ApplyDemonDamageVulnerability(Thing target, ref DamageInfo dinfo)
        {
            if (target == null || dinfo.Amount <= 0f || !IsDemonWeaknessDamage(dinfo.Def)) return;
            dinfo.SetAmount(dinfo.Amount * WeaknessDamageMultiplier);

            if (target is Pawn pawn && pawn.health?.hediffSet != null)
            {
                QuenchDemonFlame(pawn, dinfo.Amount * FlameQuenchPerDamage);
            }
        }

        public static bool QuenchDemonFlame(Pawn pawn, float severityReduction)
        {
            if (pawn?.health?.hediffSet == null || severityReduction <= 0f) return false;
            Hediff flame = pawn.health.hediffSet.hediffs?.Find(h => h != null && h.def?.defName == "TM_DemonHD");
            if (flame == null) return false;

            float newSeverity = flame.Severity - severityReduction;
            if (newSeverity <= 0.01f)
            {
                pawn.health.RemoveHediff(flame);
            }
            else
            {
                flame.Severity = newSeverity;
            }
            return true;
        }

        public static void WeakenDemonOnRiftCollapse(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return;
            Hediff flame = pawn.health?.hediffSet?.hediffs?.Find(h => h != null && h.def?.defName == "TM_DemonHD");
            if (flame != null)
            {
                pawn.health.RemoveHediff(flame);
            }
            if (pawn.Spawned && pawn.Map != null)
            {
                var stun = DamageDefOf.Stun;
                if (stun != null)
                {
                    pawn.TakeDamage(new DamageInfo(stun, 40f, 100f));
                }
                DamageDef holyDef = DefDatabase<DamageDef>.GetNamedSilentFail("TM_Holy");
                if (holyDef != null)
                {
                    pawn.TakeDamage(new DamageInfo(holyDef, 80f, 100f));
                }
                pawn.Map.weatherManager?.eventHandler?.AddEvent(
                    new TM_WeatherEvent_MeshFlash(pawn.Map, pawn.Position, TM_MatPool.redLightning));
            }
        }
    }
}
