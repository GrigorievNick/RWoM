using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using Verse;
using RimWorld;

namespace TorannMagic.TMDefs
{
    /// <summary>
    /// Autocast defaults for every learned power that LoadLegacyClassAutocast does
    /// not already cover. With a TM_Autocast assigned, the per-pawn autocast toggle
    /// works for all spells (player side) and combat spells become available to AI
    /// casters (AIUsable). Utility spells are intentionally AIUsable=false: they are
    /// defined so players can toggle them, but NPCs never auto-cast map travel,
    /// weather control, transforms or base-building powers.
    /// </summary>
    public static class TM_AutocastDefaults
    {
        private static readonly Dictionary<string, TM_Autocast> cache = new Dictionary<string, TM_Autocast>(512);

        // Heal/regen/cure: cast on nearby injured allies (and self), drafted or not.
        private static readonly HashSet<string> HealAllies = new HashSet<string>
        {
            "TM_AdvancedHeal", "TM_Heal", "TM_HealingCircle", "TM_Regenerate", "TM_SpellMending",
            "TM_CureDisease", "TM_RegrowLimb", "TM_RayofHope", "TM_P_RayofHope", "TM_Purify",
            "TM_FirstAid", "TM_Herbalist", "TM_SoothingBalm", "TM_InnerHealing", "TM_Elixir"
        };

        // Combat self-buffs: enable whenever combat starts.
        private static readonly HashSet<string> SelfBuff = new HashSet<string>
        {
            "TM_Shield", "TM_ManaShield", "TM_Blur", "TM_HeatShield", "TM_Stoneskin", "TM_Overdrive",
            "TM_BlankMind", "TM_BattleHymn", "TM_BloodGift", "TM_EnchantedAura",
            "TM_EnchantedBody", "TM_Invisibility", "TM_TechnoShield", "TM_TechnoWeapon",
            "TM_TechnoBit", "TM_ChargeBattery", "TM_NanoStimulant", "TM_ChaosTradition", "TM_AMP",
            "TM_Prediction", "TM_BardTraining", "TM_BowTraining", "TM_BladeArt", "TM_BladeFocus",
            "TM_FightersFocus", "TM_Fortitude", "TM_ThickSkin", "TM_CQC", "TM_BurningFury",
            "TM_HoldTheLine", "TM_StayAlert", "TM_Sprint", "TM_MindOverBody",
            "TM_PsionicAugmentation", "TM_Shroud", "TM_SniperFocus", "TM_Legion", "TM_TigerStrike",
            "TM_VeilOfShadows", "TM_SpiritOfLight", "TM_TimeMark", "TM_Totems", "TM_Whirlwind",
            "TM_SeismicSlash", "TM_TempestStrike", "TM_SigilSurge", "TM_ValiantCharge", "TM_PhaseStrike",
            "TM_PsionicDash", "TM_Sprint"
        };

        // Conjurations: summon the fight to help, then engage.
        private static readonly HashSet<string> SummonAlly = new HashSet<string>
        {
            "TM_SummonDemon", "TM_SummonElemental", "TM_SummonExplosive", "TM_SummonMinion",
            "TM_SummonPoppi", "TM_SummonPylon", "TM_SpiritWolves", "TM_Golemancy", "TM_Sentinel",
            "TM_TechnoTurret", "TM_EarthSprites", "TM_LivingWall", "TM_GuardianSpirit"
        };

        // Splash damage: worth it when several enemies cluster up.
        private static readonly HashSet<string> DamageAoE = new HashSet<string>
        {
            "TM_LightningStorm", "TM_Sunfire", "TM_LightBurst", "TM_SmokeCloud", "TM_SpiritStorm",
            "TM_PsionicStorm", "TM_PsionicBlast", "TM_ArrowStorm", "TM_WaveOfFear"
        };

        // Corpse-targeting powers: cast at nearby corpses regardless of faction.
        private static readonly HashSet<string> CorpseTarget = new HashSet<string>
        {
            "TM_ConsumeCorpse", "TM_CorpseExplosion"
        };

