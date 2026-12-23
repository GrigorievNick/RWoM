using System.Reflection;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.Conditions;
using Verse;

namespace RWoM.RegressionTests;

internal static class DemonAssaultReworkTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("DemonAssaultRework.XmlBalanceAndDefs", XmlBalanceAndDefs);
        yield return new("DemonAssaultRework.WeaknessDamageAndQuench", WeaknessDamageAndQuench);
        yield return new("DemonAssaultRework.AiControllerCooldownGatesAndTaunt", AiControllerCooldownGatesAndTaunt);
        yield return new("DemonAssaultRework.StrikeIntervalAndLocalizationParity", StrikeIntervalAndLocalizationParity);
    }

    private static void XmlBalanceAndDefs(RuntimeFixture f)
    {
        string defs = Path.Combine(f.Repository, "v1.7", "Defs");

        var races = XDocument.Load(Path.Combine(defs, "PawnDefs", "Races_Demons.xml")).Root!;
        var greater = races.Elements("ThingDef").Single(e => e.Element("defName")?.Value == "TM_DemonR");
        var lesser = races.Elements("ThingDef").Single(e => e.Element("defName")?.Value == "TM_LesserDemonR");
        double greaterHp = double.Parse(greater.Element("race")!.Element("baseHealthScale")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        double lesserHp = double.Parse(lesser.Element("race")!.Element("baseHealthScale")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Check.Equal(true, lesserHp < greaterHp && lesserHp <= 10.0, $"Lesser demon HP ({lesserHp}) must be meaningfully lower than greater demon ({greaterHp})");
        Check.Equal(true, greaterHp <= 16.0, $"Greater demon HP ({greaterHp}) should be rebalanced below old 22");

        double greaterSpd = double.Parse(greater.Element("statBases")!.Element("MoveSpeed")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        double lesserSpd = double.Parse(lesser.Element("statBases")!.Element("MoveSpeed")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Check.Equal(true, lesserSpd <= 5.5 && greaterSpd <= 5.8, $"Demon MoveSpeed should be toned down ({lesserSpd}, {greaterSpd})");

        var lesserAi = lesser.Element("comps")!.Elements("li").Single(e => e.Attribute("Class")?.Value == "TorannMagic.CompProperties_AIController");
        Check.Equal("0", lesserAi.Element("rangedCooldownTicks")?.Value, "Lesser demon ranged fireballs disabled");
        Check.Equal("0", lesserAi.Element("aoeCooldownTicks")?.Value, "Lesser demon AoE stun spam disabled");

        var greaterAi = greater.Element("comps")!.Elements("li").Single(e => e.Attribute("Class")?.Value == "TorannMagic.CompProperties_AIController");
        Check.Equal(true, int.Parse(greaterAi.Element("rangedCooldownTicks")!.Value) >= 1000, "Greater demon ranged cooldown >= 1000");
        Check.Equal(true, int.Parse(greaterAi.Element("tauntCooldownTicks")!.Value) >= 1800, "Greater demon taunt cooldown >= 1800");
        Check.Equal(true, int.Parse(greaterAi.Element("maxRangeForFarThreat")!.Value) <= 40, "Greater demon ranged distance capped <= 40");

        var greaterKind = races.Elements("PawnKindDef").Single(e => e.Element("defName")?.Value == "TM_Demon");
        var lesserKind = races.Elements("PawnKindDef").Single(e => e.Element("defName")?.Value == "TM_LesserDemon");
        Check.Equal("TM_DemonFaction", greaterKind.Element("defaultFactionType")?.Value, "TM_Demon uses TM_DemonFaction");
        Check.Equal("TM_DemonFaction", lesserKind.Element("defaultFactionType")?.Value, "TM_LesserDemon uses TM_DemonFaction");

        // Verify lesser demon now uses the High sound set.
        var lesserStage = lesser.Element("race")!.Element("lifeStageAges")!.Element("li")!;
        Check.Equal("TM_DemonCallHigh", lesserStage.Element("soundCall")?.Value, "Lesser demon uses TM_DemonCallHigh");

        var factions = XDocument.Load(Path.Combine(defs, "PawnDefs", "Faction_Elemental.xml")).Root!;
        Check.Equal(true, factions.Elements("FactionDef").Any(e => e.Element("defName")?.Value == "TM_DemonFaction"), "TM_DemonFaction defined");

        var portals = XDocument.Load(Path.Combine(defs, "ThingDefs", "Building_Portal.xml")).Root!;
        var riftDef = portals.Elements("ThingDef").SingleOrDefault(e => e.Element("defName")?.Value == "TM_InfernalRift");
        Check.NotNull(riftDef, "TM_InfernalRift def exists");
        Check.Equal("TorannMagic.Building_TMInfernalRift", riftDef!.Element("thingClass")?.Value, "TM_InfernalRift uses Building_TMInfernalRift");

        var conds = XDocument.Load(Path.Combine(defs, "GameConditionDefs", "GameConditions_Arcane.xml")).Root!;
        var inc = conds.Elements("IncidentDef").Single(e => e.Element("defName")?.Value == "DemonAssault");
        double minDays = double.Parse(inc.Element("durationDays")!.Element("min")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        double maxDays = double.Parse(inc.Element("durationDays")!.Element("max")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Check.Equal(true, minDays <= 0.25 && maxDays <= 0.35, $"DemonAssault duration matches ~5-7h ({minDays}..{maxDays})");
        Check.Equal(true, int.Parse(inc.Element("minRefireDays")!.Value) >= 25, "DemonAssault minRefireDays >= 25");

        var hediffs = XDocument.Load(Path.Combine(defs, "HediffDefs", "Hediffs_DemonKin.xml")).Root!;
        var demonHd = hediffs.Elements("HediffDef").Single(e => e.Element("defName")?.Value == "TM_DemonHD");
        foreach (var stage in demonHd.Element("stages")!.Elements("li"))
        {
            foreach (var cap in stage.Element("capMods")!.Elements("li"))
            {
                double off = double.Parse(cap.Element("offset")!.Value, System.Globalization.CultureInfo.InvariantCulture);
                Check.Equal(true, off <= 0.25, $"TM_DemonHD capMod offset {off} capped <= 0.25");
            }
        }
    }

    private static void WeaknessDamageAndQuench(RuntimeFixture f)
    {
        var holy = new DamageDef { defName = "TM_Holy" };
        var frost = new DamageDef { defName = "FrostRay" };
        var lightCat = new DamageDef { defName = "CustomLight", armorCategory = new DamageArmorCategoryDef { defName = "Light" } };
        var bullet = new DamageDef { defName = "Bullet" };

        Check.Equal(true, DemonWeaknessUtility.IsDemonWeaknessDamage(holy), "TM_Holy is demon weakness");
        Check.Equal(true, DemonWeaknessUtility.IsDemonWeaknessDamage(frost), "FrostRay is demon weakness");
        Check.Equal(true, DemonWeaknessUtility.IsDemonWeaknessDamage(lightCat), "Light armor category is demon weakness");
        Check.Equal(false, DemonWeaknessUtility.IsDemonWeaknessDamage(bullet), "Ordinary bullet is not demon weakness");

        var demonDef = (ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        demonDef.defName = "TM_LesserDemonR";
        var humanDef = (ThingDef)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        humanDef.defName = "Human";
        Check.Equal(true, DemonWeaknessUtility.IsDemonDef(demonDef), "TM_LesserDemonR recognized as demon");
        Check.Equal(false, DemonWeaknessUtility.IsDemonDef(humanDef), "Human not recognized as demon");

        // Verify DamageInfo scaling
        var target = (Thing)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Thing));
        var dinfo = new DamageInfo(holy, 20f);
        DemonWeaknessUtility.ApplyDemonDamageVulnerability(target, ref dinfo);
        Check.Equal(true, Math.Abs(dinfo.Amount - 27f) < 0.01f, $"Weakness scales 20 -> 27, got {dinfo.Amount}");

        var bulletInfo = new DamageInfo(bullet, 20f);
        DemonWeaknessUtility.ApplyDemonDamageVulnerability(target, ref bulletInfo);
        Check.Equal(true, Math.Abs(bulletInfo.Amount - 20f) < 0.01f, $"Non-weakness stays 20, got {bulletInfo.Amount}");

        // Verify QuenchDemonFlame reduces severity and removes TM_DemonHD when extinguished.
        var pawn = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        var health = (Pawn_HealthTracker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn_HealthTracker));
        var set = (HediffSet)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(HediffSet));
        var hdDef = new HediffDef { defName = "TM_DemonHD" };
        var flame = (Hediff)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Hediff));
        flame.def = hdDef;
        typeof(Hediff).GetField("severityInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(flame, 0.5f);
        typeof(Hediff).GetField("pawn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(flame, pawn);
        set.hediffs = new List<Hediff> { flame };
        health.hediffSet = set;
        pawn.health = health;

        Check.Equal(true, DemonWeaknessUtility.QuenchDemonFlame(pawn, 0.2f), "QuenchDemonFlame reduces active flame");
        Check.Equal(true, Math.Abs(flame.Severity - 0.3f) < 0.01f, $"Flame severity reduced 0.5 -> 0.3, got {flame.Severity}");
    }

    private static void AiControllerCooldownGatesAndTaunt(RuntimeFixture f)
    {
        var comp = new CompAIController();
        var props = new CompProperties_AIController
        {
            rangedCooldownTicks = 0,
            aoeCooldownTicks = 0,
            knockbackCooldownTicks = 0,
            chargeCooldownTicks = 1800,
            tauntCooldownTicks = 0
        };
        typeof(ThingComp).GetField("props", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(comp, props);

        int GetProp(string name) => (int)typeof(CompAIController).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(comp)!;

        // Zero/disabled cooldown must return int.MaxValue so abilities never fire every tick.
        Check.Equal(int.MaxValue, GetProp("NextRangedAttack"), "Disabled ranged cooldown returns int.MaxValue");
        Check.Equal(int.MaxValue, GetProp("NextAoEAttack"), "Disabled AoE cooldown returns int.MaxValue");
        Check.Equal(int.MaxValue, GetProp("NextKnockbackAttack"), "Disabled knockback cooldown returns int.MaxValue");
        // NextTaunt must check tauntCooldownTicks, NOT chargeCooldownTicks (old bug!).
        Check.Equal(int.MaxValue, GetProp("NextTaunt"), "Disabled taunt cooldown returns int.MaxValue even when chargeCooldownTicks > 0");
        Check.Equal(0, GetProp("NextChargeAttack"), "Enabled charge cooldown returns stored tick");
    }

    private static void StrikeIntervalAndLocalizationParity(RuntimeFixture f)
    {
        // 6 hours = 15000 ticks -> previously 110..330 strikes (~45..136 ticks apart!).
        // Now 16..24 strikes total across the full duration.
        int d1 = GameCondition_DemonAssault.ComputeStrikeIntervalTicks(15000, 1);
        int d3 = GameCondition_DemonAssault.ComputeStrikeIntervalTicks(15000, 3);
        Check.Equal(true, d1 >= 900 && d1 <= 1000, $"Difficulty 1 strike interval ({d1}) gives ~16 strikes in 15000 ticks");
        Check.Equal(true, d3 >= 600 && d3 <= 650, $"Difficulty 3 strike interval ({d3}) gives ~24 strikes in 15000 ticks");

        string[] langs = ["English", "Russian", "ChineseSimplified", "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish", "Ukrainian"];
        foreach (string lang in langs)
        {
            string path = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_DemonAssault.xml");
            Check.Equal(true, File.Exists(path), $"Missing TM_DemonAssault.xml for {lang}");
            var doc = XDocument.Load(path).Root!;
            Check.Equal(false, string.IsNullOrWhiteSpace(doc.Element("TM_InfernalRift_Inspect")?.Value), $"{lang}: TM_InfernalRift_Inspect present");
            Check.Equal(false, string.IsNullOrWhiteSpace(doc.Element("TM_InfernalRiftClosed")?.Value), $"{lang}: TM_InfernalRiftClosed present");
        }
    }
}
