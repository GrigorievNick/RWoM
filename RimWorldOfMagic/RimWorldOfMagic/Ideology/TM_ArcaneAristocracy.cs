using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using TorannMagic.Enchantment;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using Verse;
using Verse.AI;

namespace TorannMagic.Ideology
{
    // Arcane Aristocracy meme (Ideology only): defs in Defs/Ideology/TM_ArcaneAristocracy.xml.
    [DefOf]
    public static class TM_ArcaneAristocracyDefOf
    {
        [MayRequireIdeology] public static MemeDef TM_ArcaneAristocracy;
        [MayRequireIdeology] public static PreceptDef TM_AA_Labor_Required;
        [MayRequireIdeology] public static PreceptDef TM_AA_Kin_Required;

        [MayRequireIdeology] public static ThoughtDef TM_AA_Chores;
        [MayRequireIdeology] public static ThoughtDef TM_AA_FieldWork;
        [MayRequireIdeology] public static ThoughtDef TM_AA_AnimalChores;
        [MayRequireIdeology] public static ThoughtDef TM_AA_Craft;
        [MayRequireIdeology] public static ThoughtDef TM_AA_Research;
        [MayRequireIdeology] public static ThoughtDef TM_AA_TameTrain;
        [MayRequireIdeology] public static ThoughtDef TM_AA_Spell;
        [MayRequireIdeology] public static ThoughtDef TM_AA_Melee;
        [MayRequireIdeology] public static ThoughtDef TM_AA_CookedPlain;
        [MayRequireIdeology] public static ThoughtDef TM_AA_CookedLavish;
        [MayRequireIdeology] public static ThoughtDef TM_AA_TailoredPlain;
        [MayRequireIdeology] public static ThoughtDef TM_AA_TailoredMagic;

        [MayRequireIdeology] public static ThoughtDef TM_AA_KinDied;
        [MayRequireIdeology] public static ThoughtDef TM_AA_WitnessedKinDeath;
        [MayRequireIdeology] public static ThoughtDef TM_AA_KinLost;
        [MayRequireIdeology] public static HistoryEventDef TM_AA_ObservedKinCorpse;
        [MayRequireIdeology] public static HistoryEventDef TM_AA_ObservedRottingKinCorpse;

