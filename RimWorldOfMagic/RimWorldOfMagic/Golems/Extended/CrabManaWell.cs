using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    public class CompProperties_CrabManaWell : CompProperties
    {
        public string upgradeDef = "TM_Crab_ManaWell";
        public float capacityPerLevel = 1.5f;   // full mana bars stored per level
        public float radius = 9f;
        public int intervalTicks = 120;
        public float collectPerPulse = 0.05f;   // taken from each idle mage at or above collectAbove
        public float collectAbove = 0.9f;
        public float givePerPulse = 0.05f;      // given to each mage that needs it
        public float draftedBelow = 0.9f;       // drafted mages are topped up below this
        public float idleBelow = 0.4f;          // undrafted mages only below this
        public float efficiency = 0.8f;         // mana given / mana spent from the well
        public CompProperties_CrabManaWell()
        {
            compClass = typeof(CompCrabManaWell);
        }
    }

    // Mana well carapace: an arcane capacitor on legs. The crab follows its golemancer and stops hauling.
    // Idle mages near it with spare mana slowly fill it; drafted mages below 90% and idle mages below 40% are fed from it.
    public class CompCrabManaWell : ThingComp
    {
        private static readonly System.Collections.Generic.List<Pawn> tmpMages = new System.Collections.Generic.List<Pawn>();

        private float stored;
        private bool followSet;
        private int cachedLevel = -1;
        private int cachedLevelTick = -99999;

        public CompProperties_CrabManaWell Props => (CompProperties_CrabManaWell)props;
        public int Level
        {
            get
            {
                int level = parent is Pawn p ? SphereUtil.UpgradeLevel(p, Props.upgradeDef) : 0;
                cachedLevel = level;
                cachedLevelTick = Find.TickManager?.TicksGame ?? 0;
                return level;
            }
        }
        private int CachedLevel
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (cachedLevel < 0 || now < cachedLevelTick || now - cachedLevelTick >= 250)
                    return Level;
                return cachedLevel;
            }
        }
        public bool Active => CachedLevel > 0;
        public float Capacity => Props.capacityPerLevel * CachedLevel;

        public static bool HasWell(Pawn p)
        {
            CompCrabManaWell c = p?.TryGetComp<CompCrabManaWell>();
            return c != null && c.Active;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            cachedLevel = -1;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref stored, "manaWellStored", 0f);
            Scribe_Values.Look(ref followSet, "manaWellFollowSet", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) cachedLevel = -1;
        }

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(Props.intervalTicks)) return;
            try
            {
                Pulse();
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("crab-manawell", "Crab mana well failed; it is off for this crab.", e);
            }
        }

        private void Pulse()
        {
            Pawn crab = parent as Pawn;
            if (crab == null || !crab.Spawned || crab.Dead || crab.Downed || crab.Faction != Faction.OfPlayer || !Active) return;
            if (!followSet)
            {
                CompGolem g = crab.TryGetComp<CompGolem>();
                if (g != null)
                {
                    g.followsMaster = true;
                    followSet = true;
                }
            }
            float cap = Capacity;
            stored = Mathf.Min(stored, cap);

            ManaUtil.CollectMagesNear(crab.Map, crab.Position, Props.radius, tmpMages);
            for (int i = 0; i < tmpMages.Count; i++)
            {
                Pawn mage = tmpMages[i];
                Need_Mana m = ManaUtil.ManaOf(mage);
                if (m == null) continue;
                float pct = m.CurLevelPercentage;
                float below = mage.Drafted ? Props.draftedBelow : Props.idleBelow;
                if (pct < below && stored > 0.001f)
                {
                    float give = Mathf.Min(Props.givePerPulse, (below - pct) * m.MaxLevel, stored * Props.efficiency);
                    if (give <= 0.001f) continue;
                    m.CurLevel += give;
                    stored -= give / Props.efficiency;
                    ManaUtil.Fx(crab, mage);
                }
                else if (!mage.Drafted && pct >= Props.collectAbove && stored < cap)
                {
                    float take = Mathf.Min(Props.collectPerPulse, cap - stored);
                    if (take <= 0.001f) continue;
                    m.CurLevel -= take;
                    stored += take;
                }
            }
            tmpMages.Clear();
            stored = Mathf.Clamp(stored, 0f, cap);
        }

        public override string CompInspectStringExtra()
        {
            try
            {
                if (!Active) return null;
                return "TM_ManaWellInspect".Translate((stored * 100f).ToString("0"), (Capacity * 100f).ToString("0"), Props.radius.ToString("0"));
            }
            catch
            {
                return null;
            }
        }
    }
}
