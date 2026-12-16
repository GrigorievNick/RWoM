using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public static class SpiritPsyfocusRecovery
    {
        private const float FocusCost = .30f;
        private const float SpiritFraction = .25f;
        private const int CooldownTicks = GenDate.TicksPerHour * 6;

        private static Pawn Owner(Pawn body)
        {
            if (!ModsConfig.RoyaltyActive || body?.Spawned != true || body.Faction != Faction.OfPlayer || body.Dead)
                return null;
            if (SpiritRebirthFormPolicy.IsSpawnedEthereal(body)) return body;
            return SpiritRebirthState.TryGetPossessingSpirit(body, out var soul) && soul.Faction == Faction.OfPlayer ? soul : null;
        }

        private static string Unavailable(Pawn soul, SpiritRebirthState state, Need_Spirit energy)
        {
            if (state == null || state.DepletionPending || energy == null || energy.CurLevel <= 0f)
                return "TM_SpiritPsyfocusRecoveryDepleted".Translate();
            var remaining = state.PsyfocusRecoveryReadyAt - Find.TickManager.TicksGame;
            if (remaining > 0) return "TM_SpiritPsyfocusRecoveryCooldown".Translate(remaining.ToStringTicksToPeriod());
            if (energy.CurLevel >= energy.MaxLevel) return "TM_SpiritPsyfocusRecoveryFull".Translate();
            if (soul.psychicEntropy?.CurrentPsyfocus < FocusCost || soul.psychicEntropy == null)
                return "TM_SpiritPsyfocusRecoveryLowFocus".Translate();
            return null;
        }

        public static bool TryUse(Pawn body)
        {
            var soul = Owner(body);
            if (soul == null || !soul.HasPsylink || !SpiritRebirthState.TryGet(soul, out var state)) return false;
            var energy = SpiritRebirthEnergy.Need(soul);
            if (Unavailable(soul, state, energy) != null) return false;

            state.PsyfocusRecoveryReadyAt = Find.TickManager.TicksGame + CooldownTicks;
            soul.psychicEntropy.OffsetPsyfocusDirectly(-FocusCost);
            SpiritRebirthEnergy.Change(soul, energy, energy.MaxLevel * SpiritFraction);
            return true;
        }

        internal static IEnumerable<Gizmo> Commands(IEnumerable<Gizmo> existing, Pawn body)
        {
            foreach (var gizmo in existing) yield return gizmo;
            if (!Compatibility.PerspectiveShiftCompat.IsSingleSelectedOrActiveAvatar(body)) yield break;
            var soul = Owner(body);
            if (soul == null || !soul.HasPsylink || !SpiritRebirthState.TryGet(soul, out var state)) yield break;

            var command = new Command_Action
            {
                defaultLabel = "TM_SpiritPsyfocusRecovery".Translate(),
                defaultDesc = "TM_SpiritPsyfocusRecoveryDesc".Translate(),
                icon = DefDatabase<AbilityDef>.GetNamedSilentFail("SolarPinhole")?.uiIcon ?? BaseContent.BadTex,
                Order = 48,
                action = () => TryUse(body)
            };
            string reason = Unavailable(soul, state, SpiritRebirthEnergy.Need(soul));
            if (reason != null) command.Disable(reason);
            yield return command;
        }
    }
}
