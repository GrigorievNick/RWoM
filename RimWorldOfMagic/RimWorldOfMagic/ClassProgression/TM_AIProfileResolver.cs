using AbilityUserAI;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public static class TM_AIProfileResolver
    {
        public static bool HasProgressionDisciplineForProfile(AbilityUserAIProfileDef profileDef, Pawn pawn)
        {
            if (profileDef?.matchingTraits == null || profileDef.matchingTraits.Count == 0 || pawn == null)
            {
                return false;
            }
            for (int i = 0; i < profileDef.matchingTraits.Count; i++)
            {
                TraitDef trait = profileDef.matchingTraits[i];
                if (trait == null) continue;
                if (ClassIdentity.MatchesRequiredScrollTrait(pawn, trait)
                    || CustomClassProgression.IsActiveBetaCustomClass(pawn, trait))
                {
                    return true;
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(AbilityProfileWorker), nameof(AbilityProfileWorker.ValidProfileFor))]
    public static class AbilityProfileWorker_ValidProfileFor_ProgressionPatch
    {
        public static void Postfix(AbilityUserAIProfileDef profileDef, Pawn pawn, ref bool __result)
        {
            if (!__result)
            {
                __result = TM_AIProfileResolver.HasProgressionDisciplineForProfile(profileDef, pawn);
            }
        }
    }
}
