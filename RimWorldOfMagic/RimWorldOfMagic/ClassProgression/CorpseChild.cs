using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    internal static class CorpseChild
    {
        private static readonly HashSet<Corpse> consuming = new HashSet<Corpse>();
        private static readonly bool[] Branches = { true, false };

        internal static DisciplineProgress Path(Pawn pawn) =>
            WandererLessons.Path(pawn) is DisciplineProgress path && path.IsCorpseChild ? path : null;

        private static DisciplineDomain Domain(bool magic) => magic ? DisciplineDomain.Magic : DisciplineDomain.Might;
        internal static string BranchName(bool magic) => ("TM_ProgressionVocation_" + (magic ? Vocation.Mage : Vocation.Warrior)).Translate();

        internal static bool CanTarget(Pawn pawn, Corpse corpse)
        {
            var path = Path(pawn);
            if (path == null || path.Lessons?.Remaining > 0 || !pawn.Spawned || pawn.Dead || pawn.Downed
                || pawn.InMentalState || !pawn.IsColonistPlayerControlled || corpse?.Spawned != true
                || corpse.Destroyed || corpse.Map != pawn.Map || corpse.def?.destroyable != true
                || corpse.IsForbidden(pawn) || corpse.Position.Fogged(pawn.Map) || corpse is UnnaturalCorpse)
                return false;
            var donor = corpse.InnerPawn;
            return donor?.Dead == true && donor.RaceProps?.Humanlike == true && donor.RaceProps.IsFlesh
                && donor.Corpse == corpse && !SpiritRebirthEnergy.Marked(donor)
                && !SpiritRebirthState.TryGetPossessingSpirit(donor, out _);
        }

        internal static void SelectBody(Pawn pawn)
        {
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetCorpses = true, canTargetPawns = false, canTargetItems = false,
                canTargetBuildings = false, canTargetLocations = false,
                validator = target => CanTarget(pawn, target.Thing as Corpse)
            }, target =>
            {
                if (!(target.Thing is Corpse corpse) || !CanTarget(pawn, corpse)) return;
                var path = Path(pawn);
                Find.WindowStack.Add(new FloatMenu(Branches.Where(magic => (path.Domain & Domain(magic)) != 0)
                    .Select(magic => new FloatMenuOption(Preview(pawn, corpse, magic), () => Order(pawn, corpse, magic))).ToList()));
            });
        }

        private static string Preview(Pawn pawn, Corpse corpse, bool magic)
        {
            var path = Path(pawn);
            var donor = CorpseChildRules.Donor(corpse.InnerPawn, magic);
            var yield = CorpseChildRules.Calculate(donor.hasResource, donor.hasClass, donor.level, path.CorpseChildRank);
            double active = yield.picks > 0 && Candidates(pawn, path, corpse.InnerPawn, magic, donor.hasClass).Any()
                ? yield.activeChance : 0;
            double passive = donor.hasClass && PortableClassPassives.FromCorpse(pawn, corpse.InnerPawn, magic).Any()
                ? yield.passiveChance : 0;
            return "TM_CorpseChildPreview".Translate(BranchName(magic), yield.xp, active.ToString("P0"), passive.ToString("P0"));
        }

        private static void Order(Pawn pawn, Corpse corpse, bool magic)
        {
            if (!CanTarget(pawn, corpse) || (Path(pawn).Domain & Domain(magic)) == 0
                || !pawn.CanReserveAndReach(corpse, PathEndMode.Touch, Danger.Some))
            {
                Messages.Message("TM_CorpseChildUnavailable".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_CorpseChildConsume"), corpse);
            job.count = magic ? 1 : 2;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        private static IEnumerable<TMAbilityDef> Abilities(Pawn pawn, bool magic, bool learnedOnly)
        {
            if (magic)
            {
                var comp = pawn.GetCompAbilityUserMagic();
                var data = comp?.ExistingMagicData;
                var seen = new HashSet<TMAbilityDef>();
                if (data != null)
                {
                    foreach (var power in data.AllMagicPowersWithSkills)
                    {
                        if ((!learnedOnly || power.learned) && power.GetAbilityDef(0) is TMAbilityDef def && seen.Add(def))
                            yield return def;
                    }
                }
                if (learnedOnly)
                {
                    if (comp?.AbilityData?.Powers != null)
                    {
                        foreach (var rt in comp.AbilityData.Powers)
                        {
                            if (!(rt?.Def is TMAbilityDef raw)) continue;
                            var root = data?.AllMagicPowersWithSkills?.FirstOrDefault(p => p?.TMabilityDefs?.Contains(raw) == true)?.GetAbilityDef(0) as TMAbilityDef ?? raw;
                            if (seen.Add(root)) yield return root;
                        }
                    }
                    // Hostile pawns spawned with classic class traits (even while Beta
                    // progression is enabled) can die before MagicData marks powers learned.
                    var fallback = TM_ClassGroups.GetMagicClassGroup(pawn, data ?? new MagicData());
                    if (fallback != null)
                    {
                        foreach (var power in fallback)
                            if (power?.GetAbilityDef(0) is TMAbilityDef def && seen.Add(def)) yield return def;
                    }
                    foreach (var cls in TM_ClassState.CurrentCustomClasses(pawn, true))
                    {
                        if (cls?.classMageAbilities == null) continue;
                        foreach (var def in cls.classMageAbilities)
                            if (def != null && seen.Add(def)) yield return def;
                    }
                }
            }
            else
            {
                var comp = pawn.GetCompAbilityUserMight();
                var data = comp?.ExistingMightData;
                var seen = new HashSet<TMAbilityDef>();
                if (data != null)
                {
                    foreach (var power in data.AllMightPowersWithSkills)
                    {
                        if ((!learnedOnly || power.learned) && power.GetAbilityDef(0) is TMAbilityDef def && seen.Add(def))
                            yield return def;
                    }
                }
                if (learnedOnly)
                {
                    if (comp?.AbilityData?.Powers != null)
                    {
                        foreach (var rt in comp.AbilityData.Powers)
                        {
                            if (!(rt?.Def is TMAbilityDef raw)) continue;
                            var root = data?.AllMightPowersWithSkills?.FirstOrDefault(p => p?.TMabilityDefs?.Contains(raw) == true)?.GetAbilityDef(0) as TMAbilityDef ?? raw;
                            if (seen.Add(root)) yield return root;
                        }
                    }
                    var fallback = TM_ClassGroups.GetMightClassGroup(pawn, data ?? new MightData());
                    if (fallback != null)
                    {
                        foreach (var power in fallback)
                            if (power?.GetAbilityDef(0) is TMAbilityDef def && seen.Add(def)) yield return def;
                    }
                    foreach (var cls in TM_ClassState.CurrentCustomClasses(pawn, false))
                    {
                        if (cls?.classFighterAbilities == null) continue;
                        foreach (var def in cls.classFighterAbilities)
                            if (def != null && seen.Add(def)) yield return def;
                    }
                }
            }
        }

        private static IEnumerable<string> Candidates(Pawn pawn, DisciplineProgress path, Pawn donor, bool magic, bool classDonor)
        {
            string prefix = magic ? "M/" : "W/";
            var available = new HashSet<string>(WandererLessons.Candidates(pawn, path, includeScrolls: true));
            var source = classDonor ? Abilities(donor, magic, true)
                : Abilities(pawn, magic, false).Where(def => HasGenericScroll(def, magic));
            return source.Where(def => !def.restrictedAbility && def.bloodCost <= 0f && def.requiredNeed == null
                    && (def.requiredHediff == null || !magic
                        && (def.requiredHediff == TorannMagicDefOf.TM_ChiHD || def.requiredHediff == TorannMagicDefOf.TM_PsionicHD)))
                .Select(def => prefix + def.defName).Distinct().Where(available.Contains)
                .OrderBy(id => id, StringComparer.Ordinal);
        }

        internal static bool HasGenericScroll(TMAbilityDef ability, bool magic) =>
            ability.learnItem?.defName.StartsWith(magic ? "SpellOf_" : "SkillOf_", StringComparison.Ordinal) == true
            && (ability.learnItem.GetModExtension<DefModExtension_LearnAbilityRequiredTraits>()?.traits?.Count ?? 0) == 0;

        internal static bool Complete(Pawn pawn, Corpse corpse, bool magic)
        {
            if (!CanTarget(pawn, corpse) || !pawn.Position.InHorDistOf(corpse.Position, 1.5f)
                || (Path(pawn).Domain & Domain(magic)) == 0 || !consuming.Add(corpse)) return false;
            try
            {
                var path = Path(pawn);
                var original = corpse.InnerPawn;
                var donor = CorpseChildRules.Donor(original, magic);
                var yield = CorpseChildRules.Calculate(donor.hasResource, donor.hasClass, donor.level, path.CorpseChildRank);
                var magicData = magic ? pawn.GetCompAbilityUserMagic()?.MagicData : null;
                var mightData = magic ? null : pawn.GetCompAbilityUserMight()?.MightData;
                if (magicData == null && mightData == null) return false;
                var offer = RollOffer(pawn, path, original, magic, donor.hasClass, yield.activeChance, yield.picks);
                var passive = RollPassive(pawn, original, magic, yield.passiveChance);
                try { corpse.Destroy(DestroyMode.Vanish); }
                catch (Exception e)
                {
                    Log.Error("[RWoM] Corpse Child could not cleanly consume a corpse: " + e);
                    if (!corpse.Destroyed) return false;
                }
                if (!corpse.Destroyed) return false;
                if (offer.Count > 0) path.EnsureLessons().TryOpenOffer(offer, yield.picks);
                if (magicData != null) magicData.MagicUserXP = (int)Math.Min(int.MaxValue, (long)magicData.MagicUserXP + yield.xp);
                else mightData.MightUserXP = (int)Math.Min(int.MaxValue, (long)mightData.MightUserXP + yield.xp);
                CountMeal(pawn, path, donor.hasResource, donor.hasClass);
                if (passive != null && PortableClassPassives.Learn(pawn, passive))
                    PortableClassPassives.Notify(pawn, passive);
                Messages.Message("TM_CorpseChildFed".Translate(yield.xp, BranchName(magic)), pawn, MessageTypeDefOf.NeutralEvent, false);
                return true;
            }
            finally { consuming.Remove(corpse); }
        }

        private static List<string> RollOffer(Pawn pawn, DisciplineProgress path, Pawn donor, bool magic, bool classDonor,
            double chance, int picks)
        {
            var result = new List<string>();
            if (picks == 0) return result;
            Rand.PushState(Seed(pawn, donor));
            try
            {
                if (Rand.Value >= chance) return result;
                var candidates = Candidates(pawn, path, donor, magic, classDonor).ToList();
                int size = classDonor ? 4 : 3;
                while (result.Count < size && candidates.Count > 0)
                {
                    int i = Rand.Range(0, candidates.Count);
                    result.Add(candidates[i]);
                    candidates.RemoveAt(i);
                }
                return result;
            }
            finally { Rand.PopState(); }
        }

        private static int Seed(Pawn pawn, Pawn donor) => unchecked(pawn.thingIDNumber * 397 ^ donor.thingIDNumber);

        private static TMAbilityDef RollPassive(Pawn pawn, Pawn donor, bool magic, double chance)
        {
            if (chance <= 0) return null;
            Rand.PushState(Seed(pawn, donor) ^ 0x15B3A123);
            try
            {
                if (Rand.Value >= chance) return null;
                var candidates = PortableClassPassives.FromCorpse(pawn, donor, magic).ToList();
                return candidates.Count == 0 ? null : candidates[Rand.Range(0, candidates.Count)];
            }
            finally { Rand.PopState(); }
        }

        private static void CountMeal(Pawn pawn, DisciplineProgress path, bool hasResource, bool hasClass)
        {
            if (path.CorpseChildMeals < int.MaxValue) path.CorpseChildMeals++;
            if (hasResource && path.CorpseChildGiftedMeals < int.MaxValue) path.CorpseChildGiftedMeals++;
            if (hasClass && path.CorpseChildClassMeals < int.MaxValue) path.CorpseChildClassMeals++;
            var stage = path.Stage;
            string trial = null;
            if (stage == InitiationStage.Foundation && path.CorpseChildMeals >= 3) trial = "rwom.corpsechild.firstmeals";
            if (stage == InitiationStage.Adept && path.CorpseChildGiftedMeals >= 2) trial = "rwom.corpsechild.gifted";
            if (stage == InitiationStage.Master && path.CorpseChildClassMeals >= 3) trial = "rwom.corpsechild.trained";
            if (trial != null && path.RecordCompletedTrial(trial)
                && ClassIdentity.Component(pawn).State.TryAdvanceAfterTrial(path.ClassId, stage, trial))
                ClassIdentity.Component(pawn)?.SynchronizeHealthDisplay();
        }

        internal static bool Upgrade(Pawn pawn, bool magic, int expected)
        {
            var path = Path(pawn);
            if (path == null || pawn.Dead || expected < 0 || path.CorpseChildRank != expected
                || expected >= CorpseChildRules.MaxFoundationRank || (path.Domain & Domain(magic)) == 0) return false;
            if (magic)
            {
                var data = pawn.GetCompAbilityUserMagic()?.ExistingMagicData;
                if (data == null || data.MagicAbilityPoints < 5) return false;
                data.MagicAbilityPoints -= 5;
            }
            else
            {
                var data = pawn.GetCompAbilityUserMight()?.ExistingMightData;
                if (data == null || data.MightAbilityPoints < 5) return false;
                data.MightAbilityPoints -= 5;
            }
            path.CorpseChildRank++;
            return true;
        }
    }

    public sealed class JobDriver_CorpseChildConsume : JobDriver
    {
        private Corpse Body => job.targetA.Thing as Corpse;
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            CorpseChild.CanTarget(pawn, Body) && pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() => !CorpseChild.CanTarget(pawn, Body));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            yield return Toils_General.Wait(180, TargetIndex.A).WithProgressBarToilDelay(TargetIndex.A);
            yield return Toils_General.Do(() =>
            {
                if ((job.count != 1 && job.count != 2) || !CorpseChild.Complete(pawn, Body, job.count == 1))
                    EndJobWith(JobCondition.Incompletable);
            });
        }
    }
}
