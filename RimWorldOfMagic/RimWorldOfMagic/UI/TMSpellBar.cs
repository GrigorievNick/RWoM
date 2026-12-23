using System;
using System.Collections.Generic;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    // Collapsible spell bar: while collapsed only the pawn's 3 most recently used spells stay,
    // plus a "Spells (N)" toggle; right-click the toggle for a quick-cast list of every spell.
    // Runs after RoM's own gizmo postfix (loadout filter included); steps aside when an explicit
    // AbilityBarLoadouts loadout is active so both systems coexist cleanly.
    [StaticConstructorOnStartup]
    public static class TMSpellBar
    {
        // mod setting, 1-8 (default 3)
        public static int KeepRecent => Mathf.Clamp(ModOptions.ExtendedSettings.Get.spellBarRecent, 1, 8);
        private static Texture2D icon;
        private static readonly HashSet<string> LoggedErrors = new HashSet<string>();

        [ThreadStatic]
        private static List<Command_PawnAbility> tmpSpells;
        [ThreadStatic]
        private static HashSet<Command_PawnAbility> tmpKeep;

        internal static Texture2D Icon => icon ??= ContentFinder<Texture2D>.Get("UI/SpellBar", false) ?? BaseContent.BadTex;

        internal static void ErrorOnce(string key, string message, Exception e)
        {
            if (LoggedErrors.Add(key)) Compatibility.TM_Log.Error("SpellBar", message, e);
        }

        public static void Apply(Pawn pawn, ref IEnumerable<Gizmo> gizmos)
        {
            if (pawn == null || gizmos == null || !pawn.IsColonistPlayerControlled) return;
            if (!(ModOptions.Settings.Instance?.enableCollapsibleSpellBar ?? true)) return;
            var profile = AbilityBarLoadouts.TryGet(pawn);
            if (profile != null && profile.EffectiveLoadoutIndex(pawn) >= 0) return;

            var state = GameComponent_TMSpellBar.Get();
            if (state == null) return;
            state.ApplyDefault(pawn);

            var all = new List<Gizmo>();
            var spells = tmpSpells ??= new List<Command_PawnAbility>();
            spells.Clear();

            foreach (var g in gizmos)
            {
                all.Add(g);
                if (g is Command_PawnAbility c) spells.Add(c);
            }

            if (spells.Count <= KeepRecent)
            {
                gizmos = all;
                spells.Clear();
                return;
            }

            bool expanded = state.IsExpanded(pawn);
            // Copy spells snapshot only for the command toggle
            var spellsForToggle = new List<Command_PawnAbility>(spells);
            spells.Clear();

            if (!expanded)
            {
                var keep = tmpKeep ??= new HashSet<Command_PawnAbility>();
                keep.Clear();
                IReadOnlyList<string> recent = state.Recent(pawn);
                for (int r = 0; r < recent.Count && keep.Count < KeepRecent; r++)
                {
                    string defName = recent[r];
                    for (int i = 0; i < spellsForToggle.Count; i++)
                    {
                        Command_PawnAbility s = spellsForToggle[i];
                        if (!keep.Contains(s) && s.pawnAbility?.Def?.defName == defName)
                        {
                            keep.Add(s);
                            break;
                        }
                    }
                }
                // not enough history yet: fill up in RoM's order
                for (int i = 0; i < spellsForToggle.Count && keep.Count < KeepRecent; i++)
                {
                    keep.Add(spellsForToggle[i]);
                }
                int write = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    Gizmo g = all[i];
                    if (g is Command_PawnAbility c && !keep.Contains(c)) continue;
                    all[write++] = g;
                }
                if (write < all.Count) all.RemoveRange(write, all.Count - write);
                keep.Clear();
            }

            all.Add(new Command_TMSpellBar(pawn, spellsForToggle, expanded));
            gizmos = all;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class TMSpellBar_GetGizmos
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.IsColonistPlayerControlled) return;
            if (!(ModOptions.Settings.Instance?.enableCollapsibleSpellBar ?? true)) return;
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
                if (pawn == null || !pawn.IsColonistPlayerControlled) return;
                string defName = cmd?.pawnAbility?.Def?.defName;
                if (defName == null) return;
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
                for (int i = 0; i < spells.Count; i++)
                {
                    var cmd = spells[i];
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

    // Per-pawn spell bar state, saved with the game (O(1) runtime caches with original save format).
    public sealed class GameComponent_TMSpellBar : GameComponent
    {
        private static readonly string[] EmptyList = Array.Empty<string>();

        private List<string> expanded = new List<string>();
        private Dictionary<string, string> recent = new Dictionary<string, string>();
        // pawns already given the "starts expanded" default (mod setting)
        private HashSet<string> defaulted = new HashSet<string>();

        private HashSet<string> expandedSet = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> recentLists = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public GameComponent_TMSpellBar(Game game)
        {
        }

        public static GameComponent_TMSpellBar Get() => Current.Game?.GetComponent<GameComponent_TMSpellBar>();

        public bool IsExpanded(Pawn p) => p != null && expandedSet.Contains(p.ThingID);

        public void SetExpanded(Pawn p, bool on)
        {
            if (p == null) return;
            string id = p.ThingID;
            if (on) expandedSet.Add(id);
            else expandedSet.Remove(id);
        }

        public IReadOnlyList<string> Recent(Pawn p)
        {
            if (p == null) return EmptyList;
            string id = p.ThingID;
            if (recentLists.TryGetValue(id, out List<string> cached)) return cached;
            if (!recent.TryGetValue(id, out string s) || s.NullOrEmpty()) return EmptyList;
            var parsed = new List<string>(s.Split(','));
            recentLists[id] = parsed;
            return parsed;
        }

        public void ApplyDefault(Pawn p)
        {
            if (p == null || !ModOptions.ExtendedSettings.Get.spellBarStartExpanded) return;
            if (!defaulted.Add(p.ThingID)) return;
            SetExpanded(p, true);
        }

        public void Used(Pawn p, string defName)
        {
            if (p == null || string.IsNullOrEmpty(defName)) return;
            string id = p.ThingID;
            if (!recentLists.TryGetValue(id, out List<string> list))
            {
                list = recent.TryGetValue(id, out string s) && !s.NullOrEmpty()
                    ? new List<string>(s.Split(','))
                    : new List<string>(8);
                recentLists[id] = list;
            }
            list.Remove(defName);
            list.Insert(0, defName);
            // a little spare history for spells lost later
            if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
            recent[id] = string.Join(",", list);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                expanded = new List<string>(expandedSet);
            }
            Scribe_Collections.Look(ref expanded, "tmSpellBarExpanded", LookMode.Value);
            Scribe_Collections.Look(ref recent, "tmSpellBarRecent", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref defaulted, "tmSpellBarDefaulted", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                expanded ??= new List<string>();
                recent ??= new Dictionary<string, string>();
                defaulted ??= new HashSet<string>();
                expandedSet = new HashSet<string>(expanded, StringComparer.Ordinal);
                recentLists.Clear();
            }
        }
    }
}
