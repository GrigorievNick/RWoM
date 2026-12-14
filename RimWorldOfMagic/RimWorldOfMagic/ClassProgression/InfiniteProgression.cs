using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum InfiniteAttribute
    {
        MagicPower, Focus, Frugality, ManaRecovery, Concentration,
        CombatPower, Technique, Endurance, SecondWind, Fortitude,
        MagicArt, MartialArt, Coordination, Balance, Rhythm, Composure
    }

    public static class InfiniteProgression
    {
        private static readonly InfiniteAttribute[] all = (InfiniteAttribute[])Enum.GetValues(typeof(InfiniteAttribute));

        internal static bool Allowed(Vocation vocation, InfiniteAttribute attribute)
        {
            int index = (int)attribute;
            return index >= 0 && index < all.Length && vocation == (index < 5 ? Vocation.Mage : index < 10 ? Vocation.Warrior : Vocation.WarriorMage);
        }

        public static IEnumerable<InfiniteAttribute> Attributes(Vocation vocation) => all.Where(a => Allowed(vocation, a));

        public static double Bonus(InfiniteAttribute attribute, long points)
        {
            if (points <= 0) return 0;
            double p = points;
            if (attribute == InfiniteAttribute.MagicPower || attribute == InfiniteAttribute.CombatPower ||
                attribute == InfiniteAttribute.MagicArt || attribute == InfiniteAttribute.MartialArt)
                return .04 * Math.Log(1 + p / 5, 2);
            double limit = attribute switch {
                InfiniteAttribute.Focus or InfiniteAttribute.Frugality or InfiniteAttribute.Endurance => .20,
                InfiniteAttribute.ManaRecovery or InfiniteAttribute.SecondWind => .25,
                InfiniteAttribute.Concentration or InfiniteAttribute.Technique or InfiniteAttribute.Balance or InfiniteAttribute.Rhythm => .15,
                InfiniteAttribute.Fortitude or InfiniteAttribute.Coordination => .10,
                InfiniteAttribute.Composure => .08,
                _ => 0
            };
            return limit * p / (p + 40);
        }

        internal static bool Finished(DisciplineProgress path)
        {
            if (path == null) return false;
            if (path.ClassId == "rwom.shadow") return path.Stage >= InitiationStage.Adept && path.CompletedTrials.Contains("rwom.shadow.crossing");
            if (path.ClassId == "rwom.wanderer")
            {
                if (path.IsCorpseChild)
                    return path.Stage >= InitiationStage.Master && path.CompletedTrials.Contains("rwom.corpsechild.trained");
                return path.Stage >= InitiationStage.Master &&
                    path.CompletedTrials.Contains("rwom.wanderer.expedition") && !(path.Lessons?.Remaining > 0);
            }
            if (CustomClassProgression.IsCustomProfileId(path.ClassId))
            {
                var customProfile = CustomClassProgression.Profile(path.ClassId);
                return path.Stage == InitiationStage.Ascended && (customProfile == null || customProfile.domain == path.Domain);
            }
            return path.Stage == InitiationStage.Ascended && path.ClassId?.StartsWith("rwom.", StringComparison.Ordinal) == true &&
                DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Any(profile => profile.profileId == path.ClassId && profile.domain == path.Domain);
        }

        private static bool SecondaryMasterComplete(DisciplineProgress path)
        {
            if (path == null || path.Stage < InitiationStage.Master) return false;
            if (CustomClassProgression.IsCustomProfileId(path.ClassId))
            {
                var cp = CustomClassProgression.Profile(path.ClassId);
                return cp == null || cp.domain == path.Domain;
            }
            if (path.Domain == DisciplineDomain.Might && (path.ClassId == JobDriver_GladiatorInitiation.ClassId
                || path.ClassId == SniperFoundation.Id || path.ClassId == BladeCareer.Id
                || path.ClassId == RangerCareer.Id || AdditionalMartialRegistry.ForId(path.ClassId) != null))
                return true;
            return path.ClassId?.StartsWith("rwom.", StringComparison.Ordinal) == true &&
                DefDatabase<ClassDisciplineDef>.AllDefsListForReading.Any(profile => profile.profileId == path.ClassId && profile.domain == path.Domain);
        }

        internal static bool Eligible(Pawn pawn, ClassProgressionState career)
        {
            var complete = Vocation.None;
            bool anyAscended = career.HasAscendedDiscipline;
            foreach (var path in career.Disciplines)
                if (Finished(path) || (anyAscended && SecondaryMasterComplete(path))) complete |= (Vocation)path.Domain;
            if ((complete & career.Vocation) != career.Vocation) return false;
            if ((career.Vocation & Vocation.Mage) != 0) {
                var mage = pawn.GetCompAbilityUserMagic();
                if (mage?.ExistingMagicData == null || mage.MagicUserLevel < (mage.customClass?.maxMageLevel ?? 200)) return false;
            }
            if ((career.Vocation & Vocation.Warrior) != 0) {
                var warrior = pawn.GetCompAbilityUserMight();
                if (warrior?.ExistingMightData == null || warrior.MightUserLevel < (warrior.customClass?.maxFighterLevel ?? 200)) return false;
            }
            return true;
        }

        private static bool Active(Pawn pawn, ClassProgressionState state)
        {
            if (pawn.Dead || pawn.Destroyed || state.Disciplines.Count == 0) return false;
            var spirit = ClassIdentity.Component(pawn)?.SpiritRebirth;
            if (spirit != null && (spirit.DepletionPending || !(spirit.HasValidHost(pawn) || SpiritRebirthFormPolicy.IsEthereal(pawn)))) return false;
            var traits = pawn.story?.traits?.allTraits;
            if (traits == null) return false;
            foreach (var trait in traits) {
                if (!trait.Suppressed) continue;
                if (trait.def.defName == "TM_Vocation" + state.Vocation) return false;
                foreach (var path in state.Disciplines)
                    if (path?.ImportedTrait == trait.def.defName || path != null && ClassIdentity.Profile(path.ClassId)?.legacyTrait == trait.def) return false;
            }
            return true;
        }

        public static InfiniteProgressionState For(Pawn pawn) => Get(pawn, true);

        // UI queries must not commit an unlock locally in a multiplayer session.
        public static InfiniteProgressionState Inspect(Pawn pawn) => Get(pawn, false);

        private static InfiniteProgressionState Get(Pawn pawn, bool commit)
        {
            if (!ClassIdentity.TryGetState(pawn, out var career) || !Active(pawn, career) || !Eligible(pawn, career)) return null;
            var comp = ClassIdentity.Component(pawn);
            if (comp.Infinite != null) return comp.Infinite.Supported && (!commit || comp.Infinite.Vocation == career.Vocation) ? comp.Infinite : null;
            var record = new InfiniteProgressionState(career.Vocation);
            if (commit) comp.Infinite = record;
            return record;
        }

        public static bool Compatible(Pawn pawn) => ClassIdentity.TryGetState(pawn, out var state) &&
            ClassIdentity.Component(pawn)?.Infinite?.Vocation == state.Vocation;
        public static bool TrySpend(Pawn pawn, InfiniteAttribute attribute) => For(pawn)?.TrySpend(attribute) == true;
        public static double Bonus(Pawn pawn, InfiniteAttribute attribute)
        {
            var data = ClassIdentity.Component(pawn)?.Infinite;
            if (data == null || !data.Supported || data.Points(attribute) == 0 || !Compatible(pawn) ||
                !ClassIdentity.TryGetState(pawn, out var career) || !Active(pawn, career) || !Eligible(pawn,career)) return 0;
            return Bonus(attribute, data.Points(attribute));
        }

        public static double TryConsumeRhythm(Pawn pawn, DisciplineDomain side) =>
            For(pawn)?.ConsumeRhythm(side, Find.TickManager.TicksGame) ?? 0;

        private static bool Peaceful(Pawn owner)
        {
            Pawn body = SpiritRebirthState.TryGet(owner, out var soul) && soul.HasValidHost(owner) ? soul.Host : owner;
            if (body?.Spawned != true || body.Dead || body.Downed || body.Drafted || body.InMentalState ||
                body.Faction != Faction.OfPlayer || GenHostility.AnyHostileActiveThreatToPlayer(body.Map)) return false;
            var job = body.CurJob;
            return job?.verbToUse == null && job?.def != JobDefOf.ManTurret && !(body.stances?.curStance is Stance_Busy) &&
                !(body.jobs?.curDriver is TMJobDriver_CastAbilityVerb or TMJobDriver_CastAbilitySelf or JobDriver_SpellMasteryRitual or
                    JobDriver_ClassAscension or JobDriver_ClassInitiation or JobDriver_IceAttunement or JobDriver_SpiritRebirth or
                    JobDriver_SpiritRebirthRecovery or JobDriver_SpiritBolt or JobDriver_SpiritHostedMartial or JobDriver_AssistMagicCircle) &&
                ClassIdentity.Component(owner)?.SpiritRitual is not { Completed: false };
        }

        public static bool CanStartRespec(Pawn pawn) => Inspect(pawn) is { RespecDueTick: < 0 } data &&
            (data.AvailablePoints < data.Level || !Compatible(pawn) && ClassIdentity.Component(pawn)?.Infinite == data) && Peaceful(pawn);
        public static bool TryStartRespec(Pawn pawn) => CanStartRespec(pawn) &&
            ClassIdentity.Component(pawn).Infinite.StartRespec(Find.TickManager.TicksGame, ClassIdentity.Component(pawn).State.Vocation);
        public static bool CancelRespec(Pawn pawn) => ClassIdentity.Component(pawn)?.Infinite?.CancelRespec() == true;

        internal static void NotifyUnlock(Pawn pawn)
        {
            if (!ClassIdentity.TryGetState(pawn, out var career)) return;
            var existing = ClassIdentity.Component(pawn).Infinite;
            if (existing is { RespecDueTick: >= 0 } && existing.RespecDueTick <= Find.TickManager.TicksGame &&
                existing.RespecRole == career.Vocation && Active(pawn, career) && Eligible(pawn, career))
                existing.FinishRespec(Find.TickManager.TicksGame, Peaceful(pawn));
            if (existing?.Notified == true || pawn.Faction != Faction.OfPlayer) return;
            var record = For(pawn);
            if (record == null) return;
            record.Notified = true;
            Messages.Message("TM_InfiniteUnlocked".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent);
        }
    }
}
