using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    public class HediffComp_PriestWard : HediffComp
    {
        public Pawn priestPawn;
        private bool removeNow;

        public override string CompLabelInBracketsExtra
            => priestPawn != null ? priestPawn.LabelShort : base.CompLabelInBracketsExtra;

        public override bool CompShouldRemove => base.CompShouldRemove || removeNow;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now % 300 != 0) return;

            if (priestPawn.DestroyedOrNull() || priestPawn.Dead)
            {
                removeNow = true;
                return;
            }

            if (now % 2400 == 0)
            {
                var magic = priestPawn.GetCompAbilityUserMagic();
                if (magic?.Mana != null)
                {
                    if (magic.Mana.CurLevel < 0.012f)
                    {
                        removeNow = true;
                        return;
                    }
                    magic.Mana.CurLevel -= 0.012f;
                }
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref priestPawn, "priestPawn");
            Scribe_Values.Look(ref removeNow, "removeNow", false);
        }
    }

    internal static class SupportClassSpecializations
    {
        internal static Texture2D Icon(string name)
            => ContentFinder<Texture2D>.Get("UI/" + name, false) ?? BaseContent.BadTex;

        public static void Notify(Pawn actor, Func<string> textFactory, MessageTypeDef type)
        {
            if (actor == null || textFactory == null || LanguageDatabase.activeLanguage == null || Current.ProgramState != ProgramState.Playing)
                return;
            Messages.Message(textFactory(), actor, type, false);
        }

        public static void ThrowGlow(Pawn pawn, float scale = 1.4f)
        {
            if (pawn?.Spawned == true && pawn.Map != null && Current.ProgramState == ProgramState.Playing)
            {
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, scale);
            }
        }

        public static void ApplyRankedHediff(Pawn target, HediffDef def, int rank, int? disappearsTicks = null)
        {
            if (target?.health?.hediffSet == null || def == null || target.Dead) return;
            float sev = 0.5f + Mathf.Clamp(rank, 0, 3);
            var existing = target.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
            {
                existing.Severity = Mathf.Max(existing.Severity, sev);
                if (existing.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears comp)
                {
                    comp.ticksToDisappear = disappearsTicks ?? Mathf.Max(comp.ticksToDisappear, comp.Props.disappearsAfterTicks.max);
                }
                return;
            }
            var created = HediffMaker.MakeHediff(def, target);
            created.Severity = sev;
            if (disappearsTicks.HasValue && created.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears createdComp)
            {
                createdComp.ticksToDisappear = disappearsTicks.Value;
            }
            target.health.AddHediff(created);
        }

        public static void RecoverMentalStateSafely(Pawn target)
        {
            var handler = target?.mindState?.mentalStateHandler;
            if (handler?.CurState == null) return;
            try
            {
                handler.CurState.RecoverFromState();
            }
            catch (NullReferenceException) when (Current.ProgramState != ProgramState.Playing)
            {
                // In headless tests Find.ColonistBar is uninitialized after curStateInt is cleared.
            }
        }

        public static void TryGiveThought(Pawn target, string thoughtDefName, Pawn otherPawn = null)
        {
            if (target?.needs?.mood?.thoughts?.memories == null || target.Dead) return;
            var def = DefDatabase<ThoughtDef>.GetNamedSilentFail(thoughtDefName);
            if (def != null)
            {
                target.needs.mood.thoughts.memories.TryGainMemory(def, otherPawn);
            }
        }

        public static bool ResolveMagicOwner(Pawn actor, Func<Pawn, bool> classCheck, out Pawn owner, out CompAbilityUserMagic magic)
        {
            owner = null;
            magic = null;
            if (actor == null || actor.Dead || SpiritRebirthBodyEffects.SuppressFormerBodyEffects(actor)) return false;

            if (classCheck(actor))
            {
                magic = actor.GetCompAbilityUserMagic();
                if (magic != null)
                {
                    owner = actor;
                    return true;
                }
            }

            if (SpiritRebirthState.TryGetPossessingSpirit(actor, out var soul)
                && SpiritRebirthState.TryGet(soul, out var spirit)
                && !spirit.DepletionPending
                && spirit.HasValidHost(soul)
                && classCheck(soul))
            {
                magic = soul.GetCompAbilityUserMagic();
                if (magic != null)
                {
                    owner = soul;
                    return true;
                }
            }
            return false;
        }

        public static int MagicSkillRank(Pawn owner, TMAbilityDef spell, string suffix = "_pwr")
        {
            if (owner == null || spell == null) return 0;
            var data = owner.GetCompAbilityUserMagic()?.ExistingMagicData;
            if (data == null) return 0;
            if (SpiritRebirthFormPolicy.IsEthereal(owner))
                return Mathf.Clamp(SpiritRebirthRuntime.SavedRank(data, spell, suffix), 0, 3);

            int val = suffix switch
            {
                "_eff" => TM_Calc.GetSkillEfficiencyLevel(owner, spell),
                "_ver" => TM_Calc.GetSkillVersatilityLevel(owner, spell),
                _ => TM_Calc.GetSkillPowerLevel(owner, spell)
            };
            return Mathf.Clamp(val, 0, 3);
        }

        public static bool KnowsMagicSpell(Pawn owner, TMAbilityDef spell, Func<MagicData, IEnumerable<MagicPower>> listSelector = null)
        {
            if (owner == null || spell == null) return false;
            var comp = owner.GetCompAbilityUserMagic();
            var data = comp?.ExistingMagicData;
            if (data == null) return false;
            if (comp.AbilityData?.Powers?.Any(p => p?.Def == spell) == true) return true;
            var list = listSelector != null ? listSelector(data) : data.AllMagicPowers;
            return list?.Any(p => p?.learned == true && p.TMabilityDefs?.Contains(spell) == true) == true;
        }

        public static InitiationStage EffectiveStage(Pawn owner, string profileId)
        {
            if (owner == null) return InitiationStage.Foundation;
            if (ClassIdentity.TryGetState(owner, out var state))
            {
                var path = state.Find(profileId);
                if (path != null) return path.Stage;
            }
            return InitiationStage.Ascended;
        }

        public static bool CheckCooldown(Pawn actor, Pawn owner, string key, out string disabledReason)
        {
            int left = GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, key);
            if (left > 0)
            {
                int secs = Mathf.Max(1, Mathf.CeilToInt(left / 60f));
                disabledReason = LanguageDatabase.activeLanguage != null
                    ? "TM_SupportOnCooldown".Translate(secs)
                    : $"Cooldown {secs}s";
                return false;
            }
            disabledReason = null;
            return true;
        }

        public static bool CheckMana(CompAbilityUserMagic magic, float cost, out string disabledReason)
        {
            if (magic?.Mana == null || magic.Mana.CurLevel < cost)
            {
                int display = Mathf.RoundToInt(cost * 100f);
                disabledReason = LanguageDatabase.activeLanguage != null
                    ? "TM_SupportNotEnoughMana".Translate(display)
                    : $"Mana < {display}";
                return false;
            }
            disabledReason = null;
            return true;
        }

        public static Command_Target MakeTargetCommand(
            string label,
            string desc,
            Texture2D icon,
            TargetingParameters targetParams,
            Action<LocalTargetInfo> onSelect,
            string disabledReason = null)
        {
            var cmd = new Command_Target
            {
                defaultLabel = label,
                defaultDesc = desc,
                icon = icon,
                targetingParams = targetParams,
                action = onSelect
            };
            if (!string.IsNullOrEmpty(disabledReason))
                cmd.Disable(disabledReason);
            return cmd;
        }
    }

    // ==================== 1. BARD ====================
    public static class BardSupportSystem
    {
        public const string FinaleCooldownKey = "bard.finale";
        public const string ConcertCooldownKey = "bard.concert";

        public static string CadenceFullLabel(BardCadence cadence) => cadence switch
        {
            BardCadence.Work => "TM_BardCadence_Work".Translate(),
            BardCadence.Marksman => "TM_BardCadence_Marksman".Translate(),
            BardCadence.Bastion => "TM_BardCadence_Bastion".Translate(),
            _ => "TM_BardCadence_Rest".Translate()
        };

        public static string CadenceShortLabel(BardCadence cadence) => cadence switch
        {
            BardCadence.Work => "TM_BardCadenceShort_Work".Translate(),
            BardCadence.Marksman => "TM_BardCadenceShort_Marksman".Translate(),
            BardCadence.Bastion => "TM_BardCadenceShort_Bastion".Translate(),
            _ => "TM_BardCadenceShort_Rest".Translate()
        };

        public static HediffDef CadenceHediff(BardCadence cadence) => DefDatabase<HediffDef>.GetNamedSilentFail(cadence switch
        {
            BardCadence.Work => "TM_BardCadence_WorkHD",
            BardCadence.Marksman => "TM_BardCadence_MarksmanHD",
            BardCadence.Bastion => "TM_BardCadence_BastionHD",
            _ => "TM_BardCadence_RestHD"
        });

        public static void ApplyHymnCadence(Pawn bardOwner, Pawn ally, int pwrVal)
        {
            if (bardOwner == null || ally == null || ally.Dead) return;
            var cadence = GameComponent_SupportSpecializations.CurrentState.GetBardCadence(bardOwner);
            var def = CadenceHediff(cadence);
            if (def != null)
            {
                SupportClassSpecializations.ApplyRankedHediff(ally, def, pwrVal);
            }
        }

        public static void TickActiveEntertainers()
        {
            var maps = Current.Game?.Maps;
            if (maps == null) return;
            var songDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_EntertainingHD");
            if (songDef == null) return;

            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.AllPawnsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    var performer = pawns[i];
                    if (performer == null || performer.Dead || performer.Downed) continue;
                    var owner = BardTrials.EntertainmentOwner(performer);
                    if (owner == null) continue;
                    PulseEntertainCadence(performer, owner);
                }
            }
        }

        public static int PulseEntertainCadence(Pawn body, Pawn owner)
        {
            if (body?.Map == null || owner == null) return 0;
            var cadence = GameComponent_SupportSpecializations.CurrentState.GetBardCadence(owner);
            var def = CadenceHediff(cadence);
            if (def == null) return 0;

            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Entertain, "_pwr");
            int ver = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Entertain, "_ver");
            float radius = 14f + 2f * ver;
            var spawned = body.Map.mapPawns?.AllPawnsSpawned;
            if (spawned == null) return 0;

            int affected = 0;
            for (int i = 0; i < spawned.Count; i++)
            {
                var ally = spawned[i];
                if (ally == null || ally.Dead || ally.RaceProps?.Humanlike != true || ally.Faction != body.Faction || ally.IsPrisoner)
                    continue;
                if ((ally.Position - body.Position).LengthHorizontal <= radius)
                {
                    SupportClassSpecializations.ApplyRankedHediff(ally, def, pwr);
                    if (cadence == BardCadence.Rest && ally != body)
                        SupportClassSpecializations.TryGiveThought(ally, "TM_BardRestBalladTD", body);
                    affected++;
                }
            }
            return affected;
        }

        public static bool HasHymnReadyForFinale(Pawn body, Pawn owner)
        {
            if (body?.Map == null || owner == null) return false;
            if (owner.health?.hediffSet?.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("TM_SingBattleHymnHD")) == true)
                return true;
            if (body.health?.hediffSet?.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("TM_SingBattleHymnHD")) == true)
                return true;

            var hymnHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_BattleHymnHD");
            if (hymnHd == null) return false;
            int ver = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BattleHymn, "_ver");
            float range = 15f + 3f * ver;
            var pawns = body.Map.mapPawns?.AllPawnsSpawned;
            if (pawns == null) return false;
            for (int i = 0; i < pawns.Count; i++)
            {
                var p = pawns[i];
                if (p != null && !p.Dead && p.Faction == body.Faction
                    && (p.Position - body.Position).LengthHorizontal <= range
                    && p.health?.hediffSet?.HasHediff(hymnHd) == true)
                    return true;
            }
            return false;
        }

        public static bool TryFinale(Pawn body, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsBard, out owner, out _))
                return false;
            var magic = owner.GetCompAbilityUserMagic();
            if (body?.Map == null || magic?.Mana == null) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, FinaleCooldownKey) > 0)
                return false;

            int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BattleHymn, "_eff");
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BattleHymn, "_pwr");
            int ver = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BattleHymn, "_ver");
            float cost = Mathf.Max(0.08f, 0.20f * (1f - 0.06f * eff));
            if (magic.Mana.CurLevel < cost || !HasHymnReadyForFinale(body, owner))
                return false;

            float allyRadius = 15f + 3f * ver;
            float enemyRadius = 10f + 2f * ver;
            var hymnHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_BattleHymnHD");
            var resolveDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_BardFinaleResolveHD");

            float maxConsumedSeverity = 1f;
            int bolstered = 0;
            int stunned = 0;
            var pawns = body.Map.mapPawns.AllPawnsSpawned.ToList();
            for (int i = 0; i < pawns.Count; i++)
            {
                var p = pawns[i];
                if (p == null || p.Dead) continue;
                float dist = (p.Position - body.Position).LengthHorizontal;
                if (p.Faction != null && p.Faction == body.Faction && p.RaceProps?.Humanlike == true && dist <= allyRadius)
                {
                    if (hymnHd != null && p.health?.hediffSet?.GetFirstHediffOfDef(hymnHd) is Hediff activeVerse)
                    {
                        maxConsumedSeverity = Mathf.Max(maxConsumedSeverity, activeVerse.Severity);
                        p.health.RemoveHediff(activeVerse);
                    }
                    if (p.MentalStateDef == MentalStateDefOf.PanicFlee)
                    {
                        SupportClassSpecializations.RecoverMentalStateSafely(p);
                    }
                    p.stances?.stunner?.StopStun();
                    int tier = Mathf.Clamp(Mathf.FloorToInt(maxConsumedSeverity / 2.5f) + pwr / 2, 0, 3);
                    if (resolveDef != null)
                        SupportClassSpecializations.ApplyRankedHediff(p, resolveDef, tier);
                    bolstered++;
                }
            }

            int stunTicks = 150 + 35 * pwr + Mathf.RoundToInt(15f * Mathf.Min(6f, maxConsumedSeverity));
            for (int i = 0; i < pawns.Count; i++)
            {
                var enemy = pawns[i];
                if (enemy == null || enemy.Dead || enemy == body || !enemy.HostileTo(body)) continue;
                if ((enemy.Position - body.Position).LengthHorizontal <= enemyRadius)
                {
                    enemy.stances?.stunner?.StunFor(stunTicks, body, addBattleLog: false, showMote: false);
                    stunned++;
                }
            }

            magic.Mana.CurLevel -= cost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, FinaleCooldownKey, 2700);
            SupportClassSpecializations.ThrowGlow(body, 2.0f);
            SupportClassSpecializations.Notify(body, () => "TM_BardFinaleCast".Translate(body.LabelShort, bolstered, stunned), MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool ValidConcertTarget(Pawn body, Pawn target)
        {
            if (body?.Map == null || target == null || target == body || target.Dead || !target.Spawned || target.Map != body.Map)
                return false;
            if (target.RaceProps?.Humanlike != true || (target.Position - body.Position).LengthHorizontal > 13f)
                return false;
            if (target.IsPrisonerOfColony) return true;
            return target.Faction != null && target.Faction != body.Faction && !target.Faction.HostileTo(body.Faction);
        }

        public static bool TryDiplomaticPerformance(Pawn body, Pawn target, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsBard, out owner, out _))
                return false;
            var magic = owner.GetCompAbilityUserMagic();
            if (magic?.Mana == null || !ValidConcertTarget(body, target))
            {
                SupportClassSpecializations.Notify(body, () => "TM_BardConcertInvalidTarget".Translate(), MessageTypeDefOf.RejectInput);
                return false;
            }
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, ConcertCooldownKey) > 0)
                return false;

            int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Entertain, "_eff");
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BardTraining, "_pwr");
            float cost = Mathf.Max(0.10f, 0.25f * (1f - 0.06f * eff));
            if (magic.Mana.CurLevel < cost) return false;

            magic.Mana.CurLevel -= cost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, ConcertCooldownKey, 7200);
            SupportClassSpecializations.ThrowGlow(target, 1.3f);

            if (target.IsPrisonerOfColony)
            {
                if (target.InMentalState)
                {
                    SupportClassSpecializations.RecoverMentalStateSafely(target);
                }
                float socialFactor = body.def?.statBases != null ? Mathf.Max(0.8f, body.GetStatValue(StatDefOf.SocialImpact, false)) : 1f;
                float reduction = (1.5f + 0.5f * pwr) * socialFactor;
                float actualReduced = 0f;
                if (target.guest != null && target.guest.resistance > 0f)
                {
                    actualReduced = Mathf.Min(target.guest.resistance, reduction);
                    target.guest.resistance -= actualReduced;
                }
                SupportClassSpecializations.TryGiveThought(target, "TM_BardCaptiveSongTD", body);
                SupportClassSpecializations.Notify(body,
                    () => "TM_BardConcertPrisonerDone".Translate(body.LabelShort, target.LabelShort, actualReduced.ToString("0.0")),
                    MessageTypeDefOf.PositiveEvent);
                return true;
            }

            var envoyDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_BardEnvoyHD");
            if (envoyDef != null)
                SupportClassSpecializations.ApplyRankedHediff(body, envoyDef, pwr);
            SupportClassSpecializations.TryGiveThought(target, "TM_EntertainedTD", body);
            if (GameComponent_SupportSpecializations.CurrentState.TryClaimBardGoodwillToday(target.Faction))
            {
                int goodwill = 2 + Mathf.Clamp(pwr, 0, 2);
                target.Faction.TryAffectGoodwillWith(body.Faction, goodwill, canSendMessage: Current.ProgramState == ProgramState.Playing, canSendHostilityLetter: false);
            }
            SupportClassSpecializations.Notify(body,
                () => "TM_BardConcertEnvoyDone".Translate(body.LabelShort, target.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            if (!SupportClassSpecializations.ResolveMagicOwner(actor, ClassIdentity.IsBard, out var owner, out var magic))
                yield break;

            bool hasEntertain = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_Entertain, d => d.MagicPowersB);
            bool hasInspire = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_Inspire, d => d.MagicPowersB);
            bool hasHymn = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_BattleHymn, d => d.MagicPowersB);

            if (hasEntertain || hasHymn)
            {
                var state = GameComponent_SupportSpecializations.CurrentState;
                var current = state.GetBardCadence(owner);
                yield return new Command_Action
                {
                    defaultLabel = "TM_BardRepertoireLabel".Translate(CadenceShortLabel(current)),
                    defaultDesc = "TM_BardRepertoireDesc".Translate(CadenceFullLabel(current)),
                    icon = SupportClassSpecializations.Icon("bard_repertoire"),
                    action = () =>
                    {
                        var options = new List<FloatMenuOption>();
                        foreach (BardCadence mode in Enum.GetValues(typeof(BardCadence)))
                        {
                            var captured = mode;
                            string label = CadenceFullLabel(captured) + (captured == current ? " ✓" : "");
                            options.Add(new FloatMenuOption(label, () =>
                            {
                                state.SetBardCadence(owner, captured);
                                SupportClassSpecializations.Notify(actor,
                                    () => "TM_BardRepertoireChanged".Translate(actor.LabelShort, CadenceShortLabel(captured)),
                                    MessageTypeDefOf.NeutralEvent);
                            }));
                        }
                        Find.WindowStack?.Add(new FloatMenu(options));
                    }
                };
            }

            if (hasInspire || SupportClassSpecializations.EffectiveStage(owner, "rwom.bard") >= InitiationStage.Adept)
            {
                int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Entertain, "_eff");
                float cost = Mathf.Max(0.10f, 0.25f * (1f - 0.06f * eff));
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, ConcertCooldownKey, out disabled)) { }
                else SupportClassSpecializations.CheckMana(magic, cost, out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = false,
                    validator = t => ValidConcertTarget(actor, t.Thing as Pawn)
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_BardConcertLabel".Translate(),
                    "TM_BardConcertDesc".Translate(),
                    SupportClassSpecializations.Icon("bard_concert"),
                    tp,
                    t => { if (t.Thing is Pawn p) TryDiplomaticPerformance(actor, p, owner); },
                    disabled);
            }

            if (hasHymn)
            {
                int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_BattleHymn, "_eff");
                float cost = Mathf.Max(0.08f, 0.20f * (1f - 0.06f * eff));
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, FinaleCooldownKey, out disabled)) { }
                else if (!SupportClassSpecializations.CheckMana(magic, cost, out disabled)) { }
                else if (!HasHymnReadyForFinale(actor, owner)) disabled = "TM_BardFinaleNeedHymn".Translate();

                var cmd = new Command_Action
                {
                    defaultLabel = "TM_BardFinaleLabel".Translate(),
                    defaultDesc = "TM_BardFinaleDesc".Translate(),
                    icon = SupportClassSpecializations.Icon("bard_finale"),
                    action = () => TryFinale(actor, owner)
                };
                if (!string.IsNullOrEmpty(disabled)) cmd.Disable(disabled);
                yield return cmd;
            }
        }
    }

    // ==================== 2. PRIEST ====================
    public static class PriestSupportSystem
    {
        public const string WardCooldownKey = "priest.ward";
        public const string PrayerCooldownKey = "priest.prayer";

        public static HediffDef WardDef(PriestWardKind kind)
            => DefDatabase<HediffDef>.GetNamedSilentFail(kind == PriestWardKind.Purity ? "TM_PriestWardPurityHD" : "TM_PriestWardLifeHD");

        public static string WardLabel(PriestWardKind kind)
            => (kind == PriestWardKind.Purity ? "TM_PriestWardType_Purity" : "TM_PriestWardType_Life").Translate();

        public static int MaxActiveWards(Pawn owner)
        {
            var stage = SupportClassSpecializations.EffectiveStage(owner, "rwom.priest");
            if (stage >= InitiationStage.Master || SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_BestowMight, d => d.MagicPowersPR))
                return 3;
            if (stage >= InitiationStage.Adept || SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_HealingCircle, d => d.MagicPowersPR))
                return 2;
            return 1;
        }

        public static List<(Pawn pawn, Hediff ward)> ActiveWardsFor(Pawn owner)
        {
            var result = new List<(Pawn, Hediff)>();
            if (owner == null) return result;
            var lifeDef = WardDef(PriestWardKind.Life);
            var purityDef = WardDef(PriestWardKind.Purity);
            var maps = Current.Game?.Maps;
            if (maps == null) return result;

            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m]?.mapPawns?.AllPawnsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    var p = pawns[i];
                    var hediffs = p?.health?.hediffSet?.hediffs;
                    if (hediffs == null || p.Dead) continue;
                    for (int h = 0; h < hediffs.Count; h++)
                    {
                        var hd = hediffs[h];
                        if ((hd.def == lifeDef || hd.def == purityDef)
                            && hd.TryGetComp<HediffComp_PriestWard>()?.priestPawn == owner)
                        {
                            result.Add((p, hd));
                        }
                    }
                }
            }
            return result;
        }

        public static bool ValidFriendlyTarget(Pawn body, Pawn target, float maxRange)
        {
            if (body == null || target == null || target.Dead || target.health?.hediffSet == null) return false;
            if (body.Map != null && (target.Map != body.Map || (target.Position - body.Position).LengthHorizontal > maxRange))
                return false;
            if (TM_Calc.IsUndead(target)) return false;
            return target == body || target.Faction == body.Faction || target.IsPrisonerOfColony
                || (target.Faction != null && body.Faction != null && !target.Faction.HostileTo(body.Faction));
        }

        public static bool TryBestowWard(Pawn body, Pawn target, PriestWardKind? overrideKind = null, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsPriest, out owner, out _))
                return false;
            var magic = owner.GetCompAbilityUserMagic();
            if (magic?.Mana == null || !ValidFriendlyTarget(body, target, 21f)) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, WardCooldownKey) > 0)
                return false;

            int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_AdvancedHeal, "_eff");
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_AdvancedHeal, "_pwr");
            float cost = Mathf.Max(0.06f, 0.15f * (1f - 0.06f * eff));
            if (magic.Mana.CurLevel < cost) return false;

            var kind = overrideKind ?? GameComponent_SupportSpecializations.CurrentState.GetPriestWardMode(owner);
            var def = WardDef(kind);
            if (def == null) return false;

            // Remove any prior ward from this priest on the same target
            foreach (var hd in target.health.hediffSet.hediffs.ToList())
            {
                if (hd.TryGetComp<HediffComp_PriestWard>()?.priestPawn == owner)
                    target.health.RemoveHediff(hd);
            }

            // Enforce max active wards cap by retiring the oldest active ward
            int maxWards = MaxActiveWards(owner);
            var active = ActiveWardsFor(owner);
            while (active.Count >= maxWards)
            {
                var oldest = active[0];
                oldest.pawn.health.RemoveHediff(oldest.ward);
                active.RemoveAt(0);
            }

            var ward = HediffMaker.MakeHediff(def, target);
            ward.Severity = 0.5f + pwr;
            if (ward.TryGetComp<HediffComp_PriestWard>() is HediffComp_PriestWard comp)
                comp.priestPawn = owner;
            target.health.AddHediff(ward);

            magic.Mana.CurLevel -= cost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, WardCooldownKey, 600);
            SupportClassSpecializations.ThrowGlow(target, 1.4f);
            SupportClassSpecializations.Notify(body,
                () => "TM_PriestWardApplied".Translate(body.LabelShort, WardLabel(kind), target.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TryInterceptWardOfLife(Pawn victim, ref DamageInfo dinfo)
        {
            if (victim?.health?.hediffSet == null || victim.Dead || dinfo.Def == null || dinfo.Amount <= 0f)
                return false;
            if (!dinfo.Def.harmsHealth && !dinfo.Def.ExternalViolenceFor(victim) && !dinfo.Def.isExplosive)
                return false;

            var lifeDef = WardDef(PriestWardKind.Life);
            if (lifeDef == null) return false;
            var ward = victim.health.hediffSet.GetFirstHediffOfDef(lifeDef);
            if (ward == null) return false;

            // Trigger on heavy hits (>= 10 dmg) or hits when already heavily injured
            bool criticalHealth = victim.health.summaryHealth?.SummaryHealthPercent < 0.55f;
            if (dinfo.Amount < 10f && !criticalHealth) return false;

            int rank = Mathf.Clamp(Mathf.FloorToInt(ward.Severity), 0, 3);
            float factor = Mathf.Clamp(0.40f - 0.06f * rank, 0.18f, 0.40f); // absorbs 60%..78%
            dinfo.SetAmount(dinfo.Amount * factor);

            // Seal up to 2 bleeding wounds immediately
            var bleeds = victim.health.hediffSet.hediffs
                .OfType<Hediff_Injury>()
                .Where(inj => inj.Bleeding)
                .OrderByDescending(inj => inj.BleedRate)
                .Take(2)
                .ToList();
            foreach (var inj in bleeds)
            {
                inj.Tended(1f, 1f);
                inj.Heal(6f + 2f * rank);
            }

            victim.health.RemoveHediff(ward);
            var graceDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PriestGraceHD");
            if (graceDef != null)
                SupportClassSpecializations.ApplyRankedHediff(victim, graceDef, rank);

            SupportClassSpecializations.ThrowGlow(victim, 2.0f);
            SupportClassSpecializations.Notify(victim,
                () => "TM_PriestWardTriggered".Translate(victim.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TryPrayerOfRelief(Pawn body, Pawn target, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsPriest, out owner, out _))
                return false;
            var magic = owner.GetCompAbilityUserMagic();
            if (magic?.Mana == null || !ValidFriendlyTarget(body, target, 19f)) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, PrayerCooldownKey) > 0)
                return false;

            int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Purify, "_eff");
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Purify, "_pwr");
            float cost = Mathf.Max(0.10f, 0.22f * (1f - 0.06f * eff));
            if (magic.Mana.CurLevel < cost) return false;

            // Remove food poisoning and hangover/nausea
            foreach (var hd in target.health.hediffSet.hediffs.ToList())
            {
                string dn = hd.def?.defName;
                if (hd.def == HediffDefOf.FoodPoisoning || dn == "FoodPoisoning" || dn == "Hangover" || dn == "CryptosleepSickness")
                {
                    target.health.RemoveHediff(hd);
                }
                else if (dn != null && dn.Contains("ToxicBuildup"))
                {
                    hd.Severity = Mathf.Max(0f, hd.Severity - (0.15f + 0.05f * pwr));
                }
            }

            // Soothe chemical withdrawal strain by topping up non-Luciferium chemical need slightly if starving
            if (target.needs?.AllNeeds != null)
            {
                for (int i = 0; i < target.needs.AllNeeds.Count; i++)
                {
                    if (target.needs.AllNeeds[i] is Need_Chemical chem && chem.def?.defName != "Chemical_Luciferium" && chem.CurLevel < 0.35f)
                    {
                        chem.CurLevel = Mathf.Min(0.50f, chem.CurLevel + 0.25f + 0.05f * pwr);
                    }
                }
            }

            var reliefDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PriestReliefHD");
            if (reliefDef != null)
                SupportClassSpecializations.ApplyRankedHediff(target, reliefDef, pwr);
            SupportClassSpecializations.TryGiveThought(target, "TM_PriestReliefTD", body);

            magic.Mana.CurLevel -= cost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, PrayerCooldownKey, 2100);
            SupportClassSpecializations.ThrowGlow(target, 1.3f);
            SupportClassSpecializations.Notify(body,
                () => "TM_PriestPrayerApplied".Translate(body.LabelShort, target.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static void ApplyHealingCircleSanctuary(Pawn caster, Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || pawn.Dead) return;
            bool isUndead = TM_Calc.IsUndead(pawn);
            bool isHostileAnomaly = pawn.RaceProps?.IsAnomalyEntity == true && (caster == null || pawn.HostileTo(caster));
            if (isUndead || isHostileAnomaly)
            {
                var aweDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PriestHallowedAweHD");
                if (aweDef != null && (caster == null || pawn.HostileTo(caster) || isUndead))
                    SupportClassSpecializations.ApplyRankedHediff(pawn, aweDef, 0);
                return;
            }

            if (caster == null || pawn.Faction == caster.Faction || pawn.IsPrisoner
                || (pawn.Faction != null && caster.Faction != null && !pawn.Faction.HostileTo(caster.Faction)))
            {
                var sanctuaryDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PriestSanctuaryHD");
                if (sanctuaryDef != null)
                    SupportClassSpecializations.ApplyRankedHediff(pawn, sanctuaryDef, 0);
            }
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            if (!SupportClassSpecializations.ResolveMagicOwner(actor, ClassIdentity.IsPriest, out var owner, out var magic))
                yield break;

            var state = GameComponent_SupportSpecializations.CurrentState;
            var mode = state.GetPriestWardMode(owner);
            var activeWards = ActiveWardsFor(owner);
            int maxWards = MaxActiveWards(owner);
            var wardIcon = SupportClassSpecializations.Icon("priest_ward");

            yield return new Command_Action
            {
                defaultLabel = "TM_PriestWardModeLabel".Translate(WardLabel(mode), activeWards.Count, maxWards),
                defaultDesc = "TM_PriestWardModeDesc".Translate(WardLabel(mode), activeWards.Count, maxWards),
                icon = wardIcon,
                action = () =>
                {
                    var options = new List<FloatMenuOption>();
                    foreach (PriestWardKind k in Enum.GetValues(typeof(PriestWardKind)))
                    {
                        var captured = k;
                        string label = WardLabel(captured) + (captured == mode ? " ✓" : "");
                        options.Add(new FloatMenuOption(label, () => state.SetPriestWardMode(owner, captured)));
                    }
                    foreach (var pair in ActiveWardsFor(owner))
                    {
                        var targetPawn = pair.pawn;
                        var wardHd = pair.ward;
                        options.Add(new FloatMenuOption(
                            "TM_PriestWardDismissOne".Translate($"{targetPawn.LabelShort} ({wardHd.LabelCap})"),
                            () => targetPawn.health?.RemoveHediff(wardHd)));
                    }
                    if (activeWards.Count > 1)
                    {
                        options.Add(new FloatMenuOption("TM_PriestWardDismissAll".Translate(), () =>
                        {
                            foreach (var pair in ActiveWardsFor(owner))
                                pair.pawn.health?.RemoveHediff(pair.ward);
                        }));
                    }
                    Find.WindowStack?.Add(new FloatMenu(options));
                }
            };

            {
                int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_AdvancedHeal, "_eff");
                float cost = Mathf.Max(0.06f, 0.15f * (1f - 0.06f * eff));
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, WardCooldownKey, out disabled)) { }
                else SupportClassSpecializations.CheckMana(magic, cost, out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = true,
                    validator = t => ValidFriendlyTarget(actor, t.Thing as Pawn, 21f)
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_PriestWardCastLabel".Translate(WardLabel(mode)),
                    "TM_PriestWardCastDesc".Translate(WardLabel(mode), maxWards),
                    wardIcon,
                    tp,
                    t => { if (t.Thing is Pawn p) TryBestowWard(actor, p, mode, owner); },
                    disabled);
            }

            if (SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_Purify, d => d.MagicPowersPR))
            {
                int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Purify, "_eff");
                float cost = Mathf.Max(0.10f, 0.22f * (1f - 0.06f * eff));
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, PrayerCooldownKey, out disabled)) { }
                else SupportClassSpecializations.CheckMana(magic, cost, out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = true,
                    validator = t => ValidFriendlyTarget(actor, t.Thing as Pawn, 19f)
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_PriestPrayerLabel".Translate(),
                    "TM_PriestPrayerDesc".Translate(),
                    SupportClassSpecializations.Icon("priest_prayer"),
                    tp,
                    t => { if (t.Thing is Pawn p) TryPrayerOfRelief(actor, p, owner); },
                    disabled);
            }
        }
    }

    // ==================== 3. EMPATH ====================
    public static class EmpathSupportSystem
    {
        public const string CalmCooldownKey = "empath.calm";
        public const string BurdenCooldownKey = "empath.burden";
        public const string KindleCooldownKey = "empath.kindle";
        public const string SurgeCooldownKey = "empath.surge";

        private static Need_Mood EmpathMood(Pawn body, Pawn owner)
            => body?.needs?.mood ?? owner?.needs?.mood;

        private static bool CheckMood(Need_Mood mood, float minRequired, out string disabledReason)
        {
            if (mood == null || mood.CurLevel < minRequired)
            {
                int pct = Mathf.RoundToInt(minRequired * 100f);
                disabledReason = LanguageDatabase.activeLanguage != null
                    ? "TM_SupportNotEnoughMood".Translate(pct)
                    : $"Mood < {pct}%";
                return false;
            }
            disabledReason = null;
            return true;
        }

        public static bool ValidCalmTarget(Pawn body, Pawn target)
        {
            if (body == null || target == null || target == body || target.Dead || !target.InMentalState) return false;
            if (body.Map != null && (target.Map != body.Map || (target.Position - body.Position).LengthHorizontal > 17f))
                return false;
            // Allow calming colonists, slaves, prisoners, colony animals, and non-hostile-faction guests
            return target.Faction == body.Faction || target.IsPrisonerOfColony || target.IsSlaveOfColony
                || (target.Faction != null && body.Faction != null && !target.Faction.HostileTo(body.Faction));
        }

        public static bool TryCalmBreak(Pawn body, Pawn target, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsEmpath, out owner, out _))
                return false;
            var mood = EmpathMood(body, owner);
            int rank = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Empathy, "_pwr");
            float cost = Mathf.Clamp(0.22f - 0.02f * rank, 0.14f, 0.22f);
            if (mood == null || mood.CurLevel < Mathf.Max(0.25f, cost + 0.05f)) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, CalmCooldownKey) > 0)
                return false;
            if (!ValidCalmTarget(body, target))
            {
                SupportClassSpecializations.Notify(body, () => "TM_EmpathCalmNeedBreak".Translate(), MessageTypeDefOf.RejectInput);
                return false;
            }

            SupportClassSpecializations.RecoverMentalStateSafely(target);
            mood.CurLevel = Mathf.Max(0.02f, mood.CurLevel - cost);
            SupportClassSpecializations.TryGiveThought(target, "TM_EmpathSoothingTD", body);
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, CalmCooldownKey, 3600);
            SupportClassSpecializations.ThrowGlow(target, 1.5f);
            SupportClassSpecializations.Notify(body,
                () => "TM_EmpathCalmSuccess".Translate(body.LabelShort, target.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static Thought_Memory FindHeaviestNegativeMemory(Pawn target)
        {
            var memories = target?.needs?.mood?.thoughts?.memories?.Memories;
            if (memories == null) return null;
            Thought_Memory worst = null;
            float worstOffset = -4.99f;
            for (int i = 0; i < memories.Count; i++)
            {
                var mem = memories[i];
                if (mem?.def == null || mem.def.defName == "TM_EmpathSharedBurdenTD") continue;
                float offset = mem.MoodOffset();
                if (offset < worstOffset)
                {
                    worstOffset = offset;
                    worst = mem;
                }
            }
            return worst;
        }

        public static bool TryShareBurden(Pawn body, Pawn target, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsEmpath, out owner, out _))
                return false;
            if (target == null || target == body || target.Dead || target.Faction != body?.Faction) return false;
            if (body.Map != null && (target.Map != body.Map || (target.Position - body.Position).LengthHorizontal > 17f))
                return false;
            var mood = EmpathMood(body, owner);
            if (mood == null || mood.CurLevel < 0.25f) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, BurdenCooldownKey) > 0)
                return false;

            var worst = FindHeaviestNegativeMemory(target);
            if (worst == null)
            {
                SupportClassSpecializations.Notify(body, () => "TM_EmpathBurdenNone".Translate(target.LabelShort), MessageTypeDefOf.RejectInput);
                return false;
            }

            string rawLabel = worst.def?.stages?.FirstOrDefault()?.label ?? worst.def?.label ?? worst.def?.defName ?? "grief";
            target.needs.mood.thoughts.memories.RemoveMemory(worst);
            SupportClassSpecializations.TryGiveThought(target, "TM_EmpathBurdenLiftedTD", body);
            SupportClassSpecializations.TryGiveThought(body, "TM_EmpathSharedBurdenTD", target);
            mood.CurLevel = Mathf.Max(0.05f, mood.CurLevel - 0.12f);

            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, BurdenCooldownKey, 5400);
            SupportClassSpecializations.ThrowGlow(target, 1.3f);
            SupportClassSpecializations.Notify(body,
                () => "TM_EmpathBurdenSuccess".Translate(body.LabelShort, target.LabelShort, rawLabel.CapitalizeFirst()),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TryKindlePassion(Pawn body, Pawn target, SkillDef chosenSkill, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsEmpath, out owner, out _))
                return false;
            if (target == null || target == body || target.Dead || target.skills == null || chosenSkill == null) return false;
            if (target.Faction != body?.Faction) return false;
            if (body.Map != null && (target.Map != body.Map || (target.Position - body.Position).LengthHorizontal > 16f))
                return false;

            var rec = target.skills.GetSkill(chosenSkill);
            if (rec == null || GameComponent_SupportSpecializations.IsSkillDisabledSafely(rec) || rec.passion >= Passion.Major) return false;

            var mood = EmpathMood(body, owner);
            if (mood == null || mood.CurLevel < 0.35f) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, KindleCooldownKey) > 0)
                return false;

            int rank = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_HarvestPassion, "_pwr");
            GameComponent_SupportSpecializations.CurrentState.RegisterKindledPassion(owner, target, chosenSkill, 180000);
            var buffDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_EmpathKindledPassionHD");
            if (buffDef != null)
                SupportClassSpecializations.ApplyRankedHediff(target, buffDef, rank);

            mood.CurLevel = Mathf.Max(0.05f, mood.CurLevel - 0.22f);
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, KindleCooldownKey, 60000);
            SupportClassSpecializations.ThrowGlow(target, 1.5f);
            SupportClassSpecializations.Notify(body,
                () => "TM_EmpathKindleSuccess".Translate(body.LabelShort, target.LabelShort, chosenSkill.LabelCap),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TrySymbioticSurge(Pawn host, Pawn symbiote)
        {
            if (host == null || host.Dead || symbiote == null || symbiote.Dead) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(symbiote, SurgeCooldownKey) > 0)
                return false;
            var mood = symbiote.needs?.mood;
            if (mood != null)
            {
                if (mood.CurLevel < 0.15f) return false;
                mood.CurLevel = Mathf.Max(0.02f, mood.CurLevel - 0.10f);
            }

            host.stances?.stunner?.StopStun();
            var surgeDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_SymbiosisSurgeHD");
            if (surgeDef != null)
                SupportClassSpecializations.ApplyRankedHediff(host, surgeDef, 0);

            GameComponent_SupportSpecializations.CurrentState.SetCooldown(symbiote, SurgeCooldownKey, 1800);
            SupportClassSpecializations.ThrowGlow(host, 1.6f);
            SupportClassSpecializations.Notify(host,
                () => "TM_SymbiosisSurgeApplied".Translate(symbiote.LabelShort, host.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TrySeverSymbiosis(Pawn symbiote, Pawn host, bool applyBacklash = false)
        {
            if (symbiote == null && host == null) return false;
            if (symbiote?.health?.hediffSet != null && TorannMagicDefOf.TM_OutOfBodyHD != null)
            {
                var bodyHd = symbiote.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_OutOfBodyHD);
                if (bodyHd != null) symbiote.health.RemoveHediff(bodyHd);
            }
            if (host?.health?.hediffSet != null && TorannMagicDefOf.TM_SymbiosisHD != null)
            {
                var hostHd = host.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_SymbiosisHD);
                if (hostHd != null) host.health.RemoveHediff(hostHd);
            }
            if (applyBacklash && symbiote != null && !symbiote.Dead)
            {
                TriggerSymbiosisBacklash(symbiote);
            }
            return true;
        }

        public static void TriggerSymbiosisBacklash(Pawn symbiote)
        {
            if (symbiote?.health?.hediffSet == null || symbiote.Dead) return;
            if (TorannMagicDefOf.TM_OutOfBodyHD != null)
            {
                var bodyHd = symbiote.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_OutOfBodyHD);
                if (bodyHd != null) symbiote.health.RemoveHediff(bodyHd);
            }
            var backlashDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_SymbiosisBacklashHD");
            if (backlashDef != null)
                SupportClassSpecializations.ApplyRankedHediff(symbiote, backlashDef, 0);
            SupportClassSpecializations.Notify(symbiote,
                () => "TM_SymbiosisBacklashSaved".Translate(symbiote.LabelShort),
                MessageTypeDefOf.NeutralEvent);
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            if (actor == null || actor.Dead) yield break;

            // Symbiosis interactive controls on either the Host or the linked Empath body!
            if (actor.health?.hediffSet != null)
            {
                Pawn symbiote = null;
                Pawn host = null;
                if (TorannMagicDefOf.TM_SymbiosisHD != null
                    && actor.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_SymbiosisHD)?.TryGetComp<HediffComp_SymbiosisHost>() is HediffComp_SymbiosisHost hostComp
                    && hostComp.symbiote != null)
                {
                    host = actor;
                    symbiote = hostComp.symbiote;
                }
                else if (TorannMagicDefOf.TM_OutOfBodyHD != null
                    && actor.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_OutOfBodyHD)?.TryGetComp<HediffComp_SymbiosisCaster>() is HediffComp_SymbiosisCaster casterComp
                    && casterComp.symbiosisHost != null)
                {
                    symbiote = actor;
                    host = casterComp.symbiosisHost;
                }

                if (symbiote != null && host != null)
                {
                    string surgeDisabled = null;
                    if (!SupportClassSpecializations.CheckCooldown(actor, symbiote, SurgeCooldownKey, out surgeDisabled)) { }
                    else CheckMood(symbiote.needs?.mood, 0.15f, out surgeDisabled);

                    var surgeCmd = new Command_Action
                    {
                        defaultLabel = "TM_SymbiosisSurgeLabel".Translate(),
                        defaultDesc = "TM_SymbiosisSurgeDesc".Translate(),
                        icon = SupportClassSpecializations.Icon("empath_kindle"),
                        action = () => TrySymbioticSurge(host, symbiote)
                    };
                    if (!string.IsNullOrEmpty(surgeDisabled)) surgeCmd.Disable(surgeDisabled);
                    yield return surgeCmd;

                    yield return new Command_Action
                    {
                        defaultLabel = "TM_SymbiosisSeverLabel".Translate(),
                        defaultDesc = "TM_SymbiosisSeverDesc".Translate(),
                        icon = SupportClassSpecializations.Icon("empath_calm"),
                        action = () => TrySeverSymbiosis(symbiote, host, false)
                    };
                }
            }

            if (!SupportClassSpecializations.ResolveMagicOwner(actor, ClassIdentity.IsEmpath, out var owner, out _))
                yield break;
            if (actor.Downed) yield break;

            var mood = EmpathMood(actor, owner);
            int empRank = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Empathy, "_pwr");
            float calmCost = Mathf.Clamp(0.22f - 0.02f * empRank, 0.14f, 0.22f);

            // 1. Calm Break
            {
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, CalmCooldownKey, out disabled)) { }
                else CheckMood(mood, Mathf.Max(0.25f, calmCost + 0.05f), out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = false,
                    validator = t => ValidCalmTarget(actor, t.Thing as Pawn)
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_EmpathCalmLabel".Translate(),
                    "TM_EmpathCalmDesc".Translate(Mathf.RoundToInt(calmCost * 100f)),
                    SupportClassSpecializations.Icon("empath_calm"),
                    tp,
                    t => { if (t.Thing is Pawn p) TryCalmBreak(actor, p, owner); },
                    disabled);
            }

            // 2. Share Burden (Adept+)
            var stage = SupportClassSpecializations.EffectiveStage(owner, "rwom.empath");
            if (stage >= InitiationStage.Adept || SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_SuppressiveAura))
            {
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, BurdenCooldownKey, out disabled)) { }
                else CheckMood(mood, 0.25f, out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = false,
                    validator = t => t.Thing is Pawn p && p != actor && !p.Dead && p.Faction == actor.Faction && p.RaceProps?.Humanlike == true
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_EmpathBurdenLabel".Translate(),
                    "TM_EmpathBurdenDesc".Translate(),
                    SupportClassSpecializations.Icon("empath_burden"),
                    tp,
                    t => { if (t.Thing is Pawn p) TryShareBurden(actor, p, owner); },
                    disabled);
            }

            // 3. Kindle Passion (Master+)
            if (stage >= InitiationStage.Master || SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_HarvestPassion))
            {
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, KindleCooldownKey, out disabled)) { }
                else CheckMood(mood, 0.35f, out disabled);

                var tp = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetSelf = false,
                    validator = t => t.Thing is Pawn p && p != actor && !p.Dead && p.Faction == actor.Faction
                        && p.skills?.skills?.Any(s => !GameComponent_SupportSpecializations.IsSkillDisabledSafely(s) && s.passion < Passion.Major) == true
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_EmpathKindleLabel".Translate(),
                    "TM_EmpathKindleDesc".Translate(),
                    SupportClassSpecializations.Icon("empath_kindle"),
                    tp,
                    t =>
                    {
                        if (t.Thing is not Pawn p || p.skills == null) return;
                        var options = new List<FloatMenuOption>();
                        foreach (var sk in p.skills.skills.Where(s => !GameComponent_SupportSpecializations.IsSkillDisabledSafely(s) && s.passion < Passion.Major))
                        {
                            var capturedSkill = sk.def;
                            string stars = sk.passion == Passion.Minor ? "🔥 → 🔥🔥" : "— → 🔥";
                            options.Add(new FloatMenuOption($"{capturedSkill.LabelCap} ({stars})",
                                () => TryKindlePassion(actor, p, capturedSkill, owner)));
                        }
                        if (options.Count > 0)
                            Find.WindowStack?.Add(new FloatMenu(options));
                    },
                    disabled);
            }
        }
    }

    // ==================== 4. ENCHANTER ====================
    public static class EnchanterSupportSystem
    {
        public const string ArtificeCooldownKey = "enchanter.artifice";

        public static string RuneLabel(EnchanterRuneKind kind) => kind switch
        {
            EnchanterRuneKind.Fire => "TM_EnchanterRune_Fire".Translate(),
            EnchanterRuneKind.Ice => "TM_EnchanterRune_Ice".Translate(),
            EnchanterRuneKind.Lightning => "TM_EnchanterRune_Lit".Translate(),
            EnchanterRuneKind.Dark => "TM_EnchanterRune_Dark".Translate(),
            EnchanterRuneKind.Aegis => "TM_EnchanterRune_Aegis".Translate(),
            _ => "TM_EnchanterRune_Random".Translate()
        };

        public static HediffDef ResolveEnchantHediff(Pawn owner, out bool isArmor)
        {
            var mode = GameComponent_SupportSpecializations.CurrentState.GetEnchanterRuneMode(owner);
            isArmor = mode == EnchanterRuneKind.Aegis;
            if (isArmor)
                return DefDatabase<HediffDef>.GetNamedSilentFail("TM_ArmorEnchantment_AegisHD");
            return mode switch
            {
                EnchanterRuneKind.Fire => TorannMagicDefOf.TM_WeaponEnchantment_FireHD,
                EnchanterRuneKind.Ice => TorannMagicDefOf.TM_WeaponEnchantment_IceHD,
                EnchanterRuneKind.Lightning => TorannMagicDefOf.TM_WeaponEnchantment_LitHD,
                EnchanterRuneKind.Dark => TorannMagicDefOf.TM_WeaponEnchantment_DarkHD,
                _ => null // null signals native random selection
            };
        }

        public static bool CanEnchantTargetPawn(Pawn owner, Pawn target)
        {
            if (target == null || target.Dead || target.health?.hediffSet == null) return false;
            var mode = GameComponent_SupportSpecializations.CurrentState.GetEnchanterRuneMode(owner);
            if (mode == EnchanterRuneKind.Aegis)
                return target.RaceProps?.Humanlike == true;
            var primary = target.equipment?.Primary;
            return primary != null && (primary.def.IsMeleeWeapon || primary.def.IsRangedWeapon || primary.def.IsWeapon);
        }

        public static bool TryDispelSingleStone(CompAbilityUserMagic magic, Thing stone)
        {
            if (magic?.enchanterStones == null || stone == null) return false;
            if (!magic.enchanterStones.Contains(stone)) return false;
            if (!stone.Destroyed) stone.Destroy(DestroyMode.Vanish);
            magic.enchanterStones.Remove(stone);
            magic.SyncEnchanterStoneControl();
            return true;
        }

        public static bool TryDispelSinglePawnRune(CompAbilityUserMagic magic, Pawn target)
        {
            if (magic == null || target?.health?.hediffSet == null) return false;
            bool removed = false;
            foreach (var hd in target.health.hediffSet.hediffs.ToList())
            {
                var comp = hd.TryGetComp<HediffComp_EnchantedWeapon>();
                if (comp != null && comp.enchanterPawn == magic.Pawn)
                {
                    target.health.RemoveHediff(hd);
                    removed = true;
                }
            }
            magic.weaponEnchants?.RemoveAll(p => p == target);
            magic.SyncEnchantWeaponControl();
            return removed;
        }

        public static int MaxBenches(Pawn owner)
        {
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Transmutate, "_pwr");
            var stage = SupportClassSpecializations.EffectiveStage(owner, "rwom.enchanter");
            return (stage >= InitiationStage.Master || pwr >= 2) ? 2 : 1;
        }

        public static bool ValidArtificeBench(Pawn body, Thing thing)
        {
            if (body == null || thing is not Building b || b.Destroyed || b.Faction != body.Faction) return false;
            if (body.Map != null && (b.Map != body.Map || (b.Position - body.Position).LengthHorizontal > 21f))
                return false;
            return b is Building_WorkTable || b is Building_ResearchBench;
        }

        public static bool TryBindArtifice(Pawn body, Building bench, Pawn owner = null)
        {
            if (owner == null && !SupportClassSpecializations.ResolveMagicOwner(body, ClassIdentity.IsEnchanter, out owner, out _))
                return false;
            var magic = owner.GetCompAbilityUserMagic();
            if (magic?.Mana == null || !ValidArtificeBench(body, bench))
            {
                SupportClassSpecializations.Notify(body, () => "TM_EnchanterArtificeInvalid".Translate(), MessageTypeDefOf.RejectInput);
                return false;
            }
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, ArtificeCooldownKey) > 0)
                return false;

            int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Transmutate, "_eff");
            int pwr = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Transmutate, "_pwr");
            float cost = Mathf.Max(0.10f, 0.25f * (1f - 0.08f * eff));
            if (magic.Mana.CurLevel < cost) return false;

            GameComponent_SupportSpecializations.CurrentState.BindEnchantedBench(owner, bench, pwr, MaxBenches(owner));
            magic.Mana.CurLevel -= cost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, ArtificeCooldownKey, 1800);
            if (bench.Spawned && bench.Map != null && Current.ProgramState == ProgramState.Playing)
                FleckMaker.ThrowLightningGlow(bench.DrawPos, bench.Map, 1.8f);
            SupportClassSpecializations.Notify(body,
                () => "TM_EnchanterArtificeBound".Translate(body.LabelShort, bench.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool TryBoostCraftQuality(Pawn worker, ref QualityCategory quality, float? forcedRoll = null)
        {
            if (worker == null || quality >= QualityCategory.Masterwork) return false;
            var benchThing = worker.CurJob?.targetA.Thing;
            var record = GameComponent_SupportSpecializations.CurrentState.FindActiveBench(benchThing);
            if (record == null) return false;

            float chance = 0.20f + 0.05f * Mathf.Clamp(record.rank, 0, 3); // 20%..35%
            float roll = forcedRoll ?? Rand.Value;
            if (roll >= chance) return false;

            quality = (QualityCategory)Math.Min((int)QualityCategory.Masterwork, (int)quality + 1);
            var boosted = quality;
            SupportClassSpecializations.Notify(worker,
                () => "TM_EnchanterArtificeQualityUp".Translate(record.bench.LabelShort, boosted.GetLabel()),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            if (!SupportClassSpecializations.ResolveMagicOwner(actor, ClassIdentity.IsEnchanter, out var owner, out var magic))
                yield break;

            var state = GameComponent_SupportSpecializations.CurrentState;
            bool hasWeaponEnchant = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_EnchantWeapon, d => d.MagicPowersE);
            bool hasStone = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_EnchanterStone, d => d.MagicPowersE);
            bool hasTransmutate = SupportClassSpecializations.KnowsMagicSpell(owner, TorannMagicDefOf.TM_Transmutate, d => d.MagicPowersE);
            var ownedBenches = state.BenchesOwnedBy(owner).ToList();

            if (hasWeaponEnchant || hasStone || ownedBenches.Count > 0)
            {
                var currentRune = state.GetEnchanterRuneMode(owner);
                yield return new Command_Action
                {
                    defaultLabel = "TM_EnchanterRuneLabel".Translate(RuneLabel(currentRune)),
                    defaultDesc = "TM_EnchanterRuneDesc".Translate(),
                    icon = SupportClassSpecializations.Icon("enchanter_rune"),
                    action = () =>
                    {
                        var options = new List<FloatMenuOption>();
                        if (hasWeaponEnchant)
                        {
                            foreach (EnchanterRuneKind kind in Enum.GetValues(typeof(EnchanterRuneKind)))
                            {
                                var captured = kind;
                                string label = RuneLabel(captured) + (captured == currentRune ? " ✓" : "");
                                options.Add(new FloatMenuOption(label, () =>
                                {
                                    state.SetEnchanterRuneMode(owner, captured);
                                    SupportClassSpecializations.Notify(actor,
                                        () => "TM_EnchanterRuneSelected".Translate(actor.LabelShort, RuneLabel(captured)),
                                        MessageTypeDefOf.NeutralEvent);
                                }));
                            }
                        }
                        if (magic.enchanterStones != null)
                        {
                            foreach (var stone in magic.enchanterStones.Where(s => !s.DestroyedOrNull()).ToList())
                            {
                                var capturedStone = stone;
                                string holderName = (capturedStone.ParentHolder as Pawn_ApparelTracker)?.pawn?.LabelShort
                                    ?? (capturedStone.ParentHolder as Pawn_InventoryTracker)?.pawn?.LabelShort;
                                string info = string.IsNullOrEmpty(holderName) ? capturedStone.LabelCap : $"{capturedStone.LabelCap} ({holderName})";
                                options.Add(new FloatMenuOption("TM_EnchanterDispelStoneItem".Translate(info),
                                    () => TryDispelSingleStone(magic, capturedStone)));
                            }
                        }
                        if (magic.weaponEnchants != null)
                        {
                            foreach (var enchantedPawn in magic.weaponEnchants.Where(p => !p.DestroyedOrNull() && !p.Dead).ToList())
                            {
                                var capturedPawn = enchantedPawn;
                                options.Add(new FloatMenuOption("TM_EnchanterDispelPawnItem".Translate(capturedPawn.LabelShort),
                                    () => TryDispelSinglePawnRune(magic, capturedPawn)));
                            }
                        }
                        foreach (var b in state.BenchesOwnedBy(owner).ToList())
                        {
                            var capturedBench = b.bench;
                            options.Add(new FloatMenuOption("TM_EnchanterDispelBenchItem".Translate(capturedBench.LabelCap),
                                () => state.UnbindEnchantedBench(capturedBench)));
                        }
                        if (options.Count > 0)
                            Find.WindowStack?.Add(new FloatMenu(options));
                    }
                };
            }

            if (hasTransmutate)
            {
                int eff = SupportClassSpecializations.MagicSkillRank(owner, TorannMagicDefOf.TM_Transmutate, "_eff");
                float cost = Mathf.Max(0.10f, 0.25f * (1f - 0.08f * eff));
                string disabled = null;
                if (!SupportClassSpecializations.CheckCooldown(actor, owner, ArtificeCooldownKey, out disabled)) { }
                else SupportClassSpecializations.CheckMana(magic, cost, out disabled);

                int maxB = MaxBenches(owner);
                var tp = new TargetingParameters
                {
                    canTargetPawns = false,
                    canTargetBuildings = true,
                    canTargetSelf = false,
                    validator = t => ValidArtificeBench(actor, t.Thing)
                };
                yield return SupportClassSpecializations.MakeTargetCommand(
                    "TM_EnchanterArtificeLabel".Translate(),
                    "TM_EnchanterArtificeDesc".Translate(maxB),
                    SupportClassSpecializations.Icon("enchanter_artifice"),
                    tp,
                    t => { if (t.Thing is Building b) TryBindArtifice(actor, b, owner); },
                    disabled);
            }
        }
    }

    // ==================== 5. COMMANDER ====================
    public static class CommanderSupportSystem
    {
        public const string FocusCooldownKey = "commander.focus";

        public static bool ValidFocusTarget(Pawn commanderBody, Pawn target)
        {
            if (commanderBody == null || target == null || target == commanderBody || target.Dead) return false;
            if (!target.HostileTo(commanderBody)) return false;
            if (commanderBody.Map != null)
            {
                if (target.Map != commanderBody.Map || (target.Position - commanderBody.Position).LengthHorizontal > 32f)
                    return false;
                if (commanderBody.Spawned && target.Spawned && !GenSight.LineOfSight(commanderBody.Position, target.Position, commanderBody.Map))
                    return false;
            }
            return true;
        }

        public static bool TryFocusFire(Pawn body, Pawn target, Pawn owner = null)
        {
            owner ??= CommanderMartialPath.Owner(body);
            if (owner == null || body == null || !ValidFocusTarget(body, target))
            {
                SupportClassSpecializations.Notify(body, () => "TM_CommanderFocusInvalid".Translate(), MessageTypeDefOf.RejectInput);
                return false;
            }
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, FocusCooldownKey) > 0)
                return false;

            var might = owner.GetCompAbilityUserMight();
            if (might?.Stamina == null || might.Stamina.CurLevel < 0.15f) return false;

            var markDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_CommanderFocusMarkHD");
            var spotterDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_CommanderSpotterBuffHD");
            if (markDef == null) return false;

            int rank = 0;
            var path = CommanderMartialPath.Path(owner);
            if (path != null)
                rank = Mathf.Clamp((CommanderMartialPath.Existing(path)?.SignalsRank ?? 1) - 1, 0, 3);
            else if (might.ExistingMightData != null && TorannMagicDefOf.TM_StayAlert != null)
                rank = Mathf.Clamp(might.MightData.MightPowerSkill_StayAlert?.FirstOrDefault()?.level ?? 0, 0, 3);

            // Clear any existing focus mark on the map so only one priority target is highlighted at a time
            if (body.Map?.mapPawns?.AllPawnsSpawned != null)
            {
                var all = body.Map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    var oldMark = all[i]?.health?.hediffSet?.GetFirstHediffOfDef(markDef);
                    if (oldMark != null) all[i].health.RemoveHediff(oldMark);
                }
            }

            SupportClassSpecializations.ApplyRankedHediff(target, markDef, rank);

            if (spotterDef != null && body.Map?.mapPawns?.AllPawnsSpawned != null)
            {
                var all = body.Map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    var ally = all[i];
                    if (ally != null && !ally.Dead && ally.Faction == body.Faction && ally.RaceProps?.Humanlike == true
                        && (ally.Position - body.Position).LengthHorizontal <= 22f)
                    {
                        SupportClassSpecializations.ApplyRankedHediff(ally, spotterDef, rank);
                    }
                }
            }

            might.Stamina.CurLevel -= 0.15f;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, FocusCooldownKey, 1500);
            SupportClassSpecializations.ThrowGlow(target, 1.5f);
            SupportClassSpecializations.Notify(body,
                () => "TM_CommanderFocusApplied".Translate(body.LabelShort, target.LabelShort),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            var owner = CommanderMartialPath.Owner(actor);
            if (owner == null || actor == null || actor.Dead || actor.Downed) yield break;
            var path = CommanderMartialPath.Path(owner);
            if (path != null && path.Stage < InitiationStage.Adept) yield break;

            var might = owner.GetCompAbilityUserMight();
            string disabled = null;
            if (!SupportClassSpecializations.CheckCooldown(actor, owner, FocusCooldownKey, out disabled)) { }
            else if (might?.Stamina == null || might.Stamina.CurLevel < 0.15f)
            {
                disabled = LanguageDatabase.activeLanguage != null
                    ? "TM_SupportNotEnoughStamina".Translate(15)
                    : "Stamina < 15";
            }

            var tp = new TargetingParameters
            {
                canTargetPawns = true,
                canTargetBuildings = false,
                canTargetSelf = false,
                validator = t => ValidFocusTarget(actor, t.Thing as Pawn)
            };
            yield return SupportClassSpecializations.MakeTargetCommand(
                "TM_CommanderFocusLabel".Translate(),
                "TM_CommanderFocusDesc".Translate(),
                SupportClassSpecializations.Icon("commander_focus"),
                tp,
                t => { if (t.Thing is Pawn p) TryFocusFire(actor, p, owner); },
                disabled);
        }
    }

    // ==================== 6. APOTHECARY ====================
    public static class ApothecarySupportSystem
    {
        public const string BrewCooldownKey = "apothecary.brew";
        public const float HerbCost = 20f;
        public const float StaminaCost = 0.15f;

        public static bool TryBrewInfusion(Pawn body, Pawn owner = null)
        {
            owner ??= ApothecaryMartialPath.Owner(body);
            if (owner == null || body == null || body.Dead) return false;
            if (GameComponent_SupportSpecializations.CurrentState.CooldownRemainingTicks(owner, BrewCooldownKey) > 0)
                return false;

            var stock = ApothecaryMartialPath.Stock(owner) ?? ApothecaryMartialPath.Stock(body);
            if (stock == null || stock.Severity < HerbCost) return false;

            var might = owner.GetCompAbilityUserMight();
            if (might?.Stamina == null || might.Stamina.CurLevel < StaminaCost) return false;

            var buffDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ApothecaryInfusionHD");
            if (buffDef == null) return false;

            int rank = 0;
            if (might.ExistingMightData != null)
                rank = Mathf.Clamp(might.MightData.MightPowerSkill_Herbalist?.FirstOrDefault()?.level ?? 0, 0, 3);

            var recipients = new List<Pawn> { body };
            if (body.Map?.mapPawns?.AllPawnsSpawned != null)
            {
                int maxAllies = 5 + 2 * rank;
                var nearby = body.Map.mapPawns.AllPawnsSpawned
                    .Where(p => p != null && p != body && !p.Dead && p.RaceProps?.Humanlike == true
                        && p.Faction == body.Faction && !p.IsPrisoner
                        && (p.Position - body.Position).LengthHorizontal <= 14f)
                    .OrderBy(p => (p.Position - body.Position).LengthHorizontalSquared)
                    .Take(maxAllies);
                recipients.AddRange(nearby);
            }

            foreach (var p in recipients)
            {
                SupportClassSpecializations.ApplyRankedHediff(p, buffDef, rank);
                SupportClassSpecializations.TryGiveThought(p, "TM_ApothecaryTeaTD", body);
            }

            stock.Severity = Mathf.Max(0f, stock.Severity - HerbCost);
            might.Stamina.CurLevel -= StaminaCost;
            GameComponent_SupportSpecializations.CurrentState.SetCooldown(owner, BrewCooldownKey, 30000);
            SupportClassSpecializations.ThrowGlow(body, 1.4f);
            SupportClassSpecializations.Notify(body,
                () => "TM_ApothecaryBrewApplied".Translate(body.LabelShort, recipients.Count),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static IEnumerable<Gizmo> GetGizmos(Pawn actor)
        {
            var owner = ApothecaryMartialPath.Owner(actor);
            if (owner == null || actor == null || actor.Dead || actor.Downed) yield break;
            var stock = ApothecaryMartialPath.Stock(owner) ?? ApothecaryMartialPath.Stock(actor);
            if (stock == null) yield break;

            var might = owner.GetCompAbilityUserMight();
            string disabled = null;
            if (!SupportClassSpecializations.CheckCooldown(actor, owner, BrewCooldownKey, out disabled)) { }
            else if (stock.Severity < HerbCost)
            {
                disabled = LanguageDatabase.activeLanguage != null
                    ? "TM_ApothecaryBrewLowHerbs".Translate(Mathf.FloorToInt(stock.Severity))
                    : $"Herbs < {HerbCost}";
            }
            else if (might?.Stamina == null || might.Stamina.CurLevel < StaminaCost)
            {
                disabled = LanguageDatabase.activeLanguage != null
                    ? "TM_SupportNotEnoughStamina".Translate(15)
                    : "Stamina < 15";
            }

            var cmd = new Command_Action
            {
                defaultLabel = "TM_ApothecaryBrewLabel".Translate(),
                defaultDesc = "TM_ApothecaryBrewDesc".Translate(),
                icon = SupportClassSpecializations.Icon("apothecary_brew"),
                action = () => TryBrewInfusion(actor, owner)
            };
            if (!string.IsNullOrEmpty(disabled)) cmd.Disable(disabled);
            yield return cmd;
        }
    }

    // ==================== GIZMO DISPATCH PATCH ====================
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class SupportClassGizmoPatch
    {
        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || __instance.Dead || !__instance.Spawned || __instance.Faction?.IsPlayer != true)
                return;
            __result = AppendSupportGizmos(__instance, __result);
        }

        private static IEnumerable<Gizmo> AppendSupportGizmos(Pawn pawn, IEnumerable<Gizmo> existing)
        {
            foreach (var g in existing) yield return g;
            foreach (var g in BardSupportSystem.GetGizmos(pawn)) yield return g;
            foreach (var g in PriestSupportSystem.GetGizmos(pawn)) yield return g;
            foreach (var g in EmpathSupportSystem.GetGizmos(pawn)) yield return g;
            foreach (var g in EnchanterSupportSystem.GetGizmos(pawn)) yield return g;
            foreach (var g in CommanderSupportSystem.GetGizmos(pawn)) yield return g;
            foreach (var g in ApothecarySupportSystem.GetGizmos(pawn)) yield return g;
        }
    }
}
