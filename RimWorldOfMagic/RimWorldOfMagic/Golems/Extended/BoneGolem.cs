using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Golems.Extended
{
    public class CompProperties_BoneGolem : CompProperties
    {
        public float cellBeauty = -15f;          // added to the beauty of the cell the golem stands on
        public string skullUpgrade = "TM_Bone_Skull";
        public int skillPerLevel = 2;            // 0 / 2 / 4 / 6
        public List<SkillDef> skills = new List<SkillDef>();
        public List<SkillRequirement> skillCaps = new List<SkillRequirement>();   // <Cooking>4</Cooking>: highest level for that skill
        public CompProperties_BoneGolem() { compClass = typeof(CompBoneGolem); }
    }

    // Bone golem: every work skill is skull level x 2 (no learning), it is ugly where it stands, and it never tames
    public class CompBoneGolem : ThingComp
    {
        public CompProperties_BoneGolem Props => (CompProperties_BoneGolem)props;

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);
            if (parent?.def != null) BoneGolem.Defs.Add(parent.def);
        }

        public override void CompTick()
        {
            if (parent.IsHashIntervalTick(2500)) ApplySkills();
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            ApplySkills();
        }

        public void ApplySkills()
        {
            try
            {
                Pawn p = parent as Pawn;
                if (p?.skills == null || Props.skills == null) return;
                int level = Math.Min(20, Math.Max(0, BoneGolem.UpgradeLevel(p, Props.skullUpgrade) * Props.skillPerLevel));
                foreach (SkillDef sd in Props.skills)
                {
                    SkillRecord r = sd == null ? null : p.skills.GetSkill(sd);
                    if (r == null) continue;
                    int cap = 20;
                    if (Props.skillCaps != null)
                        foreach (SkillRequirement sc in Props.skillCaps)
                            if (sc?.skill == sd) cap = Math.Min(cap, sc.minLevel);
                    r.levelInt = Math.Min(level, cap);
                    r.xpSinceLastLevel = 0f;
                    r.passion = Passion.None;
                }
            }
            catch (Exception e) { GolemLog.ErrorOnce("bone-skills", "Bone golem skill levels could not be set.", e); }
        }
    }

    public static class BoneGolem
    {
        internal static readonly HashSet<ThingDef> Defs = new HashSet<ThingDef>();

        public static bool Is(Pawn p) => p != null && Defs.Contains(p.def);

        public static int UpgradeLevel(Pawn p, string upgradeDefName)
        {
            List<TM_GolemUpgrade> ups = p?.TryGetComp<CompGolem>()?.Upgrades;
            if (ups == null) return 0;
            foreach (TM_GolemUpgrade u in ups)
                if (u?.golemUpgradeDef?.defName == upgradeDefName) return u.currentLevel;
            return 0;
        }

        // Hook at the end of TMPawnGolem.SetGolemWorkPrioritiesAndSkills: RoM sets skills per work entry, the skull sets them all
        public static void ApplySkills(Pawn golem)
        {
            if (Is(golem)) golem.TryGetComp<CompBoneGolem>()?.ApplySkills();
        }

        // Postfix on BeautyUtility.CellBeauty: vanilla doesn't count pawns, so the golem's ugliness is added here
        public static void CellBeauty_Postfix(IntVec3 __0, Map __1, ref float __result)
        {
            if (Defs.Count == 0 || __1 == null) return;
            try
            {
                List<Thing> list = __1.thingGrid.ThingsListAt(__0);
                for (int i = 0; i < list.Count; i++)
                    if (list[i] is Pawn p && Defs.Contains(p.def) && !p.Dead)
                        __result += p.TryGetComp<CompBoneGolem>()?.Props.cellBeauty ?? 0f;
            }
            catch (Exception e) { GolemLog.ErrorOnce("bone-beauty", "Bone golem beauty penalty failed; it is skipped.", e); }
        }

        // Postfix on WorkGiver_Tame.ShouldSkip: bone golems handle animals but never tame
        public static void TameSkip_Postfix(Pawn __0, ref bool __result)
        {
            if (!__result && Is(__0)) __result = true;
        }
    }
}
