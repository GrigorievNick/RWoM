using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic
{
    public partial class Window_TMGrimoire
    {
        private bool showCastHistoryTab;
        private bool castHistoryAllColony;
        private int castHistoryModeFilter; // 0 = All, 1 = Auto, 2 = Manual

        public bool ShowCastHistoryTab
        {
            get => showCastHistoryTab;
            set
            {
                if (value != showCastHistoryTab)
                {
                    showCastHistoryTab = value;
                    scrollPos = Vector2.zero;
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public bool CastHistoryAllColony
        {
            get => castHistoryAllColony;
            set
            {
                if (value != castHistoryAllColony)
                {
                    castHistoryAllColony = value;
                    scrollPos = Vector2.zero;
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public int CastHistoryModeFilter
        {
            get => castHistoryModeFilter;
            set
            {
                int next = Mathf.Clamp(value, 0, 2);
                if (next != castHistoryModeFilter)
                {
                    castHistoryModeFilter = next;
                    scrollPos = Vector2.zero;
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public int CountPawnCastHistoryEntries()
        {
            var all = TMCastHistory.Entries;
            if (all == null || all.Count == 0 || pawn == null) return 0;
            int pawnId = pawn.thingIDNumber;
            int hostId = possessionHost?.thingIDNumber ?? -1;
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e != null && e.MatchesPawn(pawnId, hostId))
                    count++;
            }
            return count;
        }

        public List<TMCastLogEntry> GetFilteredCastHistoryEntries()
        {
            var result = new List<TMCastLogEntry>();
            var all = TMCastHistory.Entries;
            if (all == null || all.Count == 0) return result;

            int pawnId = pawn?.thingIDNumber ?? -1;
            int hostId = possessionHost?.thingIDNumber ?? -1;
            string q = string.IsNullOrWhiteSpace(spellSearchQuery) ? string.Empty : spellSearchQuery.Trim();
            string selfWord = UxTr("TM_CastHistory_TargetSelf", "Self");

            for (int i = all.Count - 1; i >= 0; i--)
            {
                TMCastLogEntry e = all[i];
                if (e == null) continue;

                if (!castHistoryAllColony && !e.MatchesPawn(pawnId, hostId))
                    continue;

                if (castHistoryModeFilter == 1 && !e.isAutocast)
                    continue;
                if (castHistoryModeFilter == 2 && e.isAutocast)
                    continue;

                if (q.Length > 0 && !MatchesCastEntrySearch(e, q, selfWord))
                    continue;

                result.Add(e);
            }
            return result;
        }

        private static bool MatchesCastEntrySearch(TMCastLogEntry e, string q, string selfWord)
        {
            TMAbilityDef def = !string.IsNullOrEmpty(e.abilityDefName)
                ? DefDatabase<TMAbilityDef>.GetNamedSilentFail(e.abilityDefName)
                : null;
            string liveAbilityLabel = def != null && !string.IsNullOrEmpty(def.label) ? def.LabelCap.ToString() : e.abilityLabel;

            if (!string.IsNullOrEmpty(liveAbilityLabel) && liveAbilityLabel.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(e.abilityLabel) && e.abilityLabel.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(e.abilityDefName) && e.abilityDefName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(e.casterLabel) && e.casterLabel.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(e.hostLabel) && e.hostLabel.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(e.targetLabel) && e.targetLabel.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            if (e.targetIsSelf && !string.IsNullOrEmpty(selfWord) && selfWord.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                return true;
            return false;
        }

        private float MeasureCastHistoryHeight(float width)
        {
            bool twoRowControls = width < 520f;
            float filterBarH = twoRowControls ? 68f : 38f;
            int count = GetFilteredCastHistoryEntries().Count;
            float bodyH = count == 0 ? 76f : count * 60f;
            return 32f + filterBarH + 8f + bodyH + 16f;
        }

        private float DrawCastHistorySection(Rect view, float y)
        {
            var filtered = GetFilteredCastHistoryEntries();
            int totalColony = TMCastHistory.Entries?.Count ?? 0;
            int totalPawn = CountPawnCastHistoryEntries();

            Text.Font = GameFont.Medium;
            Label(new Rect(0f, y, view.width - 120f, 26f),
                UxTr("TM_Grimoire_CastHistoryTitle", "Cast History"),
                TextAnchor.MiddleLeft, Utils.TMIsekaiUI.HeaderGold);
            Text.Font = GameFont.Tiny;
            Label(new Rect(view.width - 120f, y + 4f, 120f, 20f),
                $"{filtered.Count} / {(castHistoryAllColony ? totalColony : totalPawn)}",
                TextAnchor.MiddleRight, TextGray);
            Text.Font = GameFont.Small;
            y += 32f;

            bool twoRows = view.width < 520f;
            float barH = twoRows ? 68f : 38f;
            Rect filterCard = new Rect(0f, y, view.width, barH);
            Utils.TMIsekaiUI.Panel(filterCard);
            DrawCastHistoryFilterControls(filterCard.ContractedBy(5f), twoRows, totalPawn, totalColony);
            y += barH + 8f;

            if (filtered.Count == 0)
            {
                Rect emptyCard = new Rect(0f, y, view.width, 68f);
                Utils.TMIsekaiUI.Panel(emptyCard);
                string emptyMsg = totalColony == 0
                    ? UxTr("TM_CastHistory_EmptyNoneYet", "No abilities have been cast yet. Cast spells and skills will be recorded here with their caster and target.")
                    : UxTr("TM_CastHistory_EmptyFiltered", "No recorded casts match the current filter.");
                Text.Font = GameFont.Small;
                Label(emptyCard.ContractedBy(10f), emptyMsg, TextAnchor.MiddleCenter, TextGray);
                return y + 76f;
            }

            int pawnId = pawn?.thingIDNumber ?? -1;
            int hostId = possessionHost?.thingIDNumber ?? -1;
            for (int i = 0; i < filtered.Count; i++)
            {
                Rect card = new Rect(0f, y, view.width, 54f);
                DrawCastHistoryCard(card, filtered[i], pawnId, hostId);
                y += 60f;
            }

            return y + 8f;
        }

        private void DrawCastHistoryFilterControls(Rect inner, bool twoRows, int totalPawn, int totalColony)
        {
            Color prevCol = GUI.color;
            Text.Font = GameFont.Tiny;

            string pawnScopeLbl = $"{UxTr("TM_CastHistory_ScopePawn", "This Pawn")} ({totalPawn})";
            string colScopeLbl = $"{UxTr("TM_CastHistory_ScopeColony", "All Colony")} ({totalColony})";
            string allLbl = UxTr("TM_CastHistory_ModeAll", "All");
            string autoLbl = UxTr("TM_CastHistory_ModeAuto", "Auto");
            string manLbl = UxTr("TM_CastHistory_ModeManual", "Manual");
            string clrLbl = UxTr("TM_CastHistory_Clear", "Clear");

            if (!twoRows)
            {
                float h = inner.height;
                float x = inner.x;
                float clearW = Mathf.Clamp(Text.CalcSize(clrLbl).x + 18f, 62f, 92f);
                float scopePawnW = Mathf.Clamp(Text.CalcSize(pawnScopeLbl).x + 16f, 102f, 152f);
                float scopeColW = Mathf.Clamp(Text.CalcSize(colScopeLbl).x + 16f, 102f, 152f);

                if (!castHistoryAllColony) GUI.color = new Color(0.56f, 0.90f, 1.00f);
                if (Widgets.ButtonText(new Rect(x, inner.y, scopePawnW, h), pawnScopeLbl))
                    CastHistoryAllColony = false;
                GUI.color = prevCol;
                x += scopePawnW + 4f;

                if (castHistoryAllColony) GUI.color = new Color(0.56f, 0.90f, 1.00f);
                if (Widgets.ButtonText(new Rect(x, inner.y, scopeColW, h), colScopeLbl))
                    CastHistoryAllColony = true;
                GUI.color = prevCol;
                x += scopeColW + 10f;

                float remModeW = Mathf.Max(120f, inner.xMax - clearW - 8f - x);
                float modeBtnW = Mathf.Min(72f, (remModeW - 8f) / 3f);

                if (castHistoryModeFilter == 0) GUI.color = new Color(0.98f, 0.84f, 0.38f);
                if (Widgets.ButtonText(new Rect(x, inner.y, modeBtnW, h), allLbl))
                    CastHistoryModeFilter = 0;
                GUI.color = prevCol;
                x += modeBtnW + 4f;

                if (castHistoryModeFilter == 1) GUI.color = new Color(0.45f, 0.92f, 0.95f);
                if (Widgets.ButtonText(new Rect(x, inner.y, modeBtnW, h), autoLbl))
                    CastHistoryModeFilter = 1;
                GUI.color = prevCol;
                x += modeBtnW + 4f;

                if (castHistoryModeFilter == 2) GUI.color = new Color(0.98f, 0.84f, 0.38f);
                if (Widgets.ButtonText(new Rect(x, inner.y, modeBtnW, h), manLbl))
                    CastHistoryModeFilter = 2;
                GUI.color = prevCol;

                if (totalColony > 0)
                {
                    GUI.color = new Color(0.98f, 0.65f, 0.56f);
                    if (Widgets.ButtonText(new Rect(inner.xMax - clearW, inner.y, clearW, h), clrLbl))
                    {
                        SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                        TMCastHistory.Clear();
                        viewHeightKey = long.MinValue;
                    }
                    GUI.color = prevCol;
                }
            }
            else
            {
                float rowH = 26f;
                float halfW = (inner.width - 6f) * 0.5f;
                if (!castHistoryAllColony) GUI.color = new Color(0.56f, 0.90f, 1.00f);
                if (Widgets.ButtonText(new Rect(inner.x, inner.y, halfW, rowH), pawnScopeLbl))
                    CastHistoryAllColony = false;
                GUI.color = prevCol;

                if (castHistoryAllColony) GUI.color = new Color(0.56f, 0.90f, 1.00f);
                if (Widgets.ButtonText(new Rect(inner.x + halfW + 6f, inner.y, halfW, rowH), colScopeLbl))
                    CastHistoryAllColony = true;
                GUI.color = prevCol;

                float r2Y = inner.y + rowH + 6f;
                float quarterW = (inner.width - 12f) / 4f;
                if (castHistoryModeFilter == 0) GUI.color = new Color(0.98f, 0.84f, 0.38f);
                if (Widgets.ButtonText(new Rect(inner.x, r2Y, quarterW, rowH), allLbl))
                    CastHistoryModeFilter = 0;
                GUI.color = prevCol;

                if (castHistoryModeFilter == 1) GUI.color = new Color(0.45f, 0.92f, 0.95f);
                if (Widgets.ButtonText(new Rect(inner.x + quarterW + 4f, r2Y, quarterW, rowH), autoLbl))
                    CastHistoryModeFilter = 1;
                GUI.color = prevCol;

                if (castHistoryModeFilter == 2) GUI.color = new Color(0.98f, 0.84f, 0.38f);
                if (Widgets.ButtonText(new Rect(inner.x + (quarterW + 4f) * 2f, r2Y, quarterW, rowH), manLbl))
                    CastHistoryModeFilter = 2;
                GUI.color = prevCol;

                if (totalColony > 0)
                {
                    GUI.color = new Color(0.98f, 0.65f, 0.56f);
                    if (Widgets.ButtonText(new Rect(inner.x + (quarterW + 4f) * 3f, r2Y, quarterW, rowH), clrLbl))
                    {
                        SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                        TMCastHistory.Clear();
                        viewHeightKey = long.MinValue;
                    }
                    GUI.color = prevCol;
                }
            }

            Text.Font = GameFont.Small;
            GUI.color = prevCol;
        }

        private void DrawCastHistoryCard(Rect card, TMCastLogEntry entry, int pawnId, int hostId)
        {
            Utils.TMIsekaiUI.Panel(card);
            bool byThis = entry.IsCastByPawn(pawnId, hostId);
            bool onThis = entry.IsCastOnPawn(pawnId, hostId);

            // Subtle left accent stripe: cyan/gold for outgoing cast, violet for incoming spell from another caster
            Color stripeCol = (!byThis && onThis)
                ? new Color(0.76f, 0.52f, 1.00f, 0.85f)
                : (entry.isAutocast ? new Color(0.38f, 0.86f, 0.92f, 0.75f) : new Color(0.96f, 0.80f, 0.38f, 0.75f));
            Widgets.DrawBoxSolid(new Rect(card.x + 1f, card.y + 2f, 3f, card.height - 4f), stripeCol);

            TMAbilityDef abDef = !string.IsNullOrEmpty(entry.abilityDefName)
                ? DefDatabase<TMAbilityDef>.GetNamedSilentFail(entry.abilityDefName)
                : null;
            Texture2D iconTex = ResolveCastHistoryIcon(abDef);

            Rect iconRect = new Rect(card.x + 10f, card.y + 9f, 36f, 36f);
            Widgets.DrawBoxSolid(iconRect, new Color(0.10f, 0.12f, 0.16f, 0.85f));
            if (iconTex != null)
            {
                Widgets.DrawTextureFitted(iconRect, iconTex, 0.92f);
            }
            if (abDef != null)
            {
                Widgets.DrawHighlightIfMouseover(iconRect);
                if (Widgets.ButtonInvisible(iconRect))
                {
                    TriggerSpellPreview(abDef);
                }
            }

            float contentX = iconRect.xMax + 10f;
            float rightEdge = card.xMax - 8f;

            // Top Row: Ability Name + [AUTO]/[MANUAL] badge + Resource Cost ... Time Ago + Preview ▶
            float topY = card.y + 5f;
            float previewW = abDef != null ? 24f : 0f;
            if (abDef != null)
            {
                Rect prevBtn = new Rect(rightEdge - 22f, topY, 22f, 20f);
                if (Widgets.ButtonText(prevBtn, "▶"))
                    TriggerSpellPreview(abDef);
            }

            string timeText = FormatRelativeCastAge(entry.tick);
            Text.Font = GameFont.Tiny;
            float timeW = Mathf.Min(120f, Text.CalcSize(timeText).x + 8f);
            Label(new Rect(rightEdge - previewW - timeW, topY + 1f, timeW, 18f), timeText, TextAnchor.MiddleRight, TextGray);

            string abTitle = abDef != null && !string.IsNullOrEmpty(abDef.label)
                ? abDef.LabelCap.ToString()
                : (!string.IsNullOrEmpty(entry.abilityLabel) ? entry.abilityLabel : entry.abilityDefName);
            string modeTag = entry.isAutocast
                ? UxTr("TM_CastHistory_BadgeAuto", "AUTO")
                : UxTr("TM_CastHistory_BadgeManual", "MANUAL");
            string costText = FormatCastResourceCost(entry);

            Text.Font = GameFont.Small;
            float maxTitleW = Mathf.Max(70f, (rightEdge - previewW - timeW - 14f) - contentX - 130f);
            float actualTitleW = Mathf.Min(maxTitleW, Text.CalcSize(abTitle).x + 6f);
            Label(new Rect(contentX, topY, actualTitleW, 21f), abTitle.Truncate(actualTitleW), TextAnchor.MiddleLeft, Utils.TMIsekaiUI.LabelGold);

            float badgeX = contentX + actualTitleW + 6f;
            Text.Font = GameFont.Tiny;
            float badgeW = Text.CalcSize(modeTag).x + 12f;
            Rect badgeRect = new Rect(badgeX, topY + 2f, badgeW, 17f);
            Color badgeBg = entry.isAutocast ? new Color(0.14f, 0.34f, 0.38f, 0.90f) : new Color(0.34f, 0.28f, 0.14f, 0.90f);
            Color badgeFg = entry.isAutocast ? new Color(0.55f, 0.95f, 1.00f) : new Color(1.00f, 0.86f, 0.48f);
            Widgets.DrawBoxSolid(badgeRect, badgeBg);
            Label(badgeRect, modeTag, TextAnchor.MiddleCenter, badgeFg);

            if (!string.IsNullOrEmpty(costText))
            {
                float costX = badgeRect.xMax + 8f;
                float availCostW = (rightEdge - previewW - timeW - 6f) - costX;
                if (availCostW > 28f)
                {
                    Label(new Rect(costX, topY + 1f, availCostW, 18f), costText.Truncate(availCostW), TextAnchor.MiddleLeft, new Color(0.70f, 0.84f, 0.96f));
                }
            }

            // Bottom Row: Caster → Target + Jump buttons
            float botY = card.y + 28f;
            Thing liveCaster = TMCastHistory.FindLiveThing(entry.hostThingId > 0 ? entry.hostThingId : entry.casterThingId, entry.mapId);
            Thing liveTarget = !entry.targetIsSelf && entry.targetThingId > 0
                ? TMCastHistory.FindLiveThing(entry.targetThingId, entry.mapId)
                : null;
            Map liveTargetMap = !entry.targetIsSelf ? TMCastHistory.FindLiveMap(entry.mapId) : null;
            bool canJumpCaster = liveCaster != null && liveCaster.Spawned && (!byThis || castHistoryAllColony);
            bool canJumpTarget = !entry.targetIsSelf && ((liveTarget != null && liveTarget.Spawned) || (liveTargetMap != null && entry.targetCell.IsValid && entry.targetCell.InBounds(liveTargetMap)));

            float jumpRight = rightEdge;
            if (canJumpTarget)
            {
                string jtLbl = "⌖ " + UxTr("TM_CastHistory_JumpTarget", "Target");
                float jw = Mathf.Clamp(Text.CalcSize(jtLbl).x + 12f, 54f, 84f);
                Rect jr = new Rect(jumpRight - jw, botY, jw, 20f);
                if (Widgets.ButtonText(jr, jtLbl))
                {
                    TMCastHistory.TryJumpToTarget(liveTarget, entry.mapId, entry.targetCell);
                }
                jumpRight = jr.x - 4f;
            }
            if (canJumpCaster)
            {
                string jcLbl = "⌖ " + UxTr("TM_CastHistory_JumpCaster", "Caster");
                float jw = Mathf.Clamp(Text.CalcSize(jcLbl).x + 12f, 54f, 84f);
                Rect jr = new Rect(jumpRight - jw, botY, jw, 20f);
                if (Widgets.ButtonText(jr, jcLbl))
                {
                    CameraJumper.TryJumpAndSelect(liveCaster);
                }
                jumpRight = jr.x - 4f;
            }

            string casterDisplay = !string.IsNullOrEmpty(entry.hostLabel)
                ? $"{entry.casterLabel} ({entry.hostLabel})"
                : entry.casterLabel;
            string targetDisplay = entry.targetIsSelf
                ? UxTr("TM_CastHistory_TargetSelf", "Self")
                : (!string.IsNullOrEmpty(entry.targetLabel) ? entry.targetLabel : UxTr("TM_CastHistory_TargetArea", "Area"));

            string whoLine = (!byThis && onThis && !castHistoryAllColony)
                ? $"⟵ {casterDisplay}  →  {targetDisplay}"
                : $"{casterDisplay}  →  {targetDisplay}";
            Color whoColor = (!byThis && onThis)
                ? new Color(0.86f, 0.74f, 1.00f)
                : new Color(0.88f, 0.90f, 0.94f);

            float whoW = Mathf.Max(60f, jumpRight - contentX - 4f);
            Text.Font = GameFont.Tiny;
            Label(new Rect(contentX, botY + 1f, whoW, 19f), whoLine.Truncate(whoW), TextAnchor.MiddleLeft, whoColor);
            Text.Font = GameFont.Small;

            TooltipHandler.TipRegion(card, BuildCastEntryTooltip(entry, abTitle, casterDisplay, targetDisplay, modeTag, costText, timeText, abDef));
        }

        private static Texture2D ResolveCastHistoryIcon(TMAbilityDef abDef)
        {
            if (abDef?.uiIcon != null && abDef.uiIcon != BaseContent.BadTex)
                return abDef.uiIcon;
            return null;
        }

        private static string FormatCastResourceCost(TMCastLogEntry entry)
        {
            if (entry == null || entry.resourceDisplayCost <= 0.01f)
                return string.Empty;

            string unit = ResolveResourceShortUnit(entry.resourceId);
            string num = entry.resourceDisplayCost >= 10f
                ? entry.resourceDisplayCost.ToString("0.#")
                : entry.resourceDisplayCost.ToString("0.##");
            return $"{num} {unit}";
        }

        private static string ResolveResourceShortUnit(string resId)
        {
            if (string.IsNullOrEmpty(resId) || string.Equals(resId, "TM_Mana", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResMana", "MP");
            if (string.Equals(resId, "TM_Stamina", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResStamina", "SP");
            if (string.Equals(resId, "TM_BloodHD", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResBlood", "Blood");
            if (string.Equals(resId, "TM_ChiHD", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResChi", "Chi");
            if (string.Equals(resId, "TM_PsionicHD", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResPsionic", "Psi");
            if (string.Equals(resId, "TM_HateHD", StringComparison.OrdinalIgnoreCase))
                return UxTr("TM_CastHistory_ResHate", "Hate");
            if (resId.IndexOf("Spirit", StringComparison.OrdinalIgnoreCase) >= 0)
                return UxTr("TM_CastHistory_ResSpirit", "Spirit");
            if (resId.IndexOf("Herb", StringComparison.OrdinalIgnoreCase) >= 0)
                return UxTr("TM_CastHistory_ResHerbs", "Herbs");

            NeedDef nd = DefDatabase<NeedDef>.GetNamedSilentFail(resId);
            if (nd != null && !string.IsNullOrEmpty(nd.label)) return nd.LabelCap.ToString();
            HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail(resId);
            if (hd != null && !string.IsNullOrEmpty(hd.label)) return hd.LabelCap.ToString();
            return resId;
        }

        private static string FormatRelativeCastAge(int castTick)
        {
            int now = Find.TickManager?.TicksGame ?? castTick;
            int elapsed = Mathf.Max(0, now - castTick);
            if (elapsed < 120)
                return UxTr("TM_CastHistory_JustNow", "just now");

            string period = elapsed.ToStringTicksToPeriod(allowSeconds: true, shortForm: true, canUseDecimals: true, allowYears: true);
            string fmt = UxTr("TM_CastHistory_TimeAgoFmt", "{0} ago");
            return string.Format(fmt, period);
        }

        private static string BuildCastEntryTooltip(
            TMCastLogEntry entry,
            string abTitle,
            string casterDisplay,
            string targetDisplay,
            string modeTag,
            string costText,
            string timeText,
            TMAbilityDef abDef)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(abTitle);
            sb.AppendLine($"{UxTr("TM_CastHistory_TipCaster", "Caster")}: {casterDisplay}");
            sb.AppendLine($"{UxTr("TM_CastHistory_TipTarget", "Target")}: {targetDisplay}");
            sb.AppendLine($"{UxTr("TM_CastHistory_TipMode", "Cast mode")}: {modeTag}");
            if (!string.IsNullOrEmpty(costText))
                sb.AppendLine($"{UxTr("TM_CastHistory_TipCost", "Cost")}: {costText}");
            sb.AppendLine($"{UxTr("TM_CastHistory_TipWhen", "When")}: {timeText}");
            if (abDef != null && !string.IsNullOrEmpty(abDef.description))
            {
                sb.AppendLine();
                sb.Append(abDef.description);
            }
            return sb.ToString().TrimEnd();
        }
    }
}
