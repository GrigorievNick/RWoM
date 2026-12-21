using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum SuperSoldierWeaponCategory { Auto, Disabled, Pistol, Rifle, Shotgun }

    // Content owns both live and preview calculations. Optional integrations may
    // override classification, but never grant a specialization or its Power rank.
    public static class SuperSoldierWeapons
    {
        private static readonly int pistolMax=new MightPowerSkill("TM_PistolSpec_pwr",string.Empty).levelMax;
        private static readonly int rifleMax=new MightPowerSkill("TM_RifleSpec_pwr",string.Empty).levelMax;
        private static readonly int shotgunMax=new MightPowerSkill("TM_ShotgunSpec_pwr",string.Empty).levelMax;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static SuperSoldierWeaponCategory CategoryOverride(ThingDef weapon) => SuperSoldierWeaponCategory.Auto;

        public static bool Matches(ThingDef weapon,string school)
        {
            if(weapon==null || weapon.equipmentType!=EquipmentType.Primary || !IsRangedWeapon(weapon) ||
               weapon.defName?.Contains("Spec_Base")==true || weapon.defName?.StartsWith("TM_TechnoWeapon_Base")==true ||
               (weapon.thingClass!=null && typeof(Thing_TechnoWeaponCopy).IsAssignableFrom(weapon.thingClass)) ||
               weapon.comps?.Any(c=>c?.compClass!=null && typeof(CompTechnoWeaponCopy).IsAssignableFrom(c.compClass))==true) return false;
            var category=CategoryOverride(weapon);
            if(category==SuperSoldierWeaponCategory.Disabled) return false;
            if(category==SuperSoldierWeaponCategory.Pistol) return school=="TM_PistolSpec";
            if(category==SuperSoldierWeaponCategory.Rifle) return school=="TM_RifleSpec";
            if(category==SuperSoldierWeaponCategory.Shotgun) return school=="TM_ShotgunSpec";
            string name=weapon.defName??"",lower=name.ToLowerInvariant();
            bool defPistol = lower.Contains("pistol") || name.Contains("SMG") || lower.Contains("revolver") || Listed(name,"TM_Category_Pistols");
            bool defRifle = ((lower.Contains("rifle") || name.Contains("LMG")) && !lower.Contains("sniper")) || Listed(name,"TM_Category_Rifles");
            bool defShotgun = lower.Contains("shotgun") || Listed(name,"TM_Category_Shotguns");
            if (defPistol || defRifle || defShotgun)
            {
                switch(school)
                {
                    case "TM_PistolSpec": return defPistol;
                    case "TM_RifleSpec": return defRifle;
                    case "TM_ShotgunSpec": return defShotgun;
                    default: return false;
                }
            }
            // Modded guns rarely follow vanilla defName conventions (e.g. VWE_Gun_AK47).
            // When defName / WeaponCategoryList did not classify the weapon, inspect its label.
            string label=(weapon.label??"").ToLowerInvariant();
            switch(school)
            {
                case "TM_PistolSpec": return label.Contains("pistol") || label.Contains("revolver") || label.Contains("smg") || label.Contains("submachine") ||
                    label.Contains("пистолет") || label.Contains("револьвер");
                case "TM_RifleSpec": return (label.Contains("rifle") || label.Contains("carbine") ||
                    label.Contains("lmg") || label.Contains("machine gun") || label.Contains("machinegun") ||
                    label.Contains("винтовк") || label.Contains("карабин") || label.Contains("пулемёт") || label.Contains("пулемет")) &&
                    !lower.Contains("sniper") && !label.Contains("sniper") && !label.Contains("снайпер") && !label.Contains("shotgun") &&
                    !label.Contains("пистолет");
                case "TM_ShotgunSpec": return label.Contains("shotgun") || label.Contains("scattergun") ||
                    label.Contains("дробовик");
                default:return false;
            }
        }
        internal static bool IsRangedWeapon(ThingDef weapon)
        {
            var verbs=weapon?.Verbs;
            // Preserve the native classification for normal definitions. Its scan
            // dereferences null entries, so sparse addon lists need a safe ranged
            // entry instead, just like the compatibility catalog.
            return verbs!=null && verbs.Any(verb=>verb?.verbClass!=null && !verb.IsMeleeAttack) &&
                (verbs.Any(verb=>verb==null) || weapon.IsRangedWeapon);
        }
        private static bool Listed(string weapon,string category) =>
            DefDatabase<WeaponCategoryList>.GetNamedSilentFail(category)?.weaponDefNames?.Any(name=>name==weapon || name=="*")==true;

        public static int MaxPowerRank(string school)
        {
            // The same constructor defines actual MightData Power skills. Unlike
            // ability tiers or saved per-pawn data it needs no pawn/Def initialization.
            // Cache those definitions once, not a new skill on every live stat read.
            return school switch {
                "TM_PistolSpec"=>pistolMax,
                "TM_RifleSpec"=>rifleMax,
                "TM_ShotgunSpec"=>shotgunMax,
                _=>0
            };
        }
        private static int Rank(string school,int rank) => Mathf.Clamp(rank,0,MaxPowerRank(school));

        public static float BurstCountFactor(string school, int rank) =>
            1f + (school == "TM_PistolSpec" ? .02f : school == "TM_RifleSpec" ? .03f : 0f) * Rank(school, rank);

        public static float BurstIntervalFactor(string school, int rank) =>
            1f - (school == "TM_PistolSpec" ? .03f : .02f) * Rank(school, rank);

        public static float StatFactor(string school,int rank,StatDef stat)
        {
            if(stat==null) return 1;
            rank=Rank(school,rank);
            bool pistol=school=="TM_PistolSpec",rifle=school=="TM_RifleSpec";
            if(stat==StatDefOf.RangedWeapon_DamageMultiplier) return 1+(pistol ? .03f:.02f)*rank;
            if(stat==StatDefOf.RangedWeapon_Cooldown) return 1-(pistol ? .025f:rifle ? .01f:.03f)*rank;
            if(stat==StatDefOf.AccuracyTouch) return 1+(!pistol&&!rifle ? .01f:0)*rank;
            if(stat==StatDefOf.AccuracyShort) return 1+(rifle ? .01f:.015f)*rank;
            if(stat==StatDefOf.AccuracyMedium) return 1+(rifle ? .01f:.005f)*rank;
            if(stat==StatDefOf.AccuracyLong) return 1+(rifle ? .01f:0)*rank;
            return 1;
        }
        public static VerbProperties Enhance(VerbProperties baseline,string school,int rank)
        {
            if(baseline==null) return null;
            var properties=baseline.MemberwiseClone();
            rank=Rank(school,rank);
            bool pistol=school=="TM_PistolSpec",rifle=school=="TM_RifleSpec";
            properties.range=baseline.range*(1+(rifle ? .02f:.01f)*rank);
            properties.warmupTime=baseline.warmupTime*(1-(pistol ? .025f:rifle ? .01f:.03f)*rank);
            properties.burstShotCount=Mathf.RoundToInt(baseline.burstShotCount*BurstCountFactor(school,rank));
            properties.ticksBetweenBurstShots=Mathf.RoundToInt(baseline.ticksBetweenBurstShots*BurstIntervalFactor(school,rank));
            return properties;
        }
    }
}
