using RimWorld;
using Verse;
using System.Linq;

namespace TorannMagic
{
    public class HediffComp_MageLight : HediffComp
    {
        private bool initializing = true;
        CompProperties_Glower gProps = new CompProperties_Glower();
        CompGlower glower = new CompGlower();
        IntVec3 oldPos = default(IntVec3);
        CompAbilityUserMagic comp;
        private bool canCastLightning = false;
        private int nextLightningTick = 0;
        private int appliedPower = -1;
        private Map registeredMap;
        private static ThingDef cachedLightningBoltDef;

        public ColorInt glowColor = new ColorInt(255, 255, 204, 1);

        public string labelCap
        {
            get
            {
                return base.Def.LabelCap;
            }
        }

        public string label
        {
            get
            {
                return base.Def.label;
            }
        }

        private void Initialize()
        {
            bool spawned = base.Pawn.Spawned;
            if (spawned && base.Pawn.Map != null)
            {
                FleckMaker.ThrowLightningGlow(base.Pawn.TrueCenter(), base.Pawn.Map, 3f);
                this.glower = new CompGlower();
                gProps.glowColor = glowColor;
                gProps.glowRadius = 7f;
                glower.parent = this.Pawn;
                glower.Initialize(gProps);
                comp = base.Pawn.GetCompAbilityUserMagic();
                ApplyPower();
                this.nextLightningTick = Find.TickManager.TicksGame + Rand.Range(400, 800);
            }
        }

        private static float GlowRadius(CompAbilityUserMagic comp)
            => 7f + (comp?.MagicData?.GetSkill_Power(TorannMagicDefOf.TM_MageLight)?.level ?? 0);

        private void ApplyPower()
        {
            if (comp?.MagicData == null || glower?.parent == null) return;
            int level = comp.MagicData.GetSkill_Power(TorannMagicDefOf.TM_MageLight)?.level ?? 0;
            if (level == appliedPower) return;
            appliedPower = level;
            glower.GlowRadius = GlowRadius(comp);
            glower.GlowColor = new ColorInt(255, 255, 204, 1) * (1f + .1f * level);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = base.Pawn;
            if (pawn == null) return;
            if (!pawn.Spawned || pawn.Map == null)
            {
                if (oldPos != default(IntVec3) && registeredMap != null)
                {
                    registeredMap.mapDrawer.MapMeshDirty(oldPos, MapMeshFlagDefOf.Things);
                    registeredMap.glowGrid.DeRegisterGlower(glower);
                    oldPos = default(IntVec3);
                    registeredMap = null;
                }
                return;
            }

            if (initializing)
            {
                initializing = false;
                this.Initialize();
            }
            if (appliedPower < 0 || pawn.IsHashIntervalTick(60))
            {
                ApplyPower();
            }

            if (Find.TickManager.TicksGame >= this.nextLightningTick && comp != null)
            {
                if (canCastLightning || (comp.MagicData?.MagicPowerSkill_Cantrips?.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_Cantrips_ver")?.level ?? 0) >= 13)
                {
                    canCastLightning = true;
                    this.nextLightningTick = Find.TickManager.TicksGame + Rand.Range(400, 800);
                    if (pawn.Drafted && !pawn.Downed && pawn.Map != null && pawn.Spawned)
                    {
                        Pawn e = TM_Calc.FindNearbyEnemy(pawn.Position, pawn.Map, pawn.Faction, 24, 0);
                        if (e != null && TM_Calc.HasLoSFromTo(pawn.Position, e, pawn, 0, 25))
                        {
                            cachedLightningBoltDef ??= DefDatabase<ThingDef>.GetNamedSilentFail("Laser_LightningBolt");
                            if (cachedLightningBoltDef != null)
                            {
                                Projectile lightning = ThingMaker.MakeThing(cachedLightningBoltDef, null) as Projectile;
                                TM_CopyAndLaunchProjectile.CopyAndLaunchProjectile(lightning, pawn, e, e, ProjectileHitFlags.All, null);
                            }
                        }
                    }
                }
                else
                {
                    this.nextLightningTick = Find.TickManager.TicksGame + 600;
                }
            }

            if (this.glower != null && glower.parent != null && comp != null)
            {
                Map map = pawn.Map;
                bool shouldGlow = (map.skyManager.CurSkyGlow < 0.7f || pawn.Position.Roofed(map)) && !comp.mageLightSet;
                if (oldPos != pawn.Position || (oldPos != default(IntVec3) && (!shouldGlow || registeredMap != map)) || (oldPos == default(IntVec3) && shouldGlow && pawn.IsHashIntervalTick(60)))
                {
                    if (oldPos != default(IntVec3))
                    {
                        Map prevMap = registeredMap ?? map;
                        prevMap.mapDrawer.MapMeshDirty(oldPos, MapMeshFlagDefOf.Things);
                        prevMap.glowGrid.DeRegisterGlower(glower);
                        oldPos = default(IntVec3);
                        registeredMap = null;
                    }
                    if (shouldGlow)
                    {
                        map.mapDrawer.MapMeshDirty(pawn.Position, MapMeshFlagDefOf.Things);
                        oldPos = pawn.Position;
                        registeredMap = map;
                        map.glowGrid.RegisterGlower(glower);
                    }
                }
            }
            else
            {
                initializing = false;
                this.Initialize();
            }
        }

        public override void CompPostPostRemoved()
        {
            if (oldPos != default(IntVec3))
            {
                Map prevMap = registeredMap ?? this.Pawn?.Map;
                if (prevMap != null)
                {
                    prevMap.mapDrawer.MapMeshDirty(oldPos, MapMeshFlagDefOf.Things);
                    prevMap.glowGrid.DeRegisterGlower(glower);
                }
                oldPos = default(IntVec3);
                registeredMap = null;
            }
            base.CompPostPostRemoved();
        }
    }
}