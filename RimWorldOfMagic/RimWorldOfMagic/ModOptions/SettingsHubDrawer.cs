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
        Hotkeys = 6
    }

    /// <summary>
    /// Unified 6-tab & live-searchable Mod Settings Hub for A RimWorld of Magic 1.7.
    /// Consolidates fragmented sub-windows while preserving 1-click access to specialized matrix editors.
    /// </summary>
    public static class SettingsHubDrawer
    {
        public static SettingsHubTab ActiveTab = SettingsHubTab.General;
        public static string SearchQuery = string.Empty;

        private static Vector2 scrollPos = Vector2.zero;
        private static float lastMeasuredHeight = 680f;

        private static readonly Color TabActiveBg = new Color(0.24f, 0.36f, 0.52f, 0.95f);
        private static readonly Color TabIdleBg = new Color(0.13f, 0.14f, 0.18f, 0.88f);
        private static readonly Color GoldAccent = new Color(0.88f, 0.72f, 0.36f, 1f);
        private static readonly Color SectionBg = new Color(0.09f, 0.10f, 0.13f, 0.65f);

        private static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : fallback;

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

                // Top Row: Search Box + Guide Button + Presets
                float guideW = 148f;
                float presetW = 86f;
                float rightControlsW = guideW + presetW * 3f + 18f;
                float searchLabelW = Text.CalcSize(Tr("TM_Settings_Search", "Search:")).x + 8f;
                float searchFieldW = Mathf.Max(130f, canvas.width - rightControlsW - searchLabelW - 36f);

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
                if (Widgets.ButtonText(guideRect, Tr("TM_OpenModGuide", "Mod Guide")))
                    Window_TMGrimoire.OpenModGuide();
                if ("TM_OpenModGuideDesc".CanTranslate())
                    TooltipHandler.TipRegion(guideRect, "TM_OpenModGuideDesc".Translate());

                rx -= presetW + 5f;
                if (Widgets.ButtonText(new Rect(rx, y, presetW, 28f), Tr("TM_Settings_PresetChallenge", "Challenge")))
                    ApplyChallengePreset(s);
                rx -= presetW + 4f;
                if (Widgets.ButtonText(new Rect(rx, y, presetW, 28f), Tr("TM_Settings_PresetEasy", "Relaxed")))
                    ApplyRelaxedPreset(s);
                rx -= presetW + 4f;
                if (Widgets.ButtonText(new Rect(rx, y, presetW, 28f), Tr("TM_Settings_PresetDefault", "Default")))
                    ApplyDefaultPreset(s);

                y += 34f;

                // Installed Module Versions & Steam Workshop Update Banner
                TM_WorkshopUpdateMonitor.DrawSettingsBanner(new Rect(canvas.x, y, canvas.width, 32f));
                y += 36f;

                bool searching = !string.IsNullOrWhiteSpace(SearchQuery);
                if (!searching)
                {
                    // 7-Tab Navigation Strip
                    (SettingsHubTab tab, string key, string fb)[] tabs =
                    {
                        (SettingsHubTab.General, "TM_SettingsTab_General", "General"),
                        (SettingsHubTab.AutocastAndAI, "TM_SettingsTab_AutocastAI", "Autocast & AI"),
                        (SettingsHubTab.DisplayAndVisuals, "TM_SettingsTab_Display", "Display & Visuals"),
                        (SettingsHubTab.Classes, "TM_SettingsTab_Classes", "Classes"),
                        (SettingsHubTab.EventsAndRetaliation, "TM_SettingsTab_Events", "Events & Retaliation"),
                        (SettingsHubTab.GolemsAndFactions, "TM_SettingsTab_GolemsFactions", "Golems & Factions"),
                        (SettingsHubTab.Hotkeys, "TM_SettingsTab_Hotkeys", "Hotkeys")
                    };

                    float tabW = (canvas.width + 4f) / tabs.Length;
                    for (int i = 0; i < tabs.Length; i++)
                    {
                        var (tab, key, fb) = tabs[i];
                        Rect tr = new Rect(canvas.x + i * tabW, y, tabW - 4f, 30f);
                        bool active = ActiveTab == tab;
                        Widgets.DrawBoxSolid(tr, active ? TabActiveBg : TabIdleBg);
                        if (active)
                            Widgets.DrawBoxSolid(new Rect(tr.x, tr.yMax - 2.5f, tr.width, 2.5f), GoldAccent);
                        Widgets.DrawHighlightIfMouseover(tr);
                        Text.Font = GameFont.Tiny;
                        Text.Anchor = TextAnchor.MiddleCenter;
                        GUI.color = active ? GoldAccent : Color.white;
                        Widgets.Label(tr, Tr(key, fb));
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        Text.Anchor = TextAnchor.UpperLeft;
                        if (Widgets.ButtonInvisible(tr) && ActiveTab != tab)
                        {
                            ActiveTab = tab;
                            scrollPos = Vector2.zero;
                        }
                    }
                    y += 36f;
                }

                Rect outRect = new Rect(canvas.x, y, canvas.width, Mathf.Max(120f, canvas.yMax - y - 4f));
                Widgets.DrawBoxSolid(outRect, SectionBg);
                Rect innerViewport = outRect.ContractedBy(8f);
                Rect viewRect = new Rect(0f, 0f, innerViewport.width - 18f, Mathf.Max(innerViewport.height, lastMeasuredHeight));

                Widgets.BeginScrollView(innerViewport, ref scrollPos, viewRect);
                float cy = 4f;
                float w = viewRect.width;
                string q = searching ? SearchQuery.Trim() : null;

                if (searching || ActiveTab == SettingsHubTab.General)
                    DrawGeneralSection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.AutocastAndAI)
                    DrawAutocastAndAISection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.DisplayAndVisuals)
                    DrawDisplaySection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.Classes)
                    DrawClassesSection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.EventsAndRetaliation)
                    DrawEventsSection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.GolemsAndFactions)
                    DrawGolemsAndFactionsSection(s, w, ref cy, q, searching);
                if (searching || ActiveTab == SettingsHubTab.Hotkeys)
                    DrawHotkeysSection(w, ref cy, q, searching);

                if (Event.current == null || Event.current.type == EventType.Layout || Event.current.type == EventType.Repaint)
                    lastMeasuredHeight = cy + 16f;
                Widgets.EndScrollView();
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static void DrawSectionHeader(string label, float w, ref float y)
        {
            Text.Font = GameFont.Small;
            GUI.color = GoldAccent;
            Widgets.Label(new Rect(0f, y, w, 24f), label);
            GUI.color = new Color(GoldAccent.r, GoldAccent.g, GoldAccent.b, 0.35f);
            Widgets.DrawLineHorizontal(0f, y + 23f, w);
            GUI.color = Color.white;
            y += 30f;
        }

        private static void DrawCheckbox(string labelKey, string fallback, string tipKey, ref bool value, float w, ref float y, string q, bool disabled = false)
        {
            string label = Tr(labelKey, fallback);
            string tip = !string.IsNullOrEmpty(tipKey) && tipKey.CanTranslate() ? tipKey.Translate().Resolve() : string.Empty;
            if (!MatchesFilter(q, label, tip, labelKey)) return;
            Rect r = new Rect(4f, y, w - 8f, 26f);
            Widgets.CheckboxLabeled(r, label, ref value, disabled);
            if (!string.IsNullOrEmpty(tip)) TooltipHandler.TipRegion(r, tip);
            y += 28f;
        }

        private static float DrawSlider(string labelKey, string fallback, string formattedValue, string tipKey,
            float cur, float min, float max, string leftLbl, string rightLbl, float roundTo, float w, ref float y, string q)
        {
            string baseLabel = Tr(labelKey, fallback);
            string tip = !string.IsNullOrEmpty(tipKey) && tipKey.CanTranslate() ? tipKey.Translate().Resolve() : string.Empty;
            if (!MatchesFilter(q, baseLabel, tip, labelKey)) return cur;
            Rect r = new Rect(4f, y + 4f, w - 8f, 28f);
            float next = Widgets.HorizontalSlider(r, cur, min, max, false, $"{baseLabel} {formattedValue}", leftLbl, rightLbl, roundTo);
            if (!string.IsNullOrEmpty(tip)) TooltipHandler.TipRegion(r, tip);
            y += 34f;
            return next;
        }

        private static void DrawGeneralSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_General", "General"), w, ref y);

            s.xpMultiplier = DrawSlider("XPMultiplier", "XP multiplier:", s.xpMultiplier.ToString("0.00"), "XPMultiplierDesc",
                s.xpMultiplier, 0.1f, 2f, "0.1", "2.0", 0.1f, w, ref y, q);
            s.needMultiplier = DrawSlider("NeedMultiplier", "Mana & Stamina recovery multiplier:", s.needMultiplier.ToString("0.0"), "NeedMultiplierDesc",
                s.needMultiplier, 0f, 10f, "0", "10", 0.1f, w, ref y, q);
            s.abilityCooldownMultiplier = DrawSlider("TM_GlobalCooldown", "Global ability cooldown:", s.abilityCooldownMultiplier.ToString("P0"), "TM_GlobalTimingDesc",
                Compatibility.AbilityTiming.SafeMultiplier(s.abilityCooldownMultiplier), 0.1f, 5f, "10%", "500%", 0.1f, w, ref y, q);
            s.combatAbilityCooldownMultiplier = DrawSlider("TM_CombatCooldown", "Combat ability cooldown multiplier:", Compatibility.AbilityTiming.CombatCooldownMultiplier.ToString("P0"), "TM_CombatCooldownDesc",
                Compatibility.AbilityTiming.CombatCooldownMultiplier, 0.2f, 1.5f, "20%", "150%", 0.05f, w, ref y, q);
            s.abilityWarmupMultiplier = DrawSlider("TM_GlobalWarmup", "Global ability warmup:", s.abilityWarmupMultiplier.ToString("P0"), "TM_GlobalTimingDesc",
                Compatibility.AbilityTiming.SafeMultiplier(s.abilityWarmupMultiplier), 0.1f, 5f, "10%", "500%", 0.1f, w, ref y, q);

            bool beforeBeta = s.newProgressionBeta;
            DrawCheckbox("TM_NewProgressionBeta", "Enable Class Progression 2.0", "TM_NewProgressionBetaDesc", ref s.newProgressionBeta, w, ref y, q);
            if (MatchesFilter(q, Tr("TM_NewProgressionBeta", "Class Progression"), Tr("TM_RequiresRestart", "restart")))
            {
                GUI.color = new Color(1f, 0.88f, 0.35f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(18f, y - 4f, w - 24f, 20f), Tr("TM_RequiresRestart", "Note: Restart recommended after changing progression mode."));
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                y += 18f;
            }
            _ = beforeBeta;

            s.maxClassesPerPawn = Settings.ClampMaxClassesPerPawn(Mathf.RoundToInt(DrawSlider(
                "TM_MaxClassesPerPawn",
                "Max classes per pawn (Multi-class limit):",
                Settings.ClampMaxClassesPerPawn(s.maxClassesPerPawn).ToString(),
                "TM_MaxClassesPerPawnDesc",
                Settings.ClampMaxClassesPerPawn(s.maxClassesPerPawn),
                1f, 6f, "1", "6", 1f, w, ref y, q)));

            s.magicyteChance = DrawSlider("MagicyteChance", "Raw Magicyte mining yield chance:", s.magicyteChance.ToString("P1"), "MagicyteChanceDesc",
                s.magicyteChance, 0f, 0.05f, "0%", "5%", 0.001f, w, ref y, q);
            s.undeadUpkeepMultiplier = DrawSlider("TM_UndeadUpkeepMultiplier", "Undead mana upkeep multiplier:", s.undeadUpkeepMultiplier.ToString("P0"), "TM_UndeadUpkeepMultiplierDesc",
                s.undeadUpkeepMultiplier, 0f, 5f, "0%", "500%", 0.01f, w, ref y, q);
            s.paracyteSoftCap = DrawSlider("TM_ParacyteSoftCap", "Paracyte / arcane density soft cap:", s.paracyteSoftCap.ToString("F0"), "TM_ParacyteSoftCapDesc",
                s.paracyteSoftCap, 0f, 500f, "0", "500", 1f, w, ref y, q);

            DrawCheckbox("TM_ParacyteMagesCount", "Count living mages toward Paracyte soft cap", "TM_ParacyteMagesCountDesc", ref s.paracyteMagesCount, w, ref y, q);
            DrawCheckbox("TM_EnableArcaneWeakness", "Enable Arcane Weakness from daily mana overexertion", "TM_EnableArcaneWeaknessDesc", ref s.enableArcaneWeakness, w, ref y, q);
            if (s.enableArcaneWeakness)
            {
                s.arcaneWeaknessDailyManaLimit = Settings.ClampArcaneWeaknessDailyManaLimit(DrawSlider(
                    "TM_ArcaneWeaknessDailyLimit",
                    "Daily safe mana expenditure before Arcane Weakness:",
                    $"{Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit):F0}",
                    "TM_ArcaneWeaknessDailyLimitDesc",
                    Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit),
                    50f, 1000f, "50", "1000", 10f, w, ref y, q));
            }
            DrawCheckbox("unrestrictedBloodTypesForBloodMagic", "Unrestricted blood types for Blood Magic", "unrestrictedBloodTypesForBloodMagicDesc", ref s.unrestrictedBloodTypes, w, ref y, q);
            DrawCheckbox("TM_UnrestrictedWeaponCopy", "Unrestricted Technomancer weapon replication", "TM_UnrestrictedWeaponCopyDesc", ref s.unrestrictedWeaponCopy, w, ref y, q);
            DrawCheckbox("TM_CreateAreas", "Auto-create Earth Sprite & Elemental Rift areas", "TM_CreateAreasDesc", ref s.autoCreateAreas, w, ref y, q);
            DrawCheckbox("TM_SlavesCanScribe", "Allow slaves to scribe class tomes", "TM_SlavesCanScribeDesc", ref s.SlavesCanScribe, w, ref y, q);
            DrawCheckbox("TM_EnableElementalReactions", "Enable cross-elemental spell reactions (Melt, Conduct, Eclipse, Crimson Shatter, Wildfire)", "TM_EnableElementalReactionsDesc", ref s.enableElementalReactions, w, ref y, q);
            bool prevAetherEnabled = s.enableAetherFlow;
            DrawCheckbox("TM_EnableAetherFlow", "Enable Mana Currents, Aether Engineering & Crystals system (Aether Flow)", "TM_EnableAetherFlowDesc", ref s.enableAetherFlow, w, ref y, q);
            if (prevAetherEnabled != s.enableAetherFlow)
            {
                AetherFlow.AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
            }
            if (s.enableAetherFlow)
            {
                DrawCheckbox("TM_AutoShowAetherOnBuild", "Auto-show Mana Flow overlay while placing Aether walls & buildings (can be toggled off mid-build)", "TM_AutoShowAetherOnBuildDesc", ref s.autoShowAetherOverlayOnBuild, w, ref y, q);
                DrawCheckbox("TM_AetherColorblindPalette", "Colorblind-safe Aether Flow palette & dashed miasma patterns", "TM_AetherColorblindPaletteDesc", ref s.aetherColorblindPalette, w, ref y, q);
                DrawCheckbox("TM_HardcoreAetherConservation", "Physical 1:1 Cell Mana Depletion (mages consume local room mana when regenerating)", "TM_HardcoreAetherConservationDesc", ref s.hardcoreAetherConservation, w, ref y, q);
                s.aetherViscosity = Settings.ClampAetherViscosity(DrawSlider(
                    "TM_AetherViscosity",
                    "Local Aether viscosity (syrupy resistance):",
                    Settings.ClampAetherViscosity(s.aetherViscosity).ToString("P0"),
                    "TM_AetherViscosityDesc",
                    Settings.ClampAetherViscosity(s.aetherViscosity),
                    0.40f, 2.00f, "40%", "200%", 0.05f, w, ref y, q));
                s.undeadAetherCoverageShare = Settings.ClampUndeadAetherCoverageShare(DrawSlider(
                    "TM_UndeadAetherCoverageShare",
                    "Undead upkeep covered by Aether (vs Necromancer mana):",
                    Settings.ClampUndeadAetherCoverageShare(s.undeadAetherCoverageShare).ToString("P0"),
                    "TM_UndeadAetherCoverageShareDesc",
                    Settings.ClampUndeadAetherCoverageShare(s.undeadAetherCoverageShare),
                    0f, 1f, "0%", "100%", 0.05f, w, ref y, q));
                s.undeadAetherDrainMultiplier = Settings.ClampUndeadAetherDrainMultiplier(DrawSlider(
                    "TM_UndeadAetherDrainMultiplier",
                    "Undead Aether consumption rate:",
                    Settings.ClampUndeadAetherDrainMultiplier(s.undeadAetherDrainMultiplier).ToString("P0"),
                    "TM_UndeadAetherDrainMultiplierDesc",
                    Settings.ClampUndeadAetherDrainMultiplier(s.undeadAetherDrainMultiplier),
                    0.10f, 5.00f, "10%", "500%", 0.05f, w, ref y, q));
                s.treeOfKnowledgeAetherDrainMultiplier = Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(DrawSlider(
                    "TM_TreeOfKnowledgeAetherDrainMultiplier",
                    "Tree of Knowledge Aether consumption rate:",
                    Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(s.treeOfKnowledgeAetherDrainMultiplier).ToString("P0"),
                    "TM_TreeOfKnowledgeAetherDrainMultiplierDesc",
                    Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(s.treeOfKnowledgeAetherDrainMultiplier),
                    0.10f, 5.00f, "10%", "500%", 0.05f, w, ref y, q));
                if (string.IsNullOrEmpty(q))
                {
                    AetherFlow.AetherOverlayUI.EnsureDefaultAetherHotkeysInitialized();
                    DrawKeyBindingRow("TM_Key_ToggleAetherOverlay", "Toggle Mana Flow overlay (Map & World)", "TM_ToggleLocalManaFlowTooltip", w, ref y, null);
                    DrawKeyBindingRow("TM_Key_CycleAetherSubMode", "Cycle Mana Flow overlay mode (Flow / Impurities / Ducts)", "TM_CycleAetherSubModeHotkeyDesc", w, ref y, null);
                }
            }
            y += 8f;
        }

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

        private static readonly (string defName, string fallbackLabel, string tipKey)[] AllRwomHotkeys =
        {
            ("TM_Key_ToggleAetherOverlay", "Toggle Mana Flow overlay (Map & World)", "TM_ToggleLocalManaFlowTooltip"),
            ("TM_Key_CycleAetherSubMode", "Cycle Mana Flow overlay mode (Flow / Impurities / Ducts)", "TM_CycleAetherSubModeHotkeyDesc"),
            ("TM_Key_OpenGrimoire", "Open Grimoire", null),
            ("TM_Key_OpenColonyAtlas", "Toggle Colony Atlas", null),
            ("TM_Key_CycleLoadout", "Cycle Ability Bar loadout", null),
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
            if (showHeader)
                DrawSectionHeader(Tr("TM_SettingsTab_Hotkeys", "Hotkeys"), w, ref y);

            if (string.IsNullOrEmpty(q))
            {
                GUI.color = new Color(0.80f, 0.84f, 0.90f);
                Widgets.Label(new Rect(4f, y, w - 220f, 26f),
                    Tr("TM_Settings_HotkeysHint", "Click a key slot to rebind, right-click or press × to clear, or ↺ to restore its default."));
                GUI.color = Color.white;

                Rect resetAllRect = new Rect(w - 210f, y, 206f, 26f);
                if (Widgets.ButtonText(resetAllRect, Tr("TM_Settings_ResetAllHotkeys", "Reset RWoM Hotkeys")))
                {
                    ResetAllRwomHotkeysToDefault();
                }
                y += 32f;
            }

            for (int i = 0; i < AllRwomHotkeys.Length; i++)
            {
                var hk = AllRwomHotkeys[i];
                DrawKeyBindingRow(hk.defName, hk.fallbackLabel, hk.tipKey, w, ref y, q);
            }
            y += 8f;
        }

        private static void ResetAllRwomHotkeysToDefault()
        {
            var prefs = KeyPrefs.KeyPrefsData;
            if (prefs?.keyPrefs == null) return;
            for (int i = 0; i < AllRwomHotkeys.Length; i++)
            {
                KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(AllRwomHotkeys[i].defName);
                if (kb == null) continue;
                EnsureKeyPrefEntry(prefs, kb);
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.A, kb.defaultKeyCodeA);
                prefs.SetBinding(kb, KeyPrefs.BindingSlot.B, kb.defaultKeyCodeB);
            }
            try { KeyPrefs.Save(); } catch { }
        }

        private static void EnsureKeyPrefEntry(KeyPrefsData prefs, KeyBindingDef kb)
        {
            if (prefs?.keyPrefs != null && kb != null && !prefs.keyPrefs.ContainsKey(kb))
            {
                prefs.keyPrefs[kb] = new KeyBindingData(kb.defaultKeyCodeA, kb.defaultKeyCodeB);
            }
        }

        private static void DrawKeyBindingRow(string defName, string fallbackLabel, string tipKey, float w, ref float y, string q)
        {
            KeyBindingDef kb = DefDatabase<KeyBindingDef>.GetNamedSilentFail(defName);
            if (kb == null) return;

            string label = !string.IsNullOrEmpty(kb.label) ? kb.LabelCap.ToString() : fallbackLabel;
            string tip = !string.IsNullOrEmpty(tipKey) && LanguageDatabase.activeLanguage != null && tipKey.CanTranslate()
                ? tipKey.Translate().ToString()
                : fallbackLabel;

            var prefs = KeyPrefs.KeyPrefsData;
            EnsureKeyPrefEntry(prefs, kb);
            KeyCode keyA = prefs != null ? prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.A) : kb.defaultKeyCodeA;
            KeyCode keyB = prefs != null ? prefs.GetBoundKeyCode(kb, KeyPrefs.BindingSlot.B) : kb.defaultKeyCodeB;

            string keyAText = keyA == KeyCode.None ? Tr("TM_Hotkey_None", "None") : keyA.ToStringReadable();
            string keyBText = keyB == KeyCode.None ? Tr("TM_Hotkey_None", "None") : keyB.ToStringReadable();

            if (!MatchesFilter(q, label, fallbackLabel, tip, defName, keyAText, keyBText, "hotkey", "keybind", "клавиш", "бинды", "кнопк"))
                return;

            Rect row = new Rect(4f, y, w - 8f, 28f);
            if (Mouse.IsOver(row))
                Widgets.DrawHighlight(row);
            if (!string.IsNullOrEmpty(tip))
                TooltipHandler.TipRegion(row, tip);

            const float slotW = 114f;
            const float smallBtnW = 28f;
            float controlsW = slotW * 2f + smallBtnW * 2f + 14f;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + 4f, row.y, Mathf.Max(120f, row.width - controlsW - 8f), row.height), label);
            Text.Anchor = TextAnchor.UpperLeft;

            float bx = row.xMax - controlsW;
            Rect slotARect = new Rect(bx, row.y + 1f, slotW, 26f);
            DrawKeySlotButton(slotARect, prefs, kb, KeyPrefs.BindingSlot.A, keyA, keyAText);

            bx += slotW + 4f;
            Rect slotBRect = new Rect(bx, row.y + 1f, slotW, 26f);
            DrawKeySlotButton(slotBRect, prefs, kb, KeyPrefs.BindingSlot.B, keyB, keyBText);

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
            if (curKey == KeyCode.None)
                GUI.color = new Color(0.68f, 0.70f, 0.76f);
            if (Widgets.ButtonText(rect, label))
            {
                Find.WindowStack?.Add(new TM_Dialog_DefineBinding(prefs, kb, slot));
            }
            GUI.color = prev;
        }

        private static void DrawAutocastAndAISection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_AutocastAI", "Autocast & AI"), w, ref y);

            DrawCheckbox("TM_enableAutocast", "Enable player ability autocasting", "TM_enableAutocastDesc", ref s.autocastEnabled, w, ref y, q);
            DrawCheckbox("TM_queueAutocast", "Queue autocast jobs behind current actions", "TM_queueAutocastDesc", ref s.autocastQueueing, w, ref y, q);
            s.autocastMinThreshold = DrawSlider("TM_autocastUndraftedThreshold", "Undrafted autocast resource threshold:", $"{s.autocastMinThreshold * 100f:F0}%", "TM_autocastUndraftedThresholdDesc",
                s.autocastMinThreshold, 0f, 1f, "0%", "100%", 0.01f, w, ref y, q);
            s.autocastCombatMinThreshold = DrawSlider("TM_autocastDraftedThreshold", "Drafted combat autocast threshold:", $"{s.autocastCombatMinThreshold * 100f:F0}%", "TM_autocastDraftedThresholdDesc",
                s.autocastCombatMinThreshold, 0f, 1f, "0%", "100%", 0.01f, w, ref y, q);
            DrawCheckbox("TM_AutocastRespectDailyManaLimit", "Respect daily Arcane Weakness mana limit for autocast", "TM_AutocastRespectDailyManaLimitDesc",
                ref s.autocastRespectDailyManaLimit, w, ref y, q, !s.enableArcaneWeakness);
            if (s.enableArcaneWeakness && s.autocastRespectDailyManaLimit)
            {
                float safeLim = Settings.ClampArcaneWeaknessDailyManaLimit(s.arcaneWeaknessDailyManaLimit);
                float curRes = Settings.ClampAutocastDailyManaReserve(s.autocastDailyManaReserve);
                float undraftedCap = Mathf.Max(0f, safeLim - curRes);
                s.autocastDailyManaReserve = Settings.ClampAutocastDailyManaReserve(DrawSlider(
                    "TM_AutocastDailyManaReserve",
                    "Autocast daily safe mana reserve (saved for combat / manual casts):",
                    $"{curRes:F0} (≤ {undraftedCap:F0} / {safeLim:F0})",
                    "TM_AutocastDailyManaReserveDesc",
                    curRes,
                    0f, 500f, "0", "500", 10f, w, ref y, q));
            }
            s.autocastEvaluationFrequency = Mathf.RoundToInt(DrawSlider("TM_autocastEvaluationFrequency", "Autocast evaluation interval:", $"{s.autocastEvaluationFrequency / 60f:0.0}s", "TM_autocastEvaluationFrequencyDesc",
                s.autocastEvaluationFrequency, 60f, 600f, "1s", "10s", 6f, w, ref y, q));
            DrawCheckbox("TM_autocastAnimals", "Allow bonded / colony animals to trigger autocast targets", "TM_autocastAnimalsDesc", ref s.autocastAnimals, w, ref y, q);

            y += 6f;
            DrawCheckbox("AICanCast", "AI pawns can cast spells & martial abilities", "AICanCastDesc", ref s.AICasting, w, ref y, q);
            DrawCheckbox("AIHardMode", "AI Hard Mode (smarter & deadlier enemy casting)", "AIHardModeDesc", ref s.AIHardMode, w, ref y, q, !s.AICasting);
            DrawCheckbox("TM_AggressiveAICasting", "Aggressive AI casting frequency", "TM_AggressiveAICastingDesc", ref s.AIAggressiveCasting, w, ref y, q);
            DrawCheckbox("TM_HardModeHealing", "Hard Mode Healing (diminishing returns on repeated magical heals)", "TM_HardModeHealingDesc", ref s.hardModeHealing, w, ref y, q);
            y += 8f;
        }

        private static void DrawDisplaySection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_Display", "Display & Visuals"), w, ref y);

            string vfxTierLabel = Tr("TM_VfxQualityTier", "Spell & Aether VFX quality");
            string vfxTierDesc = "TM_VfxQualityTierDesc".CanTranslate() ? "TM_VfxQualityTierDesc".Translate().Resolve() : "vfx shader waylith ultra enhanced classic fluid aether";
            if (MatchesFilter(q, vfxTierLabel, vfxTierDesc,
                DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Classic),
                DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Enhanced),
                DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Ultra),
                "vfx", "shader", "waylith", "ultra", "enhanced", "classic", "aether", "шейдер", "эффект", "ультра"))
            {
                DisplayOptionsWindow.DrawVfxQualityTierSelector(new Rect(4f, y, w - 8f, 28f));
                y += 32f;
            }

            string iconStyleLabel = Tr("TM_AbilityIconStyle", "Ability icon style");
            string iconStyleDesc = "TM_AbilityIconStyleDesc".CanTranslate() ? "TM_AbilityIconStyleDesc".Translate().Resolve() : "old-style classic new vanilla rwom ability icons";
            if (MatchesFilter(q, iconStyleLabel, iconStyleDesc, DisplayOptionsWindow.IconStyleLabel(false), DisplayOptionsWindow.IconStyleLabel(true), "icon", "old", "classic"))
            {
                DisplayOptionsWindow.DrawAbilityIconStyleSelector(new Rect(4f, y, w - 8f, 28f));
                y += 32f;
            }

            string animaLabel = Tr("TM_AnimaMeditationMotes", "Anima tree meditation visuals");
            string animaDesc = "TM_AnimaMeditationMotesDesc".CanTranslate() ? "TM_AnimaMeditationMotesDesc".Translate().Resolve() : "anima meditation motes";
            if (MatchesFilter(q, animaLabel, animaDesc, "anima", "motes", "meditation"))
            {
                DisplayOptionsWindow.DrawAnimaMeditationSelector(new Rect(4f, y, w - 8f, 28f));
                y += 32f;
            }

            DrawCheckbox("TM_GrimoireTabMode", "Show Grimoire button on Ability Bar (uncheck for Inspect Tab)", "TM_GrimoireTabModeDesc", ref s.grimoireOnAbilityBar, w, ref y, q);
            s.atlasWidthFactor = Settings.ClampAtlasWidthFactor(DrawSlider("TM_AtlasWidthSlider", "Colony Atlas window width:", Settings.ClampAtlasWidthFactor(s.atlasWidthFactor).ToString("P0"), "TM_AtlasWidthSliderDesc",
                Settings.ClampAtlasWidthFactor(s.atlasWidthFactor), 0.35f, 1f, "35%", "100%", 0.01f, w, ref y, q));

            DrawCheckbox("TM_ShowClassAura", "Show subtle class ground aura under selected / drafted pawns", "TM_ShowClassAuraDesc", ref s.showClassAura, w, ref y, q);
            s.vfxIntensity = Settings.ClampVfxIntensity(DrawSlider("TM_VfxIntensity", "Spell VFX & glow intensity:", Settings.ClampVfxIntensity(s.vfxIntensity).ToString("P0"), "TM_VfxIntensityDesc",
                Settings.ClampVfxIntensity(s.vfxIntensity), 0.20f, 1.35f, "20%", "135%", 0.05f, w, ref y, q));
            DrawCheckbox("TM_ShowWarmupTelegraph", "Show 2.5D warmup cast circles & subtle target telegraph", "TM_ShowWarmupTelegraphDesc", ref s.showWarmupTelegraph, w, ref y, q);
            DrawCheckbox("TM_ShowAvatarAndGroundVfx", "Show under-pawn sanctuary floors & Avatar body glow (Lich, Spirit, Ascended)", "TM_ShowAvatarAndGroundVfxDesc", ref s.showAvatarAndGroundVfx, w, ref y, q);
            DrawCheckbox("TM_ShowEnhancedGizmoFrames", "Show ability gizmo rank pips, resource cost badge & cooldown seconds", "TM_ShowEnhancedGizmoFramesDesc", ref s.showEnhancedGizmoFrames, w, ref y, q);
            DrawCheckbox("TM_AetherColorblindPalette", "Colorblind-safe Aether Flow palette & dashed miasma patterns", "TM_AetherColorblindPaletteDesc", ref s.aetherColorblindPalette, w, ref y, q);
            DrawCheckbox("showClassIconOnColonistBar", "Show class icon on Colonist Bar", null, ref s.showClassIconOnColonistBar, w, ref y, q);
            if (s.showClassIconOnColonistBar)
            {
                s.classIconSize = DrawSlider("classIconSize", "Colonist Bar class icon size:", s.classIconSize.ToString("P0"), null,
                    s.classIconSize, 0.5f, 2.5f, "50%", "250%", 0.01f, w, ref y, q);
            }

            DrawCheckbox("showMagicGizmo", "Show Mana / Stamina / Resource status gizmo", null, ref s.showGizmo, w, ref y, q);
            DrawCheckbox("TM_shrinkIcons", "Shrink ability icons when gizmo bar wraps", "TM_shrinkIconsDesc", ref s.shrinkIcons, w, ref y, q);
            DrawCheckbox("TM_CameraSnap", "Camera snap on teleport / jump abilities", "TM_CameraSnapDesc", ref s.cameraSnap, w, ref y, q);
            DrawCheckbox("showLevelUpMessage", "Show level-up notification messages", null, ref s.showLevelUpMessage, w, ref y, q);
            DrawCheckbox("TM_ShowGrimoireMilestoneAlert", "Show 'Grimoire progression ready' alert (unspent points / stage trials)", "TM_ShowGrimoireMilestoneAlertDesc", ref s.showGrimoireMilestoneAlert, w, ref y, q);
            DrawCheckbox("TM_ShowTacticalStatusAlerts", "Show Golem critical, Undead mana deficit & Portal charge alerts", "TM_ShowTacticalStatusAlertsDesc", ref s.showTacticalStatusAlerts, w, ref y, q);
            DrawCheckbox("TM_ShowWorkshopUpdateNotifications", "Show Steam Workshop mod update notifications (Main Menu & quiet in-game alert)", "TM_ShowWorkshopUpdateNotificationsDesc", ref s.showWorkshopUpdateNotifications, w, ref y, q);

            DrawCheckbox("AIMarking", "Show class marker over hostile AI spellcasters", "TM_AIMarkingDesc", ref s.AIMarking, w, ref y, q);
            DrawCheckbox("AIFighterMarking", "Show class marker over hostile AI martial fighters", "TM_AIFighterMarkingDesc", ref s.AIFighterMarking, w, ref y, q);
            DrawCheckbox("AIFriendlyMarking", "Show class marker over friendly AI pawns", "TM_AIFriendlyMarkingDesc", ref s.AIFriendlyMarking, w, ref y, q);

            DrawCheckbox("showUndeadPawnChange", "Apply undead visual appearance to raised humanlikes", "showUndeadPawnChangeDesc", ref s.changeUndeadPawnAppearance, w, ref y, q);
            DrawCheckbox("showUndeadAnimalChange", "Apply undead visual appearance to raised animals", "showUndeadAnimalChangeDesc", ref s.changeUndeadAnimalAppearance, w, ref y, q);

            if (MatchesFilter(q, Tr("TM_DisplayOptions", "Display Options"), "cloak", "clothing", "depth"))
            {
                if (Widgets.ButtonText(new Rect(4f, y + 2f, Mathf.Min(320f, w - 8f), 28f), Tr("TM_Settings_OpenAdvancedDisplay", "Advanced Clothing & Cloak Depth Offsets...")))
                    Find.WindowStack?.Add(new DisplayOptionsWindow());
                y += 36f;
            }
        }

        private static void DrawClassesSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_Classes", "Enabled Classes & Traits"), w, ref y);

            if (string.IsNullOrEmpty(q))
            {
                float btnW = Mathf.Min(210f, (w - 16f) / 3f);
                if (Widgets.ButtonText(new Rect(4f, y, btnW, 26f), Tr("TM_Settings_EnableAllClasses", "Enable All Classes")))
                    SetAllClasses(s, true);
                if (Widgets.ButtonText(new Rect(8f + btnW, y, btnW, 26f), Tr("TM_Settings_DisableAllClasses", "Disable All Classes")))
                    SetAllClasses(s, false);
                if (Widgets.ButtonText(new Rect(12f + btnW * 2f, y, btnW, 26f), Tr("TM_ClassOptions", "Classic Matrix Window...")))
                    Find.WindowStack?.Add(new ClassOptionsWindow());
                y += 34f;
            }

            // 2-column grid of class & trait toggles
            var items = new List<(string label, Func<bool> getter, Action<bool> setter)>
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

                (TraitLabel(TorannMagicDefOf.TM_ArcaneConduitTD, "Arcane Conduit"), () => s.ArcaneConduit, v => s.ArcaneConduit = v),
                (TraitLabel(TorannMagicDefOf.TM_ManaWellTD, "Mana Well"), () => s.ManaWell, v => s.ManaWell = v),
                (TraitLabel(TorannMagicDefOf.TM_BoundlessTD, "Boundless"), () => s.Boundless, v => s.Boundless = v),
                (TraitLabel(TorannMagicDefOf.TM_EnlightenedTD, "Enlightened"), () => s.Enlightened, v => s.Enlightened = v),
                (TraitLabel(TorannMagicDefOf.TM_CursedTD, "Cursed"), () => s.Cursed, v => s.Cursed = v),
                (TraitLabel(TorannMagicDefOf.TM_FaeBloodTD, "Fae Blood"), () => s.FaeBlood, v => s.FaeBlood = v),
                (TraitLabel(TorannMagicDefOf.TM_GiantsBloodTD, "Giant's Blood"), () => s.GiantsBlood, v => s.GiantsBlood = v)
            };

            if (s.CustomClass != null)
            {
                foreach (var key in new List<string>(s.CustomClass.Keys))
                {
                    string k = key;
                    items.Add((k, () => s.CustomClass.TryGetValue(k, out bool en) ? en : true, v => s.CustomClass[k] = v));
                }
            }

            float colW = (w - 16f) * 0.5f;
            int col = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var (label, getter, setter) = items[i];
                if (!MatchesFilter(q, label, "class")) continue;
                Rect cell = new Rect(4f + col * (colW + 8f), y, colW, 25f);
                bool cur = getter();
                bool next = cur;
                Widgets.CheckboxLabeled(cell, label, ref next);
                if (next != cur) setter(next);
                col++;
                if (col >= 2)
                {
                    col = 0;
                    y += 26f;
                }
            }
            if (col > 0) y += 26f;
            y += 8f;
        }

        private static void DrawEventsSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_Events", "Events, Spawn Rates & Death Retaliation"), w, ref y);

            s.baseMageChance = DrawSlider("baseMageChance", "Gifted (base mage) spawn multiplier:", s.baseMageChance.ToString("0.00"), null,
                s.baseMageChance, 0f, 5f, "0", "5", 0.05f, w, ref y, q);
            s.baseFighterChance = DrawSlider("baseFighterChance", "Physical Prodigy (base fighter) spawn multiplier:", s.baseFighterChance.ToString("0.00"), null,
                s.baseFighterChance, 0f, 5f, "0", "5", 0.05f, w, ref y, q);
            s.advMageChance = DrawSlider("advMageChance", "Trained Mage spawn multiplier:", s.advMageChance.ToString("0.00"), null,
                s.advMageChance, 0f, 5f, "0", "5", 0.05f, w, ref y, q);
            s.advFighterChance = DrawSlider("advFighterChance", "Trained Fighter spawn multiplier:", s.advFighterChance.ToString("0.00"), null,
                s.advFighterChance, 0f, 5f, "0", "5", 0.05f, w, ref y, q);
            s.supportTraitChance = DrawSlider("supportTraitChance", "Supporting magical bloodline trait chance:", s.supportTraitChance.ToString("0.00"), null,
                s.supportTraitChance, 0f, 1f, "0", "1", 0.01f, w, ref y, q);

            y += 6f;
            s.riftChallenge = DrawSlider("riftChallenge", "Elemental Rift incident challenge (0 = disabled):", ChallengeLabel(s.riftChallenge), null,
                s.riftChallenge, 0f, 3f, "0", "3", 1f, w, ref y, q);
            s.wanderingLichChallenge = DrawSlider("lichChallenge", "Wandering Lich incident challenge (0 = disabled):", ChallengeLabel(s.wanderingLichChallenge), null,
                s.wanderingLichChallenge, 0f, 3f, "0", "3", 1f, w, ref y, q);
            s.demonAssaultChallenge = DrawSlider("demonChallenge", "Demon Assault incident challenge (0 = disabled):", ChallengeLabel(s.demonAssaultChallenge), null,
                s.demonAssaultChallenge, 0f, 3f, "0", "3", 1f, w, ref y, q);

            y += 6f;
            DrawCheckbox("TM_DeathRetaliationIsLethal", "Downed enemy mage Death Retaliation is lethal", "TM_DeathRetaliationIsLethalDesc", ref s.deathRetaliationIsLethal, w, ref y, q);
            s.deathRetaliationChance = DrawSlider("TM_DeathRetaliationChance", "Death Retaliation trigger chance:", s.deathRetaliationChance.ToString("P0"), "TM_DeathRetaliationChanceDesc",
                s.deathRetaliationChance, 0f, 1f, "0%", "100%", 0.01f, w, ref y, q);
            s.deathRetaliationDelayFactor = DrawSlider("TM_DeathRetaliationDelay", "Death Retaliation countdown delay:", s.deathRetaliationDelayFactor.ToString("P0"), "TM_DeathRetaliationDelayDesc",
                s.deathRetaliationDelayFactor, 0.1f, 4f, "10%", "400%", 0.05f, w, ref y, q);
            s.deathExplosionRadius = DrawSlider("TM_DeathRetaliationRadius", "Death Retaliation blast radius:", $"{s.deathExplosionRadius:0.0}", null,
                s.deathExplosionRadius, 1f, 10f, "1", "10", 0.5f, w, ref y, q);
            y += 8f;
        }

        private static void DrawGolemsAndFactionsSection(Settings s, float w, ref float y, string q, bool showHeader)
        {
            if (showHeader) DrawSectionHeader(Tr("TM_SettingsTab_GolemsFactions", "Golems & Faction Distribution"), w, ref y);

            DrawCheckbox("TM_GolemScreenShake", "Enable Golem footstep & impact screen shake", null, ref s.golemScreenShake, w, ref y, q);
            DrawCheckbox("TM_ShowDormantFrames", "Show dormant Golem frames on Colonist Bar", null, ref s.showDormantFrames, w, ref y, q);
            DrawCheckbox("TM_ShowGolemsOnColonistBar", "Show active Golems on Colonist Bar", null, ref s.showGolemsOnColonistBar, w, ref y, q);

            y += 8f;
            float btnW = Mathf.Min(360f, w - 8f);
            if (MatchesFilter(q, Tr("TM_FactionOptions", "Faction Options"), "faction", "weights", "shaman", "tribe"))
            {
                Rect r1 = new Rect(4f, y, btnW, 30f);
                if (Widgets.ButtonText(r1, Tr("TM_FactionOptions", "Faction Class Multipliers & Per-Class Weights...")))
                    Find.WindowStack?.Add(new FactionOptionsWindow());
                if ("TM_FactionOptionsDesc".CanTranslate()) TooltipHandler.TipRegion(r1, "TM_FactionOptionsDesc".Translate());
                y += 36f;
            }
            if (MatchesFilter(q, Tr("TM_ModFactionOptions", "Modded Faction Tech Levels"), "faction", "tech"))
            {
                Rect r2 = new Rect(4f, y, btnW, 30f);
                if (Widgets.ButtonText(r2, Tr("TM_ModFactionOptions", "Modded Faction Tech-Level Overrides...")))
                    Find.WindowStack?.Add(new ModFactionTechOptionsWindow());
                if ("TM_ModFactionOptionsDesc".CanTranslate()) TooltipHandler.TipRegion(r2, "TM_ModFactionOptionsDesc".Translate());
                y += 36f;
            }
            if (MatchesFilter(q, Tr("TM_GolemOptions", "Golem Options"), "golem"))
            {
                Rect r3 = new Rect(4f, y, btnW, 30f);
                if (Widgets.ButtonText(r3, Tr("TM_GolemOptions", "Golem Options Window...")))
                    Find.WindowStack?.Add(new GolemOptionsWindow());
                if ("TM_GolemOptionsDesc".CanTranslate()) TooltipHandler.TipRegion(r3, "TM_GolemOptionsDesc".Translate());
                y += 36f;
            }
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
        }

        public static void ApplyDefaultPreset(Settings s)
        {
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
            s.autoShowAetherOverlayOnBuild = true;
            s.hardcoreAetherConservation = false;
            s.aetherViscosity = 1.0f;
            s.undeadAetherCoverageShare = 0.50f;
            s.undeadAetherDrainMultiplier = 1.0f;
            s.treeOfKnowledgeAetherDrainMultiplier = 1.0f;
            s.showGrimoireMilestoneAlert = true;
            s.showTacticalStatusAlerts = true;
            s.showWorkshopUpdateNotifications = true;
            s.maxClassesPerPawn = 2;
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
