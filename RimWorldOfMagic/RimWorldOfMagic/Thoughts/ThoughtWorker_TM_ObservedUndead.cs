using Verse;
using RimWorld;
using System.Collections.Generic;
using HarmonyLib;
using System.Linq;

namespace TorannMagic.Thoughts
{
    public class ThoughtWorker_TM_ObservedUndead : ThoughtWorker
    {
        private const float radius = 12f;

        private readonly HashSet<TraitDef> unaffectedByUndeadTraits = new HashSet<TraitDef>()
        {
            TorannMagicDefOf.TM_OKWithDeath,
            TorannMagicDefOf.DeathKnight,
            TorannMagicDefOf.Undead,
            TorannMagicDefOf.Necromancer,
            TorannMagicDefOf.Lich,
            TraitDefOf.Psychopath,
            TraitDefOf.Bloodlust,
            TorannMagicDefOf.Masochist
        };

        private static int cachedMapId = -1;
        private static int cachedMapRefHash;
        private static int cachedTick = -1;
        private static readonly List<IntVec3> cachedUndeadPositions = new List<IntVec3>();

        private static List<IntVec3> GetUndeadPositions(Map map)
        {
            int now = Find.TickManager?.TicksGame ?? -1;
            int mapHash = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(map);
            if (now >= 0 && cachedMapId == map.uniqueID && cachedMapRefHash == mapHash && cachedTick == now)
            {
                return cachedUndeadPositions;
            }
            cachedMapId = map.uniqueID;
            cachedMapRefHash = mapHash;
            cachedTick = now;
            cachedUndeadPositions.Clear();
            IReadOnlyList<Pawn> mapPawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < mapPawns.Count; i++)
            {
                Pawn other = mapPawns[i];
                if (other != null && other.Spawned && other.RaceProps.Humanlike && other.story?.traits != null && other.story.traits.HasTrait(TorannMagicDefOf.Undead))
                {
                    cachedUndeadPositions.Add(other.Position);
                }
            }
            return cachedUndeadPositions;
        }

        protected override ThoughtState CurrentStateInternal(Pawn pawn)
        {
            if (!pawn.Spawned || !pawn.RaceProps.Humanlike || pawn.Map == null)
            {
                return false;
            }
            List<IntVec3> undeadPositions = GetUndeadPositions(pawn.Map);
            if (undeadPositions.Count == 0)
            {
                return false;
            }
            bool anyNear = false;
            IntVec3 pos = pawn.Position;
            for (int i = 0; i < undeadPositions.Count; i++)
            {
                if (pos.InHorDistOf(undeadPositions[i], radius))
                {
                    anyNear = true;
                    break;
                }
            }
            if (!anyNear)
            {
                return false;
            }
            if (TM_Calc.IsUndead(pawn) || pawn.health?.hediffSet?.HasHediff(TorannMagicDefOf.TM_LichHD) == true)
            {
                return false;
            }
            List<Trait> allTraits = pawn.story?.traits?.allTraits;
            if (allTraits != null)
            {
                for (int i = 0; i < allTraits.Count; i++)
                {
                    if (unaffectedByUndeadTraits.Contains(allTraits[i].def))
                    {
                        return false;
                    }
                }
            }
            if (ClassProgression.ClassIdentity.TryGetState(pawn, out var state) && state != null
                && (state.Find("rwom.necromancer") != null || state.Find("rwom.deathknight") != null || state.Find("rwom.corpsechild") != null))
            {
                return false;
            }
            if (ModsConfig.IdeologyActive && pawn.Ideo != null)
            {
                List<Precept> precepts = pawn.Ideo.PreceptsListForReading;
                for (int i = 0; i < precepts.Count; i++)
                {
                    if (precepts[i].def.defName == "Corpses_DontCare")
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
