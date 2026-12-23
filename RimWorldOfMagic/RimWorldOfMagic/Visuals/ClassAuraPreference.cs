using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// Per-pawn aura display selector shown in the Grimoire whenever a pawn has at least one class aura.
    /// Allows choosing Auto (default), Hidden, or any of the pawn's own unlocked disciplines/traits
    /// (persisted on CompClassProgression via TM_selectedAuraClassId).
    /// </summary>
    public static class ClassAuraPreference
    {
        public const string ModeAuto = "";
        public const string ModeNone = "__none__";

        public readonly struct AuraOption
        {
            public readonly string Id;
            public readonly string Label;
            public readonly Color Color;

            public AuraOption(string id, string label, Color color)
            {
                Id = id;
                Label = label;
                Color = color;
            }
        }

        public static string GetSelected(Pawn pawn)
        {
            return ClassIdentity.Component(pawn)?.SelectedAuraClassId ?? ModeAuto;
        }

        public static bool IsHidden(Pawn pawn)
        {
            return string.Equals(GetSelected(pawn), ModeNone, StringComparison.Ordinal);
        }

        public static bool HasSelectorFor(Pawn pawn)
        {
            if (pawn == null) return false;
            return GetAvailableOptions(pawn).Count > 0;
        }

        public static List<AuraOption> GetAvailableOptions(Pawn pawn)
        {
            var list = new List<AuraOption>();
            if (pawn == null) return list;

            var seen = new HashSet<string>(StringComparer.Ordinal);

            // 1. Class Progression disciplines (multiclass-aware, preserves order)
            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                foreach (var path in state.Disciplines)
                {
                    if (path == null || string.IsNullOrEmpty(path.ClassId)) continue;
                    if (!seen.Add(path.ClassId)) continue;

                    Color col;
                    if (!ClassAuraRenderer.TryGetBuiltInColor(path.ClassId, out col))
                    {
                        if (CustomClassProgression.IsCustomProfileId(path.ClassId) || path.ClassId == "rwom.wanderer")
                        {
                            Vocation voc = path.Domain == DisciplineDomain.WarriorMage ? Vocation.WarriorMage
                                : path.Domain == DisciplineDomain.Magic ? Vocation.Mage : Vocation.Warrior;
                            col = ClassAuraRenderer.GetDomainColor(voc);
                        }
                        else
                        {
                            continue;
                        }
                    }

                    string label = SafeDisciplineLabel(path);
                    list.Add(new AuraOption(path.ClassId, label, col));
                }
            }

            // 2. Classic traits (only those not already covered by a progression discipline of the same color/label)
            var traits = pawn.story?.traits?.allTraits;
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    Trait t = traits[i];
                    string defName = t?.def?.defName;
                    if (string.IsNullOrEmpty(defName)) continue;
                    if (!ClassAuraRenderer.TryGetBuiltInColor(defName, out Color col)) continue;
                    if (!seen.Add(defName)) continue;

                    string mappedLabel = t.LabelCap.NullOrEmpty() ? defName : t.LabelCap;
                    // Avoid duplicate entries when both beta profileId and classic trait exist on the same pawn
                    bool dup = false;
                    for (int j = 0; j < list.Count; j++)
                    {
                        if (string.Equals(list[j].Label, mappedLabel, StringComparison.OrdinalIgnoreCase))
                        {
                            dup = true;
                            break;
                        }
                    }
                    if (!dup)
                        list.Add(new AuraOption(defName, mappedLabel, col));
                }
            }

            return list;
        }

        public static bool SetSelected(Pawn pawn, string auraId)
        {
            var comp = ClassIdentity.Component(pawn);
            if (comp == null) return false;

            string normalized = string.IsNullOrEmpty(auraId) ? ModeAuto : auraId;
            if (normalized != ModeAuto && normalized != ModeNone)
            {
                var options = GetAvailableOptions(pawn);
                bool owned = false;
                for (int i = 0; i < options.Count; i++)
                {
                    if (string.Equals(options[i].Id, normalized, StringComparison.Ordinal))
                    {
                        owned = true;
                        break;
                    }
                }
                if (!owned) return false;
            }

            comp.SelectedAuraClassId = normalized == ModeAuto ? null : normalized;
            ClassAuraRenderer.InvalidateCache(pawn);
            return true;
        }

        public static bool TryResolveSelectedColor(Pawn pawn, out Color color)
        {
            color = default;
            string selected = GetSelected(pawn);
            if (string.IsNullOrEmpty(selected) || selected == ModeNone)
                return false;

            var options = GetAvailableOptions(pawn);
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Id, selected, StringComparison.Ordinal))
                {
                    color = options[i].Color;
                    return true;
                }
            }

            return false;
        }

        public static bool TryResolveSelectedSchool(Pawn pawn, out TM_VisualSchool school)
        {
            school = TM_VisualSchool.Arcane;
            string selected = GetSelected(pawn);
            if (string.IsNullOrEmpty(selected) || selected == ModeNone)
                return false;

            var options = GetAvailableOptions(pawn);
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i].Id, selected, StringComparison.Ordinal))
                {
                    if (TM_SchoolVisualProfile.TryClassifyDisciplineSchool(selected, out school))
                        return true;
                    school = TM_VisualSchool.Arcane;
                    return true;
                }
            }

            return false;
        }

        public static void DrawGrimoireSelector(Pawn pawn, Rect rect)
        {
            var options = GetAvailableOptions(pawn);
            if (options.Count == 0) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;

            try
            {
                Text.Font = GameFont.Tiny;
                GUI.color = Utils.TMIsekaiUI.LabelGold;
                string header = Tr("TM_AuraSelector_Header", "Class Aura Display");
                Widgets.Label(new Rect(rect.x, rect.y, rect.width, 18f), header);

                string selected = GetSelected(pawn);
                string autoLabel = Tr("TM_AuraSelector_Auto", "Auto (Default)");
                string hiddenLabel = Tr("TM_AuraSelector_Hidden", "Hidden");

                string curLabel = autoLabel;
                Color swCol = Color.clear;
                bool hasSwatch = false;

                if (selected == ModeNone)
                {
                    curLabel = hiddenLabel;
                }
                else if (!string.IsNullOrEmpty(selected))
                {
                    for (int i = 0; i < options.Count; i++)
                    {
                        if (string.Equals(options[i].Id, selected, StringComparison.Ordinal))
                        {
                            curLabel = options[i].Label;
                            swCol = options[i].Color;
                            hasSwatch = true;
                            break;
                        }
                    }
                }
                else if (ClassAuraRenderer.TryResolveColor(pawn, out Color autoCol))
                {
                    swCol = autoCol;
                    hasSwatch = true;
                }

                Rect swatch = new Rect(rect.x, rect.y + 21f, 18f, 18f);
                Widgets.DrawBoxSolid(swatch, hasSwatch ? swCol : new Color(0.18f, 0.18f, 0.18f, 0.85f));
                GUI.color = hasSwatch ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.8f);
                Widgets.DrawBox(swatch, 1);

                Rect btn = new Rect(rect.x + 24f, rect.y + 19f, rect.width - 24f, 22f);
                if (Widgets.ButtonText(btn, curLabel))
                {
                    var menu = new List<FloatMenuOption>
                    {
                        new FloatMenuOption(autoLabel, () => SetSelected(pawn, ModeAuto)),
                        new FloatMenuOption(hiddenLabel, () => SetSelected(pawn, ModeNone))
                    };

                    for (int i = 0; i < options.Count; i++)
                    {
                        AuraOption opt = options[i];
                        menu.Add(new FloatMenuOption("✦ " + opt.Label, () => SetSelected(pawn, opt.Id)));
                    }

                    Find.WindowStack?.Add(new FloatMenu(menu));
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static string SafeDisciplineLabel(DisciplineProgress path)
        {
            try
            {
                string label = ClassIdentity.DisplayLabel(path);
                if (!string.IsNullOrEmpty(label))
                    return label.CapitalizeFirst();
            }
            catch { }
            return path.ClassId;
        }

        private static string Tr(string key, string fallback)
        {
            return LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.Translate().Resolve()
                : fallback;
        }
    }
}
