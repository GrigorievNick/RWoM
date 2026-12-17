using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
namespace TorannMagic
{
    public sealed class Building_MageTowerStair : MapPortal
    {
        private float studyWork;
        public const float RequiredWork = 2500f;
        public bool Unlocked => def?.defName == "TM_MageTowerEntrance" || def?.defName == "TM_MageTowerServiceStair" || studyWork >= RequiredWork;
        public float Progress => studyWork / RequiredWork;
        public bool Study(float amount)
        {
            if(Unlocked || float.IsNaN(amount) || float.IsInfinity(amount) || amount<=0)return false;
            studyWork=Math.Min(RequiredWork,studyWork+amount);
            return Unlocked;
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref studyWork,"towerSealWork");}
        public override string EnterString => "TM_TowerEnter".Translate();
        public override void OnEntered(Pawn pawn)
        {
            bool first=!beenEntered;base.OnEntered(pawn);
            if(first&&def.defName=="TM_MageTowerLibraryStair")Find.LetterStack.ReceiveLetter("TM_TowerLibraryDiscovered".Translate(),"TM_TowerLibraryObjective".Translate(),LetterDefOf.NeutralEvent,exit);
            if(first&&def.defName=="TM_MageTowerServiceStair")Find.LetterStack.ReceiveLetter("TM_TowerServiceTitle".Translate(),"TM_TowerServiceObjective".Translate(),LetterDefOf.ThreatSmall,exit);
        }
        public override bool IsEnterable(out string reason)
        {
            if(!Unlocked){reason="TM_TowerSealed".Translate();return false;}
            return base.IsEnterable(out reason);
        }
        public override Map GetOtherMap()
        {
            if(!Unlocked)return null;
            var previous=PocketMapUtility.currentlyGeneratingPortal;
            try{return base.GetOtherMap();}
            finally{PocketMapUtility.currentlyGeneratingPortal=previous;}
        }
        protected override Map GeneratePocketMapInt()
        {
            var root=Map;
            while(root.Parent is PocketMapParent parent && parent.sourceMap!=null)root=parent.sourceMap;
            return PocketMapUtility.GeneratePocketMap(new IntVec3(65,1,65),def.portal.pocketMapGenerator,GetExtraGenSteps(),root);
        }
        public override string GetInspectString()=>base.GetInspectString()+(Unlocked?"":"\n"+"TM_TowerStudyProgress".Translate(Progress.ToStringPercent()));
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            if(!Unlocked)yield return new Command_Action{
                defaultLabel="TM_TowerStudy".Translate(),defaultDesc="TM_TowerStudyDesc".Translate(),
                icon=def?.uiIcon??(UnityData.IsInMainThread?Verse.TexButton.IconBook:null),
                action=()=>{
                    var options=Map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Downed && p.CanReach(this,PathEndMode.Touch,Danger.Some))
                        .Select(p=>new FloatMenuOption(p.LabelShortCap,()=>p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_StudyTowerSeal"),this)))).ToList();
                    if(options.Count==0)Messages.Message("TM_TowerNoWorker".Translate(),MessageTypeDefOf.RejectInput,false);
                    else Find.WindowStack.Add(new FloatMenu(options));
                }};
        }
    }
    public sealed class Building_MageTowerExit : PocketMapExit
    {
        public override string EnterString=>"TM_TowerReturn".Translate();
    }
}
