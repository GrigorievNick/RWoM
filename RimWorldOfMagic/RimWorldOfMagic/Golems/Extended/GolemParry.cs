using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // A player golem that can fight in melee parries melee hits from the front: half damage, then a chance to counterattack.
    // GolemHooks.Parry lets an add-on change chances, texts and battle log entries; any error skips the parry for that hit.
    public static class GolemParry
    {
        public static float Chance => ModOptions.ExtendedSettings.Get.stoneParryChance;
        public static float DamageReduction => ModOptions.ExtendedSettings.Get.stoneParryReduction;   // 0.5: a parried hit deals half damage
        public const float FrontAngle = 180f;        // parries hits from the front half
        public static float CounterChance => ModOptions.ExtendedSettings.Get.stoneCounterChance;    // after a successful parry
        public const int CounterCooldownTicks = 180;
        private static readonly Dictionary<int, int> lastCounter = new Dictionary<int, int>();

        // Prefix on Pawn.PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        public static void PreApplyDamage_Prefix(Pawn __instance, ref DamageInfo dinfo)
        {
            try
            {
                if (!CanParry(__instance)) return;
                if (__instance.Faction != Faction.OfPlayer || !__instance.Spawned || __instance.Map == null) return;
                if (__instance.Dead || __instance.Downed) return;
                if (__instance.stances?.stunner != null && __instance.stances.stunner.Stunned) return;

                Pawn attacker = dinfo.Instigator as Pawn;
                if (attacker == null || attacker == __instance || !attacker.Spawned) return;
                DamageDef def = dinfo.Def;
                if (def == null || def.isRanged || def.isExplosive || def.execution) return;
                if (dinfo.Weapon == null && dinfo.WeaponBodyPartGroup == null) return; // not a melee blow

                float from = dinfo.Angle + 180f;
                if (Mathf.Abs(Mathf.DeltaAngle(__instance.Rotation.AsAngle, from)) > FrontAngle / 2f) return;
                float chance = Chance + GolemHooks.ParryChanceOffset(__instance);
                if (Chance > 0f) chance += GolemRuneplate.ParryChanceFor(__instance);   // 0 in the mod settings turns parry off
                if (!Rand.Chance(chance)) return;

                dinfo.SetAmount(dinfo.Amount * Mathf.Max(0f, 1f - DamageReduction));

                string text = GolemHooks.ParryText(__instance, "TM_GolemParryText".Translate());
                MoteMaker.ThrowText(__instance.DrawPos, __instance.Map, text, 3f);
                FleckMaker.ThrowMicroSparks(__instance.DrawPos, __instance.Map);

                GolemHooks.OnParried(__instance, attacker);

                TryCounter(__instance, attacker);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-parry", "Golem parry failed; hits land as normal.", e);
            }
        }

        // Every golem except the kinds with canMeleeAttack off (ghost and spheres). Runs on every pawn's damage, so keep it cheap.
        private static bool CanParry(Pawn pawn)
        {
            return pawn is TMPawnGolem && pawn.kindDef?.canMeleeAttack != false;
        }

        private static void TryCounter(Pawn golem, Pawn attacker)
        {
            try
            {
                if (attacker.Dead || attacker.Downed || golem.stances == null) return;
                int now = Find.TickManager.TicksGame;
                if (lastCounter.TryGetValue(golem.thingIDNumber, out int last) && now >= last && now - last < CounterCooldownTicks) return;
                if (!Rand.Chance(CounterChance + GolemHooks.CounterChanceOffset(golem))) return;

                Verb verb = golem.meleeVerbs?.TryGetMeleeVerb(attacker);
                if (!(verb is Verb_MeleeAttack) || !verb.CanHitTarget(attacker)) return;

                if (golem.stances.curStance is Stance_Cooldown) golem.stances.CancelBusyStanceHard();
                else golem.stances.CancelBusyStanceSoft();

                GolemHooks.OnCounter(golem, attacker);
                if (verb.TryStartCastOn(attacker, false, false, false, true))
                {
                    lastCounter[golem.thingIDNumber] = now;
                    string text = GolemHooks.CounterText(golem, "TM_GolemCounterText".Translate());
                    MoteMaker.ThrowText(golem.DrawPos, golem.Map, text, Color.red, 3f);
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-counter", "Golem counterattack failed; the parry still applies.", e);
            }
        }
    }
}
