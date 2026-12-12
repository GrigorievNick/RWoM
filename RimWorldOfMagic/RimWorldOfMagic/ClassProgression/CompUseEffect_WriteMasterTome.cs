using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public sealed class CompUseEffect_WriteMasterTome : CompUseEffect
    {
        private static ThingDef DirectTomeFor(Pawn subject)
        {
            if (subject == null || subject.Dead || !ClassIdentity.TryGetState(subject, out var state) || (state.Vocation & Vocation.Mage) == 0)
                return null;

            foreach (var path in state.Disciplines)
            {
                if (path.Domain != DisciplineDomain.Magic || path.Stage != InitiationStage.Ascended) continue;
                var profile = ClassIdentity.Profile(path.ClassId);
                if (profile?.domain != DisciplineDomain.Magic || profile.masterBook == null) continue;
                return profile.masterBook;
            }
            return null;
        }

        public static ThingDef TomeFor(Pawn pawn)
        {
            if (!(pawn?.Spawned ?? false) || pawn.Dead || pawn.Downed
                || (pawn.IsSlave && ModOptions.Settings.Instance?.SlavesCanScribe != true))
                return null;

            return DirectTomeFor(pawn)
                ?? (SpiritHostActivities.Soul(pawn) is Pawn soul && !ManaAllergy.HasManaAllergy(soul) ? DirectTomeFor(soul) : null);
        }

        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
            => TomeFor(pawn) != null ? (AcceptanceReport)true : (AcceptanceReport)"TM_MasterScribingRequiresAscended".Translate();

        public override void DoEffect(Pawn pawn)
        {
            var tome = TomeFor(pawn);
            if (tome == null || parent.Destroyed || !parent.Spawned || parent.Map != pawn.Map
                || parent.IsForbidden(pawn) || !pawn.Position.InHorDistOf(parent.Position, 1.5f))
                return;

            // Reserve placement before spending the blank. Master Tomes are nonstackable,
            // so the exact output can be removed if the blank could not be consumed.
            var result = ThingMaker.MakeThing(tome);
            if (!GenPlace.TryPlaceThing(result, parent.Position, parent.Map, ThingPlaceMode.Near))
            {
                result.Destroy();
                return;
            }

            var blank = parent.SplitOff(1);
            try { blank.Destroy(DestroyMode.Vanish); }
            finally
            {
                if (!blank.Destroyed)
                {
                    result.Destroy();
                    if (!blank.Spawned && !parent.TryAbsorbStack(blank, true))
                        GenPlace.TryPlaceThing(blank, parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            }
        }
    }

    [HarmonyPatch(typeof(RecipeDef), nameof(RecipeDef.AvailableNow), MethodType.Getter)]
    internal static class MasterTomeRecipeAvailability
    {
        private static void Postfix(RecipeDef __instance, ref bool __result)
        {
            if (!ClassProgressionFeature.Enabled && __instance.defName == "Make_TM_UnfinishedMasterTome")
                __result = false;
        }
    }
}
