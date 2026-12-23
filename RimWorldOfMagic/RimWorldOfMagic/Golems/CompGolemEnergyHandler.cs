using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using AbilityUser;
using System.Reflection;
using HarmonyLib;

namespace TorannMagic.Golems
{
    public class CompGolemEnergyHandler : CompPowerBattery
    {
        private static readonly Vector2 EnergyBarSize = new Vector2(.32f, 0.18f);
        private static readonly AccessTools.FieldRef<CompPowerBattery, float> StoredEnergyFieldRef =
            AccessTools.FieldRefAccess<CompPowerBattery, float>("storedEnergy");
        private Material cachedFilledMat;
        private CompFlickable cachedFlickable;

        [StaticConstructorOnStartup]
        private static class EnergyBarMaterials
        {
            internal static readonly Material Clear = SolidColorMaterials.SimpleSolidColorMaterial(Color.clear);
        }
        private float storedEnergyUpgradeCount = 0;
        private float conversionEfficiencyUpgradeCount = 0;
        private float energyRegenerationFactor = 1f;
        public bool canDrawPower = false;

        public bool CanDrawPower => canDrawPower || Props.canDrawPower;
        public static FieldInfo storedEnergyRef = typeof(CompGolemEnergyHandler).GetField("storedEnergy", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.GetField);

        public override void PostExposeData()
        {
            float storedEnergy = StoredEnergy;
            base.PostExposeData();
            Scribe_Values.Look(ref storedEnergyUpgradeCount, "storedEnergyUpgradeCount", 0f);
            Scribe_Values.Look(ref conversionEfficiencyUpgradeCount, "conversionEfficiencyUpgradeCount", 0f);
            Scribe_Values.Look(ref energyRegenerationFactor, "energyRegenerationFactor", 1f);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                // The vanilla battery serializer clamps to its own, unupgraded capacity.
                Scribe_Values.Look(ref storedEnergy, "storedPower", 0f);
            }
            SetEnergy(storedEnergy);
        }

        public float StoredEnergyMax
        {
            get
            {
                float max = Props.storedEnergyMax + (Props.storedEnergyMaxUpgradeIncrease * storedEnergyUpgradeCount);
                Extended.GolemEnergyCore.ModifyStoredEnergyMax(this, ref max);
                Extended.GolemEnchant.ModifyStoredEnergyMax(this, ref max);
                return max;
            }
        }
        public new float StoredEnergyPct => StoredEnergy / StoredEnergyMax;
        public bool CanUpgrade_EnergyMax => storedEnergyUpgradeCount < Props.storedEnergyMaxUpgrades;
        public void Upgrade_StoredEnergy(int level)
        {
            storedEnergyUpgradeCount = level;
        }

        public float ChargePerHour
        {
            get
            {
                float charge = Props.selfChargePerHour * energyRegenerationFactor;
                Extended.GolemEnergyCore.ModifyChargePerHour(this, ref charge);
                Extended.GolemEnchant.ModifyChargePerHour(this, ref charge);
                return charge;
            }
        }
        public void Upgrade_RegenerationFactor(int level)
        {
            energyRegenerationFactor = 1f + ((float)level * Props.selfChargeUpgradeFactor);
        }

        public new void AddEnergy(float amount)
        {
            float adjAmount;
            if(amount < 0)
            {
                adjAmount = amount / ConversionEfficiency;
            }
            else
            {
                adjAmount = amount * ConversionEfficiency;
            }
            StoredEnergyFieldRef(this) = Mathf.Clamp(StoredEnergy + adjAmount, 0f, StoredEnergyMax);
        }

        public void AddEnergyFlat(float amount)
        {
            StoredEnergyFieldRef(this) = Mathf.Clamp(StoredEnergy + amount, 0f, StoredEnergyMax);
        }

        public void SetEnergy(float amount)
        {
            StoredEnergyFieldRef(this) = Mathf.Clamp(amount, 0f, StoredEnergyMax);            
        }

        public float ConversionEfficiency
        {
            get
            {
                float eff = Props.conversionEfficiency + (Props.conversionEfficiencyUpgradeIncrease * conversionEfficiencyUpgradeCount);
                Extended.GolemEnchant.ModifyConversionEfficiency(this, ref eff);
                return eff;
            }
        }
        public void Upgrade_ConversionEfficiency(int level)
        {
            conversionEfficiencyUpgradeCount = level;
        }

