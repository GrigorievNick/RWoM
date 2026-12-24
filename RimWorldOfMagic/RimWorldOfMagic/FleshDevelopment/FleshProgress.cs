using System;
using System.Collections.Generic;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public enum FleshSkill { Devour, Restore, Empower, Harden, Feast, Mobility, Strength, Industry, Capacity }

    public sealed class FleshProgress : IExposable
    {
        public int Level = 1, SkillPoints, SchemaVersion = 1, LastTick;
        public float Experience, Thirst = 20f;
        public int EmpowerUntil, HardenUntil, FeastUntil;
        public int NextScavengeTick;
        public bool AutoDevour = true;
        public bool AutoEquip = false;
        public bool ProtectValuableCorpses = true;
        public bool FeastRage;
        private Dictionary<FleshSkill, int> ranks = new Dictionary<FleshSkill, int>();
        private Dictionary<FleshSkill, int> readyTicks = new Dictionary<FleshSkill, int>();
        private List<FleshSkill> autoLevelPlan = new List<FleshSkill>();
        public ThingFilter DevourCorpseFilter;

        public IReadOnlyList<FleshSkill> AutoLevelPlan => autoLevelPlan ?? (IReadOnlyList<FleshSkill>)Array.Empty<FleshSkill>();

        public static int MaxRank(FleshSkill skill)
        {
            switch (skill)
            {
                case FleshSkill.Devour: case FleshSkill.Restore: case FleshSkill.Empower: case FleshSkill.Harden: return 3;
                case FleshSkill.Feast: return 1;
                case FleshSkill.Mobility: case FleshSkill.Strength: case FleshSkill.Industry: return 10;
                case FleshSkill.Capacity: return 8;
                default: return 0;
            }
        }

        public int GetRank(FleshSkill skill) => ranks != null && ranks.TryGetValue(skill, out int rank) ? rank : skill == FleshSkill.Devour ? 1 : 0;
        public float MaxThirst => 20f + 10f * GetRank(FleshSkill.Capacity);
        public float RequiredExperience => 100f + 25f * (Level - 1);
        public bool CanUnlockFeast
        {
            get
            {
                foreach (FleshSkill skill in Enum.GetValues(typeof(FleshSkill)))
                    if (skill != FleshSkill.Feast && GetRank(skill) < MaxRank(skill)) return false;
                return true;
            }
        }

        public int PlannedCount(FleshSkill skill)
        {
            if (autoLevelPlan == null) return 0;
            int count = 0;
            for (int i = 0; i < autoLevelPlan.Count; i++)
                if (autoLevelPlan[i] == skill) count++;
            return count;
        }

        public string PlanStepsText(FleshSkill skill)
        {
            if (autoLevelPlan == null || autoLevelPlan.Count == 0) return string.Empty;
            var parts = new List<string>();
            for (int i = 0; i < autoLevelPlan.Count; i++)
            {
                if (autoLevelPlan[i] == skill)
                {
                    if (parts.Count >= 4) { parts.Add("..."); break; }
                    parts.Add("#" + (i + 1));
                }
            }
            return string.Join(", ", parts);
        }

        public int RemainingRankCapacity(FleshSkill skill)
            => Math.Max(0, MaxRank(skill) - GetRank(skill) - PlannedCount(skill));

        public bool CanQueuePlan(FleshSkill skill)
            => Enum.IsDefined(typeof(FleshSkill), skill) && MaxRank(skill) > 0 && RemainingRankCapacity(skill) > 0;

        public bool TryQueuePlan(FleshSkill skill)
        {
            if (!CanQueuePlan(skill)) return false;
            if (autoLevelPlan == null) autoLevelPlan = new List<FleshSkill>();
            autoLevelPlan.Add(skill);
            return true;
        }

        public bool TryRemoveLastPlanned(FleshSkill skill)
        {
            if (autoLevelPlan == null) return false;
            for (int i = autoLevelPlan.Count - 1; i >= 0; i--)
            {
                if (autoLevelPlan[i] == skill)
                {
                    autoLevelPlan.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void ClearPlan() => autoLevelPlan?.Clear();

        public int CopyPlanFrom(FleshProgress source)
        {
            if (source == null || ReferenceEquals(source, this)) return 0;
            if (autoLevelPlan == null) autoLevelPlan = new List<FleshSkill>();
            else autoLevelPlan.Clear();
            if (source.autoLevelPlan == null || source.autoLevelPlan.Count == 0) return 0;
            int copied = 0;
            for (int i = 0; i < source.autoLevelPlan.Count; i++)
            {
                FleshSkill skill = source.autoLevelPlan[i];
                if (CanQueuePlan(skill))
                {
                    autoLevelPlan.Add(skill);
                    copied++;
                }
            }
            return copied;
        }

        public void SanitizePlan()
        {
            if (autoLevelPlan == null)
            {
                autoLevelPlan = new List<FleshSkill>();
                return;
            }
            var seen = new Dictionary<FleshSkill, int>();
            var cleaned = new List<FleshSkill>(autoLevelPlan.Count);
            for (int i = 0; i < autoLevelPlan.Count; i++)
            {
                FleshSkill skill = autoLevelPlan[i];
                if (!Enum.IsDefined(typeof(FleshSkill), skill)) continue;
                int cap = MaxRank(skill);
                if (cap <= 0) continue;
                int available = cap - GetRank(skill);
                seen.TryGetValue(skill, out int used);
                if (used >= available) continue;
                seen[skill] = used + 1;
                cleaned.Add(skill);
            }
            autoLevelPlan = cleaned;
        }

        public int ApplyPlanSteps()
        {
            if (autoLevelPlan == null || autoLevelPlan.Count == 0 || SkillPoints <= 0) return 0;
            int applied = 0;
            while (SkillPoints > 0 && autoLevelPlan.Count > 0)
            {
                bool progressed = false;
                for (int i = 0; i < autoLevelPlan.Count; i++)
                {
                    FleshSkill skill = autoLevelPlan[i];
                    if (!Enum.IsDefined(typeof(FleshSkill), skill) || MaxRank(skill) == 0 || GetRank(skill) >= MaxRank(skill))
                    {
                        autoLevelPlan.RemoveAt(i);
                        i--;
                        continue;
                    }
                    if (skill == FleshSkill.Feast && !CanUnlockFeast)
                        continue;
                    if (TryUpgradeCore(skill))
                    {
                        autoLevelPlan.RemoveAt(i);
                        applied++;
                        progressed = true;
                        break; // Restart from front so newly unlocked Feast applies immediately in FIFO order.
                    }
                }
                if (!progressed) break;
            }
            return applied;
        }

        private bool TryUpgradeCore(FleshSkill skill)
        {
            if (SkillPoints <= 0 || MaxRank(skill) == 0 || GetRank(skill) >= MaxRank(skill) || (skill == FleshSkill.Feast && !CanUnlockFeast)) return false;
            if (ranks == null) ranks = new Dictionary<FleshSkill, int>();
            ranks[skill] = GetRank(skill) + 1;
            SkillPoints--;
            return true;
        }

        public bool TryUpgrade(FleshSkill skill)
        {
            if (!TryUpgradeCore(skill)) return false;
            if (autoLevelPlan != null && autoLevelPlan.Count > 0) SanitizePlan();
            return true;
        }

        public void AddExperience(float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            Experience += amount;
            while (Experience >= RequiredExperience)
            {
                Experience -= RequiredExperience;
                Level++;
                SkillPoints++;
            }
            if (SkillPoints > 0 && autoLevelPlan != null && autoLevelPlan.Count > 0)
                ApplyPlanSteps();
        }

        public void AddThirst(float amount)
        {
            if (float.IsNaN(amount)) return;
            Thirst = Math.Max(0f, Math.Min(MaxThirst, Thirst + amount));
        }

        public int GetReadyTick(FleshSkill skill) => readyTicks != null && readyTicks.TryGetValue(skill, out int tick) ? tick : 0;
        public void SetReadyTick(FleshSkill skill, int tick)
        {
            if (readyTicks == null) readyTicks = new Dictionary<FleshSkill, int>();
            readyTicks[skill] = tick;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref SchemaVersion, "schemaVersion", 1);
            Scribe_Values.Look(ref Level, "level", 1);
            Scribe_Values.Look(ref Experience, "experience");
            Scribe_Values.Look(ref SkillPoints, "skillPoints");
            Scribe_Values.Look(ref Thirst, "thirst", 20f);
            Scribe_Values.Look(ref LastTick, "lastTick");
            Scribe_Values.Look(ref NextScavengeTick, "nextScavengeTick");
            Scribe_Values.Look(ref AutoDevour, "autoDevour", true);
            Scribe_Values.Look(ref AutoEquip, "autoEquip", false);
            Scribe_Values.Look(ref ProtectValuableCorpses, "protectValuableCorpses", true);
            Scribe_Values.Look(ref EmpowerUntil, "empowerUntil");
            Scribe_Values.Look(ref HardenUntil, "hardenUntil");
            Scribe_Values.Look(ref FeastUntil, "feastUntil");
            Scribe_Values.Look(ref FeastRage, "feastRage");
            Scribe_Collections.Look(ref ranks, "ranks", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref readyTicks, "readyTicks", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref autoLevelPlan, "autoLevelPlan", LookMode.Value);
            Scribe_Deep.Look(ref DevourCorpseFilter, "devourCorpseFilter");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) SanitizePlan();
        }
    }
}
