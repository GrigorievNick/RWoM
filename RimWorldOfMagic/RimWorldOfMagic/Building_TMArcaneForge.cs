using Verse;
using RimWorld;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;
using Verse.Sound;


namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class Building_TMArcaneForge : Building_WorkTable
    {
        private Thing targetThing = null;
        private LocalTargetInfo infoTarget = null;

        List<RecipeDef> replicatedRecipes = new List<RecipeDef>();

        //Saved forge recipe variables
        private bool hasSavedRecipe = false;
        private ThingDef copiedThingDef = null;
        private ThingDef copiedStuffDef = null;
        private RecipeDef instanceForgeRecipe = null;

        private static RecipeDef CloneRecipeTemplate(RecipeDef source)
        {
            var clone = new RecipeDef
            {
                defName = "ArcaneForge_Replication",
                label = source.label,
                description = source.description,
                jobString = source.jobString,
                workAmount = source.workAmount,
                workSpeedStat = source.workSpeedStat,
                efficiencyStat = source.efficiencyStat,
                workSkill = source.workSkill,
                workSkillLearnFactor = source.workSkillLearnFactor,
                effectWorking = source.effectWorking,
                soundWorking = source.soundWorking,
                unfinishedThingDef = source.unfinishedThingDef,
                workerClass = source.workerClass,
                workerCounterClass = source.workerCounterClass,
                defaultIngredientFilter = new ThingFilter(),
                fixedIngredientFilter = new ThingFilter(),
                ingredients = new List<IngredientCount>(),
                products = source.products != null ? new List<ThingDefCountClass>(source.products) : new List<ThingDefCountClass>()
            };
            if (source.defaultIngredientFilter != null)
                clone.defaultIngredientFilter.CopyAllowancesFrom(source.defaultIngredientFilter);
            if (source.fixedIngredientFilter != null)
                clone.fixedIngredientFilter.CopyAllowancesFrom(source.fixedIngredientFilter);
            if (source.ingredients != null)
            {
                for (int i = 0; i < source.ingredients.Count; i++)
                {
                    var srcIng = source.ingredients[i];
                    if (srcIng == null) continue;
                    var ic = new IngredientCount();
                    if (srcIng.filter != null)
                        ic.filter.CopyAllowancesFrom(srcIng.filter);
                    ic.SetBaseCount(srcIng.GetBaseCount());
                    clone.ingredients.Add(ic);
                }
            }
            return clone;
        }

        private RecipeDef EnsureInstanceForgeRecipe()
        {
            if (instanceForgeRecipe == null)
            {
                var template = TorannMagicDefOf.ArcaneForge_Replication_Restore ?? TorannMagicDefOf.ArcaneForge_Replication;
                if (template != null)
                    instanceForgeRecipe = CloneRecipeTemplate(template);
            }
            return instanceForgeRecipe;
        }

        private void RebindInstanceBills()
        {
            if (instanceForgeRecipe == null || this.BillStack?.Bills == null) return;
            for (int i = 0; i < this.BillStack.Bills.Count; i++)
            {
                var b = this.BillStack.Bills[i];
                if (b?.recipe != null && b.recipe.defName == "ArcaneForge_Replication")
                    b.recipe = instanceForgeRecipe;
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if (hasSavedRecipe && instanceForgeRecipe != null && this.IsHashIntervalTick(30))
                RebindInstanceBills();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<bool>(ref this.hasSavedRecipe, "hasSavedRecipe", false, false);
            Scribe_Defs.Look<ThingDef>(ref this.copiedThingDef, "copiedThingDef");
            Scribe_Defs.Look<ThingDef>(ref this.copiedStuffDef, "copiedStuffDef");
            bool flag = Scribe.mode == LoadSaveMode.PostLoadInit;
            if (flag && this.hasSavedRecipe)
            {
                RestoreForgeRecipeAfterLoad();
            }
        }


        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            replicatedRecipes = new List<RecipeDef>();
            replicatedRecipes.Clear();
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            
            var gizmoList = base.GetGizmos().ToList();
            if (ResearchProjectDef.Named("TM_ForgeReplication").IsFinished)
            {
                bool canScan = true;
                for(int i =0; i < this.BillStack.Count; i++)
                {
                    if(this.BillStack[i].recipe.defName == "ArcaneForge_Replication")
                    {
                        canScan = false;
                    }
                }
                if (canScan)
                {
                    TargetingParameters newParameters = new TargetingParameters();
                    newParameters.canTargetItems = true;
                    newParameters.canTargetBuildings = true;
                    newParameters.canTargetLocations = true;


                    String label = "TM_Replicate".Translate();
                    String desc = "TM_ReplicateDesc".Translate();

                    Command_LocalTargetInfo item = new Command_LocalTargetInfo
                    {
                        defaultLabel = label,
                        defaultDesc = desc,
                        Order = 67,
                        icon = ContentFinder<Texture2D>.Get("UI/replicate", true),
                        targetingParams = newParameters
                    };
                    item.action = delegate (LocalTargetInfo thing)
                    {
                        this.infoTarget = thing;
                        IntVec3 localCell = thing.Cell;
                        this.targetThing = thing.Cell.GetFirstItem(this.Map);
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Scan, localCell.ToVector3ShiftedWithAltitude(AltitudeLayer.Weather), this.Map, 1.2f, .8f, 0f, .5f, -400, 0, 0, Rand.Range(0, 360));
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Scan, localCell.ToVector3ShiftedWithAltitude(AltitudeLayer.Weather), this.Map, 1.2f, .8f, 0f, .5f, 400, 0, 0, Rand.Range(0, 360));
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Scan, this.DrawPos, this.Map, 1.2f, .8f, 0f, .5f, 400, 0, 0, Rand.Range(0, 360));
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Scan, this.DrawPos, this.Map, 1.2f, .8f, 0f, .5f, -400, 0, 0, Rand.Range(0, 360));
                        SoundInfo info = SoundInfo.InMap(new TargetInfo(thing.Cell, this.Map, false), MaintenanceType.None);
                        info.pitchFactor = 1.3f;
                        info.volumeFactor = 1.3f;
                        SoundDefOf.TurretAcquireTarget.PlayOneShot(info);
                        if (targetThing != null && targetThing.def.EverHaulable)
                        {
                            ClearReplication();
                            Replicate();
                        }
                        else
                        {
                            Messages.Message("TM_FoundNoReplicateTarget".Translate(), MessageTypeDefOf.CautionInput);
                        }
                    };
                    gizmoList.Add(item);
                }
                else
                {
                    String label = "TM_ReplicateDisabled".Translate();
                    String desc = "TM_ReplicateDisabledDesc".Translate();

                    Command_Action item2 = new Command_Action
                    {
                        defaultLabel = label,
                        defaultDesc = desc,
                        Order = 68,
                        icon = ContentFinder<Texture2D>.Get("UI/replicateDisabled", true),
                        action = delegate
                        {
                            ClearReplication();
                        }
                    };
                    gizmoList.Add(item2);
                }
            }

            return gizmoList;            
        }

        private void ClearReplication()
        {
            if (this.BillStack?.Bills != null)
            {
                for (int i = this.BillStack.Bills.Count - 1; i >= 0; i--)
                {
                    var bill = this.BillStack.Bills[i];
                    if (bill?.recipe != null && bill.recipe.defName == "ArcaneForge_Replication")
                    {
                        if (this.Map?.mapPawns?.AllPawnsSpawned != null)
                        {
                            var mapPawns = this.Map.mapPawns.AllPawnsSpawned;
                            for (int j = 0; j < mapPawns.Count; j++)
                            {
                                var p = mapPawns[j];
                                if (p != null && p.IsColonist && p.RaceProps.Humanlike && p.CurJob != null
                                    && p.CurJob.targetA.Thing == this && p.CurJob.bill == bill)
                                {
                                    p.jobs.EndCurrentJob(Verse.AI.JobCondition.Incompletable, false);
                                }
                            }
                        }
                        this.BillStack.Bills.RemoveAt(i);
                    }
                }
            }
            var template = TorannMagicDefOf.ArcaneForge_Replication_Restore ?? TorannMagicDefOf.ArcaneForge_Replication;
            if (template != null)
                instanceForgeRecipe = CloneRecipeTemplate(template);
            hasSavedRecipe = false;
            copiedThingDef = null;
            copiedStuffDef = null;
        }

        public void Replicate(ThingDef repThingDef = null, ThingDef repStuffDef = null)
        {
            ThingDef replicatedThingDef = null;
            ThingDef replicatedStuffDef = null;
            if (repThingDef == null)
            {
                if (this.targetThing == null) return;
                CheckForUnfinishedThing();
                replicatedThingDef = this.targetThing.def;
                replicatedStuffDef = targetThing.Stuff;
            }
            else
            {
                replicatedThingDef = repThingDef;
                replicatedStuffDef = repStuffDef;
            }
            if (replicatedThingDef == null) return;

            RecipeDef forgeRecipe = EnsureInstanceForgeRecipe();
            if (forgeRecipe == null) return;

            var potentialRecipes = new List<RecipeDef>();
            foreach (RecipeDef def in DefDatabase<RecipeDef>.AllDefs)
            {
                if (def == null || def is MagicRecipeDef || def.defName == "ArcaneForge_Replication" || def.defName == "ArcaneForge_Replication_Restore")
                    continue;
                if (def.defName.IndexOf("Administer", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string lbl = def.label ?? string.Empty;
                if (lbl.IndexOf("Replicate", StringComparison.OrdinalIgnoreCase) >= 0 || lbl.IndexOf("Install", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                bool producesTarget = def.ProducedThingDef == replicatedThingDef
                    || (def.products != null && def.products.Any(p => p?.thingDef == replicatedThingDef));
                if (producesTarget || def.defName.Contains(replicatedThingDef.defName))
                    potentialRecipes.Add(def);
            }

            RecipeDef gemstoneRecipe = CheckForGemstone(replicatedThingDef);
            if (gemstoneRecipe != null && !potentialRecipes.Contains(gemstoneRecipe))
                potentialRecipes.Add(gemstoneRecipe);

            if (potentialRecipes.Count > 0)
            {
                // Deterministic match: prefer exact single-unit product recipe over x4 bulk recipes or substring collisions
                RecipeDef replicant = potentialRecipes
                    .OrderByDescending(r => r.ProducedThingDef == replicatedThingDef)
                    .ThenBy(r =>
                    {
                        int cnt = r.products?.FirstOrDefault(p => p?.thingDef == replicatedThingDef)?.count
                            ?? r.products?.FirstOrDefault()?.count ?? 999;
                        return cnt == 1 ? 0 : cnt;
                    })
                    .ThenBy(r => r.defName, StringComparer.Ordinal)
                    .First();

                IngredientCount ic = new IngredientCount();
                if (replicant.ingredients != null)
                {
                    for (int i = 0; i < replicant.ingredients.Count; i++)
                    {
                        if (!replicant.ingredients[i].IsFixedIngredient && !replicatedThingDef.MadeFromStuff)
                        {
                            Messages.Message("TM_ReplicatedUnrecognizedIngredient".Translate(replicatedThingDef.LabelCap), MessageTypeDefOf.RejectInput);
                            goto EndReplicate;
                        }
                    }

                    forgeRecipe.ingredients.Clear();
                    forgeRecipe.fixedIngredientFilter.SetDisallowAll();
                    forgeRecipe.defaultIngredientFilter.SetDisallowAll();

                    for (int i = 0; i < replicant.ingredients.Count; i++)
                    {
                        var srcIng = replicant.ingredients[i];
                        if (srcIng?.filter != null && srcIng.filter.ToString() != "ingredients" && srcIng.IsFixedIngredient)
                        {
                            var copyIc = new IngredientCount();
                            copyIc.filter.CopyAllowancesFrom(srcIng.filter);
                            copyIc.SetBaseCount(srcIng.GetBaseCount());
                            forgeRecipe.ingredients.Add(copyIc);
                            foreach (var td in srcIng.filter.AllowedThingDefs)
                            {
                                forgeRecipe.fixedIngredientFilter.SetAllow(td, true);
                                forgeRecipe.defaultIngredientFilter.SetAllow(td, true);
                            }
                        }
                    }
                }

                if (replicatedStuffDef != null && replicatedThingDef.MadeFromStuff)
                {
                    ic.filter.SetAllow(replicatedStuffDef, true);
                    ic.SetBaseCount(replicatedThingDef.costStuffCount);
                    forgeRecipe.ingredients.Add(ic);
                    forgeRecipe.fixedIngredientFilter.SetAllow(replicatedStuffDef, true);
                    forgeRecipe.defaultIngredientFilter.SetAllow(replicatedStuffDef, true);
                }

                forgeRecipe.workAmount = replicant.workAmount;
                forgeRecipe.description = replicant.description;
                forgeRecipe.label = "Replicate " + replicant.label;
                forgeRecipe.unfinishedThingDef = replicant.unfinishedThingDef;
                forgeRecipe.products = replicant.products != null ? new List<ThingDefCountClass>(replicant.products) : new List<ThingDefCountClass>();
                this.copiedThingDef = replicatedThingDef;
                this.copiedStuffDef = replicatedStuffDef;
                this.hasSavedRecipe = true;
                RebindInstanceBills();

                // Automatically create a single production bill on this forge when scanned interactively
                if (repThingDef == null && this.BillStack != null && !this.BillStack.Bills.Any(b => b?.recipe?.defName == "ArcaneForge_Replication"))
                {
                    var bill = forgeRecipe.MakeNewBill() as Bill_Production;
                    if (bill != null)
                    {
                        bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
                        bill.repeatCount = 1;
                        this.BillStack.AddBill(bill);
                    }
                }

                EndReplicate:;

                if (forgeRecipe.ingredients.Count == 0)
                {
                    var restore = TorannMagicDefOf.ArcaneForge_Replication_Restore;
                    if (restore != null)
                        instanceForgeRecipe = CloneRecipeTemplate(restore);
                    this.hasSavedRecipe = false;
                }
            }
            else if (this.targetThing != null)
            {
                Messages.Message("TM_FoundNoReplicateRecipe".Translate(this.targetThing.def.defName), MessageTypeDefOf.CautionInput);
            }
        }

        private void CheckForUnfinishedThing()
        {
            Thing unfinishedThing = this.Position.GetFirstItem(this.Map);
            if(unfinishedThing != null && unfinishedThing.def.isUnfinishedThing)
            {
                unfinishedThing.Destroy(DestroyMode.Cancel);
            }
        }

        private RecipeDef CheckForGemstone(ThingDef td)
        {
            RecipeDef returnedRecipe = null;
            String gemString = "Cut";
            String gemType = "";
            String gemQual = "";
            if (td.defName.Contains("wonder"))
            {
                gemType = "wonder";
            }
            if (td.defName.Contains("maxMP"))
            {
                gemType = "MPGem";
            }
            if (td.defName.Contains("mpRegenRate"))
            {
                gemType = "MPRegenRateGem";
            }
            if (td.defName.Contains("mpCost"))
            {
                gemType = "MPCostGem";
            }
            if (td.defName.Contains("coolDown"))
            {
                gemType = "CoolDownGem";
            }
            if (td.defName.Contains("xpGain"))
            {
                gemType = "XPGainGem";
            }
            if (td.defName.Contains("arcaneRes"))
            {
                gemType = "ArcaneResGem";
            }
            if (td.defName.Contains("arcaneDmg"))
            {
                gemType = "ArcaneDmgGem";
            }
            if(td.defName.Contains("_major"))
            {
                gemQual = "Major";
            }
            if (td.defName.Contains("_minor"))
            {
                gemQual = "Minor";
            }

            gemString += gemQual;
            gemString += gemType;


            IEnumerable<RecipeDef> enumerable = from def in DefDatabase<RecipeDef>.AllDefs
                                                where (def.defName == gemString)
                                                select def;

            foreach (RecipeDef current in enumerable)
            {
                returnedRecipe = current;
            }

            return returnedRecipe;
        }

        private void RestoreForgeRecipeAfterLoad()
        {
            RecipeDef forgeRecipe = TorannMagicDefOf.ArcaneForge_Replication;            
            if(this.hasSavedRecipe)
            {
                Replicate(this.copiedThingDef, this.copiedStuffDef);
            }
            else
            {
                ClearReplication();
            }
        }

    }
}