        // Map travel, weather, transforms, base powers: player toggles only, never AI.
        private static readonly HashSet<string> UtilityNoAI = new HashSet<string>
        {
            "TM_Flight", "TM_Teleport", "TM_Blink", "TM_Recall", "TM_LightSkip", "TM_LightSkipMass",
            "TM_LightSkipGlobal", "TM_Polymorph", "TM_Shapeshift", "TM_ShapeshiftDW", "TM_LichForm",
            "TM_Rainmaker", "TM_FertileLands", "TM_DryGround",
            "TM_WetGround", "TM_Extinguish", "TM_MageLight", "TM_Sunlight", "TM_Heater", "TM_Cooler",
            "TM_PowerNode", "TM_LightningTrap", "TM_PoisonTrap", "TM_RuneCarving", "TM_EnchantWeapon",
            "TM_EnchanterStone", "TM_Resurrection", "TM_Transmutate", "TM_ShadowWalk", "TM_Entertain",
            "TM_TeachMagic", "TM_TeachMight", "TM_WandererCraft", "TM_WayfarerCraft", "TM_Soothe",
            "TM_SootheAnimal", "TM_TransferMana", "TM_ChronostaticField", "TM_Mimic", "TM_Possess",
            "TM_Disguise", "TM_Transpose", "TM_MoveOut", "TM_StrongBack", "TM_FieldTraining",
            "TM_RangerTraining", "TM_ShadowSlayer",
            "TM_Meditate", "TM_BriarPatch", "TM_FoldReality", "TM_AnimalFriend", "TM_CallAnimalsSkill", "TM_BestowMight",
            "TM_Inspire", "TM_Dominate"
        };

        // Destructive location spells have no safe automatic target policy. Summon
        // requires a designated thing, not a generic self target. Brands are
        // semi-permanent upkeep links between two specific pawns — autocasting one
        // onto a random passerby (prisoner, ally, colonist) drains the caster's
        // mana and misplaces a permanent effect, so they are cast on purpose only.
        // Saved AC settings cannot override this admission rule.
        private static readonly HashSet<string> NoAutocast = new HashSet<string>
        {
            "TM_Summon", "TM_Meteor", "TM_OrbitalStrike", "TM_SpiritOfLight",
            // Placement requires a player-chosen cell; generic self/enemy targets cannot define it.
            "TM_PoisonTrap", "TM_RangerSafeTrail",
            // The wall requires two player-chosen endpoints.
            "TM_Refraction",
            "TM_Branding", "TM_SiphonBrand", "TM_FitnessBrand", "TM_EmotionBrand",
            "TM_VitalityBrand", "TM_ProtectionBrand", "TM_AwarenessBrand", "TM_DispelBranding"
        };

        // Maintained/toggle powers: casting an active one dispels it, so a pawn
        // autocasting them would switch its own buffs off mid-fight (player report:
        // Enchanted Body, Arcanist's Shadow, and the commander auras which flipped
        // themselves off as soon as their icon cooldown expired — the toggle verb
        // enables autocast, the generic loop recast the toggle and dispelled the
        // aura). Per the autocast policy these stay manual only — autocast belongs
        // on instant abilities without an off state. Never autocast them even if a
        // legacy XML config appears.
        private static readonly HashSet<string> MaintainedNoAutocast = new HashSet<string>
        {
            "TM_AnimalFriend", "TM_Shadow", "TM_RayofHope", "TM_Soothe", "TM_P_RayofHope",
            "TM_BattleHymn", "TM_BladeFocus", "TM_Blur", "TM_BurningFury", "TM_ChaosTradition",
            "TM_CommanderAura", "TM_ProvisionerAura", "TM_TaskMasterAura",
            "TM_EnchantedAura", "TM_EnchantedBody", "TM_Entertain", "TM_FightersFocus",
            "TM_GearRepair", "TM_HeatShield", "TM_HeavyBlow", "TM_InnerHealing", "TM_Invisibility",
            "TM_MageLight", "TM_ManaShield", "TM_Prediction", "TM_ReverseTime", "TM_SniperFocus",
            "TM_SoulBond", "TM_Sprint", "TM_Stoneskin", "TM_StrongBack", "TM_ThickSkin",
            "TM_SuppressiveAura", "TM_Nightshade", "TM_SpiritOfLight"
        };

        private static readonly HashSet<string> TacticalCombatMobility = new HashSet<string>
        {
            "TM_Blink", "TM_ShadowWalk", "TM_Transpose", "TM_FoldReality"
        };

