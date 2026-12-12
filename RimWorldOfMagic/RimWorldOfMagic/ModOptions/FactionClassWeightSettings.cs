using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;

namespace TorannMagic.ModOptions
{
    public sealed class FactionClassEntry
    {
        public string Key { get; }
        public string LabelKey { get; }
        public bool IsMage { get; }
        public int Degree { get; }
        public TM_CustomClass CustomClass { get; }

        private readonly Func<TraitDef> traitResolver;
        private readonly Func<Settings, bool> enabledCheck;
        private readonly bool isDemonkin;

        public FactionClassEntry(
            string key,
            string labelKey,
            bool isMage,
            Func<TraitDef> traitResolver,
            int degree,
            Func<Settings, bool> enabledCheck,
            TM_CustomClass customClass = null,
            bool isDemonkin = false)
        {
            Key = key;
            LabelKey = labelKey;
            IsMage = isMage;
            this.traitResolver = traitResolver;
            Degree = degree;
            this.enabledCheck = enabledCheck;
            CustomClass = customClass;
            this.isDemonkin = isDemonkin;
        }

        public TraitDef ResolvedTrait(Pawn pawn = null)
        {
            if (isDemonkin)
            {
                return pawn?.gender == Gender.Female
                    ? TorannMagicDefOf.Succubus
                    : TorannMagicDefOf.Warlock;
            }
            return CustomClass?.classTrait ?? traitResolver?.Invoke();
        }

        public bool IsGloballyEnabled(Settings settings)
        {
            if (settings == null) return true;
            return enabledCheck == null || enabledCheck(settings);
        }

        public string DisplayLabel()
        {
            if (!string.IsNullOrEmpty(LabelKey) && LanguageDatabase.activeLanguage != null && LabelKey.CanTranslate())
            {
                return LabelKey.Translate().ToString();
            }
            TraitDef td = CustomClass?.classTrait ?? traitResolver?.Invoke();
            string degreeLabel = td?.degreeDatas?.FirstOrDefault(d => d.degree == Degree)?.label
                ?? td?.degreeDatas?.FirstOrDefault()?.label;
            if (!string.IsNullOrEmpty(degreeLabel))
            {
                return degreeLabel.CapitalizeFirst();
            }
            return td?.LabelCap.ToString() ?? Key;
        }

        public bool CanPawnReceive(Pawn pawn)
        {
            if (pawn?.story?.traits == null) return false;
            if (isDemonkin)
            {
                return CanReceiveSingleTrait(pawn, TorannMagicDefOf.Warlock, 0)
                    && CanReceiveSingleTrait(pawn, TorannMagicDefOf.Succubus, 0);
            }
            TraitDef td = ResolvedTrait(pawn);
            return CanReceiveSingleTrait(pawn, td, Degree);
        }

        private static bool CanReceiveSingleTrait(Pawn pawn, TraitDef trait, int degree)
        {
            if (trait == null || pawn?.story?.traits == null) return false;
            var backstories = pawn.story.AllBackstories;
            if (backstories != null && backstories.Any(bs => bs != null && bs.DisallowsTrait(trait, degree)))
            {
                return false;
            }
            var allTraits = pawn.story.traits.allTraits;
            if (allTraits != null && allTraits.Any(t => t?.def?.conflictingTraits != null && t.def.conflictingTraits.Contains(trait)))
            {
                return false;
            }
            return true;
        }
    }

    public static class FactionClassWeightSettings
    {
        public const float MinWeight = 0f;
        public const float MaxWeight = 5f;
        public const float DefaultWeight = 1f;

        public static string BuildKey(string factionDefName, string classKey)
            => string.Concat(factionDefName, "|", classKey);

        public static float ClampWeight(float weight)
        {
            if (float.IsNaN(weight) || float.IsInfinity(weight)) return DefaultWeight;
            return Mathf.Round(Mathf.Clamp(weight, MinWeight, MaxWeight) * 10f) / 10f;
        }

