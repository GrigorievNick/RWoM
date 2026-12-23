using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using TorannMagic.Golems.Extended;
using Verse;

namespace TorannMagic.ModOptions
{
    // Dev-mode helpers for testing golem runes (Debug actions menu, "RWoM" category)
    public static class TM_GolemRuneDebugTools
    {
        [DebugAction("RWoM", "T: Rune test kit", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void RuneTestKit()
        {
            Map map = Find.CurrentMap;
            IntVec3 c = UI.MouseCell();
            if (map == null || !c.InBounds(map))
            {
                return;
            }
            var done = new List<string>();

            Step("golemancer", done, () => SpawnGolemancer(map, c));
            Step("stone golem workstation", done, () => SpawnBuilding(DefDatabase<ThingDef>.GetNamedSilentFail("TM_StoneGolem_Workstation"), map, c, 8));
            Step("materials", done, () =>
            {
                Drop(ThingDefOf.MedicineIndustrial, 20, map, c);
                Drop(DefDatabase<ThingDef>.GetNamedSilentFail("ManaPotion"), 300, map, c);
                Drop(DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte"), 3000, map, c);
                return true;
            });

            Messages.Message("Rune test kit: " + string.Join(", ", done)
                + ". Unpause a moment, then use \"T: Max Rune Carving\" on the golemancer.", MessageTypeDefOf.NeutralEvent, false);
        }

        [DebugAction("RWoM", "T: Max Rune Carving", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void MaxRuneCarving(Pawn pawn)
        {
            try
            {
                CompAbilityUserMagic comp = pawn?.GetCompAbilityUserMagic();
                if (comp == null || !comp.IsMagicUser || comp.MagicData == null)
                {
                    Messages.Message(pawn?.LabelShort + " is not a mage yet. Unpause a few seconds and try again.", MessageTypeDefOf.RejectInput, false);
                    return;
                }
                // same class rule as GolemRuneUtil.IsRuneCarver
                if (comp.customClass == null && !ClassProgression.ClassIdentity.IsGolemancer(pawn))
                {
                    Messages.Message(pawn.LabelShort + " is not a golemancer.", MessageTypeDefOf.RejectInput, false);
                    return;
                }
                MagicPower power = comp.MagicData.MagicPowersGolemancer.FirstOrDefault(x => x != null && x.TMabilityDefs.Contains(TorannMagicDefOf.TM_RuneCarving));
                if (power == null)
                {
                    Messages.Message(pawn.LabelShort + " has no Rune Carving power.", MessageTypeDefOf.RejectInput, false);
                    return;
                }
                power.learned = true;
                foreach (MagicPowerSkill s in comp.MagicData.MagicPowerSkill_RuneCarving)
                {
                    s.level = s.levelMax > 0 ? s.levelMax : 3;
                }
                if (comp.Mana != null)
                {
                    comp.Mana.CurLevel = comp.Mana.MaxLevel;
                }
                string carver = GolemRuneUtil.IsRuneCarver(pawn) ? "" : " Still not a rune carver: needs Crafting and Artistic.";
                Messages.Message(pawn.LabelShort + ": Rune Carving learned, power/efficiency/versatility maxed, mana full." + carver,
                    MessageTypeDefOf.PositiveEvent, false);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("dev-maxcarving", "Max Rune Carving failed.", e);
            }
        }

        private static void Step(string label, List<string> done, Func<bool> action)
        {
            try
            {
                done.Add(action() ? label : label + " (skipped)");
            }
            catch (Exception e)
            {
                done.Add(label + " (failed)");
                GolemLog.ErrorOnce("dev-kit-" + label, "Rune test kit: could not create " + label + ".", e);
            }
        }

        // A fresh classless colonist who can carve, made a golemancer the way upstream grants classes
        private static bool SpawnGolemancer(Map map, IntVec3 c)
        {
            TraitDef golemancer = TorannMagicDefOf.TM_Golemancer;
            if (golemancer == null)
            {
                return false;
            }
            Pawn pawn = null;
            for (int i = 0; i < 40 && pawn == null; i++)
            {
                var req = new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true);
                Pawn p = PawnGenerator.GeneratePawn(req);
                bool tmTrait = p.story?.traits?.allTraits?.Any(t => t.def.defName.StartsWith("TM_")) ?? false;
                bool classless = !tmTrait && !ClassProgression.ClassIdentity.TryGetState(p, out _);
                bool canCarve = p.skills != null && !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled
                    && !p.skills.GetSkill(SkillDefOf.Artistic).TotallyDisabled;
                if (classless && canCarve)
                {
                    pawn = p;
                }
                else
                {
                    p.Discard();
                }
            }
            if (pawn == null)
            {
                return false;
            }
            pawn.skills.GetSkill(SkillDefOf.Crafting).EnsureMinLevelWithMargin(10);
            pawn.skills.GetSkill(SkillDefOf.Medicine)?.EnsureMinLevelWithMargin(8);
            IntVec3 cell = CellFinder.StandableCellNear(c, map, 5);
            if (!cell.IsValid)
            {
                cell = c;
            }
            GenSpawn.Spawn(pawn, cell, map);
            // beta progression: golemancer foundation (Rune Carving + Golemancy); otherwise the classic trait
            return ClassProgression.ClassInitiation.TryGrantStartingFoundation(pawn, golemancer)
                || TM_DebugTools.ApplyClassTrait(pawn, golemancer, 0, -1, null, true, false);
        }

        private static bool SpawnBuilding(ThingDef def, Map map, IntVec3 near, int radius)
        {
            if (def == null)
            {
                return false;
            }
            IntVec3 spot = IntVec3.Invalid;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(near, radius, false))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }
                CellRect rect = GenAdj.OccupiedRect(cell, Rot4.North, def.size);
                if (!rect.InBounds(map))
                {
                    continue;
                }
                if (rect.Cells.All(x => x.Standable(map) && x.GetEdifice(map) == null && x.GetFirstPawn(map) == null && x.GetFirstItem(map) == null))
                {
                    spot = cell;
                    break;
                }
            }
            if (!spot.IsValid)
            {
                return false;
            }
            Thing t = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            t.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(t, spot, map, Rot4.North);
            return true;
        }

        private static void Drop(ThingDef def, int count, Map map, IntVec3 c)
        {
            if (def == null)
            {
                return;
            }
            while (count > 0)
            {
                Thing t = ThingMaker.MakeThing(def);
                t.stackCount = Math.Min(count, def.stackLimit);
                count -= t.stackCount;
                GenPlace.TryPlaceThing(t, c, map, ThingPlaceMode.Near);
            }
        }
    }
}
