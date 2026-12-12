using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.TMDefs
{
    public class DefModExtension_SpiritTraitPolicy : DefModExtension
    {
        public bool transfersOnPossession;
        public bool bodyBound;
        public bool neverTransfer;
    }
}

namespace TorannMagic
{
    public enum SpiritTraitCategory
    {
        Excluded,
        BodyBound,
        Mental
    }

    internal static class SpiritTraitProjection
    {
        private sealed class ProjectedTraitMeta
        {
            public Pawn Spirit;
            public Pawn Host;
            public HediffComp_SpiritPossession Comp;
        }

        private sealed class CompSyncState
        {
            public Pawn LastSpirit;
            public int LastSignature;
            public bool Initialized;
        }

        private static readonly ConditionalWeakTable<Trait, ProjectedTraitMeta> ProjectedTraits =
            new ConditionalWeakTable<Trait, ProjectedTraitMeta>();

        private static readonly ConditionalWeakTable<HediffComp_SpiritPossession, CompSyncState> SyncStates =
            new ConditionalWeakTable<HediffComp_SpiritPossession, CompSyncState>();

        private static readonly MethodInfo RecacheTraitsMethod =
            AccessTools.Method(typeof(TraitSet), "RecacheTraits");

        private static readonly HashSet<string> ExcludedSystemTraits = new HashSet<string>(StringComparer.Ordinal)
        {
            "Undead",
            "TM_Gifted",
            "PhysicalProdigy",
            "TM_Possessor",
            "TM_Possessed",
            "TM_WeatherMage",
            "TM_ManaAllergy",
            "TM_ArcaneConduitTD",
            "TM_ManaWellTD",
            "TM_BoundlessTD",
            "TM_EnlightenedTD",
            "TM_CursedTD",
            "TM_VocationMage",
            "TM_VocationWarrior",
            "TM_VocationWarriorMage"
        };

        private static readonly HashSet<string> KnownBodyTraits = new HashSet<string>(StringComparer.Ordinal)
        {
            "Beauty",
            "Tough",
            "Delicate",
            "Wimp",
            "Immunity",
            "SpeedOffset",
            "Nimble",
            "AnnoyingVoice",
            "CreepyBreathing",
            "BodyMastery",
            "TM_FaeBloodTD",
            "TM_GiantsBloodTD"
        };

        private static readonly HashSet<string> KnownMentalTraits = new HashSet<string>(StringComparer.Ordinal)
        {
            "NaturalMood",
            "Nerves",
            "Neurotic",
            "Industriousness",
            "PsychicSensitivity",
            "ShootingAccuracy",
            "DrugDesire",
            "Kind",
            "Abrasive",
            "TooSmart",
            "FastLearner",
            "SlowLearner",
            "Brawler",
            "Masochist",
            "NightOwl",
            "Greedy",
            "Jealous",
            "Ascetic",
            "Nudist",
            "Bloodlust",
            "Psychopath",
            "Cannibal",
            "Gay",
            "Bisexual",
            "Asexual",
            "Pyromaniac",
            "Undergrounder",
            "Transhumanist",
            "BodyPurist",
            "DislikesMen",
            "DislikesWomen",
            "GreatMemory",
            "PerfectMemory",
            "TorturedArtist",
            "Gourmand",
            "QuickSleeper",
            "Recluse",
            "Joyous",
            "Occultist",
            "Disturbing",
            "VoidFascination",
            "TM_OKWithDeath"
        };

        private static readonly HashSet<string> PhysicalOnlyStatNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "PawnBeauty",
            "MoveSpeed",
            "ImmunityGainSpeed",
            "IncomingDamageFactor",
            "PainShockThreshold",
            "CarryingCapacity",
            "ArmorRating_Sharp",
            "ArmorRating_Blunt",
            "ArmorRating_Heat",
            "ComfyTemperatureMin",
            "ComfyTemperatureMax",
            "ToxicResistance",
            "ToxicEnvironmentResistance",
            "InjuryHealingFactor",
            "LifespanFactor",
            "RestFallRateFactor",
            "MaxHitPoints",
            "MeleeDodgeChance",
            "Flammability",
            "VacuumResistance",
            "MeatAmount",
            "LeatherAmount"
        };

