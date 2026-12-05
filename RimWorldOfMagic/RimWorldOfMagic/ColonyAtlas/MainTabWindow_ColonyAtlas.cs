using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.ColonyAtlas
{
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

        public override Vector2 RequestedTabSize => new Vector2(UI.screenWidth - 36f, UI.screenHeight - 76f);
        protected override float Margin => 6f;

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

            float topBarH = 46f;
            float summaryW = showSummary ? 280f : 0f;

            Rect topBar = new Rect(inRect.x, inRect.y, inRect.width, topBarH);
            Rect canvasRect = new Rect(inRect.x, topBar.yMax + 6f, inRect.width - summaryW - (showSummary ? 8f : 0f), inRect.height - topBarH - 6f);
            Rect summaryRect = new Rect(canvasRect.xMax + 8f, canvasRect.y, summaryW, canvasRect.height);

            DrawTopBar(topBar, atlas);
            DrawCanvas(canvasRect, atlas);
            if (showSummary)
                DrawSummaryPanel(summaryRect, atlas);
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
            string titleText = $"{Tr("TM_Atlas_Title", "Colony Atlas")}";
            string countText = $"({atlas.UnlockedCount}/{atlas.TotalUnlockableNodes})";
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = GoldText;
            float titleW = Text.CalcSize(titleText).x + 6f;
            Widgets.Label(new Rect(x, y - 2f, titleW, h + 4f), titleText);
            x += titleW + 2f;

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.75f, 0.72f, 0.66f);
            float cntW = Text.CalcSize(countText).x + 8f;
            Widgets.Label(new Rect(x, y, cntW, h), countText);
            GUI.color = Color.white;
            x += cntW + 6f;

            // Notes of Development badge with item icon
            string notesLabel = $"{notes}";
            Text.Font = GameFont.Small;
            float badgeW = Math.Max(78f, Text.CalcSize(notesLabel).x + 42f);
            Rect notesRect = new Rect(x, y, badgeW, h);
            Widgets.DrawBoxSolid(notesRect, new Color(0.16f, 0.11f, 0.24f, 0.96f));
            GUI.color = new Color(0.74f, 0.56f, 0.98f, 0.85f);
            Widgets.DrawBox(notesRect, 1);
            GUI.color = Color.white;
            if (notesIconTex != null)
                GUI.DrawTexture(new Rect(notesRect.x + 5f, notesRect.y + 2f, h - 4f, h - 4f), notesIconTex);
            GUI.color = GoldBright;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(notesRect.x + h, notesRect.y, notesRect.width - h - 4f, h), notesLabel);
            GUI.color = Color.white;
            TooltipHandler.TipRegion(notesRect, $"{Tr("TM_Atlas_NotesAvail", "Notes")}: {notes}");
            x += badgeW + 10f;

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
                float bw = Mathf.Clamp(Text.CalcSize(bName).x + 18f, 64f, 120f);
                Rect bRect = new Rect(x, y + 2f, bw, h - 4f);
                if (DrawGrimoireButton(bRect, bName, AtlasLocalization.BranchColor(br)))
                {
                    targetPanWorld = ColonyAtlasGraph.BranchFocus(br);
                    zoom = Mathf.Max(zoom, 0.56f);
                    smoothPanning = true;
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                }
                x += bw + 5f;
            }

            // Right-aligned Grimoire bronze controls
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

            float searchW = Mathf.Clamp(rx - x - 14f, 88f, 175f);
            if (searchW >= 88f)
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

            // 3. Delicate gilded constellation rings (radii 325, 690, 935, 1295)
            float[] ringRadii = { 325f, 690f, 935f, 1295f };
            for (int i = 0; i < ringRadii.Length; i++)
            {
                float rr = ringRadii[i] * zoom;
                GUI.color = new Color(GoldText.r, GoldText.g, GoldText.b, i == 3 ? 0.16f : 0.10f);
                GUI.DrawTexture(new Rect(originLocal.x - rr, originLocal.y - rr, rr * 2f, rr * 2f), ringTex);
            }
            GUI.color = Color.white;

            // 4. Branch gilded titles around outer constellation
            if (zoom >= 0.20f)
            {
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.MiddleCenter;
                for (int i = 0; i < 6; i++)
                {
                    var br = (AtlasBranch)i;
                    float ang = i * 60f * Mathf.Deg2Rad;
                    Vector2 lp = WorldToLocal(new Vector2(Mathf.Cos(ang) * 1415f, Mathf.Sin(ang) * 1415f));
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

            // 5. Two-pass glowing ley-lines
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

                if (aUn && bUn)
                {
                    // Soft wide arcane glow + crisp golden ley-line core
                    Widgets.DrawLine(pa, pb, new Color(bc.r, bc.g, bc.b, 0.35f), Mathf.Max(5.5f, 8.5f * zoom));
                    Widgets.DrawLine(pa, pb, Color.Lerp(bc, GoldBright, 0.55f), Mathf.Max(2.2f, 3.4f * zoom));
                }
                else if (aUn || bUn)
                {
                    Widgets.DrawLine(pa, pb, new Color(bc.r, bc.g, bc.b, 0.52f), Mathf.Max(1.8f, 2.5f * zoom));
                }
                else
                {
                    Widgets.DrawLine(pa, pb, new Color(0.32f, 0.29f, 0.38f, 0.38f), Mathf.Max(1.0f, 1.5f * zoom));
                }
            }

            // 6. Ornate magical nodes
            Vector2 localMouse = Event.current.mousePosition;
            bool mouseInCanvas = localMouse.x >= 0f && localMouse.y >= 0f && localMouse.x <= canvasRect.width && localMouse.y <= canvasRect.height;
            hoveredNode = null;
            string q = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);

            var nodes = ColonyAtlasGraph.AllNodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                Vector2 p = WorldToLocal(node.Pos);
                float r = Mathf.Max(5f, node.Radius * zoom);
                if (p.x < -r - 24f || p.x > canvasRect.width + r + 24f || p.y < -r - 24f || p.y > canvasRect.height + r + 24f)
                    continue;

                bool unlocked = atlas.IsUnlocked(node.Id);
                bool available = !unlocked && atlas.IsAvailable(node.Id);
                bool searchMatch = q != null && MatchesSearch(node, q);

                if (mouseInCanvas && Vector2.Distance(localMouse, p) <= Mathf.Max(r + 3f, 9f))
                    hoveredNode = node;

                Color bc = node.DisplayColor;

                // Aura glow
                if (searchMatch)
                {
                    float sr = r * (2.5f + 0.3f * pulse);
                    GUI.color = new Color(1f, 0.90f, 0.35f, 0.90f);
                    GUI.DrawTexture(new Rect(p.x - sr, p.y - sr, sr * 2f, sr * 2f), glowTex);
                }
                else if (node.Tier == AtlasNodeTier.Origin || (unlocked && node.Tier >= AtlasNodeTier.Notable))
                {
                    float gr = r * (2.3f + 0.15f * pulse);
                    Color gc = node.Tier == AtlasNodeTier.Origin ? GoldBright : bc;
                    GUI.color = new Color(gc.r, gc.g, gc.b, 0.45f);
                    GUI.DrawTexture(new Rect(p.x - gr, p.y - gr, gr * 2f, gr * 2f), glowTex);
                }
                else if (unlocked || available)
                {
                    float gr = r * (1.85f + 0.2f * pulse);
                    GUI.color = new Color(bc.r, bc.g, bc.b, unlocked ? 0.32f : (0.24f + 0.16f * pulse));
                    GUI.DrawTexture(new Rect(p.x - gr, p.y - gr, gr * 2f, gr * 2f), glowTex);
                }

                // Choose distinct ornate shape per tier
                Texture2D shapeTex = node.Tier == AtlasNodeTier.Origin ? originStarTex
                    : node.Tier == AtlasNodeTier.Keystone ? diamondStarTex
                    : node.Tier == AtlasNodeTier.Notable ? octagonTex
                    : gemTex;

                // Outer gilded/arcane socket ring
                float rimR = r * (node.Tier >= AtlasNodeTier.Notable ? 1.24f : 1.16f);
                GUI.color = hoveredNode == node ? Color.white
                    : unlocked ? GoldBright
                    : available ? Color.Lerp(bc, GoldText, 0.35f)
                    : new Color(0.42f, 0.36f, 0.30f, 0.72f);
                GUI.DrawTexture(new Rect(p.x - rimR, p.y - rimR, rimR * 2f, rimR * 2f), ringTex);

                // Node body fill
                Color fill;
                if (node.Tier == AtlasNodeTier.Origin)
                    fill = GoldBright;
                else if (unlocked)
                    fill = Color.Lerp(bc, new Color(1f, 0.95f, 0.80f), node.Tier == AtlasNodeTier.Keystone ? 0.30f : 0.16f);
                else if (available)
                    fill = new Color(bc.r * 0.48f, bc.g * 0.48f, bc.b * 0.48f, 0.98f);
                else
                    fill = new Color(0.12f, 0.11f, 0.16f, 0.98f);

                GUI.color = fill;
                GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), shapeTex);

                // Extra arcane outer ring on Keystones, Origin, and Standalone Satellite Cores
                if (node.Tier == AtlasNodeTier.Keystone || node.Tier == AtlasNodeTier.Origin || node.IsStandaloneEntry)
                {
                    float outerR = r * (node.IsStandaloneEntry ? 1.56f : 1.48f);
                    GUI.color = unlocked
                        ? new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.78f)
                        : new Color(bc.r, bc.g, bc.b, node.IsStandaloneEntry ? 0.72f : 0.42f);
                    GUI.DrawTexture(new Rect(p.x - outerR, p.y - outerR, outerR * 2f, outerR * 2f), ringTex);
                }

                // Labels on Keystones & zoomed Notables
                if ((node.Tier == AtlasNodeTier.Keystone && zoom >= 0.34f) ||
                    (node.Tier == AtlasNodeTier.Notable && zoom >= 0.65f))
                {
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.UpperCenter;
                    GUI.color = unlocked ? GoldBright : new Color(0.82f, 0.78f, 0.70f, 0.86f);
                    Widgets.Label(new Rect(p.x - 80f, p.y + r + 5f, 160f, 22f), node.Label);
                }
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;

            // Node click interaction (permanent unlock)
            if (hoveredNode != null && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                bool godMode = DebugSettings.godMode;
                if (atlas.TryUnlock(hoveredNode.Id, godMode))
                {
                    SoundDefOf.Designate_PlanAdd.PlayOneShotOnCamera();
                    Event.current.Use();
                }
                else if (!atlas.IsUnlocked(hoveredNode.Id))
                {
                    SoundDefOf.ClickReject.PlayOneShotOnCamera();
                    Event.current.Use();
                }
            }

            if (hoveredNode != null)
                DrawHoverCard(canvasRect, localMouse, hoveredNode, atlas);

            // Floating Mod Clusters quick-jump bar (only when satellite clusters are registered)
            if (clusters.Count > 0)
            {
                Text.Font = GameFont.Tiny;
                float cxBar = 14f;
                float cyBar = canvasRect.height - 52f;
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

            // Bottom-left subtle parchment hint
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.76f, 0.70f, 0.58f, 0.75f);
            Text.Anchor = TextAnchor.LowerLeft;
            Widgets.Label(new Rect(14f, canvasRect.height - 22f, canvasRect.width - 28f, 18f),
                Tr("TM_Atlas_ControlsHint", "Drag: Pan  |  Scroll: Zoom  |  Left-Click: Unlock node"));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;

            GUI.EndGroup();
        }

        private void HandleCanvasInput(Rect canvasRect)
        {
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

        private void DrawHoverCard(Rect canvasRect, Vector2 localMouse, AtlasNode node, GameComponent_ColonyAtlas atlas)
        {
            var modLines = new List<string>(node.FormatAllModifierLines());
            float cardW = 290f;
            float lineH = 20f;
            float cardH = 82f + Math.Max(1, modLines.Count) * lineH + 26f;
            float cx = localMouse.x + 18f;
            float cy = localMouse.y + 18f;
            if (cx + cardW > canvasRect.width - 8f) cx = localMouse.x - cardW - 14f;
            if (cy + cardH > canvasRect.height - 8f) cy = canvasRect.height - cardH - 8f;
            cx = Mathf.Max(8f, cx);
            cy = Mathf.Max(8f, cy);

            Rect r = new Rect(cx, cy, cardW, cardH);
            Color bc = node.DisplayColor;

            Widgets.DrawBoxSolid(r, PanelObsidian);
            Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 3f), Color.Lerp(bc, GoldBright, 0.35f));
            GUI.color = new Color(BronzeBorder.r, BronzeBorder.g, BronzeBorder.b, 0.78f);
            Widgets.DrawBox(r, 1);
            GUI.color = Color.white;
            DrawCornerBrackets(r, Color.Lerp(bc, ArcaneBracket, 0.45f), 9f, 1.5f);

            float y = r.y + 10f;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = GoldBright;
            Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 24f), node.Label);
            y += 22f;

            Text.Font = GameFont.Tiny;
            GUI.color = bc;
            string tierName = Tr("TM_Atlas_Tier_" + node.Tier, node.Tier.ToString());
            string subtitle = AtlasLocalization.BranchLabel(node.Branch);
            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                if (cl != null) subtitle = cl.Label;
            }
            Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 18f), $"{subtitle} · {tierName}");
            GUI.color = Color.white;
            y += 22f;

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
                    GUI.color = new Color(0.80f, 0.96f, 0.82f);
                    Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, lineH), modLines[i]);
                    y += lineH;
                }
                GUI.color = Color.white;
            }

            y += 6f;
            bool unlocked = atlas.IsUnlocked(node.Id);
            bool available = atlas.IsAvailable(node.Id);
            int notes = atlas.CountAvailableNotes();

            if (node.Tier == AtlasNodeTier.Origin)
            {
                GUI.color = GoldBright;
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), Tr("TM_Atlas_Status_Unlocked", "Unlocked"));
            }
            else if (unlocked)
            {
                GUI.color = new Color(0.58f, 0.92f, 0.65f);
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), Tr("TM_Atlas_Status_Unlocked", "Unlocked"));
            }
            else if (available)
            {
                bool canAfford = DebugSettings.godMode || notes >= node.Cost;
                GUI.color = canAfford ? GoldBright : new Color(0.95f, 0.45f, 0.45f);
                string costTxt = $"{Tr("TM_Atlas_Cost", "Cost")}: {node.Cost}  ({(canAfford ? Tr("TM_Atlas_ClickUnlock", "Click to unlock") : Tr("TM_Atlas_NeedNotes", "Not enough Notes"))})";
                Widgets.Label(new Rect(r.x + 12f, y, r.width - 24f, 20f), costTxt);
            }
            else
            {
                GUI.color = new Color(0.66f, 0.64f, 0.60f);
                string lockMsg = Tr("TM_Atlas_NeedAdjacent", "Requires adjacent node");
                if (node.IsStandaloneEntry)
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
                    $"{Tr("TM_Atlas_Cost", "Cost")}: {node.Cost} · {lockMsg}");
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
    }
}
