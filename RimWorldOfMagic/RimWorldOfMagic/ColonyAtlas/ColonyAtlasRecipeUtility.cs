using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ModOptions;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    [StaticConstructorOnStartup]
    public static class ColonyAtlasRecipeUtility
    {
        public const string HeartDefName = "TM_ColonyHeart";
        public const string SubCoreDefName = "TM_ColonySubCore";

        private static List<ThingDefCountClass> originalHeartCosts;
        private static List<ThingDefCountClass> originalSubCoreCosts;
        private static bool? appliedMedievalMode;

        static ColonyAtlasRecipeUtility()
        {
            LongEventHandler.ExecuteWhenFinished(ApplyFromSettings);
        }

        public static void ApplyFromSettings()
        {
            bool medieval = Settings.Instance != null && Settings.Instance.medievalAtlasRecipes;
            bool aetherEnabled = AetherFlow.AetherFlowToggleUtility.IsEnabled;
            SyncCostsForMode(medieval, aetherEnabled);
        }

        public static void ResetSnapshotForTesting()
        {
            originalHeartCosts = null;
            originalSubCoreCosts = null;
            appliedMedievalMode = null;
        }

        public static void ApplyRecipeMode(bool medieval)
        {
            SyncCostsForMode(medieval, AetherFlow.AetherFlowToggleUtility.IsEnabled);
        }

        public static void SyncCostsForMode(bool medieval, bool aetherEnabled)
        {
            ThingDef heart = DefDatabase<ThingDef>.GetNamedSilentFail(HeartDefName);
            ThingDef subCore = DefDatabase<ThingDef>.GetNamedSilentFail(SubCoreDefName);
            if (heart == null && subCore == null) return;

            if (originalHeartCosts == null && heart != null)
                originalHeartCosts = CloneCosts(heart.costList);
            if (originalSubCoreCosts == null && subCore != null)
                originalSubCoreCosts = CloneCosts(subCore.costList);

            appliedMedievalMode = medieval;

            ThingDef pureCrystal = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaCrystal_Pure");
            ThingDef jade = DefDatabase<ThingDef>.GetNamedSilentFail("Jade");
            ThingDef gold = DefDatabase<ThingDef>.GetNamedSilentFail("Gold") ?? ThingDefOf.Gold;
            ThingDef steel = DefDatabase<ThingDef>.GetNamedSilentFail("Steel") ?? ThingDefOf.Steel;
            ThingDef plasteel = DefDatabase<ThingDef>.GetNamedSilentFail("Plasteel");
            ThingDef knowledgeWood = DefDatabase<ThingDef>.GetNamedSilentFail("TM_KnowledgeWood");
            ThingDef rawMagicyte = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            ThingDef compInd = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentIndustrial");
            ThingDef compSpacer = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentSpacer");
            bool useCrystals = aetherEnabled && pureCrystal != null;

            if (medieval)
            {
                ThingDef metal = DefDatabase<ThingDef>.GetNamedSilentFail("DankPyon_IronIngot") ?? steel;

                if (heart != null)
                {
                    if (useCrystals)
                        heart.costList = BuildMedievalList(
                            (metal, 260),
                            (gold, 150),
                            (knowledgeWood, 220),
                            (rawMagicyte, 140),
                            (pureCrystal, 20));
                    else
                        heart.costList = BuildMedievalList(
                            (metal, 260),
                            (gold, 230),
                            (jade, 100),
                            (knowledgeWood, 220),
                            (rawMagicyte, 140));
                }

                if (subCore != null)
                {
                    if (useCrystals)
                        subCore.costList = BuildMedievalList(
                            (metal, 320),
                            (gold, 550),
                            (knowledgeWood, 300),
                            (rawMagicyte, 260),
                            (pureCrystal, 75));
                    else
                        subCore.costList = BuildMedievalList(
                            (metal, 320),
                            (gold, 800),
                            (jade, 475),
                            (knowledgeWood, 300),
                            (rawMagicyte, 260));
                }
            }
            else
            {
                if (heart != null)
                {
                    heart.costList = useCrystals
                        ? BuildMedievalList(
                            (steel, 200),
                            (plasteel, 100),
                            (gold, 100),
                            (knowledgeWood, 150),
                            (rawMagicyte, 80),
                            (compInd, 6),
                            (pureCrystal, 10))
                        : BuildMedievalList(
                            (steel, 200),
                            (plasteel, 100),
                            (gold, 140),
                            (jade, 50),
                            (knowledgeWood, 150),
                            (rawMagicyte, 80),
                            (compInd, 6));
                }

                if (subCore != null)
                {
                    subCore.costList = useCrystals
                        ? BuildMedievalList(
                            (plasteel, 350),
                            (gold, 400),
                            (compSpacer, 15),
                            (knowledgeWood, 200),
                            (rawMagicyte, 150),
                            (pureCrystal, 40))
                        : BuildMedievalList(
                            (plasteel, 350),
                            (gold, 530),
                            (jade, 260),
                            (compSpacer, 15),
                            (knowledgeWood, 200),
                            (rawMagicyte, 150));
                }
            }
        }

        private static List<ThingDefCountClass> BuildMedievalList(params (ThingDef def, int count)[] items)
        {
            var list = new List<ThingDefCountClass>(items.Length);
            foreach (var (def, count) in items)
            {
                if (def != null && count > 0)
                    list.Add(new ThingDefCountClass(def, count));
            }
            return list;
        }

        private static List<ThingDefCountClass> CloneCosts(List<ThingDefCountClass> source)
        {
            if (source == null) return new List<ThingDefCountClass>();
            var copy = new List<ThingDefCountClass>(source.Count);
            foreach (var entry in source)
            {
                if (entry?.thingDef != null)
                    copy.Add(new ThingDefCountClass(entry.thingDef, entry.count));
            }
            return copy;
        }
    }
}
