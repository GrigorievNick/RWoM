using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // Marks a golem workstation that has an energy core installed (saved with the workstation)
    public class CompProperties_GolemEnergyCore : CompProperties
    {
        public float regenFactor = 10f;
        public float capacityFactor = 2f;
        public CompProperties_GolemEnergyCore() { compClass = typeof(CompGolemEnergyCore); }
    }

    public class CompGolemEnergyCore : ThingComp
    {
        public bool installed;
        public CompProperties_GolemEnergyCore Props => (CompProperties_GolemEnergyCore)props;
        // mod settings (defaults = the XML props, x10 / x2)
        public float Factor => installed ? ModOptions.ExtendedSettings.Get.energyCoreRegen : 1f;
        public float CapacityFactor => installed ? ModOptions.ExtendedSettings.Get.energyCoreCapacity : 1f;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref installed, "energyCoreInstalled", false);
        }

        public override string CompInspectStringExtra() =>
            installed ? "TM_EnergyCoreInstalled".Translate(Factor.ToString("0"), CapacityFactor.ToString("0")) : null;
    }

    // Sets the core flag on the workstation the bill was done at
    public class RecipeWorker_InstallEnergyCore : RecipeWorker
    {
        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            base.Notify_IterationCompleted(billDoer, ingredients);
            try
            {
                Thing giver = billDoer?.CurJob?.bill?.billStack?.billGiver as Thing
                              ?? billDoer?.CurJob?.GetTarget(TargetIndex.A).Thing;
                CompGolemEnergyCore comp = giver?.TryGetComp<CompGolemEnergyCore>();
                if (comp == null) return;
                if (comp.installed)
                {
                    if (giver.Map != null && ingredients != null)
                    {
                        foreach (Thing ing in ingredients)
                        {
                            if (ing?.def == null || ing.stackCount <= 0) continue;
                            Thing copy = ThingMaker.MakeThing(ing.def, ing.Stuff);
                            copy.stackCount = ing.stackCount;
                            GenPlace.TryPlaceThing(copy, giver.InteractionCell, giver.Map, ThingPlaceMode.Near);
                        }
                    }
                    return;
                }
                comp.installed = true;
                Messages.Message("TM_EnergyCoreInstalledMsg".Translate(giver.LabelShort), giver, MessageTypeDefOf.PositiveEvent, false);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-install", "Energy core install failed.", e);
            }
        }
    }

    // Put on a non-player golem race ThingDef: it drops a golem energy core when killed.
    // RoM's own golems don't have it; integrations add it to other mods' wild golems.
    public class GolemEnergyCoreDropExtension : DefModExtension
    {
    }

    public static class GolemEnergyCore
    {
        public const string CoreDefName = "TM_GolemEnergyCore";
        public const string InstallRecipeDefName = "TM_InstallGolemEnergyCore";

        // Adds the core comp and the install bill to every golem workstation (anything with a golem energy handler)
        public static void AddComps()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.comps == null) continue;
                bool energy = false, has = false;
                foreach (CompProperties c in def.comps)
                {
                    if (c is CompProperties_GolemEnergyHandler) energy = true;
                    if (c is CompProperties_GolemEnergyCore) has = true;
                }
                if (energy && !has) def.comps.Add(new CompProperties_GolemEnergyCore());
                if (energy) AddInstallBill(def);
            }
        }

        // Golem workstations not listed in the recipe's XML (other parts, other mods) get the bill here
        private static void AddInstallBill(ThingDef station)
        {
            try
            {
                RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(InstallRecipeDefName);
                if (recipe == null) return;
                if (recipe.recipeUsers == null) recipe.recipeUsers = new List<ThingDef>();
                if (!recipe.recipeUsers.Contains(station))
                {
                    recipe.recipeUsers.Add(station);
                    HarmonyLib.AccessTools.Field(typeof(ThingDef), "allRecipesCached")?.SetValue(station, null);
                }
                WorkGiverDef wg = DefDatabase<WorkGiverDef>.GetNamedSilentFail("DoBillsGolemBuilding");
                if (wg?.fixedBillGiverDefs != null && !wg.fixedBillGiverDefs.Contains(station))
                    wg.fixedBillGiverDefs.Add(station);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-bill-" + station?.defName, "Could not add the energy core bill to " + station?.defName + ".", e);
            }
        }

        // Called from CompGolemEnergyHandler.ChargePerHour
        public static void ModifyChargePerHour(CompGolemEnergyHandler handler, ref float charge)
        {
            try
            {
                CompGolemEnergyCore core = handler?.parent?.GetComp<CompGolemEnergyCore>();
                if (core != null) charge *= core.Factor;
                // Other workstation charge factors: one line each below
                if (handler?.parent?.Map != null) charge *= GolemRechargeBoost.FactorFor(handler.parent.Map);
                if (handler?.parent?.Map != null) charge *= GolemRuneplate.RechargeFactorFor(handler.parent);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-charge", "Energy core charge factor failed.", e);
            }
        }

        // Called from CompGolemEnergyHandler.StoredEnergyMax (the golem copies it as its max energy when it wakes)
        public static void ModifyStoredEnergyMax(CompGolemEnergyHandler handler, ref float max)
        {
            try
            {
                CompGolemEnergyCore core = handler?.parent?.GetComp<CompGolemEnergyCore>();
                if (core != null) max *= core.CapacityFactor;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-capacity", "Energy core capacity factor failed.", e);
            }
        }

        // Bill_Production.ShouldDoNow: the install bill stops once the workstation has a core
        public static void ShouldDoNow_Postfix(Bill_Production __instance, ref bool __result)
        {
            try
            {
                if (!__result || __instance?.recipe?.defName != InstallRecipeDefName) return;
                if ((__instance.billStack?.billGiver as Thing)?.TryGetComp<CompGolemEnergyCore>()?.installed == true)
                    __result = false;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-bill-check", "Energy core bill check failed.", e);
            }
        }

        // True if any loaded race has GolemEnergyCoreDropExtension; the Pawn.Kill patch is applied only then
        public static bool AnyDropper()
        {
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefs)
                if (d.race != null && d.HasModExtension<GolemEnergyCoreDropExtension>()) return true;
            return false;
        }

        // Pawn.Kill: wild golems (races with GolemEnergyCoreDropExtension) drop an energy core
        public static void Kill_Prefix(Pawn __instance, out (Map map, IntVec3 pos) __state)
        {
            __state = (null, IntVec3.Invalid);
            try
            {
                if (__instance?.def == null || !__instance.def.HasModExtension<GolemEnergyCoreDropExtension>()) return;
                if (__instance.Dead || __instance.Faction == Faction.OfPlayer) return;
                __state = (__instance.MapHeld, __instance.PositionHeld);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-drop-check", "Wild golem energy core check failed.", e);
            }
        }

        public static void Kill_Postfix(Pawn __instance, (Map map, IntVec3 pos) __state)
        {
            try
            {
                if (__state.map == null || !__state.pos.IsValid || !__instance.Dead) return;
                ThingDef coreDef = DefDatabase<ThingDef>.GetNamedSilentFail(CoreDefName);
                if (coreDef == null) return;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(coreDef), __state.pos, __state.map, ThingPlaceMode.Near);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("energy-core-drop", "Wild golem energy core drop failed.", e);
            }
        }
    }
}
