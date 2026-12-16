using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
using RimWorld;
using TorannMagic;
using Verse;
namespace RWoM.RegressionTests;
internal static class JewelryIntegrationTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("Jewelry.LegacyBillFilterMigration", f =>
        {
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
            var extensionType=asm.GetType("TorannMagic.Integrations.JewelryRecipeExtension",true)!;
            var adapter=asm.GetType("TorannMagic.Integrations.JewelryBillMigration",true)!;
            var migrate=adapter.GetMethod("Migrate",BindingFlags.Static|BindingFlags.NonPublic)!;
            var prior=DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
            try
            {
                var jade=DefDatabase<ThingDef>.GetNamedSilentFail("Jade")??Material("Jade");
                if(!prior.Contains(jade))DefDatabase<ThingDef>.Add(jade);
                var diamond=Material("Diamond");
                var recipe=new RecipeDef { modExtensions=new(){(DefModExtension)Activator.CreateInstance(extensionType)!} };
                var bill=(Bill_ProductionWithUft)RuntimeHelpers.GetUninitializedObject(typeof(Bill_ProductionWithUft));
                bill.recipe=recipe;bill.ingredientFilter=new ThingFilter();
                migrate.Invoke(null,new object[]{bill,false});
                Check.Equal(true,bill.ingredientFilter.Allows(jade),"old fixed jade remains usable");
                Check.Equal(false,bill.ingredientFilter.Allows(diamond),"migration does not spend newly allowed gems without player choice");
                bill.ingredientFilter.SetAllow(jade,false);
                migrate.Invoke(null,new object[]{bill,true});
                Check.Equal(false,bill.ingredientFilter.Allows(jade),"current saved filter choice preserved");
                recipe.modExtensions=null;
                migrate.Invoke(null,new object[]{bill,false});
                Check.Equal(false,bill.ingredientFilter.Allows(jade),"unrelated recipe untouched");
            }
            finally { DefDatabase<ThingDef>.Clear();foreach(var def in prior)DefDatabase<ThingDef>.Add(def); }
        });
        yield return new("Jewelry.NativeRecipePatchScopeAndCounts", f =>
        {
            var document=new XmlDocument();document.LoadXml("<Defs/>");
            foreach(string path in Directory.GetFiles(Path.Combine(f.Repository,"v1.7/Defs"),"*.xml",SearchOption.AllDirectories))
            {
                var source=new XmlDocument();source.Load(path);
                foreach(XmlNode node in source.SelectNodes("/Defs/RecipeDef | /Defs/TorannMagic.MagicRecipeDef")!)document.DocumentElement!.AppendChild(document.ImportNode(node,true));
            }
            foreach(string name in new[]{"Diamond","Ruby","Sapphire"})
            {
                var d=new XmlDocument();d.LoadXml("<ThingDef><defName>"+name+"</defName><modExtensions><li Class='UnrelatedExtension'/></modExtensions></ThingDef>");
                document.DocumentElement!.AppendChild(document.ImportNode(d.DocumentElement!,true));
            }
            var unrelated=new XmlDocument();unrelated.LoadXml("<RecipeDef><defName>OtherMod_Jade</defName><ingredients><li><filter><thingDefs><li>Jade</li></thingDefs></filter><count>7</count></li></ingredients></RecipeDef>");
            document.DocumentElement!.AppendChild(document.ImportNode(unrelated.DocumentElement!,true));
            var counts=document.SelectNodes("/Defs/*/ingredients/li/count")!.Cast<XmlNode>().Select(x=>x.OuterXml).ToArray();
            var patch=new XmlDocument();patch.Load(Path.Combine(f.Repository,"TorannMagic.Integrations/v1.7/JewelryCompat/Patches/RWoM_Jewelry.xml"));
            foreach(XmlNode node in patch.SelectNodes("/Patch/Operation")!)Check.Equal(true,DirectXmlToObject.ObjectFromXml<PatchOperation>(node,false).Apply(document),"real XML patch applies");
            Check.Equal(44,document.SelectNodes("/Defs/*/ingredients/li/filter/thingDefs[li='Jade' and li='Diamond' and li='Ruby' and li='Sapphire']")!.Count,"all explicit RWoM jade recipes extended");
            Check.Equal(44,document.SelectNodes("/Defs/*/fixedIngredientFilter/thingDefs[li='Jade' and li='Diamond' and li='Ruby' and li='Sapphire']")!.Count,"recipe-wide filters preserve jade and admit alternatives");
            Check.Equal(44,document.SelectNodes("/Defs/*/modExtensions/li[@Class='TorannMagic.Integrations.JewelryRecipeExtension']")!.Count,"migration limited to explicit recipe set");
            Check.Equal(string.Join('|',counts),string.Join('|',document.SelectNodes("/Defs/*/ingredients/li/count")!.Cast<XmlNode>().Select(x=>x.OuterXml)),"every ingredient amount unchanged");
            Check.Equal(1,document.SelectNodes("/Defs/RecipeDef[defName='OtherMod_Jade']/ingredients/li/filter/thingDefs/li")!.Count,"other mod untouched");
            Check.Equal(3,document.SelectNodes("/Defs/ThingDef/modExtensions/li[@Class='UnrelatedExtension']")!.Count,"existing extensions preserved");
            Check.Equal(3,document.SelectNodes("/Defs/ThingDef/modExtensions/li[@Class='TorannMagic.TM_CircleMaterialExtension']/jadeSpellSuccess[text()='true']")!.Count,"three material flags supplied");
        });
        yield return new("Jewelry.CircleMaterialParity", f =>
        {
            var extensionType=typeof(TMAbilityDef).Assembly.GetType("TorannMagic.TM_CircleMaterialExtension",true)!;
            var previous=DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
            try
            {
                var jade=DefDatabase<ThingDef>.GetNamedSilentFail("Jade")??Material("Jade");
                var uranium=DefDatabase<ThingDef>.GetNamedSilentFail("Uranium")??Material("Uranium");
                if(!previous.Contains(jade))DefDatabase<ThingDef>.Add(jade);
                if(!previous.Contains(uranium))DefDatabase<ThingDef>.Add(uranium);
                foreach(string name in new[]{"Silver","Gold"})if(DefDatabase<ThingDef>.GetNamedSilentFail(name)==null)DefDatabase<ThingDef>.Add(Material(name));
                var stuff=typeof(Thing).GetField("stuffInt",BindingFlags.Instance|BindingFlags.NonPublic)!;
                foreach(var type in new[]{typeof(Building_TMMagicCircleBase),typeof(Building_TMSmallMagicCircle),typeof(Building_TMMagicCircle)})
                {
                    var circle=(Building_TMMagicCircleBase)RuntimeHelpers.GetUninitializedObject(type);
                    stuff.SetValue(circle,jade);float expected=circle.SpellSuccessModifier;
                    foreach(string name in new[]{"Diamond","Ruby","Sapphire"})
                    {
                        var gem=Material(name);stuff.SetValue(circle,gem);
                        Check.Equal(0f,circle.SpellSuccessModifier,"same name alone does not grant bonus without integration");
                        var extension=(DefModExtension)Activator.CreateInstance(extensionType)!;
                        extensionType.GetField("jadeSpellSuccess")!.SetValue(extension,true);gem.modExtensions=new(){extension};
                        Check.Equal(expected,circle.SpellSuccessModifier,type.Name+" keeps jade bonus for "+name);
                        Check.Equal(0f,circle.MaterialCostModifier,"gem does not gain a metal material-cost bonus");
                    }
                }
            }
            finally{DefDatabase<ThingDef>.Clear();foreach(var def in previous)DefDatabase<ThingDef>.Add(def);}
        });
        yield return new("Jewelry.ImpliedArcaneProstheticsGemAlternativesAndLegacyBillMigration", f =>
        {
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
            var extensionType=asm.GetType("TorannMagic.Integrations.JewelryRecipeExtension",true)!;
            var adapter=asm.GetType("TorannMagic.Integrations.JewelryBillMigration",true)!;
            var applyAll=adapter.GetMethod("ApplyImpliedArcaneProstheticRecipes",BindingFlags.Static|BindingFlags.NonPublic)!;
            var migrate=adapter.GetMethod("Migrate",BindingFlags.Static|BindingFlags.NonPublic)!;
            var scopedNames=(string[])adapter.GetField("ImpliedArcaneProstheticRecipeNames",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;

            var implantsXml=new XmlDocument();
            implantsXml.Load(Path.Combine(f.Repository,"v1.7/Defs/ThingDefs/Items_MagicalImplants.xml"));
            var xmlJadeImplants=implantsXml.SelectNodes("/Defs/ThingDef[recipeMaker and costList/Jade]")!
                .Cast<XmlNode>()
                .Select(n => (DefName: n.SelectSingleNode("defName")!.InnerText, Costs: n.SelectNodes("costList/*")!.Cast<XmlNode>().Select(c => (c.Name, int.Parse(c.InnerText))).ToArray()))
                .ToArray();
            Check.Equal(12, xmlJadeImplants.Length, "Items_MagicalImplants.xml has 12 Jade-consuming craftable arcane prosthetics/implanters");
            Check.Equal(
                string.Join(",", xmlJadeImplants.Select(x => "Make_" + x.DefName).OrderBy(x => x)),
                string.Join(",", scopedNames.OrderBy(x => x)),
                "ImpliedArcaneProstheticRecipeNames matches all Jade-consuming items in Items_MagicalImplants.xml 1:1");

            var prevThings=DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
            var prevRecipes=DefDatabase<RecipeDef>.AllDefsListForReading.ToArray();
            try
            {
                var matCache=new Dictionary<string,ThingDef>();
                ThingDef EnsureMat(string n)
                {
                    if(matCache.TryGetValue(n, out var existing)) return existing;
                    var td=DefDatabase<ThingDef>.GetNamedSilentFail(n)??Material(n);
                    if(!DefDatabase<ThingDef>.AllDefsListForReading.Contains(td)) DefDatabase<ThingDef>.Add(td);
                    matCache[n]=td;
                    return td;
                }
                var jade=EnsureMat("Jade");
                var diamond=EnsureMat("Diamond");
                var ruby=EnsureMat("Ruby");
                var sapphire=EnsureMat("Sapphire");

                var createdRecipes=new List<(RecipeDef Recipe, int ExpectedJadeCount)>();
                foreach(var item in xmlJadeImplants)
                {
                    var r=new RecipeDef
                    {
                        defName="Make_"+item.DefName,
                        ingredients=new List<IngredientCount>(),
                        fixedIngredientFilter=new ThingFilter(),
                        defaultIngredientFilter=new ThingFilter()
                    };
                    int jadeCount=0;
                    foreach(var (matName, cnt) in item.Costs)
                    {
                        var ic=new IngredientCount();
                        ic.SetBaseCount(cnt);
                        ic.filter.SetAllow(EnsureMat(matName), true);
                        r.ingredients.Add(ic);
                        if(matName=="Jade") jadeCount=cnt;
                    }
                    DefDatabase<RecipeDef>.Add(r);
                    createdRecipes.Add((r, jadeCount));
                }

                // Unrelated mod implied recipe using Jade must stay untouched
                var otherRecipe=new RecipeDef
                {
                    defName="Make_OtherMod_JadeBionic",
                    ingredients=new List<IngredientCount>(),
                    fixedIngredientFilter=new ThingFilter(),
                    defaultIngredientFilter=new ThingFilter()
                };
                var otherIc=new IngredientCount();otherIc.SetBaseCount(12);otherIc.filter.SetAllow(jade, true);
                otherRecipe.ingredients.Add(otherIc);
                DefDatabase<RecipeDef>.Add(otherRecipe);

                int patchedCount=(int)applyAll.Invoke(null, null)!;
                Check.Equal(12, patchedCount, "All 12 implied Arcane Prosthetic recipes extended with Jewelry gems");
                Check.Equal(1, otherIc.filter.AllowedDefCount, "Unrelated implied Jade recipe untouched");

                foreach(var (r, expectedJade) in createdRecipes)
                {
                    Check.Equal(true, r.modExtensions!=null && r.modExtensions.Any(e => e.GetType()==extensionType), r.defName+" marked with JewelryRecipeExtension");
                    var jadeSlot=r.ingredients.Single(ic => ic.filter.Allows(jade));
                    Check.Equal((float)expectedJade, jadeSlot.GetBaseCount(), r.defName+" preserves exact 1:1 gem/jade quantity");
                    Check.Equal(4, jadeSlot.filter.AllowedDefCount, r.defName+" allows Jade + 3 Jewelry gems in gem slot");
                    foreach(var g in new[]{jade, diamond, ruby, sapphire})
                    {
                        Check.Equal(true, jadeSlot.filter.Allows(g), r.defName+" slot allows "+g.defName);
                        Check.Equal(true, r.fixedIngredientFilter.Allows(g), r.defName+" fixedIngredientFilter allows "+g.defName);
                        Check.Equal(true, r.defaultIngredientFilter.Allows(g), r.defName+" defaultIngredientFilter allows "+g.defName);
                    }
                    foreach(var nonJadeSlot in r.ingredients.Where(ic => ic != jadeSlot))
                        Check.Equal(true, nonJadeSlot.IsFixedIngredient, r.defName+" non-gem ingredients remain fixed");

                    // New bill allows fixed ingredients + all 4 gems by default, and respects player filter toggles
                    var newBill=(Bill_ProductionWithUft)RuntimeHelpers.GetUninitializedObject(typeof(Bill_ProductionWithUft));
                    newBill.recipe=r;
                    newBill.ingredientFilter=new ThingFilter();
                    newBill.ingredientFilter.CopyAllowancesFrom(r.defaultIngredientFilter);
                    Check.Equal(true, newBill.IsFixedOrAllowedIngredient(ruby) && newBill.IsFixedOrAllowedIngredient(sapphire) && newBill.IsFixedOrAllowedIngredient(diamond),
                        r.defName+" newly created bill admits Ruby, Sapphire, and Diamond");
                    newBill.ingredientFilter.SetAllow(jade, false);
                    Check.Equal(false, newBill.IsFixedOrAllowedIngredient(jade), r.defName+" bill respects disabling Jade to spend gems");

                    // Legacy pre-update bill (empty ingredientFilter) restores Jade without auto-spending gems
                    var legacyBill=(Bill_ProductionWithUft)RuntimeHelpers.GetUninitializedObject(typeof(Bill_ProductionWithUft));
                    legacyBill.recipe=r;
                    legacyBill.ingredientFilter=new ThingFilter();
                    migrate.Invoke(null, new object[]{legacyBill, false});
                    Check.Equal(true, legacyBill.IsFixedOrAllowedIngredient(jade), r.defName+" legacy bill keeps Jade working");
                    Check.Equal(false, legacyBill.IsFixedOrAllowedIngredient(diamond), r.defName+" legacy bill keeps gems opt-in");
                }
            }
            finally
            {
                DefDatabase<RecipeDef>.Clear();foreach(var r in prevRecipes)DefDatabase<RecipeDef>.Add(r);
                DefDatabase<ThingDef>.Clear();foreach(var d in prevThings)DefDatabase<ThingDef>.Add(d);
            }
        });
    }
    static ThingDef Material(string name){var def=(ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));def.defName=name;def.virtualDefs=new();return def;}
}


