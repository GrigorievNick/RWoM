using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Allows any leather, fabric, metal, or stone material to grant Arcane Resistance
    /// to crafted apparel via the patchable TM_StuffPower_ArcaneResistance StatDef.
    /// Contribution per worn item = stuffPower * coveredBodyFraction (clamped per pawn to -50%..+60%).
    /// </summary>
    public class StatPart_ArcaneResistanceFromStuff : StatPart
    {
        public const string StuffPowerStatDefName = "TM_StuffPower_ArcaneResistance";
        public const float MinTotalBonus = -0.50f;
        public const float MaxTotalBonus = 0.60f;

        private static StatDef cachedStuffStat;
        private static int cachedDefCount = -1;
        private static readonly Dictionary<(BodyDef body, ThingDef apparelDef), float> CoverageCache
            = new Dictionary<(BodyDef, ThingDef), float>();

        public static StatDef StuffPowerStat
        {
            get
            {
                int count = DefDatabase<StatDef>.DefCount;
                if (cachedStuffStat == null || cachedDefCount != count)
                {
                    cachedDefCount = count;
                    cachedStuffStat = DefDatabase<StatDef>.GetNamedSilentFail(StuffPowerStatDefName);
                    CoverageCache.Clear();
                }
                return cachedStuffStat;
            }
        }

        public static float GetCoverageFraction(Pawn pawn, ThingDef apparelDef)
        {
            BodyDef body = pawn?.RaceProps?.body;
            if (body?.AllParts == null || apparelDef?.apparel == null)
                return 0f;

            var key = (body, apparelDef);
            if (CoverageCache.TryGetValue(key, out float cached))
                return cached;

            float sum = 0f;
            List<BodyPartRecord> parts = body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartRecord part = parts[i];
                if (part != null && apparelDef.apparel.CoversBodyPart(part))
                    sum += part.coverageAbs;
            }
            float result = Mathf.Clamp01(sum);
            CoverageCache[key] = result;
            return result;
        }

        public static float ComputeTotalFromWornApparel(Pawn pawn, StatDef stuffStat, StringBuilder explanation = null)
        {
            if (pawn?.apparel?.WornApparel == null || stuffStat == null)
                return 0f;

            List<Apparel> worn = pawn.apparel.WornApparel;
            float rawTotal = 0f;
            bool any = false;

            for (int i = 0; i < worn.Count; i++)
            {
                Apparel ap = worn[i];
                ThingDef stuff = ap?.Stuff;
                if (stuff == null) continue;

                float stuffPower = stuff.statBases != null
                    ? stuff.statBases.GetStatValueFromList(stuffStat, 0f)
                    : 0f;
                if (Mathf.Approximately(stuffPower, 0f)) continue;

                float coverage = GetCoverageFraction(pawn, ap.def);
                if (coverage <= 0f) continue;

                float contrib = stuffPower * coverage;
                rawTotal += contrib;
                if (explanation != null)
                {
                    if (!any)
                    {
                        string hdr = LanguageDatabase.activeLanguage != null && "TM_ArcaneResistanceStuffHeader".CanTranslate()
                            ? "TM_ArcaneResistanceStuffHeader".Translate().Resolve()
                            : "Arcane resistance (materials):";
                        explanation.AppendLine(hdr);
                    }
                    explanation.AppendLine($"  - {ap.LabelCap}: {(contrib >= 0f ? "+" : "")}{contrib.ToStringPercent()}");
                }
                any = true;
            }

            return any ? Mathf.Clamp(rawTotal, MinTotalBonus, MaxTotalBonus) : 0f;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!(ModOptions.Settings.Instance?.enableStuffArcaneResistance ?? true))
                return;
            if (!req.HasThing || req.Thing is not Pawn pawn)
                return;

            StatDef stuffStat = StuffPowerStat;
            if (stuffStat == null)
                return;

            val += ComputeTotalFromWornApparel(pawn, stuffStat);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(ModOptions.Settings.Instance?.enableStuffArcaneResistance ?? true))
                return null;
            if (!req.HasThing || req.Thing is not Pawn pawn)
                return null;

            StatDef stuffStat = StuffPowerStat;
            if (stuffStat == null)
                return null;

            var sb = new StringBuilder();
            float total = ComputeTotalFromWornApparel(pawn, stuffStat, sb);
            if (sb.Length == 0)
                return null;

            if (total >= MaxTotalBonus || total <= MinTotalBonus)
                sb.AppendLine($"  = {(total >= 0f ? "+" : "")}{total.ToStringPercent()}");
            return sb.ToString().TrimEnd();
        }
    }
}
