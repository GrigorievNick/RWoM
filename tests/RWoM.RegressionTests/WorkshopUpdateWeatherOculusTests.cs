using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.Alerts;
using TorannMagic.ClassProgression;
using TorannMagic.Implants;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class WorkshopUpdateWeatherOculusTests
{
    private sealed class MainThreadScope : IDisposable
    {
        private readonly FieldInfo field = typeof(UnityData).GetField("mainThreadId", BindingFlags.Static | BindingFlags.NonPublic)!;
        private readonly object? previous;
        public MainThreadScope()
        {
            previous = field.GetValue(null);
            field.SetValue(null, Environment.CurrentManagedThreadId);
        }
        public void Dispose() => field.SetValue(null, previous);
    }

    private static ThingDef BlankThingDef(string defName)
    {
        var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = defName;
        def.label = defName;
        def.thingClass = typeof(ThingWithComps);
        def.category = ThingCategory.Item;
        def.size = new IntVec2(1, 1);
        def.destroyable = true;
        def.alwaysHaulable = true;
        def.thingCategories = [];
        def.comps = [];
        def.statBases = [];
        return def;
    }

    private static bool StubSkipGraphics() => false;

    internal static void EnsureHeadlessGraphicsStubbed()
    {
        using var mainThread = new MainThreadScope();
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        var harmonyMethodType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
        string harmonyId = "rwom.test.workshop-headless-cctor." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        var packs = LoadedModManager.RunningModsListForReading.ToArray();
        try
        {
            var patchMethod = harmonyType.GetMethod("Patch")!;
            var skip = Activator.CreateInstance(harmonyMethodType,
                typeof(WorkshopUpdateWeatherOculusTests).GetMethod(nameof(StubSkipGraphics), BindingFlags.Static | BindingFlags.NonPublic)!);
            patchMethod.Invoke(harmony, [typeof(ShaderDatabase).GetMethod("LoadShader", [typeof(string)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(ShaderUtility).GetMethod("SupportsMaskTex", [typeof(Shader)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(ContentFinder<Texture2D>).GetMethod("Get", [typeof(string), typeof(bool)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(SolidColorMaterials).GetMethod("NewSolidColorTexture", [typeof(Color)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(SolidColorMaterials).GetMethod("SimpleSolidColorMaterial", [typeof(Color), typeof(bool)])!, skip, null, null, null]);
            foreach (var matFrom in typeof(MaterialPool).GetMethods().Where(m => m.Name == nameof(MaterialPool.MatFrom)))
                patchMethod.Invoke(harmony, [matFrom, skip, null, null, null]);
            foreach (var loadMat in typeof(MatLoader).GetMethods().Where(m => m.Name == nameof(MatLoader.LoadMat)))
                patchMethod.Invoke(harmony, [loadMat, skip, null, null, null]);

            LoadedModManager.RunningModsListForReading.Clear();
            RuntimeHelpers.RunClassConstructor(typeof(ShaderDatabase).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(BaseContent).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(Projectile).TypeHandle);
        }
        finally
        {
            LoadedModManager.RunningModsListForReading.Clear();
            LoadedModManager.RunningModsListForReading.AddRange(packs);
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
        }
    }

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("WorkshopUpdates.ManifestVersionComparisonSnoozeDismissAnd8LanguageParity", ManifestVersionComparisonSnoozeDismissAnd8LanguageParity);
        yield return new("WeatherMageClassic.GiveTraitGrimoireCastingBooksAndBetaRollback", GiveTraitGrimoireCastingBooksAndBetaRollback);
        yield return new("SovereignOculus.MedievalTechLevelStockpileParityLegacyFilterRepairAndImplanterGating", MedievalTechLevelStockpileParityLegacyFilterRepairAndImplanterGating);
        yield return new("MonkMeditation.ChiSelfHealDoesNotApplyHardModeMagicalHealingFatigue", ChiSelfHealDoesNotApplyHardModeMagicalHealingFatigue);
    }

    private static void ManifestVersionComparisonSnoozeDismissAnd8LanguageParity(RuntimeFixture f)
    {
        EnsureHeadlessGraphicsStubbed();
        var priorSettings = Settings.Instance;
        var priorState = Current.ProgramState;
        try
        {
            TM_WorkshopUpdateMonitor.ResetForTesting();

            // 1. Verify workshop-updates.json exists, parses cleanly, and matches versions.json
            string versionsPath = Path.Combine(f.Repository, "docs", "releases", "versions.json");
            string workshopPath = Path.Combine(f.Repository, "docs", "releases", "workshop-updates.json");
            Check.Equal(true, File.Exists(workshopPath), "docs/releases/workshop-updates.json exists");

            var parsed = TM_WorkshopUpdateMonitor.ParseManifestJson(File.ReadAllText(workshopPath));
            Check.Equal(true, parsed.TryGetValue("Torann.ARimworldOfMagic", out var contentEntry), "manifest has Torann.ARimworldOfMagic");
            Check.Equal(3823345404UL, contentEntry!.WorkshopId, "RWoM workshopId");
            Check.Equal(true, parsed.TryGetValue("huginn.rwom.core", out var coreEntry), "manifest has huginn.rwom.core");
            Check.Equal(3833946439UL, coreEntry!.WorkshopId, "Core workshopId");
            Check.Equal(true, parsed.TryGetValue("huginn.rwom.integrations", out var intEntry), "manifest has huginn.rwom.integrations");
            Check.Equal(3833946677UL, intEntry!.WorkshopId, "Integrations workshopId");
            Check.Equal(true, parsed.TryGetValue("Kure.AROM", out var kureEntry), "manifest has Kure.AROM");
            Check.Equal(3823397177UL, kureEntry!.WorkshopId, "Kure workshopId");
            Check.Equal(true, contentEntry.Changelog.Count > 0, "RWoM manifest has changelog entries");

            using var verDoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(versionsPath));
            foreach (var comp in verDoc.RootElement.GetProperty("components").EnumerateArray())
            {
                string pkg = comp.GetProperty("packageId").GetString()!;
                string ver = comp.GetProperty("version").GetString()!;
                Check.Equal(ver, parsed[pkg].Version, $"workshop-updates.json version matches versions.json for {pkg}");
            }

            // 2. Version & Steam timestamp comparison rules
            Check.Equal(true, TM_WorkshopUpdateMonitor.IsUpdateDetected("1.7.2.80", "1.7.2.81", false, false, 0, 0), "newer revision detected");
            Check.Equal(true, TM_WorkshopUpdateMonitor.IsUpdateDetected("1.7.2.9", "1.7.2.80", false, false, 0, 0), "numeric version comparison (80 > 9)");
            Check.Equal(false, TM_WorkshopUpdateMonitor.IsUpdateDetected("1.7.2.81", "1.7.2.81", false, false, 0, 0), "matching version is up to date");
            Check.Equal(false, TM_WorkshopUpdateMonitor.IsUpdateDetected("1.7.2.82", "1.7.2.81", false, false, 0, 0), "local ahead dev build is not flagged outdated");
            Check.Equal(true, TM_WorkshopUpdateMonitor.IsUpdateDetected("", "", true, false, 1700000000U, 1700000600U), "Kure Workshop rtime update detected for Workshop installs");
            Check.Equal(false, TM_WorkshopUpdateMonitor.IsUpdateDetected("", "", false, false, 1700000000U, 1700000600U), "local non-Workshop Mods/ install is not falsely flagged by Workshop rtime");
            Check.Equal(true, TM_WorkshopUpdateMonitor.IsUpdateDetected("1.7.2.81", "1.7.2.81", true, true, 1700000000U, 1700000000U), "Steam NeedsUpdate flag triggers update");

            // 3. Quiet informational Alert + Settings toggle + Snooze + Skip signature persistence
            Settings.Instance = new Settings { showWorkshopUpdateNotifications = true };
            Current.ProgramState = ProgramState.Playing;

            var alert = new Alert_TMWorkshopUpdateAvailable();
            Check.Equal(AlertPriority.Medium, alert.ConfiguredPriority, "Workshop update alert uses quiet Medium informational priority (no loud threat sound)");

            TM_WorkshopUpdateMonitor.ApplyMockStatesForTesting(
            [
                new TrackedModStatus
                {
                    Id = "content",
                    PackageId = "Torann.ARimworldOfMagic",
                    ShortName = "RWoM",
                    DisplayName = "A RimWorld of Magic",
                    WorkshopId = 3823345404UL,
                    IsActive = true,
                    InstalledVersion = "1.7.2.80",
                    RemoteVersion = "1.7.2.81",
                    UpdateAvailable = true,
                    Changelog = [new WorkshopChangelogItem { Version = "1.7.2.81", Date = "2026-12-14", Note = "Workshop update monitor & Weather Mage Classic support." }]
                }
            ]);

            Check.Equal(true, alert.GetReport().active, "Alert active when update available and setting enabled");
            string explanation = alert.GetExplanation().ToString();
            Check.Equal(true, explanation.Contains("1.7.2.80") && explanation.Contains("v1.7.2.81"), "Alert explanation shows installed -> available versions");

            Settings.Instance.showWorkshopUpdateNotifications = false;
            Check.Equal(false, alert.GetReport().active, "Alert inactive when player disables showWorkshopUpdateNotifications");
            Settings.Instance.showWorkshopUpdateNotifications = true;
            Check.Equal(true, alert.GetReport().active, "Alert re-activates when toggle turned back on");

            TM_WorkshopUpdateMonitor.SetNotificationsEnabled(false);
            Check.Equal(false, Settings.Instance.showWorkshopUpdateNotifications, "SetNotificationsEnabled(false) clears setting");
            Check.Equal(false, TM_WorkshopUpdateMonitor.HasActionableUpdate, "HasActionableUpdate false when notifications disabled");
            Check.Equal(false, alert.GetReport().active, "Alert inactive after SetNotificationsEnabled(false)");
            TM_WorkshopUpdateMonitor.SetNotificationsEnabled(true);
            Check.Equal(true, Settings.Instance.showWorkshopUpdateNotifications, "SetNotificationsEnabled(true) restores setting");
            Check.Equal(true, TM_WorkshopUpdateMonitor.HasActionableUpdate, "HasActionableUpdate true after re-enabling notifications");

            TM_WorkshopUpdateMonitor.RemindLater();
            Check.Equal(false, alert.GetReport().active, "RemindLater snoozes alert for current session");

            // Re-apply same update state -> DismissCurrentUpdate permanently skips this exact signature
            TM_WorkshopUpdateMonitor.ApplyMockStatesForTesting(
            [
                new TrackedModStatus
                {
                    Id = "content",
                    PackageId = "Torann.ARimworldOfMagic",
                    ShortName = "RWoM",
                    DisplayName = "A RimWorld of Magic",
                    WorkshopId = 3823345404UL,
                    IsActive = true,
                    InstalledVersion = "1.7.2.80",
                    RemoteVersion = "1.7.2.81",
                    UpdateAvailable = true
                }
            ]);
            Check.Equal(true, alert.GetReport().active, "Active before Skip This Update");
            TM_WorkshopUpdateMonitor.DismissCurrentUpdate();
            Check.Equal(false, alert.GetReport().active, "Skip This Update dismisses matching signature");

            // Scribe round-trip of Settings preserves toggle and dismissed signature
            string settingsFile = Path.Combine(f.WorkingDirectory, "workshop-update-settings.xml");
            Settings saving = Settings.Instance;
            try
            {
                Scribe.saver.InitSaving(settingsFile, "test");
                Scribe_Deep.Look(ref saving, "settings");
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            Settings loaded = null!;
            try
            {
                Scribe.loader.InitLoading(settingsFile);
                Scribe_Deep.Look(ref loaded, "settings");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(Settings.Instance.dismissedWorkshopUpdateSignature, loaded.dismissedWorkshopUpdateSignature, "dismissedWorkshopUpdateSignature persists across Scribe");

            // Newer update (1.7.2.82) automatically wakes the alert again!
            TM_WorkshopUpdateMonitor.ApplyMockStatesForTesting(
            [
                new TrackedModStatus
                {
                    Id = "content",
                    PackageId = "Torann.ARimworldOfMagic",
                    ShortName = "RWoM",
                    DisplayName = "A RimWorld of Magic",
                    WorkshopId = 3823345404UL,
                    IsActive = true,
                    InstalledVersion = "1.7.2.80",
                    RemoteVersion = "1.7.2.82",
                    UpdateAvailable = true
                }
            ]);
            Check.Equal(true, alert.GetReport().active, "Subsequent newer Workshop version wakes alert again");

            // 4. All 8 supported languages define all 25 TM_WorkshopUpdate keys
            string[] expectedKeys =
            {
                "TM_ShowWorkshopUpdateNotifications",
                "TM_ShowWorkshopUpdateNotificationsDesc",
                "TM_WorkshopUpdate_CheckingShort",
                "TM_WorkshopUpdate_CheckBtn",
                "TM_WorkshopUpdate_ChangelogBtn",
                "TM_WorkshopUpdate_BannerTooltipHeader",
                "TM_WorkshopUpdate_NotActive",
                "TM_WorkshopUpdate_UpdateTo",
                "TM_WorkshopUpdate_UpToDate",
                "TM_WorkshopUpdate_UpdatedOn",
                "TM_WorkshopUpdate_BadgeAvailable",
                "TM_WorkshopUpdate_BadgeUpToDate",
                "TM_WorkshopUpdate_WindowTitleAvailable",
                "TM_WorkshopUpdate_WindowTitleStatus",
                "TM_WorkshopUpdate_WindowSubtitleAvailable",
                "TM_WorkshopUpdate_WindowSubtitleUpToDate",
                "TM_WorkshopUpdate_OpenWorkshopBtn",
                "TM_WorkshopUpdate_RecentChangesHeader",
                "TM_WorkshopUpdate_CloseBtn",
                "TM_WorkshopUpdate_SkipVersionBtn",
                "TM_WorkshopUpdate_RemindLaterBtn",
                "TM_WorkshopUpdate_NoChangelogLoaded",
                "TM_WorkshopUpdate_AlertLabel",
                "TM_WorkshopUpdate_AlertDescHeader",
                "TM_WorkshopUpdate_AlertDescFooter"
            };
            string[] all8Langs =
            {
                "English",
                "Russian",
                "Ukrainian",
                "ChineseSimplified",
                "Japanese",
                "Spanish",
                "Portuguese",
                "PortugueseBrazilian"
            };
            foreach (string lang in all8Langs)
            {
                string xmlPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_WorkshopUpdates.xml");
                Check.Equal(true, File.Exists(xmlPath), $"{lang} TM_WorkshopUpdates.xml exists");
                var root = XDocument.Load(xmlPath).Root!;
                foreach (string key in expectedKeys)
                {
                    Check.Equal(true, !string.IsNullOrWhiteSpace(root.Element(key)?.Value), $"{lang} defines non-empty {key}");
                }
            }
        }
        finally
        {
            TM_WorkshopUpdateMonitor.ResetForTesting();
            Current.ProgramState = priorState;
            Settings.Instance = priorSettings;
        }
    }

    private static void GiveTraitGrimoireCastingBooksAndBetaRollback(RuntimeFixture f)
    {
        EnsureHeadlessGraphicsStubbed();
        bool oldBeta = ClassProgressionFeature.Enabled;
        var oldSettings = Settings.Instance;
        var oldGame = Current.Game;
        var oldTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToList();
        var oldAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading.ToList();
        var oldBaseAbilities = DefDatabase<AbilityUser.AbilityDef>.AllDefsListForReading.ToList();
        var oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToList();
        var oldWeathers = DefDatabase<WeatherDef>.AllDefsListForReading.ToList();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToList();
        var oldClear = WeatherDefOf.Clear;
        var oldGifted = TorannMagicDefOf.TM_Gifted;
        var oldWm = TorannMagicDefOf.TM_WeatherMage;
        var oldMana = TorannMagicDefOf.TM_Mana;
        var oldMagicHd = TorannMagicDefOf.TM_MagicUserHD;
        using var uiPause = new SpiritRebirthRuntimeTests.UiPauseScope();
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        string harmonyId = "rwom.test.wm-classic-health." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        try
        {
            var skip = Activator.CreateInstance(harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(WorkshopUpdateWeatherOculusTests).GetMethod(nameof(StubSkipGraphics), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            var patch = harmonyType.GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 5);
            patch.Invoke(harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange"), skip, null, null, null]);
            DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "WMClassicCap" });
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
            Settings.Instance = new Settings { WeatherMage = true };
            LoadBaseDefinitions(f);

            var wmTrait = DefDatabase<TraitDef>.GetNamedSilentFail("TM_WeatherMage")!;
            wmTrait.degreeDatas = [new TraitDegreeData { degree = 0, label = "weather mage" }];
            TorannMagicDefOf.TM_WeatherMage = wmTrait;

            var giftedTrait = DefDatabase<TraitDef>.GetNamedSilentFail("TM_Gifted") ?? new TraitDef { defName = "TM_Gifted" };
            giftedTrait.degreeDatas = [new TraitDegreeData { degree = 0, label = "magically gifted" }];
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_Gifted") == null) DefDatabase<TraitDef>.Add(giftedTrait);
            TorannMagicDefOf.TM_Gifted = giftedTrait;

            string[] all7 =
            {
                "TM_WeatherClearSkies",
                "TM_WeatherFertileRain",
                "TM_WeatherWarmFront",
                "TM_WeatherCoolFront",
                "TM_WeatherDisperseFallout",
                "TM_WeatherAurora",
                "TM_WeatherSovereignSky"
            };
            var abList = new List<TMAbilityDef>();
            foreach (string sp in all7)
            {
                var ad = DefDatabase<TMAbilityDef>.GetNamedSilentFail(sp) ?? f.AddAbility(sp);
                ad.abilityClass = typeof(MagicAbility);
                ad.shouldInitialize = true;
                ad.manaCost = 0.25f;
                ad.efficiencyReductionPercent = 0.10f;
                if (DefDatabase<AbilityUser.AbilityDef>.GetNamedSilentFail(sp) == null)
                    DefDatabase<AbilityUser.AbilityDef>.Add(ad);
                abList.Add(ad);
            }

            var tornDef = BlankThingDef("Torn_BookOfWeather_ClassicTest");
            var fullDef = BlankThingDef("BookOfWeather_ClassicTest");
            var masterDef = BlankThingDef("TM_MasterTomeWeather_ClassicTest");

            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
            {
                defName = "TM_PathWeatherMage_ClassicTest",
                profileId = "rwom.weather",
                domain = DisciplineDomain.Magic,
                legacyTrait = wmTrait,
                magicPowerList = "magicPowerWeather",
                foundationBook = tornDef,
                adeptBook = fullDef,
                masterBook = masterDef,
                spells =
                [
                    new DisciplineSpell { ability = abList[0], stage = InitiationStage.Foundation },
                    new DisciplineSpell { ability = abList[1], stage = InitiationStage.Foundation },
                    new DisciplineSpell { ability = abList[2], stage = InitiationStage.Adept },
                    new DisciplineSpell { ability = abList[3], stage = InitiationStage.Adept },
                    new DisciplineSpell { ability = abList[4], stage = InitiationStage.Master },
                    new DisciplineSpell { ability = abList[5], stage = InitiationStage.Master },
                    new DisciplineSpell { ability = abList[6], stage = InitiationStage.Ascended }
                ]
            });

            // 1. Classic mode: direct trait grant ("Give trait -> weather mage")
            ClassProgressionFeature.Enabled = false;
            var (classicPawn, classicMagic, _) = PawnWithComps(false, false);
            classicPawn.story.traits.allTraits.Add(new Trait(wmTrait, 0));
            Check.Equal(true, classicMagic.SetIsMagicUser(), "TM_WeatherMage sets IsMagicUser = true in Classic mode");
            Check.Equal(true, classicMagic.IsMagicUser, "Classic TM_WeatherMage pawn is recognized as a Magic User");

            TM_ClassState.GrantCurrentMagicStarts(classicMagic);
            var group = TM_ClassGroups.GetMagicClassGroup(classicPawn, classicMagic.MagicData);
            Check.NotNull(group, "GetMagicClassGroup resolves MagicPowersWeather for Classic TM_WeatherMage");
            Check.Equal(7, group!.Count, "All 7 Weather Mage spells appear in Grimoire group");
            Check.Equal(6, group.Count(p => p.learned), "6 core Weather spells learned on Classic start (Sovereign Sky locked behind Master Tome)");
            Check.Equal(false, group.Single(p => p.abilityDef.defName == "TM_WeatherSovereignSky").learned, "Sovereign Sky requires Master Tome in Classic mode");

            var grimoire = Build(classicPawn);
            Check.Equal(true, group.All(p => classicMagic.AbilityData.Powers.Any(rt => rt.Def == p.abilityDef) == p.learned),
                "Runtime ability bar matches learned Weather Mage spells");

            // 2. Classic Weather Mage casting check (Clear Skies dispersing Rain without Beta progression state)
            DefDatabase<WeatherDef>.Clear();
            var clearW = new WeatherDef { defName = "Clear", label = "clear" };
            var rainW = new WeatherDef { defName = "Rain", label = "rain", rainRate = 1f };
            WeatherDefOf.Clear = clearW;
            DefDatabase<WeatherDef>.Add(clearW);
            DefDatabase<WeatherDef>.Add(rainW);

            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "tickManager", new TickManager());
            Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.events = new MapEvents(map);
            map.weatherManager = new WeatherManager(map) { curWeather = rainW, lastWeather = rainW };
            map.gameConditionManager = new GameConditionManager(map);
            Set(classicPawn, "mapIndexOrState", (sbyte)0);
            Set(Current.Game, "maps", new List<Map> { map });

            var needDef = new NeedDef { defName = "WMClassicMana", needClass = typeof(Need_Mana) };
            var manaNeed = new Need_Mana(classicPawn) { def = needDef };
            classicPawn.needs.AllNeeds.Add(manaNeed);
            TorannMagicDefOf.TM_Mana = needDef;

            var clearAbility = classicMagic.AbilityData.Powers.Single(p => p.Def.defName == "TM_WeatherClearSkies");
            var allowsMethod = typeof(CompClassProgression).Assembly
                .GetType("TorannMagic.ClassProgression.WeatherMageProgression", true)!
                .GetMethod("AllowsCast", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
            Check.Equal(true, (bool)allowsMethod.Invoke(null, [classicPawn, clearAbility])!, "AllowsCast permits Classic TM_WeatherMage caster without Beta state");

            var effectsType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.WeatherMageEffects", true)!;
            var tryApply = effectsType.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Single(m => m.Name == "TryApply" && m.GetParameters().Length == 5);
            object?[] applyArgs = [map, "TM_WeatherClearSkies", classicPawn, classicPawn, false];
            Check.Equal(true, (bool)tryApply.Invoke(null, applyArgs)!, "Classic Weather Mage casts Clear Skies successfully");
            Check.Same(clearW, map.weatherManager.curWeather, "Clear Skies changes map weather to Clear");
            Set(classicPawn, "mapIndexOrState", (sbyte)-1);
            Set(Current.Game, "maps", new List<Map>());

            // 3. Classic CompUseEffect_WeatherBook: BookOfWeather on TM_Gifted pawn + TM_MasterTomeWeather unlock
            TorannMagicDefOf.TM_MagicUserHD = new HediffDef
            {
                defName = "WMRollbackMagicHD",
                hediffClass = typeof(Hediff),
                initialSeverity = 1f,
                stages = [new HediffStage { enablesNeeds = [needDef] }]
            };
            var (bookPawn, bookMagic, _) = PawnWithComps(false, false);
            bookPawn.ageTracker = new Pawn_AgeTracker(bookPawn);
            bookPawn.def.race.lifeStageAges = [new LifeStageAge { minAge = 0, def = new LifeStageDef { defName = "WMBookAdult", developmentalStage = DevelopmentalStage.Adult } }];
            Set(bookPawn.ageTracker, "cachedLifeStageIndex", 0);
            bookPawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "WMBookCore", hitPoints = 40 } } };
            bookPawn.story.traits.allTraits.Add(new Trait(giftedTrait, 0));

            var fullTomeThing = new ThingWithComps { def = fullDef, stackCount = 1 };
            var fullComp = new CompUseEffect_WeatherBook { parent = fullTomeThing };
            Check.Equal(true, fullComp.CanBeUsedBy(bookPawn).Accepted, "TM_Gifted pawn can read BookOfWeather in Classic mode");
            fullComp.DoEffect(bookPawn);
            Check.Equal(false, bookPawn.story.traits.HasTrait(giftedTrait), "Reading BookOfWeather consumes TM_Gifted");
            Check.Equal(true, bookPawn.story.traits.HasTrait(wmTrait), "Reading BookOfWeather grants TM_WeatherMage");
            Check.Equal(true, fullTomeThing.Destroyed, "BookOfWeather item consumed");
            Check.Equal(6, bookMagic.MagicData.MagicPowersWeather.Count(p => p.learned), "BookOfWeather teaches 6 core Weather spells");

            var masterTomeThing = new ThingWithComps { def = masterDef, stackCount = 1 };
            var masterComp = new CompUseEffect_WeatherBook { parent = masterTomeThing };
            Check.Equal(true, masterComp.CanBeUsedBy(bookPawn).Accepted, "Classic Weather Mage can read TM_MasterTomeWeather");
            masterComp.DoEffect(bookPawn);
            Check.Equal(true, masterTomeThing.Destroyed, "TM_MasterTomeWeather item consumed");
            Check.Equal(7, bookMagic.MagicData.MagicPowersWeather.Count(p => p.learned), "TM_MasterTomeWeather unlocks Sovereign Sky in Classic mode");

            // 4. Beta -> Classic rollback preserves TM_WeatherMage directly
            ClassProgressionFeature.Enabled = true;
            var vocMage = DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage") ?? new TraitDef { defName = "TM_VocationMage", degreeDatas = [new TraitDegreeData()] };
            if (DefDatabase<TraitDef>.GetNamedSilentFail("TM_VocationMage") == null) DefDatabase<TraitDef>.Add(vocMage);

            var (betaPawn, betaMagic, _) = PawnWithComps(true, false);
            betaPawn.kindDef = new PawnKindDef { defName = "WMColonist" };
            betaPawn.ageTracker = new Pawn_AgeTracker(betaPawn);
            betaPawn.mindState = new Verse.AI.Pawn_MindState(betaPawn);
            betaPawn.def.race.lifeStageAges = [new LifeStageAge { minAge = 0, def = new LifeStageDef { defName = "WMAdult", developmentalStage = DevelopmentalStage.Adult } }];
            Set(betaPawn.ageTracker, "cachedLifeStageIndex", 0);
            betaPawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "WMCore", hitPoints = 40 } } };
            var prog = new CompClassProgression { parent = betaPawn };
            betaPawn.AllComps.Add(prog);
            prog.BeginNewProgression(Vocation.Mage);
            prog.State.TryAddFoundation("rwom.weather", DisciplineDomain.Magic);
            betaPawn.story.traits.allTraits.Add(new Trait(vocMage, 0));
            betaMagic.MagicData.MagicPowersWeather[0].learned = true;
            betaMagic.MagicData.MagicPowersWeather[1].learned = true;

            ClassProgressionFeature.Enabled = false;
            var rollbackType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.BetaRollbackMigration", true)!;
            var migrateMethod = rollbackType.GetMethod("TryMigratePawn", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
            Check.Equal(true, (bool)migrateMethod.Invoke(null, [betaPawn])!, "Beta Weather Mage migrated to Classic");
            Check.Equal(true, betaPawn.story.traits.HasTrait(wmTrait), "Beta Weather Mage rolls back directly to TM_WeatherMage trait");
            Check.Equal(true, betaMagic.IsMagicUser, "Migrated Classic Weather Mage remains IsMagicUser");
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
            ClassProgressionFeature.Enabled = oldBeta;
            Settings.Instance = oldSettings;
            Current.Game = oldGame;
            WeatherDefOf.Clear = oldClear;
            TorannMagicDefOf.TM_Gifted = oldGifted;
            TorannMagicDefOf.TM_WeatherMage = oldWm;
            TorannMagicDefOf.TM_Mana = oldMana;
            TorannMagicDefOf.TM_MagicUserHD = oldMagicHd;
            DefDatabase<TraitDef>.Clear(); foreach (var d in oldTraits) DefDatabase<TraitDef>.Add(d);
            DefDatabase<TMAbilityDef>.Clear(); foreach (var d in oldAbilities) DefDatabase<TMAbilityDef>.Add(d);
            DefDatabase<AbilityUser.AbilityDef>.Clear(); foreach (var d in oldBaseAbilities) DefDatabase<AbilityUser.AbilityDef>.Add(d);
            DefDatabase<ClassDisciplineDef>.Clear(); foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            DefDatabase<WeatherDef>.Clear(); foreach (var d in oldWeathers) DefDatabase<WeatherDef>.Add(d);
            DefDatabase<PawnCapacityDef>.Clear(); foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
        }
    }

    private static void MedievalTechLevelStockpileParityLegacyFilterRepairAndImplanterGating(RuntimeFixture f)
    {
        EnsureHeadlessGraphicsStubbed();
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(ThingCategoryDefOf));
        var oldThings = DefDatabase<ThingDef>.AllDefsListForReading.ToList();
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToList();
        var oldRecipes = DefDatabase<RecipeDef>.AllDefsListForReading.ToList();
        var oldParts = DefDatabase<BodyPartDef>.AllDefsListForReading.ToList();
        try
        {
            // 1. XML contract: None of the 15 magical implants override techLevel to Spacer; all inherit Medieval from TM_MagicalImplantItemBase
            string implantsXmlPath = Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Items_MagicalImplants.xml");
            var doc = XDocument.Load(implantsXmlPath);
            var baseEl = doc.Root!.Elements("ThingDef").Single(e => (string?)e.Attribute("Name") == "TM_MagicalImplantItemBase");
            Check.Equal("Medieval", baseEl.Element("techLevel")?.Value, "TM_MagicalImplantItemBase has Medieval techLevel");
            Check.Equal("TM_MagicImplants", baseEl.Element("thingCategories")?.Element("li")?.Value, "TM_MagicalImplantItemBase is in TM_MagicImplants");

            string[] sovereignDefs =
            {
                "TM_SovereignMageArm",
                "TM_SovereignStriderLeg",
                "TM_SovereignOculus",
                "TM_SovereignSpine",
                "TM_LeylineHeart"
            };
            foreach (string sDef in sovereignDefs)
            {
                var el = doc.Root.Elements("ThingDef").Single(e => e.Element("defName")?.Value == sDef);
                Check.Equal(null, el.Element("techLevel")?.Value, $"{sDef} inherits Medieval techLevel (no Spacer override breaking tech-filtered stockpiles)");
                Check.Equal(null, el.Element("thingCategories"), $"{sDef} inherits TM_MagicImplants storage category identically to TM_ArcaneOculus");
            }

            // 2. Lesser vs Greater Arcane Implanter tier gating remains intact at TechLevel.Medieval
            var eyePart = DefDatabase<BodyPartDef>.GetNamedSilentFail("Eye") ?? new BodyPartDef { defName = "Eye" };
            if (DefDatabase<BodyPartDef>.GetNamedSilentFail("Eye") == null) DefDatabase<BodyPartDef>.Add(eyePart);
            var heartPart = DefDatabase<BodyPartDef>.GetNamedSilentFail("Heart") ?? new BodyPartDef { defName = "Heart" };
            if (DefDatabase<BodyPartDef>.GetNamedSilentFail("Heart") == null) DefDatabase<BodyPartDef>.Add(heartPart);

            ThingDef MakeImplantItem(string name)
            {
                var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                td.defName = name;
                td.label = name;
                td.category = ThingCategory.Item;
                td.thingClass = typeof(ThingWithComps);
                td.techLevel = TechLevel.Medieval;
                td.alwaysHaulable = true;
                td.thingCategories = [];
                td.virtualDefs = [];
                td.comps = [];
                td.statBases = [];
                DefDatabase<ThingDef>.Add(td);
                return td;
            }

            string[] nonSovNames =
            {
                "TM_RunicMageArm", "TM_AetherMageArm", "TM_RunicStriderLeg", "TM_AetherStriderLeg",
                "TM_ArcaneOculus", "TM_RunicSpine", "TM_RunicHeart", "TM_AetherLung", "TM_AlchemicalLiver", "TM_PurifierKidney"
            };
            var nonSovDefs = nonSovNames.Select(MakeImplantItem).ToList();
            var sovDefs = sovereignDefs.Select(MakeImplantItem).ToList();

            var arcaneOculusDef = nonSovDefs.Single(d => d.defName == "TM_ArcaneOculus");
            var sovOculusDef = sovDefs.Single(d => d.defName == "TM_SovereignOculus");
            var leyHeartDef = sovDefs.Single(d => d.defName == "TM_LeylineHeart");

            void AddSurgeryRecipe(string rName, ThingDef item, BodyPartDef part)
            {
                var hd = new HediffDef { defName = item.defName + "HD_Test", label = item.defName, hediffClass = typeof(Hediff_AddedPart) };
                DefDatabase<HediffDef>.Add(hd);
                var ing = new IngredientCount();
                ing.SetBaseCount(1);
                ing.filter.SetAllow(item, true);
                typeof(IngredientCount).GetField("fixedIngredient", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ing, item);
                DefDatabase<RecipeDef>.Add(new RecipeDef
                {
                    defName = rName,
                    label = rName,
                    workerClass = typeof(Recipe_InstallArtificialBodyPart),
                    addsHediff = hd,
                    appliedOnFixedBodyParts = [part],
                    ingredients = [ing]
                });
            }

            AddSurgeryRecipe("Install_ArcaneOculus_Test", arcaneOculusDef, eyePart);
            AddSurgeryRecipe("Install_SovereignOculus_Test", sovOculusDef, eyePart);
            AddSurgeryRecipe("Install_LeylineHeart_Test", leyHeartDef, heartPart);
            ArcaneImplanterCatalog.InvalidateCache();

            Check.Equal(true, ArcaneImplanterCatalog.TryGetEntries(arcaneOculusDef, allowHighTier: false, out _), "Lesser Arcane Implanter allows Tier II Arcane Oculus");
            Check.Equal(false, ArcaneImplanterCatalog.TryGetEntries(sovOculusDef, allowHighTier: false, out _), "Lesser Arcane Implanter rejects Tier III Sovereign Seer Oculus even at TechLevel.Medieval");
            Check.Equal(true, ArcaneImplanterCatalog.TryGetEntries(sovOculusDef, allowHighTier: true, out _), "Greater Arcane Implanter allows Sovereign Seer Oculus");
            Check.Equal(false, ArcaneImplanterCatalog.TryGetEntries(leyHeartDef, allowHighTier: false, out _), "Lesser Arcane Implanter rejects Tier III Leyline Mana-Heart even without MarketValue stat");
            Check.Equal(true, ArcaneImplanterCatalog.TryGetEntries(leyHeartDef, allowHighTier: true, out _), "Greater Arcane Implanter allows Leyline Mana-Heart");

            // 3. Existing-save legacy stockpile ThingFilter repair
            var brokenStockpileFilter = new ThingFilter();
            foreach (var d in nonSovDefs) brokenStockpileFilter.SetAllow(d, true);
            foreach (var d in sovDefs) brokenStockpileFilter.SetAllow(d, false);

            Check.Equal(true, brokenStockpileFilter.Allows(arcaneOculusDef), "Pre-fix stockpile allowed Arcane Oculus");
            Check.Equal(false, brokenStockpileFilter.Allows(sovOculusDef), "Pre-fix stockpile excluded Sovereign Seer Oculus");
            Check.Equal(true, ArcaneImplanterCatalog.TryRepairLegacySovereignFilter(brokenStockpileFilter), "Legacy 10-on / 5-off filter signature detected and repaired");
            foreach (var d in sovDefs)
                Check.Equal(true, brokenStockpileFilter.Allows(d), $"Repaired stockpile now accepts {d.defName}");

            // Unrelated filter (e.g. empty / food stockpile, or shelf where player manually kept 1 Sovereign item) is untouched
            var emptyFilter = new ThingFilter();
            Check.Equal(false, ArcaneImplanterCatalog.TryRepairLegacySovereignFilter(emptyFilter), "Empty/unrelated filter is untouched");

            var customShelfFilter = new ThingFilter();
            foreach (var d in nonSovDefs) customShelfFilter.SetAllow(d, true);
            customShelfFilter.SetAllow(leyHeartDef, true); // Not all 5 excluded -> intentional customization
            Check.Equal(false, ArcaneImplanterCatalog.TryRepairLegacySovereignFilter(customShelfFilter), "Intentionally customized shelf filter is untouched");
            Check.Equal(false, customShelfFilter.Allows(sovOculusDef), "Customized shelf keeps Sovereign Oculus unchecked");
        }
        finally
        {
            DefDatabase<ThingDef>.Clear(); foreach (var d in oldThings) DefDatabase<ThingDef>.Add(d);
            DefDatabase<HediffDef>.Clear(); foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);
            DefDatabase<RecipeDef>.Clear(); foreach (var d in oldRecipes) DefDatabase<RecipeDef>.Add(d);
            DefDatabase<BodyPartDef>.Clear(); foreach (var d in oldParts) DefDatabase<BodyPartDef>.Add(d);
            ArcaneImplanterCatalog.InvalidateCache();
        }
    }

    private static Pawn? monkHealTestPawn;
    private static bool SkipMonkHealCache(Pawn ___pawn) => ___pawn != monkHealTestPawn;

    private static void ChiSelfHealDoesNotApplyHardModeMagicalHealingFatigue(RuntimeFixture f)
    {
        var priorSettings = Settings.Instance;
        var priorGame = Current.Game;
        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToList();

        var assembly = Assembly.Load("0Harmony");
        var harmonyType = assembly.GetType("HarmonyLib.Harmony")!;
        string harmonyId = "rwom.regression.monk-meditate-hardmode." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
            Current.Game.tickManager = new TickManager();

            var fatigueDef = DefDatabase<HediffDef>.GetNamedSilentFail(HardModeHealing.FatigueHediffDefName) ?? new HediffDef
            {
                defName = HardModeHealing.FatigueHediffDefName,
                hediffClass = typeof(Hediff),
                initialSeverity = 0.25f,
                maxSeverity = 1.0f
            };
            if (DefDatabase<HediffDef>.GetNamedSilentFail(fatigueDef.defName) == null)
                DefDatabase<HediffDef>.Add(fatigueDef);

            var bruiseDef = DefDatabase<HediffDef>.GetNamedSilentFail("Bruise_MonkTest") ?? new HediffDef
            {
                defName = "Bruise_MonkTest",
                hediffClass = typeof(Hediff_Injury),
                injuryProps = new InjuryProps { painPerSeverity = 0.01f }
            };
            if (DefDatabase<HediffDef>.GetNamedSilentFail(bruiseDef.defName) == null)
                DefDatabase<HediffDef>.Add(bruiseDef);

            var race = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            race.race = new RaceProperties { body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "Torso_MonkTest", hitPoints = 40 } } } };
            var monk = new Pawn { def = race };
            monk.health = new Pawn_HealthTracker(monk);
            monkHealTestPawn = monk;

            var prefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(WorkshopUpdateWeatherOculusTests).GetMethod(nameof(SkipMonkHealCache), BindingFlags.NonPublic | BindingFlags.Static)!)!;
            var patch = harmonyType.GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 5);
            patch.Invoke(harmony, [typeof(HediffSet).GetMethod("DirtyCache"), prefix, null, null, null]);
            patch.Invoke(harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange"), prefix, null, null, null]);

            Settings.Instance = new Settings { hardModeHealing = true };

            var injury = (Hediff_Injury)HediffMaker.MakeHediff(bruiseDef, monk, race.race.body.corePart);
            injury.Severity = 10f;
            monk.health.hediffSet.hediffs.Add(injury);

            // Monk meditation passes applyMagicalFatigue: false -> full heal amount and ZERO TM_HealingFatigueHD
            TM_Action.DoAction_HealPawn(monk, monk, 1, 2f, applyMagicalFatigue: false);
            Check.Equal(false, monk.health.hediffSet.HasHediff(fatigueDef), "Monk meditation Ch'i recovery adds zero Magical Healing Fatigue");
            Check.Equal(true, Math.Abs(injury.Severity - 8f) < 0.01f, "Monk meditation Ch'i recovery heals full 2.0 HP without 45% mana-saturation penalty");

            // Default magical heal (applyMagicalFatigue: true) still applies Hard Mode Magical Healing Fatigue & 45% scaling
            TM_Action.DoAction_HealPawn(monk, monk, 1, 4f);
            Check.Equal(true, monk.health.hediffSet.HasHediff(fatigueDef), "Magical DoAction_HealPawn still applies Magical Healing Fatigue in Hard Mode");
            Check.Equal(true, Math.Abs(injury.Severity - 6.2f) < 0.02f, "Magical DoAction_HealPawn scales 4.0 HP by 45% -> 1.8 HP healed");
        }
        finally
        {
            monkHealTestPawn = null;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
            DefDatabase<HediffDef>.Clear(); foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);
            Current.Game = priorGame;
            Settings.Instance = priorSettings;
        }
    }
}
