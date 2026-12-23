using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.Compatibility;
using TorannMagic.GrimoireEditing;
using TorannMagic.ModOptions;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.ClassProgression
{
    // Scales newly generated non-player Beta mages and fighters to match the
    // player colony's highest progression stage (with weighted variety and
    // pawn combatPower bounds) so mid/late-game Beta raids stay challenging.
    public static class RaiderBetaScaling
    {
        public static InitiationStage HighestColonyStage()
        {
            if (Current.ProgramState != ProgramState.Playing) return InitiationStage.Foundation;
            InitiationStage highest = InitiationStage.Foundation;
            try
            {
                var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;
                if (colonists == null) return highest;
                foreach (var colonist in colonists)
                {
                    var stage = StageOf(colonist);
                    if (stage > highest) highest = stage;
                    if (highest == InitiationStage.Ascended) return highest;
                }
            }
            catch
            {
                // Headless or early map-generation contexts may not have PawnsFinder initialized.
            }
            return highest;
        }

        internal static InitiationStage StageOf(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return InitiationStage.Foundation;
            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                InitiationStage best = InitiationStage.Foundation;
                foreach (var d in state.Disciplines)
                {
                    if (d != null && d.Stage > best) best = d.Stage;
                }
                return best;
            }
            int magicLvl = pawn.GetCompAbilityUserMagic()?.ExistingMagicData?.MagicUserLevel ?? 0;
            int mightLvl = pawn.GetCompAbilityUserMight()?.ExistingMightData?.MightUserLevel ?? 0;
            int lvl = Math.Max(magicLvl, mightLvl);
            if (lvl >= 20) return InitiationStage.Ascended;
            if (lvl >= 12) return InitiationStage.Master;
            if (lvl >= 5) return InitiationStage.Adept;
            return InitiationStage.Foundation;
        }

        internal static InitiationStage RollTargetStage(InitiationStage colonyMax, float combatPower, float roll01)
        {
            if (colonyMax <= InitiationStage.Foundation) return InitiationStage.Foundation;

            InitiationStage rolled;
            switch (colonyMax)
            {
                case InitiationStage.Adept:
                    rolled = roll01 < 0.45f ? InitiationStage.Foundation : InitiationStage.Adept;
                    break;
                case InitiationStage.Master:
                    rolled = roll01 < 0.20f ? InitiationStage.Foundation
                        : roll01 < 0.65f ? InitiationStage.Adept
                        : InitiationStage.Master;
                    break;
                default: // Ascended
                    rolled = roll01 < 0.10f ? InitiationStage.Foundation
                        : roll01 < 0.40f ? InitiationStage.Adept
                        : roll01 < 0.75f ? InitiationStage.Master
                        : InitiationStage.Ascended;
                    break;
            }

            // Elite pawn kinds get a slight upward nudge (capped at colonyMax);
            // very weak pawn kinds cap at Adept.
            if (combatPower >= 120f && rolled < colonyMax)
                rolled = (InitiationStage)((int)rolled + 1);
            else if (combatPower > 0f && combatPower <= 45f && rolled > InitiationStage.Adept)
                rolled = InitiationStage.Adept;

            return rolled;
        }

        private static readonly (string TraitDefName, string MartialId)[] StandaloneMartialClasses =
        {
            ("Gladiator", JobDriver_GladiatorInitiation.ClassId),
            ("TM_Sniper", SniperFoundation.Id),
            ("Bladedancer", BladeCareer.Id),
            ("Ranger", RangerCareer.Id),
            ("TM_Commander", "rwom.commander"),
            ("DeathKnight", "rwom.deathknight"),
            ("TM_Psionic", "rwom.psionic"),
            ("TM_Monk", "rwom.monk"),
            ("Faceless", "rwom.faceless"),
            ("TM_SuperSoldier", "rwom.supersoldier"),
            ("TM_Apothecary", "rwom.apothecary"),
        };

        private sealed class MulticlassCandidate
        {
            public ClassDisciplineDef MagicProfile;
            public string MartialId;
            public string MartialChoice;
            public TM_CustomClass CustomClass;
            public bool Prioritized;
        }

        internal static InitiationStage EffectiveColonyCap(bool ignoreCap, InitiationStage colonyStage)
            => ignoreCap ? InitiationStage.Ascended : colonyStage;

        internal static int RollExtraClassCount(InitiationStage targetStage, int remainingSlots, float firstRoll01, float secondRoll01)
        {
            if (remainingSlots <= 0 || targetStage < InitiationStage.Master) return 0;
            int wanted = 0;
            if (targetStage == InitiationStage.Master)
            {
                if (firstRoll01 < 0.35f) wanted = 1;
            }
            else // Ascended
            {
                if (firstRoll01 < 0.65f)
                {
                    wanted = 1;
                    if (secondRoll01 < 0.25f) wanted = 2;
                }
            }
            return Math.Min(wanted, remainingSlots);
        }

        internal static void EvaluateGeneEligibility(
            Pawn pawn,
            bool biotechActive,
            out bool allowMagic,
            out bool allowMight,
            out HashSet<string> prioritizedMagicIds,
            out HashSet<string> prioritizedMightIds,
            out HashSet<string> prioritizedCustomIds)
        {
            allowMagic = false;
            allowMight = false;
            prioritizedMagicIds = new HashSet<string>(StringComparer.Ordinal);
            prioritizedMightIds = new HashSet<string>(StringComparer.Ordinal);
            prioritizedCustomIds = new HashSet<string>(StringComparer.Ordinal);
            if (pawn == null) return;

            bool manaAllergy = ManaAllergy.HasManaAllergy(pawn);

            if (biotechActive && pawn.genes != null)
            {
                var genes = pawn.genes.GenesListForReading;
                if (genes != null)
                {
                    foreach (var gene in genes)
                    {
                        if (gene == null || !gene.Active || gene.def == null) continue;
                        string gn = gene.def.defName;
                        if (gn == "TM_ManaGene" || gn == "TM_HiddenMageGene")
                            allowMagic = true;
                        else if (gn == "TM_StaminaGene" || gn == "TM_SleepingWarriorGene")
                            allowMight = true;

                        var forcedTraits = gene.def.forcedTraits;
                        if (forcedTraits == null) continue;
                        foreach (var ft in forcedTraits)
                        {
                            string traitName = ft?.def?.defName;
                            if (string.IsNullOrEmpty(traitName)) continue;

                            foreach (var profile in ClassInitiation.FoundationProfiles)
                            {
                                if (profile?.domain == DisciplineDomain.Magic && profile.legacyTrait?.defName == traitName)
                                {
                                    prioritizedMagicIds.Add(profile.profileId);
                                    allowMagic = true;
                                }
                            }
                            foreach (var entry in StandaloneMartialClasses)
                            {
                                if (entry.TraitDefName == traitName)
                                {
                                    prioritizedMightIds.Add(entry.MartialId);
                                    allowMight = true;
                                }
                            }
                            var customClasses = TM_ClassUtility.CustomClasses;
                            if (customClasses != null)
                            {
                                foreach (var cc in customClasses)
                                {
                                    if (cc != null && !cc.isAdvancedClass && cc.classTrait?.defName == traitName)
                                    {
                                        string profId = CustomClassProgression.ProfileIdFor(cc.classTrait);
                                        if (!string.IsNullOrEmpty(profId))
                                            prioritizedCustomIds.Add(profId);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                var traits = pawn.story?.traits;
                if (traits != null)
                {
                    if (TorannMagicDefOf.TM_Gifted != null && traits.HasTrait(TorannMagicDefOf.TM_Gifted))
                        allowMagic = true;
                    if (TorannMagicDefOf.PhysicalProdigy != null && traits.HasTrait(TorannMagicDefOf.PhysicalProdigy))
                        allowMight = true;
                }
            }

            if (manaAllergy)
                allowMagic = false;
        }

        internal static int TryGrantGeneMulticlasses(
            Pawn pawn,
            ClassProgressionState state,
            InitiationStage targetStage,
            float firstRoll01,
            float secondRoll01)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed || pawn.Downed || state == null) return 0;
            if (targetStage < InitiationStage.Master) return 0;

            int maxClasses = Settings.ClampMaxClassesPerPawn(Settings.Instance?.maxClassesPerPawn ?? 2);
            int remainingSlots = maxClasses - state.Disciplines.Count(d => d != null);
            int wanted = RollExtraClassCount(targetStage, remainingSlots, firstRoll01, secondRoll01);
            if (wanted <= 0) return 0;

            EvaluateGeneEligibility(
                pawn,
                ModsConfig.BiotechActive,
                out bool allowMagic,
                out bool allowMight,
                out var prioritizedMagicIds,
                out var prioritizedMightIds,
                out var prioritizedCustomIds);

            if (!allowMagic && !allowMight && prioritizedCustomIds.Count == 0) return 0;

            bool manaAllergy = ManaAllergy.HasManaAllergy(pawn);
            var prioritized = new List<MulticlassCandidate>();
            var general = new List<MulticlassCandidate>();

            void AddCandidate(MulticlassCandidate c)
            {
                if (c.Prioritized) prioritized.Add(c);
                else general.Add(c);
            }

            if (allowMagic)
            {
                foreach (var profile in ClassInitiation.FoundationProfiles)
                {
                    if (profile == null || profile.domain != DisciplineDomain.Magic) continue;
                    if (!ClassInitiation.IsProfileEnabledInSettings(profile.profileId)) continue;
                    if (!ClassInitiation.CanGrantMulticlassMagicFoundation(pawn, profile)) continue;
                    AddCandidate(new MulticlassCandidate
                    {
                        MagicProfile = profile,
                        Prioritized = prioritizedMagicIds.Contains(profile.profileId)
                    });
                }
            }

            if (allowMight)
            {
                foreach (var entry in StandaloneMartialClasses)
                {
                    if (!MulticlassSystem.IsMartialEnabledInSettings(entry.MartialId)) continue;
                    var choices = JobDriver_GladiatorInitiation.ChoiceOptions(entry.MartialId);
                    if (choices == null || choices.Length == 0) continue;
                    string choice = choices[Rand.Range(0, choices.Length)];
                    if (!JobDriver_GladiatorInitiation.CanGrantMulticlassFoundation(pawn, entry.MartialId, choice)) continue;
                    AddCandidate(new MulticlassCandidate
                    {
                        MartialId = entry.MartialId,
                        MartialChoice = choice,
                        Prioritized = prioritizedMightIds.Contains(entry.MartialId)
                    });
                }
            }

            var customClasses = TM_ClassUtility.CustomClasses;
            if (customClasses != null)
            {
                foreach (var cc in customClasses)
                {
                    if (cc == null || cc.isAdvancedClass || cc.classTrait == null) continue;
                    if (!FactionClassWeightSettings.IsCustomClassGloballyEnabled(cc, Settings.Instance)) continue;
                    string profId = CustomClassProgression.ProfileIdFor(cc.classTrait);
                    bool isPrioritized = !string.IsNullOrEmpty(profId) && prioritizedCustomIds.Contains(profId);
                    if (cc.isMage && manaAllergy) continue;
                    if (!isPrioritized)
                    {
                        if (cc.isMage && !allowMagic) continue;
                        if (cc.isFighter && !allowMight) continue;
                        if (!cc.isMage && !cc.isFighter) continue;
                    }
                    if (!CustomClassProgression.CanGrantMulticlassCustomBase(pawn, cc)) continue;
                    AddCandidate(new MulticlassCandidate
                    {
                        CustomClass = cc,
                        Prioritized = isPrioritized
                    });
                }
            }

            int granted = 0;
            while (granted < wanted && state.Disciplines.Count(d => d != null) < maxClasses)
            {
                var pool = prioritized.Count > 0 ? prioritized : general;
                if (pool.Count == 0) break;
                int idx = Rand.Range(0, pool.Count);
                var pick = pool[idx];
                pool.RemoveAt(idx);

                bool ok = false;
                if (pick.MagicProfile != null)
                    ok = ClassInitiation.GrantMulticlassMagicFoundation(pawn, pick.MagicProfile);
                else if (pick.MartialId != null)
                    ok = JobDriver_GladiatorInitiation.GrantMulticlassFoundation(pawn, pick.MartialId, pick.MartialChoice);
                else if (pick.CustomClass != null)
                    ok = CustomClassProgression.GrantMulticlassCustomBase(pawn, pick.CustomClass);

                if (ok) granted++;
            }

            return granted;
        }

        public static void ApplyIfEligible(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed || Scribe.mode != LoadSaveMode.Inactive) return;
            if (!ClassProgressionFeature.Enabled || Current.ProgramState != ProgramState.Playing) return;
            if (pawn.Faction == Faction.OfPlayer) return;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Disciplines.Count == 0) return;

            bool ignoreColonyCap = Settings.Instance?.ignoreColonyStageCapForEnemies == true;
            var colonyMax = EffectiveColonyCap(ignoreColonyCap, HighestColonyStage());
            if (colonyMax <= InitiationStage.Foundation) return;

            float combatPower = pawn.kindDef?.combatPower ?? 75f;
            var targetStage = RollTargetStage(colonyMax, combatPower, Rand.Value);
            ApplyToStage(pawn, targetStage);
        }

        internal static void ApplyToStage(Pawn pawn, InitiationStage targetStage)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Disciplines.Count == 0) return;

            var primaryIds = new HashSet<string>(
                state.Disciplines.Where(d => d != null && !string.IsNullOrEmpty(d.ClassId)).Select(d => d.ClassId),
                StringComparer.Ordinal);

            if (Settings.Instance?.enemyRaidMulticlass == true && targetStage >= InitiationStage.Master)
            {
                TryGrantGeneMulticlasses(pawn, state, targetStage, Rand.Value, Rand.Value);
            }

            int targetLevel = LevelForStage(targetStage);
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();

            if ((state.Vocation & Vocation.Mage) != 0 && magic?.ExistingMagicData != null)
                magic.ExistingMagicData.MagicUserLevel = Math.Max(magic.ExistingMagicData.MagicUserLevel, targetLevel);
            if ((state.Vocation & Vocation.Warrior) != 0 && might?.ExistingMightData != null)
                might.ExistingMightData.MightUserLevel = Math.Max(might.ExistingMightData.MightUserLevel, targetStage == InitiationStage.Ascended ? Math.Max(targetLevel, 30) : targetLevel);

            if (targetStage <= InitiationStage.Foundation) return;

            InitiationStage secondaryStage = targetStage > InitiationStage.Master ? InitiationStage.Master : targetStage;
            foreach (var path in state.Disciplines.ToList())
            {
                if (path == null || path.ClassId == "rwom.wanderer") continue;
                var disciplineTarget = primaryIds.Contains(path.ClassId) ? targetStage : secondaryStage;
                AdvanceDiscipline(pawn, path, disciplineTarget);
            }

            InvestSkillRanks(pawn, state, targetStage);

            if ((state.Vocation & Vocation.Mage) != 0 && magic?.ExistingMagicData != null)
                ClassSpellAccess.RestoreLearned(magic);
            if ((state.Vocation & Vocation.Warrior) != 0 && might?.ExistingMightData != null)
                TM_ClassState.RestoreCurrentMightRuntime(might);

            ClassIdentity.Component(pawn)?.SynchronizeHealthDisplay();
        }

        private static int LevelForStage(InitiationStage stage)
        {
            switch (stage)
            {
                case InitiationStage.Adept: return Rand.RangeInclusive(6, 10);
                case InitiationStage.Master: return Rand.RangeInclusive(14, 19);
                case InitiationStage.Ascended: return Rand.RangeInclusive(22, 30);
                default: return Rand.RangeInclusive(1, 3);
            }
        }

        private static void AdvanceDiscipline(Pawn pawn, DisciplineProgress path, InitiationStage targetStage)
        {
            if (CustomClassProgression.IsCustomProfileId(path.ClassId))
            {
                while (path.Stage < targetStage && CustomClassProgression.TryAdvanceStage(pawn, path.ClassId)) { }
                return;
            }

            if (path.Domain == DisciplineDomain.Magic)
            {
                if (path.Stage == InitiationStage.Foundation && targetStage >= InitiationStage.Adept)
                    GrimoireStageEditor.AdvanceMagic(pawn, path.ClassId, InitiationStage.Foundation, true, out _);
                if (path.Stage == InitiationStage.Adept && targetStage >= InitiationStage.Master)
                    GrimoireStageEditor.AdvanceMagic(pawn, path.ClassId, InitiationStage.Adept, true, out _);
                if (path.Stage == InitiationStage.Master && targetStage >= InitiationStage.Ascended)
                    GrimoireStageEditor.AscendMagic(pawn, path.ClassId, true, out _);
                return;
            }

            if (path.Domain == DisciplineDomain.Might)
            {
                if (GrimoireMartialEditor.NeedsSchool(pawn))
                {
                    var schools = GrimoireMartialEditor.Schools.ToList();
                    if (schools.Count > 0)
                        GrimoireMartialEditor.SelectSchool(pawn, schools[Rand.Range(0, schools.Count)], out _);
                }
                while (path.Stage < targetStage)
                {
                    var expected = path.Stage;
                    var choices = GrimoireMartialEditor.Choices(pawn, path.ClassId, expected);
                    if (choices == null || choices.Count == 0) break;
                    var pick = choices[Rand.Range(0, choices.Count)];
                    if (!GrimoireMartialEditor.Advance(pawn, path.ClassId, expected, pick.Id, true, out _)) break;
                }
            }
        }

        private static void InvestSkillRanks(Pawn pawn, ClassProgressionState state, InitiationStage targetStage)
        {
            int maxRank = targetStage == InitiationStage.Ascended ? 2
                : targetStage == InitiationStage.Master ? 1
                : 0;
            if (maxRank <= 0) return;

            if ((state.Vocation & Vocation.Mage) != 0)
            {
                var magic = pawn.GetCompAbilityUserMagic();
                var data = magic?.ExistingMagicData;
                if (data != null)
                {
                    foreach (var power in ClassSpellAccess.ClassPowers(pawn, data))
                    {
                        if (power?.learned != true || power.TMabilityDefs == null || power.TMabilityDefs.Count <= 1) continue;
                        int cap = Math.Min(maxRank, power.TMabilityDefs.Count - 1);
                        if (power.level < cap) power.level = Rand.RangeInclusive(1, cap);
                    }
                }
            }
            if ((state.Vocation & Vocation.Warrior) != 0)
            {
                var might = pawn.GetCompAbilityUserMight();
                var data = might?.ExistingMightData;
                if (data != null)
                {
                    foreach (var power in data.AllMightPowers)
                    {
                        if (power?.learned != true || power.TMabilityDefs == null || power.TMabilityDefs.Count <= 1) continue;
                        int cap = Math.Min(maxRank, power.TMabilityDefs.Count - 1);
                        if (power.level < cap) power.level = Rand.RangeInclusive(1, cap);
                    }
                }
            }
        }
    }
}
