using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.DLC
{
    /// <summary>
    /// Extensible bridge for Deep Storage / IThingHolder storage containers so Golem 1-click ordering
    /// and Magic Circle megaprojects count and consume resources stored inside multi-stack containers.
    /// </summary>
    public static class TM_MapStorageBridge
    {
        private static readonly List<Func<Building, bool>> customStoragePredicates = new List<Func<Building, bool>>();

        public static void RegisterContainerPredicate(Func<Building, bool> predicate)
        {
            if (predicate != null && !customStoragePredicates.Contains(predicate))
                customStoragePredicates.Add(predicate);
        }

        public static bool IsStorageContainer(Building b)
        {
            if (b == null || b.Destroyed || !b.Spawned) return false;
            if ((b as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden == true) return false;
            if (b is Building_Grave || b is Building_Casket || b is Building_GeneExtractor || b is Building_GrowthVat)
                return false;
            if (b is Building_Storage && b is IThingHolder) return true;
            for (int i = 0; i < customStoragePredicates.Count; i++)
            {
                try
                {
                    if (customStoragePredicates[i](b)) return true;
                }
                catch { }
            }
            return false;
        }

        public static int CountStoredInContainers(Map map, ThingDef def, ThingFilter filter = null)
        {
            if (map?.listerBuildings?.allBuildingsColonist == null || (def == null && filter == null))
                return 0;

            int total = 0;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            var buffer = new List<Thing>();
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!IsStorageContainer(b)) continue;
                buffer.Clear();
                if (b is IThingHolder holder)
                    ThingOwnerUtility.GetAllThingsRecursively(holder, buffer, allowUnreal: false);
                else
                {
                    var comps = (b as ThingWithComps)?.AllComps;
                    if (comps != null)
                    {
                        for (int c = 0; c < comps.Count; c++)
                            if (comps[c] is IThingHolder ch)
                                ThingOwnerUtility.GetAllThingsRecursively(ch, buffer, allowUnreal: false);
                    }
                }

                for (int tIdx = 0; tIdx < buffer.Count; tIdx++)
                {
                    Thing t = buffer[tIdx];
                    if (t == null || t.Destroyed || t.Spawned || t.def == null) continue;
                    if (def != null && t.def != def) continue;
                    if (filter != null && !filter.AllowedThingDefs.Contains(t.def) && !filter.Allows(t.def)) continue;
                    total += Mathf.Max(1, t.stackCount);
                }
            }
            return total;
        }

        public static int ConsumeFromContainers(Map map, ThingDef def, int countNeeded)
        {
            if (countNeeded <= 0 || map?.listerBuildings?.allBuildingsColonist == null || def == null)
                return 0;

            int consumed = 0;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            var buffer = new List<Thing>();
            for (int i = 0; i < buildings.Count && consumed < countNeeded; i++)
            {
                Building b = buildings[i];
                if (!IsStorageContainer(b)) continue;
                buffer.Clear();
                if (b is IThingHolder holder)
                    ThingOwnerUtility.GetAllThingsRecursively(holder, buffer, allowUnreal: false);
                else
                {
                    var comps = (b as ThingWithComps)?.AllComps;
                    if (comps != null)
                    {
                        for (int c = 0; c < comps.Count; c++)
                            if (comps[c] is IThingHolder ch)
                                ThingOwnerUtility.GetAllThingsRecursively(ch, buffer, allowUnreal: false);
                    }
                }

                for (int tIdx = 0; tIdx < buffer.Count && consumed < countNeeded; tIdx++)
                {
                    Thing t = buffer[tIdx];
                    if (t == null || t.Destroyed || t.Spawned || t.def != def) continue;
                    int take = Mathf.Min(countNeeded - consumed, t.stackCount);
                    t.SplitOff(take).Destroy(DestroyMode.Vanish);
                    consumed += take;
                }
            }
            return consumed;
        }
    }

    /// <summary>
    /// Cross-mod event hooks consumed by TorannMagic.Integrations (Dubs Bad Hygiene, Hospitality, etc.).
    /// </summary>
    public static class TM_EcosystemHooks
    {
        public static event Action<Map, Pawn, IntVec3, float> OnWaterOrRainMagicApplied;

        public static void NotifyWaterOrRainMagic(Map map, Pawn caster, IntVec3 center, float radius)
        {
            if (map == null || OnWaterOrRainMagicApplied == null) return;
            try
            {
                OnWaterOrRainMagicApplied(map, caster, center, radius);
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] Ecosystem water hook error: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// Deep DLC integrations for Block 6:
    /// - Biotech: Blood Mage &lt;-&gt; Hemogen bidirectional conversion, Childhood Growth Moment arcane/martial awakening,
    ///   and Druid / Priest / Weather Mage terrain pollution cleansing.
    /// - Anomaly: Divine Purify exposure of hidden MetalhorrorImplant infections.
    /// - Royalty: Arcane building Meditation Focus injection &amp; dual Mage+Psylink Mana -&gt; Psyfocus/Neural Heat harmonization.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class DeepDlcExpansions
    {
        public const float HemogenStep = 0.20f;
        public const float BloodMagicStep = 35f;
        public const float HarmonizeManaCost = 0.20f;
        public const float HarmonizeNeuralHeatRelief = 25f;
        public const float HarmonizePsyfocusGain = 0.15f;
        public const int HarmonizeCooldownTicks = 2500;

        static DeepDlcExpansions()
        {
            try
            {
                InjectRoyaltyMeditationFocuses();
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] Royalty meditation focus injection skipped: " + ex.Message);
            }
        }

        private static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).ToString() : key.Translate().ToString();
            if (args != null && args.Length > 0)
            {
                try
                {
                    object[] raw = new object[args.Length];
                    for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                    return string.Format(fallback, raw);
                }
                catch { return fallback; }
            }
            return fallback;
        }

        // ==================== ROYALTY: ARCANE BUILDING MEDITATION FOCUSES & HARMONIZATION ====================

        public static int InjectRoyaltyMeditationFocuses()
        {
            if (!ModsConfig.RoyaltyActive) return 0;
            StatDef strengthStat = StatDefOf.MeditationFocusStrength
                ?? DefDatabase<StatDef>.GetNamedSilentFail("MeditationFocusStrength");
            if (strengthStat == null) return 0;

            MeditationFocusDef artistic = DefDatabase<MeditationFocusDef>.GetNamedSilentFail("Artistic");
            MeditationFocusDef dignified = DefDatabase<MeditationFocusDef>.GetNamedSilentFail("Dignified");
            MeditationFocusDef morbid = DefDatabase<MeditationFocusDef>.GetNamedSilentFail("Morbid");

            var targets = new (string defName, float strength, MeditationFocusDef[] focuses)[]
            {
                ("TableMagicCircle", 0.26f, new[] { artistic, dignified }),
                ("TableSmallMagicCircle", 0.20f, new[] { artistic, dignified }),
                ("TableArcaneForge", 0.18f, new[] { artistic }),
                ("TM_ArcaneCapacitor", 0.22f, new[] { artistic, dignified }),
                ("TM_Portal", 0.22f, new[] { artistic, dignified }),
                ("TM_LichPhylactery", 0.28f, new[] { morbid, dignified })
            };

            int injected = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(targets[i].defName);
                if (def == null) continue;
                var validFocuses = targets[i].focuses.Where(f => f != null).Distinct().ToList();
                if (validFocuses.Count == 0) continue;

                def.statBases ??= new List<StatModifier>();
                if (!def.statBases.Any(s => s?.stat == strengthStat))
                {
                    def.statBases.Add(new StatModifier { stat = strengthStat, value = targets[i].strength });
                }

                def.comps ??= new List<CompProperties>();
                if (!def.comps.Any(c => c is CompProperties_MeditationFocus))
                {
                    var compProps = new CompProperties_MeditationFocus
                    {
                        compClass = typeof(CompMeditationFocus),
                        statDef = strengthStat,
                        focusTypes = validFocuses,
                        offsets = new List<FocusStrengthOffset>()
                    };
                    def.comps.Add(compProps);
                    injected++;
                }
            }
            return injected;
        }

        public static bool CanHarmonizeManaPsyfocus(Pawn pawn, out string disableReason)
        {
            disableReason = null;
            if (!ModsConfig.RoyaltyActive || pawn == null || pawn.Dead || pawn.Downed || !pawn.HasPsylink || pawn.psychicEntropy == null)
            {
                disableReason = "Unavailable";
                return false;
            }
            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            if (magic == null || !magic.IsMagicUser || magic.Mana == null)
            {
                disableReason = "Requires mage";
                return false;
            }
            int now = Find.TickManager?.TicksGame ?? 0;
            int ready = GameComponent_CombatClassModernization.CurrentState?.HarmonizePsyfocusReady(pawn) ?? 0;
            if (now < ready)
            {
                disableReason = Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0"));
                return false;
            }
            if (magic.Mana.CurLevel < HarmonizeManaCost)
            {
                disableReason = Tr("TM_HarmonizePsy_NeedMana", "Requires 20 Mana.");
                return false;
            }
            if (pawn.psychicEntropy.EntropyValue <= 0.5f && pawn.psychicEntropy.CurrentPsyfocus >= 0.995f)
            {
                disableReason = Tr("TM_HarmonizePsy_AlreadyOptimal", "Psyfocus is full and Neural Heat is clear.");
                return false;
            }
            return true;
        }

        public static bool TryHarmonizeManaPsyfocus(Pawn pawn)
        {
            if (!CanHarmonizeManaPsyfocus(pawn, out _)) return false;
            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            magic.Mana.CurLevel = Mathf.Max(0f, magic.Mana.CurLevel - HarmonizeManaCost);
            pawn.psychicEntropy.TryAddEntropy(-HarmonizeNeuralHeatRelief);
            pawn.psychicEntropy.OffsetPsyfocusDirectly(HarmonizePsyfocusGain);

            int now = Find.TickManager?.TicksGame ?? 0;
            GameComponent_CombatClassModernization.CurrentState?.SetHarmonizePsyfocusReady(pawn, now + HarmonizeCooldownTicks);
            if (pawn.Spawned && pawn.Map != null)
                TM_MoteMaker.ThrowManaPuff(pawn.DrawPos, pawn.Map, 0.85f);
            return true;
        }

        // ==================== BIOTECH: BLOOD MAGE <-> HEMOGEN BRIDGE ====================

        public static Gene_Hemogen GetHemogenGene(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes == null) return null;
            return pawn.genes.GetFirstGeneOfType<Gene_Hemogen>();
        }

        public static bool CanConvertBloodHemogen(Pawn pawn, bool hemogenToBloodMagic, out string disableReason)
        {
            disableReason = null;
            if (!ModsConfig.BiotechActive || pawn == null || pawn.Dead || pawn.Downed || !ClassIdentity.IsBloodMage(pawn))
            {
                disableReason = "Unavailable";
                return false;
            }
            Gene_Hemogen hemogen = GetHemogenGene(pawn);
            Hediff bloodHd = pawn.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
            if (hemogen == null || bloodHd == null)
            {
                disableReason = "Unavailable";
                return false;
            }
            if (hemogenToBloodMagic)
            {
                if (hemogen.Value < HemogenStep - 0.001f)
                {
                    disableReason = Tr("TM_BloodHemogen_NeedHemogen", "Requires at least 20 Hemogen.");
                    return false;
                }
                if (bloodHd.Severity >= 99.5f)
                {
                    disableReason = Tr("TM_BloodHemogen_BloodFull", "Blood Magic pool is already full.");
                    return false;
                }
            }
            else
            {
                if (bloodHd.Severity < BloodMagicStep)
                {
                    disableReason = Tr("TM_BloodHemogen_NeedBlood", "Requires at least 35 Blood Magic.");
                    return false;
                }
                if (hemogen.Value >= hemogen.Max - 0.005f)
                {
                    disableReason = Tr("TM_BloodHemogen_HemogenFull", "Hemogen reserve is already full.");
                    return false;
                }
            }
            return true;
        }

        public static bool TryConvertBloodHemogen(Pawn pawn, bool hemogenToBloodMagic)
        {
            if (!CanConvertBloodHemogen(pawn, hemogenToBloodMagic, out _)) return false;
            Hediff bloodHd = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
            if (hemogenToBloodMagic)
            {
                GeneUtility.OffsetHemogen(pawn, -HemogenStep, applyStatFactor: false);
                bloodHd.Severity = Mathf.Min(100f, bloodHd.Severity + BloodMagicStep);
            }
            else
            {
                bloodHd.Severity = Mathf.Max(0f, bloodHd.Severity - BloodMagicStep);
                GeneUtility.OffsetHemogen(pawn, +HemogenStep, applyStatFactor: false);
            }
            if (pawn.Spawned && pawn.Map != null)
                TM_MoteMaker.ThrowBloodSquirt(pawn.DrawPos, pawn.Map, 0.7f);
            return true;
        }

        // ==================== BIOTECH: POLLUTION CLEANSING ====================

        private static readonly System.Reflection.FieldInfo PollutionBoolGridField =
            AccessTools.Field(typeof(PollutionGrid), "grid");

        private static bool TryUnpolluteCell(Map map, IntVec3 cell)
        {
            if (map?.pollutionGrid == null || !cell.InBounds(map) || !map.pollutionGrid.IsPolluted(cell))
                return false;
            if (!map.pollutionGrid.CanUnpollute(cell))
                return false;

            if (map.mapDrawer != null && ModLister.BiotechInstalled)
            {
                map.pollutionGrid.SetPolluted(cell, false, silent: true);
            }
            else if (PollutionBoolGridField?.GetValue(map.pollutionGrid) is BoolGrid bg)
            {
                bg.Set(cell, false);
            }
            return !map.pollutionGrid.IsPolluted(cell);
        }

        public static int CleanseBiotechPollution(Map map, IntVec3 center, float radius)
        {
            if (!ModsConfig.BiotechActive || map?.pollutionGrid == null || !center.IsValid)
                return 0;

            int cleansed = 0;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (TryUnpolluteCell(map, cell))
                    cleansed++;
            }
            return cleansed;
        }

        public static int CleanseBiotechPollutionCells(Map map, IEnumerable<IntVec3> cells, int maxCells = int.MaxValue)
        {
            if (!ModsConfig.BiotechActive || map?.pollutionGrid == null || cells == null || maxCells <= 0)
                return 0;

            int cleansed = 0;
            foreach (IntVec3 cell in cells)
            {
                if (cleansed >= maxCells) break;
                if (TryUnpolluteCell(map, cell))
                    cleansed++;
            }
            return cleansed;
        }

        // ==================== ANOMALY & BIOTECH: DIVINE PURIFY HOOK ====================

        public static bool OnPurifyCast(Pawn caster, Pawn target, int verVal, int pwrVal)
        {
            bool revealedAnomaly = false;
            if (target == null || target.Dead) return false;

            if (target.Map != null && target.Position.IsValid)
            {
                CleanseBiotechPollution(target.Map, target.Position, 1.9f + 0.75f * Mathf.Max(0, verVal));
            }

            if (ModsConfig.AnomalyActive && target.health?.hediffSet != null)
            {
                if (MetalhorrorUtility.IsInfected(target, out Hediff_MetalhorrorImplant implant) && implant != null && !implant.Visible)
                {
                    string casterName = caster?.LabelShort ?? "Priest";
                    string reason = Tr("TM_Purify_MetalhorrorDetectedReason", "exposed by {0}'s divine Purify spell", casterName);
                    string subtle = Tr("TM_Purify_MetalhorrorDetectedMsg",
                        "{0}'s Purify spell resonated violently against a hidden parasitic entity inside {1}!",
                        casterName, target.LabelShort);
                    MetalhorrorUtility.Detect(target, reason, subtle, 0.35f + 0.10f * Mathf.Clamp(pwrVal, 0, 3));
                    revealedAnomaly = true;
                }
            }
            return revealedAnomaly;
        }

        // ==================== GIZMO PROVIDER ====================

        public static IEnumerable<Gizmo> GetGizmos(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || !pawn.IsColonistPlayerControlled) yield break;

            // 1. Biotech: Blood Mage <-> Hemogen bidirectional bridge
            if (ModsConfig.BiotechActive && ClassIdentity.IsBloodMage(pawn) && GetHemogenGene(pawn) != null
                && pawn.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD) != null)
            {
                var toBlood = new Command_Action
                {
                    defaultLabel = Tr("TM_BloodHemogen_ToBlood_Label", "Hemogen → Blood Magic"),
                    defaultDesc = Tr("TM_BloodHemogen_ToBlood_Desc", "Draw 20 Hemogen from sanguophage reserves to surge +35 Blood Magic."),
                    icon = TorannMagicDefOf.TM_IgniteBlood?.uiIcon ?? TexCommand.GatherSpotActive,
                    action = () => TM_SyncedCommands.BloodMageConvertHemogen(pawn, true)
                };
                if (!CanConvertBloodHemogen(pawn, true, out string r1) && !string.IsNullOrEmpty(r1))
                    toBlood.Disable(r1);
                yield return toBlood;

                var toHemo = new Command_Action
                {
                    defaultLabel = Tr("TM_BloodHemogen_ToHemogen_Label", "Blood Magic → Hemogen"),
                    defaultDesc = Tr("TM_BloodHemogen_ToHemogen_Desc", "Condense 35 Blood Magic into +20 biological Hemogen."),
                    icon = TorannMagicDefOf.TM_BloodForBlood?.uiIcon ?? TexCommand.GatherSpotActive,
                    action = () => TM_SyncedCommands.BloodMageConvertHemogen(pawn, false)
                };
                if (!CanConvertBloodHemogen(pawn, false, out string r2) && !string.IsNullOrEmpty(r2))
                    toHemo.Disable(r2);
                yield return toHemo;
            }

            // 2. Royalty: Mage + Psylink Mana -> Psyfocus & Neural Heat Harmonization
            if (ModsConfig.RoyaltyActive && pawn.HasPsylink && pawn.psychicEntropy != null)
            {
                CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
                if (magic != null && magic.IsMagicUser && magic.Mana != null)
                {
                    var harmonize = new Command_Action
                    {
                        defaultLabel = Tr("TM_HarmonizePsy_Label", "Harmonize Psyfocus"),
                        defaultDesc = Tr("TM_HarmonizePsy_Desc", "Channel 20 Mana to dissipate 25 Neural Heat and restore +15% Psyfocus."),
                        icon = DefDatabase<RimWorld.AbilityDef>.GetNamedSilentFail("SolarPinhole")?.uiIcon
                            ?? TorannMagicDefOf.TM_TransferMana?.uiIcon
                            ?? TexCommand.DesirePower,
                        action = () => TM_SyncedCommands.HarmonizeManaPsyfocus(pawn)
                    };
                    if (!CanHarmonizeManaPsyfocus(pawn, out string rPsy) && !string.IsNullOrEmpty(rPsy))
                        harmonize.Disable(rPsy);
                    yield return harmonize;
                }
            }
        }

        // ==================== BIOTECH: CHILDHOOD GROWTH MOMENTS (AGES 7 / 10 / 13) ====================

        public static bool TryInjectGrowthMomentAwakeningChoices(Pawn child, List<Trait> traitChoices, int traitChoiceCount)
        {
            if (!ModsConfig.BiotechActive || child?.story?.traits == null || traitChoices == null || traitChoiceCount < 3)
                return false;
            if (ManaAllergy.HasManaAllergy(child) || TM_Calc.IsMagicUser(child) || TM_Calc.IsMightUser(child))
                return false;

            TraitDef gifted = TorannMagicDefOf.TM_Gifted ?? DefDatabase<TraitDef>.GetNamedSilentFail("TM_Gifted");
            TraitDef prodigy = TorannMagicDefOf.PhysicalProdigy ?? DefDatabase<TraitDef>.GetNamedSilentFail("PhysicalProdigy");
            if (gifted == null && prodigy == null) return false;
            if ((gifted != null && child.story.traits.HasTrait(gifted))
                || (prodigy != null && child.story.traits.HasTrait(prodigy)))
                return false;
            if (traitChoices.Any(t => t?.def == gifted || t?.def == prodigy))
                return false;

            int intLevel = SafeSkillLevel(child, SkillDefOf.Intellectual);
            int combatLevel = Mathf.Max(
                SafeSkillLevel(child, SkillDefOf.Melee),
                SafeSkillLevel(child, SkillDefOf.Shooting));

            TraitDef preferred = (intLevel >= combatLevel ? gifted : prodigy) ?? gifted ?? prodigy;
            if (preferred == null) return false;
            traitChoices.Add(new Trait(preferred, ClassProgression.DisciplineTraitEffects.SafeDegree(preferred)));
            return true;
        }

        private static int SafeSkillLevel(Pawn pawn, SkillDef skillDef)
        {
            if (pawn?.skills == null || skillDef == null) return 0;
            SkillRecord rec = pawn.skills.GetSkill(skillDef);
            if (rec == null) return 0;
            try { return rec.GetLevel(); }
            catch { return rec.levelInt; }
        }
    }

    [HarmonyPatch(typeof(ChoiceLetter_GrowthMoment), "TrySetChoices")]
    internal static class Patch_ChoiceLetter_GrowthMoment_TrySetChoices
    {
        static bool Prepare() => ModsConfig.BiotechActive;

        static void Postfix(ChoiceLetter_GrowthMoment __instance)
        {
            if (__instance?.pawn == null || __instance.traitChoices == null) return;
            DeepDlcExpansions.TryInjectGrowthMomentAwakeningChoices(
                __instance.pawn, __instance.traitChoices, __instance.traitChoiceCount);
        }
    }
}