        public static float GetWeight(string factionDefName, string classKey)
        {
            var dict = Settings.Instance?.FactionClassWeights;
            if (dict == null || string.IsNullOrEmpty(factionDefName) || string.IsNullOrEmpty(classKey))
            {
                return DefaultWeight;
            }
            if (dict.TryGetValue(BuildKey(factionDefName, classKey), out float stored))
            {
                return ClampWeight(stored);
            }
            return DefaultWeight;
        }

        public static void SetWeight(string factionDefName, string classKey, float weight)
        {
            if (Settings.Instance == null || string.IsNullOrEmpty(factionDefName) || string.IsNullOrEmpty(classKey))
            {
                return;
            }
            if (Settings.Instance.FactionClassWeights == null)
            {
                Settings.Instance.FactionClassWeights = new Dictionary<string, float>();
            }
            float clamped = ClampWeight(weight);
            string key = BuildKey(factionDefName, classKey);
            if (Mathf.Abs(clamped - DefaultWeight) < 0.001f)
            {
                Settings.Instance.FactionClassWeights.Remove(key);
            }
            else
            {
                Settings.Instance.FactionClassWeights[key] = clamped;
            }
        }

        public static int CountOverridesForFaction(string factionDefName)
        {
            var dict = Settings.Instance?.FactionClassWeights;
            if (dict == null || dict.Count == 0 || string.IsNullOrEmpty(factionDefName)) return 0;
            string prefix = factionDefName + "|";
            int count = 0;
            foreach (var kv in dict)
            {
                if (kv.Key != null && kv.Key.StartsWith(prefix, StringComparison.Ordinal) && Mathf.Abs(kv.Value - DefaultWeight) >= 0.001f)
                {
                    count++;
                }
            }
            return count;
        }

        public static void ResetFaction(string factionDefName)
        {
            var dict = Settings.Instance?.FactionClassWeights;
            if (dict == null || dict.Count == 0 || string.IsNullOrEmpty(factionDefName)) return;
            string prefix = factionDefName + "|";
            var toRemove = dict.Keys.Where(k => k != null && k.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            for (int i = 0; i < toRemove.Count; i++)
            {
                dict.Remove(toRemove[i]);
            }
        }

        public static void SetAllForFaction(string factionDefName, float weight)
        {
            if (string.IsNullOrEmpty(factionDefName)) return;
            ResetFaction(factionDefName);
            float clamped = ClampWeight(weight);
            if (Mathf.Abs(clamped - DefaultWeight) < 0.001f) return;
            foreach (var entry in GetClassEntries(true).Concat(GetClassEntries(false)))
            {
                SetWeight(factionDefName, entry.Key, clamped);
            }
        }

        public static void ResetAll()
        {
            Settings.Instance?.FactionClassWeights?.Clear();
        }

        public static Dictionary<string, float> ExportFactionWeights(string factionDefName)
        {
            var snapshot = new Dictionary<string, float>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(factionDefName)) return snapshot;
            foreach (var entry in GetClassEntries(true).Concat(GetClassEntries(false)))
            {
                if (!snapshot.ContainsKey(entry.Key))
                {
                    snapshot[entry.Key] = GetWeight(factionDefName, entry.Key);
                }
            }
            return snapshot;
        }

        public static void ImportFactionWeights(string factionDefName, Dictionary<string, float> snapshot)
        {
            if (string.IsNullOrEmpty(factionDefName) || snapshot == null) return;
            ResetFaction(factionDefName);
            foreach (var kv in snapshot)
            {
                SetWeight(factionDefName, kv.Key, kv.Value);
            }
        }

