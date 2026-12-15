using System;
using Verse;

namespace TorannMagic.Golems.Extended
{
    /// <summary>
    /// Stone golem parry extension. Every member has a neutral default; RoM's own parry works without it.
    /// </summary>
    public interface IGolemParryAdapter
    {
        float ParryChanceOffset(Pawn golem);
        float CounterChanceOffset(Pawn golem);
        /// <summary>Mote text for a parry, or null to keep RoM's own text.</summary>
        string ParryText(Pawn golem);
        /// <summary>Mote text for a counterattack, or null to keep RoM's own text.</summary>
        string CounterText(Pawn golem);
        void OnParried(Pawn golem, Pawn attacker);
        void OnCounter(Pawn golem, Pawn attacker);
    }

    /// <summary>
    /// Extension points other mods can set. Defaults keep RoM's own behaviour.
    /// Third-party adapters set these from RWoM Integrations; Content names no other mod.
    /// </summary>
    public static class GolemHooks
    {
        /// <summary>
        /// Multiplier for the spell power of the ghost golem's heal and the magic sphere's bolts. Default 1.
        /// An add-on (for example a brand that boosts golem spells) can replace it.
        /// </summary>
        public static Func<Pawn, float> SpellPowerMultiplier = p => 1f;

        /// <summary>Optional stone golem parry adapter. Null means RoM's own chances, texts and no battle log entry.</summary>
        public static IGolemParryAdapter Parry;

        public static float SpellPower(Pawn p)
        {
            try { return SpellPowerMultiplier?.Invoke(p) ?? 1f; }
            catch (Exception e) { GolemLog.ErrorOnce("hook-spell-power", "Golem spell power hook failed; using 1.", e); return 1f; }
        }

        public static float ParryChanceOffset(Pawn golem) => Call("parry-offset", () => Parry?.ParryChanceOffset(golem) ?? 0f, 0f);
        public static float CounterChanceOffset(Pawn golem) => Call("counter-offset", () => Parry?.CounterChanceOffset(golem) ?? 0f, 0f);
        public static string ParryText(Pawn golem, string fallback) => Call("parry-text", () => Parry?.ParryText(golem), null) ?? fallback;
        public static string CounterText(Pawn golem, string fallback) => Call("counter-text", () => Parry?.CounterText(golem), null) ?? fallback;
        public static void OnParried(Pawn golem, Pawn attacker) => Call("parry-log", () => { Parry?.OnParried(golem, attacker); return 0; }, 0);
        public static void OnCounter(Pawn golem, Pawn attacker) => Call("counter-log", () => { Parry?.OnCounter(golem, attacker); return 0; }, 0);

        private static T Call<T>(string key, Func<T> f, T fallback)
        {
            try { return f(); }
            catch (Exception e) { GolemLog.ErrorOnce("hook-" + key, "Golem parry adapter failed; using RoM's default.", e); return fallback; }
        }
    }
}
