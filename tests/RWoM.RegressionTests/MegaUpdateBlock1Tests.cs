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

        // 5. Anomaly UnnaturalCorpse blocked in ConsumeCorpse
        var unnatural = Blank<UnnaturalCorpse>();
        MethodInfo consumable = typeof(TorannMagicDefOf).Assembly.GetType("TorannMagic.Verb_ConsumeCorpse")!
            .GetMethod("Consumable", BindingFlags.Static | BindingFlags.NonPublic)!;
        Check.Equal(false, (bool)consumable.Invoke(null, [unnatural, null])!, "UnnaturalCorpse rejected by Verb_ConsumeCorpse.Consumable");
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
}
