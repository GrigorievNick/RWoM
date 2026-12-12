using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public class IngestionOutcomeDoer_ArcaneTonic : IngestionOutcomeDoer
    {
        public float manaRestore;
        public float staminaRestore;
        public float bloodRestore;
        public float chiRestore;
        public float psionicRestore;
        public float psyfocusRestore;
        public HediffDef addsHediff;
        public float hediffSeverity = 1f;

        protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
        {
            if (pawn == null || pawn.Dead) return;
            float mult = Mathf.Max(1, ingestedCount);

            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            if (manaRestore > 0f && magic?.Mana != null)
            {
                magic.Mana.CurLevel = Mathf.Min(magic.Mana.MaxLevel, magic.Mana.CurLevel + manaRestore * mult);
            }

            CompAbilityUserMight might = pawn.GetCompAbilityUserMight();
            if (staminaRestore > 0f && might?.Stamina != null)
            {
                might.Stamina.CurLevel = Mathf.Min(might.Stamina.MaxLevel, might.Stamina.CurLevel + staminaRestore * mult);
            }

            if (bloodRestore > 0f && TorannMagicDefOf.TM_BloodHD != null && pawn.health?.hediffSet != null)
            {
                Hediff blood = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
                if (blood != null)
                    blood.Severity = Mathf.Clamp(blood.Severity + bloodRestore * mult, 0f, 100f);
            }

            if (chiRestore > 0f && TorannMagicDefOf.TM_ChiHD != null && pawn.health?.hediffSet != null)
            {
                Hediff chi = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ChiHD);
                if (chi != null)
                    chi.Severity = Mathf.Clamp(chi.Severity + chiRestore * mult, 0f, 100f);
            }

            if (psionicRestore > 0f && TorannMagicDefOf.TM_PsionicHD != null && pawn.health?.hediffSet != null)
            {
                Hediff psi = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_PsionicHD);
                if (psi != null)
                    psi.Severity = Mathf.Clamp(psi.Severity + psionicRestore * mult, 0f, 100f);
            }

            if (psyfocusRestore > 0f && ModsConfig.RoyaltyActive && pawn.psychicEntropy != null)
            {
                pawn.psychicEntropy.OffsetPsyfocusDirectly(psyfocusRestore * mult);
            }

            if (addsHediff != null && pawn.health != null)
            {
                Hediff hd = pawn.health.hediffSet?.GetFirstHediffOfDef(addsHediff);
                if (hd != null)
                {
                    hd.Severity = Mathf.Max(hd.Severity, hediffSeverity);
                }
                else
                {
                    Hediff created = HediffMaker.MakeHediff(addsHediff, pawn);
                    created.Severity = hediffSeverity;
                    pawn.health.AddHediff(created);
                }
            }
        }
    }
}
