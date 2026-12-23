using System.Xml.Linq;

namespace RWoM.RegressionTests;

internal static class Stage3AppliancesTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("Stage3.AetherAppliances11DefsTexturesRecipesAndRussianL10n", AetherAppliances11DefsTexturesRecipesAndRussianL10n);
    }

    private static void AetherAppliances11DefsTexturesRecipesAndRussianL10n(RuntimeFixture fixture)
    {
        string aaRoot = Path.Combine(fixture.Repository, "RWOM-Aether-Appliance/v1.7");
        var defsDoc = XDocument.Load(Path.Combine(aaRoot, "Defs/TM_AetherAppliances_Defs.xml"));
        var byName = (defsDoc.Root?.Elements("ThingDef") ?? [])
            .Where(e => e.Element("defName") != null)
            .ToDictionary(e => e.Element("defName")!.Value.Trim(), e => e, StringComparer.Ordinal);

        var expected = new Dictionary<string, (string? dropdown, string texRel, bool multi)>
        {
            ["TM_AA_FabricationBench"] = (null, "AetherFabricationBench", true), // inherits TM_AA_DD_Workbenches from TM_AA_WorkTableBase
            ["TM_AA_HiTechResearchBench"] = ("TM_AA_DD_Workbenches", "AetherHiTechResearchBench", true),
            ["TM_AA_MultiAnalyzer"] = ("TM_AA_DD_Workbenches", "AetherMultiAnalyzer", false),
            ["TM_AA_ShipLandingBeacon"] = ("TM_AA_DD_Lights", "AetherShipLandingBeacon", false),
            ["TM_AA_PonderingOrb"] = (null, "AetherPonderingOrb", false),
            ["TM_AA_GroundPenetratingScanner"] = ("TM_AA_DD_Scanners", "AetherGroundPenetratingScanner", false),
            ["TM_AA_LongRangeMineralScanner"] = ("TM_AA_DD_Scanners", "AetherLongRangeMineralScanner", false),
            ["TM_AA_DeepDrill"] = ("TM_AA_DD_Scanners", "AetherDeepDrill", false),
        };

        string texDir = Path.Combine(aaRoot, "Textures/Buildings/AetherAppliances");
        var ruDoc = XDocument.Load(Path.Combine(aaRoot, "Languages/Russian/DefInjected/ThingDef/TM_AetherAppliances_V11.xml"));
        var ruKeys = (ruDoc.Root?.Elements() ?? []).Select(e => e.Name.LocalName).ToHashSet(StringComparer.Ordinal);

        foreach (var (defName, spec) in expected)
        {
            if (!byName.TryGetValue(defName, out var el))
                throw new InvalidOperationException($"Missing Stage 3 ThingDef: {defName}");
            if (spec.dropdown != null)
                Check.Equal(spec.dropdown, el.Element("designatorDropdown")?.Value?.Trim(), $"Dropdown for {defName}");

            if (spec.multi)
            {
                foreach (string dir in new[] { "south", "north", "east", "west" })
                {
                    string p = Path.Combine(texDir, $"{spec.texRel}_{dir}.png");
                    if (!File.Exists(p))
                        throw new FileNotFoundException($"Missing multi-dir texture for {defName}: {p}");
                }
            }
            else
            {
                string p = Path.Combine(texDir, $"{spec.texRel}.png");
                if (!File.Exists(p))
                    throw new FileNotFoundException($"Missing texture for {defName}: {p}");
            }

            if (!ruKeys.Contains($"{defName}.label") || !ruKeys.Contains($"{defName}.description"))
                throw new InvalidOperationException($"Missing Russian label/description for {defName}");
        }

        // Verify recipe mirroring & MultiAnalyzer link patch
        string patchText = XDocument.Load(Path.Combine(aaRoot, "Patches/TM_AetherAppliances_Recipes.xml")).ToString();
        Check.Equal(true, patchText.Contains("TM_AA_FabricationBench", StringComparison.Ordinal), "FabricationBench recipe mirror patch");
        Check.Equal(true, patchText.Contains("TM_AA_MultiAnalyzer", StringComparison.Ordinal), "HiTechResearchBench MultiAnalyzer link patch");

        // Verify ShipLandingBeacon is Royalty-gated
        Check.Equal("Ludeon.RimWorld.Royalty", byName["TM_AA_ShipLandingBeacon"].Attribute("MayRequire")?.Value, "ShipLandingBeacon Royalty gate");

        // Verify PlaceWorker_ShowFacilitiesConnections is NOT on abstract TM_AA_WorkTableBase (avoids NRE on stove/smelter/crematorium/refinery)
        var workTableBase = (defsDoc.Root?.Elements("ThingDef") ?? []).FirstOrDefault(e => e.Attribute("Name")?.Value == "TM_AA_WorkTableBase");
        bool baseHasShowFacilities = workTableBase?.Element("placeWorkers")?.Elements("li").Any(x => x.Value.Trim() == "PlaceWorker_ShowFacilitiesConnections") == true;
        Check.Equal(false, baseHasShowFacilities, "TM_AA_WorkTableBase must not carry PlaceWorker_ShowFacilitiesConnections");

        foreach (string noFacDef in new[] { "TM_AA_Stove", "TM_AA_Smelter", "TM_AA_Crematorium", "TM_AA_Refinery" })
        {
            var el = byName[noFacDef];
            bool hasShow = el.Element("placeWorkers")?.Elements("li").Any(x => x.Value.Trim() == "PlaceWorker_ShowFacilitiesConnections") == true;
            Check.Equal(false, hasShow, $"{noFacDef} must not have PlaceWorker_ShowFacilitiesConnections without CompProperties_AffectedByFacilities");
        }
        foreach (string facDef in new[] { "TM_AA_Smithy", "TM_AA_MachiningTable", "TM_AA_FabricationBench" })
        {
            var el = byName[facDef];
            bool hasShow = el.Element("placeWorkers")?.Elements("li").Any(x => x.Value.Trim() == "PlaceWorker_ShowFacilitiesConnections") == true;
            bool hasComp = el.Element("comps")?.Elements("li").Any(x => x.Attribute("Class")?.Value == "CompProperties_AffectedByFacilities") == true;
            Check.Equal(true, hasShow && hasComp, $"{facDef} must have both PlaceWorker_ShowFacilitiesConnections and CompProperties_AffectedByFacilities");
        }

        // Verify all 7 Aether workbenches are registered in vanilla WorkGiver fixedBillGiverDefs
        foreach (var (wg, wb) in new[]
        {
            ("DoBillsMakeWeapons", "TM_AA_Smithy"),
            ("DoBillsCook", "TM_AA_Stove"),
            ("DoBillsSmelter", "TM_AA_Smelter"),
            ("DoBillsMachiningTable", "TM_AA_MachiningTable"),
            ("DoBillsCremate", "TM_AA_Crematorium"),
            ("DoBillsRefinery", "TM_AA_Refinery"),
            ("DoBillsFabricationBench", "TM_AA_FabricationBench"),
        })
        {
            Check.Equal(true, patchText.Contains($"defName='{wg}'", StringComparison.Ordinal) && patchText.Contains($"<li>{wb}</li>", StringComparison.Ordinal),
                $"WorkGiver {wg} registers {wb} in fixedBillGiverDefs");
        }
    }
}