        public static void ApplyTechPreset(string factionDefName, TechLevel techLevel)
        {
            if (string.IsNullOrEmpty(factionDefName)) return;
            ResetFaction(factionDefName);

            Dictionary<string, float> preset;
            if (techLevel <= TechLevel.Neolithic)
            {
                preset = new Dictionary<string, float>(StringComparer.Ordinal)
                {
                    // Tribal Mages: Shamans, Druids, Geomancers & Elementalists thrive; Magitech absent
                    ["TM_Shaman"] = 3.0f,
                    ["Druid"] = 2.5f,
                    ["Geomancer"] = 2.0f,
                    ["TM_Wanderer"] = 1.5f,
                    ["InnerFire"] = 1.5f,
                    ["HeartOfFrost"] = 1.5f,
                    ["StormBorn"] = 1.5f,
                    ["Summoner"] = 1.5f,
                    ["BloodMage"] = 1.5f,
                    ["TM_Empath"] = 1.2f,
                    ["Arcanist"] = 0.4f,
                    ["Paladin"] = 0.4f,
                    ["Enchanter"] = 0.5f,
                    ["TM_Golemancer"] = 0.5f,
                    ["Chronomancer"] = 0.3f,
                    ["Technomancer"] = 0.0f,
                    // Tribal Fighters: Rangers, Gladiators, Apothecaries & Monks thrive; Firearms specs absent
                    ["Ranger"] = 2.5f,
                    ["Gladiator"] = 2.0f,
                    ["TM_Apothecary"] = 2.0f,
                    ["TM_Wayfarer"] = 1.5f,
                    ["TM_Monk"] = 1.5f,
                    ["Bladedancer"] = 1.2f,
                    ["TM_Commander"] = 0.5f,
                    ["DeathKnight"] = 0.5f,
                    ["Faceless"] = 0.5f,
                    ["TM_Psionic"] = 0.5f,
                    ["TM_Sniper"] = 0.0f,
                    ["TM_SuperSoldier"] = 0.0f
                };
            }
            else if (techLevel == TechLevel.Medieval)
            {
                preset = new Dictionary<string, float>(StringComparer.Ordinal)
                {
                    // Medieval Mages
                    ["Paladin"] = 2.0f,
                    ["Priest"] = 2.0f,
                    ["Arcanist"] = 2.0f,
                    ["TM_Bard"] = 1.8f,
                    ["InnerFire"] = 1.5f,
                    ["HeartOfFrost"] = 1.5f,
                    ["StormBorn"] = 1.5f,
                    ["Necromancer"] = 1.5f,
                    ["Enchanter"] = 1.5f,
                    ["TM_Golemancer"] = 1.5f,
                    ["TM_Brightmage"] = 1.5f,
                    ["Druid"] = 1.3f,
                    ["Technomancer"] = 0.0f,
                    // Medieval Fighters
                    ["Gladiator"] = 2.0f,
                    ["Bladedancer"] = 2.0f,
                    ["Ranger"] = 1.8f,
                    ["DeathKnight"] = 1.5f,
                    ["TM_Commander"] = 1.5f,
                    ["TM_Apothecary"] = 1.5f,
                    ["TM_Monk"] = 1.5f,
                    ["TM_Sniper"] = 0.0f,
                    ["TM_SuperSoldier"] = 0.0f
                };
            }
            else if (techLevel == TechLevel.Industrial)
            {
                preset = new Dictionary<string, float>(StringComparer.Ordinal)
                {
                    // Industrial Mages
                    ["Technomancer"] = 2.2f,
                    ["InnerFire"] = 1.2f,
                    ["StormBorn"] = 1.2f,
                    ["Arcanist"] = 1.2f,
                    ["TM_Shaman"] = 0.3f,
                    ["Druid"] = 0.4f,
                    // Industrial Fighters
                    ["TM_Sniper"] = 2.5f,
                    ["TM_SuperSoldier"] = 2.2f,
                    ["TM_Commander"] = 1.8f,
                    ["Gladiator"] = 1.2f,
                    ["Ranger"] = 0.6f,
                    ["TM_Apothecary"] = 0.5f
                };
            }
            else
            {
                preset = new Dictionary<string, float>(StringComparer.Ordinal)
                {
                    // Spacer / Ultra / Archotech Mages
                    ["Technomancer"] = 3.0f,
                    ["Chronomancer"] = 2.2f,
                    ["Arcanist"] = 2.0f,
                    ["TM_Brightmage"] = 1.8f,
                    ["TM_Empath"] = 1.5f,
                    ["Enchanter"] = 1.5f,
                    ["ChaosMage"] = 1.5f,
                    ["TM_Shaman"] = 0.1f,
                    ["Druid"] = 0.2f,
                    // Spacer / Ultra / Archotech Fighters
                    ["TM_Psionic"] = 2.8f,
                    ["TM_SuperSoldier"] = 2.5f,
                    ["TM_Sniper"] = 2.2f,
                    ["TM_Commander"] = 2.0f,
                    ["Bladedancer"] = 1.5f,
                    ["Faceless"] = 1.5f,
                    ["Ranger"] = 0.3f,
                    ["TM_Apothecary"] = 0.3f
                };
            }

            foreach (var kv in preset)
            {
                SetWeight(factionDefName, kv.Key, kv.Value);
            }
        }

