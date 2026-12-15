using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public sealed class VfxQualityStartupChoiceWindow : Window
    {
        private readonly Settings settings;

        public VfxQualityStartupChoiceWindow(Settings settings)
        {
            this.settings = settings;
            forcePause = true;
            absorbInputAroundWindow = true;
            doCloseX = false;
            doCloseButton = false;
            closeOnCancel = false;
            closeOnAccept = false;
            onlyOneOfTypeAllowed = true;
        }

        public override Vector2 InitialSize => new Vector2(704f, 522f);

        private static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.Translate().Resolve()
                : fallback;

        public override void DoWindowContents(Rect inRect)
        {
            TextFontGuard fontGuard = new TextFontGuard();
            try
            {
                float y = inRect.y;
                float w = inRect.width;

                // 1. Title
                Text.Font = GameFont.Medium;
                GUI.color = new Color(0.96f, 0.88f, 0.62f);
                Widgets.Label(new Rect(inRect.x, y, w, 32f),
                    Tr("TM_VfxStartup_Title", "RWoM Visual Effects Upgrade (Waylith 1.7 GPU VFX)"));
                GUI.color = Color.white;
                y += 34f;

                // 2. Intro text
                Text.Font = GameFont.Small;
                GUI.color = new Color(0.88f, 0.90f, 0.94f);
                string intro = Tr("TM_VfxStartup_Intro",
                    "A RimWorld of Magic now includes a 3-tier GPU shader engine for spell effects and Aether Flow. Choose your preferred visual preset below (switches live without restarting):");
                float introH = Mathf.Max(38f, Text.CalcHeight(intro, w));
                Widgets.Label(new Rect(inRect.x, y, w, introH), intro);
                GUI.color = Color.white;
                y += introH + 8f;

                // 3. Three clickable preset cards
                DrawTierChoiceCard(
                    new Rect(inRect.x, y, w, 82f),
                    VfxQualityTier.Ultra,
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Ultra) + "  ★ " + Tr("TM_VfxStartup_Recommended", "Recommended"),
                    Tr("TM_VfxStartup_UltraDesc",
                        "Full Waylith GLSL fluid & plasma shaders, 3D vortex plumes, forked lightning, bespoke per-spell hit geometries, wall LoS occlusion, and live Aether caustics."),
                    new Color(0.28f, 0.72f, 1.00f));
                y += 88f;

                DrawTierChoiceCard(
                    new Rect(inRect.x, y, w, 72f),
                    VfxQualityTier.Enhanced,
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Enhanced),
                    Tr("TM_VfxStartup_EnhancedDesc",
                        "Smooth anti-aliased GPU shader rings, beams, slashes, and interpolated Aether Flow contours with minimal GPU overhead."),
                    new Color(0.45f, 0.86f, 0.66f));
                y += 78f;

                DrawTierChoiceCard(
                    new Rect(inRect.x, y, w, 72f),
                    VfxQualityTier.Classic,
                    DisplayOptionsWindow.VfxQualityTierLabel(VfxQualityTier.Classic),
                    Tr("TM_VfxStartup_ClassicDesc",
                        "Original classic RWoM sprite textures and discrete cell heatmap (identical to previous versions)."),
                    new Color(0.75f, 0.72f, 0.64f));
                y += 80f;

                // 4. "Where to change graphics settings anytime later" guide box
                string guideText = Tr("TM_VfxStartup_WhereToChange",
                    "Where to change anytime later: Options -> Mod Settings -> A RimWorld of Magic -> \"Display & Visuals\" tab.\nThere you can also adjust Spell VFX & Glow Intensity, 2.5D Cast Circles, Class Auras, and Ability Icon Style (New / Old-style).");
                float guideTextH = Mathf.Max(42f, Text.CalcHeight(guideText, w - 24f));
                Rect guideBox = new Rect(inRect.x, y, w, guideTextH + 14f);
                Widgets.DrawBoxSolid(guideBox, new Color(0.11f, 0.14f, 0.19f, 0.94f));
                Widgets.DrawBoxSolid(new Rect(guideBox.x, guideBox.y, 4f, guideBox.height), new Color(0.94f, 0.78f, 0.36f, 0.95f));
                GUI.color = new Color(0.86f, 0.92f, 0.98f);
                Widgets.Label(new Rect(guideBox.x + 14f, guideBox.y + 7f, guideBox.width - 22f, guideTextH), guideText);
                GUI.color = Color.white;
                y = guideBox.yMax + 10f;

                // 5. Direct shortcut button to Mod Settings -> Display & Visuals tab
                float openBtnW = Mathf.Min(380f, w);
                Rect openBtnRect = new Rect(inRect.x + (w - openBtnW) * 0.5f, Mathf.Min(y, inRect.yMax - 32f), openBtnW, 30f);
                if (Widgets.ButtonText(openBtnRect, Tr("TM_VfxStartup_OpenSettings", "Open \"Display & Visuals\" Settings...")))
                {
                    CommitChoice(settings, Settings.EffectiveVfxQualityTier());
                    Close();
                    if (Controller.Instance != null)
                    {
                        SettingsHubDrawer.ActiveTab = SettingsHubTab.DisplayAndVisuals;
                        Find.WindowStack?.Add(new Dialog_ModSettings(Controller.Instance));
                    }
                }
            }
            finally
            {
                fontGuard.Dispose();
            }
        }

        private void DrawTierChoiceCard(Rect rect, VfxQualityTier tier, string title, string description, Color accent)
        {
            bool hovered = Mouse.IsOver(rect);
            Color bg = hovered
                ? new Color(accent.r * 0.22f + 0.10f, accent.g * 0.22f + 0.11f, accent.b * 0.22f + 0.14f, 0.96f)
                : new Color(0.13f, 0.15f, 0.19f, 0.92f);

            Widgets.DrawBoxSolid(rect, bg);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 5f, rect.height), accent);
            GUI.color = hovered ? accent : new Color(accent.r, accent.g, accent.b, 0.50f);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            float selectBtnW = 132f;
            Rect textArea = new Rect(rect.x + 14f, rect.y + 5f, rect.width - selectBtnW - 28f, rect.height - 10f);

            Text.Font = GameFont.Small;
            GUI.color = Color.Lerp(Color.white, accent, 0.38f);
            Widgets.Label(new Rect(textArea.x, textArea.y, textArea.width, 22f), title);

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.84f, 0.87f, 0.91f);
            Widgets.Label(new Rect(textArea.x, textArea.y + 22f, textArea.width, textArea.height - 20f), description);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            Rect btnRect = new Rect(rect.xMax - selectBtnW - 10f, rect.y + (rect.height - 30f) * 0.5f, selectBtnW, 30f);
            string selectLabel = Tr("TM_VfxStartup_SelectBtn", "Select");
            if (Widgets.ButtonText(btnRect, selectLabel) || Widgets.ButtonInvisible(textArea))
            {
                CommitChoice(settings, tier);
                Close();
            }
        }

        public static void CommitChoice(Settings s, VfxQualityTier chosenTier)
        {
            if (s == null) return;
            s.vfxQualityTier = chosenTier;
            s.vfxQualityStartupChoiceDone = true;
            try
            {
                Controller.Instance?.WriteSettings();
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM] Could not persist VFX startup quality choice: {ex.Message}");
            }
        }

        private readonly struct TextFontGuard : IDisposable
        {
            private readonly GameFont prevFont;
            private readonly TextAnchor prevAnchor;
            private readonly Color prevColor;

            public TextFontGuard()
            {
                prevFont = Text.Font;
                prevAnchor = Text.Anchor;
                prevColor = GUI.color;
            }

            public void Dispose()
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }
    }

    [HarmonyPatch(typeof(MainMenuDrawer), nameof(MainMenuDrawer.MainMenuOnGUI))]
    internal static class VfxQualityStartupMainMenuPatch
    {
        private static void Postfix()
        {
            TryShowIfPending(inEntryMenu: true);
        }

        internal static void TryShowIfPending(bool inEntryMenu)
        {
            Settings s = Settings.Instance;
            if (s == null || s.vfxQualityStartupChoiceDone || Controller.Instance == null || Find.WindowStack == null)
                return;
            if (inEntryMenu && Current.ProgramState != ProgramState.Entry)
                return;
            if (Find.WindowStack.IsOpen<ClassProgressionStartupChoice>()
                || Find.WindowStack.IsOpen<VfxQualityStartupChoiceWindow>()
                || Find.WindowStack.IsOpen<Dialog_ModSettings>())
            {
                return;
            }
            Find.WindowStack.Add(new VfxQualityStartupChoiceWindow(s));
        }
    }

    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootOnGUI))]
    internal static class VfxQualityStartupPlayFallbackPatch
    {
        private static void Postfix()
        {
            if (Current.ProgramState == ProgramState.Playing)
                VfxQualityStartupMainMenuPatch.TryShowIfPending(inEntryMenu: false);
        }
    }
}
