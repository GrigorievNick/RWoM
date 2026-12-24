using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.ModOptions;
using Verse;

namespace RWoM.RegressionTests;

internal static class UndeadBarAndExternalResourceTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("UndeadBar.DefaultFalseAndFiltersOnlyUndead", HideUndeadFilter);
        yield return new("UndeadBar.NineLanguageKeyedParity", NineLanguageKeyedParity);
        yield return new("ExternalResource.ResolveEnchantmentsPreservesExternalMultipliers", PreserveMagicMultipliers);
        yield return new("ExternalResource.ResolveStaminaPreservesExternalMultipliersAndCurLevel", PreserveMightMultipliers);
    }

    private static void HideUndeadFilter(RuntimeFixture f)
    {
        var settings = new Settings();
        Check.Equal(false, settings.hideUndeadOnColonistBar, "hideUndeadOnColonistBar defaults to false");

        var oldSettings = Settings.Instance;
        var oldUndeadDef = TorannMagicDefOf.TM_UndeadHD;
        try
        {
            var undeadDef = new HediffDef { defName = "TM_TestUndeadBarHD", hediffClass = typeof(Hediff) };
            TorannMagicDefOf.TM_UndeadHD = undeadDef;

            Pawn MakePawn(string name, bool undead)
            {
                var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                def.defName = "TestPawn_" + name;
                def.race = new RaceProperties { intelligence = Intelligence.Humanlike, lifeStageAges = [] };
                var p = new Pawn { def = def };
                p.health = new Pawn_HealthTracker(p);
                if (undead)
                {
                    p.health.hediffSet.hediffs.Add(new Hediff { pawn = p, def = undeadDef });
                }
                return p;
            }

            var alive = MakePawn("Alive", false);
            var zombie = MakePawn("Zombie", true);

            // Null Settings.Instance guard
            Settings.Instance = null;
            var nullList = new List<Pawn> { alive, zombie };
            TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Prefix();
            try
            {
                TorannMagicMod.GolemColonistBarInjection_Patch.Postfix(ref nullList);
            }
            finally
            {
                TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Finalizer();
            }
            Check.Equal(2, nullList.Count, "null Settings.Instance leaves list untouched");

            // Disabled (default)
            Settings.Instance = settings;
            settings.showGolemsOnColonistBar = false;
            settings.hideUndeadOnColonistBar = false;
            var shownList = new List<Pawn> { alive, zombie };
            TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Prefix();
            try
            {
                TorannMagicMod.GolemColonistBarInjection_Patch.Postfix(ref shownList);
            }
            finally
            {
                TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Finalizer();
            }
            Check.Equal(2, shownList.Count, "undead stay visible when hideUndeadOnColonistBar is false");

            // Enabled, OUTSIDE ColonistBar.CheckRecacheEntries: must NOT strip pawns from unrelated Sort callers
            settings.hideUndeadOnColonistBar = true;
            var outsideBarList = new List<Pawn> { alive, zombie };
            TorannMagicMod.GolemColonistBarInjection_Patch.Postfix(ref outsideBarList);
            Check.Equal(2, outsideBarList.Count, "unrelated PlayerPawnsDisplayOrderUtility.Sort callers keep undead");

            // Enabled, INSIDE ColonistBar.CheckRecacheEntries: removes undead from colonist bar entries
            var hiddenList = new List<Pawn> { alive, zombie };
            TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Prefix();
            try
            {
                TorannMagicMod.GolemColonistBarInjection_Patch.Postfix(ref hiddenList);
            }
            finally
            {
                TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch.Finalizer();
            }
            Check.Equal(1, hiddenList.Count, "undead are removed when hideUndeadOnColonistBar is true inside ColonistBar recache");
            Check.Same(alive, hiddenList[0], "living colonist remains on bar");
            var recacheFlag = typeof(TorannMagicMod.ColonistBar_CheckRecacheEntries_UndeadScope_Patch)
                .GetField("InColonistBarRecache", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            Check.Equal(false, (bool)recacheFlag.GetValue(null)!, "recache scope resets in Finalizer");
        }
        finally
        {
            Settings.Instance = oldSettings;
            TorannMagicDefOf.TM_UndeadHD = oldUndeadDef;
        }
    }

    private static void NineLanguageKeyedParity(RuntimeFixture f)
    {
        string[] langs =
        [
            "English", "Russian", "Ukrainian", "ChineseSimplified",
            "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish"
        ];
        string baseDir = Path.Combine(f.Repository, "v1.7", "Languages");
        var enDoc = XDocument.Load(Path.Combine(baseDir, "English", "Keyed", "TM_UndeadTab.xml"));
        var enKeys = enDoc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
        Check.Equal(true, enKeys.Count >= 18, "English TM_UndeadTab has all expected keys");

        static string Slots(string text) => string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());

        foreach (var lang in langs)
        {
            string path = Path.Combine(baseDir, lang, "Keyed", "TM_UndeadTab.xml");
            Check.Equal(true, File.Exists(path), $"{lang} TM_UndeadTab.xml exists");
            var doc = XDocument.Load(path);
            Check.Equal("LanguageData", doc.Root!.Name.LocalName, $"{lang} root is LanguageData");
            var entries = doc.Root.Elements().ToArray();
            Check.Equal(enKeys.Count, entries.Length, $"{lang} key count matches English");
            Check.Equal(entries.Length, entries.Select(e => e.Name.LocalName).Distinct().Count(), $"{lang} unique keys");
            foreach (var e in entries)
            {
                Check.Equal(true, enKeys.ContainsKey(e.Name.LocalName), $"{lang} known key {e.Name.LocalName}");
                Check.Equal(false, string.IsNullOrWhiteSpace(e.Value), $"{lang} non-empty {e.Name.LocalName}");
                Check.Equal(Slots(enKeys[e.Name.LocalName]), Slots(e.Value), $"{lang} placeholders {e.Name.LocalName}");
            }
        }
    }

    private static Pawn MakeResourcePawn(string tag)
    {
        var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = "ExtResPawn_" + tag;
        def.comps = [];
        def.statBases = [];
        def.race = new RaceProperties
        {
            intelligence = Intelligence.Humanlike,
            lifeStageAges = [new LifeStageAge { minAge = 0, def = new LifeStageDef { defName = "ExtResAdult_" + tag, developmentalStage = DevelopmentalStage.Adult } }],
            body = new BodyDef { defName = "ExtResBody_" + tag, corePart = new BodyPartRecord { def = new BodyPartDef { defName = "ExtResCore_" + tag } } }
        };
        typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(def.race, new FleshTypeDef { defName = "ExtResNormalFlesh_" + tag, isOrganic = true });
        var p = new Pawn { def = def };
        p.health = new Pawn_HealthTracker(p);
        p.apparel = new Pawn_ApparelTracker(p);
        p.equipment = new Pawn_EquipmentTracker(p);
        p.ageTracker = new Pawn_AgeTracker(p);
        p.story = new Pawn_StoryTracker(p);
        p.story.traits = new TraitSet(p);
        p.needs = new Pawn_NeedsTracker(p);
        typeof(Pawn_AgeTracker).GetField("ageBiologicalTicksInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.ageTracker, 72000000L);
        typeof(Pawn_AgeTracker).GetField("cachedLifeStageIndex", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(p.ageTracker, 0);
        return p;
    }

    private static void EnsureEnchantmentDefs()
    {
        foreach (string suffix in new[] { "maxEnergy", "energyRegen", "coolDown", "xpGain", "energyCost", "dmgResistance", "dmgBonus", "arcalleumCooldown", "arcaneSpectre", "phantomShift" })
        {
            string name = "TM_HediffEnchantment_" + suffix;
            if (DefDatabase<HediffDef>.GetNamedSilentFail(name) == null)
                DefDatabase<HediffDef>.Add(new HediffDef { defName = name, hediffClass = typeof(Hediff), initialSeverity = .5f });
        }
        var cacheType = typeof(CompAbilityUserMight).GetNestedType("TM_EnchantmentHediffCache", BindingFlags.NonPublic)!;
        cacheType.GetField("seenDefCount", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
        cacheType.GetMethod("Ensure", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, null);
    }

    private static Game MakeMinimalGame()
    {
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        typeof(Game).GetField("tickManagerInt", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(game, new TickManager());
        game.tickManager = game.tickManager ?? new TickManager();
        game.uniqueIDsManager = new UniqueIDsManager();
        var scenario = (Scenario)RuntimeHelpers.GetUninitializedObject(typeof(Scenario));
        typeof(Scenario).GetField("parts", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(scenario, new List<ScenPart>());
        typeof(Game).GetField("scenarioInt", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(game, scenario);
        return game;
    }

    private static bool SkipPhysiology() => false;

    private static IDisposable EnsureCapacityDefScope()
    {
        var added = new List<PawnCapacityDef>();
        if (DefDatabase<PawnCapacityDef>.DefCount == 0)
        {
            var cap = new PawnCapacityDef { defName = "ExtResDummyCap" };
            DefDatabase<PawnCapacityDef>.Add(cap);
            added.Add(cap);
        }
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyId = "rwom.tests.ext-resource." + Guid.NewGuid().ToString("N");
        var harmony = Activator.CreateInstance(harmonyAsm.GetType("HarmonyLib.Harmony")!, harmonyId)!;
        var prefix = Activator.CreateInstance(
            harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
            typeof(UndeadBarAndExternalResourceTests).GetMethod(nameof(SkipPhysiology), BindingFlags.Static | BindingFlags.NonPublic)!)!;
        harmony.GetType().GetMethod("Patch")!.Invoke(
            harmony, [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!, prefix, null, null, null]);
        return new Scope(() =>
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [harmonyId]);
            if (added.Count == 0) return;
            var remove = typeof(DefDatabase<PawnCapacityDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var c in added) remove?.Invoke(null, [c]);
        });
    }

    private sealed class Scope(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }

    private static void PreserveMagicMultipliers(RuntimeFixture f)
    {
        using var capScope = EnsureCapacityDefScope();
        var oldGame = Current.Game;
        var oldPsychic = StatDefOf.PsychicSensitivity;
        StatDefOf.PsychicSensitivity = new StatDef { defName = "ExtResMagicPsychic", defaultBaseValue = 1f };
        Current.Game = MakeMinimalGame();
        EnsureEnchantmentDefs();
        try
        {
            var pawn = MakeResourcePawn("Magic");
            var magic = new CompAbilityUserMagic { parent = pawn };
            pawn.AllComps.Add(magic);
            var magicData = new MagicData(magic);
            typeof(CompAbilityUserMagic).GetField("magicData", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(magic, magicData);
            typeof(CompAbilityUserMagic).GetField("initializedIsMagicUser", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(magic, true);
            typeof(CompAbilityUserMagic).GetField("isMagicUser", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(magic, true);

            magic.ResolveEnchantments();
            float baseMax = magic.maxMP;
            float baseRegen = magic.mpRegenRate;

            // Simulate external mod (e.g. Isekai RPG Leveling) multiplying maxMP/mpRegenRate in CompTick
            magic.maxMP = baseMax * 3.5f;
            magic.mpRegenRate = baseRegen * 2.5f;

            // Next 60-tick ResolveEnchantments with unchanged base must preserve external multipliers
            magic.ResolveEnchantments();
            Check.Equal(baseMax * 3.5f, magic.maxMP, "ResolveEnchantments preserves externally multiplied maxMP");
            Check.Equal(baseRegen * 2.5f, magic.mpRegenRate, "ResolveEnchantments preserves externally multiplied mpRegenRate");

            // Genuine base change (global spirit rank +5 => +0.20f) resets to new base cleanly so external mod can re-apply against new base
            pawn.health.hediffSet.hediffs.Clear(); // headless fixture omits full MagicPowersCM ability defs checked by GetHediffAbility
            magicData.MagicPowerSkill_global_spirit.First(x => x.label == "TM_global_spirit_pwr").level = 5;
            magic.ResolveEnchantments();
            Check.Equal(true, Math.Abs(magic.maxMP - (baseMax + 0.2f)) < 0.001f, "ResolveEnchantments updates maxMP when base genuinely changes");
        }
        finally
        {
            StatDefOf.PsychicSensitivity = oldPsychic;
            Current.Game = oldGame;
        }
    }

    private static void PreserveMightMultipliers(RuntimeFixture f)
    {
        using var capScope = EnsureCapacityDefScope();
        var oldGame = Current.Game;
        var oldPsychic = StatDefOf.PsychicSensitivity;
        StatDefOf.PsychicSensitivity = new StatDef { defName = "ExtResMightPsychic", defaultBaseValue = 1f };
        Current.Game = MakeMinimalGame();
        EnsureEnchantmentDefs();
        try
        {
            var pawn = MakeResourcePawn("Might");
            var might = new CompAbilityUserMight { parent = pawn };
            pawn.AllComps.Add(might);
            var mightData = new MightData(might);
            typeof(CompAbilityUserMight).GetField("mightData", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(might, mightData);
            typeof(CompAbilityUserMight).GetField("initializedIsMightUser", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(might, true);
            typeof(CompAbilityUserMight).GetField("isMightUser", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(might, true);

            var stamina = new Need_Stamina(pawn);
            pawn.needs.AllNeeds.Add(stamina);

            var resolveSustained = typeof(CompAbilityUserMight).GetMethod("ResolveSustainedSkills", BindingFlags.Instance | BindingFlags.NonPublic)!;
            void Resolve() => resolveSustained.Invoke(might, [true]);

            Resolve();
            float baseMax = might.maxSP;
            float baseRegen = might.spRegenRate;

            // Simulate external mod (e.g. Isekai RPG Leveling) boosting maxSP/spRegenRate and stamina filling above base
            might.maxSP = baseMax * 3.0f;
            might.spRegenRate = baseRegen * 2.0f;
            stamina.CurLevel = baseMax * 2.2f;

            // Unchanged base preserves both multiplied fields AND CurLevel
            Resolve();
            Check.Equal(baseMax * 3.0f, might.maxSP, "ResolveSustainedSkills preserves externally multiplied maxSP");
            Check.Equal(baseRegen * 2.0f, might.spRegenRate, "ResolveSustainedSkills preserves externally multiplied spRegenRate");
            Check.Equal(baseMax * 2.2f, stamina.CurLevel, "ResolveSustainedSkills does not chop CurLevel when external boost is active");

            // Even when base genuinely changes while maxSP was above base, CurLevel is not violently chopped
            mightData.MightPowerSkill_global_endurance.First(x => x.label == "TM_global_endurance_pwr").level = 5;
            Resolve();
            Check.Equal(true, Math.Abs(might.maxSP - (baseMax + 0.2f)) < 0.001f, $"ResolveSustainedSkills updates maxSP when base genuinely changes (base={baseMax}, actual={might.maxSP})");
            Check.Equal(baseMax * 2.2f, stamina.CurLevel, "ResolveSustainedSkills defers clamping CurLevel when maxSP was externally above base");

            // Without external boost, normal ResolveSustainedSkills clamps CurLevel immediately
            might.maxSP = baseMax + 0.2f;
            stamina.CurLevel = baseMax + 0.5f;
            Resolve();
            Check.Equal(might.maxSP, stamina.CurLevel, "ResolveSustainedSkills clamps CurLevel normally when no external boost was present");
        }
        finally
        {
            StatDefOf.PsychicSensitivity = oldPsychic;
            Current.Game = oldGame;
        }
    }
}
