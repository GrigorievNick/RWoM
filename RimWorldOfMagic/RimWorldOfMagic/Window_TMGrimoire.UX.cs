using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic
{
    public partial class Window_TMGrimoire
    {
        private string spellSearchQuery = string.Empty;
        private bool filterLearnedOnly;
        private bool planModeActive;

        private readonly Dictionary<string, int> stagedMagicStats = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedMightStats = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> stagedMagicLearns = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> stagedMightLearns = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedMagicPowerLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedMightPowerLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedMagicSkills = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedMightSkills = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedFiniteMagicSkills = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> stagedFiniteMightSkills = new Dictionary<string, int>(StringComparer.Ordinal);
        private int stagedMagicCostTotal;
        private int stagedMightCostTotal;

        public string SpellSearchQuery
        {
            get => spellSearchQuery;
            set
            {
                string next = value ?? string.Empty;
                if (next != spellSearchQuery)
                {
                    spellSearchQuery = next;
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public bool FilterLearnedOnly
        {
            get => filterLearnedOnly;
            set
            {
                if (value != filterLearnedOnly)
                {
                    filterLearnedOnly = value;
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public bool PlanModeActive
        {
            get => planModeActive;
            set
            {
                if (value != planModeActive)
                {
                    planModeActive = value;
                    if (!planModeActive) ResetStagedPlan();
                    viewHeightKey = long.MinValue;
                }
            }
        }

        public int TotalStagedActionsCount =>
            stagedMagicStats.Values.Sum() + stagedMightStats.Values.Sum()
            + stagedMagicLearns.Count + stagedMightLearns.Count
            + stagedMagicPowerLevels.Values.Sum() + stagedMightPowerLevels.Values.Sum()
            + stagedMagicSkills.Values.Sum() + stagedMightSkills.Values.Sum()
            + stagedFiniteMagicSkills.Values.Sum() + stagedFiniteMightSkills.Values.Sum();

        public int EffectiveAvailableMagicPoints
            => Mathf.Max(0, (magic?.MagicData?.MagicAbilityPoints ?? 0) - stagedMagicCostTotal);

        public int EffectiveAvailableMightPoints
            => Mathf.Max(0, (might?.MightData?.MightAbilityPoints ?? 0) - stagedMightCostTotal);

        private static string UxTr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : fallback;

        private static string SkillStageKey(string abilityDefName, string skillLabel)
            => (abilityDefName ?? string.Empty) + "|" + (skillLabel ?? string.Empty);

        public void ResetStagedPlan()
        {
            stagedMagicStats.Clear();
            stagedMightStats.Clear();
            stagedMagicLearns.Clear();
            stagedMightLearns.Clear();
            stagedMagicPowerLevels.Clear();
            stagedMightPowerLevels.Clear();
            stagedMagicSkills.Clear();
            stagedMightSkills.Clear();
            stagedFiniteMagicSkills.Clear();
            stagedFiniteMightSkills.Clear();
            stagedMagicCostTotal = 0;
            stagedMightCostTotal = 0;
            viewHeightKey = long.MinValue;
        }

        public void StageMagicStat(MagicPowerSkill stat)
        {
            if (stat == null || string.IsNullOrEmpty(stat.label)) return;
            stagedMagicStats.TryGetValue(stat.label, out int extra);
            if (stat.level + extra >= stat.levelMax || EffectiveAvailableMagicPoints < 1) return;
            stagedMagicStats[stat.label] = extra + 1;
            stagedMagicCostTotal += 1;
        }

        public void StageMightStat(MightPowerSkill stat)
        {
            if (stat == null || string.IsNullOrEmpty(stat.label)) return;
            stagedMightStats.TryGetValue(stat.label, out int extra);
            if (stat.level + extra >= stat.levelMax || EffectiveAvailableMightPoints < 1) return;
            stagedMightStats[stat.label] = extra + 1;
            stagedMightCostTotal += 1;
        }

        public void StageMagicLearn(MagicPower power)
        {
            string defName = power?.abilityDef?.defName;
            if (power == null || power.learned || string.IsNullOrEmpty(defName) || stagedMagicLearns.Contains(defName)) return;
            if (EffectiveAvailableMagicPoints < power.learnCost) return;
            stagedMagicLearns.Add(defName);
            stagedMagicCostTotal += power.learnCost;
        }

        public void StageMightLearn(MightPower power)
        {
            string defName = power?.abilityDef?.defName;
            if (power == null || power.learned || string.IsNullOrEmpty(defName) || stagedMightLearns.Contains(defName)) return;
            if (EffectiveAvailableMightPoints < power.learnCost) return;
            stagedMightLearns.Add(defName);
            stagedMightCostTotal += power.learnCost;
        }

        public void StageMagicPowerLevel(MagicPower power)
        {
            string defName = power?.abilityDef?.defName;
            if (power == null || string.IsNullOrEmpty(defName)) return;
            bool learnedNow = power.learned || stagedMagicLearns.Contains(defName);
            stagedMagicPowerLevels.TryGetValue(defName, out int extra);
            if (!learnedNow || power.level + extra >= power.maxLevel || EffectiveAvailableMagicPoints < power.costToLevel) return;
            stagedMagicPowerLevels[defName] = extra + 1;
            stagedMagicCostTotal += power.costToLevel;
        }

        public void StageMightPowerLevel(MightPower power)
        {
            string defName = power?.abilityDef?.defName;
            if (power == null || string.IsNullOrEmpty(defName)) return;
            bool learnedNow = power.learned || stagedMightLearns.Contains(defName);
            stagedMightPowerLevels.TryGetValue(defName, out int extra);
            if (!learnedNow || power.level + extra >= power.maxLevel || EffectiveAvailableMightPoints < power.costToLevel) return;
            stagedMightPowerLevels[defName] = extra + 1;
            stagedMightCostTotal += power.costToLevel;
        }

        public void StageMagicSkill(TMAbilityDef ability, MagicPower power, MagicPowerSkill skill)
        {
            if (ability == null || power == null || skill == null) return;
            string key = SkillStageKey(ability.defName, skill.label);
            bool learnedNow = power.learned || stagedMagicLearns.Contains(ability.defName);
            stagedMagicSkills.TryGetValue(key, out int extra);
            if (!learnedNow || skill.level + extra >= skill.levelMax || EffectiveAvailableMagicPoints < skill.costToLevel) return;
            stagedMagicSkills[key] = extra + 1;
            stagedMagicCostTotal += skill.costToLevel;
        }

        public void StageMightSkill(TMAbilityDef ability, MightPower power, MightPowerSkill skill)
        {
            if (ability == null || power == null || skill == null) return;
            string key = SkillStageKey(ability.defName, skill.label);
            bool learnedNow = power.learned || stagedMightLearns.Contains(ability.defName);
            stagedMightSkills.TryGetValue(key, out int extra);
            if (!learnedNow || skill.level + extra >= skill.levelMax || EffectiveAvailableMightPoints < skill.costToLevel) return;
            stagedMightSkills[key] = extra + 1;
            stagedMightCostTotal += skill.costToLevel;
        }

        public void StageFiniteSkill(string abilityDefName, bool mightBranch, int line)
        {
            if (string.IsNullOrEmpty(abilityDefName) || !ClassProgression.FiniteSkillTrees.HasLine(abilityDefName, line)) return;
            bool stagedLearn = ClassProgression.ClassIdentity.TryGetState(pawn, out _)
                && (mightBranch ? stagedMightLearns.Contains(abilityDefName) : stagedMagicLearns.Contains(abilityDefName));
            if (!ClassProgression.FiniteSkillTrees.Owns(pawn, abilityDefName) && !stagedLearn) return;
            string key = SkillStageKey(abilityDefName, line.ToString());
            var dict = mightBranch ? stagedFiniteMightSkills : stagedFiniteMagicSkills;
            dict.TryGetValue(key, out int extra);
            int curRank = ClassProgression.FiniteSkillTrees.Rank(pawn, abilityDefName, line);
            int avail = mightBranch ? EffectiveAvailableMightPoints : EffectiveAvailableMagicPoints;
            if (curRank + extra >= 3 || avail < 1) return;
            dict[key] = extra + 1;
            if (mightBranch) stagedMightCostTotal += 1;
            else stagedMagicCostTotal += 1;
        }

        public void CommitStagedPlan()
        {
            if (pawn == null) return;

            foreach (var kv in stagedMagicStats)
            {
                var stat = magicStats?.FirstOrDefault(s => s.label == kv.Key);
                for (int i = 0; i < kv.Value && stat != null; i++)
                    TM_SyncedCommands.BuyMagicStat(pawn, stat.label, stat.level);
            }
            foreach (var kv in stagedMightStats)
            {
                var stat = mightStats?.FirstOrDefault(s => s.label == kv.Key);
                for (int i = 0; i < kv.Value && stat != null; i++)
                    TM_SyncedCommands.BuyMightStat(pawn, stat.label, stat.level);
            }
            foreach (string defName in stagedMagicLearns)
            {
                TM_SyncedCommands.LearnMagicPower(pawn, defName);
            }
            foreach (string defName in stagedMightLearns)
            {
                TM_SyncedCommands.LearnMightPower(pawn, defName);
            }
            foreach (var kv in stagedMagicPowerLevels)
            {
                for (int i = 0; i < kv.Value; i++)
                {
                    var power = magic?.MagicData?.AllMagicPowers?.FirstOrDefault(p => p?.abilityDef?.defName == kv.Key);
                    if (power == null) break;
                    TM_SyncedCommands.LevelUpMagicPower(pawn, power.abilityDef?.defName, power.level);
                }
            }
            foreach (var kv in stagedMightPowerLevels)
            {
                for (int i = 0; i < kv.Value; i++)
                {
                    var power = might?.MightData?.AllMightPowers?.FirstOrDefault(p => p?.abilityDef?.defName == kv.Key);
                    if (power == null) break;
                    TM_SyncedCommands.LevelUpMightPower(pawn, power.abilityDef?.defName, power.level);
                }
            }
            foreach (var kv in stagedMagicSkills)
            {
                int sep = kv.Key.IndexOf('|');
                if (sep <= 0) continue;
                string baseAbilityName = kv.Key.Substring(0, sep);
                string skillLabel = kv.Key.Substring(sep + 1);
                for (int i = 0; i < kv.Value; i++)
                {
                    var ab = DefDatabase<TMAbilityDef>.GetNamedSilentFail(baseAbilityName);
                    var skill = ab == null ? null : GetMagicSkills(ab).FirstOrDefault(s => s.label == skillLabel);
                    if (skill == null) break;
                    TM_SyncedCommands.UpgradeMagicSkill(pawn, baseAbilityName, skillLabel, skill.level);
                }
            }
            foreach (var kv in stagedMightSkills)
            {
                int sep = kv.Key.IndexOf('|');
                if (sep <= 0) continue;
                string baseAbilityName = kv.Key.Substring(0, sep);
                string skillLabel = kv.Key.Substring(sep + 1);
                for (int i = 0; i < kv.Value; i++)
                {
                    var ab = DefDatabase<TMAbilityDef>.GetNamedSilentFail(baseAbilityName);
                    var skill = ab == null ? null : GetMightSkills(ab).FirstOrDefault(s => s.label == skillLabel);
                    if (skill == null) break;
                    TM_SyncedCommands.UpgradeMightSkill(pawn, baseAbilityName, skillLabel, skill.level);
                }
            }
            foreach (var kv in stagedFiniteMagicSkills.Concat(stagedFiniteMightSkills))
            {
                int sep = kv.Key.IndexOf('|');
                if (sep <= 0) continue;
                string baseAbilityName = kv.Key.Substring(0, sep);
                if (!int.TryParse(kv.Key.Substring(sep + 1), out int line)) continue;
                for (int i = 0; i < kv.Value; i++)
                {
                    int rank = ClassProgression.FiniteSkillTrees.Rank(pawn, baseAbilityName, line);
                    ClassProgression.ProgressionCommands.BuySkill(pawn, baseAbilityName, line, rank);
                }
            }

            ResetStagedPlan();
            filtersBuilt = false;
            EnsureFilters();
        }

        public bool SwitchToAdjacentColonist(int delta)
        {
            var eligible = Hud.TMAbilityBarOverlay.EligibleColonistGrimoirePawns();
            if (eligible.Count <= 1) return false;

            Pawn activeBody = possessionHost ?? pawn;
            int idx = eligible.IndexOf(activeBody);
            if (idx < 0)
            {
                idx = eligible.FindIndex(p => SpiritHostActivities.GrimoireOwner(p) == pawn || p == pawn);
            }
            if (idx < 0) idx = 0;

            int nextIdx = (idx + delta % eligible.Count + eligible.Count) % eligible.Count;
            Pawn nextBody = eligible[nextIdx];
            if (nextBody == null || nextBody == activeBody) return false;

            var sel = SafeSelector;
            if (nextBody.Spawned && nextBody.Map == Find.CurrentMap && sel != null)
            {
                sel.ClearSelection();
                sel.Select(nextBody, playSound: false, forceDesignatorDeselect: false);
            }

            if (SpiritHostActivities.GrimoireOwner(nextBody) is Pawn spiritOwner && spiritOwner != nextBody)
                BindPawn(spiritOwner, nextBody);
            else
                BindPawn(nextBody, null);
            CaptureObservedSelection();
            return true;
        }

        private void DrawHeaderWithColonistSwitcher(Rect rowRect)
        {
            var eligible = Current.ProgramState == ProgramState.Playing
                ? Hud.TMAbilityBarOverlay.EligibleColonistGrimoirePawns()
                : null;
            bool canSwitch = eligible != null && eligible.Count > 1;

            float switcherW = canSwitch ? 92f : 30f;
            Text.Font = GameFont.Medium;
            Label(new Rect(rowRect.x, rowRect.y, rowRect.width - switcherW, rowRect.height),
                "Grimoire", TextAnchor.MiddleLeft, Utils.TMIsekaiUI.HeaderGold);
            Text.Font = GameFont.Small;

            Rect pinBtn = new Rect(rowRect.xMax - switcherW + 2f, rowRect.y + 3f, 26f, 24f);
            Color prevColor = GUI.color;
            GUI.color = followSelectedPawn ? new Color(0.55f, 0.92f, 0.65f) : new Color(0.95f, 0.78f, 0.35f);
            if (Widgets.ButtonText(pinBtn, followSelectedPawn ? "⇄" : "📌"))
            {
                SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                followSelectedPawn = !followSelectedPawn;
                CaptureObservedSelection();
            }
            GUI.color = prevColor;
            TooltipHandler.TipRegion(pinBtn, UxTr(
                followSelectedPawn ? "TM_Grimoire_AutoFollowTip" : "TM_Grimoire_AutoFollowPinnedTip",
                followSelectedPawn
                    ? "Auto-switch Grimoire when selecting another colonist (click to pin current pawn)"
                    : "Grimoire pinned to current pawn (click to auto-follow selected colonist)"));

            if (canSwitch)
            {
                Rect prevBtn = new Rect(rowRect.xMax - 60f, rowRect.y + 3f, 28f, 24f);
                Rect nextBtn = new Rect(rowRect.xMax - 28f, rowRect.y + 3f, 28f, 24f);
                if (Widgets.ButtonText(prevBtn, "◀"))
                {
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    SwitchToAdjacentColonist(-1);
                }
                if (Widgets.ButtonText(nextBtn, "▶"))
                {
                    SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                    SwitchToAdjacentColonist(1);
                }
                string tip = UxTr("TM_Grimoire_SwitchColonistTip", "Switch between class-capable colonists");
                TooltipHandler.TipRegion(prevBtn, tip);
                TooltipHandler.TipRegion(nextBtn, tip);
            }
        }

        private void DrawSpellToolbar(Rect bar)
        {
            Utils.TMIsekaiUI.Panel(bar);
            float x = bar.x + 6f;
            float y = bar.y + 4f;
            float h = bar.height - 8f;

            // Search box + Clear button
            float clearW = 24f;
            float learnedBtnW = 86f;
            float planBtnW = 92f;
            int stagedCount = TotalStagedActionsCount;
            float confirmBlockW = planModeActive ? (stagedCount > 0 ? 158f : 72f) : 0f;
            float searchW = Mathf.Max(90f, bar.width - (clearW + learnedBtnW + planBtnW + confirmBlockW + 34f));

            Rect sRect = new Rect(x, y, searchW, h);
            string nextQuery = Widgets.TextField(sRect, spellSearchQuery ?? string.Empty);
            if (nextQuery != spellSearchQuery)
                SpellSearchQuery = nextQuery;
            if (string.IsNullOrEmpty(spellSearchQuery))
            {
                Text.Font = GameFont.Tiny;
                Label(new Rect(sRect.x + 6f, sRect.y, sRect.width - 10f, sRect.height),
                    UxTr("TM_Grimoire_SearchHint", "Search spells & skills..."), TextAnchor.MiddleLeft, TextGray);
                Text.Font = GameFont.Small;
            }
            x = sRect.xMax + 3f;

            if (Widgets.ButtonText(new Rect(x, y, clearW, h), "×") && !string.IsNullOrEmpty(spellSearchQuery))
                SpellSearchQuery = string.Empty;
            x += clearW + 6f;

            // Learned-only filter toggle
            Color prevCol = GUI.color;
            if (filterLearnedOnly) GUI.color = new Color(0.55f, 0.92f, 0.65f);
            if (Widgets.ButtonText(new Rect(x, y, learnedBtnW, h), UxTr("TM_Grimoire_LearnedOnly", "Learned")))
                FilterLearnedOnly = !filterLearnedOnly;
            GUI.color = prevCol;
            x += learnedBtnW + 5f;

            // Plan / Stage mode toggle
            if (planModeActive) GUI.color = new Color(0.98f, 0.84f, 0.38f);
            if (Widgets.ButtonText(new Rect(x, y, planBtnW, h), UxTr("TM_Grimoire_PlanMode", "Plan SP")))
                PlanModeActive = !planModeActive;
            GUI.color = prevCol;
            x += planBtnW + 5f;

            if (planModeActive)
            {
                if (stagedCount > 0)
                {
                    float applyW = 86f;
                    GUI.color = new Color(0.45f, 0.95f, 0.58f);
                    if (Widgets.ButtonText(new Rect(x, y, applyW, h), $"{UxTr("TM_Grimoire_PlanConfirm", "Apply")} ({stagedCount})"))
                    {
                        SoundDefOf.Designate_PlanAdd.PlayOneShotOnCamera();
                        CommitStagedPlan();
                    }
                    GUI.color = prevCol;
                    x += applyW + 4f;
                }
                float rstW = Mathf.Max(58f, bar.xMax - x - 6f);
                if (Widgets.ButtonText(new Rect(x, y, rstW, h), UxTr("TM_Grimoire_PlanReset", "Reset")))
                    ResetStagedPlan();
            }
        }

        public bool MatchesMagicPowerFilter(MagicPower power)
        {
            if (power == null || !(power.abilityDef is TMAbilityDef ab)) return false;
            if (filterLearnedOnly && !power.learned && !stagedMagicLearns.Contains(ab.defName))
                return false;
            if (string.IsNullOrWhiteSpace(spellSearchQuery)) return true;
            string q = spellSearchQuery.Trim();
            if (ab.label != null && ab.label.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            if (ab.defName != null && ab.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            string desc = power.abilityDescDef?.description;
            if (!string.IsNullOrEmpty(desc) && desc.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            var mSkills = GetMagicSkills(ab);
            foreach (var sk in mSkills)
            {
                if (sk == null) continue;
                string skLbl = LanguageDatabase.activeLanguage != null && sk.label != null && sk.label.CanTranslate() ? sk.label.Translate().ToString() : sk.label;
                string skDesc = LanguageDatabase.activeLanguage != null && sk.desc != null && sk.desc.CanTranslate() ? sk.desc.Translate().ToString() : sk.desc;
                if (!string.IsNullOrEmpty(skLbl) && skLbl.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
                if (!string.IsNullOrEmpty(skDesc) && skDesc.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ab);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, mSkills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                string rowText = FiniteSkillRowText(finiteId, fl, 0);
                if (!string.IsNullOrEmpty(rowText) && rowText.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            }
            return false;
        }

        public bool MatchesMightPowerFilter(MightPower power)
        {
            if (power == null || !(power.abilityDef is TMAbilityDef ab)) return false;
            if (filterLearnedOnly && !power.learned && !stagedMightLearns.Contains(ab.defName))
                return false;
            if (string.IsNullOrWhiteSpace(spellSearchQuery)) return true;
            string q = spellSearchQuery.Trim();
            if (ab.label != null && ab.label.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            if (ab.defName != null && ab.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            string desc = MightPowerDescription(power);
            if (!string.IsNullOrEmpty(desc) && desc.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            var wSkills = GetMightSkills(ab);
            foreach (var sk in wSkills)
            {
                if (sk == null) continue;
                string skLbl = LanguageDatabase.activeLanguage != null && sk.label != null && sk.label.CanTranslate() ? sk.label.Translate().ToString() : sk.label;
                string skDesc = LanguageDatabase.activeLanguage != null && sk.desc != null && sk.desc.CanTranslate() ? sk.desc.Translate().ToString() : sk.desc;
                if (!string.IsNullOrEmpty(skLbl) && skLbl.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
                if (!string.IsNullOrEmpty(skDesc) && skDesc.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ab);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, wSkills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                string rowText = FiniteSkillRowText(finiteId, fl, 0);
                if (!string.IsNullOrEmpty(rowText) && rowText.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private int StagedMagicStatExtra(MagicPowerSkill stat)
            => planModeActive && stat?.label != null && stagedMagicStats.TryGetValue(stat.label, out int v) ? v : 0;

        private int StagedMightStatExtra(MightPowerSkill stat)
            => planModeActive && stat?.label != null && stagedMightStats.TryGetValue(stat.label, out int v) ? v : 0;

        private bool IsStagedMagicLearned(MagicPower power)
            => planModeActive && power?.abilityDef?.defName != null && stagedMagicLearns.Contains(power.abilityDef.defName);

        private bool IsStagedMightLearned(MightPower power)
            => planModeActive && power?.abilityDef?.defName != null && stagedMightLearns.Contains(power.abilityDef.defName);

        private int StagedMagicPowerExtra(MagicPower power)
            => planModeActive && power?.abilityDef?.defName != null && stagedMagicPowerLevels.TryGetValue(power.abilityDef.defName, out int v) ? v : 0;

        private int StagedMightPowerExtra(MightPower power)
            => planModeActive && power?.abilityDef?.defName != null && stagedMightPowerLevels.TryGetValue(power.abilityDef.defName, out int v) ? v : 0;

        private int StagedMagicSkillExtra(TMAbilityDef ability, MagicPowerSkill skill)
            => planModeActive && ability?.defName != null && skill?.label != null && stagedMagicSkills.TryGetValue(SkillStageKey(ability.defName, skill.label), out int v) ? v : 0;

        private int StagedMightSkillExtra(TMAbilityDef ability, MightPowerSkill skill)
            => planModeActive && ability?.defName != null && skill?.label != null && stagedMightSkills.TryGetValue(SkillStageKey(ability.defName, skill.label), out int v) ? v : 0;

        private int StagedFiniteSkillExtra(string abilityDefName, bool mightBranch, int line)
        {
            if (!planModeActive || string.IsNullOrEmpty(abilityDefName)) return 0;
            var dict = mightBranch ? stagedFiniteMightSkills : stagedFiniteMagicSkills;
            return dict.TryGetValue(SkillStageKey(abilityDefName, line.ToString()), out int v) ? v : 0;
        }

        private void DrawBranchRespecButton(Rect rect, bool mage)
        {
            bool canRespec = ClassProgression.TM_SkillPointRespec.CanRespec(pawn, mage, out int refundable, out string disableKey);
            string baseLbl = UxTr("TM_Respec_Btn", "Respec");
            string btnLabel = refundable > 0 ? $"{baseLbl} (+{refundable})" : baseLbl;
            string branchLabel = (mage ? "TM_Header" : "TM_HeaderMight").Translate().ToString();

            string tip = canRespec
                ? (LanguageDatabase.activeLanguage != null && "TM_Respec_Tooltip".CanTranslate()
                    ? "TM_Respec_Tooltip".Translate(branchLabel, refundable).ToString()
                    : $"Reset all spent {branchLabel} skill point upgrades and refund {refundable} SP.")
                : (!string.IsNullOrEmpty(disableKey) && LanguageDatabase.activeLanguage != null && disableKey.CanTranslate()
                    ? disableKey.Translate().ToString()
                    : "No spent skill point upgrades available to refund right now.");
            TooltipHandler.TipRegion(rect, tip);

            GameFont prevFont = Text.Font;
            bool prevEnabled = GUI.enabled;
            Text.Font = GameFont.Tiny;
            GUI.enabled = prevEnabled && canRespec;
            try
            {
                if (Widgets.ButtonText(rect, btnLabel) && canRespec)
                {
                    string confirm = LanguageDatabase.activeLanguage != null && "TM_Respec_Confirm".CanTranslate()
                        ? "TM_Respec_Confirm".Translate(pawn.LabelShortCap, branchLabel, refundable).ToString()
                        : $"Reset all spent {branchLabel} skill point upgrades on {pawn.LabelShortCap} and refund {refundable} SP?\n\nLevel, XP, class stages, trials, and unlocked abilities are preserved.";
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(confirm, () =>
                    {
                        ResetStagedPlan();
                        TM_SyncedCommands.RespecSkillPoints(pawn, mage);
                        filtersBuilt = false;
                        viewHeightKey = long.MinValue;
                    }));
                }
            }
            finally
            {
                GUI.enabled = prevEnabled;
                Text.Font = prevFont;
            }
        }
    }
}
