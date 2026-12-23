using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;

namespace TorannMagic.ClassProgression
{
    public sealed class CompClassProgression : ThingComp
    {
        private ClassProgressionState state;
        internal ClassLineage Lineage;
        internal InfiniteProgressionState Infinite;
        private FiniteSkillLedger finiteSkills;
        internal FiniteSkillLedger FiniteSkills => finiteSkills;
        internal FiniteSkillLedger EnsureFiniteSkills() => finiteSkills ??= new FiniteSkillLedger();
        internal bool DebugKeepClassic;
        private SpiritRebirthState spiritRebirth;
        public SpiritRebirthState SpiritRebirth => spiritRebirth;
        private SpiritRebirthRitualTransaction spiritRitual;
        internal SpiritRebirthRitualTransaction SpiritRitual => spiritRitual;
        internal bool TryBeginSpiritRitual(SpiritRebirthRitualTransaction receipt)
        {
            if (spiritRitual != null || receipt == null || !ReferenceEquals(receipt.Original, parent)) return false;
            spiritRitual = receipt;
            return true;
        }
        internal bool EnsureSpiritRitualPending(SpiritRebirthRitualTransaction receipt)
        {
            var pawn = parent as Pawn;
            if (receipt == null || !ReferenceEquals(spiritRitual, receipt) || !ReferenceEquals(receipt.Original, pawn)
                || pawn == null || pawn.Dead || pawn.Destroyed) return false;
            if (spiritRebirth == null) spiritRebirth = SpiritRebirthState.CreateRitualPending(pawn);
            else SpiritRebirthIndex.Register(pawn);
            return SpiritRebirthState.TryGet(pawn, out var state) && state.Form == SpiritRebirthForm.Dormant;
        }
        internal bool ClearRefundedSpiritRitual(SpiritRebirthRitualTransaction receipt)
        {
            if (!ReferenceEquals(spiritRitual, receipt) || receipt == null || !receipt.FullyRefunded) return false;
            spiritRitual = null;
            return true;
        }

        // Reserved for a future explicit corpse conversion transaction. No spawn,
        // loading, trait, or legacy migration path calls this entry point.
        internal bool BeginSpiritRebirth()
        {
            var pawn = parent as Pawn;
            if (spiritRebirth != null || pawn == null || pawn.Dead || pawn.Destroyed
                || !ReferenceEquals(ClassIdentity.Component(pawn), this)) return false;
            spiritRebirth = new SpiritRebirthState(pawn);
            return true;
        }
        private int tomeQuestAvailableAtTick;
        public int TomeQuestAvailableAtTick => tomeQuestAvailableAtTick;
        public void DelayNextTomeQuest(int now)
            => tomeQuestAvailableAtTick = System.Math.Max(tomeQuestAvailableAtTick, now + 60000);
        public ClassProgressionState State => state;
        internal EditorExperience EditorCredit;
        internal void AdoptImportedState(ClassProgressionState imported) => state = imported;
        public bool UsesClassicProgression => state == null;

