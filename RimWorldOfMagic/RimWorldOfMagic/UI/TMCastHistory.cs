using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public sealed class TMCastLogEntry : IExposable
    {
        public int tick;
        public int casterThingId = -1;
        public string casterLabel = string.Empty;
        public int hostThingId = -1;
        public string hostLabel = string.Empty;
        public string abilityDefName = string.Empty;
        public string abilityLabel = string.Empty;
        public int targetThingId = -1;
        public string targetLabel = string.Empty;
        public bool targetIsSelf;
        public bool targetIsCellOnly;
        public IntVec3 targetCell = IntVec3.Invalid;
        public int mapId = -1;
        public bool isAutocast;
        public string resourceId = string.Empty;
        public float resourceDisplayCost;

        public void ExposeData()
        {
            Scribe_Values.Look(ref tick, "tick", 0);
            Scribe_Values.Look(ref casterThingId, "casterThingId", -1);
            Scribe_Values.Look(ref casterLabel, "casterLabel", string.Empty);
            Scribe_Values.Look(ref hostThingId, "hostThingId", -1);
            Scribe_Values.Look(ref hostLabel, "hostLabel", string.Empty);
            Scribe_Values.Look(ref abilityDefName, "abilityDefName", string.Empty);
            Scribe_Values.Look(ref abilityLabel, "abilityLabel", string.Empty);
            Scribe_Values.Look(ref targetThingId, "targetThingId", -1);
            Scribe_Values.Look(ref targetLabel, "targetLabel", string.Empty);
            Scribe_Values.Look(ref targetIsSelf, "targetIsSelf", false);
            Scribe_Values.Look(ref targetIsCellOnly, "targetIsCellOnly", false);
            Scribe_Values.Look(ref targetCell, "targetCell", IntVec3.Invalid);
            Scribe_Values.Look(ref mapId, "mapId", -1);
            Scribe_Values.Look(ref isAutocast, "isAutocast", false);
            Scribe_Values.Look(ref resourceId, "resourceId", string.Empty);
            Scribe_Values.Look(ref resourceDisplayCost, "resourceDisplayCost", 0f);
        }

        public bool MatchesPawn(int pawnId, int possessionHostId = -1)
        {
            if (pawnId > 0)
            {
                if (casterThingId == pawnId || hostThingId == pawnId || targetThingId == pawnId)
                    return true;
            }
            if (possessionHostId > 0)
            {
                if (casterThingId == possessionHostId || hostThingId == possessionHostId || targetThingId == possessionHostId)
                    return true;
            }
            return false;
        }

        public bool IsCastByPawn(int pawnId, int possessionHostId = -1)
        {
            if (pawnId > 0 && (casterThingId == pawnId || hostThingId == pawnId))
                return true;
            if (possessionHostId > 0 && (casterThingId == possessionHostId || hostThingId == possessionHostId))
                return true;
            return false;
        }

        public bool IsCastOnPawn(int pawnId, int possessionHostId = -1)
        {
            if (pawnId > 0 && targetThingId == pawnId)
                return true;
            if (possessionHostId > 0 && targetThingId == possessionHostId)
                return true;
            return false;
        }
    }

    public sealed class GameComponent_TMCastHistory : GameComponent
    {
        public const int MaxEntries = 250;

        private List<TMCastLogEntry> entries = new List<TMCastLogEntry>();

        public IReadOnlyList<TMCastLogEntry> Entries => entries;

        public GameComponent_TMCastHistory(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref entries, "tmCastHistoryEntries", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (entries == null)
                    entries = new List<TMCastLogEntry>();
                else
                    entries.RemoveAll(e => e == null);

                TrimExcess();
                TMCastHistory.BumpRevision();
            }
        }

        internal void AddEntry(TMCastLogEntry entry)
        {
            if (entry == null) return;
            if (entries == null) entries = new List<TMCastLogEntry>();

            if (entries.Count > 0)
            {
                TMCastLogEntry last = entries[entries.Count - 1];
                if (last != null
                    && last.tick == entry.tick
                    && last.casterThingId == entry.casterThingId
                    && last.targetThingId == entry.targetThingId
                    && last.targetCell == entry.targetCell
                    && string.Equals(last.abilityDefName, entry.abilityDefName, StringComparison.Ordinal))
                {
                    return;
                }
            }

            entries.Add(entry);
            TrimExcess();
            TMCastHistory.BumpRevision();
        }

        internal void ClearEntries()
        {
            if (entries == null || entries.Count == 0) return;
            entries.Clear();
            TMCastHistory.BumpRevision();
        }

        private void TrimExcess()
        {
            if (entries != null && entries.Count > MaxEntries)
            {
                entries.RemoveRange(0, entries.Count - MaxEntries);
            }
        }
    }

    public static class TMCastHistory
    {
        private static readonly List<TMCastLogEntry> FallbackEntries = new List<TMCastLogEntry>();
        private static readonly System.Reflection.FieldInfo PawnAbilityVerbField =
            typeof(AbilityUser.PawnAbility).GetField("verb", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static int revision = 1;

        [ThreadStatic]
        internal static bool InDirectAutocastSettlement;
        [ThreadStatic]
        internal static LocalTargetInfo? DirectAutocastTargetOverride;

        public static bool IsAbilityAutocastExecution(AbilityUser.PawnAbility ability)
        {
            if (InDirectAutocastSettlement)
                return true;
            if (ability != null && PawnAbilityVerbField?.GetValue(ability) is Verb existingVerb)
                return Compatibility.AbilityCastSafety.IsAutomaticCast(existingVerb);
            return false;
        }

        public static int Revision => revision;

        internal static void BumpRevision()
        {
            unchecked { revision++; }
        }

        public static GameComponent_TMCastHistory ActiveComponent
        {
            get
            {
                Game game = Current.Game;
                if (game?.components == null) return null;
                for (int i = 0; i < game.components.Count; i++)
                {
                    if (game.components[i] is GameComponent_TMCastHistory comp)
                        return comp;
                }
                var created = new GameComponent_TMCastHistory(game);
                game.components.Add(created);
                return created;
            }
        }

        public static IReadOnlyList<TMCastLogEntry> Entries
        {
            get
            {
                var comp = ActiveComponent;
                return comp != null ? comp.Entries : FallbackEntries;
            }
        }

        public static void Clear()
        {
            var comp = ActiveComponent;
            if (comp != null)
            {
                comp.ClearEntries();
            }
            if (FallbackEntries.Count > 0)
            {
                FallbackEntries.Clear();
                BumpRevision();
            }
        }

        public static LocalTargetInfo ResolveEffectiveTarget(Pawn caster, Pawn physicalBody, LocalTargetInfo primaryTarget)
        {
            if (DirectAutocastTargetOverride.HasValue && DirectAutocastTargetOverride.Value.IsValid)
                return DirectAutocastTargetOverride.Value;
            if (primaryTarget.IsValid)
                return primaryTarget;

            Pawn actor = physicalBody ?? caster;
            var job = actor?.CurJob;
            if (job != null)
            {
                if (job.targetA.IsValid && (!job.targetA.HasThing || job.targetA.Thing != caster))
                    return job.targetA;
                if (job.targetB.IsValid && (!job.targetB.HasThing || job.targetB.Thing != caster))
                    return job.targetB;
            }
            return primaryTarget;
        }

        public static float NormalizeDisplayResourceCost(string resourceId, float rawCost)
        {
            if (!float.IsFinite(rawCost) || rawCost <= 0f)
                return 0f;

            // Need_Mana and Need_Stamina store 0..1 internal fractions where 0.20 = 20 MP / 20 SP.
            // Blood, Chi, Need_Spirit and Hediff costs are already in user-facing display units.
            if (string.Equals(resourceId, "TM_Mana", StringComparison.OrdinalIgnoreCase)
                || string.Equals(resourceId, "TM_Stamina", StringComparison.OrdinalIgnoreCase))
            {
                return rawCost * 100f;
            }
            return rawCost;
        }

        public static bool IsPlayerSide(Thing t)
        {
            if (t == null) return false;
            if (Current.Game?.World?.factionManager == null)
                return true;
            Faction playerFaction = Faction.OfPlayerSilentFail;
            if (playerFaction == null)
                return true;

            if (t.Faction == playerFaction)
                return true;
            if (t.Faction != null && t.Faction.def == null)
                return false;

            if (t is Pawn p)
            {
                if (p.IsColonist || p.IsPrisonerOfColony || p.IsSlaveOfColony || p.HostFaction == playerFaction)
                    return true;
            }
            return false;
        }

        public static bool ShouldRecordCast(Pawn caster, Pawn physicalBody, LocalTargetInfo target)
        {
            if (IsPlayerSide(caster) || IsPlayerSide(physicalBody))
                return true;
            if (target.IsValid && target.HasThing && IsPlayerSide(target.Thing))
                return true;
            return false;
        }

        public static void Record(
            Pawn caster,
            Def abilityDef,
            LocalTargetInfo primaryTarget,
            string resourceId,
            float rawResourceCost,
            bool isAutocast,
            Pawn physicalBody = null)
        {
            if (caster == null || abilityDef == null)
                return;

            try
            {
                RecordCore(caster, abilityDef, primaryTarget, resourceId, rawResourceCost, isAutocast, physicalBody);
            }
            catch
            {
                // Cast history is purely observational UI telemetry and must never interrupt spell execution.
            }
        }

        private static void RecordCore(
            Pawn caster,
            Def abilityDef,
            LocalTargetInfo primaryTarget,
            string resourceId,
            float rawResourceCost,
            bool isAutocast,
            Pawn physicalBody)
        {
            Pawn body = physicalBody;
            if (body == null)
            {
                body = ClassProgression.SpiritRebirthState.TryGet(caster, out var sp) && sp.HasValidHost(caster)
                    ? sp.Host
                    : caster;
            }

            LocalTargetInfo target = ResolveEffectiveTarget(caster, body, primaryTarget);
            if (!ShouldRecordCast(caster, body, target))
                return;

            Map map = body?.Map ?? caster.Map ?? (target.HasThing ? target.Thing?.Map : null);
            int nowTick = Find.TickManager?.TicksGame ?? 0;

            bool hasDiffHost = body != null && body != caster;
            bool isSelf = !target.IsValid
                || (target.HasThing && (target.Thing == caster || (body != null && target.Thing == body)))
                || (!target.HasThing && body != null && body.Spawned && target.Cell == body.Position && (abilityDef as TMAbilityDef)?.MainVerb?.AbilityTargetCategory == AbilityUser.AbilityTargetCategory.TargetSelf);

            int targetId = -1;
            string targetLbl = string.Empty;
            bool cellOnly = false;
            IntVec3 cell = IntVec3.Invalid;

            if (isSelf)
            {
                targetId = hasDiffHost ? body.thingIDNumber : caster.thingIDNumber;
                targetLbl = hasDiffHost ? SafePawnLabel(body) : SafePawnLabel(caster);
                cell = body != null && body.Position.IsValid ? body.Position : caster.Position;
            }
            else if (target.HasThing && target.Thing != null)
            {
                Thing tt = target.Thing;
                targetId = tt.thingIDNumber;
                targetLbl = tt is Pawn tp ? SafePawnLabel(tp) : SafeThingLabel(tt);
                cell = tt.Position;
            }
            else if (target.IsValid)
            {
                cellOnly = true;
                cell = target.Cell;
                targetLbl = $"({cell.x}, {cell.z})";
            }

            var entry = new TMCastLogEntry
            {
                tick = nowTick,
                casterThingId = caster.thingIDNumber,
                casterLabel = SafePawnLabel(caster),
                hostThingId = hasDiffHost ? body.thingIDNumber : -1,
                hostLabel = hasDiffHost ? SafePawnLabel(body) : string.Empty,
                abilityDefName = abilityDef.defName ?? string.Empty,
                abilityLabel = SafeDefLabel(abilityDef),
                targetThingId = targetId,
                targetLabel = targetLbl,
                targetIsSelf = isSelf,
                targetIsCellOnly = cellOnly,
                targetCell = cell,
                mapId = map?.uniqueID ?? -1,
                isAutocast = isAutocast,
                resourceId = resourceId ?? string.Empty,
                resourceDisplayCost = NormalizeDisplayResourceCost(resourceId, rawResourceCost)
            };

            var comp = ActiveComponent;
            if (comp != null)
            {
                comp.AddEntry(entry);
            }
            else
            {
                if (FallbackEntries.Count > 0)
                {
                    var last = FallbackEntries[FallbackEntries.Count - 1];
                    if (last != null
                        && last.tick == entry.tick
                        && last.casterThingId == entry.casterThingId
                        && last.targetThingId == entry.targetThingId
                        && last.targetCell == entry.targetCell
                        && string.Equals(last.abilityDefName, entry.abilityDefName, StringComparison.Ordinal))
                    {
                        return;
                    }
                }
                FallbackEntries.Add(entry);
                if (FallbackEntries.Count > GameComponent_TMCastHistory.MaxEntries)
                {
                    FallbackEntries.RemoveRange(0, FallbackEntries.Count - GameComponent_TMCastHistory.MaxEntries);
                }
                BumpRevision();
            }
        }

        public static Thing FindLiveThing(int thingId, int preferredMapId = -1)
        {
            if (thingId <= 0 || Current.Game == null || Find.Maps == null)
                return null;

            List<Map> maps = Find.Maps;
            if (preferredMapId >= 0)
            {
                for (int i = 0; i < maps.Count; i++)
                {
                    Map m = maps[i];
                    if (m != null && m.uniqueID == preferredMapId)
                    {
                        Thing found = FindThingOnMap(m, thingId);
                        if (found != null) return found;
                    }
                }
            }
            for (int i = 0; i < maps.Count; i++)
            {
                Thing found = FindThingOnMap(maps[i], thingId);
                if (found != null) return found;
            }
            return null;
        }

        public static Map FindLiveMap(int mapId)
        {
            if (mapId < 0 || Current.Game == null || Find.Maps == null)
                return null;
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i] != null && maps[i].uniqueID == mapId)
                    return maps[i];
            }
            return null;
        }

        public static bool TryJumpToTarget(Thing liveThing, int mapId, IntVec3 cell)
        {
            if (liveThing != null && liveThing.Spawned)
            {
                CameraJumper.TryJumpAndSelect(liveThing);
                return true;
            }
            Map m = FindLiveMap(mapId);
            if (m != null && cell.IsValid && cell.InBounds(m))
            {
                CameraJumper.TryJump(new GlobalTargetInfo(cell, m));
                return true;
            }
            return false;
        }

        private static Thing FindThingOnMap(Map map, int thingId)
        {
            if (map == null) return null;
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (pawns[i] != null && pawns[i].thingIDNumber == thingId)
                        return pawns[i];
                }
            }
            var all = map.listerThings?.AllThings;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] != null && all[i].thingIDNumber == thingId)
                        return all[i];
                }
            }
            return null;
        }

        private static string SafePawnLabel(Pawn p)
        {
            if (p == null) return string.Empty;
            try
            {
                string lbl = p.LabelShortCap;
                if (!string.IsNullOrEmpty(lbl)) return lbl;
            }
            catch
            {
                // Headless synthetic pawn without Name/KindDef
            }
            return p.Name?.ToStringShort ?? p.def?.LabelCap.ToString() ?? p.def?.defName ?? "Pawn";
        }

        private static string SafeThingLabel(Thing t)
        {
            if (t == null) return string.Empty;
            try
            {
                string lbl = t.LabelCapNoCount;
                if (!string.IsNullOrEmpty(lbl)) return lbl;
            }
            catch
            {
                // Headless synthetic Thing without initialized MaxHitPoints / Quality stats
            }
            if (t.def != null && !string.IsNullOrEmpty(t.def.label))
                return t.def.LabelCap.ToString();
            return t.def?.defName ?? "Target";
        }

        private static string SafeDefLabel(Def d)
        {
            if (d == null) return string.Empty;
            if (!string.IsNullOrEmpty(d.label))
                return d.LabelCap.ToString();
            return d.defName ?? string.Empty;
        }
    }
}
