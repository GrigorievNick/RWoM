using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.AetherFlow;
using Verse;

namespace RWoM.RegressionTests;

internal static class DefenseResolutionTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("DefenseResolution.MagicDamageClassification", MagicDamageClassification);
        yield return new("DefenseResolution.SpellSuccessChanceAndClamping", SpellSuccessChanceAndClamping);
        yield return new("DefenseResolution.AetherFlowModifiersAndToggle", AetherFlowModifiersAndToggle);
        yield return new("DefenseResolution.CreatureStatMitigatesMagicOnly", CreatureStatMitigatesMagicOnly);
        yield return new("DefenseResolution.XmlStatsAndDamageCategoriesAndLocalization", XmlStatsAndDamageCategoriesAndLocalization);
        yield return new("DefenseResolution.StuffPowerArcaneResistanceCoverageAndCap", StuffPowerArcaneResistanceCoverageAndCap);
    }

    private static void StuffPowerArcaneResistanceCoverageAndCap(RuntimeFixture f)
    {
        string defs = Path.Combine(f.Repository, "v1.7", "Defs");
        var armorCats = XDocument.Load(Path.Combine(defs, "DamageDefs", "DamageArmorCategoryDefs.xml")).Root!;
        var stuffStatXml = armorCats.Elements("StatDef").Single(e => e.Element("defName")?.Value == "TM_StuffPower_ArcaneResistance");
        Check.Equal("StuffStatFactors", stuffStatXml.Element("category")?.Value, "Stuff power stat in StuffStatFactors");
        var arcaneStatXml = armorCats.Elements("StatDef").Single(e => e.Element("defName")?.Value == "TM_ArcaneResistance");
        Check.Equal(true, arcaneStatXml.Element("parts")!.Elements("li").Any(li => li.Attribute("Class")?.Value == "TorannMagic.StatPart_ArcaneResistanceFromStuff"),
            "TM_ArcaneResistance wires StatPart_ArcaneResistanceFromStuff");

        var resources = XDocument.Load(Path.Combine(defs, "ThingDefs", "Item_Resources.xml")).Root!;
        foreach (string resName in new[] { "TM_Manaweave", "TM_Arcalleum", "TM_Demonhide", "TM_Demonscale" })
        {
            var sb = resources.Elements("ThingDef").Single(e => e.Element("defName")?.Value == resName).Element("statBases")!;
            Check.NotNull(sb.Element("TM_StuffPower_ArcaneResistance"), $"{resName} defines TM_StuffPower_ArcaneResistance");
        }

        // Runtime coverage weighting + cap test with mock apparel/leather
        var stuffStat = (StatDef)RuntimeHelpers.GetUninitializedObject(typeof(StatDef));
        stuffStat.defName = StatPart_ArcaneResistanceFromStuff.StuffPowerStatDefName;
        var trollHide = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        trollHide.defName = "Leather_Troll_Test";
        trollHide.statBases = [new StatModifier { stat = stuffStat, value = 0.50f }];

        var torsoGroup = (BodyPartGroupDef)RuntimeHelpers.GetUninitializedObject(typeof(BodyPartGroupDef));
        torsoGroup.defName = "Torso";
        var part = (BodyPartRecord)RuntimeHelpers.GetUninitializedObject(typeof(BodyPartRecord));
        part.coverageAbs = 0.50f;
        part.groups = [torsoGroup];
        var body = (BodyDef)RuntimeHelpers.GetUninitializedObject(typeof(BodyDef));
        typeof(BodyDef).GetField("cachedAllParts", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(body, new List<BodyPartRecord> { part });
        var raceProps = (RaceProperties)RuntimeHelpers.GetUninitializedObject(typeof(RaceProperties));
        raceProps.body = body;
        var pawnDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        pawnDef.race = raceProps;

        var apparelDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        apparelDef.defName = "Apparel_TrollCloak_Test";
        var apProps = (ApparelProperties)RuntimeHelpers.GetUninitializedObject(typeof(ApparelProperties));
        apProps.bodyPartGroups = [torsoGroup];
        var shellLayer = (ApparelLayerDef)RuntimeHelpers.GetUninitializedObject(typeof(ApparelLayerDef));
        shellLayer.defName = "Shell";
        apProps.layers = [shellLayer];
        apparelDef.apparel = apProps;

        var cloak = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
        cloak.def = apparelDef;
        cloak.stackCount = 1;
        typeof(Thing).GetField("stuffInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cloak, trollHide);

        var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn.def = pawnDef;
        var tracker = (Pawn_ApparelTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_ApparelTracker));
        tracker.pawn = pawn;
        var inner = new ThingOwner<Apparel>(tracker);
        var listField = typeof(ThingOwner<Apparel>).GetField("innerList", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var innerList = (List<Apparel>)listField.GetValue(inner)!;
        innerList.Add(cloak);
        typeof(Pawn_ApparelTracker).GetField("wornApparel", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(tracker, inner);
        pawn.apparel = tracker;

        float val = StatPart_ArcaneResistanceFromStuff.ComputeTotalFromWornApparel(pawn, stuffStat);
        Check.Equal(true, MathF.Abs(val - 0.25f) < 0.0001f, $"0.50 troll hide * 0.50 torso coverage = 0.25 (got {val})");

        // Cap check: 3 stacked items should clamp at +0.60
        var cloak2 = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
        cloak2.def = apparelDef;
        cloak2.stackCount = 1;
        typeof(Thing).GetField("stuffInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cloak2, trollHide);
        var cloak3 = (Apparel)RuntimeHelpers.GetUninitializedObject(typeof(Apparel));
        cloak3.def = apparelDef;
        cloak3.stackCount = 1;
        typeof(Thing).GetField("stuffInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cloak3, trollHide);
        innerList.Add(cloak2);
        innerList.Add(cloak3);
        float capped = StatPart_ArcaneResistanceFromStuff.ComputeTotalFromWornApparel(pawn, stuffStat);
        Check.Equal(true, MathF.Abs(capped - StatPart_ArcaneResistanceFromStuff.MaxTotalBonus) < 0.0001f, $"Stacked material bonus capped at +60% (got {capped})");
    }

    private static DamageDef MakeDamageDef(string defName, DamageArmorCategoryDef? armorCat = null)
    {
        var def = (DamageDef)RuntimeHelpers.GetUninitializedObject(typeof(DamageDef));
        def.defName = defName;
        def.armorCategory = armorCat;
        return def;
    }

    private static void MagicDamageClassification(RuntimeFixture f)
    {
        string[] physical =
        [
            "TM_Headshot", "TM_Cleave", "TM_Whirlwind", "TM_Arrow", "TM_Shrapnel",
            "TM_CQC", "TM_BreachingCharge", "TM_GrapplingHook", "TM_DisablingShot",
            "TM_Tranquilizer", "TM_PhaseStrike", "TM_DisablingBlow", "TM_DragonStrike",
            "TM_TigerStrike", "TM_ChiFist", "Cut", "Blunt", "Stab", "Bullet"
        ];
        foreach (string name in physical)
        {
            Check.Equal(false, DefenseResolution.IsMagicDamageForResistance(MakeDamageDef(name)),
                $"Physical damage '{name}' must NOT be mitigated by Arcane Resistance");
        }

        string[] magical =
        [
            "TM_Arcane", "TM_BlazingPower", "TM_Holy", "TM_Shadow", "TM_Spirit",
            "TM_Death", "TM_Torment", "TM_DeathBolt", "TM_CorpseExplosion", "TM_Overwhelm",
            "TM_MagicMissile", "TM_MagicMissile_Weak", "TM_ManaMine", "TM_Fireball_I",
            "TM_Fireball_II", "TM_Fireball_III", "TM_Firestorm_Large", "TM_Blizzard_Small",
            "TM_Lightning", "TM_LightningCloud", "FrostRay", "Snowball", "Iceshard",
            "Firebolt", "TM_BurningLight", "TM_DecayDD", "TM_Poison", "TM_Toxin",
            "TM_BloodyCut", "TM_BloodBurn", "TM_Enchanted_Fire", "TM_Enchanted_Ice",
            "TM_FreezingWindsDD", "TM_PsionicInjury", "TM_ArcaneSpectre"
        ];
        foreach (string name in magical)
        {
            Check.Equal(true, DefenseResolution.IsMagicDamageForResistance(MakeDamageDef(name)),
                $"Magic damage '{name}' MUST be mitigated by Arcane Resistance");
        }
    }

    private static void SpellSuccessChanceAndClamping(RuntimeFixture f)
    {
        Check.Equal(1.0f, DefenseResolution.ComputeSpellSuccessChance(0f, 0f), "Unresisted base spell = 100%");
        Check.Equal(0.5f, DefenseResolution.ComputeSpellSuccessChance(0f, 0.5f), "50% resist vs 0% pen = 50%");
        Check.Equal(true, MathF.Abs(0.7f - DefenseResolution.ComputeSpellSuccessChance(0.4f, 0.5f)) < 0.0001f, "50% resist vs +40% pen = 70%");
        Check.Equal(0.1f, DefenseResolution.ComputeSpellSuccessChance(0f, 0.99f), "Floor clamped at 10%");
        Check.Equal(1.0f, DefenseResolution.ComputeSpellSuccessChance(0.8f, 0f), "Ceiling clamped at 100%");

        Check.Equal(0.10f, DefenseResolution.ClampArcaneResMultiplier(-2f), "ArcaneRes multiplier min clamp");
        Check.Equal(5.00f, DefenseResolution.ClampArcaneResMultiplier(99f), "ArcaneRes multiplier max clamp");

        Check.Equal(true, MathF.Abs(0.50f - DefenseResolution.ComputeMagicDamageMultiplier(0.50f, 1f)) < 0.0001f, "50% resist => 50% damage");
        Check.Equal(true, MathF.Abs(0.20f - DefenseResolution.ComputeMagicDamageMultiplier(0.95f, 1f)) < 0.0001f, "80% max DR cap => 20% damage");
        Check.Equal(true, MathF.Abs(1.50f - DefenseResolution.ComputeMagicDamageMultiplier(-0.90f, 1.15f)) < 0.0001f, "Vulnerability capped at 150%");
    }

    private static void AetherFlowModifiersAndToggle(RuntimeFixture f)
    {
        var darkCat = (DamageArmorCategoryDef)RuntimeHelpers.GetUninitializedObject(typeof(DamageArmorCategoryDef));
        darkCat.defName = "Dark";
        var lightCat = (DamageArmorCategoryDef)RuntimeHelpers.GetUninitializedObject(typeof(DamageArmorCategoryDef));
        lightCat.defName = "Light";
        var prevDark = TorannMagicDefOf.Dark;
        var prevLight = TorannMagicDefOf.Light;
        TorannMagicDefOf.Dark = darkCat;
        TorannMagicDefOf.Light = lightCat;
        try
        {
            var darkDmg = MakeDamageDef("TM_Shadow", darkCat);
            var lightDmg = MakeDamageDef("TM_Holy", lightCat);

            var pureDense = new LocalAetherCellSample { Density = 2.0f };
            Check.Equal(true, DefenseResolution.ComputeAetherResistanceOffset(pureDense) > 0.04f, "Dense pure aether boosts resistance");
            Check.Equal(0.95f, DefenseResolution.ComputeAetherDamageMultiplier(pureDense, lightDmg), "Dense pure aether softens Light");
            Check.Equal(1.05f, DefenseResolution.ComputeAetherDamageMultiplier(pureDense, darkDmg), "Dense pure aether amplifies Dark");

            var depleted = new LocalAetherCellSample { Density = 0.1f };
            Check.Equal(true, DefenseResolution.ComputeAetherResistanceOffset(depleted) < 0f, "Depleted aether slightly lowers resistance");

            var necrotic = new LocalAetherCellSample { Density = 1.0f, Impurity0 = 1.0f };
            Check.Equal(0.88f, DefenseResolution.ComputeAetherDamageMultiplier(necrotic, darkDmg), "Necrotic dampens Dark");
            Check.Equal(1.08f, DefenseResolution.ComputeAetherDamageMultiplier(necrotic, lightDmg), "Necrotic amplifies Light");

            var wild = new LocalAetherCellSample { Density = 1.0f, Impurity1 = 1.0f };
            Check.Equal(true, DefenseResolution.ComputeAetherResistanceOffset(wild) < 0f, "Wild surge slightly disrupts wards");

            var anima = new LocalAetherCellSample { Density = 1.0f, Impurity2 = 1.0f };
            Check.Equal(true, DefenseResolution.ComputeAetherResistanceOffset(anima) > 0f, "Anima grace reinforces wards");

            var voidHaze = new LocalAetherCellSample { Density = 1.0f, Impurity3 = 1.0f };
            Check.Equal(true, DefenseResolution.ComputeAetherResistanceOffset(voidHaze) > 0.05f, "Void haze reinforces arcane resistance");
            Check.Equal(0.88f, DefenseResolution.ComputeAetherDamageMultiplier(voidHaze, darkDmg), "Void haze dampens Dark");

            // Ensure caps hold even at extreme density + impurity
            var extreme = new LocalAetherCellSample { Density = 10f, Impurity3 = 10f };
            Check.Equal(DefenseResolution.MaxAetherResOffset, DefenseResolution.ComputeAetherResistanceOffset(extreme), "Aether offset capped at +15%");

            // Strict off-switch check: when enableAetherFlow is false, runtime helpers return exact neutral values.
            var settings = TorannMagic.ModOptions.Settings.Instance ??= new TorannMagic.ModOptions.Settings();
            bool prevEnabled = settings.enableAetherFlow;
            try
            {
                settings.enableAetherFlow = false;
                var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
                Check.Equal(0f, DefenseResolution.GetAetherResistanceOffset(pawn), "Disabled AetherFlow => 0 offset");
                Check.Equal(1f, DefenseResolution.GetAetherDamageMultiplier(pawn, darkDmg), "Disabled AetherFlow => 1x multiplier");
            }
            finally
            {
                settings.enableAetherFlow = prevEnabled;
            }
        }
        finally
        {
            TorannMagicDefOf.Dark = prevDark;
            TorannMagicDefOf.Light = prevLight;
        }
    }

    private static void CreatureStatMitigatesMagicOnly(RuntimeFixture f)
    {
        var stat = DefDatabase<StatDef>.GetNamedSilentFail(DefenseResolution.ArcaneResistanceStatDefName);
        bool addedStat = false;
        if (stat == null)
        {
            stat = (StatDef)RuntimeHelpers.GetUninitializedObject(typeof(StatDef));
            stat.defName = DefenseResolution.ArcaneResistanceStatDefName;
            stat.defaultBaseValue = 0f;
            stat.workerClass = null;
            DefDatabase<StatDef>.Add(stat);
            addedStat = true;
        }

        try
        {
            // Plain creature (e.g. patched Troll) with NO magic/might comps and NO hediffs
            var raceDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            raceDef.defName = "Test_TrollRace";
            raceDef.statBases = [new StatModifier { stat = stat, value = 0.50f }];
            var troll = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
            troll.def = raceDef;

            var settings = TorannMagic.ModOptions.Settings.Instance ??= new TorannMagic.ModOptions.Settings();
            bool prevEnabled = settings.enableAetherFlow;
            settings.enableAetherFlow = false;
            try
            {
                float statVal = DefenseResolution.GetArcaneResistanceStatValue(troll);
                Check.Equal(0.50f, statVal, "Patchable TM_ArcaneResistance stat read on plain creature");

                var magicDmg = MakeDamageDef("TM_MagicMissile");
                var magicDinfo = new DamageInfo(magicDmg, 20f);
                DefenseResolution.ApplyArcaneResistanceToDamage(troll, ref magicDinfo);
                Check.Equal(10f, magicDinfo.Amount, "50% Arcane Resistance halves Magic Missile damage on creature");

                var physDmg = MakeDamageDef("TM_Headshot");
                var physDinfo = new DamageInfo(physDmg, 20f);
                DefenseResolution.ApplyArcaneResistanceToDamage(troll, ref physDinfo);
                Check.Equal(20f, physDinfo.Amount, "Arcane Resistance does NOT reduce physical TM_Headshot damage");
            }
            finally
            {
                settings.enableAetherFlow = prevEnabled;
            }
        }
        finally
        {
            if (addedStat)
            {
                var field = typeof(DefDatabase<StatDef>).GetField("defsList", BindingFlags.Static | BindingFlags.NonPublic);
                var list = (List<StatDef>?)field?.GetValue(null);
                list?.Remove(stat);
                var dictField = typeof(DefDatabase<StatDef>).GetField("defsByName", BindingFlags.Static | BindingFlags.NonPublic);
                var dict = (Dictionary<string, StatDef>?)dictField?.GetValue(null);
                dict?.Remove(stat.defName);
            }
        }
    }

    private static void XmlStatsAndDamageCategoriesAndLocalization(RuntimeFixture f)
    {
        string defs = Path.Combine(f.Repository, "v1.7", "Defs");

        // StatDef checks
        var armorCats = XDocument.Load(Path.Combine(defs, "DamageDefs", "DamageArmorCategoryDefs.xml")).Root!;
        var arcaneStat = armorCats.Elements("StatDef").Single(e => e.Element("defName")?.Value == "TM_ArcaneResistance");
        Check.Equal("true", arcaneStat.Element("showOnAnimals")?.Value, "TM_ArcaneResistance visible on animals");
        Check.Equal("true", arcaneStat.Element("showOnMechanoids")?.Value, "TM_ArcaneResistance visible on mechanoids");
        Check.Equal("true", arcaneStat.Element("showOnHumanlikes")?.Value, "TM_ArcaneResistance visible on humanlikes");

        // DamageDef armorCategory fixes
        var damages = XDocument.Load(Path.Combine(defs, "DamageDefs", "TM_Damages.xml")).Root!;
        string CatOf(string defName) =>
            damages.Elements("DamageDef").Single(e => e.Element("defName")?.Value == defName).Element("armorCategory")!.Value;
        Check.Equal("Light", CatOf("TM_BurningLight"), "TM_BurningLight uses Light armor category");
        Check.Equal("Blunt", CatOf("TM_MagicMissile_Weak"), "TM_MagicMissile_Weak uses Blunt armor category");
        Check.Equal("Blunt", CatOf("TM_DragonStrike"), "TM_DragonStrike uses Blunt armor category");
        Check.Equal("Blunt", CatOf("TM_TigerStrike"), "TM_TigerStrike uses Blunt armor category");

        // Creature ArmorRating_Alignment & TM_ArcaneResistance present
        foreach (var (relPath, names) in new (string, string[])[]
        {
            ("PawnDefs/Races_Demons.xml", ["TM_DemonR", "TM_LesserDemonR"]),
            ("PawnDefs/Races_Skeletal.xml", ["TM_SkeletonLichR", "TM_GiantSkeletonR", "TM_SkeletonR"]),
            ("PawnDefs/Races_Sentinel.xml", ["TM_Lesser_SentinelR", "TM_SentinelR", "TM_Greater_SentinelR"]),
            ("PawnDefs/Races_SpiritAnimals.xml", ["TM_SpiritBearR", "TM_SpiritMongooseR", "TM_SpiritCrowR"]),
            ("PawnDefs/Races_Elemental.xml", [
                "TM_LesserEarth_ElementalR", "TM_Earth_ElementalR", "TM_GreaterEarth_ElementalR",
                "TM_LesserFire_ElementalR", "TM_Fire_ElementalR", "TM_GreaterFire_ElementalR",
                "TM_LesserWater_ElementalR", "TM_Water_ElementalR", "TM_GreaterWater_ElementalR",
                "TM_LesserWind_ElementalR", "TM_Wind_ElementalR", "TM_GreaterWind_ElementalR"
            ])
        })
        {
            var doc = XDocument.Load(Path.Combine(defs, relPath)).Root!;
            foreach (string name in names)
            {
                var td = doc.Elements("ThingDef").Single(e => e.Element("defName")?.Value == name);
                var sb = td.Element("statBases")!;
                Check.NotNull(sb.Element("ArmorRating_Alignment"), $"{name} has ArmorRating_Alignment");
                Check.NotNull(sb.Element("TM_ArcaneResistance"), $"{name} has TM_ArcaneResistance");
                double resVal = double.Parse(sb.Element("TM_ArcaneResistance")!.Value, CultureInfo.InvariantCulture);
                Check.Equal(true, resVal > 0 && resVal <= 0.8, $"{name} TM_ArcaneResistance ({resVal}) in (0, 0.8]");
            }
        }

        var golemDoc = XDocument.Load(Path.Combine(defs, "GolemDefs", "Golem_Race_Base.xml")).Root!;
        var hollow = golemDoc.Elements("ThingDef").Single(e => e.Element("defName")?.Value == "TM_HollowGolem");
        Check.NotNull(hollow.Element("statBases")!.Element("TM_ArcaneResistance"), "TM_HollowGolem has TM_ArcaneResistance");

        // StuffPower_Armor_Harmony patch XML valid
        var stuffPatch = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Patches", "Resource_StuffPowerx.xml")).Root!;
        Check.Equal(true, stuffPatch.Elements("Operation").Count() >= 5, "Resource_StuffPowerx.xml contains material patches + MarketValue patch");

        // 9-language parity
        string[] langs = ["English", "Russian", "ChineseSimplified", "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish", "Ukrainian"];
        string[] expectedKeys = ["TM_ArcaneResistanceLabel", "TM_ArcaneResistanceTooltip", "TM_ArcaneResistanceAetherLine", "TM_ArcaneResistanceStuffHeader"];
        foreach (string lang in langs)
        {
            string file = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_ArcaneResistance.xml");
            Check.Equal(true, File.Exists(file), $"Missing {lang} TM_ArcaneResistance.xml");
            var langDoc = XDocument.Load(file).Root!;
            foreach (string key in expectedKeys)
                Check.Equal(true, !string.IsNullOrWhiteSpace(langDoc.Element(key)?.Value), $"Missing/empty {key} in {lang}");
        }
    }
}
