using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Unity.Collections;
using Verse;
using Verse.AI;

namespace TorannMagic.Odyssey
{
    // The ordinary terrain and every other pawn's grids remain untouched. The
    // extra arrays exist only on maps where a servant has requested pathing.
    public sealed class MapComponent_EtherMovement : MapComponent, IDisposable
    {
        private PathingContext context;
        private NativeArray<CellConnection> connections;
        private NativeArray<ushort> emptyOffsets;
        private object version = new object();
        private readonly Dictionary<PathRequest.IPathGridCustomizer, Marker> wrappers = new Dictionary<PathRequest.IPathGridCustomizer, Marker>();
        private Marker plainMarker;
        private int[] optimisticComponents;
        private int[] componentQueue;
        private bool componentsDirty = true;
        internal int[] visitStamp;
        internal int currentStamp;
        internal int[] openHeap;
        internal int[] openKeys;
        internal bool searchActive;
        public MapComponent_EtherMovement(Map map) : base(map) { }
        public bool Initialized => context != null;
        public PathingContext Context
        {
            get
            {
                if (context == null)
                {
                    var grid = new EtherPathGrid(map, new PathGridDef { defName = "TM_EtherPrivatePathGrid", fencePassable = true });
                    context = new PathingContext(map, grid);
                    connections = new NativeArray<CellConnection>(map.cellIndices.NumGridCells, Allocator.Persistent);
                    emptyOffsets = new NativeArray<ushort>(0, Allocator.Persistent);
                    var values = grid.Grid_Unsafe;
                    foreach (var c in map.AllCells)
                    {
                        values[map.cellIndices[c]] = grid.CalculatedCostAt(c, true, IntVec3.Invalid);
                        CellConnection flags = CellConnection.Self;
                        for (int i = 0; i < 8; i++)
                            if ((c + CellConnectionExtensions.OffsetFromBitIndex[i]).InBounds(map)) flags |= CellConnectionExtensions.FlagFromBitIndex[i];
                        connections[map.cellIndices[c]] = flags;
                    }
                    componentsDirty = true;
                }
                return context;
            }
        }
        public NativeArray<CellConnection>.ReadOnly Connections { get { _ = Context; return connections.AsReadOnly(); } }
        public void Refresh(IntVec3 cell)
        {
            if (context == null || !cell.InBounds(map)) return;
            // Complete readers before writing our native array. Native pathfinder
            // invalidates its own grids on the same terrain/building notification.
            EtherMovement.CompleteJobs(map);
            var values = context.pathGrid.Grid_Unsafe;
            values[map.cellIndices[cell]] = context.pathGrid.CalculatedCostAt(cell, true, IntVec3.Invalid);
            componentsDirty = true;
            version = new object(); wrappers.Clear(); plainMarker = null;
        }
        internal int[] EnsureOptimisticComponents()
        {
            var ctx = Context;
            int total = map.cellIndices.NumGridCells;
            if (!componentsDirty && optimisticComponents != null && optimisticComponents.Length == total)
                return optimisticComponents;

            if (optimisticComponents == null || optimisticComponents.Length != total)
                optimisticComponents = new int[total];
            else
                Array.Clear(optimisticComponents, 0, total);

            if (componentQueue == null || componentQueue.Length != total)
                componentQueue = new int[total];

            var grid = ctx.pathGrid;
            int width = map.Size.x;
            int nextComponentId = 0;
            for (int idx = 0; idx < total; idx++)
            {
                if (optimisticComponents[idx] != 0) continue;
                IntVec3 root = map.cellIndices.IndexToCell(idx);
                if (!grid.Walkable(root))
                {
                    optimisticComponents[idx] = -1;
                    continue;
                }
                int compId = ++nextComponentId;
                optimisticComponents[idx] = compId;
                int head = 0, tail = 0;
                componentQueue[tail++] = idx;
                while (head < tail)
                {
                    int curIdx = componentQueue[head++];
                    int cx = curIdx % width;
                    int cz = curIdx / width;
                    for (int i = 0; i < 8; i++)
                    {
                        var offset = CellConnectionExtensions.OffsetFromBitIndex[i];
                        int nx = cx + offset.x;
                        int nz = cz + offset.z;
                        var next = new IntVec3(nx, 0, nz);
                        if (!next.InBounds(map)) continue;
                        int nIdx = nz * width + nx;
                        if (optimisticComponents[nIdx] != 0) continue;
                        if (!grid.Walkable(next))
                        {
                            optimisticComponents[nIdx] = -1;
                            continue;
                        }
                        if (offset.x != 0 && offset.z != 0
                            && (PathUtility.BlocksDiagonalMovement(nx, cz, ctx, true)
                                || PathUtility.BlocksDiagonalMovement(cx, nz, ctx, true)))
                            continue;
                        optimisticComponents[nIdx] = compId;
                        componentQueue[tail++] = nIdx;
                    }
                }
            }
            componentsDirty = false;
            return optimisticComponents;
        }
        public PathRequest.IPathGridCustomizer Wrap(PathRequest.IPathGridCustomizer original)
        {
            _ = Context;
            if (original is Marker marker && marker.owner == this && marker.version == version) return marker;
            if (original is Marker old && old.owner == this) original = old.original;
            if (original == null) return plainMarker ?? (plainMarker = new Marker(this, null, version));
            if (!wrappers.TryGetValue(original, out var wrapped)) wrappers[original] = wrapped = new Marker(this, original, version);
            return wrapped;
        }
        private sealed class Marker : PathRequest.IPathGridCustomizer
        {
            internal readonly MapComponent_EtherMovement owner;
            internal readonly PathRequest.IPathGridCustomizer original;
            internal readonly object version;
            internal Marker(MapComponent_EtherMovement owner, PathRequest.IPathGridCustomizer original, object version)
            { this.owner = owner; this.original = original; this.version = version; }
            public NativeArray<ushort> GetOffsetGrid() => original?.GetOffsetGrid() ?? owner.emptyOffsets;
        }
        public override void MapRemoved() => Dispose();
        public void Dispose()
        {
            if (context == null) return;
            if (EtherMovement.preparedJob == this) EtherMovement.preparedJob = null;
            EtherMovement.CompleteJobs(map);
            context.Dispose(); context = null;
            connections.Dispose(); emptyOffsets.Dispose(); wrappers.Clear(); plainMarker = null;
        }
    }

