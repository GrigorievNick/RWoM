using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public static class FleshRepository
    {
        // Pawn identity, rather than load IDs, keeps separate games isolated without retaining pawns.
        private static readonly ConditionalWeakTable<Pawn, FleshProgress> states = new ConditionalWeakTable<Pawn, FleshProgress>();
        private static readonly List<System.WeakReference<Pawn>> trackedConstructs = new List<System.WeakReference<Pawn>>();

        private static void TrackConstruct(Pawn pawn)
        {
            for (int i = trackedConstructs.Count - 1; i >= 0; i--)
            {
                if (!trackedConstructs[i].TryGetTarget(out Pawn existing) || existing == null)
                {
                    trackedConstructs.RemoveAt(i);
                }
                else if (ReferenceEquals(existing, pawn))
                {
                    return;
                }
            }
            trackedConstructs.Add(new System.WeakReference<Pawn>(pawn));
        }

        internal static List<Pawn> AliveOwnedConstructs(Pawn owner, bool includeOffWorldForCommands = false)
        {
            var result = new List<Pawn>();
            if (owner == null) return result;
            var seen = new HashSet<Pawn>();
            List<Pawn> worldAliveFallback = null;

            bool IsLiveInWorld(Pawn p)
            {
                if (includeOffWorldForCommands && Current.Game == null)
                    return true;
                if (p.Spawned && p.Map != null && Current.Game?.Maps != null && Current.Game.Maps.Contains(p.Map))
                    return true;
                if (Current.Game?.World?.worldPawns != null && Current.Game?.Maps != null)
                {
                    worldAliveFallback ??= PawnsFinder.AllMapsWorldAndTemporary_Alive;
                    if (worldAliveFallback != null && worldAliveFallback.Contains(p))
                        return true;
                }
                return includeOffWorldForCommands;
            }

            void Consider(Pawn p)
            {
                if (p == null || p.Dead || p.Destroyed || !seen.Add(p)) return;
                if (!IsRaisedUndead(p) || !ReferenceEquals(Owner(p), owner)) return;
                if (TryGet(p) == null) Ensure(p);
                if (TryGet(p) == null) return;
                if (IsLiveInWorld(p)) result.Add(p);
            }

            for (int i = trackedConstructs.Count - 1; i >= 0; i--)
            {
                if (!trackedConstructs[i].TryGetTarget(out Pawn p) || p == null)
                {
                    trackedConstructs.RemoveAt(i);
                    continue;
                }
                Consider(p);
            }

            var supported = owner.GetCompAbilityUserMagic()?.supportedUndead;
            if (supported != null)
            {
                for (int i = 0; i < supported.Count; i++)
                    Consider(supported[i] as Pawn);
            }

            if (includeOffWorldForCommands && Current.Game?.World?.worldPawns != null && Current.Game?.Maps != null)
            {
                worldAliveFallback ??= PawnsFinder.AllMapsWorldAndTemporary_Alive;
                if (worldAliveFallback != null)
                {
                    for (int i = 0; i < worldAliveFallback.Count; i++)
                        Consider(worldAliveFallback[i]);
                }
            }
            return result;
        }

        internal static bool HasAnyAliveOwnedConstruct(Pawn owner) => AliveOwnedConstructs(owner, false).Count > 0;

        private static bool IsUndeadDef(HediffDef def)
            => def != null && ((TorannMagicDefOf.TM_UndeadHD != null && (def == TorannMagicDefOf.TM_UndeadHD || def == TorannMagicDefOf.TM_UndeadAnimalHD))
                || def.defName == "TM_UndeadHD" || def.defName == "TM_UndeadAnimalHD");

        public static bool IsRaisedUndead(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
                if (IsUndeadDef(hediffs[i]?.def)) return true;
            return false;
        }

        public static FleshProgress TryGet(Pawn pawn) => pawn != null && states.TryGetValue(pawn, out FleshProgress state) ? state : null;

        public static FleshProgress Ensure(Pawn pawn)
        {
            var existing = TryGet(pawn);
            if (existing != null || !IsRaisedUndead(pawn)) return existing;
            var state = new FleshProgress { LastTick = Current.Game == null ? 0 : Find.TickManager?.TicksGame ?? 0 };
            states.Add(pawn, state);
            TrackConstruct(pawn);
            return state;
        }

        public static Pawn Owner(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var hediff = hediffs[i];
                if (IsUndeadDef(hediff?.def))
                    return hediff.TryGetComp<HediffComp_Undead>()?.linkedPawn;
            }
            return null;
        }

        public static void Expose(Pawn pawn)
        {
            if (pawn == null) return;
            FleshProgress state = TryGet(pawn);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                // Loading the same object again must not retain a previous save's cached state.
                states.Remove(pawn);
                state = null;
            }
            Scribe_Deep.Look(ref state, "TM_FleshDevelopment");
            if (Scribe.mode == LoadSaveMode.LoadingVars && state != null)
            {
                states.Add(pawn, state);
                TrackConstruct(pawn);
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit && state == null) Ensure(pawn);
        }
    }
}
