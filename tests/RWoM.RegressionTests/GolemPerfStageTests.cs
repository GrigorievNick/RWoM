using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.TMDefs;
using Verse;

namespace RWoM.RegressionTests;

internal static class GolemPerfStageTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GolemPerf.Stage1.JobGiverCleanChecksDistBeforeCanReach", f =>
        {
            string src = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/JobGiver_AIClean.cs"));
            int distIdx = src.IndexOf("LengthHorizontalSquared", StringComparison.Ordinal);
            int cmpIdx = src.IndexOf("if (distSq >= closestDistSq) continue;", StringComparison.Ordinal);
            int reserveIdx = src.IndexOf("pawn.CanReserve(thing", StringComparison.Ordinal);
            int reachIdx = src.IndexOf("pawn.CanReach(thing", StringComparison.Ordinal);
            Check.Equal(true, distIdx > 0 && cmpIdx > distIdx, "distance squared computed and compared before expensive checks");
            Check.Equal(true, reserveIdx > cmpIdx && reachIdx > reserveIdx, "CanReserve and CanReach run strictly after distance pruning");
        });

        yield return new("GolemPerf.Stage1.SnowAndPollutionUseRadialAndPreserveUnpollute", f =>
        {
            string snow = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/JobGiver_AIClearSnow.cs"));
            string pol = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/JobGiver_AIClearPollution.cs"));
            Check.Equal(true, snow.Contains("GenRadial.RadialPattern", StringComparison.Ordinal), "ClearSnow uses GenRadial instead of LINQ ActiveCells");
            Check.Equal(false, snow.Contains("SortBy(", StringComparison.Ordinal), "ClearSnow removes SortBy allocation");
            Check.Equal(true, pol.Contains("GenRadial.RadialPattern", StringComparison.Ordinal), "ClearPollution uses GenRadial instead of LINQ ActiveCells");
            Check.Equal(true, pol.Contains("c.Unpollute(map);", StringComparison.Ordinal), "ClearPollution preserves existing 6-cell Unpollute behavior");
            Check.Equal(true, pol.Contains("int remaining = 6;", StringComparison.Ordinal), "ClearPollution preserves exact 6-cell cap");
            Check.Equal(true, pol.Contains("Room rootRoom = root.GetRoom(map);", StringComparison.Ordinal), "ClearPollution caches root room outside radial loop");
        });

        yield return new("GolemPerf.Stage1.WorkstationAndPawnTickContracts", f =>
        {
            string ws = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Building_TMGolemBase.cs"));
            Check.Equal(true, ws.Contains("internal CompFlickable Flickable => cachedFlickable ??= GetComp<CompFlickable>();", StringComparison.Ordinal), "workstation caches CompFlickable");
            Check.Equal(true, ws.Contains("this.IsHashIntervalTick(305, delta)", StringComparison.Ordinal), "workstation staggers energy upgrade sync via IsHashIntervalTick");
            Check.Equal(false, ws.Contains("List<GolemWorkstationEffect> tmpList = new List<GolemWorkstationEffect>();", StringComparison.Ordinal), "workstation avoids per-tick tmpList allocation");
            Check.Equal(true, ws.Contains("activeEffects.RemoveAt(i);", StringComparison.Ordinal), "workstation removes finished effects in-place");

            string pg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/TMPawnGolem.cs"));
            Check.Equal(true, pg.Contains("private static readonly JobGiver_DraftedGolemRangedAttack DraftedRangedJobGiver", StringComparison.Ordinal), "TMPawnGolem reuses static drafted ranged JobGiver");
            Check.Equal(true, pg.Contains("this.IsHashIntervalTick(67)", StringComparison.Ordinal), "TMPawnGolem staggers ranged check");
            Check.Equal(true, pg.Contains("this.IsHashIntervalTick(321)", StringComparison.Ordinal), "TMPawnGolem staggers sickness heal check");
            Check.Equal(true, pg.Contains("validRangedVerbs.Sort((a, b) => a.verbProps.commonality.CompareTo(b.verbProps.commonality));", StringComparison.Ordinal), "ValidRangedVerbs sorts once on rebuild");
            Check.Equal(false, pg.Contains(".OrderBy(t => t.verbProps.commonality).ToList()", StringComparison.Ordinal), "GetBestVerb does not re-sort/allocate on every query");

            string cg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/CompGolem.cs"));
            Check.Equal(true, cg.Contains("Pawn.IsHashIntervalTick(605)", StringComparison.Ordinal), "CompGolem staggers UpdateGolemancerStatus");
            Check.Equal(true, cg.Contains("this.dormantMap != Pawn.Map && !Find.Maps.Contains(this.dormantMap)", StringComparison.Ordinal), "CompGolem skips Find.Maps.Contains when golem is on dormantMap while preserving immediate dead-map healing");
            Check.Equal(true, cg.Contains("if (abilitiesChanged && abilityList.Count > 1)", StringComparison.Ordinal), "UpdateGolemStatus sorts abilityList only when modified");
        });

        yield return new("GolemPerf.Stage1.UpdateGolemStatusPreservesPrioritySortAndMissingPartRemoval", _ =>
        {
            var bodyPartDef = (BodyPartDef)RuntimeHelpers.GetUninitializedObject(typeof(BodyPartDef));
            bodyPartDef.defName = "TM_TestArm";
            var arm = new BodyPartRecord { def = bodyPartDef };
            var bodyDef = (BodyDef)RuntimeHelpers.GetUninitializedObject(typeof(BodyDef));
            SetField(bodyDef, "corePart", arm);
            SetField(bodyDef, "cachedAllParts", new List<BodyPartRecord> { arm });

            var pawnDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            pawnDef.defName = "TM_PerfTestGolem";
            pawnDef.race = new RaceProperties { body = bodyDef };

            var golem = (TMPawnGolem)RuntimeHelpers.GetUninitializedObject(typeof(TMPawnGolem));
            golem.def = pawnDef;
            golem.health = new Pawn_HealthTracker(golem);

            var abLow = new TM_GolemAbilityDef { defName = "TM_AbLow", priority = 10 };
            var abHigh = new TM_GolemAbilityDef { defName = "TM_AbHigh", priority = 2 };
            var abLost = new TM_GolemAbilityDef { defName = "TM_AbLost", priority = 5 };

            var uLow = new TM_GolemUpgrade { golemUpgradeDef = new TM_GolemUpgradeDef { defName = "U_Low", ability = abLow }, currentLevel = 1, enabled = true };
            var uHigh = new TM_GolemUpgrade { golemUpgradeDef = new TM_GolemUpgradeDef { defName = "U_High", ability = abHigh }, currentLevel = 1, enabled = true };
            var uLost = new TM_GolemUpgrade { golemUpgradeDef = new TM_GolemUpgradeDef { defName = "U_Lost", ability = abLost, bodypart = bodyPartDef }, currentLevel = 1, enabled = true };

            var tmGolem = (TM_Golem)RuntimeHelpers.GetUninitializedObject(typeof(TM_Golem));
            tmGolem.upgrades = new List<TM_GolemUpgrade> { uLow, uHigh, uLost };

            var comp = new CompGolem { parent = golem, Golem = tmGolem };
            // Mark validRangedVerbs non-null and skip verb rebuild by calling UpdateGolemStatus(false)
            SetField(golem, "validRangedVerbs", new List<Verb>());
            var update = typeof(CompGolem).GetMethod("UpdateGolemStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // 1. First pass populates and sorts by ascending priority (2, 5, 10)
            update.Invoke(comp, [false]);
            Check.Equal(3, comp.abilityList.Count, "all 3 enabled abilities added");
            Check.Equal("TM_AbHigh", comp.abilityList[0].golemAbilityDef.defName, "lowest priority value sorted first");
            Check.Equal("TM_AbLost", comp.abilityList[1].golemAbilityDef.defName, "middle priority sorted second");
            Check.Equal("TM_AbLow", comp.abilityList[2].golemAbilityDef.defName, "highest priority sorted last");

            // 2. Disabling one ability removes it cleanly and keeps remaining order
            uHigh.enabled = false;
            update.Invoke(comp, [false]);
            Check.Equal(2, comp.abilityList.Count, "disabled ability removed");
            Check.Equal("TM_AbLost", comp.abilityList[0].golemAbilityDef.defName, "order preserved after removal");

            // 3. Losing the linked body part zeroes upgrade level and removes its ability
            var missing = new Hediff_MissingPart { def = HediffDefOf.MissingBodyPart };
            SetField(missing, "part", arm);
            golem.health.hediffSet.hediffs.Add(missing);
            update.Invoke(comp, [false]);
            Check.Equal(0, uLost.currentLevel, "missing body part zeroes upgrade level");
            Check.Equal(1, comp.abilityList.Count, "missing-part ability removed");
            Check.Equal("TM_AbLow", comp.abilityList[0].golemAbilityDef.defName, "unrelated ability retained");
        });

        yield return new("GolemPerf.Stage2.CombatScansUseAttackTargetsCacheAndZeroAlloc", f =>
        {
            string tmCalc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/TM_Calc.cs"));
            int fneStart = tmCalc.IndexOf("public static Pawn FindNearbyEnemy(IntVec3 position", StringComparison.Ordinal);
            int fneEnd = tmCalc.IndexOf("public static List<Pawn> FindPawnsNearTarget", fneStart, StringComparison.Ordinal);
            string fne = tmCalc.Substring(fneStart, fneEnd - fneStart);
            Check.Equal(true, fne.Contains("TargetsHostileToFaction(faction)", StringComparison.Ordinal), "FindNearbyEnemy uses attackTargetsCache");
            Check.Equal(false, fne.Contains("new List<Pawn>()", StringComparison.Ordinal), "FindNearbyEnemy avoids List<Pawn> allocation via reservoir sampling");
            Check.Equal(true, fne.Contains("Rand.RangeInclusive(1, count) == 1", StringComparison.Ordinal), "FindNearbyEnemy preserves uniform random selection");
            Check.Equal(true, fne.Contains("LengthHorizontalSquared", StringComparison.Ordinal), "FindNearbyEnemy uses squared distance");
            Check.Equal(true, fne.Contains("if (map == null || faction == null || radius < 0f) return null;", StringComparison.Ordinal), "FindNearbyEnemy guards null/negative radius");

            string ws = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Building_TMGolemBase.cs"));
            int dtStart = ws.IndexOf("private void DetermineThreats()", StringComparison.Ordinal);
            string dt = ws.Substring(dtStart);
            Check.Equal(true, dt.Contains("TargetsHostileToFaction(this.Faction)", StringComparison.Ordinal), "DetermineThreats uses attackTargetsCache");
            Check.Equal(false, dt.Contains("InRandomOrder().ToList()", StringComparison.Ordinal), "DetermineThreats removes full-map shuffle/copy");

            string cg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/CompGolem.cs"));
            int tvStart = cg.IndexOf("public bool TargetIsValid(", StringComparison.Ordinal);
            int tvEnd = cg.IndexOf("//unsaved variables", tvStart, StringComparison.Ordinal);
            string tv = cg.Substring(tvStart, tvEnd - tvStart);
            int hostIdx = tv.IndexOf("GenHostility.HostileTo", StringComparison.Ordinal);
            int areaIdx = tv.IndexOf("InAllowedArea", StringComparison.Ordinal);
            int reachIdx = tv.IndexOf("CanReach", StringComparison.Ordinal);
            Check.Equal(true, hostIdx > 0 && areaIdx > hostIdx && reachIdx > areaIdx, "TargetIsValid filters Dead/Downed/Hostile before InAllowedArea and CanReach");

            string hg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/TMHollowGolem.cs"));
            Check.Equal(true, hg.Contains("this.IsHashIntervalTick(360)", StringComparison.Ordinal), "TMHollowGolem staggers death cloak aura");
            Check.Equal(true, hg.Contains("TargetsHostileToFaction(this.Faction)", StringComparison.Ordinal), "TMHollowGolem death cloak uses attackTargetsCache");
            Check.Equal(true, hg.Contains("LengthHorizontalSquared <= 100", StringComparison.Ordinal), "TMHollowGolem death cloak uses squared distance");

            string sb = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Extended/GolemStandby.cs"));
            Check.Equal(true, sb.Contains("AllBuildingsColonistOfClass<Building_TMGolemBase>()", StringComparison.Ordinal), "GolemStandby uses indexed workstation list");
            Check.Equal(false, sb.Contains("allBuildingsColonist.ToList()", StringComparison.Ordinal), "GolemStandby removes full building list copy");
            Check.Equal(false, sb.Contains("SpawnedPawnsInFaction(Faction.OfPlayer).ToList()", StringComparison.Ordinal), "GolemStandby removes player pawn list copy");
        });

        yield return new("GolemPerf.Stage3.HarvestCacheLocalJobGiverEnergyBatchAndCaravanCheck", f =>
        {
            string worker = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/GolemAbilityWorker.cs"));
            Check.Equal(true, worker.Contains("ConditionalWeakTable<Map, FleshHarvestCacheEntry>", StringComparison.Ordinal), "FleshHarvest uses leak-safe ConditionalWeakTable cache");
            Check.Equal(true, worker.Contains("SpawnedDesignationsOfDef(DesignationDefOf.HarvestPlant)", StringComparison.Ordinal), "FleshHarvest reads explicit HarvestPlant designations live");
            Check.Equal(true, worker.Contains("plant.DeliberatelyCultivated()", StringComparison.Ordinal), "FleshHarvest preserves deliberately cultivated parity (zones, hydroponics, abandoned sown)");

            string jg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/JobGiver_GolemJobs.cs"));
            Check.Equal(false, jg.Contains("private List<TM_GolemAbilityDef> jobAbilities", StringComparison.Ordinal), "JobGiver_GolemJobs has no shared mutable jobAbilities field");
            Check.Equal(false, jg.Contains("workThings.Count()", StringComparison.Ordinal), "JobGiver_GolemJobs avoids LINQ Count()");
            Check.Equal(true, jg.Contains("energy == null || Golem == null || Golem.shouldDespawn", StringComparison.Ordinal), "JobGiver_GolemJobs checks Golem null before shouldDespawn");

            string eh = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/CompGolemEnergyHandler.cs"));
            Check.Equal(true, eh.Contains("parent.IsHashIntervalTick(30)", StringComparison.Ordinal), "CompGolemEnergyHandler batches RegenPowerSelf every 30 ticks");
            Check.Equal(true, eh.Contains("public void RegenPowerSelf()", StringComparison.Ordinal), "CompGolemEnergyHandler preserves 0-arg RegenPowerSelf signature");
            Check.Equal(true, eh.Contains("public void RegenPowerSelf(float ticks)", StringComparison.Ordinal), "CompGolemEnergyHandler supports batched tick step");

            string need = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Need_GolemEnergy.cs"));
            Check.Equal(true, need.Contains("p.ParentHolder is Caravan", StringComparison.Ordinal), "Need_GolemEnergy.InCaravan uses direct type check");
            Check.Equal(false, need.Contains("ToString().Contains(\"Caravan\")", StringComparison.Ordinal), "Need_GolemEnergy.InCaravan avoids ToString allocation");
        });

        yield return new("GolemPerf.Stage4.CachedCompsRadialUIAndWorldPawnFastPaths", f =>
        {
            string ws = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Building_TMGolemBase.cs"));
            Check.Equal(false, ws.Contains("GetDirectlyHeldThings().FirstOrDefault() as TMPawnGolem", StringComparison.Ordinal), "workstation avoids LINQ FirstOrDefault in GolemPawn/TickInterval");
            Check.Equal(true, ws.Contains("cachedEnergy ??= this.TryGetComp<CompGolemEnergyHandler>()", StringComparison.Ordinal), "workstation caches CompGolemEnergyHandler");

            string pg = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/TMPawnGolem.cs"));
            Check.Equal(true, pg.Contains("if (cachedCompGolem == null) cachedCompGolem = this.TryGetComp<CompGolem>();", StringComparison.Ordinal), "TMPawnGolem caches CompGolem when non-null");

            string eh = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/CompGolemEnergyHandler.cs"));
            Check.Equal(true, eh.Contains("cachedFlickable != null && !cachedFlickable.SwitchIsOn", StringComparison.Ordinal), "CompGolemEnergyHandler caches CompFlickable safely");

            string tab = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/MainTabWindow_Golems.cs"));
            Check.Equal(false, tab.Contains("listerThings.AllThings.Where(", StringComparison.Ordinal), "MainTabWindow_Golems avoids full AllThings scan");
            Check.Equal(true, tab.Contains("AllBuildingsColonistOfClass<Building_TMGolemBase>()", StringComparison.Ordinal), "MainTabWindow_Golems uses indexed workstation list");

            string cw = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Extended/GolemCaravanWake.cs"));
            Check.Equal(false, cw.Contains("allBuildingsColonist.ToArray()", StringComparison.Ordinal), "GolemCaravanWake avoids copying all colony buildings");
            Check.Equal(true, cw.Contains("AllBuildingsColonistOfClass<Building_TMGolemBase>().ToList()", StringComparison.Ordinal), "GolemCaravanWake snapshots only workstations for despawn safety");

            string fm = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/ThinkNode_GolemShouldFollowMaster.cs"));
            Check.Equal(true, fm.Contains("pawn.Position == respectedMaster.Position ||", StringComparison.Ordinal), "FollowMaster skips CanReach only on exact same cell (no diagonal wall trap)");

            string ci = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ClassProgression/ClassIdentity.cs"));
            Check.Equal(true, ci.Contains("[System.ThreadStatic] private static Pawn hotPawn;", StringComparison.Ordinal), "ClassIdentity uses thread-local hot pawn cache");

            string sr = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ClassProgression/SpiritRebirthPendingRuntime.cs"));
            Check.Equal(true, sr.Contains("SpiritRebirthIndex.IsMaybeMarked(pawn)", StringComparison.Ordinal), "SpiritRebirthPendingTickPatch uses O(1) SpiritRebirthIndex fast-exit");

            string magic = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/CompAbilityUserMagic.cs"));
            Check.Equal(true, magic.Contains("if (pawn.Map != null || !pawn.IsHashIntervalTick(600)) return;", StringComparison.Ordinal), "CompAbilityUserMagic staggers world-pawn cooldown ticks");

            string af = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/AetherFlow/MapComponent_AetherFlow.cs"));
            Check.Equal(true, af.Contains("exposureHediffsCached", StringComparison.Ordinal), "MapComponent_AetherFlow caches exposure HediffDefs");
        });

        yield return new("SpiritRebirth.Index.ZeroOverheadAndGameSwitchSafety", _ =>
        {
            var idxType = typeof(TorannMagic.ClassProgression.CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.SpiritRebirthIndex")!;
            var register = idxType.GetMethod("Register", BindingFlags.Static | BindingFlags.NonPublic)!;
            var isMaybe = idxType.GetMethod("IsMaybeMarked", BindingFlags.Static | BindingFlags.NonPublic)!;
            var hasAny = idxType.GetMethod("HasAny", BindingFlags.Static | BindingFlags.NonPublic)!;
            var ensureTop = idxType.GetMethod("EnsureTopLevelPawns", BindingFlags.Static | BindingFlags.NonPublic)!;

            Game saved = Current.Game;
            try
            {
                var g1 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
                var g2 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
                Current.Game = g1;

                var ordinary = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
                ordinary.thingIDNumber = 1001;
                var nestedSoul = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
                nestedSoul.thingIDNumber = 2002;

                Check.Equal(false, (bool)hasAny.Invoke(null, null)!, "empty Day-1 game has zero registered spirits");
                Check.Equal(false, (bool)isMaybe.Invoke(null, [ordinary])!, "ordinary pawn fast-exits");

                // Simulate PostLoadInit registering a soul nested inside a Soul Stone
                register.Invoke(null, [nestedSoul]);
                Check.Equal(true, (bool)hasAny.Invoke(null, null)!, "nested soul activates index");
                Check.Equal(true, (bool)isMaybe.Invoke(null, [nestedSoul])!, "nested soul is tracked");
                Check.Equal(false, (bool)isMaybe.Invoke(null, [ordinary])!, "ordinary pawn still fast-exits when another soul exists");

                // Additive Game.FinalizeInit sweep must NEVER wipe nested souls already registered by PostLoadInit
                ensureTop.Invoke(null, [g1]);
                Check.Equal(true, (bool)isMaybe.Invoke(null, [nestedSoul])!, "EnsureTopLevelPawns preserves nested soul entry");

                // Switching to a new Game cleanly resets the index (zero cross-save leak)
                Current.Game = g2;
                Check.Equal(false, (bool)hasAny.Invoke(null, null)!, "switching Game resets index cleanly");
                Check.Equal(false, (bool)isMaybe.Invoke(null, [nestedSoul])!, "old game soul does not leak into new game");
            }
            finally
            {
                Current.Game = saved;
            }
        });

        yield return new("Perf.Day1Batch2.AuraSnapshotAndNeutralAirFastPaths", f =>
        {
            string srs = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ClassProgression/SpiritRebirthState.cs"));
            Check.Equal(true, srs.Contains("if (!SpiritRebirthIndex.IsMaybeMarked(pawn))", StringComparison.Ordinal), "TryGetStored fast-exits via SpiritRebirthIndex");

            string sha = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ClassProgression/SpiritHostedAura.cs"));
            Check.Equal(true, sha.Contains("ConditionalWeakTable<Pawn, AuraSnapshot>", StringComparison.Ordinal), "SpiritHostedAura uses hediff snapshot cache");

            string stb = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ClassProgression/SpiritHostedTechnoBit.cs"));
            Check.Equal(true, stb.Contains("state.Host == null || !Available(state.Host, owner)", StringComparison.Ordinal), "SpiritHostedTechnoBit skips LearnedTechnomancerAbility when unhosted");

            string af = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/AetherFlow/MapComponent_AetherFlow.cs"));
            Check.Equal(true, af.Contains("bool neutralAir =", StringComparison.Ordinal), "MapComponent_AetherFlow fast-skips neutral air pawns");

            string mfp = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Odyssey/MagicalFieldTickPatch.cs"));
            Check.Equal(false, mfp.Contains("lastPreparedTick", StringComparison.Ordinal), "MagicalFieldTickPatch keeps per-call dispatch for RimThreaded receipt contracts");
        });

        yield return new("Perf.Pr25To30.CrabCarrierBrandAndSpellBarOptimizations", f =>
        {
            string cc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Golems/Extended/CrabCarrier.cs"));
            Check.Equal(true, cc.Contains("bySphereId", StringComparison.Ordinal), "CrabCarrier uses O(1) sphere reverse index");
            Check.Equal(true, cc.Contains("EnsureGameScope()", StringComparison.Ordinal), "CrabCarrier resets static caches on game switch");
            Check.Equal(true, cc.Contains("IsCarrierPawnDef(__instance.def)", StringComparison.Ordinal), "CarrierHolderPatch fast-skips non-crab pawns in Pawn.GetChildHolders");
            Check.Equal(false, cc.Contains("if (crab.IsHashIntervalTick(250))", StringComparison.Ordinal), "CrabCarrier fixes lcm(60, 250) = 1500 tick bug");
            Check.Equal(true, cc.Contains("now - lastPulseTick >= 250", StringComparison.Ordinal), "CrabCarrier pulses recharge/heal/rebuild every 250 ticks");
            Check.Equal(true, cc.Contains("AnyCandidateWreck(pawn.Map, c)", StringComparison.Ordinal), "JobGiver_CrabSalvage guards full-map corpse scan");

            string sb = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/UI/TMSpellBar.cs"));
            Check.Equal(true, sb.Contains("AbilityBarLoadouts.TryGet(pawn)", StringComparison.Ordinal), "TMSpellBar steps aside for active AbilityBarLoadouts loadout");
            Check.Equal(true, sb.Contains("enableCollapsibleSpellBar", StringComparison.Ordinal), "TMSpellBar respects enableCollapsibleSpellBar display option");
            Check.Equal(true, sb.Contains("HashSet<string> expandedSet", StringComparison.Ordinal), "TMSpellBar uses O(1) HashSet for expanded state");
            Check.Equal(true, sb.Contains("recentLists", StringComparison.Ordinal), "TMSpellBar caches parsed recent spell lists");

            string bo = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Brands/BrandOps.cs"));
            Check.Equal(true, bo.Contains("IsBrandHediffDef", StringComparison.Ordinal), "BrandOps caches brand HediffDef HashSet");
            string bm = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Brands/BrandHealthMenu.cs"));
            Check.Equal(true, bm.Contains("BrandOps.IsBrandHediffDef(h.def)", StringComparison.Ordinal), "BrandHealthMenu avoids TryGetComp on every health row");

            string ba = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Brands/BrandAutoDispel.cs"));
            Check.Equal(false, ba.Contains("Alive_Colonists.ToList()", StringComparison.Ordinal), "BrandAutoDispel avoids ToList allocation");

            string bb = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/BattleBranding.cs"));
            Check.Equal(true, bb.Contains("HasAnyKnown(p)", StringComparison.Ordinal), "BattleBrandingGizmo fast-checks known brands before allocating");
            Check.Equal(true, bb.Contains("enabledSet", StringComparison.Ordinal), "BattleBranding uses HashSet for enabled pawns");
            Check.Equal(true, bb.Contains("chosenSets", StringComparison.Ordinal), "BattleBranding caches chosen brand HashSets");
            Check.Equal(true, bb.Contains("RadiusSq", StringComparison.Ordinal), "BattleBranding uses squared distance check");

            string tw = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Ideology/ThoughtWorker_Precept_MagicUse_Mood_Approve.cs"));
            Check.Equal(true, tw.Contains("BranderPawn", StringComparison.Ordinal), "ThoughtWorker checks brand ownership");

            // Check 9-language keyed parity for PR #25-#28
            string langsRoot = Path.Combine(f.Repository, "v1.7/Languages");
            string[] expectedLangs = { "ChineseSimplified", "English", "Japanese", "Portuguese", "PortugueseBrazilian", "Russian", "Spanish", "Turkish", "Ukrainian" };
            string[] files = { "TM_SpellBar.xml", "TM_BrandManager.xml", "TM_BattleBranding.xml", "TM_GolemsExtended.xml" };
            foreach (string fn in files)
            {
                var enDoc = System.Xml.Linq.XDocument.Load(Path.Combine(langsRoot, "English/Keyed", fn));
                var enKeys = new HashSet<string>(enDoc.Root!.Elements().Select(e => e.Name.LocalName), StringComparer.Ordinal);
                foreach (string lang in expectedLangs)
                {
                    var doc = System.Xml.Linq.XDocument.Load(Path.Combine(langsRoot, lang, "Keyed", fn));
                    var keys = new HashSet<string>(doc.Root!.Elements().Select(e => e.Name.LocalName), StringComparer.Ordinal);
                    Check.Equal(true, enKeys.IsSubsetOf(keys), $"{lang}/{fn} contains all English keys");
                }
            }
        });
    }

    private static void SetField(object obj, string name, object value)
    {
        for (Type? t = obj.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f != null) { f.SetValue(obj, value); return; }
        }
        throw new MissingFieldException(obj.GetType().Name, name);
    }
}
