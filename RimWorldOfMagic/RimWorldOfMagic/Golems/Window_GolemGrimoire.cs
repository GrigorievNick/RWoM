using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems
{
    public class Window_GolemGrimoire : Window
    {
        public enum UpgradeFilter
        {
            All,
            Installed,
            Missing,
            CoreEnergy,
            Weapons,
            Armor,
            Special
        }

        private static readonly Color PanelBg = new Color(0.08f, 0.09f, 0.12f, 0.96f);
        private static readonly Color CardBg = new Color(0.12f, 0.13f, 0.17f, 0.96f);
        private static readonly Color CardSelectedBg = new Color(0.17f, 0.20f, 0.28f, 0.98f);
        private static readonly Color GoldAccent = new Color(0.88f, 0.72f, 0.30f);
        private static readonly Color CyanAccent = new Color(0.32f, 0.80f, 0.95f);
        private static readonly Color EmeraldAccent = new Color(0.30f, 0.82f, 0.48f);
        private static readonly Color AmberAccent = new Color(0.95f, 0.68f, 0.24f);
        private static readonly Color CrimsonAccent = new Color(0.90f, 0.34f, 0.34f);
        private static readonly Color MutedText = new Color(0.64f, 0.66f, 0.72f);

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();

        private Building_TMGolemBase workstation;
        private TMPawnGolem golemPawn;
        private CompGolem golemComp;

        private Rot4 previewRotation = Rot4.South;
        private bool previewCombatPose = true;
        private UpgradeFilter activeFilter = UpgradeFilter.All;
        private string searchQuery = string.Empty;
        private TM_GolemUpgrade selectedUpgrade;
        private TM_GolemUpgrade hoveredUpgrade;

        private Vector2 leftScroll = Vector2.zero;
        private Vector2 centerScroll = Vector2.zero;
        private Vector2 rightScroll = Vector2.zero;

        public override Vector2 InitialSize => new Vector2(
            Mathf.Clamp(UI.screenWidth - 80f, 940f, 1260f),
            Mathf.Clamp(UI.screenHeight - 80f, 620f, 800f));

        public Building_TMGolemBase Workstation => workstation;
        public TMPawnGolem GolemPawn => golemPawn;
        public CompGolem GolemComp => golemComp;
        public TM_GolemUpgrade SelectedUpgrade => selectedUpgrade;

        public Thing SyncTarget =>
            (workstation != null && workstation.Spawned) ? (Thing)workstation :
            (golemPawn != null && golemPawn.Spawned) ? (Thing)golemPawn :
            (Thing)workstation ?? golemPawn;

        public Map EffectiveMap =>
            (workstation != null && workstation.Spawned ? workstation.Map : null)
            ?? (golemPawn != null && golemPawn.Spawned ? golemPawn.Map : null)
            ?? workstation?.MapHeld
            ?? golemPawn?.MapHeld
            ?? Find.CurrentMap;

        public bool IsGolemActive => golemPawn != null && golemPawn.Spawned;

        public Window_GolemGrimoire(Building_TMGolemBase station)
        {
            Bind(station, station?.GolemPawn);
            ConfigureWindow();
        }

        public Window_GolemGrimoire(TMPawnGolem pawn)
        {
            Bind(pawn?.Golem?.InnerWorkstation ?? pawn?.Golem?.dormantThing, pawn);
            ConfigureWindow();
        }

        private void ConfigureWindow()
        {
            forcePause = false;
            doCloseX = true;
            absorbInputAroundWindow = false;
            closeOnAccept = false;
            closeOnCancel = true;
        }

        private void Bind(Building_TMGolemBase station, TMPawnGolem pawn)
        {
            workstation = station ?? pawn?.Golem?.InnerWorkstation ?? pawn?.Golem?.dormantThing;
            golemPawn = pawn ?? station?.GolemPawn;
            golemComp = golemPawn?.Golem ?? station?.GolemComp;

            List<TM_GolemUpgrade> upgrades = golemComp?.Upgrades;
            if (upgrades != null && upgrades.Count > 0)
            {
                if (selectedUpgrade == null || !upgrades.Contains(selectedUpgrade))
                {
                    selectedUpgrade = upgrades.FirstOrDefault(u => u.golemUpgradeDef.maxLevel > 0) ?? upgrades[0];
                }
            }
            else
            {
                selectedUpgrade = null;
            }
        }

        public static void OpenFor(Building_TMGolemBase station)
        {
            if (station == null) return;
            CloseExisting();
            Find.WindowStack?.Add(new Window_GolemGrimoire(station));
        }

        public static void OpenFor(TMPawnGolem pawn)
        {
            if (pawn == null) return;
            CloseExisting();
            Find.WindowStack?.Add(new Window_GolemGrimoire(pawn));
        }

        public static bool OpenForFirstColonyGolem()
        {
            List<Thing> entries = CollectColonyGolemTargets();
            if (entries.Count == 0) return false;
            if (entries[0] is TMPawnGolem gp) OpenFor(gp);
            else if (entries[0] is Building_TMGolemBase st) OpenFor(st);
            return true;
        }

        private static void CloseExisting()
        {
            IList<Window> windows = Find.WindowStack?.Windows;
            if (windows == null) return;
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (windows[i] is Window_GolemGrimoire)
                    Find.WindowStack.TryRemove(windows[i], doCloseSound: false);
            }
        }

        public static List<Thing> CollectColonyGolemTargets()
        {
            var result = new List<Thing>();
            if (Current.ProgramState != ProgramState.Playing || Find.Maps == null) return result;
            var seenComps = new HashSet<CompGolem>();

            for (int m = 0; m < Find.Maps.Count; m++)
            {
                Map map = Find.Maps[m];
                if (map == null) continue;

                List<Pawn> pawns = map.mapPawns?.PawnsInFaction(Faction.OfPlayer);
                if (pawns != null)
                {
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        if (pawns[i] is TMPawnGolem gp && gp.Spawned && gp.Golem != null && seenComps.Add(gp.Golem))
                            result.Add(gp);
                    }
                }

                List<Building> buildings = map.listerBuildings?.allBuildingsColonist;
                if (buildings != null)
                {
                    for (int i = 0; i < buildings.Count; i++)
                    {
                        if (buildings[i] is Building_TMGolemBase st && st.Spawned && st.GolemComp != null && seenComps.Add(st.GolemComp))
                            result.Add(st);
                    }
                }
            }
            return result;
        }

        private static string Tr(string key, string fallback, params NamedArgument[] args)
            => GolemComponentOrderPlanner.Tr(key, fallback, args);

        private static Texture2D TryLoadTex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TextureCache.TryGetValue(path, out Texture2D cached)) return cached;
            Texture2D loaded = null;
            try
            {
                loaded = ContentFinder<Texture2D>.Get(path, false);
            }
            catch
            {
                loaded = null;
            }
            TextureCache[path] = loaded;
            return loaded;
        }

        public override void DoWindowContents(Rect inRect)
        {
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            hoveredUpgrade = null;

            try
            {
                RefreshLiveBinding();
                if (golemComp == null)
                {
                    Widgets.Label(inRect, Tr("TM_GolemGrimoire_NoGolemSelected", "No colony golem available."));
                    return;
                }

                Rect headerRect = new Rect(inRect.x, inRect.y, inRect.width, 46f);
                DrawHeader(headerRect);

                float bodyY = headerRect.yMax + 8f;
                float bodyH = inRect.yMax - bodyY;
                float leftW = 308f;
                float rightW = 368f;
                float gap = 10f;
                float centerW = Mathf.Max(260f, inRect.width - leftW - rightW - gap * 2f);

                Rect leftRect = new Rect(inRect.x, bodyY, leftW, bodyH);
                Rect centerRect = new Rect(leftRect.xMax + gap, bodyY, centerW, bodyH);
                Rect rightRect = new Rect(centerRect.xMax + gap, bodyY, rightW, bodyH);

                DrawLeftColumn(leftRect);
                DrawCenterColumn(centerRect);
                DrawRightColumn(rightRect);
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private void RefreshLiveBinding()
        {
            if (golemPawn != null && golemPawn.Spawned)
            {
                workstation = golemPawn.Golem?.InnerWorkstation ?? workstation;
                golemComp = golemPawn.Golem ?? golemComp;
            }
            else if (workstation != null && workstation.Spawned)
            {
                golemPawn = workstation.GolemPawn ?? golemPawn;
                golemComp = workstation.GolemComp ?? golemComp;
            }
        }

        private void DrawHeader(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PanelBg);
            GUI.color = GoldAccent * 0.75f;
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            List<Thing> targets = CollectColonyGolemTargets();
            int curIndex = targets.FindIndex(t =>
                (t is TMPawnGolem gp && gp.Golem == golemComp) ||
                (t is Building_TMGolemBase st && st.GolemComp == golemComp));

            Rect prevBtn = new Rect(rect.x + 8f, rect.y + 8f, 32f, 30f);
            if (targets.Count > 1 && Widgets.ButtonText(prevBtn, "◀"))
            {
                int nextIdx = (curIndex - 1 + targets.Count) % targets.Count;
                SwitchToTarget(targets[nextIdx]);
            }

            Rect nextBtn = new Rect(rect.x + 44f, rect.y + 8f, 32f, 30f);
            if (targets.Count > 1 && Widgets.ButtonText(nextBtn, "▶"))
            {
                int nextIdx = (curIndex + 1) % targets.Count;
                SwitchToTarget(targets[nextIdx]);
            }

            string golemTitle = golemPawn != null ? golemPawn.LabelShortCap : (workstation?.LabelCap ?? "Golem");
            string typeLabel = golemComp?.Golem?.pawnDef?.LabelCap.ToString() ?? golemComp?.Golem?.golemDef?.LabelCap.ToString() ?? "";
            string stateTag = IsGolemActive
                ? Tr("TM_GolemGrimoire_StateActive", "ACTIVE")
                : Tr("TM_GolemGrimoire_StateDormant", "DORMANT");

            Rect titleRect = new Rect(nextBtn.xMax + 10f, rect.y + 4f, rect.width - 520f, 38f);
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = GoldAccent;
            Widgets.Label(titleRect, $"{Tr("TM_GolemGrimoire_Title", "Golem Grimoire")} — {golemTitle}");

            Text.Font = GameFont.Tiny;
            GUI.color = IsGolemActive ? EmeraldAccent : CyanAccent;
            Rect badgeRect = new Rect(titleRect.xMax + 4f, rect.y + 13f, 150f, 22f);
            Widgets.Label(badgeRect, $"[{stateTag}] {typeLabel}");

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            float rightX = rect.xMax - 36f; // leave room for window close X
            Rect abilitiesBtn = new Rect(rightX - 108f, rect.y + 8f, 102f, 30f);
            if (Widgets.ButtonText(abilitiesBtn, Tr("TM_GolemAbilitiesButton", "Abilities")))
            {
                Find.WindowStack?.Add(new GolemAbilitiesWindow { cg = golemComp });
            }

            Rect renameBtn = new Rect(abilitiesBtn.x - 98f, rect.y + 8f, 92f, 30f);
            if (Widgets.ButtonText(renameBtn, Tr("TM_GolemGrimoire_Rename", "Rename")))
            {
                Find.WindowStack?.Add(new GolemNameWindow
                {
                    cg = golemComp,
                    golemName = golemPawn?.Label ?? golemComp.GolemName?.ToString() ?? "Golem"
                });
            }

            string masterName = golemComp.pawnMaster != null ? golemComp.pawnMaster.LabelShortCap : Tr("TM_None", "None");
            Rect masterRect = new Rect(renameBtn.x - 156f, rect.y + 8f, 150f, 30f);
            GolemUtility.MasterButton(masterRect, $"{Tr("TM_GolemMasterLabel", "Master")}: {masterName}", golemComp);
        }

        private void SwitchToTarget(Thing target)
        {
            if (target is TMPawnGolem gp)
                Bind(gp.Golem?.InnerWorkstation ?? gp.Golem?.dormantThing, gp);
            else if (target is Building_TMGolemBase st)
                Bind(st, st.GolemPawn);
        }

        private void DrawLeftColumn(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PanelBg);
            GUI.color = new Color(1f, 1f, 1f, 0.14f);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Rect inner = rect.ContractedBy(8f);
            float viewH = 710f;
            Rect view = new Rect(0f, 0f, inner.width - 16f, Mathf.Max(inner.height, viewH));
            Widgets.BeginScrollView(inner, ref leftScroll, view);
            try
            {
                float y = 0f;

                // 1. Live Layered Golem Mini-View Pedestal
                Rect previewBox = new Rect(0f, y, view.width, 224f);
                DrawGolemLayeredMiniView(previewBox);
                y = previewBox.yMax + 6f;

                // Rotation & Combat Pose controls
                float btnW = 30f;
                if (Widgets.ButtonText(new Rect(0f, y, btnW, 24f), "↺"))
                    previewRotation.Rotate(RotationDirection.Counterclockwise);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(new Rect(btnW + 2f, y, 76f, 24f), DirectionLabel(previewRotation));
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                if (Widgets.ButtonText(new Rect(btnW + 80f, y, btnW, 24f), "↻"))
                    previewRotation.Rotate(RotationDirection.Clockwise);

                Rect poseRect = new Rect(btnW * 2f + 90f, y + 1f, view.width - (btnW * 2f + 90f), 22f);
                Text.Font = GameFont.Tiny;
                Widgets.CheckboxLabeled(poseRect, Tr("TM_GolemGrimoire_CombatPose", "Combat gear"), ref previewCombatPose);
                Text.Font = GameFont.Small;
                y += 30f;

                // 2. Wake / Recall Action Button
                Rect actRect = new Rect(0f, y, view.width, 28f);
                DrawActivationControl(actRect);
                y += 34f;

                // 3. Energy, Rage, Health & Completion Bars
                y = DrawTelemetryBars(new Rect(0f, y, view.width, 134f), y);

                // 4. Armor & Capable Work Readout
                y = DrawStatsAndWorkSummary(0f, y, view.width);

                // 5. Coupled Automation Sliders
                y = DrawAutomationControls(0f, y, view.width);
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        private void DrawGolemLayeredMiniView(Rect box)
        {
            Widgets.DrawBoxSolid(box, new Color(0.05f, 0.06f, 0.09f, 1f));
            GUI.color = GoldAccent * 0.45f;
            Widgets.DrawBox(box, 1);
            GUI.color = Color.white;

            // Pedestal ellipse / arcane ring accent
            Rect ringRect = new Rect(box.center.x - 64f, box.yMax - 36f, 128f, 18f);
            Widgets.DrawBoxSolid(ringRect, new Color(0.20f, 0.28f, 0.42f, 0.28f));

            var layers = CollectMiniViewLayers(previewRotation, previewCombatPose, hoveredUpgrade ?? selectedUpgrade);
            float baseScale = 132f;
            Vector2 center = new Vector2(box.center.x, box.center.y + 8f);

            for (int i = 0; i < layers.Count; i++)
            {
                MiniViewLayer layer = layers[i];
                if (layer.Tex == null) continue;
                float sizePx = baseScale * Mathf.Clamp(layer.RelativeScale, 0.45f, 1.55f);
                Vector2 pos = new Vector2(
                    center.x + layer.Offset.x * 46f - sizePx * 0.5f,
                    center.y - layer.Offset.z * 46f - sizePx * 0.5f);
                Rect drawRect = new Rect(pos.x, pos.y, sizePx, sizePx);
                GUI.color = layer.Tint;
                GUI.DrawTexture(drawRect, layer.Tex, ScaleMode.ScaleToFit);
            }
            GUI.color = Color.white;

            // Preview legend pill if hovering/previewing an uninstalled upgrade with graphics
            TM_GolemUpgrade previewCand = hoveredUpgrade ?? selectedUpgrade;
            if (previewCand != null && previewCand.currentLevel <= 0 && UpgradeHasGraphic(previewCand.golemUpgradeDef))
            {
                Text.Font = GameFont.Tiny;
                GUI.color = CyanAccent;
                Rect tagRect = new Rect(box.x + 6f, box.y + 4f, box.width - 12f, 18f);
                Widgets.Label(tagRect, $"✦ {Tr("TM_GolemGrimoire_PreviewingLayer", "Preview")}: {previewCand.golemUpgradeDef.LabelCap}");
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
            }
        }

        private struct MiniViewLayer
        {
            public Texture2D Tex;
            public Color Tint;
            public Vector3 Offset;
            public float RelativeScale;
            public float DepthY;
        }

        public List<string> GetResolvedMiniViewTexturePaths(Rot4 rot, bool combatPose, TM_GolemUpgrade previewCandidate = null)
        {
            var paths = new List<string>();
            ResolveBaseBodyGraphic(rot, out string basePath, out _, out _);
            if (!string.IsNullOrEmpty(basePath)) paths.Add(basePath);

            List<TM_GolemUpgrade> upgrades = golemComp?.Upgrades;
            if (upgrades == null) return paths;
            for (int i = 0; i < upgrades.Count; i++)
            {
                TM_GolemUpgrade gu = upgrades[i];
                bool isPreview = gu == previewCandidate && gu.currentLevel <= 0;
                if ((gu.currentLevel <= 0 || !gu.enabled) && !isPreview) continue;
                if (!combatPose && !gu.golemUpgradeDef.drawUndrafted) continue;
                string p = ResolveUpgradeTexturePath(gu.golemUpgradeDef, rot, Mathf.Max(1, gu.currentLevel));
                if (!string.IsNullOrEmpty(p)) paths.Add(p);
            }
            return paths;
        }

        private List<MiniViewLayer> CollectMiniViewLayers(Rot4 rot, bool combatPose, TM_GolemUpgrade previewCandidate)
        {
            var list = new List<MiniViewLayer>();
            float bodyDrawSize = ResolveBaseBodyGraphic(rot, out string basePath, out Color baseColor, out Texture2D fallbackIcon);
            Texture2D bodyTex = TryLoadTex(basePath) ?? fallbackIcon;
            if (bodyTex != null)
            {
                list.Add(new MiniViewLayer
                {
                    Tex = bodyTex,
                    Tint = baseColor,
                    Offset = Vector3.zero,
                    RelativeScale = 1f,
                    DepthY = 0f
                });
            }

            List<TM_GolemUpgrade> upgrades = golemComp?.Upgrades;
            if (upgrades != null)
            {
                for (int i = 0; i < upgrades.Count; i++)
                {
                    TM_GolemUpgrade gu = upgrades[i];
                    if (gu?.golemUpgradeDef == null) continue;
                    bool isInstalled = gu.currentLevel > 0 && gu.enabled;
                    bool isPreview = !isInstalled && gu == previewCandidate && gu.currentLevel <= 0;
                    if (!isInstalled && !isPreview) continue;
                    if (!combatPose && !gu.golemUpgradeDef.drawUndrafted && !isPreview) continue;
                    if (!ShouldDrawInRot(gu.golemUpgradeDef, rot)) continue;

                    Texture2D upgTex = ResolveUpgradeTexture(gu.golemUpgradeDef, rot, Mathf.Max(1, gu.currentLevel));
                    if (upgTex == null) continue;

                    Vector3 offset = GetRotOffset(gu.golemUpgradeDef, rot);
                    float relScale = bodyDrawSize > 0.05f ? (gu.golemUpgradeDef.drawSize / bodyDrawSize) : 1f;
                    float pulse = isPreview ? (0.68f + 0.20f * Mathf.Sin(Time.realtimeSinceStartup * 4f)) : 1f;
                    Color tint = isPreview ? new Color(0.55f, 0.92f, 1f, pulse) : Color.white;

                    list.Add(new MiniViewLayer
                    {
                        Tex = upgTex,
                        Tint = tint,
                        Offset = offset,
                        RelativeScale = relScale,
                        DepthY = offset.y + (isPreview ? 0.05f : 0.001f)
                    });
                }
            }

            list.Sort((a, b) => a.DepthY.CompareTo(b.DepthY));
            return list;
        }

        private float ResolveBaseBodyGraphic(Rot4 rot, out string resolvedPath, out Color color, out Texture2D fallbackTex)
        {
            resolvedPath = null;
            color = Color.white;
            fallbackTex = golemPawn?.def?.uiIcon ?? workstation?.def?.uiIcon;
            float drawSize = 2.4f;

            TM_GolemDef gDef = golemComp?.Golem?.golemDef;
            PawnKindDef kindDef = gDef?.golemKindDef;
            if (kindDef?.lifeStages != null && kindDef.lifeStages.Count > 0)
            {
                int lsIdx = 0;
                if (golemPawn?.ageTracker != null)
                    lsIdx = Mathf.Clamp(golemPawn.ageTracker.CurLifeStageIndex, 0, kindDef.lifeStages.Count - 1);
                GraphicData gd = kindDef.lifeStages[lsIdx]?.bodyGraphicData;
                if (gd != null && !string.IsNullOrEmpty(gd.texPath))
                {
                    color = gd.color;
                    drawSize = Mathf.Max(1f, gd.drawSize.x);
                    string suffix = RotSuffix(rot);
                    string candidate = gd.texPath + suffix;
                    if (TryLoadTex(candidate) != null)
                        resolvedPath = candidate;
                    else
                        resolvedPath = gd.texPath;
                }
            }

            if (string.IsNullOrEmpty(resolvedPath) && !string.IsNullOrEmpty(gDef?.golemFramePath))
            {
                resolvedPath = gDef.golemFramePath;
            }
            return drawSize;
        }

        private static bool UpgradeHasGraphic(TM_GolemUpgradeDef def)
            => def != null && (!string.IsNullOrEmpty(def.graphicsPath)
                || (def.animationPath != null && def.animationPath.Count > 0)
                || def.drawThing != null);

        private static bool ShouldDrawInRot(TM_GolemUpgradeDef def, Rot4 rot)
        {
            if (rot == Rot4.North) return def.drawNorth;
            if (rot == Rot4.East) return def.drawEast;
            if (rot == Rot4.West) return def.drawWest;
            return def.drawSouth;
        }

        private static Vector3 GetRotOffset(TM_GolemUpgradeDef def, Rot4 rot)
        {
            if (rot == Rot4.North) return def.drawOffsetNorth;
            if (rot == Rot4.East) return def.drawOffsetEast;
            if (rot == Rot4.West) return def.drawOffsetWest;
            return def.drawOffsetSouth;
        }

        private static string RotSuffix(Rot4 rot)
        {
            if (rot == Rot4.North) return "_north";
            if (rot == Rot4.East) return "_east";
            if (rot == Rot4.West) return "_west";
            return "_south";
        }

        private static string ResolveUpgradeTexturePath(TM_GolemUpgradeDef def, Rot4 rot, int level)
        {
            if (def == null) return null;
            if (!string.IsNullOrEmpty(def.graphicsPath))
            {
                string lvl = def.levelIncrementsGraphics && level > 0 ? level.ToString() : "";
                return "Golems/" + def.graphicsPath + RotSuffix(rot) + lvl;
            }
            if (def.animationPath != null && def.animationPath.Count > 0)
            {
                int frame = Mathf.Abs((int)(Time.realtimeSinceStartup * 3f)) % def.animationPath.Count;
                return "Golems/" + def.animationPath[frame];
            }
            return def.drawThing?.graphicData?.texPath;
        }

        private static Texture2D ResolveUpgradeTexture(TM_GolemUpgradeDef def, Rot4 rot, int level)
        {
            string path = ResolveUpgradeTexturePath(def, rot, level);
            Texture2D tex = TryLoadTex(path);
            if (tex != null) return tex;
            if (def?.drawThing != null) return def.drawThing.uiIcon;
            return null;
        }

        private static string DirectionLabel(Rot4 rot)
        {
            if (rot == Rot4.North) return Tr("TM_GolemGrimoire_DirNorth", "North");
            if (rot == Rot4.East) return Tr("TM_GolemGrimoire_DirEast", "East");
            if (rot == Rot4.West) return Tr("TM_GolemGrimoire_DirWest", "West");
            return Tr("TM_GolemGrimoire_DirSouth", "South");
        }

        private void DrawActivationControl(Rect rect)
        {
            Thing syncTarget = SyncTarget;
            if (IsGolemActive)
            {
                if (Widgets.ButtonText(rect, Tr("TM_DeActivateGolem", "Deactivate / Recall Golem")))
                {
                    TM_SyncedCommands.GolemToggleActiveState(syncTarget);
                }
            }
            else if (workstation != null)
            {
                string reason = "";
                bool canAct = workstation.CanActivate(out reason)
                    && workstation.Energy != null
                    && workstation.GolemDef != null
                    && workstation.Energy.StoredEnergyPct >= workstation.GolemDef.minimumEnergyPctToActivate;
                string label = workstation.activating
                    ? Tr("TM_GolemGrimoire_Activating", "Awakening...")
                    : Tr("TM_ActivateGolem", "Activate Golem");
                if (!canAct && !string.IsNullOrEmpty(reason))
                    label += $" ({reason})";
                GUI.enabled = canAct || workstation.activating;
                if (Widgets.ButtonText(rect, label))
                {
                    TM_SyncedCommands.GolemToggleActiveState(syncTarget);
                }
                GUI.enabled = true;
            }
        }

        private float DrawTelemetryBars(Rect area, float startY)
        {
            float y = startY;
            float curEnergy = 0f;
            float maxEnergy = 100f;
            string energyExtra = "";

            if (IsGolemActive && golemComp.Energy != null)
            {
                curEnergy = golemComp.Energy.CurLevel;
                maxEnergy = Mathf.Max(1f, golemComp.Energy.MaxLevel);
            }
            else if (workstation?.Energy != null)
            {
                curEnergy = workstation.Energy.StoredEnergy;
                maxEnergy = Mathf.Max(1f, workstation.Energy.StoredEnergyMax);
                energyExtra = $" · +{workstation.Energy.ChargePerHour:F0}/h ({workstation.Energy.ConversionEfficiency * 100f:F0}%)";
            }

            DrawLabeledProgressBar(
                new Rect(0f, y, area.width, 22f),
                $"{Tr("TM_GolemGrimoire_Energy", "Energy")}: {curEnergy:F0}/{maxEnergy:F0}{energyExtra}",
                Mathf.Clamp01(curEnergy / maxEnergy),
                CyanAccent);
            y += 26f;

            // Health summary
            float healthPct = golemPawn?.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            int missingParts = CountMissingNonUpgradeParts();
            string hpLabel = $"{Tr("TM_GolemGrimoire_Integrity", "Chassis Integrity")}: {healthPct * 100f:F0}%";
            if (missingParts > 0)
                hpLabel += $" · {Tr("TM_GolemGrimoire_MissingParts", "{0} damaged parts", missingParts)}";
            DrawLabeledProgressBar(
                new Rect(0f, y, area.width, 22f),
                hpLabel,
                Mathf.Clamp01(healthPct),
                missingParts > 0 ? AmberAccent : EmeraldAccent);
            y += 26f;

            // Flesh golem rage bar if present
            Need rage = golemPawn?.needs?.TryGetNeed(TorannMagicDefOf.TM_GolemRage);
            if (rage != null)
            {
                DrawLabeledProgressBar(
                    new Rect(0f, y, area.width, 22f),
                    $"{rage.LabelCap}: {rage.CurLevel:F0}/{rage.MaxLevel:F0}",
                    rage.CurLevelPercentage,
                    CrimsonAccent);
                y += 26f;
            }

            // Upgrade completion bar
            int installedLevels = 0;
            int totalLevels = 0;
            if (golemComp.Upgrades != null)
            {
                for (int i = 0; i < golemComp.Upgrades.Count; i++)
                {
                    TM_GolemUpgrade u = golemComp.Upgrades[i];
                    if (u?.golemUpgradeDef == null || u.golemUpgradeDef.maxLevel <= 0) continue;
                    installedLevels += Mathf.Clamp(u.currentLevel, 0, u.golemUpgradeDef.maxLevel);
                    totalLevels += u.golemUpgradeDef.maxLevel;
                }
            }
            float upgPct = totalLevels > 0 ? (float)installedLevels / totalLevels : 0f;
            DrawLabeledProgressBar(
                new Rect(0f, y, area.width, 22f),
                $"{Tr("TM_GolemGrimoire_UpgradeProgress", "Upgrades")}: {installedLevels} / {totalLevels}",
                upgPct,
                GoldAccent);
            y += 28f;

            return y;
        }

        private int CountMissingNonUpgradeParts()
        {
            if (golemPawn?.health?.hediffSet == null) return 0;
            int count = 0;
            foreach (Hediff_MissingPart mp in golemPawn.health.hediffSet.GetMissingPartsCommonAncestors())
            {
                if (mp?.Part?.def == null) continue;
                bool requiresUpg = golemComp?.Upgrades?.Any(u =>
                    u.golemUpgradeDef.bodypart == mp.Part.def && u.golemUpgradeDef.partRequiresUpgrade) ?? false;
                if (!requiresUpg) count++;
            }
            return count;
        }

        private static void DrawLabeledProgressBar(Rect rect, string label, float pct, Color fillColor)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.14f, 0.15f, 0.20f, 1f));
            Rect fill = new Rect(rect.x + 1f, rect.y + 1f, Mathf.Max(0f, (rect.width - 2f) * Mathf.Clamp01(pct)), rect.height - 2f);
            Widgets.DrawBoxSolid(fill, new Color(fillColor.r, fillColor.g, fillColor.b, 0.42f));
            GUI.color = new Color(fillColor.r, fillColor.g, fillColor.b, 0.65f);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height), label);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private float DrawStatsAndWorkSummary(float x, float y, float width)
        {
            Text.Font = GameFont.Tiny;
            if (golemPawn != null)
            {
                float sharp = golemPawn.GetStatValue(StatDefOf.ArmorRating_Sharp) * 100f;
                float blunt = golemPawn.GetStatValue(StatDefOf.ArmorRating_Blunt) * 100f;
                float heat = golemPawn.GetStatValue(StatDefOf.ArmorRating_Heat) * 100f;
                float move = golemPawn.GetStatValue(StatDefOf.MoveSpeed);
                GUI.color = MutedText;
                Widgets.Label(new Rect(x, y, width, 20f),
                    $"{Tr("TM_GolemGrimoire_ArmorLine", "Armor")}: {sharp:F0}% S / {blunt:F0}% B / {heat:F0}% H · {move:F1} c/s");
                y += 20f;
            }

            List<TM_GolemDef.GolemWorkTypes> workTypes = golemComp?.Golem?.golemDef?.golemWorkTypes;
            if (workTypes != null && workTypes.Count > 0)
            {
                var workParts = new List<string>();
                for (int i = 0; i < workTypes.Count; i++)
                {
                    TM_GolemDef.GolemWorkTypes gwt = workTypes[i];
                    if (gwt?.workTypeDef == null || !gwt.enabled) continue;
                    bool unlocked = !gwt.requiresUpgrade || (golemComp.Upgrades?.Any(u => u.golemUpgradeDef == gwt.golemUpgradeDef && u.currentLevel > 0) ?? false);
                    string item = gwt.workTypeDef.labelShort.CapitalizeFirst();
                    if (gwt.upgradedSkill != null)
                    {
                        int lvl = gwt.initialSkillLevel;
                        TM_GolemUpgrade match = golemComp.Upgrades?.FirstOrDefault(u => u.golemUpgradeDef == gwt.golemUpgradeDef);
                        if (match != null && match.currentLevel > 0)
                            lvl += gwt.skillBonusPerUpgrade * match.currentLevel;
                        item += $" ({lvl})";
                    }
                    if (!unlocked) item += " [🔒]";
                    workParts.Add(item);
                }
                if (workParts.Count > 0)
                {
                    string workText = $"{Tr("TM_GolemGrimoire_WorkTypes", "Work")}: {string.Join(", ", workParts)}";
                    float h = Text.CalcHeight(workText, width);
                    GUI.color = new Color(0.80f, 0.84f, 0.92f);
                    Widgets.Label(new Rect(x, y, width, h + 2f), workText);
                    y += h + 6f;
                }
            }

            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            return y;
        }

        private float DrawAutomationControls(float x, float y, float width)
        {
            Widgets.DrawLineHorizontal(x, y, width);
            y += 6f;

            Text.Font = GameFont.Tiny;
            float halfW = (width - 8f) * 0.5f;
            Widgets.CheckboxLabeled(new Rect(x, y, halfW, 22f), Tr("TM_GolemFollowsMaster", "Follow Master"), ref golemComp.followsMaster);
            Widgets.CheckboxLabeled(new Rect(x + halfW + 8f, y, halfW, 22f), Tr("TM_GolemDraftedFollow", "Follow Drafted"), ref golemComp.followsMasterDrafted);
            y += 24f;

            Widgets.CheckboxLabeled(new Rect(x, y, width, 22f), Tr("TM_GolemDormantWhenUpgrading", "Stay dormant while upgrades queued"), ref golemComp.remainDormantWhenUpgrading);
            y += 24f;
            Widgets.CheckboxLabeled(new Rect(x, y, width, 22f), Tr("TM_GolemUseAbilitiesWhileDormant", "Use workstation abilities while dormant"), ref golemComp.useAbilitiesWhenDormant);
            y += 28f;

            golemComp.threatRange = Widgets.HorizontalSlider(
                new Rect(x, y, width, 22f),
                golemComp.threatRange, 0f, 100f, false,
                $"{Tr("TM_GolemThreatRange", "Threat Range")}: {golemComp.threatRange:F0}", "0", "100", 1f);
            y += 28f;

            golemComp.minEnergyPctForAbilities = Widgets.HorizontalSlider(
                new Rect(x, y, width, 22f),
                golemComp.minEnergyPctForAbilities, 0f, 1f, false,
                $"{Tr("TM_GolemAbilityMinimum", "Min Ability Energy")}: {golemComp.minEnergyPctForAbilities:P0}", "0%", "100%", 0.01f);
            y += 28f;

            // Coupled Rest <= Awaken sliders
            float newRest = Widgets.HorizontalSlider(
                new Rect(x, y, width, 22f),
                golemComp.energyPctShouldRest, 0f, 0.95f, false,
                $"{Tr("TM_GolemRestMinimum", "Rest at Energy")}: {golemComp.energyPctShouldRest:P0}", "0%", "95%", 0.01f);
            golemComp.energyPctShouldRest = newRest;
            if (golemComp.energyPctShouldAwaken < golemComp.energyPctShouldRest + 0.05f)
                golemComp.energyPctShouldAwaken = Mathf.Clamp(golemComp.energyPctShouldRest + 0.05f, 0.1f, 1f);
            y += 28f;

            float newAwaken = Widgets.HorizontalSlider(
                new Rect(x, y, width, 22f),
                golemComp.energyPctShouldAwaken, 0.1f, 1f, false,
                $"{Tr("TM_GolemAwakenMinimum", "Awaken at Energy")}: {TM_GolemUtility.ShouldAwkenString(golemComp.energyPctShouldAwaken)}", "10%", "100%", 0.01f);
            golemComp.energyPctShouldAwaken = Mathf.Max(newAwaken, golemComp.energyPctShouldRest);
            y += 28f;

            Text.Font = GameFont.Small;
            return y;
        }

        private void DrawCenterColumn(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PanelBg);
            GUI.color = new Color(1f, 1f, 1f, 0.14f);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Rect inner = rect.ContractedBy(8f);

            // Search + Filter row
            Rect searchRect = new Rect(inner.x, inner.y, inner.width - 70f, 24f);
            searchQuery = Widgets.TextField(searchRect, searchQuery ?? string.Empty);
            if (Widgets.ButtonText(new Rect(searchRect.xMax + 4f, inner.y, 66f, 24f), Tr("TM_Clear", "Clear")))
                searchQuery = string.Empty;

            float filterY = searchRect.yMax + 6f;
            DrawFilterPills(new Rect(inner.x, filterY, inner.width, 24f));

            float listY = filterY + 30f;
            Rect listOuter = new Rect(inner.x, listY, inner.width, inner.yMax - listY);

            List<TM_GolemUpgrade> filtered = GetFilteredUpgrades();
            float cardH = 62f;
            float contentH = Mathf.Max(listOuter.height, filtered.Count * (cardH + 6f) + 8f);
            Rect listView = new Rect(0f, 0f, listOuter.width - 16f, contentH);

            Widgets.BeginScrollView(listOuter, ref centerScroll, listView);
            try
            {
                float cy = 0f;
                for (int i = 0; i < filtered.Count; i++)
                {
                    Rect cardRect = new Rect(0f, cy, listView.width, cardH);
                    DrawUpgradeCard(cardRect, filtered[i]);
                    cy += cardH + 6f;
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }

        private void DrawFilterPills(Rect rect)
        {
            var pills = new (UpgradeFilter filter, string label)[]
            {
                (UpgradeFilter.All, Tr("TM_Filter_All", "All")),
                (UpgradeFilter.Installed, Tr("TM_GolemGrimoire_FilterInstalled", "Installed")),
                (UpgradeFilter.Missing, Tr("TM_GolemGrimoire_FilterMissing", "Missing")),
                (UpgradeFilter.CoreEnergy, Tr("TM_GolemGrimoire_FilterCore", "Core")),
                (UpgradeFilter.Weapons, Tr("TM_GolemGrimoire_FilterWeapons", "Weapons")),
                (UpgradeFilter.Armor, Tr("TM_GolemGrimoire_FilterArmor", "Armor")),
                (UpgradeFilter.Special, Tr("TM_GolemGrimoire_FilterSpecial", "Special"))
            };

            Text.Font = GameFont.Tiny;
            float pillW = (rect.width - (pills.Length - 1) * 3f) / pills.Length;
            for (int i = 0; i < pills.Length; i++)
            {
                Rect pr = new Rect(rect.x + i * (pillW + 3f), rect.y, pillW, rect.height);
                bool active = activeFilter == pills[i].filter;
                Widgets.DrawBoxSolid(pr, active ? new Color(0.28f, 0.24f, 0.14f, 1f) : CardBg);
                GUI.color = active ? GoldAccent : new Color(1f, 1f, 1f, 0.18f);
                Widgets.DrawBox(pr, 1);
                GUI.color = active ? GoldAccent : Color.white;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(pr, pills[i].label);
                if (Widgets.ButtonInvisible(pr))
                    activeFilter = pills[i].filter;
            }
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        private static UpgradeFilter ClassifyUpgrade(TM_GolemUpgradeDef def)
        {
            if (def == null) return UpgradeFilter.Special;
            if (def.maxLevel == 0 || def.workstationCapacity == WorkstationCapacity.EnergyMax
                || def.workstationCapacity == WorkstationCapacity.Efficiency
                || def.workstationCapacity == WorkstationCapacity.EnergyRegeneration)
                return UpgradeFilter.CoreEnergy;
            if (def.verbProjectile != null || def.partRequiresUpgrade)
                return UpgradeFilter.Weapons;
            if (def.ability != null || (def.workstationEffects != null && def.workstationEffects.Count > 0)
                || (def.upgradeEnablesRecipes != null && def.upgradeEnablesRecipes.Count > 0)
                || (def.lifeStages != null && def.lifeStages.Count > 0))
                return UpgradeFilter.Special;
            return UpgradeFilter.Armor;
        }

        private List<TM_GolemUpgrade> GetFilteredUpgrades()
        {
            var list = new List<TM_GolemUpgrade>();
            if (golemComp?.Upgrades == null) return list;

            string q = searchQuery?.Trim();
            for (int i = 0; i < golemComp.Upgrades.Count; i++)
            {
                TM_GolemUpgrade u = golemComp.Upgrades[i];
                if (u?.golemUpgradeDef == null) continue;

                if (activeFilter == UpgradeFilter.Installed && u.currentLevel <= 0) continue;
                if (activeFilter == UpgradeFilter.Missing && (u.currentLevel > 0 || u.golemUpgradeDef.maxLevel <= 0)) continue;
                if (activeFilter == UpgradeFilter.CoreEnergy
                    || activeFilter == UpgradeFilter.Weapons
                    || activeFilter == UpgradeFilter.Armor
                    || activeFilter == UpgradeFilter.Special)
                {
                    if (ClassifyUpgrade(u.golemUpgradeDef) != activeFilter) continue;
                }

                if (!string.IsNullOrEmpty(q))
                {
                    string lbl = u.golemUpgradeDef.label ?? "";
                    string desc = u.golemUpgradeDef.description ?? "";
                    if (lbl.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && desc.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && u.golemUpgradeDef.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }
                list.Add(u);
            }
            return list;
        }

        private TM_GolemUpgrade FindConflictingInstalledUpgrade(TM_GolemUpgrade candidate)
        {
            BodyPartDef slot = candidate?.golemUpgradeDef?.OccupiedPart;
            if (slot == null || golemComp?.Upgrades == null) return null;
            for (int i = 0; i < golemComp.Upgrades.Count; i++)
            {
                TM_GolemUpgrade other = golemComp.Upgrades[i];
                if (other == null || other == candidate || other.currentLevel <= 0) continue;
                if (other.golemUpgradeDef?.OccupiedPart == slot
                    && (candidate.golemUpgradeDef.partRequiresUpgrade || candidate.golemUpgradeDef.occupiedPart != null
                        || other.golemUpgradeDef.partRequiresUpgrade || other.golemUpgradeDef.occupiedPart != null))
                {
                    return other;
                }
            }
            return null;
        }

        private void DrawUpgradeCard(Rect rect, TM_GolemUpgrade upgrade)
        {
            TM_GolemUpgradeDef def = upgrade.golemUpgradeDef;
            bool isSelected = selectedUpgrade == upgrade;
            bool isHovered = Mouse.IsOver(rect);
            if (isHovered) hoveredUpgrade = upgrade;

            int queued = workstation != null ? GolemComponentOrderPlanner.CountQueuedUpgradeBills(workstation, def) : 0;
            bool isMaxed = def.maxLevel > 0 && upgrade.currentLevel >= def.maxLevel;
            bool isInstalled = upgrade.currentLevel > 0;
            TM_GolemUpgrade conflict = !isInstalled ? FindConflictingInstalledUpgrade(upgrade) : null;

            Widgets.DrawBoxSolid(rect, isSelected ? CardSelectedBg : CardBg);
            Color borderColor = isSelected ? GoldAccent
                : isMaxed ? EmeraldAccent * 0.85f
                : queued > 0 ? CyanAccent * 0.85f
                : isInstalled ? GoldAccent * 0.55f
                : new Color(1f, 1f, 1f, 0.14f);
            GUI.color = borderColor;
            Widgets.DrawBox(rect, isSelected ? 2 : 1);
            GUI.color = Color.white;

            // Left icon / thumbnail
            Rect iconRect = new Rect(rect.x + 6f, rect.y + 7f, 48f, 48f);
            Widgets.DrawBoxSolid(iconRect, new Color(0.06f, 0.07f, 0.10f, 1f));
            Texture2D thumb = ResolveUpgradeTexture(def, Rot4.South, Mathf.Max(1, upgrade.currentLevel))
                ?? workstation?.def?.uiIcon
                ?? golemPawn?.def?.uiIcon;
            if (thumb != null)
            {
                GUI.color = isInstalled ? Color.white : new Color(0.65f, 0.72f, 0.82f, 0.75f);
                GUI.DrawTexture(iconRect.ContractedBy(3f), thumb, ScaleMode.ScaleToFit);
                GUI.color = Color.white;
            }

            // Title + Slot line
            float textX = iconRect.xMax + 8f;
            float rightControlsW = 132f;
            float textW = Mathf.Max(80f, rect.width - (textX - rect.x) - rightControlsW - 8f);

            Text.Font = GameFont.Small;
            GUI.color = isMaxed ? EmeraldAccent : (isInstalled ? GoldAccent : Color.white);
            Widgets.Label(new Rect(textX, rect.y + 5f, textW, 22f), def.LabelCap);

            Text.Font = GameFont.Tiny;
            string slotInfo = def.OccupiedPart != null
                ? $"{Tr("TM_GolemGrimoire_Slot", "Slot")}: {def.OccupiedPart.LabelCap}"
                : ClassifyCategoryLabel(ClassifyUpgrade(def));
            if (conflict != null)
            {
                GUI.color = AmberAccent;
                slotInfo += $" · {Tr("TM_GolemGrimoire_Replaces", "Replaces")} {conflict.golemUpgradeDef.LabelCap}";
            }
            else
            {
                GUI.color = MutedText;
            }
            Widgets.Label(new Rect(textX, rect.y + 27f, textW, 18f), slotInfo);

            // Brief summary line
            string brief = (def.description ?? "").Replace('\n', ' ').Replace('\r', ' ');
            if (brief.Length > 72) brief = brief.Substring(0, 69) + "...";
            GUI.color = new Color(0.75f, 0.78f, 0.84f);
            Widgets.Label(new Rect(textX, rect.y + 43f, textW + 40f, 16f), brief);

            // Right badge & active toggle
            Rect statusRect = new Rect(rect.xMax - rightControlsW, rect.y + 6f, rightControlsW - 8f, 20f);
            Text.Anchor = TextAnchor.MiddleRight;
            if (def.maxLevel == 0)
            {
                GUI.color = CyanAccent;
                Widgets.Label(statusRect, queued > 0
                    ? $"{Tr("TM_GolemGrimoire_Repair", "REPAIR")} (+{queued})"
                    : Tr("TM_GolemGrimoire_Repair", "REPAIR"));
            }
            else
            {
                GUI.color = isMaxed ? EmeraldAccent : (queued > 0 ? CyanAccent : (isInstalled ? GoldAccent : MutedText));
                string lvlBadge = $"{Tr("TM_LevelShort", "Lv.")} {upgrade.currentLevel}/{def.maxLevel}";
                if (queued > 0) lvlBadge += $" (+{queued})";
                Widgets.Label(statusRect, lvlBadge);
            }
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            if (isInstalled && def.maxLevel > 0)
            {
                Rect toggleRect = new Rect(rect.xMax - 86f, rect.y + 30f, 78f, 22f);
                bool enabledLocal = upgrade.enabled;
                Widgets.CheckboxLabeled(toggleRect, Tr("TM_GolemGrimoire_ActiveToggle", "Active"), ref enabledLocal);
                if (enabledLocal != upgrade.enabled)
                {
                    TM_SyncedCommands.GolemSetUpgradeEnabled(SyncTarget, def.defName, enabledLocal);
                }
            }

            Text.Font = GameFont.Small;

            // Select card when clicked outside checkbox
            Rect selectZone = isInstalled && def.maxLevel > 0
                ? new Rect(rect.x, rect.y, rect.width - 90f, rect.height)
                : rect;
            if (Widgets.ButtonInvisible(selectZone))
            {
                selectedUpgrade = upgrade;
            }
        }

        private static string ClassifyCategoryLabel(UpgradeFilter cat)
        {
            switch (cat)
            {
                case UpgradeFilter.CoreEnergy: return Tr("TM_GolemGrimoire_CatCore", "Core & Energy");
                case UpgradeFilter.Weapons: return Tr("TM_GolemGrimoire_CatWeapons", "Weapon & Limb Attachment");
                case UpgradeFilter.Armor: return Tr("TM_GolemGrimoire_CatArmor", "Armor & Chassis");
                default: return Tr("TM_GolemGrimoire_CatSpecial", "Special Module");
            }
        }

        private void DrawRightColumn(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PanelBg);
            GUI.color = new Color(1f, 1f, 1f, 0.14f);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Rect inner = rect.ContractedBy(10f);
            if (selectedUpgrade?.golemUpgradeDef == null)
            {
                Widgets.Label(inner, Tr("TM_GolemGrimoire_SelectPrompt", "Select an upgrade module to inspect requirements and queue crafting orders."));
                return;
            }

            TM_GolemUpgradeDef def = selectedUpgrade.golemUpgradeDef;
            RecipeDef recipe = def.recipe;
            List<GolemIngredientOrderPlan> plans = recipe != null
                ? GolemComponentOrderPlanner.BuildIngredientPlans(EffectiveMap, recipe, workstation?.Position ?? golemPawn?.Position ?? IntVec3.Invalid)
                : new List<GolemIngredientOrderPlan>();

            float footerH = 74f;
            Rect scrollOuter = new Rect(inner.x, inner.y, inner.width, inner.height - footerH - 8f);
            float descH = Text.CalcHeight(def.description ?? "", scrollOuter.width - 20f);
            float estH = Mathf.Max(scrollOuter.height, 210f + descH + plans.Count * 62f);
            Rect scrollView = new Rect(0f, 0f, scrollOuter.width - 16f, estH);

            Widgets.BeginScrollView(scrollOuter, ref rightScroll, scrollView);
            try
            {
                float y = 0f;

                Text.Font = GameFont.Medium;
                GUI.color = GoldAccent;
                Widgets.Label(new Rect(0f, y, scrollView.width, 30f), def.LabelCap);
                y += 30f;

                Text.Font = GameFont.Tiny;
                int queued = workstation != null ? GolemComponentOrderPlanner.CountQueuedUpgradeBills(workstation, def) : 0;
                GUI.color = CyanAccent;
                string rankText = def.maxLevel > 0
                    ? $"{Tr("TM_GolemGrimoire_CurrentLevel", "Current Level")}: {selectedUpgrade.currentLevel} / {def.maxLevel}" + (queued > 0 ? $" ({Tr("TM_GolemGrimoire_QueuedCount", "{0} queued", queued)})" : "")
                    : Tr("TM_GolemGrimoire_RestoresMissingParts", "Restores missing chassis parts");
                Widgets.Label(new Rect(0f, y, scrollView.width, 20f), rankText);
                y += 22f;

                // Research status
                ResearchProjectDef reqResearch = recipe?.researchPrerequisite
                    ?? recipe?.researchPrerequisites?.FirstOrDefault(rp => !rp.IsFinished)
                    ?? recipe?.researchPrerequisites?.FirstOrDefault();
                if (reqResearch != null)
                {
                    bool done = reqResearch.IsFinished;
                    GUI.color = done ? EmeraldAccent : CrimsonAccent;
                    string resStatus = done
                        ? $"✓ {Tr("TM_GolemGrimoire_ResearchComplete", "Research")}: {reqResearch.LabelCap}"
                        : $"○ {Tr("TM_GolemGrimoire_NeedsResearch", "Requires research: {0}", reqResearch.LabelCap)}";
                    Widgets.Label(new Rect(0f, y, scrollView.width, 20f), resStatus);
                    y += 22f;
                }

                // Exclusive slot conflict warning
                TM_GolemUpgrade conflict = selectedUpgrade.currentLevel <= 0 ? FindConflictingInstalledUpgrade(selectedUpgrade) : null;
                if (conflict != null)
                {
                    Rect warnBox = new Rect(0f, y, scrollView.width, 36f);
                    Widgets.DrawBoxSolid(warnBox, new Color(0.32f, 0.22f, 0.08f, 0.65f));
                    GUI.color = AmberAccent;
                    Widgets.Label(warnBox.ContractedBy(4f),
                        $"⚠ {Tr("TM_GolemGrimoire_SlotConflictWarn", "Shares slot [{0}] with {1} (installing replaces it).", def.OccupiedPart?.LabelCap ?? "Slot", conflict.golemUpgradeDef.LabelCap)}");
                    y += 42f;
                }

                // Description
                GUI.color = new Color(0.88f, 0.90f, 0.94f);
                Text.Font = GameFont.Small;
                if (!string.IsNullOrEmpty(def.description))
                {
                    float dh = Text.CalcHeight(def.description, scrollView.width);
                    Widgets.Label(new Rect(0f, y, scrollView.width, dh + 4f), def.description);
                    y += dh + 10f;
                }

                // Ingredient Tree & 1-Click Cross-Workbench Ordering
                Widgets.DrawLineHorizontal(0f, y, scrollView.width);
                y += 8f;

                Text.Font = GameFont.Small;
                GUI.color = GoldAccent;
                Widgets.Label(new Rect(0f, y, scrollView.width, 22f),
                    Tr("TM_GolemGrimoire_IngredientsHeader", "Required Components & Colony Stockpile"));
                GUI.color = Color.white;
                y += 26f;

                if (plans.Count == 0)
                {
                    Text.Font = GameFont.Tiny;
                    GUI.color = MutedText;
                    Widgets.Label(new Rect(0f, y, scrollView.width, 22f), Tr("TM_GolemGrimoire_NoIngredients", "No physical ingredients required."));
                    GUI.color = Color.white;
                    Text.Font = GameFont.Small;
                }
                else
                {
                    for (int i = 0; i < plans.Count; i++)
                    {
                        y = DrawIngredientRow(0f, y, scrollView.width, plans[i]);
                    }
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }

            // Footer action buttons
            Rect footerRect = new Rect(inner.x, scrollOuter.yMax + 8f, inner.width, footerH);
            DrawOrderFooter(footerRect, def, plans);
        }

        private float DrawIngredientRow(float x, float y, float width, GolemIngredientOrderPlan plan)
        {
            bool hasActionRow = !plan.IsSatisfied && (plan.ProducerRecipe != null || plan.QueuedCount > 0);
            float rowH = hasActionRow ? 56f : 32f;
            Rect box = new Rect(x, y, width, rowH);
            Widgets.DrawBoxSolid(box, CardBg);
            GUI.color = plan.IsSatisfied ? EmeraldAccent * 0.45f
                : plan.QueuedCount >= plan.MissingCount && plan.MissingCount > 0 ? CyanAccent * 0.55f
                : CrimsonAccent * 0.45f;
            Widgets.DrawBox(box, 1);
            GUI.color = Color.white;

            Rect iconR = new Rect(box.x + 5f, box.y + 4f, 24f, 24f);
            if (plan.RepresentativeThing?.uiIcon != null)
            {
                GUI.color = plan.RepresentativeThing.uiIconColor;
                GUI.DrawTexture(iconR, plan.RepresentativeThing.uiIcon, ScaleMode.ScaleToFit);
                GUI.color = Color.white;
            }

            string ingLabel = plan.Ingredient.IsFixedIngredient
                ? plan.Ingredient.FixedIngredient.LabelCap.ToString()
                : plan.Ingredient.filter.Summary.CapitalizeFirst();

            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(iconR.xMax + 6f, box.y + 5f, width - 135f, 20f), ingLabel);

            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = plan.IsSatisfied ? EmeraldAccent
                : (plan.QueuedCount > 0 ? CyanAccent : CrimsonAccent);
            string countText = $"{plan.AvailableCount} / {plan.RequiredCount}";
            if (!plan.IsSatisfied && plan.QueuedCount > 0)
                countText += $" (+{plan.QueuedCount})";
            Widgets.Label(new Rect(box.xMax - 102f, box.y + 4f, 96f, 20f), countText);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;

            if (hasActionRow)
            {
                Rect actionRect = new Rect(box.x + 6f, box.y + 29f, box.width - 12f, 22f);
                if (plan.CanOrderNow)
                {
                    string btnText = Tr(
                        "TM_GolemGrimoire_OrderOnBench",
                        "Order x{0} on {1}",
                        plan.RemainingToOrder,
                        plan.TargetWorktable.LabelShortCap);
                    if (Widgets.ButtonText(actionRect, btnText))
                    {
                        TM_SyncedCommands.GolemOrderComponentOnTable(
                            plan.TargetWorktable,
                            plan.ProducerRecipe.defName,
                            plan.MissingCount);
                    }
                }
                else if (plan.QueuedCount > 0 && plan.QueuedWorktable != null)
                {
                    string qText = Tr(
                        "TM_GolemGrimoire_QueuedJumpBench",
                        "Queued ({0}/{1}) — Jump to {2}",
                        plan.QueuedCount,
                        plan.MissingCount,
                        plan.QueuedWorktable.LabelShortCap);
                    if (Widgets.ButtonText(actionRect, qText))
                    {
                        CameraJumper.TryJumpAndSelect(plan.QueuedWorktable);
                        Close();
                    }
                }
                else if (plan.MissingResearch != null)
                {
                    GUI.color = AmberAccent;
                    Widgets.Label(actionRect, Tr("TM_GolemGrimoire_NeedsResearch", "Requires research: {0}", plan.MissingResearch.LabelCap));
                    GUI.color = Color.white;
                }
                else if (plan.RequiredWorktableDef != null)
                {
                    GUI.color = AmberAccent;
                    Widgets.Label(actionRect, Tr("TM_GolemGrimoire_NeedsBench", "Build workbench: {0}", plan.RequiredWorktableDef.LabelCap));
                    GUI.color = Color.white;
                }
            }

            Text.Font = GameFont.Small;
            return y + rowH + 6f;
        }

        private void DrawOrderFooter(Rect rect, TM_GolemUpgradeDef def, List<GolemIngredientOrderPlan> plans)
        {
            bool canQueueUpg = GolemComponentOrderPlanner.CanQueueUpgrade(workstation, selectedUpgrade, out string failReason);
            int orderableComponents = plans.Count(p => p.CanOrderNow);

            Rect topBtn = new Rect(rect.x, rect.y, rect.width, 32f);
            GUI.enabled = canQueueUpg;
            string queueLabel = !canQueueUpg
                ? (failReason ?? Tr("TM_GolemGrimoire_CannotQueue", "Unavailable"))
                : IsGolemActive
                    ? Tr("TM_GolemGrimoire_QueueAndRecall", "Queue Upgrade & Recall Golem")
                    : Tr("TM_GolemGrimoire_QueueUpgrade", "Queue Upgrade on Golem");
            if (Widgets.ButtonText(topBtn, queueLabel))
            {
                TM_SyncedCommands.GolemQueueUpgrade(SyncTarget, def.defName, recallIfActive: IsGolemActive);
            }
            GUI.enabled = true;

            Rect bottomBtn = new Rect(rect.x, topBtn.yMax + 6f, rect.width, 32f);
            bool canCombo = orderableComponents > 0 || canQueueUpg;
            GUI.enabled = canCombo && orderableComponents > 0;
            string comboLabel = orderableComponents > 0
                ? Tr("TM_GolemGrimoire_OrderAllAndUpgrade", "Order Missing Components ({0}) + Queue Upgrade", orderableComponents)
                : Tr("TM_GolemGrimoire_AllComponentsReady", "All craftable components ready or queued");
            if (Widgets.ButtonText(bottomBtn, comboLabel))
            {
                TM_SyncedCommands.GolemOrderAllAndQueueUpgrade(SyncTarget, def.defName, recallIfActive: IsGolemActive);
            }
            GUI.enabled = true;
        }
    }
}
