using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using Verse.AI;
using RimWorld;
using UnityEngine;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public static class GolemUtility
    {
        public static FloatMenuOption GotoLocationOption(IntVec3 clickCell, Pawn pawn, bool suppressAutoTakeableGoto)
        {
            if (suppressAutoTakeableGoto)
            {
                return null;
            }
            IntVec3 curLoc = CellFinder.StandableCellNear(clickCell, pawn.Map, 2.9f);
            if (curLoc.IsValid && curLoc != pawn.Position)
            {
                if (!pawn.CanReach(curLoc, PathEndMode.OnCell, Danger.Deadly))
                {
                    return new FloatMenuOption("CannotGoNoPath".Translate(), null);
                }
                Action action = delegate
                {
                    FloatMenuOptionProvider_DraftedMove.PawnGotoAction(clickCell, pawn, RCellFinder.BestOrderedGotoDestNear(curLoc, pawn));
                    //FloatMenuMakerMap.PawnGotoAction(clickCell, pawn, RCellFinder.BestOrderedGotoDestNear(curLoc, pawn));
                };
                return new FloatMenuOption("GoHere".Translate(), action, MenuOptionPriority.GoHere)
                {
                    autoTakeable = true,
                    autoTakeablePriority = 10f
                };
            }
            return null;
        }

        public static void MasterButton(Rect inRect, string masterName, CompGolem cg)
        {
            if (cg != null)
            {
                if (Widgets.ButtonText(inRect, masterName))
                {
                    var list = MasterOptions(cg);
                    Find.WindowStack.Add(new FloatMenu(list));
                }
                TooltipHandler.TipRegion(inRect, "TM_GolemMasterDesc".Translate());
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void AssignMaster(Thing golemOwner, Pawn master)
        {
            var golem = golemOwner?.TryGetComp<CompGolem>();
            if (golem == null) return;
            if (master == null)
            {
                golem.pawnMaster = null;
                return;
            }
            var faction = golemOwner.Faction ?? golem.PawnGolem?.Faction;
            if (faction != null && TM_Calc.GolemancersInFaction(faction).Contains(master))
                golem.pawnMaster = master;
        }

        internal static List<FloatMenuOption> MasterOptions(CompGolem golem)
        {
            var ownerThing = golem.parent;
            var faction = ownerThing?.Faction ?? golem.PawnGolem?.Faction;
            var list = new List<FloatMenuOption> { new FloatMenuOption("None".Translate(), () => AssignMaster(ownerThing, null)) };
            foreach (var master in TM_Calc.GolemancersInFaction(faction))
            {
                if (master == golem.pawnMaster) continue;
                var captured = master;
                var body = ClassProgression.GolemancerLifecycle.MasterBody(captured);
                string label = body == captured ? captured.LabelShortCap.ToString() : $"{captured.LabelShortCap} ({body.LabelShortCap})";
                list.Add(new FloatMenuOption(label, () => AssignMaster(ownerThing, captured)));
            }
            return list;
        }
    }
}
