using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AbilityUser;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using Verse;
using AbilityDef = AbilityUser.AbilityDef;

namespace TorannMagic.GrimoireEditing
{
    // The draft owns no gameplay state. Callers must explicitly apply it.
    public sealed class GrimoireSkillDraft
    {
        public bool Learned, Autocast;
        public int Tier, Power, Efficiency, Versatility;
        public readonly Pawn Pawn;
        private readonly MagicPower magic;
        private readonly MightPower might;
        private readonly object data;
        private readonly ClassProgressionState state;
        private readonly List<AbilityDef> family;
        private readonly MagicPowerSkill[] magicSkills;
        private readonly MightPowerSkill[] mightSkills;
        private readonly MagicPower[] sharedAliases=Array.Empty<MagicPower>();
        private int[] initial;
        public int MaxTier => family.Count - 1;
        public TMAbilityDef Definition => family[Math.Max(0, Math.Min(Tier, MaxTier))] as TMAbilityDef;
        public int Maximum(int role) => magicSkills != null ? magicSkills[role]?.levelMax ?? 0 : mightSkills[role]?.levelMax ?? 0;
        public string UpgradeLabel(int role) => magicSkills != null ? magicSkills[role]?.label : mightSkills[role]?.label;
        public string UpgradeDescription(int role) => magicSkills != null ? magicSkills[role]?.desc : mightSkills[role]?.desc;

        private GrimoireSkillDraft(Pawn pawn, MagicPower mp, MightPower wp)
        {
            Pawn = pawn; magic = mp; might = wp;
            family = new List<AbilityDef>(mp?.TMabilityDefs ?? wp?.TMabilityDefs ?? new List<AbilityDef>());
            if (family.Count == 0 || family.Any(d => !(d is TMAbilityDef)))
                throw new ArgumentException("An editor skill requires a resolved ability family.");
            state = pawn.GetComp<CompClassProgression>()?.State;
            var def = (TMAbilityDef)family[0];
            if (mp != null)
            {
                var md = pawn.GetCompAbilityUserMagic()?.ExistingMagicData; data = md;
                magicSkills = new[] { md?.GetSkill_Power(def), md?.GetSkill_Efficiency(def), md?.GetSkill_Versatility(def) };
                if(md!=null&&family.Any(d=>d.defName=="TM_SoulBond"||d.defName=="TM_ShadowBolt"||d.defName=="TM_Dominate"||d.defName=="TM_ChainLightning"||d.defName=="TM_Sentinel"||d.defName=="TM_Heal"))
                    sharedAliases=md.AllMagicPowers
                        .Where(p=>p!=mp&&p?.TMabilityDefs!=null&&p.TMabilityDefs.SequenceEqual(family)).Distinct().ToArray();
            }
            else
            {
                var wd = pawn.GetCompAbilityUserMight()?.ExistingMightData; data = wd;
                mightSkills = new[] { wd?.GetSkill_Power(def), wd?.GetSkill_Efficiency(def), wd?.GetSkill_Versatility(def) };
            }
            Reload();
        }

        public static GrimoireSkillDraft ForMagic(Pawn pawn, MagicPower power)
        {
            var comp=pawn?.GetCompAbilityUserMagic();
            // Catalogue aliases must resolve exactly as the ordinary grimoire,
            // particularly the shared Warlock/Succubus spell families.
            var owner=comp?.ExistingMagicData==null?null:TM_ClassState.PreferredMagicOwner(comp,power?.TMabilityDefs?.FirstOrDefault());
            return new GrimoireSkillDraft(pawn,owner??power,null);
        }
        public static GrimoireSkillDraft ForMight(Pawn pawn, MightPower power) => new GrimoireSkillDraft(pawn, null, power);
        private int Rank(int role) => magicSkills != null ? magicSkills[role]?.level ?? 0 : mightSkills[role]?.level ?? 0;
        private int[] Read() => new[] { (magic?.learned ?? might.learned) ? 1 : 0, magic?.level ?? might.level,
            (magic?.autocast ?? might.autocast) ? 1 : 0, Rank(0), Rank(1), Rank(2) }
            .Concat(sharedAliases.SelectMany(p=>new[]{p.learned?1:0,p.level,p.autocast?1:0})).ToArray();
        private void Reload()
        {
            initial = Read(); Learned = initial[0] != 0; Tier = initial[1]; Autocast = initial[2] != 0;
            Power = initial[3]; Efficiency = initial[4]; Versatility = initial[5];
        }

