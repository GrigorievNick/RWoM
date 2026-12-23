using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.Alerts;
using TorannMagic.ClassProgression;
using TorannMagic.Factions;
using TorannMagic.Golems;
using TorannMagic.Hud;
using TorannMagic.ModOptions;
using TorannMagic.TMDefs;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class VfxAndElementalSynergyTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("VfxModernization.DeclarativeTracksUvAtlasesAndXmlDefs", DeclarativeTracksUvAtlasesAndXmlDefs);
        yield return new("VfxModernization.SchoolProfilesRankScalingAndGizmoCostPips", SchoolProfilesRankScalingAndGizmoCostPips);
        yield return new("VfxModernization.VisualAspectsUnlockOverrideAndSavePersistence", VisualAspectsUnlockOverrideAndSavePersistence);
        yield return new("VfxModernization.ElementalReactionsAllFiveCombosIcdAndToggle", ElementalReactionsAllFiveCombosIcdAndToggle);
        yield return new("VfxModernization.FleshGolemUninstalledUpgradePartsDoNotTriggerCriticalAlertOrRestoreBill", FleshGolemUninstalledUpgradePartsDoNotTriggerCriticalAlertOrRestoreBill);
        yield return new("VfxModernization.NewbornInheritingMotherFactionRoleKeepsMagicallyGiftedGeneInsteadOfWarlock", NewbornInheritingMotherFactionRoleKeepsMagicallyGiftedGeneInsteadOfWarlock);
        yield return new("VfxModernization.SpatialSoundOnCameraFallbackAndAlertVisibilitySettings", SpatialSoundOnCameraFallbackAndAlertVisibilitySettings);
        yield return new("VfxModernization.NecromancerUndeadCollapseFactionReleaseAndUpstreamGizmoTabSalvage", NecromancerUndeadCollapseFactionReleaseAndUpstreamGizmoTabSalvage);
        yield return new("VfxModernization.GrimoireAutoSwitchSummonMinionThirdSkillAndAtlasUndeadWealth", GrimoireAutoSwitchSummonMinionThirdSkillAndAtlasUndeadWealth);
        yield return new("VfxModernization.BeaconCombatShield80EmitterPerimeterFastPathAndInterception", BeaconCombatShield80EmitterPerimeterFastPathAndInterception);
        yield return new("VfxModernization.WaylithGpuShaderThreeTierSettingAssetsAndParity", WaylithGpuShaderThreeTierSettingAssetsAndParity);
    }

    private sealed class VfxSandbox : IDisposable
    {
        private readonly Game previousGame = Current.Game;
        private readonly HediffDef[] oldHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToArray();
        private readonly TM_ElementalAspectDef[] oldAspects = DefDatabase<TM_ElementalAspectDef>.AllDefsListForReading.ToArray();
        private readonly ClassDisciplineDef[] oldProfiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToArray();
        private readonly PawnCapacityDef[] oldCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToArray();
        private readonly NeedDef oldManaDef = TorannMagicDefOf.TM_Mana;
        private readonly DamageDef oldCut = DamageDefOf.Cut;
        private readonly DamageDef oldBurn = DamageDefOf.Burn;
        private readonly DamageDef oldFlame = DamageDefOf.Flame;
        private readonly DamageDef oldFrost = DamageDefOf.Frostbite;
        private readonly object harmony;
        private readonly string patchId = "rwom.vfx.sandbox." + Guid.NewGuid();
        private int nextId = 94000;

        public readonly Game Game;
        public static readonly List<(Thing target, DamageInfo dinfo)> RecordedDamages = new();

        private static bool SkipPhysiology() => false;

        private static bool InterceptTakeDamage(Thing __instance, DamageInfo dinfo, ref DamageWorker.DamageResult __result)
        {
            RecordedDamages.Add((__instance, dinfo));
            __result = new DamageWorker.DamageResult();
            return false;
        }

        public VfxSandbox(RuntimeFixture f)
        {
            RecordedDamages.Clear();
            LoadBaseDefinitions(f);
            Settings.Instance ??= new Settings();
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
            {
                DefDatabase<PawnCapacityDef>.Add(new PawnCapacityDef { defName = "VfxSandboxCapacity" });
            }

            DamageDefOf.Cut ??= new DamageDef { defName = "Cut", harmsHealth = true, workerClass = typeof(DamageWorker) };
            DamageDefOf.Burn ??= new DamageDef { defName = "Burn", harmsHealth = true, workerClass = typeof(DamageWorker) };
            DamageDefOf.Flame ??= new DamageDef { defName = "Flame", harmsHealth = true, workerClass = typeof(DamageWorker) };
            DamageDefOf.Frostbite ??= new DamageDef { defName = "Frostbite", harmsHealth = true, workerClass = typeof(DamageWorker) };
            DamageDefOf.Cut.workerClass ??= typeof(DamageWorker);
            DamageDefOf.Burn.workerClass ??= typeof(DamageWorker);
            DamageDefOf.Flame.workerClass ??= typeof(DamageWorker);
            DamageDefOf.Frostbite.workerClass ??= typeof(DamageWorker);

            RegisterHediffIfMissing("TM_ElementalPrimerHD", typeof(Hediff_ElementalPrimer), false);
            RegisterHediffIfMissing("TM_Reaction_ThermalShockHD", typeof(HediffWithComps), true);
            RegisterHediffIfMissing("TM_Reaction_EclipseHD", typeof(HediffWithComps), true);
            RegisterHediffIfMissing("TM_Reaction_CrimsonShatterHD", typeof(HediffWithComps), true);
            RegisterHediffIfMissing("TM_Reaction_WildfireHD", typeof(Hediff_ControlledWildfire), true);

            var assembly = Assembly.Load("0Harmony");
            harmony = Activator.CreateInstance(assembly.GetType("HarmonyLib.Harmony")!, patchId)!;
            var hook = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(VfxSandbox).GetMethod(nameof(SkipPhysiology), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,
                new object?[] { typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!, hook, null, null, null });
            var dmgHook = Activator.CreateInstance(assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(VfxSandbox).GetMethod(nameof(InterceptTakeDamage), BindingFlags.Static | BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony,
                new object?[] { typeof(Thing).GetMethod(nameof(Thing.TakeDamage))!, dmgHook, null, null, null });

            Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Game, "tickManager", new TickManager());
            Set(Game, "uniqueIDsManager", new UniqueIDsManager());
            Set(Game, "maps", new List<Map>());
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.worldPawns = new RimWorld.Planet.WorldPawns();
            world.worldObjects = new RimWorld.Planet.WorldObjectsHolder();
            Set(Game, "worldInt", world);
            Set(Game.tickManager, "ticksGameInt", 1000);
            Game.tickManager.gameStartAbsTick = 1000;
            Current.Game = Game;
        }

        public (Pawn pawn, CompAbilityUserMagic magic) MakeMage(string disciplineId)
        {
            var created = PawnWithComps(true, false);
            Pawn pawn = created.pawn;
            pawn.thingIDNumber = nextId++;
            pawn.Name = new NameSingle("Mage" + pawn.thingIDNumber);
            pawn.def.race.intelligence = Intelligence.Humanlike;
            pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "Torso", hitPoints = 40 } } };
            pawn.stances = new Pawn_StanceTracker(pawn);

            TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
            created.magic!.maxMP = 1.0f;
            var mana = (Need_Mana)RuntimeHelpers.GetUninitializedObject(typeof(Need_Mana));
            mana.def = TorannMagicDefOf.TM_Mana;
            Set(mana, "pawn", pawn);
            Set(mana, "curLevelInt", 1.0f);
            pawn.needs.AllNeeds.Add(mana);

            var prog = new CompClassProgression { parent = pawn };
            pawn.AllComps.Add(prog);
            prog.BeginNewProgression(Vocation.Mage);
            string profDefName = "Profile_" + disciplineId.Replace('.', '_');
            if (DefDatabase<ClassDisciplineDef>.GetNamedSilentFail(profDefName) == null)
            {
                DefDatabase<ClassDisciplineDef>.Add(new ClassDisciplineDef
                {
                    defName = profDefName,
                    profileId = disciplineId,
                    domain = DisciplineDomain.Magic
                });
            }
            prog.State.TryAddFoundation(disciplineId, DisciplineDomain.Magic);
            return (pawn, created.magic);
        }

        public void SetTicks(int ticks) => Set(Game.tickManager, "ticksGameInt", ticks);

        private static void RegisterHediffIfMissing(string defName, Type cls, bool withDisappears)
        {
            if (DefDatabase<HediffDef>.GetNamedSilentFail(defName) != null) return;
            var hd = new HediffDef
            {
                defName = defName,
                label = defName,
                hediffClass = cls,
                initialSeverity = 0.5f,
                maxSeverity = 5f,
                comps = new List<HediffCompProperties>()
            };
            if (withDisappears)
                hd.comps.Add(new HediffCompProperties_Disappears { disappearsAfterTicks = new IntRange(240, 240) });
            DefDatabase<HediffDef>.Add(hd);
        }

        public void Dispose()
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, new object[] { patchId });
            Current.Game = previousGame;
            TorannMagicDefOf.TM_Mana = oldManaDef;
            DamageDefOf.Cut = oldCut;
            DamageDefOf.Burn = oldBurn;
            DamageDefOf.Flame = oldFlame;
            DamageDefOf.Frostbite = oldFrost;

            DefDatabase<HediffDef>.Clear();
            foreach (var d in oldHediffs) DefDatabase<HediffDef>.Add(d);

            DefDatabase<TM_ElementalAspectDef>.Clear();
            foreach (var d in oldAspects) DefDatabase<TM_ElementalAspectDef>.Add(d);

            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in oldProfiles) DefDatabase<ClassDisciplineDef>.Add(d);

            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var d in oldCapacities) DefDatabase<PawnCapacityDef>.Add(d);
        }
    }

    private static void DeclarativeTracksUvAtlasesAndXmlDefs(RuntimeFixture f)
    {
        // 1. Keyframe track parsing & easing curves
        TM_VfxTrack track = TM_VfxTrack.Parse("0:0.2 outBack, 0.20:1.0, 0.50:0.0 inQuad", 1f);
        Check.Equal(false, track.IsConstant, "multi-key track is not constant");
        Check.Equal(true, Mathf.Abs(track.Evaluate(0f) - 0.2f) < 0.001f, "t=0 evaluates to first key");
        Check.Equal(true, track.Evaluate(0.14f) > 1.0f, "outBack overshoots past 1.0 before settling");
        Check.Equal(true, Mathf.Abs(track.Evaluate(0.20f) - 1.0f) < 0.001f, "t=0.20 hits 1.0");
        Check.Equal(true, Mathf.Abs(track.Evaluate(0.50f) - 0.0f) < 0.001f, "t=0.50 decays to 0.0");

        Color parsed = TM_VfxTrack.ParseHexColor("#38bdf8", Color.black);
        Check.Equal(true, parsed.b > 0.95f && parsed.r < 0.25f, "hex color #38bdf8 parsed accurately");

        // 2. Flipbook UV slicing (8x2 = 16 frames)
        Rect uv0 = TM_VfxTextureCache.GetFrameUvRect(0, 8, 2, 16);
        Check.Equal(true, Mathf.Approximately(uv0.x, 0f) && Mathf.Approximately(uv0.y, 0.5f) && Mathf.Approximately(uv0.width, 0.125f) && Mathf.Approximately(uv0.height, 0.5f),
            "frame 0 maps to top-left cell in Unity UV coordinates");
        Rect uv9 = TM_VfxTextureCache.GetFrameUvRect(9, 8, 2, 16);
        Check.Equal(true, Mathf.Approximately(uv9.x, 0.125f) && Mathf.Approximately(uv9.y, 0f),
            "frame 9 maps to row 1 col 1 in Unity UV coordinates");

        // 3. Validate TM_VfxDefs.xml + physical PNG atlases + RU/EN localization parity
        string vfxXmlPath = Path.Combine(f.Repository, "v1.7", "Defs", "VfxDefs", "TM_VfxDefs.xml");
        Check.Equal(true, File.Exists(vfxXmlPath), "TM_VfxDefs.xml exists");
        XDocument doc = XDocument.Load(vfxXmlPath);

        var elemNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (XElement el in doc.Root!.Elements("TorannMagic.Visuals.TM_VfxElementDef"))
        {
            string defName = el.Element("defName")!.Value;
            string texPath = el.Element("texPath")!.Value;
            elemNames.Add(defName);

            string fullPng = Path.Combine(f.Repository, "v1.7", "Textures", texPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
            Check.Equal(true, File.Exists(fullPng), $"Base VFX atlas exists on disk: {fullPng}");

            string? glowPath = el.Element("glowTexPath")?.Value;
            if (!string.IsNullOrEmpty(glowPath))
            {
                string fullGlow = Path.Combine(f.Repository, "v1.7", "Textures", glowPath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Check.Equal(true, File.Exists(fullGlow), $"Paired wide Glow atlas exists on disk: {fullGlow}");
            }
        }
        Check.Equal(true, elemNames.Count >= 9, "At least 9 dual-pass VFX elements defined");

        int vfxCount = 0;
        foreach (XElement vdef in doc.Root!.Elements("TorannMagic.Visuals.TM_VfxDef"))
        {
            vfxCount++;
            foreach (XElement layer in vdef.Element("layers")!.Elements("li"))
            {
                string refEl = layer.Element("element")!.Value;
                Check.Equal(true, elemNames.Contains(refEl), $"TM_VfxDef '{vdef.Element("defName")!.Value}' references valid element '{refEl}'");
            }
        }
        Check.Equal(true, vfxCount >= 7, "Core cast, flight, impact, and reaction TM_VfxDefs are defined");

        // Validate EN & RU Keyed parity
        var enKeys = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Languages", "English", "Keyed", "TM_VfxAndSynergy.xml"))
            .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        var ruKeys = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Languages", "Russian", "Keyed", "TM_VfxAndSynergy.xml"))
            .Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        Check.Equal(enKeys.Count, ruKeys.Count, "Russian and English VFX/Synergy keyed counts match");
        foreach (string k in enKeys)
            Check.Equal(true, ruKeys.Contains(k), "Russian contains key " + k);
    }

    private static void SchoolProfilesRankScalingAndGizmoCostPips(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);

        TMAbilityDef fireAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Fireball") ?? f.AddAbility("TM_Fireball");
        fireAb.manaCost = 0.35f;
        fireAb.consumeEnergy = true;

        TMAbilityDef iceAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Icebolt") ?? f.AddAbility("TM_Icebolt");
        iceAb.manaCost = 0.20f;
        iceAb.consumeEnergy = true;

        TMAbilityDef strikeAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Cleave") ?? f.AddAbility("TM_Cleave");
        strikeAb.staminaCost = 0.25f;
        strikeAb.manaCost = 0f;
        strikeAb.consumeEnergy = true;

        Check.Equal(TM_VisualSchool.Fire, TM_SchoolVisualProfile.ClassifySchool(null, fireAb), "TM_Fireball classifies as Fire");
        Check.Equal(TM_VisualSchool.Ice, TM_SchoolVisualProfile.ClassifySchool(null, iceAb), "TM_Icebolt classifies as Ice");
        Check.Equal(TM_VisualSchool.Martial, TM_SchoolVisualProfile.ClassifySchool(null, strikeAb), "Stamina-only ability classifies as Martial");

        Check.Equal(true, TM_SchoolVisualProfile.RankScaleFactor(0) < TM_SchoolVisualProfile.RankScaleFactor(1)
            && TM_SchoolVisualProfile.RankScaleFactor(1) < TM_SchoolVisualProfile.RankScaleFactor(2)
            && TM_SchoolVisualProfile.RankScaleFactor(2) < TM_SchoolVisualProfile.RankScaleFactor(3),
            "Rank 0..III visual scale increases monotonically");
        Check.Equal(true, TM_SchoolVisualProfile.RankScaleFactor(3) <= 1.45f, "Rank III scale stays restrained without screen bloat");

        var (mage, magicComp) = sb.MakeMage("rwom.fire");
        magicComp.Mana.CurLevel = 0.90f;
        bool okHigh = TM_AbilityGizmoFrameDrawer.TryResolveResourceCost(mage, fireAb, magicComp, null, out string txt1, out _, out bool affordHigh);
        Check.Equal(true, okHigh && affordHigh && !string.IsNullOrEmpty(txt1), "sufficient mana marks gizmo cost badge affordable");

        magicComp.Mana.CurLevel = 0.05f;
        bool okLow = TM_AbilityGizmoFrameDrawer.TryResolveResourceCost(mage, fireAb, magicComp, null, out _, out _, out bool affordLow);
        Check.Equal(true, okLow && !affordLow, "low mana marks gizmo cost badge unaffordable (red warning)");
    }

    private static void VisualAspectsUnlockOverrideAndSavePersistence(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);

        var azula = new TM_ElementalAspectDef
        {
            defName = "TM_Aspect_AzulaBlueFlame",
            label = "Azula's Blue Flame",
            primaryHex = "#38bdf8",
            glowHex = "#1d4ed8"
        };
        azula.ResolveReferences();
        DefDatabase<TM_ElementalAspectDef>.Add(azula);

        var (mage, magic) = sb.MakeMage("rwom.fire");
        TMAbilityDef fireAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Fireball") ?? f.AddAbility("TM_Fireball");
        TMAbilityDef cleaveAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Cleave") ?? f.AddAbility("TM_Cleave");
        cleaveAb.staminaCost = 0.20f;
        cleaveAb.manaCost = 0f;

        TM_VisualPalette defaultPal = TM_SchoolVisualProfile.ResolvePalette(mage, fireAb);
        Check.Equal(true, defaultPal.AspectDefName == null && defaultPal.Primary.r > 0.9f, "unattuned Fire Mage uses warm orange fire palette");

        ElementalVisualAspects.UnlockAspect(mage, azula.defName, equipNow: true);
        Check.Equal(true, ElementalVisualAspects.IsUnlocked(mage, azula.defName), "Azula aspect unlocked on mage");

        TM_VisualPalette bluePal = TM_SchoolVisualProfile.ResolvePalette(mage, fireAb);
        Check.Equal(azula.defName, bluePal.AspectDefName, "active aspect overrides magic palette");
        Check.Equal(true, bluePal.Primary.b > 0.90f && bluePal.Primary.r < 0.30f, "Fireball shifts to sapphire-cobalt blue");

        TM_VisualPalette martialPal = TM_SchoolVisualProfile.ResolvePalette(mage, cleaveAb);
        Check.Equal(true, martialPal.AspectDefName == null, "physical Martial skills keep steel-amber palette unaffected by magic aspect");

        // Scribe save/load persistence roundtrip
        string saveFile = Path.Combine(Path.GetTempPath(), "rwom_aspect_roundtrip_" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            Scribe.saver.InitSaving(saveFile, "AspectSaveTest");
            try { magic.ExposeVisualAspects(); }
            finally { Scribe.saver.FinalizeSaving(); }

            magic.activeVisualAspect = null;
            magic.unlockedVisualAspects.Clear();

            Scribe.loader.InitLoading(saveFile);
            try
            {
                magic.ExposeVisualAspects();
                Scribe.loader.FinalizeLoading();
            }
            finally
            {
                Scribe.ForceStop();
            }

            Check.Equal(azula.defName, magic.activeVisualAspect, "activeVisualAspect persists across Scribe save/load");
            Check.Equal(true, magic.unlockedVisualAspects.Contains(azula.defName), "unlockedVisualAspects list persists across Scribe save/load");
        }
        finally
        {
            if (File.Exists(saveFile)) File.Delete(saveFile);
        }

        TM_SyncedCommands.SetActiveVisualAspect(mage, string.Empty);
        Check.Equal(true, string.IsNullOrEmpty(magic.activeVisualAspect), "TM_SyncedCommands resets palette to school default while keeping unlock");
        Check.Equal(true, ElementalVisualAspects.IsUnlocked(mage, azula.defName), "aspect remains unlocked after switching back to default");
    }

    private static void ElementalReactionsAllFiveCombosIcdAndToggle(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);

        // 1. Verify all 5 reaction matrix pairs (symmetric order)
        Check.Equal(TM_ReactionKind.Melt, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Fire, TM_ElementalPrimerKind.Ice), "Fire + Ice = Melt");
        Check.Equal(TM_ReactionKind.Melt, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Ice, TM_ElementalPrimerKind.Fire), "Ice + Fire = Melt");
        Check.Equal(TM_ReactionKind.Conduct, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Ice, TM_ElementalPrimerKind.Lightning), "Ice + Lightning = Conduct");
        Check.Equal(TM_ReactionKind.Eclipse, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Holy, TM_ElementalPrimerKind.Shadow), "Holy + Shadow = Eclipse");
        Check.Equal(TM_ReactionKind.CrimsonShatter, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Blood, TM_ElementalPrimerKind.Ice), "Blood + Ice = CrimsonShatter");
        Check.Equal(TM_ReactionKind.Wildfire, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Nature, TM_ElementalPrimerKind.Fire), "Nature + Fire = Wildfire");
        Check.Equal(TM_ReactionKind.None, ElementalReactionSystem.ResolveReaction(TM_ElementalPrimerKind.Fire, TM_ElementalPrimerKind.Fire), "Same element refreshes primer without self-reacting");

        // 2. Live Pawn damage pipeline: Mundane gun exclusion, Melt debuff, 2s anti-spam ICD, Eclipse mana restore, and Settings toggle
        var (caster, casterMagic) = sb.MakeMage("rwom.brightmage");
        var (target, _) = sb.MakeMage("rwom.fire");
        sb.SetTicks(1000);

        DamageDef bulletDef = DefDatabase<DamageDef>.GetNamedSilentFail("Bullet") ?? new DamageDef { defName = "Bullet" };
        Check.Equal(TM_ElementalPrimerKind.None, ElementalReactionSystem.ClassifyDamageElement(new DamageInfo(bulletDef, 12f)),
            "mundane gunfire does not prime elemental magic reactions");

        DamageDef fireDmg = DamageDefOf.Flame;
        DamageDef frostDmg = DamageDefOf.Frostbite;
        DamageDef holyDmg = new DamageDef { defName = "TM_HolyBoltDmg", harmsHealth = true };
        DamageDef shadowDmg = new DamageDef { defName = "TM_ShadowBoltDmg", harmsHealth = true };

        // Hit 1: Fire primes target
        TM_ReactionKind r1 = ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(fireDmg, 8f, 0f, -1f, caster), 8f);
        Check.Equal(TM_ReactionKind.None, r1, "first elemental hit primes target without reacting");

        // Hit 2 (within 7s): Frost triggers Melt & applies TM_Reaction_ThermalShockHD + deals bonus thermal damage
        sb.SetTicks(1060);
        TM_ReactionKind r2 = ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(frostDmg, 8f, 0f, -1f, caster), 8f);
        Check.Equal(TM_ReactionKind.Melt, r2, "Frost on Fire-primed target triggers Melt");
        Check.NotNull(target.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("TM_Reaction_ThermalShockHD")),
            "Melt applies Thermal Shock armor vulnerability hediff");
        Check.Equal(1, VfxSandbox.RecordedDamages.Count, "Melt delivers exactly one bonus reaction damage packet without recursion");
        Check.Equal(true, VfxSandbox.RecordedDamages[0].dinfo.Amount >= 6f, "Melt bonus thermal damage meets minimum threshold");

        // Hit 3 (0.5s later, inside 2s ICD): blocked by anti-spam internal cooldown!
        sb.SetTicks(1090);
        TM_ReactionKind rBlocked = ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(fireDmg, 8f, 0f, -1f, caster), 8f);
        Check.Equal(TM_ReactionKind.None, rBlocked, "2s internal cooldown blocks immediate reaction spam");

        // After 2s ICD expires: Holy + Shadow triggers Eclipse & restores Mana to caster
        sb.SetTicks(1300);
        casterMagic.Mana.CurLevel = 0.40f;
        ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(holyDmg, 6f, 0f, -1f, caster), 6f);
        sb.SetTicks(1330);
        TM_ReactionKind rEclipse = ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(shadowDmg, 6f, 0f, -1f, caster), 6f);
        Check.Equal(TM_ReactionKind.Eclipse, rEclipse, "Holy + Shadow triggers Eclipse");
        Check.Equal(true, casterMagic.Mana.CurLevel > 0.47f, "Eclipse restores mana pulse to triggering mage");

        // Mod setting toggle disables reactions cleanly
        bool prevSetting = Settings.Instance.enableElementalReactions;
        Settings.Instance.enableElementalReactions = false;
        try
        {
            sb.SetTicks(2000);
            ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(fireDmg, 6f, 0f, -1f, caster), 6f);
            TM_ReactionKind rOff = ElementalReactionSystem.NotifyPawnDamaged(target, new DamageInfo(frostDmg, 6f, 0f, -1f, caster), 6f);
            Check.Equal(TM_ReactionKind.None, rOff, "disabling enableElementalReactions suppresses reactions cleanly");
        }
        finally
        {
            Settings.Instance.enableElementalReactions = prevSetting;
        }
    }

    private static void FleshGolemUninstalledUpgradePartsDoNotTriggerCriticalAlertOrRestoreBill(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);
        if (HediffDefOf.MissingBodyPart == null)
        {
            var missingDef = DefDatabase<HediffDef>.GetNamedSilentFail("MissingBodyPart")
                ?? new HediffDef { defName = "MissingBodyPart", label = "missing body part", hediffClass = typeof(Hediff_MissingPart) };
            if (DefDatabase<HediffDef>.GetNamedSilentFail("MissingBodyPart") == null)
                DefDatabase<HediffDef>.Add(missingDef);
            HediffDefOf.MissingBodyPart = missingDef;
        }

        // Build a Flesh Golem body with 6 uninstalled optional upgrade slots (Horns, Cleavers, Wings, Bracers)
        var coreRecord = new BodyPartRecord { def = new BodyPartDef { defName = "Flesh_Body", hitPoints = 120 }, coverageAbs = 1f, coverageAbsWithChildren = 1f };
        var leftArm = new BodyPartRecord { def = new BodyPartDef { defName = "Flesh_LeftArm", hitPoints = 50 }, parent = coreRecord, coverageAbs = 0.08f, coverageAbsWithChildren = 0.08f };
        string[] optionalPartNames = { "Flesh_Horns", "Flesh_LeftArm_Cleaver", "Flesh_RightArm_Cleaver", "Flesh_Wings", "Flesh_Tusks", "Flesh_EvilEye" };
        var optionalRecords = new List<BodyPartRecord>();
        foreach (string pn in optionalPartNames)
        {
            var rec = new BodyPartRecord
            {
                def = new BodyPartDef { defName = pn, hitPoints = 45 },
                parent = coreRecord,
                coverageAbs = 0.06f,
                coverageAbsWithChildren = 0.06f
            };
            optionalRecords.Add(rec);
            coreRecord.parts.Add(rec);
        }
        coreRecord.parts.Add(leftArm);

        var bodyDef = new BodyDef { defName = "TM_FleshGolem_TestBody", corePart = coreRecord };
        Set(bodyDef, "cachedAllParts", new List<BodyPartRecord> { coreRecord, leftArm }.Concat(optionalRecords).ToList());

        var playerFaction = new Faction { loadID = 1, def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
        var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
        world.factionManager = new FactionManager();
        world.factionManager.AllFactionsListForReading.Add(playerFaction);
        Set(world.factionManager, "ofPlayer", playerFaction);
        Set(sb.Game, "worldInt", world);

        var golemDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        golemDef.defName = "TM_FleshGolemP";
        golemDef.race = new RaceProperties { intelligence = Intelligence.ToolUser, body = bodyDef, baseHealthScale = 2.0f };

        var golem = new TMPawnGolem { def = golemDef, thingIDNumber = 99501, Name = new NameSingle("FleshGolem1") };
        Set(golem, "factionInt", playerFaction);
        golem.health = new Pawn_HealthTracker(golem);
        golem.needs = new Pawn_NeedsTracker(golem);

        var compGolem = new CompGolem { parent = golem };
        var upgrades = new List<TM_GolemUpgrade>();
        foreach (BodyPartRecord optRec in optionalRecords)
        {
            upgrades.Add(new TM_GolemUpgrade
            {
                currentLevel = 0, // NOT installed yet
                golemUpgradeDef = new TM_GolemUpgradeDef
                {
                    defName = "Upg_" + optRec.def.defName,
                    bodypart = optRec.def,
                    partRequiresUpgrade = true,
                    maxLevel = 1
                }
            });

            var mp = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, golem, optRec);
            golem.health.hediffSet.hediffs.Add(mp);
        }

        var restoreUpgrade = new TM_GolemUpgrade
        {
            currentLevel = 0,
            golemUpgradeDef = new TM_GolemUpgradeDef
            {
                defName = "TM_Golem_FleshRestore",
                maxLevel = 0,
                recipe = new RecipeDef { defName = "TM_FleshGolem_RestorePart" },
                workstationEffects = new List<GolemWorkstationEffect> { new GolemWorkstationEffect_RestorePart() }
            }
        };
        upgrades.Add(restoreUpgrade);
        var tmGolem = (TM_Golem)RuntimeHelpers.GetUninitializedObject(typeof(TM_Golem));
        tmGolem.upgrades = upgrades;
        compGolem.Golem = tmGolem;
        Set(golem, "comps", new List<ThingComp> { compGolem });

        var workstation = (Building_TMGolemBase)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMGolemBase));
        Set(workstation, "billStack", new BillStack(workstation));

        // 1. Uninstalled horns/cleavers/wings must NOT lower effective integrity, trigger Golem Critical alert, or allow queueing Restore Part
        float integrity = GolemComponentOrderPlanner.CalculateEffectiveGolemHealthSummary(golem, upgrades, out int missingCount);
        Check.Equal(true, Mathf.Approximately(integrity, 1f), "uninstalled Flesh Golem upgrade slots leave effective integrity at 100%");
        Check.Equal(0, missingCount, "uninstalled upgrade slots report 0 missing structural parts");
        Check.Equal(false, TMAlertHelpers.IsGolemCritical(golem), "healthy Flesh Golem without horns/cleavers does NOT trigger Golem critical condition");
        Check.Equal(false, GolemComponentOrderPlanner.CanQueueUpgrade(workstation, restoreUpgrade, out string failReason, golem),
            "Restore Part is disabled in Golem Grimoire when only uninstalled upgrade slots are missing");
        Check.Equal(true, !string.IsNullOrEmpty(failReason), "Restore Part explains why it is unavailable");

        // 2. Once Horns ARE installed (currentLevel = 1) and later destroyed in combat, both Critical Alert and Restore Part activate!
        upgrades[0].currentLevel = 1;
        Check.Equal(true, GolemComponentOrderPlanner.HasRestorableMissingPart(golem, upgrades), "destroyed installed Horns count as restorable missing part");
        Check.Equal(true, TMAlertHelpers.IsGolemCritical(golem), "destroyed installed Horns trigger Golem critical condition alert");
        Check.Equal(true, GolemComponentOrderPlanner.CanQueueUpgrade(workstation, restoreUpgrade, out _, golem),
            "Restore Part becomes queueable once an installed part or base limb is missing");
    }

    private static void NewbornInheritingMotherFactionRoleKeepsMagicallyGiftedGeneInsteadOfWarlock(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);
        TorannMagicDefOf.TM_Gifted.degreeDatas ??= new List<TraitDegreeData> { new TraitDegreeData { degree = 0, label = "magically gifted" } };
        if (TorannMagicDefOf.TM_Gifted.degreeDatas.Count == 0)
            TorannMagicDefOf.TM_Gifted.degreeDatas.Add(new TraitDegreeData { degree = 0, label = "magically gifted" });

        TorannMagicDefOf.Warlock.degreeDatas ??= new List<TraitDegreeData> { new TraitDegreeData { degree = 0, label = "warlock" } };
        if (TorannMagicDefOf.Warlock.degreeDatas.Count == 0)
            TorannMagicDefOf.Warlock.degreeDatas.Add(new TraitDegreeData { degree = 0, label = "warlock" });

        // Simulate a newborn baby whose geneticMother was a recruited TM_CovenArchmage (FactionClassRole: rwom.warlock)
        var created = PawnWithComps(false, false);
        Pawn baby = created.pawn;
        baby.thingIDNumber = 99502;
        baby.def.race.lifeStageAges = new List<LifeStageAge>
        {
            new LifeStageAge { minAge = 0f, def = new LifeStageDef { defName = "HumanlikeBaby", developmentalStage = DevelopmentalStage.Baby } },
            new LifeStageAge { minAge = 3f, def = new LifeStageDef { defName = "HumanlikeChild", developmentalStage = DevelopmentalStage.Child } },
            new LifeStageAge { minAge = 13f, def = new LifeStageDef { defName = "HumanlikeAdult", developmentalStage = DevelopmentalStage.Adult } }
        };
        baby.ageTracker = new Pawn_AgeTracker(baby) { AgeBiologicalTicks = 0L };
        Set(baby.ageTracker, "cachedLifeStageIndex", 0);
        baby.kindDef = new PawnKindDef
        {
            defName = "TM_CovenArchmage",
            race = baby.def,
            modExtensions = new List<DefModExtension> { new FactionClassRole { profileId = "rwom.warlock", hybrid = false } }
        };
        var prog = new CompClassProgression { parent = baby };
        baby.AllComps.Add(prog);

        // Newborn has TM_Gifted from inherited Hidden Mage gene
        baby.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.TM_Gifted, 0, true));

        // 1. Neither GenerateTraits postfix nor FactionClassAssignment may turn the newborn into a Warlock
        Check.Equal(false, FactionClassAssignment.HasExplicitRole(baby), "newborn inheriting mother's TM_CovenArchmage kindDef is not treated as an adult specialist");

        var prevSettings = Settings.Instance;
        Settings.Instance = new Settings { baseMageChance = 1f, advMageChance = 1f, baseFighterChance = 1f, advFighterChance = 1f, Demonkin = true };
        try
        {
            var genTraitsPostfix = typeof(TorannMagicMod).GetNestedType("PawnGenerator_Patch", BindingFlags.Public | BindingFlags.NonPublic)!
                .GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
            genTraitsPostfix.Invoke(null, new object[] { baby });
        }
        finally
        {
            Settings.Instance = prevSettings;
        }

        Check.Equal(false, FactionClassAssignment.EnsureClass(baby), "EnsureClass refuses to assign Warlock to newborn");
        Check.Equal(true, baby.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted), "newborn keeps Magically Gifted trait");
        Check.Equal(false, baby.story.traits.HasTrait(TorannMagicDefOf.Warlock), "newborn does not receive Warlock trait");
        Check.Equal(true, prog.State == null, "newborn has no Warlock progression state");

        // 2. Even after growing to adulthood (age 18), the birth receipt prevents retroactive Warlock coercion on reload
        baby.ageTracker.AgeBiologicalTicks = 18L * 3600000L;
        Set(baby.ageTracker, "cachedLifeStageIndex", 2);
        Check.Equal(true, FactionClassAssignment.EnsureClass(baby), "birth receipt remembers pawn was born as a juvenile");
        Check.Equal(true, baby.story.traits.HasTrait(TorannMagicDefOf.TM_Gifted), "grown colonist still keeps Magically Gifted until choosing their own class");
        Check.Equal(false, baby.story.traits.HasTrait(TorannMagicDefOf.Warlock), "grown colonist is never retroactively turned into an NPC Warlock");
    }

    private static void SpatialSoundOnCameraFallbackAndAlertVisibilitySettings(RuntimeFixture f)
    {
        // 1. Verify TM_BattleHymnSD & TM_VibrationLow in World_Oneshots_Sounds.xml are 3D spatial (onCamera=False)
        //    and our SoundStarter.PlayOneShotOnCamera Harmony fallback intercepts spatial sounds cleanly without errors.
        string soundsXmlPath = Path.Combine(f.Repository, "v1.7", "Defs", "SoundDefs", "World_Oneshots_Sounds.xml");
        var soundsDoc = XDocument.Load(soundsXmlPath);
        var battleHymnEl = soundsDoc.Root!.Elements("SoundDef")
            .FirstOrDefault(e => (string?)e.Element("defName") == "TM_BattleHymnSD");
        Check.NotNull(battleHymnEl, "TM_BattleHymnSD exists in World_Oneshots_Sounds.xml");

        var spatialSound = new SoundDef
        {
            defName = "TM_BattleHymnSD_Test",
            subSounds = new List<Verse.Sound.SubSoundDef> { new Verse.Sound.SubSoundDef { onCamera = false } }
        };
        var cameraSound = new SoundDef
        {
            defName = "ItemEnchanted_Test",
            subSounds = new List<Verse.Sound.SubSoundDef> { new Verse.Sound.SubSoundDef { onCamera = true } }
        };

        var fallbackType = typeof(TMAlertHelpers).Assembly.GetType("TorannMagic.Alerts.Patch_SoundStarter_PlayOneShotOnCamera_SpatialFallback", throwOnError: true)!;
        var hasOnCamera = fallbackType.GetMethod("HasOnCameraSubSound", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        var prefix = fallbackType.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;

        Check.Equal(false, (bool)hasOnCamera.Invoke(null, new object?[] { spatialSound })!, "3D spatial SoundDef reports HasOnCameraSubSound = false");
        Check.Equal(true, (bool)hasOnCamera.Invoke(null, new object?[] { cameraSound })!, "on-camera SoundDef reports HasOnCameraSubSound = true");
        Check.Equal(false, (bool)prefix.Invoke(null, new object?[] { spatialSound, null })!, "PlayOneShotOnCamera fallback intercepts 3D SoundDef before vanilla Log.Error");
        var uninitializedMap = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        Check.Equal(false, (bool)prefix.Invoke(null, new object?[] { spatialSound, uninitializedMap })!, "PlayOneShotOnCamera fallback safely handles torn-down/uninitialized Map without NullReferenceException");
        Check.Equal(true, (bool)prefix.Invoke(null, new object?[] { cameraSound, null })!, "PlayOneShotOnCamera fallback lets genuine onCamera SoundDef run normally");

        string battleHymnCs = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic", "RimWorldOfMagic", "Verb_BattleHymn.cs"));
        Check.Equal(false, battleHymnCs.Contains("PlayOneShotOnCamera"), "Verb_BattleHymn plays TM_BattleHymnSD positionally at caster position");

        // 2. Verify Alert visibility toggles suppress Grimoire milestone & tactical status alerts and round-trip through Scribe
        var prevProgramState = Current.ProgramState;
        var prevSettings = Settings.Instance;
        string tempSettingsFile = Path.Combine(Path.GetTempPath(), "rwom_alert_settings_" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            Current.ProgramState = ProgramState.Playing;
            Settings.Instance = new Settings
            {
                showGrimoireMilestoneAlert = false,
                showTacticalStatusAlerts = false
            };

            Check.Equal(false, new Alert_TMClassMilestoneReady().GetReport().active, "Grimoire milestone alert suppressed when showGrimoireMilestoneAlert = false");
            Check.Equal(false, new Alert_TMGolemCritical().GetReport().active, "Golem critical alert suppressed when showTacticalStatusAlerts = false");
            Check.Equal(false, new Alert_TMUndeadUpkeepDeficit().GetReport().active, "Undead upkeep alert suppressed when showTacticalStatusAlerts = false");
            Check.Equal(false, new Alert_TMArcaneHazardOrLowPortal().GetReport().active, "Portal/Rift alert suppressed when showTacticalStatusAlerts = false");

            Scribe.saver.InitSaving(tempSettingsFile, "testSettings");
            Settings.Instance.ExposeData();
            Scribe.saver.FinalizeSaving();

            var loaded = new Settings();
            Scribe.loader.InitLoading(tempSettingsFile);
            loaded.ExposeData();
            Scribe.loader.FinalizeLoading();

            Check.Equal(false, loaded.showGrimoireMilestoneAlert, "showGrimoireMilestoneAlert = false persists via Scribe");
            Check.Equal(false, loaded.showTacticalStatusAlerts, "showTacticalStatusAlerts = false persists via Scribe");

            SettingsHubDrawer.ApplyDefaultPreset(loaded);
            Check.Equal(true, loaded.showGrimoireMilestoneAlert, "Default preset restores showGrimoireMilestoneAlert = true");
            Check.Equal(true, loaded.showTacticalStatusAlerts, "Default preset restores showTacticalStatusAlerts = true");
        }
        finally
        {
            Current.ProgramState = prevProgramState;
            Settings.Instance = prevSettings;
            if (File.Exists(tempSettingsFile))
                File.Delete(tempSettingsFile);
        }
    }

    private static IEnumerable<Gizmo> FaultingUpstreamGizmoIterator(Gizmo draftBtn, Gizmo spellBtn)
    {
        yield return draftBtn;
        yield return spellBtn;
        int[] empty = Array.Empty<int>();
        _ = empty[2]; // Throws System.IndexOutOfRangeException: Index was outside the bounds of the array.
    }

    private static IEnumerable<InspectTabBase> FaultingUpstreamTabIterator(InspectTabBase healthTab, InspectTabBase bioTab)
    {
        yield return healthTab;
        yield return bioTab;
        int[] empty = Array.Empty<int>();
        _ = empty[1]; // Throws System.IndexOutOfRangeException
    }

    private sealed class CollapseTrackingPawn : Pawn
    {
        public bool FactionReleasedBeforeDestroy;
        public int SetFactionCalls;

        public override void SetFaction(Faction? newFaction, Pawn? recruiter = null)
        {
            SetFactionCalls++;
            if (!Destroyed && !Dead && newFaction == null)
                FactionReleasedBeforeDestroy = true;
            Set(this, "factionInt", newFaction!);
        }
    }

    private static void NecromancerUndeadCollapseFactionReleaseAndUpstreamGizmoTabSalvage(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);
        var (necro, necroMagic) = sb.MakeMage("rwom.necromancer");

        // 1. Upstream lazy GetGizmos IndexOutOfRangeException must salvage Draft/Abilities and leave __result safe for GizmoGridDrawer
        var draftGizmo = new Command_Action { defaultLabel = "Draft" };
        var raiseGizmo = new Command_Action { defaultLabel = "Raise Undead" };
        IEnumerable<Gizmo> gizmos = FaultingUpstreamGizmoIterator(draftGizmo, raiseGizmo);
        Pawn necroRef = necro;

        RuntimeLog.Clear();
        TorannMagicMod.Pawn_Gizmo_TogglePatch(ref gizmos, ref necroRef);
        RuntimeLog.Clear(); // Expected diagnostic error logged once; verify __result itself never throws on re-enumeration!

        var materialized = gizmos.ToList();
        Check.Equal(true, materialized.Contains(draftGizmo), "Draft button salvaged after upstream GetGizmos IndexOutOfRangeException");
        Check.Equal(true, materialized.Contains(raiseGizmo), "Ability button salvaged after upstream GetGizmos IndexOutOfRangeException");

        // 2. Upstream lazy GetInspectTabs IndexOutOfRangeException must salvage Health & Bio tabs
        var healthTab = (InspectTabBase)RuntimeHelpers.GetUninitializedObject(typeof(ITab_Pawn_Health));
        var bioTab = (InspectTabBase)RuntimeHelpers.GetUninitializedObject(typeof(ITab_Pawn_Character));
        IEnumerable<InspectTabBase> tabs = FaultingUpstreamTabIterator(healthTab, bioTab);

        RuntimeLog.Clear();
        TorannMagic.FleshDevelopment.FleshInspectTabsPatch.Postfix(necro, ref tabs);
        RuntimeLog.Clear();

        var tabList = tabs.ToList();
        Check.Equal(true, tabList.Contains(healthTab), "Health tab salvaged after upstream GetInspectTabs IndexOutOfRangeException");
        Check.Equal(true, tabList.Contains(bioTab), "Bio tab salvaged after upstream GetInspectTabs IndexOutOfRangeException");

        // 3. ReleaseAndDestroyUndead releases Faction BEFORE Destroy(Vanish) and reconciles Necromancer's supportedUndead & dismissUndeadSpell
        var undeadDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        undeadDef.defName = "TestCollapseUndead";
        undeadDef.destroyable = true;
        undeadDef.category = ThingCategory.Pawn;
        undeadDef.race = new RaceProperties { intelligence = Intelligence.Humanlike };
        Set(undeadDef.race, "fleshType", new FleshTypeDef { isOrganic = true });
        var undead = new CollapseTrackingPawn
        {
            def = undeadDef,
            kindDef = new PawnKindDef { race = undeadDef },
            thingIDNumber = 99777
        };
        undead.health = new Pawn_HealthTracker(undead);
        var playerFaction = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
        Set(undead, "factionInt", playerFaction);

        var dismissField = typeof(CompAbilityUserMagic).GetField("dismissUndeadSpell", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        necroMagic.supportedUndead = new List<Thing> { undead };
        dismissField.SetValue(necroMagic, true);

        var releaseMethod = typeof(TorannMagicMod).GetMethod("ReleaseAndDestroyUndead", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        var prevState = Current.ProgramState;
        try
        {
            Current.ProgramState = ProgramState.MapInitializing;
            releaseMethod.Invoke(null, new object?[] { undead, necroMagic });
        }
        finally
        {
            Current.ProgramState = prevState;
        }

        Check.Equal(1, undead.SetFactionCalls, "SetFaction(null) called exactly once during undead collapse");
        Check.Equal(true, undead.FactionReleasedBeforeDestroy, "Undead faction released BEFORE Destroy(Vanish) runs");
        Check.Equal(true, undead.Faction == null, "Undead faction cleared to null");
        Check.Equal(true, undead.Destroyed, "Undead pawn cleanly destroyed with DestroyMode.Vanish");
        Check.Equal(0, necroMagic.supportedUndead.Count, "Collapsed undead removed from necromancer supportedUndead");
        Check.Equal(false, (bool)dismissField.GetValue(necroMagic)!, "Dismiss Undead spell state reconciled immediately when last undead collapses");
    }

    private static void GrimoireAutoSwitchSummonMinionThirdSkillAndAtlasUndeadWealth(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);
        var oldRoot = Current.Root;
        var prevBeta = Settings.Instance.newProgressionBeta;
        var prevFeature = ClassProgressionFeature.Enabled;
        try
        {
            var hasAccessMethod = typeof(Window_TMGrimoire).GetMethod("HasClassicClassUpgradeAccess", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var getSkillsMethod = typeof(Window_TMGrimoire).GetMethod("GetMagicSkills", BindingFlags.Instance | BindingFlags.NonPublic, null,
                [typeof(MagicPower), typeof(TMAbilityDef), typeof(bool)], null)!;

            // Ancient Spirit (Spirit Rebirth) who absorbed TM_SummonMinion must retain direct upgrade access and see all 3 skills
            Settings.Instance.newProgressionBeta = true;
            ClassProgressionFeature.Enabled = true;
            using (var spiritFix = new SpiritRebirthStateTests.Fixture(f))
            {
                spiritFix.Begin();
                var spiritMinionPower = spiritFix.Magic.MagicData.MagicPowersS.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_SummonMinion));
                spiritMinionPower.learned = true;
                var spiritWindow = new Window_TMGrimoire(spiritFix.Original);
                typeof(Window_TMGrimoire).GetMethod("EnsureFilters", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(spiritWindow, null);
                Check.Equal(true, (bool)hasAccessMethod.Invoke(spiritWindow, [spiritMinionPower])!,
                    "Ancient Spirit retains full upgrade access on absorbed TM_SummonMinion");
                var spiritSkills = (List<MagicPowerSkill>)getSkillsMethod.Invoke(spiritWindow, [spiritMinionPower, TorannMagicDefOf.TM_SummonMinion, true])!;
                Check.Equal(3, spiritSkills.Count, "Ancient Spirit sees all 3 TM_SummonMinion skills (pwr, eff, ver)");
            }

            Settings.Instance.newProgressionBeta = false;
            ClassProgressionFeature.Enabled = false;

            var playerFaction = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true } };

            // --- Part 1: TM_SummonMinion 3-skill visibility (pwr, eff, ver) across Summoner, Spirit, and existing Classic cross-class saves ---
            var summoner = PawnWithComps(true, false);
            Set(summoner.pawn, "factionInt", playerFaction);
            summoner.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Summoner));
            var summonPower = summoner.magic.MagicData.MagicPowersS.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_SummonMinion));
            summonPower.learned = true;

            // Simulate SaveDietSerializer partial list (pwr=2, eff=1, ver omitted at 0) -> RestoreMissingRecords brings back ver
            var partialPwr = new MagicPowerSkill("TM_SummonMinion_pwr", "TM_SummonMinion_pwr_desc") { level = 2 };
            var partialEff = new MagicPowerSkill("TM_SummonMinion_eff", "TM_SummonMinion_eff_desc") { level = 1 };
            Set(summoner.magic.MagicData, "magicPowerSkill_SummonMinion", new List<MagicPowerSkill> { partialPwr, partialEff });
            summoner.magic.MagicData.RestoreMissingRecords();
            Check.Equal(3, summoner.magic.MagicData.MagicPowerSkill_SummonMinion.Count,
                "RestoreMissingRecords restores TM_SummonMinion_ver when only pwr and eff were non-zero in save");
            Check.NotNull(summoner.magic.MagicData.GetSkill_Versatility(TorannMagicDefOf.TM_SummonMinion),
                "GetSkill_Versatility resolves TM_SummonMinion_ver after partial skill list reload");

            var summonerWindow = new Window_TMGrimoire(summoner.pawn);
            typeof(Window_TMGrimoire).GetMethod("EnsureFilters", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(summonerWindow, null);
            Check.Equal(true, (bool)hasAccessMethod.Invoke(summonerWindow, [summonPower])!, "Summoner has full upgrade access on TM_SummonMinion");
            var summonerSkills = (List<MagicPowerSkill>)getSkillsMethod.Invoke(summonerWindow, [summonPower, TorannMagicDefOf.TM_SummonMinion, true])!;
            Check.Equal(3, summonerSkills.Count, "Summoner displays all 3 TM_SummonMinion skills (pwr, eff, ver)");

            // Classic non-Summoner mage with previously invested pwr=2 & eff=1 & ver=0 keeps all 3 rows visible
            var classicNecro = PawnWithComps(true, false);
            Set(classicNecro.pawn, "factionInt", playerFaction);
            classicNecro.pawn.story.traits.allTraits.Add(new Trait(TorannMagicDefOf.Necromancer));
            var necroMinionPower = classicNecro.magic.MagicData.MagicPowersS.Single(p => p.TMabilityDefs.Contains(TorannMagicDefOf.TM_SummonMinion));
            necroMinionPower.learned = true;
            classicNecro.magic.MagicData.MagicPowerSkill_SummonMinion.Single(s => s.label == "TM_SummonMinion_pwr").level = 2;
            classicNecro.magic.MagicData.MagicPowerSkill_SummonMinion.Single(s => s.label == "TM_SummonMinion_eff").level = 1;
            classicNecro.magic.MagicData.MagicPowerSkill_SummonMinion.Single(s => s.label == "TM_SummonMinion_ver").level = 0;

            var necroWindow = new Window_TMGrimoire(classicNecro.pawn);
            typeof(Window_TMGrimoire).GetMethod("EnsureFilters", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(necroWindow, null);
            bool necroDirect = (bool)hasAccessMethod.Invoke(necroWindow, [necroMinionPower])!;
            var necroSkills = (List<MagicPowerSkill>)getSkillsMethod.Invoke(necroWindow, [necroMinionPower, TorannMagicDefOf.TM_SummonMinion, necroDirect])!;
            Check.Equal(3, necroSkills.Count,
                "Classic cross-class mage with partial prior investment keeps all 3 TM_SummonMinion skill rows visible (including 0/3 duration)");

            // --- Part 2: Window_TMGrimoire auto-switches when selected pawn changes via hotkeys / selector ---
            var selectedObjects = new List<object> { summoner.pawn };
            var root = (Root_Play)RuntimeHelpers.GetUninitializedObject(typeof(Root_Play));
            var ui = (UIRoot_Play)RuntimeHelpers.GetUninitializedObject(typeof(UIRoot_Play));
            var mapUi = (MapInterface)RuntimeHelpers.GetUninitializedObject(typeof(MapInterface));
            var selector = (Selector)RuntimeHelpers.GetUninitializedObject(typeof(Selector));
            Set(selector, "selected", selectedObjects);
            root.uiRoot = ui;
            ui.mapUI = mapUi;
            mapUi.selector = selector;
            Set(typeof(Current), "rootInt", root);

            var liveGrimoire = new Window_TMGrimoire(summoner.pawn)
            {
                windowRect = new Rect(140f, 95f, 1180f, 760f)
            };
            liveGrimoire.FilterLearnedOnly = true;
            liveGrimoire.SpellSearchQuery = "Minion";
            Check.Same(summoner.pawn, liveGrimoire.CurrentPawn, "Grimoire initially bound to Summoner");

            // Player presses Next Colonist hotkey -> selection moves to classicNecro
            selectedObjects.Clear();
            selectedObjects.Add(classicNecro.pawn);
            Check.Equal(true, liveGrimoire.SyncWithSelectedPawnIfChanged(), "Grimoire detects selection change to another eligible mage");
            Check.Same(classicNecro.pawn, liveGrimoire.CurrentPawn, "Grimoire automatically switched to newly selected mage");
            Check.Equal(140f, liveGrimoire.windowRect.x, "In-place switch preserves dragged Grimoire windowRect");
            Check.Equal(true, liveGrimoire.FilterLearnedOnly, "In-place switch preserves Learned filter");
            Check.Equal("Minion", liveGrimoire.SpellSearchQuery, "In-place switch preserves search query");

            // Selecting an ineligible non-classed pawn or enemy does not close or corrupt the Grimoire
            var plainColonist = PawnWithComps(false, false);
            Set(plainColonist.pawn, "factionInt", playerFaction);
            selectedObjects.Clear();
            selectedObjects.Add(plainColonist.pawn);
            Check.Equal(false, liveGrimoire.SyncWithSelectedPawnIfChanged(), "Ineligible non-classed pawn does not hijack Grimoire");
            Check.Same(classicNecro.pawn, liveGrimoire.CurrentPawn, "Grimoire remains on last valid mage while stepping past plain colonist");

            // Pinning FollowSelectedPawn = false locks current pawn even when selecting Summoner again
            liveGrimoire.FollowSelectedPawn = false;
            selectedObjects.Clear();
            selectedObjects.Add(summoner.pawn);
            Check.Equal(false, liveGrimoire.SyncWithSelectedPawnIfChanged(), "Pinned Grimoire ignores selection change");
            Check.Same(classicNecro.pawn, liveGrimoire.CurrentPawn, "Pinned Grimoire stays on pinned pawn");

            // Unpinning and switching selection resumes auto-follow
            liveGrimoire.FollowSelectedPawn = true;
            selectedObjects.Clear();
            selectedObjects.Add(plainColonist.pawn);
            liveGrimoire.SyncWithSelectedPawnIfChanged();
            selectedObjects.Clear();
            selectedObjects.Add(summoner.pawn);
            Check.Equal(true, liveGrimoire.SyncWithSelectedPawnIfChanged(), "Unpinned Grimoire resumes auto-follow");
            Check.Same(summoner.pawn, liveGrimoire.CurrentPawn, "Grimoire switches back to Summoner");

            // --- Part 3: Colony Atlas MarketValue excludes Undead ($0) / summons / golems and soft-caps living colonists ---
            if (TorannMagicDefOf.TM_UndeadHD == null)
            {
                var ud = new HediffDef { defName = "TM_UndeadHD", label = "undead", hediffClass = typeof(HediffWithComps) };
                DefDatabase<HediffDef>.Add(ud);
                TorannMagicDefOf.TM_UndeadHD = ud;
            }
            var atlas = new TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas(sb.Game);
            sb.Game.components = new List<GameComponent> { atlas };
            // Reset GameComponent_ColonyAtlas static cache to see our fresh GameComponent
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedGame", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedCurrent", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedComponentIndex", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);

            // Simulate a late-game Colony Atlas with 300 Development Notes spent (previously +$3600 per pawn including undead!)
            var unlockedSet = (HashSet<string>)typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas)
                .GetField("unlockedNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(atlas)!;
            var levelsDict = (Dictionary<string, int>)typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas)
                .GetField("nodeLevels", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(atlas)!;
            foreach (var node in TorannMagic.ColonyAtlas.ColonyAtlasGraph.AllNodes.Take(45))
            {
                if (node.Id == TorannMagic.ColonyAtlas.ColonyAtlasGraph.OriginId) continue;
                unlockedSet.Add(node.Id);
                levelsDict[node.Id] = Math.Min(node.MaxLevel, 3);
            }
            Set(atlas, "totalNotesSpent", 300);
            Set(atlas, "cacheDirty", true);
            Check.Equal(300, atlas.TotalNotesSpent, "High-level Colony Atlas has 300 Development Notes spent");

            var wealthPart = new TorannMagic.ColonyAtlas.StatPart_ColonyAtlasWealth();

            // Undead pawn with $0 MarketValue (or even $1750 prior value + TM_UndeadHD) MUST get +$0 from Atlas!
            var undeadColonist = PawnWithComps(false, false);
            Set(undeadColonist.pawn, "factionInt", playerFaction);
            undeadColonist.pawn.health.hediffSet.hediffs.Add(HediffMaker.MakeHediff(TorannMagicDefOf.TM_UndeadHD, undeadColonist.pawn));

            float undeadValZero = 0f;
            wealthPart.TransformValue(StatRequest.For(undeadColonist.pawn), ref undeadValZero);
            Check.Equal(0f, undeadValZero, "Undead pawn at $0 stays $0 (never inflated to $3500 by Colony Atlas)");

            float undeadValNonZero = 1750f;
            wealthPart.TransformValue(StatRequest.For(undeadColonist.pawn), ref undeadValNonZero);
            Check.Equal(1750f, undeadValNonZero, "TM_UndeadHD pawn never receives Colony Atlas MarketValue bonus");
            Check.Equal(true, wealthPart.ExplanationPart(StatRequest.For(undeadColonist.pawn)) == null,
                "Undead pawn shows no Colony Atlas MarketValue explanation");

            // Living colonist receives bounded soft-capped Atlas MarketValue (<= $450, not $3500+)
            float livingBase = 1750f;
            float livingVal = livingBase;
            wealthPart.TransformValue(StatRequest.For(summoner.pawn), ref livingVal);
            float addedLiving = livingVal - livingBase;
            Check.Equal(true, addedLiving > 100f && addedLiving <= TorannMagic.ColonyAtlas.StatPart_ColonyAtlasWealth.MaxWealthPerColonist,
                $"Living colonist Atlas wealth bonus is bounded ({addedLiving:0.#} <= {TorannMagic.ColonyAtlas.StatPart_ColonyAtlasWealth.MaxWealthPerColonist})");
            Check.Equal(TorannMagic.ColonyAtlas.StatPart_ColonyAtlasWealth.MaxWealthPerColonist,
                TorannMagic.ColonyAtlas.StatPart_ColonyAtlasWealth.ComputeWealthOffset(2000),
                "Extreme 2000-note late-game Atlas caps strictly at MaxWealthPerColonist");
        }
        finally
        {
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedGame", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedCurrent", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            typeof(TorannMagic.ColonyAtlas.GameComponent_ColonyAtlas).GetField("cachedComponentIndex", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, -1);
            Set(typeof(Current), "rootInt", oldRoot);
            Settings.Instance.newProgressionBeta = prevBeta;
            ClassProgressionFeature.Enabled = prevFeature;
        }
    }

    private static void BeaconCombatShield80EmitterPerimeterFastPathAndInterception(RuntimeFixture f)
    {
        using var sb = new VfxSandbox(f);
        var oldRoot = Current.Root;
        var odysseyFlag = typeof(ModsConfig).GetField("odysseyActive", BindingFlags.Static | BindingFlags.NonPublic)!;
        bool oldOdyssey = (bool)odysseyFlag.GetValue(null)!;
        try
        {
            odysseyFlag.SetValue(null, true);

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(200, 1, 200) };
            map.cellIndices = new CellIndices(map);
            map.edificeGrid = new EdificeGrid(map);
            map.thingGrid = new ThingGrid(map);
            Set(sb.Game, "maps", new List<Map> { map });

            var combatField = new TorannMagic.Odyssey.MapComponent_MagicalCombat(map);
            var manaNet = new TorannMagic.Odyssey.MapComponent_ManaNetwork(map);
            map.components = new List<MapComponent> { combatField, manaNet };

            var playerFaction = new Faction { def = new FactionDef { defName = "PlayerColony", isPlayer = true } };
            var hostileFaction = new Faction { def = new FactionDef { defName = "Pirate", permanentEnemy = true } };

            int nextId = 81000;
            Building MakeNode(int x, int z)
            {
                var d = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                d.defName = "TM_BeaconPerfNode";
                d.size = new IntVec2(1, 1);
                var b = new Building { def = d, thingIDNumber = ++nextId };
                Set(b, "positionInt", new IntVec3(x, 0, z));
                Set(b, "mapIndexOrState", (sbyte)0);
                Set(b, "factionInt", playerFaction);
                Set(b, "comps", new List<ThingComp>());
                return b;
            }

            TComp AddComp<TComp, TProps>(Building b, Action<TProps>? configure = null)
                where TComp : ThingComp, new()
                where TProps : CompProperties, new()
            {
                var props = new TProps { compClass = typeof(TComp) };
                configure?.Invoke(props);
                var comp = new TComp { parent = b, props = props };
                b.AllComps.Add(comp);
                comp.Initialize(props);
                return comp;
            }

            // Spawn 1 Combat Shield Generator at (20, 20) + 80 connected Mana Beacons along a perimeter chain (step = 3 cells <= Range 5)
            var genBuilding = MakeNode(20, 20);
            var combatComp = AddComp<TorannMagic.Odyssey.CompMagicalCombat, TorannMagic.Odyssey.CompProperties_MagicalCombat>(genBuilding, p =>
            {
                p.hitPoints = 1000f;
                p.regenerationPerSecond = 25f;
                p.manaPerHitPoint = 0.01f;
                p.manaPerCellSecond = 0.0005f;
                p.regenerationDelayTicks = 600;
                p.rebootTicks = 1800;
            });
            var bufferComp = AddComp<TorannMagic.Odyssey.CompShieldManaBuffer, TorannMagic.Odyssey.CompProperties_ShieldManaBuffer>(genBuilding, p =>
            {
                p.manaCapacity = 100f;
                p.maxTransfer = 10f;
            });
            Set(bufferComp, "storedMana", 100f);
            var epComp = AddComp<TorannMagic.Odyssey.CompManaNetworkEndpoint, TorannMagic.Odyssey.CompProperties_ManaNetworkEndpoint>(genBuilding);
            epComp.PostSpawnSetup(false);
            combatComp.PostSpawnSetup(false);

            var beaconBuildings = new List<Building>(80);
            int bx = 20, bz = 20;
            for (int i = 0; i < 80; i++)
            {
                if (i < 20) bx += 2;
                else if (i < 40) bz += 2;
                else if (i < 60) bx -= 2;
                else bz -= 2;

                var bb = MakeNode(bx, bz);
                var beaconComp = AddComp<TorannMagic.Odyssey.CompManaBeacon, TorannMagic.Odyssey.CompProperties_ManaBeacon>(bb);
                AddComp<TorannMagic.Odyssey.CompCrystalGlow, TorannMagic.Odyssey.CompProperties_CrystalGlow>(bb);
                AddComp<TorannMagic.Odyssey.CompAnimatedBuildingLayer, TorannMagic.Odyssey.CompProperties_AnimatedBuildingLayer>(bb, p => p.texPath = "Buildings/ManaBeacon_Core");
                beaconComp.PostSpawnSetup(false);
                beaconBuildings.Add(bb);
            }

            var unconnectedBuilding = MakeNode(170, 170);

            sb.SetTicks(60);
            combatField.MapComponentTick();

            // Verify all 80 beacons emit active shield coverage and unconnected building does not
            for (int i = 0; i < beaconBuildings.Count; i++)
                Check.Equal(true, combatField.CanEmit(beaconBuildings[i]), $"Beacon #{i} emits active combat shield");
            Check.Equal(false, combatField.CanEmit(unconnectedBuilding), "Unconnected far building does not emit shield");

            // Setup Selector to verify O(1) ShouldDrawEmitter fast path when empty, unrelated selected, or network beacon selected
            var selectedObjects = new List<object>();
            var root = (Root_Play)RuntimeHelpers.GetUninitializedObject(typeof(Root_Play));
            var ui = (UIRoot_Play)RuntimeHelpers.GetUninitializedObject(typeof(UIRoot_Play));
            var mapUi = (MapInterface)RuntimeHelpers.GetUninitializedObject(typeof(MapInterface));
            var selector = (Selector)RuntimeHelpers.GetUninitializedObject(typeof(Selector));
            Set(selector, "selected", selectedObjects);
            root.uiRoot = ui;
            ui.mapUI = mapUi;
            mapUi.selector = selector;
            Set(typeof(Current), "rootInt", root);

            Check.Equal(false, combatField.ShouldDrawEmitter(beaconBuildings[40]), "ShouldDrawEmitter is false when nothing selected");
            selectedObjects.Add(unconnectedBuilding);
            Check.Equal(false, combatField.ShouldDrawEmitter(beaconBuildings[40]), "ShouldDrawEmitter is false when unrelated building selected");
            selectedObjects.Clear();
            selectedObjects.Add(beaconBuildings[10]);
            Check.Equal(true, combatField.ShouldDrawEmitter(beaconBuildings[40]), "ShouldDrawEmitter is true across connected network when one beacon selected");

            // Verify AABB-culled Inside & Entry ray-circle interception accuracy
            Check.Equal(true, combatField.Covers(new Vector3(60.5f, 0f, 40.5f)), "Point near east beacon perimeter is covered");
            Check.Equal(false, combatField.Covers(new Vector3(150.5f, 0f, 150.5f)), "Point outside 80-beacon AABB is not covered");

            var raiderDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            raiderDef.defName = "HostileShooter";
            var raider = new Building { def = raiderDef, thingIDNumber = ++nextId };
            Set(raider, "factionInt", hostileFaction);
            Set(playerFaction, "relations", new List<FactionRelation>
            {
                new FactionRelation { other = hostileFaction, kind = FactionRelationKind.Hostile }
            });
            Set(hostileFaction, "relations", new List<FactionRelation>
            {
                new FactionRelation { other = playerFaction, kind = FactionRelationKind.Hostile }
            });

            Check.Equal(false,
                combatField.TryInterceptIncomingSegment(raider, new Vector3(160f, 0f, 160f), new Vector3(160f, 0f, 160f), new Vector3(150f, 0f, 150f), 5f, "far_miss", out _, out _),
                "Shot outside 80-beacon AABB is fast-rejected");
            Check.Equal(true,
                combatField.TryInterceptIncomingSegment(raider, new Vector3(80f, 0f, 40.5f), new Vector3(80f, 0f, 40.5f), new Vector3(59f, 0f, 40.5f), 5f, "east_hit", out var crossing, out var interceptor),
                "Hostile shot crossing east 80-beacon perimeter is intercepted");
            Check.Same(genBuilding, interceptor, "Main shield generator absorbs intercepted perimeter shot");
            Check.Equal(true, crossing.x > 60f && crossing.x <= 66f, "Crossing point sits cleanly on outer 5-cell beacon radius");
        }
        finally
        {
            Set(typeof(Current), "rootInt", oldRoot);
            odysseyFlag.SetValue(null, oldOdyssey);
        }
    }

    private static void WaylithGpuShaderThreeTierSettingAssetsAndParity(RuntimeFixture f)
    {
        // 1. Validate TM_WaylithShaders.xml & all referenced GLSL 450 shader files
        string shaderXmlPath = Path.Combine(f.Repository, "v1.7", "Defs", "ShaderDefs", "TM_WaylithShaders.xml");
        Check.Equal(true, File.Exists(shaderXmlPath), "TM_WaylithShaders.xml exists in v1.7/Defs/ShaderDefs");
        XDocument doc = XDocument.Load(shaderXmlPath);
        var seenShaders = new HashSet<string>(StringComparer.Ordinal);

        foreach (XElement sd in doc.Root!.Elements("ShaderDef"))
        {
            string defName = sd.Element("defName")!.Value;
            Check.Equal(true, seenShaders.Add(defName), "Unique ShaderDef: " + defName);

            XElement prog = sd.Element("shaderProgram")!;
            string vertName = prog.Element("vertexShaderFileName")!.Value;
            string fragName = prog.Element("fragmentShaderFileName")!.Value;

            string vertPath = Path.Combine(f.Repository, "v1.7", "Shaders", vertName);
            string fragPath = Path.Combine(f.Repository, "v1.7", "Shaders", fragName);
            Check.Equal(true, File.Exists(vertPath), $"Vertex shader exists: {vertName}");
            Check.Equal(true, File.Exists(fragPath), $"Fragment shader exists: {fragName}");
            Check.Equal(true, File.ReadAllText(vertPath).TrimStart().StartsWith("#version 450", StringComparison.Ordinal), $"{vertName} declares #version 450");
            Check.Equal(true, File.ReadAllText(fragPath).TrimStart().StartsWith("#version 450", StringComparison.Ordinal), $"{fragName} declares #version 450");
        }
        Check.Equal(10, seenShaders.Count, "All 10 Waylith GPU ShaderDefs are registered");

        // 2. Validate pre-baked 1024x1024 Navier-Stokes fluid & vorticity PNG atlases
        foreach (string atlasName in new[] { "TM_FluidJetsAtlas.png", "TM_VortexPlumeAtlas.png" })
        {
            string atlasPath = Path.Combine(f.Repository, "v1.7", "Textures", "Vfx", "Atlases", atlasName);
            Check.Equal(true, File.Exists(atlasPath), $"Navier-Stokes atlas exists: {atlasName}");
            byte[] header = new byte[24];
            using (var fs = File.OpenRead(atlasPath))
            {
                Check.Equal(24, fs.Read(header, 0, 24), $"{atlasName} has full PNG IHDR header");
            }
            Check.Equal((byte)0x89, header[0], $"{atlasName} PNG magic byte");
            int pngW = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            int pngH = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            Check.Equal(1024, pngW, $"{atlasName} width is 1024 (8x128)");
            Check.Equal(1024, pngH, $"{atlasName} height is 1024 (8x128)");
        }

        // 3. Validate 3-tier VfxQualityTier setting behavior & Scribe round-trip persistence
        var prevSettings = Settings.Instance;
        string tempFile = Path.Combine(Path.GetTempPath(), "rwom_vfxtier_" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            var fresh = new Settings();
            Settings.Instance = fresh;
            Check.Equal(VfxQualityTier.Ultra, Settings.EffectiveVfxQualityTier(), "Default VFX quality tier is Ultra");
            Check.Equal(true, TM_WaylithShaderEngine.UseGpuShaders, "Ultra tier enables GPU shaders");
            Check.Equal(2.0f, TM_WaylithShaderEngine.TierShaderValue, "Ultra tier passes 2.0 to GLSL");

            fresh.vfxQualityTier = VfxQualityTier.Enhanced;
            Check.Equal(true, TM_WaylithShaderEngine.UseGpuShaders, "Enhanced tier enables GPU shaders");
            Check.Equal(1.0f, TM_WaylithShaderEngine.TierShaderValue, "Enhanced tier passes 1.0 to GLSL");

            fresh.vfxQualityTier = VfxQualityTier.Classic;
            Check.Equal(false, TM_WaylithShaderEngine.UseGpuShaders, "Classic tier bypasses GPU shaders for classic sprites");

            fresh.vfxQualityTier = VfxQualityTier.Enhanced;
            Scribe.saver.InitSaving(tempFile, "vfxTierSave");
            fresh.ExposeData();
            Scribe.saver.FinalizeSaving();

            var loaded = new Settings();
            Scribe.loader.InitLoading(tempFile);
            loaded.ExposeData();
            Scribe.loader.FinalizeLoading();
            Check.Equal(VfxQualityTier.Enhanced, loaded.vfxQualityTier, "vfxQualityTier round-trips through Scribe");

            SettingsHubDrawer.ApplyDefaultPreset(loaded);
            Check.Equal(VfxQualityTier.Ultra, loaded.vfxQualityTier, "Default preset restores Ultra VFX tier");
        }
        finally
        {
            Settings.Instance = prevSettings;
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }

        // 4. Validate 8-language localization parity for TM_VfxQualityTier.xml (including First-Start VFX Choice Dialog keys!)
        string[] langs = { "English", "Russian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Ukrainian" };
        string[] requiredKeys =
        {
            "TM_VfxQualityTier", "TM_VfxQualityTierDesc",
            "TM_VfxQualityTier_Classic", "TM_VfxQualityTier_Enhanced", "TM_VfxQualityTier_Ultra",
            "TM_VfxStartup_Title", "TM_VfxStartup_Intro", "TM_VfxStartup_Recommended",
            "TM_VfxStartup_UltraDesc", "TM_VfxStartup_EnhancedDesc", "TM_VfxStartup_ClassicDesc",
            "TM_VfxStartup_WhereToChange", "TM_VfxStartup_OpenSettings", "TM_VfxStartup_SelectBtn"
        };
        foreach (string lang in langs)
        {
            string xmlPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_VfxQualityTier.xml");
            Check.Equal(true, File.Exists(xmlPath), $"TM_VfxQualityTier.xml exists for {lang}");
            var keys = XDocument.Load(xmlPath).Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string rk in requiredKeys)
            {
                Check.Equal(true, keys.TryGetValue(rk, out string? val) && !string.IsNullOrWhiteSpace(val), $"{lang} defines non-empty {rk}");
            }
        }

        // 4b. Validate First-Start VFX Quality Choice Scribe migration (existing player updating without <vfxQualityStartupChoiceDone> sees prompt once, then persists Done=true)
        string vfxChoiceXml = Path.Combine(f.WorkingDirectory, "vfx_startup_choice_migration.xml");
        File.WriteAllText(vfxChoiceXml, "<SettingsTest><vfxQualityTier>Ultra</vfxQualityTier></SettingsTest>");
        var migratedSettings = new Settings { vfxQualityStartupChoiceDone = true };
        try
        {
            Scribe.loader.InitLoading(vfxChoiceXml);
            migratedSettings.ExposeData();
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }
        Check.Equal(false, migratedSettings.vfxQualityStartupChoiceDone,
            "Existing player upgrading from older config without <vfxQualityStartupChoiceDone> gets first-start VFX choice prompt");

        VfxQualityStartupChoiceWindow.CommitChoice(migratedSettings, VfxQualityTier.Enhanced);
        Check.Equal(VfxQualityTier.Enhanced, migratedSettings.vfxQualityTier, "CommitChoice updates vfxQualityTier");
        Check.Equal(true, migratedSettings.vfxQualityStartupChoiceDone, "CommitChoice marks vfxQualityStartupChoiceDone = true");

        try
        {
            Scribe.saver.InitSaving(vfxChoiceXml, "SettingsTest");
            migratedSettings.ExposeData();
            Scribe.saver.FinalizeSaving();
        }
        finally { Scribe.ForceStop(); }

        var reloadedChoiceSettings = new Settings();
        try
        {
            Scribe.loader.InitLoading(vfxChoiceXml);
            reloadedChoiceSettings.ExposeData();
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }
        Check.Equal(true, reloadedChoiceSettings.vfxQualityStartupChoiceDone, "Saved vfxQualityStartupChoiceDone = true persists across launches");
        Check.Equal(VfxQualityTier.Enhanced, reloadedChoiceSettings.vfxQualityTier, "Saved chosen VfxQualityTier persists across launches");

        // 5. Validate bespoke per-spell GPU impact signatures: Shadow Bolt vs Shadow Step vs Soul Bond vs Raise Undead vs Heal vs Fireball
        static TMAbilityDef StubAbility(string name, string? desc = null, AbilityUser.VerbProperties_Ability? verb = null)
        {
            var d = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            d.defName = name;
            d.description = desc;
            d.MainVerb = verb;
            return d;
        }

        var shadowPal = new TM_VisualPalette(TM_VisualSchool.Shadow, new Color(0.55f, 0.22f, 0.90f), new Color(0.85f, 0.45f, 1.0f), null, null);
        var sbSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_ShadowBolt"), null, shadowPal, isProjectileHit: true);
        var stepSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_ShadowStep"), null, shadowPal, isProjectileHit: false);
        var bondSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_SoulBond"), null, shadowPal, isProjectileHit: false);
        var raiseSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_RaiseUndead"), null, shadowPal, isProjectileHit: false);

        Check.Equal(TM_GpuImpactMode.DirectionalBolt, sbSig.Mode, "Shadow Bolt uses DirectionalBolt cleave impact");
        Check.Equal(TM_GpuImpactMode.DimensionalRift, stepSig.Mode, "Shadow Step uses DimensionalRift vertical tear");
        Check.Equal(TM_GpuImpactMode.SoulBindingHalo, bondSig.Mode, "Soul Bond uses SoulBindingHalo concentric soul rings");
        Check.Equal(TM_GpuImpactMode.NecroCryptAwaken, raiseSig.Mode, "Raise Undead uses NecroCryptAwaken pentagram & rising soul wisps");
        Check.Equal(true, sbSig.EmitBallisticEjecta && !stepSig.EmitBallisticEjecta && !bondSig.EmitBallisticEjecta && !raiseSig.EmitBallisticEjecta,
            "Only Shadow Bolt emits ballistic sparks; Step, Soul Bond, and Raise Undead suppress grenade-like debris");

        // 6. Validate Autocast description-promised custom power repair & Kure *B rank-0 family matching
        var ascStance = StubAbility(
            "TM_AscendedStanceB",
            "Focuses chi. (Autocast checks for nearby allied pawns while the caster is undrafted.)",
            new AbilityUser.VerbProperties_Ability { isViolent = false });
        var nullInherited = new TorannMagic.TMDefs.TM_Autocast { type = TorannMagic.TMDefs.AutocastType.Null, drafted = false, undrafted = false };
        var repairedAc = TorannMagic.TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(ascStance, nullInherited, mightUser: true);
        Check.Equal(true, TorannMagic.AutoCast.AutocastPolicy.HasPlayerToggle(ascStance, repairedAc),
            "Skill whose description explicitly promises Autocast repairs inherited Null XML config to offer player toggle");

        var silentCustom = StubAbility(
            "TM_DistortSpirit_II",
            "Shatters nearby spirit focus.",
            new AbilityUser.VerbProperties_Ability { isViolent = true });
        var preservedNull = TorannMagic.TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(silentCustom, nullInherited, mightUser: false);
        Check.Equal(false, TorannMagic.AutoCast.AutocastPolicy.HasPlayerToggle(silentCustom, preservedNull),
            "Skill without autocast promise in description preserves explicit XML Null policy");

        var baseNoB = StubAbility("TM_MedigelW", null, new AbilityUser.VerbProperties_Ability());
        var rank0WithB = StubAbility("TM_MedigelWB", null, new AbilityUser.VerbProperties_Ability { abilityDef = baseNoB });
        var rank1 = StubAbility("TM_MedigelW_I", null, new AbilityUser.VerbProperties_Ability());
        var familyList = new List<AbilityUser.AbilityDef> { rank0WithB, rank1 };
        Check.Equal(true, TorannMagic.TMDefs.TM_AutocastDefaults.MatchesPowerFamily(familyList, rank0WithB, baseNoB),
            "Kure *B / *WB rank-0 def matches runtime base ability defName for gizmo [AUTO] toggle");
        Check.Equal(true, TorannMagic.TMDefs.TM_AutocastDefaults.SameRuntimeRankAbility(rank0WithB, baseNoB),
            "Kure *B / *WB rank-0 def matches runtime PawnAbility in ResolveAutoCast");

        // 7. Validate Lightning Bolt ("Удар молнии"), Thunderbolt ("Молния"), Wave of Fear ("Волна страха"), and Fertile Rain ("Плодородный дождь") bespoke GPU modes
        var litPal = new TM_VisualPalette(TM_VisualSchool.Lightning, new Color(0.4f, 0.75f, 1f), new Color(0.85f, 0.96f, 1f), null, null);
        var natPal = new TM_VisualPalette(TM_VisualSchool.Nature, new Color(0.2f, 0.8f, 0.5f), new Color(0.6f, 1f, 0.5f), null, null);

        var litBoltSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_LightningBolt"), null, litPal, isProjectileHit: true);
        var thunderSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_Thunderbolt"), null, litPal, isProjectileHit: true);
        var fearSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_WaveOfFear"), null, shadowPal, isProjectileHit: false);
        var rainSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_WeatherFertileRain"), null, natPal, isProjectileHit: false);

        Check.Equal(TM_GpuImpactMode.HighVoltageLichtenberg, litBoltSig.Mode, "TM_LightningBolt uses HighVoltageLichtenberg radial ground spiderweb");
        Check.Equal(TM_GpuImpactMode.HighVoltageLichtenberg, thunderSig.Mode, "TM_Thunderbolt uses HighVoltageLichtenberg radial ground spiderweb");
        Check.Equal(TM_GpuImpactMode.AbyssalFearShockwave, fearSig.Mode, "TM_WaveOfFear uses AbyssalFearShockwave nightmare wraith shockwave");
        Check.Equal(TM_GpuImpactMode.VerdantRainCanopy, rainSig.Mode, "TM_WeatherFertileRain uses VerdantRainCanopy falling rain & ripples");

        var laserDef = (AbilityUser.ProjectileDef_AbilityLaser)RuntimeHelpers.GetUninitializedObject(typeof(AbilityUser.ProjectileDef_AbilityLaser));
        laserDef.defName = "Laser_LightningBolt";
        laserDef.thingClass = typeof(AbilityUser.Projectile_AbilityLaser);
        laserDef.graphicData = new GraphicData { texPath = "Spells/LightningBolt" };
        Check.Equal(true, TM_GpuSkillVfxDirector.IsLaserBeamProjectile(laserDef), "Laser_LightningBolt recognized as laser beam projectile");
        Check.Equal(false, TM_GpuSkillVfxDirector.IsVisibleTravelingProjectile(laserDef), "Laser_LightningBolt is never misclassified as a slow flying bullet");

        // 8. Validate TM_SustainerUtility never calls Maintain() on an Ended sustainer (prevents 'Tried to maintain ended sustainer: OrbitalBeam')
        var endedSustainer = (Verse.Sound.Sustainer)RuntimeHelpers.GetUninitializedObject(typeof(Verse.Sound.Sustainer));
        typeof(Verse.Sound.Sustainer).GetField("endRealTime", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(endedSustainer, 1.0f);
        Check.Equal(true, endedSustainer.Ended, "Stub sustainer marked Ended");
        Verse.Sound.Sustainer? susRef = endedSustainer;
        TorannMagic.Utils.TM_SustainerUtility.MaintainOrEnd(ref susRef, 1f, shouldEnd: false);
        Check.Equal(true, susRef == null, "TM_SustainerUtility clears ended sustainer reference without logging Maintain() error");

        // 9. Validate orphaned MentalState_SocialFighting (otherPawn == null) recovers cleanly even when Current.Game has null questManager
        Game? prevGameForSf = Current.Game;
        try
        {
            Current.Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game)); // questManager == null ordering stress
            var orphanPawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
            orphanPawn.mindState = (Verse.AI.Pawn_MindState)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.Pawn_MindState));
            var handler = (Verse.AI.MentalStateHandler)RuntimeHelpers.GetUninitializedObject(typeof(Verse.AI.MentalStateHandler));
            typeof(Verse.AI.MentalStateHandler).GetField("pawn", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(handler, orphanPawn);
            orphanPawn.mindState.mentalStateHandler = handler;

            var brokenSf = new Verse.AI.MentalState_SocialFighting { pawn = orphanPawn, otherPawn = null };
            typeof(Verse.AI.MentalStateHandler).GetField("curStateInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(handler, brokenSf);

            var tickPrefix = typeof(TorannMagicMod.MentalState_SocialFighting_TickNullPartner_Patch)
                .GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)!;
            bool runOriginalTick = (bool)tickPrefix.Invoke(null, new object[] { brokenSf })!;
            Check.Equal(false, runOriginalTick, "Orphaned MentalState_SocialFighting skips vanilla ShouldStop NRE");
            Check.Equal(true, handler.CurState == null, "Orphaned MentalState_SocialFighting clears broken mental state immediately");
        }
        finally
        {
            Current.Game = prevGameForSf;
        }

        // 10. Validate all 6 shader audit groups: Aurora/Weather Fronts, Stealth/Mirage Shroud, Chi/Alchemy Mandala, and Explosion.StartExplosion hook
        var arcPal = new TM_VisualPalette(TM_VisualSchool.Arcane, new Color(0.6f, 0.4f, 1f), new Color(0.85f, 0.75f, 1f), null, null);
        var auroraSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_WeatherAurora"), null, natPal, isProjectileHit: false);
        var warmSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_WeatherWarmFront"), null, natPal, isProjectileHit: false);
        var invisSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_Invisibility"), null, arcPal, isProjectileHit: false);
        var shroudSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_Shroud"), null, shadowPal, isProjectileHit: false);
        var chiSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_ChiBurst"), null, arcPal, isProjectileHit: false);
        var transSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_Transmutate"), null, arcPal, isProjectileHit: false);
        var smokeSig = TM_GpuSkillVfxDirector.ResolveSpellSignature(StubAbility("TM_SmokeCloud"), null, shadowPal, isProjectileHit: false);

        Check.Equal(TM_GpuImpactMode.AuroraSkyCurtain, auroraSig.Mode, "TM_WeatherAurora uses AuroraSkyCurtain (+twist vertical draperies)");
        Check.Equal(true, auroraSig.Twist > 0f, "Aurora uses positive twist for vertical sky curtains");
        Check.Equal(TM_GpuImpactMode.AuroraSkyCurtain, warmSig.Mode, "TM_WeatherWarmFront uses AuroraSkyCurtain (-twist synoptic wind streamlines)");
        Check.Equal(true, warmSig.Twist < 0f, "Warm Front uses negative twist for wind-front streamlines");
        Check.Equal(TM_GpuImpactMode.PhantomMirageShroud, invisSig.Mode, "TM_Invisibility uses PhantomMirageShroud cloak dissolve");
        Check.Equal(TM_GpuImpactMode.PhantomMirageShroud, shroudSig.Mode, "TM_Shroud uses PhantomMirageShroud cloak dissolve");
        Check.Equal(TM_GpuImpactMode.AlchemicalChiMandala, chiSig.Mode, "TM_ChiBurst uses AlchemicalChiMandala sacred meridian geometry");
        Check.Equal(TM_GpuImpactMode.AlchemicalChiMandala, transSig.Mode, "TM_Transmutate uses AlchemicalChiMandala sacred alchemy geometry");
        Check.Equal(true, smokeSig.Mode != TM_GpuImpactMode.ExplosivePlume, "TM_SmokeCloud never falls through to fiery ExplosivePlume");

        var startExpMethod = typeof(Explosion).GetMethod(nameof(Explosion.StartExplosion), BindingFlags.Instance | BindingFlags.Public);
        Check.NotNull(startExpMethod, "Verse.Explosion.StartExplosion target method exists in RimWorld 1.7 Assembly-CSharp");

        // 11. Gunslinger & custom fighter-only hediffCost skills must classify as Martial and avoid magic mandalas / sky pillars.
        Check.Equal(true, TM_SchoolVisualProfile.TryClassifyDisciplineSchool("TM_Gunslinger", out var gsSchool) && gsSchool == TM_VisualSchool.Martial,
            "TM_Gunslinger classifies as Martial discipline");

        string[] gsNames =
        {
            "TM_QuickReload", "TM_TacticalDive", "TM_GasGrenade", "TM_FullMetalJacket",
            "TM_Volley", "TM_Bulletstorm", "TM_BlastingZone", "TM_CoverFire",
            "TM_Nanoseeker", "TM_Gunflame", "TM_Breakstep", "TM_Breachfire"
        };
        var martialPal = new TM_VisualPalette(TM_VisualSchool.Martial, new Color(0.94f, 0.76f, 0.42f), new Color(0.84f, 0.42f, 0.20f), null, null);
        foreach (string gn in gsNames)
        {
            var ab = StubAbility(gn);
            ab.staminaCost = 0f;
            ab.manaCost = 0f;
            ab.bloodCost = 0f;
            Check.Equal(TM_VisualSchool.Martial, TM_SchoolVisualProfile.ClassifySchool(null, ab),
                $"{gn} classifies as Martial even with staminaCost=0 (hediffCost skill)");
            var sig = TM_GpuSkillVfxDirector.ResolveSpellSignature(ab, null, martialPal, isProjectileHit: false);
            Check.Equal(true, sig.Mode != TM_GpuImpactMode.AlchemicalChiMandala && sig.Mode != TM_GpuImpactMode.RadiantLotusBloom,
                $"{gn} never falls back to magic mandala or radiant lotus VFX (mode={sig.Mode})");
        }

        // Verify arbitrary custom fighter-only class skill using requiredHediff classifies as Martial
        var prevCustomClasses = TM_ClassUtility.CustomClasses;
        try
        {
            var fakeHediff = new HediffDef { defName = "TM_TestFighterAmmoHD" };
            var fakeTrait = new TraitDef { defName = "TM_TestCustomShooter" };
            var fakeSkill = StubAbility("TM_TestCustomShellBlast");
            fakeSkill.requiredHediff = fakeHediff;
            fakeSkill.staminaCost = 0f;
            fakeSkill.manaCost = 0f;
            TM_ClassUtility.CustomClasses = new List<TorannMagic.TMDefs.TM_CustomClass>
            {
                new TorannMagic.TMDefs.TM_CustomClass
                {
                    classTrait = fakeTrait,
                    classHediff = fakeHediff,
                    isFighter = true,
                    isMage = false,
                    classFighterAbilities = new List<TMAbilityDef> { fakeSkill }
                }
            };
            Check.Equal(true, TM_SchoolVisualProfile.IsCustomFighterAbility(fakeSkill), "Custom fighter-only skill detected via TM_ClassUtility.CustomClasses");
            Check.Equal(TM_VisualSchool.Martial, TM_SchoolVisualProfile.ClassifySchool(null, fakeSkill), "Arbitrary custom fighter hediffCost skill classifies as Martial");
            Check.Equal(true, TM_SchoolVisualProfile.IsCustomFighterTrait(fakeTrait.defName), "Custom fighter-only trait detected for pawn classification");
        }
        finally
        {
            TM_ClassUtility.CustomClasses = prevCustomClasses;
        }
    }
}
