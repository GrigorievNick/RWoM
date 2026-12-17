using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
namespace TorannMagic
{
    public sealed class ScenPart_MageTowerStart : ScenPart
    {
        private bool completed;
        private Building_MageTowerStair entrance;
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref completed,"towerStartCompleted");Scribe_References.Look(ref entrance,"towerEntrance");}
        public override void PostGameStart()
        {
            if(completed)return;
            var init=Find.GameInitData;
            var crew=init?.startingAndOptionalPawns?.Take(init.startingPawnCount).ToList();
            if(crew==null||crew.Count==0||crew.Any(p=>!p.Spawned||p.Dead))throw new InvalidOperationException("Tower start needs the selected crew on the exterior map.");
            var map=crew[0].Map;
            if(entrance==null){
                var def=DefDatabase<ThingDef>.GetNamed("TM_MageTowerEntrance");
                var cell=GenRadial.RadialCellsAround(crew[0].Position,35,true).Where(c=>GenAdj.OccupiedRect(c,Rot4.North,def.size)
                    .All(x=>x.InBounds(map)&&x.Standable(map)&&x.GetEdifice(map)==null&&x.GetFirstPawn(map)==null)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(!cell.IsValid)throw new InvalidOperationException("No safe tower entrance location.");
                entrance=(Building_MageTowerStair)ThingMaker.MakeThing(def);entrance.SetFaction(Faction.OfPlayer);GenSpawn.Spawn(entrance,cell,map);
            }
            var home=entrance.GetOtherMap();
            var arrival=home.Center+new IntVec3(0,0,-13);
            foreach(var pawn in crew){pawn.DeSpawn();GenSpawn.Spawn(pawn,CellFinder.StandableCellNear(arrival,home,4),home);}
            completed=true;
            Current.Game.CurrentMap=home;
            CameraJumper.TryJump(crew[0]);
        }
    }
    public sealed class Building_TowerArchive : Building, IThingHolder
    {
        private bool read;
        public bool Read=>read;
        public Building_MageTowerStair OpenServicePassage()
        {
            if(!read||!Spawned)return null;
            return TowerPassage.Open(this,"TM_MageTowerServiceStair",Map.Center+new IntVec3(0,0,6),"TM_TowerServiceNoSpace");
        }
        private ThingOwner<Thing> contents;
        public Building_TowerArchive(){contents=new ThingOwner<Thing>(this);}
        public ThingOwner GetDirectlyHeldThings()=>contents;
        public void GetChildHolders(List<IThingHolder> holders)=>ThingOwnerUtility.AppendThingHoldersFromThings(holders,contents);
        public int CluesFound=>Map?.listerThings.AllThings.OfType<Building_TowerClue>().Count(c=>c.Completed)??0;
        public bool Ready=>CluesFound==3;
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref read,"archiveRead");Scribe_Deep.Look(ref contents,"archiveContents",this);}
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            if(read)yield return new Command_Action{defaultLabel="TM_TowerServiceOpen".Translate(),defaultDesc="TM_TowerServiceOpenDesc".Translate(),icon=def?.uiIcon??(UnityData.IsInMainThread?Verse.TexButton.IconBook:null),action=()=>{var stair=OpenServicePassage();if(stair!=null)CameraJumper.TryJumpAndSelect(stair);}};
            yield return new Command_Action{defaultLabel="TM_TowerRead".Translate(),defaultDesc="TM_TowerReadDesc".Translate(),icon=UnityData.IsInMainThread?Verse.TexButton.IconBook:def?.uiIcon,action=()=>{
                if(!Ready){Messages.Message("TM_TowerArchiveLocked".Translate(CluesFound),this,MessageTypeDefOf.RejectInput);return;}
                read=true;
                foreach(var item in contents.ToList())contents.TryDrop(item,Position,Map,ThingPlaceMode.Near,out _);
                Find.WindowStack.Add(new Dialog_MessageBox("TM_TowerArchiveText".Translate(),title:"TM_TowerArchiveTitle".Translate()));}};
        }
        public override string GetInspectString()=>base.GetInspectString()+"\n"+(Ready?(read?"TM_TowerArchiveRead":"TM_TowerArchiveUnread").Translate():"TM_TowerArchiveLocked".Translate(CluesFound));
    }
}
