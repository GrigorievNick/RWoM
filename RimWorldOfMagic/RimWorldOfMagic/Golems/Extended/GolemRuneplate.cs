using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Household;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // On an apparel def: what its wearer gives the golems they are the master of, while those are near.
    // Several worn pieces add up. The wearer's own bonuses are ordinary RoM enchantments in the XML.
    public class RuneplateExtension : DefModExtension
    {
        public float golemDamage;     // melee and ability damage, 0.15 = +15%
        public float golemParry;      // added to the parry chance
        public float golemRegain;     // share of an awake golem's basic upkeep (GolemRegain)
        public float golemRecharge;   // charge rate of a dormant golem
        public float golemWorkSpeed;  // work speed of an awake golem
    }

    // Runeplate set. Off when the wearer is dead, downed, on another map or out of range; any error means no bonus.
    public static class GolemRuneplate
    {
        public const float Radius = 24f;
        private static bool boosting;   // a hit in progress already has the bonus

        public static float RegainShareFor(Pawn golem) => Sum(golem, e => e.golemRegain);
        public static float ParryChanceFor(Pawn golem) => Sum(golem, e => e.golemParry);
        public static float DamageBonusFor(Pawn golem) => Sum(golem, e => e.golemDamage);

        // Awake golems only: a dormant one is not spawned
        public static float WorkSpeedFactorFor(Pawn golem) =>
            golem != null && golem.Spawned ? 1f + Sum(golem, e => e.golemWorkSpeed) : 1f;

        // Length of a fixed work step for this golem; the same number when there is no bonus
        public static int ShortenedTicks(Pawn golem, int ticks)
        {
            float factor = WorkSpeedFactorFor(golem);
            return factor > 1f ? Mathf.Max(1, Mathf.RoundToInt(ticks / factor)) : ticks;
        }

        // Called from GolemEnergyCore.ModifyChargePerHour; the handler's parent is the dormant golem's workstation
        public static float RechargeFactorFor(Thing station) =>
            1f + Sum(station, e => e.golemRecharge);

        // The body of the golem's master if they are close enough to the golem (or its workstation), else null
        private static Pawn MasterInRange(CompGolem comp, Thing at)
        {
            if (comp?.pawnMaster == null || at == null) return null;
            Pawn body = GolemancerLifecycle.MasterBody(comp.pawnMaster);
            if (body == null || !body.Spawned || body.Downed) return null;
            return body.Map == at.MapHeld && body.Position.InHorDistOf(at.PositionHeld, Radius) ? body : null;
        }

        // at: the golem, or its workstation while it is dormant. The setting comes first, before any comp lookup.
        private static float Sum(Thing at, Func<RuneplateExtension, float> bonus)
        {
            try
            {
                if (!ModOptions.ExtendedSettings.Get.runeplateSet) return 0f;
                CompGolem comp = at is Building_TMGolemBase station ? station.GolemComp : (at as Pawn)?.TryGetComp<CompGolem>();
                List<Apparel> worn = MasterInRange(comp, at)?.apparel?.WornApparel;
                if (worn == null) return 0f;
                float sum = 0f;
                for (int i = 0; i < worn.Count; i++)
                {
                    RuneplateExtension ext = worn[i].def.GetModExtension<RuneplateExtension>();
                    if (ext != null) sum += bonus(ext);
                }
                return sum;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("runeplate", "Runeplate bonus failed; golems work without it.", e);
                return 0f;
            }
        }

        // Prefix on Thing.TakeDamage, where every melee hit, projectile, explosion and ability of a golem lands.
        // Damage passed on inside the same hit (shared or repeated damage) is not raised again.
        public static void TakeDamage_Prefix(Thing __instance, ref DamageInfo dinfo, out bool __state)
        {
            __state = false;
            if (boosting || !(dinfo.Instigator is TMPawnGolem golem) || golem == __instance) return;
            try
            {
                if (!Raises(dinfo)) return;
                float bonus = DamageBonusFor(golem);
                if (bonus <= 0f) return;
                dinfo.SetAmount(dinfo.Amount * (1f + bonus));
                boosting = __state = true;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("runeplate-damage", "Runeplate damage bonus failed; golems deal normal damage.", e);
            }
        }

        public static void TakeDamage_Finalizer(bool __state)
        {
            if (__state) boosting = false;
        }

        // Not work (mining), not harmless effects (stun, extinguishing), not shots from a carried ranged weapon
        private static bool Raises(DamageInfo dinfo)
        {
            if (dinfo.Def == null || !dinfo.Def.harmsHealth || dinfo.Def == DamageDefOf.Mining) return false;
            return dinfo.Weapon == null || !dinfo.Weapon.IsRangedWeapon || dinfo.WeaponBodyPartGroup != null || dinfo.Tool != null;
        }

        // Line on the golem and on its workstation while the bonus reaches it, or null
        public static string InspectLine(CompGolem comp, Thing at)
        {
            if (Sum(at, e => e.golemDamage + e.golemParry + e.golemRegain + e.golemRecharge + e.golemWorkSpeed) <= 0f) return null;
            return "TM_GolemRuneplateInspect".Translate(comp.pawnMaster.LabelShortCap);
        }
    }

    // Tints runeplate with its def's colorGenerator. The game itself ignores that on metal apparel. A dyed piece keeps its dye.
    public class CompRuneplateTint : ThingComp
    {
        private Color? color;

        public override void Initialize(CompProperties properties)
        {
            base.Initialize(properties);
            color = parent.def.colorGenerator?.NewRandomizedColor();
        }

        public override Color? ForceColor() => color;
    }

    // Work speed of golems near a master in runeplate. The stats for mining, building, plants, cooking, crafting
    // and milking all multiply by WorkSpeedGlobal. Cleaning does not, so it gets its own part.
    // Move speed gets one that works only on hauling jobs; the game reads that stat uncached, once per cell entered.
    public class StatPart_GolemRuneplate : StatPart
    {
        private bool haulingOnly;

        internal static void Install()
        {
            AddTo(StatDefOf.WorkSpeedGlobal);
            StatDef cleaning = DefDatabase<StatDef>.GetNamedSilentFail("CleaningSpeed");
            // Another mod may have tied cleaning to the global speed; never count the bonus twice
            if (cleaning?.statFactors?.Contains(StatDefOf.WorkSpeedGlobal) != true) AddTo(cleaning);
            AddTo(StatDefOf.MoveSpeed, haulingOnly: true);
        }

        private static void AddTo(StatDef stat, bool haulingOnly = false)
        {
            if (stat == null) return;
            if (stat.parts == null) stat.parts = new List<StatPart>();
            for (int i = 0; i < stat.parts.Count; i++)
                if (stat.parts[i] is StatPart_GolemRuneplate) return;
            stat.parts.Add(new StatPart_GolemRuneplate { parentStat = stat, haulingOnly = haulingOnly });
        }

        private float FactorFor(TMPawnGolem golem) =>
            haulingOnly && !GolemRuneplateJobs.IsHauling(golem) ? 1f : GolemRuneplate.WorkSpeedFactorFor(golem);

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is TMPawnGolem golem) val *= FactorFor(golem);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is TMPawnGolem golem)) return null;
            float factor = FactorFor(golem);
            if (factor == 1f) return null;
            return GolemRuneplate.InspectLine(golem.TryGetComp<CompGolem>(), golem) + ": x" + factor.ToStringPercent();
        }
    }

    // Golem jobs whose time comes from a fixed wait and not from a work speed stat. Only jobs listed here are
    // shortened: any other wait may already follow a stat, and would get the bonus twice.
    public static class GolemRuneplateJobs
    {
        // Hauling work: faster walking, and shorter loading and unloading
        private static readonly HashSet<Type> hauling = new HashSet<Type>
        {
            typeof(JobDriver_HaulToCell), typeof(JobDriver_HaulToContainer), typeof(JobDriver_HaulToTransporter),
            typeof(JobDriver_HaulToPortal), typeof(JobDriver_HaulToArcaneStove), typeof(JobDriver_HaulMechToCharger),
            typeof(JobDriver_CarryGenepackToContainer), typeof(JobDriver_CarryToBuilding),
            typeof(JobDriver_CarryToEntityHolder), typeof(JobDriver_TransferBetweenEntityHolders),
            typeof(JobDriver_EmptyThingContainer), typeof(JobDriver_Refuel), typeof(JobDriver_RefuelAtomic),
            typeof(JobDriver_FillFermentingBarrel), typeof(JobDriver_TakeBeerOutOfFermentingBarrel),
            typeof(JobDriver_TakeBioferriteOutOfHarvester), typeof(JobDriver_Strip), typeof(JobDriver_UnloadInventory),
            typeof(JobDriver_UnloadYourInventory), typeof(JobDriver_TakeInventory), typeof(JobDriver_PrepareCaravan_GatherItems)
        };

        // Other work: only the waits get shorter
        private static readonly HashSet<Type> fixedWaits = new HashSet<Type>
        {
            typeof(JobDriver_Tame), typeof(JobDriver_Train), typeof(JobDriver_Slaughter), typeof(JobDriver_ReleaseAnimalToWild),
            typeof(JobDriver_RopeToPen), typeof(JobDriver_RopeRoamerToUnenclosedPen), typeof(JobDriver_RopeRoamerToHitchingPost),
            typeof(JobDriver_Unrope), typeof(JobDriver_FoodFeedPatient), typeof(JobDriver_FixBrokenDownBuilding),
            typeof(JobDriver_Replant), typeof(JobDriver_ChangeTreeMode), typeof(JobDriver_ExtractSkull),
            typeof(JobDriver_Flick), typeof(JobDriver_Open), typeof(JobDriver_EjectFuel)
        };

        private static int golemStarts;   // tells a step's own start from the ones nested inside it

        public static bool IsHauling(Pawn golem)
        {
            JobDriver driver = golem.jobs?.curDriver;
            return driver != null && hauling.Contains(driver.GetType()) && !IsWarden(driver);
        }

        // Feeding and carrying are shared with warden work, which gets no bonus
        private static bool IsWarden(JobDriver driver) => driver.job?.workGiverDef?.workType == WorkTypeDefOf.Warden;

        // Prefix and postfix on JobDriver.TryActuallyStartNextToil, which sets the length of each step.
        // Instant steps start the next one from inside the same call, so only the innermost call may shorten it.
        public static void StartToil_Prefix(JobDriver __instance, out int __state)
        {
            __state = __instance.pawn is TMPawnGolem ? ++golemStarts : 0;
        }

        public static void StartToil_Postfix(JobDriver __instance, int __state, List<Toil> ___toils, int ___curToilIndex, bool ___wantBeginNextToil)
        {
            if (__state == 0 || __state != golemStarts) return;
            // ___wantBeginNextToil: still waiting to start, the current step is an old one
            if (___wantBeginNextToil || __instance.ended || __instance.ticksLeftThisToil <= 1) return;
            if (___curToilIndex < 0 || ___curToilIndex >= ___toils.Count) return;
            if (___toils[___curToilIndex].defaultCompleteMode != ToilCompleteMode.Delay) return;
            Type type = __instance.GetType();
            if (!hauling.Contains(type) && !fixedWaits.Contains(type) || IsWarden(__instance)) return;
            __instance.ticksLeftThisToil = GolemRuneplate.ShortenedTicks(__instance.pawn, __instance.ticksLeftThisToil);
        }
    }
}
