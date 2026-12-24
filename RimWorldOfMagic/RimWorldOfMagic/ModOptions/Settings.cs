using System;
using Verse;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;


namespace TorannMagic.ModOptions
{
    public enum AnimaMeditationMoteMode
    {
        Off = 0,
        ClassUsersOnly = 1,
        Everyone = 2
    }

    public enum VfxQualityTier
    {
        Classic = 0,
        Enhanced = 1,
        Ultra = 2
    }

    public class Settings : Verse.ModSettings
    {
        public float xpMultiplier = 1f;
        public float abilityCooldownMultiplier = 1f;
        public float combatAbilityCooldownMultiplier = 0.50f;
        public float abilityWarmupMultiplier = 1f;
        public float needMultiplier = 1f;        
        public bool AICasting = true;
        public bool AIAggressiveCasting = true;
        public bool AIHardMode = false;        
        public bool SlavesCanScribe = false;   // allow slaves to write class tomes
        public bool grimoireOnAbilityBar = true;  // false = Grimoire becomes an inspect-pane tab instead of a gizmo
        public bool newProgressionBeta = true;    // Only used at startup.
        internal bool progressionStartupChoicePending = true;
        public int maxClassesPerPawn = 2;
        public bool ignoreColonyStageCapForEnemies = false;
        public bool enemyRaidMulticlass = false;
        public float baseMageChance = 1f;
        public float baseFighterChance = 1f;
        public float advMageChance = 0.5f;
        public float advFighterChance = 0.5f;
        public float supportTraitChance = 0.1f;
        public float magicyteChance = .005f;
        public bool guaranteeStartingMagicyteVein = true;
        public float riftChallenge = 1f;
        public float demonAssaultChallenge = 1f;
        public float wanderingLichChallenge = 1f;        
        public bool showLevelUpMessage = true;        
        public bool unrestrictedBloodTypes = true;
        public float paracyteSoftCap = 50f;
        public bool paracyteMagesCount = true;
        public bool unrestrictedWeaponCopy = false;
        public float undeadUpkeepMultiplier = 1f;      
        public bool cameraSnap = true;
        public bool autoCreateAreas = true;

        //Draw Options
        public bool AIMarking = true;
        public bool AIFighterMarking = false;
        public bool AIFriendlyMarking = false;
        public bool showIconsMultiSelect = true;
        public bool showGizmo = true;
        public bool changeUndeadPawnAppearance = true;
        public bool changeUndeadAnimalAppearance = true;
        public bool showClassIconOnColonistBar = true;
        public bool showClassAura = true;
        public AnimaMeditationMoteMode animaMeditationMotes = AnimaMeditationMoteMode.Everyone;
        public VfxQualityTier vfxQualityTier = VfxQualityTier.Ultra;
        public bool vfxQualityStartupChoiceDone = false;
        public float vfxIntensity = 0.85f;
        public bool showWarmupTelegraph = true;
        public bool showAvatarAndGroundVfx = true;
        public bool showEnhancedGizmoFrames = true;
        public bool enableCollapsibleSpellBar = true;
        public bool useClassicAbilityIcons = false;
        public bool enableElementalReactions = true;
        public bool enableAetherFlow = true;
        public bool enableColonyAtlas = true;
        public bool alwaysShowColonyAtlasTab = false;
        public bool enableStuffArcaneResistance = true;
        public bool enableUndeadSlotLimit = true;
        public bool enableRWoMStoryline = true;
        public bool medievalAtlasRecipes = false;
        public bool autoShowAetherOverlayOnBuild = true;
        public bool aetherColorblindPalette = false;
        public bool hardcoreAetherConservation = false;
        public float aetherViscosity = 1.0f;
        public float undeadAetherCoverageShare = 0.50f;
        public float undeadAetherDrainMultiplier = 1.0f;
        public float treeOfKnowledgeAetherDrainMultiplier = 1.0f;
        public bool treeOfKnowledgeWitherOnStarvation = true;
        public int wildManaBloomMaxPerMap = 8;
        public int wildManaBloomMinSpacing = 14;
        public int wildManaBloomMinFullSpacing = 11;
        public bool migratedAetherOverlayDefaultHotkeys = false;
        public bool showGrimoireMilestoneAlert = true;
        public bool showTacticalStatusAlerts = true;
        public bool showWorkshopUpdateNotifications = true;
        public string dismissedWorkshopUpdateSignature = string.Empty;
        public string lastSeenInstalledRWoMVersion = string.Empty;
        public float classIconSize = 1f;
        public float atlasWidthFactor = 1f;
        public bool shrinkIcons = false;
        public Vector2 iconPosition = Vector2.zero;
        public float cloakDepth = 0f;
        public float cloakDepthNorth = 0f;
        public bool offSetClothing = false;
        public float offsetApplyAtValue = .0288f;
        public float offsetMultiLayerClothingAmount = -.025387f;

