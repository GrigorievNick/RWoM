using Verse;
using AbilityUser;
using System.Linq;


namespace TorannMagic
{
    public class Projectile_TransferMana : Projectile_AbilityBase
    {
        private float manaPaid;
        private int lossRank;
        private bool paid;
        internal void PayAtLaunch(Pawn owner)
        {
            if (paid) return;
            paid = true;
            var magic = owner?.GetCompAbilityUserMagic();
            if (magic?.Mana == null) return;
            float price = magic.ActualManaCost(TorannMagicDefOf.TM_TransferMana);
            if (!owner.IsColonist && ModOptions.Settings.Instance.AIAggressiveCasting) price *= .5f;
            float before = magic.Mana.CurLevel;
            magic.Mana.UseMagicPower(price);
            manaPaid = System.Math.Max(0f, before - magic.Mana.CurLevel);
            lossRank = ClassProgression.FiniteSkillTrees.Rank(owner, "TM_TransferMana", 0);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref manaPaid, "transferManaPaid");
            Scribe_Values.Look(ref lossRank, "transferLossRank");
            Scribe_Values.Look(ref paid, "transferPaid");
        }
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = base.Map;
            //base.Impact(hitThing);
            ThingDef def = this.def;

            // Misses, non-pawn hits and a despawned/dead caster must not throw here.
            Pawn hitPawn = hitThing as Pawn;
            Pawn caster = this.launcher as Pawn;
            CompAbilityUserMagic compHitPawn = hitPawn?.GetCompAbilityUserMagic();
            CompAbilityUserMagic compCaster = caster?.GetCompAbilityUserMagic();

            if (hitPawn != null && !hitPawn.Dead && compHitPawn != null)
            {
                float arcaneDmg = (compCaster != null && compCaster.IsMagicUser)
                    ? compCaster.arcaneDmg
                    : (caster?.GetCompAbilityUserMight()?.mightPwr ?? 1f);
                if (compHitPawn.IsMagicUser && compHitPawn.MagicData != null && compHitPawn.Mana != null)
                {
                    MagicPowerSkill regen = compHitPawn.MagicData.MagicPowerSkill_global_regen.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_global_regen_pwr");
                    float baseline = (.2f + .01f * (regen?.level ?? 0)) * arcaneDmg;
                    float restored = (paid || def?.defName == "Projectile_TransferMana" || localAbilityDef == TorannMagicDefOf.TM_TransferMana)
                        ? ClassProgression.FiniteSkillEffects.Transfer(manaPaid, baseline, lossRank)
                        : baseline;
                    compHitPawn.Mana.CurLevel += restored;
                    manaPaid = 0f;
                    if (hitPawn.Spawned && hitPawn.Map != null)
                    {
                        TM_MoteMaker.ThrowManaPuff(hitPawn.DrawPos, hitPawn.Map, 1f);
                        TM_MoteMaker.ThrowManaPuff(hitPawn.DrawPos, hitPawn.Map, 1f);
                    }
                    if(compCaster?.MagicData != null && (compCaster.MagicData.MagicPowerSkill_Cantrips.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_Cantrips_pwr")?.level ?? 0) >= 6)
                    {
                        float sev = Rand.Range(0, 10) * arcaneDmg;
                        HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Manipulation, sev);
                        sev = Rand.Range(0, 10) * arcaneDmg;
                        HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Movement, sev);
                        sev = Rand.Range(0, 10) * arcaneDmg;
                        HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Breathing, sev);
                        sev = Rand.Range(0, 10) * arcaneDmg;
                        HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Sight, sev);
                        if (hitPawn.Spawned && hitPawn.Map != null)
                        {
                            TM_MoteMaker.ThrowManaPuff(hitPawn.Position.ToVector3(), hitPawn.Map, 1f);
                            TM_MoteMaker.ThrowManaPuff(hitPawn.Position.ToVector3(), hitPawn.Map, 1f);
                        }
                    }
                }
                else
                {
                    float sev = Rand.Range(0, 10) * arcaneDmg;
                    HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Manipulation, sev);
                    sev = Rand.Range(0, 10) * arcaneDmg;
                    HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Movement, sev);
                    sev = Rand.Range(0, 10) * arcaneDmg;
                    HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Breathing, sev);
                    sev = Rand.Range(0, 10) * arcaneDmg;
                    HealthUtility.AdjustSeverity(hitPawn, TorannMagicDefOf.TM_Sight, sev);
                    if (hitPawn.Spawned && hitPawn.Map != null)
                    {
                        TM_MoteMaker.ThrowManaPuff(hitPawn.DrawPos, hitPawn.Map, 1f);
                        TM_MoteMaker.ThrowManaPuff(hitPawn.DrawPos, hitPawn.Map, 1f);
                    }
                }
            }
            Destroy();
        }
    }
}
