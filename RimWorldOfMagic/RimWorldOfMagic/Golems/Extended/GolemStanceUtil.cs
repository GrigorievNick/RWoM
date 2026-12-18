using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // Shared checks for golems that follow their golemancer's stance.
    public static class GolemStanceUtil
    {
        // Support golems (GolemRoleExtension.support on the race or kind def) never join fight stances.
        public static bool IsSupport(Pawn p)
        {
            if (p == null) return false;
            GolemRoleExtension ext = p.def?.GetModExtension<GolemRoleExtension>() ?? p.kindDef?.GetModExtension<GolemRoleExtension>();
            return ext != null && ext.support;
        }

        public static Pawn Master(Pawn golem) => golem?.TryGetComp<CompGolem>()?.pawnMaster;

        public static float ThreatRange(Pawn golem) => golem?.TryGetComp<CompGolem>()?.threatRange ?? 40f;

        public static bool OnSameMap(Pawn golem, Pawn other) =>
            other != null && !other.Dead && other.Spawned && other.Map == golem.Map;

        public static bool IsLiveEnemy(Thing t, Pawn golem)
        {
            if (t == null || t.Destroyed || !t.Spawned || t.Map != golem.Map) return false;
            if (!t.HostileTo(golem)) return false;
            if (t is Pawn p) return !p.Dead && !p.Downed && !p.IsPsychologicallyInvisible();
            return true;
        }
    }
}
