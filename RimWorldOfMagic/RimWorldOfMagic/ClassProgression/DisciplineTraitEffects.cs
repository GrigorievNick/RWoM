using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class DisciplineTraitEffects
    {
        internal static TraitDegreeData SafeDegreeData(TraitDef trait, int preferredDegree = 0)
        {
            var list = trait?.degreeDatas;
            if (list == null || list.Count == 0) return null;
            for (int i = 0; i < list.Count; i++)
            {
                var dd = list[i];
                if (dd != null && dd.degree == preferredDegree)
                    return dd;
            }
            var customList = TM_ClassUtility.CustomClasses;
            if (customList != null)
            {
                for (int c = 0; c < customList.Count; c++)
                {
                    var cls = customList[c];
                    if (cls != null && cls.classTrait == trait)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var dd = list[i];
                            if (dd != null && dd.degree == cls.traitDegree)
                                return dd;
                        }
                        break;
                    }
                }
            }
            return list[0];
        }

        internal static int SafeDegree(TraitDef trait, int preferredDegree = 0)
            => SafeDegreeData(trait, preferredDegree)?.degree ?? preferredDegree;

        internal static float CustomDisciplineFactor(Pawn pawn, StatDef stat)
        {
            if (pawn == null || stat == null || pawn.story?.traits == null
                || !ClassIdentity.TryGetState(pawn, out var state)) return 1f;
            var disciplines = state.Disciplines;
            if (disciplines == null || disciplines.Count == 0) return 1f;
            float factor = 1f;
            for (int i = 0; i < disciplines.Count; i++)
            {
                var path = disciplines[i];
                if (path == null || path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended)
                    continue;
                if (!CustomClassProgression.IsCustomProfileId(path.ClassId)) continue;
                bool domainOk = (path.Domain == DisciplineDomain.Magic && (state.Vocation & Vocation.Mage) != 0)
                    || (path.Domain == DisciplineDomain.Might && (state.Vocation & Vocation.Warrior) != 0);
                if (!domainOk) continue;
                TraitDef trait = CustomClassProgression.FindClassByProfileId(path.ClassId)?.classTrait;
                if (trait == null || HasNativeSource(pawn, trait)) continue;
                var factors = SafeDegreeData(trait)?.statFactors;
                if (factors == null) continue;
                for (int k = 0; k < factors.Count; k++)
                {
                    if (factors[k]?.stat == stat)
                        factor *= factors[k].value;
                }
            }
            return factor;
        }

        // Synthetic traits describe the native degree
        // and are never attached to the pawn.
        internal static IEnumerable<Trait> DisplaySources(Pawn pawn)
        {
            var present = new HashSet<TraitDef>();
            foreach (var trait in pawn.story.traits.allTraits)
            {
                if ((!EditorClassChange.IsClass(trait) && trait.def!=TorannMagicDefOf.TM_Possessor && trait.def!=TorannMagicDefOf.TM_Possessed)
                    || trait.def.defName.StartsWith("TM_Vocation")) continue;
                if (present.Add(trait.def) && !trait.Suppressed) yield return trait;
            }
            var hostSource=SpiritRebirthTraitEffects.HostEnchantment(pawn);
            if(hostSource!=null && present.Add(hostSource)) yield return new Trait(hostSource, SafeDegree(hostSource));
            var freeSource=TorannMagicDefOf.TM_Possessor;
            if(freeSource!=null && SpiritRebirthFormPolicy.IsEthereal(pawn) && present.Add(freeSource))
                yield return new Trait(freeSource, SafeDegree(freeSource));
            if (!ClassIdentity.TryGetState(pawn,out var state) || SpiritRebirthBodyEffects.SuppressFormerBodyEffects(pawn)) yield break;
            foreach (var def in AdditionalSources(pawn))
                if (present.Add(def)) yield return new Trait(def, SafeDegree(def));
            foreach (var path in state.Disciplines)
            {
                if (path == null || path.ClassId=="rwom.wanderer") continue;
                var def = DisplaySource(pawn, path);
                if (def==null || !present.Add(def)) continue;
                int training=0;
                var bank=pawn.GetCompAbilityUserMight()?.ExistingMightData;
                if (def==TorannMagicDefOf.Ranger) training=bank?.MightPowerSkill_RangerTraining?.FirstOrDefault(s=>s.label=="TM_RangerTraining_pwr")?.level??0;
                if (def==TorannMagicDefOf.Bladedancer) training=bank?.MightPowerSkill_BladeFocus?.FirstOrDefault(s=>s.label=="TM_BladeFocus_pwr")?.level??0;
                if (def==TorannMagicDefOf.TM_Sniper) training=bank?.MightPowerSkill_SniperFocus?.FirstOrDefault(s=>s.label=="TM_SniperFocus_pwr")?.level??0;
                if (def==TorannMagicDefOf.TM_Bard) training=ClassPassiveEffects.BardDegree(pawn);
                yield return new Trait(def, SafeDegree(def, TrainingDegree(pawn,def,training)));
            }
        }

        private static TraitDef DisplaySource(Pawn pawn, DisciplineProgress path)
        {
            if (path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended) return null;
            var profile = ClassIdentity.Profile(path.ClassId);
            if (profile == null || profile.domain != path.Domain) return null;
            if (path.ClassId == "rwom.necromancer" && ClassIdentity.IsLich(pawn)) return TorannMagicDefOf.Lich;
            if (path.ClassId == "rwom.shadow" && path.Domain == DisciplineDomain.Magic)
                return DefDatabase<TraitDef>.GetNamedSilentFail("TM_TheShadow");
            if (path.Domain != DisciplineDomain.Might) return profile.legacyTrait;
            var name = LegacyMartialConversion.LegacyTraitName(path.ClassId);
            return (name == null ? null : DefDatabase<TraitDef>.GetNamedSilentFail(name)) ?? profile.legacyTrait;
        }

        internal static IEnumerable<string> DescribeDiscipline(Pawn pawn, DisciplineProgress path)
        {
            if (pawn.story?.traits == null || SpiritRebirthBodyEffects.SuppressFormerBodyEffects(pawn)
                || !ClassIdentity.TryGetState(pawn, out _)) yield break;
            var source = DisplaySource(pawn, path);
            foreach (var trait in DisplaySources(pawn))
            {
                bool matches = path.ClassId == "rwom.wanderer"
                    ? (path.Domain != DisciplineDomain.Might && trait.def.defName == "TM_Wanderer") ||
                      (path.Domain != DisciplineDomain.Magic && trait.def.defName == "TM_Wayfarer")
                    : trait.def == source;
                if (!matches) continue;
                var data = SafeDegreeData(trait.def, trait.Degree);
                if (data == null) continue;
                if (data.statOffsets != null)
                    foreach (var modifier in data.statOffsets.Where(modifier => modifier.value != 0f))
                        yield return modifier.stat.LabelCap + " " + modifier.ValueToStringAsOffset;
                if (data.statFactors != null)
                    foreach (var modifier in data.statFactors.Where(modifier => modifier.value != 1f))
                        yield return modifier.stat.LabelCap + " " + modifier.ToStringAsFactor;
                var disabledWork = trait.GetDisabledWorkTypes().Distinct().Select(work => work.gerundLabel.CapitalizeFirst()).ToArray();
                if (disabledWork.Length > 0) yield return "IncapableOf".Translate() + " " + string.Join(", ", disabledWork);

                var resource = trait.def.GetModExtension<TMDefs.DefModExtension_TraitEnchantments>();
                if (resource == null) continue;
                foreach (var entry in new[] {
                    ("TM_MaxMPLabel", resource.maxMP), ("TM_MPRegenRateLabel", resource.mpRegenRate),
                    ("TM_MaxMPLabel", resource.maxSP), ("TM_MPRegenRateLabel", resource.spRegenRate),
                    ("TM_MPCostLabel", -resource.mpCost), ("TM_MPCostLabel", -resource.spCost),
                    ("TM_CoolDownLabel", -resource.magicCooldown), ("TM_CoolDownLabel", -resource.mightCooldown),
                    ("TM_ArcaneDmgLabel", resource.arcaneDmg), ("TM_ArcaneDmgLabel", resource.combatDmg),
                    ("TM_XPGainLabel", resource.xpGain), ("TM_ArcaneResLabel", resource.arcaneRes)
                })
                    if (entry.Item2 != 0f) yield return entry.Item1.Translate(entry.Item2 * 100f);
            }
        }

        internal static bool HasNativeSource(Pawn pawn, TraitDef def)
        {
            if (def == null || pawn?.story?.traits == null) return false;
            foreach (var trait in pawn.story.traits.allTraits)
                if (trait.def == def) return true;
            return false;
        }

        internal static int TrainingDegree(Pawn pawn, TraitDef trait, int training)
        {
            if (trait != null && ClassIdentity.TryGetState(pawn, out var state)
                && state.ConvertedSources?.TryGetValue(trait.defName, out int saved) == true)
                training = System.Math.Max(saved, training);
            return UnityEngine.Mathf.Clamp(training, 0, 3);
        }

        private static readonly Dictionary<string, TraitDef> CachedTraitDefsByName = new Dictionary<string, TraitDef>(32, System.StringComparer.Ordinal);
        private static int cachedTraitDefCount = -1;

        private static TraitDef LookupTraitDef(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            int dbCount = DefDatabase<TraitDef>.AllDefsListForReading.Count;
            if (dbCount != cachedTraitDefCount)
            {
                CachedTraitDefsByName.Clear();
                cachedTraitDefCount = dbCount;
            }
            if (!CachedTraitDefsByName.TryGetValue(name, out TraitDef def))
            {
                def = DefDatabase<TraitDef>.GetNamedSilentFail(name);
                if (def != null) CachedTraitDefsByName[name] = def;
            }
            return def;
        }

        internal static WorkTags AdditionalDisabledWorkTags(Pawn pawn, ClassProgressionState state)
        {
            var allTraits = pawn.story?.traits?.allTraits;
            if (allTraits == null) return WorkTags.None;
            var disciplines = state.Disciplines;
            if (disciplines == null || disciplines.Count == 0) return WorkTags.None;
            WorkTags result = WorkTags.None;
            for (int i = 0; i < disciplines.Count; i++)
            {
                var path = disciplines[i];
                if (path == null || path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended) continue;
                if (path.ClassId == "rwom.wanderer")
                {
                    if ((state.Vocation & Vocation.Mage) != 0 && path.Domain != DisciplineDomain.Might)
                        Accumulate("TM_Wanderer");
                    if ((state.Vocation & Vocation.Warrior) != 0 && path.Domain != DisciplineDomain.Magic)
                        Accumulate("TM_Wayfarer");
                    continue;
                }
                string name;
                if (path.ClassId == "rwom.shadow" && path.Domain == DisciplineDomain.Magic && (state.Vocation & Vocation.Mage) != 0)
                    name = "TM_TheShadow";
                else if (CustomClassProgression.IsCustomProfileId(path.ClassId))
                {
                    var customCls = CustomClassProgression.FindClassByProfileId(path.ClassId);
                    bool domainOk = (path.Domain == DisciplineDomain.Magic && (state.Vocation & Vocation.Mage) != 0)
                        || (path.Domain == DisciplineDomain.Might && (state.Vocation & Vocation.Warrior) != 0);
                    name = domainOk ? customCls?.classTrait?.defName : null;
                }
                else if (path.Domain == DisciplineDomain.Might && (state.Vocation & Vocation.Warrior) != 0)
                {
                    name = LegacyMartialConversion.LegacyTraitName(path.ClassId);
                    if (name == "Bladedancer" || name == "TM_Sniper" || name == "Ranger") continue;
                }
                else continue;
                if (name != null) Accumulate(name);
            }
            return result;

            void Accumulate(string traitName)
            {
                TraitDef def = LookupTraitDef(traitName);
                if (def == null || def.disabledWorkTags == WorkTags.None) return;
                for (int t = 0; t < allTraits.Count; t++)
                    if (allTraits[t].def == def) return;
                result |= def.disabledWorkTags;
            }
        }

        // Ranked blade, rifle and ranger paths compute their degree from training.
        // Ordinary martial paths use the same degree-zero definitions as classic pawns.
        internal static IEnumerable<TraitDef> AdditionalSources(Pawn pawn)
        {
            if (!ClassIdentity.TryGetState(pawn, out var state) || pawn.story?.traits == null
                || SpiritRebirthBodyEffects.SuppressFormerBodyEffects(pawn)) yield break;
            var seen = new HashSet<TraitDef>();
            foreach (var path in state.Disciplines)
            {
                if (path == null || path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended) continue;
                string name;
                if (path.ClassId == "rwom.wanderer")
                {
                    if ((state.Vocation & Vocation.Mage) != 0 && path.Domain != DisciplineDomain.Might
                        && Missing("TM_Wanderer") is TraitDef mage) yield return mage;
                    if ((state.Vocation & Vocation.Warrior) != 0 && path.Domain != DisciplineDomain.Magic
                        && Missing("TM_Wayfarer") is TraitDef fighter) yield return fighter;
                    continue;
                }
                if (path.ClassId == "rwom.shadow" && path.Domain == DisciplineDomain.Magic && (state.Vocation & Vocation.Mage) != 0)
                    name = "TM_TheShadow";
                else if (CustomClassProgression.IsCustomProfileId(path.ClassId))
                {
                    var customCls = CustomClassProgression.FindClassByProfileId(path.ClassId);
                    bool domainOk = (path.Domain == DisciplineDomain.Magic && (state.Vocation & Vocation.Mage) != 0)
                        || (path.Domain == DisciplineDomain.Might && (state.Vocation & Vocation.Warrior) != 0);
                    name = domainOk ? customCls?.classTrait?.defName : null;
                }
                else if (path.Domain == DisciplineDomain.Might && (state.Vocation & Vocation.Warrior) != 0)
                {
                    name = LegacyMartialConversion.LegacyTraitName(path.ClassId);
                    if (name == "Bladedancer" || name == "TM_Sniper" || name == "Ranger") continue;
                }
                else continue;
                if (name != null && Missing(name) is TraitDef source) yield return source;
            }

            TraitDef Missing(string name)
            {
                var def = LookupTraitDef(name);
                if (def == null || !seen.Add(def)) return null;
                // A native trait also owns suppression; a discipline cannot revive it.
                var allTraits = pawn.story.traits.allTraits;
                for (int i = 0; i < allTraits.Count; i++)
                    if (allTraits[i].def == def) return null;
                return def;
            }
        }
    }
}
