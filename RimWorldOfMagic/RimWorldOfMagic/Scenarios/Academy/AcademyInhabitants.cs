using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TorannMagic.Factions;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.ModOptions;
using TorannMagic.Utils;
using Verse;
using Verse.AI.Group;

namespace TorannMagic.Scenarios.Academy
{
    /// <summary>Creation-time occupants. No tick callback, raid or replenishment mechanism.</summary>
    public static class AcademyInhabitants
    {
        public const int ElementalCount = 5;
        public const int LooterCount = 8;
        public const int ExperimentCount = 2;

        public static void Spawn(Map map, IntVec3 center)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            var record = map.GetComponent<AcademyInhabitantsRecord>();
            if (record.Generated) return;
            // Mark before starting: a partial generation must never duplicate surviving occupants.
            record.Generated = true;
            var faction = Faction.OfAncientsHostile;
            if (faction == null || !faction.HostileTo(Faction.OfPlayer))
                throw new InvalidOperationException("Academy requires the native hostile ancient faction.");

            string[] elements = { "Earth", "Fire", "Water", "Wind", "Earth" };
            int[] sectors = { 1, 7, 11, 14, 6 };
            for (int i = 0; i < elements.Length; i++)
            {
                var anchor = Polar(center, sectors[i], i == 4 ? 15 : 27);
                var pawn = Generate("TM_Lesser" + elements[i] + "_Elemental", faction);
                Place(map, center, anchor, pawn, record);
                Defend(map, faction, pawn.Position, new[] { pawn });
            }

            var coven=ReclaimedFactions.FindOrCreate(ReclaimedFactions.Coven);
            var guild=ReclaimedFactions.FindOrCreate(ReclaimedFactions.Guild);
            string[] kinds={"TM_GuildStalker","TM_GuildShadowmage","TM_GuildSpellblade","TM_GuildStalker","TM_CovenAcolyte","TM_CovenInvoker","TM_CovenInvoker","TM_CovenArchmage"};
            int[] rooms={2,2,2,15,3,5,12,4};
            var camp=new List<Pawn>();
            for(int i=0;i<kinds.Length;i++){
                var owner=i<4?guild:coven;
                var pawn=Generate(kinds[i],owner);
                if(!FactionClassAssignment.EnsureClass(pawn))throw new InvalidOperationException("Academy failed to initialize "+kinds[i]);
                Place(map,center,Polar(center,rooms[i],40),pawn,record);
                if(i<3)camp.Add(pawn);else Defend(map,owner,pawn.Position,new[]{pawn});
            }
            Defend(map,guild,camp[0].Position,camp);
            record.FactionVersion=1;

            var experiments = new List<Pawn>();
            for (int i = 0; i < ExperimentCount; i++)
            {
                var pawn = Generate(ModsConfig.AnomalyActive ? "Tribal_Warrior" : "TM_Minion", faction);
                if (ModsConfig.AnomalyActive)
                {
                    MutantUtility.SetPawnAsMutantInstantly(pawn, MutantDefOf.Shambler);
                    // Native conversion can select the entity faction; retain one local hostile group.
                    pawn.SetFaction(faction);
                    var decay = pawn.mutant.Hediff.TryGetComp<HediffComp_DisappearsAndKills>();
                    if (decay != null) decay.disabled = true; // native, saved permanent-lifespan switch
                }
                Place(map, center, Polar(center, 10, 40), pawn, record);
                experiments.Add(pawn);
            }
            Defend(map, faction, experiments[0].Position, experiments);
        }