        //Death Retaliation
        public float deathRetaliationChance = 1f;
        public float deathRetaliationDelayFactor = 1f;
        public bool deathRetaliationIsLethal = true;
        public float deathExplosionRadius = 3f;
        public int deathExplosionMin = 20;
        public int deathExplosionMax = 50;

        //autocast options
        public bool autocastEnabled = true;
        public bool autocastAnimals = false;
        public float autocastMinThreshold = 0.7f;
        public float autocastCombatMinThreshold = 0.2f;
        public int autocastEvaluationFrequency = 180;
        public bool autocastQueueing = false;

        //Golem options
        public bool showDormantFrames = false;
        public bool showGolemsOnColonistBar = false;
        public bool hideUndeadOnColonistBar = false;
        public bool golemScreenShake = true;
        public ExtendedSettings extended = new ExtendedSettings();   // extended golems, Golemancer brands, spell bar

        //class options
        public bool Arcanist = true;
        public bool FireMage = true;
        public bool IceMage = true;
        public bool LitMage = true;
        public bool Druid = true;
        public bool Paladin = true;
        public bool Necromancer = true;
        public bool Bard = true;
        public bool Priest = true;
        public bool Demonkin = true;
        public bool Geomancer = true;
        public bool Summoner = true;
        public bool Technomancer = true;
        public bool BloodMage = true;
        public bool Enchanter = true;
        public bool Chronomancer = true;
        public bool Wanderer = true;
        public bool ChaosMage = true;
        public bool Brightmage = true;
        public bool Shaman = true;
        public bool Golemancer = true;
        public bool Empath = true;
        public bool WeatherMage = true;

        public bool Gladiator = true;
        public bool Bladedancer = true;
        public bool Sniper = true;
        public bool Ranger = true;
        public bool Faceless = true;
        public bool Psionic = true;
        public bool DeathKnight = true;
        public bool Monk = true;
        public bool Wayfarer = true;
        public bool Commander = true;
        public bool SuperSoldier = true;
        public bool Shadow = true;
        public bool Apothecary = true;

        public bool ArcaneConduit = true;
        public bool ManaWell = true;
        public bool Boundless = true;
        public bool Enlightened = true;
        public bool Cursed = true;
        public bool FaeBlood = true;
        public bool GiantsBlood = true;

        //Faction settings
        public Dictionary<string, float> FactionFighterSettings = new Dictionary<string, float>();
        public Dictionary<string, float> FactionMageSettings = new Dictionary<string, float>();
        public Dictionary<string, float> FactionClassWeights = new Dictionary<string, float>();
        public Dictionary<string, string> FactionTechLevelOverrides = new Dictionary<string, string>();
        public bool AutoAdaptFactionsToWorldTechLevel = true;
        public bool hardModeHealing = false;
        public bool enableArcaneWeakness = true;
        public float arcaneWeaknessDailyManaLimit = 300f;
        public bool autocastRespectDailyManaLimit = true;
        public float autocastDailyManaReserve = 60f;
        public bool magicalProstheticsCountAsArtificial = true;
        //Custom Class options
        public Dictionary<string, bool> CustomClass = new Dictionary<string, bool>();

        //Customizable resource bar colors (defaults match Hud.TMResourcePalette)
        public Color resourceColorMana = new Color(0.32f, 0.46f, 0.96f, 1f);
        public Color resourceColorStamina = new Color(0.24f, 0.72f, 0.38f, 1f);
        public Color resourceColorPsionic = new Color(0.14f, 0.64f, 0.98f, 1f);
        public Color resourceColorHate = new Color(0.76f, 0.16f, 0.22f, 1f);
        public Color resourceColorBlood = new Color(0.56f, 0.08f, 0.12f, 1f);
        public Color resourceColorChi = new Color(0.96f, 0.68f, 0.16f, 1f);
        public Color resourceColorLight = new Color(0.98f, 0.92f, 0.68f, 1f);
        public Color resourceColorSpiritOfLight = new Color(0.92f, 0.80f, 0.24f, 1f);
        public Color resourceColorSpirit = new Color(0.22f, 0.78f, 0.76f, 1f);
        public Color resourceColorHerbs = new Color(0.30f, 0.76f, 0.34f, 1f);
        public Color resourceColorNecrotic = new Color(0.42f, 0.56f, 0.14f, 1f);

        //Medieval mecha golem: research, bench and costs (read by v1.7/Patches/GolemsExtended/TM_MechaGolemMedieval.xml, needs restart)
        public bool mechaGolemMedievalResearch = false;