        // Explicit entry point only. Existing saves, spawn and opening the grimoire
        // do not call it. Migration requires its own preservation-checked transaction.
        public bool BeginNewProgression(Vocation vocation)
        {
            if (!ClassProgressionFeature.Enabled || state != null || vocation == Vocation.None || (vocation & ~Vocation.WarriorMage) != 0) return false;
            state = new ClassProgressionState(vocation);
            return true;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            Visuals.ClassAuraRenderer.DrawFor(parent as Pawn);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var pawn = parent as Pawn;
            if(Prefs.DevMode && pawn?.RaceProps?.Humanlike==true && pawn.story?.traits!=null && !pawn.Dead)
                yield return new Command_Action {
                    defaultLabel="TM_EditorDev".Translate(),defaultDesc="TM_EditorOpenTip".Translate(),
                    icon=ContentFinder<UnityEngine.Texture2D>.Get("Books/arcane",true),
                    action=()=>GrimoireEditing.Window_GrimoireEditor.OpenFor(pawn),Order=66
                };
            foreach (var combatGizmo in CombatClassModernization.GetGizmos(pawn))
                yield return combatGizmo;
            if (!ClassProgressionFeature.Enabled) yield break;
            if (pawn?.IsColonistPlayerControlled != true) yield break;
            if (CorpseChild.Path(pawn) is DisciplineProgress corpsePath && pawn.Spawned && !pawn.Dead)
            {
                var command = new Command_Action
                {
                    defaultLabel = "TM_CorpseChildConsume".Translate(),
                    defaultDesc = "TM_CorpseChildDesc".Translate(),
                    icon = TorannMagicDefOf.TM_ConsumeCorpse?.uiIcon ?? Verse.TexButton.IconBook,
                    action = () => CorpseChild.SelectBody(pawn)
                };
                if (corpsePath.Lessons?.Remaining > 0) command.Disable("TM_CorpseChildPending".Translate());
                else if (pawn.Downed || pawn.InMentalState) command.Disable("TM_CorpseChildUnavailable".Translate());
                yield return command;
            }
            if (PlayerClassConversion.CanOffer(pawn))
                yield return new Command_Action {
                    defaultLabel = "TM_ConvertClassicClass".Translate(),
                    defaultDesc = "TM_ConvertClassicClassConfirm".Translate(),
                    icon = Verse.TexButton.IconBook,
                    action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "TM_ConvertClassicClassConfirm".Translate(), () => PlayerClassConversion.Confirm(pawn)))
                };
            // The existing purple-book gizmo opens both classic and new progression.
            // Keep only the separate enrollment action here.
            if (!ClassIdentity.TryGetState(pawn, out _) && ClassEnrollment.CanEnrollMage(pawn))
            {
                yield return new Command_Action {
                    defaultLabel = "TM_PathGuide".Translate(),
                    defaultDesc = "TM_PathGuideStart".Translate(),
                    icon = Verse.TexButton.IconBook,
                    action = () => Window_TMGrimoire.OpenPathGuide(pawn)
                };
                yield return new Command_Action {
                    defaultLabel = "TM_ProgressionEnrollMage".Translate(),
                    defaultDesc = "TM_ProgressionEnrollMageDesc".Translate(),
                    icon = Verse.TexButton.IconBook,
                    action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "TM_ProgressionEnrollMageDesc".Translate(), () => {
                            if (ClassEnrollment.TryEnrollMage(pawn)) Window_TMGrimoire.OpenFor(pawn);
                        }))
                };
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent is not Pawn pawn) return;
            if (!pawn.Spawned)
            {
                if (Circle != null) EndCircle();
                if (Ward != null && !Ward.Active(pawn, Find.TickManager.TicksGame)) Ward = null;
                if (Cover != null && !Cover.Active(pawn, Find.TickManager.TicksGame)) Cover = null;
                if (ClassProgressionFeature.Enabled && spiritRebirth?.DepletionPending == true) SpiritRebirthEnergy.Retry(pawn);
                return;
            }
            if (Circle != null && !Circle.Tick(pawn, Find.TickManager.TicksGame)) EndCircle();
            if (Ward != null && !Ward.Active(pawn,Find.TickManager.TicksGame)) Ward=null;
            if (Cover != null && !Cover.Active(pawn, Find.TickManager.TicksGame)) Cover = null;
            if (!ClassProgressionFeature.Enabled) return;
            if (state != null && pawn.IsHashIntervalTick(250))
            {
                InfiniteProgression.NotifyUnlock(pawn);
                PortableClassPassives.Restore(pawn);
            }
            if (spiritRebirth?.DepletionPending == true) SpiritRebirthEnergy.Retry(pawn);
            if (state?.Find("rwom.summoner")?.Stage == InitiationStage.Foundation && Find.TickManager.TicksGame % 30 == 0)
                SummonerTrials.Observe(pawn, Find.TickManager.TicksGame);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            if (Circle != null) EndCircle();
            Ward=null;
            Cover = null;
            if (!ClassProgressionFeature.Enabled) { base.PostDeSpawn(map, mode); return; }
            var path = state?.Find("rwom.summoner");
            if (path != null) path.SummonerTrials.LastActive = false;
            base.PostDeSpawn(map, mode);
        }

        private Dictionary<string, int> lastNotifiedStages;

        private void EmitClassStageChanges(Pawn pawn, bool seedOnly)
        {
            if (pawn == null || Scribe.mode != LoadSaveMode.Inactive) return;
            if (!ClassIdentity.TryGetState(pawn, out var current) || current?.Disciplines == null)
            {
                lastNotifiedStages?.Clear();
                return;
            }
            if (lastNotifiedStages == null)
                lastNotifiedStages = new Dictionary<string, int>(System.StringComparer.Ordinal);
            if (seedOnly)
            {
                lastNotifiedStages.Clear();
                foreach (var p in current.Disciplines)
                    if (p != null && !string.IsNullOrWhiteSpace(p.ClassId))
                        lastNotifiedStages[p.ClassId] = (int)p.Stage;
                return;
            }
            foreach (var p in current.Disciplines)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.ClassId)) continue;
                int newStage = (int)p.Stage;
                lastNotifiedStages.TryGetValue(p.ClassId, out int oldStage);
                if (newStage != oldStage)
                {
                    lastNotifiedStages[p.ClassId] = newStage;
                    CoreBridge.NotifyClassChanged(pawn, p.ClassId, (int)p.Domain, oldStage, newStage);
                }
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!ClassProgressionFeature.Enabled) return;
            ClassEnrollment.ReconcileStrandedWandererTraits(parent as Pawn);
            var summoner = state?.Find("rwom.summoner");
            if (summoner != null) summoner.SummonerTrials.LastActive = false;
            NecromancerControlTrial.PauseOwner(parent as Pawn);
            LichTransformation.RestoreHealth(parent as Pawn);
            PortableClassPassives.Restore(parent as Pawn);
            if (respawningAfterLoad) EmitClassStageChanges(parent as Pawn, seedOnly: true);
            SynchronizeHealthDisplay();
        }

        public void SynchronizeHealthDisplay()
        {
            var pawn = parent as Pawn;
            EmitClassStageChanges(pawn, seedOnly: false);
            if (pawn?.health?.hediffSet == null || !ClassIdentity.TryGetState(pawn, out var current)) return;
            var markerDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ClassDiscipline");
            if (markerDef == null) return;
            var wanted = new HashSet<string>(current.Disciplines.Where(p => p != null
                && !string.IsNullOrWhiteSpace(p.ClassId)).Select(p => p.ClassId));
            var seen = new HashSet<string>();
            foreach (var marker in pawn.health.hediffSet.hediffs.OfType<Hediff_ClassDiscipline>().ToList())
                if (!wanted.Contains(marker.profileId) || !seen.Add(marker.profileId)) pawn.health.RemoveHediff(marker);
            foreach (string id in wanted)
                if (!seen.Contains(id))
                {
                    var marker = HediffMaker.MakeHediff(markerDef, pawn) as Hediff_ClassDiscipline;
                    if (marker == null) continue;
                    marker.profileId = id;
                    pawn.health.AddHediff(marker);
                }
        }

        internal GladiatorCircle Circle;
        internal GladiatorWard Ward;
        private void EndCircle()
        {
            Circle=null;
            if (parent is not Pawn pawn) return;
            var def=DefDatabase<HediffDef>.GetNamedSilentFail("TM_LastCircleStance");
            var stance=def == null ? null : pawn.health?.hediffSet.GetFirstHediffOfDef(def);
            if (stance != null) pawn.health.RemoveHediff(stance);
        }
        internal GladiatorCover Cover;
        internal void EndEditorClassEffects() { EndCircle(); Ward = null; Cover = null; }

        internal void ResetAllProgression()
        {
            EndEditorClassEffects();
            state = null;
            finiteSkills = null;
            Infinite = null;
            EditorCredit = null;
            DebugKeepClassic = false;
            if (parent is Pawn pawn && pawn.health?.hediffSet != null)
            {
                foreach (var marker in pawn.health.hediffSet.hediffs.OfType<Hediff_ClassDiscipline>().ToList())
                    pawn.health.RemoveHediff(marker);
            }
        }
        public override void PostPreApplyDamage(ref DamageInfo hit, out bool absorbed)
        {
            absorbed = false;
            if (parent is not Pawn bearer) return;
            if (bearer.jobs?.curDriver is JobDriver_SniperSingleOpening opening && opening.Aiming && hit.Amount > 0f &&
                hit.Def?.ExternalViolenceFor(bearer) == true)
                hit.SetAmount(hit.Amount * 1.2f);
            if (bearer.jobs?.curDriver is JobDriver_BladeSevenSteps form && form.Active && hit.Amount > 0f && hit.Def?.ExternalViolenceFor(bearer) == true)
                hit.SetAmount(hit.Amount * 1.15f);
            if (bearer.jobs?.curDriver is JobDriver_RangerBreakthrough hunt && hunt.Active)
            {
                hunt.Guard(ref hit, out absorbed);
                if (absorbed) return;
            }
            Hediff_CrucibleWard.Shield(bearer,ref hit,out absorbed);
            if(absorbed)return;
            CommanderOrderEffects.Shield(bearer,ref hit,out absorbed);
            if (absorbed) return;
            if (Ward != null && Ward.Active((Pawn)parent,Find.TickManager.TicksGame))
            {
                Ward.Absorb(ref hit);
                if (hit.Amount <= 0) { absorbed=true; return; }
            }
            if (Cover != null)
            {
                if (!Cover.Active(bearer, Find.TickManager.TicksGame)) Cover = null;
                else Cover.Intercept(ref hit, out absorbed);
            }
            if (!absorbed) InfiniteCombat.Defend(bearer, ref hit);
        }

        internal int NecromancyConsentJob = -1;
        internal string SelectedAuraClassId;

        public override void PostExposeData()
        {
            base.PostExposeData();
            if (Scribe.mode != LoadSaveMode.Saving || !string.IsNullOrEmpty(SelectedAuraClassId))
                Scribe_Values.Look(ref SelectedAuraClassId, "TM_selectedAuraClassId");
            if (Scribe.mode != LoadSaveMode.Saving || Lineage.Any) Lineage.ExposeData();
            if (Scribe.mode != LoadSaveMode.Saving || finiteSkills != null)
                Scribe_Deep.Look(ref finiteSkills, "TM_finiteSkillLedger");
            if (Scribe.mode != LoadSaveMode.Saving || Infinite != null)
                Scribe_Deep.Look(ref Infinite, "TM_infiniteProgression");
            Scribe_Deep.Look(ref EditorCredit, "TM_editorClassExperience");
            Scribe_Values.Look(ref NecromancyConsentJob, "TM_necromancyConsentJob", -1);
            if (Scribe.mode != LoadSaveMode.Saving || Circle != null) Scribe_Deep.Look(ref Circle,"TM_gladiatorCircle");
            if (Scribe.mode != LoadSaveMode.Saving || Ward != null) Scribe_Deep.Look(ref Ward,"TM_gladiatorWard");
            if (Scribe.mode != LoadSaveMode.Saving || Cover != null) Scribe_Deep.Look(ref Cover, "TM_gladiatorCover");
            if (Scribe.mode == LoadSaveMode.Saving && !DebugKeepClassic && state == null && spiritRebirth == null && spiritRitual == null && tomeQuestAvailableAtTick == 0) return;
            Scribe_Values.Look(ref DebugKeepClassic, "TM_debugKeepClassic");
            Scribe_Deep.Look(ref state, "TM_classProgression");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && state?.LegacyInfinite != null) {
                Infinite ??= state.LegacyInfinite;
                state.LegacyInfinite = null;
            }
            Scribe_Deep.Look(ref spiritRebirth, "TM_spiritRebirth");
            Scribe_Deep.Look(ref spiritRitual, "TM_spiritRitual");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && (spiritRebirth != null || spiritRitual != null))
                SpiritRebirthIndex.Register(parent as Pawn);
            Scribe_Values.Look(ref tomeQuestAvailableAtTick, "TM_tomeQuestAvailableAtTick", 0);
        }
    }

    [StaticConstructorOnStartup]
    public static class ClassProgressionBootstrap
    {
        static ClassProgressionBootstrap()
        {
            // The save carrier stays registered while gameplay is disabled.
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading) EnsureComp(def);
            EnsureRegenOrigin(DefDatabase<HediffDef>.GetNamedSilentFail("TM_EnergyRegenHD"));
            ClassTomeLabels.Apply();
        }

        // Kure replaces this entire Def during XML patching. Its own timer, stages and limits still apply.
        internal static void EnsureRegenOrigin(HediffDef def)
        {
            if (def?.hediffClass == null || !typeof(HediffWithComps).IsAssignableFrom(def.hediffClass)) return;
            def.comps ??= new List<HediffCompProperties>();
            if (!def.comps.Any(p => p?.compClass == typeof(HediffComp_HostedStance)))
                def.comps.Add(new HediffCompProperties { compClass = typeof(HediffComp_HostedStance) });
        }

        public static void EnsureComp(ThingDef def)
        {
            // Generated corpses retain the live pawn's RaceProperties.
            if (def?.category != ThingCategory.Pawn || def.race?.Humanlike != true) return;
            if (def.comps == null) def.comps = new List<CompProperties>();
            if (!def.comps.Any(p => p?.compClass == typeof(AbilityKnowledgeComp)))
                def.comps.Add(new CompProperties { compClass = typeof(AbilityKnowledgeComp) });
            if (!def.comps.Any(p => p?.compClass == typeof(CompClassProgression)))
                def.comps.Add(new CompProperties { compClass = typeof(CompClassProgression) });
        }
    }
}

