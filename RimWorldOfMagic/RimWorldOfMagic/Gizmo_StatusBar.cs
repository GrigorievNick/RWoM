using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;
using UnityEngine;
using RimWorld;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    internal class Gizmo_StatusBar : Gizmo
    {
        private static readonly Texture2D FullTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.32f, 0.4f, 0.0f));
        private static readonly Texture2D EmptyShieldBarTex = SolidColorMaterials.NewSolidColorTexture(Color.clear);

        public Pawn pawn;
        public Enchantment.CompEnchantedItem itemComp;

        public override float GetWidth(float maxWidth)
        {
            return 75f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect overRect = new Rect(topLeft.x, topLeft.y, this.GetWidth(maxWidth), 75f);
            if (!pawn.DestroyedOrNull() && !pawn.Dead && itemComp != null)
            {
                if (parms.highLight)
                {
                    Widgets.DrawStrongHighlight(overRect.ExpandedBy(12f));
                }
                Widgets.DrawWindowBackground(overRect);
                GameFont prevFont = Text.Font;
                TextAnchor prevAnchor = Text.Anchor;
                Color prevColor = GUI.color;
                GUI.BeginGroup(overRect);
                try
                {
                    float barHeight = 75f - 12f;
                    Rect rect = overRect.AtZero().ContractedBy(6f);
                    rect.height = barHeight;
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    if (itemComp.NecroticEnergy != 0f)
                    {
                        try
                        {
                            float fillPercent = Mathf.Clamp01(itemComp.NecroticEnergy / 100f);
                            Widgets.FillableBar(rect, fillPercent, Gizmo_StatusBar.FullTex, Gizmo_StatusBar.EmptyShieldBarTex, false);
                            Widgets.Label(rect, itemComp.NecroticEnergy.ToString("F0") + " / " + 100f.ToString("F0"));
                        }
                        catch
                        {
                            Widgets.FillableBar(rect, 0f, Gizmo_StatusBar.FullTex, Gizmo_StatusBar.EmptyShieldBarTex, false);
                            Widgets.Label(rect, "");
                        }
                    }
                }
                finally
                {
                    Text.Font = prevFont;
                    Text.Anchor = prevAnchor;
                    GUI.color = prevColor;
                    GUI.EndGroup();
                }
            }
            else
            {
                Widgets.DrawWindowBackground(overRect);
                GameFont prevFont = Text.Font;
                TextAnchor prevAnchor = Text.Anchor;
                Color prevColor = GUI.color;
                GUI.BeginGroup(overRect);
                try
                {
                    Rect rect = overRect.AtZero().ContractedBy(6f);
                    rect.height = 75f - 12f;
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.FillableBar(rect, 0f, Gizmo_StatusBar.FullTex, Gizmo_StatusBar.EmptyShieldBarTex, false);
                    Widgets.Label(rect, "");
                }
                finally
                {
                    Text.Font = prevFont;
                    Text.Anchor = prevAnchor;
                    GUI.color = prevColor;
                    GUI.EndGroup();
                }
            }
            return new GizmoResult(GizmoState.Clear);
        }
    }
}
