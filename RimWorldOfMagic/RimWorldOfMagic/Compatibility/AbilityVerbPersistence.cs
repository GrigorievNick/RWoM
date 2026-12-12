#if RW17
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using AbilityUser;
using HarmonyLib;
using Verse;

namespace TorannMagic.Compatibility
{
    // The ability owns the verb. Jobs and warmup stances retain references to
    // that same object; recreating a cast on load would replay admission/payment.
    internal static class AbilityVerbPersistence
    {
        private sealed class SavedVerb : IExposable
        {
            public AbilityDef def;
            public Verb_UseAbility verb;
            public void ExposeData()
            {
                Scribe_Defs.Look(ref def,"ability");
                Scribe_Deep.Look(ref verb,"verb");
            }
        }
        private sealed class SavedState { public List<SavedVerb> verbs; }
        private static readonly ConditionalWeakTable<CompAbilityUser,SavedState> States = new ConditionalWeakTable<CompAbilityUser,SavedState>();
        private static readonly System.Reflection.FieldInfo VerbField = AccessTools.Field(typeof(PawnAbility),"verb");
        private sealed class SelfLoadState { public bool waiting; }
        private static readonly ConditionalWeakTable<Verse.AI.JobDriver,SelfLoadState> SelfLoads = new ConditionalWeakTable<Verse.AI.JobDriver,SelfLoadState>();
        private static volatile int pendingSelfLoadsCount;
        internal static bool WaitingSelf(Verse.AI.JobDriver driver)
            => pendingSelfLoadsCount > 0 && driver != null && SelfLoads.TryGetValue(driver,out var state) && state.waiting;

        internal static bool DeferSelf(Verse.AI.JobDriver driver)
        {
            if (!(driver is AbilityUser.JobDriver_CastAbilitySelf) && !(driver is TMJobDriver_CastAbilitySelf)) return false;
            var verb=driver.job?.verbToUse as Verb_UseAbility;
            if (verb==null || driver.pawn==null) return false;
            // Restrict the shared Jecs driver hook to verbs serialized by RWoM.
            bool Saved(CompAbilityUser comp) => comp!=null && States.TryGetValue(comp,out var saved) &&
                saved.verbs!=null && saved.verbs.Any(v=>ReferenceEquals(v?.verb,verb));
            if (!Saved(driver.pawn.GetCompAbilityUserMagic()) && !Saved(driver.pawn.GetCompAbilityUserMight())) return false;
            var state = SelfLoads.GetOrCreateValue(driver);
            if (!state.waiting)
            {
                state.waiting = true;
                System.Threading.Interlocked.Increment(ref pendingSelfLoadsCount);
            }
            return true;
        }

        internal static void RestoreSelf(Verse.AI.JobDriver driver)
        {
            if (!WaitingSelf(driver)) return;
            var state = SelfLoads.GetOrCreateValue(driver);
            if (state.waiting)
            {
                state.waiting = false;
                int dec = System.Threading.Interlocked.Decrement(ref pendingSelfLoadsCount);
                if (dec < 0) pendingSelfLoadsCount = 0;
            }
            var pawn=driver.pawn;
            if (pawn?.jobs?.curDriver!=driver || pawn.CurJob!=driver.job) return;
            var verb=driver.job.verbToUse as Verb_UseAbility;
            var ability=verb?.Ability;
            if (ability==null || ability.Pawn!=pawn || !ability.AbilityUser.AbilityData.Powers.Contains(ability) ||
                !ReferenceEquals(ability.Verb,verb) || pawn.Dead || !pawn.Spawned)
            {
                (driver as TMJobDriver_CastAbilitySelf)?.CancelLoadedCast();
                pawn.stances?.SetStance(new Verse.Stance_Mobile());
                driver.EndJobWith(Verse.AI.JobCondition.Incompletable);
                return;
            }
            var self=driver as TMJobDriver_CastAbilitySelf;
            if(self!=null) self.RebuildingLoadedToils=true;
            try { AccessTools.Method(typeof(Verse.AI.JobDriver),"SetupToils").Invoke(driver,null); }
            finally { if(self!=null) self.RebuildingLoadedToils=false; }
        }
        internal static bool Applies(PawnAbility ability)
            => ability is MagicAbility || ability is MightAbility;

        internal static void Identify(Verb_UseAbility verb)
        {
            if (verb != null && string.IsNullOrEmpty(verb.loadID))
                verb.loadID = "RWoM_" + Guid.NewGuid().ToString("N");
        }

