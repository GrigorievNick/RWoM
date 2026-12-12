using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public class Verb_CallAnimals : Verb_SpiritTargetable
    {
        protected override bool TryCastShot()
        {
            ApplyHostedEffect();
            burstShotsLeft = 0;
            return false;
        }

        protected override bool ApplyHostedEffect()
        {
            Pawn body = CasterPawn;
            Map map = body?.Map;
            Pawn owner = SpiritRebirthCasting.SkillOwner(body, Ability);
            CompAbilityUserMagic magic = owner?.GetCompAbilityUserMagic();
            if (body == null || map == null || !body.Spawned || body.Downed || magic?.MagicData == null)
            {
                return false;
            }

            int pwrVal = Mathf.Clamp(TM_Calc.GetSkillPowerLevel(owner, TorannMagicDefOf.TM_CallAnimalsSkill), 0, 3);
            if (ModOptions.Settings.Instance?.AIHardMode == true && !body.IsColonist)
            {
                pwrVal = 3;
            }

            float pwrFactor = 1f + (0.10f * pwrVal);
            float arcane = Mathf.Max(0.5f, magic.arcaneDmg);
            int targetCount = Mathf.Clamp(Mathf.RoundToInt((3f + 0.5f * pwrVal) * pwrFactor * arcane), 2, 8);
            float maxCombatPower = 135f * pwrFactor * arcane;

            List<PawnKindDef> pool = SelectWildAnimalPool(map, maxCombatPower);
            if (pool.Count == 0)
            {
                return false;
            }

            int spawned = 0;
            for (int i = 0; i < targetCount; i++)
            {
                if (!TryFindCallSpawnCell(body.Position, map, out IntVec3 cell))
                {
                    break;
                }

                PawnKindDef kind = pool.RandomElementByWeight(k => Mathf.Max(0.05f, 120f / Mathf.Max(20f, k.combatPower)));
                Pawn animal = PawnGenerator.GeneratePawn(kind, null);
                if (animal == null)
                {
                    continue;
                }

                GenSpawn.Spawn(animal, cell, map, WipeMode.Vanish);
                TM_MoteMaker.ThrowRegenMote(animal.DrawPos, map, 1.1f);
                FleckMaker.ThrowDustPuffThick(animal.DrawPos, map, 1.3f, new Color(0.65f, 0.85f, 0.55f));
                spawned++;
            }

            if (spawned <= 0)
            {
                return false;
            }

            TM_MoteMaker.ThrowRegenMote(body.DrawPos, map, 1.8f);
            FleckMaker.ThrowLightningGlow(body.DrawPos, map, 1.4f);
            return true;
        }

        private static List<PawnKindDef> SelectWildAnimalPool(Map map, float maxCombatPower)
        {
            bool ValidKind(PawnKindDef k) =>
                k?.RaceProps != null &&
                k.RaceProps.Animal &&
                k.RaceProps.IsFlesh &&
                !k.RaceProps.Dryad &&
                !k.defName.StartsWith("TM_", StringComparison.Ordinal);

            IEnumerable<PawnKindDef> biomeKinds = map.Biome?.AllWildAnimals ?? Enumerable.Empty<PawnKindDef>();
            List<PawnKindDef> list = biomeKinds
                .Where(k => ValidKind(k) && k.combatPower <= maxCombatPower &&
                    (map.mapTemperature == null || map.mapTemperature.SeasonAcceptableFor(k.race)))
                .Distinct()
                .ToList();
            if (list.Count > 0)
            {
                return list;
            }

            list = biomeKinds
                .Where(k => ValidKind(k) && k.combatPower <= maxCombatPower)
                .Distinct()
                .ToList();
            if (list.Count > 0)
            {
                return list;
            }

            list = DefDatabase<PawnKindDef>.AllDefsListForReading
                .Where(k => ValidKind(k) && k.combatPower > 10f && k.combatPower <= maxCombatPower)
                .ToList();
            if (list.Count > 0)
            {
                return list;
            }

            return DefDatabase<PawnKindDef>.AllDefsListForReading
                .Where(k => k?.RaceProps != null && k.RaceProps.Animal && !k.RaceProps.Dryad)
                .ToList();
        }

        private static bool TryFindCallSpawnCell(IntVec3 center, Map map, out IntVec3 result)
        {
            if (CellFinder.TryFindRandomCellNear(
                center,
                map,
                6,
                c => c.InBounds(map) && c.Standable(map) && !c.Fogged(map) && c.GetFirstPawn(map) == null,
                out result))
            {
                return true;
            }

            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, 7f, false))
            {
                if (cell.InBounds(map) && cell.Standable(map) && !cell.Fogged(map))
                {
                    result = cell;
                    return true;
                }
            }

            result = center;
            return center.InBounds(map) && center.Walkable(map);
        }
    }
}