        private static readonly HashSet<string> StrategicNonCombatManual = new HashSet<string>
        {
            "TM_Summon", "TM_PoisonTrap", "TM_RangerSafeTrail",
            "TM_Branding", "TM_SiphonBrand", "TM_FitnessBrand", "TM_EmotionBrand",
            "TM_VitalityBrand", "TM_ProtectionBrand", "TM_AwarenessBrand", "TM_DispelBranding",
            "TM_Golemancy", "TM_CreateGolem"
        };

        public static bool IsNonCombatForCooldown(TMAbilityDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return true;
            string baseName = BaseName(def.defName);
            if (MaintainedNoAutocast.Contains(baseName)) return true;
            if (StrategicNonCombatManual.Contains(baseName)) return true;
            if (UtilityNoAI.Contains(baseName) && !TacticalCombatMobility.Contains(baseName)) return true;
            return false;
        }

        public static bool IsManualOnly(TMAbilityDef def)
        {
            return def != null && NoAutocast.Contains(BaseName(def.defName));
        }

        public static bool NeverAutocast(TMAbilityDef def)
        {
            return def != null && MaintainedNoAutocast.Contains(BaseName(def.defName));
        }

        // Maintained powers use recasting as an off switch, not an automatic
        // repeat command. Their gizmos must not offer an ineffective checkbox.
        public static bool CanConfigureAutocast(TMAbilityDef def)
            => def != null && !IsManualOnly(def) && !NeverAutocast(def);

        public static bool AllowsContext(TMAbilityDef def, AbilityContext context)
        {
            return context != AbilityContext.AI || !IsManualOnly(def);
        }

        public static TM_Autocast For(TMAbilityDef def, bool mightUser)
        {
            if (def == null)
            {
                return null;
            }
            string baseName = BaseName(def.defName);
            string key = baseName + (mightUser ? "|M" : "|G");
            TM_Autocast ac;
            if (cache.TryGetValue(key, out ac))
            {
                return ac;
            }
            ac = Build(def, baseName, mightUser);
            cache.Add(key, ac);
            return ac;
        }

        // Powers are classified by their base def: level variants share the tree.
        internal static string BaseName(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return string.Empty;
            if (defName.EndsWith("_III")) return defName.Substring(0, defName.Length - 4);
            if (defName.EndsWith("_II")) return defName.Substring(0, defName.Length - 3);
            if (defName.EndsWith("_I")) return defName.Substring(0, defName.Length - 2);
            return defName;
        }

        public static string CanonicalFamilyStem(AbilityUser.AbilityDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName))
                return string.Empty;

