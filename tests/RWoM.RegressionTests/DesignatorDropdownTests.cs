using System.Xml.Linq;

namespace RWoM.RegressionTests;

internal static class DesignatorDropdownTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("DesignatorDropdowns.CoreOdysseyAndAppliancesIntegrityAndParity", CoreOdysseyAndAppliancesIntegrityAndParity);
        yield return new("DesignatorDropdowns.StuffPickerPatchAppliesAndScopes", StuffPickerPatchAppliesAndScopes);
    }

    private static void StuffPickerPatchAppliesAndScopes(RuntimeFixture fixture)
    {
        var patchType = typeof(TorannMagic.AetherFlow.AetherFlowToggleUtility).Assembly
            .GetType("TorannMagic.AetherFlow.DesignatorDropdownStuffPatch");
        Check.NotNull(patchType, "DesignatorDropdownStuffPatch type exists");
        var target = typeof(RimWorld.Designator_Dropdown)
            .GetMethod("GetDesignatorSelectAction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Check.NotNull(target, "Designator_Dropdown.GetDesignatorSelectAction exists");

        var shouldOpen = patchType!.GetMethod("ShouldOpenStuffPicker", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;

        // Helper to build a Designator_Build without invoking graphics ctors
        RimWorld.Designator_Build MakeBuild(string defName, bool madeFromStuff, string? ddName)
        {
            var td = (Verse.ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Verse.ThingDef));
            td.defName = defName;
            if (madeFromStuff)
            {
                var cat = (RimWorld.StuffCategoryDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.StuffCategoryDef));
                cat.defName = "Metallic";
                td.stuffCategories = [cat];
                td.costStuffCount = 5;
            }
            if (ddName != null)
            {
                var dd = (Verse.DesignatorDropdownGroupDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Verse.DesignatorDropdownGroupDef));
                dd.defName = ddName;
                td.designatorDropdown = dd;
            }
            var build = (RimWorld.Designator_Build)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Designator_Build));
            typeof(RimWorld.Designator_Build).GetField("entDef", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(build, td);
            return build;
        }

        Check.Equal(true, (bool)shouldOpen.Invoke(null, [MakeBuild("TM_AetherConductingWall", true, "TM_DD_AetherWalls")])!, "Stuffable TM_AetherConductingWall opens stuff picker");
        Check.Equal(true, (bool)shouldOpen.Invoke(null, [MakeBuild("TM_AetherBlockingWall", true, "TM_DD_AetherWalls")])!, "Stuffable TM_AetherBlockingWall opens stuff picker");
        Check.Equal(true, (bool)shouldOpen.Invoke(null, [MakeBuild("TM_AetherConductingDoor", true, "TM_DD_AetherDoors")])!, "Stuffable TM_AetherConductingDoor opens stuff picker");
        Check.Equal(false, (bool)shouldOpen.Invoke(null, [MakeBuild("TM_AetherPump", false, "TM_DD_AetherPumps")])!, "Non-stuffable dropdown building skips stuff picker");
        Check.Equal(false, (bool)shouldOpen.Invoke(null, [MakeBuild("OtherMod_Wall", true, "OtherMod_DD_Walls")])!, "Unrelated mod dropdown untouched");
    }

    private static void CoreOdysseyAndAppliancesIntegrityAndParity(RuntimeFixture fixture)
    {
        string repo = fixture.Repository;
        string[] allLanguages =
        [
            "ChineseSimplified", "English", "Japanese", "Portuguese",
            "PortugueseBrazilian", "Russian", "Spanish", "Turkish", "Ukrainian"
        ];

        // 1. Load declared DesignatorDropdownGroupDefs from RWoM core, Odyssey, and Aether Appliances
        var coreGroups = LoadGroups(Path.Combine(repo, "v1.7/Defs/DesignatorDropdowns_RWoM.xml"));
        var odysseyGroups = LoadGroups(Path.Combine(repo, "v1.7/Odyssey/Defs/DesignatorDropdowns_Odyssey.xml"));
        var aaGroups = LoadGroups(Path.Combine(repo, "RWOM-Aether-Appliance/v1.7/Defs/TM_AetherAppliances_Defs.xml"));

        Check.Equal(10, coreGroups.Count, "Expected 10 core RWoM DesignatorDropdownGroupDefs");
        Check.Equal(1, odysseyGroups.Count, "Expected 1 Odyssey RWoM DesignatorDropdownGroupDef");
        Check.Equal(true, aaGroups.Count >= 3, "Expected at least 3 Aether Appliances DesignatorDropdownGroupDefs");

        var allKnown = new HashSet<string>(coreGroups, StringComparer.Ordinal);
        allKnown.UnionWith(odysseyGroups);
        allKnown.UnionWith(aaGroups);

        // 2. Verify every <designatorDropdown> reference in RWoM v1.7 and Aether Appliances resolves
        int refCount = 0;
        var seenMembers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string root in new[]
                 {
                     Path.Combine(repo, "v1.7/Defs"),
                     Path.Combine(repo, "v1.7/Odyssey/Defs"),
                     Path.Combine(repo, "RWOM-Aether-Appliance/v1.7/Defs"),
                 })
        {
            foreach (string file in Directory.EnumerateFiles(root, "*.xml", SearchOption.AllDirectories))
            {
                var doc = XDocument.Load(file);
                foreach (var td in doc.Root?.Elements("ThingDef") ?? [])
                {
                    var dd = td.Element("designatorDropdown")?.Value?.Trim();
                    if (string.IsNullOrEmpty(dd)) continue;
                    refCount++;
                    string id = td.Element("defName")?.Value?.Trim()
                                ?? td.Attribute("Name")?.Value?.Trim()
                                ?? Path.GetFileName(file);
                    if (!allKnown.Contains(dd))
                        throw new InvalidOperationException($"Unresolved designatorDropdown '{dd}' on '{id}' in {file}");
                    seenMembers[id] = dd;
                }
            }
        }
        Check.Equal(true, refCount >= 28, $"Expected >= 28 ThingDef/base designatorDropdown references, got {refCount}");
        Check.Equal("TM_DD_AetherWalls", seenMembers["TM_AetherWallBase"], "Wall base dropdown");
        Check.Equal("TM_DD_AetherDoors", seenMembers["TM_AetherDoorBase"], "Door base dropdown");
        Check.Equal("TM_DD_ManaStorage", seenMembers["TM_AetherReservoir"], "Aether reservoir in mana storage dropdown");
        Check.Equal("TM_DD_ManaStorage", seenMembers["TM_ArcaneCapacitor"], "Arcane capacitor in mana storage dropdown");
        Check.Equal("TM_DD_ManaStorage", seenMembers["TM_DimensionalManaPocket"], "DMP in mana storage dropdown");
        Check.Equal("TM_DD_MagicalThrusters", seenMembers["TM_SmallMagicalThruster"], "Small thruster in dropdown");
        Check.Equal("TM_DD_MagicalThrusters", seenMembers["TM_LargeMagicalThruster"], "Large thruster in dropdown");
        Check.Equal("TM_AA_DD_Workbenches", seenMembers["TM_AA_WorkTableBase"], "AA workbenches base dropdown");

        // 3. Verify 9-language DefInjected parity for RWoM core and Odyssey
        foreach (string lang in allLanguages)
        {
            VerifyDefInjectedParity(
                Path.Combine(repo, "v1.7/Languages", lang, "DefInjected/DesignatorDropdownGroupDef/TM_DesignatorDropdowns.xml"),
                coreGroups, $"RWoM core ({lang})");
            VerifyDefInjectedParity(
                Path.Combine(repo, "v1.7/Odyssey/Languages", lang, "DefInjected/DesignatorDropdownGroupDef/TM_DesignatorDropdowns_Odyssey.xml"),
                odysseyGroups, $"RWoM Odyssey ({lang})");
        }

        // 4. Verify EN + RU DefInjected parity for Aether Appliances
        foreach (string lang in new[] { "English", "Russian" })
        {
            VerifyDefInjectedParity(
                Path.Combine(repo, "RWOM-Aether-Appliance/v1.7/Languages", lang, "DefInjected/DesignatorDropdownGroupDef/TM_AA_DesignatorDropdowns.xml"),
                aaGroups, $"Aether Appliances ({lang})");
        }

        // 5. Verify split DesignationCategoryDefs (TM_RWoM_Odyssey & TM_RWoM_Appliances) + localizations
        var odCatDoc = XDocument.Load(Path.Combine(repo, "v1.7/Odyssey/Defs/DesignationCategory_RWoM_Odyssey.xml"));
        Check.Equal("TM_RWoM_Odyssey", odCatDoc.Root?.Element("DesignationCategoryDef")?.Element("defName")?.Value, "Odyssey category defName");
        foreach (string lang in allLanguages)
        {
            var doc = XDocument.Load(Path.Combine(repo, "v1.7/Odyssey/Languages", lang, "DefInjected/DesignationCategoryDef/TM_RWoM_Odyssey.xml"));
            if (string.IsNullOrWhiteSpace(doc.Root?.Element("TM_RWoM_Odyssey.label")?.Value))
                throw new InvalidOperationException($"Missing TM_RWoM_Odyssey.label for {lang}");
        }
        foreach (string file in Directory.EnumerateFiles(Path.Combine(repo, "v1.7/Odyssey/Defs"), "*.xml"))
        {
            var doc = XDocument.Load(file);
            foreach (var td in doc.Root?.Elements("ThingDef") ?? [])
            {
                var cat = td.Element("designationCategory")?.Value?.Trim();
                if (cat == "TM_RWoM")
                    throw new InvalidOperationException($"Odyssey ThingDef {td.Element("defName")?.Value} still in TM_RWoM instead of TM_RWoM_Odyssey");
            }
        }
        var aaCatDoc = XDocument.Load(Path.Combine(repo, "RWOM-Aether-Appliance/v1.7/Defs/TM_AetherAppliances_Defs.xml"));
        Check.Equal("TM_RWoM_Appliances", aaCatDoc.Root?.Element("DesignationCategoryDef")?.Element("defName")?.Value, "Appliances category defName");
        foreach (string lang in new[] { "English", "Russian" })
        {
            var doc = XDocument.Load(Path.Combine(repo, "RWOM-Aether-Appliance/v1.7/Languages", lang, "DefInjected/DesignationCategoryDef/TM_RWoM_Appliances.xml"));
            if (string.IsNullOrWhiteSpace(doc.Root?.Element("TM_RWoM_Appliances.label")?.Value))
                throw new InvalidOperationException($"Missing TM_RWoM_Appliances.label for {lang}");
        }
    }

    private static HashSet<string> LoadGroups(string path)
    {
        var doc = XDocument.Load(path);
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var el in doc.Root?.Elements("DesignatorDropdownGroupDef") ?? [])
        {
            string dn = el.Element("defName")?.Value?.Trim()
                        ?? throw new InvalidOperationException($"Missing defName in {path}");
            string lbl = el.Element("label")?.Value?.Trim() ?? "";
            if (string.IsNullOrEmpty(lbl))
                throw new InvalidOperationException($"Empty label for {dn} in {path}");
            if (!set.Add(dn))
                throw new InvalidOperationException($"Duplicate DesignatorDropdownGroupDef {dn} in {path}");
        }
        return set;
    }

    private static void VerifyDefInjectedParity(string path, HashSet<string> expectedGroups, string context)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Missing DefInjected file for {context}: {path}");
        var doc = XDocument.Load(path);
        var actual = new HashSet<string>(StringComparer.Ordinal);
        foreach (var el in doc.Root?.Elements() ?? [])
        {
            string name = el.Name.LocalName;
            if (!name.EndsWith(".label", StringComparison.Ordinal))
                throw new InvalidOperationException($"Unexpected key '{name}' in {path}");
            if (string.IsNullOrWhiteSpace(el.Value))
                throw new InvalidOperationException($"Empty translation '{name}' in {path}");
            actual.Add(name[..^".label".Length]);
        }
        var missing = expectedGroups.Except(actual).ToList();
        var extra = actual.Except(expectedGroups).ToList();
        if (missing.Count > 0 || extra.Count > 0)
            throw new InvalidOperationException($"DefInjected mismatch for {context}: missing=[{string.Join(",", missing)}], extra=[{string.Join(",", extra)}]");
    }
}
