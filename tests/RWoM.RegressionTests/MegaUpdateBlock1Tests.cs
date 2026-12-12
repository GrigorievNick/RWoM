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
}
