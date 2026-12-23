using RimWorld;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    /// <summary>
    /// Hides the Colony Atlas main button during early game until the player researches
    /// TM_TreeOfKnowledge, unlocks any Atlas node, or obtains Notes / Knowledge Wood / a Heart.
    /// </summary>
    public sealed class MainButtonWorker_ColonyAtlas : MainButtonWorker_ToggleTab
    {
        private int lastCheckTick = -9999;
        private bool cachedVisible;

        public override bool Visible
        {
            get
            {
                if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
                    return false;

                int now = Find.TickManager?.TicksGame ?? 0;
                if (now != lastCheckTick && (now - lastCheckTick >= 60 || now < lastCheckTick))
                {
                    lastCheckTick = now;
                    cachedVisible = ComputeVisible();
                }

                return cachedVisible;
            }
        }

        private static bool ComputeVisible()
        {
            if (!(ModOptions.Settings.Instance?.enableColonyAtlas ?? true))
                return false;
            if (ModOptions.Settings.Instance?.alwaysShowColonyAtlasTab == true)
                return true;

            var treeRes = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TM_TreeOfKnowledge");
            if (treeRes != null && treeRes.IsFinished)
                return true;

            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas != null && atlas.UnlockedCount > 0)
                return true;

            var maps = Find.Maps;
            if (maps == null)
                return false;

            ThingDef notesDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_DevelopmentNotes");
            ThingDef woodDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_KnowledgeWood");
            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);

            for (int i = 0; i < maps.Count; i++)
            {
                Map m = maps[i];
                if (m?.listerThings == null || !m.IsPlayerHome)
                    continue;
                if (notesDef != null && m.listerThings.ThingsOfDef(notesDef).Count > 0)
                    return true;
                if (woodDef != null && m.listerThings.ThingsOfDef(woodDef).Count > 0)
                    return true;
                if (heartDef != null && m.listerThings.ThingsOfDef(heartDef).Count > 0)
                    return true;
            }

            return false;
        }
    }
}
