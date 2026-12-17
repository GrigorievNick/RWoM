using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Golems;
using Verse;
using Verse.Sound;

namespace TorannMagic.Alerts
{
    [HarmonyPatch(typeof(SoundStarter), nameof(SoundStarter.PlayOneShotOnCamera))]
    internal static class Patch_SoundStarter_PlayOneShotOnCamera_SpatialFallback
    {
        internal static bool HasOnCameraSubSound(SoundDef soundDef)
        {
            if (soundDef?.subSounds == null || soundDef.subSounds.Count == 0)
                return false;
            for (int i = 0; i < soundDef.subSounds.Count; i++)
            {
                SubSoundDef sub = soundDef.subSounds[i];
                if (sub != null && sub.onCamera)
                    return true;
            }
            return false;
        }

        internal static bool Prefix(SoundDef soundDef, Map onlyThisMap)
        {
            if (soundDef == null || soundDef.subSounds == null || soundDef.subSounds.Count == 0 || HasOnCameraSubSound(soundDef))
                return true;

            try
            {
                Map targetMap = onlyThisMap ?? (Current.Game != null ? Find.CurrentMap : null);
                if (targetMap?.info != null && Find.SoundRoot != null && (onlyThisMap == null || Find.CurrentMap == onlyThisMap))
                {
                    IntVec3 cell = Find.CameraDriver != null ? Find.CameraDriver.MapPosition : targetMap.Center;
                    if (!cell.InBounds(targetMap))
                        cell = targetMap.Center;
                    soundDef.PlayOneShot(new TargetInfo(cell, targetMap));
                }
            }
            catch
            {
                // Never allow a torn-down map or headless sound root to interrupt spell execution.
            }
            return false;
        }
    }

    public static class TMAlertHelpers
    {
        public static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : fallback;

        public static bool IsPlayerMap(Map map)
            => map != null && (map.IsPlayerHome || ColonyAtlas.GameComponent_ColonyAtlas.IsPlayerColonyOrGravshipMap(map));

        public static bool IsUndeadUpkeepCritical(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Dead) return false;
            if ((ModOptions.Settings.Instance?.undeadUpkeepMultiplier ?? 1f) <= 0f) return false;
            var comp = pawn.GetCompAbilityUserMagic();
            if (comp == null || !comp.IsMagicUser || comp.Mana == null) return false;
            if (comp.supportedUndead == null || comp.supportedUndead.Count == 0) return false;
            // When 100% of undead upkeep is currently covered by ambient Aether, personal mana dips do not risk undead collapse.
            if (comp.Mana.drainUndead <= 1e-6f && comp.Mana.drainUndeadAetherCovered > 1e-6f) return false;
            // Alert when mana is low (<18%) AND net recovery is negative (or critically drained <6%)
            return comp.Mana.CurLevel < 0.06f || (comp.Mana.CurLevel < 0.18f && comp.Mana.lastGainPct < -0.00001f);
        }

        public static bool IsGolemCritical(Pawn pawn)
        {
            if (pawn is not TMPawnGolem golem || golem.Destroyed || golem.Dead || golem.Faction != Faction.OfPlayerSilentFail)
                return false;
            float energyPct = golem.Golem?.Energy?.CurEnergyPercent ?? 1f;
            if (energyPct < 0.12f)
                return true;
            float healthPct = GolemComponentOrderPlanner.CalculateEffectiveGolemHealthSummary(
                golem,
                golem.Golem?.Upgrades,
                out int restorableMissingParts);
            return healthPct < 0.38f || restorableMissingParts > 0;
        }

        public static bool HasActionableClassMilestone(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Dead) return false;
            if (ClassProgressionFeature.Enabled && ClassIdentity.TryGetState(pawn, out var state) && state != null)
            {
                if (state.Disciplines != null)
                {
                    for (int i = 0; i < state.Disciplines.Count; i++)
                    {
                        var d = state.Disciplines[i];
                        if (d != null && CustomClassProgression.CanAdvanceStage(pawn, d))
                            return true;
                    }
                }
                if (ClassTomeQuestOffer.Candidate(pawn) != null && ClassTomeQuestOffer.Existing(pawn) == null)
                    return true;
                if (state.Find(SniperFoundation.Id)?.Stage == InitiationStage.Adept && SniperMastery.Ready(pawn))
                    return true;
                if (RangerMastery.Ready(pawn) || RangerAscension.Ready(pawn))
                    return true;
                if (BladeMastery.Ready(pawn) || BladeAscension.Ready(pawn))
                    return true;
                if (WandererLessons.Path(pawn)?.Lessons?.Remaining > 0)
                    return true;
            }