        public static Settings Instance;

        public Settings()
        {
            Settings.Instance = this;
        }

        public static int ClampMaxClassesPerPawn(int val)
            => Mathf.Clamp(val, 1, 6);

        public static float ClampAtlasWidthFactor(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val <= 0.01f ? 1f : val, 0.35f, 1f);

        public static float ClampVfxIntensity(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) ? 0.85f : val, 0.20f, 1.35f);

        public static VfxQualityTier EffectiveVfxQualityTier()
        {
            if (Instance == null) return VfxQualityTier.Ultra;
            int raw = (int)Instance.vfxQualityTier;
            if (raw < (int)VfxQualityTier.Classic || raw > (int)VfxQualityTier.Ultra)
                return VfxQualityTier.Ultra;
            return Instance.vfxQualityTier;
        }

        public static float ClampAetherViscosity(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val <= 0.05f ? 1.0f : val, 0.40f, 2.00f);

        public static float ClampUndeadAetherCoverageShare(float val)
            => Mathf.Clamp01(float.IsNaN(val) || float.IsInfinity(val) ? 0.50f : val);

        public static float ClampUndeadAetherDrainMultiplier(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val <= 0f ? 1.0f : val, 0.10f, 5.00f);

        public static float ClampTreeOfKnowledgeAetherDrainMultiplier(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val <= 0f ? 1.0f : val, 0.10f, 5.00f);

        public static int ClampWildManaBloomMaxPerMap(int val)
            => Mathf.Clamp(val, 0, 64);

        public static int ClampWildManaBloomMinSpacing(int val)
            => Mathf.Clamp(val, 1, 30);

        public static int ClampWildManaBloomMinFullSpacing(int val)
            => Mathf.Clamp(val, 1, 30);

        public static float ClampArcaneWeaknessDailyManaLimit(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val <= 0f ? 300f : val, 50f, 1000f);

        public static float ClampAutocastDailyManaReserve(float val)
            => Mathf.Clamp(float.IsNaN(val) || float.IsInfinity(val) || val < 0f ? 60f : val, 0f, 500f);

        public static Color ClampResourceColor(Color value, Color fallback)
        {
            float r = (float.IsNaN(value.r) || float.IsInfinity(value.r)) ? fallback.r : Mathf.Clamp01(value.r);
            float g = (float.IsNaN(value.g) || float.IsInfinity(value.g)) ? fallback.g : Mathf.Clamp01(value.g);
            float b = (float.IsNaN(value.b) || float.IsInfinity(value.b)) ? fallback.b : Mathf.Clamp01(value.b);
            return new Color(r, g, b, 1f);
        }