        internal static SpiritTraitCategory Classify(Trait trait)
        {
            if (trait?.def == null) return SpiritTraitCategory.Excluded;
            if (trait.sourceGene != null) return SpiritTraitCategory.Excluded;
            if (ClassProgression.EditorClassChange.IsClass(trait)) return SpiritTraitCategory.Excluded;
            return ClassifyDef(trait.def, trait.Degree);
        }

        internal static SpiritTraitCategory ClassifyDef(TraitDef def, int degree = 0)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return SpiritTraitCategory.Excluded;
            var policy = def.GetModExtension<TMDefs.DefModExtension_SpiritTraitPolicy>();
            if (policy != null)
            {
                if (policy.neverTransfer) return SpiritTraitCategory.Excluded;
                if (policy.bodyBound) return SpiritTraitCategory.BodyBound;
                if (policy.transfersOnPossession) return SpiritTraitCategory.Mental;
            }

            string dn = def.defName;
            if (ExcludedSystemTraits.Contains(dn) || dn.StartsWith("TM_Vocation", StringComparison.Ordinal))
                return SpiritTraitCategory.Excluded;

            if (TM_Data.AllClassTraits != null && TM_Data.AllClassTraits.Contains(def))
                return SpiritTraitCategory.Excluded;

            if (TM_ClassGroups.MagicEntriesField.Any(e => e.trait == dn)
                || TM_ClassGroups.MightEntriesField.Any(e => e.trait == dn)
                || TM_ClassUtility.CustomClasses?.Any(c => c?.classTrait == def) == true)
                return SpiritTraitCategory.Excluded;

            if (KnownBodyTraits.Contains(dn)) return SpiritTraitCategory.BodyBound;
            if (KnownMentalTraits.Contains(dn)) return SpiritTraitCategory.Mental;

            // Fallback heuristic for unknown third-party traits:
            if (def.disabledWorkTags != WorkTags.None
                || (def.disabledWorkTypes != null && def.disabledWorkTypes.Count > 0)
                || (def.forcedPassions != null && def.forcedPassions.Count > 0)
                || (def.conflictingPassions != null && def.conflictingPassions.Count > 0))
            {
                return SpiritTraitCategory.Mental;
            }

            TraitDegreeData degData = null;
            if (def.degreeDatas != null)
            {
                for (int i = 0; i < def.degreeDatas.Count; i++)
                {
                    if (def.degreeDatas[i] != null && def.degreeDatas[i].degree == degree)
                    {
                        degData = def.degreeDatas[i];
                        break;
                    }
                }
                if (degData == null && def.degreeDatas.Count > 0)
                    degData = def.degreeDatas[0];
            }

            if (degData != null)
            {
                if ((degData.disallowedThoughts != null && degData.disallowedThoughts.Count > 0)
                    || (degData.theOnlyAllowedMentalBreaks != null && degData.theOnlyAllowedMentalBreaks.Count > 0)
                    || degData.randomMentalState != null
                    || (degData.skillGains != null && degData.skillGains.Count > 0)
                    || (degData.aptitudes != null && degData.aptitudes.Count > 0))
                {
                    return SpiritTraitCategory.Mental;
                }

                bool hasAnyStat = false;
                bool allPhysical = true;
                if (degData.statOffsets != null)
                {
                    for (int i = 0; i < degData.statOffsets.Count; i++)
                    {
                        var st = degData.statOffsets[i]?.stat;
                        if (st == null) continue;
                        hasAnyStat = true;
                        if (!PhysicalOnlyStatNames.Contains(st.defName)) { allPhysical = false; break; }
                    }
                }
                if (allPhysical && degData.statFactors != null)
                {
                    for (int i = 0; i < degData.statFactors.Count; i++)
                    {
                        var st = degData.statFactors[i]?.stat;
                        if (st == null) continue;
                        hasAnyStat = true;
                        if (!PhysicalOnlyStatNames.Contains(st.defName)) { allPhysical = false; break; }
                    }
                }
                if (hasAnyStat && allPhysical)
                    return SpiritTraitCategory.BodyBound;
            }

