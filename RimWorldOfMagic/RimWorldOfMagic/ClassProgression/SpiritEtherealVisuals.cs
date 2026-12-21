using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum SpiritAspect
    {
        // Default neutral aspect for smooth conversion of existing spirits in saves.
        LucidEcho = 0,
        Dreamer = 1,
        Guardian = 2,
        WildSpirit = 3,
        RestlessWraith = 4
    }

    public static class SpiritEtherealVisuals
    {
        public const string AuraNodeDebugLabel = "TM_SpiritAura";

        private readonly struct MaterialKey : IEquatable<MaterialKey>
        {
            public readonly int TextureId;
            public readonly SpiritAspect Aspect;
            public readonly byte Kind; // 0 = body/head/other, 1 = hair, 2 = aura MoteGlow

            public MaterialKey(int textureId, SpiritAspect aspect, byte kind)
            {
                TextureId = textureId;
                Aspect = aspect;
                Kind = kind;
            }

            public bool Equals(MaterialKey other)
                => TextureId == other.TextureId && Aspect == other.Aspect && Kind == other.Kind;

            public override bool Equals(object obj) => obj is MaterialKey other && Equals(other);

            public override int GetHashCode()
                => unchecked(((TextureId * 397) ^ (int)Aspect) * 31 + Kind);
        }

        private static readonly ConcurrentDictionary<MaterialKey, Material> MaterialCache = new ConcurrentDictionary<MaterialKey, Material>();
        private static readonly ConcurrentQueue<(MaterialKey key, Material sourceMat, SpiritAspect aspect, byte kind, PawnRenderNode node)> PendingMaterials =
            new ConcurrentQueue<(MaterialKey, Material, SpiritAspect, byte, PawnRenderNode)>();

        public static SpiritAspect AspectOf(Pawn pawn)
        {
            if (pawn != null && SpiritRebirthState.TryGet(pawn, out var state))
                return state.Aspect;
            return SpiritAspect.LucidEcho;
        }

        public static Color BodyColor(SpiritAspect aspect) => aspect switch
        {
            SpiritAspect.Dreamer        => new Color(0.66f, 0.88f, 1.00f, 0.48f),
            SpiritAspect.Guardian       => new Color(1.00f, 0.92f, 0.66f, 0.50f),
            SpiritAspect.WildSpirit     => new Color(0.56f, 0.96f, 0.80f, 0.48f),
            SpiritAspect.RestlessWraith => new Color(0.80f, 0.62f, 1.00f, 0.50f),
            _                           => new Color(0.86f, 0.93f, 1.00f, 0.48f) // LucidEcho (neutral)
        };

        public static Color HairColor(SpiritAspect aspect)
        {
            var c = BodyColor(aspect);
            return new Color(
                Mathf.Min(1f, c.r * 1.05f),
                Mathf.Min(1f, c.g * 1.05f),
                Mathf.Min(1f, c.b * 1.05f),
                Mathf.Min(1f, c.a + 0.08f));
        }

        public static Color AuraColor(SpiritAspect aspect)
        {
            var c = BodyColor(aspect);
            return new Color(c.r, c.g, c.b, 0.24f);
        }

        public static Color TrailColor(SpiritAspect aspect)
        {
            var c = BodyColor(aspect);
            return new Color(c.r, c.g, c.b, 0.36f);
        }

        public static void TryEmitMovementTrail(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Dead) return;
            if (pawn.pather?.MovingNow != true) return;
            if (!SpiritRebirthHealthForm.HasForm(pawn)) return;
            if (!pawn.IsHashIntervalTick(7)) return;

            var fleckDef = DefDatabase<FleckDef>.GetNamedSilentFail("TM_Fleck_SpiritTrail");
            if (fleckDef == null) return;

            var aspect = AspectOf(pawn);
            var pos = pawn.DrawPos;
            pos.x += Rand.Range(-0.16f, 0.16f);
            pos.z += Rand.Range(-0.18f, 0.10f);
            pos.y = AltitudeLayer.MoteOverhead.AltitudeFor();

            var data = FleckMaker.GetDataStatic(pos, pawn.Map, fleckDef, Rand.Range(0.55f, 0.85f));
            data.instanceColor = TrailColor(aspect);
            data.rotation = Rand.Range(0f, 360f);
            data.rotationRate = Rand.Range(-30f, 30f);
            data.velocityAngle = Rand.Range(-25f, 25f);
            data.velocitySpeed = Rand.Range(0.12f, 0.28f);
            pawn.Map.flecks.CreateFleck(data);
        }

        public static void EmitBurst(Map map, Vector3 pos, SpiritAspect aspect, int count = 4)
        {
            if (map == null) return;
            var fleckDef = DefDatabase<FleckDef>.GetNamedSilentFail("TM_Fleck_SpiritTrail");
            if (fleckDef == null) return;
            var color = TrailColor(aspect);
            color.a = 0.55f;
            for (int i = 0; i < count; i++)
            {
                var p = pos;
                p.x += Rand.Range(-0.35f, 0.35f);
                p.z += Rand.Range(-0.35f, 0.35f);
                p.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                var data = FleckMaker.GetDataStatic(p, map, fleckDef, Rand.Range(0.75f, 1.25f));
                data.instanceColor = color;
                data.rotation = Rand.Range(0f, 360f);
                data.rotationRate = Rand.Range(-45f, 45f);
                data.velocityAngle = Rand.Range(0f, 360f);
                data.velocitySpeed = Rand.Range(0.25f, 0.65f);
                map.flecks.CreateFleck(data);
            }
        }

        private static Material CreateAndCache(MaterialKey key, Material sourceMat, SpiritAspect aspect, byte kind)
        {
            if (sourceMat == null) return null;
            var tex = sourceMat.mainTexture;
            if (tex == null) return null;
            if (MaterialCache.TryGetValue(key, out var existing) && existing != null)
                return existing;
            bool isAura = kind == 2;
            bool isHair = kind == 1;
            var shader = isAura ? ShaderDatabase.MoteGlow : ShaderDatabase.Transparent;
            var color = isAura ? AuraColor(aspect) : isHair ? HairColor(aspect) : BodyColor(aspect);
            var mat = MaterialPool.MatFrom(new MaterialRequest(tex, shader, color));
            if (mat != null)
            {
                if (MaterialCache.Count > 512) MaterialCache.Clear();
                MaterialCache[key] = mat;
            }
            return mat;
        }

        internal static void PrewarmNodeMaterials(PawnRenderNode node, Graphic g)
        {
            if (!UnityData.IsInMainThread || node?.tree?.pawn == null || g == null) return;
            var pawn = node.tree.pawn;
            if (!SpiritRebirthHealthForm.HasForm(pawn)) return;

            var aspect = AspectOf(pawn);
            bool isAura = node.Props?.debugLabel == AuraNodeDebugLabel;
            bool isHair = !isAura && node is PawnRenderNode_Hair;
            byte kind = isAura ? (byte)2 : isHair ? (byte)1 : (byte)0;

            foreach (Rot4 rot in Rot4.AllRotations)
            {
                var mat = g.NodeGetMat(new PawnDrawParms { facing = rot, pawn = pawn });
                if (mat == null || mat.mainTexture == null) continue;
                var key = new MaterialKey(mat.GetInstanceID(), aspect, kind);
                CreateAndCache(key, mat, aspect, kind);
            }
        }

        internal static void ProcessPendingMaterials()
        {
            if (PendingMaterials.IsEmpty || !UnityData.IsInMainThread) return;
            int budget = 64;
            while (budget-- > 0 && PendingMaterials.TryDequeue(out var req))
            {
                if (!MaterialCache.ContainsKey(req.key))
                    CreateAndCache(req.key, req.sourceMat, req.aspect, req.kind);
                if (req.node != null)
                    req.node.requestRecache = true;
            }
        }

        internal static Material ResolveMaterial(PawnRenderNode node, PawnDrawParms parms, Material original)
        {
            if ((object)original == null) return original;
            var pawn = parms.pawn;
            if (pawn == null || !SpiritRebirthHealthForm.HasForm(pawn)) return original;

            var aspect = AspectOf(pawn);
            bool isAura = node?.Props?.debugLabel == AuraNodeDebugLabel;
            bool isHair = !isAura && node is PawnRenderNode_Hair;
            byte kind = isAura ? (byte)2 : isHair ? (byte)1 : (byte)0;

            var key = new MaterialKey(original.GetInstanceID(), aspect, kind);
            if (MaterialCache.TryGetValue(key, out var cached) && (object)cached != null)
                return cached;

            // RimWorld 1.7 runs PawnRenderTree.ParallelPreDraw on worker threads where
            // MaterialPool.MatFrom and Material.mainTexture are forbidden. Queue creation
            // for the main thread and request node recache once ready; never draw the aura
            // with the Invisible shader.
            if (!UnityData.IsInMainThread)
            {
                if (PendingMaterials.Count < 256)
                    PendingMaterials.Enqueue((key, original, aspect, kind, node));
                return isAura ? null : original;
            }

            return CreateAndCache(key, original, aspect, kind) ?? (isAura ? null : original);
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode), "EnsureMaterialVariantsInitialized")]
    internal static class Patch_PawnRenderNode_PrewarmSpiritMaterials
    {
        private static void Postfix(PawnRenderNode __instance, Graphic g)
        {
            SpiritEtherealVisuals.PrewarmNodeMaterials(__instance, g);
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.GetFinalizedMaterial))]
    internal static class Patch_PawnRenderNodeWorker_SpiritEtherealMaterial
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(PawnRenderNode node, PawnDrawParms parms, ref Material __result)
        {
            if (__result == null || parms.pawn == null) return;
            __result = SpiritEtherealVisuals.ResolveMaterial(node, parms, __result);
        }
    }

    [HarmonyPatch(typeof(DynamicDrawManager), nameof(DynamicDrawManager.DrawDynamicThings))]
    internal static class Patch_DynamicDrawManager_ProcessSpiritMaterials
    {
        private static void Prefix()
        {
            SpiritEtherealVisuals.ProcessPendingMaterials();
        }
    }

