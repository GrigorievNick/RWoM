using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.ModOptions;
using TorannMagic.TMDefs;
using TorannMagic.Utils;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public static class MulticlassSystem
    {
        public const int BaseCircleMagicyteCost = 50;
        public const int CrossDomainNoGemMagicyteCost = 100;
        public const int ClassicMinLevelForCircle = 10;
        public const float CircleSearchRadius = 7f;

        public static int MaxClassesAllowed
            => Settings.ClampMaxClassesPerPawn(Settings.Instance?.maxClassesPerPawn ?? 2);

        internal static void SafeNotify(string text, Pawn pawn, MessageTypeDef msgType)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (Current.ProgramState != ProgramState.Playing || Current.Root?.uiRoot == null || msgType == null) return;
            Messages.Message(text, pawn, msgType, false);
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

        public static int CountOwnedClasses(Pawn pawn)
        {
            if (pawn == null) return 0;
            if (ClassIdentity.TryGetState(pawn, out var state))
                return state.Disciplines.Count(d => d != null);

            var traits = pawn.story?.traits;
            if (traits == null) return 0;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in TM_ClassGroups.MagicEntriesField)
            {
                var td = DefDatabase<TraitDef>.GetNamedSilentFail(entry.trait);
                if (td != null && traits.HasTrait(td))
                {
                    string key = entry.trait == "Lich" ? "Necromancer" : entry.trait;
                    seen.Add("magic:" + key);
                }
            }
            foreach (var entry in TM_ClassGroups.MightEntriesField)
            {
                var td = DefDatabase<TraitDef>.GetNamedSilentFail(entry.trait);
                if (td != null && traits.HasTrait(td))
                    seen.Add("might:" + entry.trait);
            }
            if (TM_ClassUtility.CustomClasses != null)
            {
                foreach (var cc in TM_ClassUtility.CustomClasses)
                {
                    if (cc?.classTrait == null) continue;
                    string dn = cc.classTrait.defName;
                    if (TM_ClassGroups.MagicEntriesField.Any(e => e.trait == dn)
                        || TM_ClassGroups.MightEntriesField.Any(e => e.trait == dn))
                        continue;
                    if (traits.HasTrait(cc.classTrait))
                        seen.Add("custom:" + dn);
                }
            }
            if (TorannMagicDefOf.TM_Possessor != null && traits.HasTrait(TorannMagicDefOf.TM_Possessor))
                seen.Add("special:TM_Possessor");
            return seen.Count;
        }

        public static bool HasMagicDomain(Pawn pawn)
        {
            if (pawn == null) return false;
            if (ClassIdentity.TryGetState(pawn, out var state))
                return (state.Vocation & Vocation.Mage) != 0;
            return pawn.GetCompAbilityUserMagic()?.IsMagicUser == true
                || (pawn.story?.traits != null && TM_ClassGroups.MagicEntriesField.Any(e =>
                {
                    var td = DefDatabase<TraitDef>.GetNamedSilentFail(e.trait);
                    return td != null && pawn.story.traits.HasTrait(td);
                }))
                || TM_ClassState.CurrentCustomClasses(pawn, true).Count > 0;
        }

        public static bool HasMightDomain(Pawn pawn)
        {
            if (pawn == null) return false;
            if (ClassIdentity.TryGetState(pawn, out var state))
                return (state.Vocation & Vocation.Warrior) != 0;
            return pawn.GetCompAbilityUserMight()?.IsMightUser == true
                || (pawn.story?.traits != null && TM_ClassGroups.MightEntriesField.Any(e =>
                {
                    var td = DefDatabase<TraitDef>.GetNamedSilentFail(e.trait);
                    return td != null && pawn.story.traits.HasTrait(td);
                }))
                || TM_ClassState.CurrentCustomClasses(pawn, false).Count > 0;
        }

        public static bool CanUseGemOfInsight(Pawn user, bool magicGem, out string rejectMessage)
        {
            rejectMessage = null;
            if (user == null || user.Dead || user.story?.traits == null)
            {
                rejectMessage = " Invalid pawn";
                return false;
            }
            if ((TorannMagicDefOf.Undead != null && user.story.traits.HasTrait(TorannMagicDefOf.Undead))
                || user.IsShambler || user.IsGhoul)
            {
                rejectMessage = Tr("TM_CannotUseGemOfInsight", "{0} cannot use a Gemstone of Insight.", user.LabelShort);
                return false;
            }
            if (magicGem && ManaAllergy.HasManaAllergy(user))
            {
                rejectMessage = Tr("TM_ManaAllergyBlocksMagic", "{0} suffers from mana allergy and cannot awaken magic.", user.LabelShort);
                return false;
            }

            TraitDef targetGift = magicGem ? TorannMagicDefOf.TM_Gifted : TorannMagicDefOf.PhysicalProdigy;
            if (targetGift == null || user.story.traits.HasTrait(targetGift))
            {
                rejectMessage = Tr("TM_CannotUseGemOfInsight", "{0} cannot use this Gemstone of Insight.", user.LabelShort);
                return false;
            }

            bool alreadyHasDomain = magicGem ? HasMagicDomain(user) : HasMightDomain(user);
            if (alreadyHasDomain)
            {
                rejectMessage = Tr("TM_Multiclass_GemSameDomainHint",
                    "{0} is already awakened in this path. Perform a Multi-Class Awakening Ritual at a Magic Circle to learn an additional class.",
                    user.LabelShort);
                return false;
            }

            TraitDef oppositeGift = magicGem ? TorannMagicDefOf.PhysicalProdigy : TorannMagicDefOf.TM_Gifted;
            int owned = CountOwnedClasses(user);
            bool hasOppositeClassOrGift = owned > 0 || (oppositeGift != null && user.story.traits.HasTrait(oppositeGift));
            if (!hasOppositeClassOrGift)
                return true;

            int max = MaxClassesAllowed;
            if (max <= 1 || owned >= max)
            {
                rejectMessage = Tr("TM_Multiclass_LimitReachedMsg",
                    "{0} has reached the multi-class limit ({1}/{2} classes — adjustable in Mod Settings).",
                    user.LabelShort, Math.Max(1, owned), max);
                return false;
            }

            return true;
        }

        public static bool CanUseCrossDomainMagicBookWithGift(Pawn pawn, string targetProfileId = null)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || ManaAllergy.HasManaAllergy(pawn))
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Disciplines.Count == 0)
                return false;
            if ((state.Vocation & Vocation.Mage) != 0)
                return false;
            if (pawn.story?.traits?.HasTrait(TorannMagicDefOf.TM_Gifted) != true)
                return false;
            if (CountOwnedClasses(pawn) >= MaxClassesAllowed)
                return false;
            if (ClassInitiation.HasLegacyClass(pawn))
                return false;
            return string.IsNullOrEmpty(targetProfileId) || state.Find(targetProfileId) == null;
        }

        public static bool CanUseCrossDomainMightBookWithGift(Pawn pawn, string targetClassId = null)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state) || state.Disciplines.Count == 0)
                return false;
            if ((state.Vocation & Vocation.Warrior) != 0)
                return false;
            if (pawn.story?.traits?.HasTrait(TorannMagicDefOf.PhysicalProdigy) != true)
                return false;
            if (CountOwnedClasses(pawn) >= MaxClassesAllowed)
                return false;
            if (ClassInitiation.HasLegacyClass(pawn))
                return false;
            return string.IsNullOrEmpty(targetClassId) || state.Find(targetClassId) == null;
        }

        public static bool MeetsCircleExperienceGate(Pawn pawn, out string reason)
        {
            reason = null;
            int owned = CountOwnedClasses(pawn);
            int max = MaxClassesAllowed;
            if (owned < 1)
                return false;
            if (owned >= max)
            {
                reason = Tr("TM_Multiclass_CircleAtLimit",
                    "Multi-Class Awakening (limit reached: {0}/{1} classes)",
                    owned, max);
                return false;
            }

            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                bool hasAdept = state.Disciplines.Any(d => d != null && d.Stage >= InitiationStage.Adept);
                if (!hasAdept)
                {
                    reason = Tr("TM_Multiclass_CircleNeedAdept",
                        "Multi-Class Awakening (requires Adept stage in an existing class)");
                    return false;
                }
                return true;
            }

            int magicLvl = pawn.GetCompAbilityUserMagic()?.IsMagicUser == true
                ? (pawn.GetCompAbilityUserMagic()?.MagicData?.MagicUserLevel ?? 0) : 0;
            int mightLvl = pawn.GetCompAbilityUserMight()?.IsMightUser == true
                ? (pawn.GetCompAbilityUserMight()?.MightData?.MightUserLevel ?? 0) : 0;
            int best = Math.Max(magicLvl, mightLvl);
            if (best < ClassicMinLevelForCircle)
            {
                reason = Tr("TM_Multiclass_CircleNeedLevel10",
                    "Multi-Class Awakening (requires Magic or Might level {0}, current: {1})",
                    ClassicMinLevelForCircle, best);
                return false;
            }
            return true;
        }

        internal static bool IsMartialEnabledInSettings(string martialId)
        {
            var s = Settings.Instance;
            if (s == null) return true;
            return martialId switch
            {
                "rwom.gladiator" => s.Gladiator,
                "rwom.sniper" => s.Sniper,
                "rwom.bladedancer" => s.Bladedancer,
                "rwom.ranger" => s.Ranger,
                "rwom.faceless" => s.Faceless,
                "rwom.psionic" => s.Psionic,
                "rwom.deathknight" => s.DeathKnight,
                "rwom.monk" => s.Monk,
                "rwom.commander" => s.Commander,
                "rwom.supersoldier" => s.SuperSoldier,
                "rwom.shadowwalker" => s.Shadow,
                "rwom.apothecary" => s.Apothecary,
                _ => true
            };
        }

        internal enum CircleTargetKind
        {
            BetaMagic = 1,
            BetaMartial = 2,
            BetaCustom = 3,
            ClassicBuiltIn = 4,
            ClassicCustom = 5
        }

        internal sealed class CircleTargetCandidate
        {
            public CircleTargetKind Kind;
            public string TargetKey;
            public string DisplayName;
            public Thing Book;
            public bool RequiresMagic;
            public bool RequiresMight;
            public ClassDisciplineDef BetaProfile;
            public string BetaMartialId;
            public TM_CustomClass CustomClass;
            public TraitDef ClassicTrait;
            public bool ClassicFullTome;
        }

        private static bool IsAccessibleThing(Pawn pawn, Thing circle, Thing item)
        {
            if (item == null || item.Destroyed || item.stackCount <= 0 || item.def?.destroyable != true)
                return false;
            if (pawn.inventory?.innerContainer != null && item.holdingOwner == pawn.inventory.innerContainer)
                return true;
            if (!item.Spawned || circle?.Map == null || item.Map != circle.Map)
                return false;
            if (!item.Position.InHorDistOf(circle.Position, CircleSearchRadius))
                return false;
            return (item as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden != true;
        }

        private static List<Thing> EnumerateAccessibleItems(Pawn pawn, Thing circle)
        {
            var list = new List<Thing>();
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (var t in pawn.inventory.innerContainer)
                    if (IsAccessibleThing(pawn, circle, t)) list.Add(t);
            }
            if (circle?.Map != null)
            {
                if (circle.Map.thingGrid != null)
                {
                    foreach (var t in GenRadial.RadialDistinctThingsAround(circle.Position, circle.Map, CircleSearchRadius, true))
                    {
                        if (IsAccessibleThing(pawn, circle, t) && !list.Contains(t))
                            list.Add(t);
                    }
                }
                else if (circle.Map.listerThings?.AllThings != null)
                {
                    foreach (var t in circle.Map.listerThings.AllThings)
                    {
                        if (IsAccessibleThing(pawn, circle, t) && !list.Contains(t))
                            list.Add(t);
                    }
                }
            }
            return list;
        }

        private static int CountAccessibleDef(Pawn pawn, Thing circle, ThingDef def, out List<(Thing thing, int take)> plan, int needed)
        {
            plan = new List<(Thing thing, int take)>();
            if (def == null) return 0;
            int total = 0;
            var candidates = new List<Thing>();
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (var t in pawn.inventory.innerContainer)
                    if (t?.def == def && IsAccessibleThing(pawn, circle, t)) candidates.Add(t);
            }
            if (circle?.Map?.listerThings != null)
            {
                foreach (var t in circle.Map.listerThings.ThingsOfDef(def)
                    .Where(x => IsAccessibleThing(pawn, circle, x))
                    .OrderBy(x => x.Position.DistanceToSquared(circle.Position)))
                {
                    if (!candidates.Contains(t)) candidates.Add(t);
                }
            }
            int rem = needed;
            foreach (var c in candidates)
            {
                total += c.stackCount;
                if (rem > 0)
                {
                    int take = Math.Min(rem, c.stackCount);
                    plan.Add((c, take));
                    rem -= take;
                }
            }
            return total;
        }

        private static Thing FindAccessibleInsightGem(Pawn pawn, Thing circle, bool magicGem)
        {
            string gemDefName = magicGem ? "GemstoneOfInsight_Magic" : "GemstoneOfInsight_Might";
            var gemDef = DefDatabase<ThingDef>.GetNamedSilentFail(gemDefName);
            if (gemDef == null) return null;
            CountAccessibleDef(pawn, circle, gemDef, out var plan, 1);
            return plan.Count > 0 && plan[0].take >= 1 ? plan[0].thing : null;
        }

        internal static void ComputeRitualReagents(
            Pawn pawn,
            Building_TMMagicCircleBase circle,
            bool requiresMagic,
            bool requiresMight,
            out int magicyteNeeded,
            out Thing optionalInsightGem)
        {
            optionalInsightGem = null;
            float factor = circle != null ? Mathf.Clamp(1f - circle.MaterialCostModifier, 0.25f, 1f) : 1f;
            int baseMag = Mathf.Max(1, Mathf.RoundToInt(BaseCircleMagicyteCost * factor));
            int crossMag = Mathf.Max(baseMag, Mathf.RoundToInt(CrossDomainNoGemMagicyteCost * factor));

            bool crossMagic = requiresMagic && !HasMagicDomain(pawn)
                && pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Gifted) != true;
            bool crossMight = requiresMight && !HasMightDomain(pawn)
                && pawn?.story?.traits?.HasTrait(TorannMagicDefOf.PhysicalProdigy) != true;

            if (!crossMagic && !crossMight)
            {
                magicyteNeeded = baseMag;
                return;
            }

            if (crossMagic && !crossMight)
            {
                var gem = FindAccessibleInsightGem(pawn, circle, magicGem: true);
                if (gem != null)
                {
                    optionalInsightGem = gem;
                    magicyteNeeded = baseMag;
                    return;
                }
            }
            else if (crossMight && !crossMagic)
            {
                var gem = FindAccessibleInsightGem(pawn, circle, magicGem: false);
                if (gem != null)
                {
                    optionalInsightGem = gem;
                    magicyteNeeded = baseMag;
                    return;
                }
            }

            magicyteNeeded = crossMag;
        }

        private static readonly (string torn, string full, string traitName, Func<Settings, bool> enabled)[] ClassicMagicBooks =
        {
            ("Torn_BookOfInnerFire", "BookOfInnerFire", "InnerFire", s => s.FireMage),
            ("Torn_BookOfHeartOfFrost", "BookOfHeartOfFrost", "HeartOfFrost", s => s.IceMage),
            ("Torn_BookOfStormBorn", "BookOfStormBorn", "StormBorn", s => s.LitMage),
            ("Torn_BookOfArcanist", "BookOfArcanist", "Arcanist", s => s.Arcanist),
            ("Torn_BookOfValiant", "BookOfValiant", "Paladin", s => s.Paladin),
            ("Torn_BookOfSummoner", "BookOfSummoner", "Summoner", s => s.Summoner),
            ("Torn_BookOfNature", "BookOfDruid", "Druid", s => s.Druid),
            ("Torn_BookOfUndead", "BookOfNecromancer", "Necromancer", s => s.Necromancer),
            ("Torn_BookOfPriest", "BookOfPriest", "Priest", s => s.Priest),
            ("Torn_BookOfBard", "BookOfBard", "TM_Bard", s => s.Bard),
            ("Torn_BookOfDemons", "BookOfDemons", "DEMON", s => s.Demonkin),
            ("Torn_BookOfEarth", "BookOfEarth", "Geomancer", s => s.Geomancer),
            ("Torn_BookOfMagitech", "BookOfMagitech", "Technomancer", s => s.Technomancer),
            ("Torn_BookOfHemomancy", "BookOfHemomancy", "BloodMage", s => s.BloodMage),
            ("Torn_BookOfEnchanter", "BookOfEnchanter", "Enchanter", s => s.Enchanter),
            ("Torn_BookOfChronomancer", "BookOfChronomancer", "Chronomancer", s => s.Chronomancer),
            ("Torn_BookOfChaos", "BookOfChaos", "ChaosMage", s => s.ChaosMage),
        };

        private static readonly (string book, string traitName, Func<Settings, bool> enabled)[] ClassicMightBooks =
        {
            ("BookOfGladiator", "Gladiator", s => s.Gladiator),
            ("BookOfSniper", "TM_Sniper", s => s.Sniper),
            ("BookOfBladedancer", "Bladedancer", s => s.Bladedancer),
            ("BookOfRanger", "Ranger", s => s.Ranger),
            ("BookOfFaceless", "Faceless", s => s.Faceless),
            ("BookOfDeathKnight", "DeathKnight", s => s.DeathKnight),
            ("BookOfPsionic", "TM_Psionic", s => s.Psionic),
            ("BookOfMonk", "TM_Monk", s => s.Monk),
            ("BookOfCommander", "TM_Commander", s => s.Commander),
            ("BookOfSuperSoldier", "TM_SuperSoldier", s => s.SuperSoldier),
        };

        private static string TraitDisplayLabel(TraitDef td)
        {
            var deg = td?.degreeDatas?.FirstOrDefault(d => !string.IsNullOrEmpty(d.label));
            return (deg?.label ?? td?.label ?? td?.defName ?? "?").CapitalizeFirst();
        }

        internal static List<CircleTargetCandidate> CollectCircleCandidates(Pawn pawn, Thing circle)
        {
            var results = new List<CircleTargetCandidate>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var items = EnumerateAccessibleItems(pawn, circle);
            bool isBeta = ClassIdentity.TryGetState(pawn, out var state);

            foreach (var item in items)
            {
                if (item?.def == null) continue;
                string dn = item.def.defName;

                if (isBeta)
                {
                    // 1. Beta Built-in Magic Foundations
                    foreach (var profile in ClassInitiation.FoundationProfiles)
                    {
                        if (profile.foundationBook != item.def && profile.adeptBook != item.def)
                            continue;
                        if (!ClassInitiation.IsProfileEnabledInSettings(profile.profileId))
                            continue;
                        if (!ClassInitiation.CanGrantMulticlassMagicFoundation(pawn, profile))
                            continue;
                        string key = "beta.magic:" + profile.profileId;
                        if (!seenKeys.Add(key)) continue;
                        results.Add(new CircleTargetCandidate
                        {
                            Kind = CircleTargetKind.BetaMagic,
                            TargetKey = key,
                            DisplayName = ClassIdentity.DisciplineLabel(profile.profileId).CapitalizeFirst(),
                            Book = item,
                            RequiresMagic = true,
                            RequiresMight = false,
                            BetaProfile = profile
                        });
                    }

                    // 2. Beta Built-in Martial Foundations
                    string martialId = JobDriver_GladiatorInitiation.ClassIdForBook(item);
                    if (!string.IsNullOrEmpty(martialId)
                        && IsMartialEnabledInSettings(martialId)
                        && state.Find(martialId) == null
                        && (AdditionalMartialRegistry.ForBook(dn)?.SupportsBook(item.def) != false))
                    {
                        var choices = JobDriver_GladiatorInitiation.ChoiceOptions(martialId);
                        if (choices.Length > 0 && JobDriver_GladiatorInitiation.CanGrantMulticlassFoundation(pawn, martialId, choices[0]))
                        {
                            string key = "beta.martial:" + martialId;
                            if (seenKeys.Add(key))
                            {
                                results.Add(new CircleTargetCandidate
                                {
                                    Kind = CircleTargetKind.BetaMartial,
                                    TargetKey = key,
                                    DisplayName = ClassIdentity.DisciplineLabel(martialId).CapitalizeFirst(),
                                    Book = item,
                                    RequiresMagic = false,
                                    RequiresMight = true,
                                    BetaMartialId = martialId
                                });
                            }
                        }
                    }

                    // 3. Beta Custom Base Classes
                    var customMage = CustomClassProgression.FindBaseClassForBook(item.def, true);
                    var customFighter = CustomClassProgression.FindBaseClassForBook(item.def, false);
                    var customCls = customMage ?? customFighter;
                    if (customCls != null && CustomClassProgression.CanGrantMulticlassCustomBase(pawn, customCls))
                    {
                        string profId = CustomClassProgression.ProfileIdFor(customCls.classTrait);
                        string key = "beta.custom:" + profId;
                        if (seenKeys.Add(key))
                        {
                            results.Add(new CircleTargetCandidate
                            {
                                Kind = CircleTargetKind.BetaCustom,
                                TargetKey = key,
                                DisplayName = CustomClassProgression.DisplayLabel(customCls).CapitalizeFirst(),
                                Book = item,
                                RequiresMagic = customCls.isMage,
                                RequiresMight = customCls.isFighter,
                                CustomClass = customCls
                            });
                        }
                    }
                }
                else
                {
                    // Classic Mode
                    var s = Settings.Instance;
                    bool handledCustom = false;
                    if (TM_ClassUtility.CustomClasses != null)
                    {
                        foreach (var cc in TM_ClassUtility.CustomClasses)
                        {
                            if (cc == null || cc.isAdvancedClass || cc.classTrait == null) continue;
                            if (cc.tornScript != item.def && cc.fullScript != item.def) continue;
                            handledCustom = true;
                            if (cc.isMage && ManaAllergy.HasManaAllergy(pawn)) continue;
                            if (pawn.story?.traits?.HasTrait(cc.classTrait) == true) continue;
                            string key = "classic.custom:" + cc.classTrait.defName;
                            if (!seenKeys.Add(key)) continue;
                            results.Add(new CircleTargetCandidate
                            {
                                Kind = CircleTargetKind.ClassicCustom,
                                TargetKey = key,
                                DisplayName = CustomClassProgression.DisplayLabel(cc).CapitalizeFirst(),
                                Book = item,
                                RequiresMagic = cc.isMage,
                                RequiresMight = cc.isFighter,
                                CustomClass = cc,
                                ClassicTrait = cc.classTrait,
                                ClassicFullTome = item.def == cc.fullScript
                            });
                        }
                    }
                    if (handledCustom) continue;

                    // Classic Built-in Magic
                    if (!ManaAllergy.HasManaAllergy(pawn))
                    {
                        foreach (var mb in ClassicMagicBooks)
                        {
                            if (dn != mb.torn && dn != mb.full) continue;
                            if (s != null && !mb.enabled(s)) continue;
                            TraitDef td;
                            if (mb.traitName == "DEMON")
                            {
                                td = pawn.gender == Gender.Female ? TorannMagicDefOf.Succubus : TorannMagicDefOf.Warlock;
                                if (pawn.story.traits.HasTrait(TorannMagicDefOf.Warlock) || pawn.story.traits.HasTrait(TorannMagicDefOf.Succubus))
                                    continue;
                            }
                            else
                            {
                                td = DefDatabase<TraitDef>.GetNamedSilentFail(mb.traitName);
                            }
                            if (td == null || pawn.story.traits.HasTrait(td)) continue;
                            if (mb.traitName == "Necromancer" && TorannMagicDefOf.Lich != null && pawn.story.traits.HasTrait(TorannMagicDefOf.Lich))
                                continue;
                            if (mb.traitName == "TM_Bard" && pawn.WorkTagIsDisabled(WorkTags.Social))
                                continue;
                            string key = "classic.trait:" + td.defName;
                            if (!seenKeys.Add(key)) continue;
                            results.Add(new CircleTargetCandidate
                            {
                                Kind = CircleTargetKind.ClassicBuiltIn,
                                TargetKey = key,
                                DisplayName = TraitDisplayLabel(td),
                                Book = item,
                                RequiresMagic = true,
                                RequiresMight = false,
                                ClassicTrait = td,
                                ClassicFullTome = dn == mb.full
                            });
                        }
                    }

                    // Classic Built-in Might
                    foreach (var fb in ClassicMightBooks)
                    {
                        if (dn != fb.book) continue;
                        if (s != null && !fb.enabled(s)) continue;
                        var td = DefDatabase<TraitDef>.GetNamedSilentFail(fb.traitName);
                        if (td == null || pawn.story.traits.HasTrait(td)) continue;
                        if (fb.traitName == "TM_Psionic" && !CanClassicAwakenPsionic(pawn)) continue;
                        string key = "classic.trait:" + td.defName;
                        if (!seenKeys.Add(key)) continue;
                        results.Add(new CircleTargetCandidate
                        {
                            Kind = CircleTargetKind.ClassicBuiltIn,
                            TargetKey = key,
                            DisplayName = TraitDisplayLabel(td),
                            Book = item,
                            RequiresMagic = false,
                            RequiresMight = true,
                            ClassicTrait = td,
                            ClassicFullTome = false
                        });
                    }
                }
            }

            return results;
        }

        private static bool CanClassicAwakenPsionic(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.GetStatValue(StatDefOf.PsychicSensitivity, false) > 1f) return true;
            var cm = pawn.Map?.GameConditionManager;
            return cm != null && (cm.ConditionIsActive(GameConditionDefOf.PsychicDrone) || cm.ConditionIsActive(GameConditionDefOf.PsychicSoothe));
        }

        public static IEnumerable<FloatMenuOption> GetCircleOptions(Pawn pawn, Building_TMMagicCircle circle)
        {
            if (pawn == null || circle == null || !circle.Spawned || !pawn.Spawned || pawn.Dead || pawn.Downed
                || !pawn.IsColonistPlayerControlled || circle.Faction != pawn.Faction || circle.IsForbidden(pawn))
                yield break;

            if (MaxClassesAllowed <= 1)
                yield break;

            int owned = CountOwnedClasses(pawn);
            if (owned < 1)
                yield break;

            if (!MeetsCircleExperienceGate(pawn, out string gateReason))
            {
                if (!string.IsNullOrEmpty(gateReason))
                    yield return new FloatMenuOption(gateReason, null);
                yield break;
            }

            var candidates = CollectCircleCandidates(pawn, circle);
            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            float costFactor = Mathf.Clamp(1f - circle.MaterialCostModifier, 0.25f, 1f);
            int baseMag = Mathf.Max(1, Mathf.RoundToInt(BaseCircleMagicyteCost * costFactor));

            if (candidates.Count == 0)
            {
                yield return new FloatMenuOption(
                    Tr("TM_Multiclass_CircleNeedBook",
                        "Multi-Class Awakening (place an unlearned class script/book + {0} Raw Magicyte near circle)",
                        baseMag),
                    null);
                yield break;
            }

            bool circleBusy = circle.IsActive || circle.IsPending || circle.MageList.Count > 0;
            foreach (var cand in candidates)
            {
                ComputeRitualReagents(pawn, circle, cand.RequiresMagic, cand.RequiresMight,
                    out int magNeeded, out Thing optGem);

                int haveMag = CountAccessibleDef(pawn, circle, magDef, out _, magNeeded);
                string reagentDesc = optGem != null
                    ? $"{cand.Book.def.LabelCap} + {optGem.def.LabelCap} + {magNeeded} {magDef?.LabelCap ?? "Raw Magicyte"}"
                    : $"{cand.Book.def.LabelCap} + {magNeeded} {magDef?.LabelCap ?? "Raw Magicyte"}";

                string optionText = Tr("TM_Multiclass_CircleOption",
                    "Multi-Class Awakening: {0} ({1})",
                    cand.DisplayName, reagentDesc);

                if (circleBusy)
                {
                    yield return new FloatMenuOption(
                        optionText + " (" + Tr("TM_ProgressionAscensionUnavailable", "circle busy") + ")", null);
                    continue;
                }
                if (haveMag < magNeeded)
                {
                    yield return new FloatMenuOption(
                        optionText + " (" + Tr("TM_Multiclass_MissingMagicyte",
                            "need {0}/{1} Raw Magicyte near circle", haveMag, magNeeded) + ")", null);
                    continue;
                }

                var captured = cand;
                if (captured.Kind == CircleTargetKind.BetaMartial)
                {
                    string[] choices = JobDriver_GladiatorInitiation.ChoiceOptions(captured.BetaMartialId);
                    if (choices.Length > 1)
                    {
                        yield return new FloatMenuOption(optionText, () =>
                        {
                            var sub = new List<FloatMenuOption>();
                            for (int idx = 0; idx < choices.Length; idx++)
                            {
                                int capturedIdx = idx;
                                string choiceKey = choices[idx];
                                string subLabel = LanguageDatabase.activeLanguage != null && choiceKey.CanTranslate()
                                    ? choiceKey.Translate().ToString()
                                    : choiceKey;
                                sub.Add(new FloatMenuOption(subLabel, () =>
                                    TM_SyncedCommands.PerformMulticlassCircleRitual(pawn, circle, captured.Book, captured.TargetKey, capturedIdx)));
                            }
                            Find.WindowStack?.Add(new FloatMenu(sub));
                        });
                        continue;
                    }
                }

                yield return new FloatMenuOption(optionText, () =>
                    TM_SyncedCommands.PerformMulticlassCircleRitual(pawn, circle, captured.Book, captured.TargetKey, 0));
            }
        }

        public static bool TryPerformCircleRitual(Pawn pawn, Thing circleThing, Thing book, string targetKey, int choiceIndex = 0)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !(circleThing is Building_TMMagicCircleBase circle))
                return false;
            if (circle.Spawned && (pawn.Map != circle.Map || circle.Faction != pawn.Faction))
                return false;
            if (circle.IsActive || circle.IsPending || circle.MageList.Count > 0)
                return false;
            if (!MeetsCircleExperienceGate(pawn, out _))
                return false;
            if (!IsAccessibleThing(pawn, circle, book) || string.IsNullOrEmpty(targetKey))
                return false;

            var candidates = CollectCircleCandidates(pawn, circle);
            var cand = candidates.FirstOrDefault(c => c.TargetKey == targetKey && c.Book?.def == book.def)
                ?? candidates.FirstOrDefault(c => c.TargetKey == targetKey);
            if (cand == null)
                return false;

            Thing actualBook = IsAccessibleThing(pawn, circle, book) && book.def == cand.Book.def ? book : cand.Book;
            if (!IsAccessibleThing(pawn, circle, actualBook))
                return false;

            ComputeRitualReagents(pawn, circle, cand.RequiresMagic, cand.RequiresMight,
                out int magNeeded, out Thing optGem);
            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            int haveMag = CountAccessibleDef(pawn, circle, magDef, out var magPlan, magNeeded);
            if (haveMag < magNeeded)
                return false;

            string martialChoice = null;
            if (cand.Kind == CircleTargetKind.BetaMartial)
            {
                var choices = JobDriver_GladiatorInitiation.ChoiceOptions(cand.BetaMartialId);
                if (choices.Length == 0) return false;
                int clamped = Mathf.Clamp(choiceIndex, 0, choices.Length - 1);
                martialChoice = choices[clamped];
                if (!JobDriver_GladiatorInitiation.CanGrantMulticlassFoundation(pawn, cand.BetaMartialId, martialChoice))
                    return false;
            }
            else if (cand.Kind == CircleTargetKind.BetaMagic && !ClassInitiation.CanGrantMulticlassMagicFoundation(pawn, cand.BetaProfile))
                return false;
            else if (cand.Kind == CircleTargetKind.BetaCustom && !CustomClassProgression.CanGrantMulticlassCustomBase(pawn, cand.CustomClass))
                return false;

            // Consume reagents atomically after all eligibility checks succeed.
            actualBook.SplitOff(1).Destroy(DestroyMode.Vanish);
            if (optGem != null && !optGem.Destroyed && optGem.stackCount >= 1)
                optGem.SplitOff(1).Destroy(DestroyMode.Vanish);
            foreach (var (stack, take) in magPlan)
            {
                if (take > 0 && stack != null && !stack.Destroyed)
                    stack.SplitOff(take).Destroy(DestroyMode.Vanish);
            }

            bool ok = false;
            switch (cand.Kind)
            {
                case CircleTargetKind.BetaMagic:
                    ok = ClassInitiation.GrantMulticlassMagicFoundation(pawn, cand.BetaProfile);
                    break;
                case CircleTargetKind.BetaMartial:
                    ok = JobDriver_GladiatorInitiation.GrantMulticlassFoundation(pawn, cand.BetaMartialId, martialChoice);
                    break;
                case CircleTargetKind.BetaCustom:
                    ok = CustomClassProgression.GrantMulticlassCustomBase(pawn, cand.CustomClass);
                    break;
                case CircleTargetKind.ClassicBuiltIn:
                case CircleTargetKind.ClassicCustom:
                    ok = GrantClassicMulticlass(pawn, cand);
                    break;
            }

            if (!ok) return false;

            if (circle.Spawned && circle.Map != null && TorannMagicDefOf.TM_MagicCircleED != null)
            {
                try { circle.DoActiveEffecter(); }
                catch { /* Effecter definitions may be stubbed in headless unit tests */ }
            }

            SafeNotify(
                Tr("TM_Multiclass_AwakenedMsg",
                    "{0} has awakened an additional class through the Magic Circle: {1}!",
                    pawn.LabelShort, cand.DisplayName),
                pawn, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        private static bool GrantClassicMulticlass(Pawn pawn, CircleTargetCandidate cand)
        {
            if (pawn?.story?.traits == null || cand?.ClassicTrait == null) return false;
            if (pawn.story.traits.HasTrait(cand.ClassicTrait)) return false;

            TM_PawnTracker.EnsureClassComps(pawn);
            var compMagic = pawn.GetCompAbilityUserMagic();
            var compMight = pawn.GetCompAbilityUserMight();

            if (cand.ClassicFullTome && TorannMagicDefOf.TM_Uncertainty != null && pawn.health?.hediffSet != null)
                HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_Uncertainty, 0.2f);

            if (cand.RequiresMagic)
            {
                foreach (var t in pawn.story.traits.allTraits.Where(x => x.def == TorannMagicDefOf.TM_Gifted).ToList())
                    pawn.story.traits.RemoveTrait(t);
            }
            if (cand.RequiresMight)
            {
                foreach (var t in pawn.story.traits.allTraits.Where(x => x.def == TorannMagicDefOf.PhysicalProdigy).ToList())
                    pawn.story.traits.RemoveTrait(t);
            }

            int degree = cand.CustomClass?.traitDegree ?? 0;
            if (cand.CustomClass != null)
            {
                int idx = TM_ClassUtility.CustomClasses?.IndexOf(cand.CustomClass) ?? -1;
                if (cand.CustomClass.isMage && compMagic != null && compMagic.customClass == null)
                {
                    if (idx >= 0) compMagic.customIndex = idx;
                    compMagic.customClass = cand.CustomClass;
                }
                if (cand.CustomClass.isFighter && compMight != null && compMight.customClass == null)
                {
                    if (idx >= 0) compMight.customIndex = idx;
                    compMight.customClass = cand.CustomClass;
                }
            }

            if (cand.ClassicTrait == TorannMagicDefOf.Priest && pawn.skills != null && pawn.workSettings != null)
                CompUseEffect_LearnMagic.FixPriestSkills(pawn);
            else if (cand.ClassicTrait == TorannMagicDefOf.TM_Bard && pawn.skills != null && pawn.workSettings != null)
                CompUseEffect_LearnMagic.FixBardSkills(pawn);

            pawn.story.traits.GainTrait(new Trait(cand.ClassicTrait, degree, false));

            if (cand.ClassicTrait == TorannMagicDefOf.Gladiator && compMight != null)
                compMight.skill_Sprint = true;
            else if (cand.ClassicTrait == TorannMagicDefOf.TM_SuperSoldier && pawn.health?.hediffSet != null && TorannMagicDefOf.TM_SS_SerumHD != null)
                HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_SS_SerumHD, 0.1f);

            TM_PawnTracker.ResolveComps(pawn);
            if (cand.RequiresMagic && compMagic != null)
            {
                compMagic.SetIsMagicUser();
                if (compMagic.IsMagicUser)
                {
                    if (TorannMagicDefOf.TM_MagicUserHD?.hediffClass != null)
                        compMagic.ResolveMana();
                    if (!compMagic.Initialized && !compMagic.magicPowersInitialized)
                    {
                        TM_ClassState.GrantCurrentMagicStarts(compMagic);
                        compMagic.magicPowersInitialized = true;
                    }
                }
            }
            if (cand.RequiresMight && compMight != null)
            {
                compMight.SetIsMightUser();
                if (compMight.IsMightUser)
                {
                    if (TorannMagicDefOf.TM_MightUserHD?.hediffClass != null)
                        compMight.ResolveStamina();
                    if (!compMight.Initialized && !compMight.mightPowersInitialized)
                    {
                        TM_ClassState.GrantCurrentMightStarts(compMight);
                        compMight.mightPowersInitialized = true;
                    }
                }
            }

            TM_ClassGenes.SyncClassGenes(pawn);
            VanillaBridgeSync.Sync(pawn);
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills?.Notify_SkillDisablesChanged();
            return true;
        }
    }
}
