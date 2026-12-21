using System;
using System.Collections.Generic;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Lists the resting golem's runes and tattoos on its workstation's info panel; on error RoM's text is kept
    public static class GolemInspect
    {
        public static string AppendRunes(Building_TMGolemBase station, string text)
        {
            try
            {
                var hediffs = station?.GolemPawn?.health?.hediffSet?.hediffs;
                if (hediffs == null) return text;
                var runes = new List<string>();
                var tattoos = new List<string>();
                foreach (Hediff h in hediffs)
                {
                    if (h?.def == null) continue;
                    string entry = h.LabelCap + (h.Part != null ? " (" + h.Part.Label + ")" : "");
                    if (h.def == TorannMagicDefOf.TM_ArcaneTatooPartHD)
                        tattoos.Add(entry);
                    else if (GolemRuneUtil.RuneDefs.Contains(h.def))
                        runes.Add(entry);
                }
                if (runes.Count == 0 && tattoos.Count == 0) return text;
                var lines = new List<string>();
                if (!text.NullOrEmpty()) lines.Add(text.TrimEnd());
                if (runes.Count > 0) lines.Add("TM_GolemInspectRunes".Translate(string.Join(", ", runes)));
                if (tattoos.Count > 0) lines.Add("TM_GolemInspectTattoos".Translate(string.Join(", ", tattoos)));
                return string.Join("\n", lines);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-inspect", "Listing golem runes on the workstation failed; RoM's normal info is shown.", e);
                return text;
            }
        }
    }
}
