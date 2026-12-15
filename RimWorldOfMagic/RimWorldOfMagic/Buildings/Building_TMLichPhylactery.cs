using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Buildings
{
    public class Building_TMLichPhylactery : Building
    {
        public const int MaxMagicyteFuel = 100;
        public const int ReformCooldownTicks = GenDate.TicksPerDay * 3;
        private static readonly HashSet<Building_TMLichPhylactery> ActivePhylacteries = new HashSet<Building_TMLichPhylactery>();

        private Pawn boundLich;
        private int storedMagicyte;
        private int reformReadyTick;

        public Pawn BoundLich => boundLich;
        public int StoredMagicyte => storedMagicyte;
        public int ReformReadyTick => reformReadyTick;

        public bool CanInterceptDeathNow(Pawn pawn)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            return Spawned && !Destroyed && boundLich == pawn && storedMagicyte >= MaxMagicyteFuel && now >= reformReadyTick;
        }

        public static Building_TMLichPhylactery FindReadyFor(Pawn pawn)
        {
            if (pawn == null) return null;
            foreach (var ph in ActivePhylacteries)
            {
                if (ph != null && ph.CanInterceptDeathNow(pawn))
                    return ph;
            }
            return null;
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            ActivePhylacteries.Add(this);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            ActivePhylacteries.Remove(this);
            base.DeSpawn(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref boundLich, "boundLich", saveDestroyedThings: true);
            Scribe_Values.Look(ref storedMagicyte, "storedMagicyte", 0);
            Scribe_Values.Look(ref reformReadyTick, "reformReadyTick", 0);
        }

        public void BindTo(Pawn lich)
        {
            if (lich != null && CombatClassModernization.IsAnyLich(lich))
                boundLich = lich;
        }

        public void Unbind() => boundLich = null;

        public int RefuelFromMap()
        {
            if (Map?.listerThings == null || storedMagicyte >= MaxMagicyteFuel) return 0;
            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            if (magDef == null) return 0;

            int needed = MaxMagicyteFuel - storedMagicyte;
            int added = ConsumeMagicyteFromMap(Map, magDef, ref needed);
            if (needed > 0)
            {
                foreach (Map linkedMap in Compatibility.TrueLevelsCompat.GetLinkedColonyMaps(Map))
                {
                    if (needed <= 0) break;
                    if (linkedMap?.listerThings == null) continue;
                    added += ConsumeMagicyteFromMap(linkedMap, magDef, ref needed);
                }
            }
            return added;
        }

        private int ConsumeMagicyteFromMap(Map sourceMap, ThingDef magDef, ref int needed)
        {
            int added = 0;
            List<Thing> stacks = sourceMap.listerThings.ThingsOfDef(magDef).Where(t =>
                t != null && t.Spawned && !t.Destroyed
                && (t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden != true).ToList();
            for (int i = 0; i < stacks.Count && needed > 0; i++)
            {
                Thing st = stacks[i];
                int take = Mathf.Min(needed, st.stackCount);
                if (take <= 0) continue;
                st.SplitOff(take).Destroy(DestroyMode.Vanish);
                storedMagicyte += take;
                needed -= take;
                added += take;
            }
            return added;
        }

        public bool ConsumeAndReformLich(Pawn lich)
        {
            if (!CanInterceptDeathNow(lich)) return false;
            storedMagicyte = 0;
            reformReadyTick = (Find.TickManager?.TicksGame ?? 0) + ReformCooldownTicks;

            if (lich.health?.hediffSet?.hediffs != null)
            {
                var lethalOrInjuries = lich.health.hediffSet.hediffs
                    .Where(h => h is Hediff_Injury || h is Hediff_MissingPart && h.Part == lich.RaceProps?.body?.corePart)
                    .ToList();
                for (int i = 0; i < lethalOrInjuries.Count; i++)
                {
                    lich.health.RemoveHediff(lethalOrInjuries[i]);
                }
            }

            if (Spawned && Map != null)
            {
                IntVec3 dest = Position;
                if (Map.pathing != null)
                {
                    dest = (def.hasInteractionCell && InteractionCell.InBounds(Map) && InteractionCell.Standable(Map))
                        ? InteractionCell
                        : CellFinder.StandableCellNear(Position, Map, 2.5f);
                    if (!dest.IsValid) dest = Position;
                }

                if (lich.Spawned && lich.Map != Map)
                    lich.DeSpawn(DestroyMode.Vanish);
                if (!lich.Spawned)
                    GenSpawn.Spawn(lich, dest, Map);
                else
                {
                    lich.Position = dest;
                    lich.Notify_Teleported(true, true);
                }
                FleckMaker.ThrowLightningGlow(dest.ToVector3Shifted(), Map, 2.2f);
            }

            HediffDef reformHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PhylacteryReformedHD");
            if (reformHd != null && lich.health != null)
                lich.health.AddHediff(reformHd);

            if (Current.Game?.letterStack != null)
            {
                string title = LanguageDatabase.activeLanguage != null && "TM_PhylacteryReform_Title".CanTranslate()
                    ? "TM_PhylacteryReform_Title".Translate().ToString()
                    : "Phylactery Soul Reform";
                string text = LanguageDatabase.activeLanguage != null && "TM_PhylacteryReform_Desc".CanTranslate()
                    ? "TM_PhylacteryReform_Desc".Translate(lich.LabelShort).ToString()
                    : $"{lich.LabelShort}'s soul snapped back into their bound Lich Phylactery, averting destruction!";
                Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.PositiveEvent, lich);
            }
            return true;
        }

        public override string GetInspectString()
        {
            string baseStr = Current.Game?.questManager != null ? base.GetInspectString() : string.Empty;
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(baseStr)) lines.Add(baseStr.TrimEnd());

            string boundName = boundLich != null ? boundLich.LabelShortCap : "None";
            lines.Add($"Bound Lich: {boundName} | Soul Fuel: {storedMagicyte}/{MaxMagicyteFuel} Magicyte");
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now < reformReadyTick)
                lines.Add($"Reforming soul matrix: {((reformReadyTick - now) / (float)GenDate.TicksPerHour):F1}h remaining");
            else if (boundLich != null && storedMagicyte >= MaxMagicyteFuel)
                lines.Add("Soul Anchor: ARMED (will intercept lethal death)");
            return string.Join("\n", lines);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayerSilentFail) yield break;

            yield return new Command_Action
            {
                defaultLabel = boundLich == null ? "Bind Lich" : $"Bound: {boundLich.LabelShort}",
                defaultDesc = "Bind a colony Lich's soul to this Phylactery so lethal blows reform their body here.",
                icon = TorannMagicDefOf.TM_LichForm?.uiIcon ?? Verse.TexButton.IconBook,
                action = () =>
                {
                    var liches = Map?.mapPawns?.FreeColonistsSpawned?.Where(CombatClassModernization.IsAnyLich).ToList() ?? new List<Pawn>();
                    var opts = new List<FloatMenuOption>();
                    foreach (Pawn l in liches)
                    {
                        Pawn cap = l;
                        opts.Add(new FloatMenuOption(cap.LabelShortCap, () => TM_SyncedCommands.PhylacteryBind(this, cap)));
                    }
                    if (boundLich != null)
                        opts.Add(new FloatMenuOption("Unbind", () => TM_SyncedCommands.PhylacteryBind(this, null)));
                    if (opts.Count == 0)
                        opts.Add(new FloatMenuOption("No colony Lich on map", null));
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
            };

            if (storedMagicyte < MaxMagicyteFuel)
            {
                yield return new Command_Action
                {
                    defaultLabel = $"Charge Soul Fuel ({storedMagicyte}/{MaxMagicyteFuel})",
                    defaultDesc = "Draw Raw Magicyte from colony stockpiles on this map to arm the Phylactery.",
                    icon = TorannMagicDefOf.RawMagicyte?.uiIcon ?? TexCommand.ForbidOff,
                    action = () => TM_SyncedCommands.PhylacteryRefuel(this)
                };
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class LichPhylacteryDeathInterceptPatch
    {
        public static bool Prefix(Pawn __instance)
        {
            if (__instance == null || !CombatClassModernization.IsAnyLich(__instance))
                return true;
            Building_TMLichPhylactery phylactery = Building_TMLichPhylactery.FindReadyFor(__instance);
            if (phylactery != null && phylactery.ConsumeAndReformLich(__instance))
            {
                // Prevent death!
                return false;
            }
            return true;
        }
    }
}
