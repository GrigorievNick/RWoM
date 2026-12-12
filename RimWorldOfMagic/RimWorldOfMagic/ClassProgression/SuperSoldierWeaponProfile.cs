using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic
{
    // Vanilla caches ranged weapon accuracy, cooldown and damage multiplier in
    // StatWorker.immutableStatCache (since GetStatValue defaults to cacheStaleAfterTicks = -1).
    // Keep stat.immutable = true globally so all ordinary weapons in RimWorld retain O(1)
    // immutable caching; this prefix evicts individual weapons via ClearCacheForThing
    // only when a SuperSoldier equips, drops, or changes rank/category.
    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValue),new Type[]{typeof(Thing),typeof(bool),typeof(int)})]
    internal static class SuperSoldierWeaponStatMutabilityPatch
    {
        private static void Prefix(Thing thing,StatDef ___stat)
        {
            if(ClassProgression.SuperSoldierWeaponProfile.IsAffectedWeaponStat(___stat) && thing is ThingWithComps weapon)
                ClassProgression.SuperSoldierWeaponProfile.SyncWeaponStatCache(weapon);
        }
    }
}

namespace TorannMagic.ClassProgression
{
    // Specialization modifies the real equipment, including in Classic. Legacy
    // proxies migrate back to their originals; never share components or apply twice.
    internal static class SuperSoldierWeaponProfile
    {
        private sealed class VerbState
        {
            internal VerbProperties Baseline, Modified;
            internal string School;
            internal int Rank;
        }
        private sealed class WeaponStamp
        {
            internal System.WeakReference<Pawn> HolderRef;
            internal string School;
            internal int Rank;
        }
        private static readonly ConditionalWeakTable<Verb,VerbState> verbs=new();
        private static readonly ConditionalWeakTable<ThingWithComps,WeaponStamp> weaponStamps=new();

        internal static bool IsAffectedWeaponStat(StatDef stat)
            => stat!=null && (stat==StatDefOf.RangedWeapon_DamageMultiplier || stat==StatDefOf.RangedWeapon_Cooldown ||
               stat==StatDefOf.AccuracyTouch || stat==StatDefOf.AccuracyShort ||
               stat==StatDefOf.AccuracyMedium || stat==StatDefOf.AccuracyLong);

        internal static void SyncWeaponStatCache(ThingWithComps weapon)
        {
            if(weapon?.def==null || weapon.Destroyed) return;
            Pawn holder=weapon.ParentHolder is Pawn_EquipmentTracker eq && eq.Primary==weapon ? eq.pawn : null;
            if(holder==null)
            {
                if(weaponStamps.TryGetValue(weapon,out var oldStamp) && oldStamp.School!=null)
                {
                    oldStamp.HolderRef=null;oldStamp.School=null;oldStamp.Rank=0;
                    ClearWeaponStatCache(weapon);
                }
                return;
            }
            if(!MightHaveSuperSoldierSource(holder))
            {
                if(weaponStamps.TryGetValue(weapon,out var oldStamp) && oldStamp.School!=null)
                {
                    oldStamp.HolderRef=new System.WeakReference<Pawn>(holder);oldStamp.School=null;oldStamp.Rank=0;
                    ClearWeaponStatCache(weapon);
                }
                return;
            }
            bool active=TryGet(weapon,out string school,out int rank);
            if(!active){school=null;rank=0;}
            var stamp=weaponStamps.GetOrCreateValue(weapon);
            Pawn prevHolder=null;
            stamp.HolderRef?.TryGetTarget(out prevHolder);
            if(!ReferenceEquals(prevHolder,holder) || stamp.School!=school || stamp.Rank!=rank)
            {
                stamp.HolderRef=new System.WeakReference<Pawn>(holder);stamp.School=school;stamp.Rank=rank;
                ClearWeaponStatCache(weapon);
            }
        }

        private static bool MightHaveSuperSoldierSource(Pawn body)
        {
            if(body==null) return false;
            if(body.story?.traits?.HasTrait(TorannMagicDefOf.TM_SuperSoldier)==true) return true;
            if(ClassProgressionFeature.Enabled && ClassIdentity.Component(body)!=null) return true;
            if(SpiritSkillProjection.Source(body)!=null) return true;
            var might=body.GetCompAbilityUserMight();
            return might?.customClass!=null;
        }

