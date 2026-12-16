using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Rune of the Vessel: while the golem rests and its workstation is full, the rune soaks up the charge.
    // On wake the golem's max energy is raised and the stored energy added; overflow is kept again on rest.
    public class Hediff_RuneVessel : HediffWithComps
    {
        public float stored;

        public float Bonus => 0.10f + 0.02f * Mathf.Clamp(Mathf.FloorToInt(Severity), 0, 3);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref stored, "stored", 0f);
        }

        public override string LabelInBrackets
        {
            get
            {
                string b = base.LabelInBrackets;
                string s = "TM_GolemVesselStored".Translate(stored.ToString("F0"));
                return b.NullOrEmpty() ? s : b + ", " + s;
            }
        }
    }

    public static class VesselUtil
    {
        public static List<Hediff_RuneVessel> Runes(Pawn p)
        {
            var hediffs = p?.health?.hediffSet?.hediffs;
            if (hediffs == null) return new List<Hediff_RuneVessel>();
            return hediffs.OfType<Hediff_RuneVessel>().ToList();
        }

        // Extra capacity as a fraction of the workstation's max energy (all Vessel runes)
        public static float TotalBonus(List<Hediff_RuneVessel> runes)
        {
            float b = 0f;
            foreach (var r in runes) b += r.Bonus;
            return b;
        }

        public static float TotalStored(List<Hediff_RuneVessel> runes)
        {
            float s = 0f;
            foreach (var r in runes) s += r.stored;
            return s;
        }

        // Keeps everything in the first rune, so scouring one rune loses only its part
        public static void SetStored(List<Hediff_RuneVessel> runes, float amount)
        {
            for (int i = 0; i < runes.Count; i++) runes[i].stored = i == 0 ? Mathf.Max(0f, amount) : 0f;
        }

        // CompGolem.ApplyNeeds: golem wakes up
        public static void OnApplyNeeds(CompGolem comp)
        {
            try
            {
                Pawn golem = comp?.parent as Pawn;
                var runes = Runes(golem);
                if (runes.Count == 0) return;
                Need_GolemEnergy need = golem.needs?.TryGetNeed<Need_GolemEnergy>();
                CompGolemEnergyHandler station = comp.InnerWorkstation?.Energy;
                if (need == null || station == null) return;
                float cap = station.StoredEnergyMax * TotalBonus(runes);
                float extra = Mathf.Min(TotalStored(runes), cap);
                need.maxEnergy = station.StoredEnergyMax + cap; // raise the cap first, CurLevel is clamped to it
                need.CurLevel = Mathf.Min(station.StoredEnergy + extra, need.maxEnergy);
                SetStored(runes, 0f);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("vessel-wake", "Rune of the Vessel failed on golem wake-up; the golem uses normal energy.", e);
            }
        }

        // CompGolem.DeSpawnGolem: golem goes back to rest; keep the overflow in the rune
        public static void OnDeSpawnGolem(CompGolem comp)
        {
            try
            {
                Pawn golem = comp?.parent as Pawn;
                var runes = Runes(golem);
                if (runes.Count == 0) return;
                Need_GolemEnergy need = golem.needs?.TryGetNeed<Need_GolemEnergy>();
                CompGolemEnergyHandler station = comp.InnerWorkstation?.Energy;
                if (need == null || station == null) return;
                float cap = station.StoredEnergyMax * TotalBonus(runes);
                float overflow = need.CurLevel - station.StoredEnergyMax;
                SetStored(runes, Mathf.Clamp(overflow, 0f, cap));
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("vessel-rest", "Rune of the Vessel failed when the golem went to rest.", e);
            }
        }

        // CompGolemEnergyHandler.CompTick: while resting and the workstation is full, fill the runes
        public static void OnStationTick(CompGolemEnergyHandler handler)
        {
            try
            {
                if (handler?.parent == null || !handler.parent.IsHashIntervalTick(250)) return;
                if (handler.StoredEnergy < handler.StoredEnergyMax - 0.5f) return;
                Pawn golem = (handler.parent as Building_TMGolemBase)?.GolemPawn;
                var runes = Runes(golem);
                if (runes.Count == 0) return;
                float cap = handler.StoredEnergyMax * TotalBonus(runes);
                float total = TotalStored(runes);
                if (total >= cap) return;
                float gain = handler.ChargePerHour / 2500f * 250f * handler.ConversionEfficiency;
                SetStored(runes, Mathf.Min(cap, total + gain));
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("vessel-charge", "Rune of the Vessel charging failed; the rune stops charging.", e);
            }
        }
    }

    // Rune of Drawing: while awake, gives back a share of the energy the golem spends (30-45% by carving level).
    // The slowdown is in the XML stages.
    public class HediffComp_RuneDrawing : HediffComp
    {
        private const int Interval = 250;
        private int lastTick = -1;
        private float lastLevel;

        public float Refund => 0.30f + 0.05f * Mathf.Clamp(Mathf.FloorToInt(parent.Severity), 0, 3);

        public override void CompPostTick(ref float severityAdjustment)
        {
            Pawn golem = Pawn;
            if (golem == null || !golem.Spawned || !golem.IsHashIntervalTick(Interval)) return;
            try
            {
                Need_GolemEnergy need = golem.needs?.TryGetNeed<Need_GolemEnergy>();
                if (need == null) return;
                int now = Find.TickManager.TicksGame;
                // Restart the measurement after waking up, loading, or a long pause
                if (lastTick < 0 || now - lastTick > Interval * 2)
                {
                    lastTick = now;
                    lastLevel = need.CurLevel;
                    return;
                }
                float spent = lastLevel - need.CurLevel;
                if (spent > 0f) need.CurLevel += spent * Refund;
                lastTick = now;
                lastLevel = need.CurLevel;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("drawing-tick", "Rune of Drawing failed; it stops giving energy back.", e);
            }
        }

        public override string CompTipStringExtra => "TM_GolemDrawingTip".Translate((Refund * 100f).ToString("F0"));
    }
}
