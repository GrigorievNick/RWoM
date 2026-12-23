using RimWorld;
using TorannMagic.Compatibility;
using Verse;

namespace TorannMagic.ModOptions
{
    // Optional (off by default): mecha golem research at Medieval tech level with Smithing instead of Machining,
    // so a medieval world tech cap keeps it. Applied once at startup; changing the setting needs a restart.
    [StaticConstructorOnStartup]
    public static class MechaGolemResearchTier
    {
        static MechaGolemResearchTier()
        {
            LongEventHandler.ExecuteWhenFinished(Apply);
        }

        private static void Apply()
        {
            if (Settings.Instance == null || !Settings.Instance.mechaGolemMedievalResearch)
            {
                return;
            }
            ResearchProjectDef mecha = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TM_MechaGolemRD");
            ResearchProjectDef equipment = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TM_MechaGolemEquipmentRD");
            ResearchProjectDef machining = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Machining");
            ResearchProjectDef smithing = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Smithing");
            if (mecha == null || equipment == null || smithing == null)
            {
                // Runs once per startup, so this warns at most once
                TM_Log.Warning("Mecha golem research or Smithing not found; Medieval research option skipped.");
                return;
            }
            mecha.techLevel = TechLevel.Medieval;
            equipment.techLevel = TechLevel.Medieval;
            if (mecha.prerequisites != null)
            {
                if (machining != null)
                {
                    mecha.prerequisites.Remove(machining);
                }
                if (!mecha.prerequisites.Contains(smithing))
                {
                    mecha.prerequisites.Add(smithing);
                }
            }
        }
    }
}
