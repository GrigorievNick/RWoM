using System.Linq;
using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public sealed class Verb_BladePassage : Verb_UseAbility
    {
        public override float EffectiveRange => BladeCareer.PassageRange(Ability?.Pawn ?? CasterPawn);
        private bool crossed;
        public override void WarmupComplete()
        {
            crossed = false;
            base.WarmupComplete();
            // The generic cast just installed its stat-adjusted cooldown stance.
            // Passage recovery is a fixed 60 ticks, independently of the weapon or ranged cooldown stat.
            if (crossed && CasterPawn?.Spawned == true && !CasterPawn.Downed && !CasterPawn.Dead)
                CasterPawn.stances.SetStance(new Stance_Cooldown(60, currentTarget, this));
        }

        internal static Verb Strike(Pawn pawn)
        {
            var weapon = pawn?.equipment?.Primary;
            if (weapon?.def == null || weapon.def.IsRangedWeapon) return null;

            System.Collections.Generic.IEnumerable<Verb> equipVerbs = weapon.TryGetComp<CompEquippable>()?.AllVerbs;
            if (equipVerbs == null && pawn.equipment?.AllEquipmentVerbs != null)
                equipVerbs = pawn.equipment.AllEquipmentVerbs.Where(v => v?.EquipmentSource == weapon);
            if (equipVerbs == null) return null;

            // 1. Vanilla Verb_MeleeAttackDamage with tool and meleeDamageDef
            Verb vanilla = equipVerbs.OfType<Verb_MeleeAttackDamage>()
                .Where(v => v.tool != null && v.verbProps?.meleeDamageDef != null)
                .OrderByDescending(v => v.tool.power)
                .FirstOrDefault();
            if (vanilla != null) return vanilla;

            // 2. Modded melee verbs (e.g. CombatExtended.Verb_MeleeAttackCE : Verb_MeleeAttack,
            //    melee animation/overhaul Verb_MeleeAttack subclasses, or <verbs>-defined melee attacks)
            Verb modded = equipVerbs
                .Where(v => v != null && (v is Verb_MeleeAttack || v.verbProps?.IsMeleeAttack == true))
                .OrderByDescending(v => v.tool?.power ?? (v.verbProps != null ? (float)v.verbProps.meleeDamageBaseAmount : 0f))
                .FirstOrDefault();
            if (modded != null) return modded;

            // 3. Dynamic runtime equipment verbs (e.g. JecsTools CompActivatableEffect / modular weapons)
            try
            {
                var available = pawn.meleeVerbs?.GetUpdatedAvailableVerbsList(terrainTools: false);
                if (available != null)
                {
                    return available
                        .Select(e => e.verb)
                        .Where(v => v != null && v.EquipmentSource == weapon)
                        .OrderByDescending(v => v.tool?.power ?? (v.verbProps != null ? (float)v.verbProps.meleeDamageBaseAmount : 0f))
                        .FirstOrDefault();
                }
            }
            catch { }
            return null;
        }

        internal static bool HasMeleeWeapon(Pawn pawn)
        {
            var weapon = pawn?.equipment?.Primary;
            if (weapon?.def == null || weapon.def.IsRangedWeapon) return false;
            return true;
        }

        internal static bool TryBuildStrikeDamage(Pawn actor, float factor, out DamageInfo damage)
        {
            damage = default;
            var weapon = actor?.equipment?.Primary;
            if (weapon?.def == null || weapon.def.IsRangedWeapon) return false;

            var strike = Strike(actor);
            if (strike != null)
            {
                DamageDef dmgDef = ResolveMeleeDamageDef(strike, weapon.def);
                float baseAmt = strike.verbProps != null
                    ? strike.verbProps.AdjustedMeleeDamageAmount(strike, actor)
                    : (strike.tool?.power ?? 10f);
                float ap = strike.verbProps != null
                    ? strike.verbProps.AdjustedArmorPenetration(strike, actor)
                    : (strike.tool?.armorPenetration ?? 0.15f);
                damage = new DamageInfo(dmgDef, Mathf.Max(1f, factor * baseAmt), ap, instigator: actor, weapon: weapon.def);
                return true;
            }

            var bestTool = weapon.def.tools?.Where(t => t != null).OrderByDescending(t => t.power).FirstOrDefault();
            DamageDef fallbackDmgDef = ResolveToolDamageDef(bestTool) ?? DamageDefOf.Cut ?? DamageDefOf.Blunt;
            float fallbackAmt = bestTool != null && bestTool.power > 0f
                ? bestTool.power
                : Mathf.Max(5f, BladeMartialCast.WeaponDamage(actor, actor, 1f));
            float fallbackAp = bestTool != null && bestTool.armorPenetration >= 0f ? bestTool.armorPenetration : 0.15f;
            damage = new DamageInfo(fallbackDmgDef, Mathf.Max(1f, factor * fallbackAmt), fallbackAp, instigator: actor, weapon: weapon.def);
            return true;
        }

        private static DamageDef ResolveMeleeDamageDef(Verb strike, ThingDef weaponDef)
        {
            if (strike?.verbProps?.meleeDamageDef != null) return strike.verbProps.meleeDamageDef;
            if (strike?.maneuver?.verb?.meleeDamageDef != null) return strike.maneuver.verb.meleeDamageDef;
            DamageDef fromTool = ResolveToolDamageDef(strike?.tool);
            if (fromTool != null) return fromTool;
            var bestTool = weaponDef?.tools?.Where(t => t != null).OrderByDescending(t => t.power).FirstOrDefault();
            fromTool = ResolveToolDamageDef(bestTool);
            if (fromTool != null) return fromTool;
            return DamageDefOf.Cut ?? DamageDefOf.Blunt;
        }

        private static DamageDef ResolveToolDamageDef(Tool tool)
        {
            if (tool?.capacities == null) return null;
            try
            {
                var maneuvers = tool.Maneuvers;
                if (maneuvers != null)
                {
                    foreach (var m in maneuvers)
                    {
                        if (m?.verb?.meleeDamageDef != null)
                            return m.verb.meleeDamageDef;
                    }
                }
            }
            catch { }
            return null;
        }

        private static bool Landing(Pawn actor, IntVec3 root, Pawn victim, out IntVec3 cell)
            => LandingFrom(actor,actor,root,victim,out cell);

        private static bool LandingFrom(Pawn actor,Pawn owner,IntVec3 root,Pawn victim,out IntVec3 cell)
        {
            cell = root;
            int range = BladeCareer.PassageRange(owner);
            if (range <= 0 || actor?.Spawned != true || actor.Dead || actor.Downed ||
                victim?.Spawned != true || victim.Map != actor.Map || victim.Dead || victim.Downed || victim.IsPrisoner ||
                !victim.HostileTo(actor) || !root.InBounds(actor.Map) || root.AdjacentTo8WayOrInside(victim.Position) ||
                root.DistanceToSquared(victim.Position) > range * range || victim.Position.Fogged(actor.Map) ||
                !GenSight.LineOfSight(root, victim.Position, actor.Map)) return false;

            // Walk every crossed cell. A clear line of fire can still cross empty space or a closed door.
            foreach (var step in GenSight.PointsOnLineOfSight(root, victim.Position))
            {
                if (step == root) continue;
                if (step == victim.Position) break;
                if (step.Fogged(actor.Map) || !step.WalkableBy(actor.Map, actor) ||
                    step.GetDoor(actor.Map) is Building_Door door && !door.Open ||
                    step.GetFirstPawn(actor.Map) != null) return false;
                cell = step;
            }
            return cell != root && cell.StandableBy(actor.Map, actor);
        }

        internal bool TryDestination(LocalTargetInfo target, out IntVec3 cell) =>
            LandingFrom(CasterPawn,Ability?.Pawn ?? CasterPawn,CasterPawn.Position,target.Pawn,out cell);

        internal static void ExplainRefusal(Pawn actor, Pawn owner, IntVec3 root, LocalTargetInfo target,
            out string rejectKey, out NamedArgument[] rejectArgs)
        {
            string actorLabel = SafeShortLabel(actor);
            if (actor?.Spawned != true || actor.Map == null || actor.Dead || actor.Downed || !root.InBounds(actor.Map))
            {
                rejectKey = "TM_BladePassageRefused";
                rejectArgs = new NamedArgument[] { actorLabel };
                return;
            }
            if (!HasMeleeWeapon(actor))
            {
                rejectKey = "MustHaveMeleeWeapon";
                rejectArgs = new NamedArgument[] { actor.LabelCap };
                return;
            }

            Map map = actor.Map;
            Pawn victim = target.Pawn;
            if (victim == null || !victim.Spawned || victim.Map != map || victim.Dead)
            {
                rejectKey = "TM_BladePassage_NeedTargetPawn";
                rejectArgs = new NamedArgument[] { actorLabel };
                return;
            }

            if (victim.Position.Fogged(map))
            {
                rejectKey = "InvalidTargetLocation";
                rejectArgs = System.Array.Empty<NamedArgument>();
                return;
            }

            string victimLabel = SafeShortLabel(victim);
            if (victim.Downed)
            {
                rejectKey = "TM_BladePassage_TargetDowned";
                rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                return;
            }
            if (victim.IsPrisoner || !victim.HostileTo(actor))
            {
                rejectKey = "TM_BladePassage_TargetNotHostile";
                rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                return;
            }
            if (root.AdjacentTo8WayOrInside(victim.Position))
            {
                rejectKey = "TM_BladePassage_TooClose";
                rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                return;
            }

            int range = BladeCareer.PassageRange(owner ?? actor);
            if (range <= 0 || root.DistanceToSquared(victim.Position) > range * range)
            {
                rejectKey = "TM_OutOfRange";
                rejectArgs = System.Array.Empty<NamedArgument>();
                return;
            }

            if (!GenSight.LineOfSight(root, victim.Position, map))
            {
                foreach (var step in GenSight.PointsOnLineOfSight(root, victim.Position))
                {
                    if (step == root) continue;
                    if (step == victim.Position) break;
                    if (step.InBounds(map) && !step.Fogged(map) &&
                        step.GetDoor(map) is Building_Door closedDoor && !closedDoor.Open)
                    {
                        rejectKey = "TM_BladePassage_ClosedDoor";
                        rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                        return;
                    }
                }
                rejectKey = "TM_BladePassage_PathBlockedObstacle";
                rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                return;
            }

            IntVec3 cell = root;
            foreach (var step in GenSight.PointsOnLineOfSight(root, victim.Position))
            {
                if (step == root) continue;
                if (step == victim.Position) break;
                if (step.GetDoor(map) is Building_Door door && !door.Open)
                {
                    rejectKey = "TM_BladePassage_ClosedDoor";
                    rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                    return;
                }
                if (step.Fogged(map) || !step.WalkableBy(map, actor))
                {
                    rejectKey = "TM_BladePassage_PathBlockedObstacle";
                    rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                    return;
                }
                Pawn blockingPawn = step.GetFirstPawn(map);
                if (blockingPawn != null)
                {
                    rejectKey = "TM_BladePassage_PathBlockedPawn";
                    rejectArgs = new NamedArgument[] { actorLabel, victimLabel, SafeShortLabel(blockingPawn) };
                    return;
                }
                cell = step;
            }

            if (cell == root || !cell.StandableBy(map, actor))
            {
                Thing blockerThing = cell != root && cell.InBounds(map)
                    ? cell.GetThingList(map)?.FirstOrDefault(t => t?.def != null && t.def.passability != Traversability.Standable)
                    : null;
                string blockerLabel = SafeShortLabel(blockerThing);
                if (!string.IsNullOrEmpty(blockerLabel))
                {
                    rejectKey = "TM_BladePassage_LandingBlockedThing";
                    rejectArgs = new NamedArgument[] { actorLabel, victimLabel, blockerLabel };
                    return;
                }
                rejectKey = "TM_BladePassage_LandingBlocked";
                rejectArgs = new NamedArgument[] { actorLabel, victimLabel };
                return;
            }

            rejectKey = "TM_BladePassageRefused";
            rejectArgs = new NamedArgument[] { actorLabel };
        }

        private static string SafeShortLabel(Thing thing)
        {
            if (thing == null) return "";
            try { return thing.LabelShort ?? ""; }
            catch { return thing.def?.label ?? ""; }
        }

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo target) =>
            LandingFrom(CasterPawn,Ability?.Pawn ?? CasterPawn,root,target.Pawn,out _) && HasMeleeWeapon(CasterPawn);

        internal static Verb_BladePassage For(Pawn body,MightAbility source) =>
            new Verb_BladePassage { caster=body,Ability=source,verbProps=source.mightDef.MainVerb };

        internal bool Execute(LocalTargetInfo target)
        {
            currentTarget=target;
            if (!TryCastShot()) return false;
            if(CasterPawn.Spawned && !CasterPawn.Downed && !CasterPawn.Dead)
                CasterPawn.stances.SetStance(new Stance_Cooldown(60,target,null));
            return true;
        }

        protected override bool TryCastShot()
        {
            var actor = CasterPawn;
            var victim = currentTarget.Pawn;
            if (actor == null || !TryDestination(currentTarget,out var landing)) return false;
            Odyssey.ManualTravelSafety.BeginAttempt(Ability);
            bool canPay=Ability is MightAbility power && power.Pawn!=actor
                ? SpiritHostedMartial.Find(actor,power.Pawn,BladeMartialCast.Passage)==power &&
                    SpiritHostedMartial.Ready(actor,power,BladeMartialCast.Passage)
                : Odyssey.ManualTravelSafety.CanPay(Ability);
            if (!canPay || !Odyssey.ManualTravelSafety.CanComplete(actor,actor.Map,landing)) return false;
            if (!TryBuildStrikeDamage(actor, .9f, out var damage)) return false;
            var origin = actor.Position;
            actor.Position = landing;
            actor.Notify_Teleported(endCurrentJob: false);
            crossed = true;
            Odyssey.ManualTravelSafety.Settle(Ability);
            if (victim.Spawned && victim.Map == actor.Map && !victim.Dead && !victim.Downed &&
                !victim.IsPrisoner && victim.HostileTo(actor) && actor.Position.AdjacentTo8WayOrInside(victim.Position) &&
                InfiniteActionExperience.Strike(actor, Ability, victim, damage).totalDamageDealt > 0)
            {
                var owner=Ability?.Pawn ?? actor;
                BladeCareer.Pass(owner);
                BladeAscension.StartRouteFrom(owner,actor,victim,origin);
            }
            return true;
        }
    }
}