            return SpiritTraitCategory.Mental;
        }

        internal static bool IsProjectedSpiritTrait(Trait trait)
        {
            if (trait == null) return false;
            if (ProjectedTraits.TryGetValue(trait, out _)) return true;

            // Non-mutating lazy rebind right after loading a save (e.g. while paused on frame 0)
            Pawn host = trait.pawn;
            var comp = host != null ? SpiritSkillProjection.CachedComp(host) : null;
            if (comp != null && comp.HasSavedProjectedTraits)
            {
                RebindLoadedWithoutMutating(comp);
                return ProjectedTraits.TryGetValue(trait, out _);
            }
            return false;
        }

        internal static bool TryGetProjectingSpirit(Trait trait, out Pawn spirit)
        {
            spirit = null;
            if (!IsProjectedSpiritTrait(trait)) return false;
            if (ProjectedTraits.TryGetValue(trait, out var meta))
            {
                spirit = meta.Spirit ?? meta.Comp?.SpiritPawn;
                return spirit != null;
            }
            return false;
        }

        internal static bool IsHostMentalTraitSuppressed(Trait trait)
            => TryGetSuppressingSpirit(trait, trait?.pawn, out _);

        internal static bool TryGetSuppressingSpirit(Trait trait, Pawn host, out Pawn spirit)
        {
            spirit = null;
            if (trait == null) return false;
            Pawn ownerPawn = host ?? trait.pawn;
            if (ownerPawn == null) return false;
            if (IsProjectedSpiritTrait(trait)) return false;

            var comp = SpiritSkillProjection.CachedComp(ownerPawn);
            var activeSpirit = comp?.SpiritPawn;
            if (activeSpirit == null || activeSpirit == ownerPawn || activeSpirit.Dead || activeSpirit.story?.traits == null)
                return false;

            if (Classify(trait) != SpiritTraitCategory.Mental)
                return false;

            spirit = activeSpirit;
            return true;
        }

        private static void RebindLoadedWithoutMutating(HediffComp_SpiritPossession comp)
        {
            var host = comp?.Pawn;
            var all = host?.story?.traits?.allTraits;
            var defs = comp?.ProjectedSpiritTraitDefs;
            var degs = comp?.ProjectedSpiritTraitDegrees;
            if (all == null || defs == null || defs.Count == 0) return;

            Pawn spirit = comp.SpiritPawn;
            for (int k = 0; k < defs.Count; k++)
            {
                TraitDef td = defs[k];
                if (td == null) continue;
                int deg = (degs != null && k < degs.Count) ? degs[k] : 0;

                // Search from end of allTraits because projected traits were appended last
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    Trait candidate = all[i];
                    if (candidate == null || candidate.sourceGene != null || candidate.def != td || candidate.Degree != deg)
                        continue;
                    if (ProjectedTraits.TryGetValue(candidate, out _))
                        break;
                    ProjectedTraits.Add(candidate, new ProjectedTraitMeta { Spirit = spirit, Host = host, Comp = comp });
                    break;
                }
            }
        }

        private static int ComputeDesiredSignature(List<Trait> spiritTraits)
        {
            int hash = 17;
            var seen = new HashSet<TraitDef>();
            for (int i = 0; i < spiritTraits.Count; i++)
            {
                Trait t = spiritTraits[i];
                if (t?.def == null || IsProjectedSpiritTrait(t) || t.Suppressed) continue;
                if (Classify(t) != SpiritTraitCategory.Mental || !seen.Add(t.def)) continue;
                unchecked
                {
                    hash = hash * 31 + t.def.shortHash;
                    hash = hash * 31 + t.Degree;
                }
            }
            return hash;
        }

        internal static void SyncHost(HediffComp_SpiritPossession comp)
        {
            if (comp == null) return;
            Pawn host = comp.Pawn;
            Pawn spirit = comp.SpiritPawn;
            var hostTraits = host?.story?.traits?.allTraits;
            if (hostTraits == null) return;

            if (spirit == null || spirit == host || spirit.Dead || spirit.story?.traits?.allTraits == null)
            {
                ClearHost(comp, host);
                return;
            }

            RebindLoadedWithoutMutating(comp);

            var spiritTraits = spirit.story.traits.allTraits;
            int desiredSig = ComputeDesiredSignature(spiritTraits);
            var syncState = SyncStates.GetOrCreateValue(comp);
            if (syncState.Initialized && ReferenceEquals(syncState.LastSpirit, spirit) && syncState.LastSignature == desiredSig)
            {
                // Verify all expected projected traits are actually present and bound on host
                int boundCount = 0;
                for (int i = 0; i < hostTraits.Count; i++)
                {
                    if (hostTraits[i] != null && ProjectedTraits.TryGetValue(hostTraits[i], out var m) && ReferenceEquals(m.Comp, comp))
                        boundCount++;
                }
                if (boundCount == (comp.ProjectedSpiritTraitDefs?.Count ?? 0))
                    return;
            }

            // Build desired (TraitDef, degree) list from possessing spirit
            var desired = new List<(TraitDef def, int degree)>();
            var seenDefs = new HashSet<TraitDef>();
            for (int i = 0; i < spiritTraits.Count; i++)
            {
                Trait st = spiritTraits[i];
                if (st?.def == null || IsProjectedSpiritTrait(st) || st.Suppressed) continue;
                if (Classify(st) != SpiritTraitCategory.Mental || !seenDefs.Add(st.def)) continue;
                desired.Add((st.def, st.Degree));
            }

            // Remove previous projected traits owned by this possession comp (or orphaned projections)
            bool changed = RemoveProjectedFromList(hostTraits, comp);

            comp.ProjectedSpiritTraitDefs ??= new List<TraitDef>();
            comp.ProjectedSpiritTraitDegrees ??= new List<int>();
            comp.ProjectedSpiritTraitDefs.Clear();
            comp.ProjectedSpiritTraitDegrees.Clear();

            for (int i = 0; i < desired.Count; i++)
            {
                var (def, deg) = desired[i];
                var projected = new Trait(def, deg, forced: false) { pawn = host };
                ProjectedTraits.Add(projected, new ProjectedTraitMeta
                {
                    Spirit = spirit,
                    Host = host,
                    Comp = comp
                });
                hostTraits.Add(projected);
                comp.ProjectedSpiritTraitDefs.Add(def);
                comp.ProjectedSpiritTraitDegrees.Add(deg);
                changed = true;
            }

            bool firstSync = !syncState.Initialized;
            syncState.Initialized = true;
            syncState.LastSpirit = spirit;
            syncState.LastSignature = desiredSig;

            if (changed || firstSync)
                NotifyTraitCachesDirty(host);
        }

        internal static void ClearHost(HediffComp_SpiritPossession comp, Pawn explicitHost = null)
        {
            Pawn host = explicitHost ?? comp?.Pawn;
            var hostTraits = host?.story?.traits?.allTraits;
            if (comp != null)
            {
                RebindLoadedWithoutMutating(comp);
                SyncStates.Remove(comp);
            }

            bool changed = false;
            if (hostTraits != null)
                changed = RemoveProjectedFromList(hostTraits, comp);

            if (comp != null)
            {
                comp.ProjectedSpiritTraitDefs?.Clear();
                comp.ProjectedSpiritTraitDegrees?.Clear();
            }

            if (host != null && (changed || host.story?.traits != null))
                NotifyTraitCachesDirty(host);
        }

        private static bool RemoveProjectedFromList(List<Trait> hostTraits, HediffComp_SpiritPossession comp)
        {
            bool removed = false;
            for (int i = hostTraits.Count - 1; i >= 0; i--)
            {
                Trait t = hostTraits[i];
                if (t == null) continue;
                if (ProjectedTraits.TryGetValue(t, out var meta))
                {
                    if (comp == null || meta.Comp == null || ReferenceEquals(meta.Comp, comp))
                    {
                        ProjectedTraits.Remove(t);
                        hostTraits.RemoveAt(i);
                        removed = true;
                    }
                }
            }
            return removed;
        }

        private static void NotifyTraitCachesDirty(Pawn pawn)
        {
            if (pawn?.story?.traits == null) return;
            try
            {
                RecacheTraitsMethod?.Invoke(pawn.story.traits, null);
                if (pawn.workSettings != null)
                    pawn.Notify_DisabledWorkTypesChanged();
                if (pawn.skills?.skills != null)
                {
                    pawn.skills.Notify_SkillDisablesChanged();
                    pawn.skills.DirtyAptitudes();
                }
                if (!pawn.Dead && pawn.RaceProps?.Humanlike == true)
                    pawn.needs?.mood?.thoughts?.situational?.Notify_SituationalThoughtsDirty();
                if (Current.ProgramState == ProgramState.Playing && pawn.needs != null && pawn.def != null && Find.Maps != null)
                    pawn.needs.AddOrRemoveNeedsAsAppropriate();
                MeditationFocusTypeAvailabilityCache.ClearFor(pawn);
            }
            catch
            {
                // Degraded synthetic test pawns without full ThingDef/WorkType databases stay safe.
            }
        }

        internal static string SpiritSuffix()
        {
            if (LanguageDatabase.activeLanguage != null && "TM_SpiritTraitSuffix".CanTranslate())
                return "TM_SpiritTraitSuffix".Translate().ToString();
            return "Spirit";
        }

        internal static string FormatProjectedTip(string spiritName)
        {
            if (LanguageDatabase.activeLanguage != null && "TM_SpiritTraitProjectedTip".CanTranslate())
                return string.Format("TM_SpiritTraitProjectedTip".Translate().ToString(), spiritName);
            return $"Mental trait of the possessing spirit: {spiritName}";
        }

        internal static string FormatSuppressedTip(string spiritName)
        {
            if (LanguageDatabase.activeLanguage != null && "TM_SpiritTraitSuppressedTip".CanTranslate())
                return string.Format("TM_SpiritTraitSuppressedTip".Translate().ToString(), spiritName);
            return $"Suppressed while possessed by spirit: {spiritName}";
        }
    }

    [HarmonyPatch(typeof(Trait), nameof(Trait.Suppressed), MethodType.Getter)]
    internal static class SpiritTraitSuppressedPatch
    {
        private static void Postfix(Trait __instance, ref bool __result)
        {
            if (__result) return;
            if (SpiritTraitProjection.IsHostMentalTraitSuppressed(__instance))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(Trait), nameof(Trait.LabelCap), MethodType.Getter)]
    internal static class SpiritTraitLabelCapPatch
    {
        private static void Postfix(Trait __instance, ref string __result)
        {
            if (string.IsNullOrEmpty(__result) || !SpiritTraitProjection.IsProjectedSpiritTrait(__instance))
                return;
            string token = " (" + SpiritTraitProjection.SpiritSuffix() + ")";
            if (!__result.EndsWith(token, StringComparison.Ordinal))
                __result += token;
        }
    }

    [HarmonyPatch(typeof(Trait), nameof(Trait.Label), MethodType.Getter)]
    internal static class SpiritTraitLabelPatch
    {
        private static void Postfix(Trait __instance, ref string __result)
        {
            if (string.IsNullOrEmpty(__result) || !SpiritTraitProjection.IsProjectedSpiritTrait(__instance))
                return;
            string token = " (" + SpiritTraitProjection.SpiritSuffix() + ")";
            if (!__result.EndsWith(token, StringComparison.Ordinal))
                __result += token;
        }
    }

    [HarmonyPatch(typeof(Trait), nameof(Trait.TipString))]
    internal static class SpiritTraitTipStringPatch
    {
        private static void Postfix(Trait __instance, Pawn pawn, ref string __result)
        {
            if (__result == null) return;
            if (SpiritTraitProjection.TryGetProjectingSpirit(__instance, out Pawn spirit) && spirit != null)
            {
                string line = SpiritTraitProjection.FormatProjectedTip(spirit.LabelShortCap);
                __result = __result.TrimEnd() + "\n\n" + ColoredText.Colorize(line, new Color(0.65f, 0.88f, 1f));
            }
            else if (SpiritTraitProjection.TryGetSuppressingSpirit(__instance, pawn, out Pawn supSpirit) && supSpirit != null)
            {
                string line = SpiritTraitProjection.FormatSuppressedTip(supSpirit.LabelShortCap);
                __result = __result.TrimEnd() + "\n\n" + ColoredText.Colorize(line, ColorLibrary.RedReadable);
            }
        }
    }
}