        public static void ApplyTechPresetsToAllFactions(IEnumerable<FactionDef> factions)
        {
            if (factions == null) return;
            foreach (var def in factions)
            {
                if (def != null && !def.isPlayer && !string.IsNullOrEmpty(def.defName))
                {
                    ApplyTechPreset(def.defName, def.techLevel);
                }
            }
        }

        public static List<FactionClassEntry> GetClassEntries(bool isMage)
        {
            var entries = new List<FactionClassEntry>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);

            if (isMage)
            {
                AddStock(entries, seenKeys, "TM_Wanderer", "TM_Wanderer", true, () => TorannMagicDefOf.TM_Wanderer, 0, s => s.Wanderer);
                AddStock(entries, seenKeys, "Arcanist", "TM_Arcanist", true, () => TorannMagicDefOf.Arcanist, 0, s => s.Arcanist);
                AddStock(entries, seenKeys, "InnerFire", "TM_FireMage", true, () => TorannMagicDefOf.InnerFire, 0, s => s.FireMage);
                AddStock(entries, seenKeys, "HeartOfFrost", "TM_IceMage", true, () => TorannMagicDefOf.HeartOfFrost, 0, s => s.IceMage);
                AddStock(entries, seenKeys, "StormBorn", "TM_LitMage", true, () => TorannMagicDefOf.StormBorn, 0, s => s.LitMage);
                AddStock(entries, seenKeys, "Geomancer", "TM_Geomancer", true, () => TorannMagicDefOf.Geomancer, 0, s => s.Geomancer);
                AddStock(entries, seenKeys, "Druid", "TM_Druid", true, () => TorannMagicDefOf.Druid, 0, s => s.Druid);
                AddStock(entries, seenKeys, "Paladin", "TM_Paladin", true, () => TorannMagicDefOf.Paladin, 0, s => s.Paladin);
                AddStock(entries, seenKeys, "Priest", "TM_Priest", true, () => TorannMagicDefOf.Priest, 0, s => s.Priest);
                AddStock(entries, seenKeys, "TM_Bard", "TM_Bard", true, () => TorannMagicDefOf.TM_Bard, 0, s => s.Bard);
                AddStock(entries, seenKeys, "Summoner", "TM_Summoner", true, () => TorannMagicDefOf.Summoner, 0, s => s.Summoner);
                AddStock(entries, seenKeys, "Necromancer", "TM_Necromancer", true, () => TorannMagicDefOf.Necromancer, 0, s => s.Necromancer);
                entries.Add(new FactionClassEntry("Demonkin", "TM_Demonkin", true, null, 0, s => s.Demonkin, null, isDemonkin: true));
                seenKeys.Add("Demonkin");
                AddStock(entries, seenKeys, "Technomancer", "TM_Technomancer", true, () => TorannMagicDefOf.Technomancer, 0, s => s.Technomancer);
                AddStock(entries, seenKeys, "BloodMage", "TM_BloodMage", true, () => TorannMagicDefOf.BloodMage, 0, s => s.BloodMage);
                AddStock(entries, seenKeys, "Enchanter", "TM_Enchanter", true, () => TorannMagicDefOf.Enchanter, 0, s => s.Enchanter);
                AddStock(entries, seenKeys, "Chronomancer", "TM_Chronomancer", true, () => TorannMagicDefOf.Chronomancer, 0, s => s.Chronomancer);
                AddStock(entries, seenKeys, "ChaosMage", "TM_ChaosMage", true, () => TorannMagicDefOf.ChaosMage, 0, s => s.ChaosMage);
            }
            else
            {
                AddStock(entries, seenKeys, "TM_Wayfarer", "TM_Wayfarer", false, () => TorannMagicDefOf.TM_Wayfarer, 0, s => s.Wayfarer);
                AddStock(entries, seenKeys, "Gladiator", "TM_Gladiator", false, () => TorannMagicDefOf.Gladiator, 0, s => s.Gladiator);
                AddStock(entries, seenKeys, "Bladedancer", "TM_Bladedancer", false, () => TorannMagicDefOf.Bladedancer, 0, s => s.Bladedancer);
                AddStock(entries, seenKeys, "TM_Sniper", "TM_Sniper", false, () => TorannMagicDefOf.TM_Sniper, 0, s => s.Sniper);
                AddStock(entries, seenKeys, "Ranger", "TM_Ranger", false, () => TorannMagicDefOf.Ranger, 0, s => s.Ranger);
                AddStock(entries, seenKeys, "Faceless", "TM_Faceless", false, () => TorannMagicDefOf.Faceless, 0, s => s.Faceless);
                AddStock(entries, seenKeys, "TM_Psionic", "TM_Psionic", false, () => TorannMagicDefOf.TM_Psionic, 0, s => s.Psionic);
                AddStock(entries, seenKeys, "DeathKnight", "TM_DeathKnight", false, () => TorannMagicDefOf.DeathKnight, 0, s => s.DeathKnight);
                AddStock(entries, seenKeys, "TM_Monk", "TM_Monk", false, () => TorannMagicDefOf.TM_Monk, 0, s => s.Monk);
                AddStock(entries, seenKeys, "TM_Commander", "TM_Commander", false, () => TorannMagicDefOf.TM_Commander, 0, s => s.Commander);
                AddStock(entries, seenKeys, "TM_SuperSoldier", "TM_SuperSoldier", false, () => TorannMagicDefOf.TM_SuperSoldier, 0, s => s.SuperSoldier);
            }

