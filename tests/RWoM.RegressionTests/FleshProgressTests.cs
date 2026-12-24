using System.Xml.Linq;
using TorannMagic;
using TorannMagic.FleshDevelopment;
using Verse;

namespace RWoM.RegressionTests;

internal static class FleshProgressTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("FleshProgress.PawnSaveHookDiscovered", _ => {
            var patchType = typeof(FleshProgress).Assembly.GetType("TorannMagic.FleshDevelopment.FleshSavePatches")!;
            var patch = patchType.CustomAttributes.Single(a => a.AttributeType.Name == "HarmonyPatch");
            Check.Equal(typeof(Pawn), patch.ConstructorArguments[0].Value, "save target type");
            Check.Equal(nameof(Pawn.ExposeData), patch.ConstructorArguments[1].Value as string, "save target method");
            Check.NotNull(typeof(Pawn).GetMethod(nameof(Pawn.ExposeData)), "installed engine save method exists");
            Check.NotNull(patchType.GetMethod("Postfix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic), "scanner finds postfix");
        });
        yield return new("FleshProgress.FreshAndExperienceCarry", _ => {
            var data = new FleshProgress();
            Fresh(data);
            data.AddExperience(250);
            Check.Equal(3, data.Level, "two levels");
            Check.Equal(25f, data.Experience, "XP carry");
            Check.Equal(2, data.SkillPoints, "points");
            Check.Equal(150f, data.RequiredExperience, "next threshold");
        });
        yield return new("FleshProgress.AllCapsAndUltimateGate", _ => {
            var data = new FleshProgress { SkillPoints = 100 };
            foreach (FleshSkill skill in Enum.GetValues<FleshSkill>().Where(s => s != FleshSkill.Feast)) {
                Check.Equal(false, data.TryUpgrade(FleshSkill.Feast), "ultimate gated until every rank");
                while (data.GetRank(skill) < FleshProgress.MaxRank(skill)) Check.Equal(true, data.TryUpgrade(skill), "upgrade");
                int points = data.SkillPoints;
                Check.Equal(false, data.TryUpgrade(skill), "rank cap");
                Check.Equal(points, data.SkillPoints, "cap consumes nothing");
            }
            Check.Equal(true, data.CanUnlockFeast, "fully unlocked");
            Check.Equal(true, data.TryUpgrade(FleshSkill.Feast), "ultimate purchase");
            Check.Equal(false, data.TryUpgrade(FleshSkill.Feast), "ultimate cap");
            Check.Equal(100f, data.MaxThirst, "capacity");
            data.AddThirst(1000); Check.Equal(100f, data.Thirst, "upper clamp");
            data.AddThirst(-1000); Check.Equal(0f, data.Thirst, "lower clamp");
        });
        yield return new("FleshProgress.RepositoryIdentityAndEligibility", _ => {
            var ordinary = PawnWith(null);
            Check.Equal<FleshProgress?>(null, FleshRepository.TryGet(ordinary), "read does not create");
            Check.Equal<FleshProgress?>(null, FleshRepository.Ensure(ordinary), "ordinary excluded");
            foreach (string marker in new[] { "TM_UndeadHD", "TM_UndeadAnimalHD" }) {
                var pawn = PawnWith(marker); var data = FleshRepository.Ensure(pawn); Fresh(data);
                data.AddExperience(125); pawn.health.hediffSet.hediffs.Clear();
                Check.Same(data, FleshRepository.Ensure(pawn), "hediff removal retains state");
                Check.Equal<FleshProgress?>(null, FleshRepository.TryGet(PawnWith(marker)), "new identity no stale cache");
            }
        });
        yield return new("FleshProgress.OwnerUsesActualUndeadLink", _ => {
            var pawn = PawnWith(null); var owner = PawnWith(null);
            var type = typeof(MagicData).Assembly.GetType("TorannMagic.HediffComp_Undead")!;
            var comp = (HediffComp)Activator.CreateInstance(type, true)!;
            type.GetField("linkedPawn")!.SetValue(comp, owner);
            var marker = new HediffWithComps { pawn = pawn, def = new HediffDef { defName = "TM_UndeadAnimalHD" }, comps = [comp] };
            comp.parent = marker; pawn.health.hediffSet.hediffs.Add(marker);
            Check.Same(owner, FleshRepository.Owner(pawn), "actual owner regardless of class");
            type.GetField("linkedPawn")!.SetValue(comp, null);
            Check.Equal<Pawn?>(null, FleshRepository.Owner(pawn), "removed link");
        });
        yield return new("FleshProgress.OldSaveMissingMigratesExactlyOnce", fixture => {
            foreach (string? marker in new string?[] { "TM_UndeadHD", "TM_UndeadAnimalHD", null }) {
                var pawn = PawnWith(marker);
                Load(fixture, "<regression><data /></regression>", pawn);
                var data = FleshRepository.TryGet(pawn);
                if (marker == null) { Check.Equal<FleshProgress?>(null, data, "ordinary old pawn unchanged"); continue; }
                Fresh(data!); data!.AddExperience(155);
                string xml = Save(fixture, pawn);
                Load(fixture, xml, pawn);
                Check.Equal(2, FleshRepository.TryGet(pawn).Level, "reload keeps level");
                Check.Equal(55f, FleshRepository.TryGet(pawn).Experience, "reload keeps XP");
            }
        });
        yield return new("FleshProgress.ScribePreservesProgressAndTimers", fixture => {
            var pawn = PawnWith("TM_UndeadHD"); var data = FleshRepository.Ensure(pawn);
            data.Level = 12; data.Experience = 123; data.SkillPoints = 8;
            data.TryUpgrade(FleshSkill.Restore); data.TryUpgrade(FleshSkill.Capacity);
            data.Thirst = 27; data.LastTick = 5432; data.EmpowerUntil = 20000; data.HardenUntil = 23000;
            data.FeastUntil = 7000; data.FeastRage = true; data.SetReadyTick(FleshSkill.Feast, 65432);
            var loadedPawn = PawnWith(null); // Removal of undead must not discard the saved tree.
            Load(fixture, Save(fixture, pawn), loadedPawn);
            var loaded = FleshRepository.TryGet(loadedPawn);
            Check.Equal(12, loaded.Level, "level"); Check.Equal(123f, loaded.Experience, "experience");
            Check.Equal(6, loaded.SkillPoints, "unspent points"); Check.Equal(27f, loaded.Thirst, "thirst");
            Check.Equal(1, loaded.GetRank(FleshSkill.Restore), "rank"); Check.Equal(30f, loaded.MaxThirst, "capacity rank");
            Check.Equal(5432, loaded.LastTick, "last tick"); Check.Equal(20000, loaded.EmpowerUntil, "empower deadline");
            Check.Equal(23000, loaded.HardenUntil, "harden deadline"); Check.Equal(7000, loaded.FeastUntil, "feast deadline");
            Check.Equal(true, loaded.FeastRage, "own rage"); Check.Equal(65432, loaded.GetReadyTick(FleshSkill.Feast), "cooldown");
        });
        yield return new("FleshProgress.PartialAndNullContainersPreserveSavedFields", fixture => {
            var pawn = PawnWith("TM_UndeadHD");
            Load(fixture, "<regression><data><TM_FleshDevelopment><level>9</level><experience>44</experience><skillPoints>3</skillPoints><ranks IsNull=\"True\"/><readyTicks IsNull=\"True\"/></TM_FleshDevelopment></data></regression>", pawn);
            var data = FleshRepository.TryGet(pawn);
            Check.Equal(9, data.Level, "missing schema does not reset"); Check.Equal(44f, data.Experience, "XP retained");
            Check.Equal(1, data.GetRank(FleshSkill.Devour), "missing free rank");
            Check.Equal(true, data.TryUpgrade(FleshSkill.Restore), "null ranks usable");
            data.SetReadyTick(FleshSkill.Harden, 500);
            var xml = XDocument.Parse(Save(fixture, pawn));
            xml.Descendants("schemaVersion").Remove(); xml.Descendants("thirst").Remove();
            Load(fixture, xml.ToString(), pawn);
            data = FleshRepository.TryGet(pawn);
            Check.Equal(9, data.Level, "partial load retains level"); Check.Equal(1, data.GetRank(FleshSkill.Restore), "partial ranks retained");
            Check.Equal(500, data.GetReadyTick(FleshSkill.Harden), "partial timers retained");
        });
        yield return new("FleshProgress.LevelPlanFifoAndExperienceAutoSpend", _ => {
            var data = new FleshProgress();
            Fresh(data);
            Check.Equal(true, data.TryQueuePlan(FleshSkill.Mobility), "queue Mobility #1");
            Check.Equal(true, data.TryQueuePlan(FleshSkill.Strength), "queue Strength #2");
            Check.Equal(true, data.TryQueuePlan(FleshSkill.Mobility), "queue Mobility #3");
            Check.Equal(2, data.PlannedCount(FleshSkill.Mobility), "two Mobility steps queued");
            Check.Equal("#1, #3", data.PlanStepsText(FleshSkill.Mobility), "FIFO step text");
            Check.Equal(true, data.TryRemoveLastPlanned(FleshSkill.Mobility), "remove last Mobility");
            Check.Equal(1, data.PlannedCount(FleshSkill.Mobility), "one Mobility step left");
            Check.Equal(true, data.TryQueuePlan(FleshSkill.Capacity), "queue Capacity #3");

            // Level 1 -> 2 needs 100 XP -> spends Mobility
            data.AddExperience(100);
            Check.Equal(2, data.Level, "leveled to 2");
            Check.Equal(1, data.GetRank(FleshSkill.Mobility), "Mobility upgraded first");
            Check.Equal(0, data.GetRank(FleshSkill.Strength), "Strength still waiting");
            Check.Equal(0, data.SkillPoints, "SP spent automatically");
            Check.Equal(2, data.AutoLevelPlan.Count, "two steps remain");

            // Level 2 -> 5 (125 + 150 + 175 = 450 XP) -> Strength, Capacity, 1 unspent SP
            data.AddExperience(450);
            Check.Equal(5, data.Level, "leveled to 5");
            Check.Equal(1, data.GetRank(FleshSkill.Strength), "Strength upgraded second");
            Check.Equal(1, data.GetRank(FleshSkill.Capacity), "Capacity upgraded third");
            Check.Equal(0, data.AutoLevelPlan.Count, "plan drained");
            Check.Equal(1, data.SkillPoints, "leftover SP preserved after plan finishes");
        });
        yield return new("FleshProgress.LevelPlanMaxRankAndFeastGate", _ => {
            var data = new FleshProgress();
            Fresh(data);
            // Queue Feast FIRST, then max out every other skill via plan.
            Check.Equal(true, data.TryQueuePlan(FleshSkill.Feast), "Feast can be queued early");
            Check.Equal(false, data.TryQueuePlan(FleshSkill.Feast), "Feast capped at 1 queued step");
            foreach (FleshSkill skill in Enum.GetValues<FleshSkill>().Where(s => s != FleshSkill.Feast)) {
                int remaining = FleshProgress.MaxRank(skill) - data.GetRank(skill);
                for (int i = 0; i < remaining; i++) Check.Equal(true, data.TryQueuePlan(skill), "queue " + skill);
                Check.Equal(false, data.TryQueuePlan(skill), skill + " cannot queue past cap");
            }
            // Spend 1 SP manually: Mobility plan must shrink by 1 immediately.
            data.SkillPoints = 1;
            int beforeManual = data.PlannedCount(FleshSkill.Mobility);
            Check.Equal(true, data.TryUpgrade(FleshSkill.Mobility), "manual upgrade works");
            Check.Equal(beforeManual - 1, data.PlannedCount(FleshSkill.Mobility), "manual upgrade trims plan cap");

            // Spend 2 SP via ApplyPlanSteps: Feast stays queued while Mobility & other skills apply first.
            data.SkillPoints = 2;
            Check.Equal(2, data.ApplyPlanSteps(), "two eligible steps applied while Feast waits");
            Check.Equal(0, data.GetRank(FleshSkill.Feast), "Feast still locked");
            Check.Equal(1, data.PlannedCount(FleshSkill.Feast), "Feast retained in queue");

            // Give plenty of SP: remaining skills max out and Feast immediately unlocks & applies!
            data.SkillPoints = 60;
            data.ApplyPlanSteps();
            Check.Equal(true, data.CanUnlockFeast, "all prerequisites maxed");
            Check.Equal(1, data.GetRank(FleshSkill.Feast), "Feast auto-applied once unlocked");
            Check.Equal(0, data.AutoLevelPlan.Count, "full plan completed");
        });
        yield return new("FleshProgress.LevelPlanScribeRoundTripAndSanitize", fixture => {
            var pawn = PawnWith("TM_UndeadHD");
            var data = FleshRepository.Ensure(pawn);
            data.TryQueuePlan(FleshSkill.Empower);
            data.TryQueuePlan(FleshSkill.Harden);
            data.TryQueuePlan(FleshSkill.Feast);
            var xml = Save(fixture, pawn);
            var loadedPawn = PawnWith("TM_UndeadHD");
            Load(fixture, xml, loadedPawn);
            var loaded = FleshRepository.TryGet(loadedPawn);
            Check.Equal(3, loaded.AutoLevelPlan.Count, "round-trip plan length");
            Check.Equal(FleshSkill.Empower, loaded.AutoLevelPlan[0], "step 0");
            Check.Equal(FleshSkill.Harden, loaded.AutoLevelPlan[1], "step 1");
            Check.Equal(FleshSkill.Feast, loaded.AutoLevelPlan[2], "step 2");

            // Legacy save without autoLevelPlan loads empty cleanly.
            var legacy = PawnWith("TM_UndeadHD");
            Load(fixture, "<regression><data><TM_FleshDevelopment><level>3</level><skillPoints>1</skillPoints></TM_FleshDevelopment></data></regression>", legacy);
            Check.Equal(0, FleshRepository.TryGet(legacy).AutoLevelPlan.Count, "legacy save has empty plan");

            // Over-cap duplicate steps are sanitized on PostLoadInit.
            var dirty = PawnWith("TM_UndeadHD");
            Load(fixture, "<regression><data><TM_FleshDevelopment><level>1</level><autoLevelPlan><li>Feast</li><li>Feast</li><li>Capacity</li></autoLevelPlan></TM_FleshDevelopment></data></regression>", dirty);
            var cleaned = FleshRepository.TryGet(dirty);
            Check.Equal(2, cleaned.AutoLevelPlan.Count, "duplicate Feast removed on PostLoadInit");
            Check.Equal(FleshSkill.Feast, cleaned.AutoLevelPlan[0], "valid Feast kept");
            Check.Equal(FleshSkill.Capacity, cleaned.AutoLevelPlan[1], "valid Capacity kept");

            // Out-of-range enum values are sanitized cleanly.
            var planField = typeof(FleshProgress).GetField("autoLevelPlan", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var rawList = (List<FleshSkill>)planField.GetValue(cleaned)!;
            rawList.Add((FleshSkill)99);
            rawList.Add((FleshSkill)(-1));
            cleaned.SanitizePlan();
            Check.Equal(2, cleaned.AutoLevelPlan.Count, "invalid enum entries removed");
        });
        yield return new("FleshProgress.LevelPlanApplyToAllOwnedRespectsOwner", _ => {
            var playerFaction = new RimWorld.Faction { def = new RimWorld.FactionDef { isPlayer = true } };
            var ownerA = OwnedPawn(playerFaction, null, null);
            var ownerB = OwnedPawn(playerFaction, null, null);
            var source = OwnedPawn(playerFaction, "TM_UndeadHD", ownerA);
            var sibling = OwnedPawn(playerFaction, "TM_UndeadHD", ownerA);
            var foreign = OwnedPawn(playerFaction, "TM_UndeadHD", ownerB);

            var srcData = FleshRepository.Ensure(source);
            var sibData = FleshRepository.Ensure(sibling);
            var forData = FleshRepository.Ensure(foreign);

            // Empty source plan must not clear or touch siblings.
            sibData.TryQueuePlan(FleshSkill.Industry);
            Check.Equal(0, FleshActions.ApplyPlanToAllOwned(source), "empty source plan ignored");
            Check.Equal(1, sibData.AutoLevelPlan.Count, "sibling plan preserved");
            sibData.ClearPlan();

            // Set source plan: Devour (max 3; starts at 1, so max 2 steps), Mobility, Strength.
            srcData.TryQueuePlan(FleshSkill.Devour);
            srcData.TryQueuePlan(FleshSkill.Devour);
            srcData.TryQueuePlan(FleshSkill.Mobility);
            srcData.SkillPoints = 1;

            // Sibling already has Devour at rank 2 (only 1 remaining) and 2 SP.
            sibData.SkillPoints = 1;
            sibData.TryUpgrade(FleshSkill.Devour);
            sibData.SkillPoints = 2;

            // Foreign undead belongs to ownerB and must not be modified.
            forData.SkillPoints = 2;

            Check.Same(source, FleshActions.FirstOwnedUndeadWithPlan(ownerA), "first owned undead with plan found");
            Check.Equal<Pawn?>(null, FleshActions.FirstOwnedUndeadWithPlan(ownerB), "other owner has no plan");

            int updated = FleshActions.ApplyPlanToAllOwned(source);
            Check.Equal(2, updated, "source and sibling updated");
            Check.Equal(2, srcData.GetRank(FleshSkill.Devour), "source spent 1 SP on Devour");
            Check.Equal(0, srcData.SkillPoints, "source SP drained");
            Check.Equal(3, sibData.GetRank(FleshSkill.Devour), "sibling clamped Devour to max 3");
            Check.Equal(1, sibData.GetRank(FleshSkill.Mobility), "sibling spent 2nd SP on Mobility");
            Check.Equal(0, sibData.SkillPoints, "sibling SP drained");
            Check.Equal(0, sibData.AutoLevelPlan.Count, "sibling drained clamped plan");
            Check.Equal(0, forData.AutoLevelPlan.Count, "foreign undead untouched");
            Check.Equal(2, forData.SkillPoints, "foreign SP untouched");
            Check.Equal(1, forData.GetRank(FleshSkill.Devour), "foreign ranks untouched");
        });
        yield return new("FleshProgress.CorpseFilterAllowsByDefaultAndFiltersOnTopOfSafety", _ => {
            var prevGame = Current.Game;
            var game = (Game)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game));
            game.questManager = new RimWorld.QuestManager();
            Current.Game = game;
            try {
                var playerFaction = new RimWorld.Faction { loadID = 1, def = new RimWorld.FactionDef { isPlayer = true } };
                var hostileFaction = new RimWorld.Faction { loadID = 2, def = new RimWorld.FactionDef { isPlayer = false, permanentEnemy = true } };
                // Mark factions hostile via relation
                typeof(RimWorld.Faction).GetField("relations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(hostileFaction, new List<RimWorld.FactionRelation> { new() { other = playerFaction, kind = RimWorld.FactionRelationKind.Hostile } });
                typeof(RimWorld.Faction).GetField("relations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(playerFaction, new List<RimWorld.FactionRelation> { new() { other = hostileFaction, kind = RimWorld.FactionRelationKind.Hostile } });

                var undead = OwnedPawn(playerFaction, "TM_UndeadHD", null);
                var data = FleshRepository.Ensure(undead);

                var allowedDef = UninitializedThingDef("TMTest_CorpseAllowed", typeof(Corpse));
                var blockedDef = UninitializedThingDef("TMTest_CorpseBlocked", typeof(Corpse));
                var valuableDef = UninitializedThingDef("TMTest_CorpseValuable", typeof(Corpse));

                var allowedCorpse = TestCorpse(allowedDef, hostileFaction, isAnimal: false, valuable: false);
                var blockedCorpse = TestCorpse(blockedDef, hostileFaction, isAnimal: false, valuable: false);
                var valuableCorpse = TestCorpse(valuableDef, null, isAnimal: true, valuable: true);

                // Null filter preserves legacy allow-all behavior (still respecting ProtectValuableCorpses).
                Check.NotNull(allowedCorpse.InnerPawn, "allowedCorpse.InnerPawn");
                Check.Same(hostileFaction, allowedCorpse.InnerPawn.Faction, "allowedCorpse faction");
                Check.Equal(true, RimWorld.FactionUtility.HostileTo(hostileFaction, playerFaction), "hostileFaction.HostileTo(playerFaction)");
                Check.Equal(true, JobGiver_UndeadScavenge.UnprotectedBody(undead, allowedCorpse), "UnprotectedBody A");
                Check.Equal(false, JobGiver_UndeadScavenge.IsClaimedByColony(allowedCorpse), "IsClaimedByColony A");
                Check.Equal(false, JobGiver_UndeadScavenge.IsValuableCorpse(allowedCorpse), "IsValuableCorpse A");
                Check.Equal(true, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, allowedCorpse), "null filter allows A");
                Check.Equal(true, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, blockedCorpse), "null filter allows B");
                Check.Equal(false, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, valuableCorpse), "ProtectValuable blocks valuable corpse even with null filter");

                // Custom filter restricts to allowedDef & valuableDef only.
                var filter = new ThingFilter();
                filter.SetDisallowAll();
                filter.SetAllow(allowedDef, true);
                filter.SetAllow(valuableDef, true);
                FleshActions.SetCorpseFilter(undead, filter);

                // Mutating the caller's filter must not leak into saved state (cloning contract).
                filter.SetAllow(allowedDef, false);

                Check.Equal(true, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, allowedCorpse), "cloned filter allows A");
                Check.Equal(false, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, blockedCorpse), "custom filter blocks B");
                Check.Equal(false, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, valuableCorpse), "ProtectValuable still wins on top of custom filter");

                // Turning off ProtectValuable lets the allowed valuable corpse through.
                data.ProtectValuableCorpses = false;
                Check.Equal(true, JobGiver_UndeadScavenge.EligibleForAutoDevour(undead, data, valuableCorpse), "valuable allowed once protection is disabled");
            } finally {
                Current.Game = prevGame;
            }
        });
        yield return new("FleshProgress.CorpseFilterApplyToAllOwnedAndResetRespectsOwner", _ => {
            var playerFaction = new RimWorld.Faction { def = new RimWorld.FactionDef { isPlayer = true } };
            var ownerA = OwnedPawn(playerFaction, null, null);
            var ownerB = OwnedPawn(playerFaction, null, null);
            var u1 = OwnedPawn(playerFaction, "TM_UndeadHD", ownerA);
            var u2 = OwnedPawn(playerFaction, "TM_UndeadHD", ownerA);
            var foreign = OwnedPawn(playerFaction, "TM_UndeadHD", ownerB);

            var d1 = FleshRepository.Ensure(u1);
            var d2 = FleshRepository.Ensure(u2);
            var dF = FleshRepository.Ensure(foreign);

            var defA = UninitializedThingDef("TMTest_CorpseScopeA", typeof(Corpse));
            var filter = new ThingFilter();
            filter.SetDisallowAll();
            filter.SetAllow(defA, true);

            Check.Equal(false, FleshActions.AnyOwnedCustomCorpseFilter(ownerA), "initially no custom filter");
            Check.Equal<Pawn?>(null, FleshActions.FirstOwnedUndeadWithCorpseFilter(ownerA), "initially no filter template");

            int applied = FleshActions.ApplyCorpseFilterToAllOwned(ownerA, filter);
            Check.Equal(2, applied, "both ownerA undead updated");
            Check.NotNull(d1.DevourCorpseFilter, "u1 filter set");
            Check.NotNull(d2.DevourCorpseFilter, "u2 filter set");
            Check.Equal(true, d1.DevourCorpseFilter!.Allows(defA), "u1 allows defA");
            Check.Equal(true, d2.DevourCorpseFilter!.Allows(defA), "u2 allows defA");
            Check.Equal<ThingFilter?>(null, dF.DevourCorpseFilter, "foreign undead untouched");
            var template = FleshActions.FirstOwnedUndeadWithCorpseFilter(ownerA);
            Check.Equal(true, ReferenceEquals(template, u1) || ReferenceEquals(template, u2), "template found among ownerA undead");

            // Ensure u1 and u2 hold independent clones.
            d1.DevourCorpseFilter.SetAllow(defA, false);
            Check.Equal(true, d2.DevourCorpseFilter.Allows(defA), "u2 clone isolated from u1 mutation");

            int reset = FleshActions.ResetCorpseFilterForAllOwned(ownerA);
            Check.Equal(2, reset, "both ownerA undead reset");
            Check.Equal<ThingFilter?>(null, d1.DevourCorpseFilter, "u1 reset to null");
            Check.Equal<ThingFilter?>(null, d2.DevourCorpseFilter, "u2 reset to null");
        });
        yield return new("FleshProgress.CorpseFilterScribeRoundTrip", fixture => {
            var pawn = PawnWith("TM_UndeadHD");
            var data = FleshRepository.Ensure(pawn);
            var allowedDef = UninitializedThingDef("TMTest_ScribeCorpseA", typeof(Corpse));
            var blockedDef = UninitializedThingDef("TMTest_ScribeCorpseB", typeof(Corpse));

            // Register transiently so Scribe can resolve ThingDef by defName if needed.
            var origDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            bool addedA = !origDefs.Contains(allowedDef), addedB = !origDefs.Contains(blockedDef);
            if (addedA) DefDatabase<ThingDef>.Add(allowedDef);
            if (addedB) DefDatabase<ThingDef>.Add(blockedDef);
            try {
                var filter = new ThingFilter();
                filter.SetDisallowAll();
                filter.SetAllow(allowedDef, true);
                data.DevourCorpseFilter = filter;

                string xml = Save(fixture, pawn);
                var loadedPawn = PawnWith("TM_UndeadHD");
                Load(fixture, xml, loadedPawn);
                var loaded = FleshRepository.TryGet(loadedPawn);
                Check.NotNull(loaded.DevourCorpseFilter, "round-trip filter present");
                Check.Equal(true, loaded.DevourCorpseFilter!.Allows(allowedDef), "allowed def preserved");
                Check.Equal(false, loaded.DevourCorpseFilter.Allows(blockedDef), "blocked def preserved");

                // Legacy save without devourCorpseFilter loads null.
                var legacy = PawnWith("TM_UndeadHD");
                Load(fixture, "<regression><data><TM_FleshDevelopment><level>2</level></TM_FleshDevelopment></data></regression>", legacy);
                Check.Equal<ThingFilter?>(null, FleshRepository.TryGet(legacy).DevourCorpseFilter, "legacy save has null filter");
            } finally {
                if (addedA) origDefs.Remove(allowedDef);
                if (addedB) origDefs.Remove(blockedDef);
            }
        });
    }

    private static ThingDef UninitializedThingDef(string defName, Type? thingClass = null) {
        var def = (ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = defName;
        def.thingClass = thingClass;
        def.virtualDefs = new List<ThingDef>();
        return def;
    }

    private static Corpse TestCorpse(ThingDef corpseDef, RimWorld.Faction? faction, bool isAnimal, bool valuable) {
        var raceDef = (ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        raceDef.race = new RaceProperties {
            intelligence = isAnimal ? Intelligence.Animal : Intelligence.Humanlike,
            meatDef = UninitializedThingDef("Meat_TMTest")
        };
        typeof(RaceProperties).GetField("fleshType", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(raceDef.race, RimWorld.FleshTypeDefOf.Normal ?? new RimWorld.FleshTypeDef { defName = "Normal", isOrganic = true });
        if (valuable) {
            raceDef.butcherProducts = new List<ThingDefCountClass> { new() { thingDef = UninitializedThingDef("TMTest_Horn"), count = 1 } };
            if (RimWorld.StatDefOf.MarketValue != null)
                raceDef.statBases = new List<RimWorld.StatModifier> { new() { stat = RimWorld.StatDefOf.MarketValue, value = 2000f } };
        }
        raceDef.stackLimit = 1;
        var inner = new Pawn { def = raceDef, stackCount = 1 };
        typeof(Thing).GetField("factionInt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(inner, faction);
        var corpse = (Corpse)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Corpse));
        corpse.def = corpseDef;
        var innerField = typeof(Corpse).GetField("innerContainer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var container = new ThingOwner<Pawn>(corpse, true);
        bool added = container.TryAdd(inner, false);
        Check.Equal(true, added, "TestCorpse inner pawn added");
        innerField!.SetValue(corpse, container);
        return corpse;
    }

    private static Pawn OwnedPawn(RimWorld.Faction faction, string? marker, Pawn? owner) {
        var pawn = PawnWith(null);
        typeof(Thing).GetField("factionInt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(pawn, faction);
        if (marker != null) {
            var type = typeof(MagicData).Assembly.GetType("TorannMagic.HediffComp_Undead")!;
            var comp = (HediffComp)Activator.CreateInstance(type, true)!;
            type.GetField("linkedPawn")!.SetValue(comp, owner);
            var hediff = new HediffWithComps { pawn = pawn, def = new HediffDef { defName = marker }, comps = [comp] };
            comp.parent = hediff;
            pawn.health.hediffSet.hediffs.Add(hediff);
        }
        return pawn;
    }

    private static void Fresh(FleshProgress data) {
        Check.NotNull(data, "initial data"); Check.Equal(1, data.Level, "initial level");
        Check.Equal(0f, data.Experience, "initial XP"); Check.Equal(0, data.SkillPoints, "initial points");
        Check.Equal(20f, data.Thirst, "initial thirst"); Check.Equal(1, data.GetRank(FleshSkill.Devour), "free rank");
        foreach (FleshSkill skill in Enum.GetValues<FleshSkill>().Where(s => s != FleshSkill.Devour)) Check.Equal(0, data.GetRank(skill), "other initial rank");
    }
    private static Pawn PawnWith(string? marker) {
        var def = (ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.race = new RaceProperties();
        var pawn = new Pawn { def = def };
        pawn.health = new Pawn_HealthTracker(pawn);
        if (marker != null) pawn.health.hediffSet.hediffs.Add(new Hediff { pawn = pawn, def = new HediffDef { defName = marker } });
        return pawn;
    }
    public sealed class RepositoryEnvelope : IExposable {
        private readonly Pawn pawn;
        public RepositoryEnvelope(Pawn pawn) { this.pawn = pawn; }
        public void ExposeData() => FleshRepository.Expose(pawn);
    }
    private static string Save(RuntimeFixture fixture, Pawn pawn) {
        string path = Path.Combine(fixture.WorkingDirectory, "flesh-save.xml");
        var envelope = new RepositoryEnvelope(pawn);
        try { Scribe.saver.InitSaving(path, "regression"); Scribe_Deep.Look(ref envelope, "data", pawn); Scribe.saver.FinalizeSaving(); }
        finally { Scribe.ForceStop(); }
        return File.ReadAllText(path);
    }
    private static void Load(RuntimeFixture fixture, string xml, Pawn pawn) {
        string path = Path.Combine(fixture.WorkingDirectory, "flesh-load.xml"); File.WriteAllText(path, xml);
        RepositoryEnvelope? envelope = null;
        try { Scribe.loader.InitLoading(path); Scribe_Deep.Look(ref envelope, "data", pawn); Scribe.loader.FinalizeLoading(); }
        finally { Scribe.ForceStop(); }
        Check.NotNull(envelope, "loaded envelope");
    }
}
