using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Utils;
using Verse;

namespace TorannMagic.Factions
{
    public static class FactionClassAssignment
    {
        private sealed class Receipt { public bool Assigned; public bool InFlight; }
        private static readonly ConditionalWeakTable<Pawn, Receipt> receipts = new ConditionalWeakTable<Pawn, Receipt>();

        public static bool IsTooYoungForFactionRole(Pawn pawn)
        {
            if (pawn?.ageTracker == null)
                return false;
            if (pawn.def?.race?.lifeStageAges != null && pawn.def.race.lifeStageAges.Count > 0)
            {
                DevelopmentalStage stage = pawn.DevelopmentalStage;
                if (stage == DevelopmentalStage.Newborn || stage == DevelopmentalStage.Baby)
                    return true;
            }
            return pawn.ageTracker.AgeBiologicalYears < 6;
        }

        public static bool HasExplicitRole(Pawn pawn)
            => !string.IsNullOrEmpty(pawn?.kindDef?.GetModExtension<FactionClassRole>()?.profileId)
               && !IsTooYoungForFactionRole(pawn);

        // Creation/reconciliation only. A saved receipt survives recruitment and
        // deliberate class removal; a spawn or faction change never grants again.
        public static bool EnsureClass(Pawn pawn)
        {
            if (string.IsNullOrEmpty(pawn?.kindDef?.GetModExtension<FactionClassRole>()?.profileId) ||
                pawn.story?.traits == null || pawn.health == null || pawn.needs == null ||
                pawn.Dead || pawn.Destroyed || pawn.IsShambler || pawn.IsGhoul) return false;
            var receipt = receipts.GetValue(pawn, _ => new Receipt());
            if (receipt.Assigned) return true;
            if (receipt.InFlight) return false;
            if (IsTooYoungForFactionRole(pawn))
            {
                // Biotech births and Growth Vat embryos inherit geneticMother.kindDef (e.g. a recruited
                // TM_CovenArchmage). Stamp the receipt without granting an adult combatant class so the
                // newborn preserves its inherited gift (TM_Gifted / PhysicalProdigy) permanently.
                receipt.Assigned = true;
                return false;
            }
            // Never overwrite a recycled pawn, an editor choice or partially created owners.
            if (ClassIdentity.StoredComponent(pawn)?.State != null || ClassEnrollment.HasChosenClass(pawn) ||
                !ClassEnrollment.HasNoPriorOwnership(pawn)) { receipt.Assigned = true; return false; }
            var role = pawn.kindDef.GetModExtension<FactionClassRole>();
            var traitName = TraitName(role.profileId);
            var trait = traitName == null ? null : DefDatabase<TraitDef>.GetNamedSilentFail(traitName);
            if (trait == null || role.hybrid && role.profileId != "rwom.shadow") return false;
            receipt.InFlight = true;
            try
            {
                TM_PawnTracker.EnsureClassComps(pawn);
                bool granted;
                if (role.hybrid)
                {
                    // The shipped Shadow already owns both domains. Its audited
                    // import preserves these owners and earned ranks in beta.
                    var progression = ClassIdentity.StoredComponent(pawn);
                    bool keepClassic = progression?.DebugKeepClassic ?? false;
                    // Trait/need hooks must not import the temporary all-skills
                    // NPC loadout before its creation-time tier is bounded.
                    if (progression != null) progression.DebugKeepClassic = true;
                    try { granted = GrantClassic(pawn, trait, role.profileId, true, true) && LimitNewHybridToFoundation(pawn); }
                    finally { if (progression != null) progression.DebugKeepClassic = keepClassic; }
                    if (granted && ClassProgressionFeature.Enabled)
                    {
                        LegacyClassConversion.TryImport(pawn);
                        var state = ClassIdentity.StoredComponent(pawn)?.State;
                        granted = state?.Vocation == Vocation.WarriorMage && state.Find("rwom.shadow") != null &&
                            state.Find("rwom.shadowwalker") != null;
                        if (!granted) Failure(pawn, "hybrid import");
                    }
                }
                else if (ClassProgressionFeature.Enabled)
                {
                    granted = IsMagic(role.profileId)
                        ? ClassInitiation.TryGrantStartingFoundation(pawn, trait)
                        : JobDriver_GladiatorInitiation.TryGrantRolledFoundation(pawn, trait);
                    if (granted) RaiderBetaScaling.ApplyIfEligible(pawn);
                }
                else granted = GrantClassic(pawn, trait, role.profileId, IsMagic(role.profileId), false);
                receipt.Assigned = granted;
                if (!granted) Log.Warning("[RWoM] Could not initialize faction class " + role.profileId + " for " + pawn.ThingID);
                return granted;
            }
            finally { receipt.InFlight = false; }
        }

