using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.Golems
{
    // A column of the pawns' Work tab for golems: blank where the golem does not have the work
    public class PawnColumnWorker_GolemWork : PawnColumnWorker_WorkPriority
    {
        private bool used;

        public override bool VisibleCurrently => used;

        public static bool HasWork(Pawn pawn, WorkTypeDef work)
        {
            return pawn is TMPawnGolem golem && golem.Faction != null && golem.Faction.IsPlayer && golem.HasWork(work);
        }

        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            if (HasWork(pawn, def.workType)) base.DoCell(rect, pawn, table);
        }

        public override int Compare(Pawn a, Pawn b)
        {
            return SortValue(a).CompareTo(SortValue(b));
        }

        private float SortValue(Pawn pawn)
        {
            return HasWork(pawn, def.workType) ? pawn.skills.AverageOfRelevantSkillsFor(def.workType) : -1f;
        }

        // Vanilla's shift-click would also set the work of golems that do not have it
        protected override void HeaderClicked(Rect headerRect, PawnTable table)
        {
            if (!Event.current.shift)
            {
                base.HeaderClicked(headerRect, table);
                return;
            }
            int button = Event.current.button;
            if (button != 0 && button != 1) return;
            bool manual = Find.PlaySettings.useWorkPriorities;
            ChangeAll(table.PawnsListForReading, def.workType, button == 0, manual);
            SoundDef sound = manual ? SoundDefOf.DragSlider : button == 0 ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff;
            sound.PlayOneShotOnCamera();
        }

        // Same steps as vanilla: 4, 3, 2, 1, off and round again, or on and off without manual priorities
        public static void ChangeAll(List<Pawn> pawns, WorkTypeDef work, bool raise, bool manual)
        {
            for (int i = 0; i < pawns.Count; i++)
            {
                if (!HasWork(pawns[i], work) || pawns[i].WorkTypeIsDisabled(work)) continue;
                int old = pawns[i].workSettings.GetPriority(work);
                int priority;
                if (manual) priority = raise ? (old + 4) % 5 : (old + 1) % 5;
                else if (raise) priority = old > 0 ? old : 3;
                else priority = 0;
                if (priority != old) pawns[i].workSettings.SetPriority(work, priority);
            }
        }

        // One column per work type that any golem type can do, in the order of the Work tab
        public static List<PawnColumnDef> MakeColumns(IEnumerable<TM_GolemDef> golems)
        {
            return golems.Where(g => g.golemWorkTypes != null).SelectMany(g => g.golemWorkTypes)
                .Select(x => x.workTypeDef).Where(w => w != null && w.visible).Distinct()
                .OrderByDescending(w => w.naturalPriority).Select(MakeColumn).ToList();
        }

        private static PawnColumnDef MakeColumn(WorkTypeDef work)
        {
            return new PawnColumnDef
            {
                defName = "TM_GolemWork_" + work.defName,
                workType = work,
                workerClass = typeof(PawnColumnWorker_GolemWork),
                sortable = true
            };
        }

        // Not added to the DefDatabase, so that no other window or mod offers these columns
        public static void AddColumns()
        {
            List<PawnColumnDef> columns = TorannMagicDefOf.TM_Golems.columns;
            int index = columns.FindIndex(c => c.defName == "AllowedArea");
            columns.InsertRange(index < 0 ? columns.Count : index, MakeColumns(DefDatabase<TM_GolemDef>.AllDefs));
        }

        // Shows only the work that these golems have. Neighbouring headers alternate their height, as in the Work tab.
        public static void Refresh(List<PawnColumnDef> columns, List<Pawn> pawns)
        {
            bool down = false;
            for (int i = 0; i < columns.Count; i++)
            {
                PawnColumnDef column = columns[i];
                if (!(column.Worker is PawnColumnWorker_GolemWork worker)) continue;
                worker.used = pawns.Any(p => HasWork(p, column.workType));
                if (!worker.used) continue;
                column.moveWorkTypeLabelDown = down;
                down = !down;
            }
        }
    }
}
