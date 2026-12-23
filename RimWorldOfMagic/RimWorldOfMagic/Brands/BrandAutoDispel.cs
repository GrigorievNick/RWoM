using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Brands
{
    // Dispels a brand once its pawn and brander have been apart (not on one map, in one caravan
    // or in one transporter) for an in-game hour (mod setting). A dormant golem held in its workstation counts as on that map.
    public class BrandAutoDispel : GameComponent
    {
        public const int CheckTicks = 250;
        // mod setting, in hours (default 1 h = 2500 ticks)
        public static int ApartTicks => Mathf.Max(CheckTicks, Mathf.RoundToInt(ModOptions.ExtendedSettings.Get.brandAutoDispelHours * 2500f));

        private Dictionary<string, int> apartSince = new Dictionary<string, int>();
        private readonly HashSet<string> seenScratch = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> removeScratch = new List<string>();
        private readonly List<Pawn> colonistsScratch = new List<Pawn>();

        public BrandAutoDispel(Game game)
        {
        }

        private static string Key(Pawn brander, Pawn target, HediffDef def) => brander.ThingID + "|" + target.ThingID + "|" + def.defName;

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % CheckTicks != 0 || !ModOptions.ExtendedSettings.Get.brandAutoDispel)
            {
                return;
            }
            try
            {
                seenScratch.Clear();
                colonistsScratch.Clear();
                var allColonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;
                for (int i = 0; i < allColonists.Count; i++)
                    colonistsScratch.Add(allColonists[i]);

                for (int ci = 0; ci < colonistsScratch.Count; ci++)
                {
                    Pawn brander = colonistsScratch[ci];
                    CompAbilityUserMagic comp = brander?.GetCompAbilityUserMagic();
                    if (comp?.BrandPawns == null || comp.BrandDefs == null || comp.BrandPawns.Count == 0)
                    {
                        continue;
                    }
                    int count = Math.Min(comp.BrandPawns.Count, comp.BrandDefs.Count);
                    for (int i = count - 1; i >= 0; i--)
                    {
                        if (i >= comp.BrandPawns.Count || i >= comp.BrandDefs.Count) continue;
                        Pawn target = comp.BrandPawns[i];
                        HediffDef def = comp.BrandDefs[i];
                        if (target == null || def == null || target.Dead || target.Destroyed || BrandOps.Together(brander, target))
                        {
                            continue;
                        }
                        string key = Key(brander, target, def);
                        if (!apartSince.TryGetValue(key, out int since))
                        {
                            apartSince[key] = now;
                            seenScratch.Add(key);
                            continue;
                        }
                        if (now - since < ApartTicks)
                        {
                            seenScratch.Add(key);
                            continue;
                        }
                        try
                        {
                            BrandOps.Dispel(brander, target, def, false);
                            Messages.Message("TM_BrandAutoDispelApart".Translate(BrandOps.BrandLabel(def), target.LabelShort, brander.LabelShort),
                                new LookTargets(brander), MessageTypeDefOf.NeutralEvent, false);
                        }
                        catch (Exception e)
                        {
                            seenScratch.Add(key);
                            BrandOps.ErrorOnce("brand-autodispel-" + key, "Auto-dispel of a brand failed; skipped.", e);
                        }
                    }
                }
                colonistsScratch.Clear();

                if (apartSince.Count > 0)
                {
                    removeScratch.Clear();
                    foreach (string k in apartSince.Keys)
                    {
                        if (!seenScratch.Contains(k)) removeScratch.Add(k);
                    }
                    for (int i = 0; i < removeScratch.Count; i++)
                    {
                        apartSince.Remove(removeScratch[i]);
                    }
                    removeScratch.Clear();
                }
                seenScratch.Clear();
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
