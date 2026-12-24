using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems
{
    // Opens the Golem Grimoire of the golem in this row
    [StaticConstructorOnStartup]
    public class PawnColumnWorker_GolemGrimoire : PawnColumnWorker
    {
        private const float IconSize = 24f;
        // The same icon as on the golem's own button
        private static readonly Texture2D Icon = ContentFinder<Texture2D>.Get("Books/arcane", false) ?? ContentFinder<Texture2D>.Get("UI/golem_icon_new", true);

        public override int GetMinWidth(PawnTable table)
        {
            return Mathf.Max(base.GetMinWidth(table), (int)IconSize + 4);
        }

        public override int GetMaxWidth(PawnTable table)
        {
            return Mathf.Min(base.GetMaxWidth(table), GetMinWidth(table));
        }

        protected override string GetHeaderTip(PawnTable table)
        {
            return "TM_GolemGrimoire_Title".Translate();
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            if (!HasGrimoire(pawn)) return;
            var button = new Rect(rect.center.x - IconSize / 2f, rect.center.y - IconSize / 2f, IconSize, IconSize);
            TooltipHandler.TipRegion(button, "TM_GolemGrimoire_Title".Translate());
            if (Widgets.ButtonImage(button, Icon)) Open((TMPawnGolem)pawn);
        }

        public static bool HasGrimoire(Pawn pawn)
        {
            return pawn is TMPawnGolem golem && golem.Golem != null && golem.Faction != null && golem.Faction.IsPlayer;
        }

        // A golem at rest is inside its workstation
        private static void Open(TMPawnGolem golem)
        {
            if (golem.ParentHolder is Building_TMGolemBase workstation) Window_GolemGrimoire.OpenFor(workstation);
            else Window_GolemGrimoire.OpenFor(golem);
        }
    }
}
