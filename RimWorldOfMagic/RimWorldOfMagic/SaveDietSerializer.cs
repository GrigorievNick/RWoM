using System.Collections.Generic;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Sparse Scribe serializer for built-in MagicData and MightData power &amp; skill lists ("Save Diet").
    /// Unowned class power lists and zero-level skill trees are omitted on disk during Saving (without mutating
    /// live in-memory lists) and transparently reconstructed on load via lazy property getters and RestoreMissingRecords().
    /// Remains 100% backward-compatible with legacy full-dump .rws saves.
    /// </summary>
    public static class SaveDietSerializer
    {
        public static bool Enabled = true;

        private static bool IsNonDefaultPower(MagicPower p)
        {
            if (p == null) return false;
            return p.learned || p.level > 0 || p.autocast || p.ticksUntilNextCast > 0;
        }

        private static bool IsNonDefaultPower(MightPower p)
        {
            if (p == null) return false;
            return p.learned || p.level > 0 || p.autocast || p.ticksUntilNextCast > 0;
        }

        public static void LookBuiltinPowers(ref List<MagicPower> list, string label)
        {
            if (Enabled && Scribe.mode == LoadSaveMode.Saving)
            {
                bool anyModified = false;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (IsNonDefaultPower(list[i]))
                        {
                            anyModified = true;
                            break;
                        }
                    }
                }
                if (!anyModified)
                {
                    List<MagicPower> omitted = null;
                    Scribe_Collections.Look(ref omitted, label, LookMode.Deep);
                    return;
                }
            }
            Scribe_Collections.Look(ref list, label, LookMode.Deep);
        }

        public static void LookBuiltinPowers(ref List<MightPower> list, string label)
        {
            if (Enabled && Scribe.mode == LoadSaveMode.Saving)
            {
                bool anyModified = false;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (IsNonDefaultPower(list[i]))
                        {
                            anyModified = true;
                            break;
                        }
                    }
                }
                if (!anyModified)
                {
                    List<MightPower> omitted = null;
                    Scribe_Collections.Look(ref omitted, label, LookMode.Deep);
                    return;
                }
            }
            Scribe_Collections.Look(ref list, label, LookMode.Deep);
        }

        public static void LookBuiltinSkills(ref List<MagicPowerSkill> list, string label)
        {
            if (Enabled && Scribe.mode == LoadSaveMode.Saving)
            {
                List<MagicPowerSkill> sparse = null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        MagicPowerSkill s = list[i];
                        if (s != null && s.level != 0)
                        {
                            (sparse ??= new List<MagicPowerSkill>()).Add(s);
                        }
                    }
                }
                Scribe_Collections.Look(ref sparse, label, LookMode.Deep);
                return;
            }
            Scribe_Collections.Look(ref list, label, LookMode.Deep);
        }

        public static void LookBuiltinSkills(ref List<MightPowerSkill> list, string label)
        {
            if (Enabled && Scribe.mode == LoadSaveMode.Saving)
            {
                List<MightPowerSkill> sparse = null;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        MightPowerSkill s = list[i];
                        if (s != null && s.level != 0)
                        {
                            (sparse ??= new List<MightPowerSkill>()).Add(s);
                        }
                    }
                }
                Scribe_Collections.Look(ref sparse, label, LookMode.Deep);
                return;
            }
            Scribe_Collections.Look(ref list, label, LookMode.Deep);
        }
    }
}
