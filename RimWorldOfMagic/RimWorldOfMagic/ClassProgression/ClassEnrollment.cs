using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using TorannMagic.Compatibility;
using TorannMagic.Utils;
using Verse;

namespace TorannMagic.ClassProgression
{
    public static class ClassEnrollment
    {
        private static readonly HashSet<Pawn> inFlight = new HashSet<Pawn>();
        private static readonly FieldInfo magicDataField = AccessTools.Field(typeof(CompAbilityUserMagic), "magicData");
        private static readonly FieldInfo mightDataField = AccessTools.Field(typeof(CompAbilityUserMight), "mightData");
        private static readonly FieldInfo runtimeDataField = AccessTools.Field(typeof(CompAbilityUser), "abilityData");
        private static readonly FieldInfo[] magicFlags = OwnershipFlags(typeof(CompAbilityUserMagic));
        private static readonly FieldInfo[] mightFlags = OwnershipFlags(typeof(CompAbilityUserMight));
        private static FieldInfo[] OwnershipFlags(System.Type type) => type.GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(f => f.FieldType == typeof(bool) && (f.Name.StartsWith("spell_") || f.Name.StartsWith("skill_") || f.Name == "recallSpell")).ToArray();

        public static bool CanEnrollMage(Pawn pawn) => FreshPotential(pawn, TorannMagicDefOf.TM_Gifted);
        internal static bool UnenrolledWarrior(Pawn pawn) => FreshPotential(pawn, TorannMagicDefOf.PhysicalProdigy);

        private static bool FreshPotential(Pawn pawn, TraitDef potential)
        {
            if (potential == TorannMagicDefOf.TM_Gifted && ManaAllergy.HasManaAllergy(pawn)) return false;
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || pawn.RaceProps?.Humanlike != true
                || pawn.story?.traits == null || pawn.mindState?.mentalStateHandler == null || !pawn.IsColonistPlayerControlled
                || pawn.IsShambler || pawn.IsGhoul || pawn.health == null || pawn.needs == null
                || ClassIdentity.Component(pawn) == null || ClassIdentity.Component(pawn).State != null
                || DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage") == null) return false;
            var traits = pawn.story.traits.allTraits;
            if (potential == null || !traits.Any(t => t.def == potential && !t.Suppressed)
                || traits.Any(t => t.def?.defName?.StartsWith("TM_Vocation") == true)) return false;
            // Match declarations regardless of degree, suppression or enabled settings:
            // this is enrollment, never a migration of a partially recognized class.
            if (traits.Any(t => TM_ClassGroups.MagicEntriesField.Any(e => e.trait == t.def?.defName)
                || TM_ClassGroups.MightEntriesField.Any(e => e.trait == t.def?.defName)
                || (TM_ClassUtility.CustomClasses?.Any(c => c?.classTrait == t.def) ?? false))) return false;
            return HasNoPriorOwnership(pawn);
        }

        internal static bool HasNoPriorOwnership(Pawn pawn)
        {
            foreach (var comp in pawn.AllComps.Where(c => c is CompAbilityUserMagic || c is CompAbilityUserMight))
            {
                var field = comp is CompAbilityUserMagic ? magicDataField : mightDataField;
                if (field == null || runtimeDataField == null || field.GetValue(comp) != null) return false;
                var runtime = runtimeDataField.GetValue(comp) as AbilityData;
                if (runtime?.Count > 0) return false;
                if ((comp is CompAbilityUserMagic ? magicFlags : mightFlags).Any(f => (bool)f.GetValue(comp))) return false;
            }
            return true;
        }

        internal static bool HasChosenClass(Pawn pawn)
        {
            if (pawn?.story?.traits == null) return false;
            // The beta switch suspends a discipline, but the saved owner still exists.
            var state = pawn.AllComps?.OfType<CompClassProgression>().FirstOrDefault()?.State;
            return state?.Disciplines.Count > 0 || ClassInitiation.HasLegacyClass(pawn)
                || pawn.story.traits.allTraits.Any(t => t.def?.defName == "TM_Empath" || t.def == TorannMagicDefOf.TM_Possessor
                    || (TM_ClassUtility.CustomClasses?.Any(c => c?.classTrait == t.def) ?? false));
        }

