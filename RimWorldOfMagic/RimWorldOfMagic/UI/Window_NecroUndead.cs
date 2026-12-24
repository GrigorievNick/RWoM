using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.FleshDevelopment;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    /// <summary>
    /// Compact per-necromancer management window for raised undead, paired with
    /// an optional toggle to hide raised undead from the top Colonist Bar.
    /// </summary>
    public sealed class Window_NecroUndead : Window
    {
        private readonly Pawn owner;
        private Vector2 scrollPos = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(820f, 480f);

        public Window_NecroUndead(Pawn owner)
        {
            this.owner = owner;
            doCloseButton = true;
            doCloseX = true;
            draggable = true;
            forcePause = false;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
        }

        public static List<Pawn> GetOwnedUndead(Pawn owner)
        {
            var result = new List<Pawn>();
            if (owner == null || owner.Dead || owner.Destroyed) return result;
            CompAbilityUserMagic comp = owner.GetCompAbilityUserMagic();
            if (comp?.supportedUndead != null)
            {
                for (int i = 0; i < comp.supportedUndead.Count; i++)
                {
                    if (comp.supportedUndead[i] is Pawn p && !p.Dead && !p.Destroyed && p.Faction == owner.Faction)
                    {
                        if (!result.Contains(p)) result.Add(p);
                    }
                }
            }
            return result;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (owner == null || owner.Dead || owner.Destroyed)
            {
                Close(false);
                return;
            }

            List<Pawn> undead = GetOwnedUndead(owner);
            CompAbilityUserMagic comp = owner.GetCompAbilityUserMagic();
            Need_Mana mana = comp?.Mana;

            // Header
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 310f, 34f),
                "TM_NecroUndeadWindowTitle".Translate(owner.LabelShort, undead.Count));
            Text.Font = GameFont.Small;

            // Hide from Colonist Bar quick toggle (keep clear of built-in top-right close X button)
            if (Settings.Instance != null)
            {
                Rect toggleRect = new Rect(inRect.xMax - 304f, inRect.y + 6f, 276f, 26f);
                bool hide = Settings.Instance.hideUndeadOnColonistBar;
                Widgets.CheckboxLabeled(toggleRect, "TM_HideUndeadOnColonistBar".Translate(), ref hide);
                if (hide != Settings.Instance.hideUndeadOnColonistBar)
                {
                    Settings.Instance.hideUndeadOnColonistBar = hide;
                    Find.ColonistBar?.MarkColonistsDirty();
                    Controller.Instance?.WriteSettings();
                }
            }

            float y = inRect.y + 38f;
            if (mana != null)
            {
                string summary = FleshPresentation.OwnerUndeadSummary(owner);
                if (!string.IsNullOrEmpty(summary))
                {
                    float sumH = Text.CalcHeight(summary, inRect.width - 8f);
                    GUI.color = new Color(0.85f, 0.88f, 0.92f);
                    Widgets.Label(new Rect(inRect.x + 2f, y, inRect.width - 4f, Mathf.Min(sumH + 4f, 44f)), summary);
                    GUI.color = Color.white;
                    y += Mathf.Min(sumH + 8f, 48f);
                }
            }

            // Bulk action row
            float bx = inRect.x;
            float btnW = 128f;
            float btnGap = 6f;
            if (Widgets.ButtonText(new Rect(bx, y, btnW, 26f), "TM_NecroUndead_DraftAll".Translate()))
            {
                SetAllDrafted(undead, true);
            }
            bx += btnW + btnGap;
            if (Widgets.ButtonText(new Rect(bx, y, btnW, 26f), "TM_NecroUndead_UndraftAll".Translate()))
            {
                SetAllDrafted(undead, false);
            }
            bx += btnW + btnGap;
            if (undead.Count > 0 && Widgets.ButtonText(new Rect(bx, y, btnW, 26f), "TM_NecroUndead_AutoDevourAll".Translate()))
            {
                bool target = !FleshActions.AnyOwnedAutoDevour(owner);
                FleshActions.SetAllAutoDevour(owner, target);
            }
            bx += btnW + btnGap;
            if (undead.Count > 0)
            {
                bool hasCustomFilter = FleshActions.AnyOwnedCustomCorpseFilter(owner);
                string filterLabel = (hasCustomFilter ? "TM_Flesh_CorpseFilterActive" : "TM_Flesh_CorpseFilter").Translate();
                Rect filterRect = new Rect(bx, y, 148f, 26f);
                TooltipHandler.TipRegion(filterRect, "TM_Flesh_CorpseFilterDesc".Translate());
                if (Widgets.ButtonText(filterRect, filterLabel))
                {
                    Window_FleshCorpseFilter.OpenForOwner(owner);
                }
                bx += 148f + btnGap;
            }
            Pawn planSource = undead.Count > 0 ? FleshActions.FirstOwnedUndeadWithPlan(owner) : null;
            if (planSource != null)
            {
                var sourcePlan = FleshRepository.TryGet(planSource);
                int planSteps = sourcePlan?.AutoLevelPlan.Count ?? 0;
                Rect applyPlanRect = new Rect(bx, y, Mathf.Min(210f, Mathf.Max(140f, inRect.xMax - bx)), 26f);
                TooltipHandler.TipRegion(applyPlanRect, "TM_Flesh_PlanBulkDesc".Translate(planSource.LabelShortCap, planSteps));
                if (Widgets.ButtonText(applyPlanRect, "TM_Flesh_PlanApplyAll".Translate()))
                {
                    int updated = FleshActions.ApplyPlanToAllOwned(planSource);
                    Messages.Message("TM_Flesh_PlanAppliedAll".Translate(updated), MessageTypeDefOf.NeutralEvent, false);
                }
            }
            y += 34f;

            Widgets.DrawLineHorizontal(inRect.x, y, inRect.width);
            y += 6f;

            // Scrollable roster (leave space for built-in Close button)
            float footerH = 44f;
            Rect listOuter = new Rect(inRect.x, y, inRect.width, Mathf.Max(80f, inRect.yMax - y - footerH));
            if (undead.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(listOuter, "TM_NecroUndead_Empty".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                return;
            }

            const float rowH = 44f;
            Rect listInner = new Rect(0f, 0f, listOuter.width - 18f, undead.Count * (rowH + 4f));
            Widgets.BeginScrollView(listOuter, ref scrollPos, listInner);
            float ry = 0f;
            for (int i = 0; i < undead.Count; i++)
            {
                Pawn u = undead[i];
                Rect row = new Rect(0f, ry, listInner.width, rowH);
                Widgets.DrawBoxSolid(row, (i % 2 == 0) ? new Color(1f, 1f, 1f, 0.04f) : new Color(0f, 0f, 0f, 0.10f));
                if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);

                // Icon
                Rect iconRect = new Rect(row.x + 4f, row.y + 4f, 36f, 36f);
                Widgets.ThingIcon(iconRect, u);

                // Name & HP
                float hp = u.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
                string status = u.Downed
                    ? "TM_NecroUndead_Downed".Translate().ToString()
                    : (u.Drafted ? "TM_NecroUndead_Drafted".Translate().ToString() : (u.jobs?.curDriver != null ? u.GetJobReport() : string.Empty));
                string kindTag = u.RaceProps?.Animal == true ? "TM_NecroUndead_Animal".Translate().ToString() : "TM_NecroUndead_Humanoid".Translate().ToString();
                float weight = Need_Mana.GetSingleUndeadUpkeepWeight(u);
                string title = $"{u.LabelShortCap}  ({kindTag}, HP {hp:P0}, w:{weight:0.#})";
                Widgets.Label(new Rect(row.x + 46f, row.y + 3f, row.width - 420f, 20f), title);
                GUI.color = new Color(0.72f, 0.76f, 0.80f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(row.x + 46f, row.y + 23f, row.width - 420f, 18f), status);
                Text.Font = GameFont.Small;
                GUI.color = Color.white;

                // Action buttons on right
                float ax = row.xMax - 4f;

                ax -= 76f;
                if (Widgets.ButtonText(new Rect(ax, row.y + 8f, 74f, 28f), "TM_NecroUndead_Dismiss".Translate()))
                {
                    DismissSingle(u);
                    break;
                }

                if (u.drafter != null)
                {
                    ax -= 78f;
                    bool drafted = u.Drafted;
                    if (Widgets.ButtonText(new Rect(ax, row.y + 8f, 74f, 28f), drafted ? "TM_NecroUndead_Undraft".Translate() : "TM_NecroUndead_Draft".Translate()))
                    {
                        u.drafter.Drafted = !drafted;
                    }
                }

                if (FleshPresentation.Eligible(u))
                {
                    var progress = FleshRepository.TryGet(u);
                    if (progress != null)
                    {
                        ax -= 56f;
                        bool dev = progress.AutoDevour;
                        Widgets.CheckboxLabeled(new Rect(ax, row.y + 10f, 52f, 24f), "TM_NecroUndead_Eat".Translate(), ref dev);
                        if (dev != progress.AutoDevour) FleshActions.SetAutoDevour(u, dev);

                        ax -= 80f;
                        int pCount = progress.AutoLevelPlan.Count;
                        string planLabel = pCount > 0 ? "TM_Flesh_PlanRowButtonCount".Translate(pCount).ToString() : "TM_Flesh_PlanRowButton".Translate().ToString();
                        if (Widgets.ButtonText(new Rect(ax, row.y + 8f, 76f, 28f), planLabel))
                        {
                            FleshPresentation.Open(u, true);
                        }
                    }
                }

                ax -= 68f;
                if (Widgets.ButtonText(new Rect(ax, row.y + 8f, 64f, 28f), "TM_NecroUndead_Select".Translate()))
                {
                    if (u.Spawned && u.Map != null)
                        CameraJumper.TryJumpAndSelect(u);
                    else
                        Find.Selector?.Select(u, true, true);
                }

                ry += rowH + 4f;
            }
            Widgets.EndScrollView();
        }

        private void SetAllDrafted(List<Pawn> undead, bool drafted)
        {
            for (int i = 0; i < undead.Count; i++)
            {
                Pawn u = undead[i];
                if (u?.drafter != null && !u.Downed && u.Spawned)
                {
                    u.drafter.Drafted = drafted;
                }
            }
        }

        private void DismissSingle(Pawn u)
        {
            if (u == null || u.Dead || u.Destroyed) return;
            CompAbilityUserMagic comp = owner?.GetCompAbilityUserMagic();
            comp?.supportedUndead?.Remove(u);
            u.Kill(null, null);
            Find.ColonistBar?.MarkColonistsDirty();
        }
    }
}
