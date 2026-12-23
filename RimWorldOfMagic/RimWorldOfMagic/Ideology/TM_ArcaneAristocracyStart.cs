using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    // Optional helper for starting Exiled Golemancer with an Arcane Aristocracy ideoligion.
    // Disabled by default so we never silently overwrite an ideoligion the player chose or customized.
    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
    internal static class TM_ArcaneAristocracyStart
    {
        private const string ScenarioDefName = "TM_ExiledGolemancer";
        private static readonly string[] MemeNames = { "Structure_Ideological", "Transhumanist", "TM_ArcaneAristocracy" };

        // Explicitly opt-in only; wired to ExtendedSettings.arcaneAristocracyAutoPick (default false).
        internal static bool AutoPickEnabled = false;

        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix()
        {
            try
            {
                if (!AutoPickEnabled || !IsGolemancerScenario() || Find.IdeoManager == null || Find.IdeoManager.classicMode)
                {
                    return;
                }
                Faction player = Faction.OfPlayer;
                Ideo chosen = player?.ideos?.PrimaryIdeo;
                if (player == null || (chosen != null && chosen.memes.Contains(TM_ArcaneAristocracyDefOf.TM_ArcaneAristocracy)))
                {
                    return; // the player already picked an ideoligion with the meme
                }
                List<MemeDef> memes = MemeNames.Select(n => DefDatabase<MemeDef>.GetNamedSilentFail(n)).Where(m => m != null).ToList();
                if (memes.Count != MemeNames.Length)
                {
                    Compatibility.TM_Log.Warning("ArcaneAristocracy", "a meme is missing; the chosen ideoligion is kept.");
                    return;
                }
                Ideo ideo = Build(player.def, memes);
                Find.IdeoManager.Add(ideo);
                player.ideos.SetPrimary(ideo);
                foreach (Map map in Find.Maps)
                {
                    foreach (Pawn p in map.mapPawns.PawnsInFaction(player))
                    {
                        if (p.ideo != null && p.RaceProps.Humanlike && p.Ideo == chosen)
                        {
                            p.ideo.SetIdeo(ideo);
                        }
                    }
                }
                string memeLabels = memes.Select(m => m.LabelCap.Resolve()).ToCommaList(useAnd: true);
                Find.LetterStack.ReceiveLetter("TM_ArcaneAristocracyStart_Label".Translate(),
                    "TM_ArcaneAristocracyStart_Text".Translate(ideo.name, memeLabels), LetterDefOf.PositiveEvent);
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("start ideoligion", e);
            }
        }

        private static bool IsGolemancerScenario()
        {
            ScenarioDef def = DefDatabase<ScenarioDef>.GetNamedSilentFail(ScenarioDefName);
            Scenario current = Find.Scenario;
            // the game plays a copy of the def's scenario, so compare by name
            return def?.scenario != null && current != null && current.name == def.scenario.name;
        }

        private static Ideo Build(FactionDef faction, List<MemeDef> memes)
        {
            IdeoGenerationParms parms = new IdeoGenerationParms(faction, forcedMemes: memes);
            // the generator may add more memes; retry a few times for exactly ours
            Ideo ideo = null;
            for (int i = 0; i < 40; i++)
            {
                ideo = IdeoGenerator.GenerateIdeo(parms);
                if (HasExactly(ideo, memes))
                {
                    return ideo;
                }
            }
            ideo.memes.Clear();
            ideo.memes.AddRange(memes);
            ideo.SortMemesInDisplayOrder();
            ideo.foundation.RandomizePrecepts(true, parms);
            ideo.foundation.GenerateTextSymbols();
            return ideo;
        }

        private static bool HasExactly(Ideo ideo, List<MemeDef> memes) => ideo.memes.Count == memes.Count && memes.All(ideo.memes.Contains);
    }
}
