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
        Check.Equal("TerrainScatter", altLayer, "TM_AetherConduit uses TerrainScatter so it renders underneath Floor");
        Check.Equal(true, (int)AltitudeLayer.TerrainScatter < (int)AltitudeLayer.Floor, "TerrainScatter is strictly below Floor");
        Check.Equal(true, (int)AltitudeLayer.TerrainScatter > (int)AltitudeLayer.Terrain, "TerrainScatter is strictly above raw Terrain");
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
                Check.Equal("TerrainScatter", def.Element("altitudeLayer")?.Value, $"{dn} renders under floors");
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
}
