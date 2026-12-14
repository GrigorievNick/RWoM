using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    // Shared solo Magic Circle attunement alternative to field trials. Keep the Ice name for saved jobs.
    // Supports BOTH traditional Silver (100) and discipline-thematic arcane catalysts. Books still own stage advancement.
    public static class IceAttunement
    {
        public const int RitualTicks = 2500;
        public const int OfferingCount = 100;
        private static readonly HashSet<Pawn> inFlight = new HashSet<Pawn>();

        public readonly struct CatalystSpec
        {
            public readonly string DefName;
            public readonly int Count;
            public CatalystSpec(string defName, int count)
            {
                DefName = defName;
                Count = count;
            }
        }

        public static CatalystSpec GetThematicCatalyst(string classId)
        {
            switch (classId)
            {
                case "rwom.geomancer":
                case "rwom.shaman":
                case "rwom.druid":
                    return new CatalystSpec("Jade", 15);
                case "rwom.paladin":
                case "rwom.brightmage":
                    return new CatalystSpec("Gold", 10);
                case "rwom.technomancer":
                case "rwom.golemancer":
                case "rwom.enchanter":
                    return new CatalystSpec("TM_Arcalleum", 12);
                case "rwom.empath":
                case "rwom.bard":
                    return new CatalystSpec("MedicineHerbal", 20);
                case "rwom.bloodmage":
                    return new CatalystSpec("TM_BloodVessel", 2);
                case "rwom.warlock":
                case "rwom.succubus":
                    return new CatalystSpec("TM_Demonhide", 15);
                default:
                    return new CatalystSpec("RawMagicyte", 40);
            }
        }

        public static int RequiredCountForOffering(string classId, Thing offering)
        {
            string dn = offering?.def?.defName;
            if (string.IsNullOrEmpty(dn)) return -1;
            if (dn == "Silver") return OfferingCount;
            CatalystSpec thematic = GetThematicCatalyst(classId);
            if (dn == thematic.DefName) return thematic.Count;
            if (classId == "rwom.bloodmage" && dn == "HemogenPack") return 4;
            if (dn == "RawMagicyte") return 40;
            return -1;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Job, string> BoundJobClasses
            = new System.Runtime.CompilerServices.ConditionalWeakTable<Job, string>();

        internal static void BindJobClass(Job job, string classId)
        {
            if (job == null || string.IsNullOrEmpty(classId)) return;
            BoundJobClasses.Remove(job);
            BoundJobClasses.Add(job, classId);
        }

        internal static string GetBoundJobClass(Job job)
            => job != null && BoundJobClasses.TryGetValue(job, out string id) ? id : null;

        private static bool IsAttunementDiscipline(string id)
            => id == "rwom.ice" || id == "rwom.lightning" || id == "rwom.arcanist" || id == "rwom.paladin"
            || id == "rwom.summoner" || id == "rwom.druid" || id == "rwom.bard" || id == "rwom.warlock"
            || id == "rwom.succubus" || id == "rwom.geomancer" || id == "rwom.technomancer" || id == "rwom.bloodmage"
            || id == "rwom.enchanter" || id == "rwom.chronomancer" || id == "rwom.brightmage" || id == "rwom.shaman"
            || id == "rwom.golemancer" || id == "rwom.empath" || id == WeatherMageProgression.Id;

        private static string PendingTrialForPath(DisciplineProgress path)
        {
            if (path == null || path.Domain != DisciplineDomain.Magic || !IsAttunementDiscipline(path.ClassId)) return null;
            string trial = path.Stage == InitiationStage.Foundation ? path.ClassId + ".foundation"
                : path.Stage == InitiationStage.Adept ? path.ClassId + ".mastery" : null;
            return trial != null && !path.CompletedTrials.Contains(trial) ? trial : null;
        }

        internal static List<string> CandidateClassIds(Pawn pawn)
        {
            var result = new List<string>();
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || !pawn.IsColonistPlayerControlled
                || !ClassIdentity.TryGetState(pawn, out var state) || (state.Vocation & Vocation.Mage) == 0
                || ClassInitiation.HasLegacyClass(pawn)) return result;

            if (state.ElementalPair && state.Find("rwom.ice") is DisciplineProgress icePath && PendingTrialForPath(icePath) != null)
                result.Add("rwom.ice");

            foreach (var path in state.Disciplines)
            {
                if (path == null || result.Contains(path.ClassId)) continue;
                if (PendingTrialForPath(path) != null)
                    result.Add(path.ClassId);
            }
            return result;
        }

        public static string CandidateClassId(Pawn pawn)
        {
            var pending = CandidateClassIds(pawn);
            if (pending.Count > 0) return pending[0];
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || !pawn.IsColonistPlayerControlled
                || !ClassIdentity.TryGetState(pawn, out var state) || (state.Vocation & Vocation.Mage) == 0
                || ClassInitiation.HasLegacyClass(pawn)) return null;
            if (state.ElementalPair && state.Find("rwom.ice")?.Domain == DisciplineDomain.Magic)
                return "rwom.ice";
            var any = state.Disciplines.FirstOrDefault(p => p?.Domain == DisciplineDomain.Magic && IsAttunementDiscipline(p.ClassId));
            return any?.ClassId;
        }

        public static string CandidateTrialId(Pawn pawn) => CandidateTrialId(pawn, null);

        internal static string CandidateTrialId(Pawn pawn, string specificClassId)
        {
            var classId = string.IsNullOrEmpty(specificClassId) ? CandidateClassId(pawn) : specificClassId;
            if (classId == null || !ClassIdentity.TryGetState(pawn, out var state)) return null;
            var path = state.Find(classId);
            return PendingTrialForPath(path);
        }

        public static bool CanBegin(Pawn pawn, Thing circle, Thing silver) => CanBegin(pawn, circle, silver, null);

        internal static bool CanBegin(Pawn pawn, Thing circle, Thing silver, string specificClassId)
        {
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || !pawn.IsColonistPlayerControlled
                || !ClassIdentity.TryGetState(pawn, out var state) || (state.Vocation & Vocation.Mage) == 0
                || ClassInitiation.HasLegacyClass(pawn)) return false;
            string classId = string.IsNullOrEmpty(specificClassId) ? CandidateClassId(pawn) : specificClassId;
            if (classId == null || CandidateTrialId(pawn, classId) == null || circle == null || circle.Destroyed || !circle.Spawned
                || circle.Map != pawn.Map || circle.def?.thingClass != typeof(Building_TMMagicCircle)
                || circle.Faction != pawn.Faction || circle.IsForbidden(pawn)
                || silver == null || silver.Destroyed || !silver.def.destroyable || silver.IsForbidden(pawn)) return false;
            int needed = RequiredCountForOffering(classId, silver);
            if (needed <= 0 || silver.stackCount < needed) return false;
            if (circle is Building_TMMagicCircle busy && (busy.IsActive || busy.IsPending || busy.MageList.Count > 0)) return false;
            return silver.Spawned ? silver.Map == pawn.Map : silver.ParentHolder == pawn.carryTracker;
        }

        public static Thing FindOffering(Pawn pawn, Thing circle) => FindOffering(pawn, circle, null);

        internal static Thing FindOffering(Pawn pawn, Thing circle, string specificClassId)
        {
            string classId = string.IsNullOrEmpty(specificClassId) ? CandidateClassId(pawn) : specificClassId;
            if (classId == null || CandidateTrialId(pawn, classId) == null || circle?.Map != pawn.Map) return null;
            var carried = pawn.carryTracker?.CarriedThing;
            if (CanBegin(pawn, circle, carried, classId)) return carried;

            CatalystSpec thematic = GetThematicCatalyst(classId);
            var candidateDefs = new List<string> { thematic.DefName, "RawMagicyte", "Silver" };
            if (classId == "rwom.bloodmage") candidateDefs.Insert(1, "HemogenPack");

            foreach (string defName in candidateDefs.Distinct())
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (def == null) continue;
                var found = pawn.Map.listerThings.ThingsOfDef(def)
                    .Where(t =>
                    {
                        int needed = RequiredCountForOffering(classId, t);
                        return needed > 0 && CanBegin(pawn, circle, t, classId) && pawn.CanReserve(t, 1, needed)
                            && pawn.CanReach(t, PathEndMode.Touch, Danger.Some);
                    })
                    .OrderBy(t => pawn.Position.DistanceToSquared(t.Position))
                    .FirstOrDefault();
                if (found != null) return found;
            }
            return null;
        }

        public static IEnumerable<FloatMenuOption> Options(Pawn pawn, Thing circle)
        {
            var classIds = CandidateClassIds(pawn);
            if (classIds.Count == 0) yield break;
            bool circleUnavailable = circle == null || !circle.Spawned || circle.Map != pawn.Map
                || (circle is Building_TMMagicCircle busy && (busy.IsActive || busy.IsPending || busy.MageList.Count > 0))
                || !pawn.CanReserve(circle) || !pawn.CanReach(circle, PathEndMode.InteractionCell, Danger.Some);
            var jobDef = DefDatabase<JobDef>.GetNamedSilentFail("TM_IceAttunement");

            foreach (string classId in classIds)
            {
                string keyPrefix = classId == WeatherMageProgression.Id ? "TM_ProgressionWeatherAttunement" : classId == "rwom.empath" ? "TM_ProgressionEmpathAttunement" : classId == "rwom.golemancer" ? "TM_ProgressionGolemancerAttunement" : classId == "rwom.shaman" ? "TM_ProgressionShamanAttunement" : classId == "rwom.brightmage" ? "TM_ProgressionBrightmageAttunement" : classId == "rwom.chronomancer" ? "TM_ProgressionChronomancerAttunement" : classId == "rwom.enchanter" ? "TM_ProgressionEnchanterAttunement" : classId == "rwom.bloodmage" ? "TM_ProgressionBloodMageAttunement" : classId == "rwom.technomancer" ? "TM_ProgressionTechnomancerAttunement" : classId == "rwom.geomancer" ? "TM_ProgressionGeomancerAttunement" : classId == "rwom.warlock" ? "TM_ProgressionWarlockAttunement" : classId == "rwom.succubus" ? "TM_ProgressionSuccubusAttunement" : classId == "rwom.druid" ? "TM_ProgressionDruidAttunement" : classId == "rwom.bard" ? "TM_ProgressionBardAttunement" : classId == "rwom.paladin" ? "TM_ProgressionPaladinAttunement" : classId == "rwom.summoner" ? "TM_ProgressionSummonerAttunement" : classId == "rwom.arcanist" ? "TM_ProgressionArcanistAttunement" : classId == "rwom.lightning"
                    ? "TM_ProgressionLightningAttunement" : "TM_ProgressionIceAttunement";
                string label = (keyPrefix + "Action").Translate();
                if (circleUnavailable)
                {
                    yield return new FloatMenuOption(label + " (" + "TM_ProgressionAscensionUnavailable".Translate() + ")", null);
                    continue;
                }
                var offering = FindOffering(pawn, circle, classId);
                if (offering == null)
                {
                    CatalystSpec cat = GetThematicCatalyst(classId);
                    string catLabel = DefDatabase<ThingDef>.GetNamedSilentFail(cat.DefName)?.LabelCap.ToString() ?? cat.DefName;
                    yield return new FloatMenuOption(label + " (" + (keyPrefix + "NeedsOffering").Translate() + $" / {cat.Count}x {catLabel})", null);
                    continue;
                }
                if (jobDef == null || !CanBegin(pawn, circle, offering, classId))
                {
                    yield return new FloatMenuOption(label + " (" + "TM_ProgressionAscensionUnavailable".Translate() + ")", null);
                    continue;
                }
                int neededCount = RequiredCountForOffering(classId, offering);
                string offeringInfo = $" ({neededCount}x {offering.def.LabelCap})";
                string capturedClassId = classId;
                yield return new FloatMenuOption(label + offeringInfo, () =>
                {
                    if (!CanBegin(pawn, circle, offering, capturedClassId)) return;
                    var job = JobMaker.MakeJob(jobDef, circle, offering);
                    job.count = RequiredCountForOffering(capturedClassId, offering);
                    BindJobClass(job, capturedClassId);
                    pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                });
            }
        }

        private static void RestoreUnpaidSilver(Pawn pawn, Thing payment, ThingOwner holder)
        {
            if (payment.Destroyed || payment.Spawned || payment.holdingOwner != null) return;
            // Avoid stack absorption, which would call the same failing Destroy callback.
            if (holder != null)
            {
                try { holder.TryAdd(payment, false); }
                catch { if (payment.holdingOwner != null || payment.Spawned) return; }
                if (payment.holdingOwner != null || payment.Spawned) return;
            }
            if (pawn.inventory == null) pawn.inventory = new Pawn_InventoryTracker(pawn);
            pawn.inventory.innerContainer.TryAdd(payment, false);
            if (payment.holdingOwner == null)
                throw new System.InvalidOperationException("Could not retain unpaid ice attunement silver.");
        }

        public static bool Complete(Pawn pawn, Thing circle, Thing silver) => Complete(pawn, circle, silver, null);

        internal static bool Complete(Pawn pawn, Thing circle, Thing silver, string specificClassId)
        {
            if (pawn == null || !inFlight.Add(pawn)) return false;
            try
            {
                string classId = string.IsNullOrEmpty(specificClassId) ? CandidateClassId(pawn) : specificClassId;
                if (!CanBegin(pawn, circle, silver, classId) || pawn.Position != circle.InteractionCell
                    || silver.ParentHolder != pawn.carryTracker || silver.Spawned) return false;
                int needed = RequiredCountForOffering(classId, silver);
                if (needed <= 0) return false;
                var path = ClassIdentity.Component(pawn).State.Find(classId);
                var trial = CandidateTrialId(pawn, classId);
                var holder = silver.holdingOwner;
                var payment = silver.SplitOff(needed);
                if (payment == null) return false;
                try { payment.Destroy(DestroyMode.Vanish); }
                catch
                {
                    if (!payment.Destroyed)
                    {
                        RestoreUnpaidSilver(pawn, payment, holder);
                        return false;
                    }
                }
                if (!payment.Destroyed)
                {
                    RestoreUnpaidSilver(pawn, payment, holder);
                    return false;
                }
                return path.RecordCompletedTrial(trial);
            }
            finally { inFlight.Remove(pawn); }
        }
    }
}
