using System.Collections.Generic;
using System.Reflection;
using System.Xml;
using Verse;

namespace TorannMagic.ModOptions
{
    // Options for the extended golems, Golemancer brands and spell bar. Saved inside RoM's Settings (Scribe_Deep "extended").
    // Defaults keep the features as shipped. Turning a feature off hides it (bills, build menu, casting); nothing is deleted.
    public class ExtendedSettings : IExposable
    {
        private static readonly ExtendedSettings Defaults = new ExtendedSettings();
        public static ExtendedSettings Get => Settings.Instance?.extended ?? Defaults;

        // New golems and golem features
        public bool ghostGolem = true;
        public bool magicSphere = true;
        public bool wardSphere = true;
        public bool manaSphere = true;
        public bool chargingSphere = true;
        public bool crabHauler = true;
        public bool crabCarapaces = true;
        public bool boneGolem = true;
        public bool golemEnchanting = true;
        public bool woodGolemAxe = true;
        public bool manaConcentrator = true;
        public bool runeplateSet = true;

        // Golem behavior and balance
        public bool golemExtraLabor = true;          // read at load (XML patch): needs a restart
        public bool golemRestIdleDefault = true;
        public float golemIdleSeconds = 10f;
        public bool golemEnergyGizmo = true;
        public bool golemCaravanWake = true;
        public float stoneParryChance = 0.35f;
        public float stoneParryReduction = 0.5f;
        public float stoneCounterChance = 0.25f;
        public bool energyCoreRecipe = false;        // off by default: cores come from trade, quests and events
        public float energyCoreRegen = 10f;
        public float energyCoreCapacity = 2f;
        public float concentratorBonus = 0.5f;
        public int concentratorMaxPerMap = 2;
        public float crabCaravanCapacity = 350f;
        public float crabPylonRegain = 0.5f;         // share of basic upkeep, per pylon
        public float enchantStrength = 1f;

        // Golemancer brands
        public bool meleeBrand = true;
        public float meleeBrandStrength = 1f;
        public float meleeBrandHitCap = 0.7f;
        public float meleeBrandDodgeCap = 0.7f;
        public float meleeBrandOtherCap = 0.7f;      // any other stat in the brand's list (e.g. VMM parry/counter)
        public bool arcaneBrand = true;
        public float arcaneBrandStrength = 1f;
        public float arcaneBrandCap = 1f;

        // Brand and spell bar QoL
        public bool battleBranding = true;
        public bool battleBrandingDefaultOn = false;
        public float brandMinRegen = 0.2f;
        public bool brandRegenGuardManual = true;
        public float brandManaReserve = 0.2f;
        public bool brandAutoDispel = true;
        public float brandAutoDispelHours = 1f;
        public bool brandMagicUse = true;
        public int spellBarRecent = 3;
        public bool spellBarStartExpanded = false;

        // Golemancer start (Exiled Golemancer scenario, Arcane Aristocracy ideoligion)
        public bool exiledGolemancerScenario = true;     // needs a restart
        public bool arcaneAristocracyAutoPick = false;   // opt-in only: never silently overwrite the player's chosen ideoligion
        public bool arcaneAristocracyForAI = true;       // needs a restart

