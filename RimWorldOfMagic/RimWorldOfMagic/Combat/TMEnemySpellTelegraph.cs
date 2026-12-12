using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Combat
{
    /// <summary>
    /// Tactical enemy spell telegraphing, cast-interruption counterplay, and
    /// Death Retaliation explosion radius visualization.
    /// </summary>
    public static class TMEnemySpellTelegraph
    {
        public const float BaseInterruptDamageThreshold = 22f;
        public const int InterruptCooldownTicks = 300;

        private sealed class WarmupDamageAccumulator
        {
            public float CumulativeDamage;
            public bool Interrupted;
        }

        private static readonly ConditionalWeakTable<Stance_Warmup, WarmupDamageAccumulator> WarmupTrackers =
            new ConditionalWeakTable<Stance_Warmup, WarmupDamageAccumulator>();

        private static readonly HashSet<string> CatastrophicBaseSpellNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_Firestorm",
            "TM_Blizzard",
            "TM_Meteor",
            "TM_EyeOfTheStorm",
            "TM_OrbitalStrike",
            "TM_BloodMoon",
            "TM_HolyWrath",
            "TM_LightningCloud",
            "TM_ChainLightning",
            "TM_PsionicStorm",
            "TM_60mmMortar",
            "TM_ArrowStorm",
            "TM_DragonStrike",
            "TM_GraveBlade",
            "TM_DeathMark",
            "TM_Dominate",
            "TM_DeathBolt",
            "TM_Fireball",
            "TM_Snowball",
            "TM_FrostRay",
            "TM_LivingWall",
            "TM_MK203GL",
            "TM_BreachingCharge"
        };

        public static bool IsCatastrophicSpell(TMAbilityDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return false;
            string baseName = TM_Calc.BaseAbilityDefName(def.defName);
            if (CatastrophicBaseSpellNames.Contains(baseName))
                return true;

            var mv = def.MainVerb;
            if (mv != null && mv.isViolent && mv.warmupTime >= 1.4f)
            {
                float aoe = ResolveDangerRadius(def);
                if (aoe >= 1.9f || mv.warmupTime >= 2.2f)
                    return true;
            }
            return false;
        }

        public static float ResolveDangerRadius(TMAbilityDef def)
        {
            if (def == null) return 2.5f;
            var mv = def.MainVerb;
            if (mv?.TargetAoEProperties != null && mv.TargetAoEProperties.range > 0)
                return mv.TargetAoEProperties.range;
            float projRadius = mv?.defaultProjectile?.projectile?.explosionRadius ?? 0f;
            if (projRadius > 0.4f)
                return projRadius;

            string baseName = TM_Calc.BaseAbilityDefName(def.defName);
            return baseName switch
            {
                "TM_Firestorm" => 7f,
                "TM_Blizzard" => 7f,
                "TM_Meteor" => 5.5f,
                "TM_OrbitalStrike" => 6f,
                "TM_EyeOfTheStorm" => 6f,
                "TM_HolyWrath" => 8f,
                "TM_LightningCloud" => 12f,
                "TM_PsionicStorm" => 5f,
                "TM_ArrowStorm" => 3.5f,
                "TM_Fireball" => 3.5f,
                "TM_Snowball" => 3.5f,
                "TM_60mmMortar" => 3.8f,
                _ => 2.4f
            };
        }

        public static bool TryGetHostileCatastrophicWarmup(Pawn pawn, out Verb_UseAbility verb, out TMAbilityDef abilityDef,
            out LocalTargetInfo focusTarget, out int ticksLeft)
        {
            verb = null;
            abilityDef = null;
            focusTarget = LocalTargetInfo.Invalid;
            ticksLeft = 0;

            if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.Downed) return false;
            Faction player = Faction.OfPlayerSilentFail;
            if (player != null)
            {
                bool hostile = pawn.mindState != null
                    ? pawn.HostileTo(player)
                    : (pawn.Faction != null && pawn.Faction.HostileTo(player));
                if (!hostile) return false;
            }

            if (pawn.stances?.curStance is not Stance_Warmup warmup) return false;
            if (warmup.verb is not Verb_UseAbility abilityVerb) return false;
            if (abilityVerb.Ability?.Def is not TMAbilityDef tmDef || !IsCatastrophicSpell(tmDef)) return false;

            verb = abilityVerb;
            abilityDef = tmDef;
            focusTarget = warmup.focusTarg.IsValid ? warmup.focusTarg : abilityVerb.CurrentTarget;
            ticksLeft = Mathf.Max(0, warmup.ticksLeft);
            return true;
        }

        public static float InterruptDamageThresholdFor(Pawn caster)
        {
            float bodySize = caster?.ageTracker?.CurLifeStage != null
                ? caster.BodySize
                : (caster?.RaceProps?.baseBodySize > 0f ? caster.RaceProps.baseBodySize : 1f);
            return BaseInterruptDamageThreshold * Mathf.Clamp(bodySize, 0.6f, 2.5f);
        }

        public static bool TryProcessWarmupDamage(Pawn pawn, DamageInfo dinfo, float totalDamageDealt)
        {
            if (pawn == null || pawn.Dead) return false;
            if (!TryGetHostileCatastrophicWarmup(pawn, out var verb, out var abilityDef, out _, out _))
                return false;
            if (pawn.stances?.curStance is not Stance_Warmup warmup)
                return false;

            var acc = WarmupTrackers.GetOrCreateValue(warmup);
            if (acc.Interrupted) return false;

            bool instantStun = dinfo.Def != null && (dinfo.Def == DamageDefOf.Stun || dinfo.Def == DamageDefOf.EMP);
            float added = Mathf.Max(0f, totalDamageDealt > 0f ? totalDamageDealt : dinfo.Amount);
            acc.CumulativeDamage += added;

            if (!instantStun && acc.CumulativeDamage < InterruptDamageThresholdFor(pawn))
                return false;

            acc.Interrupted = true;
            if (pawn.Spawned)
                pawn.stances.CancelBusyStanceSoft();
            else
                pawn.stances.curStance = new Stance_Mobile { stanceTracker = pawn.stances };
            if (pawn.jobs?.curJob != null && (pawn.jobs.curJob.verbToUse == verb || pawn.jobs.curJob.def?.defName == "JobDriver_TM_CastAbilityVerb"))
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: true);
            }
            if (verb?.Ability != null)
            {
                verb.Ability.CooldownTicksLeft = Math.Max(verb.Ability.CooldownTicksLeft, InterruptCooldownTicks);
            }
            if (pawn.Spawned && pawn.Map != null)
            {
                string abLabel = !string.IsNullOrEmpty(abilityDef.label) ? abilityDef.label.CapitalizeFirst() : abilityDef.defName;
                string msg = LanguageDatabase.activeLanguage != null && "TM_Telegraph_Interrupted".CanTranslate()
                    ? "TM_Telegraph_Interrupted".Translate(abLabel).ToString()
                    : $"Interrupted: {abLabel}!";
                MoteMaker.ThrowText(pawn.DrawPos + new Vector3(0f, 0f, 0.55f), pawn.Map, msg, new Color(1f, 0.78f, 0.25f), 2.8f);
            }
            return true;
        }
    }

    public sealed class MapComponent_EnemySpellTelegraph : MapComponent
    {
        public MapComponent_EnemySpellTelegraph(Map map) : base(map)
        {
        }

        public override void MapComponentUpdate()
        {
            if (Current.ProgramState != ProgramState.Playing || map == null || Find.CurrentMap != map)
                return;
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null || pawns.Count == 0) return;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 6.5f);
            Color castRingCol = Color.Lerp(new Color(0.95f, 0.18f, 0.16f, 0.85f), new Color(1f, 0.65f, 0.20f, 0.96f), pulse);
            Color deathRingCol = Color.Lerp(new Color(1f, 0.35f, 0.08f, 0.85f), new Color(1f, 0.85f, 0.22f, 0.96f), pulse);
            float deathRadius = Mathf.Clamp(ModOptions.Settings.Instance?.deathExplosionRadius ?? 3f, 1f, 15f);

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || !p.Spawned || p.Dead) continue;

                if (TMEnemySpellTelegraph.TryGetHostileCatastrophicWarmup(p, out _, out var abilityDef, out var target, out _))
                {
                    IntVec3 center = target.IsValid ? target.Cell : p.Position;
                    if (center.InBounds(map))
                    {
                        float radius = Mathf.Clamp(TMEnemySpellTelegraph.ResolveDangerRadius(abilityDef), 1.4f, 18f);
                        GenDraw.DrawRadiusRing(center, radius, castRingCol);
                        if (center != p.Position)
                        {
                            GenDraw.DrawLineBetween(p.DrawPos, center.ToVector3Shifted(), SimpleColor.Red);
                        }
                    }
                }

                if (p.Downed)
                {
                    var compMagic = p.GetCompAbilityUserMagic();
                    var compMight = p.GetCompAbilityUserMight();
                    bool retaliating = (compMagic != null && compMagic.IsDeathRetaliating)
                        || (compMight != null && compMight.IsDeathRetaliating);
                    if (retaliating)
                    {
                        GenDraw.DrawRadiusRing(p.Position, deathRadius, deathRingCol);
                    }
                }
            }
        }

        public override void MapComponentOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing || map == null || Find.CurrentMap != map)
                return;
            if (RimWorld.Planet.WorldRendererUtility.WorldRendered)
                return;
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null || pawns.Count == 0) return;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;

                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || !p.Spawned || p.Dead) continue;

                    if (TMEnemySpellTelegraph.TryGetHostileCatastrophicWarmup(p, out _, out var abilityDef, out var target, out int ticksLeft))
                    {
                        IntVec3 cell = target.IsValid && target.Cell.InBounds(map) ? target.Cell : p.Position;
                        Vector2 screenPos = GenMapUI.LabelDrawPosFor(cell);
                        string label = $"! {abilityDef.LabelCap} ({ticksLeft / 60f:0.0}s)";
                        DrawWarningPill(new Vector2(screenPos.x, screenPos.y - 18f), label,
                            new Color(0.32f, 0.05f, 0.06f, 0.92f), new Color(1f, 0.34f, 0.28f, 0.96f), new Color(1f, 0.90f, 0.80f));
                    }
                    else if (p.Downed)
                    {
                        var compMagic = p.GetCompAbilityUserMagic();
                        var compMight = p.GetCompAbilityUserMight();
                        int retTicks = (compMagic != null && compMagic.IsDeathRetaliating) ? compMagic.TicksTillRetaliation
                            : (compMight != null && compMight.IsDeathRetaliating) ? compMight.TicksTillRetaliation
                            : -1;
                        if (retTicks >= 0)
                        {
                            Vector2 screenPos = GenMapUI.LabelDrawPosFor(p, -0.6f);
                            string prefix = "TM_Telegraph_DeathBlast".CanTranslate()
                                ? "TM_Telegraph_DeathBlast".Translate().Resolve()
                                : "Arcane Blast";
                            string label = $"! {prefix} ({retTicks / 60f:0.0}s)";
                            DrawWarningPill(new Vector2(screenPos.x, screenPos.y - 22f), label,
                                new Color(0.36f, 0.14f, 0.04f, 0.93f), new Color(1f, 0.62f, 0.18f, 0.96f), new Color(1f, 0.94f, 0.72f));
                        }
                    }
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static void DrawWarningPill(Vector2 center, string text, Color bg, Color border, Color textColor)
        {
            if (center.x < -120f || center.y < -40f || center.x > Verse.UI.screenWidth + 120f || center.y > Verse.UI.screenHeight + 40f)
                return;
            float w = Mathf.Clamp(Text.CalcSize(text).x + 12f, 64f, 240f);
            Rect r = new Rect(Mathf.Round(center.x - w * 0.5f), Mathf.Round(center.y - 10f), w, 19f);
            Widgets.DrawBoxSolid(r, bg);
            GUI.color = border;
            Widgets.DrawBox(r, 1);
            GUI.color = textColor;
            Widgets.Label(r, text);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
    internal static class TMEnemySpellTelegraph_PostApplyDamagePatch
    {
        private static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            TMEnemySpellTelegraph.TryProcessWarmupDamage(__instance, dinfo, totalDamageDealt);
        }
    }
}
