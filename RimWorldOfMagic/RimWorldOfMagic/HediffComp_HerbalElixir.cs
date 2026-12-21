using RimWorld;
using Verse;
using System.Collections.Generic;
using System;
using System.Linq;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    class HediffComp_HerbalElixir : HediffComp
    {

        public float verVal = 0;
        public float pwrVal = 0;

        private bool initializing = true;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look<float>(ref verVal, "verVal", 0f);
            Scribe_Values.Look<float>(ref pwrVal, "pwrVal", 0f);
        }

        public string labelCap
        {
            get
            {
                return base.Def.LabelCap;
            }
        }

        public string label
        {
            get
            {
                return base.Def.label;
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            bool flag = base.Pawn != null;
            if (flag)
            {
                if (Find.TickManager.TicksGame % 300 == 0)  //occurs 200x per day; hediff lasts .7 to 1 day - applies 140 to 200 times per elixir; 
                {
                    TickAction();                    
                }
            }            
        }

        public void TickAction()
        {
            Pawn pawn = this.Pawn;
            if (pawn?.health?.hediffSet?.hediffs == null || pawn.Dead)
                return;

            List<Hediff> hds = pawn.health.hediffSet.hediffs.ToList();
            for (int i = 0; i < hds.Count; i++)
            {
                Hediff current = hds[i];
                if (current == null || !pawn.health.hediffSet.hediffs.Contains(current))
                    continue;

                if (verVal >= 1 && current.def == HediffDefOf.WoundInfection)
                {
                    current.Severity -= (0.001f * this.parent.Severity * (1f + (0.1f * pwrVal)));
                }
                if (verVal >= 2)
                {
                    HediffComp_Immunizable hc_i = current.TryGetComp<HediffComp_Immunizable>();
                    if (hc_i?.Props != null && hc_i.Props.severityPerDayNotImmune > 0f)
                    {
                        current.Severity -= (hc_i.Props.severityPerDayNotImmune / 100f) * this.parent.Severity;
                    }
                }
            }

            List<Hediff_Injury> injuries = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList();
            for (int i = 0; i < injuries.Count; i++)
            {
                Hediff_Injury current = injuries[i];
                if (current == null || !pawn.health.hediffSet.hediffs.Contains(current))
                    continue;

                if (current.CanHealNaturally())
                {
                    float healBleedingBonus = (current.Bleeding ? 0.2f : 0f);
                    current.Heal((Rand.Range(0.2f, 0.3f) + healBleedingBonus) * this.parent.Severity * (1f + (0.1f * pwrVal)));
                }
                else if (verVal >= 3)
                {
                    // Gradual permanent-injury (scar) regeneration over the full 17–24h elixir duration:
                    // ~2.3 HP per elixir at Potency 0 up to ~6.1 HP per elixir at Potency 3 (heals a normal scar in 1 elixir, deep scars in 2).
                    float effectiveSeverity = UnityEngine.Mathf.Max(0.35f, this.parent.Severity);
                    current.Heal(Rand.Range(0.030f, 0.045f) * effectiveSeverity * (1f + (0.15f * pwrVal)));
                }
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                if (verVal < 3f || Pawn?.health?.hediffSet?.hediffs == null)
                    return base.CompTipStringExtra;

                int scarCount = 0;
                float scarSev = 0f;
                var list = Pawn.health.hediffSet.hediffs;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is Hediff_Injury inj && !inj.CanHealNaturally())
                    {
                        scarCount++;
                        scarSev += inj.Severity;
                    }
                }
                if (scarCount <= 0)
                    return base.CompTipStringExtra;

                return LanguageDatabase.activeLanguage != null && "TM_Elixir_ScarHealingTip".CanTranslate()
                    ? "TM_Elixir_ScarHealingTip".Translate(scarCount, scarSev.ToString("0.0")).Resolve()
                    : $"Healing permanent scars: {scarCount} ({scarSev:0.0} severity remaining)";
            }
        }
    }
}
