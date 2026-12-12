using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public abstract class Verb_SummonTotem : ClassProgression.Verb_SpiritTargetable
    {
        protected abstract ThingDef TotemDef { get; }
        protected virtual ThingDef Material => null;
        protected virtual FleckDef SummonFleck => FleckDefOf.DustPuffThick;

        internal bool HasValidLandingCell(IntVec3 target, Map map) => LandingCell(target, map).IsValid;

        private IntVec3 LandingCell(IntVec3 target, Map map)
        {
            if (map == null || TotemDef == null) return IntVec3.Invalid;
            foreach (var cell in GenRadial.RadialCellsAround(target, 2f, true))
            {
                if (!Compatibility.AbilityTargeting.CanDeployStructure(map, cell, TotemDef) || cell.GetItemCount(map) != 0)
                    continue;
                return cell;
            }
            return IntVec3.Invalid;
        }

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
        {
            var map = CasterPawn?.Map;
            if (!target.IsValid || target.HasThing || map == null || !LandingCell(target.Cell, map).IsValid)
            {
                if (showMessages)
                    Messages.Message("InvalidSummon".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }
            return base.ValidateTarget(target, showMessages);
        }

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo target)
        {
            var map = CasterPawn?.Map;
            return map != null && !target.HasThing && target.IsValid && target.Cell.InBounds(map) &&
                !target.Cell.Fogged(map) && (root - target.Cell).LengthHorizontal < Compatibility.AbilityTargeting.EffectiveRange(this) &&
                (!Compatibility.AbilityTargeting.RequiresLineOfSight(this) || TryFindShootLineFromTo(root, target, out _)) &&
                LandingCell(target.Cell, map).IsValid;
        }

        protected override bool TryCastShot()
        {
            burstShotsLeft = 0;
            var body = CasterPawn;
            var owner = ClassProgression.SpiritRebirthCasting.SkillOwner(body, Ability);
            if (body?.Spawned != true || owner == null || !CanHitTargetFrom(body.Position, currentTarget)) return false;
            var map = body.Map;
            var cell = LandingCell(currentTarget.Cell, map);
            int power = Mathf.Clamp(TM_Calc.GetSkillPowerLevel(owner, TorannMagicDefOf.TM_Totems), 0, 5);
            int versatility = Mathf.Clamp(TM_Calc.GetSkillVersatilityLevel(owner, TorannMagicDefOf.TM_Totems), 0, 5);
            var spawned = TM_Action.SingleSpawnLoop(body, new SpawnThings { def = TotemDef, spawnCount = 1 }, cell, map,
                2500 + 375 * versatility, true, false, body.Faction, false, Material);
            if (!(spawned is Building totem) || !totem.Spawned) return false;
            Configure(totem, owner, power, versatility);
            for (int i = 0; i < 3; i++)
            {
                var pos = totem.DrawPos;
                pos.x += Rand.Range(-.5f, .5f);
                pos.z += Rand.Range(-.5f, .5f);
                TM_MoteMaker.ThrowGenericFleck(SummonFleck, pos, map, Rand.Range(.6f, SummonFleck == FleckDefOf.DustPuffThick ? 1f : .8f), .1f, .05f, .05f, 0, 0, 0, Rand.Range(0, 360));
                FleckMaker.ThrowSmoke(pos, map, Rand.Range(.8f, 1.2f));
            }
            return true;
        }

        protected abstract void Configure(Building totem, Pawn owner, int power, int versatility);
    }
}
