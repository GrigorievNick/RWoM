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
using TorannMagic.ClassProgression;
using Verse;
using Verse.AI;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class SupportClassSpecializationsTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("SupportSpecializations.XmlIconsAndSevenLanguageKeyedCoverage", XmlIconsAndLocalizations);
        yield return new("SupportSpecializations.BardRepertoireFinaleAndDiplomaticConcert", BardMechanics);
        yield return new("SupportSpecializations.PriestWardsInterceptionSanctuaryAndPrayer", PriestMechanics);
        yield return new("SupportSpecializations.EmpathCalmBurdenKindlePassionAndSafeSymbiosis", EmpathMechanics);
        yield return new("SupportSpecializations.EnchanterRunesSidearmSwapAndArcaneArtifice", EnchanterMechanics);
        yield return new("SupportSpecializations.MartialCommanderFocusFireAndApothecaryBrewSaveRoundTrip", MartialAndSaveMechanics);
    }

    private static readonly string[] ExpectedIcons =
    {
        "bard_repertoire.png", "bard_finale.png", "bard_concert.png",
        "priest_ward.png", "priest_prayer.png",
        "empath_calm.png", "empath_burden.png", "empath_kindle.png",
        "enchanter_rune.png", "enchanter_artifice.png",
        "commander_focus.png", "apothecary_brew.png"
    };

    private static readonly string[] SupportHediffNames =
    {
        "TM_BardCadence_WorkHD", "TM_BardCadence_RestHD", "TM_BardCadence_MarksmanHD", "TM_BardCadence_BastionHD",
        "TM_BardFinaleResolveHD", "TM_BardEnvoyHD",
        "TM_PriestWardLifeHD", "TM_PriestWardPurityHD", "TM_PriestGraceHD",
        "TM_PriestSanctuaryHD", "TM_PriestHallowedAweHD", "TM_PriestReliefHD",
        "TM_EmpathKindledPassionHD", "TM_SymbiosisSurgeHD", "TM_SymbiosisBacklashHD",
        "TM_ArmorEnchantment_AegisHD", "TM_EnchanterArtificeBuffHD",
        "TM_CommanderFocusMarkHD", "TM_CommanderSpotterBuffHD",
        "TM_ApothecaryInfusionHD"
    };

    private static readonly string[] SupportThoughtNames =
    {
        "TM_BardRestBalladTD", "TM_BardCaptiveSongTD", "TM_PriestReliefTD",
        "TM_EmpathSoothingTD", "TM_EmpathBurdenLiftedTD", "TM_EmpathSharedBurdenTD",
        "TM_ApothecaryTeaTD"
    };

    private static void XmlIconsAndLocalizations(RuntimeFixture f)
    {
        var hediffsXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/Hediffs_SupportSpecializations.xml"));
        var definedHediffs = hediffsXml.Root!.Elements("HediffDef")
            .Where(e => e.Element("defName") != null)
            .Select(e => e.Element("defName")!.Value)
            .ToHashSet();
        foreach (var h in SupportHediffNames)
            Check.Equal(true, definedHediffs.Contains(h), "HediffDef defined in XML: " + h);

        var thoughtsXml = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThoughtDefs/Thoughts_SupportSpecializations.xml"));
        var definedThoughts = thoughtsXml.Root!.Elements("ThoughtDef")
            .Select(e => e.Element("defName")!.Value)
            .ToHashSet();
        foreach (var t in SupportThoughtNames)
            Check.Equal(true, definedThoughts.Contains(t), "ThoughtDef defined in XML: " + t);

        // Verify all 12 128x128 32-bit RGBA PNG icons
        string uiDir = Path.Combine(f.Repository, "v1.7/Textures/UI");
        foreach (var iconFile in ExpectedIcons)
        {
            string full = Path.Combine(uiDir, iconFile);
            Check.Equal(true, File.Exists(full), "UI icon exists: " + iconFile);
            byte[] bytes = File.ReadAllBytes(full);
            Check.Equal((byte)0x89, bytes[0], iconFile + " PNG signature");
            int width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
            int height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
            byte bitDepth = bytes[24];
            byte colorType = bytes[25];
            Check.Equal(128, width, iconFile + " width 128");
            Check.Equal(128, height, iconFile + " height 128");
            Check.Equal((byte)8, bitDepth, iconFile + " 8-bit channel depth");
            Check.Equal((byte)6, colorType, iconFile + " 32-bit RGBA color type 6");
        }

        // Verify 7-language Keyed parity + RU DefInjected coverage
        var enKeys = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages/English/Keyed/TM_SupportSpecializations.xml"))
            .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        Check.Equal(true, enKeys.Count >= 75, "English keyed entries count");
        foreach (var lang in new[] { "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified" })
        {
            var langKeys = XDocument.Load(Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_SupportSpecializations.xml"))
                .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
            Check.Equal(enKeys.Count, langKeys.Count, lang + " keyed count matches English");
            foreach (var k in enKeys)
                Check.Equal(true, langKeys.Contains(k), lang + " contains key " + k);
        }

        var ruHediffs = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages/Russian/DefInjected/HediffDef/TM_SupportSpecializations.xml"))
            .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        foreach (var h in SupportHediffNames)
        {
            Check.Equal(true, ruHediffs.Contains(h + ".label"), "RU Hediff label: " + h);
            Check.Equal(true, ruHediffs.Contains(h + ".description"), "RU Hediff desc: " + h);
        }

        var ruThoughts = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages/Russian/DefInjected/ThoughtDef/TM_SupportSpecializations.xml"))
            .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        foreach (var t in SupportThoughtNames)
        {
            Check.Equal(true, ruThoughts.Contains(t + ".stages.0.label"), "RU Thought label: " + t);
            Check.Equal(true, ruThoughts.Contains(t + ".stages.0.description"), "RU Thought desc: " + t);
        }
    }

    private sealed class SupportSandbox : IDisposable
    {
        private readonly Game previousGame = Current.Game;
        private readonly FieldInfo mainThreadField = typeof(UnityData).GetField("mainThreadId", BindingFlags.Static | BindingFlags.NonPublic)!;
        private readonly object? previousMainThread;
        private readonly HediffDef[] oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        private readonly ThoughtDef[] oldThoughts = DefDatabase<ThoughtDef>.AllDefsListForReading.ToArray();
        private readonly ClassDisciplineDef[] oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        private readonly PawnCapacityDef[] oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        private readonly DesignationDef[] oldDesignations = DefDatabase<DesignationDef>.AllDefsListForReading.ToArray();
        private readonly DamageDef oldCut = DamageDefOf.Cut;
        private readonly NeedDef oldManaDef = TorannMagicDefOf.TM_Mana;
        private readonly NeedDef oldStaminaDef = TorannMagicDefOf.TM_Stamina;
        private readonly object harmony;
        private readonly string patchId = "rwom.support.sandbox." + Guid.NewGuid();

        public readonly Game Game;
        public readonly Map Map;
        public readonly Faction PlayerFaction;
        public readonly Faction GuestFaction;
        public readonly Faction HostileFaction;
        private int nextId = 91000;

        private static bool SkipPhysiology() => false;

        public SupportSandbox(RuntimeFixture f)
        {
            previousMainThread = mainThreadField.GetValue(null);
            mainThreadField.SetValue(null, Environment.CurrentManagedThreadId);
            LoadBaseDefinitions(f);
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "SupportSandboxCapacity" });
            if (DefDatabase<DesignationDef>.DefCount == 0)
                DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "SupportSandboxDesignation" });
            DamageDefOf.Cut ??= new DamageDef { defName = "Cut", harmsHealth = true };
            RegisterSupportDefs();

            var assembly = Assembly.Load("0Harmony");
            harmony = Activator.CreateInstance(assembly.GetType("HarmonyLib.Harmony")!, patchId)!;
            var hook = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(SupportSandbox).GetMethod(nameof(SkipPhysiology), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,
                new object?[] { typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!, hook, null, null, null });

            Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Game, "tickManager", new TickManager());
            Set(Game, "uniqueIDsManager", new UniqueIDsManager());
            Set(Game, "questManager", new QuestManager());
            Set(Game, "components", new List<GameComponent> { new GameComponent_SupportSpecializations(Game) });
            Current.Game = Game;

            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            Set(Game, "worldInt", world);

            PlayerFaction = new Faction { loadID = 1, def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
            GuestFaction = new Faction { loadID = 2, def = new FactionDef { defName = "FriendlyOutlander" } };
            HostileFaction = new Faction { loadID = 3, def = new FactionDef { defName = "PirateBand" } };
            Set(PlayerFaction, "relations", new List<FactionRelation>
            {
                new() { other = GuestFaction, kind = FactionRelationKind.Neutral, baseGoodwill = 10 },
                new() { other = HostileFaction, kind = FactionRelationKind.Hostile, baseGoodwill = -100 }
            });
            Set(GuestFaction, "relations", new List<FactionRelation>
            {
                new() { other = PlayerFaction, kind = FactionRelationKind.Neutral, baseGoodwill = 10 }
            });
            Set(HostileFaction, "relations", new List<FactionRelation>
            {
                new() { other = PlayerFaction, kind = FactionRelationKind.Hostile, baseGoodwill = -100 }
            });
            world.factionManager.AllFactionsListForReading.AddRange(new[] { PlayerFaction, GuestFaction, HostileFaction });
            Set(world.factionManager, "ofPlayer", PlayerFaction);

            Map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            Map.info = new MapInfo { Size = new IntVec3(40, 1, 40) };
            Map.events = new MapEvents(Map);
            Map.haulDestinationManager = new HaulDestinationManager(Map);
            Map.listerMergeables = new ListerMergeables(Map);
            Map.designationManager = new DesignationManager(Map);
            Map.autoSlaughterManager = new AutoSlaughterManager(Map);
            Map.mapPawns = new MapPawns(Map);
            Set(Game, "maps", new List<Map> { Map });
            Set(Game.tickManager, "ticksGameInt", 10000);
        }

        private static void RegisterSupportDefs()
        {
            foreach (var name in SupportHediffNames.Concat(new[] { "TM_EntertainingHD", "TM_SingBattleHymnHD", "TM_BattleHymnHD", "FoodPoisoning" }))
            {
                if (DefDatabase<HediffDef>.GetNamedSilentFail(name) != null) continue;
                var comps = new List<HediffCompProperties>();
                if (name == "TM_PriestWardLifeHD" || name == "TM_PriestWardPurityHD")
                    comps.Add(new HediffCompProperties { compClass = typeof(HediffComp_PriestWard) });
                if (name == "TM_ArmorEnchantment_AegisHD")
                    comps.Add(new HediffCompProperties { compClass = typeof(HediffComp_EnchantedWeapon) });
                comps.Add(new HediffCompProperties_Disappears { disappearsAfterTicks = new IntRange(900, 900) });
                DefDatabase<HediffDef>.Add(new HediffDef
                {
                    defName = name,
                    label = name,
                    hediffClass = typeof(HediffWithComps),
                    initialSeverity = 0.5f,
                    maxSeverity = 10f,
                    comps = comps
                });
            }
            if (HediffDefOf.FoodPoisoning == null)
                HediffDefOf.FoodPoisoning = DefDatabase<HediffDef>.GetNamed("FoodPoisoning");

            foreach (var t in SupportThoughtNames.Concat(new[] { "TM_EntertainedTD", "SupportHeavyGriefTD" }))
            {
                if (DefDatabase<ThoughtDef>.GetNamedSilentFail(t) != null) continue;
                float mood = t == "SupportHeavyGriefTD" ? -15f : (t == "TM_EmpathSharedBurdenTD" ? -6f : 6f);
                DefDatabase<ThoughtDef>.Add(new ThoughtDef
                {
                    defName = t,
                    thoughtClass = typeof(Thought_Memory),
                    durationDays = 1f,
                    stackLimit = 2,
                    stages = new List<ThoughtStage> { new() { label = t, description = t, baseMoodEffect = mood } }
                });
            }
        }

        public (Pawn pawn, CompAbilityUserMagic magic, CompAbilityUserMight might, CompClassProgression prog) MakePawn(
            bool withMagic,
            bool withMight,
            Faction faction,
            IntVec3 pos,
            string disciplineId = null,
            InitiationStage stage = InitiationStage.Foundation)
        {
            var created = PawnWithComps(withMagic, withMight);
            var pawn = created.pawn;
            pawn.thingIDNumber = nextId++;
            pawn.Name = new NameSingle("Pawn" + pawn.thingIDNumber);
            pawn.kindDef = new PawnKindDef { defName = "SupportTestKind" };
            pawn.def.race.intelligence = Intelligence.Humanlike;
            pawn.def.race.lifeStageAges = new List<LifeStageAge> { new() { def = new LifeStageDef { defName = "Adult", healthScaleFactor = 1f }, minAge = 0f } };
            pawn.ageTracker = new Pawn_AgeTracker(pawn) { AgeBiologicalTicks = 25L * 3600000L };
            pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "Torso", hitPoints = 40 } } };
            pawn.mindState = new Pawn_MindState(pawn) { mentalStateHandler = new MentalStateHandler(pawn) };
            pawn.guest = new Pawn_GuestTracker(pawn);
            pawn.stances = new Pawn_StanceTracker(pawn);
            pawn.jobs = new Pawn_JobTracker(pawn);
            pawn.equipment = new Pawn_EquipmentTracker(pawn);
            pawn.inventory = new Pawn_InventoryTracker(pawn);
            pawn.skills = new Pawn_SkillTracker(pawn);

            var moodNeed = new Need_Mood(pawn) { def = new NeedDef { defName = "Mood" } };
            moodNeed.thoughts = new ThoughtHandler(pawn);
            Set(moodNeed, "curLevelInt", 0.85f);
            pawn.needs.AllNeeds.Add(moodNeed);
            Set(pawn.needs, "mood", moodNeed);

            Set(pawn, "factionInt", faction);
            Set(pawn, "positionInt", pos);
            Set(pawn, "mapIndexOrState", (sbyte)0);
            ((IList<Pawn>)Map.mapPawns.AllPawnsSpawned).Add(pawn);

            if (created.magic != null)
            {
                TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
                created.magic.maxMP = 1.0f;
                var mana = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
                mana.def = TorannMagicDefOf.TM_Mana;
                Set(mana, "pawn", pawn);
                Set(mana, "curLevelInt", 1.0f);
                pawn.needs.AllNeeds.Add(mana);
            }
            if (created.might != null)
            {
                TorannMagicDefOf.TM_Stamina ??= new NeedDef { defName = "TM_Stamina", needClass = typeof(Need_Stamina) };
                created.might.maxSP = 1.0f;
                var stamina = (Need_Stamina)RuntimeHelpers.GetUninitializedObject(typeof(Need_Stamina));
                stamina.def = TorannMagicDefOf.TM_Stamina;
                Set(stamina, "pawn", pawn);
                Set(stamina, "curLevelInt", 1.0f);
                pawn.needs.AllNeeds.Add(stamina);
            }

            CompClassProgression prog = null;
            if (!string.IsNullOrEmpty(disciplineId))
            {
                prog = new CompClassProgression { parent = pawn };
                pawn.AllComps.Add(prog);
                bool isMight = disciplineId == "rwom.commander" || disciplineId == "rwom.apothecary";
                prog.BeginNewProgression(isMight ? Vocation.Warrior : Vocation.Mage);
                var domain = isMight ? DisciplineDomain.Might : DisciplineDomain.Magic;
                if (DefDatabase<ClassDisciplineDef>.GetNamedSilentFail("Profile_" + disciplineId) == null)
                {
                    DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                    {
                        defName = "Profile_" + disciplineId.Replace('.', '_'),
                        profileId = disciplineId,
                        domain = domain
                    });
                }
                prog.State.TryAddFoundation(disciplineId, domain);
                var path = prog.State.Find(disciplineId)!;
                Set(path, "stage", stage);
            }
            return (pawn, created.magic, created.might, prog);
        }

        public void AdvanceTicks(int delta)
        {
            int cur = Game.tickManager.TicksGame;
            Set(Game.tickManager, "ticksGameInt", cur + delta);
        }

        public void Dispose()
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, new object[] { patchId });
            DamageDefOf.Cut = oldCut;
            TorannMagicDefOf.TM_Mana = oldManaDef;
            TorannMagicDefOf.TM_Stamina = oldStaminaDef;
            mainThreadField.SetValue(null, previousMainThread);
            Current.Game = previousGame;
            DefDatabase<HediffDef>.Clear();
            foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);
            DefDatabase<ThoughtDef>.Clear();
            foreach (var d in oldThoughts) DefDatabase<ThoughtDef>.Add(d);
            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
            DefDatabase<DesignationDef>.Clear();
            foreach (var d in oldDesignations) DefDatabase<DesignationDef>.Add(d);
        }
    }

    private static void BardMechanics(RuntimeFixture f)
    {
        using var sb = new SupportSandbox(f);
        var (bard, magic, _, _) = sb.MakePawn(true, false, sb.PlayerFaction, new IntVec3(10, 0, 10), "rwom.bard", InitiationStage.Ascended);
        var (ally, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(12, 0, 10));
        var (enemy, _, _, _) = sb.MakePawn(false, false, sb.HostileFaction, new IntVec3(14, 0, 10));
        var (prisoner, _, _, _) = sb.MakePawn(false, false, sb.HostileFaction, new IntVec3(13, 0, 10));
        prisoner.guest.guestStatusInt = GuestStatus.Prisoner;
        Set(prisoner.guest, "hostFactionInt", sb.PlayerFaction);
        prisoner.guest.resistance = 12f;

        var state = GameComponent_SupportSpecializations.CurrentState;
        Check.Equal(BardCadence.Rest, state.GetBardCadence(bard), "default bard cadence is Rest");

        // 1. Live repertoire switch + Entertain pulse
        state.SetBardCadence(bard, BardCadence.Work);
        HealthUtility.AdjustSeverity(bard, DefDatabase<HediffDef>.GetNamed("TM_EntertainingHD"), 0.95f);
        Check.Equal(2, BardSupportSystem.PulseEntertainCadence(bard, bard), "Work cadence pulses bard and nearby ally");
        Check.Equal(true, ally.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_BardCadence_WorkHD")), "ally gains Work cadence buff");

        // 2. Battle Hymn cadence + Crescendo Finale
        state.SetBardCadence(bard, BardCadence.Marksman);
        BardSupportSystem.ApplyHymnCadence(bard, ally, 2);
        Check.Equal(true, ally.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_BardCadence_MarksmanHD")), "Marksman march applied during hymn");

        HealthUtility.AdjustSeverity(ally, DefDatabase<HediffDef>.GetNamed("TM_BattleHymnHD"), 3.2f);
        float manaBefore = magic.Mana.CurLevel;
        Check.Equal(true, BardSupportSystem.TryFinale(bard, bard), "Crescendo Finale succeeds when hymn verses active");
        Check.Equal(true, magic.Mana.CurLevel < manaBefore, "Finale consumes mana once");
        Check.Equal(false, ally.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_BattleHymnHD")), "Finale consumes accumulated hymn verses");
        Check.Equal(true, ally.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_BardFinaleResolveHD")), "Finale grants Crescendo Resolve");
        Check.Equal(true, enemy.stances.stunner.Stunned, "Finale stuns nearby enemy");
        Check.Equal(false, BardSupportSystem.TryFinale(bard, bard), "Finale respects cooldown");

        // 3. Diplomatic Performance on prisoner
        Check.Equal(true, BardSupportSystem.TryDiplomaticPerformance(bard, prisoner, bard), "Diplomatic Performance on prisoner succeeds");
        Check.Equal(true, prisoner.guest.resistance < 12f, "Prisoner recruitment resistance reduced");
    }

    private static void PriestMechanics(RuntimeFixture f)
    {
        using var sb = new SupportSandbox(f);
        var (priest, magic, _, prog) = sb.MakePawn(true, false, sb.PlayerFaction, new IntVec3(10, 0, 10), "rwom.priest", InitiationStage.Foundation);
        var (ally1, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(11, 0, 10));
        var (ally2, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(12, 0, 10));

        // 1. Foundation max ward cap = 1 (second ward retires oldest)
        Check.Equal(1, PriestSupportSystem.MaxActiveWards(priest), "Foundation Priest holds 1 active ward");
        Check.Equal(true, PriestSupportSystem.TryBestowWard(priest, ally1, PriestWardKind.Life, priest), "Bestow Ward of Life on ally1");
        sb.AdvanceTicks(700);
        Check.Equal(true, PriestSupportSystem.TryBestowWard(priest, ally2, PriestWardKind.Purity, priest), "Bestow Ward of Purity on ally2");
        Check.Equal(false, ally1.health.hediffSet.HasHediff(PriestSupportSystem.WardDef(PriestWardKind.Life)), "Oldest ward retired at Foundation cap");
        Check.Equal(true, ally2.health.hediffSet.HasHediff(PriestSupportSystem.WardDef(PriestWardKind.Purity)), "New ward active on ally2");

        // Advance to Adept -> cap = 2
        Set(prog.State.Find("rwom.priest")!, "stage", InitiationStage.Adept);
        sb.AdvanceTicks(700);
        Check.Equal(2, PriestSupportSystem.MaxActiveWards(priest), "Adept Priest holds 2 active wards");
        Check.Equal(true, PriestSupportSystem.TryBestowWard(priest, ally1, PriestWardKind.Life, priest), "Bestow second ward at Adept");
        Check.Equal(2, PriestSupportSystem.ActiveWardsFor(priest).Count, "Both wards stay active at Adept");

        // 2. Ward of Life intercepts severe blow
        var hit = new DamageInfo(DamageDefOf.Cut, 25f);
        Check.Equal(true, PriestSupportSystem.TryInterceptWardOfLife(ally1, ref hit), "Ward of Life intercepts 25-dmg cut");
        Check.Equal(true, hit.Amount <= 10.5f, "Damage reduced by >= 60%");
        Check.Equal(false, ally1.health.hediffSet.HasHediff(PriestSupportSystem.WardDef(PriestWardKind.Life)), "Ward consumed on trigger");
        Check.Equal(true, ally1.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_PriestGraceHD")), "Saving Grace granted");

        // 3. Consecrated Ground & Prayer of Relief
        PriestSupportSystem.ApplyHealingCircleSanctuary(priest, ally2);
        Check.Equal(true, ally2.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_PriestSanctuaryHD")), "Healing circle grants Consecrated Ground");

        ally2.health.AddHediff(HediffDefOf.FoodPoisoning);
        Check.Equal(true, PriestSupportSystem.TryPrayerOfRelief(priest, ally2, priest), "Prayer of Relief succeeds");
        Check.Equal(false, ally2.health.hediffSet.HasHediff(HediffDefOf.FoodPoisoning), "Food poisoning cleared");
        Check.Equal(true, ally2.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_PriestReliefHD")), "Merciful Relief applied");
    }

    private static void EmpathMechanics(RuntimeFixture f)
    {
        using var sb = new SupportSandbox(f);
        var (empath, _, _, _) = sb.MakePawn(true, false, sb.PlayerFaction, new IntVec3(10, 0, 10), "rwom.empath", InitiationStage.Ascended);
        var (ally, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(12, 0, 10));

        // 1. Calm Break ends active mental state
        var mentalDef = new MentalStateDef { defName = "TestWanderSad", stateClass = typeof(MentalState) };
        var mentalState = (MentalState)RuntimeHelpers.GetUninitializedObject(typeof(MentalState));
        mentalState.pawn = ally;
        mentalState.def = mentalDef;
        Set(ally.mindState.mentalStateHandler, "curStateInt", mentalState);
        Check.Equal(true, ally.InMentalState, "ally starts in mental break");

        float moodBefore = empath.needs.mood.CurLevel;
        Check.Equal(true, EmpathSupportSystem.TryCalmBreak(empath, ally, empath), "Calm Break succeeds");
        Check.Equal(false, ally.InMentalState, "ally mental break ended");
        Check.Equal(true, empath.needs.mood.CurLevel < moodBefore, "Empath paid mood cost");

        // 2. Share Burden lifts heavy negative memory
        var griefDef = DefDatabase<ThoughtDef>.GetNamed("SupportHeavyGriefTD");
        ally.needs.mood.thoughts.memories.TryGainMemory(griefDef);
        Check.Equal(true, ally.needs.mood.thoughts.memories.GetFirstMemoryOfDef(griefDef) != null, "ally has heavy grief");
        Check.Equal(true, EmpathSupportSystem.TryShareBurden(empath, ally, empath), "Share Burden succeeds");
        Check.Equal(true, ally.needs.mood.thoughts.memories.GetFirstMemoryOfDef(griefDef) == null, "heavy grief lifted from ally");
        Check.Equal(true, empath.needs.mood.thoughts.memories.GetFirstMemoryOfDef(DefDatabase<ThoughtDef>.GetNamed("TM_EmpathSharedBurdenTD")) != null, "Empath took softened burden");

        // 3. Kindle Passion without Inspiration + clean 3-day expiry revert
        var crafting = new SkillDef { defName = "SupportCrafting", skillLabel = "crafting" };
        var skillRec = new SkillRecord(ally, crafting) { passion = Passion.None, levelInt = 5 };
        ally.skills.skills.Add(skillRec);
        Set(empath.needs.mood, "curLevelInt", 0.90f);
        Check.Equal(false, empath.Inspired, "Empath has NO active inspiration");
        Check.Equal(true, EmpathSupportSystem.TryKindlePassion(empath, ally, crafting, empath), "Kindle Passion succeeds without Inspiration");
        Check.Equal(Passion.Minor, skillRec.passion, "Skill elevated from None to Minor passion");
        sb.AdvanceTicks(180100);
        GameComponent_SupportSpecializations.CurrentState.TickKindledPassions(sb.Game.tickManager.TicksGame);
        Check.Equal(Passion.None, skillRec.passion, "Temporary kindled passion reverts cleanly on expiry");

        // 4. Safe Symbiosis Surge & Non-lethal Host Death Backlash
        var oldBody = TorannMagicDefOf.TM_OutOfBodyHD;
        var oldHost = TorannMagicDefOf.TM_SymbiosisHD;
        try
        {
            TorannMagicDefOf.TM_OutOfBodyHD = new HediffDef
            {
                defName = "TestOutOfBody",
                hediffClass = typeof(HediffWithComps),
                comps = new List<HediffCompProperties> { new() { compClass = typeof(HediffComp_SymbiosisCaster) } }
            };
            TorannMagicDefOf.TM_SymbiosisHD = new HediffDef
            {
                defName = "TestSymbiosisHost",
                hediffClass = typeof(HediffWithComps),
                comps = new List<HediffCompProperties> { new() { compClass = typeof(HediffComp_SymbiosisHost) } }
            };
            var bodyHd = (HediffWithComps)HediffMaker.MakeHediff(TorannMagicDefOf.TM_OutOfBodyHD, empath);
            var hostHd = (HediffWithComps)HediffMaker.MakeHediff(TorannMagicDefOf.TM_SymbiosisHD, ally);
            bodyHd.TryGetComp<HediffComp_SymbiosisCaster>().symbiosisHost = ally;
            hostHd.TryGetComp<HediffComp_SymbiosisHost>().symbiote = empath;
            empath.health.hediffSet.hediffs.Add(bodyHd);
            ally.health.hediffSet.hediffs.Add(hostHd);

            Check.Equal(true, EmpathSupportSystem.TrySymbioticSurge(ally, empath), "Symbiotic Surge succeeds");
            Check.Equal(true, ally.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_SymbiosisSurgeHD")), "Host receives Symbiotic Surge");

            // Simulate host dying: Empath must NOT die, instead receiving SymbiosisBacklashHD
            Set(ally.health, "healthState", PawnHealthState.Dead);
            hostHd.TryGetComp<HediffComp_SymbiosisHost>().Notify_PawnDied(null);
            Check.Equal(false, empath.Dead, "Empath survives host death");
            Check.Equal(true, empath.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_SymbiosisBacklashHD")), "Empath receives non-lethal psychic backlash");
        }
        finally
        {
            TorannMagicDefOf.TM_OutOfBodyHD = oldBody;
            TorannMagicDefOf.TM_SymbiosisHD = oldHost;
        }
    }

    private static ThingWithComps MakeTestWeapon(string name, bool ranged)
    {
        var d = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        d.defName = name;
        d.thingClass = typeof(ThingWithComps);
        d.category = ThingCategory.Item;
        d.equipmentType = EquipmentType.Primary;
        d.comps = new List<CompProperties>();
        if (ranged)
        {
            var projDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            projDef.defName = "Proj_" + name;
            Set(d, "verbs", new List<VerbProperties> { new() { isPrimary = true, defaultProjectile = projDef } });
        }
        else
            d.tools = new List<Tool> { new() };
        var w = new ThingWithComps { def = d };
        var eq = new CompEquippable { parent = w };
        eq.Initialize(new CompProperties { compClass = typeof(CompEquippable) });
        Set(eq.verbTracker, "verbs", new List<Verb>());
        Set(w, "comps", new List<ThingComp> { eq });
        return w;
    }

    private static void EnchanterMechanics(RuntimeFixture f)
    {
        using var sb = new SupportSandbox(f);
        var oldEnchants = new[]
        {
            TorannMagicDefOf.TM_WeaponEnchantment_FireHD,
            TorannMagicDefOf.TM_WeaponEnchantment_IceHD,
            TorannMagicDefOf.TM_WeaponEnchantment_LitHD,
            TorannMagicDefOf.TM_WeaponEnchantment_DarkHD
        };
        var priorDispelType = TorannMagicDefOf.TM_DispelEnchantWeapon.abilityClass;
        var priorDismissType = TorannMagicDefOf.TM_DismissEnchanterStones.abilityClass;
        try
        {
            TorannMagicDefOf.TM_DispelEnchantWeapon.abilityClass = typeof(PawnAbility);
            TorannMagicDefOf.TM_DismissEnchanterStones.abilityClass = typeof(PawnAbility);
            foreach (var n in new[] { "Fire", "Ice", "Lit", "Dark" })
            {
                var hd = new HediffDef
                {
                    defName = "TM_WeaponEnchantment_" + n + "HD",
                    hediffClass = typeof(HediffWithComps),
                    maxSeverity = 10f,
                    comps = new List<HediffCompProperties> { new() { compClass = typeof(HediffComp_EnchantedWeapon) } }
                };
                typeof(TorannMagicDefOf).GetField(hd.defName)!.SetValue(null, hd);
            }

            var (enchanter, magic, _, _) = sb.MakePawn(true, false, sb.PlayerFaction, new IntVec3(10, 0, 10), "rwom.enchanter", InitiationStage.Master);
            var (shooter, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(12, 0, 10));
            var (unarmedGuard, _, _, _) = sb.MakePawn(false, false, sb.PlayerFaction, new IntVec3(13, 0, 10));

            var rifle = MakeTestWeapon("SupportTestRifle", ranged: true);
            var sidearmSword = MakeTestWeapon("SupportSidearmSword", ranged: false);
            shooter.equipment.GetDirectlyHeldThings().TryAdd(rifle);

            // 1. Chosen Lightning Rune on RANGED weapon + Sidearm swap persistence
            var state = GameComponent_SupportSpecializations.CurrentState;
            state.SetEnchanterRuneMode(enchanter, EnchanterRuneKind.Lightning);
            var ability = new PawnAbility(magic);
            Set(ability, "powerDef", TorannMagicDefOf.TM_EnchantWeapon);
            var verb = new Verb_EnchantWeapon { Ability = ability };
            Set(verb, "caster", enchanter);
            Set(verb, "pwrVal", 2);
            verb.ApplyEnchantment(shooter);

            var activeOnHit = typeof(HediffComp_EnchantedWeapon).GetMethod("ActiveOnHit", BindingFlags.Static | BindingFlags.NonPublic)!;
            var litHd = shooter.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_WeaponEnchantment_LitHD);
            Check.NotNull(litHd, "Chosen Lightning rune applied to ranged weapon wielder");
            Check.Same(litHd, activeOnHit.Invoke(null, new object[] { shooter, TorannMagicDefOf.TM_WeaponEnchantment_LitHD, rifle.def }), "Ranged weapon triggers rune on hit");

            // Swap from rifle to sidearmSword (SimpleSidearms pattern: rifle moves to inventory, sword becomes primary)
            shooter.equipment.GetDirectlyHeldThings().Remove(rifle);
            shooter.inventory.innerContainer.TryAdd(rifle);
            float adj = 0f;
            Set(sb.Game.tickManager, "ticksGameInt", 12000); // divisible by 60
            litHd.TryGetComp<HediffComp_EnchantedWeapon>().CompPostTick(ref adj);
            Check.Equal(false, litHd.TryGetComp<HediffComp_EnchantedWeapon>().CompShouldRemove, "Rune survives temporary holstering into inventory");

            shooter.equipment.GetDirectlyHeldThings().TryAdd(sidearmSword);
            litHd.TryGetComp<HediffComp_EnchantedWeapon>().CompPostTick(ref adj);
            Check.Same(sidearmSword, litHd.TryGetComp<HediffComp_EnchantedWeapon>().enchantedWeapon, "Rune seamlessly rebinds to equipped sidearm");
            Check.Same(litHd, activeOnHit.Invoke(null, new object[] { shooter, TorannMagicDefOf.TM_WeaponEnchantment_LitHD, sidearmSword.def }), "Swapped sidearm triggers rune on hit");

            // 2. Aegis Armor Rune on UNARMED ally + Selective Dispel
            state.SetEnchanterRuneMode(enchanter, EnchanterRuneKind.Aegis);
            verb.ApplyEnchantment(unarmedGuard);
            Check.Equal(true, unarmedGuard.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_ArmorEnchantment_AegisHD")), "Unarmed ally receives Aegis Armor rune");
            Check.Equal(2, magic.weaponEnchants.Count, "Both enchanted allies tracked");

            Check.Equal(true, EnchanterSupportSystem.TryDispelSinglePawnRune(magic, shooter), "Selectively dispel shooter rune");
            Check.Equal(false, shooter.health.hediffSet.HasHediff(TorannMagicDefOf.TM_WeaponEnchantment_LitHD), "Shooter rune removed");
            Check.Equal(true, unarmedGuard.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_ArmorEnchantment_AegisHD")), "Other ally's Aegis rune untouched");

            // 3. Arcane Artifice workbench speed buff + quality upgrade
            var benchDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            benchDef.defName = "TestTailorBench";
            benchDef.thingClass = typeof(Building_WorkTable);
            benchDef.category = ThingCategory.Building;
            benchDef.size = new IntVec2(3, 1);
            var bench = (Building_WorkTable)RuntimeHelpers.GetUninitializedObject(typeof(Building_WorkTable));
            bench.def = benchDef;
            bench.thingIDNumber = 99501;
            Set(bench, "factionInt", sb.PlayerFaction);
            Set(bench, "positionInt", new IntVec3(12, 0, 11));
            Set(bench, "mapIndexOrState", (sbyte)0);

            Check.Equal(true, EnchanterSupportSystem.TryBindArtifice(enchanter, bench, enchanter), "Bind Arcane Artifice to workbench");
            var billJob = new Job(new JobDef { defName = "DoBillTest" }, bench);
            Set(shooter.jobs, "curJob", billJob);
            state.TickEnchantedBenches(12120);
            Check.Equal(true, shooter.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_EnchanterArtificeBuffHD")), "Worker at enchanted bench receives Arcane Artifice buff");

            var quality = QualityCategory.Normal;
            Check.Equal(true, EnchanterSupportSystem.TryBoostCraftQuality(shooter, ref quality, forcedRoll: 0.10f), "Roll < chance boosts quality");
            Check.Equal(QualityCategory.Good, quality, "Normal upgraded to Good");
        }
        finally
        {
            TorannMagicDefOf.TM_WeaponEnchantment_FireHD = oldEnchants[0];
            TorannMagicDefOf.TM_WeaponEnchantment_IceHD = oldEnchants[1];
            TorannMagicDefOf.TM_WeaponEnchantment_LitHD = oldEnchants[2];
            TorannMagicDefOf.TM_WeaponEnchantment_DarkHD = oldEnchants[3];
            TorannMagicDefOf.TM_DispelEnchantWeapon.abilityClass = priorDispelType;
            TorannMagicDefOf.TM_DismissEnchanterStones.abilityClass = priorDismissType;
        }
    }

    private static void MartialAndSaveMechanics(RuntimeFixture f)
    {
        using var sb = new SupportSandbox(f);
        var oldHerbs = TorannMagicDefOf.TM_ApothecaryHerbsHD;
        try
        {
            TorannMagicDefOf.TM_ApothecaryHerbsHD = new HediffDef
            {
                defName = "TM_ApothecaryHerbsHD",
                hediffClass = typeof(Hediff_ApothecaryHerbs),
                initialSeverity = 50f,
                maxSeverity = 100f
            };

            var (commander, _, cmdMight, _) = sb.MakePawn(false, true, sb.PlayerFaction, new IntVec3(10, 0, 10), "rwom.commander", InitiationStage.Adept);
            var (apothecary, _, apoMight, _) = sb.MakePawn(false, true, sb.PlayerFaction, new IntVec3(11, 0, 10), "rwom.apothecary", InitiationStage.Foundation);
            var (raider, _, _, _) = sb.MakePawn(false, false, sb.HostileFaction, new IntVec3(15, 0, 10));

            // 1. Commander Focus Fire (unspawned/map LOS check bypassed cleanly when unspawned in headless grid; keep same Map without edifice grid)
            Set(commander, "mapIndexOrState", (sbyte)-1);
            Set(raider, "mapIndexOrState", (sbyte)-1);
            Check.Equal(true, CommanderSupportSystem.TryFocusFire(commander, raider, commander), "Commander Focus Fire marks hostile target");
            Check.Equal(true, raider.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_CommanderFocusMarkHD")), "Hostile target receives Focus Fire mark");
            Check.Equal(0.85f, cmdMight.Stamina.CurLevel, "Focus Fire spends 0.15 stamina");
            Set(commander, "mapIndexOrState", (sbyte)0);

            // 2. Apothecary Preventive Herbal Infusion
            var stock = (Hediff_ApothecaryHerbs)HediffMaker.MakeHediff(TorannMagicDefOf.TM_ApothecaryHerbsHD, apothecary);
            stock.Severity = 45f;
            apothecary.health.hediffSet.hediffs.Add(stock);

            Check.Equal(true, ApothecarySupportSystem.TryBrewInfusion(apothecary, apothecary), "Apothecary brews Preventive Infusion");
            Check.Equal(25f, stock.Severity, "Preventive Infusion spends 20 herb stock");
            Check.Equal(0.85f, apoMight.Stamina.CurLevel, "Preventive Infusion spends 0.15 stamina");
            Check.Equal(true, apothecary.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_ApothecaryInfusionHD")), "Apothecary receives infusion");
            Check.Equal(true, commander.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TM_ApothecaryInfusionHD")), "Nearby colonist receives infusion");

            // 3. GameComponent Scribe Save/Load Round-Trip
            var state = GameComponent_SupportSpecializations.CurrentState;
            state.SetBardCadence(commander, BardCadence.Bastion);
            state.SetPriestWardMode(commander, PriestWardKind.Purity);
            state.SetEnchanterRuneMode(commander, EnchanterRuneKind.Ice);

            string savePath = Path.Combine(f.WorkingDirectory, "support-specializations-save.xml");
            try
            {
                Scribe.saver.InitSaving(savePath, "supportTest");
                Scribe_Deep.Look(ref state, "comp");
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            GameComponent_SupportSpecializations loaded = null!;
            try
            {
                Scribe.loader.InitLoading(savePath);
                Scribe_Deep.Look(ref loaded, "comp");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.NotNull(loaded, "GameComponent loaded");
            Check.Equal(BardCadence.Bastion, loaded.GetBardCadence(commander), "Bard cadence preserved across save/load");
            Check.Equal(PriestWardKind.Purity, loaded.GetPriestWardMode(commander), "Priest ward mode preserved across save/load");
            Check.Equal(EnchanterRuneKind.Ice, loaded.GetEnchanterRuneMode(commander), "Enchanter rune mode preserved across save/load");
            Check.Equal(true, loaded.CooldownRemainingTicks(apothecary, ApothecarySupportSystem.BrewCooldownKey) > 0, "Cooldown preserved across save/load");
        }
        finally
        {
            TorannMagicDefOf.TM_ApothecaryHerbsHD = oldHerbs;
        }
    }
}
