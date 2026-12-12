using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic
{
    // While a saved spirit pawn possesses a body (the classic TM_SpiritPossessionHD
    // container), the body is steered by that soul: ordinary skill reads resolve to
    // the possessor's records, so work speeds, social checks and XP earned by the
    // body belong to the spirit. Pure read-time projection: the host tracker is
    // never rewritten, the projection ends with the possession hediff, and an
    // already-possessed legacy save gains this behavior on load without migration.
    // Lives outside ClassProgression so classic startup installs it like the other
    // always-on possession hooks.
    internal static class SpiritSkillProjection
    {
        private sealed class PossessionLookupEntry
        {
            public int SeenCount = -1;
            public Hediff First;
            public Hediff Last;
            public HediffComp_SpiritPossession Comp;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, PossessionLookupEntry> HostLookupCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, PossessionLookupEntry>();

        internal static void InvalidateHost(Pawn body)
        {
            if (body != null) HostLookupCache.Remove(body);
        }

        internal static HediffComp_SpiritPossession CachedComp(Pawn body)
        {
            var hediffs = body?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return null;
            int count = hediffs.Count;
            Hediff first = hediffs[0];
            Hediff last = hediffs[count - 1];

            var entry = HostLookupCache.GetOrCreateValue(body);
            if (entry.SeenCount == count && ReferenceEquals(entry.First, first) && ReferenceEquals(entry.Last, last)
                && (entry.Comp == null || entry.Comp.Pawn == body))
            {
                return entry.Comp;
            }

            var posDef = TorannMagicDefOf.TM_SpiritPossessionHD;
            HediffComp_SpiritPossession comp = null;
            for (int i = 0; i < count; i++)
            {
                var h = hediffs[i];
                if (h != null && ((posDef != null && h.def == posDef) || h.def?.defName == "TM_SpiritPossessionHD"))
                {
                    comp = h.TryGetComp<HediffComp_SpiritPossession>();
                    break;
                }
            }
            entry.SeenCount = count;
            entry.First = first;
            entry.Last = last;
            entry.Comp = comp;
            return comp;
        }

        internal static Pawn Source(Pawn body)
        {
            var comp = CachedComp(body);
            var spirit = comp?.SpiritPawn;
            if (spirit == null || spirit == body || spirit.Dead || spirit.skills == null) return null;
            return spirit;
        }
    }

    [HarmonyPatch(typeof(Pawn_SkillTracker), nameof(Pawn_SkillTracker.GetSkill))]
    internal static class SpiritSkillProjectionPatch
    {
        private static void Postfix(Pawn ___pawn, SkillDef skillDef, ref SkillRecord __result)
        {
            if (__result == null || skillDef == null) return;
            var spirit = SpiritSkillProjection.Source(___pawn);
            if (spirit == null) return;
            var skills = spirit.skills.skills;
            for (int i = 0; i < skills.Count; i++)
            {
                if (skills[i]?.def == skillDef)
                {
                    __result = skills[i];
                    return;
                }
            }
        }
    }

    // A spirit in ghost form carries work restrictions (its possessor hediff
    // disables most work), so its skill records cache TotallyDisabled=true and
    // would read as "0 (недоступен)" — blocking XP and recipe gates — even while
    // the soul drives a capable body. While the soul is physically inside a
    // possession container, those ghost-form restrictions do not govern the
    // borrowed body; outside the container (free spirit) they return untouched.
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.TotallyDisabled), MethodType.Getter)]
    internal static class SpiritSkillDisabledPatch
    {
        private static void Postfix(SkillRecord __instance, ref bool __result)
        {
            if (!__result) return;
            if (__instance.Pawn?.ParentHolder is HediffComp_SpiritPossession) __result = false;
        }
    }
}
