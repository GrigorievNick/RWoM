using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.Hud
{
    public enum HudResourceKind : byte
    {
        Mana = 0,
        Stamina = 1,
        Spirit = 2,
        Light = 3,
        SpiritOfLight = 4,
        Psionic = 5,
        Hate = 6,
        Blood = 7,
        Chi = 8,
        Herbs = 9,
        Custom = 10
    }

    public sealed class HudResourceEntry
    {
        public HudResourceKind Kind;
        public Color CustomColor;
        public string Label = string.Empty;
        public float Current;
        public float Max;
        public float FillPercent;
        public float ReservedCapFraction;
        public bool HasNetPerDay;
        public float NetPerDay;
        public bool LowWarning;
        public bool IsPrimary;
        public string Tooltip = string.Empty;
    }

    public sealed class GameComponent_PinnedResourceHud : GameComponent
    {
        public const int MaxPinnedPawns = 8;

        private List<int> pinnedPawnIds = new List<int>();
        public float posXFrac = 0.015f;
        public float posYFrac = 0.16f;
        public bool collapsed;

        public IReadOnlyList<int> PinnedPawnIds => pinnedPawnIds;

        public GameComponent_PinnedResourceHud(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // Stored as plain integer thingIDNumbers (LookMode.Value) so destroyed/off-map/corpse
            // references can never trigger Scribe "referenced but is not deep-saved" warnings.
            Scribe_Collections.Look(ref pinnedPawnIds, "tmPinnedResourcePawnIds", LookMode.Value);
            Scribe_Values.Look(ref posXFrac, "tmPinnedHudPosXFrac", 0.015f);
            Scribe_Values.Look(ref posYFrac, "tmPinnedHudPosYFrac", 0.16f);
            Scribe_Values.Look(ref collapsed, "tmPinnedHudCollapsed", false);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pinnedPawnIds == null)
                {
                    pinnedPawnIds = new List<int>();
                }
                else
                {
                    DeduplicateAndClamp();
                }
                posXFrac = Mathf.Clamp01(posXFrac);
                posYFrac = Mathf.Clamp01(posYFrac);
                TMPinnedResourceHud.InvalidateCache();
            }
        }

        private void DeduplicateAndClamp()
        {
            var seen = new HashSet<int>();
            for (int i = pinnedPawnIds.Count - 1; i >= 0; i--)
            {
                int id = pinnedPawnIds[i];
                if (id <= 0 || !seen.Add(id))
                {
                    pinnedPawnIds.RemoveAt(i);
                }
            }
            if (pinnedPawnIds.Count > MaxPinnedPawns)
            {
                pinnedPawnIds.RemoveRange(MaxPinnedPawns, pinnedPawnIds.Count - MaxPinnedPawns);
            }
        }

        public bool ContainsId(int thingId)
            => thingId > 0 && pinnedPawnIds != null && pinnedPawnIds.Contains(thingId);

        public bool AddId(int thingId)
        {
            if (thingId <= 0) return false;
            pinnedPawnIds ??= new List<int>();
            if (pinnedPawnIds.Contains(thingId)) return false;
            if (pinnedPawnIds.Count >= MaxPinnedPawns)
            {
                pinnedPawnIds.RemoveAt(0);
            }
            pinnedPawnIds.Add(thingId);
            TMPinnedResourceHud.InvalidateCache();
            return true;
        }

        public bool RemoveId(int thingId)
        {
            if (thingId <= 0 || pinnedPawnIds == null) return false;
            bool removed = pinnedPawnIds.Remove(thingId);
            if (removed) TMPinnedResourceHud.InvalidateCache();
            return removed;
        }

        public void ClearAll()
        {
            if (pinnedPawnIds == null || pinnedPawnIds.Count == 0) return;
            pinnedPawnIds.Clear();
            TMPinnedResourceHud.InvalidateCache();
        }
    }

    public static class TMPinnedResourceHud
    {
        private const float WidgetWidth = 216f;
        private const float HeaderHeight = 20f;
        private const float Padding = 6f;
        private const float PawnHeaderHeight = 20f;
        private const float PrimaryBarHeight = 15f;
        private const float SecondaryBarHeight = 12f;
        private const float BarGap = 2f;
        private const float PawnBlockGap = 5f;
        private const float ScreenEdgeMargin = 4f;

        private static readonly List<Pawn> CachedPawns = new List<Pawn>();
        private static int cacheTick = -99999;
        private static int cacheMapId = -99999;
        private static int cacheRevision = 1;

        private static bool isDragging;
        private static Vector2 dragOffset;
        private static int lastClickedPawnId = -1;
        private static float lastClickRealtime = -10f;

        public static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : fallback;

        public static string TrFmt(string key, string fallbackFmt, string arg0)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate()
                ? key.Translate(arg0).ToString()
                : string.Format(fallbackFmt, arg0);

        public static GameComponent_PinnedResourceHud GetComponent(Game game = null)
        {
            Game g = game ?? Current.Game;
            if (g?.components == null) return null;
            for (int i = 0; i < g.components.Count; i++)
            {
                if (g.components[i] is GameComponent_PinnedResourceHud comp)
                    return comp;
            }
            var created = new GameComponent_PinnedResourceHud(g);
            g.components.Add(created);
            return created;
        }

        public static void InvalidateCache()
        {
            unchecked { cacheRevision++; }
            cacheTick = -99999;
            CachedPawns.Clear();
        }

        public static Pawn CanonicalPawn(Pawn pawn, Pawn possessionHost = null)
        {
            if (possessionHost != null && !possessionHost.Destroyed && !possessionHost.Dead)
                return possessionHost;
            if (pawn != null && ClassProgression.SpiritRebirthState.TryGet(pawn, out var state)
                && state.HasValidHost(pawn) && !state.Host.Destroyed && !state.Host.Dead)
                return state.Host;
            return pawn;
        }

        public static bool CanPinPawn(Pawn pawn, Pawn possessionHost = null)
        {
            Pawn target = CanonicalPawn(pawn, possessionHost);
            if (target == null || target.Destroyed || target.Dead || target.thingIDNumber <= 0)
                return false;
            bool playerControlled = target.Faction?.IsPlayer == true
                || target.IsColonist
                || target.IsSlaveOfColony
                || target.IsPrisonerOfColony;
            if (!playerControlled) return false;
            return HasTrackableResources(target);
        }

        public static bool HasTrackableResources(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.health?.hediffSet == null)
                return false;
            CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
            CompAbilityUserMight compMight = pawn.GetCompAbilityUserMight();
            bool isMage = compMagic != null && compMagic.IsMagicUser && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) != true;
            bool isFighter = compMight != null && compMight.IsMightUser;
            if (isMage && compMagic.Mana != null) return true;
            if (isFighter && compMight.Stamina != null) return true;
            if (TM_Calc.IsPossessedByOrIsSpirit(pawn) && EnergyStatusMetrics.ResolveSpiritNeed(pawn) != null) return true;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffDef def = hediffs[i]?.def;
                if (def == null) continue;
                if (def == TorannMagicDefOf.TM_LightCapacitanceHD
                    || def == TorannMagicDefOf.TM_PsionicHD
                    || def == TorannMagicDefOf.TM_BloodHD
                    || def == TorannMagicDefOf.TM_ChiHD
                    || def == TorannMagicDefOf.TM_ApothecaryHerbsHD
                    || IsHateHediff(def))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsHateHediff(HediffDef def)
            => def != null && (def == TorannMagicDefOf.TM_HateHD
                || def == TorannMagicDefOf.TM_HateHD_I
                || def == TorannMagicDefOf.TM_HateHD_II
                || def == TorannMagicDefOf.TM_HateHD_III
                || def == TorannMagicDefOf.TM_HateHD_IV
                || def == TorannMagicDefOf.TM_HateHD_V);

        public static bool IsPinned(Pawn pawn, Pawn possessionHost = null, Game game = null)
        {
            Pawn target = CanonicalPawn(pawn, possessionHost);
            if (target == null) return false;
            var comp = GetComponent(game);
            return comp != null && comp.ContainsId(target.thingIDNumber);
        }

        public static bool Pin(Pawn pawn, Pawn possessionHost = null, Game game = null)
        {
            Pawn target = CanonicalPawn(pawn, possessionHost);
            if (target == null || target.thingIDNumber <= 0) return false;
            var comp = GetComponent(game);
            return comp != null && comp.AddId(target.thingIDNumber);
        }

        public static bool Unpin(Pawn pawn, Pawn possessionHost = null, Game game = null)
        {
            Pawn target = CanonicalPawn(pawn, possessionHost);
            if (target == null || target.thingIDNumber <= 0) return false;
            var comp = GetComponent(game);
            return comp != null && comp.RemoveId(target.thingIDNumber);
        }

        public static bool TogglePin(Pawn pawn, Pawn possessionHost = null, Game game = null)
        {
            if (IsPinned(pawn, possessionHost, game))
            {
                Unpin(pawn, possessionHost, game);
                return false;
            }
            Pin(pawn, possessionHost, game);
            return true;
        }

        public static void ResetPosition(Game game = null)
        {
            var comp = GetComponent(game);
            if (comp == null) return;
            comp.posXFrac = 0.015f;
            comp.posYFrac = 0.16f;
            comp.collapsed = false;
        }

        public static Rect ClampWindowRect(Rect desired, float screenW, float screenH)
        {
            float maxX = Mathf.Max(ScreenEdgeMargin, screenW - desired.width - ScreenEdgeMargin);
            float maxY = Mathf.Max(ScreenEdgeMargin, screenH - desired.height - ScreenEdgeMargin);
            float clampedX = Mathf.Clamp(desired.x, ScreenEdgeMargin, maxX);
            float clampedY = Mathf.Clamp(desired.y, ScreenEdgeMargin, maxY);
            return new Rect(Mathf.Round(clampedX), Mathf.Round(clampedY), desired.width, desired.height);
        }

        public static List<HudResourceEntry> CollectResourceEntries(Pawn pawn)
        {
            var list = new List<HudResourceEntry>(3);
            if (pawn == null || pawn.Destroyed || pawn.Dead || pawn.health?.hediffSet == null)
                return list;

            CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
            CompAbilityUserMight compMight = pawn.GetCompAbilityUserMight();
            bool isMage = compMagic != null && compMagic.IsMagicUser && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) != true;
            bool isFighter = compMight != null && compMight.IsMightUser;

            if (isMage && compMagic.Mana != null)
            {
                TMResourceBreakdown manaBd = TMUpkeepBreakdown.BuildMana(pawn);
                float cur = manaBd.CurrentPoints;
                float max = Mathf.Max(0.01f, manaBd.EffectiveMaxPoints);
                float fill = Mathf.Clamp01(cur / max);
                bool lowWarn = fill < 0.20f || (manaBd.NetPointsPerDay < -5f && fill < 0.35f);
                list.Add(new HudResourceEntry
                {
                    Kind = HudResourceKind.Mana,
                    Label = manaBd.ResourceLabel,
                    Current = cur,
                    Max = manaBd.EffectiveMaxPoints,
                    FillPercent = fill,
                    ReservedCapFraction = manaBd.ReservedCapFraction,
                    HasNetPerDay = true,
                    NetPerDay = manaBd.NetPointsPerDay,
                    LowWarning = lowWarn,
                    IsPrimary = true,
                    Tooltip = TMUpkeepBreakdown.FormatTooltipSection(manaBd)
                });
            }

            if (isFighter && compMight.Stamina != null)
            {
                TMResourceBreakdown stamBd = TMUpkeepBreakdown.BuildStamina(pawn);
                float cur = stamBd.CurrentPoints;
                float max = Mathf.Max(0.01f, stamBd.EffectiveMaxPoints);
                float fill = Mathf.Clamp01(cur / max);
                list.Add(new HudResourceEntry
                {
                    Kind = HudResourceKind.Stamina,
                    Label = stamBd.ResourceLabel,
                    Current = cur,
                    Max = stamBd.EffectiveMaxPoints,
                    FillPercent = fill,
                    ReservedCapFraction = stamBd.ReservedCapFraction,
                    HasNetPerDay = true,
                    NetPerDay = stamBd.NetPointsPerDay,
                    LowWarning = fill < 0.15f && stamBd.NetPointsPerDay < -5f,
                    IsPrimary = list.Count == 0,
                    Tooltip = TMUpkeepBreakdown.FormatTooltipSection(stamBd)
                });
            }

            Need_Spirit spiritNeed = TM_Calc.IsPossessedByOrIsSpirit(pawn) ? EnergyStatusMetrics.ResolveSpiritNeed(pawn) : null;
            if (spiritNeed != null)
            {
                float max = Mathf.Max(0.01f, spiritNeed.MaxLevel);
                float fill = Mathf.Clamp01(spiritNeed.CurLevel / max);
                string label = !string.IsNullOrEmpty(spiritNeed.def?.label) ? spiritNeed.def.LabelCap.ToString() : "Spirit";
                list.Add(new HudResourceEntry
                {
                    Kind = HudResourceKind.Spirit,
                    Label = label,
                    Current = spiritNeed.CurLevel,
                    Max = spiritNeed.MaxLevel,
                    FillPercent = fill,
                    LowWarning = fill < 0.20f,
                    IsPrimary = list.Count == 0,
                    Tooltip = $"{label}: {spiritNeed.CurLevel:F0} / {spiritNeed.MaxLevel:F0}"
                });
            }

            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            Hediff lightHd = null;
            Hediff psiHd = null;
            Hediff hateHd = null;
            Hediff bloodHd = null;
            Hediff chiHd = null;
            Hediff herbsHd = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff hd = hediffs[i];
                HediffDef def = hd?.def;
                if (def == null) continue;
                if (def == TorannMagicDefOf.TM_LightCapacitanceHD) lightHd ??= hd;
                else if (def == TorannMagicDefOf.TM_PsionicHD) psiHd ??= hd;
                else if (IsHateHediff(def)) hateHd = hd;
                else if (def == TorannMagicDefOf.TM_BloodHD) bloodHd ??= hd;
                else if (def == TorannMagicDefOf.TM_ChiHD) chiHd ??= hd;
                else if (def == TorannMagicDefOf.TM_ApothecaryHerbsHD) herbsHd ??= hd;
            }

            if (lightHd != null)
            {
                HediffComp_LightCapacitance lc = lightHd.TryGetComp<HediffComp_LightCapacitance>();
                if (lc != null)
                {
                    float max = Mathf.Max(0.01f, lc.LightEnergyMax);
                    string lbl = !string.IsNullOrEmpty(lightHd.def?.label) ? lightHd.def.LabelCap.ToString() : "Light";
                    list.Add(new HudResourceEntry
                    {
                        Kind = HudResourceKind.Light,
                        Label = lbl,
                        Current = lc.LightEnergy,
                        Max = lc.LightEnergyMax,
                        FillPercent = Mathf.Clamp01(lc.LightEnergy / max),
                        IsPrimary = list.Count == 0,
                        Tooltip = $"{lbl}: {lc.LightEnergy:F1} / {lc.LightEnergyMax:F0} ({lc.LightPotency * 100f:F0}%)"
                    });
                }
            }

            void AddExtraHediff(Hediff hd, HudResourceKind kind, HediffDef boostDef = null, float fallbackMax = 100f)
            {
                if (hd == null) return;
                float max = (hd as HediffWithCompsExtra)?.MaxSeverity ?? fallbackMax;
                if (kind == HudResourceKind.Chi)
                {
                    max = hd.TryGetComp<HediffComp_Chi>()?.maxSev ?? max;
                }
                if (boostDef != null)
                {
                    max += pawn.health.hediffSet.GetFirstHediffOfDef(boostDef)?.Severity ?? 0f;
                }
                string lbl = (hd as HediffWithCompsExtra)?.GizmoLabel
                    ?? (!string.IsNullOrEmpty(hd.def?.label) ? hd.def.LabelCap.ToString() : kind.ToString());
                list.Add(new HudResourceEntry
                {
                    Kind = kind,
                    Label = lbl,
                    Current = hd.Severity,
                    Max = max,
                    FillPercent = Mathf.Clamp01(hd.Severity / Mathf.Max(0.01f, max)),
                    IsPrimary = list.Count == 0,
                    Tooltip = $"{lbl}: {hd.Severity:F0} / {max:F0}"
                });
            }

            AddExtraHediff(bloodHd, HudResourceKind.Blood, TorannMagicDefOf.TM_Artifact_BloodBoostHD);
            AddExtraHediff(psiHd, HudResourceKind.Psionic, TorannMagicDefOf.TM_Artifact_PsionicBoostHD);
            AddExtraHediff(hateHd, HudResourceKind.Hate, TorannMagicDefOf.TM_Artifact_HateBoostHD);
            AddExtraHediff(chiHd, HudResourceKind.Chi);
            AddExtraHediff(herbsHd, HudResourceKind.Herbs);

            foreach (var custom in new[] { compMagic?.customClass, compMight?.customClass })
            {
                if (custom?.showHediffOnGizmo == true && custom.classHediff != null
                    && custom.classHediff != TorannMagicDefOf.TM_PsionicHD
                    && custom.classHediff != TorannMagicDefOf.TM_BloodHD
                    && custom.classHediff != TorannMagicDefOf.TM_ChiHD
                    && custom.classHediff != TorannMagicDefOf.TM_ApothecaryHerbsHD
                    && !IsHateHediff(custom.classHediff))
                {
                    if (pawn.health.hediffSet.GetFirstHediffOfDef(custom.classHediff) is HediffWithCompsExtra customHd)
                    {
                        float max = Mathf.Max(0.01f, customHd.MaxSeverity);
                        string lbl = customHd.GizmoLabel ?? custom.classHediff.LabelCap.ToString();
                        list.Add(new HudResourceEntry
                        {
                            Kind = HudResourceKind.Custom,
                            CustomColor = custom.classIconColor,
                            Label = lbl,
                            Current = customHd.Severity,
                            Max = customHd.MaxSeverity,
                            FillPercent = Mathf.Clamp01(customHd.Severity / max),
                            IsPrimary = list.Count == 0,
                            Tooltip = $"{lbl}: {customHd.Severity:F0} / {customHd.MaxSeverity:F0}"
                        });
                    }
                }
            }

            return list;
        }

        public static IReadOnlyList<Pawn> ResolvePinnedPawns(Game game = null)
        {
            var comp = GetComponent(game);
            if (comp == null || comp.PinnedPawnIds.Count == 0)
            {
                CachedPawns.Clear();
                return CachedPawns;
            }

            int now = Find.TickManager?.TicksGame ?? 0;
            int mapId = Find.CurrentMap?.uniqueID ?? -1;
            if (now == cacheTick && mapId == cacheMapId && CachedPawns.Count > 0)
            {
                return CachedPawns;
            }

            cacheTick = now;
            cacheMapId = mapId;
            CachedPawns.Clear();

            Game g = game ?? Current.Game;
            if (g == null) return CachedPawns;

            IReadOnlyList<int> ids = comp.PinnedPawnIds;
            for (int idx = 0; idx < ids.Count; idx++)
            {
                int targetId = ids[idx];
                Pawn found = FindLivePlayerPawnById(g, targetId);
                if (found != null && !CachedPawns.Contains(found))
                {
                    CachedPawns.Add(found);
                }
            }
            return CachedPawns;
        }

        private static Pawn FindLivePlayerPawnById(Game game, int thingId)
        {
            if (thingId <= 0 || game == null) return null;

            Map currentMap = Find.CurrentMap;
            if (currentMap?.mapPawns?.AllPawnsSpawned != null)
            {
                var list = currentMap.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < list.Count; i++)
                {
                    Pawn p = list[i];
                    if (p != null && p.thingIDNumber == thingId && !p.Destroyed && !p.Dead)
                        return p;
                }
            }

            if (game.Maps != null)
            {
                for (int m = 0; m < game.Maps.Count; m++)
                {
                    Map map = game.Maps[m];
                    if (map == null || map == currentMap || map.mapPawns?.AllPawnsSpawned == null) continue;
                    var list = map.mapPawns.AllPawnsSpawned;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Pawn p = list[i];
                        if (p != null && p.thingIDNumber == thingId && !p.Destroyed && !p.Dead)
                            return p;
                    }
                }
            }

            List<Caravan> caravans = Find.WorldObjects?.Caravans;
            if (caravans != null)
            {
                for (int c = 0; c < caravans.Count; c++)
                {
                    List<Pawn> list = caravans[c]?.PawnsListForReading;
                    if (list == null) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Pawn p = list[i];
                        if (p != null && p.thingIDNumber == thingId && !p.Destroyed && !p.Dead)
                            return p;
                    }
                }
            }

            return null;
        }

        private static Texture2D GetFillTexture(HudResourceEntry entry)
        {
            return entry.Kind switch
            {
                HudResourceKind.Mana => TMResourceTextures.Mana,
                HudResourceKind.Stamina => TMResourceTextures.Stamina,
                HudResourceKind.Spirit => TMResourceTextures.Spirit,
                HudResourceKind.Light => TMResourceTextures.Light,
                HudResourceKind.SpiritOfLight => TMResourceTextures.SpiritOfLight,
                HudResourceKind.Psionic => TMResourceTextures.Psionic,
                HudResourceKind.Hate => TMResourceTextures.Hate,
                HudResourceKind.Blood => TMResourceTextures.Blood,
                HudResourceKind.Chi => TMResourceTextures.Chi,
                HudResourceKind.Herbs => TMResourceTextures.Herbs,
                HudResourceKind.Custom => TMResourceTextures.ForCustomColor(entry.CustomColor),
                _ => TMResourceTextures.Mana
            };
        }

        public static void DrawGrimoirePinButton(Rect rect, Pawn pawn, Pawn possessionHost = null)
        {
            Pawn target = CanonicalPawn(pawn, possessionHost);
            if (target == null || !CanPinPawn(target)) return;

            bool pinned = IsPinned(target);
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                Color bg = pinned
                    ? new Color(0.16f, 0.28f, 0.38f, 0.95f)
                    : new Color(0.13f, 0.14f, 0.18f, 0.90f);
                Color border = pinned
                    ? new Color(0.45f, 0.78f, 0.98f, 0.95f)
                    : new Color(0.42f, 0.36f, 0.24f, 0.75f);

                if (Mouse.IsOver(rect))
                {
                    bg = Color.Lerp(bg, Color.white, 0.10f);
                    border = Color.Lerp(border, Color.white, 0.25f);
                }

                Widgets.DrawBoxSolid(rect, bg);
                GUI.color = border;
                Widgets.DrawBox(rect, 1);

                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = pinned
                    ? new Color(0.72f, 0.92f, 1.00f, 1f)
                    : Utils.TMIsekaiUI.LabelGold;
                string label = pinned
                    ? Tr("TM_HudTracker_PinnedBtn", "On HUD ✓")
                    : Tr("TM_HudTracker_PinBtn", "Track on HUD");
                Widgets.Label(rect, label);

                string tip = pinned
                    ? TrFmt("TM_HudTracker_UnpinTip", "Remove {0} from the draggable on-screen resource tracker.", target.LabelShortCap)
                    : TrFmt("TM_HudTracker_PinTip", "Pin {0}'s mana & class resources to a draggable on-screen HUD bar.", target.LabelShortCap);
                TooltipHandler.TipRegion(rect, tip);

                if (Widgets.ButtonInvisible(rect))
                {
                    bool nowPinned = TogglePin(target);
                    (nowPinned ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low).PlayOneShotOnCamera();
                }
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        public static bool HandleEnergyGizmoPinAndMenu(Rect overRect, Pawn pawn)
        {
            if (pawn == null || !CanPinPawn(pawn)) return false;

            bool pinned = IsPinned(pawn);
            Rect pinRect = new Rect(overRect.xMax - 15f, overRect.y + 2f, 13f, 13f);

            // Right-click anywhere on Gizmo_EnergyStatus opens quick HUD tracker menu.
            if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 1 && Mouse.IsOver(overRect))
            {
                OpenGizmoContextMenu(pawn);
                Event.current.Use();
                return true;
            }

            // Left-click on top-right mini pin badge toggles HUD tracking immediately.
            if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(pinRect))
            {
                bool nowPinned = TogglePin(pawn);
                (nowPinned ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low).PlayOneShotOnCamera();
                Event.current.Use();
                return true;
            }

            // Draw subtle pin indicator badge (always visible when pinned or when hovering the gizmo).
            if (pinned || Mouse.IsOver(overRect))
            {
                Color prevColor = GUI.color;
                GameFont prevFont = Text.Font;
                TextAnchor prevAnchor = Text.Anchor;
                try
                {
                    bool hoverPin = Mouse.IsOver(pinRect);
                    Color badgeBg = pinned
                        ? new Color(0.14f, 0.30f, 0.44f, hoverPin ? 0.98f : 0.88f)
                        : new Color(0.12f, 0.13f, 0.16f, hoverPin ? 0.92f : 0.65f);
                    Color badgeBorder = pinned
                        ? new Color(0.48f, 0.84f, 1.00f, 0.95f)
                        : new Color(0.65f, 0.68f, 0.74f, hoverPin ? 0.90f : 0.45f);
                    Widgets.DrawBoxSolid(pinRect, badgeBg);
                    GUI.color = badgeBorder;
                    Widgets.DrawBox(pinRect, 1);

                    // Crisp tiny center dot / diamond indicator so font glyph fallback never shows tofu boxes.
                    Rect dotRect = pinRect.ContractedBy(pinned ? 3.5f : 4.5f);
                    Widgets.DrawBoxSolid(dotRect, pinned
                        ? new Color(0.62f, 0.92f, 1.00f, 1f)
                        : new Color(0.78f, 0.80f, 0.86f, hoverPin ? 0.95f : 0.60f));

                    string tip = pinned
                        ? TrFmt("TM_HudTracker_UnpinTip", "Remove {0} from the draggable on-screen resource tracker.", pawn.LabelShortCap)
                        : TrFmt("TM_HudTracker_PinTip", "Pin {0}'s mana & class resources to a draggable on-screen HUD bar.", pawn.LabelShortCap);
                    TooltipHandler.TipRegion(pinRect, tip);
                }
                finally
                {
                    GUI.color = prevColor;
                    Text.Font = prevFont;
                    Text.Anchor = prevAnchor;
                }
            }

            return false;
        }

        private static void OpenGizmoContextMenu(Pawn pawn)
        {
            var options = new List<FloatMenuOption>();
            bool pinned = IsPinned(pawn);
            string toggleLabel = pinned
                ? TrFmt("TM_HudTracker_MenuUnpin", "Unpin {0} from HUD tracker", pawn.LabelShortCap)
                : TrFmt("TM_HudTracker_MenuPin", "Track {0}'s resources on HUD", pawn.LabelShortCap);
            options.Add(new FloatMenuOption(toggleLabel, () =>
            {
                bool nowPinned = TogglePin(pawn);
                (nowPinned ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low).PlayOneShotOnCamera();
            }));

            var comp = GetComponent();
            if (comp != null && comp.PinnedPawnIds.Count > 0)
            {
                options.Add(new FloatMenuOption(
                    Tr("TM_HudTracker_MenuResetPos", "Reset HUD tracker position"),
                    () => ResetPosition()));
                if (comp.PinnedPawnIds.Count > 1)
                {
                    options.Add(new FloatMenuOption(
                        Tr("TM_HudTracker_MenuClearAll", "Unpin all tracked colonists"),
                        () => comp.ClearAll()));
                }
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public static void DrawOnGUI()
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            if (Find.CurrentMap == null || WorldRendererUtility.WorldRendered) return;
            if (Find.ScreenshotModeHandler?.Active == true) return;

            var comp = GetComponent();
            if (comp == null || comp.PinnedPawnIds.Count == 0)
            {
                isDragging = false;
                return;
            }

            IReadOnlyList<Pawn> pawns = ResolvePinnedPawns();
            if (pawns.Count == 0)
            {
                isDragging = false;
                return;
            }

            // Collect per-pawn entries and compute exact card height.
            var blocks = new List<(Pawn pawn, List<HudResourceEntry> entries)>(pawns.Count);
            float contentHeight = 0f;
            if (!comp.collapsed)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    List<HudResourceEntry> entries = CollectResourceEntries(p);
                    if (entries.Count == 0) continue;
                    blocks.Add((p, entries));

                    float blockH = PawnHeaderHeight + 2f;
                    for (int e = 0; e < entries.Count; e++)
                    {
                        blockH += (entries[e].IsPrimary ? PrimaryBarHeight : SecondaryBarHeight);
                        if (e < entries.Count - 1) blockH += BarGap;
                    }
                    contentHeight += blockH;
                }
                if (blocks.Count == 0)
                {
                    isDragging = false;
                    return;
                }
                if (blocks.Count > 1)
                {
                    contentHeight += PawnBlockGap * (blocks.Count - 1);
                }
                contentHeight += Padding * 2f;
            }

            float totalHeight = HeaderHeight + contentHeight;
            float screenW = UI.screenWidth;
            float screenH = UI.screenHeight;

            Vector2 desiredPos = new Vector2(comp.posXFrac * screenW, comp.posYFrac * screenH);
            Rect windowRect = ClampWindowRect(new Rect(desiredPos.x, desiredPos.y, WidgetWidth, totalHeight), screenW, screenH);

            Rect headerRect = new Rect(windowRect.x, windowRect.y, windowRect.width, HeaderHeight);
            Rect collapseBtnRect = new Rect(headerRect.xMax - 19f, headerRect.y + 2f, 16f, 16f);
            Rect dragAreaRect = new Rect(headerRect.x, headerRect.y, headerRect.width - 20f, HeaderHeight);

            HandleDraggingAndHeaderInput(comp, ref windowRect, headerRect, dragAreaRect, collapseBtnRect, screenW, screenH);

            // Recompute child rects after any drag delta.
            headerRect = new Rect(windowRect.x, windowRect.y, windowRect.width, HeaderHeight);
            collapseBtnRect = new Rect(headerRect.xMax - 19f, headerRect.y + 2f, 16f, 16f);

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            bool prevWordWrap = Text.WordWrap;
            try
            {
                Text.WordWrap = false;
                Widgets.DrawWindowBackground(windowRect);
                Widgets.DrawBoxSolid(headerRect, new Color(0.08f, 0.10f, 0.14f, 0.75f));
                GUI.color = new Color(0.36f, 0.42f, 0.52f, 0.55f);
                Widgets.DrawLineHorizontal(headerRect.x + 1f, headerRect.yMax - 1f, headerRect.width - 2f);

                // Draw 2x3 grip dots on the left of the header (font-independent, crisp on all locales).
                Color gripColor = isDragging
                    ? new Color(0.65f, 0.88f, 1.00f, 0.95f)
                    : new Color(0.62f, 0.66f, 0.74f, 0.70f);
                for (int row = 0; row < 3; row++)
                {
                    for (int col = 0; col < 2; col++)
                    {
                        Widgets.DrawBoxSolid(new Rect(headerRect.x + 6f + col * 4f, headerRect.y + 5f + row * 4f, 2f, 2f), gripColor);
                    }
                }

                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.84f, 0.87f, 0.93f, 0.95f);
                string title = Tr("TM_HudTracker_Title", "Tracked Resources");
                if (comp.collapsed)
                {
                    title = $"{title} ({pawns.Count})";
                }
                Widgets.Label(new Rect(headerRect.x + 17f, headerRect.y, headerRect.width - 38f, HeaderHeight), title);
                TooltipHandler.TipRegion(dragAreaRect, Tr("TM_HudTracker_DragTip", "Drag to move anywhere on screen. Right-click for options."));

                // Collapse / Expand button
                GUI.color = Mouse.IsOver(collapseBtnRect) ? Color.white : new Color(0.72f, 0.76f, 0.84f, 0.85f);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(collapseBtnRect, comp.collapsed ? "+" : "–");

                if (!comp.collapsed)
                {
                    float curY = headerRect.yMax + Padding;
                    int pawnToUnpinId = -1;

                    for (int b = 0; b < blocks.Count; b++)
                    {
                        Pawn p = blocks[b].pawn;
                        List<HudResourceEntry> entries = blocks[b].entries;

                        Rect rowHeader = new Rect(windowRect.x + Padding, curY, windowRect.width - Padding * 2f, PawnHeaderHeight);
                        Rect unpinRect = new Rect(rowHeader.xMax - 16f, rowHeader.y + 2f, 16f, 16f);
                        Rect selectRect = new Rect(rowHeader.x, rowHeader.y, rowHeader.width - 18f, PawnHeaderHeight);

                        bool isSelected = Find.Selector?.IsSelected(p) == true;
                        if (isSelected)
                        {
                            Widgets.DrawBoxSolid(rowHeader.ExpandedBy(1f), new Color(0.32f, 0.56f, 0.86f, 0.22f));
                        }
                        else if (Mouse.IsOver(selectRect))
                        {
                            Widgets.DrawBoxSolid(selectRect, new Color(1f, 1f, 1f, 0.07f));
                        }

                        // Mini colonist portrait
                        Rect portraitRect = new Rect(rowHeader.x + 1f, rowHeader.y + 1f, 18f, 18f);
                        try
                        {
                            RenderTexture portrait = PortraitsCache.Get(p, new Vector2(18f, 18f), Rot4.South, default, 1.15f);
                            if (portrait != null)
                            {
                                GUI.color = Color.white;
                                GUI.DrawTexture(portraitRect, portrait);
                            }
                        }
                        catch
                        {
                            // Headless/uninitialized portrait fallback
                        }

                        Text.Font = GameFont.Tiny;
                        Text.Anchor = TextAnchor.MiddleLeft;
                        bool onOtherMap = p.Map != Find.CurrentMap;
                        GUI.color = isSelected
                            ? new Color(1.00f, 0.90f, 0.62f, 1f)
                            : (onOtherMap ? new Color(0.72f, 0.75f, 0.80f, 0.90f) : new Color(0.93f, 0.94f, 0.97f, 1f));
                        string nameLabel = p.LabelShortCap;
                        if (onOtherMap)
                        {
                            nameLabel += " •";
                        }
                        Widgets.Label(new Rect(rowHeader.x + 22f, rowHeader.y, selectRect.width - 22f, PawnHeaderHeight), nameLabel);
                        TooltipHandler.TipRegion(selectRect,
                            TrFmt("TM_HudTracker_SelectJumpTip", "Click to select {0}. Double-click to jump camera.", p.LabelShortCap));

                        if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(selectRect))
                        {
                            HandlePawnHeaderClick(p);
                            Event.current.Use();
                        }

                        // Unpin 'x' button
                        bool hoverUnpin = Mouse.IsOver(unpinRect);
                        GUI.color = hoverUnpin ? new Color(1.00f, 0.52f, 0.48f, 1f) : new Color(0.68f, 0.70f, 0.76f, 0.80f);
                        Text.Anchor = TextAnchor.MiddleCenter;
                        Widgets.Label(unpinRect, "×");
                        TooltipHandler.TipRegion(unpinRect,
                            TrFmt("TM_HudTracker_UnpinTip", "Remove {0} from the draggable on-screen resource tracker.", p.LabelShortCap));
                        if (Event.current != null && Event.current.type == EventType.MouseDown && Event.current.button == 0 && hoverUnpin)
                        {
                            pawnToUnpinId = p.thingIDNumber;
                            SoundDefOf.Tick_Low.PlayOneShotOnCamera();
                            Event.current.Use();
                        }

                        curY += PawnHeaderHeight + 2f;

                        // Resource bars
                        for (int e = 0; e < entries.Count; e++)
                        {
                            HudResourceEntry entry = entries[e];
                            float barH = entry.IsPrimary ? PrimaryBarHeight : SecondaryBarHeight;
                            Rect barRect = new Rect(windowRect.x + Padding, curY, windowRect.width - Padding * 2f, barH);

                            GUI.color = Color.white;
                            Widgets.FillableBar(barRect, entry.FillPercent, GetFillTexture(entry), TMResourceTextures.Empty, doBorder: true);
                            if (entry.ReservedCapFraction > 0.005f)
                            {
                                TMUpkeepBreakdown.DrawReservedCapOverlay(barRect, entry.ReservedCapFraction);
                            }

                            if (entry.LowWarning)
                            {
                                float pulse = 0.60f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * 4.5f);
                                GUI.color = new Color(1.00f, 0.42f, 0.24f, pulse);
                                Widgets.DrawBox(barRect, 1);
                            }

                            Text.Font = GameFont.Tiny;
                            if (entry.HasNetPerDay)
                            {
                                GUI.color = Color.white;
                                Text.Anchor = TextAnchor.MiddleLeft;
                                Widgets.Label(new Rect(barRect.x + 5f, barRect.y - 1f, barRect.width * 0.58f, barH + 2f),
                                    $"{entry.Current:F0} / {entry.Max:F0}");

                                string sign = entry.NetPerDay >= 0f ? "+" : "";
                                string dayShort = Tr("TM_Upkeep_DayShort", "d");
                                GUI.color = entry.NetPerDay >= -0.05f
                                    ? new Color(0.76f, 0.98f, 0.80f, 0.95f)
                                    : new Color(1.00f, 0.72f, 0.62f, 0.98f);
                                Text.Anchor = TextAnchor.MiddleRight;
                                Widgets.Label(new Rect(barRect.x + barRect.width * 0.42f, barRect.y - 1f, barRect.width * 0.58f - 5f, barH + 2f),
                                    $"{sign}{entry.NetPerDay:F0}/{dayShort}");
                            }
                            else
                            {
                                GUI.color = Color.white;
                                Text.Anchor = TextAnchor.MiddleCenter;
                                Widgets.Label(new Rect(barRect.x, barRect.y - 1f, barRect.width, barH + 2f),
                                    $"{entry.Current:F0} / {entry.Max:F0}");
                            }

                            if (!string.IsNullOrEmpty(entry.Tooltip) && Mouse.IsOver(barRect))
                            {
                                TooltipHandler.TipRegion(barRect, entry.Tooltip);
                            }

                            curY += barH + (e < entries.Count - 1 ? BarGap : 0f);
                        }

                        if (b < blocks.Count - 1)
                        {
                            GUI.color = new Color(0.32f, 0.36f, 0.44f, 0.35f);
                            Widgets.DrawLineHorizontal(windowRect.x + Padding, curY + 2.5f, windowRect.width - Padding * 2f);
                            curY += PawnBlockGap;
                        }
                    }

                    if (pawnToUnpinId > 0)
                    {
                        comp.RemoveId(pawnToUnpinId);
                    }
                }

                // Absorb clicks on the HUD card background so they never issue movement/targeting orders behind the widget.
                if (Event.current != null && Event.current.type == EventType.MouseDown && Mouse.IsOver(windowRect))
                {
                    Event.current.Use();
                }
            }
            finally
            {
                Text.WordWrap = prevWordWrap;
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static void HandleDraggingAndHeaderInput(GameComponent_PinnedResourceHud comp, ref Rect windowRect,
            Rect headerRect, Rect dragAreaRect, Rect collapseBtnRect, float screenW, float screenH)
        {
            Event ev = Event.current;
            if (ev == null) return;

            if (ev.type == EventType.MouseDown && ev.button == 0 && Mouse.IsOver(collapseBtnRect))
            {
                comp.collapsed = !comp.collapsed;
                SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                ev.Use();
                return;
            }

            if (ev.type == EventType.MouseDown && ev.button == 1 && Mouse.IsOver(headerRect))
            {
                var menu = new List<FloatMenuOption>
                {
                    new FloatMenuOption(Tr("TM_HudTracker_MenuResetPos", "Reset HUD tracker position"), () => ResetPosition()),
                    new FloatMenuOption(Tr("TM_HudTracker_MenuClearAll", "Unpin all tracked colonists"), () => comp.ClearAll())
                };
                Find.WindowStack.Add(new FloatMenu(menu));
                ev.Use();
                return;
            }

            if (ev.type == EventType.MouseDown && (ev.button == 0 && Mouse.IsOver(dragAreaRect) || ev.button == 2 && Mouse.IsOver(windowRect)))
            {
                isDragging = true;
                dragOffset = ev.mousePosition - windowRect.position;
                ev.Use();
                return;
            }

            if (isDragging)
            {
                if (ev.rawType == EventType.MouseUp)
                {
                    isDragging = false;
                    if (Mouse.IsOver(windowRect)) ev.Use();
                }
                else if (ev.type == EventType.MouseDrag)
                {
                    Vector2 nextPos = ev.mousePosition - dragOffset;
                    windowRect = ClampWindowRect(new Rect(nextPos.x, nextPos.y, windowRect.width, windowRect.height), screenW, screenH);
                    comp.posXFrac = Mathf.Clamp01(windowRect.x / Mathf.Max(1f, screenW));
                    comp.posYFrac = Mathf.Clamp01(windowRect.y / Mathf.Max(1f, screenH));
                    ev.Use();
                }
            }
        }

        private static void HandlePawnHeaderClick(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed) return;
            float now = Time.realtimeSinceStartup;
            bool doubleClick = lastClickedPawnId == pawn.thingIDNumber && (now - lastClickRealtime) <= 0.36f;
            lastClickedPawnId = pawn.thingIDNumber;
            lastClickRealtime = now;

            if (doubleClick || pawn.Map != Find.CurrentMap)
            {
                CameraJumper.TryJumpAndSelect(pawn);
            }
            else if (Find.Selector != null)
            {
                Find.Selector.ClearSelection();
                Find.Selector.Select(pawn, playSound: true, forceDesignatorDeselect: true);
            }
        }
    }

    [HarmonyPatch(typeof(MapInterface), nameof(MapInterface.MapInterfaceOnGUI_BeforeMainTabs))]
    public static class Patch_MapInterface_DrawPinnedResourceHud
    {
        public static void Postfix()
        {
            TMPinnedResourceHud.DrawOnGUI();
        }
    }
}