    public sealed class EtherPathGrid : PathGrid
    {
        public EtherPathGrid(Map map, PathGridDef def) : base(map, def) { }
        public static bool IsOpenSpace(TerrainDef terrain) => terrain != null && terrain.defName == "Space" && terrain.exposesToVacuum;
        public override int CalculatedCostAt(IntVec3 cell, bool perceivedStatic, IntVec3 previous, int? baseCostOverride = null)
        {
            if (!IsOpenSpace(map.terrainGrid.TerrainAt(cell))) return base.CalculatedCostAt(cell, perceivedStatic, previous, baseCostOverride);
            // Space supplies no walking penalty. Things, doors and adjacent fire
            // still supply native costs; impassable buildings remain impassable.
            int cost = 0;
            bool repeated = false;
            if (previous.IsValid)
                foreach (var thing in map.thingGrid.ThingsListAt(previous))
                    if (thing.def.pathCost >= 25 && thing.def.pathCostIgnoreRepeat) { repeated = true; break; }
            foreach (var thing in map.thingGrid.ThingsListAt(cell))
            {
                if (thing.def.passability == Traversability.Impassable) return ImpassableCost;
                if (!(repeated && thing.def.pathCost >= 25 && thing.def.pathCostIgnoreRepeat)) cost = Math.Max(cost, thing.def.pathCost);
            }
            if (previous.IsValid && cell.GetEdifice(map) is Building_Door door && previous.GetEdifice(map) is Building_Door priorDoor
                && !door.FreePassage && !priorDoor.FreePassage) cost += 45;
            if (perceivedStatic)
                foreach (var offset in GenAdj.AdjacentCellsAndInside)
                {
                    var nearby = cell + offset;
                    if (!nearby.InBounds(map)) continue;
                    foreach (var thing in map.thingGrid.ThingsListAt(nearby))
                        if (thing is Fire fire && fire.parent == null) { cost += offset.x != 0 || offset.z != 0 ? 150 : 1000; break; }
                }
            return cost;
        }
    }

