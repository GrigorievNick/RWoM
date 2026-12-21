using System.Reflection;
using System.Runtime.CompilerServices;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.FleshDevelopment;
using TorannMagic.ModOptions;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class TrelloBugFixesTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("TrelloBugFixes.UndeadAutoEquipDefaultOffAndPersists", UndeadAutoEquipDefaultOffAndPersists);
        yield return new("TrelloBugFixes.RaiseUndeadPreservesProstheticsWithoutNullRemove", RaiseUndeadPreservesProstheticsWithoutNullRemove);
        yield return new("TrelloBugFixes.ModFactionTechLevelOverridesAndReset", ModFactionTechLevelOverridesAndReset);
        yield return new("TrelloBugFixes.LowTechFactionLoadoutClassTraderSeersAndWorldTechLevelAutoAdapt", LowTechFactionLoadoutClassTraderSeersAndWorldTechLevelAutoAdapt);
        yield return new("TrelloBugFixes.SuperSoldierRifleMasterGrantsSuppressingFireAndMk203GLForChargeRifle", SuperSoldierRifleMasterGrantsSuppressingFireAndMk203GLForChargeRifle);
    }

    private static void UndeadAutoEquipDefaultOffAndPersists(RuntimeFixture f)
    {
        var fresh = new FleshProgress();
        Check.Equal(false, fresh.AutoEquip, "AutoEquip defaults to off");
        Check.Equal(true, fresh.AutoDevour, "AutoDevour remains on by default");

        fresh.AutoEquip = true;
        string path = Path.Combine(f.WorkingDirectory, "flesh-autoequip.xml");
        try
        {
            Scribe.saver.InitSaving(path, "test");
            Scribe_Deep.Look(ref fresh, "progress");
            Scribe.saver.FinalizeSaving();
        }
        finally { Scribe.ForceStop(); }

        FleshProgress loaded = null!;
        try
        {
            Scribe.loader.InitLoading(path);
            Scribe_Deep.Look(ref loaded, "progress");
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }

        Check.NotNull(loaded, "FleshProgress loaded");
        Check.Equal(true, loaded.AutoEquip, "AutoEquip=true persists across save/load");
    }

    private static Pawn? raiseTestPawn;
    private static bool SkipHeadlessHealthSideEffects(Pawn ___pawn) => ___pawn != raiseTestPawn;
    private static bool RefreshMissingPartsOnly(HediffSet __instance, Pawn ___pawn)
    {
        if (___pawn != raiseTestPawn) return true;
        typeof(HediffSet).GetMethod("CacheMissingPartsCommonAncestors", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(__instance, null);
        return false;
    }

    private static void RaiseUndeadPreservesProstheticsWithoutNullRemove(RuntimeFixture f)
    {
        var race = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        race.race = new RaceProperties();
        var torso = new BodyPartRecord { def = new BodyPartDef { defName = "Torso" }, coverageAbsWithChildren = 1f };
        var arm = new BodyPartRecord { def = new BodyPartDef { defName = "Arm" }, parent = torso, coverageAbsWithChildren = 0.2f };
        var leg = new BodyPartRecord { def = new BodyPartDef { defName = "Leg" }, parent = torso, coverageAbsWithChildren = 0.25f };
        var foot = new BodyPartRecord { def = new BodyPartDef { defName = "Foot" }, parent = leg, coverageAbsWithChildren = 0.1f };
        torso.parts = [arm, leg];
        leg.parts = [foot];
        race.race.body = new BodyDef { defName = "RaiseTestBody", corePart = torso };
        race.race.body.ResolveReferences();

        var pawn = new Pawn { def = race };
        pawn.health = new Pawn_HealthTracker(pawn);

        var prosthetic = new Hediff_AddedPart { pawn = pawn, Part = leg, def = new HediffDef { defName = "BionicLeg", addedPartProps = new() } };
        var missingUnderProsthetic = new Hediff_MissingPart { pawn = pawn, Part = foot, def = new HediffDef { defName = "MissingBodyPart" } };
        var naturalMissingArm = new Hediff_MissingPart { pawn = pawn, Part = arm, def = new HediffDef { defName = "MissingBodyPart" } };
        var scar = new Hediff_Injury { pawn = pawn, Part = torso, def = new HediffDef { defName = "Cut" } };
        var permanent = new HediffComp_GetsPermanent { parent = scar, props = new HediffCompProperties_GetsPermanent() };
        scar.comps = [permanent];

        pawn.health.hediffSet.hediffs.AddRange([prosthetic, missingUnderProsthetic, naturalMissingArm, scar]);

        var assembly = Assembly.Load("0Harmony");
        var harmonyType = assembly.GetType("HarmonyLib.Harmony")!;
        var harmonyId = "rwom.regression.raise-prosthetic." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        var prefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(TrelloBugFixesTests).GetMethod(nameof(SkipHeadlessHealthSideEffects), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var dirtyPrefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(TrelloBugFixesTests).GetMethod(nameof(RefreshMissingPartsOnly), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var patch = harmonyType.GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 5);
        raiseTestPawn = pawn;
        try
        {
            patch.Invoke(harmony, [typeof(HediffSet).GetMethod("DirtyCache"), dirtyPrefix, null, null, null]);
            patch.Invoke(harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange"), prefix, null, null, null]);
            permanent.IsPermanent = true;
            typeof(HediffSet).GetMethod("CacheMissingPartsCommonAncestors", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(pawn.health.hediffSet, null);

            var projType = typeof(TorannMagicDefOf).Assembly.GetType("TorannMagic.Projectile_RaiseUndead", true)!;
            var method = projType.GetMethod("RemoveHediffsAddictionsAndPermanentInjuries", BindingFlags.Public | BindingFlags.Static)!;
            method.Invoke(null, [pawn]);

            var remaining = pawn.health.hediffSet.hediffs;
            Check.Equal(false, remaining.Contains(naturalMissingArm), "natural missing part restored");
            Check.Equal(false, remaining.Contains(scar), "permanent scar removed");
            Check.Equal(true, remaining.Contains(prosthetic), "prosthetic preserved");
            Check.Equal(true, remaining.Contains(missingUnderProsthetic), "missing natural part under prosthetic does not crash or vanish");
        }
        finally
        {
            raiseTestPawn = null;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
        }
    }

    private static void ModFactionTechLevelOverridesAndReset(RuntimeFixture f)
    {
        var priorSettings = Settings.Instance;
        var seers = new FactionDef { defName = "Seers", label = "arcane fold", techLevel = TechLevel.Neolithic };
        var coven = new FactionDef { defName = "TM_DarkCoven", label = "dark coven", techLevel = TechLevel.Industrial };
        var hunters = new FactionDef { defName = "TM_MageHunters", label = "mage hunters", techLevel = TechLevel.Industrial };
        var skeletal = new FactionDef { defName = "TM_SkeletalFaction", label = "Skeletal", techLevel = TechLevel.Neolithic, hidden = true };

        var added = new List<FactionDef>();
        void Ensure(FactionDef def)
        {
            if (DefDatabase<FactionDef>.GetNamedSilentFail(def.defName) == null)
            {
                DefDatabase<FactionDef>.Add(def);
                added.Add(def);
            }
        }

        try
        {
            Ensure(seers); Ensure(coven); Ensure(hunters); Ensure(skeletal);
            seers = DefDatabase<FactionDef>.GetNamed("Seers");
            coven = DefDatabase<FactionDef>.GetNamed("TM_DarkCoven");
            hunters = DefDatabase<FactionDef>.GetNamed("TM_MageHunters");
            skeletal = DefDatabase<FactionDef>.GetNamed("TM_SkeletalFaction");
            seers.techLevel = TechLevel.Neolithic;
            coven.techLevel = TechLevel.Industrial;
            hunters.techLevel = TechLevel.Industrial;
            skeletal.techLevel = TechLevel.Neolithic;
            skeletal.hidden = true;

            var resetCache = typeof(ModFactionTechSettings).GetMethod("ResetOriginalCacheForTests", BindingFlags.NonPublic | BindingFlags.Static)!;
            resetCache.Invoke(null, null);
            Settings.Instance = new Settings();
            ModFactionTechSettings.ApplyAll();

            Check.Equal(TechLevel.Neolithic, seers.techLevel, "Seers default preserved");
            Check.Equal(TechLevel.Industrial, coven.techLevel, "Dark Coven default preserved");

            ModFactionTechSettings.SetOverride("TM_DarkCoven", TechLevel.Medieval);
            Check.Equal(TechLevel.Medieval, coven.techLevel, "Single override applies immediately");
            Check.Equal(TechLevel.Medieval, ModFactionTechSettings.GetOverride("TM_DarkCoven"), "Override stored");

            ModFactionTechSettings.SetAllVisible(TechLevel.Medieval);
            Check.Equal(TechLevel.Medieval, seers.techLevel, "Visible Seers set to Medieval");
            Check.Equal(TechLevel.Medieval, hunters.techLevel, "Visible Mage Hunters set to Medieval");
            Check.Equal(TechLevel.Neolithic, skeletal.techLevel, "Hidden faction left untouched by SetAllVisible");

            string savePath = Path.Combine(f.WorkingDirectory, "faction-tech-settings.xml");
            var saving = Settings.Instance;
            try
            {
                Scribe.saver.InitSaving(savePath, "test");
                Scribe_Deep.Look(ref saving, "settings");
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            Settings loaded = null!;
            try
            {
                Scribe.loader.InitLoading(savePath);
                Scribe_Deep.Look(ref loaded, "settings");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Settings.Instance = loaded;
            coven.techLevel = TechLevel.Industrial;
            ModFactionTechSettings.ApplyAll();
            Check.Equal(TechLevel.Medieval, coven.techLevel, "Saved override reapplies after reload");

            ModFactionTechSettings.ResetAll();
            Check.Equal(TechLevel.Neolithic, seers.techLevel, "Reset restores Seers to Neolithic");
            Check.Equal(TechLevel.Industrial, coven.techLevel, "Reset restores Dark Coven to Industrial");
            Check.Equal(TechLevel.Industrial, hunters.techLevel, "Reset restores Mage Hunters to Industrial");
            Check.Equal(0, Settings.Instance.FactionTechLevelOverrides.Count, "Reset clears overrides");
        }
        finally
        {
            typeof(ModFactionTechSettings).GetMethod("ResetOriginalCacheForTests", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            Settings.Instance = priorSettings;
        }
    }

    private static void SuperSoldierRifleMasterGrantsSuppressingFireAndMk203GLForChargeRifle(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        bool priorBeta = ClassProgressionFeature.Enabled;
        ClassProgressionFeature.Enabled = true;

        var oldDefs = new Dictionary<TMAbilityDef, Type>();
        foreach (string name in new[] { "TM_SuperSoldierFieldDressing", "TM_CQC", "TM_PistolSpec", "TM_RifleSpec", "TM_ShotgunSpec", "TM_PistolWhip", "TM_SuppressingFire", "TM_Mk203GL", "TM_Buckshot", "TM_BreachingCharge" })
        {
            var def = DefDatabase<TMAbilityDef>.GetNamedSilentFail(name) ?? f.AddAbility(name);
            oldDefs[def] = def.abilityClass;
            def.abilityClass = typeof(PawnAbility);
        }

        try
        {
            var pathType = typeof(ClassIdentity).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierMartialPath", true)!;
            var profileType = typeof(ClassIdentity).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierWeaponProfile", true)!;

            // 1. Rifle Master gets BOTH TM_SuppressingFire and TM_Mk203GL, and Gun_ChargeRifle matches
            var (pawn, _, might) = PawnWithComps(false, true);
            var prog = new CompClassProgression { parent = pawn };
            pawn.AllComps.Add(prog);
            var state = new ClassProgressionState(Vocation.Warrior);
            Check.Equal(true, state.TryAddFoundation("rwom.supersoldier", DisciplineDomain.Might), "foundation added");
            var disc = state.Find("rwom.supersoldier")!;
            Set(prog, "state", state);
            Set(disc, "stage", InitiationStage.Master);
            var training = pathType.GetMethod("Training", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [disc])!;
            Set(training, "School", "TM_RifleSpec");

            var instance = Activator.CreateInstance(pathType, true)!;
            var restore = pathType.GetMethod("Restore", BindingFlags.NonPublic | BindingFlags.Instance)!;
            restore.Invoke(instance, [might, disc]);
            restore.Invoke(instance, [might, disc]); // idempotent

            Check.Equal(true, might.skill_SuppressingFire, "Rifle Master sets skill_SuppressingFire");
            Check.Equal(true, might.skill_Mk203GL, "Rifle Master sets skill_Mk203GL");
            Check.Equal(1, might.AbilityData.Powers.Count(p => p.Def.defName == "TM_SuppressingFire"), "TM_SuppressingFire granted once");
            Check.Equal(1, might.AbilityData.Powers.Count(p => p.Def.defName == "TM_Mk203GL"), "TM_Mk203GL granted once");

            // Equip a Charge Rifle and verify SuperSoldierWeaponProfile recognizes it
            var tracker = new Pawn_EquipmentTracker(pawn);
            Set(pawn, "equipment", tracker);
            var chargeDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            chargeDef.defName = "Gun_ChargeRifle";
            chargeDef.category = ThingCategory.Item;
            chargeDef.equipmentType = EquipmentType.Primary;
            chargeDef.thingClass = typeof(ThingWithComps);
            chargeDef.comps = [new CompProperties { compClass = typeof(CompEquippable) }];
            Set(chargeDef, "verbs", new List<VerbProperties> { new VerbProperties { verbClass = typeof(Verb_Shoot), range = 25.9f } });
            var gun = new ThingWithComps { def = chargeDef, stackCount = 1 };
            var held = (ThingOwner<ThingWithComps>)tracker.GetDirectlyHeldThings();
            var innerList = (List<ThingWithComps>)typeof(ThingOwner<ThingWithComps>).GetField("innerList", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(held)!;
            innerList.Add(gun);
            gun.holdingOwner = held;

            Check.Equal(true, SuperSoldierWeapons.Matches(chargeDef, "TM_RifleSpec"), "Gun_ChargeRifle matches TM_RifleSpec");
            Check.Equal(true, (bool)profileType.GetMethod("ReadyWeapon", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [pawn])!, "SuperSoldierWeaponProfile.ReadyWeapon accepts Gun_ChargeRifle");

            // 2. Shotgun Master gets BOTH TM_Buckshot and TM_BreachingCharge
            var (pawn2, _, might2) = PawnWithComps(false, true);
            var prog2 = new CompClassProgression { parent = pawn2 };
            pawn2.AllComps.Add(prog2);
            var state2 = new ClassProgressionState(Vocation.Warrior);
            state2.TryAddFoundation("rwom.supersoldier", DisciplineDomain.Might);
            var disc2 = state2.Find("rwom.supersoldier")!;
            Set(prog2, "state", state2);
            Set(disc2, "stage", InitiationStage.Master);
            var training2 = pathType.GetMethod("Training", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [disc2])!;
            Set(training2, "School", "TM_ShotgunSpec");

            restore.Invoke(instance, [might2, disc2]);
            Check.Equal(true, might2.skill_Buckshot, "Shotgun Master sets skill_Buckshot");
            Check.Equal(true, might2.skill_BreachingCharge, "Shotgun Master sets skill_BreachingCharge");
            Check.Equal(1, might2.AbilityData.Powers.Count(p => p.Def.defName == "TM_Buckshot"), "TM_Buckshot granted once");
            Check.Equal(1, might2.AbilityData.Powers.Count(p => p.Def.defName == "TM_BreachingCharge"), "TM_BreachingCharge granted once");
        }
        finally
        {
            ClassProgressionFeature.Enabled = priorBeta;
            foreach (var kv in oldDefs) kv.Key.abilityClass = kv.Value;
        }
    }

    private static void LowTechFactionLoadoutClassTraderSeersAndWorldTechLevelAutoAdapt(RuntimeFixture f)
    {
        var priorSettings = Settings.Instance;
        var addedThings = new List<ThingDef>();
        var addedLoot = new List<ThingSetMakerDef>();
        var addedTraders = new List<TraderKindDef>();
        var addedKinds = new List<PawnKindDef>();
        var addedFactions = new List<FactionDef>();

        ThingDef EnsureThing(string name, TechLevel tl, bool ranged = false)
        {
            var existing = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            if (existing != null) return existing;
            var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            td.defName = name;
            td.label = name;
            td.techLevel = tl;
            td.comps = new List<CompProperties>();
            if (ranged)
            {
                td.weaponTags = new List<string> { "NeolithicRangedHeavy" };
            }
            DefDatabase<ThingDef>.Add(td);
            addedThings.Add(td);
            return td;
        }

        ThingSetMakerDef EnsureLoot(string name)
        {
            var existing = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail(name);
            if (existing != null) return existing;
            var ld = new ThingSetMakerDef { defName = name, label = name };
            DefDatabase<ThingSetMakerDef>.Add(ld);
            addedLoot.Add(ld);
            return ld;
        }

        try
        {
            var flakVest = EnsureThing("Apparel_FlakVest", TechLevel.Industrial);
            var duster = EnsureThing("Apparel_Duster", TechLevel.Medieval);
            var simpleHelm = EnsureThing("Apparel_SimpleHelmet", TechLevel.Industrial);
            var plateArmor = EnsureThing("Apparel_PlateArmor", TechLevel.Medieval);
            var ancientMail = EnsureThing("AncientMail", TechLevel.Medieval);
            var jacket = EnsureThing("Apparel_Jacket", TechLevel.Medieval);
            var cape = EnsureThing("Apparel_Cape", TechLevel.Medieval);
            var hood = EnsureThing("Apparel_HatHood", TechLevel.Medieval);
            var tribal = EnsureThing("Apparel_TribalA", TechLevel.Neolithic);
            var warMask = EnsureThing("Apparel_WarMask", TechLevel.Neolithic);
            var warVeil = EnsureThing("Apparel_WarVeil", TechLevel.Neolithic);
            var survivalMeal = EnsureThing("MealSurvivalPack", TechLevel.Industrial);
            var pemmican = EnsureThing("Pemmican", TechLevel.Neolithic);
            var medInd = EnsureThing("MedicineIndustrial", TechLevel.Industrial);
            var medHerb = EnsureThing("MedicineHerbal", TechLevel.Neolithic);
            var neutro = EnsureThing("Neutroamine", TechLevel.Industrial);
            var jade = EnsureThing("Jade", TechLevel.Neolithic);
            var sniperGun = EnsureThing("Gun_SniperRifle", TechLevel.Industrial, ranged: true);
            var greatBow = EnsureThing("Bow_Great", TechLevel.Neolithic, ranged: true);

            var outlanderLoot = EnsureLoot("OutlanderRaidLootMaker");
            var tribeLoot = EnsureLoot("TribeRaidLootMaker");

            var guildCaravan = DefDatabase<TraderKindDef>.GetNamedSilentFail("TM_AssassinGuild_Caravan");
            if (guildCaravan == null)
            {
                guildCaravan = new TraderKindDef
                {
                    defName = "TM_AssassinGuild_Caravan",
                    stockGenerators = new List<StockGenerator>()
                };
                DefDatabase<TraderKindDef>.Add(guildCaravan);
                addedTraders.Add(guildCaravan);
            }
            else
            {
                guildCaravan.stockGenerators = new List<StockGenerator>();
            }

            FieldInfo sgThingField = typeof(StockGenerator_SingleDef).GetField("thingDef", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
            StockGenerator_SingleDef MakeStock(ThingDef td, int min, int max)
            {
                var sg = new StockGenerator_SingleDef { countRange = new IntRange(min, max) };
                sgThingField.SetValue(sg, td);
                return sg;
            }

            var sgMeal = MakeStock(survivalMeal, 8, 16);
            var sgMed = MakeStock(medInd, 4, 10);
            var sgNeutro = MakeStock(neutro, 10, 25);
            var sgSniper = MakeStock(sniperGun, 0, 1);
            var sgDuster = MakeStock(duster, 1, 2);
            guildCaravan.stockGenerators.AddRange(new StockGenerator[] { sgMeal, sgMed, sgNeutro, sgSniper, sgDuster });

            FactionDef MakeOrResetFaction(string defName, TechLevel tl)
            {
                var fd = DefDatabase<FactionDef>.GetNamedSilentFail(defName);
                if (fd == null)
                {
                    fd = new FactionDef { defName = defName, label = defName };
                    DefDatabase<FactionDef>.Add(fd);
                    addedFactions.Add(fd);
                }
                fd.techLevel = tl;
                fd.hidden = false;
                fd.raidLootMaker = outlanderLoot;
                return fd;
            }

            var guild = MakeOrResetFaction("TM_AssassinGuild", TechLevel.Industrial);
            guild.caravanTraderKinds = new List<TraderKindDef> { guildCaravan };
            var order = MakeOrResetFaction("TM_WarriorOrder", TechLevel.Industrial);
            var hunters = MakeOrResetFaction("TM_MageHunters", TechLevel.Industrial);
            var seers = MakeOrResetFaction("Seers", TechLevel.Neolithic);

            PawnKindDef MakeOrResetKind(string defName, FactionDef fac, string[] weapons, ThingDef[] reqApparel, string? roleId = null)
            {
                var kd = DefDatabase<PawnKindDef>.GetNamedSilentFail(defName);
                if (kd == null)
                {
                    kd = new PawnKindDef { defName = defName, label = defName };
                    DefDatabase<PawnKindDef>.Add(kd);
                    addedKinds.Add(kd);
                }
                kd.defaultFactionDef = fac;
                kd.weaponTags = new List<string>(weapons);
                kd.apparelTags = new List<string> { "IndustrialBasic" };
                kd.apparelRequired = new List<ThingDef>(reqApparel);
                kd.modExtensions = roleId != null
                    ? new List<DefModExtension> { new TorannMagic.Factions.FactionClassRole { profileId = roleId } }
                    : new List<DefModExtension>();
                return kd;
            }

            var stalker = MakeOrResetKind("TM_GuildStalker", guild, new[] { "SniperRifle" }, new[] { duster }, "rwom.sniper");
            var recruit = MakeOrResetKind("TM_OrderRecruit", order, new[] { "MedievalMeleeDecent" }, new[] { flakVest }, "rwom.gladiator");
            var champion = MakeOrResetKind("TM_OrderChampion", order, new[] { "MedievalMeleeAdvanced" }, new[] { ancientMail, simpleHelm }, "rwom.commander");
            var suppressor = MakeOrResetKind("TM_MageHunterSuppressor", hunters, new[] { "IndustrialGunAdvanced" }, new[] { flakVest });
            var vanguard = MakeOrResetKind("TM_MageHunterVanguard", hunters, new[] { "MedievalMeleeDecent" }, new[] { plateArmor, simpleHelm });
            var tracker = MakeOrResetKind("TM_MageHunterTracker", hunters, new[] { "MedievalMeleeDecent" }, new[] { duster });

            var mercSlasher = MakeOrResetKind("Mercenary_Slasher", null!, new[] { "MedievalMeleeDecent" }, Array.Empty<ThingDef>());
            var seerBowman = MakeOrResetKind("SeerBowman", seers, new[] { "SeerBowman" }, Array.Empty<ThingDef>());
            seerBowman.apparelTags = new List<string> { "Neolithic", "Outlander", "Military", "BeltDefensePop" };
            seerBowman.techHediffsTags = new List<string> { "Advanced" };
            seerBowman.techHediffsChance = 0.25f;
            seerBowman.inventoryOptions = new PawnInventoryOption { thingDef = medInd, countRange = new IntRange(1, 2) };
            seers.pawnGroupMakers = new List<PawnGroupMaker>
            {
                new PawnGroupMaker
                {
                    options = new List<PawnGenOption>
                    {
                        new PawnGenOption { kind = mercSlasher, selectionWeight = 7f },
                        new PawnGenOption { kind = seerBowman, selectionWeight = 10f }
                    }
                }
            };

            var resetCache = typeof(ModFactionTechSettings).GetMethod("ResetOriginalCacheForTests", BindingFlags.NonPublic | BindingFlags.Static)!;
            resetCache.Invoke(null, null);
            Settings.Instance = new Settings();
            ModFactionTechSettings.ApplyAll();

            // 1. Default Archotech/normal game: Industrial factions stay Industrial, Seers keeps classic group & bionics
            Check.Equal(TechLevel.Industrial, guild.techLevel, "Default Assassin Guild is Industrial");
            Check.Equal("rwom.sniper", stalker.GetModExtension<TorannMagic.Factions.FactionClassRole>().profileId, "Default Guild Stalker is Sniper");
            Check.Equal(2, seers.pawnGroupMakers[0].options.Count, "Seers keeps Mercenary_Slasher in normal full-tech world");

            // 2. Simulate World Tech Level slider lowered to Medieval (zero manual override needed!)
            var simField = typeof(TorannMagic.Factions.FactionLowTechLoadoutAdapter)
                .GetField("SimulatedWorldTechLevelForTests", BindingFlags.Static | BindingFlags.NonPublic)!;
            simField.SetValue(null, (TechLevel?)TechLevel.Medieval);
            TorannMagic.Factions.FactionLowTechLoadoutAdapter.RefreshIfWorldTechCapChanged(force: true);

            Check.Equal(TechLevel.Medieval, guild.techLevel, "World Tech Level=Medieval auto-adapts Assassin Guild to Medieval");
            Check.Equal(TechLevel.Medieval, order.techLevel, "World Tech Level=Medieval auto-adapts Warrior Order to Medieval");
            Check.Equal(TechLevel.Medieval, hunters.techLevel, "World Tech Level=Medieval auto-adapts Mage Hunters to Medieval");
            Check.Equal(tribeLoot, guild.raidLootMaker, "Low-tech faction swaps OutlanderRaidLootMaker -> TribeRaidLootMaker");

            // Guild Stalker becomes Ranger with bows/crossbows & cloak+hood!
            Check.Equal("rwom.ranger", stalker.GetModExtension<TorannMagic.Factions.FactionClassRole>().profileId, "Medieval Guild Stalker switches class role to Ranger");
            var traitResolver = typeof(TorannMagic.Factions.FactionClassAssignment).GetMethod("TraitName", BindingFlags.Static | BindingFlags.NonPublic)!;
            Check.Equal("Ranger", (string?)traitResolver.Invoke(null, ["rwom.ranger"]), "FactionClassAssignment maps rwom.ranger -> Ranger trait");
            Check.Equal(false, stalker.weaponTags.Contains("SniperRifle"), "SniperRifle tag removed at Medieval");
            Check.Equal(true, stalker.weaponTags.Contains("MedievalRanged") && stalker.weaponTags.Contains("NeolithicRangedHeavy"), "Medieval Stalker uses crossbows/greatbows");
            Check.Equal(true, stalker.apparelRequired.Contains(cape) && stalker.apparelRequired.Contains(hood), "Medieval Stalker wears Cape + Hood");

            // Warrior Order & Mage Hunters swap FlakVest / SimpleHelmet / IndustrialGunAdvanced
            Check.Equal(true, recruit.apparelRequired.Contains(jacket) && !recruit.apparelRequired.Contains(flakVest), "Medieval Order Recruit swaps FlakVest -> Jacket");
            Check.Equal(false, champion.apparelRequired.Contains(simpleHelm), "Medieval Order Champion removes Industrial SimpleHelmet");
            Check.Equal(true, suppressor.apparelRequired.Contains(plateArmor) && !suppressor.weaponTags.Contains("IndustrialGunAdvanced"),
                "Medieval Mage Hunter Suppressor swaps FlakVest & IndustrialGunAdvanced -> PlateArmor & bows/crossbows");
            Check.Equal(false, vanguard.apparelRequired.Contains(simpleHelm), "Medieval Vanguard removes Industrial SimpleHelmet");
            Check.Equal(true, tracker.apparelRequired.Contains(cape), "Medieval Tracker swaps Duster -> Cape");

            // Traders swap survival meals, industrial medicine, neutroamine, sniper rifle & duster
            Check.Equal(pemmican, (ThingDef?)sgThingField.GetValue(sgMeal), "Trader swaps MealSurvivalPack -> Pemmican");
            Check.Equal(medHerb, (ThingDef?)sgThingField.GetValue(sgMed), "Trader swaps MedicineIndustrial -> MedicineHerbal");
            Check.Equal(jade, (ThingDef?)sgThingField.GetValue(sgNeutro), "Trader swaps Neutroamine -> Jade");
            Check.Equal(greatBow, (ThingDef?)sgThingField.GetValue(sgSniper), "Trader swaps Gun_SniperRifle -> Bow_Great");
            Check.Equal(cape, (ThingDef?)sgThingField.GetValue(sgDuster), "Trader swaps Apparel_Duster -> Apparel_Cape");

            // Seers scrubbed of Mercenary_Slasher, BeltDefensePop, Advanced bionics & MedicineIndustrial in low-tech world
            Check.Equal(1, seers.pawnGroupMakers[0].options.Count, "Low-tech world removes Mercenary_Slasher from Seers groups");
            Check.Equal(false, seerBowman.apparelTags.Contains("BeltDefensePop"), "Low-tech Seer removes BeltDefensePop");
            Check.Equal(0f, seerBowman.techHediffsChance, "Low-tech Seer disables Advanced bionics");
            Check.Equal(medHerb, seerBowman.inventoryOptions.thingDef, "Low-tech Seer swaps MedicineIndustrial -> MedicineHerbal");

            // MageHunterSuppression.EquipmentResistance recognizes Medieval/Neolithic replacement armors
            var supType = typeof(TorannMagic.Factions.ReclaimedFactions).Assembly.GetType("TorannMagic.Factions.MageHunterSuppression", true)!;
            var eqRes = supType.GetMethod("EquipmentResistance", BindingFlags.Static | BindingFlags.NonPublic)!;
            var hunterFactionInst = new Faction { def = hunters };
            var supPawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
            typeof(Thing).GetField("factionInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(supPawn, hunterFactionInst);
            supPawn.kindDef = suppressor;
            supPawn.apparel = new Pawn_ApparelTracker(supPawn);
            var wornPlate = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
            wornPlate.def = plateArmor;
            wornPlate.stackCount = 1;
            var owner = supPawn.apparel.GetDirectlyHeldThings();
            var innerList = (System.Collections.IList)owner.GetType()
                .GetField("innerList", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(owner)!;
            innerList.Add(wornPlate);
            Check.Equal(true, Math.Abs((float)eqRes.Invoke(null, [supPawn])! - 0.25f) < 0.001f,
                "Medieval Mage Hunter Suppressor keeps 25% magic resistance with PlateArmor");

            // 3. Neolithic step-down replaces Medieval armor/weapons with Tribalwear & Neolithic melee/bows
            simField.SetValue(null, (TechLevel?)TechLevel.Neolithic);
            TorannMagic.Factions.FactionLowTechLoadoutAdapter.RefreshIfWorldTechCapChanged(force: true);
            Check.Equal(TechLevel.Neolithic, hunters.techLevel, "World Tech Level=Neolithic steps Mage Hunters down to Neolithic");
            Check.Equal(true, recruit.apparelRequired.Contains(tribal) && recruit.weaponTags.Contains("NeolithicMeleeDecent"),
                "Neolithic Order Recruit uses Tribalwear and Neolithic melee");
            Check.Equal(true, vanguard.apparelRequired.Contains(tribal) && vanguard.apparelRequired.Contains(warMask),
                "Neolithic Vanguard uses Tribalwear and WarMask");

            // 4. Returning World Tech Level to Archotech (or disabling AutoAdapt) restores 100% of original Industrial defs!
            simField.SetValue(null, (TechLevel?)TechLevel.Archotech);
            TorannMagic.Factions.FactionLowTechLoadoutAdapter.RefreshIfWorldTechCapChanged(force: true);
            Check.Equal(TechLevel.Industrial, guild.techLevel, "Returning world to Archotech restores Industrial tech level");
            Check.Equal("rwom.sniper", stalker.GetModExtension<TorannMagic.Factions.FactionClassRole>().profileId, "Restores Sniper class role");
            Check.Equal(true, stalker.weaponTags.Contains("SniperRifle") && stalker.apparelRequired.Contains(duster), "Restores SniperRifle & Duster");
            Check.Equal(true, recruit.apparelRequired.Contains(flakVest), "Restores Order Recruit FlakVest");
            Check.Equal(true, suppressor.apparelRequired.Contains(flakVest) && suppressor.weaponTags.Contains("IndustrialGunAdvanced"), "Restores Suppressor FlakVest & gun");
            Check.Equal(sniperGun, (ThingDef?)sgThingField.GetValue(sgSniper), "Restores Trader Gun_SniperRifle");
            Check.Equal(outlanderLoot, guild.raidLootMaker, "Restores OutlanderRaidLootMaker");
            Check.Equal(2, seers.pawnGroupMakers[0].options.Count, "Restores Seers Mercenary_Slasher");
            Check.Equal(0.25f, seerBowman.techHediffsChance, "Restores Seers bionics chance");

            // 5. 8-language localization parity check for new TM_ModFactions.xml keys
            string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian" };
            string[] requiredKeys = { "TM_ModFactionTechAutoBadge", "TM_ModFactionTechAutoWorld", "TM_ModFactionTechAutoWorldDesc", "TM_ModFactionTechAllNeolithic" };
            foreach (string lang in langs)
            {
                string xmlPath = Path.Combine(f.Repository, "Languages", lang, "Keyed", "TM_ModFactions.xml");
                Check.Equal(true, File.Exists(xmlPath), $"Missing {xmlPath}");
                string xml = File.ReadAllText(xmlPath);
                foreach (string key in requiredKeys)
                    Check.Equal(true, xml.Contains($"<{key}>"), $"{lang} TM_ModFactions.xml contains {key}");
            }
        }
        finally
        {
            typeof(ModFactionTechSettings).GetMethod("ResetOriginalCacheForTests", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, null);
            Settings.Instance = priorSettings;
        }
    }
}
