using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.GrimoireEditing;
using Verse;

namespace RWoM.RegressionTests;

internal static class CorpseChildBugFixesTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("CorpseChildBugFixes.DeadBetaBladeDancerOffersBladeArtPassive", f => WithHealthBoundary(() => DeadBetaBladeDancerOffersBladeArtPassive(f)));
        yield return new("CorpseChildBugFixes.TechnoBitNotBlockedInEditorAndGrantsHediff", f => WithHealthBoundary(() => TechnoBitNotBlockedInEditorAndGrantsHediff(f)));
        yield return new("CorpseChildBugFixes.ShroudOfDarknessGrantsHateResource", f => WithHealthBoundary(() => ShroudOfDarknessGrantsHateResource(f)));
    }

    private static bool SkipStateChange() => false;

    internal static void WithHealthBoundary(Action run)
    {
        var harmonyType = Assembly.Load("0Harmony").GetType("HarmonyLib.Harmony")!;
        var hmType = Assembly.Load("0Harmony").GetType("HarmonyLib.HarmonyMethod")!;
        var harmony = Activator.CreateInstance(harmonyType, "rwom.test.corpsechild.health")!;
        var target = typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!;
        var prefix = Activator.CreateInstance(hmType, typeof(CorpseChildBugFixesTests).GetMethod(nameof(SkipStateChange), BindingFlags.Static | BindingFlags.NonPublic))!;
        harmonyType.GetMethod("Patch", [typeof(MethodBase), hmType, hmType, hmType, hmType])!
            .Invoke(harmony, [target, prefix, null, null, null]);
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefLang = LanguageDatabase.defaultLanguage;
        if (LanguageDatabase.activeLanguage == null)
        {
            var lang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            lang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>
            {
                ["TM_CorpseChild"] = new LoadedLanguage.KeyedReplacement { key = "TM_CorpseChild", value = "Corpse Child" },
                ["TM_ProgressionStage_Foundation"] = new LoadedLanguage.KeyedReplacement { key = "TM_ProgressionStage_Foundation", value = "Foundation" }
            };
            typeof(LoadedLanguage).GetField("dataIsLoaded", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(lang, true);
            LanguageDatabase.activeLanguage = lang;
            LanguageDatabase.defaultLanguage = lang;
        }
        try { run(); }
        finally
        {
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefLang;
            harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, ["rwom.test.corpsechild.health"]);
        }
    }

    private static void EnsureGame()
    {
        if (Current.Game == null)
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        if (Current.Game.tickManager == null)
            typeof(Game).GetField("tickManager", flags)!.SetValue(Current.Game, new TickManager());
        if (Current.Game.uniqueIDsManager == null)
            typeof(Game).GetField("uniqueIDsManager", flags)!.SetValue(Current.Game, new UniqueIDsManager());
        if (DefDatabase<PawnCapacityDef>.DefCount == 0)
            DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "Moving", index = 0 });
    }

    private static (Pawn pawn, CompAbilityUserMagic magic, CompAbilityUserMight might, CompClassProgression prog) MakeCorpseChild(RuntimeFixture f, Vocation vocation)
    {
        EnsureGame();
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var p = GrimoireProgressionTests.PawnWithComps(true, true);
        p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "CorpseChildBody", hitPoints = 40 } } };
        p.pawn.def.race.baseHealthScale = 1f;
        p.pawn.def.race.lifeStageAges = new List<LifeStageAge> { new LifeStageAge { def = new LifeStageDef { defName = "Adult", healthScaleFactor = 1f } } };
        p.pawn.ageTracker = new Pawn_AgeTracker(p.pawn);
        typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(p.pawn.def.race, new FleshTypeDef { defName = "Normal", isOrganic = true });
        var prog = new CompClassProgression { parent = p.pawn };
        p.pawn.AllComps.Add(prog);
        Check.Equal(true, prog.BeginNewProgression(vocation), "begin progression");
        var choose = typeof(ClassProgressionState).GetMethod("ChooseCorpseChild", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Check.Equal(true, (bool)choose.Invoke(prog.State, [vocation])!, "choose corpse child");
        return (p.pawn, p.magic, p.might, prog);
    }

    private static void DeadBetaBladeDancerOffersBladeArtPassive(RuntimeFixture f)
    {
        var origBladeArt = TorannMagicDefOf.TM_BladeArt;
        var origBladeArtHd = TorannMagicDefOf.TM_BladeArtHD;
        try
        {
            GrimoireProgressionTests.LoadBaseDefinitions(f);
            if (TorannMagicDefOf.TM_BladeArt == null)
                TorannMagicDefOf.TM_BladeArt = DefDatabase<TMAbilityDef>.GetNamed("TM_BladeArt");
            if (TorannMagicDefOf.TM_BladeArtHD == null)
                TorannMagicDefOf.TM_BladeArtHD = new HediffDef { defName = "TM_BladeArtHD", label = "blade art", hediffClass = typeof(Hediff) };

            var cc = MakeCorpseChild(f, Vocation.Warrior);
            var donor = GrimoireProgressionTests.PawnWithComps(false, true);
            var donorProg = new CompClassProgression { parent = donor.pawn };
            donor.pawn.AllComps.Add(donorProg);
            Check.Equal(true, donorProg.BeginNewProgression(Vocation.Warrior), "donor begin warrior");
            donorProg.State.TryAddFoundation("rwom.bladedancer", DisciplineDomain.Might);

            var type = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.PortableClassPassives", true)!;
            var fromCorpse = type.GetMethod("FromCorpse", BindingFlags.Static | BindingFlags.NonPublic)!;
            var learn = type.GetMethod("Learn", BindingFlags.Static | BindingFlags.NonPublic)!;
            var restore = type.GetMethod("Restore", BindingFlags.Static | BindingFlags.NonPublic)!;

            var passives = ((IEnumerable<TMAbilityDef>)fromCorpse.Invoke(null, [cc.pawn, donor.pawn, false])!).ToList();
            Check.Equal(true, passives.Contains(TorannMagicDefOf.TM_BladeArt), "dead beta Blade Dancer offers TM_BladeArt passive to Corpse Child");

            Check.Equal(true, (bool)learn.Invoke(null, [cc.pawn, TorannMagicDefOf.TM_BladeArt])!, "Corpse Child can learn TM_BladeArt");
            restore.Invoke(null, [cc.pawn]);
            Check.Equal(true, cc.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_BladeArtHD), "learning TM_BladeArt grants TM_BladeArtHD");
        }
        finally
        {
            TorannMagicDefOf.TM_BladeArt = origBladeArt;
            TorannMagicDefOf.TM_BladeArtHD = origBladeArtHd;
        }
    }

    private static void TechnoBitNotBlockedInEditorAndGrantsHediff(RuntimeFixture f)
    {
        var origBitHd = TorannMagicDefOf.TM_TechnoBitHD;
        try
        {
            GrimoireProgressionTests.LoadBaseDefinitions(f);
            if (TorannMagicDefOf.TM_TechnoBitHD == null)
                TorannMagicDefOf.TM_TechnoBitHD = new HediffDef { defName = "TM_TechnoBitHD", label = "techno bit", hediffClass = typeof(Hediff) };

            var cc = MakeCorpseChild(f, Vocation.Mage);
            var power = cc.magic.MagicData.MagicPowersT.First(p => p.GetAbilityDef(0) == TorannMagicDefOf.TM_TechnoBit);
            power.learned = false;

            Check.Equal(true, ClassSpellAccess.CanLearn(cc.pawn, power), "TM_TechnoBit is not blocked by ClassSpellAccess for Magic Corpse Child");

            var draft = GrimoireSkillDraft.ForMagic(cc.pawn, power);
            draft.Learned = true;
            Check.Equal(true, draft.Apply(advanced: false, out var err), $"GrimoireSkillDraft allows adding TM_TechnoBit in non-advanced mode (err={err})");
            Check.Equal(true, cc.pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_TechnoBitHD), "adding TM_TechnoBit via Grimoire Editor grants TM_TechnoBitHD");
        }
        finally
        {
            TorannMagicDefOf.TM_TechnoBitHD = origBitHd;
        }
    }

    private static void ShroudOfDarknessGrantsHateResource(RuntimeFixture f)
    {
        var origHateHd = TorannMagicDefOf.TM_HateHD;
        try
        {
            GrimoireProgressionTests.LoadBaseDefinitions(f);
            if (TorannMagicDefOf.TM_HateHD == null)
                TorannMagicDefOf.TM_HateHD = new HediffDef { defName = "TM_HateHD", label = "hate", hediffClass = typeof(Hediff) };

            var cc = MakeCorpseChild(f, Vocation.Warrior);
            var power = cc.might.MightData.MightPowersDK.First(p => p.GetAbilityDef(0) == TorannMagicDefOf.TM_Shroud);
            power.learned = false;

            var draft = GrimoireSkillDraft.ForMight(cc.pawn, power);
            draft.Learned = true;
            Check.Equal(true, draft.Apply(advanced: false, out var err), $"GrimoireSkillDraft allows adding TM_Shroud (err={err})");
            Check.Equal(true, TM_Calc.GetHateHediff(cc.pawn) != null, "Corpse Child with TM_Shroud receives TM_HateHD resource");
        }
        finally
        {
            TorannMagicDefOf.TM_HateHD = origHateHd;
        }
    }
}
