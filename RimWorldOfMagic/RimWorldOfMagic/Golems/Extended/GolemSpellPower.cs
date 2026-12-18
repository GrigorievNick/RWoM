using System;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Spell power for golem spells (ghost golem heal, magic sphere bolts). Default 1; an add-on can replace Multiplier.
    public static class GolemSpellPower
    {
        public static Func<Pawn, float> Multiplier = p => 1f;

        public static float For(Pawn p)
        {
            try { return Multiplier?.Invoke(p) ?? 1f; }
            catch (Exception e) { GolemLog.ErrorOnce("hook-spell-power", "Golem spell power hook failed; using 1.", e); return 1f; }
        }
    }
}
