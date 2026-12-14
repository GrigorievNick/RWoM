using System;
using System.Linq;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    public partial class Window_TMGrimoire
    {
        private sealed class SkillDevelopmentWindow : Window
        {
            private readonly Pawn owner;
            private readonly string[] abilities;
            private readonly ILookup<string,string> families;
            private string selected;
            private Vector2 scroll, detailScroll;
            private static string Title(string id) => DefDatabase<TMAbilityDef>.GetNamedSilentFail(id)?.LabelCap.ToString()
                ?? ("TM_FiniteName_"+id).Translate().ToString();
            public SkillDevelopmentWindow(Pawn pawn)
            {
                owner=pawn;
                families=FiniteSkillTrees.AbilityIds.Where(id=>FiniteSkillTrees.Owns(pawn,id) &&
                    (DefDatabase<TMAbilityDef>.GetNamedSilentFail(id)!=null || ("TM_FiniteName_"+id).CanTranslate()))
                    .OrderBy(Title,StringComparer.CurrentCultureIgnoreCase).ToLookup(FiniteSkillTrees.OwnerId);
                abilities=families.Select(f=>f.Key).OrderBy(Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
                selected=abilities.FirstOrDefault();
                doCloseX=true;
                absorbInputAroundWindow=true;
            }
            public override Vector2 InitialSize => FitGrimoireDialog(780f,570f);
            public override void DoWindowContents(Rect area)
            {
                Text.Font=GameFont.Medium;
                Widgets.Label(new Rect(0,0,area.width-210f,42),"TM_FiniteTitle".Translate());
                Text.Font=GameFont.Small;
                if (selected != null)
                {
                    bool selMagic = !FiniteSkillTrees.IsMight(families[selected].First());
                    DrawPopupRespecButton(new Rect(area.width - 200f, 6f, 156f, 28f), owner, selMagic);
                }
                area.yMin+=46f;
                if(selected==null){Widgets.Label(area,"TM_FiniteEmpty".Translate());return;}
                float width=area.width*.36f;
                var list=new Rect(0,area.y,width,area.height);
                var entries = abilities.Select(id => (id, label: Title(id))).ToArray();
                float listWidth = width - 18f;
                var rowHeights = entries.Select(entry => Mathf.Max(34f, Text.CalcHeight(entry.label, listWidth - 6f) + 8f)).ToArray();
                var view = new Rect(0, 0, listWidth, Mathf.Max(list.height, rowHeights.Sum()));
                Widgets.BeginScrollView(list,ref scroll,view);
                try
                {
                    float rowY = 0f;
                    for(int i=0;i<entries.Length;i++)
                    {
                        var row = new Rect(0, rowY, view.width, rowHeights[i] - 2f);
                        var entry = entries[i];
                        if(entry.id==selected)Widgets.DrawHighlightSelected(row);
                        Widgets.Label(row.ContractedBy(3), entry.label);
                        if(Widgets.ButtonInvisible(row) && selected != entry.id)
                        {
                            selected = entry.id;
                            detailScroll = Vector2.zero;
                        }
                        rowY += rowHeights[i];
                    }
                }
                finally{Widgets.EndScrollView();}
                var body=new Rect(width+14,area.y,area.width-width-14,area.height);
                float bodyWidth = body.width - 18f;
                string purchaseId = families[selected].First();
                bool physical = FiniteSkillTrees.IsMight(purchaseId);
                int points = physical ? owner.GetCompAbilityUserMight()?.ExistingMightData?.MightAbilityPoints ?? 0
                    : owner.GetCompAbilityUserMagic()?.ExistingMagicData?.MagicAbilityPoints ?? 0;
                string title = Title(selected);
                string available = (physical ? "TM_FiniteMightPoints" : "TM_FiniteMagicPoints").Translate(points);
                string members = string.Join(", ", families[selected].Where(id => id != selected).Select(Title));
                float titleHeight = Text.CalcHeight(title, bodyWidth) + 16f;
                float pointsHeight = Text.CalcHeight(available, bodyWidth) + 16f;
                float membersHeight = members.Length == 0 ? 0f : Text.CalcHeight(members, bodyWidth) + 8f;
                float effectWidth = bodyWidth - 82f;
                var rows = Enumerable.Range(0, FiniteSkillTrees.LineCount(selected)).Select(line =>
                {
                    string effect = ("TM_Finite_" + selected + (line == 0 ? "_A" : "_B")).Translate();
                    return (line, effect, height: Mathf.Max(64f, Text.CalcHeight(effect, effectWidth) + 8f));
                }).ToArray();
                float height = titleHeight + pointsHeight + membersHeight + rows.Sum(row => row.height + 12f);
                Widgets.BeginScrollView(body, ref detailScroll, new Rect(0, 0, bodyWidth, height));
                try
                {
                    Widgets.Label(new Rect(0, 0, bodyWidth - 40f, titleHeight), title);
                    var previewDef = DefDatabase<TMAbilityDef>.GetNamedSilentFail(selected);
                    if (previewDef != null && Widgets.ButtonText(new Rect(bodyWidth - 34f, 0f, 30f, 26f), "▶"))
                        Hud.Window_SpellRehearsal.Open(owner, previewDef);
                    Widgets.Label(new Rect(0, titleHeight, bodyWidth, pointsHeight), available);
                    float y = titleHeight + pointsHeight;
                    if (membersHeight > 0f)
                    {
                        Widgets.Label(new Rect(0, y, bodyWidth, membersHeight), members);
                        y += membersHeight;
                    }
                    foreach (var row in rows)
                    {
                        int rank = FiniteSkillTrees.Rank(owner, purchaseId, row.line);
                        Widgets.Label(new Rect(0, y, effectWidth, row.height), row.effect);
                        Widgets.Label(new Rect(bodyWidth - 68f, y, 68f, 28f), rank + " / 3");
                        if (FiniteSkillTrees.CanBuy(owner, purchaseId, row.line) &&
                            Widgets.ButtonText(new Rect(bodyWidth - 68f, y + 30f, 65f, 29f), "+ 1"))
                            ProgressionCommands.BuySkill(owner, purchaseId, row.line, rank);
                        y += row.height + 12f;
                    }
                }
                finally { Widgets.EndScrollView(); }
            }

            private static void DrawPopupRespecButton(Rect rect, Pawn targetPawn, bool magicBranch)
            {
                bool canRespec = TM_SkillPointRespec.CanRespec(targetPawn, magicBranch, out int refundable, out string disableKey);
                string baseLbl = LanguageDatabase.activeLanguage != null && "TM_Respec_Btn".CanTranslate()
                    ? "TM_Respec_Btn".Translate().ToString()
                    : "Respec";
                string btnLabel = refundable > 0 ? $"{baseLbl} (+{refundable})" : baseLbl;

                string branchLabel = (magicBranch ? "TM_Header" : "TM_HeaderMight").Translate().ToString();
                string tip = canRespec
                    ? (LanguageDatabase.activeLanguage != null && "TM_Respec_Tooltip".CanTranslate()
                        ? "TM_Respec_Tooltip".Translate(branchLabel, refundable).ToString()
                        : $"Reset all spent {branchLabel} skill point upgrades and refund {refundable} SP.")
                    : (!string.IsNullOrEmpty(disableKey) && LanguageDatabase.activeLanguage != null && disableKey.CanTranslate()
                        ? disableKey.Translate().ToString()
                        : "No spent skill point upgrades available to refund right now.");
                TooltipHandler.TipRegion(rect, tip);

                bool prevEnabled = GUI.enabled;
                GUI.enabled = prevEnabled && canRespec;
                try
                {
                    if (Widgets.ButtonText(rect, btnLabel) && canRespec)
                    {
                        string confirm = LanguageDatabase.activeLanguage != null && "TM_Respec_Confirm".CanTranslate()
                            ? "TM_Respec_Confirm".Translate(targetPawn.LabelShortCap, branchLabel, refundable).ToString()
                            : $"Reset all spent {branchLabel} skill point upgrades on {targetPawn.LabelShortCap} and refund {refundable} SP?\n\nLevel, XP, class stages, trials, and unlocked abilities are preserved.";
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(confirm, () =>
                        {
                            TM_SyncedCommands.RespecSkillPoints(targetPawn, magicBranch);
                        }));
                    }
                }
                finally
                {
                    GUI.enabled = prevEnabled;
                }
            }
        }
    }
}
