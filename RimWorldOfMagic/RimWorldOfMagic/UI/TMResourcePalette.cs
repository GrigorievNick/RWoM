using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    /// <summary>
    /// Authoritative color palette for all 9+ RWoM class resources, shared across
    /// Gizmo_EnergyStatus, Need_Mana, Need_Stamina, and Window_TMGrimoire.
    /// Kept free of Texture2D static fields so headless/off-thread callers can read colors safely.
    /// </summary>
    public static class TMResourcePalette
    {
        public static readonly Color BarBackground = new Color(0.14f, 0.14f, 0.17f, 1f);
        public static readonly Color Mana = new Color(0.32f, 0.46f, 0.96f, 1f);
        public static readonly Color Stamina = new Color(0.24f, 0.72f, 0.38f, 1f);
        public static readonly Color Psionic = new Color(0.14f, 0.64f, 0.98f, 1f);
        public static readonly Color Hate = new Color(0.76f, 0.16f, 0.22f, 1f);
        public static readonly Color Blood = new Color(0.56f, 0.08f, 0.12f, 1f);
        public static readonly Color Chi = new Color(0.96f, 0.68f, 0.16f, 1f);
        public static readonly Color Light = new Color(0.98f, 0.92f, 0.68f, 1f);
        public static readonly Color SpiritOfLight = new Color(0.92f, 0.80f, 0.24f, 1f);
        public static readonly Color Spirit = new Color(0.22f, 0.78f, 0.76f, 1f);
        public static readonly Color Herbs = new Color(0.30f, 0.76f, 0.34f, 1f);
        public static readonly Color Necrotic = new Color(0.42f, 0.56f, 0.14f, 1f);
        public static readonly Color ReservedCap = new Color(0.94f, 0.62f, 0.18f, 0.58f);
        public static readonly Color ReservedCapBorder = new Color(1.00f, 0.78f, 0.30f, 0.92f);

        public static Color CustomResourceColor(Color iconColor)
            => Color.Lerp(iconColor, Color.white, 0.22f);
    }

    [StaticConstructorOnStartup]
    internal static class TMResourceTextures
    {
        public static readonly Texture2D Mana = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Mana);
        public static readonly Texture2D Stamina = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Stamina);
        public static readonly Texture2D Psionic = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Psionic);
        public static readonly Texture2D Hate = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Hate);
        public static readonly Texture2D Blood = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Blood);
        public static readonly Texture2D Chi = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Chi);
        public static readonly Texture2D Light = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Light);
        public static readonly Texture2D SpiritOfLight = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.SpiritOfLight);
        public static readonly Texture2D Spirit = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Spirit);
        public static readonly Texture2D Herbs = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Herbs);
        public static readonly Texture2D Necrotic = SolidColorMaterials.NewSolidColorTexture(TMResourcePalette.Necrotic);
        public static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(Color.clear);

        private static readonly Dictionary<Color32, Texture2D> CustomCache = new Dictionary<Color32, Texture2D>();

        public static Texture2D ForCustomColor(Color color)
        {
            Color32 key = TMResourcePalette.CustomResourceColor(color);
            if (!CustomCache.TryGetValue(key, out Texture2D tex) || tex == null)
            {
                tex = SolidColorMaterials.NewSolidColorTexture(key);
                CustomCache[key] = tex;
            }
            return tex;
        }
    }
}
