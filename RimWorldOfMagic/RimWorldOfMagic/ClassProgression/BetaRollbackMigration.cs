using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.Compatibility;
using TorannMagic.TMDefs;
using TorannMagic.Utils;
using Verse;

namespace TorannMagic.ClassProgression
{
    /// <summary>
    /// Safely migrates Beta Class Progression pawns back to Classic RWoM traits and runtime
    /// when the player disables "New Progression (Beta)" (either live in Mod Settings or
    /// when loading a Beta save with the setting turned off), and cleans up orphaned
    /// vocation traits, discipline markers, Magic/Might hediffs, and Bio bridge abilities.
    /// </summary>
    internal static class BetaRollbackMigration
    {
        public static void ReconcileGame(Game game)
        {
            if (ClassProgressionFeature.Enabled || game == null) return;

            var seen = new HashSet<Pawn>();
            var maps = game.Maps;
            if (maps != null)
            {
                for (int m = 0; m < maps.Count; m++)
                {
                    var pawns = maps[m]?.mapPawns?.AllPawns;
                    if (pawns == null) continue;
                    var snapshot = pawns.ToList();
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        var pawn = snapshot[i];
                        if (pawn != null && seen.Add(pawn))
                            TryMigratePawnSafe(pawn);
                    }
                }
            }

            var worldPawns = game.World?.worldPawns?.AllPawnsAliveOrDead;
            if (worldPawns != null)
            {
                var snapshot = worldPawns.ToList();
                for (int i = 0; i < snapshot.Count; i++)
                {
                    var pawn = snapshot[i];
                    if (pawn != null && seen.Add(pawn))
                        TryMigratePawnSafe(pawn);
                }
            }
        }

        public static void ReconcileEnableBetaInLiveGame(Game game)
        {
            if (!ClassProgressionFeature.Enabled || game == null) return;

            var seen = new HashSet<Pawn>();
            var maps = game.Maps;
            if (maps != null)
            {
                for (int m = 0; m < maps.Count; m++)
                {
                    var pawns = maps[m]?.mapPawns?.AllPawns;
                    if (pawns == null) continue;
                    var snapshot = pawns.ToList();
                    for (int i = 0; i < snapshot.Count; i++)
                    {
                        var pawn = snapshot[i];
                        if (pawn == null || !seen.Add(pawn) || pawn.Dead || pawn.Destroyed || pawn.RaceProps?.Humanlike != true)
                            continue;
                        try
                        {
                            LegacyClassConversion.TryImport(pawn);
                            TM_LegacyRecovery.Repair(pawn);
                            StoredComponent(pawn)?.SynchronizeHealthDisplay();
                        }
                        catch (Exception ex)
                        {
                            TM_Log.Warning("SaveRecovery", "Live Beta import skipped for " + pawn.LabelShortCap + ": " + ex.Message);
                        }
                    }
                }
            }
        }

        private static CompClassProgression StoredComponent(Pawn pawn) => ClassIdentity.StoredComponent(pawn);

        public static bool TryMigratePawnSafe(Pawn pawn)
        {
            try
            {
                return TryMigratePawn(pawn);
            }
            catch (Exception ex)
            {
                TM_Log.Warning("SaveRecovery", "Beta rollback migration failed for " + (pawn?.LabelShortCap ?? "null") + ": " + ex);
                return false;
            }
        }

