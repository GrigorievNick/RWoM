using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public sealed class CompProperties_NecroControlObelisk : CompProperties
    {
        public int bonusUndeadSlots = 5;
        public float colonyHeartLinkRadius = 8.9f;

        public CompProperties_NecroControlObelisk()
        {
            compClass = typeof(CompNecroControlObelisk);
        }
    }

    public sealed class CompNecroControlObelisk : ThingComp
    {
        public const string DefName = "TM_NecroControlObelisk";
        public const string ColonyHeartDefName = "TM_ColonyHeart";

        private Pawn boundOwner;

        public CompProperties_NecroControlObelisk Props => (CompProperties_NecroControlObelisk)props;

        public Pawn BoundOwner => boundOwner;

        private CompRefuelable RefuelComp => parent?.GetComp<CompRefuelable>();
        private CompFlickable FlickComp => parent?.GetComp<CompFlickable>();

        public bool IsFlickedOn => FlickComp == null || FlickComp.SwitchIsOn;

        public bool HasFuel => RefuelComp == null || RefuelComp.HasFuel;

        public Building FindLinkedColonyHeart()
        {
            if (parent == null || !parent.Spawned || parent.Map == null)
                return null;
            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyHeartDefName);
            if (heartDef == null)
                return null;
            var hearts = parent.Map.listerThings?.ThingsOfDef(heartDef);
            if (hearts == null || hearts.Count == 0)
                return null;

            float maxDist = Props != null ? Props.colonyHeartLinkRadius : 8.9f;
            Building best = null;
            float bestDistSq = maxDist * maxDist + 0.001f;
            for (int i = 0; i < hearts.Count; i++)
            {
                if (hearts[i] is not Building h || !h.Spawned || h.Destroyed)
                    continue;
                var hf = h.GetComp<CompFlickable>();
                if (hf != null && !hf.SwitchIsOn)
                    continue;
                float dSq = parent.Position.DistanceToSquared(h.Position);
                if (dSq <= bestDistSq
                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(parent.Map, parent.Position, h.Position))
                {
                    bestDistSq = dSq;
                    best = h;
                }
            }
            return best;
        }

        public bool IsLinkedToHeart => FindLinkedColonyHeart() != null;

        public bool IsOwnerValidOnSameMap
            => boundOwner != null
               && !boundOwner.Dead
               && !boundOwner.Destroyed
               && parent != null
               && parent.Spawned
               && boundOwner.Spawned
               && boundOwner.Map == parent.Map;

        public bool IsOperational
            => parent != null
               && parent.Spawned
               && IsFlickedOn
               && HasFuel
               && IsLinkedToHeart
               && IsOwnerValidOnSameMap;

        public int BonusSlots => Props != null ? Mathf.Max(0, Props.bonusUndeadSlots) : NecroControlUtility.SlotsPerObelisk;

        public bool TryBindOwner(Pawn pawn, out string failReason)
        {
            failReason = null;
            if (pawn == null || pawn.Dead || pawn.Destroyed)
            {
                failReason = "Invalid pawn";
                return false;
            }
            if (boundOwner == pawn)
                return true;

            int existing = NecroControlUtility.CountBoundObelisksOnMap(pawn, parent?.Map, exclude: this);
            if (existing >= NecroControlUtility.MaxObelisksPerNecromancer)
            {
                failReason = TrFmt(
                    "TM_NecroObelisk_CapReached",
                    "{0} already has {1}/{2} bound control obelisks on this map.",
                    pawn.LabelShort, existing, NecroControlUtility.MaxObelisksPerNecromancer);
                return false;
            }

            boundOwner = pawn;
            return true;
        }

        public void ClearOwner()
        {
            boundOwner = null;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref boundOwner, "TM_necroObeliskOwner");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && boundOwner != null && (boundOwner.Dead || boundOwner.Destroyed))
                boundOwner = null;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent == null || !parent.Spawned)
                return;

            float radius = Props != null ? Props.colonyHeartLinkRadius : 8.9f;
            GenDraw.DrawRadiusRing(parent.Position, radius, new Color(0.25f, 0.88f, 0.53f, 0.45f));

            Building heart = FindLinkedColonyHeart();
            if (heart != null)
            {
                GenDraw.DrawLineBetween(
                    parent.TrueCenter(),
                    heart.TrueCenter(),
                    SimpleColor.Green);
            }
            if (IsOwnerValidOnSameMap)
            {
                GenDraw.DrawLineBetween(
                    parent.TrueCenter(),
                    boundOwner.TrueCenter(),
                    IsOperational ? SimpleColor.Cyan : SimpleColor.Yellow);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent == null || !parent.Spawned || parent.Map == null)
                yield break;

            string ownerLabel = boundOwner != null && !boundOwner.Dead && !boundOwner.Destroyed
                ? boundOwner.LabelShort
                : Tr("TM_NecroObelisk_Unbound", "Unbound");

            yield return new Command_Action
            {
                defaultLabel = TrFmt("TM_NecroObelisk_BindBtn", "Bind: {0}", ownerLabel),
                defaultDesc = Tr(
                    "TM_NecroObelisk_BindDesc",
                    "Bind this Necromantic Control Obelisk to a Necromancer on this map (max 4 obelisks per Necromancer). While linked to a Heart of the Colony within 8.9 tiles and fueled with Necrotic Mana Crystals (1 per 2 days), it raises the Necromancer's safe undead control limit by +5 slots."),
                icon = ContentFinder<Texture2D>.Get("Buildings/AetherFlow/NecroControlObelisk", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    var options = new List<FloatMenuOption>();
                    var candidates = NecroControlUtility.GetMapNecromancerCandidates(parent.Map);
                    if (candidates.Count == 0)
                    {
                        options.Add(new FloatMenuOption(
                            Tr("TM_NecroObelisk_NoCandidates", "No colonists with magic found on this map"),
                            null));
                    }
                    else
                    {
                        foreach (Pawn cand in candidates)
                        {
                            Pawn localPawn = cand;
                            int count = NecroControlUtility.CountBoundObelisksOnMap(localPawn, parent.Map, exclude: this);
                            bool atCap = boundOwner != localPawn && count >= NecroControlUtility.MaxObelisksPerNecromancer;
                            string label = $"{localPawn.LabelShort} ({count}/{NecroControlUtility.MaxObelisksPerNecromancer})";
                            options.Add(new FloatMenuOption(
                                label,
                                atCap
                                    ? (Action)null
                                    : () =>
                                    {
                                        if (!TryBindOwner(localPawn, out string err) && !string.IsNullOrEmpty(err))
                                            Messages.Message(err, MessageTypeDefOf.RejectInput, false);
                                    }));
                        }
                    }
                    if (boundOwner != null)
                    {
                        options.Add(new FloatMenuOption(
                            Tr("TM_NecroObelisk_ClearOwner", "Clear binding"),
                            ClearOwner));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };
        }

        public override string CompInspectStringExtra()
        {
            var sb = new System.Text.StringBuilder();
            string ownerText = boundOwner != null && !boundOwner.Dead && !boundOwner.Destroyed
                ? boundOwner.LabelShort
                : Tr("TM_NecroObelisk_Unbound", "Unbound");
            sb.Append(TrFmt("TM_NecroObelisk_InspectOwner", "Bound to: {0}", ownerText));

            if (IsLinkedToHeart)
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectHeartLinked", "Heart of the Colony: Linked"));
            else
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectHeartMissing", "Heart of the Colony: Out of range (8.9 tiles)"));

            if (IsOperational)
                sb.Append('\n').Append(TrFmt("TM_NecroObelisk_InspectActive", "Active: +{0} undead control slots", BonusSlots));
            else if (!HasFuel)
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectNoFuel", "Inactive: needs Necrotic Mana Crystal"));
            else if (!IsFlickedOn)
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectOffline", "Inactive: switched off"));
            else if (boundOwner == null || boundOwner.Dead || boundOwner.Destroyed)
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectNeedsOwner", "Inactive: bind a Necromancer"));
            else if (!IsOwnerValidOnSameMap)
                sb.Append('\n').Append(Tr("TM_NecroObelisk_InspectOffMap", "Inactive: bound Necromancer is off this map"));

            return sb.ToString();
        }

        private static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.Translate().Resolve()
                : fallback;

        private static string TrFmt(string key, string fallback, params object[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return string.Format(key.Translate().Resolve(), args);
            return string.Format(fallback, args);
        }
    }

    public static class NecroControlUtility
    {
        public const int BaseUndeadSlotCap = 5;
        public const int SlotsPerObelisk = 5;
        public const int MaxObelisksPerNecromancer = 4;
        public const float MonsterBodySizeThreshold = 1.5f;

        public static int GetUndeadControlSlots(Pawn undead)
        {
            if (undead == null || undead.Destroyed || (undead.health != null && undead.Dead))
                return 0;
            float bodySize = undead.ageTracker != null
                ? undead.BodySize
                : (undead.RaceProps?.baseBodySize ?? 1.0f);
            return bodySize >= MonsterBodySizeThreshold ? 2 : 1;
        }

        public static int GetTotalUsedUndeadSlots(CompAbilityUserMagic comp)
        {
            if (comp?.supportedUndead == null || comp.supportedUndead.Count == 0)
                return 0;
            int total = 0;
            for (int i = 0; i < comp.supportedUndead.Count; i++)
            {
                if (comp.supportedUndead[i] is Pawn p && !p.Destroyed && (p.health == null || !p.Dead))
                    total += GetUndeadControlSlots(p);
            }
            return total;
        }

        public static int CountBoundObelisksOnMap(Pawn necro, Map map, CompNecroControlObelisk exclude = null)
        {
            if (necro == null || map?.listerThings == null)
                return 0;
            ThingDef obDef = DefDatabase<ThingDef>.GetNamedSilentFail(CompNecroControlObelisk.DefName);
            if (obDef == null)
                return 0;
            var list = map.listerThings.ThingsOfDef(obDef);
            if (list == null || list.Count == 0)
                return 0;
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is ThingWithComps twc)
                {
                    var comp = twc.GetComp<CompNecroControlObelisk>();
                    if (comp != null && comp != exclude && comp.BoundOwner == necro)
                        count++;
                }
            }
            return count;
        }

        public static int GetActiveObeliskBonusSlots(Pawn necro, out int activeCount, out int boundOnMapCount)
        {
            activeCount = 0;
            boundOnMapCount = 0;
            if (necro == null || !necro.Spawned || necro.Map == null)
                return 0;

            ThingDef obDef = DefDatabase<ThingDef>.GetNamedSilentFail(CompNecroControlObelisk.DefName);
            if (obDef == null)
                return 0;
            var list = necro.Map.listerThings?.ThingsOfDef(obDef);
            if (list == null || list.Count == 0)
                return 0;

            int bonus = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is not ThingWithComps twc)
                    continue;
                var comp = twc.GetComp<CompNecroControlObelisk>();
                if (comp == null || comp.BoundOwner != necro)
                    continue;
                boundOnMapCount++;
                if (comp.IsOperational && activeCount < MaxObelisksPerNecromancer)
                {
                    activeCount++;
                    bonus += comp.BonusSlots;
                }
            }
            return bonus;
        }

        public static int GetEffectiveUndeadCap(Pawn necro, out int activeObelisks)
        {
            return BaseUndeadSlotCap + GetActiveObeliskBonusSlots(necro, out activeObelisks, out _);
        }

        /// <summary>
        /// Progressive upkeep tax multiplier applied to the Necromancer's personal mana share:
        ///   excess &lt;= 0      =&gt; 1.0x
        ///   excess 1..5      =&gt; 2.0x
        ///   excess 6..10     =&gt; 2.5x
        ///   excess 11..15    =&gt; 3.0x
        ///   excess 16..20    =&gt; 3.5x
        /// </summary>
        public static float GetControlTaxMultiplier(int usedSlots, int effectiveCap)
        {
            int excess = usedSlots - effectiveCap;
            if (excess <= 0)
                return 1.0f;
            int tier = ((excess - 1) / 5) + 1;
            return 1.5f + 0.5f * tier;
        }

        public static List<Pawn> GetMapNecromancerCandidates(Map map)
        {
            var result = new List<Pawn>();
            if (map?.mapPawns == null)
                return result;
            var colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn p = colonists[i];
                if (p == null || p.Dead || p.Destroyed)
                    continue;
                var comp = p.GetCompAbilityUserMagic();
                if (comp != null && comp.IsMagicUser)
                    result.Add(p);
            }
            // Put pawns with RaiseUndead / Necromancer / Lich first
            return result
                .OrderByDescending(p =>
                {
                    var c = p.GetCompAbilityUserMagic();
                    return c != null && (c.MagicData?.MagicPowerSkill_RaiseUndead?.Count > 0 || (c.supportedUndead?.Count ?? 0) > 0);
                })
                .ThenBy(p => p.LabelShort)
                .ToList();
        }
    }
}
