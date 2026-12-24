using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public enum SettingsHubTab
    {
        General = 0,
        AutocastAndAI = 1,
        DisplayAndVisuals = 2,
        Classes = 3,
        EventsAndRetaliation = 4,
        GolemsAndFactions = 5,
        Hotkeys = 6,
        AetherFlow = 7
    }

    /// <summary>
    /// Clean 7-tab, card-grouped &amp; live-searchable Mod Settings Hub for Aetheric 1.7.
    /// Every setting sits inside a logically grouped subsection card with informative hover tooltips.
    /// </summary>
    public static partial class SettingsHubDrawer
    {
        public static SettingsHubTab ActiveTab = SettingsHubTab.General;
        public static string SearchQuery = string.Empty;

        private static Vector2 scrollPos = Vector2.zero;
        private static float lastMeasuredHeight = 720f;
        private static readonly Dictionary<string, float> CardHeights = new Dictionary<string, float>(StringComparer.Ordinal);

        private static readonly Color TabActiveBg = new Color(0.20f, 0.34f, 0.50f, 0.96f);
        private static readonly Color TabIdleBg = new Color(0.12f, 0.14f, 0.18f, 0.90f);
        private static readonly Color GoldAccent = new Color(0.90f, 0.74f, 0.36f, 1f);
        private static readonly Color ViewportBg = new Color(0.07f, 0.08f, 0.11f, 0.70f);
        private static readonly Color CardBg = new Color(0.11f, 0.13f, 0.17f, 0.88f);
        private static readonly Color CardBorder = new Color(0.28f, 0.34f, 0.44f, 0.65f);
        private static readonly Color SubHintColor = new Color(0.70f, 0.75f, 0.82f, 0.95f);
        private static readonly Color TipBadgeColor = new Color(0.56f, 0.74f, 0.92f, 0.72f);

        private const float CardPadX = 12f;
        private const float CardPadTop = 10f;
        private const float CardPadBottom = 8f;
        private const float CardGap = 10f;

        private static string Tr(string key, string fallback)
            => !string.IsNullOrEmpty(key) && LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.Translate().Resolve()
                : fallback;

        private static string TrTip(string tipKey, string fallback = null)
        {
            if (!string.IsNullOrEmpty(tipKey) && LanguageDatabase.activeLanguage != null && tipKey.CanTranslate())
                return tipKey.Translate().Resolve();
            return fallback ?? string.Empty;
        }

        public static bool MatchesFilter(string query, params string[] haystacks)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim();
            for (int i = 0; i < haystacks.Length; i++)
            {
                string h = haystacks[i];
                if (!string.IsNullOrEmpty(h) && h.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static SettingsHubTab NormalizedActiveTab()
            => ActiveTab == SettingsHubTab.GolemsAndFactions ? SettingsHubTab.EventsAndRetaliation : ActiveTab;

        public static void Draw(Rect canvas)
        {
            var s = Settings.Instance;
            if (s == null) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;

                float y = canvas.y + 4f;

                // Top Row: Search Box + Presets + Guide Button
                string guideLabel = Tr("TM_OpenModGuide", "Mod Guide");
                Text.Font = GameFont.Small;
                float guideW = Mathf.Clamp(Text.CalcSize(guideLabel).x + 24f, 120f, 215f);
                float presetW = 84f;
                float rightControlsW = guideW + presetW * 3f + 18f;
                float searchLabelW = Text.CalcSize(Tr("TM_Settings_Search", "Search:")).x + 8f;
                float searchFieldW = Mathf.Max(120f, canvas.width - rightControlsW - searchLabelW - 34f);

                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(canvas.x, y, searchLabelW, 28f), Tr("TM_Settings_Search", "Search:"));
                Text.Anchor = TextAnchor.UpperLeft;

                Rect searchRect = new Rect(canvas.x + searchLabelW, y, searchFieldW, 28f);
                string nextSearch = Widgets.TextField(searchRect, SearchQuery ?? string.Empty);
                if (nextSearch != SearchQuery)
                {
                    SearchQuery = nextSearch;
                    scrollPos = Vector2.zero;
                }
                if (Widgets.ButtonText(new Rect(searchRect.xMax + 3f, y, 26f, 28f), "×") && !string.IsNullOrEmpty(SearchQuery))
                {
                    SearchQuery = string.Empty;
                    scrollPos = Vector2.zero;
                }

                float rx = canvas.xMax - guideW;
                Rect guideRect = new Rect(rx, y, guideW, 28f);
                if (Widgets.ButtonText(guideRect, guideLabel))
                    Window_TMGrimoire.OpenModGuide();
                string guideTip = TrTip("TM_OpenModGuideDesc");
                if (!string.IsNullOrEmpty(guideTip)) TooltipHandler.TipRegion(guideRect, guideTip);

                rx -= presetW + 5f;
                Rect pChal = new Rect(rx, y, presetW, 28f);
                if (Widgets.ButtonText(pChal, Tr("TM_Settings_PresetChallenge", "Challenge")))
                    ApplyChallengePreset(s);
                TooltipHandler.TipRegion(pChal, Tr("TM_Settings_PresetChallengeTip", "Applies harder XP, AI Hard Mode, tighter mana safety, and maximum event difficulty."));

                rx -= presetW + 4f;
                Rect pEasy = new Rect(rx, y, presetW, 28f);
                if (Widgets.ButtonText(pEasy, Tr("TM_Settings_PresetEasy", "Relaxed")))
                    ApplyRelaxedPreset(s);
                TooltipHandler.TipRegion(pEasy, Tr("TM_Settings_PresetEasyTip", "Applies faster XP & recovery, gentler retaliation, and disables Arcane Weakness."));

                rx -= presetW + 4f;
                Rect pDef = new Rect(rx, y, presetW, 28f);
                if (Widgets.ButtonText(pDef, Tr("TM_Settings_PresetDefault", "Default")))
                    ApplyDefaultPreset(s);
                TooltipHandler.TipRegion(pDef, Tr("TM_Settings_PresetDefaultTip", "Restores recommended default balance and visual settings."));

                y += 34f;

                // Installed Module Versions & Steam Workshop Update Banner
                TM_WorkshopUpdateMonitor.DrawSettingsBanner(new Rect(canvas.x, y, canvas.width, 32f));
                y += 36f;

                bool searching = !string.IsNullOrWhiteSpace(SearchQuery);
                SettingsHubTab tabNow = NormalizedActiveTab();
                if (!searching)
                {
                    (SettingsHubTab tab, string key, string fb)[] tabs =
                    {
                        (SettingsHubTab.General, "TM_SettingsTab_General", "General"),
                        (SettingsHubTab.AetherFlow, "TM_SettingsTab_AetherFlow", "Aether"),
                        (SettingsHubTab.AutocastAndAI, "TM_SettingsTab_AutocastAI", "Autocast & AI"),
                        (SettingsHubTab.DisplayAndVisuals, "TM_SettingsTab_Display", "Visuals & UI"),
                        (SettingsHubTab.Classes, "TM_SettingsTab_Classes", "Classes"),
                        (SettingsHubTab.EventsAndRetaliation, "TM_SettingsTab_WorldEvents", "World & Events"),
                        (SettingsHubTab.Hotkeys, "TM_SettingsTab_Hotkeys", "Hotkeys")
                    };

                    float tabW = (canvas.width + 4f) / tabs.Length;
                    for (int i = 0; i < tabs.Length; i++)
                    {
                        var (tab, key, fb) = tabs[i];
                        Rect tr = new Rect(canvas.x + i * tabW, y, tabW - 4f, 32f);
                        bool active = tabNow == tab;
                        Widgets.DrawBoxSolid(tr, active ? TabActiveBg : TabIdleBg);
                        GUI.color = active ? new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.70f) : CardBorder;
                        Widgets.DrawBox(tr, 1);
                        if (active)
                            Widgets.DrawBoxSolid(new Rect(tr.x + 1f, tr.yMax - 3f, tr.width - 2f, 2.5f), GoldAccent);
                        Widgets.DrawHighlightIfMouseover(tr);
                        Text.Font = GameFont.Tiny;
                        Text.Anchor = TextAnchor.MiddleCenter;
                        GUI.color = active ? GoldAccent : new Color(0.90f, 0.92f, 0.96f);
                        Widgets.Label(tr, Tr(key, fb));
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        Text.Anchor = TextAnchor.UpperLeft;
                        if (Widgets.ButtonInvisible(tr) && tabNow != tab)
                        {
                            ActiveTab = tab;
                            scrollPos = Vector2.zero;
                        }
                    }
                    y += 38f;
                }

                Rect outRect = new Rect(canvas.x, y, canvas.width, Mathf.Max(120f, canvas.yMax - y - 4f));
                Widgets.DrawBoxSolid(outRect, ViewportBg);
                GUI.color = CardBorder;
                Widgets.DrawBox(outRect, 1);
                GUI.color = Color.white;

                Rect innerViewport = outRect.ContractedBy(8f);
                Rect viewRect = new Rect(0f, 0f, innerViewport.width - 18f, Mathf.Max(innerViewport.height, lastMeasuredHeight));

                Widgets.BeginScrollView(innerViewport, ref scrollPos, viewRect);
                float cy = 2f;
                float w = viewRect.width;
                string q = searching ? SearchQuery.Trim() : null;

                if (searching || tabNow == SettingsHubTab.General)
                    RunTrackedSection("sec_gen", searching, q, ref cy, () => DrawGeneralSection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.AetherFlow)
                    RunTrackedSection("sec_aether", searching, q, ref cy, () => DrawAetherFlowSection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.AutocastAndAI)
                    RunTrackedSection("sec_auto", searching, q, ref cy, () => DrawAutocastAndAISection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.DisplayAndVisuals)
                    RunTrackedSection("sec_disp", searching, q, ref cy, () => DrawDisplaySection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.Classes)
                    RunTrackedSection("sec_cls", searching, q, ref cy, () => DrawClassesSection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.EventsAndRetaliation)
                    RunTrackedSection("sec_world", searching, q, ref cy, () => DrawWorldEventsAndGolemsSection(s, w, ref cy, q, searching));
                if (searching || tabNow == SettingsHubTab.Hotkeys)
                    RunTrackedSection("sec_keys", searching, q, ref cy, () => DrawHotkeysSection(w, ref cy, q, searching));

                if (Event.current == null || Event.current.type == EventType.Layout || Event.current.type == EventType.Repaint)
                    lastMeasuredHeight = cy + 12f;
                Widgets.EndScrollView();
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static string currentSectionHeaderKey;
        private static float currentSectionHeaderAdded;

        private static void RunTrackedSection(string secId, bool searching, string q, ref float y, Action draw)
        {
            if (!searching) { draw(); return; }
            string prevKey = currentSectionHeaderKey;
            float prevAdded = currentSectionHeaderAdded;
            currentSectionHeaderKey = null;
            currentSectionHeaderAdded = 0f;
            float startY = y;
            draw();
            bool hasContent = (y - startY) > (currentSectionHeaderAdded + 0.5f);
            if (!string.IsNullOrEmpty(currentSectionHeaderKey))
                CardHeights[currentSectionHeaderKey] = hasContent ? 28f : 0f;
            if (!hasContent)
                y = startY; // collapse header-only empty sections during search
            currentSectionHeaderKey = prevKey;
            currentSectionHeaderAdded = prevAdded;
        }

        private static void DrawTabHeader(string label, float w, ref float y)
        {
            string q = SearchQuery?.Trim();
            if (!string.IsNullOrEmpty(q))
            {
                string hk = "hdr|" + label + "|q:" + q;
                currentSectionHeaderKey = hk;
                if (!CardHeights.TryGetValue(hk, out float hh))
                {
                    y += 28f;
                    currentSectionHeaderAdded = 28f;
                    return;
                }
                if (hh <= 0f)
                {
                    currentSectionHeaderAdded = 0f;
                    return;
                }
                currentSectionHeaderAdded = 28f;
            }
            Text.Font = GameFont.Small;
            GUI.color = GoldAccent;
            Widgets.Label(new Rect(2f, y, w - 4f, 24f), label);
            GUI.color = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.40f);
            Widgets.DrawLineHorizontal(2f, y + 23f, w - 4f);
            GUI.color = Color.white;
            y += 28f;
        }

        private delegate void CardBodyDelegate(float x, float w, ref float y);

        private static void DrawCard(string cardId, string titleKey, string titleFb, string hintKey, string hintFb, float w, ref float y, string q, CardBodyDelegate body)
        {
            string title = Tr(titleKey, titleFb);
            string hint = TrTip(hintKey, hintFb);
            bool isSearching = !string.IsNullOrEmpty(q);
            string cacheKey = isSearching ? (cardId + "|q:" + q) : cardId;

            bool hasCached = CardHeights.TryGetValue(cacheKey, out float cachedH);
            bool shouldDrawChrome = !isSearching ? (hasCached && cachedH > 0f) : (hasCached && cachedH > 0f);
            bool skipText = isSearching && (!hasCached || cachedH <= 0f);

            float cardTop = y;
            float innerW = w - CardPadX * 2f;

            if (shouldDrawChrome)
            {
                Rect bg = new Rect(0f, cardTop, w, cachedH);
                Widgets.DrawBoxSolid(bg, CardBg);
                GUI.color = CardBorder;
                Widgets.DrawBox(bg, 1);
                Widgets.DrawBoxSolid(new Rect(0f, cardTop, 3f, cachedH), new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.72f));
                GUI.color = Color.white;
            }

            float cy = cardTop + CardPadTop;
            if (!skipText)
            {
                Text.Font = GameFont.Small;
                GUI.color = GoldAccent;
                Widgets.Label(new Rect(CardPadX, cy, innerW, 22f), title);
                GUI.color = Color.white;
            }
            cy += 22f;

            if (!string.IsNullOrEmpty(hint))
            {
                Text.Font = GameFont.Tiny;
                float hh = Mathf.Max(16f, Text.CalcHeight(hint, innerW));
                if (!skipText)
                {
                    GUI.color = SubHintColor;
                    Widgets.Label(new Rect(CardPadX, cy, innerW, hh), hint);
                    GUI.color = Color.white;
                }
                Text.Font = GameFont.Small;
                cy += hh + 4f;
            }

            if (!skipText)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.08f);
                Widgets.DrawLineHorizontal(CardPadX, cy, innerW);
                GUI.color = Color.white;
            }
            cy += 6f;

            float contentStartY = cy;
            body(CardPadX, innerW, ref cy);

            bool drewAnything = cy > contentStartY + 0.5f;
            if (!drewAnything && isSearching)
            {
                CardHeights[cacheKey] = 0f;
                return;
            }

            float totalH = (cy - cardTop) + CardPadBottom;
            CardHeights[cacheKey] = totalH;
            y = cardTop + totalH + CardGap;
        }

        private static void DrawTipBadge(Rect row, string tip)
        {
            if (string.IsNullOrEmpty(tip)) return;
            TooltipHandler.TipRegion(row, tip);
            Rect badge = new Rect(row.xMax - 18f, row.y + (row.height - 16f) * 0.5f, 16f, 16f);
            Color prev = GUI.color;
            GameFont prevF = Text.Font;
            TextAnchor prevA = Text.Anchor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Mouse.IsOver(row) ? GoldAccent : TipBadgeColor;
            Widgets.Label(badge, "?");
            GUI.color = prev;
            Text.Font = prevF;
            Text.Anchor = prevA;
        }

        private static void DrawCheckbox(string labelKey, string fallback, string tipKey, ref bool value, float x, float w, ref float y, string q, bool disabled = false, string tipFallback = null)
        {
            string label = Tr(labelKey, fallback);
            string tip = TrTip(tipKey, tipFallback);
            if (!MatchesFilter(q, label, tip, labelKey)) return;
            Rect r = new Rect(x, y, w, 26f);
            if (Mouse.IsOver(r)) Widgets.DrawHighlight(r);
            Widgets.CheckboxLabeled(new Rect(r.x + 2f, r.y, r.width - 22f, r.height), label, ref value, disabled);
            DrawTipBadge(r, tip);
            y += 28f;
        }

        private static float DrawSlider(string labelKey, string fallback, string formattedValue, string tipKey,
            float cur, float min, float max, string leftLbl, string rightLbl, float roundTo, float x, float w, ref float y, string q, string tipFallback = null)
        {
            string baseLabel = Tr(labelKey, fallback);
            string tip = TrTip(tipKey, tipFallback);
            if (!MatchesFilter(q, baseLabel, tip, labelKey)) return cur;
            Rect r = new Rect(x, y + 2f, w, 30f);
            if (Mouse.IsOver(r)) Widgets.DrawHighlight(r);
            float next = Widgets.HorizontalSlider(new Rect(r.x + 2f, r.y + 4f, r.width - 26f, 24f), cur, min, max, false, $"{baseLabel} {formattedValue}", leftLbl, rightLbl, roundTo);
            DrawTipBadge(r, tip);
            y += 34f;
            return next;
        }

        // ==================== TAB 1: GENERAL ====================
        private static void DrawGeneralSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_General", "General"), w, ref y);

            DrawCard("gen_prog", "TM_SettingsSub_Progression", "Progression & Multi-Class",
                "TM_SettingsSub_ProgressionHint", "Controls XP gain rate, Class Progression 2.0 mode, and how many classes a pawn can learn.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                s.xpMultiplier = DrawSlider("XPMultiplier", "XP multiplier:", s.xpMultiplier.ToString("0.00"), "XPMultiplierDesc",
                    s.xpMultiplier, 0.1f, 2f, "0.1", "2.0", 0.1f, x, iw, ref cy, q);
                DrawCheckbox("TM_NewProgressionBeta", "Enable Class Progression 2.0", "TM_NewProgressionBetaDesc", ref s.newProgressionBeta, x, iw, ref cy, q);
                if (MatchesFilter(q, Tr("TM_NewProgressionBeta", "Class Progression"), Tr("TM_RequiresRestart", "restart")))
                {
                    GUI.color = new Color(1f, 0.88f, 0.35f);
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(new Rect(x + 14f, cy - 3f, iw - 18f, 18f), Tr("TM_RequiresRestart", "Note: Restart recommended after changing progression mode."));
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;
                    cy += 18f;
                }
                s.maxClassesPerPawn = Settings.ClampMaxClassesPerPawn(Mathf.RoundToInt(DrawSlider(
                    "TM_MaxClassesPerPawn", "Max classes per pawn (Multi-class limit):",
                    Settings.ClampMaxClassesPerPawn(s.maxClassesPerPawn).ToString(), "TM_MaxClassesPerPawnDesc",
                    Settings.ClampMaxClassesPerPawn(s.maxClassesPerPawn), 1f, 6f, "1", "6", 1f, x, iw, ref cy, q)));
                DrawCheckbox("TM_IgnoreColonyStageCapForEnemies", "Ignore colony progression cap for enemy raiders",
                    "TM_IgnoreColonyStageCapForEnemiesDesc", ref s.ignoreColonyStageCapForEnemies, x, iw, ref cy, q);
                DrawCheckbox("TM_EnemyRaidMulticlass", "Allow gene-matched multi-class enemy raiders",
                    "TM_EnemyRaidMulticlassDesc", ref s.enemyRaidMulticlass, x, iw, ref cy, q);
            });

            DrawCard("gen_res", "TM_SettingsSub_Resources", "Resources, Cooldowns & Economy",
                "TM_SettingsSub_ResourcesHint", "Balances mana/stamina recovery, global and combat cooldowns, cast warmup, magicyte yield, and undead upkeep.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                s.needMultiplier = DrawSlider("NeedMultiplier", "Mana & Stamina recovery multiplier:", s.needMultiplier.ToString("0.0"), "NeedMultiplierDesc",
                    s.needMultiplier, 0f, 10f, "0", "10", 0.1f, x, iw, ref cy, q);
                s.abilityCooldownMultiplier = DrawSlider("TM_GlobalCooldown", "Global ability cooldown:", s.abilityCooldownMultiplier.ToString("P0"), "TM_GlobalTimingDesc",
                    Compatibility.AbilityTiming.SafeMultiplier(s.abilityCooldownMultiplier), 0.1f, 5f, "10%", "500%", 0.1f, x, iw, ref cy, q);
                s.combatAbilityCooldownMultiplier = DrawSlider("TM_CombatCooldown", "Combat ability cooldown multiplier:", Compatibility.AbilityTiming.CombatCooldownMultiplier.ToString("P0"), "TM_CombatCooldownDesc",
                    Compatibility.AbilityTiming.CombatCooldownMultiplier, 0.2f, 1.5f, "20%", "150%", 0.05f, x, iw, ref cy, q);
                s.abilityWarmupMultiplier = DrawSlider("TM_GlobalWarmup", "Global ability warmup:", s.abilityWarmupMultiplier.ToString("P0"), "TM_GlobalTimingDesc",
                    Compatibility.AbilityTiming.SafeMultiplier(s.abilityWarmupMultiplier), 0.1f, 5f, "10%", "500%", 0.1f, x, iw, ref cy, q);
                s.magicyteChance = DrawSlider("MagicyteChance", "Raw Magicyte mining yield chance:", s.magicyteChance.ToString("P1"), "MagicyteChanceDesc",
                    s.magicyteChance, 0f, 0.05f, "0%", "5%", 0.001f, x, iw, ref cy, q);
                DrawCheckbox("TM_GuaranteeStartingMagicyteVein", "Guarantee at least 1 Raw Magicyte vein on new surface maps", "TM_GuaranteeStartingMagicyteVeinDesc", ref s.guaranteeStartingMagicyteVein, x, iw, ref cy, q);
                s.undeadUpkeepMultiplier = DrawSlider("TM_UndeadUpkeepMultiplier", "Undead mana upkeep multiplier:", s.undeadUpkeepMultiplier.ToString("P0"), "TM_UndeadUpkeepMultiplierDesc",
                    s.undeadUpkeepMultiplier, 0f, 5f, "0%", "500%", 0.01f, x, iw, ref cy, q);
            });

            DrawCard("gen_lim", "TM_SettingsSub_ArcaneLimits", "Arcane Density & Daily Weakness",
                "TM_SettingsSub_ArcaneLimitsHint", "Manages Paracyte soft caps and daily safe mana expenditure before Arcane Weakness begins.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                s.paracyteSoftCap = DrawSlider("TM_ParacyteSoftCap", "Paracyte / arcane density soft cap:", s.paracyteSoftCap.ToString("F0"), "TM_ParacyteSoftCapDesc",
                    s.paracyteSoftCap, 0f, 500f, "0", "500", 1f, x, iw, ref cy, q);
                DrawCheckbox("TM_ParacyteMagesCount", "Count living mages toward Paracyte soft cap", "TM_ParacyteMagesCountDesc", ref s.paracyteMagesCount, x, iw, ref cy, q);
                DrawCheckbox("TM_EnableArcaneWeakness", "Enable Arcane Weakness from daily mana overexertion", "TM_EnableArcaneWeaknessDesc", ref s.enableArcaneWeakness, x, iw, ref cy, q);
                if (s.enableArcaneWeakness)
                {
                    s.arcaneWeaknessDailyManaLimit = Settings.ClampArcaneWeaknessDailyManaLimit(DrawSlider(
                        "TM_ArcaneWeaknessDailyLimit", "Daily safe mana expenditure before Arcane Weakness:",
                        $"{Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit):F0}", "TM_ArcaneWeaknessDailyLimitDesc",
                        Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit), 50f, 1000f, "50", "1000", 10f, x, iw, ref cy, q));
                }
            });

            DrawCard("gen_rules", "TM_SettingsSub_Rules", "Gameplay Rules & Systems",
                "TM_SettingsSub_RulesHint", "Toggles cross-elemental spell reactions, special class rules, automatic zones, and slave scribing.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_EnableElementalReactions", "Enable cross-elemental spell reactions (Melt, Conduct, Eclipse, Crimson Shatter, Wildfire)", "TM_EnableElementalReactionsDesc", ref s.enableElementalReactions, x, iw, ref cy, q);
                DrawCheckbox("TM_EnableColonyAtlas", "Enable Colony Atlas progression bonuses & tab", "TM_EnableColonyAtlasDesc", ref s.enableColonyAtlas, x, iw, ref cy, q);
                DrawCheckbox("TM_AlwaysShowColonyAtlasTab", "Always show Colony Atlas button from Day 1", "TM_AlwaysShowColonyAtlasTabDesc", ref s.alwaysShowColonyAtlasTab, x, iw, ref cy, q, !s.enableColonyAtlas);
                DrawCheckbox("TM_EnableStuffArcaneResistance", "Enable material Arcane Resistance bonuses (TM_StuffPower_ArcaneResistance)", "TM_EnableStuffArcaneResistanceDesc", ref s.enableStuffArcaneResistance, x, iw, ref cy, q);
                DrawCheckbox("TM_EnableRWoMStoryline", "Enable optional Whisper of Leylines story arc & Chronicle", "TM_EnableRWoMStorylineDesc", ref s.enableRWoMStoryline, x, iw, ref cy, q);
                DrawCheckbox("unrestrictedBloodTypesForBloodMagic", "Unrestricted blood types for Blood Magic", "unrestrictedBloodTypesForBloodMagicDesc", ref s.unrestrictedBloodTypes, x, iw, ref cy, q);
                DrawCheckbox("TM_UnrestrictedWeaponCopy", "Unrestricted Technomancer weapon replication", "TM_UnrestrictedWeaponCopyDesc", ref s.unrestrictedWeaponCopy, x, iw, ref cy, q);
                DrawCheckbox("TM_CreateAreas", "Auto-create Earth Sprite & Elemental Rift areas", "TM_CreateAreasDesc", ref s.autoCreateAreas, x, iw, ref cy, q);
                DrawCheckbox("TM_SlavesCanScribe", "Allow slaves to scribe class tomes", "TM_SlavesCanScribeDesc", ref s.SlavesCanScribe, x, iw, ref cy, q);
                bool prevArtificial = s.magicalProstheticsCountAsArtificial;
                DrawCheckbox("TM_MagicalProstheticsArtificial", "Count magical prosthetics as artificial parts", "TM_MagicalProstheticsArtificialDesc", ref s.magicalProstheticsCountAsArtificial, x, iw, ref cy, q);
                if (prevArtificial != s.magicalProstheticsCountAsArtificial)
                {
                    Implants.ArcaneProstheticRules.ApplyArtificialPartSetting(s.magicalProstheticsCountAsArtificial);
                }
            });
        }

        // ==================== TAB 2: AETHER FLOW ====================
        private static void DrawAetherFlowSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_AetherFlow", "Aether"), w, ref y);

            DrawCard("aeth_core", "TM_SettingsSub_AetherCore", "Aether Flow Master Toggle",
                "TM_SettingsSub_AetherCoreHint", "Enables or disables the entire ambient mana currents, Aether engineering, and crystals subsystem.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                bool prevAetherEnabled = s.enableAetherFlow;
                DrawCheckbox("TM_EnableAetherFlow", "Enable Mana Currents, Aether Engineering & Crystals system (Aether Flow)", "TM_EnableAetherFlowDesc", ref s.enableAetherFlow, x, iw, ref cy, q);
                if (prevAetherEnabled != s.enableAetherFlow)
                    AetherFlow.AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
                bool prevMedievalAtlas = s.medievalAtlasRecipes;
                DrawCheckbox("TM_MedievalAtlasRecipes", "Medieval-friendly Colony Atlas recipes (no Plasteel or Industrial/Spacer Components)", "TM_MedievalAtlasRecipesDesc", ref s.medievalAtlasRecipes, x, iw, ref cy, q);
                if (prevMedievalAtlas != s.medievalAtlasRecipes)
                    ColonyAtlas.ColonyAtlasRecipeUtility.ApplyRecipeMode(s.medievalAtlasRecipes);
            });

            if (!s.enableAetherFlow) return;

            DrawCard("aeth_sim", "TM_SettingsSub_AetherSim", "Simulation & Consumption Balance",
                "TM_SettingsSub_AetherSimHint", "Controls physical room depletion, fluid viscosity, undead Aether/mana split, and Tree of Knowledge drain.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_HardcoreAetherConservation", "Physical 1:1 Cell Mana Depletion (mages consume local room mana when regenerating)", "TM_HardcoreAetherConservationDesc", ref s.hardcoreAetherConservation, x, iw, ref cy, q);
                DrawCheckbox("TM_EnableUndeadSlotLimit", "Enable Necromancer undead control slot tax (>5 undead without Obelisk)", "TM_EnableUndeadSlotLimitDesc", ref s.enableUndeadSlotLimit, x, iw, ref cy, q);
                s.aetherViscosity = Settings.ClampAetherViscosity(DrawSlider(
                    "TM_AetherViscosity", "Local Aether viscosity (syrupy resistance):",
                    Settings.ClampAetherViscosity(s.aetherViscosity).ToString("P0"), "TM_AetherViscosityDesc",
                    Settings.ClampAetherViscosity(s.aetherViscosity), 0.40f, 2.00f, "40%", "200%", 0.05f, x, iw, ref cy, q));
                s.undeadAetherCoverageShare = Settings.ClampUndeadAetherCoverageShare(DrawSlider(
                    "TM_UndeadAetherCoverageShare", "Undead upkeep covered by Aether (vs Necromancer mana):",
                    Settings.ClampUndeadAetherCoverageShare(s.undeadAetherCoverageShare).ToString("P0"), "TM_UndeadAetherCoverageShareDesc",
                    Settings.ClampUndeadAetherCoverageShare(s.undeadAetherCoverageShare), 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q));
                s.undeadAetherDrainMultiplier = Settings.ClampUndeadAetherDrainMultiplier(DrawSlider(
                    "TM_UndeadAetherDrainMultiplier", "Undead Aether consumption rate:",
                    Settings.ClampUndeadAetherDrainMultiplier(s.undeadAetherDrainMultiplier).ToString("P0"), "TM_UndeadAetherDrainMultiplierDesc",
                    Settings.ClampUndeadAetherDrainMultiplier(s.undeadAetherDrainMultiplier), 0.10f, 5.00f, "10%", "500%", 0.05f, x, iw, ref cy, q));
                s.treeOfKnowledgeAetherDrainMultiplier = Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(DrawSlider(
                    "TM_TreeOfKnowledgeAetherDrainMultiplier", "Tree of Knowledge Aether consumption rate:",
                    Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(s.treeOfKnowledgeAetherDrainMultiplier).ToString("P0"), "TM_TreeOfKnowledgeAetherDrainMultiplierDesc",
                    Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(s.treeOfKnowledgeAetherDrainMultiplier), 0.10f, 5.00f, "10%", "500%", 0.05f, x, iw, ref cy, q));
                DrawCheckbox("TM_TreeOfKnowledgeWitherOnStarvation", "Trees of Knowledge wither and die when starved of Aether", "TM_TreeOfKnowledgeWitherOnStarvationDesc", ref s.treeOfKnowledgeWitherOnStarvation, x, iw, ref cy, q);
                s.wildManaBloomMaxPerMap = Settings.ClampWildManaBloomMaxPerMap(Mathf.RoundToInt(DrawSlider(
                    "TM_WildManaBloomMaxPerMap", "Max Wild Mana Blooms per map:",
                    Settings.ClampWildManaBloomMaxPerMap(s.wildManaBloomMaxPerMap).ToString(), "TM_WildManaBloomMaxPerMapDesc",
                    Settings.ClampWildManaBloomMaxPerMap(s.wildManaBloomMaxPerMap), 0f, 64f, "0", "64", 1f, x, iw, ref cy, q)));
                s.wildManaBloomMinSpacing = Settings.ClampWildManaBloomMinSpacing(Mathf.RoundToInt(DrawSlider(
                    "TM_WildManaBloomMinSpacing", "Min Wild Mana Bloom spacing (growing):",
                    Settings.ClampWildManaBloomMinSpacing(s.wildManaBloomMinSpacing).ToString(), "TM_WildManaBloomMinSpacingDesc",
                    Settings.ClampWildManaBloomMinSpacing(s.wildManaBloomMinSpacing), 1f, 30f, "1", "30", 1f, x, iw, ref cy, q)));
                s.wildManaBloomMinFullSpacing = Mathf.Min(s.wildManaBloomMinSpacing, Settings.ClampWildManaBloomMinFullSpacing(Mathf.RoundToInt(DrawSlider(
                    "TM_WildManaBloomMinFullSpacing", "Min Wild Mana Bloom spacing (full):",
                    Mathf.Min(s.wildManaBloomMinSpacing, Settings.ClampWildManaBloomMinFullSpacing(s.wildManaBloomMinFullSpacing)).ToString(), "TM_WildManaBloomMinFullSpacingDesc",
                    Mathf.Min(s.wildManaBloomMinSpacing, Settings.ClampWildManaBloomMinFullSpacing(s.wildManaBloomMinFullSpacing)), 1f, 30f, "1", "30", 1f, x, iw, ref cy, q))));
            });

            DrawCard("aeth_ui", "TM_SettingsSub_AetherOverlay", "Overlay, Accessibility & Shortcuts",
                "TM_SettingsSub_AetherOverlayHint", "Configures automatic overlay display, colorblind-safe patterns, and Aether map hotkeys.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_AutoShowAetherOnBuild", "Auto-show Mana Flow overlay while placing Aether walls & buildings (can be toggled off mid-build)", "TM_AutoShowAetherOnBuildDesc", ref s.autoShowAetherOverlayOnBuild, x, iw, ref cy, q);
                DrawCheckbox("TM_AetherColorblindPalette", "Colorblind-safe Aether Flow palette & dashed miasma patterns", "TM_AetherColorblindPaletteDesc", ref s.aetherColorblindPalette, x, iw, ref cy, q);
                if (string.IsNullOrEmpty(q))
                {
                    AetherFlow.AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();
                    DrawKeyBindingRow("TM_Key_ToggleAetherOverlay", "Toggle Mana Flow overlay (Map & World)", "TM_ToggleLocalManaFlowTooltip", x, iw, ref cy, null);
                    DrawKeyBindingRow("TM_Key_CycleAetherSubMode", "Cycle Mana Flow overlay mode (Flow / Impurities / Ducts)", "TM_CycleAetherSubModeHotkeyDesc", x, iw, ref cy, null);
                }
            });
        }

        // ==================== TAB 3: AUTOCAST & AI ====================
        private static void DrawAutocastAndAISection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_AutocastAI", "Autocast & AI"), w, ref y);

            DrawCard("ai_auto", "TM_SettingsSub_Autocast", "Player Autocasting",
                "TM_SettingsSub_AutocastHint", "Controls when and how frequently colonists automatically cast abilities in and out of combat.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_enableAutocast", "Enable player ability autocasting", "TM_enableAutocastDesc", ref s.autocastEnabled, x, iw, ref cy, q);
                DrawCheckbox("TM_queueAutocast", "Queue autocast jobs behind current actions", "TM_queueAutocastDesc", ref s.autocastQueueing, x, iw, ref cy, q, !s.autocastEnabled);
                s.autocastMinThreshold = DrawSlider("TM_autocastUndraftedThreshold", "Undrafted autocast resource threshold:", $"{s.autocastMinThreshold * 100f:F0}%", "TM_autocastUndraftedThresholdDesc",
                    s.autocastMinThreshold, 0f, 1f, "0%", "100%", 0.01f, x, iw, ref cy, q);
                s.autocastCombatMinThreshold = DrawSlider("TM_autocastDraftedThreshold", "Drafted combat autocast threshold:", $"{s.autocastCombatMinThreshold * 100f:F0}%", "TM_autocastDraftedThresholdDesc",
                    s.autocastCombatMinThreshold, 0f, 1f, "0%", "100%", 0.01f, x, iw, ref cy, q);
                s.autocastEvaluationFrequency = Mathf.RoundToInt(DrawSlider("TM_autocastEvaluationFrequency", "Autocast evaluation interval:", $"{s.autocastEvaluationFrequency / 60f:0.0}s", "TM_autocastEvaluationFrequencyDesc",
                    s.autocastEvaluationFrequency, 60f, 600f, "1s", "10s", 6f, x, iw, ref cy, q));
                DrawCheckbox("TM_autocastAnimals", "Allow bonded / colony animals to trigger autocast targets", "TM_autocastAnimalsDesc", ref s.autocastAnimals, x, iw, ref cy, q, !s.autocastEnabled);
            });

            DrawCard("ai_safety", "TM_SettingsSub_AutocastSafety", "Daily Mana Safety Reserve",
                "TM_SettingsSub_AutocastSafetyHint", "Prevents undrafted autocasting from draining your safe daily mana budget before Arcane Weakness.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_AutocastRespectDailyManaLimit", "Respect daily Arcane Weakness mana limit for autocast", "TM_AutocastRespectDailyManaLimitDesc",
                    ref s.autocastRespectDailyManaLimit, x, iw, ref cy, q, !s.enableArcaneWeakness);
                if (s.enableArcaneWeakness && s.autocastRespectDailyManaLimit)
                {
                    float safeLim = Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit);
                    float curRes = Settings.ClampAutocastDailyManaReserve(s.autocastDailyManaReserve);
                    float undraftedCap = Mathf.Max(0f, safeLim - curRes);
                    s.autocastDailyManaReserve = Settings.ClampAutocastDailyManaReserve(DrawSlider(
                        "TM_AutocastDailyManaReserve", "Autocast daily safe mana reserve (saved for combat / manual casts):",
                        $"{curRes:F0} (≤ {undraftedCap:F0} / {safeLim:F0})", "TM_AutocastDailyManaReserveDesc",
                        curRes, 0f, 500f, "0", "500", 10f, x, iw, ref cy, q));
                }
            });

            DrawCard("ai_enemy", "TM_SettingsSub_EnemyAI", "Enemy & Allied AI Casting",
                "TM_SettingsSub_EnemyAIHint", "Adjusts whether AI pawns cast abilities, difficulty scaling, frequency, and healing diminishing returns.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("AICanCast", "AI pawns can cast spells & martial abilities", "AICanCastDesc", ref s.AICasting, x, iw, ref cy, q);
                DrawCheckbox("AIHardMode", "AI Hard Mode (smarter & deadlier enemy casting)", "AIHardModeDesc", ref s.AIHardMode, x, iw, ref cy, q, !s.AICasting);
                DrawCheckbox("TM_AggressiveAICasting", "Aggressive AI casting frequency", "TM_AggressiveAICastingDesc", ref s.AIAggressiveCasting, x, iw, ref cy, q, !s.AICasting);
                DrawCheckbox("TM_HardModeHealing", "Hard Mode Healing (diminishing returns on repeated magical heals)", "TM_HardModeHealingDesc", ref s.hardModeHealing, x, iw, ref cy, q);
            });
        }

        // ==================== TAB 4: VISUALS & UI ====================
        private static void DrawDisplaySection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_Display", "Visuals & UI"), w, ref y);

            DrawCard("vis_vfx", "TM_SettingsSub_VfxShaders", "Spell Shaders & Visual Effects",
                "TM_SettingsSub_VfxShadersHint", "Also controls the live shader preview inside the Grimoire Spell Rehearsal Theater.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                string vfxTierLabel = Tr("TM_VfxQualityTier", "Spell & Aether VFX quality");
                string vfxTierDesc = TrTip("TM_VfxQualityTierDesc", "Selects Classic (sprites only), Enhanced (Waylith GPU shaders), or Ultra (full shaders + ballistic ejecta).");
                if (MatchesFilter(q, vfxTierLabel, vfxTierDesc,
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Classic),
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Enhanced),
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Ultra),
                    "vfx", "shader", "waylith", "ultra", "enhanced", "classic", "шейдер", "эффект", "ультра"))
                {
                    Rect tr = new Rect(x + 2f, cy, iw - 24f, 28f);
                    DisplayOptionsWindow.DrawVfxQualityTierSelector(tr);
                    DrawTipBadge(new Rect(x, cy, iw, 28f), vfxTierDesc);
                    cy += 32f;
                }

                s.vfxIntensity = Settings.ClampVfxIntensity(DrawSlider("TM_VfxIntensity", "Spell VFX & glow intensity:",
                    Settings.ClampVfxIntensity(s.vfxIntensity).ToString("P0"), "TM_VfxIntensityDesc",
                    Settings.ClampVfxIntensity(s.vfxIntensity), 0.20f, 1.35f, "20%", "135%", 0.05f, x, iw, ref cy, q,
                    "Scales opacity and brightness of spell shader plumes, glows, beams, and preview effects."));
                DrawCheckbox("TM_ShowWarmupTelegraph", "Show 2.5D warmup cast circles & subtle target telegraph", "TM_ShowWarmupTelegraphDesc", ref s.showWarmupTelegraph, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowAvatarAndGroundVfx", "Show under-pawn sanctuary floors & Avatar body glow (Lich, Spirit, Ascended)", "TM_ShowAvatarAndGroundVfxDesc", ref s.showAvatarAndGroundVfx, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowClassAura", "Show subtle class ground aura under drafted / hostile pawns", "TM_ShowClassAuraDesc", ref s.showClassAura, x, iw, ref cy, q);

                string animaLabel = Tr("TM_AnimaMeditationMotes", "Anima tree meditation visuals");
                string animaDesc = TrTip("TM_AnimaMeditationMotesDesc", "Controls floating motes emitted during Anima tree meditation.");
                if (MatchesFilter(q, animaLabel, animaDesc, "anima", "motes", "meditation"))
                {
                    DisplayOptionsWindow.DrawAnimaMeditationSelector(new Rect(x + 2f, cy, iw - 24f, 28f));
                    DrawTipBadge(new Rect(x, cy, iw, 28f), animaDesc);
                    cy += 32f;
                }
            });

            DrawCard("vis_hud", "TM_SettingsSub_HudInterface", "HUD, Icons & Windows",
                "TM_SettingsSub_HudInterfaceHint", "Configures ability bar style, Grimoire placement, Atlas width, class icons, and teleport camera snapping.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                string iconStyleLabel = Tr("TM_AbilityIconStyle", "Ability icon style");
                string iconStyleDesc = TrTip("TM_AbilityIconStyleDesc", "Switches between redesigned vanilla-friendly icons and original classic RWoM icons.");
                if (MatchesFilter(q, iconStyleLabel, iconStyleDesc, DisplayOptionsWindow.IconStyleLabel(false), DisplayOptionsWindow.IconStyleLabel(true), "icon", "old", "classic"))
                {
                    DisplayOptionsWindow.DrawAbilityIconStyleSelector(new Rect(x + 2f, cy, iw - 24f, 28f));
                    DrawTipBadge(new Rect(x, cy, iw, 28f), iconStyleDesc);
                    cy += 32f;
                }

                DrawCheckbox("showMagicGizmo", "Show Mana / Stamina / Resource status gizmo", "TM_Tip_ShowMagicGizmo", ref s.showGizmo, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowEnhancedGizmoFrames", "Show ability gizmo rank pips, resource cost badge & cooldown seconds", "TM_ShowEnhancedGizmoFramesDesc", ref s.showEnhancedGizmoFrames, x, iw, ref cy, q);
                DrawCheckbox("TM_shrinkIcons", "Shrink ability icons when gizmo bar wraps", "TM_shrinkIconsDesc", ref s.shrinkIcons, x, iw, ref cy, q);
                DrawCheckbox("TM_GrimoireTabMode", "Show Grimoire button on Ability Bar (uncheck for Inspect Tab)", "TM_GrimoireTabModeDesc", ref s.grimoireOnAbilityBar, x, iw, ref cy, q);
                DrawCheckbox("TM_CollapsibleSpellBar", "Collapsible spell bar (show purple Spells (N) toggle button)", "TM_CollapsibleSpellBarDesc", ref s.enableCollapsibleSpellBar, x, iw, ref cy, q);
                s.atlasWidthFactor = Settings.ClampAtlasWidthFactor(DrawSlider("TM_AtlasWidthSlider", "Colony Atlas window width:",
                    Settings.ClampAtlasWidthFactor(s.atlasWidthFactor).ToString("P0"), "TM_AtlasWidthSliderDesc",
                    Settings.ClampAtlasWidthFactor(s.atlasWidthFactor), 0.35f, 1f, "35%", "100%", 0.01f, x, iw, ref cy, q));
                DrawCheckbox("showClassIconOnColonistBar", "Show class icon on Colonist Bar & map labels", "TM_Tip_ShowClassIconOnColonistBar", ref s.showClassIconOnColonistBar, x, iw, ref cy, q);
                if (s.showClassIconOnColonistBar)
                {
                    s.classIconSize = Mathf.Clamp(DrawSlider("classIconSize", "Colonist Bar class icon size:",
                        Mathf.Clamp(s.classIconSize, 0.5f, 2.0f).ToString("P0"), "TM_Tip_ClassIconSize",
                        Mathf.Clamp(s.classIconSize, 0.5f, 2.0f), 0.5f, 2.0f, "50%", "200%", 0.05f, x, iw, ref cy, q), 0.5f, 2.0f);
                }
                DrawCheckbox("TM_CameraSnap", "Camera snap on teleport / jump abilities", "TM_CameraSnapDesc", ref s.cameraSnap, x, iw, ref cy, q);
            });

            DrawCard("vis_rescolors", "TM_SettingsSub_ResourceColors", "Resource Bar Colors",
                "TM_SettingsSub_ResourceColorsHint", "Customize bar colors for Mana, Stamina, and all class resources across Gizmos, Needs, Grimoire, and pinned HUD.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawResourceBarColorsGrid(s, x, iw, ref cy, q);
            });

            DrawExtendedSpellBarCard(s, w, ref y, q);

            DrawCard("vis_mark", "TM_SettingsSub_MarkersAppearance", "Pawn Markers & Undead Appearance",
                "TM_SettingsSub_MarkersAppearanceHint", "Controls class badges over colonists, allies, enemy casters/fighters, and undead visuals.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("AIMarking", "Show class marker over hostile AI spellcasters", "TM_AIMarkingDesc", ref s.AIMarking, x, iw, ref cy, q);
                DrawCheckbox("AIFighterMarking", "Show class marker over hostile AI martial fighters", "TM_Tip_AIFighterMarkingLive", ref s.AIFighterMarking, x, iw, ref cy, q);
                DrawCheckbox("AIFriendlyMarking", "Show class marker over friendly AI pawns", "TM_AIFriendlyMarkingDesc", ref s.AIFriendlyMarking, x, iw, ref cy, q);
                DrawCheckbox("showUndeadPawnChange", "Apply undead visual appearance to raised humanlikes", "showUndeadPawnChangeDesc", ref s.changeUndeadPawnAppearance, x, iw, ref cy, q);
                DrawCheckbox("showUndeadAnimalChange", "Apply undead visual appearance to raised animals", "showUndeadAnimalChangeDesc", ref s.changeUndeadAnimalAppearance, x, iw, ref cy, q);

                if (MatchesFilter(q, Tr("TM_DisplayOptions", "Display Options"), "cloak", "clothing", "depth"))
                {
                    Rect btn = new Rect(x + 2f, cy + 2f, Mathf.Min(340f, iw - 4f), 28f);
                    if (Widgets.ButtonText(btn, Tr("TM_Settings_OpenAdvancedDisplay", "Advanced Clothing & Cloak Depth Offsets...")))
                        Find.WindowStack?.Add(new DisplayOptionsWindow());
                    TooltipHandler.TipRegion(btn, Tr("TM_AlterClothingDepthDesc", "Opens detailed layer depth offset controls for cloaks and multi-layer apparel."));
                    cy += 34f;
                }
            });

            DrawCard("vis_notif", "TM_SettingsSub_Notifications", "Alerts & Update Notifications",
                "TM_SettingsSub_NotificationsHint", "Toggle level-up popups, Grimoire milestone alerts, tactical alerts, and Workshop update checks.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("showLevelUpMessage", "Show level-up notification messages", "TM_Tip_ShowLevelUpMessage", ref s.showLevelUpMessage, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowGrimoireMilestoneAlert", "Show 'Grimoire progression ready' alert (unspent points / stage trials)", "TM_ShowGrimoireMilestoneAlertDesc", ref s.showGrimoireMilestoneAlert, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowTacticalStatusAlerts", "Show Golem critical, Undead mana deficit & Portal charge alerts", "TM_ShowTacticalStatusAlertsDesc", ref s.showTacticalStatusAlerts, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowWorkshopUpdateNotifications", "Show Steam Workshop mod update notifications (Main Menu & quiet in-game alert)", "TM_ShowWorkshopUpdateNotificationsDesc", ref s.showWorkshopUpdateNotifications, x, iw, ref cy, q);
            });
        }

        private static void DrawResourceBarColorsGrid(Settings s, float x, float iw, ref float cy, string q)
        {
            var items = new (string key, string fallback, string keywords, Color cur, Color def, Action<Color> set)[]
            {
                ("TM_ResColor_Mana", "Mana", "mana mp мана", s.resourceColorMana, Hud.TMResourcePalette.DefaultMana, c => s.resourceColorMana = c),
                ("TM_ResColor_Stamina", "Stamina", "stamina sp выносливость стамина", s.resourceColorStamina, Hud.TMResourcePalette.DefaultStamina, c => s.resourceColorStamina = c),
                ("TM_ResColor_Spirit", "Spirit", "spirit дух", s.resourceColorSpirit, Hud.TMResourcePalette.DefaultSpirit, c => s.resourceColorSpirit = c),
                ("TM_ResColor_Psionic", "Psionic", "psionic psi псионика", s.resourceColorPsionic, Hud.TMResourcePalette.DefaultPsionic, c => s.resourceColorPsionic = c),
                ("TM_ResColor_Hate", "Hate", "hate ненависть death knight", s.resourceColorHate, Hud.TMResourcePalette.DefaultHate, c => s.resourceColorHate = c),
                ("TM_ResColor_Blood", "Blood", "blood кровь", s.resourceColorBlood, Hud.TMResourcePalette.DefaultBlood, c => s.resourceColorBlood = c),
                ("TM_ResColor_Chi", "Ch'i", "chi ци monk", s.resourceColorChi, Hud.TMResourcePalette.DefaultChi, c => s.resourceColorChi = c),
                ("TM_ResColor_Light", "Light", "light свет brightmage", s.resourceColorLight, Hud.TMResourcePalette.DefaultLight, c => s.resourceColorLight = c),
                ("TM_ResColor_SpiritOfLight", "Spirit of Light", "spirit of light дух света", s.resourceColorSpiritOfLight, Hud.TMResourcePalette.DefaultSpiritOfLight, c => s.resourceColorSpiritOfLight = c),
                ("TM_ResColor_Herbs", "Herbs", "herbs травы apothecary", s.resourceColorHerbs, Hud.TMResourcePalette.DefaultHerbs, c => s.resourceColorHerbs = c),
                ("TM_ResColor_Necrotic", "Necrotic", "necrotic некротик necro", s.resourceColorNecrotic, Hud.TMResourcePalette.DefaultNecrotic, c => s.resourceColorNecrotic = c)
            };

            string tipCommon = TrTip("TM_ResColor_Tip", "Click the color bar or button to choose a custom RGB / hex color. Changes apply immediately.");
            string editText = Tr("TM_ResColor_Edit", "Edit");
            string resetText = Tr("TM_ResColor_Reset", "Reset");
            const float colGap = 12f;
            float colW = (iw - colGap) * 0.5f;
            float rowH = 30f;

            var visible = new List<(string key, string fallback, string keywords, Color cur, Color def, Action<Color> set)>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                string label = Tr(items[i].key, items[i].fallback);
                if (MatchesFilter(q, label, items[i].keywords, "color", "bar", "цвет", "полоск", "resource", "ресурс"))
                    visible.Add(items[i]);
            }

            for (int i = 0; i < visible.Count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                var item = visible[i];
                string label = Tr(item.key, item.fallback);
                float rx = x + col * (colW + colGap);
                float ry = cy + row * (rowH + 4f);
                Rect cellRect = new Rect(rx, ry, colW, rowH);
                Widgets.DrawBoxSolid(cellRect, new Color(1f, 1f, 1f, 0.03f));

                Rect swatchRect = new Rect(rx + 4f, ry + 5f, 44f, 20f);
                Widgets.DrawBoxSolid(swatchRect, Hud.TMResourcePalette.BarBackground);
                Widgets.DrawBoxSolid(new Rect(swatchRect.x + 2f, swatchRect.y + 2f, swatchRect.width - 4f, swatchRect.height - 4f),
                    Settings.ClampResourceColor(item.cur, item.def));
                Widgets.DrawBox(swatchRect, 1);

                bool isCustom = Settings.ColorToHex(item.cur) != Settings.ColorToHex(item.def);
                float resetW = 54f;
                float editW = 52f;
                float labelW = Mathf.Max(60f, colW - 56f - editW - resetW - 14f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(rx + 54f, ry + 2f, labelW, 26f), label);
                Text.Anchor = TextAnchor.UpperLeft;

                Rect editRect = new Rect(cellRect.xMax - resetW - editW - 8f, ry + 3f, editW, 24f);
                Rect resetRect = new Rect(cellRect.xMax - resetW - 4f, ry + 3f, resetW, 24f);
                if (Widgets.ButtonInvisible(swatchRect) || Widgets.ButtonText(editRect, editText))
                {
                    Find.WindowStack?.Add(new Dialog_ResourceColorPicker(label, item.cur, item.def, item.set));
                }
                if (isCustom)
                {
                    if (Widgets.ButtonText(resetRect, resetText))
                        item.set(item.def);
                }
                else
                {
                    GUI.color = new Color(0.55f, 0.58f, 0.64f, 0.5f);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(resetRect, "—");
                    Text.Anchor = TextAnchor.UpperLeft;
                    GUI.color = Color.white;
                }
                TooltipHandler.TipRegion(swatchRect, tipCommon + " (" + Settings.ColorToHex(item.cur) + ")");
            }

            if (visible.Count > 0)
            {
                int rows = (visible.Count + 1) / 2;
                cy += rows * (rowH + 4f) + 4f;
            }

            if (MatchesFilter(q, Tr("TM_ResColor_ResetAll", "Reset All Bar Colors"), "color", "reset", "цвет", "сброс"))
            {
                Rect resetAllBtn = new Rect(x + 2f, cy, Mathf.Min(230f, iw - 4f), 26f);
                if (Widgets.ButtonText(resetAllBtn, Tr("TM_ResColor_ResetAll", "Reset All Bar Colors")))
                    s.ResetResourceBarColors();
                cy += 30f;
            }
        }

        // ==================== TAB 5: CLASSES ====================
        private static void DrawClassesSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_Classes", "Classes"), w, ref y);

            if (string.IsNullOrEmpty(q))
            {
                float btnW = Mathf.Min(220f, (w - 16f) / 3f);
                if (Widgets.ButtonText(new Rect(2f, y, btnW, 26f), Tr("TM_Settings_EnableAllClasses", "Enable All Classes")))
                    SetAllClasses(s, true);
                if (Widgets.ButtonText(new Rect(8f + btnW, y, btnW, 26f), Tr("TM_Settings_DisableAllClasses", "Disable All Classes")))
                    SetAllClasses(s, false);
                if (Widgets.ButtonText(new Rect(14f + btnW * 2f, y, btnW, 26f), Tr("TM_ClassOptions", "Classic Matrix Window...")))
                    Find.WindowStack?.Add(new ClassOptionsWindow());
                y += 34f;
            }

            DrawClassGridCard("cls_magic", "TM_SettingsSub_ClassesMagic", "Magic Classes",
                "TM_SettingsSub_ClassesMagicHint", "Disabling a class prevents it from spawning naturally on new pawns or events.",
                w, ref y, q, new List<(string, Func<bool>, Action<bool>)>
                {
                    (TraitLabel(TorannMagicDefOf.Arcanist, "Arcanist"), () => s.Arcanist, v => s.Arcanist = v),
                    (TraitLabel(TorannMagicDefOf.InnerFire, "Fire Mage"), () => s.FireMage, v => s.FireMage = v),
                    (TraitLabel(TorannMagicDefOf.HeartOfFrost, "Ice Mage"), () => s.IceMage, v => s.IceMage = v),
                    (TraitLabel(TorannMagicDefOf.StormBorn, "Lightning Mage"), () => s.LitMage, v => s.LitMage = v),
                    (TraitLabel(TorannMagicDefOf.Geomancer, "Geomancer"), () => s.Geomancer, v => s.Geomancer = v),
                    (TraitLabel(TorannMagicDefOf.Druid, "Druid"), () => s.Druid, v => s.Druid = v),
                    (TraitLabel(TorannMagicDefOf.Paladin, "Paladin"), () => s.Paladin, v => s.Paladin = v),
                    (TraitLabel(TorannMagicDefOf.Priest, "Priest"), () => s.Priest, v => s.Priest = v),
                    (TraitLabel(TorannMagicDefOf.TM_Bard, "Bard"), () => s.Bard, v => s.Bard = v),
                    (TraitLabel(TorannMagicDefOf.Summoner, "Summoner"), () => s.Summoner, v => s.Summoner = v),
                    (TraitLabel(TorannMagicDefOf.Necromancer, "Necromancer"), () => s.Necromancer, v => s.Necromancer = v),
                    (TraitLabel(TorannMagicDefOf.Technomancer, "Technomancer"), () => s.Technomancer, v => s.Technomancer = v),
                    (TraitLabel(TorannMagicDefOf.Warlock, "Warlock / Succubus"), () => s.Demonkin, v => s.Demonkin = v),
                    (TraitLabel(TorannMagicDefOf.BloodMage, "Blood Mage"), () => s.BloodMage, v => s.BloodMage = v),
                    (TraitLabel(TorannMagicDefOf.Enchanter, "Enchanter"), () => s.Enchanter, v => s.Enchanter = v),
                    (TraitLabel(TorannMagicDefOf.Chronomancer, "Chronomancer"), () => s.Chronomancer, v => s.Chronomancer = v),
                    (TraitLabel(TorannMagicDefOf.ChaosMage, "Chaos Mage"), () => s.ChaosMage, v => s.ChaosMage = v),
                    (TraitLabel(TorannMagicDefOf.TM_Wanderer, "Wanderer"), () => s.Wanderer, v => s.Wanderer = v),
                    (TraitLabel(TorannMagicDefOf.TM_Brightmage, "Brightmage"), () => s.Brightmage, v => s.Brightmage = v),
                    (TraitLabel(TorannMagicDefOf.TM_Shaman, "Shaman"), () => s.Shaman, v => s.Shaman = v),
                    (TraitLabel(TorannMagicDefOf.TM_Golemancer, "Golemancer"), () => s.Golemancer, v => s.Golemancer = v),
                    (TraitLabel(TorannMagicDefOf.TM_Empath, "Empath"), () => s.Empath, v => s.Empath = v),
                    (TraitLabel(TorannMagicDefOf.TM_WeatherMage, "Weather Mage"), () => s.WeatherMage, v => s.WeatherMage = v),
                });

            DrawClassGridCard("cls_might", "TM_SettingsSub_ClassesMight", "Martial / Might Classes",
                "TM_SettingsSub_ClassesMightHint", "Disabling a class prevents it from spawning naturally on new pawns or events.",
                w, ref y, q, new List<(string, Func<bool>, Action<bool>)>
                {
                    (TraitLabel(TorannMagicDefOf.Gladiator, "Gladiator"), () => s.Gladiator, v => s.Gladiator = v),
                    (TraitLabel(TorannMagicDefOf.Bladedancer, "Bladedancer"), () => s.Bladedancer, v => s.Bladedancer = v),
                    (TraitLabel(TorannMagicDefOf.TM_Sniper, "Sniper"), () => s.Sniper, v => s.Sniper = v),
                    (TraitLabel(TorannMagicDefOf.Ranger, "Ranger"), () => s.Ranger, v => s.Ranger = v),
                    (TraitLabel(TorannMagicDefOf.Faceless, "Faceless"), () => s.Faceless, v => s.Faceless = v),
                    (TraitLabel(TorannMagicDefOf.TM_Psionic, "Psionic"), () => s.Psionic, v => s.Psionic = v),
                    (TraitLabel(TorannMagicDefOf.DeathKnight, "Death Knight"), () => s.DeathKnight, v => s.DeathKnight = v),
                    (TraitLabel(TorannMagicDefOf.TM_Monk, "Monk"), () => s.Monk, v => s.Monk = v),
                    (TraitLabel(TorannMagicDefOf.TM_Wayfarer, "Wayfarer"), () => s.Wayfarer, v => s.Wayfarer = v),
                    (TraitLabel(TorannMagicDefOf.TM_Commander, "Commander"), () => s.Commander, v => s.Commander = v),
                    (TraitLabel(TorannMagicDefOf.TM_SuperSoldier, "Super Soldier"), () => s.SuperSoldier, v => s.SuperSoldier = v),
                    ("Shadow", () => s.Shadow, v => s.Shadow = v),
                    (TraitLabel(TorannMagicDefOf.TM_Apothecary, "Apothecary"), () => s.Apothecary, v => s.Apothecary = v),
                });

            DrawClassGridCard("cls_traits", "TM_SettingsSub_ClassesTraits", "Supporting Bloodlines & Traits",
                "TM_SettingsSub_ClassesTraitsHint", "Passive arcane and physical traits that boost or modify class pawns.",
                w, ref y, q, new List<(string, Func<bool>, Action<bool>)>
                {
                    (TraitLabel(TorannMagicDefOf.TM_ArcaneConduitTD, "Arcane Conduit"), () => s.ArcaneConduit, v => s.ArcaneConduit = v),
                    (TraitLabel(TorannMagicDefOf.TM_ManaWellTD, "Mana Well"), () => s.ManaWell, v => s.ManaWell = v),
                    (TraitLabel(TorannMagicDefOf.TM_BoundlessTD, "Boundless"), () => s.Boundless, v => s.Boundless = v),
                    (TraitLabel(TorannMagicDefOf.TM_EnlightenedTD, "Enlightened"), () => s.Enlightened, v => s.Enlightened = v),
                    (TraitLabel(TorannMagicDefOf.TM_CursedTD, "Cursed"), () => s.Cursed, v => s.Cursed = v),
                    (TraitLabel(TorannMagicDefOf.TM_FaeBloodTD, "Fae Blood"), () => s.FaeBlood, v => s.FaeBlood = v),
                    (TraitLabel(TorannMagicDefOf.TM_GiantsBloodTD, "Giant's Blood"), () => s.GiantsBlood, v => s.GiantsBlood = v),
                });

            if (s.CustomClass != null && s.CustomClass.Count > 0)
            {
                var customItems = new List<(string, Func<bool>, Action<bool>)>();
                foreach (var key in new List<string>(s.CustomClass.Keys))
                {
                    string k = key;
                    customItems.Add((k, () => s.CustomClass.TryGetValue(k, out bool en) ? en : true, v => s.CustomClass[k] = v));
                }
                DrawClassGridCard("cls_custom", "TM_SettingsSub_ClassesCustom", "Custom & Addon Classes",
                    "TM_SettingsSub_ClassesCustomHint", "Additional classes registered by expansion mods or custom definitions.",
                    w, ref y, q, customItems);
            }
        }

        private static void DrawClassGridCard(string cardId, string titleKey, string titleFb, string hintKey, string hintFb,
            float w, ref float y, string q, List<(string label, Func<bool> getter, Action<bool> setter)> items)
        {
            DrawCard(cardId, titleKey, titleFb, hintKey, hintFb, w, ref y, q, (float x, float iw, ref float cy) =>
            {
                float colW = (iw - 14f) * 0.5f;
                int col = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    var (label, getter, setter) = items[i];
                    if (!MatchesFilter(q, label, "class", titleFb)) continue;
                    Rect cell = new Rect(x + col * (colW + 14f), cy, colW, 25f);
                    if (Mouse.IsOver(cell)) Widgets.DrawHighlight(cell);
                    bool cur = getter();
                    bool next = cur;
                    Widgets.CheckboxLabeled(cell, label, ref next);
                    if (next != cur)
                    {
                        setter(next);
                        TM_Data.ResetCaches();
                    }
                    col++;
                    if (col >= 2)
                    {
                        col = 0;
                        cy += 26f;
                    }
                }
                if (col > 0) cy += 26f;
            });
        }

        // ==================== TAB 6: WORLD, EVENTS & GOLEMS ====================
        private static void DrawWorldEventsAndGolemsSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_WorldEvents", "World & Events"), w, ref y);

            DrawCard("evt_spawn", "TM_SettingsSub_SpawnRates", "Class Spawn Multipliers",
                "TM_SettingsSub_SpawnRatesHint", "Multiplies how often gifted/trained mages, fighters, and supporting bloodlines appear on generated pawns.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                s.baseMageChance = DrawSlider("baseMageChance", "Gifted (base mage) spawn multiplier:", s.baseMageChance.ToString("0.00"), "TM_Tip_BaseMageChance",
                    s.baseMageChance, 0f, 5f, "0", "5", 0.05f, x, iw, ref cy, q);
                s.baseFighterChance = DrawSlider("baseFighterChance", "Physical Prodigy (base fighter) spawn multiplier:", s.baseFighterChance.ToString("0.00"), "TM_Tip_BaseFighterChance",
                    s.baseFighterChance, 0f, 5f, "0", "5", 0.05f, x, iw, ref cy, q);
                s.advMageChance = DrawSlider("advMageChance", "Trained Mage spawn multiplier:", s.advMageChance.ToString("0.00"), "TM_Tip_AdvMageChance",
                    s.advMageChance, 0f, 5f, "0", "5", 0.05f, x, iw, ref cy, q);
                s.advFighterChance = DrawSlider("advFighterChance", "Trained Fighter spawn multiplier:", s.advFighterChance.ToString("0.00"), "TM_Tip_AdvFighterChance",
                    s.advFighterChance, 0f, 5f, "0", "5", 0.05f, x, iw, ref cy, q);
                s.supportTraitChance = DrawSlider("supportTraitChance", "Supporting magical bloodline trait chance:", s.supportTraitChance.ToString("0.00"), "TM_Tip_SupportTraitChance",
                    s.supportTraitChance, 0f, 1f, "0", "1", 0.01f, x, iw, ref cy, q);
            });

            DrawCard("evt_inc", "TM_SettingsSub_Incidents", "Major World Incidents",
                "TM_SettingsSub_IncidentsHint", "Sets challenge level (0 = disabled, 3 = hardest) for Elemental Rift, Wandering Lich, and Demon Assault events.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                s.riftChallenge = DrawSlider("riftChallenge", "Elemental Rift incident challenge (0 = disabled):", ChallengeLabel(s.riftChallenge), "TM_Tip_RiftChallenge",
                    s.riftChallenge, 0f, 3f, "0", "3", 1f, x, iw, ref cy, q);
                s.wanderingLichChallenge = DrawSlider("lichChallenge", "Wandering Lich incident challenge (0 = disabled):", ChallengeLabel(s.wanderingLichChallenge), "TM_Tip_LichChallenge",
                    s.wanderingLichChallenge, 0f, 3f, "0", "3", 1f, x, iw, ref cy, q);
                s.demonAssaultChallenge = DrawSlider("demonChallenge", "Demon Assault incident challenge (0 = disabled):", ChallengeLabel(s.demonAssaultChallenge), "TM_Tip_DemonChallenge",
                    s.demonAssaultChallenge, 0f, 3f, "0", "3", 1f, x, iw, ref cy, q);
            });

            DrawCard("evt_ret", "TM_SettingsSub_DeathRetaliation", "Death Retaliation",
                "TM_SettingsSub_DeathRetaliationHint", "Controls downed hostile mages/fighters preparing a final blast or curse before death.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_DeathRetaliationIsLethal", "Downed enemy mage Death Retaliation is lethal", "TM_DeathRetaliationIsLethalDesc", ref s.deathRetaliationIsLethal, x, iw, ref cy, q);
                s.deathRetaliationChance = DrawSlider("TM_DeathRetaliationChance", "Death Retaliation trigger chance:", s.deathRetaliationChance.ToString("P0"), "TM_DeathRetaliationChanceDesc",
                    s.deathRetaliationChance, 0f, 1f, "0%", "100%", 0.01f, x, iw, ref cy, q);
                s.deathRetaliationDelayFactor = DrawSlider("TM_DeathRetaliationDelay", "Death Retaliation countdown delay:", s.deathRetaliationDelayFactor.ToString("P0"), "TM_DeathRetaliationDelayDesc",
                    s.deathRetaliationDelayFactor, 0.1f, 4f, "10%", "400%", 0.05f, x, iw, ref cy, q);
                s.deathExplosionRadius = DrawSlider("TM_DeathRetaliationRadius", "Death Retaliation blast radius:", $"{s.deathExplosionRadius:0.0}", "TM_Tip_DeathRetaliationRadius",
                    s.deathExplosionRadius, 1f, 10f, "1", "10", 0.5f, x, iw, ref cy, q);
            });

            DrawCard("evt_golem", "TM_SettingsSub_Golems", "Golems & Colonist Bar",
                "TM_SettingsSub_GolemsHint", "Controls Golem screen shake and Colonist Bar visibility for dormant frames and active Golems.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                DrawCheckbox("TM_GolemScreenShake", "Enable Golem footstep & impact screen shake", "TM_Tip_GolemScreenShake", ref s.golemScreenShake, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowDormantFrames", "Show dormant Golem frames on Colonist Bar", "TM_Tip_ShowDormantFrames", ref s.showDormantFrames, x, iw, ref cy, q);
                DrawCheckbox("TM_ShowGolemsOnColonistBar", "Show active Golems on Colonist Bar", "TM_Tip_ShowGolemsOnColonistBar", ref s.showGolemsOnColonistBar, x, iw, ref cy, q);
                bool prevHideUndead = s.hideUndeadOnColonistBar;
                DrawCheckbox("TM_HideUndeadOnColonistBar", "Hide raised Undead from Colonist Bar", "TM_Tip_HideUndeadOnColonistBar", ref s.hideUndeadOnColonistBar, x, iw, ref cy, q);
                if (s.hideUndeadOnColonistBar != prevHideUndead)
                {
                    Find.ColonistBar?.MarkColonistsDirty();
                }
            });

            DrawExtendedGolemCards(s, w, ref y, q);

            DrawCard("evt_win", "TM_SettingsSub_AdvancedWindows", "Advanced Matrix Editors",
                "TM_SettingsSub_AdvancedWindowsHint", "Open specialized windows for faction weights, modded faction tech overrides, and Golem tuning.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                float btnW = Mathf.Min(380f, iw);
                if (MatchesFilter(q, Tr("TM_FactionOptions", "Faction Options"), "faction", "weights", "shaman", "tribe"))
                {
                    Rect r1 = new Rect(x, cy, btnW, 30f);
                    if (Widgets.ButtonText(r1, Tr("TM_FactionOptions", "Faction Class Multipliers & Per-Class Weights...")))
                        Find.WindowStack?.Add(new FactionOptionsWindow());
                    TooltipHandler.TipRegion(r1, TrTip("TM_FactionOptionsDesc", "Configure per-faction spawn multipliers and individual class weights."));
                    cy += 36f;
                }
                if (MatchesFilter(q, Tr("TM_ModFactionOptions", "Modded Faction Tech Levels"), "faction", "tech"))
                {
                    Rect r2 = new Rect(x, cy, btnW, 30f);
                    if (Widgets.ButtonText(r2, Tr("TM_ModFactionOptions", "Modded Faction Tech-Level Overrides...")))
                        Find.WindowStack?.Add(new ModFactionTechOptionsWindow());
                    TooltipHandler.TipRegion(r2, TrTip("TM_ModFactionOptionsDesc", "Override how RWoM adapts armor/weapons for modded factions."));
                    cy += 36f;
                }
                DrawCheckbox("TM_MechaGolemMedievalResearch", "Mecha golem research at Medieval tech level (needs restart)", "TM_MechaGolemMedievalResearchDesc",
                    ref s.mechaGolemMedievalResearch, x, iw, ref cy, q);
                if (MatchesFilter(q, Tr("TM_GolemOptions", "Golem Options"), "golem"))
                {
                    Rect r3 = new Rect(x, cy, btnW, 30f);
                    if (Widgets.ButtonText(r3, Tr("TM_GolemOptions", "Golem Options Window...")))
                        Find.WindowStack?.Add(new GolemOptionsWindow());
                    TooltipHandler.TipRegion(r3, TrTip("TM_GolemOptionsDesc", "Open detailed Golem behavior and stats settings."));
                    cy += 36f;
                }
            });
        }

        // ==================== TAB 7: HOTKEYS ====================
        private sealed class TM_Dialog_DefineBinding : Dialog_DefineBinding
        {
            public TM_Dialog_DefineBinding(KeyPrefsData keyPrefsData, KeyBindingDef keyDef, KeyPrefs.BindingSlot slot)
                : base(keyPrefsData, keyDef, slot)
            {
            }

            public override void PostClose()
            {
                base.PostClose();
                try { KeyPrefs.Save(); } catch { }
            }
        }

        private static readonly (string defName, string fallbackLabel, string tipKey)[] UiHotkeys =
        {
            ("TM_Key_ToggleAetherOverlay", "Toggle Mana Flow overlay (Map & World)", "TM_ToggleLocalManaFlowTooltip"),
            ("TM_Key_CycleAetherSubMode", "Cycle Mana Flow overlay mode (Flow / Impurities / Ducts)", "TM_CycleAetherSubModeHotkeyDesc"),
            ("TM_Key_OpenGrimoire", "Open Grimoire", null),
            ("TM_Key_OpenColonyAtlas", "Toggle Colony Atlas", null),
            ("TM_Key_CycleLoadout", "Cycle Ability Bar loadout", null),
        };

        private static readonly (string defName, string fallbackLabel, string tipKey)[] SlotHotkeys =
        {
            ("TM_Key_AbilitySlot1", "Ability slot 1", null),
            ("TM_Key_AbilitySlot2", "Ability slot 2", null),
            ("TM_Key_AbilitySlot3", "Ability slot 3", null),
            ("TM_Key_AbilitySlot4", "Ability slot 4", null),
            ("TM_Key_AbilitySlot5", "Ability slot 5", null),
            ("TM_Key_AbilitySlot6", "Ability slot 6", null),
            ("TM_Key_AbilitySlot7", "Ability slot 7", null),
            ("TM_Key_AbilitySlot8", "Ability slot 8", null),
            ("TM_Key_AbilitySlot9", "Ability slot 9", null),
            ("TM_Key_AbilitySlot10", "Ability slot 10", null)
        };

        private static void DrawHotkeysSection(float w, ref float y, string q, bool showHeader)
        {
            AetherFlow.AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();
            if (showHeader) DrawTabHeader(Tr("TM_SettingsTab_Hotkeys", "Hotkeys"), w, ref y);

            if (string.IsNullOrEmpty(q))
            {
                GUI.color = SubHintColor;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(4f, y, w - 220f, 26f),
                    Tr("TM_Settings_HotkeysHint", "Click a key slot to rebind, right-click or press × to clear, or ↺ to restore its default."));
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;

                if (Widgets.ButtonText(new Rect(w - 210f, y, 206f, 26f), Tr("TM_Settings_ResetAllHotkeys", "Reset RWoM Hotkeys")))
                    ResetAllRwomHotkeysToDefault();
                y += 32f;
            }

            DrawCard("hk_ui", "TM_SettingsSub_HotkeysUi", "Interface & Overlays",
                "TM_SettingsSub_HotkeysUiHint", "Shortcuts for opening the Grimoire, Colony Atlas, Aether Flow overlay, and ability bar loadouts.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                for (int i = 0; i < UiHotkeys.Length; i++)
                    DrawKeyBindingRow(UiHotkeys[i].defName, UiHotkeys[i].fallbackLabel, UiHotkeys[i].tipKey, x, iw, ref cy, q);
            });

            DrawCard("hk_slots", "TM_SettingsSub_HotkeysSlots", "Ability Bar Slots",
                "TM_SettingsSub_HotkeysSlotsHint", "Quick-cast bindings for the first ten slots of the selected pawn's ability bar.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                for (int i = 0; i < SlotHotkeys.Length; i++)
                    DrawKeyBindingRow(SlotHotkeys[i].defName, SlotHotkeys[i].fallbackLabel, SlotHotkeys[i].tipKey, x, iw, ref cy, q);
            });
        }

        private static void ResetAllRwomHotkeysToDefault()
        {
            var prefs = KeyPrefs.KeyPrefsData;
            if (prefs?.keyPrefs == null) return;
            foreach (var hk in UiHotkeys) ResetSingleHotkey(prefs, hk.defName);
            foreach (var hk in SlotHotkeys) ResetSingleHotkey(prefs, hk.defName);
            try { KeyPrefs.Save(); } catch { }
        }

        private static void ResetSingleHotkey(KeyPrefsData prefs, string defName)
        {
            KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(defName);
            if (kb == null) return;
            EnsureKeyPrefEntry(prefs, kb);
            prefs.SetBinding(kb, KeyPrefs.BindingSlot.A, kb.defaultKeyCodeA);
            prefs.SetBinding(kb, KeyPrefs.BindingSlot.B, kb.defaultKeyCodeB);
        }

        private static void EnsureKeyPrefEntry(KeyPrefsData prefs, KeyBindingDef kb)
        {
            if (prefs?.keyPrefs != null && kb != null && !prefs.keyPrefs.ContainsKey(kb))
                prefs.keyPrefs[kb] = new KeyBindingData(kb.defaultKeyCodeA, kb.defaultKeyCodeB);
        }

        private static void DrawKeyBindingRow(string defName, string fallbackLabel, string tipKey, float x, float w, ref float y, string q)
        {
            KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(defName);
            if (kb == null) return;

            string label = !string.IsNullOrEmpty(kb.label) ? kb.LabelCap.ToString() : fallbackLabel;
            string tip = TrTip(tipKey, fallbackLabel);

            var prefs = KeyPrefs.KeyPrefsData;
            EnsureKeyPrefEntry(prefs, kb);
            KeyCode keyA = prefs != null ? prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.A) : kb.defaultKeyCodeA;
            KeyCode keyB = prefs != null ? prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.B) : kb.defaultKeyCodeB;

            string keyAText = keyA == KeyCode.None ? Tr("TM_Hotkey_None", "None") : keyA.ToStringReadable();
            string keyBText = keyB == KeyCode.None ? Tr("TM_Hotkey_None", "None") : keyB.ToStringReadable();

            if (!MatchesFilter(q, label, fallbackLabel, tip, defName, keyAText, keyBText, "hotkey", "keybind", "клавиш", "бинды", "кнопк"))
                return;

            Rect row = new Rect(x, y, w, 28f);
            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
            if (!string.IsNullOrEmpty(tip)) TooltipHandler.TipRegion(row, tip);

            const float slotW = 112f;
            const float smallBtnW = 28f;
            float controlsW = slotW * 2f + smallBtnW * 2f + 14f;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + 2f, row.y, Mathf.Max(120f, row.width - controlsW - 8f), row.height), label);
            Text.Anchor = TextAnchor.UpperLeft;

            float bx = row.xMax - controlsW;
            DrawKeySlotButton(new Rect(bx, row.y + 1f, slotW, 26f), prefs, kb, KeyPrefs.BindingSlot.A, keyA, keyAText);
            bx += slotW + 4f;
            DrawKeySlotButton(new Rect(bx, row.y + 1f, slotW, 26f), prefs, kb, KeyPrefs.BindingSlot.B, keyB, keyBText);

            bx += slotW + 4f;
            Rect clearRect = new Rect(bx, row.y + 1f, smallBtnW, 26f);
            TooltipHandler.TipRegion(clearRect, Tr("TM_Hotkey_ClearTip", "Clear binding"));
            if (Widgets.ButtonText(clearRect, "×") && prefs != null)
            {
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.A, KeyCode.None);
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.B, KeyCode.None);
                try { KeyPrefs.Save(); } catch { }
            }

            bx += smallBtnW + 3f;
            Rect resetRect = new Rect(bx, row.y + 1f, smallBtnW, 26f);
            TooltipHandler.TipRegion(resetRect, Tr("TM_Hotkey_ResetTip", "Restore default key"));
            if (Widgets.ButtonText(resetRect, "↺") && prefs != null)
            {
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.A, kb.defaultKeyCodeA);
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.B, kb.defaultKeyCodeB);
                try { KeyPrefs.Save(); } catch { }
            }

            y += 30f;
        }

        private static void DrawKeySlotButton(Rect rect, KeyPrefsData prefs, KeyBindingDef kb, KeyPrefs.BindingSlot slot, KeyCode curKey, string label)
        {
            if (prefs == null)
            {
                Widgets.ButtonText(rect, label, active: false);
                return;
            }
            if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 1 && Mouse.IsOver(rect))
            {
                prefs.SetBinding(kb, slot, KeyCode.None);
                try { KeyPrefs.Save(); } catch { }
                Event.current.Use();
                return;
            }
            Color prev = GUI.color;
            if (curKey == KeyCode.None) GUI.color = new Color(0.68f, 0.70f, 0.76f);
            if (Widgets.ButtonText(rect, label))
                Find.WindowStack?.Add(new TM_Dialog_DefineBinding(prefs, kb, slot));
            GUI.color = prev;
        }

        private static string TraitLabel(RimWorld.TraitDef def, string fallback)
        {
            if (def?.degreeDatas != null && def.degreeDatas.Count > 0 && !string.IsNullOrEmpty(def.degreeDatas[0].label))
                return def.degreeDatas[0].label.CapitalizeFirst();
            return fallback;
        }

        private static string ChallengeLabel(float val)
        {
            if (val <= 0f) return "0 (Off)";
            if (val <= 1f) return "1 (Easy)";
            if (val <= 2f) return "2 (Normal)";
            return "3 (Hard)";
        }

        private static void SetAllClasses(Settings s, bool enabled)
        {
            s.Arcanist = s.FireMage = s.IceMage = s.LitMage = s.Geomancer = s.Druid = s.Paladin = s.Priest = s.Bard =
                s.Summoner = s.Necromancer = s.Technomancer = s.Demonkin = s.BloodMage = s.Enchanter = s.Chronomancer =
                s.ChaosMage = s.Wanderer = s.Brightmage = s.Shaman = s.Golemancer = s.Empath = s.WeatherMage = enabled;
            s.Gladiator = s.Bladedancer = s.Sniper = s.Ranger = s.Faceless = s.Psionic = s.DeathKnight = s.Monk =
                s.Wayfarer = s.Commander = s.SuperSoldier = s.Shadow = s.Apothecary = enabled;
            s.ArcaneConduit = s.ManaWell = s.Boundless = s.Enlightened = s.Cursed = s.FaeBlood = s.GiantsBlood = enabled;
            if (s.CustomClass != null)
            {
                foreach (var k in new List<string>(s.CustomClass.Keys))
                    s.CustomClass[k] = enabled;
            }
            TM_Data.ResetCaches();
        }

        public static void ApplyDefaultPreset(Settings s)
        {
            s.extended = new ExtendedSettings();
            s.xpMultiplier = 1f;
            s.abilityCooldownMultiplier = 1f;
            s.combatAbilityCooldownMultiplier = 0.50f;
            s.abilityWarmupMultiplier = 1f;
            s.needMultiplier = 1f;
            s.deathExplosionRadius = 3f;
            s.deathExplosionMin = 20;
            s.deathExplosionMax = 50;
            s.AICasting = true;
            s.AIHardMode = false;
            s.baseMageChance = 1f;
            s.baseFighterChance = 1f;
            s.advMageChance = 0.5f;
            s.advFighterChance = 0.5f;
            s.supportTraitChance = 0.1f;
            s.magicyteChance = 0.005f;
            s.guaranteeStartingMagicyteVein = true;
            s.AIAggressiveCasting = true;
            s.paracyteSoftCap = 50f;
            s.undeadUpkeepMultiplier = 1f;
            s.paracyteMagesCount = true;
            s.riftChallenge = 1f;
            s.wanderingLichChallenge = 1f;
            s.demonAssaultChallenge = 1f;
            s.autocastAnimals = false;
            s.unrestrictedWeaponCopy = false;
            s.deathRetaliationIsLethal = true;
            s.deathRetaliationChance = 1f;
            s.deathRetaliationDelayFactor = 1f;
            s.autocastEnabled = true;
            s.autocastMinThreshold = 0.7f;
            s.autocastCombatMinThreshold = 0.2f;
            s.autocastEvaluationFrequency = 180;
            s.hardModeHealing = false;
            s.atlasWidthFactor = 1f;
            s.animaMeditationMotes = AnimaMeditationMoteMode.Everyone;
            s.vfxQualityTier = VfxQualityTier.Ultra;
            s.vfxIntensity = 0.85f;
            s.showWarmupTelegraph = true;
            s.showAvatarAndGroundVfx = true;
            s.showEnhancedGizmoFrames = true;
            s.useClassicAbilityIcons = false;
            TMAbilityIconTheme.ApplyActiveTheme();
            s.enableElementalReactions = true;
            s.enableAetherFlow = true;
            s.enableColonyAtlas = true;
            s.alwaysShowColonyAtlasTab = false;
            s.enableStuffArcaneResistance = true;
            s.enableUndeadSlotLimit = true;
            s.enableRWoMStoryline = true;
            s.medievalAtlasRecipes = false;
            ColonyAtlas.ColonyAtlasRecipeUtility.ApplyRecipeMode(false);
            if (s == Settings.Instance)
                AetherFlow.AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
            s.autoShowAetherOverlayOnBuild = true;
            s.hardcoreAetherConservation = false;
            s.aetherViscosity = 1.0f;
            s.undeadAetherCoverageShare = 0.50f;
            s.undeadAetherDrainMultiplier = 1.0f;
            s.treeOfKnowledgeAetherDrainMultiplier = 1.0f;
            s.treeOfKnowledgeWitherOnStarvation = true;
            s.wildManaBloomMaxPerMap = 8;
            s.wildManaBloomMinSpacing = 14;
            s.wildManaBloomMinFullSpacing = 11;
            s.showGrimoireMilestoneAlert = true;
            s.showTacticalStatusAlerts = true;
            s.showWorkshopUpdateNotifications = true;
            s.maxClassesPerPawn = 2;
            s.ignoreColonyStageCapForEnemies = false;
            s.enemyRaidMulticlass = false;
            s.enableArcaneWeakness = true;
            s.arcaneWeaknessDailyManaLimit = 300f;
            s.autocastRespectDailyManaLimit = true;
            s.autocastDailyManaReserve = 60f;
        }

        public static void ApplyRelaxedPreset(Settings s)
        {
            ApplyDefaultPreset(s);
            s.xpMultiplier = 1.35f;
            s.needMultiplier = 1.35f;
            s.abilityCooldownMultiplier = 0.85f;
            s.magicyteChance = 0.01f;
            s.paracyteSoftCap = 120f;
            s.undeadUpkeepMultiplier = 0.75f;
            s.deathRetaliationIsLethal = false;
            s.deathRetaliationChance = 0.35f;
            s.deathRetaliationDelayFactor = 1.6f;
            s.enableArcaneWeakness = false;
            s.arcaneWeaknessDailyManaLimit = 450f;
        }

        public static void ApplyChallengePreset(Settings s)
        {
            s.xpMultiplier = 0.75f;
            s.needMultiplier = 0.75f;
            s.deathExplosionRadius = 5f;
            s.deathExplosionMin = 30;
            s.deathExplosionMax = 60;
            s.AICasting = true;
            s.AIHardMode = true;
            s.baseMageChance = 0.8f;
            s.baseFighterChance = 0.8f;
            s.advMageChance = 1.5f;
            s.advFighterChance = 1.5f;
            s.magicyteChance = 0.003f;
            s.AIAggressiveCasting = true;
            s.paracyteSoftCap = 30f;
            s.undeadUpkeepMultiplier = 1.5f;
            s.paracyteMagesCount = true;
            s.riftChallenge = 3f;
            s.demonAssaultChallenge = 3f;
            s.wanderingLichChallenge = 3f;
            s.autocastAnimals = false;
            s.unrestrictedWeaponCopy = false;
            s.deathRetaliationIsLethal = true;
            s.deathRetaliationChance = 1f;
            s.deathRetaliationDelayFactor = 0.3f;
            s.autocastEnabled = true;
            s.autocastMinThreshold = 0.8f;
            s.autocastCombatMinThreshold = 0.2f;
            s.autocastEvaluationFrequency = 300;
            s.enableArcaneWeakness = true;
            s.arcaneWeaknessDailyManaLimit = 200f;
            s.autocastRespectDailyManaLimit = true;
            s.autocastDailyManaReserve = 50f;
        }
    }
}