        private static HashSet<AbilityDef> Children(IEnumerable<AbilityDef> definitions)
        {
            var result = new HashSet<AbilityDef>();
            foreach (var def in definitions.OfType<TMAbilityDef>())
            {
                foreach (var child in def.childAbilities ?? new List<TMAbilityDef>())
                    if (child != null && child.shouldInitialize) result.Add(child);
                // This legacy child is granted by the ordinary grimoire outside XML.
                if (def.defName == "TM_TechnoWeapon")
                {
                    var nano = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_NanoStimulant");
                    if (nano != null) result.Add(nano);
                }
            }
            return result;
        }

        private void ReconcileChildren(CompAbilityUser comp)
        {
            var children = Children(family);
            if (Learned)
            {
                foreach (var child in children) TM_ClassState.AddRuntimeAbility(comp, child);
                return;
            }
            // A child can also be learned directly or shared by another parent.
            // Removing one owner must not remove another owner's button.
            var retained = new HashSet<AbilityDef>();
            if (magic != null)
                foreach (var owner in GrimoireEditorSummary.ExistingPowers<MagicPower>(data).Where(p => p != magic && p.learned))
                {
                    if (owner.TMabilityDefs == null) continue;
                    retained.UnionWith(owner.TMabilityDefs);
                    retained.UnionWith(Children(owner.TMabilityDefs));
                }
            else
                foreach (var owner in GrimoireEditorSummary.ExistingPowers<MightPower>(data).Where(p => p != might && p.learned))
                {
                    if (owner.TMabilityDefs == null) continue;
                    retained.UnionWith(owner.TMabilityDefs);
                    retained.UnionWith(Children(owner.TMabilityDefs));
                }
            children.ExceptWith(retained);
            comp.AbilityData.Powers.RemoveAll(a => a != null && children.Contains(a.Def));
        }

