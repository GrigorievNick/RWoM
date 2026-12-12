using System;
using System.Linq;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    /// <summary>
    /// [UI-2]: Clean, RimWorld-native ability gizmo enhancements:
    /// 1) Subtle domain/school inner frame & corner accents (Magic / Might / Ascended / Aspect tint).
    /// 2) Crisp Rank I-III pips along the lower-left edge.
    /// 3) Resource cost pill (Mana / Stamina / Blood / Chi / Hate) turning red when insufficient.
    /// 4) Exact numeric cooldown countdown ("4.2s", "18s") while cooling down.
    /// </summary>
    public static class TM_AbilityGizmoFrameDrawer
    {
        [ThreadStatic] private static Command lastDecoratedCommand;
        [ThreadStatic] private static int lastDecoratedFrame;
        [ThreadStatic] private static float lastDecoratedX;
        [ThreadStatic] private static float lastDecoratedY;

        private static readonly Color InsufficientBg = new Color(0.38f, 0.07f, 0.09f, 0.94f);
        private static readonly Color InsufficientText = new Color(1.00f, 0.42f, 0.44f, 1.00f);
        private static readonly Color PillBg = new Color(0.07f, 0.09f, 0.13f, 0.88f);
        private static readonly Color PipEmpty = new Color(0.24f, 0.27f, 0.34f, 0.82f);

        public static bool IsEnabled()
            => ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.showEnhancedGizmoFrames;

        public static void TryDecorateCommand(Command cmd, Rect butRect, bool shrunk)
        {
            if (cmd == null || !IsEnabled()) return;
            if (Event.current != null && Event.current.type != EventType.Repaint) return;

            // Guard against duplicate decoration when both Command and Command_PawnAbility postfixes fire
            int frame = Time.frameCount;
            if (ReferenceEquals(cmd, lastDecoratedCommand) &&
                frame == lastDecoratedFrame &&
                Mathf.Approximately(butRect.x, lastDecoratedX) &&
                Mathf.Approximately(butRect.y, lastDecoratedY))
            {
                return;
            }

            PawnAbility pawnAbility = null;
            if (cmd is Command_PawnAbility cpa)
                pawnAbility = cpa.pawnAbility;
            else if (cmd is Command_Ability ca && ca.Ability is TMBridgeAbility bridge)
                pawnAbility = bridge.Companion;

            if (pawnAbility?.Pawn == null || !(pawnAbility.Def is TMAbilityDef tmDef))
                return;
            if (!tmDef.defName.StartsWith("TM_", StringComparison.Ordinal))
                return;

            lastDecoratedCommand = cmd;
            lastDecoratedFrame = frame;
            lastDecoratedX = butRect.x;
            lastDecoratedY = butRect.y;

            DrawDecoration(butRect, shrunk, pawnAbility, tmDef);
        }

        private static void DrawDecoration(Rect rect, bool shrunk, PawnAbility pawnAbility, TMAbilityDef tmDef)
        {
            Pawn pawn = pawnAbility.Pawn;
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;

            try
            {
                TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(pawn, tmDef);
                bool isAscended = IsAscendedCaster(pawn);
                bool isMightOnly = (tmDef.staminaCost > 0f || tmDef.chiCost > 0f) && tmDef.manaCost <= 0f && tmDef.bloodCost <= 0f;

                Color frameColor = pal.AspectDefName != null
                    ? pal.Primary
                    : isAscended
                        ? new Color(0.96f, 0.80f, 0.34f)
                        : isMightOnly
                            ? new Color(0.86f, 0.58f, 0.26f)
                            : Color.Lerp(new Color(0.46f, 0.56f, 0.96f), pal.Primary, 0.45f);

                // 1. Subtle 1px domain inner rim + crisp 5px corner ticks
                Rect inner = rect.ContractedBy(1f);
                GUI.color = new Color(frameColor.r, frameColor.g, frameColor.b, cmdDisabledAlpha(pawnAbility, 0.42f));
                Widgets.DrawBox(inner, 1);

                if (!shrunk)
                {
                    Color cornerCol = new Color(frameColor.r, frameColor.g, frameColor.b, cmdDisabledAlpha(pawnAbility, 0.82f));
                    DrawCornerTicks(inner, 5f, cornerCol);
                }

                // 2. Rank I-III Pips (only if this ability supports ranks > 0)
                ResolveRankAndMax(pawn, tmDef, magic, might, out int rank, out int maxRank);
                if (!shrunk && maxRank > 0)
                {
                    int pipCount = Mathf.Clamp(maxRank, 1, 3);
                    float pipW = 6f, pipH = 3.5f, gap = 2.5f;
                    float startX = rect.x + 4f;
                    float pipY = rect.yMax - 7.5f;

                    Rect pipBack = new Rect(startX - 1.5f, pipY - 1.5f, pipCount * pipW + (pipCount - 1) * gap + 3f, pipH + 3f);
                    Widgets.DrawBoxSolid(pipBack, new Color(0.05f, 0.06f, 0.09f, 0.78f));

                    for (int i = 0; i < pipCount; i++)
                    {
                        Rect pr = new Rect(startX + i * (pipW + gap), pipY, pipW, pipH);
                        bool filled = i < rank;
                        Widgets.DrawBoxSolid(pr, filled ? new Color(frameColor.r, frameColor.g, frameColor.b, 0.98f) : PipEmpty);
                    }
                }

                // 3. Resource Cost Pill (top-right; shifts down by 16px if [AUTO]/[AURA] badge occupies top-right)
                if (!shrunk && TryResolveResourceCost(pawn, tmDef, magic, might, out string costText, out Color resColor, out bool affordable))
                {
                    bool hasTopRightModeBadge = HasAutocastOrSustainedBadge(pawn, tmDef, magic, might);
                    Text.Font = GameFont.Tiny;
                    float textW = Text.CalcSize(costText).x;
                    float pillW = Mathf.Max(20f, textW + 7f);
                    float pillH = 14f;
                    float pillY = hasTopRightModeBadge ? (rect.y + 18f) : (rect.y + 2f);
                    Rect costRect = new Rect(rect.xMax - pillW - 2f, pillY, pillW, pillH);

                    Widgets.DrawBoxSolid(costRect, affordable ? PillBg : InsufficientBg);
                    GUI.color = affordable ? new Color(resColor.r, resColor.g, resColor.b, 0.65f) : InsufficientText;
                    Widgets.DrawBox(costRect, 1);

                    GUI.color = affordable ? resColor : InsufficientText;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(costRect, costText);
                }

                // 4. Exact Numeric Cooldown Readout ("4.2s" / "18s")
                int cdTicks = pawnAbility.CooldownTicksLeft;
                int maxTicks = pawnAbility.MaxCastingTicks;
                if (cdTicks > 0 && maxTicks > 0 && cdTicks < maxTicks)
                {
                    float sec = cdTicks / 60f;
                    string cdLabel = sec >= 120f
                        ? $"{Mathf.CeilToInt(sec / 60f)}m"
                        : sec >= 10f
                            ? $"{Mathf.CeilToInt(sec)}s"
                            : $"{sec:0.0}s";

                    Text.Font = GameFont.Tiny;
                    float cw = shrunk ? Mathf.Min(rect.width - 2f, 28f) : Mathf.Max(32f, Text.CalcSize(cdLabel).x + 8f);
                    float ch = shrunk ? 13f : 16f;
                    Rect cdRect = new Rect(rect.center.x - cw * 0.5f, rect.center.y - ch * 0.5f - (shrunk ? 0f : 3f), cw, ch);

                    Widgets.DrawBoxSolid(cdRect, new Color(0.05f, 0.07f, 0.11f, 0.88f));
                    GUI.color = new Color(0.95f, 0.82f, 0.42f, 0.85f);
                    Widgets.DrawBox(cdRect, 1);
                    GUI.color = Color.white;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(cdRect, cdLabel);
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static float cmdDisabledAlpha(PawnAbility pa, float baseAlpha)
            => (pa.CooldownTicksLeft > 0 && pa.CooldownTicksLeft < pa.MaxCastingTicks) ? baseAlpha * 0.6f : baseAlpha;

        private static void DrawCornerTicks(Rect r, float len, Color col)
        {
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, len, 1.5f), col);
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, 1.5f, len), col);

            Widgets.DrawBoxSolid(new Rect(r.xMax - len, r.y, len, 1.5f), col);
            Widgets.DrawBoxSolid(new Rect(r.xMax - 1.5f, r.y, 1.5f, len), col);

            Widgets.DrawBoxSolid(new Rect(r.x, r.yMax - 1.5f, len, 1.5f), col);
            Widgets.DrawBoxSolid(new Rect(r.x, r.yMax - len, 1.5f, len), col);

            Widgets.DrawBoxSolid(new Rect(r.xMax - len, r.yMax - 1.5f, len, 1.5f), col);
            Widgets.DrawBoxSolid(new Rect(r.xMax - 1.5f, r.yMax - len, 1.5f, len), col);
        }

        private static bool IsAscendedCaster(Pawn pawn)
        {
            if (pawn == null || !ClassIdentity.TryGetState(pawn, out var st)) return false;
            foreach (var d in st.Disciplines)
                if (d != null && d.Stage >= InitiationStage.Ascended) return true;
            return false;
        }

        public static void ResolveRankAndMax(
            Pawn pawn,
            TMAbilityDef tmDef,
            CompAbilityUserMagic magic,
            CompAbilityUserMight might,
            out int rank,
            out int maxRank)
        {
            rank = TM_SchoolVisualProfile.ResolveAbilityRank(pawn, tmDef);
            maxRank = 0;

            try
            {
                string ownerId = FiniteSkillTrees.OwnerId(tmDef.defName);
                if (!string.IsNullOrEmpty(ownerId) && FiniteSkillTrees.LineCount(ownerId) > 0)
                    maxRank = 3;
            }
            catch
            {
            }

            if (maxRank == 0 && magic?.MagicData != null)
            {
                var mp = magic.MagicData.AllMagicPowers?.FirstOrDefault(p =>
                    p?.abilityDef == tmDef || (p?.TMabilityDefs != null && p.TMabilityDefs.Contains(tmDef)));
                if (mp != null && mp.maxLevel > 0) maxRank = Mathf.Max(maxRank, mp.maxLevel);
                var pwr = magic.MagicData.GetSkill_Power(tmDef);
                if (pwr != null && pwr.levelMax > 0) maxRank = Mathf.Max(maxRank, Mathf.Min(3, pwr.levelMax));
            }

            if (maxRank == 0 && might?.MightData != null)
            {
                var wp = might.MightData.AllMightPowers?.FirstOrDefault(p =>
                    p?.abilityDef == tmDef || (p?.TMabilityDefs != null && p.TMabilityDefs.Contains(tmDef)));
                if (wp != null && wp.maxLevel > 0) maxRank = Mathf.Max(maxRank, wp.maxLevel);
                var pwr = might.MightData.GetSkill_Power(tmDef);
                if (pwr != null && pwr.levelMax > 0) maxRank = Mathf.Max(maxRank, Mathf.Min(3, pwr.levelMax));
            }
        }

        public static bool TryResolveResourceCost(
            Pawn pawn,
            TMAbilityDef tmDef,
            CompAbilityUserMagic magic,
            CompAbilityUserMight might,
            out string costText,
            out Color color,
            out bool affordable)
        {
            costText = null;
            color = Color.white;
            affordable = true;
            if (tmDef == null || !tmDef.consumeEnergy) return false;

            if (tmDef.manaCost > 0.001f && magic != null)
            {
                float actual = magic.ActualManaCost(tmDef);
                int pts = Mathf.Max(1, Mathf.RoundToInt(actual * 100f));
                float cur = magic.Mana?.CurLevel ?? 0f;
                affordable = cur + 0.0005f >= actual;
                costText = pts.ToString();
                color = new Color(0.45f, 0.76f, 1.00f);
                return true;
            }

            if (tmDef.staminaCost > 0.001f && might != null)
            {
                float actual = might.ActualStaminaCost(tmDef);
                int pts = Mathf.Max(1, Mathf.RoundToInt(actual * 100f));
                float cur = might.Stamina?.CurLevel ?? 0f;
                affordable = cur + 0.0005f >= actual;
                costText = pts.ToString();
                color = new Color(0.98f, 0.78f, 0.30f);
                return true;
            }

            if (tmDef.bloodCost > 0.001f)
            {
                int pts = Mathf.Max(1, Mathf.RoundToInt(tmDef.bloodCost));
                var bloodHd = pawn?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
                affordable = bloodHd == null || bloodHd.Severity + 0.05f >= tmDef.bloodCost;
                costText = pts.ToString();
                color = new Color(0.96f, 0.36f, 0.42f);
                return true;
            }

            if (tmDef.chiCost > 0.001f)
            {
                int pts = Mathf.Max(1, Mathf.RoundToInt(tmDef.chiCost));
                var chiHd = pawn?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_ChiHD);
                affordable = chiHd == null || chiHd.Severity + 0.05f >= tmDef.chiCost;
                costText = pts.ToString();
                color = new Color(1.00f, 0.86f, 0.40f);
                return true;
            }

            if (tmDef.requiredHediff != null && tmDef.hediffCost > 0.001f)
            {
                int pts = Mathf.Max(1, Mathf.RoundToInt(tmDef.hediffCost >= 1f ? tmDef.hediffCost : tmDef.hediffCost * 100f));
                var reqHd = pawn?.health?.hediffSet?.GetFirstHediffOfDef(tmDef.requiredHediff);
                affordable = reqHd != null && reqHd.Severity + 0.001f >= tmDef.hediffCost;
                costText = pts.ToString();
                color = new Color(0.86f, 0.56f, 1.00f);
                return true;
            }

            return false;
        }

        private static bool HasAutocastOrSustainedBadge(Pawn pawn, TMAbilityDef def, CompAbilityUserMagic magic, CompAbilityUserMight might)
        {
            if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.autocastEnabled)
                return false;
            if (TMAbilityBarOverlay.IsSustainedToggleAbility(def, null))
                return true;
            return TMDefs.TM_AutocastDefaults.CanConfigureAutocast(def);
        }
    }

    [HarmonyPatch(typeof(Command_PawnAbility), "GizmoOnGUIInt")]
    internal static class Patch_CommandPawnAbility_GizmoFramePostfix
    {
        private static void Postfix(Command_PawnAbility __instance, Rect butRect, GizmoRenderParms parms)
        {
            TM_AbilityGizmoFrameDrawer.TryDecorateCommand(__instance, butRect, parms.shrunk);
        }
    }

    [HarmonyPatch(typeof(Command), "GizmoOnGUIInt")]
    internal static class Patch_Command_GizmoFramePostfix
    {
        private static void Postfix(Command __instance, Rect butRect, GizmoRenderParms parms)
        {
            if (__instance is Command_PawnAbility || __instance is Command_Ability)
                TM_AbilityGizmoFrameDrawer.TryDecorateCommand(__instance, butRect, parms.shrunk);
        }
    }
}
