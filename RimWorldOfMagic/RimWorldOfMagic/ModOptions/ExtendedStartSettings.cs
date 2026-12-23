using System;
using RimWorld;
using Verse;

namespace TorannMagic.ModOptions
{
    // Load-time options for the Golemancer start; a change needs a restart.
    // Like RestrictClasses, defs are only taken out of the list, so saves that use them still load.
    [StaticConstructorOnStartup]
    public static class ExtendedStartSettings
    {
        static ExtendedStartSettings()
        {
            ExtendedSettings s = ExtendedSettings.Get;
            try
            {
                ScenarioDef scen = DefDatabase<ScenarioDef>.GetNamedSilentFail("TM_ExiledGolemancer");
                if (scen != null && !s.exiledGolemancerScenario)
                {
                    DefDatabase<ScenarioDef>.AllDefsListForReading.Remove(scen);
                    ScenarioLister.MarkDirty();
                }
            }
            catch (Exception e) { Log.Error("[RWoM] Could not hide the Exiled Golemancer scenario: " + e); }
            try
            {
                MemeDef meme = DefDatabase<MemeDef>.GetNamedSilentFail("TM_ArcaneAristocracy");
                if (meme != null && !s.arcaneAristocracyForAI)
                    meme.randomizationSelectionWeightFactor = 0f;
            }
            catch (Exception e) { Log.Error("[RWoM] Could not keep the Arcane Aristocracy meme out of random ideoligions: " + e); }
        }
    }
}
