using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    public sealed class GameComponent_CombatClassModernization : GameComponent
    {
        private HashSet<Pawn> lichMortalGuisePawns = new HashSet<Pawn>();
        private Dictionary<Pawn, int> pistolVolleyReadyTick = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, int> soldierDoctrineReadyTick = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, int> umbralEclipseReadyTick = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, int> bloodBottleReadyTick = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, int> soloDemonReadyTick = new Dictionary<Pawn, int>();
        private Dictionary<Pawn, int> harmonizePsyfocusReadyTick = new Dictionary<Pawn, int>();

        private List<Pawn> tmpPawns1, tmpPawns2, tmpPawns3, tmpPawns4, tmpPawns5, tmpPawns6;
        private List<int> tmpInts1, tmpInts2, tmpInts3, tmpInts4, tmpInts5, tmpInts6;

        public GameComponent_CombatClassModernization(Game game)
        {
        }

        public static GameComponent_CombatClassModernization CurrentState
            => Current.Game?.components != null ? Current.Game.GetComponent<GameComponent_CombatClassModernization>() : null;

        public bool IsMortalGuiseActive(Pawn pawn)
            => pawn != null && lichMortalGuisePawns != null && lichMortalGuisePawns.Contains(pawn);

        public void SetMortalGuise(Pawn pawn, bool active)
        {
            if (pawn == null) return;
            lichMortalGuisePawns ??= new HashSet<Pawn>();
            bool changed = active ? lichMortalGuisePawns.Add(pawn) : lichMortalGuisePawns.Remove(pawn);
            if (changed)
            {
                pawn.Notify_DisabledWorkTypesChanged();
            }
        }

        public int GetReadyTick(Dictionary<Pawn, int> dict, Pawn pawn)
            => pawn != null && dict != null && dict.TryGetValue(pawn, out int t) ? t : 0;

        public int PistolVolleyReady(Pawn p) => GetReadyTick(pistolVolleyReadyTick, p);
        public void SetPistolVolleyReady(Pawn p, int tick) { if (p != null) (pistolVolleyReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public int SoldierDoctrineReady(Pawn p) => GetReadyTick(soldierDoctrineReadyTick, p);
        public void SetSoldierDoctrineReady(Pawn p, int tick) { if (p != null) (soldierDoctrineReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public int UmbralEclipseReady(Pawn p) => GetReadyTick(umbralEclipseReadyTick, p);
        public void SetUmbralEclipseReady(Pawn p, int tick) { if (p != null) (umbralEclipseReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public int BloodBottleReady(Pawn p) => GetReadyTick(bloodBottleReadyTick, p);
        public void SetBloodBottleReady(Pawn p, int tick) { if (p != null) (bloodBottleReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public int SoloDemonReady(Pawn p) => GetReadyTick(soloDemonReadyTick, p);
        public void SetSoloDemonReady(Pawn p, int tick) { if (p != null) (soloDemonReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public int HarmonizePsyfocusReady(Pawn p) => GetReadyTick(harmonizePsyfocusReadyTick, p);
        public void SetHarmonizePsyfocusReady(Pawn p, int tick) { if (p != null) (harmonizePsyfocusReadyTick ??= new Dictionary<Pawn, int>())[p] = tick; }

        public override void GameComponentTick()
        {
            if (Find.TickManager == null || Find.TickManager.TicksGame % 120 != 0) return;
            if (lichMortalGuisePawns == null || lichMortalGuisePawns.Count == 0) return;

            List<Pawn> toDisable = null;
            foreach (Pawn p in lichMortalGuisePawns)
            {
                if (p == null || p.Destroyed || p.Dead || !CombatClassModernization.IsAnyLich(p))
                {
                    (toDisable ??= new List<Pawn>()).Add(p);
                    continue;
                }
                Need_Mana mana = p.GetCompAbilityUserMagic()?.Mana;
                if (mana != null)
                {
                    if (mana.CurLevel < 0.04f)
                    {
                        (toDisable ??= new List<Pawn>()).Add(p);
                    }
                    else
                    {
                        mana.CurLevel = Mathf.Max(0f, mana.CurLevel - 0.004f);
                    }
                }
            }
            if (toDisable != null)
            {
                for (int i = 0; i < toDisable.Count; i++)
                {
                    Pawn p = toDisable[i];
                    lichMortalGuisePawns.Remove(p);
                    p?.Notify_DisabledWorkTypesChanged();
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref lichMortalGuisePawns, "lichMortalGuisePawns", LookMode.Reference);
            Scribe_Collections.Look(ref pistolVolleyReadyTick, "pistolVolleyReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns1, ref tmpInts1);
            Scribe_Collections.Look(ref soldierDoctrineReadyTick, "soldierDoctrineReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns2, ref tmpInts2);
            Scribe_Collections.Look(ref umbralEclipseReadyTick, "umbralEclipseReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns3, ref tmpInts3);
            Scribe_Collections.Look(ref bloodBottleReadyTick, "bloodBottleReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns4, ref tmpInts4);
            Scribe_Collections.Look(ref soloDemonReadyTick, "soloDemonReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns5, ref tmpInts5);
            Scribe_Collections.Look(ref harmonizePsyfocusReadyTick, "harmonizePsyfocusReadyTick", LookMode.Reference, LookMode.Value, ref tmpPawns6, ref tmpInts6);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                lichMortalGuisePawns ??= new HashSet<Pawn>();
                lichMortalGuisePawns.RemoveWhere(p => p == null);
                pistolVolleyReadyTick ??= new Dictionary<Pawn, int>();
                soldierDoctrineReadyTick ??= new Dictionary<Pawn, int>();
                umbralEclipseReadyTick ??= new Dictionary<Pawn, int>();
                bloodBottleReadyTick ??= new Dictionary<Pawn, int>();
                soloDemonReadyTick ??= new Dictionary<Pawn, int>();
                harmonizePsyfocusReadyTick ??= new Dictionary<Pawn, int>();
            }
        }
    }

    public static class CombatClassModernization
    {
        public const string SoldierPistolVolleyId = "TM_SoldierPistolVolley";
        public const string SoldierDoctrineId = "TM_SoldierTacticalDoctrine";
        public const string ShadowUmbralEclipseId = "TM_ShadowUmbralEclipse";
        public const string DeathKnightVanguardId = "TM_DeathKnightOathVanguard";

        private static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).ToString() : key.Translate().ToString();
            if (args != null && args.Length > 0)
            {
                try
                {
                    object[] raw = new object[args.Length];
                    for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                    return string.Format(fallback, raw);
                }
                catch { return fallback; }
            }
            return fallback;
        }

        public static bool IsAnyLich(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.story?.traits?.HasTrait(TorannMagicDefOf.Lich) == true) return true;
            return ClassIdentity.IsLich(pawn);
        }

        public static bool IsLichMortalGuiseActive(Pawn pawn)
            => pawn != null && GameComponent_CombatClassModernization.CurrentState?.IsMortalGuiseActive(pawn) == true;

        public static void ToggleLichMortalGuise(Pawn pawn)
        {
            if (!IsAnyLich(pawn)) return;
            var comp = GameComponent_CombatClassModernization.CurrentState;
            if (comp == null) return;
            bool next = !comp.IsMortalGuiseActive(pawn);
            if (next && (pawn.GetCompAbilityUserMagic()?.Mana?.CurLevel ?? 1f) < 0.05f)
            {
                Messages.Message(Tr("TM_LichMortalGuise_LowMana", "{0} lacks enough mana to sustain Mortal Guise.", pawn.LabelShort),
                    pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            comp.SetMortalGuise(pawn, next);
        }

        // ==================== SUPER SOLDIER: PISTOL VOLLEY & TACTICAL DOCTRINE ====================

        public static bool HasSoldierPistolVolley(Pawn pawn)
        {
            var path = SuperSoldierMartialPath.Path(pawn);
            return path != null && path.Stage >= InitiationStage.Master
                && SuperSoldierMartialPath.Existing(path)?.School == "TM_PistolSpec";
        }

        public static bool HasSoldierDoctrine(Pawn pawn)
        {
            var path = SuperSoldierMartialPath.Path(pawn);
            return path != null && path.Stage >= InitiationStage.Ascended;
        }

        public static bool TryFirePistolVolley(Pawn actor, Pawn target)
        {
            if (actor == null || !actor.Spawned || actor.Dead || actor.Downed || target == null || !target.Spawned || target.Dead || target.Map != actor.Map)
                return false;
            Pawn owner = SuperSoldierMartialPath.Owner(actor) ?? actor;
            if (!HasSoldierPistolVolley(owner)) return false;

            var state = GameComponent_CombatClassModernization.CurrentState;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (state != null && now < state.PistolVolleyReady(owner)) return false;

            float range = 22f + FiniteSkillTrees.Rank(owner, SoldierPistolVolleyId, 1) * 2f;
            if (actor.Position.DistanceTo(target.Position) > range) return false;

            CompAbilityUserMight might = owner.GetCompAbilityUserMight();
            float stamCost = 0.18f * FiniteSkillEffects.CastCost(owner, SoldierPistolVolleyId);
            if (might?.Stamina != null && might.Stamina.CurLevel < stamCost) return false;
            if (might?.Stamina != null) might.Stamina.CurLevel -= stamCost;

            int pwrRank = FiniteSkillTrees.Rank(owner, SoldierPistolVolleyId, 0);
            float baseDmg = Mathf.Clamp(SuperSoldierMartialPath.ImpactDamage(actor, might ?? actor.GetCompAbilityUserMight()) * (0.55f + 0.08f * pwrRank), 9f, 34f);
            DamageDef dmgDef = DamageDefOf.Bullet ?? DamageDefOf.Cut;
            for (int shot = 0; shot < 3; shot++)
            {
                if (target.Dead || target.Destroyed) break;
                var dinfo = new DamageInfo(dmgDef, baseDmg, 0.35f + 0.05f * pwrRank, -1f, actor, null, actor.equipment?.Primary?.def);
                target.TakeDamage(dinfo);
            }
            target.stances?.stagger?.StaggerFor(95);
            if (actor.Map != null)
                FleckMaker.ThrowMicroSparks(actor.DrawPos, actor.Map);

            int cd = Mathf.RoundToInt(900f * (1f - 0.08f * FiniteSkillTrees.Rank(owner, SoldierPistolVolleyId, 1)));
            state?.SetPistolVolleyReady(owner, now + Mathf.Max(300, cd));
            return true;
        }

        public static bool TryActivateSoldierDoctrine(Pawn actor)
        {
            if (actor == null || actor.Dead || actor.Downed) return false;
            Pawn owner = SuperSoldierMartialPath.Owner(actor) ?? actor;
            var path = SuperSoldierMartialPath.Path(owner);
            if (path == null || path.Stage < InitiationStage.Ascended) return false;

            var state = GameComponent_CombatClassModernization.CurrentState;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (state != null && now < state.SoldierDoctrineReady(owner)) return false;

            CompAbilityUserMight might = owner.GetCompAbilityUserMight();
            float stamCost = 0.15f * FiniteSkillEffects.CastCost(owner, SoldierDoctrineId);
            if (might?.Stamina != null && might.Stamina.CurLevel < stamCost) return false;
            if (might?.Stamina != null) might.Stamina.CurLevel -= stamCost;

            bool surgeon = SuperSoldierMartialPath.Existing(path)?.Support == true;
            string hdName = surgeon ? "TM_SoldierFieldStimHD" : "TM_SoldierOverwatchHD";
            HediffDef hdDef = DefDatabase<HediffDef>.GetNamedSilentFail(hdName);
            if (hdDef != null && actor.health != null)
            {
                Hediff hd = HediffMaker.MakeHediff(hdDef, actor);
                hd.Severity = 1f + 0.15f * FiniteSkillTrees.Rank(owner, SoldierDoctrineId, 0);
                actor.health.AddHediff(hd);
            }
            if (surgeon && actor.health?.hediffSet?.hediffs != null)
            {
                var bleed = actor.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault(i => i.Bleeding);
                bleed?.Tended(0.85f, 1f);
            }

            int cd = Mathf.RoundToInt(2700f * (1f - 0.08f * FiniteSkillTrees.Rank(owner, SoldierDoctrineId, 1)));
            state?.SetSoldierDoctrineReady(owner, now + Mathf.Max(900, cd));
            return true;
        }

        // ==================== THE SHADOW: UMBRAL ECLIPSE & DUAL-DOMAIN AWAKENING ====================

        public static bool HasShadowUmbralEclipse(Pawn pawn)
        {
            var path = ShadowWalkerMartialPath.Path(pawn);
            return path != null && path.Stage >= InitiationStage.Ascended;
        }

        public static bool HasDualDomainShadowSynergy(Pawn pawn)
        {
            if (pawn == null || !ClassIdentity.TryGetState(pawn, out var state)) return false;
            return state.Find(ShadowWalkerMartialPath.ClassId) != null
                && (state.Find("rwom.shadow") != null || (state.Vocation & Vocation.Mage) != 0 && pawn.GetCompAbilityUserMagic()?.IsMagicUser == true);
        }

        public static bool TryActivateShadowUmbralEclipse(Pawn actor)
        {
            if (actor == null || actor.Dead || actor.Downed) return false;
            if (!HasShadowUmbralEclipse(actor)) return false;

            var state = GameComponent_CombatClassModernization.CurrentState;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (state != null && now < state.UmbralEclipseReady(actor)) return false;

            CompAbilityUserMight might = actor.GetCompAbilityUserMight();
            float stamCost = 0.15f * FiniteSkillEffects.CastCost(actor, ShadowUmbralEclipseId);
            if (might?.Stamina != null && might.Stamina.CurLevel < stamCost) return false;
            if (might?.Stamina != null) might.Stamina.CurLevel -= stamCost;

            HediffDef hdDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ShadowEclipseHD");
            if (hdDef != null && actor.health != null)
            {
                Hediff hd = HediffMaker.MakeHediff(hdDef, actor);
                float mult = HasDualDomainShadowSynergy(actor) ? 1.35f : 1f;
                hd.Severity = mult + 0.15f * FiniteSkillTrees.Rank(actor, ShadowUmbralEclipseId, 0);
                actor.health.AddHediff(hd);
            }

            int cd = Mathf.RoundToInt(2400f * (1f - 0.08f * FiniteSkillTrees.Rank(actor, ShadowUmbralEclipseId, 1)));
            state?.SetUmbralEclipseReady(actor, now + Mathf.Max(900, cd));
            return true;
        }

        public static bool CanAwakenDualShadow(Pawn pawn, Thing circle, out Thing book, out Thing magicyte)
        {
            book = null;
            magicyte = null;
            if (pawn == null || pawn.Dead || pawn.Downed || !pawn.Spawned || circle == null || circle.Map != pawn.Map)
                return false;
            if (!ClassIdentity.TryGetState(pawn, out var state)) return false;
            var sw = state.Find(ShadowWalkerMartialPath.ClassId);
            if (sw == null || sw.Stage < InitiationStage.Ascended || (state.Vocation & Vocation.Mage) != 0)
                return false;

            ThingDef bookDef = DefDatabase<ThingDef>.GetNamedSilentFail("BookOfShadow");
            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            if (bookDef == null || magDef == null) return false;

            book = FindAccessibleItem(pawn, circle, bookDef, 1);
            magicyte = FindAccessibleItem(pawn, circle, magDef, 50);
            return book != null && magicyte != null;
        }

        public static bool TryAwakenDualShadow(Pawn pawn, Thing circle)
        {
            if (!CanAwakenDualShadow(pawn, circle, out Thing book, out Thing magicyte)) return false;
            if (!ClassIdentity.TryGetState(pawn, out var state)) return false;

            book.SplitOff(1).Destroy(DestroyMode.Vanish);
            magicyte.SplitOff(50).Destroy(DestroyMode.Vanish);

            // Unlock magical half of The Shadow into Hybrid WarriorMage progression
            typeof(ClassProgressionState)
                .GetField("vocation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(state, Vocation.WarriorMage);

            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            if (magic != null)
            {
                if (!magic.IsMagicUser) magic.Initialize();
                foreach (MagicPower mp in magic.MagicData.MagicPowersShadow)
                {
                    if (mp?.abilityDef != null)
                    {
                        mp.learned = true;
                        TM_ClassState.AddRuntimeAbility(magic, mp.abilityDef);
                    }
                }
                magic.ResolveClassSkills();
            }
            ClassIdentity.Component(pawn)?.SynchronizeHealthDisplay();
            Messages.Message(Tr("TM_ShadowDualAwakened", "{0} has united both martial and arcane halves of The Shadow!", pawn.LabelShort),
                pawn, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // ==================== BLOOD MAGE: BOTTLE CRIMSON RESERVE ====================

        public static bool CanBottleBloodReserve(Pawn pawn, out Hediff bloodHd)
        {
            bloodHd = null;
            if (pawn == null || pawn.Dead || pawn.Downed || !ClassIdentity.IsBloodMage(pawn)) return false;
            if (TorannMagicDefOf.TM_BloodHD == null) return false;
            bloodHd = pawn.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
            if (bloodHd == null || bloodHd.Severity < 45f) return false;
            int now = Find.TickManager?.TicksGame ?? 0;
            var state = GameComponent_CombatClassModernization.CurrentState;
            return state == null || now >= state.BloodBottleReady(pawn);
        }

        public static bool TryBottleBloodReserve(Pawn pawn)
        {
            if (!CanBottleBloodReserve(pawn, out Hediff bloodHd)) return false;
            ThingDef vesselDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_BloodVessel");
            if (vesselDef == null) return false;

            bloodHd.Severity = Mathf.Max(1f, bloodHd.Severity - 35f);
            Thing phial = ThingMaker.MakeThing(vesselDef);
            phial.stackCount = 1;
            if (pawn.inventory?.innerContainer == null || !pawn.inventory.innerContainer.TryAdd(phial, true))
            {
                if (pawn.Spawned && pawn.Map != null)
                    GenPlace.TryPlaceThing(phial, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            }
            int now = Find.TickManager?.TicksGame ?? 0;
            GameComponent_CombatClassModernization.CurrentState?.SetBloodBottleReady(pawn, now + 7500);
            return true;
        }

        // ==================== SOLO ASCENDED DEMON INVOCATION ====================

        public static bool IsAscendedDemonologist(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Downed) return false;
            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                var w = state.Find("rwom.warlock");
                var s = state.Find("rwom.succubus");
                if (w?.Stage == InitiationStage.Ascended || s?.Stage == InitiationStage.Ascended) return true;
            }
            return false;
        }

        public static bool TrySoloDemonInvocation(Pawn pawn, Thing circle)
        {
            if (!IsAscendedDemonologist(pawn) || circle == null || !circle.Spawned || circle.Map != pawn.Map)
                return false;
            var state = GameComponent_CombatClassModernization.CurrentState;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (state != null && now < state.SoloDemonReady(pawn)) return false;

            ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            Thing mag = FindAccessibleItem(pawn, circle, magDef, 120);
            if (mag == null) return false;

            PawnKindDef demonKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("TM_LesserDemonR")
                ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("TM_DemonR");
            if (demonKind == null) return false;

            mag.SplitOff(120).Destroy(DestroyMode.Vanish);
            Pawn demon = PawnGenerator.GeneratePawn(new PawnGenerationRequest(demonKind, pawn.Faction, PawnGenerationContext.NonPlayer, -1, forceGenerateNewPawn: true));
            IntVec3 spawnCell = (circle as Building_TMMagicCircleBase)?.GetCircleCenter ?? circle.Position;
            if (!spawnCell.InBounds(circle.Map)) spawnCell = circle.Position;
            GenSpawn.Spawn(demon, spawnCell, circle.Map);
            state?.SetSoloDemonReady(pawn, now + GenDate.TicksPerDay);
            Messages.Message(Tr("TM_SoloDemonSummoned", "{0} invoked a bound pact demon through the Magic Circle!", pawn.LabelShort),
                demon, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        internal static Thing FindAccessibleItem(Pawn pawn, Thing circle, ThingDef def, int minCount)
        {
            if (def == null) return null;
            if (pawn.inventory?.innerContainer != null)
            {
                Thing inv = pawn.inventory.innerContainer.FirstOrDefault(t => t?.def == def && !t.Destroyed && t.stackCount >= minCount);
                if (inv != null) return inv;
            }
            if (circle?.Map?.listerThings == null) return null;
            return circle.Map.listerThings.ThingsOfDef(def)
                .Where(t => t != null && t.Spawned && !t.Destroyed && t.stackCount >= minCount
                    && t.Position.InHorDistOf(circle.Position, 7f)
                    && (t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden != true)
                .OrderBy(t => t.Position.DistanceToSquared(circle.Position))
                .FirstOrDefault();
        }

        // ==================== PAWN GIZMOS & CIRCLE MENU OPTIONS ====================

        public static IEnumerable<Gizmo> GetGizmos(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Dead || !pawn.IsColonistPlayerControlled)
                yield break;

            int now = Find.TickManager?.TicksGame ?? 0;
            var state = GameComponent_CombatClassModernization.CurrentState;

            // 1. Equipped Spell Staff Recharge Gizmo (works in both Classic & Progression 2.0)
            SpellItems.CompSpellItem staffComp = SpellItems.SpellItemCasting.Comp(pawn.equipment?.Primary);
            if (staffComp != null && staffComp.CanRechargeStaff(out int missingCharges, out int magNeeded))
            {
                yield return new Command_Action
                {
                    defaultLabel = Tr("TM_SpellStaff_Recharge", "Recharge Staff ({0}/{1})", staffComp.RemainingUses, staffComp.Props.maxUses),
                    defaultDesc = Tr("TM_SpellStaff_RechargeDesc", "Restore spent staff charges using {0} Raw Magicyte per charge (up to {1} Raw Magicyte for full recharge).", SpellItems.CompSpellItem.MagicytePerStaffCharge, magNeeded),
                    icon = TorannMagicDefOf.RawMagicyte?.uiIcon ?? TexCommand.ForbidOff,
                    action = () => TM_SyncedCommands.RechargeSpellStaff(pawn, staffComp.parent)
                };
            }

            // 2. Lich Mortal Guise toggle (works for both Classic & Progression 2.0 Liches)
            if (IsAnyLich(pawn))
            {
                bool active = IsLichMortalGuiseActive(pawn);
                yield return new Command_Toggle
                {
                    defaultLabel = Tr("TM_LichMortalGuise_Label", "Mortal Guise"),
                    defaultDesc = Tr("TM_LichMortalGuise_Desc", "Weave an arcane illusion of living flesh so the Lich can perform non-combat colony labor (Research, Crafting, Medical, Hauling) between battles. Sustains a gentle mana upkeep."),
                    icon = TorannMagicDefOf.TM_LichForm?.uiIcon ?? Verse.TexButton.IconBook,
                    isActive = () => IsLichMortalGuiseActive(pawn),
                    toggleAction = () => TM_SyncedCommands.ToggleLichMortalGuise(pawn)
                };
            }

            // 2. Blood Mage Bottle Crimson Reserve
            if (ClassIdentity.IsBloodMage(pawn) && TorannMagicDefOf.TM_BloodHD != null
                && DefDatabase<ThingDef>.GetNamedSilentFail("TM_BloodVessel") != null)
            {
                Hediff bhd = pawn.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
                int ready = state?.BloodBottleReady(pawn) ?? 0;
                var cmd = new Command_Action
                {
                    defaultLabel = Tr("TM_BloodBottle_Label", "Bottle Blood Phial"),
                    defaultDesc = Tr("TM_BloodBottle_Desc", "Condense 35 Blood Magic points into a shelf-stable Crimson Phial (+45 Blood Magic & +15% Mana when consumed)."),
                    icon = TorannMagicDefOf.TM_BloodGift?.uiIcon ?? TexCommand.GatherSpotActive,
                    action = () => TM_SyncedCommands.BottleBloodReserve(pawn)
                };
                if (now < ready)
                    cmd.Disable(Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0")));
                else if (bhd == null || bhd.Severity < 45f)
                    cmd.Disable(Tr("TM_BloodBottle_NeedPool", "Requires at least 45 Blood Magic."));
                yield return cmd;
            }

            foreach (Gizmo dlcGizmo in DLC.DeepDlcExpansions.GetGizmos(pawn))
                yield return dlcGizmo;

            if (!ClassProgressionFeature.Enabled) yield break;

            // 3. Super Soldier Pistol Rapid Volley (Master TM_PistolSpec)
            Pawn ssOwner = SuperSoldierMartialPath.Owner(pawn) ?? pawn;
            if (HasSoldierPistolVolley(ssOwner))
            {
                int ready = state?.PistolVolleyReady(ssOwner) ?? 0;
                var cmd = new Command_Action
                {
                    defaultLabel = Tr("TM_SoldierPistolVolley_Label", "Sidearm Volley"),
                    defaultDesc = Tr("TM_SoldierPistolVolley_Desc", "Fire a rapid 3-round armor-piercing sidearm burst that staggers the target."),
                    icon = TorannMagicDefOf.TM_PistolWhip?.uiIcon ?? TexCommand.Attack,
                    action = () =>
                    {
                        var tp = new TargetingParameters { canTargetPawns = true, canTargetBuildings = false };
                        Find.Targeter.BeginTargeting(tp, targ =>
                        {
                            if (targ.Pawn != null)
                                TM_SyncedCommands.FireSoldierPistolVolley(pawn, targ.Pawn);
                        });
                    }
                };
                if (now < ready)
                    cmd.Disable(Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0")));
                yield return cmd;
            }

            // 4. Super Soldier Ascended Tactical Doctrine
            if (HasSoldierDoctrine(ssOwner))
            {
                bool surgeon = SuperSoldierMartialPath.Existing(SuperSoldierMartialPath.Path(ssOwner))?.Support == true;
                int ready = state?.SoldierDoctrineReady(ssOwner) ?? 0;
                var cmd = new Command_Action
                {
                    defaultLabel = surgeon
                        ? Tr("TM_SoldierFieldStim_Label", "Combat Medic Stim")
                        : Tr("TM_SoldierOverwatch_Label", "Overwatch Doctrine"),
                    defaultDesc = surgeon
                        ? Tr("TM_SoldierFieldStim_Desc", "Inject an emergency combat stimulant (+20% move speed, -30% pain, and immediately seals one bleeding wound).")
                        : Tr("TM_SoldierOverwatch_Desc", "Enter tactical overwatch (+25% shooting accuracy and -25% aiming time for 18 seconds)."),
                    icon = TorannMagicDefOf.TM_CQC?.uiIcon ?? TexCommand.FireAtWill,
                    action = () => TM_SyncedCommands.ActivateSoldierDoctrine(pawn)
                };
                if (now < ready)
                    cmd.Disable(Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0")));
                yield return cmd;
            }

            // 5. The Shadow Ascended Umbral Eclipse
            if (HasShadowUmbralEclipse(pawn))
            {
                int ready = state?.UmbralEclipseReady(pawn) ?? 0;
                var cmd = new Command_Action
                {
                    defaultLabel = Tr("TM_ShadowEclipse_Label", "Umbral Eclipse"),
                    defaultDesc = Tr("TM_ShadowEclipse_Desc", "Cloak in living shadow (+30% melee dodge, +25% movement speed, +25% melee lethality; amplified by +35% when united with Shadow magic)."),
                    icon = TorannMagicDefOf.TM_VeilOfShadows?.uiIcon ?? TexCommand.DesirePower,
                    action = () => TM_SyncedCommands.ActivateShadowUmbralEclipse(pawn)
                };
                if (now < ready)
                    cmd.Disable(Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0")));
                yield return cmd;
            }
        }

        public static IEnumerable<FloatMenuOption> GetCircleOptions(Pawn pawn, Building_TMMagicCircle circle)
        {
            if (pawn == null || circle == null || !circle.Spawned || circle.Faction != pawn.Faction)
                yield break;

            // Dual-Domain Shadow Awakening
            if (ClassIdentity.TryGetState(pawn, out var state)
                && state.Find(ShadowWalkerMartialPath.ClassId)?.Stage == InitiationStage.Ascended
                && (state.Vocation & Vocation.Mage) == 0)
            {
                string label = Tr("TM_ShadowDualAwaken_Option", "Awaken Arcane Half of The Shadow (Book of Shadow + 50 Raw Magicyte)");
                if (CanAwakenDualShadow(pawn, circle, out _, out _))
                    yield return new FloatMenuOption(label, () => TM_SyncedCommands.AwakenDualShadow(pawn, circle));
                else
                    yield return new FloatMenuOption(label + " (" + Tr("TM_MissingReagents", "missing reagents near circle") + ")", null);
            }

            // Solo Ascended Demon Invocation
            if (IsAscendedDemonologist(pawn))
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                int ready = GameComponent_CombatClassModernization.CurrentState?.SoloDemonReady(pawn) ?? 0;
                string label = Tr("TM_SoloDemon_Option", "Invoke Pact Demon Guardian (120 Raw Magicyte)");
                ThingDef magDef = TorannMagicDefOf.RawMagicyte ?? DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
                if (now < ready)
                    yield return new FloatMenuOption(label + " (" + Tr("TM_AbilityOnCooldown", "Cooldown: {0}s", ((ready - now) / 60f).ToString("F0")) + ")", null);
                else if (FindAccessibleItem(pawn, circle, magDef, 120) == null)
                    yield return new FloatMenuOption(label + " (" + Tr("TM_MissingReagents", "missing 120 Raw Magicyte near circle") + ")", null);
                else
                    yield return new FloatMenuOption(label, () => TM_SyncedCommands.InvokeSoloDemon(pawn, circle));
            }
        }
    }
}
