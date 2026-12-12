using Verse;

namespace TorannMagic.ClassProgression
{
    // Opt-in identity predicate only. No legacy race/trait or host grants this form.
    internal static class SpiritRebirthFormPolicy
    {
        internal static bool IsEthereal(Pawn pawn)
            // Other mods can read physical stats from their ThingComp.Initialize,
            // before Pawn.PostMake has installed the health tracker.
            => SpiritRebirthState.TryGet(pawn, out var state)
                && state.Form == SpiritRebirthForm.Ethereal && state.Host == null && state.Stone == null
                && pawn.health != null && !pawn.Dead && HasFreeCustody(pawn);

        internal static bool IsSpawnedEthereal(Pawn pawn)
            => IsEthereal(pawn) && pawn.Spawned;

        private static bool HasFreeCustody(Pawn pawn)
        {
            if (!pawn.Spawned) return pawn.holdingOwner == null;
            return HasMapCustody(pawn);
        }

        internal static bool HasMapCustody(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned) return false;
            var map = pawn.Map;
            if (map?.spawnedThings == null || !ReferenceEquals(pawn.holdingOwner, map.spawnedThings)
                || !ReferenceEquals(map.spawnedThings.Owner, map))
                return false;
            if (map.spawnedThings.Count > 64 && map.thingGrid != null && pawn.Position.InBounds(map))
                return map.thingGrid.ThingsListAtFast(pawn.Position).Contains(pawn);
            return map.spawnedThings.Contains(pawn);
        }
    }
}