        public static bool TryMigratePawn(Pawn pawn)
        {
            if (ClassProgressionFeature.Enabled) return false;
            if (pawn == null || pawn.Dead || pawn.Destroyed || pawn.RaceProps?.Humanlike != true
                || pawn.story?.traits == null || pawn.IsGhoul || pawn.IsShambler)
                return false;
            if (pawn.def == TorannMagicDefOf.TM_SpiritTD || SpiritRebirthFormPolicy.IsEthereal(pawn) || TM_Calc.IsPossessedBySpirit(pawn))
                return false;

            var prog = StoredComponent(pawn);
            if (prog?.SpiritRebirth != null) return false;

            var savedState = prog?.State;
            bool hasVocationTrait = pawn.story.traits.allTraits.Any(
                t => t?.def?.defName != null && t.def.defName.StartsWith("TM_Vocation", StringComparison.Ordinal));
            bool hasDisciplineMarker = pawn.health?.hediffSet?.hediffs.Any(h => h is Hediff_ClassDiscipline) == true;

            // Case 1: Active Beta disciplines -> convert back to Classic class trait(s) while preserving XP/levels/skills.
            if (savedState != null && savedState.Disciplines.Count > 0)
            {
                var classicTraits = ResolveClassicTraits(savedState);
                RemoveVocationTraits(pawn);
                ClassEnrollment.ConsumePotentials(pawn);
                prog.ResetAllProgression();

                TM_PawnTracker.EnsureClassComps(pawn);
                var compMagic = pawn.GetCompAbilityUserMagic();
                var compMight = pawn.GetCompAbilityUserMight();

                foreach (var (td, deg) in classicTraits)
                {
                    if (td == null) continue;
                    int normalized = NormalizeDegree(td, deg);
                    if (!pawn.story.traits.HasTrait(td))
                        AddTraitSafe(pawn, td, normalized);

                    int ccIdx = FindCustomClassIndex(td, normalized);
                    if (ccIdx >= 0)
                    {
                        var cc = TM_ClassUtility.CustomClasses[ccIdx];
                        if (cc.isMage && compMagic != null && (!cc.isAdvancedClass || compMagic.customClass == null))
                        {
                            compMagic.customIndex = ccIdx;
                            compMagic.customClass = cc;
                        }
                        if (cc.isFighter && compMight != null && (!cc.isAdvancedClass || compMight.customClass == null))
                        {
                            compMight.customIndex = ccIdx;
                            compMight.customClass = cc;
                        }
                    }
                }

                TM_PawnTracker.ResolveComps(pawn);
                bool isMagic = TM_ClassState.HasCurrentClass(pawn, true);
                bool isMight = TM_ClassState.HasCurrentClass(pawn, false);

                if (isMagic && compMagic != null)
                {
                    compMagic.RecoverMissingProgression();
                    TM_ClassState.GrantCurrentMagicStarts(compMagic);
                    TM_ClassState.RestoreCurrentMagicRuntime(compMagic);
                    TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
                }
                else if (!isMagic)
                {
                    CleanUnusedMagicDomain(pawn);
                }

                if (isMight && compMight != null)
                {
                    compMight.RecoverMissingProgression();
                    TM_ClassState.GrantCurrentMightStarts(compMight);
                    TM_ClassState.RestoreCurrentMightRuntime(compMight);
                    TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MightUserHD, TorannMagicDefOf.TM_Stamina);
                }
                else if (!isMight)
                {
                    CleanUnusedMightDomain(pawn);
                }

                ResyncKnowledgeAndBridges(pawn, isMagic || isMight);
                RefreshPawnState(pawn);
                return true;
            }

            // Case 2: Uninitiated Beta vocation ("mage" / "warrior" / "warrior-mage" with 0 disciplines) or leftover markers.
            if (savedState != null || hasVocationTrait || hasDisciplineMarker)
            {
                Vocation vocation = savedState?.Vocation ?? VocationFromTraits(pawn);
                RemoveVocationTraits(pawn);
                prog?.ResetAllProgression();

                TM_PawnTracker.ResolveComps(pawn);
                bool hasClassicMagic = TM_ClassState.HasCurrentClass(pawn, true);
                bool hasClassicMight = TM_ClassState.HasCurrentClass(pawn, false);

                if (!hasClassicMagic && (vocation & Vocation.Mage) != 0
                    && TorannMagicDefOf.TM_Gifted != null && !pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted)
                    && !ManaAllergy.HasManaAllergy(pawn))
                {
                    AddTraitSafe(pawn, TorannMagicDefOf.TM_Gifted, 0);
                }

