using System;
using System.Collections.Generic;
using TorannMagic.FleshDevelopment;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Manages live switching between the remastered 128x128 "Vanilla + RWoM" ability icons (default)
    /// and the original "Old-style (Classic)" RWoM ability icons stored under Textures/UI_Classic/
    /// and legacy Spells/Other paths, with zero duplicate Texture2D warnings and zero restart required.
    /// </summary>
    public static class TMAbilityIconTheme
    {
        public static readonly Dictionary<string, string> ClassicPathOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "UI/tm_antiarmor", "Spells/InfernoCannonShot" },
            { "UI/tm_apothecaryantitoxin", "UI/health-capsule" },
            { "UI/tm_apothecarygoldenhour", "UI/health-capsule" },
            { "UI/tm_attraction", "UI/repulsion" },
            { "UI/tm_bladeart", "UI/bodytraining" },
            { "UI/tm_bladepassage", "UI/phased" },
            { "UI/tm_bladesevensteps", "UI/phased" },
            { "UI/tm_chi", "UI/ChiBurst" },
            { "UI/tm_combatdrugs", "UI/bloodgift" },
            { "UI/tm_commanderoperationaid", "UI/provisioner" },
            { "UI/tm_commanderoperationevac", "UI/MoveOut" },
            { "UI/tm_commanderrally", "UI/HoldTheLine" },
            { "UI/tm_commanderworkcrew", "UI/taskmaster" },
            { "UI/tm_cooler", "Other/cooler" },
            { "UI/tm_deathbolt", "Spells/deathbolt" },
            { "UI/tm_elemental_firebolt", "Spells/firebolt" },
            { "UI/tm_elemental_icebolt", "Spells/Icebolt" },
            { "UI/tm_eyeofthestorm", "Spells/eyeofthestorm" },
            { "UI/tm_facelessecho", "UI/mimic" },
            { "UI/tm_fireball", "Spells/fireball4" },
            { "UI/tm_firebolt", "Spells/firebolt" },
            { "UI/tm_frostray", "Spells/FrostRay" },
            { "UI/tm_gladiatormaneuver", "UI/sprint2" },
            { "UI/tm_gladiatorsweep", "UI/cleave" },
            { "UI/tm_icebolt", "Spells/Icebolt" },
            { "UI/tm_magelight", "Other/magelight" },
            { "UI/tm_magicmissile", "Spells/MagicMissile" },
            { "UI/tm_medicalsupply", "UI/bloodgift" },
            { "UI/tm_monkpalmseal", "UI/tigerstrike" },
            { "UI/tm_monksilentmeridian", "UI/ChiBurst" },
            { "UI/tm_powernode", "Other/energynode_1" },
            { "UI/tm_psionicbarrier_projected", "UI/psionicbarrier" },
            { "UI/tm_psionicblast", "Spells/psiblast" },
            { "UI/tm_psionickineticcrucible", "UI/psionicstorm" },
            { "UI/tm_rangerbreakthrough", "UI/arrowstorm" },
            { "UI/tm_rangersafetrail", "UI/rangertraining" },
            { "UI/tm_sentinel", "PawnKind/gargoyle_south" },
            { "UI/tm_sniperaimedshot", "UI/headshot" },
            { "UI/tm_sniperarmorfracture", "Spells/InfernoCannonShot" },
            { "UI/tm_snipersingleopening", "UI/headshot" },
            { "UI/tm_snowball", "Spells/Snowball" },
            { "UI/tm_spiritability_callwolf", "UI/spiritwolf" },
            { "UI/tm_spiritability_etherealmend", "UI/innerhealing" },
            { "UI/tm_spiritability_haunt", "UI/distortspirit" },
            { "UI/tm_spiritability_serenetouch", "UI/blankmind" },
            { "UI/tm_summonminion", "PawnKind/minion_south" },
            { "UI/tm_supersoldierfielddressing", "UI/firstaid" },
            { "UI/tm_teachmight", "UI/teachbook" },
            { "UI/tm_technoturret", "Other/TechnoTurret" },
            { "UI/tm_technoweapon", "Items/weapons/technoweapon" },
            { "UI/tm_weatheraurora", "UI/rayoflight" },
            { "UI/tm_weatherclearskies", "UI/whirlwind" },
            { "UI/tm_weathercoolfront", "UI/blizzard" },
            { "UI/tm_weatherdispersefallout", "UI/purify" },
            { "UI/tm_weatherfertilerain", "UI/rain" },
            { "UI/tm_weathersovereignsky", "UI/sunlight" },
            { "UI/tm_weatherwarmfront", "UI/sunfire" }
        };

        public static bool UseClassicIcons => Settings.Instance?.useClassicAbilityIcons == true;

        /// <summary>
        /// Computes the effective ContentFinder texture path for a base icon path under the requested theme.
        /// Pure string logic so headless unit tests can verify path resolution without a GPU texture database.
        /// </summary>
        public static string ResolveCandidateClassicPath(string basePath)
        {
            if (string.IsNullOrEmpty(basePath))
                return basePath;

            string candidate = ClassicPathOverrides.TryGetValue(basePath, out string mapped) ? mapped : basePath;
            if (candidate.StartsWith("UI/", StringComparison.Ordinal))
                return "UI_Classic/" + candidate.Substring(3);
            return candidate;
        }

        public static Texture2D GetUiTexture(string basePath, bool reportFailure = false)
        {
            if (string.IsNullOrEmpty(basePath))
                return BaseContent.BadTex;

            if (UseClassicIcons)
            {
                string classicPath = ResolveCandidateClassicPath(basePath);
                if (!string.IsNullOrEmpty(classicPath) && !string.Equals(classicPath, basePath, StringComparison.Ordinal))
                {
                    Texture2D classicTex = ContentFinder<Texture2D>.Get(classicPath, reportFailure: false);
                    if (classicTex != null && classicTex != BaseContent.BadTex)
                        return classicTex;
                }
            }

            return ContentFinder<Texture2D>.Get(basePath, reportFailure);
        }

        public static void SetUseClassicIcons(bool useClassic)
        {
            if (Settings.Instance == null)
                return;
            if (Settings.Instance.useClassicAbilityIcons == useClassic)
                return;

            Settings.Instance.useClassicAbilityIcons = useClassic;
            ApplyActiveTheme();
            Controller.Instance?.WriteSettings();
        }

        public static void ApplyActiveTheme()
        {
            // Headless unit test guard: skip GPU ContentFinder sweeps when Unity texture loading is unavailable.
            if (!UnityData.IsInMainThread)
                return;

            FleshGizmoPatches.ClearIconCache();

            // 1. Refresh all AbilityUser.AbilityDef (TMAbilityDef) uiIcon textures
            var abilityList = DefDatabase<AbilityUser.AbilityDef>.AllDefsListForReading;
            if (abilityList != null)
            {
                for (int i = 0; i < abilityList.Count; i++)
                {
                    var ab = abilityList[i];
                    if (ab == null || string.IsNullOrEmpty(ab.uiIconPath))
                        continue;
                    if (!ab.uiIconPath.StartsWith("UI/", StringComparison.Ordinal) && !ClassicPathOverrides.ContainsKey(ab.uiIconPath))
                        continue;

                    Texture2D resolved = GetUiTexture(ab.uiIconPath, reportFailure: false);
                    if (resolved != null && resolved != BaseContent.BadTex)
                        ab.uiIcon = resolved;
                }
            }

            // 2. Refresh all RimWorld.AbilityDef (TMBridgeAbilityDef & RWoM AbilityDefs) uiIcon textures
            var bridgeList = DefDatabase<RimWorld.AbilityDef>.AllDefsListForReading;
            if (bridgeList != null)
            {
                for (int i = 0; i < bridgeList.Count; i++)
                {
                    var br = bridgeList[i];
                    if (br == null || string.IsNullOrEmpty(br.iconPath))
                        continue;
                    if (br is not TMBridgeAbilityDef && !br.iconPath.StartsWith("UI/", StringComparison.Ordinal))
                        continue;

                    Texture2D resolved = GetUiTexture(br.iconPath, reportFailure: false);
                    if (resolved != null && resolved != BaseContent.BadTex)
                        br.uiIcon = resolved;
                }
            }

            // 3. Refresh TexButton static icons
            TexButton.RefreshTheme();

            // 4. Clear cached toggle gizmos on active map pawns so open Ability Bars update immediately
            if (Current.ProgramState == ProgramState.Playing && Current.Game?.Maps != null)
            {
                var maps = Current.Game.Maps;
                for (int m = 0; m < maps.Count; m++)
                {
                    var pawns = maps[m]?.mapPawns?.AllPawns;
                    if (pawns == null) continue;
                    for (int p = 0; p < pawns.Count; p++)
                    {
                        Pawn pawn = pawns[p];
                        if (pawn == null) continue;
                        pawn.GetCompAbilityUserMagic()?.ClearGizmoCommandCache();
                        pawn.GetCompAbilityUserMight()?.ClearGizmoCommandCache();
                    }
                }
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class TMAbilityIconThemeBootstrap
    {
        static TMAbilityIconThemeBootstrap()
        {
            TMAbilityIconTheme.ApplyActiveTheme();
            LongEventHandler.ExecuteWhenFinished(TMAbilityIconTheme.ApplyActiveTheme);
        }
    }
}
