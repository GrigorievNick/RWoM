using System.Linq;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class SpiritHostedAura
    {
        private static bool Managed(TMAbilityDef def) => def != null && def.abilityHediff != null &&
            (def.abilityHediff == TorannMagicDefOf.TM_RayOfHope_AuraHD || def.abilityHediff == TorannMagicDefOf.TM_InnerFire_AuraHD ||
             def.abilityHediff == TorannMagicDefOf.TM_Shadow_AuraHD || def.abilityHediff == TorannMagicDefOf.TM_SoothingBreeze_AuraHD);

        internal static bool HasLocalEquivalent(Pawn host, TMAbilityDef def)
        {
            if (!Managed(def)) return false;
            bool Matches(AbilityUser.PawnAbility power) => power?.Def is TMAbilityDef native && native.abilityHediff == def.abilityHediff;
            return host?.GetCompAbilityUserMagic()?.AbilityData.AllPowers.Any(Matches) == true ||
                host?.GetCompAbilityUserMight()?.AbilityData.AllPowers.Any(Matches) == true;
        }

        internal static bool CanMaintain(Pawn host, Pawn soul, TMAbilityDef def)
        {
            if (!Managed(def) || host?.health?.hediffSet == null || SpiritHostedBolt.Find(host, soul, def) == null) return false;
            // The host's own aura continues to own its effects, even when the base spell IDs differ.
            foreach (var h in host.health.hediffSet.hediffs)
                if (h.def == TorannMagicDefOf.TM_InnerFire_AuraHD || h.def == TorannMagicDefOf.TM_RayOfHope_AuraHD ||
                    h.def == TorannMagicDefOf.TM_Shadow_AuraHD || h.def == TorannMagicDefOf.TM_SoothingBreeze_AuraHD) return false;
            return true;
        }

        internal static bool CanToggle(Pawn host, Pawn soul, TMAbilityDef def)
        {
            if (!CanMaintain(host, soul, def) || soul.health?.hediffSet == null ||
                def.abilityHediff.comps?.Any(c => c.compClass == typeof(HediffComp_Aura)) != true) return false;
            var hediffs = soul.health.hediffSet;
            bool togglingOff = hediffs.HasHediff(TorannMagicDefOf.TM_RayOfHope_AuraHD) || hediffs.HasHediff(TorannMagicDefOf.TM_InnerFire_AuraHD)
                || hediffs.HasHediff(TorannMagicDefOf.TM_Shadow_AuraHD) || hediffs.HasHediff(TorannMagicDefOf.TM_SoothingBreeze_AuraHD);
            return togglingOff || soul.GetCompAbilityUserMagic().maxMP >= def.upkeepEnergyCost;
        }

        private sealed class AuraSnapshot
        {
            public int seenCount = -1;
            public Hediff seenFirst;
            public Hediff seenLast;
            public int lastFullScanTick = -99999;
            public bool hasCommander;
            public bool hasRayOfHope;
            public bool hasInnerFire;
            public bool hasShadow;
            public bool hasSoothingBreeze;
            public bool hasAny;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, AuraSnapshot> Snapshots =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, AuraSnapshot>();

        private static AuraSnapshot GetSnapshot(Pawn soul)
        {
            var hediffs = soul?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            int count = hediffs.Count;
            Hediff first = count > 0 ? hediffs[0] : null;
            Hediff last = count > 0 ? hediffs[count - 1] : null;
            int now = Find.TickManager?.TicksGame ?? 0;

            AuraSnapshot snap = Snapshots.GetOrCreateValue(soul);
            if (snap.seenCount == count && ReferenceEquals(snap.seenFirst, first) && ReferenceEquals(snap.seenLast, last)
                && now >= snap.lastFullScanTick && now - snap.lastFullScanTick < 250)
            {
                return snap;
            }

            bool cmd = false, roh = false, inf = false, shd = false, sb = false;
            for (int i = 0; i < count; i++)
            {
                HediffDef def = hediffs[i]?.def;
                if (def == null) continue;
                if (def == TorannMagicDefOf.TM_ProvisionerAuraHD || def == TorannMagicDefOf.TM_TaskMasterAuraHD || def == TorannMagicDefOf.TM_CommanderAuraHD)
                    cmd = true;
                else if (def == TorannMagicDefOf.TM_RayOfHope_AuraHD) roh = true;
                else if (def == TorannMagicDefOf.TM_InnerFire_AuraHD) inf = true;
                else if (def == TorannMagicDefOf.TM_Shadow_AuraHD) shd = true;
                else if (def == TorannMagicDefOf.TM_SoothingBreeze_AuraHD) sb = true;
            }
            snap.seenCount = count;
            snap.seenFirst = first;
            snap.seenLast = last;
            snap.lastFullScanTick = now;
            snap.hasCommander = cmd;
            snap.hasRayOfHope = roh;
            snap.hasInnerFire = inf;
            snap.hasShadow = shd;
            snap.hasSoothingBreeze = sb;
            snap.hasAny = cmd || roh || inf || shd || sb;
            return snap;
        }

        internal static void TickAuras(Pawn soul)
        {
            if (Find.TickManager.TicksGame % 60 == 0)
            {
                EmpathLifecycle.UpdateProjectedEmpathy(soul, false);
                DemonSoulBond.UpdateProjection(soul, false);
            }
            AuraSnapshot snap = GetSnapshot(soul);
            if (snap == null || !snap.hasAny) return;
            if (snap.hasCommander) SpiritHostedCommander.VisitAuras(soul, false);
            if (snap.hasRayOfHope) Visit(soul, TorannMagicDefOf.TM_RayOfHope_AuraHD, false);
            if (snap.hasInnerFire) Visit(soul, TorannMagicDefOf.TM_InnerFire_AuraHD, false);
            if (snap.hasShadow) Visit(soul, TorannMagicDefOf.TM_Shadow_AuraHD, false);
            if (snap.hasSoothingBreeze) Visit(soul, TorannMagicDefOf.TM_SoothingBreeze_AuraHD, false);
        }

        internal static void EndAuras(Pawn soul)
        {
            SpiritHostedCommander.VisitAuras(soul,true);
            EmpathLifecycle.UpdateProjectedEmpathy(soul, true);
            DemonSoulBond.UpdateProjection(soul,true);
            if (TorannMagicDefOf.TM_SuppressiveAuraHD != null && SpiritRebirthState.TryGet(soul,out var state))
            {
                var body = state.Host;
                if (TorannMagicDefOf.TM_OutOfBodyHD != null &&
                    body?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_OutOfBodyHD)?.TryGetComp<HediffComp_SymbiosisCaster>()?.originalId == soul.thingIDNumber)
                    TM_Action.RemoveSymbiosisCommand(body);
                var aura = body?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_SuppressiveAuraHD);
                if (aura?.TryGetComp<HediffComp_SuppressiveAura>()?.SourceId == soul.thingIDNumber)
                    body.health.RemoveHediff(aura);
            }
            Visit(soul, TorannMagicDefOf.TM_RayOfHope_AuraHD, true);
            Visit(soul, TorannMagicDefOf.TM_InnerFire_AuraHD, true);
            Visit(soul, TorannMagicDefOf.TM_Shadow_AuraHD, true);
            Visit(soul, TorannMagicDefOf.TM_SoothingBreeze_AuraHD, true);
        }

        private static void Visit(Pawn soul, HediffDef def, bool remove)
        {
            var hediff = def == null ? null : soul?.health?.hediffSet?.GetFirstHediffOfDef(def);
            var aura = hediff?.TryGetComp<HediffComp_Aura>();
            if (aura?.Projected != true) return;
            if (remove) aura.EndProjection();
            else aura.TickHosted();
        }
    }
}