        public static string ColorToHex(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), 0, 255);
            return $"#{r:X2}{g:X2}{b:X2}";
        }

        public static bool TryParseHexColor(string text, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length == 3)
            {
                s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
            }
            if (s.Length != 6) return false;
            if (!int.TryParse(s.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int r)
                || !int.TryParse(s.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int g)
                || !int.TryParse(s.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int b))
                return false;
            color = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }

        public void ResetResourceBarColors()
        {
            resourceColorMana = Hud.TMResourcePalette.DefaultMana;
            resourceColorStamina = Hud.TMResourcePalette.DefaultStamina;
            resourceColorPsionic = Hud.TMResourcePalette.DefaultPsionic;
            resourceColorHate = Hud.TMResourcePalette.DefaultHate;
            resourceColorBlood = Hud.TMResourcePalette.DefaultBlood;
            resourceColorChi = Hud.TMResourcePalette.DefaultChi;
            resourceColorLight = Hud.TMResourcePalette.DefaultLight;
            resourceColorSpiritOfLight = Hud.TMResourcePalette.DefaultSpiritOfLight;
            resourceColorSpirit = Hud.TMResourcePalette.DefaultSpirit;
            resourceColorHerbs = Hud.TMResourcePalette.DefaultHerbs;
            resourceColorNecrotic = Hud.TMResourcePalette.DefaultNecrotic;
        }

        private static void ExposeResourceColor(ref Color field, string key, Color defaultColor)
        {
            string defaultHex = ColorToHex(defaultColor);
            string hex = Scribe.mode == LoadSaveMode.Saving ? ColorToHex(ClampResourceColor(field, defaultColor)) : defaultHex;
            Scribe_Values.Look(ref hex, key, defaultHex, false);
            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                field = TryParseHexColor(hex, out Color parsed)
                    ? ClampResourceColor(parsed, defaultColor)
                    : defaultColor;
            }
        }

        public static float EffectiveAtlasWidth(float screenWidth, float factor)
        {
            float maxW = Mathf.Max(640f, screenWidth - 36f);
            float minW = Mathf.Min(maxW, 920f);
            return Mathf.Clamp(Mathf.Round(maxW * ClampAtlasWidthFactor(factor)), minW, maxW);
        }

        public override void ExposeData()
        {
            Scribe_Values.Look<float>(ref this.xpMultiplier, "xpMultiplier", 1f, false);
            Scribe_Values.Look(ref abilityCooldownMultiplier, "abilityCooldownMultiplier", 1f);
            Scribe_Values.Look(ref combatAbilityCooldownMultiplier, "combatAbilityCooldownMultiplier", 0.50f);
            combatAbilityCooldownMultiplier = Mathf.Clamp(float.IsNaN(combatAbilityCooldownMultiplier) || float.IsInfinity(combatAbilityCooldownMultiplier) ? 0.50f : combatAbilityCooldownMultiplier, 0.20f, 1.50f);
            Scribe_Values.Look(ref abilityWarmupMultiplier, "abilityWarmupMultiplier", 1f);
            Scribe_Values.Look<float>(ref this.needMultiplier, "needMultiplier", 1f, false);            
            Scribe_Values.Look<bool>(ref this.AICasting, "AICasting", true, false);
            Scribe_Values.Look<bool>(ref this.AIAggressiveCasting, "AIAggressiveCasting", true, false);
            Scribe_Values.Look<bool>(ref this.AIHardMode, "AIHardMode", false, false);
            Scribe_Values.Look<bool>(ref this.SlavesCanScribe, "SlavesCanScribe", false, false);
            Scribe_Values.Look<bool>(ref this.grimoireOnAbilityBar, "grimoireOnAbilityBar", true, false);
            // Older settings omitted the false value. Only a fresh Settings
            // instance (without a file to load) starts enabled and pending.
            Scribe_Values.Look(ref newProgressionBeta, "newProgressionBeta", false, forceSave: true);
            Scribe_Values.Look(ref progressionStartupChoicePending, "progressionStartupChoicePending", false);
            Scribe_Values.Look(ref maxClassesPerPawn, "maxClassesPerPawn", 2);
            maxClassesPerPawn = ClampMaxClassesPerPawn(maxClassesPerPawn);
            Scribe_Values.Look(ref ignoreColonyStageCapForEnemies, "ignoreColonyStageCapForEnemies", false);
            Scribe_Values.Look(ref enemyRaidMulticlass, "enemyRaidMulticlass", false);
            Scribe_Values.Look<bool>(ref this.AIMarking, "AIMarking", true, false);
            Scribe_Values.Look<bool>(ref this.AIFighterMarking, "AIFighterMarking", false, false);
            Scribe_Values.Look<bool>(ref this.AIFriendlyMarking, "AIFriendlyMarking", false, false);
            Scribe_Values.Look<float>(ref this.baseMageChance, "baseMageChance", 1f, false);
            Scribe_Values.Look<float>(ref this.baseFighterChance, "baseFighterChance", 1f, false);
            Scribe_Values.Look<float>(ref this.advMageChance, "advMageChance", 0.5f, false);
            Scribe_Values.Look<float>(ref this.advFighterChance, "advFighterChance", 0.5f, false);
            Scribe_Values.Look<float>(ref this.supportTraitChance, "supportTraitChance", 0.1f, false);
            Scribe_Values.Look<float>(ref this.magicyteChance, "magicyteChance", 0.005f, false);
            Scribe_Values.Look<bool>(ref this.guaranteeStartingMagicyteVein, "guaranteeStartingMagicyteVein", true, false);
            Scribe_Values.Look<bool>(ref this.showIconsMultiSelect, "showIconsMultiSelect", true, false);
            Scribe_Values.Look<float>(ref this.riftChallenge, "riftChallenge", 1f, false);
            Scribe_Values.Look<float>(ref this.demonAssaultChallenge, "demonAssaultChallenge", 1f, false);
            Scribe_Values.Look<float>(ref this.wanderingLichChallenge, "wanderingLichChallenge", 1f, false);
            Scribe_Values.Look<float>(ref this.undeadUpkeepMultiplier, "undeadUpkeepMultiplier", 1f, false);
            Scribe_Values.Look<bool>(ref this.showGizmo, "showGizmo", true, false);
            Scribe_Values.Look<bool>(ref this.showLevelUpMessage, "showLevelUpMessage", true, false);
            Scribe_Values.Look<bool>(ref this.changeUndeadPawnAppearance, "changeUndeadPawnAppearance", true, false);
            Scribe_Values.Look<bool>(ref this.changeUndeadAnimalAppearance, "changeUndeadAnimalAppearance", true, false);
            Scribe_Values.Look<bool>(ref this.showClassIconOnColonistBar, "showClassIconOnColonistBar", true, false);
            Scribe_Values.Look<bool>(ref this.showClassAura, "showClassAura", true, false);
            Scribe_Values.Look<AnimaMeditationMoteMode>(ref this.animaMeditationMotes, "animaMeditationMotes", AnimaMeditationMoteMode.Everyone, false);
            Scribe_Values.Look<VfxQualityTier>(ref this.vfxQualityTier, "vfxQualityTier", VfxQualityTier.Ultra, false);
            if ((int)this.vfxQualityTier < 0 || (int)this.vfxQualityTier > 2)
                this.vfxQualityTier = VfxQualityTier.Ultra;
            Scribe_Values.Look<bool>(ref this.vfxQualityStartupChoiceDone, "vfxQualityStartupChoiceDone", false, true);
            Scribe_Values.Look<float>(ref this.vfxIntensity, "vfxIntensity", 0.85f, false);
            Scribe_Values.Look<bool>(ref this.showWarmupTelegraph, "showWarmupTelegraph", true, false);
            Scribe_Values.Look<bool>(ref this.showAvatarAndGroundVfx, "showAvatarAndGroundVfx", true, false);
            Scribe_Values.Look<bool>(ref this.showEnhancedGizmoFrames, "showEnhancedGizmoFrames", true, false);
            Scribe_Values.Look<bool>(ref this.enableCollapsibleSpellBar, "enableCollapsibleSpellBar", true, false);
            Scribe_Values.Look<bool>(ref this.useClassicAbilityIcons, "useClassicAbilityIcons", false, false);
            Scribe_Values.Look<bool>(ref this.enableElementalReactions, "enableElementalReactions", true, false);
            Scribe_Values.Look<bool>(ref this.enableAetherFlow, "enableAetherFlow", true, false);
            Scribe_Values.Look<bool>(ref this.enableColonyAtlas, "enableColonyAtlas", true, false);
            Scribe_Values.Look<bool>(ref this.alwaysShowColonyAtlasTab, "alwaysShowColonyAtlasTab", false, false);
            Scribe_Values.Look<bool>(ref this.enableStuffArcaneResistance, "enableStuffArcaneResistance", true, false);
            Scribe_Values.Look<bool>(ref this.enableUndeadSlotLimit, "enableUndeadSlotLimit", true, false);
            Scribe_Values.Look<bool>(ref this.enableRWoMStoryline, "enableRWoMStoryline", true, false);
            Scribe_Values.Look<bool>(ref this.medievalAtlasRecipes, "medievalAtlasRecipes", false, false);
            Scribe_Values.Look<bool>(ref this.autoShowAetherOverlayOnBuild, "autoShowAetherOverlayOnBuild", true, false);
            Scribe_Values.Look<bool>(ref this.aetherColorblindPalette, "aetherColorblindPalette", false, false);
            Scribe_Values.Look<bool>(ref this.hardcoreAetherConservation, "hardcoreAetherConservation", false, false);
            Scribe_Values.Look<float>(ref this.aetherViscosity, "aetherViscosity", 1.0f, false);
            this.aetherViscosity = ClampAetherViscosity(this.aetherViscosity);
            Scribe_Values.Look<float>(ref this.undeadAetherCoverageShare, "undeadAetherCoverageShare", 0.50f, false);
            this.undeadAetherCoverageShare = ClampUndeadAetherCoverageShare(this.undeadAetherCoverageShare);
            Scribe_Values.Look<float>(ref this.undeadAetherDrainMultiplier, "undeadAetherDrainMultiplier", 1.0f, false);
            this.undeadAetherDrainMultiplier = ClampUndeadAetherDrainMultiplier(this.undeadAetherDrainMultiplier);
            Scribe_Values.Look<float>(ref this.treeOfKnowledgeAetherDrainMultiplier, "treeOfKnowledgeAetherDrainMultiplier", 1.0f, false);
            this.treeOfKnowledgeAetherDrainMultiplier = ClampTreeOfKnowledgeAetherDrainMultiplier(this.treeOfKnowledgeAetherDrainMultiplier);
            Scribe_Values.Look<bool>(ref this.treeOfKnowledgeWitherOnStarvation, "treeOfKnowledgeWitherOnStarvation", true, false);
            Scribe_Values.Look<int>(ref this.wildManaBloomMaxPerMap, "wildManaBloomMaxPerMap", 8, false);
            this.wildManaBloomMaxPerMap = ClampWildManaBloomMaxPerMap(this.wildManaBloomMaxPerMap);
            Scribe_Values.Look<int>(ref this.wildManaBloomMinSpacing, "wildManaBloomMinSpacing", 14, false);
            this.wildManaBloomMinSpacing = ClampWildManaBloomMinSpacing(this.wildManaBloomMinSpacing);
            Scribe_Values.Look<int>(ref this.wildManaBloomMinFullSpacing, "wildManaBloomMinFullSpacing", 11, false);
            this.wildManaBloomMinFullSpacing = Mathf.Min(this.wildManaBloomMinSpacing, ClampWildManaBloomMinFullSpacing(this.wildManaBloomMinFullSpacing));
            Scribe_Values.Look<bool>(ref this.migratedAetherOverlayDefaultHotkeys, "migratedAetherOverlayDefaultHotkeys", false, false);
            Scribe_Values.Look<bool>(ref this.showGrimoireMilestoneAlert, "showGrimoireMilestoneAlert", true, false);
            Scribe_Values.Look<bool>(ref this.showTacticalStatusAlerts, "showTacticalStatusAlerts", true, false);
            Scribe_Values.Look<bool>(ref this.showWorkshopUpdateNotifications, "showWorkshopUpdateNotifications", true, false);
            Scribe_Values.Look<string>(ref this.dismissedWorkshopUpdateSignature, "dismissedWorkshopUpdateSignature", string.Empty, false);
            Scribe_Values.Look<string>(ref this.lastSeenInstalledRWoMVersion, "lastSeenInstalledRWoMVersion", string.Empty, false);
            this.dismissedWorkshopUpdateSignature ??= string.Empty;
            this.lastSeenInstalledRWoMVersion ??= string.Empty;
            Scribe_Values.Look<float>(ref this.classIconSize, "classIconSize", 1f, false);
            Scribe_Values.Look<float>(ref this.atlasWidthFactor, "atlasWidthFactor", 1f, false);
            Scribe_Values.Look<bool>(ref this.unrestrictedBloodTypes, "unrestrictedBloodTypes", true, false);
            Scribe_Values.Look<float>(ref this.paracyteSoftCap, "paracyteSoftCap", 50f, false);
            Scribe_Values.Look<bool>(ref this.paracyteMagesCount, "paracyteMagesCount", true, false);
            Scribe_Values.Look<bool>(ref this.unrestrictedWeaponCopy, "unrestrictedWeaponCopy", false, false);
            Scribe_Values.Look<bool>(ref this.shrinkIcons, "shrinkIcons", false, false);
            Scribe_Values.Look<Vector2>(ref this.iconPosition, "iconPosition", default(Vector2));
            Scribe_Values.Look<bool>(ref this.cameraSnap, "cameraSnap", true, false);
            Scribe_Values.Look<float>(ref this.cloakDepth, "cloakDepth", 0f, false);
            Scribe_Values.Look<float>(ref this.cloakDepthNorth, "cloakDepthNorth", 0f, false);
            Scribe_Values.Look<bool>(ref this.offSetClothing, "offsetClothing", false, false);
            Scribe_Values.Look<float>(ref this.offsetApplyAtValue, "offsetApplyAtValue", .0288f, false);
            Scribe_Values.Look<float>(ref this.offsetMultiLayerClothingAmount, "offsetMultiLayerClothingAmount", -.025387f, false);
            Scribe_Values.Look<bool>(ref this.autoCreateAreas, "autoCreateAreas", true, false);

            Scribe_Values.Look<float>(ref this.deathExplosionRadius, "deathExplosionRadius", 3f, false);
            Scribe_Values.Look<int>(ref this.deathExplosionMin, "deathExplosionMin", 20, false);
            Scribe_Values.Look<int>(ref this.deathExplosionMax, "deathExplosionMax", 50, false);
            Scribe_Values.Look<float>(ref this.deathRetaliationChance, "deathRetaliationChance", 1f, false);
            Scribe_Values.Look<float>(ref this.deathRetaliationDelayFactor, "deathRetaliationDelayFactor", 1f, false);
            Scribe_Values.Look<bool>(ref this.deathRetaliationIsLethal, "deathRetaliationIsLethal", true, false);

            Scribe_Values.Look<bool>(ref this.autocastEnabled, "autocastEnabled", true, false);
            Scribe_Values.Look<float>(ref this.autocastMinThreshold, "autocastMinThreshold", 0.7f, false);
            Scribe_Values.Look<float>(ref this.autocastCombatMinThreshold, "autocastCombatMinThreshold", 0.2f, false);
            Scribe_Values.Look<int>(ref this.autocastEvaluationFrequency, "autocastEvaluationFrequency", 180, false);
            Scribe_Values.Look<bool>(ref this.autocastAnimals, "autocastAnimals", false, false);
            Scribe_Values.Look<bool>(ref this.autocastQueueing, "autocastQueueing", false, false);

            Scribe_Values.Look<bool>(ref this.showDormantFrames, "showDormantFrames", false, false);
            Scribe_Values.Look<bool>(ref this.showGolemsOnColonistBar, "showGolemsOnColonistBar", false, false);
            Scribe_Values.Look<bool>(ref this.hideUndeadOnColonistBar, "hideUndeadOnColonistBar", false, false);
            Scribe_Values.Look<bool>(ref this.golemScreenShake, "golemScreenShake", true, false);
            Scribe_Deep.Look(ref extended, "extended");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && extended == null) extended = new ExtendedSettings();

            Scribe_Values.Look<bool>(ref this.Arcanist, "Arcanist", true, false);
            Scribe_Values.Look<bool>(ref this.FireMage, "FireMage", true, false);
            Scribe_Values.Look<bool>(ref this.IceMage, "IceMage", true, false);
            Scribe_Values.Look<bool>(ref this.LitMage, "LitMage", true, false);
            Scribe_Values.Look<bool>(ref this.Geomancer, "Geomancer", true, false);
            Scribe_Values.Look<bool>(ref this.Druid, "Druid", true, false);
            Scribe_Values.Look<bool>(ref this.Paladin, "Paladin", true, false);
            Scribe_Values.Look<bool>(ref this.Priest, "Priest", true, false);
            Scribe_Values.Look<bool>(ref this.Bard, "Bard", true, false);
            Scribe_Values.Look<bool>(ref this.Summoner, "Summoner", true, false);
            Scribe_Values.Look<bool>(ref this.Necromancer, "Necromancer", true, false);
            Scribe_Values.Look<bool>(ref this.Technomancer, "Technomancer", true, false);
            Scribe_Values.Look<bool>(ref this.Demonkin, "Demonkin", true, false);
            Scribe_Values.Look<bool>(ref this.BloodMage, "BloodMage", true, false);
            Scribe_Values.Look<bool>(ref this.Enchanter, "Enchanter", true, false);
            Scribe_Values.Look<bool>(ref this.Chronomancer, "Chronomancer", true, false);
            Scribe_Values.Look<bool>(ref this.Gladiator, "Gladiator", true, false);
            Scribe_Values.Look<bool>(ref this.Bladedancer, "Bladedancer", true, false);
            Scribe_Values.Look<bool>(ref this.Sniper, "Sniper", true, false);
            Scribe_Values.Look<bool>(ref this.Ranger, "Ranger", true, false);
            Scribe_Values.Look<bool>(ref this.Faceless, "Faceless", true, false);
            Scribe_Values.Look<bool>(ref this.Psionic, "Psionic", true, false);
            Scribe_Values.Look<bool>(ref this.DeathKnight, "DeathKnight", true, false);
            Scribe_Values.Look<bool>(ref this.Wanderer, "Wanderer", true, false);
            Scribe_Values.Look<bool>(ref this.Wayfarer, "Wayfarer", true, false);
            Scribe_Values.Look<bool>(ref this.ChaosMage, "ChaosMage", true, false);
            Scribe_Values.Look<bool>(ref this.Monk, "Monk", true, false);
            Scribe_Values.Look<bool>(ref this.Commander, "Commander", true, false);
            Scribe_Values.Look<bool>(ref this.SuperSoldier, "SuperSoldier", true, false);
            Scribe_Values.Look<bool>(ref this.Shadow, "Shadow", true, false);
            Scribe_Values.Look<bool>(ref this.Brightmage, "Brightmage", true, false);
            Scribe_Values.Look<bool>(ref this.Shaman, "Shaman", true, false);
            Scribe_Values.Look<bool>(ref this.Golemancer, "Golemancer", true, false);
            Scribe_Values.Look<bool>(ref this.Empath, "Empath", true, false);
            Scribe_Values.Look<bool>(ref this.WeatherMage, "WeatherMage", true, false);
            Scribe_Values.Look<bool>(ref this.Apothecary, "Apothecary", true, false);
            Scribe_Collections.Look(ref this.CustomClass, "CustomClass");
            Scribe_Values.Look<bool>(ref this.ManaWell, "ManaWell", true, false);
            Scribe_Values.Look<bool>(ref this.ArcaneConduit, "ArcaneConduit", true, false);
            Scribe_Values.Look<bool>(ref this.Boundless, "Boundless", true, false);
            Scribe_Values.Look<bool>(ref this.Enlightened, "Enlightened", true, false);
            Scribe_Values.Look<bool>(ref this.Cursed, "Cursed", true, false);
            Scribe_Values.Look<bool>(ref this.FaeBlood, "FaeBlood", true, false);
            Scribe_Values.Look<bool>(ref this.GiantsBlood, "GiantsBlood", true, false);
            Scribe_Collections.Look(ref this.FactionFighterSettings, "FactionFighterSettings");
            Scribe_Collections.Look(ref this.FactionMageSettings, "FactionMageSettings");
            Dictionary<string, string> serializedClassWeights = null;
            if (Scribe.mode == LoadSaveMode.Saving && this.FactionClassWeights != null)
            {
                serializedClassWeights = new Dictionary<string, string>(this.FactionClassWeights.Count);
                foreach (var kv in this.FactionClassWeights)
                {
                    if (!string.IsNullOrEmpty(kv.Key))
                    {
                        serializedClassWeights[kv.Key] = kv.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
            }
            Scribe_Collections.Look(ref serializedClassWeights, "FactionClassWeights", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                this.FactionClassWeights = new Dictionary<string, float>();
                if (serializedClassWeights != null)
                {
                    foreach (var kv in serializedClassWeights)
                    {
                        if (string.IsNullOrEmpty(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                        string normalized = kv.Value.Replace(',', '.');
                        if (float.TryParse(normalized, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
                        {
                            this.FactionClassWeights[kv.Key] = FactionClassWeightSettings.ClampWeight(parsed);
                        }
                    }
                }
            }
            else if (Scribe.mode == LoadSaveMode.PostLoadInit && this.FactionClassWeights == null)
            {
                this.FactionClassWeights = new Dictionary<string, float>();
            }
            Scribe_Collections.Look(ref this.FactionTechLevelOverrides, "FactionTechLevelOverrides", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && this.FactionTechLevelOverrides == null)
            {
                this.FactionTechLevelOverrides = new Dictionary<string, string>();
            }
            Scribe_Values.Look<bool>(ref this.AutoAdaptFactionsToWorldTechLevel, "AutoAdaptFactionsToWorldTechLevel", true, false);
            Scribe_Values.Look<bool>(ref this.hardModeHealing, "hardModeHealing", false, false);
            Scribe_Values.Look<bool>(ref this.enableArcaneWeakness, "enableArcaneWeakness", true, false);
            Scribe_Values.Look<float>(ref this.arcaneWeaknessDailyManaLimit, "arcaneWeaknessDailyManaLimit", 300f, false);
            this.arcaneWeaknessDailyManaLimit = ClampArcaneWeaknessDailyManaLimit(this.arcaneWeaknessDailyManaLimit);
            Scribe_Values.Look<bool>(ref this.autocastRespectDailyManaLimit, "autocastRespectDailyManaLimit", true, false);
            Scribe_Values.Look<float>(ref this.autocastDailyManaReserve, "autocastDailyManaReserve", 60f, false);
            this.autocastDailyManaReserve = ClampAutocastDailyManaReserve(this.autocastDailyManaReserve);
            Scribe_Values.Look<bool>(ref this.magicalProstheticsCountAsArtificial, "magicalProstheticsCountAsArtificial", true, false);
            ExposeResourceColor(ref this.resourceColorMana, "resourceColorMana", Hud.TMResourcePalette.DefaultMana);
            ExposeResourceColor(ref this.resourceColorStamina, "resourceColorStamina", Hud.TMResourcePalette.DefaultStamina);
            ExposeResourceColor(ref this.resourceColorPsionic, "resourceColorPsionic", Hud.TMResourcePalette.DefaultPsionic);
            ExposeResourceColor(ref this.resourceColorHate, "resourceColorHate", Hud.TMResourcePalette.DefaultHate);
            ExposeResourceColor(ref this.resourceColorBlood, "resourceColorBlood", Hud.TMResourcePalette.DefaultBlood);
            ExposeResourceColor(ref this.resourceColorChi, "resourceColorChi", Hud.TMResourcePalette.DefaultChi);
            ExposeResourceColor(ref this.resourceColorLight, "resourceColorLight", Hud.TMResourcePalette.DefaultLight);
            ExposeResourceColor(ref this.resourceColorSpiritOfLight, "resourceColorSpiritOfLight", Hud.TMResourcePalette.DefaultSpiritOfLight);
            ExposeResourceColor(ref this.resourceColorSpirit, "resourceColorSpirit", Hud.TMResourcePalette.DefaultSpirit);
            ExposeResourceColor(ref this.resourceColorHerbs, "resourceColorHerbs", Hud.TMResourcePalette.DefaultHerbs);
            ExposeResourceColor(ref this.resourceColorNecrotic, "resourceColorNecrotic", Hud.TMResourcePalette.DefaultNecrotic);
            Scribe_Values.Look(ref mechaGolemMedievalResearch, "mechaGolemMedievalResearch", false);
        }
    }
}