            var customList = TM_ClassUtility.CustomClasses;
            if (customList != null)
            {
                for (int i = 0; i < customList.Count; i++)
                {
                    TM_CustomClass cc = customList[i];
                    if (cc?.classTrait == null) continue;
                    if (isMage && !cc.isMage) continue;
                    if (!isMage && !cc.isFighter) continue;
                    if (cc.isAdvancedClass && (cc.advancedClassOptions == null || !cc.advancedClassOptions.canSpawnWithClass)) continue;
                    if (cc.classTrait == TorannMagicDefOf.TM_Possessor) continue;

                    string traitName = cc.classTrait.defName;
                    if (string.IsNullOrEmpty(traitName)) continue;

                    bool sharedTrait = customList.Count(x => x?.classTrait == cc.classTrait) > 1;
                    string key = sharedTrait ? $"{traitName}:{cc.traitDegree}" : traitName;
                    if (!seenKeys.Add(key)) continue;

                    string builtInLabelKey = BuiltInCustomLabelKey(traitName);
                    entries.Add(new FactionClassEntry(
                        key,
                        builtInLabelKey,
                        isMage,
                        () => cc.classTrait,
                        cc.traitDegree,
                        s => IsCustomClassGloballyEnabled(cc, s),
                        customClass: cc));
                }
            }

            return entries;
        }

        public static bool IsCustomClassGloballyEnabled(TM_CustomClass cc, Settings s)
        {
            if (cc?.classTrait == null || s == null) return true;
            string name = cc.classTrait.defName;
            if (name == "TM_Brightmage") return s.Brightmage;
            if (name == "TM_Shaman") return s.Shaman;
            if (name == "TM_Golemancer") return s.Golemancer;
            if (name == "TM_Empath") return s.Empath;
            if (name == "TM_TheShadow") return s.Shadow;
            if (name == "TM_Apothecary") return s.Apothecary;
            if (s.CustomClass != null && s.CustomClass.TryGetValue(cc.classTrait.ToString(), out bool enabled))
            {
                return enabled;
            }
            return true;
        }

