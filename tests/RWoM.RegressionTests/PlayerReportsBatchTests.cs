using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.ClassProgression;
using TorannMagic.Ideology;
using TorannMagic.Thoughts;
using Verse;
using Verse.AI;

namespace RWoM.RegressionTests;

// Player reports batch: Leyline mana-heart Arcane Weakness purge, Super Soldier
// specialty weapon indicator + modded weapon detection, Witchfinder / Drillmaster
// officiant roles for the Witch Hunters / Martial Creed memes, warrior opinion
// precepts, themed faction ideologies and the readable Brightmage light bar.
internal static class PlayerReportsBatchTests
{
    private static readonly string[] Languages = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian"];

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("PlayerReports.LeylineHeartPurgesArcaneWeaknessSeparately", LeylineHeartPurgesArcaneWeaknessSeparately);
        yield return new("PlayerReports.SuperSoldierModdedWeaponDetectionAndIndicator", SuperSoldierModdedWeaponDetectionAndIndicator);
        yield return new("PlayerReports.WitchHunterAndMartialCreedOfficiantRolesRitualsAndFactions", WitchHunterAndMartialCreedOfficiantRolesRitualsAndFactions);
        yield return new("PlayerReports.BrightmageLightTooltipPotencyAndCosts", BrightmageLightTooltipPotencyAndCosts);
        yield return new("PlayerReports.FlyingSummonJobTrackerTickIntervalGuard", FlyingSummonJobTrackerTickIntervalGuard);
        yield return new("PlayerReports.VoidseekerArcanePathwayInspiration", VoidseekerArcanePathwayInspiration);
        yield return new("PlayerReports.EightLanguageParity", EightLanguageParity);
    }

    private static T Uninit<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static XElement DefNamed(XDocument doc, string type, string defName)
        => doc.Root!.Elements(type).First(e => e.Element("defName")?.Value == defName);

    private static void LeylineHeartPurgesArcaneWeaknessSeparately(RuntimeFixture f)
    {
        var doc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/HediffDefs/Hediffs_MagicalImplants.xml"));
        XElement Props(string def) => DefNamed(doc, "HediffDef", def).Element("comps")!.Elements("li")
            .First(li => li.Attribute("Class")?.Value == "TorannMagic.Implants.HediffCompProperties_ArcaneImplant");
        var heart = Props("TM_LeylineHeartHD");
        Check.Equal("12.0", heart.Element("arcaneWeaknessClearPerDay")?.Value, "Leyline mana-heart purges 12 Arcane Weakness/day (natural decay is 12/day)");
        Check.Equal(null, Props("TM_AlchemicalLiverHD").Element("arcaneWeaknessClearPerDay"), "Alchemical liver only clears Mana Sickness");

        var field = typeof(TorannMagic.Implants.HediffCompProperties_ArcaneImplant).GetField("arcaneWeaknessClearPerDay");
        Check.NotNull(field, "HediffCompProperties_ArcaneImplant exposes arcaneWeaknessClearPerDay");

        // Mana Sickness clearing must no longer double as (negligible) Arcane Weakness clearing.
        string src = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Implants/HediffComp_ArcaneImplant.cs"));
        int sick = src.IndexOf("pr.manaSicknessClearPerDay * mult", StringComparison.Ordinal);
        int weak = src.IndexOf("pr.arcaneWeaknessClearPerDay * mult", StringComparison.Ordinal);
        Check.Equal(true, sick > 0 && weak > sick, "Separate purge steps for Mana Sickness and Arcane Weakness");
        string sickBlock = src.Substring(sick, weak - sick);
        Check.Equal(false, sickBlock.Contains("TM_ArcaneWeakness"), "Mana Sickness step no longer reduces Arcane Weakness");
    }

    private static ThingDef Gun(string defName, string label)
    {
        var def = Uninit<ThingDef>();
        def.defName = defName;
        def.label = label;
        def.category = ThingCategory.Item;
        def.equipmentType = EquipmentType.Primary;
        typeof(ThingDef).GetField("verbs", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .SetValue(def, new List<VerbProperties> { new VerbProperties { verbClass = typeof(Verb_Shoot) } });
        return def;
    }

    private static void SuperSoldierModdedWeaponDetectionAndIndicator(RuntimeFixture f)
    {
        var rows = new (string defName, string label, string? school)[]
        {
            ("Gun_AK47", "assault rifle", "TM_RifleSpec"),
            ("Gun_M249", "light machine gun", "TM_RifleSpec"),
            ("Gun_Glock", "pistol", "TM_PistolSpec"),
            ("Gun_Uzi", "machine pistol", "TM_PistolSpec"),
            ("Gun_Spas12", "combat shotgun", "TM_ShotgunSpec"),
            ("Gun_Dragunov", "sniper rifle", null),
            ("Gun_Vintorez", "снайперская винтовка", null),
            ("Gun_PP19", "пистолет-пулемёт", "TM_PistolSpec"),
            ("Gun_SVT40", "самозарядная винтовка", "TM_RifleSpec"),
            ("Gun_Assault", "assault rifle", "TM_RifleSpec"),
            ("Gun_Autopistol", null!, "TM_PistolSpec"),
        };
        foreach (var (defName, label, school) in rows)
        {
            var def = Gun(defName, label);
            foreach (string s in new[] { "TM_PistolSpec", "TM_RifleSpec", "TM_ShotgunSpec" })
                Check.Equal(s == school, SuperSoldierWeapons.Matches(def, s), $"{defName} ({label}) matches {s}");
        }

        Type indicator = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierWeaponIndicator", true)!;
        Check.Equal(" \u2605", (string)indicator.GetField("ActiveMarker", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(null)!,
            "Active specialty weapons get a star marker on their label");
        Type labelPatch = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierWeaponLabelPatch")!;
        Type inspectPatch = typeof(CompClassProgression).Assembly.GetType("TorannMagic.ClassProgression.SuperSoldierWeaponInspectPatch")!;
        Check.NotNull(labelPatch, "Label patch exists");
        Check.NotNull(inspectPatch, "Inspect patch exists");
        var labelAttr = labelPatch.GetCustomAttributesData()
            .FirstOrDefault(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch");
        Check.NotNull(labelAttr, "Label patch carries HarmonyPatch attribute");
        Check.Equal(typeof(ThingWithComps), (Type?)labelAttr!.ConstructorArguments[0].Value, "Label patch targets ThingWithComps.LabelNoCount");
        string harmonySrc = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/HarmonyPatches.cs"));
        Check.Equal(true, harmonySrc.Contains("SuperSoldierWeaponLabelPatch"), "Classic allowlist retains SuperSoldierWeaponLabelPatch");
        Check.Equal(true, harmonySrc.Contains("SuperSoldierWeaponInspectPatch"), "Classic allowlist retains SuperSoldierWeaponInspectPatch");
    }

    private static void WitchHunterAndMartialCreedOfficiantRolesRitualsAndFactions(RuntimeFixture f)
    {
        string ideo = Path.Combine(f.Repository, "v1.7/Defs/Ideology");
        var roles = XDocument.Load(Path.Combine(ideo, "Roles/TM_Precepts_Role_Officiants.xml"));
        foreach (var (role, meme, abilities) in new[]
        {
            ("TM_IdeoRole_Witchfinder", "TM_WitchHunters", new[] { "TM_Witchfinder_Brand", "TM_Witchfinder_Ward" }),
            ("TM_IdeoRole_Drillmaster", "TM_MartialCreed", new[] { "TM_Drillmaster_Rally", "TM_Drillmaster_Discipline" }),
        })
        {
            var def = DefNamed(roles, "PreceptDef", role);
            Check.Equal(meme, def.Element("requiredMemes")?.Element("li")?.Value, $"{role} belongs to {meme}");
            Check.Equal("TorannMagic.Ideology.TM_Precept_RoleVoidSeeker", def.Element("preceptClass")?.Value, $"{role} is a single-holder officiant role");
            var granted = def.Element("grantedAbilities")!.Elements("li").Select(e => e.Value).ToList();
            Check.Equal(true, abilities.All(granted.Contains), $"{role} grants its two abilities");
            foreach (string a in abilities)
            {
                var ability = DefNamed(roles, "AbilityDef", a);
                Check.NotNull(ability.Element("iconPath"), $"{a} has an icon");
                string icon = ability.Element("iconPath")!.Value + ".png";
                Check.Equal(true, File.Exists(Path.Combine(f.Repository, "Textures", icon)) || File.Exists(Path.Combine(f.Repository, "v1.7/Textures", icon)), $"{a} icon exists on disk");
                string? hediff = ability.Element("comps")!.Elements("li").First().Element("hediffDef")?.Value;
                Check.NotNull(roles.Root!.Elements("HediffDef").FirstOrDefault(h => h.Element("defName")?.Value == hediff), $"{a} hediff {hediff} defined");
            }
        }

        // Required rituals of both memes now accept their own officiant.
        var rituals = XDocument.Load(Path.Combine(ideo, "Rituals/TM_Rituals.xml"));
        List<string> Allowed(string behavior) => DefNamed(rituals, "RitualBehaviorDef", behavior).Element("roles")!.Elements("li")
            .First(li => li.Attribute("Class")?.Value == "TorannMagic.Ideology.TM_RitualRoleVoidseeker")
            .Element("allowedRoles")!.Elements("li").Select(e => e.Value).ToList();
        Check.Equal(true, Allowed("TM_SeverMagic").SequenceEqual(new[] { "TM_IdeoRole_VoidSeeker", "TM_IdeoRole_Witchfinder" }), "Sever magic: void seeker or witchfinder");
        Check.Equal(true, Allowed("TM_BestowMight").SequenceEqual(new[] { "TM_IdeoRole_VoidSeeker", "TM_IdeoRole_Drillmaster" }), "Bestow might: void seeker or drillmaster");

        // Runtime role gate.
        var voidSeeker = new PreceptDef { defName = "TM_IdeoRole_VoidSeeker" };
        var witchfinder = new PreceptDef { defName = "TM_IdeoRole_Witchfinder" };
        var prev = TorannMagicDefOf.TM_IdeoRole_VoidSeeker;
        try
        {
            TorannMagicDefOf.TM_IdeoRole_VoidSeeker = voidSeeker;
            var classic = new TM_RitualRoleVoidseeker();
            var roleAllowed = typeof(TM_RitualRoleVoidseeker).GetMethod("RoleAllowed", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Check.Equal(true, (bool)roleAllowed.Invoke(classic, [voidSeeker])!, "Classic ritual role accepts the void seeker");
            Check.Equal(false, (bool)roleAllowed.Invoke(classic, [witchfinder])!, "Classic ritual role rejects other roles");
            var sever = new TM_RitualRoleVoidseeker { allowedRoles = [voidSeeker, witchfinder] };
            Check.Equal(true, (bool)roleAllowed.Invoke(sever, [witchfinder])!, "Sever magic role accepts the witchfinder");
        }
        finally { TorannMagicDefOf.TM_IdeoRole_VoidSeeker = prev; }

        // Warrior opinion precepts and Martial Creed requirement.
        var warriors = XDocument.Load(Path.Combine(ideo, "PreceptDefs/TM_Precepts_WarriorOpinion.xml"));
        foreach (string p in new[] { "TM_Warriors_Disdained", "TM_Warriors_Respected", "TM_Warriors_Venerated" })
            Check.Equal("TM_WarriorOpinion", DefNamed(warriors, "PreceptDef", p).Element("issue")?.Value, $"{p} uses the warrior opinion issue");
        var memes = XDocument.Load(Path.Combine(ideo, "MemeDefs/TM_Memes.xml"));
        var creedReq = DefNamed(memes, "MemeDef", "TM_MartialCreed").Element("requireOne")!.Element("li")!.Elements("li").Select(e => e.Value).ToList();
        Check.Equal(true, creedReq.SequenceEqual(new[] { "TM_Warriors_Respected", "TM_Warriors_Venerated" }), "Martial Creed requires respecting or venerating warriors");

        // Themed faction ideologies.
        string factions = Path.Combine(f.Repository, "v1.7/Defs/FactionDefs");
        string? Meme(string file, string faction) => DefNamed(XDocument.Load(Path.Combine(factions, file)), "FactionDef", faction)
            .Element("requiredMemes")?.Element("li")?.Value;
        Check.Equal("TM_WitchHunters", Meme("Faction_MageHunters.xml", "TM_MageHunters"), "Mage hunters are witch hunters");
        Check.Equal("TM_MartialCreed", Meme("Factions_Reclaimed.xml", "TM_WarriorOrder"), "Warrior order follows the martial creed");
        Check.Equal("TM_Transcendent", Meme("Factions_Reclaimed.xml", "TM_DarkCoven"), "Dark coven is transcendent");
        Check.Equal("TM_Transcendent", Meme("Factions_Arcane.xml", "Seers"), "Arcane fold is transcendent");

        // Existing saves / regenerated ideologies get missing roles & rituals added.
        Check.NotNull(typeof(TM_IdeoMemeSync).GetMethod("SyncAll"), "Meme sync entry point exists");
    }

    private static void BrightmageLightTooltipPotencyAndCosts(RuntimeFixture f)
    {
        var light = new HediffComp_LightCapacitance();
        typeof(HediffComp_LightCapacitance).GetField("lightEnergy", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(light, 50f);
        Type metrics = typeof(HediffComp_LightCapacitance).Assembly.GetType("TorannMagic.EnergyStatusMetrics", true)!;
        string tip = (string)metrics.GetMethod("LightTooltip", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [light])!;
        Check.Equal(true, tip.Contains("50 / 100"), "Tooltip shows stored light: " + tip);
        Check.Equal(true, tip.Contains("x1.00") || tip.Contains("x1,00"), "50 light = x1.00 spell power");
        foreach (string cost in new[] { "3 / pulse", "5-10", "20", "25" })
            Check.Equal(true, tip.Contains(cost), "Tooltip lists light cost " + cost);
        Check.NotNull(metrics.GetMethod("OutlinedLabel", BindingFlags.Static | BindingFlags.Public), "Outlined bar label helper exists");
        string gizmo = File.ReadAllText(Path.Combine(f.Repository, "RimWorldOfMagic/RimWorldOfMagic/Gizmo_EnergyStatus.cs"));
        Check.Equal(false, System.Text.RegularExpressions.Regex.IsMatch(gizmo, @"Widgets\.Label\(rect2, (?!"")"), "Every resource bar number uses the outlined label");
    }

    private static void FlyingSummonJobTrackerTickIntervalGuard(RuntimeFixture f)
    {
        var patchType = typeof(TorannMagicMod.Demon_NoJobWhileInFlight);
        var targetMethods = ((IEnumerable<MethodBase>)patchType
            .GetMethod("TargetMethods", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(null, null)!).ToList();
        Check.Equal(true, targetMethods.Contains(typeof(Pawn_JobTracker).GetMethod(nameof(Pawn_JobTracker.JobTrackerTick))!), "Patches Pawn_JobTracker.JobTrackerTick");
        Check.Equal(true, targetMethods.Contains(typeof(Pawn_JobTracker).GetMethod(nameof(Pawn_JobTracker.JobTrackerTickInterval))!), "Patches Pawn_JobTracker.JobTrackerTickInterval");

        var prevPoppi = TorannMagicDefOf.TM_Poppi;
        var prevDemon = TorannMagicDefOf.TM_DemonR;
        var prevLesser = TorannMagicDefOf.TM_LesserDemonR;
        try
        {
            TorannMagicDefOf.TM_Poppi = Uninit<ThingDef>();
            TorannMagicDefOf.TM_DemonR = Uninit<ThingDef>();
            TorannMagicDefOf.TM_LesserDemonR = Uninit<ThingDef>();
            var otherDef = Uninit<ThingDef>();
            var map = Uninit<Map>();

            Pawn MakePawn(ThingDef def, Map? m, bool spawned)
            {
                var p = Uninit<Pawn>();
                p.def = def;
                typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(p, spawned ? (sbyte)0 : (sbyte)-1);
                if (m != null)
                {
                    var maps = Current.Game.Maps;
                    if (!maps.Contains(m)) maps.Add(m);
                    typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .SetValue(p, spawned ? (sbyte)maps.IndexOf(m) : (sbyte)-1);
                }
                return p;
            }

            var oldGame = Current.Game;
            var game = Uninit<Game>();
            typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new List<Map> { map });
            Current.Game = game;
            try
            {
                Check.Equal(true, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(null!), "Null pawn passes through");
                Check.Equal(false, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(MakePawn(TorannMagicDefOf.TM_Poppi, null, false)), "Despawned TM_Poppi skips job tracker tick");
                Check.Equal(false, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(MakePawn(TorannMagicDefOf.TM_DemonR, null, false)), "Despawned TM_DemonR skips job tracker tick");
                Check.Equal(false, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(MakePawn(TorannMagicDefOf.TM_LesserDemonR, null, false)), "Despawned TM_LesserDemonR skips job tracker tick");
                Check.Equal(true, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(MakePawn(TorannMagicDefOf.TM_Poppi, map, true)), "Spawned TM_Poppi runs job tracker tick");
                Check.Equal(true, TorannMagicMod.Demon_NoJobWhileInFlight.Prefix(MakePawn(otherDef, null, false)), "Unrelated despawned pawn is not blocked");
            }
            finally { Current.Game = oldGame; }
        }
        finally
        {
            TorannMagicDefOf.TM_Poppi = prevPoppi;
            TorannMagicDefOf.TM_DemonR = prevDemon;
            TorannMagicDefOf.TM_LesserDemonR = prevLesser;
        }
    }

    private static void VoidseekerArcanePathwayInspiration(RuntimeFixture f)
    {
        var ideologyField = typeof(ModsConfig).GetField("ideologyActive", BindingFlags.Static | BindingFlags.NonPublic)!;
        var mainThreadField = typeof(UnityData).GetField("mainThreadId", BindingFlags.Static | BindingFlags.NonPublic)!;
        bool oldIdeology = (bool)ideologyField.GetValue(null)!;
        int oldMainThread = (int)mainThreadField.GetValue(null)!;
        var oldGame = Current.Game;
        var oldGifted = TorannMagicDefOf.TM_Gifted;
        var oldVoidSeeker = TorannMagicDefOf.TM_IdeoRole_VoidSeeker;
        try
        {
            ideologyField.SetValue(null, true);
            mainThreadField.SetValue(null, Environment.CurrentManagedThreadId);
            var gifted = new TraitDef { defName = "TM_Gifted", degreeDatas = [new TraitDegreeData { degree = 0, label = "gifted" }] };
            var voidRoleDef = new PreceptDef { defName = "TM_IdeoRole_VoidSeeker" };
            TorannMagicDefOf.TM_Gifted = gifted;
            TorannMagicDefOf.TM_IdeoRole_VoidSeeker = voidRoleDef;

            var playerFaction = Uninit<Faction>();
            playerFaction.def = new FactionDef { isPlayer = true };
            var factionMgr = Uninit<FactionManager>();
            typeof(FactionManager).GetField("ofPlayer", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(factionMgr, playerFaction);
            var world = Uninit<RimWorld.Planet.World>();
            world.factionManager = factionMgr;
            var map = Uninit<Map>();
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            map.passingShipManager = new PassingShipManager(map);
            map.components = [];
            var mapPawns = new MapPawns(map);
            var spawnedList = (List<Pawn>)mapPawns.AllPawnsSpawned;
            map.mapPawns = mapPawns;

            var game = Uninit<Game>();
            typeof(Game).GetField("worldInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, world);
            typeof(Game).GetField("maps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new List<Map> { map });
            Current.Game = game;

            Ideo MakeVoidseekerIdeo(Pawn assignee)
            {
                var role = Uninit<Precept_RoleSingle>();
                role.def = voidRoleDef;
                role.chosenPawn = new IdeoRoleInstance(role) { pawn = assignee };
                var ideo = Uninit<Ideo>();
                typeof(Ideo).GetField("precepts", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(ideo, new List<Precept> { role });
                ideo.cachedPossibleRoles = new List<Precept_Role> { role };
                return ideo;
            }

            Pawn MakeColonist(bool isGifted, bool spawned)
            {
                var p = Uninit<Pawn>();
                var raceDef = Uninit<ThingDef>();
                raceDef.race = new RaceProperties { intelligence = Intelligence.Humanlike };
                p.def = raceDef;
                p.kindDef = new PawnKindDef { race = raceDef };
                typeof(Thing).GetField("factionInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p, playerFaction);
                typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p, spawned ? (sbyte)0 : (sbyte)-1);
                var traits = new TraitSet(p);
                if (isGifted) traits.allTraits.Add(new Trait(gifted, 0, true));
                p.story = Uninit<Pawn_StoryTracker>();
                p.story.traits = traits;
                p.ageTracker = Uninit<Pawn_AgeTracker>();
                typeof(Pawn_AgeTracker).GetField("ageBiologicalTicksInt", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.ageTracker, 20L * 3600000L);
                p.health = Uninit<Pawn_HealthTracker>();
                typeof(Pawn_HealthTracker).GetField("healthState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.health, PawnHealthState.Mobile);
                p.health.hediffSet = new HediffSet(p);
                p.mindState = Uninit<Pawn_MindState>();
                p.mindState.mentalStateHandler = new MentalStateHandler(p);
                p.ideo = Uninit<Pawn_IdeoTracker>();
                return p;
            }

            var worker = new InspirationWorker_ArcanePathway
            {
                def = new InspirationDef
                {
                    defName = "ID_ArcanePathways",
                    allowedOnAnimals = false,
                    allowedOnNonColonists = false,
                    allowedOnDownedPawns = false,
                    requiredNonDisabledStats = [],
                    requiredSkills = []
                }
            };

            var offMap = MakeColonist(true, false);
            Check.Equal(false, worker.InspirationCanOccur(offMap), "Off-map pawn returns false instead of throwing NRE");

            var soleVoidseeker = MakeColonist(true, true);
            typeof(Pawn_IdeoTracker).GetField("ideo", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(soleVoidseeker.ideo, MakeVoidseekerIdeo(soleVoidseeker));
            Check.Equal(voidRoleDef, soleVoidseeker.Ideo.GetRole(soleVoidseeker)?.def, "Test fixture assigns Voidseeker role to soleVoidseeker");
            spawnedList.Add(soleVoidseeker);
            Check.Equal(false, worker.InspirationCanOccur(soleVoidseeker), "Sole Voidseeker cannot satisfy their own Arcane Path inspiration");

            var otherVoidseeker = MakeColonist(false, true);
            typeof(Pawn_IdeoTracker).GetField("ideo", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(otherVoidseeker.ideo, MakeVoidseekerIdeo(otherVoidseeker));
            Check.Equal(voidRoleDef, otherVoidseeker.Ideo.GetRole(otherVoidseeker)?.def, "Test fixture assigns Voidseeker role to otherVoidseeker");
            spawnedList.Add(otherVoidseeker);
            Check.Equal(true, worker.InspirationCanOccur(soleVoidseeker), "Gifted Voidseeker can receive Arcane Path inspiration when another Voidseeker is on the map");
        }
        finally
        {
            ideologyField.SetValue(null, oldIdeology);
            mainThreadField.SetValue(null, oldMainThread);
            Current.Game = oldGame;
            TorannMagicDefOf.TM_Gifted = oldGifted;
            TorannMagicDefOf.TM_IdeoRole_VoidSeeker = oldVoidSeeker;
        }
    }

    private static void EightLanguageParity(RuntimeFixture f)
    {
        string root = Path.Combine(f.Repository, "v1.7/Languages");
        var englishKeys = XDocument.Load(Path.Combine(root, "English/Keyed/TM_PlayerReportsBatch.xml")).Root!.Elements().Select(e => e.Name.LocalName).ToList();
        Check.Equal(true, englishKeys.Count >= 15, "English keyed entries present");
        foreach (string lang in Languages)
        {
            var keys = XDocument.Load(Path.Combine(root, lang, "Keyed/TM_PlayerReportsBatch.xml")).Root!.Elements().Select(e => e.Name.LocalName).ToList();
            Check.Equal(true, keys.SequenceEqual(englishKeys), $"{lang} keyed parity");
            if (lang == "English") continue;
            foreach (string type in new[] { "AbilityDef", "HediffDef", "PreceptDef", "IssueDef", "ThoughtDef", "RulePackDef" })
                Check.Equal(true, File.Exists(Path.Combine(root, lang, "DefInjected", type, "TM_PlayerReportsBatch.xml")), $"{lang} DefInjected/{type}");
        }
    }
}
