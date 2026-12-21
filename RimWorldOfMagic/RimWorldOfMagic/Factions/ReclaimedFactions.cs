using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Factions
{
    public static class ReclaimedFactions
    {
        public const string Coven = "TM_DarkCoven";
        public const string Order = "TM_WarriorOrder";
        public const string Guild = "TM_AssassinGuild";
        public const string Hunters = "TM_MageHunters";
        public static readonly string[] Ids = { Coven, Order, Guild };
        public static bool IsOccupierPair(string a,string b) => a!=b && (a==Coven||a==Guild) && (b==Coven||b==Guild);
        public static Faction FindOrCreate(string id)
        {
            var def=DefDatabase<FactionDef>.GetNamed(id);
            // Defeated factions are still identities: never recreate them on loading.
            var found=Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f=>f.def==def);
            if(found!=null)return found;
            FactionGenerator.CreateFactionAndAddToManager(def);
            return Find.FactionManager.AllFactionsListForReading.First(f=>f.def==def);
        }
        public static void AddMissingOnce()
        {
            foreach(var id in Ids)FindOrCreate(id);
        }
    }

    [HarmonyPatch(typeof(Faction),nameof(Faction.TryMakeInitialRelationsWith))]
    internal static class AcademyOccupierRelations
    {
        static void Prefix(Faction __instance,Faction other,out bool __state)
            => __state=other!=null && __instance!=other && __instance.RelationWith(other,true)==null;
        static void Postfix(Faction __instance,Faction other,bool __state)
        {
            if(!__state||!ReclaimedFactions.IsOccupierPair(__instance.def.defName,other.def.defName))return;
            var a=__instance.RelationWith(other);var b=other.RelationWith(__instance);
            a.baseGoodwill=b.baseGoodwill=0;a.kind=b.kind=FactionRelationKind.Neutral;
        }
    }

    public sealed class GameComponent_ReclaimedFactions : GameComponent
    {
        private bool initialized;
        private bool huntersInitialized;
        public GameComponent_ReclaimedFactions(Game game) { }
        public override void ExposeData()
        {
            Scribe_Values.Look(ref initialized,"reclaimedFactionsInitialized");
            Scribe_Values.Look(ref huntersInitialized,"mageHuntersInitialized");
        }
        // World creation already respects the player's selected faction list.
        public override void StartedNewGame()
        {
            ModOptions.ModFactionTechSettings.ApplyAll();
            initialized = huntersInitialized = true;
        }
        public override void LoadedGame()
        {
            LongEventHandler.ExecuteWhenFinished(()=>{
                ModOptions.ModFactionTechSettings.ApplyAll();
                if(!initialized){ReclaimedFactions.AddMissingOnce();initialized=true;}
                if (!huntersInitialized && DefDatabase<FactionDef>.GetNamedSilentFail(ReclaimedFactions.Hunters) != null)
                {
                    ReclaimedFactions.FindOrCreate(ReclaimedFactions.Hunters);
                    huntersInitialized = true;
                }
                foreach(var map in Find.Maps)
                    map.GetComponent<Scenarios.Academy.AcademyInhabitantsRecord>()?.MigrateFactions();
            });
        }
    }
}