                if (!hasClassicMight && (vocation & Vocation.Warrior) != 0
                    && TorannMagicDefOf.PhysicalProdigy != null && !pawn.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy))
                {
                    AddTraitSafe(pawn, TorannMagicDefOf.PhysicalProdigy, 0);
                }

                if (!hasClassicMagic) CleanUnusedMagicDomain(pawn);
                if (!hasClassicMight) CleanUnusedMightDomain(pawn);

                if (hasClassicMagic || hasClassicMight)
                    TM_LegacyRecovery.Repair(pawn);

                ResyncKnowledgeAndBridges(pawn, hasClassicMagic || hasClassicMight);
                RefreshPawnState(pawn);
                return true;
            }

            // Case 3: Orphaned Magic/Might hediff or Bio bridge abilities on a completely classless pawn
            // (e.g., from an earlier broken Beta-off save where the player removed TM_Vocation* via DevTools).
            bool currentMagic = TM_ClassState.HasCurrentClass(pawn, true);
            bool currentMight = TM_ClassState.HasCurrentClass(pawn, false);
            if (!currentMagic && !currentMight)
            {
                bool hadOrphanedMagicHd = TorannMagicDefOf.TM_MagicUserHD != null
                    && pawn.health?.hediffSet?.HasHediff(TorannMagicDefOf.TM_MagicUserHD) == true;
                bool hadOrphanedMightHd = TorannMagicDefOf.TM_MightUserHD != null
                    && pawn.health?.hediffSet?.HasHediff(TorannMagicDefOf.TM_MightUserHD) == true;
                bool hadOrphanedBridges = pawn.abilities?.abilities?.Any(a => a?.def is TMBridgeAbilityDef) == true;

                if (hadOrphanedMagicHd || hadOrphanedMightHd || hadOrphanedBridges)
                {
                    if (hadOrphanedMagicHd && TorannMagicDefOf.TM_Gifted != null
                        && !pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted) && !ManaAllergy.HasManaAllergy(pawn))
                    {
                        AddTraitSafe(pawn, TorannMagicDefOf.TM_Gifted, 0);
                    }
                    if (hadOrphanedMightHd && TorannMagicDefOf.PhysicalProdigy != null
                        && !pawn.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy))
                    {
                        AddTraitSafe(pawn, TorannMagicDefOf.PhysicalProdigy, 0);
                    }

                    CleanUnusedMagicDomain(pawn);
                    CleanUnusedMightDomain(pawn);
                    ResyncKnowledgeAndBridges(pawn, false);
                    RefreshPawnState(pawn);
                    return true;
                }
            }

            return false;
        }

        private static List<(TraitDef trait, int degree)> ResolveClassicTraits(ClassProgressionState state)
        {
            var list = new List<(TraitDef trait, int degree)>();
            void AddUnique(TraitDef td, int deg)
            {
                if (td != null && !list.Any(x => x.trait == td))
                    list.Add((td, deg));
            }

            foreach (var d in state.Disciplines)
            {
                if (d == null || string.IsNullOrWhiteSpace(d.ClassId)) continue;

                if (d.ClassId == "rwom.necromancer" && d.LichFormActive && TorannMagicDefOf.Lich != null)
                {
                    AddUnique(TorannMagicDefOf.Lich, 0);
                    continue;
                }
                if (d.ClassId == "rwom.wanderer")
                {
                    if ((d.Domain & DisciplineDomain.Magic) != 0) AddUnique(TorannMagicDefOf.TM_Wanderer, 0);
                    if ((d.Domain & DisciplineDomain.Might) != 0) AddUnique(TorannMagicDefOf.TM_Wayfarer, 0);
                    continue;
                }
                if (d.ClassId == "rwom.shadow" || d.ClassId == ShadowWalkerMartialPath.ClassId)
                {
                    if (TorannMagicDefOf.TM_TheShadow != null)
                        AddUnique(TorannMagicDefOf.TM_TheShadow, DefaultCustomOrTraitDegree(TorannMagicDefOf.TM_TheShadow));
                    continue;
                }
                if (d.ClassId == WeatherMageProgression.Id)
                {
                    var wm = TorannMagicDefOf.TM_WeatherMage
                        ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage")
                        ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_WindMage")
                        ?? TorannMagicDefOf.StormBorn;
                    if (wm != null)
                        AddUnique(wm, DefaultCustomOrTraitDegree(wm));
                    continue;
                }
                if (CustomClassProgression.IsCustomProfileId(d.ClassId))
                {
                    var cls = CustomClassProgression.FindClassByProfileId(d.ClassId);
                    if (cls?.classTrait != null)
                        AddUnique(cls.classTrait, cls.traitDegree);
                    continue;
                }
                if (!string.IsNullOrEmpty(d.ImportedTrait))
                {
                    var imported = DefDatabase<TraitDef>.GetNamedSilentFail(d.ImportedTrait);
                    if (imported != null)
                    {
                        AddUnique(imported, DefaultCustomOrTraitDegree(imported));
                        continue;
                    }
                }
                if (d.Domain == DisciplineDomain.Might)
                {
                    string legacyName = LegacyMartialConversion.LegacyTraitName(d.ClassId);
                    if (legacyName != null)
                    {
                        var martialTd = DefDatabase<TraitDef>.GetNamedSilentFail(legacyName);
                        if (martialTd != null)
                        {
                            AddUnique(martialTd, DefaultCustomOrTraitDegree(martialTd));
                            continue;
                        }
                    }
                }
                var builtInTd = BuiltInMagicTrait(d.ClassId) ?? ClassIdentity.Profile(d.ClassId)?.legacyTrait;
                if (builtInTd != null)
                {
                    AddUnique(builtInTd, DefaultCustomOrTraitDegree(builtInTd));
                }
            }
            return list;
        }

        private static TraitDef BuiltInMagicTrait(string classId) => classId switch
        {
            "rwom.fire" => TorannMagicDefOf.InnerFire,
            "rwom.ice" => TorannMagicDefOf.HeartOfFrost,
            "rwom.lightning" => TorannMagicDefOf.StormBorn,
            "rwom.arcanist" => TorannMagicDefOf.Arcanist,
            "rwom.paladin" => TorannMagicDefOf.Paladin,
            "rwom.summoner" => TorannMagicDefOf.Summoner,
            "rwom.druid" => TorannMagicDefOf.Druid,
            "rwom.necromancer" => TorannMagicDefOf.Necromancer,
            "rwom.priest" => TorannMagicDefOf.Priest,
            "rwom.bard" => TorannMagicDefOf.TM_Bard,
            "rwom.warlock" => TorannMagicDefOf.Warlock,
            "rwom.succubus" => TorannMagicDefOf.Succubus,
            "rwom.geomancer" => TorannMagicDefOf.Geomancer,
            "rwom.technomancer" => TorannMagicDefOf.Technomancer,
            "rwom.bloodmage" => TorannMagicDefOf.BloodMage,
            "rwom.enchanter" => TorannMagicDefOf.Enchanter,
            "rwom.chronomancer" => TorannMagicDefOf.Chronomancer,
            "rwom.chaos" => TorannMagicDefOf.ChaosMage,
            "rwom.brightmage" => TorannMagicDefOf.TM_Brightmage,
            "rwom.shaman" => TorannMagicDefOf.TM_Shaman,
            "rwom.golemancer" => TorannMagicDefOf.TM_Golemancer,
            "rwom.empath" => TorannMagicDefOf.TM_Empath,
            "rwom.weather" => TorannMagicDefOf.TM_WeatherMage,
            _ => null
        };

        private static int FindCustomClassIndex(TraitDef td, int degree)
        {
            var classes = TM_ClassUtility.CustomClasses;
            if (classes == null || td == null) return -1;
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i]?.classTrait == td && classes[i].traitDegree == degree)
                    return i;
            }
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i]?.classTrait == td)
                    return i;
            }
            return -1;
        }

        private static int DefaultCustomOrTraitDegree(TraitDef td)
        {
            if (td == null) return 0;
            int idx = FindCustomClassIndex(td, 0);
            int preferred = idx >= 0 ? TM_ClassUtility.CustomClasses[idx].traitDegree : 0;
            return NormalizeDegree(td, preferred);
        }

        private static void AddTraitSafe(Pawn pawn, TraitDef td, int degree)
        {
            if (pawn?.story?.traits == null || td == null) return;
            if (td.degreeDatas != null && td.degreeDatas.Count > 0)
                pawn.story.traits.GainTrait(new Trait(td, degree, false));
            else
                pawn.story.traits.allTraits.Add(new Trait(td, degree, false));
        }

        private static int NormalizeDegree(TraitDef td, int preferred)
        {
            if (td?.degreeDatas != null && td.degreeDatas.Count > 0 && !td.degreeDatas.Any(d => d.degree == preferred))
                return td.degreeDatas[0].degree;
            return preferred;
        }

        private static Vocation VocationFromTraits(Pawn pawn)
        {
            Vocation v = Vocation.None;
            var traits = pawn?.story?.traits?.allTraits;
            if (traits == null) return v;
            for (int i = 0; i < traits.Count; i++)
            {
                string name = traits[i]?.def?.defName;
                if (name == "TM_VocationWarriorMage") v |= Vocation.WarriorMage;
                else if (name == "TM_VocationMage") v |= Vocation.Mage;
                else if (name == "TM_VocationWarrior") v |= Vocation.Warrior;
            }
            return v;
        }

        private static void RemoveVocationTraits(Pawn pawn)
        {
            var traits = pawn?.story?.traits;
            if (traits?.allTraits == null) return;
            for (int i = traits.allTraits.Count - 1; i >= 0; i--)
            {
                var t = traits.allTraits[i];
                if (t?.def?.defName != null && t.def.defName.StartsWith("TM_Vocation", StringComparison.Ordinal))
                    traits.RemoveTrait(t);
            }
        }

        private static void CleanUnusedMagicDomain(Pawn pawn)
        {
            if (TorannMagicDefOf.TM_MagicUserHD != null && pawn.health?.hediffSet != null)
            {
                var hd = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_MagicUserHD);
                if (hd != null) pawn.health.RemoveHediff(hd);
            }
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic != null)
            {
                TM_ClassState.ResetMagicRuntime(magic);
                AccessTools.Field(typeof(CompAbilityUserMagic), "magicData")?.SetValue(magic, null);
                magic.magicPowersInitialized = false;
                magic.magicPowersInitializedForColonist = false;
                magic.customClass = null;
                magic.customIndex = -1;
            }
        }

        private static void CleanUnusedMightDomain(Pawn pawn)
        {
            if (TorannMagicDefOf.TM_MightUserHD != null && pawn.health?.hediffSet != null)
            {
                var hd = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_MightUserHD);
                if (hd != null) pawn.health.RemoveHediff(hd);
            }
            var might = pawn.GetCompAbilityUserMight();
            if (might != null)
            {
                TM_ClassState.ResetMightRuntime(might);
                AccessTools.Field(typeof(CompAbilityUserMight), "mightData")?.SetValue(might, null);
                might.mightPowersInitialized = false;
                might.customClass = null;
                might.customIndex = -1;
            }
        }

        private static void ResyncKnowledgeAndBridges(Pawn pawn, bool hasActiveClass)
        {
            var knowledge = AbilityKnowledgeComp.FromPawn(pawn);
            if (knowledge != null)
            {
                knowledge.ReplaceForEditor(new List<SpellKnowledge>());
                if (hasActiveClass)
                    knowledge.ReimportForEditor();
            }
            if (!hasActiveClass && pawn.abilities?.abilities != null)
            {
                for (int i = pawn.abilities.abilities.Count - 1; i >= 0; i--)
                {
                    if (pawn.abilities.abilities[i]?.def is TMBridgeAbilityDef bridgeDef)
                        pawn.abilities.RemoveAbility(bridgeDef);
                }
            }
            VanillaBridgeSync.Sync(pawn);
        }

        private static void RefreshPawnState(Pawn pawn)
        {
            TM_PawnTracker.ResolveComps(pawn);
            TM_ClassGenes.SyncClassGenes(pawn);
            pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
        }
    }
}
