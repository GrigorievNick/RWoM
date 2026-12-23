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
            ApplyRecipeMode(medieval);
        }

        public static void ResetSnapshotForTesting()
        {
            originalHeartCosts = null;
            originalSubCoreCosts = null;
            appliedMedievalMode = null;
        }

        public static void ApplyRecipeMode(bool medieval)
        {
            ThingDef heart = DefDatabase<ThingDef>.GetNamedSilentFail(HeartDefName);
            ThingDef subCore = DefDatabase<ThingDef>.GetNamedSilentFail(SubCoreDefName);
            if (heart == null && subCore == null) return;

            if (originalHeartCosts == null && heart != null)
                originalHeartCosts = CloneCosts(heart.costList);
            if (originalSubCoreCosts == null && subCore != null)
                originalSubCoreCosts = CloneCosts(subCore.costList);

            if (appliedMedievalMode == medieval) return;
            appliedMedievalMode = medieval;

            if (medieval)
            {
                ThingDef metal = DefDatabase<ThingDef>.GetNamedSilentFail("DankPyon_IronIngot") ?? ThingDefOf.Steel;
                ThingDef gold = ThingDefOf.Gold;
                ThingDef knowledgeWood = DefDatabase<ThingDef>.GetNamedSilentFail("TM_KnowledgeWood");
                ThingDef rawMagicyte = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
                ThingDef pureCrystal = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaCrystal_Pure");

                if (heart != null)
                    heart.costList = BuildMedievalList(
                        (metal, 260),
                        (gold, 150),
                        (knowledgeWood, 220),
                        (rawMagicyte, 140),
                        (pureCrystal, 20));

                if (subCore != null)
                    subCore.costList = BuildMedievalList(
                        (metal, 320),
                        (gold, 550),
                        (knowledgeWood, 300),
                        (rawMagicyte, 260),
                        (pureCrystal, 75));
            }
            else
            {
                if (heart != null && originalHeartCosts != null)
                    heart.costList = CloneCosts(originalHeartCosts);
                if (subCore != null && originalSubCoreCosts != null)
                    subCore.costList = CloneCosts(originalSubCoreCosts);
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
