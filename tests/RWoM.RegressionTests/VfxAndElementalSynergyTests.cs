using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.Hud;
using TorannMagic.ModOptions;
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
            Set(Game.tickManager, "ticksGameInt", 1000);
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
}
