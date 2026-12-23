using System;
using RimWorld;
using Verse;

namespace TorannMagic.SpellItems
{
    public enum SpellItemKind { Fireball = 0, Heal = 1, Blink = 2, Lightning = 3, Regeneration = 4, CureDisease = 5, Purify = 6, Soothe = 7, Portal = 8, Resurrection = 9, EtherShell = 10, BreachSeal = 11 }

    public sealed class CompProperties_SpellItem : CompProperties
    {
        public SpellItemKind spell;
        public int maxUses = 1;
        public bool requiresEquipped;
        public float range = 20f;
        public int warmupTicks = 60;
        public int cooldownTicks = 120;

        public CompProperties_SpellItem() { compClass = typeof(CompSpellItem); }
    }

    public sealed class CompSpellItem : ThingComp
    {
        private int remainingUses = -1;
        private int readyTick;
        private int nextToken;
        private int activeToken;
        private Pawn activePawn;
        private bool completing;

        public CompProperties_SpellItem Props => (CompProperties_SpellItem)props;
        public int RemainingUses => remainingUses < 0 ? Math.Max(1, Props.maxUses) : remainingUses;
        public int ReadyTick => readyTick;
        public bool IsBusy => activeToken != 0;
        public int ActiveToken => activeToken;
        public Pawn ActivePawn => activePawn;

        public override void PostPostMake()
        {
            base.PostPostMake();
            remainingUses = Math.Max(1, Props.maxUses);
        }

        public bool IsOwnedBy(Pawn pawn)
        {
            if (pawn == null || parent == null || parent.Destroyed || parent.stackCount <= 0) return false;
            return Props.requiresEquipped ? pawn.equipment?.Primary == parent
                : pawn.inventory?.innerContainer?.Contains(parent) == true;
        }

        public string UseRejection(Pawn pawn)
        {
            if (!IsOwnedBy(pawn)) return "TM_SpellItem_NotHeld";
            if (pawn.Spawned != true || pawn.Dead || pawn.Downed || pawn.InMentalState
                || pawn.Faction?.IsPlayer != true || pawn.RaceProps?.Humanlike != true)
                return "TM_SpellItem_CannotUse";
            if (pawn.health?.capacities?.CapableOf(PawnCapacityDefOf.Manipulation) != true)
                return "TM_SpellItem_CannotUse";
            if (RemainingUses <= 0) return "TM_SpellItem_Empty";
            if (readyTick > Find.TickManager.TicksGame) return "TM_SpellItem_Cooldown";
            if (IsBusy) return "TM_SpellItem_Busy";
            if (Factions.MageHunterSuppression.IsBlockedByDevice(pawn)) return "TM_MageHunterPulseBlocksMagic";
            return null;
        }

        public int TryBegin(Pawn pawn)
        {
            if (UseRejection(pawn) != null) return 0;
            nextToken = nextToken == int.MaxValue ? 1 : nextToken + 1;
            activeToken = nextToken;
            activePawn = pawn;
            return activeToken;
        }

        public bool Matches(Pawn pawn, int token)
        {
            return token != 0 && token == activeToken && activePawn == pawn && IsOwnedBy(pawn)
                && RemainingUses > 0 && pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState
                && pawn.Faction?.IsPlayer == true
                && pawn.health?.capacities?.CapableOf(PawnCapacityDefOf.Manipulation) == true;
        }

        public void InvalidateCast()
        {
            if (completing) return;
            activeToken = 0;
            activePawn = null;
        }

        public void Release(Pawn pawn, int token)
        {
            if (completing || activePawn != pawn || activeToken != token) return;
            activeToken = 0;
            activePawn = null;
        }

        public bool TryCommit(Pawn pawn, int token, LocalTargetInfo target)
        {
            if (completing || !Matches(pawn, token) || SpellItemEffects.TargetRejection(pawn, target, Props) != null)
                return false;
            completing = true;
            try
            {
                if (!SpellItemEffects.TryApply(pawn, target, Props)) return false;
                if (AetherFlow.AetherFlowToggleUtility.IsEnabled && pawn.Map != null)
                {
                    var flow = AetherFlow.MapComponent_AetherFlow.For(pawn.Map);
                    var solver = flow?.Solver;
                    if (solver != null && solver.InBounds(pawn.Position.x, pawn.Position.z))
                    {
                        int idx = solver.CellToIndex(pawn.Position.x, pawn.Position.z);
                        solver.ConsumeDensityImmediate(idx, 0.08f);
                    }
                }
                remainingUses = RemainingUses - 1;
                readyTick = Find.TickManager.TicksGame + Math.Max(0, Props.cooldownTicks);
                activeToken = 0;
                activePawn = null;
                if (Props.maxUses == 1)
                {
                    if (parent.stackCount > 1)
                    {
                        parent.stackCount--;
                        remainingUses = 1;
                    }
                    else parent.Destroy(DestroyMode.Vanish);
                }
                else if (remainingUses == 0) parent.Destroy(DestroyMode.Vanish);
                return true;
            }
            finally
            {
                completing = false;
                Release(pawn, token);
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref remainingUses, "spellItemUses", -1);
            Scribe_Values.Look(ref readyTick, "spellItemReadyTick", 0);
            Scribe_Values.Look(ref nextToken, "spellItemNextToken", 0);
            Scribe_Values.Look(ref activeToken, "spellItemActiveToken", 0);
            Scribe_References.Look(ref activePawn, "spellItemCaster");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                remainingUses = Math.Min(RemainingUses, Math.Max(1, Props.maxUses));
                if (activePawn == null || !IsOwnedBy(activePawn))
                {
                    activeToken = 0;
                    activePawn = null;
                }
            }
        }

