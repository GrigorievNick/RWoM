using RimWorld;
using System.Collections.Generic;
using TorannMagic.Conditions;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class Building_TMInfernalRift : Building
    {
        private static readonly Material SwirlMat = MaterialPool.MatFrom("Motes/rift_swirl1", false);
        private bool rewardDropped;
        private bool notifiedCollapse;

        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            if (dinfo.Amount > 0f && DemonWeaknessUtility.IsDemonWeaknessDamage(dinfo.Def))
            {
                dinfo.SetAmount(dinfo.Amount * DemonWeaknessUtility.WeaknessDamageMultiplier);
            }
            base.PreApplyDamage(ref dinfo, out absorbed);
        }

        public override string GetInspectString()
        {
            string baseText = base.GetInspectString();
            string tip = "TM_InfernalRift_Inspect".CanTranslate()
                ? "TM_InfernalRift_Inspect".Translate().ToString()
                : "Sustains the demon assault and firestorm. Destroy to weaken the demons and stop the storm. Vulnerable to light, holy, frost, and water magic.";
            return string.IsNullOrEmpty(baseText) ? tip : baseText + "\n" + tip;
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (SwirlMat == null) return;
            float angle = (Find.TickManager?.TicksGame ?? 0) * 1.4f;
            Matrix4x4 matrix = Matrix4x4.TRS(drawLoc + Altitudes.AltIncVect, Quaternion.AngleAxis(angle, Vector3.up), new Vector3(2.8f, 1f, 2.8f));
            Graphics.DrawMesh(MeshPool.plane10, matrix, SwirlMat, 0);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = this.Map;
            IntVec3 pos = this.Position;
            if (mode == DestroyMode.KillFinalize && map != null && !notifiedCollapse)
            {
                notifiedCollapse = true;
                DropCollapseRewards(map, pos);
                CollapseParentCondition(map, pos);
            }
            base.Destroy(mode);
        }

        private void DropCollapseRewards(Map map, IntVec3 pos)
        {
            if (rewardDropped || map == null) return;
            rewardDropped = true;

            TryDropStack(map, pos, TorannMagicDefOf.RawMagicyte, Rand.RangeInclusive(120, 200));
            TryDropStack(map, pos, DefDatabase<ThingDef>.GetNamedSilentFail("TM_Demonscale"), Rand.RangeInclusive(20, 40));
            TryDropStack(map, pos, DefDatabase<ThingDef>.GetNamedSilentFail("TM_Demonhide"), Rand.RangeInclusive(25, 45));
        }

        private static void TryDropStack(Map map, IntVec3 pos, ThingDef def, int count)
        {
            if (def == null || count <= 0 || map == null || !pos.InBounds(map)) return;
            Thing t = ThingMaker.MakeThing(def);
            t.stackCount = count;
            GenPlace.TryPlaceThing(t, pos, map, ThingPlaceMode.Near);
        }

        private void CollapseParentCondition(Map map, IntVec3 pos)
        {
            if (map?.GameConditionManager == null) return;
            List<GameCondition> active = map.GameConditionManager.ActiveConditions;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] is GameCondition_DemonAssault assault && assault.MatchesRift(this))
                {
                    assault.NotifyRiftDestroyed();
                }
            }
            map.weatherManager?.eventHandler?.AddEvent(new TM_WeatherEvent_MeshFlash(map, pos, TM_MatPool.redLightning));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rewardDropped, "TM_infernalRiftRewardDropped", false);
            Scribe_Values.Look(ref notifiedCollapse, "TM_infernalRiftNotifiedCollapse", false);
        }
    }
}
