using RimWorld;
using Verse;
using System.Collections.Generic;

namespace TorannMagic.Ideology
{
    public class TM_RitualRoleVoidseeker : RitualRole
    {
        public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
        {
            reason = null;
            if (p == null || p.Faction == null || p.RaceProps == null || p.Ideo == null)
            {
                return false;
            }
            if (!p.Faction.IsPlayerSafe())
            {
                if (!skipReason)
                {
                    reason = "MessageRitualRoleMustBeColonist".Translate(base.Label);
                }
                return false;
            }
            if (!p.RaceProps.Humanlike)
            {
                if (!skipReason)
                {
                    reason = "MessageRitualRoleMustBeHumanlike".Translate(base.LabelCap);
                }
                return false;
            }
            if (TM_Calc.IsUndeadNotVamp(p))
            {
                if (!skipReason)
                {
                    reason = "TM_MessageRitualRoleCannotBeUndead".Translate(base.LabelCap);
                }
                return false;
            }
            if(!p.IsFreeNonSlaveColonist)
            {
                if (!skipReason)
                {
                    reason = "Cannot be a slave";
                }
                return false;
            }
            PreceptDef role = p.Ideo.GetRole(p)?.def;
            if (role == null || !RoleAllowed(role))
            {
                if (!skipReason)
                {
                    reason = allowedRoles.NullOrEmpty()
                        ? "TM_MessageRitualRoleMustBeVoidseeker".Translate(p.LabelShort)
                        : "TM_MessageRitualRoleMustBeOfficiant".Translate(p.LabelShort, AllowedRoleLabels());
                }
                return false;
            }
            return true;
        }

        // Optional XML list of officiant role precepts. Empty keeps the classic
        // Void seeker-only behaviour.
        public List<PreceptDef> allowedRoles;

        private bool RoleAllowed(PreceptDef role)
        {
            if (allowedRoles.NullOrEmpty()) return role == TorannMagicDefOf.TM_IdeoRole_VoidSeeker;
            return allowedRoles.Contains(role);
        }

        private string AllowedRoleLabels()
        {
            var labels = new List<string>();
            foreach (PreceptDef d in allowedRoles)
                if (d != null) labels.Add(d.LabelCap);
            return string.Join(" / ", labels);
        }

        public override bool AppliesToRole(Precept_Role role, out string reason, Precept_Ritual ritual = null, Pawn p = null, bool skipReason = false)
        {
            reason = null;
            return false;
        }
    }
}
