using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;
using System.Diagnostics;
using UnityEngine;
using RimWorld;


namespace TorannMagic
{
    public class Building_TMPortal : Building
    {
        private bool isPaired = false;
        private Map portalDestinationMap = null;
        private IntVec3 portalDestinationPosition = IntVec3.Invalid;
        private float arcaneEnergyCur = 0;
        private float arcaneEnergyMax = 1;
        private float launchDistance;
        private int maxLaunchDistance = 999;
        private float portalEnergyCost = .02f;

        private static readonly Vector2 BarSize = new Vector2(1.2f, 0.2f);
        private static List<IntVec3> portableCells = new List<IntVec3>();

        [StaticConstructorOnStartup]
        private static class PortalMaterials
        {
            internal static readonly Material Portal1 = MaterialPool.MatFrom("Motes/portal_swirl1", false);
            internal static readonly Material Portal2 = MaterialPool.MatFrom("Motes/portal_swirl2", false);
            internal static readonly Material Portal3 = MaterialPool.MatFrom("Motes/portal_swirl3", false);
            internal static readonly Material Portal4 = MaterialPool.MatFrom("Motes/portal_swirl4", false);
            internal static readonly Material Portal5 = MaterialPool.MatFrom("Motes/portal_swirl5", false);
        }
        private int matRng = 0;
        private float matMagnitude = 0;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<bool>(ref this.isPaired, "isPaired", false, false);
            Scribe_Values.Look<float>(ref this.arcaneEnergyCur, "arcaneEnergyCur", 0f, false);
            Scribe_Values.Look<float>(ref this.arcaneEnergyMax, "arcaneEnergyMax", 0f, false);
            Scribe_References.Look<Map>(ref this.portalDestinationMap, "portalDestinationMap", false);
            //Scribe_Values.Look<Map>(ref this.portalDestinationMap, "portalDestinationMap", null, false);
            Scribe_Values.Look<IntVec3>(ref this.portalDestinationPosition, "portalDestinationPosition", IntVec3.Invalid, false);
        }

        //public Map Map
        //{
        //    get
        //    {
        //        if ((int)this.mapIndexOrState >= 0)
        //        {
        //            return Find.Maps[(int)this.mapIndexOrState];
        //        }
        //        return null;
        //    }
        //}
   //     Scribe_Values.Look<sbyte>(ref this.mapIndexOrState, "map", -1, false);
			//if (Scribe.mode == LoadSaveMode.LoadingVars && (int) this.mapIndexOrState >= 0)

   //         {
   //         this.mapIndexOrState = -1;
   //     }

        public IEnumerable<IntVec3> PortableCells
        {
            get
            {
                return Building_TMPortal.PortableCellsAround(base.InteractionCell, base.Map);
            }
        }

        public bool IsPaired
        {
            get
            {
                return isPaired;
            }
            set
            {
                isPaired = value;
            }
        }
        public Map PortalDestinationMap
        {
            get
            {
                return portalDestinationMap;
                //if((int)this.portalDestinationMap >=0)
                //{
                //    return Find.Maps[(int)this.portalDestinationMap];
                //}
                //return null;
            }
            set
            {
                portalDestinationMap = value;
            }
        }
        
        public IntVec3 PortalDestinationPosition
        {
            get
            {
                return portalDestinationPosition;
            }
            set
            {
                portalDestinationPosition = value;
            }
        }

        public float ArcaneEnergyCur
        {
            get
            {
                return arcaneEnergyCur;
            }
            set
            {
                arcaneEnergyCur = value;
            }
        }

        public int LaunchDistance
        {
            get
            {
                return (int)(this.arcaneEnergyCur * 100 * this.arcaneEnergyMax);
            }
        }

        public int MaxLaunchDistance
        {
            get
            {
                return this.maxLaunchDistance;
            }
        }

