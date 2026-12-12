using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Implants
{
    public class CompProperties_ArcaneImplanter : CompProperties
    {
        public bool allowHighTier = true;

        public CompProperties_ArcaneImplanter()
        {
            compClass = typeof(CompArcaneImplanter);
        }
    }

    public class CompArcaneImplanter : ThingComp
    {
        public CompProperties_ArcaneImplanter Props => (CompProperties_ArcaneImplanter)props;

        private static string Tr(string key, string fallback, params NamedArgument[] args)
            => Golems.GolemComponentOrderPlanner.Tr(key, fallback, args);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            if (parent.Map == null) yield break;

            yield return new Command_Action
            {
                defaultLabel = Tr("TM_ArcaneImplanter_GizmoLabel", "Arcane Implantation..."),
                defaultDesc = Props.allowHighTier
                    ? Tr("TM_ArcaneImplanter_GizmoDescGreater", "Instantly bond any prosthetic, bionic, archotech, or organ implant to a colonist via arcane fusion — 100% success, no surgery bed, no medicine, and no anesthetic coma.")
                    : Tr("TM_ArcaneImplanter_GizmoDescLesser", "Instantly bond a prosthetic, natural organ, or Tier I–II magical implant to a colonist via arcane fusion — 100% success, no surgery bed, no medicine, and no anesthetic coma."),
                icon = parent.def.uiIcon,
                iconDrawScale = 1f,
                action = OpenCasterThenImplantMenu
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
                    $"{Tr("TM_ArcaneImplanter_MenuUse", "Use {0}", parent.LabelShortCap)} ({Tr("NoPath", "no path")})",
                    null);
                yield break;
            }

            List<Thing> implants = ArcaneImplanterCatalog.FindAvailableImplantItems(parent.MapHeld ?? selPawn.MapHeld, selPawn, Props.allowHighTier);
            if (implants.Count == 0)
            {
                yield return new FloatMenuOption(
                    $"{Tr("TM_ArcaneImplanter_MenuUse", "Use {0}", parent.LabelShortCap)} ({Tr("TM_ArcaneImplanter_NoImplantsFound", "no compatible implants in stockpile")})",
                    null);
                yield break;
            }

            yield return new FloatMenuOption(
                Tr("TM_ArcaneImplanter_MenuUseSelect", "Arcane Implantation ({0} available)...", implants.Count),
                () => OpenImplantPickerMenu(selPawn, implants));
        }

        private void OpenCasterThenImplantMenu()
        {
            Map map = parent.Map;
            if (map == null) return;

            List<Pawn> casters = map.mapPawns.FreeColonistsSpawned
                .Where(p => !p.Dead && !p.Downed && p.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
                .OrderByDescending(p => p.GetCompAbilityUserMagic()?.IsMagicUser == true ? 1 : 0)
                .ThenBy(p => p.Position.DistanceTo(parent.Position))
                .ToList();

            if (casters.Count == 0)
            {
                Messages.Message(Tr("TM_ArcaneImplanter_NoCaster", "No capable colonist can reach the Arcane Implanter."), MessageTypeDefOf.RejectInput, false);
                return;
            }

            if (casters.Count == 1)
            {
                List<Thing> implants = ArcaneImplanterCatalog.FindAvailableImplantItems(map, casters[0], Props.allowHighTier);
                if (implants.Count == 0)
                {
                    Messages.Message(Tr("TM_ArcaneImplanter_NoImplantsFound", "No compatible implants found in colony stockpiles."), MessageTypeDefOf.RejectInput, false);
                    return;
                }
                OpenImplantPickerMenu(casters[0], implants);
                return;
            }

            var opts = new List<FloatMenuOption>();
            for (int i = 0; i < casters.Count; i++)
            {
                Pawn c = casters[i];
                bool isMage = c.GetCompAbilityUserMagic()?.IsMagicUser == true;
                string tag = isMage ? $" [{Tr("TM_MageTag", "Mage")}]" : "";
                opts.Add(new FloatMenuOption($"{c.LabelShortCap}{tag}", () =>
                {
                    List<Thing> implants = ArcaneImplanterCatalog.FindAvailableImplantItems(map, c, Props.allowHighTier);
                    if (implants.Count == 0)
                    {
                        Messages.Message(Tr("TM_ArcaneImplanter_NoImplantsFound", "No compatible implants found in colony stockpiles."), MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    OpenImplantPickerMenu(c, implants);
                }));
            }
            Find.WindowStack?.Add(new FloatMenu(opts));
        }

        private void OpenImplantPickerMenu(Pawn caster, List<Thing> implants)
        {
            var opts = new List<FloatMenuOption>();
            for (int i = 0; i < implants.Count; i++)
            {
                Thing imp = implants[i];
                if (!ArcaneImplanterCatalog.TryGetEntries(imp.def, Props.allowHighTier, out List<ArcaneImplantEntry> entries))
                    continue;

                ArcaneImplantEntry primary = entries[0];
                opts.Add(new FloatMenuOption(
                    $"{imp.def.LabelCap} → {primary.HediffDef.LabelCap}",
                    () => OpenTargetAndPartMenu(caster, imp, entries),
                    imp.def));
            }
            if (opts.Count > 0)
                Find.WindowStack?.Add(new FloatMenu(opts));
        }

        private void OpenTargetAndPartMenu(Pawn caster, Thing implantThing, List<ArcaneImplantEntry> entries)
        {
            Map map = caster.MapHeld ?? parent.MapHeld;
            if (map == null) return;

            List<Pawn> recipients = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && (p.IsColonist || p.IsPrisonerOfColony || p.IsSlaveOfColony)
                    && caster.CanReach(p, PathEndMode.Touch, Danger.Deadly))
                .OrderByDescending(p => p.IsColonist)
                .ThenBy(p => p.LabelShortCap)
                .ToList();

            var opts = new List<FloatMenuOption>();
            for (int pIdx = 0; pIdx < recipients.Count; pIdx++)
            {
                Pawn target = recipients[pIdx];
                List<BodyPartRecord> allBodyParts = target.RaceProps?.body?.AllParts;
                if (allBodyParts == null) continue;

                for (int eIdx = 0; eIdx < entries.Count; eIdx++)
                {
                    ArcaneImplantEntry entry = entries[eIdx];
                    List<BodyPartRecord> validParts = ArcaneImplanterCatalog.GetValidTargetParts(target, entry);
                    for (int bIdx = 0; bIdx < validParts.Count; bIdx++)
                    {
                        BodyPartRecord part = validParts[bIdx];
                        int partIndex = allBodyParts.IndexOf(part);
                        if (partIndex < 0) continue;

                        string partState = target.health.hediffSet.PartIsMissing(part)
                            ? $" [{Tr("TM_ArcaneImplanter_RestoreMissing", "Restore missing!")}]"
                            : DescribeExistingPartState(target, part);

                        opts.Add(new FloatMenuOption(
                            $"{target.LabelShortCap} — {part.LabelCap}{partState}",
                            () => TM_SyncedCommands.OrderArcaneImplanterJob(caster, parent, implantThing, target, partIndex)));
                    }
                }
            }

            if (opts.Count == 0)
            {
                Messages.Message(Tr("TM_ArcaneImplanter_NoValidRecipient", "No reachable colonist has a valid body part for {0}.", implantThing.LabelCap), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack?.Add(new FloatMenu(opts));
        }

        private static string DescribeExistingPartState(Pawn target, BodyPartRecord part)
        {
            Hediff artificial = target.health.hediffSet.hediffs
                .FirstOrDefault(h => h.Part == part && h is Hediff_AddedPart);
            if (artificial != null)
                return $" ({Tr("TM_GolemGrimoire_Replaces", "Replaces")} {artificial.LabelCap})";
            return "";
        }
    }

    public class JobDriver_UseArcaneImplanter : JobDriver
    {
        private const TargetIndex ImplanterInd = TargetIndex.A;
        private const TargetIndex ImplantItemInd = TargetIndex.B;
        private const TargetIndex RecipientInd = TargetIndex.C;
        private const int ChannelDurationTicks = 150;

        private Thing ImplanterThing => job.GetTarget(ImplanterInd).Thing;
        private Thing ImplantThing => job.GetTarget(ImplantItemInd).Thing;
        private Pawn Recipient => job.GetTarget(RecipientInd).Pawn;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (ImplanterThing != null && ImplanterThing.Spawned)
            {
                if (!pawn.Reserve(ImplanterThing, job, 1, 1, null, errorOnFailed))
                    return false;
            }
            if (ImplantThing != null && ImplantThing.Spawned)
            {
                if (!pawn.Reserve(ImplantThing, job, 1, 1, null, errorOnFailed))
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
            this.FailOnDestroyedOrNull(ImplanterInd);
            this.FailOnDestroyedOrNull(ImplantItemInd);
            this.FailOnDespawnedNullOrForbidden(RecipientInd);

            // Pick up or touch Implanter if spawned on ground
            yield return Toils_Misc.ThrowColonistAttackingMote(ImplanterInd);
            Toil skipIfImplanterCarried = Toils_Jump.JumpIf(
                Toils_Goto.GotoThing(RecipientInd, PathEndMode.Touch),
                () => false);

            if (ImplanterThing != null && ImplanterThing.Spawned)
            {
                yield return Toils_Goto.GotoThing(ImplanterInd, PathEndMode.ClosestTouch);
                yield return new Toil
                {
                    initAction = () =>
                    {
                        if (ImplanterThing != null && ImplanterThing.Spawned && pawn.inventory?.innerContainer != null)
                        {
                            Thing split = ImplanterThing.SplitOff(1);
                            pawn.inventory.innerContainer.TryAdd(split);
                            job.SetTarget(ImplanterInd, split);
                        }
                    },
                    defaultCompleteMode = ToilCompleteMode.Instant
                };
            }

            if (ImplantThing != null && ImplantThing.Spawned)
            {
                yield return Toils_Goto.GotoThing(ImplantItemInd, PathEndMode.ClosestTouch);
                yield return new Toil
                {
                    initAction = () =>
                    {
                        if (ImplantThing != null && ImplantThing.Spawned && pawn.inventory?.innerContainer != null)
                        {
                            Thing split = ImplantThing.SplitOff(1);
                            pawn.inventory.innerContainer.TryAdd(split);
                            job.SetTarget(ImplantItemInd, split);
                        }
                    },
                    defaultCompleteMode = ToilCompleteMode.Instant
                };
            }

            yield return Toils_Goto.GotoThing(RecipientInd, PathEndMode.Touch);

            Toil channel = Toils_General.WaitWith(RecipientInd, ChannelDurationTicks, useProgressBar: true, maintainPosture: true);
            channel.tickAction = () =>
            {
                if (pawn.IsHashIntervalTick(30) && Recipient?.Map != null)
                {
                    FleckMaker.ThrowMicroSparks(Recipient.DrawPos, Recipient.Map);
                }
            };
            yield return channel;

            yield return new Toil
            {
                initAction = () =>
                {
                    Pawn target = Recipient;
                    Thing implanter = ImplanterThing;
                    Thing implant = ImplantThing;
                    if (target?.RaceProps?.body?.AllParts == null || implanter == null || implant == null)
                        return;

                    int partIdx = job.count;
                    List<BodyPartRecord> parts = target.RaceProps.body.AllParts;
                    if (partIdx < 0 || partIdx >= parts.Count) return;

                    BodyPartRecord part = parts[partIdx];
                    bool allowHigh = implanter.TryGetComp<CompArcaneImplanter>()?.Props.allowHighTier ?? true;
                    string impLabel = implant.LabelCap;
                    if (ArcaneImplanterCatalog.ApplyMagicalImplantation(pawn, target, implanter, implant, part, allowHigh))
                    {
                        Messages.Message(
                            Golems.GolemComponentOrderPlanner.Tr(
                                "TM_ArcaneImplanter_SuccessMsg",
                                "{0} bonded {1} into {2}'s {3} via arcane fusion.",
                                pawn.LabelShortCap, impLabel, target.LabelShortCap, part.Label),
                            target,
                            MessageTypeDefOf.PositiveEvent,
                            false);
                    }
                },
                defaultCompleteMode = ToilCompleteMode.Instant
            };
        }
    }
}
