using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Conditions
{
    public class GameCondition_DemonAssault : GameCondition
    {
        public struct PendingFireStrike : IExposable
        {
            public IntVec3 cell;
            public int executeTick;
            public int tier;

            public void ExposeData()
            {
                Scribe_Values.Look(ref cell, "cell");
                Scribe_Values.Look(ref executeTick, "executeTick");
                Scribe_Values.Look(ref tier, "tier");
            }
        }

        public const int DefaultSummoningDurationTicks = 1800; // ~30s prep window before demons emerge
        public const int FireStrikeTelegraphTicks = 120;       // 2s ground telegraph before impact
        public const int MinEventSpawnPoints = 42000;          // 1 Lesser Demon (cp=1400 * 30)
        public const int MaxEventSpawnPoints = 350000;

        public IntVec2 centerLocation;
        public IntVec2 edgeLocation;
        private List<IntVec3> summoningCircle = new List<IntVec3>();
        private int summoningDuration = DefaultSummoningDurationTicks;
        private int nextBlackLightning = DefaultSummoningDurationTicks;
        public LookTargets lookTarget;
        private int areaRadius = 4;
        private bool initialized = false;
        private bool disabled = false;
        private bool endedByRift = false;
        public List<Pawn> spawnedThings;
        private int nextEventTick = 0;
        private int ticksBetweenEvents = 1200;
        private bool doEventAction = false;
        private float wealth = 0;
        private float wealthMultiplier = 1f;
        private float storytellerThreat = 1f;
        private int eventDifficulty = 1;
        private int minPointsForSpawn = MinEventSpawnPoints;
        private int eventSpawnPoints = MinEventSpawnPoints;
        private Building rift;
        private GameCondition ownVolcanicWinter;
        private GameCondition ownDarkClouds;
        private List<PendingFireStrike> pendingStrikes = new List<PendingFireStrike>();

        public Building Rift => rift;
        public int SummoningDuration => summoningDuration;
        public int TicksBetweenEvents => ticksBetweenEvents;
        public int PendingStrikeCount => pendingStrikes?.Count ?? 0;

        public bool MatchesRift(Building candidate)
            => candidate != null && (rift == candidate || (rift == null && candidate.Position == centerLocation.ToIntVec3));

        public void NotifyRiftDestroyed()
        {
            if (endedByRift || this.Expired) return;
            endedByRift = true;
            rift = null;
            pendingStrikes?.Clear();

            if (spawnedThings != null)
            {
                for (int i = 0; i < spawnedThings.Count; i++)
                {
                    DemonWeaknessUtility.WeakenDemonOnRiftCollapse(spawnedThings[i]);
                }
            }
            if (this.SingleMap != null)
            {
                string msg = "TM_InfernalRiftClosed".CanTranslate()
                    ? "TM_InfernalRiftClosed".Translate().ToString()
                    : "The infernal rift has collapsed! The firestorm ends and remaining demons are stunned and weakened.";
                Messages.Message(msg, new TargetInfo(centerLocation.ToIntVec3, this.SingleMap), MessageTypeDefOf.PositiveEvent);
            }
            this.End();
        }

        public override void GameConditionTick()
        {
            base.GameConditionTick();
            if (this.SingleMap == null) return;

            if (!initialized)
            {
                initialized = true;
                if (summoningCircle != null && summoningCircle.Count > 0)
                {
                    TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_SummoningCircle, summoningCircle[0].ToVector3Shifted(), this.SingleMap, 3.2f, 2f, 1f, 2f, 0, 0, 0, Rand.Range(0, 360));
                }
            }

            if (summoningDuration > 0)
            {
                summoningDuration--;
                DoSummoningCircle();
                if (summoningDuration == 0)
                {
                    SpawnDemons();
                }
            }

            ProcessPendingStrikes();

            int tick = Find.TickManager.TicksGame;
            if (tick % 60 == 0)
            {
                if (spawnedThings != null && summoningDuration <= 0)
                {
                    bool anySpawnedThingsRemaining = spawnedThings.Any(p => !p.DestroyedOrNull() && !p.Dead && !p.Downed);
                    if (!anySpawnedThingsRemaining && (rift == null || rift.Destroyed))
                    {
                        this.End();
                        return;
                    }
                }
            }

            if (doEventAction && summoningDuration <= 0 && (rift == null || !rift.Destroyed) && tick >= nextEventTick)
            {
                nextEventTick = tick + Math.Max(180, ticksBetweenEvents);
                QueueTelegraphedStrike();
            }
        }

        private void QueueTelegraphedStrike()
        {
            if (this.SingleMap == null) return;
            IntVec3 target = PickFairStrikeCell();
            if (!target.IsValid || !target.InBoundsWithNullCheck(this.SingleMap) || target.DistanceToEdge(this.SingleMap) <= 6 || target.Roofed(this.SingleMap))
            {
                return;
            }
            int tier = 0;
            if (eventDifficulty > 2 && Rand.Chance(0.15f)) tier = 2;
            else if (eventDifficulty > 1 && Rand.Chance(0.25f)) tier = 1;

            pendingStrikes ??= new List<PendingFireStrike>();
            pendingStrikes.Add(new PendingFireStrike
            {
                cell = target,
                executeTick = Find.TickManager.TicksGame + FireStrikeTelegraphTicks,
                tier = tier
            });
            TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_SummoningCircle, target.ToVector3Shifted(), this.SingleMap, tier >= 2 ? 2.4f : 1.7f, 0.2f, 1.6f, 0.25f, 90, 0f, 0f, Rand.Range(0, 360));
        }

        private void ProcessPendingStrikes()
        {
            if (pendingStrikes == null || pendingStrikes.Count == 0 || this.SingleMap == null) return;
            int now = Find.TickManager.TicksGame;
            for (int i = pendingStrikes.Count - 1; i >= 0; i--)
            {
                PendingFireStrike strike = pendingStrikes[i];
                if (now < strike.executeTick) continue;
                pendingStrikes.RemoveAt(i);
                if (!strike.cell.IsValid || !strike.cell.InBoundsWithNullCheck(this.SingleMap) || strike.cell.Roofed(this.SingleMap)) continue;
                ThingDef stormDef = strike.tier >= 2
                    ? TorannMagicDefOf.TM_Firestorm_Large
                    : strike.tier == 1
                        ? TorannMagicDefOf.TM_Firestorm_Small
                        : TorannMagicDefOf.TM_Firestorm_Tiny;
                if (stormDef != null)
                {
                    SkyfallerMaker.SpawnSkyfaller(stormDef, strike.cell, this.SingleMap);
                }
            }
        }

        private IntVec3 PickFairStrikeCell()
        {
            if (this.SingleMap == null) return IntVec3.Invalid;
            // Anchor strikes loosely near the active rift or open ground near colonists (no sniping random solar panels/crops across the map).
            IntVec3 anchor = rift != null && !rift.Destroyed
                ? rift.Position
                : centerLocation.ToIntVec3;

            if (Rand.Chance(0.55f) && this.SingleMap.mapPawns?.FreeColonistsSpawnedCount > 0)
            {
                Pawn colonist = this.SingleMap.mapPawns.FreeColonistsSpawned.Where(p => p != null && !p.Dead && !p.Position.Roofed(this.SingleMap)).RandomElementWithFallback();
                if (colonist != null)
                {
                    anchor = colonist.Position;
                    int scatter = Math.Max(4, 10 - eventDifficulty);
                    return new IntVec3(
                        Mathf.Clamp(anchor.x + Rand.Range(-scatter, scatter), 8, this.SingleMap.Size.x - 9),
                        0,
                        Mathf.Clamp(anchor.z + Rand.Range(-scatter, scatter), 8, this.SingleMap.Size.z - 9));
                }
            }
            return new IntVec3(
                Mathf.Clamp(anchor.x + Rand.Range(-16, 16), 8, this.SingleMap.Size.x - 9),
                0,
                Mathf.Clamp(anchor.z + Rand.Range(-16, 16), 8, this.SingleMap.Size.z - 9));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look<Pawn>(ref this.spawnedThings, "spawnedThings", LookMode.Reference);
            Scribe_Collections.Look(ref this.pendingStrikes, "TM_pendingFireStrikes", LookMode.Deep);
            Scribe_References.Look(ref this.rift, "TM_infernalRift");
            Scribe_References.Look(ref this.ownVolcanicWinter, "TM_ownVolcanicWinter");
            Scribe_References.Look(ref this.ownDarkClouds, "TM_ownDarkClouds");
            Scribe_Values.Look<bool>(ref this.initialized, "initialized", true, false);
            Scribe_Values.Look<bool>(ref this.endedByRift, "TM_endedByRift", false, false);
            Scribe_Values.Look<IntVec2>(ref this.centerLocation, "centerLocation", default(IntVec2), false);
            Scribe_Values.Look<IntVec2>(ref this.edgeLocation, "edgeLocation", default(IntVec2), false);
            Scribe_Values.Look<bool>(ref this.disabled, "disabled", false, false);
            Scribe_Values.Look<bool>(ref this.doEventAction, "doEventAction", false, false);
            Scribe_Values.Look<int>(ref this.eventDifficulty, "eventDifficulty", 1, false);
            Scribe_Values.Look<int>(ref this.eventSpawnPoints, "eventSpawnPoints", 0, false);
            Scribe_Values.Look<int>(ref this.ticksBetweenEvents, "ticksBetweenEvents", 1200, false);
            Scribe_Values.Look<int>(ref this.nextEventTick, "nextEventTick", 0, false);
            Scribe_Values.Look<int>(ref this.summoningDuration, "summoningDuration", DefaultSummoningDurationTicks, false);
            Scribe_Collections.Look<IntVec3>(ref this.summoningCircle, "summoningCircle", LookMode.Value);
            pendingStrikes ??= new List<PendingFireStrike>();
        }

        public override void Init()
        {
            base.Init();
            this.disabled = false;
            this.endedByRift = false;
            this.pendingStrikes ??= new List<PendingFireStrike>();
            this.FindGoodEdgeLocation();
            lookTarget = new LookTargets(centerLocation.ToIntVec3, this.SingleMap);
            this.CalculateDifficultyModifiers();
            this.SetEventParameters();
            this.summoningCircle = GenRadial.RadialCellsAround(this.centerLocation.ToIntVec3, 5, false).ToList();
            this.summoningDuration = DefaultSummoningDurationTicks;
            this.nextBlackLightning = DefaultSummoningDurationTicks;
            SpawnInfernalRift();
            InitializeVolcanicWinter();
            if (eventDifficulty >= 2)
            {
                InitializeDeathSkies();
            }
        }

        private void SpawnInfernalRift()
        {
            if (this.SingleMap == null) return;
            ThingDef riftDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_InfernalRift");
            if (riftDef == null) return;
            IntVec3 pos = centerLocation.ToIntVec3;
            if (!pos.InBoundsWithNullCheck(this.SingleMap)) return;
            Building b = ThingMaker.MakeThing(riftDef) as Building;
            if (b == null) return;
            Faction faction = IncidentWorker_DemonAssault.ResolveDemonFaction();
            rift = (Building)GenSpawn.Spawn(b, pos, this.SingleMap, Rot4.North, WipeMode.Vanish, false);
            if (faction != null)
            {
                rift.SetFaction(faction, null);
            }
            lookTarget = new LookTargets(rift);
        }

        private void InitializeVolcanicWinter()
        {
            int duration = Mathf.RoundToInt(this.Duration);
            ownVolcanicWinter = GameConditionMaker.MakeCondition(GameConditionDefOf.VolcanicWinter, duration);
            this.gameConditionManager.RegisterCondition(ownVolcanicWinter);
        }

        private void InitializeDeathSkies()
        {
            int duration = Mathf.RoundToInt(this.Duration);
            ownDarkClouds = GameConditionMaker.MakeCondition(TorannMagicDefOf.DarkClouds, duration);
            this.gameConditionManager.RegisterCondition(ownDarkClouds);
        }

        public static int ComputeStrikeIntervalTicks(int durationTicks, int difficulty)
        {
            int totalStrikes = Math.Max(8, 12 + 4 * Math.Max(1, difficulty));
            return Math.Max(360, Mathf.RoundToInt((float)durationTicks / totalStrikes));
        }

        private void SetEventParameters()
        {
            int pts = (int)(Rand.Range(0.55f, 0.75f) * wealth * wealthMultiplier * storytellerThreat);
            pts += 32000 * eventDifficulty;
            eventSpawnPoints = Mathf.Clamp(pts, MinEventSpawnPoints, MaxEventSpawnPoints);

            if (eventDifficulty > 0)
            {
                this.doEventAction = true;
                this.ticksBetweenEvents = ComputeStrikeIntervalTicks(this.Duration, eventDifficulty);
                this.nextEventTick = Find.TickManager.TicksGame + DefaultSummoningDurationTicks + 240;
            }
        }

        private void DoSummoningCircle()
        {
            if (summoningCircle == null || summoningCircle.Count == 0 || this.SingleMap == null) return;
            if (Find.TickManager.TicksGame % 6 == 0)
            {
                IntVec3 randomCircleCell = this.summoningCircle.RandomElement();
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Demon_Flame, randomCircleCell.ToVector3Shifted(), this.SingleMap, Rand.Range(.5f, .9f), Rand.Range(.2f, .3f), .05f, Rand.Range(.2f, .4f), Rand.Range(-400, 400), Rand.Range(.8f, 1.2f) * (randomCircleCell - this.centerLocation.ToIntVec3).LengthHorizontal, (Quaternion.AngleAxis(90, Vector3.up) * TM_Calc.GetVector(randomCircleCell.ToVector3Shifted(), this.centerLocation.ToIntVec3.ToVector3Shifted())).ToAngleFlat(), Rand.Range(0, 359));
            }
            if (this.nextBlackLightning > this.summoningDuration)
            {
                DoLightningStrike();
                this.nextBlackLightning = this.summoningDuration - Rand.Range(90, 150);
            }
        }

        public void SpawnDemons()
        {
            int ptsForDemon = (int)(TorannMagicDefOf.TM_Demon.combatPower * 30);
            int ptsForLesserDemon = (int)(TorannMagicDefOf.TM_LesserDemon.combatPower * 30);
            minPointsForSpawn = ptsForLesserDemon;
            float chanceForDemon = Mathf.Clamp(0.18f * eventDifficulty, 0.15f, 0.50f);
            this.spawnedThings = new List<Pawn>();
            spawnedThings.Clear();

            Faction faction = IncidentWorker_DemonAssault.ResolveDemonFaction();
            if (faction != null && !faction.HostileTo(Faction.OfPlayer))
            {
                faction.TryAffectGoodwillWith(Faction.OfPlayerSilentFail, -200, false, false, null, null);
            }

            int maxDemons = 2 + eventDifficulty * 2;
            while (eventSpawnPoints >= minPointsForSpawn && spawnedThings.Count < maxDemons)
            {
                AbilityUser.SpawnThings spawnables = new SpawnThings();
                if (Rand.Chance(chanceForDemon) && eventSpawnPoints >= ptsForDemon)
                {
                    spawnables.def = TorannMagicDefOf.TM_DemonR;
                    spawnables.kindDef = TorannMagicDefOf.TM_Demon;
                }
                else
                {
                    spawnables.def = TorannMagicDefOf.TM_LesserDemonR;
                    spawnables.kindDef = TorannMagicDefOf.TM_LesserDemon;
                }
                spawnables.temporary = false;
                eventSpawnPoints -= (int)(spawnables.kindDef.combatPower * 30);

                Pawn spawned = TM_Action.SingleSpawnLoop(null, spawnables, summoningCircle.RandomElement(), this.SingleMap, 0, false, false, faction) as Pawn;
                if (spawned != null) spawnedThings.Add(spawned);
            }
        }

        public override void End()
        {
            pendingStrikes?.Clear();
            // When collapsed early by destroying the rift, demons stay stunned & weakened so players can finish/loot them.
            if (!endedByRift && spawnedThings != null)
            {
                for (int i = 0; i < spawnedThings.Count; i++)
                {
                    Pawn p = spawnedThings[i];
                    if (!p.DestroyedOrNull() && !p.Dead && !p.Downed)
                    {
                        if (p.Map != null)
                        {
                            p.Map.weatherManager.eventHandler.AddEvent(new TM_WeatherEvent_MeshFlash(p.Map, p.Position, TM_MatPool.redLightning));
                        }
                        p.Destroy(DestroyMode.Vanish);
                    }
                }
            }
            if (!endedByRift && rift != null && !rift.Destroyed)
            {
                rift.Destroy(DestroyMode.Vanish);
                rift = null;
            }
            // Only end weather conditions created by THIS assault (never touch unrelated VolcanicWinter / DarkClouds!).
            if (ownDarkClouds != null && !ownDarkClouds.Expired)
            {
                ownDarkClouds.End();
                ownDarkClouds = null;
            }
            if (ownVolcanicWinter != null && !ownVolcanicWinter.Expired)
            {
                ownVolcanicWinter.End();
                ownVolcanicWinter = null;
            }
            if (this.SingleMap != null)
            {
                MagicMapComponent mmc = this.SingleMap.GetComponent<MagicMapComponent>();
                if (mmc != null)
                {
                    mmc.allowAllIncidents = false;
                }
            }
            base.End();
        }

        public void DoLightningStrike()
        {
            if (summoningCircle == null || summoningCircle.Count == 0 || this.SingleMap == null) return;
            this.SingleMap.weatherManager.eventHandler.AddEvent(new TM_WeatherEvent_MeshFlash(this.SingleMap, this.summoningCircle.RandomElement(), TM_MatPool.redLightning));
        }

        private float MinDistanceToColonists(IntVec2 candidate)
        {
            var colonists = this.SingleMap?.mapPawns?.FreeColonistsSpawned;
            if (colonists == null || colonists.Count == 0) return float.MaxValue;
            float best = float.MaxValue;
            IntVec3 c = candidate.ToIntVec3;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn p = colonists[i];
                if (p == null || p.Dead) continue;
                float d = (p.Position - c).LengthHorizontalSquared;
                if (d < best) best = d;
            }
            return best;
        }

        private void FindGoodEdgeLocation()
        {
            if (this.SingleMap.Size.x <= 32 || this.SingleMap.Size.z <= 32)
            {
                throw new Exception("Map too small for a demon assault");
            }
            bool found = false;
            float bestDistSq = -1f;
            IntVec2 bestLoc = default;
            for (int i = 0; i < 24; i++)
            {
                int xVar, zVar;
                if (Rand.Chance(0.5f))
                {
                    xVar = Rand.Range(8, this.SingleMap.Size.x - 8);
                    zVar = Rand.Chance(0.5f) ? Rand.Range(8, 16) : Rand.Range(this.SingleMap.Size.z - 16, this.SingleMap.Size.z - 8);
                }
                else
                {
                    xVar = Rand.Chance(0.5f) ? Rand.Range(8, 16) : Rand.Range(this.SingleMap.Size.x - 16, this.SingleMap.Size.x - 8);
                    zVar = Rand.Range(8, this.SingleMap.Size.z - 8);
                }
                IntVec2 candidate = new IntVec2(xVar, zVar);
                if (IsGoodCenterLocation(candidate))
                {
                    float distSq = MinDistanceToColonists(candidate);
                    if (distSq > bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestLoc = candidate;
                        found = true;
                    }
                }
            }
            if (found)
            {
                this.edgeLocation = bestLoc;
                this.centerLocation = bestLoc;
            }
            else
            {
                FindGoodCenterLocation();
            }
        }

        private void FindGoodCenterLocation()
        {
            if (this.SingleMap.Size.x <= 16 || this.SingleMap.Size.z <= 16)
            {
                throw new Exception("Map too small for a demon assault");
            }
            float bestDistSq = -1f;
            IntVec2 bestLoc = new IntVec2(this.SingleMap.Size.x / 2, this.SingleMap.Size.z / 2);
            for (int i = 0; i < 20; i++)
            {
                IntVec2 candidate = new IntVec2(Rand.Range(8, this.SingleMap.Size.x - 8), Rand.Range(8, this.SingleMap.Size.z - 8));
                if (IsGoodCenterLocation(candidate))
                {
                    float distSq = MinDistanceToColonists(candidate);
                    if (distSq > bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestLoc = candidate;
                    }
                }
            }
            this.centerLocation = bestLoc;
        }

        private bool IsGoodLocationForSpawn(IntVec3 loc)
        {
            return loc.InBoundsWithNullCheck(base.SingleMap) && !loc.Roofed(base.SingleMap) && loc.Standable(base.SingleMap) && loc.IsValid && !loc.Fogged(base.SingleMap) && loc.Walkable(base.SingleMap);
        }

        private bool IsGoodCenterLocation(IntVec2 loc)
        {
            int num = 0;
            int num2 = (int)(3.14159274f * (float)this.areaRadius * (float)this.areaRadius / 2f);
            foreach (IntVec3 current in this.GetPotentiallyAffectedCells(loc))
            {
                if (this.IsGoodLocationForSpawn(current))
                {
                    num++;
                }
                if (num >= num2)
                {
                    break;
                }
            }
            return num >= num2 && IsGoodLocationForSpawn(loc.ToIntVec3);
        }

        [DebuggerHidden]
        private IEnumerable<IntVec3> GetPotentiallyAffectedCells(IntVec2 center)
        {
            for (int x = center.x - this.areaRadius; x <= center.x + this.areaRadius; x++)
            {
                for (int z = center.z - this.areaRadius; z <= center.z + this.areaRadius; z++)
                {
                    if ((center.x - x) * (center.x - x) + (center.z - z) * (center.z - z) <= this.areaRadius * this.areaRadius)
                    {
                        yield return new IntVec3(x, 0, z);
                    }
                }
            }
        }

        public void CalculateDifficultyModifiers()
        {
            wealthMultiplier = 0.7f;
            wealth = this.SingleMap.PlayerWealthForStoryteller;
            if (wealth > 20000) wealthMultiplier = 0.8f;
            if (wealth > 50000) wealthMultiplier = 1f;
            if (wealth > 100000) wealthMultiplier = 1.15f;
            if (wealth > 250000) wealthMultiplier = 1.3f;
            if (wealth > 500000) wealthMultiplier = 1.5f;
            storytellerThreat = Mathf.Max(Find.Storyteller.difficulty.threatScale, 1f);
            eventDifficulty = Mathf.RoundToInt(ModOptions.Settings.Instance.demonAssaultChallenge);
        }
    }
}
