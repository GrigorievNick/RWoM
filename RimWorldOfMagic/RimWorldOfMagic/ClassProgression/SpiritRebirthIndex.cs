using System.Collections.Generic;
using Verse;

namespace TorannMagic.ClassProgression
{
    /// <summary>
    /// Zero-save-schema superset index of pawns carrying SpiritRebirth state in the active Game.
    /// Exists solely to let per-pawn Tick/TickInterval patches and CompTick skip non-spirit pawns
    /// (including all world pawns, animals, and golems) in O(1) without touching AllComps or
    /// ConditionalWeakTable. Callers still verify authoritative CompClassProgression.SpiritRebirth.
    /// </summary>
    internal static class SpiritRebirthIndex
    {
        private static Game trackedGame;
        private static readonly HashSet<int> markedIds = new HashSet<int>();

        private static void SyncGame()
        {
            Game current = Current.Game;
            if (!ReferenceEquals(current, trackedGame))
            {
                trackedGame = current;
                markedIds.Clear();
            }
        }

        internal static void Register(Pawn pawn)
        {
            if (pawn == null) return;
            SyncGame();
            markedIds.Add(pawn.thingIDNumber);
        }

        internal static bool HasAny()
        {
            SyncGame();
            return markedIds.Count > 0;
        }

        internal static bool IsMaybeMarked(Pawn pawn)
        {
            if (pawn == null) return false;
            SyncGame();
            return markedIds.Count > 0 && markedIds.Contains(pawn.thingIDNumber);
        }

        /// <summary>
        /// Additive safety sweep on Game.FinalizeInit for old saves and externally injected pawns.
        /// Never clears entries already registered by PostLoadInit (such as souls nested inside
        /// Soul Stones or HediffComp_SpiritPossession containers).
        /// </summary>
        internal static void EnsureTopLevelPawns(Game game)
        {
            if (game == null) return;
            if (!ReferenceEquals(game, trackedGame))
            {
                trackedGame = game;
                markedIds.Clear();
            }
            var worldPawns = game.World?.worldPawns?.AllPawnsAliveOrDead;
            if (worldPawns != null)
            {
                for (int i = 0; i < worldPawns.Count; i++)
                {
                    Pawn p = worldPawns[i];
                    if (ClassIdentity.StoredComponent(p)?.SpiritRebirth != null)
                        markedIds.Add(p.thingIDNumber);
                }
            }
            var maps = game.Maps;
            if (maps == null) return;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.AllPawns;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (ClassIdentity.StoredComponent(p)?.SpiritRebirth != null)
                        markedIds.Add(p.thingIDNumber);
                }
            }
        }
    }
}
