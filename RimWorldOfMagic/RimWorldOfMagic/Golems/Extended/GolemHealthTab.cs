using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Health tab on a golem workstation while the golem sleeps inside (awake golems have their own Health tab); read-only
    public class ITab_DormantGolemHealth : ITab
    {
        public ITab_DormantGolemHealth()
        {
            size = new Vector2(630f, 430f);
            labelKey = "TabHealth";
        }

        private Pawn Golem => (SelThing as Building_TMGolemBase)?.GolemPawn;

        public override bool IsVisible
        {
            get
            {
                try { return Golem != null; }
                catch { return false; }
            }
        }

        protected override void FillTab()
        {
            try
            {
                Pawn g = Golem;
                if (g?.health == null) return;
                HealthCardUtility.DrawPawnHealthCard(new Rect(Vector2.zero, size), g, false, false, g);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("dormant-golem-health-tab", "Dormant golem Health tab failed; tab is blank.", e);
            }
        }
    }
}
