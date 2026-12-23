using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic
{
    /// <summary>
    /// Full character grimoire window, Isekai-styled: class levels, XP and mana at
    /// the top, then one card per spell/skill with its description, upgrade button
    /// and per-skill upgrade rows with visible explanations — the whole progression
    /// UI of the Magic/Might tabs in a single centered, scrolling window.
    /// </summary>
    public partial class Window_TMGrimoire : Window
    {
        private const float IconSize = 46f;

        private static readonly Color BarBg = Hud.TMResourcePalette.BarBackground;
        private static Color BarMp => Hud.TMResourcePalette.Mana;
        private static readonly Color BarXp = new Color(0.90f, 0.75f, 0.25f);
        private static readonly Color TextGray = new Color(0.60f, 0.60f, 0.66f);
        private static readonly Color Purple = new Color(0.65f, 0.40f, 0.85f);
        private static Color ResStamina => Hud.TMResourcePalette.Stamina;
        private static Color ResPsionic => Hud.TMResourcePalette.Psionic;
        private static Color ResHate => Hud.TMResourcePalette.Hate;
        private static Color ResBlood => Hud.TMResourcePalette.Blood;
        private static Color ResChi => Hud.TMResourcePalette.Chi;
        private static Color ResSpirit => Hud.TMResourcePalette.Spirit;

        private Pawn pawn;
        private Pawn possessionHost;
        private CompAbilityUserMagic magic;
        private CompAbilityUserMight might;
        private Vector2 scrollPos;
        private bool followSelectedPawn = true;
        private Pawn lastObservedSelectedPawn;
        private bool selectionTrackerInitialized;
        private readonly Hud.TM_SpellRehearsalState rehearsalTheater = new Hud.TM_SpellRehearsalState();

        public Pawn CurrentPawn => pawn;
        public Pawn CurrentPossessionHost => possessionHost;
        public bool FollowSelectedPawn
        {
            get => followSelectedPawn;
            set => followSelectedPawn = value;
        }

        private void TriggerSpellPreview(TMAbilityDef ability)
        {
            if (ability == null) return;
            rehearsalTheater.SetAbility(pawn, ability);
            rehearsalTheater.Restart();
            if (compactLayout)
                Hud.Window_SpellRehearsal.Open(pawn, ability);
        }

        public override Vector2 InitialSize => FitWindow(UI.screenWidth, UI.screenHeight);

        // Entry points share a single grimoire window, including tab and gizmo opens.
        public static void OpenFor(Pawn pawn) => OpenForHost(pawn, null);

        internal static void OpenForHost(Pawn pawn, Pawn host)
        {
            if (pawn == null) return;
            System.Collections.Generic.IList<Window> windows = Find.WindowStack.Windows;
            Window_TMGrimoire reused = null;
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (windows[i] is Window_TMGrimoire existing)
                {
                    if (reused == null)
                    {
                        reused = existing;
                    }
                    else
                    {
                        Find.WindowStack.TryRemove(existing, doCloseSound: false);
                    }
                }
            }
            if (reused != null)
            {
                reused.BindPawn(pawn, host);
                reused.CaptureObservedSelection();
                return;
            }
            var created = new Window_TMGrimoire(pawn) { possessionHost = host };
            created.CaptureObservedSelection();
            Find.WindowStack.Add(created);
        }

        public Window_TMGrimoire(Pawn pawn)
        {
            this.pawn = pawn;
            magic = pawn?.GetCompAbilityUserMagic();
            might = pawn?.GetCompAbilityUserMight();
            CaptureObservedSelection();
            forcePause = false;
            doCloseX = true;
            absorbInputAroundWindow = false;
            closeOnAccept = false;
            closeOnCancel = true;
        }

        internal static Selector SafeSelector => (Current.Root?.uiRoot as UIRoot_Play)?.mapUI?.selector;

        internal void CaptureObservedSelection()
        {
            lastObservedSelectedPawn = SafeSelector?.SingleSelectedThing as Pawn;
            selectionTrackerInitialized = true;
        }

        public static bool TryResolveGrimoireTarget(Pawn selectedBody, out Pawn targetPawn, out Pawn targetHost)
        {
            targetPawn = null;
            targetHost = null;
            if (selectedBody == null || selectedBody.Destroyed || selectedBody.Dead)
                return false;
            if (selectedBody.Faction == null || !selectedBody.Faction.IsPlayer)
                return false;

            if (SpiritHostActivities.GrimoireOwner(selectedBody) is Pawn spiritOwner && spiritOwner != null && !spiritOwner.Destroyed)
            {
                targetPawn = spiritOwner;
                targetHost = spiritOwner == selectedBody ? null : selectedBody;
                return true;
            }

            if (Hud.TMAbilityBarOverlay.HasGrimoireEligibility(selectedBody)
                || selectedBody.GetCompAbilityUserMagic()?.IsMagicUser == true
                || selectedBody.GetCompAbilityUserMight()?.IsMightUser == true)
            {
                targetPawn = selectedBody;
                targetHost = null;
                return true;
            }

            return false;
        }

        public bool BindPawn(Pawn nextPawn, Pawn nextHost = null)
        {
            if (nextPawn == null || nextPawn.Destroyed)
                return false;
            if (ReferenceEquals(nextPawn, pawn) && ReferenceEquals(nextHost, possessionHost))
                return false;

            pawn = nextPawn;
            possessionHost = nextHost;
            magic = nextPawn.GetCompAbilityUserMagic();
            might = nextPawn.GetCompAbilityUserMight();

            ResetStagedPlan();
            scrollPos = Vector2.zero;
            classScroll = Vector2.zero;
            detailsScroll = Vector2.zero;
            filtersBuilt = false;
            progressionSnapshot = null;
            progressionRevision = 0;
            penalizedWorkSkills = null;
            magicStats = null;
            mightStats = null;
            magicFilter = null;
            mightFilter = null;
            magicRenderable = null;
            mightRenderable = null;
            chaosSnapshot.Clear();
            learnedMagicSnapshot.Clear();
            learnedMightSnapshot.Clear();
            viewHeightKey = long.MinValue;
            rehearsalTheater.Ability = null;
            rehearsalTheater.Restart();
            return true;
        }

        public bool SyncWithSelectedPawnIfChanged()
        {
            Pawn currentSelected = SafeSelector?.SingleSelectedThing as Pawn;
            if (!selectionTrackerInitialized)
            {
                selectionTrackerInitialized = true;
                lastObservedSelectedPawn = currentSelected;
                return false;
            }
            if (ReferenceEquals(currentSelected, lastObservedSelectedPawn))
                return false;

            lastObservedSelectedPawn = currentSelected;
            if (!followSelectedPawn || currentSelected == null)
                return false;

            if (TryResolveGrimoireTarget(currentSelected, out Pawn nextOwner, out Pawn nextHost))
                return BindPawn(nextOwner, nextHost);

            return false;
        }

        private void DrawCompactContents(Rect inRect)
        {
            EnsureFilters();

            float viewWidth = inRect.width - 20f;

            // the whole header (title, portrait, pawn name, class description) scrolls
            // with the content — a fixed header left a tiny viewport on small screens
            string classDesc = ClassDescription();
            var details = LearningDetails();
            if (!details.NullOrEmpty()) classDesc += "\n\n" + details;
            Text.Font = GameFont.Tiny;
            float headerH = 34f + 96f + 12f;
            if (!classDesc.NullOrEmpty())
            {
                headerH += Text.CalcHeight(classDesc, viewWidth) + 8f;
            }
            Text.Font = GameFont.Small;

            var bars = GetResourceBars();
            bool hasAspectSelector = Visuals.ElementalVisualAspects.HasSelectorFor(pawn);
            bool hasAuraSelector = Visuals.ClassAuraPreference.HasSelectorFor(pawn);
            float compactAspectH = (hasAspectSelector || hasAuraSelector) ? 58f : 0f;
            Rect view = new Rect(0f, 0f, viewWidth, Mathf.Max(headerH + 40f + compactAspectH + ResourcesPanelHeight(bars.Count) + MeasureViewHeightCached(viewWidth) + InitiationControlsHeight(), inRect.height));
            Widgets.BeginScrollView(inRect, ref scrollPos, view);
            try
            {
                float y = 0f;
                DrawHeaderWithColonistSwitcher(new Rect(0f, y, viewWidth, 32f));
                RenderTexture portrait = PortraitsCache.Get(pawn, new Vector2(72f, 96f), Rot4.South);
                Rect portraitRect = new Rect(0f, y + 34f, 72f, 96f);
                TorannMagic.Utils.TMIsekaiUI.Panel(portraitRect);
                GUI.DrawTexture(portraitRect, portrait, ScaleMode.ScaleToFit);
                float nameX = 80f;
                Label(new Rect(nameX, y + 40f, viewWidth - nameX, 18f),
                    pawn.LabelShortCap, TextAnchor.MiddleLeft, Color.white);
                Label(new Rect(nameX, y + 60f, viewWidth - nameX, 18f),
                    "— " + ClassLabel(), TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.LabelGold);
                y += 34f + 96f + 12f;

                if (!classDesc.NullOrEmpty())
                {
                    Text.Font = GameFont.Tiny;
                    float dh = Text.CalcHeight(classDesc, viewWidth);
                    Label(new Rect(0f, y, viewWidth, dh), classDesc, TextAnchor.UpperLeft, TextGray);
                    y += dh + 8f;
                }
                Text.Font = GameFont.Small;
                y += 4f;

                DrawInitiationControls(viewWidth, y);
                y += InitiationControlsHeight();
                y = DrawResourcesBlock(view, y, bars);
                if (compactAspectH > 0f)
                {
                    if (hasAspectSelector && hasAuraSelector)
                    {
                        float halfW = (viewWidth - 6f) * 0.5f;
                        Rect aspCard = new Rect(0f, y, halfW, 52f);
                        Rect auraCard = new Rect(halfW + 6f, y, halfW, 52f);
                        TorannMagic.Utils.TMIsekaiUI.Panel(aspCard);
                        Visuals.ElementalVisualAspects.DrawGrimoireSelector(pawn, aspCard.ContractedBy(6f));
                        TorannMagic.Utils.TMIsekaiUI.Panel(auraCard);
                        Visuals.ClassAuraPreference.DrawGrimoireSelector(pawn, auraCard.ContractedBy(6f));
                    }
                    else if (hasAspectSelector)
                    {
                        Rect aspCard = new Rect(0f, y, viewWidth, 52f);
                        TorannMagic.Utils.TMIsekaiUI.Panel(aspCard);
                        Visuals.ElementalVisualAspects.DrawGrimoireSelector(pawn, aspCard.ContractedBy(6f));
                    }
                    else
                    {
                        Rect auraCard = new Rect(0f, y, viewWidth, 52f);
                        TorannMagic.Utils.TMIsekaiUI.Panel(auraCard);
                        Visuals.ClassAuraPreference.DrawGrimoireSelector(pawn, auraCard.ContractedBy(6f));
                    }
                    y += 58f;
                }
                DrawSpellToolbar(new Rect(0f, y, viewWidth, 34f));
                y += 40f;

                if (showCastHistoryTab)
                {
                    y = DrawCastHistorySection(view, y);
                }
                else
                {
                    if (HasMagicPage && magic.MagicData != null)
                    {
                        y = DrawMagicSection(view, y);
                    }

                    if (might != null && might.IsMightUser && might.MightData != null)
                    {
                        y = DrawMightSection(view, y);
                    }

                    y = DrawSleepingSection(view, y);
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        // Ф4 step 4: knowledge entries whose def is gone render as grey cards;
        // they wake up automatically if the def returns (or an XML spellId
        // remaps them).
        private float DrawSleepingSection(Rect view, float y)
        {
            List<SpellKnowledge> sleeping = GrimoireKnowledge.SleepingSpells(pawn);
            if (sleeping.Count == 0)
            {
                return y;
            }
            Text.Font = GameFont.Medium;
            Label(new Rect(0f, y, view.width, 26f), "TM_SleepingSpells".Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TextGray);
            y += 30f;
            Text.Font = GameFont.Small;
            foreach (SpellKnowledge spell in sleeping)
            {
                Rect card = new Rect(0f, y, view.width, 48f);
                TorannMagic.Utils.TMIsekaiUI.Panel(card);
                GUI.color = TextGray;
                Label(new Rect(card.x + 10f, card.y + 6f, card.width - 20f, 22f),
                    GrimoireKnowledge.DisplayName(spell.spellId), TextAnchor.MiddleLeft, TextGray);
                Text.Font = GameFont.Tiny;
                Label(new Rect(card.x + 10f, card.y + 28f, card.width - 20f, 16f),
                    "TM_SleepingSpellsDesc".Translate(), TextAnchor.MiddleLeft, TextGray);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                y += card.height + 8f;
            }
            return y + 12f;
        }

        #region Magic

        private float DrawMagicSection(Rect view, float y)
        {
            Text.Font = GameFont.Medium;
            Label(new Rect(0f, y, view.width, 26f), "TM_Header".Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.HeaderGold);
            y += 30f;

            int points = planModeActive ? RemainingMagicPlanBudget : magic.MagicData.MagicAbilityPoints;
            if (compactLayout) y = DrawClassProgress(view, y, true);

            // global stat skills (Clarity / Focus / Spirit), 1 point per level
            y = DrawSpiritWork(view, y);
            y = DrawStatBlock(view, y, "TM_Stats", magicStats);

            foreach (MagicPower power in magic.MagicData.AllMagicPowers)
            {
                TMAbilityDef ability = power.abilityDef as TMAbilityDef;
                if (ability == null || !magicRenderable.Contains(power) || !MatchesMagicPowerFilter(power))
                {
                    continue;
                }
                y = DrawMagicPowerCard(view, y, power, points);
            }
            return y + 12f;
        }

        private float DrawMagicPowerCard(Rect view, float y, MagicPower power, int points)
        {
            TMAbilityDef ability = (TMAbilityDef)power.abilityDef;
            string desc = power.abilityDescDef?.description;
            if (power.level > 0 && power.level < power.maxLevel && power.nextLevelAbilityDescDef?.description != null)
            {
                desc += "\n\n" + "TM_MCU_NextLevel".Translate() + "\n" + power.nextLevelAbilityDescDef.description;
            }
            float descWidth = view.width - 24f - IconSize - 10f;
            float descHeight = PowerDescriptionHeight(power, view.width);
            string title = MagicTitle(power);
            bool showAutoBtn = CanShowMagicAutocastButton(ability, power);
            float extraRightW = showAutoBtn ? 64f : 0f;
            float headerHeight = PowerHeaderHeight(title, view.width, extraRightW);
            bool directClassAccess = HasClassicClassUpgradeAccess(power);
            List<MagicPowerSkill> skills = GetMagicSkills(power, ability, directClassAccess);
            float skillRows = 0f;
            foreach (MagicPowerSkill sk in skills)
            {
                int displayLevel = MagicSkillDisplayLevel(ability, sk, directClassAccess) + StagedMagicSkillExtra(ability, sk, power);
                int displayMax = MagicSkillDisplayMax(sk, directClassAccess);
                int savedPreview = planModeActive ? 0 : SavedMagicSkillCount(power, ability, sk);
                string txt = SkillRowText(sk.label, displayLevel, displayMax, sk.desc);
                if (savedPreview > 0) txt += $" [→+{savedPreview}]";
                skillRows += SkillRowHeight(txt, view.width - 16f - 50f) + 10f;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ability);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, skills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int dispRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl) + StagedFiniteSkillExtra(finiteId, false, fl);
                int savedPreview = planModeActive ? 0 : SavedFiniteSkillCount(finiteId, false, fl);
                string txt = FiniteSkillRowText(finiteId, fl, dispRank);
                if (savedPreview > 0) txt += $" [→+{savedPreview}]";
                skillRows += SkillRowHeight(txt, view.width - 16f - 50f) + 10f;
            }
            float cardHeight = Mathf.Max(IconSize, headerHeight + descHeight) + skillRows + 16f + 8f;

            Rect card = new Rect(0f, y, view.width, cardHeight);
            TorannMagic.Utils.TMIsekaiUI.Panel(card);
            Text.Font = GameFont.Small;

            Rect icon = new Rect(card.x + 10f, card.y + 10f, IconSize, IconSize);
            if (power.Icon != null)
            {
                GUI.color = power.learned ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                Widgets.DrawTextureFitted(icon, power.Icon, 1f);
                GUI.color = Color.white;
            }

            float titleX = icon.xMax + 10f;
            Label(new Rect(titleX, card.y + 8f, Mathf.Max(40f, card.width - (titleX - card.x) - 178f - extraRightW), headerHeight - 12f),
                title,
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.LabelGold);

            Rect action = new Rect(card.xMax - 142f, card.y + 8f, 132f, 24f);
            Rect prevBtn = new Rect(action.x - 28f, card.y + 8f, 24f, 24f);
            if (showAutoBtn)
            {
                Rect autoBtn = new Rect(prevBtn.x - 64f, card.y + 8f, 60f, 24f);
                bool autoNow = Hud.TMAbilityBarOverlay.IsAutocastEnabledForDisplay(pawn, power);
                if (DrawGrimoireAutocastButton(autoBtn, autoNow))
                {
                    AutoCast.AutocastPolicy.ToggleAutocast(magic, power);
                    bool autoNext = Hud.TMAbilityBarOverlay.IsAutocastEnabledForDisplay(pawn, power);
                    if (autoNext != autoNow)
                    {
                        (autoNext ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
                    }
                }
            }
            if (Widgets.ButtonText(prevBtn, "▶"))
                TriggerSpellPreview(ability);
            TooltipHandler.TipRegion(prevBtn, "TM_VfxPreview_Tooltip".CanTranslate() ? "TM_VfxPreview_Tooltip".Translate().ToString() : "Preview ability VFX");
            DrawMagicPowerAction(action, power, points);

            if (!string.IsNullOrEmpty(desc))
            {
                Rect descRect = new Rect(titleX, card.y + headerHeight, descWidth, descHeight);
                Text.Font = GameFont.Tiny;
                Widgets.Label(descRect, desc);
            }

            float sy = card.y + Mathf.Max(IconSize, headerHeight + descHeight) + 6f;
            bool powerLearnedNow = power.learned || IsStagedMagicLearned(power);
            foreach (MagicPowerSkill skill in skills)
            {
                int stagedExtra = StagedMagicSkillExtra(ability, skill, power);
                int savedPreview = planModeActive ? 0 : SavedMagicSkillCount(power, ability, skill);
                int displayLevel = MagicSkillDisplayLevel(ability, skill, directClassAccess) + stagedExtra;
                int displayMax = MagicSkillDisplayMax(skill, directClassAccess);
                bool canUp = directClassAccess && powerLearnedNow && (skill.level + stagedExtra) < skill.levelMax && points >= skill.costToLevel;
                string skillText = SkillRowText(skill.label, displayLevel, displayMax, skill.desc);
                if (savedPreview > 0) skillText += $" [→+{savedPreview}]";
                float rowH = SkillRowHeight(skillText, card.width - 16f - 50f);
                Rect skillLabel = new Rect(card.x + 16f, sy, card.width - 16f - 50f, rowH);
                Text.Font = GameFont.Tiny;
                Label(skillLabel, skillText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive) StageMagicSkill(ability, power, skill);
                    else TM_SyncedCommands.UpgradeMagicSkill(pawn, ability?.defName, skill.label, skill.level);
                }
                else if (powerLearnedNow && displayLevel >= displayMax)
                {
                    Label(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 10f;
            }
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int baseRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl);
                int stagedExtra = StagedFiniteSkillExtra(finiteId, false, fl);
                int savedPreview = planModeActive ? 0 : SavedFiniteSkillCount(finiteId, false, fl);
                int displayRank = baseRank + stagedExtra;
                bool ownsOrStaged = ClassProgression.FiniteSkillTrees.Owns(pawn, finiteId) || IsStagedMagicLearned(power);
                bool canUp = powerLearnedNow && ownsOrStaged && displayRank < 3 && points >= 1;
                string skillText = FiniteSkillRowText(finiteId, fl, displayRank);
                if (savedPreview > 0) skillText += $" [→+{savedPreview}]";
                float rowH = SkillRowHeight(skillText, card.width - 16f - 50f);
                Rect skillLabel = new Rect(card.x + 16f, sy, card.width - 16f - 50f, rowH);
                Text.Font = GameFont.Tiny;
                Label(skillLabel, skillText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive) StageFiniteSkill(finiteId, false, fl);
                    else ClassProgression.ProgressionCommands.BuySkill(pawn, finiteId, fl, baseRank);
                }
                else if (powerLearnedNow && displayRank >= 3)
                {
                    Label(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 10f;
            }

            return y + cardHeight + 10f;
        }

        private void DrawMagicPowerAction(Rect rect, MagicPower power, int points)
        {
            if (!Odyssey.SpaceSpellProgression.Visible(power)) return;
            if (!ClassProgression.ClassSpellAccess.CanLearn(pawn, power))
            {
                // Full stage requirement is in the measured title, not a 24px action slot.
                TooltipHandler.TipRegion(rect, "TM_ProgressionStageLocked".Translate());
                return;
            }
            bool learnedNow = power.learned || IsStagedMagicLearned(power);
            int stagedLvl = StagedMagicPowerExtra(power);
            int savedLvlPreview = planModeActive ? 0 : SavedMagicPowerCount(power);
            bool savedLearnPreview = !planModeActive && !power.learned && IsSavedMagicLearnQueued(power);
            if (!learnedNow)
            {
                if (points < power.learnCost)
                {
                    string lbl = savedLearnPreview
                        ? $"→ {"TM_Learn".Translate()} ({power.learnCost})"
                        : "TM_MCU_PointsToLearn".Translate(power.learnCost) + "TM_Learn".Translate();
                    Label(rect, lbl, TextAnchor.MiddleCenter, savedLearnPreview ? TorannMagic.Utils.TMIsekaiUI.LabelGold : TextGray);
                    return;
                }
                if (Widgets.ButtonText(rect, "TM_Learn".Translate() + " (" + power.learnCost + ")", true, false, true))
                {
                    if (planModeActive) StageMagicLearn(power);
                    else TM_SyncedCommands.LearnMagicPower(pawn, power.abilityDef?.defName);
                }
                return;
            }

            if (power.maxLevel <= 0)
            {
                Label(rect, "TM_GrimoireLearned".Translate(), TextAnchor.MiddleCenter, TextGray);
                return;
            }
            if (!HasClassicClassUpgradeAccess(power))
            {
                Label(rect, "TM_GrimoireLearned".Translate(), TextAnchor.MiddleCenter, TextGray);
                return;
            }
            if (power.level + stagedLvl >= power.maxLevel)
            {
                Label(rect, "TM_GrimoireRankMax".Translate(), TextAnchor.MiddleCenter, TextGray);
                return;
            }
            if (points < power.costToLevel)
            {
                string lbl = savedLvlPreview > 0
                    ? $"[→+{savedLvlPreview}] " + "TM_MCU_PointsToLearn".Translate(power.costToLevel)
                    : "TM_MCU_PointsToLearn".Translate(power.costToLevel).ToString();
                Label(rect, lbl, TextAnchor.MiddleCenter, savedLvlPreview > 0 ? TorannMagic.Utils.TMIsekaiUI.LabelGold : TextGray);
                return;
            }
            if (Widgets.ButtonText(rect, "TM_LevelUp".Translate() + " (" + power.costToLevel + ")", true, false, true))
            {
                if (planModeActive) StageMagicPowerLevel(power);
                else TM_SyncedCommands.LevelUpMagicPower(pawn, power.abilityDef?.defName, power.level);
            }
        }

        private bool HasClassicClassUpgradeAccess(MagicPower power)
        {
            if (power == null || magic?.MagicData == null) return false;
            if (ClassProgression.ClassIdentity.TryGetState(pawn, out _)) return true;
            if (ClassProgression.SpiritProgression.HasGrimoire(pawn)) return true;
            if (magic.MagicData.MagicPowersStandalone.Contains(power)
                || magic.MagicData.MagicPowersCustomStandalone.Contains(power)
                || TM_ClassState.IsIndependentCustomCantrip(magic, power)
                || chaosSnapshot.Contains(power))
                return true;
            List<MagicPower> classGroup = GetMagicClassGroup();
            if (classGroup != null && classGroup.Contains(power)) return true;
            List<TMAbilityDef> ownDefs = OwnMagicClassDefs();
            return power.TMabilityDefs != null && power.TMabilityDefs.Any(d => d is TMAbilityDef tm && ownDefs.Contains(tm));
        }

        private static bool IsCantripScaledClassSpell(TMAbilityDef ability)
            => ability != null && (ability == TorannMagicDefOf.TM_Teleport
                || ability == TorannMagicDefOf.TM_Heal
                || ability == TorannMagicDefOf.TM_SummonMinion);

        private int CantripBonusTier(string skillLabel)
        {
            if (magic?.MagicData == null || !TM_Calc.HasCantrips(pawn, magic) || string.IsNullOrEmpty(skillLabel)) return 0;
            if (skillLabel.EndsWith("_pwr", System.StringComparison.Ordinal))
                return (magic.MagicData.MagicPowerSkill_Cantrips.FirstOrDefault(s => s.label == "TM_Cantrips_pwr")?.level ?? 0) / 5;
            if (skillLabel.EndsWith("_ver", System.StringComparison.Ordinal))
                return (magic.MagicData.MagicPowerSkill_Cantrips.FirstOrDefault(s => s.label == "TM_Cantrips_ver")?.level ?? 0) / 5;
            return 0;
        }

        private int MagicSkillDisplayLevel(TMAbilityDef ability, MagicPowerSkill skill, bool directClassAccess)
        {
            if (skill == null) return 0;
            if (directClassAccess || !IsCantripScaledClassSpell(ability)) return skill.level;
            return Mathf.Max(skill.level, CantripBonusTier(skill.label));
        }

        private static int MagicSkillDisplayMax(MagicPowerSkill skill, bool directClassAccess)
        {
            if (skill == null) return 0;
            if (directClassAccess) return skill.levelMax;
            // Cantrips grants up to tier 3 class improvements (levels 5 / 10 / 15).
            return Mathf.Max(skill.level, Mathf.Min(3, skill.levelMax));
        }

        private List<MagicPowerSkill> GetMagicSkills(MagicPower power, TMAbilityDef ability, bool directClassAccess)
        {
            List<MagicPowerSkill> raw = GetMagicSkills(ability);
            if (directClassAccess) return raw;
            bool cantripScaled = TM_Calc.HasCantrips(pawn, magic) && IsCantripScaledClassSpell(ability);
            if (!cantripScaled)
            {
                // If an existing save already has points invested on a cross-class scroll spell,
                // keep all 3 skill rows visible together rather than hiding only unspent 0-level siblings.
                bool anyInvested = false;
                for (int i = 0; i < raw.Count; i++)
                {
                    if (raw[i] != null && raw[i].level > 0) { anyInvested = true; break; }
                }
                return anyInvested ? raw : new List<MagicPowerSkill>();
            }
            List<MagicPowerSkill> filtered = new List<MagicPowerSkill>();
            foreach (MagicPowerSkill s in raw)
            {
                if (s == null) continue;
                bool isCantripLine = s.label.EndsWith("_pwr", System.StringComparison.Ordinal)
                    || s.label.EndsWith("_ver", System.StringComparison.Ordinal);
                if (isCantripLine || s.level > 0)
                    filtered.Add(s);
            }
            return filtered;
        }

        private List<MagicPowerSkill> GetMagicSkills(TMAbilityDef ability)
        {
            List<MagicPowerSkill> list = new List<MagicPowerSkill>();
            MagicPowerSkill s = magic.MagicData.GetSkill_Power(ability);
            if (s != null) list.Add(s);
            s = magic.MagicData.GetSkill_Efficiency(ability);
            if (s != null) list.Add(s);
            s = magic.MagicData.GetSkill_Versatility(ability);
            if (s != null) list.Add(s);
            return list;
        }

        private List<MagicPower> GetMagicClassGroup()
        {
            return HasMagicPage
                ? TM_ClassGroups.GetMagicClassGroup(pawn, magic.MagicData) : null;
        }

        #endregion

        #region Might

        private float DrawMightSection(Rect view, float y)
        {
            Text.Font = GameFont.Medium;
            Label(new Rect(0f, y, view.width, 26f), "TM_HeaderMight".Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.HeaderGold);
            y += 30f;

            int points = planModeActive ? RemainingMightPlanBudget : might.MightData.MightAbilityPoints;
            if (compactLayout) y = DrawClassProgress(view, y, false);

            y = DrawStatBlock(view, y, "TM_StatsMight", mightStats);

            foreach (MightPower power in might.MightData.AllMightPowers)
            {
                TMAbilityDef ability = power.abilityDef as TMAbilityDef;
                if (ability == null || !mightRenderable.Contains(power) || !MatchesMightPowerFilter(power))
                {
                    continue;
                }
                y = DrawMightPowerCard(view, y, power, points);
            }
            return y + 12f;
        }

        private float DrawMightPowerCard(Rect view, float y, MightPower power, int points)
        {
            TMAbilityDef ability = (TMAbilityDef)power.abilityDef;
            string desc = MightPowerDescription(power);
            float descWidth = view.width - 24f - IconSize - 10f;
            float descHeight = PowerDescriptionHeight(power, view.width);
            string title = MightTitle(power);
            bool showAutoBtn = CanShowMightAutocastButton(ability, power);
            float extraRightW = showAutoBtn ? 64f : 0f;
            float headerHeight = PowerHeaderHeight(title, view.width, extraRightW);
            List<MightPowerSkill> skills = GetMightSkills(ability);
            float skillRows = 0f;
            foreach (MightPowerSkill sk in skills)
            {
                int stagedExtra = StagedMightSkillExtra(ability, sk, power);
                int savedPreview = planModeActive ? 0 : SavedMightSkillCount(power, ability, sk);
                string rowText = stagedExtra > 0
                    ? MightSkillRow(ability, sk) + $" (+{stagedExtra})"
                    : (savedPreview > 0 ? MightSkillRow(ability, sk) + $" [→+{savedPreview}]" : MightSkillRow(ability, sk));
                skillRows += SkillRowHeight(rowText, view.width - 16f - 50f) + 10f;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ability);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, skills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int dispRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl) + StagedFiniteSkillExtra(finiteId, true, fl);
                int savedPreview = planModeActive ? 0 : SavedFiniteSkillCount(finiteId, true, fl);
                string txt = FiniteSkillRowText(finiteId, fl, dispRank);
                if (savedPreview > 0) txt += $" [→+{savedPreview}]";
                skillRows += SkillRowHeight(txt, view.width - 16f - 50f) + 10f;
            }
            float cardHeight = Mathf.Max(IconSize, headerHeight + descHeight) + skillRows + 16f + 8f;

            Rect card = new Rect(0f, y, view.width, cardHeight);
            TorannMagic.Utils.TMIsekaiUI.Panel(card);
            Text.Font = GameFont.Small;

            Rect icon = new Rect(card.x + 10f, card.y + 10f, IconSize, IconSize);
            if (power.Icon != null)
            {
                GUI.color = power.learned ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                Widgets.DrawTextureFitted(icon, power.Icon, 1f);
                GUI.color = Color.white;
            }

            float titleX = icon.xMax + 10f;
            Label(new Rect(titleX, card.y + 8f, Mathf.Max(40f, card.width - (titleX - card.x) - 178f - extraRightW), headerHeight - 12f),
                title,
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.LabelGold);

            Rect action = new Rect(card.xMax - 142f, card.y + 8f, 132f, 24f);
            Rect prevBtn = new Rect(action.x - 28f, card.y + 8f, 24f, 24f);
            if (showAutoBtn)
            {
                Rect autoBtn = new Rect(prevBtn.x - 64f, card.y + 8f, 60f, 24f);
                bool autoNow = Hud.TMAbilityBarOverlay.IsAutocastEnabledForDisplay(pawn, power);
                if (DrawGrimoireAutocastButton(autoBtn, autoNow))
                {
                    AutoCast.AutocastPolicy.ToggleAutocast(might, power);
                    bool autoNext = Hud.TMAbilityBarOverlay.IsAutocastEnabledForDisplay(pawn, power);
                    if (autoNext != autoNow)
                    {
                        (autoNext ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
                    }
                }
            }
            if (Widgets.ButtonText(prevBtn, "▶"))
                TriggerSpellPreview(ability);
            TooltipHandler.TipRegion(prevBtn, "TM_VfxPreview_Tooltip".CanTranslate() ? "TM_VfxPreview_Tooltip".Translate().ToString() : "Preview ability VFX");
            DrawMightPowerAction(action, power, points);

            if (!string.IsNullOrEmpty(desc))
            {
                Rect descRect = new Rect(titleX, card.y + headerHeight, descWidth, descHeight);
                Text.Font = GameFont.Tiny;
                Widgets.Label(descRect, desc);
            }

            float sy = card.y + Mathf.Max(IconSize, headerHeight + descHeight) + 6f;
            bool powerLearnedNow = power.learned || IsStagedMightLearned(power);
            foreach (MightPowerSkill skill in skills)
            {
                int stagedExtra = StagedMightSkillExtra(ability, skill, power);
                int savedPreview = planModeActive ? 0 : SavedMightSkillCount(power, ability, skill);
                bool canUp = powerLearnedNow && (skill.level + stagedExtra) < skill.levelMax && points >= skill.costToLevel;
                string skillText = stagedExtra > 0
                    ? MightSkillRow(ability, skill) + $" (+{stagedExtra})"
                    : (savedPreview > 0 ? MightSkillRow(ability, skill) + $" [→+{savedPreview}]" : MightSkillRow(ability, skill));
                float rowH = SkillRowHeight(skillText, card.width - 16f - 50f);
                Rect skillLabel = new Rect(card.x + 16f, sy, card.width - 16f - 50f, rowH);
                Text.Font = GameFont.Tiny;
                Label(skillLabel, skillText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive) StageMightSkill(ability, power, skill);
                    else TM_SyncedCommands.UpgradeMightSkill(pawn, ability?.defName, skill.label, skill.level);
                }
                else if (powerLearnedNow && skill.level + stagedExtra >= skill.levelMax)
                {
                    Label(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 10f;
            }
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int baseRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl);
                int stagedExtra = StagedFiniteSkillExtra(finiteId, true, fl);
                int savedPreview = planModeActive ? 0 : SavedFiniteSkillCount(finiteId, true, fl);
                int displayRank = baseRank + stagedExtra;
                bool ownsOrStaged = ClassProgression.FiniteSkillTrees.Owns(pawn, finiteId) || IsStagedMightLearned(power);
                bool canUp = powerLearnedNow && ownsOrStaged && displayRank < 3 && points >= 1;
                string skillText = FiniteSkillRowText(finiteId, fl, displayRank);
                if (savedPreview > 0) skillText += $" [→+{savedPreview}]";
                float rowH = SkillRowHeight(skillText, card.width - 16f - 50f);
                Rect skillLabel = new Rect(card.x + 16f, sy, card.width - 16f - 50f, rowH);
                Text.Font = GameFont.Tiny;
                Label(skillLabel, skillText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive) StageFiniteSkill(finiteId, true, fl);
                    else ClassProgression.ProgressionCommands.BuySkill(pawn, finiteId, fl, baseRank);
                }
                else if (powerLearnedNow && displayRank >= 3)
                {
                    Label(new Rect(card.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 10f;
            }

            return y + cardHeight + 10f;
        }

        private void DrawMightPowerAction(Rect rect, MightPower power, int points)
        {
            bool learnedNow = power.learned || IsStagedMightLearned(power);
            int stagedLvl = StagedMightPowerExtra(power);
            int savedLvlPreview = planModeActive ? 0 : SavedMightPowerCount(power);
            bool savedLearnPreview = !planModeActive && !power.learned && IsSavedMightLearnQueued(power);
            if (!learnedNow)
            {
                if (points < power.learnCost)
                {
                    string lbl = savedLearnPreview
                        ? $"→ {"TM_Learn".Translate()} ({power.learnCost})"
                        : "TM_MCU_PointsToLearn".Translate(power.learnCost) + "TM_Learn".Translate();
                    Label(rect, lbl, TextAnchor.MiddleCenter, savedLearnPreview ? TorannMagic.Utils.TMIsekaiUI.LabelGold : TextGray);
                    return;
                }
                if (Widgets.ButtonText(rect, "TM_Learn".Translate() + " (" + power.learnCost + ")", true, false, true))
                {
                    if (planModeActive) StageMightLearn(power);
                    else TM_SyncedCommands.LearnMightPower(pawn, power.abilityDef?.defName);
                }
                return;
            }

            if (power.maxLevel <= 0)
            {
                Label(rect, "TM_GrimoireLearned".Translate(), TextAnchor.MiddleCenter, TextGray);
                return;
            }
            if (power.level + stagedLvl >= power.maxLevel)
            {
                Label(rect, "TM_GrimoireRankMax".Translate(), TextAnchor.MiddleCenter, TextGray);
                return;
            }
            if (points < power.costToLevel)
            {
                string lbl = savedLvlPreview > 0
                    ? $"[→+{savedLvlPreview}] " + "TM_MCU_PointsToLearn".Translate(power.costToLevel)
                    : "TM_MCU_PointsToLearn".Translate(power.costToLevel).ToString();
                Label(rect, lbl, TextAnchor.MiddleCenter, savedLvlPreview > 0 ? TorannMagic.Utils.TMIsekaiUI.LabelGold : TextGray);
                return;
            }
            if (Widgets.ButtonText(rect, "TM_LevelUp".Translate() + " (" + power.costToLevel + ")", true, false, true))
            {
                if (planModeActive) StageMightPowerLevel(power);
                else TM_SyncedCommands.LevelUpMightPower(pawn, power.abilityDef?.defName, power.level);
            }
        }

        private List<MightPowerSkill> GetMightSkills(TMAbilityDef ability)
        {
            List<MightPowerSkill> list = new List<MightPowerSkill>();
            MightPowerSkill s = might.MightData.GetSkill_Power(ability);
            if (s != null) list.Add(s);
            s = might.MightData.GetSkill_Efficiency(ability);
            if (s != null) list.Add(s);
            s = might.MightData.GetSkill_Versatility(ability);
            if (s != null) list.Add(s);
            return list;
        }

        private List<MightPower> GetMightClassGroup()
        {
            if (might != null && might.IsMightUser && ClassProgression.ClassIdentity.TryGetState(pawn, out var mState))
            {
                var combined = new List<MightPower>();
                void Append(IEnumerable<MightPower> seq)
                {
                    if (seq == null) return;
                    foreach (var p in seq)
                        if (p != null && !combined.Contains(p)) combined.Add(p);
                }

                foreach (var (extra, _) in ClassProgression.AdditionalMartialRegistry.AllActive(mState))
                    Append(extra.Powers(might).Where(power => power.learned));
                if (ClassProgression.CustomClassProgression.ActiveMightPowers(pawn, might.MightData) is List<MightPower> customMight)
                    Append(customMight);
                if (ClassProgression.RangerCareer.Path(pawn) != null)
                    Append(might.MightData.MightPowersR.Where(p => p.learned));
                if (ClassProgression.BladeCareer.Path(pawn) != null)
                    Append(might.MightData.MightPowersB.Where(p => p.learned));
                if (mState.Find(ClassProgression.SniperFoundation.Id) != null)
                    Append(might.MightData.MightPowersS.Where(p => p.learned));
                if (mState.Find("rwom.gladiator") != null)
                    Append(might.MightData.MightPowersG.Where(p => p.learned));
                if (ClassProgression.WandererLessons.Path(pawn) is ClassProgression.DisciplineProgress wPath
                    && (wPath.Domain & ClassProgression.DisciplineDomain.Might) != 0)
                    Append(might.MightData.MightPowersW.Concat(ClassProgression.WandererLessons.MartialPicks(might, wPath)));

                if (combined.Count > 0)
                    return combined;
            }
            if (might != null && might.IsMightUser)
            {
                var classic = TM_ClassGroups.GetMightClassGroup(pawn, might.MightData) ?? new List<MightPower>();
                // Beta-only path choices (Reforged Maneuver / Master Sweep) are
                // not classic learnable rows for trait gladiators without
                // progression state.
                if (!ClassProgression.ClassIdentity.TryGetState(pawn, out _))
                    return classic.Where(p => p?.TMabilityDefs?.Any(
                        d => d is TMAbilityDef tm && (tm.defName == "TM_GladiatorSweep" || tm.defName == "TM_GladiatorManeuver")) != true).ToList();
                return classic;
            }
            return null;
        }

        #endregion

        private float DrawStatBlock(Rect view, float y, string headerKey, List<MagicPowerSkill> stats)
        {
            Text.Font = GameFont.Small;
            Label(new Rect(0f, y, view.width, 22f), headerKey.Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.HeaderGold);
            y += 26f;
            float statRows = 0f;
            foreach (MagicPowerSkill stat in stats)
            {
                statRows += SkillRowHeight(MagicStatText(stat), view.width - 14f - 50f) + 12f;
            }
            Rect panel = new Rect(0f, y, view.width, statRows + 14f);
            TorannMagic.Utils.TMIsekaiUI.Panel(panel);
            int points = HasMagicPage && magic.MagicData != null
                ? (planModeActive ? RemainingMagicPlanBudget : magic.MagicData.MagicAbilityPoints)
                : 0;
            float sy = panel.y + 7f;
            foreach (MagicPowerSkill stat in stats)
            {
                int stagedExtra = StagedMagicStatExtra(stat);
                int savedPreview = planModeActive ? 0 : SavedMagicStatCount(stat);
                bool canUp = (stat.level + stagedExtra) < stat.levelMax && points >= 1;
                Text.Font = GameFont.Tiny;
                string statText = stagedExtra > 0
                    ? MagicStatText(stat) + $" (+{stagedExtra})"
                    : (savedPreview > 0 ? MagicStatText(stat) + $" [→+{savedPreview}]" : MagicStatText(stat));
                float rowH = SkillRowHeight(statText, panel.width - 14f - 50f);
                Rect row = new Rect(panel.x + 14f, sy, panel.width - 14f - 50f, rowH);
                Label(row, statText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(panel.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive) { StageMagicStat(stat); points -= 1; }
                    else if (TryBuyMagicStat(stat)) points -= 1;
                }
                else if (stat.level + stagedExtra >= stat.levelMax)
                {
                    Label(new Rect(panel.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 12f;
            }
            return y + panel.height + 12f;
        }

        private bool TryBuyMagicStat(MagicPowerSkill stat)
        {
            var data = magic.MagicData;
            if (stat.level >= stat.levelMax || data.MagicAbilityPoints < 1) return false;
            int before = stat.level;
            TM_SyncedCommands.BuyMagicStat(pawn, stat.label, before);
            viewHeightKey = long.MinValue;
            return stat.level > before;
        }

        private float DrawStatBlock(Rect view, float y, string headerKey, List<MightPowerSkill> stats)
        {
            Text.Font = GameFont.Small;
            Label(new Rect(0f, y, view.width, 22f), headerKey.Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.HeaderGold);
            y += 26f;
            float statRows = 0f;
            foreach (MightPowerSkill stat in stats)
            {
                statRows += SkillRowHeight(SkillRowText(stat.label, stat.level, stat.levelMax, stat.desc), view.width - 14f - 50f) + 12f;
            }
            Rect panel = new Rect(0f, y, view.width, statRows + 14f);
            TorannMagic.Utils.TMIsekaiUI.Panel(panel);
            int points = might != null && might.IsMightUser && might.MightData != null
                ? (planModeActive ? RemainingMightPlanBudget : might.MightData.MightAbilityPoints)
                : 0;
            float sy = panel.y + 7f;
            foreach (MightPowerSkill stat in stats)
            {
                int stagedExtra = StagedMightStatExtra(stat);
                int savedPreview = planModeActive ? 0 : SavedMightStatCount(stat);
                bool canUp = (stat.level + stagedExtra) < stat.levelMax && points >= 1;
                Text.Font = GameFont.Tiny;
                string statText = SkillRowText(stat.label, stat.level + stagedExtra, stat.levelMax, stat.desc);
                if (savedPreview > 0) statText += $" [→+{savedPreview}]";
                float rowH = SkillRowHeight(statText, panel.width - 14f - 50f);
                Rect row = new Rect(panel.x + 14f, sy, panel.width - 14f - 50f, rowH);
                Label(row, statText, TextAnchor.UpperLeft, (stagedExtra > 0 || savedPreview > 0) ? TorannMagic.Utils.TMIsekaiUI.LabelGold : (canUp ? Color.white : TextGray));
                if (canUp && Widgets.ButtonText(new Rect(panel.xMax - 52f, sy - 2f, 36f, 20f), "+", true, false, true))
                {
                    if (planModeActive)
                    {
                        StageMightStat(stat);
                        points -= 1;
                    }
                    else
                    {
                        int before = stat.level;
                        TM_SyncedCommands.BuyMightStat(pawn, stat.label, before);
                        if (stat.level > before) points -= 1;
                    }
                }
                else if (stat.level + stagedExtra >= stat.levelMax)
                {
                    Label(new Rect(panel.xMax - 52f, sy - 2f, 36f, 20f), "max", TextAnchor.MiddleCenter, TextGray);
                }
                sy += rowH + 12f;
            }
            return y + panel.height + 12f;
        }

        private List<(string label, float cur, float max, string regen, Color color)> GetResourceBars()
        {
            // Same sources the vanilla energy gizmo uses: the comp's own need
            // instances and the *100 display scale, plus the real regen rate.
            List<(string label, float cur, float max, string regen, Color color)> bars =
                new List<(string, float, float, string, Color)>();

            if (might != null && might.Stamina != null)
            {
                bars.Add((might.Stamina.def.LabelCap, might.Stamina.CurInstantLevel * 100f, might.Stamina.MaxLevel * 100f,
                    RegenString(might.Stamina.lastGainPct), ResStamina));
            }
            if (magic != null && magic.Mana != null)
            {
                bars.Add((magic.Mana.def.LabelCap, magic.Mana.CurInstantLevel * 100f, magic.Mana.MaxLevel * 100f,
                    RegenString(magic.Mana.lastGainPct), BarMp));
            }
            AddHediffResource(bars, TorannMagicDefOf.TM_PsionicHD, ResPsionic, TorannMagicDefOf.TM_Artifact_PsionicBoostHD);
            Hediff hateHd = pawn?.health?.hediffSet?.hediffs?.FirstOrDefault(h => Hud.TMPinnedResourceHud.IsHateHediff(h?.def));
            if (hateHd != null)
            {
                AddHediffResource(bars, hateHd.def, ResHate, TorannMagicDefOf.TM_Artifact_HateBoostHD);
            }
            AddHediffResource(bars, TorannMagicDefOf.TM_BloodHD, ResBlood, TorannMagicDefOf.TM_Artifact_BloodBoostHD);
            AddHediffResource(bars, TorannMagicDefOf.TM_ChiHD, ResChi);
            AddHediffResource(bars, TorannMagicDefOf.TM_ApothecaryHerbsHD, Hud.TMResourcePalette.Herbs);
            if (TorannMagicDefOf.TM_LightCapacitanceHD != null)
            {
                Hediff lightHd = pawn?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_LightCapacitanceHD, false);
                HediffComp_LightCapacitance hdlc = lightHd?.TryGetComp<HediffComp_LightCapacitance>();
                if (hdlc != null)
                {
                    bars.Add((lightHd.def.LabelCap.ToString(), hdlc.LightEnergy, hdlc.LightEnergyMax, "x" + hdlc.LightPotency.ToString("0.00"), Hud.TMResourcePalette.Light));
                }
            }
            Need_Spirit spirit = pawn.needs?.TryGetNeed(TorannMagicDefOf.TM_SpiritND) as Need_Spirit;
            if (spirit != null)
            {
                bars.Add((spirit.def.LabelCap, spirit.CurLevel, spirit.MaxLevel, "", ResSpirit));
            }
            var customDefs = new HashSet<HediffDef> {TorannMagicDefOf.TM_PsionicHD,TorannMagicDefOf.TM_HateHD,TorannMagicDefOf.TM_BloodHD,TorannMagicDefOf.TM_ChiHD,TorannMagicDefOf.TM_ApothecaryHerbsHD,TorannMagicDefOf.TM_LightCapacitanceHD};
            if (hateHd?.def != null) customDefs.Add(hateHd.def);
            foreach (var custom in new[] {magic?.customClass,might?.customClass})
            {
                if (custom?.showHediffOnGizmo == true && custom.classHediff != null && customDefs.Add(custom.classHediff))
                    AddHediffResource(bars, custom.classHediff, ResCustom(custom.classIconColor));
            }

            return bars;
        }

        private float DrawResourcesBlock(Rect view, float y, List<(string label, float cur, float max, string regen, Color color)> bars)
        {
            if (bars.Count == 0)
            {
                return y;
            }

            Text.Font = GameFont.Medium;
            Label(new Rect(0f, y, view.width - 138f, 26f), "TM_GrimoireResources".Translate().CapitalizeFirst(),
                TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.HeaderGold);
            Hud.TMPinnedResourceHud.DrawGrimoirePinButton(new Rect(view.width - 132f, y + 1f, 132f, 24f), pawn, possessionHost);
            y += 30f;
            Rect panel = new Rect(0f, y, view.width, bars.Count * 54f + 14f);
            TorannMagic.Utils.TMIsekaiUI.Panel(panel);
            float sy = panel.y + 7f;
            string manaLabel = magic?.Mana?.def?.LabelCap.ToString();
            string staminaLabel = might?.Stamina?.def?.LabelCap.ToString();
            foreach ((string label, float cur, float max, string regen, Color color) in bars)
            {
                float frac = max <= 0f ? 0f : Mathf.Clamp01(cur / max);
                Text.Font = GameFont.Tiny;
                Label(new Rect(12f, sy, panel.width - 24f, 16f), label, TextAnchor.MiddleLeft, TorannMagic.Utils.TMIsekaiUI.LabelGold);
                Rect bar = new Rect(12f, sy + 19f, panel.width - 24f, 7f);
                Widgets.DrawBoxSolid(bar, BarBg);
                Widgets.DrawBoxSolid(new Rect(bar.x, bar.y, bar.width * frac, bar.height), color);
                Rect rowHit = new Rect(8f, sy, panel.width - 16f, 48f);
                if (manaLabel != null && label == manaLabel)
                {
                    var manaBd = Hud.TMUpkeepBreakdown.BuildMana(pawn);
                    Hud.TMUpkeepBreakdown.DrawReservedCapOverlay(bar, manaBd.ReservedCapFraction);
                    if (Mouse.IsOver(rowHit))
                    {
                        string tip = Hud.TMUpkeepBreakdown.FormatTooltipSection(manaBd);
                        string daily = Need_Mana.FormatDailyManaTooltipLines(pawn);
                        if (!string.IsNullOrEmpty(daily))
                            tip = string.IsNullOrEmpty(tip) ? daily : (tip + "\n" + daily);
                        TooltipHandler.TipRegion(rowHit, tip);
                    }
                }
                else if (staminaLabel != null && label == staminaLabel)
                {
                    var staminaBd = Hud.TMUpkeepBreakdown.BuildStamina(pawn);
                    Hud.TMUpkeepBreakdown.DrawReservedCapOverlay(bar, staminaBd.ReservedCapFraction);
                    if (Mouse.IsOver(rowHit))
                        TooltipHandler.TipRegion(rowHit, Hud.TMUpkeepBreakdown.FormatTooltipSection(staminaBd));
                }
                else if (TorannMagicDefOf.TM_LightCapacitanceHD != null && label == TorannMagicDefOf.TM_LightCapacitanceHD.LabelCap.ToString() && Mouse.IsOver(rowHit))
                {
                    var lightComp = pawn?.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_LightCapacitanceHD, false)?.TryGetComp<HediffComp_LightCapacitance>();
                    if (lightComp != null)
                        TooltipHandler.TipRegion(rowHit, EnergyStatusMetrics.LightTooltip(lightComp));
                }
                string value = Mathf.RoundToInt(cur) + " / " + Mathf.RoundToInt(max);
                if (!regen.NullOrEmpty()) value += "  (" + regen + ")";
                Label(new Rect(12f, sy + 29f, panel.width - 24f, 16f), value, TextAnchor.MiddleLeft, TextGray);
                sy += 54f;
            }
            return y + panel.height + 12f;
        }

        private static string RegenString(float lastGainPct)
        {
            // lastGainPct is the smoothed per-tick fraction; *200 matches the rate the
            // legacy tabs show as "X% per second".
            return (lastGainPct >= 0f ? "+" : "") + (lastGainPct * 200f).ToString("0.###") + "%/s";
        }

        private void AddHediffResource(List<(string label, float cur, float max, string regen, Color color)> bars, HediffDef def, Color color, HediffDef boost = null)
        {
            if (def == null) return;
            Hediff hediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(def, false);
            if (hediff != null)
            {
                var extra = hediff as HediffWithCompsExtra;
                float max = extra?.MaxSeverity ?? 100f;
                if (boost != null) max += pawn.health.hediffSet.GetFirstHediffOfDef(boost)?.Severity ?? 0f;
                bars.Add((extra?.GizmoLabel ?? def.LabelCap.ToString(), hediff.Severity, max, "", color));
            }
        }

        private Color ResCustom(Color iconColor)
        {
            return Color.Lerp(iconColor, Color.white, 0.25f);
        }

        #region shared

        private List<TMAbilityDef> MagicAbilityFilter(List<MagicPower> magicGroup)
        {
            var list = magicGroup == null ? new List<TMAbilityDef>()
                : magicGroup.SelectMany(p => p.TMabilityDefs).OfType<TMAbilityDef>().ToList();
            list.AddRange(OwnMagicClassDefs());
            if (magic?.MagicData != null)
                list.AddRange(magic.MagicData.AllMagicPowers.Where(p => p?.learned == true)
                    .SelectMany(p => p.TMabilityDefs).OfType<TMAbilityDef>());
            // These scroll-taught support spells are shared by all mage classes.
            // Their definitions are absent when Odyssey is disabled.
            TMAbilityDef etherShell = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_EtherShell");
            if (etherShell != null && !list.Contains(etherShell)) list.Add(etherShell);
            TMAbilityDef breachSeal = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_BreachSeal");
            if (breachSeal != null && !list.Contains(breachSeal)) list.Add(breachSeal);
            return list;
        }

        private List<TMAbilityDef> MightAbilityFilter(List<MightPower> mightGroup)
        {
            var list = mightGroup == null ? new List<TMAbilityDef>()
                : mightGroup.SelectMany(p => p.TMabilityDefs).OfType<TMAbilityDef>().ToList();
            list.AddRange(OwnMightClassDefs());
            if (might?.MightData != null)
                list.AddRange(might.MightData.AllMightPowers.Where(p => p?.learned == true)
                    .SelectMany(p => p.TMabilityDefs).OfType<TMAbilityDef>());
            return list;
        }


        // Height helpers mirror the drawing code exactly; the scroll view needs the
        // total up front or the bottom of the list is unreachable.
        // A spell's variant rank is distinct from its independently upgraded skills.
        // Single-variant spells have maxLevel == 0; that is not a maxed skill tree.
        private static string PowerRankProgress(int level, int maxLevel, bool learned)
        {
            return maxLevel > 0 ? (learned ? level + 1 : 0) + " / " + (maxLevel + 1) : "";
        }

        private static string PowerTitle(string label, int level, int maxLevel, bool learned)
        {
            string rank = PowerRankProgress(level, maxLevel, learned);
            return rank.Length == 0 ? label : label + "   " + "TM_GrimoireRank".Translate() + " " + rank;
        }

        private static string SkillRowText(string label, int level, int levelMax, string desc)
        {
            return label.Translate() + ": " + level + " / " + levelMax + "  —  " + desc.Translate();
        }

        private static float SkillRowHeight(string text, float width)
        {
            Text.Font = GameFont.Tiny;
            return Mathf.Max(20f, Text.CalcHeight(text, width) + 4f);
        }

        // DoWindowContents runs every GUI frame; the measurement walks every power
        // description and skill row with Text.CalcHeight. Cache by width + the
        // levels that can change the wrapped text (desc gains the next-level block).
        private long viewHeightKey = long.MinValue;
        private float viewHeightCache;

        private float MeasureViewHeightCached(float width)
        {
            long key = (long)(width * 4f) * 4 + (compactLayout ? 1 : 0) + (DebugSettings.godMode ? 2 : 0);
            unchecked
            {
                key = key * 31 + (spiritWorkExpanded ? 1 : 0);
                key = key * 31 + (filterLearnedOnly ? 1 : 0);
                key = key * 31 + (planModeActive ? 1 : 0);
                key = key * 31 + (showCastHistoryTab ? 1 : 0);
                key = key * 31 + (castHistoryAllColony ? 1 : 0);
                key = key * 31 + castHistoryModeFilter;
                key = key * 31 + (showCastHistoryTab ? TMCastHistory.Revision : 0);
                key = key * 31 + (pawn?.thingIDNumber ?? 0);
                key = key * 31 + StringComparer.Ordinal.GetHashCode(spellSearchQuery ?? string.Empty);
                if (spiritWorkExpanded && pawn.skills != null)
                    foreach (SkillRecord skill in pawn.skills.skills)
                        key = key * 31 + skill.Level;
                key = key * 31 + (AbilityKnowledgeComp.ActiveFor(pawn)?.Spells.Count ?? 0);
                key = key * 31 + (ClassProgression.ClassIdentity.Component(pawn)?.State?.Revision ?? 0);
                key = key * 31 + TotalStagedActionsCount * 97 + TotalSavedPlanStepsCount;
                if (HasMagicPage && magic.MagicData != null)
                {
                    foreach (MagicPower p in magic.MagicData.AllMagicPowers)
                    {
                        key = key * 31 + p.level + (p.learned ? 7 : 0);
                    }
                    foreach (MagicPowerSkill cs in magic.MagicData.AllMagicPowerSkills)
                    {
                        key = key * 31 + (cs?.level ?? 0);
                    }
                }
                if (might != null && might.IsMightUser && might.MightData != null)
                {
                    foreach (MightPower p in might.MightData.AllMightPowers)
                    {
                        key = key * 31 + p.level + (p.learned ? 7 : 0);
                    }
                    foreach (MightPowerSkill ms in might.MightData.AllMightPowerSkills)
                    {
                        key = key * 31 + (ms?.level ?? 0);
                    }
                }
            }
            if (key == viewHeightKey)
            {
                return viewHeightCache;
            }
            viewHeightKey = key;
            viewHeightCache = MeasureViewHeight(width);
            return viewHeightCache;
        }

        private float MeasureViewHeight(float width)
        {
            if (showCastHistoryTab)
                return MeasureCastHistoryHeight(width);

            EnsureFilters();
            float h = 12f;
            if (HasMagicPage && magic.MagicData != null)
            {
                h += 30f + (compactLayout ? ClassProgressHeight : 0f) + 22f;                       // header + info panel + gap + section label
                h += SpiritWorkHeight(width);
                h += StatBlockHeight(magicStats, width);
                foreach (MagicPower power in magic.MagicData.AllMagicPowers)
                {
                    TMAbilityDef ability = power.abilityDef as TMAbilityDef;
                    if (ability == null || !magicRenderable.Contains(power) || !MatchesMagicPowerFilter(power))
                    {
                        continue;
                    }
                    h += MagicPowerCardHeight(width, power) + 10f;
                }
                h += 12f;
            }
            if (might != null && might.IsMightUser && might.MightData != null)
            {
                h += 30f + (compactLayout ? ClassProgressHeight : 0f) + 22f;
                h += StatBlockHeight(mightStats, width);
                foreach (MightPower power in might.MightData.AllMightPowers)
                {
                    TMAbilityDef ability = power.abilityDef as TMAbilityDef;
                    if (ability == null || !mightRenderable.Contains(power) || !MatchesMightPowerFilter(power))
                    {
                        continue;
                    }
                    h += MightPowerCardHeight(width, power) + 10f;
                }
                h += 12f;
            }
            var sleeping = GrimoireKnowledge.SleepingSpells(pawn);
            if (sleeping.Count > 0) h += 42f + sleeping.Count * 56f;
            return h;
        }

        private static float ResourcesPanelHeight(int bars) => bars == 0 ? 0f : 56f + bars * 54f;

        private List<MagicPowerSkill> magicStats;
        private List<MightPowerSkill> mightStats;
        private List<TMAbilityDef> magicFilter;
        private List<TMAbilityDef> mightFilter;
        private HashSet<MagicPower> magicRenderable;
        private HashSet<MightPower> mightRenderable;
        private bool filtersBuilt;
        private ClassProgression.ClassProgressionState progressionSnapshot;
        private int progressionRevision;
        private bool spaceResearchSnapshot;
        private HashSet<MagicPower> chaosSnapshot = new HashSet<MagicPower>();
        private HashSet<MagicPower> learnedMagicSnapshot = new HashSet<MagicPower>();
        private HashSet<MightPower> learnedMightSnapshot = new HashSet<MightPower>();

        private void EnsureFilters()
        {
            ClassProgression.ClassEnrollment.ReconcileStrandedWandererTraits(pawn);
            var progression = ClassProgression.ClassIdentity.Component(pawn)?.State;
            var activeChaos = new HashSet<MagicPower>(TM_ChaosProgression.ActivePowers(magic));
            var learnedMagic = new HashSet<MagicPower>(HasMagicPage
                ? magic.MagicData.AllMagicPowers.Where(p => p?.learned == true) : Enumerable.Empty<MagicPower>());
            var learnedMight = new HashSet<MightPower>(might?.IsMightUser == true
                ? might.MightData.AllMightPowers.Where(p => p?.learned == true) : Enumerable.Empty<MightPower>());
            if (filtersBuilt && ReferenceEquals(progressionSnapshot, progression) && progressionRevision == (progression?.Revision ?? 0)
                && spaceResearchSnapshot == Odyssey.SpaceSpellProgression.ResearchComplete
                && chaosSnapshot.SetEquals(activeChaos) && learnedMagicSnapshot.SetEquals(learnedMagic)
                && learnedMightSnapshot.SetEquals(learnedMight))
            {
                return;
            }
            magicStats = HasMagicPage && magic.MagicData != null
                ? new List<MagicPowerSkill>
                {
                    magic.MagicData.MagicPowerSkill_global_regen[0],
                    magic.MagicData.MagicPowerSkill_global_eff[0],
                    magic.MagicData.MagicPowerSkill_global_spirit[0],
                }
                : new List<MagicPowerSkill>();
            if (HasMagicPage && magic.MagicData != null && SpiritProgression.HasGrimoire(pawn))
                magicStats.Add(magic.MagicData.SpiritEnergyCapacity);
            mightStats = might != null && might.IsMightUser && might.MightData != null
                ? new List<MightPowerSkill>
                {
                    might.MightData.MightPowerSkill_global_refresh[0],
                    might.MightData.MightPowerSkill_global_seff[0],
                    might.MightData.MightPowerSkill_global_strength[0],
                    might.MightData.MightPowerSkill_global_endurance[0],
                }
                : new List<MightPowerSkill>();
            magicFilter = MagicAbilityFilter(GetMagicClassGroup());
            chaosSnapshot = activeChaos;
            magicFilter.AddRange(activeChaos.SelectMany(p => p.TMabilityDefs).OfType<TMAbilityDef>());
            viewHeightKey = long.MinValue;
            mightFilter = MightAbilityFilter(GetMightClassGroup());
            magicRenderable = RenderableMagicPowers();
            mightRenderable = RenderableMightPowers();
            filtersBuilt = true;
            progressionSnapshot = progression;
            progressionRevision = progression?.Revision ?? 0;
            spaceResearchSnapshot = Odyssey.SpaceSpellProgression.ResearchComplete;
            learnedMagicSnapshot = learnedMagic;
            learnedMightSnapshot = learnedMight;
        }

        // Shared abilities have separate saved owners in different class lists.
        // Keep the pawn's class owner, deduplicating by the base definition rather
        // than the currently selected rank variant.
        private HashSet<MagicPower> RenderableMagicPowers()
        {
            var allowed = new HashSet<MagicPower>();
            if (!HasMagicPage || magic.MagicData == null)
            {
                return allowed;
            }
            List<MagicPower> all = magic.MagicData.AllMagicPowers;
            List<TMAbilityDef> ownDefs = OwnMagicClassDefs();
            var claimed = new HashSet<AbilityUser.AbilityDef>();
            AddRenderable(allowed, claimed, chaosSnapshot, magicFilter, null);
            List<MagicPower> classGroup = GetMagicClassGroup();
            if (magic.customClass == null)
                AddRenderable(allowed, claimed, classGroup?.Where(p => p?.learned == true), magicFilter, null);
            AddRenderable(allowed, claimed, all.Where(p => p?.learned == true), magicFilter, ownDefs);
            if (magic.customClass != null)
                AddRenderable(allowed, claimed, classGroup?.Where(p => p?.learned == true), magicFilter, null);
            AddRenderable(allowed, claimed, all.Where(p => p?.learned == true), magicFilter, null);
            if (magic.customClass == null)
                AddRenderable(allowed, claimed, classGroup, magicFilter, null);
            AddRenderable(allowed, claimed, all, magicFilter, ownDefs);
            if (magic.customClass != null)
                AddRenderable(allowed, claimed, classGroup, magicFilter, null);
            AddRenderable(allowed, claimed, all, magicFilter, null);
            allowed.RemoveWhere(p => !Odyssey.SpaceSpellProgression.Visible(p));
            allowed.RemoveWhere(p => !p.learned && !magic.MagicData.AllMagicPowersWithSkills.Contains(p));
            return allowed;
        }

        private static void AddRenderable(HashSet<MagicPower> allowed, HashSet<AbilityUser.AbilityDef> claimed,
            IEnumerable<MagicPower> powers, List<TMAbilityDef> filter, List<TMAbilityDef> ownDefs)
        {
            if (powers == null) return;
            foreach (MagicPower p in powers)
            {
                if (!(p?.TMabilityDefs?.FirstOrDefault() is TMAbilityDef ab))
                {
                    continue;
                }
                if (ownDefs != null && !p.TMabilityDefs.Any(d => d is TMAbilityDef tm && ownDefs.Contains(tm)))
                {
                    continue;
                }
                if (p.TMabilityDefs.Any(d => d is TMAbilityDef tm && filter.Contains(tm)) && claimed.Add(ab))
                {
                    allowed.Add(p);
                }
            }
        }

        private HashSet<MightPower> RenderableMightPowers()
        {
            var allowed = new HashSet<MightPower>();
            if (might == null || !might.IsMightUser || might.MightData == null)
            {
                return allowed;
            }
            List<MightPower> all = might.MightData.AllMightPowers;
            List<TMAbilityDef> ownDefs = OwnMightClassDefs();
            var claimed = new HashSet<AbilityUser.AbilityDef>();
            List<MightPower> classGroup = GetMightClassGroup();
            if (might.customClass == null)
                AddRenderableMight(allowed, claimed, classGroup?.Where(p => p?.learned == true), mightFilter, null);
            AddRenderableMight(allowed, claimed, all.Where(p => p?.learned == true), mightFilter, ownDefs);
            if (might.customClass != null)
                AddRenderableMight(allowed, claimed, classGroup?.Where(p => p?.learned == true), mightFilter, null);
            AddRenderableMight(allowed, claimed, all.Where(p => p?.learned == true), mightFilter, null);
            if (might.customClass == null)
                AddRenderableMight(allowed, claimed, classGroup, mightFilter, null);
            AddRenderableMight(allowed, claimed, all, mightFilter, ownDefs);
            if (might.customClass != null)
                AddRenderableMight(allowed, claimed, classGroup, mightFilter, null);
            AddRenderableMight(allowed, claimed, all, mightFilter, null);
            allowed.RemoveWhere(p => !p.learned && !might.MightData.AllMightPowersWithSkills.Contains(p));
            return allowed;
        }

        private static void AddRenderableMight(HashSet<MightPower> allowed, HashSet<AbilityUser.AbilityDef> claimed,
            IEnumerable<MightPower> powers, List<TMAbilityDef> filter, List<TMAbilityDef> ownDefs)
        {
            if (powers == null) return;
            foreach (MightPower p in powers)
            {
                if (!(p?.TMabilityDefs?.FirstOrDefault() is TMAbilityDef ab))
                {
                    continue;
                }
                if (ownDefs != null && !p.TMabilityDefs.Any(d => d is TMAbilityDef tm && ownDefs.Contains(tm)))
                {
                    continue;
                }
                if (p.TMabilityDefs.Any(d => d is TMAbilityDef tm && filter.Contains(tm)) && claimed.Add(ab))
                {
                    allowed.Add(p);
                }
            }
        }

        private List<TMAbilityDef> OwnMagicClassDefs()
        {
            List<TMAbilityDef> defs = new List<TMAbilityDef>();
            if (magic == null)
            {
                return defs;
            }
            if (ClassProgression.SpiritProgression.HasGrimoire(pawn)) defs.AddRange(ClassProgression.SpiritRebirthCasting.NativeFamily().OfType<TMAbilityDef>());
            if (magic.customClass?.classMageAbilities != null)
            {
                defs.AddRange(magic.customClass.classMageAbilities);
            }
            foreach (var cc in TM_ClassState.CurrentCustomClasses(pawn, true))
            {
                if (cc?.classMageAbilities != null)
                    defs.AddRange(cc.classMageAbilities);
            }
            if (magic.AdvancedClasses != null)
            {
                foreach (TMDefs.TM_CustomClass cc in magic.AdvancedClasses)
                {
                    if (cc?.classMageAbilities != null)
                    {
                        defs.AddRange(cc.classMageAbilities);
                    }
                }
            }
            return defs;
        }

        private List<TMAbilityDef> OwnMightClassDefs()
        {
            List<TMAbilityDef> defs = new List<TMAbilityDef>();
            if (might == null)
            {
                return defs;
            }
            if (might.customClass?.classFighterAbilities != null)
            {
                defs.AddRange(might.customClass.classFighterAbilities);
            }
            foreach (var cc in TM_ClassState.CurrentCustomClasses(pawn, false))
            {
                if (cc?.classFighterAbilities != null)
                    defs.AddRange(cc.classFighterAbilities);
            }
            if (might.AdvancedClasses != null)
            {
                foreach (TMDefs.TM_CustomClass cc in might.AdvancedClasses)
                {
                    if (cc?.classFighterAbilities != null)
                    {
                        defs.AddRange(cc.classFighterAbilities);
                    }
                }
            }
            return defs;
        }

        private float StatBlockHeight(List<MagicPowerSkill> stats, float width)
        {
            if (stats == null || stats.Count == 0)
            {
                return 0f;
            }
            float rows = 0f;
            foreach (MagicPowerSkill stat in stats)
            {
                rows += SkillRowHeight(MagicStatText(stat), width - 14f - 50f) + 12f;
            }
            return 26f + rows + 14f + 12f;
        }

        private string MagicStatText(MagicPowerSkill stat)
        {
            string label = stat.label == "TM_global_spirit_pwr" && SpiritProgression.HasGrimoire(pawn)
                ? "TM_SpiritManaCapacity" : stat.label;
            return SkillRowText(label, stat.level, stat.levelMax, stat.desc);
        }

        private float StatBlockHeight(List<MightPowerSkill> stats, float width)
        {
            if (stats == null || stats.Count == 0)
            {
                return 0f;
            }
            float rows = 0f;
            foreach (MightPowerSkill stat in stats)
            {
                rows += SkillRowHeight(SkillRowText(stat.label, stat.level, stat.levelMax, stat.desc), width - 14f - 50f) + 12f;
            }
            return 26f + rows + 14f + 12f;
        }

        private bool CanShowMagicAutocastButton(TMAbilityDef ability, MagicPower power)
        {
            if (ModOptions.Settings.Instance?.autocastEnabled != true || ability == null || power == null || ability == TorannMagicDefOf.TM_IncitePassion)
                return false;
            bool learned = power.learned || AutoCast.AutocastPolicy.EnabledForAICast(power, AbilityKnowledgeComp.FromPawn(pawn));
            if (!learned || !TMDefs.TM_AutocastDefaults.CanConfigureAutocast(ability) || TMDefs.TM_AutocastDefaults.IsManualOnly(ability))
                return false;
            if (power.autocasting == null)
                power.autocasting = TMDefs.TM_AutocastDefaults.For(ability, false);
            else
                power.autocasting = TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(ability, power.autocasting, mightUser: false);
            return AutoCast.AutocastPolicy.HasPlayerToggle(ability, power.autocasting)
                && !Hud.TMAbilityBarOverlay.IsSustainedToggleAbility(ability, power.autocasting);
        }

        private bool CanShowMightAutocastButton(TMAbilityDef ability, MightPower power)
        {
            if (ModOptions.Settings.Instance?.autocastEnabled != true || ability == null || power == null)
                return false;
            bool learned = power.learned || AutoCast.AutocastPolicy.EnabledForAICast(power, AbilityKnowledgeComp.FromPawn(pawn));
            if (!learned || !TMDefs.TM_AutocastDefaults.CanConfigureAutocast(ability) || TMDefs.TM_AutocastDefaults.IsManualOnly(ability))
                return false;
            if (power.autocasting == null)
                power.autocasting = TMDefs.TM_AutocastDefaults.For(ability, true);
            else
                power.autocasting = TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(ability, power.autocasting, mightUser: true);
            return AutoCast.AutocastPolicy.HasPlayerToggle(ability, power.autocasting)
                && !Hud.TMAbilityBarOverlay.IsSustainedToggleAbility(ability, power.autocasting);
        }

        private static bool DrawGrimoireAutocastButton(Rect rect, bool autoOn)
        {
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                bool hovered = Mouse.IsOver(rect);
                Color bg = autoOn
                    ? new Color(0.08f, 0.32f, 0.17f, 0.95f)
                    : new Color(0.13f, 0.14f, 0.18f, 0.90f);
                Color border = autoOn
                    ? new Color(0.26f, 0.88f, 0.50f, 0.98f)
                    : (hovered ? new Color(0.72f, 0.78f, 0.88f, 0.95f) : new Color(0.40f, 0.44f, 0.52f, 0.75f));
                Color textCol = autoOn
                    ? new Color(0.82f, 1f, 0.88f)
                    : (hovered ? Color.white : new Color(0.78f, 0.80f, 0.86f));

                Widgets.DrawBoxSolid(rect, bg);
                GUI.color = border;
                Widgets.DrawBox(rect, 1);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = textCol;
                Widgets.Label(new Rect(rect.x + 3f, rect.y, 38f, rect.height), "AUTO");
                GUI.color = Color.white;
                Texture2D checkTex = autoOn ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex;
                if (checkTex != null)
                {
                    GUI.DrawTexture(new Rect(rect.xMax - 18f, rect.y + 5f, 14f, 14f), checkTex);
                }
                MouseoverSounds.DoRegion(rect, SoundDefOf.Mouseover_Command);
                TooltipHandler.TipRegion(rect, Hud.TMAbilityBarOverlay.GetAutocastTooltipText(autoOn));
                return Widgets.ButtonInvisible(rect);
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static string PrimaryAbilityDefName(List<AbilityUser.AbilityDef> defs, TMAbilityDef fallback)
            => (defs != null && defs.Count > 0 ? defs[0]?.defName : null) ?? fallback?.defName;

        public int GetInlineFiniteSkillLineCount(string finiteId, int legacySkillCount)
        {
            if (legacySkillCount > 0 || string.IsNullOrEmpty(finiteId) || pawn == null) return 0;
            if (!ClassProgression.ClassIdentity.TryGetState(pawn, out _)) return 0;
            if (ClassProgression.FiniteSkillTrees.OwnerId(finiteId) != finiteId) return 0;
            int lines = ClassProgression.FiniteSkillTrees.LineCount(finiteId);
            if (lines <= 0) return 0;
            string keyA = "TM_Finite_" + finiteId + "_A";
            if (LanguageDatabase.activeLanguage != null && !keyA.CanTranslate()) return 0;
            return lines;
        }

        private static string FiniteSkillRowText(string finiteId, int line, int displayRank)
        {
            string key = "TM_Finite_" + finiteId + (line == 0 ? "_A" : "_B");
            string desc = LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : key;
            return displayRank + " / 3  —  " + desc;
        }

        public float MagicPowerCardHeight(float width, MagicPower power)
        {
            TMAbilityDef ability = (TMAbilityDef)power.abilityDef;
            float descHeight = PowerDescriptionHeight(power, width);
            float extraRightW = CanShowMagicAutocastButton(ability, power) ? 64f : 0f;
            float headerHeight = PowerHeaderHeight(MagicTitle(power), width, extraRightW);
            bool directClassAccess = HasClassicClassUpgradeAccess(power);
            List<MagicPowerSkill> skills = GetMagicSkills(power, ability, directClassAccess);
            float skillRows = 0f;
            foreach (MagicPowerSkill s in skills)
            {
                int displayLevel = MagicSkillDisplayLevel(ability, s, directClassAccess) + StagedMagicSkillExtra(ability, s);
                int displayMax = MagicSkillDisplayMax(s, directClassAccess);
                skillRows += SkillRowHeight(SkillRowText(s.label, displayLevel, displayMax, s.desc), width - 16f - 50f) + 10f;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ability);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, skills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int dispRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl) + StagedFiniteSkillExtra(finiteId, false, fl);
                skillRows += SkillRowHeight(FiniteSkillRowText(finiteId, fl, dispRank), width - 16f - 50f) + 10f;
            }
            return Mathf.Max(IconSize, headerHeight + descHeight) + skillRows + 16f + 8f;
        }

        public float MightPowerCardHeight(float width, MightPower power)
        {
            TMAbilityDef ability = (TMAbilityDef)power.abilityDef;
            float descHeight = PowerDescriptionHeight(power, width);
            float extraRightW = CanShowMightAutocastButton(ability, power) ? 64f : 0f;
            float headerHeight = PowerHeaderHeight(MightTitle(power), width, extraRightW);
            List<MightPowerSkill> skills = GetMightSkills(ability);
            float skillRows = 0f;
            foreach (MightPowerSkill s in skills)
            {
                int stagedExtra = StagedMightSkillExtra(ability, s);
                string rowText = stagedExtra > 0 ? MightSkillRow(ability, s) + $" (+{stagedExtra})" : MightSkillRow(ability, s);
                skillRows += SkillRowHeight(rowText, width - 16f - 50f) + 10f;
            }
            string finiteId = PrimaryAbilityDefName(power.TMabilityDefs, ability);
            int finiteLines = GetInlineFiniteSkillLineCount(finiteId, skills.Count);
            for (int fl = 0; fl < finiteLines; fl++)
            {
                int dispRank = ClassProgression.FiniteSkillTrees.Rank(pawn, finiteId, fl) + StagedFiniteSkillExtra(finiteId, true, fl);
                skillRows += SkillRowHeight(FiniteSkillRowText(finiteId, fl, dispRank), width - 16f - 50f) + 10f;
            }
            return Mathf.Max(IconSize, headerHeight + descHeight) + skillRows + 16f + 8f;
        }

        private float PowerDescriptionHeight(MagicPower power, float width)
        {
            string desc = power.abilityDescDef?.description;
            if (power.level > 0 && power.level < power.maxLevel && power.nextLevelAbilityDescDef?.description != null)
            {
                desc += "\n\n" + "TM_MCU_NextLevel".Translate() + "\n" + power.nextLevelAbilityDescDef.description;
            }
            if (string.IsNullOrEmpty(desc))
            {
                return 0f;
            }
            Text.Font = GameFont.Tiny;
            float h = Text.CalcHeight(desc, width - 24f - IconSize - 10f);
            return h;
        }

        private bool TrailLore(TMAbilityDef ability) => ability == TorannMagicDefOf.TM_RangerTraining && ClassProgression.RangerCareer.Path(pawn)?.RangerTrailLore == true;

        private bool BladeMemory(TMAbilityDef ability) => ability == TorannMagicDefOf.TM_BladeFocus && ClassProgression.BladeCareer.Path(pawn)?.BladeMemory == true;

        private bool PatientAim(TMAbilityDef ability)
            => ability == TorannMagicDefOf.TM_SniperFocus && ClassProgression.ClassIdentity.TryGetState(pawn, out var state)
                && state.Find(ClassProgression.SniperFoundation.Id)?.SniperPatientAim == true;

        private string MightSkillRow(TMAbilityDef ability, MightPowerSkill skill)
            => TrailLore(ability) ? SkillRowText("TM_TrailLoreName",skill.level,skill.levelMax,"TM_TrailLoreTraining")
                : BladeMemory(ability) ? SkillRowText("TM_BladeMemoryName",skill.level,skill.levelMax,"TM_BladeMemoryTraining")
                : PatientAim(ability) ? SkillRowText("TM_PatientAimName",skill.level,skill.levelMax,"TM_PatientAimTraining")
                : SkillRowText(skill.label,skill.level,skill.levelMax,skill.desc);

        private string MightPowerDescription(MightPower power)
        {
            if (TrailLore(power.abilityDef as TMAbilityDef)) return "TM_TrailLoreTraining".Translate();
            if (BladeMemory(power.abilityDef as TMAbilityDef)) return "TM_BladeMemoryTraining".Translate();
            if (PatientAim(power.abilityDef as TMAbilityDef)) return "TM_PatientAimDescription".Translate();
            string desc = power.abilityDescDef?.description;
            if (power.level > 0 && power.level < power.maxLevel && power.nextLevelAbilityDescDef?.description != null)
                desc += "\n\n" + "TM_MCU_NextLevel".Translate() + "\n" + power.nextLevelAbilityDescDef.description;
            return desc;
        }

        private float PowerDescriptionHeight(MightPower power, float width)
        {
            string desc = MightPowerDescription(power);
            if (string.IsNullOrEmpty(desc))
            {
                return 0f;
            }
            Text.Font = GameFont.Tiny;
            return Text.CalcHeight(desc, width - 24f - IconSize - 10f);
        }

        private string ClassLabel()
        {
            if (ClassProgression.ClassIdentity.TryGetState(pawn, out var current)) return ClassProgression.ClassIdentity.SummaryWithStages(current);
            if (pawn.story?.traits == null)
            {
                return ClassProgression.SpiritProgression.HasGrimoire(pawn) ? "TM_SpiritIdentity".Translate().ToString() : "unawakened";
            }
            var labels = new List<string>();
            List<TraitDef> magicTraits = TM_Data.MagicTraits;
            for (int i = 0; i < magicTraits.Count; i++)
            {
                if (magicTraits[i] != null && pawn.story.traits.HasTrait(magicTraits[i]))
                {
                    string lbl = magicTraits[i].degreeDatas[0].label;
                    if (!string.IsNullOrEmpty(lbl) && !labels.Contains(lbl)) labels.Add(lbl);
                }
            }
            List<TraitDef> mightTraits = TM_Data.MightTraits;
            for (int i = 0; i < mightTraits.Count; i++)
            {
                if (mightTraits[i] != null && pawn.story.traits.HasTrait(mightTraits[i]))
                {
                    string lbl = mightTraits[i].degreeDatas[0].label;
                    if (!string.IsNullOrEmpty(lbl) && !labels.Contains(lbl)) labels.Add(lbl);
                }
            }
            if (TM_ClassUtility.CustomClasses != null)
            {
                foreach (var cc in TM_ClassUtility.CustomClasses)
                {
                    if (cc?.classTrait != null && pawn.story.traits.HasTrait(cc.classTrait))
                    {
                        string lbl = ClassProgression.CustomClassProgression.DisplayLabel(cc);
                        if (!string.IsNullOrEmpty(lbl) && !labels.Any(x => string.Equals(x, lbl, StringComparison.OrdinalIgnoreCase)))
                            labels.Add(lbl);
                    }
                }
            }
            if (labels.Count > 0)
                return string.Join(" / ", labels);
            return ClassProgression.SpiritProgression.HasGrimoire(pawn) ? "TM_SpiritIdentity".Translate().ToString() : "unawakened";
        }

        private string ClassDescription()
        {
            string description = ClassDescriptionWithoutLineage();
            string lineage = ClassProgression.ClassLineages.Describe(pawn);
            return lineage.Length == 0 ? description : description.NullOrEmpty() ? lineage : description + "\n\n" + lineage;
        }

        private string ClassDescriptionWithoutLineage()
        {
            if (ClassProgression.ClassIdentity.TryGetState(pawn, out var current))
            {
                string text = ClassProgression.ClassIdentity.Stages(current);
                if (ClassProgression.ClassIdentity.IsPriest(pawn)) text += "\n\n" + "TM_ProgressionPriestVow".Translate();
                return text;
            }
            // full vanilla trait tip: description + stat offsets/effects, same text
            // the trait tooltip shows
            Trait trait = ClassTraitOnPawn();
            return trait?.TipString(pawn) ?? (ClassProgression.SpiritProgression.HasGrimoire(pawn) ? "TM_SpiritProgressionDesc".Translate().ToString() : null);
        }

        private Trait ClassTraitOnPawn()
        {
            if (pawn.story?.traits == null)
            {
                return null;
            }
            if (magic?.customClass?.classTrait != null && pawn.story.traits.HasTrait(magic.customClass.classTrait))
            {
                return pawn.story.traits.GetTrait(magic.customClass.classTrait, magic.customClass.traitDegree);
            }
            if (might?.customClass?.classTrait != null && pawn.story.traits.HasTrait(might.customClass.classTrait))
            {
                return pawn.story.traits.GetTrait(might.customClass.classTrait, might.customClass.traitDegree);
            }
            foreach (TraitDef td in TM_Data.MagicTraits)
            {
                if (pawn.story.traits.HasTrait(td))
                {
                    return pawn.story.traits.GetTrait(td);
                }
            }
            foreach (TraitDef td in TM_Data.MightTraits)
            {
                if (pawn.story.traits.HasTrait(td))
                {
                    return pawn.story.traits.GetTrait(td);
                }
            }
            return null;
        }

        private static void Label(Rect rect, string text, TextAnchor anchor, Color color)
        {
            GUI.color = color;
            GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = anchor, wordWrap = true };
            // match vanilla font metrics, otherwise Text.CalcHeight underestimates
            // and IMGUI labels clip the text
            switch (Text.Font)
            {
                case GameFont.Tiny: style.fontSize = 12; break;
                case GameFont.Small: style.fontSize = 14; break;
                case GameFont.Medium: style.fontSize = 16; break;
            }
            GUI.Label(rect, text, style);
            GUI.color = Color.white;
        }

        private static string IsekaiRank(int level)
        {
            if (level <= 0)
            {
                return null;
            }
            string[] ranks = { "F", "E", "D", "C", "B", "A", "S", "SS", "SSS", "Nation" };
            return ranks[Mathf.Min(level / 10, 9)];
        }

        #endregion
    }
}