        private static string BuiltInCustomLabelKey(string traitDefName) => traitDefName switch
        {
            "TM_Brightmage" => "TM_Brightmage",
            "TM_Shaman" => "TM_Shaman",
            "TM_Golemancer" => "TM_Golemancer",
            "TM_Empath" => "TM_Empath",
            "TM_TheShadow" => "TM_Shadow",
            "TM_Apothecary" => "TM_Apothecary",
            _ => null
        };

        private static void AddStock(
            List<FactionClassEntry> entries,
            HashSet<string> seenKeys,
            string key,
            string labelKey,
            bool isMage,
            Func<TraitDef> traitResolver,
            int degree,
            Func<Settings, bool> enabledCheck)
        {
            if (seenKeys.Add(key))
            {
                entries.Add(new FactionClassEntry(key, labelKey, isMage, traitResolver, degree, enabledCheck));
            }
        }

        public static List<(FactionClassEntry Entry, float Weight)> GetEligibleWeightedCandidates(
            Pawn pawn,
            string factionDefName,
            bool isMage)
        {
            var settings = Settings.Instance;
            var entries = GetClassEntries(isMage);
            var candidates = new List<(FactionClassEntry Entry, float Weight)>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.IsGloballyEnabled(settings)) continue;
                if (pawn != null && !entry.CanPawnReceive(pawn)) continue;
                float weight = GetWeight(factionDefName, entry.Key);
                if (weight <= 0f) continue;
                candidates.Add((entry, weight));
            }
            return candidates;
        }

        public static bool TryPickWeightedClass(
            Pawn pawn,
            string factionDefName,
            bool isMage,
            out FactionClassEntry chosen)
        {
            chosen = null;
            var candidates = GetEligibleWeightedCandidates(pawn, factionDefName, isMage);
            if (candidates.Count == 0) return false;

            float totalWeight = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                totalWeight += candidates[i].Weight;
            }
            if (totalWeight <= 0f) return false;

            float roll = Rand.Range(0f, totalWeight);
            float cumulative = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                cumulative += candidates[i].Weight;
                if (roll <= cumulative || i == candidates.Count - 1)
                {
                    chosen = candidates[i].Entry;
                    return true;
                }
            }

            chosen = candidates[candidates.Count - 1].Entry;
            return true;
        }
    }

    public class FactionClassWeightsWindow : Window
    {
        public override Vector2 InitialSize => new Vector2(860f, 700f);

        private static Dictionary<string, float> clipboard;
        private static string clipboardSourceLabel;

        private readonly string factionDefName;
        private readonly FactionDef factionDef;
        private Vector2 scrollPosition = Vector2.zero;
        private string searchFilter = string.Empty;

        public FactionClassWeightsWindow(string factionDefName)
        {
            this.factionDefName = factionDefName ?? string.Empty;
            this.factionDef = !string.IsNullOrEmpty(this.factionDefName)
                ? DefDatabase<FactionDef>.GetNamedSilentFail(this.factionDefName)
                : null;
            base.closeOnCancel = true;
            base.doCloseButton = true;
            base.doCloseX = true;
            base.absorbInputAroundWindow = true;
            base.forcePause = true;
        }

        public override void PostClose()
        {
            base.PostClose();
            Settings.Instance?.Write();
        }

        public override void DoWindowContents(Rect inRect)
        {
            float curY = inRect.y;
            string factionTitle = factionDef != null && !string.IsNullOrEmpty(factionDef.label)
                ? $"{factionDef.LabelCap} ({factionDefName})"
                : factionDefName;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, curY, inRect.width - 36f, 32f),
                "TM_FactionClassWeightsTitle".Translate(factionTitle));
            curY += 34f;

            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            string info = "TM_FactionClassWeightsInfo".Translate();
            float infoHeight = Mathf.Max(18f, Text.CalcHeight(info, inRect.width));
            Widgets.Label(new Rect(inRect.x, curY, inRect.width, infoHeight), info);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            curY += infoHeight + 8f;

            // Top Toolbar: Presets, Copy/Paste, Search
            float btnH = 26f;
            float bx = inRect.x;
            if (Widgets.ButtonText(new Rect(bx, curY, 128f, btnH), "TM_FactionClassWeightsAll100".Translate()))
            {
                FactionClassWeightSettings.ResetFaction(factionDefName);
            }
            bx += 134f;

            if (Widgets.ButtonText(new Rect(bx, curY, 114f, btnH), "TM_FactionClassWeightsAll0".Translate()))
            {
                FactionClassWeightSettings.SetAllForFaction(factionDefName, 0f);
            }
            bx += 120f;

            TechLevel effectiveTech = factionDef?.techLevel ?? TechLevel.Industrial;
            string techBtnLabel = "TM_FactionClassWeightsTechPreset".Translate(effectiveTech.ToStringHuman().CapitalizeFirst());
            if (Widgets.ButtonText(new Rect(bx, curY, 206f, btnH), techBtnLabel))
            {
                FactionClassWeightSettings.ApplyTechPreset(factionDefName, effectiveTech);
            }
            bx += 212f;

            if (Widgets.ButtonText(new Rect(bx, curY, 80f, btnH), "TM_FactionClassWeightsCopy".Translate()))
            {
                clipboard = FactionClassWeightSettings.ExportFactionWeights(factionDefName);
                clipboardSourceLabel = factionTitle;
            }
            bx += 86f;

            bool canPaste = clipboard != null && clipboard.Count > 0;
            GUI.enabled = canPaste;
            Rect pasteRect = new Rect(bx, curY, 84f, btnH);
            if (Widgets.ButtonText(pasteRect, "TM_FactionClassWeightsPaste".Translate()) && canPaste)
            {
                FactionClassWeightSettings.ImportFactionWeights(factionDefName, clipboard);
            }
            GUI.enabled = true;
            if (canPaste && !string.IsNullOrEmpty(clipboardSourceLabel))
            {
                TooltipHandler.TipRegion(pasteRect, clipboardSourceLabel);
            }
            bx += 92f;

            // Search box on the right side of the toolbar
            float searchWidth = Mathf.Max(110f, inRect.xMax - bx);
            searchFilter = Widgets.TextField(new Rect(bx, curY + 1f, searchWidth, btnH - 2f), searchFilter ?? string.Empty);
            curY += btnH + 10f;

            var allMages = FactionClassWeightSettings.GetClassEntries(true);
            var allFighters = FactionClassWeightSettings.GetClassEntries(false);

            float totalMageWeight = ComputeActiveTotalWeight(allMages);
            float totalFighterWeight = ComputeActiveTotalWeight(allFighters);

            var visibleMages = FilterEntries(allMages);
            var visibleFighters = FilterEntries(allFighters);

            // Column Headers
            float colGap = 20f;
            float colWidth = (inRect.width - 20f - colGap) * 0.5f;
            GUI.color = Color.magenta;
            Widgets.Label(new Rect(inRect.x, curY, colWidth, 24f),
                $"{("TM_EnabledMages".Translate())} ({allMages.Count(e => e.IsGloballyEnabled(Settings.Instance) && FactionClassWeightSettings.GetWeight(factionDefName, e.Key) > 0f)}/{allMages.Count})");
            GUI.color = Color.green;
            Widgets.Label(new Rect(inRect.x + colWidth + colGap, curY, colWidth, 24f),
                $"{("TM_EnabledFighters".Translate())} ({allFighters.Count(e => e.IsGloballyEnabled(Settings.Instance) && FactionClassWeightSettings.GetWeight(factionDefName, e.Key) > 0f)}/{allFighters.Count})");
            GUI.color = Color.white;
            curY += 26f;
            Widgets.DrawLineHorizontal(inRect.x, curY - 2f, inRect.width);

            float closeReserve = 48f;
            Rect outerRect = new Rect(inRect.x, curY, inRect.width, Mathf.Max(120f, inRect.yMax - curY - closeReserve));
            int maxRows = Mathf.Max(visibleMages.Count, visibleFighters.Count);
            float rowStride = 44f;
            Rect viewRect = new Rect(0f, 0f, outerRect.width - 18f, Mathf.Max(outerRect.height, maxRows * rowStride + 12f));

            Widgets.BeginScrollView(outerRect, ref scrollPosition, viewRect);
            float innerColWidth = (viewRect.width - colGap) * 0.5f;
            DrawColumn(new Rect(0f, 4f, innerColWidth, viewRect.height), visibleMages, totalMageWeight, rowStride, new Color(1f, 0.55f, 1f));
            DrawColumn(new Rect(innerColWidth + colGap, 4f, innerColWidth, viewRect.height), visibleFighters, totalFighterWeight, rowStride, new Color(0.55f, 1f, 0.55f));
            Widgets.EndScrollView();
        }

        private float ComputeActiveTotalWeight(List<FactionClassEntry> entries)
        {
            float sum = 0f;
            var s = Settings.Instance;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsGloballyEnabled(s)) continue;
                float w = FactionClassWeightSettings.GetWeight(factionDefName, entries[i].Key);
                if (w > 0f) sum += w;
            }
            return sum;
        }

        private List<FactionClassEntry> FilterEntries(List<FactionClassEntry> entries)
        {
            if (string.IsNullOrWhiteSpace(searchFilter)) return entries;
            string needle = searchFilter.Trim();
            return entries.Where(e =>
                e.DisplayLabel().IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0
                || e.Key.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void DrawColumn(
            Rect colRect,
            List<FactionClassEntry> entries,
            float totalActiveWeight,
            float rowStride,
            Color sliderTint)
        {
            var settings = Settings.Instance;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                Rect row = new Rect(colRect.x, colRect.y + i * rowStride, colRect.width, rowStride - 2f);
                if (i % 2 == 1) Widgets.DrawLightHighlight(row);

                bool globallyEnabled = entry.IsGloballyEnabled(settings);
                float weight = FactionClassWeightSettings.GetWeight(factionDefName, entry.Key);
                bool isCustomized = Mathf.Abs(weight - FactionClassWeightSettings.DefaultWeight) >= 0.001f;

                // Top half: Class name + Share / Status + optional single-row reset button
                string label = entry.DisplayLabel();
                string statusText;
                if (!globallyEnabled)
                {
                    statusText = "TM_FactionClassWeightsGlobalOff".Translate();
                }
                else if (weight <= 0f)
                {
                    statusText = "TM_FactionClassWeightsOff".Translate();
                }
                else
                {
                    float sharePct = totalActiveWeight > 0f ? (weight / totalActiveWeight) * 100f : 0f;
                    statusText = $"{weight:0.0}x ({sharePct:0.0}%)";
                }

                GUI.color = !globallyEnabled
                    ? Color.gray
                    : (weight <= 0f ? new Color(0.65f, 0.65f, 0.65f) : (isCustomized ? Color.yellow : Color.white));
                Widgets.Label(new Rect(row.x + 4f, row.y + 1f, row.width * 0.56f, 20f), label);

                Text.Anchor = TextAnchor.UpperRight;
                float statusRightPad = isCustomized ? 26f : 4f;
                Widgets.Label(new Rect(row.x + row.width * 0.50f, row.y + 1f, row.width * 0.50f - statusRightPad, 20f), statusText);
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;

                if (isCustomized)
                {
                    Rect resetBtn = new Rect(row.xMax - 22f, row.y + 1f, 20f, 18f);
                    if (Widgets.ButtonText(resetBtn, "×"))
                    {
                        FactionClassWeightSettings.SetWeight(factionDefName, entry.Key, FactionClassWeightSettings.DefaultWeight);
                        weight = FactionClassWeightSettings.DefaultWeight;
                    }
                }

                // Bottom half: Horizontal slider 0.0x .. 5.0x
                Rect sliderRect = new Rect(row.x + 4f, row.y + 21f, row.width - 8f, 18f);
                GUI.color = globallyEnabled ? sliderTint : Color.gray;
                float newWeight = Widgets.HorizontalSlider(sliderRect, weight, FactionClassWeightSettings.MinWeight, FactionClassWeightSettings.MaxWeight, false, null, null, null, 0.1f);
                GUI.color = Color.white;
                if (Mathf.Abs(newWeight - weight) >= 0.001f)
                {
                    FactionClassWeightSettings.SetWeight(factionDefName, entry.Key, newWeight);
                }
            }
        }
    }
}
