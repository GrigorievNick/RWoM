using Verse;
using Verse.Sound;

namespace TorannMagic.Utils
{
    public static class TM_SustainerUtility
    {
        /// <summary>
        /// Spawns a map sustainer using PerTickRare maintenance so RimWorld 1.7's batched
        /// Projectile.TickInterval(delta > 1) never prematurely expires active beam sustainers.
        /// Callers still explicitly end the sustainer on TicksLeft <= 0 and Destroy/DeSpawn.
        /// </summary>
        public static Sustainer TrySpawnBeamSustainer(string soundDefName, TargetInfo target)
        {
            if (!target.IsValid || target.Map == null)
                return null;
            SoundDef def = SoundDef.Named(soundDefName);
            return def?.TrySpawnSustainer(SoundInfo.InMap(target, MaintenanceType.PerTickRare));
        }

        public static void MaintainOrEnd(ref Sustainer sustainer, float volumeFactor, bool shouldEnd)
        {
            if (sustainer == null)
                return;

            if (sustainer.Ended)
            {
                sustainer = null;
                return;
            }

            if (shouldEnd)
            {
                sustainer.End();
                sustainer = null;
                return;
            }

            sustainer.info.volumeFactor = volumeFactor;
            sustainer.Maintain();
        }

        public static void EndSafely(ref Sustainer sustainer)
        {
            if (sustainer == null)
                return;

            if (!sustainer.Ended)
                sustainer.End();
            sustainer = null;
        }
    }
}