        static TM_ArcaneAristocracyDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(TM_ArcaneAristocracyDefOf));
        }
    }

    public enum AA_Relation
    {
        Kin,
        Vanilla,
        Outsider
    }

    public static class ArcaneAristocracy
    {
        private static readonly HashSet<string> loggedErrors = new HashSet<string>();

        public static bool Labor(Pawn p) => Has(p, TM_ArcaneAristocracyDefOf.TM_AA_Labor_Required);
        public static bool KinFaith(Pawn p) => Has(p, TM_ArcaneAristocracyDefOf.TM_AA_Kin_Required);

        private static bool Has(Pawn p, PreceptDef def)
        {
            if (def == null || p?.RaceProps == null || !p.RaceProps.Humanlike || p is TMPawnGolem)
            {
                return false;
            }
            Ideo ideo = p.Ideo;
            return ideo != null && ideo.HasPrecept(def);
        }

        // Kin = same ideoligion (any faction); vanilla = our unconverted colonists and slaves; outsider = everyone else.
        public static AA_Relation Classify(Pawn observer, Pawn dead)
        {
            if (observer == null || dead == null || dead == observer)
            {
                return AA_Relation.Vanilla;
            }
            if (dead.Ideo != null && dead.Ideo == observer.Ideo)
            {
                return AA_Relation.Kin;
            }
            if (dead.RaceProps != null && dead.RaceProps.Humanlike && dead.Faction != null && dead.Faction.IsPlayer)
            {
                return AA_Relation.Vanilla;
            }
            return AA_Relation.Outsider;
        }

        public static void Gain(Pawn p, ThoughtDef def)
        {
            if (def != null && p?.needs?.mood?.thoughts?.memories != null)
            {
                p.needs.mood.thoughts.memories.TryGainMemory(def);
            }
        }

        public static Pawn ArgPawn(HistoryEvent ev, string name)
        {
            if (ev.args.TryGetArg(name, out Pawn p))
            {
                return p;
            }
            if (ev.args.TryGetArg(name, out Corpse c))
            {
                return c.InnerPawn;
            }
            return null;
        }

        public static void ErrorOnce(string site, Exception e)
        {
            if (loggedErrors.Add(site))
            {
                Compatibility.TM_Log.Error("ArcaneAristocracy", site + " failed", e);
            }
        }
    }

    // Work moods: Arcane Aristocracy followers dislike menial work and enjoy noble work.
    public static class AA_Work
    {
        private static WorkTypeDef hauling;
        private static WorkTypeDef cleaning;
        private static WorkTypeDef growing;
        private static WorkTypeDef cutting;
        private static WorkTypeDef construction;
        private static WorkTypeDef handling;
        private static WorkTypeDef crafting;
        private static WorkTypeDef smithing;
        private static WorkTypeDef tailoring;
        private static bool resolved;

        // research and melee: at most one memory per pawn per in-game hour / half hour of activity
        private static readonly Dictionary<int, int> LastResearch = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> LastMelee = new Dictionary<int, int>();

        public static void ClearCaches()
        {
            LastResearch.Clear();
            LastMelee.Clear();
        }

        public static void Resolve()
        {
            if (resolved)
            {
                return;
            }
            resolved = true;
            hauling = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Hauling");
            cleaning = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Cleaning");
            growing = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Growing");
            cutting = DefDatabase<WorkTypeDef>.GetNamedSilentFail("PlantCutting");
            construction = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Construction");
            handling = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Handling");
            crafting = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Crafting");
            smithing = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Smithing");
            tailoring = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Tailoring");
        }

        public static ThoughtDef ForJob(WorkGiverDef wg)
        {
            Resolve();
            WorkTypeDef wt = wg.workType;
            if (wt == hauling || wt == cleaning)
            {
                return TM_ArcaneAristocracyDefOf.TM_AA_Chores;
            }
            if (wt == growing || wt == cutting)
            {
                return TM_ArcaneAristocracyDefOf.TM_AA_FieldWork;
            }
            if (wt == construction)
            {
                return TM_ArcaneAristocracyDefOf.TM_AA_Craft; // includes material deliveries
            }
            if (wt == handling)
            {
                if (wg.defName == "Tame" || wg.defName == "Train")
                {
                    return TM_ArcaneAristocracyDefOf.TM_AA_TameTrain;
                }
                if (wg.defName != "TakeToPen" && wg.defName != "ReleaseToWild")
                {
                    return TM_ArcaneAristocracyDefOf.TM_AA_AnimalChores; // roping after taming is neutral
                }
            }
            return null;
        }

        public static ThoughtDef ForBill(Pawn p, List<Thing> products)
        {
            Resolve();
            WorkTypeDef wt = p.CurJob?.workGiverDef?.workType;
            foreach (Thing thing in products)
            {
                ThingDef d = thing?.def;
                if (d == null)
                {
                    continue;
                }
                if (d.ingestible != null && d.ingestible.preferability >= FoodPreferability.MealAwful
                    && d.ingestible.preferability <= FoodPreferability.MealLavish)
                {
                    FoodPreferability pref = d.ingestible.preferability;
                    if (pref == FoodPreferability.MealLavish)
                    {
                        return TM_ArcaneAristocracyDefOf.TM_AA_CookedLavish;
                    }
                    return pref == FoodPreferability.MealFine ? null : TM_ArcaneAristocracyDefOf.TM_AA_CookedPlain;
                }
                if (d.IsApparel && wt == tailoring)
                {
                    return IsMagical(thing) ? TM_ArcaneAristocracyDefOf.TM_AA_TailoredMagic : TM_ArcaneAristocracyDefOf.TM_AA_TailoredPlain;
                }
                if (wt != null && (wt == crafting || wt == smithing || wt == tailoring))
                {
                    return TM_ArcaneAristocracyDefOf.TM_AA_Craft;
                }
            }
            return null;
        }

        // A garment is magical if it comes from Rimworld of Magic or carries a live enchantment.
        private static bool IsMagical(Thing thing)
        {
            string pkg = thing.def.modContentPack?.PackageId;
            if (pkg != null && pkg.IndexOf("torann", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            CompEnchantedItem comp = thing.TryGetComp<CompEnchantedItem>();
            return comp != null && comp.HasEnchantment;
        }

        public static bool ResearchDue(Pawn p) => Due(LastResearch, p, GenDate.TicksPerHour);
        public static bool MeleeDue(Pawn p) => Due(LastMelee, p, GenDate.TicksPerHour / 2);

        private static bool Due(Dictionary<int, int> map, Pawn p, int interval)
        {
            int now = Find.TickManager.TicksGame;
            if (map.TryGetValue(p.thingIDNumber, out int last) && now - last < interval && now >= last)
            {
                return false;
            }
            map[p.thingIDNumber] = now;
            return true;
        }
    }

    // The finished job is still current in this prefix.
    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.EndCurrentJob))]
    internal static class AA_EndCurrentJob_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Prefix(Pawn_JobTracker __instance, JobCondition __0, Pawn ___pawn)
        {
            try
            {
                WorkGiverDef wg = __instance.curJob?.workGiverDef;
                if (__0 == JobCondition.Succeeded && wg?.workType != null && ArcaneAristocracy.Labor(___pawn))
                {
                    ArcaneAristocracy.Gain(___pawn, AA_Work.ForJob(wg));
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("job mood", e);
            }
        }
    }

    // Meals, garments and crafted goods.
    [HarmonyPatch(typeof(RecordsUtility), nameof(RecordsUtility.Notify_BillDone))]
    internal static class AA_BillDone_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(Pawn __0, List<Thing> __1)
        {
            try
            {
                if (__1 != null && __1.Count > 0 && ArcaneAristocracy.Labor(__0))
                {
                    ArcaneAristocracy.Gain(__0, AA_Work.ForBill(__0, __1));
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("bill mood", e);
            }
        }
    }

    [HarmonyPatch(typeof(ResearchManager), nameof(ResearchManager.ResearchPerformed))]
    internal static class AA_ResearchPerformed_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(Pawn __1)
        {
            try
            {
                if (ArcaneAristocracy.Labor(__1) && AA_Work.ResearchDue(__1))
                {
                    ArcaneAristocracy.Gain(__1, TM_ArcaneAristocracyDefOf.TM_AA_Research);
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("research mood", e);
            }
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Learn))]
    internal static class AA_SkillLearn_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(SkillRecord __instance, float __0, bool __1, Pawn ___pawn)
        {
            try
            {
                if (__0 > 0f && !__1 && __instance.def == SkillDefOf.Melee && ArcaneAristocracy.Labor(___pawn) && AA_Work.MeleeDue(___pawn))
                {
                    ArcaneAristocracy.Gain(___pawn, TM_ArcaneAristocracyDefOf.TM_AA_Melee);
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("melee mood", e);
            }
        }
    }

    [HarmonyPatch(typeof(MagicAbility), nameof(MagicAbility.PostAbilityAttempt))]
    internal static class AA_SpellCast_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(MagicAbility __instance)
        {
            try
            {
                Pawn p = __instance?.Pawn;
                if (ArcaneAristocracy.Labor(p))
                {
                    ArcaneAristocracy.Gain(p, TM_ArcaneAristocracyDefOf.TM_AA_Spell);
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("spell mood", e);
            }
        }
    }

    public class ThoughtWorker_AA_Automation : ThoughtWorker_Precept
    {
        private static readonly Dictionary<int, KeyValuePair<int, int>> Cache = new Dictionary<int, KeyValuePair<int, int>>();
        private static TrainableDef haul;
        private static TrainableDef rescue;

        public static void ClearCache()
        {
            Cache.Clear();
        }

        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (p is TMPawnGolem || p.RaceProps == null || !p.RaceProps.Humanlike)
            {
                return false;
            }
            int n = Count(p);
            if (n <= 0)
            {
                return ThoughtState.ActiveAtStage(0);
            }
            return ThoughtState.ActiveAtStage(n >= 3 ? 2 : 1);
        }

        private static int Count(Pawn p)
        {
            Map map = p.MapHeld;
            if (map == null)
            {
                Caravan caravan = p.GetCaravan();
                if (caravan == null)
                {
                    return 1; // off-map and not in a caravan (e.g. in transit): stay positive
                }
                int c = 0;
                foreach (Pawn a in caravan.PawnsListForReading)
                {
                    if (IsAutomaton(a))
                    {
                        c++;
                    }
                }
                return c;
            }
            int now = Find.TickManager.TicksGame;
            if (Cache.TryGetValue(map.uniqueID, out KeyValuePair<int, int> e) && now - e.Key < 250 && now >= e.Key)
            {
                return e.Value;
            }
            int count = 0;
            foreach (Pawn a in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (IsAutomaton(a))
                {
                    count++;
                }
            }
            Cache[map.uniqueID] = new KeyValuePair<int, int>(now, count);
            return count;
        }

        // Golems (RoM and Epochs Golems), mechanoids, and animals trained to haul or rescue.
        public static bool IsAutomaton(Pawn a)
        {
            if (a == null || a.Dead || a.Faction == null || !a.Faction.IsPlayer)
            {
                return false;
            }
            if (a is TMPawnGolem || (a.def.defName != null && a.def.defName.StartsWith("DV_Golem_", StringComparison.Ordinal)))
            {
                return true;
            }
            if (a.RaceProps == null)
            {
                return false;
            }
            if (a.RaceProps.IsMechanoid)
            {
                return true;
            }
            if (a.RaceProps.Animal && a.training != null)
            {
                if (haul == null)
                {
                    haul = DefDatabase<TrainableDef>.GetNamedSilentFail("Haul");
                }
                if (rescue == null)
                {
                    rescue = DefDatabase<TrainableDef>.GetNamedSilentFail("Rescue");
                }
                return (haul != null && a.training.HasLearned(haul)) || (rescue != null && a.training.HasLearned(rescue));
            }
            return false;
        }
    }

    public class ThoughtWorker_AA_BondedServant : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (p is TMPawnGolem || p.RaceProps == null || !p.RaceProps.Humanlike)
            {
                return false;
            }
            if (p.mechanitor != null && p.mechanitor.OverseenPawns.Count > 0)
            {
                return true;
            }
            Map map = p.MapHeld;
            if (map == null)
            {
                return false;
            }
            foreach (Pawn a in map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer))
            {
                if (a is TMPawnGolem && GolemStanceUtil.Master(a) == p)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public class ThoughtWorker_AA_Blade : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            ThingWithComps w = p.equipment?.Primary;
            if (w == null || p.RaceProps == null || !p.RaceProps.Humanlike)
            {
                return false;
            }
            if (w.def.IsRangedWeapon)
            {
                return ThoughtState.ActiveAtStage(1);
            }
            if (w.def.IsMeleeWeapon && p.skills != null && p.skills.GetSkill(SkillDefOf.Melee).Level >= 8)
            {
                return ThoughtState.ActiveAtStage(0);
            }
            return false;
        }
    }

    public class ThoughtWorker_AA_HumanLeather : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p) => WearsHumanLeather(p);

        public static bool WearsHumanLeather(Pawn p)
        {
            ThingDef leather = ThingDefOf.Human?.race?.leatherDef;
            List<Apparel> worn = p?.apparel?.WornApparel;
            if (leather == null || worn == null)
            {
                return false;
            }
            for (int i = 0; i < worn.Count; i++)
            {
                if (worn[i].Stuff == leather)
                {
                    return true;
                }
            }
            return false;
        }
    }

    // The vanilla human leather precept moods are replaced by ours for followers of the meme.
    [HarmonyPatch(typeof(ThoughtWorker_Precept_HumanLeatherApparel), "ShouldHaveThought")]
    internal static class AA_HumanLeather_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(Pawn __0, ref ThoughtState __result)
        {
            if (__result.Active && ArcaneAristocracy.KinFaith(__0))
            {
                __result = false;
            }
        }
    }

    // Butchering kin: only for kin of the doer.
    public class PreceptComp_AA_KinSelfTook : PreceptComp_SelfTookMemoryThought
    {
        public override void Notify_MemberTookAction(HistoryEvent ev, Precept precept, bool canApplySelfTookThoughts)
        {
            if (ev.def != eventDef)
            {
                return;
            }
            Pawn doer = ArcaneAristocracy.ArgPawn(ev, HistoryEventArgsNames.Doer);
            Pawn victim = ArcaneAristocracy.ArgPawn(ev, HistoryEventArgsNames.Victim);
            if (ArcaneAristocracy.Classify(doer, victim) == AA_Relation.Kin)
            {
                base.Notify_MemberTookAction(ev, precept, canApplySelfTookThoughts);
            }
        }
    }

    // Butchered or executed kin: only for kin of the witness.
    public class PreceptComp_AA_KinKnows : PreceptComp_KnowsMemoryThought
    {
        public override void Notify_MemberWitnessedAction(HistoryEvent ev, Precept precept, Pawn member)
        {
            if (ev.def != eventDef)
            {
                return;
            }
            Pawn victim = ArcaneAristocracy.ArgPawn(ev, HistoryEventArgsNames.Victim) ?? AA_Executed_Patch.Victim;
            if (ArcaneAristocracy.Classify(member, victim) == AA_Relation.Kin)
            {
                base.Notify_MemberWitnessedAction(ev, precept, member);
            }
        }
    }

    // Death moods by who died: kin get ours, outsiders get none, our unconverted colonists keep vanilla.
    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new[] { typeof(Thought_Memory), typeof(Pawn) })]
    internal static class AA_DeathMemory_Patch
    {
        private static Dictionary<ThoughtDef, ThoughtDef> kinSwap;

        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static Dictionary<ThoughtDef, ThoughtDef> Swap()
        {
            if (kinSwap != null)
            {
                return kinSwap;
            }
            kinSwap = new Dictionary<ThoughtDef, ThoughtDef>();
            Add("KnowColonistDied", TM_ArcaneAristocracyDefOf.TM_AA_KinDied);
            Add("WitnessedDeathAlly", TM_ArcaneAristocracyDefOf.TM_AA_WitnessedKinDeath);
            Add("WitnessedDeathNonAlly", TM_ArcaneAristocracyDefOf.TM_AA_WitnessedKinDeath);
            Add("WitnessedDeathFamily", TM_ArcaneAristocracyDefOf.TM_AA_WitnessedKinDeath);
            Add("ColonistLost", TM_ArcaneAristocracyDefOf.TM_AA_KinLost);
            return kinSwap;
        }

        private static void Add(string vanilla, ThoughtDef kin)
        {
            ThoughtDef v = DefDatabase<ThoughtDef>.GetNamedSilentFail(vanilla);
            if (v != null && kin != null)
            {
                kinSwap[v] = kin;
            }
        }

        private static bool Prefix(MemoryThoughtHandler __instance, Thought_Memory __0, Pawn __1)
        {
            try
            {
                if (__0?.def == null || __1 == null || !Swap().TryGetValue(__0.def, out ThoughtDef kin))
                {
                    return true;
                }
                Pawn observer = __instance.pawn;
                if (!ArcaneAristocracy.KinFaith(observer))
                {
                    return true;
                }
                switch (ArcaneAristocracy.Classify(observer, __1))
                {
                    case AA_Relation.Vanilla:
                        return true;
                    case AA_Relation.Outsider:
                        return false;
                    default:
                        if (ThoughtMaker.MakeThought(kin) is Thought_Memory m)
                        {
                            __instance.TryGainMemory(m, __1);
                        }
                        return false;
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("death mood", e);
                return true;
            }
        }
    }

    // Kin corpses horrify, outsiders' corpses mean nothing.
    [HarmonyPatch(typeof(Corpse), nameof(Corpse.GiveObservedHistoryEvent))]
    internal static class AA_ObservedCorpse_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix(Corpse __instance, Pawn __0, ref HistoryEventDef __result)
        {
            try
            {
                if (__result == null || !ArcaneAristocracy.KinFaith(__0))
                {
                    return;
                }
                bool rotting = __result.defName == "ObservedLayingRottingCorpse";
                if (!rotting && __result.defName != "ObservedLayingCorpse")
                {
                    return;
                }
                AA_Relation relation = ArcaneAristocracy.Classify(__0, __instance.InnerPawn);
                if (relation == AA_Relation.Kin)
                {
                    __result = rotting ? TM_ArcaneAristocracyDefOf.TM_AA_ObservedRottingKinCorpse : TM_ArcaneAristocracyDefOf.TM_AA_ObservedKinCorpse;
                }
                else if (relation == AA_Relation.Outsider)
                {
                    __result = null;
                }
            }
            catch (Exception e)
            {
                ArcaneAristocracy.ErrorOnce("corpse mood", e);
            }
        }
    }

    // Vanilla butchering moods for followers: only our unconverted colonists' bodies use them.
    [HarmonyPatch(typeof(PreceptComp_SelfTookMemoryThought), nameof(PreceptComp_SelfTookMemoryThought.Notify_MemberTookAction))]
    internal static class AA_ButcheredSelf_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static bool Prefix(PreceptComp_SelfTookMemoryThought __instance, HistoryEvent __0)
        {
            if (__instance is PreceptComp_AA_KinSelfTook || __0.def != HistoryEventDefOf.ButcheredHuman)
            {
                return true;
            }
            Pawn doer = ArcaneAristocracy.ArgPawn(__0, HistoryEventArgsNames.Doer);
            if (!ArcaneAristocracy.KinFaith(doer))
            {
                return true;
            }
            return ArcaneAristocracy.Classify(doer, ArcaneAristocracy.ArgPawn(__0, HistoryEventArgsNames.Victim)) == AA_Relation.Vanilla;
        }
    }

    [HarmonyPatch(typeof(PreceptComp_KnowsMemoryThought), nameof(PreceptComp_KnowsMemoryThought.Notify_MemberWitnessedAction))]
    internal static class AA_ButcheredKnows_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static bool Prefix(PreceptComp_KnowsMemoryThought __instance, HistoryEvent __0, Pawn __2)
        {
            if (__instance is PreceptComp_AA_KinKnows || __0.def != HistoryEventDefOf.ButcheredHuman || !ArcaneAristocracy.KinFaith(__2))
            {
                return true;
            }
            return ArcaneAristocracy.Classify(__2, ArcaneAristocracy.ArgPawn(__0, HistoryEventArgsNames.Victim)) == AA_Relation.Vanilla;
        }
    }

    // Execution events carry no victim arg: remember the victim while the thoughts are given.
    [HarmonyPatch(typeof(ThoughtUtility), nameof(ThoughtUtility.GiveThoughtsForPawnExecuted))]
    internal static class AA_Executed_Patch
    {
        public static Pawn Victim;

        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Prefix(Pawn __0)
        {
            Victim = __0;
        }

        // a void finalizer leaves any exception as it was
        private static void Finalizer()
        {
            Victim = null;
        }
    }

    // Clear static mood/count caches whenever a game starts or loads so IDs never collide across saves.
    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
    internal static class AA_ResetCachesOnNewGame_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix()
        {
            AA_Work.ClearCaches();
            ThoughtWorker_AA_Automation.ClearCache();
        }
    }

    [HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame))]
    internal static class AA_ResetCachesOnLoadGame_Patch
    {
        private static bool Prepare() => ModsConfig.IdeologyActive;

        private static void Postfix()
        {
            AA_Work.ClearCaches();
            ThoughtWorker_AA_Automation.ClearCache();
        }
    }
}
