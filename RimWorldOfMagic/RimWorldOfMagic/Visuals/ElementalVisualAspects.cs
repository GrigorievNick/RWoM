using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// [GP-4]: Procedural palette/tint override for spell VFX, warmup circles, ground sanctuaries,
    /// Avatar silhouettes, and Grimoire live rehearsal — zero duplicate textures required.
    /// </summary>
    public class TM_ElementalAspectDef : Def
    {
        public string primaryHex = "#38bdf8";
        public string glowHex = "#1d4ed8";
        public List<TM_VisualSchool> applicableSchools = new List<TM_VisualSchool>();
        public ThingDef scrollThingDef;

        [Unsaved] internal Color PrimaryColor;
        [Unsaved] internal Color GlowColor;
        [Unsaved] private bool parsed;

        public void EnsureColors()
        {
            if (parsed) return;
            parsed = true;
            PrimaryColor = TM_VfxTrack.ParseHexColor(primaryHex, new Color(0.22f, 0.74f, 0.97f));
            GlowColor = TM_VfxTrack.ParseHexColor(glowHex, new Color(0.11f, 0.30f, 0.85f));
        }

        public bool AppliesToSchool(TM_VisualSchool school)
            => applicableSchools == null || applicableSchools.Count == 0 || applicableSchools.Contains(school);

        public override void ResolveReferences()
        {
            base.ResolveReferences();
            EnsureColors();
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;
            if (string.IsNullOrWhiteSpace(primaryHex) || string.IsNullOrWhiteSpace(glowHex))
                yield return $"TM_ElementalAspectDef '{defName}' requires primaryHex and glowHex.";
        }
    }

    public class CompProperties_UseEffectLearnAspect : CompProperties_UseEffect
    {
        public TM_ElementalAspectDef aspectDef;

        public CompProperties_UseEffectLearnAspect()
        {
            compClass = typeof(CompUseEffect_LearnVisualAspect);
        }
    }

    public class CompUseEffect_LearnVisualAspect : CompUseEffect
    {
        public CompProperties_UseEffectLearnAspect Props => (CompProperties_UseEffectLearnAspect)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            var magic = p?.GetCompAbilityUserMagic();
            if (magic == null || (!magic.IsMagicUser && !ClassProgression.ClassIdentity.TryGetState(p, out _)))
            {
                string msg = "TM_AspectScroll_NotMage".CanTranslate()
                    ? "TM_AspectScroll_NotMage".Translate(p?.LabelShort ?? "").ToString()
                    : "Requires a magic user.";
                return msg;
            }
            if (Props.aspectDef != null && ElementalVisualAspects.IsUnlocked(p, Props.aspectDef.defName))
            {
                string msg = "TM_AspectScroll_AlreadyKnown".CanTranslate()
                    ? "TM_AspectScroll_AlreadyKnown".Translate(p.LabelShort, Props.aspectDef.LabelCap).ToString()
                    : "Aspect already unlocked.";
                return msg;
            }
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            if (usedBy == null || Props.aspectDef == null) return;

            ElementalVisualAspects.UnlockAspect(usedBy, Props.aspectDef.defName, equipNow: true);
            Props.aspectDef.EnsureColors();

            if (usedBy.Spawned && usedBy.Map != null && Current.ProgramState == ProgramState.Playing)
            {
                TM_VfxPlayer.PlayAt(
                    usedBy.Map,
                    "TM_Vfx_CastBurst",
                    usedBy.DrawPos,
                    Props.aspectDef.PrimaryColor,
                    Props.aspectDef.GlowColor,
                    rank: 3,
                    scale: 1.05f);
            }

            if (Current.ProgramState == ProgramState.Playing && LanguageDatabase.activeLanguage != null)
            {
                string text = "TM_AspectScroll_Learned".CanTranslate()
                    ? "TM_AspectScroll_Learned".Translate(usedBy.LabelShort, Props.aspectDef.LabelCap).ToString()
                    : $"{usedBy.LabelShort} unlocked visual aspect: {Props.aspectDef.LabelCap}";
                Messages.Message(text, usedBy, MessageTypeDefOf.PositiveEvent);
            }

            if (parent != null && !parent.Destroyed)
                parent.SplitOff(1).Destroy(DestroyMode.Vanish);
        }
    }

    [StaticConstructorOnStartup]
    public static class ElementalVisualAspects
    {
        static ElementalVisualAspects()
        {
            EnsureHookRegistered();
        }

        public static void EnsureHookRegistered()
        {
            if (TM_SchoolVisualProfile.AspectOverrideHook == null)
                TM_SchoolVisualProfile.AspectOverrideHook = TryResolvePawnAspectColors;
        }

        public static bool IsUnlocked(Pawn pawn, string aspectDefName)
        {
            if (pawn == null || string.IsNullOrEmpty(aspectDefName)) return false;
            var list = pawn.GetCompAbilityUserMagic()?.unlockedVisualAspects;
            return list != null && list.Contains(aspectDefName);
        }

        public static void UnlockAspect(Pawn pawn, string aspectDefName, bool equipNow = true)
        {
            EnsureHookRegistered();
            var magic = pawn?.GetCompAbilityUserMagic();
            if (magic == null || string.IsNullOrEmpty(aspectDefName)) return;

            if (magic.unlockedVisualAspects == null)
                magic.unlockedVisualAspects = new List<string>();
            if (!magic.unlockedVisualAspects.Contains(aspectDefName))
                magic.unlockedVisualAspects.Add(aspectDefName);

            if (equipNow)
                magic.activeVisualAspect = aspectDefName;
        }

        public static void SetActiveAspect(Pawn pawn, string aspectDefName)
        {
            EnsureHookRegistered();
            var magic = pawn?.GetCompAbilityUserMagic();
            if (magic == null) return;

            if (string.IsNullOrEmpty(aspectDefName))
            {
                magic.activeVisualAspect = null;
                return;
            }

            if (DebugSettings.godMode || (magic.unlockedVisualAspects != null && magic.unlockedVisualAspects.Contains(aspectDefName)))
                magic.activeVisualAspect = aspectDefName;
        }

        public static TM_ElementalAspectDef GetActiveAspect(Pawn pawn)
        {
            string id = pawn?.GetCompAbilityUserMagic()?.activeVisualAspect;
            if (string.IsNullOrEmpty(id)) return null;
            var def = DefDatabase<TM_ElementalAspectDef>.GetNamedSilentFail(id);
            def?.EnsureColors();
            return def;
        }

        public static bool TryResolvePawnAspectColors(
            Pawn pawn,
            TM_VisualSchool school,
            out Color primary,
            out Color glow,
            out string aspectDefName)
        {
            primary = default;
            glow = default;
            aspectDefName = null;

            if (school == TM_VisualSchool.Martial)
                return false;

            TM_ElementalAspectDef active = GetActiveAspect(pawn);
            if (active == null || !active.AppliesToSchool(school))
                return false;

            active.EnsureColors();
            primary = active.PrimaryColor;
            glow = active.GlowColor;
            aspectDefName = active.defName;
            return true;
        }

        public static bool HasSelectorFor(Pawn pawn)
        {
            var magic = pawn?.GetCompAbilityUserMagic();
            if (magic == null) return false;
            if (DebugSettings.godMode && (magic.IsMagicUser || ClassProgression.ClassIdentity.TryGetState(pawn, out _)))
                return DefDatabase<TM_ElementalAspectDef>.DefCount > 0;
            return magic.unlockedVisualAspects != null && magic.unlockedVisualAspects.Count > 0;
        }

        public static void DrawGrimoireSelector(Pawn pawn, Rect rect)
        {
            var magic = pawn?.GetCompAbilityUserMagic();
            if (magic == null) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;

            try
            {
                Text.Font = GameFont.Tiny;
                GUI.color = Utils.TMIsekaiUI.LabelGold;
                string header = "TM_VisualAspect_Header".CanTranslate()
                    ? "TM_VisualAspect_Header".Translate().ToString()
                    : "Elemental Visual Aspect (VFX Palette)";
                Widgets.Label(new Rect(rect.x, rect.y, rect.width, 18f), header);

                TM_ElementalAspectDef active = GetActiveAspect(pawn);
                string curLabel = active != null
                    ? active.LabelCap.ToString()
                    : ("TM_VisualAspect_Default".CanTranslate() ? "TM_VisualAspect_Default".Translate().ToString() : "School Default");

                Rect swatch = new Rect(rect.x, rect.y + 21f, 18f, 18f);
                Color swCol = active != null ? active.PrimaryColor : TM_SchoolVisualProfile.ResolvePalette(pawn).Primary;
                Widgets.DrawBoxSolid(swatch, swCol);
                GUI.color = Color.white;
                Widgets.DrawBox(swatch, 1);

                Rect btn = new Rect(rect.x + 24f, rect.y + 19f, rect.width - 24f, 22f);
                if (Widgets.ButtonText(btn, curLabel))
                {
                    var opts = new List<FloatMenuOption>();
                    string defLbl = "TM_VisualAspect_Default".CanTranslate() ? "TM_VisualAspect_Default".Translate().ToString() : "School Default";
                    opts.Add(new FloatMenuOption(defLbl, () => TM_SyncedCommands.SetActiveVisualAspect(pawn, string.Empty)));

                    IEnumerable<TM_ElementalAspectDef> available = DebugSettings.godMode
                        ? DefDatabase<TM_ElementalAspectDef>.AllDefsListForReading
                        : (magic.unlockedVisualAspects ?? Enumerable.Empty<string>())
                            .Select(id => DefDatabase<TM_ElementalAspectDef>.GetNamedSilentFail(id))
                            .Where(d => d != null);

                    foreach (TM_ElementalAspectDef asp in available)
                    {
                        TM_ElementalAspectDef captured = asp;
                        opts.Add(new FloatMenuOption("✦ " + captured.LabelCap, () => TM_SyncedCommands.SetActiveVisualAspect(pawn, captured.defName)));
                    }

                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }
    }
}
