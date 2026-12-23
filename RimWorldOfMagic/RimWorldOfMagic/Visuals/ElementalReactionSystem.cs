using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    public enum TM_ElementalPrimerKind
    {
        None = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Holy = 4,
        Shadow = 5,
        Blood = 6,
        Nature = 7
    }

    public enum TM_ReactionKind
    {
        None = 0,
        Melt = 1,            // Fire + Ice
        Conduct = 2,         // Lightning + Ice / Rain
        Eclipse = 3,         // Holy + Shadow
        CrimsonShatter = 4,  // Blood + Ice
        Wildfire = 5         // Nature + Fire
    }

    public class Hediff_ElementalPrimer : HediffWithComps
    {
        public TM_ElementalPrimerKind primerKind = TM_ElementalPrimerKind.None;
        public int expireAtTick = -1;
        public int nextReactionAllowedTick = -1;
        public Pawn primerCaster;

        public bool IsActivePrimer(int nowTick)
            => primerKind != TM_ElementalPrimerKind.None && nowTick <= expireAtTick;

        public override string LabelInBrackets
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (!IsActivePrimer(now)) return null;
                return ElementalReactionSystem.PrimerShortLabel(primerKind);
            }
        }

        public override bool ShouldRemove
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                return !IsActivePrimer(now) && now > nextReactionAllowedTick + 60;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref primerKind, "primerKind", TM_ElementalPrimerKind.None);
            Scribe_Values.Look(ref expireAtTick, "expireAtTick", -1);
            Scribe_Values.Look(ref nextReactionAllowedTick, "nextReactionAllowedTick", -1);
            Scribe_References.Look(ref primerCaster, "primerCaster");
        }
    }

    public class Hediff_ControlledWildfire : HediffWithComps
    {
        public Pawn instigator;

        public override void Tick()
        {
            base.Tick();
            if (pawn == null || pawn.Dead || !pawn.Spawned) return;
            if (pawn.IsHashIntervalTick(60))
            {
                DamageDef wfDef = DefDatabase<DamageDef>.GetNamedSilentFail("TM_Enchanted_Fire") ?? DamageDefOf.Burn;
                ElementalReactionSystem.ApplyReactionDirectDamage(
                    pawn,
                    new DamageInfo(wfDef, 3f, 0.2f, -1f, instigator));
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref instigator, "instigator");
        }
    }

    /// <summary>
    /// [GP-1]: Cross-Elemental Reactions System for RWoM squads.
    /// Deterministic, Multiplayer-safe, 2s internal cooldown, and restrained non-eye-burning VFX.
    /// </summary>
    public static class ElementalReactionSystem
    {
        public const int PrimerWindowTicks = 420;             // 7.0s combo window
        public const int ReactionInternalCooldownTicks = 120; // 2.0s anti-spam ICD per target

        [ThreadStatic] private static bool insideReactionDamage;
        private static int lastReactionVfxTick = -1;
        private static int reactionVfxCountThisTick = 0;

        public static bool IsEnabled()
            => ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableElementalReactions;

        public static void ApplyReactionDirectDamage(Thing target, DamageInfo dinfo)
        {
            if (target == null || target.Destroyed || dinfo.Def == null || dinfo.Def.Worker == null) return;
            bool prev = insideReactionDamage;
            insideReactionDamage = true;
            try
            {
                target.TakeDamage(dinfo);
            }
            finally
            {
                insideReactionDamage = prev;
            }
        }

        public static TM_ReactionKind ResolveReaction(TM_ElementalPrimerKind existing, TM_ElementalPrimerKind incoming)
        {
            if (existing == TM_ElementalPrimerKind.None || incoming == TM_ElementalPrimerKind.None || existing == incoming)
                return TM_ReactionKind.None;

            var a = existing < incoming ? existing : incoming;
            var b = existing < incoming ? incoming : existing;

            if (a == TM_ElementalPrimerKind.Fire && b == TM_ElementalPrimerKind.Ice)
                return TM_ReactionKind.Melt;
            if (a == TM_ElementalPrimerKind.Ice && b == TM_ElementalPrimerKind.Lightning)
                return TM_ReactionKind.Conduct;
            if (a == TM_ElementalPrimerKind.Holy && b == TM_ElementalPrimerKind.Shadow)
                return TM_ReactionKind.Eclipse;
            if (a == TM_ElementalPrimerKind.Ice && b == TM_ElementalPrimerKind.Blood)
                return TM_ReactionKind.CrimsonShatter;
            if (a == TM_ElementalPrimerKind.Fire && b == TM_ElementalPrimerKind.Nature)
                return TM_ReactionKind.Wildfire;

            return TM_ReactionKind.None;
        }

        public static TM_ElementalPrimerKind ClassifyDamageElement(DamageInfo dinfo)
        {
            if (dinfo.Def == null) return TM_ElementalPrimerKind.None;

            string dName = dinfo.Def.defName ?? string.Empty;
            string wName = dinfo.Weapon?.defName ?? string.Empty;
            Thing lineageOrigin = ClassProgression.ClassLineageCombat.Current.Origin;
            string lineageAbility = (lineageOrigin as AbilityUser.Projectile_AbilityBase)?.localAbilityDef?.defName
                                 ?? lineageOrigin?.def?.defName
                                 ?? string.Empty;

            // Direct elemental DamageDefs (vanilla + RWoM)
            if (dinfo.Def == DamageDefOf.Flame || dinfo.Def == DamageDefOf.Burn)
                return TM_ElementalPrimerKind.Fire;
            if (dinfo.Def == DamageDefOf.Frostbite)
                return TM_ElementalPrimerKind.Ice;
            if (dinfo.Def == DamageDefOf.EMP)
                return TM_ElementalPrimerKind.Lightning;

            // Only classify non-elemental Bomb/Cut/etc. if tagged by an RWoM ability/weapon or known RWoM DamageDef
            bool isRWoMSource = dName.StartsWith("TM_", StringComparison.Ordinal)
                             || wName.StartsWith("TM_", StringComparison.Ordinal)
                             || wName.StartsWith("Projectile_", StringComparison.Ordinal)
                             || lineageAbility.StartsWith("TM_", StringComparison.Ordinal)
                             || dName == "FrostRay"
                             || dName == "Snowball"
                             || dName == "Iceshard"
                             || dName == "Firebolt"
                             || dName == "RayofHope";
            if (!isRWoMSource)
                return TM_ElementalPrimerKind.None;

            string combined = (dName + " " + wName + " " + lineageAbility).ToLowerInvariant();

            if (HasAny(combined, "fire", "flame", "ignite", "blaze", "meteor", "sunfire", "scorch", "heat", "inferno"))
                return TM_ElementalPrimerKind.Fire;
            if (HasAny(combined, "ice", "frost", "snow", "hail", "blizzard", "cold", "freeze"))
                return TM_ElementalPrimerKind.Ice;
            if (HasAny(combined, "lightning", "electrical", "storm", "thunder", "emp", "electro", "shock"))
                return TM_ElementalPrimerKind.Lightning;
            if (HasAny(combined, "holy", "light", "rayofhope", "smite", "purif", "valiant", "sunlight"))
                return TM_ElementalPrimerKind.Holy;
            if (HasAny(combined, "shadow", "dark", "death", "decay", "atrophy", "scorn", "necro", "corpse", "lich"))
                return TM_ElementalPrimerKind.Shadow;
            if (HasAny(combined, "blood", "rend", "crimson"))
                return TM_ElementalPrimerKind.Blood;
            if (HasAny(combined, "poison", "thorn", "briar", "druid", "nature", "earth", "boulder", "stone", "vine"))
                return TM_ElementalPrimerKind.Nature;

            return TM_ElementalPrimerKind.None;
        }

        public static TM_ReactionKind NotifyPawnDamaged(Pawn victim, DamageInfo dinfo, float totalDamageDealt)
        {
            if (insideReactionDamage || !IsEnabled())
                return TM_ReactionKind.None;
            if (victim?.health?.hediffSet == null || victim.Dead || totalDamageDealt <= 0.5f)
                return TM_ReactionKind.None;

            TM_ElementalPrimerKind incoming = ClassifyDamageElement(dinfo);
            if (incoming == TM_ElementalPrimerKind.None)
                return TM_ReactionKind.None;

            HediffDef primerDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ElementalPrimerHD");
            if (primerDef == null)
                return TM_ReactionKind.None;

            int now = Find.TickManager?.TicksGame ?? 0;
            var primer = victim.health.hediffSet.GetFirstHediffOfDef(primerDef) as Hediff_ElementalPrimer;
            if (primer == null)
            {
                primer = (Hediff_ElementalPrimer)HediffMaker.MakeHediff(primerDef, victim);
                victim.health.AddHediff(primer);
            }

            // Respect 2s internal cooldown per victim
            if (now < primer.nextReactionAllowedTick)
                return TM_ReactionKind.None;

            TM_ElementalPrimerKind existing = primer.IsActivePrimer(now) ? primer.primerKind : TM_ElementalPrimerKind.None;

            // Ambient outdoor rain acts as a natural Water/Cold primer for Lightning -> Conduct!
            if (existing == TM_ElementalPrimerKind.None &&
                incoming == TM_ElementalPrimerKind.Lightning &&
                victim.Spawned && victim.Map != null &&
                !victim.Position.Roofed(victim.Map) &&
                (victim.Map.weatherManager?.CurWeatherPerceived?.rainRate ?? 0f) >= 0.2f)
            {
                existing = TM_ElementalPrimerKind.Ice;
            }

            TM_ReactionKind reaction = ResolveReaction(existing, incoming);
            if (reaction == TM_ReactionKind.None)
            {
                primer.primerKind = incoming;
                primer.expireAtTick = now + PrimerWindowTicks;
                primer.primerCaster = dinfo.Instigator as Pawn;
                return TM_ReactionKind.None;
            }

            // Consume primer & stamp internal cooldown
            Pawn triggerCaster = (dinfo.Instigator as Pawn) ?? primer.primerCaster;
            primer.primerKind = TM_ElementalPrimerKind.None;
            primer.expireAtTick = -1;
            primer.nextReactionAllowedTick = now + ReactionInternalCooldownTicks;

            ExecuteReaction(victim, triggerCaster, reaction, totalDamageDealt);
            return reaction;
        }

        private static DamageDef ReactionDamageDef(TM_ReactionKind reaction)
        {
            return reaction switch
            {
                TM_ReactionKind.Melt => DefDatabase<DamageDef>.GetNamedSilentFail("TM_Enchanted_Fire") ?? DamageDefOf.Burn,
                TM_ReactionKind.Conduct => DefDatabase<DamageDef>.GetNamedSilentFail("TM_ElectricalBurn") ?? DamageDefOf.Burn,
                TM_ReactionKind.Eclipse => DefDatabase<DamageDef>.GetNamedSilentFail("TM_BurningLight") ?? DamageDefOf.Burn,
                TM_ReactionKind.CrimsonShatter => DefDatabase<DamageDef>.GetNamedSilentFail("TM_Enchanted_Ice") ?? DamageDefOf.Cut,
                _ => DefDatabase<DamageDef>.GetNamedSilentFail("TM_Enchanted_Fire") ?? DamageDefOf.Burn
            };
        }

        private static float SampleImpurityLevel(Map map, IntVec3 pos, int slot)
        {
            if (map == null || !AetherFlow.AetherFlowToggleUtility.IsEnabled)
                return 0f;
            var flow = AetherFlow.MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            if (solver == null || !solver.InBounds(pos.x, pos.z))
                return 0f;
            var sample = solver.SampleIndex(solver.CellToIndex(pos.x, pos.z));
            return slot switch
            {
                0 => sample.Impurity0,
                1 => sample.Impurity1,
                2 => sample.Impurity2,
                3 => sample.Impurity3,
                _ => 0f
            };
        }

        private static void ExecuteReaction(Pawn victim, Pawn caster, TM_ReactionKind reaction, float baseHitDamage)
        {
            if (victim == null || victim.Dead) return;
            Map map = victim.Map;
            Vector3 pos = victim.DrawPos;
            IntVec3 cell = victim.Position;

            Color cPrimary;
            Color cGlow;
            string labelKey;
            string fallbackLabel;

            switch (reaction)
            {
                case TM_ReactionKind.Melt:
                {
                    cPrimary = new Color(1.00f, 0.62f, 0.26f);
                    cGlow = new Color(0.36f, 0.84f, 1.00f);
                    labelKey = "TM_Reaction_Melt";
                    fallbackLabel = "Thermal Shock!";

                    float bonus = Mathf.Clamp(baseHitDamage * 0.30f + 5f, 6f, 24f);
                    ApplyTimedHediff(victim, "TM_Reaction_ThermalShockHD", 240);
                    ApplyReactionDirectDamage(victim, new DamageInfo(ReactionDamageDef(TM_ReactionKind.Melt), bonus, 0.35f, -1f, caster));
                    break;
                }
                case TM_ReactionKind.Conduct:
                {
                    cPrimary = new Color(0.50f, 0.86f, 1.00f);
                    cGlow = new Color(0.24f, 0.52f, 1.00f);
                    labelKey = "TM_Reaction_Conduct";
                    fallbackLabel = "Conduct!";

                    int maxJumps = SampleImpurityLevel(map, cell, AetherFlow.TMAetherImpurityRegistry.SlotWildSurge) >= 0.25f ? 3 : 2;
                    float arcDmg = Mathf.Clamp(baseHitDamage * 0.35f + 4f, 6f, 18f);
                    victim.stances?.stunner?.StunFor(60, caster, addBattleLog: false, showMote: false);

                    if (map?.mapPawns?.AllPawnsSpawned != null)
                    {
                        var all = map.mapPawns.AllPawnsSpawned;
                        int jumped = 0;
                        DamageDef arcDef = ReactionDamageDef(TM_ReactionKind.Conduct);
                        for (int i = 0; i < all.Count && jumped < maxJumps; i++)
                        {
                            Pawn near = all[i];
                            if (near == null || near == victim || near.Dead || near == caster) continue;
                            if (caster?.Faction != null && !near.HostileTo(caster.Faction) && near.Faction != victim.Faction) continue;
                            if ((near.Position - victim.Position).LengthHorizontalSquared > 18f) continue; // ~4.24 cells

                            jumped++;
                            ApplyReactionDirectDamage(near, new DamageInfo(arcDef, arcDmg, 0.30f, -1f, caster));
                            near.stances?.stunner?.StunFor(45, caster, addBattleLog: false, showMote: false);
                            if (Current.ProgramState == ProgramState.Playing)
                            {
                                TM_VfxPlayer.PlayAt(map, "TM_Vfx_LightningImpact", near.DrawPos, cPrimary, cGlow, rank: 1, scale: 0.62f);
                                TM_GpuSkillVfxDirector.SpawnBeam(map, pos, near.DrawPos, 0.28f, 0.55f, TM_VisualSchool.Lightning, 1, cPrimary, cGlow);
                                TM_GpuSkillVfxDirector.SpawnPlume(map, near.DrawPos, 0.95f, 0.45f, TM_VisualSchool.Lightning, cPrimary, cGlow);
                            }
                        }
                    }
                    break;
                }
                case TM_ReactionKind.Eclipse:
                {
                    cPrimary = new Color(0.98f, 0.88f, 0.42f);
                    cGlow = new Color(0.58f, 0.22f, 0.92f);
                    labelKey = "TM_Reaction_Eclipse";
                    fallbackLabel = "Eclipse!";

                    float voidMult = SampleImpurityLevel(map, cell, AetherFlow.TMAetherImpurityRegistry.SlotVoidHaze) >= 0.25f ? 1.15f : 1f;
                    float bonus = Mathf.Clamp((baseHitDamage * 0.28f + 5f) * voidMult, 6f, 24f);
                    ApplyTimedHediff(victim, "TM_Reaction_EclipseHD", 240);
                    ApplyReactionDirectDamage(victim, new DamageInfo(ReactionDamageDef(TM_ReactionKind.Eclipse), bonus, 0.40f, -1f, caster));

                    var casterMagic = caster?.GetCompAbilityUserMagic();
                    if (casterMagic?.Mana != null)
                        casterMagic.Mana.CurLevel = Mathf.Min(casterMagic.Mana.MaxLevel, casterMagic.Mana.CurLevel + 0.08f);
                    break;
                }
                case TM_ReactionKind.CrimsonShatter:
                {
                    cPrimary = new Color(0.96f, 0.26f, 0.38f);
                    cGlow = new Color(0.48f, 0.86f, 1.00f);
                    labelKey = "TM_Reaction_CrimsonShatter";
                    fallbackLabel = "Crimson Shatter!";

                    float necroMult = SampleImpurityLevel(map, cell, AetherFlow.TMAetherImpurityRegistry.SlotNecrotic) >= 0.25f ? 1.15f : 1f;
                    float bleedBonus = (victim.health?.hediffSet?.BleedRateTotal ?? 0f) * 8f;
                    float bonus = Mathf.Clamp((baseHitDamage * 0.28f + 6f + bleedBonus) * necroMult, 7f, 28f);
                    ApplyTimedHediff(victim, "TM_Reaction_CrimsonShatterHD", 210);
                    ApplyReactionDirectDamage(victim, new DamageInfo(ReactionDamageDef(TM_ReactionKind.CrimsonShatter), bonus, 0.40f, -1f, caster));
                    break;
                }
                default: // Wildfire
                {
                    cPrimary = new Color(0.32f, 0.92f, 0.48f);
                    cGlow = new Color(0.98f, 0.48f, 0.14f);
                    labelKey = "TM_Reaction_Wildfire";
                    fallbackLabel = "Wildfire!";

                    var wf = ApplyTimedHediff(victim, "TM_Reaction_WildfireHD", 300) as Hediff_ControlledWildfire;
                    if (wf != null) wf.instigator = caster;
                    break;
                }
            }

            // Neat, non-eye-burning visual pop & concise floating combo label (rate-capped per tick for wide AoE hits)
            if (map != null && Current.ProgramState == ProgramState.Playing)
            {
                int nowTick = Find.TickManager?.TicksGame ?? 0;
                if (nowTick != lastReactionVfxTick)
                {
                    lastReactionVfxTick = nowTick;
                    reactionVfxCountThisTick = 0;
                }
                if (reactionVfxCountThisTick >= 3)
                    return;
                reactionVfxCountThisTick++;

                TM_VfxPlayer.PlayAt(map, "TM_Vfx_ReactionPop", pos, cPrimary, cGlow, rank: 1, scale: 0.78f);
                TM_VisualSchool rxSchool = reaction switch
                {
                    TM_ReactionKind.Conduct => TM_VisualSchool.Lightning,
                    TM_ReactionKind.Eclipse => TM_VisualSchool.Holy,
                    TM_ReactionKind.CrimsonShatter => TM_VisualSchool.Blood,
                    TM_ReactionKind.Wildfire => TM_VisualSchool.Fire,
                    _ => TM_VisualSchool.Ice
                };
                TM_GpuSkillVfxDirector.SpawnPlume(map, pos, 1.55f, 0.68f, rxSchool, cPrimary, cGlow, alphaScale: 0.95f);
                TM_GpuSkillVfxDirector.SpawnEjecta(map, pos, 0.95f, rxSchool, cPrimary, cGlow, 0.95f);
                string txt = LanguageDatabase.activeLanguage != null && labelKey.CanTranslate()
                    ? labelKey.Translate().ToString()
                    : fallbackLabel;
                MoteMaker.ThrowText(pos + new Vector3(0f, 0f, 0.45f), map, txt, cPrimary, 2.2f);
            }
        }

        private static Hediff ApplyTimedHediff(Pawn target, string defName, int durationTicks)
        {
            if (target?.health?.hediffSet == null || target.Dead) return null;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null) return null;

            Hediff hd = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (hd == null)
            {
                hd = HediffMaker.MakeHediff(def, target);
                target.health.AddHediff(hd);
            }
            if (hd.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears comp)
                comp.ticksToDisappear = Mathf.Max(comp.ticksToDisappear, durationTicks);
            return hd;
        }

        public static string PrimerShortLabel(TM_ElementalPrimerKind kind)
        {
            string key = "TM_Primer_" + kind;
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return key.Translate().ToString();
            return kind.ToString();
        }

        private static bool HasAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (haystack.IndexOf(needles[i], StringComparison.Ordinal) >= 0)
                    return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    internal static class Patch_Pawn_PostApplyDamage_ElementalReactions
    {
        private static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            ElementalReactionSystem.NotifyPawnDamaged(__instance, dinfo, totalDamageDealt);
        }
    }
}