        internal static void Expose(CompAbilityUser comp)
        {
            var state=States.GetOrCreateValue(comp);
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                state.verbs=new List<SavedVerb>();
                foreach(var ability in comp.AbilityData.Powers.Where(Applies))
                {
                    var verb=VerbField.GetValue(ability) as Verb_UseAbility;
                    if(verb==null) continue;
                    Identify(verb);
                    state.verbs.Add(new SavedVerb { def=ability.Def, verb=verb });
                }
            }
            // Thing comps share their parent's XML node; each domain needs its
            // own key or both comps load/register the same verb objects twice.
            Scribe_Collections.Look(ref state.verbs,comp is CompAbilityUserMagic ? "rwomMagicCastVerbs" : "rwomMightCastVerbs",LookMode.Deep);
            if(Scribe.mode == LoadSaveMode.LoadingVars && state.verbs!=null)
                foreach(var saved in state.verbs)
                    if(saved?.verb!=null && saved.def!=null)
                    {
                        // Job/stance post-load validation precedes pawn-comp
                        // post-load initialization and needs the caster already.
                        saved.verb.caster=comp.Pawn;
                        saved.verb.verbProps=saved.def.MainVerb;
                    }
            if(Scribe.mode != LoadSaveMode.PostLoadInit || state.verbs==null) return;
            BindOwned(comp);
        }

        internal static void BindOwned(CompAbilityUser comp)
        {
            if (comp == null || !States.TryGetValue(comp,out var state) || state.verbs==null) return;
            foreach(var saved in state.verbs)
            {
                if(saved?.verb==null || saved.def==null) continue;
                var owners=comp.AbilityData.Powers.Where(a=>Applies(a) && a.Def==saved.def).ToList();
                if(owners.Count!=1) continue; // Never grant a removed or ambiguous ability.
                var owner=owners[0];
                saved.verb.Ability=owner;
                saved.verb.caster=comp.Pawn;
                saved.verb.verbProps=owner.Def.MainVerb;
                VerbField.SetValue(owner,saved.verb);
            }
        }
    }

    [HarmonyPatch(typeof(PawnAbility), "InitVerb")]
    internal static class AbilityVerbIdentityPatch
    {
        static void Postfix(PawnAbility __instance, Verb_UseAbility ___verb)
        {
            if (AbilityVerbPersistence.Applies(__instance)) AbilityVerbPersistence.Identify(___verb);
        }
    }

    [HarmonyPatch(typeof(CompAbilityUserMagic), nameof(CompAbilityUserMagic.PostExposeData))]
    internal static class MagicVerbSavePatch
    {
        static void Postfix(CompAbilityUserMagic __instance) => AbilityVerbPersistence.Expose(__instance);
    }
    [HarmonyPatch(typeof(CompAbilityUserMight), nameof(CompAbilityUserMight.PostExposeData))]
    internal static class MightVerbSavePatch
    {
        static void Postfix(CompAbilityUserMight __instance) => AbilityVerbPersistence.Expose(__instance);
    }

    [HarmonyPatch(typeof(Verse.AI.JobDriver), "SetupToils")]
    internal static class LoadedAbilityToilsPatch
    {
        static bool Prefix(Verse.AI.JobDriver __instance)
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit && AbilityVerbPersistence.DeferSelf(__instance)) return false;
            if (Scribe.mode != LoadSaveMode.PostLoadInit ||
                !(__instance is TMJobDriver_CastAbilityVerb driver) ||
                !(driver.job?.verbToUse is Verb_UseAbility)) return true;
            // JobDriver is post-loaded before the pawn's comps rebuild powers.
            // Reconnect the exact saved verb there, then rebuild this job's toils.
            driver.WaitingForLoadedToils = true;
            // LegacyPawnRecoveryPatch finishes this after rebuilding class powers.
            return false;
        }
    }

    [HarmonyPatch(typeof(Verse.AI.JobDriver), "CurToil", MethodType.Getter)]
    internal static class LoadingAbilityCurrentToilPatch
    {
        static bool Prefix(Verse.AI.JobDriver __instance, ref Verse.AI.Toil __result)
        {
            if (!AbilityVerbPersistence.WaitingSelf(__instance) &&
                (!(__instance is TMJobDriver_CastAbilityVerb driver) || !driver.WaitingForLoadedToils)) return true;
            // Spawn-time facing queries can precede the deferred reconstruction.
            // There is no executing toil during that load-only interval.
            __result = null;
            return false;
        }
    }
}
#endif
