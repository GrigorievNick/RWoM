using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public class PlaceWorker_ShowMagicCircleLayout : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null || def == null) return;

            IntVec3 interactionCell = ThingUtility.InteractionCellWhenAt(def, center, rot, map);
            var reagentCells = new List<IntVec3>();
            int radialCount = GenRadial.NumCellsInRadius(4f);
            for (int i = 0; i < radialCount; i++)
            {
                IntVec3 c = interactionCell + GenRadial.RadialPattern[i];
                if (c.InBounds(map) && (c - interactionCell).LengthHorizontal < 4f)
                    reagentCells.Add(c);
            }
            if (reagentCells.Count > 0)
            {
                GenDraw.DrawFieldEdges(reagentCells, new Color(0.35f, 0.80f, 0.95f, 0.85f));
            }

            // Highlight mage ritual standing positions around circle center
            var standCells = new List<IntVec3>();
            if (interactionCell.InBounds(map))
                standCells.Add(interactionCell);

            bool isLarge = def.defName == "TableMagicCircle" || def.size.x >= 5;
            if (isLarge)
            {
                IntVec3[] offsets =
                {
                    new IntVec3(-2, 0, -1),
                    new IntVec3(2, 0, -1),
                    new IntVec3(-2, 0, 1),
                    new IntVec3(2, 0, 1),
                    new IntVec3(0, 0, -2)
                };
                for (int i = 0; i < offsets.Length; i++)
                {
                    IntVec3 sc = center + offsets[i].RotatedBy(rot);
                    if (sc.InBounds(map) && !standCells.Contains(sc))
                        standCells.Add(sc);
                }
            }
            else
            {
                IntVec3 secondary = center + new IntVec3(0, 0, -2).RotatedBy(rot);
                if (secondary.InBounds(map) && !standCells.Contains(secondary))
                    standCells.Add(secondary);
            }

            if (standCells.Count > 0)
            {
                GenDraw.DrawFieldEdges(standCells, new Color(0.95f, 0.78f, 0.30f, 0.95f));
            }
        }
    }
}
