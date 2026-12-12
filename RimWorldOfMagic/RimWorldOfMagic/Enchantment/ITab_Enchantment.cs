using RimWorld;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Verse;

namespace TorannMagic.Enchantment
{
    [StaticConstructorOnStartup]
    internal class ITab_Enchantment : ITab
    {
        private static readonly Vector2 WinSize = new Vector2(400f, 550f);
        private Vector2 scrollPosition = Vector2.zero;

        private static CompEnchantedItem SelectedCompEnchantment
        {
            get
            {
                Thing singleSelectedThing = Find.Selector.SingleSelectedThing;
                if (singleSelectedThing != null)
                {
                    return ThingCompUtility.TryGetComp<CompEnchantedItem>(singleSelectedThing);
                }
                return null;
            }
        }

        public override bool IsVisible
        {
            get
            {
                return ITab_Enchantment.SelectedCompEnchantment != null && ITab_Enchantment.SelectedCompEnchantment.HasEnchantment;
            }
        }

        public ITab_Enchantment()
        {
            this.size = ITab_Enchantment.WinSize;
            this.labelKey = "TabEnchantment";
        }

        protected override void FillTab()
        {
            CompEnchantedItem enchantedItem = SelectedCompEnchantment;
            if (enchantedItem == null) return;

            GameFont prevFont = Text.Font;
            Color prevColor = GUI.color;
            TextAnchor prevAnchor = Text.Anchor;
            try
            {
                Rect outer = GenUI.ContractedBy(new Rect(0f, 0f, ITab_Enchantment.WinSize.x, ITab_Enchantment.WinSize.y), 10f);
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Widgets.Label(new Rect(outer.x, outer.y, outer.width, 24f), "Enchantments:");

                List<(Color color, string text)> entries = new List<(Color, string)>(14);
                if (enchantedItem.maxMP != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.maxMPTier), enchantedItem.MaxMPLabel));
                if (enchantedItem.mpCost != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.mpCostTier), enchantedItem.MPCostLabel));
                if (enchantedItem.mpRegenRate != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.mpRegenRateTier), enchantedItem.MPRegenRateLabel));
                if (enchantedItem.coolDown != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.coolDownTier), enchantedItem.CoolDownLabel));
                if (enchantedItem.xpGain != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.xpGainTier), enchantedItem.XPGainLabel));
                if (enchantedItem.arcaneRes != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.arcaneResTier), enchantedItem.ArcaneResLabel));
                if (enchantedItem.arcaneDmg != 0)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.arcaneDmgTier), enchantedItem.ArcaneDmgLabel));
                if (enchantedItem.arcaneSpectre)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), enchantedItem.ArcaneSpectreLabel));
                if (enchantedItem.phantomShift)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), enchantedItem.PhantomShiftLabel));
                if (enchantedItem.hediff != null)
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), enchantedItem.HediffLabel));
                if (enchantedItem.MagicAbilities != null && enchantedItem.MagicAbilities.Count > 0)
                {
                    StringBuilder sb = new StringBuilder("Abilities: ");
                    for (int i = 0; i < enchantedItem.MagicAbilities.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(enchantedItem.MagicAbilities[i].LabelCap);
                    }
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), sb.ToString()));
                }
                if (enchantedItem.SoulOrbTraits != null && enchantedItem.SoulOrbTraits.Count > 0)
                {
                    StringBuilder sb = new StringBuilder("Absorbed Traits: ");
                    for (int i = 0; i < enchantedItem.SoulOrbTraits.Count; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(enchantedItem.SoulOrbTraits[i].LabelCap);
                    }
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), sb.ToString()));
                }
                if (enchantedItem.enchantmentAction != null && enchantedItem.enchantmentAction.type != EnchantmentActionType.Null)
                {
                    entries.Add((GenEnchantmentColor.EnchantmentColor(enchantedItem.skillTier), enchantedItem.EnchantmentActionLabel));
                }

                Text.Font = GameFont.Tiny;
                Rect scrollOut = new Rect(outer.x, outer.y + 28f, outer.width, outer.height - 28f);
                float viewWidth = scrollOut.width - 16f;
                float totalHeight = 4f;
                for (int i = 0; i < entries.Count; i++)
                {
                    totalHeight += Mathf.Max(20f, Text.CalcHeight(entries[i].text ?? string.Empty, viewWidth) + 4f);
                }

                Rect viewRect = new Rect(0f, 0f, viewWidth, Mathf.Max(scrollOut.height - 4f, totalHeight));
                Widgets.BeginScrollView(scrollOut, ref scrollPosition, viewRect);
                float curY = 0f;
                for (int i = 0; i < entries.Count; i++)
                {
                    string line = entries[i].text ?? string.Empty;
                    float h = Mathf.Max(20f, Text.CalcHeight(line, viewWidth) + 4f);
                    GUI.color = entries[i].color;
                    Widgets.Label(new Rect(0f, curY, viewWidth, h), line);
                    curY += h;
                }
                Widgets.EndScrollView();
            }
            finally
            {
                Text.Font = prevFont;
                GUI.color = prevColor;
                Text.Anchor = prevAnchor;
            }
        }

        public static Rect GetRowRect(Rect inRect, int row)
        {
            float y = 20f * (float)row;
            return new Rect(inRect.x, y, inRect.width, 18f);
        }
    }
}