        private static string TraitName(string id) => id switch
        {
            "rwom.fire" => "InnerFire", "rwom.necromancer" => "Necromancer", "rwom.warlock" => "Warlock",
            "rwom.gladiator" => "Gladiator", "rwom.bladedancer" => "Bladedancer", "rwom.commander" => "TM_Commander",
            "rwom.sniper" => "TM_Sniper", "rwom.ranger" => "Ranger", "rwom.arcanist" => "Arcanist", "rwom.shadow" => "TM_TheShadow", _ => null
        };

        private static bool IsMagic(string id) => id == "rwom.fire" || id == "rwom.necromancer" ||
            id == "rwom.warlock" || id == "rwom.arcanist" || id == "rwom.shadow";

        // Only called inside a fresh faction assignment, never on saved owners.
        // Native custom-class NPC initialization unlocks the complete fighter
        // list. Shadow import correctly reads that as Master; this recruit has
        // only earned the normal foundation choice (ShadowStrike), not that tier.
        private static bool LimitNewHybridToFoundation(Pawn pawn)
        {
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            var spells = ClassIdentity.Profile("rwom.shadow")?.spells?
                .Where(s => s.stage == InitiationStage.Foundation && s.ability != null).Select(s => s.ability).ToList();
            var arcane = magic?.ExistingMagicData?.MagicPowersShadow;
            var martial = might?.ExistingMightData?.MightPowersShadow;
            if (spells == null || spells.Count == 0 || arcane == null || martial == null ||
                spells.Any(s => arcane.Count(p => p.TMabilityDefs.Contains(s)) != 1) ||
                martial.Count(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowStrike)) != 1) return Failure(pawn, "hybrid foundation owner validation");
            foreach (var power in arcane)
            {
                power.learned = spells.Any(s => power.TMabilityDefs.Contains(s));
                if (!power.learned) foreach (var def in power.TMabilityDefs) magic.RemovePawnAbility(def);
            }
            foreach (var power in martial)
            {
                power.learned = power.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowStrike);
                if (!power.learned) foreach (var def in power.TMabilityDefs) might.RemovePawnAbility(def);
            }
            return true;
        }

        private static bool GrantClassic(Pawn pawn, TraitDef trait, string profileId, bool mage, bool hybrid)
        {
            if (hybrid && TM_ClassUtility.CustomClasses?.Count(c => c?.classTrait == trait && c.isMage && c.isFighter) != 1)
                return Failure(pawn, "hybrid registration");
            var degree = trait.degreeDatas.FirstOrDefault(d => d.degree == 0)?.degree ?? trait.degreeDatas.First().degree;
            ClassEnrollment.ConsumePotentials(pawn);
            pawn.story.traits.GainTrait(new Trait(trait, degree));
            TM_PawnTracker.ResolveComps(pawn);
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            if (mage)
            {
                if (magic?.IsMagicUser != true) return Failure(pawn, "classic magic identity after trait grant");
                // Fresh comps default this gate to true. As in the existing
                // explicit class-grant path, open it before resolving abilities;
                // otherwise ResolveFactionChange creates no MagicData at all.
                Traverse.Create(magic).Field("colonistPowerCheck").SetValue(false);
                magic.ResolveFactionChange();
                magic.magicPowersInitialized = true;
                if (profileId == "rwom.necromancer") AlignNewNecromancerMasterRoll(magic);
                // Faction specialists always know their foundation. The classic
                // NPC roll may still choose additional powers, never zero spells.
                var profile = ClassIdentity.Profile(profileId);
                var powers = ClassInitiation.Powers(magic.ExistingMagicData, profile);
                if (profile == null || powers == null) return Failure(pawn, "classic magic data/profile after ResolveFactionChange");
                foreach (var spell in profile.spells.Where(s => s.stage == InitiationStage.Foundation))
                {
                    var power = powers.SingleOrDefault(p => p.TMabilityDefs.Contains(spell.ability));
                    if (power == null) return Failure(pawn, "classic foundation spell owner " + spell.ability?.defName);
                    power.learned = true;
                    if (!magic.AbilityData.Powers.Any(p => p.Def == power.abilityDef)) magic.AddPawnAbility(power.abilityDef);
                }
                magic.ResolveMana();
            }
            if (!mage || hybrid)
            {
                if (might?.IsMightUser != true) return Failure(pawn, "classic might identity after trait grant");
                might.AssignAbilities();
                might.ResolveStamina();
            }
            TM_ClassGenes.SyncClassGenes(pawn);
            return pawn.story.traits.HasTrait(trait) && (!mage || magic.ExistingMagicData != null) &&
                (mage && !hybrid || might.ExistingMightData != null) || Failure(pawn, "classic final owners");
        }

        // Fresh NPC initialization marks DeathBolt learned even when its random
        // master grant failed. Persist the actual result, otherwise reload's
        // learned-power restoration silently grants an extra master spell.
        // This is creation-only; existing pawns and earned ranks are untouched.
        private static void AlignNewNecromancerMasterRoll(CompAbilityUserMagic magic)
        {
            var owner = magic.ExistingMagicData?.MagicPowersN
                .SingleOrDefault(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_DeathBolt));
            if (owner != null)
                owner.learned = magic.AbilityData.Powers.Any(a => a != null && owner.TMabilityDefs.Contains(a.Def));
        }

        private static bool Failure(Pawn pawn, string stage)
        {
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            var progression = ClassIdentity.StoredComponent(pawn);
            var shadow = ClassIdentity.Profile("rwom.shadow");
            var registrations = TM_ClassUtility.CustomClasses?.Where(c => c?.classTrait == TorannMagicDefOf.TM_TheShadow).ToList();
            var path = AdditionalMartialRegistry.ForId("rwom.shadowwalker");
            Log.Warning("[RWoM] Faction class failure stage=" + stage + " pawn=" + pawn.ThingID +
                " kind=" + pawn.kindDef?.defName + " traits=" + string.Join(",", pawn.story.traits.allTraits.Select(t => t.def.defName + ":" + t.Degree + ":suppressed=" + t.Suppressed)) +
                " magicOwner=" + (magic?.ExistingMagicData != null) + " mightOwner=" + (might?.ExistingMightData != null) +
                " progression=" + (progression != null) + ":" + progression?.State?.Vocation + ":pin=" + progression?.DebugKeepClassic +
                " shadowRegistrations=" + registrations?.Count + " registration=" + string.Join(";", registrations?.Select(c => c.traitDegree + ":" + c.isMage + ":" + c.isFighter + ":" + c.fullScript?.defName) ?? Enumerable.Empty<string>()) +
                " profileBook=" + shadow?.foundationBook?.defName + " martialBookCompatible=" + (path != null && shadow?.foundationBook != null && path.SupportsBook(shadow.foundationBook)));
            return false;
        }

        [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
        private static class GeneratedPawn
        {
            private static void Postfix(Pawn __result) => EnsureClass(__result);
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExposeData))]
        private static class SavedReceipt
        {
            private static void Postfix(Pawn __instance)
            {
                var receipt = receipts.GetValue(__instance, _ => new Receipt());
                Scribe_Values.Look(ref receipt.Assigned, "rwomFactionClassAssigned", false);
            }
        }
    }
}
