#if RW17
using System;
using System.Collections.Generic;
using AbilityUser;
using Verse;

namespace TorannMagic.Compatibility
{
    // Explicitly audited local effect carriers. flyOverhead remains a flight policy;
    // it does not mean that a ritual, cloud or terrain effect originates in the sky.
    // Unlisted projectiles keep the framework's roof interception, including orbital
    // strikes, falling storms, aerial movement and physical grenades/charges.
    internal static class AbilityImpactRoofPolicy
    {
        private static readonly HashSet<Type> IndoorEffects = new HashSet<Type>
        {
            // Local fields, rituals and summons (all spell levels share these classes).
            typeof(Projectile_RaiseUndead), typeof(Projectile_FogOfTorment), typeof(Projectile_HealingCircle), typeof(Projectile_CorpseExplosion),
            typeof(Projectile_Teleport), typeof(Projectile_IgniteBlood), typeof(Projectile_Overwhelm), typeof(Projectile_Fireclaw),
             typeof(Projectile_AccelerateTime), typeof(Projectile_GraveBlade), typeof(Projectile_WaveOfFear),
            typeof(Projectile_ShadowStrike),
            typeof(Projectile_Attraction), typeof(Projectile_Repulsion), typeof(Projectile_PsychicShock),
            typeof(Projectile_Encase), typeof(Projectile_LightningCloud), typeof(Projectile_Sentinel), typeof(Projectile_ChainLightning),
            typeof(Projectile_DistortSpirit), typeof(Projectile_SummonSpiritAnimals), typeof(Projectile_PsionicBlast),
            typeof(Projectile_Explosion), typeof(Projectile_SummonPoppi),
            // Summoned minions spawn locally at the target cell; the mana is already
            // paid at cast time, so a roof interception that destroys the carrier
            // silently ate the payment and produced no minions (player report).
            typeof(Projectile_SummonMinion), typeof(Projectile_SummonExplosive), typeof(Projectile_SummonPylon),
            typeof(Projectile_SummonDemon), typeof(Projectile_SummonElemental), typeof(Projectile_SpiritPossession), typeof(Projectile_Possess),
            // Local utility effects and infrastructure magic.
            typeof(Projectile_Sunlight), typeof(Projectile_DryGround), typeof(Projectile_WetGround),
            typeof(Projectile_SmokeCloud), typeof(Projectile_Extinguish), typeof(Projectile_EMP),
            typeof(Projectile_FertileLands), typeof(Projectile_Sabotage),
            typeof(Projectile_Heater), typeof(Projectile_Cooler), typeof(Projectile_PowerNode), typeof(Projectile_ChargeBattery),
            typeof(Projectile_FireSuppressionFlask)
        };

        // Generic JecsLite classes also carry unrelated abilities, so these entries
        // require both an audited projectile def and a RWoM ability context.
        private static readonly HashSet<string> IndoorGenericDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Buff_AMP", "Buff_RayofHope", "Buff_Shadow", "Buff_Soothe",
            "Projectile_ConsumeCorpse", "Projectile_ConsumeCorpse_Mass", "Projectile_CureDisease", "Projectile_Regenerate",
            "Projectile_RegrowLimb", "Projectile_SootheAnimal", "Projectile_DeathMark", "TM_Projectile_Priest", "TM_Paladin_Heal",
            "TM_Paladin_Shield", "TM_Projectile_PsionicBarrier", "Projectile_FoldReality", "Projectile_Blink", "Projectile_BriarPatch",
            "Projectile_DirtDevil", "Projectile_EyeOfTheStorm", "Projectile_SpiritStorm", "Projectile_PsionicStorm", "Projectile_Summon",
            "Projectile_TM_SpawnThing", "Projectile_Warlock"
        };

        private static readonly HashSet<string> SkyOnlyCarrierDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Projectile_TargetMarker",
            "Projectile_Daybreak",
            "Projectile_Balefire",
            "Projectile_ThunderCall",
            "Projectile_Levinflight",
            "Projectile_SpiralDiveA",
            "Projectile_OrbitalEMP",
            "Projectile_LivingArtillery",
            "Projectile_Stardiver",
            "Projectile_WallDrop",
            "Projectile_WallDrop_I",
            "Projectile_WallDrop_II",
            "Projectile_WallDrop_III",
            "Projectile_SlowCooker"
        };

        private static readonly HashSet<Type> SkyOnlyProjectileTypes = new HashSet<Type>
        {
            typeof(Projectile_OrbitalStrike),
            typeof(Projectile_HolyWrath),
            typeof(Projectile_Firestorm),
            typeof(Projectile_ThunderStrike)
        };

        internal static bool IsSkyOnlyTypeOrDef(Type projectileType, string defName)
        {
            if (projectileType != null && SkyOnlyProjectileTypes.Contains(projectileType)) return true;
            return !string.IsNullOrEmpty(defName) && SkyOnlyCarrierDefs.Contains(defName);
        }

        internal static bool IsSkyOnlyCarrier(Projectile_AbilityBase projectile)
        {
            if (projectile == null) return false;
            return IsSkyOnlyTypeOrDef(projectile.GetType(), projectile.def?.defName);
        }

        private static bool HasLocalSpawnPayload(Projectile_AbilityBase projectile, TMAbilityDef ability)
            => (projectile?.localSpawnThings != null && projectile.localSpawnThings.Count > 0)
               || (ability?.MainVerb?.thingsToSpawn != null && ability.MainVerb.thingsToSpawn.Count > 0);

        private static bool IsKurePackageCarrier(Projectile_AbilityBase projectile)
        {
            if (!ModsConfig.IsActive("Kure.AROM")) return false;
            string projPkg = projectile?.def?.modContentPack?.PackageId;
            if (!string.IsNullOrEmpty(projPkg) && projPkg.Equals("kure.arom", StringComparison.OrdinalIgnoreCase))
                return true;
            string abPkg = projectile?.localAbilityDef?.modContentPack?.PackageId;
            return !string.IsNullOrEmpty(abPkg) && abPkg.Equals("kure.arom", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsIndoorEffect(Projectile_AbilityBase projectile)
        {
            if (projectile == null || IsSkyOnlyCarrier(projectile)) return false;
            if (IndoorEffects.Contains(projectile.GetType())) return true;
            if (!(projectile.localAbilityDef is TMAbilityDef ability) || projectile.def == null) return false;
            return IndoorGenericDefs.Contains(projectile.def.defName)
                || HasLocalSpawnPayload(projectile, ability)
                || IsKurePackageCarrier(projectile)
                // Contact herbal doses and self-targeted local effects (e.g. Kure Belt Pouch) share a generic carrier.
                || (projectile.def.defName == "Projectile_Default"
                    && (ability.defName == "TM_HerbalClarity" || ability.defName == "TM_HerbalBliss"
                        || ability.MainVerb?.AbilityTargetCategory == AbilityTargetCategory.TargetSelf));
        }
    }
}
#endif
