using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using RimWorld.Planet;
using TorannMagic;
using TorannMagic.AetherFlow;
using TorannMagic.ClassProgression;
using TorannMagic.Hud;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class DiscordBatchAndUndeadAetherTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("DiscordBatch.SilhouetteDrawNullGuardAndInvisibility", SilhouetteDrawNullGuardAndInvisibility);
        yield return new("DiscordBatch.UndeadZeroPainAndTemporaryDisablingMoveSurvival", UndeadZeroPainAndTemporaryDisablingMoveSurvival);
        yield return new("DiscordBatch.BrightmageShieldBeltAndArtificialLightSourceCharging", BrightmageShieldBeltAndArtificialLightSourceCharging);
        yield return new("DiscordBatch.PinnedResourceHudPersistenceClampEntriesAnd8LanguageParity", PinnedResourceHudPersistenceClampEntriesAnd8LanguageParity);
        yield return new("DiscordBatch.UndeadAmbientAetherUpkeepAndNecromancerFallback", UndeadAmbientAetherUpkeepAndNecromancerFallback);
        yield return new("DiscordBatch.HighCostExplosionInAetherStarvedPocketSafeAndCastable", HighCostExplosionInAetherStarvedPocketSafeAndCastable);
        yield return new("DiscordBatch.ClassTomeClaimGizmoAssignsEarnedBookIconAndColor", ClassTomeClaimGizmoAssignsEarnedBookIconAndColor);
    }

    private sealed class MockShieldApparel : Apparel
    {
        public bool AllowCast;

        public override bool AllowVerbCast(Verb verb) => AllowCast;
    }

    private sealed class NullGraphicThing : ThingWithComps
    {
        public override Graphic Graphic => null!;
    }

    private static T Uninit<T>() where T : class
        => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static ThingDef MakeHeadlessThingDef(string defName, Type thingClass, RaceProperties? race = null)
    {
        // Bypass ThingDef..ctor so BaseContent.BadGraphic is never loaded off the main thread.
        var td = Uninit<ThingDef>();
        td.defName = defName;
        td.label = defName;
        td.thingClass = thingClass;
        td.race = race;
        td.comps = new List<CompProperties>();
        return td;
    }

    private static void SetField(object target, string fieldName, object? value)
    {
        Type? t = target.GetType();
        while (t != null)
        {
            FieldInfo? fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            t = t.BaseType;
        }
        throw new InvalidOperationException($"Field '{fieldName}' not found on {target.GetType().FullName}");
    }

    private static void AttachManaNeed(Pawn p, float level = 1.0f)
    {
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", label = "mana", needClass = typeof(Need_Mana) };
        var mana = new Need_Mana(p) { def = TorannMagicDefOf.TM_Mana };
        ((IList<Need>)p.needs.AllNeeds).Add(mana);
        mana.CurLevel = level;
    }

    private static void SilhouetteDrawNullGuardAndInvisibility(RuntimeFixture f)
    {
        MethodInfo? target = typeof(SilhouetteUtility).GetMethod(
            nameof(SilhouetteUtility.ShouldDrawSilhouette),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(Thing)],
            modifiers: null);
        Check.NotNull(target, "SilhouetteUtility.ShouldDrawSilhouette(Thing) exists");

        bool res = true;
        Patch_SilhouetteUtility_ShouldDrawSilhouette.Postfix(null!, ref res);
        Check.Equal(false, res, "Null thing disables silhouette draw");

        var graphiclessThing = Uninit<NullGraphicThing>();
        graphiclessThing.def = MakeHeadlessThingDef("TM_TestNoGraphicThing", typeof(NullGraphicThing));
        res = true;
        Patch_SilhouetteUtility_ShouldDrawSilhouette.Postfix(graphiclessThing, ref res);
        Check.Equal(false, res, "Non-pawn Thing with null Graphic disables silhouette draw");

        var unrenderedPawn = Uninit<Pawn>();
        unrenderedPawn.def = MakeHeadlessThingDef("TM_TestUnrenderedPawn", typeof(Pawn), new RaceProperties { intelligence = Intelligence.Humanlike });
        res = true;
        Patch_SilhouetteUtility_ShouldDrawSilhouette.Postfix(unrenderedPawn, ref res);
        Check.Equal(false, res, "Pawn without initialized health/Drawer/SilhouetteGraphic does not crash or draw silhouette");

        TorannMagicDefOf.TM_InvisibilityHD ??= new HediffDef
        {
            defName = "TM_InvisibilityHD",
            hediffClass = typeof(HediffWithComps),
            label = "invisibility"
        };
        unrenderedPawn.health = new Pawn_HealthTracker(unrenderedPawn);
        unrenderedPawn.health.hediffSet.hediffs.Add(new HediffWithComps { def = TorannMagicDefOf.TM_InvisibilityHD, pawn = unrenderedPawn });
        Check.Equal(false, Patch_SilhouetteUtility_ShouldDrawSilhouette.HasValidSilhouetteGraphic(unrenderedPawn),
            "Invisible pawn suppresses silhouette draw");
    }

    private static void EnsureHeadlessCapacitiesRegistered()
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
        foreach (FieldInfo capField in typeof(PawnCapacityDefOf).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (capField.FieldType != typeof(PawnCapacityDef))
                continue;
            var existing = (PawnCapacityDef?)capField.GetValue(null)
                ?? DefDatabase<PawnCapacityDef>.GetNamedSilentFail(capField.Name)
                ?? new PawnCapacityDef { defName = capField.Name, label = capField.Name };
            if (DefDatabase<PawnCapacityDef>.GetNamedSilentFail(existing.defName) == null)
                DefDatabase<PawnCapacityDef>.Add(existing);
            capField.SetValue(null, existing);
        }
        MethodInfo? setIndices = typeof(DefDatabase<PawnCapacityDef>).GetMethod("SetIndices", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        setIndices?.Invoke(null, null);
    }

    private static void UndeadZeroPainAndTemporaryDisablingMoveSurvival(RuntimeFixture f)
    {
        var doc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/Hediffs_Necro.xml"));
        var defs = doc.Root!.Elements("HediffDef").ToDictionary(e => e.Element("defName")!.Value);

        foreach (string defName in new[] { "TM_UndeadHD", "TM_UndeadAnimalHD" })
        {
            Check.Equal(true, defs.ContainsKey(defName), $"{defName} exists in Hediffs_Necro.xml");
            var stages = defs[defName].Element("stages")!.Elements("li").ToList();
            Check.Equal(4, stages.Count, $"{defName} has 4 stages");
            for (int i = 0; i < stages.Count; i++)
            {
                string? painFactor = stages[i].Element("painFactor")?.Value;
                Check.Equal("0", painFactor, $"{defName} stage {i + 1} sets painFactor=0 so 400-HP undead never die to PainShock");
            }
        }

        EnsureHeadlessCapacitiesRegistered();
        using var sandbox = CreateMiniAetherMap(8, 8);
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(BodyPartTagDefOf));
        BodyPartTagDefOf.ConsciousnessSource ??= new BodyPartTagDef { defName = "ConsciousnessSource" };
        BodyPartTagDefOf.Spine ??= new BodyPartTagDef { defName = "Spine" };
        BodyPartTagDefOf.Pelvis ??= new BodyPartTagDef { defName = "Pelvis" };
        BodyPartTagDefOf.MovingLimbCore ??= new BodyPartTagDef { defName = "MovingLimbCore" };

        var brainDef = new BodyPartDef { defName = "TM_TestBrain", hitPoints = 40, tags = [BodyPartTagDefOf.ConsciousnessSource] };
        var spineDef = new BodyPartDef { defName = "TM_TestSpine", hitPoints = 100, tags = [BodyPartTagDefOf.Spine] };
        var pelvisDef = new BodyPartDef { defName = "TM_TestPelvis", hitPoints = 100, tags = [BodyPartTagDefOf.Pelvis] };
        var legDef = new BodyPartDef { defName = "TM_TestLeg", hitPoints = 400, tags = [BodyPartTagDefOf.MovingLimbCore] };
        var torsoDef = new BodyPartDef { defName = "TM_TestTorso", hitPoints = 400, tags = [] };

        var bodyDef = new BodyDef { defName = "TM_TestUndeadBody" };
        var core = new BodyPartRecord { def = torsoDef, body = bodyDef, height = BodyPartHeight.Middle, depth = BodyPartDepth.Outside };
        var brain = new BodyPartRecord { def = brainDef, body = bodyDef, parent = core, depth = BodyPartDepth.Inside };
        var spine = new BodyPartRecord { def = spineDef, body = bodyDef, parent = core, depth = BodyPartDepth.Inside };
        var pelvis = new BodyPartRecord { def = pelvisDef, body = bodyDef, parent = core, depth = BodyPartDepth.Inside };
        var leftLeg = new BodyPartRecord { def = legDef, body = bodyDef, parent = core, depth = BodyPartDepth.Outside };
        var rightLeg = new BodyPartRecord { def = legDef, body = bodyDef, parent = core, depth = BodyPartDepth.Outside };
        core.parts = [brain, spine, pelvis, leftLeg, rightLeg];
        bodyDef.corePart = core;
        SetField(bodyDef, "cachedAllParts", new List<BodyPartRecord> { core, brain, spine, pelvis, leftLeg, rightLeg });
        SetField(bodyDef, "cachedPartsByTag", new Dictionary<BodyPartTagDef, List<BodyPartRecord>>
        {
            [BodyPartTagDefOf.ConsciousnessSource] = [brain],
            [BodyPartTagDefOf.Spine] = [spine],
            [BodyPartTagDefOf.Pelvis] = [pelvis],
            [BodyPartTagDefOf.MovingLimbCore] = [leftLeg, rightLeg]
        });

        var undead = Uninit<Pawn>();
        undead.def = MakeHeadlessThingDef(
            "TM_TestUndeadHuman",
            typeof(Pawn),
            new RaceProperties
            {
                intelligence = Intelligence.Humanlike,
                body = bodyDef,
                baseHealthScale = 1f,
                lifeStageAges = [new LifeStageAge { minAge = 0f, def = new LifeStageDef { healthScaleFactor = 1f } }]
            });
        undead.ageTracker = new Pawn_AgeTracker(undead);
        SetField(undead.ageTracker, "ageBiologicalTicksInt", 25L * 3600000L);
        SetField(undead.ageTracker, "cachedLifeStageIndex", 0);
        undead.health = new Pawn_HealthTracker(undead);
        var set = undead.health.hediffSet;

        // Temporary disabling blow injury (Moving postFactor 0.0 + HediffComp_Disappears), mimicking Pommel Strike / Disabling Shot
        var disappearsProps = new HediffCompProperties_Disappears { disappearsAfterTicks = new IntRange(1000, 1200) };
        var disablingDef = new HediffDef
        {
            defName = "TM_DisablingBlowHD_Test",
            hediffClass = typeof(Hediff_Injury),
            comps = [disappearsProps],
            injuryProps = new InjuryProps { painPerSeverity = 0.02f },
            stages =
            [
                new HediffStage
                {
                    capMods =
                    [
                        new PawnCapacityModifier { capacity = PawnCapacityDefOf.Moving, postFactor = 0f }
                    ]
                }
            ]
        };
        var tempBlow = Uninit<Hediff_Injury>();
        tempBlow.def = disablingDef;
        tempBlow.pawn = undead;
        SetField(tempBlow, "part", leftLeg);
        SetField(tempBlow, "severityInt", 4f); // 4 damage on a 400-HP leg
        var disappearsComp = new HediffComp_Disappears { parent = tempBlow, props = disappearsProps, ticksToDisappear = 1000 };
        tempBlow.comps = [disappearsComp];
        set.hediffs.Add(tempBlow);
        set.DirtyCache();
        undead.health.capacities.Clear();

        Check.Equal(true, TorannMagicMod.CheckForStateChange_Patch.HasTemporaryIncapacitatingHediff(undead),
            "Temporary disappearing Moving=0 injury is detected as temporary incapacitation");
        Check.Equal(false, TorannMagicMod.CheckForStateChange_Patch.HasStructuralIncapacitation(undead),
            "400-HP undead hit for 4 damage has intact structural legs/spine/brain");
        Check.Equal(false, TorannMagicMod.CheckForStateChange_Patch.ShouldUndeadCollapsePermanently(undead),
            "400-HP undead hit by temporary disabling move is NOT insta-killed");

        // Now shatter the spine while the temporary disabling blow is still active -> structural incapacitation MUST collapse
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(HediffDefOf));
        var missingSpineDef = HediffDefOf.MissingBodyPart ?? new HediffDef { defName = "MissingBodyPart", hediffClass = typeof(Hediff_MissingPart) };
        var missingSpine = Uninit<Hediff_MissingPart>();
        missingSpine.def = missingSpineDef;
        missingSpine.pawn = undead;
        SetField(missingSpine, "part", spine);
        set.hediffs.Add(missingSpine);
        set.DirtyCache();
        undead.health.capacities.Clear();

        Check.Equal(true, TorannMagicMod.CheckForStateChange_Patch.HasStructuralIncapacitation(undead),
            "Destroyed spine is detected as structural incapacitation");
        Check.Equal(true, TorannMagicMod.CheckForStateChange_Patch.ShouldUndeadCollapsePermanently(undead),
            "Structurally crippled undead collapses permanently");
    }

    private static void BrightmageShieldBeltAndArtificialLightSourceCharging(RuntimeFixture f)
    {
        MethodInfo? burstCanHit = typeof(Verb_LightBurst).GetMethod(nameof(Verb.CanHitTargetFrom), [typeof(IntVec3), typeof(LocalTargetInfo)]);
        Check.NotNull(burstCanHit, "Verb_LightBurst.CanHitTargetFrom exists");
        Check.Equal(typeof(Verb_LightBurst), burstCanHit!.DeclaringType,
            "Verb_LightBurst overrides CanHitTargetFrom so shield belts do not block AoE flashes");

        Type targetingType = typeof(TorannMagicMod).Assembly.GetType("TorannMagic.Compatibility.AbilityTargeting")!;
        MethodInfo enforcesMethod = targetingType.GetMethod("VerbEnforcesApparelAllowVerbCast", BindingFlags.Public | BindingFlags.Static)!;
        MethodInfo tryGetBlockerMethod = targetingType.GetMethod("TryGetBlockingApparel", BindingFlags.Public | BindingFlags.Static)!;

        var burstVerb = new Verb_LightBurst();
        var lanceVerb = new Effect_LightLance();
        var skipVerb = new Verb_LightSkip();

        Check.Equal(false, (bool)enforcesMethod.Invoke(null, [burstVerb])!,
            "Light Burst bypasses shield-belt projectile block");
        Check.Equal(false, (bool)enforcesMethod.Invoke(null, [skipVerb])!,
            "Light Skip bypasses shield-belt projectile block");
        Check.Equal(true, (bool)enforcesMethod.Invoke(null, [lanceVerb])!,
            "Light Lance enforces shield-belt projectile block");

        var caster = Uninit<Pawn>();
        caster.def = MakeHeadlessThingDef("TM_TestBrightmage", typeof(Pawn), new RaceProperties { intelligence = Intelligence.Humanlike });
        caster.apparel = Uninit<Pawn_ApparelTracker>();
        caster.apparel.pawn = caster;
        var wornOwner = new ThingOwner<Apparel>(caster.apparel);
        SetField(caster.apparel, "wornApparel", wornOwner);

        var shield = Uninit<MockShieldApparel>();
        shield.def = MakeHeadlessThingDef("Apparel_ShieldBelt", typeof(MockShieldApparel));
        shield.AllowCast = false;
        wornOwner.InnerListForReading.Add(shield);

        object?[] lanceArgs = [caster, lanceVerb, null];
        Check.Equal(true, (bool)tryGetBlockerMethod.Invoke(null, lanceArgs)!,
            "TryGetBlockingApparel detects shield belt blocking Light Lance instead of falling through to CannotReach");
        Check.Same(shield, lanceArgs[2], "Blocking apparel is the worn shield belt");

        object?[] burstArgs = [caster, burstVerb, null];
        Check.Equal(false, (bool)tryGetBlockerMethod.Invoke(null, burstArgs)!,
            "TryGetBlockingApparel allows Light Burst while wearing shield belt");

        // Verify indoor thick-roofed and nighttime artificial light source charging
        using var sandbox = CreateMiniAetherMap(12, 12);
        var map = sandbox.map;
        var pos = new IntVec3(5, 0, 5);
        var thickRockRoof = new RoofDef { defName = "RoofRockThick", isThickRoof = true, isNatural = true };
        var roofArr = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map.roofGrid)!;
        roofArr[map.cellIndices.CellToIndex(pos)] = thickRockRoof;

        float darkCharge = HediffComp_LightCapacitance.ComputeAmbientLightCharge(
            map, pos, 0.01f, 0.004f, 1.5f, hourOfDayOverride: 12, localGlowOverride: 0f);
        Check.Equal(true, darkCharge < 0f && darkCharge >= -0.016f,
            $"Pitch dark thick-roofed cell gently decays stored light (got {darkCharge})");

        float dimTorchCharge = HediffComp_LightCapacitance.ComputeAmbientLightCharge(
            map, pos, 0.01f, 0.004f, 1.5f, hourOfDayOverride: 2, localGlowOverride: 0.35f);
        Check.Equal(true, dimTorchCharge > 0.012f,
            $"Dim torch/lamp (35% glow) at night provides positive trickle charge instead of draining (got +{dimTorchCharge}/s)");

        float litChargeDay = HediffComp_LightCapacitance.ComputeAmbientLightCharge(
            map, pos, 0.01f, 0.004f, 1.5f, hourOfDayOverride: 12, localGlowOverride: 0.85f);
        Check.Equal(true, litChargeDay >= 0.060f,
            $"Bright lamp (85% glow) under thick mountain roof during daytime charges light energy (got +{litChargeDay}/s)");

        float litChargeNight = HediffComp_LightCapacitance.ComputeAmbientLightCharge(
            map, pos, 0.01f, 0.004f, 1.5f, hourOfDayOverride: 2, localGlowOverride: 1.00f);
        Check.Equal(true, litChargeNight >= 0.079f,
            $"Sunlamp / full light (100% glow) at 2 AM night charges Brightmage light energy at full speed (got +{litChargeNight}/s)");
    }

    private static void PinnedResourceHudPersistenceClampEntriesAnd8LanguageParity(RuntimeFixture f)
    {
        string[] langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified", "Japanese"];
        HashSet<string>? canonicalKeys = null;
        foreach (string lang in langs)
        {
            string xmlPath = Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_HudResourceTracker.xml");
            Check.Equal(true, File.Exists(xmlPath), $"HUD tracker localization exists for {lang}");
            var xdoc = XDocument.Load(xmlPath);
            var keys = xdoc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet(StringComparer.Ordinal);
            Check.Equal(13, keys.Count, $"{lang} TM_HudResourceTracker.xml has all 13 keys");
            foreach (var el in xdoc.Root.Elements())
            {
                Check.Equal(false, string.IsNullOrWhiteSpace(el.Value), $"{lang} key {el.Name.LocalName} is non-empty");
            }
            canonicalKeys ??= keys;
            Check.Equal(true, canonicalKeys.SetEquals(keys), $"{lang} key set matches English key set");
        }

        Rect clampedNeg = TMPinnedResourceHud.ClampWindowRect(new Rect(-80f, -45f, 216f, 90f), 1920f, 1080f);
        Check.Equal(4f, clampedNeg.x, "Left overflow clamped to 4px margin");
        Check.Equal(4f, clampedNeg.y, "Top overflow clamped to 4px margin");

        Rect clampedOver = TMPinnedResourceHud.ClampWindowRect(new Rect(2500f, 1400f, 216f, 90f), 1920f, 1080f);
        Check.Equal(1920f - 216f - 4f, clampedOver.x, "Right overflow clamped to screenW - width - 4");
        Check.Equal(1080f - 90f - 4f, clampedOver.y, "Bottom overflow clamped to screenH - height - 4");

        LoadBaseDefinitions(f);
        using var sandbox = CreateMiniAetherMap(10, 10);
        var game = sandbox.game;
        var hudComp = TMPinnedResourceHud.GetComponent(game);
        Check.NotNull(hudComp, "GameComponent_PinnedResourceHud attaches to Game");

        var (necro, necroMagic, _) = PawnWithComps(true, false);
        SetField(necro, "factionInt", sandbox.playerFaction);
        necro.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Necromancer));
        SetField(necroMagic, "initializedIsMagicUser", true);
        SetField(necroMagic, "isMagicUser", true);
        necro.thingIDNumber = 4242;
        necroMagic.maxMP = 1.20f;
        AttachManaNeed(necro, 0.15f);

        Check.Equal(true, TMPinnedResourceHud.CanPinPawn(necro), "Player mage colonist is eligible for HUD pinning");
        Check.Equal(false, TMPinnedResourceHud.IsPinned(necro, game: game), "Initially unpinned");
        Check.Equal(true, TMPinnedResourceHud.TogglePin(necro, game: game), "TogglePin pins pawn");
        Check.Equal(true, TMPinnedResourceHud.IsPinned(necro, game: game), "Pawn is now pinned");
        hudComp!.posXFrac = 0.42f;
        hudComp.posYFrac = 0.68f;
        hudComp.collapsed = true;

        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        GameComponent_PinnedResourceHud loadedComp;
        try
        {
            string saveFile = Path.Combine(f.WorkingDirectory, "pinned-hud-scribe.xml");
            Directory.CreateDirectory(f.WorkingDirectory);
            Scribe.saver.InitSaving(saveFile, "TestRoot");
            try
            {
                hudComp.ExposeData();
            }
            finally
            {
                Scribe.saver.FinalizeSaving();
            }

            loadedComp = new GameComponent_PinnedResourceHud(game);
            Scribe.loader.InitLoading(saveFile);
            try
            {
                loadedComp.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally
            {
                Scribe.ForceStop();
            }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }

        Check.Equal(true, loadedComp.ContainsId(4242), "Pinned pawn ID survives Scribe save/load via LookMode.Value");
        Check.Equal(true, Mathf.Abs(loadedComp.posXFrac - 0.42f) < 0.001f, "Dragged X position survives Scribe");
        Check.Equal(true, Mathf.Abs(loadedComp.posYFrac - 0.68f) < 0.001f, "Dragged Y position survives Scribe");
        Check.Equal(true, loadedComp.collapsed, "Collapsed state survives Scribe");

        List<HudResourceEntry> entries = TMPinnedResourceHud.CollectResourceEntries(necro);
        Check.Equal(true, entries.Count >= 1, "CollectResourceEntries returns Mana bar for mage");
        Check.Equal(HudResourceKind.Mana, entries[0].Kind, "Primary entry is Mana");
        Check.Equal(true, entries[0].IsPrimary, "Mana bar marked IsPrimary");
        Check.Equal(true, entries[0].LowWarning, "15 / 120 Mana (<20%) activates LowWarning");
    }

    private static void UndeadAmbientAetherUpkeepAndNecromancerFallback(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var sandbox = CreateMiniAetherMap(16, 16);
        var map = sandbox.map;
        var flow = sandbox.flow;

        TorannMagicDefOf.TM_UndeadHD ??= new HediffDef { defName = "TM_UndeadHD", hediffClass = typeof(HediffWithComps), label = "Undead" };
        TorannMagicDefOf.TM_RaiseUndead ??= new TMAbilityDef { defName = "TM_RaiseUndead", label = "raise undead" };
        Settings.Instance.undeadUpkeepMultiplier = 1.0f;

        var (necro, necroComp, _) = PawnWithComps(true, false);
        necro.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Necromancer));
        SetField(necroComp, "initializedIsMagicUser", true);
        SetField(necroComp, "isMagicUser", true);
        necro.thingIDNumber = 9001;
        SetField(necro, "factionInt", sandbox.playerFaction);
        SetField(necro, "mapIndexOrState", (sbyte)-1);
        necroComp.maxMP = 1.00f;
        necroComp.mpRegenRate = 1f;
        if (!necroComp.MagicData.MagicPowerSkill_global_regen.Any(x => x.label == "TM_global_regen_pwr"))
        {
            necroComp.MagicData.MagicPowerSkill_global_regen.Add(new MagicPowerSkill { label = "TM_global_regen_pwr", level = 0, levelMax = 20 });
        }
        if (!necroComp.MagicData.MagicPowerSkill_RaiseUndead.Any(x => x.label == "TM_RaiseUndead_eff"))
        {
            necroComp.MagicData.MagicPowerSkill_RaiseUndead.Add(new MagicPowerSkill { label = "TM_RaiseUndead_eff", level = 0, levelMax = 3 });
        }
        AttachManaNeed(necro, 0.80f);

        var undead1 = MakeSyntheticUndeadPawn(9002, map, new IntVec3(8, 0, 8));
        var undead2 = MakeSyntheticUndeadPawn(9003, map, new IntVec3(9, 0, 8));
        necroComp.supportedUndead = [undead1, undead2];

        // Anti-flicker 1: Even BEFORE the first 150-tick NeedInterval runs, TMUpkeepBreakdown already includes Undead upkeep steadily
        Settings.Instance.enableAetherFlow = true;
        SetUniformMapDensity(flow, 1.00f);
        var preIntervalBd = TMUpkeepBreakdown.BuildMana(necro);
        Check.Equal(true, preIntervalBd.Lines.Any(l => l.Label.Contains("Undead", StringComparison.OrdinalIgnoreCase)),
            "Undead upkeep line is immediately visible before first NeedInterval so Mana breakdown never flickers in late");

        // Anti-flicker 2: Dismiss Undead cached Command_PawnAbility description replaces cleanly instead of duplicating Mana upkeep sections
        TorannMagicDefOf.TM_DismissUndead ??= new TMAbilityDef { defName = "TM_DismissUndead", label = "dismiss undead" };
        string? prevDismissLabel = TorannMagicDefOf.TM_DismissUndead.label;
        string? prevDismissDesc = TorannMagicDefOf.TM_DismissUndead.description;
        TorannMagicDefOf.TM_DismissUndead.label = "dismiss undead";
        TorannMagicDefOf.TM_DismissUndead.description = "Dismiss all raised undead.";
        try
        {
            var undeadHd1 = (HediffWithComps)undead1.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_UndeadHD);
            undeadHd1.comps = [new HediffComp_Undead { parent = undeadHd1, linkedPawn = necro }];
            TorannMagic.FleshDevelopment.FleshRepository.Ensure(undead1);

            var cachedDismissCmd = new Command_Action
            {
                defaultLabel = TorannMagicDefOf.TM_DismissUndead.label,
                defaultDesc = TorannMagicDefOf.TM_DismissUndead.description
            };
            IEnumerable<Gizmo> gizmosPass1 = [cachedDismissCmd];
            TorannMagic.FleshDevelopment.FleshGizmoPatches.Postfix(necro, ref gizmosPass1);
            _ = gizmosPass1.First(); // advance iterator through original gizmos without loading UI textures off-thread
            string descAfterPass1 = cachedDismissCmd.defaultDesc ?? string.Empty;
            Check.Equal(true, descAfterPass1.Length > "Dismiss all raised undead.".Length,
                "Dismiss Undead gizmo receives live undead & mana upkeep summary");

            necroComp.Mana.lastGainPct = 0.0019f; // simulate fluctuating mana gain between frames
            IEnumerable<Gizmo> gizmosPass2 = [cachedDismissCmd];
            TorannMagic.FleshDevelopment.FleshGizmoPatches.Postfix(necro, ref gizmosPass2);
            _ = gizmosPass2.First();
            string descAfterPass2 = cachedDismissCmd.defaultDesc ?? string.Empty;
            int summaryOccurrences = descAfterPass2.Split('\n').Count(line => line.Contains("TM_Flesh_SummaryCounts") || line.Contains("Controlled undead") || line.Contains("Подконтрольная нежить"));
            Check.Equal(1, summaryOccurrences,
                $"Cached Dismiss Undead gizmo never duplicates Mana upkeep sections across frames ({descAfterPass1.Length} -> {descAfterPass2.Length} chars)");
        }
        finally
        {
            TorannMagicDefOf.TM_DismissUndead.label = prevDismissLabel;
            TorannMagicDefOf.TM_DismissUndead.description = prevDismissDesc;
        }

        // Anti-flicker 3: Mindless raised undead servant suppresses former CompClassProgression state & steady GUIChangeArrow
        SetField(undead1, "comps", new List<ThingComp>());
        var undeadProg = new CompClassProgression { parent = undead1 };
        undead1.AllComps.Add(undeadProg);
        var mockProgState = new ClassProgressionState();
        SetField(mockProgState, "vocation", Vocation.Mage);
        SetField(undeadProg, "state", mockProgState);
        Check.Equal(false, ClassIdentity.TryGetState(undead1, out _),
            "Mindless raised TM_UndeadHD servant suppresses former mortal CompClassProgression state");
        necroComp.Mana.CurLevel = 1.00f;
        necroComp.Mana.lastGainPct = 0.0012f;
        Check.Equal(0, necroComp.Mana.GUIChangeArrow, "Full 100/100 mana reports steady 0 GUIChangeArrow instead of pulsing -1/+1");

        // Case A (explicit 100% coverage share to verify full buffer hysteresis/anti-flicker contract):
        // Fresh undead starts at 50% internal buffer (recharging=true), actively pumps noticeable ambient Aether until buffer hits 100%,
        // then coasts 100% -> 50% without polling air or Necromancer!
        float prevCoverageShare = Settings.Instance.undeadAetherCoverageShare;
        Settings.Instance.undeadAetherCoverageShare = 1.0f;
        try
        {
        UndeadInternalManaBuffer.SetState(undead1, 0.50f, recharging: true);
        UndeadInternalManaBuffer.SetState(undead2, 0.50f, recharging: true);
        necroComp.Mana.CurLevel = 0.80f;
        SetUniformMapDensity(flow, 1.00f);
        float beforeAir = flow.SampleCell(undead1.Position).Density;
        necroComp.Mana.GainNeed(1f);
        float afterAir = flow.SampleCell(undead1.Position).Density;

        Check.Equal(true, necroComp.Mana.drainUndeadAetherCovered > 0.0005f,
            $"Ambient Aether covers undead upkeep (covered={necroComp.Mana.drainUndeadAetherCovered})");
        Check.Equal(true, necroComp.Mana.drainUndead <= 1e-6f,
            $"Necromancer personal mana drain is 0 when ambient Aether suffices (drainUndead={necroComp.Mana.drainUndead})");
        Check.Equal(true, beforeAir - afterAir > 0.05f,
            $"Undead meaningfully draws ambient Aether during buffer recharge ({beforeAir:F3} -> {afterAir:F3})");

        // Pump remaining recharge steps in healthy 100% Aether until internal buffer latches at 100% (recharging=false)
        int safetySteps = 0;
        UndeadInternalManaBuffer.GetState(undead1, out float fullBufPct, out bool stillRecharging);
        while (stillRecharging && safetySteps < 12)
        {
            SetUniformMapDensity(flow, 1.00f);
            necroComp.Mana.GainNeed(1f);
            UndeadInternalManaBuffer.GetState(undead1, out fullBufPct, out stillRecharging);
            safetySteps++;
        }
        Check.Equal(true, fullBufPct >= 0.999f && !stillRecharging,
            $"Undead internal mana buffer recharges to 100% and latches off (buf={fullBufPct:F3}, recharging={stillRecharging}, steps={safetySteps})");

        // Hysteresis coast phase (100% -> 50%): undead sips its internal buffer with ZERO air draw and ZERO Necromancer drain!
        SetUniformMapDensity(flow, 1.00f);
        float coastBeforeAir = flow.SampleCell(undead1.Position).Density;
        necroComp.Mana.GainNeed(1f);
        float coastAfterAir = flow.SampleCell(undead1.Position).Density;
        UndeadInternalManaBuffer.GetState(undead1, out float coastBufPct, out bool coastRecharging);
        Check.Equal(true, Mathf.Approximately(coastBeforeAir, coastAfterAir),
            $"Coasting undead (buffer {coastBufPct:P1} > 50%) draws 0 ambient air ({coastBeforeAir} -> {coastAfterAir})");
        Check.Equal(false, coastRecharging, "Coasting undead stays in non-recharging state above 50% buffer");
        Check.Equal(true, necroComp.Mana.drainUndead <= 1e-6f && necroComp.Mana.drainUndeadAetherCovered > 0.0005f,
            "Coasting undead draws 0 Necromancer mana and keeps steady Aether-covered upkeep readout");

        // Verify undead do NOT collapse even if Necromancer's own mana is < 0.01f while ambient Aether/buffer feeds them!
        necroComp.Mana.CurLevel = 0.002f;
        SetUniformMapDensity(flow, 1.00f);
        necroComp.Mana.GainNeed(1f);
        Check.Equal(2, necroComp.supportedUndead.Count,
            "Undead sustained 100% by ambient Aether/buffer do not collapse when Necromancer's personal mana dips to 0");

        // Verify TMUpkeepBreakdown reports 100% Aether-fed percentage steadily during coasting
        var bdFullAether = TMUpkeepBreakdown.BuildMana(necro);
        string tipFull = TMUpkeepBreakdown.FormatTooltipSection(bdFullAether);
        Check.Equal(true, tipFull.Contains("100%"), $"Upkeep breakdown tooltip shows 100% Aether coverage: {tipFull}");

        // Case B: Surrounding Ambient Aether drops BELOW 50% (e.g. 42%) once internal buffer reaches <= 50% -> switches 100% to Necromancer!
        UndeadInternalManaBuffer.SetState(undead1, 0.50f, recharging: true);
        UndeadInternalManaBuffer.SetState(undead2, 0.50f, recharging: true);
        necroComp.Mana.CurLevel = 0.80f;
        SetUniformMapDensity(flow, 0.42f);
        float lowBeforeAir = flow.SampleCell(undead1.Position).Density;
        necroComp.Mana.GainNeed(1f);
        float lowAfterAir = flow.SampleCell(undead1.Position).Density;
        Check.Equal(true, Mathf.Approximately(lowBeforeAir, lowAfterAir),
            "Below 50% ambient Aether, undead stop draining depleted air");
        Check.Equal(0f, necroComp.Mana.drainUndeadAetherCovered,
            "Below 50% ambient Aether at 50% buffer, 0 upkeep comes from air");
        Check.Equal(true, necroComp.Mana.drainUndead > 0.0005f,
            $"Below 50% ambient Aether at 50% buffer, 100% of upkeep falls back onto Necromancer (fallback={necroComp.Mana.drainUndead})");
        float expectedTotalUpkeep = necroComp.Mana.drainUndead;

        // Boundary anti-chatter deadband (50%..58%): diffusion trickling local Aether back to 51%, 54%, 57%
        // MUST NOT toggle ambient pumping back on/off every interval — zero solver writes until >= 58%!
        foreach (float trickleDensity in new[] { 0.51f, 0.54f, 0.57f })
        {
            SetUniformMapDensity(flow, trickleDensity);
            float trickleBefore = flow.SampleCell(undead1.Position).Density;
            necroComp.Mana.GainNeed(1f);
            float trickleAfter = flow.SampleCell(undead1.Position).Density;
            UndeadInternalManaBuffer.GetFullState(undead1, out _, out _, out bool latchedStarved);
            Check.Equal(true, latchedStarved, $"Ambient-starved latch holds steady at {trickleDensity:P0} (< 58% resume deadband)");
            Check.Equal(true, Mathf.Approximately(trickleBefore, trickleAfter),
                $"Zero ambient solver writes during 50%..58% deadband at {trickleDensity:P0} (no chattering)");
            Check.Equal(0f, necroComp.Mana.drainUndeadAetherCovered,
                $"Zero partial Aether flicker during 50%..58% deadband at {trickleDensity:P0}");
        }

        // Recovery >= 58% (e.g. 64%): cleanly unlatches ambientStarvedFallback and resumes buffer recharge!
        SetUniformMapDensity(flow, 0.64f);
        float recBefore = flow.SampleCell(undead1.Position).Density;
        necroComp.Mana.GainNeed(1f);
        float recAfter = flow.SampleCell(undead1.Position).Density;
        UndeadInternalManaBuffer.GetFullState(undead1, out float recBuf, out _, out bool recStarved);
        Check.Equal(false, recStarved, "Ambient-starved latch clears cleanly once local Aether recovers >= 58%");
        Check.Equal(true, recBefore > recAfter && recBuf > 0.50f,
            $"Undead resumes smooth buffer recharge above 58% ({recBefore:F3} -> {recAfter:F3}, buf={recBuf:F3})");

        // Case C: Aether Flow DISABLED -> 100% paid by Necromancer personal mana (classic behavior)
        Settings.Instance.enableAetherFlow = false;
        SetUniformMapDensity(flow, 1.00f);
        necroComp.Mana.GainNeed(1f);
        Check.Equal(0f, necroComp.Mana.drainUndeadAetherCovered,
            "Disabled Aether Flow draws 0 ambient Aether for undead");
        // At 42% density (< 50%), Option A applies a small low-Aether strain (+4% -> 1.04x classic base upkeep).
        float expectedClassicUpkeep = expectedTotalUpkeep / 1.04f;
        Check.Equal(true, Mathf.Abs(necroComp.Mana.drainUndead - expectedClassicUpkeep) < 1e-5f,
            $"Classic Necromancer drain ({necroComp.Mana.drainUndead}) equals base upkeep without low-Aether penalty ({expectedClassicUpkeep})");
        }
        finally
        {
            Settings.Instance.undeadAetherCoverageShare = prevCoverageShare;
        }
    }

    private static void HighCostExplosionInAetherStarvedPocketSafeAndCastable(RuntimeFixture f)
    {
        // 1. XML contract: TM_ArcaneWeakness must NEVER insta-kill via BloodPumping setMax=0.0 or lethalSeverity
        var doc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/Hediff_Def_TMagic_ArcaneWeakness.xml"));
        var weaknessXml = doc.Root!.Elements("HediffDef").First(e => e.Element("defName")?.Value == "TM_ArcaneWeakness");
        Check.Equal(null, weaknessXml.Element("lethalSeverity"), "TM_ArcaneWeakness has no lethalSeverity");
        Check.Equal("45.0", weaknessXml.Element("maxSeverity")?.Value, "TM_ArcaneWeakness caps maxSeverity at 45.0");

        var stages = weaknessXml.Element("stages")!.Elements("li").ToList();
        var nearDeath = stages.FirstOrDefault(s => s.Element("label")?.Value == "near death");
        Check.NotNull(nearDeath, "TM_ArcaneWeakness has near death stage");
        Check.Equal("false", nearDeath!.Element("lifeThreatening")?.Value, "near death stage is non-lethal coma");
        foreach (var capMod in nearDeath.Element("capMods")!.Elements("li"))
        {
            if (capMod.Element("capacity")?.Value == "BloodPumping")
            {
                float setMax = float.Parse(capMod.Element("setMax")!.Value, System.Globalization.CultureInfo.InvariantCulture);
                Check.Equal(true, setMax >= 0.20f, $"BloodPumping setMax ({setMax}) stays safely above 0 so casting 100+ cost Explosion never insta-kills");
            }
        }

        // 2. Runtime cost & strain verification inside an Aether-Starved Pocket (<30% density, e.g. 16%)
        LoadBaseDefinitions(f);
        EnsureHeadlessCapacitiesRegistered();
        bool prevWeaknessEnabled = Settings.Instance?.enableArcaneWeakness ?? true;
        float prevWeaknessLimit = Settings.Instance?.arcaneWeaknessDailyManaLimit ?? 300f;
        HediffDef? prevWeaknessDef = TorannMagicDefOf.TM_ArcaneWeakness;
        HediffDef? prevSicknessDef = TorannMagicDefOf.TM_ManaSickness;
        try
        {
            using var sandbox = CreateMiniAetherMap(16, 16);
            var map = sandbox.map;
            var flow = sandbox.flow;
            Settings.Instance!.enableAetherFlow = true;
            Settings.Instance.enableArcaneWeakness = true;
            Settings.Instance.arcaneWeaknessDailyManaLimit = 300f;
            TorannMagicDefOf.TM_ArcaneWeakness = new HediffDef { defName = "TM_ArcaneWeakness", hediffClass = typeof(HediffWithComps), maxSeverity = 45f };
            TorannMagicDefOf.TM_ManaSickness = new HediffDef { defName = "TM_ManaSickness", hediffClass = typeof(HediffWithComps), lethalSeverity = 10f };

            SetUniformMapDensity(flow, 0.16f); // 16% Aether-Starved Pocket (rawFactor would be ~1.70x!)

            TMAbilityDef boltDef = f.AddAbility("TM_TestStarvedBolt");
            boltDef.manaCost = 0.25f; // 25 MP standard spell
            TMAbilityDef explosionDef = TorannMagicDefOf.TM_Explosion;
            explosionDef.manaCost = 1.00f; // 100 MP Explosion!
            TMAbilityDef redMageUltimate = f.AddAbility("TM_TestRedMageExplosion");
            redMageUltimate.manaCost = 1.30f; // 130 MP custom high-cost spell

            // (a) Standard 100-MaxMP mage can STILL cast 100-cost Explosion at full 100/100 mana in a 16% starved pocket!
            var (stdMage, stdComp, _) = PawnWithComps(true, false);
            SetField(stdMage, "factionInt", sandbox.playerFaction);
            SetField(stdMage, "mapIndexOrState", (sbyte)0);
            SetField(stdMage, "positionInt", new IntVec3(8, 0, 8));
            stdComp.maxMP = 1.00f;
            stdComp.mpCost = 1.00f;
            stdComp.mpRegenRate = 0.50f; // Even with armor/debuff reducing regen below 0.75x!
            if (!stdComp.MagicData.MagicPowerSkill_global_regen.Any(x => x.label == "TM_global_regen_pwr"))
                stdComp.MagicData.MagicPowerSkill_global_regen.Add(new MagicPowerSkill { label = "TM_global_regen_pwr", level = 0, levelMax = 20 });
            AttachManaNeed(stdMage, 1.00f);

            Check.Equal(true, AetherTacticalCombatUtility.GetMageCellManaCostFactor(stdMage, boltDef) > 1.60f,
                "Standard 25-MP spell still receives full >1.60x tactical pocket penalty at 16% density");
            Check.Equal(1.25f, AetherTacticalCombatUtility.GetMageCellManaCostFactor(stdMage, explosionDef),
                "100-MP Explosion caps Aether-starved pocket multiplier at +25 MP (1.25x instead of 1.70x)");
            Check.Equal(true, Mathf.Abs(AetherTacticalCombatUtility.GetMageCellManaCostFactor(stdMage, redMageUltimate) * 1.30f - 1.55f) < 0.001f,
                "130-MP custom ultimate caps Aether-starved pocket surcharge at +25 MP (155 MP instead of 221 MP)");

            float stdExplosionCost = stdComp.ActualManaCost(explosionDef);
            Check.Equal(1.00f, stdExplosionCost,
                "100-MaxMP mage casting 100-MP Explosion in starved pocket clamps cost to MaxLevel (100 MP) so it remains castable at full mana");

            // (b) High-MaxMP Red Mage (150 MaxMP) pays capped 125 MP, records only unstarved 100 MP strain, and never dies!
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(StatDefOf));
            StatDefOf.PainShockThreshold ??= new StatDef { defName = "PainShockThreshold", defaultBaseValue = 0.8f, workerClass = typeof(StatWorker) };
            var (redMage, redComp, _) = PawnWithComps(true, false);
            redMage.def.race.baseHealthScale = 1f;
            redMage.def.race.lifeStageAges = [new LifeStageAge { minAge = 0f, def = new LifeStageDef { healthScaleFactor = 1f } }];
            redMage.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "TM_TestCore", hitPoints = 40 }, parts = [] } };
            SetField(redMage.def.race, "fleshType", new FleshTypeDef { defName = "Normal", isOrganic = true });
            redMage.kindDef = new PawnKindDef { defName = "TM_TestRedMageKind", race = redMage.def };
            redMage.ageTracker = new Pawn_AgeTracker(redMage);
            SetField(redMage.ageTracker, "ageBiologicalTicksInt", 25L * 3600000L);
            SetField(redMage.ageTracker, "cachedLifeStageIndex", 0);
            SetField(redMage, "factionInt", sandbox.playerFaction);
            SetField(redMage, "mapIndexOrState", (sbyte)0);
            SetField(redMage, "positionInt", new IntVec3(7, 0, 8));
            redComp.maxMP = 1.50f;
            redComp.mpCost = 1.00f;
            redComp.mpRegenRate = 0.50f;
            if (!redComp.MagicData.MagicPowerSkill_global_regen.Any(x => x.label == "TM_global_regen_pwr"))
                redComp.MagicData.MagicPowerSkill_global_regen.Add(new MagicPowerSkill { label = "TM_global_regen_pwr", level = 0, levelMax = 20 });
            AttachManaNeed(redMage, 1.50f);

            float redExplosionCost = redComp.ActualManaCost(explosionDef);
            float redUnstarvedCost = redComp.ActualManaCostWithoutAetherPocketSurcharge(explosionDef);
            Check.Equal(true, Mathf.Abs(redExplosionCost - 1.25f) < 0.001f, $"150-MaxMP Red Mage pays capped 125 MP ({redExplosionCost})");
            Check.Equal(true, Mathf.Abs(redUnstarvedCost - 1.00f) < 0.001f, $"Unstarved Explosion cost is 100 MP ({redUnstarvedCost})");

            redComp.Mana.UseMagicPower(redExplosionCost, redUnstarvedCost);
            Check.Equal(true, Mathf.Abs(redComp.Mana.DailyManaSpentDisplay - 100f) < 0.1f,
                $"Aether-starved surcharge does not inflate Arcane Weakness strain ({redComp.Mana.DailyManaSpentDisplay} recorded, expected 100)");

            // (c) Sitting at 0 MP in a 10% starved pocket with Arcane Weakness + 0.50x mpRegenRate (no summon upkeeps) must NOT cause lethal TM_ManaSickness!
            redComp.Mana.CurLevel = 0f;
            HealthUtility.AdjustSeverity(redMage, TorannMagicDefOf.TM_ArcaneWeakness, 25f);
            SetUniformMapDensity(flow, 0.10f);
            for (int tick = 0; tick < 10; tick++)
            {
                redComp.Mana.GainNeed(1f);
            }
            Check.Equal(null, redMage.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ManaSickness),
                "0-MP mage recovering from Explosion in an Aether-starved pocket without summon upkeep never gets lethal Mana Sickness");
        }
        finally
        {
            if (Settings.Instance != null)
            {
                Settings.Instance.enableArcaneWeakness = prevWeaknessEnabled;
                Settings.Instance.arcaneWeaknessDailyManaLimit = prevWeaknessLimit;
            }
            TorannMagicDefOf.TM_ArcaneWeakness = prevWeaknessDef;
            TorannMagicDefOf.TM_ManaSickness = prevSicknessDef;
        }
    }

    private static void ClassTomeClaimGizmoAssignsEarnedBookIconAndColor(RuntimeFixture f)
    {
        var mockIcon = Uninit<Texture2D>();
        var tomeDef = MakeHeadlessThingDef("TM_MasterTomeFire", typeof(ThingWithComps));
        tomeDef.uiIcon = mockIcon;
        tomeDef.uiIconColor = new Color(0.95f, 0.55f, 0.25f, 1f);

        var part = new QuestPart_ClassTomeRaid();
        SetField(part, "rewardDef", tomeDef);
        SetField(part, "phase", QuestPart_ClassTomeRaid.RaidPhase.RewardPending);
        SetField(part, "rewardTransferred", false);

        Check.Same(mockIcon, QuestPart_ClassTomeRaid.ResolveClaimIcon(tomeDef, null!),
            "Claim Mastery Tome gizmo resolves the earned tome ThingDef.uiIcon");
        Color resolvedColor = QuestPart_ClassTomeRaid.ResolveClaimIconColor(tomeDef, null!);
        Check.Equal(true, Mathf.Abs(resolvedColor.r - 0.95f) < 0.001f && resolvedColor.a > 0.99f,
            "Claim Mastery Tome gizmo preserves non-transparent tome uiIconColor");

        var uncoloredTome = MakeHeadlessThingDef("TM_MasterTomePriest", typeof(ThingWithComps));
        uncoloredTome.uiIcon = mockIcon;
        Color fallbackColor = QuestPart_ClassTomeRaid.ResolveClaimIconColor(uncoloredTome, null!);
        Check.Equal(Color.white, fallbackColor, "Default uninitialized uiIconColor falls back cleanly to Color.white");

        // Verify all XML Mastery Tomes define a valid Books/* graphicData texPath on disk
        var tomesDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/TM_MasteryTomes.xml"));
        foreach (var td in tomesDoc.Root!.Elements("ThingDef"))
        {
            string defName = td.Element("defName")!.Value;
            string? texPath = td.Element("graphicData")?.Element("texPath")?.Value;
            Check.Equal(false, string.IsNullOrWhiteSpace(texPath), $"{defName} defines graphicData/texPath");
            string relPng = texPath!.Replace('/', Path.DirectorySeparatorChar) + ".png";
            string rootPng = Path.Combine(f.Repository, "Textures", relPng);
            string v17Png = Path.Combine(f.Repository, "v1.7/Textures", relPng);
            Check.Equal(true, File.Exists(rootPng) || File.Exists(v17Png), $"{defName} texture exists on disk ({texPath})");
        }
    }

    private sealed class MiniAetherScope : IDisposable
    {
        private readonly Game? prevGame;
        private readonly bool prevEnable;
        private readonly float prevUpkeepMult;
        public readonly Game game;
        public readonly Map map;
        public readonly MapComponent_AetherFlow flow;
        public readonly Faction playerFaction;

        public MiniAetherScope(int w, int h)
        {
            Settings.Instance ??= new Settings();
            prevGame = Current.Game;
            prevEnable = Settings.Instance.enableAetherFlow;
            prevUpkeepMult = Settings.Instance.undeadUpkeepMultiplier;
            Settings.Instance.enableAetherFlow = true;

            game = Uninit<Game>();
            game.Scenario = new Scenario();
            SetField(game, "tickManager", new TickManager());
            SetField(game, "uniqueIDsManager", new UniqueIDsManager());
            SetField(game, "maps", new List<Map>());
            SetField(game, "components", new List<GameComponent>());
            SetField(game.tickManager, "ticksGameInt", 3000);
            game.tickManager.gameStartAbsTick = 3000;

            var playerFacDef = Uninit<FactionDef>();
            playerFacDef.defName = "PlayerColony";
            playerFacDef.isPlayer = true;
            playerFaction = Uninit<Faction>();
            playerFaction.def = playerFacDef;
            var factionManager = new FactionManager();
            SetField(factionManager, "ofPlayer", playerFaction);

            var world = Uninit<World>();
            world.info = new WorldInfo { seedString = "discord-batch-seed" };
            world.worldPawns = new WorldPawns();
            world.factionManager = factionManager;
            world.components = new List<WorldComponent> { new WorldComponent_AetherCurrents(world) };
            SetField(game, "worldInt", world);
            Current.Game = game;

            map = Uninit<Map>();
            map.uniqueID = 91;
            map.info = new MapInfo { Size = new IntVec3(w, 1, h) };
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.roofGrid = new RoofGrid(map);
            map.fogGrid = new FogGrid(map);
            map.edificeGrid = new EdificeGrid(map);
            map.coverGrid = new CoverGrid(map);
            map.listerThings = new ListerThings(ListerThingsUse.Region);
            map.listerBuildings = new ListerBuildings();
            map.mapPawns = new MapPawns(map);
            map.gameConditionManager = new GameConditionManager(map);
            map.components = new List<MapComponent>();

            flow = new MapComponent_AetherFlow(map);
            map.components.Add(flow);
            game.Maps.Add(map);
            flow.FinalizeInit();
        }

        public void Dispose()
        {
            Settings.Instance.enableAetherFlow = prevEnable;
            Settings.Instance.undeadUpkeepMultiplier = prevUpkeepMult;
            Current.Game = prevGame;
        }
    }

    private static MiniAetherScope CreateMiniAetherMap(int w, int h) => new(w, h);

    private static void SetUniformMapDensity(MapComponent_AetherFlow flow, float density)
    {
        FieldInfo? solverField = typeof(MapComponent_AetherFlow).GetField("solver", BindingFlags.Instance | BindingFlags.NonPublic);
        var solver = (ViscousAetherSolver)solverField!.GetValue(flow)!;
        float[] arr = solver.ReadDensity;
        for (int i = 0; i < arr.Length; i++)
        {
            arr[i] = density;
        }
    }

    private static Pawn MakeSyntheticUndeadPawn(int thingId, Map map, IntVec3 pos)
    {
        var undead = Uninit<Pawn>();
        undead.thingIDNumber = thingId;
        undead.def = MakeHeadlessThingDef("Human", typeof(Pawn), new RaceProperties { intelligence = Intelligence.Humanlike });
        int mapIndex = Current.Game.Maps.IndexOf(map);
        SetField(undead, "mapIndexOrState", (sbyte)(mapIndex >= 0 ? mapIndex : 0));
        SetField(undead, "positionInt", pos);

        undead.health = new Pawn_HealthTracker(undead);
        undead.health.hediffSet.hediffs.Add(new HediffWithComps { def = TorannMagicDefOf.TM_UndeadHD, pawn = undead });
        return undead;
    }
}