            var magic = pawn.GetCompAbilityUserMagic();
            if (magic != null && magic.IsMagicUser && (magic.MagicData?.MagicAbilityPoints ?? 0) >= 4)
                return true;
            var might = pawn.GetCompAbilityUserMight();
            if (might != null && might.IsMightUser && (might.MightData?.MightAbilityPoints ?? 0) >= 4)
                return true;
            return false;
        }
    }

    public class Alert_TMUndeadUpkeepDeficit : Alert
    {
        private readonly List<Thing> culprits = new List<Thing>();
        private int lastScanTick = -999;

        public Alert_TMUndeadUpkeepDeficit()
        {
            defaultPriority = AlertPriority.High;
        }

        private List<Thing> Scan()
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - lastScanTick < 120 && now >= lastScanTick)
            {
                culprits.RemoveAll(t => t == null || t.Destroyed);
                return culprits;
            }
            lastScanTick = now;
            culprits.Clear();
            var maps = Find.Maps;
            if (maps == null) return culprits;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.FreeColonistsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (TMAlertHelpers.IsUndeadUpkeepCritical(pawns[i]))
                        culprits.Add(pawns[i]);
                }
            }
            return culprits;
        }

        public override string GetLabel()
            => TMAlertHelpers.Tr("TM_Alert_UndeadUpkeep_Label", "Undead mana deficit");

        public override TaggedString GetExplanation()
            => TMAlertHelpers.Tr("TM_Alert_UndeadUpkeep_Desc",
                "One or more Necromancers or Liches have critically low mana while sustaining undead thralls. Unless mana recovery improves or thralls are dismissed, undead will collapse or trigger mana sickness.");

        public override AlertReport GetReport()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return AlertReport.Inactive;
                if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.showTacticalStatusAlerts)
                    return AlertReport.Inactive;
                var list = Scan();
                return list.Count > 0 ? AlertReport.CulpritsAre(list) : AlertReport.Inactive;
            }
            catch
            {
                return AlertReport.Inactive;
            }
        }
    }

    public class Alert_TMGolemCritical : Alert
    {
        private readonly List<Thing> culprits = new List<Thing>();
        private int lastScanTick = -999;

        public Alert_TMGolemCritical()
        {
            defaultPriority = AlertPriority.High;
        }

        private List<Thing> Scan()
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - lastScanTick < 120 && now >= lastScanTick)
            {
                culprits.RemoveAll(t => t == null || t.Destroyed);
                return culprits;
            }
            lastScanTick = now;
            culprits.Clear();
            var maps = Find.Maps;
            if (maps == null) return culprits;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.SpawnedPawnsInFaction(Faction.OfPlayerSilentFail);
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (TMAlertHelpers.IsGolemCritical(pawns[i]))
                        culprits.Add(pawns[i]);
                }
            }
            return culprits;
        }

        public override string GetLabel()
            => TMAlertHelpers.Tr("TM_Alert_GolemCritical_Label", "Golem critical condition");

        public override TaggedString GetExplanation()
            => TMAlertHelpers.Tr("TM_Alert_GolemCritical_Desc",
                "An active colony Golem is critically low on arcane energy, severely damaged, or missing structural parts. Return it to its Golem Workstation for charging and repair.");

        public override AlertReport GetReport()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return AlertReport.Inactive;
                if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.showTacticalStatusAlerts)
                    return AlertReport.Inactive;
                var list = Scan();
                return list.Count > 0 ? AlertReport.CulpritsAre(list) : AlertReport.Inactive;
            }
            catch
            {
                return AlertReport.Inactive;
            }
        }
    }

    public class Alert_TMClassMilestoneReady : Alert
    {
        private readonly List<Thing> culprits = new List<Thing>();
        private int lastScanTick = -999;

        public Alert_TMClassMilestoneReady()
        {
            defaultPriority = AlertPriority.Medium;
        }

        private List<Thing> Scan()
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - lastScanTick < 150 && now >= lastScanTick)
            {
                culprits.RemoveAll(t => t == null || t.Destroyed);
                return culprits;
            }
            lastScanTick = now;
            culprits.Clear();
            var maps = Find.Maps;
            if (maps == null) return culprits;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.FreeColonistsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (TMAlertHelpers.HasActionableClassMilestone(pawns[i]))
                        culprits.Add(pawns[i]);
                }
            }
            return culprits;
        }

        public override string GetLabel()
            => TMAlertHelpers.Tr("TM_Alert_ClassMilestone_Label", "Grimoire progression ready");

        public override TaggedString GetExplanation()
            => TMAlertHelpers.Tr("TM_Alert_ClassMilestone_Desc",
                "One or more colonists have completed a class trial, unlocked a stage advancement / tome offer, or accumulated 4+ unspent ability points in their Grimoire.");

        public override AlertReport GetReport()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return AlertReport.Inactive;
                if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.showGrimoireMilestoneAlert)
                    return AlertReport.Inactive;
                var list = Scan();
                return list.Count > 0 ? AlertReport.CulpritsAre(list) : AlertReport.Inactive;
            }
            catch
            {
                return AlertReport.Inactive;
            }
        }
    }

    public class Alert_TMArcaneHazardOrLowPortal : Alert
    {
        private readonly List<Thing> culprits = new List<Thing>();
        private int lastScanTick = -999;
        private bool hasRift;

        public Alert_TMArcaneHazardOrLowPortal()
        {
            defaultPriority = AlertPriority.High;
        }

        private List<Thing> Scan()
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - lastScanTick < 150 && now >= lastScanTick)
            {
                culprits.RemoveAll(t => t == null || t.Destroyed);
                return culprits;
            }
            lastScanTick = now;
            culprits.Clear();
            hasRift = false;
            var maps = Find.Maps;
            if (maps == null) return culprits;
            for (int m = 0; m < maps.Count; m++)
            {
                var map = maps[m];
                if (!TMAlertHelpers.IsPlayerMap(map) || map.listerBuildings == null) continue;

                var allHostile = map.listerThings?.AllThings;
                if (allHostile != null)
                {
                    for (int i = 0; i < allHostile.Count; i++)
                    {
                        if (allHostile[i] is Building_TMElementalRift rift && rift.Spawned && !rift.Destroyed)
                        {
                            hasRift = true;
                            culprits.Add(rift);
                        }
                    }
                }

                var colonistBldgs = map.listerBuildings.allBuildingsColonist;
                if (colonistBldgs != null)
                {
                    for (int i = 0; i < colonistBldgs.Count; i++)
                    {
                        if (colonistBldgs[i] is Building_TMPortal portal && portal.Spawned && portal.IsPaired && portal.ArcaneEnergyCur < 0.10f)
                            culprits.Add(portal);
                    }
                }
            }
            defaultPriority = hasRift ? AlertPriority.Critical : AlertPriority.Medium;
            return culprits;
        }

        public override string GetLabel()
            => hasRift
                ? TMAlertHelpers.Tr("TM_Alert_ElementalRift_Label", "Elemental Rift active!")
                : TMAlertHelpers.Tr("TM_Alert_LowPortal_Label", "Arcane Portal low charge");

        public override TaggedString GetExplanation()
            => hasRift
                ? TMAlertHelpers.Tr("TM_Alert_ElementalRift_Desc", "An unstable Elemental Rift is active on the map and will continue unleashing elemental assaults until destroyed.")
                : TMAlertHelpers.Tr("TM_Alert_LowPortal_Desc", "A paired Arcane Portal is below 10% arcane charge and may be unable to transport colonists until recharged by a mage.");

        public override AlertReport GetReport()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return AlertReport.Inactive;
                if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.showTacticalStatusAlerts)
                    return AlertReport.Inactive;
                var list = Scan();
                return list.Count > 0 ? AlertReport.CulpritsAre(list) : AlertReport.Inactive;
            }
            catch
            {
                return AlertReport.Inactive;
            }
        }
    }

    public class Alert_TMWorkshopUpdateAvailable : Alert
    {
        public AlertPriority ConfiguredPriority => defaultPriority;

        public Alert_TMWorkshopUpdateAvailable()
        {
            // Strictly informational priority (no loud threat sound / no stinger).
            defaultPriority = AlertPriority.Medium;
        }

        public override string GetLabel()
            => ModOptions.TM_WorkshopUpdateMonitor.Tr("TM_WorkshopUpdate_AlertLabel", "RWoM update available");

        public override TaggedString GetExplanation()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(ModOptions.TM_WorkshopUpdateMonitor.Tr(
                "TM_WorkshopUpdate_AlertDescHeader",
                "A newer Steam Workshop update is available for one or more active A RimWorld of Magic ecosystem mods:"));
            sb.AppendLine();

            var snapshot = ModOptions.TM_WorkshopUpdateMonitor.GetSnapshot();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var m = snapshot[i];
                if (!m.IsActive || !m.UpdateAvailable) continue;
                string curVer = !string.IsNullOrWhiteSpace(m.InstalledVersion) ? "v" + m.InstalledVersion : "1.7";
                sb.AppendLine($"• {m.DisplayName}: {curVer} → {m.EffectiveAvailableLabel}");
                if (m.Changelog != null && m.Changelog.Count > 0 && !string.IsNullOrWhiteSpace(m.Changelog[0].Note))
                {
                    sb.AppendLine($"  {m.Changelog[0].Note}");
                }
            }

            sb.AppendLine();
            sb.Append(ModOptions.TM_WorkshopUpdateMonitor.Tr(
                "TM_WorkshopUpdate_AlertDescFooter",
                "Click this alert to open the full changelog, view Steam Workshop Change Notes, or dismiss this notification."));
            return sb.ToString();
        }

        protected override void OnClick()
        {
            ModOptions.Window_TMWorkshopUpdates.Open();
        }

        public override AlertReport GetReport()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing)
                    return AlertReport.Inactive;
                if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.showWorkshopUpdateNotifications)
                    return AlertReport.Inactive;

                ModOptions.TM_WorkshopUpdateMonitor.NotifyPlayingCheck();
                return ModOptions.TM_WorkshopUpdateMonitor.HasActionableUpdate
                    ? AlertReport.Active
                    : AlertReport.Inactive;
            }
            catch
            {
                return AlertReport.Inactive;
            }
        }
    }
}
