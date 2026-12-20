using System;
using System.Collections.Generic;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Logs each key once per game session
    public static class GolemLog
    {
        private const string Prefix = "[RWoM] Golems: ";
        private static readonly HashSet<string> seen = new HashSet<string>();

        public static void WarnOnce(string key, string text)
        {
            if (seen.Add(key)) Log.Warning(Prefix + text);
        }

        public static void ErrorOnce(string key, string text, Exception e)
        {
            if (seen.Add(key)) Log.Error(Prefix + text + (e != null ? "\n" + e : ""));
        }
    }
}
