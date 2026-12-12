using System;
using System.Collections.Generic;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.Hud
{
    public enum TMGizmoBadgeKind
    {
        None = 0,
        AutocastOff = 1,
        AutocastOn = 2,
        SustainedOff = 3,
        SustainedActive = 4
    }

    /// <summary>
    /// Ability Bar 2.0 overlay:
    /// 1) Visually separates Right-Click Autocast ([AUTO] emerald badge) from Sustained Auras/Stances ([AURA] cyan-gold rim & pill).
    /// 2) Binds customizable RimWorld KeyBindingDefs (Grimoire, Colony Atlas, Cycle Loadout, Ability Slots 1-10).
    /// </summary>
    public static class TMAbilityBarOverlay
    {
        private static int cachedDefCount = -1;
        private static KeyBindingDef keyOpenGrimoire;
        private static KeyBindingDef keyOpenAtlas;
        private static KeyBindingDef keyCycleLoadout;
        private static readonly KeyBindingDef[] slotKeys = new KeyBindingDef[10];

        private static readonly Color AutocastOnBg = new Color(0.08f, 0.34f, 0.18f, 0.94f);
        private static readonly Color AutocastOnBorder = new Color(0.24f, 0.90f, 0.48f, 0.96f);
        private static readonly Color AutocastOffBg = new Color(0.12f, 0.13f, 0.16f, 0.80f);
        private static readonly Color AutocastOffBorder = new Color(0.42f, 0.45f, 0.52f, 0.65f);

        private static readonly Color SustainedOnBg = new Color(0.06f, 0.28f, 0.38f, 0.95f);
        private static readonly Color SustainedOnBorder = new Color(0.28f, 0.88f, 0.98f, 0.98f);
        private static readonly Color SustainedOffBg = new Color(0.13f, 0.12f, 0.17f, 0.78f);
        private static readonly Color SustainedOffBorder = new Color(0.52f, 0.46f, 0.36f, 0.62f);

        private static void EnsureKeyDefs()
        {
            int count = DefDatabase<KeyBindingDef>.DefCount;
            if (count == cachedDefCount) return;
            cachedDefCount = count;
            keyOpenGrimoire = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_OpenGrimoire");
            keyOpenAtlas = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_OpenColonyAtlas");
            keyCycleLoadout = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_CycleLoadout");
            for (int i = 0; i < slotKeys.Length; i++)
                slotKeys[i] = DefDatabase<KeyBindingDef>.GetNamedSilentFail("TM_Key_AbilitySlot" + (i + 1));
        }

        public static void AssignSlotHotkey(Command_PawnAbility cmd, int slotIndex)
        {
            if (cmd == null || slotIndex < 0 || slotIndex >= slotKeys.Length || cmd.hotKey != null) return;
            EnsureKeyDefs();
            KeyBindingDef kb = slotKeys[slotIndex];
            if (kb != null && kb.MainKey != KeyCode.None)
            {
                cmd.hotKey = kb;
            }
        }

        public static bool IsSustainedToggleAbility(TMAbilityDef def, TMDefs.TM_Autocast autocastCfg)
        {
            if (def == null) return false;
            if (def.upkeepEnergyCost > 0.0001f || def.upkeepRegenCost > 0.0001f)
            {
                // If an ability has upkeep AND no right-click player autocast config, it is a pure sustained aura/stance.
                if (!AutoCast.AutocastPolicy.HasPlayerToggle(def, autocastCfg))
                    return true;
            }
            string baseName = TM_Calc.BaseAbilityDefName(def.defName);
            return baseName == "TM_Entertain"
                || baseName == "TM_EnchantedAura"
                || baseName == "TM_EnchantedBody"
                || baseName == "TM_Shadow"
                || baseName == "TM_RayofHope"
                || baseName == "TM_P_RayofHope"
                || baseName == "TM_Soothe"
                || baseName == "TM_Prediction"
                || baseName == "TM_Nightshade"
                || baseName == "TM_Blur"
                || baseName == "TM_MageLight";
        }

        public static bool IsSustainedAbilityCurrentlyActive(Pawn pawn, TMAbilityDef def, CompAbilityUserMagic compMagic, CompAbilityUserMight compMight, bool powerFlag)
        {
            if (pawn == null || def == null) return powerFlag;
            if (powerFlag) return true;
            string baseName = TM_Calc.BaseAbilityDefName(def.defName);

            if (compMagic != null)
            {
                if (baseName == "TM_SpiritOfLight" && compMagic.SoL != null) return true;
                if (baseName == "TM_MageLight" && compMagic.mageLightActive) return true;
                if (baseName == "TM_Recall" && compMagic.recallSet) return true;
                if (baseName == "TM_GuardianSpirit" && compMagic.bondedSpirit != null && !compMagic.bondedSpirit.Dead) return true;
                if (baseName == "TM_LivingWall" && compMagic.livingWall?.Spawned == true) return true;
                if (baseName == "TM_EarthSprites" && compMagic.earthSpriteType != 0) return true;
                if (baseName == "TM_Stoneskin" && compMagic.stoneskinPawns != null && compMagic.stoneskinPawns.Count > 0) return true;
                if (baseName == "TM_EnchanterStone" && compMagic.enchanterStones != null && compMagic.enchanterStones.Count > 0) return true;
                if (baseName == "TM_Branding" && compMagic.BrandPawns != null && compMagic.BrandPawns.Count > 0) return true;
            }
            if (compMight != null)
            {
                if (baseName == "TM_AnimalFriend" && compMight.bondedPet != null && !compMight.bondedPet.Dead) return true;
            }

            var hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff hd = hediffs[i];
                    if (hd == null) continue;
                    TMAbilityDef mapped = compMagic?.MagicData?.GetHediffAbility(hd) ?? compMight?.MightData?.GetHediffAbility(hd);
                    if (mapped != null && string.Equals(TM_Calc.BaseAbilityDefName(mapped.defName), baseName, StringComparison.Ordinal))
                        return true;
                }
            }
            return false;
        }

        public static TMGizmoBadgeKind ClassifyBadge(Pawn pawn, TMAbilityDef def, CompAbilityUserMagic compMagic, CompAbilityUserMight compMight, MagicPower magicPower, MightPower mightPower)
        {
            if (magicPower != null && compMagic?.Mana != null)
            {
                if (IsSustainedToggleAbility(def, magicPower.autocasting))
                {
                    bool active = IsSustainedAbilityCurrentlyActive(pawn, def, compMagic, compMight, magicPower.AutoCast);
                    return active ? TMGizmoBadgeKind.SustainedActive : TMGizmoBadgeKind.SustainedOff;
                }
                return magicPower.AutoCast ? TMGizmoBadgeKind.AutocastOn : TMGizmoBadgeKind.AutocastOff;
            }
            if (mightPower != null && compMight?.Stamina != null)
            {
                if (IsSustainedToggleAbility(def, mightPower.autocasting))
                {
                    bool active = IsSustainedAbilityCurrentlyActive(pawn, def, compMagic, compMight, mightPower.AutoCast);
                    return active ? TMGizmoBadgeKind.SustainedActive : TMGizmoBadgeKind.SustainedOff;
                }
                return mightPower.AutoCast ? TMGizmoBadgeKind.AutocastOn : TMGizmoBadgeKind.AutocastOff;
            }
            // Sustained ability without a power entry in DrawAutoCastForGizmo
            if (def != null && (def.upkeepEnergyCost > 0.0001f || def.upkeepRegenCost > 0.0001f))
            {
                if (IsSustainedAbilityCurrentlyActive(pawn, def, compMagic, compMight, false))
                    return TMGizmoBadgeKind.SustainedActive;
            }
            return TMGizmoBadgeKind.None;
        }

        public static void DrawGizmoStateBadges(Rect rect, bool shrink, Pawn pawn, TMAbilityDef def,
            CompAbilityUserMagic compMagic, CompAbilityUserMight compMight, MagicPower magicPower, MightPower mightPower)
        {
            TMGizmoBadgeKind kind = ClassifyBadge(pawn, def, compMagic, compMight, magicPower, mightPower);
            if (kind == TMGizmoBadgeKind.None) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;

                if (kind == TMGizmoBadgeKind.SustainedActive)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * 3.4f);
                    GUI.color = new Color(SustainedOnBorder.r, SustainedOnBorder.g, SustainedOnBorder.b, 0.65f * pulse + 0.25f);
                    Widgets.DrawBox(rect.ContractedBy(1f), shrink ? 1 : 2);
                }
                else if (kind == TMGizmoBadgeKind.AutocastOn && !shrink)
                {
                    GUI.color = new Color(AutocastOnBorder.r, AutocastOnBorder.g, AutocastOnBorder.b, 0.50f);
                    Widgets.DrawBox(rect.ContractedBy(1f), 1);
                }

                string badgeText;
                Color bg;
                Color border;
                Color textCol;
                switch (kind)
                {
                    case TMGizmoBadgeKind.AutocastOn:
                        badgeText = shrink ? "A" : "AUTO";
                        bg = AutocastOnBg;
                        border = AutocastOnBorder;
                        textCol = new Color(0.75f, 1f, 0.82f);
                        break;
                    case TMGizmoBadgeKind.AutocastOff:
                        badgeText = shrink ? "A" : "AUTO";
                        bg = AutocastOffBg;
                        border = AutocastOffBorder;
                        textCol = new Color(0.66f, 0.68f, 0.74f, 0.85f);
                        break;
                    case TMGizmoBadgeKind.SustainedActive:
                        badgeText = shrink ? "●" : "AURA";
                        bg = SustainedOnBg;
                        border = SustainedOnBorder;
                        textCol = new Color(0.80f, 0.98f, 1f);
                        break;
                    default:
                        badgeText = shrink ? "○" : "AURA";
                        bg = SustainedOffBg;
                        border = SustainedOffBorder;
                        textCol = new Color(0.72f, 0.68f, 0.62f, 0.78f);
                        break;
                }

                float w = shrink ? 14f : 34f;
                float h = shrink ? 13f : 15f;
                Rect pill = new Rect(rect.xMax - w - 2f, rect.y + 2f, w, h);
                Widgets.DrawBoxSolid(pill, bg);
                GUI.color = border;
                Widgets.DrawBox(pill, 1);
                GUI.color = textCol;
                Widgets.Label(pill, badgeText);
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        internal static void HandlePlayHotkeysOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || Event.current == null || Event.current.type != EventType.KeyDown)
                return;
            if (GUIUtility.keyboardControl != 0)
                return;
            if (Find.WindowStack != null && Find.WindowStack.WindowsForcePause)
                return;

            EnsureKeyDefs();

            if (keyOpenGrimoire != null && keyOpenGrimoire.MainKey != KeyCode.None && keyOpenGrimoire.KeyDownEvent)
            {
                Pawn target = ResolveGrimoireHotkeyPawn();
                if (target != null)
                {
                    Window existing = null;
                    var wins = Find.WindowStack?.Windows;
                    if (wins != null)
                    {
                        for (int i = 0; i < wins.Count; i++)
                        {
                            if (wins[i] is Window_TMGrimoire) { existing = wins[i]; break; }
                        }
                    }
                    if (existing != null)
                        Find.WindowStack.TryRemove(existing);
                    else
                        Window_TMGrimoire.OpenFor(target);
                    Event.current.Use();
                    return;
                }
            }

            if (keyOpenAtlas != null && keyOpenAtlas.MainKey != KeyCode.None && keyOpenAtlas.KeyDownEvent)
            {
                MainButtonDef atlasBtn = DefDatabase<MainButtonDef>.GetNamedSilentFail("TM_ColonyAtlas");
                if (atlasBtn != null && Find.MainTabsRoot != null)
                {
                    Find.MainTabsRoot.ToggleTab(atlasBtn);
                    Event.current.Use();
                    return;
                }
            }

            if (keyCycleLoadout != null && keyCycleLoadout.MainKey != KeyCode.None && keyCycleLoadout.KeyDownEvent)
            {
                if (Find.Selector?.SingleSelectedThing is Pawn selPawn)
                {
                    var profile = AbilityBarLoadouts.GetOrCreate(selPawn);
                    if (profile != null && profile.Loadouts.Count > 0)
                    {
                        profile.CycleLoadout();
                        SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                        Event.current.Use();
                    }
                }
            }
        }

        public static List<Pawn> EligibleColonistGrimoirePawns()
        {
            var list = new List<Pawn>();
            var maps = Find.Maps;
            Map curMap = Find.CurrentMap;
            void CollectFrom(IEnumerable<Pawn> pawns)
            {
                if (pawns == null) return;
                foreach (Pawn p in pawns)
                {
                    if (p == null || p.Destroyed || p.Dead || list.Contains(p)) continue;
                    if (HasGrimoireEligibility(p))
                        list.Add(p);
                }
            }

            if (curMap?.mapPawns != null)
                CollectFrom(curMap.mapPawns.FreeColonistsSpawned);
            if (maps != null)
            {
                for (int i = 0; i < maps.Count; i++)
                {
                    if (maps[i] != null && maps[i] != curMap && maps[i].mapPawns != null)
                        CollectFrom(maps[i].mapPawns.FreeColonistsSpawned);
                }
            }
            return list;
        }

        public static bool HasGrimoireEligibility(Pawn p)
        {
            if (p == null || p.story?.traits == null || !p.RaceProps.Humanlike) return false;
            return ClassProgression.SpiritProgression.HasGrimoire(p)
                || SpiritHostActivities.GrimoireOwner(p) != null
                || TM_Calc.HasMightOrMagicTrait(p)
                || ClassProgression.ClassIdentity.TryGetState(p, out _)
                || (ClassProgression.ClassProgressionFeature.Enabled && ClassProgression.ClassEnrollment.UnenrolledWarrior(p));
        }

        private static Pawn ResolveGrimoireHotkeyPawn()
        {
            if (Find.Selector?.SingleSelectedThing is Pawn sel && HasGrimoireEligibility(sel))
                return SpiritHostActivities.GrimoireOwner(sel) ?? sel;
            var all = EligibleColonistGrimoirePawns();
            return all.Count > 0 ? (SpiritHostActivities.GrimoireOwner(all[0]) ?? all[0]) : null;
        }
    }

    [HarmonyPatch(typeof(UIRoot_Play), nameof(UIRoot_Play.UIRootOnGUI))]
    internal static class TMAbilityBarHotkeys_UIRootPatch
    {
        private static void Postfix()
        {
            TMAbilityBarOverlay.HandlePlayHotkeysOnGUI();
        }
    }
}
