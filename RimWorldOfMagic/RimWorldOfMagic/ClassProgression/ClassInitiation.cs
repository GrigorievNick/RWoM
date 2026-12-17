using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public static class ClassInitiation
    {
        private static readonly System.Collections.Generic.HashSet<Pawn> inFlight = new System.Collections.Generic.HashSet<Pawn>();
        public static System.Collections.Generic.IEnumerable<ClassDisciplineDef> FoundationProfiles
            => DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Where(p =>
                (p.profileId == WeatherMageProgression.Id || p.profileId == "rwom.shadow" || p.profileId == "rwom.chaos" || p.profileId == "rwom.priest" || p.profileId == "rwom.necromancer" || p.profileId == "rwom.fire" || p.profileId == "rwom.ice" || p.profileId == "rwom.lightning" || p.profileId == "rwom.arcanist" || p.profileId == "rwom.paladin" || p.profileId == "rwom.summoner" || p.profileId == "rwom.technomancer" || p.profileId == "rwom.geomancer" || p.profileId == "rwom.shaman" || p.profileId == "rwom.empath" || p.profileId == "rwom.golemancer" || p.profileId == "rwom.brightmage" || p.profileId == "rwom.chronomancer" || p.profileId == "rwom.enchanter" || p.profileId == "rwom.bloodmage" || p.profileId == "rwom.druid" || p.profileId == "rwom.bard" || p.profileId == "rwom.warlock" || p.profileId == "rwom.succubus") && p.foundationBook != null);

        internal static System.Collections.Generic.List<MagicPower> Powers(MagicData data, ClassDisciplineDef profile)
        {
            if (data == null || profile == null) return null;
            if (profile.profileId == WeatherMageProgression.Id && profile.magicPowerList == "magicPowerWeather") return data.MagicPowersWeather;
            if (profile.profileId == "rwom.shadow" && profile.magicPowerList == "magicPowerShadow") return data.MagicPowersShadow;
            if (profile.profileId == "rwom.chaos" && profile.magicPowerList == "magicPowerCM") return data.MagicPowersCM;
            if (profile.profileId == "rwom.priest" && profile.magicPowerList == "magicPowerPR") return data.MagicPowersPR;
            if (profile.profileId == "rwom.necromancer" && profile.magicPowerList == "magicPowerN") return data.MagicPowersN;
            if (profile.profileId == "rwom.fire" && profile.magicPowerList == "magicPowerIF") return data.MagicPowersIF;
            if (profile.profileId == "rwom.ice" && profile.magicPowerList == "magicPowerHoF") return data.MagicPowersHoF;
            if (profile.profileId == "rwom.lightning" && profile.magicPowerList == "magicPowerSB") return data.MagicPowersSB;
            if (profile.profileId == "rwom.arcanist" && profile.magicPowerList == "magicPowerA") return data.MagicPowersA;
            if (profile.profileId == "rwom.paladin" && profile.magicPowerList == "magicPowerP") return data.MagicPowersP;
            if (profile.profileId == "rwom.summoner" && profile.magicPowerList == "magicPowerS") return data.MagicPowersS;
            if (profile.profileId == "rwom.technomancer" && profile.magicPowerList == "magicPowerT") return data.MagicPowersT;
            if (profile.profileId == "rwom.shaman" && profile.magicPowerList == "magicPowerShaman") return data.MagicPowersShaman;
            if (profile.profileId == "rwom.empath" && profile.magicPowerList == "magicPowerCustom") return EmpathOwners.Resolve(data);
            if (profile.profileId == "rwom.golemancer" && profile.magicPowerList == "magicPowerGolemancer") return data.MagicPowersGolemancer;
            if (profile.profileId == "rwom.brightmage" && profile.magicPowerList == "magicPowerBrightmage") return data.MagicPowersBrightmage;
            if (profile.profileId == "rwom.chronomancer" && profile.magicPowerList == "magicPowerC") return data.MagicPowersC;
            if (profile.profileId == "rwom.enchanter" && profile.magicPowerList == "magicPowerE") return data.MagicPowersE;
            if (profile.profileId == "rwom.bloodmage" && profile.magicPowerList == "magicPowerBM") return data.MagicPowersBM;
            if (profile.profileId == "rwom.geomancer" && profile.magicPowerList == "magicPowerG") return data.MagicPowersG;
            if (profile.profileId == "rwom.druid" && profile.magicPowerList == "magicPowerD") return data.MagicPowersD;
            if (profile.profileId == "rwom.bard" && profile.magicPowerList == "magicPowerB") return data.MagicPowersB;
            if (profile.profileId == "rwom.warlock" && profile.magicPowerList == "magicPowerWD") return data.MagicPowersWD;
            if (profile.profileId == "rwom.succubus" && profile.magicPowerList == "magicPowerSD") return data.MagicPowersSD;
            return null;
        }
        // Only creation-time callers and the explicit dev command enter here.
        // Build and validate the real persistent owners before publishing the class.
        internal static bool TryGrantStartingFoundation(Pawn pawn, TraitDef requested)
        {
            if (!ClassProgressionFeature.Enabled) return false;
            if (requested != null && requested == TorannMagicDefOf.TM_Wanderer)
                return ClassEnrollment.ChooseGeneratedWanderer(pawn, Vocation.Mage);
            var comp = ClassIdentity.Component(pawn);
            var vocation = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage");
            if (comp == null || comp.State != null || requested == null || vocation == null ||
                pawn.Dead || pawn.Destroyed || pawn.story?.traits == null || pawn.health == null || pawn.needs == null ||
                ClassEnrollment.HasChosenClass(pawn) || !ClassEnrollment.HasNoPriorOwnership(pawn)) return false;
            var matches = FoundationProfiles.Where(p => p.legacyTrait == requested && p.domain == DisciplineDomain.Magic).Take(2).ToList();
            if (matches.Count != 1) return false;
            if (pawn.GetCompAbilityUserMagic() == null) Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic == null || !ClassEnrollment.HasNoPriorOwnership(pawn)) return false;
            var profile = matches[0];
            var data = new MagicData(magic) { MagicUserXP = 0 };
            var powers = Powers(data, profile);
            var spells = profile.spells?.Where(s => s != null && s.stage == InitiationStage.Foundation).ToList();
            int expected = profile.profileId == "rwom.priest" ? 3 : (profile.profileId == "rwom.shadow" || profile.profileId == "rwom.chaos" ? 1 : 2);
            if (powers == null || spells == null || spells.Count != expected ||
                spells.Select(s => s.ability).Distinct().Count() != expected ||
                spells.Any(s => s.ability == null || powers.Count(p => p?.TMabilityDefs?.Contains(s.ability) == true) != 1)) return false;
            if (!comp.BeginNewProgression(Vocation.Mage)) return false;
            comp.State.TryAddFoundation(profile.profileId, DisciplineDomain.Magic);
            magic.AttachStartingData(data);
            foreach (var spell in spells) powers.Single(p => p.TMabilityDefs.Contains(spell.ability)).learned = true;
            magic.magicPowersInitialized = true;
            ClassEnrollment.ConsumePotentials(pawn);
            if (!pawn.story.traits.HasTrait(vocation)) pawn.story.traits.GainTrait(new Trait(vocation));
            Utils.TM_PawnTracker.ResolveMagicComp(magic);
            magic.RecoverMissingProgression();
            ClassSpellAccess.RestoreLearned(magic);
            Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
            comp.SynchronizeHealthDisplay();
            return true;
        }

        internal static bool IsActiveBuiltInBetaDisciplineTrait(Pawn pawn, TraitDef trait)
        {
            if (trait == null || !ClassIdentity.TryGetState(pawn, out var state)) return false;
            for (int i = 0; i < state.Disciplines.Count; i++)
            {
                var d = state.Disciplines[i];
                if (d == null) continue;
                var prof = ClassIdentity.Profile(d.ClassId);
                if (prof?.legacyTrait == trait) return true;
                if (d.ClassId == "rwom.necromancer" && d.LichFormActive && trait == TorannMagicDefOf.Lich) return true;
                if (d.ClassId == "rwom.wanderer" && (d.Domain & DisciplineDomain.Might) != 0 && trait.defName == "TM_Wayfarer") return true;
                if (d.Domain == DisciplineDomain.Might && LegacyMartialConversion.LegacyTraitName(d.ClassId) == trait.defName) return true;
            }
            return false;
        }

        internal static bool HasLegacyClass(Pawn pawn)
            => TM_ClassState.CurrentCustomClasses(pawn, true).Any(c => !LegacyClassConversion.IsRetainedSource(pawn, c.classTrait) && !CustomClassProgression.IsActiveBetaCustomClass(pawn, c.classTrait) && !IsActiveBuiltInBetaDisciplineTrait(pawn, c.classTrait))
                || TM_ClassState.CurrentCustomClasses(pawn, false).Any(c => !LegacyClassConversion.IsRetainedSource(pawn, c.classTrait) && !CustomClassProgression.IsActiveBetaCustomClass(pawn, c.classTrait) && !IsActiveBuiltInBetaDisciplineTrait(pawn, c.classTrait))
                || pawn.story?.traits?.allTraits.Any(t =>
                    (TM_ClassGroups.MagicEntriesField.Any(e => e.trait == t.def.defName)
                    || TM_ClassGroups.MightEntriesField.Any(e => e.trait == t.def.defName))
                    && !LegacyClassConversion.IsRetainedSource(pawn, t.def)
                    && !IsActiveBuiltInBetaDisciplineTrait(pawn, t.def)) == true;

        private static string TranslateBookReason(string key, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).ToString() : key.Translate().ToString();
            if (LanguageDatabase.activeLanguage != null && "TM_ProgressionBookUnavailable".CanTranslate())
                return "TM_ProgressionBookUnavailable".Translate().ToString();
            return key;
        }

        private static string StageDisplayLabel(InitiationStage stage)
        {
            string key = "TM_ProgressionStage_" + stage;
            return LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : stage.ToString();
        }

        public static string GetMagicBookUnavailableReason(Pawn pawn, Thing book)
        {
            if (ManaAllergy.HasManaAllergy(pawn))
                return LanguageDatabase.activeLanguage != null && "TM_ManaAllergyBlocksMagic".CanTranslate()
                    ? "TM_ManaAllergyBlocksMagic".Translate(pawn.LabelShort).ToString()
                    : "TM_ManaAllergyBlocksMagic";

            var bookDef = book?.def;
            if (!ClassProgressionFeature.Enabled || pawn == null || bookDef == null)
                return TranslateBookReason("TM_ProgressionBookUnavailable");

            if (!ClassIdentity.TryGetState(pawn, out var state))
            {
                if (ClassEnrollment.HasChosenClass(pawn))
                    return TranslateBookReason("TM_ProgressionBookConvertClassicFirst", pawn.LabelShort);
                if (FoundationProfiles.Count(p => p.foundationBook == bookDef || p.adeptBook == bookDef) > 1
                    && ClassEnrollment.CanEnrollMage(pawn))
                    return TranslateBookReason("TM_ProgressionBookChooseBranchMenu");
                return TranslateBookReason("TM_ProgressionBookUnavailable");
            }

            if (FoundationCandidates(pawn, book).Count() > 1)
                return TranslateBookReason("TM_ProgressionBookChooseBranchMenu");

            var matchingProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                .Where(p => p != null && p.domain == DisciplineDomain.Magic
                    && (p.foundationBook == bookDef || p.adeptBook == bookDef || p.masterBook == bookDef))
                .ToList();

            var ownedProfile = matchingProfiles.FirstOrDefault(p => state.Find(p.profileId) != null);
            if (ownedProfile != null)
            {
                var path = state.Find(ownedProfile.profileId);
                string school = ClassIdentity.DisciplineLabel(ownedProfile.profileId);
                if (bookDef == ownedProfile.adeptBook)
                {
                    if (path.Stage >= InitiationStage.Adept)
                        return TranslateBookReason("TM_ProgressionBookStageAlreadyCompleted", pawn.LabelShort, StageDisplayLabel(InitiationStage.Adept), school);
                    if (path.Stage == InitiationStage.Foundation
                        && !string.IsNullOrEmpty(ownedProfile.adeptTrialId)
                        && !path.CompletedTrials.Contains(ownedProfile.adeptTrialId))
                        return TranslateBookReason("TM_ProgressionBookTrialIncomplete", school);
                }
                else if (bookDef == ownedProfile.masterBook)
                {
                    if (path.Stage >= InitiationStage.Master)
                        return TranslateBookReason("TM_ProgressionBookStageAlreadyCompleted", pawn.LabelShort, StageDisplayLabel(InitiationStage.Master), school);
                    if (path.Stage == InitiationStage.Foundation)
                        return TranslateBookReason("TM_ProgressionBookNeedsAdeptFirst", school);
                    if (path.Stage == InitiationStage.Adept
                        && !string.IsNullOrEmpty(ownedProfile.masterTrialId)
                        && !path.CompletedTrials.Contains(ownedProfile.masterTrialId))
                        return TranslateBookReason("TM_ProgressionBookMasterTrialIncomplete", school);
                }
                else if (bookDef == ownedProfile.foundationBook)
                {
                    return TranslateBookReason("TM_ProgressionBookStageAlreadyCompleted", pawn.LabelShort, StageDisplayLabel(InitiationStage.Foundation), school);
                }
            }
            else if (matchingProfiles.Count > 0)
            {
                string schools = string.Join(" / ", matchingProfiles.Select(p => ClassIdentity.DisciplineLabel(p.profileId)).Distinct());
                InitiationStage requiredStage = matchingProfiles.All(p => p.masterBook == bookDef)
                    ? InitiationStage.Adept
                    : InitiationStage.Foundation;
                return TranslateBookReason("TM_ProgressionBookRequiresDiscipline", schools, StageDisplayLabel(requiredStage));
            }

            return TranslateBookReason("TM_ProgressionBookUnavailable");
        }
        // Only audited foundation profiles are enabled. Metadata for other paths
        // is not permission to grant their spells or mix unported passive effects.
        public static System.Collections.Generic.IEnumerable<ClassDisciplineDef> FoundationCandidates(Pawn pawn, Thing book)
            => FoundationProfiles.Where(p => CanUseFoundation(pawn, book, p.profileId, out _));

        public static bool CanUseFoundation(Pawn pawn, Thing book, out ClassDisciplineDef profile)
        {
            var candidates = FoundationCandidates(pawn, book).Take(2).ToList();
            profile = candidates.Count == 1 ? candidates[0] : null;
            return profile != null;
        }

        public static bool CanUseFoundation(Pawn pawn, Thing book, string selectedProfileId, out ClassDisciplineDef profile)
            => CanUseFoundationInternal(pawn, book, selectedProfileId, allowRandomBook: false, out profile);

        private static bool CanUseFoundationInternal(Pawn pawn, Thing book, string selectedProfileId, bool allowRandomBook, out ClassDisciplineDef profile)
        {
            profile = null;
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || book == null || book.Destroyed || book.def?.destroyable != true || book.stackCount < 1
                || !ClassIdentity.TryGetState(pawn, out var state)) return false;
            bool crossDomainGift = MulticlassSystem.CanUseCrossDomainMagicBookWithGift(pawn, selectedProfileId);
            if (!crossDomainGift && ((state.Vocation & Vocation.Mage) == 0 || !state.CanChooseFoundation(selectedProfileId))) return false;
            if ((selectedProfileId == "rwom.warlock" && state.Find("rwom.succubus") != null)
                || (selectedProfileId == "rwom.succubus" && state.Find("rwom.warlock") != null)) return false;
            var candidates = FoundationProfiles.Where(p => p.profileId == selectedProfileId
                && (allowRandomBook || p.foundationBook == book.def || ((state.Disciplines.Count == 0 || crossDomainGift) && p.adeptBook == book.def))).Take(2).ToList();
            if (candidates.Count != 1) return false;
            var candidate = candidates[0];
            if (candidate.domain != DisciplineDomain.Magic || candidate.legacyTrait == null || HasLegacyClass(pawn)) return false;
            var magic = pawn.GetCompAbilityUserMagic();
            var foundations = candidate.spells?.Where(s => s != null && s.stage == InitiationStage.Foundation).ToList();
            int expectedFoundations = candidate.profileId == "rwom.priest" ? 3 : (candidate.profileId == "rwom.shadow" || candidate.profileId == "rwom.chaos" ? 1 : 2);
            if (magic == null || foundations == null || foundations.Count != expectedFoundations || foundations.Any(s => s.ability == null)) return false;
            if (!crossDomainGift || magic.ExistingMagicData != null)
            {
                var powers = Powers(magic.MagicData, candidate);
                if (powers == null || foundations.Any(s => powers.Count(p => p.TMabilityDefs.Contains(s.ability)) != 1)) return false;
                if ((candidate.profileId == "rwom.warlock" || candidate.profileId == "rwom.succubus")
                    && TM_ClassState.PrepareDemonOwners(magic, candidate) == null) return false;
            }
            profile = candidate;
            return true;
        }

        internal static string DefaultAmbiguousFoundationProfile(Pawn pawn, Thing book)
        {
            if (pawn == null || book == null) return null;
            var candidates = FoundationCandidates(pawn, book).ToList();
            if (candidates.Count <= 1) return null;
            string preferred = pawn.gender == Gender.Female ? "rwom.succubus" : "rwom.warlock";
            var match = candidates.FirstOrDefault(c => c.profileId == preferred) ?? candidates[0];
            return match?.profileId;
        }

        internal static bool IsProfileEnabledInSettings(string profileId)
        {
            var s = ModOptions.Settings.Instance;
            if (s == null) return true;
            return profileId switch
            {
                "rwom.arcanist" => s.Arcanist,
                "rwom.fire" => s.FireMage,
                "rwom.ice" => s.IceMage,
                "rwom.lightning" => s.LitMage,
                "rwom.druid" => s.Druid,
                "rwom.paladin" => s.Paladin,
                "rwom.necromancer" => s.Necromancer,
                "rwom.bard" => s.Bard,
                "rwom.priest" => s.Priest,
                "rwom.warlock" => s.Demonkin,
                "rwom.succubus" => s.Demonkin,
                "rwom.geomancer" => s.Geomancer,
                "rwom.summoner" => s.Summoner,
                "rwom.technomancer" => s.Technomancer,
                "rwom.bloodmage" => s.BloodMage,
                "rwom.enchanter" => s.Enchanter,
                "rwom.chronomancer" => s.Chronomancer,
                "rwom.chaos" => s.ChaosMage,
                "rwom.brightmage" => s.Brightmage,
                "rwom.shaman" => s.Shaman,
                "rwom.golemancer" => s.Golemancer,
                "rwom.empath" => s.Empath,
                _ => true
            };
        }

        internal static bool CanUseRandomFoundationBook(Pawn pawn, Thing book)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || book == null || book.Destroyed
                || book.def == null || book.def != TorannMagicDefOf.BookOfQuestion || !book.def.destroyable || book.stackCount < 1)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || HasLegacyClass(pawn))
                return false;
            bool freshMage = (state.Vocation & Vocation.Mage) != 0 && state.Disciplines.Count == 0;
            if (!freshMage && !MulticlassSystem.CanUseCrossDomainMagicBookWithGift(pawn))
                return false;
            if (EligibleRandomProfiles(pawn, book).Any()) return true;
            return CustomClassProgression.EligibleRandomBaseMageClasses(pawn).Count > 0;
        }

        private static System.Collections.Generic.IEnumerable<ClassDisciplineDef> EligibleRandomProfiles(Pawn pawn, Thing book)
        {
            foreach (var p in FoundationProfiles)
            {
                if (!IsProfileEnabledInSettings(p.profileId)) continue;
                if (p.profileId == "rwom.warlock" && pawn.gender == Gender.Female) continue;
                if (p.profileId == "rwom.succubus" && pawn.gender == Gender.Male) continue;
                if (p.profileId == "rwom.bard" && pawn.WorkTagIsDisabled(WorkTags.Social)) continue;
                if (CanUseFoundationInternal(pawn, book, p.profileId, allowRandomBook: true, out _))
                    yield return p;
            }
        }

        internal static bool CompleteRandomFoundationBook(Pawn pawn, Thing book)
        {
            if (pawn == null || !CanUseRandomFoundationBook(pawn, book) || !inFlight.Add(pawn)) return false;
            try
            {
                var builtIn = EligibleRandomProfiles(pawn, book).ToList();
                var custom = CustomClassProgression.EligibleRandomBaseMageClasses(pawn);
                int total = builtIn.Count + custom.Count;
                if (total == 0) return false;
                int pick = Rand.Range(0, total);
                if (pick < builtIn.Count)
                    return CompleteBookOnce(pawn, book, builtIn[pick].profileId, allowRandomBook: true);
                return CustomClassProgression.TryEnrollSpecificBaseClass(pawn, book, custom[pick - builtIn.Count]);
            }
            finally { inFlight.Remove(pawn); }
        }

        internal static Pawn PhysicalActor(Pawn pawn)
            => pawn?.Spawned == true ? pawn
                : (pawn != null && SpiritRebirthState.TryGet(pawn, out var state) && state.HasValidHost(pawn) && !state.DepletionPending
                    ? state.Host : pawn);

        public static bool CanUseAdept(Pawn pawn, Thing book, out ClassDisciplineDef profile)
            => CanUseAdvancement(pawn, book, InitiationStage.Adept, out profile);

        public static bool CanUseMaster(Pawn pawn, Thing book, out ClassDisciplineDef profile)
            => CanUseAdvancement(pawn, book, InitiationStage.Master, out profile);

        private static bool CanUseAdvancement(Pawn pawn, Thing book, InitiationStage next, out ClassDisciplineDef profile)
        {
            profile = null;
            var actor = PhysicalActor(pawn);
            if (pawn == null || pawn.Dead || actor == null || actor.Dead || actor.Downed || !actor.Spawned || book == null || book.Destroyed
                || book.def?.destroyable != true || book.stackCount < 1 || !ClassIdentity.TryGetState(pawn, out var state)
                || (state.Vocation & Vocation.Mage) == 0) return false;
            var path = state.Disciplines.FirstOrDefault(d =>
            {
                if (d == null || d.Domain != DisciplineDomain.Magic) return false;
                var p = ClassIdentity.Profile(d.ClassId);
                return (next == InitiationStage.Adept ? p?.adeptBook : p?.masterBook) == book.def;
            });
            if (path == null || (path.ClassId != WeatherMageProgression.Id && path.ClassId != "rwom.chaos" && path.ClassId != "rwom.priest"
                && path.ClassId != "rwom.necromancer" && path.ClassId != "rwom.fire" && path.ClassId != "rwom.ice" && path.ClassId != "rwom.lightning" && path.ClassId != "rwom.arcanist" && path.ClassId != "rwom.paladin" && path.ClassId != "rwom.summoner" && path.ClassId != "rwom.technomancer" && path.ClassId != "rwom.shaman" && path.ClassId != "rwom.empath" && path.ClassId != "rwom.golemancer" && path.ClassId != "rwom.brightmage" && path.ClassId != "rwom.chronomancer" && path.ClassId != "rwom.enchanter" && path.ClassId != "rwom.bloodmage" && path.ClassId != "rwom.geomancer" && path.ClassId != "rwom.druid" && path.ClassId != "rwom.bard" && path.ClassId != "rwom.warlock" && path.ClassId != "rwom.succubus")) return false;
            var candidate = ClassIdentity.Profile(path.ClassId);
            bool adept = next == InitiationStage.Adept;
            string trial = adept ? candidate?.adeptTrialId : candidate?.masterTrialId;
            if (path?.Stage != (InitiationStage)((int)next - 1) || path.Domain != DisciplineDomain.Magic
                || candidate?.domain != DisciplineDomain.Magic || (adept ? candidate.adeptBook : candidate.masterBook) != book.def
                || trial != ((path.ClassId == WeatherMageProgression.Id || path.ClassId == "rwom.chaos" || path.ClassId == "rwom.warlock" || path.ClassId == "rwom.succubus") ? path.ClassId + (adept ? ".foundation" : ".mastery") : path.ClassId == "rwom.technomancer" ? (adept ? "rwom.technomancer.foundation" : "rwom.technomancer.mastery") : path.ClassId == "rwom.shaman" ? (adept ? "rwom.shaman.foundation" : "rwom.shaman.mastery") : path.ClassId == "rwom.empath" ? (adept ? "rwom.empath.foundation" : "rwom.empath.mastery") : path.ClassId == "rwom.golemancer" ? (adept ? "rwom.golemancer.foundation" : "rwom.golemancer.mastery") : path.ClassId == "rwom.brightmage" ? (adept ? "rwom.brightmage.foundation" : "rwom.brightmage.mastery") : path.ClassId == "rwom.chronomancer" ? (adept ? "rwom.chronomancer.foundation" : "rwom.chronomancer.mastery") : path.ClassId == "rwom.enchanter" ? (adept ? "rwom.enchanter.foundation" : "rwom.enchanter.mastery") : path.ClassId == "rwom.bloodmage" ? (adept ? "rwom.bloodmage.foundation" : "rwom.bloodmage.mastery") : path.ClassId == "rwom.geomancer" ? (adept ? "rwom.geomancer.foundation" : "rwom.geomancer.mastery") : path.ClassId == "rwom.druid" ? (adept ? "rwom.druid.foundation" : "rwom.druid.mastery") : path.ClassId == "rwom.bard" ? (adept ? "rwom.bard.foundation" : "rwom.bard.mastery") : path.ClassId == "rwom.summoner" ? (adept ? "rwom.summoner.foundation" : "rwom.summoner.mastery") : path.ClassId == "rwom.paladin" ? (adept ? "rwom.paladin.foundation" : "rwom.paladin.mastery") : path.ClassId == "rwom.arcanist" ? (adept ? "rwom.arcanist.foundation" : "rwom.arcanist.mastery") : path.ClassId == "rwom.lightning" ? (adept ? "rwom.lightning.foundation" : "rwom.lightning.mastery") : path.ClassId == "rwom.ice" ? (adept ? "rwom.ice.foundation" : "rwom.ice.mastery") : path.ClassId == "rwom.fire" ? (adept ? FireboltDamageTrial.TrialId : FireclawTrial.TrialId)
                    : path.ClassId == "rwom.necromancer" ? (adept ? NecromancerControlTrial.TrialId : NecromancerDeathMarkTrial.TrialId)
                    : adept ? "rwom.priest.heal-ally" : "rwom.priest.purify-ally")
                || !path.CompletedTrials.Contains(trial)) return false;
            if (HasLegacyClass(pawn)) return false;
            var magic = pawn.GetCompAbilityUserMagic();
            var spells = candidate.spells?.Where(s => s != null && s.stage == next).ToList();
            var powers = Powers(magic?.MagicData, candidate);
            int expectedSpells = path.ClassId == WeatherMageProgression.Id ? 2 : path.ClassId == "rwom.chaos" ? 0 : (path.ClassId == "rwom.technomancer" || ((path.ClassId == "rwom.necromancer" || path.ClassId == "rwom.lightning" || path.ClassId == "rwom.druid") && !adept) || ((path.ClassId == "rwom.ice" || path.ClassId == "rwom.arcanist" || path.ClassId == "rwom.paladin" || path.ClassId == "rwom.summoner" || path.ClassId == "rwom.geomancer" || path.ClassId == "rwom.bloodmage" || path.ClassId == "rwom.enchanter" || path.ClassId == "rwom.chronomancer" || path.ClassId == "rwom.brightmage" || path.ClassId == "rwom.shaman" || path.ClassId == "rwom.golemancer") && adept)) ? 2 : 1;
            if (powers == null || spells == null || spells.Count != expectedSpells || spells.Any(s => s.ability == null
                || powers.Count(p => p.TMabilityDefs.Contains(s.ability)) != 1)) return false;
            if (path.ClassId == "rwom.golemancer" && adept && !GolemancerBrands.CanPrepare(magic, path)) return false;
            profile = candidate;
            return true;
        }

        internal static void RestoreUnpaidBook(Pawn pawn, Thing payment, ThingOwner holder)
        {
            if (payment.Destroyed || payment.Spawned || payment.holdingOwner != null) return;
            if (holder != null)
            {
                try { holder.TryAdd(payment, false); }
                catch { if (payment.holdingOwner != null || payment.Spawned) return; }
                if (payment.holdingOwner != null || payment.Spawned) return;
            }
            if (pawn.inventory == null) pawn.inventory = new Pawn_InventoryTracker(pawn);
            pawn.inventory.innerContainer.TryAdd(payment, false);
            if (payment.holdingOwner == null) throw new System.InvalidOperationException("Could not retain unpaid class book.");
        }

        // Called only at the end of the existing UseArtifact job. An interrupted
        // approach/reading never gets here and therefore never pays or teaches.
        public static bool CompleteBook(Pawn pawn, Thing book)
            => CompleteBook(pawn, book, null);

        public static bool CompleteBook(Pawn pawn, Thing book, string selectedProfileId)
        {
            if (pawn == null || !inFlight.Add(pawn)) return false;
            try { if (selectedProfileId == null && WandererLessons.Path(pawn) != null) return WandererLessons.Read(pawn, book); return CompleteBookOnce(pawn, book, selectedProfileId); }
            finally { inFlight.Remove(pawn); }
        }

        private static bool CompleteBookOnce(Pawn pawn, Thing book, string selectedProfileId, bool allowRandomBook = false)
        {
            InitiationStage next = InitiationStage.Foundation;
            ClassDisciplineDef profile;
            bool foundation = selectedProfileId == null
                ? CanUseFoundation(pawn, book, out profile)
                : CanUseFoundationInternal(pawn, book, selectedProfileId, allowRandomBook, out profile);
            if (!foundation)
            {
                if (selectedProfileId != null) return false;
                if (CanUseAdept(pawn, book, out profile)) next = InitiationStage.Adept;
                else if (CanUseMaster(pawn, book, out profile)) next = InitiationStage.Master;
                else return false;
            }
            var actor = PhysicalActor(pawn);
            if (book.Spawned)
            {
                if (actor == null || book.Map != actor.Map || !actor.Position.InHorDistOf(book.Position, 1.5f)) return false;
            }
            else if (actor == null || (book.ParentHolder != actor.carryTracker && book.ParentHolder != actor.inventory)) return false;
            var state = ClassIdentity.Component(pawn).State;
            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            var powerList = Powers(magic?.MagicData, profile);
            var foundationOrStageSpells = profile.spells?.Where(s => s != null && s.stage == next).ToList();
            if (powerList == null || foundationOrStageSpells == null || foundationOrStageSpells.Any(s => s.ability == null || powerList.Count(p => p.TMabilityDefs.Contains(s.ability)) != 1))
                return false;
            var owners = foundationOrStageSpells
                .Select(s => powerList.Single(p => p.TMabilityDefs.Contains(s.ability))).ToList();
            var shared = (profile.profileId == "rwom.warlock" || profile.profileId == "rwom.succubus")
                ? TM_ClassState.PrepareDemonOwners(magic, profile) : null;
            if ((profile.profileId == "rwom.warlock" || profile.profileId == "rwom.succubus") && shared == null) return false;
            var brands = profile.profileId == "rwom.golemancer" && next == InitiationStage.Adept
                ? GolemancerBrands.Prepare(magic, state.Find(profile.profileId)) : null;
            if (profile.profileId == "rwom.golemancer" && next == InitiationStage.Adept && brands == null) return false;
            // Native item destruction is the only payment; no XP or points are spent.
            // Commit persistent owners before runtime/UI callbacks so a refresh failure
            // cannot allow repeating payment or lose the purchased class on reload.
            var holder = book.holdingOwner;
            var payment = book.SplitOff(1);
            if (payment == null) return false;
            try { payment.Destroy(DestroyMode.Vanish); }
            catch
            {
                if (!payment.Destroyed) { RestoreUnpaidBook(actor, payment, holder); return false; }
            }
            if (!payment.Destroyed) { RestoreUnpaidBook(actor, payment, holder); return false; }
            bool upgradedCrossDomain = false;
            if (next == InitiationStage.Foundation && (state.Vocation & Vocation.Mage) == 0)
            {
                state.GrantVocation(Vocation.Mage);
                magic.magicPowersInitialized = true;
                upgradedCrossDomain = true;
            }
            // No external callbacks between this validated storage commit and learned flags.
            bool committed = next == InitiationStage.Foundation
                ? state.TryAddFoundation(profile.profileId, DisciplineDomain.Magic)
                : state.TryAdvanceAfterTrial(profile.profileId, (InitiationStage)((int)next - 1),
                    next == InitiationStage.Adept ? profile.adeptTrialId : profile.masterTrialId);
            if (!committed)
                throw new System.InvalidOperationException("Class initiation changed during book payment.");
            shared?.Apply();
            foreach (var owner in owners) owner.learned = true;
            if (next == InitiationStage.Foundation) ClassEnrollment.FinishMageFoundation(pawn);
            if (brands != null) GolemancerBrands.Commit(state.Find(profile.profileId), brands);
            if (upgradedCrossDomain)
            {
                TM_ClassGenes.SyncClassGenes(pawn);
                Utils.TM_PawnTracker.ResolveComps(pawn);
                magic.RecoverMissingProgression();
                Compatibility.TM_LegacyRecovery.Repair(pawn);
                Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
                VanillaBridgeSync.Sync(pawn);
            }
            ClassSpellAccess.RestoreLearned(magic);
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
            ClassIdentity.Component(pawn).SynchronizeHealthDisplay();
            return true;
        }

        internal static bool CanGrantMulticlassMagicFoundation(Pawn pawn, ClassDisciplineDef profile)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || profile == null || profile.domain != DisciplineDomain.Magic || profile.legacyTrait == null)
                return false;
            if (ManaAllergy.HasManaAllergy(pawn) || HasLegacyClass(pawn)) return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Find(profile.profileId) != null) return false;
            if ((profile.profileId == "rwom.warlock" && (pawn.gender == Gender.Female || state.Find("rwom.succubus") != null))
                || (profile.profileId == "rwom.succubus" && (pawn.gender == Gender.Male || state.Find("rwom.warlock") != null)))
                return false;
            if (profile.profileId == "rwom.bard" && pawn.WorkTagIsDisabled(WorkTags.Social)) return false;
            int expected = profile.profileId == "rwom.priest" ? 3 : (profile.profileId == "rwom.shadow" || profile.profileId == "rwom.chaos" ? 1 : 2);
            var spells = profile.spells?.Where(s => s != null && s.stage == InitiationStage.Foundation).ToList();
            if (spells == null || spells.Count != expected || spells.Any(s => s.ability == null)) return false;
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic?.ExistingMagicData != null)
            {
                var powers = Powers(magic.MagicData, profile);
                if (powers == null || spells.Any(s => powers.Count(p => p.TMabilityDefs.Contains(s.ability)) != 1)) return false;
                if ((profile.profileId == "rwom.warlock" || profile.profileId == "rwom.succubus")
                    && TM_ClassState.PrepareDemonOwners(magic, profile) == null) return false;
            }
            return true;
        }

        internal static bool GrantMulticlassMagicFoundation(Pawn pawn, ClassDisciplineDef profile)
        {
            if (!CanGrantMulticlassMagicFoundation(pawn, profile)) return false;
            Utils.TM_PawnTracker.EnsureClassComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            var state = ClassIdentity.Component(pawn)?.State;
            if (magic == null || state == null) return false;
            var powers = Powers(magic.MagicData, profile);
            var spells = profile.spells?.Where(s => s != null && s.stage == InitiationStage.Foundation).ToList();
            if (powers == null || spells == null || spells.Any(s => powers.Count(p => p.TMabilityDefs.Contains(s.ability)) != 1)) return false;
            var shared = (profile.profileId == "rwom.warlock" || profile.profileId == "rwom.succubus")
                ? TM_ClassState.PrepareDemonOwners(magic, profile) : null;
            if ((profile.profileId == "rwom.warlock" || profile.profileId == "rwom.succubus") && shared == null) return false;
            var owners = spells.Select(s => powers.Single(p => p.TMabilityDefs.Contains(s.ability))).ToList();
            state.GrantVocation(Vocation.Mage);
            magic.magicPowersInitialized = true;
            if (!state.TryAddFoundation(profile.profileId, DisciplineDomain.Magic)) return false;
            shared?.Apply();
            foreach (var owner in owners)
            {
                owner.learned = true;
                GrimoireKnowledge.SyncEntry(pawn, owner.abilityDef, owner.level, true);
            }
            if (pawn.story?.traits != null)
            {
                foreach (var gifted in pawn.story.traits.allTraits.Where(t => t.def == TorannMagicDefOf.TM_Gifted).ToList())
                    pawn.story.traits.RemoveTrait(gifted);
            }
            ClassEnrollment.SyncVocationTrait(pawn, state.Vocation);
            TM_ClassGenes.SyncClassGenes(pawn);
            Utils.TM_PawnTracker.ResolveComps(pawn);
            magic.RecoverMissingProgression();
            Compatibility.TM_LegacyRecovery.Repair(pawn);
            ClassSpellAccess.RestoreLearned(magic);
            Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
            VanillaBridgeSync.Sync(pawn);
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
            ClassIdentity.Component(pawn)?.SynchronizeHealthDisplay();
            return true;
        }
    }
}
