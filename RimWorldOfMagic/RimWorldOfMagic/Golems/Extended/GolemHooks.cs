using System;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Stone golem parry extension for add-ons; RoM's own parry works without one
    public interface IGolemParryAdapter
    {
        float ParryChanceOffset(Pawn golem);
        float CounterChanceOffset(Pawn golem);
        // Mote text, or null to keep RoM's own text
        string ParryText(Pawn golem);
        string CounterText(Pawn golem);
        void OnParried(Pawn golem, Pawn attacker);
        void OnCounter(Pawn golem, Pawn attacker);
    }

    // Extension points other mods can set (RWoM Integrations sets them for third-party mods); defaults keep RoM's behaviour
    public static class GolemHooks
    {
        // Optional stone golem parry adapter; null means RoM's own chances and texts, no battle log entry
        public static IGolemParryAdapter Parry;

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
