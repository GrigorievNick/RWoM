using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Utils
{
    public static class ColonistBarClassIcons
    {
        public sealed class ResolvedIcon
        {
            public Texture2D Texture;
            public string Tooltip;
        }

        private static readonly Dictionary<string, string> TraitToIconName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Sheet 1
            ["InnerFire"] = "InnerFire",
            ["Necromancer"] = "Necromancer",
            ["Druid"] = "Druid",
            ["Gladiator"] = "Gladiator",
            ["TM_Sniper"] = "TM_Sniper",
            ["TM_Golemancer"] = "TM_Golemancer",
            // Sheet 2
            ["HeartOfFrost"] = "HeartOfFrost",
            ["StormBorn"] = "StormBorn",
            ["Arcanist"] = "Arcanist",
            ["Chronomancer"] = "Chronomancer",
            ["Enchanter"] = "Enchanter",
            ["ChaosMage"] = "ChaosMage",
            // Sheet 3
            ["Paladin"] = "Paladin",
            ["Priest"] = "Priest",
            ["TM_Brightmage"] = "TM_Brightmage",
            ["TM_Bard"] = "TM_Bard",
            ["TM_Shaman"] = "TM_Shaman",
            ["Summoner"] = "Summoner",
            // Sheet 4
            ["Lich"] = "Lich",
            ["Succubus"] = "Succubus",
            ["Warlock"] = "Warlock",
            ["BloodMage"] = "BloodMage",
            ["Geomancer"] = "Geomancer",
            ["Technomancer"] = "Technomancer",
            // Sheet 5
            ["Bladedancer"] = "Bladedancer",
            ["Ranger"] = "Ranger",
            ["Faceless"] = "Faceless",
            ["TM_Psionic"] = "TM_Psionic",
            ["DeathKnight"] = "DeathKnight",
            ["TM_Monk"] = "TM_Monk",
            // Sheet 6
            ["TM_Commander"] = "TM_Commander",
            ["TM_SuperSoldier"] = "TM_SuperSoldier",
            ["TM_Apothecary"] = "TM_Apothecary",
            ["TM_Empath"] = "TM_Empath",
            ["TM_TheShadow"] = "TM_TheShadow",
            ["TM_WeatherMage"] = "TM_WeatherMage",
            // Sheet 7
            ["TM_Wanderer"] = "TM_Wanderer",
            ["TM_Wayfarer"] = "TM_Wayfarer",
            ["TM_Possessor"] = "TM_Spirit",
            ["TM_Possessed"] = "TM_Spirit",
        };

        private static readonly Dictionary<string, string> ProfileIdToIconName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["rwom.fire"] = "InnerFire",
            ["rwom.ice"] = "HeartOfFrost",
            ["rwom.lightning"] = "StormBorn",
            ["rwom.arcanist"] = "Arcanist",
            ["rwom.chronomancer"] = "Chronomancer",
            ["rwom.enchanter"] = "Enchanter",
            ["rwom.chaos"] = "ChaosMage",
            ["rwom.paladin"] = "Paladin",
            ["rwom.priest"] = "Priest",
            ["rwom.brightmage"] = "TM_Brightmage",
            ["rwom.bard"] = "TM_Bard",
            ["rwom.shaman"] = "TM_Shaman",
            ["rwom.summoner"] = "Summoner",
            ["rwom.necromancer"] = "Necromancer",
            ["rwom.lich"] = "Lich",
            ["rwom.succubus"] = "Succubus",
            ["rwom.warlock"] = "Warlock",
            ["rwom.bloodmage"] = "BloodMage",
            ["rwom.geomancer"] = "Geomancer",
            ["rwom.technomancer"] = "Technomancer",
            ["rwom.druid"] = "Druid",
            ["rwom.golemancer"] = "TM_Golemancer",
            ["rwom.empath"] = "TM_Empath",
            ["rwom.shadow"] = "TM_TheShadow",
            ["rwom.weather"] = "TM_WeatherMage",
            ["rwom.wanderer"] = "TM_Wanderer",
            ["rwom.gladiator"] = "Gladiator",
            ["rwom.sniper"] = "TM_Sniper",
            ["rwom.bladedancer"] = "Bladedancer",
            ["rwom.ranger"] = "Ranger",
            ["rwom.faceless"] = "Faceless",
            ["rwom.psionic"] = "TM_Psionic",
            ["rwom.deathknight"] = "DeathKnight",
            ["rwom.monk"] = "TM_Monk",
            ["rwom.commander"] = "TM_Commander",
            ["rwom.supersoldier"] = "TM_SuperSoldier",
            ["rwom.apothecary"] = "TM_Apothecary",
            ["rwom.wayfarer"] = "TM_Wayfarer",
        };

        private sealed class CachedEntry
        {
            public int TraitCount;
            public int ProgRevision;
            public bool Undead;
            public bool ShowEnabled;
            public ResolvedIcon Icon;
        }

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, CachedEntry> PawnCache = new Dictionary<int, CachedEntry>();

        [ThreadStatic] private static Stack<Pawn> activePawnStack;
        [ThreadStatic] private static bool drawnForActive;
        [ThreadStatic] private static Pawn activeMapLabelPawn;

        public static void BeginColonist(Pawn colonist)
        {
            if (activePawnStack == null) activePawnStack = new Stack<Pawn>();
            activePawnStack.Push(colonist);
            drawnForActive = false;
        }

        public static void EndColonist()
        {
            if (activePawnStack != null && activePawnStack.Count > 0)
                activePawnStack.Pop();
            if (activePawnStack == null || activePawnStack.Count == 0)
                drawnForActive = false;
        }

        public static void BeginMapLabel(Pawn pawn) => activeMapLabelPawn = pawn;
        public static void EndMapLabel(Pawn pawn)
        {
            if (ReferenceEquals(activeMapLabelPawn, pawn))
                activeMapLabelPawn = null;
        }
        public static bool IsInsideVectorMapLabel(Pawn pawn) => ReferenceEquals(activeMapLabelPawn, pawn);

        public static bool ShouldDrawOnMapLabel(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned) return false;
            var s = ModOptions.Settings.Instance;
            if (s == null) return false;
            if (pawn.Faction == Faction.OfPlayer)
                return s.showClassIconOnColonistBar;
            if (pawn.Faction != null && !pawn.Faction.HostileTo(Faction.OfPlayer))
                return s.AIFriendlyMarking;
            bool isMagic = pawn.GetCompAbilityUserMagic()?.IsMagicUser == true;
            bool isMight = pawn.GetCompAbilityUserMight()?.IsMightUser == true;
            if (isMight && !isMagic)
                return s.AIFighterMarking;
            return s.AIMarking;
        }

        public static bool IsDrawingColonist(Pawn pawn) =>
            pawn != null && activePawnStack != null && activePawnStack.Count > 0 && ReferenceEquals(activePawnStack.Peek(), pawn);

        public static Pawn PeekColonist() =>
            activePawnStack != null && activePawnStack.Count > 0 ? activePawnStack.Peek() : null;

        public static Texture2D GetIconTexture(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            if (TextureCache.TryGetValue(iconName, out Texture2D cached)) return cached;
            Texture2D tex = ContentFinder<Texture2D>.Get("UI/ClassIcons/" + iconName, false);
            TextureCache[iconName] = tex;
            return tex;
        }

        public static ResolvedIcon Resolve(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return null;
            int tCount = pawn.story?.traits?.allTraits?.Count ?? -1;
            int pRev = pawn.GetComp<CompClassProgression>()?.State?.Revision ?? -1;
            bool undead = pawn.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadHD);
            bool show = ModOptions.Settings.Instance.showClassIconOnColonistBar;

            if (PawnCache.TryGetValue(pawn.thingIDNumber, out var entry)
                && entry.TraitCount == tCount
                && entry.ProgRevision == pRev
                && entry.Undead == undead
                && entry.ShowEnabled == show)
            {
                return entry.Icon;
            }

            ResolvedIcon resolved = ResolveUncached(pawn);
            PawnCache[pawn.thingIDNumber] = new CachedEntry
            {
                TraitCount = tCount,
                ProgRevision = pRev,
                Undead = undead,
                ShowEnabled = show,
                Icon = resolved
            };
            return resolved;
        }

        private static ResolvedIcon ResolveUncached(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return null;
            if (!ModOptions.Settings.Instance.showClassIconOnColonistBar)
            {
                if (pawn.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadHD))
                {
                    var uTex = GetIconTexture("TM_Undead") ?? TM_MatPool.Icon_Undead;
                    if (uTex != null) return new ResolvedIcon { Texture = uTex, Tooltip = "TM_Icon_Undead".Translate() };
                }
                return null;
            }

            if (pawn.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadHD))
            {
                var uTex = GetIconTexture("TM_Undead") ?? TM_MatPool.Icon_Undead;
                if (uTex != null) return new ResolvedIcon { Texture = uTex, Tooltip = "TM_Icon_Undead".Translate() };
            }

            string primaryIconName = null;
            Texture2D fallbackTex = null;
            var classLabels = new List<string>();

            // 1. Beta Class Progression (works even when no legacy trait is attached yet)
            try
            {
                var compProg = pawn.GetComp<CompClassProgression>();
                var state = compProg?.State;
                if (state != null)
                {
                    var disciplines = state.Disciplines;
                    if (disciplines != null)
                    {
                        for (int i = 0; i < disciplines.Count; i++)
                        {
                            var dp = disciplines[i];
                            if (dp == null || string.IsNullOrEmpty(dp.ClassId)) continue;
                            if (primaryIconName == null && ProfileIdToIconName.TryGetValue(dp.ClassId, out string pIcon))
                                primaryIconName = pIcon;
                            string lbl = ClassIdentity.DisciplineLabel(dp.ClassId);
                            if (string.IsNullOrEmpty(lbl)) lbl = dp.ClassId;
                            if (!classLabels.Any(x => string.Equals(x, lbl, StringComparison.OrdinalIgnoreCase)))
                                classLabels.Add(lbl);
                        }
                    }
                    if (primaryIconName == null && state.Vocation != Vocation.None)
                    {
                        primaryIconName = state.Vocation == Vocation.Warrior ? "TM_CustomFighter" : "TM_CustomMage";
                    }
                }
            }
            catch (Exception ex) { Log.Warning("[ColonistBarClassIcons] " + ex.Message); }

            // 2. Classic / Legacy traits (including Lich, Spirit, custom classes)
            var traits = pawn.story?.traits?.allTraits;
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    TraitDef td = traits[i]?.def;
                    if (td == null) continue;
                    if (TraitToIconName.TryGetValue(td.defName, out string iconName))
                    {
                        if (primaryIconName == null) primaryIconName = iconName;
                        string label = traits[i].LabelCap ?? td.defName;
                        if (!classLabels.Any(x => string.Equals(x, label, StringComparison.OrdinalIgnoreCase)))
                            classLabels.Add(label);
                    }
                    else if (TraitIconMap.ContainsKey(td))
                    {
                        var legacy = TraitIconMap.Get(td);
                        if (fallbackTex == null) fallbackTex = legacy?.IconTexture;
                        if (primaryIconName == null && legacy != null)
                            primaryIconName = legacy.IconType == "TM_Icon_Fighter" ? "TM_CustomFighter" : "TM_CustomMage";
                        string label = traits[i].LabelCap ?? td.defName;
                        if (!classLabels.Any(x => string.Equals(x, label, StringComparison.OrdinalIgnoreCase)))
                            classLabels.Add(label);
                    }
                }
            }

            if (primaryIconName == null && fallbackTex == null) return null;
            Texture2D finalTex = GetIconTexture(primaryIconName) ?? fallbackTex;
            if (finalTex == null) return null;

            string tooltip = classLabels.Count > 0
                ? string.Join("\n", classLabels)
                : (primaryIconName ?? string.Empty);

            return new ResolvedIcon { Texture = finalTex, Tooltip = tooltip };
        }

        public static bool TryDrawLeftOfLabel(Pawn pawn, ref Vector2 pos, float alpha, float truncateToWidth, GameFont font)
        {
            bool isBar = IsDrawingColonist(pawn);
            if (isBar && drawnForActive) return false;
            if (!isBar && !ShouldDrawOnMapLabel(pawn)) return false;
            var resolved = Resolve(pawn);
            if (resolved?.Texture == null) return false;

            float scale = isBar && Find.ColonistBar != null ? Find.ColonistBar.Scale : 1f;
            float sizeSetting = Mathf.Clamp(ModOptions.Settings.Instance.classIconSize, 0.5f, 2.0f);
            float baseSize = font == GameFont.Tiny ? 14f : 15f;
            float iconSize = Mathf.Clamp(baseSize * scale * sizeSetting, 10f, 22f);
            float gap = 3f * scale;
            float totalShift = iconSize + gap;

            GameFont prevFont = Text.Font;
            Text.Font = font;
            string rawLabel = pawn.LabelShortCap ?? pawn.LabelShort ?? string.Empty;
            string label = truncateToWidth > 0f ? rawLabel.Truncate(truncateToWidth) : rawLabel;
            float textWidth = Text.CalcSize(label).x;
            float labelHeight = Mathf.Max(Text.LineHeightOf(font), iconSize);
            Text.Font = prevFont;

            // Center [icon][gap][label] around original pos.x by shifting label right by half the icon block
            float origCenterX = pos.x;
            pos.x += totalShift * 0.5f;

            float iconX = origCenterX - (textWidth + totalShift) * 0.5f;
            float iconY = pos.y + (labelHeight - iconSize) * 0.5f;

            DrawIconAndBacking(iconX, iconY, pos.y, iconSize, totalShift, labelHeight, alpha, resolved);
            if (isBar) drawnForActive = true;
            return true;
        }

        public static bool TryDrawLeftOfLabelRect(Pawn pawn, ref Rect bgRect, float alpha, float truncateToWidth, GameFont font)
        {
            bool isBar = IsDrawingColonist(pawn);
            if (isBar && drawnForActive) return false;
            if (!isBar && (IsInsideVectorMapLabel(pawn) || !ShouldDrawOnMapLabel(pawn))) return false;
            var resolved = Resolve(pawn);
            if (resolved?.Texture == null) return false;

            float scale = isBar && Find.ColonistBar != null ? Find.ColonistBar.Scale : 1f;
            float sizeSetting = Mathf.Clamp(ModOptions.Settings.Instance.classIconSize, 0.5f, 2.0f);
            float baseSize = font == GameFont.Tiny ? 14f : 15f;
            float iconSize = Mathf.Clamp(baseSize * scale * sizeSetting, 10f, 22f);
            float gap = 3f * scale;
            float totalShift = iconSize + gap;

            GameFont prevFont = Text.Font;
            Text.Font = font;
            string rawLabel = pawn.LabelShortCap ?? pawn.LabelShort ?? string.Empty;
            string label = truncateToWidth > 0f ? rawLabel.Truncate(truncateToWidth) : rawLabel;
            float textWidth = Text.CalcSize(label).x;
            Text.Font = prevFont;

            // Shift bgRect right by half the icon block so [icon][gap][label] stays centered
            float origCenterX = bgRect.center.x;
            bgRect.x += totalShift * 0.5f;

            float iconX = origCenterX - (textWidth + totalShift) * 0.5f;
            float labelHeight = Mathf.Max(bgRect.height, iconSize);
            float iconY = bgRect.y + (bgRect.height - iconSize) * 0.5f;

            DrawIconAndBacking(iconX, iconY, bgRect.y, iconSize, totalShift, labelHeight, alpha, resolved);
            if (isBar) drawnForActive = true;
            return true;
        }

        private static void DrawIconAndBacking(float iconX, float iconY, float bgY, float iconSize, float totalShift, float labelHeight, float alpha, ResolvedIcon resolved)
        {
            Rect bgRect = new Rect(iconX - 2f, bgY, totalShift + 2f, labelHeight);
            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.08f, 0.08f, 0.72f * alpha);
            GUI.DrawTexture(bgRect, BaseContent.WhiteTex);

            Rect iconRect = new Rect(iconX, iconY, iconSize, iconSize);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(iconRect, resolved.Texture);
            GUI.color = prev;

            if (!string.IsNullOrEmpty(resolved.Tooltip))
                TooltipHandler.TipRegion(iconRect, resolved.Tooltip);
        }
    }

    [HarmonyPatch(typeof(ColonistBarColonistDrawer), nameof(ColonistBarColonistDrawer.DrawColonist))]
    internal static class Patch_ColonistBar_DrawColonist_Scope
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Pawn colonist) => ColonistBarClassIcons.BeginColonist(colonist);
        [HarmonyPriority(Priority.Last)]
        private static void Finalizer() => ColonistBarClassIcons.EndColonist();
    }

    [HarmonyPatch]
    internal static class Patch_GenMapUI_DrawPawnLabel_Vector_ClassIcon
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(GenMapUI)).FirstOrDefault(m =>
        {
            if (m.Name != "DrawPawnLabel") return false;
            var ps = m.GetParameters();
            return ps.Length >= 6 && ps[0].ParameterType == typeof(Pawn) && ps[1].ParameterType == typeof(Vector2);
        });
        private static bool Prepare() => TargetMethod() != null;

        private static void Prefix(Pawn pawn, ref Vector2 pos, float alpha, float truncateToWidth, GameFont font)
        {
            if (pawn == null) return;
            if (!ColonistBarClassIcons.IsDrawingColonist(pawn))
                ColonistBarClassIcons.BeginMapLabel(pawn);
            try
            {
                ColonistBarClassIcons.TryDrawLeftOfLabel(pawn, ref pos, alpha, truncateToWidth, font);
            }
            catch (Exception ex) { Log.Warning("[ColonistBarClassIcons] " + ex.Message); }
        }

        private static void Finalizer(Pawn pawn)
        {
            if (pawn != null)
                ColonistBarClassIcons.EndMapLabel(pawn);
        }
    }

    [HarmonyPatch]
    internal static class Patch_GenMapUI_DrawPawnLabel_Rect_ClassIcon
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(GenMapUI)).FirstOrDefault(m =>
        {
            if (m.Name != "DrawPawnLabel") return false;
            var ps = m.GetParameters();
            return ps.Length >= 6 && ps[0].ParameterType == typeof(Pawn) && ps[1].ParameterType == typeof(Rect);
        });
        private static bool Prepare() => TargetMethod() != null;

        private static void Prefix(Pawn pawn, ref Rect bgRect, float alpha, float truncateToWidth, GameFont font)
        {
            if (pawn == null) return;
            try
            {
                ColonistBarClassIcons.TryDrawLeftOfLabelRect(pawn, ref bgRect, alpha, truncateToWidth, font);
            }
            catch (Exception ex) { Log.Warning("[ColonistBarClassIcons] RECT ERR " + ex.Message); }
        }
    }
}
