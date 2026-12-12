using System.Reflection;
using AbilityUser;
using RimWorld;
using TorannMagic;
using Verse;
using TorannMagic.ClassProgression;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class CharacterEditorTraitTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GrimoireEditor.SummaryReadOnlyAndFamilies", Summary);
        yield return new("GrimoireEditor.ProgressDraftValidationAndStaleness", ProgressDraft);
        yield return new("GrimoireEditor.ClassSelectionAndClear", EditorClassSelection);
        yield return new("GrimoireEditor.Progression20DefaultBetaFoundationAndNoRandomReroll", EditorProgression20DefaultBetaGrant);
        yield return new("GrimoireEditor.SkillLearnUpgradeForget", EditorSkill);
        yield return new("GrimoireEditor.SkillDraftValidation", EditorSkillValidation);
        foreach(bool late in new[]{false,true})yield return new("GrimoireEditor.SkillFailureRollback."+late,f=>EditorSkillFailure(f,late));
        yield return new("GrimoireEditor.MightSkillLearnForget", f=>EditorMightSkill(f));
        yield return new("GrimoireEditor.HybridMightSkillRestore", f=>{
            bool enabled=ClassProgressionFeature.Enabled;
            try{ClassProgressionFeature.Enabled=true;EditorMightSkill(f,true);}
            finally{ClassProgressionFeature.Enabled=enabled;}
        });
        yield return new("GrimoireEditor.ChildAbilityOwnership", EditorChildren);
        yield return new("GrimoireEditor.SustainedEffectOwnership", EditorSustainedOwnership);
        yield return new("GrimoireEditor.NativeLightSkipUpgrades", EditorLightSkip);
        yield return new("GrimoireEditor.NativeRecallChild", f=>EditorNativeChild(f,"rwom.chronomancer","TM_Recall","TM_TimeMark",false));
        foreach(bool beta in new[]{false,true})
            yield return new("GrimoireEditor.ForgetRecallMarker."+beta,f=>EditorForgetRecall(f,beta));
        yield return new("GrimoireEditor.NativeEnchantedAura", f=>EditorNativeChild(f,"rwom.enchanter","TM_EnchantedBody","TM_EnchantedAura",false));
        yield return new("GrimoireEditor.NativeShapeshiftUpgrade", f=>EditorNativeChild(f,"rwom.enchanter","TM_Shapeshift","TM_ShapeshiftDW",true));
        foreach(bool warlock in new[]{false,true})
            yield return new("GrimoireEditor.SharedDemonOwner."+warlock,f=>EditorSharedOwner(f,warlock));
        yield return new("GrimoireEditor.IntentionalEmptySkillsSave", EditorEmptySave);
        yield return new("GrimoireEditor.GlobalUpgradeDraft", EditorGlobalUpgrades);
        yield return new("GrimoireEditor.ResourceDraft", EditorResources);
        yield return new("GrimoireEditor.MagicStageAdvance", EditorMagicStage);
        foreach(var id in new[]{"gladiator","sniper","bladedancer","ranger","deathknight","faceless","shadowwalker","monk","psionic","commander","apothecary"})
            foreach(bool alternate in new[]{false,true})
                yield return new("GrimoireEditor.MartialStages."+id+"."+alternate,f=>EditorMartialStages(f,"rwom."+id,alternate));
        foreach(var school in new[]{"TM_PistolSpec","TM_RifleSpec","TM_ShotgunSpec"})
            foreach(bool alternate in new[]{false,true})
                yield return new("GrimoireEditor.MartialStages.supersoldier."+school+"."+alternate,f=>EditorMartialStages(f,"rwom.supersoldier",alternate,school));
        foreach(var id in new[]{"fire","ice","lightning","priest","necromancer","arcanist","paladin","summoner","druid","geomancer","bard","warlock","succubus","technomancer","bloodmage","enchanter","chronomancer","brightmage","shaman","golemancer","empath","chaos","shadow"})
            yield return new("GrimoireEditor.RealMagicStages."+id,f=>EditorRealStages(f,"rwom."+id));
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RWOM_CECOMPAT_ADAPTER"))) yield break;
        yield return new("GrimoireEditor.CELayoutReservesTraitSpace", EditorLayout);
        yield return new("CharacterEditorTraits.ClassicAddReplaceRemove", f => Run(f, false));
        yield return new("CharacterEditorTraits.BetaEnabledClassicPawn", f => Run(f, true));
        yield return new("CharacterEditorTraits.BetaExperienceAndRemovalSave", Beta);
        foreach (var role in new[] { Vocation.Mage, Vocation.Warrior, Vocation.WarriorMage })
            yield return new("CharacterEditorTraits.DirectVocation" + role, f => DirectVocation(f, role));
    }

    static void EditorSkill(RuntimeFixture f)
    {
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft");
        Check.NotNull(type,"skill editing API exists");
        LoadBaseDefinitions(f);
        foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
        var p=PawnWithComps(true,false);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
        var power=p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler));
        power.learned=false;
        var row=type!.GetMethod("ForMagic")!.Invoke(null,[p.pawn,power])!;
        type.GetField("Learned")!.SetValue(row,true);
        type.GetField("Power")!.SetValue(row,1);
        Check.Equal(false,power.learned,"skill draft does not grant until apply");
        object?[] args=[true,null];
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"learn skill: "+args[1]);
        Check.Equal(true,power.learned,"saved owner learned");
        Check.Equal(1,p.magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_Cooler).level,"upgrade committed");
        Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==power.abilityDef),"exactly one runtime button");
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"repeat apply");
        Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==power.abilityDef),"repeat apply cannot duplicate button");
        type.GetField("Learned")!.SetValue(row,false);
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"forget skill: "+args[1]);
        Check.Equal(false,power.learned,"saved owner forgotten");
        Check.Equal(0,p.magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_Cooler).level,"forget clears upgrade");
        TM_ClassState.RestoreCurrentMagicRuntime(p.magic);
        Check.Equal(false,p.magic.AbilityData.Powers.Any(a=>a.Def==power.abilityDef),"restore cannot resurrect forgotten scroll");
    }

    static void EditorSkillValidation(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var p=PawnWithComps(true,false);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
        var power=p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler));
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
        var row=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,power])!;
        var apply=type.GetMethod("Apply")!;
        object?[] args=[true,null];
        type.GetField("Learned")!.SetValue(row,true);
        type.GetField("Power")!.SetValue(row,int.MaxValue);
        Check.Equal(false,(bool)apply.Invoke(row,args)!,"invalid upgrade rejected");
        Check.Equal(false,power.learned,"invalid draft cannot partially learn");
        Check.Equal(0,p.magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_Cooler).level,"invalid draft cannot upgrade");
        type.GetField("Power")!.SetValue(row,0);
        power.learned=true;
        Check.Equal(false,(bool)apply.Invoke(row,args)!,"external learning invalidates old draft");
        Check.Equal("TM_EditorStale",(string)args[1]!,"stale error explains refusal");
        Check.Equal(true,power.learned,"stale apply preserves intervening change");
    }

    static void EditorMightSkill(RuntimeFixture f,bool hybrid=false)
    {
        LoadBaseDefinitions(f);using var language=new EditorLanguage();
        foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
        var p=PawnWithComps(hybrid,true);
        if(hybrid)
        {
            var progression=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(progression);
            Set(progression,"state",new ClassProgressionState(Vocation.WarriorMage));
        }
        else p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator));
        var owner=p.might.MightData.ReturnMatchingMightPower(TorannMagicDefOf.TM_Sprint);
        if(hybrid)
        {
            owner.learned=true;
            TM_ClassState.RestoreCurrentMightRuntime(p.might);
            Check.Equal(false,p.might.AbilityData.Powers.Any(a=>a.Def==owner.abilityDef),"unedited off-class records retain legacy restoration policy");
        }
        owner.learned=false;
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
        var row=type.GetMethod("ForMight")!.Invoke(null,[p.pawn,owner])!;
        type.GetField("Learned")!.SetValue(row,true);
        object?[] args=[true,null];
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"learn technique: "+args[1]);
        Check.Equal(true,owner.learned,"technique learned owner");
        Check.Equal(1,p.might.AbilityData.Powers.Count(a=>a.Def==owner.abilityDef),"one technique button");
        p.might.AbilityData.Powers.Single(a=>a.Def==owner.abilityDef).CooldownTicksLeft=123;
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"repeat technique edit");
        Check.Equal(123,p.might.AbilityData.Powers.Single(a=>a.Def==owner.abilityDef).CooldownTicksLeft,"apply preserves live cooldown");
        p.might.AbilityData.Powers.Clear();p.might.AbilityData.AllPowers=null;
        TM_ClassState.RestoreCurrentMightRuntime(p.might);
        Check.Equal(1,p.might.AbilityData.Powers.Count(a=>a.Def==owner.abilityDef),"restoration retains editor-granted off-class technique");
        var restored=p.might.AbilityData.Powers.Single(a=>a.Def==owner.abilityDef);restored.CooldownTicksLeft=91;
        TM_ClassState.RestoreCurrentMightRuntime(p.might);
        Check.Equal(1,p.might.AbilityData.Powers.Count(a=>a.Def==owner.abilityDef),"repeated restore does not duplicate technique");
        Check.Same(restored,p.might.AbilityData.Powers.Single(a=>a.Def==owner.abilityDef),"repeated restore retains runtime instance");
        Check.Equal(91,restored.CooldownTicksLeft,"repeated restore preserves live cooldown");
        type.GetField("Learned")!.SetValue(row,false);
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(row,args)!,"forget technique");
        Check.Equal(false,p.might.AbilityData.Powers.Any(a=>a.Def==owner.abilityDef),"forgotten technique button removed");
        TM_ClassState.RestoreCurrentMightRuntime(p.might);
        Check.Equal(false,p.might.AbilityData.Powers.Any(a=>a.Def==owner.abilityDef),"technique restore respects removal");
    }

    static void EditorSustainedOwnership(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var p=PawnWithComps(true,false);
        var ability=TorannMagicDefOf.TM_Prediction;var shared=TorannMagicDefOf.TM_MageLight;
        var oldVerb=ability.MainVerb;var oldEffect=ability.abilityHediff;float oldUpkeep=ability.upkeepRegenCost;
        var sharedVerb=shared.MainVerb;var sharedEffect=shared.abilityHediff;float sharedUpkeep=shared.upkeepRegenCost;
        try
        {
            var effectDef=new HediffDef{defName="EditorSustainedOwnershipEffect"};
            ability.MainVerb=new VerbProperties_Ability{AbilityTargetCategory=AbilityTargetCategory.TargetSelf};
            ability.abilityHediff=effectDef;ability.upkeepRegenCost=.5f;
            shared.MainVerb=new VerbProperties_Ability{AbilityTargetCategory=AbilityTargetCategory.TargetSelf};
            shared.abilityHediff=effectDef;shared.upkeepRegenCost=.5f;
            var sharedOwner=p.magic.MagicData.MagicPowersStandalone.Single(o=>o.TMabilityDefs.Contains(shared));
            sharedOwner.learned=true;
            var effect=new HediffWithComps{def=effectDef,pawn=p.pawn};
            var prediction=new HediffComp_Prediction{parent=effect};effect.comps=new List<HediffComp>{prediction};
            p.pawn.health.hediffSet.hediffs.Add(effect);
            var cleanup=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSustainedEffects")!.GetMethod("Forget",BindingFlags.Static|BindingFlags.NonPublic)!;
            cleanup.Invoke(null,[p.pawn,new AbilityUser.AbilityDef[]{ability}]);
            Check.Equal(true,p.pawn.health.hediffSet.hediffs.Contains(effect),"another learned family retains shared sustained effect");
            sharedOwner.learned=false;
            Set(prediction,"projectedOwner",PawnWithComps(true,false).pawn);
            cleanup.Invoke(null,[p.pawn,new AbilityUser.AbilityDef[]{ability}]);
            Check.Equal(true,p.pawn.health.hediffSet.hediffs.Contains(effect),"foreign projected source is not removed by host editor");
        }
        finally
        {
            ability.MainVerb=oldVerb;ability.abilityHediff=oldEffect;ability.upkeepRegenCost=oldUpkeep;
            shared.MainVerb=sharedVerb;shared.abilityHediff=sharedEffect;shared.upkeepRegenCost=sharedUpkeep;
        }
    }

    static void EditorChildren(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
        var p=PawnWithComps(true,false);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
        var owner=p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler));
        var child=TorannMagicDefOf.TM_MageLight;
        var def=TorannMagicDefOf.TM_Cooler;
        var original=def.childAbilities;
        try
        {
            def.childAbilities=new List<TMAbilityDef>{child};
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
            var row=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,owner])!;
            var apply=type.GetMethod("Apply")!;object?[] args=[true,null];
            type.GetField("Learned")!.SetValue(row,true);
            Check.Equal(true,(bool)apply.Invoke(row,args)!,"learn parent");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==child),"parent grants one child button");
            Check.Equal(true,(bool)apply.Invoke(row,args)!,"repeat parent edit");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==child),"child not duplicated");
            type.GetField("Learned")!.SetValue(row,false);
            Check.Equal(true,(bool)apply.Invoke(row,args)!,"forget parent");
            Check.Equal(false,p.magic.AbilityData.Powers.Any(a=>a.Def==child),"unowned child removed");
            type.GetField("Learned")!.SetValue(row,true);
            Check.Equal(true,(bool)apply.Invoke(row,args)!,"relearn parent");
            p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(child)).learned=true;
            type.GetField("Learned")!.SetValue(row,false);
            Check.Equal(true,(bool)apply.Invoke(row,args)!,"forget parent with separately learned child");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==child),"independent child ownership survives");
        }
        finally{def.childAbilities=original;}
    }

    static void FailEditorAbility() => throw new InvalidOperationException("Injected editor ability failure");

    static void EditorSkillFailure(RuntimeFixture f,bool late)
    {
        LoadBaseDefinitions(f);
        foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading){ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
        var p=PawnWithComps(true,false);p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
        var knowledge=new AbilityKnowledgeComp{parent=p.pawn};p.pawn.AllComps.Add(knowledge);
        var owner=p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler));
        owner.learned=late;
        if(late)TM_ClassState.AddRuntimeAbility(p.magic,owner.abilityDef);
        TM_ClassState.AddRuntimeAbility(p.magic,TorannMagicDefOf.TM_MageLight);
        var previous=p.magic.AbilityData.Powers.ToArray();
        foreach(var runtime in previous)runtime.CooldownTicksLeft=77;
        var entry=knowledge.GetOrCreate(SpellIds.Of(owner.abilityDef),0);entry.learned=late;entry.pwr=0;
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
        var draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,owner])!;
        type.GetField("Learned")!.SetValue(draft,true);type.GetField("Power")!.SetValue(draft,1);
        var library=Assembly.Load("0Harmony");const string patchId="rwom.tests.editor-rollback";
        var harmony=Activator.CreateInstance(library.GetType("HarmonyLib.Harmony")!,patchId)!;
        var method=late?typeof(CompAbilityUser).GetMethod("UpdateAbilities")!:typeof(TM_ClassState).GetMethod("AddRuntimeAbility")!;
        try
        {
            var prefix=Activator.CreateInstance(library.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[method,prefix,null,null,null]);
            object?[] args=[true,null];
            Check.Equal(false,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"injected failure returns refusal");
            Check.Equal("TM_EditorSkillFailed",(string)args[1]!,"failure explained to user");
            Check.Equal(late,owner.learned,"learned state restored");
            Check.Equal(0,p.magic.MagicData.GetSkill_Power(TorannMagicDefOf.TM_Cooler).level,"upgrade rolled back");
            Check.Equal(true,previous.SequenceEqual(p.magic.AbilityData.Powers),"old runtime instances/order restored");
            Check.Equal(true,previous.All(x=>x.CooldownTicksLeft==77),"old cooldowns preserved");
            Check.Same(entry,knowledge.Find(SpellIds.Of(owner.abilityDef))!,"knowledge entry identity restored");
            Check.Equal(0,entry.pwr,"knowledge rank rolled back");
            Check.Equal(late,entry.learned,"knowledge learned flag restored");
        }
        finally{harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,[patchId]);}
        object?[] retry=[true,null];
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,retry)!,"same draft can retry after failure");
    }

    static void EditorSharedOwner(RuntimeFixture f,bool warlock)
    {
        LoadBaseDefinitions(f);
        var enabled=ClassProgressionFeature.Enabled;
        try
        {
            ClassProgressionFeature.Enabled=false;
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading){ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
            var p=PawnWithComps(true,false);
            p.pawn.story.traits.allTraits.Add(new Trait(warlock?TorannMagicDefOf.Warlock:TorannMagicDefOf.Succubus));
            var selected=(warlock?p.magic.MagicData.MagicPowersWD:p.magic.MagicData.MagicPowersSD).Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowBolt));
            var alias=(warlock?p.magic.MagicData.MagicPowersSD:p.magic.MagicData.MagicPowersWD).Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_ShadowBolt));
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
            var draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,alias])!;
            type.GetField("Learned")!.SetValue(draft,true);
            object?[] args=[true,null];
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"shared family edit succeeds");
            Check.Equal(true,selected.learned,"editor uses native canonical class owner");
            Check.Equal(false,alias.learned,"inactive shared owner is not learned");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==selected.abilityDef),"canonical command appears once");
            draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,selected])!;
            alias.learned=true;alias.level=Math.Min(2,alias.TMabilityDefs.Count-1);alias.autocast=true;
            Check.Equal(false,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"changed alias invalidates old draft");
            Check.Equal(true,alias.learned,"stale draft leaves alias untouched");
            draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,selected])!;
            type.GetField("Learned")!.SetValue(draft,false);
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"forget family with old alias");
            TM_ClassState.RestoreSharedMagicProgression(p.magic);
            Check.Equal(false,selected.learned,"old alias cannot resurrect explicitly forgotten family");
            Check.Equal(false,alias.learned,"old alias is cleared with explicit family forget");
            Check.Equal(0,selected.level,"old alias cannot restore former tier");
            selected.learned=true;selected.level=Math.Min(2,selected.TMabilityDefs.Count-1);
            alias.learned=true;alias.level=selected.level;
            draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,selected])!;
            type.GetField("Tier")!.SetValue(draft,0);
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"lower shared tier");
            TM_ClassState.RestoreSharedMagicProgression(p.magic);
            Check.Equal(0,selected.level,"old alias cannot undo explicit lower tier");
            Check.Equal(true,selected.learned,"tier downgrade keeps family learned");
        }
        finally{ClassProgressionFeature.Enabled=enabled;}
    }

    static void EditorForgetRecall(RuntimeFixture f,bool beta)
    {
        LoadBaseDefinitions(f);using var language=new EditorLanguage();
        var enabled=ClassProgressionFeature.Enabled;var game=Current.Game;
        try
        {
            ClassProgressionFeature.Enabled=beta;
            Current.Game=(Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));Set(Current.Game,"tickManager",new TickManager());
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading){ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
            var p=PawnWithComps(true,false);p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
            if(beta)
            {
                var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);
                var state=new ClassProgressionState(Vocation.Mage);state.TryAddFoundation("rwom.chronomancer",DisciplineDomain.Magic);Set(comp,"state",state);
            }
            var recall=p.magic.MagicData.MagicPowersC.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Recall));
            recall.learned=true;
            p.magic.recallSet=true;p.magic.recallSpell=true;p.magic.recallExpiration=50000;p.magic.recallPosition=new IntVec3(5,0,5);
            p.magic.recallNeedDefnames=new(){"Food"};p.magic.recallNeedValues=new(){.7f};
            TM_ClassState.AddRuntimeAbility(p.magic,TorannMagicDefOf.TM_Recall);
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
            var draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,recall])!;
            type.GetField("Learned")!.SetValue(draft,false);object?[] args=[true,null];
            var library=Assembly.Load("0Harmony");const string patchId="rwom.tests.editor-recall-rollback";
            var harmony=Activator.CreateInstance(library.GetType("HarmonyLib.Harmony")!,patchId)!;
            try
            {
                var prefix=Activator.CreateInstance(library.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!)!;
                harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[typeof(CompAbilityUser).GetMethod("UpdateAbilities"),prefix,null,null,null]);
                Check.Equal(false,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"failed marker cleanup returns refusal");
                Check.Equal(true,recall.learned&&p.magic.recallSet&&p.magic.recallSpell,"failed edit restores learned skill and active marker");
                Check.Equal(50000,p.magic.recallExpiration,"failed edit restores expiry");
                Check.Equal(new IntVec3(5,0,5),p.magic.recallPosition,"failed edit restores destination");
                Check.Equal(.7f,p.magic.recallNeedValues.Single(),"failed edit restores snapshot contents");
                Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_Recall),"failed edit restores return command");
            }
            finally{harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,[patchId]);}
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"forget active recall");
            Check.Equal(false,p.magic.recallSet,"forgetting recall invalidates current marker");
            Check.Equal(0,p.magic.recallExpiration,"marker expiry cleared");
            Check.Equal(default(IntVec3),p.magic.recallPosition,"marker destination cleared");
            Check.Equal(0,p.magic.recallNeedValues?.Count??0,"saved needs released");
            p.magic.ResolveChronomancerTimeMark();
            Check.Equal(false,p.magic.AbilityData.Powers.Any(a=>a.Def==TorannMagicDefOf.TM_Recall),"old marker cannot restore return command");
        }
        finally{ClassProgressionFeature.Enabled=enabled;Current.Game=game;}
    }

    static void EditorNativeChild(RuntimeFixture f,string id,string parentName,string childName,bool upgrade)
    {
        using var language=new EditorLanguage();
        LoadBaseDefinitions(f);
        var enabled=ClassProgressionFeature.Enabled;
        var profiles=DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        try
        {
            ClassProgressionFeature.Enabled=true;
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef{defName="EditorNativeChild",profileId=id,domain=DisciplineDomain.Magic});
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)ability.abilityClass=typeof(PawnAbility);
            var p=PawnWithComps(true,false);var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);
            var state=new ClassProgressionState(Vocation.Mage);state.TryAddFoundation(id,DisciplineDomain.Magic);Set(comp,"state",state);
            var owner=(id=="rwom.enchanter"?p.magic.MagicData.MagicPowersE:p.magic.MagicData.MagicPowersC).Single(x=>x.TMabilityDefs.Any(d=>d.defName==parentName));
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
            var draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,owner])!;
            type.GetField("Learned")!.SetValue(draft,true);
            if(upgrade)type.GetField("Versatility")!.SetValue(draft,3);
            object?[] args=[true,null];
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"native parent edit");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def.defName==childName),"native child command immediately present");
            Check.Equal(true,p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Any(d=>d.defName==childName)).learned,"native child saved as learned");
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"native parent reapply");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def.defName==childName),"native child not duplicated");
            if(parentName=="TM_Recall")Check.Equal(false,p.magic.recallSet,"learning recall does not fabricate a time marker");
        }
        finally{ClassProgressionFeature.Enabled=enabled;DefDatabase<ClassDisciplineDef>.Clear();foreach(var profile in profiles)DefDatabase<ClassDisciplineDef>.Add(profile);}
    }

    static void EditorLightSkip(RuntimeFixture f)
    {
        using var language=new EditorLanguage();
        LoadBaseDefinitions(f);
        var enabled=ClassProgressionFeature.Enabled;
        var profiles=DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        try
        {
            ClassProgressionFeature.Enabled=true;
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef{defName="EditorBrightmage",profileId="rwom.brightmage",domain=DisciplineDomain.Magic});
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)ability.abilityClass=typeof(PawnAbility);
            var p=PawnWithComps(true,false);var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);
            var state=new ClassProgressionState(Vocation.Mage);state.TryAddFoundation("rwom.brightmage",DisciplineDomain.Magic);Set(comp,"state",state);
            var owner=p.magic.MagicData.MagicPowersBrightmage.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_LightSkip));
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireSkillDraft")!;
            var draft=type.GetMethod("ForMagic")!.Invoke(null,[p.pawn,owner])!;
            type.GetField("Learned")!.SetValue(draft,true);
            type.GetField("Power")!.SetValue(draft,1);
            object?[] args=[true,null];
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"upgrade light skip");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_LightSkipMass),"first upgrade immediately grants mass light skip");
            Check.Equal(0,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_LightSkipGlobal),"global remains locked at first upgrade");
            type.GetField("Power")!.SetValue(draft,2);
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"second light skip upgrade");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_LightSkipGlobal),"second upgrade grants global light skip");
            Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"reapply upgrade");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_LightSkipMass),"mass child not duplicated");
        }
        finally{ClassProgressionFeature.Enabled=enabled;DefDatabase<ClassDisciplineDef>.Clear();foreach(var profile in profiles)DefDatabase<ClassDisciplineDef>.Add(profile);}
    }

    sealed class EditorLanguage : IDisposable
    {
        readonly LoadedLanguage previous=LanguageDatabase.activeLanguage,previousDefault=LanguageDatabase.defaultLanguage;
        public EditorLanguage()
        {
            var language=(LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            language.folderName="English";Set(language,"dataIsLoaded",true);Set(language,"workerInt",new LanguageWorker_English());
            const string key="TM_ProgressionStage_Foundation";
            language.keyedReplacements=new Dictionary<string,LoadedLanguage.KeyedReplacement>{[key]=new(){key=key,value="Foundation"}};
            const string role="TM_ProgressionVocation_WarriorMage";
            language.keyedReplacements[role]=new(){key=role,value="Warrior-mage"};
            LanguageDatabase.activeLanguage=LanguageDatabase.defaultLanguage=language;
        }
        public void Dispose(){LanguageDatabase.activeLanguage=previous;LanguageDatabase.defaultLanguage=previousDefault;}
    }

    static void EditorEmptySave(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var magic=new MagicData();var might=new MightData();
        var magicFlag=typeof(MagicData).GetField("EditorSkillsConfigured")!;
        var mightFlag=typeof(MightData).GetField("EditorSkillsConfigured")!;
        magicFlag.SetValue(magic,true);mightFlag.SetValue(might,true);
        string file=Path.Combine(f.WorkingDirectory,"editor-empty.xml");
        try
        {
            Scribe.saver.InitSaving(file,"editor");
            Scribe_Deep.Look(ref magic,"magic");Scribe_Deep.Look(ref might,"might");
            Scribe.saver.FinalizeSaving();
        }
        finally{Scribe.ForceStop();}
        MagicData loadedMagic=null!;MightData loadedMight=null!;
        try
        {
            Scribe.loader.InitLoading(file);
            Scribe_Deep.Look(ref loadedMagic,"magic");Scribe_Deep.Look(ref loadedMight,"might");
            Scribe.loader.FinalizeLoading();
        }
        finally{Scribe.ForceStop();}
        Check.Equal(true,(bool)magicFlag.GetValue(loadedMagic)!,"intentional magic empty state persists");
        Check.Equal(true,(bool)mightFlag.GetValue(loadedMight)!,"intentional might empty state persists");
        var p=PawnWithComps(true,true);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator));
        Set(p.magic,"magicData",loadedMagic);Set(p.might,"mightData",loadedMight);
        TM_ClassState.RestoreCurrentMagicRuntime(p.magic);TM_ClassState.RestoreCurrentMightRuntime(p.might);
        Check.Equal(false,loadedMagic.AllMagicPowers.Any(x=>x.learned),"save load does not revive magic starter");
        Check.Equal(false,loadedMight.AllMightPowers.Any(x=>x.learned),"save load does not revive might starter");
        var xml=XDocument.Load(file);
        foreach(var node in xml.Descendants("editorSkillsConfigured").ToList())node.Remove();
        xml.Save(file);
        try
        {
            Scribe.loader.InitLoading(file);
            Scribe_Deep.Look(ref loadedMagic,"magic");Scribe_Deep.Look(ref loadedMight,"might");
            Scribe.loader.FinalizeLoading();
        }
        finally{Scribe.ForceStop();}
        Check.Equal(false,(bool)magicFlag.GetValue(loadedMagic)!,"old magic save defaults to ordinary recovery");
        Check.Equal(false,(bool)mightFlag.GetValue(loadedMight)!,"old might save defaults to ordinary recovery");
    }

    static void EditorGlobalUpgrades(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var p=PawnWithComps(true,true);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator));
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireGlobalDraft");
        Check.NotNull(type,"global upgrade editor exists");
        var draft=type!.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        var rows=((System.Collections.IEnumerable)type.GetProperty("Rows")!.GetValue(draft)!).Cast<object>().ToList();
        Check.Equal(7,rows.Count,"three magic and four might global upgrades");
        var row=rows[0];var rt=row.GetType();
        rt.GetField("Level")!.SetValue(row,2);
        Check.Equal(0,p.magic.MagicData.MagicPowerSkill_global_eff[0].level,"draft is not applied while editing");
        object?[] args=[null];var apply=type.GetMethod("Apply")!;
        Check.Equal(true,(bool)apply.Invoke(draft,args)!,"apply globals: "+args[0]);
        Check.Equal(2,p.magic.MagicData.MagicPowerSkill_global_eff[0].level,"global upgrade committed");
        int points=p.magic.MagicData.MagicAbilityPoints;
        rt.GetField("Level")!.SetValue(row,3);
        var last=rows.Last();last.GetType().GetField("Level")!.SetValue(last,int.MaxValue);
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"one invalid row rejects whole batch");
        Check.Equal(2,p.magic.MagicData.MagicPowerSkill_global_eff[0].level,"rejected batch is atomic");
        Check.Equal(points,p.magic.MagicData.MagicAbilityPoints,"editor does not spend points");
        last.GetType().GetField("Level")!.SetValue(last,0);
        p.magic.MagicData.MagicPowerSkill_global_eff[0].level=1;
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"external upgrade invalidates draft");
        Check.Equal(1,p.magic.MagicData.MagicPowerSkill_global_eff[0].level,"stale draft preserves live value");
    }

    static void EditorResources(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var p=PawnWithComps(true,true);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.InnerFire));
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator));
        p.pawn.needs=new Pawn_NeedsTracker(p.pawn);
        p.pawn.ageTracker=new Pawn_AgeTracker(p.pawn);
        Set(p.pawn.ageTracker,"ageBiologicalTicksInt",25L*3600000);
        var mana=new Need_Mana(p.pawn){def=TorannMagicDefOf.TM_Mana};
        var stamina=new Need_Stamina(p.pawn){def=TorannMagicDefOf.TM_Stamina};
        p.pawn.needs.AllNeeds.Add(mana);p.pawn.needs.AllNeeds.Add(stamina);
        mana.CurLevel=.2f;stamina.CurLevel=.3f;
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireResourceDraft");
        Check.NotNull(type,"resource editor exists");
        var draft=type!.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        type.GetField("Mana")!.SetValue(draft,.5f);
        type.GetField("Stamina")!.SetValue(draft,float.NaN);
        object?[] args=[null];var apply=type.GetMethod("Apply")!;
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"nonfinite resource rejects whole batch");
        Check.Equal(.2f,mana.CurLevel,"invalid draft cannot partially fill mana");
        type.GetField("Stamina")!.SetValue(draft,.6f);
        Check.Equal(true,(bool)apply.Invoke(draft,args)!,"resource apply: "+args[0]);
        Check.Equal(.5f,mana.CurLevel,"mana set");Check.Equal(.6f,stamina.CurLevel,"stamina set");
        type.GetField("Mana")!.SetValue(draft,.7f);mana.CurLevel=.4f;
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"intervening mana use rejects stale draft");
        Check.Equal(.4f,mana.CurLevel,"spent mana is not overwritten");
        mana.CurLevel=1.5f;
        draft=type.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        Check.Equal(true,(bool)apply.Invoke(draft,args)!,"unchanged overcharge accepted");
        Check.Equal(1.5f,mana.CurLevel,"opening and applying cannot erase overcharge");
        type.GetField("Mana")!.SetValue(draft,1.7f);
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"editor cannot add overcharge above normal maximum");
        Check.Equal(1.5f,mana.CurLevel,"range refusal preserves overcharge");
        var def=TorannMagicDefOf.TM_Cooler;def.abilityClass=typeof(PawnAbility);def.shouldInitialize=true;
        var owner=p.magic.MagicData.MagicPowersStandalone.Single(x=>x.TMabilityDefs.Contains(def));
        owner.learned=true;owner.ticksUntilNextCast=345;
        p.magic.AddPawnAbility(def);
        var ability=p.magic.AbilityData.Powers.Single(a=>a.Def==def);ability.CooldownTicksLeft=123;
        var clockType=typeof(EditorClassChange).Assembly.GetType("TorannMagic.ClassProgression.SpiritRuntimeClock")!;
        var clock=Activator.CreateInstance(clockType,true)!;
        Set(clock,"pending",new Dictionary<string,int>{{def.defName,456}});
        Set(clock,"remaining",new Dictionary<string,int>{{def.defName,456}});
        Set(p.magic,"spiritRuntimeClock",clock);
        draft=type.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        type.GetField("ResetCooldowns")!.SetValue(draft,true);
        Check.Equal(123,ability.CooldownTicksLeft,"reset is staged until apply");
        Check.Equal(true,(bool)apply.Invoke(draft,args)!,"apply cooldown reset");
        Check.Equal(0,ability.CooldownTicksLeft,"runtime cooldown cleared");
        Check.Equal(-1,owner.ticksUntilNextCast,"legacy timer cleared");
        clockType.GetMethod("RestoreCooldowns",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(clock,[p.magic]);
        Check.Equal(0,ability.CooldownTicksLeft,"saved cooldown cannot return after reset");
        Check.Equal(true,owner.learned,"reset preserves ownership");
        draft=type.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        type.GetField("ResetCooldowns")!.SetValue(draft,true);
        Set(p.magic,"magicData",new MagicData());
        Check.Equal(false,(bool)apply.Invoke(draft,args)!,"replacement class data invalidates resource draft");
        Check.Equal("TM_EditorStale",(string)args[0]!,"replacement data reports stale draft");
    }

    static void EditorMagicStage(RuntimeFixture f)
    {
        var enabled=ClassProgressionFeature.Enabled;
        var profiles=DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        try
        {
            ClassProgressionFeature.Enabled=true;LoadBaseDefinitions(f);
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef {defName="EditorFire",profileId="rwom.fire",
                domain=DisciplineDomain.Magic,magicPowerList="magicPowerIF",adeptTrialId="editor.fire.adept",masterTrialId="editor.fire.master",
                spells=new List<DisciplineSpell>{new DisciplineSpell{ability=TorannMagicDefOf.TM_Fireclaw,stage=InitiationStage.Adept}}});
            var p=PawnWithComps(true,false);
            var state=new ClassProgressionState(Vocation.Mage);state.TryAddFoundation("rwom.fire",DisciplineDomain.Magic);
            var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);Set(comp,"state",state);
            p.magic.MagicData.MagicUserXP=120;p.magic.MagicData.MagicAbilityPoints=3;
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireStageEditor");
            Check.NotNull(type,"stage editor exists");var advance=type!.GetMethod("AdvanceMagic")!;
            object?[] args=[p.pawn,"rwom.fire",InitiationStage.Foundation,false,null];
            Check.Equal(false,(bool)advance.Invoke(null,args)!,"normal edit requires trial");
            Check.Equal(InitiationStage.Foundation,state.Find("rwom.fire").Stage,"refusal does not advance");
            args=[p.pawn,"rwom.fire",InitiationStage.Foundation,true,null];
            var revision=state.Revision;
            var before=p.magic.AbilityData.Powers.ToArray();
            var library=Assembly.Load("0Harmony");const string patchId="rwom.tests.editor-stage-rollback";
            var harmony=Activator.CreateInstance(library.GetType("HarmonyLib.Harmony")!,patchId)!;
            try
            {
                var prefix=Activator.CreateInstance(library.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!)!;
                harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[typeof(TM_ClassState).GetMethod("AddRuntimeAbility")!,prefix,null,null,null]);
                Check.Equal(false,(bool)advance.Invoke(null,args)!,"failed stage grant refuses cleanly");
                Check.Equal("TM_EditorStageFailed",(string)args[4]!,"stage failure explained");
                Check.Equal(InitiationStage.Foundation,state.Find("rwom.fire").Stage,"failed grant restores stage");
                Check.Equal(revision,state.Revision,"failed grant restores revision");
                Check.Equal(false,state.Find("rwom.fire").CompletedTrials.Contains("editor.fire.adept"),"failed bypass leaves no trial");
                Check.Equal(false,p.magic.MagicData.MagicPowersIF.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Fireclaw)).learned,"failed grant restores spell");
                Check.Equal(true,before.SequenceEqual(p.magic.AbilityData.Powers),"failed grant restores buttons");
            }
            finally{harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,[patchId]);}
            Check.Equal(true,(bool)advance.Invoke(null,args)!,"advanced edit advances: "+args[4]);
            Check.Equal(InitiationStage.Adept,state.Find("rwom.fire").Stage,"stage committed");
            Check.Equal(true,p.magic.MagicData.MagicPowersIF.Single(x=>x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Fireclaw)).learned,"stage spell learned");
            Check.Equal(1,p.magic.AbilityData.Powers.Count(a=>a.Def==TorannMagicDefOf.TM_Fireclaw),"stage spell on ability bar");
            Check.Equal(false,(bool)advance.Invoke(null,args)!,"replayed action cannot advance twice");
            Check.Equal(120,p.magic.MagicData.MagicUserXP,"editor preserves experience");
            Check.Equal(3,p.magic.MagicData.MagicAbilityPoints,"editor preserves points");
        }
        finally{ClassProgressionFeature.Enabled=enabled;DefDatabase<ClassDisciplineDef>.Clear();foreach(var profile in profiles)DefDatabase<ClassDisciplineDef>.Add(profile);}
    }

    static void EditorRealStages(RuntimeFixture f,string classId)
    {
        var enabled=ClassProgressionFeature.Enabled;var game=Current.Game;
        var previous=DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        using var custom=EmpathProgressionTests.LoadDefinitions(f);
        try
        {
            ClassProgressionFeature.Enabled=true;
            Current.Game=(Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game,"tickManager",new TickManager());Set(Current.Game,"uniqueIDsManager",new UniqueIDsManager());
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
            var customXml=XDocument.Load(Path.Combine(f.Repository,"v1.7/Defs/CustomDefs/TM_CustomPowerDef.xml"));
            foreach(string name in new[]{"TM_AwarenessBrand","TM_EmotionBrand","TM_FitnessBrand","TM_ProtectionBrand","TM_SiphonBrand","TM_VitalityBrand"})
            {
                if(DefDatabase<TM_CustomPowerDef>.GetNamedSilentFail(name)!=null)continue;
                var spec=customXml.Root!.Elements().Single(e=>(string?)e.Element("defName")==name).Element("customPower")!;
                DefDatabase<TM_CustomPowerDef>.Add(new TM_CustomPowerDef{defName=name,customPower=new TorannMagic.TMDefs.TM_CustomPower{
                    forMage=true,abilityDefs=spec.Element("abilityDefs")!.Elements().Select(e=>(AbilityUser.AbilityDef)DefDatabase<TMAbilityDef>.GetNamed(e.Value)).ToList()}});
            }
            TM_Data.ResetDefinitionCaches();
            DefDatabase<ClassDisciplineDef>.Clear();
            var xml=XDocument.Load(Path.Combine(f.Repository,"v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml"));
            foreach(var node in xml.Root!.Elements().Where(e=>(string?)e.Element("domain")=="Magic"&&e.Element("adeptTrialId")!=null))
                DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef{
                    defName=node.Element("defName")!.Value,profileId=node.Element("profileId")!.Value,domain=DisciplineDomain.Magic,
                    legacyTrait=DefDatabase<TraitDef>.GetNamedSilentFail(node.Element("legacyTrait")!.Value),
                    magicPowerList=(string?)node.Element("magicPowerList"),adeptTrialId=(string?)node.Element("adeptTrialId"),masterTrialId=(string?)node.Element("masterTrialId"),
                    spells=node.Element("spells")?.Elements().Select(e=>new DisciplineSpell{ability=DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value),stage=Enum.Parse<InitiationStage>(e.Element("stage")!.Value)}).ToList()??new List<DisciplineSpell>()});
            var profile=DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Single(p=>p.profileId==classId);
            var p=PawnWithComps(true,false);var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);
            var state=new ClassProgressionState(Vocation.Mage);state.TryAddFoundation(classId,DisciplineDomain.Magic);Set(comp,"state",state);
            var method=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireStageEditor")!.GetMethod("AdvanceMagic")!;
            var ownerMethod=typeof(ClassInitiation).GetMethod("Powers",BindingFlags.Static|BindingFlags.NonPublic)!;
            var owners=(List<MagicPower>)ownerMethod.Invoke(null,[p.magic.MagicData,profile])!;
            foreach(var spell in profile.spells.Where(s=>s.stage==InitiationStage.Foundation))owners.Single(o=>o.TMabilityDefs.Contains(spell.ability)).learned=true;
            if(classId=="rwom.shadow")
            {
                object?[] forbidden=[p.pawn,classId,InitiationStage.Foundation,true,null];
                Check.Equal(false,(bool)method.Invoke(null,forbidden)!,"shadow requires its lifecycle action");
                Check.Equal(InitiationStage.Foundation,state.Find(classId).Stage,"shadow is not promoted by book action");
                Check.Equal(0,state.Find(classId).CompletedTrials.Count,"refusal does not fabricate crossing trial");
                return;
            }
            foreach(var expected in new[]{InitiationStage.Foundation,InitiationStage.Adept})
            {
                string trial=expected==InitiationStage.Foundation?profile.adeptTrialId:profile.masterTrialId;
                state.Find(classId).RecordCompletedTrial(trial);
                object?[] args=[p.pawn,classId,expected,false,null];
                Check.Equal(true,(bool)method.Invoke(null,args)!,classId+" advance "+expected+": "+args[4]);
                var next=(InitiationStage)((int)expected+1);
                Check.Equal(next,state.Find(classId).Stage,"expected next stage");
                foreach(var spell in profile.spells.Where(s=>s.stage==next))
                    Check.Equal(true,owners.Single(o=>o.TMabilityDefs.Contains(spell.ability)).learned,"stage owner "+spell.ability.defName);
                Check.Equal(false,(bool)method.Invoke(null,args)!,"replayed stage refused");
            }
            var ascend=method.DeclaringType!.GetMethod("AscendMagic")!;
            Check.NotNull(ascend,"editor ascension action exists");
            object?[] ascension=[p.pawn,classId,false,null];
            Check.Equal(false,(bool)ascend.Invoke(null,ascension)!,"normal ascension requires recorded trial");
            Check.Equal(InitiationStage.Master,state.Find(classId).Stage,"refusal retains mastery");
            ascension=[p.pawn,classId,true,null];
            var oldRevision=state.Revision;
            var oldButtons=p.magic.AbilityData.Powers.ToArray();
            var oldLearned=owners.ToDictionary(o=>o,o=>o.learned);
            var oldFlags=typeof(CompAbilityUserMagic).GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)
                .Where(field=>field.FieldType==typeof(bool)&&field.Name.StartsWith("spell_"))
                .ToDictionary(field=>field,field=>(bool)field.GetValue(p.magic)!);
            var library=Assembly.Load("0Harmony");const string patchId="rwom.tests.editor-ascension-rollback";
            var harmony=Activator.CreateInstance(library.GetType("HarmonyLib.Harmony")!,patchId)!;
            try
            {
                var prefix=Activator.CreateInstance(library.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!)!;
                harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[typeof(TM_ClassState).GetMethod("AddRuntimeAbility")!,prefix,null,null,null]);
                Check.Equal(false,(bool)ascend.Invoke(null,ascension)!,"failed ascension grant refuses cleanly");
                Check.Equal("TM_EditorStageFailed",(string)ascension[3]!,"ascension failure explained");
                Check.Equal(InitiationStage.Master,state.Find(classId).Stage,"failed ascension restores mastery");
                Check.Equal(oldRevision,state.Revision,"failed ascension restores revision");
                Check.Equal(false,state.Find(classId).CompletedTrials.Contains(classId+".ascension"),"failed ascension leaves no bypass trial");
                Check.Equal(true,oldButtons.SequenceEqual(p.magic.AbilityData.Powers),"failed ascension restores buttons");
                foreach(var pair in oldLearned)Check.Equal(pair.Value,pair.Key.learned,"failed ascension restores learned owner");
                foreach(var pair in oldFlags)Check.Equal(pair.Value,(bool)pair.Key.GetValue(p.magic)!,"failed ascension restores "+pair.Key.Name);
            }
            finally{harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,[patchId]);}
            Check.Equal(true,(bool)ascend.Invoke(null,ascension)!,classId+" editor ascension: "+ascension[3]);
            Check.Equal(InitiationStage.Ascended,state.Find(classId).Stage,"ascension stage committed");
            foreach(var spell in profile.spells.Where(s=>s.stage==InitiationStage.Ascended))
                Check.Equal(classId!="rwom.necromancer"||spell.ability!=TorannMagicDefOf.TM_DeathBolt,
                    owners.Single(o=>o.TMabilityDefs.Contains(spell.ability)).learned,"ultimate owner "+spell.ability.defName);
            if(classId=="rwom.necromancer")Check.Equal(false,state.Find(classId).LichFormActive,"editor ascension does not perform lich transformation");
            Check.Equal(false,(bool)ascend.Invoke(null,ascension)!,"replayed ascension refused");
        }
        finally{ClassProgressionFeature.Enabled=enabled;Current.Game=game;DefDatabase<ClassDisciplineDef>.Clear();foreach(var profile in previous)DefDatabase<ClassDisciplineDef>.Add(profile);}
    }

    static bool SkipEditorPhysiology() => false;

    static void EditorMartialStages(RuntimeFixture f,string id,bool alternate,string? school=null)
    {
        var enabled=ClassProgressionFeature.Enabled;
        var game=Current.Game;
        var capacities=DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        const string patchId="rwom.tests.editor-martial-physiology";
        var harmonyAssembly=Assembly.Load("0Harmony");
        var harmony=Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.Harmony")!,patchId)!;
        try
        {
            // Preserve real hediff grants, but this fixture does not simulate pawn physiology.
            DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef{defName="EditorMartialCapacity"});
            var prefix=Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(SkipEditorPhysiology),BindingFlags.Static|BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange"),prefix,null,null,null]);
            Current.Game=(Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game,"tickManager",new TickManager());Set(Current.Game,"uniqueIDsManager",new UniqueIDsManager());
            ClassProgressionFeature.Enabled=true;LoadBaseDefinitions(f);
            using var deathKnightDefinitions=id=="rwom.deathknight"?DeathKnightCareerTests.Setup(f):null;
            using var commanderDefinitions=id=="rwom.commander"?CommanderCareerTests.Setup(f):null;
            using var apothecaryDefinitions=id=="rwom.apothecary"?ApothecaryCareerTests.Setup(f):null;
            using var soldierDefinitions=id=="rwom.supersoldier"?SuperSoldierCareerTests.Setup(f):null;
            foreach(var name in new[]{"TM_BladePassage","TM_BladeSevenSteps","TM_GladiatorSweep","TM_GladiatorManeuver","TM_SniperAimedShot","TM_SniperArmorFracture","TM_SniperSingleOpening","TM_RangerBreakthrough","TM_RangerSafeTrail","TM_MonkSilentMeridian","TM_MonkPalmSeal","TM_PsionicKineticCrucible","TM_FacelessEcho"})
                if(DefDatabase<TMAbilityDef>.GetNamedSilentFail(name)==null)f.AddAbility(name);
            foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
            var p=PawnWithComps(false,true);p.might.MightData.MightUserLevel=30;
            p.pawn.def.race.body=new BodyDef{corePart=new BodyPartRecord{def=new BodyPartDef{defName="EditorMartialBody"}}};
            var comp=new CompClassProgression{parent=p.pawn};p.pawn.AllComps.Add(comp);
            var state=new ClassProgressionState(Vocation.Warrior);state.TryAddFoundation(id,DisciplineDomain.Might);Set(comp,"state",state);
            var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireMartialEditor")!;
            Check.NotNull(type,"martial editor exists");
            var method=type.GetMethod("Advance")!;
            if(school!=null)
            {
                Check.Equal(true,(bool)type.GetMethod("NeedsSchool")!.Invoke(null,[p.pawn])!,"school required before promotion");
                Check.Equal(0,((System.Collections.IEnumerable)type.GetMethod("Choices")!.Invoke(null,[p.pawn,id,InitiationStage.Foundation])!).Cast<object>().Count(),"no silent school selection");
                var select=type.GetMethod("SelectSchool")!;
                object?[] schoolArgs=[p.pawn,"invalid",null];
                Check.Equal(false,(bool)select.Invoke(null,schoolArgs)!,"invalid school rejected");
                schoolArgs=[p.pawn,school,null];
                Check.Equal(true,(bool)select.Invoke(null,schoolArgs)!,"explicit school selected");
                Check.Equal(false,(bool)select.Invoke(null,schoolArgs)!,"school selection cannot replay");
                Check.Equal(InitiationStage.Foundation,state.Find(id).Stage,"school selection does not promote");
                var schoolData=typeof(DisciplineProgress).GetField("MartialData",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(state.Find(id))!;
                Check.Equal(school,(string)schoolData.GetType().GetField("School",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(schoolData)!,"school stored on discipline");
                Check.Equal(1,p.might.MightData.MightPowersSS.Count(x=>x.learned&&new[]{"TM_PistolSpec","TM_RifleSpec","TM_ShotgunSpec"}.Contains(x.abilityDef?.defName)),"exactly one weapon specialization learned");
            }
            foreach(var stage in new[]{InitiationStage.Foundation,InitiationStage.Adept,InitiationStage.Master})
            {
                var choices=((System.Collections.IEnumerable)type.GetMethod("Choices")!.Invoke(null,[p.pawn,id,stage])!).Cast<object>().ToList();
                Check.Equal(true,choices.Count>0,"stage offers choices");
                var choice=alternate?choices.Last():choices.First();string choiceId=(string)choice.GetType().GetField("Id")!.GetValue(choice)!;
                object?[] args=[p.pawn,id,stage,choiceId,false,null];
                Check.Equal(false,(bool)method.Invoke(null,args)!,"normal edit requires trial");
                args=[p.pawn,id,stage,choiceId,true,null];
                if(id=="rwom.gladiator"&&!alternate&&stage==InitiationStage.Adept)
                {
                    var revision=state.Revision;
                    var runtime=p.might.AbilityData.Powers.ToArray();
                    var failurePrefix=Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.HarmonyMethod")!,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!)!;
                    var refresh=typeof(TM_ClassState).GetMethod("RestoreCurrentMightRuntime")!;
                    harmony.GetType().GetMethod("Patch")!.Invoke(harmony,[refresh,failurePrefix,null,null,null]);
                    try
                    {
                        Check.Equal(false,(bool)method.Invoke(null,args)!,"failed martial refresh refuses cleanly");
                        Check.Equal("TM_EditorStageFailed",(string)args[5]!,"martial error explained");
                        Check.Equal(stage,state.Find(id).Stage,"martial failure restores stage");
                        Check.Equal(revision,state.Revision,"martial failure restores revision");
                        Check.Equal(false,state.Find(id).CompletedTrials.Contains("rwom.gladiator.holdLine"),"martial failure restores trial");
                        Check.Equal(true,runtime.SequenceEqual(p.might.AbilityData.Powers),"martial failure restores runtime");
                    }
                    finally
                    {
                        // Only remove the injected refresh prefix; retain the physiology fixture patch.
                        harmony.GetType().GetMethod("Unpatch",new[]{typeof(MethodBase),typeof(MethodInfo)})!.Invoke(harmony,[refresh,typeof(CharacterEditorTraitTests).GetMethod(nameof(FailEditorAbility),BindingFlags.Static|BindingFlags.NonPublic)!]);
                    }
                }
                Check.Equal(true,(bool)method.Invoke(null,args)!,id+" "+stage+" "+choiceId+": "+args[5]);
                Check.Equal((InitiationStage)((int)stage+1),state.Find(id).Stage,"martial stage advanced");
                Check.Equal(false,(bool)method.Invoke(null,args)!,"replay cannot change chosen branch");
            }
            Check.Equal(30,p.might.MightData.MightUserLevel,"editor preserves warrior level");
            Check.Equal(p.might.AbilityData.Powers.Count,p.might.AbilityData.Powers.Select(x=>x.Def).Distinct().Count(),"promotions do not duplicate runtime commands");
            if(school!=null)
            {
                var data=typeof(DisciplineProgress).GetField("MartialData",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(state.Find(id))!;
                Check.Equal(alternate,(bool)data.GetType().GetField("Support",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(data)!,"chosen ultimate retained");
                string technique=school=="TM_PistolSpec"?"TM_PistolWhip":school=="TM_RifleSpec"?"TM_SuppressingFire":"TM_Buckshot";
                Check.Equal(1,p.might.AbilityData.Powers.Count(x=>x.Def.defName==technique),"selected weapon technique granted once");
            }
        }
        finally
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,[patchId]);
            DefDatabase<PawnCapacityDef>.Clear();foreach(var def in capacities)DefDatabase<PawnCapacityDef>.Add(def);
            ClassProgressionFeature.Enabled=enabled;Current.Game=game;
        }
    }

    static void EditorLayout(RuntimeFixture f)
    {
        var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_CECOMPAT_ADAPTER")!);
        var type=asm.GetType("TorannMagic.Integrations.CharacterEditorCompat.CharacterEditorSummaryPanel");
        Check.NotNull(type,"embedded CE summary panel exists");
        foreach(var height in new[]{540,650,800})foreach(var traits in new[]{0,3,25})
        {
            var rects=(UnityEngine.Rect[])type!.GetMethod("Layout")!.Invoke(null,[420,335,height,traits])!;
            Check.Equal(true,rects[0].height>=25,"trait list retains a visible row");
            Check.Equal(true,rects[1].y>=rects[0].yMax,"summary does not cover traits");
            Check.Equal(true,rects[1].yMax<=height,"summary remains inside CE column");
            Check.Equal(true,rects[1].width<=280,"summary does not enter vanilla skill column");
        }
    }

    static void EditorClassSelection(RuntimeFixture f)
    {
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireClassEditor");
        Check.NotNull(type,"editor class selection API exists");
        LoadBaseDefinitions(f);
        foreach(var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        {ability.abilityClass=typeof(PawnAbility);ability.shouldInitialize=true;}
        var p=PawnWithComps(false,false);
        var method=type!.GetMethod("ChangeClass")!;
        object?[] args=[p.pawn,"Chronomancer",false,null];
        Check.Equal(true,(bool)method.Invoke(null,args)!,"classic class selected: "+args[3]);
        Check.Equal(true,p.magic.IsMagicUser,"class grant initializes resource owner");
        p.magic.MagicData.MagicUserLevel=5;
        args=[p.pawn,"UnknownEditorClass",false,null];
        Check.Equal(false,(bool)method.Invoke(null,args)!,"unknown class refused");
        Check.Equal(5,p.magic.MagicData.MagicUserLevel,"refusal preserves progression");
        args=[p.pawn,null,false,null];
        Check.Equal(true,(bool)method.Invoke(null,args)!,"class cleared");
        Check.Equal(false,p.magic.IsMagicUser,"clear removes magic authority");
        Check.Equal(false,p.pawn.story.traits.allTraits.Any(EditorClassChange.IsClass),"clear removes class traits");
    }

    static void EditorProgression20DefaultBetaGrant(RuntimeFixture f)
    {
        var previousEnabled = ClassProgressionFeature.Enabled;
        var previousGame = Current.Game;
        var savedProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        try
        {
            LoadBaseDefinitions(f);
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "tickManager", new TickManager());
            Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {
                ability.abilityClass = typeof(PawnAbility);
                ability.shouldInitialize = true;
            }
            foreach (var voc in new[] { "TM_VocationMage", "TM_VocationWarrior", "TM_VocationWarriorMage" })
                if (DefDatabase<TraitDef>.GetNamedSilentFail(voc) == null)
                    DefDatabase<TraitDef>.Add(new TraitDef { defName = voc, degreeDatas = [new TraitDegreeData()] });

            var fireNode = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml"))
                .Root!.Elements().Single(e => (string?)e.Element("profileId") == "rwom.fire");
            var fireBook = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            fireBook.defName = "EditorFireFoundationBook";
            var fireProfile = new ClassDisciplineDef
            {
                defName = "EditorFireProfile",
                profileId = "rwom.fire",
                domain = DisciplineDomain.Magic,
                legacyTrait = TorannMagicDefOf.InnerFire,
                magicPowerList = fireNode.Element("magicPowerList")!.Value,
                foundationBook = fireBook,
                spells = fireNode.Element("spells")!.Elements().Select(e => new DisciplineSpell
                {
                    ability = DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value),
                    stage = Enum.Parse<InitiationStage>(e.Element("stage")!.Value)
                }).ToList()
            };
            DefDatabase<ClassDisciplineDef>.Clear();
            DefDatabase<ClassDisciplineDef>.Add(fireProfile);

            var winType = typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.Window_GrimoireEditor")!;
            var editorType = typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireClassEditor")!;
            var defaultBeta = winType.GetMethod("DefaultBetaForEditor")!;
            var resolveSelected = winType.GetMethod("ResolveSelectedClassId")!;
            var changeClass = editorType.GetMethod("ChangeClass")!;

            // 1. With Progression 2.0 OFF, editor defaults beta=false; with Progression 2.0 ON, even unclassed pawns default beta=true!
            var p = PawnWithComps(false, false);
            var comp = new CompClassProgression { parent = p.pawn };
            p.pawn.AllComps.Add(comp);

            ClassProgressionFeature.Enabled = false;
            Check.Equal(false, (bool)defaultBeta.Invoke(null, [p.pawn])!, "Classic setting defaults editor beta=false");

            ClassProgressionFeature.Enabled = true;
            bool betaForUnclassed = (bool)defaultBeta.Invoke(null, [p.pawn])!;
            Check.Equal(true, betaForUnclassed, "Progression 2.0 setting defaults editor beta=true on unclassed pawn");

            // 2. Granting Fire Mage using the editor's default beta flag grants Progression 2.0 Foundation (NOT Classic + random skills)
            object?[] grantArgs = [p.pawn, "InnerFire", betaForUnclassed, null];
            Check.Equal(true, (bool)changeClass.Invoke(null, grantArgs)!, "Progression 2.0 Fire Mage grant succeeds: " + grantArgs[3]);
            Check.NotNull(comp.State, "CompClassProgression.State created");
            var firePath = comp.State!.Find("rwom.fire");
            Check.NotNull(firePath, "rwom.fire discipline active");
            Check.Equal(InitiationStage.Foundation, firePath!.Stage, "starts deterministically at Foundation stage");
            var keepClassicField = typeof(CompClassProgression).GetField("DebugKeepClassic", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Check.Equal(false, (bool)keepClassicField.GetValue(comp)!, "not marked classic");
            Check.Equal(false, p.pawn.story.traits.HasTrait(TorannMagicDefOf.InnerFire), "no legacy InnerFire trait");
            Check.Equal(true, p.pawn.story.traits.HasTrait(DefDatabase<TraitDef>.GetNamed("TM_VocationMage")), "has TM_VocationMage trait");
            Check.Equal("InnerFire", (string?)resolveSelected.Invoke(null, [p.pawn]), "ResolveSelectedClassId highlights active Beta discipline");

            var foundationDefs = fireProfile.spells.Where(s => s.stage == InitiationStage.Foundation).Select(s => s.ability).ToHashSet();
            var higherDefs = fireProfile.spells.Where(s => s.stage > InitiationStage.Foundation).Select(s => s.ability).ToHashSet();
            foreach (var fDef in foundationDefs)
                Check.Equal(true, p.magic.MagicData.MagicPowersIF.Single(mp => mp.TMabilityDefs.Contains(fDef)).learned, "Foundation spell learned: " + fDef.defName);
            foreach (var hDef in higherDefs)
                Check.Equal(false, p.magic.MagicData.MagicPowersIF.Single(mp => mp.TMabilityDefs.Contains(hDef)).learned, "Higher stage spell locked: " + hDef.defName);

            // 3. Even if Classic mode is explicitly requested on a recruited pawn (magicPowersInitializedForColonist=false, colonistPowerCheck=false),
            // ResolveFactionChange / PostInitialize must NEVER wipe skills and roll Rand.Chance Torn-Script skills.
            var recruited = PawnWithComps(false, false);
            recruited.pawn.AllComps.Add(new CompClassProgression { parent = recruited.pawn });
            recruited.magic.magicPowersInitializedForColonist = false;
            typeof(CompAbilityUserMagic).GetField("colonistPowerCheck", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(recruited.magic, false);

            object?[] classicArgs = [recruited.pawn, "InnerFire", false, null];
            Check.Equal(true, (bool)changeClass.Invoke(null, classicArgs)!, "explicit classic grant succeeds: " + classicArgs[3]);
            Check.Equal(true, recruited.magic.magicPowersInitializedForColonist, "colonist init flag locked");
            var learnedBefore = recruited.magic.MagicData.MagicPowersIF.Where(mp => mp.learned).Select(mp => mp.abilityDef.defName).OrderBy(x => x).ToArray();
            recruited.magic.ResolveFactionChange();
            recruited.magic.PostInitialize();
            var learnedAfter = recruited.magic.MagicData.MagicPowersIF.Where(mp => mp.learned).Select(mp => mp.abilityDef.defName).OrderBy(x => x).ToArray();
            Check.Equal(true, learnedBefore.SequenceEqual(learnedAfter), "ResolveFactionChange/PostInitialize cannot reroll random Torn-Script skills");
        }
        finally
        {
            Current.Game = previousGame;
            ClassProgressionFeature.Enabled = previousEnabled;
            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var prof in savedProfiles) DefDatabase<ClassDisciplineDef>.Add(prof);
        }
    }

    static void ProgressDraft(RuntimeFixture f)
    {
        var type=typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireProgressDraft");
        Check.NotNull(type,"progression draft API exists");
        LoadBaseDefinitions(f);
        var p=PawnWithComps(true,false);
        p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
        var data=p.magic.MagicData;
        data.MagicUserLevel=2;data.MagicUserXP=100;data.MagicAbilityPoints=1;
        var draft=type!.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        var points=type.GetField("MagicPoints")!;
        points.SetValue(draft,9);
        Check.Equal(1,data.MagicAbilityPoints,"draft edit does not mutate pawn");
        points.SetValue(draft,-1);
        object?[] args=[null];
        Check.Equal(false,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"invalid draft rejected");
        Check.Equal(1,data.MagicAbilityPoints,"invalid apply leaves points untouched");
        points.SetValue(draft,9);
        Check.Equal(true,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"valid point edit: "+args[0]);
        Check.Equal(9,data.MagicAbilityPoints,"explicit apply commits points");
        draft=type.GetMethod("Capture")!.Invoke(null,[p.pawn])!;
        points.SetValue(draft,12);
        data.MagicAbilityPoints=10;
        Check.Equal(false,(bool)type.GetMethod("Apply")!.Invoke(draft,args)!,"stale draft cannot overwrite newer pawn progress");
        Check.Equal(10,data.MagicAbilityPoints,"newer progress preserved");
    }

    static void Summary(RuntimeFixture f)
    {
        var type = typeof(EditorClassChange).Assembly.GetType("TorannMagic.GrimoireEditing.GrimoireEditorSummary");
        Check.NotNull(type, "neutral grimoire editor summary API exists");
        LoadBaseDefinitions(f);
        var p = PawnWithComps(false, false);
        var magicField = typeof(CompAbilityUserMagic).GetField("magicData", BindingFlags.NonPublic|BindingFlags.Instance)!;
        var mightField = typeof(CompAbilityUserMight).GetField("mightData", BindingFlags.NonPublic|BindingFlags.Instance)!;
        var oldMagic = magicField.GetValue(p.magic);
        var oldMight = mightField.GetValue(p.might);
        var read = type!.GetMethod("Read")!;
        var summary = read.Invoke(null, [p.pawn])!;
        Check.Equal(0, (int)type.GetField("LearnedCount")!.GetValue(summary)!, "classless summary count");
        Check.Same(oldMagic!, magicField.GetValue(p.magic)!, "summary does not create magic data");
        Check.Same(oldMight!, mightField.GetValue(p.might)!, "summary does not create might data");
        var first = f.AddAbility("EditorSummaryFirst");
        var second = f.AddAbility("EditorSummarySecond");
        var passive = f.AddAbility("EditorSummaryPassive");
        var a = (MagicPower)RuntimeHelpers.GetUninitializedObject(typeof(MagicPower));
        a.learned=true; a.TMabilityDefs=[first,second];
        var rankDuplicate = (MagicPower)RuntimeHelpers.GetUninitializedObject(typeof(MagicPower));
        rankDuplicate.learned=true; rankDuplicate.TMabilityDefs=[second];
        var b = (MightPower)RuntimeHelpers.GetUninitializedObject(typeof(MightPower));
        b.learned=true; b.TMabilityDefs=[passive];
        var count=type.GetMethod("CountLearnedFamilies")!.Invoke(null,new object[]{new[]{a,a,rankDuplicate},new[]{b,b}});
        Check.Equal(2,(int)count!,"rank aliases, repeated owners and passives counted once");
        b.learned=false;
        count=type.GetMethod("CountLearnedFamilies")!.Invoke(null,new object[]{new[]{a,rankDuplicate},new[]{b}});
        Check.Equal(1,(int)count!,"unlearned passive excluded");
    }

    static void DirectVocation(RuntimeFixture f, Vocation role)
    {
        var enabled = ClassProgressionFeature.Enabled;
        try
        {
            ClassProgressionFeature.Enabled = true;
            LoadBaseDefinitions(f);
            foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            { ability.abilityClass = typeof(PawnAbility); ability.shouldInitialize = true; }
            var name = "TM_Vocation" + role;
            var def = DefDatabase<TraitDef>.GetNamedSilentFail(name);
            if (def == null) { def = new TraitDef { defName = name, degreeDatas = [new TraitDegreeData()] }; DefDatabase<TraitDef>.Add(def); }
            var p = PawnWithComps(false, false);
            var before = EditorClassChange.Capture(p.pawn);
            p.pawn.story.traits.allTraits.Add(new Trait(def));
            Check.Equal(true, EditorClassChange.Apply(p.pawn, before, out var error), "direct vocation accepted: " + error);
            Check.Equal(true, p.pawn.story.traits.HasTrait(def), "selected vocation remains visible before landing");
            var comp = p.pawn.GetComp<CompClassProgression>();
            Check.NotNull(comp?.State, "direct vocation creates beta owner");
            Check.Equal(role, comp!.State.Vocation, "selected role owns progression");
            Check.Equal(0, comp.State.Disciplines.Count, "vocation does not invent a class or mastery");
            Check.Equal((role & Vocation.Mage) != 0, p.magic.IsMagicUser, "magic resource authority");
            Check.Equal((role & Vocation.Warrior) != 0, p.might.IsMightUser, "might resource authority");
            p.magic.MagicData.MagicUserLevel = 7;
            var state = comp.State;
            before = EditorClassChange.Capture(p.pawn);
            p.pawn.story.traits.allTraits.Add(new Trait(def));
            Check.Equal(true, EditorClassChange.Apply(p.pawn, before, out error), "repeat selection accepted");
            Check.Same(state, comp.State, "repeat selection retains progression owner");
            Check.Equal(7, p.magic.MagicData.MagicUserLevel, "repeat selection keeps investment");
            Check.Equal(1, p.pawn.story.traits.allTraits.Count(t => t.def == def), "no duplicate vocation");
            var save = Path.Combine(f.WorkingDirectory, "ce-vocation-" + role + ".xml");
            var savedState = comp.State;
            try { Scribe.saver.InitSaving(save, "regression"); Scribe_Deep.Look(ref savedState, "state"); Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); }
            ClassProgressionState loaded = null!;
            try { Scribe.loader.InitLoading(save); Scribe_Deep.Look(ref loaded, "state"); Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            Check.Equal(role, loaded.Vocation, "direct vocation saved role");
            before = EditorClassChange.Capture(p.pawn);
            p.pawn.story.traits.allTraits.RemoveAll(t => t.def == def);
            Check.Equal(true, EditorClassChange.Apply(p.pawn, before, out error), "vocation removal accepted");
            Check.Same(null!, comp.State!, "removal clears beta owner");
            before = EditorClassChange.Capture(p.pawn);
            p.pawn.story.traits.allTraits.Add(new Trait(def));
            Check.Equal(true, EditorClassChange.Apply(p.pawn, before, out error), "re-add vocation accepted");
            Check.Equal((role & Vocation.Mage) != 0 ? 7 : 0, p.magic.MagicData.MagicUserLevel, "remove/re-add retains only same-domain credit");
        }
        finally { ClassProgressionFeature.Enabled = enabled; }
    }

    static void Beta(RuntimeFixture f)
    {
        var previous = ClassProgressionFeature.Enabled;
        var game = Current.Game;
        var profiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        try
        {
            ClassProgressionFeature.Enabled = true;
            LoadBaseDefinitions(f);
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Current.Game, "tickManager", new TickManager()); Set(Current.Game, "uniqueIDsManager", new UniqueIDsManager());
            foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            { ability.abilityClass = typeof(PawnAbility); ability.shouldInitialize = true; }
            foreach (var name in new[] { "TM_VocationMage", "TM_VocationWarrior" })
                if (DefDatabase<TraitDef>.GetNamedSilentFail(name) == null)
                    DefDatabase<TraitDef>.Add(new TraitDef { defName=name, degreeDatas=[new TraitDegreeData()] });
            var node = XDocument.Load(Path.Combine(f.Repository,"v1.7/Defs/CustomDefs/TM_ClassDisciplines.xml"))
                .Root!.Elements().Single(e=>(string?)e.Element("profileId")=="rwom.technomancer");
            var book=(ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));book.defName="EditorTechnoBook";
            var profile=new ClassDisciplineDef { defName="EditorTechno",profileId="rwom.technomancer",domain=DisciplineDomain.Magic,
                legacyTrait=TorannMagicDefOf.Technomancer,magicPowerList=node.Element("magicPowerList")!.Value,foundationBook=book,
                spells=node.Element("spells")!.Elements().Select(e=>new DisciplineSpell { ability=DefDatabase<TMAbilityDef>.GetNamed(e.Element("ability")!.Value), stage=Enum.Parse<InitiationStage>(e.Element("stage")!.Value) }).ToList() };
            DefDatabase<ClassDisciplineDef>.Clear();DefDatabase<ClassDisciplineDef>.Add(profile);
            var p=PawnWithComps(true,false);
            var knowledge=new AbilityKnowledgeComp {parent=p.pawn};p.pawn.AllComps.Add(knowledge);
            knowledge.GetOrCreate("rwom.editor_old_spell",2).learned=true;
            knowledge.ImportLegacy();
            var comp=new CompClassProgression {parent=p.pawn};p.pawn.AllComps.Add(comp);
            comp.BeginNewProgression(Vocation.Mage);comp.State.TryAddFoundation("rwom.chronomancer",DisciplineDomain.Magic);
            p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer));
            p.magic.MagicData.MagicUserLevel=12;p.magic.MagicData.MagicUserXP=3456;p.magic.MagicData.MagicAbilityPoints=3;
            p.magic.MagicData.AllMagicPowerSkills.First().level=2;
            void Edit(Action action)
            {
                var snapshot=EditorClassChange.Capture(p.pawn);action();
                Check.Equal(true,EditorClassChange.Apply(p.pawn,snapshot,out var error),"editor transaction: "+error);
            }
            Edit(()=>p.pawn.story.traits.allTraits.Clear());
            Check.Same(null!,comp.State!,"removal clears class path");
            var creditField=typeof(CompClassProgression).GetField("EditorCredit",BindingFlags.NonPublic|BindingFlags.Instance)!;
            var credit=(EditorExperience)creditField.GetValue(comp)!;
            var file=Path.Combine(f.WorkingDirectory,"editor-credit.xml");
            try { Scribe.saver.InitSaving(file,"regression"); Scribe_Deep.Look(ref credit,"credit"); Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); }
            EditorExperience loaded=null!;
            try { Scribe.loader.InitLoading(file);Scribe_Deep.Look(ref loaded,"credit");Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            creditField.SetValue(comp,loaded);
            Check.Equal(3456,loaded.MagicXP,"experience credit survives save");
            Edit(()=>p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Technomancer)));
            Check.NotNull(comp.State.Find("rwom.technomancer"),"new foundation is authoritative");
            Check.Equal(12,p.magic.MagicData.MagicUserLevel,"beta same branch level transferred");
            Check.Equal(3456,p.magic.MagicData.MagicUserXP,"beta same branch XP transferred");
            Check.Equal(12,p.magic.MagicData.MagicAbilityPoints,"one unspent point per retained level");
            Check.Equal(false,p.magic.MagicData.AllMagicPowerSkills.Any(s=>s.level!=0),"upgrades reset");
            Check.Same(null!,knowledge.Find("rwom.editor_old_spell")!,"old knowledge cannot resurrect reset progression");
            Check.Equal(true,knowledge.Find(SpellIds.Of(TorannMagicDefOf.TM_TechnoWeapon))?.learned==true,"new class immediately visible to knowledge readers");
            Check.Same(null!,creditField.GetValue(comp)!,"credit consumed once");
            var state=comp.State;var data=p.magic.MagicData;
            Edit(()=>{});
            Check.Same(state,comp.State,"no-op retains state");Check.Same(data,p.magic.MagicData,"no-op retains owner");
            Edit(()=>p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Technomancer)));
            Check.Equal(0,p.pawn.story.traits.allTraits.Count(t=>t.def==TorannMagicDefOf.Technomancer),"beta foundation keeps only vocation trait, not legacy class trait");
            Check.Same(data,p.magic.MagicData,"reselecting same class does not reset investments");
            if (DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_GladiatorSweep") == null)
            {
                var sweep=f.AddAbility("TM_GladiatorSweep");sweep.abilityClass=typeof(PawnAbility);
                sweep.MainVerb=new VerbProperties_Ability {verbClass=typeof(Verb_UseAbility)};
            }
            Edit(()=> { p.pawn.story.traits.allTraits.Clear();p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Gladiator)); });
            Check.Equal(Vocation.Warrior,comp.State.Vocation,"cross-domain becomes warrior");
            Check.Equal(0,p.might.MightData.MightUserXP,"cross-domain starts at zero, not constructor default XP");
            Check.Equal(0,p.might.MightData.MightUserLevel,"cross-domain level resets");
        }
        finally
        {
            Current.Game=game;ClassProgressionFeature.Enabled=previous;
            DefDatabase<ClassDisciplineDef>.Clear();foreach(var profile in profiles)DefDatabase<ClassDisciplineDef>.Add(profile);
        }
    }

    static void Run(RuntimeFixture f, bool beta)
    {
        var previous = TorannMagic.ClassProgression.ClassProgressionFeature.Enabled;
        TorannMagic.ClassProgression.ClassProgressionFeature.Enabled = beta;
        try
        {
        LoadBaseDefinitions(f);
        foreach (var ability in DefDatabase<TMAbilityDef>.AllDefsListForReading)
        { ability.abilityClass = typeof(PawnAbility); ability.shouldInitialize = true; }
        var asm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_CECOMPAT_ADAPTER")!);
        var bridge = asm.GetType("TorannMagic.Integrations.CharacterEditorCompat.CharacterEditorTraitBridge");
        Check.NotNull(bridge, "CE trait mutation bridge exists");
        var p = PawnWithComps(false, false);
        void Edit(Action mutation)
        {
            var state = bridge!.GetMethod("Before")!.Invoke(null, [p.pawn]);
            mutation();
            bridge.GetMethod("After")!.Invoke(null, [p.pawn, state]);
        }
        bool Has(string name) => p.magic.AbilityData.Powers.Any(a => a.Def.defName == name);
        Edit(() => { });
        Check.Equal(false, p.magic.IsMagicUser, "unrelated edit cannot grant magic");
        Edit(() => p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer)));
        Check.Equal(true, p.magic.IsMagicUser, "unspawned pawn becomes a mage immediately");
        Check.Equal(true, p.magic.AbilityData.Powers.Any(), "starter spells granted before spawning");
        p.magic.MagicData.MagicUserLevel = 12;
        p.magic.MagicData.MagicAbilityPoints = 8;
        var scroll = p.magic.MagicData.MagicPowersStandalone.Single(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler));
        scroll.learned = true;
        TM_ClassState.RestoreCurrentMagicRuntime(p.magic);
        var count = p.magic.AbilityData.Powers.Count;
        Edit(() => { });
        Check.Equal(count, p.magic.AbilityData.Powers.Count, "unchanged edit is idempotent");
        Edit(() => { p.pawn.story.traits.allTraits.Clear(); p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Technomancer)); });
        Check.Equal(true, Has("TM_TechnoBit"), "replacement grants Technomancer");
        Check.Equal(false, Has("TM_AlterFate"), "replacement revokes Chronomancer runtime");
        Check.Equal(0, p.pawn.GetCompAbilityUserMagic().MagicData.MagicUserLevel, "classic class replacement resets level");
        Check.Equal(0, p.pawn.GetCompAbilityUserMagic().MagicData.MagicAbilityPoints, "classic class replacement resets points");
        Check.Equal(true, Has("TM_Cooler"), "independent scroll remains usable after replacement");
        Edit(() => p.pawn.story.traits.allTraits.Clear());
        Check.Equal(false, Has("TM_TechnoBit"), "removal revokes class runtime");
        Check.Equal(false, Has("TM_Cooler"), "classless pawn has no active spell commands");
        Check.Equal(true, p.magic.MagicData.MagicPowersStandalone.Single(x => x.TMabilityDefs.Contains(TorannMagicDefOf.TM_Cooler)).learned, "scroll learning retained without ranks");
        Edit(() => p.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Chronomancer)));
        Check.Equal(true, Has("TM_Cooler"), "scroll available again with new class");
        }
        finally { TorannMagic.ClassProgression.ClassProgressionFeature.Enabled = previous; }
    }
}
