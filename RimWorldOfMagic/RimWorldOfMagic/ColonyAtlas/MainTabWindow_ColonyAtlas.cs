using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.ColonyAtlas
{
    [StaticConstructorOnStartup]
    public sealed class MainTabWindow_ColonyAtlas : MainTabWindow
    {
        // Grimoire-matched palette
        private static readonly Color BgObsidian = new Color(0.06f, 0.065f, 0.09f, 0.99f);
        private static readonly Color PanelObsidian = new Color(0.085f, 0.09f, 0.115f, 0.97f);
        private static readonly Color GoldText = new Color(0.84f, 0.68f, 0.36f, 1f);
        private static readonly Color GoldBright = new Color(0.98f, 0.86f, 0.48f, 1f);
        private static readonly Color BronzeBtn = new Color(0.36f, 0.27f, 0.16f, 0.96f);
        private static readonly Color BronzeBtnHover = new Color(0.47f, 0.36f, 0.21f, 0.98f);
        private static readonly Color BronzeBorder = new Color(0.68f, 0.53f, 0.30f, 0.92f);
        private static readonly Color ArcaneBracket = new Color(0.42f, 0.72f, 0.96f, 0.88f);
        private static readonly Color ArcaneViolet = new Color(0.62f, 0.40f, 0.94f, 1f);

        private static Texture2D gemTex;
        private static Texture2D octagonTex;
        private static Texture2D diamondStarTex;
        private static Texture2D originStarTex;
        private static Texture2D ringTex;
        private static Texture2D glowTex;
        private static Texture2D notesIconTex;
        private static Texture2D codexIconTex;
        private static Texture2D sealIconTex;
        private static Texture2D fragmentIconTex;
        private static Texture2D shardIconTex;
        private static Texture2D heartIconTex;
        private static Texture2D subCoreIconTex;
        private static readonly Color DormantAmber = new Color(0.86f, 0.56f, 0.22f, 0.96f);

        private struct StarDot { public Vector2 Pos; public float Size; public float Phase; public float Alpha; }
        private static StarDot[] starfield;

        private Vector2 panWorld = Vector2.zero;
        private Vector2 targetPanWorld = Vector2.zero;
        private bool smoothPanning;
        private float zoom = 0.50f;
        private bool dragging;
        private Vector2 lastMousePos;

        private string searchQuery = "";
        private bool showSummary = true;
        private Vector2 summaryScroll;
        private AtlasNode hoveredNode;
        private bool dirtyAtlasSettings;
        private bool draggingWidthSlider;

        internal const float WidthPillWidth = 316f;
        internal const float WidthLabelWidth = 104f;
        internal const float WidthTrackGap = 8f;
        internal const float WidthTrackPadRight = 12f;
        internal const float WidthTrackWidth = WidthPillWidth - WidthLabelWidth - WidthTrackGap - WidthTrackPadRight;

        internal bool IsDraggingWidthSlider => draggingWidthSlider;

        internal static float WidthPillScreenX(float screenWidth)
            => Mathf.Round((screenWidth - WidthPillWidth) * 0.5f);

        internal static float WidthTrackScreenX(float screenWidth)
            => WidthPillScreenX(screenWidth) + WidthLabelWidth + WidthTrackGap;

        internal static float FactorFromScreenMouseX(float mouseScreenX, float screenWidth)
        {
            float trackX = WidthTrackScreenX(screenWidth);
            float t = Mathf.Clamp01((mouseScreenX - trackX) / WidthTrackWidth);
            float raw = Mathf.Lerp(0.35f, 1f, t);
            return ModOptions.Settings.ClampAtlasWidthFactor(Mathf.Round(raw * 200f) / 200f);
        }

        public override Vector2 RequestedTabSize => new Vector2(
            ModOptions.Settings.EffectiveAtlasWidth(UI.screenWidth, ModOptions.Settings.Instance?.atlasWidthFactor ?? 1f),
            UI.screenHeight - 76f);
        protected override float Margin => 6f;

        protected override void SetInitialSizeAndPosition()
        {
            base.SetInitialSizeAndPosition();
            SyncCenteredWindowRect();
        }

        private void SyncCenteredWindowRect()
        {
            float targetW = Mathf.Round(Mathf.Min(UI.screenWidth,
                ModOptions.Settings.EffectiveAtlasWidth(UI.screenWidth, ModOptions.Settings.Instance?.atlasWidthFactor ?? 1f)));
            float targetH = Mathf.Round(Mathf.Min(UI.screenHeight - 35f, UI.screenHeight - 76f));
            windowRect.width = targetW;
            windowRect.height = targetH;
            windowRect.x = Mathf.Round((UI.screenWidth - targetW) * 0.5f);
            windowRect.y = Mathf.Round((UI.screenHeight - 35f) - targetH);
        }

        private void ApplyWidthFactor(float nextFactor)
        {
            if (ModOptions.Settings.Instance == null) return;
            nextFactor = ModOptions.Settings.ClampAtlasWidthFactor(nextFactor);
            if (Mathf.Abs(nextFactor - ModOptions.Settings.Instance.atlasWidthFactor) > 0.0005f)
            {
                ModOptions.Settings.Instance.atlasWidthFactor = nextFactor;
                dirtyAtlasSettings = true;
            }
        }

        private void EndWidthSliderDrag()
        {
            draggingWidthSlider = false;
            if (dirtyAtlasSettings)
            {
                dirtyAtlasSettings = false;
                ModOptions.Controller.Instance?.WriteSettings();
            }
        }

        public override void WindowOnGUI()
        {
            if (draggingWidthSlider)
            {
                if (!Input.GetMouseButton(0) || (Event.current != null && Event.current.rawType == EventType.MouseUp))
                {
                    EndWidthSliderDrag();
                }
                else
                {
                    ApplyWidthFactor(FactorFromScreenMouseX(UI.MousePositionOnUIInverted.x, UI.screenWidth));
                }
            }
            SyncCenteredWindowRect();
            base.WindowOnGUI();
        }

        public override void PostClose()
        {
            base.PostClose();
            EndWidthSliderDrag();
        }

        private static void EnsureVisualAssets()
        {
            if (gemTex != null) return;
            gemTex = BuildGemTexture(64);
            octagonTex = BuildPolygonTexture(96, 8, false);
            diamondStarTex = BuildStarCrestTexture(96, 4);
            originStarTex = BuildStarCrestTexture(128, 8);
            ringTex = BuildCircleTexture(96, true, false);
            glowTex = BuildCircleTexture(96, false, true);
            notesIconTex = ContentFinder<Texture2D>.Get("Things/Item/Resource/DevelopmentNotes", false);
            codexIconTex = ContentFinder<Texture2D>.Get("Things/Item/ColonyAtlas/AetherCodex", false);
            sealIconTex = ContentFinder<Texture2D>.Get("Things/Item/ColonyAtlas/KnowledgeSeal", false);
            fragmentIconTex = ContentFinder<Texture2D>.Get("Things/Item/ColonyAtlas/AxiomFragment", false);
            shardIconTex = ContentFinder<Texture2D>.Get("Things/Item/ColonyAtlas/CoreShard", false);
            heartIconTex = ContentFinder<Texture2D>.Get("Buildings/ColonyAtlas/ColonyHeart_MenuIcon", false);
            subCoreIconTex = ContentFinder<Texture2D>.Get("Buildings/ColonyAtlas/AtlasSubCore_MenuIcon", false);

            var rng = new System.Random(42077);
            starfield = new StarDot[160];
            for (int i = 0; i < starfield.Length; i++)
            {
                starfield[i] = new StarDot
                {
                    Pos = new Vector2((float)(rng.NextDouble() * 3400.0 - 1700.0), (float)(rng.NextDouble() * 3400.0 - 1700.0)),
                    Size = 1.4f + (float)rng.NextDouble() * 2.4f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    Alpha = 0.16f + (float)rng.NextDouble() * 0.34f
                };
            }
        }

        private static Texture2D BuildCircleTexture(int size, bool isRing, bool isGlow)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = isGlow ? Mathf.Pow(Mathf.Clamp01(1f - r), 2.3f)
                        : isRing ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.09f)
                        : Mathf.Clamp01((0.95f - r) / 0.08f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildGemTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((0.92f - r) / 0.08f);
                    // Faceted gem shading: brighter top-left core, richer rim
                    float sheen = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.25f) * (dx + 0.25f) + (dy + 0.25f) * (dy + 0.25f)) * 0.9f);
                    float shade = 0.68f + 0.32f * sheen;
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildPolygonTexture(int size, int sides, bool outlineOnly)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            float sector = Mathf.PI * 2f / sides;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) + sector * 0.5f;
                    float local = Mathf.Repeat(ang, sector) - sector * 0.5f;
                    float polyR = 0.88f * Mathf.Cos(sector * 0.5f) / Mathf.Max(0.01f, Mathf.Cos(local));
                    float dist = r / polyR;
                    float a = outlineOnly
                        ? Mathf.Clamp01(1f - Mathf.Abs(dist - 0.92f) / 0.10f)
                        : Mathf.Clamp01((1.0f - dist) / 0.08f);
                    float bevel = dist > 0.72f ? 0.76f : 0.86f + 0.14f * Mathf.Clamp01(1f - (dx + dy) * 0.5f);
                    tex.SetPixel(x, y, new Color(bevel, bevel, bevel, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildStarCrestTexture(int size, int points)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float wave = 0.5f + 0.5f * Mathf.Cos(ang * points);
                    float targetR = Mathf.Lerp(0.62f, 0.94f, Mathf.Pow(wave, 1.8f));
                    float dist = r / targetR;
                    float a = Mathf.Clamp01((1.0f - dist) / 0.08f);
                    float shade = 0.72f + 0.28f * Mathf.Clamp01(1f - r * 0.7f);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            tex.Apply(false, true);
            return tex;
        }

        private static void DrawCornerBrackets(Rect rect, Color color, float len = 12f, float thick = 2f)
        {
            // Signature Grimoire L-shaped corner brackets
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, len, thick), color);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, thick, len), color);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - len, rect.y, len, thick), color);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - thick, rect.y, thick, len), color);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - thick, len, thick), color);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - len, thick, len), color);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - len, rect.yMax - thick, len, thick), color);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - thick, rect.yMax - len, thick, len), color);
        }

        private static bool DrawGrimoireButton(Rect rect, string label, Color? accent = null)
        {
            bool hover = Mouse.IsOver(rect);
            Color fill = accent.HasValue
                ? new Color(accent.Value.r * (hover ? 0.34f : 0.22f), accent.Value.g * (hover ? 0.34f : 0.22f), accent.Value.b * (hover ? 0.34f : 0.22f), 0.96f)
                : (hover ? BronzeBtnHover : BronzeBtn);
            Color border = accent.HasValue
                ? Color.Lerp(accent.Value, GoldBright, hover ? 0.45f : 0.15f)
                : (hover ? GoldBright : BronzeBorder);

            Widgets.DrawBoxSolid(rect, fill);
            GUI.color = border;
            Widgets.DrawBox(rect, 1);
            GUI.color = hover ? Color.white : new Color(0.95f, 0.91f, 0.82f);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            return Widgets.ButtonInvisible(rect);
        }

        public override void PreOpen()
        {
            base.PreOpen();
            ColonyAtlasGraph.EnsureInitialized();
            EnsureVisualAssets();
            dragging = false;
            draggingWidthSlider = false;
            smoothPanning = false;
        }

        private string Tr(string key, string fallback)
            => key.CanTranslate() ? key.Translate().Resolve() : fallback;

        public override void DoWindowContents(Rect inRect)
        {
            EnsureVisualAssets();
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null) return;

            // Outer Grimoire obsidian frame
            Widgets.DrawBoxSolid(inRect, BgObsidian);

            float topBarH = 44f;
            float infraBarH = atlas.IsHeartSystemEnforced ? 28f : 0f;
            float infraGap = atlas.IsHeartSystemEnforced ? 4f : 0f;
            float bottomBarH = 30f;
            float summaryW = showSummary ? 280f : 0f;
            float bodyH = inRect.height - topBarH - infraBarH - infraGap - bottomBarH - 12f;

            Rect topBar = new Rect(inRect.x, inRect.y, inRect.width, topBarH);
            Rect infraBar = new Rect(inRect.x, topBar.yMax + 4f, inRect.width, infraBarH);
            float bodyTop = atlas.IsHeartSystemEnforced ? (infraBar.yMax + 6f) : (topBar.yMax + 6f);
            Rect canvasRect = new Rect(inRect.x, bodyTop, inRect.width - summaryW - (showSummary ? 8f : 0f), bodyH);
            Rect summaryRect = new Rect(canvasRect.xMax + 8f, canvasRect.y, summaryW, bodyH);
            Rect bottomBar = new Rect(inRect.x, canvasRect.yMax + 6f, inRect.width, bottomBarH);

            DrawTopBar(topBar, atlas);
            if (atlas.IsHeartSystemEnforced)
                DrawInfrastructureBar(infraBar, atlas);
            DrawBottomBar(bottomBar);
            DrawCanvas(canvasRect, atlas);
            if (showSummary)
                DrawSummaryPanel(summaryRect, atlas);
        }

        private void DrawBottomBar(Rect bar)
        {
            Widgets.DrawBoxSolid(bar, PanelObsidian);
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.45f);
            Widgets.DrawBox(bar, 1);
            GUI.color = Color.white;

            // Screen-locked center pill: its exact pixel X on the monitor never shifts by even 0.5px while windowRect resizes!
            float localPillX = WidthPillScreenX(UI.screenWidth) - windowRect.x - Margin;
            float localTrackX = localPillX + WidthLabelWidth + WidthTrackGap;
            Rect pillRect = new Rect(localPillX, bar.y + 3f, WidthPillWidth, bar.height - 6f);
            Rect hitRect = new Rect(localTrackX - 10f, bar.y, WidthTrackWidth + 20f, bar.height);

            // Left controls hint (clipped cleanly before centered width slider)
            float leftAvail = pillRect.x - (bar.x + 12f) - 8f;
            if (leftAvail >= 120f)
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.76f, 0.70f, 0.58f, 0.78f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(bar.x + 12f, bar.y, leftAvail, bar.height),
                    Tr("TM_Atlas_ControlsHint", "Drag: Pan  |  Scroll: Zoom  |  Left-Click: Unlock / upgrade node"));
                GUI.color = Color.white;
            }

            if (ModOptions.Settings.Instance != null)
            {
                Event ev = Event.current;
                bool mouseOverTrack = Mouse.IsOver(hitRect);
                if (ev != null && ev.type == EventType.MouseDown && mouseOverTrack)
                {
                    if (ev.button == 0)
                    {
                        draggingWidthSlider = true;
                        dragging = false;
                        ApplyWidthFactor(FactorFromScreenMouseX(UI.MousePositionOnUIInverted.x, UI.screenWidth));
                        SoundDefOf.DragSlider.PlayOneShotOnCamera();
                        ev.Use();
                    }
                    else if (ev.button == 1)
                    {
                        draggingWidthSlider = false;
                        ApplyWidthFactor(1f);
                        EndWidthSliderDrag();
                        SoundDefOf.Click.PlayOneShotOnCamera();
                        ev.Use();
                    }
                }
                else if (draggingWidthSlider && ev != null && (ev.type == EventType.MouseDrag || ev.type == EventType.MouseUp))
                {
                    if (ev.type == EventType.MouseUp)
                        EndWidthSliderDrag();
                    ev.Use();
                }

                bool activeVisual = draggingWidthSlider || mouseOverTrack;
                Widgets.DrawBoxSolid(pillRect, new Color(0.12f, 0.11f, 0.16f, activeVisual ? 0.94f : 0.62f));
                GUI.color = activeVisual
                    ? new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.78f)
                    : new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.42f);
                Widgets.DrawBox(pillRect, 1);
                GUI.color = Color.white;

                float curFactor = ModOptions.Settings.ClampAtlasWidthFactor(ModOptions.Settings.Instance.atlasWidthFactor);
                string widthText = $"{Tr("TM_Atlas_Width", "Width")}: {curFactor:P0}";
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = activeVisual ? GoldBright : GoldText;
                Widgets.Label(new Rect(localPillX, bar.y, WidthLabelWidth, bar.height), widthText);
                GUI.color = Color.white;

                // Recessed rail + gilded active fill + tactile thumb handle
                Rect railRect = new Rect(localTrackX, bar.center.y - 3f, WidthTrackWidth, 6f);
                Widgets.DrawBoxSolid(railRect, new Color(0.035f, 0.035f, 0.055f, 0.96f));
                float norm = Mathf.InverseLerp(0.35f, 1f, curFactor);
                float fillW = Mathf.Round(WidthTrackWidth * norm);
                if (fillW > 1f)
                {
                    Widgets.DrawBoxSolid(new Rect(railRect.x, railRect.y + 1f, fillW, railRect.height - 2f),
                        activeVisual ? GoldBright : GoldText);
                }
                GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, activeVisual ? 0.85f : 0.55f);
                Widgets.DrawBox(railRect, 1);

                float thumbCenterX = localTrackX + WidthTrackWidth * norm;
                Rect thumbRect = new Rect(Mathf.Round(thumbCenterX - 6f), Mathf.Round(bar.center.y - 8f), 12f, 16f);
                Widgets.DrawBoxSolid(thumbRect, activeVisual ? GoldBright : new Color(0.72f, 0.57f, 0.31f, 0.98f));
                GUI.color = activeVisual ? Color.white : GoldBright;
                Widgets.DrawBox(thumbRect, 1);
                GUI.color = Color.white;

                TooltipHandler.TipRegion(pillRect, Tr("TM_AtlasWidthSliderDesc", "Adjust the horizontal width of the Colony Atlas window (helpful on ultrawide monitors)."));
            }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawTopBar(Rect bar, GameComponent_ColonyAtlas atlas)
        {
            Widgets.DrawBoxSolid(bar, PanelObsidian);
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.55f);
            Widgets.DrawBox(bar, 1);
            GUI.color = Color.white;
            DrawCornerBrackets(bar, ArcaneBracket, 10f, 1.5f);

            float x = bar.x + 12f;
            float y = bar.y + 8f;
            float h = bar.height - 16f;

            // Gilded Grimoire Title
            int notes = atlas.CountAvailableNotes();
            int extraLevels = atlas.AdditionalLevelsInvested;
            string titleText = $"{Tr("TM_Atlas_Title", "Colony Atlas")}";
            string countText = extraLevels > 0
                ? $"({atlas.UnlockedCount}/{atlas.TotalUnlockableNodes} · +{extraLevels})"
                : $"({atlas.UnlockedCount}/{atlas.TotalUnlockableNodes})";
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = GoldText;
            float titleW = Text.CalcSize(titleText).x + 6f;
            Widgets.Label(new Rect(x, y - 2f, titleW, h + 4f), titleText);
            x += titleW + 2f;

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.75f, 0.72f, 0.66f);
            float cntW = Text.CalcSize(countText).x + 8f;
            Rect cntRect = new Rect(x, y, cntW, h);
            Widgets.Label(cntRect, countText);
            TooltipHandler.TipRegion(cntRect,
                $"{Tr("TM_Atlas_Status_Unlocked", "Unlocked")}: {atlas.UnlockedCount}/{atlas.TotalUnlockableNodes}\n" +
                $"{Tr("TM_Atlas_TotalRanks", "Total Node Ranks")}: {atlas.TotalLevelsInvested}/{atlas.TotalMaxLevels}\n" +
                $"{Tr("TM_Atlas_NotesSpent", "Notes Invested")}: {atlas.TotalNotesSpent}\n" +
                $"{Tr("TM_Atlas_CodicesSpent", "Aether Codices Invested")}: {atlas.TotalCodicesSpent}");
            GUI.color = Color.white;
            x += cntW + 6f;

            // 1. Notes of Development badge (Tier 1 entry unlocks)
            string notesLabel = $"{notes}";
            Text.Font = GameFont.Small;
            float badgeW = Math.Max(62f, Text.CalcSize(notesLabel).x + 34f);
            Rect notesRect = new Rect(x, y, badgeW, h);
            Widgets.DrawBoxSolid(notesRect, new Color(0.16f, 0.11f, 0.24f, 0.96f));
            GUI.color = new Color(0.74f, 0.56f, 0.98f, 0.85f);
            Widgets.DrawBox(notesRect, 1);
            GUI.color = Color.white;
            if (notesIconTex != null)
                GUI.DrawTexture(new Rect(notesRect.x + 4f, notesRect.y + 2f, h - 4f, h - 4f), notesIconTex);
            GUI.color = GoldBright;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(notesRect.x + h - 2f, notesRect.y, notesRect.width - h, h), notesLabel);
            GUI.color = Color.white;
            TooltipHandler.TipRegion(notesRect,
                $"{Tr("TM_Atlas_NotesAvail", "Notes of Development")}: {notes}\n{Tr("TM_Atlas_NotesUsageTip", "Used to unlock Tier 1 entry nodes around the center.")}");
            x += badgeW + 6f;

            if (atlas.IsHeartSystemEnforced)
            {
                // 2. Aether Codices badge (Tier 2+ unlocks & all Lv 2+ multi-level upgrades)
                int codices = atlas.CountAvailableCodices();
                string codexLabel = $"{codices}";
                float codexW = Math.Max(62f, Text.CalcSize(codexLabel).x + 34f);
                Rect codexRect = new Rect(x, y, codexW, h);
                Widgets.DrawBoxSolid(codexRect, new Color(0.09f, 0.17f, 0.25f, 0.96f));
                GUI.color = new Color(0.36f, 0.82f, 0.98f, 0.88f);
                Widgets.DrawBox(codexRect, 1);
                GUI.color = Color.white;
                if (codexIconTex != null)
                    GUI.DrawTexture(new Rect(codexRect.x + 4f, codexRect.y + 2f, h - 4f, h - 4f), codexIconTex);
                GUI.color = new Color(0.74f, 0.94f, 1.0f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(codexRect.x + h - 2f, codexRect.y, codexRect.width - h, h), codexLabel);
                GUI.color = Color.white;
                TooltipHandler.TipRegion(codexRect,
                    $"{Tr("TM_Atlas_CodicesAvail", "Aether Codices")}: {codices}\n{Tr("TM_Atlas_CodicesUsageTip", "Crafted at a Scribing Table. Used to unlock Tier 2–4 nodes and upgrade any node to Lv. 2+.")}");
                x += codexW + 6f;

                // 3. Seals of Knowledge + Quest Axiom Fragments badge (clickable when >= 10 fragments to assemble 1 Seal)
                int seals = atlas.CountAvailableSeals();
                int frags = atlas.CountAvailableFragments();
                bool canAssemble = frags >= ColonyAtlasDefs.FragmentsPerKnowledgeSeal;
                string sealLabel = $"{seals} ({frags}/{ColonyAtlasDefs.FragmentsPerKnowledgeSeal})";
                Text.Font = GameFont.Tiny;
                float sealW = Math.Max(88f, Text.CalcSize(sealLabel).x + h + 10f);
                Rect sealRect = new Rect(x, y, sealW, h);
                bool hoverSeal = Mouse.IsOver(sealRect);
                Widgets.DrawBoxSolid(sealRect, canAssemble
                    ? new Color(0.24f, 0.19f, 0.08f, hoverSeal ? 0.98f : 0.94f)
                    : new Color(0.15f, 0.13f, 0.11f, 0.96f));
                GUI.color = canAssemble ? GoldBright : new Color(0.82f, 0.68f, 0.36f, 0.85f);
                Widgets.DrawBox(sealRect, 1);
                GUI.color = Color.white;
                Texture2D sTex = (seals > 0 || sealIconTex != null) ? (sealIconTex ?? fragmentIconTex) : fragmentIconTex;
                if (sTex != null)
                    GUI.DrawTexture(new Rect(sealRect.x + 4f, sealRect.y + 2f, h - 4f, h - 4f), sTex);
                GUI.color = canAssemble ? GoldBright : new Color(0.94f, 0.88f, 0.72f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(sealRect.x + h - 2f, sealRect.y, sealRect.width - h, h), sealLabel);
                GUI.color = Color.white;
                if (canAssemble && Widgets.ButtonInvisible(sealRect))
                {
                    if (atlas.TryAssembleKnowledgeSeal(freeGodMode: false))
                        SoundDefOf.TechprintApplied?.PlayOneShotOnCamera();
                }
                string sealTip = $"{Tr("TM_Atlas_SealsAvail", "Seals of Knowledge")}: {seals}\n" +
                                 $"{Tr("TM_Atlas_FragmentsAvail", "Ancient Axiom Fragments (Quest Reward)")}: {frags}/{ColonyAtlasDefs.FragmentsPerKnowledgeSeal}\n" +
                                 Tr("TM_Atlas_SealsUsageTip", "10 Fragments assemble into 1 Seal (at a Scribing Table or by clicking here). Seals unseal Tier 2 branches and raise the global Node Mastery Cap.");
                TooltipHandler.TipRegion(sealRect, sealTip);
                x += sealW + 8f;
            }

            // Right-aligned Grimoire bronze controls (computed first so branch buttons never collide on narrow windows)
            float rx = bar.xMax - 10f;
            float toggleW = 84f;
            rx -= toggleW;
            if (DrawGrimoireButton(new Rect(rx, y + 2f, toggleW, h - 4f),
                showSummary ? Tr("TM_Atlas_HideStats", "Hide Stats") : Tr("TM_Atlas_ShowStats", "Stats")))
                showSummary = !showSummary;

            rx -= 66f;
            if (DrawGrimoireButton(new Rect(rx, y + 2f, 62f, h - 4f), Tr("TM_Atlas_FitAll", "Fit All")))
            {
                targetPanWorld = Vector2.zero;
                zoom = ColonyAtlasGraph.Clusters.Count > 0 ? 0.22f : 0.30f;
                smoothPanning = true;
            }

            rx -= 64f;
            if (DrawGrimoireButton(new Rect(rx, y + 2f, 60f, h - 4f), Tr("TM_Atlas_Center", "Center")))
            {
                targetPanWorld = Vector2.zero;
                zoom = 0.56f;
                smoothPanning = true;
            }

            // 6 Branch Medallion Buttons
            AtlasBranch[] branches =
            {
                AtlasBranch.Warfare, AtlasBranch.Craft, AtlasBranch.Arcane,
                AtlasBranch.Vitality, AtlasBranch.Nature, AtlasBranch.Medicine
            };
            Text.Font = GameFont.Tiny;
            for (int i = 0; i < branches.Length; i++)
            {
                var br = branches[i];
                string bName = AtlasLocalization.BranchLabel(br);
                float bw = Mathf.Clamp(Text.CalcSize(bName).x + 16f, 60f, 114f);
                if (x + bw > rx - 10f)
                    break;
                Rect bRect = new Rect(x, y + 2f, bw, h - 4f);
                if (DrawGrimoireButton(bRect, bName, AtlasLocalization.BranchColor(br)))
                {
                    targetPanWorld = ColonyAtlasGraph.BranchFocus(br);
                    zoom = Mathf.Max(zoom, 0.56f);
                    smoothPanning = true;
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                }
                x += bw + 4f;
            }

            float searchW = Mathf.Clamp(rx - x - 12f, 84f, 175f);
            if (searchW >= 84f)
            {
                rx -= searchW + 8f;
                Rect sRect = new Rect(rx, y + 2f, searchW, h - 4f);
                searchQuery = Widgets.TextField(sRect, searchQuery ?? "");
                if (string.IsNullOrEmpty(searchQuery))
                {
                    GUI.color = new Color(0.68f, 0.65f, 0.58f, 0.72f);
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(sRect.x + 6f, sRect.y, sRect.width - 8f, sRect.height), Tr("TM_Atlas_SearchHint", "Search bonus..."));
                    GUI.color = Color.white;
                }
            }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawInfrastructureBar(Rect bar, GameComponent_ColonyAtlas atlas)
        {
            Widgets.DrawBoxSolid(bar, PanelObsidian);
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.48f);
            Widgets.DrawBox(bar, 1);
            GUI.color = Color.white;

            float x = bar.x + 10f;
            float y = bar.y + 3f;
            float h = bar.height - 6f;
            Text.Font = GameFont.Tiny;

            float heartEff = atlas.GetGlobalHeartEfficiency(out bool hasHeart, out int opSubCores);
            int effPct = Mathf.RoundToInt(heartEff * 100f);
            int loadPts = atlas.ComputeRequestedHeartLoadPoints();
            float drainFactor = atlas.GetHeartDrainFactor();
            int redPct = Mathf.RoundToInt((1f - drainFactor) * 100f);

            // 1. Heart of the Colony Resonance Pill
            string heartText = hasHeart
                ? $"{Tr("TM_Atlas_HeartLabel", "Heart of the Colony")}: {effPct}% · {Tr("TM_Atlas_LoadShort", "Load")} {loadPts}"
                : Tr("TM_Atlas_NoHeartBuilt", "Heart of the Colony: Not Built (Atlas Dormant)");
            Color heartCol = !hasHeart ? DormantAmber
                : (effPct >= 80 ? new Color(0.46f, 0.94f, 0.72f) : (effPct >= 25 ? GoldBright : new Color(0.95f, 0.45f, 0.42f)));
            float heartW = Mathf.Min(bar.width * 0.40f, Text.CalcSize(heartText).x + (heartIconTex != null ? h + 16f : 18f));
            Rect heartRect = new Rect(x, y, heartW, h);
            Widgets.DrawBoxSolid(heartRect, new Color(0.11f, 0.12f, 0.16f, 0.96f));
            GUI.color = new Color(heartCol.r, heartCol.g, heartCol.b, 0.78f);
            Widgets.DrawBox(heartRect, 1);
            GUI.color = Color.white;
            if (heartIconTex != null)
                GUI.DrawTexture(new Rect(heartRect.x + 4f, heartRect.y + 1f, h - 2f, h - 2f), heartIconTex);
            GUI.color = heartCol;
            Text.Anchor = TextAnchor.MiddleLeft;
            float hTextX = heartIconTex != null ? (heartRect.x + h + 4f) : (heartRect.x + 8f);
            Widgets.Label(new Rect(hTextX, heartRect.y, heartRect.xMax - hTextX - 4f, h), heartText);
            GUI.color = Color.white;

            string drainDetail;
            if (AetherFlow.AetherFlowToggleUtility.IsEnabled)
            {
                float perSec = CompColonyHeart.ComputeRequiredAetherPerStep(loadPts, drainFactor)
                    * (60f / AetherFlow.MapComponent_AetherFlow.FluidStepIntervalTicks);
                drainDetail = $"{Tr("TM_Atlas_AetherSiphonLabel", "Passive Aether Siphon")}: {perSec:0.00}/s (-{redPct}%)";
            }
            else
            {
                float perDay = CompColonyHeart.ComputeRequiredMagicytePerDay(loadPts, drainFactor);
                drainDetail = $"{Tr("TM_Atlas_MagicyteDrainLabel", "Magicyte Upkeep")}: {perDay:0.0}/day (-{redPct}%)";
            }
            TooltipHandler.TipRegion(heartRect,
                $"{heartText}\n{drainDetail}\n{Tr("TM_Atlas_HeartTooltip", "Research & build the Heart of the Colony to power all Colony Atlas bonuses. Larger Atlas trees draw more mana; stabilize drain with Core Shard technologies.")}");
            x += heartW + 8f;

            // 2. Sub-Cores Pill (Bound / Operational)
            int boundSubs = atlas.BoundSubBranchCount;
            string subText = $"{Tr("TM_Atlas_SubCoresShort", "Sub-Cores")}: {boundSubs}/{opSubCores}";
            float subW = Text.CalcSize(subText).x + (subCoreIconTex != null ? h + 16f : 18f);
            if (x + subW < bar.xMax - 12f)
            {
                Rect subRect = new Rect(x, y, subW, h);
                bool deficit = boundSubs > opSubCores;
                Widgets.DrawBoxSolid(subRect, new Color(0.11f, 0.13f, 0.19f, 0.96f));
                GUI.color = deficit ? DormantAmber : new Color(0.44f, 0.80f, 0.98f, 0.80f);
                Widgets.DrawBox(subRect, 1);
                GUI.color = Color.white;
                if (subCoreIconTex != null)
                    GUI.DrawTexture(new Rect(subRect.x + 4f, subRect.y + 1f, h - 2f, h - 2f), subCoreIconTex);
                GUI.color = deficit ? DormantAmber : new Color(0.80f, 0.93f, 1.0f);
                Text.Anchor = TextAnchor.MiddleLeft;
                float sTextX = subCoreIconTex != null ? (subRect.x + h + 4f) : (subRect.x + 8f);
                Widgets.Label(new Rect(sTextX, subRect.y, subRect.xMax - sTextX - 4f, h), subText);
                GUI.color = Color.white;
                TooltipHandler.TipRegion(subRect,
                    $"{subText}\n{Tr("TM_Atlas_SubCoresTooltip", "Each Tier 3+ sub-branch (18 total across 6 branches) requires 1 active Atlas Sub-Core built within 8.9 tiles of the Heart of the Colony.")}");
                x += subW + 8f;
            }

            // 3. Global Node Mastery Cap Pill (+1 Unseal button when Seal available)
            int maxLvl = atlas.MaxUnlockedNodeLevel;
            bool canUnsealCap = maxLvl < GameComponent_ColonyAtlas.AbsoluteMaxNodeLevel && atlas.CanAffordOneSeal(DebugSettings.godMode);
            string capText = canUnsealCap
                ? $"{Tr("TM_Atlas_MasteryCapLabel", "Mastery Cap")}: {Tr("TM_Atlas_LevelShort", "Lv.")} {maxLvl}/{GameComponent_ColonyAtlas.AbsoluteMaxNodeLevel} [+1]"
                : $"{Tr("TM_Atlas_MasteryCapLabel", "Mastery Cap")}: {Tr("TM_Atlas_LevelShort", "Lv.")} {maxLvl}/{GameComponent_ColonyAtlas.AbsoluteMaxNodeLevel}";
            float capW = Text.CalcSize(capText).x + 18f;
            if (x + capW < bar.xMax - 12f)
            {
                Rect capRect = new Rect(x, y, capW, h);
                if (canUnsealCap)
                {
                    if (DrawGrimoireButton(capRect, capText, GoldBright))
                    {
                        if (atlas.TryRaiseMasteryLevelCap(DebugSettings.godMode))
                            SoundDefOf.TechprintApplied?.PlayOneShotOnCamera();
                    }
                }
                else
                {
                    Widgets.DrawBoxSolid(capRect, new Color(0.14f, 0.12f, 0.10f, 0.96f));
                    GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.72f);
                    Widgets.DrawBox(capRect, 1);
                    GUI.color = GoldText;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(capRect, capText);
                    GUI.color = Color.white;
                }
                TooltipHandler.TipRegion(capRect,
                    Tr("TM_Atlas_MasteryCapTooltip", "Maximum rank any Colony Atlas node can currently reach. Spend 1 Seal of Knowledge (assembled from 10 Quest Axiom Fragments) to raise the global Mastery Cap by +1 up to Lv. 6."));
                x += capW + 8f;
            }

            // 4. Core Shards Decoded Pill
            int shards = atlas.CoreShardsDecoded;
            string shardText = $"{Tr("TM_Atlas_CoreShardsLabel", "Core Shards")}: {shards}/{ColonyAtlasDefs.MaxCoreShards}";
            float shardW = Text.CalcSize(shardText).x + (shardIconTex != null ? h + 16f : 18f);
            if (x + shardW < bar.xMax - 12f)
            {
                Rect shardRect = new Rect(x, y, shardW, h);
                Widgets.DrawBoxSolid(shardRect, new Color(0.14f, 0.10f, 0.18f, 0.96f));
                GUI.color = new Color(0.70f, 0.50f, 0.95f, 0.78f);
                Widgets.DrawBox(shardRect, 1);
                GUI.color = Color.white;
                if (shardIconTex != null)
                    GUI.DrawTexture(new Rect(shardRect.x + 4f, shardRect.y + 1f, h - 2f, h - 2f), shardIconTex);
                GUI.color = new Color(0.88f, 0.78f, 1.0f);
                Text.Anchor = TextAnchor.MiddleLeft;
                float shTextX = shardIconTex != null ? (shardRect.x + h + 4f) : (shardRect.x + 8f);
                Widgets.Label(new Rect(shTextX, shardRect.y, shardRect.xMax - shTextX - 4f, h), shardText);
                GUI.color = Color.white;
                TooltipHandler.TipRegion(shardRect,
                    Tr("TM_Atlas_CoreShardsTooltip", "Core Shards are sold exclusively by rare traders. Decode them at a Research Bench to unlock Heart Stabilization I/II/III (-20% / -40% / -60% mana drain)."));
            }

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void DrawCanvas(Rect canvasRect, GameComponent_ColonyAtlas atlas)
        {
            // Deep arcane obsidian background with Grimoire corner brackets
            Widgets.DrawBoxSolid(canvasRect, new Color(0.042f, 0.040f, 0.068f, 1f));
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.5f);
            Widgets.DrawBox(canvasRect, 1);
            GUI.color = Color.white;
            DrawCornerBrackets(canvasRect, ArcaneBracket, 14f, 2f);

            if (smoothPanning)
            {
                panWorld = Vector2.Lerp(panWorld, targetPanWorld, 0.18f);
                if (Vector2.Distance(panWorld, targetPanWorld) < 2f)
                {
                    panWorld = targetPanWorld;
                    smoothPanning = false;
                }
            }

            HandleCanvasInput(canvasRect);

            GUI.BeginGroup(canvasRect);
            Vector2 localCenter = new Vector2(canvasRect.width * 0.5f, canvasRect.height * 0.5f);
            Vector2 WorldToLocal(Vector2 wPos) => localCenter + (wPos - panWorld) * zoom;
            float t = Time.realtimeSinceStartup;

            // 1. Soft arcane nebula behind Colony Heart & each branch sector
            Vector2 originLocal = WorldToLocal(Vector2.zero);
            float centerNebulaR = 520f * zoom;
            GUI.color = new Color(0.45f, 0.28f, 0.72f, 0.16f);
            GUI.DrawTexture(new Rect(originLocal.x - centerNebulaR, originLocal.y - centerNebulaR, centerNebulaR * 2f, centerNebulaR * 2f), glowTex);
            for (int i = 0; i < 6; i++)
            {
                var br = (AtlasBranch)i;
                Vector2 bp = WorldToLocal(ColonyAtlasGraph.BranchFocus(br));
                float brR = 460f * zoom;
                Color bc = AtlasLocalization.BranchColor(br);
                GUI.color = new Color(bc.r, bc.g, bc.b, 0.09f);
                GUI.DrawTexture(new Rect(bp.x - brR, bp.y - brR, brR * 2f, brR * 2f), glowTex);
            }

            // 1b. Satellite mod cluster nebulae
            var clusters = ColonyAtlasGraph.Clusters;
            for (int i = 0; i < clusters.Count; i++)
            {
                var cl = clusters[i];
                Vector2 cp = WorldToLocal(cl.CenterPos);
                float cr = 260f * zoom;
                Color cc = cl.Spec.AccentColor;
                GUI.color = new Color(cc.r, cc.g, cc.b, 0.14f);
                GUI.DrawTexture(new Rect(cp.x - cr, cp.y - cr, cr * 2f, cr * 2f), glowTex);
            }

            // 2. Twinkling parallax starfield
            if (starfield != null)
            {
                for (int i = 0; i < starfield.Length; i++)
                {
                    var s = starfield[i];
                    Vector2 sp = localCenter + (s.Pos - panWorld * 0.45f) * Mathf.Max(0.32f, zoom);
                    if (sp.x < -6f || sp.y < -6f || sp.x > canvasRect.width + 6f || sp.y > canvasRect.height + 6f) continue;
                    float tw = 0.6f + 0.4f * Mathf.Sin(t * 1.8f + s.Phase);
                    GUI.color = new Color(0.95f, 0.90f, 0.78f, s.Alpha * tw);
                    GUI.DrawTexture(new Rect(sp.x - s.Size * 0.5f, sp.y - s.Size * 0.5f, s.Size, s.Size), glowTex);
                }
            }

            // 3. Crisp vector Tier-Boundary circles, Sub-Core / Seal gate pips, and Ring I–IV corridor badges
            DrawTierBoundariesAndBadges(canvasRect, originLocal, atlas);

            // 4. Branch gilded titles around outer constellation
            if (zoom >= 0.20f)
            {
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.MiddleCenter;
                for (int i = 0; i < 6; i++)
                {
                    var br = (AtlasBranch)i;
                    float ang = i * 60f * Mathf.Deg2Rad;
                    Vector2 lp = WorldToLocal(new Vector2(Mathf.Cos(ang) * 1425f, Mathf.Sin(ang) * 1425f));
                    Color bc = Color.Lerp(AtlasLocalization.BranchColor(br), GoldBright, 0.30f);
                    GUI.color = new Color(bc.r, bc.g, bc.b, 0.85f);
                    Widgets.Label(new Rect(lp.x - 130f, lp.y - 18f, 260f, 36f), AtlasLocalization.BranchLabel(br));
                }

                // 4b. Satellite cluster gilded plaques
                for (int i = 0; i < clusters.Count; i++)
                {
                    var cl = clusters[i];
                    Vector2 tp = WorldToLocal(cl.TitlePos);
                    if (tp.x < -160f || tp.y < -60f || tp.x > canvasRect.width + 160f || tp.y > canvasRect.height + 60f)
                        continue;
                    Color cc = Color.Lerp(cl.Spec.AccentColor, GoldBright, 0.32f);
                    Text.Font = GameFont.Small;
                    GUI.color = new Color(cc.r, cc.g, cc.b, 0.94f);
                    Widgets.Label(new Rect(tp.x - 130f, tp.y - 14f, 260f, 24f), cl.Label);
                    if (zoom >= 0.34f && !string.IsNullOrEmpty(cl.Spec.SourceModName))
                    {
                        Text.Font = GameFont.Tiny;
                        GUI.color = new Color(0.82f, 0.78f, 0.70f, 0.75f);
                        Widgets.Label(new Rect(tp.x - 130f, tp.y + 8f, 260f, 18f), cl.Spec.SourceModName);
                    }
                }
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
            }

            // Pre-resolve hovered node & shortest locked path so ley-lines can glow along the previewed route
            Vector2 localMouse = Event.current.mousePosition;
            bool mouseInCanvas = localMouse.x >= 0f && localMouse.y >= 0f && localMouse.x <= canvasRect.width && localMouse.y <= canvasRect.height;
            hoveredNode = null;
            var nodes = ColonyAtlasGraph.AllNodes;
            if (mouseInCanvas)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    var cand = nodes[i];
                    Vector2 cp = WorldToLocal(cand.Pos);
                    float cr = Mathf.Max(5f, cand.Radius * zoom);
                    if (Vector2.Distance(localMouse, cp) <= Mathf.Max(cr + 3f, 9f))
                        hoveredNode = cand;
                }
            }

            HashSet<string> previewPathSet = null;
            List<string> previewPathList = null;
            int previewNotesCost = 0;
            int previewCodexCost = 0;
            if (hoveredNode != null && !atlas.IsUnlocked(hoveredNode.Id))
            {
                (previewPathList, previewNotesCost, previewCodexCost) = atlas.FindShortestLockedPathDetailed(hoveredNode.Id);
                if (previewPathList.Count > 0)
                    previewPathSet = new HashSet<string>(previewPathList, StringComparer.Ordinal);
            }

            // 5. Two-pass glowing ley-lines (dormant unlocked segments render in warm sleeping amber)
            var edges = ColonyAtlasGraph.Edges;
            for (int i = 0; i < edges.Count; i++)
            {
                var (a, b) = edges[i];
                Vector2 pa = WorldToLocal(a.Pos);
                Vector2 pb = WorldToLocal(b.Pos);
                if ((pa.x < -40f && pb.x < -40f) || (pa.x > canvasRect.width + 40f && pb.x > canvasRect.width + 40f) ||
                    (pa.y < -40f && pb.y < -40f) || (pa.y > canvasRect.height + 40f && pb.y > canvasRect.height + 40f))
                    continue;

                bool aUn = atlas.IsUnlocked(a.Id);
                bool bUn = atlas.IsUnlocked(b.Id);
                Color bc = b.CustomColor ?? a.CustomColor ?? AtlasLocalization.BranchColor(b.Branch != AtlasBranch.Origin ? b.Branch : a.Branch);

                bool onPreviewEdge = previewPathSet != null && (
                    (previewPathSet.Contains(a.Id) && previewPathSet.Contains(b.Id))
                    || (aUn && b.Id == previewPathList[0])
                    || (bUn && a.Id == previewPathList[0]));

                if (aUn && bUn)
                {
                    bool edgeDormant = atlas.IsNodeDormant(a.Id, out _) || atlas.IsNodeDormant(b.Id, out _);
                    if (edgeDormant)
                    {
                        Widgets.DrawLine(pa, pb, new Color(DormantAmber.r, DormantAmber.g, DormantAmber.b, 0.24f), Mathf.Max(4.0f, 6.2f * zoom));
                        Widgets.DrawLine(pa, pb, new Color(DormantAmber.r, DormantAmber.g, DormantAmber.b, 0.62f), Mathf.Max(1.6f, 2.5f * zoom));
                    }
                    else
                    {
                        Widgets.DrawLine(pa, pb, new Color(bc.r, bc.g, bc.b, 0.35f), Mathf.Max(5.5f, 8.5f * zoom));
                        Widgets.DrawLine(pa, pb, Color.Lerp(bc, GoldBright, 0.55f), Mathf.Max(2.2f, 3.4f * zoom));
                    }
                }
                else if (onPreviewEdge)
                {
                    Widgets.DrawLine(pa, pb, new Color(0.28f, 0.88f, 0.98f, 0.48f), Mathf.Max(5.0f, 7.5f * zoom));
                    Widgets.DrawLine(pa, pb, new Color(0.85f, 0.98f, 1f, 0.95f), Mathf.Max(2.0f, 3.0f * zoom));
                }
                else if (aUn || bUn)
                {
                    bool unlockedEndDormant = (aUn && atlas.IsNodeDormant(a.Id, out _)) || (bUn && atlas.IsNodeDormant(b.Id, out _));
                    Color halfCol = unlockedEndDormant
                        ? new Color(DormantAmber.r, DormantAmber.g, DormantAmber.b, 0.24f)
                        : new Color(bc.r, bc.g, bc.b, 0.52f);
                    Widgets.DrawLine(pa, pb, halfCol, Mathf.Max(1.6f, (unlockedEndDormant ? 1.8f : 2.5f) * zoom));
                }
                else
                {
                    Widgets.DrawLine(pa, pb, new Color(0.32f, 0.29f, 0.38f, 0.38f), Mathf.Max(1.0f, 1.5f * zoom));
                }
            }

            // 6. Ornate magical nodes
            string q = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);

            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                Vector2 p = WorldToLocal(node.Pos);
                float r = Mathf.Max(5f, node.Radius * zoom);
                if (p.x < -r - 24f || p.x > canvasRect.width + r + 24f || p.y < -r - 24f || p.y > canvasRect.height + r + 24f)
                    continue;

                int level = atlas.GetNodeLevel(node.Id);
                int maxLevel = node.MaxLevel;
                bool unlocked = level >= 1;
                bool dormant = unlocked && atlas.IsNodeDormant(node.Id, out _);
                bool maxed = unlocked && !dormant && level >= maxLevel;
                float rankProgress = unlocked && maxLevel > 1 ? (level - 1f) / (maxLevel - 1f) : 0f;
                bool available = !unlocked && atlas.IsAvailable(node.Id);
                bool searchMatch = q != null && MatchesSearch(node, q);

                Color bc = node.DisplayColor;

                // Aura glow
                if (searchMatch)
                {
                    float sr = r * (2.5f + 0.3f * pulse);
                    GUI.color = new Color(1f, 0.90f, 0.35f, 0.90f);
                    GUI.DrawTexture(new Rect(p.x - sr, p.y - sr, sr * 2f, sr * 2f), glowTex);
                }
                else if (dormant)
                {
                    float gr = r * (1.70f + 0.15f * pulse);
                    GUI.color = new Color(DormantAmber.r, DormantAmber.g, DormantAmber.b, 0.22f + 0.10f * pulse);
                    GUI.DrawTexture(new Rect(p.x - gr, p.y - gr, gr * 2f, gr * 2f), glowTex);
                }
                else if (node.Tier == AtlasNodeTier.Origin || (unlocked && (node.Tier >= AtlasNodeTier.Notable || maxed)))
                {
                    float gr = r * (2.3f + 0.25f * rankProgress + 0.15f * pulse);
                    Color gc = node.Tier == AtlasNodeTier.Origin ? GoldBright : Color.Lerp(bc, GoldBright, 0.35f * rankProgress);
                    GUI.color = new Color(gc.r, gc.g, gc.b, 0.42f + 0.18f * rankProgress);
                    GUI.DrawTexture(new Rect(p.x - gr, p.y - gr, gr * 2f, gr * 2f), glowTex);
                }
                else if (unlocked || available)
                {
                    float gr = r * (1.85f + 0.28f * rankProgress + 0.2f * pulse);
                    Color gc = unlocked ? Color.Lerp(bc, GoldBright, 0.25f * rankProgress) : bc;
                    GUI.color = new Color(gc.r, gc.g, gc.b, unlocked ? (0.32f + 0.18f * rankProgress) : (0.24f + 0.16f * pulse));
                    GUI.DrawTexture(new Rect(p.x - gr, p.y - gr, gr * 2f, gr * 2f), glowTex);
                }

                // Choose distinct ornate shape per tier
                Texture2D shapeTex = node.Tier == AtlasNodeTier.Origin ? originStarTex
                    : node.Tier == AtlasNodeTier.Keystone ? diamondStarTex
                    : node.Tier == AtlasNodeTier.Notable ? octagonTex
                    : gemTex;

                // Outer gilded/arcane socket ring
                bool onPreviewNode = previewPathSet != null && previewPathSet.Contains(node.Id);
                float rimR = r * (node.Tier >= AtlasNodeTier.Notable ? 1.24f : 1.16f);
                GUI.color = hoveredNode == node ? Color.white
                    : onPreviewNode ? new Color(0.45f, 0.94f, 1f, 0.96f)
                    : dormant ? DormantAmber
                    : maxed ? GoldBright
                    : unlocked ? Color.Lerp(bc, GoldBright, 0.45f + 0.45f * rankProgress)
                    : available ? Color.Lerp(bc, GoldText, 0.35f)
                    : new Color(0.42f, 0.36f, 0.30f, 0.72f);
                GUI.DrawTexture(new Rect(p.x - rimR, p.y - rimR, rimR * 2f, rimR * 2f), ringTex);

                // Node body fill
                Color fill;
                if (node.Tier == AtlasNodeTier.Origin)
                    fill = GoldBright;
                else if (dormant)
                    fill = new Color(bc.r * 0.32f + 0.14f, bc.g * 0.28f + 0.08f, bc.b * 0.24f + 0.04f, 0.96f);
                else if (unlocked)
                    fill = Color.Lerp(bc, new Color(1f, 0.95f, 0.80f),
                        (node.Tier == AtlasNodeTier.Keystone ? 0.26f : 0.14f) + 0.24f * rankProgress);
                else if (available)
                    fill = new Color(bc.r * 0.48f, bc.g * 0.48f, bc.b * 0.48f, 0.98f);
                else
                    fill = new Color(0.12f, 0.11f, 0.16f, 0.98f);

                GUI.color = fill;
                GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), shapeTex);

                // Extra arcane outer ring on Keystones, Origin, Standalone Satellite Cores, and Max-Level nodes
                if (node.Tier == AtlasNodeTier.Keystone || node.Tier == AtlasNodeTier.Origin || node.IsStandaloneEntry || (maxed && node.Tier != AtlasNodeTier.Origin))
                {
                    float outerR = r * (node.IsStandaloneEntry ? 1.56f : (node.Tier == AtlasNodeTier.Minor ? 1.42f : 1.48f));
                    GUI.color = maxed
                        ? new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.88f)
                        : unlocked
                            ? new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.68f)
                            : new Color(bc.r, bc.g, bc.b, node.IsStandaloneEntry ? 0.72f : 0.42f);
                    GUI.DrawTexture(new Rect(p.x - outerR, p.y - outerR, outerR * 2f, outerR * 2f), ringTex);
                }

                // Compact rank badge on multi-upgraded nodes (level >= 2) when zoomed in
                if (node.Tier != AtlasNodeTier.Origin && level > 1 && (zoom >= 0.44f || hoveredNode == node))
                {
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    string rankTxt = $"{level}/{maxLevel}";
                    float badgeW = Mathf.Max(24f, Text.CalcSize(rankTxt).x + 6f);
                    Rect rankRect = new Rect(Mathf.Round(p.x + r * 0.35f), Mathf.Round(p.y - r - 11f), badgeW, 15f);
                    Widgets.DrawBoxSolid(rankRect, new Color(0.06f, 0.06f, 0.09f, 0.92f));
                    GUI.color = maxed ? GoldBright : Color.Lerp(bc, GoldBright, 0.55f);
                    Widgets.DrawBox(rankRect, 1);
                    GUI.color = maxed ? GoldBright : new Color(0.96f, 0.93f, 0.84f);
                    Widgets.Label(rankRect, rankTxt);
                }

                // Labels on Keystones & zoomed Notables
                if ((node.Tier == AtlasNodeTier.Keystone && zoom >= 0.34f) ||
                    (node.Tier == AtlasNodeTier.Notable && zoom >= 0.65f))
                {
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.UpperCenter;
                    GUI.color = maxed ? GoldBright : unlocked ? Color.Lerp(bc, GoldBright, 0.65f) : new Color(0.82f, 0.78f, 0.70f, 0.86f);
                    Widgets.Label(new Rect(p.x - 80f, p.y + r + 5f, 160f, 22f), node.Label);
                }
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;

            // Node click interaction (permanent unlock, Seal unsealing, Shift+Click shortest path unlock, & multi-level upgrade; no refund)
            if (hoveredNode != null && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                dragging = false;
                bool godMode = DebugSettings.godMode;
                bool shiftHeld = Event.current.shift;

                if (shiftHeld && !atlas.IsUnlocked(hoveredNode.Id) && previewPathList != null && previewPathList.Count > 0
                    && atlas.CanAffordPath(previewNotesCost, previewCodexCost, godMode))
                {
                    GameComponent_ColonyAtlas.UnlockPathSynced(hoveredNode.Id, godMode);
                    SoundDefOf.Designate_PlanAdd.PlayOneShotOnCamera();
                    Event.current.Use();
                }
                else if (TryHandleDirectSealUnsealClick(hoveredNode, atlas, godMode))
                {
                    SoundDefOf.TechprintApplied?.PlayOneShotOnCamera();
                    Event.current.Use();
                }
                else
                {
                    int curLvl = atlas.GetNodeLevel(hoveredNode.Id);
                    int nextCost = hoveredNode.GetCostForNextLevel(curLvl);
                    int availCurr = atlas.CountAvailableCurrencyForStep(hoveredNode, curLvl);
                    bool canAdvance = hoveredNode.Tier != AtlasNodeTier.Origin
                        && !atlas.IsMaxLevel(hoveredNode.Id)
                        && (atlas.IsUnlocked(hoveredNode.Id)
                            ? (godMode || atlas.CanUpgrade(hoveredNode.Id))
                            : (godMode ? atlas.IsGraphAdjacentAvailable(hoveredNode.Id, allowDormantNeighbors: true) : atlas.IsAvailable(hoveredNode.Id)))
                        && (godMode || (nextCost > 0 && availCurr >= nextCost));
                    if (canAdvance)
                    {
                        GameComponent_ColonyAtlas.AdvanceNodeSynced(hoveredNode.Id, godMode);
                        if (curLvl + 1 >= hoveredNode.MaxLevel)
                            SoundDefOf.Tick_High.PlayOneShotOnCamera();
                        else
                            SoundDefOf.Designate_PlanAdd.PlayOneShotOnCamera();
                        Event.current.Use();
                    }
                    else if (hoveredNode.Tier != AtlasNodeTier.Origin && !atlas.IsMaxLevel(hoveredNode.Id))
                    {
                        SoundDefOf.ClickReject.PlayOneShotOnCamera();
                        Event.current.Use();
                    }
                }
            }

            if (hoveredNode != null)
                DrawHoverCard(canvasRect, localMouse, hoveredNode, atlas);

            // Floating Mod Clusters quick-jump bar (only when satellite clusters are registered)
            if (clusters.Count > 0)
            {
                Text.Font = GameFont.Tiny;
                float cxBar = 14f;
                float cyBar = canvasRect.height - 34f;
                float chBar = 24f;
                for (int i = 0; i < clusters.Count; i++)
                {
                    var cl = clusters[i];
                    string cLabel = cl.Label;
                    float cw = Mathf.Clamp(Text.CalcSize(cLabel).x + 16f, 68f, 155f);
                    if (cxBar + cw > canvasRect.width - 14f) break;
                    Rect cRect = new Rect(cxBar, cyBar, cw, chBar);
                    if (DrawGrimoireButton(cRect, cLabel, cl.Spec.AccentColor))
                    {
                        targetPanWorld = cl.CenterPos;
                        zoom = Mathf.Max(zoom, 0.56f);
                        smoothPanning = true;
                        SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    }
                    if (!string.IsNullOrEmpty(cl.Spec.SourceModName))
                        TooltipHandler.TipRegion(cRect, $"{cLabel} ({cl.Spec.SourceModName})");
                    cxBar += cw + 6f;
                }
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;

            GUI.EndGroup();
        }

        private void HandleCanvasInput(Rect canvasRect)
        {
            if (draggingWidthSlider)
            {
                dragging = false;
                return;
            }
            Event ev = Event.current;
            bool inCanvas = canvasRect.Contains(ev.mousePosition);

            if (ev.type == EventType.ScrollWheel && inCanvas)
            {
                Vector2 center = canvasRect.center;
                Vector2 mouseBefore = panWorld + (ev.mousePosition - center) / zoom;
                float factor = ev.delta.y > 0f ? 0.88f : 1.13f;
                zoom = Mathf.Clamp(zoom * factor, 0.18f, 1.45f);
                panWorld = mouseBefore - (ev.mousePosition - center) / zoom;
                smoothPanning = false;
                ev.Use();
            }
            else if (ev.type == EventType.MouseDown && inCanvas && (ev.button == 0 || ev.button == 2))
            {
                dragging = true;
                lastMousePos = ev.mousePosition;
                smoothPanning = false;
            }
            else if (ev.type == EventType.MouseDrag && dragging)
            {
                Vector2 delta = ev.mousePosition - lastMousePos;
                if (delta.sqrMagnitude > 0.5f)
                {
                    panWorld -= delta / zoom;
                    panWorld.x = Mathf.Clamp(panWorld.x, -2350f, 2350f);
                    panWorld.y = Mathf.Clamp(panWorld.y, -2350f, 2350f);
                    lastMousePos = ev.mousePosition;
                    ev.Use();
                }
            }
            else if (ev.type == EventType.MouseUp)
            {
                dragging = false;
            }
        }

        private static bool MatchesSearch(AtlasNode node, string query)
        {
            if (node.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (AtlasLocalization.BranchLabel(node.Branch).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                if (cl != null && (cl.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (!string.IsNullOrEmpty(cl.Spec.SourceModName) && cl.Spec.SourceModName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)))
                    return true;
            }
            foreach (string line in node.FormatAllModifierLines())
                if (line.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static bool TryHandleDirectSealUnsealClick(AtlasNode node, GameComponent_ColonyAtlas atlas, bool godMode)
        {
            if (node == null || atlas == null || !atlas.IsHeartSystemEnforced || node.Tier == AtlasNodeTier.Origin)
                return false;

            // 1. Unseal Standalone cluster if locked or dormant due to missing cluster seal
            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                bool isStandalone = cl?.Spec != null && cl.Spec.AccessMode == TorannMagic.Core.Atlas.AtlasClusterAccessMode.Standalone;
                if (isStandalone && !atlas.IsStandaloneClusterUnsealed(node.ClusterId)
                    && (atlas.IsUnlocked(node.Id) || atlas.IsGraphAdjacentAvailable(node.Id))
                    && atlas.CanAffordOneSeal(godMode))
                {
                    return atlas.TryUnsealStandaloneCluster(node.ClusterId, godMode);
                }
            }

            // 2. Unseal Branch Tier 2 ring if adjacent (or dormant from old save) and player has a Seal
            if (node.RingTier >= 2 && !atlas.IsBranchTier2Unsealed(node.Branch)
                && (atlas.IsUnlocked(node.Id) || atlas.IsGraphAdjacentAvailable(node.Id))
                && atlas.CanAffordOneSeal(godMode))
            {
                return atlas.TryUnsealBranchTier2(node.Branch, godMode);
            }

            // 3. Raise global Mastery Level Cap when clicking an unlocked node currently capped by Mastery Seal
            if (!godMode && atlas.IsUnlocked(node.Id) && !atlas.IsNodeDormant(node.Id, out _)
                && atlas.IsCappedByMasterySeal(node.Id) && atlas.CanAffordOneSeal(false))
            {
                return atlas.TryRaiseMasteryLevelCap(false);
            }

            return false;
        }

        private void DrawHoverCard(Rect canvasRect, Vector2 localMouse, AtlasNode node, GameComponent_ColonyAtlas atlas)
        {
            int level = atlas.GetNodeLevel(node.Id);
            int effLevel = atlas.GetEffectiveNodeLevel(node.Id);
            int maxLevel = node.MaxLevel;
            bool unlocked = level >= 1;
            string dormantReason = null;
            bool dormant = unlocked && atlas.IsNodeDormant(node.Id, out dormantReason);
            bool maxed = unlocked && !dormant && level >= maxLevel;
            bool canUpgrade = unlocked && !maxed && !dormant && atlas.CanUpgrade(node.Id);
            bool cappedBySeal = unlocked && !maxed && !dormant && atlas.IsCappedByMasterySeal(node.Id);
            bool available = !unlocked && atlas.IsAvailable(node.Id);
            bool graphAdj = !unlocked && atlas.IsGraphAdjacentAvailable(node.Id);

            List<string> modLines;
            if (node.Tier == AtlasNodeTier.Origin)
            {
                modLines = new List<string>();
            }
            else if (canUpgrade)
            {
                modLines = new List<string>(node.FormatModifierTransitionLines(level, level + 1));
            }
            else if (unlocked)
            {
                int displayLvl = dormant ? level : Math.Max(1, effLevel);
                modLines = new List<string>(node.FormatAllModifierLines(AtlasNode.BonusMultiplierForLevel(displayLvl)));
            }
            else
            {
                modLines = new List<string>(node.FormatAllModifierLines(1f));
            }

            string subBranchLine = !string.IsNullOrEmpty(node.SubBranchId)
                ? $"{Tr("TM_Atlas_SubBranchTag", "Sub-Branch")}: {AtlasLocalization.SubBranchLabel(node.SubBranchId)}"
                : null;

            bool showMaxScalingHint = node.Tier != AtlasNodeTier.Origin && !maxed;
            float cardW = 342f;
            float lineH = 20f;
            float extraHintH = (showMaxScalingHint ? 19f : 0f) + (!string.IsNullOrEmpty(subBranchLine) ? 18f : 0f);
            float cardH = 82f + Math.Max(1, modLines.Count) * lineH + extraHintH + 30f;
            float cx = localMouse.x + 18f;
            float cy = localMouse.y + 18f;
            if (cx + cardW > canvasRect.width - 8f) cx = localMouse.x - cardW - 14f;
            if (cy + cardH > canvasRect.height - 8f) cy = canvasRect.height - cardH - 8f;
            cx = Mathf.Max(8f, cx);
            cy = Mathf.Max(8f, cy);

            Rect r = new Rect(cx, cy, cardW, cardH);
            Color bc = node.DisplayColor;

            Widgets.DrawBoxSolid(r, PanelObsidian);
            Color topAccent = dormant ? DormantAmber : (maxed ? GoldBright : Color.Lerp(bc, GoldBright, 0.35f));
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 3f), topAccent);
            GUI.color = dormant ? DormantAmber : (maxed ? GoldBright : new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.78f));
            Widgets.DrawBox(r, 1);
            GUI.color = Color.white;
            DrawCornerBrackets(r, dormant ? DormantAmber : (maxed ? GoldBright : Color.Lerp(bc, ArcaneBracket, 0.45f)), 9f, 1.5f);

            float y = r.y + 10f;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = dormant ? DormantAmber : GoldBright;
            Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 24f), node.Label);
            y += 22f;

            Text.Font = GameFont.Tiny;
            GUI.color = dormant ? DormantAmber : (maxed ? GoldBright : bc);
            string tierName = Tr("TM_Atlas_Tier_" + node.Tier, node.Tier.ToString());
            string subtitle = AtlasLocalization.BranchLabel(node.Branch);
            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                if (cl != null) subtitle = cl.Label;
            }
            string ringPrefix = node.RingTier >= 1 && string.IsNullOrEmpty(node.ClusterId)
                ? $" · {string.Format(Tr("TM_Atlas_RingShort", "Ring {0}"), ToRomanRing(node.RingTier))}"
                : "";
            string rankSuffix = node.Tier == AtlasNodeTier.Origin
                ? ""
                : (unlocked && !dormant && effLevel < level
                    ? $" · {Tr("TM_Atlas_LevelShort", "Lv.")} {effLevel}/{level} ({maxLevel})"
                    : $" · {Tr("TM_Atlas_LevelShort", "Lv.")} {level}/{maxLevel}");
            Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 18f), $"{subtitle}{ringPrefix} · {tierName}{rankSuffix}");
            GUI.color = Color.white;
            y += 20f;

            if (!string.IsNullOrEmpty(subBranchLine))
            {
                GUI.color = new Color(0.58f, 0.84f, 0.98f, 0.92f);
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 18f), subBranchLine);
                GUI.color = Color.white;
                y += 18f;
            }

            if (node.Tier == AtlasNodeTier.Origin)
            {
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f),
                    Tr("TM_Atlas_OriginDesc", "Starting center of the Colony Atlas."));
                y += lineH;
            }
            else
            {
                for (int i = 0; i < modLines.Count; i++)
                {
                    GUI.color = dormant ? new Color(0.75f, 0.65f, 0.52f)
                        : (maxed ? GoldBright : (canUpgrade ? new Color(0.86f, 0.98f, 0.78f) : new Color(0.80f, 0.96f, 0.82f)));
                    Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, lineH), modLines[i]);
                    y += lineH;
                }
                if (showMaxScalingHint)
                {
                    float maxMult = AtlasNode.BonusMultiplierForLevel(maxLevel);
                    GUI.color = new Color(0.76f, 0.72f, 0.62f, 0.88f);
                    string hint = "TM_Atlas_MaxScalingHint".CanTranslate()
                        ? "TM_Atlas_MaxScalingHint".Translate(maxLevel, $"{maxMult:0.##}").Resolve()
                        : $"Max Lv. {maxLevel}: ×{maxMult:0.##} bonus (+50% base per extra level)";
                    Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 19f), hint);
                    y += 19f;
                }
                GUI.color = Color.white;
            }

            y += 6f;
            int nextCost = node.GetCostForNextLevel(level);
            bool usesCodex = atlas.UsesAetherCodexForStep(node, level);
            int availCurrency = atlas.CountAvailableCurrencyForStep(node, level);
            string currName = usesCodex
                ? Tr("TM_Atlas_CodicesShort", "Aether Codices")
                : Tr("TM_Atlas_NotesAvail", "Notes");
            string needCurrMsg = usesCodex
                ? Tr("TM_Atlas_NeedCodices", "Not enough Aether Codices")
                : Tr("TM_Atlas_NeedNotes", "Not enough Notes");

            if (node.Tier == AtlasNodeTier.Origin)
            {
                GUI.color = GoldBright;
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), Tr("TM_Atlas_Status_Unlocked", "Unlocked"));
            }
            else if (dormant)
            {
                bool canClickUnseal = ((node.RingTier >= 2 && !atlas.IsBranchTier2Unsealed(node.Branch))
                    || (!string.IsNullOrEmpty(node.ClusterId) && !atlas.IsStandaloneClusterUnsealed(node.ClusterId)))
                    && atlas.CanAffordOneSeal(DebugSettings.godMode);
                GUI.color = canClickUnseal ? GoldBright : DormantAmber;
                string dormTxt = canClickUnseal
                    ? Tr("TM_Atlas_ClickUnsealRing", "Click to unseal with 1 Seal of Knowledge")
                    : (dormantReason ?? Tr("TM_Atlas_Status_Dormant", "Dormant"));
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 22f), dormTxt);
            }
            else if (maxed)
            {
                GUI.color = GoldBright;
                string maxTxt = "TM_Atlas_Status_Maxed".CanTranslate()
                    ? "TM_Atlas_Status_Maxed".Translate(level, maxLevel).Resolve()
                    : $"Max Level ({level}/{maxLevel})";
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), maxTxt);
            }
            else if (cappedBySeal)
            {
                bool hasSeal = atlas.CanAffordOneSeal(DebugSettings.godMode);
                GUI.color = hasSeal ? GoldBright : DormantAmber;
                string capMsg = hasSeal
                    ? Tr("TM_Atlas_ClickUnsealMastery", "Click to spend 1 Seal & raise Mastery Cap")
                    : Tr("TM_Atlas_NeedMasterySeal", "Raise Mastery Cap with 1 Seal of Knowledge");
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), capMsg);
            }
            else if (canUpgrade)
            {
                bool canAfford = DebugSettings.godMode || availCurrency >= nextCost;
                GUI.color = canAfford ? GoldBright : new Color(0.95f, 0.45f, 0.45f);
                string actionTxt = canAfford
                    ? Tr("TM_Atlas_ClickUpgrade", "Click to upgrade")
                    : needCurrMsg;
                string upgTxt = $"{Tr("TM_Atlas_LevelShort", "Lv.")} {level + 1}/{maxLevel} · {nextCost} {currName} ({actionTxt})";
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), upgTxt);
            }
            else if (available)
            {
                bool canAfford = DebugSettings.godMode || availCurrency >= nextCost;
                GUI.color = canAfford ? GoldBright : new Color(0.95f, 0.45f, 0.45f);
                string costTxt = $"{Tr("TM_Atlas_Cost", "Cost")}: {nextCost} {currName} ({(canAfford ? Tr("TM_Atlas_ClickUnlock", "Click to unlock") : needCurrMsg)})";
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), costTxt);
            }
            else if (graphAdj && !atlas.CheckInfrastructureGateForUnlock(node, out string gateReason))
            {
                bool canClickUnseal = ((node.RingTier >= 2 && !atlas.IsBranchTier2Unsealed(node.Branch))
                    || (!string.IsNullOrEmpty(node.ClusterId) && !atlas.IsStandaloneClusterUnsealed(node.ClusterId)))
                    && atlas.CanAffordOneSeal(DebugSettings.godMode);
                GUI.color = canClickUnseal ? GoldBright : DormantAmber;
                string gateTxt = canClickUnseal
                    ? Tr("TM_Atlas_ClickUnsealRing", "Click to unseal with 1 Seal of Knowledge")
                    : gateReason;
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 22f), gateTxt);
            }
            else
            {
                var (path, pNotes, pCodex) = atlas.FindShortestLockedPathDetailed(node.Id);
                if (path.Count >= 2)
                {
                    bool canAffordPath = atlas.CanAffordPath(pNotes, pCodex, DebugSettings.godMode);
                    GUI.color = canAffordPath ? new Color(0.50f, 0.94f, 1f) : new Color(0.95f, 0.55f, 0.48f);
                    string pathAction = canAffordPath
                        ? Tr("TM_Atlas_ShiftClickPath", "Shift+Click to unlock path")
                        : (pCodex > 0 && atlas.CountAvailableCodices() < pCodex ? Tr("TM_Atlas_NeedCodices", "Not enough Aether Codices") : Tr("TM_Atlas_NeedNotes", "Not enough Notes"));
                    string costSummary = pNotes > 0 && pCodex > 0
                        ? $"{pNotes} {Tr("TM_Atlas_NotesAvail", "Notes")} + {pCodex} {Tr("TM_Atlas_CodicesShort", "Codices")}"
                        : (pCodex > 0 ? $"{pCodex} {Tr("TM_Atlas_CodicesShort", "Aether Codices")}" : $"{pNotes} {Tr("TM_Atlas_NotesAvail", "Notes")}");
                    Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f),
                        $"{Tr("TM_Atlas_PathPrefix", "Path")} ({path.Count}): {costSummary} ({pathAction})");
                }
                else
                {
                    GUI.color = new Color(0.66f, 0.64f, 0.60f);
                    string lockMsg = Tr("TM_Atlas_NeedAdjacent", "Requires adjacent node");
                    if (atlas.IsHeartSystemEnforced && !atlas.CheckInfrastructureGateForUnlock(node, out string gReason) && !string.IsNullOrEmpty(gReason))
                    {
                        lockMsg = gReason;
                    }
                    else if (node.IsStandaloneEntry)
                    {
                        var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                        if (cl?.Spec != null && !cl.Spec.IsAccessAllowed())
                        {
                            lockMsg = !string.IsNullOrEmpty(cl.Spec.LockedReasonKey) && cl.Spec.LockedReasonKey.CanTranslate()
                                ? cl.Spec.LockedReasonKey.Translate().Resolve()
                                : (!string.IsNullOrEmpty(cl.Spec.LockedReasonFallback) ? cl.Spec.LockedReasonFallback : lockMsg);
                        }
                    }
                    Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f),
                        $"{nextCost} {currName} · {lockMsg}");
                }
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        private void DrawSummaryPanel(Rect panel, GameComponent_ColonyAtlas atlas)
        {
            Widgets.DrawBoxSolid(panel, PanelObsidian);
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.55f);
            Widgets.DrawBox(panel, 1);
            GUI.color = Color.white;
            DrawCornerBrackets(panel, ArcaneBracket, 12f, 1.8f);

            Rect inner = panel.ContractedBy(12f);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = GoldText;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), Tr("TM_Atlas_ActiveBonuses", "Active Colony Bonuses"));
            GUI.color = Color.white;

            // Thin gilded divider
            Widgets.DrawBoxSolid(new Rect(inner.x, inner.y + 24f, inner.width, 1f), new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.5f));

            float listY = inner.y + 32f;
            Rect listOuter = new Rect(inner.x, listY, inner.width, inner.height - 32f);

            var activeLines = new List<string>();
            for (int i = 0; i < (int)AtlasStatType.Count; i++)
            {
                var st = (AtlasStatType)i;
                float val = atlas.GetBonus(st);
                if (val > 0.0001f)
                    activeLines.Add(new AtlasModifier(st, val).FormatLine());
            }
            foreach (var (meta, total) in atlas.GetActiveExternalStatBonuses())
            {
                var combined = new TorannMagic.Core.Atlas.AtlasExternalStatMod(
                    meta.StatDefName, total, meta.Mode, meta.Target, meta.LabelKey, meta.FallbackLabel, meta.IsFlat);
                activeLines.Add(AtlasLocalization.FormatExternalStatLine(combined));
            }
            foreach (var (meta, total) in atlas.GetActiveCustomBonuses())
            {
                var combined = new TorannMagic.Core.Atlas.AtlasCustomEffectMod(
                    meta.EffectId, total, meta.LabelKey, meta.FallbackLabel, meta.IsFlat);
                activeLines.Add(AtlasLocalization.FormatCustomEffectLine(combined));
            }

            if (activeLines.Count == 0)
            {
                Text.Font = GameFont.Tiny;
                GUI.color = new Color(0.72f, 0.68f, 0.60f);
                Widgets.Label(listOuter, Tr("TM_Atlas_NoBonusesYet", "Unlock nodes connected to the Colony Heart using Notes of Development crafted at a Scribing Table or earned from quests."));
                GUI.color = Color.white;
            }
            else
            {
                float rowH = 22f;
                Rect view = new Rect(0f, 0f, listOuter.width - 16f, activeLines.Count * rowH + 4f);
                Widgets.BeginScrollView(listOuter, ref summaryScroll, view);
                Text.Font = GameFont.Tiny;
                for (int i = 0; i < activeLines.Count; i++)
                {
                    Rect row = new Rect(2f, i * rowH, view.width - 4f, rowH);
                    if (i % 2 == 1) Widgets.DrawBoxSolid(row, new Color(0.84f, 0.68f, 0.36f, 0.045f));
                    GUI.color = new Color(0.86f, 0.94f, 0.84f);
                    Widgets.Label(row, activeLines[i]);
                }
                GUI.color = Color.white;
                Widgets.EndScrollView();
            }
            Text.Font = GameFont.Small;
        }

        private static string ToRomanRing(int ringTier)
        {
            switch (ringTier)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                default: return ringTier.ToString();
            }
        }

        private static readonly string[] OrderedBranchPrefixes = { "war", "crf", "arc", "vit", "nat", "med" };

        private void DrawTierBoundariesAndBadges(Rect canvasRect, Vector2 originLocal, GameComponent_ColonyAtlas atlas)
        {
            // Exact inter-tier radial midpoints (zero nodes crossed!):
            //   Ring I  : 145..325   | Boundary I->II  : 365
            //   Ring II : 405..690   | Boundary II->III: 718 (Sub-Core double barrier!)
            //   Ring III: 745..935   | Boundary III->IV: 962
            //   Ring IV : 990..1295  | Outer frame     : 1335
            Color ring12Col = new Color(0.95f, 0.78f, 0.36f, 0.42f);
            Color ring12Echo = new Color(0.95f, 0.78f, 0.36f, 0.16f);
            Color subCoreCyan = new Color(0.34f, 0.84f, 1.00f, 0.50f);
            Color subCoreGold = new Color(0.96f, 0.82f, 0.42f, 0.38f);
            Color ring34Violet = new Color(0.78f, 0.56f, 0.98f, 0.40f);
            Color outerFrameCol = new Color(GoldText.r, GoldText.g, GoldText.b, 0.22f);

            // 1. Boundary I -> II (Branch Seal threshold at r = 365)
            DrawCrispCircle(canvasRect, originLocal, 365f * zoom, ring12Col, Mathf.Clamp(1.8f * Mathf.Sqrt(zoom), 1.2f, 2.2f), 112);
            DrawDashedCircle(canvasRect, originLocal, 372f * zoom, ring12Echo, 1.1f, 56);

            // 2. Boundary II -> III (Sub-Core double arcane barrier at r = 718)
            DrawCrispCircle(canvasRect, originLocal, 713f * zoom, subCoreCyan, Mathf.Clamp(2.3f * Mathf.Sqrt(zoom), 1.5f, 2.8f), 144);
            DrawDashedCircle(canvasRect, originLocal, 723f * zoom, subCoreGold, Mathf.Clamp(1.5f * Mathf.Sqrt(zoom), 1.1f, 2.0f), 72);

            // 3. Boundary III -> IV (Outer Crown / Keystones threshold at r = 962) & Outer Rim (1335)
            DrawDashedCircle(canvasRect, originLocal, 962f * zoom, ring34Violet, Mathf.Clamp(1.7f * Mathf.Sqrt(zoom), 1.2f, 2.1f), 96);
            DrawCrispCircle(canvasRect, originLocal, 1335f * zoom, outerFrameCol, 1.2f, 144);

            // 4. Gate medallions along Boundary I->II (6 Branch Seal gates) & Boundary II->III (18 Sub-Core gates)
            atlas.FindBestOperationalHeart(out int opSubCores);
            float pipScale = Mathf.Clamp(zoom, 0.32f, 1.05f);

            for (int i = 0; i < 6; i++)
            {
                var br = (AtlasBranch)i;
                float baseAng = i * 60f;
                string prefix = OrderedBranchPrefixes[i];

                // 4a. Branch Tier 2 Seal gate pip at (r = 365, baseAng)
                float rad0 = baseAng * Mathf.Deg2Rad;
                Vector2 sealGatePos = originLocal + new Vector2(Mathf.Cos(rad0), Mathf.Sin(rad0)) * (365f * zoom);
                if (sealGatePos.x >= -16f && sealGatePos.x <= canvasRect.width + 16f
                    && sealGatePos.y >= -16f && sealGatePos.y <= canvasRect.height + 16f)
                {
                    bool unsealed = atlas.IsBranchTier2Unsealed(br);
                    float gr = 6.2f * pipScale;
                    if (unsealed)
                    {
                        GUI.color = new Color(0.45f, 0.96f, 0.72f, 0.28f);
                        GUI.DrawTexture(new Rect(sealGatePos.x - gr * 1.9f, sealGatePos.y - gr * 1.9f, gr * 3.8f, gr * 3.8f), glowTex);
                    }
                    GUI.color = unsealed ? new Color(0.14f, 0.30f, 0.24f, 0.96f) : new Color(0.18f, 0.14f, 0.10f, 0.96f);
                    GUI.DrawTexture(new Rect(sealGatePos.x - gr, sealGatePos.y - gr, gr * 2f, gr * 2f), octagonTex);
                    GUI.color = unsealed ? new Color(0.52f, 0.98f, 0.76f, 0.92f) : new Color(0.88f, 0.66f, 0.28f, 0.75f);
                    GUI.DrawTexture(new Rect(sealGatePos.x - gr * 1.15f, sealGatePos.y - gr * 1.15f, gr * 2.3f, gr * 2.3f), ringTex);
                }

                // 4b. 3 Sub-Core sub-branch gate diamonds at r = 718 (left = -18.5°, center = 0°, right = +18.5°)
                (float da, string subSuffix)[] subGates =
                {
                    (-18.5f, "_left"),
                    (0f, "_center"),
                    (+18.5f, "_right")
                };
                for (int s = 0; s < 3; s++)
                {
                    float sRad = (baseAng + subGates[s].da) * Mathf.Deg2Rad;
                    Vector2 subPos = originLocal + new Vector2(Mathf.Cos(sRad), Mathf.Sin(sRad)) * (718f * zoom);
                    if (subPos.x < -16f || subPos.x > canvasRect.width + 16f
                        || subPos.y < -16f || subPos.y > canvasRect.height + 16f)
                        continue;

                    string subId = prefix + subGates[s].subSuffix;
                    bool bound = atlas.IsSubBranchBound(subId);
                    bool powered = bound && atlas.IsSubBranchPowered(subId, opSubCores);
                    float dr = 6.0f * pipScale;

                    if (powered)
                    {
                        GUI.color = new Color(0.36f, 0.88f, 1.0f, 0.34f);
                        GUI.DrawTexture(new Rect(subPos.x - dr * 2.0f, subPos.y - dr * 2.0f, dr * 4.0f, dr * 4.0f), glowTex);
                    }
                    GUI.color = powered ? new Color(0.16f, 0.36f, 0.48f, 0.98f)
                        : bound ? new Color(0.32f, 0.20f, 0.08f, 0.96f)
                        : new Color(0.12f, 0.15f, 0.22f, 0.94f);
                    GUI.DrawTexture(new Rect(subPos.x - dr, subPos.y - dr, dr * 2f, dr * 2f), diamondStarTex);
                    GUI.color = powered ? new Color(0.62f, 0.95f, 1.0f, 0.96f)
                        : bound ? DormantAmber
                        : new Color(0.38f, 0.72f, 0.90f, 0.62f);
                    GUI.DrawTexture(new Rect(subPos.x - dr * 1.18f, subPos.y - dr * 1.18f, dr * 2.36f, dr * 2.36f), ringTex);
                }
            }

            // 5. Corridor Tier Pill Badges in the empty vertical gaps (270° top & 90° bottom — 30° clear of every branch)
            if (zoom >= 0.24f)
            {
                string b1 = Tr("TM_Atlas_RingBadge_1", "Ring I · Notes");
                string b2 = Tr("TM_Atlas_RingBadge_2", "Ring II · Branch Seal");
                string b3 = Tr("TM_Atlas_RingBadge_3", "Ring III · Sub-Core");
                string b4 = Tr("TM_Atlas_RingBadge_4", "Ring IV · Keystones");

                Color c1 = new Color(0.86f, 0.84f, 0.92f, 0.92f);
                Color c2 = new Color(0.98f, 0.82f, 0.42f, 0.95f);
                Color c3 = new Color(0.46f, 0.90f, 1.00f, 0.98f);
                Color c4 = new Color(0.86f, 0.68f, 1.00f, 0.95f);

                float[] corridorDirs = { -1f, +1f }; // -1 = 270° (up), +1 = 90° (down)
                for (int d = 0; d < corridorDirs.Length; d++)
                {
                    float sign = corridorDirs[d];
                    if (zoom >= 0.34f)
                        DrawCorridorTierBadge(canvasRect, originLocal + new Vector2(0f, sign * 220f * zoom), b1, c1);
                    DrawCorridorTierBadge(canvasRect, originLocal + new Vector2(0f, sign * 365f * zoom), b2, c2);
                    DrawCorridorTierBadge(canvasRect, originLocal + new Vector2(0f, sign * 718f * zoom), b3, c3);
                    DrawCorridorTierBadge(canvasRect, originLocal + new Vector2(0f, sign * 962f * zoom), b4, c4);
                }
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static void DrawCorridorTierBadge(Rect canvasRect, Vector2 center, string text, Color accent)
        {
            if (center.x < -90f || center.x > canvasRect.width + 90f || center.y < -18f || center.y > canvasRect.height + 18f)
                return;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            float w = Mathf.Ceil(Text.CalcSize(text).x) + 16f;
            float h = 18f;
            Rect pill = new Rect(Mathf.Round(center.x - w * 0.5f), Mathf.Round(center.y - h * 0.5f), w, h);

            Widgets.DrawBoxSolid(pill, new Color(0.06f, 0.07f, 0.10f, 0.92f));
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.62f);
            Widgets.DrawBox(pill, 1);
            GUI.color = accent;
            Widgets.Label(pill, text);
        }

        private static void DrawCrispCircle(Rect canvasRect, Vector2 center, float radiusPx, Color color, float width, int segments)
        {
            if (radiusPx < 4f) return;
            // Quick bounding-box reject if the entire circle is outside or canvas is tiny
            if (center.x + radiusPx < -8f || center.x - radiusPx > canvasRect.width + 8f
                || center.y + radiusPx < -8f || center.y - radiusPx > canvasRect.height + 8f)
                return;

            float step = (Mathf.PI * 2f) / segments;
            Vector2 prev = new Vector2(center.x + radiusPx, center.y);
            for (int i = 1; i <= segments; i++)
            {
                float ang = i * step;
                Vector2 next = new Vector2(center.x + Mathf.Cos(ang) * radiusPx, center.y + Mathf.Sin(ang) * radiusPx);
                if (!((prev.x < -12f && next.x < -12f) || (prev.x > canvasRect.width + 12f && next.x > canvasRect.width + 12f)
                    || (prev.y < -12f && next.y < -12f) || (prev.y > canvasRect.height + 12f && next.y > canvasRect.height + 12f)))
                {
                    Widgets.DrawLine(prev, next, color, width);
                }
                prev = next;
            }
        }

        private static void DrawDashedCircle(Rect canvasRect, Vector2 center, float radiusPx, Color color, float width, int dashPairs)
        {
            if (radiusPx < 4f) return;
            if (center.x + radiusPx < -8f || center.x - radiusPx > canvasRect.width + 8f
                || center.y + radiusPx < -8f || center.y - radiusPx > canvasRect.height + 8f)
                return;

            float pairStep = (Mathf.PI * 2f) / dashPairs;
            float dashArc = pairStep * 0.58f;
            for (int i = 0; i < dashPairs; i++)
            {
                float a0 = i * pairStep;
                float a1 = a0 + dashArc;
                Vector2 p0 = new Vector2(center.x + Mathf.Cos(a0) * radiusPx, center.y + Mathf.Sin(a0) * radiusPx);
                Vector2 p1 = new Vector2(center.x + Mathf.Cos(a1) * radiusPx, center.y + Mathf.Sin(a1) * radiusPx);
                if ((p0.x < -12f && p1.x < -12f) || (p0.x > canvasRect.width + 12f && p1.x > canvasRect.width + 12f)
                    || (p0.y < -12f && p1.y < -12f) || (p0.y > canvasRect.height + 12f && p1.y > canvasRect.height + 12f))
                    continue;
                Widgets.DrawLine(p0, p1, color, width);
            }
        }
    }
}
