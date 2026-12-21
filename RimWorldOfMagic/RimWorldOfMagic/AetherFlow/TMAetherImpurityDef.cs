using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// XML-extensible definition for a magical miasma / essence dissolved in and transported by
    /// the local 1:1 viscous Aether flow and planetary Leyline currents.
    /// </summary>
    public class TMAetherImpurityDef : Def
    {
        /// <summary>
        /// Fast solver channel slot (0..3 for the four core channels:
        /// 0 = Necrotic Miasma, 1 = Wild Surge, 2 = Anima Grace, 3 = Void Haze).
        /// Addon defs with slotIndex &lt; 0 or &gt;= 4 map to the nearest semantic slot.
        /// </summary>
        public int slotIndex = 0;

        public Color overlayColor = new Color(0.55f, 0.85f, 0.95f, 0.65f);
        public Color streamlineColor = new Color(0.75f, 0.92f, 1.00f, 0.85f);

        /// <summary>
        /// Optional opposing TMAetherImpurityDef defName that mutually annihilates on contact
        /// (e.g. TM_Impurity_AnimaGrace &lt;-&gt; TM_Impurity_NecroticMiasma).
        /// </summary>
        public string annihilatesWithDefName;
        public float annihilationRate = 0.42f;

        /// <summary>Natural dissipation per fluid step (0..1).</summary>
        public float decayPerStep = 0.004f;

        /// <summary>Relative syrupy drag multiplier (1.0 = standard viscous aether).</summary>
        public float viscosityFactor = 1.0f;

        /// <summary>Whether Aether Grate filters block this impurity while letting pure mana pass.</summary>
        public bool harmfulFilterable = true;

        /// <summary>Minimum cell concentration (0..1) required before pawn exposure effects trigger.</summary>
        public float minExposureDensity = 0.20f;
        public float severityPerInterval = 0.045f;

        public HediffDef livingExposureHediff;
        public HediffDef undeadExposureHediff;

        /// <summary>Direct spell/ability damage offset at 100% impurity concentration.</summary>
        public float arcaneDmgBonusAtFull = 0f;

        /// <summary>Direct mana regeneration multiplier offset at 100% impurity concentration.</summary>
        public float manaRegenBonusAtFull = 0f;

        /// <summary>True if this impurity heals undead pawns instead of harming them.</summary>
        public bool healsUndead = false;

        /// <summary>True if this impurity accelerates nearby plant growth and natural wound healing.</summary>
        public bool blessesNatureAndHealing = false;

        /// <summary>True if this impurity aggravates Mana Allergy and triggers Arcane Overload faster.</summary>
        public bool volatileOverload = false;

        /// <summary>True if this impurity empowers Blood / Warlock / Shadow / Chaos disciplines.</summary>
        public bool empowersDarkDisciplines = false;
    }

    public static class TMAetherImpurityRegistry
    {
        public const int ChannelCount = 4;
        public const int SlotNecrotic = 0;
        public const int SlotWildSurge = 1;
        public const int SlotAnimaGrace = 2;
        public const int SlotVoidHaze = 3;

        private static readonly TMAetherImpurityDef[] slots = new TMAetherImpurityDef[ChannelCount];
        private static bool initialized;

        public static void EnsureInitialized()
        {
            if (initialized && slots[0] != null) return;
            Array.Clear(slots, 0, ChannelCount);

            var list = DefDatabase<TMAetherImpurityDef>.AllDefsListForReading;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    if (d == null) continue;
                    int idx = Mathf.Clamp(d.slotIndex, 0, ChannelCount - 1);
                    if (slots[idx] == null)
                        slots[idx] = d;
                }
            }

            // Headless test fallbacks when XML Defs have not been loaded into DefDatabase yet
            slots[SlotNecrotic] ??= new TMAetherImpurityDef
            {
                defName = "TM_Impurity_NecroticMiasma",
                label = "necrotic miasma",
                slotIndex = SlotNecrotic,
                overlayColor = new Color(0.26f, 0.82f, 0.52f, 0.65f),
                streamlineColor = new Color(0.42f, 0.95f, 0.64f, 0.88f),
                annihilatesWithDefName = "TM_Impurity_AnimaGrace",
                harmfulFilterable = true,
                healsUndead = true,
                decayPerStep = 0.00045f
            };
            slots[SlotWildSurge] ??= new TMAetherImpurityDef
            {
                defName = "TM_Impurity_WildSurge",
                label = "wild aether",
                slotIndex = SlotWildSurge,
                overlayColor = new Color(0.82f, 0.32f, 1.00f, 0.68f),
                streamlineColor = new Color(0.92f, 0.56f, 1.00f, 0.92f),
                harmfulFilterable = true,
                volatileOverload = true,
                arcaneDmgBonusAtFull = 0.35f,
                manaRegenBonusAtFull = 0.25f,
                decayPerStep = 0.00060f
            };
            slots[SlotAnimaGrace] ??= new TMAetherImpurityDef
            {
                defName = "TM_Impurity_AnimaGrace",
                label = "anima grace",
                slotIndex = SlotAnimaGrace,
                overlayColor = new Color(0.35f, 0.92f, 0.84f, 0.60f),
                streamlineColor = new Color(0.62f, 1.00f, 0.92f, 0.90f),
                annihilatesWithDefName = "TM_Impurity_NecroticMiasma",
                harmfulFilterable = false,
                blessesNatureAndHealing = true,
                manaRegenBonusAtFull = 0.20f,
                decayPerStep = 0.00050f
            };
            slots[SlotVoidHaze] ??= new TMAetherImpurityDef
            {
                defName = "TM_Impurity_VoidHaze",
                label = "void haze",
                slotIndex = SlotVoidHaze,
                overlayColor = new Color(0.80f, 0.18f, 0.32f, 0.66f),
                streamlineColor = new Color(0.96f, 0.34f, 0.48f, 0.90f),
                harmfulFilterable = true,
                empowersDarkDisciplines = true,
                arcaneDmgBonusAtFull = 0.25f,
                decayPerStep = 0.00048f
            };

            initialized = list != null && list.Count > 0;
        }

        public static void ResetCache()
        {
            initialized = false;
            Array.Clear(slots, 0, ChannelCount);
        }

        public static TMAetherImpurityDef GetSlot(int slot)
        {
            EnsureInitialized();
            return (uint)slot < ChannelCount ? slots[slot] : null;
        }

        public static bool UseColorblindPalette =>
            ModOptions.Settings.Instance != null && ModOptions.Settings.Instance.aetherColorblindPalette;

        /// <summary>
        /// Returns the overlay tint for an impurity slot, switching to Okabe-Ito colorblind-safe hues
        /// (Vermilion-Orange Necrotic, Indigo-Violet Wild Surge, Ice-White Sky Anima, Amber-Ochre Void)
        /// when Colorblind Mode is enabled.
        /// </summary>
        public static Color GetEffectiveOverlayColor(int slot, bool? colorblindOverride = null)
        {
            bool cb = colorblindOverride ?? UseColorblindPalette;
            if (cb)
            {
                return slot switch
                {
                    SlotNecrotic => new Color(0.92f, 0.42f, 0.02f, 0.74f),   // Okabe-Ito Vermilion-Orange (L=0.50, B=0.02)
                    SlotWildSurge => new Color(0.72f, 0.44f, 0.98f, 0.74f),  // High-Blue Periwinkle-Violet (L=0.54, B=0.98)
                    SlotAnimaGrace => new Color(0.52f, 0.92f, 1.00f, 0.70f), // Brilliant Ice-White Sky (L=0.84, B=1.00)
                    SlotVoidHaze => new Color(0.20f, 0.15f, 0.34f, 0.80f),   // Deep Obsidian-Slate Void (L=0.17, B=0.34)
                    _ => new Color(0.55f, 0.78f, 0.95f, 0.65f)
                };
            }
            return GetSlot(slot)?.overlayColor ?? new Color(0.55f, 0.85f, 0.95f, 0.65f);
        }

        public static Color GetEffectiveStreamlineColor(int slot, bool? colorblindOverride = null)
        {
            bool cb = colorblindOverride ?? UseColorblindPalette;
            if (cb)
            {
                return slot switch
                {
                    SlotNecrotic => new Color(1.00f, 0.54f, 0.06f, 0.95f),   // Bright Vermilion-Orange
                    SlotWildSurge => new Color(0.80f, 0.58f, 1.00f, 0.95f),  // Bright Periwinkle-Violet
                    SlotAnimaGrace => new Color(0.82f, 0.98f, 1.00f, 0.95f), // Brilliant Ice-White Sky
                    SlotVoidHaze => new Color(0.76f, 0.78f, 0.90f, 0.95f),   // Crisp Silver-Slate Void
                    _ => new Color(0.75f, 0.92f, 1.00f, 0.88f)
                };
            }
            return GetSlot(slot)?.streamlineColor ?? new Color(0.75f, 0.92f, 1.00f, 0.88f);
        }
    }
}