        private static void ClearWeaponStatCache(ThingWithComps weapon)
        {
            StatDefOf.RangedWeapon_DamageMultiplier?.Worker?.ClearCacheForThing(weapon);
            StatDefOf.RangedWeapon_Cooldown?.Worker?.ClearCacheForThing(weapon);
            StatDefOf.AccuracyTouch?.Worker?.ClearCacheForThing(weapon);
            StatDefOf.AccuracyShort?.Worker?.ClearCacheForThing(weapon);
            StatDefOf.AccuracyMedium?.Worker?.ClearCacheForThing(weapon);
            StatDefOf.AccuracyLong?.Worker?.ClearCacheForThing(weapon);
        }

        internal static bool TryGet(ThingWithComps weapon,out string school,out int rank)
        {
            school=null;rank=0;
            if(weapon?.def==null || weapon.Destroyed || weapon.def.defName?.Contains("Spec_Base")==true ||
               Compatibility.NativeTechnoWeaponCopy.IsCopy(weapon) ||
               weapon.ParentHolder is not Pawn_EquipmentTracker tracker || tracker.Primary!=weapon || !SuperSoldierWeapons.IsRangedWeapon(weapon.def)) return false;
            var body=tracker.pawn;
            var owner=HasLegacySchool(body)?body:SuperSoldierMartialPath.Owner(body);
            var path=SuperSoldierMartialPath.Path(owner);
            school=SuperSoldierMartialPath.Existing(path)?.School;
            var comp=owner?.GetCompAbilityUserMight();
            if(comp==null) return false;
            // The owner can resolve to a soul or another pawn whose comp never
            // initialized might data; this runs inside vanilla gizmo/verb/stat
            // paths, so a stale mid-save state must degrade to "no profile".
            var data=comp.MightData;
            if(data==null) return false;
            if(path==null && HasLegacySchool(owner))
                school=data.MightPowersSS?.FirstOrDefault(p=>p?.learned==true &&
                    SuperSoldierMartialPath.Schools.Contains(p.abilityDef?.defName) && Matches(weapon.def,p.abilityDef.defName))?.abilityDef.defName;
            if(school==null || !Matches(weapon.def,school)) return false;
            string selectedSchool=school;
            var power=data.MightPowersSS?.FirstOrDefault(p=>p?.abilityDef?.defName==selectedSchool);
            if(power?.learned!=true) return false;
            var local=body.GetCompAbilityUserMight();
            if(owner!=body && local?.customClass!=null && TM_ClassUtility.ClassHasAbility((TMAbilityDef)power.abilityDef,null,local)) return false;
            rank=data.GetSkill_Power((TMAbilityDef)power.abilityDef)?.level??0;
            return true;
        }
        private static bool Matches(ThingDef weapon,string school) => SuperSoldierWeapons.Matches(weapon,school);
        internal static bool HasWeapon(Pawn body) => TryGet(body?.equipment?.Primary,out _,out _);
        private static bool HasLegacySchool(Pawn pawn) => pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_SuperSoldier)==true ||
            pawn?.GetCompAbilityUserMight()?.customClass?.classFighterAbilities?.Any(a=>a!=null && SuperSoldierMartialPath.Schools.Contains(a.defName))==true;
        internal static bool UsesOriginalEquipment(Pawn body)
        {
            if(HasLegacySchool(body)) return true;
            var owner=SuperSoldierMartialPath.Owner(body);
            // Equipment custody survives depletion. This selects migration only;
            // TryGet still requires an active source before applying any bonuses.
            if(owner==null && SpiritRebirthState.TryGetPossessingSpirit(body,out var retained)) owner=retained;
            if(SuperSoldierMartialPath.Path(owner)==null && !HasLegacySchool(owner)) return false;
            return owner==body || body?.GetCompAbilityUserMight()?.customClass==null;
        }
        internal static bool ReadyWeapon(Pawn body) => SuperSoldierWeapons.CategoryOverride(body?.equipment?.Primary?.def)!=SuperSoldierWeaponCategory.Disabled &&
            (HasWeapon(body) || (body?.GetCompAbilityUserMight()?.specWpnRegNum??-1)>=0);
        internal static float Factor(ThingWithComps weapon,StatDef stat)
        {
            if(stat!=StatDefOf.RangedWeapon_DamageMultiplier && stat!=StatDefOf.RangedWeapon_Cooldown &&
               stat!=StatDefOf.AccuracyTouch && stat!=StatDefOf.AccuracyShort && stat!=StatDefOf.AccuracyMedium && stat!=StatDefOf.AccuracyLong) return 1;
            if(!TryGet(weapon,out string school,out int rank)) return 1;
            return SuperSoldierWeapons.StatFactor(school,rank,stat);
        }
        internal static void Refresh(ThingWithComps weapon,Verb verb)
        {
            if(verb?.verbProps==null) return;
            bool active=TryGet(weapon,out string school,out int rank);
            if(!verbs.TryGetValue(verb,out var state))
            {
                if(!active) return;
                state=new VerbState{Baseline=verb.verbProps};verbs.Add(verb,state);
            }
            // Respect a later addon replacement of the instance properties.
            if(verb.verbProps!=state.Modified && verb.verbProps!=state.Baseline) state.Baseline=verb.verbProps;
            if(!active)
            {
                if(verb.verbProps==state.Modified) verb.verbProps=state.Baseline;
                verbs.Remove(verb);
                SyncWeaponStatCache(weapon);
                return;
            }
            SyncWeaponStatCache(weapon);
            if(verb.verbProps==state.Modified && state.School==school && state.Rank==rank) return;
            var properties=SuperSoldierWeapons.Enhance(state.Baseline,school,rank);
            state.Modified=properties;state.School=school;state.Rank=rank;verb.verbProps=properties;
        }
    }

    [HarmonyPatch(typeof(CompEquippable),nameof(CompEquippable.PrimaryVerb),MethodType.Getter)]
    internal static class SuperSoldierWeaponVerbPatch
    {
        private static void Postfix(CompEquippable __instance,Verb __result) => SuperSoldierWeaponProfile.Refresh(__instance.parent,__result);
    }
    [HarmonyPatch(typeof(CompEquippable),nameof(CompEquippable.AllVerbs),MethodType.Getter)]
    internal static class SuperSoldierWeaponAllVerbsPatch
    {
        private static void Postfix(CompEquippable __instance,List<Verb> __result)
        {
            if(__result==null) return;
            foreach(var verb in __result) SuperSoldierWeaponProfile.Refresh(__instance.parent,verb);
        }
    }
    [HarmonyPatch(typeof(Verb),nameof(Verb.TryStartCastOn),new Type[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo),typeof(bool),typeof(bool),typeof(bool),typeof(bool)})]
    internal static class SuperSoldierWeaponCastPatch
    {
        private static void Prefix(Verb __instance)
        {
            // Cached attack verbs may outlive a possession or equipment change.
            SuperSoldierWeaponProfile.Refresh(__instance.EquipmentSource,__instance);
        }
    }
    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValueUnfinalized))]
    internal static class SuperSoldierWeaponStatPatch
    {
        private static void Postfix(StatRequest req,StatDef ___stat,ref float __result)
        {
            if(SuperSoldierWeaponProfile.IsAffectedWeaponStat(___stat) && req.Thing is ThingWithComps weapon)
                __result*=SuperSoldierWeaponProfile.Factor(weapon,___stat);
        }
    }
    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetExplanationUnfinalized))]
    internal static class SuperSoldierWeaponStatExplanationPatch
    {
        private static void Postfix(StatRequest req,StatDef ___stat,ref string __result)
        {
            if(req.Thing is not ThingWithComps weapon) return;
            float factor=SuperSoldierWeaponProfile.Factor(weapon,___stat);
            if(Math.Abs(factor-1f)<0.0001f) return;
            if(!SuperSoldierWeaponProfile.TryGet(weapon,out string school,out _)) return;
            string label=DefDatabase<TMAbilityDef>.GetNamedSilentFail(school)?.LabelCap.ToString() ?? school;
            string line=label+": x"+factor.ToStringPercent();
            __result=string.IsNullOrEmpty(__result)?line:__result+"\n"+line;
        }
    }
}