#if RW17
    // Guard DynamicDrawManager.DrawSilhouettes from throwing NullReferenceException when zoomed out
    // if a pawn skipped RenderPawnAt/SetSilhouetteData (e.g. active TM_InvisibilityHD in PawnRenderer_Blur_Prefix
    // or an unrendered custom/ethereal pawn whose SilhouetteGraphic has not been populated yet).
    [HarmonyPatch(typeof(SilhouetteUtility), nameof(SilhouetteUtility.ShouldDrawSilhouette))]
    public static class Patch_SilhouetteUtility_ShouldDrawSilhouette
    {
        public static void Postfix(Thing thing, ref bool __result)
        {
            if (!__result) return;
            if (!HasValidSilhouetteGraphic(thing))
            {
                __result = false;
            }
        }

        public static bool HasValidSilhouetteGraphic(Thing thing)
        {
            if (thing == null) return false;
            if (thing is Pawn pawn)
            {
                if (pawn.health == null) return false;
                if (!pawn.Dead && !pawn.Downed && TorannMagicDefOf.TM_InvisibilityHD != null
                    && pawn.health.hediffSet?.HasHediff(TorannMagicDefOf.TM_InvisibilityHD) == true)
                {
                    return false;
                }
                return pawn.Drawer?.renderer?.SilhouetteGraphic != null;
            }
            return thing.Graphic != null;
        }
    }