        public new float AmountCanAccept
        {
            get
            {
                if(parent.IsBrokenDown())
                {
                    return 0f;
                }
                if(!Props.electricalConverter)
                {
                    return 0f;
                }
                return (StoredEnergyMax - StoredEnergy) / ConversionEfficiency;
            }
        }

        public new CompProperties_GolemEnergyHandler Props
        {
            get
            {
                return (CompProperties_GolemEnergyHandler)this.props;
            }
        }

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);            
        }

        public override void CompTick()
        {
            if (CanDrawPower)
            {
                base.CompTick();
            }
            if (parent == null || parent.IsHashIntervalTick(30))
            {
                RegenPowerSelf(parent != null ? 30f : 1f);
            }
            Extended.VesselUtil.OnStationTick(this);
        }

        public void DrawPowerNew(float amount)
        {
            SetEnergy(StoredEnergy - amount);
            if (StoredEnergy < 0f)
            {
                Log.Error("Drawing power we don't have from " + parent);
                SetEnergy(0);
            }
            if(StoredEnergy < 5)
            {
                if(this.canDrawPower)
                {
                    this.canDrawPower = false;
                    parent.Map.powerNetManager.Notfiy_TransmitterTransmitsPowerNowChanged(this);
                }
            }
            cachedFlickable ??= parent?.GetComp<CompFlickable>();
            if (cachedFlickable != null && !cachedFlickable.SwitchIsOn)
            {
                if (this.canDrawPower)
                {
                    this.canDrawPower = false;
                    parent.Map.powerNetManager.Notfiy_TransmitterTransmitsPowerNowChanged(this);
                }
            }
        }

        public void RegenPowerSelf()
        {
            RegenPowerSelf(1f);
        }

        public void RegenPowerSelf(float ticks)
        {
            if (ticks <= 0f || StoredEnergy >= StoredEnergyMax - 0.001f) return;
            float baseStep = (ChargePerHour / 2500f) * ticks;
            if (baseStep <= 0f) return;
            float aetherMult = 1f;
            if (parent != null && parent.Spawned && parent.Map != null)
            {
                var flow = AetherFlow.MapComponent_AetherFlow.For(parent.Map);
                if (flow != null)
                {
                    aetherMult = flow.ConsumeGolemStandbyAetherFactor(parent.Position, baseStep);
                }
            }
            AddEnergy(baseStep * aetherMult);
        }

        public override void PostDraw()
        {
            base.PostDraw();
            GenDraw.FillableBarRequest r = default(GenDraw.FillableBarRequest);
            r.center = parent.DrawPos;
            r.center.x += Props.energyBarOffsetX;
            r.center.z += Props.energyBarOffsetY;
            r.size = EnergyBarSize;
            r.fillPercent = StoredEnergyPct;
            r.filledMat = cachedFilledMat ??= SolidColorMaterials.SimpleSolidColorMaterial(Props.energyColor);
            r.unfilledMat = EnergyBarMaterials.Clear;
            r.margin = 0.15f;
            Rot4 rotation = parent.Rotation;
            rotation.Rotate(RotationDirection.Clockwise);
            r.rotation = rotation;
            GenDraw.DrawFillableBar(r);
        }

        public override string CompInspectStringExtra()
        {
            string text = "PowerBatteryStored".Translate() + ": " + StoredEnergy.ToString("F0") + " / " + StoredEnergyMax.ToString("F0") + " Wd";
            text += "\n" + "PowerBatteryEfficiency".Translate() + ": " + (ConversionEfficiency * 100f).ToString("F0") + "%";
            if (parent != null && parent.Spawned && parent.Map != null)
            {
                var flow = AetherFlow.MapComponent_AetherFlow.For(parent.Map);
                if (flow != null && flow.PreviewStructureAetherFactor(parent.Position, out int pct, out float eff))
                {
                    text += "\n" + "TM_AetherStructureInspect".Translate(pct, eff.ToString("F2"));
                }
            }
            return text;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
        }

    }
}
