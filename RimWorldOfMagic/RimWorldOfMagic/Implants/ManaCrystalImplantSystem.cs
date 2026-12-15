using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Implants
{
    public class CompProperties_ManaCrystalImplantCharger : CompProperties
    {
        public int durationTicks = HediffComp_ArcaneImplant.DefaultOverchargeTicks;

        public CompProperties_ManaCrystalImplantCharger()
        {
            compClass = typeof(CompManaCrystalImplantCharger);
        }
    }

    public class CompManaCrystalImplantCharger : ThingComp
    {
        public CompProperties_ManaCrystalImplantCharger Props => (CompProperties_ManaCrystalImplantCharger)props;

        private static string Tr(string key, string fallback, params NamedArgument[] args)
            => Golems.GolemComponentOrderPlanner.Tr(key, fallback, args);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            if (parent.Map == null) yield break;

            float days = Props.durationTicks / 60000f;
            yield return new Command_Action
            {
                defaultLabel = Tr("TM_CrystalImplant_GizmoLabel", "Infuse Implant ({0}d)...", days.ToString("0")),
                defaultDesc = Tr(
                    "TM_CrystalImplant_GizmoDesc",
                    "Infuse 1 Pure Mana Crystal into an installed Magical Implant on a colonist, elevating its quality tier for {0} days (+15% part efficiency and +25% implant bonuses).",
                    days.ToString("0")),
                icon = parent.def.uiIcon,
                iconDrawScale = 1f,
                action = OpenActorThenTargetMenu
            };
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption opt in base.CompFloatMenuOptions(selPawn))
                yield return opt;

            if (selPawn == null || selPawn.Dead || selPawn.Downed || !selPawn.IsColonistPlayerControlled)
                yield break;

            if (!selPawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                yield return new FloatMenuOption(
                    $"{Tr("TM_CrystalImplant_MenuTitle", "Infuse Magical Implant")} ({Tr("NoPath", "no path")})",
                    null);
                yield break;
            }

            Map map = parent.MapHeld ?? selPawn.MapHeld;
            var targets = FindInstalledArcaneImplantsOnMap(map, selPawn);
            if (targets.Count == 0)
            {
                yield return new FloatMenuOption(
                    $"{Tr("TM_CrystalImplant_MenuTitle", "Infuse Magical Implant")} ({Tr("TM_CrystalImplant_NoneInstalled", "no colonists have magical implants")})",
                    null);
                yield break;
            }

            float days = Props.durationTicks / 60000f;
            // Direct 1-click option(s) for selPawn's own implants first
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t.Recipient != selPawn) continue;
                string status = t.Comp.IsOvercharged
                    ? Tr("TM_CrystalImplant_RefreshTag", "refresh {0}d", days.ToString("0"))
                    : $"+15% / +25% · {days:0}d";
                yield return new FloatMenuOption(
                    Tr("TM_CrystalImplant_MenuSelf", "Overcharge own {0} ({1}) [{2}]", t.Hediff.LabelBaseCap, t.Part.Label, status),
                    () => TM_SyncedCommands.OrderCrystalImplantOverchargeJob(selPawn, parent, t.Recipient, t.PartIndex));
            }

            if (targets.Any(t => t.Recipient != selPawn) || targets.Count > 1)
            {
                yield return new FloatMenuOption(
                    Tr("TM_CrystalImplant_MenuPick", "Infuse colonist's magical implant ({0} available)...", targets.Count),
                    () => OpenTargetImplantPicker(selPawn, targets));
            }
        }

        private void OpenActorThenTargetMenu()
        {
            Map map = parent.Map;
            if (map == null) return;

            List<Pawn> actors = map.mapPawns.FreeColonistsSpawned
                .Where(p => !p.Dead && !p.Downed && p.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
                .OrderBy(p => p.Position.DistanceTo(parent.Position))
                .ToList();

            if (actors.Count == 0)
            {
                Messages.Message(Tr("TM_CrystalImplant_NoActor", "No capable colonist can reach the Pure Mana Crystal."), MessageTypeDefOf.RejectInput, false);
                return;
            }

            var sampleTargets = FindInstalledArcaneImplantsOnMap(map, actors[0]);
            if (sampleTargets.Count == 0)
            {
                Messages.Message(Tr("TM_CrystalImplant_NoneInstalled", "No colonists on this map have installed Magical Implants."), MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (actors.Count == 1)
            {
                OpenTargetImplantPicker(actors[0], sampleTargets);
                return;
            }

            var opts = new List<FloatMenuOption>();
            for (int i = 0; i < actors.Count; i++)
            {
                Pawn actor = actors[i];
                opts.Add(new FloatMenuOption(actor.LabelShortCap, () =>
                {
                    var targets = FindInstalledArcaneImplantsOnMap(map, actor);
                    if (targets.Count == 0)
                    {
                        Messages.Message(Tr("TM_CrystalImplant_NoneInstalled", "No reachable colonists have installed Magical Implants."), MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    OpenTargetImplantPicker(actor, targets);
                }));
            }
            Find.WindowStack?.Add(new FloatMenu(opts));
        }

        private void OpenTargetImplantPicker(Pawn actor, List<InstalledArcaneImplantTarget> targets)
        {
            float days = Props.durationTicks / 60000f;
            var opts = new List<FloatMenuOption>();
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                float baseEff = t.Hediff.def.addedPartProps?.partEfficiency ?? 1f;
                float boostedEff = baseEff + HediffComp_ArcaneImplant.OverchargePartEfficiencyBonus;
                string stateTag = t.Comp.IsOvercharged
                    ? Tr("TM_CrystalImplant_AlreadyActiveTag", "active {0}d → refresh {1}d", t.Comp.OverchargeDaysRemaining.ToString("0.0"), days.ToString("0"))
                    : $"{Mathf.RoundToInt(baseEff * 100f)}% → {Mathf.RoundToInt(boostedEff * 100f)}% · {days:0}d";
                opts.Add(new FloatMenuOption(
                    $"{t.Recipient.LabelShortCap} — {t.Hediff.LabelBaseCap} ({t.Part.Label}) [{stateTag}]",
                    () => TM_SyncedCommands.OrderCrystalImplantOverchargeJob(actor, parent, t.Recipient, t.PartIndex)));
            }
            if (opts.Count > 0)
                Find.WindowStack?.Add(new FloatMenu(opts));
        }

        public readonly struct InstalledArcaneImplantTarget
        {
            public readonly Pawn Recipient;
            public readonly Hediff Hediff;
            public readonly HediffComp_ArcaneImplant Comp;
            public readonly BodyPartRecord Part;
            public readonly int PartIndex;

            public InstalledArcaneImplantTarget(Pawn recipient, Hediff hediff, HediffComp_ArcaneImplant comp, BodyPartRecord part, int partIndex)
            {
                Recipient = recipient;
                Hediff = hediff;
                Comp = comp;
                Part = part;
                PartIndex = partIndex;
            }
        }

        public static List<InstalledArcaneImplantTarget> FindInstalledArcaneImplantsOnMap(Map map, Pawn actor)
        {
            var result = new List<InstalledArcaneImplantTarget>();
            if (map?.mapPawns?.AllPawnsSpawned == null) return result;

            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !(p.IsColonist || p.IsSlaveOfColony || p.IsPrisonerOfColony)) continue;
                if (actor != null && p != actor && !actor.CanReach(p, PathEndMode.Touch, Danger.Deadly)) continue;
                var allParts = p.RaceProps?.body?.AllParts;
                var hediffs = p.health?.hediffSet?.hediffs;
                if (allParts == null || hediffs == null) continue;

                for (int h = 0; h < hediffs.Count; h++)
                {
                    Hediff hd = hediffs[h];
                    if (hd?.Part == null) continue;
                    var comp = hd.TryGetComp<HediffComp_ArcaneImplant>();
                    if (comp == null) continue;
                    int idx = allParts.IndexOf(hd.Part);
                    if (idx < 0) continue;
                    result.Add(new InstalledArcaneImplantTarget(p, hd, comp, hd.Part, idx));
                }
            }
            return result;
        }
    }

    public class JobDriver_OverchargeArcaneImplant : JobDriver
    {
        private const TargetIndex CrystalInd = TargetIndex.A;
        private const TargetIndex RecipientInd = TargetIndex.B;
        private const int ChannelDurationTicks = 120;

        private Thing CrystalThing => job.GetTarget(CrystalInd).Thing;
        private Pawn Recipient => job.GetTarget(RecipientInd).Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (CrystalThing != null && CrystalThing.Spawned)
            {
                if (!pawn.Reserve(CrystalThing, job, 1, 1, null, errorOnFailed))
                    return false;
            }
            if (Recipient != null && Recipient != pawn && Recipient.Spawned)
            {
                if (!pawn.Reserve(Recipient, job, 1, -1, null, errorOnFailed))
                    return false;
            }
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(CrystalInd);
            this.FailOnDespawnedNullOrForbidden(RecipientInd);

            if (CrystalThing != null && CrystalThing.Spawned)
            {
                yield return Toils_Goto.GotoThing(CrystalInd, PathEndMode.ClosestTouch);
                yield return new Toil
                {
                    initAction = () =>
                    {
                        if (CrystalThing != null && CrystalThing.Spawned && pawn.inventory?.innerContainer != null)
                        {
                            Thing split = CrystalThing.SplitOff(1);
                            pawn.inventory.innerContainer.TryAdd(split);
                            job.SetTarget(CrystalInd, split);
                        }
                    },
                    defaultCompleteMode = ToilCompleteMode.Instant
                };
            }

            yield return Toils_Goto.GotoThing(RecipientInd, PathEndMode.Touch);

            Toil channel = Toils_General.WaitWith(RecipientInd, ChannelDurationTicks, useProgressBar: true, maintainPosture: true);
            channel.tickAction = () =>
            {
                if (Recipient != null && Recipient.Spawned && pawn.IsHashIntervalTick(30))
                    FleckMaker.ThrowLightningGlow(Recipient.DrawPos, Recipient.Map, 0.85f);
            };
            yield return channel;

            yield return new Toil
            {
                initAction = ApplyCrystalOvercharge,
                defaultCompleteMode = ToilCompleteMode.Instant
            };
        }

        private void ApplyCrystalOvercharge()
        {
            Pawn target = Recipient;
            Thing crystal = CrystalThing;
            if (target?.health?.hediffSet?.hediffs == null || crystal == null || crystal.Destroyed) return;

            var allParts = target.RaceProps?.body?.AllParts;
            int partIndex = job.count;
            if (allParts == null || partIndex < 0 || partIndex >= allParts.Count) return;
            BodyPartRecord part = allParts[partIndex];

            Hediff implantHd = null;
            HediffComp_ArcaneImplant implantComp = null;
            var hediffs = target.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part != part) continue;
                var c = hediffs[i].TryGetComp<HediffComp_ArcaneImplant>();
                if (c != null)
                {
                    implantHd = hediffs[i];
                    implantComp = c;
                    break;
                }
            }
            if (implantComp == null) return;

            int duration = crystal.TryGetComp<CompManaCrystalImplantCharger>()?.Props.durationTicks
                ?? HediffComp_ArcaneImplant.DefaultOverchargeTicks;
            implantComp.ActivateCrystalOvercharge(duration);

            if (crystal.stackCount > 1)
                crystal.SplitOff(1).Destroy(DestroyMode.Vanish);
            else
                crystal.Destroy(DestroyMode.Vanish);

            if (target.Map != null)
            {
                FleckMaker.ThrowLightningGlow(target.DrawPos, target.Map, 1.4f);
                FleckMaker.Static(target.Position, target.Map, FleckDefOf.PsycastAreaEffect, 1.35f);
            }

            Messages.Message(
                Golems.GolemComponentOrderPlanner.Tr(
                    "TM_CrystalImplant_SuccessMsg",
                    "{0}'s {1} ({2}) has been overcharged with a Pure Mana Crystal for {3} days (+15% part efficiency & +25% implant stats).",
                    target.LabelShortCap,
                    implantHd.LabelBase,
                    part.Label,
                    (duration / 60000f).ToString("0")),
                target,
                MessageTypeDefOf.PositiveEvent,
                false);
        }
    }

    // ==================== GOLEMANCER RUNIC SYNERGY & AETHER OVERLOAD MODULATION ====================

    public class HediffCompProperties_RunicSynergy : HediffCompProperties
    {
        public HediffCompProperties_RunicSynergy()
        {
            compClass = typeof(HediffComp_RunicSynergy);
        }
    }

    public class HediffComp_RunicSynergy : HediffComp
    {
        private static string Tr(string key, string fallback, params NamedArgument[] args)
            => Golems.GolemComponentOrderPlanner.Tr(key, fallback, args);

        public bool IsResonatingWithArcaneImplant
            => parent.def == TorannMagicDefOf.TM_RuneCarvedPartHD
               && RunicAetherModulation.HasArcaneImplantOnPart(Pawn, parent.Part);

        public override string CompLabelInBracketsExtra
        {
            get
            {
                if (!IsResonatingWithArcaneImplant) return null;
                return Tr("TM_RunicSynergy_BracketResonant", "Resonant");
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn p = Pawn;
            if (p == null || p.Dead || !p.IsHashIntervalTick(250) || p.health?.hediffSet == null) return;

            // Core tattoo or primary rune gently purges residual Arcane Overload pain/severity
            if (parent.def == TorannMagicDefOf.TM_ArcaneTatooPartHD)
            {
                HediffDef overloadDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherOverload");
                if (overloadDef != null)
                {
                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(overloadDef);
                    if (h != null)
                    {
                        int rank = Mathf.Clamp(Mathf.FloorToInt(parent.Severity), 0, 3);
                        h.Severity = Mathf.Max(0f, h.Severity - (0.008f + 0.003f * rank));
                    }
                }
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                var sb = new StringBuilder();
                int rank = Mathf.Clamp(Mathf.FloorToInt(parent.Severity), 0, 3);
                bool isTattoo = parent.def == TorannMagicDefOf.TM_ArcaneTatooPartHD;

                if (!isTattoo && RunicAetherModulation.TryGetPartRunicResonance(Pawn, parent.Part, out _, out float extraEff, out float resPower, out float resCd))
                {
                    sb.AppendLine(Tr(
                        "TM_RunicSynergy_RuneResonanceTip",
                        "Arcane Prosthetic Resonance: +{0}% bonus part efficiency, +{1}% arcane/martial power, -{2}% ability cooldown",
                        Mathf.RoundToInt(extraEff * 100f),
                        Mathf.RoundToInt(resPower * 100f),
                        Mathf.RoundToInt(Mathf.Abs(resCd) * 100f)));
                }

                float threshBonus = isTattoo
                    ? (0.20f + 0.05f * rank)
                    : (0.10f + 0.02f * rank) * (IsResonatingWithArcaneImplant ? 1.25f : 1f);
                float mitBonus = isTattoo
                    ? (0.20f + 0.05f * rank)
                    : (0.08f + 0.015f * rank);

                sb.AppendLine(Tr(
                    "TM_RunicSynergy_AetherModulationTip",
                    "Aether Modulation: +{0}% safe mana overload ceiling, -{1}% Arcane Overload & Wild Aether strain",
                    Mathf.RoundToInt(threshBonus * 100f),
                    Mathf.RoundToInt(mitBonus * 100f)));

                return sb.ToString().TrimEnd();
            }
        }
    }

    public static class RunicAetherModulation
    {
        public static bool HasArcaneImplantOnPart(Pawn pawn, BodyPartRecord part)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || part == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.Part == part && h.TryGetComp<HediffComp_ArcaneImplant>() != null)
                    return true;
            }
            return false;
        }

        public static bool TryGetPartRunicResonance(
            Pawn pawn,
            BodyPartRecord part,
            out int runeRank,
            out float extraPartEfficiency,
            out float bonusPower,
            out float bonusCooldown)
        {
            runeRank = 0;
            extraPartEfficiency = 0f;
            bonusPower = 0f;
            bonusCooldown = 0f;

            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || part == null) return false;

            Hediff rune = null;
            bool hasArcaneImplant = false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.Part != part) continue;
                if (h.def == TorannMagicDefOf.TM_RuneCarvedPartHD)
                    rune = h;
                else if (h.TryGetComp<HediffComp_ArcaneImplant>() != null)
                    hasArcaneImplant = true;
            }

            if (rune == null || !hasArcaneImplant) return false;

            runeRank = Mathf.Clamp(Mathf.FloorToInt(rune.Severity), 0, 3);
            float baseOffset = rune.CurStage?.partEfficiencyOffset ?? (0.20f + 0.04f * runeRank);
            extraPartEfficiency = baseOffset * 0.50f; // +50% runic part efficiency bonus on Arcane Prosthetics
            bonusPower = 0.03f + 0.01f * runeRank;    // +3% / +4% / +5% / +6% arcane & martial power
            bonusCooldown = -(0.025f + 0.005f * runeRank); // -2.5% / -3% / -3.5% / -4% cooldown
            return true;
        }

        public static void Evaluate(Pawn pawn, out float densityThresholdBonus, out float overloadMitigation)
        {
            densityThresholdBonus = 0f;
            overloadMitigation = 0f;

            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return;

            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.def == TorannMagicDefOf.TM_ArcaneTatooPartHD)
                {
                    int rank = Mathf.Clamp(Mathf.FloorToInt(h.Severity), 0, 3);
                    densityThresholdBonus += 0.20f + 0.05f * rank;
                    overloadMitigation += 0.20f + 0.05f * rank;
                }
                else if (h.def == TorannMagicDefOf.TM_RuneCarvedPartHD)
                {
                    int rank = Mathf.Clamp(Mathf.FloorToInt(h.Severity), 0, 3);
                    bool resonant = HasArcaneImplantOnPart(pawn, h.Part);
                    densityThresholdBonus += (0.10f + 0.02f * rank) * (resonant ? 1.25f : 1f);
                    overloadMitigation += 0.08f + 0.015f * rank;
                }
            }

            densityThresholdBonus = Mathf.Min(0.75f, densityThresholdBonus);
            overloadMitigation = Mathf.Clamp(overloadMitigation, 0f, 0.65f);
        }
    }

    // ==================== PART EFFICIENCY & STAT INFO CARD HOOKS ====================

    [StaticConstructorOnStartup]
    public static class StatPart_OverchargedArcaneImplantsBootstrap
    {
        private static readonly string[] TargetStatDefNames =
        {
            "AimingDelayFactor",
            "MoveSpeed",
            "MeleeDodgeChance",
            "ShootingAccuracyPawn",
            "CarryingCapacity",
            "PsychicSensitivity",
            "ToxicResistance",
            "ImmunityGainSpeed"
        };

        static StatPart_OverchargedArcaneImplantsBootstrap()
        {
            InstallOnLoadedStats();
        }

        public static void InstallOnLoadedStats()
        {
            for (int i = 0; i < TargetStatDefNames.Length; i++)
            {
                StatDef sd = DefDatabase<StatDef>.GetNamedSilentFail(TargetStatDefNames[i]);
                if (sd == null) continue;
                sd.parts ??= new List<StatPart>();
                bool exists = false;
                for (int p = 0; p < sd.parts.Count; p++)
                {
                    if (sd.parts[p] is StatPart_OverchargedArcaneImplants)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                    sd.parts.Add(new StatPart_OverchargedArcaneImplants { parentStat = sd });
            }
        }
    }

    public class StatPart_OverchargedArcaneImplants : StatPart
    {
        private const float BonusFraction = HediffComp_ArcaneImplant.OverchargeStatMultiplier - 1f; // +0.25f

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is not Pawn pawn) return;
            float delta = CalculateBonusOffset(pawn, parentStat);
            if (Mathf.Abs(delta) > 0.0001f)
                val += delta;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.Thing is not Pawn pawn) return null;
            float delta = CalculateBonusOffset(pawn, parentStat);
            if (Mathf.Abs(delta) <= 0.0001f) return null;
            string formatted = parentStat.ValueToString(delta, parentStat.toStringNumberSense, finalized: false);
            if (delta > 0f && !formatted.StartsWith("+")) formatted = "+" + formatted;
            return $"{Golems.GolemComponentOrderPlanner.Tr("TM_ImplantOvercharge_StatReport", "Crystal-overcharged magical implants")}: {formatted}";
        }

        public static float CalculateBonusOffset(Pawn pawn, StatDef stat)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || stat == null || hediffs.Count == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hd = hediffs[i];
                var comp = hd.TryGetComp<HediffComp_ArcaneImplant>();
                if (comp == null || !comp.IsOvercharged) continue;
                var offsets = hd.CurStage?.statOffsets;
                if (offsets == null) continue;
                for (int s = 0; s < offsets.Count; s++)
                {
                    if (offsets[s].stat == stat)
                        sum += offsets[s].value * BonusFraction;
                }
            }
            return sum;
        }
    }

    [HarmonyPatch(typeof(PawnCapacityUtility), nameof(PawnCapacityUtility.CalculatePartEfficiency))]
    public static class PawnCapacityUtility_ArcanePartEfficiency_Patch
    {
        public static void Postfix(HediffSet diffSet, BodyPartRecord part, bool ignoreAddedParts, ref float __result)
        {
            if (ignoreAddedParts || diffSet?.hediffs == null || part == null || __result <= 0f) return;

            var hediffs = diffSet.hediffs;
            bool addedOvercharge = false;
            Hediff runeOnExactPart = null;
            bool exactPartHasArcaneImplant = false;

            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.Part == null) continue;

                if (h.Part == part)
                {
                    if (h.def == TorannMagicDefOf.TM_RuneCarvedPartHD)
                        runeOnExactPart = h;

                    var comp = h.TryGetComp<HediffComp_ArcaneImplant>();
                    if (comp != null)
                    {
                        exactPartHasArcaneImplant = true;
                        if (comp.IsOvercharged && !addedOvercharge)
                        {
                            __result += HediffComp_ArcaneImplant.OverchargePartEfficiencyBonus;
                            addedOvercharge = true;
                        }
                    }
                }
                else if (!addedOvercharge && IsAncestorPart(h.Part, part))
                {
                    var comp = h.TryGetComp<HediffComp_ArcaneImplant>();
                    if (comp != null && comp.IsOvercharged)
                    {
                        __result += HediffComp_ArcaneImplant.OverchargePartEfficiencyBonus;
                        addedOvercharge = true;
                    }
                }
            }

            if (runeOnExactPart != null && exactPartHasArcaneImplant)
            {
                int rank = Mathf.Clamp(Mathf.FloorToInt(runeOnExactPart.Severity), 0, 3);
                float baseOffset = runeOnExactPart.CurStage?.partEfficiencyOffset ?? (0.20f + 0.04f * rank);
                __result += baseOffset * 0.50f;
            }
        }

        private static bool IsAncestorPart(BodyPartRecord candidateAncestor, BodyPartRecord descendant)
        {
            for (BodyPartRecord p = descendant?.parent; p != null; p = p.parent)
            {
                if (p == candidateAncestor) return true;
            }
            return false;
        }
    }
}
