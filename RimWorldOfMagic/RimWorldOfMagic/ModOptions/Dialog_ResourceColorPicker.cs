using System;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public sealed class Dialog_ResourceColorPicker : Window
    {
        private static readonly Color[] Presets =
        {
            new Color(0.32f, 0.46f, 0.96f, 1f), // Mana blue
            new Color(0.14f, 0.64f, 0.98f, 1f), // Psionic cyan
            new Color(0.22f, 0.78f, 0.76f, 1f), // Spirit teal
            new Color(0.24f, 0.72f, 0.38f, 1f), // Stamina green
            new Color(0.42f, 0.56f, 0.14f, 1f), // Necrotic olive
            new Color(0.92f, 0.80f, 0.24f, 1f), // SoL gold
            new Color(0.96f, 0.68f, 0.16f, 1f), // Chi amber
            new Color(0.98f, 0.92f, 0.68f, 1f), // Light cream
            new Color(0.90f, 0.44f, 0.22f, 1f), // Ember orange
            new Color(0.76f, 0.16f, 0.22f, 1f), // Hate crimson
            new Color(0.68f, 0.32f, 0.92f, 1f), // Arcane violet
            new Color(0.88f, 0.42f, 0.76f, 1f)  // Magenta
        };

        private readonly string title;
        private readonly Color defaultColor;
        private readonly Action<Color> applyColor;
        private Color currentColor;
        private string hexBuffer;

        public override Vector2 InitialSize => new Vector2(360f, 320f);

        public Dialog_ResourceColorPicker(string resourceLabel, Color initial, Color defaultColor, Action<Color> onChange)
        {
            this.title = resourceLabel;
            this.defaultColor = Settings.ClampResourceColor(defaultColor, defaultColor);
            this.currentColor = Settings.ClampResourceColor(initial, this.defaultColor);
            this.applyColor = onChange;
            this.hexBuffer = Settings.ColorToHex(this.currentColor);
            this.doCloseX = true;
            this.doCloseButton = false;
            this.absorbInputAroundWindow = false;
            this.forcePause = false;
            this.closeOnClickedOutside = true;
            this.draggable = true;
        }

        private void SetColor(Color c, bool syncHex = true)
        {
            currentColor = Settings.ClampResourceColor(c, defaultColor);
            if (syncHex) hexBuffer = Settings.ColorToHex(currentColor);
            applyColor?.Invoke(currentColor);
        }

        public override void DoWindowContents(Rect inRect)
        {
            float y = 0f;
            Text.Font = GameFont.Medium;
            string header = "TM_ResColor_PickerTitle".CanTranslate()
                ? "TM_ResColor_PickerTitle".Translate(title).ToString()
                : title;
            Widgets.Label(new Rect(inRect.x, y, inRect.width - 28f, 30f), header);
            Text.Font = GameFont.Small;
            y += 36f;

            // Live preview bar
            Rect barRect = new Rect(inRect.x, y, inRect.width, 28f);
            Widgets.DrawBoxSolid(barRect, Hud.TMResourcePalette.BarBackground);
            Rect fillRect = new Rect(barRect.x + 2f, barRect.y + 2f, (barRect.width - 4f) * 0.72f, barRect.height - 4f);
            Widgets.DrawBoxSolid(fillRect, currentColor);
            Widgets.DrawBox(barRect, 1);
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.white;
            Widgets.Label(barRect, $"{title}  •  {Settings.ColorToHex(currentColor)}");
            Text.Anchor = TextAnchor.UpperLeft;
            y += 38f;

            // RGB sliders (0..255)
            float r = DrawChannelSlider(inRect.x, inRect.width, ref y, "R", currentColor.r, new Color(0.92f, 0.32f, 0.32f));
            float g = DrawChannelSlider(inRect.x, inRect.width, ref y, "G", currentColor.g, new Color(0.32f, 0.86f, 0.42f));
            float b = DrawChannelSlider(inRect.x, inRect.width, ref y, "B", currentColor.b, new Color(0.34f, 0.56f, 0.98f));
            if (Mathf.Abs(r - currentColor.r) > 0.001f
                || Mathf.Abs(g - currentColor.g) > 0.001f
                || Mathf.Abs(b - currentColor.b) > 0.001f)
            {
                SetColor(new Color(r, g, b, 1f));
            }

            y += 6f;

            // Hex input
            string hexLabel = "TM_ResColor_Hex".CanTranslate() ? "TM_ResColor_Hex".Translate().ToString() : "Hex:";
            Widgets.Label(new Rect(inRect.x, y + 3f, 64f, 24f), hexLabel);
            string edited = Widgets.TextField(new Rect(inRect.x + 68f, y, 110f, 26f), hexBuffer);
            if (!string.Equals(edited, hexBuffer, StringComparison.Ordinal))
            {
                hexBuffer = edited;
                if (Settings.TryParseHexColor(hexBuffer, out Color parsed))
                    SetColor(parsed, syncHex: false);
            }

            Rect resetBtn = new Rect(inRect.xMax - 116f, y, 116f, 26f);
            string resetText = "TM_ResColor_Reset".CanTranslate() ? "TM_ResColor_Reset".Translate().ToString() : "Reset";
            if (Widgets.ButtonText(resetBtn, resetText))
                SetColor(defaultColor);
            y += 34f;

            // Preset swatches
            string presetsLabel = "TM_ResColor_Presets".CanTranslate() ? "TM_ResColor_Presets".Translate().ToString() : "Presets";
            GUI.color = new Color(0.75f, 0.78f, 0.84f);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 20f), presetsLabel);
            GUI.color = Color.white;
            y += 22f;

            const float gap = 5f;
            int cols = 6;
            float sw = (inRect.width - gap * (cols - 1)) / cols;
            float sh = 24f;
            for (int i = 0; i < Presets.Length; i++)
            {
                int col = i % cols;
                int row = i / cols;
                Rect sr = new Rect(inRect.x + col * (sw + gap), y + row * (sh + gap), sw, sh);
                Widgets.DrawBoxSolid(sr, Presets[i]);
                if (Mouse.IsOver(sr))
                    Widgets.DrawBox(sr, 2);
                else
                    Widgets.DrawBox(sr, 1);
                if (Widgets.ButtonInvisible(sr))
                    SetColor(Presets[i]);
            }
            y += 2f * (sh + gap) + 6f;

            Rect okRect = new Rect(inRect.x + (inRect.width - 120f) * 0.5f, inRect.yMax - 30f, 120f, 28f);
            if (Widgets.ButtonText(okRect, "Close".Translate()))
                Close();
        }

        private static float DrawChannelSlider(float x, float width, ref float y, string channel, float value, Color accent)
        {
            int byteVal = Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
            GUI.color = accent;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(x, y, 20f, 22f), channel);
            GUI.color = Color.white;
            float sliderW = width - 64f;
            float next = Widgets.HorizontalSlider(new Rect(x + 22f, y + 3f, sliderW, 18f), byteVal, 0f, 255f, true, null, null, null, 1f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(new Rect(x + width - 38f, y, 38f, 22f), Mathf.RoundToInt(next).ToString());
            Text.Anchor = TextAnchor.UpperLeft;
            y += 26f;
            return Mathf.Clamp01(Mathf.Round(next) / 255f);
        }
    }
}