            if (def is TMAbilityDef tm && tm.MainVerb is VerbProperties_Ability vp
                && vp.abilityDef != null && !string.IsNullOrEmpty(vp.abilityDef.defName))
            {
                string verbStem = BaseName(vp.abilityDef.defName);
                string ownStem = BaseName(def.defName);
                // Kure's RWoM convention: rank-0 def is e.g. TM_MedigelWB or TM_YukikazeB while MainVerb.abilityDef is TM_MedigelW / TM_Yukikaze
                if (ownStem.Length == verbStem.Length + 1 && ownStem.EndsWith("B", StringComparison.Ordinal) && ownStem.StartsWith(verbStem, StringComparison.Ordinal))
                    return verbStem;
            }
            return BaseName(def.defName);
        }

        public static bool MatchesPowerFamily(IList<AbilityUser.AbilityDef> powerDefs, AbilityUser.AbilityDef primaryDef, TMAbilityDef candidate)
        {
            if (candidate == null) return false;
            if (powerDefs != null)
            {
                for (int i = 0; i < powerDefs.Count; i++)
                {
                    if (powerDefs[i] == candidate)
                        return true;
                }
            }

            string candStem = CanonicalFamilyStem(candidate);
            if (string.IsNullOrEmpty(candStem)) return false;

            if (primaryDef != null)
            {
                string primStem = CanonicalFamilyStem(primaryDef);
                if (string.Equals(primStem, candStem, StringComparison.Ordinal))
                    return true;
                if (primStem.Length == candStem.Length + 1 && primStem.EndsWith("B", StringComparison.Ordinal) && primStem.StartsWith(candStem, StringComparison.Ordinal))
                    return true;
            }

            if (powerDefs != null && powerDefs.Count > 0 && powerDefs[0] != null)
            {
                string rank0Stem = CanonicalFamilyStem(powerDefs[0]);
                if (string.Equals(rank0Stem, candStem, StringComparison.Ordinal))
                    return true;
                if (powerDefs.Count > 1 && powerDefs[1] != null)
                {
                    string rank1Stem = BaseName(powerDefs[1].defName);
                    if (string.Equals(rank1Stem, candStem, StringComparison.Ordinal))
                        return true;
                }
            }

            return false;
        }

        public static bool SameRuntimeRankAbility(TMAbilityDef expected, AbilityUser.AbilityDef actual)
        {
            if (expected == null || actual == null) return false;
            if (ReferenceEquals(expected, actual)) return true;

            AbilityUser.AbilityDef expVerbAb = (expected.MainVerb as VerbProperties_Ability)?.abilityDef;
            if (expVerbAb == actual) return true;

            if (actual is TMAbilityDef actualTm)
            {
                AbilityUser.AbilityDef actVerbAb = (actualTm.MainVerb as VerbProperties_Ability)?.abilityDef;
                if (actVerbAb == expected || (expVerbAb != null && actVerbAb == expVerbAb))
                    return true;
            }
            return false;
        }

        public static bool DescriptionMentionsAutocast(TMAbilityDef def)
        {
            string desc = def?.description;
            if (string.IsNullOrEmpty(desc)) return false;
            return desc.IndexOf("autocast", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("auto-cast", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("auto cast", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("автоприменен", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("автокаст", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("自动施放", StringComparison.Ordinal) >= 0
                || desc.IndexOf("自動使用", StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// Repairs custom/addon powers whose ability description explicitly promises Autocast behavior,
        /// yet whose TM_CustomPowerDef XML omitted &lt;autocasting&gt; (inheriting type=Null from ParentName="CustomPower")
        /// or left both drafted=false and undrafted=false. Leaves deliberate Null policies untouched when description makes no autocast promise.
        /// </summary>
        public static TM_Autocast RepairIfDescriptionPromisesAutocast(TMAbilityDef def, TM_Autocast cfg, bool mightUser)
        {
            if (def == null || !CanConfigureAutocast(def) || !DescriptionMentionsAutocast(def))
                return cfg;

            string desc = def.description ?? string.Empty;
            bool mentionsUndrafted = desc.IndexOf("undrafted", StringComparison.OrdinalIgnoreCase) >= 0
                || desc.IndexOf("не призван", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isViolent = (def.MainVerb as VerbProperties_Ability)?.isViolent == true;

            if (cfg == null || cfg.type == AutocastType.Null)
            {
                TM_Autocast built = For(def, mightUser).CopyForOwner();
                if (mentionsUndrafted)
                    built.undrafted = true;
                return built;
            }

            if (!cfg.drafted && !cfg.undrafted)
            {
                TM_Autocast repaired = cfg.CopyForOwner();
                repaired.mightUser |= mightUser;
                repaired.magicUser |= !mightUser;
                if (mentionsUndrafted || !isViolent)
                    repaired.undrafted = true;
                if (!mentionsUndrafted || isViolent)
                    repaired.drafted = true;
                return repaired;
            }

            return cfg;
        }

        private static TM_Autocast Build(TMAbilityDef def, string baseName, bool mightUser)
        {
            TM_Autocast ac = new TM_Autocast
            {
                mightUser = mightUser,
                magicUser = !mightUser,
                targetType = "Pawn",
                includeSelf = false
            };

            if (NoAutocast.Contains(baseName) || MaintainedNoAutocast.Contains(baseName))
            {
                // type Null: the autocast toggle is not offered and every
                // autocast loop skips the power
                return new TM_Autocast
                {
                    type = AutocastType.Null,
                    mightUser = mightUser,
                    magicUser = !mightUser
                };
            }
            if (baseName == "TM_BloodShield")
            {
                ac.type = AutocastType.OnNearby;
                ac.drafted = true;
                ac.undrafted = false;
                ac.AIUsable = true;
                ac.targetFriendly = true;
                ac.targetNeutral = false;
                ac.targetEnemy = false;
                ac.targetNoFaction = false;
                ac.includeSelf = false;
                ac.maxRange = 30f;
                ac.advancedConditionDefs = new List<string> { "TM_BelowMaxHealth" };
            }
            else if (baseName == "TM_PsychicShock")
            {
                ac.type = AutocastType.OnSelf;
                ac.drafted = true;
                ac.undrafted = false;
                ac.AIUsable = true;
                ac.includeSelf = true;
                ac.targetNeutral = false;
                ac.targetNoFaction = false;
            }
            else if (baseName == "TM_Lullaby")
            {
                ac.type = AutocastType.OnNearby;
                ac.drafted = true;
                ac.undrafted = false;
                ac.AIUsable = true;
                ac.targetEnemy = true;
                ac.targetNeutral = false;
                ac.targetFriendly = false;
                ac.targetNoFaction = false;
                ac.requiresLoS = true;
                ac.maxRange = def.MainVerb.range;
            }
            else if (HealAllies.Contains(baseName))
            {
                ac.type = AutocastType.OnNearby;
                ac.drafted = true;
                ac.undrafted = true;
                ac.requiresLoS = true;
                ac.AIUsable = true;
                ac.includeSelf = true;
                ac.targetFriendly = true;
                ac.targetNeutral = false;
                ac.targetEnemy = false;
                ac.targetNoFaction = false;
                ac.minRange = 0f;
                ac.maxRange = 30f;
                ac.advancedConditionDefs = baseName == "TM_CureDisease" ? null : new List<string> { "TM_BelowMaxHealth" };
            }
            else if (SummonAlly.Contains(baseName))
            {
                ac.type = AutocastType.OnSelf;
                ac.drafted = true;
                ac.undrafted = false;
                ac.AIUsable = true;
            }
            else if (SelfBuff.Contains(baseName))
            {
                ac.type = AutocastType.OnSelf;
                ac.drafted = true;
                ac.undrafted = false;
                ac.AIUsable = true;
            }
            else if (CorpseTarget.Contains(baseName))
            {
                ac.type = AutocastType.OnNearby;
                ac.targetType = "Corpse";
                ac.drafted = true;
                ac.undrafted = false;
                ac.requiresLoS = false;
                ac.AIUsable = true;
                ac.targetNeutral = true;
                ac.targetEnemy = true;
                ac.targetFriendly = true;
                ac.targetNoFaction = true;
                ac.minRange = 0f;
                ac.maxRange = 30f;
            }
            else if (DamageAoE.Contains(baseName))
            {
                ac.type = AutocastType.OnNearby;
                ac.drafted = true;
                ac.undrafted = false;
                ac.requiresLoS = true;
                ac.AIUsable = true;
                ac.targetEnemy = true;
                ac.targetNeutral = false;
                ac.targetFriendly = false;
                ac.targetNoFaction = false;
                ac.minRange = 4f;
                ac.maxRange = 40f;
                ac.advancedConditionDefs = new List<string> { "TM_3EnemiesWithin6Cells" };
            }
            else if (baseName == "TM_Extinguish")
            {
                ac.type = AutocastType.OnCell;
                ac.targetType = "LocalTargetInfo";
                ac.drafted = true;
                ac.undrafted = true;
                ac.AIUsable = false;
                ac.targetFriendly = true;
                ac.targetNeutral = true;
                ac.targetEnemy = true;
                ac.targetNoFaction = true;
                ac.includeSelf = true;
                ac.requiresLoS = true;
                ac.maxRange = def.MainVerb != null && def.MainVerb.range > 0f ? def.MainVerb.range : 35f;
            }
            else if (UtilityNoAI.Contains(baseName))
            {
                ac.type = AutocastType.OnSelf;
                // Blink's non-null configuration exposes its travel toggle; only
                // the destination-aware evaluator may execute it.
                ac.drafted = baseName != "TM_Blink";
                ac.undrafted = true;
                ac.AIUsable = false;
            }
            else
            {
                // isViolent lives on AbilityUser.VerbProperties_Ability, not the base
                VerbProperties_Ability verb = def.MainVerb as VerbProperties_Ability;
                if (verb != null && verb.isViolent)
                {
                    // Uncatalogued combat spell: single-target enemy offense.
                    ac.type = AutocastType.OnTarget;
                    ac.drafted = true;
                    ac.undrafted = false;
                    ac.requiresLoS = true;
                    ac.AIUsable = true;
                    ac.targetEnemy = true;
                    ac.targetNeutral = false;
                    ac.targetFriendly = false;
                    ac.targetNoFaction = false;
                }
                else
                {
                    // Uncatalogued non-violent power: player-only self cast.
                    ac.type = AutocastType.OnSelf;
                    ac.drafted = true;
                    ac.undrafted = true;
                    ac.AIUsable = false;
                }
            }
            return ac;
        }
    }
}
