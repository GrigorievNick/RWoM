using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Utils;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public sealed class ScenPart_SpiritStart : ScenPart
    {
        public bool graveyard;
        private bool completed;
        private List<Pawn> prepared = new List<Pawn>();
        private List<Building> graves = new List<Building>();
        private List<Corpse> bodies = new List<Corpse>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref graveyard,"graveyard");
            Scribe_Values.Look(ref completed,"spiritStartCompleted");
            Scribe_Collections.Look(ref prepared,"preparedSpirits",LookMode.Reference);
            Scribe_Collections.Look(ref graves,"startingGraves",LookMode.Reference);
            Scribe_Collections.Look(ref bodies,"startingBodies",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {prepared??=new List<Pawn>();graves??=new List<Building>();bodies??=new List<Corpse>();}
        }

        public override IEnumerable<Page> GetConfigPages(){yield return new Page_SpiritStartRequirement();}
        public override void PreMapGenerate()
        {
            if(!ClassProgressionFeature.Enabled)throw new InvalidOperationException("Spirit scenarios require beta class progression.");
        }
        public override void PostGameStart()
        {
            if(completed)return;
            if(!ClassProgressionFeature.Enabled)throw new InvalidOperationException("Spirit scenarios require beta class progression.");
            var init=Find.GameInitData;
            var crew=init?.startingAndOptionalPawns?.Take(init.startingPawnCount).ToList();
            if(crew==null||crew.Count==0||crew.Any(p=>p?.Spawned!=true||p.Dead||p.RaceProps?.Humanlike!=true))
                throw new InvalidOperationException("Spirit start requires the selected living crew on the starting map.");
            var assignedAspects = new HashSet<SpiritAspect>();
            foreach(var pawn in crew)
            {
                if(prepared.Contains(pawn))continue;
                TM_PawnTracker.EnsureClassComps(pawn);
                var comp=pawn.GetComp<CompClassProgression>();
                bool createdNow = comp != null && comp.SpiritRebirth == null;
                if(comp==null||createdNow&&!comp.BeginSpiritRebirth())throw new InvalidOperationException("Could not initialize starting spirit.");
                if(createdNow && comp.SpiritRebirth != null)
                {
                    var rolled = SpiritAspectSystem.RollForOrigin(fromNecromancerRitual: false, avoid: assignedAspects);
                    comp.SpiritRebirth.Aspect = rolled;
                    assignedAspects.Add(rolled);
                }
                if(!SpiritRebirthAbilities.Ensure(pawn))throw new InvalidOperationException("Starting spirit abilities unavailable.");
                pawn.needs.AddOrRemoveNeedsAsAppropriate();
                SpiritRebirthHealthForm.Reconcile(pawn);
                var energy=pawn.needs.TryGetNeed(TorannMagicDefOf.TM_SpiritND);
                if(energy==null)throw new InvalidOperationException("Starting spirit energy unavailable.");
                energy.CurLevel=energy.MaxLevel;
                prepared.Add(pawn);
            }
            if(graveyard)PlaceGraveyard(crew[0]);
            completed=true;
        }

        private void PlaceGraveyard(Pawn anchor)
        {
            var map=anchor.Map;
            for(int i=graves.Count;i<3;i++)
            {
                var cell=GenRadial.RadialCellsAround(anchor.Position,18,true).Where(c=>
                    GenAdj.OccupiedRect(c,Rot4.North,ThingDefOf.Grave.size).All(x=>x.InBounds(map)&&x.Standable(map)&&!x.Fogged(map)&&x.GetEdifice(map)==null&&x.GetFirstPawn(map)==null)&&
                    graves.All(g=>g.Position.DistanceTo(c)>=3)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(!cell.IsValid||!cell.InBounds(map))throw new InvalidOperationException("No safe graveyard space near starting spirits.");
                var grave=(Building)ThingMaker.MakeThing(ThingDefOf.Grave);
                grave.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(grave,cell,map,Rot4.North,WipeMode.Vanish);
                graves.Add(grave);
            }
            for(int i=bodies.Count;i<3;i++)
            {
                var pawn=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,null,PawnGenerationContext.NonPlayer,map.Tile,forceGenerateNewPawn:true));
                var cell=GenRadial.RadialCellsAround(graves[i].Position,4,true).First(c=>c.InBounds(map)&&c.Standable(map)&&c.GetEdifice(map)==null&&c.GetFirstPawn(map)==null);
                GenSpawn.Spawn(pawn,cell,map);
                pawn.Kill(null);
                if(pawn.Corpse==null)throw new InvalidOperationException("Graveyard body generation failed.");
                bodies.Add(pawn.Corpse);
            }
        }
    }

    public sealed class Page_SpiritStartRequirement : Page
    {
        public override string PageTitle=>"TM_SpiritStartTitle".Translate();
        public override void DoWindowContents(Rect rect)
        {
            DrawPageTitle(rect);
            Widgets.Label(new Rect(rect.x,rect.y+70,rect.width,180),"TM_SpiritStartRequirement".Translate());
            Widgets.Label(new Rect(rect.x,rect.y+260,rect.width,80),(ClassProgressionFeature.Enabled?"TM_SpiritStartReady":"TM_SpiritStartDisabled").Translate());
            DoBottomButtons(rect);
        }
        protected override bool CanDoNext()
        {
            if(ClassProgressionFeature.Enabled)return base.CanDoNext();
            Messages.Message("TM_SpiritStartDisabled".Translate(),MessageTypeDefOf.RejectInput,false);return false;
        }
    }
}
