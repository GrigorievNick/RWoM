using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.ColonyAtlas;
using TorannMagic.Core.Atlas;
using TorannMagic.DLC;
using TorannMagic.Golems;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock6Tests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock6.SaveDietMagicAndMightRoundTripAndLegacyCompatibility", SaveDietMagicAndMightRoundTripAndLegacyCompatibility);
        yield return new("MegaUpdateBlock6.FleckBatchXmlDefsAndSystemResolution", FleckBatchXmlDefsAndSystemResolution);
        yield return new("MegaUpdateBlock6.BiotechXenotypesGrowthMomentsAndPollutionCleanse", BiotechXenotypesGrowthMomentsAndPollutionCleanse);
        yield return new("MegaUpdateBlock6.AnomalyIdeologyAndRoyaltyExpansions", AnomalyIdeologyAndRoyaltyExpansions);
        yield return new("MegaUpdateBlock6.EcosystemIntegrationsNumbersStorageHospitalityDbhAnd13AtlasClusters", EcosystemIntegrationsNumbersStorageHospitalityDbhAnd13AtlasClusters);
        yield return new("MegaUpdateBlock6.LocalizationParity7LanguagesBlock6", LocalizationParity7LanguagesBlock6);
        yield return new("MegaUpdateBlock6.NonZeroDegreeCustomClassPassivesZeroLogErrors", NonZeroDegreeCustomClassPassivesZeroLogErrors);
    }

    private static ThingDef MakeHeadlessThingDef(string defName, Type? thingClass = null, ThingCategory cat = ThingCategory.Item)
    {
        var existing = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (existing != null)
        {
            existing.comps ??= new List<CompProperties>();
            existing.statBases ??= new List<StatModifier>();
            return existing;
        }
        var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        td.defName = defName;
        td.label = defName;
        td.thingClass = thingClass ?? typeof(ThingWithComps);
        td.category = cat;
        td.stackLimit = 500;
        td.destroyable = true;
        td.selectable = true;
        td.comps = new List<CompProperties>();
        td.statBases = new List<StatModifier>();
        return td;
    }

    private static string SaveDeepXml<T>(T data, string nodeName) where T : IExposable
    {
        string path = Path.Combine(Path.GetTempPath(), "rwom-savediet-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            Scribe.saver.InitSaving(path, "test");
            Scribe_Deep.Look(ref data, nodeName);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();
            return File.ReadAllText(path, Encoding.UTF8);
        }
        finally
        {
            Scribe.ForceStop();
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    private static T LoadDeepXml<T>(string xml, string nodeName) where T : IExposable
    {
        string path = Path.Combine(Path.GetTempPath(), "rwom-savediet-load-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            File.WriteAllText(path, xml, Encoding.UTF8);
            T loaded = default!;
            Scribe.loader.InitLoading(path);
            Scribe_Deep.Look(ref loaded, nodeName);
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();
            return loaded;
        }
        finally
        {
            Scribe.ForceStop();
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    private static void SaveDietMagicAndMightRoundTripAndLegacyCompatibility(RuntimeFixture f)
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        LoadBaseDefinitions(f);
        bool prevEnabled = SaveDietSerializer.Enabled;
        try
        {
            // 1. MagicData sparse vs full comparison
            var magic = new MagicData
            {
                MagicUserLevel = 14,
                MagicUserXP = 410,
                MagicAbilityPoints = 3
            };
            // Force all 24 builtin power lists & 115+ skill lists to instantiate in memory
            int totalMagicPowers = magic.AllMagicPowers.Count;
            int totalMagicSkills = magic.AllMagicPowerSkills.Count;
            Check.Equal(true, totalMagicPowers > 90 && totalMagicSkills > 250, "all MagicData lists instantiated in memory");

            // Modify Fire Mage only
            magic.MagicPowersIF[0].learned = true;
            magic.MagicPowersIF[0].level = 2;
            magic.MagicPowersIF[0].ticksUntilNextCast = 180;
            magic.MagicPowerSkill_Fireball[0].level = 2; // _pwr = 2, _eff = 0, _ver = 0

            SaveDietSerializer.Enabled = false;
            string legacyMagicXml = SaveDeepXml(magic, "magicData");

            SaveDietSerializer.Enabled = true;
            string sparseMagicXml = SaveDeepXml(magic, "magicData");

            int fullMagicBytes = Encoding.UTF8.GetByteCount(legacyMagicXml);
            int sparseMagicBytes = Encoding.UTF8.GetByteCount(sparseMagicXml);
            Check.Equal(true, sparseMagicBytes < fullMagicBytes * 0.25,
                $"SaveDiet cuts MagicData XML by >75% (sparse={sparseMagicBytes}B vs full={fullMagicBytes}B)");

            // Confirm live in-memory lists were NOT mutated during sparse save
            Check.Equal(3, magic.MagicPowerSkill_Fireball.Count, "in-memory Fireball skill list kept all 3 entries");
            Check.Equal(5, magic.MagicPowersIF.Count, "in-memory IF power list kept all 5 entries");

            // Load sparse MagicData and verify full fidelity + lazy/Restored zeros
            MagicData loadedSparse = LoadDeepXml<MagicData>(sparseMagicXml, "magicData");
            Check.Equal(14, loadedSparse.MagicUserLevel, "sparse MagicUserLevel preserved");
            Check.Equal(5, loadedSparse.MagicPowersIF.Count, "IF power list has all 5 spells");
            Check.Equal(true, loadedSparse.MagicPowersIF[0].learned, "IF[0] learned preserved");
            Check.Equal(2, loadedSparse.MagicPowersIF[0].level, "IF[0] rank 2 preserved");
            Check.Equal(180, loadedSparse.MagicPowersIF[0].ticksUntilNextCast, "IF[0] cooldown preserved");
            Check.Equal(false, loadedSparse.MagicPowersIF[1].learned, "IF[1] unlearned preserved");
            Check.Equal(3, loadedSparse.MagicPowerSkill_Fireball.Count, "Fireball partial skill list restored to 3 entries");
            Check.Equal(2, loadedSparse.MagicPowerSkill_Fireball[0].level, "Fireball _pwr=2 preserved");
            Check.Equal(0, loadedSparse.MagicPowerSkill_Fireball[1].level, "Fireball _eff=0 restored");
            Check.Equal(0, loadedSparse.MagicPowerSkill_Fireball[2].level, "Fireball _ver=0 restored");
            Check.Equal(totalMagicSkills, loadedSparse.AllMagicPowerSkills.Count, "AllMagicPowerSkills reconstructs full count");

            // Load legacy full-dump XML under SaveDietSerializer.Enabled = true (backward compatibility)
            MagicData loadedLegacy = LoadDeepXml<MagicData>(legacyMagicXml, "magicData");
            Check.Equal(2, loadedLegacy.MagicPowersIF[0].level, "legacy full-dump MagicData loads identically");
            Check.Equal(2, loadedLegacy.MagicPowerSkill_Fireball[0].level, "legacy full-dump skill level loads identically");

            // 2. MightData sparse vs full comparison
            var might = new MightData
            {
                MightUserLevel = 11,
                MightUserXP = 290,
                MightAbilityPoints = 2
            };
            int totalMightPowers = might.AllMightPowers.Count;
            int totalMightSkills = might.AllMightPowerSkills.Count;
            Check.Equal(true, totalMightPowers > 50 && totalMightSkills > 150, "all MightData lists instantiated in memory");

            might.MightPowersG[0].learned = true;
            might.MightPowersG[0].level = 1;
            might.MightPowerSkill_Sprint[0].level = 2;

            SaveDietSerializer.Enabled = false;
            string legacyMightXml = SaveDeepXml(might, "mightData");

            SaveDietSerializer.Enabled = true;
            string sparseMightXml = SaveDeepXml(might, "mightData");

            int fullMightBytes = Encoding.UTF8.GetByteCount(legacyMightXml);
            int sparseMightBytes = Encoding.UTF8.GetByteCount(sparseMightXml);
            Check.Equal(true, sparseMightBytes < fullMightBytes * 0.25,
                $"SaveDiet cuts MightData XML by >75% (sparse={sparseMightBytes}B vs full={fullMightBytes}B)");

            MightData loadedMight = LoadDeepXml<MightData>(sparseMightXml, "mightData");
            Check.Equal(11, loadedMight.MightUserLevel, "sparse MightUserLevel preserved");
            Check.Equal(true, loadedMight.MightPowersG[0].learned && loadedMight.MightPowersG[0].level == 1, "Gladiator learned power preserved");
            Check.Equal(2, loadedMight.MightPowerSkill_Sprint[0].level, "Sprint skill level 2 preserved");
            Check.Equal(0, loadedMight.MightPowerSkill_Sprint[1].level, "Sprint zero skill restored");
            Check.Equal(totalMightSkills, loadedMight.AllMightPowerSkills.Count, "AllMightPowerSkills reconstructs full count");
        }
        finally
        {
            SaveDietSerializer.Enabled = prevEnabled;
        }
    }

    private static void FleckBatchXmlDefsAndSystemResolution(RuntimeFixture f)
    {
        string xmlPath = Path.Combine(f.Repository, "v1.7/Defs/EffecterDefs/FleckDefs_ArcaneBatch.xml");
        Check.Equal(true, File.Exists(xmlPath), "FleckDefs_ArcaneBatch.xml exists");
        var doc = XDocument.Load(xmlPath);
        var fleckEls = doc.Root!.Elements("FleckDef").ToList();
        Check.Equal(12, fleckEls.Count, "12 GPU-batched FleckDefs defined");

        var addedFleckDefs = new List<FleckDef>();
        bool prevEnabled = TM_FleckBatchSystem.Enabled;
        try
        {
            foreach (var el in fleckEls)
            {
                string defName = el.Element("defName")!.Value;
                string texPath = el.Element("graphicData")!.Element("texPath")!.Value;
                string pngPath = Path.Combine(f.Repository, "Textures", texPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Check.Equal(true, File.Exists(pngPath), $"{defName} texture exists at {texPath}.png");

                if (DefDatabase<FleckDef>.GetNamedSilentFail(defName) == null)
                {
                    var fd = new FleckDef { defName = defName };
                    DefDatabase<FleckDef>.Add(fd);
                    addedFleckDefs.Add(fd);
                }
            }

            TM_FleckBatchSystem.InvalidateCache();
            TM_FleckBatchSystem.Enabled = true;

            string[] moteNames =
            [
                "Mote_ManaPuff", "Mote_Casting", "Mote_AntiCasting", "Mote_SpiritCasting",
                "Mote_Enchanting", "Mote_Siphon", "Mote_Note", "Mote_Poison",
                "Mote_Bolt", "Mote_Regen", "Mote_BloodSquirt", "Mote_Shadow"
            ];
            foreach (string mn in moteNames)
            {
                var moteTd = MakeHeadlessThingDef(mn);
                Check.Equal(true, TM_FleckBatchSystem.TryResolveFleck(moteTd, out FleckDef resolved) && resolved != null,
                    $"{mn} resolves to batch FleckDef");
            }

            TM_FleckBatchSystem.Enabled = false;
            Check.Equal(false, TM_FleckBatchSystem.TryResolveFleck(MakeHeadlessThingDef("Mote_ManaPuff"), out _),
                "disabled TM_FleckBatchSystem falls back cleanly");
        }
        finally
        {
            TM_FleckBatchSystem.Enabled = prevEnabled;
            TM_FleckBatchSystem.InvalidateCache();
            var removeMethod = typeof(DefDatabase<FleckDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var fd in addedFleckDefs) removeMethod?.Invoke(null, [fd]);
        }
    }

    private sealed class DlcActiveScope : IDisposable
    {
        private readonly FieldInfo field;
        private readonly bool prev;

        public DlcActiveScope(string propName)
        {
            string fieldName = char.ToLowerInvariant(propName[0]) + propName.Substring(1);
            field = typeof(ModsConfig).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static)!;
            prev = (bool)field.GetValue(null)!;
            field.SetValue(null, true);
        }

        public void Dispose()
        {
            field.SetValue(null, prev);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<SkillDef> EnsureCoreSkillDefs()
    {
        var added = new List<SkillDef>();
        SkillDef AddIfMissing(string dn)
        {
            var sd = DefDatabase<SkillDef>.GetNamedSilentFail(dn);
            if (sd == null)
            {
                sd = new SkillDef { defName = dn, label = dn };
                DefDatabase<SkillDef>.Add(sd);
                added.Add(sd);
            }
            return sd;
        }
        SkillDefOf.Intellectual ??= AddIfMissing("Intellectual");
        SkillDefOf.Melee ??= AddIfMissing("Melee");
        SkillDefOf.Shooting ??= AddIfMissing("Shooting");
        return added;
    }

    private static void BiotechXenotypesGrowthMomentsAndPollutionCleanse(RuntimeFixture f)
    {
        // 1. Verify Xenotypes_RWoM.xml (#70 Spiritborn + 4 bloodline xenotypes)
        string xenoPath = Path.Combine(f.Repository, "v1.7/Biotech/Defs/XenotypeDefs/Xenotypes_RWoM.xml");
        Check.Equal(true, File.Exists(xenoPath), "Xenotypes_RWoM.xml exists");
        var doc = XDocument.Load(xenoPath);
        var xenos = doc.Root!.Elements("XenotypeDef").ToList();
        Check.Equal(5, xenos.Count, "5 Biotech xenotypes defined");
        Check.Equal(true, xenos.Any(x => (string?)x.Element("defName") == "TM_Xenotype_Spiritborn"),
            "Spiritborn xenotype (#70) defined");

        foreach (var x in xenos)
        {
            string dn = x.Element("defName")!.Value;
            string iconPath = x.Element("iconPath")!.Value;
            string png = Path.Combine(f.Repository, "Textures", iconPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
            Check.Equal(true, File.Exists(png), $"{dn} icon exists at {iconPath}.png");
            Check.Equal(true, x.Element("genes")!.Elements("li").Any(), $"{dn} defines genes");
        }

        // 2. Verify Growth Moment awakening injection & Biotech Pollution cleansing
        LoadBaseDefinitions(f);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(SkillDefOf));
        var addedSkills = EnsureCoreSkillDefs();
        using var biotechScope = new DlcActiveScope("BiotechActive");
        try
        {
            var child = PawnWithComps(false, false).pawn;
            child.skills = new Pawn_SkillTracker(child);
            child.skills.GetSkill(SkillDefOf.Intellectual).levelInt = 8;
            var choices = new List<Trait>();

            Check.Equal(false, DeepDlcExpansions.TryInjectGrowthMomentAwakeningChoices(child, choices, 2),
                "low growth tier (<3 choices) does not force awakening trait");
            Check.Equal(true, DeepDlcExpansions.TryInjectGrowthMomentAwakeningChoices(child, choices, 4),
                "high growth tier (>=3 choices) offers awakening trait");
            Check.Equal(true, choices.Any(t => t.def == TorannMagicDefOf.TM_Gifted),
                "high-Intellectual child offered TM_Gifted");
            Check.Equal(false, DeepDlcExpansions.TryInjectGrowthMomentAwakeningChoices(child, choices, 4),
                "duplicate awakening choice not added twice");

            // Pollution cleansing on headless Map PollutionGrid
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(12, 1, 12) };
            map.cellIndices = new CellIndices(map);
            var pGrid = (PollutionGrid)RuntimeHelpers.GetUninitializedObject(typeof(PollutionGrid));
            Set(pGrid, "map", map);
            Set(pGrid, "grid", new BoolGrid(map));
            Set(map, "pollutionGrid", pGrid);

            var c1 = new IntVec3(5, 0, 5);
            var c2 = new IntVec3(6, 0, 5);
            ((BoolGrid)typeof(PollutionGrid).GetField("grid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pGrid)!).Set(c1, true);
            ((BoolGrid)typeof(PollutionGrid).GetField("grid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pGrid)!).Set(c2, true);
            Check.Equal(true, pGrid.IsPolluted(c1) && pGrid.IsPolluted(c2), "cells initially polluted");

            int cleansed = DeepDlcExpansions.CleanseBiotechPollutionCells(map, [c1, c2]);
            Check.Equal(2, cleansed, "both polluted cells cleansed by arcane nature magic");
            Check.Equal(false, pGrid.IsPolluted(c1) || pGrid.IsPolluted(c2), "pollution grid cleared");
        }
        finally
        {
            var remSkill = typeof(DefDatabase<SkillDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var sd in addedSkills) remSkill?.Invoke(null, [sd]);
        }
    }

    private static bool ForceTruePrefix(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static void AnomalyIdeologyAndRoyaltyExpansions(RuntimeFixture f)
    {
        // 1. LoadFolders & Anomaly Arcane Forge recipes
        var lf = XDocument.Load(Path.Combine(f.Repository, "LoadFolders.xml"));
        var v17 = lf.Root!.Element("v1.7")!;
        Check.Equal(true, v17.Elements("li").Any(e => e.Value == "v1.7/Anomaly" && (string?)e.Attribute("IfModActive") == "ludeon.rimworld.anomaly"),
            "LoadFolders.xml activates v1.7/Anomaly when Anomaly DLC is active");

        var anomDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Anomaly/Defs/Recipes_AnomalyArcane.xml"));
        var recipeNames = anomDoc.Root!.Elements("RecipeDef").Select(r => r.Element("defName")!.Value).ToHashSet();
        Check.Equal(true, recipeNames.Contains("TM_Forge_ArcalleumFromBioferrite")
            && recipeNames.Contains("TM_Forge_ManaweaveFromBioferrite")
            && recipeNames.Contains("TM_Forge_ImplanterFromShard"),
            "all 3 Anomaly Bioferrite/Shard Arcane Forge recipes present");

        // 2. Ideology precepts unlocked from TM_Transcendent + MartialCreed & WitchHunters memes
        var preceptDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/Ideology/PreceptDefs/TM_Precepts_MageOpinion.xml"));
        foreach (string pName in new[] { "TM_Mages_Abhorrent", "TM_Mages_Disapprove", "TM_Mages_Approve", "TM_Mages_Venerated", "TM_SeverenceRitual", "TM_BestowMightRitual" })
        {
            var pEl = preceptDoc.Root!.Elements("PreceptDef").Single(e => e.Element("defName")!.Value == pName);
            Check.Equal<object?>(null, pEl.Element("requiredMemes"), $"{pName} has no TM_Transcendent requiredMemes lock");
        }

        var memeDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/Ideology/MemeDefs/TM_Memes.xml"));
        foreach (string mName in new[] { "TM_MartialCreed", "TM_WitchHunters" })
        {
            var mEl = memeDoc.Root!.Elements("MemeDef").SingleOrDefault(e => e.Element("defName")?.Value == mName);
            Check.NotNull(mEl, $"{mName} MemeDef defined");
            string icon = mEl!.Element("iconPath")!.Value;
            Check.Equal(true, File.Exists(Path.Combine(f.Repository, "Textures", icon.Replace('/', Path.DirectorySeparatorChar) + ".png")),
                $"{mName} icon exists");
        }

        // 3. Royalty Meditation Focus injection
        using var royaltyScope = new DlcActiveScope("RoyaltyActive");
        var addedMedFocuses = new List<MeditationFocusDef>();
        var addedBuildings = new List<ThingDef>();
        StatDef? addedStat = null;
        try
        {
            if (StatDefOf.MeditationFocusStrength == null)
            {
                addedStat = new StatDef { defName = "MeditationFocusStrength", label = "meditation focus strength" };
                DefDatabase<StatDef>.Add(addedStat);
                StatDefOf.MeditationFocusStrength = addedStat;
            }
            foreach (string fn in new[] { "Artistic", "Dignified", "Morbid" })
            {
                if (DefDatabase<MeditationFocusDef>.GetNamedSilentFail(fn) == null)
                {
                    var mf = new MeditationFocusDef { defName = fn, label = fn };
                    DefDatabase<MeditationFocusDef>.Add(mf);
                    addedMedFocuses.Add(mf);
                }
            }
            foreach (string bn in new[] { "TableMagicCircle", "TableArcaneForge", "TM_LichPhylactery" })
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(bn) == null)
                {
                    var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                    td.defName = bn;
                    td.comps = new List<CompProperties>();
                    td.statBases = new List<StatModifier>();
                    DefDatabase<ThingDef>.Add(td);
                    addedBuildings.Add(td);
                }
            }

            int count = DeepDlcExpansions.InjectRoyaltyMeditationFocuses();
            Check.Equal(true, count >= 3, "Royalty meditation focus comps injected onto arcane buildings");
            var phylacteryDef = DefDatabase<ThingDef>.GetNamed("TM_LichPhylactery");
            var focusComp = phylacteryDef.comps.OfType<CompProperties_MeditationFocus>().SingleOrDefault();
            Check.NotNull(focusComp, "TM_LichPhylactery received CompProperties_MeditationFocus");
            Check.Equal(true, focusComp!.focusTypes.Any(ft => ft.defName == "Morbid"), "TM_LichPhylactery supports Morbid focus");
        }
        finally
        {
            var remFocus = typeof(DefDatabase<MeditationFocusDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var mf in addedMedFocuses) remFocus?.Invoke(null, [mf]);
            var remTd = typeof(DefDatabase<ThingDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var td in addedBuildings) remTd?.Invoke(null, [td]);
            if (addedStat != null)
            {
                typeof(DefDatabase<StatDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [addedStat]);
                StatDefOf.MeditationFocusStrength = null;
            }
        }
    }

    private sealed class TestDeepStorageCrate : Building_Storage, IThingHolder
    {
        public readonly ThingOwner<Thing> Inner;

        public TestDeepStorageCrate()
        {
            Inner = new ThingOwner<Thing>(this, false, LookMode.Deep);
        }

        public void GetChildHolders(List<IThingHolder> outChildren) { }

        public ThingOwner GetDirectlyHeldThings() => Inner;
    }

    private sealed class TestCrateStack : Thing
    {
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            stackCount = 0;
            holdingOwner?.Remove(this);
            Set(this, "mapIndexOrState", (sbyte)-2);
        }

        public override Thing SplitOff(int count)
        {
            if (count >= stackCount)
            {
                holdingOwner?.Remove(this);
                return this;
            }
            stackCount -= count;
            return new TestCrateStack { def = def, stackCount = count };
        }
    }

    private sealed class TestHygieneNeed : Need
    {
        public TestHygieneNeed(Pawn p, NeedDef def, float cur) : base(p)
        {
            this.def = def;
            CurLevel = cur;
        }

        public override void NeedInterval() { }
    }

    private static void EcosystemIntegrationsNumbersStorageHospitalityDbhAnd13AtlasClusters(RuntimeFixture f)
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(NeedDefOf));
        LoadBaseDefinitions(f);

        var intAsm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
        var ecoType = intAsm.GetType("TorannMagic.Integrations.EcosystemIntegrations", true)!;
        var clustersType = intAsm.GetType("TorannMagic.Integrations.ColonyAtlasClusters", true)!;

        var addedCols = new List<PawnColumnDef>();
        string[] all13ClusterIds =
        [
            "ce", "vpe", "vge", "kure", "royalty", "giddyup", "sidearms", "jewelry",
            "biotech", "ideology", "anomaly", "hospitality", "dbh"
        ];
        string[] all13Methods =
        [
            "RegisterCombatExtended", "RegisterVanillaPsycastsExpanded", "RegisterGravshipOdyssey",
            "RegisterKureClassExpansion", "RegisterRoyalty", "RegisterGiddyUp",
            "RegisterSimpleSidearms", "RegisterJewelry", "RegisterBiotech",
            "RegisterIdeology", "RegisterAnomaly", "RegisterHospitality", "RegisterDubsBadHygiene"
        ];

        var oldGame = Current.Game;
        foreach (string cid in all13ClusterIds) AtlasClusterRegistry.UnregisterCluster(cid);

        try
        {
            // 1. Deep Storage / IThingHolder container counting & consumption
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var playerFaction = new Faction { def = new FactionDef { isPlayer = true, defName = "PlayerColony" } };
            var friendlyFaction = new Faction { def = new FactionDef { isPlayer = false, defName = "FriendlyOutlander" } };
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            world.factionManager.AllFactionsListForReading.Add(friendlyFaction);
            Set(world.factionManager, "ofPlayer", playerFaction);
            Set(game, "worldInt", world);
            Current.Game = game;

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(16, 1, 16) };
            map.cellIndices = new CellIndices(map);
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            Set(map.listerThings, "listsByDef", new Dictionary<ThingDef, List<Thing>>());
            map.listerBuildings = new ListerBuildings();
            Set(game, "maps", new List<Map> { map });

            ThingDef magDef = TorannMagicDefOf.RawMagicyte;
            var crate = new TestDeepStorageCrate
            {
                def = MakeHeadlessThingDef("TestCrateDef", typeof(TestDeepStorageCrate), ThingCategory.Building)
            };
            var storedMag = new TestCrateStack { def = magDef, stackCount = 85 };
            crate.Inner.InnerListForReading.Add(storedMag);
            Set(storedMag, "holdingOwner", crate.Inner);
            Set(crate, "mapIndexOrState", (sbyte)0);
            Set(crate, "positionInt", new IntVec3(4, 0, 4));
            Set(crate, "factionInt", playerFaction);
            map.listerBuildings.allBuildingsColonist.Add(crate);

            var filter = new ThingFilter();
            Set(filter, "allowedDefs", new HashSet<ThingDef> { magDef });

            ecoType.GetMethod("Install", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [null]);

            Check.Equal(85, GolemComponentOrderPlanner.CountAvailableOnMap(map, filter),
                "Golem planner counts items inside IThingHolder Deep Storage container");
            Check.Equal(35, TM_MapStorageBridge.ConsumeFromContainers(map, magDef, 35),
                "TM_MapStorageBridge consumes exact stack count from Deep Storage container");
            Check.Equal(50, storedMag.stackCount, "50 RawMagicyte remain inside container");

            // 2. Numbers 4 PawnColumnDefs + RimHUD / pawn summary
            var cols = (List<PawnColumnDef>)ecoType.GetMethod("EnsureNumbersColumnsRegistered", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, [false])!;
            addedCols.AddRange(cols);
            Check.Equal(4, cols.Count, "4 Numbers PawnColumnDefs registered");

            var fireMage = PawnWithComps(true, false);
            fireMage.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
            fireMage.magic.MagicData.MagicUserLevel = 9;
            string summary = (string)ecoType.GetMethod("FormatPawnClassSummary", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, [fireMage.pawn])!;
            Check.Equal(true, summary.Contains("Lv 9"), $"RimHUD/Numbers class summary includes level ({summary})");

            // 3. Hospitality guest protection + Dubs Bad Hygiene rain replenishment
            var guest = PawnWithComps(false, false).pawn;
            Set(guest, "factionInt", friendlyFaction);
            guest.guest = new Pawn_GuestTracker(guest);
            Set(guest.guest, "hostFactionInt", playerFaction);
            Set(guest, "mapIndexOrState", (sbyte)0);
            Set(guest, "positionInt", new IntVec3(5, 0, 5));

            var hygieneDef = new NeedDef { defName = "Hygiene" };
            var thirstDef = new NeedDef { defName = "DBHThirst" };
            var hNeed = new TestHygieneNeed(guest, hygieneDef, 0.20f);
            var tNeed = new TestHygieneNeed(guest, thirstDef, 0.30f);
            guest.needs.AllNeeds.Add(hNeed);
            guest.needs.AllNeeds.Add(tNeed);

            map.mapPawns = (MapPawns)RuntimeHelpers.GetUninitializedObject(typeof(MapPawns));
            Set(map.mapPawns, "map", map);
            Set(map.mapPawns, "pawnsSpawned", new List<Pawn> { guest });

            bool isProtected = (bool)ecoType.GetMethod("IsProtectedHospitalityGuest", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, [guest, fireMage.pawn])!;
            Check.Equal(true, isProtected, "friendly guest hosted by player faction is protected from collateral spells");

            ecoType.GetMethod("Install", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [null]);
            TM_EcosystemHooks.NotifyWaterOrRainMagic(map, fireMage.pawn, new IntVec3(5, 0, 5), 10f);
            Check.Equal(true, Mathf.Approximately(hNeed.CurLevel, 0.55f), "Dubs Bad Hygiene need replenished by water/rain spell (+0.35)");
            Check.Equal(true, Mathf.Approximately(tNeed.CurLevel, 0.55f), "Dubs Bad Hygiene thirst replenished by water/rain spell (+0.25)");

            // 4. All 13 Colony Atlas satellite clusters (8 baseline + 5 new DLC/Mod clusters) non-overlapping & reachable
            foreach (string m in all13Methods)
                clustersType.GetMethod(m, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);

            Check.Equal(13, ColonyAtlasGraph.Clusters.Count, "all 13 Colony Atlas satellite clusters registered simultaneously");
            Check.Equal(325 + 12 * 9 + 13, ColonyAtlasGraph.AllNodes.Count, "all 121 satellite nodes added (12x9 + 13 Royalty)");

            var visited = new HashSet<string>(StringComparer.Ordinal) { ColonyAtlasGraph.OriginId };
            var queue = new Queue<string>();
            queue.Enqueue(ColonyAtlasGraph.OriginId);
            foreach (var cl in ColonyAtlasGraph.Clusters)
            {
                if (cl.Spec.AccessMode == AtlasClusterAccessMode.Standalone && visited.Add(cl.EntryNodeId))
                    queue.Enqueue(cl.EntryNodeId);
            }
            while (queue.Count > 0)
            {
                var cur = ColonyAtlasGraph.Get(queue.Dequeue());
                if (cur == null) continue;
                foreach (var nId in cur.Neighbors)
                    if (visited.Add(nId)) queue.Enqueue(nId);
            }
            Check.Equal(ColonyAtlasGraph.AllNodes.Count, visited.Count, "every node across all 13 clusters is reachable");

            var satNodes = ColonyAtlasGraph.AllNodes.Where(n => !string.IsNullOrEmpty(n.ClusterId)).ToList();
            float minDist = float.MaxValue;
            for (int i = 0; i < satNodes.Count; i++)
            {
                for (int j = i + 1; j < satNodes.Count; j++)
                {
                    float d = Vector2.Distance(satNodes[i].Pos, satNodes[j].Pos);
                    if (d < minDist) minDist = d;
                }
            }
            Check.Equal(true, minDist >= 45f, $"all 13 satellite clusters remain non-overlapping (minDist={minDist:0.0})");
        }
        finally
        {
            foreach (string cid in all13ClusterIds) AtlasClusterRegistry.UnregisterCluster(cid);
            var remCol = typeof(DefDatabase<PawnColumnDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var col in addedCols) remCol?.Invoke(null, [col]);
            Current.Game = oldGame;
        }
    }

    private static void LocalizationParity7LanguagesBlock6(RuntimeFixture f)
    {
        string[] langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified"];
        HashSet<string>? baselineKeys = null;
        foreach (string lang in langs)
        {
            string path = Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_MegaUpdateBlock6.xml");
            Check.Equal(true, File.Exists(path), $"{lang} TM_MegaUpdateBlock6.xml exists");
            var doc = XDocument.Load(path);
            var keys = doc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet(StringComparer.Ordinal);
            Check.Equal(true, keys.Count >= 48, $"{lang} has >=48 Block 6 keys (got {keys.Count})");
            foreach (var el in doc.Root.Elements())
                Check.Equal(true, !string.IsNullOrWhiteSpace(el.Value), $"{lang} key {el.Name.LocalName} is non-empty");

            if (baselineKeys == null) baselineKeys = keys;
            else Check.Equal(true, baselineKeys.SetEquals(keys), $"{lang} key set matches English 1:1");
        }
    }

    private static List<string>? capturedDegreeLogErrors;
    private static bool InterceptDegreeLogError(string text)
    {
        capturedDegreeLogErrors?.Add(text);
        return false;
    }

    private static void NonZeroDegreeCustomClassPassivesZeroLogErrors(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);

        StatDef carryStat = DefDatabase<StatDef>.GetNamedSilentFail("CarryingCapacity")
            ?? new StatDef { defName = "CarryingCapacity", label = "carrying capacity", defaultBaseValue = 75f };
        if (DefDatabase<StatDef>.GetNamedSilentFail("CarryingCapacity") == null)
            DefDatabase<StatDef>.Add(carryStat);

        StatDef moveStat = StatDefOf.MoveSpeed ?? DefDatabase<StatDef>.GetNamedSilentFail("MoveSpeed")
            ?? new StatDef { defName = "MoveSpeed", label = "move speed", defaultBaseValue = 4.6f };
        if (DefDatabase<StatDef>.GetNamedSilentFail("MoveSpeed") == null)
            DefDatabase<StatDef>.Add(moveStat);
        StatDefOf.MoveSpeed ??= moveStat;

        // Kure-style custom class TraitDef with ONLY degree 4 (no degree 0 entry)
        var kureTrait = new TraitDef
        {
            defName = "TM_SupportSpecialist_Deg4Test",
            degreeDatas =
            [
                new TraitDegreeData
                {
                    label = "Support Specialist",
                    description = "Degree-4-only addon class trait.",
                    degree = 4,
                    statOffsets = [new StatModifier { stat = carryStat, value = 120f }],
                    statFactors = [new StatModifier { stat = moveStat, value = 1.15f }]
                }
            ]
        };
        DefDatabase<TraitDef>.Add(kureTrait);

        var customClass = new TorannMagic.TMDefs.TM_CustomClass
        {
            classTrait = kureTrait,
            traitDegree = 4,
            isFighter = true,
            shouldShow = true
        };
        TM_ClassUtility.CustomClasses ??= new List<TorannMagic.TMDefs.TM_CustomClass>();
        TM_ClassUtility.CustomClasses.Add(customClass);
        var invalidate = typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        invalidate?.Invoke(null, null);

        var assembly = Assembly.Load("0Harmony");
        var ht = assembly.GetType("HarmonyLib.Harmony")!;
        string hid = "rwom.deg4.test." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(ht, hid)!;
        capturedDegreeLogErrors = new List<string>();
        try
        {
            var errMethod = typeof(Log).GetMethod(nameof(Log.Error), [typeof(string)])!;
            var prefix = Activator.CreateInstance(
                assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(MegaUpdateBlock6Tests).GetMethod(nameof(InterceptDegreeLogError), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            ht.GetMethod("Patch")!.Invoke(harmony, [errMethod, prefix, null, null, null]);

            var warrior = PawnWithComps(false, true);
            var prog = new CompClassProgression { parent = warrior.pawn };
            warrior.pawn.AllComps.Add(prog);
            prog.BeginNewProgression(Vocation.Warrior);
            string profileId = CustomClassProgression.ProfileIdFor(kureTrait);
            Check.Equal(true, prog.State.TryAddFoundation(profileId, DisciplineDomain.Might), "Enrolled into degree-4 custom discipline");

            float carryOffset = ClassPassiveEffects.StatOffset(warrior.pawn, carryStat);
            float moveFactor = ClassPassiveEffects.StatFactor(warrior.pawn, moveStat);
            Check.Equal(true, Mathf.Approximately(carryOffset, 120f), $"Degree-4 statOffset applied (+120, got {carryOffset})");
            Check.Equal(true, Mathf.Approximately(moveFactor, 1.15f), $"Degree-4 statFactor applied (x1.15, got {moveFactor})");

            var discType = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.DisciplineTraitEffects", true)!;
            var displayTraits = ((System.Collections.IEnumerable)discType.GetMethod("DisplaySources", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [warrior.pawn])!).Cast<Trait>().ToList();
            Check.Equal(true, displayTraits.Any(t => t.def == kureTrait && t.Degree == 4), "DisplaySources synthesizes Trait with native degree 4");

            var path = prog.State.Find(profileId)!;
            var lines = ((IEnumerable<string>)discType.GetMethod("DescribeDiscipline", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [warrior.pawn, path])!).ToList();
            Check.Equal(true, lines.Count >= 2, "DescribeDiscipline renders degree-4 offsets and factors without CurrentData error");

            Check.Equal(0, capturedDegreeLogErrors.Count,
                "Zero 'found no data at degree 0' Log.Error messages emitted: " + string.Join(" | ", capturedDegreeLogErrors));
        }
        finally
        {
            ht.GetMethod("UnpatchAll")!.Invoke(harmony, [hid]);
            capturedDegreeLogErrors = null;
            TM_ClassUtility.CustomClasses.Remove(customClass);
            typeof(DefDatabase<TraitDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [kureTrait]);
            invalidate?.Invoke(null, null);
        }
    }
}
