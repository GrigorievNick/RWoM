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
            string baseName = TM_Calc.BaseAbilityDefName(def.defName);

            if (baseName == "TM_Prediction" && TorannMagicDefOf.TM_PredictionHD != null && pawn.health?.hediffSet != null)
            {
                return pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_PredictionHD);
            }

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
                if (def.abilityHediff != null && pawn.health.hediffSet.HasHediff(def.abilityHediff))
                    return true;

                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff hd = hediffs[i];
                    if (hd == null) continue;
                    TMAbilityDef mapped = compMagic?.MagicData?.GetHediffAbility(hd) ?? compMight?.MightData?.GetHediffAbility(hd);
                    if (mapped != null && string.Equals(TM_Calc.BaseAbilityDefName(mapped.defName), baseName, StringComparison.Ordinal))
                        return true;
                }
            }

            if (powerFlag && (!pawn.Spawned || def.abilityHediff == null))
                return true;

            return false;
        }

        public static bool IsAutocastEnabledForDisplay(Pawn pawn, MagicPower power)
        {
            if (power == null) return false;
            if (power.abilityDef != null)
            {
                SpellKnowledge entry = AbilityKnowledgeComp.FromPawn(pawn)?.Find(SpellIds.Of(power.abilityDef));
                if (entry != null) return entry.autocast;
            }
            return power.AutoCast;
        }

        public static bool IsAutocastEnabledForDisplay(Pawn pawn, MightPower power)
        {
            if (power == null) return false;
            if (power.abilityDef != null)
            {
                SpellKnowledge entry = AbilityKnowledgeComp.FromPawn(pawn)?.Find(SpellIds.Of(power.abilityDef));
                if (entry != null) return entry.autocast;
            }
            return power.AutoCast;
        }

        public static Rect GetAutocastBadgeRect(Rect rect, bool shrink)
        {
            float w = shrink ? 14f : 50f;
            float h = shrink ? 14f : 16f;
            float pad = shrink ? 1f : 2f;
            return new Rect(rect.xMax - w - pad, rect.y + pad, w, h);
        }

        public static string GetAutocastTooltipText(bool enabled)
        {
            string folder = LanguageDatabase.activeLanguage?.folderName;
            if (!string.IsNullOrEmpty(folder) && folder.IndexOf("Japanese", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string jpKey = enabled ? "TM_Autocast_ToggleOnTip" : "TM_Autocast_ToggleOffTip";
                if (LanguageDatabase.activeLanguage?.keyedReplacements?.ContainsKey(jpKey) == true)
                    return jpKey.Translate().ToString();
                return enabled
                    ? "自動使用: オン (このボタンを左クリック、またはアイコンを右クリックで切替)"
                    : "自動使用: オフ (このボタンを左クリック、またはアイコンを右クリックで切替)";
            }
            if (enabled)
            {
                return "TM_Autocast_ToggleOnTip".CanTranslate()
                    ? "TM_Autocast_ToggleOnTip".Translate().ToString()
                    : "Auto-use: ON (click [AUTO] or right-click gizmo to toggle)";
            }
            return "TM_Autocast_ToggleOffTip".CanTranslate()
                ? "TM_Autocast_ToggleOffTip".Translate().ToString()
                : "Auto-use: OFF (click [AUTO] or right-click gizmo to toggle)";
        }

        public static TMGizmoBadgeKind ClassifyBadge(Pawn pawn, TMAbilityDef def, CompAbilityUserMagic compMagic, CompAbilityUserMight compMight, MagicPower magicPower, MightPower mightPower)
        {
            if (magicPower != null && compMagic != null)
            {
                bool autoOn = IsAutocastEnabledForDisplay(pawn, magicPower);
                if (IsSustainedToggleAbility(def, magicPower.autocasting))
                {
                    bool active = IsSustainedAbilityCurrentlyActive(pawn, def, compMagic, compMight, autoOn);
                    return active ? TMGizmoBadgeKind.SustainedActive : TMGizmoBadgeKind.SustainedOff;
                }
                return autoOn ? TMGizmoBadgeKind.AutocastOn : TMGizmoBadgeKind.AutocastOff;
            }
            if (mightPower != null && compMight != null)
            {
                bool autoOn = IsAutocastEnabledForDisplay(pawn, mightPower);
                if (IsSustainedToggleAbility(def, mightPower.autocasting))
                {
                    bool active = IsSustainedAbilityCurrentlyActive(pawn, def, compMagic, compMight, autoOn);
                    return active ? TMGizmoBadgeKind.SustainedActive : TMGizmoBadgeKind.SustainedOff;
                }
                return autoOn ? TMGizmoBadgeKind.AutocastOn : TMGizmoBadgeKind.AutocastOff;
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

                if (kind == TMGizmoBadgeKind.AutocastOn || kind == TMGizmoBadgeKind.AutocastOff)
                {
                    bool isOn = kind == TMGizmoBadgeKind.AutocastOn;
                    Rect pill = GetAutocastBadgeRect(rect, shrink);
                    bool hovered = Mouse.IsOver(pill);
                    Color bg = isOn ? AutocastOnBg : AutocastOffBg;
                    Color border = isOn ? AutocastOnBorder : (hovered ? new Color(0.72f, 0.78f, 0.88f, 0.95f) : AutocastOffBorder);
                    Color textCol = isOn ? new Color(0.80f, 1f, 0.86f) : (hovered ? Color.white : new Color(0.76f, 0.79f, 0.85f, 0.95f));
                    Widgets.DrawBoxSolid(pill, bg);
                    GUI.color = border;
                    Widgets.DrawBox(pill, 1);
                    GUI.color = Color.white;
                    Texture2D checkTex = isOn ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex;
                    if (shrink)
                    {
                        if (checkTex != null)
                        {
                            GUI.DrawTexture(pill.ContractedBy(1f), checkTex);
                        }
                        else
                        {
                            GUI.color = textCol;
                            Widgets.Label(pill, isOn ? "✓" : "×");
                        }
                    }
                    else
                    {
                        GUI.color = textCol;
                        Widgets.Label(new Rect(pill.x + 1f, pill.y, 34f, pill.height), "AUTO");
                        GUI.color = Color.white;
                        if (checkTex != null)
                        {
                            GUI.DrawTexture(new Rect(pill.xMax - 14f, pill.y + 1.5f, 13f, 13f), checkTex);
                        }
                    }
                    return;
                }

                string badgeText = kind == TMGizmoBadgeKind.SustainedActive
                    ? (shrink ? "●" : "AURA")
                    : (shrink ? "○" : "AURA");
                Color auraBg = kind == TMGizmoBadgeKind.SustainedActive ? SustainedOnBg : SustainedOffBg;
                Color auraBorder = kind == TMGizmoBadgeKind.SustainedActive ? SustainedOnBorder : SustainedOffBorder;
                Color auraTextCol = kind == TMGizmoBadgeKind.SustainedActive
                    ? new Color(0.80f, 0.98f, 1f)
                    : new Color(0.72f, 0.68f, 0.62f, 0.78f);

                float w = shrink ? 14f : 34f;
                float h = shrink ? 13f : 15f;
                Rect auraPill = new Rect(rect.xMax - w - 2f, rect.y + 2f, w, h);
                Widgets.DrawBoxSolid(auraPill, auraBg);
                GUI.color = auraBorder;
                Widgets.DrawBox(auraPill, 1);
                GUI.color = auraTextCol;
                Widgets.Label(auraPill, badgeText);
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
                Pawn selPawn = Compatibility.PerspectiveShiftCompat.SafeSelector?.SingleSelectedThing as Pawn;
                if (selPawn == null)
                    Compatibility.PerspectiveShiftCompat.TryGetActiveAvatarPawn(out selPawn);
                if (selPawn != null)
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
            if (Compatibility.PerspectiveShiftCompat.SafeSelector?.SingleSelectedThing is Pawn sel && HasGrimoireEligibility(sel))
                return SpiritHostActivities.GrimoireOwner(sel) ?? sel;
            if (Compatibility.PerspectiveShiftCompat.TryGetActiveAvatarPawn(out Pawn avatarPawn) && HasGrimoireEligibility(avatarPawn))
                return SpiritHostActivities.GrimoireOwner(avatarPawn) ?? avatarPawn;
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
