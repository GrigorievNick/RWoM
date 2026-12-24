using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    // Settings Hub cards for the extended golems, Golemancer brands and spell bar (values in ExtendedSettings)
    public static partial class SettingsHubDrawer
    {
        private static void XCheck(string key, string label, string tip, ref bool value, float x, float w, ref float y, string q)
            => DrawCheckbox(key, label, key + "Desc", ref value, x, w, ref y, q, false, tip);

        private static float XSlider(string key, string label, string tip, string shown, float cur, float min, float max,
            string left, string right, float roundTo, float x, float w, ref float y, string q)
            => DrawSlider(key, label, shown, key + "Desc", cur, min, max, left, right, roundTo, x, w, ref y, q, tip);

        private static string Pct(float v) => v.ToStringPercent();

        // World & Events tab, after "Golems & Colonist Bar"
        private static void DrawExtendedGolemCards(Settings s, float w, ref float y, string q)
        {
            ExtendedSettings e = s.extended ?? (s.extended = new ExtendedSettings());

            DrawCard("ext_golems", "TM_Ext_SubNewGolems", "Extended golems",
                "TM_Ext_SubNewGolemsHint", "Turning a golem off hides its workstation recipe and its bills. Golems and workstations you already have keep working.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                if (MatchesFilter(q, Tr("TM_Ext_AllOn", "Turn all on"), Tr("TM_Ext_AllOff", "Turn all off"), "golem"))
                {
                    float bw = Mathf.Min(180f, (iw - 8f) / 2f);
                    if (Widgets.ButtonText(new Rect(x + 2f, cy, bw, 26f), Tr("TM_Ext_AllOn", "Turn all on"))) SetAllGolems(e, true);
                    if (Widgets.ButtonText(new Rect(x + 8f + bw, cy, bw, 26f), Tr("TM_Ext_AllOff", "Turn all off"))) SetAllGolems(e, false);
                    cy += 32f;
                }
                XCheck("TM_Ext_GhostGolem", "Ghost golem", "Off: the ghost workstation recipe and its upgrade bills are hidden.", ref e.ghostGolem, x, iw, ref cy, q);
                XCheck("TM_Ext_MagicSphere", "Magic sphere", "Off: the magic sphere workstation recipe and its attunement and upgrade bills are hidden.", ref e.magicSphere, x, iw, ref cy, q);
                XCheck("TM_Ext_WardSphere", "Ward sphere", "Off: the ward sphere workstation recipe and its upgrade bills are hidden.", ref e.wardSphere, x, iw, ref cy, q);
                XCheck("TM_Ext_ManaSphere", "Mana sphere", "Off: the mana sphere workstation recipe and its upgrade bills are hidden.", ref e.manaSphere, x, iw, ref cy, q);
                XCheck("TM_Ext_ChargingSphere", "Mana sphere: golem charging", "Off: the charging bills are hidden, and spheres that already have the upgrade give mana again.", ref e.chargingSphere, x, iw, ref cy, q);
                XCheck("TM_Ext_CrabHauler", "Crab hauler", "Off: the crab hauler workstation recipe and its upgrade bills are hidden.", ref e.crabHauler, x, iw, ref cy, q);
                XCheck("TM_Ext_CrabCarapaces", "Crab carapaces: carrier, wing runes, mana well", "Off: these crab upgrade bills are hidden. The pylon carapace stays.", ref e.crabCarapaces, x, iw, ref cy, q);
                XCheck("TM_Ext_BoneGolem", "Bone golem", "Off: the bone golem bill and its upgrade bills are hidden. Its research stays in the tree.", ref e.boneGolem, x, iw, ref cy, q);
                XCheck("TM_Ext_GolemEnchanting", "Gem enchanting of golems", "Off: the \"enchant golem\" order is hidden. Enchantments already applied stay.", ref e.golemEnchanting, x, iw, ref cy, q);
                XCheck("TM_Ext_WoodGolemAxe", "Wood golem axe", "Off: the woodcutter's axe upgrade bill is hidden.", ref e.woodGolemAxe, x, iw, ref cy, q);
                XCheck("TM_Ext_ManaConcentrator", "Mana concentrator", "Off: the mana concentrator is hidden in the build menu. Built ones keep working.", ref e.manaConcentrator, x, iw, ref cy, q);
                XCheck("TM_Ext_Runeplate", "Runeplate armor and helm", "Off: their bills are hidden and golems get no bonus from them. Pieces already made stay and keep their armor and mana bonus.", ref e.runeplateSet, x, iw, ref cy, q);
            });

            DrawCard("ext_golem_balance", "TM_Ext_SubGolemBehavior", "Extended golems: behavior and balance",
                "TM_Ext_SubGolemBehaviorHint", "Golem labor, rest when idle, caravans, parry, energy and carrying numbers.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                XCheck("TM_Ext_GolemExtraLabor", "Stone, Maharal and flesh golems mine, haul and do basic work (needs restart)", "Off: these golems get no Mining, Hauling or BasicWorker work types after the next restart. Golems pick up the change when they next wake.", ref e.golemExtraLabor, x, iw, ref cy, q);
                XCheck("TM_Ext_GolemRestIdleDefault", "Support golems start with \"rest when idle\" on", "Off: new ghosts and spheres keep RoM's normal settings. The button still works on each golem.", ref e.golemRestIdleDefault, x, iw, ref cy, q);
                e.golemIdleSeconds = XSlider("TM_Ext_GolemIdleSeconds", "Idle time before a golem rests:", "How long a golem with \"rest when idle\" waits with nothing to do before it goes dormant.",
                    e.golemIdleSeconds.ToString("0") + " s", e.golemIdleSeconds, 5f, 60f, "5 s", "60 s", 1f, x, iw, ref cy, q);
                XCheck("TM_Ext_GolemEnergyGizmo", "Show the golem energy bar", "Off: the energy bar button on golems is hidden.", ref e.golemEnergyGizmo, x, iw, ref cy, q);
                XCheck("TM_Ext_GolemCaravanWake", "Wake dormant golems when forming a caravan", "Off: dormant golems are not woken when the caravan window opens. The warning about dormant golems stays.", ref e.golemCaravanWake, x, iw, ref cy, q);
                e.stoneParryChance = XSlider("TM_Ext_StoneParryChance", "Golem parry chance:", "Chance that a golem with melee attacks parries a melee hit from the front. 0 turns parry off.",
                    Pct(e.stoneParryChance), e.stoneParryChance, 0f, 0.75f, "0%", "75%", 0.01f, x, iw, ref cy, q);
                e.stoneParryReduction = XSlider("TM_Ext_StoneParryReduction", "Damage blocked by a parry:", "How much of a parried hit's damage is blocked.",
                    Pct(e.stoneParryReduction), e.stoneParryReduction, 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q);
                e.stoneCounterChance = XSlider("TM_Ext_StoneCounterChance", "Counterattack chance after a parry:", "Chance that a golem strikes back after a parry.",
                    Pct(e.stoneCounterChance), e.stoneCounterChance, 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q);
                XCheck("TM_Ext_EnergyCoreRecipe", "Craft golem energy cores", "Adds a smithing recipe: 100 raw magicyte and 30 steel make one golem energy core. Off: the recipe is hidden and bills already queued don't start. Existing cores keep working.", ref e.energyCoreRecipe, x, iw, ref cy, q);
                e.energyCoreRegen = XSlider("TM_Ext_EnergyCoreRegen", "Energy core recharge multiplier:", "Recharge speed of a golem with an energy core installed.",
                    "x" + e.energyCoreRegen.ToString("0.#"), e.energyCoreRegen, 1f, 20f, "x1", "x20", 0.5f, x, iw, ref cy, q);
                e.energyCoreCapacity = XSlider("TM_Ext_EnergyCoreCapacity", "Energy core capacity multiplier:", "Stored energy of a golem with an energy core installed.",
                    "x" + e.energyCoreCapacity.ToString("0.#"), e.energyCoreCapacity, 1f, 5f, "x1", "x5", 0.1f, x, iw, ref cy, q);
                e.concentratorBonus = XSlider("TM_Ext_ConcentratorBonus", "Mana concentrator recharge bonus:", "Extra workstation recharge from each active mana concentrator.",
                    "+" + Pct(e.concentratorBonus), e.concentratorBonus, 0f, 2f, "0%", "200%", 0.05f, x, iw, ref cy, q);
                e.concentratorMaxPerMap = Mathf.RoundToInt(XSlider("TM_Ext_ConcentratorMax", "Active mana concentrators per map:", "Only this many concentrators count on one map; the oldest stay active.",
                    e.concentratorMaxPerMap.ToString(), e.concentratorMaxPerMap, 1f, 5f, "1", "5", 1f, x, iw, ref cy, q));
                e.crabCaravanCapacity = XSlider("TM_Ext_CrabCapacity", "Crab hauler caravan capacity:", "How much a crab hauler carries in a caravan. A crab with the pylon carapace carries nothing.",
                    e.crabCaravanCapacity.ToString("0") + " kg", e.crabCaravanCapacity, 100f, 1000f, "100", "1000", 10f, x, iw, ref cy, q);
                e.crabPylonRegain = XSlider("TM_Ext_PylonRegain", "Pylon carapace energy regain:", "How much of the basic energy upkeep each crab hauler with a pylon carapace covers for awake golems near it. Several pylons add up, to 90% at most. 0 turns it off.",
                    Pct(e.crabPylonRegain), e.crabPylonRegain, 0f, Golems.Extended.GolemRegain.MaxShare, "0%", "90%", 0.05f, x, iw, ref cy, q);
                e.enchantStrength = XSlider("TM_Ext_EnchantStrength", "Gem enchanting strength:", "Scales every gem enchantment effect on golems. 1 = as designed.",
                    "x" + e.enchantStrength.ToString("0.0#"), e.enchantStrength, 0f, 2f, "0", "2", 0.05f, x, iw, ref cy, q);
                if (MatchesFilter(q, Tr("TM_Ext_Reset", "Reset extended options"), "golem", "brand", "default"))
                {
                    if (Widgets.ButtonText(new Rect(x + 2f, cy, Mathf.Min(220f, iw), 26f), Tr("TM_Ext_Reset", "Reset extended options")))
                        s.extended = new ExtendedSettings();
                    cy += 32f;
                }
            });

            DrawCard("ext_brands", "TM_Ext_SubBrands", "Golemancer brands",
                "TM_Ext_SubBrandsHint", "Melee and Arcane Brand strength, caps and battle branding.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                XCheck("TM_Ext_MeleeBrand", "Melee Brand", "Off: the scroll can't be made, the brand can't be cast, and brands already placed give no bonus.", ref e.meleeBrand, x, iw, ref cy, q);
                e.meleeBrandStrength = XSlider("TM_Ext_MeleeBrandStrength", "Melee Brand strength:", "Scales the bonus: brander's Melee skill x 1% x (2 + Branding level).",
                    "x" + e.meleeBrandStrength.ToString("0.0#"), e.meleeBrandStrength, 0f, 3f, "0", "3", 0.05f, x, iw, ref cy, q);
                e.meleeBrandHitCap = XSlider("TM_Ext_MeleeBrandHitCap", "Melee Brand hit chance cap:", "Highest melee hit chance bonus Melee Brand can give.",
                    Pct(e.meleeBrandHitCap), e.meleeBrandHitCap, 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q);
                e.meleeBrandDodgeCap = XSlider("TM_Ext_MeleeBrandDodgeCap", "Melee Brand dodge chance cap:", "Highest melee dodge chance bonus Melee Brand can give.",
                    Pct(e.meleeBrandDodgeCap), e.meleeBrandDodgeCap, 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q);
                if (MeleeBrandHasOtherStats())   // e.g. Vanilla Melee Modes parry/counter, added by RWOM-Integrations
                    e.meleeBrandOtherCap = XSlider("TM_Ext_MeleeBrandOtherCap", "Melee Brand cap for other stats (parry, counter):", "Cap for stats other mods add to Melee Brand, such as Vanilla Melee Modes parry and counter.",
                        Pct(e.meleeBrandOtherCap), e.meleeBrandOtherCap, 0f, 1f, "0%", "100%", 0.05f, x, iw, ref cy, q);
                XCheck("TM_Ext_ArcaneBrand", "Arcane Brand", "Off: the scroll can't be made, the brand can't be cast, and brands already placed give no bonus.", ref e.arcaneBrand, x, iw, ref cy, q);
                e.arcaneBrandStrength = XSlider("TM_Ext_ArcaneBrandStrength", "Arcane Brand strength:", "Scales the bonus: brander's Intellectual skill x 1% x (2 + Branding level).",
                    "x" + e.arcaneBrandStrength.ToString("0.0#"), e.arcaneBrandStrength, 0f, 3f, "0", "3", 0.05f, x, iw, ref cy, q);
                e.arcaneBrandCap = XSlider("TM_Ext_ArcaneBrandCap", "Arcane Brand cap:", "Highest arcane damage (and golem spell power) bonus Arcane Brand can give.",
                    "+" + Pct(e.arcaneBrandCap), e.arcaneBrandCap, 0.1f, 2f, "10%", "200%", 0.05f, x, iw, ref cy, q);
                XCheck("TM_Ext_BattleBranding", "Battle branding", "Off: no battle branding button, and drafted branders don't brand allies on their own.", ref e.battleBranding, x, iw, ref cy, q);
                XCheck("TM_Ext_BattleBrandingDefaultOn", "Battle branding starts on for new branders", "On: a colonist who knows a brand gets battle branding switched on once. You can still turn it off per pawn.", ref e.battleBrandingDefaultOn, x, iw, ref cy, q);
                e.brandMinRegen = XSlider("TM_Ext_BrandMinRegen", "Lowest mana regen a new brand may leave:", "A new brand link is refused if the brander's mana regen would drop below this. 0 turns the guard off.",
                    Pct(e.brandMinRegen), e.brandMinRegen, 0f, 0.5f, "0%", "50%", 0.01f, x, iw, ref cy, q);
                XCheck("TM_Ext_BrandRegenGuardManual", "Also apply the mana regen guard to manual brand casts", "Off: the guard only stops battle branding.", ref e.brandRegenGuardManual, x, iw, ref cy, q);
                e.brandManaReserve = XSlider("TM_Ext_BrandManaReserve", "Mana battle branding keeps in reserve:", "Battle branding stops casting below this much mana.",
                    Pct(e.brandManaReserve), e.brandManaReserve, 0f, 0.8f, "0%", "80%", 0.01f, x, iw, ref cy, q);
                XCheck("TM_Ext_BrandAutoDispel", "Dispel brands when brander and target are apart", "Off: brands stay when brander and target are on different maps.", ref e.brandAutoDispel, x, iw, ref cy, q);
                e.brandAutoDispelHours = XSlider("TM_Ext_BrandAutoDispelHours", "Dispel after being apart for:", "In-game hours apart before a brand is dispelled.",
                    e.brandAutoDispelHours.ToString("0.#") + " h", e.brandAutoDispelHours, 0.5f, 24f, "0.5 h", "24 h", 0.5f, x, iw, ref cy, q);
                XCheck("TM_Ext_BrandMagicUse", "A live brand counts as magic use (precepts)", "Off: placed brands don't satisfy the magic use precepts.", ref e.brandMagicUse, x, iw, ref cy, q);
            });

            DrawCard("ext_start", "TM_Ext_SubStart", "Golemancer start",
                "TM_Ext_SubStartHint", "The Exiled Golemancer scenario and the Arcane Aristocracy ideoligion.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                XCheck("TM_Ext_ExiledGolemancer", "Exiled Golemancer scenario (needs restart)", "Off: the scenario is not listed when you start a new game. Games started with it still load.", ref e.exiledGolemancerScenario, x, iw, ref cy, q);
                XCheck("TM_Ext_AristocracyAutoPick", "Exiled Golemancer starts with an Arcane Aristocracy ideoligion", "Off: the Exiled Golemancer start keeps the ideoligion you chose. Needs the Ideology DLC.", ref e.arcaneAristocracyAutoPick, x, iw, ref cy, q);
                XCheck("TM_Ext_AristocracyForAI", "Random ideoligions may use Arcane Aristocracy (needs restart)", "Off: generated ideoligions (other factions, random player ideoligions) never pick the meme. You can still choose it yourself. Needs the Ideology DLC.", ref e.arcaneAristocracyForAI, x, iw, ref cy, q);
            });
        }

        // Visuals & UI tab, after "HUD, Icons & Windows"
        private static void DrawExtendedSpellBarCard(Settings s, float w, ref float y, string q)
        {
            ExtendedSettings e = s.extended ?? (s.extended = new ExtendedSettings());
            DrawCard("ext_spellbar", "TM_Ext_SubSpellBar", "Spell bar",
                "TM_Ext_SubSpellBarHint", "How the collapsible spell bar behaves. Turn it on or off under HUD, Icons & Windows.",
                w, ref y, q, (float x, float iw, ref float cy) =>
            {
                e.spellBarRecent = Mathf.RoundToInt(XSlider("TM_Ext_SpellBarRecent", "Recent spells kept visible:", "How many recently cast spells stay visible while the bar is collapsed.",
                    e.spellBarRecent.ToString(), e.spellBarRecent, 1f, 8f, "1", "8", 1f, x, iw, ref cy, q));
                XCheck("TM_Ext_SpellBarStartExpanded", "Spell bar starts expanded", "On: each pawn's spell bar starts expanded the first time. The button still switches it.", ref e.spellBarStartExpanded, x, iw, ref cy, q);
            });
        }

        private static bool MeleeBrandHasOtherStats()
        {
            var ext = DefDatabase<HediffDef>.GetNamedSilentFail("TM_MeleeBrandHD")?.GetModExtension<Golems.Extended.MeleeBrandExtension>();
            return ext?.stats != null && ext.stats.Count > 2;
        }

        private static void SetAllGolems(ExtendedSettings e, bool on)
        {
            e.ghostGolem = e.magicSphere = e.wardSphere = e.manaSphere = e.chargingSphere = e.crabHauler = e.crabCarapaces = on;
            e.boneGolem = e.golemEnchanting = e.woodGolemAxe = e.manaConcentrator = e.runeplateSet = on;
        }
    }
}
