using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum BardCadence
    {
        Rest = 0,
        Work = 1,
        Marksman = 2,
        Bastion = 3
    }

    public enum PriestWardKind
    {
        Life = 0,
        Purity = 1
    }

    public enum EnchanterRuneKind
    {
        Random = 0,
        Fire = 1,
        Ice = 2,
        Lightning = 3,
        Dark = 4,
        Aegis = 5
    }

    public sealed class KindledPassionRecord : IExposable
    {
        public Pawn target;
        public Pawn empath;
        public SkillDef skill;
        public Passion previousPassion;
        public Passion grantedPassion;
        public int expiresTick;

        public void ExposeData()
        {
            Scribe_References.Look(ref target, "target");
            Scribe_References.Look(ref empath, "empath");
            Scribe_Defs.Look(ref skill, "skill");
            Scribe_Values.Look(ref previousPassion, "previousPassion", Passion.None);
            Scribe_Values.Look(ref grantedPassion, "grantedPassion", Passion.Minor);
            Scribe_Values.Look(ref expiresTick, "expiresTick", 0);
        }
    }

    public sealed class EnchantedBenchRecord : IExposable
    {
        public Pawn enchanter;
        public Building bench;
        public int rank;

        public void ExposeData()
        {
            Scribe_References.Look(ref enchanter, "enchanter");
            Scribe_References.Look(ref bench, "bench");
            Scribe_Values.Look(ref rank, "rank", 0);
        }
    }

    public sealed class GameComponent_SupportSpecializations : GameComponent
    {
        private static readonly ConditionalWeakTable<Game, GameComponent_SupportSpecializations> fallbackByGame
            = new ConditionalWeakTable<Game, GameComponent_SupportSpecializations>();
        private static GameComponent_SupportSpecializations gameLessFallback;

        private Dictionary<int, BardCadence> bardCadences = new Dictionary<int, BardCadence>();
        private Dictionary<int, PriestWardKind> priestWardModes = new Dictionary<int, PriestWardKind>();
        private Dictionary<int, EnchanterRuneKind> enchanterRuneModes = new Dictionary<int, EnchanterRuneKind>();
        private Dictionary<string, int> cooldowns = new Dictionary<string, int>();
        private Dictionary<int, int> bardGoodwillDayByFaction = new Dictionary<int, int>();
        private List<KindledPassionRecord> kindledPassions = new List<KindledPassionRecord>();
        private List<EnchantedBenchRecord> enchantedBenches = new List<EnchantedBenchRecord>();

        public GameComponent_SupportSpecializations()
        {
        }

        public GameComponent_SupportSpecializations(Game game)
        {
        }

        public static GameComponent_SupportSpecializations CurrentState
        {
            get
            {
                var game = Current.Game;
                if (game == null)
                {
                    return gameLessFallback ??= new GameComponent_SupportSpecializations(null);
                }
                if (game.components != null)
                {
                    for (int i = 0; i < game.components.Count; i++)
                    {
                        if (game.components[i] is GameComponent_SupportSpecializations existing)
                            return existing;
                    }
                    var created = new GameComponent_SupportSpecializations(game);
                    game.components.Add(created);
                    return created;
                }
                return fallbackByGame.GetValue(game, g => new GameComponent_SupportSpecializations(g));
            }
        }

        public IReadOnlyList<KindledPassionRecord> KindledPassions => kindledPassions;
        public IReadOnlyList<EnchantedBenchRecord> EnchantedBenches => enchantedBenches;

        public BardCadence GetBardCadence(Pawn owner)
        {
            if (owner == null) return BardCadence.Rest;
            return bardCadences.TryGetValue(owner.thingIDNumber, out var mode) ? mode : BardCadence.Rest;
        }

        public void SetBardCadence(Pawn owner, BardCadence mode)
        {
            if (owner == null) return;
            bardCadences[owner.thingIDNumber] = mode;
        }

        public PriestWardKind GetPriestWardMode(Pawn owner)
        {
            if (owner == null) return PriestWardKind.Life;
            return priestWardModes.TryGetValue(owner.thingIDNumber, out var mode) ? mode : PriestWardKind.Life;
        }

        public void SetPriestWardMode(Pawn owner, PriestWardKind mode)
        {
            if (owner == null) return;
            priestWardModes[owner.thingIDNumber] = mode;
        }

        public EnchanterRuneKind GetEnchanterRuneMode(Pawn owner)
        {
            if (owner == null) return EnchanterRuneKind.Random;
            return enchanterRuneModes.TryGetValue(owner.thingIDNumber, out var mode) ? mode : EnchanterRuneKind.Random;
        }

        public void SetEnchanterRuneMode(Pawn owner, EnchanterRuneKind mode)
        {
            if (owner == null) return;
            enchanterRuneModes[owner.thingIDNumber] = mode;
        }

        private static string CooldownKey(Pawn owner, string abilityId)
            => (owner?.thingIDNumber ?? 0).ToString() + ":" + abilityId;

        public int CooldownRemainingTicks(Pawn owner, string abilityId)
        {
            if (owner == null || string.IsNullOrEmpty(abilityId)) return 0;
            int now = Find.TickManager?.TicksGame ?? 0;
            return cooldowns.TryGetValue(CooldownKey(owner, abilityId), out var until) && until > now
                ? until - now
                : 0;
        }

        public void SetCooldown(Pawn owner, string abilityId, int durationTicks)
        {
            if (owner == null || string.IsNullOrEmpty(abilityId)) return;
            int now = Find.TickManager?.TicksGame ?? 0;
            cooldowns[CooldownKey(owner, abilityId)] = now + Math.Max(0, durationTicks);
        }

        public bool TryClaimBardGoodwillToday(Faction faction)
        {
            if (faction == null) return false;
            int nowTicks = Find.TickManager?.TicksGame ?? 0;
            int day = nowTicks / GenDate.TicksPerDay;
            if (bardGoodwillDayByFaction.TryGetValue(faction.loadID, out var lastDay) && lastDay >= day)
                return false;
            bardGoodwillDayByFaction[faction.loadID] = day;
            return true;
        }

        public static bool IsSkillDisabledSafely(SkillRecord rec)
        {
            if (rec == null) return true;
            if (Current.ProgramState != ProgramState.Playing) return false;
            return rec.TotallyDisabled;
        }

        public void RegisterKindledPassion(Pawn empath, Pawn target, SkillDef skill, int durationTicks)
        {
            if (target?.skills == null || skill == null) return;
            var record = target.skills.GetSkill(skill);
            if (record == null || IsSkillDisabledSafely(record)) return;

            // If target already has an active kindled passion on any skill, revert it cleanly before applying the new mentorship.
            for (int i = kindledPassions.Count - 1; i >= 0; i--)
            {
                var old = kindledPassions[i];
                if (old?.target == target)
                {
                    RevertKindledPassion(old);
                    kindledPassions.RemoveAt(i);
                }
            }

            Passion prev = record.passion;
            Passion next = prev == Passion.None ? Passion.Minor : Passion.Major;
            record.passion = next;
            int now = Find.TickManager?.TicksGame ?? 0;
            kindledPassions.Add(new KindledPassionRecord
            {
                empath = empath,
                target = target,
                skill = skill,
                previousPassion = prev,
                grantedPassion = next,
                expiresTick = now + Math.Max(1, durationTicks)
            });
        }

        internal static void RevertKindledPassion(KindledPassionRecord item)
        {
            if (item?.target?.skills == null || item.skill == null) return;
            var rec = item.target.skills.GetSkill(item.skill);
            if (rec != null && rec.passion == item.grantedPassion)
            {
                rec.passion = item.previousPassion;
            }
        }

        public void BindEnchantedBench(Pawn enchanter, Building bench, int rank, int maxBenches)
        {
            if (enchanter == null || bench == null || bench.Destroyed) return;
            enchantedBenches.RemoveAll(b => b == null || b.bench == null || b.bench.Destroyed || b.enchanter == null || b.enchanter.Dead || b.bench == bench);
            var owned = enchantedBenches.Where(b => b.enchanter == enchanter).ToList();
            while (owned.Count >= Math.Max(1, maxBenches))
            {
                var oldest = owned[0];
                enchantedBenches.Remove(oldest);
                owned.RemoveAt(0);
            }
            enchantedBenches.Add(new EnchantedBenchRecord
            {
                enchanter = enchanter,
                bench = bench,
                rank = Mathf.Clamp(rank, 0, 3)
            });
        }

        public bool UnbindEnchantedBench(Building bench)
        {
            if (bench == null) return false;
            return enchantedBenches.RemoveAll(b => b?.bench == bench) > 0;
        }

        public IEnumerable<EnchantedBenchRecord> BenchesOwnedBy(Pawn enchanter)
        {
            if (enchanter == null) return Enumerable.Empty<EnchantedBenchRecord>();
            return enchantedBenches.Where(b => b != null && b.enchanter == enchanter && b.bench != null && !b.bench.Destroyed);
        }

        public EnchantedBenchRecord FindActiveBench(Thing bench)
        {
            if (bench == null) return null;
            for (int i = 0; i < enchantedBenches.Count; i++)
            {
                var entry = enchantedBenches[i];
                if (entry != null && entry.bench == bench && !entry.bench.Destroyed && entry.enchanter != null && !entry.enchanter.Dead)
                    return entry;
            }
            return null;
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now % 120 != 0) return;

            TickKindledPassions(now);
            TickEnchantedBenches(now);
            BardSupportSystem.TickActiveEntertainers();
        }

        public void TickKindledPassions(int now)
        {
            for (int i = kindledPassions.Count - 1; i >= 0; i--)
            {
                var entry = kindledPassions[i];
                if (entry == null || entry.target.DestroyedOrNull() || entry.target.Dead || now >= entry.expiresTick)
                {
                    RevertKindledPassion(entry);
                    kindledPassions.RemoveAt(i);
                }
            }
        }

        public void TickEnchantedBenches(int now)
        {
            var buffDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_EnchanterArtificeBuffHD");
            bool drainHour = now % 2400 == 0;
            for (int i = enchantedBenches.Count - 1; i >= 0; i--)
            {
                var entry = enchantedBenches[i];
                if (entry == null || entry.bench.DestroyedOrNull() || !entry.bench.Spawned
                    || entry.enchanter.DestroyedOrNull() || entry.enchanter.Dead)
                {
                    enchantedBenches.RemoveAt(i);
                    continue;
                }

                var magic = entry.enchanter.GetCompAbilityUserMagic();
                if (drainHour && magic?.Mana != null)
                {
                    if (magic.Mana.CurLevel < 0.015f)
                    {
                        enchantedBenches.RemoveAt(i);
                        continue;
                    }
                    magic.Mana.CurLevel -= 0.015f;
                }

                var map = entry.bench.Map;
                if (map == null || buffDef == null) continue;
                var pawns = map.mapPawns?.AllPawnsSpawned;
                if (pawns == null) continue;
                for (int p = 0; p < pawns.Count; p++)
                {
                    var worker = pawns[p];
                    if (worker == null || worker.Dead || worker.Downed
                        || worker.Faction != entry.bench.Faction || worker.IsPrisoner || worker.RaceProps?.Humanlike != true)
                        continue;
                    var job = worker.CurJob;
                    if (job != null && job.targetA.Thing == entry.bench
                        && worker.Position.AdjacentTo8WayOrInside(entry.bench))
                    {
                        SupportClassSpecializations.ApplyRankedHediff(worker, buffDef, entry.rank);
                    }
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref bardCadences, "bardCadences", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref priestWardModes, "priestWardModes", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref enchanterRuneModes, "enchanterRuneModes", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref cooldowns, "supportCooldowns", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref bardGoodwillDayByFaction, "bardGoodwillDayByFaction", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref kindledPassions, "kindledPassions", LookMode.Deep);
            Scribe_Collections.Look(ref enchantedBenches, "enchantedBenches", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                bardCadences ??= new Dictionary<int, BardCadence>();
                priestWardModes ??= new Dictionary<int, PriestWardKind>();
                enchanterRuneModes ??= new Dictionary<int, EnchanterRuneKind>();
                cooldowns ??= new Dictionary<string, int>();
                bardGoodwillDayByFaction ??= new Dictionary<int, int>();
                kindledPassions ??= new List<KindledPassionRecord>();
                enchantedBenches ??= new List<EnchantedBenchRecord>();
                kindledPassions.RemoveAll(k => k?.target == null || k.skill == null);
                enchantedBenches.RemoveAll(b => b?.bench == null || b.enchanter == null);
            }
        }
    }
}