#endif

    [HarmonyPatch(typeof(PawnFootprintMaker), "TryPlaceFootprint")]
    internal static class Patch_PawnFootprintMaker_SpiritNoFootprints
    {
        private static bool Prefix(Pawn ___pawn)
            => ___pawn == null || !SpiritRebirthHealthForm.HasForm(___pawn);
    }

    // Free ethereal spirits intentionally disable the Mood need. When a colony
    // consists solely of spirits (e.g. Lone Spirit / Village Graveyard starts),
    // vanilla HistoryAutoRecorderWorker_ColonistMood.PullRecord calls Average()
    // on an empty sequence and throws InvalidOperationException every tick.
    [HarmonyPatch(typeof(HistoryAutoRecorderWorker_ColonistMood), nameof(HistoryAutoRecorderWorker_ColonistMood.PullRecord))]
    internal static class Patch_HistoryAutoRecorderWorker_ColonistMood_SafeEmpty
    {
        private static bool Prefix(ref float __result)
        {
            var colonists = PawnsFinder.AllMaps_FreeColonists;
            if (colonists == null)
            {
                __result = 0f;
                return false;
            }
            for (int i = 0; i < colonists.Count; i++)
            {
                if (colonists[i]?.needs?.mood != null)
                    return true;
            }
            __result = 50f;
            return false;
        }
    }
}
