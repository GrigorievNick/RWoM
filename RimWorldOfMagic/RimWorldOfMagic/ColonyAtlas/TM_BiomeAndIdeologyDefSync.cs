using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    [StaticConstructorOnStartup]
    public static class TM_BiomeAndIdeologyDefSync
    {
        private static readonly string[] MageNullifiedThoughts =
        {
            "TM_KilledMage_Abhorrent_Social",
            "TM_KilledMage_Abhorrent_Mood",
            "TM_KilledMage_Know_Abhorrent_Mood",
            "TM_MagicUse_Abhorrent_Social",
            "TM_MagicUse_Know_Abhorrent_Mood",
            "TM_MagesInColony_Abhorrent_Mood",
            "TM_MagesInColonySlave_Abhorrent_Mood",
            "TM_IsMage_Abhorrent_Social",
            "TM_MagesInColony_Disapprove_Mood",
            "TM_IsMage_Disapprove_Social",
            "TM_MagicUse_Venerated_Social"
        };

        static TM_BiomeAndIdeologyDefSync()
        {
            try
            {
                SyncVegetatedBiomesForTreeOfKnowledge();
                SyncCustomMageIdeologyNullifiers();
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] TM_BiomeAndIdeologyDefSync encountered an error: " + ex);
            }
        }

        public static int SyncVegetatedBiomesForTreeOfKnowledge(IEnumerable<BiomeDef> biomes = null, ThingDef treeDef = null)
        {
            ThingDef tree = treeDef ?? DefDatabase<ThingDef>.GetNamedSilentFail("TM_TreeOfKnowledge");
            if (tree == null) return 0;

            IEnumerable<BiomeDef> list = biomes ?? DefDatabase<BiomeDef>.AllDefsListForReading;
            int added = 0;
            foreach (BiomeDef biome in list)
            {
                if (biome == null || !biome.implemented || !biome.canBuildBase || biome.impassable || biome.inVacuum)
                {
                    continue;
                }
                if (biome.plantDensity < 0.25f || biome.wildPlants == null || biome.wildPlants.Count == 0)
                {
                    continue;
                }
                bool alreadyPresent = false;
                bool hasAnyTreeOrTallPlant = false;
                for (int i = 0; i < biome.wildPlants.Count; i++)
                {
                    BiomePlantRecord rec = biome.wildPlants[i];
                    if (rec?.plant == null) continue;
                    if (rec.plant == tree)
                    {
                        alreadyPresent = true;
                        break;
                    }
                    if (rec.plant.plant != null && (rec.plant.plant.IsTree || biome.plantDensity >= 0.4f))
                    {
                        hasAnyTreeOrTallPlant = true;
                    }
                }
                if (alreadyPresent || !hasAnyTreeOrTallPlant)
                {
                    continue;
                }
                float commonality = Mathf.Clamp(biome.plantDensity * 0.015f, 0.004f, 0.012f);
                biome.wildPlants.Add(new BiomePlantRecord
                {
                    plant = tree,
                    commonality = commonality
                });
                added++;
            }
            return added;
        }

        public static int SyncCustomMageIdeologyNullifiers()
        {
            if (!ModsConfig.IdeologyActive) return 0;
            var customClasses = DefDatabase<TM_CustomClassDef>.GetNamedSilentFail("TM_CustomClasses")?.customClasses
                ?? TM_ClassUtility.CustomClasses;
            if (customClasses == null || customClasses.Count == 0) return 0;

            List<TraitDef> extraMageTraits = new List<TraitDef>();
            for (int i = 0; i < customClasses.Count; i++)
            {
                var cc = customClasses[i];
                if (cc != null && cc.isMage && cc.classTrait != null && !extraMageTraits.Contains(cc.classTrait))
                {
                    extraMageTraits.Add(cc.classTrait);
                }
            }
            if (extraMageTraits.Count == 0) return 0;

            int updated = 0;
            for (int i = 0; i < MageNullifiedThoughts.Length; i++)
            {
                ThoughtDef thought = DefDatabase<ThoughtDef>.GetNamedSilentFail(MageNullifiedThoughts[i]);
                if (thought == null) continue;
                if (thought.nullifyingTraits == null)
                {
                    thought.nullifyingTraits = new List<TraitDef>();
                }
                for (int j = 0; j < extraMageTraits.Count; j++)
                {
                    if (!thought.nullifyingTraits.Contains(extraMageTraits[j]))
                    {
                        thought.nullifyingTraits.Add(extraMageTraits[j]);
                        updated++;
                    }
                }
            }
            return updated;
        }
    }
}
