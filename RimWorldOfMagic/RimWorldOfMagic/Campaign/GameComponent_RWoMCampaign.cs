using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using TorannMagic.AetherFlow;
using TorannMagic.ColonyAtlas;
using TorannMagic.ModOptions;
using Verse;

namespace TorannMagic.Campaign
{
    public enum RWoMStoryArcStep
    {
        None = 0,
        Step1_WoundedSeer = 1,
        Step2_SourceSurvey = 2,
        Step3_HunterWarning = 3,
        Step4_UnstableRift = 4,
        Step5_HeartAwakening = 5,
        Completed = 6
    }

    public sealed class ChoiceLetter_RWoMStory : ChoiceLetter
    {
        public string storyKey = string.Empty;
        public string optionAKey = string.Empty;
        public string optionBKey = string.Empty;
        public string optionCKey = string.Empty;

        public override bool CanDismissWithRightClick => false;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storyKey, "tmStoryKey", string.Empty);
            Scribe_Values.Look(ref optionAKey, "tmOptionAKey", string.Empty);
            Scribe_Values.Look(ref optionBKey, "tmOptionBKey", string.Empty);
            Scribe_Values.Look(ref optionCKey, "tmOptionCKey", string.Empty);
        }

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (ArchivedOnly)
                {
                    yield return Option_Close;
                    yield break;
                }

                if (!string.IsNullOrEmpty(optionAKey))
                {
                    yield return new DiaOption(optionAKey.Translate())
                    {
                        action = () =>
                        {
                            Current.Game?.GetComponent<GameComponent_RWoMCampaign>()?.ResolveChoice(storyKey, "A");
                            Find.LetterStack.RemoveLetter(this);
                        },
                        resolveTree = true
                    };
                }
                if (!string.IsNullOrEmpty(optionBKey))
                {
                    yield return new DiaOption(optionBKey.Translate())
                    {
                        action = () =>
                        {
                            Current.Game?.GetComponent<GameComponent_RWoMCampaign>()?.ResolveChoice(storyKey, "B");
                            Find.LetterStack.RemoveLetter(this);
                        },
                        resolveTree = true
                    };
                }
                if (!string.IsNullOrEmpty(optionCKey))
                {
                    yield return new DiaOption(optionCKey.Translate())
                    {
                        action = () =>
                        {
                            Current.Game?.GetComponent<GameComponent_RWoMCampaign>()?.ResolveChoice(storyKey, "C");
                            Find.LetterStack.RemoveLetter(this);
                        },
                        resolveTree = true
                    };
                }
                yield return Option_Postpone;
            }
        }
    }

    /// <summary>
    /// Lightweight, toggle-safe campaign &amp; Chronicle tracker powering:
    /// - Optional cross-play arc "Whisper of Leylines" (Days 5-80+, gated by enableRWoMStoryline)
    /// - Passive milestone logging for Academy, Mage Tower, Spirit Starts, and Worlds Collide
    /// - Honest fallback branches when Aether Flow, Colony Atlas, or DLC/addons are disabled.
    /// </summary>
    public sealed class GameComponent_RWoMCampaign : GameComponent
    {
        public const int CheckIntervalTicks = 2500; // ~1x per in-game hour

        private bool initialized;
        private int storyStep; // cast to RWoMStoryArcStep
        private string hunterChoice = string.Empty;
        private string endingChoice = string.Empty;
        private int academyAct;
        private string academyTomeChoice = string.Empty;
        private string academyEndingChoice = string.Empty;
        private int towerAct;
        private string towerDiscipleChoice = string.Empty;
        private string towerEndingChoice = string.Empty;
        private int odysseyAct;
        private string odysseyHunterChoice = string.Empty;
        private string odysseyEndingChoice = string.Empty;
        private int spiritAct;
        private string spiritPathChoice = string.Empty;
        private string spiritEndingChoice = string.Empty;
        private string activeScenarioTag = string.Empty;
        private List<string> chronicleEntries = new List<string>();
        private readonly Game ownerGame;

        public bool Initialized => initialized;
        public RWoMStoryArcStep CurrentStep => (RWoMStoryArcStep)storyStep;
        public string HunterChoice => hunterChoice;
        public string EndingChoice => endingChoice;
        public int AcademyAct => academyAct;
        public string AcademyTomeChoice => academyTomeChoice;
        public string AcademyEndingChoice => academyEndingChoice;
        public int TowerAct => towerAct;
        public string TowerDiscipleChoice => towerDiscipleChoice;
        public string TowerEndingChoice => towerEndingChoice;
        public int OdysseyAct => odysseyAct;
        public string OdysseyHunterChoice => odysseyHunterChoice;
        public string OdysseyEndingChoice => odysseyEndingChoice;
        public int SpiritAct => spiritAct;
        public string SpiritPathChoice => spiritPathChoice;
        public string SpiritEndingChoice => spiritEndingChoice;
        public string ActiveScenarioTag => activeScenarioTag;
        public IReadOnlyList<string> ChronicleEntries => chronicleEntries;

        public GameComponent_RWoMCampaign(Game game)
        {
            ownerGame = game;
        }

        public static GameComponent_RWoMCampaign Current
            => Verse.Current.Game?.GetComponent<GameComponent_RWoMCampaign>();

        public static bool IsStorylineEnabled
            => Settings.Instance?.enableRWoMStoryline ?? true;

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            initialized = true;
            activeScenarioTag = DetectScenarioTag();
            storyStep = (int)RWoMStoryArcStep.None;
            chronicleEntries ??= new List<string>();
            if (!string.IsNullOrEmpty(activeScenarioTag))
                RecordMilestone($"scenario:{activeScenarioTag}:start");
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            chronicleEntries ??= new List<string>();
            if (!initialized)
            {
                initialized = true;
                activeScenarioTag = DetectScenarioTag();
                int daysPassed = (Find.TickManager?.TicksGame ?? 0) / GenDate.TicksPerDay;
                // Do not spam pre-P3 late-game saves retroactively with Day 5 starter letters.
                if (daysPassed >= 15)
                {
                    storyStep = (int)RWoMStoryArcStep.Step2_SourceSurvey;
                    if (daysPassed >= 50)
                        storyStep = (int)RWoMStoryArcStep.Step4_UnstableRift;
                    RecordMilestone("legacy_catchup");
                }
            }
            if (string.IsNullOrEmpty(activeScenarioTag))
                activeScenarioTag = DetectScenarioTag();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref initialized, "tmCampaignInitialized", false);
            Scribe_Values.Look(ref storyStep, "tmCampaignStoryStep", 0);
            Scribe_Values.Look(ref hunterChoice, "tmCampaignHunterChoice", string.Empty);
            Scribe_Values.Look(ref endingChoice, "tmCampaignEndingChoice", string.Empty);
            Scribe_Values.Look(ref academyAct, "tmCampaignAcademyAct", 0);
            Scribe_Values.Look(ref academyTomeChoice, "tmCampaignAcademyTomeChoice", string.Empty);
            Scribe_Values.Look(ref academyEndingChoice, "tmCampaignAcademyEndingChoice", string.Empty);
            Scribe_Values.Look(ref towerAct, "tmCampaignTowerAct", 0);
            Scribe_Values.Look(ref towerDiscipleChoice, "tmCampaignTowerDiscipleChoice", string.Empty);
            Scribe_Values.Look(ref towerEndingChoice, "tmCampaignTowerEndingChoice", string.Empty);
            Scribe_Values.Look(ref odysseyAct, "tmCampaignOdysseyAct", 0);
            Scribe_Values.Look(ref odysseyHunterChoice, "tmCampaignOdysseyHunterChoice", string.Empty);
            Scribe_Values.Look(ref odysseyEndingChoice, "tmCampaignOdysseyEndingChoice", string.Empty);
            Scribe_Values.Look(ref spiritAct, "tmCampaignSpiritAct", 0);
            Scribe_Values.Look(ref spiritPathChoice, "tmCampaignSpiritPathChoice", string.Empty);
            Scribe_Values.Look(ref spiritEndingChoice, "tmCampaignSpiritEndingChoice", string.Empty);
            Scribe_Values.Look(ref activeScenarioTag, "tmCampaignScenarioTag", string.Empty);
            Scribe_Collections.Look(ref chronicleEntries, "tmCampaignChronicle", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                chronicleEntries ??= new List<string>();
                hunterChoice ??= string.Empty;
                endingChoice ??= string.Empty;
                academyTomeChoice ??= string.Empty;
                academyEndingChoice ??= string.Empty;
                towerDiscipleChoice ??= string.Empty;
                towerEndingChoice ??= string.Empty;
                odysseyHunterChoice ??= string.Empty;
                odysseyEndingChoice ??= string.Empty;
                spiritPathChoice ??= string.Empty;
                spiritEndingChoice ??= string.Empty;
                activeScenarioTag ??= string.Empty;
            }
        }

        public override void GameComponentTick()
        {
            if (Verse.Current.ProgramState != ProgramState.Playing || Find.TickManager == null)
                return;
            if (!IsStorylineEnabled)
                return;
            if (Find.TickManager.TicksGame % CheckIntervalTicks != 0)
                return;

            EvaluateProgression(Find.TickManager.TicksGame);
        }

        public void EvaluateProgression(int ticksGame)
        {
            if (!IsStorylineEnabled)
                return;

            int days = ticksGame / GenDate.TicksPerDay;
            Map home = GetPrimaryPlayerHomeMap();

            EvaluateScenarioMilestones(days, home);

            switch (CurrentStep)
            {
                case RWoMStoryArcStep.None:
                    if (days >= 5 && home != null)
                        TriggerStep1_WoundedSeer(home);
                    break;
                case RWoMStoryArcStep.Step1_WoundedSeer:
                    if (days >= 15 && home != null && IsStep2Ready(home))
                        TriggerStep2_SourceSurvey(home);
                    break;
                case RWoMStoryArcStep.Step2_SourceSurvey:
                    if (days >= 30 && home != null)
                        TriggerStep3_HunterWarning();
                    break;
                case RWoMStoryArcStep.Step3_HunterWarning:
                    if (days >= 50 && home != null && IsStep4Ready(home, days))
                        TriggerStep4_UnstableRift(home);
                    break;
                case RWoMStoryArcStep.Step4_UnstableRift:
                    if (days >= 80 && home != null && IsStep5Ready(home, days))
                        TriggerStep5_HeartAwakening();
                    break;
            }
        }

        private static bool IsStep2Ready(Map home)
        {
            if (IsResearched("TM_MagicyteRefining") || IsResearched("TM_ArcaneFundamentals"))
                return true;
            return CountItemOnMap(home, "RawMagicyte") >= 60;
        }

        private static bool IsStep4Ready(Map home, int days)
        {
            if (days >= 60)
                return true;
            if (IsResearched("TM_Enchanting"))
                return true;
            if (HasBuildingOnMap(home, "TM_SmallMagicCircle") || HasBuildingOnMap(home, "TM_MajorMagicCircle"))
                return true;
            return HasBuildingOnMap(home, "TM_InfernalRift") || HasBuildingOnMap(home, "TM_ElementalRift");
        }

        private static bool IsStep5Ready(Map home, int days)
        {
            bool atlasOn = Settings.Instance?.enableColonyAtlas ?? true;
            if (atlasOn)
            {
                if (HasBuildingOnMap(home, ColonyAtlasDefs.ColonyHeartDefName))
                    return true;
                var atlas = GameComponent_ColonyAtlas.Current;
                if (atlas != null && atlas.UnlockedCount >= 5)
                    return true;
            }
            if (days >= 95)
                return true;
            var pawns = home?.mapPawns?.FreeColonists;
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    var m = pawns[i].GetCompAbilityUserMagic();
                    if (m?.IsMagicUser == true && m.MagicUserLevel >= 10)
                        return true;
                }
            }
            return false;
        }

        private void TriggerStep1_WoundedSeer(Map home)
        {
            storyStep = (int)RWoMStoryArcStep.Step1_WoundedSeer;
            bool atlasOn = Settings.Instance?.enableColonyAtlas ?? true;
            var drops = new List<Thing>();
            TryAddThing(drops, "RawMagicyte", 25);
            TryAddThing(drops, "TM_CastScroll_Fireball", 1, fallbackDef: "TM_CastScroll_Heal");
            if (atlasOn)
                TryAddThing(drops, "TM_DevelopmentNotes", 1);

            DropNearColony(home, drops);
            RecordMilestone("story_step1");
            ReceiveSimpleLetter("TM_Story_Step1_Title", "TM_Story_Step1_Body", LetterDefOf.PositiveEvent, home);
        }

        private void TriggerStep2_SourceSurvey(Map home)
        {
            storyStep = (int)RWoMStoryArcStep.Step2_SourceSurvey;
            bool aetherOn = AetherFlowToggleUtility.IsEnabled;
            var drops = new List<Thing>();
            TryAddThing(drops, "ManaPotion", 1);
            if (aetherOn)
                TryAddThing(drops, "TM_ManaCrystal_Pure", 1, fallbackDef: "Silver", fallbackCount: 60);
            else
                TryAddThing(drops, "Silver", 60);

            DropNearColony(home, drops);
            RecordMilestone("story_step2");
            string bodyKey = aetherOn ? "TM_Story_Step2_Body_Aether" : "TM_Story_Step2_Body_Classic";
            ReceiveSimpleLetter("TM_Story_Step2_Title", bodyKey, LetterDefOf.PositiveEvent, home);
        }

        private void TriggerStep3_HunterWarning()
        {
            storyStep = (int)RWoMStoryArcStep.Step3_HunterWarning;
            RecordMilestone("story_step3");
            SendChoiceLetter(
                "hunters",
                "TM_Story_Step3_Title",
                "TM_Story_Step3_Body",
                "TM_Story_Step3_OptPay",
                "TM_Story_Step3_OptDefy",
                "TM_Story_Step3_OptIgnore");
        }

        private void TriggerStep4_UnstableRift(Map home)
        {
            storyStep = (int)RWoMStoryArcStep.Step4_UnstableRift;
            bool atlasOn = Settings.Instance?.enableColonyAtlas ?? true;
            var drops = new List<Thing>();
            if (atlasOn)
                TryAddThing(drops, ColonyAtlasDefs.AxiomFragmentDefName, 1, fallbackDef: "ManaPotion", fallbackCount: 2);
            else
            {
                TryAddThing(drops, "ManaPotion", 2);
                TryAddThing(drops, "Silver", 100);
            }
            DropNearColony(home, drops);
            RecordMilestone("story_step4");
            string bodyKey = atlasOn ? "TM_Story_Step4_Body_Atlas" : "TM_Story_Step4_Body_Classic";
            ReceiveSimpleLetter("TM_Story_Step4_Title", bodyKey, LetterDefOf.NeutralEvent, home);
        }

        private void TriggerStep5_HeartAwakening()
        {
            storyStep = (int)RWoMStoryArcStep.Step5_HeartAwakening;
            RecordMilestone("story_step5");
            SendChoiceLetter(
                "ending",
                "TM_Story_Step5_Title",
                "TM_Story_Step5_Body",
                "TM_Story_Step5_OptShare",
                "TM_Story_Step5_OptSeal",
                null);
        }

        private static Faction SafeFindFaction(string defName)
        {
            if (Verse.Current.Game?.World == null || Find.FactionManager == null)
                return null;
            FactionDef fd = DefDatabase<FactionDef>.GetNamedSilentFail(defName);
            return fd != null ? Find.FactionManager.FirstFactionOfDef(fd) : null;
        }

        private static void SafeAffectNonHostileGoodwill(int delta)
        {
            if (Verse.Current.Game?.World == null || Find.FactionManager == null)
                return;
            var factions = Find.FactionManager.AllFactionsVisible;
            if (factions == null) return;
            foreach (Faction f in factions)
            {
                if (f != null && !f.IsPlayer && !f.def.permanentEnemy && f.RelationKindWith(Faction.OfPlayer) != FactionRelationKind.Hostile)
                    f.TryAffectGoodwillWith(Faction.OfPlayer, delta, canSendMessage: false, canSendHostilityLetter: false);
            }
        }

        public void ResolveChoice(string storyKey, string option)
        {
            Map home = GetPrimaryPlayerHomeMap();
            if (storyKey == "hunters")
            {
                Faction hunters = SafeFindFaction("TM_MageHunters");
                if (option == "A")
                {
                    if (home != null && TradeUtility.ColonyHasEnoughSilver(home, 250))
                        TradeUtility.LaunchSilver(home, 250);
                    hunters?.TryAffectGoodwillWith(Faction.OfPlayer, 15, canSendMessage: false, canSendHostilityLetter: false);
                    hunterChoice = "pay";
                    RecordMilestone("hunters_pay");
                }
                else if (option == "B")
                {
                    var drops = new List<Thing>();
                    TryAddThing(drops, "RawMagicyte", 20);
                    TryAddThing(drops, "TM_CastScroll_Lightning", 1);
                    if (home != null) DropNearColony(home, drops);
                    hunters?.TryAffectGoodwillWith(Faction.OfPlayer, -15, canSendMessage: false, canSendHostilityLetter: false);
                    hunterChoice = "defy";
                    RecordMilestone("hunters_defy");
                }
                else
                {
                    hunterChoice = "ignore";
                    RecordMilestone("hunters_ignore");
                }
            }
            else if (storyKey == "academy_tomes")
            {
                Faction coven = SafeFindFaction("TM_DarkCoven");
                Faction order = SafeFindFaction("TM_WarriorOrder");
                bool atlasOn = Settings.Instance?.enableColonyAtlas ?? true;
                var drops = new List<Thing>();
                if (option == "A")
                {
                    academyTomeChoice = "keep";
                    RecordMilestone("scenario:academy:tomes_keep");
                    TryAddThing(drops, "BookOfNecromancer", 1, fallbackDef: "RawMagicyte", fallbackCount: 40);
                    if (atlasOn) TryAddThing(drops, "TM_DevelopmentNotes", 2);
                    coven?.TryAffectGoodwillWith(Faction.OfPlayer, -20, canSendMessage: false, canSendHostilityLetter: false);
                    order?.TryAffectGoodwillWith(Faction.OfPlayer, -10, canSendMessage: false, canSendHostilityLetter: false);
                }
                else
                {
                    academyTomeChoice = "seal";
                    RecordMilestone("scenario:academy:tomes_seal");
                    TryAddThing(drops, "ManaPotion", 2);
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 2, fallbackDef: "RawMagicyte", fallbackCount: 40);
                    else
                        TryAddThing(drops, "RawMagicyte", 40);
                    order?.TryAffectGoodwillWith(Faction.OfPlayer, 20, canSendMessage: false, canSendHostilityLetter: false);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "academy_ending")
            {
                academyAct = 5;
                bool atlasOn = Settings.Instance?.enableColonyAtlas ?? true;
                var drops = new List<Thing>();
                if (option == "A")
                {
                    academyEndingChoice = "council";
                    RecordMilestone("scenario:academy:end_council");
                    SafeAffectNonHostileGoodwill(20);
                    TryAddThing(drops, "Silver", 400);
                    if (atlasOn) TryAddThing(drops, ColonyAtlasDefs.AetherCodexDefName, 1);
                }
                else
                {
                    academyEndingChoice = "vault";
                    RecordMilestone("scenario:academy:end_vault");
                    TryAddThing(drops, "ManaPotion", 3);
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 3, fallbackDef: "RawMagicyte", fallbackCount: 75);
                    else
                        TryAddThing(drops, "RawMagicyte", 75);
                    if (atlasOn) TryAddThing(drops, ColonyAtlasDefs.AxiomFragmentDefName, 1);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "tower_disciples")
            {
                var drops = new List<Thing>();
                if (option == "A")
                {
                    towerDiscipleChoice = "spare";
                    RecordMilestone("scenario:tower:disciples_spare");
                    SafeAffectNonHostileGoodwill(20);
                    TryAddThing(drops, "Silver", 200);
                }
                else
                {
                    towerDiscipleChoice = "claim";
                    RecordMilestone("scenario:tower:disciples_claim");
                    TryAddThing(drops, "TM_GolemEnergyCore", 1, fallbackDef: "RawMagicyte", fallbackCount: 40);
                    if (Settings.Instance?.enableColonyAtlas ?? true)
                        TryAddThing(drops, "TM_DevelopmentNotes", 1);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "tower_ending")
            {
                towerAct = 5;
                var drops = new List<Thing>();
                if (option == "A")
                {
                    towerEndingChoice = "share";
                    RecordMilestone("scenario:tower:end_share");
                    SafeAffectNonHostileGoodwill(15);
                    if (Settings.Instance?.enableColonyAtlas ?? true)
                        TryAddThing(drops, ColonyAtlasDefs.AetherCodexDefName, 1);
                }
                else
                {
                    towerEndingChoice = "seal";
                    RecordMilestone("scenario:tower:end_seal");
                    TryAddThing(drops, "ManaPotion", 2);
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 2, fallbackDef: "RawMagicyte", fallbackCount: 50);
                    else
                        TryAddThing(drops, "RawMagicyte", 50);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "odyssey_hunters")
            {
                Faction hunters = SafeFindFaction("TM_MageHunters");
                var drops = new List<Thing>();
                if (option == "A")
                {
                    odysseyHunterChoice = "pay";
                    RecordMilestone("scenario:odyssey:hunters_pay");
                    if (home != null && TradeUtility.ColonyHasEnoughSilver(home, 200))
                        TradeUtility.LaunchSilver(home, 200);
                    hunters?.TryAffectGoodwillWith(Faction.OfPlayer, 15, canSendMessage: false, canSendHostilityLetter: false);
                }
                else
                {
                    odysseyHunterChoice = "defend";
                    RecordMilestone("scenario:odyssey:hunters_defend");
                    hunters?.TryAffectGoodwillWith(Faction.OfPlayer, -15, canSendMessage: false, canSendHostilityLetter: false);
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 2, fallbackDef: "RawMagicyte", fallbackCount: 40);
                    else
                        TryAddThing(drops, "RawMagicyte", 40);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "odyssey_ending")
            {
                odysseyAct = 6;
                var drops = new List<Thing>();
                if (option == "A")
                {
                    odysseyEndingChoice = "merge";
                    RecordMilestone("scenario:odyssey:end_merge");
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 3, fallbackDef: "RawMagicyte", fallbackCount: 75);
                    else
                        TryAddThing(drops, "RawMagicyte", 75);
                    if (Settings.Instance?.enableColonyAtlas ?? true)
                        TryAddThing(drops, ColonyAtlasDefs.AetherCodexDefName, 1);
                }
                else
                {
                    odysseyEndingChoice = "close";
                    RecordMilestone("scenario:odyssey:end_close");
                    SafeAffectNonHostileGoodwill(20);
                    TryAddThing(drops, "Silver", 450);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "spirit_path")
            {
                Faction order = SafeFindFaction("TM_WarriorOrder");
                var drops = new List<Thing>();
                if (option == "A")
                {
                    spiritPathChoice = "guardian";
                    RecordMilestone("scenario:spirit:path_guardian");
                    order?.TryAffectGoodwillWith(Faction.OfPlayer, 20, canSendMessage: false, canSendHostilityLetter: false);
                    TryAddThing(drops, "ManaPotion", 2);
                    TryAddThing(drops, "TM_CastScroll_Heal", 1, fallbackDef: "MedicineHerbal", fallbackCount: 5);
                }
                else
                {
                    spiritPathChoice = "vengeance";
                    RecordMilestone("scenario:spirit:path_vengeance");
                    order?.TryAffectGoodwillWith(Faction.OfPlayer, -15, canSendMessage: false, canSendHostilityLetter: false);
                    TryAddThing(drops, "BookOfNecromancer", 1, fallbackDef: "RawMagicyte", fallbackCount: 40);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "spirit_ending")
            {
                spiritAct = 4;
                var drops = new List<Thing>();
                if (option == "A")
                {
                    spiritEndingChoice = "mortal";
                    RecordMilestone("scenario:spirit:end_mortal");
                    SafeAffectNonHostileGoodwill(15);
                    TryAddThing(drops, "Silver", 300);
                }
                else
                {
                    spiritEndingChoice = "warden";
                    RecordMilestone("scenario:spirit:end_warden");
                    if (AetherFlowToggleUtility.IsEnabled)
                        TryAddThing(drops, "TM_ManaCrystal_Pure", 2, fallbackDef: "RawMagicyte", fallbackCount: 50);
                    else
                        TryAddThing(drops, "RawMagicyte", 50);
                    if (Settings.Instance?.enableColonyAtlas ?? true)
                        TryAddThing(drops, "TM_DevelopmentNotes", 1);
                }
                if (home != null) DropNearColony(home, drops);
            }
            else if (storyKey == "ending")
            {
                storyStep = (int)RWoMStoryArcStep.Completed;
                if (option == "A")
                {
                    endingChoice = "share";
                    RecordMilestone("ending_share");
                    SafeAffectNonHostileGoodwill(12);
                    if (home != null)
                    {
                        var gift = new List<Thing>();
                        TryAddThing(gift, "Silver", 300);
                        DropNearColony(home, gift);
                    }
                }
                else
                {
                    endingChoice = "seal";
                    RecordMilestone("ending_seal");
                    if (home != null)
                    {
                        var gift = new List<Thing>();
                        if (AetherFlowToggleUtility.IsEnabled)
                            TryAddThing(gift, "TM_ManaCrystal_Pure", 2, fallbackDef: "RawMagicyte", fallbackCount: 50);
                        else
                            TryAddThing(gift, "RawMagicyte", 50);
                        DropNearColony(home, gift);
                    }
                }
            }
        }

        private void EvaluateScenarioMilestones(int days, Map home)
        {
            if (home == null || string.IsNullOrEmpty(activeScenarioTag))
                return;

            if (activeScenarioTag == "academy")
            {
                EvaluateAcademyCampaign(days, home);
            }
            else if (activeScenarioTag == "tower")
            {
                EvaluateTowerCampaign(days, home);
            }
            else if (activeScenarioTag == "spirit")
            {
                EvaluateSpiritCampaign(days, home);
            }
            else if (activeScenarioTag == "odyssey")
            {
                EvaluateOdysseyCampaign(days, home);
            }
        }

        private void EvaluateAcademyCampaign(int days, Map home)
        {
            if (home == null) return;

            int unlockedSeals = 0;
            ThingDef sealDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AcademySeal");
            if (sealDef != null && home.listerThings != null)
            {
                var seals = home.listerThings.ThingsOfDef(sealDef);
                for (int i = 0; i < seals.Count; i++)
                {
                    if (seals[i] is Building_AcademySeal s && s.Unlocked)
                        unlockedSeals++;
                }
            }

            if (academyAct == 0 && (unlockedSeals >= 3 || (days >= 12 && unlockedSeals >= 1)))
            {
                academyAct = 1;
                RecordMilestone("scenario:academy:act1");
                var drops = new List<Thing>();
                TryAddThing(drops, "RawMagicyte", 20);
                TryAddThing(drops, "TM_CastScroll_Heal", 1, fallbackDef: "MedicineHerbal", fallbackCount: 5);
                TryAddThing(drops, "TM_Grimoire", 1, fallbackDef: "TM_CombatManual", fallbackCount: 1);
                if (Settings.Instance?.enableColonyAtlas ?? true)
                    TryAddThing(drops, "TM_DevelopmentNotes", 1);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Academy_Act1_Title", "TM_Academy_Act1_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (academyAct == 1)
            {
                Faction coven = SafeFindFaction("TM_DarkCoven");
                bool covenCleared = coven != null && home.mapPawns?.AllPawnsSpawned?.Any(p => p.Faction == coven && !p.Dead) == false;
                if (covenCleared)
                {
                    academyAct = 2;
                    RecordMilestone("scenario:academy:act2");
                    SendChoiceLetter(
                        "academy_tomes",
                        "TM_Academy_Act2_Title",
                        "TM_Academy_Act2_Body",
                        "TM_Academy_Act2_OptKeep",
                        "TM_Academy_Act2_OptSeal",
                        null);
                }
            }
            else if (academyAct == 2 && days >= 35)
            {
                academyAct = 3;
                RecordMilestone("scenario:academy:act3");
                var drops = new List<Thing>();
                TryAddThing(drops, "TM_GolemEnergyCore", 1, fallbackDef: "RawMagicyte", fallbackCount: 30);
                DropNearColony(home, drops);
                Faction hunters = SafeFindFaction("TM_MageHunters");
                hunters?.TryAffectGoodwillWith(Faction.OfPlayer, -10, canSendMessage: false, canSendHostilityLetter: false);
                string bodyKey = AetherFlowToggleUtility.IsEnabled ? "TM_Academy_Act3_Body_Aether" : "TM_Academy_Act3_Body_Classic";
                ReceiveSimpleLetter("TM_Academy_Act3_Title", bodyKey, LetterDefOf.NeutralEvent, home);
            }
            else if (academyAct == 3)
            {
                int masters = 0;
                var pawns = home.mapPawns?.FreeColonists;
                if (pawns != null)
                {
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        var m = pawns[i].GetCompAbilityUserMagic();
                        var f = pawns[i].GetCompAbilityUserMight();
                        if ((m?.IsMagicUser == true && m.MagicUserLevel >= 6) || (f?.IsMightUser == true && f.MightUserLevel >= 6))
                            masters++;
                    }
                }
                bool circleBuilt = HasBuildingOnMap(home, "TM_SmallMagicCircle") || HasBuildingOnMap(home, "TM_MajorMagicCircle")
                    || HasBuildingOnMap(home, ColonyAtlasDefs.ColonyHeartDefName);
                if (masters >= 2 || circleBuilt || days >= 65)
                {
                    academyAct = 4;
                    RecordMilestone("scenario:academy:act4");
                    SendChoiceLetter(
                        "academy_ending",
                        "TM_Academy_Act4_Title",
                        "TM_Academy_Act4_Body",
                        "TM_Academy_Act4_OptCouncil",
                        "TM_Academy_Act4_OptVault",
                        null);
                }
            }
        }

        private void EvaluateTowerCampaign(int days, Map home)
        {
            if (home == null) return;
            var archive = home.listerThings?.AllThings?.OfType<Building_TowerArchive>().FirstOrDefault();
            if (towerAct == 0 && archive != null && archive.Ready)
            {
                towerAct = 1;
                RecordMilestone("scenario:tower:clues");
                ReceiveSimpleLetter("TM_Tower_Act1_Title", "TM_Tower_Act1_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (towerAct <= 1 && archive != null && archive.Read)
            {
                towerAct = 2;
                RecordMilestone("scenario:tower:archive");
                var drops = new List<Thing>();
                TryAddThing(drops, "RawMagicyte", 25);
                TryAddThing(drops, "ManaPotion", 1);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Tower_Act2_Title", "TM_Tower_Act2_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (towerAct == 2 && days >= 30)
            {
                towerAct = 3;
                RecordMilestone("scenario:tower:disciples");
                SendChoiceLetter(
                    "tower_disciples",
                    "TM_Tower_Act3_Title",
                    "TM_Tower_Act3_Body",
                    "TM_Tower_Act3_OptSpare",
                    "TM_Tower_Act3_OptClaim",
                    null);
            }
            else if (towerAct == 3 && (days >= 50 || HasBuildingOnMap(home, "TM_SmallMagicCircle") || HasBuildingOnMap(home, ColonyAtlasDefs.ColonyHeartDefName)))
            {
                towerAct = 4;
                RecordMilestone("scenario:tower:finale");
                SendChoiceLetter(
                    "tower_ending",
                    "TM_Tower_Act4_Title",
                    "TM_Tower_Act4_Body",
                    "TM_Tower_Act4_OptShare",
                    "TM_Tower_Act4_OptSeal",
                    null);
            }
        }

        private void EvaluateOdysseyCampaign(int days, Map home)
        {
            if (home == null) return;
            if (odysseyAct == 0 && (days >= 4 || CountItemOnMap(home, "RawMagicyte") >= 25 || HasBuildingOnMap(home, "TM_ManaSiphon")))
            {
                odysseyAct = 1;
                RecordMilestone("scenario:odyssey:act1");
                var drops = new List<Thing>();
                TryAddThing(drops, "RawMagicyte", 30);
                TryAddThing(drops, "TM_CastScroll_Blink", 1, fallbackDef: "TM_CastScroll_Heal", fallbackCount: 1);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Odyssey_Act1_Title", "TM_Odyssey_Act1_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (odysseyAct == 1 && days >= 15 && (HasBuildingOnMap(home, "TM_ManaSiphon") || HasBuildingOnMap(home, "TM_ManaBeacon") || HasBuildingOnMap(home, "TM_AetherAstrolabe")))
            {
                odysseyAct = 2;
                RecordMilestone("scenario:odyssey:act2");
                var drops = new List<Thing>();
                TryAddThing(drops, "ManaPotion", 2);
                if (AetherFlowToggleUtility.IsEnabled)
                    TryAddThing(drops, "TM_ManaCrystal_Pure", 1, fallbackDef: "Silver", fallbackCount: 100);
                else
                    TryAddThing(drops, "Silver", 100);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Odyssey_Act2_Title", "TM_Odyssey_Act2_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (odysseyAct == 2 && (HasBuildingOnMap(home, "TM_AR_RiftGate") || days >= 40))
            {
                odysseyAct = 3;
                RecordMilestone("scenario:odyssey:act3");
                SendChoiceLetter(
                    "odyssey_hunters",
                    "TM_Odyssey_Act3_Title",
                    "TM_Odyssey_Act3_Body",
                    "TM_Odyssey_Act3_OptPay",
                    "TM_Odyssey_Act3_OptDefend",
                    null);
            }
            else if (odysseyAct == 3 && (HasBuildingOnMap(home, ColonyAtlasDefs.ColonyHeartDefName) || HasBuildingOnMap(home, "TM_GrandAtmosphereDome") || days >= 70))
            {
                odysseyAct = 4;
                RecordMilestone("scenario:odyssey:act4");
                var drops = new List<Thing>();
                if (Settings.Instance?.enableColonyAtlas ?? true)
                    TryAddThing(drops, ColonyAtlasDefs.AxiomFragmentDefName, 1, fallbackDef: "ManaPotion", fallbackCount: 3);
                else
                    TryAddThing(drops, "ManaPotion", 3);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Odyssey_Act4_Title", "TM_Odyssey_Act4_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (odysseyAct == 4 && days >= 85)
            {
                odysseyAct = 5;
                RecordMilestone("scenario:odyssey:act5");
                SendChoiceLetter(
                    "odyssey_ending",
                    "TM_Odyssey_Act5_Title",
                    "TM_Odyssey_Act5_Body",
                    "TM_Odyssey_Act5_OptMerge",
                    "TM_Odyssey_Act5_OptClose",
                    null);
            }
        }

        private void EvaluateSpiritCampaign(int days, Map home)
        {
            if (home == null) return;
            if (spiritAct == 0 && (home.mapPawns?.FreeColonists?.Count ?? 0) > 0 && days >= 1)
            {
                spiritAct = 1;
                RecordMilestone("scenario:spirit:act1");
                var drops = new List<Thing>();
                TryAddThing(drops, "RawMagicyte", 20);
                TryAddThing(drops, "MedicineHerbal", 5);
                DropNearColony(home, drops);
                ReceiveSimpleLetter("TM_Spirit_Act1_Title", "TM_Spirit_Act1_Body", LetterDefOf.PositiveEvent, home);
            }
            else if (spiritAct == 1 && days >= 20)
            {
                spiritAct = 2;
                RecordMilestone("scenario:spirit:ch2");
                SendChoiceLetter(
                    "spirit_path",
                    "TM_Spirit_Act2_Title",
                    "TM_Spirit_Act2_Body",
                    "TM_Spirit_Act2_OptGuardian",
                    "TM_Spirit_Act2_OptVengeance",
                    null);
            }
            else if (spiritAct == 2 && days >= 45)
            {
                spiritAct = 3;
                RecordMilestone("scenario:spirit:act3");
                SendChoiceLetter(
                    "spirit_ending",
                    "TM_Spirit_Act3_Title",
                    "TM_Spirit_Act3_Body",
                    "TM_Spirit_Act3_OptMortal",
                    "TM_Spirit_Act3_OptWarden",
                    null);
            }
        }

        public string BuildChronicleSummaryText()
        {
            var sb = new StringBuilder();
            if (!IsStorylineEnabled)
            {
                sb.AppendLine("TM_Chronicle_Disabled".Translate());
                return sb.ToString();
            }

            sb.AppendLine("TM_Chronicle_ArcHeader".Translate());
            sb.AppendLine($"• {("TM_Chronicle_Step_" + storyStep).Translate()}");
            if (!string.IsNullOrEmpty(hunterChoice))
                sb.AppendLine($"• {("TM_Chronicle_Hunter_" + hunterChoice).Translate()}");
            if (!string.IsNullOrEmpty(endingChoice))
                sb.AppendLine($"• {("TM_Chronicle_Ending_" + endingChoice).Translate()}");

            if (!string.IsNullOrEmpty(activeScenarioTag))
            {
                sb.AppendLine();
                sb.AppendLine("TM_Chronicle_ScenarioHeader".Translate());
                sb.AppendLine($"• {("TM_Chronicle_Scen_" + activeScenarioTag).Translate()}");
                if (activeScenarioTag == "academy")
                {
                    sb.AppendLine($"• {("TM_Chronicle_Academy_Act_" + Math.Min(academyAct, 5)).Translate()}");
                    if (!string.IsNullOrEmpty(academyTomeChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Academy_Tomes_" + academyTomeChoice).Translate()}");
                    if (!string.IsNullOrEmpty(academyEndingChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Academy_End_" + academyEndingChoice).Translate()}");
                }
                else if (activeScenarioTag == "tower")
                {
                    sb.AppendLine($"• {("TM_Chronicle_Tower_Act_" + Math.Min(towerAct, 5)).Translate()}");
                    if (!string.IsNullOrEmpty(towerDiscipleChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Tower_Disc_" + towerDiscipleChoice).Translate()}");
                    if (!string.IsNullOrEmpty(towerEndingChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Tower_End_" + towerEndingChoice).Translate()}");
                }
                else if (activeScenarioTag == "odyssey")
                {
                    sb.AppendLine($"• {("TM_Chronicle_Odyssey_Act_" + Math.Min(odysseyAct, 6)).Translate()}");
                    if (!string.IsNullOrEmpty(odysseyHunterChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Odyssey_Hunt_" + odysseyHunterChoice).Translate()}");
                    if (!string.IsNullOrEmpty(odysseyEndingChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Odyssey_End_" + odysseyEndingChoice).Translate()}");
                }
                else if (activeScenarioTag == "spirit")
                {
                    sb.AppendLine($"• {("TM_Chronicle_Spirit_Act_" + Math.Min(spiritAct, 4)).Translate()}");
                    if (!string.IsNullOrEmpty(spiritPathChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Spirit_Path_" + spiritPathChoice).Translate()}");
                    if (!string.IsNullOrEmpty(spiritEndingChoice))
                        sb.AppendLine($"• {("TM_Chronicle_Spirit_End_" + spiritEndingChoice).Translate()}");
                }
            }

            sb.AppendLine();
            sb.AppendLine("TM_Chronicle_Milestones".Translate(chronicleEntries.Count));
            return sb.ToString().TrimEnd();
        }

        private void RecordMilestone(string id)
        {
            if (!string.IsNullOrEmpty(id) && !chronicleEntries.Contains(id))
                chronicleEntries.Add(id);
        }

        private static string DetectScenarioTag()
        {
            var parts = Verse.Current.Game?.Scenario?.AllParts;
            if (parts == null) return string.Empty;
            foreach (ScenPart part in parts)
            {
                string name = part?.GetType().Name ?? string.Empty;
                if (name == "ScenPart_AcademyStart") return "academy";
                if (name == "ScenPart_MageTowerStart") return "tower";
                if (name == "ScenPart_SpiritStart") return "spirit";
                if (name == "ScenPart_MagicalShipArrival") return "odyssey";
            }
            return string.Empty;
        }

        private static Map GetPrimaryPlayerHomeMap()
        {
            var maps = Find.Maps;
            if (maps == null) return null;
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i] != null && maps[i].IsPlayerHome)
                    return maps[i];
            }
            return null;
        }

        private static bool IsResearched(string defName)
            => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(defName)?.IsFinished == true;

        private static int CountItemOnMap(Map map, string defName)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (map?.listerThings == null || td == null) return 0;
            var list = map.listerThings.ThingsOfDef(td);
            int sum = 0;
            for (int i = 0; i < list.Count; i++)
                sum += list[i].stackCount;
            return sum;
        }

        private static bool HasBuildingOnMap(Map map, string defName)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            return map?.listerThings != null && td != null && map.listerThings.ThingsOfDef(td).Count > 0;
        }

        private static void TryAddThing(List<Thing> list, string defName, int count, string fallbackDef = null, int fallbackCount = 1)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            int qty = count;
            if (td == null && !string.IsNullOrEmpty(fallbackDef))
            {
                td = DefDatabase<ThingDef>.GetNamedSilentFail(fallbackDef);
                qty = fallbackCount;
            }
            if (td == null || td.thingClass == null || qty <= 0) return;
            Thing t = ThingMaker.MakeThing(td, td.MadeFromStuff ? GenStuff.DefaultStuffFor(td) : null);
            t.stackCount = Math.Min(qty, Math.Max(1, td.stackLimit));
            list.Add(t);
        }

        private static void DropNearColony(Map home, List<Thing> things)
        {
            if (home == null || things == null || things.Count == 0)
                return;
            IntVec3 dropSpot = DropCellFinder.TradeDropSpot(home);
            if (!dropSpot.IsValid)
                dropSpot = home.Center;
            try
            {
                DropPodUtility.DropThingsNear(dropSpot, home, things, canRoofPunch: false, allowFogged: false);
            }
            catch
            {
                for (int i = 0; i < things.Count; i++)
                    GenPlace.TryPlaceThing(things[i], dropSpot, home, ThingPlaceMode.Near);
            }
        }

        private static void ReceiveSimpleLetter(string titleKey, string bodyKey, LetterDef def, Map home)
        {
            if (Find.LetterStack == null) return;
            LookTargets target = home != null ? new LookTargets(DropCellFinder.TradeDropSpot(home), home) : LookTargets.Invalid;
            Find.LetterStack.ReceiveLetter(titleKey.Translate(), bodyKey.Translate(), def ?? LetterDefOf.NeutralEvent, target);
        }

        private static void SendChoiceLetter(string storyKey, string titleKey, string bodyKey, string optA, string optB, string optC)
        {
            if (Find.LetterStack == null) return;
            LetterDef ldef = DefDatabase<LetterDef>.GetNamedSilentFail("TM_StoryChoiceLetter");
            if (ldef == null)
            {
                ReceiveSimpleLetter(titleKey, bodyKey, LetterDefOf.NeutralEvent, GetPrimaryPlayerHomeMap());
                return;
            }
            var letter = (ChoiceLetter_RWoMStory)LetterMaker.MakeLetter(titleKey.Translate(), bodyKey.Translate(), ldef);
            letter.storyKey = storyKey;
            letter.optionAKey = optA;
            letter.optionBKey = optB;
            letter.optionCKey = optC ?? string.Empty;
            Find.LetterStack.ReceiveLetter(letter);
        }
    }
}
