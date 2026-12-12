using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public class FactionOptionsWindow : Window
    {
        public override Vector2 InitialSize => new Vector2(720f, 660f);
        public static float HeaderSize = 28f;
        public static float TextSize = 22f;

        public Vector2 scrollPosition = Vector2.zero;
        private bool showHiddenFactions = false;
        private readonly FactionDictionary fDic = new FactionDictionary();

        public FactionOptionsWindow()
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

        private List<string> BuildDisplayedFactionKeys()
        {
            if (Settings.Instance.FactionFighterSettings == null
                || Settings.Instance.FactionMageSettings == null
                || Settings.Instance.FactionFighterSettings.Count == 0
                || Settings.Instance.FactionFighterSettings.Count != Settings.Instance.FactionMageSettings.Count)
            {
                FactionDictionary.InitializeFactionSettings();
            }

            var ordered = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (string key in Settings.Instance.FactionFighterSettings.Keys)
            {
                if (!string.IsNullOrEmpty(key) && seen.Add(key))
                {
                    ordered.Add(key);
                }
            }

            foreach (FactionDef def in DefDatabase<FactionDef>.AllDefsListForReading)
            {
                if (def == null || def.isPlayer || string.IsNullOrEmpty(def.defName)) continue;
                if (!showHiddenFactions && def.hidden) continue;
                if (!Settings.Instance.FactionFighterSettings.ContainsKey(def.defName))
                {
                    float defaultFighter = def.defName == "Seers" ? 1.5f : 1f;
                    float defaultMage = def.defName == "Seers" ? 2.2f : 1f;
                    fDic.SetFactionSettings(def.defName, defaultFighter, defaultMage);
                }
                if (seen.Add(def.defName))
                {
                    ordered.Add(def.defName);
                }
            }

            if (!showHiddenFactions)
            {
                ordered.RemoveAll(k =>
                {
                    var def = DefDatabase<FactionDef>.GetNamedSilentFail(k);
                    return def != null && def.hidden;
                });
            }

            return ordered;
        }

        public override void DoWindowContents(Rect inRect)
        {
            List<string> factions = BuildDisplayedFactionKeys();
            float curY = inRect.y;

            Text.Font = GameFont.Medium;
            float titleW = Text.CalcSize("TM_FactionOptions".Translate()).x;
            Widgets.Label(new Rect(inRect.x + (inRect.width - titleW) * 0.5f, curY, titleW + 16f, HeaderSize),
                "TM_FactionOptions".Translate());
            curY += HeaderSize + 4f;

            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            string subtitle = "TM_FactionOptionsWeightsSubtitle".Translate();
            float subH = Mathf.Max(18f, Text.CalcHeight(subtitle, inRect.width));
            Widgets.Label(new Rect(inRect.x, curY, inRect.width, subH), subtitle);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            curY += subH + 6f;

            Rect hiddenToggleRect = new Rect(inRect.x, curY, 280f, 24f);
            Widgets.CheckboxLabeled(hiddenToggleRect, "TM_FactionOptionsShowHidden".Translate(), ref showHiddenFactions);
            curY += 28f;
            Widgets.DrawLineHorizontal(inRect.x, curY - 2f, inRect.width);

            float bottomToolbarH = 34f;
            float closeReserve = 48f;
            Rect listOuterRect = new Rect(inRect.x, curY, inRect.width,
                Mathf.Max(120f, inRect.yMax - curY - bottomToolbarH - closeReserve));

            float cardHeight = 64f;
            Rect listInnerRect = new Rect(0f, 0f, listOuterRect.width - 18f,
                Mathf.Max(listOuterRect.height, factions.Count * cardHeight + 8f));

            Widgets.BeginScrollView(listOuterRect, ref scrollPosition, listInnerRect);
            float y = 2f;
            float halfSliderW = (listInnerRect.width - 24f) * 0.5f;

            for (int i = 0; i < factions.Count; i++)
            {
                string key = factions[i];
                FactionDef def = DefDatabase<FactionDef>.GetNamedSilentFail(key);
                Rect card = new Rect(0f, y, listInnerRect.width, cardHeight - 4f);
                if (i % 2 == 1) Widgets.DrawLightHighlight(card);

                string displayName = def != null && !string.IsNullOrEmpty(def.label)
                    ? $"{def.LabelCap} ({key})"
                    : key;
                if (def != null && def.techLevel != TechLevel.Undefined)
                {
                    displayName += $"  [{def.techLevel.ToStringHuman().CapitalizeFirst()}]";
                }
                if (def != null && def.hidden)
                {
                    displayName += $" ({("TM_ModFactionTechHidden".Translate())})";
                }

                Widgets.Label(new Rect(card.x + 6f, card.y + 3f, card.width - 170f, 24f), displayName);

                int overrideCount = FactionClassWeightSettings.CountOverridesForFaction(key);
                string classesBtnLabel = overrideCount > 0
                    ? "TM_FactionClassWeightsBtnCount".Translate(overrideCount).ToString()
                    : "TM_FactionClassWeightsBtn".Translate().ToString();
                Rect classesBtnRect = new Rect(card.xMax - 156f, card.y + 2f, 150f, 24f);
                GUI.color = overrideCount > 0 ? Color.yellow : Color.white;
                if (Widgets.ButtonText(classesBtnRect, classesBtnLabel))
                {
                    Find.WindowStack.Add(new FactionClassWeightsWindow(key));
                }
                GUI.color = Color.white;

                float mage = Settings.Instance.FactionMageSettings.TryGetValue(key, out float mv) ? mv : 1f;
                float fighter = Settings.Instance.FactionFighterSettings.TryGetValue(key, out float fv) ? fv : 1f;

                Rect mageSlider = new Rect(card.x + 6f, card.y + 30f, halfSliderW, 26f);
                GUI.color = Color.magenta;
                float newMage = Widgets.HorizontalSlider(mageSlider, mage, 0f, 5f, false,
                    "Mages: " + mage.ToString("P0"), "0", "5", 0.1f);

                Rect fighterSlider = new Rect(mageSlider.xMax + 12f, card.y + 30f, halfSliderW, 26f);
                GUI.color = Color.green;
                float newFighter = Widgets.HorizontalSlider(fighterSlider, fighter, 0f, 5f, false,
                    "Fighters: " + fighter.ToString("P0"), "0", "5", 0.1f);
                GUI.color = Color.white;

                if (Mathf.Abs(newMage - mage) >= 0.001f || Mathf.Abs(newFighter - fighter) >= 0.001f)
                {
                    fDic.SetFactionSettings(key, newFighter, newMage);
                }

                Widgets.DrawLineHorizontal(card.x, card.yMax + 1f, card.width);
                y += cardHeight;
            }
            Widgets.EndScrollView();

            // Bottom Action Bar
            float barY = listOuterRect.yMax + 6f;
            float bx = inRect.x;
            if (Widgets.ButtonText(new Rect(bx, barY, 130f, 28f), "Default"))
            {
                Settings.Instance.FactionFighterSettings.Clear();
                FactionDictionary.InitializeFactionSettings();
            }
            bx += 138f;

            if (Widgets.ButtonText(new Rect(bx, barY, 270f, 28f), "TM_FactionClassWeightsAutoTechAll".Translate()))
            {
                var targetDefs = factions
                    .Select(k => DefDatabase<FactionDef>.GetNamedSilentFail(k))
                    .Where(d => d != null);
                FactionClassWeightSettings.ApplyTechPresetsToAllFactions(targetDefs);
            }
            bx += 278f;

            int totalWeightOverrides = Settings.Instance.FactionClassWeights?.Count ?? 0;
            GUI.enabled = totalWeightOverrides > 0;
            if (Widgets.ButtonText(new Rect(bx, barY, 210f, 28f), "TM_FactionClassWeightsResetAll".Translate()) && totalWeightOverrides > 0)
            {
                FactionClassWeightSettings.ResetAll();
            }
            GUI.enabled = true;
        }

        public static class UIHelper
        {
            public static Rect GetRowRect(Rect inRect, float rowHeight, int row)
            {
                float y = rowHeight * (float)row;
                return new Rect(inRect.x, y, inRect.width, rowHeight);
            }
        }
    }
}
