using System;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Awake regain: nearby sources give back a share of an awake golem's basic upkeep (Need_GolemEnergy.NeedInterval).
    // Shares of all sources add up. Ability costs are never refunded.
    public static class GolemRegain
    {
        public const float MaxShare = 0.9f;

        // Every source is summed here.
        public static float ShareFor(Pawn golem)
        {
            try
            {
                if (golem == null || !golem.Spawned || golem.Faction == null || !golem.Faction.IsPlayer) return 0f;
                return Mathf.Clamp(CompCrabPylon.RegainShareFor(golem) + GolemRuneplate.RegainShareFor(golem), 0f, MaxShare);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-regain", "Golem energy regain failed; golems pay their normal upkeep.", e);
                return 0f;
            }
        }

        // Ambient Aether pays first; regain covers a share of what is left, so the two together never pay
        // the whole upkeep unless the Aether alone already does. Stacking is decided only here.
        public static float EnergyFor(Pawn golem, float upkeep, float siphoned)
        {
            float left = upkeep - siphoned;
            return left > 0f ? left * ShareFor(golem) : 0f;
        }
    }
}
