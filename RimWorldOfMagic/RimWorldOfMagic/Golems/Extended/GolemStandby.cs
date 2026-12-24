using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using TorannMagic.Golems;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace TorannMagic.Golems.Extended
{
    // Golem def extension: golems of this kind start with "rest when idle" on and these settings
    public class GolemRestIdleDefaults : DefModExtension
    {
        public float threatRange = 0f;
        public bool followsMaster = true;
        public bool followsMasterDrafted = true;
    }

    // "Rest when idle": the golem sleeps in its workstation whenever nothing needs it, wakes when its golemancer
    // drafts or forms a caravan on its map (needs "follows master" + "only when drafted"; it then joins that
    // caravan) or an enemy is in its threat range, and goes back
    // to sleep after 10 s idle. Turning it on lowers the wake threshold to 10% (old value is put back when off).
    public class GolemStandbyState : GameComponent
    {
        public const int CheckTicks = 60;
        public static int IdleTicks => Mathf.RoundToInt(ModOptions.ExtendedSettings.Get.golemIdleSeconds * 60f);
        public const float IdleAwaken = 0.1f;
        // RoM's default, used when the old wake threshold was never recorded
        public const float RomDefaultAwaken = 1f;
        // a golem that left its drafted golemancer to recharge answers again this far above its rest level
        public const float RechargeMargin = 0.1f;

        private readonly HashSet<string> recharging = new HashSet<string>();
        private HashSet<string> on = new HashSet<string>();
        private HashSet<string> defaulted = new HashSet<string>();
        private Dictionary<string, float> savedAwaken = new Dictionary<string, float>();
        private readonly Dictionary<int, int> idleSince = new Dictionary<int, int>();
        private readonly HashSet<int> sentToRest = new HashSet<int>();
        private readonly List<Pawn> tmpGolems = new List<Pawn>();
        private readonly List<Pawn> beingCharged = new List<Pawn>();   // golems a charging sphere is waking up for

        public GolemStandbyState(Game game) { }

        public static GolemStandbyState Get() => Current.Game?.GetComponent<GolemStandbyState>();

        public bool IsOn(Pawn golem) => golem != null && on.Contains(golem.ThingID);

        public void Set(Pawn golem, bool value, CompGolem comp)
        {
            if (golem == null) return;
            if (value)
            {
                on.Add(golem.ThingID);
                ForceIdleAwaken(golem, comp);
            }
            else
            {
                on.Remove(golem.ThingID);
                RestoreAwaken(golem, comp);
            }
        }

        // Ghosts and spheres go to recharge even near a drafted golemancer. Without this the same draft would wake them again at once.
        public static void Notify_GoesToRecharge(Pawn golem, CompGolem comp)
        {
            if (MasterCalls(comp, golem.Map)) Get()?.recharging.Add(golem.ThingID);
        }

        // A forming caravan still calls it: it would be left behind
        private bool StillRecharging(Pawn golem, CompGolem comp, float energy)
        {
            if (!recharging.Contains(golem.ThingID)) return false;
            float rest = comp.energyPctShouldRest;
            // above 98% it would leave again at once, however full it is
            if (rest > 0.98f || energy < Mathf.Min(rest + RechargeMargin, 0.99f)) return MasterCaravanLord(comp.pawnMaster) == null;
            recharging.Remove(golem.ThingID);
            return false;
        }

        private void ForceIdleAwaken(Pawn golem, CompGolem comp)
        {
            if (golem == null || comp == null || comp.energyPctShouldAwaken <= IdleAwaken) return;
            if (!savedAwaken.ContainsKey(golem.ThingID)) savedAwaken[golem.ThingID] = comp.energyPctShouldAwaken;
            comp.energyPctShouldAwaken = IdleAwaken;
        }

        private void RestoreAwaken(Pawn golem, CompGolem comp)
        {
            try
            {
                if (golem == null) return;
                bool had = savedAwaken.TryGetValue(golem.ThingID, out float old);
                savedAwaken.Remove(golem.ThingID);
                if (comp == null || comp.energyPctShouldAwaken > IdleAwaken + 0.001f) return; // player already changed it
                comp.energyPctShouldAwaken = had ? old : RomDefaultAwaken;
            }
            catch (Exception e) { GolemLog.ErrorOnce("golem-standby-restore", "Restoring the golem's wake threshold failed; it stays at 10%.", e); }
        }

        // once per golem: apply GolemRestIdleDefaults from its def, if any
        private void ApplyDefaults(Pawn golem, CompGolem comp)
        {
            if (golem == null || comp == null || defaulted.Contains(golem.ThingID)) return;
            defaulted.Add(golem.ThingID);
            GolemRestIdleDefaults ext = golem.def.GetModExtension<GolemRestIdleDefaults>();
            if (ext == null || !ModOptions.ExtendedSettings.Get.golemRestIdleDefault) return;
            comp.threatRange = ext.threatRange;
            comp.followsMaster = ext.followsMaster;
            comp.followsMasterDrafted = ext.followsMasterDrafted;
            Set(golem, true, comp);
        }

        // the golemancer wants this golem awake; a charging sphere sleeps through a draft but not through a caravan
        public static bool MasterCalls(CompGolem comp, Map map)
        {
            if (comp == null || !comp.followsMaster || !comp.followsMasterDrafted) return false;
            Pawn m = comp.pawnMaster;
            if (m == null || m.Dead || !m.Spawned || m.Map != map) return false;
            return MasterCaravanLord(m) != null || (m.Drafted && !CompChargingSphere.IsRoaming(comp.parent as Pawn));
        }

        private static Lord MasterCaravanLord(Pawn m)
        {
            Lord l = m?.GetLord();
            return l?.LordJob is LordJob_FormAndSendCaravan ? l : null;
        }

        public override void GameComponentTick()
        {
            if (on.Count == 0 && Find.TickManager.TicksGame % 600 != 0) return; // still pick up new defaulted golems now and then
            if (Find.TickManager.TicksGame % CheckTicks != 0) return;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                try { CheckMap(maps[i]); }
                catch (Exception e) { GolemLog.ErrorOnce("golem-standby-map", "Golem rest-when-idle check failed; skipped.", e); }
            }
        }

        private void CheckMap(Map map)
        {
            int now = Find.TickManager.TicksGame;

            try { GolemCaravanWake.WarnDormantInCaravans(map); }
            catch (Exception e) { GolemLog.ErrorOnce("golem-caravan-dormant", "Checking forming caravans for dormant golems failed; no warning shown.", e); }

            beingCharged.Clear();
            foreach (Building_TMGolemBase ws in map.listerBuildings.AllBuildingsColonistOfClass<Building_TMGolemBase>())
            {
                Pawn target = ws.activating ? CompChargingSphere.Of(ws.GolemPawn)?.WakeTarget : null;
                if (target != null) beingCharged.Add(target);
            }

            // dormant golems: wake when called
            foreach (Building_TMGolemBase ws in map.listerBuildings.AllBuildingsColonistOfClass<Building_TMGolemBase>())
            {
                try
                {
                    Pawn g = ws.GolemPawn;
                    CompGolem comp = ws.GolemComp;
                    if (g == null || comp == null) continue;
                    ApplyDefaults(g, comp);
                    CompChargingSphere charging = CompChargingSphere.Of(g);
                    charging?.SyncRest(this, comp);
                    if (!IsOn(g)) continue;
                    ForceIdleAwaken(g, comp);
                    if (ws.activating) continue;
                    bool called = MasterCalls(comp, map);
                    if (!called && (charging == null || !charging.WantsToWake(ws, comp, map, beingCharged))) continue;
                    CompFlickable flick = ws.Flickable;
                    if (flick != null && !flick.SwitchIsOn) continue;
                    if (ws.GolemDef != null && ws.Energy != null && ws.Energy.StoredEnergyPct < ws.GolemDef.minimumEnergyPctToActivate) continue;
                    if (ws.Energy != null && StillRecharging(g, comp, ws.Energy.StoredEnergyPct)) continue;
                    if (!ws.CanActivate(out _)) continue;
                    charging?.Notify_Waking(called);
                    ws.activating = true;
                }
                catch (Exception e) { GolemLog.ErrorOnce("golem-standby-wake-" + ws.ThingID, "Golem rest-when-idle wake check failed for " + ws.LabelShort + "; skipped.", e); }
            }

            // awake golems: join the golemancer's caravan, or go to sleep when idle
            tmpGolems.Clear();
            List<Pawn> playerPawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < playerPawns.Count; i++)
            {
                if (playerPawns[i] is TMPawnGolem) tmpGolems.Add(playerPawns[i]);
            }
            for (int i = 0; i < tmpGolems.Count; i++)
            {
                Pawn p = tmpGolems[i];
                try
                {
                    CompGolem comp = p.TryGetComp<CompGolem>();
                    if (comp == null) continue;
                    ApplyDefaults(p, comp);
                    CompChargingSphere charging = CompChargingSphere.Of(p);
                    charging?.SyncRest(this, comp);
                    if (charging != null && comp.WaitsForEnergy) continue;
                    if (!IsOn(p)) { idleSince.Remove(p.thingIDNumber); continue; }

                    TryJoinCaravan(p, comp);

                    bool walkingToBed = charging != null && p.CurJobDef != null && p.CurJobDef == GolemRestSpot.RestJob;
                    if (StayUp(p, comp) || (charging != null && charging.Busy()))
                    {
                        idleSince.Remove(p.thingIDNumber);
                        if (sentToRest.Remove(p.thingIDNumber) && comp.shouldDespawn)
                        {
                            // called back while walking home: cancel the rest
                            comp.shouldDespawn = false;
                            comp.despawnNow = false;
                            if (p.CurJobDef == JobDefOf.Goto) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
                        }
                        else if (walkingToBed) p.jobs.EndCurrentJob(JobCondition.InterruptForced);
                        continue;
                    }
                    if (comp.shouldDespawn || walkingToBed) continue; // already heading to rest
                    if (charging != null && charging.Roams && charging.WokeItself)
                    {
                        GoRest(p, comp);
                        continue;
                    }
                    if (!idleSince.TryGetValue(p.thingIDNumber, out int since)) { idleSince[p.thingIDNumber] = now; continue; }
                    if (now - since < IdleTicks) continue;
                    idleSince.Remove(p.thingIDNumber);
                    GoRest(p, comp);
                }
                catch (Exception e) { GolemLog.ErrorOnce("golem-standby-" + p.ThingID, "Golem rest-when-idle failed for " + p.LabelShort + "; skipped.", e); }
            }
        }

        private static void TryJoinCaravan(Pawn p, CompGolem comp)
        {
            if (!comp.followsMaster || !comp.followsMasterDrafted || p.Downed || p.GetLord() != null) return;
            Lord l = MasterCaravanLord(comp.pawnMaster);
            if (l == null || comp.pawnMaster.Map != p.Map) return;
            CaravanFormingUtility.LateJoinFormingCaravan(p, l);
        }

        private static bool StayUp(Pawn p, CompGolem comp)
        {
            if (p.Drafted || p.Downed || p.IsBurning() || p.GetLord() != null) return true;
            if (p.CurJob != null && p.CurJob.playerForced) return true;
            if (MasterCalls(comp, p.Map)) return true;
            if (p.mindState != null && Find.TickManager.TicksGame - p.mindState.lastHarmTick < 300) return true;
            if (comp.threatRange > 0f)
            {
                if (comp.ActiveThreat != null) return true;
                Pawn enemy = TM_Calc.FindNearbyEnemy(p, Mathf.RoundToInt(comp.threatRange));
                if (enemy != null && comp.TargetIsValid(p, enemy)) return true;
            }
            return false;
        }

        public static void MarkSentToRest(Pawn p) => Get()?.sentToRest.Add(p.thingIDNumber);

        // walk back to the workstation and sleep there, or sleep where it stands; also used by GolemCaravanWake
        public static void GoRest(Pawn p, CompGolem comp)
        {
            Map map = p.Map;
            CompChargingSphere charging = CompChargingSphere.Of(p);
            if (charging != null && charging.Roams)
            {
                Job rest = charging.RestJob(comp);
                if (rest != null) p.jobs.StartJob(rest, JobCondition.InterruptForced);
                return;
            }
            MarkSentToRest(p);
            comp.shouldDespawn = true;
            if (comp.dormantMap == map && comp.dormantPosition.IsValid && comp.dormantPosition.InBounds(map)
                && comp.dormantPosition.Walkable(map) && comp.dormantPosition.Standable(map)
                && p.CanReach(comp.dormantPosition, PathEndMode.OnCell, Danger.Deadly))
            {
                Job go = JobMaker.MakeJob(JobDefOf.Goto, comp.dormantPosition);
                go.locomotionUrgency = LocomotionUrgency.Walk;
                p.jobs.StartJob(go, JobCondition.InterruptForced);
            }
            else
            {
                comp.despawnNow = true; // rest where it stands (e.g. on a caravan map)
                if (!map.IsPlayerHome)
                    Messages.Message("TM_GolemRestAway".Translate(p.LabelShort), new LookTargets(p.Position, map), MessageTypeDefOf.CautionInput, false);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref on, "golemRestIdle", LookMode.Value);
            Scribe_Collections.Look(ref defaulted, "golemRestIdleDefaulted", LookMode.Value);
            Scribe_Collections.Look(ref savedAwaken, "golemRestIdleSavedAwaken", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (on == null) on = new HashSet<string>();
                if (defaulted == null) defaulted = new HashSet<string>();
                if (savedAwaken == null) savedAwaken = new Dictionary<string, float>();
            }
        }
    }

    public static class GolemStandbyGizmos
    {
        private static Command_Toggle Make(Pawn golem, CompGolem comp)
        {
            var toggle = new Command_Toggle
            {
                defaultLabel = "TM_GolemRestIdle".Translate(),
                defaultDesc = "TM_GolemRestIdleDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/DraftOff", false) ?? BaseContent.BadTex,
                isActive = () => GolemStandbyState.Get()?.IsOn(golem) ?? false,
                toggleAction = () =>
                {
                    var s = GolemStandbyState.Get();
                    s?.Set(golem, !s.IsOn(golem), comp);
                },
            };
            if (CompChargingSphere.IsCharging(golem)) toggle.Disable("TM_ChargingSphereAlwaysRests".Translate());
            return toggle;
        }

        // TMPawnGolem.GetGizmos: energy bar first, rest-when-idle toggle last
        public static IEnumerable<Gizmo> AddPawnGizmos(TMPawnGolem golem, IEnumerable<Gizmo> gizmos)
        {
            try
            {
                if (golem == null || golem.Faction != Faction.OfPlayer) return gizmos;
                CompGolem comp = golem.TryGetComp<CompGolem>();
                if (comp == null || GolemStandbyState.Get() == null) return gizmos;
                IEnumerable<Gizmo> bar = ModOptions.ExtendedSettings.Get.golemEnergyGizmo ? new Gizmo[] { new Gizmo_GolemEnergy(comp) } : new Gizmo[0];
                if (CompChargingSphere.IsCharging(golem)) bar = bar.Concat(new Gizmo[] { new Gizmo_ChargeThreshold(CompChargingSphere.Of(golem)) });
                return bar.Concat(gizmos).Concat(new Gizmo[] { Make(golem, comp) });
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-standby-gizmo", "Rest-when-idle button failed; it is hidden.", e);
                return gizmos;
            }
        }

        // Building_TMGolemBase.GetGizmos: extra buttons for the dormant golem
        public static IEnumerable<Gizmo> AddWorkstationGizmos(Building_TMGolemBase ws)
        {
            try
            {
                if (ws == null || ws.Faction != Faction.OfPlayer) return Enumerable.Empty<Gizmo>();
                Pawn g = ws.GolemPawn;
                CompGolem comp = ws.GolemComp;
                if (g == null || comp == null || GolemStandbyState.Get() == null) return Enumerable.Empty<Gizmo>();
                if (CompChargingSphere.IsCharging(g)) return new Gizmo[] { new Gizmo_ChargeThreshold(CompChargingSphere.Of(g)), Make(g, comp) };
                return new Gizmo[] { Make(g, comp) };
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-standby-gizmo-ws", "Rest-when-idle button on the workstation failed; it is hidden.", e);
                return Enumerable.Empty<Gizmo>();
            }
        }
    }
}
