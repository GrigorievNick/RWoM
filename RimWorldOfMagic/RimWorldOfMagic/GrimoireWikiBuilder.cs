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
        internal static List<WikiEntry> BuildClasses(Pawn pawn)
        {
            var result = new List<WikiEntry>();
            var coveredTraits = new HashSet<string>(StringComparer.Ordinal);
            var coveredLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ClassProgressionState state = null;
            bool enrolled = pawn != null && ClassIdentity.TryGetState(pawn, out state);
            var magicData = new MagicData();
            var mightData = new MightData();

            foreach (var profile in DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                .Concat(CustomClassProgression.AllProfiles())
                .Where(p => p != null && !string.IsNullOrEmpty(p.profileId))
                .OrderBy(p => ClassIdentity.DisciplineLabel(p.profileId), StringComparer.CurrentCultureIgnoreCase))
            {
                if (profile.legacyTrait != null) coveredTraits.Add(profile.legacyTrait.defName);
                string label = ClassIdentity.DisciplineLabel(profile.profileId);
                coveredLabels.Add(label);
                string domainCat = profile.domain == DisciplineDomain.Magic ? "Magic"
                    : profile.domain == DisciplineDomain.Might ? "Might" : "Hybrid";

                var path = enrolled ? state.Find(profile.profileId) : null;
                bool isPawnClass = path != null || (profile.legacyTrait != null && pawn?.story?.traits?.HasTrait(profile.legacyTrait) == true);

                var tags = new List<string> { domainCat };
                if (isPawnClass) tags.Add("MyPawn");

                var bodyParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(profile.description))
                    bodyParts.Add(profile.description);
                else if (profile.legacyTrait?.degreeDatas?.FirstOrDefault()?.description is string traitDesc && !string.IsNullOrWhiteSpace(traitDesc))
                    bodyParts.Add(FormatTraitDesc(traitDesc, pawn));

                if (path != null)
                {
                    bodyParts.Add("TM_WikiClassCurrentStage".Translate(("TM_ProgressionStage_" + path.Stage).Translate()));
                }

                var relatedThings = new List<ThingDef>();
                if (profile.foundationBook != null) relatedThings.Add(profile.foundationBook);
                if (profile.adeptBook != null && !relatedThings.Contains(profile.adeptBook)) relatedThings.Add(profile.adeptBook);
                if (profile.masterBook != null && !relatedThings.Contains(profile.masterBook)) relatedThings.Add(profile.masterBook);
                var offeringName = CustomClassProgression.IsCustomProfileId(profile.profileId) ? null : ClassAscension.OfferingDefName(profile.profileId);
                if (!string.IsNullOrEmpty(offeringName))
                {
                    var offering = DefDatabase<ThingDef>.GetNamedSilentFail(offeringName);
                    if (offering != null && !relatedThings.Contains(offering)) relatedThings.Add(offering);
                }

                var links = new List<WikiLink>();
                if (profile.spells != null)
                {
                    var customCls = CustomClassProgression.FindClassByProfileId(profile.profileId);
                    var seenSpells = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var s in profile.spells)
                    {
                        if (s?.ability == null || !seenSpells.Add(s.ability.defName)) continue;
                        bool isMartial = profile.domain == DisciplineDomain.Might
                            || (customCls != null && customCls.isFighter && customCls.classFighterAbilities?.Contains(s.ability) == true
                                && !(customCls.isMage && customCls.classMageAbilities?.Contains(s.ability) == true));
                        var sec = isMartial ? WikiSection.Martial : WikiSection.Spells;
                        string prefix = sec == WikiSection.Martial ? "martial:" : "spell:";
                        links.Add(new WikiLink(s.ability.LabelCap, sec, prefix + s.ability.defName));
                    }
                }

                var entry = new WikiEntry(label, string.Join("\n\n", bodyParts), profile.foundationBook ?? profile.masterBook)
                {
                    Id = "class:" + profile.profileId,
                    Subtitle = ("TM_WikiDomain_" + domainCat).Translate().ToString() + (isPawnClass ? " · " + "TM_WikiOnPawn".Translate().ToString() : ""),
                    Category = domainCat,
                    LearnedByPawn = isPawnClass,
                    Discipline = profile,
                    ClassTrait = profile.legacyTrait,
                    ClassId = profile.profileId,
                    RelatedThings = relatedThings,
                    Links = links,
                    Tags = tags
                };
                result.Add(entry);
            }

            // Add classic Magic classes not covered by a ClassDisciplineDef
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
                var powers = TM_ClassGroups.ResolveMagicList(magicData, map.field);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef ab)
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Spells, "spell:" + ab.defName));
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
                var powers = TM_ClassGroups.ResolveMightList(mightData, map.list);
                if (powers != null)
                {
                    foreach (var p in powers)
                    {
                        if (p?.GetAbilityDef(0) is TMAbilityDef ab)
                            links.Add(new WikiLink(ab.LabelCap, WikiSection.Martial, "martial:" + ab.defName));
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
                    Links = links,
                    Tags = hasTrait ? new List<string> { "Might", "MyPawn" } : new List<string> { "Might" }
                };
                result.Add(entry);
            }

            return result.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<WikiEntry> BuildSpells(Pawn pawn)
        {
            var baseEntries = SpellWiki.Entries(pawn).ToList();
            var content = TorannMagicDefOf.TM_Firebolt?.modContentPack;
            var data = new MagicData();
            var byLabel = new Dictionary<string, (TMAbilityDef root, List<TMAbilityDef> ranks)>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var power in data.AllMagicPowers)
            {
                if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                if (content != null && root.modContentPack != content) continue;
                var ranks = power.TMabilityDefs.OfType<TMAbilityDef>().Distinct().ToList();
                if (ranks.Count == 0) ranks.Add(root);
                if (!byLabel.ContainsKey(root.LabelCap)) byLabel[root.LabelCap] = (root, ranks);
            }
            foreach (var ab in DefDatabase<TMAbilityDef>.AllDefsListForReading)
            {
                if (content != null && ab.modContentPack != content) continue;
                if (ab.abilityClass != null && typeof(MagicAbility).IsAssignableFrom(ab.abilityClass) && !byLabel.ContainsKey(ab.LabelCap))
                    byLabel[ab.LabelCap] = (ab, new List<TMAbilityDef> { ab });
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

            var noviceSet = new HashSet<TMAbilityDef>(NoviceLearning.Options);

            // Map ability -> disciplines for cross-links
            var abilityToDisciplines = new Dictionary<TMAbilityDef, List<ClassDisciplineDef>>();
            foreach (var profile in DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Concat(CustomClassProgression.AllProfiles()))
            {
                if (profile?.spells == null) continue;
                foreach (var sp in profile.spells)
                {
                    if (sp?.ability == null) continue;
                    if (!abilityToDisciplines.TryGetValue(sp.ability, out var list))
                        abilityToDisciplines[sp.ability] = list = new List<ClassDisciplineDef>();
                    if (!list.Contains(profile)) list.Add(profile);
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
                    if (info.ranks.Count > 1) subParts.Add("TM_WikiRanksShort".Translate(info.ranks.Count));
                    if (learned) subParts.Add("✓ " + "TM_WikiLearnedTag".Translate());
                    entry.Subtitle = string.Join(" · ", subParts);

                    if (abilityToDisciplines.TryGetValue(info.root, out var discs))
                    {
                        foreach (var d in discs)
                            links.Add(new WikiLink(ClassIdentity.DisciplineLabel(d.profileId), WikiSection.Classes, "class:" + d.profileId));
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

            // Append custom-class (e.g. Kure) magic spells without altering SpellWiki.Entries
            var seenSpellDefs = new HashSet<TMAbilityDef>(baseEntries.Where(e => e.Ability != null).Select(e => e.Ability));
            foreach (var profile in CustomClassProgression.AllProfiles())
            {
                var customCls = CustomClassProgression.FindClassByProfileId(profile.profileId);
                if (customCls == null || !customCls.isMage) continue;
                foreach (var power in CustomClassProgression.ResolveMagicPowers(data, customCls))
                {
                    if (!(power?.GetAbilityDef(0) is TMAbilityDef root) || !seenSpellDefs.Add(root)) continue;
                    var ranks = power.TMabilityDefs.OfType<TMAbilityDef>().Distinct().ToList();
                    if (ranks.Count == 0) ranks.Add(root);
                    bool learned = ranks.Any(r => learnedDefs.Contains(r));
                    var tags = new List<string>();
                    if (root.learnItem != null) tags.Add("Scrolls");
                    if (learned) tags.Add("Learned");
                    var subParts = new List<string>();
                    if (root.manaCost > 0f) subParts.Add("TM_WikiManaShort".Translate(Mathf.RoundToInt(root.manaCost * 100f)));
                    if (ranks.Count > 1) subParts.Add("TM_WikiRanksShort".Translate(ranks.Count));
                    if (learned) subParts.Add("✓ " + "TM_WikiLearnedTag".Translate());
                    var links = new List<WikiLink>();
                    if (abilityToDisciplines.TryGetValue(root, out var discs))
                    {
                        foreach (var d in discs)
                            links.Add(new WikiLink(ClassIdentity.DisciplineLabel(d.profileId), WikiSection.Classes, "class:" + d.profileId));
                    }
                    else
                    {
                        links.Add(new WikiLink(ClassIdentity.DisciplineLabel(profile.profileId), WikiSection.Classes, "class:" + profile.profileId));
                    }
                    if (root.chainedAbility != null)
                        links.Add(new WikiLink(root.chainedAbility.LabelCap, WikiSection.Spells, "spell:" + root.chainedAbility.defName));
                    var body = !string.IsNullOrWhiteSpace(root.description) ? root.description : root.LabelCap.ToString();
                    var entry = new WikiEntry(root.LabelCap, body, root.learnItem ?? customCls.fullScript)
                    {
                        Id = "spell:" + root.defName,
                        Subtitle = string.Join(" · ", subParts),
                        Ability = root,
                        Ranks = ranks,
                        LearnedByPawn = learned,
                        RelatedThings = root.learnItem != null ? new List<ThingDef> { root.learnItem } : new List<ThingDef>(),
                        Links = links,
                        Tags = tags
                    };
                    baseEntries.Add(entry);
                }
            }

            return baseEntries.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static List<WikiEntry> BuildMartial(Pawn pawn)
        {
            var result = new List<WikiEntry>();
            var content = TorannMagicDefOf.TM_Firebolt?.modContentPack;
            if (content == null) return result;

            var data = new MightData();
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

            // Map ability -> might class trait labels & IDs
            var abilityClasses = new Dictionary<TMAbilityDef, List<(string label, string targetId)>>();
            var traitToProfile = new Dictionary<TraitDef, ClassDisciplineDef>();
            foreach (var profile in DefDatabase<ClassDisciplineDef>.AllDefsListForReading)
            {
                if (profile?.legacyTrait != null) traitToProfile[profile.legacyTrait] = profile;
            }

            foreach (var map in TM_ClassGroups.MightEntriesField)
            {
                var trait = DefDatabase<TraitDef>.GetNamedSilentFail(map.trait);
                if (trait == null) continue;
                var profile = traitToProfile.TryGetValue(trait, out var pDef) ? pDef : null;
                string classLabel = profile != null ? ClassIdentity.DisciplineLabel(profile.profileId) : TraitLabel(trait);
                string targetId = profile != null ? "class:" + profile.profileId : "class:trait:" + trait.defName;
                var list = TM_ClassGroups.ResolveMightList(data, map.list);
                if (list == null) continue;
                foreach (var power in list)
                {
                    if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                    if (!abilityClasses.TryGetValue(root, out var owners))
                        abilityClasses[root] = owners = new List<(string, string)>();
                    if (!owners.Any(o => o.targetId == targetId)) owners.Add((classLabel, targetId));
                }
            }

            foreach (var profile in CustomClassProgression.AllProfiles())
            {
                var customCls = CustomClassProgression.FindClassByProfileId(profile.profileId);
                if (customCls == null || !customCls.isFighter) continue;
                string classLabel = ClassIdentity.DisciplineLabel(profile.profileId);
                string targetId = "class:" + profile.profileId;
                foreach (var power in CustomClassProgression.ResolveMightPowers(data, customCls))
                {
                    if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                    if (!abilityClasses.TryGetValue(root, out var owners))
                        abilityClasses[root] = owners = new List<(string, string)>();
                    if (!owners.Any(o => o.targetId == targetId)) owners.Add((classLabel, targetId));
                }
            }

            var seen = new HashSet<TMAbilityDef>();
            foreach (var power in data.AllMightPowers)
            {
                if (!(power?.GetAbilityDef(0) is TMAbilityDef root)) continue;
                if (root.modContentPack != content && !abilityClasses.ContainsKey(root)) continue;
                if (!seen.Add(root)) continue;
                var ranks = power.TMabilityDefs.OfType<TMAbilityDef>().Distinct().ToList();
                if (ranks.Count == 0) ranks.Add(root);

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
                    new WikiLink(TorannMagicDefOf.TM_RaiseUndead?.LabelCap ?? "Raise Undead", WikiSection.Spells, "spell:TM_RaiseUndead")
                }
            });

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