    public static class EtherMovement
    {
        [ThreadStatic] internal static Pawn startPathPawn;
        [ThreadStatic] internal static MapComponent_EtherMovement preparedJob;
        private static readonly MethodInfo completeJobs = AccessTools.Method(typeof(PathFinder), "ForceCompleteScheduledJobs");
        private static readonly FieldInfo finderDisposed = AccessTools.Field(typeof(PathFinder), "disposed");
        internal static void CompleteJobs(Map map) { if (map.pathFinder != null && !(bool)finderDisposed.GetValue(map.pathFinder)) completeJobs.Invoke(map.pathFinder, null); }
        internal static MapComponent_EtherMovement Component(Pawn pawn) => pawn is Pawn_EtherServant && pawn.Spawned ? pawn.Map.GetComponent<MapComponent_EtherMovement>() : null;
        public static bool CanReach(Pawn pawn, IntVec3 start, LocalTargetInfo destination, PathEndMode endMode, TraverseParms parms)
        {
            var component = Component(pawn);
            if (component == null || !start.InBounds(pawn.Map) || !destination.IsValid || !destination.Cell.InBounds(pawn.Map)
                || (destination.HasThing && destination.Thing.MapHeld != pawn.Map)) return false;
            var map = pawn.Map;
            destination = (LocalTargetInfo)GenPath.ResolvePathMode(pawn, destination.ToTargetInfo(map), ref endMode);
            if (ReachabilityImmediate.CanReachImmediate(start, destination, map, endMode, pawn))
                return true;

            var ctx = component.Context;
            var grid = ctx.pathGrid;
            int width = map.Size.x;
            int total = map.cellIndices.NumGridCells;
            int startIdx = start.z * width + start.x;
            int[] compGrid = component.EnsureOptimisticComponents();
            int c0 = compGrid[startIdx], c1 = 0, c2 = 0, c3 = 0;
            if (c0 <= 0)
            {
                c0 = 0;
                for (int i = 0; i < 8; i++)
                {
                    var offset = CellConnectionExtensions.OffsetFromBitIndex[i];
                    int nx = start.x + offset.x;
                    int nz = start.z + offset.z;
                    var next = new IntVec3(nx, 0, nz);
                    if (!Allowed(next)) continue;
                    if (offset.x != 0 && offset.z != 0
                        && (PathUtility.BlocksDiagonalMovement(nx, start.z, ctx, parms.canBashFences)
                            || PathUtility.BlocksDiagonalMovement(start.x, nz, ctx, parms.canBashFences)))
                        continue;
                    int nc = compGrid[nz * width + nx];
                    if (nc <= 0 || nc == c0 || nc == c1 || nc == c2 || nc == c3) continue;
                    if (c0 == 0) c0 = nc;
                    else if (c1 == 0) c1 = nc;
                    else if (c2 == 0) c2 = nc;
                    else if (c3 == 0) c3 = nc;
                }
                if (c0 == 0)
                    return false;
            }

            bool MatchesStartComp(int compId)
                => compId > 0 && (compId == c0 || compId == c1 || compId == c2 || compId == c3);

            // Sound O(1) disconnected-component check: every cell satisfying CanReachImmediate
            // lies within destination's occupied rect expanded by 1 cell (or exact cell for OnCell).
            CellRect targetRect = destination.HasThing
                ? destination.Thing.OccupiedRect()
                : CellRect.SingleCell(destination.Cell);
            if (endMode != PathEndMode.OnCell)
                targetRect = targetRect.ExpandedBy(1);
            targetRect.ClipInsideMap(map);
            bool anySameComponent = false;
            for (int z = targetRect.minZ; z <= targetRect.maxZ && !anySameComponent; z++)
            {
                int row = z * width;
                for (int x = targetRect.minX; x <= targetRect.maxX; x++)
                {
                    if (MatchesStartComp(compGrid[row + x]))
                    {
                        anySameComponent = true;
                        break;
                    }
                }
            }
            if (!anySameComponent)
                return false;

            IntVec3 goalCell = destination.Cell;
            bool ownBuffers = !component.searchActive;
            int[] stamps;
            int stamp;
            int[] heapCells;
            int[] heapDist;
            if (ownBuffers)
            {
                component.searchActive = true;
                if (component.visitStamp == null || component.visitStamp.Length != total)
                {
                    component.visitStamp = new int[total];
                    component.currentStamp = 0;
                }
                if (++component.currentStamp == int.MaxValue)
                {
                    Array.Clear(component.visitStamp, 0, total);
                    component.currentStamp = 1;
                }
                if (component.openHeap == null || component.openHeap.Length != total)
                    component.openHeap = new int[total];
                if (component.openKeys == null || component.openKeys.Length != total)
                    component.openKeys = new int[total];
                stamps = component.visitStamp;
                stamp = component.currentStamp;
                heapCells = component.openHeap;
                heapDist = component.openKeys;
            }
            else
            {
                stamps = new int[total];
                stamp = 1;
                heapCells = new int[total];
                heapDist = new int[total];
            }

            try
            {
                int heapSize = 0;
                stamps[startIdx] = stamp;
                HeapPush(startIdx, Math.Max(Math.Abs(start.x - goalCell.x), Math.Abs(start.z - goalCell.z)));

                while (heapSize > 0)
                {
                    int curIdx = HeapPop();
                    int cx = curIdx % width;
                    int cz = curIdx / width;
                    var cell = new IntVec3(cx, 0, cz);
                    if (ReachabilityImmediate.CanReachImmediate(cell, destination, map, endMode, pawn))
                        return true;
                    for (int i = 0; i < 8; i++)
                    {
                        var offset = CellConnectionExtensions.OffsetFromBitIndex[i];
                        int nx = cx + offset.x;
                        int nz = cz + offset.z;
                        var next = new IntVec3(nx, 0, nz);
                        if (!next.InBounds(map)) continue;
                        int nIdx = nz * width + nx;
                        if (stamps[nIdx] == stamp || !MatchesStartComp(compGrid[nIdx]) || !Allowed(next)) continue;
                        if (offset.x != 0 && offset.z != 0
                            && (PathUtility.BlocksDiagonalMovement(nx, cz, ctx, parms.canBashFences)
                                || PathUtility.BlocksDiagonalMovement(cx, nz, ctx, parms.canBashFences)))
                            continue;
                        stamps[nIdx] = stamp;
                        HeapPush(nIdx, Math.Max(Math.Abs(nx - goalCell.x), Math.Abs(nz - goalCell.z)));
                    }
                }
                return false;

                void HeapPush(int cellIndex, int priority)
                {
                    int pos = heapSize++;
                    while (pos > 0)
                    {
                        int parent = (pos - 1) >> 1;
                        if (heapDist[parent] <= priority) break;
                        heapCells[pos] = heapCells[parent];
                        heapDist[pos] = heapDist[parent];
                        pos = parent;
                    }
                    heapCells[pos] = cellIndex;
                    heapDist[pos] = priority;
                }

                int HeapPop()
                {
                    int result = heapCells[0];
                    int lastIdx = --heapSize;
                    if (lastIdx > 0)
                    {
                        int movingCell = heapCells[lastIdx];
                        int movingKey = heapDist[lastIdx];
                        int pos = 0;
                        while (true)
                        {
                            int left = (pos << 1) + 1;
                            if (left >= lastIdx) break;
                            int right = left + 1;
                            int best = (right < lastIdx && heapDist[right] < heapDist[left]) ? right : left;
                            if (movingKey <= heapDist[best]) break;
                            heapCells[pos] = heapCells[best];
                            heapDist[pos] = heapDist[best];
                            pos = best;
                        }
                        heapCells[pos] = movingCell;
                        heapDist[pos] = movingKey;
                    }
                    return result;
                }
            }
            finally
            {
                if (ownBuffers)
                    component.searchActive = false;
            }

            bool Allowed(IntVec3 c)
            {
                if (!c.InBounds(map) || !grid.Walkable(c)) return false;
                var door = c.GetDoor(map);
                if (door != null && parms.mode != TraverseMode.PassDoors)
                {
                    if (door.IsForbiddenToPass(pawn)) return false;
                    if (door.BlocksPawn(pawn) && !door.CanPhysicallyPass(pawn)) return false;
                    if (parms.mode == TraverseMode.NoPassClosedDoors || parms.mode == TraverseMode.NoPassClosedDoorsOrWater)
                        if (!door.FreePassage) return false;
                }
                if (parms.mode == TraverseMode.NoPassClosedDoorsOrWater && c.GetTerrain(map).IsWater) return false;
                var region = c.GetRegion(map);
                return region == null || region.Allows(parms, false);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetPathContext))]
    public static class EtherPawnContextPatch
    {
        public static bool Prefix(Pawn __instance, ref PathingContext __result)
        { var c = EtherMovement.Component(__instance); if (c == null) return true; __result = c.Context; return false; }
    }
    [HarmonyPatch(typeof(Pathing), nameof(Pathing.For), new[] { typeof(TraverseParms) })]
    public static class EtherTraverseContextPatch
    {
        public static bool Prefix(TraverseParms parms, Map ___map, ref PathingContext __result)
        { var pawn = parms.pawn ?? EtherMovement.startPathPawn; var c = EtherMovement.Component(pawn); if (c == null || pawn.Map != ___map) return true; __result = c.Context; return false; }
    }
    [HarmonyPatch(typeof(Pathing), nameof(Pathing.RecalculatePerceivedPathCostAt))]
    public static class EtherTerrainChangedPatch
    { public static void Postfix(Map ___map, IntVec3 c) => ___map.GetComponent<MapComponent_EtherMovement>()?.Refresh(c); }
    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.StartPath))]
    public static class EtherStartPathPatch
    {
        public static void Prefix(Pawn ___pawn, out Pawn __state) { __state = EtherMovement.startPathPawn; EtherMovement.startPathPawn = ___pawn; }
        public static void Finalizer(Pawn __state) { EtherMovement.startPathPawn = __state; }
    }
    [HarmonyPatch(typeof(Reachability), nameof(Reachability.CanReach), new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(PathEndMode), typeof(TraverseParms) })]
    public static class EtherReachabilityPatch
    {
        public static bool Prefix(Map ___map, IntVec3 start, LocalTargetInfo dest, PathEndMode peMode, TraverseParms traverseParams, ref bool __result, out bool __state)
        {
            __state = false;
            var pawn = traverseParams.pawn ?? EtherMovement.startPathPawn;
            if (!(pawn is Pawn_EtherServant) || pawn.Map != ___map || !start.InBounds(___map)) return true;
            // Native region traversal assumes every walkable start has a region;
            // exposed Space deliberately has none. Keep its null-region error out
            // of the ordinary region fast path.
            if (!EtherPathGrid.IsOpenSpace(___map.terrainGrid.TerrainAt(start))) return true;
            __state = true;
            __result = EtherMovement.CanReach(pawn, start, dest, peMode, traverseParams);
            return false;
        }
        public static void Postfix(Map ___map, IntVec3 start, LocalTargetInfo dest, PathEndMode peMode, TraverseParms traverseParams, ref bool __result, bool __state)
        {
            if (__result || __state) return;
            var pawn = traverseParams.pawn ?? EtherMovement.startPathPawn;
            if (!(pawn is Pawn_EtherServant) || pawn.Map != ___map) return;
            __result = EtherMovement.CanReach(pawn, start, dest, peMode, traverseParams);
        }
    }
    [HarmonyPatch(typeof(PathFinder), nameof(PathFinder.CreateRequest), new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(IntVec3?), typeof(TraverseParms), typeof(PathFinderCostTuning?), typeof(PathEndMode), typeof(Pawn), typeof(PathRequest.IPathGridCustomizer) })]
    public static class EtherRequestPatch
    {
        public static void Postfix(PathRequest __result)
        { var c = EtherMovement.Component(__result.pawn); if (c != null) __result.customizer = c.Wrap(__result.customizer); }
    }
    [HarmonyPatch(typeof(PathFinderMapData), nameof(PathFinderMapData.ParameterizeGridJob))]
    public static class EtherGridJobPatch
    {
        public static void Postfix(PathRequest request, ref PathGridJob job)
        { var c = EtherMovement.Component(request.pawn); if (c != null) job.pathGridDirect = c.Context.pathGrid.Grid_Unsafe.AsReadOnly(); }
    }
    // These are adjacent native calls on the scheduling thread. The handoff is
    // one-shot and every request (including normal pawns) replaces the marker.
    [HarmonyPatch(typeof(PathFinder), "ParameterizePathJob")]
    public static class EtherPrepareConnectivityPatch
    {
        public static void Postfix(PathRequest request) { EtherMovement.preparedJob = EtherMovement.Component(request.pawn); }
        public static void Finalizer(Exception __exception) { if (__exception != null) EtherMovement.preparedJob = null; }
    }
    [HarmonyPatch(typeof(PathFinderMapData), nameof(PathFinderMapData.ParameterizePathJob))]
    public static class EtherConnectivityPatch
    {
        public static void Postfix(Map ___map, ref PathFinderJob job)
        {
            var c = EtherMovement.preparedJob; EtherMovement.preparedJob = null;
            if (c != null && c.map == ___map) job.connectivity = c.Connections;
        }
        public static void Finalizer() { EtherMovement.preparedJob = null; }
    }
}