        private static Pawn Generate(string kind, Faction faction)
        {
            // The same synchronous creation guard used by the class roster prevents an unrelated
            // random class (including an advanced class) from being rolled before our foundation.
            bool previous = DebugClassRoster.Generating;
            DebugClassRoster.Generating = true;
            Pawn pawn;
            try
            {
                var blocked = TM_Data.MagicTraits.Concat(TM_Data.MightTraits).Where(t => t != null).Distinct();
                pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named(kind), faction,
                    forceGenerateNewPawn: true, canGeneratePawnRelations: false, mustBeCapableOfViolence: true,
                    prohibitedTraits: blocked));
            }
            finally { DebugClassRoster.Generating = previous; }
            if (pawn is TMPawnSummoned summoned)
            {
                summoned.validSummoning = true;
                summoned.Temporary = false;
                summoned.Spawner = null;
            }
            return pawn;
        }

        private static void Defend(Map map, Faction faction, IntVec3 point, IEnumerable<Pawn> pawns)
            => LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(point, wanderRadius: 3f,
                defendRadius: 7f, isCaravanSendable: false, addFleeToil: false), map, pawns);

        private static IntVec3 Polar(IntVec3 center, int sector, int radius)
        {
            double angle = sector * Math.PI / 12;
            return center + new IntVec3((int)Math.Round(Math.Cos(angle) * radius), 0,
                (int)Math.Round(Math.Sin(angle) * radius));
        }

        private static int Sector(IntVec3 cell, IntVec3 center)
        {
            double angle = Math.Atan2(cell.z - center.z, cell.x - center.x);
            return ((int)Math.Floor(angle * 12 / Math.PI + .5) + 24) % 24;
        }

        private static void Place(Map map, IntVec3 center, IntVec3 anchor, Pawn pawn, AcademyInhabitantsRecord record)
        {
            foreach (var cell in GenRadial.RadialCellsAround(anchor, 3f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetEdifice(map) != null
                    || cell.GetFirstPawn(map) != null || Sector(cell, center) != Sector(anchor, center)
                    || GenSpawn.WouldWipeAnythingWith(cell, Rot4.North, pawn.def, map, _ => true)) continue;
                GenSpawn.Spawn(pawn, cell, map, Rot4.North, WipeMode.Vanish);
                record.Pawns.Add(pawn);
                AcademyInhabitantsRecord.SyncDormantFlag(record);
                return;
            }
            pawn.Destroy(DestroyMode.Vanish);
            throw new InvalidOperationException("Academy has no free inhabitant cell near " + anchor);
        }
    }

    public sealed class AcademyInhabitantsRecord : MapComponent
    {
        private static Game trackedGame;
        private static readonly HashSet<Map> dormantMaps = new HashSet<Map>();

        private static void SyncGame()
        {
            Game current = Current.Game;
            if (!ReferenceEquals(current, trackedGame))
            {
                trackedGame = current;
                dormantMaps.Clear();
            }
        }

        internal static void SyncDormantFlag(AcademyInhabitantsRecord record)
        {
            if (record?.map == null) return;
            SyncGame();
            bool hasDormant = record.Generated && record.Pawns != null && record.Pawns.Count > 0
                && (record.Awakened == null || record.Awakened.Count < record.Pawns.Count);
            if (hasDormant) dormantMaps.Add(record.map);
            else dormantMaps.Remove(record.map);
        }

        internal static bool HasAnyDormant(Map map)
        {
            if (map == null) return false;
            SyncGame();
            return dormantMaps.Count > 0 && dormantMaps.Contains(map);
        }

        public bool Generated;
        public int FactionVersion;
        public List<Pawn> Pawns = new List<Pawn>();
        public List<Pawn> Awakened = new List<Pawn>();
        public AcademyInhabitantsRecord(Map map) : base(map) { }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if (Generated) Building_AcademySeal.RevealVisibleThresholds(map);
            SyncDormantFlag(this);
        }


        // This query also commits first discovery. Re-fogging or becoming hostile again
        // must never suspend a pawn that has already entered ordinary gameplay.
        public bool IsDormant(Pawn pawn)
        {
            if (!Generated || pawn == null || !pawn.Spawned || pawn.Map != map || pawn.Dead
                || Pawns == null || !Pawns.Contains(pawn) || Awakened.Contains(pawn)) return false;
            if (pawn.Faction == Faction.OfPlayer || !pawn.HostileTo(Faction.OfPlayer) || !pawn.Position.Fogged(map))
            {
                Awakened.Add(pawn);
                SyncDormantFlag(this);
                return false;
            }
            return true;
        }

        public void MigrateFactions()
        {
            if(!Generated||FactionVersion>=1)return;
            // Preserve existing pawns, learned abilities and depleted rooms. Captives,
            // recruits, mutants and corpses must not have their ownership overwritten.
            foreach(var pawn in Pawns.Where(p=>p!=null&&!p.Dead&&p.Spawned&&p.Map==map&&p.kindDef.defName=="Tribal_Warrior"&&!p.IsMutant&&!p.IsPrisoner&&p.Faction==Faction.OfAncientsHostile).ToList()){
                var offset=pawn.Position-map.Center;
                int room=AcademyLayout.Sector(offset.x,offset.z);
                var owner=ReclaimedFactions.FindOrCreate(room==2||room==15?ReclaimedFactions.Guild:ReclaimedFactions.Coven);
                pawn.SetFaction(owner);
                LordMaker.MakeNewLord(owner,new LordJob_DefendPoint(pawn.Position,wanderRadius:3f,defendRadius:7f,isCaravanSendable:false,addFleeToil:false),map,new[]{pawn});
            }
            FactionVersion=1;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref Generated, "academyInhabitantsGenerated");
            Scribe_Values.Look(ref FactionVersion, "academyFactionVersion");
            Scribe_Collections.Look(ref Pawns, "academyInhabitants", LookMode.Reference);
            Scribe_Collections.Look(ref Awakened, "academyAwakenedInhabitants", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Pawns = Pawns?.Where(p => p != null).Distinct().ToList() ?? new List<Pawn>();
                Awakened = Awakened?.Where(p => p != null).Distinct().ToList() ?? new List<Pawn>();
                SyncDormantFlag(this);
            }
        }
    }

    // Only creation-recorded, still-hostile, never-discovered Academy inhabitants
    // are held by the wards. No world pawn, colonist, ordinary raider or other map
    // is suspended. Both native tick paths are required: Tick runs jobs/pathing and
    // mutant behavior; TickInterval runs needs, health intervals and mental state.
    [HarmonyPatch(typeof(Pawn), "Tick")]
    internal static class AcademyDormantPawnTick
    {
        private sealed class MapLookupEntry
        {
            public int SeenCount = -1;
            public AcademyInhabitantsRecord Record;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Map, MapLookupEntry> RecordCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Map, MapLookupEntry>();

        private static AcademyInhabitantsRecord GetRecordFast(Map map)
        {
            var comps = map?.components;
            if (comps == null || comps.Count == 0) return null;
            var entry = RecordCache.GetOrCreateValue(map);
            if (entry.SeenCount == comps.Count && (entry.Record == null || entry.Record.map == map))
                return entry.Record;
            var found = map.GetComponent<AcademyInhabitantsRecord>();
            entry.SeenCount = comps.Count;
            entry.Record = found;
            return found;
        }

        internal static bool Prefix(Pawn __instance)
        {
            if (__instance?.Spawned != true || !AcademyInhabitantsRecord.HasAnyDormant(__instance.Map)) return true;
            var record = GetRecordFast(__instance.Map);
            if (record == null || !record.Generated || record.Pawns == null || record.Pawns.Count == 0
                || (record.Awakened != null && record.Awakened.Count >= record.Pawns.Count))
                return true;
            return !record.IsDormant(__instance);
        }
    }

    [HarmonyPatch(typeof(Pawn), "TickInterval")]
    internal static class AcademyDormantPawnInterval
    {
        private static bool Prefix(Pawn __instance) => AcademyDormantPawnTick.Prefix(__instance);
    }
}
