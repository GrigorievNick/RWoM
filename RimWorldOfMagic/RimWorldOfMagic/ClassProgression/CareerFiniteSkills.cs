using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class CareerFiniteSkills
    {
        // Career choices, including retained spirit choices, belong to the original pawn.
        // In particular, an observed or copied runtime button never proves ownership.
        internal static bool Owns(Pawn pawn, string abilityId)
        {
            return abilityId switch
            {
                ApothecaryMartialPath.Toxin => ApothecaryMartialPath.Path(pawn)?.Stage >= InitiationStage.Adept,
                ApothecaryMartialPath.Kit => ApothecaryMartialPath.Path(pawn) is
                    { Stage: InitiationStage.Ascended, MartialData: ApothecaryProgress { GoldenHour: true } },
                "TM_BladePassage" => BladeCareer.Path(pawn) != null,
                "TM_BladeSevenSteps" => BladeAscension.HasForm(pawn),
                CommanderMartialPath.Crew => CommanderMartialPath.Path(pawn) != null,
                CommanderMartialPath.Rally => CommanderMartialPath.Path(pawn)?.Stage >= InitiationStage.Master,
                CommanderMartialPath.Evac or CommanderMartialPath.Aid => CommanderMartialPath.Path(pawn) is
                    { Stage: InitiationStage.Ascended, MartialData: CommanderData { Operation: true } },
                FacelessMartialPath.Echo => FacelessMartialPath.Path(pawn) != null,
                "TM_GladiatorManeuver" => JobDriver_GladiatorDefense.Path(pawn)?.GladiatorManeuver == true,
                "TM_GladiatorSweep" => JobDriver_GladiatorDefense.Path(pawn)?.Attack == GladiatorAttack.Sweep,
                MonkMartialPath.SealName => MonkMartialPath.Path(pawn) != null,
                MonkMartialPath.MeridianName => MonkMartialPath.Path(pawn) is
                    { Stage: InitiationStage.Ascended, MartialData: MonkDisciplineData { Meridian: true } },
                PsionicMartialPath.Crucible => PsionicMartialPath.Path(pawn) is
                    { Stage: InitiationStage.Ascended, MartialData: PsionicProgress { Crucible: true } },
                "TM_RangerBreakthrough" => RangerAscension.HasHunt(pawn),
                "TM_RangerSafeTrail" => RangerMastery.HasTrail(pawn),
                "TM_SniperArmorFracture" => SniperSurvey.HasCombatShot(SniperSurvey.Path(pawn)),
                "TM_SniperAimedShot" => SniperSurvey.Path(pawn)?.ShotChoice == SniperShotChoice.Aimed,
                "TM_SniperSingleOpening" => SniperAscension.HasOpening(pawn),
                SuperSoldierMartialPath.Dressing => SuperSoldierMartialPath.Path(pawn) is DisciplineProgress p &&
                    (p.MartialAlternate || p.Stage >= InitiationStage.Adept),
                CombatClassModernization.SoldierPistolVolleyId => CombatClassModernization.HasSoldierPistolVolley(pawn),
                CombatClassModernization.SoldierDoctrineId => CombatClassModernization.HasSoldierDoctrine(pawn),
                CombatClassModernization.ShadowUmbralEclipseId => CombatClassModernization.HasShadowUmbralEclipse(pawn),
                CombatClassModernization.DeathKnightVanguardId => DeathKnightMartialPath.Path(pawn) is
                    { Stage: InitiationStage.Ascended, MartialData: DeathKnightDisciplineData { Oath: true } },
                _ => false
            };
        }

        internal static int Duration(Pawn owner, string abilityId, int ticks) =>
            Mathf.RoundToInt(ticks * FiniteSkillEffects.Factor(owner, abilityId, 0, .05f));

        internal static float LaunchCost(Pawn owner, string abilityId) =>
            .60f * FiniteSkillEffects.CastCost(owner, abilityId);

        internal static int OperationRange(Pawn owner) =>
            14 + CoordinationBonus(owner, CommanderMartialPath.Evac);

        internal static int CoordinationBonus(Pawn owner, string abilityId) =>
            (FiniteSkillTrees.Rank(owner, abilityId, 1) + 1) / 2;
    }
}
