using AbilityUser;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class WeatherMageProgression
    {
        internal const string Id = "rwom.weather";
        internal const string ClearSkies = "TM_WeatherClearSkies";
        internal const string FertileRain = "TM_WeatherFertileRain";
        internal const string WarmFront = "TM_WeatherWarmFront";
        internal const string CoolFront = "TM_WeatherCoolFront";
        internal const string DisperseFallout = "TM_WeatherDisperseFallout";
        internal const string Aurora = "TM_WeatherAurora";
        internal const string SovereignSky = "TM_WeatherSovereignSky";
        internal static readonly string[] AbilityIds =
        {
            ClearSkies, FertileRain, WarmFront, CoolFront, DisperseFallout, Aurora, SovereignSky
        };

        internal static void RecordSuccess(DisciplineProgress path, string spell)
        {
            if (path?.ClassId != Id || path.Domain != DisciplineDomain.Magic) return;
            if (path.Stage != InitiationStage.Foundation && path.Stage != InitiationStage.Adept) return;
            bool foundation = path.Stage == InitiationStage.Foundation;
            string first = foundation ? ClearSkies : WarmFront;
            string second = foundation ? FertileRain : CoolFront;
            if (spell != first && spell != second) return;
            path.RecordCompletedTrial(spell);
            if (path.CompletedTrials.Contains(first) && path.CompletedTrials.Contains(second))
                path.RecordCompletedTrial(Id + (foundation ? ".foundation" : ".mastery"));
        }

        internal static DisciplineProgress PathFor(Pawn caster, PawnAbility ability)
        {
            var owner = SpiritRebirthCasting.SkillOwner(caster, ability);
            if (!ClassIdentity.TryGetState(owner, out var state)) return null;
            var path = state.Find(Id);
            int index = Array.IndexOf(AbilityIds, ability?.Def?.defName);
            if (path == null || path.Domain != DisciplineDomain.Magic || index < 0
                || path.Stage < (InitiationStage)(index / 2 + (int)InitiationStage.Foundation)
                || owner.GetCompAbilityUserMagic()?.ExistingMagicData?.MagicPowersWeather?.Any(p =>
                    p.learned && p.TMabilityDefs.Contains(ability.Def)) != true) return null;
            return path;
        }

        internal static bool IsWeatherMage(Pawn pawn)
        {
            if (pawn == null) return false;
            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                var path = state.Find(Id);
                if (path != null && path.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended)
                    return true;
            }
            var traitDef = DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage");
            return traitDef != null && pawn.story?.traits?.HasTrait(traitDef) == true;
        }

        internal static (int pwr, int eff, int ver) SkillRanks(Pawn owner, string spellId)
        {
            if (owner == null || string.IsNullOrEmpty(spellId)) return (0, 0, 0);
            var comp = owner.GetCompAbilityUserMagic();
            var data = comp?.ExistingMagicData;
            if (data == null) return (0, 0, 0);
            if (SpiritRebirthFormPolicy.IsEthereal(owner))
            {
                return (
                    Mathf.Clamp(SpiritRebirthRuntime.SavedRank(data, spellId + "_pwr"), 0, 3),
                    Mathf.Clamp(SpiritRebirthRuntime.SavedRank(data, spellId + "_eff"), 0, 3),
                    Mathf.Clamp(SpiritRebirthRuntime.SavedRank(data, spellId + "_ver"), 0, 3)
                );
            }
            var def = DefDatabase<TMAbilityDef>.GetNamedSilentFail(spellId);
            if (def == null) return (0, 0, 0);
            return (
                Mathf.Clamp(data.GetSkill_Power(def)?.level ?? 0, 0, 3),
                Mathf.Clamp(data.GetSkill_Efficiency(def)?.level ?? 0, 0, 3),
                Mathf.Clamp(data.GetSkill_Versatility(def)?.level ?? 0, 0, 3)
            );
        }

        internal static bool IsWeatherSpell(string id) => Array.IndexOf(AbilityIds, id) >= 0;

        internal static bool HasClassicAccess(Pawn caster, PawnAbility ability)
        {
            var owner = SpiritRebirthCasting.SkillOwner(caster, ability);
            if (owner == null || ClassIdentity.TryGetState(owner, out _)) return false;
            int index = Array.IndexOf(AbilityIds, ability?.Def?.defName);
            if (index < 0) return false;
            var wmTrait = TorannMagicDefOf.TM_WeatherMage ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage");
            bool hasWeather = wmTrait != null && owner.story?.traits?.HasTrait(wmTrait) == true;
            bool hasChaos = TorannMagicDefOf.ChaosMage != null && owner.story?.traits?.HasTrait(TorannMagicDefOf.ChaosMage) == true;
            if (!hasWeather && !hasChaos) return false;
            var data = owner.GetCompAbilityUserMagic()?.ExistingMagicData;
            if (data == null) return false;
            return data.MagicPowersWeather.Any(p => p.learned && p.TMabilityDefs.Contains(ability.Def))
                || (hasChaos && data.AllMagicPowersForChaosMage.Any(p => p.learned && p.TMabilityDefs.Contains(ability.Def)));
        }

        internal static bool AllowsCast(Pawn caster, PawnAbility ability)
        {
            var id = ability?.Def?.defName;
            if (!IsWeatherSpell(id)) return true;
            if (caster == null || (PathFor(caster, ability) == null && !HasClassicAccess(caster, ability))
                || ability.Pawn.GetCompAbilityUserMagic()?.Mana == null)
                return false;
            var owner = SpiritRebirthCasting.SkillOwner(caster, ability);
            return WeatherMageEffects.CanApply(caster.Map, id, owner);
        }
    }

    public sealed class Verb_WeatherMage : Verb_SpiritTargetable
    {
        protected override bool TryCastShot()
        {
            var path = WeatherMageProgression.PathFor(CasterPawn, Ability);
            bool classic = path == null && WeatherMageProgression.HasClassicAccess(CasterPawn, Ability);
            var owner = SpiritRebirthCasting.SkillOwner(CasterPawn, Ability);
            if ((path == null && !classic) || !(Ability is MagicAbility magic) || !magic.CanCastPowerCheck(AbilityContext.Player, out _)
                || !WeatherMageEffects.TryApply(CasterPawn.Map, Ability.Def.defName, owner, CasterPawn, out bool countTrial))
                return false;
            magic.PayForAttempt(CasterPawn);
            if (countTrial && path != null)
                WeatherMageProgression.RecordSuccess(path, Ability.Def.defName);
            return true;
        }
    }

    internal static class WeatherMageEffects
    {
        internal const int BaseDuration = 20000;
        internal const int SanctuaryBaseDuration = 40000;
        internal const string RainCondition = "TM_WeatherFertilityCondition";
        internal const string WarmCondition = "TM_WeatherWarmCondition";
        internal const string CoolCondition = "TM_WeatherCoolCondition";
        internal const string ArcaneAuroraCondition = "TM_WeatherArcaneAuroraCondition";
        internal const string SanctuaryCondition = "TM_WeatherSanctuaryCondition";

        private static WeatherDef cachedRainDef;
        private static GameConditionDef cachedFertilityConditionDef;

        internal static WeatherDef Rain => cachedRainDef ??= DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");
        private static GameConditionDef FertilityCondition => cachedFertilityConditionDef ??= DefDatabase<GameConditionDef>.GetNamedSilentFail(RainCondition);
        private static GameConditionDef Condition(string id) => id == RainCondition ? FertilityCondition : DefDatabase<GameConditionDef>.GetNamedSilentFail(id);
        internal static Texture2D DismissFrontIcon => TMAbilityIconTheme.GetUiTexture("UI/whirlwind", false) ?? BaseContent.BadTex;
        internal static Texture2D FrontIntensityIcon(bool isWarm)
            => DefDatabase<TMAbilityDef>.GetNamedSilentFail(isWarm ? WeatherMageProgression.WarmFront : WeatherMageProgression.CoolFront)?.uiIcon ?? DismissFrontIcon;

        internal static bool HasActiveCondition<T>(Map map) where T : GameCondition
        {
            var active = map?.GameConditionManager?.ActiveConditions;
            if (active == null) return false;
            for (int i = 0; i < active.Count; i++)
                if (active[i] is T) return true;
            return false;
        }

        internal static GameCondition_WeatherFront ActiveFront(Map map)
        {
            var active = map?.GameConditionManager?.ActiveConditions;
            if (active == null) return null;
            for (int i = 0; i < active.Count; i++)
                if (active[i] is GameCondition_WeatherFront front) return front;
            return null;
        }

        private static void NotifyPlayer(Pawn actor, Func<string> messageFactory, MessageTypeDef type)
        {
            if (actor == null || LanguageDatabase.activeLanguage == null || Current.ProgramState != ProgramState.Playing)
                return;
            Messages.Message(messageFactory(), actor, type, false);
        }

        internal static bool DismissActiveFront(Map map, Pawn actor = null)
        {
            var manager = map?.GameConditionManager;
            if (manager == null || ActiveFront(map) == null) return false;
            EndLocal<GameCondition_WeatherFront>(manager);
            NotifyPlayer(actor, () => "TM_WeatherFrontDismissed".Translate(actor.LabelShort), MessageTypeDefOf.NeutralEvent);
            return true;
        }

        internal static bool TuneActiveFront(Map map, int step, Pawn actor = null)
        {
            var front = ActiveFront(map);
            if (front == null) return false;
            front.SetIntensityStep(step);
            NotifyPlayer(actor, () => "TM_WeatherFrontTuned".Translate(
                actor.LabelShort,
                front.LabelCap,
                front.TemperatureOffset().ToString("+0.#;-0.#;0")), MessageTypeDefOf.NeutralEvent);
            return true;
        }

        internal static bool CanApply(Map map, string spell, Pawn owner = null)
        {
            var weather = map?.weatherManager?.curWeather;
            if (weather == null || map.generatorDef?.isUnderground == true || weather.defName == "Underground"
                || WeatherMageRules.IsMapInVacuum(map) || map.GameConditionManager == null)
                return false;

            var (pwr, _, ver) = WeatherMageProgression.SkillRanks(owner, spell);
            switch (spell)
            {
                case WeatherMageProgression.ClearSkies:
                    return WeatherMageRules.CanDisperseAtRank(weather, HasExternalWeather(map, false), pwr)
                        || HasActiveCondition<GameCondition_WeatherFertility>(map)
                        || HasActiveCondition<GameCondition_WeatherFront>(map);
                case WeatherMageProgression.FertileRain:
                    return Condition(RainCondition) != null && Rain is WeatherDef rain
                        && rain.temperatureRange.Includes(map.mapTemperature.OutdoorTemp)
                        && !HasExternalWeather(map, true);
                case WeatherMageProgression.WarmFront:
                case WeatherMageProgression.CoolFront:
                    return Condition(spell == WeatherMageProgression.WarmFront ? WarmCondition : CoolCondition) != null;
                case WeatherMageProgression.DisperseFallout:
                    return WeatherMageRules.CanShortenCondition(map, pwr, ver);
                case WeatherMageProgression.Aurora:
                    float maxSunGlow = 0.5f + 0.17f * ver;
                    return Condition("Aurora") is GameConditionDef aurora
                        && !IsConditionActiveSafe(map, aurora)
                        && (ver >= 3 || GenCelestial.CurCelestialSunGlow(map) <= maxSunGlow)
                        && !IsAlwaysDarkOutsideSafe(map);
                case WeatherMageProgression.SovereignSky:
                    return Condition(SanctuaryCondition) != null;
                default:
                    return false;
            }
        }

        private static bool IsConditionActiveSafe(Map map, GameConditionDef def)
        {
            if (map?.GameConditionManager == null || def == null) return false;
            if (Find.World?.GameConditionManager != null)
                return map.GameConditionManager.ConditionIsActive(def);
            return map.GameConditionManager.ActiveConditions != null
                && map.GameConditionManager.ActiveConditions.Any(c => c?.def == def);
        }

        private static bool IsAlwaysDarkOutsideSafe(Map map)
        {
            if (map?.GameConditionManager == null) return false;
            if (Find.World?.GameConditionManager != null)
                return map.GameConditionManager.IsAlwaysDarkOutside;
            return false;
        }

        internal static bool HasExternalWeather(Map map, bool rain)
        {
            var conditions = new List<GameCondition>();
            if (map?.info != null && Find.World?.GameConditionManager != null)
                map.GameConditionManager.GetAllGameConditionsAffectingMap(map, conditions);
            else if (map?.GameConditionManager?.ActiveConditions != null)
                conditions.AddRange(map.GameConditionManager.ActiveConditions);
            return conditions.Any(c => (!(c is GameCondition_WeatherFertility) && c.ForcedWeather() != null)
                || (rain && c.def.preventRain));
        }

        internal static int ExtendedRainOrAuroraDuration(int effRank)
            => BaseDuration + (effRank == 1 ? 7500 : effRank == 2 ? 15000 : effRank >= 3 ? 25000 : 0);

        internal static int ExtendedFrontDuration(int effRank)
            => BaseDuration + 10000 * Mathf.Clamp(effRank, 0, 3);

        internal static bool TryApply(Map map, string spell)
            => TryApply(map, spell, null, null, out _);

        internal static bool TryApply(Map map, string spell, Pawn owner, Pawn casterBody, out bool countTrial)
        {
            countTrial = true;
            if (!CanApply(map, spell, owner)) return false;
            var manager = map.GameConditionManager;
            var (pwr, eff, ver) = WeatherMageProgression.SkillRanks(owner, spell);
            Faction fac = casterBody?.Faction ?? owner?.Faction;

            switch (spell)
            {
                case WeatherMageProgression.ClearSkies:
                    EndLocal<GameCondition_WeatherFertility>(manager);
                    EndLocal<GameCondition_WeatherFront>(manager);
                    if (!HasExternalWeather(map, false) && map.weatherManager.curWeather != WeatherDefOf.Clear)
                        map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                    if (ver > 0)
                    {
                        map.weatherDecider?.DisableRainFor(ver * 15000);
                        ClearNearbyGas(map, casterBody?.Position ?? IntVec3.Invalid, 6f + 6f * ver);
                    }
                    if (pwr > 0)
                        ApplyTailwindBuff(map, fac, pwr);
                    EmitWeatherFrontOrAuroraCastVfx(map, casterBody ?? owner, spell, pwr, ver);
                    return true;

                case WeatherMageProgression.FertileRain:
                    EndLocal<GameCondition_WeatherFertility>(manager);
                    var rainCond = (GameCondition_WeatherFertility)GameConditionMaker.MakeCondition(
                        Condition(RainCondition), ExtendedRainOrAuroraDuration(eff));
                    rainCond.powerRank = pwr;
                    rainCond.efficiencyRank = eff;
                    rainCond.versatilityRank = ver;
                    rainCond.casterFaction = fac;
                    manager.RegisterCondition(rainCond);
                    map.weatherDecider?.DisableRainFor(0);
                    map.weatherManager.TransitionTo(Rain);
                    if (map?.info != null && map.flecks != null)
                    {
                        Pawn rainActor = casterBody ?? owner;
                        Vector3 rainOrigin = (rainActor != null && rainActor.Spawned && rainActor.Map == map)
                            ? Visuals.TM_GpuSkillVfxDirector.SafeDrawPos(rainActor)
                            : Visuals.TM_GpuSkillVfxDirector.SafeMapCenter(map);
                        Visuals.TM_GpuSkillVfxDirector.SpawnFertileRainCanopyVfx(map, rainOrigin, pwr, ver, ambientPatchOnly: false);
                    }
                    DLC.DeepDlcExpansions.CleanseBiotechPollutionCells(map, map.pollutionGrid?.AllPollutableCells, 12 + 8 * ver);
                    DLC.TM_EcosystemHooks.NotifyWaterOrRainMagic(map, casterBody ?? owner, casterBody?.Position ?? IntVec3.Invalid, 999f);
                    return true;

                case WeatherMageProgression.WarmFront:
                case WeatherMageProgression.CoolFront:
                    string targetDefName = spell == WeatherMageProgression.WarmFront ? WarmCondition : CoolCondition;
                    var existingFront = ActiveFront(map);
                    // Recasting the same active front toggles it back to neutral (0 C)
                    if (existingFront != null && existingFront.def?.defName == targetDefName && existingFront.TicksPassed > 30)
                    {
                        countTrial = false;
                        DismissActiveFront(map, casterBody ?? owner);
                        return true;
                    }
                    EndLocal<GameCondition_WeatherFront>(manager);
                    var frontCond = (GameCondition_WeatherFront)GameConditionMaker.MakeCondition(
                        Condition(targetDefName), ExtendedFrontDuration(eff));
                    frontCond.powerRank = pwr;
                    frontCond.efficiencyRank = eff;
                    frontCond.versatilityRank = ver;
                    frontCond.casterFaction = fac;
                    manager.RegisterCondition(frontCond);
                    EmitWeatherFrontOrAuroraCastVfx(map, casterBody ?? owner, spell, pwr, ver);
                    return true;

                case WeatherMageProgression.DisperseFallout:
                    bool shortened = WeatherMageRules.TryShortenCondition(map, pwr, ver);
                    if (shortened)
                        EmitWeatherFrontOrAuroraCastVfx(map, casterBody ?? owner, spell, pwr, ver);
                    return shortened;

                case WeatherMageProgression.Aurora:
                    int auroraDur = ExtendedRainOrAuroraDuration(eff);
                    manager.RegisterCondition(GameConditionMaker.MakeCondition(Condition("Aurora"), auroraDur));
                    EndLocal<GameCondition_WeatherArcaneAurora>(manager);
                    if (Condition(ArcaneAuroraCondition) is GameConditionDef arcaneDef && (pwr > 0 || ver >= 2))
                    {
                        var arcaneCond = (GameCondition_WeatherArcaneAurora)GameConditionMaker.MakeCondition(arcaneDef, auroraDur);
                        arcaneCond.powerRank = pwr;
                        arcaneCond.efficiencyRank = eff;
                        arcaneCond.versatilityRank = ver;
                        arcaneCond.casterFaction = fac;
                        manager.RegisterCondition(arcaneCond);
                    }
                    EmitWeatherFrontOrAuroraCastVfx(map, casterBody ?? owner, spell, pwr, ver);
                    return true;

                case WeatherMageProgression.SovereignSky:
                    int endedCount = 0;
                    int maxPurge = ver >= 3 ? 2 : 1;
                    for (int k = 0; k < maxPurge; k++)
                    {
                        var adverse = WeatherMageRules.FindDispersibleCondition(map, pwr, ver, sovereign: true);
                        if (adverse == null) break;
                        string endedLabel = adverse.LabelCap;
                        adverse.End();
                        endedCount++;
                        NotifyPlayer(casterBody, () => "TM_WeatherSovereignPurged".Translate(casterBody.LabelShort, endedLabel), MessageTypeDefOf.PositiveEvent);
                    }
                    if (!HasExternalWeather(map, false) && WeatherMageRules.CanDisperseAtRank(map.weatherManager.curWeather, false, 3))
                        map.weatherManager.TransitionTo(WeatherDefOf.Clear);

                    EndLocal<GameCondition_WeatherSanctuary>(manager);
                    var sanctCond = (GameCondition_WeatherSanctuary)GameConditionMaker.MakeCondition(
                        Condition(SanctuaryCondition), SanctuaryBaseDuration + 15000 * eff);
                    sanctCond.powerRank = pwr;
                    sanctCond.efficiencyRank = eff;
                    sanctCond.versatilityRank = ver;
                    sanctCond.casterFaction = fac;
                    manager.RegisterCondition(sanctCond);
                    EmitWeatherFrontOrAuroraCastVfx(map, casterBody ?? owner, WeatherMageProgression.ClearSkies, pwr, ver);
                    if (endedCount == 0)
                        NotifyPlayer(casterBody, () => "TM_WeatherSovereignActivated".Translate(casterBody.LabelShort), MessageTypeDefOf.PositiveEvent);
                    return true;

                default:
                    return false;
            }
        }

        internal static void EmitWeatherFrontOrAuroraCastVfx(Map map, Pawn actor, string spell, int pwr, int ver)
        {
            if (map?.info == null || map.flecks == null || !Visuals.TM_WaylithShaderEngine.UseGpuShaders) return;
            Vector3 center = (actor != null && actor.Spawned && actor.Map == map)
                ? Visuals.TM_GpuSkillVfxDirector.SafeDrawPos(actor)
                : Visuals.TM_GpuSkillVfxDirector.SafeMapCenter(map);
            float r = Mathf.Clamp(7.4f + 0.55f * ver + 0.35f * pwr, 7.0f, 10.6f);
            bool isAurora = spell == WeatherMageProgression.Aurora;
            Color prim;
            Color glow;
            if (isAurora)
            {
                prim = new Color(0.18f, 0.92f, 0.68f);
                glow = new Color(0.68f, 0.42f, 1.00f);
            }
            else if (spell == WeatherMageProgression.WarmFront)
            {
                prim = new Color(1.00f, 0.62f, 0.22f);
                glow = new Color(1.00f, 0.88f, 0.46f);
            }
            else if (spell == WeatherMageProgression.CoolFront)
            {
                prim = new Color(0.34f, 0.78f, 1.00f);
                glow = new Color(0.84f, 0.96f, 1.00f);
            }
            else
            {
                prim = new Color(0.56f, 0.88f, 1.00f);
                glow = new Color(1.00f, 0.95f, 0.68f);
            }

            Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                map, center, r, 3.80f, Visuals.TM_VisualSchool.Nature, prim, glow,
                alphaScale: 1.05f, useLosOcclusion: false,
                impactMode: Visuals.TM_GpuImpactMode.AuroraSkyCurtain,
                dirDeg: isAurora ? 0f : 35f, symmetry: 6f, twist: isAurora ? 1.25f : -1.35f);
        }

        internal static RoofDef GetRoofSafe(IntVec3 pos, Map map)
        {
            if (map?.info == null || map.roofGrid == null || !pos.IsValid || !pos.InBounds(map))
                return null;
            return pos.GetRoof(map);
        }

        internal static bool IsRoofedSafe(IntVec3 pos, Map map) => GetRoofSafe(pos, map) != null;

        private static void ClearNearbyGas(Map map, IntVec3 center, float radius)
        {
            if (map?.info == null || map.thingGrid == null || !center.IsValid || !center.InBounds(map)) return;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                var things = cell.GetThingList(map);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    if (things[i] is Gas gas && !gas.Destroyed)
                        gas.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static void ApplyTailwindBuff(Map map, Faction casterFaction, int pwrRank)
        {
            var hdDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherTailwindHD");
            if (hdDef == null || map?.mapPawns?.AllPawnsSpawned == null) return;
            float sev = pwrRank == 1 ? 0.25f : (pwrRank == 2 ? 0.55f : 0.85f);
            int ticks = 10000 + 5000 * pwrRank;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || IsRoofedSafe(p.Position, map)) continue;
                if (casterFaction != null && p.Faction != casterFaction && p.HostileTo(casterFaction)) continue;
                if (p.Faction == null && !p.IsColonist) continue;
                ApplyTimedStageHediff(p, hdDef, sev, ticks);
            }
        }

        internal static void ApplyTimedStageHediff(Pawn pawn, HediffDef def, float severity, int disappearTicks)
        {
            if (pawn?.health?.hediffSet == null || def == null) return;
            Hediff hd = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            if (hd == null) return;
            hd.Severity = severity;
            var disappears = hd.TryGetComp<HediffComp_Disappears>();
            if (disappears != null && disappears.ticksToDisappear < disappearTicks)
                disappears.ticksToDisappear = disappearTicks;
        }

        internal static void EndLocal<T>(GameConditionManager manager) where T : GameCondition
        {
            for (int i = manager.ActiveConditions.Count - 1; i >= 0; i--)
                if (manager.ActiveConditions[i] is T condition) condition.End();
        }

        internal static float PlantGrowthMultiplier(Plant plant)
        {
            var map = plant?.Map;
            var manager = map?.GameConditionManager;
            if (manager == null || manager.ActiveConditions.Count == 0 || IsRoofedSafe(plant.Position, map))
                return 1f;

            float mult = 1f;
            var currentWeather = map.weatherManager?.curWeather;
            for (int i = 0; i < manager.ActiveConditions.Count; i++)
            {
                var cond = manager.ActiveConditions[i];
                if (cond is GameCondition_WeatherFertility fert && currentWeather != null && currentWeather == Rain)
                {
                    mult = Mathf.Max(mult, fert.GrowthMultiplier);
                }
                else if (cond is GameCondition_WeatherSanctuary sanct)
                {
                    mult = Mathf.Max(mult, sanct.GrowthMultiplier);
                }
            }
            return mult;
        }

        internal static bool FertilityApplies(Plant plant)
            => PlantGrowthMultiplier(plant) > 1.001f;

        internal static void PurgeUnroofedBlightAndFire(Map map, float blightDamage, bool dampenFire)
        {
            if (map?.listerThings == null) return;
            var blights = map.listerThings.ThingsOfDef(ThingDefOf.Blight);
            if (blights != null && blights.Count > 0)
            {
                for (int i = blights.Count - 1; i >= 0; i--)
                {
                    if (!(blights[i] is Blight blight) || blight.Destroyed || IsRoofedSafe(blight.Position, map))
                        continue;
                    blight.Severity -= blightDamage;
                    if (blight.Severity <= 0.01f)
                        blight.Destroy(DestroyMode.Vanish);
                }
            }
            if (dampenFire)
            {
                var fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire);
                if (fires != null && fires.Count > 0)
                {
                    for (int i = fires.Count - 1; i >= 0; i--)
                    {
                        if (!(fires[i] is Fire fire) || fire.Destroyed || IsRoofedSafe(fire.Position, map))
                            continue;
                        fire.fireSize -= 0.25f;
                        if (fire.fireSize <= 0.05f)
                            fire.Destroy(DestroyMode.Vanish);
                    }
                }
            }
        }

        internal static void UpdateSkyResonance(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || pawn.Dead) return;
            var resDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherSkyResonanceHD");
            if (resDef == null) return;

            if (!WeatherMageProgression.IsWeatherMage(pawn) || !pawn.Spawned || pawn.Map == null)
            {
                var old = pawn.health.hediffSet.GetFirstHediffOfDef(resDef);
                if (old != null) pawn.health.RemoveHediff(old);
                return;
            }

            Map map = pawn.Map;
            RoofDef roof = GetRoofSafe(pawn.Position, map);
            var weather = map.weatherManager?.curWeather;
            bool undergroundOrMountain = map.generatorDef?.isUnderground == true
                || weather?.defName == "Underground"
                || roof?.isThickRoof == true;

            float targetSev;
            if (undergroundOrMountain)
            {
                targetSev = 0.20f;
            }
            else if (roof == null && IsActiveResonantSky(map, weather))
            {
                targetSev = 0.85f;
            }
            else
            {
                targetSev = 0.50f;
            }

            Hediff hd = pawn.health.hediffSet.GetFirstHediffOfDef(resDef) ?? pawn.health.AddHediff(resDef);
            if (hd != null && Mathf.Abs(hd.Severity - targetSev) > 0.02f)
                hd.Severity = targetSev;
        }

        private static bool IsActiveResonantSky(Map map, WeatherDef weather)
        {
            if (weather != null && (weather.rainRate > 0.01f || weather.snowRate > 0.01f || weather.windSpeedFactor > 1.15f))
                return true;
            var active = map?.GameConditionManager?.ActiveConditions;
            if (active == null) return false;
            for (int i = 0; i < active.Count; i++)
            {
                var c = active[i];
                if (c is GameCondition_WeatherFertility
                    || c is GameCondition_WeatherFront
                    || c is GameCondition_WeatherArcaneAurora
                    || c is GameCondition_WeatherSanctuary
                    || c?.def?.defName == "Aurora")
                    return true;
            }
            return false;
        }

        internal static void ApplyMagicAttributeBonuses(Pawn pawn, ref float mpRegenBonus, ref float xpGainBonus)
        {
            if (pawn == null || pawn.Dead) return;
            Map map = pawn.MapHeld;
            if (WeatherMageProgression.IsWeatherMage(pawn) && pawn.Spawned && map != null)
            {
                RoofDef roof = GetRoofSafe(pawn.Position, map);
                var weather = map.weatherManager?.curWeather;
                if (map.generatorDef?.isUnderground == true || weather?.defName == "Underground" || roof?.isThickRoof == true)
                    mpRegenBonus -= 0.10f;
                else if (roof == null && IsActiveResonantSky(map, weather))
                    mpRegenBonus += 0.20f;
            }

            var active = map?.GameConditionManager?.ActiveConditions;
            if (active == null || active.Count == 0) return;
            for (int i = 0; i < active.Count; i++)
            {
                var c = active[i];
                if (c is GameCondition_WeatherArcaneAurora aurora && aurora.powerRank > 0)
                {
                    if (aurora.casterFaction == null || pawn.Faction == aurora.casterFaction || !pawn.HostileTo(aurora.casterFaction))
                    {
                        mpRegenBonus += aurora.ManaRegenBonus;
                        xpGainBonus += aurora.XpGainBonus;
                    }
                }
                else if (c is GameCondition_WeatherSanctuary sanct)
                {
                    if (sanct.casterFaction == null || pawn.Faction == sanct.casterFaction || !pawn.HostileTo(sanct.casterFaction))
                    {
                        mpRegenBonus += sanct.ManaRegenBonus;
                        xpGainBonus += sanct.XpGainBonus;
                    }
                }
            }
        }
    }

    public sealed class GameCondition_WeatherFertility : GameCondition
    {
        public int powerRank;
        public int efficiencyRank;
        public int versatilityRank;
        public Faction casterFaction;

        public float GrowthMultiplier => 1.2f + 0.1f * Mathf.Clamp(powerRank, 0, 3);

        public override WeatherDef ForcedWeather()
            => gameConditionManager?.ownerMap is Map map && !WeatherMageEffects.HasExternalWeather(map, true)
                ? WeatherMageEffects.Rain : null;

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (Find.TickManager == null || !(gameConditionManager?.ownerMap is Map map))
                return;

            int ticks = Find.TickManager.TicksGame;
            // Ambient magical raindrop streaks, puddle ripples & rising fertility spores across visible unroofed terrain (zero Verse.Rand usage!)
            if (ticks % 42 == 0
                && Current.ProgramState == ProgramState.Playing
                && Visuals.TM_WaylithShaderEngine.UseGpuShaders
                && Find.CurrentMap == map
                && Find.CameraDriver != null)
            {
                CellRect view = Find.CameraDriver.CurrentViewRect;
                view.ClipInsideMap(map);
                if (view.Width > 2 && view.Height > 2)
                {
                    uint h = (uint)(ticks * 747796405) ^ (uint)(map.uniqueID * 2891336453u);
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        h = (h ^ (h >> 15)) * 2246822519u;
                        int cx = view.minX + (int)(h % (uint)view.Width);
                        int cz = view.minZ + (int)((h >> 16) % (uint)view.Height);
                        IntVec3 c = new IntVec3(cx, 0, cz);
                        if (!c.InBounds(map) || c.Fogged(map) || WeatherMageEffects.IsRoofedSafe(c, map))
                            continue;
                        if (attempt < 2 && c.GetPlant(map) == null)
                            continue;
                        Visuals.TM_GpuSkillVfxDirector.SpawnFertileRainCanopyVfx(map, c.ToVector3Shifted(), powerRank, versatilityRank, ambientPatchOnly: true);
                        break;
                    }
                }
            }

            if (versatilityRank <= 0 || ticks % 250 != 0)
                return;

            var harvestDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherRainHarvestHD");
            if (harvestDef != null && map.mapPawns?.AllPawnsSpawned != null)
            {
                float sev = versatilityRank == 1 ? 0.25f : (versatilityRank == 2 ? 0.55f : 0.85f);
                var pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead || !p.Spawned || p.RaceProps?.Humanlike != true || WeatherMageEffects.IsRoofedSafe(p.Position, map)) continue;
                    if (casterFaction != null && p.Faction != casterFaction && p.HostileTo(casterFaction)) continue;
                    WeatherMageEffects.ApplyTimedStageHediff(p, harvestDef, sev, 600);
                }
            }

            if (versatilityRank >= 2)
                WeatherMageEffects.PurgeUnroofedBlightAndFire(map, 0.34f * versatilityRank, versatilityRank >= 3);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref powerRank, "powerRank", 0);
            Scribe_Values.Look(ref efficiencyRank, "efficiencyRank", 0);
            Scribe_Values.Look(ref versatilityRank, "versatilityRank", 0);
            Scribe_References.Look(ref casterFaction, "casterFaction");
        }
    }

    public sealed class GameCondition_WeatherFront : GameCondition
    {
        [ThreadStatic]
        private static bool evaluatingOffset;

        public int powerRank;
        public int efficiencyRank;
        public int versatilityRank;
        public int selectedStep = -1;
        public Faction casterFaction;

        public bool IsWarm => def?.defName == "TM_WeatherWarmCondition";
        public int MaxStep => 1 + Mathf.Clamp(powerRank, 0, 3);
        public int EffectiveStep => selectedStep < 0 ? MaxStep : Mathf.Clamp(selectedStep, 0, MaxStep);

        public void SetIntensityStep(int step) => selectedStep = Mathf.Clamp(step, 0, MaxStep);

        public bool HasOpposingExtremeCondition()
        {
            if (evaluatingOffset || !(gameConditionManager?.ownerMap is Map map) || map.GameConditionManager == null)
                return false;

            evaluatingOffset = true;
            try
            {
                string opposing = IsWarm ? "ColdSnap" : "HeatWave";
                var conditions = new List<GameCondition>();
                if (map.info != null && Find.World?.GameConditionManager != null)
                    map.GameConditionManager.GetAllGameConditionsAffectingMap(map, conditions);
                else if (map.GameConditionManager.ActiveConditions != null)
                    conditions.AddRange(map.GameConditionManager.ActiveConditions);

                for (int i = 0; i < conditions.Count; i++)
                {
                    var c = conditions[i];
                    if (c == null || ReferenceEquals(c, this) || c is GameCondition_WeatherFront || c is GameCondition_WeatherSanctuary)
                        continue;
                    if (c.def?.defName == opposing)
                        return true;
                    float extOffset = c.TemperatureOffset();
                    if (IsWarm ? extOffset <= -4f : extOffset >= 4f)
                        return true;
                }
                return false;
            }
            finally
            {
                evaluatingOffset = false;
            }
        }

        public float OffsetForStep(int step)
        {
            int clamped = Mathf.Clamp(step, 0, MaxStep);
            float magnitude = 4f * (clamped + 1);
            int activePower = Mathf.Max(0, clamped - 1);
            if (activePower > 0 && HasOpposingExtremeCondition())
            {
                magnitude += 2f * activePower;
            }
            return IsWarm ? magnitude : -magnitude;
        }

        public override float TemperatureOffset() => OffsetForStep(EffectiveStep);

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (versatilityRank <= 0 || Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0)
                return;
            if (!(gameConditionManager?.ownerMap is Map map) || map.mapPawns?.AllPawnsSpawned == null) return;

            float sev = versatilityRank == 1 ? 0.25f : (versatilityRank == 2 ? 0.55f : 0.85f);
            Faction refFac = casterFaction ?? Faction.OfPlayerSilentFail;
            var warmDef = IsWarm ? DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherWarmBreezeHD") : null;
            var headwindDef = !IsWarm ? DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherHeadwindHD") : null;

            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || WeatherMageEffects.IsRoofedSafe(p.Position, map)) continue;
                bool hostile = refFac != null && p.HostileTo(refFac);
                if (IsWarm && !hostile && warmDef != null && (p.Faction == refFac || p.IsColonist))
                {
                    WeatherMageEffects.ApplyTimedStageHediff(p, warmDef, sev, 600);
                }
                else if (!IsWarm && hostile && headwindDef != null)
                {
                    WeatherMageEffects.ApplyTimedStageHediff(p, headwindDef, sev, 600);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref powerRank, "powerRank", 0);
            Scribe_Values.Look(ref efficiencyRank, "efficiencyRank", 0);
            Scribe_Values.Look(ref versatilityRank, "versatilityRank", 0);
            Scribe_Values.Look(ref selectedStep, "selectedStep", -1);
            Scribe_References.Look(ref casterFaction, "casterFaction");
        }
    }

    public sealed class GameCondition_WeatherArcaneAurora : GameCondition
    {
        public int powerRank;
        public int efficiencyRank;
        public int versatilityRank;
        public Faction casterFaction;

        public float ManaRegenBonus => 0.15f * Mathf.Clamp(powerRank, 0, 3);
        public float XpGainBonus => 0.10f * Mathf.Clamp(powerRank, 0, 3);

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (Find.TickManager != null
                && Find.TickManager.TicksGame % 95 == 0
                && gameConditionManager?.ownerMap is Map visMap
                && Find.CurrentMap == visMap
                && Find.CameraDriver != null
                && Visuals.TM_WaylithShaderEngine.UseGpuShaders)
            {
                CellRect view = Find.CameraDriver.CurrentViewRect;
                view.ClipInsideMap(visMap);
                if (!view.IsEmpty)
                {
                    uint h = (uint)(Find.TickManager.TicksGame * 2654435761u);
                    IntVec3 c = new IntVec3(
                        view.minX + (int)(h % (uint)Mathf.Max(1, view.Width)),
                        0,
                        view.minZ + (int)((h >> 12) % (uint)Mathf.Max(1, view.Height)));
                    if (c.InBounds(visMap) && !c.Fogged(visMap) && !WeatherMageEffects.IsRoofedSafe(c, visMap))
                    {
                        Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                            visMap, c.ToVector3Shifted(), 4.2f, 2.85f, Visuals.TM_VisualSchool.Nature,
                            new Color(0.18f, 0.92f, 0.68f), new Color(0.68f, 0.42f, 1.00f),
                            alphaScale: 0.86f, useLosOcclusion: false,
                            impactMode: Visuals.TM_GpuImpactMode.AuroraSkyCurtain,
                            dirDeg: 0f, symmetry: 6f, twist: 1.25f);
                    }
                }
            }
            if (versatilityRank < 2 || Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0)
                return;
            if (!(gameConditionManager?.ownerMap is Map map) || map.mapPawns?.AllPawnsSpawned == null) return;

            float sev = versatilityRank == 2 ? 0.4f : 0.8f;
            Faction refFac = casterFaction ?? Faction.OfPlayerSilentFail;
            var boonDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherAuroraBoonHD");
            var glareDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WeatherAuroraGlareHD");
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned) continue;
                bool hostile = refFac != null && p.HostileTo(refFac);
                if (!hostile && boonDef != null && (p.Faction == refFac || p.IsColonist))
                {
                    WeatherMageEffects.ApplyTimedStageHediff(p, boonDef, sev, 600);
                }
                else if (hostile && glareDef != null && !WeatherMageEffects.IsRoofedSafe(p.Position, map))
                {
                    WeatherMageEffects.ApplyTimedStageHediff(p, glareDef, sev, 600);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref powerRank, "powerRank", 0);
            Scribe_Values.Look(ref efficiencyRank, "efficiencyRank", 0);
            Scribe_Values.Look(ref versatilityRank, "versatilityRank", 0);
            Scribe_References.Look(ref casterFaction, "casterFaction");
        }
    }

    public sealed class GameCondition_WeatherSanctuary : GameCondition
    {
        public int powerRank;
        public int efficiencyRank;
        public int versatilityRank;
        public Faction casterFaction;

        public float GrowthMultiplier => 1.25f + 0.05f * Mathf.Clamp(powerRank, 0, 3);
        public float ManaRegenBonus => 0.25f + 0.05f * Mathf.Clamp(powerRank, 0, 3);
        public float XpGainBonus => 0.15f + 0.05f * Mathf.Clamp(versatilityRank, 0, 3);

        [ThreadStatic]
        private static bool evaluatingSanctuaryOffset;

        private static float SafeSeasonalTemperature(Map map)
        {
            if (map == null) return 21f;
            if (map.Biome != null && map.Biome.constantOutdoorTemperature.HasValue)
                return map.Biome.constantOutdoorTemperature.Value;
            if (map.IsPocketMap && map.generatorDef?.pocketMapProperties != null)
                return map.generatorDef.pocketMapProperties.temperature;
            if (map.info != null && Find.WorldGrid != null && map.Tile.Valid)
            {
                RimWorld.Planet.Tile tileObj = Find.WorldGrid[map.Tile];
                if (tileObj == null) return 21f;
                int absTick = Find.TickManager?.TicksAbs ?? 1;
                if (absTick == 0) absTick = 1;
                return tileObj.temperature + GenTemperature.OffsetFromSeasonCycle(absTick, map.Tile);
            }
            return 21f;
        }

        public override float TemperatureOffset()
        {
            if (evaluatingSanctuaryOffset) return 0f;
            if (!(gameConditionManager?.ownerMap is Map map) || map.mapTemperature == null)
                return 0f;
            evaluatingSanctuaryOffset = true;
            try
            {
                float maxStabilize = 6f + 3f * Mathf.Clamp(powerRank, 0, 3);
                float baselineTemp = SafeSeasonalTemperature(map);
                var conditions = new List<GameCondition>();
                if (map.info != null && Find.World?.GameConditionManager != null && map.GameConditionManager != null)
                    map.GameConditionManager.GetAllGameConditionsAffectingMap(map, conditions);
                else if (map.GameConditionManager?.ActiveConditions != null)
                    conditions.AddRange(map.GameConditionManager.ActiveConditions);
                for (int i = 0; i < conditions.Count; i++)
                {
                    var cond = conditions[i];
                    if (cond != null && !ReferenceEquals(cond, this) && !(cond is GameCondition_WeatherSanctuary))
                        baselineTemp += cond.TemperatureOffset();
                }
                return Mathf.Clamp(21f - baselineTemp, -maxStabilize, maxStabilize);
            }
            finally
            {
                evaluatingSanctuaryOffset = false;
            }
        }

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (Find.TickManager == null || Find.TickManager.TicksGame % 250 != 0) return;
            if (gameConditionManager?.ownerMap is Map map)
                WeatherMageEffects.PurgeUnroofedBlightAndFire(map, 0.5f + 0.25f * versatilityRank, true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref powerRank, "powerRank", 0);
            Scribe_Values.Look(ref efficiencyRank, "efficiencyRank", 0);
            Scribe_Values.Look(ref versatilityRank, "versatilityRank", 0);
            Scribe_References.Look(ref casterFaction, "casterFaction");
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRate), MethodType.Getter)]
    internal static class FertileRainGrowthPatch
    {
        private static void Postfix(Plant __instance, ref float __result)
        {
            if (__result > 0f)
            {
                float mult = WeatherMageEffects.PlantGrowthMultiplier(__instance);
                if (mult > 1f) __result *= mult;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class WeatherFrontGizmoPatch
    {
        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || __instance.Dead || !__instance.Spawned || __instance.Faction?.IsPlayer != true)
                return;
            if (!WeatherMageProgression.IsWeatherMage(__instance)) return;
            var front = WeatherMageEffects.ActiveFront(__instance.Map);
            if (front == null) return;
            __result = AppendDismissFront(__instance, front, __result);
        }

        private static IEnumerable<Gizmo> AppendDismissFront(Pawn pawn, GameCondition_WeatherFront front, IEnumerable<Gizmo> gizmos)
        {
            foreach (var g in gizmos) yield return g;
            string currentOffset = front.TemperatureOffset().ToString("+0.#;-0.#;0");
            yield return new Command_Action
            {
                defaultLabel = "TM_WeatherFrontIntensityLabel".Translate(currentOffset),
                defaultDesc = "TM_WeatherFrontIntensityDesc".Translate(front.LabelCap, currentOffset),
                icon = WeatherMageEffects.FrontIntensityIcon(front.IsWarm),
                action = () =>
                {
                    var options = new List<FloatMenuOption>();
                    int activeStep = front.EffectiveStep;
                    for (int step = 0; step <= front.MaxStep; step++)
                    {
                        int captured = step;
                        string tierLabel = ("TM_WeatherFrontTier_" + Mathf.Clamp(captured, 0, 4)).Translate();
                        string stepOffset = front.OffsetForStep(captured).ToString("+0.#;-0.#;0");
                        string optionText = $"{tierLabel} ({stepOffset} °C)" + (captured == activeStep ? " ✓" : "");
                        options.Add(new FloatMenuOption(optionText, () => TM_SyncedCommands.TuneWeatherFront(pawn, captured)));
                    }
                    if (options.Count > 0)
                        Find.WindowStack?.Add(new FloatMenu(options));
                }
            };
            yield return new Command_Action
            {
                defaultLabel = "TM_WeatherDismissFrontLabel".Translate(),
                defaultDesc = "TM_WeatherDismissFrontDesc".Translate(front.LabelCap, currentOffset),
                icon = WeatherMageEffects.DismissFrontIcon,
                action = () => TM_SyncedCommands.DismissWeatherFront(pawn)
            };
        }
    }

    public sealed class CompUseEffect_WeatherBook : CompUseEffect
    {
        private bool ClassicEligible(Pawn pawn)
        {
            if (ClassProgressionFeature.Enabled || pawn?.story?.traits == null || ManaAllergy.HasManaAllergy(pawn))
                return false;
            if (ClassIdentity.StoredComponent(pawn)?.State != null)
                return false;
            var profile = ClassIdentity.Profile(WeatherMageProgression.Id);
            var wmTrait = TorannMagicDefOf.TM_WeatherMage ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage");
            if (profile == null || wmTrait == null) return false;

            if (parent.def == profile.foundationBook || parent.def == profile.adeptBook)
            {
                if (pawn.story.traits.HasTrait(wmTrait)) return false;
                return TorannMagicDefOf.TM_Gifted != null && pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted);
            }
            if (parent.def == profile.masterBook)
            {
                bool isWm = pawn.story.traits.HasTrait(wmTrait);
                bool isChaos = TorannMagicDefOf.ChaosMage != null && pawn.story.traits.HasTrait(TorannMagicDefOf.ChaosMage);
                if (!isWm && !isChaos) return false;
                var ult = DefDatabase<TMAbilityDef>.GetNamedSilentFail(WeatherMageProgression.SovereignSky);
                var data = pawn.GetCompAbilityUserMagic()?.MagicData;
                if (ult == null || data == null) return false;
                return !data.MagicPowersWeather.Any(p => p.learned && p.TMabilityDefs.Contains(ult));
            }
            return false;
        }

        private bool TryApplyClassicBook(Pawn pawn)
        {
            if (!ClassicEligible(pawn)) return false;
            var profile = ClassIdentity.Profile(WeatherMageProgression.Id);
            var wmTrait = TorannMagicDefOf.TM_WeatherMage ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage");
            if (profile == null || wmTrait == null) return false;

            if (parent.def == profile.foundationBook || parent.def == profile.adeptBook)
            {
                bool fullTome = parent.def == profile.adeptBook;
                Trait gifted = TorannMagicDefOf.TM_Gifted != null ? pawn.story.traits.GetTrait(TorannMagicDefOf.TM_Gifted) : null;
                if (gifted != null)
                    pawn.story.traits.RemoveTrait(gifted);
                if (fullTome && TorannMagicDefOf.TM_Uncertainty != null && pawn.health?.hediffSet != null)
                    HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_Uncertainty, 0.2f);

                pawn.story.traits.GainTrait(new Trait(wmTrait, 0, false));
                Utils.TM_PawnTracker.EnsureClassComps(pawn);
                Utils.TM_PawnTracker.ResolveComps(pawn);
                var magic = pawn.GetCompAbilityUserMagic();
                if (magic != null)
                {
                    var powers = magic.MagicData.MagicPowersWeather;
                    for (int i = 0; i < powers.Count; i++)
                    {
                        var mp = powers[i];
                        if (mp?.abilityDef == null) continue;
                        if (mp.abilityDef.defName == WeatherMageProgression.SovereignSky)
                        {
                            mp.learned = false;
                            continue;
                        }
                        bool shouldLearn = fullTome
                            || mp.abilityDef.defName == WeatherMageProgression.ClearSkies
                            || mp.abilityDef.defName == WeatherMageProgression.FertileRain
                            || Rand.Chance(0.4f);
                        mp.learned = shouldLearn;
                        if (shouldLearn)
                            TM_ClassState.AddRuntimeAbility(magic, mp.abilityDef);
                    }
                    magic.magicPowersInitialized = true;
                    magic.magicPowersInitializedForColonist = true;
                    if (TorannMagicDefOf.TM_MagicUserHD != null)
                        Compatibility.TM_LegacyRecovery.RestoreNeed(pawn, TorannMagicDefOf.TM_MagicUserHD, TorannMagicDefOf.TM_Mana);
                }
                parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                return true;
            }

            if (parent.def == profile.masterBook)
            {
                Utils.TM_PawnTracker.EnsureClassComps(pawn);
                Utils.TM_PawnTracker.ResolveComps(pawn);
                var magic = pawn.GetCompAbilityUserMagic();
                var ult = DefDatabase<TMAbilityDef>.GetNamedSilentFail(WeatherMageProgression.SovereignSky);
                if (magic?.MagicData == null || ult == null) return false;
                var owner = magic.MagicData.MagicPowersWeather.FirstOrDefault(p => p.TMabilityDefs.Contains(ult));
                if (owner == null || owner.learned) return false;
                owner.learned = true;
                TM_ClassState.AddRuntimeAbility(magic, ult);
                parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                return true;
            }

            return false;
        }

        private bool Eligible(Pawn pawn)
        {
            if (ManaAllergy.HasManaAllergy(pawn)) return false;
            if (ClassicEligible(pawn)) return true;
            if (WandererLessons.Accepts(pawn, parent)) return true;
            var profile = ClassIdentity.Profile(WeatherMageProgression.Id);
            if (profile == null) return false;
            if (parent.def == profile.foundationBook)
                return ClassInitiation.CanUseFoundation(pawn, parent, profile.profileId, out _)
                    || (ClassProgressionFeature.Enabled && ClassEnrollment.CanEnrollMage(pawn));
            if (parent.def == profile.adeptBook)
                return ClassInitiation.CanUseFoundation(pawn, parent, profile.profileId, out _)
                    || ClassInitiation.CanUseAdept(pawn, parent, out _)
                    || (ClassProgressionFeature.Enabled && ClassEnrollment.CanEnrollMage(pawn));
            return parent.def == profile.masterBook && ClassInitiation.CanUseMaster(pawn, parent, out _);
        }

        private bool SoulEligible(Pawn soul)
        {
            if (!ClassProgressionFeature.Enabled || soul == null || ManaAllergy.HasManaAllergy(soul)
                || !ClassIdentity.TryGetState(soul, out var state) || state.Disciplines.Count == 0)
                return false;
            if (WandererLessons.Accepts(soul, parent)) return true;
            var profile = ClassIdentity.Profile(WeatherMageProgression.Id);
            if (profile == null) return false;
            if (parent.def == profile.adeptBook) return ClassInitiation.CanUseAdept(soul, parent, out _);
            return parent.def == profile.masterBook && ClassInitiation.CanUseMaster(soul, parent, out _);
        }

        public override AcceptanceReport CanBeUsedBy(Pawn pawn)
        {
            if (Eligible(pawn) || (SpiritHostActivities.Soul(pawn) is Pawn soul && SoulEligible(soul)))
                return (AcceptanceReport)true;
            var reasonSubject = SpiritHostActivities.Soul(pawn) is Pawn hostedSoul && ClassIdentity.TryGetState(hostedSoul, out _) ? hostedSoul : pawn;
            return (AcceptanceReport)ClassInitiation.GetMagicBookUnavailableReason(reasonSubject, parent);
        }

        public override void DoEffect(Pawn pawn)
        {
            if (TryApplyClassicBook(pawn))
                return;
            if (!Eligible(pawn) && SpiritHostActivities.Soul(pawn) is Pawn soul && SoulEligible(soul))
            {
                if (!ClassInitiation.CompleteBook(soul, parent))
                    Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(soul, parent), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            var profile = ClassIdentity.Profile(WeatherMageProgression.Id);
            if (profile != null && !ClassIdentity.TryGetState(pawn, out _) && ClassProgressionFeature.Enabled && ClassEnrollment.CanEnrollMage(pawn)
                && (parent.def == profile.foundationBook || parent.def == profile.adeptBook))
                ClassEnrollment.TryEnrollMage(pawn);
            if (!Eligible(pawn) || !ClassInitiation.CompleteBook(pawn, parent))
                Messages.Message(ClassInitiation.GetMagicBookUnavailableReason(pawn, parent), pawn, MessageTypeDefOf.RejectInput, false);
        }
    }
}
