using RimWorld;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld.Planet;

namespace TorannMagic.Golems
{
    public class Need_GolemEnergy : Need  
    {
        public int lastTick = -999;

        private float needGain = 1f;
        private float needLoss = 1f;

        public float maxEnergy = 1000f;
        public float energyEfficiency = .5f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<float>(ref this.maxEnergy, "maxEnergy", 1000);
            Scribe_Values.Look<float>(ref this.energyEfficiency, "energyEfficiency", .5f);
        }

        public float NeedLoss => needLoss - energyEfficiency;

        public override float MaxLevel
        {
            get
            {
                return maxEnergy; 
            }
        }

        public void AddEnergy(float amount)
        {
            CurLevel += (amount * energyEfficiency);
        }

        public void SubtractEnergy(float amount)
        {
            CurLevel -= (ActualNeedCost(amount));
        }

        public float ActualNeedCost(float amount)
        {
            return amount / energyEfficiency;
        }

        public float CurEnergyPercent => Mathf.Clamp01(CurLevel / MaxLevel);

        public GolemEnergyCategory CurCategory
        {
            get
            {
                bool flag = this.CurLevel < 100f;
                GolemEnergyCategory result;
                if (flag)
                {
                    result = GolemEnergyCategory.Critical;
                }
                else
                {
                    bool flag2 = this.CurLevel < 250f;
                    if (flag2)
                    {
                        result = GolemEnergyCategory.Low;
                    }
                    else if(this.CurLevel < 750f)
                    {
                        result = GolemEnergyCategory.Medium;
                    }
                    else
                    {
                        result = GolemEnergyCategory.High;
                    }
                }
                return result;
            }
        }

        static Need_GolemEnergy()
        {
        }

        public Need_GolemEnergy(Pawn pawn) : base(pawn)
		{
            this.lastTick = -999;
            this.threshPercents = new List<float>();
            this.threshPercents.Add((100f / this.MaxLevel));
            this.threshPercents.Add((250f / this.MaxLevel));
            this.threshPercents.Add((500f / this.MaxLevel));
            this.threshPercents.Add((750f / this.MaxLevel));
        }

        public override void SetInitialLevel()
        {
            CurLevel = 0f;
        }

        public override void NeedInterval()
        {
            if(!base.IsFrozen)
            {
                if (InCaravan(pawn))
                {
                    Caravan car = pawn.ParentHolder as Caravan;
                    if(car.NightResting)
                    {
                        CurLevel += ActualNeedCost(NeedLoss);
                    }
                    else
                    {
                        CurLevel -= ActualNeedCost(NeedLoss);
                    }
                }
                else
                {
                    float upkeep = ActualNeedCost(NeedLoss);
                    float siphoned = 0f;
                    var settings = ModOptions.Settings.Instance;
                    if ((settings == null || settings.enableAetherFlow) && pawn != null && pawn.Spawned && pawn.Map != null)
                    {
                        var flow = AetherFlow.MapComponent_AetherFlow.For(pawn.Map);
                        if (flow != null)
                        {
                            siphoned = flow.SiphonActiveGolemAmbientEnergy(pawn.Position, upkeep, MaxLevel - CurLevel);
                        }
                    }
                    float regained = Extended.GolemRegain.EnergyFor(pawn, upkeep, siphoned);
                    CurLevel = Mathf.Clamp(CurLevel - upkeep + siphoned + regained, 0f, MaxLevel);
                }
            }
        }

        public override string GetTipString()
        {
            string tip = base.GetTipString();
            var settings = ModOptions.Settings.Instance;
            if ((settings == null || settings.enableAetherFlow) && pawn != null && pawn.Spawned && pawn.Map != null)
            {
                var flow = AetherFlow.MapComponent_AetherFlow.For(pawn.Map);
                if (flow != null && flow.PreviewActiveGolemSiphonRatio(pawn.Position, out int densityPct, out float coveragePct))
                {
                    string line = AetherFlow.AmbientAetherInfluenceUtility.Tr(
                        "TM_AetherEco_GolemSiphonTip",
                        "Ambient Aether siphon ({0}% mana): covers {1}% of movement upkeep (125%+ sustains perpetual activity)",
                        densityPct,
                        Mathf.RoundToInt(coveragePct));
                    tip += "\n\n" + line;
                }
            }
            float regain = Extended.GolemRegain.ShareFor(pawn);
            if (regain > 0f)
            {
                tip += "\n\n" + "TM_GolemRegainTip".Translate(regain.ToStringPercent());
            }
            return tip;
        }

        public bool InCaravan(Pawn p)
        {
            return p != null && p.Map == null && p.ParentHolder is Caravan;
        }
    }

    public enum GolemEnergyCategory
    {
        Critical,
        Low,
        Medium,
        High
    }
}
