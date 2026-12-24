using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.FleshDevelopment
{
    public sealed class JobGiver_UndeadScavenge : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            var state = FleshRepository.TryGet(pawn);
            if (state == null || FleshActions.Now < state.NextScavengeTick || !CanAct(pawn)) return null;
            state.NextScavengeTick = FleshActions.Now + 600;
            if (NeedsCorpse(pawn, state))
            {
                var corpse = Nearby(pawn, ThingRequestGroup.Corpse, t => EligibleForAutoDevour(pawn, state, t as Corpse) && FleshActions.ValidTarget(pawn, t));
                if (corpse != null) return JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("TM_FleshDevour"), corpse);
            }
            if (!pawn.RaceProps.Humanlike || pawn.equipment == null || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)) return null;
            if (state.AutoEquip && pawn.equipment.Primary == null && !pawn.WorkTagIsDisabled(WorkTags.Violent))
            {
                var weapon = Nearby(pawn, ThingRequestGroup.Weapon, t => SuitableWeapon(pawn, t));
                if (weapon != null) return JobMaker.MakeJob(JobDefOf.Equip, weapon);
            }
            if (pawn.apparel == null || pawn.outfits?.CurrentApparelPolicy == null) return null;
            // The standard outfit optimizer handles upgrades in storage. Fill empty layers
            // from loose gear without removing a player-selected or locked item.
            var clothing = Nearby(pawn, ThingRequestGroup.Apparel, t => t is Apparel a && !a.IsInAnyStorage() && SuitableApparel(pawn, a));
            return clothing == null ? null : JobMaker.MakeJob(JobDefOf.Wear, clothing);
        }

        internal static bool SuitableWeapon(Pawn pawn, Thing weapon)
            => weapon.def.equipmentType == EquipmentType.Primary && weapon.TryGetComp<CompEquippable>() != null
                && EquipmentUtility.CanEquip(weapon, pawn)
                && (!weapon.def.IsRangedWeapon || (!pawn.WorkTagIsDisabled(WorkTags.Shooting) && pawn.story?.traits?.HasTrait(TraitDefOf.Brawler) != true))
                && EquipmentUtility.GetPersonaWeaponConfirmationText(weapon, pawn).NullOrEmpty();

        internal static bool SuitableApparel(Pawn pawn, Apparel apparel)
            => pawn.outfits.CurrentApparelPolicy.filter.Allows(apparel) && EquipmentUtility.CanEquip(apparel, pawn)
                && apparel.PawnCanWear(pawn) && ApparelUtility.HasPartsToWear(pawn, apparel.def)
                && (!apparel.def.apparel.ignoredByNonViolent || !pawn.WorkTagIsDisabled(WorkTags.Violent))
                && !(apparel.def == ThingDefOf.Apparel_ShieldBelt && pawn.equipment.Primary?.def.IsWeaponUsingProjectiles == true)
                && pawn.apparel.WornApparel.All(w => ApparelUtility.CanWearTogether(w.def, apparel.def, pawn.RaceProps.body))
                && JobGiver_OptimizeApparel.ApparelScoreRaw(pawn, apparel) > 0f;

        private static Thing Nearby(Pawn pawn, ThingRequestGroup group, Predicate<Thing> suitable)
            => GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForGroup(group), PathEndMode.Touch,
                TraverseParms.For(pawn, Danger.None), 40f, t => t.Spawned && !t.Position.Fogged(t.Map)
                    && t.Position.InAllowedArea(pawn) && !t.IsForbidden(pawn) && !t.IsBurning() && pawn.CanReserve(t) && suitable(t));

        internal static bool CanAct(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.Drafted || pawn.InMentalState
                || pawn.Faction?.IsPlayer != true || pawn.IsPrisoner || pawn.IsQuestLodger() || pawn.CurJob?.playerForced == true) return false;
            var owner = FleshRepository.Owner(pawn);
            return owner != null && !owner.Dead && owner.Faction == pawn.Faction;
        }

        public static bool NeedsCorpse(Pawn pawn, FleshProgress state)
            => state?.AutoDevour == true && state.Thirst >= state.MaxThirst * .5f && FleshActions.CanActivate(pawn, FleshSkill.Devour);

        public static bool UnprotectedBody(Pawn pawn, Corpse corpse)
        {
            var body = corpse?.InnerPawn;
            if (body == null || body.IsQuestLodger() || body.IsPrisoner || body.Faction == pawn.Faction) return false;
            bool wildAnimal = body.Faction == null && body.RaceProps.Animal;
            return wildAnimal || body.Faction?.HostileTo(pawn.Faction) == true;
        }

        public static bool IsClaimedByColony(Corpse corpse)
        {
            if (corpse == null || !corpse.Spawned) return false;
            var map = corpse.Map;
            if (map == null) return false;
            if (map.designationManager != null && map.designationManager.DesignationOn(corpse) != null)
                return true;
            if (map.haulDestinationManager != null && map.info != null && corpse.Position.InBounds(map) && corpse.StoringThing() != null)
                return true;
            return false;
        }

        public static bool IsValuableCorpse(Corpse corpse)
        {
            var body = corpse?.InnerPawn;
            if (body == null) return false;

            // Trophy-hunt heuristics (market value >= 1000, racial butcher products, exotic pelts)
            // apply only to non-humanlike fauna. Vanilla humans (MarketValue 1750) and HAR alien
            // races (e.g. Revia with racial butcherProducts/pelts) are already filtered for colonist,
            // prisoner, slave, quest, storage, and designation safety via UnprotectedBody & IsClaimedByColony.
            if (body.RaceProps?.Humanlike == true)
                return false;

            var stages = body.kindDef?.lifeStages;
            if (stages != null)
            {
                for (int i = 0; i < stages.Count; i++)
                    if (stages[i]?.butcherBodyPart != null) return true;
            }

            if (body.def?.butcherProducts != null && body.def.butcherProducts.Count > 0)
                return true;

            float raceMarketValue = body.def?.statBases != null && StatDefOf.MarketValue != null
                ? body.def.statBases.GetStatValueFromList(StatDefOf.MarketValue, 0f)
                : 0f;
            if (raceMarketValue >= 1000f)
                return true;

            var leather = body.RaceProps?.leatherDef;
            float leatherValue = leather?.statBases != null && StatDefOf.MarketValue != null
                ? leather.statBases.GetStatValueFromList(StatDefOf.MarketValue, 0f)
                : 0f;
            if (leatherValue >= 8f)
                return true;

            if (body.RaceProps?.Animal == true && !corpse.IsNotFresh()
                && corpse.Spawned && corpse.Map?.haulDestinationManager != null
                && corpse.Map.info != null && corpse.Position.InBounds(corpse.Map) && corpse.IsInAnyStorage())
                return true;

            return false;
        }

        public static bool EligibleForAutoDevour(Pawn pawn, FleshProgress state, Corpse corpse)
        {
            if (!UnprotectedBody(pawn, corpse) || IsClaimedByColony(corpse)) return false;
            if ((state?.ProtectValuableCorpses ?? true) && IsValuableCorpse(corpse)) return false;
            if (!FleshCorpseFilter.Allows(state, corpse)) return false;
            return true;
        }
    }
}
