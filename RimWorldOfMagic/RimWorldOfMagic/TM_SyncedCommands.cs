using System;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Deterministic static command entry points registered with Multiplayer (TMPCompatAdapter)
    /// and invoked directly in single-player so Grimoire upgrades, Tome quests, Support Class
    /// Specializations, and Weather Mage front controls stay lockstep-synced across peers.
    /// </summary>
    public static class TM_SyncedCommands
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetActiveVisualAspect(Pawn pawn, string aspectDefName)
        {
            Visuals.ElementalVisualAspects.SetActiveAspect(pawn, aspectDefName);
        }

        // ==================== GRIMOIRE CLASSIC & PROGRESSION COMMANDS ====================

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void UpgradeMagicSkill(Pawn pawn, string abilityDefName, string skillLabel, int expectedLevel)
        {
            var magic = pawn?.GetCompAbilityUserMagic();
            var data = magic?.MagicData;
            if (data == null || string.IsNullOrEmpty(abilityDefName) || string.IsNullOrEmpty(skillLabel)) return;
            var ability = DefDatabase<TMAbilityDef>.GetNamedSilentFail(abilityDefName);
            if (ability == null) return;
            MagicPowerSkill skill = data.GetSkill_Power(ability)?.label == skillLabel ? data.GetSkill_Power(ability)
                : data.GetSkill_Efficiency(ability)?.label == skillLabel ? data.GetSkill_Efficiency(ability)
                : data.GetSkill_Versatility(ability)?.label == skillLabel ? data.GetSkill_Versatility(ability)
                : null;
            if (skill == null || skill.level != expectedLevel || skill.level >= skill.levelMax || data.MagicAbilityPoints < skill.costToLevel)
                return;
            skill.level++;
            data.MagicAbilityPoints -= skill.costToLevel;
            GrimoireKnowledge.SyncRank(pawn, ability, skill.label, skill.level);
            ClassIdentity.Component(pawn)?.SpiritRebirth?.MarkHealthFormDirty();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LearnMagicPower(Pawn pawn, string abilityDefName)
        {
            var magic = pawn?.GetCompAbilityUserMagic();
            var data = magic?.MagicData;
            if (data == null || string.IsNullOrEmpty(abilityDefName)) return;
            var power = data.AllMagicPowers?.FirstOrDefault(p => p?.abilityDef?.defName == abilityDefName);
            if (power == null || power.learned || data.MagicAbilityPoints < power.learnCost || !ClassSpellAccess.CanLearn(pawn, power))
                return;
            power.learned = true;
            GrimoireKnowledge.SyncEntry(pawn, power.abilityDef, power.level, true);
            TMAbilityDef ability = (TMAbilityDef)power.abilityDef;
            if (power.abilityDef.defName != "TM_TechnoBit" && ability.shouldInitialize)
            {
                magic.AddPawnAbility(power.abilityDef);
            }
            if (power.abilityDef.defName == "TM_TechnoWeapon")
            {
                magic.AddPawnAbility(TorannMagicDefOf.TM_NanoStimulant);
                var nano = data.MagicPowersStandalone?.FirstOrDefault(x => x.abilityDef == TorannMagicDefOf.TM_NanoStimulant);
                if (nano != null) nano.learned = true;
            }
            if (power.abilityDef.defName == "TM_Recall")
            {
                magic.spell_Recall = true;
            }
            if (ability.childAbilities != null)
            {
                foreach (AbilityUser.AbilityDef childDef in ability.childAbilities)
                {
                    if (childDef is TMAbilityDef child)
                    {
                        var childOwner = data.AllMagicPowers?.FirstOrDefault(x => x?.TMabilityDefs != null && x.TMabilityDefs.Contains(child));
                        if (childOwner != null)
                        {
                            childOwner.learned = true;
                            GrimoireKnowledge.SyncEntry(pawn, childOwner.abilityDef, childOwner.level, true);
                        }
                        if (child.shouldInitialize)
                            magic.AddPawnAbility(child);
                    }
                }
            }
            data.MagicAbilityPoints -= power.learnCost;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LevelUpMagicPower(Pawn pawn, string abilityDefName, int expectedLevel)
        {
            var magic = pawn?.GetCompAbilityUserMagic();
            var data = magic?.MagicData;
            if (data == null || string.IsNullOrEmpty(abilityDefName)) return;
            var power = data.AllMagicPowers?.FirstOrDefault(p => p?.abilityDef?.defName == abilityDefName);
            if (power == null || !power.learned || power.level != expectedLevel || power.level >= power.maxLevel || data.MagicAbilityPoints < power.costToLevel)
                return;
            magic.LevelUpPower(power);
            data.MagicAbilityPoints -= power.costToLevel;
            GrimoireKnowledge.SyncEntry(pawn, power.abilityDef, power.level, power.learned);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BuyMagicStat(Pawn pawn, string statLabel, int expectedLevel)
        {
            var data = pawn?.GetCompAbilityUserMagic()?.MagicData;
            if (data == null || string.IsNullOrEmpty(statLabel) || data.MagicAbilityPoints < 1) return;
            MagicPowerSkill stat = (data.SpiritEnergyCapacity?.label == statLabel ? data.SpiritEnergyCapacity : null)
                ?? data.MagicPowerSkill_global_regen?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_global_eff?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_global_spirit?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_Cantrips?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_WandererCraft?.FirstOrDefault(s => s?.label == statLabel);
            if (stat == null || stat.level != expectedLevel || stat.level >= stat.levelMax) return;
            stat.level++;
            data.MagicAbilityPoints--;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void UpgradeMightSkill(Pawn pawn, string abilityDefName, string skillLabel, int expectedLevel)
        {
            var might = pawn?.GetCompAbilityUserMight();
            var data = might?.MightData;
            if (data == null || string.IsNullOrEmpty(abilityDefName) || string.IsNullOrEmpty(skillLabel)) return;
            var ability = DefDatabase<TMAbilityDef>.GetNamedSilentFail(abilityDefName);
            if (ability == null) return;
            MightPowerSkill skill = data.GetSkill_Power(ability)?.label == skillLabel ? data.GetSkill_Power(ability)
                : data.GetSkill_Efficiency(ability)?.label == skillLabel ? data.GetSkill_Efficiency(ability)
                : data.GetSkill_Versatility(ability)?.label == skillLabel ? data.GetSkill_Versatility(ability)
                : null;
            if (skill == null || skill.level != expectedLevel || skill.level >= skill.levelMax || data.MightAbilityPoints < skill.costToLevel)
                return;
            skill.level++;
            data.MightAbilityPoints -= skill.costToLevel;
            GrimoireKnowledge.SyncRank(pawn, ability, skill.label, skill.level);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LearnMightPower(Pawn pawn, string abilityDefName)
        {
            var might = pawn?.GetCompAbilityUserMight();
            var data = might?.MightData;
            if (data == null || string.IsNullOrEmpty(abilityDefName)) return;
            var power = data.AllMightPowers?.FirstOrDefault(p => p?.abilityDef?.defName == abilityDefName);
            if (power == null || power.learned || data.MightAbilityPoints < power.learnCost)
                return;
            power.learned = true;
            GrimoireKnowledge.SyncEntry(pawn, power.abilityDef, power.level, true);
            TMAbilityDef mightAbility = (TMAbilityDef)power.abilityDef;
            might.AddPawnAbility(mightAbility);
            if (mightAbility.childAbilities != null)
            {
                foreach (AbilityUser.AbilityDef childDef in mightAbility.childAbilities)
                {
                    if (childDef is TMAbilityDef child)
                    {
                        var childOwner = data.AllMightPowers?.FirstOrDefault(x => x?.TMabilityDefs != null && x.TMabilityDefs.Contains(child));
                        if (childOwner != null)
                        {
                            childOwner.learned = true;
                            GrimoireKnowledge.SyncEntry(pawn, childOwner.abilityDef, childOwner.level, true);
                        }
                        if (child.shouldInitialize)
                            might.AddPawnAbility(child);
                    }
                }
            }
            data.MightAbilityPoints -= power.learnCost;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LevelUpMightPower(Pawn pawn, string abilityDefName, int expectedLevel)
        {
            var might = pawn?.GetCompAbilityUserMight();
            var data = might?.MightData;
            if (data == null || string.IsNullOrEmpty(abilityDefName)) return;
            var power = data.AllMightPowers?.FirstOrDefault(p => p?.abilityDef?.defName == abilityDefName);
            if (power == null || !power.learned || power.level != expectedLevel || power.level >= power.maxLevel || data.MightAbilityPoints < power.costToLevel)
                return;
            might.LevelUpPower(power);
            data.MightAbilityPoints -= power.costToLevel;
            GrimoireKnowledge.SyncEntry(pawn, power.abilityDef, power.level, power.learned);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BuyMightStat(Pawn pawn, string statLabel, int expectedLevel)
        {
            var data = pawn?.GetCompAbilityUserMight()?.MightData;
            if (data == null || string.IsNullOrEmpty(statLabel) || data.MightAbilityPoints < 1) return;
            MightPowerSkill stat = data.MightPowerSkill_global_refresh?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_seff?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_strength?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_endurance?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_FieldTraining?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_WayfarerCraft?.FirstOrDefault(s => s?.label == statLabel);
            if (stat == null || stat.level != expectedLevel || stat.level >= stat.levelMax) return;
            stat.level++;
            data.MightAbilityPoints -= 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ChooseNoviceSpell(Pawn pawn, string abilityDefName)
        {
            if (pawn == null || string.IsNullOrEmpty(abilityDefName)) return;
            NoviceLearning.TryLearn(pawn, abilityDefName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AdvanceCustomClassStage(Pawn pawn, string profileId)
        {
            if (pawn == null || string.IsNullOrEmpty(profileId)) return;
            CustomClassProgression.TryAdvanceStage(pawn, profileId);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RequestTomeEncounter(Pawn pawn, string profileId, bool rift)
        {
            if (pawn == null || string.IsNullOrEmpty(profileId)) return;
            ClassTomeQuestOffer.RequestEncounter(pawn, profileId, rift);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RespecSkillPoints(Pawn pawn, bool magic)
        {
            if (pawn == null) return;
            if (TM_SkillPointRespec.TryRespec(pawn, magic, out int refunded) && pawn.Faction == Faction.OfPlayer)
            {
                string branch = (magic ? "TM_Header" : "TM_HeaderMight").Translate().ToString();
                string msg = LanguageDatabase.activeLanguage != null && "TM_Respec_DoneMessage".CanTranslate()
                    ? "TM_Respec_DoneMessage".Translate(pawn.LabelShortCap, refunded, branch).ToString()
                    : $"{pawn.LabelShortCap}: refunded {refunded} {branch} skill points.";
                Messages.Message(msg, pawn, MessageTypeDefOf.PositiveEvent, historical: false);
            }
        }

        // ==================== SUPPORT CLASS SPECIALIZATIONS ====================

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetBardCadence(Pawn actor, Pawn owner, int cadence)
        {
            if (owner == null || !Enum.IsDefined(typeof(BardCadence), cadence)) return;
            var mode = (BardCadence)cadence;
            GameComponent_SupportSpecializations.CurrentState.SetBardCadence(owner, mode);
            if (actor != null)
            {
                SupportClassSpecializations.Notify(actor,
                    () => "TM_BardRepertoireChanged".Translate(actor.LabelShort, BardSupportSystem.CadenceShortLabel(mode)),
                    MessageTypeDefOf.NeutralEvent);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BardConcert(Pawn actor, Pawn target, Pawn owner)
            => BardSupportSystem.TryDiplomaticPerformance(actor, target, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BardFinale(Pawn actor, Pawn owner)
            => BardSupportSystem.TryFinale(actor, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetPriestWardMode(Pawn owner, int wardKind)
        {
            if (owner == null || !Enum.IsDefined(typeof(PriestWardKind), wardKind)) return;
            GameComponent_SupportSpecializations.CurrentState.SetPriestWardMode(owner, (PriestWardKind)wardKind);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PriestDismissWard(Pawn owner, Pawn targetPawn, string hediffDefName)
        {
            if (owner == null || targetPawn?.health?.hediffSet == null || string.IsNullOrEmpty(hediffDefName)) return;
            var hd = targetPawn.health.hediffSet.hediffs.FirstOrDefault(h =>
                h?.def?.defName == hediffDefName && h.TryGetComp<HediffComp_PriestWard>()?.priestPawn == owner);
            if (hd != null) targetPawn.health.RemoveHediff(hd);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PriestDismissAllWards(Pawn owner)
        {
            if (owner == null) return;
            foreach (var pair in PriestSupportSystem.ActiveWardsFor(owner))
                pair.pawn.health?.RemoveHediff(pair.ward);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PriestBestowWard(Pawn actor, Pawn target, int wardKind, Pawn owner)
        {
            if (!Enum.IsDefined(typeof(PriestWardKind), wardKind)) return;
            PriestSupportSystem.TryBestowWard(actor, target, (PriestWardKind)wardKind, owner);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PriestPrayerOfRelief(Pawn actor, Pawn target, Pawn owner)
            => PriestSupportSystem.TryPrayerOfRelief(actor, target, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EmpathSymbioticSurge(Pawn host, Pawn symbiote)
            => EmpathSupportSystem.TrySymbioticSurge(host, symbiote);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EmpathSeverSymbiosis(Pawn symbiote, Pawn host)
            => EmpathSupportSystem.TrySeverSymbiosis(symbiote, host, false);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EmpathCalmBreak(Pawn actor, Pawn target, Pawn owner)
            => EmpathSupportSystem.TryCalmBreak(actor, target, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EmpathShareBurden(Pawn actor, Pawn target, Pawn owner)
            => EmpathSupportSystem.TryShareBurden(actor, target, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EmpathKindlePassion(Pawn actor, Pawn target, SkillDef skill, Pawn owner)
            => EmpathSupportSystem.TryKindlePassion(actor, target, skill, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetEnchanterRuneMode(Pawn actor, Pawn owner, int runeKind)
        {
            if (owner == null || !Enum.IsDefined(typeof(EnchanterRuneKind), runeKind)) return;
            var mode = (EnchanterRuneKind)runeKind;
            GameComponent_SupportSpecializations.CurrentState.SetEnchanterRuneMode(owner, mode);
            if (actor != null)
            {
                SupportClassSpecializations.Notify(actor,
                    () => "TM_EnchanterRuneSelected".Translate(actor.LabelShort, EnchanterSupportSystem.RuneLabel(mode)),
                    MessageTypeDefOf.NeutralEvent);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnchanterDispelStone(Pawn owner, Thing stone)
        {
            var magic = owner?.GetCompAbilityUserMagic();
            if (magic != null && stone != null) EnchanterSupportSystem.TryDispelSingleStone(magic, stone);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnchanterDispelPawnRune(Pawn owner, Pawn target)
        {
            var magic = owner?.GetCompAbilityUserMagic();
            if (magic != null && target != null) EnchanterSupportSystem.TryDispelSinglePawnRune(magic, target);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnchanterUnbindBench(Building bench)
        {
            if (bench != null) GameComponent_SupportSpecializations.CurrentState.UnbindEnchantedBench(bench);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void EnchanterBindArtifice(Pawn actor, Building bench, Pawn owner)
            => EnchanterSupportSystem.TryBindArtifice(actor, bench, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CommanderFocusFire(Pawn actor, Pawn target, Pawn owner)
            => CommanderSupportSystem.TryFocusFire(actor, target, owner);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ApothecaryBrewInfusion(Pawn actor, Pawn owner)
            => ApothecarySupportSystem.TryBrewInfusion(actor, owner);

        // ==================== WEATHER MAGE ====================

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void TuneWeatherFront(Pawn actor, int step)
        {
            if (actor?.Map != null) WeatherMageEffects.TuneActiveFront(actor.Map, step, actor);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void DismissWeatherFront(Pawn actor)
        {
            if (actor?.Map != null) WeatherMageEffects.DismissActiveFront(actor.Map, actor);
        }

        // ==================== GOLEM GRIMOIRE & COMPONENT ORDERS ====================

        private static Golems.Building_TMGolemBase ResolveGolemWorkstation(Thing target, out Golems.TMPawnGolem activeGolem)
        {
            activeGolem = null;
            if (target is Golems.Building_TMGolemBase st)
            {
                activeGolem = st.GolemPawn != null && st.GolemPawn.Spawned ? st.GolemPawn : null;
                return st;
            }
            if (target is Golems.TMPawnGolem gp)
            {
                activeGolem = gp;
                return gp.Golem?.InnerWorkstation ?? gp.Golem?.dormantThing;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GolemToggleActiveState(Thing golemOrStation)
        {
            if (golemOrStation is Golems.TMPawnGolem gp && gp.Spawned)
            {
                gp.RequestDeactivate();
            }
            else if (golemOrStation is Golems.Building_TMGolemBase st && st.Spawned)
            {
                st.ToggleActivation();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GolemSetUpgradeEnabled(Thing golemOrStation, string upgradeDefName, bool enabled)
        {
            if (string.IsNullOrEmpty(upgradeDefName)) return;
            Golems.CompGolem comp = (golemOrStation as Golems.TMPawnGolem)?.Golem
                ?? (golemOrStation as Golems.Building_TMGolemBase)?.GolemComp;
            Golems.TM_GolemUpgrade upg = comp?.Upgrades?.FirstOrDefault(u => u?.golemUpgradeDef?.defName == upgradeDefName);
            if (upg == null || upg.currentLevel <= 0) return;
            upg.enabled = enabled;
            if (comp.PawnGolem is Golems.TMHollowGolem hollow)
            {
                hollow.PostGolemActivate();
            }
            comp.PawnGolem?.ValidRangedVerbs(forceUpdate: true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GolemOrderComponentOnTable(Thing worktableThing, string producerRecipeDefName, int itemsNeeded)
        {
            if (!(worktableThing is Building_WorkTable worktable) || string.IsNullOrEmpty(producerRecipeDefName) || itemsNeeded <= 0) return;
            RecipeDef rec = DefDatabase<RecipeDef>.GetNamedSilentFail(producerRecipeDefName);
            if (rec == null) return;
            Golems.GolemComponentOrderPlanner.QueueComponentOrder(worktable, rec, itemsNeeded);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GolemQueueUpgrade(Thing golemOrStation, string upgradeDefName, bool recallIfActive)
        {
            if (string.IsNullOrEmpty(upgradeDefName)) return;
            var upgDef = DefDatabase<TMDefs.TM_GolemUpgradeDef>.GetNamedSilentFail(upgradeDefName);
            if (upgDef == null) return;
            Golems.Building_TMGolemBase station = ResolveGolemWorkstation(golemOrStation, out Golems.TMPawnGolem activeGolem);
            if (station == null) return;
            if (Golems.GolemComponentOrderPlanner.QueueGolemUpgradeBill(station, upgDef)
                && recallIfActive && activeGolem != null && activeGolem.Spawned)
            {
                activeGolem.RequestDeactivate();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GolemOrderAllAndQueueUpgrade(Thing golemOrStation, string upgradeDefName, bool recallIfActive)
        {
            if (string.IsNullOrEmpty(upgradeDefName)) return;
            var upgDef = DefDatabase<TMDefs.TM_GolemUpgradeDef>.GetNamedSilentFail(upgradeDefName);
            if (upgDef == null) return;
            Golems.Building_TMGolemBase station = ResolveGolemWorkstation(golemOrStation, out Golems.TMPawnGolem activeGolem);
            if (station == null) return;
            Golems.GolemComponentOrderPlanner.OrderAllMissingAndQueueUpgrade(station, upgDef, out bool queued);
            if (queued && recallIfActive && activeGolem != null && activeGolem.Spawned)
            {
                activeGolem.RequestDeactivate();
            }
        }

        // ==================== ARCANE IMPLANTER & PORTAL GIZMOS ====================

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OrderArcaneImplanterJob(Pawn caster, Thing implanter, Thing implantItem, Pawn recipient, int bodyPartIndex)
        {
            if (caster == null || implanter == null || implantItem == null || recipient == null || bodyPartIndex < 0)
                return;
            JobDef jDef = DefDatabase<JobDef>.GetNamedSilentFail("TM_UseArcaneImplanter");
            if (jDef == null || caster.jobs == null) return;
            var job = JobMaker.MakeJob(jDef, implanter, implantItem, recipient);
            job.count = bodyPartIndex;
            caster.jobs.TryTakeOrderedJob(job, Verse.AI.JobTag.Misc);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OrderCrystalImplantOverchargeJob(Pawn actor, Thing crystal, Pawn recipient, int bodyPartIndex)
        {
            if (actor == null || crystal == null || recipient == null || bodyPartIndex < 0)
                return;
            JobDef jDef = DefDatabase<JobDef>.GetNamedSilentFail("TM_OverchargeArcaneImplant");
            if (jDef == null || actor.jobs == null) return;
            var job = JobMaker.MakeJob(jDef, crystal, recipient);
            job.count = bodyPartIndex;
            actor.jobs.TryTakeOrderedJob(job, Verse.AI.JobTag.Misc);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PortalDispatchJob(Pawn actor, Thing portalThing, string jobDefName)
        {
            if (actor?.jobs == null || !(portalThing is Building_TMPortal portal) || !portal.Spawned || string.IsNullOrEmpty(jobDefName))
                return;
            JobDef jDef = DefDatabase<JobDef>.GetNamedSilentFail(jobDefName);
            if (jDef == null) return;
            var job = JobMaker.MakeJob(jDef, portal);
            actor.jobs.TryTakeOrderedJob(job, Verse.AI.JobTag.Misc);
        }

        // ==================== BLOCK 5: COMBAT CLASSES 2.0 & ARCANE ECONOMY 2.0 ====================

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ToggleLichMortalGuise(Pawn pawn)
        {
            ClassProgression.CombatClassModernization.ToggleLichMortalGuise(pawn);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BottleBloodReserve(Pawn pawn)
        {
            ClassProgression.CombatClassModernization.TryBottleBloodReserve(pawn);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void FireSoldierPistolVolley(Pawn actor, Pawn target)
        {
            ClassProgression.CombatClassModernization.TryFirePistolVolley(actor, target);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ActivateSoldierDoctrine(Pawn actor)
        {
            ClassProgression.CombatClassModernization.TryActivateSoldierDoctrine(actor);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ActivateShadowUmbralEclipse(Pawn actor)
        {
            ClassProgression.CombatClassModernization.TryActivateShadowUmbralEclipse(actor);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AwakenDualShadow(Pawn pawn, Thing circle)
        {
            ClassProgression.CombatClassModernization.TryAwakenDualShadow(pawn, circle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PerformMulticlassCircleRitual(Pawn pawn, Thing circle, Thing book, string targetKey, int choiceIndex)
        {
            ClassProgression.MulticlassSystem.TryPerformCircleRitual(pawn, circle, book, targetKey, choiceIndex);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void InvokeSoloDemon(Pawn pawn, Thing circle)
        {
            ClassProgression.CombatClassModernization.TrySoloDemonInvocation(pawn, circle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PhylacteryBind(Thing phylacteryThing, Pawn lich)
        {
            if (!(phylacteryThing is Buildings.Building_TMLichPhylactery ph)) return;
            if (lich == null) ph.Unbind();
            else ph.BindTo(lich);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PhylacteryRefuel(Thing phylacteryThing)
        {
            if (phylacteryThing is Buildings.Building_TMLichPhylactery ph)
                ph.RefuelFromMap();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ExecuteCircleMegaproject(Pawn caster, Thing circleThing, int megaprojectKind)
        {
            if (!(circleThing is Building_TMMagicCircleBase circle)) return;
            if (!Enum.IsDefined(typeof(ClassProgression.ArcaneMegaprojectKind), megaprojectKind)) return;
            ClassProgression.LargeCircleMegaprojects.TryExecuteMegaproject(
                caster, circle, (ClassProgression.ArcaneMegaprojectKind)megaprojectKind);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void RechargeSpellStaff(Pawn pawn, Thing staffThing)
        {
            SpellItems.CompSpellItem comp = SpellItems.SpellItemCasting.Comp(staffThing);
            comp?.TryRechargeWithMagicyte(pawn);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void BloodMageConvertHemogen(Pawn pawn, bool hemogenToBloodMagic)
        {
            DLC.DeepDlcExpansions.TryConvertBloodHemogen(pawn, hemogenToBloodMagic);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void HarmonizeManaPsyfocus(Pawn pawn)
        {
            DLC.DeepDlcExpansions.TryHarmonizeManaPsyfocus(pawn);
        }
    }
}
