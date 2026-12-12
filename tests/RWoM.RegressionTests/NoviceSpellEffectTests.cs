using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class NoviceSpellEffectTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<TestCase> Cases()
    {
        yield return Isolated("NoviceSpellEffects.ArcaneBoltEfficiencyUsesShippedCoefficient", f =>
        {
            LoadBaseDefinitions(f);
            var p = PawnWithComps(true, false);
            var def = TorannMagicDefOf.TM_ArcaneBolt;
            ApplyShippedFields(f, def, "manaCost", "efficiencyReductionPercent");
            var skill = p.magic.MagicData.GetSkill_Efficiency(def);
            skill.level = 0;
            Near(.25f, p.magic.ActualManaCost(def), "rank zero pays the shipped base cost");
            skill.level = 3;
            Near(.175f, p.magic.ActualManaCost(def), "three efficiency ranks reduce Arcane Bolt cost by 30 percent");
        });
        foreach (string name in new[] { "TM_MageLight", "TM_Cooler" })
            yield return Isolated("NoviceSpellEffects.SustainedEfficiency." + name, f =>
            {
                LoadBaseDefinitions(f);
                var p = PawnWithComps(true, false);
                var def = (TMAbilityDef)typeof(TorannMagicDefOf).GetField(name)!.GetValue(null)!;
                ApplyShippedFields(f, def, "upkeepEnergyCost", "upkeepRegenCost", "upkeepEfficiencyPercent");
                var method = typeof(CompAbilityUserMagic).GetMethod("SustainedUpkeep", Flags);
                Check.NotNull(method, "sustained spells share an efficiency-aware upkeep calculation");
                var skill = p.magic.MagicData.GetSkill_Efficiency(def);
                skill.level = 0;
                var initial = ((float Energy, float Regen))method!.Invoke(p.magic, [def, true])!;
                Near(def.upkeepEnergyCost, initial.Energy, "rank zero retains max-mana upkeep");
                Near(def.upkeepRegenCost, initial.Regen, "rank zero retains regen upkeep");
                skill.level = 3;
                var ranked = ((float Energy, float Regen))method.Invoke(p.magic, [def, true])!;
                Near(def.upkeepEnergyCost * .7f, ranked.Energy, "three ranks reduce max-mana upkeep by 30 percent");
                Near(def.upkeepRegenCost * .7f, ranked.Regen, "three ranks reduce regen upkeep by 30 percent");
            });
        foreach (string name in new[] { "TM_MageLight", "TM_Cooler" })
            yield return Isolated("NoviceSpellEffects.SustainedVersatilityCooldown." + name, f =>
            {
                LoadBaseDefinitions(f);
                var p = PawnWithComps(true, false);
                var manaDef = TorannMagicDefOf.TM_Mana ?? new NeedDef { defName = "TM_Mana" };
                TorannMagicDefOf.TM_Mana = manaDef;
                var mana = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
                Set(mana, "pawn", p.pawn);
                mana.def = manaDef;
                p.pawn.needs.AllNeeds.Add(mana);
                var def = (TMAbilityDef)typeof(TorannMagicDefOf).GetField(name)!.GetValue(null)!;
                var ability = new MagicAbility(p.pawn, def);
                var property = typeof(MagicAbility).GetProperty("EffectiveCooldownMultiplier", Flags)!;
                Near(1f, (float)property.GetValue(ability)!, "rank zero keeps the native cooldown multiplier");
                p.magic.MagicData.GetSkill_Versatility(def).level = 3;
                Near(.7f, (float)property.GetValue(ability)!, "three versatility ranks reduce cooldown by 30 percent");
            });
        yield return Isolated("NoviceSpellEffects.CoolerPowerPersistsAndChangesHeat", f =>
        {
            using var graphics = new GraphicsBoundary();
            LoadBaseDefinitions(f);
            Current.Game ??= (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            var def = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            def.defName = "TM_Cooler";
            def.thingClass = typeof(Building_TMCooler);
            def.comps = [new CompProperties_HeatPusher { heatPerSecond = -25f, heatPushMinTemperature = -4f }];
            var cooler = (Building_TMCooler)ThingMaker.MakeThing(def);
            var method = typeof(Building_TMCooler).GetMethod("SetPowerLevel", Flags);
            Check.NotNull(method, "Cooler accepts the caster's power rank");
            method!.Invoke(cooler, [3]);
            Near(-40f, cooler.GetComp<CompHeatPusher>().Props.heatPerSecond, "three power ranks increase cooling by 60 percent");
            Check.Equal(3, typeof(Building_TMCooler).GetField("powerLevel", Flags)!.GetValue(cooler), "the applied rank is retained for save/load");
            var second = (Building_TMCooler)ThingMaker.MakeThing(def);
            typeof(Building_TMCooler).GetField("powerLevel", Flags)!.SetValue(second, 3);
            typeof(Building_TMCooler).GetMethod("ApplyPower", Flags)!.Invoke(second, null);
            Near(-40f, second.GetComp<CompHeatPusher>().Props.heatPerSecond, "spawn after load reapplies the retained rank without compounding");
            Near(-25f, def.GetCompProperties<CompProperties_HeatPusher>().heatPerSecond, "shared definition is never modified");
        });
        yield return Isolated("NoviceSpellEffects.ArcaneBoltPowerAndCapacity", f =>
        {
            LoadBaseDefinitions(f);
            var p = PawnWithComps(true, false);
            var def = TorannMagicDefOf.TM_ArcaneBolt;
            var projectile = typeof(MagicData).Assembly.GetType("TorannMagic.Projectile_ArcaneBolt")!;
            var damage = projectile.GetMethod("DamageMultiplier", Flags);
            var verb = typeof(MagicData).Assembly.GetType("TorannMagic.Verb_ArcaneBolt")!.GetMethod("CastCapacity", Flags);
            Check.NotNull(damage, "Arcane Bolt damage reads its own power skill");
            Check.NotNull(verb, "Arcane Bolt series length reads its own versatility skill");
            Near(1f, (float)damage!.Invoke(null, [p.magic])!, "rank zero damage multiplier");
            Check.Equal(1, verb!.Invoke(null, [p.magic])!, "rank zero cast capacity");
            p.magic.MagicData.GetSkill_Power(def).level = 3;
            p.magic.MagicData.GetSkill_Versatility(def).level = 3;
            Near(1.3f, (float)damage.Invoke(null, [p.magic])!, "three power ranks add 30 percent damage");
            Check.Equal(4, verb.Invoke(null, [p.magic])!, "three versatility ranks add three potential casts");
        });
        yield return Isolated("NoviceSpellEffects.MageLightPowerChangesGlow", f =>
        {
            LoadBaseDefinitions(f);
            var p = PawnWithComps(true, false);
            var method = typeof(HediffComp_MageLight).GetMethod("GlowRadius", Flags);
            Check.NotNull(method, "Magelight radius reads its power skill");
            Near(7f, (float)method!.Invoke(null, [p.magic])!, "rank zero keeps native glow radius");
            p.magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_MageLight).level = 3;
            Near(10f, (float)method.Invoke(null, [p.magic])!, "three power ranks add three cells of glow radius");
        });
    }

    internal static TestCase Isolated(string name, Action<RuntimeFixture> body)
        => new(name, f =>
        {
            var previous = Current.Game;
            var settings = TorannMagic.ModOptions.Settings.Instance;
            try { body(f); }
            finally
            {
                Current.Game = previous;
                TorannMagic.ModOptions.Settings.Instance = settings;
            }
        });

    private sealed class GraphicsBoundary : IDisposable
    {
        private readonly object harmony;
        private readonly string id = "rwom.novice.graphics." + Guid.NewGuid();

        public GraphicsBoundary()
        {
            harmony = Activator.CreateInstance(Assembly.Load("0Harmony").GetType("HarmonyLib.Harmony")!, id)!;
            var hookType = Assembly.Load("0Harmony").GetType("HarmonyLib.HarmonyMethod")!;
            var method = typeof(GraphicsBoundary).GetMethod(nameof(SuppressMaterial), BindingFlags.NonPublic | BindingFlags.Static)!;
            var hook = hookType.GetConstructor([typeof(MethodInfo)])!.Invoke([method]);
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,
                [typeof(MaterialPool).GetMethod("MatFrom", [typeof(string), typeof(bool)])!, hook, null, null, null]);
        }

        private static bool SuppressMaterial(ref Material __result)
        {
            __result = null!;
            return false;
        }

        public void Dispose() => harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [id]);
    }

    private static void Near(float expected, float actual, string message)
        => Check.Equal(true, Math.Abs(expected - actual) <= .0001f, $"{message}: expected {expected}, got {actual}");

    private static readonly Dictionary<string, Dictionary<string, XElement>> shippedAbilities = new(StringComparer.Ordinal);

    internal static void ApplyShippedFields(RuntimeFixture f, TMAbilityDef def, params string[] fields)
    {
        if (!shippedAbilities.TryGetValue(f.Repository, out var catalog))
        {
            catalog = new Dictionary<string, XElement>(StringComparer.Ordinal);
            foreach (string folder in new[] { "v1.7/Defs/AbilityDefs", "v1.7/Defs/CustomDefs" })
            foreach (string path in Directory.EnumerateFiles(Path.Combine(f.Repository, folder), "*.xml", SearchOption.AllDirectories))
            {
                var document = XDocument.Load(path);
                foreach (var element in document.Root!.Elements())
                {
                    string? name = element.Element("defName")?.Value;
                    if (name != null) catalog[name] = element;
                }
            }
            shippedAbilities[f.Repository] = catalog;
        }
        if (!catalog.TryGetValue(def.defName, out var node)) return;
        foreach (string name in fields)
        {
            var value = node.Element(name)?.Value;
            if (value != null) typeof(TMAbilityDef).GetField(name)!.SetValue(def, float.Parse(value, CultureInfo.InvariantCulture));
        }
    }
}
