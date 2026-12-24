using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Mana helpers. Mana is RoM's Need_Mana level (1.0 = a full standard bar).
    public static class ManaUtil
    {
        public static Need_Mana ManaOf(Pawn p)
        {
            try
            {
                if (p == null || p.Dead || !p.RaceProps.Humanlike) return null;
                CompAbilityUserMagic comp = p.GetCompAbilityUserMagic();
                if (comp == null || !comp.IsMagicUser) return null;
                return comp.Mana;
            }
            catch { return null; }
        }

        // Player mages on the map within radius of the center, nearest first (zero-alloc buffer variant)
        public static void CollectMagesNear(Map map, IntVec3 center, float radius, List<Pawn> result)
        {
            result.Clear();
            if (map == null) return;
            float r2 = radius * radius;
            IReadOnlyList<Pawn> pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.Downed || (p.Position - center).LengthHorizontalSquared > r2) continue;
                if (ManaOf(p) != null) result.Add(p);
            }
            if (result.Count > 1)
                result.Sort((a, b) => (a.Position - center).LengthHorizontalSquared.CompareTo((b.Position - center).LengthHorizontalSquared));
        }

        // Player mages on the map within radius of the center, nearest first
        public static List<Pawn> MagesNear(Map map, IntVec3 center, float radius)
        {
            var result = new List<Pawn>();
            CollectMagesNear(map, center, radius, result);
            return result;
        }

        public static void Fx(Pawn from, Pawn to)
        {
            if (from?.Map == null || to?.Map != from.Map) return;
            FleckMaker.ConnectingLine(from.DrawPos, to.DrawPos, FleckDefOf.LineEMP, from.Map, 0.5f);
            FleckMaker.ThrowLightningGlow(to.DrawPos, to.Map, 0.5f);
        }
    }

    public class CompProperties_ManaSphere : CompProperties
    {
        public float radius = 6f;
        public int intervalTicks = 120;
        public float baseFlow = 0.03f;          // mana per pulse to each mage that needs it
        public float flowPerLevel = 0.01f;
        public string flowUpgrade;
        public float energyPerMana = 400f;      // golem energy per full mana bar
        public float conduitPerLevel = 0.12f;   // energy cost reduction per level
        public string conduitUpgrade;
        public float minEnergy = 30f;
        public float draftedBelow = 0.95f;
        public float idleBelow = 0.6f;

        public CompProperties_ManaSphere() { compClass = typeof(CompManaSphere); }
    }

    // Mana sphere: turns its golem energy into mana for its golemancer (first) and other mages in range.
    // Drafted mages are topped up below 95%, idle ones below 60%. With the charging upgrade it gives no mana.
    public class CompManaSphere : ThingComp
    {
        private float given;

        public CompProperties_ManaSphere Props => (CompProperties_ManaSphere)props;
        private Pawn Sphere => parent as Pawn;

        public float Flow => (Props.baseFlow + Props.flowPerLevel * SphereUtil.UpgradeLevel(Sphere, Props.flowUpgrade)) * CompCrabCarrier.WingSpeedFactor(Sphere);
        public float EnergyPerMana => Props.energyPerMana * Mathf.Max(0.2f, 1f - Props.conduitPerLevel * SphereUtil.UpgradeLevel(Sphere, Props.conduitUpgrade));

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref given, "manaSphereGiven", 0f);
        }

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(Props.intervalTicks)) return;
            try { Pulse(); }
            catch (Exception e) { GolemLog.ErrorOnce("mana-sphere", "Mana sphere failed; it retries later.", e); }
        }

        private void Pulse()
        {
            Pawn s = Sphere;
            if (s == null || !s.Spawned || s.Dead || s.Downed || s.Faction == null || CompChargingSphere.IsCharging(s)) return;
            Need_GolemEnergy energy = s.TryGetComp<CompGolem>()?.Energy;
            if (energy == null) return;

            List<Pawn> targets = ManaUtil.MagesNear(s.Map, s.Position, Props.radius);
            Pawn master = GolemStanceUtil.Master(s);   // golemancer first, even when the sphere guards a crab
            if (master != null && targets.Remove(master)) targets.Insert(0, master);

            float flow = Flow;
            float cost = EnergyPerMana;
            for (int i = 0; i < targets.Count; i++)
            {
                if (energy.CurLevel < Props.minEnergy) return;
                Pawn mage = targets[i];
                if (mage.Faction != s.Faction) continue;
                Need_Mana m = ManaUtil.ManaOf(mage);
                if (m == null) continue;
                float below = mage.Drafted ? Props.draftedBelow : Props.idleBelow;
                float pct = m.CurLevelPercentage;
                if (pct >= below) continue;
                float give = Mathf.Min(flow, (below - pct) * m.MaxLevel, (energy.CurLevel - Props.minEnergy) / cost);
                if (give <= 0.001f) continue;
                m.CurLevel += give;
                energy.SubtractEnergy(give * cost);
                given += give;
                ManaUtil.Fx(s, mage);
            }
        }

        public override string CompInspectStringExtra()
        {
            if (CompChargingSphere.IsCharging(Sphere)) return null;
            try
            {
                return "TM_ManaSphereInspect".Translate((Flow * 100f).ToString("0.#"), (Props.intervalTicks / 60f).ToString("0.#"),
                    Props.radius.ToString("0"), (EnergyPerMana / 100f).ToString("0.#"), (given * 100f).ToString("0"));
            }
            catch { return null; }
        }
    }
}
