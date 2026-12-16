using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public sealed class AbilityBarLoadout : IExposable
    {
        public string Name = "Loadout";
        public HashSet<string> Abilities = new HashSet<string>(StringComparer.Ordinal);

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name", "Loadout");
            Scribe_Collections.Look(ref Abilities, "abilities", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (string.IsNullOrWhiteSpace(Name)) Name = "Loadout";
                if (Abilities == null) Abilities = new HashSet<string>(StringComparer.Ordinal);
            }
        }
    }

    public sealed class AbilityBarProfile : IExposable
    {
        public HashSet<string> HiddenAbilities = new HashSet<string>(StringComparer.Ordinal);
        public List<AbilityBarLoadout> Loadouts = new List<AbilityBarLoadout>();
        public int ActiveLoadoutIndex = -1;
        // -2 = disabled (follow manual ActiveLoadoutIndex), -1 = All visible, 0..N-1 = specific loadout
        public int DraftedLoadoutIndex = -2;
        public int UndraftedLoadoutIndex = -2;

        public bool IsEmpty =>
            (HiddenAbilities == null || HiddenAbilities.Count == 0)
            && (Loadouts == null || Loadouts.Count == 0)
            && ActiveLoadoutIndex < 0
            && DraftedLoadoutIndex < -1
            && UndraftedLoadoutIndex < -1;

        public static string CanonicalKey(AbilityUser.AbilityDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return null;
            return TM_Calc.BaseAbilityDefName(def.defName);
        }

        public int EffectiveLoadoutIndex(Pawn pawn)
        {
            int count = Loadouts?.Count ?? 0;
            if (pawn != null)
            {
                if (pawn.Drafted && DraftedLoadoutIndex >= -1 && DraftedLoadoutIndex < count)
                    return DraftedLoadoutIndex;
                if (!pawn.Drafted && UndraftedLoadoutIndex >= -1 && UndraftedLoadoutIndex < count)
                    return UndraftedLoadoutIndex;
            }
            return (ActiveLoadoutIndex >= 0 && ActiveLoadoutIndex < count) ? ActiveLoadoutIndex : -1;
        }

        public bool ShouldShow(AbilityUser.AbilityDef def) => ShouldShow(CanonicalKey(def));

        public bool ShouldShow(string baseDefName) => ShouldShowFor(null, baseDefName);

        public bool ShouldShowFor(Pawn pawn, AbilityUser.AbilityDef def) => ShouldShowFor(pawn, CanonicalKey(def));

        public bool ShouldShowFor(Pawn pawn, string baseDefName)
        {
            if (string.IsNullOrEmpty(baseDefName)) return true;
            int idx = EffectiveLoadoutIndex(pawn);
            if (Loadouts != null && idx >= 0 && idx < Loadouts.Count)
            {
                var active = Loadouts[idx];
                return active?.Abilities != null && active.Abilities.Contains(baseDefName);
            }
            return HiddenAbilities == null || !HiddenAbilities.Contains(baseDefName);
        }

        public bool IsHidden(string baseDefName) =>
            !string.IsNullOrEmpty(baseDefName) && HiddenAbilities != null && HiddenAbilities.Contains(baseDefName);

        public void SetHidden(string baseDefName, bool hidden)
        {
            if (string.IsNullOrEmpty(baseDefName)) return;
            HiddenAbilities ??= new HashSet<string>(StringComparer.Ordinal);
            if (hidden) HiddenAbilities.Add(baseDefName);
            else HiddenAbilities.Remove(baseDefName);
        }

        public void ClearHidden()
        {
            HiddenAbilities?.Clear();
        }

        public int CreateLoadout(string name, IEnumerable<string> initialAbilities = null)
        {
            Loadouts ??= new List<AbilityBarLoadout>();
            var loadout = new AbilityBarLoadout
            {
                Name = string.IsNullOrWhiteSpace(name) ? ("Loadout " + (Loadouts.Count + 1)) : name.Trim(),
                Abilities = new HashSet<string>(StringComparer.Ordinal)
            };
            if (initialAbilities != null)
            {
                foreach (var key in initialAbilities)
                {
                    if (!string.IsNullOrEmpty(key)) loadout.Abilities.Add(key);
                }
            }
            Loadouts.Add(loadout);
            return Loadouts.Count - 1;
        }

        public void DeleteLoadout(int index)
        {
            if (Loadouts == null || index < 0 || index >= Loadouts.Count) return;
            Loadouts.RemoveAt(index);
            if (ActiveLoadoutIndex == index) ActiveLoadoutIndex = -1;
            else if (ActiveLoadoutIndex > index) ActiveLoadoutIndex--;
            if (DraftedLoadoutIndex == index) DraftedLoadoutIndex = -2;
            else if (DraftedLoadoutIndex > index) DraftedLoadoutIndex--;
            if (UndraftedLoadoutIndex == index) UndraftedLoadoutIndex = -2;
            else if (UndraftedLoadoutIndex > index) UndraftedLoadoutIndex--;
        }

        public void SetLoadoutAbility(int index, string baseDefName, bool included)
        {
            if (Loadouts == null || index < 0 || index >= Loadouts.Count || string.IsNullOrEmpty(baseDefName)) return;
            Loadouts[index].Abilities ??= new HashSet<string>(StringComparer.Ordinal);
            if (included) Loadouts[index].Abilities.Add(baseDefName);
            else Loadouts[index].Abilities.Remove(baseDefName);
        }

        public void SelectLoadout(int index)
        {
            if (Loadouts == null || index < 0 || index >= Loadouts.Count) ActiveLoadoutIndex = -1;
            else ActiveLoadoutIndex = index;
        }

        public void CycleLoadout()
        {
            if (Loadouts == null || Loadouts.Count == 0)
            {
                ActiveLoadoutIndex = -1;
                return;
            }
            ActiveLoadoutIndex++;
            if (ActiveLoadoutIndex >= Loadouts.Count) ActiveLoadoutIndex = -1;
        }

        public void ExposeData()
        {
            Scribe_Collections.Look(ref HiddenAbilities, "hiddenAbilities", LookMode.Value);
            Scribe_Collections.Look(ref Loadouts, "loadouts", LookMode.Deep);
            Scribe_Values.Look(ref ActiveLoadoutIndex, "activeLoadoutIndex", -1);
            Scribe_Values.Look(ref DraftedLoadoutIndex, "draftedLoadoutIndex", -2);
            Scribe_Values.Look(ref UndraftedLoadoutIndex, "undraftedLoadoutIndex", -2);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                HiddenAbilities ??= new HashSet<string>(StringComparer.Ordinal);
                Loadouts ??= new List<AbilityBarLoadout>();
                Loadouts.RemoveAll(l => l == null);
                if (ActiveLoadoutIndex < -1 || ActiveLoadoutIndex >= Loadouts.Count) ActiveLoadoutIndex = -1;
                if (DraftedLoadoutIndex < -2 || DraftedLoadoutIndex >= Loadouts.Count) DraftedLoadoutIndex = -2;
                if (UndraftedLoadoutIndex < -2 || UndraftedLoadoutIndex >= Loadouts.Count) UndraftedLoadoutIndex = -2;
            }
        }
    }

    public static class AbilityBarLoadouts
    {
        public static AbilityBarProfile TryGet(Pawn pawn)
            => pawn?.GetCompAbilityUserMagic()?.abilityBarProfile;

        public static AbilityBarProfile GetOrCreate(Pawn pawn)
        {
            var comp = pawn?.GetCompAbilityUserMagic();
            if (comp == null) return null;
            return comp.abilityBarProfile ??= new AbilityBarProfile();
        }

        public static List<TMAbilityDef> GetPawnAbilities(Pawn pawn)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<TMAbilityDef>();
            if (pawn == null) return list;

            void Collect(CompAbilityUser comp)
            {
                var powers = comp?.AbilityData?.Powers;
                if (powers == null) return;
                for (int i = 0; i < powers.Count; i++)
                {
                    if (powers[i]?.Def is TMAbilityDef def)
                    {
                        string key = AbilityBarProfile.CanonicalKey(def);
                        if (!string.IsNullOrEmpty(key) && seen.Add(key))
                        {
                            list.Add(def);
                        }
                    }
                }
            }

            Collect(pawn.GetCompAbilityUserMagic());
            Collect(pawn.GetCompAbilityUserMight());
            list.Sort((a, b) => string.Compare(a.LabelCap.ToString(), b.LabelCap.ToString(), StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

        public static IEnumerable<Gizmo> FilterAndAppend(IEnumerable<Gizmo> gizmos, Pawn pawn)
        {
            if (gizmos == null) yield break;
            var profile = TryGet(pawn);
            bool singleSelected = Compatibility.PerspectiveShiftCompat.IsSingleSelectedOrActiveAvatar(pawn);
            int abilitySlot = 0;

            foreach (var g in gizmos)
            {
                if (g is Command_PawnAbility cmd
                    && cmd.verb is Verb_UseAbility verb
                    && verb.Ability?.Def is TMAbilityDef tmDef)
                {
                    if (profile != null && !profile.IsEmpty && !profile.ShouldShowFor(pawn, tmDef))
                    {
                        continue;
                    }
                    if (singleSelected)
                    {
                        Hud.TMAbilityBarOverlay.AssignSlotHotkey(cmd, abilitySlot);
                        abilitySlot++;
                    }
                }
                yield return g;
            }

            if (!singleSelected) yield break;
            if (!TM_Calc.IsMagicUser(pawn) && !TM_Calc.IsMightUser(pawn)) yield break;

            var activeLabel = GetActiveButtonLabel(profile, pawn);
            yield return new Command_Action
            {
                Order = 66,
                defaultLabel = activeLabel,
                defaultDesc = "TM_AbilityBar_Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Buttons/OpenStatsReport", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    var p = GetOrCreate(pawn);
                    if (p == null) return;
                    if (Event.current != null && Event.current.shift && p.Loadouts.Count > 0)
                    {
                        p.CycleLoadout();
                        return;
                    }
                    if (p.Loadouts.Count == 0)
                    {
                        Find.WindowStack.Add(new Window_AbilityBarLoadouts(pawn));
                        return;
                    }
                    var menu = new List<FloatMenuOption>
                    {
                        new FloatMenuOption(
                            (p.ActiveLoadoutIndex < 0 ? "✓ " : "") + "TM_AbilityBar_All".Translate(),
                            () => p.SelectLoadout(-1))
                    };
                    for (int i = 0; i < p.Loadouts.Count; i++)
                    {
                        int idx = i;
                        string prefix = p.ActiveLoadoutIndex == idx ? "✓ " : "";
                        menu.Add(new FloatMenuOption(prefix + p.Loadouts[idx].Name, () => p.SelectLoadout(idx)));
                    }
                    menu.Add(new FloatMenuOption("TM_AbilityBar_Configure".Translate(), () => Find.WindowStack.Add(new Window_AbilityBarLoadouts(pawn))));
                    Find.WindowStack.Add(new FloatMenu(menu));
                }
            };
        }

        private static string GetActiveButtonLabel(AbilityBarProfile profile, Pawn pawn)
        {
            if (profile != null)
            {
                int idx = profile.EffectiveLoadoutIndex(pawn);
                if (idx >= 0 && idx < profile.Loadouts.Count)
                    return profile.Loadouts[idx].Name;
            }
            return "TM_AbilityBar_Button".Translate();
        }
    }

    public sealed class Window_AbilityBarLoadouts : Window
    {
        private readonly Pawn pawn;
        private int editingIndex = -1;
        private Vector2 scrollPosition = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(560f, 560f);

        public Window_AbilityBarLoadouts(Pawn pawn)
        {
            this.pawn = pawn;
            base.closeOnCancel = true;
            base.doCloseButton = true;
            base.doCloseX = true;
            base.absorbInputAroundWindow = true;
            base.forcePause = true;
            var profile = AbilityBarLoadouts.TryGet(pawn);
            if (profile != null && profile.ActiveLoadoutIndex >= 0 && profile.ActiveLoadoutIndex < profile.Loadouts.Count)
            {
                editingIndex = profile.ActiveLoadoutIndex;
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            var profile = AbilityBarLoadouts.GetOrCreate(pawn);
            if (profile == null) return;
            if (editingIndex >= profile.Loadouts.Count) editingIndex = -1;

            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 32f), "TM_AbilityBar_Title".Translate(pawn.LabelShortCap));
            y += 36f;

            // Loadout selector row
            Text.Font = GameFont.Small;
            float x = inRect.x;
            float tabH = 28f;
            void DrawTab(string label, bool selected, Action onClick)
            {
                float w = Mathf.Max(80f, Text.CalcSize(label).x + 20f);
                if (x + w > inRect.xMax)
                {
                    x = inRect.x;
                    y += tabH + 4f;
                }
                Rect r = new Rect(x, y, w, tabH);
                if (selected) GUI.color = new Color(0.6f, 0.9f, 1f);
                if (Widgets.ButtonText(r, label)) onClick();
                GUI.color = Color.white;
                x += w + 6f;
            }

            DrawTab("TM_AbilityBar_All".Translate(), editingIndex < 0, () => editingIndex = -1);
            for (int i = 0; i < profile.Loadouts.Count; i++)
            {
                int idx = i;
                string name = profile.Loadouts[idx].Name + (profile.ActiveLoadoutIndex == idx ? " *" : "");
                DrawTab(name, editingIndex == idx, () => editingIndex = idx);
            }
            if (profile.Loadouts.Count < 6)
            {
                DrawTab("+ " + "TM_AbilityBar_New".Translate(), false, () =>
                {
                    var visible = AbilityBarLoadouts.GetPawnAbilities(pawn)
                        .Select(AbilityBarProfile.CanonicalKey)
                        .Where(k => !profile.IsHidden(k));
                    editingIndex = profile.CreateLoadout("TM_AbilityBar_DefaultName".Translate(profile.Loadouts.Count + 1), visible);
                });
            }

            y += tabH + 8f;

            // Draft / Undraft Auto-Loadout selectors
            if (profile.Loadouts.Count > 0)
            {
                string AutoLabel(int idx)
                {
                    if (idx == -1) return "TM_AbilityBar_All".Translate().Resolve();
                    if (idx >= 0 && idx < profile.Loadouts.Count) return profile.Loadouts[idx].Name;
                    return "TM_AbilityBar_AutoOff".CanTranslate() ? "TM_AbilityBar_AutoOff".Translate().Resolve() : "Manual";
                }

                void OpenAutoMenu(Action<int> setter)
                {
                    var opts = new List<FloatMenuOption>
                    {
                        new FloatMenuOption(AutoLabel(-2), () => setter(-2)),
                        new FloatMenuOption(AutoLabel(-1), () => setter(-1))
                    };
                    for (int i = 0; i < profile.Loadouts.Count; i++)
                    {
                        int li = i;
                        opts.Add(new FloatMenuOption(profile.Loadouts[li].Name, () => setter(li)));
                    }
                    Find.WindowStack.Add(new FloatMenu(opts));
                }

                float halfW = (inRect.width - 8f) * 0.5f;
                string draftPrefix = "TM_AbilityBar_AutoDrafted".CanTranslate()
                    ? "TM_AbilityBar_AutoDrafted".Translate().Resolve()
                    : "Drafted";
                string undraftPrefix = "TM_AbilityBar_AutoUndrafted".CanTranslate()
                    ? "TM_AbilityBar_AutoUndrafted".Translate().Resolve()
                    : "Undrafted";
                if (Widgets.ButtonText(new Rect(inRect.x, y, halfW, 26f), $"{draftPrefix}: {AutoLabel(profile.DraftedLoadoutIndex)}"))
                    OpenAutoMenu(v => profile.DraftedLoadoutIndex = v);
                if (Widgets.ButtonText(new Rect(inRect.x + halfW + 8f, y, halfW, 26f), $"{undraftPrefix}: {AutoLabel(profile.UndraftedLoadoutIndex)}"))
                    OpenAutoMenu(v => profile.UndraftedLoadoutIndex = v);
                y += 32f;
            }

            // Mode controls
            if (editingIndex < 0)
            {
                Rect activateRect = new Rect(inRect.x, y, 170f, 28f);
                if (profile.ActiveLoadoutIndex >= 0 && Widgets.ButtonText(activateRect, "TM_AbilityBar_UseAll".Translate()))
                {
                    profile.SelectLoadout(-1);
                }
                Rect showAllRect = new Rect(inRect.xMax - 140f, y, 140f, 28f);
                if (profile.HiddenAbilities.Count > 0 && Widgets.ButtonText(showAllRect, "TM_AbilityBar_ShowAll".Translate()))
                {
                    profile.ClearHidden();
                }
                y += 34f;
            }
            else
            {
                var loadout = profile.Loadouts[editingIndex];
                Rect nameRect = new Rect(inRect.x, y, 220f, 28f);
                loadout.Name = Widgets.TextField(nameRect, loadout.Name);

                Rect useRect = new Rect(nameRect.xMax + 8f, y, 140f, 28f);
                bool isActive = profile.ActiveLoadoutIndex == editingIndex;
                if (isActive) GUI.color = Color.green;
                if (Widgets.ButtonText(useRect, isActive ? "TM_AbilityBar_Active".Translate() : "TM_AbilityBar_Activate".Translate()))
                {
                    profile.SelectLoadout(editingIndex);
                }
                GUI.color = Color.white;

                Rect delRect = new Rect(inRect.xMax - 110f, y, 110f, 28f);
                GUI.color = new Color(1f, 0.55f, 0.55f);
                if (Widgets.ButtonText(delRect, "TM_AbilityBar_Delete".Translate()))
                {
                    profile.DeleteLoadout(editingIndex);
                    editingIndex = -1;
                    GUI.color = Color.white;
                    return;
                }
                GUI.color = Color.white;
                y += 34f;
            }

            // Ability list
            var abilities = AbilityBarLoadouts.GetPawnAbilities(pawn);
            float bottomReserve = 48f;
            Rect listOuter = new Rect(inRect.x, y, inRect.width, Mathf.Max(100f, inRect.yMax - y - bottomReserve));
            float rowH = 30f;
            Rect listInner = new Rect(0f, 0f, listOuter.width - 16f, Mathf.Max(listOuter.height, abilities.Count * (rowH + 2f) + 6f));

            Widgets.BeginScrollView(listOuter, ref scrollPosition, listInner);
            float rowY = 0f;
            for (int i = 0; i < abilities.Count; i++)
            {
                var def = abilities[i];
                string key = AbilityBarProfile.CanonicalKey(def);
                Rect row = new Rect(0f, rowY, listInner.width, rowH);
                if (i % 2 == 1) Widgets.DrawLightHighlight(row);

                if (def.uiIcon != null)
                {
                    GUI.DrawTexture(new Rect(row.x + 4f, row.y + 3f, 24f, 24f), def.uiIcon);
                }

                Rect labelRect = new Rect(row.x + 34f, row.y + 4f, row.width - 74f, rowH - 6f);
                Widgets.Label(labelRect, def.LabelCap);

                bool shown = editingIndex < 0
                    ? !profile.IsHidden(key)
                    : profile.Loadouts[editingIndex].Abilities.Contains(key);
                bool next = shown;
                Widgets.Checkbox(new Vector2(row.xMax - 30f, row.y + 3f), ref next);
                if (next != shown)
                {
                    if (editingIndex < 0) profile.SetHidden(key, !next);
                    else profile.SetLoadoutAbility(editingIndex, key, next);
                }

                rowY += rowH + 2f;
            }
            Widgets.EndScrollView();
        }
    }
}