        public float PortalEnergyCost
        {
            get
            {
                return this.portalEnergyCost;
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            LessonAutoActivator.TeachOpportunity(ConceptDef.Named("TM_Portals"), OpportunityType.GoodToKnow);
        }

        [DebuggerHidden]
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (DesignatorUtility.FindAllowedDesignator<Designator_ZoneAddStockpile_Resources>() != null)
            {
                yield return new Command_Action
                {
                    action = new Action(this.MakeMatchingStockpile),
                    hotKey = KeyBindingDefOf.Misc3,
                    defaultDesc = "TM_CommandMakePortalStockpileDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Designators/ZoneCreate_Stockpile", true),
                    defaultLabel = "TM_CommandMakePortalStockpileLabel".Translate()
                };
            }
            if (isPaired && PortalDestinationMap != null && PortalDestinationPosition.IsValid)
            {
                yield return new Command_Action
                {
                    defaultLabel = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_JumpDestLabel", "Jump to Exit"),
                    defaultDesc = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_JumpDestDesc", "Move camera to the paired portal destination."),
                    icon = ContentFinder<Texture2D>.Get("UI/recall", false) ?? ContentFinder<Texture2D>.Get("UI/teleport", true),
                    action = () => CameraJumper.TryJump(new RimWorld.Planet.GlobalTargetInfo(PortalDestinationPosition, PortalDestinationMap))
                };
            }
            if (isPaired && base.Faction == Faction.OfPlayer && Spawned)
            {
                yield return new Command_Action
                {
                    defaultLabel = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_ChargeGizmoLabel", "Charge Portal ({0}%)", Mathf.RoundToInt(arcaneEnergyCur * 100f)),
                    defaultDesc = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_ChargeGizmoDesc", "Assign a colony mage to channel mana into this portal (5% charge per trip, 10% for stockpile transfer)."),
                    icon = ContentFinder<Texture2D>.Get("UI/transfermana", false) ?? ContentFinder<Texture2D>.Get("UI/siphonmana", true),
                    action = () => OpenPortalMageFloatMenu("ChargePortal", requireMana: 0.05f)
                };

                Command_Action sendStockpileCmd = new Command_Action
                {
                    defaultLabel = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_SendStockpileLabel", "Teleport Stockpile"),
                    defaultDesc = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_SendStockpileDesc", "Teleport items stored in the portal's stockpile zone to the paired destination (requires at least 10% charge)."),
                    icon = ContentFinder<Texture2D>.Get("UI/foldreality", false) ?? ContentFinder<Texture2D>.Get("UI/teleport", true),
                    action = () => OpenPortalMageFloatMenu("PortalStockpile", requireMana: 0f, allowNonMage: true)
                };
                if (arcaneEnergyCur < 0.1f)
                {
                    sendStockpileCmd.Disable(Golems.GolemComponentOrderPlanner.Tr("TM_Portal_Need10PctCharge", "Requires at least 10% portal charge"));
                }
                yield return sendStockpileCmd;

                yield return new Command_Action
                {
                    defaultLabel = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_SeverLabel", "Close Portal"),
                    defaultDesc = Golems.GolemComponentOrderPlanner.Tr("TM_Portal_SeverDesc", "Assign a colony mage to sever this portal's active link."),
                    icon = ContentFinder<Texture2D>.Get("UI/dispel", false) ?? TexCommand.ClearPrioritizedWork,
                    action = () => OpenPortalMageFloatMenu("DeactivatePortal", requireMana: 0f)
                };
            }
        }

        private void OpenPortalMageFloatMenu(string jobDefName, float requireMana, bool allowNonMage = false)
        {
            if (Map?.mapPawns?.FreeColonistsSpawned == null) return;
            var opts = new List<FloatMenuOption>();
            foreach (Pawn p in Map.mapPawns.FreeColonistsSpawned)
            {
                if (p == null || p.Dead || p.Downed) continue;
                CompAbilityUserMagic comp = p.GetCompAbilityUserMagic();
                if (!allowNonMage && (comp == null || !comp.IsMagicUser)) continue;
                if (!p.CanReach(this, PathEndMode.InteractionCell, Danger.Some)) continue;
                if (!allowNonMage && requireMana > 0f && (comp.Mana == null || comp.Mana.CurLevel < requireMana)) continue;

                Pawn captured = p;
                string extra = (!allowNonMage && comp?.Mana != null) ? $" ({comp.Mana.CurLevel * 100f:F0} MP)" : "";
                opts.Add(new FloatMenuOption(captured.LabelShortCap + extra, () =>
                {
                    TM_SyncedCommands.PortalDispatchJob(captured, this, jobDefName);
                }));
            }
            if (opts.Count == 0)
            {
                Messages.Message(
                    Golems.GolemComponentOrderPlanner.Tr("TM_Portal_NoCapableMage", "No reachable colonist mage available for this portal command."),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (opts.Count == 1)
            {
                opts[0].action();
                return;
            }
            Find.WindowStack?.Add(new FloatMenu(opts));
        }

        public override string GetInspectString()
        {
            var sb = new System.Text.StringBuilder();
            string baseStr = Current.Game?.questManager != null ? base.GetInspectString() : InspectStringPartsFromComps();
            if (!string.IsNullOrEmpty(baseStr))
                sb.AppendLine(baseStr);

            int chargePct = Mathf.RoundToInt(arcaneEnergyCur * 100f);
            int trips = Mathf.FloorToInt((arcaneEnergyCur + 0.0001f) / 0.05f);
            sb.AppendLine(Golems.GolemComponentOrderPlanner.Tr(
                "TM_PortalInspect_Charge",
                "Arcane charge: {0}% ({1} travel jumps ready)",
                chargePct, trips));

            if (isPaired && PortalDestinationMap != null)
            {
                string destLabel = PortalDestinationMap.Parent?.LabelCap ?? ("Map #" + PortalDestinationMap.uniqueID);
                sb.AppendLine(Golems.GolemComponentOrderPlanner.Tr(
                    "TM_PortalInspect_Linked",
                    "Linked destination: {0} {1}",
                    destLabel, PortalDestinationPosition.ToString()));
            }
            else
            {
                sb.AppendLine(Golems.GolemComponentOrderPlanner.Tr(
                    "TM_PortalInspect_Unlinked",
                    "Unlinked — select an Arcanist trained in Fold Reality to pair."));
            }

            return GenText.TrimEndNewlines(sb.ToString());
        }

        private void MakeMatchingStockpile()
        {
            Designator des = DesignatorUtility.FindAllowedDesignator<Designator_ZoneAddStockpile_Resources>();
            des.DesignateMultiCell(from c in this.PortableCells
                                   where des.CanDesignateCell(c).Accepted
                                   select c);
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn myPawn)
        {
            List<FloatMenuOption> list = new List<FloatMenuOption>();
            CompAbilityUserMagic comp = myPawn.GetCompAbilityUserMagic();
            if (!myPawn.CanReach(this, PathEndMode.InteractionCell, Danger.Some, false, false, TraverseMode.ByPawn))
            {
                list.Add(new FloatMenuOption("CannotUseNoPath".Translate(), null, MenuOptionPriority.Default, null, null, 0f, null, null));
            }
            else
            {

                if (!isPaired)
                {
                    if (comp.spell_FoldReality || comp.MagicData.MagicPowersA.FirstOrDefault((MagicPower x) => x.abilityDef == TorannMagicDefOf.TM_FoldReality).learned)
                    {
                        if (comp.Mana.CurLevel >= .7f)
                        {
                            list.Add(new FloatMenuOption("TM_SelectPortalDestination".Translate(), delegate
                            {
                                Job job = new Job(TorannMagicDefOf.PortalDestination, this);
                                myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                            }, MenuOptionPriority.Default, null, null, 0f, null, null));
                        }
                        else
                        {
                            list.Add(new FloatMenuOption("TM_NeedManaToActivatePortal".Translate(
                                comp.Mana.CurInstantLevel.ToString("0.000")
                            ), null, MenuOptionPriority.Default, null, null, 0f, null, null));
                        }
                    }
                    else
                    {
                        list.Add(new FloatMenuOption("TM_PortalNoGatewayLearned".Translate(
                            myPawn.LabelShort
                        ), null, MenuOptionPriority.Default, null, null, 0f, null, null));
                    }
                }
                if (isPaired && this.arcaneEnergyCur >= .05f)
                {
                    list.Add(new FloatMenuOption("TM_UsePortal".Translate(), delegate
                    {
                        Job job = new Job(TorannMagicDefOf.UsePortal, this);
                        Map destinationMap = this.PortalDestinationMap;
                        IntVec3 destinationCell = this.PortalDestinationPosition;
                        Odyssey.ManualTravelSafety.Submit(myPawn, job, destinationMap, destinationCell, true,
                            () => this.Spawned && this.IsPaired && this.arcaneEnergyCur >= .05f && myPawn.Spawned
                                && myPawn.Map == this.Map && this.PortalDestinationMap == destinationMap
                                && this.PortalDestinationPosition == destinationCell,
                            () => myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc));
                    }, MenuOptionPriority.Default, null, null, 0f, null, null));
                }
                if (isPaired && comp.IsMagicUser)
                {
                    list.Add(new FloatMenuOption("TM_ChargePortal".Translate(
                            Mathf.RoundToInt(this.arcaneEnergyCur * 100)
                        ), delegate
                    {
                        Job job = new Job(TorannMagicDefOf.ChargePortal, this);
                        myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }, MenuOptionPriority.Default, null, null, 0f, null, null));
                }
                if (isPaired && this.arcaneEnergyCur >= .1f)
                {
                    list.Add(new FloatMenuOption("TM_PortalStockpile".Translate(), delegate
                    {
                        Job job = new Job(TorannMagicDefOf.PortalStockpile, this);
                        myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }, MenuOptionPriority.Default, null, null, 0f, null, null));
                }
                if (isPaired && comp.IsMagicUser)
                {
                    list.Add(new FloatMenuOption("TM_DeactivatePortal".Translate(), delegate
                    {
                        Job job = new Job(TorannMagicDefOf.DeactivatePortal, this);
                        myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }, MenuOptionPriority.Default, null, null, 0f, null, null));
                }
            }
            return list;
        }

        public static List<IntVec3> PortableCellsAround(IntVec3 pos, Map map)
        {
            Building_TMPortal.portableCells.Clear();
            if (!pos.InBoundsWithNullCheck(map))
            {
                return Building_TMPortal.portableCells;

            }
            Region region = pos.GetRegion(map, RegionType.Set_Passable);
            if (region == null)
            {
                return Building_TMPortal.portableCells;
            }
            RegionTraverser.BreadthFirstTraverse(region, (Region from, Region r) => r.door == null, delegate (Region r)
            {
                foreach (IntVec3 current in r.Cells)
                {
                    if (current.InHorDistOf(pos, 2.4f))
                    {
                        Building_TMPortal.portableCells.Add(current);
                    }
                }
                return false;
            }, 13, RegionType.Set_Passable);
            return Building_TMPortal.portableCells;
        }

        protected override void Tick()
        {
            if (Find.TickManager.TicksGame % 10 == 0)
            {
                this.matRng = Rand.RangeInclusive(0, 4);
                this.matMagnitude = Math.Min(matMagnitude, 1f);
                this.matMagnitude = Math.Max(matMagnitude, 0f);
                this.matMagnitude = 3 * this.arcaneEnergyCur;

                if (this.IsPaired && this.arcaneEnergyCur >= .05f && this.Map != null)
                {
                    IntVec3 center = this.InteractionCell;
                    int cellCount = GenRadial.NumCellsInRadius(3f);
                    for (int i = 0; i < cellCount; i++)
                    {
                        IntVec3 curCell = center + GenRadial.RadialPattern[i];
                        if (curCell.InBoundsWithNullCheck(this.Map) && curCell.IsValid)
                        {
                            Pawn interactingPawn = curCell.GetFirstPawn(this.Map);
                            if (interactingPawn != null)
                            {
                                if (interactingPawn.CurJob?.def == TorannMagicDefOf.UsePortal
                                    && interactingPawn.CurJob.targetA.Thing == this && this.IsPaired && this.arcaneEnergyCur >= .05f)
                                {
                                    try
                                    {
                                        if (PortalPawn(interactingPawn)) this.arcaneEnergyCur -= .05f;
                                        else interactingPawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                                    }
                                    catch
                                    {
                                        if (!interactingPawn.Spawned)
                                        {
                                            GenSpawn.Spawn(interactingPawn, this.InteractionCell, this.Map);
                                            Messages.Message("TM_PortalFailed".Translate(
                                                    interactingPawn.LabelShort
                                                ), MessageTypeDefOf.RejectInput);

                                        }
                                        this.IsPaired = false;                                    
                                    }

                                }
                            }
                        }
                    }
                }
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);

            if (this.isPaired)
            {
                if (Visuals.TM_WaylithShaderEngine.UseGpuShaders)
                {
                    float r = Mathf.Clamp(matMagnitude * 0.46f, 1.35f, 2.65f);
                    if (Visuals.TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                        base.DrawPos, r, Visuals.TM_GpuZoneMode.DimensionalPortalVortex, 1.0f,
                        new Color(0.34f, 0.72f, 1.00f), new Color(0.84f, 0.56f, 1.00f),
                        alpha: 0.94f, underPawns: false, timeOffset: (thingIDNumber & 63) * 0.21f))
                    {
                        return;
                    }
                }
                Vector3 vector = base.DrawPos;
                vector.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);
                Vector3 s = new Vector3(matMagnitude, matMagnitude, matMagnitude);
                Matrix4x4 matrix = default(Matrix4x4);
                float angle = 0f;
                matrix.SetTRS(vector, Quaternion.AngleAxis(angle, Vector3.up), s);
                if (matRng == 0)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, PortalMaterials.Portal1, 0);
                }
                else if (matRng == 1)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, PortalMaterials.Portal2, 0);
                }
                else if (matRng == 2)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, PortalMaterials.Portal3, 0);
                }
                else if (matRng == 3)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, PortalMaterials.Portal4, 0);
                }
                else
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, PortalMaterials.Portal5, 0);
                }
            }
        }

        private bool PortalPawn(Pawn pawn)
        {
            if (!Odyssey.ManualTravelSafety.CanComplete(pawn, this.PortalDestinationMap, this.PortalDestinationPosition)) return false;
            Map destinationMap = this.PortalDestinationMap;
            IntVec3 destinationCell = this.PortalDestinationPosition;
            try
            {
                pawn.DeSpawn();
                GenSpawn.Spawn(pawn, destinationCell, destinationMap);
            }
            catch
            {
                if (!pawn.Spawned || pawn.Map != destinationMap || pawn.Position != destinationCell) throw;
            }
            bool moved = pawn.Spawned && pawn.Map == destinationMap && pawn.Position == destinationCell;
            if (moved)
            {
                // A presentation failure must never prevent the successful travel's native payment.
                try
                {
                    this.GetComp<Visuals.CompLegacyBuildingEffects>()?.NotifyTeleport(Find.TickManager.TicksGame);
                    NotifyDestinationPortal(destinationMap, destinationCell);
                }
                catch (Exception exception) { Compatibility.TM_Log.Warning("Teleport", "Portal travel completed; rune effect failed: " + exception); }
                try
                {
                    TM_MoteMaker.ThrowCastingMote(pawn.DrawPos, pawn.Map, Rand.Range(1.2f, 2f));
                    FleckMaker.ThrowHeatGlow(pawn.Position, pawn.Map, 1.6f);
                    if (Map != null)
                    {
                        Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                            Map, InteractionCell.ToVector3Shifted(), 1.35f, 0.52f, Visuals.TM_VisualSchool.Arcane,
                            new Color(0.36f, 0.74f, 1.00f), new Color(0.86f, 0.58f, 1.00f),
                            alphaScale: 0.96f, impactMode: Visuals.TM_GpuImpactMode.DimensionalRift, symmetry: 4f, twist: -1.2f);
                    }
                    Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                        destinationMap, pawn.DrawPos, 1.45f, 0.58f, Visuals.TM_VisualSchool.Arcane,
                        new Color(0.36f, 0.74f, 1.00f), new Color(0.86f, 0.58f, 1.00f),
                        alphaScale: 0.98f, impactMode: Visuals.TM_GpuImpactMode.DimensionalRift, symmetry: 4f, twist: 1.2f);
                }
                catch (Exception exception) { Compatibility.TM_Log.Warning("Teleport", "Portal travel completed; visual effect failed: " + exception); }
            }
            return moved;
        }

        private void NotifyDestinationPortal(Map destinationMap, IntVec3 destinationCell)
        {
            // Native portals store a destination cell, not a partner reference. Resolve only at
            // the successful event, and only a reciprocal portal at this exact interaction cell.
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    IntVec3 cell = destinationCell + new IntVec3(x, 0, z);
                    if (!cell.InBounds(destinationMap)) continue;
                    var candidate = cell.GetEdifice(destinationMap) as Building_TMPortal;
                    if (candidate == null || candidate == this || candidate.InteractionCell != destinationCell
                        || !candidate.IsPaired || candidate.PortalDestinationMap != Map
                        || candidate.PortalDestinationPosition != InteractionCell) continue;
                    candidate.GetComp<Visuals.CompLegacyBuildingEffects>()?.NotifyTeleport(Find.TickManager.TicksGame);
                    return;
                }
        }
    }
}
