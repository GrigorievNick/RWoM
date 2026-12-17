using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
namespace TorannMagic
{
    public sealed class Building_TowerSunEngine : Building
    {
        private List<Plant> roots=new List<Plant>();
        private bool rootsInitialized;
        private float work;
        public const float RequiredWork=2400f;
        public bool Restored=>work>=RequiredWork;
        public float Progress=>work/RequiredWork;
        public int RemainingRoots=>roots?.Count(p=>p!=null&&!p.Destroyed)??0;
        public bool CanRestore=>rootsInitialized&&RemainingRoots==0;
        public void InitializeRoots(List<Plant> value){if(rootsInitialized)return;roots=value;rootsInitialized=true;}
        public bool Restore(float amount)
        {
            if(Restored||!CanRestore||float.IsNaN(amount)||float.IsInfinity(amount)||amount<=0)return false;
            work=Math.Min(RequiredWork,work+amount);
            if(!Restored)return false;
            if(Spawned)foreach(var lamp in Map.listerThings.AllThings.OfType<Building_TowerGrowLamp>())lamp.GetComp<CompGlower>()?.UpdateLit(Map);
            return true;
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref work,"towerSunWork");Scribe_Values.Look(ref rootsInitialized,"towerRootsInitialized");Scribe_Collections.Look(ref roots,"towerRoots",LookMode.Reference);}
        public override string GetInspectString()=>base.GetInspectString()+"\n"+(Restored?"TM_TowerSunRestored".Translate():"TM_TowerSunStatus".Translate(RemainingRoots,Progress.ToStringPercent()));
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            yield return new Command_Action{defaultLabel=(Restored?"TM_TowerSunRead":"TM_TowerSunRepair").Translate(),defaultDesc="TM_TowerSunRepairDesc".Translate(),icon=def?.uiIcon??(UnityData.IsInMainThread?Verse.TexButton.IconBook:null),action=()=>{
                if(Restored){Find.WindowStack.Add(new Dialog_MessageBox("TM_TowerSunStory".Translate()));return;}
                if(!CanRestore){Messages.Message("TM_TowerRootsRemain".Translate(RemainingRoots),this,MessageTypeDefOf.RejectInput);return;}
                TowerWork.Assign(this,"TM_RestoreTowerSun");
            }};
        }
    }
    public sealed class Building_TowerGrowLamp : Building, IThingGlower
    {
        public bool ShouldBeLitNow()=>Spawned&&Map.listerThings.AllThings.OfType<Building_TowerSunEngine>().Any(s=>s.Restored);
    }
    public sealed class JobDriver_RestoreTowerSun : JobDriver
    {
        private Building_TowerSunEngine Source=>job.targetA.Thing as Building_TowerSunEngine;
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            var toil=ToilMaker.MakeToil("RestoreTowerSun");toil.defaultCompleteMode=ToilCompleteMode.Never;
            toil.tickIntervalAction=delta=>{
                if(Source==null||!Source.CanRestore){EndJobWith(JobCondition.Incompletable);return;}
                if(Source.Restored){ReadyForNextToil();return;}
                if(Source.Restore(delta)){
                    Find.LetterStack.ReceiveLetter("TM_TowerSunRestored".Translate(),"TM_TowerSunStory".Translate(),LetterDefOf.PositiveEvent,Source);ReadyForNextToil();
                }
            };
            toil.WithProgressBar(TargetIndex.A,()=>Source?.Progress??0);toil.FailOnCannotTouch(TargetIndex.A,PathEndMode.Touch);yield return toil;
        }
    }
}
