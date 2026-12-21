using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    // Matching starting pawns wear (apparel) or wield (weapon) the given item.
    // Conflicting apparel or the current primary weapon is removed; any failure only skips the item.
    public class ScenPart_StartingGear : ScenPart_PawnModifier
    {
        public ThingDef thingDef;
        public ThingDef stuff;

        // Pawns are regenerated on every reroll: log a broken item once per def.
        private static readonly HashSet<string> LoggedErrors = new HashSet<string>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref thingDef, "thingDef");
            Scribe_Defs.Look(ref stuff, "stuff");
        }

        private string ItemLabel => thingDef == null ? "?" : GenLabel.ThingLabel(thingDef, ValidStuff());

        private ThingDef ValidStuff()
        {
            if (thingDef == null || !thingDef.MadeFromStuff)
            {
                return null;
            }
            if (stuff?.stuffProps != null && thingDef.stuffCategories != null &&
                stuff.stuffProps.categories.Exists(c => thingDef.stuffCategories.Contains(c)))
            {
                return stuff;
            }
            return GenStuff.DefaultStuffFor(thingDef);
        }

        public override void DoEditInterface(Listing_ScenEdit listing)
        {
            Rect rect = listing.GetScenPartRect(this, RowHeight * 2f);
            Widgets.Label(rect.TopHalf(), ItemLabel);
            DoPawnModifierEditInterface(rect.BottomHalf());
        }

        public override string Summary(Scenario scen)
        {
            return "TM_StartingGearSummary".Translate(ItemLabel);
        }

        public override bool HasNullDefs()
        {
            return base.HasNullDefs() || thingDef == null;
        }

        protected override void ModifyPawnPostGenerate(Pawn pawn, bool redressed)
        {
            if (pawn == null || thingDef == null)
            {
                return;
            }
            try
            {
                Thing thing = ThingMaker.MakeThing(thingDef, ValidStuff());
                thing.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Outsider);

                if (thing is Apparel apparel && pawn.apparel != null)
                {
                    if (!ApparelUtility.HasPartsToWear(pawn, thingDef))
                    {
                        thing.Destroy();
                        return;
                    }
                    foreach (Apparel worn in new List<Apparel>(pawn.apparel.WornApparel))
                    {
                        if (!ApparelUtility.CanWearTogether(thingDef, worn.def, pawn.RaceProps.body))
                        {
                            pawn.apparel.Remove(worn);
                            worn.Destroy();
                        }
                    }
                    pawn.apparel.Wear(apparel, dropReplacedApparel: false);
                }
                else if (thing is ThingWithComps weapon && thingDef.IsWeapon && pawn.equipment != null)
                {
                    ThingWithComps old = pawn.equipment.Primary;
                    if (old != null)
                    {
                        pawn.equipment.Remove(old);
                        old.Destroy();
                    }
                    pawn.equipment.AddEquipment(weapon);
                }
                else
                {
                    thing.Destroy();
                }
            }
            catch (Exception e)
            {
                if (LoggedErrors.Add(thingDef.defName))
                {
                    TM_Log.Error("Scenario", "Starting gear " + thingDef.defName + " could not be given; the pawn starts without it.", e);
                }
            }
        }
    }
}
