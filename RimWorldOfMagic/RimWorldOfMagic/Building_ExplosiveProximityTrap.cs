using RimWorld;
using Verse;
using Verse.Sound;
using System.Collections.Generic;
using UnityEngine;


namespace TorannMagic
{
    public class Building_ExplosiveProximityTrap : Building_Trap
    {
        public List<Pawn> touchingPawns = new List<Pawn>();

        private const float KnowerSpringChance = 0.004f;
        private const ushort KnowerPathFindCost = 800;
        private const ushort KnowerPathWalkCost = 30;
        private const float AnimalSpringChanceFactor = 0.1f;

        private int trapSpringDelay = 30;
        private bool trapSprung = false;

        private Pawn trapPawn;

        public bool Armed => !trapSprung;


        protected override void SpringSub(Pawn p)
        {
            for (int i = 0; i < AllComps.Count; i++)
            {
                if (AllComps[i] is CompExplosive comp)
                {
                    bool wasStarted = comp.wickStarted;
                    comp.StartWick();
                    if (!wasStarted && comp.wickStarted) ClassProgression.SummonerTrials.WickStarted(this, p);
                    return;
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look<Pawn>(ref this.trapPawn, "trapPawn", false);
            Scribe_Values.Look(ref trapSprung, "trapSprung", false);
            Scribe_Values.Look(ref trapSpringDelay, "trapSpringDelay", 30);
            ClassProgression.SummonerTrials.ExposeMine(this);
        }

        private void CheckPawn(IntVec3 position)
        {
            if (!position.InBounds(base.Map)) return;
            List<Thing> thingList = position.GetThingList(base.Map);
            for (int i = 0; i < thingList.Count; i++)
            {
                Pawn pawn = thingList[i] as Pawn;
                if (pawn == null
                    || pawn.Faction == Faction
                    || !pawn.HostileTo(Faction)
                    || touchingPawns.Contains(pawn)) continue;

                touchingPawns.Add(pawn);
                CheckSpring(pawn);
            }
        }

        protected override void Tick()
        {
            if (this.Armed)
            {
                CheckPawn(base.Position);
                for (int j = 0; j < 8; j++)
                {
                    IntVec3 intVec = this.Position + GenAdj.AdjacentCells[j];
                    CheckPawn(intVec);
                }
                for (int j = this.touchingPawns.Count - 1; j >= 0; j--)
                {
                    Pawn pawn2 = this.touchingPawns[j];
                    if (pawn2 == null || !pawn2.Spawned || pawn2.Position != base.Position)
                    {
                        this.touchingPawns.RemoveAt(j);
                    }
                }
            }
            else
            {
                this.trapSpringDelay--;
                if (this.trapSpringDelay <= 0)
                {
                    this.SpringSub(this.trapPawn);
                }
            }

            base.Tick();
        }

        protected virtual void CheckSpring(Pawn p)
        {
            // Tick checks all 9 cells in one pass; once one pawn springs the trap,
            // the others must not spring it again (e.g. one lightning eye per lightning trap).
            if (!Armed) return;
            if (!(Rand.Value < SpringChance(p))) return;

            this.Spring(p);
            ClassProgression.SummonerTrials.Triggered(this, p);
            if (p.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer)
            {
                Find.LetterStack.ReceiveLetter("LetterFriendlyTrapSprungLabel".Translate(this, p),
                    "LetterFriendlyTrapSprung".Translate(this, p),
                    LetterDefOf.NegativeEvent, new TargetInfo(base.Position, base.Map));
            }            
        }

        public new virtual void Spring(Pawn p)
        {
            
            TorannMagicDefOf.EnergyShield_Broken.PlayOneShot(new TargetInfo(base.Position, base.Map, false));
            this.trapPawn = p;
            this.trapSprung = true;
        }

        protected virtual float UnclampedSpringChance(Pawn p)
        {
            float num = KnowsOfTrap(p) ? 0.8f : this.GetStatValue(StatDefOf.TrapSpringChance, true);
            num *= GenMath.LerpDouble(0.4f, 0.8f, 0f, 1f, p.BodySize);
            return num;
        }

        protected override float SpringChance(Pawn p)
        {            
            return Mathf.Clamp01(UnclampedSpringChance(p));
        }

        //public override ushort PathFindCostFor(Pawn p)
        //{
        //    if (!this.Armed && this.KnowsOfTrap(p)) return 800;
        //    return 0;
        //}

        public override ushort PathWalkCostFor(Pawn p)
        {
            if (!this.Armed && this.KnowsOfTrap(p)) return 50;
            return 0;
        }

        public override bool IsDangerousFor(Pawn p)
        {
            return this.Armed && this.KnowsOfTrap(p) && p.Faction != this.Faction;
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            if (!text.NullOrEmpty())
            {
                text += "\n";
            }
            if (this.Armed)
            {
                text += "Trap Armed";
            }
            else
            {
                text += "Trap Not Armed";
            }
            return text;
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            base.Destroy(mode);
            InstallBlueprintUtility.CancelBlueprintsFor(this);
            if (mode == DestroyMode.Deconstruct)
            {
                SoundDef.Named("Building_Deconstructed").PlayOneShot(new TargetInfo(base.Position, Map, false));
            }
        }
    }
}
