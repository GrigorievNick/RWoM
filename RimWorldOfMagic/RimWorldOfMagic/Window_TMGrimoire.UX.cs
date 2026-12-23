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
        private readonly List<string> stagedMagicOrder = new List<string>();
        private readonly List<string> stagedMightOrder = new List<string>();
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

        public int SavedMagicPlanStepsCount => magic?.MagicData?.AutoSkillPlanQueue?.Count ?? 0;
        public int SavedMightPlanStepsCount => might?.MightData?.AutoSkillPlanQueue?.Count ?? 0;
        public int TotalSavedPlanStepsCount => SavedMagicPlanStepsCount + SavedMightPlanStepsCount;

        public int SavedMagicPlanCost => ClassProgression.TM_GrimoireAutoPlan.CalculateQueuedTotalCost(pawn, magic: true);
        public int SavedMightPlanCost => ClassProgression.TM_GrimoireAutoPlan.CalculateQueuedTotalCost(pawn, magic: false);

        public int RemainingMagicPlanBudget
        {
            get
            {
                int curPts = magic?.MagicData?.MagicAbilityPoints ?? 0;
                int curLvl = magic?.MagicData?.MagicUserLevel ?? 0;
                int maxLvl = magic?.customClass?.maxMageLevel ?? 200;
                int futurePts = Mathf.Max(0, maxLvl - curLvl);
                return Mathf.Max(0, curPts + futurePts - SavedMagicPlanCost - stagedMagicCostTotal);
            }
        }

        public int RemainingMightPlanBudget
        {
            get
            {
                int curPts = might?.MightData?.MightAbilityPoints ?? 0;
                int curLvl = might?.MightData?.MightUserLevel ?? 0;
                int maxLvl = might?.customClass?.maxFighterLevel ?? 200;
                int futurePts = Mathf.Max(0, maxLvl - curLvl);
                return Mathf.Max(0, curPts + futurePts - SavedMightPlanCost - stagedMightCostTotal);
            }
        }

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
            stagedMagicOrder.Clear();
            stagedMightOrder.Clear();
            stagedMagicCostTotal = 0;
            stagedMightCostTotal = 0;
            viewHeightKey = long.MinValue;
        }

        public void ClearSavedAutoPlan()
        {
            ClassProgression.TM_GrimoireAutoPlan.ClearQueue(pawn, magic: true);
            ClassProgression.TM_GrimoireAutoPlan.ClearQueue(pawn, magic: false);
            ResetStagedPlan();
        }

        public void StageMagicStat(MagicPowerSkill stat)
        {
            if (stat == null || string.IsNullOrEmpty(stat.label)) return;
            stagedMagicStats.TryGetValue(stat.label, out int extra);
            int saved = SavedMagicStatCount(stat);
            if (stat.level + saved + extra >= stat.levelMax || RemainingMagicPlanBudget < 1) return;
            stagedMagicStats[stat.label] = extra + 1;
            stagedMagicOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixStat + stat.label);
            stagedMagicCostTotal += 1;
        }

        public void StageMightStat(MightPowerSkill stat)
        {
            if (stat == null || string.IsNullOrEmpty(stat.label)) return;
            stagedMightStats.TryGetValue(stat.label, out int extra);
            int saved = SavedMightStatCount(stat);
            if (stat.level + saved + extra >= stat.levelMax || RemainingMightPlanBudget < 1) return;
            stagedMightStats[stat.label] = extra + 1;
            stagedMightOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixStat + stat.label);
            stagedMightCostTotal += 1;
        }

        public void StageMagicLearn(MagicPower power)
        {
            string defName = power?.abilityDef?.defName;
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power);
            if (power == null || power.learned || string.IsNullOrEmpty(defName) || stagedMagicLearns.Contains(defName) || IsSavedMagicLearnQueued(power))
                return;
            if (RemainingMagicPlanBudget < power.learnCost) return;
            stagedMagicLearns.Add(defName);
            stagedMagicOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + (rootId ?? defName));
            stagedMagicCostTotal += power.learnCost;
        }

        public void StageMightLearn(MightPower power)
        {
            string defName = power?.abilityDef?.defName;
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power);
            if (power == null || power.learned || string.IsNullOrEmpty(defName) || stagedMightLearns.Contains(defName) || IsSavedMightLearnQueued(power))
                return;
            if (RemainingMightPlanBudget < power.learnCost) return;
            stagedMightLearns.Add(defName);
            stagedMightOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + (rootId ?? defName));
            stagedMightCostTotal += power.learnCost;
        }

        public void StageMagicPowerLevel(MagicPower power)
        {
            string defName = power?.abilityDef?.defName;
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power);
            if (power == null || string.IsNullOrEmpty(defName)) return;
            bool learnedNow = power.learned || stagedMagicLearns.Contains(defName) || IsSavedMagicLearnQueued(power);
            stagedMagicPowerLevels.TryGetValue(defName, out int extra);
            int saved = SavedMagicPowerCount(power);
            if (!learnedNow || power.level + saved + extra >= power.maxLevel || RemainingMagicPlanBudget < power.costToLevel) return;
            stagedMagicPowerLevels[defName] = extra + 1;
            stagedMagicOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixPowerLevel + (rootId ?? defName));
            stagedMagicCostTotal += power.costToLevel;
        }

        public void StageMightPowerLevel(MightPower power)
        {
            string defName = power?.abilityDef?.defName;
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power);
            if (power == null || string.IsNullOrEmpty(defName)) return;
            bool learnedNow = power.learned || stagedMightLearns.Contains(defName) || IsSavedMightLearnQueued(power);
            stagedMightPowerLevels.TryGetValue(defName, out int extra);
            int saved = SavedMightPowerCount(power);
            if (!learnedNow || power.level + saved + extra >= power.maxLevel || RemainingMightPlanBudget < power.costToLevel) return;
            stagedMightPowerLevels[defName] = extra + 1;
            stagedMightOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixPowerLevel + (rootId ?? defName));
            stagedMightCostTotal += power.costToLevel;
        }

        public void StageMagicSkill(TMAbilityDef ability, MagicPower power, MagicPowerSkill skill)
        {
            if (ability == null || power == null || skill == null) return;
            string key = SkillStageKey(ability.defName, skill.label);
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power) ?? ability.defName;
            bool learnedNow = power.learned || stagedMagicLearns.Contains(ability.defName) || IsSavedMagicLearnQueued(power);
            stagedMagicSkills.TryGetValue(key, out int extra);
            int saved = SavedMagicSkillCount(power, ability, skill);
            if (!learnedNow || skill.level + saved + extra >= skill.levelMax || RemainingMagicPlanBudget < skill.costToLevel) return;
            stagedMagicSkills[key] = extra + 1;
            stagedMagicOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixSkill + rootId + "|" + skill.label);
            stagedMagicCostTotal += skill.costToLevel;
        }

        public void StageMightSkill(TMAbilityDef ability, MightPower power, MightPowerSkill skill)
        {
            if (ability == null || power == null || skill == null) return;
            string key = SkillStageKey(ability.defName, skill.label);
            string rootId = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power) ?? ability.defName;
            bool learnedNow = power.learned || stagedMightLearns.Contains(ability.defName) || IsSavedMightLearnQueued(power);
            stagedMightSkills.TryGetValue(key, out int extra);
            int saved = SavedMightSkillCount(power, ability, skill);
            if (!learnedNow || skill.level + saved + extra >= skill.levelMax || RemainingMightPlanBudget < skill.costToLevel) return;
            stagedMightSkills[key] = extra + 1;
            stagedMightOrder.Add(ClassProgression.TM_GrimoireAutoPlan.PrefixSkill + rootId + "|" + skill.label);
            stagedMightCostTotal += skill.costToLevel;
        }

        public void StageFiniteSkill(string abilityDefName, bool mightBranch, int line)
        {
            if (string.IsNullOrEmpty(abilityDefName) || !ClassProgression.FiniteSkillTrees.HasLine(abilityDefName, line)) return;
            bool stagedLearn = ClassProgression.ClassIdentity.TryGetState(pawn, out _)
                && (mightBranch
                    ? (stagedMightLearns.Contains(abilityDefName) || IsSavedLearnIdQueued(true, abilityDefName))
                    : (stagedMagicLearns.Contains(abilityDefName) || IsSavedLearnIdQueued(false, abilityDefName)));
            if (!ClassProgression.FiniteSkillTrees.Owns(pawn, abilityDefName) && !stagedLearn) return;
            string key = SkillStageKey(abilityDefName, line.ToString());
            var dict = mightBranch ? stagedFiniteMightSkills : stagedFiniteMagicSkills;
            dict.TryGetValue(key, out int extra);
            int curRank = ClassProgression.FiniteSkillTrees.Rank(pawn, abilityDefName, line);
            int saved = SavedFiniteSkillCount(abilityDefName, mightBranch, line);
            int avail = mightBranch ? RemainingMightPlanBudget : RemainingMagicPlanBudget;
            if (curRank + saved + extra >= 3 || avail < 1) return;
            dict[key] = extra + 1;
            string token = ClassProgression.TM_GrimoireAutoPlan.PrefixFinite + abilityDefName + "|" + line;
            if (mightBranch)
            {
                stagedMightOrder.Add(token);
                stagedMightCostTotal += 1;
            }
            else
            {
                stagedMagicOrder.Add(token);
                stagedMagicCostTotal += 1;
            }
        }

        public void CommitStagedPlan()
        {
            if (pawn == null) return;

            var magicQueue = magic?.MagicData?.AutoSkillPlanQueue;
            if (magicQueue != null && stagedMagicOrder.Count > 0)
            {
                magicQueue.AddRange(stagedMagicOrder);
            }
            var mightQueue = might?.MightData?.AutoSkillPlanQueue;
            if (mightQueue != null && stagedMightOrder.Count > 0)
            {
                mightQueue.AddRange(stagedMightOrder);
            }

            ClassProgression.TM_GrimoireAutoPlan.DrainAffordableQueue(pawn, magic: true);
            ClassProgression.TM_GrimoireAutoPlan.DrainAffordableQueue(pawn, magic: false);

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
            float brandsW = Brands.BrandsWindow.HeaderButton(rowRect, switcherW, pawn);
            Text.Font = GameFont.Medium;
            Label(new Rect(rowRect.x, rowRect.y, rowRect.width - switcherW - brandsW, rowRect.height),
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
            Color prevCol = GUI.color;

            float clearW = 24f;
            int pawnHistCount = CountPawnCastHistoryEntries();
            string histBaseLbl = UxTr("TM_Grimoire_HistoryTab", "History");
            string histBtnLbl = pawnHistCount > 0 ? $"{histBaseLbl} [{pawnHistCount}]" : histBaseLbl;
            float histBtnW = Mathf.Clamp(Text.CalcSize(histBtnLbl).x + 16f, 78f, 118f);

            if (showCastHistoryTab)
            {
                string spellsTabLbl = "← " + UxTr("TM_Grimoire_SpellsTab", "Spells");
                float spellsTabW = Mathf.Clamp(Text.CalcSize(spellsTabLbl).x + 18f, 88f, 128f);
                float searchHistW = Mathf.Max(80f, bar.width - (clearW + spellsTabW + histBtnW + 28f));

                Rect shRect = new Rect(x, y, searchHistW, h);
                string nextHistQ = Widgets.TextField(shRect, spellSearchQuery ?? string.Empty);
                if (nextHistQ != spellSearchQuery)
                    SpellSearchQuery = nextHistQ;
                if (string.IsNullOrEmpty(spellSearchQuery))
                {
                    Text.Font = GameFont.Tiny;
                    Label(new Rect(shRect.x + 6f, shRect.y, shRect.width - 10f, shRect.height),
                        UxTr("TM_CastHistory_SearchHint", "Search spell, caster, target..."), TextAnchor.MiddleLeft, TextGray);
                    Text.Font = GameFont.Small;
                }
                x = shRect.xMax + 3f;

                if (Widgets.ButtonText(new Rect(x, y, clearW, h), "×") && !string.IsNullOrEmpty(spellSearchQuery))
                    SpellSearchQuery = string.Empty;
                x += clearW + 6f;

                if (Widgets.ButtonText(new Rect(x, y, spellsTabW, h), spellsTabLbl))
                    ShowCastHistoryTab = false;
                x += spellsTabW + 5f;

                GUI.color = new Color(0.84f, 0.70f, 1.00f);
                Rect activeHistRect = new Rect(x, y, Mathf.Max(60f, bar.xMax - x - 6f), h);
                if (Widgets.ButtonText(activeHistRect, histBtnLbl))
                    ShowCastHistoryTab = false;
                GUI.color = prevCol;
                TooltipHandler.TipRegion(activeHistRect, UxTr(
                    "TM_Grimoire_HistoryTabTip",
                    "View recent cast spells and martial abilities, including who cast them, on which target, and whether autocast triggered them."));
                return;
            }

            // Search box + Clear button
            float learnedBtnW = 84f;
            int savedSteps = TotalSavedPlanStepsCount;
            float planBtnW = savedSteps > 0 ? 106f : 90f;
            int stagedCount = TotalStagedActionsCount;
            float confirmBlockW = planModeActive
                ? (stagedCount > 0 ? 154f : (savedSteps > 0 ? 110f : 70f))
                : 0f;
            float searchW = Mathf.Max(68f, bar.width - (clearW + histBtnW + learnedBtnW + planBtnW + confirmBlockW + 39f));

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

            // Cast History mini-tab toggle
            Rect histBtnRect = new Rect(x, y, histBtnW, h);
            if (Widgets.ButtonText(histBtnRect, histBtnLbl))
                ShowCastHistoryTab = true;
            TooltipHandler.TipRegion(histBtnRect, UxTr(
                "TM_Grimoire_HistoryTabTip",
                "View recent cast spells and martial abilities, including who cast them, on which target, and whether autocast triggered them."));
            x += histBtnW + 5f;

            // Learned-only filter toggle
            if (filterLearnedOnly) GUI.color = new Color(0.55f, 0.92f, 0.65f);
            if (Widgets.ButtonText(new Rect(x, y, learnedBtnW, h), UxTr("TM_Grimoire_LearnedOnly", "Learned")))
                FilterLearnedOnly = !filterLearnedOnly;
            GUI.color = prevCol;
            x += learnedBtnW + 5f;

            // Plan / Advance Auto-Level Queue toggle
            if (planModeActive) GUI.color = new Color(0.98f, 0.84f, 0.38f);
            else if (savedSteps > 0) GUI.color = new Color(0.56f, 0.90f, 1.00f);

            string planBtnLabel = savedSteps > 0
                ? $"{UxTr("TM_Grimoire_PlanMode", "Plan SP")} [{savedSteps}]"
                : UxTr("TM_Grimoire_PlanMode", "Plan SP");
            Rect planBtnRect = new Rect(x, y, planBtnW, h);
            if (Widgets.ButtonText(planBtnRect, planBtnLabel))
                PlanModeActive = !planModeActive;
            GUI.color = prevCol;
            TooltipHandler.TipRegion(planBtnRect, UxTr(
                "TM_Grimoire_PlanModeTip",
                "Plan skill points in advance (even at 0 SP). Saved upgrades are automatically purchased in order as the pawn levels up, suppressing level-up pop-ups."));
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

                    float rstW = Mathf.Max(58f, bar.xMax - x - 6f);
                    if (Widgets.ButtonText(new Rect(x, y, rstW, h), UxTr("TM_Grimoire_PlanReset", "Reset")))
                        ResetStagedPlan();
                }
                else if (savedSteps > 0)
                {
                    float clrW = Mathf.Max(86f, bar.xMax - x - 6f);
                    GUI.color = new Color(0.98f, 0.62f, 0.52f);
                    if (Widgets.ButtonText(new Rect(x, y, clrW, h), $"{UxTr("TM_Grimoire_PlanClearSaved", "Clear Plan")} ({savedSteps})"))
                    {
                        SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                        ClearSavedAutoPlan();
                    }
                    GUI.color = prevCol;
                }
                else
                {
                    float rstW = Mathf.Max(58f, bar.xMax - x - 6f);
                    if (Widgets.ButtonText(new Rect(x, y, rstW, h), UxTr("TM_Grimoire_PlanReset", "Reset")))
                        ResetStagedPlan();
                }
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

        private static int CountExactTokens(List<string> queue, string token)
        {
            if (queue == null || queue.Count == 0 || string.IsNullOrEmpty(token)) return 0;
            int c = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                if (string.Equals(queue[i], token, StringComparison.Ordinal))
                    c++;
            }
            return c;
        }

        private bool IsSavedLearnIdQueued(bool mightBranch, string id)
        {
            var q = ClassProgression.TM_GrimoireAutoPlan.GetQueue(pawn, !mightBranch);
            return CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + id) > 0;
        }

        private int SavedMagicStatCount(MagicPowerSkill stat)
            => stat?.label == null ? 0 : CountExactTokens(magic?.MagicData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixStat + stat.label);

        private int SavedMightStatCount(MightPowerSkill stat)
            => stat?.label == null ? 0 : CountExactTokens(might?.MightData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixStat + stat.label);

        private bool IsSavedMagicLearnQueued(MagicPower power)
        {
            if (power == null) return false;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power);
            string cur = power.abilityDef?.defName;
            var q = magic?.MagicData?.AutoSkillPlanQueue;
            return (!string.IsNullOrEmpty(root) && CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + root) > 0)
                || (!string.IsNullOrEmpty(cur) && cur != root && CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + cur) > 0);
        }

        private bool IsSavedMightLearnQueued(MightPower power)
        {
            if (power == null) return false;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power);
            string cur = power.abilityDef?.defName;
            var q = might?.MightData?.AutoSkillPlanQueue;
            return (!string.IsNullOrEmpty(root) && CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + root) > 0)
                || (!string.IsNullOrEmpty(cur) && cur != root && CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixLearn + cur) > 0);
        }

        private int SavedMagicPowerCount(MagicPower power)
        {
            if (power == null) return 0;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power);
            return string.IsNullOrEmpty(root) ? 0 : CountExactTokens(magic?.MagicData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixPowerLevel + root);
        }

        private int SavedMightPowerCount(MightPower power)
        {
            if (power == null) return 0;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power);
            return string.IsNullOrEmpty(root) ? 0 : CountExactTokens(might?.MightData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixPowerLevel + root);
        }

        private int SavedMagicSkillCount(MagicPower power, TMAbilityDef ability, MagicPowerSkill skill)
        {
            if (skill?.label == null) return 0;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMagicRootId(power) ?? ability?.defName;
            return string.IsNullOrEmpty(root) ? 0 : CountExactTokens(magic?.MagicData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixSkill + root + "|" + skill.label);
        }

        private int SavedMightSkillCount(MightPower power, TMAbilityDef ability, MightPowerSkill skill)
        {
            if (skill?.label == null) return 0;
            string root = ClassProgression.TM_GrimoireAutoPlan.CanonicalMightRootId(power) ?? ability?.defName;
            return string.IsNullOrEmpty(root) ? 0 : CountExactTokens(might?.MightData?.AutoSkillPlanQueue, ClassProgression.TM_GrimoireAutoPlan.PrefixSkill + root + "|" + skill.label);
        }

        private int SavedFiniteSkillCount(string abilityDefName, bool mightBranch, int line)
        {
            if (string.IsNullOrEmpty(abilityDefName)) return 0;
            var q = ClassProgression.TM_GrimoireAutoPlan.GetQueue(pawn, !mightBranch);
            return CountExactTokens(q, ClassProgression.TM_GrimoireAutoPlan.PrefixFinite + abilityDefName + "|" + line);
        }

        private int StagedMagicStatExtra(MagicPowerSkill stat)
            => planModeActive ? SavedMagicStatCount(stat) + (stat?.label != null && stagedMagicStats.TryGetValue(stat.label, out int v) ? v : 0) : 0;

        private int StagedMightStatExtra(MightPowerSkill stat)
            => planModeActive ? SavedMightStatCount(stat) + (stat?.label != null && stagedMightStats.TryGetValue(stat.label, out int v) ? v : 0) : 0;

        private bool IsStagedMagicLearned(MagicPower power)
            => planModeActive && (IsSavedMagicLearnQueued(power) || (power?.abilityDef?.defName != null && stagedMagicLearns.Contains(power.abilityDef.defName)));

        private bool IsStagedMightLearned(MightPower power)
            => planModeActive && (IsSavedMightLearnQueued(power) || (power?.abilityDef?.defName != null && stagedMightLearns.Contains(power.abilityDef.defName)));

        private int StagedMagicPowerExtra(MagicPower power)
            => planModeActive ? SavedMagicPowerCount(power) + (power?.abilityDef?.defName != null && stagedMagicPowerLevels.TryGetValue(power.abilityDef.defName, out int v) ? v : 0) : 0;

        private int StagedMightPowerExtra(MightPower power)
            => planModeActive ? SavedMightPowerCount(power) + (power?.abilityDef?.defName != null && stagedMightPowerLevels.TryGetValue(power.abilityDef.defName, out int v) ? v : 0) : 0;

        private int StagedMagicSkillExtra(TMAbilityDef ability, MagicPowerSkill skill, MagicPower power = null)
            => planModeActive ? SavedMagicSkillCount(power, ability, skill) + (ability?.defName != null && skill?.label != null && stagedMagicSkills.TryGetValue(SkillStageKey(ability.defName, skill.label), out int v) ? v : 0) : 0;

        private int StagedMightSkillExtra(TMAbilityDef ability, MightPowerSkill skill, MightPower power = null)
            => planModeActive ? SavedMightSkillCount(power, ability, skill) + (ability?.defName != null && skill?.label != null && stagedMightSkills.TryGetValue(SkillStageKey(ability.defName, skill.label), out int v) ? v : 0) : 0;

        private int StagedFiniteSkillExtra(string abilityDefName, bool mightBranch, int line)
        {
            if (!planModeActive || string.IsNullOrEmpty(abilityDefName)) return 0;
            var dict = mightBranch ? stagedFiniteMightSkills : stagedFiniteMagicSkills;
            return SavedFiniteSkillCount(abilityDefName, mightBranch, line)
                + (dict.TryGetValue(SkillStageKey(abilityDefName, line.ToString()), out int v) ? v : 0);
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
