using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic.ColonyAtlas;
using TorannMagic.ModOptions;
using Verse;

namespace RWoM.RegressionTests;

internal static class Stage2FeedbackTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("Stage2.MedievalAtlasRecipesToggleSnapshotAndRestore", MedievalAtlasRecipesToggleSnapshotAndRestore);
        yield return new("Stage2.VgeGiantThrusterAndRoyaltyBrazierXmlAndL10n", VgeGiantThrusterAndRoyaltyBrazierXmlAndL10n);
    }

    private static ThingDef MakeDef(string name, List<ThingDefCountClass>? costs = null)
    {
        var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        td.defName = name;
        td.costList = costs;
        return td;
    }

    private static void MedievalAtlasRecipesToggleSnapshotAndRestore(RuntimeFixture fixture)
    {
        ColonyAtlasRecipeUtility.ResetSnapshotForTesting();
        var steel = ThingDefOf.Steel ?? MakeDef("Steel");
        var plasteel = DefDatabase<ThingDef>.GetNamedSilentFail("Plasteel") ?? MakeDef("Plasteel");
        var gold = ThingDefOf.Gold ?? MakeDef("Gold");
        var compInd = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentIndustrial") ?? MakeDef("ComponentIndustrial");
        var compSpc = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentSpacer") ?? MakeDef("ComponentSpacer");
        var kw = DefDatabase<ThingDef>.GetNamedSilentFail("TM_KnowledgeWood") ?? MakeDef("TM_KnowledgeWood");
        var mag = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte") ?? MakeDef("RawMagicyte");
        var pure = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaCrystal_Pure") ?? MakeDef("TM_ManaCrystal_Pure");

        EnsureDef(plasteel);
        EnsureDef(gold);
        EnsureDef(compInd);
        EnsureDef(compSpc);
        EnsureDef(kw);
        EnsureDef(mag);
        EnsureDef(pure);
        EnsureDef(steel);

        var heart = MakeDef(ColonyAtlasRecipeUtility.HeartDefName,
            [new(steel, 200), new(plasteel, 100), new(gold, 100), new(kw, 150), new(mag, 80), new(compInd, 6), new(pure, 10)]);
        var subCore = MakeDef(ColonyAtlasRecipeUtility.SubCoreDefName,
            [new(plasteel, 350), new(gold, 400), new(compSpc, 15), new(kw, 200), new(mag, 150), new(pure, 40)]);
        DefDatabase<ThingDef>.Add(heart);
        DefDatabase<ThingDef>.Add(subCore);

        // Toggle ON -> medieval recipes (no Plasteel, ComponentIndustrial, or ComponentSpacer)
        ColonyAtlasRecipeUtility.ApplyRecipeMode(true);
        AssertNoIndustrial(heart);
        AssertNoIndustrial(subCore);
        Check.Equal(true, heart.costList.Any(c => c.thingDef.defName == "TM_ManaCrystal_Pure" && c.count == 20), "Heart medieval pure crystal count");
        Check.Equal(true, subCore.costList.Any(c => c.thingDef.defName == "TM_ManaCrystal_Pure" && c.count == 75), "SubCore medieval pure crystal count");

        // Toggle OFF -> exact original snapshot restored
        ColonyAtlasRecipeUtility.ApplyRecipeMode(false);
        Check.Equal(true, heart.costList.Any(c => c.thingDef.defName == "ComponentIndustrial" && c.count == 6), "Heart industrial restored");
        Check.Equal(true, heart.costList.Any(c => c.thingDef.defName == "Plasteel" && c.count == 100), "Heart plasteel restored");
        Check.Equal(true, subCore.costList.Any(c => c.thingDef.defName == "ComponentSpacer" && c.count == 15), "SubCore spacer restored");
        Check.Equal(true, subCore.costList.Any(c => c.thingDef.defName == "Plasteel" && c.count == 350), "SubCore plasteel restored");

        // Verify Settings default is false (preserves existing balance by default)
        var s = new Settings();
        Check.Equal(false, s.medievalAtlasRecipes, "Default medievalAtlasRecipes must be false");
    }

    private static void VgeGiantThrusterAndRoyaltyBrazierXmlAndL10n(RuntimeFixture fixture)
    {
        string repo = fixture.Repository;

        // 1. GiantMagicalThruster def + dropdown + VGE linkableFacilities patches
        var giantDoc = XDocument.Load(Path.Combine(repo, "TorannMagic.Integrations/v1.7/VGECompat/Defs/GiantMagicalThruster.xml"));
        var giantDef = giantDoc.Root?.Element("ThingDef") ?? throw new InvalidOperationException("Missing GiantMagicalThruster ThingDef");
        Check.Equal("TM_GiantMagicalThruster", giantDef.Element("defName")?.Value, "Giant thruster defName");
        Check.Equal("TM_RWoM_Odyssey", giantDef.Element("designationCategory")?.Value, "Giant thruster category");
        Check.Equal("TM_DD_MagicalThrusters", giantDef.Element("designatorDropdown")?.Value, "Giant thruster dropdown group");
        Check.Equal("(3, 3)", giantDef.Element("size")?.Value, "Giant thruster size");

        var thrusterPatch = XDocument.Load(Path.Combine(repo, "TorannMagic.Integrations/v1.7/VGECompat/Patches/MagicalThrusters.xml"));
        string patchText = thrusterPatch.ToString();
        foreach (string engine in new[] { "GravEngine", "TM_MagicalGravEngine", "VGE_GravjumperEngine", "VGE_GravhulkEngine" })
        {
            if (!patchText.Contains($"defName='{engine}'", StringComparison.Ordinal) || !patchText.Contains("TM_GiantMagicalThruster", StringComparison.Ordinal))
                throw new InvalidOperationException($"Missing TM_GiantMagicalThruster link for {engine}");
        }

        // 2. Royalty brazier patch
        var brazierDoc = XDocument.Load(Path.Combine(repo, "TorannMagic.Integrations/v1.7/RoyaltyCompat/Patches/AetherDraftBrazierRoyalty.xml"));
        string brazierText = brazierDoc.ToString();
        Check.Equal(true, brazierText.Contains("TM_AetherDraftBrazier", StringComparison.Ordinal), "Royalty patch adds TM_AetherDraftBrazier");
        Check.Equal(true, brazierText.Contains("throneRoomRequirements", StringComparison.Ordinal), "Royalty patch targets throneRoomRequirements");

        // 3. 9-language keyed parity for TM_MedievalAtlasRecipes / Desc
        string[] langs =
        [
            "ChineseSimplified", "English", "Japanese", "Portuguese",
            "PortugueseBrazilian", "Russian", "Spanish", "Turkish", "Ukrainian"
        ];
        foreach (string lang in langs)
        {
            var doc = XDocument.Load(Path.Combine(repo, "v1.7/Languages", lang, "Keyed/TM_AetherFlow.xml"));
            var lbl = doc.Root?.Element("TM_MedievalAtlasRecipes")?.Value;
            var desc = doc.Root?.Element("TM_MedievalAtlasRecipesDesc")?.Value;
            if (string.IsNullOrWhiteSpace(lbl) || string.IsNullOrWhiteSpace(desc))
                throw new InvalidOperationException($"Missing TM_MedievalAtlasRecipes keys in {lang}");
        }
    }

    private static void AssertNoIndustrial(ThingDef def)
    {
        foreach (string forbidden in new[] { "Plasteel", "ComponentIndustrial", "ComponentSpacer" })
        {
            if (def.costList.Any(c => c.thingDef.defName == forbidden))
                throw new InvalidOperationException($"Medieval mode on {def.defName} still requires {forbidden}");
        }
    }

    private static void EnsureDef(ThingDef def)
    {
        if (DefDatabase<ThingDef>.GetNamedSilentFail(def.defName) == null)
            DefDatabase<ThingDef>.Add(def);
    }
}
