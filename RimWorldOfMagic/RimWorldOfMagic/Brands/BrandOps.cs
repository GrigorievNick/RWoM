using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TorannMagic.Brands
{
    // One brand link of a brander: a row of BrandPawns/BrandDefs
    public struct BrandRow
    {
        public Pawn target;
        public HediffDef def;
    }

    // A brand spell and the hediff it puts on the target
    public class BrandKind
    {
        public TMAbilityDef ability;
        public HediffDef hediff;
    }

    // Shared brand operations for the Brands window, the Health tab menu and auto-dispel
    public static class BrandOps
    {
        private static List<BrandKind> kinds;
        private static HashSet<HediffDef> brandHediffDefs;
        private static HashSet<TMAbilityDef> brandAbilityDefs;
        private static Dictionary<HediffDef, BrandKind> kindByHediff;
        private static readonly HashSet<string> loggedErrors = new HashSet<string>();

        private static void EnsureCache()
        {
            if (kinds != null) return;
            kinds = new List<BrandKind>();
            brandHediffDefs = new HashSet<HediffDef>();
            brandAbilityDefs = new HashSet<TMAbilityDef>();
            kindByHediff = new Dictionary<HediffDef, BrandKind>();
            foreach (HediffDef def in DefDatabase<HediffDef>.AllDefsListForReading)
            {
                if (def.comps == null) continue;
                bool isBrand = false;
                for (int i = 0; i < def.comps.Count; i++)
                {
                    var c = def.comps[i];
                    if (c?.compClass != null && typeof(HediffComp_BrandingBase).IsAssignableFrom(c.compClass))
                    {
                        isBrand = true;
                        break;
                    }
                }
                if (!isBrand) continue;
                string spell = def.defName.EndsWith("HD") ? def.defName.Substring(0, def.defName.Length - 2) : def.defName;
                TMAbilityDef ability = DefDatabase<TMAbilityDef>.GetNamedSilentFail(spell);
                var kind = new BrandKind { ability = ability, hediff = def };
                kinds.Add(kind);
                brandHediffDefs.Add(def);
                kindByHediff[def] = kind;
                if (ability != null) brandAbilityDefs.Add(ability);
            }
        }

        // Every hediff with a branding comp, paired with the spell named like it without "HD"
        public static List<BrandKind> Kinds
        {
            get
            {
                EnsureCache();
                return kinds;
            }
        }

        public static bool IsBrandHediffDef(HediffDef def)
        {
            if (def == null) return false;
            EnsureCache();
            return brandHediffDefs.Contains(def);
        }

        public static void ErrorOnce(string key, string message, Exception e)
        {
            if (loggedErrors.Add(key))
            {
                Compatibility.TM_Log.Error("Brands", message, e);
            }
        }

        public static List<BrandRow> Rows(CompAbilityUserMagic comp)
        {
            var result = new List<BrandRow>();
            if (comp?.BrandPawns == null || comp.BrandDefs == null)
            {
                return result;
            }
            int count = Math.Min(comp.BrandPawns.Count, comp.BrandDefs.Count);
            for (int i = 0; i < count; i++)
            {
                if (comp.BrandPawns[i] != null && comp.BrandDefs[i] != null)
                {
                    result.Add(new BrandRow { target = comp.BrandPawns[i], def = comp.BrandDefs[i] });
                }
            }
            return result;
        }

        public static bool KnowsBrands(Pawn pawn)
        {
            var powers = pawn?.GetCompAbilityUserMagic()?.AbilityData?.Powers;
            if (powers == null) return false;
            EnsureCache();
            for (int i = 0; i < powers.Count; i++)
            {
                if (powers[i]?.Def is TMAbilityDef ab && brandAbilityDefs.Contains(ab))
                    return true;
            }
            return false;
        }

        public static bool HasBrands(Pawn pawn)
        {
            var comp = pawn?.GetCompAbilityUserMagic();
            return comp?.BrandPawns != null && comp.BrandPawns.Count > 0;
        }

        // Removes the brand hediff when it is this brander's (or has no brander) and every matching row
        public static void Dispel(Pawn brander, Pawn target, HediffDef def, bool fx = true)
        {
            if (target == null || def == null)
            {
                return;
            }
            Hediff h = BrandHediff(target, def);
            if (h != null)
            {
                Pawn owner = h.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn;
                if (owner == null || brander == null || owner == brander)
                {
                    target.health.RemoveHediff(h);
                }
            }
            ClassProgression.GolemancerLifecycle.RemoveBrandPair(brander?.GetCompAbilityUserMagic(), target, def);
            if (fx && target.Spawned && target.Map != null)
            {
                FleckMaker.Static(target.Position, target.Map, FleckDefOf.PsycastAreaEffect, 1f);
            }
        }

        public static void DispelAll(Pawn brander)
        {
            foreach (BrandRow r in Rows(brander?.GetCompAbilityUserMagic()))
            {
                Dispel(brander, r.target, r.def);
            }
        }

        public static Hediff BrandHediff(Pawn target, HediffDef def) => target?.health?.hediffSet?.GetFirstHediffOfDef(def);

        // RoM drops a brand to 0.05 severity while the brander has no mana
        public static bool IsDormant(Hediff h) => h != null && h.Severity <= 0.06f;

        // A map (also when held in a building, like a dormant golem), a caravan or the world object it travels in
        public static object Location(Pawn p)
        {
            if (p == null)
            {
                return null;
            }
            if (p.MapHeld != null)
            {
                return p.MapHeld;
            }
            Caravan c = p.GetCaravan();
            if (c != null)
            {
                return c;
            }
            IThingHolder holder = p.ParentHolder;
            for (int guard = 0; holder != null && guard < 20; guard++)
            {
                if (holder is WorldObject wo)
                {
                    return wo;
                }
                holder = holder.ParentHolder;
            }
            return null;
        }

        public static bool Together(Pawn a, Pawn b)
        {
            object la = Location(a);
            return la != null && la == Location(b);
        }

        public static string WhereText(Pawn brander, Pawn target)
        {
            if (target.Dead)
            {
                return "TM_BrandsWhereDead".Translate();
            }
            if (target.Spawned && brander != null && brander.Spawned && target.Map == brander.Map)
            {
                return "TM_BrandsWhereHere".Translate(Mathf.RoundToInt(target.Position.DistanceTo(brander.Position)));
            }
            if (!target.Spawned && target.MapHeld != null)
            {
                return "TM_BrandsWhereInside".Translate(target.ParentHolder is Thing t ? t.LabelShort : "?");
            }
            if (target.MapHeld != null)
            {
                return target.MapHeld.Parent?.LabelCap ?? "TM_BrandsWhereOtherMap".Translate().ToString();
            }
            Caravan c = target.GetCaravan();
            if (c != null)
            {
                return "TM_BrandsWhereCaravan".Translate(c.LabelCap);
            }
            return "TM_BrandsWhereAway".Translate();
        }

        public static void JumpTo(Pawn p)
        {
            if (p == null)
            {
                return;
            }
            if (p.Spawned)
            {
                CameraJumper.TryJumpAndSelect(p);
                return;
            }
            if (p.MapHeld != null && p.ParentHolder is Thing holder && holder.Spawned)
            {
                CameraJumper.TryJumpAndSelect(holder);
                return;
            }
            Caravan c = p.GetCaravan();
            if (c != null)
            {
                CameraJumper.TryJumpAndSelect(c);
            }
        }

        // Label of the brand spell that makes this hediff, else the hediff label
        public static string BrandLabel(HediffDef def)
        {
            if (def == null)
            {
                return "?";
            }
            EnsureCache();
            TMAbilityDef ability = kindByHediff.TryGetValue(def, out BrandKind kind) ? kind.ability : null;
            return (ability?.label ?? def.label ?? def.defName).CapitalizeFirst();
        }

        public static Texture2D BrandIcon(HediffDef def)
        {
            if (def == null) return null;
            EnsureCache();
            return kindByHediff.TryGetValue(def, out BrandKind kind) ? kind.ability?.uiIcon : null;
        }
    }
}
