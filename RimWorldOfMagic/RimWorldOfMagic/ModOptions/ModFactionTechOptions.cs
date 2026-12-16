using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.Factions;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public static class ModFactionTechSettings
    {
        public static readonly string[] KnownModFactionDefNames =
        {
            "Seers",
            "TM_DarkCoven",
            "TM_WarriorOrder",
            "TM_AssassinGuild",
            "TM_MageHunters",
            "TM_SkeletalFaction",
            "TM_ElementalFaction",
            "TM_SummonedFaction"
        };

        public static readonly TechLevel[] SelectableTechLevels =
        {
            TechLevel.Neolithic,
            TechLevel.Medieval,
            TechLevel.Industrial,
            TechLevel.Spacer,
            TechLevel.Ultra,
            TechLevel.Archotech
        };

        private static readonly Dictionary<string, TechLevel> originalTechLevels = new Dictionary<string, TechLevel>();

        public static bool IsSelectable(TechLevel level)
        {
            for (int i = 0; i < SelectableTechLevels.Length; i++)
            {
                if (SelectableTechLevels[i] == level) return true;
            }
            return false;
        }

        public static List<FactionDef> GetModFactions()
        {
            var result = new List<FactionDef>();
            var seen = new HashSet<string>();

            for (int i = 0; i < KnownModFactionDefNames.Length; i++)
            {
                var def = DefDatabase<FactionDef>.GetNamedSilentFail(KnownModFactionDefNames[i]);
                if (def != null && !def.isPlayer && seen.Add(def.defName))
                {
                    CaptureOriginal(def);
                    result.Add(def);
                }
            }

            var modContent = Controller.Instance?.Content;
            if (modContent != null)
            {
                foreach (var def in DefDatabase<FactionDef>.AllDefsListForReading)
                {
                    if (def != null && !def.isPlayer && def.modContentPack == modContent && seen.Add(def.defName))
                    {
                        CaptureOriginal(def);
                        result.Add(def);
                    }
                }
            }

            return result;
        }

        public static TechLevel GetOriginal(FactionDef def)
        {
            if (def == null) return TechLevel.Undefined;
            CaptureOriginal(def);
            return !string.IsNullOrEmpty(def.defName) && originalTechLevels.TryGetValue(def.defName, out TechLevel original)
                ? original
                : def.techLevel;
        }

        private static void CaptureOriginal(FactionDef def)
        {
            if (def != null && !string.IsNullOrEmpty(def.defName) && !originalTechLevels.ContainsKey(def.defName))
            {
                originalTechLevels[def.defName] = def.techLevel;
            }
        }

        public static TechLevel? GetOverride(string defName)
        {
            var overrides = Settings.Instance?.FactionTechLevelOverrides;
            if (string.IsNullOrEmpty(defName) || overrides == null) return null;
            if (overrides.TryGetValue(defName, out string raw)
                && !string.IsNullOrEmpty(raw)
                && Enum.TryParse(raw, out TechLevel parsed)
                && IsSelectable(parsed))
            {
                return parsed;
            }
            return null;
        }

        public static void SetOverride(string defName, TechLevel? level)
        {
            if (string.IsNullOrEmpty(defName) || Settings.Instance == null) return;
            if (Settings.Instance.FactionTechLevelOverrides == null)
            {
                Settings.Instance.FactionTechLevelOverrides = new Dictionary<string, string>();
            }

            if (level.HasValue && IsSelectable(level.Value))
            {
                Settings.Instance.FactionTechLevelOverrides[defName] = level.Value.ToString();
            }
            else
            {
                Settings.Instance.FactionTechLevelOverrides.Remove(defName);
            }

            var def = DefDatabase<FactionDef>.GetNamedSilentFail(defName);
            if (def != null)
            {
                ApplyToDef(def);
            }
        }

        public static void ApplyAll()
        {
            if (Settings.Instance != null && Settings.Instance.FactionTechLevelOverrides == null)
            {
                Settings.Instance.FactionTechLevelOverrides = new Dictionary<string, string>();
            }

            var factions = GetModFactions();
            for (int i = 0; i < factions.Count; i++)
            {
                ApplyToDef(factions[i]);
            }
        }

        public static void SetAllVisible(TechLevel level)
        {
            if (!IsSelectable(level)) return;
            var factions = GetModFactions();
            for (int i = 0; i < factions.Count; i++)
            {
                if (!factions[i].hidden)
                {
                    SetOverride(factions[i].defName, level);
                }
            }
        }

        public static void ResetAll()
        {
            if (Settings.Instance?.FactionTechLevelOverrides != null)
            {
                Settings.Instance.FactionTechLevelOverrides.Clear();
            }
            ApplyAll();
        }

        internal static void ResetOriginalCacheForTests()
        {
            FactionLowTechLoadoutAdapter.ResetSnapshotsForTests();
            originalTechLevels.Clear();
        }

        public static TechLevel GetEffectiveTechLevel(FactionDef def, out bool isAutoWorldAdapted, out bool hasLowTechConstraint)
        {
            isAutoWorldAdapted = false;
            hasLowTechConstraint = false;
            if (def == null) return TechLevel.Undefined;

            CaptureOriginal(def);
            TechLevel original = originalTechLevels[def.defName];
            TechLevel? chosen = GetOverride(def.defName);
            bool hasWorldCap = FactionLowTechLoadoutAdapter.TryGetActiveWorldTechLevelCap(out TechLevel worldCap)
                && IsSelectable(worldCap);

            if (chosen.HasValue)
            {
                hasLowTechConstraint = chosen.Value < TechLevel.Industrial || (hasWorldCap && worldCap < TechLevel.Industrial);
                return chosen.Value;
            }

            if (hasWorldCap
                && !def.hidden
                && Settings.Instance?.AutoAdaptFactionsToWorldTechLevel != false
                && worldCap < TechLevel.Industrial)
            {
                hasLowTechConstraint = true;
                if (worldCap < original)
                {
                    isAutoWorldAdapted = true;
                    return worldCap;
                }
            }

            return original;
        }

        private static void ApplyToDef(FactionDef def)
        {
            if (def == null) return;
            CaptureOriginal(def);
            def.techLevel = GetEffectiveTechLevel(def, out _, out bool hasLowTechConstraint);
            FactionLowTechLoadoutAdapter.ApplyForFaction(def, hasLowTechConstraint);
        }
    }

    public class ModFactionTechOptionsWindow : Window
    {
        public override Vector2 InitialSize => new Vector2(600f, 560f);
        private Vector2 scrollPosition = Vector2.zero;

        public ModFactionTechOptionsWindow()
        {
            base.closeOnCancel = true;
            base.doCloseButton = true;
            base.doCloseX = true;
            base.absorbInputAroundWindow = true;
            base.forcePause = true;
        }

        public override void PostClose()
        {
            base.PostClose();
            Settings.Instance?.Write();
        }

        public override void DoWindowContents(Rect inRect)
        {
            var factions = ModFactionTechSettings.GetModFactions();
            float curY = inRect.y;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, curY, inRect.width, 32f), "TM_ModFactionOptions".Translate());
            curY += 36f;

            Text.Font = GameFont.Small;
            GUI.color = Color.gray;
            string info = "TM_ModFactionTechInfo".Translate();
            float infoHeight = Text.CalcHeight(info, inRect.width);
            Widgets.Label(new Rect(inRect.x, curY, inRect.width, infoHeight), info);
            GUI.color = Color.white;
            curY += infoHeight + 8f;

            if (Settings.Instance != null)
            {
                bool autoWorld = Settings.Instance.AutoAdaptFactionsToWorldTechLevel;
                bool prevAuto = autoWorld;
                Rect autoRect = new Rect(inRect.x, curY, inRect.width, 28f);
                Widgets.CheckboxLabeled(autoRect, "TM_ModFactionTechAutoWorld".Translate(), ref autoWorld);
                if ("TM_ModFactionTechAutoWorldDesc".CanTranslate())
                    TooltipHandler.TipRegion(autoRect, "TM_ModFactionTechAutoWorldDesc".Translate());
                if (autoWorld != prevAuto)
                {
                    Settings.Instance.AutoAdaptFactionsToWorldTechLevel = autoWorld;
                    ModFactionTechSettings.ApplyAll();
                }
                curY += 32f;
            }

            float bottomButtonsHeight = 36f;
            float closeButtonReserve = 48f;
            Rect listOuterRect = new Rect(inRect.x, curY, inRect.width, Math.Max(100f, inRect.yMax - curY - bottomButtonsHeight - closeButtonReserve));
            float rowHeight = 32f;
            Rect listInnerRect = new Rect(0f, 0f, listOuterRect.width - 16f, Math.Max(listOuterRect.height, factions.Count * (rowHeight + 4f) + 8f));

            Widgets.BeginScrollView(listOuterRect, ref scrollPosition, listInnerRect);
            float y = 0f;
            for (int i = 0; i < factions.Count; i++)
            {
                var def = factions[i];
                Rect rowRect = new Rect(0f, y, listInnerRect.width, rowHeight);
                if (i % 2 == 1) Widgets.DrawLightHighlight(rowRect);

                string label = def.LabelCap;
                if (def.hidden)
                {
                    label += " (" + "TM_ModFactionTechHidden".Translate() + ")";
                }

                Rect labelRect = new Rect(rowRect.x + 6f, rowRect.y + 4f, rowRect.width * 0.52f, rowHeight - 6f);
                Widgets.Label(labelRect, label);

                TechLevel original = ModFactionTechSettings.GetOriginal(def);
                TechLevel? chosen = ModFactionTechSettings.GetOverride(def.defName);
                TechLevel effective = ModFactionTechSettings.GetEffectiveTechLevel(def, out bool isAutoAdapted, out _);
                string btnLabel = chosen.HasValue
                    ? chosen.Value.ToStringHuman().CapitalizeFirst()
                    : isAutoAdapted
                        ? "TM_ModFactionTechAutoBadge".Translate(effective.ToStringHuman().CapitalizeFirst()).ToString()
                        : "TM_ModFactionTechDefault".Translate(original.ToStringHuman().CapitalizeFirst()).ToString();

                Rect btnRect = new Rect(rowRect.xMax - rowRect.width * 0.45f, rowRect.y + 2f, rowRect.width * 0.44f, rowHeight - 4f);
                if (Widgets.ButtonText(btnRect, btnLabel))
                {
                    OpenTechMenu(def, original);
                }

                y += rowHeight + 4f;
            }
            Widgets.EndScrollView();

            float btnY = listOuterRect.yMax + 8f;
            Rect medievalBtn = new Rect(inRect.x, btnY, 195f, 30f);
            if (Widgets.ButtonText(medievalBtn, "TM_ModFactionTechAllMedieval".Translate()))
            {
                ModFactionTechSettings.SetAllVisible(TechLevel.Medieval);
            }

            Rect neolithicBtn = new Rect(medievalBtn.xMax + 8f, btnY, 195f, 30f);
            if (Widgets.ButtonText(neolithicBtn, "TM_ModFactionTechAllNeolithic".Translate()))
            {
                ModFactionTechSettings.SetAllVisible(TechLevel.Neolithic);
            }

            Rect resetBtn = new Rect(neolithicBtn.xMax + 8f, btnY, 136f, 30f);
            if (Widgets.ButtonText(resetBtn, "Default"))
            {
                ModFactionTechSettings.ResetAll();
            }
        }

        private static void OpenTechMenu(FactionDef def, TechLevel original)
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption(
                    "TM_ModFactionTechDefault".Translate(original.ToStringHuman().CapitalizeFirst()),
                    () => ModFactionTechSettings.SetOverride(def.defName, null))
            };

            for (int i = 0; i < ModFactionTechSettings.SelectableTechLevels.Length; i++)
            {
                TechLevel level = ModFactionTechSettings.SelectableTechLevels[i];
                options.Add(new FloatMenuOption(
                    level.ToStringHuman().CapitalizeFirst(),
                    () => ModFactionTechSettings.SetOverride(def.defName, level)));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
