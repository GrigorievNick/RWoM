using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.ColonyAtlas;
using TorannMagic.Golems;
using TorannMagic.ModOptions;
using Verse;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock1Tests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock1.InfiniteProgressionCorpseChildAndCustomClass", InfiniteProgressionCorpseChildAndCustomClass);
        yield return new("MegaUpdateBlock1.FacelessImitationBroadAndDynamicCoverage", FacelessImitationBroadAndDynamicCoverage);
        yield return new("MegaUpdateBlock1.BuildingsSettingsSoundsAndAnomalyGuards", BuildingsSettingsSoundsAndAnomalyGuards);
        yield return new("MegaUpdateBlock1.IdeologyOdysseyAiAndRoyaltyEvacuationQuest", IdeologyOdysseyAiAndRoyaltyEvacuationQuest);
        yield return new("MegaUpdateBlock1.RoyaltyArchiveMarketOrbitalTraderArrivalNoNullTitleLabel", RoyaltyArchiveMarketOrbitalTraderArrivalNoNullTitleLabel);
        yield return new("MegaUpdateBlock1.MedievalOverhaulBiomesToxwoodPlankWoodGolemUpgrades", MedievalOverhaulBiomesToxwoodPlankWoodGolemUpgrades);
        yield return new("MegaUpdateBlock1.RimLayersCrossFloorShootingTurretSmokeAndCoverCompatibility", RimLayersCrossFloorShootingTurretSmokeAndCoverCompatibility);
        yield return new("MegaUpdateBlock1.TrueLevelsMagicCoolerHeaterAndIndoorAbilitiesStayOnCasterLevel", TrueLevelsMagicCoolerHeaterAndIndoorAbilitiesStayOnCasterLevel);
        yield return new("MegaUpdateBlock1.ComprehensiveZLevelMultiFloorSuiteCompatibility", ComprehensiveZLevelMultiFloorSuiteCompatibility);
        yield return new("MegaUpdateBlock1.AetherPassiveSculptureCeilingOverlayIconContrastAndRebindableHotkeys", AetherPassiveSculptureCeilingOverlayIconContrastAndRebindableHotkeys);
        yield return new("MegaUpdateBlock1.ArcaneWeaknessDaily300BudgetRollingDecayTraitsToggleAnd8Languages", ArcaneWeaknessDaily300BudgetRollingDecayTraitsToggleAnd8Languages);
        yield return new("MegaUpdateBlock1.SupportTetherBeamWallOcclusionAndGrimoireCastHistory8Languages", SupportTetherBeamWallOcclusionAndGrimoireCastHistory8Languages);
    }

    private static T Blank<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static DisciplineProgress MakeDiscipline(string classId, DisciplineDomain domain, InitiationStage stage, bool corpseChild = false)
    {
        var ctor = typeof(DisciplineProgress).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            [typeof(string), typeof(DisciplineDomain), typeof(bool)],
            null)!;
        var dp = (DisciplineProgress)ctor.Invoke([classId, domain, corpseChild]);
        typeof(DisciplineProgress).GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dp, stage);
        return dp;
    }

    private static void InfiniteProgressionCorpseChildAndCustomClass(RuntimeFixture f)
    {
        MethodInfo finished = typeof(InfiniteProgression).GetMethod("Finished", BindingFlags.Static | BindingFlags.NonPublic)!;

        var corpseUntrained = MakeDiscipline("rwom.wanderer", DisciplineDomain.Magic, InitiationStage.Master, corpseChild: true);
        Check.Equal(false, (bool)finished.Invoke(null, [corpseUntrained])!, "untrained Corpse Child does not enter Infinite Progression");

        corpseUntrained.RecordCompletedTrial("rwom.corpsechild.trained");
        Check.Equal(true, (bool)finished.Invoke(null, [corpseUntrained])!, "trained Master Corpse Child unlocks Infinite Progression");

        var customMaster = MakeDiscipline("custom.TM_TestAddonMage", DisciplineDomain.Magic, InitiationStage.Master);
        Check.Equal(false, (bool)finished.Invoke(null, [customMaster])!, "Master custom class has not completed Ascension yet");

        var customAscended = MakeDiscipline("custom.TM_TestAddonMage", DisciplineDomain.Magic, InitiationStage.Ascended);
        Check.Equal(true, (bool)finished.Invoke(null, [customAscended])!, "Ascended custom class unlocks Infinite Progression");
    }

    private static void FacelessImitationBroadAndDynamicCoverage(RuntimeFixture f)
    {
        Type facelessType = typeof(TorannMagicDefOf).Assembly.GetType("TorannMagic.ClassProgression.FacelessImitation", throwOnError: true)!;
        MethodInfo kindMethod = facelessType.GetMethod("Kind", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        string KindOf(TMAbilityDef def) => kindMethod.Invoke(null, [def])!.ToString()!;

        static TMAbilityDef Ability(string name)
        {
            var d = Blank<TMAbilityDef>();
            d.defName = name;
            return d;
        }

        var missile = Ability("TM_MagicMissile");
        var chain = Ability("TM_ChainLightning");
        var headshot = Ability("TM_Headshot");
        var deathBolt = Ability("TM_DeathBolt");
        var regen = Ability("TM_Regeneration");
        var mimic = Ability("TM_Mimic");

        Check.Equal("Force", KindOf(missile), "TM_MagicMissile classified as Force");
        Check.Equal("Storm", KindOf(chain), "TM_ChainLightning classified as Storm");
        Check.Equal("Blade", KindOf(headshot), "TM_Headshot classified as Blade");
        Check.Equal("Force", KindOf(deathBolt), "TM_DeathBolt classified as Force");
        Check.Equal("Remedy", KindOf(regen), "TM_Regeneration classified as Remedy");
        Check.Equal("None", KindOf(mimic), "TM_Mimic remains non-recursive");

        var customProj = Blank<ThingDef>();
        customProj.projectile = Blank<ProjectileProperties>();
        customProj.projectile.damageDef = new DamageDef { defName = "FrostRayCustom" };
        var customAbility = Ability("Kure_CustomFrostBlast");
        customAbility.MainVerb = new VerbProperties_Ability { defaultProjectile = customProj };
        Check.Equal("Frost", KindOf(customAbility), "custom third-party frost projectile classified dynamically");
    }

    private static void BuildingsSettingsSoundsAndAnomalyGuards(RuntimeFixture f)
    {
        // 1. Golem Upgrade/Repair vs production recipes
        var prodRecipe = new RecipeDef { defName = "Make_StoneBlocksAny", workerClass = typeof(RecipeWorker) };
        var upgradeRecipe = new RecipeDef { defName = "TM_Golem_Stone_Armor_I", workerClass = typeof(RecipeWorker) };
        var repairRecipe = new RecipeDef { defName = "TM_StoneGolem_RepairBlock", workerClass = typeof(RecipeWorker) };
        var golemBase = Blank<Building_TMGolemBase>();
        List<TM_GolemUpgrade> golemUpgrades =
        [
            new TM_GolemUpgrade { golemUpgradeDef = new TorannMagic.TMDefs.TM_GolemUpgradeDef { recipe = upgradeRecipe } },
            new TM_GolemUpgrade { golemUpgradeDef = new TorannMagic.TMDefs.TM_GolemUpgradeDef { recipe = repairRecipe } }
        ];
        Check.Equal(false, golemBase.IsUpgradeOrRepairRecipe(prodRecipe, golemUpgrades), "repeatable stonecutting bill does not lock golem dormancy");
        Check.Equal(true, golemBase.IsUpgradeOrRepairRecipe(upgradeRecipe, golemUpgrades), "upgrade bill recognized");
        Check.Equal(true, golemBase.IsUpgradeOrRepairRecipe(repairRecipe, golemUpgrades), "repair bill recognized");

        // 2. Settings ExposeData defaults & golemScreenShake persistence
        var prevInstance = Settings.Instance;
        string settingsXml = Path.Combine(f.WorkingDirectory, "block1-settings-test.xml");
        try
        {
            var toSave = new Settings { golemScreenShake = false };
            try
            {
                Scribe.saver.InitSaving(settingsXml, "settings");
                toSave.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            // Remove paracyteSoftCap and AIMarking from XML to test omitted-element Scribe defaults
            var xdoc = XDocument.Load(settingsXml);
            xdoc.Root!.Element("paracyteSoftCap")?.Remove();
            xdoc.Root!.Element("AIMarking")?.Remove();
            xdoc.Save(settingsXml);

            var loaded = new Settings();
            try
            {
                Scribe.loader.InitLoading(settingsXml);
                loaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.Equal(false, loaded.golemScreenShake, "golemScreenShake persisted across Scribe");
            Check.Equal(50f, loaded.paracyteSoftCap, "missing paracyteSoftCap defaults to 50f instead of 1f");
            Check.Equal(true, loaded.AIMarking, "missing AIMarking defaults to true");
        }
        finally
        {
            Settings.Instance = prevInstance;
        }

        // 3. Safe offset parser (trailing 'f' and comma decimals)
        Check.Equal(true, ChangeOffsetWindow.TryParseOffsetValue("-.025387f", out float parsedReset), "parses trailing f");
        Check.Equal(true, Math.Abs(parsedReset - (-0.025387f)) < 1e-6f, "accurate parsed float");
        Check.Equal(true, ChangeOffsetWindow.TryParseOffsetValue("0,0288", out float parsedComma) && Math.Abs(parsedComma - 0.0288f) < 1e-6f, "parses comma decimal");

        // 4. XML fixes: ManaPotion, DMP, Sniper AntiArmor AI, and Spatial 3D Sounds
        var potionDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/ManaPotion.xml"));
        var tolComp = potionDoc.Descendants("HediffDef")
            .Single(e => e.Element("defName")?.Value == "ManaPotionTolerance")
            .Element("comps")!.Elements("li")
            .Single(e => e.Attribute("Class")?.Value == "HediffCompProperties_DrugEffectFactor");
        Check.Equal("ManaPotion", tolComp.Element("chemical")?.Value, "ManaPotionTolerance points to ManaPotion chemical");

        var storageDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/Building_ManaStorage.xml"));
        var dmp = storageDoc.Descendants("ThingDef").Single(e => e.Element("defName")?.Value == "TM_DimensionalManaPocket");
        Check.Equal("300", dmp.Element("statBases")?.Element("MaxHitPoints")?.Value, "DMP raised to 300 HP");

        var aiMightDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefsAI/AbilityUserAI_TMight.xml"));
        var antiArmor = aiMightDoc.Descendants("AbilityUserAI.AbilityAIDef").Single(e => e.Element("defName")?.Value == "TMagic_AntiArmor");
        Check.Equal("TM_AntiArmor", antiArmor.Element("ability")?.Value, "Sniper AntiArmor AI points to TM_AntiArmor instead of TM_Fireclaw");

        var soundsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/SoundDefs/World_Oneshots_Sounds.xml"));
        var lightningSd = soundsDoc.Descendants("SoundDef").Single(e => e.Element("defName")?.Value == "TM_Lightning");
        Check.Equal("MapOnly", lightningSd.Element("context")?.Value, "TM_Lightning uses MapOnly context");
        var sub = lightningSd.Element("subSounds")!.Element("li")!;
        Check.Equal("False", sub.Element("onCamera")?.Value, "TM_Lightning uses 3D spatial audio (onCamera=False)");
        double pitchMin = double.Parse(sub.Element("pitchRange")!.Element("min")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        double pitchMax = double.Parse(sub.Element("pitchRange")!.Element("max")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Check.Equal(true, pitchMin < pitchMax, "TM_Lightning pitchRange min < max");

        // 5. Anomaly UnnaturalCorpse & true entities blocked in ConsumeCorpse, while Shambler corpses (Humanlike, Animal, Gorehulk) are consumable
        var unnatural = Blank<UnnaturalCorpse>();
        MethodInfo consumable = typeof(TorannMagicDefOf).Assembly.GetType("TorannMagic.Verb_ConsumeCorpse")!
            .GetMethod("Consumable", BindingFlags.Static | BindingFlags.NonPublic)!;
        Check.Equal(false, (bool)consumable.Invoke(null, [unnatural, null])!, "UnnaturalCorpse rejected by Verb_ConsumeCorpse.Consumable");

        FieldInfo anomalyActiveField = typeof(ModsConfig).GetField("anomalyActive", BindingFlags.Static | BindingFlags.NonPublic)!;
        bool savedAnomalyActive = (bool)anomalyActiveField.GetValue(null)!;
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(MutantDefOf));
        HediffDef? savedShamblerCorpseDef = HediffDefOf.ShamblerCorpse;
        MutantDef? savedShamblerMutantDef = MutantDefOf.Shambler;
        MutantDef? savedAwokenMutantDef = MutantDefOf.AwokenCorpse;
        Game? savedGame = Current.Game;
        try
        {
            anomalyActiveField.SetValue(null, true);
            var shamblerCorpseHediffDef = new HediffDef { defName = "ShamblerCorpse", hediffClass = typeof(Hediff) };
            var shamblerMutantDef = new MutantDef { defName = "Shambler", consideredSubhuman = true };
            var awokenMutantDef = new MutantDef { defName = "AwokenCorpse", consideredSubhuman = true };
            HediffDefOf.ShamblerCorpse = shamblerCorpseHediffDef;
            MutantDefOf.Shambler = shamblerMutantDef;
            MutantDefOf.AwokenCorpse = awokenMutantDef;

            var game = Blank<Game>();
            var world = Blank<RimWorld.Planet.World>();
            var fm = new FactionManager();
            var entitiesFaction = new Faction { def = new FactionDef { defName = "Entities" } };
            fm.AllFactionsListForReading.Add(entitiesFaction);
            typeof(FactionManager).GetField("ofEntities", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(fm, entitiesFaction);
            world.factionManager = fm;
            typeof(Game).GetField("worldInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, world);
            Current.Game = game;

            var organicFlesh = new FleshTypeDef { defName = "Normal", isOrganic = true };
            var entityFlesh = new FleshTypeDef { defName = "EntityFlesh", isOrganic = true };
            var mechEntityFlesh = new FleshTypeDef { defName = "EntityMechanical", isOrganic = false };
            var corpseThingDef = Blank<ThingDef>();
            corpseThingDef.defName = "TestAnomalyCorpse";
            corpseThingDef.stackLimit = 1;
            corpseThingDef.category = ThingCategory.Item;

            Corpse WrapDeadPawn(Intelligence intel, FleshTypeDef flesh, MutantDef? mutant = null, HediffDef? extraHediff = null)
            {
                var p = Blank<Pawn>();
                var pDef = Blank<ThingDef>();
                pDef.defName = "TestRace_" + intel + "_" + flesh.defName;
                pDef.stackLimit = 1;
                pDef.comps = [];
                pDef.race = new RaceProperties { intelligence = intel };
                typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pDef.race, flesh);
                p.def = pDef;
                p.kindDef = new PawnKindDef { defName = "TestKind_" + intel, race = pDef };
                p.stackCount = 1;
                p.InitializeComps();
                typeof(Thing).GetField("factionInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p, entitiesFaction);
                var health = Blank<Pawn_HealthTracker>();
                typeof(Pawn_HealthTracker).GetField("pawn", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(health, p);
                typeof(Pawn_HealthTracker).GetField("healthState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(health, PawnHealthState.Dead);
                var hs = Blank<HediffSet>();
                hs.pawn = p;
                hs.hediffs = [];
                if (extraHediff != null)
                    hs.hediffs.Add(new Hediff { def = extraHediff, pawn = p });
                health.hediffSet = hs;
                p.health = health;
                if (mutant != null)
                {
                    var mt = Blank<Pawn_MutantTracker>();
                    typeof(Pawn_MutantTracker).GetField("pawn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(mt, p);
                    typeof(Pawn_MutantTracker).GetField("def", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(mt, mutant);
                    p.mutant = mt;
                }
                return new Corpse { def = corpseThingDef, InnerPawn = p };
            }

            var humanShambler = WrapDeadPawn(Intelligence.Humanlike, organicFlesh, shamblerMutantDef, shamblerCorpseHediffDef);
            Check.Equal(true, humanShambler.InnerPawn.IsShambler && humanShambler.InnerPawn.IsEntity, "Human Shambler in Entities faction has IsShambler && IsEntity");
            Check.Equal(true, (bool)consumable.Invoke(null, [humanShambler, null])!, "Human Shambler corpse accepted by Verb_ConsumeCorpse.Consumable");

            var revertedHumanShambler = WrapDeadPawn(Intelligence.Humanlike, organicFlesh, null, shamblerCorpseHediffDef);
            Check.Equal(true, revertedHumanShambler.InnerPawn.IsShambler && revertedHumanShambler.InnerPawn.IsEntity, "Post-death ShamblerCorpse hediff Shambler has IsShambler && IsEntity");
            Check.Equal(true, (bool)consumable.Invoke(null, [revertedHumanShambler, null])!, "Post-death ShamblerCorpse human corpse accepted by Verb_ConsumeCorpse.Consumable");

            var animalShambler = WrapDeadPawn(Intelligence.Animal, organicFlesh, null, shamblerCorpseHediffDef);
            Check.Equal(true, animalShambler.InnerPawn.IsShambler && animalShambler.InnerPawn.IsEntity, "Animal Shambler in Entities faction has IsShambler && IsEntity");
            Check.Equal(true, (bool)consumable.Invoke(null, [animalShambler, null])!, "Animal Shambler corpse accepted by Verb_ConsumeCorpse.Consumable");

            var gorehulkShambler = WrapDeadPawn(Intelligence.ToolUser, entityFlesh, shamblerMutantDef, shamblerCorpseHediffDef);
            Check.Equal(true, gorehulkShambler.InnerPawn.IsShambler && gorehulkShambler.InnerPawn.IsEntity, "Gorehulk Shambler has IsShambler && IsEntity");
            Check.Equal(true, (bool)consumable.Invoke(null, [gorehulkShambler, null])!, "ShamblerGorehulk corpse accepted by Verb_ConsumeCorpse.Consumable");

            var sightstealer = WrapDeadPawn(Intelligence.ToolUser, entityFlesh);
            Check.Equal(true, sightstealer.InnerPawn.IsEntity && !sightstealer.InnerPawn.IsShambler, "Non-shambler Sightstealer has IsEntity && !IsShambler");
            Check.Equal(false, (bool)consumable.Invoke(null, [sightstealer, null])!, "Non-shambler Sightstealer corpse rejected by Verb_ConsumeCorpse.Consumable");

            var metalhorror = WrapDeadPawn(Intelligence.ToolUser, mechEntityFlesh);
            Check.Equal(false, (bool)consumable.Invoke(null, [metalhorror, null])!, "Mechanical entity corpse rejected by Verb_ConsumeCorpse.Consumable");

            var awokenCorpsePawn = WrapDeadPawn(Intelligence.Humanlike, organicFlesh, awokenMutantDef);
            Check.Equal(false, (bool)consumable.Invoke(null, [awokenCorpsePawn, null])!, "AwokenCorpse mutant rejected by Verb_ConsumeCorpse.Consumable");
        }
        finally
        {
            Current.Game = savedGame;
            HediffDefOf.ShamblerCorpse = savedShamblerCorpseDef;
            MutantDefOf.Shambler = savedShamblerMutantDef;
            MutantDefOf.AwokenCorpse = savedAwokenMutantDef;
            anomalyActiveField.SetValue(null, savedAnomalyActive);
        }
    }

    private static void IdeologyOdysseyAiAndRoyaltyEvacuationQuest(RuntimeFixture f)
    {
        // 1. Ideology MageOpinion XML includes Progression 2.0 vocations & newer classes
        var ideoDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/Ideology/PreceptDefs/TM_Precepts_MageOpinion.xml"));
        var abhorMood = ideoDoc.Descendants("ThoughtDef").Single(e => e.Element("defName")?.Value == "TM_MagesInColony_Abhorrent_Mood");
        var nullTraits = abhorMood.Element("nullifyingTraits")!.Elements("li").Select(e => e.Value).ToHashSet();
        foreach (string expected in new[] { "TM_VocationMage", "TM_VocationWarriorMage", "TM_WeatherMage", "TM_Possessor", "TM_Empath", "TM_Golemancer", "TM_Bard", "Paladin" })
        {
            Check.Equal(true, nullTraits.Contains(expected), "MageOpinion nullifyingTraits contains " + expected);
        }

        // 2. Tree of Knowledge vegetated vs vacuum biome sync
        var treeDef = Blank<ThingDef>();
        treeDef.defName = "TM_TreeOfKnowledge";
        var oakDef = Blank<ThingDef>();
        oakDef.defName = "Plant_TreeOak";
        oakDef.plant = new PlantProperties { treeCategory = TreeCategory.Full };

        var forestBiome = new BiomeDef
        {
            defName = "Modded_LushForest",
            implemented = true,
            canBuildBase = true,
            impassable = false,
            inVacuum = false,
            plantDensity = 0.55f,
            wildPlants = [new BiomePlantRecord { plant = oakDef, commonality = 1f }]
        };
        var spaceBiome = new BiomeDef
        {
            defName = "Modded_OrbitalVacuum",
            implemented = true,
            canBuildBase = true,
            impassable = false,
            inVacuum = true,
            plantDensity = 0.6f,
            wildPlants = [new BiomePlantRecord { plant = oakDef, commonality = 1f }]
        };
        int synced = TM_BiomeAndIdeologyDefSync.SyncVegetatedBiomesForTreeOfKnowledge([forestBiome, spaceBiome], treeDef);
        Check.Equal(1, synced, "only vegetated non-vacuum biome receives TM_TreeOfKnowledge");
        Check.Equal(true, forestBiome.wildPlants.Any(r => r.plant == treeDef), "forest biome contains TM_TreeOfKnowledge");
        Check.Equal(false, spaceBiome.wildPlants.Any(r => r.plant == treeDef), "vacuum biome skipped");

        // 3. Royalty WoundedEvacuationQuest temporary lodger & cleanup fix
        string? royaltyDll = Environment.GetEnvironmentVariable("RWOM_ROYALTY_ADAPTER");
        Check.Equal(true, !string.IsNullOrEmpty(royaltyDll) && File.Exists(royaltyDll), "Royalty adapter built for test suite");
        var royaltyAsm = Assembly.LoadFrom(royaltyDll!);
        var evacPartType = royaltyAsm.GetType("TorannMagic.Royalty.QuestPart_EvacuationGuest", throwOnError: true)!;
        Check.Equal(true, evacPartType.GetField("sponsor") != null, "QuestPart_EvacuationGuest tracks sponsor faction for withdrawal");

        var evacPart = (QuestPart)Activator.CreateInstance(evacPartType)!;
        var dummyGuest = Blank<Pawn>();
        dummyGuest.playerSettings = Blank<Pawn_PlayerSettings>();
        dummyGuest.playerSettings.selfTend = true;
        evacPartType.GetField("guest")!.SetValue(evacPart, dummyGuest);
        evacPartType.GetField("inSignal")!.SetValue(evacPart, "Quest1.Accept");
        evacPart.Notify_QuestSignalReceived(new Signal("Quest1.Accept"));
        Check.Equal(false, dummyGuest.playerSettings.selfTend, "Wounded evacuation guest disables border selfTend on accept");
    }

    private static void RoyaltyArchiveMarketOrbitalTraderArrivalNoNullTitleLabel(RuntimeFixture f)
    {
        string intRoot = IntegrationPackageTests.Root(f);
        string permitStockPath = Path.Combine(intRoot, "v1.7/RoyaltyCompat/Defs/PermitStock.xml");
        Check.Equal(true, File.Exists(permitStockPath), "PermitStock.xml exists in RoyaltyCompat");

        XDocument stockDoc = XDocument.Load(permitStockPath);
        XElement archiveDef = stockDoc.Root!.Elements("TraderKindDef")
            .Single(e => e.Element("defName")?.Value == "TM_Royalty_ArchiveMarket");
        Check.Equal("false", archiveDef.Element("orbital")?.Value,
            "TM_Royalty_ArchiveMarket sets orbital=false so IncidentWorker_OrbitalTraderArrival never polls it");
        Check.Equal(true, archiveDef.Element("permitRequiredForTrading") == null,
            "TM_Royalty_ArchiveMarket omits permitRequiredForTrading (point-bought permits leave TraderKindDef.TitleRequiredToTrade null -> {0_label} error)");

        string? royaltyDll = Environment.GetEnvironmentVariable("RWOM_ROYALTY_ADAPTER");
        Check.Equal(true, !string.IsNullOrEmpty(royaltyDll) && File.Exists(royaltyDll), "Royalty adapter built");
        var royaltyAsm = Assembly.LoadFrom(royaltyDll!);
        Type shipType = royaltyAsm.GetType("TorannMagic.Royalty.ArchiveTradeShip", throwOnError: true)!;

        MethodInfo? canComm = shipType.GetMethod(
            "CanCommunicateWith",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
        Check.NotNull(canComm, "ArchiveTradeShip overrides CanCommunicateWith to enforce permit restriction without vanilla null-title lookup");

        var seersDef = new FactionDef { defName = "Seers", label = "Seers" };
        var seersFac = new Faction { def = seersDef, Name = "Seers" };
        var traderDef = new TraderKindDef { defName = "TM_Royalty_ArchiveMarket", label = "restricted archive market", orbital = false, faction = seersDef };
        var permitDef = new RoyalTitlePermitDef
        {
            defName = "TM_Permit_ArcaneFold_ArchiveMarket",
            label = "open archive market",
            faction = seersDef,
            minTitle = new RoyalTitleDef { defName = "TM_Title_ArcaneFold_8", label = "guardian of the fold", seniority = 700 }
        };
        if (DefDatabase<RoyalTitlePermitDef>.GetNamedSilentFail(permitDef.defName) == null)
            DefDatabase<RoyalTitlePermitDef>.Add(permitDef);

        var ship = (TradeShip)Activator.CreateInstance(shipType)!;
        typeof(TradeShip).GetField("def", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(ship, traderDef);
        typeof(PassingShip).GetField("faction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(ship, seersFac);

        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(SkillDefOf));
        var social = SkillDefOf.Social ?? new SkillDef { defName = "Social", label = "social" };
        SkillDefOf.Social = social;
        var pawn = Blank<Pawn>();
        var skills = Blank<Pawn_SkillTracker>();
        var skillRec = new SkillRecord(pawn, social) { Level = 6 };
        FieldInfo cachedDisField = typeof(SkillRecord).GetField("cachedTotallyDisabled", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo cachedPermField = typeof(SkillRecord).GetField("cachedPermanentlyDisabled", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object boolFalse = Enum.Parse(cachedDisField.FieldType, "False");
        cachedDisField.SetValue(skillRec, boolFalse);
        cachedPermField.SetValue(skillRec, boolFalse);
        typeof(Pawn_SkillTracker).GetField("skills")!.SetValue(skills, new List<SkillRecord> { skillRec });
        pawn.skills = skills;

        AcceptanceReport vanillaTradeReport = FactionUtility.CanTradeWith(pawn, seersFac, traderDef);
        Check.Equal(true, vanillaTradeReport.Accepted, "FactionUtility.CanTradeWith never hits null TitleRequiredToTrade {0_label} error on TM_Royalty_ArchiveMarket");

        AcceptanceReport report = (AcceptanceReport)canComm!.Invoke(ship, [pawn])!;
        Check.Equal(false, report.Accepted, "ArchiveTradeShip.CanCommunicateWith blocks unauthorized pawn");
        Check.Equal(false, string.IsNullOrWhiteSpace(report.Reason), "ArchiveTradeShip rejection provides clean message without 0_label grammar error");
    }

    private static ThingDef MakeHeadlessThingDef(string defName, string label, ThingCategory category = ThingCategory.Item, Type? thingClass = null)
    {
        ThingDef? existing = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (existing != null)
        {
            existing.comps ??= [];
            existing.thingCategories ??= [];
            existing.recipes ??= [];
            existing.statBases ??= [];
            existing.virtualDefs ??= [];
            if (category == ThingCategory.Building && existing.size == default)
                existing.size = IntVec2.One;
            if (thingClass != null && existing.thingClass == null)
                existing.thingClass = thingClass;
            return existing;
        }
        var td = Blank<ThingDef>();
        td.defName = defName;
        td.label = label;
        td.category = category;
        td.thingClass = thingClass ?? typeof(ThingWithComps);
        if (category == ThingCategory.Building)
            td.size = IntVec2.One;
        td.stackLimit = 75;
        td.destroyable = true;
        td.selectable = true;
        td.comps = [];
        td.thingCategories = [];
        td.recipes = [];
        td.statBases = [];
        td.virtualDefs = [];
        DefDatabase<ThingDef>.Add(td);
        return td;
    }

    private static void MedievalOverhaulBiomesToxwoodPlankWoodGolemUpgrades(RuntimeFixture f)
    {
        // 1. XML parity: every WoodLog-consuming Wood Golem, Straw Golem, Mecha-Golem, and Arcane Forge recipe declares fixedIngredientFilter
        string woodGolemXml = Path.Combine(f.Repository, "v1.7/Defs/GolemDefs/Recipes_WoodGolem.xml");
        XDocument wgDoc = XDocument.Load(woodGolemXml);
        foreach (string defName in new[] { "TM_WoodGolem_RepairBlock", "TM_WoodGolem_EnergyRegen", "TM_WoodGolem_LifeStage", "TM_WoodGolem_Skills" })
        {
            XElement recEl = wgDoc.Root!.Elements("RecipeDef").Single(e => e.Element("defName")?.Value == defName);
            XElement? fixedEl = recEl.Element("fixedIngredientFilter");
            Check.NotNull(fixedEl, $"{defName} declares fixedIngredientFilter in XML");
            bool fixedHasWoodLog = fixedEl!.Element("thingDefs")?.Elements("li").Any(li => li.Value == "WoodLog") == true;
            Check.Equal(true, fixedHasWoodLog, $"{defName} fixedIngredientFilter lists WoodLog for Biomes/MO XPath compatibility");
        }

        // 2. Simulate Medieval Overhaul + Biomes! Polluted Lands runtime defs:
        //    BMT_Toxwood mutated into "toxwood plank" (Woody + DankPyon_Wood) and DankPyon_Log_BMT_Toxwood ("toxwood log", DankPyon_RawWood only)
        //    with aliased comps list containing duplicate CompProperties_Forbiddable (exact MO TimberUtility.BasicLogDef behavior).
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(ThingDefOf));
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(StuffCategoryDefOf));
        typeof(GolemComponentOrderPlanner).GetField("cachedWorktableDefs", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);

        StuffCategoryDef woody = StuffCategoryDefOf.Woody ?? DefDatabase<StuffCategoryDef>.GetNamedSilentFail("Woody") ?? new StuffCategoryDef { defName = "Woody", label = "woody" };
        StuffCategoryDefOf.Woody = woody;
        if (DefDatabase<StuffCategoryDef>.GetNamedSilentFail("Woody") == null)
            DefDatabase<StuffCategoryDef>.Add(woody);

        ThingDef woodLog = ThingDefOf.WoodLog ?? MakeHeadlessThingDef("WoodLog", "wood plank");
        woodLog.virtualDefs ??= [];
        woodLog.stuffProps ??= new StuffProperties { categories = [woody] };
        ThingDefOf.WoodLog = woodLog;

        ThingCategoryDef moPlankCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("DankPyon_Wood") ?? Blank<ThingCategoryDef>();
        if (string.IsNullOrEmpty(moPlankCat.defName))
        {
            moPlankCat.defName = "DankPyon_Wood";
            moPlankCat.label = "planks";
            moPlankCat.childCategories = [];
            moPlankCat.childThingDefs = [];
            moPlankCat.childSpecialFilters = [];
            GrimoireProgressionTests.Set(moPlankCat, "allChildThingDefsCached", new HashSet<ThingDef>());
            DefDatabase<ThingCategoryDef>.Add(moPlankCat);
        }

        ThingCategoryDef moRawWoodCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("DankPyon_RawWood") ?? Blank<ThingCategoryDef>();
        if (string.IsNullOrEmpty(moRawWoodCat.defName))
        {
            moRawWoodCat.defName = "DankPyon_RawWood";
            moRawWoodCat.label = "raw wood";
            moRawWoodCat.childCategories = [];
            moRawWoodCat.childThingDefs = [];
            moRawWoodCat.childSpecialFilters = [];
            GrimoireProgressionTests.Set(moRawWoodCat, "allChildThingDefsCached", new HashSet<ThingDef>());
            DefDatabase<ThingCategoryDef>.Add(moRawWoodCat);
        }

        var sharedComps = new List<CompProperties>
        {
            new CompProperties_Forbiddable(),
            new CompProperties_Forbiddable()
        };

        ThingDef toxwoodPlank = MakeHeadlessThingDef("BMT_Toxwood", "toxwood plank");
        toxwoodPlank.thingCategories = [moPlankCat];
        toxwoodPlank.stuffProps = new StuffProperties { categories = [woody] };
        toxwoodPlank.comps = sharedComps;

        ThingDef toxwoodRawLog = MakeHeadlessThingDef("DankPyon_Log_BMT_Toxwood", "toxwood log");
        toxwoodRawLog.thingCategories = [moRawWoodCat];
        toxwoodRawLog.stuffProps = null;
        toxwoodRawLog.butcherProducts = [new ThingDefCountClass(toxwoodPlank, 2)];
        toxwoodRawLog.comps = sharedComps;

        ThingDef rawMagicyte = MakeHeadlessThingDef("TM_TestRawMagicyte_Block1", "raw magicyte");

        // Create a RecipeDef mirroring Biomes! Polluted Lands patching WoodLog -> [WoodLog, BMT_Toxwood] while fixedIngredientFilter was initially empty
        var repairSlotFilter = new ThingFilter();
        repairSlotFilter.SetAllow(woodLog, true);
        repairSlotFilter.SetAllow(toxwoodPlank, true);
        var magicyteSlotFilter = new ThingFilter();
        magicyteSlotFilter.SetAllow(rawMagicyte, true);

        var testWoodGolemRecipe = new RecipeDef
        {
            defName = "TM_WoodGolem_TestToxwoodUpgrade",
            label = "Part restoration",
            ingredients =
            [
                new IngredientCount { filter = repairSlotFilter },
                new IngredientCount { filter = magicyteSlotFilter }
            ],
            fixedIngredientFilter = new ThingFilter(),
            defaultIngredientFilter = new ThingFilter()
        };
        testWoodGolemRecipe.ingredients[0].SetBaseCount(50);
        testWoodGolemRecipe.ingredients[1].SetBaseCount(10);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(testWoodGolemRecipe.defName) == null)
            DefDatabase<RecipeDef>.Add(testWoodGolemRecipe);

        // Before harmonization, IsFixedIngredient is false (2 defs allowed) and empty fixedIngredientFilter rejects BMT_Toxwood!
        Check.Equal(false, testWoodGolemRecipe.ingredients[0].IsFixedIngredient, "2-wood ingredient slot is variable (!IsFixedIngredient)");
        Check.Equal(false, testWoodGolemRecipe.IsIngredient(toxwoodPlank), "Pre-fix empty fixedIngredientFilter blocks BMT_Toxwood");

        GolemRecipeIngredientHarmonizer.SynchronizeAll();

        // Comps un-aliased and duplicate CompForbiddable stripped
        Check.Equal(false, ReferenceEquals(toxwoodPlank.comps, toxwoodRawLog.comps), "Shared MO wood/log comps list un-aliased");
        Check.Equal(1, toxwoodPlank.comps.Count(c => c.compClass == typeof(CompForbiddable)), "Duplicate CompForbiddable removed from BMT_Toxwood");
        Check.Equal(1, toxwoodRawLog.comps.Count(c => c.compClass == typeof(CompForbiddable)), "Duplicate CompForbiddable removed from DankPyon_Log_BMT_Toxwood");

        // Toxwood plank is now accepted by RecipeDef, fixedIngredientFilter, defaultIngredientFilter, and new bills, while raw MO log is excluded
        Check.Equal(true, testWoodGolemRecipe.IsIngredient(toxwoodPlank), "Toxwood plank accepted as valid Wood Golem upgrade ingredient");
        Check.Equal(true, testWoodGolemRecipe.fixedIngredientFilter.Allows(toxwoodPlank), "fixedIngredientFilter allows BMT_Toxwood");
        Check.Equal(true, testWoodGolemRecipe.defaultIngredientFilter.Allows(toxwoodPlank), "defaultIngredientFilter allows BMT_Toxwood");
        Check.Equal(false, testWoodGolemRecipe.IsIngredient(toxwoodRawLog), "Unprocessed MO raw log is not substituted for sawn planks");

        // Real loaded Wood Golem recipes also accept BMT_Toxwood
        foreach (string realName in new[] { "TM_WoodGolem_RepairBlock", "TM_WoodGolem_EnergyRegen", "TM_WoodGolem_LifeStage", "TM_WoodGolem_Skills" })
        {
            RecipeDef? realRec = DefDatabase<RecipeDef>.GetNamedSilentFail(realName);
            if (realRec != null)
            {
                Check.Equal(true, realRec.IsIngredient(toxwoodPlank), $"{realName} accepts BMT_Toxwood plank");
                Check.Equal(true, realRec.fixedIngredientFilter.Allows(toxwoodPlank), $"{realName} fixedIngredientFilter allows BMT_Toxwood");
            }
        }

        // 3. Legacy saved bill with empty ingredientFilter is repaired automatically
        var legacyBill = Blank<Bill_Production>();
        legacyBill.recipe = testWoodGolemRecipe;
        legacyBill.ingredientFilter = new ThingFilter();
        Check.Equal(0, legacyBill.ingredientFilter.AllowedDefCount, "Simulated legacy bill starts with empty ingredientFilter");
        var stack = new BillStack(Blank<Building_TMGolemBase>());
        legacyBill.billStack = stack;
        stack.Bills.Add(legacyBill);
        int repairedBills = GolemRecipeIngredientHarmonizer.RepairExistingWorkstationBills(stack);
        Check.Equal(1, repairedBills, "Legacy Wood Golem bill repaired on PostLoadInit");
        Check.Equal(true, legacyBill.ingredientFilter.Allows(toxwoodPlank), "Repaired Wood Golem bill allows BMT_Toxwood plank");

        // 4. GolemComponentOrderPlanner recognizes Medieval Overhaul's SpecialProductType.Butchery plank-sawing recipe
        ThingDef trestleDef = MakeHeadlessThingDef("DankPyon_Trestle", "sawhorse", ThingCategory.Building, typeof(Building_WorkTable));
        typeof(GolemComponentOrderPlanner).GetField("cachedWorktableDefs", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, null);

        var rawLogFilter = new ThingFilter();
        rawLogFilter.SetAllow(toxwoodRawLog, true);
        var makeTimberRec = DefDatabase<RecipeDef>.GetNamedSilentFail("DankPyon_Make_TimberAny") ?? new RecipeDef
        {
            defName = "DankPyon_Make_TimberAny",
            label = "make timber x2",
            recipeUsers = [trestleDef],
            ingredients = [new IngredientCount { filter = rawLogFilter }],
            fixedIngredientFilter = rawLogFilter,
            specialProducts = [SpecialProductType.Butchery]
        };
        makeTimberRec.ingredients[0].SetBaseCount(1);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(makeTimberRec.defName) == null)
            DefDatabase<RecipeDef>.Add(makeTimberRec);

        RecipeDef? producer = GolemComponentOrderPlanner.FindBestProducerRecipe(
            testWoodGolemRecipe.ingredients[0],
            out ThingDef? benchDef,
            out _);
        Check.Equal("DankPyon_Make_TimberAny", producer?.defName, "GolemComponentOrderPlanner discovers MO DankPyon_Make_TimberAny plank-sawing recipe");
        Check.Equal("DankPyon_Trestle", benchDef?.defName, "GolemComponentOrderPlanner targets MO saw trestle for missing planks");
    }

    private static void RimLayersCrossFloorShootingTurretSmokeAndCoverCompatibility(RuntimeFixture f)
    {
        // 1. TryFindShootLineFromTo_Base_Patch respects upstream RimLayers __runOriginal=false verdicts and shoot lines
        var map = Blank<Map>();
        map.info = new MapInfo();
        typeof(MapInfo).GetField("sizeInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(map.info, new IntVec3(30, 1, 30));
        map.cellIndices = new CellIndices(map);
        map.thingGrid = new ThingGrid(map);
        map.edificeGrid = new EdificeGrid(map);
        map.coverGrid = new CoverGrid(map);
        map.fogGrid = new FogGrid(map);
        map.gasGrid = new GasGrid(map);

        var mapsField = typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Game? prevGame = Current.Game;
        List<Map>? prevMaps = prevGame != null ? ((List<Map>?)mapsField.GetValue(prevGame))?.ToList() : null;
        if (Current.Game == null)
            Current.Game = Blank<Game>();
        mapsField.SetValue(Current.Game, new List<Map> { map });
        try
        {

        var shooter = Blank<Pawn>();
        shooter.def = ThingDefOf.Human ?? MakeHeadlessThingDef("Human", "human", ThingCategory.Pawn, typeof(Pawn));
        GrimoireProgressionTests.Set(shooter, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(shooter, "positionInt", new IntVec3(5, 0, 22));

        var gunVerb = new Verb_LaunchProjectile
        {
            caster = shooter,
            verbProps = new VerbProperties
            {
                verbClass = typeof(Verb_LaunchProjectile),
                range = 28f,
                requireLineOfSight = true,
                isPrimary = true
            }
        };

        IntVec3 floor2Cell = new(5, 0, 22);
        IntVec3 floor1EnemyCell = new(5, 0, 4);
        var upstreamShootLine = new ShootLine(floor2Cell, floor1EnemyCell);

        // Case 1A: Upstream RimLayers blocked shot (__runOriginal = false, __result = false) must NOT be flipped to true!
        bool blockedResult = false;
        ShootLine preservedLine = upstreamShootLine;
        bool runOrig = TorannMagicMod.TryFindShootLineFromTo_Base_Patch.Prefix(
            gunVerb, floor2Cell, new LocalTargetInfo(floor1EnemyCell), ref preservedLine, ref blockedResult, __runOriginal: false);
        Check.Equal(false, runOrig, "TryFindShootLineFromTo_Base_Patch keeps __runOriginal=false");
        Check.Equal(false, blockedResult, "TryFindShootLineFromTo_Base_Patch does not overwrite RimLayers false verdict to true");
        Check.Equal(floor2Cell, preservedLine.Source, "TryFindShootLineFromTo_Base_Patch does not wipe ShootLine.Source to (0,0,0)");

        // Case 1B: Upstream RimLayers clear cross-floor shot (__runOriginal = false, __result = true) preserves 2nd-floor ShootLine.Source!
        bool clearResult = true;
        preservedLine = upstreamShootLine;
        runOrig = TorannMagicMod.TryFindShootLineFromTo_Base_Patch.Prefix(
            gunVerb, floor2Cell, new LocalTargetInfo(floor1EnemyCell), ref preservedLine, ref clearResult, __runOriginal: false);
        Check.Equal(false, runOrig, "TryFindShootLineFromTo_Base_Patch honors upstream skip");
        Check.Equal(true, clearResult, "TryFindShootLineFromTo_Base_Patch preserves clear cross-floor verdict");
        Check.Equal(floor2Cell, preservedLine.Source, "2nd-floor ShootLine.Source preserved for Verb_LaunchProjectile.TryCastShot");
        Check.Equal(floor1EnemyCell, preservedLine.Dest, "1st-floor ShootLine.Dest preserved");

        // 2. 2nd-floor Turret vs 1st-floor Enemy separated by an impassable floor-isolation wall (no smoke/shadow):
        //    IsConcealedFromTurretBySmokeOrShadow must return FALSE so turrets never enter the target-lock beep loop!
        ThingDef wallDef = MakeHeadlessThingDef("TM_TestIsolationBarrier", "isolation barrier", ThingCategory.Building, typeof(Building));
        wallDef.passability = Traversability.Impassable;
        wallDef.fillPercent = 1f;
        wallDef.blockLight = true;
        wallDef.holdsRoof = true;

        for (int x = 0; x < 30; x++)
        {
            var barrier = Blank<Building>();
            barrier.def = wallDef;
            barrier.thingIDNumber = 910000 + x;
            GrimoireProgressionTests.Set(barrier, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(barrier, "positionInt", new IntVec3(x, 0, 12));
            map.thingGrid.Register(barrier);
            map.edificeGrid.Register(barrier);
        }
        Check.Equal(false, GenSight.LineOfSight(floor2Cell, floor1EnemyCell, map, skipFirstCell: true),
            "2D GenSight.LineOfSight is blocked across simulated multi-floor isolation barrier");

        var turret = Blank<Building_TurretGun>();
        ThingDef turretDef = MakeHeadlessThingDef("TM_TestMiniTurret", "mini-turret", ThingCategory.Building, typeof(Building_TurretGun));
        turretDef.building = new BuildingProperties();
        turret.def = turretDef;
        GrimoireProgressionTests.Set(turret, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(turret, "positionInt", floor2Cell);
        GrimoireProgressionTests.Set(turret, "forcedTarget", LocalTargetInfo.Invalid);

        var raider = Blank<Pawn>();
        raider.def = shooter.def;
        raider.health = Blank<Pawn_HealthTracker>();
        GrimoireProgressionTests.Set(raider.health, "healthState", PawnHealthState.Mobile);
        raider.health.hediffSet = Blank<HediffSet>();
        raider.health.hediffSet.hediffs = [];
        GrimoireProgressionTests.Set(raider, "mapIndexOrState", (sbyte)0);
        GrimoireProgressionTests.Set(raider, "positionInt", floor1EnemyCell);

        MethodInfo isConcealed = typeof(TorannMagicMod).GetMethod(
            "IsConcealedFromTurretBySmokeOrShadow",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        Check.Equal(false, (bool)isConcealed.Invoke(null, [turret, new LocalTargetInfo(raider)])!,
            "Cross-floor isolation barrier without BlindSmoke or Fog_Shadows does NOT trigger false smoke concealment");

        LocalTargetInfo lockedTarget = new(raider);
        int warmupTicks = 60;
        TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref lockedTarget, ref warmupTicks);
        Check.Equal(true, lockedTarget.IsValid && lockedTarget.Thing == raider,
            "2nd-floor turret retains cross-floor target lock instead of resetting in a beep loop");
        Check.Equal(60, warmupTicks, "2nd-floor turret warmup continues uninterrupted");

        if (TorannMagicDefOf.Fog_Shadows != null)
        {
            var shadowFog = Blank<Thing>();
            shadowFog.def = TorannMagicDefOf.Fog_Shadows;
            shadowFog.thingIDNumber = 920001;
            GrimoireProgressionTests.Set(shadowFog, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(shadowFog, "positionInt", floor1EnemyCell);
            map.thingGrid.Register(shadowFog);

            Check.Equal(true, (bool)isConcealed.Invoke(null, [turret, new LocalTargetInfo(raider)])!,
                "Real Fog_Shadows on target cell still conceals target from turret");
            TorannMagicMod.TurretGunTick_StealthAndSmoke_Prefix(turret, ref lockedTarget, ref warmupTicks);
            Check.Equal(false, lockedTarget.IsValid, "Turret drops auto-target when real Fog_Shadows conceals target");
            Check.Equal(0, warmupTicks, "Turret warmup resets when real Fog_Shadows conceals target");
        }

        // 3. RimLayersAdapter in TorannMagic.Integrations: embrasure sill height normalization & adjacent cover lean-over
        string? intAsmPath = Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY");
        Check.Equal(true, !string.IsNullOrEmpty(intAsmPath) && File.Exists(intAsmPath), "TorannMagic.Integrations built");
        var intAsm = Assembly.LoadFrom(intAsmPath!);
        Type adapterType = intAsm.GetType("TorannMagic.Integrations.RimLayersAdapter", throwOnError: true)!;

        var embrasure = Blank<Building>();
        ThingDef embDef = MakeHeadlessThingDef("DankPyon_TestEmbrasure", "embrasure", ThingCategory.Building, typeof(Building));
        embDef.passability = Traversability.Impassable;
        embDef.fillPercent = 0.75f;
        embrasure.def = embDef;

        MethodInfo normHeight = adapterType.GetMethod("NormalizeCoverHeight", BindingFlags.Public | BindingFlags.Static)!;
        float normalizedEmbrasureHeight = (float)normHeight.Invoke(null, [embrasure, 2.25f, null])!;
        Check.Equal(1.0f, normalizedEmbrasureHeight, "Embrasure cover height normalized from 2.25m blind wall to 1.0m firing sill");

        var fullWall = Blank<Building>();
        fullWall.def = wallDef;
        float normalizedWallHeight = (float)normHeight.Invoke(null, [fullWall, 3.0f, null])!;
        Check.Equal(3.0f, normalizedWallHeight, "Full-fillage wall retains full 3.0m obstruction height");

        MethodInfo shouldLean = adapterType.GetMethod("ShouldShooterLeanOverAdjacentCover", BindingFlags.Public | BindingFlags.Static)!;
        Check.Equal(true, (bool)shouldLean.Invoke(null, [1, 5, 10, 1, 5, 9, false])!,
            "Colonist on 2nd floor leans over immediately adjacent sandbag/embrasure to aim down at 1st floor");
        Check.Equal(false, (bool)shouldLean.Invoke(null, [1, 5, 10, 1, 5, 8, false])!,
            "Non-adjacent cover 2+ tiles away still obstructs raycast normally");
        Check.Equal(false, (bool)shouldLean.Invoke(null, [0, 5, 4, 1, 5, 9, false])!,
            "Enemy shooting UP from 1st floor still faces 2nd-floor sandbag/embrasure cover protection");
        Check.Equal(false, (bool)shouldLean.Invoke(null, [1, 5, 10, 1, 5, 9, true])!,
            "Adjacent full solid wall still blocks outgoing shots");
        }
        finally
        {
            if (prevGame != null && prevMaps != null)
                mapsField.SetValue(prevGame, prevMaps);
            Current.Game = prevGame;
        }
    }

    private static void TrueLevelsMagicCoolerHeaterAndIndoorAbilitiesStayOnCasterLevel(RuntimeFixture f)
    {
        // 1. Classification contract: Magic Cooler, Magic Heater, local ability carriers, and FlyingObject leaps
        //    bypass TrueLevels's sky-shell redirection & roof breaking, while mortar shells and sky-only orbital strikes do not.
        var coolerProj = Blank<Projectile_Cooler>();
        coolerProj.def = MakeHeadlessThingDef("TM_Test_Projectile_Cooler", "spawn magic cooler");
        coolerProj.def.projectile = Blank<ProjectileProperties>();
        coolerProj.def.projectile.flyOverhead = true;
        Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(coolerProj),
            "Projectile_Cooler bypasses TrueLevels sky-shell top-floor redirection");

        var heaterProj = Blank<Projectile_Heater>();
        heaterProj.def = MakeHeadlessThingDef("TM_Test_Projectile_Heater", "spawn magic heater");
        heaterProj.def.projectile = Blank<ProjectileProperties>();
        heaterProj.def.projectile.flyOverhead = true;
        Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(heaterProj),
            "Projectile_Heater bypasses TrueLevels sky-shell top-floor redirection");

        var powerNodeProj = Blank<Projectile_PowerNode>();
        powerNodeProj.def = MakeHeadlessThingDef("TM_Test_Projectile_PowerNode", "spawn power node");
        Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(powerNodeProj),
            "Projectile_PowerNode bypasses TrueLevels sky-shell redirection");

        var leapProj = Blank<FlyingObject_Leap>();
        leapProj.def = MakeHeadlessThingDef("TM_Test_FlyingObject_Leap", "leap");
        Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(leapProj),
            "FlyingObject_Leap bypasses TrueLevels sky-shell redirection");

        var abilityDefExplosive = Blank<Projectile_Explosive>();
        var abilityProjDef = Blank<ProjectileDef_Ability>();
        abilityProjDef.defName = "TM_Test_AddonAbilityCarrier";
        abilityDefExplosive.def = abilityProjDef;
        Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(abilityDefExplosive),
            "ProjectileDef_Ability carrier using Projectile_Explosive bypasses TrueLevels sky-shell redirection");

        var mortarShell = Blank<Projectile_Explosive>();
        mortarShell.def = MakeHeadlessThingDef("Bullet_Shell_HighExplosive_TLTest", "HE mortar shell");
        Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(mortarShell),
            "Vanilla mortar shell retains TrueLevels rooftop landing");

        var aetherShell = Blank<TorannMagic.AetherFlow.Projectile_AetherShell>();
        aetherShell.def = MakeHeadlessThingDef("TM_Bullet_Shell_WildSurge_TLTest", "aether mortar shell");
        Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(aetherShell),
            "Aether mortar shell retains TrueLevels rooftop landing");

        var orbitalStrike = Blank<Projectile_OrbitalStrike>();
        orbitalStrike.def = MakeHeadlessThingDef("Projectile_OrbitalStrike_TLTest", "orbital strike");
        Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.ShouldBypassSkyShellRedirect(orbitalStrike),
            "Sky-only Projectile_OrbitalStrike retains TrueLevels rooftop landing");

        // 2. MapComponent_AetherFlow dynamic solver resize when TrueLevels grows map.info.Size from SurfaceZ to TotalZ
        var resizeMap = Blank<Map>();
        resizeMap.uniqueID = 774201;
        resizeMap.info = new MapInfo();
        FieldInfo sizeIntField = typeof(MapInfo).GetField("sizeInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        sizeIntField.SetValue(resizeMap.info, new IntVec3(20, 1, 20));
        var aetherComp = new TorannMagic.AetherFlow.MapComponent_AetherFlow(resizeMap);
        Check.Equal(20, aetherComp.Solver.Height, "Initial AetherFlow solver height matches surface Z (20)");
        sizeIntField.SetValue(resizeMap.info, new IntVec3(20, 1, 224));
        Check.Equal(224, aetherComp.Solver.Height, "AetherFlow solver automatically resizes to TrueLevels TotalZ (224)");

        // 3. End-to-end 4-level TrueLevels runtime verification against real TrueLevels.dll + TrueLevels.Helpers.dll if present
        const string tlDir = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\3827919030\1.7\Assemblies";
        string tlHelpersPath = Path.Combine(tlDir, "TrueLevels.Helpers.dll");
        string tlMainPath = Path.Combine(tlDir, "TrueLevels.dll");
        if (!File.Exists(tlHelpersPath) || !File.Exists(tlMainPath))
            return;

        Assembly tlHelpersAsm = Assembly.LoadFrom(tlHelpersPath);
        Assembly tlMainAsm = Assembly.LoadFrom(tlMainPath);

        Type layoutType = tlHelpersAsm.GetType("TrueLevels.Helpers.LevelLayout", throwOnError: true)!;
        Type mapLevelsType = tlMainAsm.GetType("TrueLevels.MapLevels", throwOnError: true)!;
        Type tlDefOfType = tlMainAsm.GetType("TrueLevels.TLDefOf", throwOnError: true)!;
        Type shellsFromAboveType = tlMainAsm.GetType("TrueLevels.ShellsFromAbove", throwOnError: true)!;
        Type topFloorNested = tlMainAsm.GetType("TrueLevels.ShellsFromAbove+AShellIsSentToTheTopFloor", throwOnError: true)!;

        TerrainDef floorTerrain = DefDatabase<TerrainDef>.GetNamedSilentFail("TM_Test_TL_WoodPlankFloor") ?? Blank<TerrainDef>();
        floorTerrain.defName = "TM_Test_TL_WoodPlankFloor";
        TerrainDef openAirTerrain = DefDatabase<TerrainDef>.GetNamedSilentFail("TL_OpenAir") ?? Blank<TerrainDef>();
        openAirTerrain.defName = "TL_OpenAir";
        TerrainDef solidRockTerrain = DefDatabase<TerrainDef>.GetNamedSilentFail("TL_SolidRock") ?? Blank<TerrainDef>();
        solidRockTerrain.defName = "TL_SolidRock";
        TerrainDef voidTerrain = DefDatabase<TerrainDef>.GetNamedSilentFail("TL_Void") ?? Blank<TerrainDef>();
        voidTerrain.defName = "TL_Void";
        TerrainDef ladderTopTerrain = DefDatabase<TerrainDef>.GetNamedSilentFail("TL_LadderTop") ?? Blank<TerrainDef>();
        ladderTopTerrain.defName = "TL_LadderTop";

        RuntimeLog.EnsureHeadlessDefOfInitialized(tlDefOfType);
        tlDefOfType.GetField("TL_OpenAir", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, openAirTerrain);
        tlDefOfType.GetField("TL_SolidRock", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, solidRockTerrain);
        tlDefOfType.GetField("TL_Void", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, voidTerrain);
        tlDefOfType.GetField("TL_LadderTop", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, ladderTopTerrain);

        // 4-level layout: levelsBelow=1 (Level -1), Surface (Level 0), levelsAbove=2 (Level +1, Level +2 = MaxLevel)
        object layout = Activator.CreateInstance(layoutType, [20, 20, 1, 2, 80])!;
        int totalZ = (int)layoutType.GetProperty("TotalZ")!.GetValue(layout)!;
        MethodInfo physicalZ = layoutType.GetMethod("PhysicalZ")!;

        var map = Blank<Map>();
        map.uniqueID = 774202;
        map.info = new MapInfo();
        sizeIntField.SetValue(map.info, new IntVec3(20, 1, totalZ));
        map.cellIndices = new CellIndices(map);
        map.thingGrid = new ThingGrid(map);
        map.edificeGrid = new EdificeGrid(map);
        map.coverGrid = new CoverGrid(map);
        map.fogGrid = new FogGrid(map);
        map.terrainGrid = new TerrainGrid(map);
        var topGrid = map.terrainGrid.topGrid;
        var underGrid = (TerrainDef[]?)typeof(TerrainGrid).GetField("underGrid", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(map.terrainGrid);
        for (int i = 0; i < topGrid.Length; i++)
        {
            topGrid[i] = floorTerrain;
            if (underGrid != null && i < underGrid.Length)
                underGrid[i] = floorTerrain;
        }

        // Attach layout to map.info
        mapLevelsType.GetMethod("Attach", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, [map.info, layout]);

        // Set up an open courtyard column at (x=12, localZ=8): Level +1 and Level +2 are TL_OpenAir, Level 0 is solid floor!
        // Meanwhile at (x=6, localZ=6): ALL levels (-1, 0, +1, +2) have constructed solid floors (multi-story building!).
        int zBasementIndoor = (int)physicalZ.Invoke(layout, [-1, 6])!;
        int zGroundIndoor = (int)physicalZ.Invoke(layout, [0, 6])!;
        int zFloor1Indoor = (int)physicalZ.Invoke(layout, [1, 6])!;
        int zRoof2Indoor = (int)physicalZ.Invoke(layout, [2, 6])!;

        int zGroundCourtyard = (int)physicalZ.Invoke(layout, [0, 8])!;
        int zFloor1CourtyardAir = (int)physicalZ.Invoke(layout, [1, 8])!;
        int zRoof2CourtyardAir = (int)physicalZ.Invoke(layout, [2, 8])!;
        foreach (int cx in new[] { 11, 12 })
        {
            topGrid[map.cellIndices.CellToIndex(new IntVec3(cx, 0, zFloor1CourtyardAir))] = openAirTerrain;
            if (underGrid != null) underGrid[map.cellIndices.CellToIndex(new IntVec3(cx, 0, zFloor1CourtyardAir))] = openAirTerrain;
            topGrid[map.cellIndices.CellToIndex(new IntVec3(cx, 0, zRoof2CourtyardAir))] = openAirTerrain;
            if (underGrid != null) underGrid[map.cellIndices.CellToIndex(new IntVec3(cx, 0, zRoof2CourtyardAir))] = openAirTerrain;
        }

        IntVec3 groundIndoorCell = new(6, 0, zGroundIndoor);
        IntVec3 basementIndoorCell = new(6, 0, zBasementIndoor);
        IntVec3 roof2IndoorCell = new(6, 0, zRoof2Indoor);
        IntVec3 groundCourtyardCell = new(12, 0, zGroundCourtyard);
        IntVec3 floor1CourtyardAirCell = new(12, 0, zFloor1CourtyardAir);
        IntVec3 floor1BalconyCell = new(10, 0, (int)physicalZ.Invoke(layout, [1, 8])!);

        // Confirm raw TrueLevels LandingCell sends (6, localZ=6) on Level 0 all the way up to Level +2 (MaxLevel)!
        MethodInfo landingCellMethod = shellsFromAboveType.GetMethod("LandingCell", BindingFlags.Public | BindingFlags.Static)!;
        IntVec3 rawLanding = (IntVec3)landingCellMethod.Invoke(null, [map, groundIndoorCell])!;
        Check.Equal(roof2IndoorCell, rawLanding, "Raw TrueLevels ShellsFromAbove.LandingCell jumps from Level 0 to MaxLevel (+2)");

        // Bind TrueLevelsCompat against the loaded TrueLevels assembly & apply Harmony guards
        var mapsField = typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Game? prevGame = Current.Game;
        List<Map>? prevMaps = prevGame != null ? ((List<Map>?)mapsField.GetValue(prevGame))?.ToList() : null;
        if (Current.Game == null)
            Current.Game = Blank<Game>();
        mapsField.SetValue(Current.Game, new List<Map> { map });

        MethodInfo tlTopFloorPrefix = topFloorNested.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!;

        try
        {
            TorannMagic.Compatibility.TrueLevelsCompat.RefreshBindingsAndPatch();
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsAvailable, "TrueLevelsCompat binds cleanly to TrueLevels 1.7");
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.PatchesApplied, "TrueLevelsCompat applies Harmony guards");

            // Test A: Magic Cooler cast by mage on Ground (Level 0) stays on Level 0 instead of jumping to Level +2!
            GrimoireProgressionTests.Set(coolerProj, "mapIndexOrState", (sbyte)0);
            var coolerOrigin = new UnityEngine.Vector3(5.5f, 0f, zGroundIndoor + 0.5f);
            var coolerUsedTarget = new LocalTargetInfo(groundIndoorCell);
            object[] coolerArgs = [coolerProj, coolerOrigin, coolerUsedTarget];
            tlTopFloorPrefix.Invoke(null, coolerArgs);
            Check.Equal(groundIndoorCell, ((LocalTargetInfo)coolerArgs[2]).Cell,
                "Magic Cooler cast on Ground (Level 0) stays on Level 0 instead of jumping to MaxLevel (+2)");

            // Test B: Magic Heater cast by mage in Basement (Level -1) stays in Basement (Level -1)!
            GrimoireProgressionTests.Set(heaterProj, "mapIndexOrState", (sbyte)0);
            var heaterOrigin = new UnityEngine.Vector3(5.5f, 0f, zBasementIndoor + 0.5f);
            var heaterUsedTarget = new LocalTargetInfo(basementIndoorCell);
            object[] heaterArgs = [heaterProj, heaterOrigin, heaterUsedTarget];
            tlTopFloorPrefix.Invoke(null, heaterArgs);
            Check.Equal(basementIndoorCell, ((LocalTargetInfo)heaterArgs[2]).Cell,
                "Magic Heater cast in Basement (Level -1) stays on Level -1 instead of jumping to MaxLevel (+2)");

            // Test C: Genuine mortar shell STILL redirects to MaxLevel (+2) via TrueLevels ShellsFromAbove!
            mortarShell.def.projectile = Blank<ProjectileProperties>();
            mortarShell.def.projectile.flyOverhead = true;
            GrimoireProgressionTests.Set(mortarShell, "mapIndexOrState", (sbyte)0);
            var shellOrigin = new UnityEngine.Vector3(2.5f, 0f, zGroundIndoor + 0.5f);
            var shellUsedTarget = new LocalTargetInfo(groundIndoorCell);
            object[] shellArgs = [mortarShell, shellOrigin, shellUsedTarget];
            tlTopFloorPrefix.Invoke(null, shellArgs);
            Check.Equal(roof2IndoorCell, ((LocalTargetInfo)shellArgs[2]).Cell,
                "Genuine mortar shell still lands on MaxLevel (+2) roof in TrueLevels");

            // Test D: Clicking TL_OpenAir while camera views Level +1 over an outdoor courtyard resolves down to Level 0 ground!
            LocalTargetInfo resolvedCourtyard = TorannMagic.Compatibility.TrueLevelsCompat.ResolveLocationThroughOpenAir(
                map, new LocalTargetInfo(floor1CourtyardAirCell));
            Check.Equal(groundCourtyardCell, resolvedCourtyard.Cell,
                "Clicking through TL_OpenAir resolves location target onto the visible ground floor below");

            // Test E: Cross-level balcony cast (Level +1 balcony -> Level 0 courtyard through TL_OpenAir) vs enclosed ceiling block
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.CanReachRange(
                map, floor1BalconyCell, groundCourtyardCell, maxRange: 20f, verbChecksLoSSeparately: false),
                "Mage on Level +1 balcony can target visible Level 0 courtyard through TL_OpenAir within plan range");
            Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.CanReachRange(
                map, new IntVec3(6, 0, zFloor1Indoor), groundIndoorCell, maxRange: 20f, verbChecksLoSSeparately: false),
                "No-LoS spells do not penetrate solid enclosed floor slabs between levels without stairs approach");

            // Test F: Disallowed deploy cells (TL_OpenAir, gutter rows) are rejected for structure placement
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(map, floor1CourtyardAirCell),
                "Magic Cooler / Heater cannot deploy onto TL_OpenAir");
            Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(map, groundIndoorCell),
                "Magic Cooler / Heater deploys normally onto solid floor on mage's level");
            int gutterZ = (int)layoutType.GetProperty("SurfaceZ")!.GetValue(layout)! + 5;
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(map, new IntVec3(6, 0, gutterZ)),
                "Between-level gutter cells are rejected for structure deployment");

            // Test G: ShellsBreakRoofs.AShellBreaksTheRoofItLandsOn.Prefix is skipped for Magic Cooler & Heater so indoor ceilings never collapse
            map.roofGrid = new RoofGrid(map);
            var thinRoof = new RoofDef { defName = "TM_Test_TL_SlabRoof", isThickRoof = false };
            var rawRoofs = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map.roofGrid)!;
            rawRoofs[map.cellIndices.CellToIndex(groundIndoorCell)] = thinRoof;
            GrimoireProgressionTests.Set(coolerProj, "positionInt", groundIndoorCell);
            Type breakRoofNested = tlMainAsm.GetType("TrueLevels.ShellsBreakRoofs+AShellBreaksTheRoofItLandsOn", throwOnError: true)!;
            MethodInfo tlBreakRoofPrefix = breakRoofNested.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!;
            tlBreakRoofPrefix.Invoke(null, [coolerProj]);
            Check.Equal(thinRoof, map.roofGrid.RoofAt(groundIndoorCell),
                "Indoor Magic Cooler impact does not collapse upper-floor slab/roof in TrueLevels");
        }
        finally
        {
            if (prevGame != null && prevMaps != null)
                mapsField.SetValue(prevGame, prevMaps);
            Current.Game = prevGame;
        }
    }

    private static void ComprehensiveZLevelMultiFloorSuiteCompatibility(RuntimeFixture f)
    {
        // 1. Multi-Map & Single-Map Open-Air / Void Terrain Deployment Guards across all 7 Z-level mods
        FieldInfo sizeIntField = typeof(MapInfo).GetField("sizeInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var voidCheckMap = Blank<Map>();
        voidCheckMap.uniqueID = 774210;
        voidCheckMap.info = new MapInfo();
        sizeIntField.SetValue(voidCheckMap.info, new IntVec3(12, 1, 12));
        voidCheckMap.cellIndices = new CellIndices(voidCheckMap);
        voidCheckMap.terrainGrid = new TerrainGrid(voidCheckMap);

        var floorDef = Blank<TerrainDef>();
        floorDef.defName = "TM_Test_SolidStoneTile";
        for (int i = 0; i < voidCheckMap.terrainGrid.topGrid.Length; i++)
            voidCheckMap.terrainGrid.topGrid[i] = floorDef;

        Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(voidCheckMap, new IntVec3(5, 0, 5)),
            "Solid floor cell permits Magic Cooler / Heater / Turret deployment");

        foreach (string voidName in new[]
        {
            "TL_OpenAir", "TL_Void", "TL_SolidRock",
            "RL_OpenAir", "RL_SpaceAir", "RL_Isolation",
            "ZL_OpenAir",
            "AB_OpenAir", "AB_WallTop",
            "MF_TransparentFoundation",
            "ZL_OutsideTerrain", "ZL_OutsideTerrainTwo"
        })
        {
            var vd = Blank<TerrainDef>();
            vd.defName = voidName;
            voidCheckMap.terrainGrid.topGrid[voidCheckMap.cellIndices.CellToIndex(new IntVec3(5, 0, 5))] = vd;
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(voidCheckMap, new IntVec3(5, 0, 5)),
                $"Void / open-air terrain {voidName} is rejected for structure & blink deployment");
        }

        // AB_MountainTop is Standable + buildable per As above, So below II AB_Terrain.xml
        {
            var mt = Blank<TerrainDef>();
            mt.defName = "AB_MountainTop";
            voidCheckMap.terrainGrid.topGrid[voidCheckMap.cellIndices.CellToIndex(new IntVec3(5, 0, 5))] = mt;
            Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(voidCheckMap, new IntVec3(5, 0, 5)),
                "As above, So below II AB_MountainTop is walkable and permits structure & blink deployment");
        }

        // Common test spell carriers & verbs (use Blank<T>() in headless mode to avoid BuildableDef..ctor -> BaseContent..cctor)
        var coolerDef = Blank<ProjectileDef_Ability>();
        coolerDef.defName = "Projectile_Cooler";
        coolerDef.thingClass = typeof(Projectile_Cooler);
        coolerDef.projectile = Blank<ProjectileProperties>();
        coolerDef.projectile.flyOverhead = true;

        var fireballDef = Blank<ProjectileDef_Ability>();
        fireballDef.defName = "Projectile_Fireball";
        fireballDef.thingClass = typeof(Projectile_Fireball);
        fireballDef.projectile = Blank<ProjectileProperties>();
        fireballDef.projectile.flyOverhead = true;

        var mortarDef = Blank<ThingDef>();
        mortarDef.defName = "Bullet_Shell_HighExplosive";
        mortarDef.thingClass = typeof(Projectile_Explosive);
        mortarDef.projectile = Blank<ProjectileProperties>();
        mortarDef.projectile.flyOverhead = true;

        var spellVerb = Blank<Verb_SB>();
        spellVerb.verbProps = new VerbProperties
        {
            defaultProjectile = fireballDef,
            requireLineOfSight = true,
            range = 28f
        };

        var noLosSpellVerb = Blank<Verb_UseAbility>();
        noLosSpellVerb.verbProps = new VerbProperties
        {
            defaultProjectile = coolerDef,
            requireLineOfSight = false,
            range = 20f
        };

        string workshopRoot = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\294100";
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(RimWorld.Skyfaller).TypeHandle);
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(RimWorld.SkyfallerDrawPosUtility).TypeHandle);
        RuntimeLog.Clear();

        // 2. RimLayers (3823557965) live assembly integration check
        string rlDll = Path.Combine(workshopRoot, "3823557965", "Assemblies", "RimLayers.dll");
        if (File.Exists(rlDll))
        {
            Assembly rlAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RimLayers")
                ?? Assembly.LoadFrom(rlDll);
            TorannMagic.Compatibility.TrueLevelsCompat.RefreshBindingsAndPatch();
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsRimLayersAvailable, "RimLayers 1.7 binds cleanly");

            Type shotProfilesType = rlAsm.GetType("RimLayers.Combat.ShotProfiles", throwOnError: true)!;
            MethodInfo curvedDef = shotProfilesType.GetMethod("Curved", BindingFlags.Public | BindingFlags.Static, null, [typeof(ThingDef)], null)!;
            MethodInfo overheadVerb = shotProfilesType.GetMethod("Overhead", BindingFlags.Public | BindingFlags.Static, null, [typeof(Verb)], null)!;

            Check.Equal(false, (bool)curvedDef.Invoke(null, [coolerDef])!,
                "RimLayers ShotProfiles.Curved(Projectile_Cooler) guarded to false so indoor spells never fly 3m ceiling mortar arcs");
            Check.Equal(false, (bool)curvedDef.Invoke(null, [fireballDef])!,
                "RimLayers ShotProfiles.Curved(Projectile_Fireball) guarded to false");
            Check.Equal(true, (bool)curvedDef.Invoke(null, [mortarDef])!,
                "RimLayers ShotProfiles.Curved(Bullet_Shell_HighExplosive) remains true for real mortar shells");
            Check.Equal(false, (bool)overheadVerb.Invoke(null, [spellVerb])!,
                "RimLayers ShotProfiles.Overhead(Verb_SB) guarded to false so indoor mages are not LaunchBlocked");
        }

        // 3. dd.Logical Floors (3813239016) live assembly integration check
        string ddlfDll = Path.Combine(workshopRoot, "3813239016", "1.7", "Assemblies", "dd.LogicalFloors.dll");
        if (File.Exists(ddlfDll))
        {
            Assembly ddlfAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "dd.LogicalFloors")
                ?? Assembly.LoadFrom(ddlfDll);
            TorannMagic.Compatibility.TrueLevelsCompat.RefreshBindingsAndPatch();
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDdLogicalFloorsAvailable, "dd.Logical Floors 1.7 binds cleanly");

            Type floorsType = ddlfAsm.GetType("LogicalFloors.Floors", throwOnError: true)!;
            Type floorCompType = ddlfAsm.GetType("LogicalFloors.FloorComponent", throwOnError: true)!;
            Type floorLayerType = ddlfAsm.GetType("LogicalFloors.FloorLayer", throwOnError: true)!;
            Type crossCombatType = ddlfAsm.GetType("LogicalFloors.CrossFloorCombat", throwOnError: true)!;
            Type crossImpactType = ddlfAsm.GetType("LogicalFloors.CrossFlightImpact", throwOnError: true)!;

            var modDirectFire = (Func<Verb, bool>?)crossCombatType.GetField("ModDirectFire", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            Check.NotNull(modDirectFire, "dd.Logical Floors CrossFloorCombat.ModDirectFire registered");
            Check.Equal(true, modDirectFire!(spellVerb), "dd.Logical Floors allows cross-floor LoS Verb_SB spells");
            Check.Equal(false, modDirectFire(noLosSpellVerb), "dd.Logical Floors ModDirectFire excludes no-LoS spells");

            // Set up a map with Ground Floor (0) and an Upper Floor (1) cell at (6, 0, 6)
            var ddlfMap = Blank<Map>();
            ddlfMap.uniqueID = 774211;
            ddlfMap.info = new MapInfo();
            sizeIntField.SetValue(ddlfMap.info, new IntVec3(16, 1, 16));
            ddlfMap.cellIndices = new CellIndices(ddlfMap);
            ddlfMap.thingGrid = new ThingGrid(ddlfMap);
            ddlfMap.dynamicDrawManager = new DynamicDrawManager(ddlfMap);
            ddlfMap.components = new List<MapComponent>();

            object fc = Activator.CreateInstance(floorCompType, [ddlfMap])!;
            floorCompType.GetProperty("initialized", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(fc, true);
            ddlfMap.components.Add((MapComponent)fc);
            floorsType.GetMethod("RegisterState", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [ddlfMap, fc]);
            bool prevAnyUpper = (bool)floorsType.GetField("AnyUpper", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
            floorsType.GetField("AnyUpper", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, true);

            try
            {
                // Populate Layer 1 containing cell (6, 0, 6) so Floors.TopAt(ddlfMap, (6,0,6)) == 1!
                MethodInfo ensureLayer = floorCompType.GetMethod("EnsureLayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
                ensureLayer.Invoke(fc, [1]);
                MethodInfo getLayer = floorCompType.GetMethod("Layer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
                object layer1 = getLayer.Invoke(fc, [1])!;
                floorLayerType.GetField("initialized", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(layer1, true);
                var cellsSet = (HashSet<IntVec3>)floorLayerType.GetField("cells", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(layer1)!;
                cellsSet.Add(new IntVec3(6, 0, 6));

                MethodInfo topAt = floorsType.GetMethod("TopAt", BindingFlags.Public | BindingFlags.Static)!;
                MethodInfo floorOf = floorsType.GetMethod("Of", BindingFlags.Public | BindingFlags.Static)!;
                MethodInfo floorSet = floorsType.GetMethod("Set", BindingFlags.Public | BindingFlags.Static)!;
                Check.Equal(1, (int)topAt.Invoke(null, [ddlfMap, new IntVec3(6, 0, 6)])!, "dd.Logical Floors TopAt((6,0,6)) is Upper Floor (1)");

                var mapsField = typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!;
                Game? prevGame = Current.Game;
                List<Map>? prevMaps = prevGame != null ? ((List<Map>?)mapsField.GetValue(prevGame))?.ToList() : null;
                if (Current.Game == null) Current.Game = Blank<Game>();
                mapsField.SetValue(Current.Game, new List<Map> { ddlfMap });

                try
                {
                    var casterGround = Blank<Pawn>();
                    var targetUpper = Blank<Pawn>();
                    GrimoireProgressionTests.Set(casterGround, "mapIndexOrState", (sbyte)0);
                    GrimoireProgressionTests.Set(targetUpper, "mapIndexOrState", (sbyte)0);
                    GrimoireProgressionTests.Set(casterGround, "positionInt", new IntVec3(6, 0, 6));
                    GrimoireProgressionTests.Set(targetUpper, "positionInt", new IntVec3(6, 0, 6));
                    floorSet.Invoke(null, [casterGround, 0]);
                    floorSet.Invoke(null, [targetUpper, 1]);

                    Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.AreThingsOnDifferentLevels(casterGround, targetUpper),
                        "AreThingsOnDifferentLevels detects Ground (0) vs Upper (1) pawns sharing (x,z) in dd.Logical Floors");

                    // Magic Cooler launched by Ground Floor (0) mage under Upper Floor (1) MUST stay on Floor 0 during CrossFlightImpact.Prefix!
                    var coolerProj = Blank<Projectile_Cooler>();
                    coolerProj.def = coolerDef;
                    GrimoireProgressionTests.Set(coolerProj, "mapIndexOrState", (sbyte)0);
                    GrimoireProgressionTests.Set(coolerProj, "positionInt", new IntVec3(6, 0, 6));
                    floorSet.Invoke(null, [coolerProj, 0]);

                    MethodInfo crossImpactPrefix = crossImpactType.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!;
                    crossImpactPrefix.Invoke(null, [coolerProj]);
                    Check.Equal(0, (int)floorOf.Invoke(null, [coolerProj])!,
                        "dd.Logical Floors CrossFlightImpact keeps Magic Cooler on Ground Floor (0) instead of teleporting to Upper Floor (1)");
                }
                finally
                {
                    if (prevGame != null && prevMaps != null)
                        mapsField.SetValue(prevGame, prevMaps);
                    Current.Game = prevGame;
                }
            }
            finally
            {
                floorsType.GetField("AnyUpper", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, prevAnyUpper);
            }
        }

        // 4. DeepRim Z-Levels (3836028077) live assembly integration check
        string drCoreDll = Path.Combine(workshopRoot, "3836028077", "Assemblies", "ZLevels.Core.dll");
        string drMainDll = Path.Combine(workshopRoot, "3836028077", "Assemblies", "ZLevels.dll");
        if (File.Exists(drCoreDll) && File.Exists(drMainDll))
        {
            Assembly drCoreAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "ZLevels.Core")
                ?? Assembly.LoadFrom(drCoreDll);
            Assembly drMainAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "ZLevels" && a.GetType("ZLevels.ZIsolation") != null)
                ?? Assembly.LoadFrom(drMainDll);
            TorannMagic.Compatibility.TrueLevelsCompat.RefreshBindingsAndPatch();
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDeepRimZLevelsAvailable, "DeepRim Z-Levels 1.7 binds cleanly");

            Type v1LayoutType = drCoreAsm.GetType("ZLevels.Core.V1LevelLayout", throwOnError: true)!;
            Type isoCompType = drMainAsm.GetType("ZLevels.ZIsolationMapComponent", throwOnError: true)!;
            Type combatCompType = drMainAsm.GetType("ZLevels.ZCombatMapComponent", throwOnError: true)!;
            Type drDefOfType = drMainAsm.GetType("ZLevels.ZLevelsDefOf", throwOnError: true)!;
            Type drLaunchPatchType = drMainAsm.GetType("ZLevels.Patch_Projectile_Launch", throwOnError: true)!;
            Type drPolicyType = drMainAsm.GetType("ZLevels.ZDownShotPolicy", throwOnError: true)!;

            RuntimeLog.Clear();
            RuntimeLog.EnsureHeadlessDefOfInitialized(drDefOfType);
            var zlOpenAir = Blank<TerrainDef>();
            zlOpenAir.defName = "ZL_OpenAir";
            drDefOfType.GetField("ZL_OpenAir", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, zlOpenAir);

            // Layout with width=20, groundZ=20, levels=[0, 1] -> Stride=136, FullHeight=272 (VoidGap=100 between Z=20..135)
            object drLayout = Activator.CreateInstance(v1LayoutType, [20, 20, new List<int> { 0, 1 }])!;
            int fullHeight = (int)v1LayoutType.GetProperty("FullHeight")!.GetValue(drLayout)!;
            int stride = (int)v1LayoutType.GetProperty("Stride")!.GetValue(drLayout)!;

            var drMap = Blank<Map>();
            drMap.uniqueID = 774212;
            drMap.info = new MapInfo();
            sizeIntField.SetValue(drMap.info, new IntVec3(20, 1, fullHeight));
            drMap.cellIndices = new CellIndices(drMap);
            drMap.terrainGrid = new TerrainGrid(drMap);
            for (int i = 0; i < drMap.terrainGrid.topGrid.Length; i++)
                drMap.terrainGrid.topGrid[i] = floorDef;
            drMap.components = new List<MapComponent>();

            object isoComp = RuntimeHelpers.GetUninitializedObject(isoCompType);
            typeof(MapComponent).GetField("map", BindingFlags.Instance | BindingFlags.Public)!.SetValue(isoComp, drMap);
            foreach (FieldInfo fi in isoCompType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (fi.FieldType == typeof(bool) && fi.Name.IndexOf("ready", StringComparison.OrdinalIgnoreCase) >= 0)
                    fi.SetValue(isoComp, true);
                else if (fi.FieldType == v1LayoutType)
                    fi.SetValue(isoComp, drLayout);
            }
            isoCompType.GetProperty("Ready", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(isoComp, [true]);
            isoCompType.GetProperty("Layout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(isoComp, [drLayout]);
            drMap.components.Add((MapComponent)isoComp);

            // Ordering-resilience check: even if an earlier test leaves Current.Game as Blank<Game>() with components == null,
            // TryGetDeepRimLayout must still resolve ZIsolationMapComponent cleanly via ZIsolation.For(map)!
            var mapsField = typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Game? prevGame = Current.Game;
            List<Map>? prevMaps = prevGame != null ? ((List<Map>?)mapsField.GetValue(prevGame))?.ToList() : null;
            Current.Game = Blank<Game>(); // components intentionally null to reproduce full-suite ordering state
            mapsField.SetValue(Current.Game, new List<Map> { drMap });
            try
            {
                Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.HasMapLevels(drMap), "DeepRim layout recognized by HasMapLevels even when Current.Game.components is null");
                Check.Equal(0, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(drMap, new IntVec3(6, 0, 6)), "DeepRim ground cell level = 0");
                Check.Equal(1, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(drMap, new IntVec3(6, 0, stride + 6)), "DeepRim upper band cell level = 1");
                Check.Equal(int.MinValue, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(drMap, new IntVec3(6, 0, 35)), "DeepRim VoidGap gutter cell = int.MinValue");
                Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsDisallowedDeployCell(drMap, new IntVec3(6, 0, 35)), "DeepRim VoidGap gutter rejected for deploy");
                Check.Equal(2f, TorannMagic.Compatibility.TrueLevelsCompat.HorizontalPlanDistance(drMap, new IntVec3(6, 0, 6), new IntVec3(8, 0, stride + 6)),
                    "DeepRim HorizontalPlanDistance strips 136-row Z-band stride cleanly");

                var drCooler = Blank<Projectile_Cooler>();
                drCooler.def = coolerDef;
                GrimoireProgressionTests.Set(drCooler, "mapIndexOrState", (sbyte)0);

                var origVec = new UnityEngine.Vector3(5.5f, 0f, 6.5f);
                var destVec = new UnityEngine.Vector3(6.5f, 0f, 6.5f);
                object[] launchArgs =
                [
                    drCooler,
                    new LocalTargetInfo(new IntVec3(6, 0, 6)),
                    new LocalTargetInfo(new IntVec3(6, 0, 6)),
                    ProjectileHitFlags.IntendedTarget,
                    origVec,
                    destVec,
                    10,
                    10
                ];
                drLaunchPatchType.GetMethod("Postfix", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, launchArgs);
                Check.Equal(6, new IntVec3((UnityEngine.Vector3)launchArgs[5]).z,
                    "DeepRim Patch_Projectile_Launch keeps Magic Cooler destination on Ground Level 0 instead of TryTop Level 1");

                // Verify ZDownShotPolicy.WeaponProblem accepts spawned Verb_UseAbility casters
                var drCaster = Blank<Pawn>();
                GrimoireProgressionTests.Set(drCaster, "mapIndexOrState", (sbyte)0);
                spellVerb.caster = drCaster;
                object? problem = drPolicyType.GetMethod("WeaponProblem", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [spellVerb]);
                Check.Equal(true, problem == null, "DeepRim ZDownShotPolicy.WeaponProblem permits RWoM Verb_SB cross-level 3D LoS checks");
            }
            finally
            {
                spellVerb.caster = null;
                if (prevGame != null && prevMaps != null)
                    mapsField.SetValue(prevGame, prevMaps);
                Current.Game = prevGame;
            }
        }

        // 5. As above, So below II (3776015553) live assembly integration check
        string abDll = Path.Combine(workshopRoot, "3776015553", "1.7", "Assemblies", "AsAboveSoBelow.dll");
        if (File.Exists(abDll))
        {
            Assembly abAsm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "AsAboveSoBelow")
                ?? Assembly.LoadFrom(abDll);
            TorannMagic.Compatibility.TrueLevelsCompat.RefreshBindingsAndPatch();
            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.IsAsAboveSoBelowAvailable, "As above, So below II 1.7 binds cleanly");

            Type abBandMapType = abAsm.GetType("AsAboveSoBelow.ABBandMap", throwOnError: true)!;
            Type abBandsType = abAsm.GetType("AsAboveSoBelow.ABBands", throwOnError: true)!;
            Type abShaftType = abAsm.GetType("AsAboveSoBelow.ABShaft", throwOnError: true)!;

            // BandCount=3, bandHeight=20, surfaceBand=1 -> Slot=64, totalZ=192
            var abMap = Blank<Map>();
            abMap.uniqueID = 774213;
            abMap.info = new MapInfo();
            sizeIntField.SetValue(abMap.info, new IntVec3(20, 1, 192));
            abMap.cellIndices = new CellIndices(abMap);
            abMap.components = new List<MapComponent>();

            object abComp = Activator.CreateInstance(abBandMapType, [abMap])!;
            abBandMapType.GetMethod("Setup", BindingFlags.Instance | BindingFlags.Public)!.Invoke(abComp, [3, 20, 1]);
            abMap.components.Add((MapComponent)abComp);
            abBandsType.GetMethod("RebindAfterLoad", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [abMap, abComp]);

            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.HasMapLevels(abMap), "AsAboveSoBelow2 banded map recognized by HasMapLevels");
            Check.Equal(-1, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(abMap, new IntVec3(5, 0, 5)), "AsAboveSoBelow2 Band 0 = Level -1 (Basement)");
            Check.Equal(0, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(abMap, new IntVec3(5, 0, 64 + 5)), "AsAboveSoBelow2 Band 1 = Level 0 (Surface)");
            Check.Equal(1, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(abMap, new IntVec3(5, 0, 128 + 5)), "AsAboveSoBelow2 Band 2 = Level +1 (Upper)");
            Check.Equal(int.MinValue, TorannMagic.Compatibility.TrueLevelsCompat.LevelOf(abMap, new IntVec3(5, 0, 64 + 25)), "AsAboveSoBelow2 gutter cell (z%64 >= 20) = int.MinValue");
            Check.Equal(3f, TorannMagic.Compatibility.TrueLevelsCompat.HorizontalPlanDistance(abMap, new IntVec3(5, 0, 64 + 5), new IntVec3(8, 0, 128 + 5)),
                "AsAboveSoBelow2 HorizontalPlanDistance projects across 64-row band slots");

            Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.AreOnSameValidLevel(abMap, new IntVec3(5, 0, 64 + 5), new IntVec3(8, 0, 64 + 5)),
                "AsAboveSoBelow2 same-band cells are on same valid level");
            Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.AreOnSameValidLevel(abMap, new IntVec3(5, 0, 64 + 5), new IntVec3(5, 0, 128 + 5)),
                "AsAboveSoBelow2 cross-band cells are isolated across levels");
            Check.Equal(false, TorannMagic.Compatibility.TrueLevelsCompat.AreOnSameValidLevel(abMap, new IntVec3(5, 0, 64 + 5), new IntVec3(5, 0, 64 + 25)),
                "AsAboveSoBelow2 gutter cell is never on a valid level");

            // Verify Building_ABStairs2 counterpart riser lookup for cross-floor Aether conduits
            Type abStairsType = abAsm.GetType("AsAboveSoBelow.Building_ABStairs2", throwOnError: true)!;
            FieldInfo counterpartsField = abStairsType.GetField("counterparts", BindingFlags.Instance | BindingFlags.NonPublic)!;
            FieldInfo mapIndexField = typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!;
            FieldInfo posField = typeof(Thing).GetField("positionInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var prevGameAb = Current.Game;
            try
            {
                var abGame = Blank<Game>();
                typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(abGame, new List<Map> { abMap });
                Current.Game = abGame;
                abMap.thingGrid = new ThingGrid(abMap);
                var stairDef = Blank<ThingDef>();
                stairDef.size = IntVec2.One;
                var stairBot = (Building)RuntimeHelpers.GetUninitializedObject(abStairsType);
                var stairTop = (Building)RuntimeHelpers.GetUninitializedObject(abStairsType);
                stairBot.def = stairDef; stairTop.def = stairDef;
                posField.SetValue(stairBot, new IntVec3(5, 0, 64 + 5));
                posField.SetValue(stairTop, new IntVec3(5, 0, 128 + 5));
                mapIndexField.SetValue(stairBot, (sbyte)0);
                mapIndexField.SetValue(stairTop, (sbyte)0);
                var listBot = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(abStairsType))!;
                listBot.Add(stairTop);
                counterpartsField.SetValue(stairBot, listBot);
                abMap.thingGrid.Register(stairBot);
                abMap.thingGrid.Register(stairTop);

                var risers = new List<IntVec3>();
                Check.Equal(true, TorannMagic.Compatibility.TrueLevelsCompat.TryAppendCrossFloorRiserCells(abMap, new IntVec3(5, 0, 64 + 5), risers),
                    "AsAboveSoBelow2 Building_ABStairs2 resolves cross-floor riser endpoint for Aether conduits");
                Check.Equal(true, risers.Contains(new IntVec3(5, 0, 128 + 5)),
                    "AsAboveSoBelow2 riser endpoint cell matches upper-floor stair position");
            }
            finally
            {
                Current.Game = prevGameAb;
            }

            MethodInfo isOverheadMethod = abShaftType.GetMethod("IsOverheadFire", BindingFlags.Public | BindingFlags.Static)!;
            Check.Equal(false, (bool)isOverheadMethod.Invoke(null, [spellVerb])!,
                "AsAboveSoBelow2 ABShaft.IsOverheadFire guarded to false for direct-LoS Verb_SB spells so balcony leaning works");
        }
    }

    private static void AetherPassiveSculptureCeilingOverlayIconContrastAndRebindableHotkeys(RuntimeFixture f)
    {
        // 1. Sealed roofed bedroom with a Legendary Grand Arcalleum sculpture enriches mana smoothly up to <= 1.88f
        //    and NEVER self-pressurizes past the 2.15f Arcane Overload threshold!
        var prevGame = Current.Game;
        var sbGame = Blank<Game>();
        Current.Game = sbGame;
        try
        {
            FieldInfo sizeIntField = typeof(MapInfo).GetField("sizeInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var map = Blank<Map>();
            map.uniqueID = 774220;
            map.info = new MapInfo();
            sizeIntField.SetValue(map.info, new IntVec3(12, 1, 12));
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.roofGrid = new RoofGrid(map);
            var rawRoofs = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map.roofGrid)!;
            var constructedRoof = new RoofDef { defName = "RoofConstructed", isThickRoof = false };
            for (int i = 0; i < rawRoofs.Length; i++)
                rawRoofs[i] = constructedRoof;

            typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sbGame, new List<Map> { map });

            var flow = new TorannMagic.AetherFlow.MapComponent_AetherFlow(map);
            map.components = new List<MapComponent> { flow };

            // Seal 5x5 indoor room (x=3..7, z=3..7) with Blocking Walls so zero mana leaks out
            var blockWallDef = Blank<ThingDef>();
            blockWallDef.defName = "TM_AetherBlockingWall";
            blockWallDef.thingClass = typeof(Building);
            blockWallDef.category = ThingCategory.Building;
            blockWallDef.size = new IntVec2(1, 1);
            blockWallDef.fillPercent = 1f;
            blockWallDef.passability = Traversability.Impassable;
            for (int x = 3; x <= 7; x++)
            {
                for (int z = 3; z <= 7; z++)
                {
                    if (x == 3 || x == 7 || z == 3 || z == 7)
                    {
                        var wall = (Building)Activator.CreateInstance(typeof(Building))!;
                        wall.def = blockWallDef;
                        GrimoireProgressionTests.Set(wall, "positionInt", new IntVec3(x, 0, z));
                        GrimoireProgressionTests.Set(wall, "mapIndexOrState", (sbyte)0);
                        map.thingGrid.Register(wall);
                    }
                }
            }

            var grandSculptDef = Blank<ThingDef>();
            grandSculptDef.defName = "SculptureGrand";
            grandSculptDef.thingClass = typeof(Building_Art);
            grandSculptDef.category = ThingCategory.Building;
            grandSculptDef.size = new IntVec2(3, 3);
            grandSculptDef.comps = [new CompProperties { compClass = typeof(CompQuality) }];
            var arcalleumDef = Blank<ThingDef>();
            arcalleumDef.defName = "TM_Arcalleum";
            var grandArcalleum = (Building_Art)Activator.CreateInstance(typeof(Building_Art))!;
            grandArcalleum.def = grandSculptDef;
            grandArcalleum.SetStuffDirect(arcalleumDef);
            grandArcalleum.InitializeComps();
            GrimoireProgressionTests.Set(grandArcalleum.GetComp<CompQuality>(), "qualityInt", QualityCategory.Legendary);
            grandArcalleum.SetPositionDirect(new IntVec3(5, 0, 5));
            GrimoireProgressionTests.Set(grandArcalleum, "mapIndexOrState", (sbyte)0);

            flow.FinalizeInit();
            flow.RegisterThing(grandArcalleum);
            flow.StepNowSynchronously(180);

            float centerDensity = flow.SampleCell(new IntVec3(5, 0, 5)).Density;
            Check.Equal(true, centerDensity >= 1.40f && centerDensity <= 1.92f,
                $"Sealed roofed room with Legendary Grand Arcalleum sculpture equilibrates safely ({centerDensity:F2}) well below 2.15 Arcane Overload");

            // Verify CycleLocalOverlaySubMode opens hidden overlay, then cycles FlowAndDensity -> Impurities -> PermeabilityAndDucts -> FlowAndDensity
            TorannMagic.AetherFlow.MapComponent_AetherFlow.ShowManaFlowOverlay = false;
            TorannMagic.AetherFlow.MapComponent_AetherFlow.OverlaySubMode = TorannMagic.AetherFlow.AetherOverlaySubMode.FlowAndDensity;
            TorannMagic.AetherFlow.AetherOverlayUI.CycleLocalOverlaySubMode(map);
            Check.Equal(true, TorannMagic.AetherFlow.MapComponent_AetherFlow.ShowManaFlowOverlay, "First submode hotkey press reveals hidden Mana Flow overlay");
            TorannMagic.AetherFlow.AetherOverlayUI.CycleLocalOverlaySubMode(map);
            Check.Equal(TorannMagic.AetherFlow.AetherOverlaySubMode.Impurities, TorannMagic.AetherFlow.MapComponent_AetherFlow.OverlaySubMode, "Cycles to Impurities");
            TorannMagic.AetherFlow.AetherOverlayUI.CycleLocalOverlaySubMode(map);
            Check.Equal(TorannMagic.AetherFlow.AetherOverlaySubMode.PermeabilityAndDucts, TorannMagic.AetherFlow.MapComponent_AetherFlow.OverlaySubMode, "Cycles to PermeabilityAndDucts");
            TorannMagic.AetherFlow.AetherOverlayUI.CycleLocalOverlaySubMode(map);
            Check.Equal(TorannMagic.AetherFlow.AetherOverlaySubMode.FlowAndDensity, TorannMagic.AetherFlow.MapComponent_AetherFlow.OverlaySubMode, "Wraps back to FlowAndDensity");
            TorannMagic.AetherFlow.MapComponent_AetherFlow.ShowManaFlowOverlay = false;
        }
        finally
        {
            Current.Game = prevGame;
        }

        // 2. Verify KeyBindingDefs (F7 / F8 in TM_KeyBindingCategory) + 8-language parity + high-contrast icon PNG
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        XDocument defsDoc = XDocument.Load(defsPath);
        var keyDefs = defsDoc.Root!.Elements("KeyBindingDef")
            .ToDictionary(e => e.Element("defName")!.Value, e => (cat: e.Element("category")?.Value, key: e.Element("defaultKeyCodeA")?.Value));
        Check.Equal(true, keyDefs.ContainsKey("TM_Key_ToggleAetherOverlay") && keyDefs["TM_Key_ToggleAetherOverlay"].key == "F7",
            "TM_Key_ToggleAetherOverlay defaults to F7");
        Check.Equal("TM_KeyBindingCategory", keyDefs["TM_Key_ToggleAetherOverlay"].cat,
            "TM_Key_ToggleAetherOverlay grouped in TM_KeyBindingCategory");
        Check.Equal(true, keyDefs.ContainsKey("TM_Key_CycleAetherSubMode") && keyDefs["TM_Key_CycleAetherSubMode"].key == "F8",
            "TM_Key_CycleAetherSubMode defaults to F8");

        string[] all8Langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified", "Japanese"];
        foreach (string lang in all8Langs)
        {
            string uxPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_MegaUpdateUX.xml");
            XDocument uxDoc = XDocument.Load(uxPath);
            Check.NotNull(uxDoc.Root!.Element("TM_SettingsTab_Hotkeys"), $"{lang} TM_SettingsTab_Hotkeys present");
            Check.NotNull(uxDoc.Root!.Element("TM_CycleAetherSubModeHotkeyDesc"), $"{lang} TM_CycleAetherSubModeHotkeyDesc present");

            if (lang != "English")
            {
                string kbPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "DefInjected", "KeyBindingDef", "TM_AetherFlow_Defs.xml");
                XDocument kbDoc = XDocument.Load(kbPath);
                Check.NotNull(kbDoc.Root!.Element("TM_Key_ToggleAetherOverlay.label"), $"{lang} TM_Key_ToggleAetherOverlay.label present");
                Check.NotNull(kbDoc.Root!.Element("TM_Key_CycleAetherSubMode.label"), $"{lang} TM_Key_CycleAetherSubMode.label present");
            }
        }

        string iconPngPath = Path.Combine(f.Repository, "v1.7", "Textures", "UI", "tm_overlay_manaflow.png");
        byte[] iconBytes = File.ReadAllBytes(iconPngPath);
        Check.Equal(true, iconBytes.Length > 2500, "High-contrast tm_overlay_manaflow.png exists with full medallion detail");
    }

    private static void ArcaneWeaknessDaily300BudgetRollingDecayTraitsToggleAnd8Languages(RuntimeFixture f)
    {
        Settings? savedSettings = Settings.Instance;
        HediffDef? savedWeaknessDef = TorannMagicDefOf.TM_ArcaneWeakness;
        TraitDef? savedEnlightenedDef = TorannMagicDefOf.TM_EnlightenedTD;
        TraitDef? savedCursedDef = TorannMagicDefOf.TM_CursedTD;
        Game? savedGame = Current.Game;
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
        foreach (FieldInfo capField in typeof(PawnCapacityDefOf).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (capField.FieldType == typeof(PawnCapacityDef) && capField.GetValue(null) == null)
            {
                var capDef = DefDatabase<PawnCapacityDef>.GetNamedSilentFail(capField.Name)
                    ?? new PawnCapacityDef { defName = capField.Name };
                if (DefDatabase<PawnCapacityDef>.GetNamedSilentFail(capField.Name) == null)
                    DefDatabase<PawnCapacityDef>.Add(capDef);
                capField.SetValue(null, capDef);
            }
        }
        StatDefOf.PainShockThreshold ??= new StatDef { defName = "PainShockThreshold", defaultBaseValue = 0.8f, workerClass = typeof(StatWorker) };
        NeedDef manaNeedDef = TorannMagicDefOf.TM_Mana ?? new NeedDef { defName = "TM_Mana", label = "mana", description = "mana", needClass = typeof(Need_Mana) };
        TorannMagicDefOf.TM_Mana = manaNeedDef;
        try
        {
            var settings = new Settings();
            Settings.Instance = settings;
            Check.Equal(true, settings.enableArcaneWeakness, "Arcane Weakness enabled by default");
            Check.Equal(300f, settings.arcaneWeaknessDailyManaLimit, "Default daily safe mana limit is 300");

            var weaknessDef = new HediffDef { defName = "TM_ArcaneWeakness", hediffClass = typeof(Hediff), maxSeverity = 45f };
            var enlightenedDef = new TraitDef { defName = "TM_EnlightenedTD", degreeDatas = [new TraitDegreeData { degree = 0, label = "enlightened" }] };
            var cursedDef = new TraitDef { defName = "TM_CursedTD", degreeDatas = [new TraitDegreeData { degree = 0, label = "cursed" }] };
            TorannMagicDefOf.TM_ArcaneWeakness = weaknessDef;
            TorannMagicDefOf.TM_EnlightenedTD = enlightenedDef;
            TorannMagicDefOf.TM_CursedTD = cursedDef;

            var game = Blank<Game>();
            game.Scenario = new Scenario();
            var tm = new TickManager();
            FieldInfo ticksField = typeof(TickManager).GetField("ticksGameInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
            ticksField.SetValue(tm, 1000);
            game.tickManager = tm;
            GrimoireProgressionTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Current.Game = game;

            (Pawn pawn, Need_Mana mana) MakeMage(TraitDef? trait = null, bool attachMagicComp = false)
            {
                var pDef = Blank<ThingDef>();
                pDef.defName = "TestMageHuman";
                pDef.stackLimit = 1;
                pDef.comps = [];
                pDef.race = new RaceProperties
                {
                    intelligence = Intelligence.Humanlike,
                    baseHealthScale = 1f,
                    lifeStageAges = [new LifeStageAge { minAge = 0f, def = new LifeStageDef { healthScaleFactor = 1f } }],
                    body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "TestMageBody", hitPoints = 40 }, parts = [] } }
                };
                typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(
                    pDef.race, FleshTypeDefOf.Normal ?? new FleshTypeDef { defName = "Normal", isOrganic = true });
                var p = new Pawn
                {
                    def = pDef,
                    kindDef = new PawnKindDef { defName = "TestMageKind", race = pDef }
                };
                p.InitializeComps();
                p.ageTracker = new Pawn_AgeTracker(p);
                GrimoireProgressionTests.Set(p.ageTracker, "ageBiologicalTicksInt", 25L * 3600000L);
                p.health = new Pawn_HealthTracker(p);
                p.story = new Pawn_StoryTracker(p) { traits = new TraitSet(p) };
                if (trait != null)
                    p.story.traits.allTraits.Add(new Trait(trait, 0, true));
                p.needs = new Pawn_NeedsTracker(p);
                var manaNeed = new Need_Mana(p) { def = manaNeedDef };
                p.needs.AllNeeds.Add(manaNeed);
                if (attachMagicComp)
                {
                    var magicComp = new CompAbilityUserMagic { parent = p, customIndex = -1 };
                    GrimoireProgressionTests.Set(magicComp, "initializedIsMagicUser", true);
                    GrimoireProgressionTests.Set(magicComp, "isMagicUser", true);
                    p.AllComps.Add(magicComp);
                    TM_Calc.InvalidateCompCache(p);
                }
                return (p, manaNeed);
            }

            // 1. Spending up to 300 mana (6 x 50-mana spells) in a single day produces ZERO Arcane Weakness
            var (mageA, manaA) = MakeMage();
            for (int i = 0; i < 6; i++)
            {
                manaA.CurLevel = 1f;
                manaA.UseMagicPower(0.50f);
            }
            Check.Equal(true, Math.Abs(300f - manaA.DailyManaSpentDisplay) < 0.05f, "6 x 50-mana casts record 300 daily mana spent");
            Check.Equal(null, mageA.health.hediffSet.GetFirstHediffOfDef(weaknessDef), "300 mana spent within 1 day incurs 0 Arcane Weakness");

            // 2. Pushing past 300 -> 450 reaches Stage 2 (Drained >= 5.0), and 600 reaches Stage 3 (Severely Ill >= 10.0)
            manaA.CurLevel = 2f;
            manaA.UseMagicPower(1.50f); // 450 total
            Hediff? hwA = mageA.health.hediffSet.GetFirstHediffOfDef(weaknessDef);
            Check.NotNull(hwA, "450 mana in one day triggers Arcane Weakness");
            float sevAt450 = hwA!.Severity;
            Check.Equal(true, sevAt450 >= 5.0f && sevAt450 < 10.0f, $"450 mana reaches Drained stage (5..10): {sevAt450:0.00}");

            // Split casts (5 x 30 mana) over 300 must equal single 150-mana cast over 300
            var (mageSplit, manaSplit) = MakeMage();
            manaSplit.CurLevel = 2f;
            manaSplit.UseMagicPower(3.00f);
            for (int i = 0; i < 5; i++)
            {
                manaSplit.CurLevel = 1f;
                manaSplit.UseMagicPower(0.30f);
            }
            float sevSplit450 = mageSplit.health.hediffSet.GetFirstHediffOfDef(weaknessDef)!.Severity;
            Check.Equal(true, Math.Abs(sevAt450 - sevSplit450) < 0.001f, "Splitting over-budget casts produces identical Arcane Weakness severity");

            manaA.CurLevel = 2f;
            manaA.UseMagicPower(1.50f); // 600 total
            Check.Equal(true, hwA.Severity >= 10.0f, $"600 mana reaches Severely Ill stage (>=10): {hwA.Severity:0.00}");

            // 3. Rolling 24-hour decay: +30,000 ticks (0.5 day) cools down 150 mana; +30,000 more cools down another 150 mana
            ticksField.SetValue(tm, 31000);
            Check.Equal(true, Math.Abs(450f - manaA.DailyManaSpentDisplay) < 0.5f, "Half an in-game day decays 150 mana of rolling strain");
            ticksField.SetValue(tm, 61000);
            Check.Equal(true, Math.Abs(300f - manaA.DailyManaSpentDisplay) < 0.5f, "One full in-game day decays 300 mana of rolling strain");

            // 4. Enlightened halves Arcane Weakness above 300; Cursed relieves Arcane Weakness immediately on first >25-mana cast
            var (mageEnl, manaEnl) = MakeMage(enlightenedDef);
            manaEnl.CurLevel = 2f;
            manaEnl.UseMagicPower(3.00f);
            manaEnl.CurLevel = 2f;
            manaEnl.UseMagicPower(1.50f); // 450 total
            float sevEnl = mageEnl.health.hediffSet.GetFirstHediffOfDef(weaknessDef)!.Severity;
            Check.Equal(true, Math.Abs(sevAt450 * 0.5f - sevEnl) < 0.001f, "Enlightened halves Arcane Weakness severity above daily threshold");

            var (mageCur, manaCur) = MakeMage(cursedDef);
            HealthUtility.AdjustSeverity(mageCur, weaknessDef, 8.0f);
            manaCur.CurLevel = 1f;
            manaCur.UseMagicPower(0.40f); // 40-mana cast (<300!) immediately relieves Cursed mage by 1.5 severity
            Check.Equal(true, Math.Abs(6.5f - mageCur.health.hediffSet.GetFirstHediffOfDef(weaknessDef)!.Severity) < 0.001f, "Cursed mage gets immediate relief on first cast without waiting for 300 mana");

            // 5. Tooltip + Autocast Daily Mana Reserve (Blink / Mentor / Kure Magic Training protection) + Settings toggle & presets
            string tip = manaA.GetTipString();
            Check.Equal(true, tip.Contains("300"), "Mana tooltip displays daily Arcane Weakness threshold");
            Check.Equal(true, tip.Contains("240") && tip.Contains("60"), "Mana tooltip displays undrafted autocast daily cap (240 / 300, 60 reserved)");

            var (mageAuto, manaAuto) = MakeMage(attachMagicComp: true);
            var blinkDef = Blank<TMAbilityDef>();
            blinkDef.defName = "TM_Blink";
            blinkDef.manaCost = 0.20f; // 20 mana
            blinkDef.consumeEnergy = true;

            var cantripDef = Blank<TMAbilityDef>();
            cantripDef.defName = "TM_FreeCantrip";
            cantripDef.manaCost = 0f;
            cantripDef.consumeEnergy = true;

            // Default: limit = 300, reserve = 60 -> undrafted autocast cap = 240, drafted combat cap = 300
            manaAuto.CurLevel = 3f;
            manaAuto.UseMagicPower(2.20f); // 220 spent so far
            Check.Equal(true, Need_Mana.AllowsAutocastManaSpend(mageAuto, blinkDef, draftedOverride: false),
                "At 220/300 spent with 60 reserve, 20-mana undrafted Blink/Mentor autocast is allowed (220+20 <= 240)");

            manaAuto.CurLevel = 1f;
            manaAuto.UseMagicPower(0.10f); // 230 spent so far
            Check.Equal(false, Need_Mana.AllowsAutocastManaSpend(mageAuto, blinkDef, draftedOverride: false),
                "At 230/300 spent with 60 reserve, 20-mana undrafted Blink/Mentor/Training autocast pauses to preserve 60 reserve");
            Check.Equal(true, Need_Mana.AllowsAutocastManaSpend(mageAuto, cantripDef, draftedOverride: false),
                "Zero-mana abilities remain unrestricted by daily mana reserve");
            Check.Equal(true, Need_Mana.AllowsAutocastManaSpend(mageAuto, blinkDef, draftedOverride: true),
                "Drafted combat autocast can dip into the 60 reserved mana buffer (230+20 <= 300)");

            manaAuto.CurLevel = 1f;
            manaAuto.UseMagicPower(0.60f); // 290 spent so far
            Check.Equal(false, Need_Mana.AllowsAutocastManaSpend(mageAuto, blinkDef, draftedOverride: true),
                "At 290/300 spent, even drafted combat autocast stops before exceeding 300 and causing Arcane Weakness");

            // Cursed mage is never blocked by overexertion reserve
            manaCur.CurLevel = 3f;
            manaCur.UseMagicPower(2.90f);
            Check.Equal(true, Need_Mana.AllowsAutocastManaSpend(mageCur, blinkDef, draftedOverride: false),
                "Cursed mage autocast is not throttled by overexertion reserve");

            // Unchecking autocastRespectDailyManaLimit allows autocasting past the daily limit
            settings.autocastRespectDailyManaLimit = false;
            Check.Equal(true, Need_Mana.AllowsAutocastManaSpend(mageAuto, blinkDef, draftedOverride: false),
                "Disabling autocastRespectDailyManaLimit allows undrafted autocast past reserve and daily limit");
            settings.autocastRespectDailyManaLimit = true;

            settings.enableArcaneWeakness = false;
            var (mageOff, manaOff) = MakeMage();
            manaOff.CurLevel = 2f;
            manaOff.UseMagicPower(8.00f);
            Check.Equal(null, mageOff.health.hediffSet.GetFirstHediffOfDef(weaknessDef), "Disabling enableArcaneWeakness prevents buildup even at 800 mana");

            // Existing Arcane Weakness on normal mage is purged on GainNeed when disabled, while Cursed mage keeps theirs
            manaA.GainNeed(1f);
            Check.Equal(null, mageA.health.hediffSet.GetFirstHediffOfDef(weaknessDef), "Disabling enableArcaneWeakness purges existing Arcane Weakness on standard mage");
            manaCur.GainNeed(1f);
            Check.NotNull(mageCur.health.hediffSet.GetFirstHediffOfDef(weaknessDef), "Disabling enableArcaneWeakness preserves Cursed mage mechanic");

            SettingsHubDrawer.ApplyRelaxedPreset(settings);
            Check.Equal(false, settings.enableArcaneWeakness, "Relaxed preset disables Arcane Weakness");
            SettingsHubDrawer.ApplyDefaultPreset(settings);
            Check.Equal(true, settings.enableArcaneWeakness && Math.Abs(300f - settings.arcaneWeaknessDailyManaLimit) < 0.01f
                && settings.autocastRespectDailyManaLimit && Math.Abs(60f - settings.autocastDailyManaReserve) < 0.01f,
                "Default preset enables Arcane Weakness at 300/day with 60 autocast reserve");

            // 6. 8-language parity check
            string[] langs = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian"];
            string[] reqKeys =
            [
                "TM_EnableArcaneWeakness",
                "TM_EnableArcaneWeaknessDesc",
                "TM_ArcaneWeaknessDailyLimit",
                "TM_ArcaneWeaknessDailyLimitDesc",
                "TM_DailyManaStrainTooltipLine",
                "TM_AutocastRespectDailyManaLimit",
                "TM_AutocastRespectDailyManaLimitDesc",
                "TM_AutocastDailyManaReserve",
                "TM_AutocastDailyManaReserveDesc",
                "TM_DailyManaAutocastCapTooltipLine"
            ];
            foreach (string lang in langs)
            {
                string keyedPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_ArcaneWeaknessSettings.xml");
                Check.Equal(true, File.Exists(keyedPath), $"{lang} TM_ArcaneWeaknessSettings.xml exists");
                XDocument doc = XDocument.Load(keyedPath);
                foreach (string k in reqKeys)
                {
                    string? val = doc.Root?.Element(k)?.Value;
                    Check.Equal(true, !string.IsNullOrWhiteSpace(val), $"{lang} defines non-empty {k}");
                }
            }
        }
        finally
        {
            Current.Game = savedGame;
            TorannMagicDefOf.TM_ArcaneWeakness = savedWeaknessDef;
            TorannMagicDefOf.TM_EnlightenedTD = savedEnlightenedDef;
            TorannMagicDefOf.TM_CursedTD = savedCursedDef;
            Settings.Instance = savedSettings;
        }
    }

    private static void SupportTetherBeamWallOcclusionAndGrimoireCastHistory8Languages(RuntimeFixture f)
    {
        // 1. Support tether beam line-of-sight & Spell Mending rule
        FieldInfo sizeIntField = typeof(MapInfo).GetField("sizeInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var map = Blank<Map>();
        map.uniqueID = 909101;
        map.info = new MapInfo();
        sizeIntField.SetValue(map.info, new IntVec3(40, 1, 40));
        map.cellIndices = new CellIndices(map);
        map.thingGrid = new ThingGrid(map);
        map.edificeGrid = new EdificeGrid(map);

        IntVec3 casterCell = new(5, 0, 10);
        IntVec3 allyClearCell = new(14, 0, 10);
        float clearDist = (allyClearCell - casterCell).LengthHorizontal;

        // Open LoS within 28 tiles: Heal and Transfer Mana emit tether beams, but Spell Mending NEVER emits a cross-map tether beam
        Check.Equal(true,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, allyClearCell, clearDist, "tm_heal"),
            "TM_Heal emits gentle support tether when caster has clear line of sight");
        Check.Equal(true,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, allyClearCell, clearDist, "tm_transfermana"),
            "TM_TransferMana emits soul tether when caster has clear line of sight");
        Check.Equal(false,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, allyClearCell, clearDist, "tm_spellmending"),
            "TM_SpellMending never emits a long tether beam onto remote colonists");

        // Spell Mending signature uses warm gold-amber weave palette instead of generic purple fallback
        var mendDef = Blank<TMAbilityDef>();
        mendDef.defName = "TM_SpellMending";
        var basePal = new TorannMagic.Visuals.TM_VisualPalette(
            TorannMagic.Visuals.TM_VisualSchool.Arcane,
            new UnityEngine.Color(0.76f, 0.52f, 1.00f),
            new UnityEngine.Color(0.92f, 0.78f, 1.00f),
            null,
            null);
        var mendSig = TorannMagic.Visuals.TM_GpuSkillVfxDirector.ResolveSpellSignature(mendDef, null, basePal, isProjectileHit: false);
        Check.Equal(true, mendSig.Primary.r > 0.90f && mendSig.Primary.g > 0.75f && mendSig.Primary.b < 0.55f,
            "TM_SpellMending uses warm gold-amber arcane weave signature instead of purple curse tint");

        // Place a solid wall at (9, 0, 10) between caster (5, 0, 10) and ally (14, 0, 10)
        var wallDef = Blank<ThingDef>();
        wallDef.defName = "TM_TestSolidWall";
        wallDef.fillPercent = 1f;
        wallDef.blockWind = true;
        wallDef.size = IntVec2.One;
        var wall = Blank<Building>();
        wall.def = wallDef;
        GrimoireProgressionTests.Set(wall, "positionInt", new IntVec3(9, 0, 10));
        GrimoireProgressionTests.Set(wall, "mapIndexOrState", (sbyte)0);
        map.edificeGrid.Register(wall);

        Check.Equal(false,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, allyClearCell, clearDist, "tm_heal"),
            "Wall blocks support tether beam for TM_Heal (only origin pulse + target bloom render)");
        Check.Equal(false,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, allyClearCell, clearDist, "tm_transfermana"),
            "Wall blocks support tether beam for TM_TransferMana");
        Check.Equal(false,
            TorannMagic.Visuals.TM_GpuSkillVfxDirector.ShouldEmitSupportTetherBeam(map, casterCell, new IntVec3(36, 0, 10), 31f, "tm_soulbond"),
            "Extreme range (>28 tiles) suppresses long tether beam");

        // 2. Grimoire Cast History recording, filtering (This Pawn cast-by & cast-on, All Colony, Mode, Search), ring cap & Scribe round-trip
        Game? prevGame = Current.Game;
        string tempSavePath = Path.Combine(Path.GetTempPath(), $"rwom_cast_history_{Guid.NewGuid():N}.xml");
        try
        {
            var game = Blank<Game>();
            game.components = new List<GameComponent>();
            var tm = Blank<TickManager>();
            FieldInfo ticksField = typeof(TickManager).GetField("ticksGameInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
            ticksField.SetValue(tm, 5000);
            game.tickManager = tm;
            Current.Game = game;
            TorannMagic.TMCastHistory.Clear();

            static Pawn MakeNamedPawn(int id, string firstName)
            {
                var p = Blank<Pawn>();
                var pDef = Blank<ThingDef>();
                pDef.defName = "TestCastHistHuman_" + id;
                pDef.stackLimit = 1;
                pDef.comps = [];
                pDef.race = new RaceProperties { intelligence = Intelligence.Humanlike };
                p.def = pDef;
                p.kindDef = new PawnKindDef { defName = "TestCastHistKind_" + id, race = pDef };
                p.thingIDNumber = id;
                p.stackCount = 1;
                p.Name = new NameSingle(firstName);
                GrimoireProgressionTests.Set(p, "positionInt", new IntVec3(10 + (id % 15), 0, 12));
                p.InitializeComps();
                return p;
            }

            Pawn pineappl = MakeNamedPawn(4101, "Pineappl");
            Pawn huangmure = MakeNamedPawn(4102, "Huangmure");
            Pawn beech = MakeNamedPawn(4103, "Beech");

            var spellMending = Blank<TMAbilityDef>();
            spellMending.defName = "TM_SpellMending";
            spellMending.label = "spell mending";

            var heal = Blank<TMAbilityDef>();
            heal.defName = "TM_Heal";
            heal.label = "heal";

            var cleave = Blank<TMAbilityDef>();
            cleave.defName = "TM_Cleave";
            cleave.label = "cleave";

            // Cast 1: Pineappl autocasts Spell Mending on Huangmure (0.20 internal mana -> 20 MP display)
            ticksField.SetValue(tm, 5100);
            TorannMagic.TMCastHistory.Record(pineappl, spellMending, new LocalTargetInfo(huangmure), "TM_Mana", 0.20f, isAutocast: true);
            // Duplicate burst in exact same tick is deduplicated
            TorannMagic.TMCastHistory.Record(pineappl, spellMending, new LocalTargetInfo(huangmure), "TM_Mana", 0.20f, isAutocast: true);
            Check.Equal(1, TorannMagic.TMCastHistory.Entries.Count, "Same-tick duplicate cast is deduplicated");
            Check.Equal(true, Math.Abs(20f - TorannMagic.TMCastHistory.Entries[0].resourceDisplayCost) < 0.01f, "0.20 Need_Mana normalizes to 20 MP");
            Check.Equal("Huangmure", TorannMagic.TMCastHistory.Entries[0].targetLabel, "Target pawn label recorded accurately");

            // Cast 2: Beech manually casts Heal on Pineappl (0.15 internal mana -> 15 MP)
            ticksField.SetValue(tm, 5250);
            TorannMagic.TMCastHistory.Record(beech, heal, new LocalTargetInfo(pineappl), "TM_Mana", 0.15f, isAutocast: false);

            // Cast 3: Beech manually uses Cleave on cell (22, 0, 18) (0.25 internal stamina -> 25 SP)
            ticksField.SetValue(tm, 5400);
            TorannMagic.TMCastHistory.Record(beech, cleave, new LocalTargetInfo(new IntVec3(22, 0, 18)), "TM_Stamina", 0.25f, isAutocast: false);

            // Grimoire bound to Pineappl: [This Pawn] shows BOTH Pineappl's outgoing Spell Mending AND Beech's incoming Heal on Pineappl (2 entries, newest first!)
            var grimPine = new Window_TMGrimoire(pineappl) { ShowCastHistoryTab = true, CastHistoryAllColony = false };
            var pineEntries = grimPine.GetFilteredCastHistoryEntries();
            Check.Equal(2, pineEntries.Count, "This Pawn filter includes both abilities cast BY pawn and abilities cast ON pawn");
            Check.Equal("TM_Heal", pineEntries[0].abilityDefName, "Newest entry appears first in Cast History");
            Check.Equal("TM_SpellMending", pineEntries[1].abilityDefName, "Outgoing autocast appears second");

            // Mode filter: Auto only (1) vs Manual only (2)
            grimPine.CastHistoryModeFilter = 1;
            Check.Equal(1, grimPine.GetFilteredCastHistoryEntries().Count, "Auto mode filter returns only autocast entries");
            grimPine.CastHistoryModeFilter = 2;
            Check.Equal(1, grimPine.GetFilteredCastHistoryEntries().Count, "Manual mode filter returns only manual entries");
            grimPine.CastHistoryModeFilter = 0;

            // [All Colony] + search query "Huangmure" finds the Spell Mending cast on non-mage colonist Huangmure!
            grimPine.CastHistoryAllColony = true;
            Check.Equal(3, grimPine.GetFilteredCastHistoryEntries().Count, "All Colony shows all 3 colony casts");
            grimPine.SpellSearchQuery = "Huangmure";
            var huangMatches = grimPine.GetFilteredCastHistoryEntries();
            Check.Equal(1, huangMatches.Count, "Searching 'Huangmure' in All Colony isolates casts on Huangmure");
            Check.Equal("Pineappl", huangMatches[0].casterLabel, "Identifies Pineappl as the off-screen caster of Spell Mending on Huangmure");

            // Scribe save/load round-trip preserves entries
            var activeComp = TorannMagic.TMCastHistory.ActiveComponent!;
            Scribe.saver.InitSaving(tempSavePath, "CastHistoryTest");
            activeComp.ExposeData();
            Scribe.saver.FinalizeSaving();

            var loadedComp = new TorannMagic.GameComponent_TMCastHistory(game);
            Scribe.loader.InitLoading(tempSavePath);
            loadedComp.ExposeData();
            Scribe.loader.FinalizeLoading();
            Check.Equal(3, loadedComp.Entries.Count, "GameComponent_TMCastHistory persists all entries across Scribe save/load");
            Check.Equal("Huangmure", loadedComp.Entries[0].targetLabel, "Scribe round-trip preserves target snapshot label");
            Check.Equal(true, loadedComp.Entries[0].isAutocast, "Scribe round-trip preserves autocast flag");

            // Ring buffer cap at MaxEntries (250)
            for (int i = 0; i < 270; i++)
            {
                ticksField.SetValue(tm, 6000 + i);
                TorannMagic.TMCastHistory.Record(pineappl, heal, new LocalTargetInfo(pineappl), "TM_Mana", 0.10f, isAutocast: true);
            }
            Check.Equal(TorannMagic.GameComponent_TMCastHistory.MaxEntries, TorannMagic.TMCastHistory.Entries.Count,
                "Cast history ring buffer caps cleanly at MaxEntries (250)");
        }
        finally
        {
            TorannMagic.TMCastHistory.Clear();
            Current.Game = prevGame;
            if (File.Exists(tempSavePath))
                File.Delete(tempSavePath);
        }

        // 3. 8-language parity check for TM_GrimoireCastHistory.xml
        string[] langs = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian"];
        string enPath = Path.Combine(f.Repository, "v1.7", "Languages", "English", "Keyed", "TM_GrimoireCastHistory.xml");
        Check.Equal(true, File.Exists(enPath), "English TM_GrimoireCastHistory.xml exists");
        string[] expectedKeys = XDocument.Load(enPath).Root!.Elements().Select(e => e.Name.LocalName).ToArray();
        Check.Equal(true, expectedKeys.Length >= 30, $"Expected >=30 cast history keys, found {expectedKeys.Length}");

        foreach (string lang in langs)
        {
            string p = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_GrimoireCastHistory.xml");
            Check.Equal(true, File.Exists(p), $"{lang} TM_GrimoireCastHistory.xml exists");
            XDocument doc = XDocument.Load(p);
            foreach (string key in expectedKeys)
            {
                string? val = doc.Root?.Element(key)?.Value;
                Check.Equal(true, !string.IsNullOrWhiteSpace(val), $"{lang} defines non-empty {key}");
            }
        }
    }
}
