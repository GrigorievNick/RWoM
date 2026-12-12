using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal enum EchoKind { None, Ember, Frost, Storm, Force, Remedy, Blade }

    internal static class FacelessImitation
    {
        internal const string StudyOrder = "TM_SpiritStudyFaceless", EchoOrder = "TM_SpiritCastFacelessEcho";
        internal static bool Handles(string job) => job == StudyOrder || job == EchoOrder;

        internal static bool ValidTarget(Pawn body, MightAbility ability, string job, Pawn target)
        {
            if (target == null || ability == null || body?.Spawned != true) return false;
            if (job == EchoOrder) return CanUseFrom(body,ability.Pawn,target,body.Position);
            return job == StudyOrder && target != body && target != ability.Pawn && target.Spawned &&
                target.Map == body.Map && !target.Dead && !target.Downed &&
                new Verb_Mimic {caster=body, Ability=ability, verbProps=ability.mightDef.MainVerb}
                    .CanHitTargetFrom(body.Position,target);
        }

        private static readonly HashSet<string> RecursiveOrPassiveIds = new HashSet<string>(System.StringComparer.Ordinal)
        {
            "TM_Disguise", "TM_Mimic", "TM_Transpose", "TM_Reversal", "TM_Possess", "TM_FacelessEcho"
        };

        internal static EchoKind Kind(TMAbilityDef source)
        {
            if (source == null || string.IsNullOrEmpty(source.defName)) return EchoKind.None;
            var id = source.defName;
            // Normalize numbered rank suffixes (_I, _II, _III).
            if (id.EndsWith("_III", System.StringComparison.Ordinal)) id = id.Substring(0, id.Length - 4);
            else if (id.EndsWith("_II", System.StringComparison.Ordinal)) id = id.Substring(0, id.Length - 3);
            else if (id.EndsWith("_I", System.StringComparison.Ordinal)) id = id.Substring(0, id.Length - 2);

            if (RecursiveOrPassiveIds.Contains(id)) return EchoKind.None;

            var explicitKind = id switch
            {
                "TM_Firebolt" or "TM_Fireclaw" or "TM_Fireball" or "TM_Firestorm" or "TM_IgniteBlood"
                    or "TM_LightLance" or "TM_Sunfire" or "TM_SpiritOfLight" or "TM_WarmFront" => EchoKind.Ember,
                "TM_Icebolt" or "TM_FrostRay" or "TM_Snowball" or "TM_Blizzard" or "TM_CoolFront" or "TM_Encase" => EchoKind.Frost,
                "TM_LightningBolt" or "TM_ChainLightning" or "TM_LightningCloud" or "TM_LightningStorm"
                    or "TM_AMP" or "TM_OrbitalStrike" or "TM_Sabotage" or "TM_ThunderStrike" or "TM_SpiritStorm" => EchoKind.Storm,
                "TM_ArcaneBolt" or "TM_MagicMissile" or "TM_PsionicBlast" or "TM_PommelStrike" or "TM_PsionicStorm"
                    or "TM_PsionicDash" or "TM_Grapple" or "TM_StoneSpike" or "TM_EarthenHammer" or "TM_Meteor"
                    or "TM_DeathBolt" or "TM_DeathMark" or "TM_FogOfTorment" or "TM_ShadowBolt" or "TM_Dominate"
                    or "TM_Scorn" or "TM_ShieldBash" or "TM_ValiantCharge" or "TM_Overwhelm" or "TM_HolyWrath"
                    or "TM_AccelerateTime" or "TM_PoisonFlask" or "TM_SuppressingFire" or "TM_Mk203_GL"
                    or "TM_BreachingCharge" or "TM_60mmMortar" or "TM_DisperseFallout" => EchoKind.Force,
                "TM_Heal" or "TM_FirstAid" or "TM_AdvancedHeal" or "TM_Purify" or "TM_CureDisease"
                    or "TM_Regeneration" or "TM_SoothingBalm" or "TM_Elixir" or "TM_TransferMana"
                    or "TM_ReverseTime" or "TM_FertileRain" or "TM_ClearSkies" or "TM_Soothe" => EchoKind.Remedy,
                "TM_Cleave" or "TM_SeismicSlash" or "TM_ArrowStorm" or "TM_Whirlwind" or "TM_BladeSpin"
                    or "TM_PhaseStrike" or "TM_Headshot" or "TM_DisablingShot" or "TM_AntiArmor" or "TM_ShadowSlayer"
                    or "TM_ShadowStrike" or "TM_GraveBlade" or "TM_TigerStrike" or "TM_DragonStrike"
                    or "TM_BloodForBlood" or "TM_BloodScythe" or "TM_Spite" => EchoKind.Blade,
                _ => EchoKind.None
            };
            if (explicitKind != EchoKind.None) return explicitKind;

            // Dynamic fallback for active targeted abilities from remaining built-in & custom/Kure classes
            var verb = source.MainVerb;
            if (verb == null || !verb.isPrimary || verb.targetParams == null) return EchoKind.None;
            if (!verb.targetParams.canTargetPawns && !verb.targetParams.canTargetLocations) return EchoKind.None;
            var dmg = verb.defaultProjectile?.projectile?.damageDef;
            if (dmg != null)
            {
                string dn = dmg.defName ?? string.Empty;
                if (dmg == DamageDefOf.Flame || dmg == DamageDefOf.Burn || dn.IndexOf("Fire", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return EchoKind.Ember;
                if (dmg == DamageDefOf.Frostbite || dn.IndexOf("Frost", System.StringComparison.OrdinalIgnoreCase) >= 0 || dn.IndexOf("Ice", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return EchoKind.Frost;
                if (dmg == DamageDefOf.EMP || dn.IndexOf("Lightning", System.StringComparison.OrdinalIgnoreCase) >= 0 || dn.IndexOf("Shock", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return EchoKind.Storm;
                if (dmg == DamageDefOf.Cut || dmg == DamageDefOf.Stab || dmg == DamageDefOf.Bullet || dn.IndexOf("Arrow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return EchoKind.Blade;
                if (!dmg.harmsHealth && (dn.IndexOf("Heal", System.StringComparison.OrdinalIgnoreCase) >= 0 || dn.IndexOf("Sooth", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    return EchoKind.Remedy;
                if (dmg.harmsHealth)
                    return EchoKind.Force;
            }
            return EchoKind.None;
        }
        private static void Include(List<TMAbilityDef> choices, CompAbilityUser owner, TMAbilityDef borrowed)
        {
            if (owner?.AbilityData?.Powers == null) return;
            foreach(var power in owner.AbilityData.Powers)
            {
                if (power?.Def is not TMAbilityDef def || def == borrowed) continue;
                var kind = Kind(def);
                if (kind != EchoKind.None && !choices.Any(x => Kind(x) == kind)) choices.Add(def);
            }
        }
        internal static bool Learn(Pawn pawn,Pawn model) => LearnFrom(pawn,pawn,model);

        internal static bool LearnFrom(Pawn pawn, Pawn owner, Pawn model)
        {
            var path = FacelessMartialPath.ActivePath(pawn,out var active);
            if (active != owner || owner == model) return false;
            var command = DefDatabase<TMAbilityDef>.GetNamedSilentFail(FacelessMartialPath.Echo);
            if (path == null || command == null || pawn == model || !pawn.Spawned || pawn.Dead || pawn.Downed ||
                model?.Spawned != true || model.Map != pawn.Map || model.Dead || model.Downed || model.RaceProps?.Humanlike != true) return false;
            var choices = new List<TMAbilityDef>();
            var magic = model.GetCompAbilityUserMagic();var might = model.GetCompAbilityUserMight();
            Include(choices, magic, magic?.mimicAbility);
            Include(choices, might, might?.mimicAbility);
            var previous = (path.MartialData as FacelessDisciplineData)?.Sample;
            if (previous != null) choices.RemoveAll(x => Kind(x) == Kind(previous));
            if (choices.Count == 0) return false;
            var selected = choices.RandomElement();
            TM_ClassState.AddRuntimeAbility(owner.GetCompAbilityUserMight(),command);
            FacelessMartialPath.Data(path).Sample = selected;
            FacelessMartialPath.Studied(path,Kind(selected));
            return true;
        }
        internal static bool CanUse(Pawn pawn, Pawn target, IntVec3 from) => CanUseFrom(pawn,pawn,target,from);

        internal static bool CanUseFrom(Pawn pawn, Pawn owner, Pawn target, IntVec3 from)
        {
            var path=FacelessMartialPath.ActivePath(pawn,out var active);
            if (active!=owner) return false;
            var kind=Kind((path?.MartialData as FacelessDisciplineData)?.Sample);
            if(kind==EchoKind.None || pawn?.Spawned!=true || pawn.Dead || pawn.Downed || target?.Spawned!=true || target.Dead ||
                target.Map!=pawn.Map || !from.InBounds(pawn.Map) || !target.Position.InHorDistOf(from,18) ||
                (from!=target.Position && !GenSight.LineOfSight(from,target.Position,pawn.Map))) return false;
            if(kind==EchoKind.Remedy) return target.Faction!=null && target.Faction==pawn.Faction && !target.IsPrisoner &&
                target.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h=>h.CanHealNaturally() && h.Severity>0);
            return !pawn.WorkTagIsDisabled(WorkTags.Violent) && !target.Downed && !target.IsPrisoner && target.HostileTo(pawn);
        }
        internal static bool Perform(Pawn pawn,Pawn target) => PerformFrom(pawn,pawn,target);

        internal static bool PerformFrom(Pawn pawn, Pawn owner, Pawn target)
        {
            if (!CanUseFrom(pawn,owner,target,pawn.Position)) return false;
            var path=FacelessMartialPath.Path(owner);
            var d=FacelessMartialPath.Data(path);
            var kind=Kind(d.Sample);
            int rank=owner.GetCompAbilityUserMight().MightData.MightPowerSkill_Mimic.FirstOrDefault(s=>s.label=="TM_Mimic_pwr")?.level??0;
            float factor=1f+.05f*Mathf.Clamp(rank,0,5)+(path.MartialAlternate ? .2f : 0f)+(d.Virtuoso ? .5f : 0f);
            float echoFactor = FiniteSkillEffects.Factor(owner, FacelessMartialPath.Echo, 0, .03f);
            if(kind==EchoKind.Remedy)
            {
                var injury=target.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>h.CanHealNaturally() && h.Severity>0)
                    .OrderByDescending(h=>h.Severity).First();
                injury.Heal(4f * factor * echoFactor);
            }
            else
            {
                var type=kind switch {
                    EchoKind.Ember=>DamageDefOf.Flame, EchoKind.Frost=>DamageDefOf.Frostbite,
                    EchoKind.Storm=>TMDamageDefOf.DamageDefOf.TM_Lightning,
                    EchoKind.Blade=>DamageDefOf.Cut, _=>DamageDefOf.Blunt };
                if (type==null) return false;
                if (target.TakeDamage(new DamageInfo(type,Mathf.RoundToInt(12f*factor) * echoFactor,instigator:pawn)).totalDamageDealt<=0) return true;
            }
            FacelessMartialPath.Performed(path);
            return true;
        }
    }

    public sealed class Verb_FacelessEcho : Verb_UseAbility
    {
        public override bool CanHitTargetFrom(IntVec3 root,LocalTargetInfo target) =>
            FacelessImitation.CanUseFrom(CasterPawn, Ability?.Pawn ?? CasterPawn, target.Pawn, root);
        protected override bool TryCastShot() => FacelessImitation.Perform(CasterPawn,currentTarget.Pawn);
    }
}
