using System.Reflection;
using TorannMagic;

namespace RWoM.RegressionTests;

internal static class SelfWritingTomeTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("SelfWritingTome.CostAndProgressFollowAvailableResearchAndFuel", CostAndProgress);
        yield return new("ArcaneHousehold.ConstructionMaterialsAndFuelFreeOperation", f =>
        {
            var path = Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/TM_ArcaneHousehold.xml");
            Check.Equal(true, File.Exists(path), "both household stations are defined");
            var defs = System.Xml.Linq.XDocument.Load(path).Root!.Elements("ThingDef").ToList();
            foreach (var (id, costs) in new[]
            {
                ("TM_ArcaneStove", new[] { "Steel=75", "RawMagicyte=35" }),
                ("TM_EnchantedBroomStand", new[] { "WoodLog=35", "Cloth=10", "RawMagicyte=20" })
            })
            {
                var thing = defs.Single(e => (string?)e.Element("defName") == id);
                Check.Equal(string.Join(",", costs), string.Join(",", thing.Element("costList")!.Elements().Select(e => $"{e.Name}={e.Value}")),
                    id + " retains its construction costs");
                Check.Equal(false, thing.Descendants("li").Any(e => (string?)e.Attribute("Class") == "CompProperties_Refuelable"),
                    id + " works without any fuel component");
                Check.Equal(true, thing.Descendants("li").Any(e => ((string?)e.Attribute("Class"))?.StartsWith("TorannMagic.Household.") == true),
                    id + " has a work component");
            }
            // Verify JobDef + WorkGiverDef exist for direct stove ingredient loading
            var jobPath = Path.Combine(f.Repository, "v1.7/Defs/JobDefs/Jobs_ArcaneHousehold.xml");
            Check.Equal(true, File.Exists(jobPath), "Jobs_ArcaneHousehold.xml exists");
            Check.Equal(true, System.Xml.Linq.XDocument.Load(jobPath).Root!.Elements("JobDef").Any(e => (string?)e.Element("defName") == "TM_HaulToArcaneStove"),
                "TM_HaulToArcaneStove JobDef is defined");
            var wgPath = Path.Combine(f.Repository, "v1.7/Defs/WorkGiverDefs/WorkGivers_Magic.xml");
            Check.Equal(true, System.Xml.Linq.XDocument.Load(wgPath).Root!.Elements("WorkGiverDef").Any(e => (string?)e.Element("defName") == "TM_HaulToArcaneStove"),
                "TM_HaulToArcaneStove WorkGiverDef is defined");
        });
        yield return new("ArcaneHousehold.StoveCycleAndBroomIntervalContracts", _ =>
        {
            var stoveType = typeof(MagicAbility).Assembly.GetType("TorannMagic.Household.CompArcaneStove", true)!;
            var broomType = typeof(MagicAbility).Assembly.GetType("TorannMagic.Household.CompEnchantedBroomStand", true)!;
            Check.Equal(1250, (int)stoveType.GetField("CycleTicks", BindingFlags.Public | BindingFlags.Static)!.GetRawConstantValue()!,
                "arcane stove produces once every 0.5 in-game hour (1250 ticks)");
            Check.Equal(4, (int)stoveType.GetField("MaxBatchesBuffered", BindingFlags.Public | BindingFlags.Static)!.GetRawConstantValue()!,
                "arcane stove buffers up to 4 batches");
            var stoveInst = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(stoveType);
            var broomInst = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(broomType);
            var intervalProp = broomType.GetProperty("WorkInterval", BindingFlags.NonPublic | BindingFlags.Instance)!;
            Check.Equal(180, (int)intervalProp.GetValue(broomInst)!, "broom sweeps every 180 ticks");
            var stoveIntervalProp = stoveType.GetProperty("WorkInterval", BindingFlags.NonPublic | BindingFlags.Instance)!;
            Check.Equal(250, (int)stoveIntervalProp.GetValue(stoveInst)!, "stove ticks every 250 ticks");
            Check.Equal(true, typeof(Verse.IThingHolder).IsAssignableFrom(stoveType), "CompArcaneStove implements IThingHolder");
        });
        yield return new("ArcaneHousehold.NineLanguageKeyedParity", f =>
        {
            string[] langs = { "English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish" };
            var enPath = Path.Combine(f.Repository, "v1.7/Languages/English/Keyed/TM_ArcaneHousehold.xml");
            var enKeys = System.Xml.Linq.XDocument.Load(enPath).Root!.Elements().Select(e => e.Name.LocalName).OrderBy(x => x).ToList();
            Check.Equal(14, enKeys.Count, "English has all 14 arcane household keyed strings");
            foreach (var lang in langs)
            {
                var p = Path.Combine(f.Repository, $"v1.7/Languages/{lang}/Keyed/TM_ArcaneHousehold.xml");
                Check.Equal(true, File.Exists(p), lang + " keyed file exists");
                var keys = System.Xml.Linq.XDocument.Load(p).Root!.Elements().Select(e => e.Name.LocalName).OrderBy(x => x).ToList();
                Check.Equal(string.Join(",", enKeys), string.Join(",", keys), lang + " keyed parity matches English");
            }
        });
    }

    private static void CostAndProgress(RuntimeFixture fixture)
    {
        var component = typeof(MagicAbility).Assembly.GetType("TorannMagic.Research.CompSelfWritingTome", true)!;
        var calculate = component.GetMethod("CalculatePulse", BindingFlags.NonPublic | BindingFlags.Static)!;
        (float points, float fuel) Pulse(int books, float remaining = 100f, float fuel = 10f, float researchFactor = 1f) =>
            ((float, float))calculate.Invoke(null, [books, remaining, fuel, researchFactor])!;
        var basic = Pulse(0);
        var upgraded = Pulse(5);
        Check.Equal(true, basic.points > 0f && basic.fuel > 0f, "a paid pulse must grant progress");
        Check.Equal(true, Math.Abs(upgraded.points / basic.points - 2f) < .001f, "five books double the speed");
        Check.Equal(upgraded, Pulse(20), "books beyond the cap do not increase speed");
        Check.Equal(basic.fuel, upgraded.fuel, "the library increases output without increasing consumption");
        var last = Pulse(0, remaining: basic.points / 2);
        Check.Equal((basic.points / 2, basic.fuel / 2), last, "completion charges only for remaining research");
        var fractional = Pulse(0, fuel: basic.fuel / 2);
        Check.Equal(last, fractional, "a drained tank buys only its proportional research");
        Check.Equal(default, Pulse(0, remaining: 0f), "finished research takes no fuel");
        Check.Equal(default, Pulse(0, researchFactor: 0f), "disabled research takes no fuel");
        Check.Equal(default, Pulse(0, fuel: float.NaN), "invalid fuel cannot buy progress");
    }
}
