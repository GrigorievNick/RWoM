using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace TorannMagic.Compatibility
{
    internal static class AbilityTargeting
    {
        private sealed class LosSyncBox
        {
            public bool InitialValue;
        }

        private sealed class PendingApproachState
        {
            public int CasterThingId;
            public int MapId;
            public string SourceKey;
            public Thing TargetThing;
            public IntVec3 TargetCell;
            public IntVec3 CastSpot;
            public float ArmedAtRealtime;
            public bool OutOfRange;
        }

        internal static readonly HashSet<string> DefaultNoLosVerbClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "TorannMagic.Verb_Blink",
            "TorannMagic.Verb_Summon",
            "TorannMagic.Verb_PhaseStrike",
            "TorannMagic.Verb_BLOS",
            "TorannMagic.Verb_LightSkip",
            "TorannMagic.Verb_SootheAnimal",
            "TorannMagic.Effect_EyeOfTheStorm",
            "TorannMagic.Effect_Flight",
            "TorannMagic.Verb_Regenerate",
            "TorannMagic.Verb_SpellMending",
            "TorannMagic.Verb_CauterizeWound",
            "TorannMagic.Verb_Transpose",
            "TorannMagic.Verb_Disguise",
            "TorannMagic.Verb_SoulBond",
            "TorannMagic.Verb_SummonDemon",
            "TorannMagic.Verb_EarthSprites",
            "TorannMagic.Verb_Overdrive",
            "TorannMagic.Verb_BlankMind",
            "TorannMagic.Verb_MechaniteReprogramming",
            "TorannMagic.Verb_ShadowWalk",
            "TorannMagic.Verb_SoL_CreateLight",
            "TorannMagic.Verb_Enrage",
            "TorannMagic.Verb_Hex",
            "TorannMagic.Verb_Discord",
            "TorannMagic.Verb_AdvancedHeal",
            "TorannMagic.Verb_ControlSpiritStorm",
            "TorannMagic.Verb_Scorn",
            "TorannMagic.Verb_SB_Provisioner",
            "TorannMagic.Verb_TechnoShield",
            "TorannMagic.Verb_Dispel",
            "TorannMagic.Verb_MassRegenerate",
            "TorannMagic.Verb_GuardianSpirit",
            "TorannMagic.Verb_Purify",
            "TorannMagic.Verb_CureDisease",
            "TorannMagic.Verb_DeathMark",
            "TorannMagic.Verb_RaiseUndead",
            "TorannMagic.Verb_CorpseExplosion",
            "TorannMagic.Verb_ConsumeCorpse",
            "TorannMagic.Verb_ConsumeCorpse_Mass",
            "TorannMagic.Verb_SiphonMana",
            "TorannMagic.Verb_ManaDrain",
            "TorannMagic.Verb_TransferMana",
            "TorannMagic.Verb_ShieldOther",
            "TorannMagic.Verb_Extinguish",
            "TorannMagic.Verb_CreateWater"
        };

        private static readonly ConditionalWeakTable<VerbProperties, LosSyncBox> XmlSyncedProps =
            new ConditionalWeakTable<VerbProperties, LosSyncBox>();

        private static readonly ConditionalWeakTable<Job, object> ApproachMarkedJobs =
            new ConditionalWeakTable<Job, object>();

        public static void MarkJobRequiresApproach(Job job)
        {
            if (job == null) return;
            ApproachMarkedJobs.Remove(job);
            ApproachMarkedJobs.Add(job, new object());
        }

        public static bool ConsumeJobRequiresApproach(Job job)
        {
            if (job == null) return false;
            bool marked = ApproachMarkedJobs.TryGetValue(job, out _);
            if (marked) ApproachMarkedJobs.Remove(job);
            return marked;
        }

        private static readonly Func<Targeter, bool, LocalTargetInfo> TargeterCurrentTargetUnderMouse =
            (Func<Targeter, bool, LocalTargetInfo>)AccessTools.Method(typeof(Targeter), "CurrentTargetUnderMouse")
                ?.CreateDelegate(typeof(Func<Targeter, bool, LocalTargetInfo>));

        private static readonly System.Reflection.MethodInfo TargeterConfirmStillValidMethod =
            AccessTools.Method(typeof(Targeter), "ConfirmStillValid");

        internal static void ConfirmTargeterStillValid(Targeter targeter)
        {
            if (targeter == null)
                return;
            PerspectiveShiftCompat.PrepareTargeterForAvatar(targeter);
            TargeterConfirmStillValidMethod?.Invoke(targeter, null);
        }

        internal static readonly AccessTools.FieldRef<Targeter, Pawn> TargeterCasterField =
            AccessTools.FieldRefAccess<Targeter, Pawn>("caster");

        private static PendingApproachState pendingApproach;
        private const float PendingApproachTimeoutSeconds = 15f;

        public static bool IsDefaultNoLosVerb(VerbProperties props, Verb verbInstance = null)
        {
            string propClass = props?.verbClass?.FullName;
            if (!string.IsNullOrEmpty(propClass) && DefaultNoLosVerbClasses.Contains(propClass))
                return true;
            string instClass = verbInstance?.GetType()?.FullName;
            return !string.IsNullOrEmpty(instClass) && DefaultNoLosVerbClasses.Contains(instClass);
        }

        public static void EnsureVerbTracker(Verb verb, Pawn fallbackCaster = null)
        {
            if (verb == null || verb.verbTracker != null) return;
            Pawn owner = (verb.caster as Pawn) ?? fallbackCaster;
            if (owner != null)
                verb.verbTracker = owner.verbTracker ?? new VerbTracker(owner);
        }

        public static void SyncVerbPropertiesFromXml(VerbProperties_Ability props, XmlNode mainVerbNode)
        {
            if (props == null) return;
            bool effectiveLoS;
            XmlNode noS = mainVerbNode?["requireLineOfSight"];
            XmlNode withS = mainVerbNode?["requiresLineOfSight"];
            if (noS != null && bool.TryParse(noS.InnerText?.Trim(), out bool parsedNoS))
            {
                effectiveLoS = parsedNoS;
            }
            else if (withS != null && bool.TryParse(withS.InnerText?.Trim(), out bool parsedWithS))
            {
                effectiveLoS = parsedWithS;
            }
            else
            {
                effectiveLoS = !IsDefaultNoLosVerb(props);
            }

            props.requireLineOfSight = effectiveLoS;
            props.requiresLineOfSight = effectiveLoS;
            XmlSyncedProps.Remove(props);
            XmlSyncedProps.Add(props, new LosSyncBox { InitialValue = effectiveLoS });
        }

        public static void SyncUnregisteredDefs()
        {
            var list = DefDatabase<AbilityUser.AbilityDef>.AllDefsListForReading;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var props = list[i]?.MainVerb;
                    if (props == null || XmlSyncedProps.TryGetValue(props, out _)) continue;
                    if (!props.requiresLineOfSight || IsDefaultNoLosVerb(props))
                    {
                        props.requireLineOfSight = false;
                        props.requiresLineOfSight = false;
                        XmlSyncedProps.Add(props, new LosSyncBox { InitialValue = false });
                    }
                }
            }
            var bridgeList = DefDatabase<RimWorld.AbilityDef>.AllDefsListForReading;
            if (bridgeList != null)
            {
                for (int i = 0; i < bridgeList.Count; i++)
                {
                    if (!(bridgeList[i]?.verbProperties is VerbProperties_Ability props) || XmlSyncedProps.TryGetValue(props, out _))
                        continue;
                    if (!props.requiresLineOfSight || IsDefaultNoLosVerb(props))
                    {
                        props.requireLineOfSight = false;
                        props.requiresLineOfSight = false;
                        XmlSyncedProps.Add(props, new LosSyncBox { InitialValue = false });
                    }
                }
            }
        }

        public static bool RequiresLineOfSight(Verb verb)
        {
            if (verb?.verbProps == null) return false;
            return RequiresLineOfSight(verb.verbProps, verb);
        }

        public static bool RequiresLineOfSight(VerbProperties props, Verb verbInstance = null)
        {
            if (props == null) return false;
            if (XmlSyncedProps.TryGetValue(props, out var box))
            {
                if (props.requireLineOfSight != box.InitialValue)
                    return props.requireLineOfSight;
                if (props is VerbProperties_Ability syncedAbilityProps && syncedAbilityProps.requiresLineOfSight != box.InitialValue)
                    return syncedAbilityProps.requiresLineOfSight;
                return box.InitialValue;
            }

            if (IsDefaultNoLosVerb(props, verbInstance))
                return false;

            if (props is VerbProperties_Ability abilityProps && !abilityProps.requiresLineOfSight)
                return false;

            return props.requireLineOfSight;
        }

        public static float EffectiveRange(Verb verb)
        {
            if (verb == null) return 0f;
            float range = 0f;
            try
            {
                range = verb.EffectiveRange;
            }
            catch
            {
                range = verb.verbProps?.range ?? 0f;
            }
            if (range <= 0f && verb.verbProps != null)
                range = verb.verbProps.range;
            if (range > 0f && range < 1.42f)
                range = 1.42f;
            return range;
        }

        public static float EffectiveRange(VerbProperties props)
        {
            if (props == null) return 0f;
            float range = props.range;
            if (range > 0f && range < 1.42f)
                range = 1.42f;
            return range;
        }

        public static bool IsWithinRange(IntVec3 origin, LocalTargetInfo target, float maxRange, float minRange = 0f, bool inclusiveMax = false, Map map = null)
        {
            if (!origin.IsValid || !target.IsValid) return false;
            if (maxRange <= 0f) return true;
            Map effectiveMap = map ?? (target.HasThing ? target.Thing.Map : null);
            float dist = effectiveMap != null
                ? TrueLevelsCompat.HorizontalPlanDistance(effectiveMap, origin, target.Cell)
                : (origin - target.Cell).LengthHorizontal;
            if (minRange > 0f && dist < minRange) return false;
            return inclusiveMax ? dist <= maxRange : dist < maxRange;
        }

        // Variant A: pure movement / blink / dash / leap skills validate range & LoS from current position
        // and never walk on foot prior to jumping.
        public static bool IsNoApproachTravelType(Type verbType)
        {
            if (verbType == null) return false;
            return typeof(Verb_Blink).IsAssignableFrom(verbType)
                || typeof(Effect_Flight).IsAssignableFrom(verbType)
                || typeof(Verb_PhaseStrike).IsAssignableFrom(verbType)
                || typeof(Effect_DragonStrike).IsAssignableFrom(verbType)
                || typeof(Effect_Whirlwind).IsAssignableFrom(verbType)
                || typeof(Effect_PsionicDash).IsAssignableFrom(verbType)
                || typeof(Effect_PsionicStorm).IsAssignableFrom(verbType)
                || typeof(Effect_ValiantCharge).IsAssignableFrom(verbType)
                || typeof(Verb_ShadowWalk).IsAssignableFrom(verbType)
                || typeof(Verb_LightSkip).IsAssignableFrom(verbType)
                || typeof(Verb_Scorn).IsAssignableFrom(verbType)
                || typeof(ClassProgression.Verb_BladePassage).IsAssignableFrom(verbType)
                || typeof(ClassProgression.Verb_BladeSevenSteps).IsAssignableFrom(verbType);
        }

        public static bool IsNoApproachTravelAbility(PawnAbility ability)
        {
            if (ability == null) return false;
            if (Odyssey.ManualTravelSafety.IsTravel(ability) || Odyssey.ManualTravelSafety.IsScorn(ability) || ClassProgression.DemonBondTravel.Applies(ability))
                return true;
            return IsNoApproachTravelType(ability.Def?.MainVerb?.verbClass);
        }

        public static bool IsNoApproachTravelVerb(Verb verb)
        {
            if (verb == null) return false;
            if (verb is Verb_UseAbility ua && IsNoApproachTravelAbility(ua.Ability))
                return true;
            return IsNoApproachTravelType(verb.verbProps?.verbClass ?? verb.GetType());
        }

        public static bool CanDeployStructure(Map map, IntVec3 cell, ThingDef structureDef, Thing ignoreThing = null)
        {
            if (map == null || map.Disposed || Scribe.mode != LoadSaveMode.Inactive || !cell.IsValid ||
                map.thingGrid == null || !cell.InBounds(map) || TrueLevelsCompat.IsDisallowedDeployCell(map, cell))
                return false;
            var normal = map.pathing?.Normal?.pathGrid;
            var fences = map.pathing?.FenceBlocked?.pathGrid;
            if (normal == null || fences == null || !normal.Grid_Unsafe.IsCreated || !fences.Grid_Unsafe.IsCreated ||
                !cell.Standable(map))
                return false;
            var things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] == ignoreThing)
                    continue;
                if (Projectile_TechnoTurret.BlocksDeploy(structureDef, things[i]))
                    return false;
            }
            return true;
        }

        public static bool TryFindNearbyDeployCell(Map map, IntVec3 center, ThingDef structureDef, out IntVec3 deployCell, float maxRadius = 1.5f)
        {
            deployCell = IntVec3.Invalid;
            if (CanDeployStructure(map, center, structureDef))
            {
                deployCell = center;
                return true;
            }
            if (map == null || maxRadius <= 0f) return false;
            foreach (IntVec3 candidate in GenRadial.RadialCellsAround(center, maxRadius, false))
            {
                if (!TrueLevelsCompat.AreOnSameValidLevel(map, center, candidate))
                    continue;
                if (CanDeployStructure(map, candidate, structureDef))
                {
                    deployCell = candidate;
                    return true;
                }
            }
            return false;
        }

        public static bool TryGetSpawnedStructureDef(VerbProperties props, AbilityUser.AbilityDef abilityDef, out ThingDef structureDef)
        {
            structureDef = null;
            Type projClass = props?.defaultProjectile?.thingClass;
            Type verbClass = props?.verbClass;
            if ((abilityDef != null && abilityDef == TorannMagicDefOf.TM_TechnoTurret) || projClass == typeof(Projectile_TechnoTurret))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_TechnoTurret_Base");
                return true;
            }
            if (projClass == typeof(Projectile_SummonPylon))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("DefensePylon");
                return true;
            }
            if (projClass == typeof(Projectile_SummonExplosive))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaMine");
                return true;
            }
            if (projClass == typeof(Projectile_Cooler))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Cooler");
                return true;
            }
            if (projClass == typeof(Projectile_Heater))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Heater");
                return true;
            }
            if (projClass == typeof(Projectile_PowerNode))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_PowerNode");
                return true;
            }
            if (projClass == typeof(Projectile_Sunlight))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Sunlight");
                return true;
            }
            if (verbClass == typeof(Verb_PoisonTrap))
            {
                structureDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_PoisonTrap");
                return true;
            }
            return false;
        }

        public static bool CanTargetSentinelCell(Pawn caster, Map map, IntVec3 cell, out string rejectKey)
        {
            rejectKey = null;
            if (map == null || !cell.IsValid || !cell.InBounds(map) || cell.Fogged(map))
            {
                rejectKey = "InvalidSummon";
                return false;
            }
            Pawn owner = caster;
            if (ClassProgression.SpiritRebirthState.TryGetPossessingSpirit(caster, out var soul) && soul != null)
                owner = soul;
            var comp = owner?.GetCompAbilityUserMagic();
            var things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building_TMSentinel existing && comp?.summonedSentinels?.Contains(existing) == true)
                    return true;
            }
            var sentinelDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Sentinel");
            if (CanDeployStructure(map, cell, sentinelDef))
                return true;

            bool hasBlockingBuilding = things.Any(t => t is Building && Projectile_TechnoTurret.BlocksDeploy(sentinelDef, t));
            rejectKey = hasBlockingBuilding ? "TM_NoSpawnSentinelOnBuilding" : "InvalidSummon";
            return false;
        }

        public static LocalTargetInfo NormalizeOrderTarget(Verb verb, LocalTargetInfo target)
        {
            Pawn caster = verb?.CasterPawn;
            Map map = caster?.Map;
            if (verb == null || map == null || !target.IsValid || !target.Cell.InBounds(map))
                return target;

            target = TrueLevelsCompat.ResolveLocationThroughOpenAir(map, target);

            if (verb is Verb_ReverseTime)
            {
                if (!target.HasThing || target.Thing is Building)
                {
                    Thing resolved = Verb_ReverseTime.ResolveOrderTarget(map, target);
                    if (resolved != null) return new LocalTargetInfo(resolved);
                }
                return target;
            }

            if (verb is ISpiritCorpseConsumer)
            {
                if (!target.HasThing || !(target.Thing is Corpse || target.Thing is Pawn))
                {
                    var things = target.Cell.GetThingList(map);
                    Pawn undead = things.OfType<Pawn>().FirstOrDefault(p => Verb_ConsumeCorpse.Consumable(p, caster));
                    if (undead != null) return new LocalTargetInfo(undead);
                    Corpse corpse = things.OfType<Corpse>().FirstOrDefault(c => Verb_ConsumeCorpse.Consumable(c, caster));
                    if (corpse != null) return new LocalTargetInfo(corpse);
                }
                return target;
            }

            if (verb is Verb_EnchanterStone)
            {
                Pawn owner = ClassProgression.SpiritRebirthCasting.SkillOwner(caster, (verb as Verb_UseAbility)?.Ability);
                Thing src = Verb_EnchanterStone.Source(caster, owner ?? caster, target);
                if (src != null) return new LocalTargetInfo(src);
                return target;
            }

            if (verb is Verb_Transmutate)
            {
                Pawn owner = ClassProgression.SpiritRebirthCasting.SkillOwner(caster, (verb as Verb_UseAbility)?.Ability);
                Thing src = Verb_Transmutate.Source(caster, owner ?? caster, target);
                if (src != null) return new LocalTargetInfo(src);
                return target;
            }

            // Pawn-only verbs where XML may leave canTargetBuildings=true (beds, animal beds, sandbags, doors).
            if ((!target.HasThing || target.Thing is Building) && IsPawnOnlyVerb(verb))
            {
                Pawn resolvedPawn = ResolvePawnAtCell(caster, verb, map, target.Cell);
                if (resolvedPawn != null) return new LocalTargetInfo(resolvedPawn);
            }

            return target;
        }

        private static bool IsPawnOnlyVerb(Verb verb)
        {
            return verb is Verb_Grapple
                || verb is Verb_Transpose
                || verb is Verb_AnimalFriend
                || verb is Verb_Summon
                || verb is Verb_EtherShell
                || verb is Verb_Dominate
                || verb is Verb_Teach
                || verb is Verb_RangerShot
                || verb is Enchantment.Verb_OrbTraitor
                || verb is ClassProgression.Verb_ApothecaryAntitoxin
                || verb is ClassProgression.Verb_GladiatorSweep
                || verb is ClassProgression.Verb_BladePassage;
        }

        private static Pawn ResolvePawnAtCell(Pawn caster, Verb verb, Map map, IntVec3 cell)
        {
            var things = cell.GetThingList(map);
            Pawn fallback = null;
            for (int i = 0; i < things.Count; i++)
            {
                if (!(things[i] is Pawn p) || p.Dead || !p.Spawned) continue;
                if (p == caster && verb.verbProps?.targetParams?.canTargetSelf != true) continue;
                if (verb is Verb_AnimalFriend && (!p.RaceProps.Animal || !p.RaceProps.IsFlesh)) continue;
                if (verb is ClassProgression.Verb_GladiatorSweep && !p.HostileTo(caster)) continue;
                if (p.HostileTo(caster)) return p;
                fallback ??= p;
            }
            return fallback;
        }

        public static bool ValidateIntrinsicVerbTarget(Verb verb, LocalTargetInfo target, bool showMessages)
        {
            Pawn caster = verb?.CasterPawn;
            Map map = caster?.Map;
            if (caster?.Spawned != true || map == null || !target.IsValid || !target.Cell.InBounds(map) || target.Cell.Fogged(map))
            {
                if (showMessages)
                {
                    if (verb is ClassProgression.Verb_BladePassage && caster?.Spawned == true && map != null && !target.IsValid)
                    {
                        if (!ClassProgression.Verb_BladePassage.HasMeleeWeapon(caster))
                        {
                            RejectKey("MustHaveMeleeWeapon", caster, caster.LabelCap);
                            return false;
                        }
                        IntVec3 mouseCell = Current.Root != null ? UI.MouseCell() : IntVec3.Invalid;
                        if (mouseCell.IsValid && mouseCell.InBounds(map) && !mouseCell.Fogged(map))
                        {
                            RejectKey("TM_BladePassage_NeedTargetPawn", caster, caster.LabelShort);
                            return false;
                        }
                    }
                    RejectKey("InvalidTargetLocation", caster);
                }
                return false;
            }
            if (target.HasThing && (!target.Thing.Spawned || target.Thing.Destroyed || target.Thing.Map != map))
            {
                if (showMessages) RejectKey("InvalidTargetLocation", caster);
                return false;
            }

            var ua = verb as Verb_UseAbility;
            var tmDef = ua?.Ability?.Def as TMAbilityDef;
            if (tmDef != null && !AbilityCastSafety.AllowsSelfTarget(caster, tmDef, target))
            {
                if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, tmDef.label);
                return false;
            }

            // Blood Moon thick roof guard
            if (verb.verbProps?.defaultProjectile?.thingClass == typeof(Projectile_BloodMoon) &&
                map.roofGrid?.RoofAt(target.Cell)?.isThickRoof == true)
            {
                if (showMessages) RejectKey("InvalidTargetLocation", caster);
                return false;
            }

            // Structure deployment checks (Turret, Pylon, Mana Mine, Cooler, Heater, PowerNode, Sunlight, PoisonTrap)
            if (TryGetSpawnedStructureDef(verb.verbProps, ua?.Ability?.Def, out ThingDef structureDef))
            {
                if ((verb is Verb_PoisonTrap && target.HasThing) || !CanDeployStructure(map, target.Cell, structureDef))
                {
                    if (showMessages) RejectKey("InvalidSummon", caster);
                    return false;
                }
            }

            if (verb.verbProps?.defaultProjectile?.thingClass == typeof(Projectile_Sentinel))
            {
                if (!CanTargetSentinelCell(caster, map, target.Cell, out string sentinelReject))
                {
                    if (showMessages)
                    {
                        if (sentinelReject == "TM_NoSpawnSentinelOnBuilding")
                            RejectKey("TM_NoSpawnSentinelOnBuilding", caster, caster.LabelShort);
                        else
                            RejectKey("InvalidSummon", caster);
                    }
                    return false;
                }
            }

            if (verb is Verb_SummonTotem totemVerb && !totemVerb.HasValidLandingCell(target.Cell, map))
            {
                if (showMessages) RejectKey("InvalidSummon", caster);
                return false;
            }

            if (verb is Verb_BreachSeal)
            {
                if (!Odyssey.BreachSeal.TryPlan(caster, target.Cell, out var plan, out string breachReason))
                {
                    if (showMessages) RejectKey(breachReason, caster);
                    return false;
                }
            }

            if (verb is Verb_EtherShell)
            {
                string etherReject = Odyssey.EtherShell.TargetRejection(caster, target.Thing as Pawn);
                if (etherReject != null)
                {
                    if (showMessages) RejectKey(etherReject, caster);
                    return false;
                }
            }

            if (verb is Verb_ReverseTime)
            {
                Thing resolved = target.HasThing && !(target.Thing is Building)
                    ? target.Thing
                    : Verb_ReverseTime.ResolveOrderTarget(map, target);
                if (resolved == null || !Verb_ReverseTime.Supported(resolved))
                {
                    if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "Reverse Time");
                    return false;
                }
            }

            if (verb is ISpiritCorpseConsumer corpseConsumer && !corpseConsumer.HasConsumableTarget(target))
            {
                if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                return false;
            }

            if (verb is Verb_MageLight && target.Thing != caster)
            {
                if (showMessages) RejectKey("InvalidSummon", caster);
                return false;
            }

            if (verb is Verb_LivingWall && Verb_LivingWall.Segment(caster, target) == null)
            {
                if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                return false;
            }

            if (verb is Verb_EnchanterStone)
            {
                Pawn owner = ClassProgression.SpiritRebirthCasting.SkillOwner(caster, ua?.Ability) ?? caster;
                if (Verb_EnchanterStone.Source(caster, owner, target) == null)
                {
                    if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                    return false;
                }
            }

            if (verb is Verb_Transmutate)
            {
                Pawn owner = ClassProgression.SpiritRebirthCasting.SkillOwner(caster, ua?.Ability) ?? caster;
                if (Verb_Transmutate.Source(caster, owner, target) == null)
                {
                    if (showMessages) RejectKey("TM_NoThingToTransmutate", caster, caster.LabelShort);
                    return false;
                }
            }

            if (verb is Verb_MedicalSupply && !Verb_MedicalSupply.GetMedicalSupplyFromCell(target.Cell, caster, out _, manualCast: true))
            {
                if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                return false;
            }

            if (verb is Verb_RangerShot && !Verb_RangerShot.HasBow(caster))
            {
                if (showMessages)
                {
                    if (caster.equipment?.Primary is Thing weapon)
                        RejectKey("MustHaveBow", caster, caster.LabelShort, weapon.LabelShort);
                    else
                        RejectKey("MustHaveRangedWeapon", caster, caster.LabelShort);
                }
                return false;
            }

            if (verb is Verb_AnimalFriend)
            {
                Pawn animal = target.Pawn;
                if (animal == null || animal == caster || animal.Dead || !animal.RaceProps.Animal || !animal.RaceProps.IsFlesh)
                {
                    if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                    return false;
                }
            }

            if ((verb is Verb_Grapple || verb is Verb_Transpose || verb is Verb_Dominate || verb is Verb_Teach ||
                 verb is Verb_RangerShot || verb is Enchantment.Verb_OrbTraitor) &&
                (target.Pawn == null || target.Pawn.Dead))
            {
                if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                return false;
            }

            if (verb is ClassProgression.Verb_GladiatorSweep)
            {
                if (caster.equipment?.Primary?.def.IsMeleeWeapon != true)
                {
                    if (showMessages) RejectKey("MustHaveMeleeWeapon", caster, caster.LabelCap);
                    return false;
                }
                if (target.Pawn == null || target.Pawn.Dead || target.Pawn.Downed || !target.Pawn.HostileTo(caster))
                {
                    if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                    return false;
                }
            }

            if (verb is ClassProgression.Verb_BladePassage)
            {
                if (!ClassProgression.Verb_BladePassage.HasMeleeWeapon(caster))
                {
                    if (showMessages) RejectKey("MustHaveMeleeWeapon", caster, caster.LabelCap);
                    return false;
                }
                if (target.Pawn == null || target.Pawn.Dead)
                {
                    if (showMessages) RejectKey("TM_BladePassage_NeedTargetPawn", caster, caster.LabelShort);
                    return false;
                }
            }

            if (verb is ClassProgression.Verb_ApothecaryAntitoxin && ! verb.CanHitTargetFrom(target.Cell, target))
            {
                // Verify target has eligible food poisoning (evaluated from adjacent cell if needed).
                Pawn patient = target.Pawn;
                bool anyAdjacent = false;
                if (patient != null && patient.Spawned && patient.Map == map)
                {
                    foreach (IntVec3 adj in GenAdj.CellsAdjacent8Way(patient))
                    {
                        if (adj.InBounds(map) && verb.CanHitTargetFrom(adj, target))
                        {
                            anyAdjacent = true;
                            break;
                        }
                    }
                    if (!anyAdjacent && verb.CanHitTargetFrom(caster.Position, target))
                        anyAdjacent = true;
                }
                if (!anyAdjacent)
                {
                    if (showMessages) RejectKey("TM_InvalidTarget", caster, caster.LabelShort, ua?.Ability?.Def?.label ?? "");
                    return false;
                }
            }

            return true;
        }

        private static bool ValidateTravelVariantAClick(Verb verb, LocalTargetInfo target)
        {
            Pawn caster = verb?.CasterPawn;
            Map map = caster?.Map;
            if (caster?.Spawned != true || map == null) return false;

            if ((verb is Verb_PhaseStrike || verb is ClassProgression.Verb_BladePassage || verb is ClassProgression.Verb_BladeSevenSteps) &&
                (caster.equipment?.Primary == null || caster.equipment.Primary.def.IsRangedWeapon))
            {
                RejectKey("MustHaveMeleeWeapon", caster, caster.LabelCap);
                return false;
            }

            if (verb is Verb_LightSkip && target.Cell.Roofed(map))
            {
                RejectKey("InvalidTargetLocation", caster);
                return false;
            }

            if (verb is ClassProgression.Verb_BladeSevenSteps)
            {
                if (!ClassProgression.Verb_BladeSevenSteps.ShortRoute(caster.Position, target.Cell))
                {
                    RejectKey("TM_OutOfRange", caster);
                    return false;
                }
                if (!GenSight.LineOfSight(caster.Position, target.Cell, map))
                {
                    RejectKey("TM_OutOfLOS", caster, caster.LabelShort);
                    return false;
                }
                if (!verb.CanHitTargetFrom(caster.Position, target))
                {
                    RejectKey("InvalidTargetLocation", caster);
                    return false;
                }
                return true;
            }

            if (verb is ClassProgression.Verb_BladePassage passage)
            {
                if (passage.TryDestination(target, out _))
                    return true;

                Pawn owner = (verb as Verb_UseAbility)?.Ability?.Pawn ?? caster;
                ClassProgression.Verb_BladePassage.ExplainRefusal(caster, owner, caster.Position, target,
                    out string rejectKey, out NamedArgument[] rejectArgs);
                RejectKey(rejectKey, caster, rejectArgs);
                return false;
            }

            EnsureVerbTracker(verb, caster);
            float maxRange = EffectiveRange(verb);
            if (!IsWithinRange(caster.Position, target, maxRange, verb.verbProps?.minRange ?? 0f, map: caster.Map))
            {
                RejectKey("TM_OutOfRange", caster);
                return false;
            }
            if (RequiresLineOfSight(verb) && !HasLineOfSightFrom(caster.Position, verb, target))
            {
                RejectKey("TM_OutOfLOS", caster, caster.LabelShort);
                return false;
            }
            if (!verb.CanHitTargetFrom(caster.Position, target))
            {
                RejectKey("InvalidTargetLocation", caster);
                return false;
            }
            return true;
        }

        public static bool CanCastImmediatelyFrom(IntVec3 origin, Verb verb, LocalTargetInfo target)
        {
            if (verb?.CasterPawn?.Spawned != true || !target.IsValid) return false;
            EnsureVerbTracker(verb, verb.CasterPawn);
            bool inclusive = verb is Verb_BreachSeal || verb is ClassProgression.Verb_CommanderCoordination;
            if (!IsWithinRange(origin, target, EffectiveRange(verb), verb.verbProps?.minRange ?? 0f, inclusive, verb.CasterPawn.Map))
                return false;
            if (verb is Verb_UseAbility ua && ua.UseAbilityProps != null && !ua.UseAbilityProps.canCastInMelee &&
                origin.AdjacentTo8WayOrInside(target.Cell) && target.Thing != verb.CasterPawn)
                return false;
            if (RequiresLineOfSight(verb) && !HasLineOfSightFrom(origin, verb, target))
                return false;
            if (verb is Verb_RangerShot rangerVerb && target.Pawn != null)
                return rangerVerb.CanVolleyFrom(origin, target.Pawn);
            return verb.CanHitTargetFrom(origin, target);
        }

        public static bool HasLineOfSightFrom(IntVec3 origin, Verb verb, LocalTargetInfo target)
        {
            if (verb?.CasterPawn?.Map == null) return false;
            if (!RequiresLineOfSight(verb)) return true;
            if (verb is ClassProgression.Verb_CommanderCoordination || verb is Verb_BreachSeal)
                return GenSight.LineOfSight(origin, target.Cell, verb.CasterPawn.Map, skipFirstCell: true);
            EnsureVerbTracker(verb, verb.CasterPawn);
            return verb.TryFindShootLineFromTo(origin, target, out _);
        }

        public static bool TryFindApproachCastPosition(Pawn caster, Verb verb, LocalTargetInfo target, out IntVec3 dest)
        {
            dest = IntVec3.Invalid;
            Map map = caster?.Map;
            if (caster?.Spawned != true || map == null || verb == null || !target.IsValid || !target.Cell.InBounds(map))
                return false;

            if (CanCastImmediatelyFrom(caster.Position, verb, target))
            {
                dest = caster.Position;
                return true;
            }

            // Touch-placement job (PoisonTrap walks directly to touch TargetLocA)
            if (verb is Verb_PoisonTrap)
            {
                foreach (IntVec3 adj in GenAdj.CellsAdjacent8Way(new TargetInfo(target.Cell, map)))
                {
                    if (adj.InBounds(map) && adj.StandableBy(map, caster) &&
                        caster.CanReach(adj, PathEndMode.OnCell, Danger.Deadly))
                    {
                        dest = adj;
                        return true;
                    }
                }
                return false;
            }

            if (target.HasThing && target.Thing != caster)
            {
                float maxRange = Mathf.Max(EffectiveRange(verb), 1.42f);
                var req = new CastPositionRequest
                {
                    caster = caster,
                    target = target.Thing,
                    verb = verb,
                    maxRangeFromTarget = maxRange,
                    wantCoverFromTarget = false
                };
                if (CastPositionFinder.TryFindCastPosition(req, out IntVec3 thingDest) &&
                    thingDest.IsValid &&
                    CanCastImmediatelyFrom(thingDest, verb, target) &&
                    (thingDest == caster.Position || caster.CanReach(thingDest, PathEndMode.OnCell, Danger.Deadly)))
                {
                    dest = thingDest;
                    return true;
                }
            }

            return TryFindCellCastPosition(caster, verb, target, out dest);
        }

        public static bool TryFindCellCastPosition(Pawn caster, Verb verb, LocalTargetInfo target, out IntVec3 bestSpot)
        {
            bestSpot = IntVec3.Invalid;
            Map map = caster?.Map;
            if (caster?.Spawned != true || map == null || verb == null || !target.IsValid || !target.Cell.InBounds(map))
                return false;

            if (CanCastImmediatelyFrom(caster.Position, verb, target))
            {
                bestSpot = caster.Position;
                return true;
            }

            float maxRange = EffectiveRange(verb);
            float minRange = verb.verbProps?.minRange ?? 0f;
            bool inclusive = verb is Verb_BreachSeal || verb is ClassProgression.Verb_CommanderCoordination;
            if (maxRange <= 0f) return false;

            IntVec3 targetCell = target.Cell;
            IntVec3 casterPos = caster.Position;
            int searchRadius = Mathf.Clamp(Mathf.CeilToInt(maxRange), 1, 56);
            CellRect rect = CellRect.CenteredOn(targetCell, searchRadius).ClipInsideMap(map);

            float bestScore = float.MaxValue;
            foreach (IntVec3 c in rect)
            {
                if (!IsWithinRange(c, target, maxRange, minRange, inclusive, map))
                    continue;
                if (c != casterPos)
                {
                    if (!c.StandableBy(map, caster)) continue;
                    Pawn occupant = c.GetFirstPawn(map);
                    if (occupant != null && occupant != caster) continue;
                }
                if (!CanCastImmediatelyFrom(c, verb, target))
                    continue;

                float distToCasterSq = TrueLevelsCompat.HorizontalPlanDistanceSquared(map, c, casterPos);
                if (distToCasterSq >= bestScore)
                    continue;

                if (c != casterPos && !caster.CanReach(c, PathEndMode.OnCell, Danger.Deadly))
                    continue;

                bestScore = distToCasterSq;
                bestSpot = c;
            }

            return bestSpot.IsValid;
        }

        public static bool TryFindSpellItemApproachPosition(Pawn caster, LocalTargetInfo target, SpellItems.CompProperties_SpellItem props, out IntVec3 bestSpot)
        {
            bestSpot = IntVec3.Invalid;
            Map map = caster?.Map;
            if (caster?.Spawned != true || map == null || props == null || !target.IsValid || !target.Cell.InBounds(map))
                return false;

            bool NeedsSight(SpellItems.SpellItemKind kind) => kind != SpellItems.SpellItemKind.Blink;
            bool ValidFrom(IntVec3 c)
            {
                if (!((c - target.Cell).LengthHorizontal <= props.range)) return false;
                return !NeedsSight(props.spell) || GenSight.LineOfSight(c, target.Cell, map, skipFirstCell: true);
            }

            if (ValidFrom(caster.Position))
            {
                bestSpot = caster.Position;
                return true;
            }

            int searchRadius = Mathf.Clamp(Mathf.CeilToInt(props.range), 1, 56);
            CellRect rect = CellRect.CenteredOn(target.Cell, searchRadius).ClipInsideMap(map);
            float bestScore = float.MaxValue;
            IntVec3 casterPos = caster.Position;
            foreach (IntVec3 c in rect)
            {
                if (!ValidFrom(c)) continue;
                if (c != casterPos)
                {
                    if (!c.StandableBy(map, caster)) continue;
                    Pawn occupant = c.GetFirstPawn(map);
                    if (occupant != null && occupant != caster) continue;
                }
                float score = (c - casterPos).LengthHorizontalSquared;
                if (score >= bestScore) continue;
                if (c != casterPos && !caster.CanReach(c, PathEndMode.OnCell, Danger.Deadly)) continue;
                bestScore = score;
                bestSpot = c;
            }
            return bestSpot.IsValid;
        }

        public static Toil MakeApproachCastPositionToil(Func<Verb> verbGetter, Func<LocalTargetInfo> targetGetter, Func<bool> reportFailureOnPlayer)
        {
            Toil toil = ToilMaker.MakeToil("GotoCastPosition");
            toil.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            toil.initAction = () =>
            {
                Pawn actor = toil.actor;
                Job curJob = actor?.jobs?.curJob;
                Verb verb = verbGetter?.Invoke();
                LocalTargetInfo target = targetGetter != null ? targetGetter() : LocalTargetInfo.Invalid;
                if (actor?.Spawned != true || curJob == null || verb == null || !target.IsValid)
                {
                    actor?.jobs?.EndCurrentJob(JobCondition.Incompletable);
                    return;
                }
                if (target.HasThing && target.Thing == actor)
                {
                    actor.pather.StopDead();
                    actor.jobs.curDriver?.ReadyForNextToil();
                    return;
                }
                if (CanCastImmediatelyFrom(actor.Position, verb, target))
                {
                    actor.pather.StopDead();
                    actor.jobs.curDriver?.ReadyForNextToil();
                    return;
                }
                if (!TryFindApproachCastPosition(actor, verb, target, out IntVec3 dest))
                {
                    if (reportFailureOnPlayer?.Invoke() == true)
                    {
                        if (TryGetBlockingApparel(actor, verb, out Apparel toilBlocker))
                        {
                            RejectKey("TM_ShieldBlockingPowers", actor, actor.Label, toilBlocker.Label);
                        }
                        else
                        {
                            bool needsLos = RequiresLineOfSight(verb) && !HasLineOfSightFrom(actor.Position, verb, target);
                            if (needsLos)
                                RejectKey("TM_OutOfLOS", actor, actor.LabelShort);
                            else
                                RejectKey("CannotReach", actor);
                        }
                    }
                    actor.jobs.EndCurrentJob(JobCondition.Incompletable);
                    return;
                }
                if (dest == actor.Position)
                {
                    actor.pather.StopDead();
                    actor.jobs.curDriver?.ReadyForNextToil();
                    return;
                }
                actor.pather.StartPath(dest, PathEndMode.OnCell);
                actor.Map.pawnDestinationReservationManager?.Reserve(actor, curJob, dest);
            };
            return toil;
        }

        public static void ClearPendingApproach()
        {
            pendingApproach = null;
        }

        private static bool MatchesPendingTarget(PendingApproachState state, Pawn caster, string sourceKey, LocalTargetInfo target)
        {
            if (state == null || caster?.Map == null || !target.IsValid) return false;
            if (Time.realtimeSinceStartup - state.ArmedAtRealtime > PendingApproachTimeoutSeconds) return false;
            if (state.CasterThingId != caster.thingIDNumber || state.MapId != caster.Map.uniqueID || state.SourceKey != sourceKey)
                return false;
            if (state.TargetThing != null || target.HasThing)
                return state.TargetThing != null && target.HasThing && ReferenceEquals(state.TargetThing, target.Thing);
            return state.TargetCell == target.Cell;
        }

        private static void ArmPendingApproach(Pawn caster, string sourceKey, LocalTargetInfo target, IntVec3 castSpot, bool outOfRange)
        {
            pendingApproach = new PendingApproachState
            {
                CasterThingId = caster.thingIDNumber,
                MapId = caster.Map.uniqueID,
                SourceKey = sourceKey,
                TargetThing = target.HasThing ? target.Thing : null,
                TargetCell = target.Cell,
                CastSpot = castSpot,
                ArmedAtRealtime = Time.realtimeSinceStartup,
                OutOfRange = outOfRange
            };
        }

        public static bool IsInteractiveLeftClick()
        {
            return Current.Root != null && Event.current != null &&
                   Event.current.type == EventType.MouseDown && Event.current.button == 0;
        }

        public static bool VerbEnforcesApparelAllowVerbCast(Verb verb)
        {
            if (verb == null) return false;
            if (verb is Verb_UseAbility ua && ua.UseAbilityProps?.AbilityTargetCategory == AbilityTargetCategory.TargetSelf)
                return false;
            if (verb is Effect_LightLance || verb is Effect_EyeOfTheStorm || verb is Effect_DeathBolt || verb is Effect_ShadowBolt
                || verb is Effect_PsionicStorm || verb is Verb_Meteor || verb is Verb_SpiritDrain || verb is Verb_Scorn || verb is Verb_TechnoWeapon)
                return true;
            var method = verb.GetType().GetMethod(nameof(Verb.CanHitTargetFrom), new[] { typeof(IntVec3), typeof(LocalTargetInfo) });
            return method == null || method.DeclaringType == typeof(Verb);
        }

        public static bool TryGetBlockingApparel(Pawn caster, Verb verb, out Apparel blocker)
        {
            blocker = null;
            if (caster?.apparel?.WornApparel == null || verb == null || !VerbEnforcesApparelAllowVerbCast(verb))
                return false;
            List<Apparel> worn = caster.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel app = worn[i];
                if (app != null && !app.AllowVerbCast(verb))
                {
                    blocker = app;
                    return true;
                }
            }
            return false;
        }

        public static bool ConfirmOrPromptApproach(Pawn caster, string sourceKey, string abilityLabel, LocalTargetInfo target,
            bool inRange, bool hasLoS, bool requiresLoS, IntVec3 reachableCastSpot)
        {
            if (!reachableCastSpot.IsValid)
            {
                ClearPendingApproach();
                if (requiresLoS && !hasLoS)
                    RejectKey("TM_OutOfLOS", caster, caster?.LabelShort ?? "");
                else
                    RejectKey("CannotReach", caster);
                return false;
            }

            if (MatchesPendingTarget(pendingApproach, caster, sourceKey, target))
            {
                ClearPendingApproach();
                return true;
            }

            ArmPendingApproach(caster, sourceKey, target, reachableCastSpot, !inRange);
            if (CanEmitRejectMessage)
            {
                string displayLabel = string.IsNullOrEmpty(abilityLabel) ? "ability" : abilityLabel;
                string key = !inRange ? "TM_ConfirmApproachRange" : "TM_ConfirmApproachLoS";
                string text = key.CanTranslate()
                    ? key.Translate(caster.LabelShort, displayLabel).ToString()
                    : (!inRange
                        ? $"{caster.LabelShort}: out of range — click target again to move in and cast {displayLabel}."
                        : $"{caster.LabelShort}: no line of sight — click target again to move into sight ({displayLabel}).");
                RejectMessage(text, caster);
            }
            return false;
        }

        public static bool EvaluateVerbClick(Verb_UseAbility verb, LocalTargetInfo rawTarget, out LocalTargetInfo normalizedTarget)
        {
            normalizedTarget = NormalizeOrderTarget(verb, rawTarget);
            Pawn caster = verb?.CasterPawn;
            if (caster?.Spawned != true || verb.Ability == null)
            {
                ClearPendingApproach();
                return false;
            }

            if (!ValidateIntrinsicVerbTarget(verb, normalizedTarget, showMessages: true))
            {
                ClearPendingApproach();
                return false;
            }

            if (TryGetBlockingApparel(caster, verb, out Apparel blocker))
            {
                ClearPendingApproach();
                RejectKey("TM_ShieldBlockingPowers", caster, caster.Label, blocker.Label);
                return false;
            }

            // Allow verb-specific ValidateTarget for non-BreachSeal verbs (BreachSeal's native ValidateTarget rejects range/LoS,
            // which we instead route through 2-click approach confirmation once TryPlan succeeded above).
            if (!(verb is Verb_BreachSeal) && !verb.ValidateTarget(normalizedTarget, showMessages: true))
            {
                ClearPendingApproach();
                return false;
            }

            if (IsNoApproachTravelVerb(verb))
            {
                ClearPendingApproach();
                return ValidateTravelVariantAClick(verb, normalizedTarget);
            }

            bool inclusive = verb is Verb_BreachSeal || verb is ClassProgression.Verb_CommanderCoordination;
            bool inRange = IsWithinRange(caster.Position, normalizedTarget, EffectiveRange(verb), verb.verbProps?.minRange ?? 0f, inclusive, caster.Map);
            bool requiresLos = RequiresLineOfSight(verb);
            bool hasLos = !requiresLos || HasLineOfSightFrom(caster.Position, verb, normalizedTarget);
            if (inRange && hasLos && CanCastImmediatelyFrom(caster.Position, verb, normalizedTarget))
            {
                ClearPendingApproach();
                return true;
            }

            string sourceKey = "verb:" + (verb.Ability.Def?.defName ?? verb.GetType().Name);
            string label = verb.Ability.Def?.LabelCap ?? verb.ReportLabel;
            TryFindApproachCastPosition(caster, verb, normalizedTarget, out IntVec3 castSpot);
            return ConfirmOrPromptApproach(caster, sourceKey, label, normalizedTarget, inRange, hasLos, requiresLos, castSpot);
        }

        public static bool ValidateCustomVerbTargeterClick(Pawn body, Verb verb, string sourceKey, string abilityLabel,
            LocalTargetInfo rawTarget, bool isTravelVariantA, Func<LocalTargetInfo, bool> intrinsicValidator = null)
        {
            LocalTargetInfo norm = NormalizeOrderTarget(verb, rawTarget);
            if (body?.Spawned != true || verb == null)
            {
                ClearPendingApproach();
                return false;
            }
            if (!ValidateIntrinsicVerbTarget(verb, norm, showMessages: IsInteractiveLeftClick()))
            {
                ClearPendingApproach();
                return false;
            }
            if (intrinsicValidator != null && !intrinsicValidator(norm))
            {
                ClearPendingApproach();
                if (IsInteractiveLeftClick())
                    RejectKey("TM_InvalidTarget", body, body.LabelShort, abilityLabel ?? "");
                return false;
            }

            if (isTravelVariantA || IsNoApproachTravelVerb(verb))
            {
                ClearPendingApproach();
                return IsInteractiveLeftClick() ? ValidateTravelVariantAClick(verb, norm) : verb.CanHitTargetFrom(body.Position, norm);
            }

            bool inclusive = verb is Verb_BreachSeal || verb is ClassProgression.Verb_CommanderCoordination;
            bool inRange = IsWithinRange(body.Position, norm, EffectiveRange(verb), verb.verbProps?.minRange ?? 0f, inclusive, body.Map);
            bool requiresLos = RequiresLineOfSight(verb);
            bool hasLos = !requiresLos || HasLineOfSightFrom(body.Position, verb, norm);
            if (inRange && hasLos && CanCastImmediatelyFrom(body.Position, verb, norm))
            {
                ClearPendingApproach();
                return true;
            }

            if (!IsInteractiveLeftClick())
                return TryFindApproachCastPosition(body, verb, norm, out _);

            TryFindApproachCastPosition(body, verb, norm, out IntVec3 castSpot);
            return ConfirmOrPromptApproach(body, sourceKey, abilityLabel, norm, inRange, hasLos, requiresLos, castSpot);
        }

        public static bool ValidateSpellItemTargeterClick(Pawn caster, SpellItems.CompSpellItem item, LocalTargetInfo target)
        {
            if (caster?.Spawned != true || item?.Props == null || item.UseRejection(caster) != null)
            {
                ClearPendingApproach();
                return false;
            }

            if (item.Props.spell == SpellItems.SpellItemKind.BreachSeal)
            {
                if (!Odyssey.BreachSeal.TryPlan(caster, target.IsValid ? target.Cell : UI.MouseCell(), out _, out string breachReason))
                {
                    ClearPendingApproach();
                    if (IsInteractiveLeftClick()) RejectKey(breachReason, caster);
                    return false;
                }
            }
            else
            {
                string intrinsic = SpellItems.SpellItemEffects.IntrinsicTargetRejection(caster, target, item.Props);
                if (intrinsic != null)
                {
                    ClearPendingApproach();
                    if (IsInteractiveLeftClick()) RejectKey(intrinsic, caster);
                    return false;
                }
            }

            // Variant A for Blink spell items
            if (item.Props.spell == SpellItems.SpellItemKind.Blink)
            {
                ClearPendingApproach();
                string blinkRejection = SpellItems.SpellItemEffects.TargetRejection(caster, target, item.Props);
                if (blinkRejection != null)
                {
                    if (IsInteractiveLeftClick()) RejectKey(blinkRejection, caster);
                    return false;
                }
                return true;
            }

            bool inRange = (caster.Position - target.Cell).LengthHorizontal <= item.Props.range;
            bool hasLos = GenSight.LineOfSight(caster.Position, target.Cell, caster.Map, skipFirstCell: true);
            if (inRange && hasLos)
            {
                ClearPendingApproach();
                return true;
            }

            if (!IsInteractiveLeftClick())
                return TryFindSpellItemApproachPosition(caster, target, item.Props, out _);

            TryFindSpellItemApproachPosition(caster, target, item.Props, out IntVec3 castSpot);
            string sourceKey = "item:" + (item.parent?.ThingID ?? item.Props.spell.ToString());
            string label = item.parent?.LabelNoCount ?? item.Props.spell.ToString();
            return ConfirmOrPromptApproach(caster, sourceKey, label, target, inRange, hasLos, requiresLoS: true, castSpot);
        }

        public static void DrawPendingApproachOverlay(Pawn caster)
        {
            var state = pendingApproach;
            if (state == null || caster?.Spawned != true || caster.Map == null || caster.Map != Find.CurrentMap)
                return;
            if (state.CasterThingId != caster.thingIDNumber || state.MapId != caster.Map.uniqueID)
                return;
            if (Time.realtimeSinceStartup - state.ArmedAtRealtime > PendingApproachTimeoutSeconds)
            {
                pendingApproach = null;
                return;
            }

            IntVec3 targetCell = state.TargetThing != null && state.TargetThing.Spawned ? state.TargetThing.Position : state.TargetCell;
            if (state.CastSpot.IsValid && state.CastSpot.InBounds(caster.Map) && targetCell.InBounds(caster.Map))
            {
                GenDraw.DrawLineBetween(
                    caster.Position.ToVector3ShiftedWithAltitude(AltitudeLayer.MetaOverlays),
                    state.CastSpot.ToVector3ShiftedWithAltitude(AltitudeLayer.MetaOverlays),
                    SimpleColor.Cyan);
                GenDraw.DrawFieldEdges(new List<IntVec3> { state.CastSpot }, Color.cyan);
            }
        }

        public static void DrawPendingApproachOnGUI(Pawn caster)
        {
            var state = pendingApproach;
            if (state == null || caster?.Spawned != true || caster.Map == null || caster.Map != Find.CurrentMap)
                return;
            if (state.CasterThingId != caster.thingIDNumber || state.MapId != caster.Map.uniqueID)
                return;
            if (Time.realtimeSinceStartup - state.ArmedAtRealtime > PendingApproachTimeoutSeconds)
            {
                pendingApproach = null;
                return;
            }

            IntVec3 mouseCell = UI.MouseMapPosition().ToIntVec3();
            IntVec3 targetCell = state.TargetThing != null && state.TargetThing.Spawned ? state.TargetThing.Position : state.TargetCell;
            bool hoveringTarget = mouseCell == targetCell ||
                (state.TargetThing != null && state.TargetThing.Spawned && state.TargetThing.OccupiedRect().Contains(mouseCell));
            if (hoveringTarget)
            {
                string label = LanguageDatabase.activeLanguage != null && "TM_ConfirmApproachCursor".CanTranslate()
                    ? "TM_ConfirmApproachCursor".Translate().ToString()
                    : "Click again to move & cast";
                Widgets.MouseAttachedLabel(label);
            }
        }

        internal static bool CanEmitRejectMessage =>
            LanguageDatabase.activeLanguage != null && MessageTypeDefOf.RejectInput != null && Current.Root != null;

        internal static void RejectKey(string key, Thing lookTarget = null, params NamedArgument[] args)
        {
            if (!CanEmitRejectMessage || string.IsNullOrEmpty(key) || !key.CanTranslate())
                return;
            TaggedString text = args != null && args.Length > 0 ? key.Translate(args) : key.Translate();
            RejectMessage(text, lookTarget);
        }

        internal static void RejectMessage(TaggedString text, Thing lookTarget = null)
        {
            if (!CanEmitRejectMessage)
                return;
            if (lookTarget != null && lookTarget.Spawned)
                Messages.Message(text, lookTarget, MessageTypeDefOf.RejectInput, historical: false);
            else
                Messages.Message(text, MessageTypeDefOf.RejectInput, historical: false);
        }

        internal static bool HandleTargeterProcessInputPrefix(Targeter targeter, Func<LocalTargetInfo, bool> targetValidator,
            bool playSoundOnAction, ref bool needsStopTargetingCall)
        {
            if (targeter?.targetingSource is Verb_UseAbility verb)
            {
                if (verb.UseAbilityProps?.AbilityTargetCategory == AbilityTargetCategory.TargetSelf)
                    return true;

                ConfirmTargeterStillValid(targeter);
                if (!targeter.IsTargeting)
                    return false;

                if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0)
                {
                    LocalTargetInfo rawTarget = TargeterCurrentTargetUnderMouse != null
                        ? TargeterCurrentTargetUnderMouse(targeter, false)
                        : new LocalTargetInfo(UI.MouseCell());
                    if (!EvaluateVerbClick(verb, rawTarget, out LocalTargetInfo normalizedTarget))
                    {
                        Event.current.Use();
                        return false;
                    }

                    needsStopTargetingCall = true;
                    if (targetValidator != null)
                    {
                        if (targetValidator(normalizedTarget))
                            verb.Ability.TryCastAbility(AbilityContext.Player, normalizedTarget);
                        else
                            needsStopTargetingCall = false;
                    }
                    else if (normalizedTarget.IsValid)
                    {
                        verb.Ability.TryCastAbility(AbilityContext.Player, normalizedTarget);
                    }

                    if (playSoundOnAction)
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    if (verb.DestinationSelector != null)
                        targeter.BeginTargeting(verb.DestinationSelector, verb);
                    else if (verb.MultiSelect && Event.current.shift)
                        targeter.BeginTargeting(verb);
                    else if (targeter.targetingSourceParent != null && targeter.targetingSourceParent.MultiSelect && Event.current.shift)
                        targeter.BeginTargeting(targeter.targetingSourceParent);
                    if (needsStopTargetingCall)
                        targeter.StopTargeting();
                    Event.current.Use();
                    return false;
                }
            }
            return true;
        }
    }

    [StaticConstructorOnStartup]
    internal static class AbilityTargetingStartup
    {
        static AbilityTargetingStartup()
        {
            AbilityTargeting.SyncUnregisteredDefs();
        }
    }

    [HarmonyPatch(typeof(DirectXmlLoader), nameof(DirectXmlLoader.DefFromNode))]
    internal static class AbilityDefXmlLosSyncPatch
    {
        public static void Postfix(XmlNode node, Def __result)
        {
            if (node == null || __result == null) return;
            if (__result is AbilityUser.AbilityDef abilityDef && abilityDef.MainVerb != null)
            {
                XmlNode resolved = XmlInheritance.GetResolvedNodeFor(node) ?? node;
                AbilityTargeting.SyncVerbPropertiesFromXml(abilityDef.MainVerb, resolved["MainVerb"]);
            }
            else if (__result is RimWorld.AbilityDef rimAbilityDef && rimAbilityDef.verbProperties is VerbProperties_Ability bridgeProps)
            {
                XmlNode resolved = XmlInheritance.GetResolvedNodeFor(node) ?? node;
                AbilityTargeting.SyncVerbPropertiesFromXml(bridgeProps, resolved["verbProperties"]);
            }
        }
    }

    [HarmonyPatch(typeof(Targeter), nameof(Targeter.ProcessInputEvents))]
    internal static class TargeterApproachConfirmationInputPatch
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(Targeter __instance, Func<LocalTargetInfo, bool> ___targetValidator,
            bool ___playSoundOnAction, ref bool ___needsStopTargetingCall)
        {
            return AbilityTargeting.HandleTargeterProcessInputPrefix(__instance, ___targetValidator, ___playSoundOnAction, ref ___needsStopTargetingCall);
        }
    }

    [HarmonyPatch(typeof(Targeter), nameof(Targeter.StopTargeting))]
    internal static class TargeterStopClearApproachPatch
    {
        public static void Postfix()
        {
            AbilityTargeting.ClearPendingApproach();
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.DirectOwner), MethodType.Getter)]
    internal static class VerbDirectOwnerNullTrackerGuardPatch
    {
        public static bool Prefix(Verb __instance, ref IVerbOwner __result)
        {
            if (__instance == null || __instance.verbTracker != null)
                return true;
            __result = __instance.caster as IVerbOwner;
            return false;
        }
    }

    [HarmonyPatch(typeof(Targeter), nameof(Targeter.TargeterUpdate))]
    internal static class TargeterApproachPreviewUpdatePatch
    {
        public static void Postfix(Targeter __instance)
        {
            if (__instance == null) return;
            Pawn caster = __instance.targetingSource?.CasterPawn
                ?? (AbilityTargeting.TargeterCasterField != null ? AbilityTargeting.TargeterCasterField(__instance) : null);
            if (caster != null)
                AbilityTargeting.DrawPendingApproachOverlay(caster);
        }
    }
}
