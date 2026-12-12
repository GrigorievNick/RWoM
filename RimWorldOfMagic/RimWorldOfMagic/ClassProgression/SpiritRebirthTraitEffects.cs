using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class SpiritRebirthTraitEffects
    {
        internal static TraitDef HostEnchantment(Pawn body)
        {
            var source = TorannMagicDefOf.TM_Possessed;
            if (source == null || body?.story?.traits == null || DisciplineTraitEffects.HasNativeSource(body,source)) return null;
            return SpiritRebirthState.TryGetPossessingSpirit(body,out _) ? source : null;
        }

        internal static float FreeSpiritOffset(Pawn soul, StatDef stat)
        {
            var source = TorannMagicDefOf.TM_Possessor;
            if (source == null || stat == null || !SpiritRebirthFormPolicy.IsEthereal(soul)
                || DisciplineTraitEffects.HasNativeSource(soul,source)) return 0f;
            return DisciplineTraitEffects.SafeDegreeData(source)?.statOffsets?.FirstOrDefault(x=>x.stat==stat)?.value ?? 0f;
        }
    }
}