        internal static bool CanBestow(Pawn pawn, bool magic)
        {
            if (magic && ManaAllergy.HasManaAllergy(pawn)) return false;
            if (pawn?.story?.traits == null || pawn.Dead || HasChosenClass(pawn)) return false;
            var traits = pawn.story.traits;
            var gift = magic ? TorannMagicDefOf.TM_Gifted : TorannMagicDefOf.PhysicalProdigy;
            var vocation = magic ? "TM_VocationMage" : "TM_VocationWarrior";
            return gift != null && !traits.allTraits.Any(t => t.def == gift || t.def.defName == vocation || t.def.defName == "TM_VocationWarriorMage");
        }

        internal static void ConsumePotentials(Pawn pawn)
        {
            var traits = pawn.story?.traits;
            if (traits == null) return;
            foreach (var potential in traits.allTraits.Where(t => t.def == TorannMagicDefOf.TM_Gifted
                || t.def == TorannMagicDefOf.PhysicalProdigy).ToList())
                traits.RemoveTrait(potential);
        }

        internal static void SyncVocationTrait(Pawn pawn, Vocation vocation)
        {
            var traits = pawn?.story?.traits;
            if (traits == null || vocation == Vocation.None) return;
            string defName = (vocation & Vocation.WarriorMage) == Vocation.WarriorMage
                ? "TM_VocationWarriorMage"
                : (vocation & Vocation.Mage) != 0 ? "TM_VocationMage" : "TM_VocationWarrior";
            var target = DefDatabase<TraitDef>.GetNamedSilentFail(defName);
            if (target == null) return;
            foreach (var old in traits.allTraits.Where(t => t.def != target && t.def?.defName?.StartsWith("TM_Vocation") == true).ToList())
                traits.RemoveTrait(old);
            if (!traits.HasTrait(target)) traits.GainTrait(new Trait(target));
        }

        internal static void FinishMageFoundation(Pawn pawn)
        {
            var traits = pawn.story?.traits;
            if (traits == null) return;
            bool pendingGift = traits.HasTrait(TorannMagicDefOf.TM_Gifted)
                || traits.HasTrait(TorannMagicDefOf.PhysicalProdigy);
            ConsumePotentials(pawn);
            var targetVocation = ClassIdentity.TryGetState(pawn, out var state) && state.Vocation != Vocation.None
                ? state.Vocation : Vocation.Mage;
            if (!pendingGift && targetVocation == Vocation.Mage) return;
            SyncVocationTrait(pawn, targetVocation);
        }

        internal static bool CanChooseWanderer(Pawn pawn)
            => pawn?.Spawned == true && !pawn.Dead && !pawn.Downed && pawn.IsColonistPlayerControlled
                && pawn.story?.traits != null && (ClassIdentity.TryGetState(pawn, out var state)
                    ? state.Disciplines.Count == 0 && !ClassInitiation.HasLegacyClass(pawn) : UnenrolledWarrior(pawn))
                && DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationWarriorMage") != null;

        internal static bool ChooseWanderer(Pawn pawn, Vocation route)
            => StartWanderer(pawn, route, false);

        internal static bool ChooseCorpseChild(Pawn pawn, Vocation route)
            => StartWanderer(pawn, route, false, true);

        internal static bool ChooseGeneratedWanderer(Pawn pawn, Vocation route)
            => StartWanderer(pawn, route, true);

        public static bool CanChooseMulticlassWanderer(Pawn pawn, out Vocation availableRoute)
        {
            availableRoute = Vocation.None;
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || !pawn.IsColonistPlayerControlled || pawn.story?.traits == null)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Disciplines.Count == 0 || ClassInitiation.HasLegacyClass(pawn))
                return false;
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationWarriorMage") == null)
                return false;
            bool alreadyHasWanderer = state.Find("rwom.wanderer") != null;
            if (!alreadyHasWanderer && MulticlassSystem.CountOwnedClasses(pawn) >= MulticlassSystem.MaxClassesAllowed)
                return false;

