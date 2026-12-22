using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public partial class Window_TMGrimoire
    {
        internal sealed partial class PathGuide
        {
            private struct NavState
            {
                public WikiSection Section;
                public string EntryId;
                public string Filter;
            }

            private WikiSection section;
            private string query = "";
            private string activeFilter = "All";
            private List<WikiEntry> catalog, matches;
            private WikiEntry selected;
            private int selectedRankIndex;
            private InitiationStage selectedClassStage = InitiationStage.Foundation;
            private Vector2 listScroll, detailScroll;

            // History stacks for Back/Forward navigation
            private readonly Stack<NavState> backStack = new Stack<NavState>();
            private readonly Stack<NavState> forwardStack = new Stack<NavState>();
            private readonly Hud.TM_SpellRehearsalState wikiRehearsal = new Hud.TM_SpellRehearsalState();

            // Interactive simulator states (Mechanics articles)
            private float simBaseHeal = 20f;
            private float simFatigue = 0f;
            private int simCasts = 0;
            private float simTotalHealed = 0f;
            private float simLastHealed = 0f;
            private float simLastMult = 1f;
            private bool simManaAllergy = true;
            private int simVatDays = 10;
            private float simAetherDensity = 135f;
            private int simAetherImpurity = 0;
            private int simImplantTier = 1;
            private int simRuneRank = 4;
            private bool simCrystalOvercharge = true;

            internal void NavigateTo(WikiSection nextSection, string targetId, bool pushHistory = true)
            {
                if (pushHistory)
                {
                    backStack.Push(new NavState { Section = section, EntryId = selected?.Id, Filter = activeFilter });
                    forwardStack.Clear();
                }
                SelectSection(nextSection, pushHistory: false);
                if (nextSection != WikiSection.Path)
                {
                    EnsureCatalog();
                    if (!string.IsNullOrEmpty(targetId))
                    {
                        var found = catalog.FirstOrDefault(e => string.Equals(e.Id, targetId, StringComparison.OrdinalIgnoreCase))
                            ?? catalog.FirstOrDefault(e => e.Title.Equals(targetId, StringComparison.OrdinalIgnoreCase));
                        if (found != null)
                        {
                            SelectEntry(found);
                        }
                    }
                }
            }

            private void GoBack()
            {
                if (backStack.Count == 0) return;
                forwardStack.Push(new NavState { Section = section, EntryId = selected?.Id, Filter = activeFilter });
                var prev = backStack.Pop();
                RestoreNav(prev);
            }

            private void GoForward()
            {
                if (forwardStack.Count == 0) return;
                backStack.Push(new NavState { Section = section, EntryId = selected?.Id, Filter = activeFilter });
                var next = forwardStack.Pop();
                RestoreNav(next);
            }

            private void RestoreNav(NavState state)
            {
                SelectSection(state.Section, pushHistory: false);
                activeFilter = string.IsNullOrEmpty(state.Filter) ? "All" : state.Filter;
                if (state.Section != WikiSection.Path)
                {
                    EnsureCatalog();
                    RebuildMatches();
                    if (!string.IsNullOrEmpty(state.EntryId))
                    {
                        var found = matches.FirstOrDefault(e => e.Id == state.EntryId)
                            ?? catalog.FirstOrDefault(e => e.Id == state.EntryId);
                        if (found != null) SelectEntry(found);
                    }
                }
            }

            private void SelectSection(WikiSection next, bool pushHistory = true)
            {
                if (pushHistory && section != next)
                {
                    backStack.Push(new NavState { Section = section, EntryId = selected?.Id, Filter = activeFilter });
                    forwardStack.Clear();
                }
                section = next;
                query = "";
                activeFilter = "All";
                catalog = matches = null;
                selected = null;
                selectedRankIndex = 0;
                selectedClassStage = InitiationStage.Foundation;
                listScroll = detailScroll = Vector2.zero;
            }

            private void SelectEntry(WikiEntry entry)
            {
                selected = entry;
                selectedRankIndex = 0;
                selectedClassStage = InitiationStage.Foundation;
                detailScroll = Vector2.zero;
            }

            private void DrawSections(Rect area)
            {
                bool showPath = ClassProgressionFeature.Enabled;
                var tabs = new List<(WikiSection sec, string key)>();
                if (showPath) tabs.Add((WikiSection.Path, "TM_WikiTab_Path"));
                tabs.Add((WikiSection.Classes, "TM_WikiTab_Classes"));
                tabs.Add((WikiSection.Spells, "TM_WikiTab_Spells"));
                tabs.Add((WikiSection.Martial, "TM_WikiTab_Martial"));
                tabs.Add((WikiSection.Bestiary, "TM_WikiTab_Bestiary"));
                tabs.Add((WikiSection.Mechanics, "TM_WikiTab_Mechanics"));

                float width = (area.width + 4f) / tabs.Count;
                for (int i = 0; i < tabs.Count; i++)
                {
                    var (sec, key) = tabs[i];
                    var button = new Rect(area.x + i * width, area.y, width - 4f, area.height);
                    if (Widgets.ButtonText(button, key.Translate()) && section != sec)
                        SelectSection(sec);
                    if (section == sec)
                        Widgets.DrawBoxSolid(new Rect(button.x, button.yMax - 2.5f, button.width, 2.5f), Utils.TMIsekaiUI.HeaderGold);
                }
            }

            private string[] FiltersForSection()
            {
                switch (section)
                {
                    case WikiSection.Classes: return new[] { "All", "Magic", "Might", "Hybrid", "MyPawn" };
                    case WikiSection.Spells: return new[] { "All", "Learned", "Scrolls", "Novice", "Odyssey" };
                    case WikiSection.Martial: return new[] { "All", "Learned", "Stamina", "Passive" };
                    case WikiSection.Bestiary: return new[] { "All", "Golems", "Summons", "Hostile" };
                    case WikiSection.Mechanics: return new[] { "All", "Core", "Aether", "Crafting", "Odyssey", "DLC", "Interactive" };
                    default: return new[] { "All" };
                }
            }

            private void EnsureCatalog()
            {
                if (catalog != null) return;
                catalog = section switch
                {
                    WikiSection.Classes => GrimoireWikiBuilder.BuildClasses(Pawn),
                    WikiSection.Spells => GrimoireWikiBuilder.BuildSpells(Pawn),
                    WikiSection.Martial => GrimoireWikiBuilder.BuildMartial(Pawn),
                    WikiSection.Bestiary => GrimoireWikiBuilder.BuildBestiary(Pawn),
                    WikiSection.Mechanics => GrimoireWikiBuilder.BuildMechanics(Pawn),
                    _ => new List<WikiEntry>()
                };
                RebuildMatches();
            }

            private void RebuildMatches()
            {
                if (catalog == null) { matches = new List<WikiEntry>(); return; }
                string needle = (query ?? "").Trim();
                matches = catalog.Where(e =>
                {
                    if (activeFilter != "All")
                    {
                        bool tagHit = e.Tags != null && e.Tags.Contains(activeFilter);
                        bool catHit = string.Equals(e.Category, activeFilter, StringComparison.OrdinalIgnoreCase);
                        if (!tagHit && !catHit) return false;
                    }
                    if (needle.Length == 0) return true;
                    return (e.Title != null && e.Title.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0)
                        || (e.Subtitle != null && e.Subtitle.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0)
                        || (e.Body != null && e.Body.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0)
                        || (e.ClassAbilities != null && e.ClassAbilities.Any(ca => ca?.Ability != null
                            && ca.Ability.LabelCap.ToString().IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0));
                }).ToList();

                if (selected == null || !matches.Contains(selected))
                    SelectEntry(matches.FirstOrDefault());
                listScroll = Vector2.zero;
            }

            private void DrawCatalog(Rect area)
            {
                EnsureCatalog();

                // Row 1: Search bar + Clear button + Match count
                string searchLabel = "TM_WikiSearch".Translate();
                float labelW = Text.CalcSize(searchLabel).x + 8f;
                Widgets.Label(new Rect(area.x, area.y + 4f, labelW, 28f), searchLabel);

                float countW = 72f;
                float clearW = 28f;
                Rect fieldRect = new Rect(area.x + labelW, area.y, area.width - labelW - countW - clearW - 10f, 28f);
                string term = Widgets.TextField(fieldRect, query);
                if (term != query)
                {
                    query = term;
                    RebuildMatches();
                }

                if (Widgets.ButtonText(new Rect(fieldRect.xMax + 4f, area.y, clearW, 28f), "×") && query.Length > 0)
                {
                    query = "";
                    RebuildMatches();
                }

                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = TextGray;
                Widgets.Label(new Rect(area.xMax - countW, area.y, countW, 28f),
                    "TM_WikiMatchesCount".Translate(matches.Count, catalog.Count));
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;

                // Row 2: Filter chips
                float chipY = area.y + 34f;
                float chipX = area.x;
                foreach (string f in FiltersForSection())
                {
                    string fLabel = ("TM_WikiFilter_" + f).Translate();
                    float cw = Mathf.Max(64f, Text.CalcSize(fLabel).x + 18f);
                    var chipRect = new Rect(chipX, chipY, cw, 24f);
                    bool isActive = activeFilter == f;
                    Widgets.DrawBoxSolid(chipRect, isActive ? new Color(0.24f, 0.38f, 0.52f, 0.95f) : new Color(0.12f, 0.14f, 0.18f, 0.85f));
                    if (isActive) Widgets.DrawBoxSolid(new Rect(chipRect.x, chipRect.yMax - 2f, chipRect.width, 2f), Utils.TMIsekaiUI.HeaderGold);
                    Widgets.DrawHighlightIfMouseover(chipRect);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Text.Font = GameFont.Tiny;
                    GUI.color = isActive ? Utils.TMIsekaiUI.LabelGold : Color.white;
                    Widgets.Label(chipRect, fLabel);
                    GUI.color = Color.white;
                    Text.Font = GameFont.Small;
                    Text.Anchor = TextAnchor.UpperLeft;
                    if (Widgets.ButtonInvisible(chipRect) && activeFilter != f)
                    {
                        activeFilter = f;
                        RebuildMatches();
                    }
                    chipX += cw + 5f;
                }

                area.yMin += 66f;
                if (selected == null)
                {
                    Widgets.Label(area, "TM_WikiEmpty".Translate());
                    return;
                }

                // Left list panel
                float leftW = Mathf.Floor(area.width * 0.33f);
                var leftOuter = new Rect(area.x, area.y, leftW, area.height);
                Utils.TMIsekaiUI.Panel(leftOuter);
                var left = leftOuter.ContractedBy(6f);

                const float rowHeight = 46f;
                var listRect = new Rect(0f, 0f, left.width - 16f, matches.Count * rowHeight);
                Widgets.BeginScrollView(left, ref listScroll, listRect);
                try
                {
                    int first = Mathf.Max(0, Mathf.FloorToInt(listScroll.y / rowHeight));
                    int end = Mathf.Min(matches.Count, Mathf.CeilToInt((listScroll.y + left.height) / rowHeight) + 1);
                    for (int i = first; i < end; i++)
                    {
                        var row = new Rect(0f, i * rowHeight, listRect.width, rowHeight - 2f);
                        var entry = matches[i];
                        bool isSel = entry == selected;
                        if (isSel) Widgets.DrawBoxSolid(row, new Color(0.20f, 0.32f, 0.46f, 0.75f));
                        else if (i % 2 == 1) Widgets.DrawBoxSolid(row, new Color(1f, 1f, 1f, 0.03f));
                        Widgets.DrawHighlightIfMouseover(row);

                        float tx = row.x + 6f;
                        if (entry.Icon != null)
                        {
                            Widgets.ThingIcon(new Rect(tx, row.y + 5f, 34f, 34f), entry.Icon);
                            tx += 40f;
                        }
                        else if (entry.Ability?.uiIcon != null)
                        {
                            Widgets.DrawTextureFitted(new Rect(tx, row.y + 5f, 34f, 34f), entry.Ability.uiIcon, 1f);
                            tx += 40f;
                        }

                        float tw = row.xMax - tx - 6f;
                        GUI.color = isSel ? Utils.TMIsekaiUI.LabelGold : Color.white;
                        Widgets.Label(new Rect(tx, row.y + 3f, tw, 22f), entry.Title.Truncate(tw));
                        if (!string.IsNullOrEmpty(entry.Subtitle))
                        {
                            Text.Font = GameFont.Tiny;
                            GUI.color = entry.LearnedByPawn ? new Color(0.55f, 0.88f, 0.60f) : TextGray;
                            Widgets.Label(new Rect(tx, row.y + 24f, tw, 18f), entry.Subtitle.Truncate(tw));
                            Text.Font = GameFont.Small;
                        }
                        GUI.color = Color.white;
                        TooltipHandler.TipRegion(row, entry.Title);
                        if (Widgets.ButtonInvisible(row)) SelectEntry(entry);
                    }
                }
                finally { Widgets.EndScrollView(); }

                // Right detail panel
                var rightOuter = new Rect(leftOuter.xMax + 10f, area.y, area.xMax - leftOuter.xMax - 10f, area.height);
                Utils.TMIsekaiUI.Panel(rightOuter);
                var right = rightOuter.ContractedBy(10f);
                DrawEntryDetail(right, selected);
            }

            private void DrawEntryDetail(Rect right, WikiEntry entry)
            {
                float w = right.width - 18f;
                var blocks = new List<(float height, Action<Rect> draw)>();
                float totalH = 0f;

                void AddBlock(float h, Action<Rect> draw)
                {
                    blocks.Add((h, draw));
                    totalH += h + 10f;
                }

                // 1. Header block (Icon + Title + Subtitle + Live Pawn Badge + InfoCard button)
                bool hasIcon = entry.Icon != null || entry.Ability?.uiIcon != null;
                float headerH = 56f;
                AddBlock(headerH, r =>
                {
                    float tx = r.x;
                    if (entry.Icon != null)
                    {
                        Widgets.ThingIcon(new Rect(r.x, r.y + 2f, 50f, 50f), entry.Icon);
                        tx += 58f;
                    }
                    else if (entry.Ability?.uiIcon != null)
                    {
                        Widgets.DrawTextureFitted(new Rect(r.x, r.y + 2f, 50f, 50f), entry.Ability.uiIcon, 1f);
                        tx += 58f;
                    }

                    float rightBtnW = entry.Icon != null ? 114f : 0f;
                    Text.Font = GameFont.Medium;
                    GUI.color = Utils.TMIsekaiUI.HeaderGold;
                    Widgets.Label(new Rect(tx, r.y, r.xMax - tx - rightBtnW - 6f, 30f), entry.Title);
                    Text.Font = GameFont.Small;
                    GUI.color = entry.LearnedByPawn ? new Color(0.55f, 0.90f, 0.60f) : TextGray;
                    if (!string.IsNullOrEmpty(entry.Subtitle))
                        Widgets.Label(new Rect(tx, r.y + 30f, r.xMax - tx - rightBtnW - 6f, 22f), entry.Subtitle);
                    GUI.color = Color.white;

                    if (entry.Icon != null)
                    {
                        if (Widgets.ButtonText(new Rect(r.xMax - rightBtnW, r.y + 10f, rightBtnW, 28f), "ⓘ " + "TM_WikiInfoCard".Translate()))
                            Find.WindowStack.Add(new Dialog_InfoCard(entry.Icon));
                    }
                });

                // Mana Allergy warning banner on magic spells/classes if pawn has Mana Allergy
                if (Pawn != null && ManaAllergy.HasManaAllergy(Pawn)
                    && (section == WikiSection.Spells || (section == WikiSection.Classes && entry.Category == "Magic")))
                {
                    AddBlock(28f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.42f, 0.12f, 0.12f, 0.85f));
                        Text.Anchor = TextAnchor.MiddleCenter;
                        GUI.color = new Color(1f, 0.72f, 0.72f);
                        Widgets.Label(r, "⚠ " + "TM_WikiBlockedByManaAllergy".Translate());
                        GUI.color = Color.white;
                        Text.Anchor = TextAnchor.UpperLeft;
                    });
                }

                // 2. Interactive Ability Rank Inspector (Spells & Martial)
                if (entry.Ability != null && entry.Ranks != null && entry.Ranks.Count > 0)
                {
                    selectedRankIndex = Mathf.Clamp(selectedRankIndex, 0, entry.Ranks.Count - 1);
                    var rankDef = entry.Ranks[selectedRankIndex];
                    string rankDesc = rankDef.description ?? "";
                    float rankDescH = selectedRankIndex > 0 && !string.IsNullOrEmpty(rankDesc)
                        ? Text.CalcHeight(rankDesc, w - 20f) + 8f : 0f;
                    float inspectorH = 26f + (entry.Ranks.Count > 1 ? 30f : 0f) + 58f + rankDescH + 12f;

                    AddBlock(inspectorH, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.85f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 1f), Utils.TMIsekaiUI.Divider);
                        var inner = r.ContractedBy(8f);
                        float iy = inner.y;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, iy, inner.width, 18f), "TM_WikiRankInspector".Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        iy += 20f;

                        if (entry.Ranks.Count > 1)
                        {
                            float rw = Mathf.Min(92f, (inner.width - (entry.Ranks.Count - 1) * 4f) / entry.Ranks.Count);
                            for (int i = 0; i < entry.Ranks.Count; i++)
                            {
                                string rl = i == 0 ? "TM_WikiRankBase".Translate().ToString()
                                    : i == 1 ? "I" : i == 2 ? "II" : i == 3 ? "III" : "Rank " + i;
                                var rb = new Rect(inner.x + i * (rw + 4f), iy, rw, 24f);
                                bool active = i == selectedRankIndex;
                                Widgets.DrawBoxSolid(rb, active ? new Color(0.26f, 0.42f, 0.58f, 0.95f) : new Color(0.14f, 0.16f, 0.22f, 0.9f));
                                if (active) Widgets.DrawBoxSolid(new Rect(rb.x, rb.yMax - 2f, rb.width, 2f), Utils.TMIsekaiUI.HeaderGold);
                                Text.Anchor = TextAnchor.MiddleCenter;
                                Text.Font = GameFont.Tiny;
                                Widgets.Label(rb, rl);
                                Text.Font = GameFont.Small;
                                Text.Anchor = TextAnchor.UpperLeft;
                                if (Widgets.ButtonInvisible(rb)) selectedRankIndex = i;
                            }
                            iy += 30f;
                        }

                        // Stat tiles
                        var tiles = new List<(string label, string val)>();
                        if (rankDef.manaCost > 0f) tiles.Add(("TM_WikiStat_Mana".Translate(), Mathf.RoundToInt(rankDef.manaCost * 100f).ToString()));
                        if (rankDef.staminaCost > 0f) tiles.Add(("TM_WikiStat_Stamina".Translate(), Mathf.RoundToInt(rankDef.staminaCost * 100f).ToString()));
                        float cd = (rankDef.MainVerb?.SecondsToRecharge ?? 0f) * Compatibility.AbilityTiming.CooldownMultiplier;
                        if (cd > 0f) tiles.Add(("TM_WikiStat_Cooldown".Translate(), "TM_WikiSeconds".Translate(cd.ToString("0.#"))));
                        float wu = (rankDef.MainVerb?.warmupTime ?? 0f) * Compatibility.AbilityTiming.WarmupMultiplier;
                        if (wu > 0f) tiles.Add(("TM_WikiStat_Warmup".Translate(), "TM_WikiSeconds".Translate(wu.ToString("0.##"))));
                        float range = rankDef.MainVerb?.range ?? 0f;
                        tiles.Add(("TM_WikiStat_Range".Translate(), range > 0f ? "TM_WikiCells".Translate(range.ToString("0.#")) : "TM_WikiSelf".Translate().ToString()));
                        float rad = rankDef.MainVerb?.defaultProjectile?.projectile?.explosionRadius ?? 0f;
                        if (rad > 0f) tiles.Add(("TM_WikiStat_Radius".Translate(), "TM_WikiCells".Translate(rad.ToString("0.#"))));
                        if (rankDef.MainVerb != null)
                            tiles.Add(("TM_WikiStat_Violent".Translate(), (rankDef.MainVerb.isViolent ? "TM_WikiYes" : "TM_WikiNo").Translate()));

                        DrawStatTiles(new Rect(inner.x, iy, inner.width, 50f), tiles);
                        iy += 54f;

                        if (selectedRankIndex > 0 && !string.IsNullOrEmpty(rankDesc))
                        {
                            Text.Font = GameFont.Tiny;
                            GUI.color = new Color(0.86f, 0.90f, 0.96f);
                            Widgets.Label(new Rect(inner.x, iy, inner.width, rankDescH), rankDesc);
                            GUI.color = Color.white;
                            Text.Font = GameFont.Small;
                        }
                    });

                    TMAbilityDef rehearsalDef = rankDef;
                    int wikiRank = Mathf.Clamp(selectedRankIndex, 0, 3);
                    AddBlock(212f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.88f));
                        if (wikiRehearsal.Ability != rehearsalDef)
                        {
                            wikiRehearsal.SetAbility(Pawn, rehearsalDef);
                            wikiRehearsal.PreviewRank = wikiRank;
                        }
                        wikiRehearsal.StepAndDrawStage(r.ContractedBy(8f), Pawn, allowPopOutButton: true);
                    });
                }

                // 3. Interactive Class Stage Stepper (Classes)
                if (entry.Discipline != null)
                {
                    var disc = entry.Discipline;
                    var lastStage = disc.profileId switch
                    {
                        "rwom.shadow" => InitiationStage.Adept,
                        "rwom.wanderer" => InitiationStage.Master,
                        _ => InitiationStage.Ascended
                    };
                    if (selectedClassStage < InitiationStage.Foundation || selectedClassStage > lastStage)
                        selectedClassStage = InitiationStage.Foundation;

                    var stageBook = selectedClassStage == InitiationStage.Foundation ? (disc.foundationBook ?? entry.Icon)
                        : selectedClassStage == InitiationStage.Adept ? disc.adeptBook
                        : selectedClassStage == InitiationStage.Master ? disc.masterBook : null;
                    ThingDef offering = selectedClassStage == InitiationStage.Ascended && !string.IsNullOrEmpty(ClassAscension.OfferingDefName(disc.profileId))
                        ? DefDatabase<ThingDef>.GetNamedSilentFail(ClassAscension.OfferingDefName(disc.profileId)) : null;

                    List<WikiLink> stageLinks;
                    if (entry.ClassAbilities != null && entry.ClassAbilities.Count > 0)
                    {
                        stageLinks = entry.ClassAbilities
                            .Where(ca => ca?.Ability != null && !ca.IsScrollOrOptional && ca.Stage == selectedClassStage)
                            .Select(ca => new WikiLink(
                                ca.Ability.LabelCap,
                                ca.IsMartial ? WikiSection.Martial : WikiSection.Spells,
                                (ca.IsMartial ? "martial:" : "spell:") + ca.Ability.defName))
                            .ToList();
                    }
                    else
                    {
                        var stageSpells = disc.spells?.Where(s => s?.stage == selectedClassStage && s.ability != null)
                            .Select(s => s.ability).Distinct().ToList() ?? new List<TMAbilityDef>();
                        var targetSec = disc.domain == DisciplineDomain.Might ? WikiSection.Martial : WikiSection.Spells;
                        string prefix = targetSec == WikiSection.Martial ? "martial:" : "spell:";
                        stageLinks = stageSpells.Select(s => new WikiLink(s.LabelCap, targetSec, prefix + s.defName)).ToList();
                    }

                    string chaosStageBonus = disc.profileId == "rwom.chaos"
                        ? ("TM_ChaosStageBonus_" + selectedClassStage).Translate().ToString()
                        : null;
                    float bonusH = string.IsNullOrEmpty(chaosStageBonus) ? 0f : Text.CalcHeight(chaosStageBonus, w - 20f) + 6f;
                    float chipsH = stageLinks.Count > 0
                        ? MeasureChipsHeight(stageLinks.Select(l => l.Label), w - 20f) + 24f
                        : (bonusH > 0f ? 0f : 24f);
                    float stepperH = 22f + 30f + (stageBook != null ? 28f : 0f) + (offering != null ? 28f : 0f) + bonusH + chipsH + 18f;

                    AddBlock(stepperH, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.85f));
                        var inner = r.ContractedBy(8f);
                        float iy = inner.y;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, iy, inner.width, 18f), "TM_WikiStageStepper".Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        iy += 20f;

                        int count = (int)lastStage - (int)InitiationStage.Foundation + 1;
                        float sw = (inner.width - (count - 1) * 4f) / count;
                        int idx = 0;
                        for (var st = InitiationStage.Foundation; st <= lastStage; st++, idx++)
                        {
                            var sb = new Rect(inner.x + idx * (sw + 4f), iy, sw, 26f);
                            bool active = st == selectedClassStage;
                            Widgets.DrawBoxSolid(sb, active ? new Color(0.26f, 0.42f, 0.58f, 0.95f) : new Color(0.14f, 0.16f, 0.22f, 0.9f));
                            if (active) Widgets.DrawBoxSolid(new Rect(sb.x, sb.yMax - 2f, sb.width, 2f), Utils.TMIsekaiUI.HeaderGold);
                            Text.Anchor = TextAnchor.MiddleCenter;
                            Text.Font = GameFont.Tiny;
                            Widgets.Label(sb, ("TM_ProgressionStage_" + st).Translate());
                            Text.Font = GameFont.Small;
                            Text.Anchor = TextAnchor.UpperLeft;
                            if (Widgets.ButtonInvisible(sb)) selectedClassStage = st;
                        }
                        iy += 32f;

                        if (stageBook != null)
                        {
                            Widgets.Label(new Rect(inner.x, iy, inner.width - 114f, 24f), "TM_WikiStageBook".Translate(stageBook.LabelCap));
                            if (Widgets.ButtonText(new Rect(inner.xMax - 110f, iy, 110f, 24f), "ⓘ " + "TM_WikiInfoCard".Translate()))
                                Find.WindowStack.Add(new Dialog_InfoCard(stageBook));
                            iy += 28f;
                        }
                        if (offering != null)
                        {
                            Widgets.Label(new Rect(inner.x, iy, inner.width - 114f, 24f), "TM_WikiStageOffering".Translate(offering.LabelCap));
                            if (Widgets.ButtonText(new Rect(inner.xMax - 110f, iy, 110f, 24f), "ⓘ " + "TM_WikiInfoCard".Translate()))
                                Find.WindowStack.Add(new Dialog_InfoCard(offering));
                            iy += 28f;
                        }

                        if (!string.IsNullOrEmpty(chaosStageBonus))
                        {
                            GUI.color = new Color(0.84f, 0.88f, 0.96f);
                            Widgets.Label(new Rect(inner.x, iy, inner.width, bonusH), chaosStageBonus);
                            GUI.color = Color.white;
                            iy += bonusH;
                        }

                        if (stageLinks.Count > 0)
                        {
                            Text.Font = GameFont.Tiny;
                            GUI.color = TextGray;
                            Widgets.Label(new Rect(inner.x, iy, inner.width, 18f), "TM_WikiStageSpells".Translate());
                            GUI.color = Color.white;
                            Text.Font = GameFont.Small;
                            iy += 20f;
                            DrawLinkChips(new Rect(inner.x, iy, inner.width, chipsH), stageLinks);
                        }
                        else if (string.IsNullOrEmpty(chaosStageBonus))
                        {
                            Text.Font = GameFont.Tiny;
                            GUI.color = TextGray;
                            Widgets.Label(new Rect(inner.x, iy, inner.width, 22f), "TM_WikiStageNoSpells".Translate());
                            GUI.color = Color.white;
                            Text.Font = GameFont.Small;
                        }
                    });
                }

                // 4. Bestiary Live Combat Stats Grid
                if (section == WikiSection.Bestiary && entry.Icon?.race != null)
                {
                    var race = entry.Icon;
                    var tiles = new List<(string label, string val)>
                    {
                        ("TM_WikiStat_HPScale".Translate(), "x" + race.race.baseHealthScale.ToString("0.00")),
                        ("TM_WikiStat_MoveSpeed".Translate(), race.GetStatValueAbstract(StatDefOf.MoveSpeed).ToString("0.0")),
                        ("TM_WikiStat_BodySize".Translate(), race.race.baseBodySize.ToString("0.00")),
                        ("TM_WikiStat_ArmorSharp".Translate(), (race.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp) * 100f).ToString("0") + "%"),
                        ("TM_WikiStat_ArmorBlunt".Translate(), (race.GetStatValueAbstract(StatDefOf.ArmorRating_Blunt) * 100f).ToString("0") + "%"),
                        ("TM_WikiStat_MarketValue".Translate(), "$" + race.BaseMarketValue.ToString("0"))
                    };
                    AddBlock(82f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.85f));
                        var inner = r.ContractedBy(8f);
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "TM_WikiBestiaryStatsTitle".Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        DrawStatTiles(new Rect(inner.x, inner.y + 20f, inner.width, 48f), tiles);
                    });
                }

                // 5. Required Research live status pills (Mechanics / Crafting / Odyssey)
                if (entry.RequiredResearch != null && entry.RequiredResearch.Length > 0)
                {
                    AddBlock(54f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.85f));
                        var inner = r.ContractedBy(8f);
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 16f), "TM_WikiResearchStatus".Translate());
                        GUI.color = Color.white;
                        float rx = inner.x;
                        foreach (var rName in entry.RequiredResearch)
                        {
                            var rDef = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(rName);
                            if (rDef == null) continue;
                            bool done = Current.Game?.researchManager != null && rDef.IsFinished;
                            string pill = (done ? "✓ " : "○ ") + rDef.LabelCap + " (" + (done ? "TM_WikiResearched" : "TM_WikiLocked").Translate() + ")";
                            float pw = Text.CalcSize(pill).x + 14f;
                            var pr = new Rect(rx, inner.y + 18f, pw, 20f);
                            Widgets.DrawBoxSolid(pr, done ? new Color(0.14f, 0.30f, 0.18f, 0.9f) : new Color(0.22f, 0.18f, 0.14f, 0.9f));
                            Text.Anchor = TextAnchor.MiddleCenter;
                            Widgets.Label(pr, pill);
                            Text.Anchor = TextAnchor.UpperLeft;
                            rx += pw + 6f;
                        }
                        Text.Font = GameFont.Small;
                    });
                }

                // 6. Interactive Mechanics Simulators!
                if (!string.IsNullOrEmpty(entry.InteractiveWidgetId))
                {
                    AddInteractiveWidget(entry.InteractiveWidgetId, w, AddBlock);
                }

                // 7. Main Article Body
                if (!string.IsNullOrWhiteSpace(entry.Body))
                {
                    float bodyH = Text.CalcHeight(entry.Body, w);
                    AddBlock(bodyH + 6f, r =>
                    {
                        Text.Font = GameFont.Small;
                        GUI.color = Color.white;
                        Widgets.Label(r, entry.Body);
                    });
                }

                // 7b. Full Class Spells & Abilities Roster Card (Classes tab)
                if (entry.ClassAbilities != null && entry.ClassAbilities.Count > 0)
                {
                    float descW = Mathf.Max(140f, w - 74f);
                    var preparedRows = new List<(WikiClassAbility item, string badge, string costText, string shortDesc, float rowH)>(entry.ClassAbilities.Count);
                    float rosterBodyH = 26f;

                    Text.Font = GameFont.Tiny;
                    foreach (var ca in entry.ClassAbilities)
                    {
                        if (ca?.Ability == null) continue;
                        var ab = ca.Ability;

                        string badge = ca.IsScrollOrOptional
                            ? "TM_WikiFilter_Scrolls".Translate().ToString()
                            : ca.Stage.HasValue
                                ? ("TM_ProgressionStage_" + ca.Stage.Value).Translate().ToString()
                                : "";
                        if (!ab.shouldInitialize)
                            badge = badge.Length > 0 ? badge + " · " + "TM_WikiPassiveShort".Translate() : "TM_WikiPassiveShort".Translate().ToString();

                        var costParts = new List<string>();
                        if (ab.manaCost > 0f)
                            costParts.Add("TM_WikiManaShort".Translate(Mathf.RoundToInt(ab.manaCost * 100f)));
                        if (ab.staminaCost > 0f)
                            costParts.Add("TM_WikiStaminaShort".Translate(Mathf.RoundToInt(ab.staminaCost * 100f)));
                        if (ab.requiredNeed != null && ab.needCost > 0f)
                            costParts.Add(ab.requiredNeed.LabelCap + " " + Mathf.RoundToInt(ab.needCost * 100f) + "%");
                        if (ab.bloodCost > 0f)
                            costParts.Add(Mathf.RoundToInt(ab.bloodCost * 100f) + " BP");
                        float cd = (ab.MainVerb?.SecondsToRecharge ?? 0f) * Compatibility.AbilityTiming.CooldownMultiplier;
                        if (ab.shouldInitialize && cd > 0f)
                            costParts.Add("TM_WikiSeconds".Translate(cd.ToString("0.#")));
                        string costText = string.Join(" · ", costParts);

                        string rawDesc = (ab.description ?? "").Replace("\r\n", " ").Replace("\n", " ").Trim();
                        if (rawDesc.Length > 210)
                            rawDesc = rawDesc.Substring(0, 207).TrimEnd() + "...";

                        float dH = rawDesc.Length > 0 ? Text.CalcHeight(rawDesc, descW) : 0f;
                        float rowH = Mathf.Max(46f, 24f + dH + 8f);
                        preparedRows.Add((ca, badge, costText, rawDesc, rowH));
                        rosterBodyH += rowH + 5f;
                    }
                    Text.Font = GameFont.Small;

                    if (preparedRows.Count > 0)
                    {
                        float cardH = rosterBodyH + 12f;
                        AddBlock(cardH, r =>
                        {
                            Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.88f));
                            Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 1f), Utils.TMIsekaiUI.Divider);
                            var inner = r.ContractedBy(8f);
                            float ry = inner.y;

                            Text.Font = GameFont.Tiny;
                            GUI.color = Utils.TMIsekaiUI.LabelGold;
                            string headerTitle = "TM_WikiClassAbilityRoster".CanTranslate()
                                ? "TM_WikiClassAbilityRoster".Translate(preparedRows.Count).ToString()
                                : $"Class Spells & Abilities ({preparedRows.Count})";
                            Widgets.Label(new Rect(inner.x, ry, inner.width, 18f), headerTitle);
                            GUI.color = Color.white;
                            Text.Font = GameFont.Small;
                            ry += 22f;

                            for (int idx = 0; idx < preparedRows.Count; idx++)
                            {
                                var row = preparedRows[idx];
                                var ab = row.item.Ability;
                                var rowRect = new Rect(inner.x, ry, inner.width, row.rowH);
                                Widgets.DrawBoxSolid(rowRect, idx % 2 == 0 ? new Color(0.13f, 0.17f, 0.23f, 0.88f) : new Color(0.11f, 0.14f, 0.20f, 0.88f));
                                Widgets.DrawHighlightIfMouseover(rowRect);

                                float ix = rowRect.x + 6f;
                                if (ab.uiIcon != null)
                                {
                                    Widgets.DrawTextureFitted(new Rect(ix, rowRect.y + 5f, 36f, 36f), ab.uiIcon, 1f);
                                }
                                else if (ab.learnItem != null)
                                {
                                    Widgets.ThingIcon(new Rect(ix, rowRect.y + 5f, 36f, 36f), ab.learnItem);
                                }
                                float tx = ix + 44f;
                                float availW = rowRect.xMax - tx - 8f;

                                // Top-right cost & cooldown
                                float costW = 0f;
                                if (!string.IsNullOrEmpty(row.costText))
                                {
                                    Text.Font = GameFont.Tiny;
                                    costW = Mathf.Min(availW * 0.42f, Text.CalcSize(row.costText).x + 8f);
                                    Text.Anchor = TextAnchor.MiddleRight;
                                    GUI.color = new Color(0.70f, 0.84f, 0.98f);
                                    Widgets.Label(new Rect(rowRect.xMax - costW - 8f, rowRect.y + 3f, costW, 20f), row.costText.Truncate(costW));
                                    Text.Anchor = TextAnchor.UpperLeft;
                                }

                                // Top-left ability title + stage/passive badge
                                Text.Font = GameFont.Small;
                                string titleStr = ab.LabelCap;
                                float titleMaxW = availW - costW - 6f;
                                float titleW = Mathf.Min(titleMaxW, Text.CalcSize(titleStr).x + 6f);
                                GUI.color = Utils.TMIsekaiUI.HeaderGold;
                                Widgets.Label(new Rect(tx, rowRect.y + 2f, titleW, 22f), titleStr.Truncate(titleW));

                                if (!string.IsNullOrEmpty(row.badge) && titleW + 16f < titleMaxW)
                                {
                                    Text.Font = GameFont.Tiny;
                                    float badgeMaxW = titleMaxW - titleW - 4f;
                                    string badgeText = "[" + row.badge + "]";
                                    GUI.color = row.item.IsScrollOrOptional ? new Color(0.68f, 0.86f, 0.72f) : TextGray;
                                    Widgets.Label(new Rect(tx + titleW + 2f, rowRect.y + 4f, badgeMaxW, 18f), badgeText.Truncate(badgeMaxW));
                                }

                                // Description summary
                                if (!string.IsNullOrEmpty(row.shortDesc))
                                {
                                    Text.Font = GameFont.Tiny;
                                    GUI.color = new Color(0.86f, 0.89f, 0.94f);
                                    Widgets.Label(new Rect(tx, rowRect.y + 24f, availW, row.rowH - 28f), row.shortDesc);
                                }

                                GUI.color = Color.white;
                                Text.Font = GameFont.Small;

                                string tip = ab.LabelCap + (string.IsNullOrEmpty(row.badge) ? "" : " (" + row.badge + ")")
                                    + (string.IsNullOrWhiteSpace(ab.description) ? "" : "\n\n" + ab.description);
                                TooltipHandler.TipRegion(rowRect, tip);

                                if (Widgets.ButtonInvisible(rowRect))
                                {
                                    var targetSec = row.item.IsMartial ? WikiSection.Martial : WikiSection.Spells;
                                    string targetId = (row.item.IsMartial ? "martial:" : "spell:") + ab.defName;
                                    NavigateTo(targetSec, targetId);
                                }

                                ry += row.rowH + 5f;
                            }
                        });
                    }
                }

                // 7c. Structured Data / Loot Tables
                if (entry.Tables != null && entry.Tables.Count > 0)
                {
                    foreach (var tbl in entry.Tables)
                    {
                        if (tbl == null || tbl.Headers == null || tbl.Headers.Length == 0 || tbl.Rows == null || tbl.Rows.Count == 0)
                            continue;

                        int cols = tbl.Headers.Length;
                        float innerW = Mathf.Max(120f, w - 16f);
                        float totalWeight = 0f;
                        float[] weights = new float[cols];
                        for (int c = 0; c < cols; c++)
                        {
                            float wt = (tbl.ColumnWeights != null && c < tbl.ColumnWeights.Length && tbl.ColumnWeights[c] > 0f)
                                ? tbl.ColumnWeights[c] : 1f;
                            weights[c] = wt;
                            totalWeight += wt;
                        }
                        float[] colWidths = new float[cols];
                        for (int c = 0; c < cols; c++)
                            colWidths[c] = innerW * (weights[c] / totalWeight);

                        Text.Font = GameFont.Tiny;
                        float captionH = !string.IsNullOrWhiteSpace(tbl.Caption) ? 22f : 0f;
                        float headerRowH = 22f;
                        for (int c = 0; c < cols; c++)
                            headerRowH = Mathf.Max(headerRowH, Text.CalcHeight(tbl.Headers[c] ?? "", Mathf.Max(20f, colWidths[c] - 8f)) + 6f);

                        var rowHeights = new float[tbl.Rows.Count];
                        float rowsTotalH = 0f;
                        for (int ri = 0; ri < tbl.Rows.Count; ri++)
                        {
                            var row = tbl.Rows[ri];
                            float rh = 20f;
                            if (row != null)
                            {
                                for (int c = 0; c < cols && c < row.Length; c++)
                                    rh = Mathf.Max(rh, Text.CalcHeight(row[c] ?? "", Mathf.Max(20f, colWidths[c] - 8f)) + 7f);
                            }
                            rowHeights[ri] = rh;
                            rowsTotalH += rh;
                        }
                        Text.Font = GameFont.Small;

                        float cardH = captionH + headerRowH + rowsTotalH + 18f;
                        var capturedTable = tbl;
                        var capturedColWidths = colWidths;
                        var capturedHeaderH = headerRowH;
                        var capturedRowHeights = rowHeights;

                        AddBlock(cardH, r =>
                        {
                            Widgets.DrawBoxSolid(r, new Color(0.08f, 0.11f, 0.16f, 0.90f));
                            Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 1f), Utils.TMIsekaiUI.Divider);
                            var inner = r.ContractedBy(8f);
                            float ty = inner.y;

                            if (!string.IsNullOrWhiteSpace(capturedTable.Caption))
                            {
                                Text.Font = GameFont.Tiny;
                                GUI.color = Utils.TMIsekaiUI.LabelGold;
                                Widgets.Label(new Rect(inner.x, ty, inner.width, 18f), capturedTable.Caption);
                                GUI.color = Color.white;
                                ty += captionH;
                            }

                            Text.Font = GameFont.Tiny;
                            var hdrRect = new Rect(inner.x, ty, inner.width, capturedHeaderH);
                            Widgets.DrawBoxSolid(hdrRect, new Color(0.18f, 0.25f, 0.35f, 0.95f));
                            float hx = inner.x;
                            for (int c = 0; c < cols; c++)
                            {
                                GUI.color = Utils.TMIsekaiUI.LabelGold;
                                Widgets.Label(new Rect(hx + 4f, ty + 3f, capturedColWidths[c] - 8f, capturedHeaderH - 4f), capturedTable.Headers[c] ?? "");
                                hx += capturedColWidths[c];
                            }
                            Widgets.DrawBoxSolid(new Rect(inner.x, hdrRect.yMax - 1f, inner.width, 1f), Utils.TMIsekaiUI.HeaderGold * 0.65f);
                            ty += capturedHeaderH;

                            for (int ri = 0; ri < capturedTable.Rows.Count; ri++)
                            {
                                var row = capturedTable.Rows[ri];
                                float rh = capturedRowHeights[ri];
                                var rowRect = new Rect(inner.x, ty, inner.width, rh);
                                Widgets.DrawBoxSolid(rowRect, ri % 2 == 0 ? new Color(0.11f, 0.15f, 0.21f, 0.85f) : new Color(0.13f, 0.17f, 0.24f, 0.85f));
                                if (row != null)
                                {
                                    float cx = inner.x;
                                    for (int c = 0; c < cols && c < row.Length; c++)
                                    {
                                        string cell = row[c] ?? "";
                                        GUI.color = cell.IndexOf('%') >= 0 ? new Color(0.95f, 0.84f, 0.45f) : Color.white;
                                        Widgets.Label(new Rect(cx + 4f, ty + 3f, capturedColWidths[c] - 8f, rh - 4f), cell);
                                        cx += capturedColWidths[c];
                                    }
                                }
                                ty += rh;
                            }
                            GUI.color = Color.white;
                            Text.Font = GameFont.Small;
                        });
                    }
                }

                // 8. Clickable Related Articles (Cross-links)
                if (entry.Links != null && entry.Links.Count > 0)
                {
                    float lh = MeasureChipsHeight(entry.Links.Select(l => l.Label), w - 16f) + 28f;
                    AddBlock(lh, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.10f, 0.14f, 0.75f));
                        var inner = r.ContractedBy(8f);
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "TM_WikiRelatedLinks".Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        DrawLinkChips(new Rect(inner.x, inner.y + 20f, inner.width, lh - 24f), entry.Links);
                    });
                }

                // 9. Related Items & Buildings (Clickable InfoCard buttons)
                if (entry.RelatedThings != null && entry.RelatedThings.Count > 0)
                {
                    float ih = MeasureChipsHeight(entry.RelatedThings.Select(t => "ⓘ " + t.LabelCap.ToString()), w - 16f) + 28f;
                    AddBlock(ih, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.08f, 0.10f, 0.14f, 0.75f));
                        var inner = r.ContractedBy(8f);
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "TM_WikiRelatedItems".Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                        DrawThingChips(new Rect(inner.x, inner.y + 20f, inner.width, ih - 24f), entry.RelatedThings);
                    });
                }

                Widgets.BeginScrollView(right, ref detailScroll, new Rect(0f, 0f, w, totalH + 8f));
                try
                {
                    float y = 0f;
                    foreach (var b in blocks)
                    {
                        b.draw(new Rect(0f, y, w, b.height));
                        y += b.height + 10f;
                    }
                }
                finally { Widgets.EndScrollView(); }
            }

            private void AddInteractiveWidget(string widgetId, float w, Action<float, Action<Rect>> addBlock)
            {
                if (widgetId == "hardmode_healing")
                {
                    addBlock(162f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        float y = inner.y;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, y, inner.width * 0.6f, 18f), "TM_WikiSim_HardHeal_Title".Translate());
                        GUI.color = HardModeHealing.Enabled ? new Color(0.55f, 0.92f, 0.60f) : TextGray;
                        Text.Anchor = TextAnchor.UpperRight;
                        Widgets.Label(new Rect(inner.x + inner.width * 0.4f, y, inner.width * 0.6f, 18f),
                            "TM_WikiSim_HardHeal_Setting".Translate((HardModeHealing.Enabled ? "TM_WikiSim_Enabled" : "TM_WikiSim_Disabled").Translate()));
                        Text.Anchor = TextAnchor.UpperLeft;
                        GUI.color = Color.white;
                        y += 22f;

                        // Base heal slider
                        Widgets.Label(new Rect(inner.x, y, 210f, 20f), "TM_WikiSim_BaseHeal".Translate(Mathf.RoundToInt(simBaseHeal)));
                        simBaseHeal = Widgets.HorizontalSlider(new Rect(inner.x + 214f, y + 2f, inner.width - 214f, 18f), simBaseHeal, 10f, 60f, true, null, null, null, 2f);
                        y += 24f;

                        // Fatigue visual bar
                        float nextMult = Mathf.Max(HardModeHealing.MinMultiplier, HardModeHealing.BaseMultiplier * (1f - 0.78f * Mathf.Clamp01(simFatigue)));
                        float nextHeal = simBaseHeal * nextMult;
                        var barRect = new Rect(inner.x, y, inner.width, 22f);
                        Widgets.DrawBoxSolid(barRect, new Color(0.14f, 0.14f, 0.18f));
                        Widgets.DrawBoxSolid(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(simFatigue), barRect.height),
                            Color.Lerp(new Color(0.30f, 0.65f, 0.40f), new Color(0.85f, 0.28f, 0.24f), Mathf.Clamp01(simFatigue)));
                        Text.Anchor = TextAnchor.MiddleCenter;
                        Widgets.Label(barRect, "TM_WikiSim_FatigueBar".Translate(Mathf.RoundToInt(simFatigue * 100f), Mathf.RoundToInt(nextMult * 100f), nextHeal.ToString("0.0")));
                        Text.Anchor = TextAnchor.UpperLeft;
                        y += 28f;

                        // Interactive buttons
                        Text.Font = GameFont.Small;
                        float bw = (inner.width - 12f) / 3f;
                        if (Widgets.ButtonText(new Rect(inner.x, y, bw, 26f), "TM_WikiSim_CastHeal".Translate()))
                        {
                            simLastMult = nextMult;
                            simLastHealed = simBaseHeal * simLastMult;
                            simTotalHealed += simLastHealed;
                            simCasts++;
                            simFatigue = Mathf.Clamp01(simFatigue + 0.25f);
                        }
                        if (Widgets.ButtonText(new Rect(inner.x + bw + 6f, y, bw, 26f), "TM_WikiSim_CastRegen".Translate()))
                        {
                            simLastMult = nextMult;
                            simLastHealed = (simBaseHeal * 0.25f) * simLastMult;
                            simTotalHealed += simLastHealed;
                            simCasts++;
                            simFatigue = Mathf.Clamp01(simFatigue + 0.04f);
                        }
                        if (Widgets.ButtonText(new Rect(inner.x + (bw + 6f) * 2f, y, bw, 26f), "TM_WikiSim_Reset".Translate()))
                        {
                            simFatigue = 0f;
                            simCasts = 0;
                            simTotalHealed = 0f;
                            simLastHealed = 0f;
                        }
                        y += 32f;

                        Text.Font = GameFont.Tiny;
                        GUI.color = new Color(0.84f, 0.90f, 0.96f);
                        if (simCasts > 0)
                        {
                            Widgets.Label(new Rect(inner.x, y, inner.width, 20f),
                                "TM_WikiSim_LastCast".Translate(simLastHealed.ToString("0.0"), simBaseHeal.ToString("0"), Mathf.RoundToInt(simLastMult * 100f), simCasts, simTotalHealed.ToString("0.0")));
                        }
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                    });
                }
                else if (widgetId == "mana_allergy")
                {
                    addBlock(146f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        float y = inner.y;

                        bool liveHas = Pawn != null && ManaAllergy.HasManaAllergy(Pawn);
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, y, inner.width * 0.55f, 18f), "TM_WikiSim_Allergy_Title".Translate());
                        GUI.color = liveHas ? new Color(1f, 0.55f, 0.55f) : new Color(0.55f, 0.90f, 0.60f);
                        Text.Anchor = TextAnchor.UpperRight;
                        Widgets.Label(new Rect(inner.x + inner.width * 0.45f, y, inner.width * 0.55f, 18f),
                            "TM_WikiSim_Allergy_Live".Translate(Pawn?.LabelShortCap ?? "-", (liveHas ? "TM_WikiSim_Allergy_Has" : "TM_WikiSim_Allergy_None").Translate()));
                        Text.Anchor = TextAnchor.UpperLeft;
                        GUI.color = Color.white;
                        y += 22f;

                        Text.Font = GameFont.Small;
                        if (Widgets.ButtonText(new Rect(inner.x, y, 260f, 24f),
                            "TM_WikiSim_Allergy_Toggle".Translate((simManaAllergy ? "TM_WikiYes" : "TM_WikiNo").Translate())))
                        {
                            simManaAllergy = !simManaAllergy;
                        }
                        y += 30f;

                        void CheckRow(string key, bool allowed)
                        {
                            Text.Font = GameFont.Tiny;
                            Widgets.Label(new Rect(inner.x, y, inner.width - 120f, 20f), key.Translate());
                            var badge = new Rect(inner.xMax - 114f, y, 114f, 18f);
                            Widgets.DrawBoxSolid(badge, allowed ? new Color(0.14f, 0.34f, 0.20f) : new Color(0.42f, 0.14f, 0.14f));
                            Text.Anchor = TextAnchor.MiddleCenter;
                            GUI.color = allowed ? new Color(0.65f, 0.96f, 0.68f) : new Color(1f, 0.72f, 0.72f);
                            Widgets.Label(badge, (allowed ? "TM_WikiSim_Allowed" : "TM_WikiSim_Blocked").Translate());
                            GUI.color = Color.white;
                            Text.Anchor = TextAnchor.UpperLeft;
                            y += 22f;
                        }

                        CheckRow("TM_WikiSim_Allergy_RowMagic", !simManaAllergy);
                        CheckRow("TM_WikiSim_Allergy_RowRes", !simManaAllergy);
                        CheckRow("TM_WikiSim_Allergy_RowMight", true);
                        Text.Font = GameFont.Small;
                    });
                }
                else if (widgetId == "arcane_growth_vat")
                {
                    addBlock(100f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        float y = inner.y;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, y, inner.width, 18f), "TM_WikiSim_Vat_Title".Translate());
                        GUI.color = Color.white;
                        y += 22f;

                        Widgets.Label(new Rect(inner.x, y, 210f, 20f), "TM_WikiSim_Vat_Days".Translate(simVatDays));
                        simVatDays = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(inner.x + 214f, y + 2f, inner.width - 214f, 18f), simVatDays, 1f, 30f, true, null, null, null, 1f));
                        y += 24f;

                        GUI.color = new Color(0.65f, 0.92f, 0.72f);
                        Widgets.Label(new Rect(inner.x, y, inner.width, 32f), "TM_WikiSim_Vat_Result".Translate(simVatDays * 4));
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                    });
                }
                else if (widgetId == "ability_bar")
                {
                    addBlock(84f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        var profile = Pawn != null ? AbilityBarLoadouts.TryGet(Pawn) : null;
                        string modeText = "TM_WikiSim_Bar_All".Translate().ToString();
                        if (profile != null && profile.Loadouts != null && profile.ActiveLoadoutIndex >= 0 && profile.ActiveLoadoutIndex < profile.Loadouts.Count)
                            modeText = profile.Loadouts[profile.ActiveLoadoutIndex]?.Name ?? modeText;
                        else if (profile?.HiddenAbilities != null && profile.HiddenAbilities.Count > 0)
                            modeText = "TM_WikiSim_Bar_Hidden".Translate().ToString();
                        int count = profile?.Loadouts?.Count ?? 0;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "TM_WikiSim_Bar_Title".Translate());
                        GUI.color = Color.white;
                        Widgets.Label(new Rect(inner.x, inner.y + 20f, inner.width, 20f),
                            "TM_WikiSim_Bar_State".Translate(Pawn?.LabelShortCap ?? "-", modeText, count));
                        Text.Font = GameFont.Small;
                        if (Pawn != null && Widgets.ButtonText(new Rect(inner.x, inner.y + 42f, 230f, 24f), "TM_WikiOpenLoadouts".Translate()))
                            Find.WindowStack.Add(new Window_AbilityBarLoadouts(Pawn));
                    });
                }
                else if (widgetId == "aether_flow")
                {
                    addBlock(154f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        float y = inner.y;

                        bool aetherOn = ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow;
                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, y, inner.width * 0.55f, 18f), "TM_WikiSim_Aether_Title".Translate());
                        Text.Anchor = TextAnchor.UpperRight;
                        if (aetherOn && Pawn != null && Pawn.Spawned && Pawn.Map != null)
                        {
                            var flow = Pawn.Map.GetComponent<AetherFlow.MapComponent_AetherFlow>();
                            if (flow != null)
                            {
                                var sample = flow.SampleCell(Pawn.Position);
                                GUI.color = new Color(0.58f, 0.90f, 1.0f);
                                Widgets.Label(new Rect(inner.x + inner.width * 0.45f, y, inner.width * 0.55f, 18f),
                                    "TM_WikiSim_Aether_LivePawn".Translate(Pawn.LabelShortCap, Mathf.RoundToInt(sample.Density * 100f)));
                            }
                        }
                        else
                        {
                            GUI.color = aetherOn ? new Color(0.55f, 0.92f, 0.60f) : TextGray;
                            Widgets.Label(new Rect(inner.x + inner.width * 0.45f, y, inner.width * 0.55f, 18f),
                                "TM_WikiSim_HardHeal_Setting".Translate((aetherOn ? "TM_WikiSim_Enabled" : "TM_WikiSim_DisabledShort").Translate()));
                        }
                        Text.Anchor = TextAnchor.UpperLeft;
                        GUI.color = Color.white;
                        y += 22f;

                        int densityPct = Mathf.RoundToInt(simAetherDensity);
                        Widgets.Label(new Rect(inner.x, y, 210f, 20f), "TM_WikiSim_Aether_Density".Translate(densityPct));
                        simAetherDensity = Widgets.HorizontalSlider(new Rect(inner.x + 214f, y + 2f, inner.width - 214f, 18f), simAetherDensity, 0f, 260f, true, null, null, null, 5f);
                        y += 24f;

                        string zoneKey = densityPct < 35 ? "TM_WikiSim_Aether_ZoneStarved"
                            : densityPct < 140 ? "TM_WikiSim_Aether_ZoneNormal"
                            : densityPct < 215 ? "TM_WikiSim_Aether_ZoneSurge"
                            : "TM_WikiSim_Aether_ZoneOverload";
                        Color barColor = densityPct < 35 ? new Color(0.35f, 0.42f, 0.58f)
                            : densityPct < 140 ? new Color(0.20f, 0.58f, 0.78f)
                            : densityPct < 215 ? new Color(0.24f, 0.72f, 0.48f)
                            : new Color(0.86f, 0.30f, 0.24f);
                        float regenMult = densityPct < 100
                            ? Mathf.Lerp(0.30f, 1.00f, densityPct / 100f)
                            : Mathf.Lerp(1.00f, 1.85f, Mathf.Clamp01((densityPct - 100f) / 115f));

                        var barRect = new Rect(inner.x, y, inner.width, 22f);
                        Widgets.DrawBoxSolid(barRect, new Color(0.14f, 0.14f, 0.18f));
                        Widgets.DrawBoxSolid(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(simAetherDensity / 260f), barRect.height), barColor);
                        Text.Anchor = TextAnchor.MiddleCenter;
                        Widgets.Label(barRect, "TM_WikiSim_Aether_ZoneBar".Translate(zoneKey.Translate(), Mathf.RoundToInt(regenMult * 100f)));
                        Text.Anchor = TextAnchor.UpperLeft;
                        y += 28f;

                        string[] impKeys = { "Pure", "Anima", "Wild", "Necrotic", "Void" };
                        simAetherImpurity = Mathf.Clamp(simAetherImpurity, 0, impKeys.Length - 1);
                        string impName = ("TM_WikiSim_Aether_Imp_" + impKeys[simAetherImpurity]).Translate();
                        Text.Font = GameFont.Small;
                        if (Widgets.ButtonText(new Rect(inner.x, y, 250f, 24f), "TM_WikiSim_Aether_ImpBtn".Translate(impName)))
                        {
                            simAetherImpurity = (simAetherImpurity + 1) % impKeys.Length;
                        }
                        y += 28f;

                        Text.Font = GameFont.Tiny;
                        GUI.color = new Color(0.84f, 0.90f, 0.96f);
                        Widgets.Label(new Rect(inner.x, y, inner.width, 28f),
                            ("TM_WikiSim_Aether_ImpDesc_" + impKeys[simAetherImpurity]).Translate());
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                    });
                }
                else if (widgetId == "arcane_prosthetics")
                {
                    addBlock(136f, r =>
                    {
                        Widgets.DrawBoxSolid(r, new Color(0.09f, 0.13f, 0.19f, 0.92f));
                        Widgets.DrawBoxSolid(new Rect(r.x, r.y, r.width, 2f), Utils.TMIsekaiUI.Corner);
                        var inner = r.ContractedBy(10f);
                        float y = inner.y;

                        Text.Font = GameFont.Tiny;
                        GUI.color = Utils.TMIsekaiUI.LabelGold;
                        Widgets.Label(new Rect(inner.x, y, inner.width, 18f), "TM_WikiSim_Implant_Title".Translate());
                        GUI.color = Color.white;
                        y += 22f;

                        string[] tierNames = { "Runic", "Aether", "Sovereign" };
                        int[] tierBaseEff = { 115, 125, 140 };
                        int[] tierBaseDmg = { 4, 8, 12 };
                        simImplantTier = Mathf.Clamp(simImplantTier, 0, 2);
                        simRuneRank = Mathf.Clamp(simRuneRank, 0, 4);

                        Text.Font = GameFont.Small;
                        float bw = (inner.width - 12f) / 3f;
                        string tierLabel = ("TM_WikiSim_Implant_Tier_" + tierNames[simImplantTier]).Translate();
                        if (Widgets.ButtonText(new Rect(inner.x, y, bw, 26f), tierLabel))
                            simImplantTier = (simImplantTier + 1) % 3;

                        string runeText = simRuneRank == 0
                            ? "TM_WikiSim_Implant_RuneNone".Translate().ToString()
                            : "TM_WikiSim_Implant_RuneRank".Translate(simRuneRank == 1 ? "I" : simRuneRank == 2 ? "II" : simRuneRank == 3 ? "III" : "IV").ToString();
                        if (Widgets.ButtonText(new Rect(inner.x + bw + 6f, y, bw, 26f), runeText))
                            simRuneRank = (simRuneRank + 1) % 5;

                        string crystalText = "TM_WikiSim_Implant_CrystalBtn".Translate((simCrystalOvercharge ? "TM_WikiYes" : "TM_WikiNo").Translate());
                        if (Widgets.ButtonText(new Rect(inner.x + (bw + 6f) * 2f, y, bw, 26f), crystalText))
                            simCrystalOvercharge = !simCrystalOvercharge;
                        y += 32f;

                        int runeEff = simRuneRank == 0 ? 0 : (16 + simRuneRank * 4); // 20, 24, 28, 32
                        int resonanceEff = simRuneRank == 0 ? 0 : (4 + simRuneRank * 3); // +7..+16% arcane implant resonance
                        int crystalEff = simCrystalOvercharge ? 10 : 0;
                        int totalEff = tierBaseEff[simImplantTier] + runeEff + resonanceEff + crystalEff;

                        float spellBonus = tierBaseDmg[simImplantTier] * (simCrystalOvercharge ? 1.25f : 1.0f) + (simRuneRank > 0 ? (2f + simRuneRank) : 0f);
                        int magicyteCost = simRuneRank == 0 ? 0 : 100;

                        Text.Font = GameFont.Tiny;
                        GUI.color = new Color(0.65f, 0.94f, 0.74f);
                        Widgets.Label(new Rect(inner.x, y, inner.width, 22f),
                            "TM_WikiSim_Implant_Summary".Translate(totalEff, Mathf.RoundToInt(spellBonus)));
                        y += 22f;
                        GUI.color = new Color(0.84f, 0.90f, 0.96f);
                        Widgets.Label(new Rect(inner.x, y, inner.width, 22f),
                            "TM_WikiSim_Implant_CostLine".Translate(magicyteCost, simRuneRank > 0 ? 40 : 0, simCrystalOvercharge ? 7 : 0));
                        GUI.color = Color.white;
                        Text.Font = GameFont.Small;
                    });
                }
            }

            private static void DrawStatTiles(Rect area, List<(string label, string val)> tiles)
            {
                if (tiles == null || tiles.Count == 0) return;
                float gap = 5f;
                float tw = (area.width - gap * (tiles.Count - 1)) / tiles.Count;
                for (int i = 0; i < tiles.Count; i++)
                {
                    var tr = new Rect(area.x + i * (tw + gap), area.y, tw, area.height);
                    Widgets.DrawBoxSolid(tr, new Color(0.13f, 0.16f, 0.22f, 0.9f));
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Text.Font = GameFont.Tiny;
                    GUI.color = TextGray;
                    Widgets.Label(new Rect(tr.x + 2f, tr.y + 3f, tr.width - 4f, 18f), tiles[i].label.Truncate(tr.width - 4f));
                    Text.Font = GameFont.Small;
                    GUI.color = Utils.TMIsekaiUI.LabelGold;
                    Widgets.Label(new Rect(tr.x + 2f, tr.y + 22f, tr.width - 4f, 22f), tiles[i].val.Truncate(tr.width - 4f));
                }
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
            }

            private static float MeasureChipsHeight(IEnumerable<string> labels, float maxWidth)
            {
                Text.Font = GameFont.Tiny;
                float x = 0f, rows = 1f;
                foreach (var l in labels)
                {
                    float cw = Mathf.Min(maxWidth, Text.CalcSize(l).x + 18f);
                    if (x > 0f && x + cw > maxWidth) { x = 0f; rows++; }
                    x += cw + 5f;
                }
                Text.Font = GameFont.Small;
                return rows * 26f;
            }

            private void DrawLinkChips(Rect area, List<WikiLink> links)
            {
                Text.Font = GameFont.Tiny;
                float x = area.x, y = area.y;
                foreach (var link in links)
                {
                    float cw = Mathf.Min(area.width, Text.CalcSize(link.Label).x + 18f);
                    if (x > area.x && x + cw > area.xMax) { x = area.x; y += 26f; }
                    var cr = new Rect(x, y, cw, 22f);
                    Widgets.DrawBoxSolid(cr, new Color(0.16f, 0.24f, 0.34f, 0.9f));
                    Widgets.DrawHighlightIfMouseover(cr);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    GUI.color = new Color(0.75f, 0.90f, 1f);
                    Widgets.Label(cr, link.Label.Truncate(cw - 8f));
                    GUI.color = Color.white;
                    Text.Anchor = TextAnchor.UpperLeft;
                    if (Widgets.ButtonInvisible(cr)) NavigateTo(link.TargetSection, link.TargetId);
                    x += cw + 5f;
                }
                Text.Font = GameFont.Small;
            }

            private static void DrawThingChips(Rect area, List<ThingDef> things)
            {
                Text.Font = GameFont.Tiny;
                float x = area.x, y = area.y;
                foreach (var def in things)
                {
                    string label = "ⓘ " + def.LabelCap;
                    float cw = Mathf.Min(area.width, Text.CalcSize(label).x + 18f);
                    if (x > area.x && x + cw > area.xMax) { x = area.x; y += 26f; }
                    var cr = new Rect(x, y, cw, 22f);
                    Widgets.DrawBoxSolid(cr, new Color(0.18f, 0.22f, 0.26f, 0.9f));
                    Widgets.DrawHighlightIfMouseover(cr);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    GUI.color = Utils.TMIsekaiUI.LabelGold;
                    Widgets.Label(cr, label.Truncate(cw - 8f));
                    GUI.color = Color.white;
                    Text.Anchor = TextAnchor.UpperLeft;
                    if (Widgets.ButtonInvisible(cr)) Find.WindowStack.Add(new Dialog_InfoCard(def));
                    x += cw + 5f;
                }
                Text.Font = GameFont.Small;
            }
        }
    }
}
