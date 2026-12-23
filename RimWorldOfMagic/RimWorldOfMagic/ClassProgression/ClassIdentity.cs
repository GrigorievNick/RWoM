using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    // Metadata only at this stage; a profile does not grant a trait or any abilities.
    public sealed class ClassDisciplineDef : Def
    {
        public string profileId;
        public DisciplineDomain domain;
        public TraitDef legacyTrait;
        public string magicPowerList;
        public ThingDef foundationBook;
        public ThingDef adeptBook;
        public string adeptTrialId;
        public ThingDef masterBook;
        public string masterTrialId;
        public System.Collections.Generic.List<DisciplineSpell> spells = new System.Collections.Generic.List<DisciplineSpell>();
    }

    public sealed class DisciplineSpell
    {
        public TMAbilityDef ability;
        public InitiationStage stage;
    }

    public static class ClassIdentity
    {
        private sealed class CompLookupEntry
        {
            public int SeenCount = -1;
            public ThingComp First;
            public ThingComp Last;
            public CompClassProgression Comp;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, CompLookupEntry> PawnCompCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, CompLookupEntry>();

        [System.ThreadStatic] private static Pawn hotPawn;
        [System.ThreadStatic] private static int hotCount;
        [System.ThreadStatic] private static ThingComp hotFirst;
        [System.ThreadStatic] private static ThingComp hotLast;
        [System.ThreadStatic] private static CompClassProgression hotComp;

        private static System.Collections.Generic.Dictionary<string, ClassDisciplineDef> cachedProfilesById;
        private static int cachedProfileDbCount = -1;
        private static ClassDisciplineDef cachedFirstProfile;
        private static ClassDisciplineDef cachedLastProfile;

        // Native 1.7 GetComp<T> assumes a non-empty comp list. Stat/repair hooks
        // also see editor-created and partially initialized pawns, so scan safely.
        public static CompClassProgression Component(Pawn pawn)
        {
            return ClassProgressionFeature.Enabled ? StoredComponent(pawn) : null;
        }

        internal static CompClassProgression StoredComponent(Pawn pawn)
        {
            var comps = pawn?.AllComps;
            if (comps == null || comps.Count == 0) return null;
            int count = comps.Count;
            ThingComp first = comps[0];
            ThingComp last = comps[count - 1];

            // Single-slot thread-local hot cache avoids ConditionalWeakTable hash lookups during
            // back-to-back checks on the same pawn inside a single tick.
            if (ReferenceEquals(pawn, hotPawn) && count == hotCount
                && ReferenceEquals(first, hotFirst) && ReferenceEquals(last, hotLast)
                && (hotComp == null || hotComp.parent == pawn))
            {
                return hotComp;
            }

            var entry = PawnCompCache.GetOrCreateValue(pawn);
            if (entry.SeenCount == count && ReferenceEquals(entry.First, first) && ReferenceEquals(entry.Last, last)
                && (entry.Comp == null || entry.Comp.parent == pawn))
            {
                hotPawn = pawn; hotCount = count; hotFirst = first; hotLast = last; hotComp = entry.Comp;
                return entry.Comp;
            }

            CompClassProgression found = null;
            for (int i = 0; i < count; i++)
            {
                if (comps[i] is CompClassProgression progression)
                {
                    found = progression;
                    break;
                }
            }
            entry.SeenCount = count;
            entry.First = first;
            entry.Last = last;
            entry.Comp = found;
            hotPawn = pawn; hotCount = count; hotFirst = first; hotLast = last; hotComp = found;
            return found;
        }

        public static bool TryGetState(Pawn pawn, out ClassProgressionState state)
        {
            // Beta progression kill switch: even a pawn that somehow carries progression
            // state (edge cases around old feature-on saves) must resolve as classic
            // while the feature is disabled.
            if (!ClassProgressionFeature.Enabled) { state = null; return false; }
            // Mindless raised undead servants (non-Lich, non-Spirit-possessed) do not retain mortal class state.
            if (pawn?.health?.hediffSet != null
                && ((TorannMagicDefOf.TM_UndeadHD != null && pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadHD))
                    || (TorannMagicDefOf.TM_UndeadAnimalHD != null && pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadAnimalHD)))
                && (TorannMagicDefOf.TM_LichHD == null || !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_LichHD))
                && !SpiritRebirthState.TryGetPossessingSpirit(pawn, out _))
            {
                state = null;
                return false;
            }
            state = Component(pawn)?.State;
            return state != null && state.Version == ClassProgressionState.CurrentVersion
                && state.Vocation != Vocation.None && (state.Vocation & ~Vocation.WarriorMage) == 0;
        }

        public static bool TryGetRole(Pawn pawn, Vocation role, out bool enabled)
        {
            enabled = false;
            if (!TryGetState(pawn, out var state)) return false;
            enabled = (state.Vocation & role) == role;
            return true;
        }

        public static bool IsPriest(Pawn pawn)
        {
            if (TryGetState(pawn, out var state)) return (state.Vocation & Vocation.Mage) != 0 && state.Find("rwom.priest")?.Domain == DisciplineDomain.Magic;
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Priest) == true;
        }

        public static bool IsChaosMage(Pawn pawn)
            => TryGetState(pawn, out var state) ? state.Find("rwom.chaos")?.Domain == DisciplineDomain.Magic
                : pawn?.story?.traits?.HasTrait(TorannMagicDefOf.ChaosMage) == true;

        internal static bool HasShadowWritingDiscipline(Pawn pawn, DisciplineDomain domain)
        {
            if (!TryGetState(pawn, out var state)) return false;
            return domain switch
            {
                DisciplineDomain.Magic => (state.Vocation & Vocation.Mage) != 0
                    && state.Find("rwom.shadow")?.Domain == DisciplineDomain.Magic,
                DisciplineDomain.Might => (state.Vocation & Vocation.Warrior) != 0
                    && state.Find(ShadowWalkerMartialPath.ClassId)?.Domain == DisciplineDomain.Might,
                _ => false
            };
        }

        public static bool IsFireMage(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.fire");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.InnerFire) == true;
        }

        public static bool IsIceMage(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.ice");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.HeartOfFrost) == true;
        }

        public static bool IsLightningMage(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.lightning");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.StormBorn) == true;
        }

        public static bool IsArcanist(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.arcanist");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Arcanist) == true;
        }

        public static bool IsPaladin(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.paladin");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Paladin) == true;
        }

        public static bool IsSummoner(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.summoner");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Summoner) == true;
        }

        public static bool IsDruid(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.druid");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Druid) == true;
        }

        public static bool IsTechnomancer(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.technomancer");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Technomancer) == true;
        }

        public static bool IsGeomancer(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.geomancer");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Geomancer) == true;
        }

        public static bool IsBloodMage(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.bloodmage");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.BloodMage) == true;
        }

        public static bool IsEnchanter(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.enchanter");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Enchanter) == true;
        }

        public static bool IsChronomancer(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.chronomancer");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Chronomancer) == true;
        }

        public static bool IsBrightmage(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.brightmage");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Brightmage) == true;
        }

        public static bool IsGolemancer(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.golemancer");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Golemancer) == true;
        }

        public static bool IsEmpath(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.empath");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Empath) == true;
        }

        public static bool IsShaman(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.shaman");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Shaman) == true;
        }

        public static bool IsBard(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.bard");
                return (state.Vocation & Vocation.Mage) != 0 && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.TM_Bard) == true;
        }

        public static bool IsNecromancer(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.necromancer");
                return (state.Vocation & Vocation.Mage) != 0
                    && path?.Domain == DisciplineDomain.Magic
                    && path.Stage >= InitiationStage.Foundation && path.Stage <= InitiationStage.Ascended;
            }
            if (pawn?.story?.traits?.allTraits.Any(t => t.def == TorannMagicDefOf.Necromancer
                || t.def == TorannMagicDefOf.Lich) == true) return true;
            var comps = pawn?.AllComps;
            return comps != null && comps.Any(c =>
                (c is CompAbilityUserMagic magic && magic.customClass?.isNecromancer == true)
                || (c is CompAbilityUserMight might && might.customClass?.isNecromancer == true));
        }

        // Preserve callers that historically matched only the base trait, not
        // Lich or addon necromancers. New transformation handling is separate.
        public static bool IsBaseNecromancer(Pawn pawn)
            => TryGetState(pawn, out _) ? IsNecromancer(pawn) && !IsLich(pawn)
                : pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Necromancer) == true;

        public static bool IsLich(Pawn pawn)
        {
            if (TryGetState(pawn, out var state))
            {
                var path = state.Find("rwom.necromancer");
                return IsNecromancer(pawn) && path.Stage == InitiationStage.Ascended && path.LichFormActive;
            }
            return pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Lich) == true;
        }

        public static bool MatchesRequiredScrollTrait(Pawn pawn, TraitDef requiredTrait)
        {
            if (pawn == null || requiredTrait == null) return false;
            if (pawn.story?.traits?.HasTrait(requiredTrait) == true) return true;
            if (!TryGetState(pawn, out var state)) return false;

            if (requiredTrait == TorannMagicDefOf.Lich || requiredTrait.defName == "Lich")
                return IsLich(pawn);
            if (requiredTrait == TorannMagicDefOf.Necromancer || requiredTrait.defName == "Necromancer")
                return IsNecromancer(pawn);

            bool hasMagicRole = (state.Vocation & Vocation.Mage) != 0;
            bool hasMightRole = (state.Vocation & Vocation.Warrior) != 0;
            foreach (var path in state.Disciplines)
            {
                if (path == null || path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended)
                    continue;

                if (path.Domain == DisciplineDomain.Magic && hasMagicRole)
                {
                    var profile = Profile(path.ClassId);
                    if (profile?.legacyTrait != null && (profile.legacyTrait == requiredTrait || profile.legacyTrait.defName == requiredTrait.defName))
                        return true;
                }
                else if (path.Domain == DisciplineDomain.Might && hasMightRole)
                {
                    var profile = Profile(path.ClassId);
                    if (profile?.legacyTrait != null && (profile.legacyTrait == requiredTrait || profile.legacyTrait.defName == requiredTrait.defName))
                        return true;

                    string expectedTraitName = path.ClassId switch
                    {
                        "rwom.apothecary" => "TM_Apothecary",
                        "rwom.gladiator" => "Gladiator",
                        "rwom.sniper" => "TM_Sniper",
                        "rwom.bladedancer" => "Bladedancer",
                        "rwom.ranger" => "Ranger",
                        "rwom.commander" => "TM_Commander",
                        "rwom.supersoldier" => "TM_SuperSoldier",
                        "rwom.monk" => "TM_Monk",
                        "rwom.psionic" => "TM_Psionic",
                        "rwom.deathknight" => "DeathKnight",
                        "rwom.faceless" => "Faceless",
                        "rwom.shadowwalker" => "TM_TheShadow",
                        "rwom.wanderer" => "TM_Wayfarer",
                        _ => null
                    };
                    if (expectedTraitName != null && requiredTrait.defName == expectedTraitName)
                        return true;
                }
            }
            return false;
        }

        // New-model identity is explicit and never inferred from pawn gender.
        public static bool TryGetDemonBranch(Pawn pawn, out bool warlock)
        {
            warlock = false;
            if (!TryGetState(pawn, out var state) || (state.Vocation & Vocation.Mage) == 0) return false;
            var w = state.Find("rwom.warlock");
            var s = state.Find("rwom.succubus");
            if (w != null && s != null) return false;
            var path = w ?? s;
            if (path?.Domain != DisciplineDomain.Magic || path.Stage < InitiationStage.Foundation || path.Stage > InitiationStage.Ascended) return false;
            warlock = path.ClassId == "rwom.warlock";
            return true;
        }

        public static bool DemonEffect(Pawn pawn, bool warlock, bool legacyPredicate)
            => TryGetDemonBranch(pawn, out bool selected) ? selected == warlock : legacyPredicate;

        public static bool IsWarlock(Pawn pawn)
            => DemonEffect(pawn, true, pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Warlock) == true);

        public static bool IsSuccubus(Pawn pawn)
            => DemonEffect(pawn, false, pawn?.story?.traits?.HasTrait(TorannMagicDefOf.Succubus) == true);

        public static ClassDisciplineDef Profile(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var defs = DefDatabase<ClassDisciplineDef>.AllDefsListForReading;
            int count = defs.Count;
            ClassDisciplineDef first = count > 0 ? defs[0] : null;
            ClassDisciplineDef last = count > 0 ? defs[count - 1] : null;
            if (cachedProfilesById == null || count != cachedProfileDbCount
                || !ReferenceEquals(first, cachedFirstProfile) || !ReferenceEquals(last, cachedLastProfile))
            {
                var map = new System.Collections.Generic.Dictionary<string, ClassDisciplineDef>(count > 0 ? count : 32, System.StringComparer.Ordinal);
                for (int i = 0; i < count; i++)
                {
                    var d = defs[i];
                    if (d != null && !string.IsNullOrEmpty(d.profileId) && !map.ContainsKey(d.profileId))
                        map[d.profileId] = d;
                }
                cachedProfilesById = map;
                cachedProfileDbCount = count;
                cachedFirstProfile = first;
                cachedLastProfile = last;
            }
            return cachedProfilesById.TryGetValue(id, out var found) ? found : CustomClassProgression.Profile(id);
        }

        public static string DisciplineLabel(string id)
        {
            var profile = Profile(id);
            // Reuse the translated original class name, not its trait membership.
            return profile?.legacyTrait?.degreeDatas?.FirstOrDefault()?.label ?? profile?.label ?? id ?? "?";
        }

        public static string Summary(ClassProgressionState state)
        {
            string vocation = ("TM_ProgressionVocation_" + state.Vocation).Translate();
            var names = state.Disciplines.Where(p => p != null).Select(DisplayLabel);
            return state.Disciplines.Count == 0 ? vocation : vocation + " — " + string.Join(" / ", names);
        }

        public static string Stages(ClassProgressionState state)
            => string.Join("\n", state.Disciplines.Where(p => p != null).Select(p =>
                DisplayLabel(p) + ": " + ("TM_ProgressionStage_" + p.Stage).Translate()));

        internal static string SummaryWithStages(ClassProgressionState state)
            => state.Disciplines.Count == 0 ? Summary(state) : string.Join(" / ",
                state.Disciplines.Where(p => p != null).Select(p => DisplayLabel(p)
                    + " (" + ("TM_ProgressionStage_" + p.Stage).Translate() + ")"));

        internal static string DisplayLabel(DisciplineProgress path)
            => path.IsCorpseChild ? "TM_CorpseChild".Translate().ToString()
            : path.ClassId == "rwom.necromancer" && path.Domain == DisciplineDomain.Magic
                && path.Stage == InitiationStage.Ascended && path.LichFormActive
                ? DisciplineTraitEffects.SafeDegreeData(TorannMagicDefOf.Lich)?.label ?? DisciplineLabel(path.ClassId)
                : DisciplineLabel(path.ClassId);
    }
}
