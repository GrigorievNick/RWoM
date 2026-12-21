using RimWorld;
using Verse;
using UnityEngine;
using System.Collections.Generic;

namespace TorannMagic
{
    public class HediffComp_LightCapacitance : HediffComp
    {
        private int lastChargeTick = -1;
        private float lightEnergy = 10f;
        private string lightPowerString = "";

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastChargeTick, "TM_lastLightChargeTick", -1);
            Scribe_Values.Look<float>(ref this.lightEnergy, "lightEnergy", 10f, false);
        }

        public override string CompLabelInBracketsExtra => this.lightPowerString;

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

        public float LightEnergyMax
        {
            get
            {
                float val = 100f;
                return val;
            }
        }

        public float LightEnergy
        {
            get
            {                
                return this.lightEnergy;
            }
            set
            {
                this.lightEnergy = Mathf.Clamp(value, 0f, LightEnergyMax);
            }
        }

        public float LightPotency
        {
            get
            {
                return Mathf.Clamp((2f * (this.LightEnergy / 100f)), .5f, 2.5f);
            }
        }

        private FlyingObject_SpiritOfLight SoL
        {
            get
            {
                var body = Pawn;
                if (ClassProgression.SpiritRebirthState.TryGet(Pawn,out var state) && state.HasValidHost(Pawn)) body = state.Host;
                if (body?.Spawned == true)
                {
                    CompAbilityUserMagic comp = base.Pawn.GetCompAbilityUserMagic();
                    if (comp?.SoL?.Spawned == true && comp.SoL.Map == body.Map)
                    {
                        return comp.SoL;
                    }
                }
                return null;
            }
        }

        public float Get_SoLEnergy
        {
            get
            {
                if(SoL != null)
                {
                    return SoL.LightEnergy;
                }
                return 0f;
            }
        }


        public static float ComputeAmbientLightCharge(Map map, IntVec3 pos, float baseVal, float roofPenalty, float dayDivisor, int? hourOfDayOverride = null, float? localGlowOverride = null)
        {
            if (map == null) return baseVal * 2f;

            float val = baseVal;
            if (map.weatherManager?.curWeather?.defName != "Clear")
            {
                val *= .8f;
            }
            if (map.GameConditionManager?.ActiveConditions?.Count > 0)
            {
                List<GameCondition> gcList = map.GameConditionManager.ActiveConditions;
                for (int i = 0; i < gcList.Count; i++)
                {
                    GameConditionDef gcDef = gcList[i]?.def;
                    if (gcDef == null) continue;
                    if (gcDef == GameConditionDefOf.Aurora)
                    {
                        val += .004f;
                    }
                    if (gcDef == GameConditionDefOf.VolcanicWinter)
                    {
                        val *= .8f;
                    }
                    if (gcDef == GameConditionDefOf.ToxicFallout)
                    {
                        val *= .85f;
                    }
                    if (gcDef == TorannMagicDefOf.SolarFlare)
                    {
                        val *= 1.5f;
                    }
                    if (gcDef == GameConditionDefOf.Eclipse)
                    {
                        val *= .7f;
                    }
                    if (gcDef == TorannMagicDefOf.DarkClouds)
                    {
                        val *= .8f;
                    }
                }
            }

            bool validPos = pos.IsValid && pos.InBounds(map);
            bool roofed = validPos && pos.Roofed(map);
            bool thickRoof = roofed && map.roofGrid?.RoofAt(pos)?.isThickRoof == true;
            if (roofed)
            {
                val -= roofPenalty;
            }

            int mapTime;
            if (hourOfDayOverride.HasValue)
            {
                mapTime = hourOfDayOverride.Value;
            }
            else if (Find.WorldGrid != null && map.Tile.Valid)
            {
                mapTime = GenLocalDate.HourOfDay(map);
            }
            else
            {
                mapTime = 12;
            }
            float skyCharge;
            if (!thickRoof && mapTime < 20 && mapTime > 5)
            {
                float amt;
                if (mapTime >= 13)
                {
                    amt = Mathf.Abs(24f - mapTime) * val;
                }
                else if (mapTime <= 11)
                {
                    amt = Mathf.Abs(mapTime) * val;
                }
                else
                {
                    amt = val * 12f;
                }
                skyCharge = amt / dayDivisor;
            }
            else
            {
                skyCharge = (val * 2f) - .05f;
            }

            float localGlow = localGlowOverride ?? ((validPos && map.glowGrid != null) ? map.glowGrid.GroundGlowAt(pos) : 0f);
            if (localGlow >= 0.50f)
            {
                float glowCharge = Mathf.Lerp(0.042f, 0.080f, Mathf.InverseLerp(0.50f, 1.00f, localGlow));
                return Mathf.Max(skyCharge, glowCharge);
            }
            if (localGlow >= 0.25f)
            {
                float glowCharge = Mathf.Lerp(0.008f, 0.032f, Mathf.InverseLerp(0.25f, 0.50f, localGlow));
                return Mathf.Max(skyCharge, glowCharge);
            }

            if (skyCharge >= 0f)
            {
                return skyCharge;
            }
            return Mathf.Max(skyCharge, -0.015f);
        }

        public float ChargeAmount
        {
            get
            {
                var body = Pawn;
                if (ClassProgression.SpiritRebirthState.TryGet(Pawn, out var state))
                {
                    if (!state.HasValidHost(Pawn) || state.DepletionPending || !state.Host.Spawned) return 0f;
                    body = state.Host;
                }
                if (body == null) return 0f;
                return ComputeAmbientLightCharge(body.Map, body.Position, .01f, .004f, 1.5f);
            }
        }

        public int Get_ChargeFrequency
        {
            get
            {
                int val = 60;
                return val;
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Pawn != null) TickCharge(Find.TickManager.TicksGame);
        }

        internal void TickCharge(int now)
        {
            if (now % Get_ChargeFrequency != 0 || lastChargeTick == now) return;
            lastChargeTick = now;
            UpdateCharge();
        }

        private void UpdateCharge()
        {
            LightEnergy += ChargeAmount;
            UpdateDisplay();
        }

        private void UpdateDisplay()
        {
            if(Get_SoLEnergy != 0f)
            {
                this.lightPowerString = LightEnergy.ToString("0.#") + " | " + Get_SoLEnergy.ToString("0.#");
            }
            else
            {
                this.lightPowerString = LightEnergy.ToString("0.#");
            }
        }

    }
}