        public override bool AllowStackWith(Thing other)
        {
            if (Props.requiresEquipped || Props.maxUses != 1 || IsBusy) return false;
            CompSpellItem comp = SpellItemCasting.Comp(other);
            return comp != null && !comp.IsBusy && comp.RemainingUses == RemainingUses && comp.readyTick == readyTick;
        }

        public override void PostSplitOff(Thing piece)
        {
            base.PostSplitOff(piece);
            CompSpellItem copy = SpellItemCasting.Comp(piece);
            if (copy != null)
            {
                copy.remainingUses = RemainingUses;
                copy.readyTick = readyTick;
                copy.nextToken = nextToken;
                copy.activeToken = 0;
                copy.activePawn = null;
            }
            activeToken = 0;
            activePawn = null;
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            activeToken = 0;
            activePawn = null;
        }

        public const int MagicytePerStaffCharge = 15;

        public bool CanRechargeStaff(out int missingCharges, out int magicyteNeeded)
        {
            missingCharges = 0;
            magicyteNeeded = 0;
            if (!Props.requiresEquipped || Props.maxUses <= 1 || IsBusy || parent == null || parent.Destroyed)
                return false;
            int cur = RemainingUses;
            if (cur <= 0 || cur >= Props.maxUses)
                return false;
            missingCharges = Props.maxUses - cur;
            magicyteNeeded = missingCharges * MagicytePerStaffCharge;
            return true;
        }

        public int TryRechargeWithMagicyte(Pawn pawn, Thing explicitMagicyte = null)
        {
            if (pawn == null || pawn.Dead || !CanRechargeStaff(out int missing, out _))
                return 0;

            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            if (magDef == null) return 0;

            var sources = new System.Collections.Generic.List<Thing>();
            if (explicitMagicyte != null && !explicitMagicyte.Destroyed && explicitMagicyte.def == magDef && explicitMagicyte.stackCount > 0)
            {
                sources.Add(explicitMagicyte);
            }
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (Thing t in pawn.inventory.innerContainer)
                    if (t != null && !t.Destroyed && t.def == magDef && t.stackCount > 0 && !sources.Contains(t))
                        sources.Add(t);
            }
            if (pawn.Map?.listerThings != null)
            {
                foreach (Thing t in pawn.Map.listerThings.ThingsOfDef(magDef))
                {
                    if (t != null && t.Spawned && !t.Destroyed && t.stackCount > 0
                        && (t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden != true
                        && !sources.Contains(t))
                        sources.Add(t);
                }
            }

            int totalAvailable = 0;
            for (int i = 0; i < sources.Count; i++) totalAvailable += sources[i].stackCount;
            int chargesAfforded = System.Math.Min(missing, totalAvailable / MagicytePerStaffCharge);
            if (chargesAfforded <= 0) return 0;

            int toConsume = chargesAfforded * MagicytePerStaffCharge;
            for (int i = 0; i < sources.Count && toConsume > 0; i++)
            {
                Thing st = sources[i];
                int take = System.Math.Min(toConsume, st.stackCount);
                if (take <= 0) continue;
                st.SplitOff(take).Destroy(DestroyMode.Vanish);
                toConsume -= take;
            }
            remainingUses = System.Math.Min(Props.maxUses, RemainingUses + chargesAfforded);
            return chargesAfforded;
        }

        public override System.Collections.Generic.IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;
            if (!CanRechargeStaff(out int missing, out int magNeeded)) yield break;
            Pawn wearer = (parent?.ParentHolder as Pawn_EquipmentTracker)?.pawn
                ?? parent?.Map?.mapPawns?.FreeColonistsSpawned?.FirstOrDefault(p => p != null);
            if (wearer == null) yield break;

            string label = LanguageDatabase.activeLanguage != null && "TM_SpellStaff_Recharge".CanTranslate()
                ? "TM_SpellStaff_Recharge".Translate(RemainingUses, Props.maxUses).ToString()
                : $"Recharge Staff ({RemainingUses}/{Props.maxUses})";
            string desc = LanguageDatabase.activeLanguage != null && "TM_SpellStaff_RechargeDesc".CanTranslate()
                ? "TM_SpellStaff_RechargeDesc".Translate(MagicytePerStaffCharge, magNeeded).ToString()
                : $"Restore spent staff charges using {MagicytePerStaffCharge} Raw Magicyte per charge ({magNeeded} Magicyte for full +{missing} charges).";

            yield return new Command_Action
            {
                defaultLabel = label,
                defaultDesc = desc,
                icon = TorannMagicDefOf.RawMagicyte?.uiIcon ?? TexCommand.ForbidOff,
                action = () => TM_SyncedCommands.RechargeSpellStaff(wearer, parent)
            };
        }

        public override System.Collections.Generic.IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.CompFloatMenuOptions(selPawn)) yield return o;
            if (selPawn == null || !selPawn.IsColonistPlayerControlled || !CanRechargeStaff(out int missing, out int magNeeded))
                yield break;
            string label = LanguageDatabase.activeLanguage != null && "TM_SpellStaff_RechargeMenu".CanTranslate()
                ? "TM_SpellStaff_RechargeMenu".Translate(parent.LabelShort, missing, magNeeded).ToString()
                : $"Recharge {parent.LabelShort} (+{missing} charges, up to {magNeeded} Raw Magicyte)";
            yield return new FloatMenuOption(label, () => TM_SyncedCommands.RechargeSpellStaff(selPawn, parent));
        }

        public override string CompInspectStringExtra()
        {
            return "TM_SpellItem_Uses".Translate(RemainingUses, Math.Max(1, Props.maxUses));
        }
    }
}
