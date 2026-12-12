using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI.Group;

namespace TorannMagic
{
    public class GenStep_ArcaneBanditSquad : GenStep
    {
        public FloatRange pointsRange = new FloatRange(350f, 600f);

        public override int SeedPart
        {
            get;
        }

        public override void Generate(Map map, GenStepParams parms)
        {
            IntVec3 intVec;
            if (RCellFinder.TryFindRandomCellNearTheCenterOfTheMapWith((IntVec3 x) => GenGrid.Standable(x, map) && !GridsUtility.Fogged(x, map) && GridsUtility.GetRoom(x, map)?.CellCount >= 4, map, out intVec))
            {
                float num = this.pointsRange.RandomInRange;
                Faction faction = map.ParentFaction ?? Find.FactionManager?.RandomEnemyFaction(allowNonHumanlike: false);
                List<Pawn> list = new List<Pawn>();

                var eligibleKinds = faction?.def?.pawnGroupMakers?
                    .Where(g => g?.kindDef == PawnGroupKindDefOf.Combat && g.options != null)
                    .SelectMany(g => g.options)
                    .Select(o => o?.kind)
                    .Where(k => k?.RaceProps?.Humanlike == true && k.combatPower > 10f && !k.factionLeader)
                    .Distinct()
                    .ToList();

                if (eligibleKinds == null || eligibleKinds.Count == 0)
                {
                    eligibleKinds = DefDatabase<PawnKindDef>.AllDefsListForReading
                        .Where(k => k?.RaceProps?.Humanlike == true && k.isFighter && k.combatPower >= 25f && k.combatPower <= 250f && !k.factionLeader)
                        .ToList();
                }

                for (int i = 0; i < 50 && eligibleKinds.Count > 0; i++)
                {
                    if (!eligibleKinds.TryRandomElementByWeight(kind => 1f / System.Math.Max(10f, kind.combatPower), out PawnKindDef pawnKindDef) || pawnKindDef == null)
                        break;
                    Pawn generated = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                        pawnKindDef, faction, tile: map.Tile, forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
                    if (generated != null)
                        list.Add(generated);
                    num -= pawnKindDef.combatPower;
                    if (num <= 0f)
                        break;
                }
                if (list.Count == 0) return;
                IntVec3 intVec2 = default(IntVec3);
                for (int j = 0; j < list.Count; j++)
                {
                    IntVec3 intVec3 = CellFinder.RandomSpawnCellForPawnNear(intVec, map, 10);
                    intVec2 = intVec3;
                    GenSpawn.Spawn(list[j], intVec3, map, Rot4.Random, WipeMode.Vanish, false);
                }
                LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(intVec2), map, list);
            }
        }
    }
}
