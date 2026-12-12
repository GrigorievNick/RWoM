using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic
{
    internal static class SpiritHostActivities
    {
        internal static Pawn Soul(Pawn body)
        {
            var link = Compatibility.TM_SpiritCommands.Possession(body);
            var soul = link?.SpiritPawn;
            if (soul == null || soul.Dead || body.Dead || body.Destroyed ||
                !ReferenceEquals(soul.ParentHolder, link)) return null;
            if (ClassIdentity.StoredComponent(soul)?.SpiritRebirth == null) return soul;
            return SpiritRebirthState.TryGetPossessingSpirit(body, out var owner) &&
                SpiritRebirthState.TryGet(owner, out var state) && !state.DepletionPending ? owner : null;
        }

        internal static Pawn GrimoireOwner(Pawn body)
        {
            var soul = Soul(body);
            return soul != null && (SpiritProgression.HasGrimoire(soul) ||
                soul.GetCompAbilityUserMagic()?.IsMagicUser == true ||
                soul.GetCompAbilityUserMight()?.IsMightUser == true) ? soul : null;
        }

        internal static void OpenGrimoire(Pawn body)
        {
            var soul = GrimoireOwner(body);
            if (soul != null) Window_TMGrimoire.OpenForHost(soul, body);
        }

        internal static bool BiographyDisables(Pawn pawn, WorkTypeDef work)
            => pawn.story.AllBackstories.Any(b => b.DisabledWorkTypes.Contains(work)) ||
               pawn.story.traits.allTraits.Any(t => !t.Suppressed && t.GetDisabledWorkTypes().Contains(work));

        internal static bool BodyDisables(Pawn body, WorkTypeDef work)
            => body.health.DisabledWorkTypes.Contains(work) ||
               body.royalty?.AllTitlesForReading.Any(t => t.conceited && t.def.DisabledWorkTypes.Contains(work)) == true ||
               body.Ideo?.GetRole(body)?.DisabledWorkTypes.Contains(work) == true ||
               body.genes?.GenesListForReading.Any(g => g.DisabledWorkTypes.Contains(work)) == true ||
               QuestUtility.GetWorkDisabledQuestPart(body).Any(q => q.DisabledWorkTypes.Contains(work)) ||
               body.guest?.GetDisabledWorkTypes().Contains(work) == true ||
               body.RaceProps.lifeStageWorkSettings.Any(s => s.workType == work && s.IsDisabled(body));
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))]
    internal static class SpiritHostMedicalWorkPatch
    {
        static void Postfix(Pawn __instance, bool permanentOnly, ref List<WorkTypeDef> __result)
        {
            var work = WorkTypeDefOf.Doctor;
            var body = __instance;
            var soul = SpiritHostActivities.Soul(body);
            if (soul?.story == null || work == null || body.story == null || !body.RaceProps.Humanlike ||
                body.IsMutant || body.IsSlave || body.IsColonyMech) return;
            bool disabled = __result.Contains(work);
            bool mental = SpiritHostActivities.BiographyDisables(soul, work);
            if (!disabled && mental)
                __result = new List<WorkTypeDef>(__result) { work };
            else if (disabled && !mental && SpiritHostActivities.BiographyDisables(body, work) &&
                (permanentOnly || !SpiritHostActivities.BodyDisables(body, work)))
                __result = __result.Where(w => w != work).ToList();
        }
    }

    public class ITab_HostedSpirit : ITab_Pawn_Magic
    {
        public ITab_HostedSpirit() { labelKey = "TM_SpiritIdentity"; }
        public override bool IsVisible => !ModOptions.Settings.Instance.grimoireOnAbilityBar &&
            SelPawn?.Faction?.IsPlayer == true && SpiritHostActivities.GrimoireOwner(SelPawn) != null;
        protected override void OpenGrimoire() => SpiritHostActivities.OpenGrimoire(SelPawn);
    }

    [HarmonyPatch]
    internal static class SpiritHostGrimoireTabPatch
    {
        static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(typeof(Pawn), nameof(Pawn.GetInspectTabs));
        static void Postfix(Thing __instance, ref IEnumerable<InspectTabBase> __result)
        {
            if (!(__instance is Pawn body) || body.Destroyed || SpiritHostActivities.GrimoireOwner(body) == null) return;
            var tabs = TorannMagic.FleshDevelopment.FleshInspectTabsPatch.MaterializeTabsSafely(__result, body);
            var hostedTab = InspectTabManager.GetSharedInstance(typeof(ITab_HostedSpirit));
            if (hostedTab != null && !tabs.Contains(hostedTab))
                tabs.Add(hostedTab);
            __result = tabs;
        }
    }
}
