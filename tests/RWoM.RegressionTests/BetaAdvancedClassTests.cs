using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.TMDefs;
using Verse;

namespace RWoM.RegressionTests;

internal static class BetaAdvancedClassTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("BetaAdvancedClass.RequiresMasterBaseDisciplineAndEnrolls", RequiresMasterBaseDisciplineAndEnrolls);
        yield return new("BetaAdvancedClass.DisallowedTraitAndAllowAnyBaseClass", DisallowedTraitAndAllowAnyBaseClass);
        yield return new("BetaAdvancedClass.WarriorAdvancedClassAndTraitEnchantments", WarriorAdvancedClassAndTraitEnchantments);
    }

    private static (Pawn pawn, CompClassProgression prog) MakeBetaMage(RuntimeFixture f, string disciplineId, InitiationStage stage)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var p = GrimoireProgressionTests.PawnWithComps(true, true);
        p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "AdvClassBody", hitPoints = 40 } } };
        var prog = new CompClassProgression { parent = p.pawn };
        p.pawn.AllComps.Add(prog);
        Check.Equal(true, prog.BeginNewProgression(Vocation.Mage), "begin mage progression");
        Check.Equal(true, prog.State.TryAddFoundation(disciplineId, DisciplineDomain.Magic), "add base discipline");
        var path = prog.State.Find(disciplineId)!;
        typeof(DisciplineProgress).GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(path, stage);
        // Mark pawn spawned for CanLearnAdvancedClass check
        typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.pawn, (sbyte)0);
        return (p.pawn, prog);
    }

    private static Thing MakeBook(string defName)
    {
        var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        def.defName = defName;
        def.label = defName;
        def.thingClass = typeof(ThingWithComps);
        def.stackLimit = 5;
        def.destroyable = true;
        var thing = (ThingWithComps)RuntimeHelpers.GetUninitializedObject(typeof(ThingWithComps));
        thing.def = def;
        thing.stackCount = 1;
        typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(thing, (sbyte)-1);
        return thing;
    }

    private static void EnsureDiscipline(string id, TraitDef trait)
    {
        if (ClassIdentity.Profile(id) != null) return;
        DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
        {
            defName = "TestDisc_" + id.Replace('.', '_'),
            label = id,
            profileId = id,
            domain = DisciplineDomain.Magic,
            legacyTrait = trait
        });
    }

    private static void RequiresMasterBaseDisciplineAndEnrolls(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var arcTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Arcanist") ?? new TraitDef { defName = "Arcanist", label = "Arcanist" };
        var fireTrait = DefDatabase<TraitDef>.GetNamedSilentFail("InnerFire") ?? new TraitDef { defName = "InnerFire", label = "Fire Mage" };
        var druidTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Druid") ?? new TraitDef { defName = "Druid", label = "Druid" };
        EnsureDiscipline("rwom.arcanist", arcTrait);
        EnsureDiscipline("rwom.fire", fireTrait);
        EnsureDiscipline("rwom.druid", druidTrait);
        var arcanistProfile = ClassIdentity.Profile("rwom.arcanist")!;
        var fireProfile = ClassIdentity.Profile("rwom.fire")!;
        var advTrait = new TraitDef { defName = "TM_TestBlackMage", label = "Black Mage", degreeDatas = [new TraitDegreeData { degree = 0, label = "Black Mage" }] };
        var book = MakeBook("BookOf_TestBlackMage");
        var advClass = new TM_CustomClass
        {
            classTrait = advTrait,
            isMage = true,
            isAdvancedClass = true,
            fullScript = book.def,
            advancedClassOptions = new TM_AdvancedClassOptions
            {
                requiresBaseClass = true,
                requiredTraits = [arcanistProfile.legacyTrait, fireProfile.legacyTrait]
            }
        };

        var invalidate = typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)!;
        var tryAddAdv = typeof(ClassProgressionState).GetMethod("TryAddAdvancedClass", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var list = TM_ClassUtility.CustomClasses;
        bool prevEnabled = ClassProgressionFeature.Enabled;
        ClassProgressionFeature.Enabled = true;
        list.Add(advClass);
        invalidate.Invoke(null, null);
        try
        {
            // Foundation Arcanist -> blocked
            var (pawnFound, _) = MakeBetaMage(f, "rwom.arcanist", InitiationStage.Foundation);
            Check.Equal(false, CustomClassProgression.CanLearnAdvancedClass(pawnFound, book, true, out _), "Foundation Arcanist cannot learn Master-gated advanced class");

            // Adept Arcanist -> blocked
            var (pawnAdept, _) = MakeBetaMage(f, "rwom.arcanist", InitiationStage.Adept);
            Check.Equal(false, CustomClassProgression.CanLearnAdvancedClass(pawnAdept, book, true, out _), "Adept Arcanist cannot learn Master-gated advanced class");

            // Master Druid (wrong class) -> blocked
            var (pawnDruid, _) = MakeBetaMage(f, "rwom.druid", InitiationStage.Master);
            Check.Equal(false, CustomClassProgression.CanLearnAdvancedClass(pawnDruid, book, true, out _), "Master Druid does not satisfy Arcanist/Fire requirement");

            // Master Arcanist -> allowed!
            var (pawnMaster, progMaster) = MakeBetaMage(f, "rwom.arcanist", InitiationStage.Master);
            Check.Equal(true, CustomClassProgression.CanLearnAdvancedClass(pawnMaster, book, true, out var matched), "Master Arcanist can learn Black Mage");
            Check.Same(advClass, matched, "matched expected advanced class");

            // Add via TryAddAdvancedClass (verifies state & duplicate guard without needing full map destroy)
            string advId = CustomClassProgression.ProfileIdFor(advTrait);
            Check.Equal(true, (bool)tryAddAdv.Invoke(progMaster.State, [advId, DisciplineDomain.Magic])!, "adds advanced discipline alongside base");
            Check.Equal(true, progMaster.State.Find("rwom.arcanist") != null, "preserves base discipline");
            Check.Equal(true, progMaster.State.Find(advId)?.Stage == InitiationStage.Foundation, "advanced discipline starts at Foundation");
            Check.Equal(false, CustomClassProgression.CanLearnAdvancedClass(pawnMaster, book, true, out _), "cannot learn same advanced class twice");
        }
        finally
        {
            ClassProgressionFeature.Enabled = prevEnabled;
            list.Remove(advClass);
            invalidate.Invoke(null, null);
        }
    }

    private static void DisallowedTraitAndAllowAnyBaseClass(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var fireTrait = DefDatabase<TraitDef>.GetNamedSilentFail("InnerFire") ?? new TraitDef { defName = "InnerFire", label = "Fire Mage" };
        var druidTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Druid") ?? new TraitDef { defName = "Druid", label = "Druid" };
        EnsureDiscipline("rwom.fire", fireTrait);
        EnsureDiscipline("rwom.druid", druidTrait);
        var druidProfile = ClassIdentity.Profile("rwom.druid")!;
        var advTrait = new TraitDef { defName = "TM_TestArchmage", label = "Archmage", degreeDatas = [new TraitDegreeData { degree = 0, label = "Archmage" }] };
        var book = MakeBook("BookOf_TestArchmage");
        var advClass = new TM_CustomClass
        {
            classTrait = advTrait,
            isMage = true,
            isAdvancedClass = true,
            fullScript = book.def,
            advancedClassOptions = new TM_AdvancedClassOptions
            {
                allowAnyBaseClass = true,
                disallowedTraits = [druidProfile.legacyTrait]
            }
        };

        var invalidate = typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)!;
        var list = TM_ClassUtility.CustomClasses;
        bool prevEnabled = ClassProgressionFeature.Enabled;
        ClassProgressionFeature.Enabled = true;
        list.Add(advClass);
        invalidate.Invoke(null, null);
        try
        {
            // Master Druid is disallowed
            var (pawnDruid, _) = MakeBetaMage(f, "rwom.druid", InitiationStage.Master);
            Check.Equal(false, CustomClassProgression.CanLearnAdvancedClass(pawnDruid, book, true, out _), "disallowed Beta discipline blocks advanced class");

            // Master Fire Mage is allowed by allowAnyBaseClass
            var (pawnFire, _) = MakeBetaMage(f, "rwom.fire", InitiationStage.Master);
            Check.Equal(true, CustomClassProgression.CanLearnAdvancedClass(pawnFire, book, true, out _), "allowAnyBaseClass accepts any Master discipline not disallowed");
        }
        finally
        {
            ClassProgressionFeature.Enabled = prevEnabled;
            list.Remove(advClass);
            invalidate.Invoke(null, null);
        }
    }

    private static void WarriorAdvancedClassAndTraitEnchantments(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var gladTrait = DefDatabase<TraitDef>.GetNamedSilentFail("Gladiator") ?? new TraitDef { defName = "Gladiator", label = "Gladiator" };
        if (DefDatabase<TraitDef>.GetNamedSilentFail("Gladiator") == null) DefDatabase<TraitDef>.Add(gladTrait);
        var advTrait = new TraitDef
        {
            defName = "TM_TestWarlord",
            label = "Warlord",
            degreeDatas = [new TraitDegreeData { degree = 0, label = "Warlord" }],
            modExtensions = [new DefModExtension_TraitEnchantments { maxSP = 0.35f, maxMP = 0.25f }]
        };
        DefDatabase<TraitDef>.Add(advTrait);
        var book = MakeBook("BookOf_TestWarlord");
        var advClass = new TM_CustomClass
        {
            classTrait = advTrait,
            isFighter = true,
            isAdvancedClass = true,
            fullScript = book.def,
            advancedClassOptions = new TM_AdvancedClassOptions
            {
                requiresBaseClass = true,
                requiredTraits = [gladTrait]
            }
        };

        var invalidate = typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)!;
        var list = TM_ClassUtility.CustomClasses;
        bool prevEnabled = ClassProgressionFeature.Enabled;
        ClassProgressionFeature.Enabled = true;
        list.Add(advClass);
        invalidate.Invoke(null, null);
        try
        {
            var p = GrimoireProgressionTests.PawnWithComps(true, true);
            p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "AdvWarriorBody", hitPoints = 40 } } };
            var prog = new CompClassProgression { parent = p.pawn };
            p.pawn.AllComps.Add(prog);
            Check.Equal(true, prog.BeginNewProgression(Vocation.Warrior), "begin warrior progression");
            Check.Equal(true, prog.State.TryAddFoundation("rwom.gladiator", DisciplineDomain.Might), "choose gladiator foundation");
            var path = prog.State.Find("rwom.gladiator")!;
            typeof(DisciplineProgress).GetField("stage", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(path, InitiationStage.Ascended);
            typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.pawn, (sbyte)0);

            Check.Equal(true, CustomClassProgression.CanLearnAdvancedClass(p.pawn, book, false, out var matched), "ascended Beta Gladiator can learn advanced warrior class");
            Check.Equal(advClass, matched, "matched advanced warrior class");
            Check.Equal(true, CustomClassProgression.TryEnrollAdvancedClass(p.pawn, book, false), "enroll advanced warrior class");

            var enchantSources = typeof(ClassPassiveEffects).GetMethod("EnchantmentSources", BindingFlags.Static | BindingFlags.NonPublic)!;
            var defs = ((IEnumerable<TraitDef>)enchantSources.Invoke(null, new object[] { p.pawn })!).ToList();
            Check.Equal(true, defs.Contains(advTrait), "advanced custom class trait is included in EnchantmentSources for modExtensions");
        }
        finally
        {
            ClassProgressionFeature.Enabled = prevEnabled;
            list.Remove(advClass);
            invalidate.Invoke(null, null);
        }
    }
}
