using System.Collections.Generic;
using System.Linq;
using Verse;

namespace TorannMagic.ClassProgression
{
    internal static class ClassTomeLabels
    {
        private static readonly Dictionary<string, (string label, string description)> Originals =
            new Dictionary<string, (string label, string description)>();

        internal static void Apply()
        {
            if (!ClassProgressionFeature.Enabled)
            {
                Restore();
                return;
            }
            var profiles = DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                .Where(p => p.domain == DisciplineDomain.Magic).ToArray();
            Rename(profiles.Where(p => p.foundationBook != null).GroupBy(p => p.foundationBook),
                "TM_BeginnerTomeLabel", "TM_BeginnerTomeDescription");
            Rename(profiles.Where(p => p.adeptBook != null).GroupBy(p => p.adeptBook),
                "TM_AdeptTomeLabel", "TM_AdeptTomeDescription");
        }

        internal static void Restore()
        {
            if (Originals.Count == 0) return;
            foreach (var kv in Originals)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(kv.Key);
                if (def == null) continue;
                def.label = kv.Value.label;
                def.description = kv.Value.description;
                def.ClearCachedData();
            }
        }

        private static void Rename(IEnumerable<IGrouping<ThingDef, ClassDisciplineDef>> books,
            string labelKey, string descriptionKey)
        {
            foreach (var book in books)
            {
                if (!Originals.ContainsKey(book.Key.defName))
                    Originals[book.Key.defName] = (book.Key.label, book.Key.description);
                string schools = string.Join(" / ", book.Select(p => ClassIdentity.DisciplineLabel(p.profileId)).Distinct());
                book.Key.label = labelKey.Translate(schools);
                book.Key.description = descriptionKey.Translate(schools);
                book.Key.ClearCachedData();
            }
        }
    }
}
