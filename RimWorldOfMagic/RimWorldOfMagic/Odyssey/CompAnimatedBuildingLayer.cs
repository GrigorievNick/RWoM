using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Odyssey
{
    public class CompProperties_AnimatedBuildingLayer : CompProperties
    {
        public string texPath;
        public string idleTexPath;
        public Vector2 drawSize = Vector2.one;
        public Vector3 offset = Vector3.zero;
        public float altitudeOffset = 0.06f;
        public float bobAmplitude = 0f;
        public float bobSpeed = 2.1f;
        public float spinSpeed = 0f;
        public float pulseScale = 0f;
        public float idleBobScale = 0.25f;
        public float idleHeightOffset = -0.05f;
        public bool dimWhenIdle = false;
        public float idleBrightness = 0.65f;
        public bool hideWhenIdle = false;
        public bool rotateWithParent = false;
        public bool alwaysActive = false;

        public CompProperties_AnimatedBuildingLayer()
        {
            compClass = typeof(CompAnimatedBuildingLayer);
        }

        public override IEnumerable<string> ConfigErrors(ThingDef parentDef)
        {
            foreach (var error in base.ConfigErrors(parentDef))
                yield return error;
            if (string.IsNullOrEmpty(texPath))
                yield return "CompAnimatedBuildingLayer requires a non-empty texPath.";
            if (parentDef.drawerType == DrawerType.MapMeshOnly)
                yield return "CompAnimatedBuildingLayer requires RealtimeOnly or MapMeshAndRealTime drawerType.";
        }
    }

    // Purely visual multi-layer overlay (bobbing cores, spinning rings/vortexes, idle settling).
    // Holds no saved state so it is 100% compatible with existing saves.
    public class CompAnimatedBuildingLayer : ThingComp
    {
        [StaticConstructorOnStartup]
        private static class LayerRenderCache
        {
            internal static readonly int ColorShaderProp = Shader.PropertyToID("_Color");
            internal static readonly MaterialPropertyBlock SharedPropBlock = new MaterialPropertyBlock();
        }

        private Material activeMat;
        private Material idleMat;
        private bool materialsLoaded;
        private float smoothedActivity = 1f;
        private int lastSampleTick = -1;
        private Thing cachedCompOwner;
        private int cachedCompCount = -1;
        private CompCrystalGlow cachedGlow;
        private CompPowerTrader cachedPower;
        private CompRefuelable cachedRefuel;

        public CompProperties_AnimatedBuildingLayer Props => (CompProperties_AnimatedBuildingLayer)props;

        private void EnsureSiblingComps()
        {
            var p = parent as ThingWithComps;
            var comps = p?.AllComps;
            int count = comps?.Count ?? 0;
            if (ReferenceEquals(cachedCompOwner, parent) && cachedCompCount == count)
                return;
            cachedCompOwner = parent;
            cachedCompCount = count;
            cachedGlow = null;
            cachedPower = null;
            cachedRefuel = null;
            if (comps == null) return;
            for (int i = 0; i < count; i++)
            {
                switch (comps[i])
                {
                    case CompCrystalGlow gl: cachedGlow ??= gl; break;
                    case CompPowerTrader pw: cachedPower ??= pw; break;
                    case CompRefuelable rf: cachedRefuel ??= rf; break;
                }
            }
        }

        private void EnsureMaterials()
        {
            if (materialsLoaded) return;
            materialsLoaded = true;
            if (!string.IsNullOrEmpty(Props.texPath))
                activeMat = MaterialPool.MatFrom(Props.texPath, ShaderDatabase.Transparent);
            if (!string.IsNullOrEmpty(Props.idleTexPath))
                idleMat = MaterialPool.MatFrom(Props.idleTexPath, ShaderDatabase.Transparent);
        }

        private float TargetActivity()
        {
            if (Props.alwaysActive) return 1f;
            if (parent == null || !parent.Spawned || parent.Destroyed) return 0f;
            if (!FlickUtility.WantsToBeOn(parent) || parent.IsBrokenDown()) return 0f;

            if (parent is Building_GravEngine gravEngine && gravEngine.cooldownCompleteTick > Find.TickManager.TicksGame)
                return 0f;

            EnsureSiblingComps();
            if (cachedGlow != null)
                return Mathf.Clamp01(cachedGlow.Level);

            if (cachedPower != null)
                return cachedPower.PowerOn ? 1f : 0f;

            if (cachedRefuel != null)
                return cachedRefuel.HasFuel ? 1f : 0f;

            return 1f;
        }

        private float SampleActivity(int now)
        {
            if (lastSampleTick == now && lastSampleTick >= 0)
                return smoothedActivity;
            float target = TargetActivity();
            if (lastSampleTick < 0 || now < lastSampleTick)
            {
                smoothedActivity = target;
                lastSampleTick = now;
                return smoothedActivity;
            }
            float step = Mathf.Min(120, now - lastSampleTick) / 45f;
            if (step > 0f)
            {
                smoothedActivity = Mathf.MoveTowards(smoothedActivity, target, step);
                lastSampleTick = now;
            }
            return smoothedActivity;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            lastSampleTick = -1;
        }

        public override void PostDraw()
        {
            if (parent == null || !parent.Spawned || parent.Map != Find.CurrentMap) return;
            EnsureMaterials();

            int now = Find.TickManager.TicksGame;
            float activity = SampleActivity(now);

            if (Props.hideWhenIdle && activity <= 0.01f) return;

            Material mat = (activity <= 0.05f && idleMat != null) ? idleMat : activeMat;
            if (mat == null) return;

            float phase = (parent.thingIDNumber & 1023) * 0.6180339f;
            float timeSec = now / 60f;

            float bobAmp = Props.bobAmplitude * Mathf.Lerp(Props.idleBobScale, 1f, activity);
            float bobZ = bobAmp > 0f ? Mathf.Sin(timeSec * Props.bobSpeed + phase) * bobAmp : 0f;
            float settleZ = Mathf.Lerp(Props.idleHeightOffset, 0f, activity);

            Vector3 localOffset = Props.offset;
            if (Props.rotateWithParent)
                localOffset = parent.Rotation.AsQuat * localOffset;

            Vector3 drawPos = parent.DrawPos + new Vector3(
                localOffset.x,
                Props.altitudeOffset + localOffset.y,
                localOffset.z + bobZ + settleZ);

            Quaternion rot = Props.rotateWithParent ? parent.Rotation.AsQuat : Quaternion.identity;
            if (Math.Abs(Props.spinSpeed) > 0.001f)
            {
                float spinFactor = Mathf.Lerp(0.15f, 1f, activity);
                float angle = (timeSec * Props.spinSpeed * spinFactor + phase * 57.2958f) % 360f;
                rot *= Quaternion.AngleAxis(angle, Vector3.up);
            }

            float scaleMul = 1f;
            if (Props.pulseScale > 0f)
                scaleMul += Mathf.Sin(timeSec * Props.bobSpeed * 1.15f + phase) * Props.pulseScale * activity;

            Vector3 scale = new Vector3(Props.drawSize.x * scaleMul, 1f, Props.drawSize.y * scaleMul);
            Matrix4x4 matrix = Matrix4x4.TRS(drawPos, rot, scale);

            bool needsTint = (Props.dimWhenIdle && idleMat == null && activity < 0.99f)
                || (Props.hideWhenIdle && activity < 0.99f);

            if (needsTint)
            {
                var propBlock = LayerRenderCache.SharedPropBlock;
                propBlock.Clear();
                float brightness = Props.dimWhenIdle ? Mathf.Lerp(Props.idleBrightness, 1f, activity) : 1f;
                float alpha = Props.hideWhenIdle ? activity : 1f;
                propBlock.SetColor(LayerRenderCache.ColorShaderProp, new Color(brightness, brightness, brightness, alpha));
                Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0, null, 0, propBlock);
            }
            else
            {
                Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
            }
        }
    }
}
