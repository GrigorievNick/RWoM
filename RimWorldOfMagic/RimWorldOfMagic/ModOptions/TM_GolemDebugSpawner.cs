using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.ModOptions
{
    // Map actions of the dev-mode golem tools
    public static class TM_GolemDebugSpawner
    {
        private const int SpotRadius = 12;

        public static Thing Building(ThingDef def, ThingDef stuff, Map map, IntVec3 near, int radius = SpotRadius)
        {
            if (def == null)
            {
                return null;
            }
            IntVec3 spot = GenRadial.RadialCellsAround(near, radius, true).FirstOrFallback(c => IsFree(def, c, map), IntVec3.Invalid);
            if (!spot.IsValid)
            {
                Messages.Message("No free space here for " + def.label + ".", MessageTypeDefOf.RejectInput, false);
                return null;
            }
            Thing t = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff ?? GenStuff.DefaultStuffFor(def) : null);
            t.SetFactionDirect(Faction.OfPlayer);
            return GenSpawn.Spawn(t, spot, map, Rot4.North);
        }

        private static bool IsFree(ThingDef def, IntVec3 cell, Map map)
        {
            CellRect rect = GenAdj.OccupiedRect(cell, Rot4.North, def.size);
            return rect.InBounds(map) && rect.Cells.All(x => x.Standable(map) && x.GetEdifice(map) == null
                && x.GetFirstPawn(map) == null && x.GetFirstItem(map) == null
                && (def.terrainAffordanceNeeded == null || x.SupportsStructureType(map, def.terrainAffordanceNeeded)));
        }

        // The workstation makes its own golem, the same way it does after being built
        public static Building_TMGolemBase Golem(ThingDef stationDef, ThingDef stuff, Map map, IntVec3 near, bool upgraded, bool awake)
        {
            var station = Building(stationDef, stuff, map, near) as Building_TMGolemBase;
            if (station == null)
            {
                return null;
            }
            station.Initialize();
            if (upgraded)
            {
                UpgradeAll(station);
            }
            if (awake)
            {
                // the normal wake-up: the golem comes out a few seconds later
                station.Energy.SetEnergy(station.Energy.StoredEnergyMax);
                station.activating = true;
            }
            return station;
        }

        public static void Upgrade(Building_TMGolemBase station, RecipeDef recipe)
        {
            station.IncreaseUpgrade_Recipe(recipe);
            SyncEnergy(station);
        }

        public static void UpgradeAll(Building_TMGolemBase station)
        {
            bool changed = true;
            // again while something changed: one upgrade can unlock another
            while (changed)
            {
                changed = false;
                foreach (TM_GolemUpgrade u in station.Upgrades.ToList())
                {
                    RecipeDef recipe = u?.golemUpgradeDef?.recipe;
                    while (recipe != null && u.currentLevel < u.golemUpgradeDef.maxLevel && station.CanUpgrade(recipe) && !WouldReplace(station, u))
                    {
                        int before = u.currentLevel;
                        station.IncreaseUpgrade_Recipe(recipe);
                        if (u.currentLevel <= before)
                        {
                            break;
                        }
                        changed = true;
                    }
                }
            }
            SyncEnergy(station);
        }

        // Same rules as IncreaseUpgrade_Recipe: installing this one would remove another
        private static bool WouldReplace(Building_TMGolemBase station, TM_GolemUpgrade u)
        {
            TM_GolemUpgradeDef def = u.golemUpgradeDef;
            if (def.bodypart == null)
            {
                return false;
            }
            BodyPartRecord part = PartOf(station.GolemPawn, def);
            return station.Upgrades.Any(o => o != u && o.currentLevel > 0
                && (o.golemUpgradeDef.OccupiedPart == def.OccupiedPart
                    || (def.partRequiresUpgrade && o.golemUpgradeDef.bodypart != null && PartOf(station.GolemPawn, o.golemUpgradeDef) == part)));
        }

        private static BodyPartRecord PartOf(Pawn golem, TM_GolemUpgradeDef def)
        {
            return golem.RaceProps.body.AllParts.FirstOrDefault(p => p.def == def.OccupiedPart);
        }

        // The workstation does this itself every few seconds; done at once so that a refill uses the new maximum
        private static void SyncEnergy(Building_TMGolemBase station)
        {
            foreach (TM_GolemUpgrade u in station.Upgrades)
            {
                if (u.currentLevel <= 0)
                {
                    continue;
                }
                switch (u.golemUpgradeDef.workstationCapacity)
                {
                    case WorkstationCapacity.EnergyMax:
                        station.Energy.Upgrade_StoredEnergy(u.currentLevel);
                        break;
                    case WorkstationCapacity.Efficiency:
                        station.Energy.Upgrade_ConversionEfficiency(u.currentLevel);
                        break;
                    case WorkstationCapacity.EnergyRegeneration:
                        station.Energy.Upgrade_RegenerationFactor(u.currentLevel);
                        break;
                }
            }
        }

        public static void Drop(Dictionary<ThingDef, int> things, Map map, IntVec3 c)
        {
            foreach (KeyValuePair<ThingDef, int> kv in things)
            {
                Drop(kv.Key, null, kv.Value, map, c);
            }
        }

        public static void Drop(ThingDef def, ThingDef stuff, int count, Map map, IntVec3 c)
        {
            while (def != null && count > 0)
            {
                Thing t = def.IsCorpse ? MakeCorpse(def) : ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff ?? GenStuff.DefaultStuffFor(def) : null);
                if (t == null)
                {
                    return;
                }
                t.stackCount = Math.Min(count, Math.Max(1, def.stackLimit));
                count -= t.stackCount;
                if (!GenPlace.TryPlaceThing(t, c, map, ThingPlaceMode.Near))
                {
                    t.Destroy();
                    Messages.Message("No free space here for all of the " + def.label + ".", MessageTypeDefOf.RejectInput, false);
                    return;
                }
            }
        }

        // A stranger without faction or relations, so nobody mourns
        private static Corpse MakeCorpse(ThingDef corpseDef)
        {
            PawnKindDef kind = corpseDef == ThingDefOf.Human.race.corpseDef
                ? PawnKindDefOf.Colonist
                : DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => k.race?.race?.corpseDef == corpseDef);
            if (kind == null)
            {
                return null;
            }
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoGear: true));
            p.Kill(null);
            return p.Corpse ?? p.MakeCorpse(null, null);
        }
    }
}
