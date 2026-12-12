using System.Collections.Generic;
using System.IO;
using System.Linq;
using System;
using UnityEngine;
using Verse;
using RimWorld;
using System.Diagnostics;

namespace TorannMagic.ModOptions
{
    public class ChangeOffsetWindow : Window
    {

        public override Vector2 InitialSize => new Vector2(480f, 180f);
        public static float HeaderSize = 28f;
        public static float TextSize = 22f;

        private bool apply = false;
        private bool reset = false;

        public Vector2 scrollPosition = Vector2.zero;
        public string currentOffset;
        public bool editApplyAtValue = false;

        public static bool TryParseOffsetValue(string raw, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string cleaned = raw.Trim().TrimEnd('f', 'F').Trim().Replace(',', '.');
            return float.TryParse(cleaned, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        public ChangeOffsetWindow()
        {
            base.closeOnCancel = true;
            base.doCloseButton = true;
            base.doCloseX = true;
            base.absorbInputAroundWindow = true;
            base.forcePause = true;
        }

        public override void DoWindowContents(Rect inRect)
        {                       
            int num = 0;
            float rowHeight = 28f;
            //GUI.BeginGroup(inRect);
            Rect sRect = new Rect(inRect.x, inRect.y, inRect.width - 36f, inRect.height);
            scrollPosition = GUI.BeginScrollView(inRect, scrollPosition, sRect, false, true);

            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            Rect rect1 = new Rect(inRect);
            rect1.width -= 36f;
            currentOffset = Widgets.TextField(GetRowRect(rect1, num), currentOffset);
            num+=2;           

            Rect rowRect99 = GetRowRect(rect1, num);
            rowRect99.width = 100f;
            apply = Widgets.ButtonText(rowRect99, "Apply", true, false, true);
            if (apply)
            {
                if (TryParseOffsetValue(currentOffset, out float parsed))
                {
                    if (editApplyAtValue)
                    {
                        ModOptions.Settings.Instance.offsetApplyAtValue = parsed;
                    }
                    else
                    {
                        ModOptions.Settings.Instance.offsetMultiLayerClothingAmount = parsed;
                    }
                }
            }
            Rect rowRect99ShiftRight = GetRowRect(rect1, num);
            rowRect99ShiftRight.x += 120f;
            reset = Widgets.ButtonText(rowRect99ShiftRight, "Reset", true, false, true);
            if (reset)
            {
                if (editApplyAtValue)
                {
                    currentOffset = "0.0288";
                    ModOptions.Settings.Instance.offsetApplyAtValue = .0288f;
                }
                else
                {
                    currentOffset = "-0.025387";
                    ModOptions.Settings.Instance.offsetMultiLayerClothingAmount = -.025387f;
                }
            }
            GUI.EndScrollView();
        }

        public static Rect GetRowRect(Rect inRect, int row, float addedHeight = 0f)
        {
            float y = 24f * (float)row;
            Rect result = new Rect(inRect.x, y, inRect.width,  24f + addedHeight);
            return result;
        }
    }   
}
