using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public sealed class ITab_Pawn_Flesh : ITab
    {
        private bool pendingDeselect;
        public ITab_Pawn_Flesh() { labelKey = "TM_Flesh_Title"; }
        public override bool IsVisible => FleshPresentation.ShowTab(SelPawn);
        public override void OnOpen() { base.OnOpen(); FleshPresentation.Open(SelPawn); pendingDeselect = true; }
        public override void TabUpdate()
        {
            base.TabUpdate();
            if (!pendingDeselect) return;
            pendingDeselect = false;
            if (MainButtonDefOf.Inspect.TabWindow is MainTabWindow_Inspect pane && pane.OpenTabType == GetType()) pane.OpenTabType = null;
        }
        protected override void FillTab() { }
    }
    [HarmonyPatch(typeof(Thing), nameof(Thing.GetInspectTabs))]
    public static class FleshInspectTabsPatch
    {
        private static int lastUpstreamTabErrorHash;

        internal static List<InspectTabBase> MaterializeTabsSafely(IEnumerable<InspectTabBase> source, Thing owner)
        {
            var safe = new List<InspectTabBase>();
            if (source == null) return safe;
            try
            {
                using IEnumerator<InspectTabBase> enumerator = source.GetEnumerator();
                while (true)
                {
                    InspectTabBase current;
                    try
                    {
                        if (!enumerator.MoveNext())
                            break;
                        current = enumerator.Current;
                    }
                    catch (Exception ex)
                    {
                        int sig = ((owner?.thingIDNumber ?? 0) * 397) ^ ex.GetType().GetHashCode() ^ (ex.Message?.GetHashCode() ?? 0);
                        if (sig != lastUpstreamTabErrorHash)
                        {
                            lastUpstreamTabErrorHash = sig;
                            Compatibility.TM_Log.Error("InspectTabs",
                                $"[TM] Upstream Thing.GetInspectTabs iterator faulted on {owner?.LabelShort ?? "null"} after {safe.Count} tab(s); salvaging Bio/Health tabs: {ex}",
                                ex);
                        }
                        break;
                    }
                    if (current != null)
                        safe.Add(current);
                }
            }
            catch (Exception ex)
            {
                int sig = ((owner?.thingIDNumber ?? 0) * 397) ^ ex.GetType().GetHashCode();
                if (sig != lastUpstreamTabErrorHash)
                {
                    lastUpstreamTabErrorHash = sig;
                    Compatibility.TM_Log.Error("InspectTabs",
                        $"[TM] Upstream Thing.GetInspectTabs GetEnumerator faulted on {owner?.LabelShort ?? "null"}: {ex}",
                        ex);
                }
            }
            return safe;
        }

        public static void Postfix(Thing __instance, ref IEnumerable<InspectTabBase> __result)
        {
            if (!(__instance is Pawn pawn)) return;
            // If __result is already a concrete IList (vanilla def.inspectorTabsResolved), avoid reallocating unless needed;
            // if a mod wrapped it in a lazy iterator, materialize element-by-element so any upstream throw cannot break Bio/Health tabs.
            bool wantsFleshTab = !pawn.Destroyed && FleshPresentation.ShowTab(pawn);
            if (__result is IList<InspectTabBase> concreteList)
            {
                if (!wantsFleshTab) return;
                var copy = new List<InspectTabBase>(concreteList.Count + 1);
                for (int i = 0; i < concreteList.Count; i++)
                {
                    if (concreteList[i] != null)
                        copy.Add(concreteList[i]);
                }
                if (!copy.Any(tab => tab is ITab_Pawn_Flesh))
                    copy.Add(InspectTabManager.GetSharedInstance(typeof(ITab_Pawn_Flesh)));
                __result = copy;
                return;
            }

            List<InspectTabBase> tabs = MaterializeTabsSafely(__result, pawn);
            if (wantsFleshTab && !tabs.Any(tab => tab is ITab_Pawn_Flesh))
                tabs.Add(InspectTabManager.GetSharedInstance(typeof(ITab_Pawn_Flesh)));
            __result = tabs;
        }
    }
}
