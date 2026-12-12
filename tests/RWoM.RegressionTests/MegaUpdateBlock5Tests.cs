using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.Buildings;
using TorannMagic.ClassProgression;
using TorannMagic.SpellItems;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock5Tests
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Assembly TmAsm = typeof(CompClassProgression).Assembly;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock5.SpellMastery40ChoicesAndFrostfireDualAscension", SpellMastery40ChoicesAndFrostfireDualAscension);
        yield return new("MegaUpdateBlock5.CombatHybridClassesAndLichMortalGuisePhylactery", CombatHybridClassesAndLichMortalGuisePhylactery);
        yield return new("MegaUpdateBlock5.ArcaneEconomyDeepMagicyteStaffRechargeAndMegaprojects", ArcaneEconomyDeepMagicyteStaffRechargeAndMegaprojects);
    }

    private static ThingDef MakeHeadlessThingDef(string defName, int stackLimit = 500, Type? thingClass = null)
    {
        var existing = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (existing != null)
        {
            existing.comps ??= new List<CompProperties>();
            existing.destroyable = true;
            return existing;
        }
        var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        td.defName = defName;
        td.label = defName;
        td.category = ThingCategory.Item;
        td.thingClass = thingClass ?? typeof(ThingWithComps);
        td.stackLimit = stackLimit;
        td.destroyable = true;
        td.selectable = true;
        td.comps = new List<CompProperties>();
        td.statBases = new List<StatModifier>();
        td.thingCategories = new List<ThingCategoryDef>();
        td.recipes = new List<RecipeDef>();
        DefDatabase<ThingDef>.Add(td);
        return td;
    }

    private static void SpellMastery40ChoicesAndFrostfireDualAscension(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        foreach (string abName in new[]
        {
            "TM_Blizzard", "TM_LightningBolt", "TM_MagicMissile", "TM_Meteor", "TM_TechnoTurret",
            "TM_IgniteBlood", "TM_DeathBolt", "TM_SummonElemental", "TM_BriarPatch", "TM_ChainLightning",
            "TM_Sunfire", "TM_AccelerateTime", "TM_ShadowBolt", "TM_Attraction", "TM_EyeOfTheStorm",
            "TM_LivingWall", "TM_Purify", "TM_WeatherFertileRain"
        })
        {
            if (DefDatabase<TMAbilityDef>.GetNamedSilentFail(abName) == null)
                f.AddAbility(abName);
        }

        Type masteryType = TmAsm.GetType("TorannMagic.ClassProgression.SpellMastery", true)!;
        Type choiceType = masteryType.GetNestedType("Choice", Flags)!;
        FieldInfo numField = choiceType.GetField("Number", Flags)!;
        FieldInfo idField = choiceType.GetField("Id", Flags)!;
        FieldInfo spellField = choiceType.GetField("Spell", Flags)!;

        // 1. Verify 40 sequential serialized choices and intact 1..4 baseline
        Array choices = (Array)masteryType.GetField("Choices", Flags)!.GetValue(null)!;
        Check.Equal(40, choices.Length, "SpellMastery 2.0 provides 40 choices across 19 disciplines");
        object? shatterChoice = null;
        for (int i = 0; i < choices.Length; i++)
        {
            object ch = choices.GetValue(i)!;
            Check.Equal(i + 1, (int)numField.GetValue(ch)!, $"Choice index {i} preserves serialized number {i + 1}");
            if ((string)idField.GetValue(ch)! == "slag_shatter")
                shatterChoice = ch;
        }
        Check.Equal("focus", (string)idField.GetValue(choices.GetValue(0)!)!, "Choice 1 remains focus");
        Check.Equal("reach", (string)idField.GetValue(choices.GetValue(1)!)!, "Choice 2 remains reach");
        Check.Equal("depth", (string)idField.GetValue(choices.GetValue(2)!)!, "Choice 3 remains depth");
        Check.Equal("breadth", (string)idField.GetValue(choices.GetValue(3)!)!, "Choice 4 remains breadth");
        Check.NotNull(shatterChoice, "slag_shatter choice found");

        // 2. Verify Geomancer Meteor slag_shatter / ore_core eligibility & modifiers
        var geo = PawnWithComps(true, false);
        var geoProg = new CompClassProgression { parent = geo.pawn };
        geo.pawn.AllComps.Add(geoProg);
        geoProg.BeginNewProgression(Vocation.Mage);
        geoProg.State.TryAddFoundation("rwom.geomancer", DisciplineDomain.Magic);
        Set(geoProg.State.Find("rwom.geomancer"), "stage", InitiationStage.Ascended);
        var meteorDef = TorannMagicDefOf.TM_Meteor ?? DefDatabase<TMAbilityDef>.GetNamed("TM_Meteor");
        geo.magic.MagicData.MagicPowersG.First(p => p.TMabilityDefs.Contains(meteorDef)).learned = true;

        object?[] eligArgs = [geo.pawn, shatterChoice, null];
        bool isEligible = (bool)masteryType.GetMethod("Eligible", Flags)!.Invoke(null, eligArgs)!;
        Check.Equal(true, isEligible, "Ascended Geomancer eligible for slag_shatter");
        var geoState = (ClassProgressionState)eligArgs[2]!;
        typeof(ClassProgressionState).GetMethod("SetMastery", Flags)!.Invoke(
            geoState, [(string)spellField.GetValue(shatterChoice!)!, "slag_shatter"]);

        float dmgFactor = (float)masteryType.GetMethod("GetDamageFactor", Flags)!.Invoke(null, [geo.pawn, meteorDef])!;
        Check.Equal(1.35f, dmgFactor, "slag_shatter grants 1.35x Meteor blast damage");

        // 3. Verify ElementalPair Frostfire Dual Ascension
        var frostfire = PawnWithComps(true, false);
        var ffProg = new CompClassProgression { parent = frostfire.pawn };
        frostfire.pawn.AllComps.Add(ffProg);
        ffProg.BeginNewProgression(Vocation.Mage);
        ffProg.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic);
        ffProg.State.TryAddFoundation("rwom.ice", DisciplineDomain.Magic);
        bool isPair = (bool)typeof(ClassProgressionState).GetProperty("ElementalPair", Flags)!.GetValue(ffProg.State)!;
        Check.Equal(true, isPair, "Fire + Ice recognized as ElementalPair");

        Set(ffProg.State.Find("rwom.fire"), "stage", InitiationStage.Ascended);
        Set(ffProg.State.Find("rwom.ice"), "stage", InitiationStage.Adept);
        Check.Equal(false, ClassAscension.HasFrostfireAscension(frostfire.pawn), "Not Frostfire while sibling element is below Master");

        Set(ffProg.State.Find("rwom.ice"), "stage", InitiationStage.Master);
        Check.Equal(true, ClassAscension.HasFrostfireAscension(frostfire.pawn), "Ascended + Master ElementalPair unlocks Frostfire Harmony");
        Check.Equal<string?>(null, ClassAscension.CandidateClassId(frostfire.pawn), "Single-ultimate ElementalPair contract preserved after primary ascension");
    }

    private static void CombatHybridClassesAndLichMortalGuisePhylactery(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);

        Type dkPathType = TmAsm.GetType("TorannMagic.ClassProgression.DeathKnightMartialPath", true)!;
        Type dkGuardType = TmAsm.GetType("TorannMagic.ClassProgression.DeathKnightGuard", true)!;
        Type ssPathType = TmAsm.GetType("TorannMagic.ClassProgression.SuperSoldierMartialPath", true)!;
        Type portableType = TmAsm.GetType("TorannMagic.ClassProgression.PortableClassPassives", true)!;

        // 1. Death Knight 4h battle cadence & 3.9f Oath vanguard radius
        Check.Equal(GenDate.TicksPerHour * 4, (int)dkPathType.GetField("BattleCooldownTicks", Flags)!.GetRawConstantValue()!,
            "Death Knight battle cooldown compressed from 24h to 4h");
        Check.Equal(3.9f, (float)dkGuardType.GetField("OathProtectionRadius", Flags)!.GetRawConstantValue()!,
            "Death Knight Oath protection radius widened to 3.9 cells");

        // 2. Super Soldier & Shadow CareerFiniteSkills trees
        string ssPathId = (string)ssPathType.GetField("PathId", Flags)!.GetRawConstantValue()!;
        var soldier = PawnWithComps(false, true);
        var ssProg = new CompClassProgression { parent = soldier.pawn };
        soldier.pawn.AllComps.Add(ssProg);
        ssProg.BeginNewProgression(Vocation.Warrior);
        ssProg.State.TryAddFoundation(ssPathId, DisciplineDomain.Might);
        var ssPath = ssProg.State.Find(ssPathId)!;
        ssPathType.GetMethod("SelectSchool", Flags)!.Invoke(null, [soldier.pawn, "TM_PistolSpec"]);
        Set(ssPath, "stage", InitiationStage.Ascended);
        soldier.might.MightData.MightAbilityPoints = 4;

        Check.Equal(true, FiniteSkillTrees.Owns(soldier.pawn, CombatClassModernization.SoldierPistolVolleyId), "Master/Ascended Pistol Super Soldier owns Sidearm Volley tree");
        Check.Equal(true, FiniteSkillTrees.Owns(soldier.pawn, CombatClassModernization.SoldierDoctrineId), "Ascended Super Soldier owns Tactical Doctrine tree");
        Check.Equal(true, FiniteSkillTrees.TryBuy(soldier.pawn, CombatClassModernization.SoldierPistolVolleyId, 0, 0), "Can invest SP into Sidearm Volley");
        Check.Equal(1, FiniteSkillTrees.Rank(soldier.pawn, CombatClassModernization.SoldierPistolVolleyId, 0), "Sidearm Volley rank persisted");

        // 3. Expanded PortableClassPassives (Monk Chi, Super Soldier CQC)
        var origChiHd = TorannMagicDefOf.TM_ChiHD;
        var origEnchHd = TorannMagicDefOf.TM_EnchantedBodyHD;
        var previousGame = Current.Game;
        var assembly = Assembly.Load("0Harmony");
        var ht = assembly.GetType("HarmonyLib.Harmony")!;
        string hid = "rwom.block5.test." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(ht, hid)!;
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "tickManager", new TickManager());
            Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var world1 = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world1.factionManager = new FactionManager();
            var playerFac1 = new Faction { def = new FactionDef { isPlayer = true } };
            world1.factionManager.AllFactionsListForReading.Add(playerFac1);
            Set(world1.factionManager, "ofPlayer", playerFac1);
            Set(Current.Game, "worldInt", world1);
            var gameComps = new List<GameComponent> { new GameComponent_CombatClassModernization(Current.Game) };
            Set(Current.Game, "components", gameComps);

            var skip = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(MegaUpdateBlock5Tests).GetMethod(nameof(SkipBoundary), Flags)!)!;
            ht.GetMethod("Patch")!.Invoke(harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange", Flags)!, skip, null, null, null]);
            ht.GetMethod("Patch")!.Invoke(harmony, [typeof(HediffSet).GetMethod("DirtyCache", Flags)!, skip, null, null, null]);

            TorannMagicDefOf.TM_ChiHD ??= new HediffDef { defName = "TM_ChiHD", label = "chi", hediffClass = typeof(Hediff) };
            TorannMagicDefOf.TM_ChiHD.hediffClass ??= typeof(Hediff);
            TorannMagicDefOf.TM_EnchantedBodyHD ??= new HediffDef { defName = "TM_EnchantedBodyHD", label = "enchanted body", hediffClass = typeof(Hediff) };
            TorannMagicDefOf.TM_EnchantedBodyHD.hediffClass ??= typeof(Hediff);

            var ccMight = PawnWithComps(false, true);
            var ccProg = new CompClassProgression { parent = ccMight.pawn };
            ccMight.pawn.AllComps.Add(ccProg);
            ccProg.BeginNewProgression(Vocation.Warrior);
            typeof(ClassProgressionState).GetMethod("ChooseCorpseChild", Flags)!.Invoke(ccProg.State, [Vocation.Warrior]);

            MethodInfo learnMethod = portableType.GetMethod("Learn", Flags)!;
            MethodInfo restoreMethod = portableType.GetMethod("Restore", Flags)!;
            Check.Equal(true, (bool)learnMethod.Invoke(null, [ccMight.pawn, TorannMagicDefOf.TM_Chi])!, "Warrior Corpse Child can learn portable Monk Chi");
            Check.Equal(true, (bool)learnMethod.Invoke(null, [ccMight.pawn, TorannMagicDefOf.TM_CQC])!, "Warrior Corpse Child can learn portable Super Soldier CQC");
            restoreMethod.Invoke(null, [ccMight.pawn]);
            Check.Equal(true, ccMight.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ChiHD), "Portable Chi grants TM_ChiHD");

            // 4. Thematic Trial Catalysts in IceAttunement
            Check.Equal(15, IceAttunement.GetThematicCatalyst("rwom.geomancer").Count, "Geomancer thematic Jade catalyst requires 15 Jade");
            Check.Equal("Jade", IceAttunement.GetThematicCatalyst("rwom.geomancer").DefName, "Geomancer thematic catalyst is Jade");
            Check.Equal(100, IceAttunement.RequiredCountForOffering("rwom.geomancer", new Thing { def = MakeHeadlessThingDef("Silver") }), "Traditional 100 Silver remains valid");
            Check.Equal(-1, IceAttunement.RequiredCountForOffering("rwom.geomancer", new Thing { def = MakeHeadlessThingDef("Steel") }), "Non-catalyst Steel remains rejected");

            // 5. Lich Mortal Guise & Phylactery Death Intercept
            var origLich = TorannMagicDefOf.Lich;
            try
            {
                TorannMagicDefOf.Lich = new TraitDef { defName = "Lich", disabledWorkTags = WorkTags.Caring | WorkTags.ManualDumb };
                var lich = PawnWithComps(true, false);
                var lProg = new CompClassProgression { parent = lich.pawn };
                lich.pawn.AllComps.Add(lProg);
                lProg.BeginNewProgression(Vocation.Mage);
                lProg.State.TryAddFoundation("rwom.necromancer", DisciplineDomain.Magic);
                var nPath = lProg.State.Find("rwom.necromancer")!;
                Set(nPath, "stage", InitiationStage.Ascended);
                Set(nPath, "lichFormActive", true);

                Check.Equal(WorkTags.Caring | WorkTags.ManualDumb, ClassPassiveEffects.DisabledWork(lich.pawn), "Lich disables Caring & ManualDumb by default");
                GameComponent_CombatClassModernization.CurrentState.SetMortalGuise(lich.pawn, true);
                Check.Equal(WorkTags.None, ClassPassiveEffects.DisabledWork(lich.pawn), "Mortal Guise lifts Lich non-combat work restrictions");
                GameComponent_CombatClassModernization.CurrentState.SetMortalGuise(lich.pawn, false);
                Check.Equal(WorkTags.Caring | WorkTags.ManualDumb, ClassPassiveEffects.DisabledWork(lich.pawn), "Disabling Mortal Guise restores Lich work restrictions");

                ThingDef magDef = MakeHeadlessThingDef("RawMagicyte", 1000, typeof(Thing));
                magDef.thingClass = typeof(Thing);
                TorannMagicDefOf.RawMagicyte = magDef;
                var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
                map.info = new MapInfo { Size = new IntVec3(25, 1, 25) };
                map.listerThings = new ListerThings(ListerThingsUse.Global);
                map.events = new MapEvents(map);
                map.listerMergeables = new ListerMergeables(map);
                if (DefDatabase<DesignationDef>.GetNamedSilentFail("Block5TestDesignation") == null)
                    DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "Block5TestDesignation" });
                map.reservationManager = new Verse.AI.ReservationManager(map);
                map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
                map.designationManager = new DesignationManager(map);
                Set(Current.Game, "maps", new List<Map> { map });

                var magStack = new Thing { def = magDef, stackCount = 150 };
                Set(magStack, "mapIndexOrState", (sbyte)0);
                Set(magStack, "positionInt", new IntVec3(5, 0, 5));
                Set(map.listerThings, "listsByDef", new Dictionary<ThingDef, List<Thing>> { { magDef, [magStack] } });

                var phDef = MakeHeadlessThingDef("TM_LichPhylactery", 1, typeof(Building_TMLichPhylactery));
                phDef.category = ThingCategory.Building;
                var phylactery = (Building_TMLichPhylactery)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMLichPhylactery));
                phylactery.def = phDef;
                Set(phylactery, "mapIndexOrState", (sbyte)0);
                Set(phylactery, "positionInt", new IntVec3(6, 0, 6));

                phylactery.BindTo(lich.pawn);
                int fueled = phylactery.RefuelFromMap();
                Check.Equal(100, fueled, "Phylactery draws exact 100 Raw Magicyte from map");
                Check.Equal(50, magStack.stackCount, "Remaining 50 Raw Magicyte stays on map");
                Check.Equal(true, phylactery.CanInterceptDeathNow(lich.pawn), "Armed Phylactery ready to intercept death");

                var injury = new Hediff_Injury { pawn = lich.pawn, def = new HediffDef { defName = "FatalCut" } };
                lich.pawn.health.hediffSet.hediffs.Add(injury);
                foreach (var m in typeof(GenSpawn).GetMethods().Where(m => m.Name == "Spawn" && m.GetParameters().Length >= 3))
                    ht.GetMethod("Patch")!.Invoke(harmony, [m, skip, null, null, null]);
                foreach (var m in typeof(FleckMaker).GetMethods().Where(m => m.Name == "ThrowLightningGlow"))
                    ht.GetMethod("Patch")!.Invoke(harmony, [m, skip, null, null, null]);
                ht.GetMethod("Patch")!.Invoke(harmony, [typeof(CellFinder).GetMethod("StandableCellNear", Flags)!,
                    Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!, typeof(MegaUpdateBlock5Tests).GetMethod(nameof(StubCell), Flags)!)!, null, null, null]);

                Check.Equal(true, phylactery.ConsumeAndReformLich(lich.pawn), "Phylactery intercepts lethal blow and reforms Lich");
                Check.Equal(0, phylactery.StoredMagicyte, "Phylactery consumes 100 soul fuel");
                Check.Equal(false, lich.pawn.health.hediffSet.hediffs.Contains(injury), "Lethal injuries purged during soul reform");
                Check.Equal(false, phylactery.CanInterceptDeathNow(lich.pawn), "Phylactery enters 3-day reform cooldown");
            }
            finally
            {
                TorannMagicDefOf.Lich = origLich;
            }
        }
        finally
        {
            ht.GetMethod("UnpatchAll")!.Invoke(harmony, [hid]);
            TorannMagicDefOf.TM_ChiHD = origChiHd;
            TorannMagicDefOf.TM_EnchantedBodyHD = origEnchHd;
            Current.Game = previousGame;
        }
    }

    private static bool SkipBoundary() => false;
    private static bool StubCell(ref IntVec3 __result) { __result = new IntVec3(6, 0, 5); return false; }

    private static void ArcaneEconomyDeepMagicyteStaffRechargeAndMegaprojects(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);

        // 1. Verify Deep-Drillable RawMagicyte XML
        var stonesXml = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Item_EnchantmentStones.xml"));
        XElement rawMag = stonesXml.Root!.Elements("ThingDef").Single(e => (string?)e.Element("defName") == "RawMagicyte");
        Check.Equal("0.35", rawMag.Element("deepCommonality")?.Value, "RawMagicyte is deep-drillable (0.35 commonality)");
        Check.Equal("18", rawMag.Element("deepCountPerPortion")?.Value, "RawMagicyte yields 18 per deep-drill portion");

        // 2. Verify Arcane Economy items, hediffs, and flexible textile / stove / pomana recipes
        var itemsXml = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Items_ArcaneEconomy.xml"));
        var itemsByDef = itemsXml.Root!.Elements("ThingDef").ToDictionary(e => e.Element("defName")!.Value);
        foreach (string expected in new[] { "TM_StaminaTonic", "TM_ChiElixir", "TM_PsiDraught", "TM_BloodVessel", "TM_MealPomanaLavish", "TM_LichPhylactery" })
            Check.Equal(true, itemsByDef.ContainsKey(expected), "Items_ArcaneEconomy defines " + expected);
        foreach (string tonic in new[] { "TM_StaminaTonic", "TM_ChiElixir", "TM_PsiDraught", "TM_BloodVessel" })
            Check.Equal("DrugPillBase", itemsByDef[tonic].Attribute("ParentName")?.Value, tonic + " uses DrugPillBase because recipes live in Recipes_ArcaneEconomy.xml");

        var recipesXml = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "RecipeDefs", "Recipes_ArcaneEconomy.xml"));
        var recipeNames = recipesXml.Root!.Elements("RecipeDef").Select(e => e.Element("defName")!.Value).ToHashSet();
        foreach (string expected in new[]
        {
            "TM_Make_UnfinishedAdvArcane_ArcaneTextile",
            "TM_Make_UnfinishedMasterTome_ArcaneTextile",
            "TM_Make_UnfinishedMartial_ArcaneTextile",
            "TM_BrewManaPotion_ArcaneStove",
            "TM_Brew_StaminaTonic",
            "TM_Brew_ChiElixir",
            "TM_Brew_PsiDraught",
            "TM_Brew_BloodVessel",
            "TM_Cook_MealPomanaLavish",
            "TM_Make_ChemfuelFromPomanaMash"
        })
        {
            Check.Equal(true, recipeNames.Contains(expected), "Recipes_ArcaneEconomy defines " + expected);
        }

        // 3. Verify Rechargeable Spell Staves (3/10 -> 10/10 consuming 7 * 15 = 105 RawMagicyte)
        ThingDef magDef = MakeHeadlessThingDef("RawMagicyte", 1000, typeof(Thing));
        magDef.thingClass = typeof(Thing);
        TorannMagicDefOf.RawMagicyte = magDef;
        ThingDef staffDef = MakeHeadlessThingDef("TM_SpellStaff_Fireball_RechargeTest", 1);
        var staffProps = new CompProperties_SpellItem { spell = SpellItemKind.Fireball, maxUses = 10, requiresEquipped = true };
        var staffItem = new ThingWithComps { def = staffDef, stackCount = 1 };
        var compSpell = new CompSpellItem { parent = staffItem };
        compSpell.Initialize(staffProps);
        Set(staffItem, "comps", new List<ThingComp> { compSpell });
        Set(compSpell, "remainingUses", 3);

        var holder = PawnWithComps(true, false);
        holder.pawn.inventory = new Pawn_InventoryTracker(holder.pawn);
        var magInv = new Thing { def = magDef, stackCount = 150 };
        var prevGame = Current.Game;
        var assembly = Assembly.Load("0Harmony");
        var ht = assembly.GetType("HarmonyLib.Harmony")!;
        string hid = "rwom.block5.megaproject." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(ht, hid)!;
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "tickManager", new TickManager());
            Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var world2 = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world2.factionManager = new FactionManager();
            var playerFac2 = new Faction { def = new FactionDef { isPlayer = true } };
            world2.factionManager.AllFactionsListForReading.Add(playerFac2);
            Set(world2.factionManager, "ofPlayer", playerFac2);
            Set(Current.Game, "worldInt", world2);

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(30, 1, 30) };
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            map.events = new MapEvents(map);
            map.listerMergeables = new ListerMergeables(map);
            if (DefDatabase<DesignationDef>.GetNamedSilentFail("Block5TestDesignation") == null)
                DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "Block5TestDesignation" });
            map.reservationManager = new Verse.AI.ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            map.designationManager = new DesignationManager(map);
            var megaComp = new MapComponent_ArcaneMegaprojects(map);
            map.components = new List<MapComponent> { megaComp };
            Set(Current.Game, "maps", new List<Map> { map });

            var invList = (List<Thing>)typeof(ThingOwner<Thing>).GetField("innerList", Flags)!.GetValue(holder.pawn.inventory.innerContainer)!;
            invList.Add(magInv);
            magInv.holdingOwner = holder.pawn.inventory.innerContainer;

            Check.Equal(true, compSpell.CanRechargeStaff(out int missingCharges, out int magNeeded), "Partially spent 3/10 staff is rechargeable");
            Check.Equal(7, missingCharges, "7 missing charges detected");
            Check.Equal(105, magNeeded, "105 Raw Magicyte needed for +7 charges");
            int restored = compSpell.TryRechargeWithMagicyte(holder.pawn);
            Check.Equal(7, restored, "Restored all 7 spent charges");
            Check.Equal(10, compSpell.RemainingUses, "Staff restored to 10/10 charges");
            Check.Equal(45, magInv.stackCount, "Consumed exact 105 Raw Magicyte from inventory");

            // 4. Verify LargeCircleMegaprojects Leyline Beacon
            var skip = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(MegaUpdateBlock5Tests).GetMethod(nameof(SkipBoundary), Flags)!)!;
            foreach (var m in typeof(FleckMaker).GetMethods().Where(m => m.Name == "ThrowLightningGlow"))
                ht.GetMethod("Patch")!.Invoke(harmony, [m, skip, null, null, null]);
            foreach (var m in typeof(Messages).GetMethods().Where(m => m.Name == "Message"))
                ht.GetMethod("Patch")!.Invoke(harmony, [m, skip, null, null, null]);

            ThingDef goldDef = MakeHeadlessThingDef("Gold", 500, typeof(Thing));
            goldDef.thingClass = typeof(Thing);
            var magOnMap = new Thing { def = magDef, stackCount = 300 };
            var goldOnMap = new Thing { def = goldDef, stackCount = 20 };
            Set(magOnMap, "mapIndexOrState", (sbyte)0); Set(magOnMap, "positionInt", new IntVec3(8, 0, 8));
            Set(goldOnMap, "mapIndexOrState", (sbyte)0); Set(goldOnMap, "positionInt", new IntVec3(9, 0, 8));
            Set(map.listerThings, "listsByDef", new Dictionary<ThingDef, List<Thing>>
            {
                { magDef, [magOnMap] },
                { goldDef, [goldOnMap] }
            });

            var circleDef = MakeHeadlessThingDef("MagicCircle_MegaprojectTest", 1, typeof(Building_TMMagicCircle));
            circleDef.category = ThingCategory.Building;
            var circle = (Building_TMMagicCircle)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMMagicCircle));
            circle.def = circleDef;
            Set(circle, "mapIndexOrState", (sbyte)0);
            Set(circle, "positionInt", new IntVec3(10, 0, 10));

            Set(holder.magic, "isMagicUser", true);
            Check.Equal(true, LargeCircleMegaprojects.TryExecuteMegaproject(holder.pawn, circle, ArcaneMegaprojectKind.LeylineBeacon),
                "Leyline Beacon megaproject executes with 250 Magicyte + 15 Gold");
            Check.Equal(50, magOnMap.stackCount, "Consumed exact 250 Raw Magicyte");
            Check.Equal(5, goldOnMap.stackCount, "Consumed exact 15 Gold");
            Check.Equal(true, MapComponent_ArcaneMegaprojects.HasActiveLeylineSurge(map), "Map-wide Leyline Surge is active for 5 days");
        }
        finally
        {
            ht.GetMethod("UnpatchAll")!.Invoke(harmony, [hid]);
            Current.Game = prevGame;
        }

        // 5. Verify 7-Language Localization Parity
        string[] languages = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified"];
        HashSet<string>? enKeys = null;
        foreach (string lang in languages)
        {
            string xmlPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_MegaUpdateBlock5.xml");
            Check.Equal(true, File.Exists(xmlPath), $"Block 5 localization exists for {lang}");
            var keys = XDocument.Load(xmlPath).Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
            if (enKeys == null)
            {
                enKeys = keys;
                Check.Equal(true, enKeys.Count >= 60, "English Block 5 keyed file has >= 60 keys");
            }
            else
            {
                Check.Equal(enKeys.Count, keys.Count, $"{lang} Block 5 key count matches English");
                foreach (string k in enKeys)
                    Check.Equal(true, keys.Contains(k), $"{lang} contains Block 5 key {k}");
            }
        }
    }
}
