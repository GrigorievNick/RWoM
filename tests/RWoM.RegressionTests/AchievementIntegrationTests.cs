using System.Reflection;
using System.Runtime.CompilerServices;
using Verse;

namespace RWoM.RegressionTests;
internal static class AchievementIntegrationTests
{
    static readonly List<string> observedDeliveries = new();
    static bool ObserveDelivery(string __0) { observedDeliveries.Add(__0); return false; }
    public static IEnumerable<TestCase> Cases()
    {
        if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")))yield break;
        foreach(var scenario in new[]{"Success","ExceptionAfterDetach","AliveException","SavedPending"})
            yield return new("Achievements.SpiritTransaction."+scenario,f=>
            {
                Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_VENDOR")!);
                var adapter=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")!);
                var hook=adapter.GetType("TorannMagic.Achievements.SpiritOutcomeHook",true)!;
                var flags=BindingFlags.Static|BindingFlags.NonPublic;
                var target=(MethodBase)hook.GetMethod("TargetMethod",flags)!.Invoke(null,null)!;
                var harmonyAssembly=Assembly.Load("0Harmony");
                var id="rwom.achievement-recovery-test."+Guid.NewGuid();
                var harmony=Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.Harmony")!,id)!;
                object HM(MethodInfo method)=>Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.HarmonyMethod")!,method)!;
                var patch=harmony.GetType().GetMethod("Patch")!;
                observedDeliveries.Clear();
                try
                {
                    patch.Invoke(harmony,new object?[]{target,HM(hook.GetMethod("Prefix",flags)!),HM(hook.GetMethod("Postfix",flags)!),null,null});
                    patch.Invoke(harmony,new object?[]{adapter.GetType("TorannMagic.Achievements.MilestoneDelivery",true)!.GetMethod("Committed",flags),HM(typeof(AchievementIntegrationTests).GetMethod(nameof(ObserveDelivery),flags)!),null,null,null});
                    SpiritRebirthRitualTransactionTests.Run(f,c=>
                    {
                        var tests=typeof(SpiritRebirthRitualTransactionTests);
                        if(scenario=="SavedPending")tests.GetMethod("Save",flags)!.Invoke(null,new object?[]{f,c,false,null});
                        else tests.GetMethod(scenario,flags)!.Invoke(null,new object[]{c});
                    });
                    Check.Equal(scenario=="Success"?"rebirth":"",string.Join(',',observedDeliveries),"actual hooked transaction delivery after success/retry/recovery");
                }
                finally {harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony,new object[]{id});observedDeliveries.Clear();}
            });
        yield return new("Achievements.OutcomeAdmission", f =>
        {
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")!);
            var type=asm.GetType("TorannMagic.Achievements.OutcomeAdmission",true)!;
            bool Rebirth(bool old,bool now,bool paid,bool player,string result)=>(bool)type.GetMethod("Rebirth")!.Invoke(null,new object[]{old,now,paid,player,result})!;
            Check.Equal(true,Rebirth(false,true,true,true,"ConvertedHeld"),"fresh paid conversion");
            Check.Equal(false,Rebirth(true,true,true,true,"ConvertedHeld"),"already completed saved ritual");
            Check.Equal(false,Rebirth(false,true,false,true,"ConvertedHeld"),"unpaid conversion");
            Check.Equal(false,Rebirth(false,true,true,true,"RecoveryRequired"),"pending recovery");
            Check.Equal(false,Rebirth(false,true,true,false,"ConvertedHeld"),"other faction");
            bool Ship(bool old,bool now,bool magic,bool player,bool dlc)=>(bool)type.GetMethod("Ship")!.Invoke(null,new object[]{old,now,magic,player,dlc})!;
            Check.Equal(true,Ship(false,true,true,true,true),"magical departure committed");
            Check.Equal(false,Ship(false,false,true,true,true),"cancelled departure");
            Check.Equal(false,Ship(false,true,false,true,true),"ordinary ship");
            Check.Equal(false,Ship(true,true,true,true,true),"existing world object is not a new launch");
            Check.Equal(false,Ship(false,true,true,true,false),"no Odyssey");
        });
        yield return new("Achievements.ClassHookTargets", f =>
        {
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")!);
            var type=asm.GetType("TorannMagic.Achievements.ClassOutcomeHooks",true)!;
            var targets=((IEnumerable<MethodBase>)type.GetMethod("TargetMethods",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,null)!).ToArray();
            Check.Equal(26,targets.Length,"explicit mage, martial, Wanderer, Corpse Child and custom-class transaction inventory");
            Check.Equal(26,targets.Distinct().Count(),"no duplicate overload hooks");
            Check.Equal(false,targets.Any(m=>m.DeclaringType!.Name.Contains("Conversion")||m.DeclaringType.Name.Contains("Editor")||m.Name.Contains("Generated")||m.Name.Contains("TryAdd")),"imports, editors and storage are not event sources");
            Check.Equal(3,targets.Single(m=>m.Name=="CompleteBook").GetParameters().Length,"only nondelegating book overload hooked");
        });
        yield return new("Achievements.ClassOutcomeDiff", f =>
        {
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")!);
            var type=asm.GetType("TorannMagic.Achievements.MilestoneTransitions",true)!;
            var method=type.GetMethod("Compare")!;
            string Diff(int before,int after,int domain=1,bool success=true)
            {
                var old=new Dictionary<string,int>();if(before>0)old["class"]=before;
                var current=new Dictionary<string,int>{{"class",after}};
                return string.Join(',',(IEnumerable<string>)method.Invoke(null,new object[]{old,current,new Dictionary<string,int>{{"class",domain}},success})!);
            }
            Check.Equal("dedication",Diff(0,1),"earned foundation");
            Check.Equal("",Diff(1,2),"adept is not mastery");
            Check.Equal("mastery",Diff(2,3),"earned mastery");
            Check.Equal("ascension",Diff(3,4),"earned ascension");
            Check.Equal("mastery,hybrid",Diff(2,3,3),"hybrid mastery earned in both domains");
            Check.Equal("",Diff(3,3),"unchanged imported mastery is not an outcome");
            Check.Equal("",Diff(2,3,1,false),"failed transaction rejected");
            Check.Equal("",Diff(0,4),"injected advanced state is not an earned foundation");
        });
        yield return new("Achievements.TrackerReceipt", f =>
        {
            Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_VENDOR")!);
            var asm=Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_ACHIEVEMENTS_ADAPTER")!);
            var type=asm.GetType("TorannMagic.Achievements.RWoMMilestoneTracker",true)!;
            IExposable tracker=(IExposable)Activator.CreateInstance(type)!;
            type.GetField("milestone")!.SetValue(tracker,"mastery");
            var observe=type.GetMethod("Observe")!;
            bool Observe(string key,bool committed)=>(bool)observe.Invoke(tracker,new object[]{key,committed})!;
            bool Pending(IExposable value)=>(bool)type.GetProperty("UnlockOnStartup")!.GetValue(value)!;
            Check.Equal(false,Pending(tracker),"no imported/historical unlock without receipt");
            Check.Equal(false,Observe("mastery",false),"cancelled action rejected");
            Check.Equal(false,Observe("ascension",true),"other milestone rejected");
            Check.Equal(false,Pending(tracker),"rejections leave no receipt");
            Check.Equal(true,Observe("mastery",true),"committed milestone recorded");
            Check.Equal(true,Observe("mastery",true),"receipt remains deliverable until host card unlocks");
            var pack=(ModContentPack)RuntimeHelpers.GetUninitializedObject(typeof(ModContentPack));
            pack.assemblies=new ModAssemblyHandler(pack);pack.assemblies.loadedAssemblies.Add(asm);
            LoadedModManager.RunningModsListForReading.Add(pack);
            try
            {
            Check.Same(type,GenTypes.GetTypeInAnyAssembly(type.FullName!),"native loader resolves optional tracker assembly");
            var file=Path.Combine(f.WorkingDirectory,"achievement-receipt.xml");
            try { Scribe.saver.InitSaving(file,"regression");Scribe_Deep.Look(ref tracker,"tracker");Scribe.saver.FinalizeSaving(); }
            finally { Scribe.ForceStop(); }
            IExposable loaded=null!;
            try { Scribe.loader.InitLoading(file);Scribe_Deep.Look(ref loaded,"tracker");Scribe.loader.FinalizeLoading(); }
            finally { Scribe.ForceStop(); }
            Check.Equal(true,Pending(loaded),"committed receipt survives native Scribe");
            Check.Equal("mastery",(string)type.GetField("milestone")!.GetValue(loaded)!,"saved milestone identity retained");
            }
            finally { LoadedModManager.RunningModsListForReading.Remove(pack); }
        });
    }
}
