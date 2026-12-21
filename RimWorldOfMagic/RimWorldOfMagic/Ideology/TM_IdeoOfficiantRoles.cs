using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Ideology
{
    // Officiant roles that may lead RWoM ideology rituals. The Void seeker remains
    // the Transcendent officiant; Witch Hunters and Martial Creed have their own
    // roles so their required rituals can actually be performed.
    public static class TM_IdeoOfficiants
    {
        public static PreceptDef Witchfinder => DefDatabase<PreceptDef>.GetNamedSilentFail("TM_IdeoRole_Witchfinder");
        public static PreceptDef Drillmaster => DefDatabase<PreceptDef>.GetNamedSilentFail("TM_IdeoRole_Drillmaster");

        public static bool IsOfficiantRole(PreceptDef def)
            => def != null && (def == TorannMagicDefOf.TM_IdeoRole_VoidSeeker || def == Witchfinder || def == Drillmaster);

        public static PreceptDef RoleOf(Pawn p) => p?.Ideo?.GetRole(p)?.def;

        public static bool CanSeverMagic(Pawn p)
        {
            PreceptDef role = RoleOf(p);
            return role != null && (role == TorannMagicDefOf.TM_IdeoRole_VoidSeeker || role == Witchfinder);
        }
    }

    public class CompProperties_TMAllyAura : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;
        public float radius = 8f;
        public bool targetOnly = false;
        public bool includeCaster = true;
        public float severity = 1f;
        public float staminaRestoreFraction = 0f;
        public float manaRestoreFraction = 0f;

        public CompProperties_TMAllyAura()
        {
            compClass = typeof(CompAbilityEffect_TMAllyAura);
        }
    }

    // Grants a buff hediff to the target ally, or to every friendly humanlike in a
    // radius around the caster, optionally restoring a share of stamina/mana.
    public class CompAbilityEffect_TMAllyAura : CompAbilityEffect
    {
        public new CompProperties_TMAllyAura Props => (CompProperties_TMAllyAura)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent?.pawn;
            if (caster == null) return;
            foreach (Pawn p in AffectedPawns(caster, target))
                Bless(p);
        }

        internal IEnumerable<Pawn> AffectedPawns(Pawn caster, LocalTargetInfo target)
        {
            if (Props.targetOnly)
            {
                if (target.Pawn != null && IsAlly(caster, target.Pawn)) yield return target.Pawn;
                yield break;
            }
            if (caster.Map == null) yield break;
            IReadOnlyList<Pawn> pawns = caster.Map.mapPawns.AllPawnsSpawned;
            float radSq = Props.radius * Props.radius;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == caster && !Props.includeCaster) continue;
                if (!IsAlly(caster, p)) continue;
                if ((p.Position - caster.Position).LengthHorizontalSquared > radSq) continue;
                yield return p;
            }
        }

        private static bool IsAlly(Pawn caster, Pawn p)
            => p != null && !p.Dead && p.RaceProps?.Humanlike == true && p.health?.hediffSet != null &&
               (p == caster || (p.Faction != null && p.Faction == caster.Faction) || (!p.HostileTo(caster) && p.IsPrisonerOfColony == false && p.Faction != null && !p.Faction.HostileTo(caster.Faction)));

        private void Bless(Pawn p)
        {
            if (Props.hediffDef != null)
            {
                Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
                if (existing != null) existing.Severity = Mathf.Max(existing.Severity, Props.severity);
                else
                {
                    Hediff hd = HediffMaker.MakeHediff(Props.hediffDef, p);
                    hd.Severity = Props.severity;
                    p.health.AddHediff(hd);
                }
            }
            if (Props.staminaRestoreFraction > 0f)
            {
                var stamina = p.GetCompAbilityUserMight()?.Stamina;
                if (stamina != null) stamina.CurLevel = Mathf.Min(stamina.MaxLevel, stamina.CurLevel + stamina.MaxLevel * Props.staminaRestoreFraction);
            }
            if (Props.manaRestoreFraction > 0f)
            {
                var mana = p.GetCompAbilityUserMagic()?.Mana;
                if (mana != null) mana.CurLevel = Mathf.Min(mana.MaxLevel, mana.CurLevel + mana.MaxLevel * Props.manaRestoreFraction);
            }
            if (p.Spawned && p.Map != null)
                FleckMaker.ThrowMetaIcon(p.Position, p.Map, FleckDefOf.PsycastAreaEffect, 0.6f);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.targetOnly && (target.Pawn == null || !IsAlly(parent.pawn, target.Pawn)))
            {
                if (throwMessages)
                    Messages.Message("TM_IdeoAbility_TargetMustBeAlly".Translate(), parent.pawn, MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }
    }

    public class CompProperties_TMWitchBrand : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;
        public float manaBurnFraction = 0.5f;

        public CompProperties_TMWitchBrand()
        {
            compClass = typeof(CompAbilityEffect_TMWitchBrand);
        }
    }

    // Witchfinder brand: severs a caster from the mana weave for several hours.
    // Works with or without Aether Flow (see AetherTacticalCombatUtility.BlocksSpellCast).
    public class CompAbilityEffect_TMWitchBrand : CompAbilityEffect
    {
        public new CompProperties_TMWitchBrand Props => (CompProperties_TMWitchBrand)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn victim = target.Pawn;
            if (victim?.health?.hediffSet == null || Props.hediffDef == null) return;
            Hediff existing = victim.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
            if (existing != null) existing.Severity = 1f;
            else victim.health.AddHediff(HediffMaker.MakeHediff(Props.hediffDef, victim));

            var mana = victim.GetCompAbilityUserMagic()?.Mana;
            if (mana != null && Props.manaBurnFraction > 0f)
                mana.CurLevel = Mathf.Max(0f, mana.CurLevel - mana.MaxLevel * Props.manaBurnFraction);
            if (victim.stances?.curStance is Stance_Warmup)
                victim.stances.CancelBusyStanceSoft();
            if (victim.Spawned && victim.Map != null)
                MoteMaker.ThrowText(victim.DrawPos + new Vector3(0f, 0f, 0.5f), victim.Map, "TM_WitchfinderBrand_Mote".Translate(), new Color(0.85f, 0.75f, 0.45f), 2.6f);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn victim = target.Pawn;
            if (victim == null || !(TM_Calc.IsMagicUser(victim) || victim.GetCompAbilityUserMagic()?.Mana != null))
            {
                if (throwMessages)
                    Messages.Message("TM_WitchfinderBrand_TargetMustBeMage".Translate(), parent.pawn, MessageTypeDefOf.RejectInput, historical: false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }
    }

    public static class TM_WitchBrand
    {
        public static bool IsBranded(Pawn p)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("TM_WitchfinderBrandHD");
            return def != null && p?.health?.hediffSet != null && p.health.hediffSet.HasHediff(def);
        }
    }
}