            if ((state.Vocation & Vocation.Mage) == 0
                && !ManaAllergy.HasManaAllergy(pawn)
                && (ModOptions.Settings.Instance?.Wanderer ?? true)
                && pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted))
            {
                availableRoute |= Vocation.Mage;
            }
            if ((state.Vocation & Vocation.Warrior) == 0
                && (ModOptions.Settings.Instance?.Wayfarer ?? true)
                && pawn.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy))
            {
                availableRoute |= Vocation.Warrior;
            }
            return availableRoute != Vocation.None;
        }

        public static bool TryEnrollMulticlassWanderer(Pawn pawn, Vocation route, bool allowAboveCapForTraitRepair = false)
        {
            if (pawn == null || pawn.Dead || pawn.story?.traits == null || route == Vocation.None || (route & ~Vocation.WarriorMage) != 0)
                return false;
            if ((route & Vocation.Mage) != 0 && ManaAllergy.HasManaAllergy(pawn))
                return false;
            var progression = ClassIdentity.Component(pawn);
            if (progression == null || !ClassIdentity.TryGetState(pawn, out var state))
                return false;
            if (progression.SpiritRebirth != null || progression.SpiritRitual != null)
                return false;

            bool alreadyHasWanderer = state.Find("rwom.wanderer") != null;
            if (!allowAboveCapForTraitRepair && !alreadyHasWanderer
                && MulticlassSystem.CountOwnedClasses(pawn) >= MulticlassSystem.MaxClassesAllowed)
                return false;

            TM_PawnTracker.EnsureClassComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            if (magic == null || might == null) return false;

            if (!state.TryAddOrExpandWanderer(route))
                return false;

            var magicDefs = new[] { TorannMagicDefOf.TM_WandererCraft, TorannMagicDefOf.TM_Cantrips };
            var mightDefs = new[] { TorannMagicDefOf.TM_WayfarerCraft, TorannMagicDefOf.TM_FieldTraining };
            if ((route & Vocation.Mage) != 0 && magicDefs.All(d => d != null))
            {
                foreach (var power in magic.MagicData.MagicPowersW.Where(p => p != null && magicDefs.Contains(p.abilityDef)))
                    power.learned = true;
            }
            if ((route & Vocation.Warrior) != 0 && mightDefs.All(d => d != null))
            {
                foreach (var power in might.MightData.MightPowersW.Where(p => p != null && mightDefs.Contains(p.abilityDef)))
                    power.learned = true;
            }

            var traits = pawn.story.traits;
            if ((route & Vocation.Mage) != 0)
            {
                foreach (var t in traits.allTraits.Where(x => x.sourceGene == null && (x.def == TorannMagicDefOf.TM_Gifted || x.def == TorannMagicDefOf.TM_Wanderer)).ToList())
                {
                    if (t.def?.degreeDatas != null && t.def.degreeDatas.Count > 0) traits.RemoveTrait(t);
                    else traits.allTraits.Remove(t);
                }
            }
            if ((route & Vocation.Warrior) != 0)
            {
                foreach (var t in traits.allTraits.Where(x => x.sourceGene == null && (x.def == TorannMagicDefOf.PhysicalProdigy || x.def == TorannMagicDefOf.TM_Wayfarer)).ToList())
                {
                    if (t.def?.degreeDatas != null && t.def.degreeDatas.Count > 0) traits.RemoveTrait(t);
                    else traits.allTraits.Remove(t);
                }
            }

            SyncVocationTrait(pawn, state.Vocation);
            TM_PawnTracker.ResolveComps(pawn);
            TM_LegacyRecovery.Repair(pawn);
            progression.SynchronizeHealthDisplay();
            TM_ClassGenes.SyncClassGenes(pawn);
            if (DefDatabase<NeedDef>.DefCount > 0)
                pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            VanillaBridgeSync.Sync(pawn);
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
            return true;
        }

        public static void ReconcileStrandedWandererTraits(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.story?.traits == null || Scribe.mode != LoadSaveMode.Inactive)
                return;

            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                var progression = ClassIdentity.Component(pawn);
                if (progression?.SpiritRebirth != null || progression?.SpiritRitual != null)
                    return;

                var existingWanderer = state.Find("rwom.wanderer");
                Vocation missingRoute = Vocation.None;
                bool hasWandererTrait = TorannMagicDefOf.TM_Wanderer != null
                    && pawn.story.traits.allTraits.Any(t => t?.def == TorannMagicDefOf.TM_Wanderer && !t.Suppressed);
                bool hasWayfarerTrait = TorannMagicDefOf.TM_Wayfarer != null
                    && pawn.story.traits.allTraits.Any(t => t?.def == TorannMagicDefOf.TM_Wayfarer && !t.Suppressed);

                if (hasWandererTrait && !ManaAllergy.HasManaAllergy(pawn)
                    && ((state.Vocation & Vocation.Mage) == 0 || existingWanderer == null || (existingWanderer.Domain & DisciplineDomain.Magic) == 0))
                {
                    missingRoute |= Vocation.Mage;
                }
                if (hasWayfarerTrait
                    && ((state.Vocation & Vocation.Warrior) == 0 || existingWanderer == null || (existingWanderer.Domain & DisciplineDomain.Might) == 0))
                {
                    missingRoute |= Vocation.Warrior;
                }

                if (missingRoute != Vocation.None)
                    TryEnrollMulticlassWanderer(pawn, missingRoute, allowAboveCapForTraitRepair: true);
                return;
            }

            ReconcileClassicWandererPowers(pawn);
        }

        public static void ReconcileClassicWandererPowers(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.story?.traits == null || Scribe.mode != LoadSaveMode.Inactive)
                return;
            if (ClassIdentity.TryGetState(pawn, out _))
                return;

            bool hasWanderer = TorannMagicDefOf.TM_Wanderer != null && pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Wanderer) && !ManaAllergy.HasManaAllergy(pawn);
            bool hasWayfarer = TorannMagicDefOf.TM_Wayfarer != null && pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Wayfarer);
            if (!hasWanderer && !hasWayfarer)
                return;

            TM_PawnTracker.ResolveComps(pawn);
            if (hasWanderer)
            {
                var magic = pawn.GetCompAbilityUserMagic();
                if (magic != null && magic.SetIsMagicUser() && magic.MagicData != null && !magic.MagicData.EditorSkillsConfigured)
                {
                    foreach (var p in magic.MagicData.MagicPowersW)
                    {
                        if (p != null && (p.abilityDef == TorannMagicDefOf.TM_WandererCraft || p.abilityDef == TorannMagicDefOf.TM_Cantrips))
                            p.learned = true;
                    }
                    if (TorannMagicDefOf.TM_MagicUserHD?.hediffClass != null && pawn.health?.hediffSet != null && DefDatabase<NeedDef>.DefCount > 0)
                        magic.ResolveMana();
                }
            }
            if (hasWayfarer)
            {
                var might = pawn.GetCompAbilityUserMight();
                if (might != null && might.SetIsMightUser() && might.MightData != null && !might.MightData.EditorSkillsConfigured)
                {
                    foreach (var p in might.MightData.MightPowersW)
                    {
                        if (p != null && (p.abilityDef == TorannMagicDefOf.TM_WayfarerCraft || p.abilityDef == TorannMagicDefOf.TM_FieldTraining))
                            p.learned = true;
                    }
                    if (TorannMagicDefOf.TM_MightUserHD?.hediffClass != null && pawn.health?.hediffSet != null && DefDatabase<NeedDef>.DefCount > 0)
                        might.ResolveStamina();
                }
            }
        }

        private static bool EligibleGeneratedWanderer(Pawn pawn)
            => ClassIdentity.Component(pawn) is CompClassProgression comp && comp.State == null
                && pawn.story?.traits != null && pawn.needs != null && pawn.health != null && !pawn.Dead
                && !HasChosenClass(pawn) && HasNoPriorOwnership(pawn);

        private static bool StartWanderer(Pawn pawn, Vocation route, bool generated, bool corpseChild = false)
        {
            bool Available() => generated ? EligibleGeneratedWanderer(pawn) : CanChooseWanderer(pawn);
            if (!Available() || route == Vocation.None || (route & ~Vocation.WarriorMage) != 0) return false;
            var chosenTrait = DefDatabase<TraitDef>.GetNamedSilentFail("TM_Vocation" + route);
            if (chosenTrait == null) return false;
            TM_PawnTracker.EnsureClassComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            if (magic == null || might == null || !Available()) return false;
            var magicDefs = new[] { TorannMagicDefOf.TM_WandererCraft, TorannMagicDefOf.TM_Cantrips };
            var mightDefs = new[] { TorannMagicDefOf.TM_WayfarerCraft, TorannMagicDefOf.TM_FieldTraining };
            if (magicDefs.Any(d => d == null) || mightDefs.Any(d => d == null)) return false;
            var existingMagic = magic.ExistingMagicData?.MagicPowersW;
            var existingMight = might.ExistingMightData?.MightPowersW;
            if (existingMagic != null && magicDefs.Any(d => existingMagic.Count(p => p?.abilityDef == d) != 1)
                || existingMight != null && mightDefs.Any(d => existingMight.Count(p => p?.abilityDef == d) != 1)) return false;
            var progression = ClassIdentity.Component(pawn);
            if (progression.State == null && !progression.BeginNewProgression(route)) return false;
            if (!(corpseChild ? progression.State.ChooseCorpseChild(route) : progression.State.ChooseWanderer(route))) return false;
            if ((route & Vocation.Mage) != 0) foreach (var power in magic.MagicData.MagicPowersW.Where(p => magicDefs.Contains(p.abilityDef))) power.learned = true;
            if ((route & Vocation.Warrior) != 0) foreach (var power in might.MightData.MightPowersW.Where(p => mightDefs.Contains(p.abilityDef))) power.learned = true;
            ConsumePotentials(pawn);
            var traits = pawn.story.traits;
            foreach (var old in traits.allTraits.Where(t => t.def != chosenTrait && t.def.defName.StartsWith("TM_Vocation")).ToList())
                traits.RemoveTrait(old);
            if (!traits.HasTrait(chosenTrait)) traits.GainTrait(new Trait(chosenTrait));
            TM_PawnTracker.ResolveComps(pawn);
            TM_LegacyRecovery.Repair(pawn);
            ClassIdentity.Component(pawn).SynchronizeHealthDisplay();
            // The route is the gene authority for mana/stamina: sync after the
            // state, traits and comps are all in place (the trait-gain hook
            // fires mid-setup, before the vocation is queryable everywhere).
            TM_ClassGenes.SyncClassGenes(pawn);
            return true;
        }

        public static bool TryEnrollMage(Pawn pawn)
        {
            if (!CanEnrollMage(pawn) || !inFlight.Add(pawn)) return false;
            try
            {
                if (!pawn.AllComps.OfType<CompAbilityUserMagic>().Any()) TM_PawnTracker.EnsureClassComps(pawn);
                if (!CanEnrollMage(pawn)) return false;
                var magic = pawn.AllComps.OfType<CompAbilityUserMagic>().FirstOrDefault();
                if (magic == null) return false;
                var vocation = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage");
                var gifted = pawn.story.traits.allTraits.First(t => t.def == TorannMagicDefOf.TM_Gifted && !t.Suppressed);
                // Commit identity before trait hooks; they must see a new empty Mage,
                // not infer a lost legacy class and seed its default spells.
                if (!ClassIdentity.Component(pawn).BeginNewProgression(Vocation.Mage)) return false;
                if (!pawn.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy))
                {
                    pawn.story.traits.RemoveTrait(gifted);
                    pawn.story.traits.GainTrait(new Trait(vocation));
                }
                TM_PawnTracker.ResolveComps(pawn);
                // Missing data initialization is allowed only after the read-only
                // preflight proved there was no previous progression to migrate.
                TM_LegacyRecovery.Repair(pawn);
                pawn.Notify_DisabledWorkTypesChanged();
                pawn.skills?.Notify_SkillDisablesChanged();
                return true;
            }
            finally { inFlight.Remove(pawn); }
        }
    }
}
