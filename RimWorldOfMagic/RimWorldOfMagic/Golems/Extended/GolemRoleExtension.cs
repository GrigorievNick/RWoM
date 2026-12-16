using Verse;

namespace TorannMagic.Golems.Extended
{
    // Marks a golem's role, on its race ThingDef or its PawnKindDef.
    // support: the golem never joins the golemancer's fight stances (e.g. healers, haulers).
    public class GolemRoleExtension : DefModExtension
    {
        public bool support = false;
    }
}
