using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public class TMPawnGolem : TMPawnSummoned
    {

        public void ToggleRangedAttacks()
        {
            rangedToggle = !rangedToggle;
            if (rangedToggle)
            {
                this.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }
        public Material frameMatInt = null;
        public List<DrawMesh> drawQueue = new List<DrawMesh>();
        public List<GolemDrawClass> drawTempMesh = new List<GolemDrawClass>();

        public List<GolemVerbTracker> verbList = new List<GolemVerbTracker>();
        public bool rangedToggle = false;
        public float maxAvailableRange = 0;
        public Dictionary<Verb, Command_VerbTarget> verbCommands = null;
        public Command_VerbTarget GetCommandVerbs(Verb verb)
        {
            if (verbCommands == null)
            {
                verbCommands = new Dictionary<Verb, Command_VerbTarget>();
            }
            if (!verbCommands.TryGetValue(verb, out Command_VerbTarget cmd) || cmd == null)
            {
                cmd = CreateVerbTargetCommand(this, verb);
                verbCommands[verb] = cmd;
            }
            else
            {
                ApplyVerbCommandState(cmd, verb);
            }
            return cmd;
        }

        private Command_VerbTarget CreateVerbTargetCommand(Thing ownerThing, Verb verb)
        {
            Command_VerbTarget command_VerbTarget = new Command_VerbTarget();
            ThingStyleDef styleDef = ownerThing.StyleDef;
            command_VerbTarget.defaultDesc = verb.verbProps.label;
            command_VerbTarget.icon = (verb.verbProps.commandIcon != null ? ContentFinder<Texture2D>.Get(verb.verbProps.commandIcon) : ((styleDef != null && styleDef.UIIcon != null) ? styleDef.UIIcon : ownerThing.def.uiIcon));
            command_VerbTarget.iconAngle = ownerThing.def.uiIconAngle;
            command_VerbTarget.iconOffset = ownerThing.def.uiIconOffset;
            command_VerbTarget.tutorTag = "VerbTarget";
            command_VerbTarget.verb = verb;
            ApplyVerbCommandState(command_VerbTarget, verb);
            return command_VerbTarget;
        }

        // Refresh draft/faction/violence state every time the gizmo is retrieved so a
        // command first viewed while undrafted does not stay permanently disabled after drafting.
        public void ApplyVerbCommandState(Command_VerbTarget command_VerbTarget, Verb verb)
        {
            if (command_VerbTarget == null) return;
            command_VerbTarget.Disabled = false;
            command_VerbTarget.disabledReason = null;
            Pawn casterPawn = verb?.CasterPawn ?? this;
            if (this.Faction != Faction.OfPlayer)
            {
                command_VerbTarget.Disable("CannotOrderNonControlled".Translate());
            }
            else if (this.WorkTagIsDisabled(WorkTags.Violent))
            {
                command_VerbTarget.Disable("IsIncapableOfViolence".Translate(casterPawn.LabelShort, casterPawn));
            }
            else if (!this.Drafted)
            {
                command_VerbTarget.Disable("IsNotDrafted".Translate(casterPawn.LabelShort, casterPawn));
            }
        }

        private List<Verb> validRangedVerbs = new List<Verb>();
        public List<Verb> ValidRangedVerbs(bool forceUpdate = false)
        {
            if(forceUpdate)
            {
                validRangedVerbs = new List<Verb>();
                validRangedVerbs.Clear();
                foreach(TM_GolemUpgrade gu in Golem.Upgrades)
                {
                    if(gu.golemUpgradeDef.verbProjectile != null && gu.currentLevel > 0 && gu.enabled)
                    {
                        BodyPartRecord bpr = this.RaceProps.body.AllParts.FirstOrDefault(x => x.def == gu.golemUpgradeDef.bodypart);
                        if(bpr != null && !health.hediffSet.PartIsMissing(bpr))
                        {
                            foreach(Verb v in this.VerbTracker.AllVerbs.Where(x => x.verbProps.hasStandardCommand && x.verbProps.range >= 2 && x.verbProps.defaultProjectile != null))
                            {
                                if(this.RaceProps.body.AllParts.Where(x => x.groups.Contains(v.verbProps.linkedBodyPartsGroup)).Contains(bpr) && v.verbProps.defaultProjectile == gu.golemUpgradeDef.verbProjectile && !validRangedVerbs.Contains(v))
                                {
                                    this.maxAvailableRange = maxAvailableRange < v.verbProps.range ? v.verbProps.range : this.maxAvailableRange;
                                    validRangedVerbs.Add(v);
                                }                                
                            }
                        }
                    }
                }
                if (validRangedVerbs.Count > 1)
                    validRangedVerbs.Sort((a, b) => a.verbProps.commonality.CompareTo(b.verbProps.commonality));
            }
            return validRangedVerbs;
        }

        public Verb GetBestVerb
        {
            get
            {
                List<Verb> validVerbs = ValidRangedVerbs();
                if (validVerbs == null) return null;
                for (int i = 0; i < validVerbs.Count; i++)
                {
                    Verb v = validVerbs[i];
                    if((Golem.HasEnergyForAbilities || v.verbProps.consumeFuelPerShot == 0) && Golem.Energy.CurLevel > v.verbProps.consumeFuelPerShot)
                    {
                        if ((v.LastShotTick + (v.verbProps.defaultCooldownTime * 60f)) < Find.TickManager.TicksGame)
                        {                            
                            return v;
                        }
                    }
                }
                return null;
            }
        }

        private CompGolem cachedCompGolem;
        public CompGolem Golem
        {
            get
            {
                if (cachedCompGolem == null) cachedCompGolem = this.TryGetComp<CompGolem>();
                return cachedCompGolem;
            }
        }

        private TM_GolemDef golemDef = null;
        public TM_GolemDef GolemDef
        {
            get
            {
                if (golemDef == null) golemDef = TM_GolemUtility.GetGolemDefFromThing(this);
                return golemDef;
            }
        }

        public virtual Vector3 EyeVector
        {
            get
            {
                Vector3 pos = this.DrawPos;
                pos.y += 1f;
                if (this.Rotation == Rot4.North)
                {
                    pos.z += .95f;
                    pos.y += -2f;
                    return pos;
                }
                else if (this.Rotation == Rot4.West)
                {
                    pos.z += .95f;
                    pos.x += -.77f;
                    return pos;
                }
                else if (this.Rotation == Rot4.East)
                {
                    pos.z += .95f;
                    pos.x += .77f;
                    return pos;
                }
                else
                {
                    pos.z += .88f;
                    return pos;
                }
            }
        }

        public bool showDormantPosition = false;
        public bool drawTickFlag = false;
        public virtual bool ShouldDrawTick => this.CurJobDef == TorannMagicDefOf.JobDriver_GolemAttackStatic && drawTickFlag;

        public Verb activeVerb;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref activeVerb, "activeVerb");
            Scribe_Values.Look(ref rangedToggle, "rangedToggle");
            Scribe_Values.Look(ref showDormantPosition, "showDormantPosition", false);
            Scribe_Collections.Look(ref knownWorkTypes, "knownWorkTypes", LookMode.Value);
        }

        // Names of the work types this golem already had at its last wake-up; null in older saves
        private List<string> knownWorkTypes = null;

        // Older versions gave golems a colonist's work before they were ever awake. A comp ages only while its golem is
        // awake, so a resting golem of age 0 has never been: it gets its own defaults like a new one.
        public void ForgetWorkFromBeforeFirstWaking()
        {
            if (knownWorkTypes == null && Golem?.age == 0) this.workSettings = null;
        }

        public TMPawnGolem()
        {
            
        }

        public virtual void PostGolemActivate()
        {
            // a load keeps the saved priorities and skills
            if (Golem.JustLoaded)
            {
                if (knownWorkTypes == null) RememberWorkTypes(false);
                TurnOffOtherWork();
                return;
            }
            UpdateGolemWork();
        }

        public virtual void PostGolemDeActivate()
        {

        }

        private static readonly JobGiver_DraftedGolemRangedAttack DraftedRangedJobGiver = new JobGiver_DraftedGolemRangedAttack();

        protected override void Tick()
        {
            if (Spawned && this.drafter == null)
            {
                this.drafter = new Pawn_DraftController(this);
            }
            if (this.abilities == null)
            {
                this.abilities = new Pawn_AbilityTracker(this);
            }
            if (this.guest == null)
            {
                this.guest = new Pawn_GuestTracker(this);
            }
            if(this.story == null)
            {
                this.story = new Pawn_StoryTracker(this);
                this.story.Childhood = TorannMagicDefOf.TM_GolemChildBS;
                this.story.Adulthood = TorannMagicDefOf.TM_GolemAdultBS;
                this.story.title = "Golem";
            }
            EnsureWorkSettings();
            if (this.Spawned && this.Map != null)
            {
                base.Tick();
            }
            if(Downed && !Dead)
            {
                Kill(null, null);
            }
            else if(this.IsHashIntervalTick(67) && this.CurJobDef == JobDefOf.Wait_Combat && ValidRangedVerbs()?.Count > 0)
            {
                Job rangedAttack = DraftedRangedJobGiver.TryGetJob(this);
                if(rangedAttack != null)
                {
                    this.jobs.TryTakeOrderedJob(rangedAttack, JobTag.Misc);
                }
            }
            else if(this.IsHashIntervalTick(321))
            {
                TM_Action.HealAllSickness(this);
            }
            if(ShouldDrawTick)
            {
                DrawGolemTick();
            }
        }

        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            Need rage = this.needs.TryGetNeed(TorannMagicDefOf.TM_GolemRage);           
            if(rage != null)
            {
                rage.CurLevel += dinfo.Amount;
            }
            base.PreApplyDamage(ref dinfo, out absorbed);
        }

        public virtual void DrawGolemTick()
        {

        }

        private static readonly Dictionary<(string path, int rot, int level), Material> UpgradeMaterialCache =
            new Dictionary<(string path, int rot, int level), Material>();

        private static Material GetCachedUpgradeMaterial(string graphicsPath, int rotInt, int level)
        {
            var key = (graphicsPath, rotInt, level);
            if (UpgradeMaterialCache.TryGetValue(key, out Material cached))
            {
                return cached;
            }
            string dirSuffix = rotInt switch
            {
                0 => "_north",
                1 => "_east",
                2 => "_south",
                _ => "_west"
            };
            string levelSuffix = level > 0 ? level.ToString() : "";
            Material resolved = MaterialPool.MatFrom("Golems/" + graphicsPath + dirSuffix + levelSuffix, ShaderDatabase.Transparent, Color.white);
            UpgradeMaterialCache[key] = resolved;
            return resolved;
        }

        List<GolemDrawClass> removeGDC = new List<GolemDrawClass>();
        List<DrawMesh> removeDrawMesh = new List<DrawMesh>();

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (drawQueue.Count > 0)
            {
                removeDrawMesh.Clear();
                foreach (DrawMesh mesh in drawQueue)
                {
                    mesh.Draw();
                    if (mesh.age > mesh.Duration)
                    {
                        removeDrawMesh.Add(mesh);
                    }
                }
                for (int i = 0; i < removeDrawMesh.Count; i++)
                {
                    drawQueue.Remove(removeDrawMesh[i]);
                }
            }
            CompGolem compGolem = Golem;
            foreach (TM_GolemUpgrade gu in compGolem.Upgrades)
            {
                if (gu.currentLevel > 0)
                {
                    if (!(Drafted || CurJobDef == JobDefOf.AttackMelee || CurJobDef == TorannMagicDefOf.JobDriver_GolemAttackStatic) && !gu.golemUpgradeDef.drawUndrafted)
                    {
                        continue;
                    }
                    if (gu.golemUpgradeDef.drawOnlyWhenActive && compGolem.ActiveAbility != null && gu.golemUpgradeDef.ability != compGolem.ActiveAbility.golemAbilityDef)
                    {
                        continue;
                    }
                    if (gu.golemUpgradeDef.drawThing == null && gu.golemUpgradeDef.graphicsPath == null)
                    {
                        continue;
                    }
                    Material mat = null;
                    Vector3 vecOffset = new Vector3(0f, 0f, 0f);
                    int matLevel = gu.golemUpgradeDef.levelIncrementsGraphics ? gu.currentLevel : 0;
                    Rot4 rot = this.Rotation;
                    if (rot == Rot4.North)
                    {
                        if (!gu.golemUpgradeDef.drawNorth) continue;
                        if (gu.golemUpgradeDef.graphicsPath != null)
                        {
                            mat = GetCachedUpgradeMaterial(gu.golemUpgradeDef.graphicsPath, 0, matLevel);
                        }
                        vecOffset = gu.golemUpgradeDef.drawOffsetNorth;
                    }
                    else if (rot == Rot4.West)
                    {
                        if (!gu.golemUpgradeDef.drawWest) continue;
                        if (gu.golemUpgradeDef.graphicsPath != null)
                        {
                            mat = GetCachedUpgradeMaterial(gu.golemUpgradeDef.graphicsPath, 3, matLevel);
                        }
                        vecOffset = gu.golemUpgradeDef.drawOffsetWest;
                    }
                    else if (rot == Rot4.East)
                    {
                        if (!gu.golemUpgradeDef.drawEast) continue;
                        if (gu.golemUpgradeDef.graphicsPath != null)
                        {
                            mat = GetCachedUpgradeMaterial(gu.golemUpgradeDef.graphicsPath, 1, matLevel);
                        }
                        vecOffset = gu.golemUpgradeDef.drawOffsetEast;
                    }
                    else
                    {
                        if (!gu.golemUpgradeDef.drawSouth) continue;
                        if (gu.golemUpgradeDef.graphicsPath != null)
                        {
                            mat = GetCachedUpgradeMaterial(gu.golemUpgradeDef.graphicsPath, 2, matLevel);
                        }
                        vecOffset = gu.golemUpgradeDef.drawOffsetSouth;
                    }
                    float rotation = 0f;
                    if (gu.golemUpgradeDef.drawThing != null)
                    {
                        mat = gu.golemUpgradeDef.drawThing.DrawMatSingle;
                    }
                    if (gu.golemUpgradeDef.shouldRotate && compGolem.AbilityTarget != null)
                    {
                        rotation = TM_Calc.GetVector(DrawPos, compGolem.AbilityTarget.CenterVector3).ToAngleFlat();
                    }
                    if (mat == null)
                    {
                        continue;
                    }

                    Vector3 vector = this.DrawPos + vecOffset;
                    Vector3 s = new Vector3(gu.golemUpgradeDef.drawSize, this.DrawPos.y, gu.golemUpgradeDef.drawSize);
                    Matrix4x4 matrix = default(Matrix4x4);
                    Quaternion q = Quaternion.AngleAxis(rotation, Vector3.up);

                    matrix.SetTRS(vector, q, s);
                    Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
                }
            }
            if (drawTempMesh.Count > 0)
            {
                removeGDC.Clear();
                foreach (GolemDrawClass gdc in drawTempMesh)
                {
                    float fadedBrightness = GetFadedBrightness(gdc.startTick, gdc.duration);
                    DrawBolt(gdc.mesh, gdc.mat, gdc.startPos, gdc.angle, fadedBrightness);
                    if (Find.TickManager.TicksGame >= (gdc.startTick + gdc.duration))
                    {
                        removeGDC.Add(gdc);
                    }
                }
                for (int i = 0; i < removeGDC.Count; i++)
                {
                    drawTempMesh.Remove(removeGDC[i]);
                }
            }

            if (ModOptions.Settings.Instance.showDormantFrames || showDormantPosition)
            {
                if (frameMatInt != null)
                {
                    Vector3 vector = compGolem.dormantPosition.ToVector3Shifted();
                    vector.y = Altitudes.AltitudeFor(AltitudeLayer.Blueprint);
                    Vector3 s = new Vector3(compGolem.dormantThing.def.graphicData.drawSize.x, this.DrawPos.y, compGolem.dormantThing.def.graphicData.drawSize.y);
                    Matrix4x4 matrix = default(Matrix4x4);
                    matrix.SetTRS(vector, Quaternion.identity, s);
                    Graphics.DrawMesh(MeshPool.plane10, matrix, frameMatInt, 0);
                }
                else if (compGolem.Golem.GetGolemFrameMat(this) != null)
                {
                    frameMatInt = compGolem.Golem.GetGolemFrameMat(this);
                }
            }

            GolemPostDraw();
        }

        public void DrawBolt(Mesh mesh, Material mat, IntVec3 start, float angle, float fadedBrightness)
        {
            if (start != default(IntVec3))
            {
                Graphics.DrawMesh(mesh, start.ToVector3ShiftedWithAltitude(AltitudeLayer.MoteLow), Quaternion.Euler(0f, angle, 0f), FadedMaterialPool.FadedVersionOf(mat, fadedBrightness), 0);
            }
        }

        public float GetFadedBrightness(int startTick, int endTick)
        {
            return 1f + ((float)(startTick - Find.TickManager.TicksGame) / (float)(endTick));

        }

        public virtual void GolemPostDraw()
        {
            if (this.health.hediffSet.HasHediff(TorannMagicDefOf.TM_BurningFuryHD, false))
            {
                Vector3 vector = this.Drawer.DrawPos;
                vector.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);

                float angle = ((uint)Gen.HashCombineInt(this.thingIDNumber, Time.frameCount) % 360u);
                Vector3 s = new Vector3(1.8f, 1f, 1.8f);
                Matrix4x4 matrix = default(Matrix4x4);
                matrix.SetTRS(vector, Quaternion.AngleAxis(angle, Vector3.up), s);
                Graphics.DrawMesh(MeshPool.plane10, matrix, TM_RenderQueue.burningFuryMat, 0);
            }
        }

        public override void DrawGUIOverlay()
        {
            Drawer.ui.DrawPawnGUIOverlay();
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            // a half-woken golem can have no path tracker / job tracker yet
            if (pather?.curPath != null)
            {
                pather.curPath.DrawPath(this);
            }
            jobs?.DrawLinesBetweenTargets();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            var gizmoList = base.GetGizmos().ToList();

            //if (drafter != null)
            //{
            //    Command_Toggle command_Toggle = new Command_Toggle();
            //    command_Toggle.hotKey = KeyBindingDefOf.Command_ColonistDraft;
            //    command_Toggle.isActive = (() => Drafted);
            //    command_Toggle.toggleAction = delegate
            //    {
            //        this.drafter.Drafted = !Drafted;
            //        if (verbCommands != null)
            //        {
            //            verbCommands.Clear();
            //        }
            //    };
            //    command_Toggle.defaultDesc = "CommandToggleDraftDesc".Translate();
            //    command_Toggle.icon = TexCommand.Draft;
            //    command_Toggle.turnOnSound = SoundDefOf.DraftOn;
            //    command_Toggle.turnOffSound = SoundDefOf.DraftOff;
            //    command_Toggle.defaultLabel = (Drafted ? "CommandUndraftLabel" : "CommandDraftLabel").Translate();
            //    if (this.Downed)
            //    {
            //        command_Toggle.Disable("IsIncapped".Translate(this.LabelShort, this));
            //    }
            //    if (!Drafted)
            //    {
            //        command_Toggle.tutorTag = "Draft";
            //    }
            //    else
            //    {
            //        command_Toggle.tutorTag = "Undraft";
            //    }
            //    gizmoList.Add(command_Toggle);
            //}

            Command_Action command_Despawn = new Command_Action();
            command_Despawn.defaultLabel = "TM_DeActivateGolem".Translate();
            command_Despawn.defaultDesc = "TM_DeActivateGolemDesc".Translate();
            command_Despawn.icon = ContentFinder<Texture2D>.Get("UI/golem_icon", true);
            command_Despawn.action = RequestDeactivate;
            gizmoList.Add(command_Despawn);

            if (base.Faction == Faction.OfPlayer && Golem != null)
            {
                gizmoList.Add(new Command_Action
                {
                    defaultLabel = GolemComponentOrderPlanner.Tr("TM_GolemGrimoire_Title", "Golem Grimoire"),
                    defaultDesc = GolemComponentOrderPlanner.Tr("TM_GolemGrimoire_GizmoDesc", "Open the 3-column Golem Grimoire: inspect the live layered golem preview, browse all installed and missing upgrades, and queue missing crafted components on colony workbenches with 1 click."),
                    icon = ContentFinder<Texture2D>.Get("Books/arcane", false) ?? ContentFinder<Texture2D>.Get("UI/golem_icon_new", true),
                    action = () => Window_GolemGrimoire.OpenFor(this)
                });
            }

            TargetingParameters newParameters = new TargetingParameters();
            newParameters.canTargetLocations = true;

            Command_LocalTargetInfo command_DormantPos = new Command_LocalTargetInfo();
            command_DormantPos.defaultLabel = "TM_AssignGolemRestPosition".Translate();
            command_DormantPos.defaultDesc = "TM_AssignGolemRestPositionDesc".Translate();
            command_DormantPos.icon = ContentFinder<Texture2D>.Get("UI/golem_icon_new", true);
            command_DormantPos.targetingParams = newParameters;
            command_DormantPos.action = delegate (LocalTargetInfo infoTarget)
            {
                SetRestPosition(infoTarget.Cell);
            };
            gizmoList.Add(command_DormantPos);

            if (this.ValidRangedVerbs() != null && this.ValidRangedVerbs().Count > 0)
            {
                foreach (Verb v in this.ValidRangedVerbs())
                {
                    gizmoList.Add(GetCommandVerbs(v));
                    //gizmoList.Add((Gizmo)CreateVerbTargetCommand(this, v));
                }
                Command_Toggle command_Toggle = new Command_Toggle();
                command_Toggle.defaultLabel = "CommandHoldFire".Translate();
                command_Toggle.defaultDesc = "CommandHoldFireDesc".Translate();
                command_Toggle.icon = ContentFinder<Texture2D>.Get("UI/Commands/HoldFire");
                command_Toggle.hotKey = KeyBindingDefOf.Misc6;
                command_Toggle.toggleAction = ToggleRangedAttacks;
                command_Toggle.isActive = (() => rangedToggle);
                gizmoList.Add((Gizmo)command_Toggle);
            }

            return Extended.GolemStandbyGizmos.AddPawnGizmos(this, gizmoList);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void RequestDeactivate()
        {
            if (this.drafter != null) this.drafter.Drafted = false;
            if (Golem == null) return;
            if (Golem.shouldDespawn)
            {
                Golem.despawnNow = true;
            }
            else if (this.Map != null && Golem.dormantPosition.Walkable(this.Map) && Golem.dormantPosition.Standable(this.Map))
            {
                this.jobs?.ClearQueuedJobs(true);
                this.jobs?.StopAll();
                Golem.shouldDespawn = true;
            }
            else
            {
                Messages.Message("TM_GolemCannotReturn".Translate(), MessageTypeDefOf.RejectInput, false);
                Golem.despawnNow = true;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public void SetRestPosition(IntVec3 cell)
        {
            if (this.Map == null || Golem == null) return;
            LocalTargetInfo infoTarget = new LocalTargetInfo(cell);
            FleckMaker.ThrowAirPuffUp(infoTarget.CenterVector3, this.Map);
            FleckMaker.ThrowHeatGlow(cell, this.Map, 1f);
            if (cell.IsValid && cell.InBoundsWithNullCheck(this.Map) && !cell.Fogged(this.Map) && cell.Standable(this.Map) && ReachabilityUtility.CanReach(this, infoTarget, PathEndMode.OnCell, Danger.Deadly, false, false, TraverseMode.ByPawn))
            {
                Golem.dormantPosition = cell;
                Golem.dormantMap = this.Map;
            }
            else
            {
                Messages.Message("TM_DormantPositionUnreachable".Translate(), MessageTypeDefOf.RejectInput);
            }
        }

        // Only for a golem that has never been awake: later wake-ups keep the player's settings
        public void SetGolemWorkPrioritiesAndSkills()
        {
            Extended.GolemWorkFix.EnsureTableSize(this.workSettings);
            foreach (WorkTypeDef wtd in DefDatabase<WorkTypeDef>.AllDefs)
            {
                this.workSettings.SetPriority(wtd, 0);
            }
            knownWorkTypes = new List<string>();
            AddNewWorkTypes();
            foreach (TM_GolemDef.GolemWorkTypes gwt in this.GolemDef.golemWorkTypes)
            {
                if (gwt.upgradedSkill != null)
                {
                    skills.GetSkill(gwt.upgradedSkill).levelInt = SkillLevelFor(gwt);
                }
            }
            Extended.BoneGolem.ApplySkills(this);
        }

        // A golem gets its work settings on its first ever wake-up and saves them from then on
        public void EnsureWorkSettings()
        {
            if (this.skills == null)
            {
                this.skills = new Pawn_SkillTracker(this);
            }
            if (this.workSettings != null) return;
            this.workSettings = new Pawn_WorkSettings(this);
            this.workSettings.EnableAndInitialize();
            if (this.playerSettings != null)
            {
                this.playerSettings.hostilityResponse = HostilityResponseMode.Attack;
            }
            if (this.GolemDef != null)
            {
                SetGolemWorkPrioritiesAndSkills();
            }
        }

        private void UpdateGolemWork()
        {
            Extended.GolemWorkFix.EnsureTableSize(this.workSettings);
            if (knownWorkTypes == null) RememberWorkTypes(!Golem.JustLoaded);
            TurnOffOtherWork();
            // work whose tool or mod option is gone
            for (int i = knownWorkTypes.Count - 1; i >= 0; i--)
            {
                string name = knownWorkTypes[i];
                if (this.GolemDef.golemWorkTypes.Any(x => x.workTypeDef?.defName == name && WorkUnlocked(x))) continue;
                WorkTypeDef gone = DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
                if (gone != null) this.workSettings.SetPriority(gone, 0);
                knownWorkTypes.RemoveAt(i);
            }
            AddNewWorkTypes();
            foreach (TM_GolemDef.GolemWorkTypes gwt in this.GolemDef.golemWorkTypes)
            {
                if (gwt.upgradedSkill == null) continue;
                // golems learn by working: never lower a skill
                SkillRecord skill = skills.GetSkill(gwt.upgradedSkill);
                skill.levelInt = Math.Max(skill.levelInt, SkillLevelFor(gwt));
            }
            Extended.BoneGolem.ApplySkills(this);
        }

        // The player cannot give a golem work its type does not have, so such work is a leftover
        private void TurnOffOtherWork()
        {
            Extended.GolemWorkFix.EnsureTableSize(this.workSettings);
            foreach (WorkTypeDef wtd in DefDatabase<WorkTypeDef>.AllDefs)
            {
                if (!this.GolemDef.golemWorkTypes.Any(x => x.workTypeDef == wtd)) this.workSettings.SetPriority(wtd, 0);
            }
        }

        private void AddNewWorkTypes()
        {
            foreach (TM_GolemDef.GolemWorkTypes gwt in this.GolemDef.golemWorkTypes)
            {
                if (!WorkUnlocked(gwt) || knownWorkTypes.Contains(gwt.workTypeDef.defName)) continue;
                this.workSettings.SetPriority(gwt.workTypeDef, gwt.enabled ? gwt.priority : 0);
                knownWorkTypes.Add(gwt.workTypeDef.defName);
            }
        }

        // For saves without the list. In a resting golem, unlocked work that is off may come from an upgrade made
        // since its last wake-up, so it still counts as new.
        private void RememberWorkTypes(bool resting)
        {
            knownWorkTypes = new List<string>();
            foreach (TM_GolemDef.GolemWorkTypes gwt in this.GolemDef.golemWorkTypes)
            {
                if (resting && gwt.requiresUpgrade && WorkUnlocked(gwt) && this.workSettings.GetPriority(gwt.workTypeDef) == 0) continue;
                knownWorkTypes.AddDistinct(gwt.workTypeDef.defName);
            }
        }

        private bool WorkUnlocked(TM_GolemDef.GolemWorkTypes gwt)
        {
            return !gwt.requiresUpgrade || this.Golem.Upgrades.Any(x => x.golemUpgradeDef == gwt.golemUpgradeDef && x.currentLevel > 0);
        }

        private int SkillLevelFor(TM_GolemDef.GolemWorkTypes gwt)
        {
            int level = gwt.initialSkillLevel;
            foreach (TM_GolemUpgrade gu in this.Golem.Upgrades)
            {
                if (gu.golemUpgradeDef == gwt.golemUpgradeDef && gu.currentLevel > 0)
                {
                    level = gwt.initialSkillLevel + (gwt.skillBonusPerUpgrade * gu.currentLevel);
                }
            }
            return level;
        }

        // The Abilities window shows and changes the work of this golem, also before its first wake-up
        public void RefreshWork()
        {
            if (this.GolemDef == null) return;
            EnsureWorkSettings();
            UpdateGolemWork();
        }

        // Whether this golem can do the work and has unlocked it, as of the last refresh. Cheap enough for every frame.
        public bool HasWork(WorkTypeDef work)
        {
            return this.workSettings != null && this.skills != null && knownWorkTypes != null && knownWorkTypes.Contains(work.defName);
        }

        public bool IsWorkOn(TM_GolemDef.GolemWorkTypes gwt)
        {
            bool notSetYet = this.workSettings == null || (knownWorkTypes != null && !knownWorkTypes.Contains(gwt.workTypeDef.defName));
            if (notSetYet) return gwt.enabled;
            Extended.GolemWorkFix.EnsureTableSize(this.workSettings);
            return this.workSettings.GetPriority(gwt.workTypeDef) > 0;
        }

        public void SetWorkOn(TM_GolemDef.GolemWorkTypes gwt, bool on)
        {
            if (this.workSettings == null || IsWorkOn(gwt) == on) return;
            this.workSettings.SetPriority(gwt.workTypeDef, on ? gwt.priority : 0);
        }

        private List<WorkGiver> workGiversCache = null;

        public List<WorkGiver> GetWorkGivers()
        {
            if (workGiversCache != null)
            {
                return workGiversCache;
            }
            List<WorkTypeDef> list = new List<WorkTypeDef>();
            List<WorkTypeDef> allDefsListForReading = DefDatabase<WorkTypeDef>.AllDefsListForReading;
            int num = 999;
            try
            {
                for (int i = 0; i < allDefsListForReading.Count; i++)
                {
                    WorkTypeDef val = allDefsListForReading[i];
                    int priority = GetPriority(val);
                    if (priority > 0)
                    {
                        if (priority < num)
                        {
                            num = priority;
                        }
                        list.Add(val);
                    }
                }
            }
            catch (Exception ex)
            {

            }
            try
            {
                GenList.InsertionSort<WorkTypeDef>((IList<WorkTypeDef>)list, (Comparison<WorkTypeDef>)delegate (WorkTypeDef a, WorkTypeDef b)
                {
                    float value = (float)(a.naturalPriority + (4 - GetPriority(a)) * 100000);
                    return ((float)(b.naturalPriority + (4 - GetPriority(b)) * 100000)).CompareTo(value);
                });
            }
            catch (Exception ex2)
            {
                
            }
            List<WorkGiver> list2 = new List<WorkGiver>();
            for (int j = 0; j < list.Count; j++)
            {
                WorkTypeDef val2 = list[j];
                for (int k = 0; k < val2.workGiversByPriority.Count; k++)
                {
                    try
                    {
                        WorkGiver worker = val2.workGiversByPriority[k].Worker;
                        list2.Add(worker);
                    }
                    catch (Exception ex3)
                    {
                        if (val2.workGiversByPriority[k].defName != null)
                        {
                            Log.Error("The WorkTypeDef '" + val2.workGiversByPriority[k].defName.ToString() + "' threw an error when requesting the Worker: " + ex3.Message + Environment.NewLine + ex3.StackTrace);
                        }
                        else
                        {
                            Log.Error("The WorkTypeDef 'null' threw an error when requesting the Worker: " + ex3.Message + Environment.NewLine + ex3.StackTrace);
                        }
                    }
                }
            }
            if (list2 != null && list2.Count > 0)
            {
                workGiversCache = list2;
            }
            return list2;
        }

        public bool CanDoWorktype(WorkTypeDef workTypeDef)
        {
            if (GolemDef == null) return false;
            int num = (workTypeDef != null && workTypeDef.relevantSkills != null) ? workTypeDef.relevantSkills.Count : 0;
            if (num == 0) return true;
            int num2 = 0;
            foreach (SkillDef sd in workTypeDef.relevantSkills)
            {
                foreach (SkillRecord gs in this.skills.skills)
                {
                    if (gs.def == sd)
                    {
                        num2++;
                    }
                }
                if (num <= num2)
                {
                    return true;
                }
            }
            return false;
        }

        private int GetPriority(WorkTypeDef workTypeDef)
        {
            if (Golem?.Golem?.golemDef == null)
            {
                return 0;
            }
            foreach (TMDefs.TM_GolemDef.GolemWorkTypes golemWorkType in Golem.Golem.golemDef.golemWorkTypes)
            {
                if (golemWorkType.workTypeDef == workTypeDef && golemWorkType.enabled)
                {
                    return golemWorkType.priority;
                }
            }
            return 0;
        }
    }
}
