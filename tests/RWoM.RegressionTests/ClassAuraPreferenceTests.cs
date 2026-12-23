using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using TorannMagic.ClassProgression;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class ClassAuraPreferenceTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("ClassAuraPreference.MulticlassSwitchAndHide", MulticlassSwitchAndHide);
        yield return new("ClassAuraPreference.AutoArcanistPriorityFix", AutoArcanistPriorityFix);
        yield return new("ClassAuraPreference.RejectsUnownedAuraAndLocalizationParity", RejectsUnownedAuraAndLocalizationParity);
    }

    private static (Pawn pawn, CompClassProgression comp) MakeMulticlassPawn(params string[] classIds)
    {
        var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        var compsField = typeof(ThingWithComps).GetField("comps", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var comp = new CompClassProgression();
        comp.parent = pawn;
        var state = new ClassProgressionState(Vocation.Mage);
        foreach (string id in classIds)
        {
            state.TryAddFoundation(id, DisciplineDomain.Magic);
        }
        typeof(CompClassProgression).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(comp, state);
        compsField.SetValue(pawn, new List<ThingComp> { comp });
        return (pawn, comp);
    }

    private static void MulticlassSwitchAndHide(RuntimeFixture f)
    {
        var (pawn, comp) = MakeMulticlassPawn("rwom.arcanist", "rwom.brightmage");
        Check.Equal(true, ClassAuraPreference.HasSelectorFor(pawn), "Multiclass pawn has aura selector");
        var opts = ClassAuraPreference.GetAvailableOptions(pawn);
        Check.Equal(2, opts.Count, "Two aura options available (Arcanist + Brightmage)");

        // Switch to Brightmage (Holy = gold)
        Check.Equal(true, ClassAuraPreference.SetSelected(pawn, "rwom.brightmage"), "Can select owned Brightmage aura");
        Check.Equal(true, ClassAuraPreference.TryResolveSelectedSchool(pawn, out var brightSchool) && brightSchool == TM_VisualSchool.Holy,
            "Selected Brightmage resolves to Holy school");
        Check.Equal(true, ClassAuraRenderer.TryResolveColor(pawn, out Color brightCol) && brightCol.r > 0.9f && brightCol.g > 0.9f,
            "Selected Brightmage ring color is gold");

        // Switch to Arcanist (Arcane = purple)
        Check.Equal(true, ClassAuraPreference.SetSelected(pawn, "rwom.arcanist"), "Can select owned Arcanist aura");
        Check.Equal(true, ClassAuraPreference.TryResolveSelectedSchool(pawn, out var arcSchool) && arcSchool == TM_VisualSchool.Arcane,
            "Selected Arcanist resolves to Arcane school");
        Check.Equal(true, ClassAuraRenderer.TryResolveColor(pawn, out Color arcCol) && arcCol.b > 0.9f && arcCol.r > 0.5f && arcCol.g < 0.5f,
            "Selected Arcanist ring color is purple");

        // Hide aura
        Check.Equal(true, ClassAuraPreference.SetSelected(pawn, ClassAuraPreference.ModeNone), "Can hide aura");
        Check.Equal(true, ClassAuraPreference.IsHidden(pawn), "IsHidden true when set to __none__");
        Check.Equal(false, ClassAuraRenderer.TryResolveColor(pawn, out _), "Hidden aura returns no ring color");

        // Reset to Auto
        Check.Equal(true, ClassAuraPreference.SetSelected(pawn, ClassAuraPreference.ModeAuto), "Can reset to Auto");
        Check.Equal(false, ClassAuraPreference.IsHidden(pawn), "IsHidden false in Auto mode");
        Check.Equal(ClassAuraPreference.ModeAuto, ClassAuraPreference.GetSelected(pawn), "Auto mode clears stored field");
    }

    private static void AutoArcanistPriorityFix(RuntimeFixture f)
    {
        var (pawn, _) = MakeMulticlassPawn("rwom.arcanist", "rwom.brightmage");
        Check.Equal(TM_VisualSchool.Arcane, TM_SchoolVisualProfile.ClassifyPawnSchool(pawn),
            "Auto mode no longer skips rwom.arcanist in favor of Brightmage");
    }

    private static void RejectsUnownedAuraAndLocalizationParity(RuntimeFixture f)
    {
        var (pawn, comp) = MakeMulticlassPawn("rwom.arcanist");
        Check.Equal(false, ClassAuraPreference.SetSelected(pawn, "rwom.necromancer"), "Cannot select unowned class aura");
        Check.Equal(ClassAuraPreference.ModeAuto, ClassAuraPreference.GetSelected(pawn), "Rejected selection does not mutate stored value");

        string[] langs = ["English", "Russian", "ChineseSimplified", "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish", "Ukrainian"];
        string[] expectedKeys = ["TM_AuraSelector_Header", "TM_AuraSelector_Auto", "TM_AuraSelector_Hidden"];
        foreach (string lang in langs)
        {
            string file = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_AuraSelector.xml");
            Check.Equal(true, File.Exists(file), $"Missing {lang} TM_AuraSelector.xml");
            var doc = XDocument.Load(file).Root!;
            foreach (string key in expectedKeys)
                Check.Equal(true, !string.IsNullOrWhiteSpace(doc.Element(key)?.Value), $"Missing/empty {key} in {lang}");
        }
    }
}
