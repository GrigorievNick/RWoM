using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Enchantment;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // RoM enchanting gems on golems. A mage carrying a gem (RoM's own "pick up" option) right-clicks a dormant golem workstation.
    // The gem is stored on the workstation (energy and ability effects) and as a hediff on the golem (stat effects).
    // One gem per golem; a new gem replaces the old one, which is lost.
    public class CompProperties_GolemEnchant : CompProperties
    {
        public CompProperties_GolemEnchant() { compClass = typeof(CompGolemEnchant); }
    }

    public class CompGolemEnchant : ThingComp
    {
        public static readonly string[] Effects = { "maxMP", "mpRegenRate", "mpCost", "coolDown", "arcaneDmg", "arcaneRes", "xpGain" };

        public string effect;     // one of Effects, or null
        public int tier;          // 1 minor, 2 normal, 3 major
        public ThingDef gem;

        public bool Has(string e) => tier > 0 && effect == e;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref effect, "enchantEffect");
            Scribe_Values.Look(ref tier, "enchantTier", 0);
            Scribe_Defs.Look(ref gem, "enchantGem");
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            SyncHediff((parent as Building_TMGolemBase)?.GolemPawn);
        }

        public static HediffDef HediffFor(string e) => e == null ? null : DefDatabase<HediffDef>.GetNamedSilentFail("TM_GolemEnchant_" + e);

        // Puts the matching hediff on the golem and removes any other enchant hediff
        public void SyncHediff(Pawn golem)
        {
            try
            {
                if (golem?.health?.hediffSet == null) return;
                HediffDef want = tier > 0 ? HediffFor(effect) : null;
                foreach (string e in Effects)
                {
                    HediffDef d = HediffFor(e);
                    if (d == null || d == want) continue;
                    Hediff h = golem.health.hediffSet.GetFirstHediffOfDef(d);
                    if (h != null) golem.health.RemoveHediff(h);
                }
                if (want == null) return;
                Hediff cur = golem.health.hediffSet.GetFirstHediffOfDef(want);
                if (cur == null) { cur = HediffMaker.MakeHediff(want, golem); golem.health.AddHediff(cur); }
                cur.Severity = tier;
            }
            catch (Exception ex) { GolemLog.ErrorOnce("golem-enchant-sync", "Golem enchant hediff could not be applied.", ex); }
        }

        public void Apply(ThingDef gemDef, Pawn golem)
        {
            ParseGem(gemDef, out string e, out int t);
            if (e == "wonder") e = Effects.RandomElement();
            effect = e;
            tier = t;
            gem = gemDef;
            SyncHediff(golem);
        }

        public static bool IsGem(ThingDef d) => d != null && d.defName.StartsWith("TM_EStone_");

        public static void ParseGem(ThingDef d, out string e, out int t)
        {
            string s = d.defName.Substring("TM_EStone_".Length);
            t = 2;
            if (s.EndsWith("_minor")) { t = 1; s = s.Substring(0, s.Length - 6); }
            else if (s.EndsWith("_major")) { t = 3; s = s.Substring(0, s.Length - 6); }
            e = s;
        }

        public static string TierLabel(int t) => ("TM_GolemEnchantTier" + Math.Max(1, Math.Min(3, t))).Translate();
        public static string EffectLabel(string e) => ("TM_GolemEnchantEffect_" + e).Translate();

        public override string CompInspectStringExtra() =>
            tier > 0 ? "TM_GolemEnchantInspect".Translate(EffectLabel(effect), TierLabel(tier)) : null;

        // Effect sizes
        // tier scaled by the mod setting "gem enchanting strength" (1 = as designed)
        private float T => tier * ModOptions.ExtendedSettings.Get.enchantStrength;
        public float EnergyMaxFactor => Has("maxMP") ? 1f + 0.15f * T : 1f;
        public float RegenFactor => Has("mpRegenRate") ? 1f + 0.3f * T : 1f;
        public float EfficiencyFactor => Has("mpCost") ? 1f + 0.15f * T : 1f;
        public float AbilityCostFactor => Has("mpCost") ? 1f - 0.1f * T : 1f;
        public float CooldownFactor => Has("coolDown") ? 1f - 0.1f * T : 1f;
        public float DamageFactor => Has("arcaneDmg") ? 1f + 0.1f * T : 1f;
        public float DurationFactor => Has("xpGain") ? 1f + 0.15f * T : 1f;
    }

    public static class GolemEnchant
    {
        // Startup: every golem workstation (has an energy handler) gets a gem slot
        public static void AddComps()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.comps == null) continue;
                bool energy = false, has = false;
                foreach (CompProperties c in def.comps)
                {
                    if (c is CompProperties_GolemEnergyHandler) energy = true;
                    if (c is CompProperties_GolemEnchant) has = true;
                }
                if (energy && !has) def.comps.Add(new CompProperties_GolemEnchant());
            }
        }

        public static CompGolemEnchant For(ThingComp energyHandler) => energyHandler?.parent?.GetComp<CompGolemEnchant>();

        // Workstation of a golem pawn: carried inside the pawn while awake, or holding the pawn while dormant
        public static CompGolemEnchant For(CompGolem golem)
        {
            if (golem == null) return null;
            Thing ws = golem.InnerWorkstation ?? (golem.parent?.ParentHolder as Thing);
            return ws?.TryGetComp<CompGolemEnchant>();
        }

        private static float Factor(CompGolemEnchant c, Func<CompGolemEnchant, float> f, string key)
        {
            try { return c == null ? 1f : f(c); }
            catch (Exception e) { GolemLog.ErrorOnce("golem-enchant-" + key, "Golem enchant effect '" + key + "' failed; it is skipped.", e); return 1f; }
        }

        // Hooks in CompGolemEnergyHandler getters
        public static void ModifyStoredEnergyMax(CompGolemEnergyHandler h, ref float max) => max *= Factor(For(h), c => c.EnergyMaxFactor, "holding");
        public static void ModifyChargePerHour(CompGolemEnergyHandler h, ref float charge) => charge *= Factor(For(h), c => c.RegenFactor, "regeneration");
        public static void ModifyConversionEfficiency(CompGolemEnergyHandler h, ref float eff) => eff *= Factor(For(h), c => c.EfficiencyFactor, "conservation");

        // Hooks in CompGolem ability modifier getters
        public static float EnergyCostFactor(CompGolem g) => Factor(For(g), c => c.AbilityCostFactor, "ability-cost");
        public static float CooldownFactor(CompGolem g) => Factor(For(g), c => c.CooldownFactor, "cooldown");
        public static float DamageFactor(CompGolem g) => Factor(For(g), c => c.DamageFactor, "damage");
        public static float DurationFactor(CompGolem g) => Factor(For(g), c => c.DurationFactor, "duration");

        // Who can enchant
        public static Thing CarriedGem(Pawn p)
        {
            ThingOwner box = p?.TryGetComp<CompEnchant>()?.enchantingContainer;
            if (box == null || box.Count == 0) return null;
            Thing g = box[0];
            return CompGolemEnchant.IsGem(g?.def) ? g : null;
        }

        public static CompAbilityUserMagic Mage(Pawn p)
        {
            CompAbilityUserMagic m = p?.TryGetComp<CompAbilityUserMagic>();
            return m != null && m.IsMagicUser ? m : null;
        }
    }

    public class FloatMenuOptionProvider_GolemEnchant : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            try
            {
                if (!ModOptions.ExtendedSettings.Get.golemEnchanting) return null;
                if (!(clickedThing is Building_TMGolemBase ws) || ws.Faction != Faction.OfPlayer) return null;
                CompGolemEnchant comp = ws.GetComp<CompGolemEnchant>();
                if (comp == null) return null;
                Pawn pawn = context.FirstSelectedPawn;
                Thing gem = GolemEnchant.CarriedGem(pawn);
                if (gem == null) return null;
                CompAbilityUserMagic mage = GolemEnchant.Mage(pawn);
                if (mage == null) return null;

                string golemLabel = ws.GolemPawn?.LabelShortCap ?? ws.LabelShortCap;
                string label = "TM_GolemEnchantGolem".Translate(golemLabel, gem.LabelNoCount);
                if (ws.GolemPawn == null)
                    return new FloatMenuOption(label + ": " + "TM_GolemEnchantNoGolem".Translate(), null);
                if (!pawn.CanReach(ws, PathEndMode.Touch, Danger.Deadly))
                    return new FloatMenuOption(label + ": " + "NoPath".Translate(), null);
                if (mage.Mana == null || mage.Mana.CurLevel < 0.5f)
                    return new FloatMenuOption(label + ": " + "TM_GolemEnchantNeedMana".Translate(), null);

                if (comp.tier > 0) label += " (" + "TM_GolemEnchantReplaces".Translate(CompGolemEnchant.EffectLabel(comp.effect)) + ")";
                return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, () =>
                {
                    JobDef jd = DefDatabase<JobDef>.GetNamed("TM_EnchantGolem");
                    pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(jd, ws), JobTag.Misc);
                }, MenuOptionPriority.Default), pawn, ws);
            }
            catch (Exception ex)
            {
                GolemLog.ErrorOnce("golem-enchant-menu", "Golem enchant menu option failed.", ex);
                return null;
            }
        }
    }

    public class JobDriver_EnchantGolem : JobDriver
    {
        private const int Duration = 240;
        private Building_TMGolemBase Station => job.targetA.Thing as Building_TMGolemBase;

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => Station?.GolemPawn == null || GolemEnchant.CarriedGem(pawn) == null);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            Toil work = Toils_General.Wait(Duration, TargetIndex.A);
            work.WithProgressBarToilDelay(TargetIndex.A);
            work.tickAction = () =>
            {
                if (pawn.IsHashIntervalTick(30) && Station != null && Station.Spawned)
                    FleckMaker.ThrowMicroSparks(Station.DrawPos, Station.Map);
            };
            yield return work;

            yield return new Toil
            {
                initAction = () =>
                {
                    Building_TMGolemBase ws = Station;
                    Thing gem = GolemEnchant.CarriedGem(pawn);
                    CompAbilityUserMagic mage = GolemEnchant.Mage(pawn);
                    CompGolemEnchant comp = ws?.GetComp<CompGolemEnchant>();
                    Pawn golem = ws?.GolemPawn;
                    if (gem == null || mage?.Mana == null || comp == null || golem == null) return;
                    if (mage.Mana.CurLevel < 0.5f)
                    {
                        Messages.Message("TM_GolemEnchantNeedMana".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    ThingDef gemDef = gem.def;
                    gem.SplitOff(1).Destroy();
                    mage.Mana.CurLevel -= 0.5f;
                    mage.MagicUserXP += Rand.Range(130, 180);
                    comp.Apply(gemDef, golem);
                    FleckMaker.ThrowLightningGlow(ws.DrawPos, ws.Map, 1.5f);
                    Messages.Message("TM_GolemEnchantDone".Translate(golem.LabelShortCap, CompGolemEnchant.EffectLabel(comp.effect), CompGolemEnchant.TierLabel(comp.tier)),
                        ws, MessageTypeDefOf.PositiveEvent, false);
                },
                defaultCompleteMode = ToilCompleteMode.Instant
            };
        }
    }
}
