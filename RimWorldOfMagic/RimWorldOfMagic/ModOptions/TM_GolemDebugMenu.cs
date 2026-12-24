using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.ModOptions
{
    // Dev-mode menu for golem tests (Debug actions menu, "RWoM" category): materials, golems, buildings, items, upgrades.
    // Test scripts open entries by their path of labels: keep the labels, and add new entries instead of renaming.
    public static class TM_GolemDebugMenu
    {
        [DebugAction("RWoM", "Golem test menu", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static List<DebugActionNode> GolemTestMenu()
        {
            return new List<DebugActionNode>
            {
                Menu("Spawn materials", () => new List<DebugActionNode>
                {
                    Menu("Golems", () => Named(TM_GolemDebugContent.GolemStations().Where(TM_GolemDebugContent.HasCost),
                        TM_GolemDebugContent.GolemLabel, MaterialsNode)),
                    Menu("Golem buildings", () => Named(TM_GolemDebugContent.OtherBuildings().Where(TM_GolemDebugContent.HasCost), LabelOf, MaterialsNode)),
                    Menu("Golem items", () => Named(TM_GolemDebugContent.Items().Where(TM_GolemDebugContent.HasCost), LabelOf, MaterialsNode)),
                    Menu("Upgrades and bills", () => Named(TM_GolemDebugContent.GolemStations(), TM_GolemDebugContent.GolemLabel,
                        (label, d) => Menu(label, () => BillNodes(d)))),
                }),
                Menu("Spawn golem", () => Named(TM_GolemDebugContent.GolemStations(), TM_GolemDebugContent.GolemLabel,
                    (label, d) => PerStuff(label, d, TM_GolemDebugContent.StuffsFor, (l, stuff) => Menu(l, () => GolemNodes(d, stuff))))),
                Menu("Spawn building", () => new List<DebugActionNode>
                {
                    Menu("Golem workstations", () => Named(TM_GolemDebugContent.GolemStations(), LabelOf, BuildingNode)),
                    Menu("Other golem buildings", () => Named(TM_GolemDebugContent.OtherBuildings(), LabelOf, BuildingNode)),
                }),
                Menu("Spawn item", () => Named(TM_GolemDebugContent.Items(), LabelOf, ItemNode)),
                Menu("Tools", () => new List<DebugActionNode>
                {
                    Tool("Upgrade golem", OpenUpgrades),
                    Tool("Fill golem energy", FillEnergy),
                    new DebugActionNode("Finish golem research", DebugActionType.Action, () => Safe("research", FinishResearch)),
                }),
            };
        }

        // Tree building

        private static DebugActionNode Menu(string label, Func<IEnumerable<DebugActionNode>> children)
        {
            return new DebugActionNode(label)
            {
                childGetter = () =>
                {
                    var list = new List<DebugActionNode>();
                    Safe("list " + label, () => list.AddRange(children()));
                    if (list.Count == 0)
                    {
                        list.Add(new DebugActionNode("(nothing here)", DebugActionType.Action, () => { }));
                    }
                    return list;
                }
            };
        }

        private static string LabelOf(Def def) => def.LabelCap.ToString();

        // One node per def. The game finds a node by its path of labels, so defs with the same label also show their defName.
        private static IEnumerable<DebugActionNode> Named<T>(IEnumerable<T> defs, Func<T, string> label, Func<string, T, DebugActionNode> node) where T : Def
        {
            foreach (IGrouping<string, T> group in defs.GroupBy(d => label(d).Replace('\\', '/')).ToList())
            {
                bool shared = group.Count() > 1;
                foreach (T def in group)
                {
                    yield return node(shared ? group.Key + " [" + def.defName + "]" : group.Key, def);
                }
            }
        }

        private static DebugActionNode Tool(string label, Action<Map, IntVec3> action)
        {
            return new DebugActionNode(label, DebugActionType.ToolMap, () =>
            {
                Map map = Find.CurrentMap;
                IntVec3 c = UI.MouseCell();
                if (map != null && c.InBounds(map))
                {
                    Safe(label, () => action(map, c));
                }
            });
        }

        // One node, or a submenu with one node per stuff
        private static DebugActionNode PerStuff(string label, ThingDef def, Func<ThingDef, List<ThingDef>> stuffs, Func<string, ThingDef, DebugActionNode> node)
        {
            return def.MadeFromStuff
                ? Menu(label, () => Named(stuffs(def), LabelOf, node))
                : node(label, null);
        }

        private static void Safe(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("dev-menu-" + what, "Golem test menu failed: " + what + ".", e);
                Messages.Message("Golem test menu failed: " + what + ". See the log.", MessageTypeDefOf.RejectInput, false);
            }
        }

        // Materials

        private static DebugActionNode MaterialsNode(string label, ThingDef def)
        {
            if (TM_GolemDebugContent.FromArchitect(def))
            {
                return PerStuff(label, def, TM_GolemDebugContent.StuffsFor,
                    (l, stuff) => CostTool(l, cost => TM_GolemDebugContent.AddBuildCost(cost, def, stuff)));
            }
            List<RecipeDef> recipes = TM_GolemDebugContent.RecipesMaking(def);
            return recipes.Count == 1
                ? RecipeNode(label, def, recipes[0])
                : Menu(label, () => Named(recipes, LabelOf, (l, r) => RecipeNode(l, def, r)));
        }

        private static DebugActionNode RecipeNode(string label, ThingDef product, RecipeDef recipe)
        {
            if (!recipe.productHasIngredientStuff)
            {
                return CostTool(label, cost => TM_GolemDebugContent.AddRecipeCost(cost, recipe, null, 1));
            }
            return PerStuff(label, product,
                d => TM_GolemDebugContent.StuffsFor(d).Where(s => recipe.ingredients[0].filter.Allows(s)).ToList(),
                (l, stuff) => CostTool(l, cost => TM_GolemDebugContent.AddRecipeCost(cost, recipe, stuff, 1)));
        }

        private static IEnumerable<DebugActionNode> BillNodes(ThingDef station)
        {
            List<TM_GolemUpgradeDef> upgrades = TM_GolemDebugContent.UpgradesOf(station);
            List<TM_GolemUpgradeDef> priced = upgrades.Where(u => TM_GolemDebugContent.HasIngredients(u.recipe)).ToList();
            if (priced.Count > 0)
            {
                yield return CostTool("All upgrades, every level", cost =>
                {
                    foreach (TM_GolemUpgradeDef u in priced)
                    {
                        TM_GolemDebugContent.AddRecipeCost(cost, u.recipe, null, u.maxLevel);
                    }
                });
            }
            foreach (DebugActionNode n in Named(TM_GolemDebugContent.BillsOf(station), LabelOf, (label, r) => BillNode(label, r, 1)))
            {
                yield return n;
            }
            foreach (DebugActionNode n in Named(priced.Where(u => u.maxLevel > 1), u => LabelOf(u.recipe) + ", every level", (label, u) => BillNode(label, u.recipe, u.maxLevel)))
            {
                yield return n;
            }
        }

        private static DebugActionNode BillNode(string label, RecipeDef recipe, int times)
        {
            return CostTool(label, cost => TM_GolemDebugContent.AddRecipeCost(cost, recipe, null, times));
        }

        private static DebugActionNode CostTool(string label, Action<Dictionary<ThingDef, int>> fill)
        {
            return Tool(label, (map, c) =>
            {
                var cost = new Dictionary<ThingDef, int>();
                fill(cost);
                TM_GolemDebugSpawner.Drop(cost, map, c);
            });
        }

        // Golems, buildings, items

        private static IEnumerable<DebugActionNode> GolemNodes(ThingDef station, ThingDef stuff)
        {
            yield return GolemNode("Dormant", station, stuff, false, false);
            yield return GolemNode("Dormant, all upgrades", station, stuff, true, false);
            yield return GolemNode("Awake", station, stuff, false, true);
            yield return GolemNode("Awake, all upgrades", station, stuff, true, true);
        }

        private static DebugActionNode GolemNode(string label, ThingDef station, ThingDef stuff, bool upgraded, bool awake)
        {
            return Tool(label, (map, c) =>
            {
                if (TM_GolemDebugSpawner.Golem(station, stuff, map, c, upgraded, awake) != null && awake)
                {
                    Messages.Message("The golem wakes a few seconds after you unpause.", MessageTypeDefOf.NeutralEvent, false);
                }
            });
        }

        private static DebugActionNode BuildingNode(string label, ThingDef def)
        {
            return PerStuff(label, def, TM_GolemDebugContent.StuffsFor,
                (l, stuff) => Tool(l, (map, c) => TM_GolemDebugSpawner.Building(def, stuff, map, c)));
        }

        private static DebugActionNode ItemNode(string label, ThingDef def)
        {
            if (def.MadeFromStuff || def.stackLimit <= 1)
            {
                return PerStuff(label, def, TM_GolemDebugContent.StuffsFor,
                    (l, stuff) => Tool(l, (map, c) => TM_GolemDebugSpawner.Drop(def, stuff, 1, map, c)));
            }
            return Menu(label, () => new List<DebugActionNode>
            {
                Tool("One", (map, c) => TM_GolemDebugSpawner.Drop(def, null, 1, map, c)),
                Tool("Full stack", (map, c) => TM_GolemDebugSpawner.Drop(def, null, def.stackLimit, map, c)),
            });
        }

        // Tools

        private static Building_TMGolemBase StationAt(Map map, IntVec3 c) => c.GetThingList(map).OfType<Building_TMGolemBase>().FirstOrDefault();

        private static CompGolem AwakeGolemAt(Map map, IntVec3 c)
        {
            return c.GetThingList(map).OfType<TMPawnGolem>().Select(p => p.TryGetComp<CompGolem>()).FirstOrDefault(g => g != null);
        }

        private static void FillEnergy(Map map, IntVec3 c)
        {
            CompGolemEnergyHandler store = StationAt(map, c)?.Energy;
            Need_GolemEnergy need = AwakeGolemAt(map, c)?.Energy;
            if (store == null && need == null)
            {
                Messages.Message("Click a golem or its workstation.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            store?.SetEnergy(store.StoredEnergyMax);
            if (need != null)
            {
                need.CurLevel = need.MaxLevel;
            }
        }

        private static void FinishResearch()
        {
            int done = 0;
            foreach (ResearchProjectDef p in TM_GolemDebugContent.Research())
            {
                if (!p.IsFinished)
                {
                    Find.ResearchManager.FinishProject(p, false, null, false);
                    done++;
                }
            }
            Messages.Message("Golem research finished (" + done + " projects).", MessageTypeDefOf.PositiveEvent, false);
        }

        private static void OpenUpgrades(Map map, IntVec3 c)
        {
            Building_TMGolemBase station = StationAt(map, c);
            if (station != null)
            {
                // no golem inside yet: the game has been paused since it was built
                station.Initialize();
                ShowUpgrades(station);
                return;
            }
            CompGolem golem = AwakeGolemAt(map, c);
            if (golem == null)
            {
                Messages.Message("Click a golem or its workstation.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            golem.despawnNow = true;
            Messages.Message("Only a resting golem can be upgraded. Unpause, let it settle, then click it again.", MessageTypeDefOf.NeutralEvent, false);
        }

        private static void ShowUpgrades(Building_TMGolemBase station)
        {
            Pawn golem = station.GolemPawn;
            if (golem == null || !station.Spawned)
            {
                return;
            }
            var options = new List<DebugMenuOption> { Option(station, "All upgrades", () => TM_GolemDebugSpawner.UpgradeAll(station)) };
            foreach (TM_GolemUpgrade u in station.Upgrades)
            {
                RecipeDef recipe = u.golemUpgradeDef.recipe;
                if (recipe != null && u.golemUpgradeDef.maxLevel > 0 && station.CanUpgrade(recipe))
                {
                    options.Add(Option(station, "Upgrade: " + recipe.LabelCap + " (" + u.currentLevel + "/" + u.golemUpgradeDef.maxLevel + ")",
                        () => TM_GolemDebugSpawner.Upgrade(station, recipe)));
                }
            }
            foreach (RecipeDef recipe in station.def.AllRecipes)
            {
                AddBillOption(options, station, golem, recipe);
            }
            CompGolemEnchant enchant = station.GetComp<CompGolemEnchant>();
            if (enchant != null)
            {
                foreach (ThingDef gem in TM_GolemDebugContent.Items().Where(CompGolemEnchant.IsGem))
                {
                    options.Add(Option(station, "Gem: " + gem.LabelCap, () => enchant.Apply(gem, golem)));
                }
            }
            Find.WindowStack.Add(new Dialog_DebugOptionListLister(options, golem.LabelShortCap));
        }

        // Runes, energy core, sphere element
        private static void AddBillOption(List<DebugMenuOption> options, Building_TMGolemBase station, Pawn golem, RecipeDef recipe)
        {
            var rune = recipe.GetModExtension<GolemRuneExtension>();
            if (rune != null)
            {
                BodyPartRecord part = Recipe_GolemRuneStation.TargetPart(golem, recipe);
                if (part != null && (rune.scour || rune.hediff != null))
                {
                    options.Add(Option(station, "Rune: " + recipe.LabelCap + " (" + part.Label + ")", () =>
                    {
                        if (rune.scour)
                        {
                            GolemRuneUtil.Scour(golem, part);
                        }
                        else
                        {
                            GolemRuneUtil.AddRune(golem, part, rune.hediff, null);
                        }
                    }));
                }
                return;
            }
            string element = recipe.GetModExtension<SphereAttuneExtension>()?.element;
            CompSphereElement sphere = station.GetComp<CompSphereElement>();
            if (element != null && sphere != null)
            {
                options.Add(Option(station, "Element: " + recipe.LabelCap, () => sphere.SetElement(element)));
                return;
            }
            CompGolemEnergyCore core = station.GetComp<CompGolemEnergyCore>();
            if (recipe.defName == GolemEnergyCore.InstallRecipeDefName && core != null && !core.installed)
            {
                options.Add(Option(station, "Energy core", () => core.installed = true));
            }
        }

        // Applies it and opens the list again with the new levels
        private static DebugMenuOption Option(Building_TMGolemBase station, string label, Action action)
        {
            return new DebugMenuOption(label, DebugMenuOptionMode.Action, () => Safe(label, () =>
            {
                action();
                ShowUpgrades(station);
            }));
        }
    }
}
