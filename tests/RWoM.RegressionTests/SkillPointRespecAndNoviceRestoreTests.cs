using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using Verse;
using Verse.AI;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class SkillPointRespecAndNoviceRestoreTests
{
    private static readonly string[] RequiredRespecKeys =
    [
        "TM_Respec_Btn",
        "TM_Respec_Tooltip",
        "TM_Respec_Confirm",
        "TM_Respec_DoneMessage",
        "TM_Respec_NothingToRefund",
        "TM_Respec_UnavailableCombat"
    ];

    private static readonly string[] SupportedLanguages =
    [
        "ChineseSimplified",
        "English",
        "Japanese",
        "Portuguese",
        "PortugueseBrazilian",
        "Russian",
        "Spanish",
        "Ukrainian"
    ];

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("RespecAndNovice.AscendedBladedancerSprintRankAndCommonSkillsRestoreAcrossLoad", AscendedBladedancerSprintRankAndCommonSkillsRestoreAcrossLoad);
        yield return new("RespecAndNovice.ClassicAndProgressionNoviceSharedSpellsRetainRanksAndRepairStandaloneLearned", ClassicAndProgressionNoviceSharedSpellsRetainRanksAndRepairStandaloneLearned);
        yield return new("RespecAndNovice.MightSkillPointRespecExactRefundCooldownPreservationAndCombatBlock", MightSkillPointRespecExactRefundCooldownPreservationAndCombatBlock);
        yield return new("RespecAndNovice.MagicSkillPointRespecSharedDemonDeduplicationChildRevokeAndEightLanguageKeys", MagicSkillPointRespecSharedDemonDeduplicationChildRevokeAndEightLanguageKeys);
        yield return new("RespecAndNovice.GrimoireInlineFiniteRowsAndPlanModeStaging", GrimoireInlineFiniteRowsAndPlanModeStaging);
        yield return new("RespecAndNovice.GladiatorWandererMulticlassPromoteStrandedTraitRepairAndClassicLevelUp", GladiatorWandererMulticlassPromoteStrandedTraitRepairAndClassicLevelUp);
        yield return new("RespecAndNovice.MigratedOldRomLevel200PawnRecoversFull200SpWithoutLearnOrCorpseChildExploit", MigratedOldRomLevel200PawnRecoversFull200SpWithoutLearnOrCorpseChildExploit);
        yield return new("RespecAndNovice.GrimoireGuidePopulatesEmpathAndAllMightClassAbilityRostersAndLinks", GrimoireGuidePopulatesEmpathAndAllMightClassAbilityRostersAndLinks);
        yield return new("RespecAndNovice.SuperSoldierHerbalSelfTendDraftedTendAndFieldDressingAdvanceProgression", SuperSoldierHerbalSelfTendDraftedTendAndFieldDressingAdvanceProgression);
    }

    private static void Prepare(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        {
            ability.abilityClass = typeof(PawnAbility);
            ability.shouldInitialize = true;
        }
    }

    private static CompClassProgression EnrollProgression(Pawn pawn, Vocation vocation, string? classId = null, DisciplineDomain domain = DisciplineDomain.Might, InitiationStage stage = InitiationStage.Foundation)
    {
        var comp = new CompClassProgression { parent = pawn };
        pawn.AllComps.Add(comp);
        Check.Equal(true, comp.BeginNewProgression(vocation), "enroll progression");
        if (classId != null)
        {
            var disciplinesField = typeof(ClassProgressionState).GetField("disciplines", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var list = (List<DisciplineProgress>)disciplinesField.GetValue(comp.State)!;
            var progress = new DisciplineProgress();
            Set(progress, "classId", classId);
            Set(progress, "domain", domain);
            Set(progress, "stage", stage);
            list.Add(progress);
        }
        return comp;
    }

    private static void AscendedBladedancerSprintRankAndCommonSkillsRestoreAcrossLoad(RuntimeFixture f)
    {
        Prepare(f);
        var (pawn, _, might) = PawnWithComps(false, true);
        pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Bladedancer));
        EnrollProgression(pawn, Vocation.Warrior, "rwom.bladedancer", DisciplineDomain.Might, InitiationStage.Ascended);

        // Simulate a high-level Ascended Bladedancer who learned Sprint (leveled to III) and Gear Repair via scroll,
        // where legacy save left MightPowersStandalone[GearRepair].learned = false while skill_GearRepair = true.
        might.MightData.MightUserLevel = 187;
        might.MightData.MightAbilityPoints = 12;
        might.skill_Sprint = true;
        might.skill_GearRepair = true;

        var sprintOwner = might.MightData.MightPowersG.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint));
        sprintOwner.learned = false; // simulate legacy save missing owner.learned on non-Gladiator
        sprintOwner.level = 3;

        var gearRepairOwner = might.MightData.MightPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_GearRepair));
        gearRepairOwner.learned = false;

        Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 0, 0), "buy finite GearRepair rank 1");
        Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 0, 1), "buy finite GearRepair rank 2");
        Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 0, 2), "buy finite GearRepair rank 3");

        // Pre-seed stale basic TM_Sprint in runtime Powers to ensure reload strips lower tiers and installs TM_Sprint_III
        might.AddPawnAbility(TorannMagicDefOf.TM_Sprint);

        var initSkill = typeof(CompAbilityUserMight).GetMethod("InitializeSkill", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        initSkill.Invoke(might, null);

        Check.Equal(true, sprintOwner.learned, "Sprint owner marked learned on non-Gladiator");
        Check.Equal(true, gearRepairOwner.learned, "GearRepair standalone owner marked learned from skill_GearRepair flag");
        Check.Equal(true, might.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sprint_III), "InitializeSkill grants saved TM_Sprint_III rank");
        Check.Equal(false, might.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sprint), "InitializeSkill strips stale rank-0 TM_Sprint");

        // Also verify TM_ClassState.RestoreCurrentMightRuntime preserves TM_Sprint_III on non-Gladiators
        might.RemovePawnAbility(TorannMagicDefOf.TM_Sprint_III);
        might.AddPawnAbility(TorannMagicDefOf.TM_Sprint);
        TM_ClassState.RestoreCurrentMightRuntime(might);

        Check.Equal(true, might.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sprint_III), "RestoreCurrentMightRuntime restores TM_Sprint_III");
        Check.Equal(false, might.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sprint), "RestoreCurrentMightRuntime removes stale TM_Sprint");
        Check.Equal(3, FiniteSkillTrees.Rank(pawn, "TM_GearRepair", 0), "FiniteSkillTrees rank preserved");
    }

    private static void ClassicAndProgressionNoviceSharedSpellsRetainRanksAndRepairStandaloneLearned(RuntimeFixture f)
    {
        Prepare(f);

        // 1) Classic Fire Mage with scroll-taught Blink_II (multi-variant) and Teleport (single-variant)
        var (classicPawn, classicMagic, _) = PawnWithComps(true, false);
        classicPawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));

        classicMagic.spell_Teleport = true;
        classicMagic.spell_Blink = true;

        var teleportOwner = classicMagic.MagicData.MagicPowersA.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Teleport));
        teleportOwner.learned = true;

        var blinkScrollOwner = classicMagic.MagicData.MagicPowersA.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Blink));
        blinkScrollOwner.learned = true;
        blinkScrollOwner.level = 2; // TM_Blink_II
        var blinkII = (TMAbilityDef)blinkScrollOwner.TMabilityDefs[2];

        classicMagic.AddPawnAbility(TorannMagicDefOf.TM_Blink);

        var initSpell = typeof(CompAbilityUserMagic).GetMethod("InitializeSpell", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        initSpell.Invoke(classicMagic, null);

        Check.Equal(true, classicMagic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Teleport), "InitializeSpell grants TM_Teleport cleanly");
        Check.Equal(true, classicMagic.AbilityData.Powers.Any(a => a.Def == blinkII), "InitializeSpell grants TM_Blink_II instead of basic TM_Blink");
        Check.Equal(false, classicMagic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Blink), "InitializeSpell removes stale base TM_Blink");

        classicMagic.RemovePawnAbility(blinkII);
        classicMagic.AddPawnAbility(TorannMagicDefOf.TM_Blink);
        TM_ClassState.RestoreCurrentMagicRuntime(classicMagic);
        Check.Equal(true, classicMagic.AbilityData.Powers.Any(a => a.Def == blinkII), "RestoreCurrentMagicRuntime restores TM_Blink_II on non-Arcanist");
        Check.Equal(false, classicMagic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Blink), "RestoreCurrentMagicRuntime strips stale TM_Blink");

        // 2) Progression Mage with legacy standalone novice flags (spell_ManaShield / spell_Ignite / spell_SmokeCloud)
        var (progPawn, progMagic, _) = PawnWithComps(true, false);
        EnrollProgression(progPawn, Vocation.Mage, "rwom.fire", DisciplineDomain.Magic, InitiationStage.Adept);
        progMagic.spell_ManaShield = true;
        progMagic.spell_Ignite = true;
        progMagic.spell_Blink = true;

        var shieldOwner = progMagic.MagicData.MagicPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_ManaShield));
        var igniteOwner = progMagic.MagicData.MagicPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Ignite));
        var blinkOwner = progMagic.MagicData.MagicPowersA.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Blink));
        shieldOwner.learned = false;
        igniteOwner.learned = false;
        blinkOwner.learned = false;

        ClassSpellAccess.RestoreLearned(progMagic);

        Check.Equal(true, shieldOwner.learned, "MagicPowersStandalone ManaShield repaired from spell_ManaShield");
        Check.Equal(true, igniteOwner.learned, "MagicPowersStandalone Ignite repaired from spell_Ignite");
        Check.Equal(false, blinkOwner.learned, "MagicPowersA SharedScrollOwner not prematurely mutated before scroll DoEffect");
    }

    private static void MightSkillPointRespecExactRefundCooldownPreservationAndCombatBlock(RuntimeFixture f)
    {
        Prepare(f);
        var (pawn, _, might) = PawnWithComps(false, true);
        pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Bladedancer));
        var prog = EnrollProgression(pawn, Vocation.Warrior, "rwom.bladedancer", DisciplineDomain.Might, InitiationStage.Ascended);
        var bladePath = prog.State.Find("rwom.bladedancer")!;

        might.MightData.MightUserLevel = 187;
        might.MightData.MightUserXP = 4321;
        might.MightData.MightAbilityPoints = 5;

        // 1) Global stats: 4 + 3 = 7 SP
        might.MightData.MightPowerSkill_global_refresh.First().level = 4;
        might.MightData.MightPowerSkill_global_seff.First().level = 3;

        // 2) BladeFocus pwr (costToLevel = 2, level = 3 -> 6 SP)
        var bladeFocusOwner = might.MightData.MightPowersB.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_BladeFocus));
        bladeFocusOwner.learned = true;
        var bladeFocusPwr = might.MightData.GetSkill_Power(TorannMagicDefOf.TM_BladeFocus);
        Check.Equal(2, bladeFocusPwr.costToLevel, "BladeFocus pwr costs 2 SP per level");
        bladeFocusPwr.level = 3;

        // 3) PhaseStrike variant rank = 3 (3 SP) + PhaseStrike eff level = 2
        var phaseStrikeOwner = might.MightData.MightPowersB.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_PhaseStrike));
        phaseStrikeOwner.learned = true;
        phaseStrikeOwner.level = 3;
        might.AddPawnAbility((TMAbilityDef)phaseStrikeOwner.TMabilityDefs[3]);
        var phaseStrikeEff = might.MightData.GetSkill_Efficiency(TorannMagicDefOf.TM_PhaseStrike);
        phaseStrikeEff.level = 2;
        int bladeArtEffCost = 2 * phaseStrikeEff.costToLevel;

        // 4) Sprint scroll skill at rank 3 (3 SP) with an active cooldown of 420 ticks
        might.skill_Sprint = true;
        var sprintOwner = might.MightData.MightPowersG.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint));
        sprintOwner.learned = true;
        sprintOwner.level = 3;
        might.AddPawnAbility(TorannMagicDefOf.TM_Sprint_III);
        var sprintRuntimeBefore = might.AbilityData.Powers.Single(a => a.Def == TorannMagicDefOf.TM_Sprint_III);
        sprintRuntimeBefore.CooldownTicksLeft = 420;

        // 5) FiniteSkillTrees: GearRepair (3 + 2 = 5 SP) + StrongBack (1 SP)
        might.skill_GearRepair = true;
        might.skill_StrongBack = true;
        var gearOwner = might.MightData.MightPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_GearRepair));
        gearOwner.learned = true;
        might.MightData.MightAbilityPoints += 6; // fund 6 finite buys so remaining stays 5
        for (int r = 0; r < 3; r++) Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 0, r), "buy GearRepair A");
        for (int r = 0; r < 2; r++) Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 1, r), "buy GearRepair B");
        Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_StrongBack", 0, 0), "buy StrongBack A");

        // 6) BladePassageUpgrades = 2 (2 SP)
        Set(bladePath, "BladePassageUpgrades", 2);

        int expectedMightRefund = 7 + 6 + 3 + bladeArtEffCost + 3 + 5 + 1 + 2;
        int initialUnspent = 187 - expectedMightRefund;
        might.MightData.MightAbilityPoints = initialUnspent;
        Check.Equal(expectedMightRefund, TM_SkillPointRespec.CalculateRefundablePoints(pawn, magic: false), "exact Might refundable SP");

        // Block during busy casting stance
        pawn.stances = new Pawn_StanceTracker(pawn);
        pawn.stances.curStance = (Stance_Busy)RuntimeHelpers.GetUninitializedObject(typeof(Stance_Warmup));
        Check.Equal(false, TM_SkillPointRespec.CanRespec(pawn, magic: false, out int blockedPts, out string reason), "blocked while casting");
        Check.Equal(expectedMightRefund, blockedPts, "refundable count still reported when combat-blocked");
        Check.Equal("TM_Respec_UnavailableCombat", reason, "combat block localization key");
        Check.Equal(false, TM_SkillPointRespec.TryRespec(pawn, magic: false, out _), "TryRespec refuses while casting");

        // Idle -> Respec succeeds
        pawn.stances.curStance = new Stance_Mobile();
        Check.Equal(true, TM_SkillPointRespec.CanRespec(pawn, magic: false, out int readyPts, out _), "idle can respec");
        Check.Equal(expectedMightRefund, readyPts, "ready refundable SP");
        Check.Equal(true, TM_SkillPointRespec.TryRespec(pawn, magic: false, out int refunded), "Execute Might respec");
        Check.Equal(expectedMightRefund, refunded, "exact SP refunded");
        Check.Equal(initialUnspent + expectedMightRefund, might.MightData.MightAbilityPoints, "initial + refunded SP");

        // Level, XP, Stage, and unlocked powers preserved
        Check.Equal(187, might.MightData.MightUserLevel, "level preserved");
        Check.Equal(4321, might.MightData.MightUserXP, "XP preserved");
        Check.Equal(InitiationStage.Ascended, bladePath.Stage, "Ascended stage preserved");
        Check.Equal(true, sprintOwner.learned && sprintOwner.level == 0, "Sprint stays learned at base rank 0");
        Check.Equal(true, gearOwner.learned, "GearRepair stays learned");
        Check.Equal(0, FiniteSkillTrees.Rank(pawn, "TM_GearRepair", 0), "Finite GearRepair line A reset to 0");
        Check.Equal(0, FiniteSkillTrees.Rank(pawn, "TM_GearRepair", 1), "Finite GearRepair line B reset to 0");
        Check.Equal(0, (int)typeof(DisciplineProgress).GetField("BladePassageUpgrades", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(bladePath)!, "BladePassageUpgrades reset to 0");

        // Cooldown preserved across TM_Sprint_III -> TM_Sprint downgrade!
        Check.Equal(false, might.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_Sprint_III), "TM_Sprint_III removed");
        var sprintRuntimeAfter = Check.NotNull(might.AbilityData.Powers.SingleOrDefault(a => a.Def == TorannMagicDefOf.TM_Sprint), "base TM_Sprint restored");
        Check.Equal(420, sprintRuntimeAfter.CooldownTicksLeft, "active Sprint cooldown preserved across rank reset");

        // Idempotency: immediate second Respec refunds 0 and returns false
        Check.Equal(false, TM_SkillPointRespec.CanRespec(pawn, magic: false, out int secondRefund, out string emptyKey), "second respec disabled");
        Check.Equal(0, secondRefund, "0 refundable after respec");
        Check.Equal("TM_Respec_NothingToRefund", emptyKey, "nothing-to-refund key");
        Check.Equal(false, TM_SkillPointRespec.TryRespec(pawn, magic: false, out _), "second TryRespec no-op");
        Check.Equal(initialUnspent + expectedMightRefund, might.MightData.MightAbilityPoints, "SP unchanged on second attempt");
    }

    private static void MagicSkillPointRespecSharedDemonDeduplicationChildRevokeAndEightLanguageKeys(RuntimeFixture f)
    {
        Prepare(f);
        var (pawn, magic, might) = PawnWithComps(true, true);
        EnrollProgression(pawn, Vocation.WarriorMage, "rwom.warlock", DisciplineDomain.Magic, InitiationStage.Master);

        magic.MagicData.MagicUserLevel = 15;
        magic.MagicData.MagicAbilityPoints = 3;

        // 1) Shared Warlock/Succubus demon power (TM_ShadowBolt) in both MagicPowersWD and MagicPowersSD -> must count ONCE!
        var wdShadowBolt = magic.MagicData.MagicPowersWD.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowBolt));
        var sdShadowBolt = magic.MagicData.MagicPowersSD.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowBolt));
        wdShadowBolt.learned = true;
        wdShadowBolt.level = 2; // 2 SP
        sdShadowBolt.learned = true;
        sdShadowBolt.level = 2; // shared family duplicate!

        // 2) Skill listed twice in AllMagicPowerSkills (MagicPowerSkill_AdvancedHeal) -> must count ONCE!
        var advHealPwr = magic.MagicData.MagicPowerSkill_AdvancedHeal.First();
        advHealPwr.level = 3; // costToLevel = 1 -> 3 SP

        // 3) Rank-gated child powers (LightSkip_ver -> Mass/Global in MagicPowersStandalone)
        var lightSkip = magic.MagicData.AllMagicPowers.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_LightSkip));
        var lightSkipMass = magic.MagicData.MagicPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_LightSkipMass));
        var lightSkipGlobal = magic.MagicData.MagicPowersStandalone.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_LightSkipGlobal));
        lightSkip.learned = true;
        lightSkipMass.learned = true;
        lightSkipGlobal.learned = true;
        magic.AddPawnAbility(TorannMagicDefOf.TM_LightSkip);
        magic.AddPawnAbility(TorannMagicDefOf.TM_LightSkipMass);
        magic.AddPawnAbility(TorannMagicDefOf.TM_LightSkipGlobal);
        var lightSkipPwr = magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_LightSkip);
        lightSkipPwr.level = 2; // costToLevel = 2 -> 4 SP!

        // 4) Magic FiniteSkillTrees (ManaShield = 3 SP) AND Might FiniteSkillTrees (GearRepair = 2 SP, must NOT be touched!)
        magic.spell_ManaShield = true;
        might.skill_GearRepair = true;
        ClassSpellAccess.RestoreLearned(magic);
        TM_ClassState.SyncMightScrollOwners(might);
        magic.MagicData.MagicAbilityPoints += 3;
        might.MightData.MightAbilityPoints = 2;
        for (int r = 0; r < 3; r++) Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_ManaShield", 0, r), "buy ManaShield A");
        for (int r = 0; r < 2; r++) Check.Equal(true, FiniteSkillTrees.TryBuy(pawn, "TM_GearRepair", 0, r), "buy GearRepair A");

        int expectedMagicRefund = 2 + (3 * advHealPwr.costToLevel) + (2 * lightSkipPwr.costToLevel) + 3;
        Check.Equal(expectedMagicRefund, TM_SkillPointRespec.CalculateRefundablePoints(pawn, magic: true), "exact Magic refundable SP without double-counting");

        Check.Equal(true, TM_SkillPointRespec.TryRespec(pawn, magic: true, out int refunded), "Execute Magic respec");
        Check.Equal(expectedMagicRefund, refunded, "exact Magic SP refunded");
        Check.Equal(3 + expectedMagicRefund, magic.MagicData.MagicAbilityPoints, "Magic SP updated");

        Check.Equal(0, wdShadowBolt.level, "WD ShadowBolt level reset");
        Check.Equal(0, sdShadowBolt.level, "SD ShadowBolt level reset");
        Check.Equal(false, lightSkipMass.learned, "rank-gated TM_LightSkipMass unlearned until ver repurchased");
        Check.Equal(false, lightSkipGlobal.learned, "rank-gated TM_LightSkipGlobal unlearned until ver repurchased");
        Check.Equal(false, magic.AbilityData.Powers.Any(a => a.Def == TorannMagicDefOf.TM_LightSkipMass || a.Def == TorannMagicDefOf.TM_LightSkipGlobal), "rank-gated LightSkip variants removed from runtime hotbar");
        Check.Equal(0, FiniteSkillTrees.Rank(pawn, "TM_ManaShield", 0), "Magic FiniteSkillTrees reset");
        Check.Equal(2, FiniteSkillTrees.Rank(pawn, "TM_GearRepair", 0), "Might FiniteSkillTrees untouched by Magic respec");

        // 5) Verify all 8 language packs ship every TM_Respec_* key cleanly
        foreach (string lang in SupportedLanguages)
        {
            string xmlPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_SkillRespec.xml");
            Check.Equal(true, File.Exists(xmlPath), $"{lang} TM_SkillRespec.xml exists");
            var doc = XDocument.Load(xmlPath);
            var keys = doc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string reqKey in RequiredRespecKeys)
            {
                Check.Equal(true, keys.TryGetValue(reqKey, out string? val) && !string.IsNullOrWhiteSpace(val), $"{lang} has non-empty {reqKey}");
            }
        }
    }

    private static void GrimoireInlineFiniteRowsAndPlanModeStaging(RuntimeFixture f)
    {
        Prepare(f);
        var (pawn, magic, might) = PawnWithComps(true, true);
        EnrollProgression(pawn, Vocation.WarriorMage, "rwom.bladedancer", DisciplineDomain.Might, InitiationStage.Adept);

        magic.spell_ManaShield = true;
        might.skill_GearRepair = true;
        ClassSpellAccess.RestoreLearned(magic);
        TM_ClassState.SyncMightScrollOwners(might);

        magic.MagicData.MagicAbilityPoints = 4;
        might.MightData.MightAbilityPoints = 4;

        var window = Build(pawn);
        Check.Equal(2, window.GetInlineFiniteSkillLineCount("TM_GearRepair", 0), "GearRepair exposes 2 inline finite upgrade rows");
        Check.Equal(2, window.GetInlineFiniteSkillLineCount("TM_ManaShield", 0), "ManaShield exposes 2 inline finite upgrade rows");
        Check.Equal(1, window.GetInlineFiniteSkillLineCount("TM_BurningFury", 0), "BurningFury exposes 1 inline finite upgrade row");
        Check.Equal(0, window.GetInlineFiniteSkillLineCount("TM_VitalityBrand", 0), "Shared group alias TM_Branding not duplicated across individual Brand cards");
        Check.Equal(0, window.GetInlineFiniteSkillLineCount("TM_GearRepair", 3), "Cards with legacy pwr/eff/ver rows do not double-render finite rows");

        // Stage finite upgrades via Plan SP mode and commit
        window.PlanModeActive = true;
        window.StageFiniteSkill("TM_GearRepair", mightBranch: true, line: 0);
        window.StageFiniteSkill("TM_GearRepair", mightBranch: true, line: 0);
        window.StageFiniteSkill("TM_ManaShield", mightBranch: false, line: 1);
        Check.Equal(3, window.TotalStagedActionsCount, "3 finite skill actions staged");
        Check.Equal(2, window.EffectiveAvailableMightPoints, "2 Might SP reserved in Plan mode");
        Check.Equal(3, window.EffectiveAvailableMagicPoints, "1 Magic SP reserved in Plan mode");

        window.CommitStagedPlan();
        Check.Equal(2, FiniteSkillTrees.Rank(pawn, "TM_GearRepair", 0), "Committed 2 ranks of GearRepair line A");
        Check.Equal(1, FiniteSkillTrees.Rank(pawn, "TM_ManaShield", 1), "Committed 1 rank of ManaShield line B");
        Check.Equal(2, might.MightData.MightAbilityPoints, "2 Might SP deducted on commit");
        Check.Equal(3, magic.MagicData.MagicAbilityPoints, "1 Magic SP deducted on commit");
    }

    private static void GladiatorWandererMulticlassPromoteStrandedTraitRepairAndClassicLevelUp(RuntimeFixture f)
    {
        Prepare(f);
        var savedProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        var savedTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToArray();
        try
        {
            if (DefDatabase<ClassDisciplineDef>.GetNamedSilentFail("TM_DisciplineWanderer") == null)
            {
                DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                {
                    defName = "TM_DisciplineWanderer",
                    label = "wanderer",
                    profileId = "rwom.wanderer",
                    domain = DisciplineDomain.Magic,
                    legacyTrait = TorannMagicDefOf.TM_Wanderer,
                    magicPowerList = "magicPowerW",
                    spells =
                    [
                        new DisciplineSpell { ability = TorannMagicDefOf.TM_WandererCraft, stage = InitiationStage.Foundation },
                        new DisciplineSpell { ability = TorannMagicDefOf.TM_Cantrips, stage = InitiationStage.Foundation }
                    ]
                });
            }
            foreach (var td in new[] { TorannMagicDefOf.TM_Gifted, TorannMagicDefOf.PhysicalProdigy, TorannMagicDefOf.TM_Wanderer, TorannMagicDefOf.TM_Wayfarer, TorannMagicDefOf.Gladiator })
            {
                if (td != null && (td.degreeDatas == null || td.degreeDatas.Count == 0))
                    td.degreeDatas = [new TraitDegreeData { degree = 0, label = td.defName }];
            }
            foreach (string vocTrait in new[] { "TM_VocationMage", "TM_VocationWarrior", "TM_VocationWarriorMage" })
            {
                if (DefDatabase<TraitDef>.GetNamedSilentFail(vocTrait) == null)
                    DefDatabase<TraitDef>.Add(new TraitDef { defName = vocTrait, degreeDatas = [new TraitDegreeData { degree = 0, label = vocTrait }] });
            }

            // 1) Beta Gladiator uses Gemstone of Magic Insight (TM_Gifted) -> clicks PromoteWanderer -> Wanderer shows up in Grimoire!
            var (glad1, magic1, might1) = PawnWithComps(false, true);
            var prog1 = EnrollProgression(glad1, Vocation.Warrior, "rwom.gladiator", DisciplineDomain.Might, InitiationStage.Adept);
            might1.MightData.MightPowersG.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)).learned = true;
            glad1.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Gifted));

            TM_Action.PromoteWanderer(glad1);

            Check.Equal(Vocation.WarriorMage, prog1.State.Vocation, "PromoteWanderer upgrades Beta Gladiator vocation to WarriorMage");
            var wPath1 = Check.NotNull(prog1.State.Find("rwom.wanderer"), "rwom.wanderer added to Gladiator disciplines");
            Check.Equal(DisciplineDomain.Magic, wPath1.Domain, "Wanderer path has Magic domain");
            Check.Equal(true, magic1.IsMagicUser, "Gladiator+Wanderer IsMagicUser is now true");

            var grimoire1 = Build(glad1);
            Check.Equal(true, MagicRows(grimoire1).Any(p => p.abilityDef == TorannMagicDefOf.TM_WandererCraft), "WandererCraft renders in Grimoire");
            Check.Equal(true, MagicRows(grimoire1).Any(p => p.abilityDef == TorannMagicDefOf.TM_Cantrips), "Cantrips renders in Grimoire");
            Check.Equal(true, MightRows(grimoire1).Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)), "Gladiator Sprint still renders in Grimoire");
            Check.Equal(false, MightRows(grimoire1).Any(p => p.abilityDef == TorannMagicDefOf.TM_WayfarerCraft), "WayfarerCraft not leaked into Magic-only Wanderer");

            // 2) Existing save repair: Beta Gladiator ALREADY has stranded TM_Wanderer trait while state is still Vocation.Warrior
            var (glad2, magic2, might2) = PawnWithComps(false, true);
            var prog2 = EnrollProgression(glad2, Vocation.Warrior, "rwom.gladiator", DisciplineDomain.Might, InitiationStage.Foundation);
            might2.MightData.MightPowersG.First(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)).learned = true;
            glad2.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Wanderer));
            Check.Equal(false, magic2.IsMagicUser, "Before repair, stranded TM_Wanderer trait on Beta Gladiator had IsMagicUser == false");

            var grimoire2 = Build(glad2);
            Check.Equal(Vocation.WarriorMage, prog2.State.Vocation, "Opening Grimoire auto-repairs stranded TM_Wanderer trait to WarriorMage");
            Check.NotNull(prog2.State.Find("rwom.wanderer"), "Stranded TM_Wanderer repaired into rwom.wanderer discipline");
            Check.Equal(true, magic2.IsMagicUser, "After repair, IsMagicUser is true");
            Check.Equal(true, MagicRows(grimoire2).Any(p => p.abilityDef == TorannMagicDefOf.TM_WandererCraft), "Repaired save shows WandererCraft in Grimoire");
            Check.Equal(true, MagicRows(grimoire2).Any(p => p.abilityDef == TorannMagicDefOf.TM_Cantrips), "Repaired save shows Cantrips in Grimoire");

            // 3) Classic Mode Gladiator + Wanderer: both show in Grimoire AND Might LevelUp is NOT blocked by TM_Wanderer!
            var (classicGlad, classicMagic, classicMight) = PawnWithComps(false, true);
            classicGlad.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator));
            classicGlad.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Gifted));
            TM_Action.PromoteWanderer(classicGlad);

            Check.Equal(true, classicMagic.IsMagicUser, "Classic Gladiator+Wanderer is magic user");
            Check.Equal(true, classicMight.IsMightUser, "Classic Gladiator+Wanderer remains might user");
            Check.Equal(false, TM_Calc.IsCrossClass(classicGlad, false), "Gladiator+Wanderer owns real Might class so IsCrossClass(false) is false");
            int lvlBefore = classicMight.MightData.MightUserLevel;
            classicMight.LevelUp(true);
            Check.Equal(lvlBefore + 1, classicMight.MightData.MightUserLevel, "Classic Gladiator+Wanderer can still gain Might levels");

            var classicGrimoire = Build(classicGlad);
            Check.Equal(true, MagicRows(classicGrimoire).Any(p => p.abilityDef == TorannMagicDefOf.TM_WandererCraft), "Classic Gladiator+Wanderer shows WandererCraft");
            Check.Equal(true, MightRows(classicGrimoire).Any(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Sprint)), "Classic Gladiator+Wanderer shows Gladiator powers");
        }
        finally
        {
            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in savedProfiles) DefDatabase<ClassDisciplineDef>.Add(d);
            DefDatabase<TraitDef>.Clear();
            foreach (var t in savedTraits) DefDatabase<TraitDef>.Add(t);
        }
    }

    private sealed class SoldierSelfWound : Hediff_Injury
    {
        internal bool TendedFlag;
        public override bool TendableNow(bool ignoreTimer = false) => !TendedFlag;
        public override void Tended(float quality, float maxQuality, int batchPosition = 0) => TendedFlag = true;
    }

    public static bool NeutralTendStat(ref float __result) { __result = 0.6f; return false; }
    public static bool SkipRecord() => false;

    private static void MigratedOldRomLevel200PawnRecoversFull200SpWithoutLearnOrCorpseChildExploit(RuntimeFixture f)
    {
        Prepare(f);

        // 1) Player Report #2: Level 200 migrated Bladedancer with only 148 accounted SP (52 SP lost in old RoM migration)
        var (pawn, _, might) = PawnWithComps(false, true);
        pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Bladedancer));
        EnrollProgression(pawn, Vocation.Warrior, "rwom.bladedancer", DisciplineDomain.Might, InitiationStage.Ascended);
        pawn.stances = new Pawn_StanceTracker(pawn) { curStance = new Stance_Mobile() };

        might.MightData.MightUserLevel = 200;
        might.MightData.MightAbilityPoints = 140;
        might.MightData.MightPowerSkill_global_refresh.First().level = 8; // 8 spent + 140 unspent = 148 total (< 200)

        Check.Equal(60, TM_SkillPointRespec.CalculateRefundablePoints(pawn, magic: false), "8 spent + 52 missing level discrepancy = 60 refundable");
        Check.Equal(true, TM_SkillPointRespec.TryRespec(pawn, magic: false, out int refunded1), "respec recovers full 200 SP");
        Check.Equal(60, refunded1, "60 SP refunded");
        Check.Equal(200, might.MightData.MightAbilityPoints, "Level 200 warrior now has full 200 SP");
        Check.Equal(false, TM_SkillPointRespec.CanRespec(pawn, magic: false, out int after1, out _), "idempotent after reaching 200 SP");
        Check.Equal(0, after1, "0 refundable after baseline restored");

        // 2) Player who ALREADY clicked Respec earlier (sitting at 148 unspent, 0 spent, Level 200) can click Respec (+52) once!
        might.MightData.MightAbilityPoints = 148;
        Check.Equal(true, TM_SkillPointRespec.CanRespec(pawn, magic: false, out int discrepancyOnly, out _), "can recover missing 52 SP even with 0 spent skills");
        Check.Equal(52, discrepancyOnly, "exact +52 SP discrepancy detected");
        Check.Equal(true, TM_SkillPointRespec.TryRespec(pawn, magic: false, out int refunded2), "discrepancy recovery succeeds");
        Check.Equal(52, refunded2, "+52 SP recovered");
        Check.Equal(200, might.MightData.MightAbilityPoints, "restored to 200 SP");
        Check.Equal(false, TM_SkillPointRespec.CanRespec(pawn, magic: false, out _, out _), "cannot repeat once at 200 SP");

        // 3) Anti-exploit: Mage spends learnCost on an Adept spell -> Respec must NOT refund retained learnCost!
        var (mage, magic, _) = PawnWithComps(true, false);
        EnrollProgression(mage, Vocation.Mage, "rwom.fire", DisciplineDomain.Magic, InitiationStage.Adept);
        mage.stances = new Pawn_StanceTracker(mage) { curStance = new Stance_Mobile() };
        var fireclaw = magic.MagicData.MagicPowersIF.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_Fireclaw));
        fireclaw.learned = true;
        int learnCost = Math.Max(1, fireclaw.learnCost);
        fireclaw.learnCost = learnCost;
        fireclaw.requiresScroll = false;
        magic.MagicData.MagicUserLevel = 10;
        magic.MagicData.MagicAbilityPoints = 10 - learnCost;

        Check.Equal(0, TM_SkillPointRespec.CalculateRefundablePoints(mage, magic: true), "retained Adept learnCost is not exploitable via Respec");
        Check.Equal(false, TM_SkillPointRespec.CanRespec(mage, magic: true, out _, out _), "Learn -> Respec exploit blocked");

        // 4) Anti-exploit: CorpseChild permanent foundation rank (2 * 5 = 10 SP) is respected
        var (ccPawn, _, ccMight) = PawnWithComps(false, true);
        var ccComp = EnrollProgression(ccPawn, Vocation.Warrior, "rwom.wanderer", DisciplineDomain.Might, InitiationStage.Adept);
        ccPawn.stances = new Pawn_StanceTracker(ccPawn) { curStance = new Stance_Mobile() };
        var ccPath = ccComp.State.Find("rwom.wanderer")!;
        Set(ccPath, "corpseChild", true);
        Set(ccPath, "CorpseChildRank", 2);
        ccMight.MightData.MightUserLevel = 20;
        ccMight.MightData.MightAbilityPoints = 10;
        Check.Equal(0, TM_SkillPointRespec.CalculateRefundablePoints(ccPawn, magic: false), "CorpseChild permanent 10 SP investment not refunded");
    }

    private static void GrimoireGuidePopulatesEmpathAndAllMightClassAbilityRostersAndLinks(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        var oldLang = LanguageDatabase.activeLanguage;
        var oldDefaultLang = LanguageDatabase.defaultLanguage;
        try
        {
            LoadBaseDefinitions(f);
            // Load real ClassDisciplineDefs + CustomClasses XMLs if not already loaded in minimal fixture
            string discDir = Path.Combine(f.Repository, "v1.7", "Defs", "CustomDefs");
            var savedProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToList();
            try
            {
                if (DefDatabase<ClassDisciplineDef>.GetNamedSilentFail("TM_PathEmpath") == null)
                {
                    DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                    {
                        defName = "TM_PathEmpath",
                        label = "empath",
                        profileId = "rwom.empath",
                        domain = DisciplineDomain.Magic,
                        legacyTrait = TorannMagicDefOf.TM_Empath,
                        magicPowerList = "magicPowerCustom",
                        spells =
                        [
                            new DisciplineSpell { ability = TorannMagicDefOf.TM_Empathy, stage = InitiationStage.Foundation },
                            new DisciplineSpell { ability = TorannMagicDefOf.TM_MindKiller, stage = InitiationStage.Foundation },
                            new DisciplineSpell { ability = TorannMagicDefOf.TM_SuppressiveAura, stage = InitiationStage.Adept },
                            new DisciplineSpell { ability = TorannMagicDefOf.TM_HarvestPassion, stage = InitiationStage.Master },
                            new DisciplineSpell { ability = TorannMagicDefOf.TM_Symbiosis, stage = InitiationStage.Ascended }
                        ]
                    });
                }
                foreach (var (defName, pid) in new[]
                {
                    ("TM_DisciplineGladiator", "rwom.gladiator"),
                    ("TM_DisciplineSniper", "rwom.sniper"),
                    ("TM_DisciplineBladedancer", "rwom.bladedancer"),
                    ("TM_DisciplineSuperSoldier", "rwom.supersoldier"),
                    ("TM_DisciplineApothecary", "rwom.apothecary")
                })
                {
                    if (DefDatabase<ClassDisciplineDef>.GetNamedSilentFail(defName) == null)
                    {
                        DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                        {
                            defName = defName,
                            label = pid.Substring(5),
                            profileId = pid,
                            domain = DisciplineDomain.Might
                        });
                    }
                }

                Current.Game = null;
                var dummyLang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
                dummyLang.folderName = "English";
                Set(dummyLang, "dataIsLoaded", true);
                Set(dummyLang, "workerInt", new LanguageWorker_English());
                dummyLang.keyedReplacements = new Dictionary<string, LoadedLanguage.KeyedReplacement>();
                LanguageDatabase.activeLanguage = LanguageDatabase.defaultLanguage = dummyLang;

                var tmAsm = typeof(CompAbilityUserMagic).Assembly;
                var builder = tmAsm.GetType("TorannMagic.GrimoireWikiBuilder", throwOnError: true)!;
                var classes = ((System.Collections.IEnumerable)builder.GetMethod("BuildClasses", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [null])!).Cast<object>().ToList();
                var spells = ((System.Collections.IEnumerable)builder.GetMethod("BuildSpells", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [null])!).Cast<object>().ToList();
                var martial = ((System.Collections.IEnumerable)builder.GetMethod("BuildMartial", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [null])!).Cast<object>().ToList();

                var spellIds = new HashSet<string>(spells.Select(e => (string)e.GetType().GetField("Id")!.GetValue(e)!), StringComparer.OrdinalIgnoreCase);
                var martialIds = new HashSet<string>(martial.Select(e => (string)e.GetType().GetField("Id")!.GetValue(e)!), StringComparer.OrdinalIgnoreCase);

                object FindClass(string id) => Check.NotNull(
                    classes.FirstOrDefault(c => (string?)c.GetType().GetField("Id")!.GetValue(c) == id),
                    "Wiki class exists: " + id);

                // 1) Empath has full spell roster and every link resolves to a real spell:* article
                var empath = FindClass("class:rwom.empath");
                var empathAbilities = ((System.Collections.IEnumerable)empath.GetType().GetField("ClassAbilities")!.GetValue(empath)!).Cast<object>().ToList();
                Check.Equal(true, empathAbilities.Count >= 5, "Empath exposes >= 5 class abilities in Grimoire Guide");
                var empathLinks = ((System.Collections.IEnumerable)empath.GetType().GetField("Links")!.GetValue(empath)!).Cast<object>().ToList();
                foreach (var lnk in empathLinks)
                {
                    string targetId = (string)lnk.GetType().GetField("TargetId")!.GetValue(lnk)!;
                    Check.Equal(true, spellIds.Contains(targetId), "Empath spell link resolves in Spells catalog: " + targetId);
                }

                // 2) Built-in Might classes (which have null <spells> in XML) now expose full stage-mapped martial rosters and links
                foreach (string mightId in new[] { "class:rwom.gladiator", "class:rwom.sniper", "class:rwom.bladedancer", "class:rwom.supersoldier", "class:rwom.apothecary" })
                {
                    var mCls = FindClass(mightId);
                    var mAbs = ((System.Collections.IEnumerable)mCls.GetType().GetField("ClassAbilities")!.GetValue(mCls)!).Cast<object>().ToList();
                    Check.Equal(true, mAbs.Count >= 4, $"{mightId} exposes >= 4 martial abilities in Grimoire Guide");
                    var mLinks = ((System.Collections.IEnumerable)mCls.GetType().GetField("Links")!.GetValue(mCls)!).Cast<object>().ToList();
                    foreach (var lnk in mLinks)
                    {
                        string targetId = (string)lnk.GetType().GetField("TargetId")!.GetValue(lnk)!;
                        Check.Equal(true, martialIds.Contains(targetId), $"{mightId} martial link resolves in Martial catalog: {targetId}");
                    }
                }
            }
            finally
            {
                DefDatabase<ClassDisciplineDef>.Clear();
                foreach (var p in savedProfiles) DefDatabase<ClassDisciplineDef>.Add(p);
            }
        }
        finally
        {
            LanguageDatabase.activeLanguage = oldLang;
            LanguageDatabase.defaultLanguage = oldDefaultLang;
            Current.Game = oldGame;
        }
    }

    private static void SuperSoldierHerbalSelfTendDraftedTendAndFieldDressingAdvanceProgression(RuntimeFixture f)
    {
        Prepare(f);
        using var defs = SuperSoldierCareerTests.Setup(f);

        var oldGame = Current.Game;
        var oldIndustrial = ThingDefOf.MedicineIndustrial;
        try
        {
            var playerFac = new Faction { def = new FactionDef { isPlayer = true } };
            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo();
            Set(map.info, "sizeInt", new IntVec3(30, 1, 30));
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            if (DefDatabase<DesignationDef>.GetNamedSilentFail("SoldierHerbalTestDesignation") == null)
                DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "SoldierHerbalTestDesignation" });
            map.designationManager = new DesignationManager(map);
            map.listerMergeables = new ListerMergeables(map);
            map.reservationManager = new ReservationManager(map);
            map.physicalInteractionReservationManager = new PhysicalInteractionReservationManager();
            map.events = new MapEvents(map);
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(game, "maps", new List<Map> { map });
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Set(game, "questManager", new QuestManager());
            Current.Game = game;
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(RecordDefOf));

            var (soldier, _, _) = PawnWithComps(false, true);
            soldier.def.category = ThingCategory.Pawn;
            soldier.def.size = new IntVec2(1, 1);
            soldier.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "SoldierTestCore", hitPoints = 40 } } };
            soldier.kindDef = new PawnKindDef { race = soldier.def };
            soldier.guest = new Pawn_GuestTracker(soldier);
            soldier.mindState = new Pawn_MindState(soldier);
            soldier.inventory = new Pawn_InventoryTracker(soldier);
            soldier.thingIDNumber = 77101;
            Set(soldier, "factionInt", playerFac);
            Set(soldier, "mapIndexOrState", (sbyte)0);
            Set(soldier, "positionInt", new IntVec3(12, 0, 12));

            var comp = EnrollProgression(soldier, Vocation.Warrior, "rwom.supersoldier", DisciplineDomain.Might, InitiationStage.Foundation);
            var path = comp.State.Find("rwom.supersoldier")!;
            Set(path, "MartialAlternate", true);

            var lib = Assembly.Load("0Harmony");
            var ht = lib.GetType("HarmonyLib.Harmony")!;
            string hid = "rwom.test.ss.herbal." + Guid.NewGuid();
            var harmony = Activator.CreateInstance(ht, hid)!;
            void Prefix(MethodInfo method, string helperName)
            {
                var hook = Activator.CreateInstance(lib.GetType("HarmonyLib.HarmonyMethod")!, typeof(SkillPointRespecAndNoviceRestoreTests).GetMethod(helperName)!)!;
                ht.GetMethod("Patch")!.Invoke(harmony, [method, hook, null, null, null]);
            }
            try
            {

            var medTrialType = typeof(Verb_SuperSoldierFieldDressing).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierMedicalTrial")!;
            var proc = ht.GetMethod("CreateClassProcessor")!.Invoke(harmony, [medTrialType])!;
            proc.GetType().GetMethod("Patch")!.Invoke(proc, null);

            Prefix(typeof(StatExtension).GetMethods().Single(m => m.Name == "GetStatValue" && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(Thing)), nameof(NeutralTendStat));
            Prefix(typeof(StatExtension).GetMethods().Single(m => m.Name == "GetStatValueAbstract" && m.GetParameters()[0].ParameterType == typeof(BuildableDef) && m.GetParameters().Length == 3), nameof(NeutralTendStat));
            Prefix(typeof(TendUtility).GetMethods().Single(m => m.Name == "CalculateBaseTendQuality" && m.GetParameters().Length == 3), nameof(NeutralTendStat));
            Prefix(typeof(Pawn_RecordsTracker).GetMethod("Increment")!, nameof(SkipRecord));

            var herbalDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            herbalDef.defName = "MedicineHerbal";
            herbalDef.category = ThingCategory.Item;
            herbalDef.stackLimit = 20;
            herbalDef.thingClass = typeof(Medicine);
            herbalDef.comps = [];
            herbalDef.destroyable = true;
            herbalDef.drawerType = DrawerType.RealtimeOnly;
            ThingDefOf.MedicineIndustrial = herbalDef;

            var herbal = new Medicine { def = herbalDef, stackCount = 5, thingIDNumber = 88012 };
            Set(soldier, "mapIndexOrState", (sbyte)-1);
            Check.Equal(true, soldier.inventory.innerContainer.TryAdd(herbal), "add herbal medicine to soldier inventory");
            Set(soldier, "mapIndexOrState", (sbyte)0);

            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFac);
            Set(world.factionManager, "ofPlayer", playerFac);
            Set(game, "worldInt", world);
            soldier.records = (Pawn_RecordsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_RecordsTracker));
            soldier.jobs = new Pawn_JobTracker(soldier); // curDriver is NULL (simulating drafted / modded tend driver!)

            // 1) Self-Tend with MedicineHerbal (doctor == patient, curDriver == null, loadID == 0 fallback)
            var selfWound = new SoldierSelfWound
            {
                pawn = soldier,
                def = new HediffDef { defName = "Gunshot", tendable = true, isBad = true },
                loadID = 0
            };
            Set(selfWound, "severityInt", 4f);
            soldier.health.hediffSet.hediffs.Add(selfWound);

            TendUtility.DoTend(soldier, soldier, herbal);
            Check.Equal(true, selfWound.TendedFlag, "herbal self-tend completed");

            const BindingFlags nf = BindingFlags.NonPublic | BindingFlags.Instance;
            var training = Check.NotNull(path.GetType().GetField("MartialData", nf)!.GetValue(path), "SuperSoldierTraining created on herbal self-tend");
            var woundsList = (List<int>)training.GetType().GetField("Wounds", nf)!.GetValue(training)!;
            Check.Equal(1, woundsList.Count, "herbal self-tend without JobDriver_TendPatient credits 1 wound progress point");

            // 2) Field Dressing ability with MedicineHerbal in inventory ALSO credits 1 wound progress point
            var dressWound = new SoldierSelfWound
            {
                pawn = soldier,
                def = new HediffDef { defName = "Shrapnel", tendable = true, isBad = true },
                loadID = 54321
            };
            Set(dressWound, "severityInt", 3f);
            soldier.health.hediffSet.hediffs.Add(dressWound);

            bool dressed = (bool)typeof(Verb_SuperSoldierFieldDressing).GetMethod("Dress", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [soldier])!;
            Check.Equal(true, dressed, "Field Dressing with herbal medicine succeeded");
            Check.Equal(2, woundsList.Count, "Field Dressing with herbal medicine credits 2nd wound progress point");
            Check.Equal(true, woundsList.Contains(54321), "exact wound loadID recorded");
        }
            finally
            {
                ht.GetMethod("UnpatchAll")!.Invoke(harmony, [hid]);
            }
        }
        finally
        {
            ThingDefOf.MedicineIndustrial = oldIndustrial;
            Current.Game = oldGame;
        }
    }
}
