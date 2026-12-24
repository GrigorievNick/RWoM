using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using RimWorld;
using UnityEngine;
using TorannMagic.Golems;

namespace TorannMagic.Golems
{
    public class MainTabWindow_Golems : MainTabWindow
    {
        List<TMPawnGolem> glist = new List<TMPawnGolem>();
        List<Building_TMGolemBase> blist = new List<Building_TMGolemBase>();
        List<Pawn> allGolems = new List<Pawn>();

        protected PawnTableDef PawnTableDef => TorannMagicDefOf.TM_Golems;
        private PawnTable table;
        private PawnTable workTable;
        private PawnTable settingsTable;
        // The tab used last, until the game is closed
        private static bool showWork = true;
        private readonly List<TabRecord> tabs = new List<TabRecord>();
        private const int MinWorkWidth = 420;

        protected virtual float ExtraBottomSpace => 53f;
        protected virtual float ExtraTopSpace => TabDrawer.TabHeight + 8f;

        public override Vector2 RequestedTabSize
        {
            get
            {
                if (table == null)
                {
                    return Vector2.zero;
                }
                return new Vector2(table.Size.x + Margin * 2f, table.Size.y + ExtraBottomSpace + ExtraTopSpace + Margin * 2f);
            }
        }

        protected virtual IEnumerable<Pawn> Pawns
        {
            get
            {
                allGolems.Clear();
                foreach (TMPawnGolem pg in GolemPawns)
                {
                    allGolems.Add(pg);
                }
                foreach (Building_TMGolemBase bg in GolemBuildings)
                {
                    allGolems.Add(bg.GolemPawn);
                }
                return allGolems;
            }
        }

        protected virtual List<TMPawnGolem> GolemPawns
        {
            get
            {
                glist.Clear();
                IReadOnlyList<Pawn> tmpList = Find.CurrentMap.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < tmpList.Count; i++)
                {
                    Pawn p = tmpList[i];
                    if (p is TMPawnGolem pg && TM_Calc.IsGolem(p))
                    {
                        glist.Add(pg);
                    }
                }
                return glist;
            }
        }

        protected virtual List<Building_TMGolemBase> GolemBuildings
        {
            get
            {
                blist.Clear();
                foreach (Building_TMGolemBase bg in Find.CurrentMap.listerBuildings.AllBuildingsColonistOfClass<Building_TMGolemBase>())
                {
                    if (TM_Calc.IsGolemBuilding(bg))
                    {
                        blist.Add(bg);
                    }
                }
                return blist;
            }
        }

        public override void PostOpen()
        {
            base.PostOpen();
            if (tabs.Count == 0)
            {
                tabs.Add(new TabRecord("TM_GolemTabWork".Translate(), () => ShowTab(true), () => showWork));
                tabs.Add(new TabRecord("TM_GolemTabSettings".Translate(), () => ShowTab(false), () => !showWork));
            }
            RefreshWork();
            ShowTab(showWork);
        }

        private void ShowTab(bool work)
        {
            showWork = work;
            if (work)
            {
                table = workTable ?? (workTable = CreateTable(true));
            }
            else
            {
                table = settingsTable ?? (settingsTable = CreateTable(false));
            }
            SetDirty();
        }

        public override void DoWindowContents(Rect rect)
        {
            Rect body = rect;
            body.yMin += TabDrawer.TabHeight;
            Widgets.DrawMenuSection(body);
            TabDrawer.DrawTabs(body, tabs);
            try
            {
                table.PawnTableOnGUI(new Vector2(rect.x, rect.y + ExtraTopSpace));
            }
            catch
            {
                SetDirty();
            }
        }

        // Not every frame: creates the work settings of golems that were never awake and adds newly unlocked work
        private void RefreshWork()
        {
            List<Pawn> golems = Pawns.ToList();
            foreach (Pawn pawn in golems)
            {
                if (!(pawn is TMPawnGolem golem) || golem.Faction != Faction.OfPlayer) continue;
                try
                {
                    golem.RefreshWork();
                }
                catch (Exception e)
                {
                    Extended.GolemLog.ErrorOnce("window-work", "Could not read the work of " + golem.LabelShort + " for the Golems window.", e);
                }
            }
            PawnColumnWorker_GolemWork.Refresh(PawnTableDef.columns, golems);
        }

        public void Notify_PawnsChanged()
        {
            RefreshWork();
            SetDirty();
        }

        public override void Notify_ResolutionChanged()
        {
            workTable = null;
            settingsTable = null;
            table = CreateTable(showWork);
            if (showWork)
            {
                workTable = table;
            }
            else
            {
                settingsTable = table;
            }
            base.Notify_ResolutionChanged();
        }

        // Both tabs are made from the columns of TM_Golems, so that columns added to it by others are shown too.
        // Name, grimoire button and energy are on both.
        public static List<PawnColumnDef> TabColumns(List<PawnColumnDef> columns, bool work)
        {
            if (!work) return columns.Where(c => !IsWork(c)).ToList();
            var result = new List<PawnColumnDef>();
            for (int i = 0; i < columns.Count; i++)
            {
                PawnColumnDef column = columns[i];
                bool shared = column.defName == "Label" || column.defName == "TM_GolemGrimoire" || column.defName == "TM_GolemNeeds";
                if (!shared && !IsWork(column) && column.defName != "RemainingSpace") continue;
                result.Add(column);
                // with the gap that follows it
                if (shared && i + 1 < columns.Count && columns[i + 1].defName.StartsWith("Gap", StringComparison.Ordinal)) result.Add(columns[i + 1]);
            }
            return result;
        }

        private static bool IsWork(PawnColumnDef column)
        {
            return typeof(PawnColumnWorker_GolemWork).IsAssignableFrom(column.workerClass);
        }

        private PawnTable CreateTable(bool work)
        {
            var tab = new PawnTableDef
            {
                defName = PawnTableDef.defName + (work ? "_Work" : "_Settings"),
                workerClass = PawnTableDef.workerClass,
                columns = TabColumns(PawnTableDef.columns, work),
                minWidth = work ? Mathf.Min(MinWorkWidth, PawnTableDef.minWidth) : PawnTableDef.minWidth
            };
            return (PawnTable)Activator.CreateInstance(tab.workerClass, tab, (Func<IEnumerable<Pawn>>)(() => Pawns), UI.screenWidth - (int)(Margin * 2f), (int)((float)(UI.screenHeight - 35) - ExtraBottomSpace - ExtraTopSpace - Margin * 2f));
        }

        protected void SetDirty()
        {
            table.SetDirty();
            SetInitialSizeAndPosition();
        }
    }
}
