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
using TorannMagic.Hud;
using Verse;

namespace RWoM.RegressionTests;

internal static class MultiBugBatchTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MultiBugBatch.SpellPreviewModesClassifyNonTargetedProperly", SpellPreviewModes);
        yield return new("MultiBugBatch.HeaterUpkeepUsesEfficiencySkill", HeaterEfficiency);
        yield return new("MultiBugBatch.InnerFireRayOfHopeLabelsMatchAllLanguages", InnerFireLabels);
        yield return new("MultiBugBatch.TransferManaLaunchPatchRunsInClassicMode", TransferManaClassicPatch);
        yield return new("MultiBugBatch.OrbOfSoulsUsesTraitSetRemovalAndRefreshesClassState", OrbOfSoulsRefresh);
        yield return new("MultiBugBatch.DailyManaTooltipLinesSharedAcrossUI", DailyManaTooltipLines);
        yield return new("MultiBugBatch.UndeadAetherOptionABalanceAndSettings", UndeadAetherOptionABalance);
        yield return new("MultiBugBatch.AtlasQuestRewardsHookRimWorld17AndInjectWithoutItemReward", AtlasQuestRewardsFix);
        yield return new("MultiBugBatch.AetherConduitRendersUnderFloors", AetherConduitUnderFloors);
        yield return new("MultiBugBatch.AlphaBooksRuinedLibraryPoolAndChances", AlphaBooksRuinedLibraryIntegration);
        yield return new("MultiBugBatch.FR1NeolithicAndMedievalAetherBuildingsAndParity", FR1TierBuildingsAndParity);
        yield return new("MultiBugBatch.StaminaRegenMultiplierArrowAndClamp", StaminaRegenMultiplierArrowAndClamp);
        yield return new("MultiBugBatch.MightPostExposeDataRespectsLearnedAndBetaState", MightPostExposeDataRespectsLearnedAndBetaState);
    }

    private static TMAbilityDef MakeAbility(string defName, float upkeepEnergyCost, VerbProperties_Ability mainVerb)
    {
        var def = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
        def.defName = defName;
        def.upkeepEnergyCost = upkeepEnergyCost;
        def.MainVerb = mainVerb;
        return def;
    }

    private static ThingDef MakeProj(string defName)
    {
        var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        td.defName = defName;
        return td;
    }

    private static void SpellPreviewModes(RuntimeFixture f)
    {
        var selfAura = MakeAbility("TM_RayofHope", 0.4f, new VerbProperties_Ability { range = 0f });
        Check.Equal(TM_SpellRehearsalState.PreviewMode.SelfAura, TM_SpellRehearsalState.ResolvePreviewMode(selfAura), "Aura spell previews on caster");

        var heal = MakeAbility("TM_Heal", 0f, new VerbProperties_Ability
        {
            range = 12f,
            isViolent = false,
            defaultProjectile = MakeProj("TM_Paladin_Heal"),
            targetParams = new TargetingParameters { canTargetPawns = true, canTargetSelf = true, canTargetLocations = false }
        });
        Check.Equal(TM_SpellRehearsalState.PreviewMode.SupportAlly, TM_SpellRehearsalState.ResolvePreviewMode(heal), "Heal spell previews as support ally beam");

        var storm = MakeAbility("TM_Heater", 0f, new VerbProperties_Ability
        {
            range = 20f,
            isViolent = false,
            defaultProjectile = MakeProj("Projectile_Heater"),
            targetParams = new TargetingParameters { canTargetPawns = false, canTargetSelf = false, canTargetLocations = true }
        });
        Check.Equal(TM_SpellRehearsalState.PreviewMode.GroundAoE, TM_SpellRehearsalState.ResolvePreviewMode(storm), "Ground-targeted spell previews as ground AoE sigil");

        var bolt = MakeAbility("TM_Firebolt", 0f, new VerbProperties_Ability
        {
            range = 30f,
            isViolent = true,
            defaultProjectile = MakeProj("Projectile_Firebolt"),
            targetParams = new TargetingParameters { canTargetPawns = true, canTargetLocations = true }
        });
        Check.Equal(TM_SpellRehearsalState.PreviewMode.Projectile, TM_SpellRehearsalState.ResolvePreviewMode(bolt), "Offensive projectile previews as projectile");
    }

    private static void HeaterEfficiency(RuntimeFixture f)
    {
        var doc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AbilityDefs/Abilities_TMagic_Standalone.xml"));
        var heater = doc.Root!.Elements("TorannMagic.TMAbilityDef").First(e => e.Element("defName")?.Value == "TM_Heater");
        Check.Equal(".10", heater.Element("upkeepEfficiencyPercent")?.Value, "TM_Heater defines 10% upkeep efficiency per level");

        var cooler = doc.Root!.Elements("TorannMagic.TMAbilityDef").First(e => e.Element("defName")?.Value == "TM_Cooler");
        Check.Equal(1, cooler.Elements("upkeepEfficiencyPercent").Count(), "TM_Cooler has exactly one upkeepEfficiencyPercent");

        var powerNode = doc.Root!.Elements("TorannMagic.TMAbilityDef").First(e => e.Element("defName")?.Value == "TM_PowerNode");
        Check.Equal(null, powerNode.Element("upkeepEfficiencyPercent"), "TM_PowerNode unchanged");

        string magicSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/CompAbilityUserMagic.cs"));
        Check.Equal(true, magicSrc.Contains("SustainedUpkeep(TorannMagicDefOf.TM_Heater, applyOriginalBody)"), "Heater upkeep uses SustainedUpkeep");
        string tipSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/UI/TMUpkeepBreakdown.cs"));
        Check.Equal(true, tipSrc.Contains("TorannMagicDefOf.TM_Heater.upkeepEfficiencyPercent"), "Heater tooltip applies upkeep efficiency");
    }

    private static void InnerFireLabels(RuntimeFixture f)
    {
        string langRoot = Path.Combine(f.Repository, "Languages");
        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "Portuguese", "PortugueseBrazilian", "ChineseSimplified", "Spanish", "Japanese" })
        {
            var entries = Directory.GetFiles(Path.Combine(langRoot, lang, "Keyed"), "*.xml")
                .SelectMany(p => XDocument.Load(p).Root!.Elements())
                .Where(e => e.Name.LocalName == "TM_RayofHope_eff_desc")
                .ToList();
            Check.Equal(1, entries.Count, $"{lang} has unique TM_RayofHope_eff_desc");
            Check.Equal(true, entries[0].Value.Contains("10%"), $"{lang} TM_RayofHope_eff_desc states 10% (got: {entries[0].Value})");
        }
    }

    private static void TransferManaClassicPatch(RuntimeFixture f)
    {
        Type? patchType = typeof(Projectile_TransferMana).Assembly.GetType("TorannMagic.TransferManaLaunchPatch");
        Check.NotNull(patchType, "TransferManaLaunchPatch exists outside ClassProgression so Classic mode runs it");
        Check.Equal("TorannMagic", patchType!.Namespace, "TransferManaLaunchPatch is in TorannMagic namespace");
        var attr = patchType.GetCustomAttributesData().FirstOrDefault(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch");
        Check.NotNull(attr, "TransferManaLaunchPatch carries HarmonyPatch attribute");
    }

    private static void OrbOfSoulsRefresh(RuntimeFixture f)
    {
        string src = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Enchantment/Verb_OrbTraitThief.cs"));
        Check.Equal(true, src.Contains("pawn.story.traits.RemoveTrait(trait)"), "Orb of Souls removes traits via TraitSet.RemoveTrait");
        Check.Equal(true, src.Contains("SetIsMagicUser()"), "Orb of Souls refreshes cached IsMagicUser after trait removal");
        Check.Equal(true, src.Contains("SetIsMightUser()"), "Orb of Souls refreshes cached IsMightUser after trait removal");
    }

    private static void DailyManaTooltipLines(RuntimeFixture f)
    {
        string gizmoSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Gizmo_EnergyStatus.cs"));
        string grimoireSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Window_TMGrimoire.cs"));
        string magicSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/CompAbilityUserMagic.cs"));
        Check.Equal(true, gizmoSrc.Contains("Need_Mana.FormatDailyManaTooltipLines"), "Mana gizmo shows daily mana limit & autocast cap");
        Check.Equal(true, grimoireSrc.Contains("Need_Mana.FormatDailyManaTooltipLines"), "Grimoire mana bar shows daily mana limit & autocast cap");
        Check.Equal(true, !magicSrc.Contains("if (magicPower.autocast)"), "Drafted spell_Heal guards against null magicPower");
    }

    private static void UndeadAetherOptionABalance(RuntimeFixture f)
    {
        // Normal Aether (100%, no impurities) at default 50% share
        TorannMagic.AetherFlow.MapComponent_AetherFlow.EvaluateUndeadAetherModifiers(
            1.0f, 0f, 0f, 0f, 0.50f, out float shareNormal, out float multNormal);
        Check.Equal(0.50f, shareNormal, "Normal Aether covers default 50%");
        Check.Equal(1.00f, multNormal, "Normal Aether has 1.0x cost");

        // Full Necrotic Miasma boosts coverage to 80%
        TorannMagic.AetherFlow.MapComponent_AetherFlow.EvaluateUndeadAetherModifiers(
            1.0f, 1.0f, 0f, 0f, 0.50f, out float shareMiasma, out float multMiasma);
        Check.Equal(true, System.Math.Abs(shareMiasma - 0.80f) < 0.001f, $"Full necrotic miasma boosts coverage to 80% (got {shareMiasma})");
        Check.Equal(1.00f, multMiasma, "Necrotic miasma does not penalize cost");

        // High Aether (250%) + Wild (1.0) + Anima (1.0) penalizes cost to 2.25x
        TorannMagic.AetherFlow.MapComponent_AetherFlow.EvaluateUndeadAetherModifiers(
            2.5f, 0f, 1.0f, 1.0f, 0.50f, out _, out float multHostile);
        Check.Equal(true, System.Math.Abs(multHostile - 2.25f) < 0.001f, $"High/Wild/Anima raises cost to 2.25x (got {multHostile})");

        // Low Aether (0%) raises cost to 1.25x
        TorannMagic.AetherFlow.MapComponent_AetherFlow.EvaluateUndeadAetherModifiers(
            0.0f, 0f, 0f, 0f, 0.50f, out _, out float multLow);
        Check.Equal(true, System.Math.Abs(multLow - 1.25f) < 0.001f, $"Low Aether raises cost to 1.25x (got {multLow})");

        // Clamping checks for the 3 new settings
        Check.Equal(0.50f, TorannMagic.ModOptions.Settings.ClampUndeadAetherCoverageShare(float.NaN), "NaN coverage share falls back to 50%");
        Check.Equal(1.00f, TorannMagic.ModOptions.Settings.ClampUndeadAetherCoverageShare(2f), "Coverage share clamped to 100%");
        Check.Equal(0.10f, TorannMagic.ModOptions.Settings.ClampUndeadAetherDrainMultiplier(0.01f), "Undead drain min clamped to 10%");
        Check.Equal(5.00f, TorannMagic.ModOptions.Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(99f), "Tree drain max clamped to 500%");

        // 8-language parity for the 3 new settings
        string[] keys = {
            "TM_UndeadAetherCoverageShare", "TM_UndeadAetherCoverageShareDesc",
            "TM_UndeadAetherDrainMultiplier", "TM_UndeadAetherDrainMultiplierDesc",
            "TM_TreeOfKnowledgeAetherDrainMultiplier", "TM_TreeOfKnowledgeAetherDrainMultiplierDesc"
        };
        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian" })
        {
            string xmlPath = Path.Combine(f.Repository, "Languages", lang, "Keyed", "TM_AetherBalanceSettings.xml");
            Check.Equal(true, File.Exists(xmlPath), $"{lang} has TM_AetherBalanceSettings.xml");
            var doc = XDocument.Load(xmlPath);
            foreach (string k in keys)
                Check.Equal(true, !string.IsNullOrWhiteSpace(doc.Root!.Element(k)?.Value), $"{lang} defines {k}");
        }

        // Verify StepUpkeep always charges Necromancer (1 - maxAetherShare) even with full internal buffer
        var undead = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        UndeadInternalManaBuffer.SetFullState(undead, 1.0f, false, false);
        UndeadInternalManaBuffer.StepUpkeep(undead, 1.0f, 0.001f, true, out float aetherPaid, out float necroPaid, out _, 0.50f);
        Check.Equal(true, System.Math.Abs(aetherPaid - 0.0005f) < 1e-6f, $"Buffer covers 50% share (got {aetherPaid})");
        Check.Equal(true, System.Math.Abs(necroPaid - 0.0005f) < 1e-6f, $"Necromancer pays mandatory 50% share (got {necroPaid})");

        // Verify Tree of Knowledge applies the drain multiplier setting
        string tokSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ColonyAtlas/Plant_TreeOfKnowledge.cs"));
        Check.Equal(true, tokSrc.Contains("treeOfKnowledgeAetherDrainMultiplier"), "Tree of Knowledge applies drain multiplier setting");
    }

    private static void AtlasQuestRewardsFix(RuntimeFixture f)
    {
        // Confirm the RimWorld 1.7 2-arg DoGenerate(RewardsGeneratorParams, out float) exists and matches our patch lookup
        var doGen17 = typeof(RewardsGenerator).GetMethod("DoGenerate", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(RewardsGeneratorParams), typeof(float).MakeByRefType() }, null);
        Check.NotNull(doGen17, "RimWorld 1.7 RewardsGenerator.DoGenerate(RewardsGeneratorParams, out float) exists");

        string atlasSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/ColonyAtlas/ColonyAtlasHeartSystem.cs"));
        Check.Equal(true, atlasSrc.Contains("typeof(float).MakeByRefType()"), "ColonyAtlasEconomyPatches hooks 1.7 DoGenerate signature");
        Check.Equal(true, atlasSrc.Contains("var extraReward = new Reward_Items()"), "Vanilla quests without Reward_Items receive Axiom Fragments");
    }

    private static void AetherConduitUnderFloors(RuntimeFixture f)
    {
        string xmlPath = Path.Combine(f.Repository, "v1.7/Defs/AetherFlow/TM_AetherFlow_Defs.xml");
        var doc = XDocument.Load(xmlPath);
        XElement? conduitDef = doc.Descendants("ThingDef")
            .FirstOrDefault(e => string.Equals(e.Element("defName")?.Value, "TM_AetherConduit", StringComparison.Ordinal));
        Check.NotNull(conduitDef, "TM_AetherConduit ThingDef exists");
        string? altLayer = conduitDef!.Element("altitudeLayer")?.Value;
        Check.Equal("BelowTerrain", altLayer, "TM_AetherConduit uses BelowTerrain so it renders underneath built floor plates");
        Check.Equal(true, (int)AltitudeLayer.BelowTerrain < (int)AltitudeLayer.Terrain, "BelowTerrain is strictly below Terrain (built floor plates)");
    }

    private static ThingDef MakeBookTestDef(string defName, Type thingClass, string? categoryDefName = null, string? tradeTag = null, Tradeability tradeability = Tradeability.All)
    {
        var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = defName;
        def.category = ThingCategory.Item;
        def.thingClass = thingClass;
        def.tradeability = tradeability;
        if (categoryDefName != null)
        {
            var cat = (ThingCategoryDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingCategoryDef));
            cat.defName = categoryDefName;
            def.thingCategories = new List<ThingCategoryDef> { cat };
        }
        if (tradeTag != null)
            def.tradeTags = new List<string> { tradeTag };
        return def;
    }

    private static void AlphaBooksRuinedLibraryIntegration(RuntimeFixture f)
    {
        var adapterAsm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
        Type adapter = Check.NotNull(adapterAsm.GetType("TorannMagic.Integrations.AlphaBooksAdapter"), "AlphaBooksAdapter type exists");
        MethodInfo isEligibleBook = Check.NotNull(adapter.GetMethod("IsEligibleClassOrSkillBook", BindingFlags.Public | BindingFlags.Static), "IsEligibleClassOrSkillBook");
        MethodInfo isEligibleScroll = Check.NotNull(adapter.GetMethod("IsEligibleSpellOrSkillScroll", BindingFlags.Public | BindingFlags.Static), "IsEligibleSpellOrSkillScroll");
        MethodInfo computeChance = Check.NotNull(adapter.GetMethod("ComputeSpawnChance", BindingFlags.Public | BindingFlags.Static), "ComputeSpawnChance");
        MethodInfo selectRandom = Check.NotNull(adapter.GetMethod("SelectRandomRWoMBook", BindingFlags.Public | BindingFlags.Static), "SelectRandomRWoMBook");

        // Pool eligibility checks via TorannMagic.Integrations.AlphaBooksAdapter
        var classBook = MakeBookTestDef("BookOfInnerFire", typeof(ThingWithComps), "TM_SkillBooks", "ArcaneSkillBooks");
        var tornBook = MakeBookTestDef("Torn_BookOfArcanist", typeof(ThingWithComps), "TM_SkillBooks", "ArcaneSkillBooks");
        var scroll = MakeBookTestDef("SpellOf_Blink", typeof(ThingWithComps), "TM_Scrolls", "ArcaneSrolls");
        var vanillaBook = MakeBookTestDef("TM_Grimoire", typeof(Book), "Books");
        var masterTome = MakeBookTestDef("TM_MasterTomeFire", typeof(ThingWithComps), "TM_SkillBooks", "ArcaneSkillBooks");
        var blankScript = MakeBookTestDef("UnfinishedArcane", typeof(ThingWithComps), "TM_SkillBooks");
        var serum = MakeBookTestDef("BookOfSuperSoldier", typeof(ThingWithComps), "TM_SkillBooks");
        var selfWriting = MakeBookTestDef("TM_SelfWritingTome", typeof(ThingWithComps), "TM_SkillBooks");

        Check.Equal(true, (bool)isEligibleBook.Invoke(null, new object[] { classBook })!, "Class book is eligible");
        Check.Equal(true, (bool)isEligibleBook.Invoke(null, new object[] { tornBook })!, "Torn script is eligible");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { scroll })!, "Scroll is not classified as class book");
        Check.Equal(true, (bool)isEligibleScroll.Invoke(null, new object[] { scroll })!, "Spell scroll is eligible");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { vanillaBook })!, "Verse.Book is excluded to avoid duplication");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { masterTome })!, "Master tome is excluded");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { blankScript })!, "Unfinished blank script is excluded");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { serum })!, "Super Soldier serum is excluded");
        Check.Equal(false, (bool)isEligibleBook.Invoke(null, new object[] { selfWriting })!, "Self-writing tome is excluded");

        // Chance scaling checks
        Check.Equal(true, System.Math.Abs((float)computeChance.Invoke(null, new object[] { false, 1f })! - 0.08f) < 1e-6f, "Bookcase base chance 8%");
        Check.Equal(true, System.Math.Abs((float)computeChance.Invoke(null, new object[] { true, 1f })! - 0.18f) < 1e-6f, "Plinth base chance 18%");
        Check.Equal(0f, (float)computeChance.Invoke(null, new object[] { true, 0f })!, "0x multiplier disables spawns");
        Check.Equal(1f, (float)computeChance.Invoke(null, new object[] { true, 100f })!, "High multiplier clamps to 100%");

        // Selection split checks
        var bookPool = new List<ThingDef> { classBook };
        var scrollPool = new List<ThingDef> { scroll };
        Check.Equal("BookOfInnerFire", ((ThingDef?)selectRandom.Invoke(null, new object[] { bookPool, scrollPool, 0.2f }))?.defName, "Roll < 0.6 selects class book");
        Check.Equal("SpellOf_Blink", ((ThingDef?)selectRandom.Invoke(null, new object[] { bookPool, scrollPool, 0.8f }))?.defName, "Roll >= 0.6 selects scroll");

        // Startup registration check
        string startupSrc = File.ReadAllText(Path.Combine(f.Repository, "TorannMagic.Integrations/Source/TorannMagic.Integrations/IntegrationStartup.cs"));
        Check.Equal(true, startupSrc.Contains("AlphaBooksAdapter.Install"), "IntegrationStartup registers AlphaBooksAdapter");
    }

    private static void FR1TierBuildingsAndParity(RuntimeFixture f)
    {
        string xmlPath = Path.Combine(f.Repository, "v1.7/Defs/AetherFlow/TM_AetherFlow_Defs.xml");
        var doc = XDocument.Load(xmlPath);
        var defsByName = doc.Descendants("ThingDef")
            .Where(e => e.Element("defName") != null)
            .ToDictionary(e => e.Element("defName")!.Value, e => e, StringComparer.Ordinal);

        string[] expected = {
            "TM_AetherPump_Medieval", "TM_AetherPump_Neolithic",
            "TM_AetherConduit_Medieval", "TM_AetherConduit_Neolithic",
            "TM_AetherOutlet_Medieval", "TM_AetherOutlet_Neolithic",
            "TM_AetherAstrolabe_Medieval", "TM_AetherAstrolabe_Neolithic",
            "TM_AetherCrystallizer_Medieval", "TM_AetherCrystallizer_Neolithic",
            "TM_ManaCrucible_Medieval", "TM_ManaCrucible_Neolithic",
            "TM_AetherFieldSuppressor_Medieval", "TM_AetherFieldSuppressor_Neolithic",
        };
        foreach (string dn in expected)
        {
            Check.Equal(true, defsByName.ContainsKey(dn), $"Missing FR1 def {dn}");
            var def = defsByName[dn];
            string expectedResearch = dn.EndsWith("_Medieval", StringComparison.Ordinal) ? "TM_ManaStorage" : "TM_ArcaneConstruction";
            var reqs = def.Element("researchPrerequisites")?.Elements("li").Select(x => x.Value).ToList() ?? new List<string>();
            Check.Equal(true, reqs.Contains(expectedResearch), $"{dn} requires {expectedResearch}");
            bool hasPower = def.Element("comps")?.Elements("li")
                .Any(li => li.Attribute("Class")?.Value == "CompProperties_Power") ?? false;
            Check.Equal(false, hasPower, $"{dn} must not require electricity");
            string tex = def.Element("graphicData")?.Element("texPath")?.Value ?? "";
            Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7/Textures", tex + ".png")), $"{dn} texture exists ({tex}.png)");
            if (dn.StartsWith("TM_AetherConduit_", StringComparison.Ordinal))
                Check.Equal("BelowTerrain", def.Element("altitudeLayer")?.Value, $"{dn} renders under built floor plates");
        }

        // Verify lower efficiency than industrial equivalents
        float GetFloat(string dn, string compClass, string field) =>
            float.Parse(defsByName[dn].Element("comps")!.Elements("li")
                .First(li => li.Attribute("Class")?.Value == compClass).Element(field)!.Value,
                System.Globalization.CultureInfo.InvariantCulture);

        Check.Equal(true, GetFloat("TM_AetherPump_Neolithic", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep")
            < GetFloat("TM_AetherPump_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep"), "Neolithic pump < Medieval pump");
        Check.Equal(true, GetFloat("TM_AetherPump_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep")
            < GetFloat("TM_AetherPump", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep"), "Medieval pump < Industrial pump");
        Check.Equal(true, GetFloat("TM_ManaCrucible_Neolithic", "TorannMagic.AetherFlow.CompProperties_ManaCrucible", "pureSpeedOffset")
            < GetFloat("TM_ManaCrucible_Medieval", "TorannMagic.AetherFlow.CompProperties_ManaCrucible", "pureSpeedOffset"), "Neolithic crucible < Medieval crucible");
        Check.Equal(true, GetFloat("TM_ManaCrucible_Medieval", "TorannMagic.AetherFlow.CompProperties_ManaCrucible", "pureSpeedOffset")
            < GetFloat("TM_ManaCrucible", "TorannMagic.AetherFlow.CompProperties_ManaCrucible", "pureSpeedOffset"), "Medieval crucible < Industrial crucible");
        Check.Equal(true, GetFloat("TM_AetherCrystallizer_Neolithic", "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer", "maxAcceptPerStep")
            < GetFloat("TM_AetherCrystallizer_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer", "maxAcceptPerStep"), "Neolithic crystallizer < Medieval");
        Check.Equal(true, GetFloat("TM_AetherCrystallizer_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer", "maxAcceptPerStep")
            < GetFloat("TM_AetherCrystallizer", "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer", "maxAcceptPerStep"), "Medieval crystallizer < Industrial");
        Check.Equal(true, GetFloat("TM_AetherFieldSuppressor_Neolithic", "TorannMagic.AetherFlow.CompProperties_AetherFieldSuppressor", "suppressRadius")
            < GetFloat("TM_AetherFieldSuppressor_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherFieldSuppressor", "suppressRadius"), "Neolithic suppressor < Medieval");
        Check.Equal(true, GetFloat("TM_AetherFieldSuppressor_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherFieldSuppressor", "suppressRadius")
            < GetFloat("TM_AetherFieldSuppressor", "TorannMagic.AetherFlow.CompProperties_AetherFieldSuppressor", "suppressRadius"), "Medieval suppressor < Industrial");

        // 8 non-English languages have TM_AetherFlow_TierVariants.xml with all 28 entries
        foreach (string lang in new[] { "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Turkish" })
        {
            string lpath = Path.Combine(f.Repository, "v1.7/Languages", lang, "DefInjected/ThingDef/TM_AetherFlow_TierVariants.xml");
            Check.Equal(true, File.Exists(lpath), $"{lang} has TM_AetherFlow_TierVariants.xml");
            var ldoc = XDocument.Load(lpath);
            foreach (string dn in expected)
            {
                Check.Equal(true, !string.IsNullOrWhiteSpace(ldoc.Root!.Element(dn + ".label")?.Value), $"{lang} defines {dn}.label");
                Check.Equal(true, !string.IsNullOrWhiteSpace(ldoc.Root!.Element(dn + ".description")?.Value), $"{lang} defines {dn}.description");
            }
        }
    }

    private static void StaminaRegenMultiplierArrowAndClamp(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var (_, _, might) = GrimoireProgressionTests.PawnWithComps(false, true);
        Pawn pawn = might.Pawn;
        pawn.kindDef = new PawnKindDef { defName = "Colonist" };
        var staminaDef = TorannMagicDefOf.TM_Stamina ?? new NeedDef { defName = "TM_Stamina", needClass = typeof(Need_Stamina) };
        var stamina = new Need_Stamina(pawn) { def = staminaDef };
        pawn.needs.AllNeeds.Add(stamina);
        var settings = TorannMagic.ModOptions.Settings.Instance ?? new TorannMagic.ModOptions.Settings();
        TorannMagic.ModOptions.Settings.Instance = settings;
        float prevMult = settings.needMultiplier;
        var prevGame = Current.Game;
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var tm = (TickManager)RuntimeHelpers.GetUninitializedObject(typeof(TickManager));
        game.tickManager = tm;
        Current.Game = game;
        var ticksField = typeof(TickManager).GetField("ticksGameInt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ticksField.SetValue(tm, 1000);

        try
        {
            // 1. needMultiplier actually scales real stamina gain (previously display-only)
            settings.needMultiplier = 2.0f;
            might.maxSP = 1f;
            might.spRegenRate = 1.0f;
            stamina.CurLevel = 0.50f;
            ticksField.SetValue(tm, 1000);
            stamina.GainNeed(1f);
            Check.Equal(true, Math.Abs(stamina.baseStaminaGain - 0.03f) < 0.0001f, "baseStaminaGain applies 2.0x needMultiplier");
            Check.Equal(true, Math.Abs(stamina.lastGainPct - 0.03f) < 0.0001f, "lastGainPct reflects 2.0x needMultiplier");
            Check.Equal(true, Math.Abs(stamina.CurLevel - 0.56f) < 0.0001f, "CurLevel gains real 2 * 0.03 = +0.06 SP");
            Check.Equal(1, stamina.GUIChangeArrow, "GUIChangeArrow shows UP immediately after regen tick");

            // 2. GUIChangeArrow stays UP 140 ticks after NeedInterval (not just 10 ticks)
            ticksField.SetValue(tm, 1140);
            Check.Equal(1, stamina.GUIChangeArrow, "GUIChangeArrow stays UP at +140 ticks when regenerating");

            // 3. Full bar shows real regen rate in lastGainPct while arrow is neutral (0)
            stamina.CurLevel = 1.0f;
            stamina.GainNeed(1f);
            Check.Equal(true, Math.Abs(stamina.lastGainPct - 0.03f) < 0.0001f, "Full stamina bar still reports real regen rate in lastGainPct");
            Check.Equal(1.0f, stamina.CurLevel, "Full stamina bar does not overflow MaxLevel");
            Check.Equal(0, stamina.GUIChangeArrow, "Full stamina bar shows neutral arrow (0)");

            // 4. Negative spRegenRate (e.g. stacked Giant's Blood + upkeep) clamps positive GainNeed to 0 (no backward drain)
            might.spRegenRate = -0.25f;
            stamina.CurLevel = 0.50f;
            stamina.GainNeed(1f);
            Check.Equal(true, Math.Abs(stamina.CurLevel - 0.50f) < 0.0001f, "Negative spRegenRate cannot drain stamina during GainNeed(1f)");
            Check.Equal(0f, stamina.lastGainPct, "Clamped zero regen reports 0f lastGainPct");
            Check.Equal(0, stamina.GUIChangeArrow, "Zero regen shows neutral arrow (0)");

            // 5. CompAbilityUserMight clamps spRegenRate >= 0 in source
            string mightSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/CompAbilityUserMight.cs"));
            Check.Equal(true,
                mightSrc.Contains("this.spRegenRate = Mathf.Max(0f, 1f + _spRegenRate);")
                || mightSrc.Contains("float computedBaseSpRegen = Mathf.Max(0f, 1f + _spRegenRate);"),
                "CompAbilityUserMight clamps spRegenRate to >= 0");

            // 6. Orphaned cachedStaminaNeed is invalidated even when AllNeeds.Count stays equal
            Check.Same(stamina, might.Stamina, "Comp.Stamina caches active Need_Stamina");
            var replacement = new Need_Stamina(pawn) { def = staminaDef };
            pawn.needs.AllNeeds[0] = replacement; // same Count, original stamina orphaned!
            Check.Same(replacement, might.Stamina, "Comp.Stamina switches off orphaned Need_Stamina when replaced at same AllNeeds.Count");
            var nonStaminaNeed = (Need)RuntimeHelpers.GetUninitializedObject(typeof(Need_Rest));
            nonStaminaNeed.def = new NeedDef { defName = "OtherNeed" };
            pawn.needs.AllNeeds[0] = nonStaminaNeed; // same Count, no Need_Stamina left!
            Check.Equal<Need_Stamina?>(null, might.Stamina, "Comp.Stamina drops orphaned Need_Stamina to null even when AllNeeds.Count is unchanged");
        }
        finally
        {
            settings.needMultiplier = prevMult;
            Current.Game = prevGame;
        }
    }

    private static void MightPostExposeDataRespectsLearnedAndBetaState(RuntimeFixture f)
    {
        // 1. Source invariant across all 10 built-in stamina classes in CompAbilityUserMight.PostExposeData
        string mightSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/CompAbilityUserMight.cs"));
        int guardIdx = mightSrc.IndexOf("else if (abilityUser.GetComp<ClassProgression.CompClassProgression>()?.State == null)", StringComparison.Ordinal);
        Check.Equal(true, guardIdx >= 0, "PostExposeData guards all built-in stamina class blocks on Beta State == null");
        string block = mightSrc.Substring(guardIdx, mightSrc.IndexOf("ClassProgression.SuperSoldierWeaponReload.Rebuild", guardIdx, StringComparison.Ordinal) - guardIdx);
        Check.Equal(true, block.Contains("RestoreIfLearned"), "PostExposeData uses RestoreIfLearned helper");
        Check.Equal(true, block.Contains("chiPower.learned && TorannMagicDefOf.TM_ChiBurst != null"), "Monk TM_ChiBurst gated on TM_Chi learned");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_WaveOfFear)"), "DeathKnight WaveOfFear is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_Whirlwind)"), "Gladiator Whirlwind is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_FirstAid)"), "SuperSoldier FirstAid is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_Possess)"), "Faceless Possess is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_PsionicStorm)"), "Psionic Storm is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_CommanderAura)"), "Commander Aura is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_TigerStrike)"), "Monk TigerStrike is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_PoisonTrap)"), "Ranger PoisonTrap is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_SeismicSlash)"), "Bladedancer SeismicSlash is not unconditionally granted");
        Check.Equal(false, block.Contains("this.AddPawnAbility(TorannMagicDefOf.TM_Headshot)"), "Sniper Headshot is not unconditionally granted");

        // 2. TM_ClassState.Grant skips TM_ChiBurst child for Beta Monk
        string stateSrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Compatibility/TM_ClassState.cs"));
        Check.Equal(true, stateSrc.Contains("child == TorannMagicDefOf.TM_ChiBurst && ClassProgression.MonkMartialPath.Path(comp.Pawn) != null"),
            "TM_ClassState.Grant prevents TM_Chi child from leaking TM_ChiBurst on Beta Monk");

        // 3. Need_Stamina.ExposeData round-trips lastGainPct
        var (_, _, sampleMight) = GrimoireProgressionTests.PawnWithComps(false, true);
        var stamDef = DefDatabase<NeedDef>.GetNamedSilentFail("TM_Stamina");
        bool addedStamDef = false;
        if (stamDef == null)
        {
            stamDef = TorannMagicDefOf.TM_Stamina ?? new NeedDef { defName = "TM_Stamina", needClass = typeof(Need_Stamina) };
            DefDatabase<NeedDef>.Add(stamDef);
            addedStamDef = true;
        }
        var origNeed = new Need_Stamina(sampleMight.Pawn) { def = stamDef, lastGainPct = 0.01545f };
        var loadedNeed = new Need_Stamina(sampleMight.Pawn) { def = stamDef, lastGainPct = 0f };
        string saveFile = Path.Combine(f.WorkingDirectory, "need-stamina-lastgain.xml");
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            try
            {
                Scribe.saver.InitSaving(saveFile, "test");
                origNeed.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }
            try
            {
                Scribe.loader.InitLoading(saveFile);
                loadedNeed.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
            if (addedStamDef)
            {
                typeof(DefDatabase<NeedDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { stamDef });
            }
        }
        Check.Equal(true, Math.Abs(loadedNeed.lastGainPct - 0.01545f) < 0.0001f,
            $"Need_Stamina.ExposeData preserves lastGainPct across save/load (got {loadedNeed.lastGainPct})");

        // 4. Runtime PostExposeData (PostLoadInit) check across Classic DeathKnight, Gladiator, Monk, SuperSoldier, and Beta DeathKnight
        TMAbilityDef StubAb(string name)
        {
            var def = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            def.defName = name;
            def.abilityClass = typeof(PawnAbility);
            def.MainVerb = new VerbProperties_Ability { verbClass = typeof(Verb_UseAbility) };
            return def;
        }
        TraitDef StubTrait(string name) => new() { defName = name };

        var prevMode = Scribe.mode;
        var prevDK = TorannMagicDefOf.DeathKnight;
        var prevGlad = TorannMagicDefOf.Gladiator;
        var prevMonk = TorannMagicDefOf.TM_Monk;
        var prevSS = TorannMagicDefOf.TM_SuperSoldier;
        var prevWave = TorannMagicDefOf.TM_WaveOfFear;
        var prevSpite = TorannMagicDefOf.TM_Spite;
        var prevSpite1 = TorannMagicDefOf.TM_Spite_I;
        var prevSpite2 = TorannMagicDefOf.TM_Spite_II;
        var prevSpite3 = TorannMagicDefOf.TM_Spite_III;
        var prevGrave = TorannMagicDefOf.TM_GraveBlade;
        var prevSprint = TorannMagicDefOf.TM_Sprint;
        var prevSprint1 = TorannMagicDefOf.TM_Sprint_I;
        var prevGrapple = TorannMagicDefOf.TM_Grapple;
        var prevGrapple2 = TorannMagicDefOf.TM_Grapple_II;
        var prevWhirl = TorannMagicDefOf.TM_Whirlwind;
        var prevChi = TorannMagicDefOf.TM_Chi;
        var prevChiBurst = TorannMagicDefOf.TM_ChiBurst;
        var prevMed = TorannMagicDefOf.TM_Meditate;
        var prevTiger = TorannMagicDefOf.TM_TigerStrike;
        var prevFirstAid = TorannMagicDefOf.TM_FirstAid;
        var prevMortar = TorannMagicDefOf.TM_60mmMortar;
        var prevCustom = TM_ClassUtility.CustomClasses;
        var modeProp = typeof(Scribe).GetField("mode", BindingFlags.Static | BindingFlags.Public)!;
        try
        {
            TorannMagicDefOf.DeathKnight = StubTrait("DeathKnight");
            TorannMagicDefOf.Gladiator = StubTrait("Gladiator");
            TorannMagicDefOf.TM_Monk = StubTrait("TM_Monk");
            TorannMagicDefOf.TM_SuperSoldier = StubTrait("TM_SuperSoldier");
            TorannMagicDefOf.TM_WaveOfFear = StubAb("TM_WaveOfFear");
            TorannMagicDefOf.TM_Spite = StubAb("TM_Spite");
            TorannMagicDefOf.TM_Spite_I = StubAb("TM_Spite_I");
            TorannMagicDefOf.TM_Spite_II = StubAb("TM_Spite_II");
            TorannMagicDefOf.TM_Spite_III = StubAb("TM_Spite_III");
            TorannMagicDefOf.TM_GraveBlade = StubAb("TM_GraveBlade");
            TorannMagicDefOf.TM_Sprint = StubAb("TM_Sprint");
            TorannMagicDefOf.TM_Sprint_I = StubAb("TM_Sprint_I");
            TorannMagicDefOf.TM_Grapple = StubAb("TM_Grapple");
            TorannMagicDefOf.TM_Grapple_II = StubAb("TM_Grapple_II");
            TorannMagicDefOf.TM_Whirlwind = StubAb("TM_Whirlwind");
            TorannMagicDefOf.TM_Chi = StubAb("TM_Chi");
            TorannMagicDefOf.TM_ChiBurst = StubAb("TM_ChiBurst");
            TorannMagicDefOf.TM_Meditate = StubAb("TM_Meditate");
            TorannMagicDefOf.TM_TigerStrike = StubAb("TM_TigerStrike");
            TorannMagicDefOf.TM_FirstAid = StubAb("TM_FirstAid");
            TorannMagicDefOf.TM_60mmMortar = StubAb("TM_60mmMortar");
            TM_ClassUtility.CustomClasses = new List<TorannMagic.TMDefs.TM_CustomClass>();

            List<string> RunPostLoad(TraitDef traitDef, Action<CompAbilityUserMight> setup, bool withBetaState = false)
            {
                var (_, _, m) = GrimoireProgressionTests.PawnWithComps(false, true);
                m.Pawn.kindDef = new PawnKindDef { defName = "Colonist" };
                m.Pawn.story.traits.allTraits.Add(new Trait(traitDef, 0));
                if (withBetaState)
                {
                    var prog = new TorannMagic.ClassProgression.CompClassProgression { parent = m.Pawn };
                    typeof(TorannMagic.ClassProgression.CompClassProgression)
                        .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .SetValue(prog, new TorannMagic.ClassProgression.ClassProgressionState(TorannMagic.ClassProgression.Vocation.Warrior));
                    m.Pawn.AllComps.Add(prog);
                }
                setup(m);
                modeProp.SetValue(null, LoadSaveMode.PostLoadInit);
                m.PostExposeData();
                modeProp.SetValue(null, LoadSaveMode.Inactive);
                return m.AbilityData.Powers.Where(p => p?.Def != null).Select(p => p.Def.defName).Distinct().OrderBy(x => x).ToList();
            }

            // Classic DeathKnight: only WaveOfFear learned
            var dk = RunPostLoad(TorannMagicDefOf.DeathKnight, m =>
            {
                var pool = m.MightData.MightPowersDK;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_WaveOfFear)).learned = true;
                var spite = pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Spite));
                spite.learned = false; spite.level = 2;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_GraveBlade)).learned = false;
            });
            Check.Equal("TM_WaveOfFear", string.Join(",", dk), "Classic DeathKnight restores only learned abilities");

            // Beta DeathKnight with retained trait: PostExposeData does NOT leak via legacy trait block
            var dkBeta = RunPostLoad(TorannMagicDefOf.DeathKnight, m =>
            {
                var pool = m.MightData.MightPowersDK;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_WaveOfFear)).learned = true;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Spite)).learned = true;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_GraveBlade)).learned = false;
            }, withBetaState: true);
            Check.Equal("", string.Join(",", dkBeta), "Beta DeathKnight skips legacy PostExposeData grant block");

            // Classic Gladiator: only Grapple (level 2) learned; Whirlwind/Sprint unlearned
            var glad = RunPostLoad(TorannMagicDefOf.Gladiator, m =>
            {
                var pool = m.MightData.MightPowersG;
                var grapple = pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Grapple));
                grapple.learned = true; grapple.level = 2;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)).learned = false;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Whirlwind)).learned = false;
            });
            Check.Equal("TM_Grapple_II", string.Join(",", glad), "Classic Gladiator restores only learned Grapple_II");

            // Classic Gladiator legacy skill_Sprint flag restores Sprint even if learned==false
            var gladSprint = RunPostLoad(TorannMagicDefOf.Gladiator, m =>
            {
                m.skill_Sprint = true;
                var sprint = m.MightData.MightPowersG.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint));
                sprint.learned = false; sprint.level = 1;
            });
            Check.Equal("TM_Sprint_I", string.Join(",", gladSprint), "Classic Gladiator honors legacy skill_Sprint flag at saved tier");

            // Classic Monk: Chi + Meditate learned, TigerStrike unlearned -> ChiBurst + Meditate
            var monk = RunPostLoad(TorannMagicDefOf.TM_Monk, m =>
            {
                var pool = m.MightData.MightPowersM;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Chi)).learned = true;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Meditate)).learned = true;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_TigerStrike)).learned = false;
            });
            Check.Equal("TM_ChiBurst,TM_Meditate", string.Join(",", monk), "Classic Monk restores ChiBurst only when Chi is learned, and omits unlearned TigerStrike");

            // Classic SuperSoldier: only FirstAid learned
            var ss = RunPostLoad(TorannMagicDefOf.TM_SuperSoldier, m =>
            {
                var pool = m.MightData.MightPowersSS;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_FirstAid)).learned = true;
                pool.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_60mmMortar)).learned = false;
            });
            Check.Equal("TM_FirstAid", string.Join(",", ss), "Classic SuperSoldier restores only learned FirstAid");
        }
        finally
        {
            modeProp.SetValue(null, prevMode);
            TorannMagicDefOf.DeathKnight = prevDK;
            TorannMagicDefOf.Gladiator = prevGlad;
            TorannMagicDefOf.TM_Monk = prevMonk;
            TorannMagicDefOf.TM_SuperSoldier = prevSS;
            TorannMagicDefOf.TM_WaveOfFear = prevWave;
            TorannMagicDefOf.TM_Spite = prevSpite;
            TorannMagicDefOf.TM_Spite_I = prevSpite1;
            TorannMagicDefOf.TM_Spite_II = prevSpite2;
            TorannMagicDefOf.TM_Spite_III = prevSpite3;
            TorannMagicDefOf.TM_GraveBlade = prevGrave;
            TorannMagicDefOf.TM_Sprint = prevSprint;
            TorannMagicDefOf.TM_Sprint_I = prevSprint1;
            TorannMagicDefOf.TM_Grapple = prevGrapple;
            TorannMagicDefOf.TM_Grapple_II = prevGrapple2;
            TorannMagicDefOf.TM_Whirlwind = prevWhirl;
            TorannMagicDefOf.TM_Chi = prevChi;
            TorannMagicDefOf.TM_ChiBurst = prevChiBurst;
            TorannMagicDefOf.TM_Meditate = prevMed;
            TorannMagicDefOf.TM_TigerStrike = prevTiger;
            TorannMagicDefOf.TM_FirstAid = prevFirstAid;
            TorannMagicDefOf.TM_60mmMortar = prevMortar;
            TM_ClassUtility.CustomClasses = prevCustom;
        }
    }
}