        public void ExposeData()
        {
            Scribe_Values.Look(ref ghostGolem, "ghostGolem", true);
            Scribe_Values.Look(ref magicSphere, "magicSphere", true);
            Scribe_Values.Look(ref wardSphere, "wardSphere", true);
            Scribe_Values.Look(ref manaSphere, "manaSphere", true);
            Scribe_Values.Look(ref chargingSphere, "chargingSphere", true);
            Scribe_Values.Look(ref crabHauler, "crabHauler", true);
            Scribe_Values.Look(ref crabCarapaces, "crabCarapaces", true);
            Scribe_Values.Look(ref boneGolem, "boneGolem", true);
            Scribe_Values.Look(ref golemEnchanting, "golemEnchanting", true);
            Scribe_Values.Look(ref woodGolemAxe, "woodGolemAxe", true);
            Scribe_Values.Look(ref manaConcentrator, "manaConcentrator", true);
            Scribe_Values.Look(ref runeplateSet, "runeplateSet", true);

            Scribe_Values.Look(ref golemExtraLabor, "golemExtraLabor", true);
            Scribe_Values.Look(ref golemRestIdleDefault, "golemRestIdleDefault", true);
            Scribe_Values.Look(ref golemIdleSeconds, "golemIdleSeconds", 10f);
            Scribe_Values.Look(ref golemEnergyGizmo, "golemEnergyGizmo", true);
            Scribe_Values.Look(ref golemCaravanWake, "golemCaravanWake", true);
            Scribe_Values.Look(ref stoneParryChance, "stoneParryChance", 0.35f);
            Scribe_Values.Look(ref stoneParryReduction, "stoneParryReduction", 0.5f);
            Scribe_Values.Look(ref stoneCounterChance, "stoneCounterChance", 0.25f);
            Scribe_Values.Look(ref energyCoreRecipe, "energyCoreRecipe", false);
            Scribe_Values.Look(ref energyCoreRegen, "energyCoreRegen", 10f);
            Scribe_Values.Look(ref energyCoreCapacity, "energyCoreCapacity", 2f);
            Scribe_Values.Look(ref concentratorBonus, "concentratorBonus", 0.5f);
            Scribe_Values.Look(ref concentratorMaxPerMap, "concentratorMaxPerMap", 2);
            Scribe_Values.Look(ref crabCaravanCapacity, "crabCaravanCapacity", 350f);
            Scribe_Values.Look(ref crabPylonRegain, "crabPylonRegain", 0.5f);
            Scribe_Values.Look(ref enchantStrength, "enchantStrength", 1f);

            Scribe_Values.Look(ref meleeBrand, "meleeBrand", true);
            Scribe_Values.Look(ref meleeBrandStrength, "meleeBrandStrength", 1f);
            Scribe_Values.Look(ref meleeBrandHitCap, "meleeBrandHitCap", 0.7f);
            Scribe_Values.Look(ref meleeBrandDodgeCap, "meleeBrandDodgeCap", 0.7f);
            Scribe_Values.Look(ref meleeBrandOtherCap, "meleeBrandOtherCap", 0.7f);
            Scribe_Values.Look(ref arcaneBrand, "arcaneBrand", true);
            Scribe_Values.Look(ref arcaneBrandStrength, "arcaneBrandStrength", 1f);
            Scribe_Values.Look(ref arcaneBrandCap, "arcaneBrandCap", 1f);

            Scribe_Values.Look(ref battleBranding, "battleBranding", true);
            Scribe_Values.Look(ref battleBrandingDefaultOn, "battleBrandingDefaultOn", false);
            Scribe_Values.Look(ref brandMinRegen, "brandMinRegen", 0.2f);
            Scribe_Values.Look(ref brandRegenGuardManual, "brandRegenGuardManual", true);
            Scribe_Values.Look(ref brandManaReserve, "brandManaReserve", 0.2f);
            Scribe_Values.Look(ref brandAutoDispel, "brandAutoDispel", true);
            Scribe_Values.Look(ref brandAutoDispelHours, "brandAutoDispelHours", 1f);
            Scribe_Values.Look(ref brandMagicUse, "brandMagicUse", true);
            Scribe_Values.Look(ref spellBarRecent, "spellBarRecent", 3);
            Scribe_Values.Look(ref spellBarStartExpanded, "spellBarStartExpanded", false);

            Scribe_Values.Look(ref exiledGolemancerScenario, "exiledGolemancerScenario", true);
            Scribe_Values.Look(ref arcaneAristocracyAutoPick, "arcaneAristocracyAutoPick", false);
            Scribe_Values.Look(ref arcaneAristocracyForAI, "arcaneAristocracyForAI", true);
        }
    }

    // Applies <match> only when a bool field of ExtendedSettings or Settings is on (or off, with <whenOff>true</whenOff>).
    // Patches run after mod settings are loaded, so a change needs a restart.
    public class PatchOperationExtendedSetting : PatchOperation
    {
        // filled from XML
        private string setting = null;
        private bool whenOff = false;
        private PatchOperation match = null;

        protected override bool ApplyWorker(XmlDocument xml)
        {
            object owner = ExtendedSettings.Get;
            FieldInfo f = typeof(ExtendedSettings).GetField(setting ?? "", BindingFlags.Public | BindingFlags.Instance);
            if (f == null)
            {
                owner = Settings.Instance;
                f = typeof(Settings).GetField(setting ?? "", BindingFlags.Public | BindingFlags.Instance);
            }
            if (f == null || f.FieldType != typeof(bool))
            {
                Log.Error("[RWoM] PatchOperationExtendedSetting: unknown setting '" + setting + "'.");
                return false;
            }
            bool on = owner != null && (bool)f.GetValue(owner);
            if (on == whenOff || match == null) return true;
            return match.Apply(xml);
        }
    }

    // Applies <match> unless every mod in <packageIds> is active.
    public class PatchOperationUnlessModsActive : PatchOperation
    {
        // filled from XML
        private List<string> packageIds = null;
        private PatchOperation match = null;

        protected override bool ApplyWorker(XmlDocument xml)
        {
            if (match == null) return true;
            if (!packageIds.NullOrEmpty() && packageIds.TrueForAll(id => ModLister.GetActiveModWithIdentifier(id, true) != null)) return true;
            return match.Apply(xml);
        }
    }

    // Replaces the def's description with a Keyed text. Def translations are loaded after the patches, so a description
    // set by a patch shows only in English.
    public class KeyedDescription : DefModExtension
    {
        // filled from XML
        private string key = null;

        public override void ResolveReferences(Def parentDef)
        {
            base.ResolveReferences(parentDef);
            if (!key.NullOrEmpty()) parentDef.description = key.Translate();
        }
    }
}
