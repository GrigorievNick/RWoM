using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public sealed class Window_FleshCorpseFilter : Window
    {
        private readonly Pawn targetUndead;
        private readonly Pawn owner;
        private readonly bool ownerMode;
        private readonly ThingFilter workingFilter;
        private readonly ThingFilter parentFilter;
        private readonly List<ThingDef> hiddenDefs;
        private readonly List<SpecialThingFilterDef> hiddenFilters;
        private readonly ThingFilterUI.UIState uiState = new ThingFilterUI.UIState();

        public override Vector2 InitialSize => new Vector2(520f, 640f);

        private Window_FleshCorpseFilter(Pawn targetUndead, Pawn owner, bool ownerMode, ThingFilter initialFilter)
        {
            this.targetUndead = targetUndead;
            this.owner = owner;
            this.ownerMode = ownerMode;
            this.parentFilter = FleshCorpseFilter.BuildParentFilter();
            this.hiddenDefs = new List<ThingDef>(FleshCorpseFilter.HiddenCorpseDefs());
            this.hiddenFilters = new List<SpecialThingFilterDef>(FleshCorpseFilter.HiddenSpecialFilters());
            this.workingFilter = initialFilter != null
                ? FleshCorpseFilter.Clone(initialFilter)
                : FleshCorpseFilter.Clone(parentFilter);

            doCloseX = true;
            doCloseButton = false;
            closeOnCancel = true;
            closeOnAccept = false;
            draggable = true;
            absorbInputAroundWindow = false;
        }

        public static void OpenForUndead(Pawn undead)
        {
            if (!FleshActions.CanControl(undead)) return;
            var data = FleshRepository.TryGet(undead);
            if (data == null) return;
            var owner = FleshRepository.Owner(undead);
            Find.WindowStack?.Add(new Window_FleshCorpseFilter(undead, owner, false, data.DevourCorpseFilter));
        }

        public static void OpenForOwner(Pawn owner)
        {
            if (owner == null || owner.Dead || owner.Faction?.IsPlayer != true) return;
            Pawn template = FleshActions.FirstOwnedUndeadWithCorpseFilter(owner);
            ThingFilter initial = template != null ? FleshRepository.TryGet(template)?.DevourCorpseFilter : null;
            Find.WindowStack?.Add(new Window_FleshCorpseFilter(template, owner, true, initial));
        }

        public override void DoWindowContents(Rect inRect)
        {
            Pawn subject = ownerMode ? owner : targetUndead;
            if (subject == null || subject.Dead || subject.Destroyed || subject.Faction?.IsPlayer != true)
            {
                Close(false);
                return;
            }
            if (!ownerMode && !FleshActions.CanControl(targetUndead))
            {
                Close(false);
                return;
            }

            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width - 32f, 34f),
                "TM_Flesh_CorpseFilterTitle".Translate(subject.LabelShortCap));
            Text.Font = GameFont.Tiny;
            y += 34f;
            GUI.color = new Color(0.8f, 0.84f, 0.88f);
            string desc = "TM_Flesh_CorpseFilterDesc".Translate();
            float descH = Text.CalcHeight(desc, inRect.width);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, descH + 2f), desc);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            y += descH + 8f;

            float footerH = 42f;
            Rect filterRect = new Rect(inRect.x, y, inRect.width, Mathf.Max(180f, inRect.yMax - y - footerH));
            ThingFilterUI.DoThingFilterConfigWindow(
                filterRect,
                uiState,
                workingFilter,
                parentFilter,
                openMask: 1,
                forceHiddenDefs: hiddenDefs,
                forceHiddenFilters: hiddenFilters,
                forceHideHitPointsConfig: true,
                forceHideQualityConfig: true);

            float by = inRect.yMax - 32f;
            float gap = 8f;
            float bx = inRect.x;
            bool canApplyAll = owner != null && !owner.Dead && owner.Faction?.IsPlayer == true;

            if (!ownerMode)
            {
                float saveW = 110f;
                if (Widgets.ButtonText(new Rect(bx, by, saveW, 30f), "TM_Flesh_CorpseFilterSave".Translate()))
                {
                    FleshActions.SetCorpseFilter(targetUndead, workingFilter);
                    Close();
                    return;
                }
                bx += saveW + gap;
            }

            float allW = ownerMode ? 190f : 160f;
            GUI.enabled = canApplyAll;
            if (Widgets.ButtonText(new Rect(bx, by, allW, 30f), "TM_Flesh_CorpseFilterApplyAll".Translate()))
            {
                int updated = FleshActions.ApplyCorpseFilterToAllOwned(owner, workingFilter);
                Messages.Message("TM_Flesh_CorpseFilterAppliedAll".Translate(updated), MessageTypeDefOf.NeutralEvent, false);
                if (ownerMode)
                {
                    Close();
                    return;
                }
            }
            GUI.enabled = true;
            bx += allW + gap;

            float resetW = Mathf.Min(190f, Mathf.Max(120f, inRect.xMax - bx));
            if (Widgets.ButtonText(new Rect(bx, by, resetW, 30f), "TM_Flesh_CorpseFilterReset".Translate()))
            {
                if (ownerMode)
                    FleshActions.ResetCorpseFilterForAllOwned(owner);
                else
                    FleshActions.ResetCorpseFilter(targetUndead);
                Messages.Message("TM_Flesh_CorpseFilterResetDone".Translate(), MessageTypeDefOf.NeutralEvent, false);
                Close();
            }
        }
    }
}