        public bool Apply(bool advanced, out string error)
        {
            error = null;
            var progression = Pawn?.GetComp<CompClassProgression>();
            if (Pawn == null || Pawn.Dead || Pawn.Destroyed || Scribe.mode != LoadSaveMode.Inactive
                || progression?.SpiritRitual != null || SpiritRebirthState.TryGetPossessingSpirit(Pawn, out _))
            { error = "TM_EditorUnavailable"; return false; }
            var mc = Pawn.GetCompAbilityUserMagic(); var wc = Pawn.GetCompAbilityUserMight();
            bool owns = magic != null
                ? ReferenceEquals(data, mc?.ExistingMagicData) && GrimoireEditorSummary.ExistingPowers<MagicPower>(data).Contains(magic)
                : ReferenceEquals(data, wc?.ExistingMightData) && GrimoireEditorSummary.ExistingPowers<MightPower>(data).Contains(might);
            if (!owns || !ReferenceEquals(state, progression?.State) || !initial.SequenceEqual(Read()))
            { error = "TM_EditorStale"; return false; }
            var ranks = new[] { Power, Efficiency, Versatility };
            if (Tier < 0 || Tier > MaxTier || ranks.Where((n, i) => n < 0 || n > Maximum(i)).Any())
            { error = "TM_EditorRange"; return false; }
            if (!advanced && Learned && magic != null && !ClassSpellAccess.CanLearn(Pawn, magic))
            { error = "TM_EditorSkillLocked"; return false; }
            var summary = GrimoireEditorSummary.Read(Pawn);
            if (Learned && (magic != null ? !summary.HasMagic : !summary.HasMight))
            { error = "TM_EditorMissingBranch"; return false; }

            var current = family[Learned ? Tier : 0];
            CompAbilityUser comp = magic != null ? (CompAbilityUser)mc : wc;
            int cooldown = comp.AbilityData.Powers.Where(a => a != null && family.Contains(a.Def))
                .Select(a => a.CooldownTicksLeft).DefaultIfEmpty(0).Max();
            var rollback=new GrimoireSkillRollback(Pawn,comp,data);
            try
            {
            if (magic != null)
            {
                magic.learned = Learned;
                magic.level = Learned ? Tier : 0;
                magic.autocast = Learned && Autocast;
                if (Learned && Autocast && current is TMAbilityDef tmCur && TMDefs.TM_AutocastDefaults.CanConfigureAutocast(tmCur)
                    && !AutoCast.AutocastPolicy.HasPlayerToggle(tmCur, magic.autocasting))
                {
                    magic.autocasting = TMDefs.TM_AutocastDefaults.For(tmCur, false).CopyForOwner();
                }
            }
            else
            {
                might.learned = Learned;
                might.level = Learned ? Tier : 0;
                might.autocast = Learned && Autocast;
                if (Learned && Autocast && current is TMAbilityDef tmCur && TMDefs.TM_AutocastDefaults.CanConfigureAutocast(tmCur)
                    && !AutoCast.AutocastPolicy.HasPlayerToggle(tmCur, might.autocasting))
                {
                    might.autocasting = TMDefs.TM_AutocastDefaults.For(tmCur, true).CopyForOwner();
                }
            }
            // Explicit editing supersedes the legacy duplicate's saved union.
            // Otherwise restoration would undo forgetting or lowering a tier.
            foreach(var alias in sharedAliases){alias.learned=false;alias.level=0;alias.autocast=false;}
            for (int i = 0; i < 3; i++)
            {
                int rank = Learned ? ranks[i] : 0;
                string label = magicSkills != null ? magicSkills[i]?.label : mightSkills[i]?.label;
                if (magicSkills != null && magicSkills[i] != null) magicSkills[i].level = rank;
                if (mightSkills != null && mightSkills[i] != null) mightSkills[i].level = rank;
                GrimoireKnowledge.SyncRank(Pawn, current, label, rank);
            }
            // Remove old tier knowledge as well as runtime buttons; otherwise a
            // later reconciliation can revive an obsolete spell tier.
            var knowledge = Pawn.GetComp<AbilityKnowledgeComp>();
            foreach (var def in family) if (def != current) knowledge?.Remove(SpellIds.Of(def));
            GrimoireKnowledge.SyncEntry(Pawn, current, Learned ? Tier : 0, Learned);
            if (knowledge != null) knowledge.GetOrCreate(SpellIds.Of(current), Learned ? Tier : 0).autocast = Learned && Autocast;
            comp.AbilityData.Powers.RemoveAll(a => a != null && family.Contains(a.Def) && (!Learned || a.Def != current));
            if (Learned && ((TMAbilityDef)current).shouldInitialize)
            {
                TM_ClassState.AddRuntimeAbility(comp, current);
                foreach (var runtime in comp.AbilityData.Powers.Where(a => a.Def == current)) runtime.CooldownTicksLeft = cooldown;
            }
            if (family.FirstOrDefault() is TMAbilityDef rootPassive)
                PortableClassPassives.SyncFromEditor(Pawn, rootPassive, Learned);
            ReconcileChildren(comp);
            if(!Learned&&magic!=null&&family.Any(d=>d.defName=="TM_Recall"||d.defName=="TM_TimeMark"))
            {
                // The stored snapshot is a live return destination, not learned
                // progression. Forgetting must not leave that old return usable.
                mc.recallSet=false;mc.recallSpell=false;mc.recallExpiration=0;
                mc.recallPosition=default(IntVec3);mc.recallMap=null;mc.recallBodyId=0;
                mc.recallNeedDefnames?.Clear();mc.recallNeedValues?.Clear();
                mc.recallHediffList?.Clear();mc.recallHediffDefSeverityList?.Clear();
                mc.recallHediffDefTicksRemainingList?.Clear();mc.recallInjuriesList?.Clear();
                mc.AbilityData.Powers.RemoveAll(a=>a?.Def==TorannMagicDefOf.TM_Recall);
            }
            if (Learned && magic != null)
            {
                // Use the same native unlock rules as regular progression. Saved
                // standalone children remain separate learned entries, as in play.
                if (family.Any(d => d.defName == "TM_LightSkip")) ClassSpellAccess.RestoreBrightmageChildren(mc);
                if (family.Any(d => d.defName == "TM_Recall")) ClassSpellAccess.RestoreChronomancerChildren(mc);
                if (family.Any(d => d.defName == "TM_EnchantedBody" || d.defName == "TM_Shapeshift")) ClassSpellAccess.RestoreEnchanterChildren(mc);
            }
            if (!Learned)
                foreach (var flag in comp.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    if (flag.FieldType == typeof(bool) && (flag.Name.StartsWith("spell_") || flag.Name.StartsWith("skill_")))
                    {
                        string name = "TM_" + flag.Name.Substring(flag.Name.IndexOf('_') + 1);
                        if (family.Any(d => d.defName == name || flag.Name == "spell_Rain" && d.defName == "TM_Rainmaker")) flag.SetValue(comp, false);
                    }
            comp.AbilityData.AllPowers = null;
            comp.UpdateAbilities();
            if (data is MagicData md) md.EditorSkillsConfigured = true;
            if (data is MightData wd) wd.EditorSkillsConfigured = true;
            Reload();
            }
            catch(Exception exception)
            {
                rollback.Restore();
                TM_Log.Trace("GrimoireEditor","Skill edit rolled back: "+exception);
                error="TM_EditorSkillFailed";
                return false;
            }
            if(!Learned)GrimoireSustainedEffects.Forget(Pawn,family);
            return true;
        }
    }
}
