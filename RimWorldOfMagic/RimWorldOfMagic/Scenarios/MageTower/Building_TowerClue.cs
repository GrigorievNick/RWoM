using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
namespace TorannMagic
{
    internal static class TowerWork
    {
        public static void Assign(Thing target,string job)
        {
            var choices=target.Map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Downed&&p.CanReach(target,PathEndMode.Touch,Danger.Some))
                .Select(p=>new FloatMenuOption(p.LabelShortCap,()=>p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(job),target)))).ToList();
            if(choices.Count==0)Messages.Message("TM_TowerNoWorker".Translate(),MessageTypeDefOf.RejectInput,false);
            else Find.WindowStack.Add(new FloatMenu(choices));
        }
    }
    public sealed class Building_TowerClue : Building
    {
        private float work;
        public bool Completed=>work>=600;
        public float Progress=>work/600f;
        public bool CanStudy=>def?.defName!="TM_TowerKitchenLedger"||(Spawned&&!Map.mapPawns.AllPawnsSpawned.Any(p=>p.kindDef.defName=="TM_TowerServitorKind"&&!p.Dead&&!p.Downed&&p.HostileTo(Faction.OfPlayer)));
        public bool Study(float amount)
        {
            if(!CanStudy||Completed||float.IsNaN(amount)||float.IsInfinity(amount)||amount<=0)return false;
            work=Math.Min(600,work+amount);return Completed;
        }
        public string TextKey=>def.defName=="TM_TowerKitchenLedger"?"TM_TowerKitchenStory":def.defName=="TM_TowerBurntCatalogue"?"TM_TowerClue1":def.defName=="TM_TowerScatteredNotes"?"TM_TowerClue2":"TM_TowerClue3";
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref work,"towerSearchWork");}
        public override string GetInspectString()=>base.GetInspectString()+"\n"+(Completed?"TM_TowerClueDone".Translate():"TM_TowerSearchProgress".Translate(Progress.ToStringPercent()));
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            yield return new Command_Action{defaultLabel=(Completed?"TM_TowerReread":"TM_TowerSearch").Translate(),defaultDesc="TM_TowerSearchDesc".Translate(),icon=def?.uiIcon??(UnityData.IsInMainThread?Verse.TexButton.IconBook:null),action=()=>{
                if(!CanStudy){Messages.Message("TM_TowerServiceUnsafe".Translate(),this,MessageTypeDefOf.RejectInput);return;}
                if(Completed)Find.WindowStack.Add(new Dialog_MessageBox(TextKey.Translate()));
                else TowerWork.Assign(this,"TM_SearchTowerClue");
            }};
        }
    }
    public sealed class JobDriver_SearchTowerClue : JobDriver
    {
        private Building_TowerClue Clue=>job.targetA.Thing as Building_TowerClue;
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            var search=ToilMaker.MakeToil("SearchTowerClue");search.defaultCompleteMode=ToilCompleteMode.Never;
            search.tickIntervalAction=delta=>{
                if(Clue==null){EndJobWith(JobCondition.Incompletable);return;}
                if(!Clue.CanStudy){EndJobWith(JobCondition.Incompletable);return;}
                if(Clue.Completed){ReadyForNextToil();return;}
                if(Clue.Study(delta)){
                    Find.LetterStack.ReceiveLetter("TM_TowerTraceFound".Translate(),Clue.TextKey.Translate(),LetterDefOf.NeutralEvent,Clue);
                    ReadyForNextToil();
                }
            };
            search.WithProgressBar(TargetIndex.A,()=>Clue?.Progress??0);search.FailOnCannotTouch(TargetIndex.A,PathEndMode.Touch);yield return search;
        }
    }
}
