using Verse;

namespace TorannMagic.Golems.Extended
{
    // Marks a golem's role, on its race ThingDef or its PawnKindDef.
    // support: the golem never joins the golemancer's fight stances (e.g. healers, haulers).
    // peaceful: the golem never attacks on its own, awake or dormant. It still fights back in melee and obeys attack orders.
    public class GolemRoleExtension : DefModExtension
    {
        public bool support = false;
        public bool peaceful = false;
    }
}
