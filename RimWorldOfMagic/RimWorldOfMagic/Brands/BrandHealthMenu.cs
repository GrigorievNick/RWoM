using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Brands
{
    // Health › Overview: right-click a brand line to dispel it. The prefix remembers where the row starts,
    // the postfix handles right-click on the drawn row and adds a hint. Left-click is left to vanilla.
    [HarmonyPatch(typeof(HealthCardUtility), "DrawHediffRow")]
    public static class BrandHealthMenu
    {
        private const int TipId = 918273;

        public static void Prefix(ref float curY, out float __state)
        {
            __state = curY;
        }

        public static void Postfix(Rect rect, Pawn pawn, IEnumerable<Hediff> diffs, ref float curY, float __state)
        {
            try
            {
                if (pawn == null || diffs == null || curY <= __state)
                {
                    return;
                }
                bool hasBrand = false;
                foreach (Hediff h in diffs)
                {
                    if (h != null && BrandOps.IsBrandHediffDef(h.def))
                    {
                        hasBrand = true;
                        break;
                    }
                }
                if (!hasBrand)
                {
                    return;
                }

                Rect row = new Rect(rect.x, __state, rect.width, curY - __state);
                TooltipHandler.TipRegion(row, new TipSignal("TM_BrandRightClickTip".Translate(), TipId + (int)__state));
                Event ev = Event.current;
                if (ev.type != EventType.MouseDown || ev.button != 1 || !Mouse.IsOver(row))
                {
                    return;
                }

                var options = new List<FloatMenuOption>();
                foreach (Hediff h in diffs)
                {
                    if (h == null || !BrandOps.IsBrandHediffDef(h.def)) continue;
                    Pawn brander = h.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn;
                    bool mine = pawn.Faction == Faction.OfPlayer || brander == null || brander.Faction == Faction.OfPlayer;
                    string label = brander != null
                        ? "TM_BrandDispelMenu".Translate(BrandOps.BrandLabel(h.def), brander.LabelShort).ToString()
                        : "TM_BrandDispelMenuNoBrander".Translate(BrandOps.BrandLabel(h.def)).ToString();
                    if (!mine)
                    {
                        options.Add(new FloatMenuOption(label + " (" + "TM_BrandDispelNotYours".Translate() + ")", null));
                        continue;
                    }
                    HediffDef def = h.def;
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        try
                        {
                            BrandOps.Dispel(brander, pawn, def);
                        }
                        catch (Exception e)
                        {
                            BrandOps.ErrorOnce("health-brand-dispel", "Dispel from the Health tab failed; skipped.", e);
                        }
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(options));
                ev.Use();
            }
            catch (Exception e)
            {
                BrandOps.ErrorOnce("health-brand-menu", "Brand right-click on the Health tab failed.", e);
            }
        }
    }
}
