using System.Linq;
using Verse;
using AbilityUser;
using UnityEngine;
using RimWorld;

namespace TorannMagic
{
    class Projectile_ES_Fire : Projectile_AbilityBase
    {
        private Pawn source;
        private int versatility;
        private float scale=1f;
        private bool captured;

        internal void Capture(CompAbilityUserMagic magic, int rank)
        {
            source=magic.Pawn;
            versatility=rank;
            scale=magic.arcaneDmg;
            captured=true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref source,"TM_elementalAmmoSource");
            Scribe_Values.Look(ref versatility,"TM_elementalAmmoRank");
            Scribe_Values.Look(ref scale,"TM_elementalAmmoScale",1f);
            Scribe_Values.Look(ref captured,"TM_elementalAmmoCaptured");
        }

        protected override void Impact(Thing hitThing, bool blockedByShield=false)
        {
            var map=Map;
            var cell=Position;
            var physical=launcher;
            if (!captured && physical is Pawn old && old.GetCompAbilityUserMagic() is CompAbilityUserMagic magic)
                Capture(magic,magic.MagicData.MagicPowerSkill_TechnoWeapon.FirstOrDefault(s=>s.label=="TM_TechnoWeapon_ver")?.level ?? 0);
            try
            {
                if(source!=null) launcher=source;
                base.Impact(hitThing,blockedByShield);
                Explode(cell,map,launcher,def,equipmentDef,intendedTarget.Thing,versatility,scale);
            }
            finally { launcher=physical; }
        }

        internal static void Explode(IntVec3 cell, Map map, Thing source, ThingDef round, ThingDef equipment,
            Thing target, int rank, float scale)
        {
            int clamped = Mathf.Clamp(rank, 0, 8);
            GenExplosion.DoExplosion(cell,map,1f + clamped*.1f,DamageDefOf.Burn,source,
                Mathf.RoundToInt(round.projectile.GetDamageAmount(1,null)*scale*(1f+.04f*clamped)),0,
                round.projectile.soundExplode,round,equipment,target);
        }
    }
}
