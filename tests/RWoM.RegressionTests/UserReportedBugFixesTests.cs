using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.ModOptions;
using TorannMagic.TMDefs;
using Verse;

namespace RWoM.RegressionTests;

internal static class UserReportedBugFixesTests
{
    public static bool SkipPhysiology() => false;

    private sealed class HealthCheckPatchScope : IDisposable
    {
        private readonly Type harmonyType;
        private readonly object instance;
        private readonly string id;

        public HealthCheckPatchScope()
        {
            var asm = Assembly.Load("0Harmony");
            harmonyType = asm.GetType("HarmonyLib.Harmony")!;
            id = "rwom.regression.userbugfixes." + Guid.NewGuid();
            instance = Activator.CreateInstance(harmonyType, id)!;
            var prefix = Activator.CreateInstance(
                asm.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(UserReportedBugFixesTests).GetMethod(nameof(SkipPhysiology))!)!;
            harmonyType.GetMethod("Patch")!.Invoke(instance,
                [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), prefix, null, null, null]);
        }

        public void Dispose() => harmonyType.GetMethod("UnpatchAll")!.Invoke(instance, [id]);
    }

    private static ThingDef MakeBookDef(string name)
    {
        var d = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        d.defName = name;
        d.label = name;
        d.thingClass = typeof(ThingWithComps);
        d.comps = new List<CompProperties>();
        d.category = ThingCategory.Item;
        d.destroyable = true;
        d.stackLimit = 75;
        d.drawerType = DrawerType.RealtimeOnly;
        return d;
    }

    private static ThingWithComps AddBookToInventory(Pawn pawn, ThingDef def, int count = 2)
    {
        pawn.inventory ??= new Pawn_InventoryTracker(pawn);
        var book = new ThingWithComps { def = def, stackCount = count };
        Check.Equal(true, pawn.inventory.innerContainer.TryAdd(book), "inventory receives book " + def.defName);
        return book;
    }

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("UserBugFixes.CE.EquipmentCacheXmlAndSmokeRewardFallback", CeEquipmentCacheAndSmokeRewardFallback);
        yield return new("UserBugFixes.Beta.ShardExtractionRemovesVocationStateAndBridges", ShardExtractionRemovesVocationStateAndBridges);
        yield return new("UserBugFixes.Beta.BookOfQuestionFullBookAndCustomBaseBook", BookOfQuestionFullBookAndCustomBaseBook);
        yield return new("UserBugFixes.Beta.TurnOffBetaMigratesMagesAndCleansOrphans", TurnOffBetaMigratesMagesAndCleansOrphans);
        yield return new("UserBugFixes.Undead.ApparelPolicyIndependentFilterAndNoSlaveLoop", UndeadApparelPolicyIndependentFilterAndNoSlaveLoop);
        yield return new("UserBugFixes.Ideology.MagicHoodsRobesCloaksAndVoidSeekerRole", IdeologyMagicHoodsRobesCloaksAndVoidSeekerRole);
        yield return new("UserBugFixes.ColonyAtlas.SaveLoadReplacesPreLoadCachedInstance", ColonyAtlasSaveLoadReplacesPreLoadCachedInstance);
        yield return new("UserBugFixes.Timing.WarmupSliderScalesStanceBothWhenInlinedAndNonInlined", WarmupSliderScalesStanceBothWhenInlinedAndNonInlined);
        yield return new("UserBugFixes.Spirit.OriginalClassMightLevelUpHostedTomesScrollsAndAscension", SpiritOriginalClassMightLevelUpHostedTomesScrollsAndAscension);
        yield return new("UserBugFixes.Gizmo.EnergyStatusLayoutShieldSpacingAndAtlasResourceCaps", EnergyStatusLayoutShieldSpacingAndAtlasResourceCaps);
        yield return new("UserBugFixes.Wayfarer.FieldTrainingLegionUnlockBetaCopyAndCantripsFloor", WayfarerFieldTrainingLegionUnlockBetaCopyAndCantripsFloor);
        yield return new("UserBugFixes.Ui.ColonyAtlasWidthSliderAndStandaloneModGuide", ColonyAtlasWidthSliderAndStandaloneModGuide);
        yield return new("UserBugFixes.ColonyAtlas.ColdBootSatellitePersistenceAndGravshipNonHomeMaps", ColonyAtlasColdBootSatellitePersistenceAndGravshipNonHomeMaps);
        yield return new("UserBugFixes.Targeting.TechnoTurretGrassConduitDeployAndReverseTimeWalkToRange", TechnoTurretGrassConduitDeployAndReverseTimeWalkToRange);
        yield return new("UserBugFixes.Targeting.UnifiedLosSyncTwoClickApproachConfirmAndKureAuditFixes", UnifiedLosSyncTwoClickApproachConfirmAndKureAuditFixes);
        yield return new("UserBugFixes.CovenAndGolems.DarkCovenTieredLoadoutsAndStrawWoodGolemWorkbenches", DarkCovenTieredLoadoutsAndStrawWoodGolemWorkbenches);
        yield return new("UserBugFixes.BalancePatch.TwentyFourClassBalancePatch17", TwentyFourClassBalancePatch17);
        yield return new("UserBugFixes.Undead.MasterAutoDevourStopFeastValuableCorpseProtectionAndCapacitySummary", MasterAutoDevourStopFeastValuableCorpseProtectionAndCapacitySummary);
        yield return new("UserBugFixes.Classic.ArcaneTomesSunlightScrollAndWandererCantripSkills", ClassicArcaneTomesSunlightScrollAndWandererCantripSkills);
        yield return new("UserBugFixes.Factions.PerFactionClassWeightsPresetsScribeAndWeightedRolls", PerFactionClassWeightsPresetsScribeAndWeightedRolls);
        yield return new("UserBugFixes.WeatherMage.UpgradesFrontNeutralToggleRainmakerGuardAndAscension", WeatherMageUpgradesFrontNeutralToggleRainmakerGuardAndAscension);
        yield return new("UserBugFixes.Spirit.PossessionProjectsMentalTraitsSuppressesHostMentalKeepsPhysicalAndRestores", SpiritPossessionProjectsMentalTraitsSuppressesHostMentalKeepsPhysicalAndRestores);
        yield return new("UserBugFixes.Batch.RoyaltySeniorityLichMassConsumeAndWeatherFrontIntensity", RoyaltySeniorityLichMassConsumeAndWeatherFrontIntensity);
        yield return new("UserBugFixes.Batch.ShadowTurretAutocastAndAbilityIcons", ShadowTurretAutocastAndAbilityIcons);
        yield return new("UserBugFixes.Multiclass.CircleRitualInsightGemsAscensionCapAndClassicParity", MulticlassCircleRitualInsightGemsAscensionCapAndClassicParity);
        yield return new("UserBugFixes.Undead.PolicyRetentionApparelModdedWeaponWorkAndDroppedGear", UndeadPolicyRetentionApparelModdedWeaponWorkAndDroppedGear);
        yield return new("UserBugFixes.Icons.ClassicIconThemeToggleOverridesAndScribeDefaultNew", ClassicIconThemeToggleOverridesAndScribeDefaultNew);
        yield return new("UserBugFixes.Localization.EightLanguageCompleteXmlAndKeyedParity", EightLanguageCompleteXmlAndKeyedParity);
        yield return new("UserBugFixes.Batch93.ChronomancerVfxRitualSurgeBioferriteArcanistAndPerspectiveShift", ChronomancerVfxRitualSurgeBioferriteArcanistAndPerspectiveShift);
        yield return new("UserBugFixes.Wiki.AetherEngineeringProstheticsReactionsDeviceGuidesCodexAnd8LanguageParity", WikiAetherEngineeringProstheticsReactionsDeviceGuidesCodexAnd8LanguageParity);
        yield return new("UserBugFixes.Classic.PhaseStrikeReachHighlightAndElixirPermanentScarHealing", PhaseStrikeReachHighlightAndElixirPermanentScarHealing);
    }

    private static void CeEquipmentCacheAndSmokeRewardFallback(RuntimeFixture f)
    {
        string patchPath = Path.Combine(IntegrationPackageTests.Root(f), "v1.7/CombatExtendedCompat/Patches/GuildTrade.xml");
        Check.Equal(true, File.Exists(patchPath), "CE GuildTrade patch exists");
        var doc = XDocument.Load(patchPath);
        var xml = doc.ToString();
        Check.Equal(true, xml.Contains("TM_Permit_AssassinGuild_EquipmentCache") && xml.Contains("Gun_SmokeLauncher"),
            "CE patch guards and replaces Gun_SmokeLauncher in TM_Permit_AssassinGuild_EquipmentCache");
        Check.Equal(true, xml.Contains("CE_Weapon_GrenadeSmoke") && xml.Contains("Apparel_SmokepopBelt"),
            "CE patch provides CE smoke grenade and smokepop belt fallback");
        Check.Equal(true, doc.Root!.Elements("Operation").All(op => (string?)op.Attribute("Class") == "PatchOperationConditional"),
            "top-level CE guild operations are conditional so missing Royalty never errors");

        string? royaltyDll = Environment.GetEnvironmentVariable("RWOM_ROYALTY_ADAPTER");
        if (!string.IsNullOrEmpty(royaltyDll) && File.Exists(royaltyDll))
        {
            var asm = Assembly.LoadFrom(royaltyDll);
            var rewardsType = asm.GetType("TorannMagic.Royalty.FactionContractRewards", throwOnError: true)!;
            var smokeMethod = rewardsType.GetMethod("SmokeEquipmentReward", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;

            var oldDefs = DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
            try
            {
                DefDatabase<ThingDef>.Clear();
                var ceSmoke = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                ceSmoke.defName = "CE_Weapon_GrenadeSmoke";
                DefDatabase<ThingDef>.Add(ceSmoke);

                var tuple = (ThingDefCount)smokeMethod.Invoke(null, null)!;
                Check.Same(ceSmoke, tuple.ThingDef, "when Gun_SmokeLauncher is removed by CE, quest reward falls back to CE_Weapon_GrenadeSmoke");
                Check.Equal(5, tuple.Count, "CE smoke grenade reward count is 5");

                DefDatabase<ThingDef>.Clear();
                var belt = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                belt.defName = "Apparel_SmokepopBelt";
                DefDatabase<ThingDef>.Add(belt);

                var fallbackTuple = (ThingDefCount)smokeMethod.Invoke(null, null)!;
                Check.Same(belt, fallbackTuple.ThingDef, "falls back to Apparel_SmokepopBelt if neither launcher nor CE smoke exists");
                Check.Equal(1, fallbackTuple.Count, "smokepop belt reward count is 1");
            }
            finally
            {
                DefDatabase<ThingDef>.Clear();
                foreach (var d in oldDefs) DefDatabase<ThingDef>.Add(d);
            }
        }
    }

    private static void ShardExtractionRemovesVocationStateAndBridges(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        var oldGame = Current.Game;
        var oldMagicHd = TorannMagicDefOf.TM_MagicUserHD;
        var oldTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());

            DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "BugfixExtractCap" });
            var vocMage = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage")
                ?? new TraitDef { defName = "TM_VocationMage", degreeDatas = [new TraitDegreeData { degree = 0, label = "mage" }] };
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage") == null) DefDatabase<TraitDef>.Add(vocMage);

            var markerDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ClassDiscipline")
                ?? new HediffDef { defName = "TM_ClassDiscipline", hediffClass = typeof(Hediff_ClassDiscipline), initialSeverity = 1f };
            if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_ClassDiscipline") == null) DefDatabase<HediffDef>.Add(markerDef);

            TorannMagicDefOf.TM_MagicUserHD = new HediffDef { defName = "TM_MagicUserHD_ExtractTest", hediffClass = typeof(Hediff), initialSeverity = 1f };

            var p = GrimoireProgressionTests.PawnWithComps(true, false);
            p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ExtractCore", hitPoints = 40 } } };
            var prog = new CompClassProgression { parent = p.pawn };
            p.pawn.AllComps.Add(prog);
            var know = new AbilityKnowledgeComp { parent = p.pawn };
            p.pawn.AllComps.Add(know);
            p.pawn.abilities = new Pawn_AbilityTracker(p.pawn);

            Check.Equal(true, prog.BeginNewProgression(Vocation.Mage), "begin Beta mage");
            Check.Equal(true, prog.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic), "add fire foundation");
            p.pawn.story.traits.allTraits.Add(new Trait(vocMage, 0));
            HealthUtility.AdjustSeverity(p.pawn, TorannMagicDefOf.TM_MagicUserHD, 1f);
            prog.SynchronizeHealthDisplay();
            know.GetOrCreate("rwom.tm_firebolt", 0).learned = true;

            Check.Equal(true, p.pawn.story.traits.HasTrait(vocMage), "precondition: has mage vocation trait");
            Check.Equal(1, p.pawn.health.hediffSet.hediffs.OfType<Hediff_ClassDiscipline>().Count(), "precondition: has discipline marker");

            TM_DebugTools.RemoveClass(p.pawn);

            Check.Equal(false, p.pawn.story.traits.HasTrait(vocMage), "RemoveClass removes TM_VocationMage trait");
            Check.Equal(true, prog.State == null, "RemoveClass clears CompClassProgression.State");
            Check.Equal(0, p.pawn.health.hediffSet.hediffs.OfType<Hediff_ClassDiscipline>().Count(), "RemoveClass removes Hediff_ClassDiscipline");
            Check.Equal(false, p.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_MagicUserHD), "RemoveClass removes TM_MagicUserHD");
            Check.Equal(0, know.Spells.Count, "RemoveClass clears AbilityKnowledgeComp spells");
            Check.Equal(false, p.pawn.GetCompAbilityUserMagic().IsMagicUser, "pawn is no longer a magic user");
        }
        finally
        {
            Current.Game = oldGame;
            TorannMagicDefOf.TM_MagicUserHD = oldMagicHd;
            DefDatabase<TraitDef>.Clear(); foreach (var d in oldTraits) DefDatabase<TraitDef>.Add(d);
            DefDatabase<HediffDef>.Clear(); foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);
            DefDatabase<PawnCapacityDef>.Clear(); foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
        }
    }

    private static void BookOfQuestionFullBookAndCustomBaseBook(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        var oldGame = Current.Game;
        var oldQuestion = TorannMagicDefOf.BookOfQuestion;
        var oldClasses = TM_ClassUtility.CustomClasses;
        var oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        var oldAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading.Select(d => (d, d.abilityClass, d.shouldInitialize)).ToArray();
        var oldDesignations = DefDatabase<DesignationDef>.AllDefsListForReading.ToArray();
        var invalidate = typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)!;
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "BugfixBookDesignation" });
            map.designationManager = new DesignationManager(map);
            map.listerMergeables = new ListerMergeables(map);
            map.reservationManager = new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            GrimoireProgressionTests.Set(Current.Game, "maps", new List<Map> { map });

            foreach (var (ab, _, _) in oldAbilities)
            {
                ab.abilityClass = typeof(AbilityUser.PawnAbility);
                ab.shouldInitialize = true;
            }

            var node = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml"))
                .Root!.Elements().Single(e => (string?)e.Element("profileId") == "rwom.fire");
            var tornFireDef = MakeBookDef("Torn_BookOfInnerFire");
            var fullFireDef = MakeBookDef("BookOfInnerFire");
            var masterFireDef = MakeBookDef("TM_MasterTomeFire");
            var fireProfile = new ClassDisciplineDef
            {
                defName = "BugfixBookFireProfile",
                profileId = "rwom.fire",
                domain = DisciplineDomain.Magic,
                legacyTrait = TorannMagicDefOf.InnerFire,
                magicPowerList = "magicPowerIF",
                foundationBook = tornFireDef,
                adeptBook = fullFireDef,
                adeptTrialId = node.Element("adeptTrialId")!.Value,
                masterBook = masterFireDef,
                masterTrialId = node.Element("masterTrialId")!.Value,
                spells = node.Element("spells")!.Elements().Select(e => new DisciplineSpell
                {
                    ability = DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value),
                    stage = Enum.Parse<InitiationStage>(e.Element("stage")!.Value)
                }).ToList()
            };
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(fireProfile);
            TM_ClassUtility.CustomClasses = [];
            invalidate.Invoke(null, null);

            static (Pawn pawn, CompClassProgression prog) SpawnedBetaMage()
            {
                var p = GrimoireProgressionTests.PawnWithComps(true, false);
                p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "BookTestCore", hitPoints = 40 } } };
                GrimoireProgressionTests.Set(p.pawn, "mapIndexOrState", (sbyte)0);
                var prog = new CompClassProgression { parent = p.pawn };
                p.pawn.AllComps.Add(prog);
                Check.Equal(true, prog.BeginNewProgression(Vocation.Mage), "begin Beta mage");
                return (p.pawn, prog);
            }

            // 1. Full adeptBook ("BookOfInnerFire") initiates Foundation when pawn has 0 disciplines!
            var (caster1, prog1) = SpawnedBetaMage();
            var fullFireBook = AddBookToInventory(caster1, fullFireDef, 2);
            var learnMagic = new CompUseEffect_LearnMagic { parent = fullFireBook };
            Check.Equal(true, learnMagic.CanBeUsedBy(caster1).Accepted, "uninitiated Beta mage can read Full BookOfInnerFire for Foundation");
            learnMagic.DoEffect(caster1);
            Check.Equal(1, fullFireBook.stackCount, "reading Full book consumes 1 copy");
            Check.Equal(InitiationStage.Foundation, prog1.State.Find("rwom.fire").Stage, "Full book grants Foundation to uninitiated Beta mage");
            Check.Equal(false, ClassInitiation.CompleteBook(caster1, fullFireBook), "once initiated, second Full book still requires Adept trial");

            // 2. BookOfQuestion ("Arcane Script: ???" from Unfinished Torn Script) initiates a random Foundation class!
            var (caster2, prog2) = SpawnedBetaMage();
            var questionDef = MakeBookDef("BookOfQuestion");
            TorannMagicDefOf.BookOfQuestion = questionDef;
            var questionBook = AddBookToInventory(caster2, questionDef, 2);
            var learnQuestion = new CompUseEffect_LearnMagic { parent = questionBook };
            Check.Equal(true, learnQuestion.CanBeUsedBy(caster2).Accepted, "Beta mage can activate BookOfQuestion");
            learnQuestion.DoEffect(caster2);
            Check.Equal(1, questionBook.stackCount, "BookOfQuestion consumes 1 copy");
            Check.Equal(1, prog2.State.Disciplines.Count, "BookOfQuestion grants a Beta Foundation discipline");

            // 3. Base TM_CustomClass book works on Beta mage!
            var (caster3, prog3) = SpawnedBetaMage();
            var customTrait = new TraitDef { defName = "TM_TestBaseCustomMage", degreeDatas = [new TraitDegreeData { degree = 0, label = "ChronoWeaver" }] };
            var customBookDef = MakeBookDef("BookOf_TestBaseCustomMage");
            var customClass = new TM_CustomClass
            {
                classTrait = customTrait,
                traitDegree = 0,
                isMage = true,
                isAdvancedClass = false,
                fullScript = customBookDef,
                classMageAbilities = [TorannMagicDefOf.TM_Firebolt]
            };
            TM_ClassUtility.CustomClasses = [customClass];
            invalidate.Invoke(null, null);
            var customBook = AddBookToInventory(caster3, customBookDef, 2);
            var learnCustom = new CompUseEffect_LearnMagic { parent = customBook };
            Check.Equal(true, learnCustom.CanBeUsedBy(caster3).Accepted, "Beta mage can read base TM_CustomClass book");
            learnCustom.DoEffect(caster3);
            Check.Equal(1, customBook.stackCount, "base custom book consumes 1 copy");
            Check.NotNull(prog3.State.Find("custom.TM_TestBaseCustomMage"), "base custom class enrolled in Beta state");
        }
        finally
        {
            Current.Game = oldGame;
            TorannMagicDefOf.BookOfQuestion = oldQuestion;
            TM_ClassUtility.CustomClasses = oldClasses;
            invalidate.Invoke(null, null);
            DefDatabase<ClassDisciplineDef>.Clear(); foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            DefDatabase<DesignationDef>.Clear(); foreach (var d in oldDesignations) DefDatabase<DesignationDef>.Add(d);
            foreach (var (ab, cls, init) in oldAbilities) { ab.abilityClass = cls; ab.shouldInitialize = init; }
        }
    }

    private static void TurnOffBetaMigratesMagesAndCleansOrphans(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        var oldGame = Current.Game;
        var oldEnabled = ClassProgressionFeature.Enabled;
        var oldMagicHd = TorannMagicDefOf.TM_MagicUserHD;
        var oldMana = TorannMagicDefOf.TM_Mana;
        var oldGifted = TorannMagicDefOf.TM_Gifted;
        var oldTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        var oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());

            DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "BugfixBetaOffCap" });
            var vocMage = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage")
                ?? new TraitDef { defName = "TM_VocationMage", degreeDatas = [new TraitDegreeData { degree = 0, label = "mage" }] };
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage") == null) DefDatabase<TraitDef>.Add(vocMage);

            TorannMagicDefOf.TM_Gifted = DefDatabase<TraitDef>.GetNamedSilentFail("TM_Gifted")
                ?? new TraitDef { defName = "TM_Gifted", degreeDatas = [new TraitDegreeData { degree = 0, label = "magically gifted" }] };
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_Gifted") == null) DefDatabase<TraitDef>.Add(TorannMagicDefOf.TM_Gifted);
            TorannMagicDefOf.TM_Mana = new NeedDef { defName = "BugfixMana", needClass = typeof(Need_Mana), onlyIfCausedByHediff = true };
            TorannMagicDefOf.TM_MagicUserHD = new HediffDef
            {
                defName = "BugfixMagicUserHD",
                hediffClass = typeof(Hediff),
                initialSeverity = 1f,
                stages = [new HediffStage { enablesNeeds = [TorannMagicDefOf.TM_Mana] }]
            };
            DefDatabase<HediffDef>.Add(TorannMagicDefOf.TM_MagicUserHD);

            if (ClassIdentity.Profile("rwom.fire") == null)
            {
                DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                {
                    defName = "BugfixFireProfile",
                    profileId = "rwom.fire",
                    domain = DisciplineDomain.Magic,
                    legacyTrait = TorannMagicDefOf.InnerFire
                });
            }

            var rollbackType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.BetaRollbackMigration", throwOnError: true)!;
            var migrateMethod = rollbackType.GetMethod("TryMigratePawn", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            var grantMageStart = typeof(ClassInitiation).GetMethod("TryGrantStartingFoundation", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            var grantWarriorStart = typeof(JobDriver_GladiatorInitiation).GetMethod("TryGrantRolledFoundation", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;

            // Pawn A: Active Beta Fire Mage with level 5 & points
            ClassProgressionFeature.Enabled = true;
            var mageTuple = GrimoireProgressionTests.PawnWithComps(true, false);
            mageTuple.pawn.kindDef = new PawnKindDef { defName = "BetaOffColonist" };
            mageTuple.pawn.ageTracker = new Pawn_AgeTracker(mageTuple.pawn);
            mageTuple.pawn.mindState = new Verse.AI.Pawn_MindState(mageTuple.pawn);
            mageTuple.pawn.def.race.lifeStageAges = [new LifeStageAge { minAge = 0, def = new LifeStageDef { defName = "BetaOffAdult", developmentalStage = DevelopmentalStage.Adult } }];
            GrimoireProgressionTests.Set(mageTuple.pawn.ageTracker, "cachedLifeStageIndex", 0);
            mageTuple.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "BetaOffBodyA", hitPoints = 40 } } };
            var mageProg = new CompClassProgression { parent = mageTuple.pawn };
            mageTuple.pawn.AllComps.Add(mageProg);
            mageProg.BeginNewProgression(Vocation.Mage);
            mageProg.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic);
            mageTuple.pawn.story.traits.allTraits.Add(new Trait(vocMage, 0));
            mageTuple.magic.MagicData.MagicUserLevel = 5;
            mageTuple.magic.MagicData.MagicAbilityPoints = 4;
            mageTuple.magic.MagicData.MagicPowersIF[0].learned = true;
            HealthUtility.AdjustSeverity(mageTuple.pawn, TorannMagicDefOf.TM_MagicUserHD, 1f);

            // Pawn B: Uninitiated Beta "mage" (0 disciplines) with TM_MagicUserHD and Bio spell
            var noviceTuple = GrimoireProgressionTests.PawnWithComps(true, false);
            noviceTuple.pawn.kindDef = mageTuple.pawn.kindDef;
            noviceTuple.pawn.ageTracker = new Pawn_AgeTracker(noviceTuple.pawn);
            noviceTuple.pawn.mindState = new Verse.AI.Pawn_MindState(noviceTuple.pawn);
            noviceTuple.pawn.def.race.lifeStageAges = mageTuple.pawn.def.race.lifeStageAges;
            GrimoireProgressionTests.Set(noviceTuple.pawn.ageTracker, "cachedLifeStageIndex", 0);
            noviceTuple.pawn.def.race.body = mageTuple.pawn.def.race.body;
            var noviceProg = new CompClassProgression { parent = noviceTuple.pawn };
            noviceTuple.pawn.AllComps.Add(noviceProg);
            var noviceKnow = new AbilityKnowledgeComp { parent = noviceTuple.pawn };
            noviceTuple.pawn.AllComps.Add(noviceKnow);
            noviceTuple.pawn.abilities = new Pawn_AbilityTracker(noviceTuple.pawn);
            noviceProg.BeginNewProgression(Vocation.Mage);
            noviceTuple.pawn.story.traits.allTraits.Add(new Trait(vocMage, 0));
            HealthUtility.AdjustSeverity(noviceTuple.pawn, TorannMagicDefOf.TM_MagicUserHD, 1f);
            noviceKnow.GetOrCreate("rwom.tm_cantrips", 0).learned = true;

            // Turn OFF Beta Progression!
            ClassProgressionFeature.Enabled = false;
            Check.Equal(true, (bool)migrateMethod.Invoke(null, [mageTuple.pawn])!, "active Beta Fire Mage migrated to Classic");
            Check.Equal(true, mageTuple.pawn.story.traits.HasTrait(TorannMagicDefOf.InnerFire), "Fire Mage gained Classic InnerFire trait");
            Check.Equal(false, mageTuple.pawn.story.traits.HasTrait(vocMage), "Fire Mage lost TM_VocationMage");
            Check.Equal(true, mageTuple.magic.IsMagicUser, "Fire Mage remains IsMagicUser in Classic mode");
            Check.Equal(5, mageTuple.magic.MagicData.MagicUserLevel, "Fire Mage preserved level 5");
            Check.Equal(4, mageTuple.magic.MagicData.MagicAbilityPoints, "Fire Mage preserved ability points");
            Check.Equal(true, mageTuple.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_MagicUserHD), "Fire Mage kept TM_MagicUserHD");

            Check.Equal(true, (bool)migrateMethod.Invoke(null, [noviceTuple.pawn])!, "uninitiated Beta mage migrated to TM_Gifted");
            Check.Equal(false, noviceTuple.pawn.story.traits.HasTrait(vocMage), "novice lost TM_VocationMage");
            Check.Equal(true, noviceTuple.pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted), "novice regained TM_Gifted so they can use Classic books");
            Check.Equal(false, noviceTuple.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_MagicUserHD), "novice lost orphaned TM_MagicUserHD");
            Check.Equal(0, noviceKnow.Spells.Count, "novice Bio spell knowledge cleared");

            // Also verify PawnGenerator entry points refuse Beta foundation when Enabled == false
            var genTuple = GrimoireProgressionTests.PawnWithComps(false, false);
            var genProg = new CompClassProgression { parent = genTuple.pawn };
            genTuple.pawn.AllComps.Add(genProg);
            Check.Equal(false, (bool)grantMageStart.Invoke(null, [genTuple.pawn, TorannMagicDefOf.InnerFire])!,
                "disabled Beta never grants TM_VocationMage during character creation");
            Check.Equal(false, (bool)grantWarriorStart.Invoke(null, [genTuple.pawn, TorannMagicDefOf.Gladiator])!,
                "disabled Beta never grants TM_VocationWarrior during character creation");
            Check.Equal(false, CustomClassProgression.TryGrantStartingFoundation(genTuple.pawn, TorannMagicDefOf.InnerFire),
                "disabled Beta never grants custom Beta foundation during character creation");
        }
        finally
        {
            ClassProgressionFeature.Enabled = oldEnabled;
            Current.Game = oldGame;
            TorannMagicDefOf.TM_MagicUserHD = oldMagicHd;
            TorannMagicDefOf.TM_Mana = oldMana;
            TorannMagicDefOf.TM_Gifted = oldGifted;
            DefDatabase<TraitDef>.Clear(); foreach (var d in oldTraits) DefDatabase<TraitDef>.Add(d);
            DefDatabase<HediffDef>.Clear(); foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);
            DefDatabase<PawnCapacityDef>.Clear(); foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
            DefDatabase<ClassDisciplineDef>.Clear(); foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
        }
    }

    private static void UndeadApparelPolicyIndependentFilterAndNoSlaveLoop(RuntimeFixture f)
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(ThingCategoryDefOf));
        var oldGame = Current.Game;
        var oldApparelCat = ThingCategoryDefOf.Apparel;
        bool oldCatDbInit = ThingCategoryNodeDatabase.initialized;
        var oldActiveLang = LanguageDatabase.activeLanguage;
        var oldDefaultLang = LanguageDatabase.defaultLanguage;
        try
        {
            var language = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            language.folderName = "English";
            GrimoireProgressionTests.Set(language, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(language, "workerInt", new LanguageWorker_English());
            language.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["ApparelPolicy"] = new() { key = "ApparelPolicy", value = "Apparel policy" },
                ["TM_UndeadVerbatum"] = new() { key = "TM_UndeadVerbatum", value = "Undead" }
            };
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = language;
            ThingCategoryNodeDatabase.initialized = true;

            var cat = (ThingCategoryDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingCategoryDef));
            cat.defName = "Apparel";
            cat.label = "Apparel";
            cat.childCategories = new List<ThingCategoryDef>();
            cat.childThingDefs = new List<ThingDef>();
            cat.childSpecialFilters = new List<SpecialThingFilterDef>();
            GrimoireProgressionTests.Set(cat, "allChildThingDefsCached", new HashSet<ThingDef>());
            ThingCategoryDefOf.Apparel = cat;

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var outfitDb = (OutfitDatabase)RuntimeHelpers.GetUninitializedObject(typeof(OutfitDatabase));
            var outfitsList = new List<ApparelPolicy>();
            typeof(OutfitDatabase).GetField("outfits", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(outfitDb, outfitsList);

            var anything = new ApparelPolicy(1, "Anything") { filter = new ThingFilter() };
            outfitsList.Add(anything);
            Current.Game.outfitDatabase = outfitDb;

            Constants.SetUndeadApparelPolicy();
            var undeadPolicy = Constants.GetUndeadApparelPolicy();
            Check.NotNull(undeadPolicy, "Undead apparel policy created");
            Check.Equal(false, ReferenceEquals(undeadPolicy.filter, anything.filter),
                "Undead apparel policy has its own ThingFilter and never aliases DefaultOutfit().filter");

            // Simulate a legacy save where existingPolicy.filter was aliased to DefaultOutfit().filter:
            undeadPolicy.filter = anything.filter;
            Check.Equal(true, ReferenceEquals(undeadPolicy.filter, anything.filter), "simulated legacy filter aliasing");
            Constants.SetUndeadApparelPolicy();
            Check.Equal(false, ReferenceEquals(Constants.GetUndeadApparelPolicy().filter, anything.filter),
                "SetUndeadApparelPolicy heals legacy shared ThingFilter reference");

            // Verify HediffComp_Undead Initialize preserves player-selected ApparelPolicy via reflection
            var undeadCompType = typeof(TorannMagicMod).Assembly.GetType("TorannMagic.HediffComp_Undead", throwOnError: true)!;
            var customOutfit = new ApparelPolicy(2, "Soldier") { filter = new ThingFilter() };
            outfitsList.Add(customOutfit);
            var p = GrimoireProgressionTests.PawnWithComps(false, false).pawn;
            p.outfits = (Pawn_OutfitTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_OutfitTracker));
            typeof(Pawn_OutfitTracker).GetField("pawn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(p.outfits, p);
            p.outfits.CurrentApparelPolicy = customOutfit;

            var comp = (HediffComp)Activator.CreateInstance(undeadCompType)!;
            var hd = new HediffWithComps { pawn = p, def = TorannMagicDefOf.TM_UndeadHD ?? new HediffDef { defName = "TM_UndeadHD" } };
            comp.parent = hd;
            undeadCompType.GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(comp, null);
            Check.Same(customOutfit, p.outfits.CurrentApparelPolicy, "Undead Initialize preserves player-selected ApparelPolicy");
        }
        finally
        {
            Current.Game = oldGame;
            ThingCategoryDefOf.Apparel = oldApparelCat;
            ThingCategoryNodeDatabase.initialized = oldCatDbInit;
            LanguageDatabase.activeLanguage = oldActiveLang;
            LanguageDatabase.defaultLanguage = oldDefaultLang;
        }
    }

    private sealed class IdeologyApparelPatchScope : IDisposable
    {
        private readonly Type harmonyType;
        private readonly object instance;
        private readonly string id;

        public IdeologyApparelPatchScope()
        {
            var asm = Assembly.Load("0Harmony");
            harmonyType = asm.GetType("HarmonyLib.Harmony")!;
            id = "rwom.regression.ideologyapparel." + Guid.NewGuid();
            instance = Activator.CreateInstance(harmonyType, id)!;
            var createProcessor = harmonyType.GetMethod("CreateClassProcessor", [typeof(Type)])!;
            foreach (var name in new[]
                     {
                         "TorannMagic.Ideology.Patch_ApparelRequirement_IsMet",
                         "TorannMagic.Ideology.Patch_ApparelRequirement_ApparelMeetsRequirement",
                         "TorannMagic.Ideology.Patch_ApparelRequirement_AllowedForPawn",
                         "TorannMagic.Ideology.Patch_ApparelRequirement_RequiredForPawn",
                         "TorannMagic.Ideology.Patch_JobGiver_OptimizeApparel_ApparelScoreRaw",
                         "TorannMagic.Ideology.Patch_Thought_Situational_WearingDesiredApparel_HasApparel",
                         "TorannMagic.Ideology.Patch_PreceptComp_Apparel_AppliesToPawn"
                     })
            {
                var patchClass = typeof(TorannMagicMod).Assembly.GetType(name, throwOnError: true)!;
                var processor = createProcessor.Invoke(instance, [patchClass])!;
                processor.GetType().GetMethod("Patch")!.Invoke(processor, null);
            }
        }

        public void Dispose() => harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(instance, [id]);
    }

    private static void IdeologyMagicHoodsRobesCloaksAndVoidSeekerRole(RuntimeFixture f)
    {
        // 1. Validate TM_Precepts_Role.xml & TM_Apparel.xml fixes
        string roleXmlPath = Path.Combine(f.Repository, "v1.7/Defs/Ideology/Roles/TM_Precepts_Role.xml");
        Check.Equal(true, File.Exists(roleXmlPath), "TM_Precepts_Role.xml exists");
        var roleDoc = XDocument.Load(roleXmlPath);

        var multiBase = roleDoc.Root!.Elements("PreceptDef")
            .First(e => (string?)e.Attribute("Name") == "TM_PreceptRoleMultiBase");
        var multiHoodReq = multiBase.Element("roleApparelRequirements")!.Elements("li")
            .Select(li => li.Element("requirement")!)
            .First(req => req.Element("requiredDefs")?.Elements("li").Any(x => x.Value == "Apparel_HatHood") == true);
        var multiHoodGroups = multiHoodReq.Element("bodyPartGroupsMatchAny")!.Elements("li").Select(x => x.Value).ToList();
        Check.Equal(true, multiHoodGroups.Contains("UpperHead") && multiHoodGroups.Contains("FullHead"),
            "TM_PreceptRoleMultiBase hood requirement matches both UpperHead and FullHead");

        var voidSeeker = roleDoc.Root!.Elements("PreceptDef")
            .First(e => (string?)e.Element("defName") == "TM_IdeoRole_VoidSeeker");
        var voidReqs = voidSeeker.Element("roleApparelRequirements")!.Elements("li").ToList();
        Check.Equal(true, voidReqs.Count >= 10, "TM_IdeoRole_VoidSeeker defines role apparel requirements");
        foreach (var li in voidReqs)
        {
            var req = li.Element("requirement")!;
            bool hasDefs = req.Element("requiredDefs")?.Elements("li").Any(x => !string.IsNullOrWhiteSpace(x.Value)) == true;
            bool hasTags = req.Element("requiredTags")?.Elements("li").Any(x => !string.IsNullOrWhiteSpace(x.Value)) == true;
            Check.Equal(true, hasDefs || hasTags, "every TM_IdeoRole_VoidSeeker apparel requirement has requiredDefs or requiredTags");
        }

        string apparelXmlPath = Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/TM_Apparel.xml");
        var apparelDoc = XDocument.Load(apparelXmlPath);
        var necroBody = apparelDoc.Root!.Elements("ThingDef")
            .First(e => (string?)e.Element("defName") == "TM_Necromancer_Body");
        Check.Equal(true, necroBody.Element("apparel")!.Element("tags")!.Elements("li").Any(x => x.Value == "Robe"),
            "TM_Necromancer_Body includes Robe tag");

        // 2. Validate runtime Harmony equivalence for Ideology role requirements, Royalty cape requirements, and Desired Apparel precepts
        using var patchScope = new IdeologyApparelPatchScope();

        static BodyPartGroupDef MakeGroup(string name)
        {
            var g = (BodyPartGroupDef)RuntimeHelpers.GetUninitializedObject(typeof(BodyPartGroupDef));
            g.defName = name;
            return g;
        }

        var upperHead = MakeGroup("UpperHead");
        var fullHead = MakeGroup("FullHead");
        var torso = MakeGroup("Torso");
        var shoulders = MakeGroup("Shoulders");
        var neck = MakeGroup("Neck");
        var waist = MakeGroup("Waist");
        var legs = MakeGroup("Legs");

        static ThingDef MakeApparelDef(string defName, List<BodyPartGroupDef> groups, List<string> tags)
        {
            var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            td.defName = defName;
            td.label = defName;
            td.thingClass = typeof(Apparel);
            td.category = ThingCategory.Item;
            td.apparel = new ApparelProperties
            {
                bodyPartGroups = groups,
                tags = tags,
                layers = new List<ApparelLayerDef>(),
                gender = Gender.None,
                developmentalStageFilter = DevelopmentalStage.Adult | DevelopmentalStage.Child | DevelopmentalStage.Baby
            };
            return td;
        }

        var vanillaHood = MakeApparelDef("Apparel_HatHood", [upperHead], ["BestowerHood"]);
        var vanillaRobe = MakeApparelDef("Apparel_Robe", [torso, shoulders, legs], ["Robe"]);
        var vanillaCape = MakeApparelDef("Apparel_Cape", [torso], ["Cape", "Royal", "RoyalTier2", "RoyalTier5"]);
        var wizardHat = MakeApparelDef("TM_WizardHat", [upperHead], ["Arcane"]);
        var ancientMail = MakeApparelDef("AncientMail", [torso, shoulders, legs], ["Arcane"]);

        var pawn = GrimoireProgressionTests.PawnWithComps(false, false).pawn;
        pawn.gender = Gender.Male;
        pawn.apparel = (Pawn_ApparelTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_ApparelTracker));
        typeof(Pawn_ApparelTracker).GetField("pawn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(pawn.apparel, pawn);
        var wornOwner = new ThingOwner<Apparel>(pawn.apparel);
        typeof(Pawn_ApparelTracker).GetField("wornApparel", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn.apparel, wornOwner);
        typeof(Pawn_ApparelTracker).GetField("allRequirements", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn.apparel, new List<ApparelRequirementWithSource>());
        typeof(Pawn_ApparelTracker).GetField("activeRequirements", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn.apparel, new List<ApparelRequirement>());
        typeof(Pawn_ApparelTracker).GetField("allRequirementsDirty", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn.apparel, false);
        typeof(Pawn_ApparelTracker).GetField("activeRequirementsDirty", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn.apparel, false);

        void SetWorn(ThingDef def)
        {
            wornOwner.InnerListForReading.Clear();
            var ap = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
            ap.def = def;
            ap.stackCount = 1;
            wornOwner.InnerListForReading.Add(ap);
        }

        // Specialist hood requirement (UpperHead ONLY + requiredDefs=[Apparel_HatHood]) — reproduces existing saves too!
        var specialistHoodReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [upperHead],
            requiredDefs = [vanillaHood]
        };

        foreach (string hoodName in new[] { "ArcaneHood", "TM_HoodOfProtection", "TM_DiscipleHood", "HoodOfMadness", "TM_Necromancer_Hood", "TM_DreamcatcherCoronet" })
        {
            var magicHood = MakeApparelDef(hoodName, [fullHead], ["Arcane"]);
            SetWorn(magicHood);
            Check.Equal(true, specialistHoodReq.IsMet(pawn), $"{hoodName} satisfies Specialist UpperHead-only Apparel_HatHood IsMet");
            Check.Equal(true, specialistHoodReq.ApparelMeetsRequirement(magicHood, allowUnmatched: false), $"{hoodName} satisfies ApparelMeetsRequirement");
            Check.Equal(true, specialistHoodReq.AllowedForPawn(pawn, magicHood), $"{hoodName} satisfies AllowedForPawn");
            Check.Equal(true, specialistHoodReq.RequiredForPawn(pawn, magicHood), $"{hoodName} satisfies RequiredForPawn");
        }

        SetWorn(wizardHat);
        Check.Equal(false, specialistHoodReq.IsMet(pawn), "TM_WizardHat does NOT falsely satisfy Apparel_HatHood IsMet");
        Check.Equal(false, specialistHoodReq.RequiredForPawn(pawn, wizardHat), "TM_WizardHat does NOT falsely satisfy RequiredForPawn");

        // Robe requirement (requiredDefs=[Apparel_Robe])
        var robeReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [torso, neck, shoulders, legs],
            requiredDefs = [vanillaRobe]
        };
        foreach (string robeName in new[] { "DarkRobe", "TM_DiscipleRobe", "ArchMageRobe", "TM_DreamcatcherBuckskin", "TM_Necromancer_Body" })
        {
            var magicRobe = MakeApparelDef(robeName, [torso, shoulders, legs, waist], ["Robe", "Arcane"]);
            SetWorn(magicRobe);
            Check.Equal(true, robeReq.IsMet(pawn), $"{robeName} satisfies Apparel_Robe IsMet");
            Check.Equal(true, robeReq.AllowedForPawn(pawn, magicRobe), $"{robeName} satisfies Apparel_Robe AllowedForPawn");
            Check.Equal(true, robeReq.RequiredForPawn(pawn, magicRobe), $"{robeName} satisfies Apparel_Robe RequiredForPawn");
        }
        SetWorn(ancientMail);
        Check.Equal(false, robeReq.IsMet(pawn), "AncientMail does NOT falsely satisfy Apparel_Robe");

        // Cloak requirements: Ideology Role Cape (Torso + requiredTags=[Cape]) & Royalty Baron (Torso + requiredTags=[RoyalTier5], allowedTags=[Cape])
        var ideoCapeReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [torso],
            requiredTags = ["Cape"]
        };
        var baronCapeReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [torso],
            requiredTags = ["RoyalTier5"],
            allowedTags = ["Cape"]
        };
        var baronHeadReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [upperHead, fullHead],
            requiredTags = ["RoyalTier5"],
            allowedTags = ["Psychic"]
        };

        var mantle = MakeApparelDef("TM_MantleOfProtection", [shoulders, neck, waist], ["Arcane", "Cape", "Royal"]);
        var wandererCloak = MakeApparelDef("TM_MaestersCloak", [shoulders, neck, waist], ["Arcane", "Cape", "Royal", "RoyalTier2"]);
        var supremacyCloak = MakeApparelDef("DemonLordCloak", [shoulders, neck, waist], ["Arcane", "Cape", "Royal", "RoyalTier2", "RoyalTier5"]);

        foreach (var cloak in new[] { mantle, wandererCloak, supremacyCloak })
        {
            SetWorn(cloak);
            Check.Equal(true, ideoCapeReq.IsMet(pawn), $"{cloak.defName} satisfies Ideology Cape IsMet");
            Check.Equal(true, ideoCapeReq.RequiredForPawn(pawn, cloak), $"{cloak.defName} satisfies Ideology Cape RequiredForPawn");
            Check.Equal(true, baronCapeReq.IsMet(pawn), $"{cloak.defName} satisfies Royalty Baron Cape IsMet via allowedTags");
            Check.Equal(true, baronCapeReq.AllowedForPawn(pawn, cloak), $"{cloak.defName} satisfies Royalty Baron AllowedForPawn");
            Check.Equal(false, baronHeadReq.IsMet(pawn), $"{cloak.defName} never falsely satisfies headgear requirement");
        }
        Check.Equal(false, baronCapeReq.RequiredForPawn(pawn, mantle), "TM_MantleOfProtection is allowed but not tier-5 required");
        Check.Equal(true, baronCapeReq.RequiredForPawn(pawn, supremacyCloak), "DemonLordCloak is tier-5 required for Baron");

        // Desired apparel precept thought & PreceptComp_Apparel check ("Desired apparel: Hood / Robe / Cape")
        var arcaneHoodDef = MakeApparelDef("ArcaneHood", [fullHead], ["Arcane", "Royal", "RoyalTier2"]);
        SetWorn(arcaneHoodDef);

        var desiredThought = (Thought_Situational_WearingDesiredApparel)RuntimeHelpers.GetUninitializedObject(typeof(Thought_Situational_WearingDesiredApparel));
        desiredThought.pawn = pawn;
        var hasApparelMethod = typeof(Thought_Situational_WearingDesiredApparel).GetMethod("HasApparel", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Check.Equal(true, (bool)hasApparelMethod.Invoke(desiredThought, [vanillaHood])!,
            "Thought_Situational_WearingDesiredApparel.HasApparel(Apparel_HatHood) returns true when wearing ArcaneHood");
        Check.Equal(false, (bool)hasApparelMethod.Invoke(desiredThought, [vanillaRobe])!,
            "Thought_Situational_WearingDesiredApparel.HasApparel(Apparel_Robe) stays false when only wearing ArcaneHood");

        SetWorn(supremacyCloak);
        Check.Equal(true, (bool)hasApparelMethod.Invoke(desiredThought, [vanillaCape])!,
            "Thought_Situational_WearingDesiredApparel.HasApparel(Apparel_Cape) returns true when wearing DemonLordCloak");

        // Verify JobGiver_OptimizeApparel_ApparelScoreRaw_Postfix boosts non-overlapping Specialist Hood (25x) and Allowed-only Baron Cloak (10x), without double-boosting overlapping Moralist Hood
        var allReqsField = typeof(Pawn_ApparelTracker).GetField("allRequirements", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var scorePostfix = typeof(TorannMagicMod).Assembly
            .GetType("TorannMagic.Ideology.Patch_JobGiver_OptimizeApparel_ApparelScoreRaw", throwOnError: true)!
            .GetMethod("Postfix", BindingFlags.Static | BindingFlags.Public)!;

        var arcaneHoodItem = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
        arcaneHoodItem.def = arcaneHoodDef;

        allReqsField.SetValue(pawn.apparel, new List<ApparelRequirementWithSource> { new(specialistHoodReq, (Precept_Role)null!) });
        object[] scoreArgs = [pawn, arcaneHoodItem, 1.0f];
        scorePostfix.Invoke(null, scoreArgs);
        Check.Equal(25.0f, (float)scoreArgs[2], "Specialist UpperHead-only hood requirement receives 25x score multiplier for FullHead ArcaneHood");

        var moralistHoodReq = new ApparelRequirement
        {
            bodyPartGroupsMatchAny = [upperHead, fullHead],
            requiredDefs = [vanillaHood]
        };
        allReqsField.SetValue(pawn.apparel, new List<ApparelRequirementWithSource> { new(moralistHoodReq, (Precept_Role)null!) });
        object[] overlapArgs = [pawn, arcaneHoodItem, 25.0f];
        scorePostfix.Invoke(null, overlapArgs);
        Check.Equal(25.0f, (float)overlapArgs[2], "Moralist UpperHead+FullHead hood requirement is NOT double-multiplied");

        var mantleItem = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
        mantleItem.def = mantle;
        allReqsField.SetValue(pawn.apparel, new List<ApparelRequirementWithSource> { new(baronCapeReq, (RoyalTitle)null!) });
        object[] allowedCloakArgs = [pawn, mantleItem, 1.0f];
        scorePostfix.Invoke(null, allowedCloakArgs);
        Check.Equal(10.0f, (float)allowedCloakArgs[2], "Baron allowed-only Cape receives 10x score multiplier for Shoulders/Neck/Waist Mantle of Protection");
    }

    private static void ColonyAtlasSaveLoadReplacesPreLoadCachedInstance(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        string save1 = Path.Combine(f.WorkingDirectory, "atlas-preload-cache-1.xml");
        string save2 = Path.Combine(f.WorkingDirectory, "atlas-preload-cache-2.xml");
        try
        {
            TorannMagic.ColonyAtlas.ColonyAtlasGraph.EnsureInitialized();
            var neighbors = TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId)!.Neighbors;
            Check.Equal(true, neighbors.Count >= 3, "Colony Atlas origin has at least 3 branch neighbors");
            string n1 = neighbors[0], n2 = neighbors[1], n3 = neighbors[2];

            // Session 1: unlock 2 nodes and save game.components just like Verse.Game.ExposeSmallComponents
            var game1 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var comps1 = new List<GameComponent> { new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(game1) };
            game1.components = comps1;
            Current.Game = game1;

            var atlas1 = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current;
            Check.NotNull(atlas1, "session 1 atlas resolves");
            Check.Equal(true, atlas1.TryUnlock(n1, freeGodMode: true), "unlock node 1 in session 1");
            Check.Equal(true, atlas1.TryUnlock(n2, freeGodMode: true), "unlock node 2 in session 1");
            Check.Equal(2, atlas1.UnlockedCount, "session 1 unlocked count is 2");

            Scribe.saver.InitSaving(save1, "savegame");
            Scribe_Collections.Look(ref comps1, "components", LookMode.Deep, game1);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            // Session 2: reproduce Verse.Game.LoadGame() -> FillComponents() creates blankPreLoad,
            // early stat/need queries cache GameComponent_ColonyAtlas.Current BEFORE components deserialize!
            var game2 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var blankPreLoad = new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(game2);
            var comps2 = new List<GameComponent> { blankPreLoad };
            game2.components = comps2;
            Current.Game = game2;

            Check.Same(blankPreLoad, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current, "pre-load query caches default FillComponents instance");
            Check.Equal(0, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current.UnlockedCount, "pre-load instance is blank");

            Scribe.loader.InitLoading(save1);
            Scribe_Collections.Look(ref comps2, "components", LookMode.Deep, game2);
            game2.components = comps2;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            var loadedAtlas2 = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current;
            Check.Equal(false, ReferenceEquals(loadedAtlas2, blankPreLoad), "Current must NOT remain stuck on detached pre-load instance");
            Check.Same(game2.components[0], loadedAtlas2, "Current resolves to deserialized component inside game2.components");
            Check.Equal(2, loadedAtlas2.UnlockedCount, "unlocked nodes survive first load");
            Check.Equal(true, loadedAtlas2.IsUnlocked(n1) && loadedAtlas2.IsUnlocked(n2), "exact unlocked node IDs survive load");

            // Unlock a 3rd node in the loaded game, save again, and reload into Session 3 (again touching Current pre-load!)
            Check.Equal(true, loadedAtlas2.TryUnlock(n3, freeGodMode: true), "unlock node 3 after loading save");
            Check.Equal(3, loadedAtlas2.UnlockedCount, "session 2 unlocked count is 3");

            Scribe.saver.InitSaving(save2, "savegame");
            Scribe_Collections.Look(ref comps2, "components", LookMode.Deep, game2);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            var game3 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var blankPreLoad3 = new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(game3);
            var comps3 = new List<GameComponent> { blankPreLoad3 };
            game3.components = comps3;
            Current.Game = game3;
            _ = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current; // prime cache pre-load again

            Scribe.loader.InitLoading(save2);
            Scribe_Collections.Look(ref comps3, "components", LookMode.Deep, game3);
            game3.components = comps3;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            var loadedAtlas3 = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current;
            Check.Equal(3, loadedAtlas3.UnlockedCount, "nodes unlocked in a loaded session persist across save and reload");
            Check.Equal(true, loadedAtlas3.IsUnlocked(n1) && loadedAtlas3.IsUnlocked(n2) && loadedAtlas3.IsUnlocked(n3),
                "all 3 nodes remain unlocked in session 3");
        }
        finally
        {
            Scribe.ForceStop();
            Current.Game = oldGame;
        }
    }

    private static void WarmupSliderScalesStanceBothWhenInlinedAndNonInlined(RuntimeFixture f)
    {
        var oldSettings = Settings.Instance;
        var oldGame = Current.Game;
        var oldLanguage = LanguageDatabase.activeLanguage;
        var oldDefaultLanguage = LanguageDatabase.defaultLanguage;
        try
        {
            var language = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            language.folderName = "English";
            GrimoireProgressionTests.Set(language, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(language, "workerInt", new LanguageWorker_English());
            language.keyedReplacements = Directory.GetFiles(Path.Combine(f.Repository, "Languages/English/Keyed"), "*.xml")
                .SelectMany(p => XDocument.Load(p).Root!.Elements()).GroupBy(e => e.Name.LocalName)
                .ToDictionary(g => g.Key, g => new LoadedLanguage.KeyedReplacement { key = g.Key, value = g.First().Value });
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = language;

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            Settings.Instance = new Settings { abilityWarmupMultiplier = 0.2f, abilityCooldownMultiplier = 0.25f };

            var (caster, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            caster.jobs = new Verse.AI.Pawn_JobTracker(caster);
            caster.stances = new Pawn_StanceTracker(caster);

            var def = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            def.defName = "TM_WarmupSliderProbe";
            def.MainVerb = new AbilityUser.VerbProperties_Ability { abilityDef = def, warmupTime = 2.0f, SecondsToRecharge = 20.0f, drawAimPie = false };

            var ability = new MagicAbility(magic) { Def = def };
            var verb = new Verb_SB { caster = caster, Ability = ability, verbProps = def.MainVerb, verbTracker = new VerbTracker(caster) };

            // 1. Cooldown helper works identically whether PawnAbility.get_MaxCastingTicks is inlined (unpatched) or patched
            Check.Equal(300, TorannMagic.Compatibility.AbilityTiming.MaxCastingTicks(ability),
                "MaxCastingTicks scales 20s (1200t) by 0.25x to 300t even when getter patch is absent/inlined");
            using (var cdPatch = new FleshStatTests.ProductionPatches())
            {
                cdPatch.Add(typeof(TorannMagic.Compatibility.AbilityCooldownSettingPatch));
                Check.Equal(300, ability.MaxCastingTicks, "native getter also returns 300t");
                Check.Equal(300, TorannMagic.Compatibility.AbilityTiming.MaxCastingTicks(ability),
                    "MaxCastingTicks never double-scales when getter patch is active");
            }

            // 2. Simulating .NET 10 JIT inlining of Verb.get_WarmupTime (ONLY SetStance + TryStartCast/PreCastShot patches active, NO getter patch!)
            using (var inlinedPatches = new FleshStatTests.ProductionPatches())
            {
                inlinedPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupTryStartCastPatch));
                inlinedPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupPreCastShotCheckPatch));
                inlinedPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupSetStancePatch));

                var rawStance = (Stance_Warmup)RuntimeHelpers.GetUninitializedObject(typeof(Stance_Warmup));
                rawStance.ticksLeft = 120; // unscaled 2.0s from inlined Verb.WarmupTime or PreCastShotCheck
                rawStance.verb = verb;
                rawStance.focusTarg = new LocalTargetInfo(IntVec3.Zero);
                caster.stances.SetStance(rawStance);

                Check.Equal(24, rawStance.ticksLeft,
                    "Pawn_StanceTracker.SetStance scales 120t -> 24t (0.40s) when Verb.WarmupTime was inlined or bypassed");

                var activeDurMethod = typeof(TorannMagic.Compatibility.AbilityTiming)
                    .GetMethod("ActiveWarmupDuration", BindingFlags.Static | BindingFlags.NonPublic)!;
                Check.Equal(24, (int)activeDurMethod.Invoke(null, [caster, verb, 120])!,
                    "TMJobDriver duration syncs to actual Stance_Warmup.ticksLeft");
            }

            // 3. When Verb.get_WarmupTime IS intercepted (non-inlined), SetStance consumes the stamp and does NOT double-scale!
            using (var allPatches = new FleshStatTests.ProductionPatches())
            {
                allPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupSettingPatch));
                allPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupTryStartCastPatch));
                allPatches.Add(typeof(TorannMagic.Compatibility.AbilityWarmupSetStancePatch));

                var enterMethod = typeof(TorannMagic.Compatibility.AbilityTiming).GetMethod("EnterCastStart", BindingFlags.Static | BindingFlags.NonPublic)!;
                var exitMethod = typeof(TorannMagic.Compatibility.AbilityTiming).GetMethod("ExitCastStart", BindingFlags.Static | BindingFlags.NonPublic)!;
                enterMethod.Invoke(null, null);
                try
                {
                    float scaledSeconds = verb.WarmupTime; // calls AbilityWarmupSettingPatch.Postfix -> 0.4f + stamps verb
                    Check.Equal(true, Math.Abs(scaledSeconds - 0.4f) < 0.0001f, "getter scales 2.0s -> 0.4s");
                    var alreadyScaledStance = (Stance_Warmup)RuntimeHelpers.GetUninitializedObject(typeof(Stance_Warmup));
                    alreadyScaledStance.ticksLeft = GenTicks.SecondsToTicks(scaledSeconds); // 24 ticks
                    alreadyScaledStance.verb = verb;
                    alreadyScaledStance.focusTarg = new LocalTargetInfo(IntVec3.Zero);
                    caster.stances.SetStance(alreadyScaledStance);

                    Check.Equal(24, alreadyScaledStance.ticksLeft,
                        "SetStance does NOT double-scale 24t -> 5t when Verb.WarmupTime getter already ran");
                }
                finally
                {
                    exitMethod.Invoke(null, null);
                }
            }

            // 4. Tooltip reflects adjusted warmup & cooldown
            string desc = ability.PostAbilityVerbCompDesc(def.MainVerb);
            Check.Equal(true, desc.Contains(5f.ToString("0.00")) && desc.Contains(0.4f.ToString("0.00")),
                "ability tooltip displays adjusted 5.00s cooldown and 0.40s warmup: " + desc);
        }
        finally
        {
            LanguageDatabase.activeLanguage = oldLanguage;
            LanguageDatabase.defaultLanguage = oldDefaultLanguage;
            Current.Game = oldGame;
            Settings.Instance = oldSettings;
        }
    }

    private static void SpiritOriginalClassMightLevelUpHostedTomesScrollsAndAscension(RuntimeFixture r)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(r);
        using var f = new SpiritRebirthStateTests.Fixture(r);
        var oldGame = Current.Game;
        var oldEnabled = ClassProgressionFeature.Enabled;
        var oldSettings = Settings.Instance;
        var oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        var oldAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading
            .Select(a => (a, a.abilityClass, a.shouldInitialize)).ToArray();
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        try
        {
            ClassProgressionFeature.Enabled = true;
            Settings.Instance = new Settings { showLevelUpMessage = false, newProgressionBeta = true };
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Find.TickManager, "ticksGameInt", 60);

            var state = f.Begin();
            var spiritNeed = new Need_Spirit(f.Original) { def = TorannMagicDefOf.TM_SpiritND, CurLevel = 80f };
            f.Original.needs.AllNeeds.Add(spiritNeed);
            f.Hold(f.Host, f.Original);
            Check.Equal(true, SpiritRebirthStateTests.Invoke(state, "TryEnterHost", f.Original, f.Host), "enter host");
            var map = Current.Game.Maps[0];
            map.reservationManager ??= new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager ??= new PhysicalInteractionReservationManager();
            map.events ??= new MapEvents(map);
            map.lordManager ??= new Verse.AI.Group.LordManager(map);
            map.listerMergeables ??= new ListerMergeables(map);
            f.Host.mindState = new Verse.AI.Pawn_MindState(f.Host);
            f.Host.kindDef ??= new PawnKindDef { defName = "SpiritHostColonist" };
            f.Host.jobs ??= new Verse.AI.Pawn_JobTracker(f.Host);
            f.Host.carryTracker ??= new Pawn_CarryTracker(f.Host);
            GrimoireProgressionTests.Set(f.Host, "mapIndexOrState", (sbyte)0);
            var playerFaction = new Faction { def = new FactionDef { defName = "BugfixPlayer", isPlayer = true } };
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
            GrimoireProgressionTests.Set(Current.Game, "worldInt", world);
            Current.Game.questManager = new QuestManager();
            GrimoireProgressionTests.Set(f.Host, "factionInt", playerFaction);
            GrimoireProgressionTests.Set(f.Original, "factionInt", playerFaction);

            // 1. Fighter/Might Spirit levels up via SpiritRebirthRuntime.TickMight!
            GrimoireProgressionTests.Set(f.Might, "isMightUser", true);
            int beforeLevel = f.Might.MightData.MightUserLevel;
            int beforePoints = f.Might.MightData.MightAbilityPoints;
            f.Might.MightData.MightUserXP = f.Might.MightUserXPTillNextLevel + 50;

            var runtimeType = typeof(SpiritRebirthState).Assembly.GetType("TorannMagic.ClassProgression.SpiritRebirthRuntime", throwOnError: true)!;
            var clockType = typeof(SpiritRebirthState).Assembly.GetType("TorannMagic.ClassProgression.SpiritRuntimeClock", throwOnError: true)!;
            var clock = Activator.CreateInstance(clockType, nonPublic: true)!;
            var tickMight = runtimeType.GetMethod("TickMight", BindingFlags.Static | BindingFlags.NonPublic)!;
            Check.Equal(true, (bool)tickMight.Invoke(null, [f.Might, clock])!, "TickMight handles marked spirit");
            Check.Equal(beforeLevel + 1, f.Might.MightData.MightUserLevel, "Might Spirit levels up when MightUserXP exceeds threshold");
            Check.Equal(beforePoints + 1, f.Might.MightData.MightAbilityPoints, "Might Spirit gains MightAbilityPoints on level up");

            // 2. Hosted Mage Spirit reads Adept & Master Tomes through unclassed host, then Ascends at Magic Circle!
            var doc = XDocument.Load(Path.Combine(r.Repository, "v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml"));
            var fireNode = doc.Root!.Elements()
                .Single(e => e.Element("profileId")?.Value == "rwom.fire");
            foreach (var spellEl in fireNode.Element("spells")!.Elements())
            {
                string abName = spellEl.Element("ability")!.Value;
                var ab = DefDatabase<TMAbilityDef>.GetNamedSilentFail(abName) ?? r.AddAbility(abName);
                ab.abilityClass = typeof(MagicAbility);
                ab.shouldInitialize = true;
                typeof(TorannMagicDefOf).GetField(abName)?.SetValue(null, ab);
            }
            var adeptFireDef = MakeBookDef("BookOfInnerFire");
            var masterFireDef = MakeBookDef("TM_MasterTome_Fire");
            var firestormScrollDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            firestormScrollDef.defName = "SpellOf_Firestorm";
            firestormScrollDef.thingClass = typeof(Thing);
            firestormScrollDef.category = ThingCategory.Item;
            firestormScrollDef.destroyable = true;
            firestormScrollDef.stackLimit = 75;

            var fireProfile = new ClassDisciplineDef
            {
                defName = "TM_Discipline_Fire_SpiritBugfix",
                profileId = "rwom.fire",
                domain = DisciplineDomain.Magic,
                legacyTrait = TorannMagicDefOf.InnerFire,
                magicPowerList = fireNode.Element("magicPowerList")!.Value,
                foundationBook = MakeBookDef("Torn_BookOfInnerFire"),
                adeptBook = adeptFireDef,
                adeptTrialId = fireNode.Element("adeptTrialId")!.Value,
                masterBook = masterFireDef,
                masterTrialId = fireNode.Element("masterTrialId")!.Value,
                spells = fireNode.Element("spells")!.Elements().Select(e => new DisciplineSpell
                {
                    ability = DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value),
                    stage = Enum.Parse<InitiationStage>(e.Element("stage")!.Value)
                }).ToList()
            };
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(fireProfile);
            typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);

            var soulProg = ClassIdentity.Component(f.Original);
            Check.Equal(true, soulProg.BeginNewProgression(Vocation.Mage), "soul begins Mage progression");
            Check.Equal(true, soulProg.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic), "soul has Fire Foundation");
            soulProg.State.Find("rwom.fire")!.RecordCompletedTrial(fireProfile.adeptTrialId);

            // Host is classless (no state), holds BookOfInnerFire in inventory, and reads it for the possessing Spirit!
            var adeptBook = AddBookToInventory(f.Host, adeptFireDef, 2);
            var learnAdept = new CompUseEffect_LearnMagic { parent = adeptBook };
            Check.Equal(true, learnAdept.CanBeUsedBy(f.Host).Accepted, "classless host can read Adept tome for possessing Spirit");
            learnAdept.DoEffect(f.Host);
            Check.Equal(1, adeptBook.stackCount, "reading Adept tome consumes 1 copy from host inventory");
            Check.Equal(InitiationStage.Adept, soulProg.State.Find("rwom.fire")!.Stage, "possessing Spirit advances to Adept");
            Check.Equal(false, ClassIdentity.TryGetState(f.Host, out _), "host remains classless");

            // Advance to Master via Master tome (CompUseEffect_MasterTome, matching TM_MasteryTomes.xml)
            soulProg.State.Find("rwom.fire")!.RecordCompletedTrial(fireProfile.masterTrialId);
            var masterBook = AddBookToInventory(f.Host, masterFireDef, 2);
            var learnMaster = new CompUseEffect_MasterTome { parent = masterBook };
            Check.Equal(true, learnMaster.CanBeUsedBy(f.Host).Accepted, "classless host can read Master tome for possessing Spirit");
            learnMaster.DoEffect(f.Host);
            Check.Equal(1, masterBook.stackCount, "reading Master tome consumes 1 copy from host inventory");
            Check.Equal(InitiationStage.Master, soulProg.State.Find("rwom.fire")!.Stage, "possessing Spirit advances to Master");

            // Perform Ascension Ritual at Building_TMMagicCircle through host!
            var circleDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            circleDef.defName = "BugfixAscensionCircle";
            circleDef.thingClass = typeof(Building_TMMagicCircle);
            circleDef.hasInteractionCell = true;
            circleDef.interactionCellOffset = new IntVec3(0, 0, -1);
            circleDef.size = new IntVec2(3, 3);
            var circle = new Thing { def = circleDef };
            GrimoireProgressionTests.Set(circle, "factionInt", playerFaction);
            GrimoireProgressionTests.Set(circle, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(circle, "positionInt", new IntVec3(10, 0, 10));
            GrimoireProgressionTests.Set(f.Host, "positionInt", circle.InteractionCell);
            var offering = new Thing { def = firestormScrollDef, stackCount = 2 };
            Check.Equal(true, f.Host.carryTracker.innerContainer.TryAdd(offering), "host carries SpellOf_Firestorm offering");

            Check.Same(f.Original, ClassAscension.ResolveLearner(f.Host), "ClassAscension resolves possessing Spirit as learner");
            Check.Equal(true, ClassAscension.CanBegin(f.Host, circle, offering), "hosted Ascension ritual can begin");
            Check.Equal(true, ClassAscension.Complete(f.Host, circle, offering), "hosted Ascension ritual completes");
            Check.Equal(1, offering.stackCount, "Ascension offering scroll consumed once");
            Check.Equal(InitiationStage.Ascended, soulProg.State.Find("rwom.fire")!.Stage, "possessing Spirit advances to Ascended");
            Check.Equal(true, f.Magic.spell_Firestorm, "possessing Spirit receives Firestorm ultimate");

            // 3. Hosted Skill Scroll (CompUseEffect_LearnSkill) teaches Fighter Spirit when host is not a fighter!
            GrimoireProgressionTests.Set(f.Host.GetCompAbilityUserMight(), "isMightUser", false);
            GrimoireProgressionTests.Set(soulProg, "state", new ClassProgressionState(Vocation.Warrior));
            var gearRepairAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_GearRepair") ?? r.AddAbility("TM_GearRepair");
            gearRepairAb.abilityClass = typeof(MightAbility);
            gearRepairAb.shouldInitialize = true;
            TorannMagicDefOf.TM_GearRepair = gearRepairAb;
            var gearRepairScrollDef = MakeBookDef("SkillOf_GearRepair");
            var gearRepairScroll = AddBookToInventory(f.Host, gearRepairScrollDef, 2);
            var learnSkill = new TorannMagic.CompUseEffect_LearnSkill { parent = gearRepairScroll };
            Check.Equal(false, f.Might.skill_GearRepair, "Fighter Spirit does not yet know Gear Repair");
            learnSkill.DoEffect(f.Host);
            Check.Equal(1, gearRepairScroll.stackCount, "skill scroll consumed once from host");
            Check.Equal(true, f.Might.skill_GearRepair, "Fighter Spirit learns Gear Repair knack through host");
        }
        finally
        {
            Current.Game = oldGame;
            ClassProgressionFeature.Enabled = oldEnabled;
            Settings.Instance = oldSettings;
            DefDatabase<ClassDisciplineDef>.Clear(); foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
            foreach (var (ab, cls, init) in oldAbilities) { ab.abilityClass = cls; ab.shouldInitialize = init; }
        }
    }

    private static bool MethodCallsImmediateWindow(MethodInfo method)
    {
        byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
        Check.Equal(true, il != null && il.Length > 0, method.DeclaringType!.Name + "." + method.Name + " has IL body");
        var module = method.Module;
        for (int i = 0; i <= il!.Length - 5; i++)
        {
            // call (0x28) or callvirt (0x6F) followed by a MethodDef/MemberRef metadata token (0x06xxxxxx or 0x0Axxxxxx)
            if (il[i] != 0x28 && il[i] != 0x6F) continue;
            int token = BitConverter.ToInt32(il, i + 1);
            int table = (token >> 24) & 0xFF;
            if (table != 0x06 && table != 0x0A) continue;
            MethodBase? target = null;
            try { target = module.ResolveMethod(token); } catch { }
            if (target?.Name == "ImmediateWindow" && target.DeclaringType == typeof(WindowStack))
                return true;
        }
        return false;
    }

    private static void EnergyStatusLayoutShieldSpacingAndAtlasResourceCaps(RuntimeFixture r)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(r);
        using var f = new SpiritRebirthStateTests.Fixture(r);
        var oldGame = Current.Game;
        using var patches = new FleshStatTests.ProductionPatches();
        try
        {
            // 1. Inline gizmo layout: no WindowStack.ImmediateWindow call in Gizmo_EnergyStatus or Gizmo_StatusBar,
            //    flush ShellRect at topLeft.x (zero encroachment into the 5px gap before Gizmo_EnergyShieldStatus),
            //    and bounded multi-bar contraction.
            var tmAsm = typeof(TMAbilityDef).Assembly;
            var energyGizmoType = tmAsm.GetType("TorannMagic.Gizmo_EnergyStatus", throwOnError: true)!;
            var statusBarType = tmAsm.GetType("TorannMagic.Gizmo_StatusBar", throwOnError: true)!;
            var metricsType = tmAsm.GetType("TorannMagic.EnergyStatusMetrics", throwOnError: true)!;

            Check.Equal(false, MethodCallsImmediateWindow(energyGizmoType.GetMethod("GizmoOnGUI")!),
                "Gizmo_EnergyStatus renders inline without deferred WindowStack.ImmediateWindow");
            Check.Equal(false, MethodCallsImmediateWindow(statusBarType.GetMethod("GizmoOnGUI")!),
                "Gizmo_StatusBar renders inline without deferred WindowStack.ImmediateWindow");

            var shellRect = (UnityEngine.Rect)metricsType.GetMethod("ShellRect")!
                .Invoke(null, [new UnityEngine.Vector2(446f, 991f), 100f])!;
            var shieldRect = new UnityEngine.Rect(446f + 100f + 5f, 991f, 140f, 75f);
            Check.Equal(446f, shellRect.x, "Gizmo_EnergyStatus starts flush at topLeft.x (no +2px shift)");
            Check.Equal(546f, shellRect.xMax, "Gizmo_EnergyStatus stays inside its 100px width slot");
            Check.Equal(false, shellRect.Overlaps(shieldRect), "Gizmo_EnergyStatus never overlaps adjacent Gizmo_EnergyShieldStatus");
            Check.Equal(5f, shieldRect.x - shellRect.xMax, "full 5px vanilla gizmo spacing preserved before Shield Belt display");

            float contraction8 = (float)metricsType.GetMethod("Contraction")!.Invoke(null, [8f])!;
            Check.Equal(true, contraction8 >= 2f, "multi-resource bar contraction never goes negative");

            // 2. Colony Atlas +29% Max Mana & +29% Max Stamina reflected in Gizmo_EnergyStatus ("129 / 129", not "129 / 100")
            //    AND Need_Stamina.CurLevel / UseMightPower preserve Atlas bonus above 100!
            var playerFaction = new Faction { def = new FactionDef { defName = "GizmoAtlasPlayer", isPlayer = true } };
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
            GrimoireProgressionTests.Set(Current.Game, "worldInt", world);
            Current.Game.questManager = new QuestManager();

            var atlas = new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(Current.Game);
            Current.Game.components = new List<GameComponent> { atlas };
            TorannMagic.ColonyAtlas.ColonyAtlasGraph.EnsureInitialized();

            // Unlock entire Colony Atlas graph via BFS (grants +29% MaxMana and +29% MaxStamina!)
            var queue = new Queue<string>();
            var visited = new HashSet<string> { TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId };
            foreach (var nb in TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId).Neighbors)
            {
                if (visited.Add(nb)) queue.Enqueue(nb);
            }
            while (queue.Count > 0)
            {
                string id = queue.Dequeue();
                if (atlas.TryUnlock(id, freeGodMode: true))
                {
                    foreach (var nb in TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(id).Neighbors)
                        if (visited.Add(nb)) queue.Enqueue(nb);
                }
            }
            float manaAtlasBonus = atlas.GetBonus(TorannMagic.ColonyAtlas.AtlasStatType.MaxMana);
            float staminaAtlasBonus = atlas.GetBonus(TorannMagic.ColonyAtlas.AtlasStatType.MaxStamina);
            Check.Equal(true, manaAtlasBonus > 0.20f && staminaAtlasBonus > 0.20f,
                $"Colony Atlas full web grants >20% MaxMana ({manaAtlasBonus:F2}) and MaxStamina ({staminaAtlasBonus:F2})");

            // Wire ColonyAtlasPatches.MaxMana_Postfix & MaxStamina_Postfix
            var patchesType = tmAsm.GetType("TorannMagic.ColonyAtlas.ColonyAtlasPatches", throwOnError: true)!;
            var harmonyAsm = Assembly.Load("0Harmony");
            var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
            var hmType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
            var h = Activator.CreateInstance(harmonyType, "rwom.regression.atlas-gizmo." + Guid.NewGuid())!;
            try
            {
                harmonyType.GetMethod("Patch")!.Invoke(h, [
                    typeof(Need_Mana).GetProperty(nameof(Need_Mana.MaxLevel))!.GetGetMethod(),
                    null,
                    Activator.CreateInstance(hmType, patchesType.GetMethod("MaxMana_Postfix", BindingFlags.Static | BindingFlags.Public)!)!,
                    null, null
                ]);
                harmonyType.GetMethod("Patch")!.Invoke(h, [
                    typeof(Need_Stamina).GetProperty(nameof(Need_Stamina.MaxLevel))!.GetGetMethod(),
                    null,
                    Activator.CreateInstance(hmType, patchesType.GetMethod("MaxStamina_Postfix", BindingFlags.Static | BindingFlags.Public)!)!,
                    null, null
                ]);

                var (druid, magic, might) = GrimoireProgressionTests.PawnWithComps(true, true);
                GrimoireProgressionTests.Set(druid, "factionInt", playerFaction);
                druid.ageTracker = new Pawn_AgeTracker(druid);
                GrimoireProgressionTests.Set(druid.ageTracker, "ageBiologicalTicksInt", 25L * 3600000L);
                magic.maxMP = 1f;
                might.maxSP = 1f;

                var manaNeed = new Need_Mana(druid) { def = TorannMagicDefOf.TM_Mana ?? new NeedDef { defName = "TM_Mana" } };
                var staminaNeed = new Need_Stamina(druid) { def = TorannMagicDefOf.TM_Stamina ?? new NeedDef { defName = "TM_Stamina" } };
                druid.needs.AllNeeds.Add(manaNeed);
                druid.needs.AllNeeds.Add(staminaNeed);

                float expectedMaxMana = 1f * (1f + manaAtlasBonus);
                Check.Equal(true, Math.Abs(manaNeed.MaxLevel - expectedMaxMana) < 0.0001f, "Need_Mana.MaxLevel includes Colony Atlas bonus");
                manaNeed.CurLevel = manaNeed.MaxLevel;
                string expectedMaxLabel = (expectedMaxMana * 100f).ToString("F0");

                var (manaFill, manaLabel) = ((float, string))metricsType.GetMethod("ManaBar")!.Invoke(null, [magic])!;
                Check.Equal($"{expectedMaxLabel} / {expectedMaxLabel}", manaLabel,
                    "Druid full mana gizmo displays Atlas-boosted cap (e.g. 129 / 129), never 129 / 100");
                Check.Equal(1f, manaFill, "full mana fillPercent is 1.0");

                // Overcharged mana (Mana Surge) clamps fillPercent to 1.0 so bar never overflows into adjacent gizmo
                manaNeed.CurLevel = 1.85f;
                var (surgeFill, _) = ((float, string))metricsType.GetMethod("ManaBar")!.Invoke(null, [magic])!;
                Check.Equal(1f, surgeFill, "overcharged Mana Surge clamps fillPercent to 1.0");

                // Stamina setter & UseMightPower preserve Colony Atlas MaxStamina above 100!
                float expectedMaxStamina = 1f * (1f + staminaAtlasBonus);
                staminaNeed.CurLevel = staminaNeed.MaxLevel;
                Check.Equal(true, Math.Abs(staminaNeed.CurLevel - expectedMaxStamina) < 0.0001f,
                    "Need_Stamina.CurLevel setter preserves Atlas-boosted Stamina > 1.00");
                staminaNeed.UseMightPower(0.10f);
                Check.Equal(true, Math.Abs(staminaNeed.CurLevel - (expectedMaxStamina - 0.10f)) < 0.0001f,
                    "Need_Stamina.UseMightPower subtracts cost without clamping down to base maxSP (1.00)");
                var (staminaFill, staminaLabel) = ((float, string))metricsType.GetMethod("StaminaBar")!.Invoke(null, [might])!;
                string expectedCurStaminaLabel = ((expectedMaxStamina - 0.10f) * 100f).ToString("F0");
                string expectedMaxStaminaLabel = (expectedMaxStamina * 100f).ToString("F0");
                Check.Equal($"{expectedCurStaminaLabel} / {expectedMaxStaminaLabel}", staminaLabel,
                    "Fighter stamina gizmo displays Atlas-boosted cap");
                Check.Equal(true, staminaFill > 0.8f && staminaFill < 1f, "stamina fillPercent reflects Atlas cap");
            }
            finally
            {
                harmonyType.GetMethod("UnpatchAll")!.Invoke(h, [harmonyType.GetProperty("Id")!.GetValue(h)]);
            }

            // 3. Hosted reborn Spirit resolves Need_Spirit from held soul on possessed host
            var state = f.Begin();
            var spiritNeed = new Need_Spirit(f.Original) { def = TorannMagicDefOf.TM_SpiritND, CurLevel = 77f };
            f.Original.needs.AllNeeds.Add(spiritNeed);
            f.Hold(f.Host, f.Original);
            Check.Equal(true, SpiritRebirthStateTests.Invoke(state, "TryEnterHost", f.Original, f.Host), "enter host");
            var resolvedSpirit = (Need_Spirit?)metricsType.GetMethod("ResolveSpiritNeed")!.Invoke(null, [f.Host]);
            Check.Same(spiritNeed, resolvedSpirit!, "Gizmo_EnergyStatus resolves Need_Spirit from held reborn Spirit on host");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void WayfarerFieldTrainingLegionUnlockBetaCopyAndCantripsFloor(RuntimeFixture r)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(r);
        bool prevBeta = ClassProgressionFeature.Enabled;
        var prevLegionClass = TorannMagicDefOf.TM_Legion.abilityClass;
        try
        {
            ClassProgressionFeature.Enabled = true;
            TorannMagicDefOf.TM_Legion.abilityClass ??= typeof(MightAbility);
            var chooseWanderer = typeof(ClassProgressionState).GetMethod("ChooseWanderer", BindingFlags.Instance | BindingFlags.NonPublic)!;

            static CompClassProgression AttachProgression(Pawn pawn)
            {
                var comp = pawn.GetComp<CompClassProgression>();
                if (comp == null)
                {
                    comp = new CompClassProgression { parent = pawn };
                    pawn.AllComps.Add(comp);
                }
                return comp;
            }

            // 1. Beta Wayfarer (TM_VocationFighter + rwom.wanderer Might, NO TM_Wayfarer trait!)
            var (wayfarer, _, might) = GrimoireProgressionTests.PawnWithComps(false, true);
            var knowledge = new AbilityKnowledgeComp { parent = wayfarer };
            wayfarer.AllComps.Add(knowledge);
            var prog = AttachProgression(wayfarer);
            Check.Equal(true, prog.BeginNewProgression(Vocation.Warrior), "begin warrior progression");
            Check.Equal(true, (bool)chooseWanderer.Invoke(prog.State, [Vocation.Warrior])!, "choose Beta Wayfarer (rwom.wanderer Might)");

            foreach (var p in might.MightData.MightPowersW)
            {
                if (p.abilityDef == TorannMagicDefOf.TM_WayfarerCraft || p.abilityDef == TorannMagicDefOf.TM_FieldTraining)
                    p.learned = true;
            }
            Check.Equal(false, wayfarer.story.traits.HasTrait(TorannMagicDefOf.TM_Wayfarer), "Beta Wayfarer lacks classic TM_Wayfarer trait");
            Check.Equal(true, TM_Calc.HasFieldTraining(wayfarer, might), "HasFieldTraining recognizes Beta Wayfarer");

            var survival = might.MightData.MightPowerSkill_FieldTraining.First(s => s.label == "TM_FieldTraining_ver");
            survival.level = 5;
            GrimoireKnowledge.SyncRank(wayfarer, TorannMagicDefOf.TM_FieldTraining, survival.label, survival.level);
            Check.Equal(false, might.skill_Legion, "Legion not unlocked at Survival Lv. 5");

            survival.level = 6;
            GrimoireKnowledge.SyncRank(wayfarer, TorannMagicDefOf.TM_FieldTraining, survival.label, survival.level);
            var legionPower = might.MightData.ReturnMatchingMightPower(TorannMagicDefOf.TM_Legion);
            Check.Equal(true, might.skill_Legion, "Legion flag unlocked immediately at Survival Lv. 6");
            Check.Equal(true, legionPower?.learned == true, "MightPower(TM_Legion).learned synced so Grimoire & AbilityKnowledgeComp retain Legion");
            Check.Equal(true, might.AbilityData.Powers.Any(p => p?.Def == TorannMagicDefOf.TM_Legion), "runtime TM_Legion added immediately even while paused");
            Check.Equal(true, knowledge.Find(SpellIds.Of(TorannMagicDefOf.TM_Legion))?.learned == true, "AbilityKnowledgeComp records learned rwom.tm_legion");

            // 2. Existing-save repair: if skill_Legion was true on an older save while legionPower.learned was false
            legionPower!.learned = false;
            knowledge.Remove(SpellIds.Of(TorannMagicDefOf.TM_Legion));
            might.RefreshFieldTrainingUnlocks();
            Check.Equal(true, legionPower.learned && knowledge.Find(SpellIds.Of(TorannMagicDefOf.TM_Legion))?.learned == true,
                "RefreshFieldTrainingUnlocks repairs existing saves already at Survival Lv. 6+");

            // 3. GetCopiedMightAbility copies from a Beta Gladiator lacking classic Gladiator trait
            var (betaGladiator, _, gladMight) = GrimoireProgressionTests.PawnWithComps(false, true);
            var gladProg = AttachProgression(betaGladiator);
            Check.Equal(true, gladProg.BeginNewProgression(Vocation.Warrior), "begin gladiator progression");
            Check.Equal(true, gladProg.State.TryAddFoundation("rwom.gladiator", DisciplineDomain.Might), "enroll Beta Gladiator");
            Check.Equal(false, betaGladiator.story.traits.HasTrait(TorannMagicDefOf.Gladiator), "Beta Gladiator lacks classic trait");
            _ = gladMight.MightData; // ensure MightData exists
            var copied = TM_Calc.GetCopiedMightAbility(betaGladiator, wayfarer);
            Check.Equal(true, copied != null, "Legion copies technique from Beta Gladiator without classic trait");

            // Verify Field Training Lv. 9/13 floor & direct skill rank preservation on Legion-copied mimicAbility
            might.SetIsMightUser();
            might.mimicAbility = TorannMagicDefOf.TM_Whirlwind;
            var ftPwr = might.MightData.MightPowerSkill_FieldTraining.First(s => s.label == "TM_FieldTraining_pwr");
            var wwPwr = might.MightData.GetSkill_Power(TorannMagicDefOf.TM_Whirlwind)!;
            wwPwr.level = 0;
            ftPwr.level = 9;
            Check.Equal(1, TM_Calc.GetMightSkillLevel(wayfarer, TorannMagicDefOf.TM_Whirlwind, "_pwr", true), "Field Training Lv. 9 provides Lv. 1 floor for Legion-copied skill");
            wwPwr.level = 2;
            Check.Equal(2, TM_Calc.GetMightSkillLevel(wayfarer, TorannMagicDefOf.TM_Whirlwind, "_pwr", true), "directly leveling Legion-copied skill to Lv. 2 is not clobbered by unlearned TM_Mimic (0)");

            // 4. Beta Wanderer Cantrips floor behavior (max(ownRank, cantripLevel / 5), not additive)
            var (wanderer, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            var wProg = AttachProgression(wanderer);
            Check.Equal(true, wProg.BeginNewProgression(Vocation.Mage), "begin mage progression");
            Check.Equal(true, (bool)chooseWanderer.Invoke(wProg.State, [Vocation.Mage])!, "choose Beta Wanderer");
            foreach (var p in magic.MagicData.MagicPowersW)
            {
                if (p.abilityDef == TorannMagicDefOf.TM_WandererCraft || p.abilityDef == TorannMagicDefOf.TM_Cantrips)
                    p.learned = true;
            }
            Check.Equal(true, TM_Calc.HasCantrips(wanderer, magic), "HasCantrips recognizes Beta Wanderer");
            var cantripPwr = magic.MagicData.MagicPowerSkill_Cantrips.First(s => s.label == "TM_Cantrips_pwr");
            var healPwr = magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_Heal)!;
            healPwr.level = 0;
            cantripPwr.level = 5;
            Check.Equal(1, TM_Calc.GetMagicSkillLevel(wanderer, TorannMagicDefOf.TM_Heal, "_pwr", true), "Cantrips Lv. 5 provides Lv. 1 floor when own rank is 0");
            healPwr.level = 1;
            Check.Equal(1, TM_Calc.GetMagicSkillLevel(wanderer, TorannMagicDefOf.TM_Heal, "_pwr", true), "own rank 1 + Cantrips Lv. 5 floor stays 1 (non-additive)");
            healPwr.level = 2;
            Check.Equal(2, TM_Calc.GetMagicSkillLevel(wanderer, TorannMagicDefOf.TM_Heal, "_pwr", true), "own rank 2 exceeds Cantrips Lv. 5 floor");
        }
        finally
        {
            TorannMagicDefOf.TM_Legion.abilityClass = prevLegionClass;
            ClassProgressionFeature.Enabled = prevBeta;
        }
    }

    private static void ColonyAtlasWidthSliderAndStandaloneModGuide(RuntimeFixture r)
    {
        // 1. Ultrawide & standard width math + Settings Scribe round-trip
        Check.Equal(1f, Settings.ClampAtlasWidthFactor(0f), "uninitialized 0 defaults to 1.0");
        Check.Equal(0.35f, Settings.ClampAtlasWidthFactor(0.10f), "clamps minimum factor to 35%");
        Check.Equal(1f, Settings.ClampAtlasWidthFactor(1.50f), "clamps maximum factor to 100%");

        float fullUltra = Settings.EffectiveAtlasWidth(3440f, 1f);
        float halfUltra = Settings.EffectiveAtlasWidth(3440f, 0.55f);
        Check.Equal(3404f, fullUltra, "100% width on 3440 ultrawide is 3404px");
        Check.Equal(UnityEngine.Mathf.Round(3404f * 0.55f), halfUltra, "55% width on 3440 ultrawide scales down cleanly");
        Check.Equal(920f, Settings.EffectiveAtlasWidth(1920f, 0.35f), "minimum 920px floor keeps top bar usable on 1080p");

        // Verify dedicated Atlas width slider never uses Widgets.HorizontalSlider (whose hash ID drops on resize)
        // and keeps exact zero-subpixel screen-space track invariance across 100% -> 99% -> odd/even widths
        var atlasWinType = typeof(TorannMagic.ColonyAtlas.MainTabWindow_ColonyAtlas);
        var drawBottomBar = atlasWinType.GetMethod("DrawBottomBar", BindingFlags.Instance | BindingFlags.NonPublic)!;
        bool callsVanillaSlider = false;
        var il = drawBottomBar.GetMethodBody()!.GetILAsByteArray()!;
        var mod = atlasWinType.Module;
        for (int i = 0; i < il.Length - 4; i++)
        {
            if (il[i] == 0x28) // call
            {
                int token = BitConverter.ToInt32(il, i + 1);
                if ((token >> 24) == 0x0A || (token >> 24) == 0x06)
                {
                    try
                    {
                        var m = mod.ResolveMethod(token);
                        if (m?.Name == "HorizontalSlider" && m.DeclaringType == typeof(Widgets))
                            callsVanillaSlider = true;
                    }
                    catch { }
                }
            }
        }
        Check.Equal(false, callsVanillaSlider, "Colony Atlas bottom bar uses dedicated state-tracked slider instead of hash-sensitive Widgets.HorizontalSlider");

        float trackScreenX = (float)atlasWinType.GetMethod("WidthTrackScreenX", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [3440f])!;
        float trackW = (float)atlasWinType.GetField("WidthTrackWidth", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var factorFromMouse = atlasWinType.GetMethod("FactorFromScreenMouseX", BindingFlags.Static | BindingFlags.NonPublic)!;
        Check.Equal(0.35f, (float)factorFromMouse.Invoke(null, [trackScreenX - 50f, 3440f])!, "dragging left of rail clamps smoothly to 35%");
        Check.Equal(1f, (float)factorFromMouse.Invoke(null, [trackScreenX + trackW + 50f, 3440f])!, "dragging right of rail clamps smoothly to 100%");
        float midFactor = (float)factorFromMouse.Invoke(null, [trackScreenX + trackW * 0.5f, 3440f])!;
        Check.Equal(true, Math.Abs(midFactor - 0.675f) < 0.006f, "midpoint maps linearly to ~67.5%");

        float pillScreenX = (float)atlasWinType.GetMethod("WidthPillScreenX", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [3440f])!;
        float labelW = (float)atlasWinType.GetField("WidthLabelWidth", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        float gapW = (float)atlasWinType.GetField("WidthTrackGap", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        foreach (float f in new[] { 1.00f, 0.99f, 0.875f, 0.735f, 0.55f, 0.35f })
        {
            float targetW = UnityEngine.Mathf.Round(Settings.EffectiveAtlasWidth(3440f, f));
            float winX = UnityEngine.Mathf.Round((3440f - targetW) * 0.5f);
            float localPillX = pillScreenX - winX - 6f;
            float localTrackX = localPillX + labelW + gapW;
            float renderedScreenTrackX = winX + 6f + localTrackX;
            Check.Equal(trackScreenX, renderedScreenTrackX, $"slider track screen X stays exact across resize factor {f}");
        }

        var prevInst = Settings.Instance;
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        Directory.CreateDirectory(r.WorkingDirectory);
        string xmlFile = Path.Combine(r.WorkingDirectory, "atlas-width-settings.xml");
        try
        {
            var saved = new Settings { atlasWidthFactor = 0.58f };
            Scribe.saver.InitSaving(xmlFile, "regression");
            Scribe_Deep.Look(ref saved, "settings");
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            Settings? loaded = null;
            Scribe.loader.InitLoading(xmlFile);
            Scribe_Deep.Look(ref loaded, "settings");
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();
            Check.Equal(true, loaded != null && Math.Abs(loaded.atlasWidthFactor - 0.58f) < 0.001f, "atlasWidthFactor persists through Scribe");

            var xml = XDocument.Load(xmlFile);
            xml.Descendants("atlasWidthFactor").Remove();
            xml.Save(xmlFile);
            loaded = null;
            Scribe.loader.InitLoading(xmlFile);
            Scribe_Deep.Look(ref loaded, "settings");
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();
            Check.Equal(1f, loaded!.atlasWidthFactor, "legacy settings without atlasWidthFactor default to 1.0");
        }
        finally
        {
            Scribe.ForceStop();
            Settings.Instance = prevInst;
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }

        // 2. All 7 languages contain valid XML for Atlas width & Mod Guide keys
        string[] langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified"];
        foreach (string lang in langs)
        {
            var atlasDoc = XDocument.Load(Path.Combine(r.Repository, "v1.7/Languages", lang, "Keyed/TM_ColonyAtlas.xml"));
            Check.Equal(true, atlasDoc.Root?.Element("TM_Atlas_Width") != null
                && atlasDoc.Root?.Element("TM_AtlasWidthSlider") != null
                && atlasDoc.Root?.Element("TM_AtlasWidthSliderDesc") != null,
                $"TM_ColonyAtlas.xml in {lang} defines all width slider keys");

            var wikiDoc = XDocument.Load(Path.Combine(r.Repository, "v1.7/Languages", lang, "Keyed/TM_Wiki.xml"));
            Check.Equal(true, wikiDoc.Root?.Element("TM_OpenModGuide") != null
                && wikiDoc.Root?.Element("TM_OpenModGuideDesc") != null,
                $"TM_Wiki.xml in {lang} defines Mod Options guide button keys");
        }

        // 3. Standalone Mod Guide catalog builders succeed with pawn == null AND Current.Game == null (Main Menu safety!)
        var oldGame = Current.Game;
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefaultLang = LanguageDatabase.defaultLanguage;
        try
        {
            Current.Game = null;
            var dummyLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            dummyLang.folderName = "English";
            GrimoireProgressionTests.Set(dummyLang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(dummyLang, "workerInt", new LanguageWorker_English());
            dummyLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>();
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = dummyLang;

            var tmAsm = typeof(CompAbilityUserMagic).Assembly;
            var builder = tmAsm.GetType("TorannMagic.GrimoireWikiBuilder", throwOnError: true)!;
            var classes = (System.Collections.ICollection)builder.GetMethod("BuildClasses", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [null])!;
            var mechanics = (System.Collections.ICollection)builder.GetMethod("BuildMechanics", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [null])!;
            Check.Equal(true, classes.Count > 0 && mechanics.Count > 0, "GrimoireWikiBuilder builds Classes & Mechanics safely on Main Menu (pawn == null, Current.Game == null)");
        }
        finally
        {
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefaultLang;
            Current.Game = oldGame;
        }
    }

    private sealed class HeadlessNoteStack : ThingWithComps
    {
        public override Thing SplitOff(int count)
        {
            if (count >= stackCount) return this;
            stackCount -= count;
            return new HeadlessNoteStack { def = def, stackCount = count };
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map?.listerThings?.Remove(this);
            GrimoireProgressionTests.Set(this, "mapIndexOrState", (sbyte)-2);
        }
    }

    private static void ColonyAtlasColdBootSatellitePersistenceAndGravshipNonHomeMaps(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefaultLang = LanguageDatabase.defaultLanguage;
        var odysseyField = typeof(ModsConfig).GetField("odysseyActive", BindingFlags.Static | BindingFlags.NonPublic)!;
        var oldOdyssey = odysseyField.GetValue(null);
        var oldGravEngineDef = ThingDefOf.GravEngine;
        var oldNoteDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_DevelopmentNotes");
        const string immStatClusterId = "test_imm_stat_cluster";
        string coldSave = Path.Combine(f.WorkingDirectory, "atlas-coldboot-gravship.xml");

        ThingDef? addedNoteDef = null;
        StatDef? addedImmStatDef = null;
        try
        {
            var dummyLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            dummyLang.folderName = "English";
            GrimoireProgressionTests.Set(dummyLang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(dummyLang, "workerInt", new LanguageWorker_English());
            dummyLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["Gravship"] = new LoadedLanguage.KeyedReplacement { key = "Gravship", value = "Gravship" }
            };
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = dummyLang;
            // 1. Cold-boot process restart simulation with late Odyssey/Gravship ('vge') satellite cluster registration
            var intAsm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
            var clustersType = intAsm.GetType("TorannMagic.Integrations.ColonyAtlasClusters", throwOnError: true)!;
            var registerVge = clustersType.GetMethod("RegisterGravshipOdyssey", BindingFlags.Public | BindingFlags.Static)!;

            TorannMagic.Core.Atlas.AtlasClusterRegistry.UnregisterCluster("vge");
            registerVge.Invoke(null, null);
            TorannMagic.ColonyAtlas.ColonyAtlasGraph.EnsureInitialized();

            // Find an origin neighbor and a Nature node giving PlantGrowthSpeed + Odyssey 'vge' standalone entry & neighbor
            string baseOriginNeighbor = TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId)!.Neighbors[0];
            var plantNode = TorannMagic.ColonyAtlas.ColonyAtlasGraph.AllNodes
                .First(n => n.Modifiers.Any(m => m.Stat == TorannMagic.ColonyAtlas.AtlasStatType.PlantGrowthSpeed));
            var vgeCluster = TorannMagic.ColonyAtlas.ColonyAtlasGraph.GetCluster("vge")!;
            string vgeEntry = vgeCluster.EntryNodeId;
            string vgeChild = TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(vgeEntry)!.Neighbors[0];

            // Build shortest path from Origin to plantNode so it can be legitimately unlocked
            var prev = new Dictionary<string, string>(StringComparer.Ordinal);
            var bfs = new Queue<string>();
            bfs.Enqueue(TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId);
            prev[TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId] = "";
            while (bfs.Count > 0 && !prev.ContainsKey(plantNode.Id))
            {
                var cur = bfs.Dequeue();
                foreach (var nb in TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(cur)!.Neighbors)
                {
                    if (prev.TryAdd(nb, cur)) bfs.Enqueue(nb);
                }
            }
            var pathToPlant = new List<string>();
            for (string at = plantNode.Id; !string.IsNullOrEmpty(at) && at != TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId; at = prev[at])
                pathToPlant.Add(at);
            pathToPlant.Reverse();

            var game1 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var comps1 = new List<GameComponent> { new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(game1) };
            game1.components = comps1;
            Current.Game = game1;

            var atlas1 = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current!;
            Check.Equal(true, atlas1.TryUnlock(baseOriginNeighbor, freeGodMode: true), "unlock base neighbor");
            foreach (string step in pathToPlant)
                if (!atlas1.IsUnlocked(step))
                    Check.Equal(true, atlas1.TryUnlock(step, freeGodMode: true), "unlock path step to PlantGrowthSpeed: " + step);
            Check.Equal(true, atlas1.TryUnlock(vgeEntry, freeGodMode: true), "unlock standalone Odyssey/Gravship cluster core");
            Check.Equal(true, atlas1.TryUnlock(vgeChild, freeGodMode: true), "unlock Odyssey/Gravship cluster child");
            int expectedUnlocked = atlas1.UnlockedCount;
            Check.Equal(true, expectedUnlocked >= 4, "at least 4 nodes unlocked before cold-boot save");

            Scribe.saver.InitSaving(coldSave, "savegame");
            Scribe_Collections.Look(ref comps1, "components", LookMode.Deep, game1);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            // Inject a whitespace/empty <li></li> tag to verify NormalizeUnlockedNodes strips empty tags & preserves Ordinal comparer
            var savedXml = XDocument.Load(coldSave);
            var unlockedXmlNode = savedXml.Descendants("TM_atlasUnlockedNodes").Single();
            unlockedXmlNode.Add(new XElement("li", "   "));
            savedXml.Save(coldSave);

            // Simulate full process exit & cold restart: unregister 'vge', wipe ColonyAtlasGraph & GameComponent_ColonyAtlas static caches
            TorannMagic.Core.Atlas.AtlasClusterRegistry.UnregisterCluster("vge");
            typeof(TorannMagic.ColonyAtlas.ColonyAtlasGraph).GetField("initialized", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, false);
            typeof(TorannMagic.ColonyAtlas.ColonyAtlasGraph).GetField("lastRegistryVersion", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedGame", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedCurrent", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedComponentIndex", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
            Current.Game = null;

            // Cold boot load BEFORE 'vge' satellite cluster is registered, querying Current both pre-load and mid-LoadingVars
            var game2 = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game2, "tickManager", new TickManager());
            game2.uniqueIDsManager = new UniqueIDsManager();
            var blankPreLoad = new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(game2);
            var comps2 = new List<GameComponent> { blankPreLoad };
            game2.components = comps2;
            Current.Game = game2;

            Check.Same(blankPreLoad, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current, "pre-load query sees FillComponents placeholder");

            Scribe.loader.InitLoading(coldSave);
            // Mid-LoadingVars query must NOT populate static cache with blankPreLoad
            _ = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current;
            Check.Equal<object?>(null,
                typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedCurrent", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null),
                "Current never caches transient pre-load component while Scribe.mode == LoadingVars");
            Scribe_Collections.Look(ref comps2, "components", LookMode.Deep, game2);
            game2.components = comps2;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            var coldLoadedAtlas = TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current!;
            Check.Equal(false, ReferenceEquals(coldLoadedAtlas, blankPreLoad), "cold-boot Current resolves to loaded component");
            Check.Equal(expectedUnlocked, coldLoadedAtlas.UnlockedCount, "all unlocked nodes survive cold boot and whitespace <li> is stripped");
            Check.Equal(true, coldLoadedAtlas.IsUnlocked(vgeEntry) && coldLoadedAtlas.IsUnlocked(vgeChild),
                "late-registered satellite cluster node IDs are preserved even before cluster registration");

            // Now register Odyssey/Gravship ('vge') cluster after cold load and confirm graph & bonuses rebuild automatically
            registerVge.Invoke(null, null);
            Check.Equal(true, coldLoadedAtlas.GetBonus(TorannMagic.ColonyAtlas.AtlasStatType.PlantGrowthSpeed) > 0.01f,
                "PlantGrowthSpeed bonus active after cold boot");
            Check.Equal(true, TorannMagic.Core.Atlas.AtlasClusterRegistry.IsNodeUnlocked(vgeEntry)
                && TorannMagic.Core.Atlas.AtlasClusterRegistry.IsNodeUnlocked(vgeChild),
                "Core Atlas bridge reports Odyssey/Gravship satellite nodes unlocked after cold boot");

            // 2. Odyssey Gravship multi-map transitions on non-home maps (map.IsPlayerHome == false)
            odysseyField.SetValue(null, true);
            var gravEngineDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            gravEngineDef.defName = "RegressionGravEngine";
            gravEngineDef.thingClass = typeof(Building_GravEngine);
            gravEngineDef.category = ThingCategory.Building;
            gravEngineDef.size = new IntVec2(1, 1);
            gravEngineDef.comps = new List<CompProperties>();
            ThingDefOf.GravEngine = gravEngineDef;

            var noteDef = oldNoteDef;
            if (noteDef == null)
            {
                noteDef = MakeBookDef("TM_DevelopmentNotes");
                DefDatabase<ThingDef>.Add(noteDef);
                addedNoteDef = noteDef;
            }

            var playerFaction = new Faction { def = new FactionDef { isPlayer = true } };
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
            GrimoireProgressionTests.Set(game2, "worldInt", world);

            typeof(OdysseyReservoirTransportTests).GetMethod("InitializeEngineGraphics", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);

            Map MakeNonHomeMap(int mapIdx, Faction? engineFaction, bool magicalEngine, int noteCount, out Building_GravEngine engine, out HeadlessNoteStack notes)
            {
                var m = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
                m.info = new MapInfo { Size = new IntVec3(20, 1, 20) };
                m.cellIndices = new CellIndices(m);
                m.thingGrid = new ThingGrid(m);
                m.listerThings = new ListerThings(ListerThingsUse.Global);
                var listsByDef = new Dictionary<ThingDef, List<Thing>>();
                GrimoireProgressionTests.Set(m.listerThings, "listsByDef", listsByDef);

                engine = magicalEngine
                    ? new TorannMagic.Odyssey.Building_MagicalGravEngine { def = gravEngineDef, thingIDNumber = game2.uniqueIDsManager.GetNextThingID() }
                    : new Building_GravEngine { def = gravEngineDef, thingIDNumber = game2.uniqueIDsManager.GetNextThingID() };
                GrimoireProgressionTests.Set(engine, "positionInt", new IntVec3(10, 0, 10));
                GrimoireProgressionTests.Set(engine, "mapIndexOrState", (sbyte)mapIdx);
                if (engineFaction != null) GrimoireProgressionTests.Set(engine, "factionInt", engineFaction);
                if (!magicalEngine)
                    listsByDef[gravEngineDef] = new List<Thing> { engine };
                m.listerThings.AllThings.Add(engine);

                notes = new HeadlessNoteStack { def = noteDef, stackCount = noteCount, thingIDNumber = game2.uniqueIDsManager.GetNextThingID() };
                GrimoireProgressionTests.Set(notes, "positionInt", new IntVec3(8, 0, 10));
                GrimoireProgressionTests.Set(notes, "mapIndexOrState", (sbyte)mapIdx);
                listsByDef[noteDef] = new List<Thing> { notes };
                m.listerThings.AllThings.Add(notes);
                return m;
            }

            // Map 0: non-settlement orbital/asteroid map with RWoM's Building_MagicalGravEngine (12 notes)
            // Map 1: non-settlement quest ruin map with unclaimed vanilla GravEngine (50 notes — must NOT count!)
            var gravMapA = MakeNonHomeMap(0, playerFaction, magicalEngine: true, 12, out var shipEngineA, out var shipNotesA);
            var ruinMapX = MakeNonHomeMap(1, null, magicalEngine: false, 50, out _, out var ruinNotesX);
            GrimoireProgressionTests.Set(game2, "maps", new List<Map> { gravMapA, ruinMapX });
            typeof(GravshipUtility).GetField("lastCachedEngineTick", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);

            Check.Equal(true, gravMapA.info.parent == null && !gravMapA.wasSpawnedViaGravShipLanding,
                "magical gravship orbital/temp map has no permanent settlement parent");
            Check.Equal(true, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.IsPlayerColonyOrGravshipMap(gravMapA),
                "player-owned Building_MagicalGravEngine on non-settlement map is recognized as Colony Atlas map");
            Check.Equal(false, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.IsPlayerColonyOrGravshipMap(ruinMapX),
                "unclaimed grav engine on quest ruin map is NOT treated as player gravship map even when vanilla IsPlayerHome sees unowned GravEngine");

            Check.Equal(12, coldLoadedAtlas.CountAvailableNotes(),
                "CountAvailableNotes counts notes aboard player gravship on non-home map and ignores unclaimed ruin map");

            string nextAvailable = TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId)!
                .Neighbors.First(id => !coldLoadedAtlas.IsUnlocked(id));
            int nextCost = TorannMagic.ColonyAtlas.ColonyAtlasGraph.Get(nextAvailable)!.Cost;
            Check.Equal(true, coldLoadedAtlas.TryUnlock(nextAvailable, freeGodMode: false),
                "TryUnlock spends Development Notes stored aboard gravship on non-home map");
            Check.Equal(12 - nextCost, shipNotesA.stackCount, "exact note cost deducted from gravship stack");
            Check.Equal(50, ruinNotesX.stackCount, "unclaimed ruin map notes untouched");

            // Jump gravship to non-settlement Map B (player-owned vanilla GravEngine on new map B)
            GrimoireProgressionTests.Set(shipEngineA, "mapIndexOrState", (sbyte)-2);
            GrimoireProgressionTests.Set(Find.TickManager, "ticksGameInt", Find.TickManager.TicksGame + 10);
            typeof(GravshipUtility).GetField("lastCachedEngineTick", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
            var gravMapB = MakeNonHomeMap(0, playerFaction, magicalEngine: false, 5, out var shipEngineB, out var shipNotesB);
            GrimoireProgressionTests.Set(game2, "maps", new List<Map> { gravMapB, ruinMapX });

            Check.Equal(expectedUnlocked + 1, TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas.Current!.UnlockedCount,
                "gravship map jump preserves all Colony Atlas unlocked nodes");

            // Hydroponics / sown plant aboard gravship on non-home Map B gets PlantGrowthSpeed bonus; ruin map plant does not
            var plantDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            plantDef.defName = "RegressionHydroRice";
            plantDef.category = ThingCategory.Plant;
            var shipPlant = (Plant)RuntimeHelpers.GetUninitializedObject(typeof(Plant));
            shipPlant.def = plantDef;
            shipPlant.sown = true;
            GrimoireProgressionTests.Set(shipPlant, "positionInt", new IntVec3(9, 0, 10));
            GrimoireProgressionTests.Set(shipPlant, "mapIndexOrState", (sbyte)0);

            var ruinPlant = (Plant)RuntimeHelpers.GetUninitializedObject(typeof(Plant));
            ruinPlant.def = plantDef;
            ruinPlant.sown = true;
            GrimoireProgressionTests.Set(ruinPlant, "positionInt", new IntVec3(9, 0, 10));
            GrimoireProgressionTests.Set(ruinPlant, "mapIndexOrState", (sbyte)1);

            var plantPostfix = typeof(TorannMagic.ColonyAtlas.ColonyAtlasStartup).Assembly
                .GetType("TorannMagic.ColonyAtlas.ColonyAtlasPatches", throwOnError: true)!
                .GetMethod("PlantGrowthRate_Postfix", BindingFlags.Public | BindingFlags.Static)!;

            object[] shipPlantArgs = [shipPlant, 1.0f];
            plantPostfix.Invoke(null, shipPlantArgs);
            Check.Equal(true, (float)shipPlantArgs[1] > 1.01f,
                "PlantGrowthRate_Postfix applies Colony Atlas growth bonus to hydroponics/sown plants aboard gravship on non-home map");

            object[] ruinPlantArgs = [ruinPlant, 1.0f];
            plantPostfix.Invoke(null, ruinPlantArgs);
            Check.Equal(1.0f, (float)ruinPlantArgs[1],
                "PlantGrowthRate_Postfix does NOT apply bonus on unclaimed non-home ruin map");

            // Refund drop spot on roofed orbital gravship resolves inside ship (notes stockpile, then engine) without TradeDropSpot error
            var resolveSpot = typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas)
                .GetMethod("ResolveRefundDropSpot", BindingFlags.Static | BindingFlags.NonPublic)!;
            Check.Equal(shipNotesB.Position, (IntVec3)resolveSpot.Invoke(null, [gravMapB, noteDef])!,
                "ResolveRefundDropSpot prefers existing unforbidden Development Notes stack aboard gravship");
            shipNotesB.Destroy(DestroyMode.Vanish);
            Check.Equal(shipEngineB.Position, (IntVec3)resolveSpot.Invoke(null, [gravMapB, noteDef])!,
                "ResolveRefundDropSpot falls back to player GravEngine position indoors without calling roof-intolerant TradeDropSpot");

            // 3. RimWorld 1.7 StatDef.immutable clearing & parentStat wiring on late cluster StatPart injection
            addedImmStatDef = new StatDef
            {
                defName = "TM_RegressionImmutableGravStat",
                label = "regression immutable stat",
                workerClass = typeof(StatWorker),
                immutable = true
            };
            addedImmStatDef.Worker.SetCacheability(immutable: true);
            DefDatabase<StatDef>.Add(addedImmStatDef);

            TorannMagic.Core.Atlas.AtlasClusterBuilder.Create(
                    immStatClusterId, null, "Imm Probe", "Test",
                    TorannMagic.Core.Atlas.AtlasAnchorBranch.Arcane, UnityEngine.Color.cyan)
                .AddNode("gate", TorannMagic.Core.Atlas.AtlasClusterNodeTier.Minor, null, "Gate", 0f, 0f, 1,
                    statMods: [new TorannMagic.Core.Atlas.AtlasExternalStatMod(addedImmStatDef.defName, 0.10f)])
                .Register();
            TorannMagic.ColonyAtlas.ColonyAtlasStartup.InjectExternalClusterStatParts();

            Check.Equal(false, addedImmStatDef.immutable,
                "InjectExternalClusterStatParts clears StatDef.immutable so RimWorld 1.7 never freezes pre-unlock stat values");
            var injectedPart = addedImmStatDef.parts?.OfType<TorannMagic.ColonyAtlas.StatPart_ColonyAtlasExternal>().FirstOrDefault();
            Check.NotNull(injectedPart, "StatPart_ColonyAtlasExternal injected onto StatDef");
            Check.Same(addedImmStatDef, injectedPart!.parentStat, "injected StatPart has parentStat wired");
        }
        finally
        {
            Scribe.ForceStop();
            TorannMagic.Core.Atlas.AtlasClusterRegistry.UnregisterCluster("vge");
            TorannMagic.Core.Atlas.AtlasClusterRegistry.UnregisterCluster(immStatClusterId);
            if (addedNoteDef != null)
            {
                typeof(DefDatabase<ThingDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [addedNoteDef]);
            }
            if (addedImmStatDef != null)
            {
                typeof(DefDatabase<StatDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [addedImmStatDef]);
            }
            typeof(GravshipUtility).GetField("lastCachedEngineTick", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
            (typeof(GravshipUtility).GetField("tmpMapToGravship", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null) as System.Collections.IDictionary)?.Clear();
            ThingDefOf.GravEngine = oldGravEngineDef;
            odysseyField.SetValue(null, oldOdyssey);
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefaultLang;
            Current.Game = oldGame;
        }
    }

    private sealed class WalkProbeDriver : TMJobDriver_CastAbilityVerb
    {
        public List<Verse.AI.Toil> BuildToils() => MakeNewToils().ToList();
    }

    private sealed class WalkProbeVerb : AbilityUser.Verb_UseAbility
    {
        public override float EffectiveRange => verbProps.range;
        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo target)
            => target.IsValid && (root - target.Cell).LengthHorizontal < verbProps.range
                && (!verbProps.requireLineOfSight || TryFindShootLineFromTo(root, target, out _));
        protected override bool TryCastShot() => true;
    }

    private static void TechnoTurretGrassConduitDeployAndReverseTimeWalkToRange(RuntimeFixture f)
    {
        // 1. Technomancer Mark-IV Turret: grass, dirt/blood filth, and under-floor power conduits must NOT block deployment
        var blocksDeploy = typeof(Projectile_TechnoTurret).GetMethod("BlocksDeploy", BindingFlags.Static | BindingFlags.NonPublic)!;
        var turretDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        turretDef.defName = "TM_TechnoTurret_Base";
        turretDef.category = ThingCategory.Building;
        turretDef.thingClass = typeof(Building_TechnoTurret);
        turretDef.passability = Traversability.PassThroughOnly;
        turretDef.wipesPlants = true;
        turretDef.comps = new List<CompProperties>();
        turretDef.building = new BuildingProperties { isEdifice = true };

        var grassDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        grassDef.defName = "Plant_Grass";
        grassDef.category = ThingCategory.Plant;
        grassDef.destroyable = true;
        grassDef.passability = Traversability.Standable;
        grassDef.plant = new PlantProperties { treeCategory = TreeCategory.None };

        var treeDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        treeDef.defName = "Plant_TreeOak";
        treeDef.category = ThingCategory.Plant;
        treeDef.destroyable = true;
        treeDef.passability = Traversability.PassThroughOnly;
        treeDef.plant = new PlantProperties { treeCategory = TreeCategory.Full };

        var filthDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        filthDef.defName = "Filth_Dirt";
        filthDef.category = ThingCategory.Filth;
        filthDef.destroyable = true;
        filthDef.passability = Traversability.Standable;

        var conduitDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        conduitDef.defName = "HiddenConduit";
        conduitDef.category = ThingCategory.Building;
        conduitDef.thingClass = typeof(Building);
        conduitDef.destroyable = true;
        conduitDef.passability = Traversability.Standable;
        conduitDef.altitudeLayer = AltitudeLayer.Conduits;
        conduitDef.comps = new List<CompProperties>();
        conduitDef.building = new BuildingProperties { isEdifice = false, isPowerConduit = true, isTrap = false };

        var wallDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        wallDef.defName = "Wall";
        wallDef.size = new IntVec2(1, 1);
        wallDef.category = ThingCategory.Building;
        wallDef.thingClass = typeof(Building);
        wallDef.destroyable = true;
        wallDef.passability = Traversability.Impassable;
        wallDef.fillPercent = 1f;
        wallDef.blockLight = true;
        wallDef.building = new BuildingProperties { isEdifice = true };

        var trapDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        trapDef.defName = "TrapSpike";
        trapDef.category = ThingCategory.Building;
        trapDef.thingClass = typeof(Building);
        trapDef.destroyable = true;
        trapDef.passability = Traversability.Standable;
        trapDef.building = new BuildingProperties { isEdifice = false, isTrap = true };

        Check.Equal(false, (bool)blocksDeploy.Invoke(null, [turretDef, new Plant { def = grassDef }])!,
            "outdoor grass does NOT block Mark-IV Turret deployment");
        Check.Equal(false, (bool)blocksDeploy.Invoke(null, [turretDef, new Thing { def = filthDef }])!,
            "dirt/blood filth does NOT block Mark-IV Turret deployment");
        Check.Equal(false, (bool)blocksDeploy.Invoke(null, [turretDef, new Building { def = conduitDef }])!,
            "under-floor/hidden power conduits do NOT block Mark-IV Turret deployment");

        Check.Equal(true, (bool)blocksDeploy.Invoke(null, [turretDef, new Plant { def = treeDef }])!,
            "trees still block Mark-IV Turret deployment");
        Check.Equal(true, (bool)blocksDeploy.Invoke(null, [turretDef, new Building { def = wallDef }])!,
            "edifices/walls still block Mark-IV Turret deployment");
        Check.Equal(true, (bool)blocksDeploy.Invoke(null, [turretDef, new Building { def = trapDef }])!,
            "traps still block Mark-IV Turret deployment");
        Check.Equal(true, (bool)blocksDeploy.Invoke(null, [turretDef, new Blueprint_Build { def = wallDef }])!,
            "blueprints still block Mark-IV Turret deployment");
        Check.Equal(true, (bool)blocksDeploy.Invoke(null, [turretDef, new Pawn()])!,
            "pawns still block Mark-IV Turret deployment");

        // Verb_SB.ValidateTarget rejects invalid turret cells at click time (keeping Targeter open instead of silently closing)
        var oldTurretAbilityDef = TorannMagicDefOf.TM_TechnoTurret;
        try
        {
            var turretAbilityDef = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            turretAbilityDef.defName = "TM_TechnoTurret";
            turretAbilityDef.MainVerb = new AbilityUser.VerbProperties_Ability { abilityDef = turretAbilityDef, verbClass = typeof(Verb_SB), range = 18f };
            TorannMagicDefOf.TM_TechnoTurret = turretAbilityDef;

            var turretAbility = (MagicAbility)RuntimeHelpers.GetUninitializedObject(typeof(MagicAbility));
            GrimoireProgressionTests.Set(turretAbility, "powerDef", turretAbilityDef);
            var turretVerb = new Verb_SB { Ability = turretAbility, verbProps = turretAbilityDef.MainVerb };
            Check.Equal(false, turretVerb.ValidateTarget(new LocalTargetInfo(new IntVec3(1, 0, 1)), showMessages: false),
                "Verb_SB.ValidateTarget rejects unplaceable cell for Mark-IV Turret before Targeter closes");
        }
        finally
        {
            TorannMagicDefOf.TM_TechnoTurret = oldTurretAbilityDef;
        }

        // 2. Reverse Time XML & Bed/Shelf target resolution
        foreach (var (relFile, defName) in new[]
        {
            ("v1.7/Defs/AbilityDefs/Abilities_TMagic_Chronomancer.xml", "TM_ReverseTime"),
            ("v1.7/Defs/AbilityDefs/Bridge/Bridge_Abilities_TMagic_Chronomancer.xml", "TM_Bridge_Reversetime")
        })
        {
            var doc = XDocument.Load(Path.Combine(f.Repository, relFile));
            var tp = doc.Root!.Elements().Single(e => (string?)e.Element("defName") == defName).Descendants("targetParams").Single();
            Check.Equal(false, (bool?)tp.Element("canTargetBuildings") ?? true,
                defName + " has canTargetBuildings=false so beds and shelves do not hijack clicks over patients and items");
            Check.Equal(true, ((bool?)tp.Element("canTargetItems") ?? false) && ((bool?)tp.Element("canTargetCorpses") ?? false),
                defName + " still targets items and corpses");
        }

        var resolveFromThings = typeof(Verb_ReverseTime).GetMethod("ResolveTargetFromThings", BindingFlags.Static | BindingFlags.NonPublic)!;
        var armorDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        armorDef.defName = "TestDamagedArmor";
        armorDef.category = ThingCategory.Item;
        armorDef.useHitPoints = true;
        armorDef.stuffCategories = [new StuffCategoryDef { defName = "Metallic" }];

        var rawSteelDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        rawSteelDef.defName = "TestRawSteel";
        rawSteelDef.category = ThingCategory.Item;
        rawSteelDef.useHitPoints = false;
        rawSteelDef.comps = new List<CompProperties>();

        var shelfDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        shelfDef.defName = "Shelf";
        shelfDef.category = ThingCategory.Building;
        shelfDef.thingClass = typeof(Building_Storage);

        var armor1 = new Thing { def = armorDef };
        var armor2 = new Thing { def = armorDef };
        var rawSteel = new Thing { def = rawSteelDef };
        var shelf = new Building { def = shelfDef };
        GrimoireProgressionTests.Set(armor1, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(armor2, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(rawSteel, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(shelf, "mapIndexOrState", (sbyte)0);

        var patient = GrimoireProgressionTests.PawnWithComps(false, false).pawn;
        GrimoireProgressionTests.Set(patient, "mapIndexOrState", (sbyte)0);

        // 3. Reverse Time Bed/Shelf resolution & TMJobDriver_CastAbilityVerb walk-to-range / LoS for manual player Thing casts
        var oldGame = Current.Game;
        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "tickManager", new TickManager());
            game.uniqueIDsManager = new UniqueIDsManager();
            Current.Game = game;

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(60, 1, 60) };
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.edificeGrid = new EdificeGrid(map);
            map.coverGrid = new CoverGrid(map);
            map.fogGrid = new FogGrid(map);
            map.reservationManager = new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            map.pawnDestinationReservationManager = new PawnDestinationReservationManager();
            map.enrouteManager = new Verse.AI.EnrouteManager(map);
            map.attackTargetReservationManager = new Verse.AI.AttackTargetReservationManager(map);

            Check.Same(patient, (Thing?)resolveFromThings.Invoke(null, [shelf, new List<Thing> { shelf, armor1, patient }]),
                "clicking a bed/building occupied by a living pawn resolves to the pawn");
            Check.Same(armor1, (Thing?)resolveFromThings.Invoke(null, [shelf, new List<Thing> { shelf, armor1, armor2 }]),
                "clicking a multi-stack shelf resolves to an eligible stored item");
            Check.Equal<Thing?>(null, (Thing?)resolveFromThings.Invoke(null, [rawSteel, new List<Thing> { rawSteel, armor1 }]),
                "directly clicking an unsupported raw resource item still rejects instead of retargeting neighbors");

            var (caster, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            caster.jobs = new Verse.AI.Pawn_JobTracker(caster);
            GrimoireProgressionTests.Set(caster, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(caster, "positionInt", new IntVec3(5, 0, 5));

            var testSpellDef = f.AddAbility("TM_ReverseTimeWalkProbe");
            testSpellDef.MainVerb.range = 30f;
            testSpellDef.MainVerb.requireLineOfSight = true;
            testSpellDef.MainVerb.canCastInMelee = true;
            testSpellDef.MainVerb.warmupTime = 1f;
            testSpellDef.MainVerb.verbClass = typeof(WalkProbeVerb);

            var testAbility = new MagicAbility(magic) { Def = testSpellDef };
            var probeVerb = new WalkProbeVerb
            {
                caster = caster,
                Ability = testAbility,
                verbProps = testSpellDef.MainVerb,
                verbTracker = new VerbTracker(caster)
            };
            TorannMagicDefOf.TMCastAbilityVerb ??= new JobDef { defName = "TMCastAbilityVerb" };

            // 3a. Manual player cast (count = 1) on an Item 40 tiles away (> range 30) yields GotoCastPosition + Cast toil (2 toils!)
            var farItem = new Thing { def = armorDef };
            GrimoireProgressionTests.Set(farItem, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(farItem, "positionInt", new IntVec3(45, 0, 5));

            var farItemJob = new Verse.AI.Job(TorannMagicDefOf.TMCastAbilityVerb, farItem) { verbToUse = probeVerb, count = 1 };
            GrimoireProgressionTests.Set(caster.jobs, "curJob", farItemJob);
            var farDriver = new WalkProbeDriver { pawn = caster, job = farItemJob };
            var farToils = farDriver.BuildToils();
            Check.Equal(2, farToils.Count,
                "manual player cast on an out-of-range Item yields GotoCastPosition + combat cast toil instead of aborting");
            Check.Equal("GotoCastPosition", farToils[0].debugName,
                "first toil walks caster into range of the target Item/Corpse");

            // 3b. Manual player cast on a Pawn/Item WITHIN range 30 (distance 10) but behind a solid wall ALSO yields GotoCastPosition!
            for (int z = 0; z < 20; z++)
            {
                var wall = new Building { def = wallDef };
                GrimoireProgressionTests.Set(wall, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(wall, "positionInt", new IntVec3(10, 0, z));
                map.edificeGrid.Register(wall);
            }
            var walledTarget = new Thing { def = armorDef };
            GrimoireProgressionTests.Set(walledTarget, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(walledTarget, "positionInt", new IntVec3(15, 0, 5));

            var walledJob = new Verse.AI.Job(TorannMagicDefOf.TMCastAbilityVerb, walledTarget) { verbToUse = probeVerb, count = 1 };
            GrimoireProgressionTests.Set(caster.jobs, "curJob", walledJob);
            var walledDriver = new WalkProbeDriver { pawn = caster, job = walledJob };
            var walledToils = walledDriver.BuildToils();
            Check.Equal(2, walledToils.Count,
                "manual player cast on an in-range target behind a wall yields GotoCastPosition to walk around the wall");
            Check.Equal("GotoCastPosition", walledToils[0].debugName,
                "first toil repositions caster for line-of-sight");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void UnifiedLosSyncTwoClickApproachConfirmAndKureAuditFixes(RuntimeFixture f)
    {
        var targetingType = typeof(TorannMagicMod).Assembly.GetType("TorannMagic.Compatibility.AbilityTargeting", throwOnError: true)!;
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var syncXml = targetingType.GetMethod("SyncVerbPropertiesFromXml", flags)!;
        var requiresLos = targetingType.GetMethod("RequiresLineOfSight", flags, null, [typeof(VerbProperties), typeof(Verb)], null)!;
        var confirmApproach = targetingType.GetMethod("ConfirmOrPromptApproach", flags)!;
        var clearPending = targetingType.GetMethod("ClearPendingApproach", flags)!;
        var isTravelVerb = targetingType.GetMethod("IsNoApproachTravelVerb", flags)!;
        var canDeploy = targetingType.GetMethod("CanDeployStructure", flags)!;

        // 1. XML LoS synchronization across Workshop vs local AbilityUser.dll constructors + Kure overrides
        static System.Xml.XmlElement ParseMainVerb(string innerXml)
        {
            var doc = new System.Xml.XmlDocument();
            doc.LoadXml("<MainVerb>" + innerXml + "</MainVerb>");
            return doc.DocumentElement!;
        }

        // 1a. Verb_SB with <requiresLineOfSight>false</requiresLineOfSight> (e.g. TM_LightningStorm / Kure no-LoS spells)
        var sbNoLos = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_SB), requireLineOfSight = true, requiresLineOfSight = false };
        syncXml.Invoke(null, [sbNoLos, ParseMainVerb("<verbClass>TorannMagic.Verb_SB</verbClass><requiresLineOfSight>false</requiresLineOfSight>")]);
        Check.Equal(false, sbNoLos.requireLineOfSight, "XML <requiresLineOfSight>false</requiresLineOfSight> clears vanilla requireLineOfSight");
        Check.Equal(false, sbNoLos.requiresLineOfSight, "XML <requiresLineOfSight>false</requiresLineOfSight> keeps requiresLineOfSight false");
        Check.Equal(false, (bool)requiresLos.Invoke(null, [sbNoLos, null])!, "RequiresLineOfSight reports false for no-LoS Verb_SB");

        var tmAsm = typeof(TorannMagicMod).Assembly;
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        string patchId = "rwom.regression.targeting.directowner." + Guid.NewGuid();
        var harmonyInst = Activator.CreateInstance(harmonyType, patchId)!;
        var directOwnerPatch = tmAsm.GetType("TorannMagic.Compatibility.VerbDirectOwnerNullTrackerGuardPatch", throwOnError: true)!;
        var processor = harmonyType.GetMethod("CreateClassProcessor", [typeof(Type)])!.Invoke(harmonyInst, [directOwnerPatch])!;
        processor.GetType().GetMethod("Patch", Type.EmptyTypes)!.Invoke(processor, null);
        Type TmType(string name) => tmAsm.GetType(name, throwOnError: true)!;
        Verb MakeVerb(string typeName)
        {
            var t = TmType(typeName);
            var v = (Verb)Activator.CreateInstance(t)!;
            v.verbProps = new AbilityUser.VerbProperties_Ability { verbClass = t };
            return v;
        }

        // 1b. Default no-LoS verb (Verb_Summon) WITH explicit <requiresLineOfSight>true</requiresLineOfSight> (e.g. Kure's TM_Bestow)
        var summonWithLos = new AbilityUser.VerbProperties_Ability { verbClass = TmType("TorannMagic.Verb_Summon"), requireLineOfSight = false, requiresLineOfSight = true };
        syncXml.Invoke(null, [summonWithLos, ParseMainVerb("<verbClass>TorannMagic.Verb_Summon</verbClass><requiresLineOfSight>true</requiresLineOfSight>")]);
        Check.Equal(true, summonWithLos.requireLineOfSight, "explicit <requiresLineOfSight>true</requiresLineOfSight> on Verb_Summon honors Kure override");
        Check.Equal(true, (bool)requiresLos.Invoke(null, [summonWithLos, null])!, "RequiresLineOfSight reports true for explicit LoS Verb_Summon");

        // 1c. Omitted tags default to true for standard projectile Verb_SB, and false for Verb_BLOS / Verb_AdvancedHeal / Verb_Regenerate
        var sbDefault = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_SB), requireLineOfSight = false, requiresLineOfSight = true };
        syncXml.Invoke(null, [sbDefault, ParseMainVerb("<verbClass>TorannMagic.Verb_SB</verbClass>")]);
        Check.Equal(true, sbDefault.requireLineOfSight, "omitted LoS tag on Verb_SB defaults requireLineOfSight to true");
        Check.Equal(true, (bool)requiresLos.Invoke(null, [sbDefault, null])!, "RequiresLineOfSight reports true for standard Verb_SB");

        var healDefault = new AbilityUser.VerbProperties_Ability { verbClass = TmType("TorannMagic.Verb_AdvancedHeal"), requireLineOfSight = true, requiresLineOfSight = true };
        syncXml.Invoke(null, [healDefault, ParseMainVerb("<verbClass>TorannMagic.Verb_AdvancedHeal</verbClass>")]);
        Check.Equal(false, healDefault.requireLineOfSight, "omitted LoS tag on Verb_AdvancedHeal defaults requireLineOfSight to false");
        Check.Equal(false, (bool)requiresLos.Invoke(null, [healDefault, null])!, "RequiresLineOfSight reports false for Verb_AdvancedHeal");

        // 2. Variant A travel classification
        Check.Equal(true, (bool)isTravelVerb.Invoke(null, [MakeVerb("TorannMagic.Verb_Blink")])!,
            "Verb_Blink is Variant A no-approach travel");
        Check.Equal(true, (bool)isTravelVerb.Invoke(null, [new Effect_Flight { verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Effect_Flight) } }])!,
            "Effect_Flight is Variant A no-approach travel");
        Check.Equal(true, (bool)isTravelVerb.Invoke(null, [MakeVerb("TorannMagic.Verb_PhaseStrike")])!,
            "Verb_PhaseStrike is Variant A no-approach travel");
        Check.Equal(false, (bool)isTravelVerb.Invoke(null, [new Verb_SB { verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_SB) } }])!,
            "Verb_SB is NOT travel and uses 2-click approach confirmation");

        // 3. 2-Click Approach Confirmation state machine + Ground-Cell walk-to-range + Impassable building targeting + Structure deployment + TryFindCastPosition patch
        var oldGame = Current.Game;
        var oldActiveLang = LanguageDatabase.activeLanguage;
        var oldGraniteArtifact = TorannMagicDefOf.TM_Artifact_Granite;
        var oldCastVerbJobDef = TorannMagicDefOf.TMCastAbilityVerb;
        Verse.AI.PathGrid? pathGrid = null;
        FogGrid? fogGrid = null;
        try
        {
            LanguageDatabase.activeLanguage = null;
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "tickManager", new TickManager());
            game.uniqueIDsManager = new UniqueIDsManager();
            Current.Game = game;

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.uniqueID = 77;
            map.info = new MapInfo { Size = new IntVec3(60, 1, 60) };
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.edificeGrid = new EdificeGrid(map);
            map.coverGrid = new CoverGrid(map);
            fogGrid = new FogGrid(map);
            map.fogGrid = fogGrid;
            map.weatherManager = (WeatherManager)RuntimeHelpers.GetUninitializedObject(typeof(WeatherManager));
            map.weatherManager.curWeather = new WeatherDef { maxRangeCap = -1f };
            pathGrid = new Verse.AI.PathGrid(map, new PathGridDef { defName = "AuditPath" });
            map.pathing = (Verse.AI.Pathing)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.Pathing));
            var pathCtx = new Verse.AI.PathingContext(map, pathGrid);
            GrimoireProgressionTests.Set(map.pathing, "normal", pathCtx);
            GrimoireProgressionTests.Set(map.pathing, "fenceBlocked", pathCtx);
            map.reservationManager = new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            map.pawnDestinationReservationManager = new PawnDestinationReservationManager();
            map.enrouteManager = new Verse.AI.EnrouteManager(map);
            map.attackTargetReservationManager = new Verse.AI.AttackTargetReservationManager(map);

            var (caster, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            caster.thingIDNumber = 501;
            caster.jobs = new Verse.AI.Pawn_JobTracker(caster);
            GrimoireProgressionTests.Set(caster, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(caster, "positionInt", new IntVec3(5, 0, 5));

            // 3a. 2-click approach confirmation: Click 1 arms (false), Click 2 on different cell re-arms (false), Click 2 on same cell confirms (true)
            clearPending.Invoke(null, null);
            var cellA = new LocalTargetInfo(new IntVec3(40, 0, 5));
            var cellB = new LocalTargetInfo(new IntVec3(42, 0, 5));
            var spotA = new IntVec3(25, 0, 5);
            Check.Equal(false, (bool)confirmApproach.Invoke(null, [caster, "verb:TM_Fireball", "Fireball", cellA, false, true, true, spotA])!,
                "first click outside range prompts confirmation and keeps Targeter open");
            Check.Equal(false, (bool)confirmApproach.Invoke(null, [caster, "verb:TM_Fireball", "Fireball", cellB, false, true, true, spotA])!,
                "clicking a different cell re-arms confirmation instead of confirming old target");
            Check.Equal(true, (bool)confirmApproach.Invoke(null, [caster, "verb:TM_Fireball", "Fireball", cellB, false, true, true, spotA])!,
                "second click on the same target confirms approach and closes Targeter");
            Check.Equal(false, (bool)confirmApproach.Invoke(null, [caster, "verb:TM_Fireball", "Fireball", cellB, false, true, true, spotA])!,
                "confirmed state was cleared so a fresh cast requires confirmation again");
            Check.Equal(false, (bool)confirmApproach.Invoke(null, [caster, "verb:TM_Fireball", "Fireball", cellA, true, false, true, IntVec3.Invalid])!,
                "unreachable/sealed target with no valid LoS cast position rejects immediately");

            // 3b. Bare ground IntVec3 (TargetLocation / TargetAoE) walk-to-range in TMJobDriver_CastAbilityVerb
            var aoeDef = f.AddAbility("TM_AoeGroundWalkProbe");
            aoeDef.MainVerb.range = 20f;
            aoeDef.MainVerb.requireLineOfSight = true;
            aoeDef.MainVerb.requiresLineOfSight = true;
            aoeDef.MainVerb.canCastInMelee = true;
            aoeDef.MainVerb.warmupTime = 1f;
            aoeDef.MainVerb.AbilityTargetCategory = AbilityUser.AbilityTargetCategory.TargetLocation;
            aoeDef.MainVerb.verbClass = typeof(WalkProbeVerb);
            var aoeAbility = new MagicAbility(magic) { Def = aoeDef };
            var aoeVerb = new WalkProbeVerb { caster = caster, Ability = aoeAbility, verbProps = aoeDef.MainVerb, verbTracker = new VerbTracker(caster) };
            TorannMagicDefOf.TMCastAbilityVerb ??= new JobDef { defName = "TMCastAbilityVerb" };

            var farGroundJob = new Verse.AI.Job(TorannMagicDefOf.TMCastAbilityVerb, new LocalTargetInfo(new IntVec3(35, 0, 5))) { verbToUse = aoeVerb, count = 1 };
            GrimoireProgressionTests.Set(caster.jobs, "curJob", farGroundJob);
            var farGroundToils = new WalkProbeDriver { pawn = caster, job = farGroundJob }.BuildToils();
            Check.Equal(2, farGroundToils.Count,
                "manual player cast on an out-of-range bare ground IntVec3 yields GotoCastPosition + combat toil");
            Check.Equal("GotoCastPosition", farGroundToils[0].debugName,
                "ground-cell out-of-range cast walks into range before casting");

            var nearGroundJob = new Verse.AI.Job(TorannMagicDefOf.TMCastAbilityVerb, new LocalTargetInfo(new IntVec3(12, 0, 5))) { verbToUse = aoeVerb, count = 1 };
            GrimoireProgressionTests.Set(caster.jobs, "curJob", nearGroundJob);
            var nearGroundToils = new WalkProbeDriver { pawn = caster, job = nearGroundJob }.BuildToils();
            Check.Equal(1, nearGroundToils.Count,
                "manual player cast on an in-range visible ground IntVec3 casts immediately without extra Goto toil");

            // 3c. Verb_SB & Verb_BLOS can target impassable buildings/turrets/walls (TM_Sabotage & Kure's 58 BreachingCharge skills)
            var turretBuildingDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            turretBuildingDef.defName = "Turret_MiniTurret_Probe";
            turretBuildingDef.category = ThingCategory.Building;
            turretBuildingDef.thingClass = typeof(Building);
            turretBuildingDef.passability = Traversability.Impassable;
            turretBuildingDef.fillPercent = 0.5f;
            turretBuildingDef.size = new IntVec2(1, 1);
            turretBuildingDef.building = new BuildingProperties { isEdifice = true };
            var enemyTurret = new Building { def = turretBuildingDef };
            GrimoireProgressionTests.Set(enemyTurret, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(enemyTurret, "positionInt", new IntVec3(12, 0, 5));
            map.thingGrid.Register(enemyTurret);
            map.edificeGrid.Register(enemyTurret);
            var grid = pathGrid.Grid_Unsafe;
            grid[map.cellIndices.CellToIndex(new IntVec3(12, 0, 5))] = Verse.AI.PathGrid.ImpassableCost;

            var sbVerb = new Verb_SB
            {
                caster = caster,
                verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_SB), range = 25f, requireLineOfSight = true, requiresLineOfSight = true }
            };
            var blosVerb = new Verb_BLOS
            {
                caster = caster,
                verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_BLOS), range = 25f, requireLineOfSight = false, requiresLineOfSight = false }
            };
            Check.Equal(false, new IntVec3(12, 0, 5).Walkable(map), "probe turret cell is genuinely impassable");
            Check.Equal(true, sbVerb.CanHitTargetFrom(caster.Position, new LocalTargetInfo(enemyTurret)),
                "Verb_SB can target an impassable turret/wall within range and LoS (TM_Sabotage / BreachingCharge)");
            Check.Equal(true, blosVerb.CanHitTargetFrom(caster.Position, new LocalTargetInfo(enemyTurret)),
                "Verb_BLOS can target an impassable turret/wall within range");

            // 3d. Shelf item resolution for Verb_EnchanterStone when target is Building_Storage
            var shelfDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            shelfDef.defName = "StoneShelfProbe";
            shelfDef.category = ThingCategory.Building;
            shelfDef.thingClass = typeof(Building_Storage);
            shelfDef.size = new IntVec2(1, 1);
            var chunkDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            chunkDef.defName = "ChunkGranite";
            chunkDef.category = ThingCategory.Item;
            chunkDef.size = new IntVec2(1, 1);
            var shelf = new Building_Storage { def = shelfDef };
            var chunk = new Thing { def = chunkDef, stackCount = 1 };
            var shelfCell = new IntVec3(8, 0, 8);
            GrimoireProgressionTests.Set(shelf, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(shelf, "positionInt", shelfCell);
            GrimoireProgressionTests.Set(chunk, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(chunk, "positionInt", shelfCell);
            map.thingGrid.Register(shelf);
            map.thingGrid.Register(chunk);
            if (TorannMagicDefOf.TM_Artifact_Granite == null)
            {
                var graniteArtifactDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                graniteArtifactDef.defName = "TM_Artifact_Granite";
                TorannMagicDefOf.TM_Artifact_Granite = graniteArtifactDef;
            }
            magic.MagicData.MagicPowerSkill_EnchanterStone.Clear();
            magic.MagicData.MagicPowerSkill_EnchanterStone.Add(new MagicPowerSkill { label = "TM_EnchanterStone_ver", level = 0 });
            var stoneSource = typeof(Verb_EnchanterStone).GetMethod("Source", flags)!;
            Check.Same(chunk, stoneSource.Invoke(null, [caster, caster, new LocalTargetInfo(shelf)]),
                "Verb_EnchanterStone.Source resolves eligible material stored on a shelf even when target is the shelf Building");

            // 3e. Non-destructive structure deployment over grass/conduit & Sentinel petrification ignoreThing
            var sentinelStructureDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            sentinelStructureDef.defName = "TM_Sentinel_Probe";
            sentinelStructureDef.category = ThingCategory.Building;
            sentinelStructureDef.passability = Traversability.PassThroughOnly;
            sentinelStructureDef.building = new BuildingProperties { isEdifice = true, isPowerConduit = false };
            var conduitDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            conduitDef.defName = "PowerConduit_Probe";
            conduitDef.category = ThingCategory.Building;
            conduitDef.passability = Traversability.Standable;
            conduitDef.size = new IntVec2(1, 1);
            conduitDef.building = new BuildingProperties { isEdifice = false, isPowerConduit = true, isTrap = false };
            var deployCell = new IntVec3(7, 0, 7);
            var conduit = new Building { def = conduitDef };
            GrimoireProgressionTests.Set(conduit, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(conduit, "positionInt", deployCell);
            map.thingGrid.Register(conduit);
            Check.Equal(true, (bool)canDeploy.Invoke(null, [map, deployCell, sentinelStructureDef, null])!,
                "Sentinel / summoned structure deploys cleanly over a floor power conduit");
            Check.Equal(false, (bool)canDeploy.Invoke(null, [map, new IntVec3(12, 0, 5), sentinelStructureDef, null])!,
                "Sentinel / summoned structure refuses to overwrite an existing edifice");

            // 3f. TryFindCastPosition_Base_Patch sets __result = true when caster is already in range and LoS
            var castPosPatch = typeof(TorannMagicMod).Assembly.GetType("TorannMagic.TorannMagicMod+TryFindCastPosition_Base_Patch", throwOnError: true)!
                .GetMethod("Prefix", flags)!;
            var req = new Verse.AI.CastPositionRequest { caster = caster, target = chunk, verb = blosVerb, maxRangeFromTarget = 25f };
            object?[] patchArgs = [req, IntVec3.Invalid, false];
            bool runVanilla = (bool)castPosPatch.Invoke(null, patchArgs)!;
            Check.Equal(false, runVanilla, "TryFindCastPosition_Base_Patch short-circuits when caster is already in range & LoS");
            Check.Equal(caster.Position, (IntVec3)patchArgs[1]!, "TryFindCastPosition_Base_Patch assigns caster.Position as dest");
            Check.Equal(true, (bool)patchArgs[2]!, "TryFindCastPosition_Base_Patch sets __result = true so AI does not abort GotoCastPosition");

            // 3g. Verb_GearRepair null-target safety for Kure cell/building abilities
            var oldGearHd = TorannMagicDefOf.TM_HediffGearRepair;
            var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
            caster.def.race.body ??= new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "AuditGearBody", hitPoints = 40 } } };
            using var healthPatch = new HealthCheckPatchScope();
            try
            {
                if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                    DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "AuditGearCap" });
                TorannMagicDefOf.TM_HediffGearRepair = new HediffDef { defName = "TM_HediffGearRepair_Probe", hediffClass = typeof(Hediff), initialSeverity = 0.5f };
                var gearVerb = new Verb_GearRepair { caster = caster, verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(Verb_GearRepair) } };
                GrimoireProgressionTests.Set(gearVerb, "currentTarget", new LocalTargetInfo(new IntVec3(6, 0, 6)));
                // Temporarily detach map so FleckMaker.ThrowDustPuff doesn't need Unity mesh data in headless mode
                GrimoireProgressionTests.Set(caster, "mapIndexOrState", (sbyte)-1);
                bool gearCast = (bool)typeof(Verb_GearRepair).GetMethod("TryCastShot", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(gearVerb, null)!;
                Check.Equal(true, gearCast, "Verb_GearRepair succeeds on non-Pawn target without NullReferenceException");
                Check.Equal(true, caster.health.hediffSet.HasHediff(TorannMagicDefOf.TM_HediffGearRepair),
                    "Verb_GearRepair falls back to caster when currentTarget.Thing is not a Pawn");
            }
            finally
            {
                TorannMagicDefOf.TM_HediffGearRepair = oldGearHd;
                DefDatabase<PawnCapacityDef>.Clear();
                foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
            }
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmonyInst, [patchId]);
            clearPending.Invoke(null, null);
            TorannMagicDefOf.TM_Artifact_Granite = oldGraniteArtifact;
            TorannMagicDefOf.TMCastAbilityVerb = oldCastVerbJobDef;
            pathGrid?.Dispose();
            fogGrid?.Dispose();
            Current.Game = oldGame;
            LanguageDatabase.activeLanguage = oldActiveLang;
        }

        // 4. XML & 7-language localization contract verification
        foreach (var (relPath, defName, expectedRange) in new[]
        {
            ("v1.7/Defs/AbilityDefs/Abilities_TMagic_FieldMedic.xml", "TM_Medigel", "1.42"),
            ("v1.7/Defs/AbilityDefs/Bridge/Bridge_Abilities_TMagic_FieldMedic.xml", "TM_Bridge_Medigel", "1.42")
        })
        {
            var doc = XDocument.Load(Path.Combine(f.Repository, relPath));
            var rangeVal = doc.Root!.Elements().Single(e => (string?)e.Element("defName") == defName).Descendants("range").Single().Value;
            Check.Equal(expectedRange, rangeVal, defName + " has melee diagonal range 1.42");
        }

        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified" })
        {
            string langFile = Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_Targeting.xml");
            Check.Equal(true, File.Exists(langFile), lang + " TM_Targeting.xml exists");
            var ldoc = XDocument.Load(langFile).Root!;
            Check.NotNull(ldoc.Element("TM_ConfirmApproachRange"), lang + " defines TM_ConfirmApproachRange");
            Check.NotNull(ldoc.Element("TM_ConfirmApproachLoS"), lang + " defines TM_ConfirmApproachLoS");
            Check.NotNull(ldoc.Element("TM_ConfirmApproachCursor"), lang + " defines TM_ConfirmApproachCursor");
        }
    }

    private static void DarkCovenTieredLoadoutsAndStrawWoodGolemWorkbenches(RuntimeFixture f)
    {
        // 1. MageWeapons.xml: TM_BaseWand defines TM_MageWand for all 3 wands; BaseSeerProtectorRing retains MageAttack
        var weaponsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/MageWeapons.xml")).Root!;
        var baseWand = weaponsDoc.Elements("ThingDef").Single(e => (string?)e.Attribute("Name") == "TM_BaseWand");
        var wandTags = baseWand.Element("weaponTags")?.Elements("li").Select(x => x.Value).ToArray() ?? [];
        Check.Equal(true, wandTags.Contains("TM_MageWand"), "TM_BaseWand exposes TM_MageWand weaponTag");
        Check.Equal(false, wandTags.Contains("MageAttack"), "TM_BaseWand does not pollute Seer MageAttack ring tag");

        foreach (string wandDefName in new[] { "TM_FireWand", "TM_IceWand", "TM_LightningWand" })
        {
            var wandElem = weaponsDoc.Elements("ThingDef").Single(e => (string?)e.Element("defName") == wandDefName);
            Check.Equal("TM_BaseWand", (string?)wandElem.Attribute("ParentName"), wandDefName + " inherits TM_BaseWand");
            Check.Equal(null, wandElem.Element("weaponTags"), wandDefName + " does not override inherited TM_BaseWand weaponTags");
            double wandPrice = double.Parse(wandElem.Element("statBases")!.Element("MarketValue")!.Value, System.Globalization.CultureInfo.InvariantCulture);
            Check.Equal(480.0, wandPrice, wandDefName + " MarketValue is 480");
        }

        // 2. TM_Apparel.xml: tiered coven apparel tags with uniform generateCommonality (0.001)
        var apparelDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/TM_Apparel.xml")).Root!;
        XElement GetApparel(string defName) => apparelDoc.Elements("ThingDef").Single(e => (string?)e.Element("defName") == defName);
        string[] GetApparelTags(string defName) => GetApparel(defName).Element("apparel")!.Element("tags")!.Elements("li").Select(x => x.Value).ToArray();

        foreach (string acolyteGarb in new[] { "TM_MantleOfProtection", "TM_MaestersCloak", "TM_DiscipleRobe" })
        {
            Check.Equal(true, GetApparelTags(acolyteGarb).Contains("TM_CovenAcolyteGarb"), acolyteGarb + " tagged TM_CovenAcolyteGarb");
            Check.Equal("0.001", GetApparel(acolyteGarb).Element("generateCommonality")?.Value, acolyteGarb + " keeps uniform 0.001 generateCommonality");
        }
        Check.Equal(false, GetApparelTags("DarkRobe").Contains("TM_CovenAcolyteGarb"), "400-magicyte DarkRobe excluded from TM_CovenAcolyteGarb");
        Check.Equal(false, GetApparelTags("ArchMageRobe").Contains("TM_CovenAcolyteGarb"), "ArchMageRobe excluded from TM_CovenAcolyteGarb");

        foreach (string invokerGarb in new[] { "TM_MaestersCloak", "TM_DiscipleRobe", "DarkRobe" })
        {
            Check.Equal(true, GetApparelTags(invokerGarb).Contains("TM_CovenInvokerGarb"), invokerGarb + " tagged TM_CovenInvokerGarb");
            Check.Equal("0.001", GetApparel(invokerGarb).Element("generateCommonality")?.Value, invokerGarb + " keeps uniform 0.001 generateCommonality");
        }

        foreach (string invokerHat in new[] { "TM_WizardHat", "TM_HoodOfProtection", "TM_DiscipleHood", "ArcaneHood" })
        {
            Check.Equal(true, GetApparelTags(invokerHat).Contains("TM_CovenInvokerHeadgear"), invokerHat + " tagged TM_CovenInvokerHeadgear");
            Check.Equal("0.001", GetApparel(invokerHat).Element("generateCommonality")?.Value, invokerHat + " keeps uniform 0.001 generateCommonality");
        }

        // 3. PawnKinds_Reclaimed.xml: Acolytes use wands + weaker garb; Invokers mix wands/rings + mid/high garb; Archmages keep rings + ArchMageRobe
        var kindsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/PawnDefs/PawnKinds_Reclaimed.xml")).Root!;
        XElement GetKind(string defName) => kindsDoc.Elements("PawnKindDef").Single(e => (string?)e.Element("defName") == defName);

        static double MinMoney(XElement kind)
        {
            string raw = kind.Element("weaponMoney")!.Value;
            return double.Parse(raw.Split('~')[0], System.Globalization.CultureInfo.InvariantCulture);
        }

        var acolyte = GetKind("TM_CovenAcolyte");
        Check.Equal(true, MinMoney(acolyte) >= 500.0, "TM_CovenAcolyte weaponMoney min >= 500 so 480-silver wands are never filtered out");
        var acolyteWeaponTags = acolyte.Element("weaponTags")!.Elements("li").Select(x => x.Value).ToArray();
        Check.Equal(true, acolyteWeaponTags.SequenceEqual(["TM_MageWand"]), "TM_CovenAcolyte uses TM_MageWand only");
        Check.Equal(null, acolyte.Element("apparelRequired"), "TM_CovenAcolyte no longer forces DarkRobe via apparelRequired");

        var invoker = GetKind("TM_CovenInvoker");
        Check.Equal(true, MinMoney(invoker) >= 500.0, "TM_CovenInvoker weaponMoney min >= 500 so both wands and rings are eligible");
        var invokerWeaponTags = invoker.Element("weaponTags")!.Elements("li").Select(x => x.Value).ToArray();
        Check.Equal(true, invokerWeaponTags.Contains("TM_MageWand") && invokerWeaponTags.Contains("MageAttack"),
            "TM_CovenInvoker mixes TM_MageWand and MageAttack");
        Check.Equal(null, invoker.Element("apparelRequired"), "TM_CovenInvoker uses specificApparelRequirements instead of fixed DarkRobe + Soulreaper cowl");

        var archmage = GetKind("TM_CovenArchmage");
        Check.Equal(true, archmage.Element("weaponTags")!.Elements("li").Select(x => x.Value).Contains("MageAttack"),
            "TM_CovenArchmage retains MageAttack elemental rings");
        var archmageReq = archmage.Element("apparelRequired")!.Elements("li").Select(x => x.Value).ToArray();
        Check.Equal(true, archmageReq.Contains("ArchMageRobe") && archmageReq.Contains("ArcaneHood"),
            "TM_CovenArchmage retains ArchMageRobe and ArcaneHood");

        // Hydrate SpecificApparelRequirement runtime instances and verify PawnApparelGenerator matching
        var torso = new BodyPartGroupDef { defName = "Torso" };
        var legs = new BodyPartGroupDef { defName = "Legs" };
        var shoulders = new BodyPartGroupDef { defName = "Shoulders" };
        var neck = new BodyPartGroupDef { defName = "Neck" };
        var waist = new BodyPartGroupDef { defName = "Waist" };
        var fullHead = new BodyPartGroupDef { defName = "FullHead" };
        var onSkin = new ApparelLayerDef { defName = "OnSkin" };
        var middle = new ApparelLayerDef { defName = "Middle" };
        var cloakLayer = new ApparelLayerDef { defName = "TM_Cloak" };
        var overhead = new ApparelLayerDef { defName = "Overhead" };

        var groupMap = new Dictionary<string, BodyPartGroupDef> { ["Torso"] = torso, ["Legs"] = legs };
        var layerMap = new Dictionary<string, ApparelLayerDef> { ["OnSkin"] = onSkin, ["Middle"] = middle, ["TM_Cloak"] = cloakLayer, ["Overhead"] = overhead };

        static SpecificApparelRequirement HydrateReq(XElement li, Dictionary<string, BodyPartGroupDef> groups, Dictionary<string, ApparelLayerDef> layers)
        {
            var req = new SpecificApparelRequirement();
            if (li.Element("bodyPartGroup") is { } bpg)
                GrimoireProgressionTests.Set(req, "bodyPartGroup", groups[bpg.Value]);
            if (li.Element("apparelLayer") is { } al)
                GrimoireProgressionTests.Set(req, "apparelLayer", layers[al.Value]);
            if (li.Element("requiredTag") is { } rt)
                GrimoireProgressionTests.Set(req, "requiredTag", rt.Value);
            return req;
        }

        static ThingDef BuildProbeApparel(string defName, BodyPartGroupDef[] groups, ApparelLayerDef[] layers, string[] tags)
        {
            var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            td.defName = defName;
            td.category = ThingCategory.Item;
            td.thingClass = typeof(Apparel);
            td.apparel = new ApparelProperties
            {
                bodyPartGroups = [.. groups],
                layers = [.. layers],
                tags = [.. tags]
            };
            return td;
        }

        var acolyteReqs = acolyte.Element("specificApparelRequirements")!.Elements("li").Select(x => HydrateReq(x, groupMap, layerMap)).ToArray();
        Check.Equal(3, acolyteReqs.Length, "TM_CovenAcolyte defines shirt, pants, and acolyte garb requirements");

        var shirtProbe = BuildProbeApparel("Apparel_BasicShirt", [torso, shoulders], [onSkin], ["IndustrialBasic"]);
        var pantsProbe = BuildProbeApparel("Apparel_Pants", [legs], [onSkin], ["IndustrialBasic"]);
        var mantleProbe = BuildProbeApparel("TM_MantleOfProtection", [shoulders, neck, waist], [cloakLayer], GetApparelTags("TM_MantleOfProtection"));
        var discipleProbe = BuildProbeApparel("TM_DiscipleRobe", [torso, shoulders, legs, waist], [middle], GetApparelTags("TM_DiscipleRobe"));
        var darkRobeProbe = BuildProbeApparel("DarkRobe", [torso, shoulders, legs, waist], [middle], GetApparelTags("DarkRobe"));
        var wizardHatProbe = BuildProbeApparel("TM_WizardHat", [fullHead], [overhead], GetApparelTags("TM_WizardHat"));

        static bool MatchesRequirement(SpecificApparelRequirement req, ThingDef thing)
        {
            bool tagMatch = !string.IsNullOrEmpty(req.RequiredTag) && thing.apparel.tags.Contains(req.RequiredTag);
            bool groupMatch = req.BodyPartGroup == null || thing.apparel.bodyPartGroups.Contains(req.BodyPartGroup);
            bool layerMatch = req.ApparelLayer == null || thing.apparel.layers.Contains(req.ApparelLayer);
            bool defMatch = req.ApparelDef == null || thing == req.ApparelDef;
            return tagMatch && groupMatch && layerMatch && defMatch;
        }

        Check.Equal(true, MatchesRequirement(acolyteReqs[0], shirtProbe),
            "TM_CovenAcolyte req[0] matches OnSkin shirt");
        Check.Equal(true, MatchesRequirement(acolyteReqs[1], pantsProbe),
            "TM_CovenAcolyte req[1] matches OnSkin pants");
        Check.Equal(true, MatchesRequirement(acolyteReqs[2], mantleProbe),
            "TM_CovenAcolyte req[2] matches Mantle of Protection (TM_Cloak layer)");
        Check.Equal(true, MatchesRequirement(acolyteReqs[2], discipleProbe),
            "TM_CovenAcolyte req[2] matches Disciple Robe (Middle layer)");
        Check.Equal(false, MatchesRequirement(acolyteReqs[2], darkRobeProbe),
            "TM_CovenAcolyte req[2] rejects 400-magicyte DarkRobe");

        var invokerReqs = invoker.Element("specificApparelRequirements")!.Elements("li").Select(x => HydrateReq(x, groupMap, layerMap)).ToArray();
        Check.Equal(4, invokerReqs.Length, "TM_CovenInvoker defines shirt, pants, invoker garb, and invoker headgear requirements");
        Check.Equal(true, MatchesRequirement(invokerReqs[2], discipleProbe) && MatchesRequirement(invokerReqs[2], darkRobeProbe),
            "TM_CovenInvoker garb requirement matches both Disciple Robe and DarkRobe");
        Check.Equal(true, MatchesRequirement(invokerReqs[3], wizardHatProbe),
            "TM_CovenInvoker headgear requirement matches Wizard Hat");

        // 4. Buildings_Golems.xml & RecipeDefGenerator runtime check for Straw & Wood Golem workbenches
        var golemsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/GolemDefs/Buildings_Golems.xml")).Root!;
        var unfinishedMaharal = golemsDoc.Elements("ThingDef").Single(e => (string?)e.Element("defName") == "TM_UnfinishedMaharalGolem");
        Check.Equal("(1,1)", unfinishedMaharal.Element("graphicData")!.Element("drawSize")!.Value.Trim(),
            "TM_UnfinishedMaharalGolem drawSize typo (1,1 is fixed to (1,1)");

        var strawElem = golemsDoc.Elements("ThingDef").Single(e => (string?)e.Element("defName") == "TM_StrawGolem_Workstation");
        var strawUsers = strawElem.Element("recipeMaker")!.Element("recipeUsers")!.Elements("li").Select(x => x.Value).ToArray();
        foreach (string expectedBench in new[] { "CraftingSpot", "HandTailoringBench", "ElectricTailoringBench", "TableArcaneForge" })
            Check.Equal(true, strawUsers.Contains(expectedBench), "TM_StrawGolem_Workstation craftable at " + expectedBench);
        Check.Equal(null, strawElem.Element("recipeMaker")!.Element("researchPrerequisite"),
            "TM_StrawGolem_Workstation requires no researchPrerequisite");

        var woodElem = golemsDoc.Elements("ThingDef").Single(e => (string?)e.Element("defName") == "TM_WoodGolem_Workstation");
        var woodUsers = woodElem.Element("recipeMaker")!.Element("recipeUsers")!.Elements("li").Select(x => x.Value).ToArray();
        foreach (string expectedBench in new[] { "CraftingSpot", "FueledSmithy", "ElectricSmithy", "TableArcaneForge" })
            Check.Equal(true, woodUsers.Contains(expectedBench), "TM_WoodGolem_Workstation craftable at " + expectedBench);
        Check.Equal(null, woodElem.Element("recipeMaker")!.Element("researchPrerequisite"),
            "TM_WoodGolem_Workstation requires no researchPrerequisite");

        // Invoke RimWorld.RecipeDefGenerator.CreateRecipeDefFromMaker on hydrated workstation ThingDefs
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefLang = LanguageDatabase.defaultLanguage;
        try
        {
            var enLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            enLang.folderName = "English";
            GrimoireProgressionTests.Set(enLang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(enLang, "workerInt", new LanguageWorker_English());
            GrimoireProgressionTests.Set(enLang, "wordInfo", new LanguageWordInfo());
            enLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["RecipeMake"] = new() { key = "RecipeMake", value = "make {0}" },
                ["RecipeMakeJobString"] = new() { key = "RecipeMakeJobString", value = "Making {0}." },
                ["RecipeMakeDescription"] = new() { key = "RecipeMakeDescription", value = "Make {0}." }
            };
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = enLang;

            var createRecipe = typeof(RecipeDefGenerator).GetMethod("CreateRecipeDefFromMaker", BindingFlags.NonPublic | BindingFlags.Static)!;
            var benchDefs = strawUsers.Concat(woodUsers).Distinct().ToDictionary(
                n => n,
                n => { var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef)); td.defName = n; td.label = n; return td; });

            var strawWsDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            strawWsDef.defName = "TM_StrawGolem_Workstation";
            strawWsDef.label = strawElem.Element("label")!.Value;
            strawWsDef.recipeMaker = new RecipeMakerProperties
            {
                productCount = 1,
                recipeUsers = strawUsers.Select(u => benchDefs[u]).ToList()
            };
            var makeStraw = (RecipeDef)createRecipe.Invoke(null, [strawWsDef, 1, false])!;
            Check.Equal("Make_TM_StrawGolem_Workstation", makeStraw.defName, "RecipeDefGenerator builds Make_TM_StrawGolem_Workstation");
            Check.Equal(4, makeStraw.recipeUsers.Count, "Make_TM_StrawGolem_Workstation binds all 4 recipeUsers");
            Check.Equal(true, makeStraw.AvailableNow, "Make_TM_StrawGolem_Workstation is AvailableNow without research");

            var woodWsDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            woodWsDef.defName = "TM_WoodGolem_Workstation";
            woodWsDef.label = woodElem.Element("label")!.Value;
            woodWsDef.recipeMaker = new RecipeMakerProperties
            {
                productCount = 1,
                recipeUsers = woodUsers.Select(u => benchDefs[u]).ToList()
            };
            var makeWood = (RecipeDef)createRecipe.Invoke(null, [woodWsDef, 1, false])!;
            Check.Equal("Make_TM_WoodGolem_Workstation", makeWood.defName, "RecipeDefGenerator builds Make_TM_WoodGolem_Workstation");
            Check.Equal(4, makeWood.recipeUsers.Count, "Make_TM_WoodGolem_Workstation binds all 4 recipeUsers");
            Check.Equal(true, makeWood.AvailableNow, "Make_TM_WoodGolem_Workstation is AvailableNow without research");
        }
        finally
        {
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefLang;
        }

        // 5. Codex and 7-language TM_GolemCraftRD documentation checks
        var codexDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Codex/Defs/RWoM_Codex.xml")).Root!;
        var golemCard = codexDoc.Elements("ICE.CodexCardDef").Single(e => (string?)e.Element("defName") == "RWoM_Codex_Golems");
        var codexAbout = golemCard.Element("about")!.Elements("li").Select(x => x.Value).ToArray();
        Check.Equal(true, codexAbout.Contains("TM_StrawGolem_Workstation") && codexAbout.Contains("TM_WoodGolem_Workstation"),
            "RWoM_Codex_Golems lists Straw and Wood Golem workstations");

        var researchDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ResearchDefs/ResearchProjects_Magic.xml")).Root!;
        string enDesc = researchDoc.Elements("ResearchProjectDef").Single(e => (string?)e.Element("defName") == "TM_GolemCraftRD").Element("description")!.Value;
        Check.Equal(true, enDesc.Contains("tailoring bench", StringComparison.OrdinalIgnoreCase) && enDesc.Contains("arcane forge", StringComparison.OrdinalIgnoreCase),
            "English TM_GolemCraftRD description documents Straw/Wood/Silk crafting benches");

        foreach (string relLangPath in new[]
        {
            "Languages/Russian/DefInjected/ResearchProjectDef/ResearchProjects_Magic_ResearchProjectDef.xml",
            "Languages/Ukrainian/DefInjected/ResearchProjectDef/ResearchProjects_Magic_translation.xml",
            "Languages/Spanish/DefInjected/ResearchProjectDef/ResearchProjects_Magic.xml",
            "Languages/Portuguese/DefInjected/ResearchProjectDef/ResearchProjects_Magic_translation.xml",
            "Languages/PortugueseBrazilian/DefInjected/ResearchProjectDef/ResearchProjects_Magic_translation.xml",
            "Languages/ChineseSimplified/DefInjected/ResearchProjectDef/ResearchProjects_Magic.xml"
        })
        {
            var ldoc = XDocument.Load(Path.Combine(f.Repository, relLangPath)).Root!;
            string? desc = ldoc.Element("TM_GolemCraftRD.description")?.Value;
            Check.Equal(true, !string.IsNullOrWhiteSpace(desc), relLangPath + " defines TM_GolemCraftRD.description");
        }
    }

    private static void TwentyFourClassBalancePatch17(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        // 1. Verify TraitDefs XML updates across modified classes
        var traitsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/TraitDefs/Traits.xml")).Root!;
        XElement TraitNode(string defName) => traitsDoc.Elements("TraitDef").Single(e => (string?)e.Element("defName") == defName);

        var innerFire = TraitNode("InnerFire");
        Check.Equal(true, innerFire.Element("disabledWorkTags")!.Elements("li").Any(x => x.Value == "Firefighting"),
            "InnerFire disables Firefighting");

        var commander = TraitNode("TM_Commander");
        var cmdOffsets = commander.Element("degreeDatas")!.Element("li")!.Element("statOffsets")!;
        Check.Equal(0.7f, float.Parse(cmdOffsets.Element("SocialImpact")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Commander SocialImpact +0.7");
        Check.Equal(-10f, float.Parse(cmdOffsets.Element("CarryingCapacity")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Commander CarryingCapacity -10");
        Check.Equal(0.2f, float.Parse(commander.Element("modExtensions")!.Element("li")!.Element("xpGain")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Commander xpGain +0.2");

        var apothecary = TraitNode("TM_Apothecary");
        Check.Equal(-0.2f, float.Parse(apothecary.Element("degreeDatas")!.Element("li")!.Element("statOffsets")!.Element("MiningSpeed")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Apothecary MiningSpeed -0.2");
        Check.Equal(true, apothecary.Element("modExtensions") == null, "Apothecary stamina penalties removed");

        var empathExt = TraitNode("TM_Empath").Element("modExtensions")!.Element("li")!;
        Check.Equal(-0.4f, float.Parse(empathExt.Element("maxMP")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Empath maxMP -0.4");
        Check.Equal(-0.2f, float.Parse(empathExt.Element("mpRegenRate")!.Value, System.Globalization.CultureInfo.InvariantCulture), "Empath mpRegenRate -0.2");

        // 2. Verify key ranked AbilityDefs & Summonable buildings in XML
        var geomancerXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Abilities_TMagic_Geomancer.xml")).Root!;
        var meteor3 = geomancerXml.Elements("TorannMagic.TMAbilityDef").Single(e => (string?)e.Element("defName") == "TM_Meteor_III").Element("MainVerb")!;
        Check.Equal("450", meteor3.Element("SecondsToRecharge")!.Value, "TM_Meteor_III cooldown 450s");
        Check.Equal("1", meteor3.Element("burstShotCount")!.Value, "TM_Meteor_III single wide meteorite (burstShotCount 1)");
        Check.Equal("6", meteor3.Element("TargetAoEProperties")!.Element("range")!.Value, "TM_Meteor_III wider radius 6");
        var geomancerBridgeXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Bridge/Bridge_Abilities_TMagic_Geomancer.xml")).Root!;
        var bridgeMeteor3 = geomancerBridgeXml.Elements("AbilityDef").Single(e => (string?)e.Element("defName") == "TM_Bridge_MeteorIII").Element("verbProperties")!;
        Check.Equal("1", bridgeMeteor3.Element("burstShotCount")!.Value, "TM_Bridge_MeteorIII single wide meteorite (burstShotCount 1)");
        Check.Equal("6", bridgeMeteor3.Element("TargetAoEProperties")!.Element("range")!.Value, "TM_Bridge_MeteorIII wider radius 6");
        var skyfallersXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Skyfallers.xml")).Root!;
        var meteorite3Sky = skyfallersXml.Elements("ThingDef").Single(e => (string?)e.Element("defName") == "TM_Meteorite_III").Element("skyfaller")!;
        Check.Equal("7", meteorite3Sky.Element("explosionRadius")!.Value, "TM_Meteorite_III wider explosionRadius 7");
        int r5Count = GenRadial.NumCellsInRadius(5) - 1;
        int r6Count = GenRadial.NumCellsInRadius(6) - 1;
        Check.Equal(true, r6Count > r5Count, $"Meteor III radius 6 ({r6Count} blocks) is wider than old radius 5 ({r5Count} blocks)");

        var summonBuildingsXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/Buildings_Summonable.xml")).Root!;
        Check.Equal(true, summonBuildingsXml.Elements("ThingDef").Any(e => (string?)e.Element("defName") == "TM_TeleportPod_V"), "TM_TeleportPod_V defined");

        // Verify every thingClass and verbClass across all AbilityDefs XMLs resolves to a real loaded Type
        var resolveAssemblies = new[] { typeof(MagicAbility).Assembly, typeof(AbilityUser.AbilityDef).Assembly, typeof(Thing).Assembly };
        foreach (string xmlPath in Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs"), "*.xml"))
        {
            var adoc = XDocument.Load(xmlPath).Root!;
            foreach (var classNode in adoc.Descendants().Where(x => x.Name.LocalName is "thingClass" or "verbClass"))
            {
                string typeName = classNode.Value.Trim();
                bool resolved = resolveAssemblies.Any(a => a.GetType(typeName, false) != null || a.GetType("Verse." + typeName, false) != null || a.GetType("RimWorld." + typeName, false) != null);
                Check.Equal(true, resolved, Path.GetFileName(xmlPath) + " resolves " + classNode.Name.LocalName + " " + typeName);
            }
        }

        var druidXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Abilities_TMagic_Druid.xml")).Root!;
        var callAnimalsXml = druidXml.Elements("TorannMagic.TMAbilityDef").Single(e => (string?)e.Element("defName") == "TM_CallAnimalsSkill");
        Check.Equal("TorannMagic.Verb_CallAnimals", callAnimalsXml.Element("MainVerb")!.Element("verbClass")!.Value, "TM_CallAnimalsSkill uses Verb_CallAnimals");
        Check.Equal("600", callAnimalsXml.Element("MainVerb")!.Element("SecondsToRecharge")!.Value, "TM_CallAnimalsSkill 600s cooldown");
        Check.Equal("UI/call_animals", callAnimalsXml.Element("uiIconPath")!.Value, "TM_CallAnimalsSkill uses dedicated UI/call_animals icon");

        var druidBridgeXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Bridge/Bridge_Abilities_TMagic_Druid.xml")).Root!;
        var callAnimalsBridge = druidBridgeXml.Elements("AbilityDef").Single(e => (string?)e.Element("defName") == "TM_Bridge_Callanimalsskill");
        Check.Equal("UI/call_animals", callAnimalsBridge.Element("iconPath")!.Value, "TM_Bridge_Callanimalsskill uses UI/call_animals icon");

        string callAnimalsIconPath = Path.Combine(f.Repository, "v1.7/Textures/UI/call_animals.png");
        Check.Equal(true, File.Exists(callAnimalsIconPath), "v1.7/Textures/UI/call_animals.png exists");
        byte[] iconBytes = File.ReadAllBytes(callAnimalsIconPath);
        int iconW = (iconBytes[16] << 24) | (iconBytes[17] << 16) | (iconBytes[18] << 8) | iconBytes[19];
        int iconH = (iconBytes[20] << 24) | (iconBytes[21] << 16) | (iconBytes[22] << 8) | iconBytes[23];
        Check.Equal(128, iconW, "call_animals.png width is 128");
        Check.Equal(128, iconH, "call_animals.png height is 128");
        Check.Equal((byte)6, iconBytes[25], "call_animals.png is RGBA (colorType 6)");

        // 3. Verify MagicData skill caps, costs, FoldReality cooldown branch, shared ownership, Chaos deduplication & CallAnimalsSkill
        var p = GrimoireProgressionTests.PawnWithComps(true, false);
        p.magic.coolDown = 1f;
        var md = p.magic.MagicData;

        foreach (var s in md.MagicPowerSkill_TechnoBit.Concat(md.MagicPowerSkill_TechnoWeapon))
        {
            Check.Equal(8, s.levelMax, s.label + " compressed to max 8");
            Check.Equal(1, s.costToLevel, s.label + " cost 1");
        }
        foreach (var s in md.MagicPowerSkill_TechnoTurret.Concat(md.MagicPowerSkill_Totems))
        {
            Check.Equal(5, s.levelMax, s.label + " compressed to max 5");
            Check.Equal(2, s.costToLevel, s.label + " cost 2");
        }
        Check.Equal(5, md.MagicPowerSkill_Teleport.Single(s => s.label == "TM_Teleport_ver").levelMax, "TM_Teleport_ver max 5");
        Check.Equal(5, md.MagicPowerSkill_Poison.Single(s => s.label == "TM_Poison_pwr").levelMax, "TM_Poison_pwr max 5");
        Check.Equal(5, md.MagicPowerSkill_Regenerate.Single(s => s.label == "TM_Regenerate_pwr").levelMax, "TM_Regenerate_pwr max 5");
        Check.Equal(5, md.MagicPowerSkill_ConsumeCorpse.Single(s => s.label == "TM_ConsumeCorpse_eff").levelMax, "TM_ConsumeCorpse_eff max 5");
        Check.Equal(2, md.MagicPowerSkill_CallAnimalsSkill.Count, "TM_CallAnimalsSkill has pwr and eff branches");

        var foldVer = md.MagicPowerSkill_FoldReality.Single(s => s.label == "TM_FoldReality_ver");
        Check.Equal(5, foldVer.levelMax, "TM_FoldReality_ver max 5");
        foldVer.level = 5;
        var foldAbility = new MagicAbility(p.magic) { Def = TorannMagicDefOf.TM_FoldReality };
        float foldCdMult = (float)typeof(MagicAbility).GetProperty("EffectiveCooldownMultiplier", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(foldAbility)!;
        Check.Equal(true, Math.Abs(foldCdMult - 0.75f) < 0.001f, "TM_FoldReality_ver L5 gives 0.75x cooldown multiplier");

        Check.Equal(true, md.MagicPowersSB.Any(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_ChainLightning)), "StormBorn owns ChainLightning");
        Check.Equal(true, md.MagicPowersS.Any(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sentinel)), "Summoner owns Sentinel");
        Check.Equal(true, md.MagicPowersPR.Any(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Heal)), "Priest owns Heal");
        Check.Equal(true, md.MagicPowersD.Any(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_CallAnimalsSkill)), "Druid owns CallAnimalsSkill");

        var chaosPool = md.AllMagicPowersForChaosMage;
        Check.Equal(chaosPool.Count, chaosPool.Select(x => x.abilityDef).Distinct().Count(), "ChaosMage pool has no duplicate shared spells");

        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Priest));
        Check.Same(md.MagicPowersPR.Single(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Heal)),
            TM_ClassState.PreferredMagicOwner(p.magic, TorannMagicDefOf.TM_Heal), "Priest resolves own TM_Heal owner");

        var regenType = typeof(MagicAbility).Assembly.GetType("TorannMagic.HediffComp_Regeneration", true)!;
        var regenComp = Activator.CreateInstance(regenType)!;
        regenType.GetMethod("SetPowerRank", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(regenComp, [5]);
        int hediffPwr = (int)regenType.GetField("hediffPwr", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(regenComp)!;
        Check.Equal(5, hediffPwr, "HediffComp_Regeneration supports rank 5 power scaling");

        // 4. Verify 7-language localization for new keys and Spirit Druid JobDef
        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified" })
        {
            var keyed = Directory.GetFiles(Path.Combine(f.Repository, "Languages", lang, "Keyed"), "*.xml")
                .SelectMany(path => XDocument.Load(path).Root!.Elements()).ToList();
            foreach (string key in new[] { "TM_FoldReality_ver", "TM_FoldReality_ver_desc", "TM_CallAnimalsSkill_pwr", "TM_CallAnimalsSkill_eff" })
                Check.Equal(true, keyed.Any(e => e.Name.LocalName == key && !string.IsNullOrWhiteSpace(e.Value)), lang + " defines " + key);

            var spiritJob = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "DefInjected/JobDef/TM_SpiritDruid.xml")).Root!;
            Check.Equal(true, !string.IsNullOrWhiteSpace(spiritJob.Element("TM_SpiritCallAnimalsSkill.reportString")?.Value),
                lang + " defines TM_SpiritCallAnimalsSkill.reportString");
        }

        // 5. Old-save migration & 1-for-1 skill-point refund across rescaled & expanded skill trees
        var legacy = new MagicData { MagicAbilityPoints = 3 };
        void SetLegacySkill(List<MagicPowerSkill> list, string label, int level, int oldMax, int oldCost)
        {
            var s = list.Single(x => x.label == label);
            s.level = level;
            s.levelMax = oldMax;
            s.costToLevel = oldCost;
        }
        SetLegacySkill(legacy.MagicPowerSkill_TechnoBit, "TM_TechnoBit_pwr", 15, 15, 1); // -> 8/8, refund 7
        SetLegacySkill(legacy.MagicPowerSkill_TechnoBit, "TM_TechnoBit_eff", 10, 15, 1); // -> 8/8, refund 2
        SetLegacySkill(legacy.MagicPowerSkill_TechnoBit, "TM_TechnoBit_ver", 6, 15, 1);  // -> 6/8, refund 0
        SetLegacySkill(legacy.MagicPowerSkill_TechnoWeapon, "TM_TechnoWeapon_pwr", 12, 15, 1); // -> 8/8, refund 4
        SetLegacySkill(legacy.MagicPowerSkill_TechnoWeapon, "TM_TechnoWeapon_eff", 0, 15, 1);
        SetLegacySkill(legacy.MagicPowerSkill_TechnoWeapon, "TM_TechnoWeapon_ver", 0, 15, 1);
        SetLegacySkill(legacy.MagicPowerSkill_TechnoTurret, "TM_TechnoTurret_pwr", 15, 15, 1); // 15 pts -> 5/5 (10 pts), refund 5
        SetLegacySkill(legacy.MagicPowerSkill_TechnoTurret, "TM_TechnoTurret_ver", 7, 15, 1);  // 7 pts  -> 3/5 (6 pts),  refund 1
        SetLegacySkill(legacy.MagicPowerSkill_TechnoTurret, "TM_TechnoTurret_eff", 1, 15, 1);  // 1 pt   -> 0/5 (0 pts),  refund 1
        SetLegacySkill(legacy.MagicPowerSkill_Totems, "TM_Totems_pwr", 15, 15, 1);             // 15 pts -> 5/5 (10 pts), refund 5
        SetLegacySkill(legacy.MagicPowerSkill_Totems, "TM_Totems_ver", 5, 15, 1);              // 5 pts  -> 2/5 (4 pts),  refund 1
        SetLegacySkill(legacy.MagicPowerSkill_Totems, "TM_Totems_eff", 0, 15, 1);
        SetLegacySkill(legacy.MagicPowerSkill_Teleport, "TM_Teleport_ver", 3, 3, 1);           // -> 3/5, refund 0
        SetLegacySkill(legacy.MagicPowerSkill_Poison, "TM_Poison_pwr", 3, 3, 1);               // -> 3/5, refund 0
        SetLegacySkill(legacy.MagicPowerSkill_Regenerate, "TM_Regenerate_pwr", 3, 3, 1);       // -> 3/5, refund 0
        SetLegacySkill(legacy.MagicPowerSkill_ConsumeCorpse, "TM_ConsumeCorpse_eff", 3, 3, 1); // -> 3/5, refund 0
        legacy.MagicPowerSkill_FoldReality.RemoveAll(s => s.label == "TM_FoldReality_ver");    // missing in old save

        var migrated = f.Load(f.Save(legacy));
        // Expected refund: 7 + 2 + 0 + 4 + 5 + 1 + 1 + 5 + 1 = 26 -> 3 + 26 = 29
        Check.Equal(29, migrated.MagicAbilityPoints, "Old save refunds exact excess/remainder skill points (26 refunded + 3 unspent)");
        Check.Equal(8, migrated.MagicPowerSkill_TechnoBit.Single(s => s.label == "TM_TechnoBit_pwr").level, "TM_TechnoBit_pwr clamped 15->8");
        Check.Equal(8, migrated.MagicPowerSkill_TechnoBit.Single(s => s.label == "TM_TechnoBit_pwr").levelMax, "TM_TechnoBit_pwr max 8");
        Check.Equal(6, migrated.MagicPowerSkill_TechnoBit.Single(s => s.label == "TM_TechnoBit_ver").level, "TM_TechnoBit_ver preserves 6/8");
        Check.Equal(5, migrated.MagicPowerSkill_TechnoTurret.Single(s => s.label == "TM_TechnoTurret_pwr").level, "TM_TechnoTurret_pwr 15->5");
        Check.Equal(2, migrated.MagicPowerSkill_TechnoTurret.Single(s => s.label == "TM_TechnoTurret_pwr").costToLevel, "TM_TechnoTurret_pwr cost 2");
        Check.Equal(3, migrated.MagicPowerSkill_TechnoTurret.Single(s => s.label == "TM_TechnoTurret_ver").level, "TM_TechnoTurret_ver 7pts -> 3/5");
        Check.Equal(0, migrated.MagicPowerSkill_TechnoTurret.Single(s => s.label == "TM_TechnoTurret_eff").level, "TM_TechnoTurret_eff 1pt -> 0/5 with 1pt refunded");
        Check.Equal(5, migrated.MagicPowerSkill_Totems.Single(s => s.label == "TM_Totems_pwr").level, "TM_Totems_pwr 15->5");
        Check.Equal(2, migrated.MagicPowerSkill_Totems.Single(s => s.label == "TM_Totems_ver").level, "TM_Totems_ver 5pts -> 2/5");
        Check.Equal(5, migrated.MagicPowerSkill_Teleport.Single(s => s.label == "TM_Teleport_ver").levelMax, "Old save TM_Teleport_ver cap upgraded 3->5");
        Check.Equal(5, migrated.MagicPowerSkill_Poison.Single(s => s.label == "TM_Poison_pwr").levelMax, "Old save TM_Poison_pwr cap upgraded 3->5");
        Check.Equal(5, migrated.MagicPowerSkill_Regenerate.Single(s => s.label == "TM_Regenerate_pwr").levelMax, "Old save TM_Regenerate_pwr cap upgraded 3->5");
        Check.Equal(5, migrated.MagicPowerSkill_ConsumeCorpse.Single(s => s.label == "TM_ConsumeCorpse_eff").levelMax, "Old save TM_ConsumeCorpse_eff cap upgraded 3->5");
        Check.Equal(5, migrated.MagicPowerSkill_FoldReality.Single(s => s.label == "TM_FoldReality_ver").levelMax, "Old save receives TM_FoldReality_ver 0/5");

        var reloaded = f.Load(f.Save(migrated));
        Check.Equal(29, reloaded.MagicAbilityPoints, "Second save/load cycle is idempotent and does not double-refund points");
        Check.Equal(3, reloaded.MagicPowerSkill_TechnoTurret.Single(s => s.label == "TM_TechnoTurret_ver").level, "Second save/load preserves migrated 3/5 level");

        // 6. UpdateAutocastDef survives missing/uninstalled addon custom power defs in old saves without NullReferenceException
        p.magic.MagicData.MagicPowersCustom.Add(new MagicPower { TMabilityDefs = [null!] });
        p.magic.UpdateAutocastDef();
        var fPawn = GrimoireProgressionTests.PawnWithComps(false, true);
        fPawn.might.MightData.MightPowersCustom.Add(new MightPower { TMabilityDefs = [null!] });
        fPawn.might.UpdateAutocastDef();

        // 7. Every type holding static Unity asset fields in TorannMagic / Core carries [StaticConstructorOnStartup]
        var unityAssetTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "Texture", "Texture2D", "Material", "Shader", "Graphic", "GameObject", "MaterialPropertyBlock", "Mesh", "ComputeShader"
        };
        foreach (var asm in new[] { typeof(TorannMagicMod).Assembly, typeof(TorannMagic.Core.SpellIdentityExtension).Assembly })
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }
            foreach (var t in types)
            {
                if (t.GetCustomAttributesData().Any(a => a.AttributeType.Name.StartsWith("StaticConstructorOnStartup", StringComparison.Ordinal)))
                    continue;
                foreach (var field in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    for (var ft = field.FieldType; ft != null; ft = ft.BaseType)
                    {
                        Check.Equal(false, unityAssetTypes.Contains(ft.Name),
                            t.FullName + "." + field.Name + " (" + field.FieldType.Name + ") requires [StaticConstructorOnStartup]");
                    }
                }
            }
        }
    }

    private static HashSet<Pawn>? syntheticUndeadProbeSet;
    public static bool SyntheticEndCurrentJobPrefix(Verse.AI.Pawn_JobTracker __instance, Pawn ___pawn)
    {
        if (syntheticUndeadProbeSet != null && syntheticUndeadProbeSet.Contains(___pawn))
        {
            __instance.curJob = null;
            return false;
        }
        return true;
    }

    private static void MasterAutoDevourStopFeastValuableCorpseProtectionAndCapacitySummary(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        // 1. FleshProgress.ProtectValuableCorpses defaults to true and persists across Scribe save/load
        var progress = new TorannMagic.FleshDevelopment.FleshProgress();
        Check.Equal(true, progress.AutoDevour, "AutoDevour defaults to true");
        Check.Equal(true, progress.ProtectValuableCorpses, "ProtectValuableCorpses defaults to true");
        progress.ProtectValuableCorpses = false;
        string savePath = Path.Combine(f.WorkingDirectory, "flesh-protect-valuable.xml");
        try
        {
            Scribe.saver.InitSaving(savePath, "test");
            Scribe_Deep.Look(ref progress, "progress");
            Scribe.saver.FinalizeSaving();
        }
        finally { Scribe.ForceStop(); }

        TorannMagic.FleshDevelopment.FleshProgress loadedProgress = null!;
        try
        {
            Scribe.loader.InitLoading(savePath);
            Scribe_Deep.Look(ref loadedProgress, "progress");
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }

        Check.NotNull(loadedProgress, "FleshProgress loaded from Scribe");
        Check.Equal(false, loadedProgress.ProtectValuableCorpses, "ProtectValuableCorpses=false persists across Scribe save/load");

        // 2. Valuable & claimed corpse filtering, Master Auto-Devour, StopAll, Capacity math & Owner Gizmos
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(DesignationDefOf));
        var oldGame = Current.Game;
        var oldMarketValue = StatDefOf.MarketValue;
        var oldHaulDef = DesignationDefOf.Haul;
        var oldDesigDefs = DefDatabase<DesignationDef>.AllDefsListForReading.ToArray();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var oldSettings = Settings.Instance;
        Settings.Instance ??= new Settings();
        var oldUpkeepMult = Settings.Instance.undeadUpkeepMultiplier;
        var oldLang = LanguageDatabase.activeLanguage;
        var iconCache = (Dictionary<string, UnityEngine.Texture2D>)typeof(TorannMagic.FleshDevelopment.FleshGizmoPatches)
            .GetField("IconCache", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var prevIcons = new Dictionary<string, UnityEngine.Texture2D>(iconCache);
        using var healthPatch = new HealthCheckPatchScope();
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        string jobPatchId = "rwom.regression.undeadjob." + Guid.NewGuid();
        var jobHarmony = Activator.CreateInstance(harmonyType, jobPatchId)!;
        var endJobPrefix = Activator.CreateInstance(
            harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(UserReportedBugFixesTests).GetMethod(nameof(SyntheticEndCurrentJobPrefix))!)!;
        harmonyType.GetMethod("Patch")!.Invoke(jobHarmony,
            [typeof(Verse.AI.Pawn_JobTracker).GetMethod(nameof(Verse.AI.Pawn_JobTracker.EndCurrentJob)), endJobPrefix, null, null, null]);
        var skipFleckPrefix = Activator.CreateInstance(
            harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(UserReportedBugFixesTests).GetMethod(nameof(SkipPhysiology))!)!;
        foreach (var puff in typeof(FleckMaker).GetMethods().Where(m => m.Name == "ThrowMetaPuffs"))
            harmonyType.GetMethod("Patch")!.Invoke(jobHarmony, [puff, skipFleckPrefix, null, null, null]);
        syntheticUndeadProbeSet = new HashSet<Pawn>();
        try
        {
            StatDefOf.MarketValue ??= new StatDef { defName = "MarketValue" };
            var claimDesigDef = new DesignationDef { defName = "UndeadClaimProbe", targetType = TargetType.Thing };
            DefDatabase<DesignationDef>.Add(claimDesigDef);
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "UndeadProbeCap" });
            if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_FleshProgressHD") == null)
                DefDatabase<HediffDef>.Add(new HediffDef { defName = "TM_FleshProgressHD", hediffClass = typeof(TorannMagic.FleshDevelopment.Hediff_FleshDevelopment) });
            Settings.Instance.undeadUpkeepMultiplier = 1f;

            var enLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            enLang.folderName = "English";
            GrimoireProgressionTests.Set(enLang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(enLang, "workerInt", new LanguageWorker_English());
            GrimoireProgressionTests.Set(enLang, "wordInfo", new LanguageWordInfo());
            var enXml = XDocument.Load(Path.Combine(f.Repository, "Languages/English/Keyed/TM_FleshDevelopment.xml")).Root!;
            var undeadTabXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages/English/Keyed/TM_UndeadTab.xml")).Root!;
            enLang.keyedReplacements = enXml.Elements().Concat(undeadTabXml.Elements()).ToDictionary(
                e => e.Name.LocalName,
                e => new LoadedLanguage.KeyedReplacement { key = e.Name.LocalName, value = e.Value });
            LanguageDatabase.activeLanguage = enLang;

            var dummyTex = (UnityEngine.Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(UnityEngine.Texture2D));
            foreach (string iconName in new[] { "01-devour-flesh", "04-harden-skin", "07-mighty-flesh", "10-flesh-grimoire", "11-stop-feast" })
                iconCache[iconName] = dummyTex;

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var tickMgr = new TickManager();
            GrimoireProgressionTests.Set(tickMgr, "ticksGameInt", 10000);
            GrimoireProgressionTests.Set(game, "tickManager", tickMgr);
            GrimoireProgressionTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            game.questManager = new QuestManager();
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.events = new MapEvents(map);
            map.designationManager = new DesignationManager(map);
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            var playerFaction = new Faction { def = new FactionDef { isPlayer = true } };
            var ownerBundle = GrimoireProgressionTests.PawnWithComps(true, false);
            var owner = ownerBundle.pawn;
            owner.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Necromancer));
            ownerBundle.magic.SetIsMagicUser();
            GrimoireProgressionTests.Set(owner, "factionInt", playerFaction);
            GrimoireProgressionTests.Set(owner, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(owner, "positionInt", new IntVec3(2, 0, 2));

            Pawn MakeOwnedUndead(bool humanlike, float combatPower)
            {
                var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                td.category = ThingCategory.Pawn;
                td.stackLimit = 1;
                var corePart = new BodyPartRecord { def = new BodyPartDef { defName = "UndeadCoreProbe", hitPoints = 40 } };
                var bodyDef = new BodyDef { defName = "UndeadBodyProbe", corePart = corePart };
                GrimoireProgressionTests.Set(bodyDef, "cachedAllParts", new List<BodyPartRecord> { corePart });
                td.race = new RaceProperties
                {
                    intelligence = humanlike ? Intelligence.Humanlike : Intelligence.Animal,
                    meatDef = MakeBookDef("Meat_Probe"),
                    body = bodyDef
                };
                GrimoireProgressionTests.Set(td.race, "fleshType", new FleshTypeDef { isOrganic = true });
                var kd = new PawnKindDef { defName = humanlike ? "UndeadHum" : "UndeadAnim", race = td, combatPower = combatPower };
                var u = new Pawn { def = td, kindDef = kd };
                u.health = new Pawn_HealthTracker(u);
                u.mindState = (Verse.AI.Pawn_MindState)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.Pawn_MindState));
                u.mindState.mentalStateHandler = new Verse.AI.MentalStateHandler(u);
                u.jobs = new Verse.AI.Pawn_JobTracker(u);
                if (humanlike) u.equipment = new Pawn_EquipmentTracker(u);
                GrimoireProgressionTests.Set(u, "factionInt", playerFaction);
                GrimoireProgressionTests.Set(u, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(u, "positionInt", new IntVec3(3, 0, 3));

                var undeadCompType = typeof(TorannMagicMod).Assembly.GetType("TorannMagic.HediffComp_Undead", true)!;
                var link = (HediffComp)Activator.CreateInstance(undeadCompType, true)!;
                GrimoireProgressionTests.Set(link, "linkedPawn", owner);
                var hdDef = new HediffDef { defName = humanlike ? "TM_UndeadHD" : "TM_UndeadAnimalHD" };
                var hd = new HediffWithComps { pawn = u, def = hdDef, comps = [link] };
                link.parent = hd;
                u.health.hediffSet.hediffs.Add(hd);
                TorannMagic.FleshDevelopment.FleshRepository.Ensure(u);
                ownerBundle.magic.supportedUndead.Add(u);
                syntheticUndeadProbeSet!.Add(u);
                return u;
            }

            var undead1 = MakeOwnedUndead(humanlike: true, combatPower: 50f);
            var undead2 = MakeOwnedUndead(humanlike: false, combatPower: 150f);
            var state1 = TorannMagic.FleshDevelopment.FleshRepository.TryGet(undead1)!;
            var state2 = TorannMagic.FleshDevelopment.FleshRepository.TryGet(undead2)!;

            Corpse MakeAnimalCorpse(string name, float marketValue, float leatherValue, BodyPartGroupDef? trophyGroup = null, bool specialButcher = false)
            {
                var leatherDef = MakeBookDef("Leather_" + name);
                leatherDef.statBases = [new StatModifier { stat = StatDefOf.MarketValue, value = leatherValue }];
                var raceDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                raceDef.defName = name;
                raceDef.category = ThingCategory.Pawn;
                raceDef.stackLimit = 1;
                raceDef.statBases = [new StatModifier { stat = StatDefOf.MarketValue, value = marketValue }];
                if (specialButcher)
                    raceDef.butcherProducts = [new ThingDefCountClass(MakeBookDef("Trophy_" + name), 1)];
                raceDef.race = new RaceProperties { intelligence = Intelligence.Animal, meatDef = MakeBookDef("Meat_" + name), leatherDef = leatherDef };
                GrimoireProgressionTests.Set(raceDef.race, "fleshType", new FleshTypeDef { isOrganic = true });
                var lifeStage = new PawnKindLifeStage();
                if (trophyGroup != null)
                    lifeStage.butcherBodyPart = new BodyPartToDrop { bodyPartGroup = trophyGroup, thing = MakeBookDef("Horn_" + name) };
                var kind = new PawnKindDef { defName = name, race = raceDef, lifeStages = [lifeStage] };
                var body = new Pawn { def = raceDef, kindDef = kind, health = null! };
                body.health = new Pawn_HealthTracker(body);
                var c = new Corpse { def = MakeBookDef("Corpse_" + name), InnerPawn = body };
                GrimoireProgressionTests.Set(c, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(c, "positionInt", new IntVec3(4, 0, 4));
                return c;
            }

            var ratCorpse = MakeAnimalCorpse("RatProbe", marketValue: 35f, leatherValue: 2.0f);
            var thrumboHornCorpse = MakeAnimalCorpse("ThrumboHornProbe", marketValue: 300f, leatherValue: 2.0f, trophyGroup: new BodyPartGroupDef { defName = "HornAttackTool" });
            var highValueCorpse = MakeAnimalCorpse("ApexBeastProbe", marketValue: 4000f, leatherValue: 3.0f);
            var exoticFurCorpse = MakeAnimalCorpse("ThrumboFurProbe", marketValue: 300f, leatherValue: 14.0f);
            var butcherProductCorpse = MakeAnimalCorpse("SpecialYieldProbe", marketValue: 200f, leatherValue: 2.0f, specialButcher: true);

            Check.Equal(false, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.IsValuableCorpse(ratCorpse), "ordinary wild rat corpse is not valuable");
            Check.Equal(true, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, ratCorpse), "ordinary wild rat corpse is eligible for auto-devour");

            foreach (var (valuable, desc) in new[]
            {
                (thrumboHornCorpse, "trophy butcherBodyPart (Thrumbo horn / Elephant tusk)"),
                (highValueCorpse, "high MarketValue >= 1000"),
                (exoticFurCorpse, "exotic pelt leather MarketValue >= 8"),
                (butcherProductCorpse, "special ThingDef.butcherProducts")
            })
            {
                Check.Equal(true, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.IsValuableCorpse(valuable), desc + " detected as valuable");
                Check.Equal(false, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, valuable), desc + " protected from auto-devour by default");
            }

            // HAR non-baseline humanlike race corpse (e.g. Revia with MarketValue >= 1750, custom tail/soulstone butcher products, and high leather value)
            // must NOT be misclassified as an animal trophy pelt, while player-faction HAR colonists remain protected by UnprotectedBody.
            var reviaLeatherDef = MakeBookDef("Leather_ReviaProbe");
            reviaLeatherDef.statBases = [new StatModifier { stat = StatDefOf.MarketValue, value = 12.0f }];
            var reviaRaceDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            reviaRaceDef.defName = "Alien_ReviaRaceProbe";
            reviaRaceDef.category = ThingCategory.Pawn;
            reviaRaceDef.stackLimit = 1;
            reviaRaceDef.statBases = [new StatModifier { stat = StatDefOf.MarketValue, value = 1850f }];
            reviaRaceDef.butcherProducts = [new ThingDefCountClass(MakeBookDef("ReviaSoulstoneProbe"), 1)];
            reviaRaceDef.race = new RaceProperties { intelligence = Intelligence.Humanlike, meatDef = MakeBookDef("Meat_ReviaProbe"), leatherDef = reviaLeatherDef };
            GrimoireProgressionTests.Set(reviaRaceDef.race, "fleshType", new FleshTypeDef { isOrganic = true });
            var reviaLifeStage = new PawnKindLifeStage
            {
                butcherBodyPart = new BodyPartToDrop { bodyPartGroup = new BodyPartGroupDef { defName = "ReviaTailGroup" }, thing = MakeBookDef("ReviaTailTrophy") }
            };
            var reviaKind = new PawnKindDef { defName = "ReviaMarauderProbe", race = reviaRaceDef, lifeStages = [reviaLifeStage] };
            var hostileReviaFaction = new Faction { def = new FactionDef { isPlayer = false } };
            GrimoireProgressionTests.Set(playerFaction, "relations", new List<FactionRelation>
            {
                new() { other = hostileReviaFaction, kind = FactionRelationKind.Hostile }
            });
            GrimoireProgressionTests.Set(hostileReviaFaction, "relations", new List<FactionRelation>
            {
                new() { other = playerFaction, kind = FactionRelationKind.Hostile }
            });
            var reviaRaiderBody = new Pawn { def = reviaRaceDef, kindDef = reviaKind, health = null! };
            reviaRaiderBody.health = new Pawn_HealthTracker(reviaRaiderBody);
            GrimoireProgressionTests.Set(reviaRaiderBody, "factionInt", hostileReviaFaction);
            var reviaRaiderCorpse = new Corpse { def = MakeBookDef("Corpse_ReviaRaiderProbe"), InnerPawn = reviaRaiderBody };
            GrimoireProgressionTests.Set(reviaRaiderCorpse, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(reviaRaiderCorpse, "positionInt", new IntVec3(5, 0, 4));

            Check.Equal(false, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.IsValuableCorpse(reviaRaiderCorpse),
                "HAR humanlike Revia corpse is never classified as an animal trophy corpse despite MarketValue >= 1000 and butcher products");
            Check.Equal(true, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, reviaRaiderCorpse),
                "hostile/unclaimed HAR Revia corpse is eligible for undead auto-devour while ProtectValuableCorpses is enabled");

            var reviaColonistBody = new Pawn { def = reviaRaceDef, kindDef = reviaKind, health = null! };
            reviaColonistBody.health = new Pawn_HealthTracker(reviaColonistBody);
            GrimoireProgressionTests.Set(reviaColonistBody, "factionInt", playerFaction);
            var reviaColonistCorpse = new Corpse { def = MakeBookDef("Corpse_ReviaColonistProbe"), InnerPawn = reviaColonistBody };
            GrimoireProgressionTests.Set(reviaColonistCorpse, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(reviaColonistCorpse, "positionInt", new IntVec3(5, 0, 5));
            Check.Equal(false, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, reviaColonistCorpse),
                "player-faction HAR Revia colonist corpse remains strictly protected from auto-devour");

            state1.ProtectValuableCorpses = false;
            Check.Equal(true, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, thrumboHornCorpse),
                "disabling ProtectValuableCorpses permits auto-devouring valuable corpses");

            // Player designation (Haul / Strip / ExtractSkull) blocks auto-devour even on ordinary corpses and even when ProtectValuableCorpses is off
            map.designationManager.AddDesignation(new Designation(ratCorpse, claimDesigDef));
            Check.Equal(true, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.IsClaimedByColony(ratCorpse), "designated corpse is claimed by colony");
            Check.Equal(false, TorannMagic.FleshDevelopment.JobGiver_UndeadScavenge.EligibleForAutoDevour(undead1, state1, ratCorpse),
                "designated corpse is excluded from auto-devour");
            map.designationManager.RemoveAllDesignationsOn(ratCorpse);
            state1.ProtectValuableCorpses = true;

            // 3. StopAll & Master Auto-Devour / Master ProtectValuable job cancellation vs playerForced manual Devour
            var devourJobDef = new JobDef { defName = "TM_FleshDevour", driverClass = typeof(TorannMagic.FleshDevelopment.JobDriver_FleshDevour) };
            Check.Equal(false, TorannMagic.FleshDevelopment.FleshActions.HasActiveOwnedFeastOrDevour(owner), "idle owned undead reports no active Feast or auto-devour");

            undead1.jobs.curJob = new Verse.AI.Job(devourJobDef, ratCorpse) { playerForced = false };
            state2.FeastUntil = TorannMagic.FleshDevelopment.FleshActions.Now + 1200;
            Check.Equal(true, TorannMagic.FleshDevelopment.FleshActions.HasActiveOwnedFeastOrDevour(owner), "active Feast or auto-devour detected on owner");

            TorannMagic.FleshDevelopment.FleshActions.StopAll(owner);
            Check.Equal(0, state2.FeastUntil, "StopAll ends active Feast on owned undead");
            Check.Equal(null, undead1.jobs.curJob, "StopAll interrupts running autonomous TM_FleshDevour job");
            Check.Equal(false, TorannMagic.FleshDevelopment.FleshActions.HasActiveOwnedFeastOrDevour(owner), "after StopAll no active Feast or auto-devour remains");

            // Master Auto-Devour OFF cancels unforced devour but preserves playerForced manual devour
            undead1.jobs.curJob = new Verse.AI.Job(devourJobDef, ratCorpse) { playerForced = false };
            undead2.jobs.curJob = new Verse.AI.Job(devourJobDef, thrumboHornCorpse) { playerForced = true };
            Check.Equal(true, TorannMagic.FleshDevelopment.FleshActions.AnyOwnedAutoDevour(owner), "AnyOwnedAutoDevour initially true");
            TorannMagic.FleshDevelopment.FleshActions.SetAllAutoDevour(owner, false);
            Check.Equal(false, state1.AutoDevour, "SetAllAutoDevour(false) disables undead1 AutoDevour");
            Check.Equal(false, state2.AutoDevour, "SetAllAutoDevour(false) disables undead2 AutoDevour");
            Check.Equal(false, TorannMagic.FleshDevelopment.FleshActions.AnyOwnedAutoDevour(owner), "AnyOwnedAutoDevour now false");
            Check.Equal(null, undead1.jobs.curJob, "SetAllAutoDevour(false) interrupts autonomous TM_FleshDevour");
            Check.NotNull(undead2.jobs.curJob, "SetAllAutoDevour(false) preserves playerForced manual TM_FleshDevour");
            undead2.jobs.curJob = null;

            // Re-enabling ProtectValuableCorpses cancels autonomous feeding on a Thrumbo while keeping autonomous feeding on a Rat
            TorannMagic.FleshDevelopment.FleshActions.SetAllAutoDevour(owner, true);
            TorannMagic.FleshDevelopment.FleshActions.SetAllProtectValuable(owner, false);
            undead1.jobs.curJob = new Verse.AI.Job(devourJobDef, thrumboHornCorpse) { playerForced = false };
            undead2.jobs.curJob = new Verse.AI.Job(devourJobDef, ratCorpse) { playerForced = false };
            TorannMagic.FleshDevelopment.FleshActions.SetAllProtectValuable(owner, true);
            Check.Equal(null, undead1.jobs.curJob, "SetAllProtectValuable(true) aborts in-progress auto-devour targeting Thrumbo");
            Check.NotNull(undead2.jobs.curJob, "SetAllProtectValuable(true) keeps in-progress auto-devour targeting ordinary rat");
            undead2.jobs.curJob = null;

            // 4. Undead mana capacity calculation & OwnerUndeadSummary
            owner.needs ??= new Pawn_NeedsTracker(owner);
            var mana = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
            GrimoireProgressionTests.Set(mana, "pawn", owner);
            mana.drainUndead = 0.00063f; // 1 humanoid (0.00036) + 150cp animal (0.00027)
            mana.lastGainPct = 0.00108f; // exactly 3 more humanoids (3 * 0.00036 = 0.00108) or 600 animal combat power
            owner.needs.AllNeeds.Add(mana);

            var cap = TorannMagic.FleshDevelopment.FleshPresentation.CalculateUndeadCapacity(owner);
            Check.Equal(2, cap.total, "capacity counts 2 total owned undead");
            Check.Equal(1, cap.humanoids, "capacity counts 1 humanoid undead");
            Check.Equal(1, cap.animals, "capacity counts 1 animal undead");
            Check.Equal(3, cap.moreHumanoids, "capacity calculates 3 additional sustainable humanoid undead");
            Check.Equal(600, cap.moreAnimalCombatPower, "capacity calculates 600 additional sustainable animal combat power");
            Check.Equal(0, cap.overByHumanoids, "positive net mana regen reports 0 overload");

            string summaryText = TorannMagic.FleshDevelopment.FleshPresentation.OwnerUndeadSummary(owner);
            Check.Equal(true, summaryText.Contains("~3 more humanoid", StringComparison.Ordinal), "OwnerUndeadSummary formats remaining humanoid headroom");

            mana.lastGainPct = -0.00050f; // negative net mana regen -> over by ceil(0.00050 / 0.00036) = 2 humanoids
            var overloadCap = TorannMagic.FleshDevelopment.FleshPresentation.CalculateUndeadCapacity(owner);
            Check.Equal(0, overloadCap.moreHumanoids, "negative net mana regen reports 0 additional capacity");
            Check.Equal(2, overloadCap.overByHumanoids, "negative net mana regen reports ~2 humanoids over sustainable limit");

            // 5. Necromancer gizmos via FleshGizmoPatches.Postfix
            mana.lastGainPct = 0.00108f;
            IEnumerable<Gizmo> gizmos = Array.Empty<Gizmo>();
            TorannMagic.FleshDevelopment.FleshGizmoPatches.Postfix(owner, ref gizmos);
            var ownerCommands = gizmos.OfType<Command>().ToList();
            var masterAutoToggle = ownerCommands.OfType<Command_Toggle>().SingleOrDefault(c => c.defaultLabel == "Auto-devour corpses (all)");
            var masterProtectToggle = ownerCommands.OfType<Command_Toggle>().SingleOrDefault(c => c.defaultLabel == "Protect valuable corpses");
            var stopAllAction = ownerCommands.OfType<Command_Action>().SingleOrDefault(c => c.defaultLabel == "Stop all owned Feasts");

            Check.NotNull(masterAutoToggle, "Necromancer receives Master Auto-devour corpses (all) toggle");
            Check.NotNull(masterProtectToggle, "Necromancer receives Master Protect valuable corpses toggle");
            Check.NotNull(stopAllAction, "Necromancer receives Stop all owned Feasts command");
            Check.Equal(true, stopAllAction!.Disabled, "Stop all owned Feasts is disabled with reason when no Feast or auto-devour is active");
            Check.Equal(true, masterAutoToggle!.defaultDesc.Contains("Controlled undead: 2", StringComparison.Ordinal),
                "Necromancer gizmo tooltip includes live controlled undead & mana capacity summary");

            undead1.jobs.curJob = new Verse.AI.Job(devourJobDef, ratCorpse) { playerForced = false };
            IEnumerable<Gizmo> activeGizmos = Array.Empty<Gizmo>();
            TorannMagic.FleshDevelopment.FleshGizmoPatches.Postfix(owner, ref activeGizmos);
            var activeStopAll = activeGizmos.OfType<Command_Action>().Single(c => c.defaultLabel == "Stop all owned Feasts");
            Check.Equal(false, activeStopAll.Disabled, "Stop all owned Feasts becomes enabled while an owned undead is autonomously devouring");
            undead1.jobs.curJob = null;
        }
        finally
        {
            syntheticUndeadProbeSet = null;
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(jobHarmony, [jobPatchId]);
            iconCache.Clear();
            foreach (var kv in prevIcons) iconCache[kv.Key] = kv.Value;
            Settings.Instance.undeadUpkeepMultiplier = oldUpkeepMult;
            Settings.Instance = oldSettings;
            StatDefOf.MarketValue = oldMarketValue;
            DesignationDefOf.Haul = oldHaulDef;
            DefDatabase<DesignationDef>.Clear();
            foreach (var d in oldDesigDefs) DefDatabase<DesignationDef>.Add(d);
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var c in oldCapacities) DefDatabase<PawnCapacityDef>.Add(c);
            DefDatabase<HediffDef>.Clear();
            foreach (var h in oldHediffs) DefDatabase<HediffDef>.Add(h);
            Current.Game = oldGame;
            LanguageDatabase.activeLanguage = oldLang;
        }
    }

    private static void ClassicArcaneTomesSunlightScrollAndWandererCantripSkills(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var savedAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading
            .ToDictionary(a => a, a => (a.abilityClass, a.shouldInitialize));
        var oldSettings = Settings.Instance;
        Settings.Instance ??= new Settings();
        bool prevBeta = Settings.Instance.newProgressionBeta;
        bool prevFeature = ClassProgressionFeature.Enabled;
        var oldGame = Current.Game;
        var oldUncertainty = TorannMagicDefOf.TM_Uncertainty;
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        var savedTraitDegrees = DefDatabase<TraitDef>.AllDefsListForReading
            .ToDictionary(t => t, t => t.degreeDatas?.ToList());
        var oldCustomClasses = TM_ClassUtility.CustomClasses?.ToList();
        using var healthPatch = new HealthCheckPatchScope();
        try
        {
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "ClassicTomeProbeCap" });
            foreach (var td in DefDatabase<TraitDef>.AllDefsListForReading)
            {
                td.degreeDatas ??= new List<TraitDegreeData>();
                if (!td.degreeDatas.Any(d => d.degree == 0))
                    td.degreeDatas.Add(new TraitDegreeData { degree = 0, label = td.defName });
            }
            foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {
                ability.abilityClass = typeof(AbilityUser.PawnAbility);
                ability.shouldInitialize = true;
            }
            TorannMagicDefOf.TM_Cantrips.shouldInitialize = false;
            TorannMagicDefOf.TM_WandererCraft.shouldInitialize = false;

            Settings.Instance.newProgressionBeta = false;
            ClassProgressionFeature.Enabled = false;

            if (TorannMagicDefOf.TM_Uncertainty == null)
            {
                var unc = new HediffDef { defName = "TM_Uncertainty", hediffClass = typeof(HediffWithComps), initialSeverity = 0.2f, maxSeverity = 1f };
                TorannMagicDefOf.TM_Uncertainty = unc;
                if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_Uncertainty") == null)
                    DefDatabase<HediffDef>.Add(unc);
            }

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "maps", new List<Map>());
            GrimoireProgressionTests.Set(game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Current.Game = game;

            var playerFaction = new Faction { def = new FactionDef { isPlayer = true } };
            var corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ClassicTomeCoreProbe", hitPoints = 40 } };
            var probeBody = new BodyDef { defName = "ClassicTomeBodyProbe", corePart = corePart };
            GrimoireProgressionTests.Set(probeBody, "cachedAllParts", new List<BodyPartRecord> { corePart });
            void AssignBody(Pawn p) => p.def.race.body = probeBody;

            // 1. Fresh MagicData(comp) starts with magicUserXP == 1 and MUST NOT be mistaken for saved progression
            var probeBundle = GrimoireProgressionTests.PawnWithComps(false, false);
            var freshData = new MagicData(probeBundle.magic);
            Check.Equal(1, freshData.MagicUserXP, "fresh MagicData(comp) starts with magicUserXP == 1");
            Check.Equal(false, TM_ClassState.HasSavedMagicProgression(freshData),
                "fresh MagicData(comp) with magicUserXP == 1 is recognized as uninitialized");

            // 2. Classic Progression: reading full Arcane Tomes unlocks all non-scroll-ultimate class abilities
            void AssertClassicFullTome((string bookName, TraitDef classTrait, Func<MagicData, List<MagicPower>> group, TMAbilityDef[] lockedUltimates) spec)
            {
                var b = GrimoireProgressionTests.PawnWithComps(false, false);
                AssignBody(b.pawn);
                GrimoireProgressionTests.Set(b.pawn, "factionInt", playerFaction);
                b.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Gifted));
                b.pawn.needs.AllNeeds.Add((Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana)));

                var bookDef = spec.bookName == "BookOfChaos"
                    ? (TorannMagicDefOf.BookOfChaos ??= MakeBookDef("BookOfChaos"))
                    : MakeBookDef(spec.bookName);
                var book = AddBookToInventory(b.pawn, bookDef, 1);
                new CompUseEffect_LearnMagic { parent = book }.DoEffect(b.pawn);

                Check.Equal(true, b.pawn.story.traits.HasTrait(spec.classTrait), $"{spec.bookName} grants trait {spec.classTrait.defName}");
                Check.Equal(true, b.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_Uncertainty, false),
                    $"{spec.bookName} applies TM_Uncertainty before initialization");

                b.magic.SetIsMagicUser();
                GrimoireProgressionTests.Set(b.magic, "magicData", new MagicData(b.magic));
                b.magic.PostInitialize();

                var powers = spec.group(b.magic.MagicData);
                foreach (var p in powers)
                {
                    bool shouldRemainLocked = spec.lockedUltimates.Any(u => p.TMabilityDefs.Contains(u));
                    Check.Equal(!shouldRemainLocked, p.learned,
                        $"{spec.bookName}: {p.abilityDef?.defName} learned expected {!shouldRemainLocked}");
                }
            }

            AssertClassicFullTome(("BookOfDruid", TorannMagicDefOf.Druid, d => d.MagicPowersD, [TorannMagicDefOf.TM_RegrowLimb]));
            AssertClassicFullTome(("BookOfArcanist", TorannMagicDefOf.Arcanist, d => d.MagicPowersA, [TorannMagicDefOf.TM_FoldReality]));
            AssertClassicFullTome(("BookOfHeartOfFrost", TorannMagicDefOf.HeartOfFrost, d => d.MagicPowersHoF, [TorannMagicDefOf.TM_Blizzard]));
            AssertClassicFullTome(("BookOfInnerFire", TorannMagicDefOf.InnerFire, d => d.MagicPowersIF, [TorannMagicDefOf.TM_Firestorm]));
            AssertClassicFullTome(("BookOfSummoner", TorannMagicDefOf.Summoner, d => d.MagicPowersS, [TorannMagicDefOf.TM_SummonPoppi]));
            AssertClassicFullTome(("BookOfChronomancer", TorannMagicDefOf.Chronomancer, d => d.MagicPowersC, [TorannMagicDefOf.TM_Recall]));
            AssertClassicFullTome(("BookOfMagitech", TorannMagicDefOf.Technomancer, d => d.MagicPowersT,
                [TorannMagicDefOf.TM_OrbitalStrike, TorannMagicDefOf.TM_TechnoBit, TorannMagicDefOf.TM_TechnoTurret, TorannMagicDefOf.TM_TechnoWeapon]));

            // Custom mage class full tome (Shaman)
            var shamanBookDef = MakeBookDef("BookOfShamanism_ClassicProbe");
            var shamanClass = new TM_CustomClass
            {
                classTrait = TorannMagicDefOf.TM_Shaman,
                traitDegree = 0,
                isMage = true,
                fullScript = shamanBookDef,
                tornScript = MakeBookDef("Torn_BookOfShamanism_ClassicProbe"),
                classMageAbilities = [TorannMagicDefOf.TM_Totems, TorannMagicDefOf.TM_SpiritWolves]
            };
            TM_ClassUtility.CustomClasses.Clear();
            TM_ClassUtility.CustomClasses.Add(shamanClass);

            var shamanBundle = GrimoireProgressionTests.PawnWithComps(false, false);
            AssignBody(shamanBundle.pawn);
            GrimoireProgressionTests.Set(shamanBundle.pawn, "factionInt", playerFaction);
            shamanBundle.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Gifted));
            shamanBundle.pawn.needs.AllNeeds.Add((Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana)));
            var shamanBook = AddBookToInventory(shamanBundle.pawn, shamanBookDef, 1);
            new CompUseEffect_LearnMagic { parent = shamanBook }.DoEffect(shamanBundle.pawn);
            shamanBundle.magic.SetIsMagicUser();
            GrimoireProgressionTests.Set(shamanBundle.magic, "magicData", new MagicData(shamanBundle.magic));
            shamanBundle.magic.PostInitialize();
            Check.Equal(true, shamanBundle.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Totems).learned,
                "BookOfShamanism unlocks Shaman Totems in Classic progression");

            // 3. Existing-save self-repair: affected save with TM_Uncertainty + 0 class abilities (even with a standalone scroll learned)
            var brokenSave = GrimoireProgressionTests.PawnWithComps(true, false);
            AssignBody(brokenSave.pawn);
            GrimoireProgressionTests.Set(brokenSave.pawn, "factionInt", playerFaction);
            brokenSave.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Druid));
            HealthUtility.AdjustSeverity(brokenSave.pawn, TorannMagicDefOf.TM_Uncertainty, 0.15f);
            foreach (var p in brokenSave.magic.MagicData.AllMagicPowers) p.learned = false;
            brokenSave.magic.spell_Sunlight = true;
            brokenSave.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_PowerNode).learned = true;
            TM_ClassState.AddRuntimeAbility(brokenSave.magic, TorannMagicDefOf.TM_PowerNode);

            TM_ClassState.RestoreCurrentMagicRuntime(brokenSave.magic);
            Check.Equal(5, brokenSave.magic.MagicData.MagicPowersD.Count(p => p.learned),
                "affected full-tome Druid save with TM_Uncertainty unlocks all 5 base Druid spells on load");
            Check.Equal(false, brokenSave.magic.MagicData.MagicPowersD.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_RegrowLimb)).learned,
                "scroll-only Regrow Limb remains locked during full-tome save repair");
            Check.Equal(true, brokenSave.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Sunlight).learned,
                "affected save repairs TM_Sunlight Grimoire entry from spell_Sunlight");
            Check.Equal(false, brokenSave.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_PowerNode).learned,
                "affected save clears spurious TM_PowerNode learned flag when spell_PowerNode is false");
            Check.Equal(false, brokenSave.magic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_PowerNode),
                "affected save removes spurious TM_PowerNode from runtime ability bar");

            // 4. SpellOf_Sunlight & SpellOf_Extinguish scroll reading
            var scrollReader = GrimoireProgressionTests.PawnWithComps(true, false);
            GrimoireProgressionTests.Set(scrollReader.pawn, "factionInt", playerFaction);
            scrollReader.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
            scrollReader.pawn.needs.AllNeeds.Add((Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana)));

            var sunlightScroll = AddBookToInventory(scrollReader.pawn, MakeBookDef("SpellOf_Sunlight"), 1);
            new CompUseEffect_LearnSpell { parent = sunlightScroll }.DoEffect(scrollReader.pawn);
            Check.Equal(true, scrollReader.magic.spell_Sunlight, "SpellOf_Sunlight sets spell_Sunlight");
            Check.Equal(true, scrollReader.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Sunlight).learned,
                "SpellOf_Sunlight marks TM_Sunlight.learned = true for Grimoire");
            Check.Equal(false, scrollReader.magic.spell_PowerNode, "SpellOf_Sunlight does not set spell_PowerNode");
            Check.Equal(false, scrollReader.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_PowerNode).learned,
                "SpellOf_Sunlight does not mark TM_PowerNode.learned = true");
            Check.Equal(false, scrollReader.magic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_PowerNode),
                "SpellOf_Sunlight does not grant Arcane Power Node ability");
            Check.Equal(true, scrollReader.magic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sunlight),
                "SpellOf_Sunlight grants Sunlight ability");

            var extinguishScroll = AddBookToInventory(scrollReader.pawn, MakeBookDef("SpellOf_Extinguish"), 1);
            new CompUseEffect_LearnSpell { parent = extinguishScroll }.DoEffect(scrollReader.pawn);
            Check.Equal(true, scrollReader.magic.spell_Extinguish, "SpellOf_Extinguish sets spell_Extinguish");
            Check.Equal(true, scrollReader.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Extinguish).learned,
                "SpellOf_Extinguish marks TM_Extinguish.learned = true for Grimoire");

            // 5. Classic Wanderer Cantrips vs direct skill trees on Teleport / Heal / Summon Minion / Blink
            var wanderer = GrimoireProgressionTests.PawnWithComps(true, false);
            GrimoireProgressionTests.Set(wanderer.pawn, "factionInt", playerFaction);
            wanderer.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Wanderer));
            wanderer.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Cantrips).learned = true;
            wanderer.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_WandererCraft).learned = true;
            var tpPower = wanderer.magic.MagicData.MagicPowersA.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Teleport));
            var healPower = wanderer.magic.MagicData.MagicPowersP.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Heal));
            var minionPower = wanderer.magic.MagicData.MagicPowersS.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_SummonMinion));
            var blinkPower = wanderer.magic.MagicData.MagicPowersA.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Blink));
            var sunPower = wanderer.magic.MagicData.MagicPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sunlight));
            tpPower.learned = healPower.learned = minionPower.learned = blinkPower.learned = sunPower.learned = true;

            wanderer.magic.MagicData.MagicPowerSkill_Cantrips.Single(s => s.label == "TM_Cantrips_pwr").level = 10;
            wanderer.magic.MagicData.MagicPowerSkill_Cantrips.Single(s => s.label == "TM_Cantrips_ver").level = 15;

            var grimoire = (Window_TMGrimoire)RuntimeHelpers.GetUninitializedObject(typeof(Window_TMGrimoire));
            GrimoireProgressionTests.Set(grimoire, "pawn", wanderer.pawn);
            GrimoireProgressionTests.Set(grimoire, "magic", wanderer.magic);
            GrimoireProgressionTests.Set(grimoire, "chaosSnapshot", new HashSet<MagicPower>());

            var hasAccessMethod = typeof(Window_TMGrimoire).GetMethod("HasClassicClassUpgradeAccess", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var getSkillsMethod = typeof(Window_TMGrimoire).GetMethod("GetMagicSkills", BindingFlags.Instance | BindingFlags.NonPublic, null,
                [typeof(MagicPower), typeof(TMAbilityDef), typeof(bool)], null)!;
            var displayLevelMethod = typeof(Window_TMGrimoire).GetMethod("MagicSkillDisplayLevel", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Check.Equal(true, (bool)hasAccessMethod.Invoke(grimoire, [wanderer.magic.MagicData.ReturnMatchingMagicPower(TorannMagicDefOf.TM_Cantrips)])!,
                "Classic Wanderer retains upgrade access on Cantrips");
            Check.Equal(true, (bool)hasAccessMethod.Invoke(grimoire, [sunPower])!,
                "Classic Wanderer retains access on standalone spells");
            Check.Equal(false, (bool)hasAccessMethod.Invoke(grimoire, [tpPower])!,
                "Classic Wanderer cannot directly level Arcanist Teleport skill tree");
            Check.Equal(false, (bool)hasAccessMethod.Invoke(grimoire, [healPower])!,
                "Classic Wanderer cannot directly level Paladin Heal skill tree");
            Check.Equal(false, (bool)hasAccessMethod.Invoke(grimoire, [minionPower])!,
                "Classic Wanderer cannot directly level Summoner Minion skill tree");
            Check.Equal(false, (bool)hasAccessMethod.Invoke(grimoire, [blinkPower])!,
                "Classic Wanderer cannot directly rank/level Arcanist Blink tree");

            var tpSkills = (List<MagicPowerSkill>)getSkillsMethod.Invoke(grimoire, [tpPower, TorannMagicDefOf.TM_Teleport, false])!;
            Check.Equal(2, tpSkills.Count, "Classic Wanderer Teleport card displays read-only pwr and ver Cantrip tiers without eff");
            var tpPwrSkill = tpSkills.Single(s => s.label == "TM_Teleport_pwr");
            var tpVerSkill = tpSkills.Single(s => s.label == "TM_Teleport_ver");
            Check.Equal(2, (int)displayLevelMethod.Invoke(grimoire, [TorannMagicDefOf.TM_Teleport, tpPwrSkill, false])!,
                "Cantrips Power 10 displays effective tier 2 on Teleport");
            Check.Equal(3, (int)displayLevelMethod.Invoke(grimoire, [TorannMagicDefOf.TM_Teleport, tpVerSkill, false])!,
                "Cantrips Versatility 15 displays effective tier 3 on Teleport");

            // Effective calculation uses Math.Max (never double-stacks even if both were nonzero)
            tpPwrSkill.level = 1;
            Check.Equal(2, TM_Calc.GetSkillPowerLevel(wanderer.pawn, TorannMagicDefOf.TM_Teleport, false),
                "GetSkillPowerLevel uses Math.Max(direct=1, cantrips=2) = 2 without double-stacking");
        }
        finally
        {
            foreach (var kv in savedAbilities)
            {
                kv.Key.abilityClass = kv.Value.abilityClass;
                kv.Key.shouldInitialize = kv.Value.shouldInitialize;
            }
            if (oldCustomClasses != null)
            {
                TM_ClassUtility.CustomClasses.Clear();
                TM_ClassUtility.CustomClasses.AddRange(oldCustomClasses);
            }
            TorannMagicDefOf.TM_Uncertainty = oldUncertainty;
            DefDatabase<HediffDef>.Clear();
            foreach (var h in oldHediffs) DefDatabase<HediffDef>.Add(h);
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var c in oldCapacities) DefDatabase<PawnCapacityDef>.Add(c);
            foreach (var kv in savedTraitDegrees)
                kv.Key.degreeDatas = kv.Value;
            Settings.Instance.newProgressionBeta = prevBeta;
            ClassProgressionFeature.Enabled = prevFeature;
            Settings.Instance = oldSettings;
            Current.Game = oldGame;
        }
    }

    private static void PerFactionClassWeightsPresetsScribeAndWeightedRolls(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var oldSettings = Settings.Instance;
        var oldCustomClasses = TM_ClassUtility.CustomClasses?.ToList();
        try
        {
            var settings = new Settings();
            Settings.Instance = settings;

            TM_ClassUtility.CustomClasses.Clear();
            TM_ClassUtility.CustomClasses.Add(new TM_CustomClass
            {
                classTrait = TorannMagicDefOf.TM_Shaman,
                traitDegree = 0,
                isMage = true
            });
            TM_ClassUtility.CustomClasses.Add(new TM_CustomClass
            {
                classTrait = TorannMagicDefOf.TM_Apothecary,
                traitDegree = 0,
                isFighter = true
            });
            TM_ClassUtility.CustomClasses.Add(new TM_CustomClass
            {
                classTrait = TorannMagicDefOf.TM_Possessor,
                traitDegree = 0,
                isMage = true
            });

            // 1. Catalog includes stock + spawnable custom classes and excludes TM_Possessor
            var mageEntries = FactionClassWeightSettings.GetClassEntries(isMage: true);
            var fighterEntries = FactionClassWeightSettings.GetClassEntries(isMage: false);
            Check.Equal(true, mageEntries.Any(e => e.Key == "TM_Shaman"), "Mage catalog includes Shaman custom class");
            Check.Equal(true, mageEntries.Any(e => e.Key == "Technomancer"), "Mage catalog includes Technomancer");
            Check.Equal(true, mageEntries.Any(e => e.Key == "BloodMage"), "Mage catalog includes BloodMage");
            Check.Equal(true, mageEntries.Any(e => e.Key == "Enchanter"), "Mage catalog includes Enchanter");
            Check.Equal(false, mageEntries.Any(e => e.Key == "TM_Possessor"), "Mage catalog excludes Spirit-only TM_Possessor");
            Check.Equal(true, fighterEntries.Any(e => e.Key == "TM_Apothecary"), "Fighter catalog includes Apothecary custom class");
            Check.Equal(true, fighterEntries.Any(e => e.Key == "TM_SuperSoldier"), "Fighter catalog includes SuperSoldier");

            // 2. Default weight 1.0x auto-cleans dictionary; non-default persists across Scribe save/load
            Check.Equal(1f, FactionClassWeightSettings.GetWeight("TribeSavage", "TM_Shaman"), "default weight is 1.0");
            FactionClassWeightSettings.SetWeight("TribeSavage", "TM_Shaman", 3.5f);
            FactionClassWeightSettings.SetWeight("TribeSavage", "Technomancer", 0f);
            FactionClassWeightSettings.SetWeight("OutlanderCivil", "Technomancer", 4.2f);
            FactionClassWeightSettings.SetWeight("TribeSavage", "Druid", 1.0f); // default -> not stored
            Check.Equal(2, FactionClassWeightSettings.CountOverridesForFaction("TribeSavage"),
                "only non-default overrides counted for TribeSavage");
            Check.Equal(1, FactionClassWeightSettings.CountOverridesForFaction("OutlanderCivil"),
                "OutlanderCivil override counted independently");

            string savePath = Path.Combine(f.WorkingDirectory, "faction-class-weights-scribe.xml");
            try
            {
                Scribe.saver.InitSaving(savePath, "settingsTest");
                Scribe_Deep.Look(ref settings, "settings");
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            Settings? loaded = null;
            try
            {
                Scribe.loader.InitLoading(savePath);
                Scribe_Deep.Look(ref loaded, "settings");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.NotNull(loaded, "Settings loaded via Scribe");
            Settings.Instance = loaded!;
            Check.Equal(3.5f, FactionClassWeightSettings.GetWeight("TribeSavage", "TM_Shaman"), "Shaman weight 3.5 persists across Scribe");
            Check.Equal(0f, FactionClassWeightSettings.GetWeight("TribeSavage", "Technomancer"), "Technomancer weight 0.0 persists across Scribe");
            Check.Equal(4.2f, FactionClassWeightSettings.GetWeight("OutlanderCivil", "Technomancer"), "OutlanderCivil Technomancer weight 4.2 persists");
            Check.Equal(1f, FactionClassWeightSettings.GetWeight("TribeSavage", "Druid"), "unspecified Druid weight remains 1.0");

            // 3. Tech-level presets & Export/Import copy-paste
            FactionClassWeightSettings.ApplyTechPreset("TribeSavage", TechLevel.Neolithic);
            Check.Equal(3.0f, FactionClassWeightSettings.GetWeight("TribeSavage", "TM_Shaman"), "Neolithic preset boosts Shaman to 3.0x");
            Check.Equal(2.5f, FactionClassWeightSettings.GetWeight("TribeSavage", "Druid"), "Neolithic preset boosts Druid to 2.5x");
            Check.Equal(0f, FactionClassWeightSettings.GetWeight("TribeSavage", "Technomancer"), "Neolithic preset disables Technomancer (0x)");
            Check.Equal(0f, FactionClassWeightSettings.GetWeight("TribeSavage", "TM_SuperSoldier"), "Neolithic preset disables SuperSoldier (0x)");
            Check.Equal(0f, FactionClassWeightSettings.GetWeight("TribeSavage", "TM_Sniper"), "Neolithic preset disables Sniper (0x)");

            var copied = FactionClassWeightSettings.ExportFactionWeights("TribeSavage");
            FactionClassWeightSettings.ImportFactionWeights("TribeRough", copied);
            Check.Equal(3.0f, FactionClassWeightSettings.GetWeight("TribeRough", "TM_Shaman"), "Copy/Paste transfers Shaman 3.0x to TribeRough");
            Check.Equal(0f, FactionClassWeightSettings.GetWeight("TribeRough", "Technomancer"), "Copy/Paste transfers Technomancer 0x to TribeRough");

            FactionClassWeightSettings.ResetFaction("TribeRough");
            Check.Equal(0, FactionClassWeightSettings.CountOverridesForFaction("TribeRough"), "ResetFaction clears TribeRough overrides");
            Check.Equal(true, FactionClassWeightSettings.CountOverridesForFaction("TribeSavage") > 0, "ResetFaction preserves TribeSavage overrides");

            // 4. BloodMage & Enchanter remain eligible when Technomancer is globally disabled
            Settings.Instance.Technomancer = false;
            Settings.Instance.BloodMage = true;
            Settings.Instance.Enchanter = true;
            var pawnBundle = GrimoireProgressionTests.PawnWithComps(false, false);
            var outlanderCandidates = FactionClassWeightSettings.GetEligibleWeightedCandidates(pawnBundle.pawn, "OutlanderRough", isMage: true);
            Check.Equal(false, outlanderCandidates.Any(c => c.Entry.Key == "Technomancer"), "globally disabled Technomancer excluded");
            Check.Equal(true, outlanderCandidates.Any(c => c.Entry.Key == "BloodMage"), "BloodMage stays eligible when Technomancer is disabled");
            Check.Equal(true, outlanderCandidates.Any(c => c.Entry.Key == "Enchanter"), "Enchanter stays eligible when Technomancer is disabled");
            Settings.Instance.Technomancer = true;

            // 5. Weighted roll distribution: Shaman 4.0x vs Druid 1.0x vs Technomancer 0.0x (and all other mages 0.0x)
            FactionClassWeightSettings.SetAllForFaction("TribeSavage", 0f);
            Check.Equal(false, FactionClassWeightSettings.TryPickWeightedClass(pawnBundle.pawn, "TribeSavage", isMage: true, out _),
                "all-zero mage weights produce no mage roll");

            FactionClassWeightSettings.SetWeight("TribeSavage", "TM_Shaman", 4.0f);
            FactionClassWeightSettings.SetWeight("TribeSavage", "Druid", 1.0f);
            FactionClassWeightSettings.SetWeight("TribeSavage", "Technomancer", 0.0f);

            int shamanCount = 0;
            int druidCount = 0;
            int otherCount = 0;
            Rand.PushState(424242);
            try
            {
                for (int i = 0; i < 500; i++)
                {
                    Check.Equal(true, FactionClassWeightSettings.TryPickWeightedClass(pawnBundle.pawn, "TribeSavage", isMage: true, out var picked),
                        "TryPickWeightedClass succeeds with positive weights");
                    if (picked.Key == "TM_Shaman") shamanCount++;
                    else if (picked.Key == "Druid") druidCount++;
                    else otherCount++;
                }
            }
            finally { Rand.PopState(); }

            Check.Equal(0, otherCount, "0x classes (including Technomancer) never spawn in TribeSavage");
            Check.Equal(true, shamanCount > 340 && druidCount > 50 && shamanCount > druidCount * 2,
                $"4.0x Shaman ({shamanCount}) spawns ~4x more often than 1.0x Druid ({druidCount})");

            // 6. All 15 new localization keys exist across all 7 languages with matching placeholders
            string[] requiredKeys =
            {
                "TM_FactionOptionsWeightsSubtitle",
                "TM_FactionOptionsShowHidden",
                "TM_FactionClassWeightsBtn",
                "TM_FactionClassWeightsBtnCount",
                "TM_FactionClassWeightsAutoTechAll",
                "TM_FactionClassWeightsResetAll",
                "TM_FactionClassWeightsTitle",
                "TM_FactionClassWeightsInfo",
                "TM_FactionClassWeightsAll100",
                "TM_FactionClassWeightsAll0",
                "TM_FactionClassWeightsTechPreset",
                "TM_FactionClassWeightsCopy",
                "TM_FactionClassWeightsPaste",
                "TM_FactionClassWeightsOff",
                "TM_FactionClassWeightsGlobalOff"
            };
            string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Spanish", "Portuguese", "PortugueseBrazilian" };
            var enDoc = XDocument.Load(Path.Combine(f.Repository, "Languages/English/Keyed/TM_ModFactions.xml")).Root!;
            foreach (string lang in langs)
            {
                string xmlPath = Path.Combine(f.Repository, $"Languages/{lang}/Keyed/TM_ModFactions.xml");
                Check.Equal(true, File.Exists(xmlPath), $"{lang} TM_ModFactions.xml exists");
                var root = XDocument.Load(xmlPath).Root!;
                foreach (string key in requiredKeys)
                {
                    var el = root.Element(key);
                    Check.NotNull(el, $"{lang} defines {key}");
                    Check.Equal(true, !string.IsNullOrWhiteSpace(el!.Value), $"{lang} {key} is non-empty");
                    bool enHasSlot = enDoc.Element(key)!.Value.Contains("{0}", StringComparison.Ordinal);
                    Check.Equal(enHasSlot, el.Value.Contains("{0}", StringComparison.Ordinal), $"{lang} {key} placeholder parity");
                }
            }
        }
        finally
        {
            if (oldCustomClasses != null)
            {
                TM_ClassUtility.CustomClasses.Clear();
                TM_ClassUtility.CustomClasses.AddRange(oldCustomClasses);
            }
            Settings.Instance = oldSettings;
        }
    }

    private static void WeatherMageUpgradesFrontNeutralToggleRainmakerGuardAndAscension(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(WeatherDefOf));
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(GameConditionDefOf));

        var prevGame = Current.Game;
        var savedWeatherDefs = DefDatabase<WeatherDef>.AllDefsListForReading.ToArray();
        var savedCondDefs = DefDatabase<GameConditionDef>.AllDefsListForReading.ToArray();
        var savedAbDefs = DefDatabase<TMAbilityDef>.AllDefsListForReading.ToArray();
        var savedBaseAbDefs = DefDatabase<AbilityUser.AbilityDef>.AllDefsListForReading.ToArray();
        var savedTraitDefs = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var savedDisciplineDefs = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();

        try
        {

            // 1. XML & 7-language localization contract check
            string wmXmlPath = Path.Combine(f.Repository, "v1.7/Defs/CustomDefs/TM_WeatherMage.xml");
            Check.Equal(true, File.Exists(wmXmlPath), "TM_WeatherMage.xml exists");
            var wmDoc = XDocument.Load(wmXmlPath).Root!;

            var traitEl = wmDoc.Elements("TraitDef").Single(e => e.Element("defName")?.Value == "TM_WeatherMage");
            var offsetsEl = traitEl.Descendants("statOffsets").Single();
            Check.Equal("-8", offsetsEl.Element("ComfyTemperatureMin")?.Value, "Weather Mage ComfyTemperatureMin -8");
            Check.Equal("8", offsetsEl.Element("ComfyTemperatureMax")?.Value, "Weather Mage ComfyTemperatureMax +8");
            Check.Equal("0.15", offsetsEl.Element("PlantWorkSpeed")?.Value, "Weather Mage PlantWorkSpeed +0.15");
            Check.Equal("-0.25", offsetsEl.Element("MiningSpeed")?.Value, "Weather Mage MiningSpeed -0.25");
            var enchEl = traitEl.Descendants("li").Single(e => (string?)e.Attribute("Class") == "TorannMagic.TMDefs.DefModExtension_TraitEnchantments");
            Check.Equal("0.15", enchEl.Element("maxMP")?.Value, "Weather Mage maxMP +0.15");
            Check.Equal("-0.15", enchEl.Element("mpRegenRate")?.Value, "Weather Mage mpRegenRate -0.15");

            string[] all7Spells =
            {
                "TM_WeatherClearSkies",
                "TM_WeatherFertileRain",
                "TM_WeatherWarmFront",
                "TM_WeatherCoolFront",
                "TM_WeatherDisperseFallout",
                "TM_WeatherAurora",
                "TM_WeatherSovereignSky"
            };
            foreach (string sp in all7Spells)
            {
                var abEl = wmDoc.Elements("TorannMagic.TMAbilityDef").SingleOrDefault(e => e.Element("defName")?.Value == sp);
                Check.NotNull(abEl, $"{sp} defined in TM_WeatherMage.xml");
                Check.Equal("0.10", abEl!.Element("efficiencyReductionPercent")?.Value, $"{sp} has 10% efficiency scaling");
            }

            string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Spanish", "Portuguese", "PortugueseBrazilian" };
            foreach (string lang in langs)
            {
                string kPath = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_WeatherMage.xml");
                Check.Equal(true, File.Exists(kPath), $"{lang} TM_WeatherMage.xml exists");
                var kRoot = XDocument.Load(kPath).Root!;
                foreach (string sp in all7Spells)
                {
                    foreach (string sfx in new[] { "_pwr", "_pwr_desc", "_eff", "_eff_desc", "_ver", "_ver_desc" })
                        Check.Equal(true, !string.IsNullOrWhiteSpace(kRoot.Element(sp + sfx)?.Value), $"{lang} defines {sp}{sfx}");
                }
                foreach (string k in new[]
                {
                    "TM_ProgressionWeatherAttunementHint",
                    "TM_ProgressionWeatherAscensionRequirements",
                    "TM_ProgressionWeatherAscensionAction",
                    "TM_WeatherDismissFrontLabel",
                    "TM_WeatherFrontDismissed"
                })
                {
                    Check.Equal(true, !string.IsNullOrWhiteSpace(kRoot.Element(k)?.Value), $"{lang} defines {k}");
                }
            }

            // 2. Register synthetic defs for runtime checks
            DefDatabase<WeatherDef>.Clear();
            var clearW = new WeatherDef { defName = "Clear", label = "clear" };
            var rainW = new WeatherDef { defName = "Rain", label = "rain", rainRate = 1f, temperatureRange = new FloatRange(0f, 100f) };
            var toxRainW = new WeatherDef { defName = "Weather_Toxic", label = "toxic rain", rainRate = 1f, isBad = true };
            var bloodRainW = new WeatherDef { defName = "BloodRain", label = "blood rain", rainRate = 1f, isBad = true };
            WeatherDefOf.Clear = clearW;
            DefDatabase<WeatherDef>.Add(clearW);
            DefDatabase<WeatherDef>.Add(rainW);
            DefDatabase<WeatherDef>.Add(toxRainW);
            DefDatabase<WeatherDef>.Add(bloodRainW);

            // Reset WeatherMageEffects cached static refs via reflection so fresh DefDatabase entries bind
            var effectsType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.WeatherMageEffects", true)!;
            effectsType.GetField("cachedRainDef", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null);
            effectsType.GetField("cachedFertilityConditionDef", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null);

            DefDatabase<GameConditionDef>.Clear();
            var fertDef = new GameConditionDef { defName = "TM_WeatherFertilityCondition", label = "fertile rain", conditionClass = typeof(GameCondition_WeatherFertility) };
            var warmDef = new GameConditionDef { defName = "TM_WeatherWarmCondition", label = "warm front", conditionClass = typeof(GameCondition_WeatherFront) };
            var coolDef = new GameConditionDef { defName = "TM_WeatherCoolCondition", label = "cool front", conditionClass = typeof(GameCondition_WeatherFront) };
            var arcAuroraDef = new GameConditionDef { defName = "TM_WeatherArcaneAuroraCondition", label = "arcane aurora", conditionClass = typeof(GameCondition_WeatherArcaneAurora) };
            var auroraDef = new GameConditionDef { defName = "Aurora", label = "aurora", conditionClass = typeof(GameCondition), natural = true };
            var sanctDef = new GameConditionDef { defName = "TM_WeatherSanctuaryCondition", label = "sanctuary sky", conditionClass = typeof(GameCondition_WeatherSanctuary) };
            var falloutDef = new GameConditionDef { defName = "ToxicFallout", label = "toxic fallout", conditionClass = typeof(GameCondition), natural = true };
            var coldSnapDef = new GameConditionDef { defName = "ColdSnap", label = "cold snap", conditionClass = typeof(GameCondition), natural = true };
            var heatWaveDef = new GameConditionDef { defName = "HeatWave", label = "heat wave", conditionClass = typeof(GameCondition), natural = true };
            var volcWinterDef = new GameConditionDef { defName = "VolcanicWinter", label = "volcanic winter", conditionClass = typeof(GameCondition), natural = true, canBePermanent = true };
            GameConditionDefOf.ToxicFallout = falloutDef;
            foreach (var gd in new[] { fertDef, warmDef, coolDef, arcAuroraDef, auroraDef, sanctDef, falloutDef, coldSnapDef, heatWaveDef, volcWinterDef })
                DefDatabase<GameConditionDef>.Add(gd);

            var abDefs = new List<TMAbilityDef>();
            foreach (string sp in all7Spells)
            {
                var ad = DefDatabase<TMAbilityDef>.GetNamedSilentFail(sp) ?? f.AddAbility(sp);
                ad.manaCost = 0.4f;
                ad.efficiencyReductionPercent = 0.1f;
                if (DefDatabase<AbilityUser.AbilityDef>.GetNamedSilentFail(sp) == null)
                    DefDatabase<AbilityUser.AbilityDef>.Add(ad);
                abDefs.Add(ad);
            }

            DefDatabase<TraitDef>.Clear();
            var wmTrait = new TraitDef
            {
                defName = "TM_WeatherMage",
                degreeDatas = new List<TraitDegreeData>
                {
                    new TraitDegreeData
                    {
                        degree = 0,
                        label = "weather mage",
                        statOffsets = new List<StatModifier>()
                    }
                },
                modExtensions = new List<DefModExtension>
                {
                    new DefModExtension_TraitEnchantments { maxMP = 0.15f, mpRegenRate = -0.15f }
                }
            };
            DefDatabase<TraitDef>.Add(wmTrait);

            DefDatabase<ClassDisciplineDef>.Clear();
            var wmProfile = new ClassDisciplineDef
            {
                defName = "TM_PathWeatherMage",
                profileId = "rwom.weather",
                domain = DisciplineDomain.Magic,
                legacyTrait = wmTrait,
                magicPowerList = "magicPowerWeather",
                spells = new List<DisciplineSpell>
                {
                    new DisciplineSpell { ability = abDefs[0], stage = InitiationStage.Foundation },
                    new DisciplineSpell { ability = abDefs[1], stage = InitiationStage.Foundation },
                    new DisciplineSpell { ability = abDefs[2], stage = InitiationStage.Adept },
                    new DisciplineSpell { ability = abDefs[3], stage = InitiationStage.Adept },
                    new DisciplineSpell { ability = abDefs[4], stage = InitiationStage.Master },
                    new DisciplineSpell { ability = abDefs[5], stage = InitiationStage.Master },
                    new DisciplineSpell { ability = abDefs[6], stage = InitiationStage.Ascended },
                }
            };
            DefDatabase<ClassDisciplineDef>.Add(wmProfile);

            // 3. Rainmaker DLC / Forced Weather Protection
            var rulesType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.WeatherMageRules", true)!;
            var rmAllowed = rulesType.GetMethod("IsRainmakerAllowedWeather", BindingFlags.NonPublic | BindingFlags.Static)!;
            Check.Equal(true, (bool)rmAllowed.Invoke(null, [clearW, false])!, "Rainmaker allows Clear");
            Check.Equal(true, (bool)rmAllowed.Invoke(null, [rainW, false])!, "Rainmaker allows ordinary Rain");
            Check.Equal(false, (bool)rmAllowed.Invoke(null, [toxRainW, false])!, "Rainmaker blocks Biotech Weather_Toxic");
            Check.Equal(false, (bool)rmAllowed.Invoke(null, [bloodRainW, false])!, "Rainmaker blocks Anomaly BloodRain");
            Check.Equal(false, (bool)rmAllowed.Invoke(null, [rainW, true])!, "Rainmaker blocks externally forced weather");

            // Clear Skies rank 2+ disperses non-forced Weather_Toxic while respecting forced=true
            var canDisperseRank = rulesType.GetMethod("CanDisperseAtRank", BindingFlags.NonPublic | BindingFlags.Static)!;
            Check.Equal(false, (bool)canDisperseRank.Invoke(null, [toxRainW, false, 1])!, "Clear Skies rank 1 does not disperse Toxic Rain");
            Check.Equal(true, (bool)canDisperseRank.Invoke(null, [toxRainW, false, 2])!, "Clear Skies rank 2 disperses non-forced Toxic Rain");
            Check.Equal(false, (bool)canDisperseRank.Invoke(null, [toxRainW, true, 3])!, "Clear Skies rank 3 still respects externally forced weather");

            // 4. MagicData 21 skill branches + Scribe round-trip + Legacy backfill
            var (pawn, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            var progression = new CompClassProgression { parent = pawn };
            pawn.AllComps.Add(progression);
            Check.Equal(true, progression.BeginNewProgression(Vocation.Mage), "enroll mage");
            Check.Equal(true, progression.State.TryAddFoundation("rwom.weather", DisciplineDomain.Magic), "add weather foundation");
            var path = progression.State.Find("rwom.weather")!;
            path.RecordCompletedTrial("rwom.weather.foundation");
            Check.Equal(true, progression.State.TryAdvanceAfterTrial("rwom.weather", InitiationStage.Foundation, "rwom.weather.foundation"), "advance adept");
            path.RecordCompletedTrial("rwom.weather.mastery");
            Check.Equal(true, progression.State.TryAdvanceAfterTrial("rwom.weather", InitiationStage.Adept, "rwom.weather.mastery"), "advance master");

            foreach (var mp in magic.MagicData.MagicPowersWeather)
                mp.learned = true;

            foreach (var ad in abDefs)
            {
                Check.NotNull(magic.MagicData.GetSkill_Power(ad), $"{ad.defName} _pwr exists");
                Check.NotNull(magic.MagicData.GetSkill_Efficiency(ad), $"{ad.defName} _eff exists");
                Check.NotNull(magic.MagicData.GetSkill_Versatility(ad), $"{ad.defName} _ver exists");
            }

            magic.MagicData.GetSkill_Power(abDefs[1]).level = 3;      // Fertile Rain pwr 3 -> 1.5x growth
            magic.MagicData.GetSkill_Efficiency(abDefs[1]).level = 2; // Fertile Rain eff 2 -> 35000 ticks
            magic.MagicData.GetSkill_Power(abDefs[2]).level = 3;      // Warm Front pwr 3 -> +20 C (+26 C vs ColdSnap)
            magic.MagicData.GetSkill_Power(abDefs[3]).level = 2;      // Cool Front pwr 2 -> -16 C (-20 C vs HeatWave)
            magic.MagicData.GetSkill_Power(abDefs[4]).level = 3;      // Disperse Fallout pwr 3
            magic.MagicData.GetSkill_Versatility(abDefs[4]).level = 2;// Disperse Fallout ver 2 (ColdSnap/HeatWave/VolcanicWinter)
            magic.MagicData.GetSkill_Power(abDefs[5]).level = 3;      // Aurora pwr 3 (+45% mpRegen, +30% xpGain)
            magic.MagicData.GetSkill_Versatility(abDefs[5]).level = 3;// Aurora ver 3 (daytime castable)

            string mdSave = Path.Combine(f.WorkingDirectory, "weather-magicdata.xml");
            MagicData toSave = magic.MagicData;
            GrimoireProgressionTests.Set(toSave, "magicPawn", null!);
            try { Scribe.saver.InitSaving(mdSave, "weather"); Scribe_Deep.Look(ref toSave, "md"); Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); GrimoireProgressionTests.Set(toSave, "magicPawn", pawn); }
            MagicData reloaded = null!;
            try { Scribe.loader.InitLoading(mdSave); Scribe_Deep.Look(ref reloaded, "md"); Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            Check.Equal(3, reloaded.GetSkill_Power(abDefs[2]).level, "Warm Front pwr 3 persists across Scribe");
            Check.Equal(2, reloaded.GetSkill_Versatility(abDefs[4]).level, "Disperse Fallout ver 2 persists across Scribe");

            // Legacy 6-spell Weather Mage save backfills 7th Ascended ultimate TM_WeatherSovereignSky without losing learned flags
            var mpWeatherField = typeof(MagicData).GetField("magicPowerWeather", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!;
            ((List<MagicPower>)mpWeatherField.GetValue(reloaded)!).RemoveAll(p => p.TMabilityDefs.Contains(abDefs[6]));
            Check.Equal(6, ((List<MagicPower>)mpWeatherField.GetValue(reloaded)!).Count, "simulate legacy 6-spell magicPowerWeather save");
            Check.Equal(7, reloaded.MagicPowersWeather.Count, "MagicPowersWeather backfills 7th Ascended ultimate on existing saves");
            Check.Equal(true, reloaded.MagicPowersWeather.Take(6).All(p => p.learned), "existing 6 Weather spells retain learned=true");

            // Ascension candidacy checks
            Check.Equal("rwom.weather", ClassAscension.CandidateClassId(pawn), "Master Weather Mage is Ascension candidate");
            var offeringMethod = typeof(ClassAscension).GetMethod("OfferingDefName", BindingFlags.NonPublic | BindingFlags.Static)!;
            var ultimateMethod = typeof(ClassAscension).GetMethod("Ultimate", BindingFlags.NonPublic | BindingFlags.Static)!;
            Check.Equal("GemstoneOfInsight_Magic", (string?)offeringMethod.Invoke(null, ["rwom.weather"]), "Weather Mage ascends with GemstoneOfInsight_Magic");
            Check.Same(abDefs[6], ultimateMethod.Invoke(null, ["rwom.weather"]), "Weather Mage Ascended ultimate is TM_WeatherSovereignSky");
            path.RecordCompletedTrial("rwom.weather.ascension");
            Check.Equal(true, progression.State.TryAdvanceAfterTrial("rwom.weather", InitiationStage.Master, "rwom.weather.ascension"), "advance ascended");

            // 5. Synthetic map conditions: Front scaling, Neutral toggle, Clear Skies front dismissal, Disperse spectrum & Sovereign Sky
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.events = new MapEvents(map);
            map.weatherManager = new WeatherManager(map) { curWeather = clearW, lastWeather = clearW };
            map.gameConditionManager = new GameConditionManager(map);
            map.mapTemperature = (MapTemperature)RuntimeHelpers.GetUninitializedObject(typeof(MapTemperature));
            GrimoireProgressionTests.Set(Current.Game, "maps", new List<Map> { map });
            GrimoireProgressionTests.Set(pawn, "mapIndexOrState", (sbyte)0);

            var tryApply = effectsType.GetMethod("TryApply", BindingFlags.NonPublic | BindingFlags.Static, null,
                [typeof(Map), typeof(string), typeof(Pawn), typeof(Pawn), typeof(bool).MakeByRefType()], null)!;
            bool ApplySpell(string spellName, out bool counted)
            {
                object[] args = [map, spellName, pawn, pawn, false];
                bool ok = (bool)tryApply.Invoke(null, args)!;
                counted = (bool)args[4];
                return ok;
            }

            // Activate Warm Front (pwr 3 => +20 C)
            Check.Equal(true, ApplySpell("TM_WeatherWarmFront", out bool warmTrial1), "Warm Front activates");
            Check.Equal(true, warmTrial1, "Activating Warm Front counts for trial");
            var activeFront = map.GameConditionManager.ActiveConditions.OfType<GameCondition_WeatherFront>().Single();
            Check.Equal(20f, activeFront.TemperatureOffset(), "Warm Front pwr 3 gives +20 C");

            // Add ColdSnap -> Warm Front pwr 3 counter-shield boosts offset to +26 C!
            var coldSnap = GameConditionMaker.MakeCondition(coldSnapDef, 50000);
            map.GameConditionManager.RegisterCondition(coldSnap);
            Check.Equal(26f, activeFront.TemperatureOffset(), "Warm Front pwr 3 gives +26 C while countering Cold Snap");

            // Advance condition age > 30 ticks and recast Warm Front -> toggles OFF back to neutral!
            activeFront.startTick = -100;
            Check.Equal(true, ApplySpell("TM_WeatherWarmFront", out bool warmTrial2), "Recasting active Warm Front succeeds");
            Check.Equal(false, warmTrial2, "Dismissing an active front does not count as a new trial cast");
            Check.Equal(0, map.GameConditionManager.ActiveConditions.OfType<GameCondition_WeatherFront>().Count(), "Recasting active Warm Front returns to neutral (0 fronts)");

            // Cast Cool Front, then cast Clear Skies while weather is already Clear -> Clear Skies dismisses active front too!
            Check.Equal(true, ApplySpell("TM_WeatherCoolFront", out _), "Cool Front activates");
            Check.Equal(-16f, map.GameConditionManager.ActiveConditions.OfType<GameCondition_WeatherFront>().Single().TemperatureOffset(), "Cool Front pwr 2 gives -16 C");
            Check.Equal(true, ApplySpell("TM_WeatherClearSkies", out _), "Clear Skies can be cast when weather is Clear to wipe active front");
            Check.Equal(0, map.GameConditionManager.ActiveConditions.OfType<GameCondition_WeatherFront>().Count(), "Clear Skies clears active front to neutral");

            // Disperse Fallout with pwr 3, ver 2 shortens ColdSnap (50000 -> 10000) and finishes <=30000 completely!
            Check.Equal(true, ApplySpell("TM_WeatherDisperseFallout", out _), "Disperse Fallout ver 2 targets ColdSnap");
            Check.Equal(10000, coldSnap.TicksLeft, "Disperse Fallout pwr 3 cuts 50000 ticks by 80% down to 10000");
            Check.Equal(true, ApplySpell("TM_WeatherDisperseFallout", out _), "Second Disperse Fallout pwr 3 finishes condition <= 12h");
            Check.Equal(false, map.GameConditionManager.ActiveConditions.Contains(coldSnap), "ColdSnap completely ended at pwr 3");

            // Quest-locked and causer-bound conditions remain strictly protected even from Sovereign Sky
            var questFallout = GameConditionMaker.MakeCondition(falloutDef, 60000);
            questFallout.quest = (Quest)RuntimeHelpers.GetUninitializedObject(typeof(Quest));
            var causerWinter = GameConditionMaker.MakeConditionPermanent(volcWinterDef);
            causerWinter.conditionCauser = new Thing();
            var naturalPermWinter = GameConditionMaker.MakeConditionPermanent(volcWinterDef);
            map.GameConditionManager.RegisterCondition(questFallout);
            map.GameConditionManager.RegisterCondition(causerWinter);
            map.GameConditionManager.RegisterCondition(naturalPermWinter);

            Check.Equal(true, ApplySpell("TM_WeatherSovereignSky", out _), "Ascended Sovereign Sky activates");
            Check.Equal(false, map.GameConditionManager.ActiveConditions.Contains(naturalPermWinter), "Sovereign Sky purges permanent natural Volcanic Winter");
            Check.Equal(true, map.GameConditionManager.ActiveConditions.Contains(questFallout), "Quest-owned Fallout remains protected");
            Check.Equal(true, map.GameConditionManager.ActiveConditions.Contains(causerWinter), "Causer-bound condition remains protected");
            Check.Equal(1, map.GameConditionManager.ActiveConditions.OfType<GameCondition_WeatherSanctuary>().Count(), "Sanctuary Sky condition active");

            // Aurora pwr 3 daytime cast (ver 3) + magic attribute bonuses (+45% mpRegen, +30% xpGain + Sanctuary +25% mpRegen, +15% xpGain)
            Check.Equal(true, ApplySpell("TM_WeatherAurora", out _), "Aurora ver 3 casts regardless of sun glow");
            float mpBonus = 0f, xpBonus = 0f;
            var bonusMethod = effectsType.GetMethod("ApplyMagicAttributeBonuses", BindingFlags.NonPublic | BindingFlags.Static)!;
            object[] bonusArgs = [pawn, mpBonus, xpBonus];
            bonusMethod.Invoke(null, bonusArgs);
            mpBonus = (float)bonusArgs[1];
            xpBonus = (float)bonusArgs[2];
            Check.Equal(true, mpBonus >= 0.69f, $"Aurora + Sanctuary grant >= +70% mpRegen bonus (got {mpBonus})");
            Check.Equal(true, xpBonus >= 0.44f, $"Aurora + Sanctuary grant >= +45% xpGain bonus (got {xpBonus})");
        }
        finally
        {
            DefDatabase<WeatherDef>.Clear();
            foreach (var d in savedWeatherDefs) DefDatabase<WeatherDef>.Add(d);
            WeatherDefOf.Clear = savedWeatherDefs.FirstOrDefault(w => w.defName == "Clear");

            DefDatabase<GameConditionDef>.Clear();
            foreach (var d in savedCondDefs) DefDatabase<GameConditionDef>.Add(d);
            GameConditionDefOf.ToxicFallout = savedCondDefs.FirstOrDefault(c => c.defName == "ToxicFallout");

            var effectsType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.WeatherMageEffects", false);
            effectsType?.GetField("cachedRainDef", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, null);
            effectsType?.GetField("cachedFertilityConditionDef", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, null);

            DefDatabase<TMAbilityDef>.Clear();
            foreach (var d in savedAbDefs) DefDatabase<TMAbilityDef>.Add(d);

            DefDatabase<AbilityUser.AbilityDef>.Clear();
            foreach (var d in savedBaseAbDefs) DefDatabase<AbilityUser.AbilityDef>.Add(d);

            DefDatabase<TraitDef>.Clear();
            foreach (var d in savedTraitDefs) DefDatabase<TraitDef>.Add(d);

            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in savedDisciplineDefs) DefDatabase<ClassDisciplineDef>.Add(d);

            Current.Game = prevGame;
        }
    }

    private static void SpiritPossessionProjectsMentalTraitsSuppressesHostMentalKeepsPhysicalAndRestores(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var savedTraitDefs = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var savedHediffDefs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var savedPosDef = TorannMagicDefOf.TM_SpiritPossessionHD;
        var savedPossessorDef = TorannMagicDefOf.TM_SpiritPossessorHD;

        var harmonyType = Assembly.Load("0Harmony").GetType("HarmonyLib.Harmony")!;
        string harmonyId = "rwom.tests.spirit-trait-projection." + Guid.NewGuid();
        object harmony = Activator.CreateInstance(harmonyType, harmonyId)!;

        try
        {
            // 1. All 7 languages define TM_SpiritTraitSuffix, TM_SpiritTraitProjectedTip, TM_SpiritTraitSuppressedTip
            string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Spanish", "Portuguese", "PortugueseBrazilian" };
            foreach (string lang in langs)
            {
                string xmlPath = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_SpiritPossessionSkills.xml");
                Check.Equal(true, File.Exists(xmlPath), $"{lang} TM_SpiritPossessionSkills.xml exists");
                var root = XDocument.Load(xmlPath).Root!;
                foreach (string key in new[] { "TM_SpiritTraitSuffix", "TM_SpiritTraitProjectedTip", "TM_SpiritTraitSuppressedTip" })
                    Check.Equal(true, !string.IsNullOrWhiteSpace(root.Element(key)?.Value), $"{lang} defines {key}");
            }

            // Install the production Harmony patches for Trait.Suppressed, Trait.LabelCap, Trait.Label, Trait.TipString
            var asm = typeof(CompClassProgression).Assembly;
            foreach (string patchName in new[]
            {
                "TorannMagic.SpiritTraitSuppressedPatch",
                "TorannMagic.SpiritTraitLabelCapPatch",
                "TorannMagic.SpiritTraitLabelPatch",
                "TorannMagic.SpiritTraitTipStringPatch"
            })
            {
                var pType = asm.GetType(patchName);
                Check.NotNull(pType, $"production patch {patchName} exists");
                var proc = harmonyType.GetMethod("CreateClassProcessor")!.Invoke(harmony, [pType!])!;
                proc.GetType().GetMethod("Patch")!.Invoke(proc, null);
            }

            using var gameState = new SpiritSkillProjectionTests.GameState();

            // 2. Define test traits covering Mental, BodyBound, Class/System, Genetic, and ModExtension policy
            static TraitDef MakeTraitDef(string name, params (int deg, string label)[] degrees)
            {
                var td = new TraitDef
                {
                    defName = name,
                    label = name,
                    degreeDatas = degrees.Select(d => new TraitDegreeData
                    {
                        degree = d.deg,
                        label = d.label,
                        description = d.label + " description."
                    }).ToList()
                };
                if (DefDatabase<TraitDef>.GetNamedSilentFail(name) == null)
                    DefDatabase<TraitDef>.Add(td);
                return td;
            }

            var naturalMood = MakeTraitDef("NaturalMood", (2, "sanguine"), (-2, "depressive"));
            var kind = MakeTraitDef("Kind", (0, "kind"));
            var fastLearner = MakeTraitDef("FastLearner", (0, "fast learner"));
            var pyromaniac = MakeTraitDef("Pyromaniac", (0, "pyromaniac"));
            var beauty = MakeTraitDef("Beauty", (1, "pretty"), (-1, "ugly"));
            var tough = MakeTraitDef("Tough", (0, "tough"));
            var speedOffset = MakeTraitDef("SpeedOffset", (2, "jogger"));
            var customBodyMod = MakeTraitDef("ModdedChitinCarapace", (0, "chitin carapace"));
            customBodyMod.modExtensions = [new TorannMagic.TMDefs.DefModExtension_SpiritTraitPolicy { bodyBound = true }];
            var innerFire = DefDatabase<TraitDef>.GetNamedSilentFail("InnerFire") ?? MakeTraitDef("InnerFire", (0, "fire mage"));

            var projType = asm.GetType("TorannMagic.SpiritTraitProjection", true)!;
            var classifyDef = projType.GetMethod("ClassifyDef", BindingFlags.NonPublic | BindingFlags.Static)!;
            Check.Equal(SpiritTraitCategory.Mental, (SpiritTraitCategory)classifyDef.Invoke(null, [naturalMood, 2])!, "NaturalMood is Mental");
            Check.Equal(SpiritTraitCategory.Mental, (SpiritTraitCategory)classifyDef.Invoke(null, [kind, 0])!, "Kind is Mental");
            Check.Equal(SpiritTraitCategory.BodyBound, (SpiritTraitCategory)classifyDef.Invoke(null, [beauty, 1])!, "Beauty (Pretty) is BodyBound");
            Check.Equal(SpiritTraitCategory.BodyBound, (SpiritTraitCategory)classifyDef.Invoke(null, [tough, 0])!, "Tough is BodyBound");
            Check.Equal(SpiritTraitCategory.BodyBound, (SpiritTraitCategory)classifyDef.Invoke(null, [speedOffset, 2])!, "Jogger is BodyBound");
            Check.Equal(SpiritTraitCategory.BodyBound, (SpiritTraitCategory)classifyDef.Invoke(null, [customBodyMod, 0])!, "ModExtension bodyBound honored");
            Check.Equal(SpiritTraitCategory.Excluded, (SpiritTraitCategory)classifyDef.Invoke(null, [innerFire, 0])!, "Class trait InnerFire is Excluded");

            // 3. Build Spirit pawn & Host pawn
            var (spirit, _, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            spirit.Name = new NameSingle("Aurora");
            var geneTrait = new Trait(fastLearner, 0, false)
            {
                pawn = spirit,
                sourceGene = (Gene)RuntimeHelpers.GetUninitializedObject(typeof(Gene))
            };
            var spiritSanguine = new Trait(naturalMood, 2, false) { pawn = spirit };
            var spiritKind = new Trait(kind, 0, false) { pawn = spirit };
            var spiritPretty = new Trait(beauty, 1, false) { pawn = spirit };
            var spiritClass = new Trait(innerFire, 0, false) { pawn = spirit };
            spirit.story.traits.allTraits.AddRange([spiritSanguine, spiritKind, spiritPretty, spiritClass, geneTrait]);

            var (host, _, _) = GrimoireProgressionTests.PawnWithComps(false, false);
            host.Name = new NameSingle("Brutus");
            var hostDepressive = new Trait(naturalMood, -2, false) { pawn = host };
            var hostPyro = new Trait(pyromaniac, 0, false) { pawn = host };
            var hostTough = new Trait(tough, 0, false) { pawn = host };
            var hostUgly = new Trait(beauty, -1, false) { pawn = host };
            host.story.traits.allTraits.AddRange([hostDepressive, hostPyro, hostTough, hostUgly]);

            // Attach TM_SpiritPossessorHD on spirit so Classic compatibility ratio can also be verified
            var possessorDef = TorannMagicDefOf.TM_SpiritPossessorHD ?? new HediffDef { defName = "TM_SpiritPossessorHD", hediffClass = typeof(Hediff_Possessor) };
            TorannMagicDefOf.TM_SpiritPossessorHD = possessorDef;
            if (DefDatabase<HediffDef>.GetNamedSilentFail(possessorDef.defName) == null) DefDatabase<HediffDef>.Add(possessorDef);
            var possessorHd = new Hediff_Possessor { pawn = spirit, def = possessorDef, traitCompatibilityList = [tough, kind], backstoryCompatibilityList = [] };
            spirit.health.hediffSet.hediffs.Add(possessorHd);

            var posDef = TorannMagicDefOf.TM_SpiritPossessionHD ?? new HediffDef { defName = "TM_SpiritPossessionHD" };
            TorannMagicDefOf.TM_SpiritPossessionHD = posDef;
            posDef.comps = [new HediffCompProperties { compClass = typeof(HediffComp_SpiritPossession) }];
            if (DefDatabase<HediffDef>.GetNamedSilentFail(posDef.defName) == null) DefDatabase<HediffDef>.Add(posDef);

            var posHd = new HediffWithComps { pawn = host, def = posDef };
            var posComp = new HediffComp_SpiritPossession { parent = posHd };
            posHd.comps = [posComp];
            host.health.hediffSet.hediffs.Add(posHd);

            // Possess host!
            posComp.SpiritPawn = spirit;

            // Verify mental traits transferred, physical/class/genetic traits did NOT transfer
            Check.Equal(true, host.story.traits.HasTrait(naturalMood, 2), "Spirit's Sanguine (+2) transferred to host");
            Check.Equal(true, host.story.traits.HasTrait(kind, 0), "Spirit's Kind transferred to host");
            Check.Equal(false, host.story.traits.HasTrait(beauty, 1), "Spirit's Pretty (+1) did NOT transfer (body-bound)");
            Check.Equal(false, host.story.traits.HasTrait(innerFire), "Spirit's class trait did NOT transfer");
            Check.Equal(false, host.story.traits.HasTrait(fastLearner), "Spirit's Biotech gene-sourced trait did NOT transfer");

            // Verify host's native mental traits are suppressed while physical traits stay active
            Check.Equal(true, hostDepressive.Suppressed, "Host's native Depressive (-2) is suppressed while possessed");
            Check.Equal(true, hostPyro.Suppressed, "Host's native Pyromaniac is suppressed while possessed");
            Check.Equal(false, host.story.traits.HasTrait(naturalMood, -2), "HasTrait(Depressive) is false while suppressed");
            Check.Equal(false, host.story.traits.HasTrait(pyromaniac), "HasTrait(Pyromaniac) is false while suppressed");
            Check.Equal(false, hostTough.Suppressed, "Host's physical Tough trait stays active");
            Check.Equal(false, hostUgly.Suppressed, "Host's physical Ugly (-1) trait stays active");
            Check.Equal(true, host.story.traits.HasTrait(tough), "Host still has Tough");
            Check.Equal(true, host.story.traits.HasTrait(beauty, -1), "Host still has Ugly (-1)");

            // Verify (Spirit) / localized suffix on projected traits only
            var projectedSanguine = host.story.traits.GetTrait(naturalMood, 2);
            Check.NotNull(projectedSanguine, "GetTrait resolves projected Sanguine");
            Check.Equal(true, projectedSanguine!.LabelCap.EndsWith(" (Spirit)", StringComparison.Ordinal),
                $"Projected trait LabelCap has (Spirit) suffix: got '{projectedSanguine.LabelCap}'");
            Check.Equal(false, hostTough.LabelCap.Contains("(Spirit)", StringComparison.Ordinal),
                "Host native Tough does NOT have (Spirit) suffix");

            // Verify Classic compatibility ratio ignores projected spirit traits (counts Tough=1, ignores projected Kind!)
            typeof(HediffComp_SpiritPossession).GetMethod("UpdateSpiritCompatibilityRatio", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(posComp, null);
            float compat = (float)typeof(HediffComp_SpiritPossession).GetField("compatibilityRatio", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(posComp)!;
            // matchingCount = 1 (hostTough) + 1 (both humanlike same default gender) = 2; projected Kind must NOT make it 3!
            Check.Equal(2f, compat, "Compatibility ratio counts host native Tough + gender (2), ignoring Spirit's own projected Kind");

            // 4. Simulate loading an already-possessed legacy save (no saved ProjectedSpiritTraitDefs and no projected traits yet)
            host.health.hediffSet.hediffs.Remove(posHd);
            posComp.CompPostPostRemoved(); // clear current projection
            Check.Equal(false, host.story.traits.HasTrait(naturalMood, 2), "projected Sanguine removed");
            Check.Equal(true, host.story.traits.HasTrait(naturalMood, -2), "host Depressive active when unpossessed");

            // Re-add hediff as if loaded from an old save prior to SpiritTraitProjection, then invoke SyncHost
            host.health.hediffSet.hediffs.Add(posHd);
            projType.GetMethod("SyncHost", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [posComp]);
            Check.Equal(true, host.story.traits.HasTrait(naturalMood, 2), "legacy save auto-projects Sanguine on sync");
            Check.Equal(true, hostDepressive.Suppressed, "legacy save suppresses host Depressive on sync");

            // 5. Unpossess -> clean restoration of host's original mental traits and zero leftover (Spirit) traits
            host.health.hediffSet.hediffs.Remove(posHd);
            posComp.CompPostPostRemoved();

            Check.Equal(4, host.story.traits.allTraits.Count, "Host returns to exact 4 native traits after unpossessing");
            Check.Equal(false, hostDepressive.Suppressed, "Host Depressive unsuppressed after unpossessing");
            Check.Equal(false, hostPyro.Suppressed, "Host Pyromaniac unsuppressed after unpossessing");
            Check.Equal(true, host.story.traits.HasTrait(naturalMood, -2), "Host Depressive active again");
            Check.Equal(true, host.story.traits.HasTrait(pyromaniac), "Host Pyromaniac active again");
            Check.Equal(false, host.story.traits.HasTrait(kind), "Projected Kind completely gone after unpossessing");
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
            DefDatabase<TraitDef>.Clear();
            foreach (var d in savedTraitDefs) DefDatabase<TraitDef>.Add(d);
            DefDatabase<HediffDef>.Clear();
            foreach (var d in savedHediffDefs) DefDatabase<HediffDef>.Add(d);
            TorannMagicDefOf.TM_SpiritPossessionHD = savedPosDef!;
            TorannMagicDefOf.TM_SpiritPossessorHD = savedPossessorDef!;
        }
    }

    private sealed class SyntheticModdedFreezeCondition : GameCondition
    {
        public override float TemperatureOffset() => -15f;
    }

    private static void RoyaltySeniorityLichMassConsumeAndWeatherFrontIntensity(RuntimeFixture f)
    {
        // 1. Royalty Titles.xml vanilla-scaled seniorities (0..900) & contract tier matching
        string titlesPath = Path.Combine(IntegrationPackageTests.Root(f), "v1.7/RoyaltyCompat/Defs/Titles.xml");
        Check.Equal(true, File.Exists(titlesPath), "Royalty Titles.xml exists");
        var titlesDoc = XDocument.Load(titlesPath).Root!;
        int[] expectedSeniorities = { 0, 100, 200, 300, 400, 500, 600, 700, 800, 900 };
        foreach (string tag in new[] { "Seers_Royalty", "TM_WarriorOrder_Royalty", "TM_DarkCoven_Royalty", "TM_AssassinGuild_Royalty" })
        {
            var tagTitles = titlesDoc.Elements("RoyalTitleDef")
                .Where(e => e.Element("tags")?.Elements("li").Any(li => li.Value == tag) == true)
                .ToList();
            Check.Equal(10, tagTitles.Count, $"{tag} defines 10 titles");
            var actual = tagTitles.Select(e => int.Parse(e.Element("seniority")!.Value)).ToArray();
            Check.Equal(string.Join(",", expectedSeniorities), string.Join(",", actual), $"{tag} uses vanilla 0..900 seniority scale");
            int inMonumentRange = actual.Count(s => s >= 100 && s <= 850);
            int inPawnLendRange = actual.Count(s => s >= 250 && s <= 850);
            Check.Equal(8, inMonumentRange, $"{tag} has 8 titles within vanilla Util_DecideRandomAsker 100~850 range");
            Check.Equal(6, inPawnLendRange, $"{tag} has 6 titles within vanilla PawnLend 250~850 range");
        }

        string? royaltyDll = Environment.GetEnvironmentVariable("RWOM_ROYALTY_ADAPTER");
        if (!string.IsNullOrEmpty(royaltyDll) && File.Exists(royaltyDll))
        {
            var asm = Assembly.LoadFrom(royaltyDll);
            var rewardsType = asm.GetType("TorannMagic.Royalty.FactionContractRewards", throwOnError: true)!;
            var minTitleMethod = rewardsType.GetMethod("MinimumAwardableTitle", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;

            var savedRoyalTitles = DefDatabase<RoyalTitleDef>.AllDefsListForReading.ToArray();
            try
            {
                DefDatabase<RoyalTitleDef>.Clear();
                var seededTitles = new List<RoyalTitleDef>();
                for (int i = 0; i < 10; i++)
                {
                    var rt = new RoyalTitleDef
                    {
                        defName = "TM_TestFold_" + (i + 1),
                        label = "tier " + (i + 1),
                        seniority = i * 100,
                        favorCost = 3 + i * 2,
                        commonality = 1f,
                        tags = new List<string> { "Seers_Royalty" }
                    };
                    DefDatabase<RoyalTitleDef>.Add(rt);
                    seededTitles.Add(rt);
                }

                var seersDef = new FactionDef { defName = "Seers", royalTitleTags = new List<string> { "Seers_Royalty" } };
                GrimoireProgressionTests.Set(seersDef, "royalTitlesAwardableInSeniorityOrderForReading", seededTitles);
                var seersFac = (Faction)RuntimeHelpers.GetUninitializedObject(typeof(Faction));
                seersFac.def = seersDef;

                var tier5Title = (RoyalTitleDef?)minTitleMethod.Invoke(null, [seersFac, 5]);
                Check.NotNull(tier5Title, "MinimumAwardableTitle resolves index 5");
                Check.Equal(500, tier5Title!.seniority, "Index 5 maps to seniority 500");
            }
            finally
            {
                DefDatabase<RoyalTitleDef>.Clear();
                foreach (var rt in savedRoyalTitles) DefDatabase<RoyalTitleDef>.Add(rt);
            }
        }

        // 2. Progression 2.0 Lich learning SpellOf_ConsumeCorpse_Mass + MatchesRequiredScrollTrait across magic & might disciplines
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var savedTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var savedThings = DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
        var savedCustomPowers = DefDatabase<TM_CustomPowerDef>.AllDefsListForReading.ToArray();
        var savedProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        var savedDesignations = DefDatabase<DesignationDef>.AllDefsListForReading.ToArray();
        var savedAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading.Select(d => (d, d.abilityClass, d.shouldInitialize)).ToArray();
        var savedNecroTrait = TorannMagicDefOf.Necromancer;
        var savedLichTrait = TorannMagicDefOf.Lich;
        var savedFireTrait = TorannMagicDefOf.InnerFire;
        var savedBardTrait = TorannMagicDefOf.TM_Bard;
        var savedApothTrait = TorannMagicDefOf.TM_Apothecary;
        var savedMassAb = TorannMagicDefOf.TM_ConsumeCorpse_Mass;
        var savedGame = Current.Game;
        var savedLang = LanguageDatabase.activeLanguage;
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        string msgPatchId = "rwom.regression.lichscroll.msg." + Guid.NewGuid();
        var msgHarmony = Activator.CreateInstance(harmonyType, msgPatchId)!;
        var skipPrefix = Activator.CreateInstance(
            harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(UserReportedBugFixesTests).GetMethod(nameof(SkipPhysiology))!)!;
        foreach (var m in typeof(Messages).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == "Message"))
            harmonyType.GetMethod("Patch")!.Invoke(msgHarmony, [m, skipPrefix, null, null, null]);

        try
        {
            var stubLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            stubLang.folderName = "English";
            GrimoireProgressionTests.Set(stubLang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(stubLang, "workerInt", new LanguageWorker_English());
            stubLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["CannotLearnSpell"] = new LoadedLanguage.KeyedReplacement { key = "CannotLearnSpell", value = "Cannot learn spell." }
            };
            LanguageDatabase.activeLanguage = stubLang;

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var scrollMap = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "BugfixLichScrollDesignation" });
            scrollMap.designationManager = new DesignationManager(scrollMap);
            scrollMap.listerMergeables = new ListerMergeables(scrollMap);
            scrollMap.reservationManager = new Verse.AI.ReservationManager(scrollMap);
            scrollMap.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            GrimoireProgressionTests.Set(Current.Game, "maps", new List<Map> { scrollMap });

            foreach (var (ab, _, _) in savedAbilities)
            {
                ab.abilityClass ??= typeof(AbilityUser.PawnAbility);
                ab.shouldInitialize = true;
            }

            DefDatabase<TraitDef>.Clear();
            TraitDef MakeTrait(string name)
            {
                var td = new TraitDef { defName = name, degreeDatas = new List<TraitDegreeData> { new TraitDegreeData { degree = 0, label = name } } };
                DefDatabase<TraitDef>.Add(td);
                return td;
            }
            var necroTrait = MakeTrait("Necromancer");
            var lichTrait = MakeTrait("Lich");
            var fireTrait = MakeTrait("InnerFire");
            var bardTrait = MakeTrait("TM_Bard");
            var apothTrait = MakeTrait("TM_Apothecary");
            TorannMagicDefOf.Necromancer = necroTrait;
            TorannMagicDefOf.Lich = lichTrait;
            TorannMagicDefOf.InnerFire = fireTrait;
            TorannMagicDefOf.TM_Bard = bardTrait;
            TorannMagicDefOf.TM_Apothecary = apothTrait;

            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef { defName = "TM_PathNecromancer", profileId = "rwom.necromancer", domain = DisciplineDomain.Magic, legacyTrait = necroTrait, magicPowerList = "magicPowerN" });
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef { defName = "TM_PathFire", profileId = "rwom.fire", domain = DisciplineDomain.Magic, legacyTrait = fireTrait, magicPowerList = "magicPowerIF" });
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef { defName = "TM_PathBard", profileId = "rwom.bard", domain = DisciplineDomain.Magic, legacyTrait = bardTrait, magicPowerList = "magicPowerB" });
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef { defName = "TM_DisciplineApothecary", profileId = "rwom.apothecary", domain = DisciplineDomain.Might });

            var scrollDef = MakeBookDef("SpellOf_ConsumeCorpse_Mass");
            scrollDef.modExtensions = new List<DefModExtension>
            {
                new DefModExtension_LearnAbilityRequiredTraits { traits = new List<TraitDef> { necroTrait, lichTrait } }
            };
            DefDatabase<ThingDef>.Add(scrollDef);

            var massAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_ConsumeCorpse_Mass") ?? f.AddAbility("TM_ConsumeCorpse_Mass");
            massAb.learnItem = scrollDef;
            massAb.shouldInitialize = true;
            massAb.abilityClass = typeof(AbilityUser.PawnAbility);
            if (DefDatabase<AbilityUser.AbilityDef>.GetNamedSilentFail("TM_ConsumeCorpse_Mass") == null)
                DefDatabase<AbilityUser.AbilityDef>.Add(massAb);
            TorannMagicDefOf.TM_ConsumeCorpse_Mass = massAb;

            DefDatabase<TM_CustomPowerDef>.Clear();
            var massCustomDef = new TM_CustomPowerDef
            {
                defName = "TM_ConsumeCorpse_Mass",
                customPower = new TM_CustomPower
                {
                    forMage = true,
                    requiresScroll = true,
                    maxLevel = 0,
                    abilityDefs = new List<AbilityUser.AbilityDef> { massAb },
                    skills = new List<TM_CustomSkill>
                    {
                        new TM_CustomSkill { label = "TM_ConsumeCorpse_eff", description = "eff", levelMax = 5, costToLevel = 1 },
                        new TM_CustomSkill { label = "TM_ConsumeCorpse_ver", description = "ver", levelMax = 3, costToLevel = 1 }
                    }
                }
            };
            DefDatabase<TM_CustomPowerDef>.Add(massCustomDef);

            // Enrolled Progression 2.0 Fire Mage must be rejected when reading SpellOf_ConsumeCorpse_Mass
            var (firePawn, fireMagic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            firePawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ScrollTestCore1", hitPoints = 40 } } };
            GrimoireProgressionTests.Set(firePawn, "mapIndexOrState", (sbyte)0);
            var fireProg = new CompClassProgression { parent = firePawn };
            firePawn.AllComps.Add(fireProg);
            fireProg.BeginNewProgression(Vocation.Mage);
            fireProg.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic);
            var fireScroll = AddBookToInventory(firePawn, scrollDef, 2);
            var fireLearnComp = new CompUseEffect_LearnSpell { parent = fireScroll };
            fireLearnComp.DoEffect(firePawn);
            Check.Equal(2, fireScroll.stackCount, "Fire Mage does not consume SpellOf_ConsumeCorpse_Mass");
            Check.Equal(false, fireMagic.MagicData.ReturnMatchingMagicPower(massAb)?.learned ?? false, "Fire Mage does not learn TM_ConsumeCorpse_Mass");

            // Enrolled Progression 2.0 Ascended Lich (NO Necromancer/Lich TraitDef in story.traits!) MUST learn SpellOf_ConsumeCorpse_Mass
            var (lichPawn, lichMagic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            lichPawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ScrollTestCore2", hitPoints = 40 } } };
            GrimoireProgressionTests.Set(lichPawn, "mapIndexOrState", (sbyte)0);
            var lichProg = new CompClassProgression { parent = lichPawn };
            lichPawn.AllComps.Add(lichProg);
            lichProg.BeginNewProgression(Vocation.Mage);
            lichProg.State.TryAddFoundation("rwom.necromancer", DisciplineDomain.Magic);
            var necroPath = lichProg.State.Find("rwom.necromancer")!;
            necroPath.RecordCompletedTrial("t1");
            lichProg.State.TryAdvanceAfterTrial("rwom.necromancer", InitiationStage.Foundation, "t1");
            necroPath.RecordCompletedTrial("t2");
            lichProg.State.TryAdvanceAfterTrial("rwom.necromancer", InitiationStage.Adept, "t2");
            necroPath.RecordCompletedTrial("t3");
            lichProg.State.TryAdvanceAfterTrial("rwom.necromancer", InitiationStage.Master, "t3");
            var activateLich = typeof(ClassProgressionState).GetMethod("ActivateLichForm", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
            Check.Equal(true, (bool)activateLich.Invoke(lichProg.State, null)!, "Activate Progression 2.0 Lich form");
            Check.Equal(true, ClassIdentity.IsLich(lichPawn), "Progression 2.0 pawn is recognized as Lich");
            Check.Equal(false, lichPawn.story.traits.HasTrait(necroTrait) || lichPawn.story.traits.HasTrait(lichTrait), "Progression 2.0 Lich has no legacy Necromancer/Lich trait");

            var lichScroll = AddBookToInventory(lichPawn, scrollDef, 2);
            var lichLearnComp = new CompUseEffect_LearnSpell { parent = lichScroll };
            lichLearnComp.DoEffect(lichPawn);
            Check.Equal(1, lichScroll.stackCount, "Progression 2.0 Lich consumes 1 SpellOf_ConsumeCorpse_Mass scroll");
            Check.Equal(true, lichMagic.MagicData.ReturnMatchingMagicPower(massAb)?.learned ?? false, "Progression 2.0 Lich marks TM_ConsumeCorpse_Mass learned");
            Check.Equal(true, lichMagic.AbilityData.Powers.Any(a => a?.Def == massAb), "Progression 2.0 Lich retains TM_ConsumeCorpse_Mass on ability bar");

            // Enrolled Bard & Apothecary match their trait-gated scroll requirements in Progression 2.0
            var (bardPawn, _, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            var bardProg = new CompClassProgression { parent = bardPawn };
            bardPawn.AllComps.Add(bardProg);
            bardProg.BeginNewProgression(Vocation.Mage);
            bardProg.State.TryAddFoundation("rwom.bard", DisciplineDomain.Magic);
            Check.Equal(true, ClassIdentity.MatchesRequiredScrollTrait(bardPawn, bardTrait), "Enrolled Bard matches TM_Bard scroll requirement");
            Check.Equal(false, ClassIdentity.MatchesRequiredScrollTrait(bardPawn, necroTrait), "Enrolled Bard does not match Necromancer scroll requirement");

            var (apothPawn, _, _) = GrimoireProgressionTests.PawnWithComps(false, true);
            var apothProg = new CompClassProgression { parent = apothPawn };
            apothPawn.AllComps.Add(apothProg);
            apothProg.BeginNewProgression(Vocation.Warrior);
            apothProg.State.TryAddFoundation("rwom.apothecary", DisciplineDomain.Might);
            Check.Equal(true, ClassIdentity.MatchesRequiredScrollTrait(apothPawn, apothTrait), "Enrolled Apothecary matches TM_Apothecary scroll requirement");
        }
        finally
        {
            LanguageDatabase.activeLanguage = savedLang;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(msgHarmony, [msgPatchId]);
            Current.Game = savedGame;
            DefDatabase<DesignationDef>.Clear();
            foreach (var d in savedDesignations) DefDatabase<DesignationDef>.Add(d);
            DefDatabase<TraitDef>.Clear();
            foreach (var d in savedTraits) DefDatabase<TraitDef>.Add(d);
            DefDatabase<ThingDef>.Clear();
            foreach (var d in savedThings) DefDatabase<ThingDef>.Add(d);
            DefDatabase<TM_CustomPowerDef>.Clear();
            foreach (var d in savedCustomPowers) DefDatabase<TM_CustomPowerDef>.Add(d);
            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in savedProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            foreach (var (ab, cls, init) in savedAbilities) { ab.abilityClass = cls; ab.shouldInitialize = init; }
            TorannMagicDefOf.Necromancer = savedNecroTrait!;
            TorannMagicDefOf.Lich = savedLichTrait!;
            TorannMagicDefOf.InnerFire = savedFireTrait!;
            TorannMagicDefOf.TM_Bard = savedBardTrait!;
            TorannMagicDefOf.TM_Apothecary = savedApothTrait!;
            TorannMagicDefOf.TM_ConsumeCorpse_Mass = savedMassAb!;
        }

        // 3. Weather Mage Front Intensity steps (±4..±20 C), modded temperature counter-surge, 7-language keys & Scribe round-trip
        string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Spanish", "Portuguese", "PortugueseBrazilian" };
        foreach (string lang in langs)
        {
            string kPath = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_WeatherMage.xml");
            var kRoot = XDocument.Load(kPath).Root!;
            foreach (string k in new[]
            {
                "TM_WeatherFrontIntensityLabel",
                "TM_WeatherFrontIntensityDesc",
                "TM_WeatherFrontTuned",
                "TM_WeatherFrontTier_0",
                "TM_WeatherFrontTier_1",
                "TM_WeatherFrontTier_2",
                "TM_WeatherFrontTier_3",
                "TM_WeatherFrontTier_4"
            })
            {
                Check.Equal(true, !string.IsNullOrWhiteSpace(kRoot.Element(k)?.Value), $"{lang} defines {k}");
            }
        }

        var savedCondDefs = DefDatabase<GameConditionDef>.AllDefsListForReading.ToArray();
        var savedGame2 = Current.Game;
        try
        {
            DefDatabase<GameConditionDef>.Clear();
            var clearW = new WeatherDef { defName = "Clear", label = "clear" };
            var warmDef = new GameConditionDef { defName = "TM_WeatherWarmCondition", label = "warm front", conditionClass = typeof(GameCondition_WeatherFront) };
            var moddedFreezeDef = new GameConditionDef { defName = "VEE_ModdedIceAge", label = "modded ice age", conditionClass = typeof(SyntheticModdedFreezeCondition) };
            DefDatabase<GameConditionDef>.Add(warmDef);
            DefDatabase<GameConditionDef>.Add(moddedFreezeDef);

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(Current.Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.events = new MapEvents(map);
            map.weatherManager = new WeatherManager(map) { curWeather = clearW, lastWeather = clearW };
            map.mapTemperature = (MapTemperature)RuntimeHelpers.GetUninitializedObject(typeof(MapTemperature));
            map.gameConditionManager = new GameConditionManager(map);
            GrimoireProgressionTests.Set(Current.Game, "maps", new List<Map> { map });

            var front = (GameCondition_WeatherFront)GameConditionMaker.MakeCondition(warmDef, 30000);
            front.powerRank = 3; // MaxStep = 4 (+4, +8, +12, +16, +20 C)
            map.GameConditionManager.RegisterCondition(front);

            Check.Equal(4, front.MaxStep, "pwr 3 unlocks MaxStep 4");
            Check.Equal(20f, front.TemperatureOffset(), "default step at pwr 3 is +20 C");

            var effectsType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.WeatherMageEffects", true)!;
            var tuneMethod = effectsType.GetMethod("TuneActiveFront", BindingFlags.NonPublic | BindingFlags.Static)!;

            Check.Equal(true, (bool)tuneMethod.Invoke(null, [map, 0, null])!, "TuneActiveFront step 0 succeeds");
            Check.Equal(4f, front.TemperatureOffset(), "step 0 dials pwr 3 Warm Front down to gentle +4 C");
            Check.Equal(true, (bool)tuneMethod.Invoke(null, [map, 1, null])!, "TuneActiveFront step 1 succeeds");
            Check.Equal(8f, front.TemperatureOffset(), "step 1 dials pwr 3 Warm Front to standard +8 C");

            // Register a modded cold event (not named ColdSnap!) -> higher tiers gain +2 C/activePower counter-surge while mild tiers stay exact!
            var moddedFreeze = GameConditionMaker.MakeCondition(moddedFreezeDef, 30000);
            map.GameConditionManager.RegisterCondition(moddedFreeze);
            Check.Equal(true, front.HasOpposingExtremeCondition(), "Modded freeze condition (-15 C) is recognized as opposing extreme cold");
            Check.Equal(8f, front.TemperatureOffset(), "Standard step 1 stays exact +8 C even during extreme cold if player chose mild mode");
            front.SetIntensityStep(2);
            Check.Equal(14f, front.TemperatureOffset(), "Step 2 (+12 C) gains +2 C counter-surge => +14 C against modded freeze");
            front.SetIntensityStep(4);
            Check.Equal(26f, front.TemperatureOffset(), "Step 4 (+20 C) gains +6 C counter-surge => +26 C against modded freeze");

            // Scribe round-trip preserves chosen mild seasonal step (step 1 = +8 C)
            front.SetIntensityStep(1);
            string frontSave = Path.Combine(f.WorkingDirectory, "weather-front-step.xml");
            GameCondition_WeatherFront toSave = front;
            try { Scribe.saver.InitSaving(frontSave, "front"); Scribe_Deep.Look(ref toSave, "cond"); Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); }
            GameCondition_WeatherFront reloaded = null!;
            try { Scribe.loader.InitLoading(frontSave); Scribe_Deep.Look(ref reloaded, "cond"); Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            Check.Equal(1, reloaded.selectedStep, "selectedStep=1 persists across Scribe");
            Check.Equal(8f, reloaded.TemperatureOffset(), "reloaded Warm Front preserves +8 C mild seasonal intensity");
        }
        finally
        {
            Current.Game = savedGame2;
            DefDatabase<GameConditionDef>.Clear();
            foreach (var cd in savedCondDefs) DefDatabase<GameConditionDef>.Add(cd);
        }
    }

    private static void ShadowTurretAutocastAndAbilityIcons(RuntimeFixture f)
    {
        // 1. Verify all 359 ability icons & Bridge icons resolve cleanly with zero LoadFolders duplicates
        var tRoot = Directory.GetFiles(Path.Combine(f.Repository, "Textures"), "*.png", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Path.Combine(f.Repository, "Textures"), p).Replace('\\', '/'))
            .Select(p => p[..^4].ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var t17 = Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Textures"), "*.png", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Path.Combine(f.Repository, "v1.7/Textures"), p).Replace('\\', '/'))
            .Select(p => p[..^4].ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tOdyssey = Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Odyssey/Textures"), "*.png", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Path.Combine(f.Repository, "v1.7/Odyssey/Textures"), p).Replace('\\', '/'))
            .Select(p => p[..^4].ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var dups = tRoot.Intersect(t17, StringComparer.OrdinalIgnoreCase).ToList();
        Check.Equal(0, dups.Count, "Zero duplicate PNG texture paths between Textures/ and v1.7/Textures/");

        var allTex = new HashSet<string>(tRoot, StringComparer.OrdinalIgnoreCase);
        allTex.UnionWith(t17);
        allTex.UnionWith(tOdyssey);

        var abIcons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string xmlFile in Directory.GetFiles(Path.Combine(f.Repository, "v1.7"), "*.xml", SearchOption.AllDirectories))
        {
            string norm = xmlFile.Replace('\\', '/');
            if (norm.Contains("/Languages/") || norm.Contains("/Patches/") || norm.Contains("/Bridge/")) continue;
            var root = XDocument.Load(xmlFile).Root;
            if (root == null) continue;
            foreach (var el in root.Elements())
            {
                if (el.Name.LocalName == "AbilityDef")
                {
                    Check.Equal(true, el.Element("uiIconPath") == null, $"Vanilla AbilityDef {el.Element("defName")?.Value} must use <iconPath>, not <uiIconPath>");
                    string? vIcon = el.Element("iconPath")?.Value?.Trim();
                    if (!string.IsNullOrEmpty(vIcon))
                    {
                        Check.Equal(true, allTex.Contains(vIcon), $"Vanilla AbilityDef {el.Element("defName")?.Value} iconPath '{vIcon}' exists on disk");
                    }
                    continue;
                }
                if (el.Name.LocalName is not ("TorannMagic.TMAbilityDef" or "AbilityUser.AbilityDef")) continue;
                string? dn = el.Element("defName")?.Value?.Trim();
                string? ui = el.Element("uiIconPath")?.Value?.Trim();
                if (!string.IsNullOrEmpty(dn) && !string.IsNullOrEmpty(ui))
                {
                    abIcons[dn] = ui;
                    Check.Equal(true, allTex.Contains(ui), $"Ability {dn} uiIconPath '{ui}' exists on disk");
                }
            }
        }
        Check.Equal(true, abIcons.Count >= 350, "Scanned 350+ v1.7 TMAbilityDef uiIconPath entries");

        foreach (string brFile in Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Bridge"), "*.xml", SearchOption.AllDirectories))
        {
            var root = XDocument.Load(brFile).Root;
            if (root == null) continue;
            foreach (var el in root.Elements("AbilityDef"))
            {
                string? dn = el.Element("defName")?.Value?.Trim();
                string? ic = el.Element("iconPath")?.Value?.Trim();
                string? ab = el.Element("verbProperties")?.Element("abilityDef")?.Value?.Trim();
                if (!string.IsNullOrEmpty(dn) && !string.IsNullOrEmpty(ic))
                {
                    Check.Equal(true, allTex.Contains(ic), $"Bridge {dn} iconPath '{ic}' exists on disk");
                    if (!string.IsNullOrEmpty(ab) && abIcons.TryGetValue(ab, out string? expectedUi))
                    {
                        Check.Equal(expectedUi, ic, $"Bridge {dn} iconPath matches {ab} uiIconPath");
                    }
                }
            }
        }

        // Verify newly split PNGs (e.g. TM_DeathBolt, TM_GladiatorSweep, TM_SpiritAbility_CallWolf) are 128x128 PNGs
        foreach (string sampleRel in new[] { "v1.7/Textures/UI/tm_deathbolt.png", "v1.7/Textures/UI/tm_gladiatorsweep.png", "v1.7/Textures/UI/tm_spiritability_callwolf.png" })
        {
            byte[] pngBytes = File.ReadAllBytes(Path.Combine(f.Repository, sampleRel));
            Check.Equal(true, pngBytes.Length > 500 && pngBytes[0] == 0x89 && pngBytes[1] == 0x50, $"{sampleRel} valid PNG header");
            int pngW = (pngBytes[16] << 24) | (pngBytes[17] << 16) | (pngBytes[18] << 8) | pngBytes[19];
            int pngH = (pngBytes[20] << 24) | (pngBytes[21] << 16) | (pngBytes[22] << 8) | pngBytes[23];
            Check.Equal(128, pngW, $"{sampleRel} width 128");
            Check.Equal(128, pngH, $"{sampleRel} height 128");
        }

        // 2. Verify 8-language localization parity across v1.7, modular root Languages, DLC modules, and Integrations + autocast tooltip keys
        string[] bundledLangs = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Spanish", "Portuguese", "PortugueseBrazilian", "Japanese"];
        var enV17KeyedFiles = Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Languages/English/Keyed"), "*.xml");
        Check.Equal(true, enV17KeyedFiles.Length >= 66, "English v1.7/Languages/Keyed has >= 66 files");
        var enRootModularFiles = Directory.GetFiles(Path.Combine(f.Repository, "Languages/English/Keyed"), "*.xml")
            .Where(p => !string.Equals(Path.GetFileName(p), "TM_English.xml", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var ruV17DefFiles = Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Languages/Russian/DefInjected"), "*.xml", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Path.Combine(f.Repository, "v1.7/Languages/Russian/DefInjected"), p))
            .ToArray();
        Check.Equal(true, ruV17DefFiles.Length >= 159, "Russian v1.7/Languages/DefInjected has >= 159 files");

        foreach (string lang in bundledLangs)
        {
            var uxRoot = XDocument.Load(Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_MegaUpdateUX.xml")).Root!;
            Check.Equal(true, !string.IsNullOrWhiteSpace(uxRoot.Element("TM_Autocast_ToggleOnTip")?.Value), $"{lang} defines TM_Autocast_ToggleOnTip");
            Check.Equal(true, !string.IsNullOrWhiteSpace(uxRoot.Element("TM_Autocast_ToggleOffTip")?.Value), $"{lang} defines TM_Autocast_ToggleOffTip");

            foreach (string enFile in enV17KeyedFiles)
            {
                string fname = Path.GetFileName(enFile);
                string locPath = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/{fname}");
                Check.Equal(true, File.Exists(locPath), $"{lang} v1.7/Keyed/{fname} exists");
                var enKeys = XDocument.Load(enFile).Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
                var locKeys = XDocument.Load(locPath).Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
                Check.Equal(0, enKeys.Except(locKeys).Count(), $"{lang} v1.7/Keyed/{fname} has full English key parity");
            }

            foreach (string enModFile in enRootModularFiles)
            {
                string fname = Path.GetFileName(enModFile);
                string locPath = Path.Combine(f.Repository, $"Languages/{lang}/Keyed/{fname}");
                Check.Equal(true, File.Exists(locPath), $"{lang} Languages/Keyed/{fname} exists");
                var enKeys = XDocument.Load(enModFile).Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
                var locKeys = XDocument.Load(locPath).Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
                Check.Equal(0, enKeys.Except(locKeys).Count(), $"{lang} Languages/Keyed/{fname} has full English key parity");
            }

            foreach (string integFile in new[] { "GizmoFinder.xml", "WeaponSpecialization.xml" })
            {
                string integPath = Path.Combine(f.Repository, $"TorannMagic.Integrations/v1.7/Languages/{lang}/Keyed/{integFile}");
                Check.Equal(true, File.Exists(integPath), $"{lang} Integrations Keyed/{integFile} exists");
            }

            if (lang != "English")
            {
                foreach (string relDef in ruV17DefFiles)
                {
                    string locDef = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/DefInjected", relDef);
                    Check.Equal(true, File.Exists(locDef), $"{lang} v1.7/DefInjected/{relDef} exists");
                }
                Check.Equal(true, File.Exists(Path.Combine(f.Repository, $"v1.7/Biotech/Languages/{lang}/DefInjected/XenotypeDef/TM_Xenotypes.xml")),
                    $"{lang} Biotech TM_Xenotypes.xml exists");
                Check.Equal(true, File.Exists(Path.Combine(f.Repository, $"v1.7/Anomaly/Languages/{lang}/DefInjected/RecipeDef/TM_AnomalyRecipes.xml")),
                    $"{lang} Anomaly TM_AnomalyRecipes.xml exists");
                Check.Equal(true, File.Exists(Path.Combine(f.Repository, $"v1.7/Odyssey/Languages/{lang}/Keyed/TM_StellarObservatory.xml")),
                    $"{lang} Odyssey TM_StellarObservatory.xml exists");
            }
        }

        var prevLang = LanguageDatabase.activeLanguage;
        try
        {
            var jpLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            jpLang.folderName = "Japanese";
            jpLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>();
            LanguageDatabase.activeLanguage = jpLang;
            string jpOn = TorannMagic.Hud.TMAbilityBarOverlay.GetAutocastTooltipText(true);
            string jpOff = TorannMagic.Hud.TMAbilityBarOverlay.GetAutocastTooltipText(false);
            Check.Equal(true, jpOn.Contains("自動使用") && jpOff.Contains("自動使用"), "Japanese active language receives native 自動使用 tooltip text");
        }
        finally
        {
            LanguageDatabase.activeLanguage = prevLang;
        }

        UnityEngine.Rect normalBadge = TorannMagic.Hud.TMAbilityBarOverlay.GetAutocastBadgeRect(new UnityEngine.Rect(0f, 0f, 75f, 75f), false);
        UnityEngine.Rect shrunkBadge = TorannMagic.Hud.TMAbilityBarOverlay.GetAutocastBadgeRect(new UnityEngine.Rect(0f, 0f, 36f, 36f), true);
        Check.Equal(true, normalBadge.width >= 40f && normalBadge.height >= 15f, "Normal gizmo autocast button rect is clickable pill");
        Check.Equal(true, shrunkBadge.width >= 13f && shrunkBadge.height >= 13f, "Shrunk gizmo autocast button rect is clickable icon");

        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var (autoPawn, autoMagic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
        var manaNeed = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", label = "mana" };
        manaNeed.def = TorannMagicDefOf.TM_Mana;
        autoPawn.needs = (Pawn_NeedsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_NeedsTracker));
        GrimoireProgressionTests.Set(autoPawn.needs, "pawn", autoPawn);
        GrimoireProgressionTests.Set(autoPawn.needs, "needs", new List<Need> { manaNeed });

        var knowledge = new AbilityKnowledgeComp { parent = autoPawn };
        autoPawn.AllComps.Add(knowledge);
        var fireboltDef = TorannMagicDefOf.TM_Firebolt ?? new TMAbilityDef { defName = "TM_Firebolt", label = "firebolt" };
        // Simulate a knowledge-learned power whose legacy .learned flag is false and .autocasting was null
        var rawPower = autoMagic.MagicData.AllMagicPowers.FirstOrDefault(p => p?.abilityDef == fireboltDef);
        if (rawPower == null)
        {
            rawPower = new MagicPower(new List<AbilityUser.AbilityDef> { fireboltDef });
            autoMagic.MagicData.MagicPowersIF.Add(rawPower);
        }
        rawPower.learned = false;
        rawPower.autocast = false;
        rawPower.autocasting = null;
        var kEntry = knowledge.GetOrCreate(SpellIds.Of(fireboltDef), 0);
        kEntry.learned = true;
        kEntry.autocast = false;

        var resolveMagicMethod = typeof(TM_Action).GetMethod("ResolveGizmoAutocastMagicPower", BindingFlags.NonPublic | BindingFlags.Static)!;
        var resolvedPower = (MagicPower?)resolveMagicMethod.Invoke(null, [autoPawn, autoMagic.MagicData, fireboltDef]);
        Check.NotNull(resolvedPower, "ResolveGizmoAutocastMagicPower finds knowledge-learned power and hydrates autocasting");
        Check.Equal(TorannMagic.Hud.TMGizmoBadgeKind.AutocastOff,
            TorannMagic.Hud.TMAbilityBarOverlay.ClassifyBadge(autoPawn, fireboltDef, autoMagic, null, resolvedPower, null),
            "Badge starts as AutocastOff");

        kEntry.autocast = true;
        Check.Equal(TorannMagic.Hud.TMGizmoBadgeKind.AutocastOn,
            TorannMagic.Hud.TMAbilityBarOverlay.ClassifyBadge(autoPawn, fireboltDef, autoMagic, null, resolvedPower, null),
            "Badge reflects AbilityKnowledgeComp autocast=true");

        // 3. Verify Shadow Cloak, Veil of Shadows Fog_Shadows & Smoke Cloud BlindSmoke break and prevent turret targeting
        var prevGame = Current.Game;
        var prevShadowCloak = TorannMagicDefOf.TM_ShadowCloakHD;
        var prevSlayerCloak = TorannMagicDefOf.TM_ShadowSlayerCloakHD;
        var prevFogShadows = TorannMagicDefOf.Fog_Shadows;
        try
        {
            TorannMagicDefOf.TM_ShadowCloakHD ??= new HediffDef { defName = "TM_ShadowCloakHD", hediffClass = typeof(HediffWithComps) };
            TorannMagicDefOf.TM_ShadowSlayerCloakHD ??= new HediffDef { defName = "TM_ShadowSlayerCloakHD", hediffClass = typeof(HediffWithComps) };
            if (TorannMagicDefOf.Fog_Shadows == null)
            {
                var fogDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                fogDef.defName = "Fog_Shadows";
                fogDef.category = ThingCategory.Gas;
                fogDef.altitudeLayer = AltitudeLayer.Gas;
                fogDef.size = IntVec2.One;
                TorannMagicDefOf.Fog_Shadows = fogDef;
            }

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var tm = new TickManager();
            GrimoireProgressionTests.Set(tm, "ticksGameInt", 5000);
            GrimoireProgressionTests.Set(Current.Game, "tickManager", tm);
            GrimoireProgressionTests.Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            map.cellIndices = new CellIndices(map);
            map.edificeGrid = new EdificeGrid(map);
            map.thingGrid = new ThingGrid(map);
            map.coverGrid = new CoverGrid(map);
            map.gasGrid = new GasGrid(map);
            map.mapPawns = new MapPawns(map);
            GrimoireProgressionTests.Set(Current.Game, "maps", new List<Map> { map });

            var playerFac = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true }, Name = "Colony", loadID = 1 };
            var pirateFac = new Faction { def = new FactionDef { defName = "Pirate", permanentEnemy = true }, Name = "Pirates", loadID = 2 };
            playerFac.SetRelation(new FactionRelation(pirateFac, FactionRelationKind.Hostile));
            pirateFac.SetRelation(new FactionRelation(playerFac, FactionRelationKind.Hostile));

            var (shadowPawn, _, _) = GrimoireProgressionTests.PawnWithComps(false, true);
            shadowPawn.thingIDNumber = 77401;
            GrimoireProgressionTests.Set(shadowPawn, "factionInt", playerFac);
            GrimoireProgressionTests.Set(shadowPawn, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(shadowPawn, "positionInt", new IntVec3(12, 0, 5));
            shadowPawn.def.size = IntVec2.One;
            map.thingGrid.Register(shadowPawn);
            ((IList<Pawn>)map.mapPawns.AllPawnsSpawned).Add(shadowPawn);

            var turretDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            turretDef.defName = "Turret_MiniTurret_Test";
            turretDef.size = IntVec2.One;
            turretDef.category = ThingCategory.Building;
            var turret = (Building_TurretGun)RuntimeHelpers.GetUninitializedObject(typeof(Building_TurretGun));
            turret.def = turretDef;
            turret.thingIDNumber = 77402;
            GrimoireProgressionTests.Set(turret, "factionInt", pirateFac);
            GrimoireProgressionTests.Set(turret, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(turret, "positionInt", new IntVec3(5, 0, 5));
            GrimoireProgressionTests.Set(turret, "forcedTarget", LocalTargetInfo.Invalid);

            // Baseline: unobstructed non-cloaked pawn is NOT dropped during turret warmup
            LocalTargetInfo curTarget = new LocalTargetInfo(shadowPawn);
            int warmupLeft = 90;
            TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref curTarget, ref warmupLeft);
            Check.Equal(true, curTarget.IsValid && curTarget.Thing == shadowPawn, "Unconcealed pawn remains targeted during turret warmup");
            Check.Equal(90, warmupLeft, "Warmup ticks preserved when target is visible");

            // Case A: Smoke Cloud deposits BlindSmoke between turret (5,0,5) and pawn (12,0,5) -> breaks lock & blocks CanSee
            map.gasGrid.SetDirect(new IntVec3(8, 0, 5), 255u);
            Check.Equal(true, new IntVec3(8, 0, 5).AnyGas(map, GasType.BlindSmoke), "BlindSmoke present on gasGrid");
            bool canSee = true;
            bool runOrig = TorannMagicMod.AttackTargetFinder_CanSee_Patch.Prefix(turret, shadowPawn, ref canSee);
            Check.Equal(false, runOrig, "AttackTargetFinder.CanSee short-circuits for smoke-blocked turret");
            Check.Equal(false, canSee, "Turret cannot see pawn through BlindSmoke");

            TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref curTarget, ref warmupLeft);
            Check.Equal(false, curTarget.IsValid, "Turret immediately drops warming-up target when Smoke Cloud blocks LOS");
            Check.Equal(0, warmupLeft, "Turret resets burstWarmupTicksLeft on Smoke Cloud concealment");

            // Clear gasGrid and test Case B: Fog_Shadows Thing on pawn cell (12,0,5) blocks BeginBurst & drops target
            map.gasGrid = new GasGrid(map);
            var fogThing = (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));
            fogThing.def = TorannMagicDefOf.Fog_Shadows;
            fogThing.thingIDNumber = 77403;
            GrimoireProgressionTests.Set(fogThing, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(fogThing, "positionInt", new IntVec3(12, 0, 5));
            map.thingGrid.Register(fogThing);

            curTarget = new LocalTargetInfo(shadowPawn);
            warmupLeft = 10;
            bool allowBurst = TorannMagicMod.TurretGunBeginBurst_StealthAndSmoke_Prefix(turret, ref curTarget, ref warmupLeft);
            Check.Equal(false, allowBurst, "BeginBurst aborted when target is inside Veil of Shadows Fog_Shadows");
            Check.Equal(false, curTarget.IsValid, "BeginBurst clears currentTargetInt when concealed by Fog_Shadows");
            map.thingGrid.Deregister(fogThing);

            // Case C: TM_ShadowCloakHD hides pawn from IsHiddenFromTargeting, FindNearbyEnemy, AttackTargetFinder & active turret lock
            GrimoireProgressionTests.Set(tm, "ticksGameInt", 5001);
            var cloak = (HediffWithComps)RuntimeHelpers.GetUninitializedObject(typeof(HediffWithComps));
            cloak.def = TorannMagicDefOf.TM_ShadowCloakHD;
            cloak.pawn = shadowPawn;
            cloak.comps = new List<HediffComp>();
            shadowPawn.health.hediffSet.hediffs.Add(cloak);

            bool isHidden = (bool)typeof(TorannMagicMod).GetMethod("IsHiddenFromTargeting", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [shadowPawn])!;
            Check.Equal(true, isHidden, "TM_ShadowCloakHD marks Shadow pawn hidden from targeting");
            Check.Equal(null, TM_Calc.FindNearbyEnemy(new IntVec3(5, 0, 5), map, pirateFac, 30f, 0f),
                "FindNearbyEnemy skips Shadow-cloaked pawn");

            curTarget = new LocalTargetInfo(shadowPawn);
            warmupLeft = 45;
            TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref curTarget, ref warmupLeft);
            Check.Equal(false, curTarget.IsValid, "Turret drops active target lock when pawn enters TM_ShadowCloakHD");
            Check.Equal(0, warmupLeft, "Turret resets warmup when pawn enters TM_ShadowCloakHD");

            // Forced target (e.g. player-manned turret ordered explicitly) is respected
            GrimoireProgressionTests.Set(turret, "forcedTarget", new LocalTargetInfo(shadowPawn));
            curTarget = new LocalTargetInfo(shadowPawn);
            warmupLeft = 30;
            TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref curTarget, ref warmupLeft);
            Check.Equal(true, curTarget.IsValid, "Explicit forcedTarget is not cleared by auto-target drop prefix");

            // Also verify Projectile_SmokeCloud & Verb_VeilOfShadows pass postExplosionGasAmount=255 and null-safe Cantrip lookup
            string smokeSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Projectile_SmokeCloud.cs"));
            Check.Equal(true, smokeSrc.Contains("GasType.BlindSmoke, null, 255") && smokeSrc.Contains("compMagic?.MagicData?.MagicPowerSkill_Cantrips"),
                "Projectile_SmokeCloud guards null Cantrips for Shadow casters and emits 255 BlindSmoke density");
            string veilSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Verb_VeilOfShadows.cs"));
            Check.Equal(true, veilSrc.Contains("GasType.BlindSmoke, null, 255") && veilSrc.Contains("RefreshPawnInvisibility"),
                "Verb_VeilOfShadows emits 255 BlindSmoke density alongside Fog_Shadows and refreshes invisibility");
        }
        finally
        {
            Current.Game = prevGame;
            TorannMagicDefOf.TM_ShadowCloakHD = prevShadowCloak;
            TorannMagicDefOf.TM_ShadowSlayerCloakHD = prevSlayerCloak;
            TorannMagicDefOf.Fog_Shadows = prevFogShadows;
        }
    }

    private static void MulticlassCircleRitualInsightGemsAscensionCapAndClassicParity(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        using var patch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();

        var oldGame = Current.Game;
        var oldSettings = Settings.Instance;
        bool oldFeature = ClassProgressionFeature.Enabled;
        var oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        var oldDesignations = DefDatabase<DesignationDef>.AllDefsListForReading.ToArray();
        var oldTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        var oldThings = DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
        var oldAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading.Select(a => (a, a.abilityClass, a.shouldInitialize)).ToList();
        var oldCustomClasses = TM_ClassUtility.CustomClasses?.ToList();
        var oldGifted = TorannMagicDefOf.TM_Gifted;
        var oldProdigy = TorannMagicDefOf.PhysicalProdigy;
        var oldRawMagicyte = TorannMagicDefOf.RawMagicyte;

        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo();
            GrimoireProgressionTests.Set(map.info, "sizeInt", new IntVec3(30, 1, 30));
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "MulticlassBookDesignation" });
            map.designationManager = new DesignationManager(map);
            map.listerMergeables = new ListerMergeables(map);
            map.reservationManager = new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            var settings = new Settings();
            Settings.Instance = settings;
            Check.Equal(2, settings.maxClassesPerPawn, "Default maxClassesPerPawn is 2");
            Check.Equal(2, MulticlassSystem.MaxClassesAllowed, "Default MulticlassSystem.MaxClassesAllowed is 2");

            foreach (var (ab, _, _) in oldAbilities)
            {
                ab.abilityClass = typeof(AbilityUser.PawnAbility);
                ab.shouldInitialize = true;
            }
            if (DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_BladePassage") == null)
            {
                var bp = f.AddAbility("TM_BladePassage");
                bp.abilityClass = typeof(AbilityUser.PawnAbility);
                bp.shouldInitialize = true;
            }

            TraitDef EnsureTrait(string name)
            {
                var td = DefDatabase<TraitDef>.GetNamedSilentFail(name);
                if (td == null)
                {
                    td = new TraitDef { defName = name, degreeDatas = [new TraitDegreeData { degree = 0, label = name }] };
                    DefDatabase<TraitDef>.Add(td);
                }
                else if (td.degreeDatas == null || td.degreeDatas.Count == 0)
                {
                    td.degreeDatas = [new TraitDegreeData { degree = 0, label = name }];
                }
                return td;
            }

            EnsureTrait("TM_VocationMage");
            EnsureTrait("TM_VocationWarrior");
            EnsureTrait("TM_VocationWarriorMage");
            TorannMagicDefOf.TM_Gifted = EnsureTrait("TM_Gifted");
            TorannMagicDefOf.PhysicalProdigy = EnsureTrait("PhysicalProdigy");
            TorannMagicDefOf.InnerFire = EnsureTrait("InnerFire");
            TorannMagicDefOf.Chronomancer = EnsureTrait("Chronomancer");
            TorannMagicDefOf.Gladiator = EnsureTrait("Gladiator");
            TorannMagicDefOf.Bladedancer = EnsureTrait("Bladedancer");

            ThingDef RegisterItem(string name, int stackLimit = 75)
            {
                var existing = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                if (existing != null)
                {
                    existing.destroyable = true;
                    existing.stackLimit = stackLimit;
                    return existing;
                }
                var d = MakeBookDef(name);
                d.stackLimit = stackLimit;
                DefDatabase<ThingDef>.Add(d);
                return d;
            }

            var rawMagDef = RegisterItem("RawMagicyte", 500);
            TorannMagicDefOf.RawMagicyte = rawMagDef;
            var gemMagicDef = RegisterItem("GemstoneOfInsight_Magic", 10);
            var gemMightDef = RegisterItem("GemstoneOfInsight_Might", 10);
            var tornFireDef = RegisterItem("Torn_BookOfInnerFire", 10);
            var fullFireDef = RegisterItem("BookOfInnerFire", 10);
            var masterFireDef = RegisterItem("TM_MasterTomeFire", 10);
            var tornChronoDef = RegisterItem("Torn_BookOfChronomancer", 10);
            var fullChronoDef = RegisterItem("BookOfChronomancer", 10);
            var masterChronoDef = RegisterItem("TM_MasterTomeChronomancer", 10);
            var bladeBookDef = RegisterItem("BookOfBladedancer", 10);
            var gladBookDef = RegisterItem("BookOfGladiator", 10);

            var xmlRoot = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml")).Root!;
            ClassDisciplineDef BuildProfileFromXml(string profId, TraitDef trait, string listName, ThingDef fBook, ThingDef aBook, ThingDef mBook)
            {
                var node = xmlRoot.Elements().Single(e => (string?)e.Element("profileId") == profId);
                return new ClassDisciplineDef
                {
                    defName = "MulticlassTest_" + profId.Replace('.', '_'),
                    profileId = profId,
                    label = profId,
                    domain = DisciplineDomain.Magic,
                    legacyTrait = trait,
                    magicPowerList = listName,
                    foundationBook = fBook,
                    adeptBook = aBook,
                    adeptTrialId = node.Element("adeptTrialId")!.Value,
                    masterBook = mBook,
                    masterTrialId = node.Element("masterTrialId")!.Value,
                    spells = node.Element("spells")!.Elements().Select(e => new DisciplineSpell
                    {
                        ability = DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value),
                        stage = Enum.Parse<InitiationStage>(e.Element("stage")!.Value)
                    }).ToList()
                };
            }

            var fireProfile = BuildProfileFromXml("rwom.fire", TorannMagicDefOf.InnerFire, "magicPowerIF", tornFireDef, fullFireDef, masterFireDef);
            var chronoProfile = BuildProfileFromXml("rwom.chronomancer", TorannMagicDefOf.Chronomancer, "magicPowerC", tornChronoDef, fullChronoDef, masterChronoDef);
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(fireProfile);
            DefDatabase<ClassDisciplineDef>.Add(chronoProfile);
            TM_ClassUtility.CustomClasses = [];

            var playerFac = new Faction { def = new FactionDef { isPlayer = true } };
            var circleDef = MakeBookDef("TestMulticlassMagicCircle");
            circleDef.thingClass = typeof(Building_TMMagicCircle);
            var circle = (Building_TMMagicCircle)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMMagicCircle));
            circle.def = circleDef;
            GrimoireProgressionTests.Set(circle, "factionInt", playerFac);
            GrimoireProgressionTests.Set(circle, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(circle, "positionInt", new IntVec3(10, 0, 10));
            GrimoireProgressionTests.Set(circle, "mageList", new List<Pawn>());

            (Pawn pawn, CompAbilityUserMagic magic, CompAbilityUserMight might, CompClassProgression prog) MakeBetaPawn(Vocation voc)
            {
                var p = GrimoireProgressionTests.PawnWithComps(true, true);
                p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "MulticlassCore", hitPoints = 40 } } };
                p.pawn.mindState = new Verse.AI.Pawn_MindState(p.pawn);
                GrimoireProgressionTests.Set(p.pawn, "factionInt", playerFac);
                GrimoireProgressionTests.Set(p.pawn, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(p.pawn, "positionInt", new IntVec3(10, 0, 11));
                p.pawn.inventory = new Pawn_InventoryTracker(p.pawn);
                var prog = new CompClassProgression { parent = p.pawn };
                p.pawn.AllComps.Add(prog);
                Check.Equal(true, prog.BeginNewProgression(voc), "BeginNewProgression " + voc);
                return (p.pawn, p.magic, p.might, prog);
            }

            // =========================================================================
            // 1. Beta Mage + Mage via Magic Circle Ritual, Independent Adept Advancement & 1-Ascension Cap
            // =========================================================================
            ClassProgressionFeature.Enabled = true;
            settings.newProgressionBeta = true;
            settings.maxClassesPerPawn = 2;

            var (mage1, magic1, _, prog1) = MakeBetaPawn(Vocation.Mage);
            var fireBook1 = AddBookToInventory(mage1, tornFireDef, 1);
            Check.Equal(true, ClassInitiation.CompleteBook(mage1, fireBook1), "Enroll Fire Foundation");
            Check.Equal(1, MulticlassSystem.CountOwnedClasses(mage1), "1 owned Beta class initially");

            var chronoBook1 = AddBookToInventory(mage1, tornChronoDef, 1);
            var magStack1 = AddBookToInventory(mage1, rawMagDef, 49);

            // Blocked at Foundation stage (requires Adept)
            Check.Equal(false, MulticlassSystem.MeetsCircleExperienceGate(mage1, out _), "Circle ritual requires Adept stage");
            Check.Equal(false, MulticlassSystem.TryPerformCircleRitual(mage1, circle, chronoBook1, "beta.magic:rwom.chronomancer"),
                "Foundation pawn cannot awaken 2nd class at circle");
            Check.Equal(1, chronoBook1.stackCount, "Book untouched when gate refuses");
            Check.Equal(49, magStack1.stackCount, "Magicyte untouched when gate refuses");

            // Advance Fire to Adept
            var firePath1 = prog1.State.Find("rwom.fire");
            firePath1.RecordCompletedTrial(fireProfile.adeptTrialId);
            Check.Equal(true, prog1.State.TryAdvanceAfterTrial("rwom.fire", InitiationStage.Foundation, fireProfile.adeptTrialId), "Fire advances to Adept");
            Check.Equal(true, MulticlassSystem.MeetsCircleExperienceGate(mage1, out _), "Adept pawn meets circle experience gate");

            // Blocked with 49/50 Raw Magicyte
            Check.Equal(false, MulticlassSystem.TryPerformCircleRitual(mage1, circle, chronoBook1, "beta.magic:rwom.chronomancer"),
                "49 Raw Magicyte is insufficient for 50-cost same-domain ritual");
            Check.Equal(1, chronoBook1.stackCount, "Book untouched on insufficient magicyte");

            // Add 10 more Magicyte (split across 2 inventory stacks: 49 + 10 = 59) -> consumes 1 book + 50 magicyte, leaving 9!
            var magStack2 = AddBookToInventory(mage1, rawMagDef, 10);
            Check.Equal(true, MulticlassSystem.TryPerformCircleRitual(mage1, circle, chronoBook1, "beta.magic:rwom.chronomancer"),
                "Adept Fire Mage awakens Chronomancer via Magic Circle across split Magicyte stacks");
            Check.Equal(true, chronoBook1.Destroyed, "Chronomancer book consumed");
            Check.Equal(9, mage1.inventory.innerContainer.Where(t => t.def == rawMagDef).Sum(t => t.stackCount),
                "Exactly 50 Raw Magicyte consumed across split stacks (59 -> 9)");
            Check.Equal(2, MulticlassSystem.CountOwnedClasses(mage1), "Mage now owns 2 Beta classes");
            Check.NotNull(prog1.State.Find("rwom.chronomancer"), "Chronomancer discipline added");

            // Both spell trees visible in ClassSpellAccess.ClassPowers
            var classPowers1 = ClassSpellAccess.ClassPowers(mage1, magic1.MagicData);
            Check.Equal(true, classPowers1.Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Firebolt)), "Fire spells remain in Grimoire");
            Check.Equal(true, classPowers1.Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Prediction) && p.learned),
                "Chronomancer Foundation spell learned & visible in Grimoire");

            // Secondary Chronomancer advances independently to Adept & Master via books!
            var chronoPath1 = prog1.State.Find("rwom.chronomancer");
            chronoPath1.RecordCompletedTrial(chronoProfile.adeptTrialId);
            var fullChronoBook = AddBookToInventory(mage1, fullChronoDef, 1);
            Check.Equal(true, ClassInitiation.CanUseAdept(mage1, fullChronoBook, out _), "Multi-class Mage can use Adept book for 2nd discipline");
            Check.Equal(true, ClassInitiation.CompleteBook(mage1, fullChronoBook), "Chronomancer advances to Adept via book");
            Check.Equal(InitiationStage.Adept, chronoPath1.Stage, "Chronomancer is now Adept");

            chronoPath1.RecordCompletedTrial(chronoProfile.masterTrialId);
            var masterChronoBook = AddBookToInventory(mage1, masterChronoDef, 1);
            Check.Equal(true, ClassInitiation.CompleteBook(mage1, masterChronoBook), "Chronomancer advances to Master via tome");
            Check.Equal(InitiationStage.Master, chronoPath1.Stage, "Chronomancer is now Master");

            // Advance Fire to Master & Ascended -> enforces 1-Ascension limit across all disciplines!
            firePath1.RecordCompletedTrial(fireProfile.masterTrialId);
            Check.Equal(true, prog1.State.TryAdvanceAfterTrial("rwom.fire", InitiationStage.Adept, fireProfile.masterTrialId), "Fire reaches Master");
            firePath1.RecordCompletedTrial("rwom.fire.ascension");
            Check.Equal(true, prog1.State.TryAdvanceAfterTrial("rwom.fire", InitiationStage.Master, "rwom.fire.ascension"), "Primary Fire ascends");
            Check.Equal(true, prog1.State.HasAscendedDiscipline, "HasAscendedDiscipline is true");

            chronoPath1.RecordCompletedTrial("rwom.chronomancer.ascension");
            Check.Equal(false, prog1.State.TryAdvanceAfterTrial("rwom.chronomancer", InitiationStage.Master, "rwom.chronomancer.ascension"),
                "Secondary Master discipline cannot ascend once 1 discipline is already Ascended");
            Check.Equal(InitiationStage.Master, chronoPath1.Stage, "Secondary discipline stays capped at Master");
            Check.Equal<string?>(null, ClassAscension.CandidateClassId(mage1), "ClassAscension offers no 2nd ascension");

            // =========================================================================
            // 2. Beta Cross-Domain Mage + Warrior via GemstoneOfInsight_Might + BookOfBladedancer & Save/Load
            // =========================================================================
            var (mage2, _, might2, prog2) = MakeBetaPawn(Vocation.Mage);
            Check.Equal(true, ClassInitiation.CompleteBook(mage2, AddBookToInventory(mage2, tornFireDef, 1)), "Enroll Fire Foundation on mage2");

            var sameGem = new ThingWithComps { def = gemMagicDef, stackCount = 1 };
            Check.Equal(false, new CompUseEffect_GemOfInsight { parent = sameGem }.CanBeUsedBy(mage2).Accepted,
                "Existing Mage cannot use GemstoneOfInsight_Magic");

            var mightGem = new ThingWithComps { def = gemMightDef, stackCount = 1 };
            var useMightGem = new CompUseEffect_GemOfInsight { parent = mightGem };
            Check.Equal(true, useMightGem.CanBeUsedBy(mage2).Accepted, "Existing pure Mage CAN use GemstoneOfInsight_Might");
            useMightGem.DoEffect(mage2);
            Check.Equal(true, mightGem.Destroyed, "GemstoneOfInsight_Might consumed");
            Check.Equal(true, mage2.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy), "PhysicalProdigy granted to Mage");

            var bladeBook = AddBookToInventory(mage2, bladeBookDef, 1);
            var learnBlade = new CompUseEffect_LearnMight { parent = bladeBook };
            Check.Equal(true, learnBlade.CanBeUsedBy(mage2).Accepted, "Mage with PhysicalProdigy can read BookOfBladedancer");
            learnBlade.DoEffect(mage2);
            Check.Equal(Vocation.WarriorMage, prog2.State.Vocation, "Vocation upgraded to WarriorMage");
            Check.Equal(false, mage2.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy), "PhysicalProdigy consumed upon learning Bladedancer");
            Check.Equal(true, mage2.story.traits.HasTrait(DefDatabase<TraitDef>.GetNamed("TM_VocationWarriorMage")), "TM_VocationWarriorMage trait synced");
            Check.NotNull(prog2.State.Find("rwom.fire"), "Fire discipline retained");
            Check.NotNull(prog2.State.Find("rwom.bladedancer"), "Bladedancer discipline added");
            Check.Equal(true, might2.MightData.MightPowersB.Any(p => p.learned), "Bladedancer foundation skill learned");

            // At 2/2 cap, 3rd class is refused
            Check.Equal(false, MulticlassSystem.MeetsCircleExperienceGate(mage2, out string capReason) || string.IsNullOrEmpty(capReason),
                "2/2 pawn blocked at maxClassesPerPawn=2");

            // Scribe round-trip preserves WarriorMage + both disciplines
            var savedState = prog2.State;
            string statePath = Path.Combine(f.WorkingDirectory, "multiclass-warriormage.xml");
            try { Scribe.saver.InitSaving(statePath, "test"); Scribe_Deep.Look(ref savedState, "state"); Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); }
            ClassProgressionState? loadedState = null;
            try { Scribe.loader.InitLoading(statePath); Scribe_Deep.Look(ref loadedState, "state"); Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            Check.NotNull(loadedState, "Multi-class state loaded from XML");
            Check.Equal(Vocation.WarriorMage, loadedState!.Vocation, "Saved Vocation.WarriorMage preserved");
            Check.NotNull(loadedState.Find("rwom.fire"), "Saved Fire discipline preserved");
            Check.NotNull(loadedState.Find("rwom.bladedancer"), "Saved Bladedancer discipline preserved");

            // =========================================================================
            // 3. Beta Warrior + Warrior Grimoire Might Aggregation (Gladiator + Bladedancer)
            // =========================================================================
            var (war1, _, warMight1, warProg1) = MakeBetaPawn(Vocation.Warrior);
            var gladBook = AddBookToInventory(war1, gladBookDef, 1);
            new CompUseEffect_LearnMight { parent = gladBook }.DoEffect(war1);
            Check.NotNull(warProg1.State.Find("rwom.gladiator"), "Enroll Gladiator Foundation");
            var gladPath = warProg1.State.Find("rwom.gladiator");
            gladPath.RecordCompletedTrial("rwom.gladiator.relief");
            Check.Equal(true, warProg1.State.TryAdvanceAfterTrial("rwom.gladiator", InitiationStage.Foundation, "rwom.gladiator.relief"),
                "Gladiator reaches Adept");

            AddBookToInventory(war1, rawMagDef, 50);
            var warBladeBook = AddBookToInventory(war1, bladeBookDef, 1);
            Check.Equal(true, MulticlassSystem.TryPerformCircleRitual(war1, circle, warBladeBook, "beta.martial:rwom.bladedancer", 0),
                "Adept Gladiator awakens Bladedancer via Magic Circle");
            warMight1.SetIsMightUser();

            var grimoireWar = (Window_TMGrimoire)RuntimeHelpers.GetUninitializedObject(typeof(Window_TMGrimoire));
            GrimoireProgressionTests.Set(grimoireWar, "pawn", war1);
            GrimoireProgressionTests.Set(grimoireWar, "might", warMight1);
            var mightGroup = (List<MightPower>)typeof(Window_TMGrimoire)
                .GetMethod("GetMightClassGroup", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(grimoireWar, null)!;
            Check.Equal(true, mightGroup.Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)),
                "Grimoire displays Gladiator Sprint");
            Check.Equal(true, mightGroup.Any(p => p.TMabilityDefs.Any(d => d.defName == "TM_BladeFocus")),
                "Grimoire simultaneously displays Bladedancer Blade Focus");

            // =========================================================================
            // 4. Classic Mode Multi-Class (Level 10 Gate, Cross-Domain Cost, Grimoire Group & Reference Parity)
            // =========================================================================
            ClassProgressionFeature.Enabled = false;
            settings.newProgressionBeta = false;
            settings.maxClassesPerPawn = 3;

            var classicBundle = GrimoireProgressionTests.PawnWithComps(true, true);
            var classicPawn = classicBundle.pawn;
            classicPawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ClassicMulticlassCore", hitPoints = 40 } } };
            GrimoireProgressionTests.Set(classicPawn, "factionInt", playerFac);
            GrimoireProgressionTests.Set(classicPawn, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(classicPawn, "positionInt", new IntVec3(10, 0, 11));
            classicPawn.inventory = new Pawn_InventoryTracker(classicPawn);
            classicPawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
            classicBundle.magic.SetIsMagicUser();

            // Single-trait reference parity
            var singleGroup = TM_ClassGroups.GetMagicClassGroup(classicPawn, classicBundle.magic.MagicData);
            Check.Same(classicBundle.magic.MagicData.MagicPowersIF, singleGroup, "Single Classic trait preserves exact list reference");

            // Level 9 refused, Level 10 accepted
            classicBundle.magic.MagicData.MagicUserLevel = 9;
            var classicChronoBook = AddBookToInventory(classicPawn, tornChronoDef, 1);
            AddBookToInventory(classicPawn, rawMagDef, 150);
            Check.Equal(false, MulticlassSystem.TryPerformCircleRitual(classicPawn, circle, classicChronoBook, "classic.trait:Chronomancer"),
                "Classic Level 9 pawn refused by Level 10 gate");

            classicBundle.magic.MagicData.MagicUserLevel = 10;
            Check.Equal(true, MulticlassSystem.TryPerformCircleRitual(classicPawn, circle, classicChronoBook, "classic.trait:Chronomancer"),
                "Classic Level 10 Fire Mage awakens Chronomancer for 50 Raw Magicyte");
            Check.Equal(true, classicPawn.story.traits.HasTrait(TorannMagicDefOf.Chronomancer), "Classic pawn gains Chronomancer trait");
            Check.Equal(100, classicPawn.inventory.innerContainer.Where(t => t.def == rawMagDef).Sum(t => t.stackCount),
                "Same-domain Classic ritual consumed 50 Raw Magicyte (150 -> 100)");

            var multiMagicGroup = TM_ClassGroups.GetMagicClassGroup(classicPawn, classicBundle.magic.MagicData);
            Check.Equal(true, multiMagicGroup.Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Firebolt)), "Classic Grimoire keeps Fire spells");
            Check.Equal(true, multiMagicGroup.Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Prediction)), "Classic Grimoire includes Chronomancer spells");

            // Cross-domain Classic ritual without Insight Gem costs 100 Raw Magicyte
            var classicBladeBook = AddBookToInventory(classicPawn, bladeBookDef, 1);
            Check.Equal(true, MulticlassSystem.TryPerformCircleRitual(classicPawn, circle, classicBladeBook, "classic.trait:Bladedancer"),
                "Classic Mage awakens cross-domain Bladedancer for 100 Raw Magicyte without Insight Gem");
            Check.Equal(true, classicPawn.story.traits.HasTrait(TorannMagicDefOf.Bladedancer), "Classic pawn gains Bladedancer trait");
            Check.Equal(0, classicPawn.inventory.innerContainer.Where(t => t.def == rawMagDef).Sum(t => t.stackCount),
                "Cross-domain Classic ritual without Insight Gem consumed remaining 100 Raw Magicyte");
            Check.Equal(3, MulticlassSystem.CountOwnedClasses(classicPawn), "Classic pawn now owns 3 classes");
        }
        finally
        {
            Current.Game = oldGame;
            Settings.Instance = oldSettings;
            ClassProgressionFeature.Enabled = oldFeature;
            TorannMagicDefOf.TM_Gifted = oldGifted;
            TorannMagicDefOf.PhysicalProdigy = oldProdigy;
            TorannMagicDefOf.RawMagicyte = oldRawMagicyte;
            if (oldCustomClasses != null) TM_ClassUtility.CustomClasses = oldCustomClasses;
            DefDatabase<DesignationDef>.Clear(); foreach (var d in oldDesignations) DefDatabase<DesignationDef>.Add(d);
            DefDatabase<ClassDisciplineDef>.Clear(); foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            DefDatabase<TraitDef>.Clear(); foreach (var d in oldTraits) DefDatabase<TraitDef>.Add(d);
            DefDatabase<ThingDef>.Clear(); foreach (var d in oldThings) DefDatabase<ThingDef>.Add(d);
            foreach (var (ab, cls, init) in oldAbilities) { ab.abilityClass = cls; ab.shouldInitialize = init; }
        }
    }

    private sealed class MockWeaponPolicy : ILoadReferenceable
    {
        public int id;
        public string label = string.Empty;
        public string GetUniqueLoadID() => "MockWeaponPolicy_" + id;
    }

    private sealed class MockAssignLink
    {
        public int zone;
        public Pawn? colonist;
        public int loadoutId;
        public ApparelPolicy? outfit;
    }

    private sealed class MockWeaponPolicyGameComponent : GameComponent
    {
        public List<MockWeaponPolicy> AllPolicies = new();
        public Dictionary<Pawn, MockWeaponPolicy> AssignedByPawn = new();
        public Dictionary<int, MockWeaponPolicy> AssignedByThingId = new();
        public List<MockAssignLink> AssignLinks = new();

        public MockWeaponPolicyGameComponent(Game game) { }
    }

    private sealed class CompMockSidearmWeaponPolicy : ThingComp
    {
        public List<string> rememberedWeapons = new();
        public MockWeaponPolicy? activeWeaponPolicy;
        public int primaryMode;
    }

    private static void UndeadPolicyRetentionApparelModdedWeaponWorkAndDroppedGear(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        var oldUndeadTrait = TorannMagicDefOf.Undead;
        var oldUndeadHd = TorannMagicDefOf.TM_UndeadHD;
        try
        {
            UndeadPolicyRetention.ClearFallbackStore();

            var undeadTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Undead")
                ?? new TraitDef { defName = "Undead", degreeDatas = [new TraitDegreeData { degree = 0, label = "undead" }] };
            TorannMagicDefOf.Undead = undeadTrait;
            var undeadHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_UndeadHD")
                ?? new HediffDef { defName = "TM_UndeadHD", hediffClass = typeof(HediffWithComps) };
            TorannMagicDefOf.TM_UndeadHD = undeadHd;

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.components = new List<GameComponent>();

            var outfitDb = (OutfitDatabase)RuntimeHelpers.GetUninitializedObject(typeof(OutfitDatabase));
            var outfitsList = new List<ApparelPolicy>();
            typeof(OutfitDatabase).GetField("outfits", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(outfitDb, outfitsList);
            var anythingOutfit = new ApparelPolicy(1, "Anything") { filter = new ThingFilter() };
            var undeadDefaultOutfit = new ApparelPolicy(67, "Undead") { filter = new ThingFilter() };
            var customZombieArmor = new ApparelPolicy(3, "Zombie Heavy Armor") { filter = new ThingFilter() };
            outfitsList.AddRange([anythingOutfit, undeadDefaultOutfit, customZombieArmor]);
            Current.Game.outfitDatabase = outfitDb;

            var retentionGc = new GameComponent_UndeadPolicyRetention(Current.Game);
            var modWeaponGc = new MockWeaponPolicyGameComponent(Current.Game);
            var meleePolicy = new MockWeaponPolicy { id = 10, label = "Zombie Breacher Melee" };
            var defaultWeaponPolicy = new MockWeaponPolicy { id = 1, label = "Default Weapons" };
            modWeaponGc.AllPolicies.AddRange([defaultWeaponPolicy, meleePolicy]);
            Current.Game.components.Add(retentionGc);
            Current.Game.components.Add(modWeaponGc);

            var playerFac = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
            var zombie = GrimoireProgressionTests.PawnWithComps(false, false).pawn;
            zombie.thingIDNumber = 7742;
            GrimoireProgressionTests.Set(zombie, "factionInt", playerFac);
            zombie.story.traits.allTraits.Add(new Trait(undeadTrait, 0, false));
            zombie.health.hediffSet.hediffs.Add(new HediffWithComps { pawn = zombie, def = undeadHd });

            zombie.outfits = new Pawn_OutfitTracker(zombie) { CurrentApparelPolicy = customZombieArmor };
            zombie.playerSettings = (Pawn_PlayerSettings)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_PlayerSettings));
            zombie.playerSettings.hostilityResponse = HostilityResponseMode.Ignore;

            // Attach modded ThingComp (SimpleSidearms / CompWeaponPolicy equivalent)
            var modComp = new CompMockSidearmWeaponPolicy
            {
                parent = zombie,
                rememberedWeapons = ["MeleeWeapon_BreachAxe", "Gun_Autopistol"],
                activeWeaponPolicy = meleePolicy,
                primaryMode = 2
            };
            zombie.AllComps.Add(modComp);

            // Register zombie in modded GameComponent dictionaries & BetterPawnControl-style AssignLink list
            modWeaponGc.AssignedByPawn[zombie] = meleePolicy;
            modWeaponGc.AssignedByThingId[zombie.thingIDNumber] = meleePolicy;
            modWeaponGc.AssignLinks.Add(new MockAssignLink { zone = 0, colonist = zombie, loadoutId = 10, outfit = customZombieArmor });

            // 1. Capture pre-death snapshot (runs in Pawn.Kill Prefix Priority.First)
            UndeadPolicyRetention.CapturePreDeath(zombie);

            // 2. Simulate what Pawn.Kill + third-party policy mods do on death:
            //    - Remove zombie from modded weapon/loadout dictionaries & BPC AssignLinks
            //    - Clear modded ThingComp weapon memory / active policy
            //    - Overwrite outfit back to default "Anything" / "Undead" and reset hostilityResponse
            modWeaponGc.AssignedByPawn.Remove(zombie);
            modWeaponGc.AssignedByThingId.Remove(zombie.thingIDNumber);
            modWeaponGc.AssignLinks.RemoveAll(l => l.colonist == zombie);
            modComp.rememberedWeapons.Clear();
            modComp.activeWeaponPolicy = defaultWeaponPolicy;
            modComp.primaryMode = 0;
            zombie.outfits.CurrentApparelPolicy = undeadDefaultOutfit;
            zombie.playerSettings.hostilityResponse = HostilityResponseMode.Attack;

            // 3. Re-animate zombie (Projectile_RaiseUndead -> RestoreOnReanimate)
            UndeadPolicyRetention.RestoreOnReanimate(zombie, alreadyUndead: true);

            Check.Same(customZombieArmor, zombie.outfits.CurrentApparelPolicy,
                "Re-animated zombie retains its custom ApparelPolicy");
            Check.Equal(HostilityResponseMode.Ignore, zombie.playerSettings.hostilityResponse,
                "Re-animated zombie retains its pre-death HostilityResponseMode");
            Check.Equal(true, modWeaponGc.AssignedByPawn.TryGetValue(zombie, out var restoredPawnPol) && ReferenceEquals(restoredPawnPol, meleePolicy),
                "Re-animated zombie restores Pawn-keyed modded WeaponPolicy dictionary entry");
            Check.Equal(true, modWeaponGc.AssignedByThingId.TryGetValue(zombie.thingIDNumber, out var restoredIdPol) && ReferenceEquals(restoredIdPol, meleePolicy),
                "Re-animated zombie restores thingIDNumber-keyed modded WeaponPolicy dictionary entry");
            Check.Equal(1, modWeaponGc.AssignLinks.Count(l => l.colonist == zombie && l.loadoutId == 10 && l.outfit == customZombieArmor),
                "Re-animated zombie restores BetterPawnControl-style AssignLink entry");
            Check.Equal(2, modComp.rememberedWeapons.Count,
                "Re-animated zombie restores modded ThingComp weapon memory list");
            Check.Same(meleePolicy, modComp.activeWeaponPolicy,
                "Re-animated zombie restores modded ThingComp activeWeaponPolicy reference");
            Check.Equal(2, modComp.primaryMode,
                "Re-animated zombie restores modded ThingComp primary weapon mode");

            // 4. Verify post-save/load resolution when transient LiveDict & LiveValue are null (simulating reload while zombie is a corpse!)
            var snap = UndeadPolicyRetention.TryGetSnapshot(zombie)!;
            Check.NotNull(snap, "Snapshot stored in GameComponent_UndeadPolicyRetention");
            foreach (var rec in snap.ModDictRecords)
            {
                rec.LiveDict = null;
                rec.LiveManager = null;
                rec.LiveValue = null;
            }
            foreach (var crec in snap.ModCompRecords)
                crec.LiveFieldSnapshots.Clear();

            modWeaponGc.AssignedByPawn.Remove(zombie);
            modWeaponGc.AssignedByThingId.Remove(zombie.thingIDNumber);
            modComp.activeWeaponPolicy = null;
            zombie.outfits.CurrentApparelPolicy = anythingOutfit;
            snap.SavedOutfit = null; // Force ID/label lookup from OutfitDatabase

            UndeadPolicyRetention.RestoreOnReanimate(zombie, alreadyUndead: true);

            Check.Same(customZombieArmor, zombie.outfits.CurrentApparelPolicy,
                "Post-load re-animation resolves ApparelPolicy from OutfitDatabase by id/label");
            Check.Same(meleePolicy, modWeaponGc.AssignedByPawn[zombie],
                "Post-load re-animation resolves modded WeaponPolicy from manager policy list by uniqueLoadID/id/label");
            Check.Same(meleePolicy, modComp.activeWeaponPolicy,
                "Post-load re-animation resolves modded ThingComp WeaponPolicy by uniqueLoadID/id/label");

            // 5. Also verify explicit 'Anything' (DefaultOutfit) is preserved on an already-undead zombie!
            zombie.outfits.CurrentApparelPolicy = anythingOutfit;
            UndeadPolicyRetention.CapturePreDeath(zombie);
            zombie.outfits.CurrentApparelPolicy = undeadDefaultOutfit;
            UndeadPolicyRetention.RestoreOnReanimate(zombie, alreadyUndead: true);
            Check.Same(anythingOutfit, zombie.outfits.CurrentApparelPolicy,
                "Re-animated zombie explicitly assigned to DefaultOutfit ('Anything') keeps 'Anything'");
        }
        finally
        {
            UndeadPolicyRetention.ClearFallbackStore();
            Current.Game = oldGame;
            TorannMagicDefOf.Undead = oldUndeadTrait;
            TorannMagicDefOf.TM_UndeadHD = oldUndeadHd;
        }
    }

    private static void ClassicIconThemeToggleOverridesAndScribeDefaultNew(RuntimeFixture f)
    {
        var freshSettings = new Settings();
        Check.Equal(false, freshSettings.useClassicAbilityIcons,
            "New (Vanilla + RWoM) ability icons are enabled by default (useClassicAbilityIcons == false)");

        // Verify classic candidate path resolution for standard UI/, FleshDevelopment/, Spells/ repoints, and UI/ repoints
        Check.Equal("UI_Classic/firestorm", TMAbilityIconTheme.ResolveCandidateClassicPath("UI/firestorm"),
            "Standard UI/<name> resolves to UI_Classic/<name>");
        Check.Equal("UI_Classic/FleshDevelopment/01-devour-flesh", TMAbilityIconTheme.ResolveCandidateClassicPath("UI/FleshDevelopment/01-devour-flesh"),
            "FleshDevelopment UI icon resolves to UI_Classic/FleshDevelopment/<name>");
        Check.Equal("Spells/fireball4", TMAbilityIconTheme.ResolveCandidateClassicPath("UI/tm_fireball"),
            "Repointed bespoke Fireball icon restores legacy Spells/fireball4 path");
        Check.Equal("Spells/deathbolt", TMAbilityIconTheme.ResolveCandidateClassicPath("UI/tm_deathbolt"),
            "Repointed bespoke Death Bolt icon restores legacy Spells/deathbolt path");
        Check.Equal("UI_Classic/cleave", TMAbilityIconTheme.ResolveCandidateClassicPath("UI/tm_gladiatorsweep"),
            "Repointed bespoke Gladiator Sweep icon restores legacy UI_Classic/cleave path");

        // Verify UI_Classic directory exists on disk with all 300 extracted original PNGs
        string classicDir = Path.Combine(f.Repository, "v1.7/Textures/UI_Classic");
        Check.Equal(true, Directory.Exists(classicDir), "v1.7/Textures/UI_Classic exists");
        int classicPngCount = Directory.GetFiles(classicDir, "*.png", SearchOption.AllDirectories).Length;
        Check.Equal(true, classicPngCount >= 300, $"v1.7/Textures/UI_Classic contains {classicPngCount} original Old-style PNGs (>= 300)");

        // Verify DisplayOptionsWindow.ApplyDefaultPreset resets useClassicAbilityIcons back to false
        freshSettings.useClassicAbilityIcons = true;
        SettingsHubDrawer.ApplyDefaultPreset(freshSettings);
        Check.Equal(false, freshSettings.useClassicAbilityIcons,
            "Default preset restores New (Vanilla + RWoM) ability icons");
    }

    private static void EightLanguageCompleteXmlAndKeyedParity(RuntimeFixture f)
    {
        string[] allLanguages =
        [
            "English",
            "Russian",
            "ChineseSimplified",
            "Japanese",
            "Spanish",
            "Portuguese",
            "PortugueseBrazilian",
            "Ukrainian"
        ];

        string[] scanRoots =
        [
            Path.Combine(f.Repository, "Languages"),
            Path.Combine(f.Repository, "v1.7/Languages"),
            Path.Combine(f.Repository, "v1.7/Odyssey/Languages"),
            Path.Combine(f.Repository, "v1.7/Biotech/Languages"),
            Path.Combine(f.Repository, "v1.7/Anomaly/Languages"),
            Path.Combine(f.Repository, "TorannMagic.Integrations/v1.7")
        ];

        int totalXmlChecked = 0;
        foreach (string root in scanRoots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (string xmlFile in Directory.GetFiles(root, "*.xml", SearchOption.AllDirectories))
            {
                if (!xmlFile.Replace('\\', '/').Contains("/Languages/")) continue;
                var doc = XDocument.Load(xmlFile);
                Check.Equal("LanguageData", doc.Root!.Name.LocalName, $"Language XML root must be <LanguageData>: {xmlFile}");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var el in doc.Root.Elements())
                {
                    Check.Equal(true, seen.Add(el.Name.LocalName),
                        $"No duplicate XML tag <{el.Name.LocalName}> inside {xmlFile}");
                }
                totalXmlChecked++;
            }
        }
        Check.Equal(true, totalXmlChecked >= 4800, $"Validated {totalXmlChecked} language XML files (>= 4800)");

        HashSet<string> CollectCoreKeyed(string lang)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            string[] dirs =
            [
                Path.Combine(f.Repository, "Languages", lang, "Keyed"),
                Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed"),
                Path.Combine(f.Repository, "v1.7/Odyssey/Languages", lang, "Keyed"),
                Path.Combine(f.Repository, "v1.7/Biotech/Languages", lang, "Keyed"),
                Path.Combine(f.Repository, "v1.7/Anomaly/Languages", lang, "Keyed")
            ];
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string xf in Directory.GetFiles(dir, "*.xml", SearchOption.TopDirectoryOnly))
                {
                    var doc = XDocument.Load(xf);
                    foreach (var el in doc.Root!.Elements())
                        keys.Add(el.Name.LocalName);
                }
            }
            return keys;
        }

        var masterKeys = CollectCoreKeyed("English");
        masterKeys.UnionWith(CollectCoreKeyed("Russian"));
        Check.Equal(true, masterKeys.Count >= 3860, $"Master Keyed set contains {masterKeys.Count} keys (>= 3860)");

        foreach (string lang in allLanguages)
        {
            var langKeys = CollectCoreKeyed(lang);
            var missing = masterKeys.Where(k => !langKeys.Contains(k)).ToList();
            Check.Equal(0, missing.Count,
                $"{lang} has 100% Core/v1.7/DLC Keyed parity (missing: {string.Join(", ", missing.Take(10))})");
        }

        foreach (string compat in new[] { "RoyaltyCompat", "ModernCCCompat" })
        {
            string compatLangRoot = Path.Combine(f.Repository, "TorannMagic.Integrations/v1.7", compat, "Languages");
            var masterCompatKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string refLang in new[] { "English", "Russian" })
            {
                string refDir = Path.Combine(compatLangRoot, refLang, "Keyed");
                if (!Directory.Exists(refDir)) continue;
                foreach (string xf in Directory.GetFiles(refDir, "*.xml"))
                    foreach (var el in XDocument.Load(xf).Root!.Elements())
                        masterCompatKeys.Add(el.Name.LocalName);
            }
            foreach (string lang in allLanguages)
            {
                string dir = Path.Combine(compatLangRoot, lang, "Keyed");
                Check.Equal(true, Directory.Exists(dir), $"{compat} Keyed dir exists for {lang}");
                var lk = new HashSet<string>(StringComparer.Ordinal);
                foreach (string xf in Directory.GetFiles(dir, "*.xml"))
                    foreach (var el in XDocument.Load(xf).Root!.Elements())
                        lk.Add(el.Name.LocalName);
                var missing = masterCompatKeys.Where(k => !lk.Contains(k)).ToList();
                Check.Equal(0, missing.Count,
                    $"{compat} {lang} has 100% Keyed parity (missing: {string.Join(", ", missing.Take(10))})");
            }
        }
    }

    private static void ChronomancerVfxRitualSurgeBioferriteArcanistAndPerspectiveShift(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(DamageDefOf));

        // 1. XML checks: Bioferrite Manaweave batch yield (#6) & Arcanist +10% Psychic Sensitivity (#9)
        var anomalyRecipes = XDocument.Load(Path.Combine(f.Repository, "v1.7/Anomaly/Defs/Recipes_AnomalyArcane.xml"));
        var bioferriteWeave = anomalyRecipes.Root!.Elements("RecipeDef")
            .Single(e => (string?)e.Element("defName") == "TM_Forge_ManaweaveFromBioferrite");
        Check.Equal("40", bioferriteWeave.Element("products")?.Element("TM_Manaweave")?.Value,
            "TM_Forge_ManaweaveFromBioferrite yields 40 TM_Manaweave (+60% batch output vs standard weave)");
        Check.Equal("3600", bioferriteWeave.Element("workAmount")?.Value,
            "TM_Forge_ManaweaveFromBioferrite completes in 3600 work");

        foreach (string relTraitPath in new[] { "v1.7/Defs/TraitDefs/Traits.xml", "v1.6/Defs/TraitDefs/Traits.xml" })
        {
            var traitsDoc = XDocument.Load(Path.Combine(f.Repository, relTraitPath));
            var arcanistNode = traitsDoc.Root!.Elements("TraitDef")
                .Single(e => (string?)e.Element("defName") == "Arcanist");
            string? psychVal = arcanistNode.Descendants("PsychicSensitivity").Single().Value;
            Check.Equal(0.10f, float.Parse(psychVal!, System.Globalization.CultureInfo.InvariantCulture),
                $"{relTraitPath} Arcanist PsychicSensitivity is +0.10 (+10%)");
        }

        // 2. ManaSurge / Natural Planetary Surge open-sky ceiling stays safely below Arcane Overload (2.15f) (#7)
        var solver = new TorannMagic.AetherFlow.ViscousAetherSolver(16, 16, initialDensity: 1.92f)
        {
            EnableNaturalStreamFilaments = true
        };
        for (int i = 0; i < solver.CellCount; i++)
            solver.NaturalResonance[i] = 1.25f;
        for (int step = 0; step < 300; step++)
        {
            solver.StepSimulation(1.92f, new UnityEngine.Vector2(0.45f, 0.15f), -1, 0f, 1.0f);
        }
        float peakSurgeDensity = 0f;
        for (int i = 0; i < solver.CellCount; i++)
        {
            float d = solver.ReadDensity[i];
            if (d > peakSurgeDensity) peakSurgeDensity = d;
        }
        Check.Equal(true, peakSurgeDensity < 2.15f,
            $"ManaSurge open-sky equilibrium peak density ({peakSurgeDensity:F3}) stays safely below 2.15 Arcane Overload threshold");

        // 3. Runtime checks: Chronomancer Prediction/AlterFate (#2), Extinguish/EMP VFX guard (#3),
        //    Ritual Autocast protection (#4), and Perspective Shift compatibility (#8)
        var oldGame = Current.Game;
        var oldState = Current.ProgramState;
        object? oldRoot = typeof(Current).GetField("rootInt", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(null);
        var oldPredHd = TorannMagicDefOf.TM_PredictionHD;
        var oldAlterFate = TorannMagicDefOf.TM_AlterFate;
        var oldGotoCastJob = TorannMagicDefOf.JobDriver_GotoAndCast;
        var oldCastVerbJob = TorannMagicDefOf.TMCastAbilityVerb;
        Settings.Instance ??= new Settings();
        var oldVfxTier = Settings.Instance.vfxQualityTier;
        using var healthPatch = new HealthCheckPatchScope();
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        try
        {
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(game.tickManager, "ticksGameInt", 5000);
            GrimoireProgressionTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            var storyteller = (Storyteller)RuntimeHelpers.GetUninitializedObject(typeof(Storyteller));
            storyteller.incidentQueue = new IncidentQueue();
            GrimoireProgressionTests.Set(game, "storyteller", storyteller);
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.uniqueID = 9301;
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            map.cellIndices = new CellIndices(map);
            map.fogGrid = new FogGrid(map);
            map.gameConditionManager = new GameConditionManager(map);
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            GrimoireProgressionTests.Set(game, "currentMapIndex", (sbyte)0);
            var rootPlay = (Root_Play)RuntimeHelpers.GetUninitializedObject(typeof(Root_Play));
            var uiPlay = (UIRoot_Play)RuntimeHelpers.GetUninitializedObject(typeof(UIRoot_Play));
            uiPlay.mapUI = (MapInterface)RuntimeHelpers.GetUninitializedObject(typeof(MapInterface));
            var headlessSelector = (Selector)RuntimeHelpers.GetUninitializedObject(typeof(Selector));
            GrimoireProgressionTests.Set(headlessSelector, "selected", new List<object>());
            uiPlay.mapUI.selector = headlessSelector;
            uiPlay.mapUI.targeter = new Targeter();
            rootPlay.uiRoot = uiPlay;
            GrimoireProgressionTests.Set(typeof(Current), "rootInt", rootPlay);
            GrimoireProgressionTests.Set(typeof(Current), "rootPlayInt", rootPlay);
            Current.Game = game;
            Current.ProgramState = ProgramState.Playing;

            var playerFaction = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
            var pawnTuple = GrimoireProgressionTests.PawnWithComps(true, false);
            var pawn = pawnTuple.pawn;
            GrimoireProgressionTests.Set(pawn, "factionInt", playerFaction);
            GrimoireProgressionTests.Set(pawn, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(pawn, "positionInt", new IntVec3(10, 0, 10));
            pawn.jobs = new Verse.AI.Pawn_JobTracker(pawn);
            pawn.stances = new Pawn_StanceTracker(pawn);

            // #2: Chronomancer Prediction aura active state vs stale autocast flag + AlterFate ShouldAutocast
            var predHdDef = new HediffDef
            {
                defName = "TM_PredictionHD",
                hediffClass = typeof(HediffWithComps),
                initialSeverity = 0.5f,
                comps = [new HediffCompProperties { compClass = typeof(HediffComp_Prediction) }]
            };
            TorannMagicDefOf.TM_PredictionHD = predHdDef;
            var predAbilDef = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Prediction")
                ?? new TMAbilityDef { defName = "TM_Prediction", label = "prediction", abilityHediff = predHdDef };
            predAbilDef.abilityHediff = predHdDef;

            TorannMagicDefOf.TM_AlterFate ??= DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_AlterFate")
                ?? new TMAbilityDef { defName = "TM_AlterFate", label = "alter fate" };
            var alterFateAbility = (MagicAbility)RuntimeHelpers.GetUninitializedObject(typeof(MagicAbility));
            GrimoireProgressionTests.Set(alterFateAbility, "powerDef", TorannMagicDefOf.TM_AlterFate);
            GrimoireProgressionTests.Set(alterFateAbility, "abilityUser", pawnTuple.magic);
            pawnTuple.magic.AbilityData.Powers.Add(alterFateAbility);

            Check.Equal(false,
                TorannMagic.Hud.TMAbilityBarOverlay.IsSustainedAbilityCurrentlyActive(pawn, predAbilDef, pawnTuple.magic, null, powerFlag: true),
                "spawned Chronomancer without TM_PredictionHD reports Prediction aura OFF even when autocast flag is true");

            Check.Equal(false, Verb_AlterFate.ShouldAutocast(pawn),
                "Alter Fate does not autocast when no threat prediction or harmful condition is active");

            var predHd = (HediffWithComps)HediffMaker.MakeHediff(predHdDef, pawn);
            var predComp = new HediffComp_Prediction { props = new HediffCompProperties { compClass = typeof(HediffComp_Prediction) } };
            predComp.parent = predHd;
            predHd.comps = [predComp];
            pawn.health.hediffSet.hediffs.Add(predHd);

            Check.Equal(true,
                TorannMagic.Hud.TMAbilityBarOverlay.IsSustainedAbilityCurrentlyActive(pawn, predAbilDef, pawnTuple.magic, null, powerFlag: false),
                "spawned Chronomancer with TM_PredictionHD reports Prediction aura ACTIVE");
            Check.Equal(false, Verb_AlterFate.ShouldAutocast(pawn),
                "Alter Fate does not autocast when TM_PredictionHD has no active predicted threat");

            var threatCategory = IncidentCategoryDefOf.ThreatBig ?? new IncidentCategoryDef { defName = "ThreatBig" };
            IncidentCategoryDefOf.ThreatBig ??= threatCategory;
            var raidIncidentDef = new IncidentDef { defName = "RaidEnemyProbe", category = threatCategory };
            var queuedRaid = new QueuedIncident(new FiringIncident(raidIncidentDef, null, new IncidentParms { target = map }), 7500);
            Check.Equal(true, ChronomancerPrediction.TryEnqueue(pawnTuple.magic, storyteller.incidentQueue, queuedRaid),
                "ChronomancerPrediction.TryEnqueue registers owned threat prediction");
            Check.Equal(true, Verb_AlterFate.ShouldAutocast(pawn),
                "Alter Fate autocasts when an owned threat prediction is active on the Chronomancer's map");

            // #4: Ritual / Ceremony attendance blocks undrafted utility autocasts (e.g. Enchanter Transmute)
            var magicCircleJobDef = new JobDef { defName = "TM_MagicCircleRitualProbe" };
            Check.Equal(false, TorannMagic.AutoCast.TM_AutocastCombat.IsParticipatingInRitualOrCeremony(pawn),
                "idle colonist is not marked as attending a ritual");
            pawn.jobs.curJob = new Verse.AI.Job(magicCircleJobDef);
            Check.Equal(true, TorannMagic.AutoCast.TM_AutocastCombat.IsParticipatingInRitualOrCeremony(pawn),
                "colonist performing MagicCircle ritual job is protected from undrafted utility autocast interruption");
            pawn.jobs.curJob = new Verse.AI.Job(new JobDef { defName = "SpectateCeremony" });
            Check.Equal(true, TorannMagic.AutoCast.TM_AutocastCombat.IsParticipatingInRitualOrCeremony(pawn),
                "colonist attending SpectateCeremony is protected from undrafted utility autocast interruption");
            pawn.jobs.curJob = null;

            // #3: Extinguish & EMP VFX guard — non-RWoM explosions by mages emit 0 GPU plumes/ejecta; RWoM Extinguish/EMP emit 0 ejecta
            Settings.Instance.vfxQualityTier = VfxQualityTier.Ultra;
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ClearMapResources(null);
            var plumesField = typeof(TorannMagic.Visuals.TM_GpuSkillVfxDirector).GetField("Plumes", BindingFlags.Static | BindingFlags.NonPublic)!;
            var ejectaField = typeof(TorannMagic.Visuals.TM_GpuSkillVfxDirector).GetField("Ejecta", BindingFlags.Static | BindingFlags.NonPublic)!;
            var plumesList = (System.Collections.ICollection)plumesField.GetValue(null)!;
            var ejectaList = (System.Collections.ICollection)ejectaField.GetValue(null)!;

            var vanillaExtinguishDam = DamageDefOf.Extinguish ?? new DamageDef { defName = "Extinguish" };
            DamageDefOf.Extinguish ??= vanillaExtinguishDam;
            var vanillaEmpDam = DamageDefOf.EMP ?? new DamageDef { defName = "EMP" };
            DamageDefOf.EMP ??= vanillaEmpDam;

            var nonRwomPopper = MakeBookDef("Bullet_FirefoamPopper");
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.NotifyRWoMExplosion(
                map, new IntVec3(8, 0, 8), 5f, vanillaExtinguishDam, pawn, weapon: null, projectile: nonRwomPopper);
            Check.Equal(0, plumesList.Count, "non-RWoM firefoam/extinguish explosion instigated by a mage adds 0 GPU plumes");
            Check.Equal(0, ejectaList.Count, "non-RWoM firefoam/extinguish explosion instigated by a mage adds 0 GPU shard ejecta");

            var rwomExtinguishProj = MakeBookDef("Projectile_Extinguish");
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.NotifyRWoMExplosion(
                map, new IntVec3(12, 0, 12), 4f, vanillaExtinguishDam, pawn, weapon: null, projectile: rwomExtinguishProj);
            Check.Equal(1, plumesList.Count, "RWoM Extinguish emits 1 lightweight GPU ripple ring");
            Check.Equal(0, ejectaList.Count, "RWoM Extinguish emits 0 blinding faceted crystal shard ejecta");

            GrimoireProgressionTests.Set(game.tickManager, "ticksGameInt", 5005);
            var rwomEmpProj = MakeBookDef("Projectile_EMP");
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.NotifyRWoMExplosion(
                map, new IntVec3(14, 0, 14), 4f, vanillaEmpDam, pawn, weapon: null, projectile: rwomEmpProj);
            Check.Equal(2, plumesList.Count, "RWoM EMP emits 1 lightweight GPU ripple ring");
            Check.Equal(0, ejectaList.Count, "RWoM EMP emits 0 blinding faceted crystal shard ejecta");
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ClearMapResources(null);

            // #8: Perspective Shift unselected avatar compatibility
            if (Find.Targeter != null && Find.Selector != null)
            {
                Check.Equal(false, Find.Selector.IsSelected(pawn), "precondition: avatar pawn is not selected in Find.Selector");

                TorannMagic.Compatibility.PerspectiveShiftCompat.TestOverrideAvatarPawn = pawn;
                try
                {
                    Check.Equal(true, TorannMagic.Compatibility.PerspectiveShiftCompat.IsSingleSelectedOrActiveAvatar(pawn),
                        "active Perspective Shift avatar counts as single-selected for RWoM ability hotkeys and loadouts");

                    var dummyVerb = (AbilityUser.Verb_UseAbility)RuntimeHelpers.GetUninitializedObject(typeof(AbilityUser.Verb_UseAbility));
                    dummyVerb.caster = pawn;
                    dummyVerb.verbProps = new AbilityUser.VerbProperties_Ability { verbClass = typeof(AbilityUser.Verb_UseAbility), range = 20f };
                    Find.Targeter.targetingSource = dummyVerb;
                    Find.Targeter.targetingSourceAdditionalPawns = null;
                    TorannMagic.Compatibility.PerspectiveShiftCompat.SetTargeterCaster(Find.Targeter, pawn);

                    TorannMagic.Compatibility.PerspectiveShiftCompat.PrepareTargeterForAvatar(Find.Targeter, pawn, resetNeedsStop: true);
                    Check.NotNull(Find.Targeter.targetingSourceAdditionalPawns,
                        "PrepareTargeterForAvatar initializes targetingSourceAdditionalPawns to prevent RimWorld 1.7 ConfirmStillValid NRE");
                    Check.Equal(false, TorannMagic.Compatibility.PerspectiveShiftCompat.GetTargeterRequiresCastedSelected(Find.Targeter),
                        "PrepareTargeterForAvatar clears requiresCastedSelected for unselected avatar");
                    Check.Equal(true, TorannMagic.Compatibility.PerspectiveShiftCompat.GetTargeterAllowNonSelected(Find.Targeter),
                        "PrepareTargeterForAvatar enables allowNonSelectedTargetingSource for unselected avatar");

                    Check.Equal(false, TorannMagic.Compatibility.PerspectiveShiftCompat.RunConfirmStillValidPrefix(Find.Targeter, pawn),
                        "ConfirmStillValid prefix intercepts Verb_UseAbility for active avatar before AbilityUserMod.ConfirmStillValid");
                    Check.Equal(true, Find.Targeter.IsTargeting,
                        "ConfirmStillValid keeps RWoM Verb_UseAbility targeting active for unselected Perspective Shift avatar");
                }
                finally
                {
                    TorannMagic.Compatibility.PerspectiveShiftCompat.TestOverrideAvatarPawn = null;
                    Find.Targeter.StopTargeting();
                }

                TorannMagicDefOf.TMCastAbilityVerb = new JobDef { defName = "TMCastAbilityVerb" };
                TorannMagicDefOf.JobDriver_GotoAndCast = new JobDef { defName = "JobDriver_GotoAndCast" };
                pawn.jobs.curJob = new Verse.AI.Job(TorannMagicDefOf.TMCastAbilityVerb);
                Check.Equal(true, TorannMagic.Compatibility.PerspectiveShiftCompat.IsPawnPerformingRWoMAbilityCast(pawn),
                    "TMCastAbilityVerb is recognized as an active RWoM ability cast so Perspective Shift hold-to-fire will not cancel it");
                pawn.jobs.curJob = new Verse.AI.Job(TorannMagicDefOf.JobDriver_GotoAndCast);
                Check.Equal(true, TorannMagic.Compatibility.PerspectiveShiftCompat.IsPawnPerformingRWoMAbilityCast(pawn),
                    "JobDriver_GotoAndCast is recognized as an active RWoM ability cast");
                pawn.jobs.curJob = new Verse.AI.Job(new JobDef { defName = "Wait_Combat" });
                Check.Equal(false, TorannMagic.Compatibility.PerspectiveShiftCompat.IsPawnPerformingRWoMAbilityCast(pawn),
                    "Wait_Combat is not misclassified as an RWoM ability cast");
                pawn.jobs.curJob = null;
            }
        }
        finally
        {
            TorannMagic.Compatibility.PerspectiveShiftCompat.TestOverrideAvatarPawn = null;
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ClearMapResources(null);
            Settings.Instance.vfxQualityTier = oldVfxTier;
            TorannMagicDefOf.TM_PredictionHD = oldPredHd;
            TorannMagicDefOf.TM_AlterFate = oldAlterFate;
            TorannMagicDefOf.JobDriver_GotoAndCast = oldGotoCastJob;
            TorannMagicDefOf.TMCastAbilityVerb = oldCastVerbJob;
            typeof(Current).GetField("rootInt", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(null, oldRoot);
            typeof(Current).GetField("rootPlayInt", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.SetValue(null, oldRoot as Root_Play);
            Current.ProgramState = oldState;
            Current.Game = oldGame;
        }
    }

    private static void WikiAetherEngineeringProstheticsReactionsDeviceGuidesCodexAnd8LanguageParity(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefaultLang = LanguageDatabase.defaultLanguage;
        Settings.Instance ??= new Settings();
        bool oldEnableAether = Settings.Instance.enableAetherFlow;

        var addedThingDefs = new List<ThingDef>();
        var defList = DefDatabase<ThingDef>.AllDefsListForReading;
        var defsByName = (Dictionary<string, ThingDef>)typeof(DefDatabase<ThingDef>)
            .GetField("defsByName", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

        string[] aetherStations =
        [
            "TM_AetherReservoir", "TM_AetherPump", "TM_AetherOutlet", "TM_AetherAstrolabe",
            "TM_AetherCrystallizer", "TM_ManaCrucible", "TM_AetherFieldSuppressor", "TM_AetherArcTurret"
        ];

        try
        {
            Current.Game = null;
            foreach (string stationName in aetherStations)
            {
                if (!defsByName.ContainsKey(stationName))
                {
                    var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                    td.defName = stationName;
                    td.label = stationName;
                    td.description = stationName + " station description.";
                    td.category = ThingCategory.Building;
                    td.comps = new List<CompProperties>();
                    DefDatabase<ThingDef>.Add(td);
                    addedThingDefs.Add(td);
                }
            }

            string[] langs =
            [
                "English", "Russian", "Ukrainian", "ChineseSimplified",
                "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian"
            ];

            var tmAsm = typeof(CompAbilityUserMagic).Assembly;
            var builder = tmAsm.GetType("TorannMagic.GrimoireWikiBuilder", throwOnError: true)!;
            var buildMechanics = builder.GetMethod("BuildMechanics", BindingFlags.Static | BindingFlags.NonPublic)!;

            foreach (string lang in langs)
            {
                var loadedLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
                loadedLang.folderName = lang;
                GrimoireProgressionTests.Set(loadedLang, "dataIsLoaded", true);
                GrimoireProgressionTests.Set(loadedLang, "workerInt", new LanguageWorker_English());
                var map = new Dictionary<string, LoadedLanguage.KeyedReplacement>();
                foreach (string keyedFile in Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed"), "*.xml"))
                {
                    foreach (var el in XDocument.Load(keyedFile).Root!.Elements())
                        map[el.Name.LocalName] = new LoadedLanguage.KeyedReplacement { key = el.Name.LocalName, value = el.Value };
                }
                loadedLang.keyedReplacements = map;
                LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = loadedLang;

                var entries = ((System.Collections.IEnumerable)buildMechanics.Invoke(null, [null])!).Cast<object>().ToList();
                object FindMech(string id) => Check.NotNull(
                    entries.FirstOrDefault(e => (string?)e.GetType().GetField("Id")!.GetValue(e) == id),
                    $"[{lang}] Mechanics entry {id} exists");

                var aetherFlow = FindMech("mech:aether_flow");
                var aetherEng = FindMech("mech:aether_engineering");
                var prosthetics = FindMech("mech:arcane_prosthetics");
                var reactions = FindMech("mech:vfx_and_reactions");
                var progression = FindMech("mech:class_progression");

                Check.Equal("aether_flow", (string?)aetherFlow.GetType().GetField("InteractiveWidgetId")!.GetValue(aetherFlow),
                    $"[{lang}] mech:aether_flow binds interactive widget");
                Check.Equal("arcane_prosthetics", (string?)prosthetics.GetType().GetField("InteractiveWidgetId")!.GetValue(prosthetics),
                    $"[{lang}] mech:arcane_prosthetics binds interactive widget");

                foreach (var entry in new[] { aetherFlow, aetherEng, prosthetics, reactions, progression })
                {
                    string title = (string)entry.GetType().GetField("Title")!.GetValue(entry)!;
                    string body = (string)entry.GetType().GetField("Body")!.GetValue(entry)!;
                    Check.Equal(true, !string.IsNullOrWhiteSpace(title) && !title.Contains("TM_Wiki"),
                        $"[{lang}] Title translated cleanly: {title}");
                    Check.Equal(true, body.Length > 80 && !body.Contains("TM_Wiki"),
                        $"[{lang}] Body translated cleanly for {title}");
                }
            }

            // Verify CompMagicGuide attachment & Aether toggle gating
            TorannMagic.Guidance.MagicGuides.AttachDeviceGuides();
            TorannMagic.Guidance.MagicGuides.AttachDeviceGuides();
            foreach (string stationName in aetherStations)
            {
                var def = DefDatabase<ThingDef>.GetNamed(stationName);
                Check.Equal(1, def.comps.Count(c => c.compClass == typeof(TorannMagic.Guidance.CompMagicGuide)),
                    $"CompMagicGuide attached once to {stationName}");
                var dummyThing = new ThingWithComps { def = def };
                string deviceHelp = TorannMagic.Guidance.MagicGuides.DeviceBody(dummyThing);
                Check.Equal(true, deviceHelp.Length > 100 && !deviceHelp.Contains("TM_Wiki"),
                    $"DeviceBody({stationName}) includes localized Aether Engineering help");
            }

            var allResearched = new HashSet<string> { "TM_ManaStorage", "TM_AetherEngineering", "TM_ArcaneProstheticsRD", "TM_SovereignImplantsRD" };
            Settings.Instance.enableAetherFlow = true;
            var unlockedOn = TorannMagic.Guidance.MagicGuides.Unlocked(allResearched.Contains, odyssey: false, vge: false).ToHashSet();
            Check.Equal(true, unlockedOn.Contains("aetherStorage") && unlockedOn.Contains("aetherEngineering")
                && unlockedOn.Contains("arcaneProsthetics") && unlockedOn.Contains("sovereignImplants"),
                "Aether & Prosthetic guidance milestones unlock when enableAetherFlow is true");

            Settings.Instance.enableAetherFlow = false;
            var unlockedOff = TorannMagic.Guidance.MagicGuides.Unlocked(allResearched.Contains, odyssey: false, vge: false).ToHashSet();
            Check.Equal(false, unlockedOff.Contains("aetherStorage") || unlockedOff.Contains("aetherEngineering"),
                "Aether guidance milestones stay suppressed when enableAetherFlow is false");
            Check.Equal(true, unlockedOff.Contains("arcaneProsthetics") && unlockedOff.Contains("sovereignImplants"),
                "Arcane Prosthetics milestones remain unlocked independent of Aether Flow toggle");

            // Verify Codex cards & Russian DefInjected XML
            var codexDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Codex/Defs/RWoM_Codex.xml"));
            var cardDefs = codexDoc.Root!.Elements("ICE.CodexCardDef").ToList();
            var cardNames = cardDefs.Select(c => c.Element("defName")!.Value).ToList();
            Check.Equal(cardNames.Count, cardNames.Distinct().Count(), "All RWoM_Codex ICE.CodexCardDef defNames are unique");
            Check.Equal(true, cardNames.Contains("RWoM_Codex_AetherFlow") && cardNames.Contains("RWoM_Codex_ArcaneImplants"),
                "RWoM_Codex defines AetherFlow and ArcaneImplants cards");

            var allRepoThingDefNames = Directory.GetFiles(Path.Combine(f.Repository, "v1.7/Defs"), "*.xml", SearchOption.AllDirectories)
                .SelectMany(p => XDocument.Load(p).Descendants("ThingDef").Select(x => x.Element("defName")?.Value))
                .Where(n => !string.IsNullOrEmpty(n))
                .ToHashSet()!;
            foreach (string cardId in new[] { "RWoM_Codex_AetherFlow", "RWoM_Codex_ArcaneImplants" })
            {
                var card = cardDefs.Single(c => c.Element("defName")!.Value == cardId);
                string iconDef = card.Element("icon")!.Value;
                Check.Equal(true, allRepoThingDefNames.Contains(iconDef), $"{cardId} icon {iconDef} exists in v1.7/Defs");
                foreach (var li in card.Element("about")!.Elements("li"))
                    Check.Equal(true, allRepoThingDefNames.Contains(li.Value), $"{cardId} about item {li.Value} exists in v1.7/Defs");
            }

            var ruCodexDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Codex/Languages/Russian (Русский)/DefInjected/ICE.CodexCardDef/RWoM_Codex.xml"));
            var ruTags = ruCodexDoc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
            Check.Equal(true, ruTags.Contains("RWoM_Codex_AetherFlow.label") && ruTags.Contains("RWoM_Codex_ArcaneImplants.label"),
                "Russian DefInjected RWoM_Codex translates both new cards");
        }
        finally
        {
            foreach (var td in addedThingDefs)
            {
                defsByName.Remove(td.defName);
                defList.Remove(td);
            }
            Settings.Instance.enableAetherFlow = oldEnableAether;
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefaultLang;
            Current.Game = oldGame;
        }
    }

    private static void PhaseStrikeReachHighlightAndElixirPermanentScarHealing(RuntimeFixture f)
    {
        using var healthScope = new HealthCheckPatchScope();
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        var oldPhase = TorannMagicDefOf.TM_PhaseStrike;
        var oldElixir = TorannMagicDefOf.TM_Elixir;
        var oldElixirHd = TorannMagicDefOf.TM_HerbalElixirHD;
        var oldSettings = Settings.Instance;

        try
        {
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "TestElixirCapacity" });
            Settings.Instance ??= new Settings();
            TorannMagicDefOf.TM_PhaseStrike ??= f.AddAbility("TM_PhaseStrike");
            TorannMagicDefOf.TM_Elixir ??= f.AddAbility("TM_Elixir");

            // 1. Bladedancer Phase Strike: Phased Reach (TM_PhaseStrike_ver) expands live targeting AoE highlight & exact cardinal cells
            var (bladePawn, _, bladeMight) = GrimoireProgressionTests.PawnWithComps(false, true);
            GrimoireProgressionTests.Set(bladeMight, "initializedIsMightUser", true);
            GrimoireProgressionTests.Set(bladeMight, "isMightUser", true);
            var phaseSkillVer = bladeMight.MightData.MightPowerSkill_PhaseStrike.Single(s => s.label == "TM_PhaseStrike_ver");

            var phaseAbility = new MightAbility(bladeMight) { Def = TorannMagicDefOf.TM_PhaseStrike };
            Type phaseVerbType = typeof(MightAbility).Assembly.GetType("TorannMagic.Verb_PhaseStrike", throwOnError: true)!;
            var phaseVerb = (AbilityUser.Verb_UseAbility)Activator.CreateInstance(phaseVerbType)!;
            phaseVerb.caster = bladePawn;
            phaseVerb.Ability = phaseAbility;
            phaseVerb.verbProps = TorannMagicDefOf.TM_PhaseStrike.MainVerb;

            int[] expectedCellCounts = [13, 21, 29, 37];
            for (int lvl = 0; lvl <= 3; lvl++)
            {
                phaseSkillVer.level = lvl;
                float r = phaseVerb.HighlightFieldRadiusAroundTarget(out bool needLoS);
                Check.Equal(false, needLoS, $"Phase Strike AoE highlight ignores LoS at level {lvl}");
                Check.Equal(true, UnityEngine.Mathf.Approximately(r, 2.05f + 0.5f * lvl),
                    $"Phase Strike HighlightFieldRadiusAroundTarget scales with Phased Reach level {lvl}: {r}");

                var cells = GenRadial.RadialCellsAround(IntVec3.Zero, r, true).ToHashSet();
                Check.Equal(expectedCellCounts[lvl], cells.Count, $"Phase Strike AoE cell count at level {lvl}");
            }
            phaseSkillVer.level = 0;
            Check.Equal(true, GenRadial.RadialCellsAround(IntVec3.Zero, phaseVerb.HighlightFieldRadiusAroundTarget(out _), true).Contains(new IntVec3(2, 0, 0)),
                "Base Phase Strike (ver=0) includes exact cardinal distance-2 cell");
            phaseSkillVer.level = 2;
            Check.Equal(true, GenRadial.RadialCellsAround(IntVec3.Zero, phaseVerb.HighlightFieldRadiusAroundTarget(out _), true).Contains(new IntVec3(3, 0, 0)),
                "Level 2 Phase Strike (ver=2) includes exact cardinal distance-3 cell");

            // 2. Apothecary Herbal Elixir: Chemistry Lv 3 heals permanent scars without CollectionModified crash + Autocast patient discovery
            Type elixirCompType = typeof(MightAbility).Assembly.GetType("TorannMagic.HediffComp_HerbalElixir", throwOnError: true)!;
            var elixirHdDef = new HediffDef
            {
                defName = "TestHerbalElixirHD",
                label = "herbal elixir",
                hediffClass = typeof(HediffWithComps),
                maxSeverity = 1.0f,
                initialSeverity = 0.7f,
                comps = [new HediffCompProperties { compClass = elixirCompType }]
            };
            TorannMagicDefOf.TM_HerbalElixirHD = elixirHdDef;

            var (patient, _, _) = GrimoireProgressionTests.PawnWithComps(false, false);
            var part = new BodyPartRecord { def = new BodyPartDef { defName = "Torso", hitPoints = 40 }, coverage = 1f };
            patient.def.race.body = new BodyDef { defName = "TestElixirBody", corePart = part };
            patient.def.race.body.ResolveReferences();
            patient.def.race.baseHealthScale = 1f;

            var freshScratch = new Hediff_Injury
            {
                def = new HediffDef { defName = "TestFreshCut", label = "cut", injuryProps = new InjuryProps(), maxSeverity = 100f },
                pawn = patient,
                Part = part,
                loadID = 91001
            };
            GrimoireProgressionTests.Set(freshScratch, "severityInt", 0.1f);

            var permCompProps = new HediffCompProperties_GetsPermanent { permanentLabel = "old gunshot" };
            var permScar = new Hediff_Injury
            {
                def = new HediffDef
                {
                    defName = "TestGunshotScar",
                    label = "gunshot",
                    injuryProps = new InjuryProps(),
                    maxSeverity = 100f,
                    comps = [permCompProps]
                },
                pawn = patient,
                Part = part,
                loadID = 91002
            };
            var getsPerm = new HediffComp_GetsPermanent { parent = permScar, props = permCompProps, IsPermanent = true };
            permScar.comps = [getsPerm];
            GrimoireProgressionTests.Set(permScar, "severityInt", 5.5f);

            Check.Equal(true, freshScratch.CanHealNaturally(), "fresh scratch can heal naturally");
            Check.Equal(true, permScar.IsPermanent() && !permScar.CanHealNaturally(), "gunshot scar is permanent and cannot heal naturally");

            patient.health.hediffSet.hediffs.Add(freshScratch);
            patient.health.hediffSet.hediffs.Add(permScar);

            // Autocast discovery check before elixir is applied (remove fresh scratch temporarily to test scar-only patient)
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(30, 1, 30) };
            map.mapPawns = new MapPawns(map);
            var faction = new Faction { def = new FactionDef { isPlayer = true } };
            var (apoth, _, _) = GrimoireProgressionTests.PawnWithComps(false, true);
            GrimoireProgressionTests.Set(apoth, "factionInt", faction);
            GrimoireProgressionTests.Set(apoth, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(apoth, "positionInt", new IntVec3(10, 0, 10));
            GrimoireProgressionTests.Set(patient, "factionInt", faction);
            GrimoireProgressionTests.Set(patient, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(patient, "positionInt", new IntVec3(14, 0, 10));
            var oldGame = Current.Game;
            try
            {
                var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
                game.uniqueIDsManager = new UniqueIDsManager();
                GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
                Current.Game = game;
                GrimoireProgressionTests.Set(map.mapPawns, "pawnsSpawned", new List<Pawn> { apoth, patient });

                patient.health.hediffSet.hediffs.Remove(freshScratch);
                Check.Equal<Pawn?>(null, TM_Calc.FindNearbyElixirPatient(apoth, 12, elixirVerLevel: 2),
                    "Elixir autocast ignores scar-only patient below Chemistry Lv 3");
                Check.Same(patient, TM_Calc.FindNearbyElixirPatient(apoth, 12, elixirVerLevel: 3),
                    "Elixir autocast discovers scar-only patient at Chemistry Lv 3");
                patient.health.hediffSet.hediffs.Insert(0, freshScratch);

                var elixirHd = (HediffWithComps)HediffMaker.MakeHediff(elixirHdDef, patient);
                elixirHd.Severity = 1.0f;
                var elixirComp = elixirHd.comps.Single(c => c.GetType() == elixirCompType);
                elixirCompType.GetField("pwrVal")!.SetValue(elixirComp, 3f);
                elixirCompType.GetField("verVal")!.SetValue(elixirComp, 3f);
                patient.health.hediffSet.hediffs.Add(elixirHd);

                Check.Equal<Pawn?>(null, TM_Calc.FindNearbyElixirPatient(apoth, 12, elixirVerLevel: 3),
                    "Elixir autocast skips patient who already has active Herbal Elixir");

                string tipBefore = elixirComp.CompTipStringExtra;
                Check.Equal(true, !string.IsNullOrEmpty(tipBefore) && (tipBefore.Contains("5.5") || tipBefore.Contains("5,5")),
                    $"Herbal Elixir tooltip reports active permanent scar severity: {tipBefore}");

                // Simulate full 24h maxed Elixir decay (200 intervals of 300 ticks)
                var tickAction = elixirCompType.GetMethod("TickAction", BindingFlags.Instance | BindingFlags.Public)!;
                for (int step = 0; step < 200; step++)
                {
                    elixirHd.Severity = UnityEngine.Mathf.Max(0.005f, 1.0f - (step / 200f));
                    tickAction.Invoke(elixirComp, null);
                }

                Check.Equal(true, freshScratch.Severity <= 0f, "fresh wound healed without mutating active foreach");
                Check.Equal(true, permScar.Severity <= 0f, $"5.5 HP permanent scar fully healed over one maxed 24h Elixir (remaining: {permScar.Severity})");
            }
            finally
            {
                Current.Game = oldGame;
            }
        }
        finally
        {
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var c in oldCapacities) DefDatabase<PawnCapacityDef>.Add(c);
            TorannMagicDefOf.TM_PhaseStrike = oldPhase;
            TorannMagicDefOf.TM_Elixir = oldElixir;
            TorannMagicDefOf.TM_HerbalElixirHD = oldElixirHd;
            Settings.Instance = oldSettings;
        }
    }
}
