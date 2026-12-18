using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    // Keeps RWoM memes consistent with the precepts they depend on: officiant roles,
    // required rituals and the Martial Creed warrior opinion. Runs after vanilla
    // ideology generation / meme edits and on every game load, so ideologies from
    // older saves (or generated before a meme gained a ritual) become playable.
    public static class TM_IdeoMemeSync
    {
        private sealed class Rule
        {
            public string Meme;
            public string Role;
            public (string precept, string pattern)[] Rituals = Array.Empty<(string, string)>();
            public string OpinionIssue;
            public string DefaultOpinion;
        }

        private static readonly Rule[] Rules =
        {
            new Rule { Meme = "TM_Transcendent", Role = "TM_IdeoRole_VoidSeeker",
                Rituals = new[] { ("TM_BestowMightRitual", "TM_GiftingRitualMight") } },
            new Rule { Meme = "TM_WitchHunters", Role = "TM_IdeoRole_Witchfinder",
                Rituals = new[] { ("TM_SeverenceRitual", "TM_SeverenceRitual") } },
            new Rule { Meme = "TM_MartialCreed", Role = "TM_IdeoRole_Drillmaster",
                Rituals = new[] { ("TM_BestowMightRitual", "TM_GiftingRitualMight") },
                OpinionIssue = "TM_WarriorOpinion", DefaultOpinion = "TM_Warriors_Respected" },
        };

        public static void SyncAll()
        {
            if (!ModsConfig.IdeologyActive || Find.IdeoManager == null) return;
            foreach (Ideo ideo in Find.IdeoManager.IdeosListForReading)
                Sync(ideo);
        }

        public static void Sync(Ideo ideo)
        {
            if (ideo?.memes == null || !ModsConfig.IdeologyActive) return;
            foreach (Rule rule in Rules)
            {
                MemeDef meme = DefDatabase<MemeDef>.GetNamedSilentFail(rule.Meme);
                if (meme == null || !ideo.memes.Contains(meme)) continue;
                try
                {
                    EnsurePrecept(ideo, rule.Role, null);
                    foreach (var (precept, pattern) in rule.Rituals)
                        EnsurePrecept(ideo, precept, pattern);
                    if (rule.OpinionIssue != null)
                    {
                        IssueDef issue = DefDatabase<IssueDef>.GetNamedSilentFail(rule.OpinionIssue);
                        if (issue != null && !ideo.PreceptsListForReading.Any(p => p?.def?.issue == issue))
                            EnsurePrecept(ideo, rule.DefaultOpinion, null);
                    }
                }
                catch (Exception ex)
                {
                    Log.WarningOnce("[TM] Failed to sync ideology precepts for meme " + rule.Meme + ": " + ex.Message, 0x51A2 ^ rule.Meme.GetHashCode());
                }
            }
        }

        private static void EnsurePrecept(Ideo ideo, string preceptDefName, string patternDefName)
        {
            PreceptDef def = DefDatabase<PreceptDef>.GetNamedSilentFail(preceptDefName ?? string.Empty);
            if (def == null || ideo.PreceptsListForReading.Any(p => p?.def == def)) return;
            RitualPatternDef pattern = patternDefName != null ? DefDatabase<RitualPatternDef>.GetNamedSilentFail(patternDefName) : null;
            if (patternDefName != null && pattern == null) return;
            if (pattern != null) ideo.AddPrecept(PreceptMaker.MakePrecept(def), init: true, fillWith: pattern);
            else ideo.AddPrecept(PreceptMaker.MakePrecept(def), init: true);
        }
    }

    [HarmonyPatch]
    internal static class TM_IdeoMemeSync_GenerationPatch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive && TargetMethods().Any();

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var randomize = AccessTools.Method(typeof(IdeoFoundation), nameof(IdeoFoundation.RandomizePrecepts));
            if (randomize != null) yield return randomize;
            var ensure = AccessTools.Method(typeof(IdeoFoundation), nameof(IdeoFoundation.EnsurePreceptsCompatibleWithMemes));
            if (ensure != null) yield return ensure;
        }

        private static void Postfix(IdeoFoundation __instance)
        {
            try { TM_IdeoMemeSync.Sync(__instance?.ideo); }
            catch (Exception ex) { Log.WarningOnce("[TM] Ideology meme sync after generation failed: " + ex.Message, 0x51A3); }
        }
    }
}
