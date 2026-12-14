using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal sealed class FiniteSkillLedger : IExposable
    {
        private Dictionary<string, int> first, second;

        internal int Rank(string owner, int line)
        {
            var ranks = line == 0 ? first : second;
            return ranks != null && ranks.TryGetValue(owner, out int value) ? Math.Max(0, Math.Min(3, value)) : 0;
        }

        internal void Set(string owner, int line, int rank)
        {
            var ranks = line == 0 ? (first ??= new Dictionary<string,int>()) : (second ??= new Dictionary<string,int>());
            ranks[owner] = rank;
        }

        internal int Spent(bool might) => Sum(first, might) + Sum(second, might);
        private static int Sum(Dictionary<string,int> ranks, bool might)
            => ranks?.Where(r => FiniteSkillTrees.HasLine(r.Key, 0) && FiniteSkillTrees.IsMight(r.Key) == might)
                .Sum(r => Math.Max(0,Math.Min(3,r.Value))) ?? 0;

        internal int Reset(bool might)
        {
            int refunded = ClearBranch(first, might) + ClearBranch(second, might);
            return refunded;
        }

        private static int ClearBranch(Dictionary<string, int> ranks, bool might)
        {
            if (ranks == null || ranks.Count == 0) return 0;
            int total = 0;
            foreach (var key in ranks.Keys.ToList())
            {
                if (!FiniteSkillTrees.HasLine(key, 0) || FiniteSkillTrees.IsMight(key) != might) continue;
                total += Math.Max(0, Math.Min(3, ranks[key]));
                ranks.Remove(key);
            }
            return total;
        }

        public void ExposeData()
        {
            Scribe_Collections.Look(ref first,"finiteSkillRanksA",LookMode.Value,LookMode.Value);
            Scribe_Collections.Look(ref second,"finiteSkillRanksB",LookMode.Value,LookMode.Value);
        }
    }

    public static class FiniteSkillTrees
    {
        private sealed class Tree
        {
            internal string Owner;
            internal bool Might, Career;
            internal int Lines;
        }
        private static readonly Dictionary<string, Tree> Trees = new Dictionary<string, Tree>(StringComparer.Ordinal);
        static FiniteSkillTrees()
        {
            Add("TM_AlterStorm", false, owner: "TM_Rainmaker");
            Add("TM_ArcaneBarrier", false);
            Add("TM_AwarenessBrand", false, owner: "TM_Branding");
            Add("TM_BlankMind", false);
            Add("TM_Blur", false);
            Add("TM_BreachingCharge", true);
            Add("TM_BriarPatch", false);
            Add("TM_Buckshot", true, owner: "TM_SoldierWeaponTechniques");
            Add("TM_BurningFury", true, lines: 1);
            Add("TM_CauterizeWound", false);
            Add("TM_ChargeBattery", false);
            Add("TM_DirtDevil", false);
            Add("TM_DryGround", false);
            Add("TM_EMP", false);
            Add("TM_EmotionBrand", false, owner: "TM_Branding");
            Add("TM_EnchantedAura", false);
            Add("TM_FadeEmotions", false);
            Add("TM_FertileLands", false);
            Add("TM_FightersFocus", true);
            Add("TM_FitnessBrand", false, owner: "TM_Branding");
            Add("TM_Flight", false);
            Add("TM_GearRepair", true);
            Add("TM_HeatShield", false);
            Add("TM_HeavyBlow", true);
            Add("TM_HerbalBliss", true, owner: "TM_Herbalist");
            Add("TM_HerbalClarity", true, owner: "TM_Herbalist");
            Add("TM_Ignite", false);
            Add("TM_InnerHealing", true);
            Add("TM_Invisibility", false);
            Add("TM_Legion", true);
            Add("TM_LightSkipGlobal", false, owner: "TM_LightSkip");
            Add("TM_LightSkipMass", false, owner: "TM_LightSkip");
            Add("TM_LightningTrap", false);
            Add("TM_MagicWardrobe", false);
            Add("TM_ManaShield", false);
            Add("TM_MechaniteReprogramming", false);
            Add("TM_Mk203GL", true, owner: "TM_SoldierWeaponTechniques");
            Add("TM_NanoStimulant", false);
            Add("TM_PistolWhip", true);
            Add("TM_PommelStrike", true);
            Add("TM_PowerNode", false);
            Add("TM_ProtectionBrand", false, owner: "TM_Branding");
            Add("TM_ShapeshiftDW", false, owner: "TM_Shapeshift");
            Add("TM_SiphonBrand", false, owner: "TM_Branding");
            Add("TM_SiphonMana", false);
            Add("TM_SnapFreeze", false);
            Add("TM_SpellMending", false);
            Add("TM_StrongBack", true);
            Add("TM_Sunlight", false);
            Add("TM_SuppressingFire", true);
            Add("TM_TeachMagic", false);
            Add("TM_TeachMight", true);
            Add("TM_TempestStrike", true);
            Add("TM_ThickSkin", true);
            Add("TM_ThrowingKnife", true);
            Add("TM_TimeMark", false);
            Add("TM_TransferMana", false);
            Add("TM_VitalityBrand", false, owner: "TM_Branding");
            Add("TM_WetGround", false);
            Add("TM_ApothecaryAntitoxin", true, career: true);
            Add("TM_ApothecaryGoldenHour", true, career: true);
            Add("TM_BladePassage", true, career: true);
            Add("TM_BladeSevenSteps", true, career: true);
            Add("TM_CommanderWorkCrew", true, career: true);
            Add("TM_CommanderRally", true, career: true);
            Add("TM_CommanderOperationEvac", true, career: true);
            Add("TM_CommanderOperationAid", true, owner: "TM_CommanderOperationEvac", career: true);
            Add("TM_FacelessEcho", true, career: true);
            Add("TM_GladiatorManeuver", true, career: true);
            Add("TM_GladiatorSweep", true, career: true);
            Add("TM_MonkPalmSeal", true, career: true);
            Add("TM_MonkSilentMeridian", true, career: true);
            Add("TM_PsionicKineticCrucible", true, career: true);
            Add("TM_RangerBreakthrough", true, career: true);
            Add("TM_RangerSafeTrail", true, career: true);
            Add("TM_SniperArmorFracture", true, career: true);
            Add("TM_SniperAimedShot", true, career: true);
            Add("TM_SniperSingleOpening", true, career: true);
            Add("TM_SuperSoldierFieldDressing", true, career: true);
            Add(CombatClassModernization.SoldierPistolVolleyId, true, career: true);
            Add(CombatClassModernization.SoldierDoctrineId, true, career: true);
            Add(CombatClassModernization.ShadowUmbralEclipseId, true, career: true);
            Add(CombatClassModernization.DeathKnightVanguardId, true, career: true);
        }
        private static void Add(string id, bool might, string owner = null, bool career = false, int lines = 2)
        {
            var tree = new Tree { Owner = owner ?? id, Might = might, Career = career, Lines = lines };
            Trees[id] = tree;
            if (owner != null && !Trees.ContainsKey(owner)) Trees.Add(owner, tree);
        }
        private static Tree Get(string id) => id != null && Trees.TryGetValue(id, out var tree) ? tree : null;
        public static string OwnerId(string abilityId) => Get(abilityId)?.Owner;
        public static int LineCount(string abilityId) => Get(abilityId)?.Lines ?? 0;
        public static bool HasLine(string abilityId, int line) => line >= 0 && line < LineCount(abilityId);
        public static IEnumerable<string> AbilityIds => Trees.Keys;
        public static bool IsMight(string abilityId) => Get(abilityId)?.Might == true;
        public static int Rank(Pawn pawn, string abilityId, int line)
        {
            var tree = Get(abilityId);
            if (tree == null || line < 0 || line >= tree.Lines || !ClassIdentity.TryGetState(pawn, out var state)) return 0;
            int rank = (ClassIdentity.Component(pawn).FiniteSkills?.Rank(tree.Owner,line) ?? 0);
            return rank > 0 && Owns(pawn, abilityId) ? rank : 0;
        }
        public static bool Owns(Pawn pawn, string abilityId)
        {
            var tree = Get(abilityId);
            if (tree == null || !ClassIdentity.TryGetState(pawn, out var state)
                || (state.Vocation & (tree.Might ? Vocation.Warrior : Vocation.Mage)) == 0) return false;
            if (tree.Career) return CareerFiniteSkills.Owns(pawn, abilityId);
            if (tree.Might)
            {
                var comp = pawn.GetCompAbilityUserMight();
                var data = comp?.ExistingMightData;
                if (data == null) return false;
                if (tree.Owner == "TM_SoldierWeaponTechniques")
                    return HasMight(comp, data, "TM_Buckshot") || HasMight(comp, data, "TM_Mk203GL");
                return HasMight(comp, data, tree.Owner);
            }
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic?.ExistingMagicData == null) return false;
            var owner = DefDatabase<TMAbilityDef>.GetNamedSilentFail(tree.Owner);
            if (owner == null) return false;
            if (tree.Owner == "TM_NanoStimulant" && ClassIdentity.IsTechnomancer(pawn) &&
                magic.ExistingMagicData.MagicPowersT.Any(p => p?.learned == true && p.TMabilityDefs.Contains(TorannMagicDefOf.TM_TechnoWeapon))) return true;
            if (ClassSpellAccess.FlagAbilities(magic).Contains(owner)) return true;
            if (state.Find("rwom.chaos")?.Chaos?.Contains("rwom." + tree.Owner.ToLowerInvariant()) == true) return false;
            return magic.ExistingMagicData.AllMagicPowers.Any(p => p?.learned == true && p.TMabilityDefs.Contains(owner));
        }
        private static bool HasMight(CompAbilityUserMight comp, MightData data, string id)
        {
            bool known = id switch {
                "TM_GearRepair" => comp.skill_GearRepair,
                "TM_InnerHealing" => comp.skill_InnerHealing,
                "TM_StrongBack" => comp.skill_StrongBack,
                "TM_HeavyBlow" => comp.skill_HeavyBlow,
                "TM_ThickSkin" => comp.skill_ThickSkin,
                "TM_FightersFocus" => comp.skill_FightersFocus,
                "TM_TeachMight" => comp.skill_Teach,
                "TM_ThrowingKnife" => comp.skill_ThrowingKnife,
                "TM_BurningFury" => comp.skill_BurningFury,
                "TM_PommelStrike" => comp.skill_PommelStrike,
                "TM_TempestStrike" => comp.skill_TempestStrike,
                "TM_Legion" => comp.skill_Legion,
                "TM_PistolWhip" => comp.skill_PistolWhip,
                "TM_SuppressingFire" => comp.skill_SuppressingFire,
                "TM_Mk203GL" => comp.skill_Mk203GL,
                "TM_Buckshot" => comp.skill_Buckshot,
                "TM_BreachingCharge" => comp.skill_BreachingCharge,
                _ => false
            };
            if (known) return true;
            var def = DefDatabase<TMAbilityDef>.GetNamedSilentFail(id);
            return def != null && data.AllMightPowers.Any(p => p?.learned == true && p.TMabilityDefs.Contains(def));
        }
        public static bool CanBuy(Pawn pawn, string abilityId, int line)
        {
            var tree = Get(abilityId);
            if (tree == null || line < 0 || line >= tree.Lines || !Owns(pawn, abilityId)) return false;
            var state = ClassIdentity.Component(pawn).State;
            if ((ClassIdentity.Component(pawn).FiniteSkills?.Rank(tree.Owner,line) ?? 0) >= 3) return false;
            return tree.Might ? pawn.GetCompAbilityUserMight()?.ExistingMightData?.MightAbilityPoints > 0
                : pawn.GetCompAbilityUserMagic()?.ExistingMagicData?.MagicAbilityPoints > 0;
        }
        public static bool TryBuy(Pawn pawn, string abilityId, int line, int expectedRank)
        {
            if (!CanBuy(pawn, abilityId, line)) return false;
            var tree = Get(abilityId);
            var state = ClassIdentity.Component(pawn).State;
            if (expectedRank != (ClassIdentity.Component(pawn).FiniteSkills?.Rank(tree.Owner,line) ?? 0)) return false;
            if (tree.Might) pawn.GetCompAbilityUserMight().ExistingMightData.MightAbilityPoints--;
            else pawn.GetCompAbilityUserMagic().ExistingMagicData.MagicAbilityPoints--;
            ClassIdentity.Component(pawn).EnsureFiniteSkills().Set(tree.Owner,line,expectedRank+1);
            state.NotifyFinitePurchase();
            return true;
        }
    }
}
