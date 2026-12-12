using System;
using System.Linq;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Utils;
using UnityEngine;
using Verse;

namespace TorannMagic.GrimoireEditing
{
    public sealed partial class Window_GrimoireEditor : Window
    {
        private readonly Pawn pawn;
        private GrimoireProgressDraft progress;
        private GrimoireGlobalDraft globals;
        private string[] globalBuffers;
        private GrimoireResourceDraft resources;
        private string manaBuffer,staminaBuffer;
        private string[] buffers = new string[6];
        private string selectedClass, search="", status="";
        private bool beta;
        private bool showStages;
        private GrimoireSkillDraft selectedSkill;
        private bool advancedSkills;
        private string[] skillBuffers = new string[4];
        private Vector2 skillScroll;
        private int tab;
        private Vector2 scroll;
        public override Vector2 InitialSize => new Vector2(Mathf.Min(1180f,UI.screenWidth-30f),Mathf.Min(850f,UI.screenHeight-30f));

        public static void OpenFor(Pawn pawn)
        {
            if(pawn?.story?.traits==null)return;
            // Keep an existing draft tied to its original pawn, never silently
            // replace it because CE changed selection behind this window.
            var open=Find.WindowStack.Windows.OfType<Window_GrimoireEditor>().FirstOrDefault();
            if(open!=null)
            {
                if(ReferenceEquals(open.pawn,pawn))return;
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorDiscardSwitch".Translate(),()=>{
                    open.Close(false);Find.WindowStack.Add(new Window_GrimoireEditor(pawn));}));
                return;
            }
            Find.WindowStack.Add(new Window_GrimoireEditor(pawn));
        }

        public Window_GrimoireEditor(Pawn pawn)
        {
            this.pawn=pawn;doCloseX=true;forcePause=true;absorbInputAroundWindow=true;closeOnAccept=false;closeOnCancel=true;
            Reload();
        }

        public static bool DefaultBetaForEditor(Pawn pawn)
            => ClassProgressionFeature.Enabled;

        public static string ResolveSelectedClassId(Pawn pawn)
        {
            var progState = pawn?.AllComps?.OfType<CompClassProgression>().FirstOrDefault()?.State;
            if (progState?.Disciplines?.Count > 0)
            {
                var lastPath = progState.Disciplines.LastOrDefault(d => d != null);
                if (lastPath != null)
                {
                    string mapped = ClassIdentity.Profile(lastPath.ClassId)?.legacyTrait?.defName
                        ?? LegacyMartialConversion.LegacyTraitName(lastPath.ClassId)
                        ?? (lastPath.ClassId == "rwom.wanderer"
                            ? ((progState.Vocation & Vocation.Mage) != 0 ? "TM_Wanderer" : "TM_Wayfarer")
                            : null);
                    if (!string.IsNullOrEmpty(mapped))
                        return mapped;
                }
            }
            var traits = pawn?.story?.traits?.allTraits;
            return traits?.LastOrDefault(t => EditorClassChange.IsClass(t) && !t.def.defName.StartsWith("TM_Vocation"))?.def.defName
                ?? traits?.LastOrDefault(EditorClassChange.IsClass)?.def.defName;
        }

        private void Reload()
        {
            progress=GrimoireProgressDraft.Capture(pawn);
            globals=GrimoireGlobalDraft.Capture(pawn);globalBuffers=new string[globals.Rows.Count];
            resources=GrimoireResourceDraft.Capture(pawn);manaBuffer=staminaBuffer=null;
            beta=DefaultBetaForEditor(pawn);
            selectedClass=ResolveSelectedClassId(pawn);
            buffers=new string[6];scroll=Vector2.zero;
            selectedSkill=null;skillBuffers=new string[4];
        }

        private void ReloadProgress()
        {
            // Apply/discard in this section must not erase drafts in other tabs.
            progress=GrimoireProgressDraft.Capture(pawn);
            buffers=new string[6];
        }

        public override void DoWindowContents(Rect rect)
        {
            if(pawn==null || pawn.Destroyed){Close();return;}
            var font=Text.Font;var anchor=Text.Anchor;var color=GUI.color;
            try
            {
                TMIsekaiUI.Panel(rect);
                Text.Font=GameFont.Medium;
                Gold(new Rect(18,10,rect.width-55,34),"TM_EditorTitle".Translate()+" — "+pawn.LabelShortCap);
                Text.Font=GameFont.Small;
                float side=Mathf.Clamp(rect.width*.25f,190f,265f);
                Sidebar(new Rect(12,55,side,rect.height-112));
                var body=new Rect(side+24,55,rect.width-side-36,rect.height-112);
                TMIsekaiUI.Panel(body);body=body.ContractedBy(12);
                if(tab==0)DrawClass(body);
                else if(tab==1)DrawProgress(body);
                else if(tab==2)DrawSkillCatalogue(body);
                else if(tab==3)DrawGlobalUpgrades(body);
                else DrawResources(body);
                Widgets.Label(new Rect(20,rect.height-46,rect.width-170,36),status.NullOrEmpty()?"TM_EditorDraftHint".Translate().ToString():status);
                var close=new Rect(rect.width-145,rect.height-43,125,28);
                if(Widgets.ButtonText(close,"Close".Translate()))Close();
                TooltipHandler.TipRegion(close,"TM_EditorCloseTip".Translate());
            }
            finally{Text.Font=font;Text.Anchor=anchor;GUI.color=color;}
        }

        private static void Gold(Rect rect,string text)
        {var color=GUI.color;GUI.color=TMIsekaiUI.LabelGold;Widgets.Label(rect,text);GUI.color=color;}
        private void Sidebar(Rect rect)
        {
            TMIsekaiUI.Panel(rect);
            var summary=GrimoireEditorSummary.Read(pawn);
            float portraitHeight=Mathf.Clamp(rect.height-436,20,150);
            var portrait=PortraitsCache.Get(pawn,new Vector2(110,portraitHeight),Rot4.South);
            GUI.DrawTexture(new Rect(rect.x+(rect.width-110)/2,rect.y+10,110,portraitHeight),portrait,ScaleMode.ScaleToFit);
            var label=new Rect(rect.x+10,rect.y+portraitHeight+20,rect.width-20,70);
            Gold(label,summary.ClassLabel.NullOrEmpty()?"TM_EditorNoClass".Translate():summary.ClassLabel);
            TooltipHandler.TipRegion(label,"TM_EditorClassTip".Translate());
            float y=rect.y+portraitHeight+100;
            if(summary.HasMagic){Widgets.Label(new Rect(rect.x+10,y,rect.width-20,24),"TM_EditorMagicLevel".Translate()+": "+summary.MagicLevel);y+=25;}
            if(summary.HasMight){Widgets.Label(new Rect(rect.x+10,y,rect.width-20,24),"TM_EditorMightLevel".Translate()+": "+summary.MightLevel);y+=25;}
            var count=new Rect(rect.x+10,y,rect.width-20,42);
            Widgets.Label(count,"TM_EditorLearnedCount".Translate(summary.LearnedCount));
            TooltipHandler.TipRegion(count,"TM_EditorCountTip".Translate());y+=52;
            var tabs=new[]{"TM_EditorClassTab","TM_EditorProgressTab","TM_EditorSkillsTab","TM_EditorGlobalTab","TM_EditorResourceTab"};
            for(int i=0;i<tabs.Length;i++)
            {
                var button=new Rect(rect.x+10,y,rect.width-20,32);
                if(i==tab)Widgets.DrawBoxSolid(button,TMIsekaiUI.Border);
                if(Widgets.ButtonText(button,tabs[i].Translate())){tab=i;scroll=Vector2.zero;search="";}
                y+=38;
            }
        }

        private void DrawClass(Rect rect)
        {
            if(showStages){DrawStages(rect);return;}
            Gold(new Rect(rect.x,rect.y,rect.width-165,26),"TM_EditorClassTab".Translate());
            var stages=new Rect(rect.xMax-155,rect.y,155,26);
            if(Widgets.ButtonText(stages,"TM_EditorStages".Translate())){showStages=true;scroll=Vector2.zero;}
            TooltipHandler.TipRegion(stages,"TM_EditorStagesTip".Translate());
            var mode=new Rect(rect.x,rect.y+32,rect.width,28);
            Widgets.CheckboxLabeled(mode,"TM_EditorBeta".Translate(),ref beta);
            TooltipHandler.TipRegion(mode,"TM_EditorModeTip".Translate());
            var searchRect=new Rect(rect.x,rect.y+68,rect.width,28);search=Widgets.TextField(searchRect,search);
            TooltipHandler.TipRegion(searchRect,"TM_EditorSearchClassTip".Translate());
            var options=GrimoireClassEditor.Options(beta).Where(o=>search.NullOrEmpty()||o.Label.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||o.Id.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            var viewport=new Rect(rect.x,rect.y+106,rect.width,Mathf.Max(40,rect.height-203));
            var view=new Rect(0,0,viewport.width-18,Mathf.Max(viewport.height,(options.Count+1)*37));
            Widgets.BeginScrollView(viewport,ref scroll,view);
            try
            {
                float y=0;
                ClassRow(new Rect(0,y,view.width,32),null,"TM_EditorNoClass".Translate());y+=37;
                foreach(var option in options){ClassRow(new Rect(0,y,view.width,32),option.Id,option.Label);y+=37;}
            }
            finally{Widgets.EndScrollView();}
            var warning=new Rect(rect.x,rect.yMax-89,rect.width,52);
            Widgets.Label(warning,"TM_EditorClassResetHint".Translate());TooltipHandler.TipRegion(warning,"TM_EditorClassResetTip".Translate());
            var apply=new Rect(rect.x,rect.yMax-32,rect.width,30);
            if(Widgets.ButtonText(apply,"TM_EditorApplyClass".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorClassResetTip".Translate(),()=>{
                    if(GrimoireClassEditor.ChangeClass(pawn,selectedClass,beta,out var error)){Reload();status="TM_EditorApplied".Translate();}
                    else status=error.Translate();}));
            TooltipHandler.TipRegion(apply,"TM_EditorClassResetTip".Translate());
        }
        private void ClassRow(Rect rect,string id,string label)
        {
            if(selectedClass==id)Widgets.DrawBoxSolid(rect,TMIsekaiUI.Border);
            if(Widgets.ButtonText(rect,label))selectedClass=id;
            var trait=id==null?null:DefDatabase<TraitDef>.GetNamedSilentFail(id);
            TooltipHandler.TipRegion(rect,trait?.degreeDatas?.FirstOrDefault()?.description??"TM_EditorClassTip".Translate());
        }

        private void DrawProgress(Rect rect)
        {
            if (showLineage && ClassLineages.CanEdit(pawn))
            {
                DrawLineage(rect);
                return;
            }
            if (ClassLineages.CanEdit(pawn))
            {
                var lineageButton = new Rect(rect.x + rect.width * .55f, rect.y, rect.width * .45f, 28);
                if (Widgets.ButtonText(lineageButton, "TM_EditorLineage".Translate()))
                    OpenLineage();
            }
            Gold(new Rect(rect.x,rect.y,rect.width * .54f,28),"TM_EditorProgressTab".Translate());
            float y=rect.y+38;
            if(progress.HasMagic)
            {
                Number(rect,ref y,"TM_EditorMagicLevel",ref progress.MagicLevel,0,progress.MagicMaxLevel,0,"TM_EditorLevelTip");
                Number(rect,ref y,"TM_EditorXP",ref progress.MagicXP,0,int.MaxValue,1,"TM_EditorXPTip");
                Number(rect,ref y,"TM_EditorPoints",ref progress.MagicPoints,0,int.MaxValue,2,"TM_EditorPointsTip");
                y+=15;
            }
            if(progress.HasMight)
            {
                Number(rect,ref y,"TM_EditorMightLevel",ref progress.MightLevel,0,progress.MightMaxLevel,3,"TM_EditorLevelTip");
                Number(rect,ref y,"TM_EditorXP",ref progress.MightXP,0,int.MaxValue,4,"TM_EditorXPTip");
                Number(rect,ref y,"TM_EditorPoints",ref progress.MightPoints,0,int.MaxValue,5,"TM_EditorPointsTip");
            }
            if(!progress.HasMagic&&!progress.HasMight)Widgets.Label(new Rect(rect.x,y,rect.width,55),"TM_EditorMissingBranch".Translate());
            var half=(rect.width-10)/2;
            var apply=new Rect(rect.x,rect.yMax-32,half,30);
            if(Widgets.ButtonText(apply,"TM_EditorApply".Translate()))
            {if(progress.Apply(out var error)){ReloadProgress();status="TM_EditorApplied".Translate();}else status=error.Translate();}
            TooltipHandler.TipRegion(apply,"TM_EditorProgressApplyTip".Translate());
            var discard=new Rect(rect.x+half+10,rect.yMax-32,half,30);
            if(Widgets.ButtonText(discard,"TM_EditorDiscard".Translate())){ReloadProgress();status="";}
            TooltipHandler.TipRegion(discard,"TM_EditorProgressDiscardTip".Translate());
        }
        private void Number(Rect rect,ref float y,string key,ref int value,int min,int max,int buffer,string tip)
        {
            var row=new Rect(rect.x,y,rect.width,30);
            Widgets.Label(new Rect(row.x,row.y,row.width*.57f,30),key.Translate());
            Widgets.TextFieldNumeric(new Rect(row.x+row.width*.59f,row.y,row.width*.41f,28),ref value,ref buffers[buffer],min,max);
            TooltipHandler.TipRegion(row,tip.Translate());y+=38;
        }

        private void DrawSkillCatalogue(Rect rect)
        {
            if(selectedSkill!=null){DrawSkillDetails(rect);return;}
            Gold(new Rect(rect.x,rect.y,rect.width,28),"TM_EditorSkillsTab".Translate());
            search=Widgets.TextField(new Rect(rect.x,rect.y+35,rect.width,28),search);
            TooltipHandler.TipRegion(new Rect(rect.x,rect.y+35,rect.width,28),"TM_EditorSearchSkillTip".Translate());
            var magic=pawn.GetCompAbilityUserMagic()?.ExistingMagicData;
            var might=pawn.GetCompAbilityUserMight()?.ExistingMightData;
            var learnedDefs=new System.Collections.Generic.HashSet<AbilityUser.AbilityDef>(
                GrimoireEditorSummary.ExistingPowers<MagicPower>(magic).Where(p=>p.learned).SelectMany(p=>p.TMabilityDefs)
                .Concat(GrimoireEditorSummary.ExistingPowers<MightPower>(might).Where(p=>p.learned).SelectMany(p=>p.TMabilityDefs)));
            var defs=GrimoireEditorSummary.ExistingPowers<MagicPower>(magic).Select(p=>p.TMabilityDefs?.FirstOrDefault())
                .Concat(GrimoireEditorSummary.ExistingPowers<MightPower>(might).Select(p=>p.TMabilityDefs?.FirstOrDefault()))
                .Where(d=>d!=null).Distinct().Where(d=>search.NullOrEmpty()||(d.label??d.defName).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderByDescending(d=>learnedDefs.Contains(d)).ThenBy(d=>d.label).ToList();
            var viewport=new Rect(rect.x,rect.y+73,rect.width,rect.height-73);
            var view=new Rect(0,0,rect.width-18,Mathf.Max(viewport.height,defs.Count*67));
            Widgets.BeginScrollView(viewport,ref scroll,view);
            try
            {
                float y=0;
                foreach(var def in defs)
                {
                    var card=new Rect(0,y,view.width,58);TMIsekaiUI.Panel(card);
                    if(def.uiIcon!=null)GUI.DrawTexture(new Rect(8,y+8,42,42),def.uiIcon);
                    Gold(new Rect(60,y+4,view.width-70,28),def.LabelCap);
                    Widgets.Label(new Rect(60,y+31,view.width-70,24),(learnedDefs.Contains(def)?"TM_EditorSkillLearned":"TM_EditorSkillUnlearned").Translate());
                    if(Widgets.ButtonInvisible(card))
                    {
                        var mp=GrimoireEditorSummary.ExistingPowers<MagicPower>(magic).FirstOrDefault(p=>p.TMabilityDefs?.Contains(def)==true);
                        var wp=GrimoireEditorSummary.ExistingPowers<MightPower>(might).FirstOrDefault(p=>p.TMabilityDefs?.Contains(def)==true);
                        selectedSkill=mp!=null?GrimoireSkillDraft.ForMagic(pawn,mp):GrimoireSkillDraft.ForMight(pawn,wp);
                        skillBuffers=new string[4];skillScroll=Vector2.zero;
                    }
                    TooltipHandler.TipRegion(card,def.description??def.label??def.defName);y+=67;
                }
            }
            finally{Widgets.EndScrollView();}
        }

        private void DrawSkillDetails(Rect rect)
        {
            var footer=rect;
            var viewport=new Rect(rect.x,rect.y,rect.width,Mathf.Max(40,rect.height-46));
            var content=new Rect(0,0,viewport.width-18,Mathf.Max(350,viewport.height));
            Widgets.BeginScrollView(viewport,ref skillScroll,content);
            try
            {
            rect=content;
            var def=selectedSkill.Definition;
            if(def.uiIcon!=null)GUI.DrawTexture(new Rect(rect.x,rect.y,48,48),def.uiIcon);
            Gold(new Rect(rect.x+60,rect.y,rect.width-60,50),def.LabelCap);
            TooltipHandler.TipRegion(new Rect(rect.x,rect.y,rect.width,50),def.description??def.label);
            float y=rect.y+62;
            var learned=new Rect(rect.x,y,rect.width,28);
            Widgets.CheckboxLabeled(learned,"TM_EditorSkillLearned".Translate(),ref selectedSkill.Learned);
            string learnedTip="TM_EditorSkillLearnedTip".Translate();
            if(def.defName=="TM_Recall"||def.defName=="TM_TimeMark")learnedTip+="\n\n"+"TM_EditorRecallForgetTip".Translate();
            TooltipHandler.TipRegion(learned,learnedTip);y+=36;
            var advanced=new Rect(rect.x,y,rect.width,28);
            Widgets.CheckboxLabeled(advanced,"TM_EditorAdvanced".Translate(),ref advancedSkills);
            TooltipHandler.TipRegion(advanced,"TM_EditorAdvancedTip".Translate());y+=38;
            SkillNumber(rect,ref y,"TM_EditorSkillTier",ref selectedSkill.Tier,selectedSkill.MaxTier,0,"TM_EditorSkillTierTip");
            SkillNumber(rect,ref y,"TM_EditorSkillPower",ref selectedSkill.Power,selectedSkill.Maximum(0),1,"TM_EditorSkillRankTip");
            SkillNumber(rect,ref y,"TM_EditorSkillEfficiency",ref selectedSkill.Efficiency,selectedSkill.Maximum(1),2,"TM_EditorSkillRankTip");
            SkillNumber(rect,ref y,"TM_EditorSkillVersatility",ref selectedSkill.Versatility,selectedSkill.Maximum(2),3,"TM_EditorSkillRankTip");
            var auto=new Rect(rect.x,y,rect.width,28);
            Widgets.CheckboxLabeled(auto,"TM_EditorSkillAutocast".Translate(),ref selectedSkill.Autocast);
            TooltipHandler.TipRegion(auto,"TM_EditorSkillAutocastTip".Translate());
            }
            finally{Widgets.EndScrollView();}
            rect=footer;
            float half=(rect.width-10)/2;
            var apply=new Rect(rect.x,rect.yMax-32,half,30);
            if(Widgets.ButtonText(apply,"TM_EditorApply".Translate()))
            {
                if(selectedSkill.Apply(advancedSkills,out var error))status="TM_EditorApplied".Translate();
                else status=error.Translate();
            }
            TooltipHandler.TipRegion(apply,"TM_EditorSkillApplyTip".Translate());
            var back=new Rect(rect.x+half+10,rect.yMax-32,half,30);
            if(Widgets.ButtonText(back,"TM_EditorSkillBack".Translate())){selectedSkill=null;skillBuffers=new string[4];}
            TooltipHandler.TipRegion(back,"TM_EditorSkillBackTip".Translate());
        }

        private void SkillNumber(Rect rect,ref float y,string label,ref int value,int maximum,int buffer,string tip)
        {
            var row=new Rect(rect.x,y,rect.width,30);
            string specificLabel=buffer>0?selectedSkill.UpgradeLabel(buffer-1):null;
            string description=buffer>0?selectedSkill.UpgradeDescription(buffer-1):null;
            string title=specificLabel.NullOrEmpty()?label.Translate().ToString():specificLabel.Translate().ToString();
            Widgets.Label(new Rect(row.x,row.y,row.width*.57f,30),title+" (0–"+maximum+")");
            Widgets.TextFieldNumeric(new Rect(row.x+row.width*.59f,row.y,row.width*.41f,28),ref value,ref skillBuffers[buffer],0,maximum);
            string details=description.NullOrEmpty()?"":description.Translate()+"\n\n";
            TooltipHandler.TipRegion(row,title+"\n"+details+tip.Translate());y+=38;
        }

        private void DrawGlobalUpgrades(Rect rect)
        {
            Gold(new Rect(rect.x,rect.y,rect.width,28),"TM_EditorGlobalTab".Translate());
            var viewport=new Rect(rect.x,rect.y+38,rect.width,Mathf.Max(40,rect.height-82));
            var view=new Rect(0,0,viewport.width-18,Mathf.Max(viewport.height,globals.Rows.Count*74));
            Widgets.BeginScrollView(viewport,ref scroll,view);
            try
            {
                for(int i=0;i<globals.Rows.Count;i++)
                {
                    var row=globals.Rows[i];var card=new Rect(0,i*74,view.width,66);
                    TMIsekaiUI.Panel(card);
                    Gold(new Rect(10,card.y+6,card.width-120,28),row.Label.Translate());
                    Widgets.Label(new Rect(10,card.y+34,card.width-120,25),
                        (row.Magic?"TM_EditorMagicLevel":"TM_EditorMightLevel").Translate()+" · 0–"+row.Maximum);
                    Widgets.TextFieldNumeric(new Rect(card.xMax-100,card.y+18,90,28),ref row.Level,ref globalBuffers[i],0,row.Maximum);
                    TooltipHandler.TipRegion(card,row.Description.Translate()+"\n\n"+"TM_EditorSkillRankTip".Translate());
                }
                if(globals.Rows.Count==0)Widgets.Label(new Rect(0,0,view.width,60),"TM_EditorMissingBranch".Translate());
            }
            finally{Widgets.EndScrollView();}
            float half=(rect.width-10)/2;
            var apply=new Rect(rect.x,rect.yMax-32,half,30);
            if(Widgets.ButtonText(apply,"TM_EditorApply".Translate()))
                status=globals.Apply(out var error)?"TM_EditorApplied".Translate().ToString():error.Translate().ToString();
            TooltipHandler.TipRegion(apply,"TM_EditorGlobalApplyTip".Translate());
            var discard=new Rect(rect.x+half+10,rect.yMax-32,half,30);
            if(Widgets.ButtonText(discard,"TM_EditorDiscard".Translate()))
            {globals=GrimoireGlobalDraft.Capture(pawn);globalBuffers=new string[globals.Rows.Count];status="";}
            TooltipHandler.TipRegion(discard,"TM_EditorGlobalDiscardTip".Translate());
        }

        private void DrawResources(Rect rect)
        {
            Gold(new Rect(rect.x,rect.y,rect.width,28),"TM_EditorResourceTab".Translate());
            float y=rect.y+42;
            if(resources.HasMana)ResourceField(rect,ref y,"TM_EditorMana",ref resources.Mana,resources.ManaMaximum,ref manaBuffer);
            if(resources.HasStamina)ResourceField(rect,ref y,"TM_EditorStamina",ref resources.Stamina,resources.StaminaMaximum,ref staminaBuffer);
            var reset=new Rect(rect.x,y,rect.width,30);
            Widgets.CheckboxLabeled(reset,"TM_EditorResetCooldowns".Translate(),ref resources.ResetCooldowns);
            TooltipHandler.TipRegion(reset,"TM_EditorResetCooldownsTip".Translate());y+=40;
            if(!resources.HasMana&&!resources.HasStamina)Widgets.Label(new Rect(rect.x,y,rect.width,70),"TM_EditorMissingResources".Translate());
            float half=(rect.width-10)/2;
            var apply=new Rect(rect.x,rect.yMax-32,half,30);
            if(Widgets.ButtonText(apply,"TM_EditorApply".Translate()))
                status=resources.Apply(out var error)?"TM_EditorApplied".Translate().ToString():error.Translate().ToString();
            TooltipHandler.TipRegion(apply,"TM_EditorResourceTip".Translate());
            var discard=new Rect(rect.x+half+10,rect.yMax-32,half,30);
            if(Widgets.ButtonText(discard,"TM_EditorDiscard".Translate()))
            {resources=GrimoireResourceDraft.Capture(pawn);manaBuffer=staminaBuffer=null;status="";}
            TooltipHandler.TipRegion(discard,"TM_EditorResourceDiscardTip".Translate());
        }

        private void ResourceField(Rect rect,ref float y,string label,ref float value,float maximum,ref string buffer)
        {
            var row=new Rect(rect.x,y,rect.width,62);
            Widgets.Label(new Rect(row.x,row.y,row.width*.55f,54),label.Translate()+" / "+(maximum*100).ToString("0.#"));
            float display=value*100;
            Widgets.TextFieldNumeric(new Rect(row.x+row.width*.58f,row.y,row.width*.24f,28),ref display,ref buffer,0,System.Math.Max(maximum,value)*100);
            // Do not round-trip an unchanged floating value every GUI frame.
            if(display!=value*100)value=display/100;
            var full=new Rect(row.x+row.width*.84f,row.y,row.width*.16f,28);
            if(Widgets.ButtonText(full,"TM_EditorFill".Translate())){value=maximum;buffer=null;}
            TooltipHandler.TipRegion(row,"TM_EditorResourceTip".Translate());y+=70;
        }

        private void DrawStages(Rect rect)
        {
            Gold(new Rect(rect.x,rect.y,rect.width,28),"TM_EditorStages".Translate());
            var advanced=new Rect(rect.x,rect.y+34,rect.width,28);
            Widgets.CheckboxLabeled(advanced,"TM_EditorAdvanced".Translate(),ref advancedSkills);
            TooltipHandler.TipRegion(advanced,"TM_EditorStageAdvanceTip".Translate());
            var paths=pawn.GetComp<CompClassProgression>()?.State?.Disciplines;
            var viewport=new Rect(rect.x,rect.y+72,rect.width,Mathf.Max(40,rect.height-116));
            var view=new Rect(0,0,viewport.width-18,Mathf.Max(viewport.height,(paths?.Count??0)*150));
            Widgets.BeginScrollView(viewport,ref scroll,view);
            try
            {
                if(paths==null||paths.Count==0)Widgets.Label(new Rect(0,0,view.width,70),"TM_EditorNoDiscipline".Translate());
                else for(int i=0;i<paths.Count;i++)
                {
                    var path=paths[i];var card=new Rect(0,i*150,view.width,140);TMIsekaiUI.Panel(card);
                    var profile=ClassIdentity.Profile(path.ClassId);
                    string name=profile?.label??path.ClassId;
                    Gold(new Rect(10,card.y+8,card.width-20,30),name);
                    var stage=new Rect(10,card.y+42,card.width-20,32);
                    string stageLabel=("TM_EditorStage"+path.Stage).Translate();
                    string stageTip="TM_EditorStagesTip".Translate()+"\n"+string.Join("\n",path.CompletedTrials);
                    if(path.ClassId==SuperSoldierMartialPath.PathId)
                    {
                        string school=SuperSoldierMartialPath.Existing(path)?.School;
                        var schoolDef=school==null?null:DefDatabase<TMAbilityDef>.GetNamedSilentFail(school);
                        if(schoolDef!=null){stageLabel+=" — "+schoolDef.LabelCap;stageTip+="\n\n"+schoolDef.LabelCap+"\n"+schoolDef.description;}
                    }
                    Widgets.Label(stage,stageLabel);
                    TooltipHandler.TipRegion(stage,stageTip);
                    var action=new Rect(10,card.y+89,card.width-20,32);
                    if(path.Domain==DisciplineDomain.Magic&&path.ClassId!="rwom.shadow"&&path.ClassId!="rwom.wanderer"
                        &&(path.Stage==InitiationStage.Foundation||path.Stage==InitiationStage.Adept))
                    {
                        if(Widgets.ButtonText(action,"TM_EditorAdvanceStage".Translate()))
                        {
                            string id=path.ClassId;var expected=path.Stage;bool bypass=advancedSkills;
                            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorStageAdvanceTip".Translate(),()=>{
                                if(GrimoireStageEditor.AdvanceMagic(pawn,id,expected,bypass,out var error)){status="TM_EditorApplied".Translate();}
                                else status=error.Translate();}));
                        }
                        TooltipHandler.TipRegion(action,"TM_EditorStageAdvanceTip".Translate());
                    }
                    else if(path.ClassId==SuperSoldierMartialPath.PathId&&GrimoireMartialEditor.NeedsSchool(pawn))
                    {
                        if(Widgets.ButtonText(action,"TM_SoldierChooseSchool".Translate()))
                            Find.WindowStack.Add(new FloatMenu(GrimoireMartialEditor.Schools.Select(s=>new FloatMenuOption(
                                DefDatabase<TMAbilityDef>.GetNamedSilentFail(s)?.LabelCap.ToString()??s,()=>
                                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorSchoolTip".Translate(),()=>{
                                    if(GrimoireMartialEditor.SelectSchool(pawn,s,out var error)){status="TM_EditorApplied".Translate();}
                                    else status=error.Translate();})))).ToList()));
                        TooltipHandler.TipRegion(action,"TM_EditorSchoolTip".Translate());
                    }
                    else if(path.Domain==DisciplineDomain.Might&&GrimoireMartialEditor.Choices(pawn,path.ClassId,path.Stage).Count>0)
                    {
                        if(Widgets.ButtonText(action,"TM_EditorMartialChoose".Translate()))
                        {
                            string id=path.ClassId;var expected=path.Stage;bool bypass=advancedSkills;
                            var choices=GrimoireMartialEditor.Choices(pawn,id,expected).Select(choice=>new FloatMenuOption(choice.Label,()=>
                                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorMartialTip".Translate(),()=>{
                                    if(GrimoireMartialEditor.Advance(pawn,id,expected,choice.Id,bypass,out var error)){status="TM_EditorApplied".Translate();}
                                    else status=error.Translate();})))).ToList();
                            Find.WindowStack.Add(new FloatMenu(choices));
                        }
                        TooltipHandler.TipRegion(action,"TM_EditorMartialTip".Translate());
                    }
                    else if(path.Stage==InitiationStage.Master&&path.Domain==DisciplineDomain.Magic&&ClassAscension.Candidates(pawn).Contains(path.ClassId))
                    {
                        if(Widgets.ButtonText(action,"TM_EditorAscend".Translate()))
                        {
                            string id=path.ClassId;bool bypass=advancedSkills;
                            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("TM_EditorAscendTip".Translate(),()=>{
                                if(GrimoireStageEditor.AscendMagic(pawn,id,bypass,out var error)){status="TM_EditorApplied".Translate();}
                                else status=error.Translate();}));
                        }
                        TooltipHandler.TipRegion(action,"TM_EditorAscendTip".Translate());
                    }
                    else Widgets.Label(action,"TM_EditorStageSeparateAction".Translate());
                }
            }
            finally{Widgets.EndScrollView();}
            var back=new Rect(rect.x,rect.yMax-32,rect.width,30);
            if(Widgets.ButtonText(back,"TM_EditorClassTab".Translate())){showStages=false;scroll=Vector2.zero;}
            TooltipHandler.TipRegion(back,"TM_EditorClassTip".Translate());
        }
    }
}
