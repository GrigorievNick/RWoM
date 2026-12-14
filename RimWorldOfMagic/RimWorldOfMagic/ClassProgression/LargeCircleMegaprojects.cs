using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.Golems;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum ArcaneMegaprojectKind
    {
        LeylineBeacon = 0,
        GolemCoreOverclock = 1,
        PlanarExpedition = 2
    }

    public sealed class MapComponent_ArcaneMegaprojects : MapComponent
    {
        public int LeylineSurgeUntilTick;
        public int GolemOverclockUntilTick;

        public MapComponent_ArcaneMegaprojects(Map map) : base(map)
        {
        }

        public bool IsLeylineSurgeActive => (Find.TickManager?.TicksGame ?? 0) < LeylineSurgeUntilTick;
        public bool IsGolemOverclockActive => (Find.TickManager?.TicksGame ?? 0) < GolemOverclockUntilTick;

        public static bool HasActiveLeylineSurge(Map map)
            => map?.components != null && map.GetComponent<MapComponent_ArcaneMegaprojects>()?.IsLeylineSurgeActive == true;

        public static bool HasActiveGolemOverclock(Map map)
            => map?.components != null && map.GetComponent<MapComponent_ArcaneMegaprojects>()?.IsGolemOverclockActive == true;

        public override void MapComponentTick()
        {
            if (Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0) return;
            if (!IsGolemOverclockActive || map?.mapPawns?.AllPawnsSpawned == null) return;

            HediffDef overclockHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_GolemOverclockHD");
            if (overclockHd == null) return;

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i] is TMPawnGolem golem && golem.Faction?.IsPlayer == true && !golem.Dead
                    && golem.health?.hediffSet != null && !golem.health.hediffSet.HasHediff(overclockHd))
                {
                    golem.health.AddHediff(overclockHd);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref LeylineSurgeUntilTick, "leylineSurgeUntilTick", 0);
            Scribe_Values.Look(ref GolemOverclockUntilTick, "golemOverclockUntilTick", 0);
        }
    }

    public static class LargeCircleMegaprojects
    {
        private static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).ToString() : key.Translate().ToString();
            if (args != null && args.Length > 0)
            {
                try
                {
                    object[] raw = new object[args.Length];
                    for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                    return string.Format(fallback, raw);
                }
                catch { return fallback; }
            }
            return fallback;
        }

        public static void GetRequirements(ArcaneMegaprojectKind kind, out int magicyte, out string secondaryDefName, out int secondaryCount)
        {
            switch (kind)
            {
                case ArcaneMegaprojectKind.LeylineBeacon:
                    magicyte = 250;
                    secondaryDefName = "Gold";
                    secondaryCount = 15;
                    break;
                case ArcaneMegaprojectKind.GolemCoreOverclock:
                    magicyte = 200;
                    secondaryDefName = "TM_Arcalleum";
                    secondaryCount = 10;
                    break;
                default:
                    magicyte = 300;
                    secondaryDefName = "Jade";
                    secondaryCount = 20;
                    break;
            }
        }

        public static bool CanExecute(Pawn caster, Building_TMMagicCircleBase circle, ArcaneMegaprojectKind kind, out string failReason)
        {
            failReason = null;
            if (caster == null || caster.Dead || caster.Downed || circle == null || !circle.Spawned || circle.Map == null)
            {
                failReason = "Unavailable";
                return false;
            }
            CompAbilityUserMagic magic = caster.GetCompAbilityUserMagic();
            if (magic == null || !magic.IsMagicUser)
            {
                failReason = Tr("TM_Megaproject_NeedsMage", "requires a trained mage");
                return false;
            }

            GetRequirements(kind, out int magNeeded, out string secDefName, out int secNeeded);
            float costMult = Mathf.Clamp(1f - circle.MaterialCostModifier, 0.5f, 1f);
            int finalMag = Mathf.Max(50, Mathf.RoundToInt(magNeeded * costMult));
            int finalSec = Mathf.Max(1, Mathf.RoundToInt(secNeeded * costMult));

            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            ThingDef secDef = DefDatabase<ThingDef>.GetNamedSilentFail(secDefName);
            if (magDef == null || secDef == null)
            {
                failReason = "Missing resource defs";
                return false;
            }
            if (CountAvailableOnMap(circle.Map, magDef) < finalMag)
            {
                failReason = Tr("TM_Megaproject_MissingReagent", "needs {0}x {1}", finalMag, magDef.LabelCap);
                return false;
            }
            if (CountAvailableOnMap(circle.Map, secDef) < finalSec)
            {
                failReason = Tr("TM_Megaproject_MissingReagent", "needs {0}x {1}", finalSec, secDef.LabelCap);
                return false;
            }
            return true;
        }

        private static int CountAvailableOnMap(Map map, ThingDef def)
        {
            if (map?.listerThings == null || def == null) return 0;
            int total = 0;
            List<Thing> list = map.listerThings.ThingsOfDef(def);
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t == null || t.Destroyed || !t.Spawned) continue;
                    if ((t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden == true) continue;
                    total += t.stackCount;
                }
            }
            total += DLC.TM_MapStorageBridge.CountStoredInContainers(map, def);
            return total;
        }

        private static bool ConsumeFromMap(Map map, ThingDef def, int count)
        {
            if (CountAvailableOnMap(map, def) < count) return false;
            int rem = count;
            List<Thing> list = map.listerThings.ThingsOfDef(def)?.ToList();
            if (list != null)
            {
                for (int i = 0; i < list.Count && rem > 0; i++)
                {
                    Thing t = list[i];
                    if (t == null || t.Destroyed || !t.Spawned) continue;
                    if ((t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden == true) continue;
                    int take = Mathf.Min(rem, t.stackCount);
                    t.SplitOff(take).Destroy(DestroyMode.Vanish);
                    rem -= take;
                }
            }
            if (rem > 0)
            {
                rem -= DLC.TM_MapStorageBridge.ConsumeFromContainers(map, def, rem);
            }
            return rem <= 0;
        }

        public static bool TryExecuteMegaproject(Pawn caster, Building_TMMagicCircleBase circle, ArcaneMegaprojectKind kind)
        {
            if (!CanExecute(caster, circle, kind, out _)) return false;
            Map map = circle.Map;
            GetRequirements(kind, out int magNeeded, out string secDefName, out int secNeeded);
            float costMult = Mathf.Clamp(1f - circle.MaterialCostModifier, 0.5f, 1f);
            int finalMag = Mathf.Max(50, Mathf.RoundToInt(magNeeded * costMult));
            int finalSec = Mathf.Max(1, Mathf.RoundToInt(secNeeded * costMult));

            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            ThingDef secDef = DefDatabase<ThingDef>.GetNamedSilentFail(secDefName);
            if (!ConsumeFromMap(map, magDef, finalMag) || !ConsumeFromMap(map, secDef, finalSec))
                return false;

            int now = Find.TickManager?.TicksGame ?? 0;
            float durMult = 1f + circle.DurationModifier;
            var mapComp = map.components != null ? map.GetComponent<MapComponent_ArcaneMegaprojects>() : null;
            var localAether = AetherFlow.MapComponent_AetherFlow.For(map);
            var worldAether = AetherFlow.WorldComponent_AetherCurrents.Current;
            IntVec3 circleCenter = SafeResolveCircleCenter(circle, map);

            switch (kind)
            {
                case ArcaneMegaprojectKind.LeylineBeacon:
                    if (mapComp != null)
                        mapComp.LeylineSurgeUntilTick = Mathf.Max(mapComp.LeylineSurgeUntilTick, now) + Mathf.RoundToInt(GenDate.TicksPerDay * 5f * durMult);
                    localAether?.InjectAetherAt(circleCenter, 1.25f, AetherFlow.TMAetherImpurityRegistry.SlotAnimaGrace, 0.55f);
                    if (map.Tile.Valid)
                        worldAether?.InjectRegionalPerturbation(map.Tile, AetherFlow.AetherFrontKind.Surge, 0.95f, AetherFlow.TMAetherImpurityRegistry.SlotAnimaGrace, 0.45f, Mathf.RoundToInt(GenDate.TicksPerDay * 5f * durMult));
                    Messages.Message(Tr("TM_Megaproject_LeylineActivated", "Leyline Beacon ignited! All colony mages and fighters gain +30% energy regeneration and +20% XP for 5 days."),
                        circle, MessageTypeDefOf.PositiveEvent, false);
                    break;

                case ArcaneMegaprojectKind.GolemCoreOverclock:
                    if (mapComp != null)
                        mapComp.GolemOverclockUntilTick = Mathf.Max(mapComp.GolemOverclockUntilTick, now) + Mathf.RoundToInt(GenDate.TicksPerDay * 3f * durMult);
                    localAether?.TryConsumeAetherAt(circleCenter, 0.95f);
                    if (map.Tile.Valid)
                        worldAether?.InjectRegionalPerturbation(map.Tile, AetherFlow.AetherFrontKind.Drain, 0.60f, -1, 0f, Mathf.RoundToInt(GenDate.TicksPerDay * 2f * durMult));
                    int recharged = RechargeAllColonyGolems(map);
                    Messages.Message(Tr("TM_Megaproject_GolemOverclockActivated", "Golem Core Overclock complete! Recharged {0} colony golems to 100% and boosted golem speed for 3 days.", recharged),
                        circle, MessageTypeDefOf.PositiveEvent, false);
                    break;

                case ArcaneMegaprojectKind.PlanarExpedition:
                    SpawnPlanarExpeditionCache(map, circleCenter);
                    localAether?.InjectAetherAt(circleCenter, 0.65f, AetherFlow.TMAetherImpurityRegistry.SlotWildSurge, 0.70f);
                    if (map.Tile.Valid)
                        worldAether?.InjectRegionalPerturbation(map.Tile, AetherFlow.AetherFrontKind.ImpurityPlume, 0.80f, AetherFlow.TMAetherImpurityRegistry.SlotWildSurge, 0.65f, Mathf.RoundToInt(GenDate.TicksPerDay * 3f));
                    Messages.Message(Tr("TM_Megaproject_PlanarReturned", "Planar Expedition rift materialized arcane relics at the Magic Circle!"),
                        circle, MessageTypeDefOf.PositiveEvent, false);
                    break;
            }
            FleckMaker.ThrowLightningGlow(circle.DrawPos, map, 3f);
            return true;
        }

        private static IntVec3 SafeResolveCircleCenter(Building_TMMagicCircleBase circle, Map map)
        {
            if (circle == null) return IntVec3.Invalid;
            try
            {
                IntVec3 c = circle.GetCircleCenter;
                if (map != null && c.InBounds(map))
                    return c;
            }
            catch
            {
            }
            return circle.Position;
        }

        private static int RechargeAllColonyGolems(Map map)
        {
            int count = 0;
            if (map?.listerBuildings?.allBuildingsColonist != null)
            {
                foreach (Building b in map.listerBuildings.allBuildingsColonist)
                {
                    if (b is Building_TMGolemBase station && station.Energy != null)
                    {
                        station.Energy.AddEnergy(99999f);
                        count++;
                    }
                }
            }
            if (map?.mapPawns?.AllPawnsSpawned != null)
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (pawns[i] is TMPawnGolem golem && golem.Faction?.IsPlayer == true)
                    {
                        Need_GolemEnergy energy = golem.needs?.TryGetNeed<Need_GolemEnergy>();
                        if (energy != null) energy.CurLevel = energy.MaxLevel;
                        HediffDef overclockHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_GolemOverclockHD");
                        if (overclockHd != null && golem.health?.hediffSet != null && !golem.health.hediffSet.HasHediff(overclockHd))
                            golem.health.AddHediff(overclockHd);
                        count++;
                    }
                }
            }
            return count;
        }

        private static void SpawnPlanarExpeditionCache(Map map, IntVec3 center)
        {
            string[] possibleRelics =
            {
                "TM_ArcaneImplanter_Lesser",
                "TM_Arcalleum",
                "TM_Manaweave",
                "GemstoneOfInsight_Magic",
                "GemstoneOfInsight_Might",
                "TM_EStone_maxMP_major",
                "TM_EStone_mpRegenRate_major",
                "SpellOf_Meteor",
                "SpellOf_Blizzard",
                "SpellOf_Firestorm"
            };
            var validDefs = possibleRelics.Select(DefDatabase<ThingDef>.GetNamedSilentFail).Where(d => d != null).ToList();
            if (validDefs.Count == 0) return;

            for (int i = 0; i < 2; i++)
            {
                ThingDef chosen = validDefs.RandomElement();
                Thing reward = ThingMaker.MakeThing(chosen);
                reward.stackCount = chosen.defName == "TM_Arcalleum" || chosen.defName == "TM_Manaweave"
                    ? Rand.RangeInclusive(12, 24)
                    : 1;
                GenPlace.TryPlaceThing(reward, center, map, ThingPlaceMode.Near);
            }
        }

        public static IEnumerable<FloatMenuOption> Options(Pawn pawn, Building_TMMagicCircleBase circle)
        {
            if (pawn == null || circle == null || !circle.Spawned || circle.Faction != pawn.Faction)
                yield break;
            if (pawn.GetCompAbilityUserMagic()?.IsMagicUser != true)
                yield break;

            foreach (ArcaneMegaprojectKind kind in Enum.GetValues(typeof(ArcaneMegaprojectKind)))
            {
                ArcaneMegaprojectKind captured = kind;
                string titleKey = "TM_Megaproject_Option_" + kind;
                string fallback = kind switch
                {
                    ArcaneMegaprojectKind.LeylineBeacon => "Megaproject: Ignite Leyline Beacon (250 Magicyte + 15 Gold)",
                    ArcaneMegaprojectKind.GolemCoreOverclock => "Megaproject: Golem Core Overclock (200 Magicyte + 10 Arcalleum)",
                    _ => "Megaproject: Planar Rift Expedition (300 Magicyte + 20 Jade)"
                };
                string label = Tr(titleKey, fallback);
                if (CanExecute(pawn, circle, captured, out string fail))
                    yield return new FloatMenuOption(label, () => TM_SyncedCommands.ExecuteCircleMegaproject(pawn, circle, (int)captured));
                else
                    yield return new FloatMenuOption($"{label} ({fail})", null);
            }
        }
    }
}
