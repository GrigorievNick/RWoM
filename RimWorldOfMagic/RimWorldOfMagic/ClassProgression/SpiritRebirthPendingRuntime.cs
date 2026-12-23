using HarmonyLib;
using Verse;

namespace TorannMagic.ClassProgression
{
    // A living incomplete ritual result has an accounting owner, not an active
    // body. Consume its native tick without running human jobs/genes/equipment.
    // The existing comp/need receipts deduplicate every legitimate native caller.
    [HarmonyPatch(typeof(Pawn), "Tick")]
    internal static class SpiritRebirthPendingTickPatch
    {
        internal static bool HasPendingAccounting(Pawn pawn)
            => ClassProgressionFeature.Enabled
                && SpiritRebirthIndex.IsMaybeMarked(pawn)
                && ClassIdentity.StoredComponent(pawn)?.SpiritRebirth != null
                && (SpiritRebirthRitualTransaction.IsPendingAccountingOwner(pawn)
                    || MapComponent_SpiritCollapse.IsPendingAccountingOwner(pawn));

        static bool Prefix(Pawn __instance)
        {
            if (!HasPendingAccounting(__instance)) return true;
            __instance.GetCompAbilityUserMagic()?.CompTick();
            __instance.GetCompAbilityUserMight()?.CompTick();
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), "TickInterval")]
    internal static class SpiritRebirthPendingIntervalPatch
    {
        static bool Prefix(Pawn __instance)
            => !SpiritRebirthPendingTickPatch.HasPendingAccounting(__instance);
    }
}
