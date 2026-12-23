using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using TorannMagic.Golems;
using Verse;
using Verse.AI.Group;

namespace TorannMagic.Golems.Extended
{
    // Form/Reform caravan wakes every sleeping golem on that map at once, so it shows in the caravan's pawn list.
    // Golems RoM won't activate (switched off, pending bills, low energy) stay asleep. Woken golems not taken
    // along go back to sleep when the window closes.
    public static class GolemCaravanWake
    {
        private static readonly MethodInfo InitMethod = AccessTools.Method(typeof(CompGolem), "Initialize");
        private static readonly FieldInfo InitializedField = AccessTools.Field(typeof(CompGolem), "initialized");
        private static readonly AccessTools.FieldRef<Dialog_FormCaravan, Map> MapRef = AccessTools.FieldRefAccess<Dialog_FormCaravan, Map>("map");
        private static readonly AccessTools.FieldRef<Dialog_EnterPortal, MapPortal> PortalRef = AccessTools.FieldRefAccess<Dialog_EnterPortal, MapPortal>("portal");
        // Track opened windows explicitly instead of relying on Window.thisWindowInstanceEverOpened (removed in RW 1.7.5041).
        private static readonly ConditionalWeakTable<Window, object> OpenedWindows = new ConditionalWeakTable<Window, object>();
        private static readonly object OpenedMarker = new object();

        private static readonly List<Pawn> woken = new List<Pawn>();
        private static readonly ConditionalWeakTable<Window, List<Pawn>> PortalWoken = new ConditionalWeakTable<Window, List<Pawn>>();
        private static readonly HashSet<string> warnedDormant = new HashSet<string>();

        // Dialog_FormCaravan.PostOpen prefix
        public static void PostOpen_Prefix(Dialog_FormCaravan __instance)
        {
            try
            {
                if (__instance == null || !ModOptions.ExtendedSettings.Get.golemCaravanWake) return;
                if (OpenedWindows.TryGetValue(__instance, out _)) return; // first open only, before the pawn list is built
                OpenedWindows.Add(__instance, OpenedMarker);
                Map map = MapRef(__instance);
                WakeAllForMap(map, woken, "TM_GolemCaravanWoke");
            }
            catch (Exception e) { GolemLog.ErrorOnce("caravan-wake", "Waking golems for the caravan failed; sleeping golems stay asleep.", e); }
        }

        // Dialog_EnterPortal.PostOpen prefix
        public static void PortalPostOpen_Prefix(Dialog_EnterPortal __instance)
        {
            try
            {
                if (__instance == null || OpenedWindows.TryGetValue(__instance, out _)) return; // first open only, before CalculateAndRecacheTransferables
                OpenedWindows.Add(__instance, OpenedMarker);
                MapPortal portal = PortalRef(__instance);
                Map map = portal?.Map;
                if (map == null) return;
                var list = new List<Pawn>();
                PortalWoken.Add(__instance, list);
                WakeAllForMap(map, list, "TM_GolemPortalWoke");
            }
            catch (Exception e) { GolemLog.ErrorOnce("portal-wake", "Waking golems for the portal failed; sleeping golems stay asleep.", e); }
        }

        private static void WakeAllForMap(Map map, List<Pawn> target, string messageKey)
        {
            if (map == null || InitMethod == null || InitializedField == null) return;
            target.Clear();
            foreach (Building_TMGolemBase ws in map.listerBuildings.AllBuildingsColonistOfClass<Building_TMGolemBase>().ToList())
            {
                if (!ws.Spawned) continue;
                try
                {
                    Pawn g = WakeNow(ws);
                    if (g != null) target.Add(g);
                }
                catch (Exception e) { GolemLog.ErrorOnce("caravan-wake-" + ws.ThingID, "Could not wake " + ws.LabelShort + "; it stays asleep.", e); }
            }
            if (target.Count > 0)
                Messages.Message(messageKey.Translate(target.Count), MessageTypeDefOf.NeutralEvent, false);
        }

        // wakes the golem now, skipping RoM's few-second activation
        private static Pawn WakeNow(Building_TMGolemBase ws)
        {
            if (ws.GolemPawn == null || ws.GolemComp == null || ws.GolemDef == null) return null;
            CompFlickable flick = ws.GetComp<CompFlickable>();
            if (flick != null && !flick.SwitchIsOn) return null;
            if (ws.Energy == null || ws.Energy.StoredEnergyPct < ws.GolemDef.minimumEnergyPctToActivate) return null;
            if (!ws.CanActivate(out _)) return null;

            ws.activating = false;
            Pawn g = ws.SpawnGolem();
            if (g == null || !g.Spawned) return null;
            CompGolem comp = g.TryGetComp<CompGolem>();
            if (comp != null && !(bool)InitializedField.GetValue(comp) && comp.InnerWorkstation != null)
            {
                InitMethod.Invoke(comp, null); // what RoM does on the golem's first tick: pull the workstation inside
                InitializedField.SetValue(comp, true);
            }
            return g;
        }

        // Dialog_FormCaravan.PostClose postfix
        public static void PostClose_Postfix()
        {
            RestUnselected(woken);
        }

        // Window.PostClose postfix (filtered to Dialog_EnterPortal, which does not override PostClose)
        public static void PortalPostClose_Postfix(Window __instance)
        {
            if (!(__instance is Dialog_EnterPortal)) return;
            if (!PortalWoken.TryGetValue(__instance, out List<Pawn> list)) return;
            PortalWoken.Remove(__instance);
            RestUnselected(list);
        }

        private static void RestUnselected(List<Pawn> list)
        {
            try
            {
                foreach (Pawn g in list)
                {
                    try
                    {
                        if (g == null || g.Dead || !g.Spawned || g.Downed || g.Drafted || g.GetLord() != null) continue; // left with or joined the caravan/portal
                        CompGolem comp = g.TryGetComp<CompGolem>();
                        if (comp == null || comp.shouldDespawn) continue;
                        GolemStandbyState.GoRest(g, comp);
                    }
                    catch (Exception e) { GolemLog.ErrorOnce("caravan-wake-rest-" + g?.ThingID, "Could not send a woken golem back to sleep; it stays awake.", e); }
                }
            }
            catch (Exception e) { GolemLog.ErrorOnce("caravan-wake-close", "Sending woken golems back to sleep failed.", e); }
            finally { list.Clear(); }
        }

        // A golem that goes dormant in a forming caravan is despawned and vanilla waits for it forever.
        // Only warn (once per golem per caravan); nothing is removed or forced.
        public static void WarnDormantInCaravans(Map map)
        {
            if (map?.lordManager?.lords == null) return;
            foreach (Lord lord in map.lordManager.lords)
            {
                if (!(lord?.LordJob is LordJob_FormAndSendCaravan) || lord.ownedPawns == null) continue;
                foreach (Pawn p in lord.ownedPawns)
                {
                    if (!(p is TMPawnGolem) || p.Spawned || p.Dead) continue;
                    var ws = p.ParentHolder as Building_TMGolemBase ?? (p.ParentHolder as ThingOwner)?.Owner as Building_TMGolemBase;
                    if (ws == null) continue;
                    if (!warnedDormant.Add(lord.loadID + ":" + p.thingIDNumber)) continue;
                    Messages.Message("TM_GolemCaravanWaitingDormant".Translate(p.LabelShort), new LookTargets(ws), MessageTypeDefOf.CautionInput, false);
                }
            }
        }
    }
}
