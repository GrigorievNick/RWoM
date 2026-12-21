using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.Alerts;
using TorannMagic.ColonyAtlas;
using TorannMagic.Combat;
using TorannMagic.ModOptions;
using TorannMagic.Hud;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock3Tests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock3.AnimaMeditationThreeWaySettingAndSave", AnimaMeditationThreeWaySettingAndSave);
        yield return new("MegaUpdateBlock3.UpkeepBreakdownAndUnifiedPalette", UpkeepBreakdownAndUnifiedPalette);
        yield return new("MegaUpdateBlock3.AbilityBarDraftUndraftAutoLoadoutsAndBadges", AbilityBarDraftUndraftAutoLoadoutsAndBadges);
        yield return new("MegaUpdateBlock3.NativeAlertsEligibilityAndSafety", NativeAlertsEligibilityAndSafety);
        yield return new("MegaUpdateBlock3.EnemyCatastrophicTelegraphAndDamageInterrupt", EnemyCatastrophicTelegraphAndDamageInterrupt);
        yield return new("MegaUpdateBlock3.SettingsHubPresetsFilterAnd7LanguageParity", SettingsHubPresetsFilterAnd7LanguageParity);
        yield return new("MegaUpdateBlock3.SettingsAuditAndRehearsalShaderContracts", SettingsAuditAndRehearsalShaderContracts);
        yield return new("MegaUpdateBlock3.CustomizableResourceBarColorsAndParity", CustomizableResourceBarColorsAndParity);
        yield return new("MegaUpdateBlock3.ArcaneProstheticsBodyModderAndRingsOnMagicArms", ArcaneProstheticsBodyModderAndRingsOnMagicArms);
        yield return new("MegaUpdateBlock3.HollowGolemDraftStateAndKureExplorerScrolls", HollowGolemDraftStateAndKureExplorerScrolls);
        yield return new("MegaUpdateBlock3.GrimoireSearchPlanModeAndAtlasShortestPath", GrimoireSearchPlanModeAndAtlasShortestPath);
    }

    private static void AnimaMeditationThreeWaySettingAndSave(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var settings = Settings.Instance ?? new Settings();
        Settings.Instance = settings;
        var prevMode = settings.animaMeditationMotes;
        var royaltyField = typeof(ModsConfig).GetField("royaltyActive", Flags)!;
        bool prevRoyalty = (bool)royaltyField.GetValue(null)!;

        try
        {
            royaltyField.SetValue(null, true);
            ThingDefOf.Plant_TreeAnima ??= (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            ThingDefOf.Plant_TreeAnima.defName ??= "Plant_TreeAnima";
            ThingDefOf.Plant_TreeAnima.category = ThingCategory.Plant;
            ThingDefOf.Plant_TreeAnima.comps ??= new List<CompProperties>();
            JobDefOf.Meditate ??= new JobDef { defName = "Meditate" };

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(30, 1, 30) };
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            var findMaps = typeof(Game).GetField("maps", Flags);
            var oldGame = Current.Game;
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            findMaps?.SetValue(game, new List<Map> { map });
            var tm = (TickManager)RuntimeHelpers.GetUninitializedObject(typeof(TickManager));
            GrimoireProgressionTests.Set(tm, "ticksGameInt", 5000);
            game.tickManager = tm;
            Current.Game = game;

            try
            {
                var tree = new Plant { def = ThingDefOf.Plant_TreeAnima };
                GrimoireProgressionTests.Set(tree, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(tree, "positionInt", new IntVec3(10, 0, 10));
                GrimoireProgressionTests.Set(map.listerThings, "listsByDef",
                    new Dictionary<ThingDef, List<Thing>> { { tree.def, [tree] } });

                Pawn PrepMeditator(bool isMage)
                {
                    var (p, _, _) = GrimoireProgressionTests.PawnWithComps(isMage, false);
                    GrimoireProgressionTests.Set(p, "mapIndexOrState", (sbyte)0);
                    GrimoireProgressionTests.Set(p, "positionInt", new IntVec3(14, 0, 10));
                    p.jobs = (Verse.AI.Pawn_JobTracker)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.Pawn_JobTracker));
                    var meditateJob = (Verse.AI.Job)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.Job));
                    meditateJob.def = JobDefOf.Meditate;
                    p.jobs.curJob = meditateJob;
                    var entropy = (Pawn_PsychicEntropyTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_PsychicEntropyTracker));
                    GrimoireProgressionTests.Set(entropy, "pawn", p);
                    GrimoireProgressionTests.Set(entropy, "lastMeditationTick", 5000);
                    p.psychicEntropy = entropy;
                    return p;
                }

                Pawn tribalUnclassed = PrepMeditator(isMage: false);
                Pawn tribalMage = PrepMeditator(isMage: true);

                var emitMethod = typeof(MagicData).Assembly.GetType("TorannMagic.RoyaltyResourceRecovery")!
                    .GetMethod("ShouldEmitAnimaMeditation", Flags)!;
                var gainMethod = typeof(MagicData).Assembly.GetType("TorannMagic.RoyaltyResourceRecovery")!
                    .GetMethod("Gain", Flags)!;

                bool Emit(Pawn p) => (bool)emitMethod.Invoke(null, [p])!;
                float Gain(Pawn p) => (float)gainMethod.Invoke(null, [p, 1.0f, true])!;

                settings.animaMeditationMotes = AnimaMeditationMoteMode.Everyone;
                Check.Equal(true, Emit(tribalUnclassed), "Everyone mode emits motes for unclassed tribal");
                Check.Equal(true, Emit(tribalMage), "Everyone mode emits motes for classed mage");

                settings.animaMeditationMotes = AnimaMeditationMoteMode.ClassUsersOnly;
                Check.Equal(false, Emit(tribalUnclassed), "ClassUsersOnly suppresses motes on unclassed tribal");
                Check.Equal(true, Emit(tribalMage), "ClassUsersOnly preserves motes on classed mage");

                settings.animaMeditationMotes = AnimaMeditationMoteMode.Off;
                Check.Equal(false, Emit(tribalUnclassed), "Off mode suppresses motes on unclassed tribal");
                Check.Equal(false, Emit(tribalMage), "Off mode suppresses motes on classed mage");
                Check.Equal(true, Gain(tribalMage) > 1.30f, "Off mode keeps full Anima mana recovery gameplay bonus");

                // Scribe round-trip check
                settings.animaMeditationMotes = AnimaMeditationMoteMode.ClassUsersOnly;
                string saveFile = Path.Combine(f.WorkingDirectory, "anima-motes-settings.xml");
                try
                {
                    Scribe.saver.InitSaving(saveFile, "settingsTest");
                    settings.ExposeData();
                    Scribe.saver.FinalizeSaving();
                }
                finally { Scribe.ForceStop(); }

                var loaded = new Settings();
                try
                {
                    Scribe.loader.InitLoading(saveFile);
                    loaded.ExposeData();
                    Scribe.loader.FinalizeLoading();
                }
                finally { Scribe.ForceStop(); }

                Check.Equal(AnimaMeditationMoteMode.ClassUsersOnly, loaded.animaMeditationMotes, "animaMeditationMotes persists across save/load");
            }
            finally
            {
                Current.Game = oldGame;
            }
        }
        finally
        {
            royaltyField.SetValue(null, prevRoyalty);
            Settings.Instance = settings;
            settings.animaMeditationMotes = prevMode;
        }
    }

    private static void UpkeepBreakdownAndUnifiedPalette(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var (pawn, magic, might) = GrimoireProgressionTests.PawnWithComps(true, true);

        var manaNeed = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
        GrimoireProgressionTests.Set(manaNeed, "pawn", pawn);
        GrimoireProgressionTests.Set(manaNeed, "curLevelInt", 0.55f);
        manaNeed.lastGainPct = 0.0010f;
        manaNeed.drainUndead = 0.0004f;
        magic.maxMP = 0.80f;
        magic.lastMaxMPUpkeep = 0.20f;
        magic.recallSet = true;
        var sentinelDummy = (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));
        magic.summonedSentinels = new List<Thing> { sentinelDummy };

        if (pawn.needs == null)
        {
            pawn.needs = (Pawn_NeedsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_NeedsTracker));
            GrimoireProgressionTests.Set(pawn.needs, "pawn", pawn);
            GrimoireProgressionTests.Set(pawn.needs, "needs", new List<Need>());
        }
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", label = "mana" };
        manaNeed.def = TorannMagicDefOf.TM_Mana;
        pawn.needs.AllNeeds.Add(manaNeed);

        var bd = TMUpkeepBreakdown.BuildMana(pawn);
        Check.Equal(true, bd.CurrentPoints >= 54.9f && bd.CurrentPoints <= 55.1f, "current mana scaled to display units");
        Check.Equal(true, bd.ReservedMaxPoints >= 19.9f, "reserved max mana captured");
        Check.Equal(true, bd.ReservedCapFraction > 0.10f, "reserved cap fraction non-zero");
        Check.Equal(true, bd.Lines.Count >= 2, "itemized reservation and drain lines populated");

        string tip = TMUpkeepBreakdown.FormatTooltipSection(bd);
        Check.Equal(true, tip.Contains("55") && tip.Contains("80"), "tooltip shows current and effective max");

        // Verify Grimoire resource palette matches TMResourcePalette (live dynamic properties)
        Color grimoireMp = (Color)typeof(Window_TMGrimoire).GetProperty("BarMp", Flags)!.GetValue(null)!;
        Color grimoireSp = (Color)typeof(Window_TMGrimoire).GetProperty("ResStamina", Flags)!.GetValue(null)!;
        Check.Equal(TMResourcePalette.Mana, grimoireMp, "Grimoire Mana color unified with TMResourcePalette");
        Check.Equal(TMResourcePalette.Stamina, grimoireSp, "Grimoire Stamina color unified with TMResourcePalette");
    }

    private static void AbilityBarDraftUndraftAutoLoadoutsAndBadges(RuntimeFixture f)
    {
        TMAbilityDef MakeDef(string name, float upkeep = 0f)
        {
            var d = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            d.defName = name;
            d.upkeepEnergyCost = upkeep;
            return d;
        }

        var firebolt = MakeDef("TM_Firebolt");
        var heal = MakeDef("TM_Heal");
        var entertain = MakeDef("TM_Entertain", upkeep: 0.2f);

        var profile = new AbilityBarProfile();
        Check.Equal(true, profile.IsEmpty, "fresh profile remains empty");

        int raidLoadout = profile.CreateLoadout("Raid", ["TM_Firebolt"]);
        int colonyLoadout = profile.CreateLoadout("Colony", ["TM_Heal"]);
        profile.DraftedLoadoutIndex = raidLoadout;
        profile.UndraftedLoadoutIndex = colonyLoadout;
        Check.Equal(false, profile.IsEmpty, "profile with auto-loadout bindings is non-empty");

        var (pawn, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
        pawn.drafter = (Pawn_DraftController)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_DraftController));
        GrimoireProgressionTests.Set(pawn.drafter, "pawn", pawn);

        GrimoireProgressionTests.Set(pawn.drafter, "draftedInt", false);
        Check.Equal(true, profile.ShouldShowFor(pawn, heal), "undrafted pawn shows Colony loadout spell");
        Check.Equal(false, profile.ShouldShowFor(pawn, firebolt), "undrafted pawn hides Raid-only spell");

        GrimoireProgressionTests.Set(pawn.drafter, "draftedInt", true);
        Check.Equal(true, profile.ShouldShowFor(pawn, firebolt), "drafted pawn auto-switches to Raid loadout");
        Check.Equal(false, profile.ShouldShowFor(pawn, heal), "drafted pawn hides Colony-only spell");

        // Badge classification: sustained aura vs right-click autocast
        var manaNeed = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", label = "mana" };
        manaNeed.def = TorannMagicDefOf.TM_Mana;
        pawn.needs = (Pawn_NeedsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_NeedsTracker));
        GrimoireProgressionTests.Set(pawn.needs, "pawn", pawn);
        GrimoireProgressionTests.Set(pawn.needs, "needs", new List<Need> { manaNeed });

        var entertainPower = new MagicPower(new List<AbilityUser.AbilityDef> { entertain }) { autocast = true };
        var fireboltPower = new MagicPower(new List<AbilityUser.AbilityDef> { firebolt })
        {
            autocast = true,
            autocasting = new TorannMagic.TMDefs.TM_Autocast { type = TorannMagic.TMDefs.AutocastType.OnTarget, drafted = true }
        };

        Check.Equal(TMGizmoBadgeKind.SustainedActive,
            TMAbilityBarOverlay.ClassifyBadge(pawn, entertain, magic, null, entertainPower, null),
            "Entertain classifies as active sustained aura instead of autocast");
        Check.Equal(TMGizmoBadgeKind.AutocastOn,
            TMAbilityBarOverlay.ClassifyBadge(pawn, firebolt, magic, null, fireboltPower, null),
            "Firebolt classifies as right-click autocast");
    }

    private static void NativeAlertsEligibilityAndSafety(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var (pawn, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);

        var manaNeed = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", label = "mana" };
        manaNeed.def = TorannMagicDefOf.TM_Mana;
        GrimoireProgressionTests.Set(manaNeed, "pawn", pawn);
        GrimoireProgressionTests.Set(manaNeed, "curLevelInt", 0.08f);
        manaNeed.lastGainPct = -0.0005f;
        pawn.needs = (Pawn_NeedsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_NeedsTracker));
        GrimoireProgressionTests.Set(pawn.needs, "pawn", pawn);
        GrimoireProgressionTests.Set(pawn.needs, "needs", new List<Need> { manaNeed });

        Check.Equal(false, TMAlertHelpers.IsUndeadUpkeepCritical(pawn), "no alert without supported undead");
        magic.supportedUndead = new List<Thing> { (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing)) };
        Check.Equal(true, TMAlertHelpers.IsUndeadUpkeepCritical(pawn), "low mana + negative net gain + undead triggers alert");

        magic.MagicData.MagicAbilityPoints = 5;
        Check.Equal(true, TMAlertHelpers.HasActionableClassMilestone(pawn), "4+ unspent ability points triggers Grimoire milestone alert");

        // All 4 native Alert classes safely report Inactive outside Playing state
        var progStateField = typeof(Current).GetField("programStateInt", Flags)!;
        var prevState = Current.ProgramState;
        progStateField.SetValue(null, ProgramState.Entry);
        try
        {
            Alert[] alerts =
            [
                new Alert_TMUndeadUpkeepDeficit(),
                new Alert_TMGolemCritical(),
                new Alert_TMClassMilestoneReady(),
                new Alert_TMArcaneHazardOrLowPortal()
            ];
            foreach (var alert in alerts)
            {
                Check.Equal(false, alert.GetReport().active, alert.GetType().Name + " inactive outside Playing");
                Check.Equal(true, !string.IsNullOrWhiteSpace(alert.GetLabel()), alert.GetType().Name + " has non-empty label");
            }
        }
        finally
        {
            progStateField.SetValue(null, prevState);
        }
    }

    private static void EnemyCatastrophicTelegraphAndDamageInterrupt(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var firestorm = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
        firestorm.defName = "TM_Firestorm";
        firestorm.label = "firestorm";

        Check.Equal(true, TMEnemySpellTelegraph.IsCatastrophicSpell(firestorm), "Firestorm classified as catastrophic");
        Check.Equal(true, TMEnemySpellTelegraph.ResolveDangerRadius(firestorm) >= 6f, "Firestorm danger radius resolved");

        var (raider, raiderMagic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
        var playerFaction = new Faction { def = new FactionDef { defName = "TelePlayer", isPlayer = true }, loadID = 1 };
        var pirateFaction = new Faction { def = new FactionDef { defName = "TelePirate", permanentEnemy = true }, loadID = 2 };
        var rel1 = new FactionRelation { other = pirateFaction, kind = FactionRelationKind.Hostile };
        var rel2 = new FactionRelation { other = playerFaction, kind = FactionRelationKind.Hostile };
        GrimoireProgressionTests.Set(playerFaction, "relations", new List<FactionRelation> { rel1 });
        GrimoireProgressionTests.Set(pirateFaction, "relations", new List<FactionRelation> { rel2 });
        GrimoireProgressionTests.Set(raider, "factionInt", pirateFaction);

        var oldGame = Current.Game;
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
        world.factionManager = new FactionManager();
        world.factionManager.AllFactionsListForReading.Add(playerFaction);
        world.factionManager.AllFactionsListForReading.Add(pirateFaction);
        GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
        GrimoireProgressionTests.Set(game, "worldInt", world);
        Current.Game = game;

        try
        {
            var pawnAbility = new MagicAbility(raiderMagic) { Def = firestorm, CooldownTicksLeft = 0 };

            var verb = (Verb_UseAbility)RuntimeHelpers.GetUninitializedObject(typeof(Verb_UseAbility));
            verb.Ability = pawnAbility;
            verb.caster = raider;

            raider.stances = new Pawn_StanceTracker(raider);
            var targetCell = new LocalTargetInfo(new IntVec3(15, 0, 15));
            var warmup = (Stance_Warmup)RuntimeHelpers.GetUninitializedObject(typeof(Stance_Warmup));
            warmup.stanceTracker = raider.stances;
            warmup.verb = verb;
            warmup.focusTarg = targetCell;
            warmup.ticksLeft = 180;
            raider.stances.curStance = warmup;

            Check.Equal(true, TMEnemySpellTelegraph.TryGetHostileCatastrophicWarmup(raider, out _, out var detectedDef, out var detectedTarg, out int left),
                "active hostile catastrophic warmup detected");
            Check.Same(firestorm, detectedDef, "detected Firestorm def");
            Check.Equal(new IntVec3(15, 0, 15), detectedTarg.Cell, "detected target impact cell");
            Check.Equal(180, left, "detected remaining warmup ticks");

            // Light hit (10 dmg < 22 threshold) accumulates without interrupting
            DamageInfo lightHit = default;
            lightHit.SetAmount(10f);
            Check.Equal(false, TMEnemySpellTelegraph.TryProcessWarmupDamage(raider, lightHit, 10f), "light damage does not interrupt yet");
            Check.Same(warmup, raider.stances.curStance, "warmup continues after light damage");

            // Follow-up heavy hit (+16 dmg => 26 >= 22 threshold) interrupts warmup & applies cooldown!
            DamageInfo heavyHit = default;
            heavyHit.SetAmount(16f);
            Check.Equal(true, TMEnemySpellTelegraph.TryProcessWarmupDamage(raider, heavyHit, 16f), "cumulative heavy damage interrupts catastrophic cast");
            Check.Equal(false, ReferenceEquals(warmup, raider.stances.curStance), "warmup stance cancelled");
            Check.Equal(true, pawnAbility.CooldownTicksLeft >= TMEnemySpellTelegraph.InterruptCooldownTicks, "interrupted ability placed on tactical cooldown");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void SettingsHubPresetsFilterAnd7LanguageParity(RuntimeFixture f)
    {
        Check.Equal(true, SettingsHubDrawer.MatchesFilter("anima", "Anima tree meditation visuals"), "search matches Anima setting");
        Check.Equal(false, SettingsHubDrawer.MatchesFilter("gravcore", "Anima tree meditation visuals"), "search rejects unrelated setting");

        var s = new Settings();
        SettingsHubDrawer.ApplyChallengePreset(s);
        Check.Equal(true, s.AIHardMode, "Challenge preset enables AIHardMode");
        SettingsHubDrawer.ApplyRelaxedPreset(s);
        Check.Equal(false, s.deathRetaliationIsLethal, "Relaxed preset disables lethal death retaliation");
        SettingsHubDrawer.ApplyDefaultPreset(s);
        Check.Equal(1f, s.xpMultiplier, "Default preset restores 1.0x XP");
        Check.Equal(AnimaMeditationMoteMode.Everyone, s.animaMeditationMotes, "Default preset restores Everyone Anima motes");

        // Verify KeyBindingDefs XML
        string kbPath = Path.Combine(f.Repository, "v1.7", "Defs", "KeyBindingDefs", "TM_KeyBindings.xml");
        Check.Equal(true, File.Exists(kbPath), "TM_KeyBindings.xml exists");
        var kbDoc = XDocument.Load(kbPath);
        var kbDefs = kbDoc.Root!.Elements("KeyBindingDef").ToList();
        Check.Equal(13, kbDefs.Count, "3 UI hotkeys + 10 ability slot hotkeys defined");
        Check.Equal(true, kbDefs.All(e => e.Element("defaultKeyCodeA")?.Value == "None"), "all RWoM hotkeys default to None to avoid conflicts");

        // Verify 7-language parity for TM_MegaUpdateUX.xml
        string langRoot = Path.Combine(f.Repository, "v1.7", "Languages");
        string[] languages = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified"];
        var enDoc = XDocument.Load(Path.Combine(langRoot, "English", "Keyed", "TM_MegaUpdateUX.xml"));
        var enKeys = enDoc.Root!.Elements().Select(e => e.Name.LocalName).ToList();
        Check.Equal(true, enKeys.Count >= 45, "English TM_MegaUpdateUX has complete key set");

        foreach (string lang in languages)
        {
            string file = Path.Combine(langRoot, lang, "Keyed", "TM_MegaUpdateUX.xml");
            Check.Equal(true, File.Exists(file), lang + " TM_MegaUpdateUX.xml exists");
            var doc = XDocument.Load(file);
            var map = doc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string key in enKeys)
            {
                Check.Equal(true, map.TryGetValue(key, out string? val) && !string.IsNullOrWhiteSpace(val),
                    $"{lang} translates {key}");
            }
        }
    }

    private static void GrimoireSearchPlanModeAndAtlasShortestPath(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        // 1. Grimoire Search + Plan / Stage SP mode
        var (pawn, magic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
        magic.MagicData.MagicAbilityPoints = 4;
        var firebolt = TorannMagicDefOf.TM_Firebolt ?? f.AddAbility("TM_Firebolt");
        firebolt.label ??= "firebolt";
        var power = magic.MagicData.MagicPowersIF.First(p => p.abilityDef?.defName == "TM_Firebolt" || p.TMabilityDefs.Any(d => d.defName == "TM_Firebolt"));
        power.learned = true;

        var grimoire = GrimoireProgressionTests.Build(pawn);
        grimoire.SpellSearchQuery = "firebolt";
        Check.Equal(true, grimoire.MatchesMagicPowerFilter(power), "search matches Firebolt");
        grimoire.SpellSearchQuery = "nonexistent_xyz";
        Check.Equal(false, grimoire.MatchesMagicPowerFilter(power), "search filters out non-matching spell");
        grimoire.SpellSearchQuery = "";

        var regenStat = magic.MagicData.MagicPowerSkill_global_regen[0];
        int initialLevel = regenStat.level;
        grimoire.PlanModeActive = true;
        grimoire.StageMagicStat(regenStat);
        grimoire.StageMagicStat(regenStat);
        Check.Equal(initialLevel, regenStat.level, "staging does not mutate MagicData before Apply");
        Check.Equal(4, magic.MagicData.MagicAbilityPoints, "real MagicAbilityPoints untouched while staging");
        Check.Equal(2, grimoire.EffectiveAvailableMagicPoints, "effective staged budget reflects 2 staged points");
        Check.Equal(2, grimoire.TotalStagedActionsCount, "2 staged actions tracked");

        grimoire.CommitStagedPlan();
        Check.Equal(initialLevel + 2, regenStat.level, "CommitStagedPlan applies staged upgrades via synced commands");
        Check.Equal(2, magic.MagicData.MagicAbilityPoints, "points deducted after commit");
        Check.Equal(0, grimoire.TotalStagedActionsCount, "staged queue cleared after commit");

        // 2. Colony Atlas Shortest-Path Calculation & 1-Click Path Unlock
        var oldGame = Current.Game;
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        ColonyAtlasGraph.EnsureInitialized();
        var atlas = new GameComponent_ColonyAtlas(game);
        game.components = new List<GameComponent> { atlas };
        Current.Game = game;
        try
        {
            // Find a locked node at hop distance >= 3 from Origin
            var origin = ColonyAtlasGraph.Get(ColonyAtlasGraph.OriginId)!;
            string hop1 = origin.Neighbors[0];
            string hop2 = ColonyAtlasGraph.Get(hop1)!.Neighbors.First(id => id != ColonyAtlasGraph.OriginId);
            string hop3 = ColonyAtlasGraph.Get(hop2)!.Neighbors.First(id => id != hop1 && id != ColonyAtlasGraph.OriginId);

            var (path, totalCost) = atlas.FindShortestLockedPath(hop3);
            Check.Equal(true, path.Count >= 2 && path.Last() == hop3, "FindShortestLockedPath reaches multi-hop target");
            Check.Equal(true, atlas.IsAvailable(path[0]), "first node in shortest path is immediately available");
            Check.Equal(true, totalCost >= path.Count, "totalCost sums path node costs");

            Check.Equal(true, atlas.TryUnlockPath(hop3, freeGodMode: true), "TryUnlockPath unlocks entire shortest route");
            Check.Equal(true, atlas.IsUnlocked(hop3), "multi-hop target node unlocked");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void SettingsAuditAndRehearsalShaderContracts(RuntimeFixture f)
    {
        // 1. 9-language parity for TM_SettingsHubTips.xml
        string langRoot = Path.Combine(f.Repository, "v1.7", "Languages");
        string[] allLangs = ["ChineseSimplified", "English", "Japanese", "Portuguese", "PortugueseBrazilian", "Russian", "Spanish", "Turkish", "Ukrainian"];
        string enFile = Path.Combine(langRoot, "English", "Keyed", "TM_SettingsHubTips.xml");
        Check.Equal(true, File.Exists(enFile), "English TM_SettingsHubTips.xml exists");
        var enKeys = XDocument.Load(enFile).Root!.Elements().Select(e => e.Name.LocalName).ToList();
        Check.Equal(true, enKeys.Count >= 65, $"English TM_SettingsHubTips has full tooltip/card key set ({enKeys.Count})");
        foreach (string lang in allLangs)
        {
            string file = Path.Combine(langRoot, lang, "Keyed", "TM_SettingsHubTips.xml");
            Check.Equal(true, File.Exists(file), lang + " TM_SettingsHubTips.xml exists");
            var map = XDocument.Load(file).Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string key in enKeys)
            {
                Check.Equal(true, map.TryGetValue(key, out string? v) && !string.IsNullOrWhiteSpace(v),
                    $"{lang} TM_SettingsHubTips translates {key}");
            }
        }

        // 2. Runtime wiring for the 3 fixed settings + classIconSize slider alignment
        string srcRoot = Path.Combine(f.Repository, "RimWorldOfMagic", "RimWorldOfMagic");
        string teleportSrc = File.ReadAllText(Path.Combine(srcRoot, "Compatibility", "TM_Teleport.cs"));
        Check.Equal(true, teleportSrc.Contains("cameraSnap") && teleportSrc.Contains("JumpToCurrentMapLoc"),
            "TM_Teleport.Move honors Settings.cameraSnap");

        string actionSrc = File.ReadAllText(Path.Combine(srcRoot, "TM_Action.cs"));
        Check.Equal(true, actionSrc.Contains("deathExplosionRadius"),
            "TM_Action.CreateMagicDeathEffect honors Settings.deathExplosionRadius");

        string mightSrc = File.ReadAllText(Path.Combine(srcRoot, "CompAbilityUserMight.cs"));
        Check.Equal(true, mightSrc.Contains("AIFighterMarking"),
            "CompAbilityUserMight honors Settings.AIFighterMarking");

        string barIconsSrc = File.ReadAllText(Path.Combine(srcRoot, "Utils", "ColonistBarClassIcons.cs"));
        Check.Equal(true, barIconsSrc.Contains("AIFighterMarking"),
            "ColonistBarClassIcons honors Settings.AIFighterMarking independently of AIMarking");

        string hubSrc = File.ReadAllText(Path.Combine(srcRoot, "ModOptions", "SettingsHubDrawer.cs"));
        Check.Equal(true, hubSrc.Contains("0.5f, 2.0f"),
            "SettingsHubDrawer aligns classIconSize slider max to 2.0f");
        Check.Equal(true, !hubSrc.Contains("ActiveTab = SettingsHubTab.EventsAndRetaliation") &&
            Enum.IsDefined(typeof(SettingsHubTab), SettingsHubTab.AetherFlow) &&
            Enum.IsDefined(typeof(SettingsHubTab), SettingsHubTab.EventsAndRetaliation) &&
            Enum.IsDefined(typeof(SettingsHubTab), SettingsHubTab.GolemsAndFactions),
            "SettingsHubTab preserves legacy enum values while consolidating World & Events UI");

        // 3. Spell Rehearsal Shader Stage zone mode resolution
        static TMAbilityDef Def(string name)
        {
            var d = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            d.defName = name;
            return d;
        }
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.DimensionalPortalVortex,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_SummonMinion_Portal")), "portal maps to DimensionalPortalVortex");
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.SwirlingStormVortex,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_Blizzard")), "storm maps to SwirlingStormVortex");
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.BillowingShroudCloud,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_Fog")), "fog maps to BillowingShroudCloud");
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.ChronoGravityDome,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_GravityWell")), "gravity maps to ChronoGravityDome");
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.ShieldDome,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_ShieldOther")), "shield maps to ShieldDome");
        Check.Equal(TorannMagic.Visuals.TM_GpuZoneMode.RadiantTotemNode,
            TM_SpellRehearsalShaderStage.ResolvePreviewZoneMode(Def("TM_Heal")), "heal maps to RadiantTotemNode");
    }

    private static void CustomizableResourceBarColorsAndParity(RuntimeFixture f)
    {
        var prevInstance = Settings.Instance;
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            var s = new Settings();
            Settings.Instance = s;

            // 1. ClampResourceColor & Hex parsing contracts
            Color clamped = Settings.ClampResourceColor(new Color(float.NaN, 1.5f, -0.2f, 0.3f), TMResourcePalette.DefaultMana);
            Check.Equal(TMResourcePalette.DefaultMana.r, clamped.r, "ClampResourceColor falls back on NaN channel");
            Check.Equal(1f, clamped.g, "ClampResourceColor clamps > 1 to 1");
            Check.Equal(0f, clamped.b, "ClampResourceColor clamps < 0 to 0");
            Check.Equal(1f, clamped.a, "ClampResourceColor forces alpha to 1");

            Check.Equal(true, Settings.TryParseHexColor("#ff8800", out Color parsedFull), "Parses #RRGGBB lowercase");
            Check.Equal("#FF8800", Settings.ColorToHex(parsedFull), "Round-trips #FF8800");
            Check.Equal(true, Settings.TryParseHexColor("#0af", out Color parsedShort), "Parses #RGB shorthand");
            Check.Equal("#00AAFF", Settings.ColorToHex(parsedShort), "Expands #0af to #00AAFF");
            Check.Equal(false, Settings.TryParseHexColor("not-a-color", out _), "Rejects invalid hex");

            // 2. Live propagation to TMResourcePalette & Window_TMGrimoire properties
            s.resourceColorMana = new Color(0.80f, 0.20f, 0.90f, 1f);
            s.resourceColorStamina = new Color(0.95f, 0.55f, 0.10f, 1f);
            s.resourceColorPsionic = new Color(0.10f, 0.90f, 0.85f, 1f);
            s.resourceColorHate = new Color(0.45f, 0.05f, 0.55f, 1f);
            s.resourceColorBlood = new Color(0.90f, 0.10f, 0.30f, 1f);
            s.resourceColorChi = new Color(0.20f, 0.85f, 0.40f, 1f);
            s.resourceColorLight = new Color(1.00f, 0.80f, 0.40f, 1f);
            s.resourceColorSpiritOfLight = new Color(0.85f, 0.95f, 0.30f, 1f);
            s.resourceColorSpirit = new Color(0.30f, 0.60f, 0.95f, 1f);
            s.resourceColorHerbs = new Color(0.15f, 0.55f, 0.25f, 1f);
            s.resourceColorNecrotic = new Color(0.50f, 0.35f, 0.85f, 1f);

            Check.Equal(s.resourceColorMana, TMResourcePalette.Mana, "TMResourcePalette.Mana reflects live setting");
            Check.Equal(s.resourceColorStamina, TMResourcePalette.Stamina, "TMResourcePalette.Stamina reflects live setting");
            Check.Equal(s.resourceColorNecrotic, TMResourcePalette.Necrotic, "TMResourcePalette.Necrotic reflects live setting");
            Check.Equal(s.resourceColorMana, (Color)typeof(Window_TMGrimoire).GetProperty("BarMp", Flags)!.GetValue(null)!, "Grimoire BarMp reflects live Mana color");
            Check.Equal(s.resourceColorStamina, (Color)typeof(Window_TMGrimoire).GetProperty("ResStamina", Flags)!.GetValue(null)!, "Grimoire ResStamina reflects live Stamina color");
            Check.Equal(s.resourceColorHate, (Color)typeof(Window_TMGrimoire).GetProperty("ResHate", Flags)!.GetValue(null)!, "Grimoire ResHate reflects live Hate color");
            Check.Equal(s.resourceColorSpirit, (Color)typeof(Window_TMGrimoire).GetProperty("ResSpirit", Flags)!.GetValue(null)!, "Grimoire ResSpirit reflects live Spirit color");

            // 3. Scribe XML round-trip for all 11 colors
            string savePath = Path.Combine(f.WorkingDirectory, "resource-bar-colors.xml");
            try
            {
                Scribe.saver.InitSaving(savePath, "Settings");
                s.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var loaded = new Settings();
            try
            {
                Scribe.loader.InitLoading(savePath);
                loaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.Equal(Settings.ColorToHex(s.resourceColorMana), Settings.ColorToHex(loaded.resourceColorMana), "Mana color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorStamina), Settings.ColorToHex(loaded.resourceColorStamina), "Stamina color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorPsionic), Settings.ColorToHex(loaded.resourceColorPsionic), "Psionic color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorHate), Settings.ColorToHex(loaded.resourceColorHate), "Hate color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorBlood), Settings.ColorToHex(loaded.resourceColorBlood), "Blood color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorChi), Settings.ColorToHex(loaded.resourceColorChi), "Chi color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorLight), Settings.ColorToHex(loaded.resourceColorLight), "Light color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorSpiritOfLight), Settings.ColorToHex(loaded.resourceColorSpiritOfLight), "SpiritOfLight color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorSpirit), Settings.ColorToHex(loaded.resourceColorSpirit), "Spirit color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorHerbs), Settings.ColorToHex(loaded.resourceColorHerbs), "Herbs color saved");
            Check.Equal(Settings.ColorToHex(s.resourceColorNecrotic), Settings.ColorToHex(loaded.resourceColorNecrotic), "Necrotic color saved");

            // 4. ResetResourceBarColors restores exact defaults
            loaded.ResetResourceBarColors();
            Check.Equal(Settings.ColorToHex(TMResourcePalette.DefaultMana), Settings.ColorToHex(loaded.resourceColorMana), "Reset restores Mana");
            Check.Equal(Settings.ColorToHex(TMResourcePalette.DefaultStamina), Settings.ColorToHex(loaded.resourceColorStamina), "Reset restores Stamina");
            Check.Equal(Settings.ColorToHex(TMResourcePalette.DefaultNecrotic), Settings.ColorToHex(loaded.resourceColorNecrotic), "Reset restores Necrotic");

            // 5. All 9 TM_SettingsHubTips.xml files share exact key parity including resource color keys
            string[] langs = { "English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "Turkish", "Japanese", "ChineseSimplified" };
            HashSet<string>? baseline = null;
            foreach (string lang in langs)
            {
                string xmlPath = Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_SettingsHubTips.xml");
                var doc = XDocument.Load(xmlPath);
                var keys = doc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet(StringComparer.Ordinal);
                Check.Equal(true, keys.Contains("TM_SettingsSub_ResourceColors") && keys.Contains("TM_ResColor_Mana") && keys.Contains("TM_ResColor_Necrotic"),
                    $"{lang} contains resource color translation keys");
                if (baseline == null) baseline = keys;
                else
                {
                    var missing = baseline.Except(keys).ToList();
                    var extra = keys.Except(baseline).ToList();
                    Check.Equal(0, missing.Count + extra.Count, $"{lang} TM_SettingsHubTips.xml key parity (missing: {string.Join(",", missing)}, extra: {string.Join(",", extra)})");
                }
            }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
            Settings.Instance = prevInstance;
        }
    }

    private static void ArcaneProstheticsBodyModderAndRingsOnMagicArms(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        // 1. Default XML flag: TM_ArcaneAddedPartBase sets countsAsAddedPartOrImplant=true
        string implantsXml = File.ReadAllText(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/Hediffs_MagicalImplants.xml"));
        var doc = XDocument.Parse(implantsXml);
        var baseDef = doc.Root!.Elements("HediffDef").First(e => (string?)e.Attribute("Name") == "TM_ArcaneAddedPartBase");
        Check.Equal("true", baseDef.Element("countsAsAddedPartOrImplant")?.Value?.Trim().ToLowerInvariant(),
            "TM_ArcaneAddedPartBase defaults countsAsAddedPartOrImplant=true");

        // Druid Regrowth must remain natural (no countsAsAddedPartOrImplant=true)
        string regrowthXml = File.ReadAllText(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/HediffDefs_DruidRegrowth.xml"));
        Check.Equal(false, regrowthXml.Contains("<countsAsAddedPartOrImplant>true</countsAsAddedPartOrImplant>"),
            "Druid regrowth remains natural (not artificial)");

        // 2. Settings default + Scribe round-trip + live ApplyArtificialPartSetting contract
        var prev = Settings.Instance;
        var s = new Settings();
        Settings.Instance = s;
        try
        {
            Check.Equal(true, s.magicalProstheticsCountAsArtificial, "magicalProstheticsCountAsArtificial defaults to true");
            s.magicalProstheticsCountAsArtificial = false;
            string savePath = Path.Combine(f.WorkingDirectory, "arcane-prosthetic-settings.xml");
            try
            {
                Scribe.saver.InitSaving(savePath, "Settings");
                s.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var loaded = new Settings();
            try
            {
                Scribe.loader.InitLoading(savePath);
                loaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(false, loaded.magicalProstheticsCountAsArtificial, "magicalProstheticsCountAsArtificial round-trips false");

            // Check live HediffDef mutation via ArcaneProstheticRules
            var magicArmDef = new HediffDef
            {
                defName = "TM_RunicMageArmHD",
                countsAsAddedPartOrImplant = true,
                comps = [new TorannMagic.Implants.HediffCompProperties_ArcaneImplant()]
            };
            var regrowthDef = new HediffDef
            {
                defName = "TM_StandardRegrowth",
                countsAsAddedPartOrImplant = false,
                comps = []
            };
            var allHediffs = DefDatabase<HediffDef>.AllDefsListForReading;
            bool addedArm = !allHediffs.Contains(magicArmDef);
            bool addedRegrowth = !allHediffs.Contains(regrowthDef);
            if (addedArm) allHediffs.Add(magicArmDef);
            if (addedRegrowth) allHediffs.Add(regrowthDef);
            try
            {
                TorannMagic.Implants.ArcaneProstheticRules.ApplyArtificialPartSetting(false);
                Check.Equal(false, magicArmDef.countsAsAddedPartOrImplant, "Toggle false marks crafted arcane prosthetic as natural");
                Check.Equal(false, regrowthDef.countsAsAddedPartOrImplant, "Druid regrowth unaffected when toggle false");

                TorannMagic.Implants.ArcaneProstheticRules.ApplyArtificialPartSetting(true);
                Check.Equal(true, magicArmDef.countsAsAddedPartOrImplant, "Toggle true marks crafted arcane prosthetic as artificial");
                Check.Equal(false, regrowthDef.countsAsAddedPartOrImplant, "Druid regrowth remains natural when toggle true");
            }
            finally
            {
                if (addedArm) allHediffs.Remove(magicArmDef);
                if (addedRegrowth) allHediffs.Remove(regrowthDef);
            }

            // 3. Hand artifacts / rings remain wearable on articulated Magic Arms (matching side)
            var leftHandGroup = new BodyPartGroupDef { defName = "LeftHand" };
            var rightHandGroup = new BodyPartGroupDef { defName = "RightHand" };
            var leftHand = new BodyPartRecord { groups = [leftHandGroup], parts = [] };
            var rightHand = new BodyPartRecord { groups = [rightHandGroup], parts = [] };
            var leftShoulder = new BodyPartRecord { parts = [leftHand], groups = [] };
            var rightShoulder = new BodyPartRecord { parts = [rightHand], groups = [] };
            leftHand.parent = leftShoulder;
            rightHand.parent = rightShoulder;

            var (pawn, _, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            var hset = new HediffSet(pawn);
            GrimoireProgressionTests.Set(pawn.health, "hediffSet", hset);

            var ringDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            ringDef.defName = "TM_Artifact_RingOfKeenIntellect";
            ringDef.apparel = new ApparelProperties { bodyPartGroups = [rightHandGroup] };

            var leftFocusDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            leftFocusDef.defName = "TM_Artifact_Jade";
            leftFocusDef.apparel = new ApparelProperties { bodyPartGroups = [leftHandGroup] };

            // No magic arms -> false
            Check.Equal(false, TorannMagic.Implants.ArcaneProstheticRules.ShouldAllowHandArtifactWear(pawn, ringDef),
                "No magic arm does not override HasPartsToWear");

            // Left magic arm only -> LeftHand true, RightHand false
            var leftArmHediff = new Hediff_AddedPart { pawn = pawn, def = magicArmDef, Part = leftShoulder };
            hset.hediffs.Add(leftArmHediff);
            Check.Equal(true, TorannMagic.Implants.ArcaneProstheticRules.ShouldAllowHandArtifactWear(pawn, leftFocusDef),
                "Left magic arm allows LeftHand artifact");
            Check.Equal(false, TorannMagic.Implants.ArcaneProstheticRules.ShouldAllowHandArtifactWear(pawn, ringDef),
                "Left magic arm alone does not allow RightHand ring");

            // Both magic arms -> RightHand ring allowed!
            var aetherArmDef = new HediffDef { defName = "TM_AetherMageArmHD" };
            var rightArmHediff = new Hediff_AddedPart { pawn = pawn, def = aetherArmDef, Part = rightShoulder };
            hset.hediffs.Add(rightArmHediff);
            Check.Equal(true, TorannMagic.Implants.ArcaneProstheticRules.ShouldAllowHandArtifactWear(pawn, ringDef),
                "Two magic arms allow RightHand ring without removing it");

            // Missing right shoulder -> rejected!
            var missingShoulder = new Hediff_MissingPart { pawn = pawn, Part = rightShoulder };
            hset.hediffs.Add(missingShoulder);
            Check.Equal(false, TorannMagic.Implants.ArcaneProstheticRules.ShouldAllowHandArtifactWear(pawn, ringDef),
                "Missing shoulder disallows ring");
        }
        finally
        {
            Settings.Instance = prev;
        }
    }

    private static void HollowGolemDraftStateAndKureExplorerScrolls(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        // 1. Hollow Golem cached verb command refreshes cleanly across Undrafted -> Drafted -> Undrafted -> Non-player
        var prevGame = Current.Game;
        var prevLang = LanguageDatabase.activeLanguage;
        var prevDefaultLang = LanguageDatabase.defaultLanguage;
        try
        {
            var lang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            lang.folderName = "English";
            lang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["IsNotDrafted"] = new LoadedLanguage.KeyedReplacement { key = "IsNotDrafted", value = "{0} is not drafted" },
                ["CannotOrderNonControlled"] = new LoadedLanguage.KeyedReplacement { key = "CannotOrderNonControlled", value = "Cannot order non-controlled" },
                ["IsIncapableOfViolence"] = new LoadedLanguage.KeyedReplacement { key = "IsIncapableOfViolence", value = "{0} is incapable of violence" },
            };
            GrimoireProgressionTests.Set(lang, "dataIsLoaded", true);
            GrimoireProgressionTests.Set(lang, "workerInt", new LanguageWorker_English());
            LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = lang;

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            game.questManager = new QuestManager();
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            var playerFaction = (Faction)RuntimeHelpers.GetUninitializedObject(typeof(Faction));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
            GrimoireProgressionTests.Set(game, "worldInt", world);
            Current.Game = game;

            var golem = (TorannMagic.Golems.TMHollowGolem)RuntimeHelpers.GetUninitializedObject(typeof(TorannMagic.Golems.TMHollowGolem));
            var golemDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            golemDef.race = new RaceProperties { intelligence = Intelligence.ToolUser };
            golemDef.comps = [];
            golem.def = golemDef;
            golem.kindDef = new PawnKindDef();
            golem.Name = new NameSingle("Hollow");
            var drafter = (Pawn_DraftController)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_DraftController));
            GrimoireProgressionTests.Set(drafter, "pawn", golem);
            GrimoireProgressionTests.Set(drafter, "draftedInt", false);
            golem.drafter = drafter;
            golem.story = new Pawn_StoryTracker(golem) { traits = new TraitSet(golem) };
            golem.health = new Pawn_HealthTracker(golem);
            GrimoireProgressionTests.Set(golem, "factionInt", playerFaction);

            var verb = (Verb)RuntimeHelpers.GetUninitializedObject(typeof(Verb_Shoot));
            verb.caster = golem;
            var cmd = (Command_VerbTarget)RuntimeHelpers.GetUninitializedObject(typeof(Command_VerbTarget));
            cmd.verb = verb;
            golem.verbCommands = new Dictionary<Verb, Command_VerbTarget> { { verb, cmd } };

            // Initially undrafted -> disabled
            var first = golem.GetCommandVerbs(verb);
            Check.Equal(true, ReferenceEquals(cmd, first), "Reuses cached Command_VerbTarget");
            Check.Equal(true, first.Disabled, "Undrafted Hollow Golem verb gizmo is disabled");

            // Now draft -> must become enabled immediately!
            GrimoireProgressionTests.Set(drafter, "draftedInt", true);
            var draftedCmd = golem.GetCommandVerbs(verb);
            Check.Equal(false, draftedCmd.Disabled, "Drafted Hollow Golem verb gizmo refreshes to enabled");
            Check.Equal(null, draftedCmd.disabledReason, "Drafted Hollow Golem verb gizmo clears disabledReason");

            // Undraft again -> must disable again!
            GrimoireProgressionTests.Set(drafter, "draftedInt", false);
            var undraftedAgain = golem.GetCommandVerbs(verb);
            Check.Equal(true, undraftedAgain.Disabled, "Undrafted again Hollow Golem verb gizmo disables");

            // Non-player faction while drafted -> disabled
            GrimoireProgressionTests.Set(drafter, "draftedInt", true);
            GrimoireProgressionTests.Set(golem, "factionInt", (Faction?)null);
            var nonPlayerCmd = golem.GetCommandVerbs(verb);
            Check.Equal(true, nonPlayerCmd.Disabled, "Non-player Hollow Golem verb gizmo is disabled even when drafted");
        }
        finally
        {
            Current.Game = prevGame;
            LanguageDatabase.activeLanguage = prevLang;
            LanguageDatabase.defaultLanguage = prevDefaultLang;
        }

        // 2. Kure Explorer (empty classMageAbilities, learnableSpells = [SpellOf_FoldReality]) in Beta Progression
        var explorerTrait = new TraitDef { defName = "TM_Explorer", label = "Explorer", degreeDatas = [new TraitDegreeData { degree = 4, label = "Explorer" }] };
        var foldScroll = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        foldScroll.defName = "SpellOf_FoldReality";
        var fadeScroll = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        fadeScroll.defName = "SpellOf_FadeEmotions";
        var brandScroll = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        brandScroll.defName = "SpellOf_BrandSiphon";
        var unlistedScroll = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        unlistedScroll.defName = "SpellOf_UnlistedTest";
        var herbalSkillScroll = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        herbalSkillScroll.defName = "SkillOf_HerbalClarity";

        TMAbilityDef NewAbility(string defName, ThingDef? learnItem = null, bool shouldInitialize = false)
        {
            var ab = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            ab.defName = defName;
            ab.learnItem = learnItem;
            ab.shouldInitialize = shouldInitialize;
            return ab;
        }

        var foldAbility = NewAbility("TM_FoldReality", foldScroll, true);
        var fadeAbility = NewAbility("TM_FadeEmotions", fadeScroll, true);
        var brandAbility = NewAbility("TM_SiphonBrand", brandScroll, true);
        var explorerCls = new TorannMagic.TMDefs.TM_CustomClass
        {
            classTrait = explorerTrait,
            traitDegree = 4,
            isMage = true,
            isFighter = true,
            canLearnCantrips = true,
            classMageAbilities = new List<TMAbilityDef>(),
            classFighterAbilities = new List<TMAbilityDef>(),
            learnableSpells = new List<ThingDef> { foldScroll, fadeScroll, brandScroll },
            learnableSkills = new List<ThingDef> { herbalSkillScroll }
        };

        var prevCustom = TM_ClassUtility.CustomClasses;
        try
        {
            TM_ClassUtility.CustomClasses = new List<TorannMagic.TMDefs.TM_CustomClass> { explorerCls };

            var (pawn, magic, might) = GrimoireProgressionTests.PawnWithComps(true, true);
            // Simulate Beta Progression enrollment with customClass == null (gene-inherited / multi-class path)
            magic.customClass = null;
            might.customClass = null;
            var progComp = new TorannMagic.ClassProgression.CompClassProgression { parent = pawn };
            pawn.AllComps.Add(progComp);
            progComp.BeginNewProgression(TorannMagic.ClassProgression.Vocation.WarriorMage);
            Check.Equal(true, progComp.State!.TryAddFoundation("custom.TM_Explorer", TorannMagic.ClassProgression.DisciplineDomain.WarriorMage),
                "Adds Explorer as Beta Progression custom discipline");

            var foldPower = new MagicPower(new List<AbilityUser.AbilityDef> { foldAbility }) { learned = false };
            magic.MagicData.MagicPowersA.Add(foldPower);

            Check.Equal(true, TorannMagic.ClassProgression.CustomClassProgression.CanLearnCustomScroll(pawn, foldScroll),
                "Explorer custom discipline allows SpellOf_FoldReality scroll");
            Check.Equal(true, TorannMagic.ClassProgression.CustomClassProgression.CanLearnCustomScroll(pawn, fadeScroll),
                "Explorer custom discipline allows SpellOf_FadeEmotions scroll");
            Check.Equal(true, TorannMagic.ClassProgression.CustomClassProgression.CanLearnCustomScroll(pawn, brandScroll),
                "Explorer custom discipline allows SpellOf_BrandSiphon scroll");
            Check.Equal(false, TorannMagic.ClassProgression.CustomClassProgression.CanLearnCustomScroll(pawn, unlistedScroll),
                "Explorer custom discipline rejects unlisted restricted scroll");
            Check.Equal(true, ReferenceEquals(explorerCls, TorannMagic.ClassProgression.CustomClassProgression.ResolveScrollCustomClass(pawn, magic, foldScroll)),
                "ResolveScrollCustomClass finds Explorer even when magic.customClass is null");
            Check.Equal(true, ReferenceEquals(explorerCls, TorannMagic.ClassProgression.CustomClassProgression.ResolveSkillCustomClass(pawn, might, herbalSkillScroll)),
                "ResolveSkillCustomClass finds Explorer even when might.customClass is null");
            Check.Equal(true, TorannMagic.ClassProgression.ClassSpellAccess.CanLearnFromScroll(pawn, foldPower, foldScroll),
                "ClassSpellAccess.CanLearnFromScroll allows Explorer to learn Gateway in Beta Progression");

            // Ensure FadeEmotions and BrandSiphon also pass ClassSpellAccess when registered as standalone custom powers
            var brandNames = new[] { "TM_AwarenessBrand", "TM_EmotionBrand", "TM_FitnessBrand", "TM_ProtectionBrand", "TM_SiphonBrand", "TM_VitalityBrand" };
            var prevAbilities = DefDatabase<TMAbilityDef>.AllDefsListForReading.ToArray();
            var prevCustomDefs = DefDatabase<TM_CustomPowerDef>.AllDefsListForReading.ToArray();
            var prevFade = TorannMagicDefOf.TM_FadeEmotions;
            try
            {
                void RegisterStandalone(TMAbilityDef ab)
                {
                    // Remove any pre-existing test stub with the same defName so DefDatabase resolves unambiguously
                    var existingAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail(ab.defName);
                    if (existingAb != null)
                    {
                        var keepAb = DefDatabase<TMAbilityDef>.AllDefsListForReading.Where(x => x.defName != ab.defName).ToArray();
                        DefDatabase<TMAbilityDef>.Clear();
                        foreach (var x in keepAb) DefDatabase<TMAbilityDef>.Add(x);
                    }
                    var existingCp = DefDatabase<TM_CustomPowerDef>.GetNamedSilentFail(ab.defName);
                    if (existingCp != null)
                    {
                        var keepCp = DefDatabase<TM_CustomPowerDef>.AllDefsListForReading.Where(x => x.defName != ab.defName).ToArray();
                        DefDatabase<TM_CustomPowerDef>.Clear();
                        foreach (var x in keepCp) DefDatabase<TM_CustomPowerDef>.Add(x);
                    }
                    var cp = new TM_CustomPowerDef { defName = ab.defName, customPower = new TorannMagic.TMDefs.TM_CustomPower { forMage = true, abilityDefs = new List<AbilityUser.AbilityDef> { ab }, skills = new List<TorannMagic.TMDefs.TM_CustomSkill>() } };
                    DefDatabase<TMAbilityDef>.Add(ab);
                    DefDatabase<TM_CustomPowerDef>.Add(cp);
                }

                TorannMagicDefOf.TM_FadeEmotions = fadeAbility;
                RegisterStandalone(fadeAbility);
                foreach (var bn in brandNames)
                {
                    RegisterStandalone(bn == "TM_SiphonBrand" ? brandAbility : NewAbility(bn));
                }
                TM_Data.ResetDefinitionCaches();
                var fadeOwner = TorannMagic.ClassProgression.EmpathOwners.FadeOwner(magic.MagicData);
                var brandOwner = TorannMagic.ClassProgression.GolemancerBrands.ScrollOwner(magic.MagicData, brandScroll);
                string diag = $"ab={DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_FadeEmotions") == fadeAbility}, " +
                              $"cp={DefDatabase<TM_CustomPowerDef>.GetNamedSilentFail("TM_FadeEmotions")?.customPower?.abilityDefs?[0] == fadeAbility}, " +
                              $"cpCnt={DefDatabase<TM_CustomPowerDef>.AllDefsListForReading.Count(d => d.customPower?.abilityDefs?.Contains(fadeAbility) == true)}, " +
                              $"stCnt={magic.MagicData.MagicPowersCustomStandalone.Count}, " +
                              $"mCnt={magic.MagicData.MagicPowersCustomStandalone.Count(p => p?.TMabilityDefs?.Count == 1 && p.TMabilityDefs[0] == fadeAbility)}";
                Check.Equal(true, fadeOwner != null, $"FadeEmotions standalone owner resolved ({diag})");
                Check.Equal(true, brandOwner != null, "BrandSiphon standalone owner resolved");
                Check.Equal(true, TorannMagic.ClassProgression.ClassSpellAccess.CanLearnFromScroll(pawn, fadeOwner!, fadeScroll),
                    "ClassSpellAccess.CanLearnFromScroll allows Explorer to learn SpellOf_FadeEmotions");
                Check.Equal(true, TorannMagic.ClassProgression.ClassSpellAccess.CanLearnFromScroll(pawn, brandOwner!, brandScroll),
                    "ClassSpellAccess.CanLearnFromScroll allows Explorer to learn SpellOf_BrandSiphon");
                Check.Equal(false, TorannMagic.ClassProgression.ClassSpellAccess.CanLearnFromScroll(pawn, fadeOwner!, unlistedScroll),
                    "ClassSpellAccess.CanLearnFromScroll rejects mismatched scroll for FadeEmotions");
            }
            finally
            {
                TorannMagicDefOf.TM_FadeEmotions = prevFade;
                DefDatabase<TMAbilityDef>.Clear();
                foreach (var ab in prevAbilities) DefDatabase<TMAbilityDef>.Add(ab);
                DefDatabase<TM_CustomPowerDef>.Clear();
                foreach (var cp in prevCustomDefs) DefDatabase<TM_CustomPowerDef>.Add(cp);
                TM_Data.ResetDefinitionCaches();
            }
        }
        finally
        {
            TM_ClassUtility.CustomClasses = prevCustom;
        }
    }
}
