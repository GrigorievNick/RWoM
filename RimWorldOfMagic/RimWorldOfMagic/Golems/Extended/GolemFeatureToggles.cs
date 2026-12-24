using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ModOptions;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Mod-setting switches for the extended golems and brands. Off = its bills and build menu entry are hidden
    // and queued bills don't start. Defs stay loaded, so existing golems, workstations and saves keep working.
    public static class GolemFeatureToggles
    {
        private static readonly Dictionary<RecipeDef, Func<bool>> recipes = new Dictionary<RecipeDef, Func<bool>>();
        private static readonly Dictionary<BuildableDef, Func<bool>> buildables = new Dictionary<BuildableDef, Func<bool>>();

        private static ExtendedSettings S => ExtendedSettings.Get;

        public static void Init()
        {
            // Specific recipes first: Workstation() below never overwrites them
            Recipe("TM_Crab_Carrier", () => S.crabHauler && S.crabCarapaces);
            Recipe("TM_Crab_WingRunes", () => S.crabHauler && S.crabCarapaces);
            Recipe("TM_Crab_ManaWell", () => S.crabHauler && S.crabCarapaces);
            Recipe("TM_Mana_Charging", () => S.manaSphere && S.chargingSphere);
            Recipe("TM_Mana_ChargeConversion", () => S.manaSphere && S.chargingSphere);
            Recipe("TM_Make_BoneGolem", () => S.boneGolem);
            Recipe("TM_WoodGolem_Axe", () => S.woodGolemAxe);
            Recipe("Make_TM_RuneplateArmor", () => S.runeplateSet);
            Recipe("Make_TM_RuneplateHelm", () => S.runeplateSet);
            Recipe("Make_TM_GildedRuneplateArmor", () => S.runeplateSet);
            Recipe("Make_TM_GildedRuneplateHelm", () => S.runeplateSet);
            Recipe("Make_SpellOf_BrandMelee", () => S.meleeBrand);
            Recipe("Make_SpellOf_BrandArcane", () => S.arcaneBrand);
            Recipe("TM_Make_GolemEnergyCore", () => S.energyCoreRecipe);

            Workstation("TM_GhostGolem_Workstation", () => S.ghostGolem);
            Workstation("TM_MagicSphere_Workstation", () => S.magicSphere);
            Workstation("TM_WardSphere_Workstation", () => S.wardSphere);
            Workstation("TM_ManaSphere_Workstation", () => S.manaSphere);
            Workstation("TM_CrabHauler_Workstation", () => S.crabHauler);
            Workstation("TM_BoneGolem_Workstation", () => S.boneGolem);

            Buildable("TM_ManaConcentrator", () => S.manaConcentrator);
        }

        public static bool Hidden(RecipeDef r) => r != null && recipes.TryGetValue(r, out Func<bool> on) && !on();

        public static bool Hidden(BuildableDef d) => d != null && buildables.TryGetValue(d, out Func<bool> on) && !on();

        private static void Recipe(string defName, Func<bool> on)
        {
            RecipeDef r = DefDatabase<RecipeDef>.GetNamedSilentFail(defName);
            if (r != null && !recipes.ContainsKey(r)) recipes[r] = on;
        }

        private static void Buildable(string defName, Func<bool> on)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (d != null) buildables[d] = on;
        }

        // The workstation's own build recipe and every bill made only at that workstation (upgrades, attunement)
        private static void Workstation(string defName, Func<bool> on)
        {
            ThingDef ws = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (ws == null) return;
            buildables[ws] = on;   // also keeps it out of scenario starting things
            Recipe("Make_" + defName, on);
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefsListForReading)
                if (r.recipeUsers != null && r.recipeUsers.Count > 0 && r.recipeUsers.All(u => u == ws) && !recipes.ContainsKey(r))
                    recipes[r] = on;
        }

        // Postfix on RecipeDef.AvailableNow: hides the bill in the add-bill menu
        public static void AvailableNow_Postfix(RecipeDef __instance, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (Hidden(__instance)) __result = false;
            }
            catch (Exception e) { GolemLog.ErrorOnce("toggles-recipe", "Feature switch check (bill list) failed.", e); }
        }

        // Postfix on Bill_Production.ShouldDoNow: a bill queued before the switch was turned off doesn't start
        public static void ShouldDoNow_Postfix(Bill_Production __instance, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (Hidden(__instance?.recipe) || GolemUpgradeGroup.NeedsMissingUpgrade(__instance)) __result = false;
            }
            catch (Exception e) { GolemLog.ErrorOnce("toggles-bill", "Feature switch check (bills) failed.", e); }
        }

        // Postfix on Designator_Build.Visible: hides the building in the architect menu
        public static void DesignatorVisible_Postfix(Designator_Build __instance, ref bool __result)
        {
            if (!__result) return;
            try
            {
                if (Hidden(__instance?.PlacingDef)) __result = false;
            }
            catch (Exception e) { GolemLog.ErrorOnce("toggles-build", "Feature switch check (build menu) failed.", e); }
        }

        // Melee / Arcane Brand switched off in the mod settings (other brands are never off)
        public static bool BrandOff(HediffDef d)
        {
            if (d == null) return false;
            if (d.defName == "TM_MeleeBrandHD") return !S.meleeBrand;
            if (d.defName == "TM_ArcaneBrandHD") return !S.arcaneBrand;
            return false;
        }

        // Postfix on ScenPart_StartingThing_Defined.PlayerStartingThings: no switched-off workstation in a scenario start
        public static void StartingThings_Postfix(ref IEnumerable<Thing> __result)
        {
            try
            {
                if (__result != null) __result = __result.Where(t => !Hidden(t?.GetInnerIfMinified()?.def)).ToList();
            }
            catch (Exception e) { GolemLog.ErrorOnce("toggles-scenario", "Feature switch check (scenario start) failed.", e); }
        }

        // For brand verbs: false (with a message) while the brand is switched off
        public static bool BrandAllowed(bool on, bool showMessages)
        {
            if (on) return true;
            if (showMessages) Messages.Message("TM_FeatureOffInSettings".Translate(), MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }
}
