using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    // Collapsible spell bar: while collapsed only the pawn's 3 most recently used spells stay,
    // plus a "Spells (N)" toggle; right-click the toggle for a quick-cast list of every spell.
    // Runs after RoM's own gizmo postfix (loadout filter included); any failure leaves the bar unchanged.
    public static class TMSpellBar
    {
        // mod setting, 1-8 (default 3)
        public static int KeepRecent => Mathf.Clamp(ModOptions.ExtendedSettings.Get.spellBarRecent, 1, 8);
        private static Texture2D icon;
        private static readonly HashSet<string> LoggedErrors = new HashSet<string>();

        internal static Texture2D Icon => icon ??= ContentFinder<Texture2D>.Get("UI/SpellBar", false) ?? BaseContent.BadTex;

        internal static void ErrorOnce(string key, string message, Exception e)
        {
            if (LoggedErrors.Add(key)) Compatibility.TM_Log.Error("SpellBar", message, e);
        }

        public static void Apply(Pawn pawn, ref IEnumerable<Gizmo> gizmos)
        {
            if (pawn == null || gizmos == null || !ModOptions.ExtendedSettings.Get.spellBar || !pawn.IsColonistPlayerControlled) return;
            var state = GameComponent_TMSpellBar.Get();
            if (state == null) return;
            state.ApplyDefault(pawn);

            var list = gizmos.ToList();
            var spells = list.OfType<Command_PawnAbility>().ToList();
            if (spells.Count <= KeepRecent)
            {
                gizmos = list;
                return;
            }

            bool expanded = state.IsExpanded(pawn);
            if (!expanded)
            {
                var keep = new HashSet<Command_PawnAbility>();
                foreach (string defName in state.Recent(pawn))
                {
                    var c = spells.FirstOrDefault(s => !keep.Contains(s) && s.pawnAbility?.Def?.defName == defName);
                    if (c != null) keep.Add(c);
                    if (keep.Count >= KeepRecent) break;
                }
                // not enough history yet: fill up in RoM's order
                foreach (var s in spells)
                {
                    if (keep.Count >= KeepRecent) break;
                    keep.Add(s);
                }
                list.RemoveAll(g => g is Command_PawnAbility c && !keep.Contains(c));
            }

            list.Add(new Command_TMSpellBar(pawn, spells, expanded));
            gizmos = list;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class TMSpellBar_GetGizmos
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            IEnumerable<Gizmo> original = __result;
            try
            {
                TMSpellBar.Apply(__instance, ref __result);
            }
            catch (Exception e)
            {
                __result = original;
                TMSpellBar.ErrorOnce("gizmos", "Spell bar failed; showing all spell buttons.", e);
            }
        }
    }

    // Remembers the spells the player clicks (also from the quick-cast list).
    [HarmonyPatch(typeof(Command_PawnAbility), nameof(Command_PawnAbility.ProcessInput))]
    public static class TMSpellBar_ProcessInput
    {
        public static void Postfix(Command __instance)
        {
            try
            {
                var cmd = __instance as Command_PawnAbility;
                Pawn pawn = cmd?.compAbilityUser?.Pawn;
                string defName = cmd?.pawnAbility?.Def?.defName;
                if (pawn == null || defName == null) return;
                GameComponent_TMSpellBar.Get()?.Used(pawn, defName);
            }
            catch (Exception e)
            {
                TMSpellBar.ErrorOnce("recent", "Spell bar could not record a used spell; skipped.", e);
            }
        }
    }

    public class Command_TMSpellBar : Command_Action
    {
        private readonly List<Command_PawnAbility> spells;

        public Command_TMSpellBar(Pawn pawn, List<Command_PawnAbility> spells, bool expanded)
        {
            this.spells = spells;
            Order = 499.5f; // just before RoM's spells (500)
            icon = TMSpellBar.Icon;
            defaultLabel = (expanded ? "TM_SpellBar_Hide" : "TM_SpellBar_Show").Translate(spells.Count);
            defaultDesc = "TM_SpellBar_Desc".Translate(TMSpellBar.KeepRecent);
            action = () => GameComponent_TMSpellBar.Get()?.SetExpanded(pawn, !expanded);
        }

        // each pawn keeps its own state: never merge the button across a multi-selection
        public override bool GroupsWith(Gizmo other) => false;

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                foreach (var s in spells)
                {
                    var cmd = s;
                    string label = (cmd.LabelCap.NullOrEmpty() ? cmd.pawnAbility?.Def?.LabelCap.ToString() : cmd.LabelCap.ToString()) ?? "?";
                    Texture2D tex = cmd.icon as Texture2D;
                    if (cmd.Disabled)
                    {
                        yield return new FloatMenuOption(label + (cmd.disabledReason.NullOrEmpty() ? "" : " (" + cmd.disabledReason + ")"), null, tex, Color.white);
                        continue;
                    }
                    yield return new FloatMenuOption(label, () =>
                    {
                        try
                        {
                            cmd.ProcessInput(Event.current);
                        }
                        catch (Exception e)
                        {
                            TMSpellBar.ErrorOnce("quickcast", "Quick-cast from the spell list failed; use the spell button.", e);
                        }
                    }, tex, Color.white);
                }
            }
        }
    }

    // Per-pawn spell bar state, saved with the game.
    public sealed class GameComponent_TMSpellBar : GameComponent
    {
        private List<string> expanded = new List<string>();
        private Dictionary<string, string> recent = new Dictionary<string, string>();
        // pawns already given the "starts expanded" default (mod setting)
        private List<string> defaulted = new List<string>();

        public GameComponent_TMSpellBar(Game game)
        {
        }

        public static GameComponent_TMSpellBar Get() => Current.Game?.GetComponent<GameComponent_TMSpellBar>();

        public bool IsExpanded(Pawn p) => p != null && expanded.Contains(p.ThingID);

        public void SetExpanded(Pawn p, bool on)
        {
            if (p == null) return;
            expanded.Remove(p.ThingID);
            if (on) expanded.Add(p.ThingID);
        }

        public List<string> Recent(Pawn p)
        {
            if (p == null || !recent.TryGetValue(p.ThingID, out string s) || s.NullOrEmpty()) return new List<string>();
            return s.Split(',').ToList();
        }

        public void ApplyDefault(Pawn p)
        {
            if (p == null || defaulted.Contains(p.ThingID)) return;
            defaulted.Add(p.ThingID);
            if (ModOptions.ExtendedSettings.Get.spellBarStartExpanded) SetExpanded(p, true);
        }

        public void Used(Pawn p, string defName)
        {
            var list = Recent(p);
            list.Remove(defName);
            list.Insert(0, defName);
            // a little spare history for spells lost later
            if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
            recent[p.ThingID] = string.Join(",", list);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref expanded, "tmSpellBarExpanded", LookMode.Value);
            Scribe_Collections.Look(ref recent, "tmSpellBarRecent", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref defaulted, "tmSpellBarDefaulted", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (expanded == null) expanded = new List<string>();
                if (recent == null) recent = new Dictionary<string, string>();
                if (defaulted == null) defaulted = new List<string>();
            }
        }
    }
}
