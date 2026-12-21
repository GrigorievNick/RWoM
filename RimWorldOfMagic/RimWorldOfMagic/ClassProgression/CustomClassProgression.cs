using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.ClassProgression
{
    // Generic Beta Class Progression bridge for third-party / addon TM_CustomClass
    // definitions (such as Kure's Rimworld of Magic Class Expansion Pack).
    // Synthesizes deterministic ClassDisciplineDef profiles without mutating
    // DefDatabase, preserves all existing classic learned/level data on import,
    // and supports Foundation -> Adept -> Master -> Ascended progression for
    // Mage, Might, and Dual (WarriorMage) custom classes.
    public static class CustomClassProgression
    {
        public const string Prefix = "custom.";

        private static List<TM_CustomClass> cachedSourceRef;
        private static int cachedSourceCount = -1;
        private static Dictionary<string, ClassDisciplineDef> cachedById;
        private static Dictionary<TraitDef, ClassDisciplineDef> cachedByTrait;
        private static List<ClassDisciplineDef> cachedAll;

        public static bool IsCustomProfileId(string id)
            => !string.IsNullOrEmpty(id) && id.StartsWith(Prefix, StringComparison.Ordinal);

        public static string ProfileIdFor(TraitDef trait)
            => trait == null ? null : Prefix + trait.defName;

        public static bool IsActiveBetaCustomClass(Pawn pawn, TraitDef trait)
            => trait != null && ClassIdentity.TryGetState(pawn, out var state)
                && state.Find(ProfileIdFor(trait)) != null;

        public static int RequiredLevelForNextStage(InitiationStage current)
        {
            switch (current)
            {
                case InitiationStage.Foundation: return 5;
                case InitiationStage.Adept: return 12;
                case InitiationStage.Master: return 20;
                default: return int.MaxValue;
            }
        }

        private static bool IsBuiltInTrait(TraitDef trait)
        {
            if (trait == null) return true;
            if (DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Any(d => d?.legacyTrait == trait))
                return true;
            if (TM_ClassGroups.MagicEntriesField.Any(e => e.trait == trait.defName)
                || TM_ClassGroups.MightEntriesField.Any(e => e.trait == trait.defName))
                return true;
            return false;
        }

        private static void EnsureCache()
        {
            var source = TM_ClassUtility.CustomClasses;
            int count = source?.Count ?? 0;
            if (cachedAll != null && ReferenceEquals(source, cachedSourceRef) && count == cachedSourceCount)
                return;

            cachedSourceRef = source;
            cachedSourceCount = count;
            cachedById = new Dictionary<string, ClassDisciplineDef>(StringComparer.Ordinal);
            cachedByTrait = new Dictionary<TraitDef, ClassDisciplineDef>();
            cachedAll = new List<ClassDisciplineDef>();

            if (source == null) return;
            foreach (var cls in source)
            {
                if (cls?.classTrait == null) continue;
                if (!cls.isMage && !cls.isFighter) continue;
                if (IsBuiltInTrait(cls.classTrait)) continue;
                if (cachedByTrait.ContainsKey(cls.classTrait)) continue;

                var profile = BuildProfile(cls);
                cachedById[profile.profileId] = profile;
                cachedByTrait[cls.classTrait] = profile;
                cachedAll.Add(profile);
            }
        }

        internal static void InvalidateCache()
        {
            cachedAll = null;
            cachedById = null;
            cachedByTrait = null;
            cachedSourceRef = null;
            cachedSourceCount = -1;
        }

        public static IReadOnlyList<ClassDisciplineDef> AllProfiles()
        {
            EnsureCache();
            return cachedAll;
        }

        public static ClassDisciplineDef Profile(string id)
        {
            if (!IsCustomProfileId(id)) return null;
            EnsureCache();
            return cachedById != null && cachedById.TryGetValue(id, out var profile) ? profile : null;
        }

        public static ClassDisciplineDef ProfileForTrait(TraitDef trait)
        {
            if (trait == null) return null;
            EnsureCache();
            return cachedByTrait != null && cachedByTrait.TryGetValue(trait, out var profile) ? profile : null;
        }

        public static TM_CustomClass FindClassByProfileId(string id)
        {
            var profile = Profile(id);
            if (profile?.legacyTrait == null) return null;
            return TM_ClassUtility.CustomClasses?.FirstOrDefault(c => c?.classTrait == profile.legacyTrait);
        }

        public static TM_CustomClass FindClassByTrait(TraitDef trait)
        {
            if (trait == null || IsBuiltInTrait(trait)) return null;
            return TM_ClassUtility.CustomClasses?.FirstOrDefault(c => c?.classTrait == trait);
        }

        public static string DisplayLabel(TM_CustomClass cls)
        {
            if (cls?.classTrait == null) return "?";
            var deg = cls.classTrait.degreeDatas?.FirstOrDefault(d => d.degree == cls.traitDegree)
                ?? cls.classTrait.degreeDatas?.FirstOrDefault(d => !string.IsNullOrEmpty(d.label));
            return deg?.label ?? cls.classTrait.label ?? cls.classTrait.defName;
        }

        private static ClassDisciplineDef BuildProfile(TM_CustomClass cls)
        {
            string id = ProfileIdFor(cls.classTrait);
            DisciplineDomain domain = cls.isMage && cls.isFighter
                ? DisciplineDomain.WarriorMage
                : cls.isMage ? DisciplineDomain.Magic : DisciplineDomain.Might;

            var profile = new ClassDisciplineDef
            {
                defName = "TM_Discipline_Custom_" + cls.classTrait.defName,
                label = DisplayLabel(cls),
                profileId = id,
                domain = domain,
                legacyTrait = cls.classTrait,
                magicPowerList = cls.isMage ? "magicPowerCustom" : null,
                foundationBook = cls.fullScript ?? cls.tornScript,
                adeptTrialId = id + ".stage.Adept",
                masterTrialId = id + ".stage.Master",
                spells = new List<DisciplineSpell>()
            };

            if (cls.isMage && cls.classMageAbilities != null)
                AppendStagedAbilities(profile.spells, DeduplicateBaseAbilities(cls.classMageAbilities));
            if (cls.isFighter && cls.classFighterAbilities != null)
                AppendStagedAbilities(profile.spells, DeduplicateBaseAbilities(cls.classFighterAbilities));

            return profile;
        }

        private static List<TMAbilityDef> DeduplicateBaseAbilities(List<TMAbilityDef> raw)
        {
            var unique = new List<TMAbilityDef>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var rawNames = new HashSet<string>(raw.Where(a => a != null).Select(a => a.defName), StringComparer.Ordinal);
            foreach (var ab in raw)
            {
                if (ab == null || !seen.Add(ab.defName)) continue;
                if (IsRankVariantOfPresentBase(ab.defName, rawNames)) continue;
                unique.Add(ab);
            }
            return unique;
        }

        private static bool IsRankVariantOfPresentBase(string defName, HashSet<string> allNames)
        {
            foreach (string suffix in new[] { "_III", "_II", "_I" })
            {
                if (defName.EndsWith(suffix, StringComparison.Ordinal))
                {
                    string baseName = defName.Substring(0, defName.Length - suffix.Length);
                    if (allNames.Contains(baseName)) return true;
                }
            }
            return false;
        }

        private static void AppendStagedAbilities(List<DisciplineSpell> target, List<TMAbilityDef> abilities)
        {
            int n = abilities.Count;
            if (n == 0) return;
            for (int i = 0; i < n; i++)
            {
                InitiationStage stage;
                if (n <= 2)
                {
                    stage = InitiationStage.Foundation;
                }
                else if (n == 3)
                {
                    stage = i == 0 ? InitiationStage.Foundation : i == 1 ? InitiationStage.Adept : InitiationStage.Master;
                }
                else
                {
                    int foundationCount = Math.Max(2, (n + 3) / 4);
                    int remaining = n - foundationCount;
                    int adeptCount = Math.Max(1, remaining / 3);
                    int masterCount = Math.Max(1, (remaining - adeptCount) / 2);
                    if (i < foundationCount) stage = InitiationStage.Foundation;
                    else if (i < foundationCount + adeptCount) stage = InitiationStage.Adept;
                    else if (i < foundationCount + adeptCount + masterCount) stage = InitiationStage.Master;
                    else stage = InitiationStage.Ascended;
                }
                target.Add(new DisciplineSpell { ability = abilities[i], stage = stage });
            }
        }

        public static List<MagicPower> ResolveMagicPowers(MagicData data, TM_CustomClass cls)
        {
            var result = new List<MagicPower>();
            if (data == null || cls == null || !cls.isMage || cls.classMageAbilities == null) return result;
            var all = data.AllMagicPowers;
            foreach (var ab in cls.classMageAbilities)
            {
                if (ab == null) continue;
                var owner = data.MagicPowersCustomAll.FirstOrDefault(p => p?.TMabilityDefs?.Contains(ab) == true)
                    ?? all.FirstOrDefault(p => p?.TMabilityDefs?.Contains(ab) == true);
                if (owner != null && !result.Contains(owner)) result.Add(owner);
            }
            return result;
        }

        public static List<MightPower> ResolveMightPowers(MightData data, TM_CustomClass cls)
        {
            var result = new List<MightPower>();
            if (data == null || cls == null || !cls.isFighter || cls.classFighterAbilities == null) return result;
            var all = data.AllMightPowers;
            foreach (var ab in cls.classFighterAbilities)
            {
                if (ab == null) continue;
                var owner = data.MightPowersCustomAll.FirstOrDefault(p => p?.TMabilityDefs?.Contains(ab) == true)
                    ?? all.FirstOrDefault(p => p?.TMabilityDefs?.Contains(ab) == true);
                if (owner != null && !result.Contains(owner)) result.Add(owner);
            }
            return result;
        }

        public static List<MightPower> ActiveMightPowers(Pawn pawn, MightData data)
        {
            if (pawn == null || data == null || !ClassIdentity.TryGetState(pawn, out var state)) return null;
            List<MightPower> result = null;
            foreach (var path in state.Disciplines)
            {
                if (path == null || !IsCustomProfileId(path.ClassId)) continue;
                var cls = FindClassByProfileId(path.ClassId);
                if (cls == null || !cls.isFighter) continue;
                result ??= new List<MightPower>();
                foreach (var power in ResolveMightPowers(data, cls))
                    if (!result.Contains(power)) result.Add(power);
            }
            return result;
        }

        public static void RestoreMightRuntime(CompAbilityUserMight comp)
        {
            if (comp?.Pawn == null || comp.ExistingMightData == null) return;
            var powers = ActiveMightPowers(comp.Pawn, comp.ExistingMightData);
            if (powers == null || powers.Count == 0) return;
            foreach (var power in powers)
            {
                if (power?.learned != true || !(power.abilityDef is TMAbilityDef ab)) continue;
                if ((power.TMabilityDefs.FirstOrDefault() as TMAbilityDef)?.shouldInitialize == true)
                    TM_ClassState.AddRuntimeAbility(comp, ab);
                if (ab.childAbilities != null)
                    foreach (var child in ab.childAbilities)
                        if (child != null && child.shouldInitialize) TM_ClassState.AddRuntimeAbility(comp, child);
            }
        }

        public static int CurrentLevel(Pawn pawn, TM_CustomClass cls)
        {
            if (pawn == null || cls == null) return 0;
            int magicLvl = cls.isMage ? (pawn.GetCompAbilityUserMagic()?.ExistingMagicData?.MagicUserLevel ?? 0) : 0;
            int mightLvl = cls.isFighter ? (pawn.GetCompAbilityUserMight()?.ExistingMightData?.MightUserLevel ?? 0) : 0;
            return Math.Max(magicLvl, mightLvl);
        }

        public static bool CanAdvanceStage(Pawn pawn, DisciplineProgress path)
        {
            if (pawn == null || pawn.Dead || path == null || !IsCustomProfileId(path.ClassId)) return false;
            if (path.Stage < InitiationStage.Foundation || path.Stage >= InitiationStage.Ascended) return false;
            if (path.Stage == InitiationStage.Master && ClassIdentity.TryGetState(pawn, out var state) && state.HasAscendedDiscipline)
                return false;
            var cls = FindClassByProfileId(path.ClassId);
            if (cls == null) return false;
            return CurrentLevel(pawn, cls) >= RequiredLevelForNextStage(path.Stage);
        }

        public static bool TryAdvanceStage(Pawn pawn, string profileId)
        {
            if (pawn == null || pawn.Dead || !IsCustomProfileId(profileId)) return false;
            if (!ClassIdentity.TryGetState(pawn, out var state)) return false;
            var path = state.Find(profileId);
            if (path == null || !CanAdvanceStage(pawn, path)) return false;
            var profile = Profile(profileId);
            var cls = FindClassByProfileId(profileId);
            if (profile == null || cls == null) return false;

            InitiationStage expected = path.Stage;
            InitiationStage next = (InitiationStage)((int)expected + 1);
            string trialId = profileId + ".stage." + next;
            path.RecordCompletedTrial(trialId);
            if (!state.TryAdvanceAfterTrial(profileId, expected, trialId)) return false;

            if (cls.isMage)
            {
                var magic = pawn.GetCompAbilityUserMagic();
                if (magic?.MagicData != null)
                {
                    var powers = ResolveMagicPowers(magic.MagicData, cls);
                    foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == next))
                    {
                        var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                        if (owner != null)
                        {
                            owner.learned = true;
                            GrimoireKnowledge.SyncEntry(pawn, owner.abilityDef, owner.level, true);
                        }
                    }
                    ClassSpellAccess.RestoreLearned(magic);
                }
            }
            if (cls.isFighter)
            {
                var might = pawn.GetCompAbilityUserMight();
                if (might?.MightData != null)
                {
                    var powers = ResolveMightPowers(might.MightData, cls);
                    foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == next))
                    {
                        var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                        if (owner != null)
                        {
                            owner.learned = true;
                            GrimoireKnowledge.SyncEntry(pawn, owner.abilityDef, owner.level, true);
                        }
                    }
                    RestoreMightRuntime(might);
                }
            }

            VanillaBridgeSync.Sync(pawn);
            ClassIdentity.Component(pawn)?.SynchronizeHealthDisplay();
            return true;
        }

        public static bool TryGrantStartingFoundation(Pawn pawn, TraitDef requested)
        {
            if (!ClassProgressionFeature.Enabled) return false;
            var comp = ClassIdentity.Component(pawn);
            if (comp == null || comp.State != null || requested == null || pawn.Dead || pawn.Destroyed
                || pawn.story?.traits == null || pawn.health == null || pawn.needs == null
                || ClassEnrollment.HasChosenClass(pawn) || !ClassEnrollment.HasNoPriorOwnership(pawn))
                return false;

            var cls = FindClassByTrait(requested);
            var profile = ProfileForTrait(requested);
            if (cls == null || profile == null) return false;
            if (cls.isAdvancedClass && cls.advancedClassOptions?.canSpawnWithClass != true) return false;

            Vocation vocation = cls.isMage && cls.isFighter
                ? Vocation.WarriorMage
                : cls.isMage ? Vocation.Mage : Vocation.Warrior;
            var vocationTrait = DefDatabase<TraitDef>.GetNamedSilentFail("TM_Vocation" + vocation);
            if (vocationTrait == null) return false;

            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = cls.isMage ? pawn.GetCompAbilityUserMagic() : null;
            var might = cls.isFighter ? pawn.GetCompAbilityUserMight() : null;
            if ((cls.isMage && magic == null) || (cls.isFighter && might == null)) return false;

            if (!comp.BeginNewProgression(vocation)) return false;
            if (!comp.State.TryAddFoundation(profile.profileId, profile.domain)) return false;

            if (cls.isMage)
            {
                var data = new MagicData(magic) { MagicUserXP = 0 };
                magic.customClass = cls;
                magic.AttachStartingData(data);
                var powers = ResolveMagicPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null) owner.learned = true;
                }
                magic.magicPowersInitialized = true;
            }
            if (cls.isFighter)
            {
                might.customClass = cls;
                var data = might.MightData;
                data.MightUserXP = 0;
                var powers = ResolveMightPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null) owner.learned = true;
                }
                might.mightPowersInitialized = true;
            }

            ClassEnrollment.ConsumePotentials(pawn);
            if (!pawn.story.traits.HasTrait(vocationTrait))
                pawn.story.traits.GainTrait(new Trait(vocationTrait));

            Utils.TM_PawnTracker.ResolveComps(pawn);
            if (cls.isMage)
            {
                magic.RecoverMissingProgression();
                ClassSpellAccess.RestoreLearned(magic);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
            }
            if (cls.isFighter)
            {
                might.RecoverMissingProgression();
                RestoreMightRuntime(might);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MightUserHD, TorannMagicDefOf.TM_Stamina);
            }

            comp.SynchronizeHealthDisplay();
            return true;
        }

        internal static bool TryImportLegacy(Pawn pawn, CompClassProgression comp)
        {
            if (pawn?.story?.traits == null || comp == null || comp.State != null) return false;
            var traits = pawn.story.traits.allTraits;
            var customTraits = traits.Where(t => t != null && !t.Suppressed && FindClassByTrait(t.def) != null).Take(2).ToList();
            if (customTraits.Count != 1) return false;

            // Do not hijack pawns that also have built-in RWoM class traits.
            var sourceTrait = customTraits[0];
            if (traits.Any(t => t != null && t != sourceTrait &&
                (TM_ClassGroups.MagicEntriesField.Any(e => e.trait == t.def.defName)
                 || TM_ClassGroups.MightEntriesField.Any(e => e.trait == t.def.defName)
                 || (TM_ClassUtility.CustomClasses?.Any(c => c?.classTrait == t.def) ?? false))))
                return false;

            var cls = FindClassByTrait(sourceTrait.def);
            var profile = ProfileForTrait(sourceTrait.def);
            if (cls == null || profile == null) return false;

            var magic = cls.isMage ? pawn.GetCompAbilityUserMagic()?.ExistingMagicData : null;
            var might = cls.isFighter ? pawn.GetCompAbilityUserMight()?.ExistingMightData : null;
            if ((cls.isMage && magic == null) || (cls.isFighter && might == null)) return false;

            Vocation vocation = cls.isMage && cls.isFighter
                ? Vocation.WarriorMage
                : cls.isMage ? Vocation.Mage : Vocation.Warrior;

            InitiationStage earned = DetermineImportedStage(profile, cls, magic, might);
            if (!comp.BeginNewProgression(vocation)) return false;
            if (!comp.State.TryAddFoundation(profile.profileId, profile.domain)) return false;
            var path = comp.State.Find(profile.profileId);
            path.ImportLegacyStage(sourceTrait.def.defName, earned);
            if (cls.isFighter) path.ImportedMartialStage = earned;
            return true;
        }

        private static InitiationStage DetermineImportedStage(ClassDisciplineDef profile, TM_CustomClass cls, MagicData magic, MightData might)
        {
            var magicPowers = cls.isMage ? ResolveMagicPowers(magic, cls) : null;
            var mightPowers = cls.isFighter ? ResolveMightPowers(might, cls) : null;

            bool HasLearned(TMAbilityDef ab)
                => (magicPowers != null && magicPowers.Any(p => p.learned && p.TMabilityDefs.Contains(ab)))
                || (mightPowers != null && mightPowers.Any(p => p.learned && p.TMabilityDefs.Contains(ab)));

            foreach (var stage in new[] { InitiationStage.Ascended, InitiationStage.Master, InitiationStage.Adept })
            {
                var tier = profile.spells.Where(s => s?.ability != null && s.stage == stage).ToList();
                if (tier.Count > 0 && tier.Any(s => HasLearned(s.ability)))
                    return stage;
            }
            return InitiationStage.Foundation;
        }

        public static bool CanLearnCustomPower(Pawn pawn, ClassProgressionState state, MagicPower power, out bool handled)
        {
            handled = false;
            if (pawn == null || state == null || power?.TMabilityDefs == null) return true;
            foreach (var path in state.Disciplines)
            {
                if (path == null || !IsCustomProfileId(path.ClassId)) continue;
                var profile = Profile(path.ClassId);
                if (profile?.spells == null) continue;
                foreach (var spell in profile.spells)
                {
                    if (spell?.ability == null || !power.TMabilityDefs.Contains(spell.ability)) continue;
                    handled = true;
                    if (path.Stage >= spell.stage) return true;
                }
            }
            return !handled;
        }

        /// <summary>
        /// Returns true if any active Beta custom class on the pawn (such as Kure's Explorer,
        /// which has empty classMageAbilities and relies on learnableSpells) explicitly grants
        /// permission to learn the given spell scroll.
        /// </summary>
        public static bool CanLearnCustomScroll(Pawn pawn, ThingDef scroll)
        {
            if (pawn == null || scroll == null) return false;
            var comp = pawn.GetCompAbilityUserMagic();
            if (comp?.customClass != null && comp.customClass.isMage
                && comp.customClass.learnableSpells != null && comp.customClass.learnableSpells.Contains(scroll))
            {
                return true;
            }
            if (ClassIdentity.TryGetState(pawn, out var state) && state?.Disciplines != null)
            {
                for (int i = 0; i < state.Disciplines.Count; i++)
                {
                    var path = state.Disciplines[i];
                    if (path == null || !IsCustomProfileId(path.ClassId)) continue;
                    var cls = FindClassByProfileId(path.ClassId);
                    if (cls != null && cls.isMage && cls.learnableSpells != null && cls.learnableSpells.Contains(scroll))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Resolves the effective custom mage class for scroll learning, falling back to active
        /// Beta custom disciplines when comp.customClass is null (e.g. multi-class / gene-inherited).
        /// </summary>
        public static TM_CustomClass ResolveScrollCustomClass(Pawn pawn, CompAbilityUserMagic comp, ThingDef scroll)
        {
            if (comp?.customClass != null)
            {
                if (scroll == null || (comp.customClass.learnableSpells?.Contains(scroll) ?? false))
                    return comp.customClass;
            }
            if (pawn != null && ClassIdentity.TryGetState(pawn, out var state) && state?.Disciplines != null)
            {
                TM_CustomClass fallback = null;
                for (int i = 0; i < state.Disciplines.Count; i++)
                {
                    var path = state.Disciplines[i];
                    if (path == null || !IsCustomProfileId(path.ClassId)) continue;
                    var cls = FindClassByProfileId(path.ClassId);
                    if (cls == null || !cls.isMage) continue;
                    if (scroll != null && (cls.learnableSpells?.Contains(scroll) ?? false))
                        return cls;
                    fallback ??= cls;
                }
                if (comp?.customClass != null) return comp.customClass;
                return fallback;
            }
            return comp?.customClass;
        }

        /// <summary>
        /// Resolves the effective custom fighter class for skill-scroll learning, falling back
        /// to active Beta custom disciplines when comp.customClass is null.
        /// </summary>
        public static TM_CustomClass ResolveSkillCustomClass(Pawn pawn, CompAbilityUserMight comp, ThingDef scroll)
        {
            if (comp?.customClass != null)
            {
                if (scroll == null || (comp.customClass.learnableSkills?.Contains(scroll) ?? false))
                    return comp.customClass;
            }
            if (pawn != null && ClassIdentity.TryGetState(pawn, out var state) && state?.Disciplines != null)
            {
                TM_CustomClass fallback = null;
                for (int i = 0; i < state.Disciplines.Count; i++)
                {
                    var path = state.Disciplines[i];
                    if (path == null || !IsCustomProfileId(path.ClassId)) continue;
                    var cls = FindClassByProfileId(path.ClassId);
                    if (cls == null || !cls.isFighter) continue;
                    if (scroll != null && (cls.learnableSkills?.Contains(scroll) ?? false))
                        return cls;
                    fallback ??= cls;
                }
                if (comp?.customClass != null) return comp.customClass;
                return fallback;
            }
            return comp?.customClass;
        }

        public static TM_CustomClass FindBaseClassForBook(ThingDef bookDef, bool forMagic)
        {
            if (bookDef == null || TM_ClassUtility.CustomClasses == null) return null;
            for (int i = 0; i < TM_ClassUtility.CustomClasses.Count; i++)
            {
                var cls = TM_ClassUtility.CustomClasses[i];
                if (cls == null || cls.isAdvancedClass || cls.classTrait == null || IsBuiltInTrait(cls.classTrait)) continue;
                if (forMagic ? !cls.isMage : !cls.isFighter) continue;
                if (cls.tornScript == bookDef || cls.fullScript == bookDef)
                    return cls;
            }
            return null;
        }

        internal static List<TM_CustomClass> EligibleRandomBaseMageClasses(Pawn pawn)
        {
            var result = new List<TM_CustomClass>();
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || TM_ClassUtility.CustomClasses == null) return result;
            if (!ClassIdentity.TryGetState(pawn, out var state) || ClassInitiation.HasLegacyClass(pawn)) return result;
            bool freshMage = (state.Vocation & Vocation.Mage) != 0 && state.Disciplines.Count == 0;
            if (!freshMage && !MulticlassSystem.CanUseCrossDomainMagicBookWithGift(pawn)) return result;
            for (int i = 0; i < TM_ClassUtility.CustomClasses.Count; i++)
            {
                var cls = TM_ClassUtility.CustomClasses[i];
                if (cls == null || cls.isAdvancedClass || !cls.isMage || !cls.shouldShow || cls.classTrait == null || IsBuiltInTrait(cls.classTrait))
                    continue;
                var profile = ProfileForTrait(cls.classTrait);
                if (profile != null && state.Find(profile.profileId) == null && !result.Contains(cls))
                    result.Add(cls);
            }
            return result;
        }

        public static bool CanLearnBaseClass(Pawn pawn, Thing book, bool forMagic, out TM_CustomClass matchedClass)
        {
            matchedClass = null;
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Destroyed || !pawn.Spawned
                || book?.def == null || book.Destroyed || !book.def.destroyable || book.stackCount < 1)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || ClassInitiation.HasLegacyClass(pawn))
                return false;

            var cls = FindBaseClassForBook(book.def, forMagic);
            var profile = cls == null ? null : ProfileForTrait(cls.classTrait);
            if (cls == null || profile == null || state.Find(profile.profileId) != null) return false;

            if (state.Disciplines.Count == 0)
            {
                if (forMagic && (state.Vocation & Vocation.Mage) == 0) return false;
                if (!forMagic && (state.Vocation & Vocation.Warrior) == 0) return false;
            }
            else
            {
                bool crossOk = forMagic
                    ? MulticlassSystem.CanUseCrossDomainMagicBookWithGift(pawn, profile.profileId)
                    : MulticlassSystem.CanUseCrossDomainMightBookWithGift(pawn, profile.profileId);
                if (!crossOk) return false;
            }

            matchedClass = cls;
            return true;
        }

        public static bool TryEnrollBaseClass(Pawn pawn, Thing book, bool forMagic)
        {
            if (!CanLearnBaseClass(pawn, book, forMagic, out var cls)) return false;
            return TryEnrollSpecificBaseClass(pawn, book, cls);
        }

        internal static bool TryEnrollSpecificBaseClass(Pawn pawn, Thing book, TM_CustomClass cls)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Destroyed || !pawn.Spawned
                || book?.def == null || book.Destroyed || !book.def.destroyable || book.stackCount < 1 || cls == null)
                return false;
            if (book.Spawned)
            {
                if (book.Map != pawn.Map || !pawn.Position.InHorDistOf(book.Position, 1.5f)) return false;
            }
            else if (book.ParentHolder != pawn.carryTracker && book.ParentHolder != pawn.inventory
                     && pawn.inventory?.innerContainer != book.holdingOwner) return false;

            var profile = ProfileForTrait(cls.classTrait);
            var comp = ClassIdentity.Component(pawn);
            if (profile == null || comp?.State == null || comp.State.Find(profile.profileId) != null || ClassInitiation.HasLegacyClass(pawn))
                return false;
            if (comp.State.Disciplines.Count != 0
                && !(cls.isMage && MulticlassSystem.CanUseCrossDomainMagicBookWithGift(pawn, profile.profileId))
                && !(cls.isFighter && MulticlassSystem.CanUseCrossDomainMightBookWithGift(pawn, profile.profileId)))
                return false;

            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = cls.isMage ? pawn.GetCompAbilityUserMagic() : null;
            var might = cls.isFighter ? pawn.GetCompAbilityUserMight() : null;
            if ((cls.isMage && magic == null) || (cls.isFighter && might == null)) return false;

            var holder = book.holdingOwner;
            var payment = book.SplitOff(1);
            if (payment == null) return false;
            try { payment.Destroy(DestroyMode.Vanish); }
            catch
            {
                if (!payment.Destroyed) { ClassInitiation.RestoreUnpaidBook(pawn, payment, holder); return false; }
            }
            if (!payment.Destroyed) { ClassInitiation.RestoreUnpaidBook(pawn, payment, holder); return false; }

            return CommitCustomBaseDiscipline(pawn, cls);
        }

        internal static bool CanGrantMulticlassCustomBase(Pawn pawn, TM_CustomClass cls)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || cls == null || cls.isAdvancedClass || cls.classTrait == null)
                return false;
            if (cls.isMage && ManaAllergy.HasManaAllergy(pawn)) return false;
            if (ClassInitiation.HasLegacyClass(pawn)) return false;
            var profile = ProfileForTrait(cls.classTrait);
            return profile != null && ClassIdentity.TryGetState(pawn, out var state) && state.Find(profile.profileId) == null;
        }

        internal static bool GrantMulticlassCustomBase(Pawn pawn, TM_CustomClass cls)
            => CanGrantMulticlassCustomBase(pawn, cls) && CommitCustomBaseDiscipline(pawn, cls);

        private static bool CommitCustomBaseDiscipline(Pawn pawn, TM_CustomClass cls)
        {
            var profile = ProfileForTrait(cls.classTrait);
            var comp = ClassIdentity.Component(pawn);
            if (profile == null || comp?.State == null) return false;

            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = cls.isMage ? pawn.GetCompAbilityUserMagic() : null;
            var might = cls.isFighter ? pawn.GetCompAbilityUserMight() : null;
            if ((cls.isMage && magic == null) || (cls.isFighter && might == null)) return false;

            if (!comp.State.TryAddAdvancedClass(profile.profileId, profile.domain)) return false;

            int customIdx = TM_ClassUtility.CustomClasses?.IndexOf(cls) ?? -1;
            if (cls.isMage)
            {
                if (magic.customClass == null)
                {
                    if (customIdx >= 0) magic.customIndex = customIdx;
                    magic.customClass = cls;
                }
                var data = magic.MagicData;
                var powers = ResolveMagicPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null)
                    {
                        owner.learned = true;
                        GrimoireKnowledge.SyncEntry(pawn, owner.abilityDef, owner.level, true);
                    }
                }
                magic.magicPowersInitialized = true;
            }
            if (cls.isFighter)
            {
                if (might.customClass == null)
                {
                    if (customIdx >= 0) might.customIndex = customIdx;
                    might.customClass = cls;
                }
                var data = might.MightData;
                var powers = ResolveMightPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null)
                    {
                        owner.learned = true;
                        GrimoireKnowledge.SyncEntry(pawn, owner.abilityDef, owner.level, true);
                    }
                }
                might.mightPowersInitialized = true;
            }

            ClassEnrollment.ConsumePotentials(pawn);
            ClassEnrollment.SyncVocationTrait(pawn, comp.State.Vocation);

            Utils.TM_PawnTracker.ResolveComps(pawn);
            if (cls.isMage)
            {
                magic.RecoverMissingProgression();
                ClassSpellAccess.RestoreLearned(magic);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
            }
            if (cls.isFighter)
            {
                might.RecoverMissingProgression();
                RestoreMightRuntime(might);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MightUserHD, TorannMagicDefOf.TM_Stamina);
            }

            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
            VanillaBridgeSync.Sync(pawn);
            comp.SynchronizeHealthDisplay();
            TM_ClassGenes.SyncClassGenes(pawn);
            return true;
        }

        public static TM_CustomClass FindAdvancedClassForBook(ThingDef bookDef, bool forMagic)
        {
            if (bookDef == null || TM_ClassUtility.CustomClasses == null) return null;
            for (int i = 0; i < TM_ClassUtility.CustomClasses.Count; i++)
            {
                var cls = TM_ClassUtility.CustomClasses[i];
                if (cls == null || !cls.isAdvancedClass || cls.classTrait == null) continue;
                if (forMagic ? !cls.isMage : !cls.isFighter) continue;
                if (cls.tornScript == bookDef || cls.fullScript == bookDef)
                    return cls;
            }
            return null;
        }

        private static bool HasTraitOrDiscipline(Pawn pawn, ClassProgressionState state, TraitDef td, bool requireMaster)
        {
            if (td == null) return false;
            if (pawn.story?.traits?.HasTrait(td) == true) return true;
            if (state?.Disciplines == null) return false;
            for (int i = 0; i < state.Disciplines.Count; i++)
            {
                var d = state.Disciplines[i];
                if (d == null) continue;
                var prof = ClassIdentity.Profile(d.ClassId);
                var discTrait = prof?.legacyTrait;
                if (discTrait == null && d.Domain == DisciplineDomain.Might)
                {
                    var legacyName = LegacyMartialConversion.LegacyTraitName(d.ClassId);
                    if (legacyName != null)
                        discTrait = DefDatabase<TraitDef>.GetNamedSilentFail(legacyName);
                }
                if (discTrait == td)
                    return !requireMaster || d.Stage >= InitiationStage.Master;
            }
            return false;
        }

        public static bool CanLearnAdvancedClass(Pawn pawn, Thing book, bool forMagic, out TM_CustomClass matchedClass)
        {
            matchedClass = null;
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Destroyed || book?.def == null || book.Destroyed || book.stackCount < 1)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state)) return false;

            var cls = FindAdvancedClassForBook(book.def, forMagic);
            if (cls == null) return false;
            var profile = ProfileForTrait(cls.classTrait);
            if (profile == null || state.Find(profile.profileId) != null) return false;

            var opt = cls.advancedClassOptions;
            if (opt != null)
            {
                if (opt.disallowedTraits != null)
                {
                    for (int i = 0; i < opt.disallowedTraits.Count; i++)
                        if (HasTraitOrDiscipline(pawn, state, opt.disallowedTraits[i], requireMaster: false))
                            return false;
                }

                bool hasReqList = opt.requiredTraits != null && opt.requiredTraits.Count > 0;
                if (hasReqList)
                {
                    bool matched = false;
                    for (int i = 0; i < opt.requiredTraits.Count; i++)
                    {
                        if (HasTraitOrDiscipline(pawn, state, opt.requiredTraits[i], requireMaster: true))
                        {
                            matched = true;
                            break;
                        }
                    }
                    if (!matched) return false;
                }
                else if (opt.allowAnyBaseClass || opt.requiresBaseClass)
                {
                    if (!state.Disciplines.Any(d => d != null && d.Stage >= InitiationStage.Master))
                        return false;
                }
            }

            matchedClass = cls;
            return true;
        }

        public static bool TryEnrollAdvancedClass(Pawn pawn, Thing book, bool forMagic)
        {
            if (!CanLearnAdvancedClass(pawn, book, forMagic, out var cls)) return false;
            var profile = ProfileForTrait(cls.classTrait);
            var comp = ClassIdentity.Component(pawn);
            if (profile == null || comp?.State == null) return false;

            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = cls.isMage ? pawn.GetCompAbilityUserMagic() : null;
            var might = cls.isFighter ? pawn.GetCompAbilityUserMight() : null;
            if ((cls.isMage && magic == null) || (cls.isFighter && might == null)) return false;

            var holder = book.holdingOwner;
            var payment = book.SplitOff(1);
            try { payment.Destroy(DestroyMode.Vanish); }
            catch
            {
                if (!payment.Destroyed) { ClassInitiation.RestoreUnpaidBook(pawn, payment, holder); return false; }
            }
            if (!payment.Destroyed) { ClassInitiation.RestoreUnpaidBook(pawn, payment, holder); return false; }

            if (!comp.State.TryAddAdvancedClass(profile.profileId, profile.domain)) return false;

            if (cls.isMage)
            {
                if (magic.customClass == null) magic.customClass = cls;
                var data = magic.MagicData;
                var powers = ResolveMagicPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null) owner.learned = true;
                }
                magic.magicPowersInitialized = true;
            }
            if (cls.isFighter)
            {
                if (might.customClass == null) might.customClass = cls;
                var data = might.MightData;
                var powers = ResolveMightPowers(data, cls);
                foreach (var spell in profile.spells.Where(s => s?.ability != null && s.stage == InitiationStage.Foundation))
                {
                    var owner = powers.FirstOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (owner != null) owner.learned = true;
                }
                might.mightPowersInitialized = true;
            }

            var vocationTrait = DefDatabase<TraitDef>.GetNamedSilentFail("TM_Vocation" + comp.State.Vocation);
            if (vocationTrait != null && pawn.story?.traits != null)
            {
                foreach (var old in pawn.story.traits.allTraits.Where(t => t.def != vocationTrait && t.def.defName.StartsWith("TM_Vocation")).ToList())
                    pawn.story.traits.RemoveTrait(old);
                if (!pawn.story.traits.HasTrait(vocationTrait))
                    pawn.story.traits.GainTrait(new Trait(vocationTrait));
            }

            Utils.TM_PawnTracker.ResolveComps(pawn);
            if (cls.isMage)
            {
                magic.RecoverMissingProgression();
                ClassSpellAccess.RestoreLearned(magic);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
            }
            if (cls.isFighter)
            {
                might.RecoverMissingProgression();
                RestoreMightRuntime(might);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MightUserHD, TorannMagicDefOf.TM_Stamina);
            }

            comp.SynchronizeHealthDisplay();
            TM_ClassGenes.SyncClassGenes(pawn);
            return true;
        }
    }
}
