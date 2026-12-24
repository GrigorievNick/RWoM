using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace TorannMagic.AetherFlow
{
    // ==================== 1. Core Tactical Aether Combat & AI Mage Repositioning ====================

    public static class AetherTacticalCombatUtility
    {
        private sealed class PawnCombatStamp
        {
            public int LastStarvationMoteTick = -9999;
            public int LastAiRepositionTick = -9999;
        }

        private static readonly ConditionalWeakTable<Pawn, PawnCombatStamp> PawnStamps =
            new ConditionalWeakTable<Pawn, PawnCombatStamp>();

        [ThreadStatic]
        private static bool inBonusEffectCallback;

        public static string SafeTranslate(string key, string fallback)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate().Resolve();
            return fallback;
        }

        public static string SafeTranslate1(string key, string fallbackFmt, int arg0)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate(arg0).Resolve();
            return string.Format(fallbackFmt, arg0);
        }

        public static bool IsNonGiftedPawn(Pawn p)
        {
            if (p == null || p.RaceProps == null || !p.RaceProps.Humanlike) return false;
            if (TM_Calc.IsUndead(p)) return false;
            if (TM_Calc.IsMagicUser(p) || TM_Calc.IsMightUser(p)) return false;
            if (ClassProgression.ClassEnrollment.HasChosenClass(p)) return false;
            return true;
        }

        public static bool IsAetherMuted(Pawn p)
        {
            if (!AetherFlowToggleUtility.IsEnabled || p?.health?.hediffSet == null) return false;
            HediffDef muteDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherMuteHD");
            return muteDef != null && p.health.hediffSet.HasHediff(muteDef);
        }

        public static bool HasAnimaBeltProtection(Pawn p)
        {
            if (!AetherFlowToggleUtility.IsEnabled || p?.apparel?.WornApparel == null) return false;
            if (!IsNonGiftedPawn(p)) return false;
            var worn = p.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                var belt = worn[i]?.GetComp<CompAetherModularBelt>();
                if (belt != null && belt.IsActiveNonMageMode(AetherCrucibleFuelMode.Anima))
                    return true;
            }
            return false;
        }

        public static bool IsTogglingOffActiveMaintainedAura(Pawn caster, TMAbilityDef def)
        {
            if (caster?.health?.hediffSet == null || def == null) return false;
            if (!TMDefs.TM_AutocastDefaults.NeverAutocast(def)) return false;
            // Allow turning off active maintained toggles freely even inside vacuum/silence
            var hediffs = caster.health.hediffSet.hediffs;
            string baseName = TMDefs.TM_AutocastDefaults.BaseName(def.defName);
            for (int i = 0; i < hediffs.Count; i++)
            {
                string hName = hediffs[i]?.def?.defName;
                if (!string.IsNullOrEmpty(hName) && hName.IndexOf(baseName.Replace("TM_", ""), StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static bool BlocksSpellCast(Pawn caster, PawnAbility ability, out string reason)
        {
            reason = string.Empty;
            if (caster == null)
                return false;

            // Witchfinder brand severs spellcasting regardless of the Aether Flow toggle.
            if (TorannMagic.Ideology.TM_WitchBrand.IsBranded(caster))
            {
                TMAbilityDef brandDef = ability?.Def as TMAbilityDef;
                bool brandMagical = ability is MagicAbility
                    || ability?.AbilityUser is CompAbilityUserMagic
                    || (brandDef != null && (brandDef.manaCost > 0f || brandDef.bloodCost > 0f));
                if (brandMagical && !IsTogglingOffActiveMaintainedAura(caster, brandDef))
                {
                    reason = SafeTranslate("TM_WitchfinderBrand_CannotCast", "Branded by a Witchfinder — severed from the mana weave!");
                    return true;
                }
            }

            if (!AetherFlowToggleUtility.IsEnabled || !caster.Spawned || caster.Map == null)
                return false;

            TMAbilityDef def = ability?.Def as TMAbilityDef;
            if (IsTogglingOffActiveMaintainedAura(caster, def))
                return false;

            bool isMagical = ability is MagicAbility
                || ability?.AbilityUser is CompAbilityUserMagic
                || (def != null && (def.manaCost > 0f || def.bloodCost > 0f));
            if (!isMagical)
                return false;

            // 1. Aether Mute (from Necrotic / Void Silence Grenades, Inquisitor Belt, or Void Arc Turret)
            if (IsAetherMuted(caster))
            {
                reason = SafeTranslate("TM_AetherMutedCannotCast", "Silenced by disruptive Aether Resonance — cannot weave spells!");
                return true;
            }

            // 2. Deep Aether Vacuum (< 12% ambient cell mana) blocks medium/heavy mana-drawing spells
            if (def != null && def.manaCost >= 0.20f)
            {
                var flow = MapComponent_AetherFlow.For(caster.Map);
                if (flow != null)
                {
                    LocalAetherCellSample s = flow.SampleCell(caster.Position);
                    if (s.Density < 0.12f)
                    {
                        int pct = Mathf.RoundToInt(s.Density * 100f);
                        reason = SafeTranslate1("TM_AetherVacuumBlocksHeavySpell", "Local Aether depleted ({0}%) — step into fresh mana current to cast heavy spells", pct);
                        return true;
                    }
                }
            }

            return false;
        }

        public static float GetMageCellManaCostFactor(Pawn caster, TMAbilityDef def)
        {
            if (!AetherFlowToggleUtility.IsEnabled || caster == null || !caster.Spawned || caster.Map == null)
                return 1f;
            if (def == null || def.manaCost <= 0f)
                return 1f;

            var flow = MapComponent_AetherFlow.For(caster.Map);
            if (flow == null) return 1f;

            LocalAetherCellSample s = flow.SampleCell(caster.Position);
            if (s.Density < 0.30f)
            {
                // Aether Starvation pocket (<30%): +35% to +85% personal MP drain on standard spells,
                // with the absolute pocket surcharge capped at +0.25 (+25 display mana) so 100+ cost
                // ultimate spells (e.g. Explosion!) do not balloon into 135..185+ cost traps.
                float rawFactor = Mathf.Lerp(1.85f, 1.35f, Mathf.Clamp01((s.Density - 0.10f) / 0.20f));
                float rawExtra = (rawFactor - 1f) * def.manaCost;
                float cappedExtra = Mathf.Min(rawExtra, 0.25f);
                return 1f + (cappedExtra / Mathf.Max(0.01f, def.manaCost));
            }
            if (s.Density >= 1.35f)
            {
                // Leyline Crest (>=135%): -10% to -18% personal MP cost!
                return Mathf.Lerp(0.90f, 0.82f, Mathf.Clamp01((s.Density - 1.35f) / 0.65f));
            }
            return 1f;
        }

        public static float GetMageCellWarmupFactor(Pawn caster, TMAbilityDef def)
        {
            if (!AetherFlowToggleUtility.IsEnabled || caster == null || !caster.Spawned || caster.Map == null)
                return 1f;
            if (def == null || def.manaCost <= 0f)
                return 1f;

            var flow = MapComponent_AetherFlow.For(caster.Map);
            if (flow == null) return 1f;

            LocalAetherCellSample s = flow.SampleCell(caster.Position);
            if (s.Density < 0.30f)
                return 1.50f; // +50% slower cast warmup inside sucked-dry pocket
            if (s.Density >= 1.35f)
                return 0.85f; // -15% crisper cast warmup on dense leyline stream
            return 1f;
        }

        public static bool CanEmitLiveMapVisuals(Map map) =>
            Current.ProgramState == ProgramState.Playing
            && Find.UIRoot != null
            && map?.flecks != null
            && LanguageDatabase.activeLanguage != null;

        public static Vector3 SafePawnVisualPos(Pawn p)
        {
            if (p == null) return Vector3.zero;
            if (Current.ProgramState == ProgramState.Playing && p.Drawer?.tweener != null && p.Map?.pawnDestinationReservationManager != null)
            {
                try
                {
                    return p.DrawPos;
                }
                catch
                {
                }
            }
            return p.Position.ToVector3Shifted();
        }

        public static void NotifyMageSpellCastInPocket(Pawn caster, TMAbilityDef def)
        {
            if (!AetherFlowToggleUtility.IsEnabled || caster == null || !caster.Spawned || caster.Map == null)
                return;
            if (!caster.IsColonist || def == null || def.manaCost <= 0.05f || !CanEmitLiveMapVisuals(caster.Map))
                return;

            var flow = MapComponent_AetherFlow.For(caster.Map);
            if (flow == null) return;

            LocalAetherCellSample s = flow.SampleCell(caster.Position);
            if (s.Density >= 0.30f) return;

            int now = Find.TickManager?.TicksGame ?? 0;
            PawnCombatStamp stamp = PawnStamps.GetValue(caster, _ => new PawnCombatStamp());
            if (now - stamp.LastStarvationMoteTick < 110) return;
            stamp.LastStarvationMoteTick = now;

            int pct = Mathf.RoundToInt(s.Density * 100f);
            MoteMaker.ThrowText(
                SafePawnVisualPos(caster) + new Vector3(0f, 0f, 0.45f),
                caster.Map,
                SafeTranslate1("TM_Mote_AetherStarved", "Эфирное голодание ({0}%)", pct),
                new Color(1.00f, 0.56f, 0.22f),
                2.5f);
        }

        public static float GetFighterAetherStaminaRegenFactor(Pawn fighter)
        {
            if (!AetherFlowToggleUtility.IsEnabled || fighter == null || !fighter.Spawned || fighter.Map == null)
                return 1f;
            var flow = MapComponent_AetherFlow.For(fighter.Map);
            if (flow == null) return 1f;

            LocalAetherCellSample s = flow.SampleCell(fighter.Position);
            if (s.Density > 1.12f)
            {
                return Mathf.Lerp(1.0f, 1.45f, Mathf.Clamp01((s.Density - 1.12f) / 0.88f));
            }
            return 1f;
        }

        /// <summary>
        /// Fighter ("Рассечение эфира"): melee blows physically disperse ambient mana out of the victim's cell,
        /// knocking enemy mages into Aether Starvation in close quarters!
        /// </summary>
        public static void ApplyFighterMeleeAetherCleave(Pawn attacker, Pawn victim)
        {
            if (!AetherFlowToggleUtility.IsEnabled || attacker == null || victim == null) return;
            if (!victim.Spawned || victim.Map == null) return;
            var flow = MapComponent_AetherFlow.For(victim.Map);
            var solver = flow?.Solver;
            if (solver == null || !solver.InBounds(victim.Position.x, victim.Position.z)) return;

            int vIdx = solver.CellToIndex(victim.Position.x, victim.Position.z);
            float dispersed = flow.TryConsumeAetherAt(victim.Position, 0.42f);
            if (dispersed <= 0.02f) return;

            // Scatter 60% of dispersed mana outward into cardinal cells so streams visibly part around the melee clash
            float share = (dispersed * 0.60f) * 0.25f;
            foreach (IntVec3 adj in GenAdj.CardinalDirections)
            {
                IntVec3 nc = victim.Position + adj;
                if (!solver.InBounds(nc.x, nc.z)) continue;
                int nIdx = solver.CellToIndex(nc.x, nc.z);
                if (solver.Permeability[nIdx] <= 0.03f) continue;
                flow.InjectAetherAt(nc, share, -1, 0f, adj.x * 0.24f, adj.z * 0.24f);
            }
            _ = vIdx;
        }

        /// <summary>
        /// Applies non-lethal Aether Mute (Эфирная немота) to a mage, interrupting any active spell warmup
        /// and burning a fraction of personal Mana.
        /// </summary>
        public static void AddOrAdjustHediffSafe(Pawn target, HediffDef def, float severity, bool takeMaxWithExisting = false)
        {
            if (target?.health?.hediffSet == null || def == null || severity <= 0f) return;
            Hediff existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
            {
                existing.Severity = takeMaxWithExisting
                    ? Mathf.Clamp(Mathf.Max(existing.Severity, severity), 0.01f, def.maxSeverity > 0f ? def.maxSeverity : 1f)
                    : Mathf.Clamp(existing.Severity + severity, 0.01f, def.maxSeverity > 0f ? def.maxSeverity : 1f);
                return;
            }
            if (target.RaceProps?.body == null)
            {
                // Headless synthetic pawn without BodyDef
                var raw = (Hediff)Activator.CreateInstance(def.hediffClass ?? typeof(Hediff));
                raw.def = def;
                raw.pawn = target;
                raw.Severity = Mathf.Clamp(severity, 0.01f, def.maxSeverity > 0f ? def.maxSeverity : 1f);
                target.health.hediffSet.hediffs.Add(raw);
                return;
            }
            if (takeMaxWithExisting)
            {
                Hediff added = HediffMaker.MakeHediff(def, target);
                added.Severity = Mathf.Clamp(severity, 0.01f, def.maxSeverity > 0f ? def.maxSeverity : 1f);
                target.health.AddHediff(added);
            }
            else
            {
                HealthUtility.AdjustSeverity(target, def, severity);
            }
        }

        public static bool ApplyAetherMute(Pawn target, float severity, float manaBurnFraction, bool showMote = true)
        {
            if (!AetherFlowToggleUtility.IsEnabled || target == null || target.Dead || target.health?.hediffSet == null)
                return false;
            if (!TM_Calc.IsMagicUser(target) && target.GetCompAbilityUserMagic()?.Mana == null)
                return false;

            HediffDef muteDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherMuteHD");
            if (muteDef == null) return false;

            AddOrAdjustHediffSafe(target, muteDef, severity, takeMaxWithExisting: true);

            // Burn personal Mana (and minor Stamina on hybrids)
            var magic = target.GetCompAbilityUserMagic();
            if (magic?.Mana != null && manaBurnFraction > 0f)
            {
                magic.Mana.CurLevel = Mathf.Max(0f, magic.Mana.CurLevel - (magic.Mana.MaxLevel * manaBurnFraction));
            }

            // Interrupt active spell warmup stance immediately!
            if (target.stances?.curStance is Stance_Warmup warmup
                && warmup.verb is Verb_UseAbility vAbil
                && (vAbil.Ability is MagicAbility || (vAbil.Ability?.Def as TMAbilityDef)?.manaCost > 0f))
            {
                target.stances.CancelBusyStanceSoft();
            }

            if (showMote && target.Spawned && target.Map != null && CanEmitLiveMapVisuals(target.Map))
            {
                MoteMaker.ThrowText(
                    SafePawnVisualPos(target) + new Vector3(0f, 0f, 0.5f),
                    target.Map,
                    SafeTranslate("TM_Mote_AetherSilenced", "Эфирная немота!"),
                    new Color(0.62f, 0.92f, 0.88f),
                    2.6f);
            }
            return true;
        }

        /// <summary>
        /// Tactical AI Mage micro-repositioning: when an enemy AI mage sucks their 3x3 cell pocket below 28% aether,
        /// they step 3-5 cells sideways into a fresh mana stream while keeping combat range &amp; cover!
        /// </summary>
        public static bool TryTacticalAIMageReposition(Pawn mage, Thing opponent)
        {
            if (!AetherFlowToggleUtility.IsEnabled || mage == null || !mage.Spawned || mage.Map == null)
                return false;
            if (mage.Dead || mage.Downed || mage.InMentalState || mage.IsBurning() || mage.jobs == null || mage.pather == null)
                return false;
            if (mage.pather.Moving || AutoCast.TM_AutocastCombat.IsAbilityJob(mage.CurJob))
                return false;
            if (mage.stances?.curStance is Stance_Warmup)
                return false;

            var flow = MapComponent_AetherFlow.For(mage.Map);
            if (flow == null) return false;

            LocalAetherCellSample curSample = flow.SampleCell(mage.Position);
            if (curSample.Density >= 0.28f)
                return false;

            int now = Find.TickManager?.TicksGame ?? 0;
            PawnCombatStamp stamp = PawnStamps.GetValue(mage, _ => new PawnCombatStamp());
            if (now - stamp.LastAiRepositionTick < 150)
                return false;

            if (! TryFindBestNearbyAetherCombatCell(mage, opponent, flow, curSample.Density, out IntVec3 bestCell))
                return false;

            stamp.LastAiRepositionTick = now;
            Job moveJob = JobMaker.MakeJob(JobDefOf.Goto, bestCell);
            moveJob.expiryInterval = 145;
            moveJob.checkOverrideOnExpire = true;
            moveJob.locomotionUrgency = LocomotionUrgency.Sprint;
            mage.jobs.StartJob(moveJob, JobCondition.InterruptForced);
            return true;
        }

        public static bool TryFindBestNearbyAetherCombatCell(
            Pawn mage,
            Thing opponent,
            MapComponent_AetherFlow flow,
            float currentDensity,
            out IntVec3 bestCell)
        {
            bestCell = IntVec3.Invalid;
            Map map = mage?.Map;
            if (map == null || flow == null) return false;

            float minDesiredDensity = Mathf.Max(0.48f, currentDensity + 0.24f);
            float bestScore = -9999f;
            IntVec3 origin = mage.Position;
            IntVec3 oppPos = opponent != null && opponent.Spawned ? opponent.Position : IntVec3.Invalid;

            int count = GenRadial.NumCellsInRadius(5.2f);
            for (int i = 1; i < count; i++)
            {
                IntVec3 c = origin + GenRadial.RadialPattern[i];
                if (!c.InBounds(map)) continue;
                float stepDist = c.DistanceTo(origin);
                if (stepDist < 2.1f) continue; // Step outside the immediate 3x3 drained pocket
                if (map.pathing != null)
                {
                    if (!c.Standable(map)) continue;
                    if (c.ContainsStaticFire(map)) continue;
                }
                else
                {
                    Building ed = map.edificeGrid?[c];
                    if (ed?.def?.passability == Traversability.Impassable) continue;
                }
                if (map.thingGrid != null && c.GetFirstPawn(map) != null) continue;

                LocalAetherCellSample cs = flow.SampleCell(c);
                if (cs.Density < minDesiredDensity) continue;
                if (cs.Impurity0 > 0.35f && !TM_Calc.IsNecromancer(mage) && !TM_Calc.IsUndead(mage)) continue;

                if (map.reachability != null && map.pathing != null && !mage.CanReach(c, PathEndMode.OnCell, Danger.Some))
                    continue;

                float score = cs.Density * 40f - stepDist * 1.8f;
                if (oppPos.IsValid)
                {
                    float dToOpp = c.DistanceTo(oppPos);
                    // Keep comfortable mage casting distance (6..22 cells)
                    if (dToOpp < 4.5f) score -= (4.5f - dToOpp) * 9f;
                    else if (dToOpp > 23f) score -= (dToOpp - 23f) * 4f;
                    else score += 10f;

                    if (map.edificeGrid != null && GenSight.LineOfSight(c, oppPos, map))
                        score += 18f;

                    if (map.coverGrid != null)
                    {
                        float cover = CoverUtility.CalculateOverallBlockChance(c, oppPos, map);
                        score += cover * 22f;
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCell = c;
                }
            }

            return bestCell.IsValid;
        }

        public static bool IsMagicalOrAbilityDamage(DamageInfo dinfo)
        {
            if (dinfo.Def == null) return false;
            string dn = dinfo.Def.defName ?? string.Empty;
            if (dn.StartsWith("TM_", StringComparison.Ordinal)
                || dn.IndexOf("Magic", StringComparison.OrdinalIgnoreCase) >= 0
                || dn.IndexOf("Arcane", StringComparison.OrdinalIgnoreCase) >= 0
                || dn.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0
                || dn.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0
                || dn.IndexOf("Holy", StringComparison.OrdinalIgnoreCase) >= 0
                || dn.IndexOf("Spirit", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (dinfo.Weapon != null && dinfo.Weapon.defName != null && dinfo.Weapon.defName.StartsWith("TM_", StringComparison.Ordinal))
            {
                // Ability verbs without physical guns often report ability/projectile defs
                if (!dinfo.Weapon.IsWeapon) return true;
            }
            if (dinfo.Instigator is Pawn caster && TM_Calc.IsMagicUser(caster) && dinfo.Weapon == null)
                return true;
            return false;
        }

        internal static void RunGuardedBonusEffect(Action action)
        {
            if (inBonusEffectCallback || action == null) return;
            inBonusEffectCallback = true;
            try
            {
                action();
            }
            finally
            {
                inBonusEffectCallback = false;
            }
        }
    }

    // ==================== 2. Non-Lethal Necrotic & Void Aether Silence Grenades ====================

    public class AetherSilenceGrenadeExtension : DefModExtension
    {
        public bool isVoidCollapse = false;
        public float cloudRadius = 3.7f;
        public float muteSeverity = 0.85f;
        public float manaBurnFraction = 0.28f;
    }

    /// <summary>
    /// Zero-physical-damage explosion worker: keeps VerbProperties.HarmsHealth() == true so vanilla RimWorld
    /// AI raiders &amp; drafted colonists target and throw Aether Silence Grenades natively, while dealing 0.0 HP
    /// injury/building/item damage!
    /// </summary>
    public sealed class DamageWorker_AetherSilenceBlast : DamageWorker
    {
        public override DamageResult Apply(DamageInfo dinfo, Thing victim)
        {
            // Strictly 0 physical damage to pawns, apparel, buildings, and items!
            return new DamageResult();
        }

        public override void ExplosionAffectCell(Explosion explosion, IntVec3 c, List<Thing> damagedThings, List<Thing> ignoredThings, bool canThrowMotes)
        {
            if (canThrowMotes && explosion?.Map != null && c.InBounds(explosion.Map) && Rand.Chance(0.35f))
            {
                FleckMaker.ThrowLightningGlow(c.ToVector3Shifted(), explosion.Map, 0.65f);
            }
        }
    }

    public sealed class Projectile_AetherSilenceGrenade : Projectile_Explosive
    {
        protected override void Explode()
        {
            Map map = Map;
            IntVec3 pos = Position;
            var ext = def?.GetModExtension<AetherSilenceGrenadeExtension>();
            base.Explode();
            if (map != null && pos.IsValid && AetherFlowToggleUtility.IsEnabled)
            {
                DetonateSilenceGrenade(
                    map,
                    pos,
                    ext?.isVoidCollapse ?? false,
                    ext?.cloudRadius ?? 3.7f,
                    ext?.muteSeverity ?? 0.85f,
                    ext?.manaBurnFraction ?? 0.28f);
            }
        }

        public static int DetonateSilenceGrenade(
            Map map,
            IntVec3 center,
            bool isVoidCollapse,
            float radius = 3.7f,
            float muteSeverity = 0.85f,
            float manaBurnFraction = 0.28f)
        {
            if (map == null || !center.InBounds(map) || !AetherFlowToggleUtility.IsEnabled)
                return 0;

            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            int rInt = Mathf.CeilToInt(radius);
            int impSlot = isVoidCollapse ? TMAetherImpurityRegistry.SlotVoidHaze : TMAetherImpurityRegistry.SlotNecrotic;

            if (solver != null)
            {
                for (int dz = -rInt; dz <= rInt; dz++)
                {
                    for (int dx = -rInt; dx <= rInt; dx++)
                    {
                        IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                        if (!solver.InBounds(c.x, c.z)) continue;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist > radius) continue;

                        int idx = solver.CellToIndex(c.x, c.z);
                        if (solver.Permeability[idx] <= 0.02f) continue;

                        float falloff = 1f - (dist / (radius + 0.45f));
                        if (isVoidCollapse)
                        {
                            // Void Silence Grenade collapses ambient mana in the blast zone to 0% vacuum!
                            solver.ConsumeDensityImmediate(idx, 2.5f * falloff + 0.65f);
                        }
                        else
                        {
                            solver.ConsumeDensityImmediate(idx, 0.42f * falloff);
                        }

                        solver.AddImpurityImmediate(idx, impSlot, 0.84f * falloff);
                        if (dist > 0.3f)
                        {
                            float dirSign = isVoidCollapse ? -0.22f : 0.20f;
                            solver.AddVelocityImmediate(idx, (dx / dist) * dirSign * falloff, (dz / dist) * dirSign * falloff);
                        }
                    }
                }
            }

            int silencedMages = 0;
            System.Collections.Generic.List<Pawn> affectedPawns = null;
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null)
            {
                Core.RWoMEvents.RaiseAetherSilenceDetonated(
                    map, center, isVoidCollapse, radius, muteSeverity, manaBurnFraction, 0, null);
                return 0;
            }

            float radSq = radius * radius;
            HediffDef necroHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherNecroticChillHD");
            HediffDef voidHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherVoidDreadHD");
            HediffDef clarityHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD");

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.Position.DistanceToSquared(center) > radSq)
                    continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, center, p.Position))
                    continue;

                (affectedPawns ??= new System.Collections.Generic.List<Pawn>()).Add(p);

                if (AetherTacticalCombatUtility.ApplyAetherMute(p, muteSeverity, manaBurnFraction))
                {
                    silencedMages++;
                }

                bool isUndead = TM_Calc.IsUndead(p);
                bool isNonGifted = AetherTacticalCombatUtility.IsNonGiftedPawn(p);

                if (isVoidCollapse)
                {
                    if (isNonGifted && clarityHd != null && p.health?.hediffSet != null)
                    {
                        // Non-gifted soldiers inside the Void vacuum crater immediately gain Antimagic Clarity!
                        AetherTacticalCombatUtility.AddOrAdjustHediffSafe(p, clarityHd, 0.55f);
                    }
                    else if (!isUndead && !MapComponent_AetherFlow.IsDarkDisciplineCaster(p) && voidHd != null && p.health?.hediffSet != null)
                    {
                        AetherTacticalCombatUtility.AddOrAdjustHediffSafe(p, voidHd, 0.32f);
                    }
                }
                else
                {
                    if (isUndead)
                    {
                        HealFirstInjury(p, 8f);
                    }
                    else if (!isNonGifted && !TM_Calc.IsNecromancer(p) && necroHd != null && p.health?.hediffSet != null)
                    {
                        AetherTacticalCombatUtility.AddOrAdjustHediffSafe(p, necroHd, 0.32f);
                    }
                }
            }

            Core.RWoMEvents.RaiseAetherSilenceDetonated(
                map,
                center,
                isVoidCollapse,
                radius,
                muteSeverity,
                manaBurnFraction,
                silencedMages,
                affectedPawns);

            return silencedMages;
        }

        private static void HealFirstInjury(Pawn p, float amount)
        {
            var hediffs = p?.health?.hediffSet?.hediffs;
            if (hediffs == null) return;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury hi && !hi.IsPermanent())
                {
                    hi.Heal(amount);
                    break;
                }
            }
        }
    }

    // ==================== 3. Non-Mage Modular Aether Belt (5 Crystal Modes) ====================

    public class CompProperties_AetherModularBelt : CompProperties
    {
        public float maxShieldEnergy = 1.10f; // 110 damage capacity at 0.01 energy per damage point
        public float baseShieldRechargePerTick = 0.00085f;
        public int postHitRechargeDelayTicks = 195; // 3.25s pause after taking fire before shield regeneration resumes
        public int shieldBreakResetDurationTicks = 1500; // 25s reset window when broken
        public int ticksPerCrystalCharge = 180000; // 3 full in-game days per crystal

        public CompProperties_AetherModularBelt()
        {
            compClass = typeof(CompAetherModularBelt);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class Apparel_AetherModularBelt : Apparel
    {
        private static readonly Material BubbleMat = MaterialPool.MatFrom(
            "Other/ShieldBubble",
            ShaderDatabase.Transparent,
            new Color(0.32f, 0.90f, 1.00f, 0.78f));

        public override bool CheckPreAbsorbDamage(DamageInfo dinfo)
        {
            var comp = GetComp<CompAetherModularBelt>();
            if (comp != null && comp.TryAbsorbWithPureShield(dinfo))
                return true;
            return base.CheckPreAbsorbDamage(dinfo);
        }

        public override void DrawWornExtras()
        {
            base.DrawWornExtras();
            var comp = GetComp<CompAetherModularBelt>();
            if (comp == null || !comp.ShouldDrawShieldBubble) return;

            Pawn wearer = Wearer;
            if (wearer == null || !wearer.Spawned) return;
            float scale = Mathf.Lerp(1.22f, 1.55f, comp.ShieldEnergyFraction);
            Vector3 drawPos = wearer.Drawer.DrawPos;
            drawPos.y = AltitudeLayer.MoteOverhead.AltitudeFor();

            if (Visuals.TM_WaylithShaderEngine.UseGpuShaders)
            {
                Material sigilMat = Visuals.TM_WaylithShaderEngine.ArcaneSigilMat;
                if (sigilMat != null)
                {
                    float r = scale * 0.55f;
                    var block = Visuals.TM_WaylithShaderEngine.SharedBlock;
                    block.Clear();
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropGeom, new Vector4(drawPos.x, drawPos.z, r, 0f));
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropStyle, new Vector4(Visuals.TM_WaylithShaderEngine.TierShaderValue, 4.0f, Time.realtimeSinceStartup, 2.0f));
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropPrimary, new Vector4(0.18f, 0.88f, 0.96f, 0.72f * comp.ShieldEnergyFraction + 0.18f));
                    block.SetVector(Visuals.TM_WaylithShaderEngine.PropGlow, new Vector4(0.56f, 0.96f, 1.00f, 1.0f));
                    Matrix4x4 gm = Matrix4x4.TRS(drawPos, Quaternion.identity, new Vector3(r * 2.45f, 1f, r * 2.45f));
                    Graphics.DrawMesh(MeshPool.plane10, gm, sigilMat, 0, null, 0, block);
                    return;
                }
            }

            Matrix4x4 matrix = default;
            matrix.SetTRS(drawPos, Quaternion.AngleAxis(0f, Vector3.up), new Vector3(scale, 1f, scale));
            Graphics.DrawMesh(MeshPool.plane10, matrix, BubbleMat, 0);
        }

        public override IEnumerable<Gizmo> GetWornGizmos()
        {
            foreach (Gizmo g in base.GetWornGizmos())
                yield return g;

            var comp = GetComp<CompAetherModularBelt>();
            if (comp != null && AetherFlowToggleUtility.IsEnabled)
            {
                foreach (Gizmo cg in comp.GetWornBeltGizmos())
                    yield return cg;
            }
        }
    }

    public sealed class CompAetherModularBelt : ThingComp
    {
        private AetherCrucibleFuelMode loadedMode = AetherCrucibleFuelMode.Pure;
        private AetherCrucibleFuelMode desiredMode = AetherCrucibleFuelMode.Pure;
        private float crystalCharges = 1.0f; // Starts pre-charged with 1 Pure crystal from crafting!
        private float shieldEnergy = 1.10f;
        private int shieldBreakResetTicks = 0;
        private int rechargeCooldownTicks = 0;

        public CompProperties_AetherModularBelt Props => (CompProperties_AetherModularBelt)props;
        public Pawn Wearer => (parent as Apparel)?.Wearer;
        public AetherCrucibleFuelMode LoadedMode => loadedMode;
        public AetherCrucibleFuelMode DesiredMode => desiredMode;
        public float CrystalCharges => crystalCharges;
        public float ShieldEnergy => shieldEnergy;
        public float ShieldEnergyFraction => Props.maxShieldEnergy > 0f ? Mathf.Clamp01(shieldEnergy / Props.maxShieldEnergy) : 0f;

        public bool WearerEligibleNonMage => Wearer != null && AetherTacticalCombatUtility.IsNonGiftedPawn(Wearer);

        public bool HasCharge => AetherFlowToggleUtility.IsEnabled && crystalCharges > 0.001f;

        public bool IsActiveNonMageMode(AetherCrucibleFuelMode mode) =>
            HasCharge && WearerEligibleNonMage && loadedMode == mode;

        public bool ShouldDrawShieldBubble
        {
            get
            {
                if (!IsActiveNonMageMode(AetherCrucibleFuelMode.Pure) || shieldEnergy <= 0.02f || shieldBreakResetTicks > 0)
                    return false;
                Faction playerFac = Current.Game?.World?.factionManager != null ? Faction.OfPlayerSilentFail : null;
                bool isNonPlayer = Wearer.Faction != null && Wearer.Faction.def?.isPlayer != true && (playerFac == null || Wearer.Faction != playerFac);
                return Wearer.Drafted || Wearer.IsFighting() || Wearer.InAggroMentalState || isNonPlayer;
            }
        }

        public void ConfigureForTestingOrRaider(AetherCrucibleFuelMode mode, float charges = 1.0f)
        {
            loadedMode = mode;
            desiredMode = mode;
            crystalCharges = Mathf.Clamp(charges, 0f, 3f);
            shieldEnergy = Props.maxShieldEnergy;
            shieldBreakResetTicks = 0;
            rechargeCooldownTicks = 0;
        }

        public bool TryLoadCrystalFromThing(Thing crystalStack, AetherCrucibleFuelMode mode)
        {
            if (crystalStack == null || crystalStack.Destroyed || crystalStack.stackCount <= 0)
                return false;
            if (loadedMode != mode)
            {
                loadedMode = mode;
                desiredMode = mode;
                crystalCharges = Mathf.Min(3.0f, 1.0f);
            }
            else
            {
                if (crystalCharges > 2.85f) return false;
                crystalCharges = Mathf.Min(3.0f, crystalCharges + 1.0f);
            }
            crystalStack.SplitOff(1).Destroy(DestroyMode.Vanish);
            shieldEnergy = Props.maxShieldEnergy;
            shieldBreakResetTicks = 0;
            return true;
        }

        public bool TryAbsorbWithPureShield(DamageInfo dinfo)
        {
            if (!IsActiveNonMageMode(AetherCrucibleFuelMode.Pure)) return false;
            if (shieldBreakResetTicks > 0 || shieldEnergy <= 0.005f) return false;
            if (dinfo.Def != null && (dinfo.Def == DamageDefOf.SurgicalCut || dinfo.Def == DamageDefOf.ExecutionCut)) return false;

            if (dinfo.Def != null && (dinfo.Def == DamageDefOf.EMP || dinfo.Def.defName == "EMP"))
            {
                shieldEnergy = 0f;
                shieldBreakResetTicks = Mathf.Max(600, Props.shieldBreakResetDurationTicks);
                rechargeCooldownTicks = 0;
                return false;
            }

            bool isMeleeStrike = dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive;
            float meleeDisruptMult = isMeleeStrike ? 1.75f : 1.0f;
            float cost = Mathf.Max(0.01f, dinfo.Amount * 0.010f * meleeDisruptMult);
            shieldEnergy -= cost;
            crystalCharges = Mathf.Max(0f, crystalCharges - cost * 0.08f);
            rechargeCooldownTicks = Mathf.Max(rechargeCooldownTicks, Props.postHitRechargeDelayTicks);

            Pawn w = Wearer;
            if (w != null && w.Spawned && AetherTacticalCombatUtility.CanEmitLiveMapVisuals(w.Map))
            {
                SoundDefOf.EnergyShield_AbsorbDamage?.PlayOneShot(new TargetInfo(w.Position, w.Map));
                FleckMaker.ThrowLightningGlow(AetherTacticalCombatUtility.SafePawnVisualPos(w), w.Map, 0.85f);
            }

            if (shieldEnergy <= 0f)
            {
                shieldEnergy = 0f;
                shieldBreakResetTicks = Mathf.Max(600, Props.shieldBreakResetDurationTicks);
                rechargeCooldownTicks = 0;
                if (w != null && w.Spawned && AetherTacticalCombatUtility.CanEmitLiveMapVisuals(w.Map))
                    FleckMaker.Static(AetherTacticalCombatUtility.SafePawnVisualPos(w), w.Map, FleckDefOf.ExplosionFlash, 1.4f);
            }
            return true;
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!AetherFlowToggleUtility.IsEnabled) return;

            Pawn w = Wearer;
            if (w == null || w.Dead) return;

            int tick = Find.TickManager?.TicksGame ?? 0;

            // Try auto-reloading crystal from wearer's inventory when low
            if (crystalCharges < 0.25f && tick % 180 == 0)
            {
                TryAutoReloadFromInventory(w);
            }

            if (!WearerEligibleNonMage || crystalCharges <= 0.001f)
                return;

            // Gentle passive crystal drain while worn & active
            float drainPerTick = 1.0f / Mathf.Max(30000, Props.ticksPerCrystalCharge);
            crystalCharges = Mathf.Max(0f, crystalCharges - drainPerTick);

            if (loadedMode == AetherCrucibleFuelMode.Pure)
            {
                if (shieldBreakResetTicks > 0)
                {
                    shieldBreakResetTicks--;
                    if (shieldBreakResetTicks == 0)
                        shieldEnergy = Props.maxShieldEnergy * 0.25f;
                }
                else if (rechargeCooldownTicks > 0)
                {
                    // Pause shield regeneration while actively under fire so sustained attacks reliably break the shield!
                    rechargeCooldownTicks--;
                }
                else if (shieldEnergy < Props.maxShieldEnergy)
                {
                    float aetherMult = 1.0f;
                    if (w.Spawned && w.Map != null)
                    {
                        var flow = MapComponent_AetherFlow.For(w.Map);
                        if (flow != null)
                        {
                            LocalAetherCellSample s = flow.SampleCell(w.Position);
                            aetherMult = Mathf.Lerp(0.45f, 1.65f, Mathf.Clamp01(s.Density / 1.55f));
                            // Pure belt sips ambient mana from the cell while recharging shield, denying enemy mages!
                            if (tick % 15 == 0 && s.Density > 0.08f)
                                flow.TryConsumeAetherAt(w.Position, 0.025f);
                        }
                    }
                    shieldEnergy = Mathf.Min(Props.maxShieldEnergy, shieldEnergy + Props.baseShieldRechargePerTick * aetherMult);
                }
            }

            // Refresh mode-specific buff hediffs every 60 ticks
            if (tick % 60 == 0 && w.health?.hediffSet != null)
            {
                SyncBeltModeHediffs(w, tick);
            }
        }

        private void SyncBeltModeHediffs(Pawn w, int tick)
        {
            HediffDef wildHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherBeltWildOverclockHD");
            HediffDef inqHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherBeltInquisitorHD");
            HediffDef animaHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherBeltAnimaRegenHD");

            if (loadedMode == AetherCrucibleFuelMode.Wild && wildHd != null)
            {
                AetherTacticalCombatUtility.AddOrAdjustHediffSafe(w, wildHd, 0.45f);
            }
            else if ((loadedMode == AetherCrucibleFuelMode.Necrotic || loadedMode == AetherCrucibleFuelMode.Void) && inqHd != null)
            {
                AetherTacticalCombatUtility.AddOrAdjustHediffSafe(w, inqHd, 0.45f);
            }
            else if (loadedMode == AetherCrucibleFuelMode.Anima && animaHd != null)
            {
                AetherTacticalCombatUtility.AddOrAdjustHediffSafe(w, animaHd, 0.45f);
                if (tick % 120 == 0)
                {
                    // Active field bio-regeneration on bleeding / fresh wounds
                    var hediffs = w.health.hediffSet.hediffs;
                    for (int i = 0; i < hediffs.Count; i++)
                    {
                        if (hediffs[i] is Hediff_Injury hi && !hi.IsPermanent())
                        {
                            hi.Heal(1.25f);
                            crystalCharges = Mathf.Max(0f, crystalCharges - 0.004f);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Triggered when the non-mage wearer hits an enemy with any ordinary ranged gun or melee weapon!
        /// - Wild mode: arcs shock damage and detonates dense mana (>120%) or miasma (>25%) pockets under the target!
        /// - Necrotic / Void (Inquisitor) mode: burns 12% Mana and applies 3.5s Aether Mute, interrupting enemy spellcasts!
        /// </summary>
        public void NotifyOwnerDealtHit(Pawn attacker, Pawn victim, DamageInfo dinfo)
        {
            if (!HasCharge || !WearerEligibleNonMage || victim == null || victim.Dead || attacker == victim)
                return;

            if (loadedMode == AetherCrucibleFuelMode.Wild)
            {
                crystalCharges = Mathf.Max(0f, crystalCharges - 0.008f);
                AetherTacticalCombatUtility.RunGuardedBonusEffect(() =>
                {
                    victim.TakeDamage(new DamageInfo(DamageDefOf.EMP, 6f, 0.5f, -1f, attacker));
                    if (victim.Spawned && victim.Map != null)
                    {
                        TryDetonateTargetAetherPocket(attacker, victim);
                    }
                });
            }
            else if (loadedMode == AetherCrucibleFuelMode.Necrotic || loadedMode == AetherCrucibleFuelMode.Void)
            {
                crystalCharges = Mathf.Max(0f, crystalCharges - 0.007f);
                float burn = loadedMode == AetherCrucibleFuelMode.Void ? 0.14f : 0.11f;
                AetherTacticalCombatUtility.ApplyAetherMute(victim, 0.28f, burn, showMote: true);
                if (loadedMode == AetherCrucibleFuelMode.Void && victim.Spawned && victim.Map != null)
                {
                    MapComponent_AetherFlow.For(victim.Map)?.TryConsumeAetherAt(victim.Position, 0.25f);
                }
            }
        }

        private static void TryDetonateTargetAetherPocket(Pawn attacker, Pawn victim)
        {
            Map map = victim.Map;
            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            if (solver == null || !solver.InBounds(victim.Position.x, victim.Position.z)) return;

            LocalAetherCellSample s = flow.SampleCell(victim.Position);
            float totalMiasma = s.Impurity0 + s.Impurity1 + s.Impurity2 + s.Impurity3;
            if (s.Density < 1.20f && totalMiasma < 0.25f)
                return;

            // Aether Pocket Detonation! Collapses the enemy mage's leyline / miasma pocket in a fiery arcane burst!
            IntVec3 center = victim.Position;
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!solver.InBounds(c.x, c.z)) continue;
                    if (dx * dx + dz * dz > 4) continue;
                    int idx = solver.CellToIndex(c.x, c.z);
                    solver.ConsumeDensityImmediate(idx, 1.35f);
                    solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotNecrotic, 0.50f);
                    solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotWildSurge, 0.50f);
                    solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, 0.50f);
                }
            }

            if (AetherTacticalCombatUtility.CanEmitLiveMapVisuals(map))
                FleckMaker.Static(center.ToVector3Shifted(), map, FleckDefOf.ExplosionFlash, 2.2f);
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null) return;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p == attacker) continue;
                if (attacker != null && !AetherRaiderCombatAI.SafeIsHostilePawn(p, attacker)) continue;
                if (p.Position.DistanceToSquared(center) <= 4f
                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, center, p.Position))
                {
                    p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 9f, 0.35f, -1f, attacker));
                }
            }
        }

        private void TryAutoReloadFromInventory(Pawn w)
        {
            var inv = w?.inventory?.innerContainer;
            if (inv == null || inv.Count == 0) return;

            string desiredDef = AetherFluidUtility.GetCrystalDefNameForFuelMode(desiredMode);
            for (int i = 0; i < inv.Count; i++)
            {
                if (inv[i]?.def?.defName == desiredDef)
                {
                    TryLoadCrystalFromThing(inv[i], desiredMode);
                    return;
                }
            }
            for (int i = 0; i < inv.Count; i++)
            {
                if (inv[i]?.def?.defName != null && AetherFluidUtility.TryGetFuelModeForCrystalDef(inv[i].def.defName, out AetherCrucibleFuelMode foundMode))
                {
                    TryLoadCrystalFromThing(inv[i], foundMode);
                    return;
                }
            }
        }

        public IEnumerable<Gizmo> GetWornBeltGizmos()
        {
            Pawn w = Wearer;
            if (w == null || w.Faction != Faction.OfPlayer) yield break;

            string modeLabel = CompManaCrucible.GetFuelModeLabel(loadedMode);
            string statusLine = !WearerEligibleNonMage
                ? "TM_AetherBelt_BlockedGifted".TranslateSimple()
                : (loadedMode == AetherCrucibleFuelMode.Pure
                    ? $"Shield {Mathf.RoundToInt(shieldEnergy * 100f)} | {crystalCharges:F1}x"
                    : $"{modeLabel} ({crystalCharges:F1}x)");

            yield return new Command_Action
            {
                defaultLabel = $"{"TM_AetherBelt_GizmoTitle".TranslateSimple()}: {statusLine}",
                defaultDesc = "TM_AetherBelt_GizmoDesc".Translate(modeLabel, crystalCharges.ToString("F2")),
                icon = DefDatabase<ThingDef>.GetNamedSilentFail(AetherFluidUtility.GetCrystalDefNameForFuelMode(loadedMode))?.uiIcon
                       ?? parent.def.uiIcon,
                action = () =>
                {
                    var opts = new List<FloatMenuOption>();
                    foreach (AetherCrucibleFuelMode m in Enum.GetValues(typeof(AetherCrucibleFuelMode)))
                    {
                        AetherCrucibleFuelMode localM = m;
                        string cDefName = AetherFluidUtility.GetCrystalDefNameForFuelMode(localM);
                        ThingDef cDef = DefDatabase<ThingDef>.GetNamedSilentFail(cDefName);
                        string lbl = "TM_AetherBelt_LoadModeOption".Translate(CompManaCrucible.GetFuelModeLabel(localM));
                        opts.Add(new FloatMenuOption(lbl, () =>
                        {
                            desiredMode = localM;
                            // Load immediately if in inventory or adjacent/reachable on map!
                            var invItem = w.inventory?.innerContainer?.FirstOrFallback(t => t?.def == cDef);
                            if (invItem != null)
                            {
                                TryLoadCrystalFromThing(invItem, localM);
                                return;
                            }
                            if (w.Spawned && w.Map != null && cDef != null)
                            {
                                Thing mapCrystal = GenClosest.ClosestThingReachable(
                                    w.Position,
                                    w.Map,
                                    ThingRequest.ForDef(cDef),
                                    PathEndMode.ClosestTouch,
                                    TraverseParms.For(w),
                                    45f,
                                    x => !x.IsForbidden(w));
                                if (mapCrystal != null && w.Position.DistanceTo(mapCrystal.Position) <= 3.5f)
                                {
                                    TryLoadCrystalFromThing(mapCrystal, localM);
                                }
                                else if (mapCrystal != null && w.jobs != null)
                                {
                                    Job haulInv = JobMaker.MakeJob(JobDefOf.TakeInventory, mapCrystal);
                                    haulInv.count = 1;
                                    w.jobs.TryTakeOrderedJob(haulInv);
                                }
                            }
                        }));
                    }
                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            };
        }

        public override string CompInspectStringExtra()
        {
            string modeLabel = CompManaCrucible.GetFuelModeLabel(loadedMode);
            if (Wearer != null && !WearerEligibleNonMage)
                return "TM_AetherBelt_BlockedGifted".TranslateSimple();
            return "TM_AetherBelt_Inspect".Translate(modeLabel, crystalCharges.ToString("F2"), Mathf.RoundToInt(shieldEnergy * 100f));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref loadedMode, "TM_beltLoadedMode", AetherCrucibleFuelMode.Pure);
            Scribe_Values.Look(ref desiredMode, "TM_beltDesiredMode", AetherCrucibleFuelMode.Pure);
            Scribe_Values.Look(ref crystalCharges, "TM_beltCrystalCharges", 1.0f);
            Scribe_Values.Look(ref shieldEnergy, "TM_beltShieldEnergy", 1.10f);
            Scribe_Values.Look(ref shieldBreakResetTicks, "TM_beltBreakTicks", 0);
            Scribe_Values.Look(ref rechargeCooldownTicks, "TM_beltRechargeDelayTicks", 0);
        }
    }

    // ==================== 4. Field Aether Suppressor & Piped Aether Arc Turret ====================

    public class CompProperties_AetherFieldSuppressor : CompProperties
    {
        public float suppressRadius = 6.9f;
        public float drainPerCellStep = 0.80f;

        public CompProperties_AetherFieldSuppressor()
        {
            compClass = typeof(CompAetherFieldSuppressor);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class CompAetherFieldSuppressor : ThingComp
    {
        private CompPowerTrader powerComp;
        private CompRefuelable refuelComp;
        private float lastHarvestedPerStep;
        private AetherCrucibleFuelMode loadedCrystalMode = AetherCrucibleFuelMode.Void;
        private AetherCrucibleFuelMode desiredCrystalMode = AetherCrucibleFuelMode.Void;

        public CompProperties_AetherFieldSuppressor Props => (CompProperties_AetherFieldSuppressor)props;
        public bool UsesCrystalLoader => refuelComp != null;
        public AetherCrucibleFuelMode LoadedCrystalMode => loadedCrystalMode;
        public AetherCrucibleFuelMode DesiredCrystalMode => desiredCrystalMode;
        public float LoadedCrystalCount => refuelComp != null ? refuelComp.Fuel : 0f;
        public float CrystalCapacity => refuelComp != null ? Mathf.Max(1f, refuelComp.Props.fuelCapacity) : 0f;

        public static void GetCrystalModifiers(AetherCrucibleFuelMode mode, out float drainMultiplier, out float radiusBonus)
        {
            switch (mode)
            {
                case AetherCrucibleFuelMode.Void:     drainMultiplier = 1.35f; radiusBonus = 1.0f; break;
                case AetherCrucibleFuelMode.Necrotic: drainMultiplier = 1.15f; radiusBonus = 0.5f; break;
                case AetherCrucibleFuelMode.Wild:     drainMultiplier = 0.85f; radiusBonus = 0.5f; break;
                case AetherCrucibleFuelMode.Anima:    drainMultiplier = 0.70f; radiusBonus = 0.0f; break;
                default:                              drainMultiplier = 1.00f; radiusBonus = 0.0f; break;
            }
        }

        public float EffectiveRadius
        {
            get
            {
                if (!UsesCrystalLoader) return Props.suppressRadius;
                if (LoadedCrystalCount <= 0.01f) return Props.suppressRadius;
                GetCrystalModifiers(loadedCrystalMode, out _, out float bonus);
                return Props.suppressRadius + bonus;
            }
        }

        public float EffectiveDrainPerCellStep
        {
            get
            {
                if (!UsesCrystalLoader) return Props.drainPerCellStep;
                if (LoadedCrystalCount <= 0.01f) return 0f;
                float countFactor = Mathf.Lerp(0.25f, 1.0f, Mathf.Clamp01(LoadedCrystalCount / CrystalCapacity));
                GetCrystalModifiers(loadedCrystalMode, out float mult, out _);
                return Props.drainPerCellStep * countFactor * mult;
            }
        }

        public bool IsActive =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent)
            && (powerComp == null || powerComp.PowerOn)
            && (!UsesCrystalLoader || LoadedCrystalCount > 0.01f);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerComp = parent.GetComp<CompPowerTrader>();
            refuelComp = parent.GetComp<CompRefuelable>();
        }

        public void SetDesiredCrystalMode(AetherCrucibleFuelMode mode, bool ejectMismatched = true)
        {
            if (ejectMismatched && UsesCrystalLoader && LoadedCrystalCount > 0.01f && loadedCrystalMode != mode)
                EjectLoadedCrystals();
            desiredCrystalMode = mode;
            if (UsesCrystalLoader && LoadedCrystalCount <= 0.01f)
                loadedCrystalMode = mode;
        }

        public void NotifyRefueledWithThings(List<Thing> fuelThings)
        {
            if (fuelThings == null || fuelThings.Count == 0) return;
            for (int i = 0; i < fuelThings.Count; i++)
            {
                string dn = fuelThings[i]?.def?.defName;
                if (string.IsNullOrEmpty(dn)) continue;
                switch (dn)
                {
                    case "TM_ManaCrystal_Void":     loadedCrystalMode = AetherCrucibleFuelMode.Void; return;
                    case "TM_ManaCrystal_Necrotic": loadedCrystalMode = AetherCrucibleFuelMode.Necrotic; return;
                    case "TM_ManaCrystal_Pure":     loadedCrystalMode = AetherCrucibleFuelMode.Pure; return;
                    case "TM_ManaCrystal_Wild":     loadedCrystalMode = AetherCrucibleFuelMode.Wild; return;
                    case "TM_ManaCrystal_Anima":    loadedCrystalMode = AetherCrucibleFuelMode.Anima; return;
                }
            }
        }

        public void EjectLoadedCrystals()
        {
            if (refuelComp == null) return;
            int count = Mathf.FloorToInt(refuelComp.Fuel + 0.001f);
            refuelComp.ConsumeFuel(refuelComp.Fuel);
            if (count <= 0 || parent?.Map == null) return;
            ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail(AetherFluidUtility.GetCrystalDefNameForFuelMode(loadedCrystalMode));
            if (crystalDef == null) return;
            Thing dropped = ThingMaker.MakeThing(crystalDef);
            dropped.stackCount = count;
            GenPlace.TryPlaceThing(dropped, parent.Position, parent.Map, ThingPlaceMode.Near);
        }

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            lastHarvestedPerStep = 0f;
            if (!IsActive || solver == null) return;

            float effRadius = EffectiveRadius;
            float effDrain = EffectiveDrainPerCellStep;
            if (effDrain <= 0.0001f) return;

            IntVec3 center = parent.Position;
            int rInt = Mathf.CeilToInt(effRadius);
            float rSq = effRadius * effRadius;
            float totalDrained = 0f;

            for (int dz = -rInt; dz <= rInt; dz++)
            {
                for (int dx = -rInt; dx <= rInt; dx++)
                {
                    float distSq = dx * dx + dz * dz;
                    if (distSq > rSq) continue;
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!solver.InBounds(c.x, c.z)) continue;
                    int idx = solver.CellToIndex(c.x, c.z);
                    if (solver.Permeability[idx] <= 0.02f) continue;

                    float radialFactor = Mathf.Lerp(1.0f, 0.55f, Mathf.Sqrt(distSq) / Mathf.Max(1f, effRadius));
                    totalDrained += solver.ConsumeDensityImmediate(idx, effDrain * radialFactor);
                }
            }

            lastHarvestedPerStep = totalDrained;
            if (totalDrained > 0.01f)
            {
                AetherPipeNetwork net = comp?.GetPipeNetworkFor(parent);
                if (net != null && net.HasDownstreamConsumers(parent))
                {
                    net.PushFluid(solver, -1, Mathf.Min(1.6f, totalDrained * 0.22f), parent);
                }
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            if (!UsesCrystalLoader)
                yield break;

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherSuppressor_CrystalBtn".Translate(CompManaCrucible.GetFuelModeLabel(desiredCrystalMode)),
                defaultDesc = "TM_AetherSuppressor_CrystalDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    var opts = new List<FloatMenuOption>();
                    foreach (AetherCrucibleFuelMode m in Enum.GetValues(typeof(AetherCrucibleFuelMode)))
                    {
                        AetherCrucibleFuelMode local = m;
                        GetCrystalModifiers(local, out float mult, out float rb);
                        string extra = rb > 0f ? $" ({mult:F2}x, +{rb:F1}r)" : $" ({mult:F2}x)";
                        opts.Add(new FloatMenuOption(CompManaCrucible.GetFuelModeLabel(local) + extra, () => SetDesiredCrystalMode(local)));
                    }
                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            };
        }

        private static readonly Dictionary<AetherCrucibleFuelMode, Material> CrystalOverlayMats = new Dictionary<AetherCrucibleFuelMode, Material>();
        private static Material CrystalOverlayEmptyMat;
        private static Material GetCrystalOverlayMat(bool loaded, AetherCrucibleFuelMode mode)
        {
            if (!loaded)
            {
                if (CrystalOverlayEmptyMat == null)
                    CrystalOverlayEmptyMat = MaterialPool.MatFrom("Buildings/AetherFlow/AetherFieldSuppressor_Medieval_Crystal", ShaderDatabase.Transparent, new Color(0.28f, 0.30f, 0.34f, 0.90f));
                return CrystalOverlayEmptyMat;
            }
            if (CrystalOverlayMats.TryGetValue(mode, out Material cached) && cached != null) return cached;
            Color tint;
            switch (mode)
            {
                case AetherCrucibleFuelMode.Void:     tint = new Color(0.76f, 0.36f, 1.00f, 0.96f); break;
                case AetherCrucibleFuelMode.Necrotic: tint = new Color(0.26f, 0.95f, 0.56f, 0.96f); break;
                case AetherCrucibleFuelMode.Wild:     tint = new Color(1.00f, 0.72f, 0.24f, 0.96f); break;
                case AetherCrucibleFuelMode.Anima:    tint = new Color(0.84f, 1.00f, 0.90f, 0.96f); break;
                default:                              tint = new Color(0.42f, 0.92f, 1.00f, 0.96f); break;
            }
            Material mat = MaterialPool.MatFrom("Buildings/AetherFlow/AetherFieldSuppressor_Medieval_Crystal", ShaderDatabase.Transparent, tint);
            CrystalOverlayMats[mode] = mat;
            return mat;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (!UsesCrystalLoader || parent == null || !parent.Spawned) return;
            if (parent.def?.defName != "TM_AetherFieldSuppressor_Medieval") return;
            bool loaded = LoadedCrystalCount > 0.01f;
            Material mat = GetCrystalOverlayMat(loaded, loaded ? loadedCrystalMode : desiredCrystalMode);
            if (mat == null) return;
            Vector3 drawSize = parent.def.graphicData != null
                ? new Vector3(parent.def.graphicData.drawSize.x, 1f, parent.def.graphicData.drawSize.y)
                : new Vector3(1.18f, 1f, 1.18f);
            Vector3 offset = parent.def.graphicData != null ? parent.def.graphicData.drawOffset : new Vector3(0f, 0f, 0.05f);
            Vector3 pos = parent.DrawPos + offset;
            pos.y = AltitudeLayer.Building.AltitudeFor() + 0.025f;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, drawSize), mat, 0);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map == null) return;
            GenDraw.DrawRadiusRing(parent.Position, EffectiveRadius, new Color(0.45f, 0.88f, 1.00f));
            MapComponent_AetherFlow.For(parent.Map)?.DrawPipeConduitHighlights();
        }

        public override string CompInspectStringExtra()
        {
            if (UsesCrystalLoader && LoadedCrystalCount <= 0.01f)
                return "TM_AetherSuppressor_InspectNoCrystal".Translate(CompManaCrucible.GetFuelModeLabel(desiredCrystalMode));
            if (!IsActive)
                return "TM_AetherSuppressor_InspectOffline".TranslateSimple();
            if (UsesCrystalLoader)
            {
                GetCrystalModifiers(loadedCrystalMode, out float mult, out _);
                int pct = Mathf.RoundToInt(Mathf.Lerp(0.25f, 1.0f, Mathf.Clamp01(LoadedCrystalCount / CrystalCapacity)) * mult * 100f);
                return "TM_AetherSuppressor_InspectCrystalActive".Translate(
                    CompManaCrucible.GetFuelModeLabel(loadedCrystalMode),
                    Mathf.RoundToInt(LoadedCrystalCount),
                    Mathf.RoundToInt(CrystalCapacity),
                    pct,
                    EffectiveRadius.ToString("F1"),
                    lastHarvestedPerStep.ToString("F2"));
            }
            return "TM_AetherSuppressor_InspectActive".Translate(Props.suppressRadius.ToString("F1"), lastHarvestedPerStep.ToString("F2"));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref loadedCrystalMode, "TM_suppLoadedCrystal", AetherCrucibleFuelMode.Void);
            Scribe_Values.Look(ref desiredCrystalMode, "TM_suppDesiredCrystal", AetherCrucibleFuelMode.Void);
        }
    }

    public class CompProperties_AetherTrap : CompProperties
    {
        public float trapRadius = 7.9f;
        public float windRetentionFactor = 0.85f;
        public float pullStrengthPerStep = 0.08f;
        public float targetDensityCap = 1.65f;

        public CompProperties_AetherTrap()
        {
            compClass = typeof(CompAetherTrap);
        }
    }

    public sealed class CompAetherTrap : ThingComp
    {
        private CompPowerTrader powerComp;
        private CompRefuelable refuelComp;
        private float lastPulledPerStep;
        private float lastHeldDensityAvg;

        public CompProperties_AetherTrap Props => (CompProperties_AetherTrap)props;
        public float LastPulledPerStep => lastPulledPerStep;
        public float LastHeldDensityAvg => lastHeldDensityAvg;

        public bool IsPoweredAndEnabled =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent)
            && (powerComp == null || powerComp.PowerOn);

        public bool IsActive =>
            IsPoweredAndEnabled
            && (refuelComp == null || refuelComp.HasFuel);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerComp = parent.GetComp<CompPowerTrader>();
            refuelComp = parent.GetComp<CompRefuelable>();
        }

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            lastPulledPerStep = 0f;
            lastHeldDensityAvg = 0f;
            if (!IsActive || solver == null || parent == null) return;

            IntVec3 center = parent.Position;
            float radius = Mathf.Max(1f, Props.trapRadius);
            float outerRadius = radius + 2.0f;
            int rOuter = Mathf.CeilToInt(outerRadius);
            float rSq = radius * radius;
            float outerSq = outerRadius * outerRadius;
            float retention = Mathf.Clamp01(Props.windRetentionFactor);

            float densitySum = 0f;
            int interiorCount = 0;
            float totalPulled = 0f;

            // Pass 1: Dampen outward velocity inside the trap radius (reverse shield holding ambient mana in place)
            //         and subtly pull rim cells inward toward the anchor core.
            for (int dz = -rOuter; dz <= rOuter; dz++)
            {
                for (int dx = -rOuter; dx <= rOuter; dx++)
                {
                    float distSq = dx * dx + dz * dz;
                    if (distSq > outerSq) continue;

                    int cx = center.x + dx;
                    int cz = center.z + dz;
                    if (!solver.InBounds(cx, cz)) continue;
                    int idx = solver.CellToIndex(cx, cz);
                    if (solver.Permeability[idx] <= 0.02f) continue;

                    float dist = Mathf.Sqrt(distSq);
                    if (distSq <= rSq)
                    {
                        float vx = solver.ReadVelX[idx];
                        float vz = solver.ReadVelZ[idx];
                        // Stronger wind damping along the containment boundary so mana settles inside.
                        float edgeWeight = Mathf.Lerp(0.55f, 1.0f, dist / radius);
                        float damp = retention * edgeWeight;
                        solver.AddVelocityImmediate(idx, -vx * damp, -vz * damp);

                        densitySum += solver.ReadDensity[idx];
                        interiorCount++;
                    }
                    else if (Props.pullStrengthPerStep > 0f && dist > 0.1f)
                    {
                        // Outer capture band: draw passing Aether slightly inward into the matching rim cell inside.
                        float dirX = -dx / dist;
                        float dirZ = -dz / dist;
                        solver.AddVelocityImmediate(idx, dirX * 0.18f, dirZ * 0.18f);

                        float outRho = solver.ReadDensity[idx];
                        if (outRho <= 0.05f) continue;

                        int inX = Mathf.RoundToInt(center.x + dx * ((radius - 1.0f) / dist));
                        int inZ = Mathf.RoundToInt(center.z + dz * ((radius - 1.0f) / dist));
                        if (!solver.InBounds(inX, inZ)) continue;
                        int inIdx = solver.CellToIndex(inX, inZ);
                        if (solver.Permeability[inIdx] <= 0.02f) continue;

                        float inRho = solver.ReadDensity[inIdx];
                        float room = Props.targetDensityCap - inRho;
                        if (room <= 0.005f) continue;

                        float pull = Mathf.Min(Props.pullStrengthPerStep, Mathf.Min(room, outRho * 0.35f));
                        if (pull > 0.0001f)
                        {
                            float taken = solver.ConsumeDensityImmediate(idx, pull);
                            if (taken > 0f)
                            {
                                solver.AddDensityImmediate(inIdx, taken);
                                totalPulled += taken;
                            }
                        }
                    }
                }
            }

            lastPulledPerStep = totalPulled;
            lastHeldDensityAvg = interiorCount > 0 ? densitySum / interiorCount : 0f;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map == null) return;
            GenDraw.DrawRadiusRing(parent.Position, Props.trapRadius, new Color(0.32f, 0.90f, 0.96f));
        }

        public override string CompInspectStringExtra()
        {
            if (!IsPoweredAndEnabled)
                return "TM_AetherTrap_InspectOffline".TranslateSimple();
            if (refuelComp != null && !refuelComp.HasFuel)
                return "TM_AetherTrap_InspectNoFuel".TranslateSimple();
            return "TM_AetherTrap_InspectActive".Translate(
                Props.trapRadius.ToString("F1"),
                Mathf.RoundToInt(lastHeldDensityAvg * 100f),
                Mathf.RoundToInt(Props.windRetentionFactor * 100f));
        }
    }

    public class CompProperties_AetherTurretFeed : CompProperties
    {
        public float maxBufferUnits = 30f;
        public float unitsPerBurst = 0.80f;

        public CompProperties_AetherTurretFeed()
        {
            compClass = typeof(CompAetherTurretFeed);
        }
    }

    public sealed class CompAetherTurretFeed : ThingComp
    {
        private float bufferedUnits = 12f; // Starts with initial capacitor charge
        private int activeImpuritySlot = -1; // -1 = Pure Mana, 0..3 = Impurity beam mode

        public CompProperties_AetherTurretFeed Props => (CompProperties_AetherTurretFeed)props;
        public float BufferedUnits => bufferedUnits;
        public int ActiveImpuritySlot => activeImpuritySlot;
        public bool HasShotCharge => bufferedUnits >= Props.unitsPerBurst;

        public bool CanAcceptFromPipe =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && bufferedUnits < Props.maxBufferUnits - 0.05f;

        public float AcceptFluidFromPipe(int impuritySlot, float offeredUnits)
        {
            if (!CanAcceptFromPipe || offeredUnits <= 0.0001f) return 0f;
            if (bufferedUnits > 1.0f && activeImpuritySlot != impuritySlot)
            {
                // Smooth transition when switching pumped fluid once buffer drops below 35%
                if (bufferedUnits > Props.maxBufferUnits * 0.35f)
                    return 0f;
            }
            activeImpuritySlot = impuritySlot;
            float space = Mathf.Max(0f, Props.maxBufferUnits - bufferedUnits);
            float take = Mathf.Min(offeredUnits, space);
            bufferedUnits += take;
            return take;
        }

        public void SetChargeForTesting(float units, int impuritySlot = -1)
        {
            bufferedUnits = Mathf.Clamp(units, 0f, Props.maxBufferUnits);
            activeImpuritySlot = impuritySlot;
        }

        public bool TryConsumeShotCharge()
        {
            if (bufferedUnits < Props.unitsPerBurst) return false;
            bufferedUnits = Mathf.Max(0f, bufferedUnits - Props.unitsPerBurst);
            return true;
        }

        public void TickFluidStep(MapComponent_AetherFlow comp)
        {
            if (!AetherFlowToggleUtility.IsEnabled || parent == null || !parent.Spawned) return;
            // Fallback ambient siphon when unpiped and buffer is low so standalone turret slowly recharges from local air
            if (bufferedUnits < Props.maxBufferUnits * 0.40f && comp?.GetPipeNetworkFor(parent) == null)
            {
                float drawn = comp.TryConsumeAetherAt(parent.Position, 0.14f);
                if (drawn > 0.001f)
                {
                    if (bufferedUnits < 0.2f) activeImpuritySlot = -1;
                    bufferedUnits = Mathf.Min(Props.maxBufferUnits, bufferedUnits + drawn * 1.4f);
                }
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map != null)
                MapComponent_AetherFlow.For(parent.Map)?.DrawPipeConduitHighlights();
        }

        public override string CompInspectStringExtra()
        {
            string beamType = AetherFluidUtility.GetSlotLabel(activeImpuritySlot);
            return "TM_AetherTurret_Inspect".Translate(beamType, bufferedUnits.ToString("F1"), Props.maxBufferUnits.ToString("F0"));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref bufferedUnits, "TM_turretBufferUnits", 12f);
            Scribe_Values.Look(ref activeImpuritySlot, "TM_turretImpuritySlot", -1);
        }
    }

    public sealed class Building_AetherArcTurret : Building_TurretGun
    {
        private CompAetherTurretFeed feedComp;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            feedComp = GetComp<CompAetherTurretFeed>();
        }

        protected override void Tick()
        {
            if (!AetherFlowToggleUtility.IsEnabled) return;
            if (feedComp != null && !feedComp.HasShotCharge)
            {
                // Hold fire while unpressurized
                currentTargetInt = LocalTargetInfo.Invalid;
                return;
            }
            base.Tick();
        }

        protected override void BeginBurst()
        {
            feedComp ??= GetComp<CompAetherTurretFeed>();
            if (feedComp != null && !feedComp.TryConsumeShotCharge())
            {
                currentTargetInt = LocalTargetInfo.Invalid;
                return;
            }
            base.BeginBurst();
        }
    }

    public sealed class Projectile_AetherArcBolt : Bullet
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 impactPos = Position;
            Thing launcherThing = launcher;
            int impSlot = (launcherThing as ThingWithComps)?.GetComp<CompAetherTurretFeed>()?.ActiveImpuritySlot ?? -1;

            base.Impact(hitThing, blockedByShield);

            if (blockedByShield || map == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            Pawn hitPawn = hitThing as Pawn;
            switch (impSlot)
            {
                case TMAetherImpurityRegistry.SlotWildSurge:
                    if (hitPawn != null && !hitPawn.Dead)
                    {
                        hitPawn.stances?.stunner?.StunFor(55, launcherThing, addBattleLog: false);
                        // Chain-arc shock to 1 nearby hostile
                        var all = map.mapPawns?.AllPawnsSpawned;
                        if (all != null)
                        {
                            for (int i = 0; i < all.Count; i++)
                            {
                                Pawn other = all[i];
                                if (other == null || other == hitPawn || other.Dead || !other.Spawned) continue;
                                if (launcherThing?.Faction != null && !other.HostileTo(launcherThing.Faction)) continue;
                                if (other.Position.DistanceToSquared(impactPos) <= 8f
                                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, impactPos, other.Position))
                                {
                                    other.TakeDamage(new DamageInfo(DamageDefOf.EMP, 8f, 0.5f, -1f, launcherThing));
                                    other.TakeDamage(new DamageInfo(DamageDefOf.Burn, 6f, 0.4f, -1f, launcherThing));
                                    if (AetherTacticalCombatUtility.CanEmitLiveMapVisuals(map))
                                        FleckMaker.ThrowLightningGlow(AetherTacticalCombatUtility.SafePawnVisualPos(other), map, 0.9f);
                                    break;
                                }
                            }
                        }
                    }
                    break;

                case TMAetherImpurityRegistry.SlotNecrotic:
                case TMAetherImpurityRegistry.SlotVoidHaze:
                    if (hitPawn != null && !hitPawn.Dead)
                    {
                        AetherTacticalCombatUtility.ApplyAetherMute(hitPawn, 0.40f, 0.18f, showMote: true);
                    }
                    break;

                case TMAetherImpurityRegistry.SlotAnimaGrace:
                    if (hitPawn != null && !hitPawn.Dead && (TM_Calc.IsUndead(hitPawn) || MapComponent_AetherFlow.IsDarkDisciplineCaster(hitPawn)))
                    {
                        hitPawn.TakeDamage(new DamageInfo(DamageDefOf.Burn, 14f, 0.6f, -1f, launcherThing));
                    }
                    if (impactPos.InBounds(map))
                    {
                        var solver = MapComponent_AetherFlow.For(map)?.Solver;
                        if (solver != null && solver.InBounds(impactPos.x, impactPos.z))
                        {
                            int idx = solver.CellToIndex(impactPos.x, impactPos.z);
                            solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotNecrotic, 0.40f);
                            solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, 0.40f);
                        }
                    }
                    break;
            }
        }
    }

    // ==================== 5. AI Raider Equipment Loadouts & Smart Anti-Mage Grenadier AI ====================

    public static class AetherRaiderCombatAI
    {
        private sealed class LoadoutStamp { public bool Evaluated; }
        private static readonly ConditionalWeakTable<Pawn, LoadoutStamp> EvaluatedPawns =
            new ConditionalWeakTable<Pawn, LoadoutStamp>();

        public static bool IsSilenceGrenadeWeapon(ThingDef weaponDef)
        {
            string dn = weaponDef?.defName;
            return dn == "TM_Weapon_GrenadeNecroMute" || dn == "TM_Weapon_GrenadeVoidMute";
        }

        public static void TryEquipGeneratedNonMageRaider(Pawn pawn)
        {
            if (!AetherFlowToggleUtility.IsEnabled || pawn == null || pawn.Dead || pawn.Destroyed)
                return;
            if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike || pawn.IsShambler || pawn.IsGhoul)
                return;
            Faction playerFac = Current.Game?.World?.factionManager != null ? Faction.OfPlayerSilentFail : null;
            if (pawn.Faction == null || pawn.Faction.def?.isPlayer == true || (playerFac != null && pawn.Faction == playerFac))
                return;
            if (pawn.DevelopmentalStage != DevelopmentalStage.Adult)
                return;

            LoadoutStamp stamp = EvaluatedPawns.GetValue(pawn, _ => new LoadoutStamp());
            if (stamp.Evaluated) return;
            stamp.Evaluated = true;

            // Only veteran combatant raiders (combatPower >= 75) of genuine Industrial+ military/pirate factions
            // — never Anomaly Horax Cultists, entities, or low-tier early-game thralls!
            if (pawn.kindDef == null || pawn.kindDef.trader || !pawn.kindDef.isFighter || pawn.kindDef.combatPower < 75f)
                return;
            if (pawn.Faction.def != null && pawn.Faction.def.techLevel < TechLevel.Industrial)
                return;
            if (playerFac != null && !pawn.Faction.HostileTo(playerFac))
                return;

            string facDefName = pawn.Faction.def?.defName ?? string.Empty;
            string kindName = pawn.kindDef.defName ?? string.Empty;
            if (kindName.StartsWith("TM_MageHunter", StringComparison.Ordinal))
                return;
            if (facDefName.IndexOf("Horax", StringComparison.OrdinalIgnoreCase) >= 0
                || facDefName.IndexOf("Cult", StringComparison.OrdinalIgnoreCase) >= 0
                || facDefName.IndexOf("Entities", StringComparison.OrdinalIgnoreCase) >= 0
                || kindName.IndexOf("Horax", StringComparison.OrdinalIgnoreCase) >= 0
                || kindName.IndexOf("Cultist", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            // Exclusively equip non-gifted ordinary soldiers so enemy non-mages bring real anti-mage counters!
            if (!AetherTacticalCombatUtility.IsNonGiftedPawn(pawn))
                return;

            // 1. 8% chance for veteran Non-Mage Raiders to wear a pre-charged Modular Aether Belt
            if (pawn.apparel != null && Rand.Chance(0.08f))
            {
                TryGiveRaiderModularBelt(pawn);
            }

            // 2. 8% chance for veteran Non-Mage Raiders to spawn as Aether Silence Grenadiers
            if (pawn.equipment != null && Rand.Chance(0.08f))
            {
                string curWep = pawn.equipment.Primary?.def?.defName ?? string.Empty;
                if (curWep.IndexOf("Rocket", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    TryGiveRaiderSilenceGrenade(pawn, preferVoid: Rand.Chance(0.55f));
                }
            }
        }

        public static bool TryGiveRaiderModularBelt(Pawn pawn, AetherCrucibleFuelMode? forcedMode = null)
        {
            if (pawn?.apparel == null) return false;
            ThingDef beltDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Apparel_AetherModularBelt");
            if (beltDef == null) return false;

            // Do not overwrite an existing shield/utility belt
            var worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                if (worn[i]?.def?.apparel?.layers != null && worn[i].def.apparel.layers.Contains(ApparelLayerDefOf.Belt))
                    return false;
            }

            if (ThingMaker.MakeThing(beltDef) is not Apparel belt)
                return false;

            AetherCrucibleFuelMode chosenMode = forcedMode ?? (Rand.Value switch
            {
                < 0.35f => AetherCrucibleFuelMode.Pure,
                < 0.60f => AetherCrucibleFuelMode.Wild,
                < 0.85f => AetherCrucibleFuelMode.Void,
                _ => AetherCrucibleFuelMode.Necrotic
            });

            belt.GetComp<CompAetherModularBelt>()?.ConfigureForTestingOrRaider(chosenMode, 1.5f);
            if (pawn.RaceProps?.body == null)
                pawn.apparel.GetDirectlyHeldThings().TryAdd(belt, false);
            else
                pawn.apparel.Wear(belt, dropReplacedApparel: false);
            return true;
        }

        public static bool TryGiveRaiderSilenceGrenade(Pawn pawn, bool preferVoid)
        {
            if (pawn?.equipment == null) return false;
            string gName = preferVoid ? "TM_Weapon_GrenadeVoidMute" : "TM_Weapon_GrenadeNecroMute";
            ThingDef gDef = DefDatabase<ThingDef>.GetNamedSilentFail(gName);
            if (gDef == null) return false;

            if (ThingMaker.MakeThing(gDef) is not ThingWithComps grenade)
                return false;

            if (pawn.equipment.Primary != null)
                pawn.equipment.DestroyEquipment(pawn.equipment.Primary);
            if (pawn.RaceProps?.body == null)
                pawn.equipment.GetDirectlyHeldThings().TryAdd(grenade, false);
            else
                pawn.equipment.AddEquipment(grenade);
            return true;
        }

        internal static bool SafeIsHostilePawn(Pawn a, Pawn b)
        {
            if (a == null || b == null || a == b) return false;
            if (a.mindState != null && b.mindState != null && a.guest != null && b.guest != null)
                return a.HostileTo(b);
            return a.Faction != null && b.Faction != null && a.Faction.HostileTo(b.Faction);
        }

        /// <summary>
        /// Evaluates the best anti-mage target for an AI grenadier carrying Necrotic or Void Silence Grenades:
        /// prioritizes unsilenced hostile Mages (especially casting/high-mana mages or mage clusters) while
        /// avoiding splashing allied enemy mages!
        /// </summary>
        public static Pawn FindBestUnsilencedEnemyMageTarget(Pawn grenadier, float maxScanDist = 26f)
        {
            if (!AetherFlowToggleUtility.IsEnabled || grenadier == null || !grenadier.Spawned || grenadier.Map == null)
                return null;
            ThingWithComps primary = grenadier.equipment?.Primary;
            if (primary == null || !IsSilenceGrenadeWeapon(primary.def))
                return null;

            Map map = grenadier.Map;
            var allPawns = map.mapPawns?.AllPawnsSpawned;
            if (allPawns == null) return null;

            float maxDistSq = maxScanDist * maxScanDist;
            Pawn bestMage = null;
            float bestScore = -9999f;

            for (int i = 0; i < allPawns.Count; i++)
            {
                Pawn cand = allPawns[i];
                if (cand == null || cand == grenadier || cand.Dead || cand.Downed || !cand.Spawned || (map.fogGrid != null && cand.Fogged()))
                    continue;
                if (!SafeIsHostilePawn(cand, grenadier))
                    continue;
                if (!TM_Calc.IsMagicUser(cand))
                    continue;

                float distSq = cand.Position.DistanceToSquared(grenadier.Position);
                if (distSq > maxDistSq) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, grenadier.Position, cand.Position)) continue;

                // Must have either current LoS or reachability so the grenadier can close to throw range (13.9)
                bool hasLoS = map.edificeGrid == null || GenSight.LineOfSight(grenadier.Position, cand.Position, map);
                if (!hasLoS && (map.reachability != null && map.pathing != null && !grenadier.CanReach(cand, PathEndMode.Touch, Danger.Some)))
                    continue;

                bool alreadyMuted = AetherTacticalCombatUtility.IsAetherMuted(cand);
                float score = alreadyMuted ? 10f : 120f;
                score -= Mathf.Sqrt(distSq) * 1.8f;
                if (hasLoS) score += 25f;

                if (cand.stances?.curStance is Stance_Warmup)
                    score += 45f; // High priority: interrupt active spellcast!

                var mana = cand.GetCompAbilityUserMagic()?.Mana;
                if (mana != null)
                    score += mana.CurLevelPercentage * 25f;

                // Check blast neighborhood (radius 3.7): reward clustering enemy mages, penalize hitting allied AI mages!
                for (int j = 0; j < allPawns.Count; j++)
                {
                    Pawn near = allPawns[j];
                    if (near == null || near == cand || near.Dead || !near.Spawned) continue;
                    if (near.Position.DistanceToSquared(cand.Position) > 14f) continue;
                    if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, cand.Position, near.Position)) continue;
                    if (!TM_Calc.IsMagicUser(near)) continue;

                    if (SafeIsHostilePawn(near, grenadier))
                        score += AetherTacticalCombatUtility.IsAetherMuted(near) ? 5f : 35f;
                    else
                        score -= 95f; // Do not mute own allied mage!
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMage = cand;
                }
            }

            return bestScore > 25f ? bestMage : null;
        }
    }

    // ==================== 6. Harmony Patches ====================

    [HarmonyPatch(typeof(PawnAbility), nameof(PawnAbility.CanCastPowerCheck))]
    public static class AetherCombat_PawnAbilityCanCast_Patch
    {
        public static void Postfix(PawnAbility __instance, ref bool __result, ref string reason)
        {
            if (!__result || __instance == null) return;
            if (AetherTacticalCombatUtility.BlocksSpellCast(__instance.Pawn, __instance, out string blockReason))
            {
                __result = false;
                reason = blockReason;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class AetherCombat_PawnPreApplyDamage_Patch
    {
        private static HediffDef cachedAntimagicClarityHd;

        [HarmonyPriority(Priority.Normal)]
        public static void Prefix(Pawn __instance, ref DamageInfo dinfo)
        {
            if (!AetherFlowToggleUtility.IsEnabled || __instance == null || __instance.Dead)
                return;

            // 1. Antimagic Clarity on Non-Gifted Pawns in Aether Vacuum: -40% incoming magical / ability damage!
            if (dinfo.Amount > 0f && __instance.health?.hediffSet != null && AetherTacticalCombatUtility.IsNonGiftedPawn(__instance))
            {
                HediffDef clarityDef = cachedAntimagicClarityHd ??= DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD");
                if (clarityDef != null
                    && __instance.health.hediffSet.HasHediff(clarityDef)
                    && AetherTacticalCombatUtility.IsMagicalOrAbilityDamage(dinfo))
                {
                    dinfo.SetAmount(dinfo.Amount * 0.60f);
                }
            }

            // 2. Attacker on-hit Aether triggers (Non-Mage Modular Belt & Fighter Melee Aether Cleave)
            if (dinfo.Amount > 0f && dinfo.Instigator is Pawn attacker && attacker != __instance && !attacker.Dead)
            {
                if (AetherTacticalCombatUtility.IsNonGiftedPawn(attacker) && attacker.apparel?.WornApparel != null)
                {
                    var worn = attacker.apparel.WornApparel;
                    for (int i = 0; i < worn.Count; i++)
                    {
                        var belt = worn[i]?.GetComp<CompAetherModularBelt>();
                        if (belt != null && belt.HasCharge)
                        {
                            belt.NotifyOwnerDealtHit(attacker, __instance, dinfo);
                            break;
                        }
                    }
                }
                else if (TM_Calc.IsMightUser(attacker))
                {
                    bool isMeleeHit = (dinfo.Weapon != null && dinfo.Weapon.IsMeleeWeapon)
                        || (dinfo.WeaponBodyPartGroup != null)
                        || (dinfo.Def != null && !dinfo.Def.isRanged && !dinfo.Def.isExplosive && attacker.Position.AdjacentTo8WayOrInside(__instance.Position));
                    if (isMeleeHit)
                    {
                        AetherTacticalCombatUtility.ApplyFighterMeleeAetherCleave(attacker, __instance);
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new Type[] { typeof(PawnGenerationRequest) })]
    public static class AetherCombat_RaiderLoadout_Patch
    {
        [HarmonyPriority(Priority.Low)]
        public static void Postfix(Pawn __result)
        {
            if (__result == null || !AetherFlowToggleUtility.IsEnabled) return;
            try
            {
                AetherRaiderCombatAI.TryEquipGeneratedNonMageRaider(__result);
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM] AetherRaiderCombatAI loadout skipped for {__result}: {ex.Message}");
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "FindAttackTargetIfPossible")]
    public static class AetherCombat_GrenadierTargetMage_Patch
    {
        public static void Postfix(Pawn pawn, ref Thing __result)
        {
            if (!AetherFlowToggleUtility.IsEnabled || pawn?.equipment?.Primary == null)
                return;
            if (!AetherRaiderCombatAI.IsSilenceGrenadeWeapon(pawn.equipment.Primary.def))
                return;

            Pawn bestMage = AetherRaiderCombatAI.FindBestUnsilencedEnemyMageTarget(pawn);
            if (bestMage != null)
            {
                __result = bestMage;
            }
        }
    }

    // ==================== 6. Death Necrotic Miasma & Corrupted Mage Mana Burst ====================

    public static class AetherDeathReleaseUtility
    {
        public struct PreDeathAetherSnapshot
        {
            public bool Valid;
            public Map Map;
            public IntVec3 Pos;
            public bool IsMage;
            public float StoredMana;
            public Need_Mana ManaNeed;
            public bool IsAnimal;
            public float BodySize;
            public bool IsUndead;
            public int PawnThingId;
        }

        private static int lastProcessedPawnId = -1;
        private static int lastProcessedTick = -999999;

        public static bool ShouldEmitDeathNecrotic(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null) return false;
            if (pawn.RaceProps.IsMechanoid) return false;
            if (pawn is Golems.TMPawnGolem && pawn.def?.defName != "TM_Flesh_Golem"
                && pawn.RaceProps.FleshType?.defName == "TM_StoneFlesh")
                return false;
            return true;
        }

        private static float SafeBodySize(Pawn pawn)
        {
            if (pawn == null) return 1f;
            if (pawn.RaceProps?.lifeStageAges != null && pawn.RaceProps.lifeStageAges.Count > 0 && pawn.ageTracker != null)
            {
                try
                {
                    return Mathf.Max(0.1f, pawn.BodySize);
                }
                catch
                {
                }
            }
            float baseSize = pawn.RaceProps != null && pawn.RaceProps.baseBodySize > 0f ? pawn.RaceProps.baseBodySize : 1f;
            return Mathf.Max(0.1f, baseSize);
        }

        public static PreDeathAetherSnapshot CapturePreDeathSnapshot(Pawn pawn)
        {
            if (!AetherFlowToggleUtility.IsEnabled || pawn == null || pawn.Dead || !ShouldEmitDeathNecrotic(pawn))
                return default;

            Map map = pawn.Map ?? pawn.MapHeld;
            IntVec3 pos = pawn.Spawned ? pawn.Position : pawn.PositionHeld;
            if (map == null || !pos.IsValid || !pos.InBounds(map))
                return default;

            var compMagic = pawn.GetCompAbilityUserMagic();
            var manaNeed = compMagic?.Mana ?? pawn.needs?.TryGetNeed<Need_Mana>();
            bool isMage = (compMagic != null && compMagic.IsMagicUser) || TM_Calc.IsMagicUser(pawn);
            float storedMana = (manaNeed != null) ? Mathf.Max(0f, manaNeed.CurLevel) : 0f;

            return new PreDeathAetherSnapshot
            {
                Valid = true,
                Map = map,
                Pos = pos,
                IsMage = isMage,
                StoredMana = storedMana,
                ManaNeed = manaNeed,
                IsAnimal = pawn.RaceProps.Animal,
                BodySize = SafeBodySize(pawn),
                IsUndead = TM_Calc.IsUndead(pawn),
                PawnThingId = pawn.thingIDNumber
            };
        }

        public static int ProcessPostDeathRelease(Pawn pawn, PreDeathAetherSnapshot snap)
        {
            if (!snap.Valid || !AetherFlowToggleUtility.IsEnabled || pawn == null || !pawn.Dead)
                return 0;

            int nowTick = Find.TickManager?.TicksGame ?? 0;
            if (snap.PawnThingId != 0 && snap.PawnThingId == lastProcessedPawnId && nowTick == lastProcessedTick)
                return 0;

            lastProcessedPawnId = snap.PawnThingId;
            lastProcessedTick = nowTick;

            if (snap.IsMage)
            {
                if (snap.ManaNeed != null)
                {
                    snap.ManaNeed.CurLevel = 0f;
                }
                var manaNeed = pawn.needs?.TryGetNeed<Need_Mana>() ?? pawn.GetCompAbilityUserMagic()?.Mana;
                if (manaNeed != null)
                {
                    manaNeed.CurLevel = 0f;
                }
            }

            return EmitDeathNecroticBurst(
                snap.Map,
                snap.Pos,
                snap.IsMage,
                snap.StoredMana,
                snap.IsAnimal,
                snap.BodySize,
                snap.IsUndead);
        }

        /// <summary>
        /// Releases Necrotic Miasma upon living / undead death:
        ///   - Animals: small necrotic puff scaled by BodySize.
        ///   - Non-mage humanlikes: standard mortal necrotic release.
        ///   - Mages: mortal necrotic release + ALL stored mana corrupted on death into a large Necrotic Miasma cloud!
        ///   - Respects 0% Blocking Walls via permeable ray check.
        /// </summary>
        public static int EmitDeathNecroticBurst(
            Map map,
            IntVec3 center,
            bool isMage,
            float storedMana,
            bool isAnimal,
            float bodySize = 1.0f,
            bool isUndead = false)
        {
            if (!AetherFlowToggleUtility.IsEnabled || map == null || !center.IsValid)
                return 0;

            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            if (solver == null || !solver.InBounds(center.x, center.z))
                return 0;

            float peakDensity;
            float peakNecro;
            float radius;
            float outwardVel;

            if (isMage)
            {
                float clampedMana = Mathf.Clamp(storedMana, 0f, 2.5f);
                float basePeakDensity = isUndead ? 0.09f : 0.18f;
                float basePeakNecro = isUndead ? 0.30f : 0.50f;
                peakDensity = basePeakDensity + clampedMana * 0.48f;
                peakNecro = Mathf.Clamp(basePeakNecro + clampedMana * 0.42f, 0.30f, 0.96f);
                radius = Mathf.Lerp(2.4f, 4.4f, Mathf.Clamp01(clampedMana / 1.5f));
                outwardVel = Mathf.Lerp(0.15f, 0.34f, Mathf.Clamp01(clampedMana / 1.5f));
            }
            else if (isAnimal)
            {
                float bodyScale = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0.1f, bodySize)), 0.35f, 1.35f);
                peakDensity = 0.08f * bodyScale;
                peakNecro = 0.24f * bodyScale;
                radius = 1.6f;
                outwardVel = 0.08f;
            }
            else if (isUndead)
            {
                peakDensity = 0.09f;
                peakNecro = 0.28f;
                radius = 1.6f;
                outwardVel = 0.08f;
            }
            else
            {
                peakDensity = 0.16f;
                peakNecro = 0.48f;
                radius = 2.3f;
                outwardVel = 0.14f;
            }

            int rInt = Mathf.CeilToInt(radius);
            int affectedCells = 0;

            for (int dz = -rInt; dz <= rInt; dz++)
            {
                for (int dx = -rInt; dx <= rInt; dx++)
                {
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!solver.InBounds(c.x, c.z)) continue;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist > radius) continue;

                    if (!HasPermeableDeathRay(solver, center, c))
                        continue;

                    int idx = solver.CellToIndex(c.x, c.z);
                    float falloff = 1f - (dist / (radius + 0.50f));
                    solver.AddDensityImmediate(idx, peakDensity * falloff);
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotNecrotic, peakNecro * falloff);
                    if (dist > 0.35f)
                    {
                        solver.AddVelocityImmediate(
                            idx,
                            (dx / dist) * outwardVel * falloff,
                            (dz / dist) * outwardVel * falloff);
                    }
                    affectedCells++;
                }
            }

            if (isMage && storedMana >= 0.25f && AetherTacticalCombatUtility.CanEmitLiveMapVisuals(map))
            {
                FleckMaker.ThrowSmoke(center.ToVector3Shifted(), map, Mathf.Lerp(1.2f, 2.4f, Mathf.Clamp01(storedMana)));
            }

            return affectedCells;
        }

        private static bool HasPermeableDeathRay(ViscousAetherSolver solver, IntVec3 from, IntVec3 to)
        {
            if (from == to)
            {
                int selfIdx = solver.CellToIndex(from.x, from.z);
                return solver.Permeability[selfIdx] > 0.02f || solver.DuctMask[selfIdx] != 0;
            }

            int x0 = from.x, z0 = from.z;
            int x1 = to.x, z1 = to.z;
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dz = -Mathf.Abs(z1 - z0), sz = z0 < z1 ? 1 : -1;
            int err = dx + dz;

            while (true)
            {
                if (!solver.InBounds(x0, z0)) return false;
                if (x0 != from.x || z0 != from.z)
                {
                    int idx = solver.CellToIndex(x0, z0);
                    if (solver.Permeability[idx] <= 0.02f && solver.DuctMask[idx] == 0)
                        return false;
                }
                if (x0 == x1 && z0 == z1) break;
                int e2 = 2 * err;
                if (e2 >= dz) { err += dz; x0 += sx; }
                if (e2 <= dx) { err += dx; z0 += sz; }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class AetherDeath_PawnKill_Patch
    {
        [HarmonyPriority(Priority.Low)]
        public static void Prefix(Pawn __instance, out AetherDeathReleaseUtility.PreDeathAetherSnapshot __state)
        {
            __state = AetherDeathReleaseUtility.CapturePreDeathSnapshot(__instance);
        }

        public static void Postfix(Pawn __instance, AetherDeathReleaseUtility.PreDeathAetherSnapshot __state)
        {
            if (!__state.Valid) return;
            try
            {
                AetherDeathReleaseUtility.ProcessPostDeathRelease(__instance, __state);
            }
            catch (Exception ex)
            {
                Log.Warning($"[RWoM] AetherDeath_PawnKill_Patch skipped for {__instance}: {ex.Message}");
            }
        }
    }
}
