using System;
using System.Collections.Generic;
using Verse;

namespace TorannMagic.Core
{
    public readonly record struct SpellCastEvent(
        Pawn Caster,
        Def AbilityDef,
        LocalTargetInfo Target,
        string ResourceId,
        float ResourceCost);

    public readonly record struct ClassChangedEvent(
        Pawn Pawn,
        string ClassId,
        DisciplineKind Kind,
        DisciplineStage OldStage,
        DisciplineStage NewStage);

    public readonly record struct AtlasNodeChangedEvent(
        string NodeId,
        int OldLevel,
        int NewLevel,
        int EssenceSpent);

    public readonly record struct AetherSilenceDetonatedEvent(
        Map Map,
        IntVec3 Center,
        bool IsVoidCollapse,
        float Radius,
        float MuteSeverity,
        float ManaBurnFraction,
        int SilencedCount,
        IReadOnlyList<Pawn> AffectedPawns);

    // Exception-isolated lifecycle event bus for RWoM add-ons and integrations.
    public static class RWoMEvents
    {
        public static event Action<SpellCastEvent> SpellCast;
        public static event Action<ClassChangedEvent> ClassChanged;
        public static event Action<AtlasNodeChangedEvent> AtlasNodeChanged;
        public static event Action<AetherSilenceDetonatedEvent> AetherSilenceDetonated;

        public static void RaiseSpellCast(Pawn caster, Def abilityDef, LocalTargetInfo target, string resourceId, float resourceCost)
        {
            var handlers = SpellCast;
            if (handlers == null || caster == null || abilityDef == null) return;
            var ev = new SpellCastEvent(caster, abilityDef, target, resourceId ?? string.Empty, float.IsFinite(resourceCost) ? resourceCost : 0f);
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<SpellCastEvent>)d)(ev);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core SpellCast listener failed (" + d.Method?.DeclaringType?.FullName + "): " + e,
                        GenText.StableStringHash("rwom.core.event.spellcast." + d.Method?.DeclaringType?.FullName));
                }
            }
        }

        public static void RaiseClassChanged(Pawn pawn, string classId, int kind, int oldStage, int newStage)
        {
            var handlers = ClassChanged;
            if (handlers == null || pawn == null || string.IsNullOrEmpty(classId)) return;
            DisciplineKind validKind = (DisciplineKind)(kind & (int)(DisciplineKind.Magic | DisciplineKind.Might));
            DisciplineStage prev = Enum.IsDefined(typeof(DisciplineStage), oldStage) ? (DisciplineStage)oldStage : DisciplineStage.Classic;
            DisciplineStage next = Enum.IsDefined(typeof(DisciplineStage), newStage) ? (DisciplineStage)newStage : DisciplineStage.Classic;
            var ev = new ClassChangedEvent(pawn, classId, validKind, prev, next);
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<ClassChangedEvent>)d)(ev);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core ClassChanged listener failed (" + d.Method?.DeclaringType?.FullName + "): " + e,
                        GenText.StableStringHash("rwom.core.event.classchanged." + d.Method?.DeclaringType?.FullName));
                }
            }
        }

        public static void RaiseAtlasNodeChanged(string nodeId, int oldLevel, int newLevel, int essenceSpent)
        {
            var handlers = AtlasNodeChanged;
            if (handlers == null || string.IsNullOrEmpty(nodeId)) return;
            var ev = new AtlasNodeChangedEvent(nodeId, oldLevel, newLevel, essenceSpent);
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<AtlasNodeChangedEvent>)d)(ev);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core AtlasNodeChanged listener failed (" + d.Method?.DeclaringType?.FullName + "): " + e,
                        GenText.StableStringHash("rwom.core.event.atlasnode." + d.Method?.DeclaringType?.FullName));
                }
            }
        }

        public static void RaiseAetherSilenceDetonated(
            Map map,
            IntVec3 center,
            bool isVoidCollapse,
            float radius,
            float muteSeverity,
            float manaBurnFraction,
            int silencedCount,
            IReadOnlyList<Pawn> affectedPawns)
        {
            var handlers = AetherSilenceDetonated;
            if (handlers == null || map == null) return;
            var ev = new AetherSilenceDetonatedEvent(
                map,
                center,
                isVoidCollapse,
                float.IsFinite(radius) ? radius : 0f,
                float.IsFinite(muteSeverity) ? muteSeverity : 0f,
                float.IsFinite(manaBurnFraction) ? manaBurnFraction : 0f,
                silencedCount,
                affectedPawns ?? Array.Empty<Pawn>());
            foreach (Delegate d in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<AetherSilenceDetonatedEvent>)d)(ev);
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core AetherSilenceDetonated listener failed (" + d.Method?.DeclaringType?.FullName + "): " + e,
                        GenText.StableStringHash("rwom.core.event.aethersilence." + d.Method?.DeclaringType?.FullName));
                }
            }
        }
    }
}
