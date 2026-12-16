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
        internal static void OpenPathGuide(Pawn pawn)
        {
            if (pawn != null && !pawn.Destroyed)
                Find.WindowStack.Add(new PathGuide(new Window_TMGrimoire(pawn)));
        }

        public static void OpenModGuide()
        {
            if (Current.ProgramState == ProgramState.Playing
                && Current.Game != null
                && Find.Selector?.SingleSelectedThing is Pawn selected
                && !selected.Destroyed
                && selected.RaceProps?.Humanlike == true)
            {
                OpenPathGuide(selected);
                return;
            }
            Find.WindowStack.Add(new PathGuide(null));
        }

        internal sealed partial class PathGuide : Window
        {
            private readonly Window_TMGrimoire grimoire;
            private Vector2 scroll;
            private Pawn Pawn => grimoire?.pawn;

            internal PathGuide(Window_TMGrimoire grimoire)
            {
                this.grimoire = grimoire;
                if (!ClassProgressionFeature.Enabled || Pawn == null) SelectSection(WikiSection.Classes, pushHistory: false);
                doCloseX = true;
                absorbInputAroundWindow = true;
                closeOnCancel = true;
            }

            public override Vector2 InitialSize => FitGrimoireDialog(1040f, 740f);

            private void DrawPathDashboard(Rect area)
            {
                var pawn = Pawn;
                ClassProgressionState state = null;
                bool enrolled = pawn != null && ClassIdentity.TryGetState(pawn, out state);
                if (!enrolled) state = null;
                float w = area.width - 20f;

                // Measure total height cleanly
                float totalH = 0f;
                var blocks = new List<(float height, System.Action<Rect> draw)>();

                void AddCard(float contentH, System.Action<Rect> drawInner)
                {
                    float cardH = contentH + 20f;
                    blocks.Add((cardH, r =>
                    {
                        Utils.TMIsekaiUI.Panel(r);
                        drawInner(r.ContractedBy(10f));
                    }));
                    totalH += cardH + 10f;
                }

                // Quick navigation jump bar at the top of My Path
                AddCard(34f, inner =>
                {
                    float bw = (inner.width - 12f) / 4f;
                    if (Widgets.ButtonText(new Rect(inner.x, inner.y, bw, 30f), "TM_WikiTab_Classes".Translate()))
                        NavigateTo(WikiSection.Classes, null);
                    if (Widgets.ButtonText(new Rect(inner.x + bw + 4f, inner.y, bw, 30f), "TM_WikiTab_Spells".Translate()))
                        NavigateTo(WikiSection.Spells, null);
                    if (Widgets.ButtonText(new Rect(inner.x + (bw + 4f) * 2f, inner.y, bw, 30f), "TM_WikiTab_Martial".Translate()))
                        NavigateTo(WikiSection.Martial, null);
                    if (Widgets.ButtonText(new Rect(inner.x + (bw + 4f) * 3f, inner.y, bw, 30f), "TM_WikiTab_Mechanics".Translate()))
                        NavigateTo(WikiSection.Mechanics, "mech:aether_flow");
                });

                if (!enrolled || state.Disciplines.Count == 0)
                {
                    string startTitle = "TM_PathGuideStartTitle".Translate();
                    string startBody = "TM_PathGuideStart".Translate();
                    float bodyH = Text.CalcHeight(startBody, w - 20f);
                    AddCard(28f + bodyH, inner =>
                    {
                        Text.Font = GameFont.Medium;
                        GUI.color = Utils.TMIsekaiUI.HeaderGold;
                        Widgets.Label(new Rect(inner.x, inner.y, inner.width, 26f), startTitle);
                        Text.Font = GameFont.Small;
                        GUI.color = Color.white;
                        Widgets.Label(new Rect(inner.x, inner.y + 28f, inner.width, bodyH + 4f), startBody);
                    });
                }

                if (enrolled)
                {
                    foreach (var path in state.Disciplines)
                    {
                        var capturedPath = path;
                        var profile = ClassIdentity.Profile(capturedPath.ClassId);
                        string discLabel = ClassIdentity.DisciplineLabel(capturedPath.ClassId);
                        var last = capturedPath.ClassId switch
                        {
                            "rwom.shadow" => InitiationStage.Adept,
                            "rwom.wanderer" => InitiationStage.Master,
                            _ => InitiationStage.Ascended
                        };

                        var stages = new List<(InitiationStage stage, ThingDef book, List<TMAbilityDef> spells)>();
                        for (var st = InitiationStage.Foundation; st <= last; st++)
                        {
                            var book = st == InitiationStage.Foundation ? profile?.foundationBook
                                : st == InitiationStage.Adept ? profile?.adeptBook
                                : st == InitiationStage.Master ? profile?.masterBook : null;
                            var stageSpells = profile?.spells != null && profile.spells.Count > 0
                                ? profile.spells.Where(s => s?.stage == st && s.ability != null).Select(s => s.ability).Distinct().ToList()
                                : GrimoireWikiBuilder.ResolveStageAbilities(profile, st, capturedPath.Domain);
                            if (capturedPath.ClassId == "rwom.wanderer" && st == InitiationStage.Foundation &&
                                (capturedPath.Domain & DisciplineDomain.Might) != 0)
                            {
                                if (capturedPath.Domain == DisciplineDomain.Might) stageSpells.Clear();
                                foreach (var ab in new[] { TorannMagicDefOf.TM_WayfarerCraft, TorannMagicDefOf.TM_FieldTraining })
                                    if (ab != null && !stageSpells.Contains(ab)) stageSpells.Add(ab);
                            }
                            stages.Add((st, book, stageSpells));
                        }

                        float innerH = 34f;
                        var stageHeights = new List<float>();
                        var stageBonuses = new List<(string text, float height)>();
                        foreach (var st in stages)
                        {
                            float sh = 26f;
                            if (st.book != null) sh += 26f;
                            if (st.spells.Count > 0) sh += MeasureChipsHeight(st.spells.Select(s => s.LabelCap.ToString()), w - 32f) + 6f;
                            string bonusText = capturedPath.ClassId == "rwom.chaos"
                                ? ("TM_ChaosStageBonus_" + st.stage).Translate().ToString()
                                : null;
                            float bonusH = string.IsNullOrEmpty(bonusText) ? 0f : Text.CalcHeight(bonusText, w - 40f) + 4f;
                            sh += bonusH;
                            stageBonuses.Add((bonusText, bonusH));
                            stageHeights.Add(sh + 8f);
                            innerH += sh + 12f;
                        }

                        AddCard(innerH, inner =>
                        {
                            Text.Font = GameFont.Medium;
                            GUI.color = Utils.TMIsekaiUI.HeaderGold;
                            Widgets.Label(new Rect(inner.x, inner.y, inner.width - 150f, 28f), discLabel);
                            Text.Font = GameFont.Small;
                            GUI.color = Color.white;
                            if (Widgets.ButtonText(new Rect(inner.xMax - 144f, inner.y, 144f, 26f), "TM_WikiTab_Classes".Translate() + " →"))
                                NavigateTo(WikiSection.Classes, "class:" + capturedPath.ClassId);

                            float sy = inner.y + 34f;
                            for (int idx = 0; idx < stages.Count; idx++)
                            {
                                var st = stages[idx];
                                float sh = stageHeights[idx];
                                var bonus = stageBonuses[idx];
                                var sRect = new Rect(inner.x, sy, inner.width, sh);
                                bool isCurrent = st.stage == capturedPath.Stage;
                                bool isDone = st.stage < capturedPath.Stage;
                                Color bg = isCurrent ? new Color(0.16f, 0.24f, 0.34f, 0.75f)
                                    : isDone ? new Color(0.11f, 0.22f, 0.14f, 0.55f)
                                    : new Color(0.09f, 0.09f, 0.12f, 0.6f);
                                Widgets.DrawBoxSolid(sRect, bg);

                                float cy = sRect.y + 4f;
                                string statusKey = isDone ? "TM_PathGuideDone" : isCurrent ? "TM_PathGuideCurrent" : "TM_PathGuideLater";
                                GUI.color = isCurrent ? Utils.TMIsekaiUI.LabelGold : isDone ? new Color(0.55f, 0.90f, 0.58f) : new Color(0.75f, 0.75f, 0.80f);
                                Widgets.Label(new Rect(sRect.x + 8f, cy, sRect.width - 16f, 22f), statusKey.Translate(("TM_ProgressionStage_" + st.stage).Translate()));
                                GUI.color = Color.white;
                                cy += 24f;

                                if (st.book != null)
                                {
                                    Widgets.Label(new Rect(sRect.x + 12f, cy, sRect.width - 130f, 22f), "TM_PathGuideBook".Translate(st.book.LabelCap));
                                    if (Widgets.ButtonText(new Rect(sRect.xMax - 112f, cy - 1f, 104f, 22f), "ⓘ " + "TM_WikiInfoCard".Translate()))
                                        Find.WindowStack.Add(new Dialog_InfoCard(st.book));
                                    cy += 26f;
                                }

                                if (!string.IsNullOrEmpty(bonus.text))
                                {
                                    GUI.color = new Color(0.84f, 0.88f, 0.96f);
                                    Widgets.Label(new Rect(sRect.x + 12f, cy, sRect.width - 24f, bonus.height), bonus.text);
                                    GUI.color = Color.white;
                                    cy += bonus.height;
                                }

                                if (st.spells.Count > 0)
                                {
                                    var targetSec = (capturedPath.Domain == DisciplineDomain.Might) ? WikiSection.Martial : WikiSection.Spells;
                                    string prefix = targetSec == WikiSection.Martial ? "martial:" : "spell:";
                                    var chips = st.spells.Select(ab => new WikiLink(ab.LabelCap, targetSec, prefix + ab.defName)).ToList();
                                    DrawLinkChips(new Rect(sRect.x + 8f, cy, sRect.width - 16f, sh - (cy - sRect.y)), chips);
                                }
                                sy += sh + 4f;
                            }
                        });
                    }

                    string nextTitle = "TM_PathGuideNext".Translate();
                    string nextBody = grimoire?.InitiationRequirements();
                    bool hasTomeQuestBtn = grimoire?.HasTomeQuestButton() == true;
                    if (!string.IsNullOrWhiteSpace(nextBody) || hasTomeQuestBtn)
                    {
                        float nh = string.IsNullOrWhiteSpace(nextBody) ? 0f : Text.CalcHeight(nextBody, w - 20f);
                        float btnH = hasTomeQuestBtn ? 38f : 0f;
                        AddCard(28f + nh + btnH, inner =>
                        {
                            Text.Font = GameFont.Medium;
                            GUI.color = Utils.TMIsekaiUI.HeaderGold;
                            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 26f), nextTitle);
                            Text.Font = GameFont.Small;
                            GUI.color = Color.white;
                            float ny = inner.y + 28f;
                            if (nh > 0f)
                            {
                                Widgets.Label(new Rect(inner.x, ny, inner.width, nh + 4f), nextBody);
                                ny += nh + 6f;
                            }
                            if (hasTomeQuestBtn)
                            {
                                grimoire.DrawTomeQuestButton(new Rect(inner.x, ny, inner.width, 32f), () => Close());
                            }
                        });
                    }
                }

                // Tome & Old Saves info card
                string extraText = string.Join("\n\n", new string[]
                {
                    "TM_PathGuideTomes".Translate(),
                    "TM_WikiMech_Progression_RespecAndPlan".Translate(),
                    "TM_PathGuideOld".Translate(),
                    "TM_WikiConversionHelp".Translate()
                });
                if (!enrolled && pawn != null && !ClassEnrollment.CanEnrollMage(pawn) && !ClassEnrollment.UnenrolledWarrior(pawn))
                    extraText += "\n\n" + "TM_GrimoireClassicRequirements".Translate();
                float extraH = Text.CalcHeight(extraText, w - 20f);
                AddCard(28f + extraH, inner =>
                {
                    Text.Font = GameFont.Medium;
                    GUI.color = Utils.TMIsekaiUI.HeaderGold;
                    Widgets.Label(new Rect(inner.x, inner.y, inner.width, 26f), "TM_PathGuideTomeTitle".Translate());
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;
                    Widgets.Label(new Rect(inner.x, inner.y + 28f, inner.width, extraH + 4f), extraText);
                });

                Widgets.BeginScrollView(area, ref scroll, new Rect(0f, 0f, w, totalH + 8f));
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

            public override void DoWindowContents(Rect rect)
            {
                var pawn = Pawn;
                if (grimoire != null && (pawn == null || pawn.Destroyed || (grimoire.possessionHost != null &&
                    SpiritHostActivities.GrimoireOwner(grimoire.possessionHost) != pawn))) { Close(); return; }
                try
                {
                    // Top header bar with Back/Forward history navigation
                    float x = 0f;
                    var backRect = new Rect(x, 2f, 30f, 30f);
                    GUI.enabled = backStack.Count > 0;
                    if (Widgets.ButtonText(backRect, "◀")) GoBack();
                    TooltipHandler.TipRegion(backRect, "TM_WikiBackTooltip".Translate());
                    x += 34f;

                    var fwdRect = new Rect(x, 2f, 30f, 30f);
                    GUI.enabled = forwardStack.Count > 0;
                    if (Widgets.ButtonText(fwdRect, "▶")) GoForward();
                    TooltipHandler.TipRegion(fwdRect, "TM_WikiForwardTooltip".Translate());
                    GUI.enabled = true;
                    x += 40f;

                    Text.Font = GameFont.Medium;
                    GUI.color = Utils.TMIsekaiUI.HeaderGold;
                    string headerTitle = pawn != null
                        ? "TM_WikiTitle".Translate() + " — " + pawn.LabelShortCap
                        : "TM_WikiTitle".Translate().ToString();
                    Widgets.Label(new Rect(x, 0f, rect.width - x - 36f, 34f), headerTitle);
                    GUI.color = Color.white;
                    Text.Font = GameFont.Small;

                    DrawSections(new Rect(0f, 38f, rect.width, 32f));
                    Widgets.DrawBoxSolid(new Rect(0f, 72f, rect.width, 1f), Utils.TMIsekaiUI.Divider);

                    var area = new Rect(0f, 78f, rect.width, rect.height - 78f);
                    if (section == WikiSection.Path)
                    {
                        DrawPathDashboard(area);
                    }
                    else
                    {
                        DrawCatalog(area);
                    }
                }
                finally
                {
                    GUI.enabled = true;
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;
                }
            }
        }
    }
}
