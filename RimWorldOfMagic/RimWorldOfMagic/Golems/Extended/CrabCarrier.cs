using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    public enum CarrierMode { Auto, Docked, Launched }

    public class CompProperties_CrabCarrier : CompProperties
    {
        public string upgradeDef = "TM_Crab_Carrier";
        public string runesUpgradeDef = "TM_Crab_WingRunes";
        public int baseCapacity = 1;            // + 1 per carrier level: 2/3/4/5
        public float launchRadius = 28f;        // hostiles this close to the crab launch the wing
        public int calmTicks = 600;             // no threat for this long: the wing docks again
        public float dockDistance = 4.5f;
        public float rechargePerPulse = 15f;    // per docked sphere, every 250 ticks, paid by the crab
        public float healPerPulse = 3f;         // injury healing per docked sphere, every 250 ticks (free)
        public float reserveFraction = 0.25f;
        public int rebuildBlocks = 25;          // stone blocks per rebuilt sphere
        public int rebuildSilver = 25;
        public float runesDamagePerLevel = 0.15f;
        public float runesSpeedPerLevel = 0.15f;
        public float assistRadius = 5f;         // golemancer must stand this close for assembly to progress
        public List<string> buildableSpheres = new List<string> { "TM_MagicSphere_Workstation", "TM_WardSphere_Workstation", "TM_ManaSphere_Workstation" };
        public CompProperties_CrabCarrier()
        {
            compClass = typeof(CompCrabCarrier);
        }
    }

    // Carrier carapace: the crab holds a wing of sphere golems. Docked spheres ride inside the crab (caravans too),
    // recharge and heal. Hostiles near the crab launch them; when calm they fly back in. Launched spheres guard the
    // crab instead of the golemancer. Dead wing spheres are picked up and rebuilt; new ones can be assembled.
    public class CompCrabCarrier : ThingComp, IThingHolder
    {
        private static Game trackedGame;
        private static readonly List<CompCrabCarrier> all = new List<CompCrabCarrier>();
        private static readonly Dictionary<int, CompCrabCarrier> bySphereId = new Dictionary<int, CompCrabCarrier>();
        private static readonly HashSet<ThingDef> carrierPawnDefs = new HashSet<ThingDef>();
        private static readonly Dictionary<ThingDef, int> tmpNeed = new Dictionary<ThingDef, int>();

        private ThingOwner<Pawn> dock;
        private List<Pawn> wing = new List<Pawn>();
        private CarrierMode mode = CarrierMode.Auto;
        private int lastThreatTick = -99999;
        private int lastPulseTick = -99999;
        private int cachedLevel = -1;
        private int cachedRunesLevel = -1;
        private int cachedLevelsTick = -99999;
        private CompGolem cachedGolem;
        // sphere assembly
        private ThingDef buildDef;
        private ThingDef buildStuff;
        private float buildProgress;
        private List<Thing> pending = new List<Thing>();   // assembled workstations whose golem joins the wing on activation

        public CompProperties_CrabCarrier Props => (CompProperties_CrabCarrier)props;
        private Pawn Crab => parent as Pawn;

        private static void EnsureGameScope()
        {
            Game game = Current.Game;
            if (ReferenceEquals(game, trackedGame)) return;
            trackedGame = game;
            all.Clear();
            bySphereId.Clear();
            carrierPawnDefs.Clear();
        }

        internal static bool HasAnyCarrier
        {
            get
            {
                EnsureGameScope();
                return all.Count > 0;
            }
        }

        internal static bool IsCarrierPawnDef(ThingDef def)
        {
            if (def == null) return false;
            EnsureGameScope();
            return carrierPawnDefs.Contains(def);
        }

        private void RegisterSelf()
        {
            EnsureGameScope();
            if (!all.Contains(this)) all.Add(this);
            if (parent?.def != null) carrierPawnDefs.Add(parent.def);
            IndexWing();
        }

        private void UnregisterSelf()
        {
            EnsureGameScope();
            UnindexWing();
            all.Remove(this);
        }

        private void IndexWing()
        {
            if (wing == null) return;
            for (int i = 0; i < wing.Count; i++)
            {
                Pawn p = wing[i];
                if (p != null) bySphereId[p.thingIDNumber] = this;
            }
        }

        private void UnindexWing()
        {
            if (wing == null) return;
            for (int i = 0; i < wing.Count; i++)
            {
                Pawn p = wing[i];
                if (p != null && bySphereId.TryGetValue(p.thingIDNumber, out CompCrabCarrier cur) && cur == this)
                    bySphereId.Remove(p.thingIDNumber);
            }
        }

        private CompGolem GolemComp => cachedGolem ??= parent?.TryGetComp<CompGolem>();

        private void RefreshLevels()
        {
            Pawn crab = Crab;
            cachedLevel = crab == null ? 0 : SphereUtil.UpgradeLevel(crab, Props.upgradeDef);
            cachedRunesLevel = crab == null ? 0 : SphereUtil.UpgradeLevel(crab, Props.runesUpgradeDef);
            cachedLevelsTick = Find.TickManager?.TicksGame ?? 0;
        }

        private int CachedLevel
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (cachedLevel < 0 || now < cachedLevelsTick || now - cachedLevelsTick >= 250)
                    RefreshLevels();
                return cachedLevel;
            }
        }

        private int CachedRunesLevel
        {
            get
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                if (cachedRunesLevel < 0 || now < cachedLevelsTick || now - cachedLevelsTick >= 250)
                    RefreshLevels();
                return cachedRunesLevel;
            }
        }

        public int Level
        {
            get
            {
                RefreshLevels();
                return cachedLevel;
            }
        }
        public bool Active => CachedLevel > 0;
        public int Capacity => Active ? Props.baseCapacity + CachedLevel : 0;
        public int RunesLevel => CachedRunesLevel;
        public int DockedCount => dock?.Count ?? 0;
        // wing slots in use: members, spheres waiting for activation, and the one being assembled
        public int Reserved => wing.Count + pending.Count + (buildDef != null ? 1 : 0);
        public ThingDef BuildDef => buildDef;

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);
            dock = new ThingOwner<Pawn>(this);
            RegisterSelf();
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            cachedGolem = null;
            cachedLevel = -1;
            cachedRunesLevel = -1;
            RegisterSelf();
        }

        // A charged carrier crab would refill its docked charging spheres, so charging spheres leave it alone
        public static bool CarriesChargingSphere(Pawn crab)
        {
            List<Pawn> spheres = crab?.TryGetComp<CompCrabCarrier>()?.wing;
            if (spheres == null) return false;
            for (int i = 0; i < spheres.Count; i++)
                if (CompChargingSphere.IsCharging(spheres[i])) return true;
            return false;
        }

        public static CompCrabCarrier CarrierOf(Pawn sphere)
        {
            if (sphere == null) return null;
            EnsureGameScope();
            if (!bySphereId.TryGetValue(sphere.thingIDNumber, out CompCrabCarrier c)) return null;
            if (c?.parent == null || c.parent.Discarded || c.wing == null || !c.wing.Contains(sphere))
            {
                bySphereId.Remove(sphere.thingIDNumber);
                return null;
            }
            return c;
        }

        internal bool HasDeadWingSphere()
        {
            for (int i = 0; i < wing.Count; i++)
            {
                Pawn p = wing[i];
                if (p != null && p.Dead && p.Corpse != null && !p.Corpse.Destroyed) return true;
            }
            return false;
        }

        // The crab a wing sphere guards, if it is here; otherwise null
        public static Pawn AnchorFor(Pawn sphere)
        {
            CompCrabCarrier c = CarrierOf(sphere);
            if (c == null || !c.Active) return null;
            Pawn crab = c.Crab;
            if (crab == null || crab.Dead || !crab.Spawned || crab.Map != sphere.Map) return null;
            return crab;
        }

        public static float WingDamageFactor(Pawn sphere)
        {
            CompCrabCarrier c = CarrierOf(sphere);
            return c == null || !c.Active ? 1f : 1f + c.Props.runesDamagePerLevel * c.RunesLevel;
        }

        public static float WingSpeedFactor(Pawn sphere)
        {
            CompCrabCarrier c = CarrierOf(sphere);
            return c == null || !c.Active ? 1f : 1f + c.Props.runesSpeedPerLevel * c.RunesLevel;
        }

        // IThingHolder: joined into the pawn's holder tree by CarrierHolderPatch
        IThingHolder IThingHolder.ParentHolder => parent as IThingHolder;
        public ThingOwner GetDirectlyHeldThings() => dock;
        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, dock);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref dock, "carrierDock", this);
            Scribe_Collections.Look(ref wing, "carrierWing", LookMode.Reference);
            Scribe_Values.Look(ref mode, "carrierMode", CarrierMode.Auto);
            Scribe_Values.Look(ref lastThreatTick, "carrierThreatTick", -99999);
            Scribe_Defs.Look(ref buildDef, "carrierBuildDef");
            Scribe_Defs.Look(ref buildStuff, "carrierBuildStuff");
            Scribe_Values.Look(ref buildProgress, "carrierBuildProgress", 0f);
            Scribe_Collections.Look(ref pending, "carrierPending", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pending == null) pending = new List<Thing>();
                pending.RemoveAll(t => t == null);
                if (dock == null) dock = new ThingOwner<Pawn>(this);
                if (wing == null) wing = new List<Pawn>();
                wing.RemoveAll(p => p == null);
                cachedGolem = null;
                cachedLevel = -1;
                cachedRunesLevel = -1;
                lastPulseTick = -99999;
                RegisterSelf();
            }
        }

        // ---------- wing ----------

        public bool CanAssign(Pawn p, out string reason)
        {
            reason = null;
            if (!Active)
            {
                reason = "TM_CarrierNoUpgrade".Translate();
                return false;
            }
            if (!SphereUtil.Is(p) || p.Faction != Faction.OfPlayer || p.Dead)
            {
                reason = "TM_CarrierNotSphere".Translate();
                return false;
            }
            if (wing.Contains(p))
            {
                reason = "TM_CarrierAlready".Translate();
                return false;
            }
            if (CarrierOf(p) != null)
            {
                reason = "TM_CarrierOther".Translate();
                return false;
            }
            if (Reserved >= Capacity)
            {
                reason = "TM_CarrierFull".Translate(Capacity);
                return false;
            }
            return true;
        }

        public void Assign(Pawn p)
        {
            if (!CanAssign(p, out string reason))
            {
                Messages.Message(reason, p, MessageTypeDefOf.RejectInput, false);
                return;
            }
            wing.Add(p);
            EnsureGameScope();
            bySphereId[p.thingIDNumber] = this;
        }

        public void ReleaseAll()
        {
            LaunchAll(false);
            UnindexWing();
            wing.Clear();
        }

        // Puts every docked sphere back on the map next to the crab
        public void LaunchAll(bool fx = true)
        {
            Pawn crab = Crab;
            if (dock == null || dock.Count == 0 || crab == null) return;
            Map map = crab.MapHeld;
            IntVec3 at = crab.PositionHeld;
            if (map == null) return;
            for (int i = dock.Count - 1; i >= 0; i--)
            {
                Pawn p = dock[i];
                if (!dock.TryDrop(p, at, map, ThingPlaceMode.Near, out Thing _))
                    GolemLog.WarnOnce("carrier-drop-" + p.thingIDNumber, "Crab carrier could not launch " + p.LabelShort + "; it stays docked.");
                else if (fx) FleckMaker.ThrowLightningGlow(p.DrawPos, map, 0.9f);
            }
        }

        private bool Dock(Pawn p)
        {
            if (dock.Count >= Capacity) return false;
            Map map = p.Map;
            Vector3 pos = p.DrawPos;
            p.jobs?.StopAll();
            p.pather?.StopDead();
            p.DeSpawnOrDeselect();
            if (!dock.TryAdd(p, false))
            {
                GenSpawn.Spawn(p, Crab.Position, map);
                return false;
            }
            FleckMaker.ThrowLightningGlow(pos, map, 0.6f);
            return true;
        }

        private bool ThreatNear(Pawn crab)
        {
            if (crab.mindState != null && Find.TickManager.TicksGame - crab.mindState.lastHarmTick < 300) return true;
            Map map = crab.Map;
            float rSq = Props.launchRadius * Props.launchRadius;
            IntVec3 pos = crab.Position;
            foreach (IAttackTarget at in map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer))
            {
                Thing t = at?.Thing;
                if (t == null || !t.Spawned || t.Map != map || at.ThreatDisabled(null)) continue;
                if (t is Pawn hp && (hp.Dead || hp.Downed)) continue;
                if ((t.Position - pos).LengthHorizontalSquared > rSq) continue;
                if (t.Position.Fogged(map)) continue;
                return true;
            }
            return false;
        }

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(60)) return;
            try
            {
                Tick60();
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("crab-carrier", "Crab carrier logic failed; the wing stays as it is.", e);
            }
        }

        private void Tick60()
        {
            Pawn crab = Crab;
            if (crab == null || crab.Faction != Faction.OfPlayer) return;
            for (int i = wing.Count - 1; i >= 0; i--)
            {
                Pawn p = wing[i];
                if (p == null || p.Discarded || p.Faction != Faction.OfPlayer
                    || (p.Dead && (p.Corpse == null || p.Corpse.Destroyed)))
                {
                    if (p != null && bySphereId.TryGetValue(p.thingIDNumber, out CompCrabCarrier cur) && cur == this)
                        bySphereId.Remove(p.thingIDNumber);
                    wing.RemoveAt(i);
                }
            }
            if (!crab.Spawned || crab.Dead) return;

            int now = Find.TickManager.TicksGame;
            bool pulse250 = now < lastPulseTick || now - lastPulseTick >= 250;
            if (pulse250)
            {
                lastPulseTick = now;
                RefreshLevels();
            }

            if (!Active)
            {
                if (dock.Count > 0) LaunchAll();
                if (wing.Count > 0)
                {
                    UnindexWing();
                    wing.Clear();
                }
                pending.Clear();
                if (buildDef != null) CancelBuild(false);
                return;
            }

            if (pending.Count > 0) CheckPending();
            if (buildDef != null) TickAssembly(crab);

            if (wing.Count > 0 || dock.Count > 0)
            {
                if (mode == CarrierMode.Auto && ThreatNear(crab)) lastThreatTick = now;
                bool wantOut = mode == CarrierMode.Launched || crab.Downed
                               || (mode == CarrierMode.Auto && now - lastThreatTick < Props.calmTicks);

                if (wantOut)
                {
                    if (dock.Count > 0) LaunchAll();
                }
                else if (wing.Count > 0)
                {
                    float dockSq = Props.dockDistance * Props.dockDistance;
                    IntVec3 cPos = crab.Position;
                    for (int i = 0; i < wing.Count; i++)
                    {
                        Pawn p = wing[i];
                        if (p == null || p.Dead || !p.Spawned || p.Map != crab.Map) continue;
                        if ((p.Position - cPos).LengthHorizontalSquared > dockSq) continue;
                        if (!Dock(p)) break;
                    }
                }
            }

            if (pulse250)
            {
                Recharge(crab);
                TryRebuild(crab);
            }
        }

        private void Recharge(Pawn crab)
        {
            if (dock.Count == 0) return;
            Need_GolemEnergy own = GolemComp?.Energy;
            float available = own == null ? 0f : own.CurLevel - own.MaxLevel * Props.reserveFraction;
            float given = 0f;
            for (int i = 0; i < dock.Count; i++)
            {
                Pawn p = dock[i];
                HealInjuries(p, Props.healPerPulse);
                Need_GolemEnergy e = p.TryGetComp<CompGolem>()?.Energy;
                if (e == null || available <= 1f) continue;
                float give = Math.Min(Props.rechargePerPulse, Math.Min(e.MaxLevel - e.CurLevel, available));
                if (give < 1f) continue;
                e.CurLevel += give;
                available -= give;
                given += give;
            }
            if (given > 0f && own != null) own.CurLevel -= given;
        }

        private static void HealInjuries(Pawn p, float amount)
        {
            List<Hediff> hs = p.health?.hediffSet?.hediffs;
            if (hs == null) return;
            for (int i = hs.Count - 1; i >= 0 && amount > 0f; i--)
            {
                if (!(hs[i] is Hediff_Injury inj)) continue;
                float h = Math.Min(amount, inj.Severity);
                inj.Heal(h);
                amount -= h;
            }
        }

        // ---------- rebuilding dead wing spheres ----------

        public static bool IsWreck(Thing t, CompCrabCarrier c)
        {
            if (!(t is Corpse corpse) || corpse.Destroyed) return false;
            Pawn inner = corpse.InnerPawn;
            if (inner == null || !SphereUtil.Is(inner) || inner.Faction != Faction.OfPlayer) return false;
            CompCrabCarrier owner = CarrierOf(inner);
            if (owner != null) return owner == c;
            return c.Reserved < c.Capacity;
        }

        public Corpse CarriedWreck()
        {
            ThingOwner inv = Crab?.inventory?.innerContainer;
            if (inv == null) return null;
            for (int i = 0; i < inv.Count; i++)
                if (inv[i] is Corpse c && c.InnerPawn != null && SphereUtil.Is(c.InnerPawn)) return c;
            return null;
        }

        public static int CountBlocks(ThingOwner inv)
        {
            int n = 0;
            for (int i = 0; i < inv.Count; i++)
                if (inv[i].def.IsWithinCategory(ThingCategoryDefOf.StoneBlocks)) n += inv[i].stackCount;
            return n;
        }

        private static void Consume(ThingOwner inv, Func<Thing, bool> match, int count)
        {
            for (int i = inv.Count - 1; i >= 0 && count > 0; i--)
            {
                Thing t = inv[i];
                if (!match(t)) continue;
                int take = Math.Min(count, t.stackCount);
                inv.Take(t, take).Destroy();
                count -= take;
            }
        }

        private void TryRebuild(Pawn crab)
        {
            Corpse wreck = CarriedWreck();
            if (wreck == null) return;
            ThingOwner inv = crab.inventory.innerContainer;
            if (CountBlocks(inv) < Props.rebuildBlocks || inv.TotalStackCountOfDef(ThingDefOf.Silver) < Props.rebuildSilver) return;

            Pawn p = wreck.InnerPawn;
            // resurrection needs work settings and resets them: give it a spare set and put the golem's own back
            Pawn_WorkSettings work = p.workSettings;
            p.workSettings = new Pawn_WorkSettings(p);
            bool ok;
            try
            {
                ok = ResurrectionUtility.TryResurrect(p, new ResurrectionParams { dontSpawn = true, restoreMissingParts = true, gettingScarsChance = 0f });
            }
            finally
            {
                p.workSettings = work;
            }
            if (!ok || p.Dead) return;

            Consume(inv, t => t.def.IsWithinCategory(ThingCategoryDefOf.StoneBlocks), Props.rebuildBlocks);
            Consume(inv, t => t.def == ThingDefOf.Silver, Props.rebuildSilver);

            List<Hediff> hs = p.health.hediffSet.hediffs;
            for (int i = hs.Count - 1; i >= 0; i--)
                if (hs[i] is Hediff_Injury || hs[i] is Hediff_MissingPart) p.health.RemoveHediff(hs[i]);
            Need_GolemEnergy e = p.TryGetComp<CompGolem>()?.Energy;
            if (e != null) e.CurLevel = Math.Max(e.CurLevel, e.MaxLevel * 0.5f);

            if (!wing.Contains(p))
            {
                wing.Add(p);
                EnsureGameScope();
                bySphereId[p.thingIDNumber] = this;
            }
            if (p.holdingOwner != null) p.holdingOwner.Remove(p);
            if (dock.Count >= Capacity || !dock.TryAdd(p, false))
                GenSpawn.Spawn(p, CellFinder.StandableCellNear(crab.Position, crab.Map, 2f), crab.Map);
            FleckMaker.ThrowLightningGlow(crab.DrawPos, crab.Map, 1.5f);
            Messages.Message("TM_CarrierRebuilt".Translate(p.LabelShort), crab, MessageTypeDefOf.PositiveEvent, false);
        }

        // ---------- assembling spheres (golemancer assisted) ----------

        public IEnumerable<ThingDef> BuildableDefs()
        {
            foreach (string n in Props.buildableSpheres)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if (d != null) yield return d;
            }
        }

        private static bool ResearchDone(ThingDef d)
        {
            RecipeMakerProperties rm = d.recipeMaker;
            if (rm == null) return true;
            if (rm.researchPrerequisite != null && !rm.researchPrerequisite.IsFinished) return false;
            if (rm.researchPrerequisites != null && rm.researchPrerequisites.Any(r => r != null && !r.IsFinished)) return false;
            return true;
        }

        public static bool MasterSkilled(Pawn m, ThingDef d)
        {
            List<SkillRequirement> req = d.recipeMaker?.skillRequirements;
            if (req == null) return true;
            for (int i = 0; i < req.Count; i++)
                if (!req[i].PawnSatisfies(m)) return false;
            return true;
        }

        public bool CanStartBuild(ThingDef d, out string reason)
        {
            reason = null;
            if (!Active)
            {
                reason = "TM_CarrierNoUpgrade".Translate();
                return false;
            }
            if (buildDef != null)
            {
                reason = "TM_CarrierBuildBusy".Translate();
                return false;
            }
            if (Reserved >= Capacity)
            {
                reason = "TM_CarrierFull".Translate(Capacity);
                return false;
            }
            if (!ResearchDone(d))
            {
                reason = "TM_CarrierBuildResearch".Translate();
                return false;
            }
            return true;
        }

        public void StartBuild(ThingDef d)
        {
            if (!CanStartBuild(d, out string reason))
            {
                Messages.Message(reason, parent, MessageTypeDefOf.RejectInput, false);
                return;
            }
            buildDef = d;
            buildStuff = d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null;
            buildProgress = 0f;
        }

        // Stops the assembly; gathered materials stay in the crab's inventory
        public void CancelBuild(bool message = true)
        {
            buildDef = null;
            buildStuff = null;
            buildProgress = 0f;
            if (message) Messages.Message("TM_CarrierBuildCancelled".Translate(), parent, MessageTypeDefOf.NeutralEvent, false);
        }

        // Materials still missing for the sphere in progress; stuff counts as its own entry
        public List<ThingDefCountClass> MissingMaterials()
        {
            var list = new List<ThingDefCountClass>();
            ThingOwner inv = Crab?.inventory?.innerContainer;
            if (buildDef == null || inv == null) return list;
            var need = new Dictionary<ThingDef, int>();
            if (buildDef.costList != null)
                foreach (ThingDefCountClass c in buildDef.costList) need[c.thingDef] = (need.TryGetValue(c.thingDef, out int n) ? n : 0) + c.count;
            if (buildStuff != null && buildDef.costStuffCount > 0)
                need[buildStuff] = (need.TryGetValue(buildStuff, out int m) ? m : 0) + buildDef.costStuffCount;
            foreach (var kv in need)
            {
                int have = inv.TotalStackCountOfDef(kv.Key);
                if (have < kv.Value) list.Add(new ThingDefCountClass(kv.Key, kv.Value - have));
            }
            return list;
        }

        private bool HasAllMaterials()
        {
            ThingOwner inv = Crab?.inventory?.innerContainer;
            if (buildDef == null || inv == null) return false;
            tmpNeed.Clear();
            if (buildDef.costList != null)
            {
                for (int i = 0; i < buildDef.costList.Count; i++)
                {
                    ThingDefCountClass c = buildDef.costList[i];
                    tmpNeed[c.thingDef] = (tmpNeed.TryGetValue(c.thingDef, out int n) ? n : 0) + c.count;
                }
            }
            if (buildStuff != null && buildDef.costStuffCount > 0)
                tmpNeed[buildStuff] = (tmpNeed.TryGetValue(buildStuff, out int m) ? m : 0) + buildDef.costStuffCount;
            foreach (var kv in tmpNeed)
            {
                if (inv.TotalStackCountOfDef(kv.Key) < kv.Value)
                {
                    tmpNeed.Clear();
                    return false;
                }
            }
            tmpNeed.Clear();
            return true;
        }

        private Pawn Assistant(Pawn crab)
        {
            Pawn m = GolemStanceUtil.Master(crab);
            if (m == null || m.Dead || m.Downed || !m.Spawned || m.Map != crab.Map || !m.Awake()) return null;
            float rSq = Props.assistRadius * Props.assistRadius;
            if ((m.Position - crab.Position).LengthHorizontalSquared > rSq) return null;
            return m;
        }

        private void TickAssembly(Pawn crab)
        {
            if (buildDef == null) return;
            if (!HasAllMaterials()) return;
            Pawn m = Assistant(crab);
            if (m == null || !MasterSkilled(m, buildDef)) return;

            StatDef speedStat = buildDef.recipeMaker?.workSpeedStat ?? StatDefOf.GeneralLaborSpeed;
            float speed = Math.Max(0.1f, m.GetStatValue(speedStat));
            buildProgress += 60f * speed;
            SkillDef skill = buildDef.recipeMaker?.workSkill ?? SkillDefOf.Crafting;
            m.skills?.Learn(skill, 60f * 0.08f);
            if (crab.IsHashIntervalTick(300)) FleckMaker.ThrowMicroSparks(crab.DrawPos, crab.Map);

            float total = Math.Max(1f, buildDef.GetStatValueAbstract(StatDefOf.WorkToMake, buildStuff));
            if (buildProgress >= total) FinishBuild(crab, m);
        }

        private void FinishBuild(Pawn crab, Pawn master)
        {
            Map map = crab.Map;
            ThingOwner inv = crab.inventory.innerContainer;
            if (buildDef.costList != null)
                foreach (ThingDefCountClass c in buildDef.costList)
                {
                    ThingDef d = c.thingDef;
                    Consume(inv, t => t.def == d, c.count);
                }
            if (buildStuff != null && buildDef.costStuffCount > 0)
            {
                ThingDef sd = buildStuff;
                Consume(inv, t => t.def == sd, buildDef.costStuffCount);
            }

            Thing made = ThingMaker.MakeThing(buildDef, buildStuff);
            made.SetFactionDirect(Faction.OfPlayer);
            Rot4 rot = Rot4.South;
            IntVec3 cell = FindPlaceCell(crab, buildDef, rot);
            if (cell.IsValid)
                GenSpawn.Spawn(made, cell, map, rot);
            else
            {
                Thing mini = made.MakeMinified();
                GenPlace.TryPlaceThing(mini ?? made, crab.Position, map, ThingPlaceMode.Near);
            }
            pending.Add(made);
            string label = buildDef.label;
            CancelBuild(false);
            FleckMaker.ThrowLightningGlow(made.SpawnedOrAnyParentSpawned ? made.DrawPos : crab.DrawPos, map, 1.5f);
            Messages.Message("TM_CarrierBuilt".Translate(label, master.LabelShort), new LookTargets(made.SpawnedOrAnyParentSpawned ? (Thing)made : crab), MessageTypeDefOf.PositiveEvent, false);
        }

        private static IntVec3 FindPlaceCell(Pawn crab, ThingDef d, Rot4 rot)
        {
            Map map = crab.Map;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(crab.Position, 6f, false))
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.Fogged(map)) continue;
                if (c.GetEdifice(map) != null || c.GetFirstItem(map) != null || c.GetFirstPawn(map) != null) continue;
                if (c.GetFirstThing<Blueprint>(map) != null || c.GetFirstThing<Frame>(map) != null) continue;
                if (d.hasInteractionCell)
                {
                    IntVec3 ic = ThingUtility.InteractionCellWhenAt(d, c, rot, map);
                    if (!ic.InBounds(map) || !ic.Standable(map) || ic.GetEdifice(map) != null) continue;
                }
                if (!crab.CanReach(c, PathEndMode.Touch, Danger.Deadly)) continue;
                return c;
            }
            return IntVec3.Invalid;
        }

        // An assembled workstation was activated by the golemancer: its golem joins the wing
        private void CheckPending()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Thing t = pending[i];
                if (t == null || t.Destroyed)
                {
                    pending.RemoveAt(i);
                    continue;
                }
                if (!(t is Building_TMGolemBase b))
                {
                    pending.RemoveAt(i);
                    continue;
                }
                Pawn g = b.GolemPawn;
                if (g == null || g.Dead || !g.Spawned || g.Faction != Faction.OfPlayer) continue;
                pending.RemoveAt(i);
                if (!wing.Contains(g) && CarrierOf(g) == null && wing.Count < Capacity)
                {
                    wing.Add(g);
                    EnsureGameScope();
                    bySphereId[g.thingIDNumber] = this;
                }
            }
        }

        // ---------- UI ----------

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            Pawn crab = Crab;
            if (crab == null || crab.Faction != Faction.OfPlayer || !Active) yield break;

            yield return new Command_Target
            {
                defaultLabel = "TM_CarrierAssign".Translate(),
                defaultDesc = "TM_CarrierAssignDesc".Translate(Capacity),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/LoadTransporter", false) ?? BaseContent.BadTex,
                targetingParams = new TargetingParameters
                {
                    canTargetPawns = true,
                    canTargetBuildings = false,
                    canTargetItems = false,
                    validator = ti => ti.Thing is Pawn p && SphereUtil.Is(p) && p.Faction == Faction.OfPlayer,
                },
                action = t =>
                {
                    if (t.Thing is Pawn p) Assign(p);
                },
            };

            yield return new Command_Action
            {
                defaultLabel = ("TM_CarrierMode_" + mode).Translate(),
                defaultDesc = "TM_CarrierModeDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/LaunchShip", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    mode = (CarrierMode)(((int)mode + 1) % 3);
                    if (mode != CarrierMode.Launched) lastThreatTick = -99999;
                },
            };

            if (buildDef == null)
            {
                var cmd = new Command_Action
                {
                    defaultLabel = "TM_CarrierBuild".Translate(),
                    defaultDesc = "TM_CarrierBuildDesc".Translate(Props.assistRadius.ToString("0")),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/Install", false) ?? BaseContent.BadTex,
                    action = () =>
                    {
                        var opts = new List<FloatMenuOption>();
                        foreach (ThingDef d in BuildableDefs())
                        {
                            ThingDef def = d;
                            string cost = def.costList == null ? "" : string.Join(", ", def.costList.Select(c => c.Label));
                            string label = def.LabelCap + " (" + cost + ")";
                            if (CanStartBuild(def, out string why)) opts.Add(new FloatMenuOption(label, () => StartBuild(def)));
                            else opts.Add(new FloatMenuOption(label + ": " + why, null));
                        }
                        if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
                    },
                };
                if (Reserved >= Capacity) cmd.Disable("TM_CarrierFull".Translate(Capacity));
                yield return cmd;
            }
            else
                yield return new Command_Action
                {
                    defaultLabel = "TM_CarrierBuildCancel".Translate(),
                    defaultDesc = "TM_CarrierBuildCancelDesc".Translate(buildDef.label),
                    icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel", false) ?? BaseContent.BadTex,
                    action = () => CancelBuild(),
                };

            if (wing.Count > 0)
                yield return new Command_Action
                {
                    defaultLabel = "TM_CarrierRelease".Translate(),
                    defaultDesc = "TM_CarrierReleaseDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel", false) ?? BaseContent.BadTex,
                    action = ReleaseAll,
                };
        }

        public override string CompInspectStringExtra()
        {
            try
            {
                if (!Active) return null;
                int dead = wing.Count(p => p.Dead);
                string s = "TM_CarrierInspect".Translate(DockedCount, wing.Count, Capacity, ("TM_CarrierMode_" + mode).Translate());
                if (dead > 0) s += "\n" + "TM_CarrierWrecks".Translate(dead, Props.rebuildBlocks, Props.rebuildSilver);
                if (RunesLevel > 0) s += "\n" + "TM_CarrierRunes".Translate((Props.runesDamagePerLevel * RunesLevel).ToStringPercent());
                if (buildDef != null)
                {
                    float total = Math.Max(1f, buildDef.GetStatValueAbstract(StatDefOf.WorkToMake, buildStuff));
                    List<ThingDefCountClass> miss = MissingMaterials();
                    Pawn helper = Crab != null ? Assistant(Crab) : null;
                    string state;
                    if (miss.Count > 0) state = "TM_CarrierBuildNeeds".Translate(string.Join(", ", miss.Select(c => c.Label)));
                    else if (helper == null) state = "TM_CarrierBuildNeedMaster".Translate(Props.assistRadius.ToString("0"));
                    else if (!MasterSkilled(helper, buildDef)) state = "TM_CarrierBuildNeedSkill".Translate();
                    else state = "TM_CarrierBuildWorking".Translate();
                    s += "\n" + "TM_CarrierBuildInspect".Translate(buildDef.label, (buildProgress / total).ToStringPercent(), state);
                }
                if (pending.Count > 0) s += "\n" + "TM_CarrierPending".Translate(pending.Count);
                return s;
            }
            catch
            {
                return null;
            }
        }

        // Hook in CompGolem.DeSpawnGolem: the crab is going dormant, so the wing goes back on the map first
        public static void Notify_GoingDormant(Pawn crab)
        {
            try
            {
                CompCrabCarrier c = crab?.TryGetComp<CompCrabCarrier>();
                if (c?.dock != null && c.dock.Count > 0 && crab.Spawned) c.LaunchAll();
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("carrier-dormant", "Crab carrier could not launch its wing before going dormant.", e);
            }
        }

        public override void Notify_Killed(Map prevMap, DamageInfo? dinfo = null)
        {
            try
            {
                if (dock != null && dock.Count > 0 && prevMap != null)
                {
                    IntVec3 at = parent.PositionHeld.IsValid ? parent.PositionHeld : prevMap.Center;
                    for (int i = dock.Count - 1; i >= 0; i--)
                        dock.TryDrop(dock[i], at, prevMap, ThingPlaceMode.Near, out Thing _);
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("crab-carrier-killed", "Crab carrier could not release its wing on death.", e);
            }
            finally
            {
                UnregisterSelf();
            }
        }
    }

    // Crab behavior: fetch dead wing spheres and the stone blocks + silver to rebuild them, then sphere materials
    public class JobGiver_CrabSalvage : ThinkNode_JobGiver
    {
        private static bool AnyCandidateWreck(Map map, CompCrabCarrier c)
        {
            if (c.HasDeadWingSphere()) return true;
            if (c.Reserved >= c.Capacity || map?.listerThings == null) return false;
            List<Thing> corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            for (int i = 0; i < corpses.Count; i++)
            {
                if (CompCrabCarrier.IsWreck(corpses[i], c)) return true;
            }
            return false;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            try
            {
                CompCrabCarrier c = pawn.TryGetComp<CompCrabCarrier>();
                if (c == null || !c.Active || !pawn.Spawned || pawn.Downed) return null;
                ThingOwner inv = pawn.inventory?.innerContainer;
                if (inv == null) return null;

                if (c.CarriedWreck() != null)
                {
                    int needBlocks = c.Props.rebuildBlocks - CompCrabCarrier.CountBlocks(inv);
                    if (needBlocks > 0)
                        return Fetch(pawn, t => t.def.IsWithinCategory(ThingCategoryDefOf.StoneBlocks), ThingRequest.ForGroup(ThingRequestGroup.HaulableEver), needBlocks);
                    int needSilver = c.Props.rebuildSilver - inv.TotalStackCountOfDef(ThingDefOf.Silver);
                    if (needSilver > 0)
                        return Fetch(pawn, t => t.def == ThingDefOf.Silver, ThingRequest.ForDef(ThingDefOf.Silver), needSilver);
                    return FetchBuildMaterials(pawn, c);
                }

                if (!AnyCandidateWreck(pawn.Map, c)) return FetchBuildMaterials(pawn, c);
                Thing wreck = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForGroup(ThingRequestGroup.Corpse),
                    PathEndMode.ClosestTouch, TraverseParms.For(pawn), 9999f,
                    t => CompCrabCarrier.IsWreck(t, c) && !t.IsForbidden(pawn) && pawn.CanReserve(t));
                if (wreck == null) return FetchBuildMaterials(pawn, c);
                Job j = JobMaker.MakeJob(JobDefOf.TakeInventory, wreck);
                j.count = 1;
                return j;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("crab-salvage", "Crab carrier salvage AI failed; it skips salvage.", e);
                return null;
            }
        }

        private static Job FetchBuildMaterials(Pawn pawn, CompCrabCarrier c)
        {
            if (c.BuildDef == null) return null;
            foreach (ThingDefCountClass m in c.MissingMaterials())
            {
                ThingDef d = m.thingDef;
                Job j = Fetch(pawn, t => t.def == d, ThingRequest.ForDef(d), m.count);
                if (j != null) return j;
            }
            return null;
        }

        private static Job Fetch(Pawn pawn, Predicate<Thing> match, ThingRequest req, int need)
        {
            Thing t = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, req, PathEndMode.ClosestTouch, TraverseParms.For(pawn), 9999f,
                x => match(x) && !x.IsForbidden(pawn) && pawn.CanReserve(x));
            if (t == null) return null;
            Job j = JobMaker.MakeJob(JobDefOf.TakeInventory, t);
            j.count = Math.Min(need, t.stackCount);
            return j;
        }
    }

    public static class CarrierHolderPatch
    {
        // postfix on Pawn.GetChildHolders: docked spheres are part of the crab (saving, caravans, map lookups)
        public static void ChildHolders_Postfix(Pawn __instance, List<IThingHolder> __0)
        {
            if (__instance == null || __0 == null || !CompCrabCarrier.HasAnyCarrier || !CompCrabCarrier.IsCarrierPawnDef(__instance.def)) return;
            try
            {
                CompCrabCarrier c = __instance.TryGetComp<CompCrabCarrier>();
                if (c != null) __0.Add(c);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("carrier-holder", "Crab carrier holder link failed.", e);
            }
        }
    }
}
