using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.ColonyAtlas;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock2Tests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock2.CoreResourceProvidersAndCustomRegistry", CoreResourceProvidersAndCustomRegistry);
        yield return new("MegaUpdateBlock2.CoreEventBusLifecycleAndIsolation", CoreEventBusLifecycleAndIsolation);
        yield return new("MegaUpdateBlock2.MultiplayerSyncTargetContract", MultiplayerSyncTargetContract);
        yield return new("MegaUpdateBlock2.CombatExtendedPawnHediffAndAtlasArmorScaling", CombatExtendedPawnHediffAndAtlasArmorScaling);
        yield return new("MegaUpdateBlock2.GizmoFinderRWoMActionCommands", GizmoFinderRWoMActionCommands);
    }

    private static bool SkipPhysiology() => false;

    private static void CoreResourceProvidersAndCustomRegistry(RuntimeFixture f)
    {
        var path = CoreSdkTests.AssemblyPath(f.Repository);
        if (path == null)
        {
            CoreBridge.NotifySpellCast(null, null, LocalTargetInfo.Invalid, "TM_Mana", 0f);
            return;
        }

        GrimoireProgressionTests.LoadBaseDefinitions(f);
        Check.Equal(true, CoreBridge.Available, "Core bridge binds host providers");

        var core = Assembly.LoadFrom(path);
        var tmRes = core.GetType("TorannMagic.Core.TMResource", true)!;

        // Verify all 9 built-in resource identifiers exist and are non-empty.
        foreach (string fieldName in new[] { "Mana", "Stamina", "Chi", "Blood", "Psionic", "Hate", "Light", "Herbs", "Spirit" })
        {
            string? val = tmRes.GetField(fieldName, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            Check.Equal(true, !string.IsNullOrWhiteSpace(val), "TMResource." + fieldName + " present");
        }

        var oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        var oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        var harmonyAsm = Assembly.Load("0Harmony");
        var patchId = "rwom.block2.res." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyAsm.GetType("HarmonyLib.Harmony")!, patchId)!;
        try
        {
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "CoreResCapacity" });
            var hook = Activator.CreateInstance(harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(MegaUpdateBlock2Tests).GetMethod(nameof(SkipPhysiology), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,
                new object?[] { typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!, hook, null, null, null });
            var chiDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ChiHD");
            if (chiDef == null)
            {
                chiDef = new HediffDef { defName = "TM_ChiHD", hediffClass = typeof(HediffWithComps), maxSeverity = 100f };
                DefDatabase<HediffDef>.Add(chiDef);
            }
            var herbsDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ApothecaryHerbsHD");
            if (herbsDef == null)
            {
                herbsDef = new HediffDef { defName = "TM_ApothecaryHerbsHD", hediffClass = typeof(HediffWithComps), maxSeverity = 100f };
                DefDatabase<HediffDef>.Add(herbsDef);
            }

            var p = GrimoireProgressionTests.PawnWithComps(false, false);
            var pawn = p.pawn;
            pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "CoreResBody", hitPoints = 40 } } };
            pawn.health = new Pawn_HealthTracker(pawn);

            var chiHd = (HediffWithComps)RuntimeHelpers.GetUninitializedObject(typeof(HediffWithComps));
            chiHd.def = chiDef;
            chiHd.pawn = pawn;
            GrimoireProgressionTests.Set(chiHd, "severityInt", 60f);
            pawn.health.hediffSet.hediffs.Add(chiHd);

            var herbsHd = (HediffWithComps)RuntimeHelpers.GetUninitializedObject(typeof(HediffWithComps));
            herbsHd.def = herbsDef;
            herbsHd.pawn = pawn;
            GrimoireProgressionTests.Set(herbsHd, "severityInt", 45f);
            pawn.health.hediffSet.hediffs.Add(herbsHd);
            pawn.health.hediffSet.DirtyCache();

            var tryGet = tmRes.GetMethod("TryGetLevel", BindingFlags.Public | BindingFlags.Static)!;
            var tryConsume = tmRes.GetMethod("TryConsume", BindingFlags.Public | BindingFlags.Static)!;
            var tryAdd = tmRes.GetMethod("TryAdd", BindingFlags.Public | BindingFlags.Static)!;
            var getAll = tmRes.GetMethod("GetAllResources", BindingFlags.Public | BindingFlags.Static)!;

            object?[] queryArgs = [pawn, "TM_ChiHD", 0f, 0f];
            Check.Equal(true, (bool)tryGet.Invoke(null, queryArgs)!, "host provider reads Chi hediff");
            Check.Equal(60f, (float)queryArgs[2]!, "Chi current value");
            Check.Equal(true, (float)queryArgs[3]! >= 100f, "Chi max value");

            Check.Equal(true, (bool)tryConsume.Invoke(null, [pawn, "TM_ChiHD", 25f])!, "consume 25 Chi");
            Check.Equal(35f, chiHd.Severity, "Chi severity debited");
            Check.Equal(false, (bool)tryConsume.Invoke(null, [pawn, "TM_ChiHD", 50f])!, "insufficient Chi rejected");
            Check.Equal(35f, chiHd.Severity, "rejected debit preserves Chi");

            tryAdd.Invoke(null, [pawn, "TM_ApothecaryHerbsHD", 15f]);
            Check.Equal(60f, herbsHd.Severity, "Herbs severity credited");

            var allSnap = ((IEnumerable)getAll.Invoke(null, [pawn])!).Cast<object>().ToList();
            Check.Equal(true, allSnap.Count >= 2, "GetAllResources includes active hediff resources");

            // Custom add-on provider registration & unregistration
            float addonPool = 80f;
            const float addonMax = 120f;
            var queryDelType = core.GetType("TorannMagic.Core.ResourceQueryDelegate", true)!;
            var mutateDelType = core.GetType("TorannMagic.Core.ResourceMutateDelegate", true)!;

            bool LocalQuery(Pawn who, string id, out float cur, out float max)
            {
                if (who == pawn && id == "Addon_Aether") { cur = addonPool; max = addonMax; return true; }
                cur = 0f; max = 0f; return false;
            }
            bool LocalMutate(Pawn who, string id, float delta)
            {
                if (who != pawn || id != "Addon_Aether") return false;
                addonPool = Mathf.Clamp(addonPool + delta, 0f, addonMax);
                return true;
            }

            var qDel = Delegate.CreateDelegate(queryDelType, ((AddonQ)LocalQuery).Target, ((AddonQ)LocalQuery).Method);
            var mDel = Delegate.CreateDelegate(mutateDelType, ((AddonM)LocalMutate).Target, ((AddonM)LocalMutate).Method);

            var reg = tmRes.GetMethod("RegisterProvider", BindingFlags.Public | BindingFlags.Static)!;
            var unreg = tmRes.GetMethod("UnregisterProvider", BindingFlags.Public | BindingFlags.Static)!;
            try
            {
                Check.Equal(true, (bool)reg.Invoke(null, ["test.addon.aether", qDel, mDel, new[] { "Addon_Aether" }])!, "register addon provider");
                Check.Equal(true, (bool)tryConsume.Invoke(null, [pawn, "Addon_Aether", 30f])!, "consume custom addon resource");
                Check.Equal(50f, addonPool, "custom addon resource debited");
            }
            finally
            {
                unreg.Invoke(null, ["test.addon.aether"]);
            }
        }
        finally
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [patchId]);
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var cap in oldCapacities) DefDatabase<PawnCapacityDef>.Add(cap);
            DefDatabase<HediffDef>.Clear();
            foreach (var hd in oldHediffs) DefDatabase<HediffDef>.Add(hd);
        }
    }

    private delegate bool AddonQ(Pawn pawn, string id, out float cur, out float max);
    private delegate bool AddonM(Pawn pawn, string id, float delta);

    private static void CoreEventBusLifecycleAndIsolation(RuntimeFixture f)
    {
        var path = CoreSdkTests.AssemblyPath(f.Repository);
        if (path == null) return;

        GrimoireProgressionTests.LoadBaseDefinitions(f);
        Check.Equal(true, CoreBridge.Available, "Core bridge bound");

        var core = Assembly.LoadFrom(path);
        var eventsType = core.GetType("TorannMagic.Core.RWoMEvents", true)!;
        var spellEvent = eventsType.GetEvent("SpellCast")!;
        var classEvent = eventsType.GetEvent("ClassChanged")!;
        var atlasEvent = eventsType.GetEvent("AtlasNodeChanged")!;

        int spellHits = 0;
        string lastSpellRes = "";
        int classHits = 0;
        string lastClassId = "";
        int atlasHits = 0;
        int lastAtlasLevel = 0;

        void OnSpellThrow(object ev) => throw new InvalidOperationException("simulated addon listener fault");
        void OnSpellOk(object ev)
        {
            spellHits++;
            lastSpellRes = (string)ev.GetType().GetProperty("ResourceId")!.GetValue(ev)!;
        }
        void OnClassOk(object ev)
        {
            classHits++;
            lastClassId = (string)ev.GetType().GetProperty("ClassId")!.GetValue(ev)!;
        }
        void OnAtlasOk(object ev)
        {
            atlasHits++;
            lastAtlasLevel = (int)ev.GetType().GetProperty("NewLevel")!.GetValue(ev)!;
        }

        Delegate Wrap(EventInfo ei, Action<object> handler)
        {
            var paramType = ei.EventHandlerType!.GetMethod("Invoke")!.GetParameters()[0].ParameterType;
            var helper = typeof(MegaUpdateBlock2Tests).GetMethod(nameof(InvokeTyped), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(paramType);
            return Delegate.CreateDelegate(ei.EventHandlerType!, handler, helper);
        }

        var dSpellThrow = Wrap(spellEvent, OnSpellThrow);
        var dSpellOk = Wrap(spellEvent, OnSpellOk);
        var dClassOk = Wrap(classEvent, OnClassOk);
        var dAtlasOk = Wrap(atlasEvent, OnAtlasOk);

        spellEvent.AddEventHandler(null, dSpellThrow);
        spellEvent.AddEventHandler(null, dSpellOk);
        classEvent.AddEventHandler(null, dClassOk);
        atlasEvent.AddEventHandler(null, dAtlasOk);
        try
        {
            var p = GrimoireProgressionTests.PawnWithComps(false, false);
            var ab = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            ab.defName = "TM_Fireball";

            CoreBridge.NotifySpellCast(p.pawn, ab, LocalTargetInfo.Invalid, "TM_Mana", 0.35f);
            // Clear the expected Log.ErrorOnce emitted by the isolated throwing listener.
            RuntimeLog.Clear();
            Check.Equal(1, spellHits, "healthy SpellCast listener executes after faulty listener");
            Check.Equal("TM_Mana", lastSpellRes, "SpellCast resource id preserved");

            // CompClassProgression stage transition -> ClassChanged event
            var comp = new CompClassProgression { parent = p.pawn };
            p.pawn.AllComps.Add(comp);
            bool prevBeta = ClassProgressionFeature.Enabled;
            ClassProgressionFeature.Enabled = true;
            try
            {
                Check.Equal(true, comp.BeginNewProgression(Vocation.Mage), "enroll mage progression");
                Check.Equal(true, comp.State.TryAddFoundation("rwom.fire", DisciplineDomain.Magic), "add fire foundation");
                comp.SynchronizeHealthDisplay();
                Check.Equal(1, classHits, "ClassChanged emitted on new foundation");
                Check.Equal("rwom.fire", lastClassId, "ClassChanged reports rwom.fire");
                comp.SynchronizeHealthDisplay();
                Check.Equal(1, classHits, "idempotent sync does not re-emit unchanged stage");
            }
            finally
            {
                ClassProgressionFeature.Enabled = prevBeta;
            }

            // Colony Atlas unlock & upgrade -> AtlasNodeChanged event
            ColonyAtlasGraph.EnsureInitialized();
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            game.components = new List<GameComponent>();
            var atlas = new GameComponent_ColonyAtlas(game);
            game.components.Add(atlas);
            var firstNode = ColonyAtlasGraph.AllNodes.First(n => n.Neighbors.Contains(ColonyAtlasGraph.OriginId));
            Check.Equal(true, atlas.TryAdvanceNode(firstNode.Id, freeGodMode: true), "unlock adjacent Atlas node");
            Check.Equal(1, atlasHits, "AtlasNodeChanged emitted on unlock");
            Check.Equal(1, lastAtlasLevel, "AtlasNodeChanged reports Lv 1");
            Check.Equal(true, atlas.TryAdvanceNode(firstNode.Id, freeGodMode: true), "upgrade Atlas node to Lv 2");
            Check.Equal(2, atlasHits, "AtlasNodeChanged emitted on upgrade");
            Check.Equal(2, lastAtlasLevel, "AtlasNodeChanged reports Lv 2");

            // IAetherPipeConsumer lives in TorannMagic.Core and is type-forwarded from TorannMagic.dll.
            var corePipeConsumer = core.GetType("TorannMagic.AetherFlow.IAetherPipeConsumer", true)!;
            var forwardedPipeConsumer = typeof(TorannMagic.TM_Action).Assembly.GetType("TorannMagic.AetherFlow.IAetherPipeConsumer", true)!;
            Check.Same(corePipeConsumer, forwardedPipeConsumer, "IAetherPipeConsumer forwarded from TorannMagic.dll to Core");
            Check.Equal("TorannMagic.Core", corePipeConsumer.Assembly.GetName().Name, "IAetherPipeConsumer lives in TorannMagic.Core");

            // AetherSilenceDetonated event contract & exception isolation
            var silenceEvent = eventsType.GetEvent("AetherSilenceDetonated")!;
            int silenceHits = 0;
            bool lastVoid = false;
            int lastSilenced = -1;
            var dSilenceThrow = Wrap(silenceEvent, OnSpellThrow);
            var dSilenceOk = Wrap(silenceEvent, ev =>
            {
                silenceHits++;
                lastVoid = (bool)ev.GetType().GetProperty("IsVoidCollapse")!.GetValue(ev)!;
                lastSilenced = (int)ev.GetType().GetProperty("SilencedCount")!.GetValue(ev)!;
            });
            silenceEvent.AddEventHandler(null, dSilenceThrow);
            silenceEvent.AddEventHandler(null, dSilenceOk);
            try
            {
                var dummyMap = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
                eventsType.GetMethod("RaiseAetherSilenceDetonated")!.Invoke(null,
                    [dummyMap, new IntVec3(5, 0, 5), true, 3.7f, 0.85f, 0.4f, 2, Array.Empty<Pawn>()]);
                RuntimeLog.Clear();
                Check.Equal(1, silenceHits, "healthy AetherSilenceDetonated listener runs after throwing listener");
                Check.Equal(true, lastVoid, "AetherSilenceDetonated reports IsVoidCollapse");
                Check.Equal(2, lastSilenced, "AetherSilenceDetonated reports SilencedCount");
            }
            finally
            {
                silenceEvent.RemoveEventHandler(null, dSilenceThrow);
                silenceEvent.RemoveEventHandler(null, dSilenceOk);
            }
        }
        finally
        {
            spellEvent.RemoveEventHandler(null, dSpellThrow);
            spellEvent.RemoveEventHandler(null, dSpellOk);
            classEvent.RemoveEventHandler(null, dClassOk);
            atlasEvent.RemoveEventHandler(null, dAtlasOk);
        }
    }

    private static void InvokeTyped<T>(Action<object> action, T arg) => action(arg!);

    private static void MultiplayerSyncTargetContract(RuntimeFixture f)
    {
        // Verify every TM_SyncedCommands, GameComponent_ColonyAtlas.AdvanceNodeSynced, and Golem sync entry point
        // obeys Multiplayer's sync contract: void return, NoInlining, and MP-serializable parameter types.
        var allowedParamTypes = new HashSet<Type>
        {
            typeof(Pawn), typeof(Thing), typeof(Building), typeof(Map),
            typeof(LocalTargetInfo), typeof(IntVec3), typeof(SkillDef),
            typeof(int), typeof(long), typeof(float), typeof(bool), typeof(string)
        };

        var syncedMethods = typeof(TM_SyncedCommands)
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Concat(new[]
            {
                typeof(GameComponent_ColonyAtlas).GetMethod(nameof(GameComponent_ColonyAtlas.AdvanceNodeSynced))!,
                typeof(TorannMagic.Golems.Building_TMGolemBase).GetMethod(nameof(TorannMagic.Golems.Building_TMGolemBase.ToggleActivation))!,
                typeof(TorannMagic.Golems.Building_TMGolemBase).GetMethod(nameof(TorannMagic.Golems.Building_TMGolemBase.SetForceAttackTarget))!,
                typeof(TorannMagic.Golems.Building_TMGolemBase).GetMethod(nameof(TorannMagic.Golems.Building_TMGolemBase.AdjustTargetTemperature))!,
                typeof(TorannMagic.Golems.Building_TMGolemBase).GetMethod(nameof(TorannMagic.Golems.Building_TMGolemBase.ResetTargetTemperature))!,
                typeof(TorannMagic.Golems.TMPawnGolem).GetMethod(nameof(TorannMagic.Golems.TMPawnGolem.RequestDeactivate))!,
                typeof(TorannMagic.Golems.TMPawnGolem).GetMethod(nameof(TorannMagic.Golems.TMPawnGolem.SetRestPosition))!,
                typeof(TorannMagic.Golems.GolemUtility).GetMethod(nameof(TorannMagic.Golems.GolemUtility.AssignMaster))!
            })
            .ToArray();

        Check.Equal(true, syncedMethods.Length >= 35, "complete 1.7 Multiplayer command inventory");
        foreach (var method in syncedMethods)
        {
            Check.Equal(typeof(void), method.ReturnType, method.Name + " returns void for MP.RegisterSyncMethod");
            Check.Equal(true, (method.MethodImplementationFlags & MethodImplAttributes.NoInlining) != 0,
                method.Name + " marked NoInlining for Harmony/MP patching");
            foreach (var param in method.GetParameters())
            {
                Check.Equal(true, allowedParamTypes.Contains(param.ParameterType),
                    $"{method.Name} parameter {param.Name} ({param.ParameterType.Name}) is natively MP-serializable");
            }
        }
    }

    private static void CombatExtendedPawnHediffAndAtlasArmorScaling(RuntimeFixture f)
    {
        var intPath = Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY");
        if (string.IsNullOrEmpty(intPath) || !File.Exists(intPath)) return;

        GrimoireProgressionTests.LoadBaseDefinitions(f);
        var asm = Assembly.LoadFrom(intPath);
        var ceArmor = asm.GetType("TorannMagic.Integrations.CombatExtendedGolemArmor", true)!;
        var convertOnce = ceArmor.GetMethod("ConvertStatModifierOnce", BindingFlags.NonPublic | BindingFlags.Static)!;
        var applyAtlas = ceArmor.GetMethod("ApplyColonyAtlasArmorScale", BindingFlags.NonPublic | BindingFlags.Static)!;

        var sharpStat = StatDefOf.ArmorRating_Sharp ?? new StatDef { defName = "ArmorRating_Sharp" };
        var bluntStat = StatDefOf.ArmorRating_Blunt ?? new StatDef { defName = "ArmorRating_Blunt" };
        var sharpMod = new StatModifier { stat = sharpStat, value = 0.25f };
        var bluntMod = new StatModifier { stat = bluntStat, value = 0.20f };

        try
        {
            Check.Equal(true, (bool)convertOnce.Invoke(null, [sharpMod])!, "first CE sharp conversion succeeds");
            Check.Equal(true, Mathf.Abs(sharpMod.value - 0.25f * (19f / 1.8f)) < 0.01f, "sharp scaled to mm RHA");
            Check.Equal(false, (bool)convertOnce.Invoke(null, [sharpMod])!, "idempotent guard prevents double-scaling");
            Check.Equal(true, Mathf.Abs(sharpMod.value - 0.25f * (19f / 1.8f)) < 0.01f, "sharp value unchanged on second call");

            Check.Equal(true, (bool)convertOnce.Invoke(null, [bluntMod])!, "first CE blunt conversion succeeds");
            Check.Equal(true, Mathf.Abs(bluntMod.value - 0.20f * (38f / 1.8f)) < 0.01f, "blunt scaled to MPa/mm RHA");

            applyAtlas.Invoke(null, [19f / 1.8f, 38f / 1.8f]);
            Check.Equal(true, Mathf.Abs(StatPart_ColonyAtlas.ArmorSharpScale - (19f / 1.8f)) < 0.001f, "Colony Atlas sharp scale updated for CE");
            Check.Equal(true, Mathf.Abs(StatPart_ColonyAtlas.ArmorBluntScale - (38f / 1.8f)) < 0.001f, "Colony Atlas blunt scale updated for CE");
        }
        finally
        {
            applyAtlas.Invoke(null, [1f, 1f]);
        }
    }

    private static void GizmoFinderRWoMActionCommands(RuntimeFixture f)
    {
        var intPath = Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY");
        if (string.IsNullOrEmpty(intPath) || !File.Exists(intPath)) return;

        var asm = Assembly.LoadFrom(intPath);
        var adapter = asm.GetType("TorannMagic.Integrations.GizmoFinderAdapter", true)!;
        var settings = Activator.CreateInstance(asm.GetType("TorannMagic.Integrations.IntegrationSettings", true)!)!;
        var matchesExtra = adapter.GetMethod("MatchesExtra", BindingFlags.Public | BindingFlags.Static)!;

        // RWoM-owned Command_Action (action method declared in TorannMagic assembly)
        var dummyGolem = (TorannMagic.Golems.Building_TMGolemBase)RuntimeHelpers.GetUninitializedObject(typeof(TorannMagic.Golems.Building_TMGolemBase));
        var rwomCmd = new Command_Action
        {
            defaultLabel = "Activate Golem",
            defaultDesc = "Awaken the dormant arcane golem",
            action = dummyGolem.ToggleActivation
        };
        Check.Equal(true, (bool)matchesExtra.Invoke(null, [rwomCmd, new QuickSearchFilter { Text = "dormant arcane" }, settings])!,
            "RWoM specialization/golem Command_Action description is searchable");
        Check.Equal(true, (bool)matchesExtra.Invoke(null, [rwomCmd, new QuickSearchFilter { Text = "Building_TMGolemBase" }, settings])!,
            "RWoM specialization/golem Command_Action owner tag is searchable");

        // Foreign/vanilla Command_Action (action declared outside TorannMagic assembly) stays untouched
        var foreignCmd = new Command_Action
        {
            defaultLabel = "Vanilla order",
            defaultDesc = "dormant arcane",
            action = () => { }
        };
        Check.Equal(false, (bool)matchesExtra.Invoke(null, [foreignCmd, new QuickSearchFilter { Text = "dormant arcane" }, settings])!,
            "non-RWoM Command_Action remains untouched");
    }
}
