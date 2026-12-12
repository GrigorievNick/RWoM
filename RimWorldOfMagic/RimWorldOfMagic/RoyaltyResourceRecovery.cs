using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic
{
    internal static class RoyaltyResourceRecovery
    {
        private const float MeditationBonus = .25f;
        private const float AnimaManaBonus = .10f;
        internal const float AnimaRadius = 8f;
        private const int AnimaRadiusSquared = 8 * 8;

        internal static bool IsMeditating(Pawn pawn)
            => ModsConfig.RoyaltyActive && pawn?.Spawned == true && pawn.CurJobDef == JobDefOf.Meditate
                && pawn.psychicEntropy?.IsCurrentlyMeditating == true;

        internal static bool CanEtherealSpiritMeditate(Pawn pawn)
            => ModsConfig.RoyaltyActive && SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn);

        internal static float Gain(Pawn owner, float amount, bool mana = false)
        {
            if (amount <= 0f || !ModsConfig.RoyaltyActive) return amount;
            Pawn body = owner;
            if (owner?.Spawned != true && SpiritRebirthState.TryGet(owner, out var state) && state.HasValidHost(owner))
                body = state.Host;
            float bonus = IsMeditating(body) ? MeditationBonus : 0f;
            if (mana && IsNearAnimaTree(body)) bonus += AnimaManaBonus;
            return amount * (1f + bonus);
        }

        internal static float EtherealLoss(Pawn pawn, float amount)
            => amount < 0f && IsMeditating(pawn) ? amount * (1f - MeditationBonus) : amount;

        internal static bool IsAnimaClassUser(Pawn pawn)
        {
            if (pawn == null) return false;
            if (TM_Calc.IsPossessedByOrIsSpirit(pawn) || SpiritProgression.HasGrimoire(pawn)) return true;
            if (ClassIdentity.TryGetState(pawn, out var state) && state?.Disciplines != null && state.Disciplines.Count > 0) return true;
            var compMagic = pawn.GetCompAbilityUserMagic();
            if (compMagic != null && compMagic.IsMagicUser) return true;
            var compMight = pawn.GetCompAbilityUserMight();
            if (compMight != null && compMight.IsMightUser) return true;
            if (pawn.story?.traits != null && TM_Calc.HasMightOrMagicTrait(pawn)) return true;
            return false;
        }

        internal static bool ShouldEmitAnimaMeditation(Pawn pawn)
        {
            var mode = ModOptions.Settings.Instance?.animaMeditationMotes ?? ModOptions.AnimaMeditationMoteMode.Everyone;
            if (mode == ModOptions.AnimaMeditationMoteMode.Off) return false;
            if (!IsMeditating(pawn) || !TryGetAnimaTree(pawn, out _)) return false;
            if (mode == ModOptions.AnimaMeditationMoteMode.ClassUsersOnly && !IsAnimaClassUser(pawn)) return false;
            return true;
        }

        internal static bool TryGetAnimaTree(Pawn pawn, out Thing tree)
        {
            tree = null;
            if (pawn?.Spawned != true || ThingDefOf.Plant_TreeAnima == null) return false;
            foreach (var candidate in pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Plant_TreeAnima))
            {
                if (!candidate.Spawned || candidate.Destroyed
                    || (candidate.Position - pawn.Position).LengthHorizontalSquared > AnimaRadiusSquared) continue;
                tree = candidate;
                return true;
            }
            return false;
        }

        private static bool IsNearAnimaTree(Pawn pawn) => TryGetAnimaTree(pawn, out _);
    }
}
