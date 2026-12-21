using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.Brands
{
    // Dispels a brand once its pawn and brander have been apart (not on one map, in one caravan
    // or in one transporter) for an in-game hour. A dormant golem held in its workstation counts as on that map.
    public class BrandAutoDispel : GameComponent
    {
        public const int CheckTicks = 250;
        public const int ApartTicks = 2500;

        private Dictionary<string, int> apartSince = new Dictionary<string, int>();

        public BrandAutoDispel(Game game)
        {
        }

        private static string Key(Pawn brander, Pawn target, HediffDef def) => brander.ThingID + "|" + target.ThingID + "|" + def.defName;

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % CheckTicks != 0)
            {
                return;
            }
            try
            {
                var seen = new HashSet<string>();
                foreach (Pawn brander in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists.ToList())
                {
                    if (!BrandOps.HasBrands(brander))
                    {
                        continue;
                    }
                    foreach (BrandRow r in BrandOps.Rows(brander.GetCompAbilityUserMagic()))
                    {
                        if (r.target.Dead || r.target.Destroyed || BrandOps.Together(brander, r.target))
                        {
                            continue;
                        }
                        string key = Key(brander, r.target, r.def);
                        if (!apartSince.TryGetValue(key, out int since))
                        {
                            apartSince[key] = now;
                            seen.Add(key);
                            continue;
                        }
                        if (now - since < ApartTicks)
                        {
                            seen.Add(key);
                            continue;
                        }
                        try
                        {
                            BrandOps.Dispel(brander, r.target, r.def, false);
                            Messages.Message("TM_BrandAutoDispelApart".Translate(BrandOps.BrandLabel(r.def), r.target.LabelShort, brander.LabelShort),
                                new LookTargets(brander), MessageTypeDefOf.NeutralEvent, false);
                        }
                        catch (Exception e)
                        {
                            BrandOps.ErrorOnce("brand-autodispel-" + key, "Auto-dispel of a brand failed; skipped.", e);
                        }
                    }
                }
                // forget timers of links that are together again or gone
                foreach (string k in apartSince.Keys.ToList())
                {
                    if (!seen.Contains(k))
                    {
                        apartSince.Remove(k);
                    }
                }
            }
            catch (Exception e)
            {
                BrandOps.ErrorOnce("brand-autodispel-tick", "Brand auto-dispel check failed; skipped.", e);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref apartSince, "tmBrandApartSince", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && apartSince == null)
            {
                apartSince = new Dictionary<string, int>();
            }
        }
    }
}
