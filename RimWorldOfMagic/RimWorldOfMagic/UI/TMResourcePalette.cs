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
        public static readonly Color DefaultMana = new Color(0.32f, 0.46f, 0.96f, 1f);
        public static readonly Color DefaultStamina = new Color(0.24f, 0.72f, 0.38f, 1f);
        public static readonly Color DefaultPsionic = new Color(0.14f, 0.64f, 0.98f, 1f);
        public static readonly Color DefaultHate = new Color(0.76f, 0.16f, 0.22f, 1f);
        public static readonly Color DefaultBlood = new Color(0.56f, 0.08f, 0.12f, 1f);
        public static readonly Color DefaultChi = new Color(0.96f, 0.68f, 0.16f, 1f);
        public static readonly Color DefaultLight = new Color(0.98f, 0.92f, 0.68f, 1f);
        public static readonly Color DefaultSpiritOfLight = new Color(0.92f, 0.80f, 0.24f, 1f);
        public static readonly Color DefaultSpirit = new Color(0.22f, 0.78f, 0.76f, 1f);
        public static readonly Color DefaultHerbs = new Color(0.30f, 0.76f, 0.34f, 1f);
        public static readonly Color DefaultNecrotic = new Color(0.42f, 0.56f, 0.14f, 1f);
        public static readonly Color ReservedCap = new Color(0.94f, 0.62f, 0.18f, 0.58f);
        public static readonly Color ReservedCapBorder = new Color(1.00f, 0.78f, 0.30f, 0.92f);

        private static Color Resolve(Color? configured, Color fallback)
            => configured.HasValue
                ? ModOptions.Settings.ClampResourceColor(configured.Value, fallback)
                : fallback;

        public static Color Mana => Resolve(ModOptions.Settings.Instance?.resourceColorMana, DefaultMana);
        public static Color Stamina => Resolve(ModOptions.Settings.Instance?.resourceColorStamina, DefaultStamina);
        public static Color Psionic => Resolve(ModOptions.Settings.Instance?.resourceColorPsionic, DefaultPsionic);
        public static Color Hate => Resolve(ModOptions.Settings.Instance?.resourceColorHate, DefaultHate);
        public static Color Blood => Resolve(ModOptions.Settings.Instance?.resourceColorBlood, DefaultBlood);
        public static Color Chi => Resolve(ModOptions.Settings.Instance?.resourceColorChi, DefaultChi);
        public static Color Light => Resolve(ModOptions.Settings.Instance?.resourceColorLight, DefaultLight);
        public static Color SpiritOfLight => Resolve(ModOptions.Settings.Instance?.resourceColorSpiritOfLight, DefaultSpiritOfLight);
        public static Color Spirit => Resolve(ModOptions.Settings.Instance?.resourceColorSpirit, DefaultSpirit);
        public static Color Herbs => Resolve(ModOptions.Settings.Instance?.resourceColorHerbs, DefaultHerbs);
        public static Color Necrotic => Resolve(ModOptions.Settings.Instance?.resourceColorNecrotic, DefaultNecrotic);

        public static Color CustomResourceColor(Color iconColor)
            => Color.Lerp(iconColor, Color.white, 0.22f);
    }

    [StaticConstructorOnStartup]
    internal static class TMResourceTextures
    {
        private sealed class ColorSlot
        {
            public Color32 Color;
            public Texture2D Tex;
            public bool Initialized;

            public Texture2D Get(Color current)
            {
                Color32 key = current;
                if (!Initialized || Tex == null || !Equals(Color, key))
                {
                    if (Tex != null) UnityEngine.Object.Destroy(Tex);
                    Color = key;
                    Tex = SolidColorMaterials.NewSolidColorTexture(key);
                    Initialized = true;
                }
                return Tex;
            }

            private static bool Equals(Color32 a, Color32 b)
                => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        private static readonly ColorSlot ManaSlot = new ColorSlot();
        private static readonly ColorSlot StaminaSlot = new ColorSlot();
        private static readonly ColorSlot PsionicSlot = new ColorSlot();
        private static readonly ColorSlot HateSlot = new ColorSlot();
        private static readonly ColorSlot BloodSlot = new ColorSlot();
        private static readonly ColorSlot ChiSlot = new ColorSlot();
        private static readonly ColorSlot LightSlot = new ColorSlot();
        private static readonly ColorSlot SpiritOfLightSlot = new ColorSlot();
        private static readonly ColorSlot SpiritSlot = new ColorSlot();
        private static readonly ColorSlot HerbsSlot = new ColorSlot();
        private static readonly ColorSlot NecroticSlot = new ColorSlot();

        public static Texture2D Mana => ManaSlot.Get(TMResourcePalette.Mana);
        public static Texture2D Stamina => StaminaSlot.Get(TMResourcePalette.Stamina);
        public static Texture2D Psionic => PsionicSlot.Get(TMResourcePalette.Psionic);
        public static Texture2D Hate => HateSlot.Get(TMResourcePalette.Hate);
        public static Texture2D Blood => BloodSlot.Get(TMResourcePalette.Blood);
        public static Texture2D Chi => ChiSlot.Get(TMResourcePalette.Chi);
        public static Texture2D Light => LightSlot.Get(TMResourcePalette.Light);
        public static Texture2D SpiritOfLight => SpiritOfLightSlot.Get(TMResourcePalette.SpiritOfLight);
        public static Texture2D Spirit => SpiritSlot.Get(TMResourcePalette.Spirit);
        public static Texture2D Herbs => HerbsSlot.Get(TMResourcePalette.Herbs);
        public static Texture2D Necrotic => NecroticSlot.Get(TMResourcePalette.Necrotic);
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
