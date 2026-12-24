using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems
{
    // A slider in a table cell, with its name on the left and the value on the right.
    // The vanilla label wraps in a narrow cell and then hides the value, so here only the name is shortened.
    public static class GolemSliderCell
    {
        private const float MaxWidth = 140f;
        private const float Side = 4f;
        private const float SliderTop = 17f;

        private static readonly Dictionary<string, string> ShortNames = new Dictionary<string, string>();
        private static float shortNamesWidth = -1f;

        public static float Draw(Rect cell, float value, float min, float max, float step, string name, string valueText)
        {
            float width = Mathf.Min(cell.width, MaxWidth);
            Text.Font = GameFont.Tiny;
            Text.WordWrap = false;
            // room for the widest usual value, so that the name does not change while the slider moves
            float valueWidth = Mathf.Ceil(Mathf.Max(Text.CalcSize("100%").x, Text.CalcSize(valueText).x)) + 2f;
            float nameWidth = Mathf.Max(0f, width - Side * 2f - valueWidth);
            if (nameWidth != shortNamesWidth)
            {
                ShortNames.Clear();
                shortNamesWidth = nameWidth;
            }
            float height = Text.LineHeight;
            Widgets.Label(new Rect(cell.x + Side, cell.y, nameWidth, height), name.Trim().Truncate(nameWidth, ShortNames));
            Text.Anchor = TextAnchor.UpperRight;
            Widgets.Label(new Rect(cell.x + width - Side - valueWidth, cell.y, valueWidth, height), valueText);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            Text.Font = GameFont.Small;
            return Widgets.HorizontalSlider(new Rect(cell.x, cell.y + SliderTop, width, 12f), value, min, max, false, null, null, null, step);
        }
    }
}
