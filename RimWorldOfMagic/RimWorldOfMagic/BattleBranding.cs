using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    // Battle branding: while drafted, a brander with the toggle on brands the nearest drafted ally (or own golem)
    // within Radius that lacks a chosen brand, one brand every PulseTicks. Same effect, mana and XP as a manual cast.
    // Keeps ManaReserve and never adds a brand link that would drop mana regen below MinRegen.
    public static class BattleBranding
    {
        public const float Radius = 40f;
        public const int PulseTicks = 120;
        // Mod settings (default 20% each). MinRegen: lowest mana regen (1 = 100%) a new brand link may leave; manual brand casts use it too
        public static float ManaReserve => ModOptions.ExtendedSettings.Get.brandManaReserve;
        public static float MinRegen => ModOptions.ExtendedSettings.Get.brandMinRegen;

        public enum Block { None, Mana, Regen }

        public sealed class BrandSpell
        {
            public TMAbilityDef ability;
            public HediffDef hediff;
            public Verb_Brand verb;
            public BrandTargetsExtension targets;
        }

        private static List<BrandSpell> all;

        // Every ability whose verb is a Verb_Brand, so new brands join without changes here
        public static List<BrandSpell> All
        {
            get
            {
                if (all != null) return all;
                all = new List<BrandSpell>();
                foreach (TMAbilityDef def in DefDatabase<TMAbilityDef>.AllDefsListForReading)
                {
                    Type verbClass = def.MainVerb?.verbClass;
                    if (verbClass == null || verbClass.IsAbstract || !typeof(Verb_Brand).IsAssignableFrom(verbClass)) continue;
                    try
                    {
                        var verb = (Verb_Brand)Activator.CreateInstance(verbClass);
                        HediffDef hediff = verb.BrandEffect;
                        if (hediff != null)
                            all.Add(new BrandSpell { ability = def, hediff = hediff, verb = verb, targets = def.GetModExtension<BrandTargetsExtension>() });
                    }
                    catch (Exception e)
                    {
                        Log.Warning("[TM] Battle branding skips " + def.defName + ": " + e.Message);
                    }
                }
                return all;
            }
        }

        public static List<BrandSpell> Known(Pawn p)
        {
            var powers = p?.GetCompAbilityUserMagic()?.AbilityData?.Powers;
            if (powers == null) return new List<BrandSpell>();
            return All.Where(b => powers.Any(x => x?.Def == b.ability) && !Golems.Extended.GolemFeatureToggles.BrandOff(b.hediff)).ToList();
        }

        // Regen one more brand link costs; same formula as CompAbilityUserMagic.ResolveEnchantments
        public static float BrandUpkeep(CompAbilityUserMagic comp)
        {
            TMAbilityDef branding = TorannMagicDefOf.TM_Branding;
            if (branding == null || comp?.MagicData == null) return 0f;
            float cost = comp.SustainedUpkeep(branding, true).Regen;
            if (comp.sigilSurging)
                cost *= 5f * (1f - .1f * (comp.MagicData.GetSkill_Efficiency(TorannMagicDefOf.TM_SigilSurge)?.level ?? 0));
            if (comp.sigilDraining)
                cost *= 1.5f * (1f - .2f * (comp.MagicData.GetSkill_Efficiency(TorannMagicDefOf.TM_SigilDrain)?.level ?? 0));
            return Mathf.Max(0f, cost);
        }

        // True if branding target adds a new link that drops a player brander's regen below MinRegen
        public static bool RegenBlocked(CompAbilityUserMagic comp, Pawn target, HediffDef brand, out float regenAfter)
        {
            regenAfter = comp?.mpRegenRate ?? 1f;
            if (comp?.Pawn?.Faction != Faction.OfPlayer || target?.health?.hediffSet == null || brand == null) return false;
            Hediff held = target.health.hediffSet.GetFirstHediffOfDef(brand);
            if (held?.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn == comp.Pawn) return false; // a refresh adds no link
            float upkeep = BrandUpkeep(comp);
            if (upkeep <= 0f) return false;
            regenAfter = comp.mpRegenRate - upkeep;
            return regenAfter < MinRegen;
        }

        public static string RegenBlockedText(Pawn brander, CompAbilityUserMagic comp, float regenAfter)
            => "TM_BrandBlockedRegen".Translate(brander.LabelShort, Pct(comp.mpRegenRate), Pct(regenAfter), Pct(MinRegen));

        public static int Pct(float f) => Mathf.RoundToInt(f * 100f);

        // Tries one brand for one brander; true if a brand was cast
        public static bool TryPulse(Pawn caster, GameComponent_BattleBranding state)
        {
            if (caster?.Map == null || caster.Dead || caster.Downed || !caster.Drafted)
            {
                state.SetBlock(caster, Block.None);
                return false;
            }
            CompAbilityUserMagic comp = caster.GetCompAbilityUserMagic();
            Need_Mana mana = comp?.Mana;
            if (mana == null || !comp.IsMagicUser)
            {
                state.SetBlock(caster, Block.None);
                return false;
            }
            List<BrandSpell> chosen = Known(caster).Where(b => state.IsChosen(caster, b.ability.defName)).ToList();
            if (chosen.Count == 0)
            {
                state.SetBlock(caster, Block.None);
                return false;
            }

            Map map = caster.Map;
            IEnumerable<Pawn> targets = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)
                .Where(t => t != caster && !t.Dead && (t.Drafted || IsGolemOf(t, caster)) && t.health?.hediffSet != null
                    && !t.Position.Fogged(map) && t.Position.DistanceTo(caster.Position) <= Radius)
                .OrderBy(t => t.Position.DistanceToSquared(caster.Position));

            float reserve = ManaReserve * Mathf.Max(0.01f, mana.MaxLevel);
            foreach (Pawn t in targets)
            {
                foreach (BrandSpell b in chosen)
                {
                    if (t.health.hediffSet.HasHediff(b.hediff)) continue; // already branded, by anyone
                    if (!b.verb.Accepts(caster, t) || (b.targets != null && !b.targets.Allows(t))) continue;
                    float cost = comp.ActualManaCost(b.ability);
                    if (mana.CurLevel - cost < reserve)
                    {
                        state.SetBlock(caster, Block.Mana);
                        return false;
                    }
                    if (RegenBlocked(comp, t, b.hediff, out float after))
                    {
                        state.SetBlock(caster, Block.Regen, after, comp.mpRegenRate);
                        return false;
                    }
                    if (!Cast(caster, comp, t, b, cost)) continue;
                    state.SetBlock(caster, Block.None);
                    return true;
                }
            }
            state.SetBlock(caster, Block.None); // nothing left to brand
            return false;
        }

        private static bool IsGolemOf(Pawn t, Pawn caster) => t.TryGetComp<Golems.CompGolem>()?.pawnMaster == caster;

        private static bool Cast(Pawn caster, CompAbilityUserMagic comp, Pawn target, BrandSpell b, float cost)
        {
            TM_Action.UpdateBrand(target, caster, comp, b.hediff);
            var marker = target.health.hediffSet.GetFirstHediffOfDef(b.hediff)?.TryGetComp<HediffComp_BrandingBase>();
            if (marker == null) return false;
            marker.BranderPawn = caster;
            comp.Mana.UseMagicPower(cost);
            float xpMultiplier = ModOptions.Settings.Instance?.xpMultiplier ?? 1f;
            comp.MagicUserXP += Mathf.Clamp((int)(b.ability.manaCost * 300f * comp.xpGain * xpMultiplier), 0, 9999);
            if (target.Map != null) b.verb.DrawBrandEffect(target);
            return true;
        }
    }

    // On a brand's TMAbilityDef: battle branding casts it only on magic users and the listed races
    public class BrandTargetsExtension : DefModExtension
    {
        public bool magicUsersOnly;
        public List<ThingDef> alsoRaces;

        public bool Allows(Pawn t)
            => !magicUsersOnly || t.GetCompAbilityUserMagic()?.IsMagicUser == true || (alsoRaces?.Contains(t.def) ?? false);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class BattleBrandingGizmo
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            try
            {
                Pawn p = __instance;
                if (p == null || !ModOptions.ExtendedSettings.Get.battleBranding) return;
                if (!p.IsColonistPlayerControlled || Find.Selector?.IsSelected(p) != true) return;
                List<BattleBranding.BrandSpell> known = BattleBranding.Known(p);
                if (known.Count == 0) return;
                __result = __result.Concat(new Gizmo[] { new Command_BattleBranding(p, known) });
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[TM] Battle branding button failed; it is hidden. " + e, 0x5EB4A11);
            }
        }
    }

    public class Command_BattleBranding : Command_Toggle
    {
        private readonly Pawn pawn;
        private readonly List<BattleBranding.BrandSpell> known;

        public Command_BattleBranding(Pawn pawn, List<BattleBranding.BrandSpell> known)
        {
            this.pawn = pawn;
            this.known = known;
            GameComponent_BattleBranding state = GameComponent_BattleBranding.Get();
            defaultLabel = "TM_BattleBranding".Translate();
            string chosen = string.Join(", ", known.Where(b => state != null && state.IsChosen(pawn, b.ability.defName)).Select(b => b.ability.label));
            defaultDesc = "TM_BattleBrandingDesc".Translate((int)BattleBranding.Radius,
                string.IsNullOrEmpty(chosen) ? "TM_BattleBrandingNone".Translate().ToString() : chosen);
            CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
            if (comp != null)
            {
                defaultDesc += "\n\n" + "TM_BattleBrandingRegen".Translate(BattleBranding.Pct(comp.mpRegenRate),
                    BattleBranding.Pct(BattleBranding.BrandUpkeep(comp)), BattleBranding.Pct(BattleBranding.MinRegen));
            }
            BattleBranding.Block block = state?.GetBlock(pawn) ?? BattleBranding.Block.None;
            if (block != BattleBranding.Block.None && state.IsEnabled(pawn))
            {
                defaultLabel = "TM_BattleBrandingPaused".Translate();
                string why = block == BattleBranding.Block.Regen
                    ? "TM_BattleBrandBlockedRegenShort".Translate(BattleBranding.Pct(BattleBranding.MinRegen)).ToString()
                    : "TM_BattleBrandBlockedManaShort".Translate(BattleBranding.Pct(BattleBranding.ManaReserve)).ToString();
                defaultDesc += "\n\n" + why.Colorize(ColorLibrary.RedReadable);
            }
            icon = TorannMagicDefOf.TM_Branding?.uiIcon ?? known[0].ability.uiIcon ?? BaseContent.BadTex;
            isActive = () => GameComponent_BattleBranding.Get()?.IsEnabled(pawn) ?? false;
            toggleAction = () =>
            {
                GameComponent_BattleBranding s = GameComponent_BattleBranding.Get();
                s?.SetEnabled(pawn, !s.IsEnabled(pawn));
            };
        }

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                GameComponent_BattleBranding state = GameComponent_BattleBranding.Get();
                if (state == null) yield break;
                foreach (BattleBranding.BrandSpell b in known)
                {
                    string defName = b.ability.defName;
                    bool on = state.IsChosen(pawn, defName);
                    string label = (on ? "[x] " : "[  ] ") + b.ability.label.CapitalizeFirst();
                    yield return new FloatMenuOption(label, () => state.SetChosen(pawn, defName, !on));
                }
            }
        }
    }

    // Per-pawn battle branding settings, saved with the game; pulses every PulseTicks
    public sealed class GameComponent_BattleBranding : GameComponent
    {
        private const int MoteEvery = 600;
        private const int SameMessageEvery = 2500;

        private List<string> enabled = new List<string>();
        private Dictionary<string, string> chosen = new Dictionary<string, string>();
        // branders already given the "on for new branders" default (mod setting)
        private List<string> defaulted = new List<string>();

        // Not saved: why each brander's last pulse cast nothing, and when the player was last told
        private readonly Dictionary<string, BattleBranding.Block> blocks = new Dictionary<string, BattleBranding.Block>();
        private readonly Dictionary<string, int> lastMote = new Dictionary<string, int>();
        private readonly Dictionary<string, int> lastMessageTick = new Dictionary<string, int>();
        private readonly Dictionary<string, BattleBranding.Block> lastMessageBlock = new Dictionary<string, BattleBranding.Block>();

        public GameComponent_BattleBranding(Game game)
        {
        }

        public static GameComponent_BattleBranding Get() => Current.Game?.GetComponent<GameComponent_BattleBranding>();

        public BattleBranding.Block GetBlock(Pawn p)
            => p != null && blocks.TryGetValue(p.ThingID, out BattleBranding.Block b) ? b : BattleBranding.Block.None;

        // Records why a pulse cast nothing and tells the player: a message on change, floating text every 10 s
        public void SetBlock(Pawn p, BattleBranding.Block block, float regenAfter = 0f, float regenNow = 0f)
        {
            if (p == null) return;
            string id = p.ThingID;
            BattleBranding.Block prev = GetBlock(p);
            blocks[id] = block;
            if (block == BattleBranding.Block.None) return;
            int now = Find.TickManager.TicksGame;
            bool regen = block == BattleBranding.Block.Regen;

            if (prev != block)
            {
                bool sameAsLast = lastMessageBlock.TryGetValue(id, out BattleBranding.Block lb) && lb == block
                    && lastMessageTick.TryGetValue(id, out int lt) && now - lt < SameMessageEvery;
                if (!sameAsLast)
                {
                    string text = regen
                        ? "TM_BattleBrandBlockedRegen".Translate(p.LabelShort, BattleBranding.Pct(regenNow), BattleBranding.Pct(regenAfter), BattleBranding.Pct(BattleBranding.MinRegen)).ToString()
                        : "TM_BattleBrandBlockedMana".Translate(p.LabelShort, BattleBranding.Pct(BattleBranding.ManaReserve)).ToString();
                    Messages.Message(text, p, regen ? MessageTypeDefOf.NegativeEvent : MessageTypeDefOf.CautionInput, false);
                    lastMessageBlock[id] = block;
                    lastMessageTick[id] = now;
                }
            }

            if (p.Map != null && (prev != block || !lastMote.TryGetValue(id, out int lm) || now - lm >= MoteEvery))
            {
                string mote = (regen ? "TM_BattleBrandMoteRegen" : "TM_BattleBrandMoteMana").Translate();
                MoteMaker.ThrowText(p.DrawPos, p.Map, mote, regen ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.85f, 0.3f), 3.5f);
                lastMote[id] = now;
            }
        }

        public bool IsEnabled(Pawn p) => p != null && enabled.Contains(p.ThingID);

        public void SetEnabled(Pawn p, bool on)
        {
            if (p == null) return;
            enabled.Remove(p.ThingID);
            if (on) enabled.Add(p.ThingID);
        }

        public bool IsChosen(Pawn p, string brand)
        {
            if (p == null || !chosen.TryGetValue(p.ThingID, out string s) || string.IsNullOrEmpty(s)) return false;
            return s.Split(',').Contains(brand);
        }

        public void SetChosen(Pawn p, string brand, bool on)
        {
            if (p == null) return;
            chosen.TryGetValue(p.ThingID, out string s);
            List<string> list = string.IsNullOrEmpty(s) ? new List<string>() : s.Split(',').ToList();
            list.Remove(brand);
            if (on) list.Add(brand);
            chosen[p.ThingID] = string.Join(",", list);
        }

        // Mod setting "on for new branders": a colonist who knows a brand starts with battle branding on, once
        private void ApplyDefaults()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (defaulted.Contains(p.ThingID) || BattleBranding.Known(p).Count == 0) continue;
                    defaulted.Add(p.ThingID);
                    SetEnabled(p, true);
                }
            }
        }

        public override void GameComponentTick()
        {
            ModOptions.ExtendedSettings s = ModOptions.ExtendedSettings.Get;
            if (!s.battleBranding) return;
            if (s.battleBrandingDefaultOn && Find.TickManager.TicksGame % 2500 == 0)
            {
                try
                {
                    ApplyDefaults();
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("[TM] Battle branding default failed; skipped. " + e, 0x5EB4A13);
                }
            }
            if (enabled.Count == 0 || Find.TickManager.TicksGame % BattleBranding.PulseTicks != 0) return;
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.ToList())
                {
                    if (!IsEnabled(p)) continue;
                    try
                    {
                        BattleBranding.TryPulse(p, this);
                    }
                    catch (Exception e)
                    {
                        Log.ErrorOnce("[TM] Battle branding failed for " + p.LabelShort + "; skipped. " + e, p.thingIDNumber ^ 0x5EB4A12);
                    }
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref enabled, "tmBattleBrandEnabled", LookMode.Value);
            Scribe_Collections.Look(ref chosen, "tmBattleBrandChosen", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref defaulted, "tmBattleBrandDefaulted", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (enabled == null) enabled = new List<string>();
                if (chosen == null) chosen = new Dictionary<string, string>();
                if (defaulted == null) defaulted = new List<string>();
            }
        }
    }
}
