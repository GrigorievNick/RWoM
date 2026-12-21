using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    // Warrior opinion precepts (Martial Creed counterpart of the mage opinion issue).
    // Stage layout of TM_WarriorsInColony_* thoughts: 0 = many warriors (6+),
    // 1 = several (3-5), 2 = a few (1-2), 3 = none.
    public class ThoughtWorker_Precept_WarriorsInColony : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (!p.IsColonist || p.IsPrisoner || p.IsSlave || p.IsQuestLodger()) return false;
            int count = TM_Calc.GetFightersInFactionCount(p.Faction, false);
            if (count >= 6) return ThoughtState.ActiveAtStage(0);
            if (count >= 3) return ThoughtState.ActiveAtStage(1);
            if (count >= 1) return ThoughtState.ActiveAtStage(2);
            return ThoughtState.ActiveAtStage(3);
        }
    }

    // Disdain variant only reacts when warriors are present (no "absence" stage).
    public class ThoughtWorker_Precept_WarriorsInColony_Disdained : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (!p.IsColonist || p.IsPrisoner || p.IsSlave || p.IsQuestLodger()) return false;
            if (TM_Calc.IsMightUser(p)) return false;
            int count = TM_Calc.GetFightersInFactionCount(p.Faction, false);
            if (count >= 6) return ThoughtState.ActiveAtStage(0);
            if (count >= 3) return ThoughtState.ActiveAtStage(1);
            if (count >= 1) return ThoughtState.ActiveAtStage(2);
            return false;
        }
    }

    // Stage 0 = other pawn is a warrior, 1 = both are warriors (kinship), 2 = I am a warrior and they are not.
    public class ThoughtWorker_Precept_IsWarrior_Social : ThoughtWorker_Precept_Social
    {
        protected override ThoughtState ShouldHaveThought(Pawn pawn, Pawn otherPawn)
        {
            bool otherWarrior = TM_Calc.IsMightUser(otherPawn);
            bool selfWarrior = TM_Calc.IsMightUser(pawn);
            if (otherWarrior) return ThoughtState.ActiveAtStage(selfWarrior ? 1 : 0);
            if (selfWarrior && def.stages.Count > 2) return ThoughtState.ActiveAtStage(2);
            return false;
        }
    }
}
