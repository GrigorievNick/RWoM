using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Guidance;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Builds rich, cross-linked, interactive encyclopedia entries for the Grimoire Wiki
    /// while preserving full compatibility with SpellWiki and BestiaryWiki.
    /// </summary>
    internal static class GrimoireWikiBuilder
    {
        private static readonly Dictionary<string, (string traitName, string bookName, string powerList, (string ability, InitiationStage stage)[] staged)> BuiltInMightCatalog =
            new Dictionary<string, (string, string, string, (string, InitiationStage)[])>(StringComparer.Ordinal)
            {
                ["rwom.gladiator"] = ("Gladiator", "BookOfGladiator", "MightPowersG", new[]
                {
                    ("TM_Sprint", InitiationStage.Foundation),
                    ("TM_Grapple", InitiationStage.Foundation),
                    ("TM_GladiatorManeuver", InitiationStage.Foundation),
                    ("TM_Fortitude", InitiationStage.Adept),
                    ("TM_Cleave", InitiationStage.Master),
                    ("TM_GladiatorSweep", InitiationStage.Master),
                    ("TM_Whirlwind", InitiationStage.Ascended)
                }),
                ["rwom.sniper"] = ("TM_Sniper", "BookOfSniper", "MightPowersS", new[]
                {
                    ("TM_SniperFocus", InitiationStage.Foundation),
                    ("TM_AntiArmor", InitiationStage.Foundation),
                    ("TM_Headshot", InitiationStage.Adept),
                    ("TM_DisablingShot", InitiationStage.Master),
                    ("TM_ShadowSlayer", InitiationStage.Ascended)
                }),
                ["rwom.bladedancer"] = ("Bladedancer", "BookOfBladedancer", "MightPowersB", new[]
                {
                    ("TM_BladeFocus", InitiationStage.Foundation),
                    ("TM_BladeArt", InitiationStage.Foundation),
                    ("TM_BladePassage", InitiationStage.Foundation),
                    ("TM_BladeSpin", InitiationStage.Adept),
                    ("TM_SeismicSlash", InitiationStage.Master),
                    ("TM_PhaseStrike", InitiationStage.Ascended),
                    ("TM_BladeSevenSteps", InitiationStage.Ascended)
                }),
                ["rwom.ranger"] = ("Ranger", "BookOfWoods", "MightPowersR", new[]
                {
                    ("TM_BowTraining", InitiationStage.Foundation),
                    ("TM_RangerTraining", InitiationStage.Foundation),
                    ("TM_AnimalFriend", InitiationStage.Foundation),
                    ("TM_PoisonTrap", InitiationStage.Adept),
                    ("TM_RangerSafeTrail", InitiationStage.Adept),
                    ("TM_RangerBreakthrough", InitiationStage.Master),
                    ("TM_ArrowStorm", InitiationStage.Ascended)
                }),
                ["rwom.faceless"] = ("Faceless", "BookOfFaceless", "MightPowersF", new[]
                {
                    ("TM_Disguise", InitiationStage.Foundation),
                    ("TM_Mimic", InitiationStage.Foundation),
                    ("TM_FacelessEcho", InitiationStage.Foundation),
                    ("TM_Transpose", InitiationStage.Adept),
                    ("TM_Reversal", InitiationStage.Master),
                    ("TM_Possess", InitiationStage.Ascended)
                }),
                ["rwom.psionic"] = ("TM_Psionic", "BookOfPsionic", "MightPowersP", new[]
                {
                    ("TM_PsionicAugmentation", InitiationStage.Foundation),
                    ("TM_PsionicBarrier", InitiationStage.Foundation),
                    ("TM_PsionicBlast", InitiationStage.Adept),
                    ("TM_PsionicDash", InitiationStage.Master),
                    ("TM_PsionicStorm", InitiationStage.Ascended),
                    ("TM_PsionicKineticCrucible", InitiationStage.Ascended)
                }),
                ["rwom.deathknight"] = ("DeathKnight", "BookOfDeathKnight", "MightPowersDK", new[]
                {
                    ("TM_Shroud", InitiationStage.Foundation),
                    ("TM_WaveOfFear", InitiationStage.Foundation),
                    ("TM_Spite", InitiationStage.Adept),
                    ("TM_LifeSteal", InitiationStage.Master),
                    ("TM_GraveBlade", InitiationStage.Ascended)
                }),
                ["rwom.monk"] = ("TM_Monk", "BookOfMonk", "MightPowersM", new[]
                {
                    ("TM_Chi", InitiationStage.Foundation),
                    ("TM_MindOverBody", InitiationStage.Foundation),
                    ("TM_Meditate", InitiationStage.Foundation),
                    ("TM_MonkPalmSeal", InitiationStage.Foundation),
                    ("TM_TigerStrike", InitiationStage.Adept),
                    ("TM_DragonStrike", InitiationStage.Master),
                    ("TM_ChiBurst", InitiationStage.Ascended),
                    ("TM_MonkSilentMeridian", InitiationStage.Ascended)
                }),
                ["rwom.commander"] = ("TM_Commander", "BookOfCommander", "MightPowersC", new[]
                {
                    ("TM_StayAlert", InitiationStage.Foundation),
                    ("TM_CommanderWorkCrew", InitiationStage.Foundation),
                    ("TM_ProvisionerAura", InitiationStage.Foundation),
                    ("TM_TaskMasterAura", InitiationStage.Foundation),
                    ("TM_MoveOut", InitiationStage.Adept),
                    ("TM_HoldTheLine", InitiationStage.Master),
                    ("TM_CommanderRally", InitiationStage.Master),
                    ("TM_CommanderAura", InitiationStage.Ascended),
                    ("TM_CommanderOperationEvac", InitiationStage.Ascended),
                    ("TM_CommanderOperationAid", InitiationStage.Ascended)
                }),
                ["rwom.supersoldier"] = ("TM_SuperSoldier", "TM_SuperSoldierFieldManual", "MightPowersSS", new[]
                {
                    ("TM_CQC", InitiationStage.Foundation),
                    ("TM_FirstAid", InitiationStage.Foundation),
                    ("TM_PistolSpec", InitiationStage.Foundation),
                    ("TM_RifleSpec", InitiationStage.Foundation),
                    ("TM_ShotgunSpec", InitiationStage.Foundation),
                    ("TM_SuperSoldierFieldDressing", InitiationStage.Adept),
                    ("TM_PistolWhip", InitiationStage.Master),
                    ("TM_SuppressingFire", InitiationStage.Master),
                    ("TM_Mk203GL", InitiationStage.Master),
                    ("TM_Buckshot", InitiationStage.Master),
                    ("TM_BreachingCharge", InitiationStage.Master),
                    ("TM_60mmMortar", InitiationStage.Ascended)
                }),
                ["rwom.apothecary"] = ("TM_Apothecary", "BookOfApothecary", "MightPowersApothecary", new[]
                {
                    ("TM_Herbalist", InitiationStage.Foundation),
                    ("TM_SoothingBalm", InitiationStage.Foundation),
                    ("TM_FireSuppressionFlask", InitiationStage.Adept),
                    ("TM_ApothecaryAntitoxin", InitiationStage.Adept),
                    ("TM_PoisonFlask", InitiationStage.Master),
                    ("TM_Elixir", InitiationStage.Ascended),
                    ("TM_ApothecaryGoldenHour", InitiationStage.Ascended)
                }),
                ["rwom.shadowwalker"] = ("TM_TheShadow", "BookOfShadow", "MightPowersShadow", new[]
                {
                    ("TM_ShadowStrike", InitiationStage.Foundation),
                    ("TM_Nightshade", InitiationStage.Foundation),
                    ("TM_VeilOfShadows", InitiationStage.Master)
                })
            };

        private static bool IsRankVariantOfPresent(string defName, HashSet<string> allNames)
        {
            foreach (string suffix in new[] { "_III", "_II", "_I" })
            {
                if (defName.EndsWith(suffix, StringComparison.Ordinal))
                {
                    string baseName = defName.Substring(0, defName.Length - suffix.Length);
                    if (allNames.Contains(baseName)) return true;
                }
            }
            return false;
        }

        private static List<TMAbilityDef> DeduplicateBaseAbilityDefs(IEnumerable<TMAbilityDef> raw)
        {
            var result = new List<TMAbilityDef>();
            if (raw == null) return result;
            var materialized = raw.Where(a => a != null).ToList();
            var names = new HashSet<string>(materialized.Select(a => a.defName), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ab in materialized)
            {
                if (!seen.Add(ab.defName)) continue;
                if (IsRankVariantOfPresent(ab.defName, names)) continue;
                result.Add(ab);
            }
            return result;
        }

        internal static List<WikiClassAbility> BuildClassAbilitiesForProfile(ClassDisciplineDef profile, MagicData magicData, MightData mightData)
        {
            var list = new List<WikiClassAbility>();
            if (profile == null) return list;
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void Add(TMAbilityDef ab, InitiationStage? stage, bool isMartial, bool optional = false)
            {
                if (ab == null || !seen.Add(ab.defName)) return;
                list.Add(new WikiClassAbility
                {
                    Ability = ab,
                    Stage = stage,
                    IsMartial = isMartial,
                    IsScrollOrOptional = optional
                });
            }

            TraitDef resolvedTrait = profile.legacyTrait;
            if (resolvedTrait == null && BuiltInMightCatalog.TryGetValue(profile.profileId ?? "", out var mMeta))
                resolvedTrait = DefDatabase<TraitDef>.GetNamedSilentFail(mMeta.traitName);

            var customCls = CustomClassProgression.FindClassByProfileId(profile.profileId)
                ?? (resolvedTrait != null ? TM_ClassUtility.CustomClasses?.FirstOrDefault(c => c?.classTrait == resolvedTrait && !c.isAdvancedClass) : null);

            // 1. Explicit staged spells on ClassDisciplineDef
            if (profile.spells != null)
            {
                foreach (var s in profile.spells)
                {
                    if (s?.ability == null) continue;
                    bool isMartial = profile.domain == DisciplineDomain.Might
                        || (customCls != null && customCls.isFighter && customCls.classFighterAbilities?.Contains(s.ability) == true
                            && !(customCls.isMage && customCls.classMageAbilities?.Contains(s.ability) == true));
                    Add(s.ability, s.stage, isMartial);
                }
            }

            // 2. Built-in Might career catalog (populates stage-tagged skills + career tools for all 12 Might disciplines)
            if (BuiltInMightCatalog.TryGetValue(profile.profileId ?? "", out var mightSpec))
            {
                foreach (var (abName, st) in mightSpec.staged)
                    Add(DefDatabase<TMAbilityDef>.GetNamedSilentFail(abName), st, isMartial: true);

                var powers = TM_ClassGroups.ResolveMightList(mightData, mightSpec.powerList);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef root)
                            Add(root, InitiationStage.Foundation, isMartial: true);
                    }
                }
            }

            // 3. Wanderer / Wayfarer dual-vocation coverage
            if (profile.profileId == "rwom.wanderer")
            {
                Add(TorannMagicDefOf.TM_WayfarerCraft, InitiationStage.Foundation, isMartial: true);
                Add(TorannMagicDefOf.TM_FieldTraining, InitiationStage.Foundation, isMartial: true);
            }

            // 4. Merge any additional class abilities & learnable scrolls from matching TM_CustomClass (e.g. Empath's Incite Passion & Fade Emotions, Shadow's full hybrid kit, Golemancer brands)
            if (customCls != null && profile.profileId != "rwom.shadowwalker")
            {
                if (customCls.isMage && customCls.classMageAbilities != null)
                {
                    foreach (var ab in DeduplicateBaseAbilityDefs(customCls.classMageAbilities))
                    {
                        InitiationStage fallbackStage = ab.defName == "TM_IncitePassion" ? InitiationStage.Master
                            : (ab.defName == "TM_Blink" || ab.defName == "TM_Summon") ? InitiationStage.Adept
                            : InitiationStage.Foundation;
                        Add(ab, fallbackStage, isMartial: false);
                    }
                }
                if (customCls.isFighter && customCls.classFighterAbilities != null)
                {
                    foreach (var ab in DeduplicateBaseAbilityDefs(customCls.classFighterAbilities))
                    {
                        InitiationStage fallbackStage = ab.defName == "TM_VeilOfShadows" ? InitiationStage.Adept : InitiationStage.Foundation;
                        Add(ab, fallbackStage, isMartial: true);
                    }
                }

                var classScrolls = new List<(ThingDef scroll, bool martial)>();
                if (customCls.learnableSpells != null)
                    classScrolls.AddRange(customCls.learnableSpells.Where(s => s != null).Select(s => (s, false)));
                if (customCls.learnableSkills != null)
                    classScrolls.AddRange(customCls.learnableSkills.Where(s => s != null).Select(s => (s, !customCls.isMage)));

                foreach (var (scroll, martialScroll) in classScrolls)
                {
                    var scrollAb = DefDatabase<TMAbilityDef>.AllDefsListForReading.FirstOrDefault(a => a?.learnItem == scroll);
                    if (scrollAb != null)
                    {
                        bool isMart = martialScroll || (scrollAb.abilityClass != null && typeof(MightAbility).IsAssignableFrom(scrollAb.abilityClass));
                        Add(scrollAb, null, isMart, optional: true);
                    }
                }
            }

            // 5. Merge any remaining powers from the profile's magicPowerList (e.g. shared/scroll powers in MagicPowersIF, MagicPowersN, etc.)
            if (!string.IsNullOrEmpty(profile.magicPowerList)
                && profile.magicPowerList != "magicPowerCustom"
                && profile.magicPowerList.StartsWith("magicPower", StringComparison.Ordinal))
            {
                var powers = TM_ClassGroups.ResolveMagicList(magicData, profile.magicPowerList);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef root)
                            Add(root, p.requiresScroll ? (InitiationStage?)null : InitiationStage.Foundation, isMartial: false, optional: p.requiresScroll);
                    }
                }
            }

            // 6. Exclusive class scrolls from SpellWiki.ScrollProfile (e.g. Fade Emotions on Empath, Cauterize Wound / Heat Shield on Fire Mage, Brands on Golemancer)
            if (!string.IsNullOrEmpty(profile.profileId))
            {
                foreach (var ab in DefDatabase<TMAbilityDef>.AllDefsListForReading)
                {
                    if (ab?.learnItem == null) continue;
                    if (SpellWiki.ScrollProfile(ab.learnItem) == profile.profileId)
                        Add(ab, null, isMartial: false, optional: true);
                }
            }

            return list;
        }

        internal static List<TMAbilityDef> ResolveStageAbilities(ClassDisciplineDef profile, InitiationStage stage, DisciplineDomain? domainFilter = null)
        {
            if (profile == null) return new List<TMAbilityDef>();
            var all = BuildClassAbilitiesForProfile(profile, new MagicData(), new MightData());
            return all.Where(a => !a.IsScrollOrOptional && a.Stage == stage
                    && (!domainFilter.HasValue
                        || (domainFilter.Value == DisciplineDomain.Might && a.IsMartial)
                        || (domainFilter.Value == DisciplineDomain.Magic && !a.IsMartial)
                        || domainFilter.Value == DisciplineDomain.WarriorMage))
                .Select(a => a.Ability)
                .Distinct()
                .ToList();
        }

        internal static List<WikiEntry> BuildClasses(Pawn pawn)
        {
            var result = new List<WikiEntry>();
            var coveredTraits = new HashSet<string>(StringComparer.Ordinal);
            var coveredLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ClassProgressionState state = null;
            bool enrolled = pawn != null && ClassIdentity.TryGetState(pawn, out state);
            var magicData = new MagicData();
            var mightData = new MightData();
            _ = magicData.MagicPowersCustom;
            _ = mightData.MightPowersCustom;

            foreach (var profile in DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                .Concat(CustomClassProgression.AllProfiles())
                .Where(p => p != null && !string.IsNullOrEmpty(p.profileId))
                .OrderBy(p => ClassIdentity.DisciplineLabel(p.profileId), StringComparer.CurrentCultureIgnoreCase))
            {
                TraitDef resolvedTrait = profile.legacyTrait;
                ThingDef resolvedBook = profile.foundationBook;
                if (BuiltInMightCatalog.TryGetValue(profile.profileId, out var mMeta))
                {
                    resolvedTrait ??= DefDatabase<TraitDef>.GetNamedSilentFail(mMeta.traitName);
                    resolvedBook ??= DefDatabase<ThingDef>.GetNamedSilentFail(mMeta.bookName);
                }
                if (resolvedTrait != null && profile.profileId != "rwom.shadowwalker")
                    coveredTraits.Add(resolvedTrait.defName);
                if (profile.profileId == "rwom.wanderer")
                    coveredTraits.Add("TM_Wayfarer");

                string label = ClassIdentity.DisciplineLabel(profile.profileId);
                coveredLabels.Add(label);
                var classAbilities = BuildClassAbilitiesForProfile(profile, magicData, mightData);
                bool hasBothDomains = classAbilities.Any(a => !a.IsMartial) && classAbilities.Any(a => a.IsMartial);
                string domainCat = (profile.domain == DisciplineDomain.WarriorMage || (profile.profileId == "rwom.shadow" && hasBothDomains))
                    ? "Hybrid"
                    : profile.domain == DisciplineDomain.Magic ? "Magic"
                    : profile.domain == DisciplineDomain.Might ? "Might" : "Hybrid";

                var path = enrolled ? state.Find(profile.profileId) : null;
                bool isPawnClass = path != null || (resolvedTrait != null && profile.profileId != "rwom.shadowwalker" && pawn?.story?.traits?.HasTrait(resolvedTrait) == true);

                var tags = new List<string> { domainCat };
                if (isPawnClass) tags.Add("MyPawn");

                var bodyParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(profile.description))
                    bodyParts.Add(profile.description);
                else if (resolvedTrait?.degreeDatas?.FirstOrDefault()?.description is string traitDesc && !string.IsNullOrWhiteSpace(traitDesc))
                    bodyParts.Add(FormatTraitDesc(traitDesc, pawn));

                if (profile.profileId == "rwom.chaos")
                    bodyParts.Add("TM_ChaosRoadmap".Translate().ToString());

                if (path != null)
                {
                    bodyParts.Add("TM_WikiClassCurrentStage".Translate(("TM_ProgressionStage_" + path.Stage).Translate()));
                }

                var relatedThings = new List<ThingDef>();
                if (resolvedBook != null) relatedThings.Add(resolvedBook);
                if (profile.adeptBook != null && !relatedThings.Contains(profile.adeptBook)) relatedThings.Add(profile.adeptBook);
                if (profile.masterBook != null && !relatedThings.Contains(profile.masterBook)) relatedThings.Add(profile.masterBook);
                if (profile.profileId == "rwom.supersoldier" && TorannMagicDefOf.BookOfSuperSoldier != null && !relatedThings.Contains(TorannMagicDefOf.BookOfSuperSoldier))
                    relatedThings.Add(TorannMagicDefOf.BookOfSuperSoldier);
                var offeringName = CustomClassProgression.IsCustomProfileId(profile.profileId) ? null : ClassAscension.OfferingDefName(profile.profileId);
                if (!string.IsNullOrEmpty(offeringName))
                {
                    var offering = DefDatabase<ThingDef>.GetNamedSilentFail(offeringName);
                    if (offering != null && !relatedThings.Contains(offering)) relatedThings.Add(offering);
                }

                var links = new List<WikiLink>();
                foreach (var ca in classAbilities)
                {
                    var sec = ca.IsMartial ? WikiSection.Martial : WikiSection.Spells;
                    string prefix = ca.IsMartial ? "martial:" : "spell:";
                    links.Add(new WikiLink(ca.Ability.LabelCap, sec, prefix + ca.Ability.defName));
                }

                var entry = new WikiEntry(label, string.Join("\n\n", bodyParts), resolvedBook ?? profile.masterBook)
                {
                    Id = "class:" + profile.profileId,
                    Subtitle = ("TM_WikiDomain_" + domainCat).Translate().ToString() + (isPawnClass ? " · " + "TM_WikiOnPawn".Translate().ToString() : ""),
                    Category = domainCat,
                    LearnedByPawn = isPawnClass,
                    Discipline = profile,
                    ClassTrait = resolvedTrait,
                    ClassId = profile.profileId,
                    ClassAbilities = classAbilities,
                    RelatedThings = relatedThings,
                    Links = links,
                    Tags = tags
                };
                result.Add(entry);
            }

            // Add classic Magic classes not covered by a ClassDisciplineDef (e.g. Lich)
            foreach (var map in TM_ClassGroups.MagicEntriesField)
            {
                if (coveredTraits.Contains(map.trait)) continue;
                var trait = DefDatabase<TraitDef>.GetNamedSilentFail(map.trait);
                if (trait == null) continue;
                coveredTraits.Add(map.trait);
                string label = TraitLabel(trait);
                if (!coveredLabels.Add(label)) continue;
                bool hasTrait = pawn?.story?.traits?.HasTrait(trait) == true;
                var links = new List<WikiLink>();
                var classAbilities = new List<WikiClassAbility>();
                var powers = TM_ClassGroups.ResolveMagicList(magicData, map.field);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef ab)
                        {
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Spells, "spell:" + ab.defName));
                            classAbilities.Add(new WikiClassAbility { Ability = ab, IsMartial = false, IsScrollOrOptional = p.requiresScroll });
                        }
                    }
                }
                string desc = FormatTraitDesc(trait.degreeDatas?.FirstOrDefault()?.description, pawn);
                var entry = new WikiEntry(label, desc, null)
                {
                    Id = "class:trait:" + trait.defName,
                    Subtitle = "TM_WikiDomain_Magic".Translate().ToString() + " · " + "TM_WikiClassicTag".Translate().ToString() + (hasTrait ? " · " + "TM_WikiOnPawn".Translate().ToString() : ""),
                    Category = "Magic",
                    LearnedByPawn = hasTrait,
                    ClassTrait = trait,
                    ClassAbilities = classAbilities,
                    Links = links,
                    Tags = hasTrait ? new List<string> { "Magic", "MyPawn" } : new List<string> { "Magic" }
                };
                result.Add(entry);
            }

            // Add classic Might classes not covered by a ClassDisciplineDef
            foreach (var map in TM_ClassGroups.MightEntriesField)
            {
                if (coveredTraits.Contains(map.trait)) continue;
                var trait = DefDatabase<TraitDef>.GetNamedSilentFail(map.trait);
                if (trait == null) continue;
                coveredTraits.Add(map.trait);
                string label = TraitLabel(trait);
                if (!coveredLabels.Add(label)) continue;
                bool hasTrait = pawn?.story?.traits?.HasTrait(trait) == true;
                var links = new List<WikiLink>();
                var classAbilities = new List<WikiClassAbility>();
                var powers = TM_ClassGroups.ResolveMightList(mightData, map.list);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef ab)
                        {
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Martial, "martial:" + ab.defName));
                            classAbilities.Add(new WikiClassAbility { Ability = ab, IsMartial = true, IsScrollOrOptional = ab.learnItem != null });
                        }
                    }
                }
                string desc = FormatTraitDesc(trait.degreeDatas?.FirstOrDefault()?.description, pawn);
                var entry = new WikiEntry(label, desc, null)
                {
                    Id = "class:trait:" + trait.defName,
                    Subtitle = "TM_WikiDomain_Might".Translate().ToString() + " · " + "TM_WikiClassicTag".Translate().ToString() + (hasTrait ? " · " + "TM_WikiOnPawn".Translate().ToString() : ""),
                    Category = "Might",
                    LearnedByPawn = hasTrait,
                    ClassTrait = trait,
                    ClassAbilities = classAbilities,
                    Links = links,
                    Tags = hasTrait ? new List<string> { "Might", "MyPawn" } : new List<string> { "Might" }
                };
                result.Add(entry);
            }

            // Add hidden/special built-in TM_CustomClass entries (e.g. Possessor) not yet covered
            if (TM_ClassUtility.CustomClasses != null)
            {
                foreach (var cls in TM_ClassUtility.CustomClasses)
                {
                    if (cls?.classTrait == null || cls.isAdvancedClass || cls.classTrait.defName == "TM_Possessed") continue;
                    if (!coveredTraits.Add(cls.classTrait.defName)) continue;
                    string label = TraitLabel(cls.classTrait, cls.traitDegree);
                    if (!coveredLabels.Add(label)) continue;
                    bool hasTrait = pawn?.story?.traits?.HasTrait(cls.classTrait) == true;
                    string domainCat = cls.isMage && cls.isFighter ? "Hybrid" : cls.isMage ? "Magic" : "Might";
                    var links = new List<WikiLink>();
                    var classAbilities = new List<WikiClassAbility>();
                    if (cls.isMage && cls.classMageAbilities != null)
                    {
                        foreach (var ab in DeduplicateBaseAbilityDefs(cls.classMageAbilities))
                        {
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Spells, "spell:" + ab.defName));
                            classAbilities.Add(new WikiClassAbility { Ability = ab, IsMartial = false });
                        }
                    }
                    if (cls.isFighter && cls.classFighterAbilities != null)
                    {
                        foreach (var ab in DeduplicateBaseAbilityDefs(cls.classFighterAbilities))
                        {
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Martial, "martial:" + ab.defName));
                            classAbilities.Add(new WikiClassAbility { Ability = ab, IsMartial = true });
                        }
                    }
                    string desc = FormatTraitDesc(cls.classTrait.degreeDatas?.FirstOrDefault(d => d.degree == cls.traitDegree)?.description
                        ?? cls.classTrait.degreeDatas?.FirstOrDefault()?.description, pawn);
                    var entry = new WikiEntry(label, desc, cls.fullScript ?? cls.tornScript)
                    {
                        Id = "class:trait:" + cls.classTrait.defName,
                        Subtitle = ("TM_WikiDomain_" + domainCat).Translate().ToString() + " · " + "TM_WikiClassicTag".Translate().ToString() + (hasTrait ? " · " + "TM_WikiOnPawn".Translate().ToString() : ""),
                        Category = domainCat,
                        LearnedByPawn = hasTrait,
                        ClassTrait = cls.classTrait,
                        ClassAbilities = classAbilities,
                        RelatedThings = (cls.fullScript ?? cls.tornScript) != null ? new List<ThingDef> { cls.fullScript ?? cls.tornScript } : new List<ThingDef>(),
                        Links = links,
                        Tags = hasTrait ? new List<string> { domainCat, "MyPawn" } : new List<string> { domainCat }
                    };
                    result.Add(entry);
                }
            }

            return result.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static List<TMAbilityDef> ResolveRankFamily(TMAbilityDef root, List<TMAbilityDef> existing = null)
        {
            var ranks = existing != null ? existing.Where(r => r != null).Distinct().ToList() : new List<TMAbilityDef>();
            if (root != null && !ranks.Contains(root)) ranks.Insert(0, root);
            if (root != null && ranks.Count <= 1)
            {
                foreach (string suffix in new[] { "_I", "_II", "_III" })
                {
                    var variant = DefDatabase<TMAbilityDef>.GetNamedSilentFail(root.defName + suffix);
                    if (variant != null && !ranks.Contains(variant)) ranks.Add(variant);
                }
            }
            return ranks;
        }

        internal static List<WikiEntry> BuildSpells(Pawn pawn)
        {
            var baseEntries = SpellWiki.Entries(pawn).ToList();
            var content = TorannMagicDefOf.TM_Firebolt?.modContentPack;
            var data = new MagicData();
            _ = data.MagicPowersCustom;

            var byLabel = new Dictionary<string, (TMAbilityDef root, List<TMAbilityDef> ranks)>(StringComparer.CurrentCultureIgnoreCase);
            var byDef = new Dictionary<TMAbilityDef, List<TMAbilityDef>>();
            foreach (var power in data.AllMagicPowers)
            {
                if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                var ranks = ResolveRankFamily(root, power.TMabilityDefs.OfType<TMAbilityDef>().ToList());
                if (!byDef.ContainsKey(root)) byDef[root] = ranks;
                if (content != null && root.modContentPack != content) continue;
                if (!byLabel.ContainsKey(root.LabelCap)) byLabel[root.LabelCap] = (root, ranks);
            }
            foreach (var ab in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {
                if (ab == null || IsRankVariantOfPresent(ab.defName, new HashSet<string>(byDef.Keys.Select(k => k.defName), StringComparer.Ordinal))) continue;
                bool isMagicAb = (ab.abilityClass != null && typeof(MagicAbility).IsAssignableFrom(ab.abilityClass))
                    || ab.manaCost > 0f || ab.needCost > 0f || ab.bloodCost > 0f;
                if (!isMagicAb) continue;
                var ranks = ResolveRankFamily(ab);
                if (!byDef.ContainsKey(ab)) byDef[ab] = ranks;
                if ((content == null || ab.modContentPack == content) && !byLabel.ContainsKey(ab.LabelCap))
                    byLabel[ab.LabelCap] = (ab, ranks);
            }

            var compMagic = pawn?.GetCompAbilityUserMagic();
            var learnedDefs = new HashSet<TMAbilityDef>();
            if (compMagic?.ExistingMagicData != null)
            {
                foreach (var p in compMagic.ExistingMagicData.AllMagicPowers)
                {
                    if (p != null && p.learned)
                    {
                        foreach (var a in p.TMabilityDefs.OfType<TMAbilityDef>()) learnedDefs.Add(a);
                    }
                }
            }
            if (compMagic?.AbilityData?.Powers != null)
            {
                foreach (var pa in compMagic.AbilityData.Powers)
                {
                    if (pa?.Def is TMAbilityDef d) learnedDefs.Add(d);
                }
            }

            var noviceSet = new HashSet<TMAbilityDef>(NoviceLearning.Options);

            // Map ability -> classes (both built-in disciplines and classic/custom classes) for complete cross-links
            var classCatalog = BuildClasses(pawn);
            var abilityToClassLinks = new Dictionary<TMAbilityDef, List<(string label, string targetId)>>();
            foreach (var clsEntry in classCatalog)
            {
                if (clsEntry?.ClassAbilities == null) continue;
                foreach (var ca in clsEntry.ClassAbilities)
                {
                    if (ca == null || ca.IsMartial || ca.Ability == null) continue;
                    if (!abilityToClassLinks.TryGetValue(ca.Ability, out var owners))
                        abilityToClassLinks[ca.Ability] = owners = new List<(string, string)>();
                    if (!owners.Any(o => o.targetId == clsEntry.Id))
                        owners.Add((clsEntry.Title, clsEntry.Id));
                }
            }

            foreach (var entry in baseEntries)
            {
                var tags = new List<string>();
                var relatedThings = new List<ThingDef>();
                var links = new List<WikiLink>();

                if (entry.Icon != null)
                {
                    relatedThings.Add(entry.Icon);
                    tags.Add("Scrolls");
                }

                if (byLabel.TryGetValue(entry.Title, out var info))
                {
                    entry.Id = "spell:" + info.root.defName;
                    entry.Ability = info.root;
                    entry.Ranks = info.ranks;
                    bool learned = info.ranks.Any(r => learnedDefs.Contains(r));
                    entry.LearnedByPawn = learned;
                    if (learned) tags.Add("Learned");
                    if (noviceSet.Contains(info.root)) tags.Add("Novice");
                    if (Odyssey.SpaceSpellProgression.IsSpaceSpell(info.root)) tags.Add("Odyssey");

                    var subParts = new List<string>();
                    if (info.root.manaCost > 0f) subParts.Add("TM_WikiManaShort".Translate(Mathf.RoundToInt(info.root.manaCost * 100f)));
                    else if (!info.root.shouldInitialize) subParts.Add("TM_WikiPassiveShort".Translate());
                    if (info.ranks.Count > 1) subParts.Add("TM_WikiRanksShort".Translate(info.ranks.Count));
                    if (learned) subParts.Add("✓ " + "TM_WikiLearnedTag".Translate());
                    entry.Subtitle = string.Join(" · ", subParts);

                    if (abilityToClassLinks.TryGetValue(info.root, out var owners))
                    {
                        foreach (var o in owners)
                            links.Add(new WikiLink(o.label, WikiSection.Classes, o.targetId));
                    }
                    if (info.root.chainedAbility != null)
                        links.Add(new WikiLink(info.root.chainedAbility.LabelCap, WikiSection.Spells, "spell:" + info.root.chainedAbility.defName));
                }
                else
                {
                    entry.Id = "spell:title:" + entry.Title;
                }

                entry.RelatedThings = relatedThings;
                entry.Links = links;
                entry.Tags = tags;
            }

            // Append any class spells (Empath, Possessor, Wanderer, Kure, etc.) not already emitted by SpellWiki.Entries
            var seenSpellDefs = new HashSet<TMAbilityDef>(baseEntries.Where(e => e.Ability != null).Select(e => e.Ability));

            void AppendMissingSpell(TMAbilityDef root, ThingDef fallbackIcon = null)
            {
                if (root == null || !seenSpellDefs.Add(root)) return;
                var ranks = byDef.TryGetValue(root, out var rList) ? rList : ResolveRankFamily(root);
                bool learned = ranks.Any(r => learnedDefs.Contains(r));
                var tags = new List<string>();
                if (root.learnItem != null) tags.Add("Scrolls");
                if (learned) tags.Add("Learned");
                if (noviceSet.Contains(root)) tags.Add("Novice");
                var subParts = new List<string>();
                if (root.manaCost > 0f) subParts.Add("TM_WikiManaShort".Translate(Mathf.RoundToInt(root.manaCost * 100f)));
                else if (!root.shouldInitialize) subParts.Add("TM_WikiPassiveShort".Translate());
                if (ranks.Count > 1) subParts.Add("TM_WikiRanksShort".Translate(ranks.Count));
                if (learned) subParts.Add("✓ " + "TM_WikiLearnedTag".Translate());
                var links = new List<WikiLink>();
                if (abilityToClassLinks.TryGetValue(root, out var owners))
                {
                    foreach (var o in owners)
                        links.Add(new WikiLink(o.label, WikiSection.Classes, o.targetId));
                }
                if (root.chainedAbility != null)
                    links.Add(new WikiLink(root.chainedAbility.LabelCap, WikiSection.Spells, "spell:" + root.chainedAbility.defName));
                var body = !string.IsNullOrWhiteSpace(root.description) ? root.description : root.LabelCap.ToString();
                baseEntries.Add(new WikiEntry(root.LabelCap, body, root.learnItem ?? fallbackIcon)
                {
                    Id = "spell:" + root.defName,
                    Subtitle = string.Join(" · ", subParts),
                    Ability = root,
                    Ranks = ranks,
                    LearnedByPawn = learned,
                    RelatedThings = root.learnItem != null ? new List<ThingDef> { root.learnItem } : new List<ThingDef>(),
                    Links = links,
                    Tags = tags
                });
            }

            foreach (var clsEntry in classCatalog)
            {
                if (clsEntry?.ClassAbilities == null) continue;
                foreach (var ca in clsEntry.ClassAbilities)
                {
                    if (ca != null && !ca.IsMartial && ca.Ability != null)
                        AppendMissingSpell(ca.Ability, clsEntry.Icon);
                }
            }

            foreach (var profile in CustomClassProgression.AllProfiles())
            {
                var customCls = CustomClassProgression.FindClassByProfileId(profile.profileId);
                if (customCls == null || !customCls.isMage) continue;
                foreach (var power in CustomClassProgression.ResolveMagicPowers(data, customCls))
                {
                    if (power?.GetAbilityDef(0) is TMAbilityDef root)
                        AppendMissingSpell(root, customCls.fullScript);
                }
            }

            return baseEntries.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<WikiEntry> BuildMartial(Pawn pawn)
        {
            var result = new List<WikiEntry>();
            var content = TorannMagicDefOf.TM_Firebolt?.modContentPack;

            var data = new MightData();
            _ = data.MightPowersCustom;
            var compMight = pawn?.GetCompAbilityUserMight();
            var learnedDefs = new HashSet<TMAbilityDef>();
            if (compMight?.ExistingMightData != null)
            {
                foreach (var p in compMight.ExistingMightData.AllMightPowers)
                {
                    if (p != null && p.learned)
                    {
                        foreach (var a in p.TMabilityDefs.OfType<TMAbilityDef>()) learnedDefs.Add(a);
                    }
                }
            }
            if (compMight?.AbilityData?.Powers != null)
            {
                foreach (var pa in compMight.AbilityData.Powers)
                {
                    if (pa?.Def is TMAbilityDef d) learnedDefs.Add(d);
                }
            }

            // Map ability -> owning classes directly from BuildClasses so career abilities & all 12 Might disciplines resolve to 'class:rwom.*'
            var classCatalog = BuildClasses(pawn);
            var abilityClasses = new Dictionary<TMAbilityDef, List<(string label, string targetId)>>();
            foreach (var clsEntry in classCatalog)
            {
                if (clsEntry?.ClassAbilities == null) continue;
                foreach (var ca in clsEntry.ClassAbilities)
                {
                    if (ca == null || !ca.IsMartial || ca.Ability == null) continue;
                    if (!abilityClasses.TryGetValue(ca.Ability, out var owners))
                        abilityClasses[ca.Ability] = owners = new List<(string, string)>();
                    if (!owners.Any(o => o.targetId == clsEntry.Id))
                        owners.Add((clsEntry.Title, clsEntry.Id));
                }
            }

            var seen = new HashSet<TMAbilityDef>();

            void AddMartialEntry(TMAbilityDef root, List<TMAbilityDef> explicitRanks = null)
            {
                if (root == null || !seen.Add(root)) return;
                var ranks = ResolveRankFamily(root, explicitRanks);

                bool learned = ranks.Any(r => learnedDefs.Contains(r));
                bool passive = !root.shouldInitialize;
                var tags = new List<string>();
                if (learned) tags.Add("Learned");
                if (root.staminaCost > 0f) tags.Add("Stamina");
                if (passive) tags.Add("Passive");

                var bodyLines = new List<string>();
                if (!string.IsNullOrWhiteSpace(root.description)) bodyLines.Add(root.description);

                var links = new List<WikiLink>();
                if (abilityClasses.TryGetValue(root, out var owners) && owners.Count > 0)
                {
                    bodyLines.Add("TM_WikiMartialClasses".Translate(string.Join(", ", owners.Select(o => o.label))));
                    foreach (var o in owners) links.Add(new WikiLink(o.label, WikiSection.Classes, o.targetId));
                }
                if (root.requiredWeaponsOrCategories?.Count > 0)
                    bodyLines.Add("TM_WikiWeaponReq".Translate(string.Join(", ", root.requiredWeaponsOrCategories)));
                if (passive)
                    bodyLines.Add("TM_WikiPassiveNote".Translate());

                var subParts = new List<string>();
                if (root.staminaCost > 0f) subParts.Add("TM_WikiStaminaShort".Translate(Mathf.RoundToInt(root.staminaCost * 100f)));
                else if (passive) subParts.Add("TM_WikiPassiveShort".Translate());
                if (ranks.Count > 1) subParts.Add("TM_WikiRanksShort".Translate(ranks.Count));
                if (learned) subParts.Add("✓ " + "TM_WikiLearnedTag".Translate());

                var entry = new WikiEntry(root.LabelCap, string.Join("\n\n", bodyLines), root.learnItem)
                {
                    Id = "martial:" + root.defName,
                    Subtitle = string.Join(" · ", subParts),
                    Category = passive ? "Passive" : "Active",
                    LearnedByPawn = learned,
                    Ability = root,
                    Ranks = ranks,
                    RelatedThings = root.learnItem != null ? new List<ThingDef> { root.learnItem } : new List<ThingDef>(),
                    Links = links,
                    Tags = tags
                };
                result.Add(entry);
            }

            foreach (var power in data.AllMightPowers)
            {
                if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                if (content != null && root.modContentPack != content && !abilityClasses.ContainsKey(root)) continue;
                AddMartialEntry(root, power.TMabilityDefs.OfType<TMAbilityDef>().ToList());
            }

            foreach (var clsEntry in classCatalog)
            {
                if (clsEntry?.ClassAbilities == null) continue;
                foreach (var ca in clsEntry.ClassAbilities)
                {
                    if (ca != null && ca.IsMartial && ca.Ability != null)
                        AddMartialEntry(ca.Ability);
                }
            }

            return result.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<WikiEntry> BuildBestiary(Pawn pawn)
        {
            var baseEntries = BestiaryWiki.Entries(pawn).ToList();
            var familyByRace = new Dictionary<ThingDef, BestiaryFamilyDef>();
            foreach (var family in DefDatabase<BestiaryFamilyDef>.AllDefsListForReading)
            {
                if (family?.creatures == null) continue;
                foreach (var c in family.creatures)
                    if (c != null && !familyByRace.ContainsKey(c)) familyByRace[c] = family;
            }

            foreach (var entry in baseEntries)
            {
                var race = entry.Icon;
                entry.Id = race != null ? "bestiary:" + race.defName : "bestiary:title:" + entry.Title;
                var relatedThings = new List<ThingDef>();
                var links = new List<WikiLink>();
                var tags = new List<string>();
                string category = "Summons";

                if (race != null)
                {
                    relatedThings.Add(race);
                    var golem = DefDatabase<TM_GolemDef>.AllDefsListForReading.FirstOrDefault(g => g.golemDef == race);
                    if (golem != null)
                    {
                        category = "Golems";
                        if (golem.golemWorkstationDef != null) relatedThings.Add(golem.golemWorkstationDef);
                    }
                    else if (familyByRace.TryGetValue(race, out var fam))
                    {
                        if (fam.encounterKey != null && (fam.encounterKey.Contains("Demon") || fam.encounterKey.Contains("Skeleton") || fam.encounterKey.Contains("Tower")))
                            category = "Hostile";
                        if (fam.creatures != null)
                        {
                            foreach (var rel in fam.creatures.Where(r => r != null && r != race).Distinct())
                                links.Add(new WikiLink(rel.LabelCap, WikiSection.Bestiary, "bestiary:" + rel.defName));
                        }
                    }
                    tags.Add(category);
                    float hpScale = race.race?.baseHealthScale ?? 1f;
                    float move = race.GetStatValueAbstract(StatDefOf.MoveSpeed);
                    entry.Subtitle = ("TM_WikiBestiaryCat_" + category).Translate()
                        + " · " + "TM_WikiBestiaryQuickStat".Translate(hpScale.ToString("0.0"), move.ToString("0.0"));
                }

                entry.Category = category;
                entry.RelatedThings = relatedThings;
                entry.Links = links;
                entry.Tags = tags;
            }

            return baseEntries.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<WikiEntry> BuildMechanics(Pawn pawn)
        {
            var result = new List<WikiEntry>();

            List<ThingDef> ResolveThings(params string[] defNames)
                => defNames.Select(d => DefDatabase<ThingDef>.GetNamedSilentFail(d)).Where(d => d != null).Distinct().ToList();

            bool AllResearched(params string[] researchNames)
                => Current.Game?.researchManager != null
                   && researchNames != null
                   && researchNames.Length > 0
                   && researchNames.All(r => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(r)?.IsFinished == true);

            bool aetherEnabled = AetherFlow.AetherFlowToggleUtility.IsEnabled;

            // 0. Aether Flow, Leylines, Essences & Engineering
            if (aetherEnabled)
            {
            var aetherFlowThings = ResolveThings(
                "TM_AetherAstrolabe", "TM_WildManaBloom", "TM_ManaCrystal_Pure", "TM_ManaCrystal_Anima",
                "TM_ManaCrystal_Wild", "TM_ManaCrystal_Necrotic", "TM_ManaCrystal_Void");
            result.Add(new WikiEntry(
                "TM_WikiMech_AetherFlow_Title".Translate(),
                "TM_WikiMech_AetherFlow_Body".Translate(),
                aetherFlowThings.FirstOrDefault())
            {
                Id = "mech:aether_flow",
                Subtitle = "TM_WikiMechCat_Aether".Translate() + " · " + "TM_WikiInteractiveTag".Translate(),
                Category = "Aether",
                Tags = new List<string> { "Aether", "Core", "Interactive" },
                InteractiveWidgetId = "aether_flow",
                RelatedThings = aetherFlowThings,
                Links = new List<WikiLink>
                {
                    new WikiLink("TM_WikiMech_AetherEng_Title".Translate(), WikiSection.Mechanics, "mech:aether_engineering"),
                    new WikiLink("TM_WikiMech_ArcaneProsthetics_Title".Translate(), WikiSection.Mechanics, "mech:arcane_prosthetics")
                }
            });

            string[] aetherEngResearch = { "TM_ArcaneConstruction", "TM_ManaStorage", "TM_AetherEngineering" };
            bool aetherEngDone = AllResearched(aetherEngResearch);
            var aetherEngThings = ResolveThings(
                "TM_AetherConductingWall", "TM_AetherBlockingWall", "TM_AetherFilteringWall",
                "GravshipHull", "TM_BreachSealWall", "VacBarrier", "AncientBlastDoor",
                "TM_AetherConductingDoor", "TM_AetherBlockingDoor", "TM_AetherFilteringDoor",
                "TM_AetherGrate", "TM_ArcaneDuct",
                "TM_AetherReservoir", "TM_AetherPump", "TM_AetherConduit", "TM_AetherOutlet", "TM_AetherAstrolabe",
                "TM_AetherCrystallizer", "TM_ManaCrucible", "TM_AetherTrap", "SpellOf_AetherBreeze",
                "TM_AetherPump_Medieval", "TM_AetherPump_Neolithic",
                "TM_AetherConduit_Medieval", "TM_AetherConduit_Neolithic",
                "TM_AetherOutlet_Medieval", "TM_AetherOutlet_Neolithic",
                "TM_AetherAstrolabe_Medieval", "TM_AetherAstrolabe_Neolithic",
                "TM_AetherCrystallizer_Medieval", "TM_AetherCrystallizer_Neolithic",
                "TM_ManaCrucible_Medieval", "TM_ManaCrucible_Neolithic",
                "TM_AetherFieldSuppressor_Medieval", "TM_AetherFieldSuppressor_Neolithic",
                "TM_Weapon_GrenadeNecroMute", "TM_Weapon_GrenadeVoidMute",
                "TM_Apparel_AetherModularBelt", "TM_AetherFieldSuppressor", "TM_AetherArcTurret",
                "TM_Shell_AnimaGrace", "TM_Shell_WildSurge", "TM_Shell_NecroticMiasma", "TM_Shell_VoidHaze");
            result.Add(new WikiEntry(
                "TM_WikiMech_AetherEng_Title".Translate(),
                "TM_WikiMech_AetherEng_Body".Translate(),
                DefDatabase<ThingDef>.GetNamedSilentFail("TM_AetherPump") ?? aetherEngThings.FirstOrDefault())
            {
                Id = "mech:aether_engineering",
                Subtitle = "TM_WikiMechCat_Aether".Translate().ToString()
                    + (aetherEngDone ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                Category = "Aether",
                LearnedByPawn = aetherEngDone,
                RequiredResearch = aetherEngResearch,
                RelatedThings = aetherEngThings,
                Tags = new List<string> { "Aether", "Crafting" },
                Links = new List<WikiLink>
                {
                    new WikiLink("TM_WikiMech_AetherFlow_Title".Translate(), WikiSection.Mechanics, "mech:aether_flow"),
                    new WikiLink("TM_WikiMech_NecroControl_Title".Translate(), WikiSection.Mechanics, "mech:necro_control"),
                    new WikiLink("TM_WikiMech_ManaAllergy_Title".Translate(), WikiSection.Mechanics, "mech:mana_allergy")
                }
            });
            }

            string[] prostheticsResearch = { "TM_ArcaneProstheticsRD", "TM_SovereignImplantsRD" };
            bool prostheticsDone = AllResearched("TM_ArcaneProstheticsRD");
            var prostheticsThings = ResolveThings(
                "TM_ArcaneImplanter_Lesser", "TM_ArcaneImplanter",
                "TM_RunicMageArm", "TM_AetherMageArm", "TM_SovereignMageArm",
                "TM_RunicStriderLeg", "TM_AetherStriderLeg", "TM_SovereignStriderLeg",
                "TM_ArcaneOculus", "TM_SovereignOculus",
                "TM_RunicSpine", "TM_SovereignSpine",
                "TM_RunicHeart", "TM_LeylineHeart",
                "TM_AetherLung", "TM_AlchemicalLiver", "TM_PurifierKidney",
                "TM_ManaCrystal_Pure");
            var prostheticsLinks = new List<WikiLink>
            {
                new WikiLink("TM_WikiMech_AetherFlow_Title".Translate(), WikiSection.Mechanics, "mech:aether_flow")
            };
            if (ClassIdentity.Profile("rwom.golemancer") != null)
                prostheticsLinks.Add(new WikiLink(ClassIdentity.DisciplineLabel("rwom.golemancer"), WikiSection.Classes, "class:rwom.golemancer"));
            if (TorannMagicDefOf.TM_RuneCarving != null)
                prostheticsLinks.Add(new WikiLink(TorannMagicDefOf.TM_RuneCarving.LabelCap, WikiSection.Spells, "spell:TM_RuneCarving"));

            result.Add(new WikiEntry(
                "TM_WikiMech_ArcaneProsthetics_Title".Translate(),
                "TM_WikiMech_ArcaneProsthetics_Body".Translate(),
                DefDatabase<ThingDef>.GetNamedSilentFail("TM_SovereignOculus") ?? prostheticsThings.FirstOrDefault())
            {
                Id = "mech:arcane_prosthetics",
                Subtitle = "TM_WikiMechCat_Crafting".Translate().ToString() + " · " + "TM_WikiInteractiveTag".Translate()
                    + (prostheticsDone ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                Category = "Crafting",
                LearnedByPawn = prostheticsDone,
                RequiredResearch = prostheticsResearch,
                RelatedThings = prostheticsThings,
                InteractiveWidgetId = "arcane_prosthetics",
                Tags = new List<string> { "Crafting", "Core", "Aether", "Interactive" },
                Links = prostheticsLinks
            });

            var reactionLinks = new List<WikiLink>();
            foreach (string pid in new[] { "rwom.fire", "rwom.ice", "rwom.lightning", "rwom.priest", "rwom.shadow", "rwom.bloodmage", "rwom.druid" })
            {
                if (ClassIdentity.Profile(pid) != null)
                    reactionLinks.Add(new WikiLink(ClassIdentity.DisciplineLabel(pid), WikiSection.Classes, "class:" + pid));
            }
            result.Add(new WikiEntry(
                "TM_WikiMech_VfxReactions_Title".Translate(),
                "TM_WikiMech_VfxReactions_Body".Translate(),
                DefDatabase<ThingDef>.GetNamedSilentFail("BookOfInnerFire"))
            {
                Id = "mech:vfx_and_reactions",
                Subtitle = "TM_WikiMechCat_Core".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core" },
                Links = reactionLinks
            });

            // 1. Core interactive system guides
            result.Add(new WikiEntry("TM_WikiMech_HardModeHealing_Title".Translate(), "TM_WikiMech_HardModeHealing_Body".Translate())
            {
                Id = "mech:hardmode_healing",
                Subtitle = "TM_WikiMechCat_Core".Translate() + " · " + "TM_WikiInteractiveTag".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core", "Interactive" },
                InteractiveWidgetId = "hardmode_healing",
                Links = new List<WikiLink>
                {
                    new WikiLink(TorannMagicDefOf.TM_Heal?.LabelCap ?? "Heal", WikiSection.Spells, "spell:TM_Heal"),
                    new WikiLink(TorannMagicDefOf.TM_Regenerate?.LabelCap ?? "Regenerate", WikiSection.Spells, "spell:TM_Regenerate")
                }
            });

            result.Add(new WikiEntry("TM_WikiMech_ManaAllergy_Title".Translate(), "TM_WikiMech_ManaAllergy_Body".Translate())
            {
                Id = "mech:mana_allergy",
                Subtitle = "TM_WikiMechCat_Core".Translate() + " · " + "TM_WikiInteractiveTag".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core", "DLC", "Interactive" },
                InteractiveWidgetId = "mana_allergy",
                Links = new List<WikiLink>
                {
                    new WikiLink(TorannMagicDefOf.TM_Resurrection?.LabelCap ?? "Resurrection", WikiSection.Spells, "spell:TM_Resurrection")
                }
            });

            result.Add(new WikiEntry("TM_WikiMech_AbilityBar_Title".Translate(), "TM_WikiMech_AbilityBar_Body".Translate())
            {
                Id = "mech:ability_bar",
                Subtitle = "TM_WikiMechCat_Core".Translate() + " · " + "TM_WikiInteractiveTag".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core", "Interactive" },
                InteractiveWidgetId = "ability_bar"
            });

            var vatDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ArcaneGrowthVat");
            var magicyteDef = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            var vatThings = new List<ThingDef>();
            if (vatDef != null) vatThings.Add(vatDef);
            if (magicyteDef != null) vatThings.Add(magicyteDef);
            result.Add(new WikiEntry("TM_WikiMech_ArcaneVat_Title".Translate(), "TM_WikiMech_ArcaneVat_Body".Translate(), vatDef ?? magicyteDef)
            {
                Id = "mech:arcane_growth_vat",
                Subtitle = "TM_WikiMechCat_DLC".Translate() + " · " + "TM_WikiInteractiveTag".Translate(),
                Category = "DLC",
                Tags = new List<string> { "DLC", "Crafting", "Interactive" },
                RelatedThings = vatThings,
                InteractiveWidgetId = "arcane_growth_vat"
            });

            result.Add(new WikiEntry("TM_WikiMech_Progression_Title".Translate(),
                string.Join("\n\n", new string[] {
                    "TM_PathGuideStart".Translate(),
                    "TM_PathGuideTomes".Translate(),
                    "TM_WikiMech_Progression_RespecAndPlan".Translate(),
                    "TM_PathGuideOld".Translate(),
                    "TM_WikiConversionHelp".Translate()
                }))
            {
                Id = "mech:class_progression",
                Subtitle = "TM_WikiMechCat_Core".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core" }
            });

            result.Add(new WikiEntry("TM_WikiMech_FleshDev_Title".Translate(), "TM_WikiMech_FleshDev_Body".Translate())
            {
                Id = "mech:flesh_development",
                Subtitle = "TM_WikiMechCat_Core".Translate(),
                Category = "Core",
                Tags = new List<string> { "Core" },
                Links = new List<WikiLink>
                {
                    new WikiLink(TorannMagicDefOf.TM_RaiseUndead?.LabelCap ?? "Raise Undead", WikiSection.Spells, "spell:TM_RaiseUndead"),
                    new WikiLink("TM_WikiMech_NecroControl_Title".Translate(), WikiSection.Mechanics, "mech:necro_control")
                }
            });

            if (aetherEnabled)
            {
            var necroControlThings = ResolveThings("TM_NecroControlObelisk", "TM_ColonyHeart", "TM_ManaCrystal_Necrotic", "BookOfNecromancer");
            bool necroControlDone = AllResearched("TM_ColonyHeartResearch");
            result.Add(new WikiEntry(
                "TM_WikiMech_NecroControl_Title".Translate(),
                "TM_WikiMech_NecroControl_Body".Translate(),
                DefDatabase<ThingDef>.GetNamedSilentFail("TM_NecroControlObelisk") ?? necroControlThings.FirstOrDefault())
            {
                Id = "mech:necro_control",
                Subtitle = "TM_WikiMechCat_Aether".Translate().ToString()
                    + (necroControlDone ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                Category = "Aether",
                LearnedByPawn = necroControlDone,
                RequiredResearch = new[] { "TM_ColonyHeartResearch" },
                RelatedThings = necroControlThings,
                Tags = new List<string> { "Aether", "Core", "Crafting" },
                Links = new List<WikiLink>
                {
                    new WikiLink("TM_WikiMech_FleshDev_Title".Translate(), WikiSection.Mechanics, "mech:flesh_development"),
                    new WikiLink("TM_WikiMech_AetherEng_Title".Translate(), WikiSection.Mechanics, "mech:aether_engineering"),
                    new WikiLink("TM_WikiMech_ColonyAtlas_Title".Translate(), WikiSection.Mechanics, "mech:colony_atlas")
                }
            });
            }

            var atlasThings = new[] { "TM_DevelopmentNotes", "TM_KnowledgeWood", "TM_TreeOfKnowledge" }
                .Select(d => DefDatabase<ThingDef>.GetNamedSilentFail(d)).Where(d => d != null).ToList();
            bool atlasResearched = Current.Game?.researchManager != null
                && DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TM_TreeOfKnowledge")?.IsFinished == true;
            result.Add(new WikiEntry("TM_WikiMech_ColonyAtlas_Title".Translate(), "TM_WikiMech_ColonyAtlas_Body".Translate(), atlasThings.FirstOrDefault())
            {
                Id = "mech:colony_atlas",
                Subtitle = "TM_WikiMechCat_Core".Translate().ToString()
                    + (atlasResearched ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                Category = "Core",
                LearnedByPawn = atlasResearched,
                RelatedThings = atlasThings,
                RequiredResearch = new[] { "TM_TreeOfKnowledge" },
                Tags = new List<string> { "Core", "Crafting" }
            });

            // 2. All MagicGuides entries (Crafting & Odyssey)
            var guideSpecs = new (string key, string category, string[] research, string[] devices)[]
            {
                ("magicyte", "Crafting", new[] { "TM_MagicyteRefining" }, new[] { "RawMagicyte" }),
                ("forging", "Crafting", new[] { "TM_ArcaneForging" }, new[] { "TableArcaneForge" }),
                ("replication", "Crafting", new[] { "TM_ForgeReplication" }, new[] { "TableArcaneForge" }),
                ("scribing", "Crafting", new[] { "TM_MagicScribing" }, new[] { "TableMagicPrinter" }),
                ("advancedScribing", "Crafting", new[] { "TM_AdvancedScribing" }, new[] { "TableMagicPrinter" }),
                ("masterScribing", "Crafting", new[] { "TM_MasterScribing" }, new[] { "TableMagicPrinter" }),
                ("enchanting", "Crafting", new[] { "TM_Enchanting" }, new[] { "TableGemcutting" }),
                ("circle", "Crafting", new[] { "TM_MagicCircle" }, new[] { "TableMagicCircle" }),
                ("portals", "Crafting", new[] { "TM_Portals" }, new[] { "TM_Portal" }),
                ("golems", "Crafting", new[] { "TM_GolemCraftRD" }, new string[0]),
                ("refining", "Odyssey", new[] { "TM_MagofuelRefining" }, new[] { "TM_MagofuelReservoir", "TM_ManaSiphon" }),
                ("network", "Odyssey", new[] { "TM_MagofuelRefining", "Electricity" }, new[] { "TM_ManaBeacon", "TM_MagofuelReservoir", "TM_MagofuelGenerator" }),
                ("smallThruster", "Odyssey", new[] { "TM_MagofuelRefining", "BasicGravtech" }, new[] { "TM_SmallMagicalThruster" }),
                ("largeThruster", "Odyssey", new[] { "TM_MagofuelRefining", "StandardGravtech" }, new[] { "TM_LargeMagicalThruster" }),
                ("spaceSupport", "Odyssey", new[] { "TM_MagofuelRefining", "OrbitalTech" }, new[] { "TM_MagicalOxygen", "TM_ThermalShieldGenerator", "TM_CombatShieldGenerator", "TM_CombatShieldBooster", "TM_StellarObservatory" }),
                ("spaceSpells", "Odyssey", new[] { "TM_AdvancedScribing", "OrbitalTech" }, new[] { "SpellOf_EtherShell", "SpellOf_BreachSeal" }),
                ("gravtech", "Odyssey", new[] { "TM_MagicalGravtech" }, new[] { "TM_MagicalGravEngine", "TM_MagicalGravExtender" }),
                ("dome", "Odyssey", new[] { "TM_GrandAtmosphereDomes" }, new[] { "TM_GrandAtmosphereDome" }),
            };

            foreach (var g in guideSpecs)
            {
                if (g.category == "Odyssey" && !ModsConfig.OdysseyActive) continue;
                string body = MagicGuides.Body(g.key);
                if (string.IsNullOrWhiteSpace(body)) continue;
                var firstResearch = g.research.Select(r => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(r)).FirstOrDefault(r => r != null);
                var devices = g.devices.Select(d => DefDatabase<ThingDef>.GetNamedSilentFail(d)).Where(d => d != null).ToList();
                string title = firstResearch != null ? firstResearch.LabelCap.ToString()
                    : devices.FirstOrDefault()?.LabelCap.ToString() ?? g.key;
                if (g.key == "network") title = "TM_WikiGuide_Network".Translate();
                else if (g.key == "spaceSupport") title = "TM_WikiGuide_SpaceSupport".Translate();
                else if (g.key == "spaceSpells") title = "TM_WikiGuide_SpaceSpells".Translate();

                bool allResearched = Current.Game?.researchManager != null
                    && g.research.All(r => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(r)?.IsFinished == true);
                result.Add(new WikiEntry(title, body, devices.FirstOrDefault())
                {
                    Id = "mech:guide:" + g.key,
                    Subtitle = ("TM_WikiMechCat_" + g.category).Translate().ToString()
                        + (allResearched ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                    Category = g.category,
                    LearnedByPawn = allResearched,
                    RelatedThings = devices,
                    RequiredResearch = g.research,
                    Tags = new List<string> { g.category }
                });
            }

            // 3. Optional official Aether addons (loaded dynamically only when their defs exist)
            if (aetherEnabled && (DefDatabase<ThingDef>.GetNamedSilentFail("TM_AA_Generator") != null
                || DefDatabase<ThingDef>.GetNamedSilentFail("TM_AA_Smithy") != null))
            {
                var aaThings = ResolveThings(
                    "TM_AA_Smithy", "TM_AA_Stove", "TM_AA_Smelter", "TM_AA_MachiningTable", "TM_AA_Crematorium", "TM_AA_Refinery",
                    "TM_AA_StandingLamp", "TM_AA_WallLamp", "TM_AA_FloodLight", "TM_AA_SunLamp",
                    "TM_AA_Heater", "TM_AA_Cooler", "TM_AA_Generator",
                    "TM_AA_FabricationBench", "TM_AA_HiTechResearchBench", "TM_AA_MultiAnalyzer",
                    "TM_AA_ShipLandingBeacon", "TM_AA_PonderingOrb",
                    "TM_AA_GroundPenetratingScanner", "TM_AA_LongRangeMineralScanner", "TM_AA_DeepDrill");
                string[] aaResearch = { "TM_AetherEngineering" };
                bool aaDone = AllResearched(aaResearch);
                var aaTables = new List<WikiTable>
                {
                    new WikiTable
                    {
                        Caption = "TM_WikiAA_ImpTableCaption".Translate(),
                        Headers = new[]
                        {
                            "TM_WikiAA_ColAspect".Translate().ToString(),
                            "TM_WikiAA_ColEff".Translate().ToString(),
                            "TM_WikiAA_ColCrem".Translate().ToString(),
                            "TM_WikiAA_ColDrain".Translate().ToString(),
                            "TM_WikiAA_ColSpecial".Translate().ToString()
                        },
                        ColumnWeights = new[] { 1.3f, 0.8f, 0.9f, 0.8f, 2.2f },
                        Rows = new List<string[]>
                        {
                            new[] { "TM_WikiSim_Aether_Imp_Pure".Translate().ToString(), "100%", "100%", "100%", "TM_WikiAA_Eff_Pure".Translate().ToString() },
                            new[] { "TM_WikiSim_Aether_Imp_Anima".Translate().ToString(), "110%", "105%", "85%", "TM_WikiAA_Eff_Anima".Translate().ToString() },
                            new[] { "TM_WikiSim_Aether_Imp_Wild".Translate().ToString(), "135%", "135%", "125%", "TM_WikiAA_Eff_Wild".Translate().ToString() },
                            new[] { "TM_WikiSim_Aether_Imp_Necrotic".Translate().ToString(), "85%", "140%", "110%", "TM_WikiAA_Eff_Necrotic".Translate().ToString() },
                            new[] { "TM_WikiSim_Aether_Imp_Void".Translate().ToString(), "115%", "120%", "120%", "TM_WikiAA_Eff_Void".Translate().ToString() }
                        }
                    }
                };
                result.Add(new WikiEntry(
                    "TM_WikiMech_AetherAppliances_Title".Translate(),
                    "TM_WikiMech_AetherAppliances_Body".Translate(),
                    DefDatabase<ThingDef>.GetNamedSilentFail("TM_AA_Generator") ?? aaThings.FirstOrDefault())
                {
                    Id = "mech:aether_appliances",
                    Subtitle = "TM_WikiMechCat_Aether".Translate().ToString()
                        + (aaDone ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                    Category = "Aether",
                    LearnedByPawn = aaDone,
                    RequiredResearch = aaResearch,
                    RelatedThings = aaThings,
                    Tables = aaTables,
                    Tags = new List<string> { "Aether", "Crafting" },
                    Links = new List<WikiLink>
                    {
                        new WikiLink("TM_WikiMech_AetherFlow_Title".Translate(), WikiSection.Mechanics, "mech:aether_flow"),
                        new WikiLink("TM_WikiMech_AetherEng_Title".Translate(), WikiSection.Mechanics, "mech:aether_engineering")
                    }
                });
            }

            if (aetherEnabled && DefDatabase<ThingDef>.GetNamedSilentFail("TM_AR_RiftGate") != null)
            {
                var arThings = ResolveThings(
                    "TM_AR_RiftGate", "TM_AR_RiftExit", "TM_AR_CrystalOutcrop", "TM_AR_Reliquary", "TM_MineableMagicyte",
                    "TM_ManaCrystal_Pure", "TM_ManaCrystal_Anima", "TM_ManaCrystal_Wild", "TM_ManaCrystal_Necrotic", "TM_ManaCrystal_Void",
                    "TM_AtlasAxiomFragment", "TM_AtlasKnowledgeSeal", "TM_AtlasCoreShard", "TM_DevelopmentNotes", "TM_AetherCodex");
                string[] arResearch = { "TM_AetherEngineering" };
                bool arDone = AllResearched(arResearch);

                string ThingLabelOrName(string defName)
                {
                    var td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                    return td != null ? td.LabelCap.ToString() : defName;
                }

                var realmLootTable = new WikiTable
                {
                    Caption = "TM_WikiAR_LootTableCaption".Translate(),
                    Headers = new[]
                    {
                        "TM_WikiAR_ColRealm".Translate().ToString(),
                        "TM_WikiAR_ColReliquary".Translate().ToString(),
                        "TM_WikiAR_ColBooks".Translate().ToString(),
                        "TM_WikiAR_ColBoss".Translate().ToString()
                    },
                    ColumnWeights = new[] { 1.15f, 1.55f, 1.55f, 1.45f },
                    Rows = new List<string[]>
                    {
                        new[]
                        {
                            "TM_WikiAR_Realm_Pure".Translate().ToString(),
                            $"100%: {ThingLabelOrName("TM_AtlasAxiomFragment")}, {ThingLabelOrName("TM_DevelopmentNotes")}, 25x {ThingLabelOrName("Jade")}",
                            $"45% (15%): {ThingLabelOrName("BookOfArcanist")}, {ThingLabelOrName("BookOfChronomancer")}, {ThingLabelOrName("BookOfEnchanter")}",
                            $"Gorehulk — 100%: 3x {ThingLabelOrName("TM_ManaCrystal_Pure")}, {ThingLabelOrName("TM_AtlasAxiomFragment")}"
                        },
                        new[]
                        {
                            "TM_WikiAR_Realm_Anima".Translate().ToString(),
                            $"100%: {ThingLabelOrName("TM_AtlasKnowledgeSeal")}, {ThingLabelOrName("TM_AetherCodex")}, 15x {ThingLabelOrName("MedicineHerbal")}",
                            $"45% (15%): {ThingLabelOrName("BookOfDruid")}, {ThingLabelOrName("BookOfShamanism")}, {ThingLabelOrName("BookOfPriest")}",
                            $"Bulbfreak — 100%: 3x {ThingLabelOrName("TM_ManaCrystal_Anima")}, {ThingLabelOrName("TM_AtlasKnowledgeSeal")}"
                        },
                        new[]
                        {
                            "TM_WikiAR_Realm_Wild".Translate().ToString(),
                            $"100%: {ThingLabelOrName("TM_AtlasAxiomFragment")}, {ThingLabelOrName("TM_AtlasCoreShard")}, 30x {ThingLabelOrName("Plasteel")}",
                            $"45% (15%): {ThingLabelOrName("BookOfStormBorn")}, {ThingLabelOrName("BookOfChaos")}, {ThingLabelOrName("BookOfInnerFire")}",
                            $"Chimera — 100%: 4x {ThingLabelOrName("TM_ManaCrystal_Wild")}, {ThingLabelOrName("TM_AtlasCoreShard")}"
                        },
                        new[]
                        {
                            "TM_WikiAR_Realm_Necrotic".Translate().ToString(),
                            $"100%: {ThingLabelOrName("TM_AtlasKnowledgeSeal")}, {ThingLabelOrName("TM_DevelopmentNotes")}, 35x {ThingLabelOrName("Gold")}",
                            $"45% (15%): {ThingLabelOrName("BookOfNecromancer")}, {ThingLabelOrName("BookOfHemomancy")}, {ThingLabelOrName("BookOfDemons")}",
                            $"Dreadmeld — 100%: 4x {ThingLabelOrName("TM_ManaCrystal_Necrotic")}, {ThingLabelOrName("TM_AtlasKnowledgeSeal")}"
                        },
                        new[]
                        {
                            "TM_WikiAR_Realm_Void".Translate().ToString(),
                            $"100%: {ThingLabelOrName("TM_AtlasCoreShard")}, {ThingLabelOrName("TM_AtlasKnowledgeSeal")}, {ThingLabelOrName("TM_AetherCodex")}, 35x {ThingLabelOrName("Uranium")}",
                            $"45% (11.25%): {ThingLabelOrName("BookOfChronomancer")}, {ThingLabelOrName("BookOfChaos")}, {ThingLabelOrName("BookOfDemons")}, {ThingLabelOrName("BookOfSummoner")}",
                            $"Devourer — 100%: 5x {ThingLabelOrName("TM_ManaCrystal_Void")}, {ThingLabelOrName("TM_AtlasCoreShard")}"
                        }
                    }
                };

                var sharedDropTable = new WikiTable
                {
                    Caption = "TM_WikiAR_DropRatesCaption".Translate(),
                    Headers = new[]
                    {
                        "TM_WikiAR_ColSource".Translate().ToString(),
                        "TM_WikiAR_ColChance".Translate().ToString(),
                        "TM_WikiAR_ColDrop".Translate().ToString()
                    },
                    ColumnWeights = new[] { 1.6f, 0.7f, 2.7f },
                    Rows = new List<string[]>
                    {
                        new[] { "TM_WikiAR_Src_TwinRift".Translate().ToString(), "5%", "TM_WikiAR_Drop_TwinRift".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_ReliquaryBook".Translate().ToString(), "45%", "TM_WikiAR_Drop_ReliquaryBook".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_Outcrop".Translate().ToString(), "100%", "TM_WikiAR_Drop_Outcrop".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_Magicyte".Translate().ToString(), "100% / 1%", "TM_WikiAR_Drop_Magicyte".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_Bloom".Translate().ToString(), "50% / 50%", "TM_WikiAR_Drop_Bloom".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_Cancel".Translate().ToString(), "50%", "TM_WikiAR_Drop_Cancel".Translate().ToString() },
                        new[] { "TM_WikiAR_Src_Expire".Translate().ToString(), "0%", "TM_WikiAR_Drop_Expire".Translate().ToString() }
                    }
                };

                result.Add(new WikiEntry(
                    "TM_WikiMech_AetherRealms_Title".Translate(),
                    "TM_WikiMech_AetherRealms_Body".Translate(),
                    DefDatabase<ThingDef>.GetNamedSilentFail("TM_AR_RiftGate") ?? arThings.FirstOrDefault())
                {
                    Id = "mech:aether_realms",
                    Subtitle = "TM_WikiMechCat_Aether".Translate().ToString()
                        + (arDone ? " · ✓ " + "TM_WikiResearched".Translate().ToString() : ""),
                    Category = "Aether",
                    LearnedByPawn = arDone,
                    RequiredResearch = arResearch,
                    RelatedThings = arThings,
                    Tables = new List<WikiTable> { realmLootTable, sharedDropTable },
                    Tags = new List<string> { "Aether", "Core" },
                    Links = new List<WikiLink>
                    {
                        new WikiLink("TM_WikiMech_AetherFlow_Title".Translate(), WikiSection.Mechanics, "mech:aether_flow"),
                        new WikiLink("TM_WikiMech_AetherEng_Title".Translate(), WikiSection.Mechanics, "mech:aether_engineering"),
                        new WikiLink("TM_WikiMech_ColonyAtlas_Title".Translate(), WikiSection.Mechanics, "mech:colony_atlas")
                    }
                });
            }

            // Chronicle & Whisper of Leylines arc (gated by enableRWoMStoryline)
            if (ModOptions.Settings.Instance?.enableRWoMStoryline ?? true)
            {
                var campaign = Campaign.GameComponent_RWoMCampaign.Current;
                string body = campaign != null
                    ? campaign.BuildChronicleSummaryText()
                    : "TM_Chronicle_MenuPreview".Translate().ToString();
                result.Add(new WikiEntry(
                    "TM_WikiMech_Chronicle_Title".Translate(),
                    body,
                    DefDatabase<ThingDef>.GetNamedSilentFail("TM_Grimoire"))
                {
                    Id = "mech:chronicle",
                    Subtitle = "TM_WikiMechCat_Core".Translate(),
                    Category = "Core",
                    Tags = new List<string> { "Core", "Story" }
                });
            }

            return result;
        }

        private static string TraitLabel(TraitDef trait, int degree = 0)
            => trait?.degreeDatas?.FirstOrDefault(d => d.degree == degree)?.label?.CapitalizeFirst()
                ?? trait?.LabelCap.ToString() ?? "?";

        private static string FormatTraitDesc(string raw, Pawn pawn)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw;
            if (pawn != null)
            {
                s = s.Replace("[PAWN_nameDef]", pawn.LabelShort ?? "The pawn")
                     .Replace("[PAWN_pronoun]", pawn.gender.GetPronoun())
                     .Replace("[PAWN_possessive]", pawn.gender.GetPossessive())
                     .Replace("[PAWN_objective]", pawn.gender.GetObjective());
                try { return s.Formatted(pawn.Named("PAWN")).Resolve(); }
                catch { }
                return s;
            }
            return s.Replace("[PAWN_nameDef]", "The pawn")
                    .Replace("[PAWN_pronoun]", "they")
                    .Replace("[PAWN_possessive]", "their")
                    .Replace("[PAWN_objective]", "them");
        }
    }
}
