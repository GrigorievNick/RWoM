using System;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.AetherFlow
{
    [StaticConstructorOnStartup]
    public static class AetherAutomationClipboard
    {
        private static Texture2D thresholdsIcon;
        private static Texture2D copyIcon;
        private static Texture2D pasteIcon;

        // Pump clipboard
        private static bool hasPump;
        private static AetherFluidSelection pumpFluid;
        private static bool pumpEnableImp;
        private static float pumpImpStart;
        private static float pumpImpStop;
        private static float pumpMinIntakeRho;
        private static bool pumpEnableOutCap;
        private static float pumpMaxOutRho;

        // Outlet clipboard
        private static bool hasOutlet;
        private static bool outletEnableRho;
        private static float outletMaxRho;
        private static bool outletEnableImp;
        private static float outletMaxImp;

        // Crucible clipboard
        private static bool hasCrucible;
        private static bool crucEnableImp;
        private static float crucMaxImp;
        private static bool crucEnableRho;
        private static float crucMaxRho;
        private static bool crucEcoCraftOnly;

        public static bool HasPumpSettings => hasPump;
        public static bool HasOutletSettings => hasOutlet;
        public static bool HasCrucibleSettings => hasCrucible;

        public static Texture2D ThresholdsIcon
        {
            get
            {
                if (thresholdsIcon != null) return thresholdsIcon;
                if (UnityData.IsInMainThread)
                {
                    thresholdsIcon = ContentFinder<Texture2D>.Get("UI/Commands/SetTargetFuelLevel", reportFailure: false);
                }
                return thresholdsIcon ?? AetherOverlayUI.OverlayIcon;
            }
        }

        public static Texture2D CopyIcon
        {
            get
            {
                if (copyIcon != null) return copyIcon;
                if (UnityData.IsInMainThread)
                {
                    copyIcon = ContentFinder<Texture2D>.Get("UI/Commands/CopySettings", reportFailure: false);
                }
                return copyIcon ?? AetherOverlayUI.OverlayIcon;
            }
        }

        public static Texture2D PasteIcon
        {
            get
            {
                if (pasteIcon != null) return pasteIcon;
                if (UnityData.IsInMainThread)
                {
                    pasteIcon = ContentFinder<Texture2D>.Get("UI/Commands/PasteSettings", reportFailure: false);
                }
                return pasteIcon ?? AetherOverlayUI.OverlayIcon;
            }
        }

        public static void CopyFrom(CompAetherPump pump)
        {
            if (pump == null) return;
            hasPump = true;
            pumpFluid = pump.SelectedFluid;
            pumpEnableImp = pump.EnableImpurityThreshold;
            pumpImpStart = pump.ImpurityStartThreshold;
            pumpImpStop = pump.ImpurityStopThreshold;
            pumpMinIntakeRho = pump.MinIntakeManaDensity;
            pumpEnableOutCap = pump.EnableOutputDensityLimit;
            pumpMaxOutRho = pump.MaxOutputManaDensity;
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_High?.PlayOneShotOnCamera();
        }

        public static void PasteInto(CompAetherPump pump)
        {
            if (pump == null || !hasPump) return;
            pump.SelectedFluid = pumpFluid;
            pump.EnableImpurityThreshold = pumpEnableImp;
            pump.ImpurityStartThreshold = pumpImpStart;
            pump.ImpurityStopThreshold = pumpImpStop;
            pump.MinIntakeManaDensity = pumpMinIntakeRho;
            pump.EnableOutputDensityLimit = pumpEnableOutCap;
            pump.MaxOutputManaDensity = pumpMaxOutRho;
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_Low?.PlayOneShotOnCamera();
        }

        public static void CopyFrom(CompAetherOutlet outlet)
        {
            if (outlet == null) return;
            hasOutlet = true;
            outletEnableRho = outlet.EnableDensityLimit;
            outletMaxRho = outlet.MaxTargetDensity;
            outletEnableImp = outlet.EnableImpurityLimit;
            outletMaxImp = outlet.MaxTargetImpurity;
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_High?.PlayOneShotOnCamera();
        }

        public static void PasteInto(CompAetherOutlet outlet)
        {
            if (outlet == null || !hasOutlet) return;
            outlet.EnableDensityLimit = outletEnableRho;
            outlet.MaxTargetDensity = outletMaxRho;
            outlet.EnableImpurityLimit = outletEnableImp;
            outlet.MaxTargetImpurity = outletMaxImp;
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_Low?.PlayOneShotOnCamera();
        }

        public static void CopyFrom(CompManaCrucible crucible)
        {
            if (crucible == null) return;
            hasCrucible = true;
            crucEnableImp = crucible.EnableImpurityCutoff;
            crucMaxImp = crucible.MaxImpurityCutoff;
            crucEnableRho = crucible.EnableDensityCutoff;
            crucMaxRho = crucible.MaxDensityCutoff;
            crucEcoCraftOnly = crucible.BurnOnlyWhenCrafting;
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_High?.PlayOneShotOnCamera();
        }

        public static void PasteInto(CompManaCrucible crucible)
        {
            if (crucible == null || !hasCrucible) return;
            crucible.EnableImpurityCutoff = crucEnableImp;
            crucible.MaxImpurityCutoff = crucMaxImp;
            crucible.EnableDensityCutoff = crucEnableRho;
            crucible.MaxDensityCutoff = crucMaxRho;
            crucible.BurnOnlyWhenCrafting = crucEcoCraftOnly;
            if (crucible.parent?.Map != null)
            {
                var flow = MapComponent_AetherFlow.For(crucible.parent.Map);
                if (flow?.Solver != null)
                    crucible.EvaluateThresholds(flow.Solver);
            }
            if (UnityData.IsInMainThread)
                SoundDefOf.Tick_Low?.PlayOneShotOnCamera();
        }
    }

    public sealed class Dialog_AetherAutomationThresholds : Window
    {
        private readonly CompAetherPump pump;
        private readonly CompAetherOutlet outlet;
        private readonly CompManaCrucible crucible;

        public override Vector2 InitialSize
        {
            get
            {
                if (pump != null) return new Vector2(590f, 500f);
                if (crucible != null) return new Vector2(590f, 460f);
                return new Vector2(560f, 385f);
            }
        }

        public Dialog_AetherAutomationThresholds(CompAetherPump pump)
        {
            this.pump = pump;
            ConfigureWindow();
        }

        public Dialog_AetherAutomationThresholds(CompAetherOutlet outlet)
        {
            this.outlet = outlet;
            ConfigureWindow();
        }

        public Dialog_AetherAutomationThresholds(CompManaCrucible crucible)
        {
            this.crucible = crucible;
            ConfigureWindow();
        }

        private void ConfigureWindow()
        {
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            draggable = true;
        }

        private static float RoundPct(float value, float min, float max)
        {
            float rounded = Mathf.Round(value * 100f) / 100f;
            return Mathf.Clamp(rounded, min, max);
        }

        public override void DoWindowContents(Rect inRect)
        {
            Thing parent = pump?.parent ?? outlet?.parent ?? crucible?.parent;
            if (parent == null || parent.Destroyed)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            string title = "TM_AetherAuto_Title".Translate(parent.LabelCap);
            Widgets.Label(new Rect(0f, 0f, inRect.width - 36f, 34f), title);
            Text.Font = GameFont.Small;

            float y = 38f;
            DrawLiveSensorBanner(new Rect(0f, y, inRect.width, 32f), parent);
            y += 40f;

            var listing = new Listing_Standard();
            Rect bodyRect = new Rect(0f, y, inRect.width, inRect.height - y - 82f);
            listing.Begin(bodyRect);

            if (pump != null)
            {
                DrawPumpControls(listing);
            }
            else if (outlet != null)
            {
                DrawOutletControls(listing);
            }
            else if (crucible != null)
            {
                DrawCrucibleControls(listing);
            }

            listing.End();

            // Preset action buttons above Window's Close button
            float btnY = inRect.height - 76f;
            float halfW = (inRect.width - 10f) * 0.5f;
            if (Widgets.ButtonText(new Rect(0f, btnY, halfW, 28f), "TM_AetherAuto_SafePresetsBtn".Translate()))
            {
                pump?.ResetToSafePresets();
                outlet?.ResetToSafePresets();
                crucible?.ResetToSafePresets();
                SoundDefOf.Tick_High?.PlayOneShotOnCamera();
            }
            if (Widgets.ButtonText(new Rect(halfW + 10f, btnY, halfW, 28f), "TM_AetherAuto_DisableAllBtn".Translate()))
            {
                pump?.DisableAllThresholds();
                outlet?.DisableAllThresholds();
                crucible?.DisableAllThresholds();
                SoundDefOf.Tick_Low?.PlayOneShotOnCamera();
            }
        }

        private void DrawLiveSensorBanner(Rect rect, Thing parent)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.11f, 0.14f, 0.20f, 0.92f));
            Widgets.DrawBox(rect, 1);

            int rhoPct = 0;
            int impPct = 0;
            if (parent.Map != null)
            {
                var flow = MapComponent_AetherFlow.For(parent.Map);
                if (flow?.Solver != null)
                {
                    if (pump != null)
                    {
                        rhoPct = Mathf.RoundToInt(pump.SampleLocalIntakeDensity(flow.Solver) * 100f);
                        impPct = Mathf.RoundToInt(pump.SampleLocalMatchingImpurity(flow.Solver) * 100f);
                    }
                    else
                    {
                        LocalAetherCellSample s = flow.SampleCell(parent.Position);
                        rhoPct = Mathf.RoundToInt(s.Density * 100f);
                        float peakImp = crucible != null
                            ? CompManaCrucible.SampleHarmfulImpurity(s)
                            : Mathf.Max(Mathf.Max(s.Impurity0, s.Impurity1), Mathf.Max(s.Impurity2, s.Impurity3));
                        impPct = Mathf.RoundToInt(peakImp * 100f);
                    }
                }
            }

            bool paused = (pump != null && pump.IsStandbyIdle)
                || (outlet != null && (outlet.IsPausedByDensityLimit || outlet.IsPausedByImpurityLimit))
                || (crucible != null && (crucible.IsPausedByThreshold || crucible.IsWaitingForCrafter));

            string stateBadge = paused
                ? "TM_AetherAuto_BadgeStandby".TranslateSimple()
                : "TM_AetherAuto_BadgeActive".TranslateSimple();

            Rect inner = rect.ContractedBy(8f, 4f);
            float badgeW = Mathf.Min(inner.width * 0.38f, Text.CalcSize(stateBadge).x + 10f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width - badgeW - 8f, inner.height),
                "TM_AetherAuto_SensorLine".Translate(rhoPct, impPct));

            Color prev = GUI.color;
            GUI.color = paused ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.46f, 0.94f, 0.60f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(inner.xMax - badgeW, inner.y, badgeW, inner.height), stateBadge);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = prev;
        }

        private static void DrawWrappedCheckbox(Listing_Standard listing, string label, ref bool value, string tooltip = null)
        {
            float width = listing.ColumnWidth;
            float textH = Text.CalcHeight(label, Mathf.Max(80f, width - 34f));
            float rowH = Mathf.Max(26f, textH + 4f);
            Rect rect = listing.GetRect(rowH);
            if (!string.IsNullOrEmpty(tooltip))
            {
                if (Mouse.IsOver(rect))
                    Widgets.DrawHighlight(rect);
                TooltipHandler.TipRegion(rect, tooltip);
            }
            Widgets.CheckboxLabeled(rect, label, ref value);
            listing.Gap(listing.verticalSpacing);
        }

        private void DrawPumpControls(Listing_Standard listing)
        {
            bool impOn = pump.EnableImpurityThreshold;
            DrawWrappedCheckbox(
                listing,
                "TM_AetherPump_AutoImpToggle".Translate(),
                ref impOn,
                "TM_AetherPump_AutoImpToggleTip".Translate());
            pump.EnableImpurityThreshold = impOn;

            if (impOn)
            {
                int startPct = Mathf.RoundToInt(pump.ImpurityStartThreshold * 100f);
                int stopPct = Mathf.RoundToInt(pump.ImpurityStopThreshold * 100f);
                listing.Label("TM_AetherPump_ImpStartSlider".Translate(startPct));
                pump.ImpurityStartThreshold = RoundPct(listing.Slider(pump.ImpurityStartThreshold, 0.04f, 0.95f), 0.04f, 0.95f);

                float maxStop = Mathf.Max(0.01f, pump.ImpurityStartThreshold - 0.03f);
                stopPct = Mathf.RoundToInt(pump.ImpurityStopThreshold * 100f);
                listing.Label("TM_AetherPump_ImpStopSlider".Translate(stopPct));
                pump.ImpurityStopThreshold = RoundPct(listing.Slider(pump.ImpurityStopThreshold, 0.01f, maxStop), 0.01f, maxStop);
            }

            listing.GapLine(10f);

            int minInPct = Mathf.RoundToInt(pump.MinIntakeManaDensity * 100f);
            string reserveLbl = minInPct <= 0
                ? "TM_AetherPump_IntakeReserveOff".TranslateSimple()
                : "TM_AetherPump_IntakeReserveSlider".Translate(minInPct, minInPct + 5).ToString();
            listing.Label(reserveLbl);
            pump.MinIntakeManaDensity = RoundPct(listing.Slider(pump.MinIntakeManaDensity, 0f, 1.50f), 0f, 1.50f);

            listing.GapLine(10f);

            bool outOn = pump.EnableOutputDensityLimit;
            DrawWrappedCheckbox(
                listing,
                "TM_AetherPump_OutCapToggle".Translate(),
                ref outOn,
                "TM_AetherPump_OutCapToggleTip".Translate());
            pump.EnableOutputDensityLimit = outOn;

            if (outOn)
            {
                int outPct = Mathf.RoundToInt(pump.MaxOutputManaDensity * 100f);
                int resPct = Mathf.Max(5, outPct - 5);
                listing.Label("TM_AetherPump_OutCapSlider".Translate(outPct, resPct));
                pump.MaxOutputManaDensity = RoundPct(listing.Slider(pump.MaxOutputManaDensity, 0.50f, 3.00f), 0.50f, 3.00f);
            }
        }

        private void DrawOutletControls(Listing_Standard listing)
        {
            bool rhoOn = outlet.EnableDensityLimit;
            DrawWrappedCheckbox(
                listing,
                "TM_AetherOutlet_RhoCapToggle".Translate(),
                ref rhoOn,
                "TM_AetherOutlet_RhoCapToggleTip".Translate());
            outlet.EnableDensityLimit = rhoOn;

            if (rhoOn)
            {
                int capPct = Mathf.RoundToInt(outlet.MaxTargetDensity * 100f);
                int resPct = Mathf.Max(5, capPct - 5);
                listing.Label("TM_AetherOutlet_RhoCapSlider".Translate(capPct, resPct));
                outlet.MaxTargetDensity = RoundPct(listing.Slider(outlet.MaxTargetDensity, 0.50f, 3.00f), 0.50f, 3.00f);
            }

            listing.GapLine(10f);

            bool impOn = outlet.EnableImpurityLimit;
            DrawWrappedCheckbox(
                listing,
                "TM_AetherOutlet_ImpCapToggle".Translate(),
                ref impOn,
                "TM_AetherOutlet_ImpCapToggleTip".Translate());
            outlet.EnableImpurityLimit = impOn;

            if (impOn)
            {
                int impPct = Mathf.RoundToInt(outlet.MaxTargetImpurity * 100f);
                int resPct = Mathf.Max(1, impPct - 5);
                listing.Label("TM_AetherOutlet_ImpCapSlider".Translate(impPct, resPct));
                outlet.MaxTargetImpurity = RoundPct(listing.Slider(outlet.MaxTargetImpurity, 0.05f, 1.00f), 0.05f, 1.00f);
            }
        }

        private void DrawCrucibleControls(Listing_Standard listing)
        {
            bool eco = crucible.BurnOnlyWhenCrafting;
            DrawWrappedCheckbox(
                listing,
                "TM_ManaCrucible_EcoToggle".Translate(),
                ref eco,
                "TM_ManaCrucible_EcoDesc".Translate());
            if (eco != crucible.BurnOnlyWhenCrafting)
            {
                crucible.BurnOnlyWhenCrafting = eco;
                if (eco) crucible.RefreshCrafterActivityNow();
            }

            listing.GapLine(10f);

            bool impOn = crucible.EnableImpurityCutoff;
            DrawWrappedCheckbox(
                listing,
                "TM_ManaCrucible_ImpCutoffToggle".Translate(),
                ref impOn,
                "TM_ManaCrucible_ImpCutoffToggleTip".Translate());
            crucible.EnableImpurityCutoff = impOn;

            if (impOn)
            {
                int limPct = Mathf.RoundToInt(crucible.MaxImpurityCutoff * 100f);
                int resPct = Mathf.Max(1, limPct - 5);
                listing.Label("TM_ManaCrucible_ImpCutoffSlider".Translate(limPct, resPct));
                crucible.MaxImpurityCutoff = RoundPct(listing.Slider(crucible.MaxImpurityCutoff, 0.05f, 0.95f), 0.05f, 0.95f);
            }

            listing.GapLine(10f);

            bool rhoOn = crucible.EnableDensityCutoff;
            DrawWrappedCheckbox(
                listing,
                "TM_ManaCrucible_RhoCutoffToggle".Translate(),
                ref rhoOn,
                "TM_ManaCrucible_RhoCutoffToggleTip".Translate());
            crucible.EnableDensityCutoff = rhoOn;

            if (rhoOn)
            {
                int limPct = Mathf.RoundToInt(crucible.MaxDensityCutoff * 100f);
                int resPct = Mathf.Max(10, limPct - 10);
                listing.Label("TM_ManaCrucible_RhoCutoffSlider".Translate(limPct, resPct));
                crucible.MaxDensityCutoff = RoundPct(listing.Slider(crucible.MaxDensityCutoff, 1.00f, 3.00f), 1.00f, 3.00f);
            }
        }
    }
}
