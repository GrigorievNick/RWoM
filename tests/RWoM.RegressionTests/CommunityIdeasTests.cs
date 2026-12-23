using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.ModOptions;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class CommunityIdeasTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("CommunityIdeas.CorpseChildClassedDonorOffersSinglePick", CorpseChildClassedDonorOffersSinglePick);
        yield return new("CommunityIdeas.CorpseChildClassicTraitHostileDonorFallback", CorpseChildClassicTraitHostileDonorFallback);
        yield return new("CommunityIdeas.AbilityBarHideLoadoutsCycleAndPersist", AbilityBarHideLoadoutsCycleAndPersist);
        yield return new("CommunityIdeas.ManaAllergyBlocksMagicLearningAndResurrection", ManaAllergyBlocksMagicLearningAndResurrection);
        yield return new("CommunityIdeas.HardModeHealingDiminishingReturnsAndToggle", HardModeHealingDiminishingReturnsAndToggle);
        yield return new("CommunityIdeas.ArcaneGrowthVatRunsOnRawMagicyteWithoutPowerGrid", ArcaneGrowthVatRunsOnRawMagicyteWithoutPowerGrid);
        yield return new("CommunityIdeas.IndoorInfrastructureAndTargetSelfWorkUnderThickRoof", IndoorInfrastructureAndTargetSelfWorkUnderThickRoof);
        yield return new("CommunityIdeas.RaiderBetaScalingFollowsColonyStageAndCombatPower", RaiderBetaScalingFollowsColonyStageAndCombatPower);
        yield return new("CommunityIdeas.RaiderBetaScalingIgnoreCapAndGeneMulticlass", RaiderBetaScalingIgnoreCapAndGeneMulticlass);
        yield return new("CommunityIdeas.ChainLightningDrawStrikesHandlesSkippedSlots", ChainLightningDrawStrikesHandlesSkippedSlots);
    }

    private static void CorpseChildClassedDonorOffersSinglePick(RuntimeFixture f)
    {
        var type = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.CorpseChildRules", true)!;
        var calc = type.GetMethod("Calculate", BindingFlags.Static | BindingFlags.NonPublic)!;
        var low = ((int xp, int picks, double activeChance, double passiveChance))calc.Invoke(null, [true, true, 0, 0])!;
        Check.Equal(240, low.xp, "classed donor keeps 240 XP");
        Check.Equal(1, low.picks, "classed donor grants at most one active pick");
        Check.Equal(0.25d, low.activeChance, "base chance remains 25%");
        Check.Equal(0.125d, low.passiveChance, "passive chance remains half of active");
    }

    private static void CorpseChildClassicTraitHostileDonorFallback(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        TorannMagicDefOf.TM_Firebolt.shouldInitialize = true;
        TorannMagicDefOf.TM_Firebolt.canCopy = true;
        var corpseChild = GrimoireProgressionTests.PawnWithComps(true, false);
        var ccComp = new CompClassProgression { parent = corpseChild.pawn };
        corpseChild.pawn.AllComps.Add(ccComp);
        ccComp.BeginNewProgression(Vocation.Mage);
        typeof(ClassProgressionState).GetMethod("ChooseCorpseChild", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(ccComp.State, [Vocation.Mage]);
        var ccPath = ccComp.State.Find("rwom.wanderer");

        // Classic-trait hostile donor with uninitialized MagicData (no learned flags set)
        var donor = GrimoireProgressionTests.PawnWithComps(true, false);
        donor.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire, 2));
        foreach (var p in donor.magic.MagicData.AllMagicPowersWithSkills) p.learned = false;

        var ccType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.CorpseChild", true)!;
        var candMethod = ccType.GetMethod("Candidates", BindingFlags.Static | BindingFlags.NonPublic)!;
        var candidates = ((IEnumerable<string>)candMethod.Invoke(null, [corpseChild.pawn, ccPath, donor.pawn, true, true])!).ToList();
        Check.Equal(true, candidates.Contains("M/TM_Firebolt"), "classic-trait hostile donor still offers its class spells to Corpse Child");
    }

    private static void IndoorInfrastructureAndTargetSelfWorkUnderThickRoof(RuntimeFixture f)
    {
        var policyType = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Compatibility.AbilityImpactRoofPolicy", true)!;
        var isIndoor = policyType.GetMethod("IsIndoorEffect", BindingFlags.Static | BindingFlags.NonPublic)!;

        foreach (var projType in new[] { typeof(Projectile_Heater), typeof(Projectile_Cooler), typeof(Projectile_PowerNode), typeof(Projectile_ChargeBattery) })
        {
            var proj = (AbilityUser.Projectile_AbilityBase)RuntimeHelpers.GetUninitializedObject(projType);
            Check.Equal(true, (bool)isIndoor.Invoke(null, [proj])!, projType.Name + " must work under overhead mountain roof");
        }

        var beltPouch = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
        beltPouch.defName = "TM_BeltPouch";
        beltPouch.MainVerb = new AbilityUser.VerbProperties_Ability { AbilityTargetCategory = AbilityUser.AbilityTargetCategory.TargetSelf };
        var defaultProj = (AbilityUser.Projectile_Ability)RuntimeHelpers.GetUninitializedObject(typeof(AbilityUser.Projectile_Ability));
        var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = "Projectile_Default";
        defaultProj.def = def;
        defaultProj.localAbilityDef = beltPouch;
        Check.Equal(true, (bool)isIndoor.Invoke(null, [defaultProj])!, "TargetSelf Projectile_Default (TM_BeltPouch) must work under overhead mountain roof");
    }

    private static void RaiderBetaScalingFollowsColonyStageAndCombatPower(RuntimeFixture f)
    {
        var scaleType = typeof(RaiderBetaScaling);
        var rollMethod = scaleType.GetMethod("RollTargetStage", BindingFlags.Static | BindingFlags.NonPublic)!;
        InitiationStage Roll(InitiationStage colony, float cp, float r) => (InitiationStage)rollMethod.Invoke(null, [colony, cp, r])!;

        // Foundation colony keeps all raiders at Foundation
        Check.Equal(InitiationStage.Foundation, Roll(InitiationStage.Foundation, 200f, 0.99f), "early colony keeps raiders at Foundation");
        // Adept colony rolls Foundation or Adept
        Check.Equal(InitiationStage.Foundation, Roll(InitiationStage.Adept, 75f, 0.2f), "adept colony low roll -> Foundation");
        Check.Equal(InitiationStage.Adept, Roll(InitiationStage.Adept, 75f, 0.8f), "adept colony high roll -> Adept");
        // Master colony rolls up to Master; weak combatPower caps at Adept; elite nudges up
        Check.Equal(InitiationStage.Master, Roll(InitiationStage.Master, 75f, 0.9f), "master colony high roll -> Master");
        Check.Equal(InitiationStage.Adept, Roll(InitiationStage.Master, 40f, 0.99f), "weak raider caps at Adept");
        Check.Equal(InitiationStage.Master, Roll(InitiationStage.Master, 150f, 0.5f), "elite raider nudges Adept -> Master");
        // Ascended colony can spawn Ascended raiders
        Check.Equal(InitiationStage.Ascended, Roll(InitiationStage.Ascended, 150f, 0.8f), "ascended colony elite -> Ascended");
    }

    private static void AbilityBarHideLoadoutsCycleAndPersist(RuntimeFixture f)
    {
        var profile = new AbilityBarProfile();
        Check.Equal(true, profile.IsEmpty, "fresh profile is empty");

        TMAbilityDef MakeDef(string name)
        {
            var d = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            d.defName = name;
            return d;
        }
        var firebolt = MakeDef("TM_Firebolt");
        var fireboltII = MakeDef("TM_Firebolt_II");
        var heal = MakeDef("TM_Heal");

        Check.Equal(true, profile.ShouldShow(firebolt), "visible by default");
        profile.SetHidden(AbilityBarProfile.CanonicalKey(firebolt), true);
        Check.Equal(false, profile.ShouldShow(firebolt), "hidden base spell");
        Check.Equal(false, profile.ShouldShow(fireboltII), "upgraded tier inherits hidden state");
        Check.Equal(true, profile.ShouldShow(heal), "other spell remains visible");

        int combat = profile.CreateLoadout("Combat", [AbilityBarProfile.CanonicalKey(firebolt)]);
        int support = profile.CreateLoadout("Support", [AbilityBarProfile.CanonicalKey(heal)]);
        profile.SelectLoadout(combat);
        Check.Equal(true, profile.ShouldShow(fireboltII), "loadout whitelist shows upgraded tier even if hidden in All");
        Check.Equal(false, profile.ShouldShow(heal), "loadout hides non-member");

        profile.CycleLoadout();
        Check.Equal(support, profile.ActiveLoadoutIndex, "cycle advances to Support");
        Check.Equal(true, profile.ShouldShow(heal), "Support shows Heal");
        Check.Equal(false, profile.ShouldShow(firebolt), "Support hides Firebolt");

        string savePath = Path.Combine(f.WorkingDirectory, "ability-bar-profile.xml");
        try
        {
            Scribe.saver.InitSaving(savePath, "test");
            Scribe_Deep.Look(ref profile, "profile");
            Scribe.saver.FinalizeSaving();
        }
        finally { Scribe.ForceStop(); }

        AbilityBarProfile loaded = null!;
        try
        {
            Scribe.loader.InitLoading(savePath);
            Scribe_Deep.Look(ref loaded, "profile");
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }

        Check.NotNull(loaded, "profile loaded");
        Check.Equal(support, loaded.ActiveLoadoutIndex, "active loadout persisted");
        Check.Equal(true, loaded.IsHidden("TM_Firebolt"), "hidden ability persisted");
        Check.Equal(2, loaded.Loadouts.Count, "both loadouts persisted");

        loaded.DeleteLoadout(support);
        Check.Equal(-1, loaded.ActiveLoadoutIndex, "deleting active loadout falls back to All");
    }

    private static void ManaAllergyBlocksMagicLearningAndResurrection(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var (pawn, _, _) = PawnWithComps(false, false);
        var allergyDef = new TraitDef { defName = ManaAllergy.TraitDefName, degreeDatas = [new TraitDegreeData { degree = 0, label = "mana allergy" }] };
        var allergyTrait = new Trait(allergyDef, 0, false);

        Check.Equal(false, ManaAllergy.HasManaAllergy(pawn), "normal pawn has no mana allergy");
        var canBestow = typeof(ClassEnrollment).GetMethod("CanBestow", BindingFlags.Static | BindingFlags.NonPublic)!;
        Check.Equal(true, (bool)canBestow.Invoke(null, [pawn, true])!, "normal pawn can receive magic bestowal");

        pawn.story.traits.allTraits.Add(allergyTrait);
        Check.Equal(true, ManaAllergy.HasManaAllergy(pawn), "trait detected");
        Check.Equal(false, (bool)canBestow.Invoke(null, [pawn, true])!, "mana allergy blocks magic bestowal");
        Check.Equal(true, (bool)canBestow.Invoke(null, [pawn, false])!, "mana allergy still allows martial bestowal");

        var use = new CompUseEffect_LearnMagic();
        Check.Equal(false, use.CanBeUsedBy(pawn).Accepted, "mana allergy blocks magic class book");
    }

    private static Pawn? healTestPawn;
    private static bool SkipHealCache(Pawn ___pawn) => ___pawn != healTestPawn;

    private static void HardModeHealingDiminishingReturnsAndToggle(RuntimeFixture f)
    {
        var priorSettings = Settings.Instance;
        var priorGame = Current.Game;
        if (Current.Game == null)
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        }
        if (Current.Game.uniqueIDsManager == null)
        {
            Current.Game.uniqueIDsManager = new UniqueIDsManager();
        }
        if (Current.Game.tickManager == null)
        {
            Current.Game.tickManager = new TickManager();
        }
        var fatigueDef = DefDatabase<HediffDef>.GetNamedSilentFail(HardModeHealing.FatigueHediffDefName);
        if (fatigueDef == null)
        {
            fatigueDef = new HediffDef
            {
                defName = HardModeHealing.FatigueHediffDefName,
                hediffClass = typeof(Hediff),
                initialSeverity = 0.25f,
                maxSeverity = 1.0f
            };
            DefDatabase<HediffDef>.Add(fatigueDef);
        }

        var race = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        race.race = new RaceProperties();
        var pawn = new Pawn { def = race };
        pawn.health = new Pawn_HealthTracker(pawn);

        var assembly = Assembly.Load("0Harmony");
        var harmonyType = assembly.GetType("HarmonyLib.Harmony")!;
        var harmonyId = "rwom.regression.hardmode-heal." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        var prefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(CommunityIdeasTests).GetMethod(nameof(SkipHealCache), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var patch = harmonyType.GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 5);
        healTestPawn = pawn;

        try
        {
            patch.Invoke(harmony, [typeof(HediffSet).GetMethod("DirtyCache"), prefix, null, null, null]);
            patch.Invoke(harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange"), prefix, null, null, null]);

            Settings.Instance = new Settings { hardModeHealing = false };
            Check.Equal(20f, HardModeHealing.AdjustHealAmount(pawn, 20f, 0.25f), "disabled hard mode keeps 100% heal");
            Check.Equal(false, pawn.health.hediffSet.HasHediff(fatigueDef), "disabled hard mode adds no fatigue");

            Settings.Instance.hardModeHealing = true;
            float first = HardModeHealing.AdjustHealAmount(pawn, 20f, 0.25f);
            Check.Equal(true, Math.Abs(first - 9f) < 0.01f, "first hard mode heal is 45% (9 of 20)");
            Check.Equal(true, pawn.health.hediffSet.HasHediff(fatigueDef), "first heal applies fatigue hediff");

            float second = HardModeHealing.AdjustHealAmount(pawn, 20f, 0.50f);
            Check.Equal(true, second < first, "second heal diminishes due to fatigue");

            float third = HardModeHealing.AdjustHealAmount(pawn, 20f, 0.50f);
            Check.Equal(true, third < second, "third heal diminishes further");

            float saturated = HardModeHealing.AdjustHealAmount(pawn, 20f, 0.25f);
            Check.Equal(true, Math.Abs(saturated - 2f) < 0.05f, "saturated fatigue clamps at 10% floor (2 of 20)");

            string savePath = Path.Combine(f.WorkingDirectory, "hardmode-heal-settings.xml");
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

            Check.Equal(true, loaded.hardModeHealing, "hardModeHealing setting persists");
        }
        finally
        {
            healTestPawn = null;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
            Settings.Instance = priorSettings;
            Current.Game = priorGame;
        }
    }

    private static bool SkipSolidColorMaterial(ref UnityEngine.Material? __result) { __result = null; return false; }
    private static bool SkipTextureGet(ref UnityEngine.Texture2D? __result) { __result = null; return false; }
    private static Thing? arcaneVatTestTarget;
    private static bool SkipVatOverlays(CompPowerTrader __instance) => __instance?.parent != arcaneVatTestTarget;

    private static void ArcaneGrowthVatRunsOnRawMagicyteWithoutPowerGrid(RuntimeFixture f)
    {
        var assembly = Assembly.Load("0Harmony");
        var harmonyType = assembly.GetType("HarmonyLib.Harmony")!;
        var harmonyId = "rwom.regression.arcane-vat." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        var matPrefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(CommunityIdeasTests).GetMethod(nameof(SkipSolidColorMaterial), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var texPrefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(CommunityIdeasTests).GetMethod(nameof(SkipTextureGet), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var overlayPrefix = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(CommunityIdeasTests).GetMethod(nameof(SkipVatOverlays), BindingFlags.NonPublic | BindingFlags.Static)!)!;
        var patch = harmonyType.GetMethods().Single(m => m.Name == "Patch" && m.GetParameters().Length == 5);
        try
        {
            patch.Invoke(harmony, [typeof(SolidColorMaterials).GetMethod("SimpleSolidColorMaterial", [typeof(UnityEngine.Color), typeof(bool)]), matPrefix, null, null, null]);
            patch.Invoke(harmony, [typeof(ContentFinder<UnityEngine.Texture2D>).GetMethod("Get", [typeof(string), typeof(bool)]), texPrefix, null, null, null]);
            patch.Invoke(harmony, [typeof(CompPowerTrader).GetMethod("UpdateOverlays", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), overlayPrefix, null, null, null]);

            var vatDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            vatDef.defName = "TM_ArcaneGrowthVat";
            vatDef.thingClass = typeof(Building_ArcaneGrowthVat);
            vatDef.comps =
            [
                new CompProperties_MagicyteGrowthPower { transmitsPower = false },
                new CompProperties_Refuelable { fuelCapacity = 60f, fuelConsumptionRate = 4f, consumeFuelOnlyWhenUsed = true },
                new CompProperties_Flickable()
            ];

            var vat = (Building_ArcaneGrowthVat)RuntimeHelpers.GetUninitializedObject(typeof(Building_ArcaneGrowthVat));
            vat.def = vatDef;
            arcaneVatTestTarget = vat;
            var power = new CompMagicyteGrowthPower { parent = vat, props = vatDef.comps[0] };
            var fuel = new CompRefuelable { parent = vat, props = vatDef.comps[1] };
            var flick = new CompFlickable { parent = vat, props = vatDef.comps[2] };
            Set(flick, "switchOnInt", true);
            Set(flick, "wantSwitchOn", true);
            Set(vat, "comps", new List<ThingComp> { power, fuel, flick });

            power.SyncPowerState();
            Check.Equal(false, power.PowerOn, "unfueled arcane growth vat is off");
            Check.Equal(true, power.PowerNet == null, "no power grid required");

            Set(fuel, "fuel", 10f);
            power.SyncPowerState();
            Check.Equal(true, power.PowerOn, "refueled arcane growth vat powers on without electricity");
            Check.Equal(0f, power.PowerOutput, "no electricity drawn or generated");
            Check.Equal(true, power.CompInspectStringExtra() == null, "suppresses vanilla power-not-connected inspect text");
            Check.Equal(0, power.CompGetGizmosExtra().Count(), "suppresses vanilla reconnect power gizmo");

            Set(flick, "switchOnInt", false);
            power.ReceiveCompSignal("FlickedOff");
            Check.Equal(false, power.PowerOn, "flicking off disables power");

            Set(flick, "switchOnInt", true);
            Set(fuel, "fuel", 0f);
            power.ReceiveCompSignal("RanOutOfFuel");
            Check.Equal(false, power.PowerOn, "empty magicyte turns power off");
        }
        finally
        {
            arcaneVatTestTarget = null;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
        }
    }

    private static void RaiderBetaScalingIgnoreCapAndGeneMulticlass(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        var scaleType = typeof(RaiderBetaScaling);
        var effectiveCap = scaleType.GetMethod("EffectiveColonyCap", BindingFlags.Static | BindingFlags.NonPublic)!;
        var rollExtra = scaleType.GetMethod("RollExtraClassCount", BindingFlags.Static | BindingFlags.NonPublic)!;
        var evalGenes = scaleType.GetMethod("EvaluateGeneEligibility", BindingFlags.Static | BindingFlags.NonPublic)!;

        // Ignore colony stage cap toggle
        Check.Equal(InitiationStage.Foundation, (InitiationStage)effectiveCap.Invoke(null, [false, InitiationStage.Foundation])!, "cap respected when ignore=false");
        Check.Equal(InitiationStage.Ascended, (InitiationStage)effectiveCap.Invoke(null, [true, InitiationStage.Foundation])!, "cap raised to Ascended when ignore=true");
        Check.Equal(InitiationStage.Master, (InitiationStage)effectiveCap.Invoke(null, [false, InitiationStage.Master])!, "normal cap preserved");

        // Extra class count roll curve + slot clamping
        Check.Equal(0, (int)rollExtra.Invoke(null, [InitiationStage.Adept, 3, 0.01f, 0.01f])!, "Adept grants no extra multiclass");
        Check.Equal(1, (int)rollExtra.Invoke(null, [InitiationStage.Master, 2, 0.20f, 0.01f])!, "Master low roll grants 1");
        Check.Equal(0, (int)rollExtra.Invoke(null, [InitiationStage.Master, 2, 0.50f, 0.01f])!, "Master high roll grants 0");
        Check.Equal(1, (int)rollExtra.Invoke(null, [InitiationStage.Ascended, 3, 0.40f, 0.50f])!, "Ascended medium second roll grants 1");
        Check.Equal(2, (int)rollExtra.Invoke(null, [InitiationStage.Ascended, 3, 0.40f, 0.10f])!, "Ascended low rolls grant 2");
        Check.Equal(1, (int)rollExtra.Invoke(null, [InitiationStage.Ascended, 1, 0.40f, 0.10f])!, "Ascended clamped to remainingSlots");
        Check.Equal(0, (int)rollExtra.Invoke(null, [InitiationStage.Ascended, 0, 0.01f, 0.01f])!, "no slots left grants 0");

        // Gene-matching eligibility helper
        Pawn MakePawnWithGenes(params (string geneName, TraitDef? forcedTrait)[] geneSpecs)
        {
            var (pawn, _, _) = GrimoireProgressionTests.PawnWithComps(true, true);
            var tracker = (Pawn_GeneTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_GeneTracker));
            var list = new List<Gene>();
            foreach (var (geneName, forcedTrait) in geneSpecs)
            {
                var gd = (GeneDef)RuntimeHelpers.GetUninitializedObject(typeof(GeneDef));
                gd.defName = geneName;
                if (forcedTrait != null)
                {
                    gd.forcedTraits = [new GeneticTraitData { def = forcedTrait, degree = 0 }];
                }
                var g = (Gene)RuntimeHelpers.GetUninitializedObject(typeof(Gene));
                g.def = gd;
                g.pawn = pawn;
                g.overriddenByGene = null;
                list.Add(g);
            }
            Set(tracker, "xenogenes", list);
            Set(tracker, "endogenes", new List<Gene>());
            pawn.genes = tracker;
            return pawn;
        }

        (bool allowMagic, bool allowMight, HashSet<string> pMagic, HashSet<string> pMight, HashSet<string> pCustom) Eval(Pawn p, bool biotech)
        {
            object?[] args = [p, biotech, false, false, null, null, null];
            evalGenes.Invoke(null, args);
            return ((bool)args[2]!, (bool)args[3]!, (HashSet<string>)args[4]!, (HashSet<string>)args[5]!, (HashSet<string>)args[6]!);
        }

        var manaOnly = MakePawnWithGenes(("TM_ManaGene", null));
        var r1 = Eval(manaOnly, true);
        Check.Equal(true, r1.allowMagic, "TM_ManaGene unlocks magic");
        Check.Equal(false, r1.allowMight, "TM_ManaGene does not unlock might");

        var staminaOnly = MakePawnWithGenes(("TM_StaminaGene", null));
        var r2 = Eval(staminaOnly, true);
        Check.Equal(false, r2.allowMagic, "TM_StaminaGene does not unlock magic");
        Check.Equal(true, r2.allowMight, "TM_StaminaGene unlocks might");

        var noGenes = MakePawnWithGenes();
        var r3 = Eval(noGenes, true);
        Check.Equal(false, r3.allowMagic, "no genes + Biotech -> no magic");
        Check.Equal(false, r3.allowMight, "no genes + Biotech -> no might");

        var latentBoth = MakePawnWithGenes(("TM_HiddenMageGene", null), ("TM_SleepingWarriorGene", null));
        var r4 = Eval(latentBoth, true);
        Check.Equal(true, r4.allowMagic, "TM_HiddenMageGene unlocks magic");
        Check.Equal(true, r4.allowMight, "TM_SleepingWarriorGene unlocks might");

        var fireTrait = DefDatabase<TraitDef>.GetNamedSilentFail("InnerFire");
        if (fireTrait != null)
        {
            var prevDefs = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
            try
            {
                var fireBook = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                fireBook.defName = "Test_RaiderFireBook";
                DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                {
                    defName = "Test_RaiderFire",
                    profileId = "rwom.fire",
                    domain = DisciplineDomain.Magic,
                    legacyTrait = fireTrait,
                    foundationBook = fireBook
                });
                var geneBound = MakePawnWithGenes(("Test_PyroGene", fireTrait));
                var r5 = Eval(geneBound, true);
                Check.Equal(true, r5.allowMagic, "gene forcedTrait InnerFire unlocks magic");
                Check.Equal(true, r5.pMagic.Contains("rwom.fire"), "gene forcedTrait InnerFire prioritizes rwom.fire");
            }
            finally
            {
                DefDatabase<ClassDisciplineDef>.Clear();
                foreach (var d in prevDefs) DefDatabase<ClassDisciplineDef>.Add(d);
            }
        }

        var gladiatorTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Gladiator");
        if (gladiatorTrait != null)
        {
            var gladGene = MakePawnWithGenes(("Test_GladGene", gladiatorTrait));
            var r6 = Eval(gladGene, true);
            Check.Equal(false, r6.allowMagic, "gene forcedTrait Gladiator does not unlock magic");
            Check.Equal(true, r6.allowMight, "gene forcedTrait Gladiator unlocks might");
            Check.Equal(true, r6.pMight.Contains("rwom.gladiator"), "gene forcedTrait Gladiator prioritizes rwom.gladiator");
        }

        // Settings defaults + Scribe roundtrip
        var settings = new Settings();
        Check.Equal(false, settings.ignoreColonyStageCapForEnemies, "ignoreColonyStageCapForEnemies defaults false");
        Check.Equal(false, settings.enemyRaidMulticlass, "enemyRaidMulticlass defaults false");
        settings.ignoreColonyStageCapForEnemies = true;
        settings.enemyRaidMulticlass = true;

        string savePath = Path.Combine(f.WorkingDirectory, "enemy-multiclass-settings.xml");
        try
        {
            Scribe.saver.InitSaving(savePath, "Settings");
            settings.ExposeData();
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

        Check.Equal(true, loaded.ignoreColonyStageCapForEnemies, "ignoreColonyStageCapForEnemies persists");
        Check.Equal(true, loaded.enemyRaidMulticlass, "enemyRaidMulticlass persists");
    }

    private static void ChainLightningDrawStrikesHandlesSkippedSlots(RuntimeFixture f)
    {
        var prevGame = Current.Game;
        var prevTickMgr = prevGame?.tickManager;
        if (prevGame == null)
        {
            var stubGame = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            stubGame.tickManager = new TickManager();
            Current.Game = stubGame;
        }
        else if (prevTickMgr == null)
        {
            prevGame.tickManager = new TickManager();
        }

        try
        {
            var proj = (Projectile_ChainLightning)RuntimeHelpers.GetUninitializedObject(typeof(Projectile_ChainLightning));
            var t = typeof(Projectile_ChainLightning);
            var strikeLocs = new List<IntVec3> { new(10, 0, 10), new(10, 0, 10) };
            var newStrikeLocs = new List<IntVec3> { new(10, 0, 10), new(14, 0, 10) };
            var strikeMeshes = new List<UnityEngine.Mesh>();

            t.GetField("strikeLocs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(proj, strikeLocs);
            t.GetField("newStrikeLocs", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(proj, newStrikeLocs);
            t.GetField("strikeMeshes", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(proj, strikeMeshes);

            var draw = t.GetMethod("DrawStrikes", BindingFlags.Instance | BindingFlags.NonPublic)!;
            try
            {
                draw.Invoke(proj, null);
            }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException is ArgumentOutOfRangeException)
                    throw new InvalidOperationException("DrawStrikes threw ArgumentOutOfRangeException on skipped slot: " + ex.InnerException.Message, ex.InnerException);
                if (strikeMeshes.Count != 2)
                    throw new InvalidOperationException($"DrawStrikes failed before padding strikeMeshes (count={strikeMeshes.Count}): {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}", ex.InnerException);
                // Headless Unity lacks graphics/shaders when building the fallback mesh at index 1.
            }
            Check.Equal(2, strikeMeshes.Count, "strikeMeshes padded to cover index 1 after skipped index 0");
            Check.Equal(true, strikeMeshes[0] == null, "skipped slot 0 stays null");
            // TM_MatPool..cctor attempts Unity material/texture lookups off-main-thread in headless mode.
            RuntimeLog.AcceptHeadlessResourceLoadWarnings();
        }
        finally
        {
            if (prevGame == null) Current.Game = null;
            else prevGame.tickManager = prevTickMgr;
        }
    }
}
