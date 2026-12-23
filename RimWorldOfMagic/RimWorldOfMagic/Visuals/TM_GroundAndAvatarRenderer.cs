using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// [VFX-3]:
    /// 1) World-space Z-depth ground floors (ShaderDatabase.Transparent / renderQueue 2900 at Terrain + 0.012f)
    ///    drawn ABOVE terrain and UNDER walls, furniture, and pawns, with a soft breathing MoteGlow accent.
    /// 2) Native Waylith pawn-silhouette Avatar glow (Map/MotePawnBodyGlow via GlobalTextureAtlasManager)
    ///    for Lich, Spirit (free & possessed), Death Knight, and drafted Ascended mages.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TM_GroundAndAvatarRenderer
    {
        private struct CachedGroundSlot
        {
            public int KeyId;
            public float Cx;
            public float Cz;
            public float Radius;
            public bool HasTris;
        }

        private static readonly List<Mesh> GroundMeshes = new List<Mesh>(16);
        private static readonly List<CachedGroundSlot> GroundCache = new List<CachedGroundSlot>(16);
        private static readonly List<Vector3> Verts = new List<Vector3>(256);
        private static readonly List<Vector2> Uvs = new List<Vector2>(256);
        private static readonly List<Color32> Cols = new List<Color32>(256);
        private static readonly List<int> Tris = new List<int>(384);

        private static int groundFrame = -1;
        private static int groundSlotsUsed = 0;

        private static Shader avatarGlowShader;
        private static bool resolvedAvatarShader;

        private static ThingDef cachedMagicCircleDef;
        private static ThingDef cachedEnchanterStoneDef;
        private static ThingDef cachedHealingCircleDef;
        private static HediffDef cachedLichHediffDef;
        private static bool defsResolved;

        static TM_GroundAndAvatarRenderer()
        {
            TM_VfxPlayer.OnDrawMapExtras += DrawForMap;
        }

        public static bool IsEnabled()
            => ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.showAvatarAndGroundVfx;

        private static void EnsureDefs()
        {
            if (defsResolved) return;
            defsResolved = true;
            cachedMagicCircleDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MagicCircle");
            cachedEnchanterStoneDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_EnchanterStone");
            cachedHealingCircleDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_HealingCircle");
            cachedLichHediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_LichHD");
        }

        public static void DrawForMap(Map map)
        {
            if (map == null || !IsEnabled()) return;
            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            if (intensity <= 0.05f) return;

            EnsureDefs();
            float time = Time.realtimeSinceStartup;

            DrawBuildingAndSpellZones(map, intensity, time);
            DrawPawnZonesAndAvatars(map, intensity, time);
        }

        private static void DrawBuildingAndSpellZones(Map map, float intensity, float time)
        {
            // 1. Magic Circle buildings
            if (cachedMagicCircleDef != null)
            {
                var list = map.listerThings.ThingsOfDef(cachedMagicCircleDef);
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t == null || !t.Spawned || t.Position.Fogged(map)) continue;
                    DrawWorldGroundDisc(
                        t.thingIDNumber,
                        t.DrawPos,
                        radius: 4.35f,
                        floorColor: new Color(0.68f, 0.44f, 0.98f, 0.30f * intensity),
                        glowColor: new Color(0.50f, 0.28f, 0.96f, 0.22f * intensity),
                        time: time,
                        slotOffset: i);
                }
            }

            // 2. Enchanter Rune Stones
            if (cachedEnchanterStoneDef != null)
            {
                var list = map.listerThings.ThingsOfDef(cachedEnchanterStoneDef);
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t == null || !t.Spawned || t.Position.Fogged(map)) continue;
                    DrawWorldGroundDisc(
                        t.thingIDNumber,
                        t.DrawPos,
                        radius: 3.35f,
                        floorColor: new Color(0.80f, 0.48f, 1.00f, 0.28f * intensity),
                        glowColor: new Color(0.38f, 0.78f, 1.00f, 0.20f * intensity),
                        time: time,
                        slotOffset: i + 4);
                }
            }

                // 3. Priest Healing Circles (all ranks)
            string[] healDefs = { "TM_HealingCircle", "TM_HealingCircle_I", "TM_HealingCircle_II", "TM_HealingCircle_III" };
            for (int d = 0; d < healDefs.Length; d++)
            {
                ThingDef hd = d == 0 ? cachedHealingCircleDef : DefDatabase<ThingDef>.GetNamedSilentFail(healDefs[d]);
                if (hd == null) continue;
                var list = map.listerThings.ThingsOfDef(hd);
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t == null || !t.Spawned || t.Position.Fogged(map)) continue;
                    DrawWorldGroundDisc(
                        t.thingIDNumber,
                        t.DrawPos,
                        radius: 3.75f + d * 0.25f,
                        floorColor: new Color(1.00f, 0.93f, 0.62f, 0.32f * intensity),
                        glowColor: new Color(0.98f, 0.78f, 0.30f, 0.24f * intensity),
                        time: time,
                        slotOffset: i + 8);
                }
            }

            if (!TM_WaylithShaderEngine.UseGpuShaders)
                return;

            // 4. Active Magic Circle & Small Magic Circle Rituals (spinning ritual vortex + participating mage mana tethers!)
            DrawActiveMagicCircleRituals(map, "TM_MagicCircle", 3.65f);
            DrawActiveMagicCircleRituals(map, "TM_SmallMagicCircle", 2.35f);

            // 5. Elemental Rifts (active crimson-violet dimensional vortex)
            DrawBuildingZoneForDef(map, "TM_ElementalRift", 2.45f, TM_GpuZoneMode.DimensionalPortalVortex, -1.0f,
                new Color(0.92f, 0.22f, 0.42f), new Color(0.76f, 0.38f, 1.00f), 0.92f, underPawns: false);
            DrawBuildingZoneForDef(map, "TM_ElementalRift_Defenders", 2.45f, TM_GpuZoneMode.DimensionalPortalVortex, 1.0f,
                new Color(0.32f, 0.78f, 1.00f), new Color(0.76f, 0.56f, 1.00f), 0.92f, underPawns: false);

            // 6. Shaman Totems & Summoned Magical Utility Nodes / Mines / Pylons
            DrawBuildingZoneForDef(map, "Building_TMTotem_Lightning", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.30f, 0.74f, 1.00f), new Color(0.88f, 0.97f, 1.00f), 0.72f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_Totem_Lightning", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.30f, 0.74f, 1.00f), new Color(0.88f, 0.97f, 1.00f), 0.72f, underPawns: true);
            DrawBuildingZoneForDef(map, "Building_TMTotem_Earth", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.78f, 0.56f, 0.30f), new Color(1.00f, 0.86f, 0.50f), 0.72f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_Totem_Earth", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.78f, 0.56f, 0.30f), new Color(1.00f, 0.86f, 0.50f), 0.72f, underPawns: true);
            DrawBuildingZoneForDef(map, "Building_TMTotem_Healing", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.26f, 0.92f, 0.56f), new Color(0.86f, 1.00f, 0.56f), 0.72f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_Totem_Healing", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.26f, 0.92f, 0.56f), new Color(0.86f, 1.00f, 0.56f), 0.72f, underPawns: true);

            DrawBuildingZoneForDef(map, "TM_Sunlight", 2.35f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(1.00f, 0.86f, 0.38f), new Color(1.00f, 0.97f, 0.82f), 0.68f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_PowerNode", 1.55f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.36f, 0.78f, 1.00f), new Color(0.82f, 0.95f, 1.00f), 0.68f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_Heater", 1.45f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(1.00f, 0.52f, 0.18f), new Color(1.00f, 0.84f, 0.42f), 0.62f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_Cooler", 1.45f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.42f, 0.84f, 1.00f), new Color(0.88f, 0.98f, 1.00f), 0.62f, underPawns: true);
            DrawBuildingZoneForDef(map, "DefensePylon", 1.35f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.38f, 0.80f, 1.00f), new Color(0.86f, 0.96f, 1.00f), 0.64f, underPawns: true);
            DrawBuildingZoneForDef(map, "TM_ManaMine", 1.05f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                new Color(0.76f, 0.36f, 1.00f), new Color(0.96f, 0.72f, 1.00f), 0.58f, underPawns: true);
        }

        private static void DrawActiveMagicCircleRituals(Map map, string defName, float vortexRadius)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (td == null) return;
            var list = map.listerThings.ThingsOfDef(td);
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is Building_TMMagicCircleBase circle) || !circle.Spawned || circle.Position.Fogged(map))
                    continue;
                if (circle.MageList == null || circle.MageList.Count == 0 || circle.ActiveJob == null)
                    continue;

                Vector3 center = circle.GetCircleCenter.ToVector3Shifted();
                TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    center, vortexRadius, TM_GpuZoneMode.DimensionalPortalVortex, 1.0f,
                    new Color(0.68f, 0.40f, 1.00f), new Color(0.44f, 0.88f, 1.00f),
                    alpha: 0.92f, underPawns: false, timeOffset: (circle.thingIDNumber & 63) * 0.19f);

                for (int m = 0; m < circle.MageList.Count; m++)
                {
                    Pawn mage = circle.MageList[m];
                    if (mage == null || !mage.Spawned || mage.Map != map) continue;
                    TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(mage);
                    TM_GpuSkillVfxDirector.TryDrawImmediateBeam(
                        mage.DrawPos, center, Time.realtimeSinceStartup, -1f, 0.44f,
                        skyPillar: false, school: pal.School, rank: 2, primary: pal.Primary, glow: pal.Glow,
                        seedId: mage.thingIDNumber, explicitMode: 2f);
                }
            }
        }

        private static void DrawBuildingZoneForDef(
            Map map,
            string defName,
            float radius,
            TM_GpuZoneMode mode,
            float subRank,
            Color primary,
            Color glow,
            float alpha,
            bool underPawns)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (td == null) return;
            var list = map.listerThings.ThingsOfDef(td);
            for (int i = 0; i < list.Count; i++)
            {
                Thing t = list[i];
                if (t == null || !t.Spawned || t.Position.Fogged(map)) continue;
                TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    t.DrawPos, radius, mode, subRank, primary, glow, alpha, underPawns, (t.thingIDNumber & 63) * 0.23f);
            }
        }

        private static void DrawPawnZonesAndAvatars(Map map, float intensity, float time)
        {
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null) return;

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed || p.Position.Fogged(map)) continue;
                if (!p.RaceProps.Humanlike) continue;

                bool isDraftedOrHostile = p.Drafted || (p.Faction != null && p.HostileTo(Faction.OfPlayer));
                if (ClassAuraPreference.IsHidden(p)) continue;

                bool hasExplicitAura = ClassAuraPreference.TryResolveSelectedSchool(p, out TM_VisualSchool explicitSchool);

                // A. Under-pawn Sanctuary / Harmonic / Ascended Ground Floors (renderQueue 2900)
                if (isDraftedOrHostile)
                {
                    if (hasExplicitAura && (IsAscendedMage(p) || IsPriestOrPaladin(p) || IsBard(p)))
                    {
                        TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePaletteForSchool(p, explicitSchool);
                        DrawWorldGroundDisc(
                            p.thingIDNumber ^ 0xA5CE,
                            p.DrawPos,
                            radius: 2.55f,
                            floorColor: new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.23f * intensity),
                            glowColor: new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.17f * intensity),
                            time: time,
                            slotOffset: i & 7);
                    }
                    else if (IsPriestOrPaladin(p))
                    {
                        TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p);
                        DrawWorldGroundDisc(
                            p.thingIDNumber ^ 0x51A0,
                            p.DrawPos,
                            radius: 2.65f,
                            floorColor: new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.24f * intensity),
                            glowColor: new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.18f * intensity),
                            time: time,
                            slotOffset: i & 7);
                    }
                    else if (IsBard(p))
                    {
                        DrawWorldGroundDisc(
                            p.thingIDNumber ^ 0xBA2D,
                            p.DrawPos,
                            radius: 2.55f,
                            floorColor: new Color(1.00f, 0.72f, 0.36f, 0.22f * intensity),
                            glowColor: new Color(0.95f, 0.48f, 0.68f, 0.16f * intensity),
                            time: time,
                            slotOffset: i & 7);
                    }
                    else if (IsAscendedMage(p))
                    {
                        TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p);
                        DrawWorldGroundDisc(
                            p.thingIDNumber ^ 0xA5CE,
                            p.DrawPos,
                            radius: 2.45f,
                            floorColor: new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.22f * intensity),
                            glowColor: new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.17f * intensity),
                            time: time,
                            slotOffset: i & 7);
                    }
                }

                // B. Native Waylith Pawn Body Silhouette Glow (Map/MotePawnBodyGlow)
                if (TryResolveAvatarGlowColor(p, isDraftedOrHostile, out Color avatarGlow, out float avatarStrength))
                {
                    DrawPawnAvatarGlow(p, avatarGlow, avatarStrength * intensity, time);
                }
            }
        }

        private static bool IsPriestOrPaladin(Pawn p)
        {
            if (ClassIdentity.TryGetState(p, out var st) &&
                (st.Find("rwom.priest") != null || st.Find("rwom.paladin") != null))
                return true;
            var tr = p.story?.traits;
            return tr != null && (tr.HasTrait(TorannMagicDefOf.Priest) || tr.HasTrait(TorannMagicDefOf.Paladin));
        }

        private static bool IsBard(Pawn p)
        {
            if (ClassIdentity.TryGetState(p, out var st) && st.Find("rwom.bard") != null)
                return true;
            return p.story?.traits?.HasTrait(TorannMagicDefOf.TM_Bard) == true;
        }

        private static bool IsAscendedMage(Pawn p)
        {
            if (!ClassIdentity.TryGetState(p, out var st)) return false;
            foreach (var d in st.Disciplines)
            {
                if (d != null && d.Stage >= InitiationStage.Ascended)
                    return true;
            }
            return false;
        }

        public static bool TryResolveAvatarGlowColor(Pawn p, bool isDraftedOrHostile, out Color glowColor, out float strength)
        {
            glowColor = default;
            strength = 0f;
            if (p == null) return false;

            // 1. Lich — always carries a subtle eerie necrotic/aspect silhouette aura
            bool isLich = (p.story?.traits?.HasTrait(TorannMagicDefOf.Lich) == true)
                       || (cachedLichHediffDef != null && p.health?.hediffSet?.GetFirstHediffOfDef(cachedLichHediffDef) != null);
            if (isLich)
            {
                TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p);
                glowColor = pal.AspectDefName != null ? pal.Glow : new Color(0.24f, 0.94f, 0.54f);
                strength = isDraftedOrHostile ? 0.26f : 0.16f;
                return true;
            }

            // 2. Spirit (ethereal form or possessed host in combat)
            if (SpiritRebirthHealthForm.HasForm(p))
            {
                var aspect = SpiritEtherealVisuals.AspectOf(p);
                glowColor = SpiritEtherealVisuals.BodyColor(aspect);
                glowColor.a = 1f;
                strength = 0.22f;
                return true;
            }
            if (isDraftedOrHostile && SpiritRebirthState.TryGetPossessingSpirit(p, out Pawn soul))
            {
                var aspect = SpiritEtherealVisuals.AspectOf(soul);
                glowColor = SpiritEtherealVisuals.BodyColor(aspect);
                glowColor.a = 1f;
                strength = 0.20f;
                return true;
            }

            // 3. Drafted / Hostile Death Knight, Demonkin, or Ascended Mage
            if (!isDraftedOrHostile) return false;

            var tr = p.story?.traits;
            if (tr != null && (tr.HasTrait(TorannMagicDefOf.DeathKnight) || tr.HasTrait(TorannMagicDefOf.Warlock) || tr.HasTrait(TorannMagicDefOf.Succubus)))
            {
                TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p);
                glowColor = pal.Glow;
                strength = 0.20f;
                return true;
            }

            if (IsAscendedMage(p))
            {
                TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p);
                glowColor = Color.Lerp(pal.Primary, pal.Glow, 0.5f);
                strength = 0.22f;
                return true;
            }

            return false;
        }

        // =====================================================================
        // WORLD-SPACE Z-DEPTH GROUND MESH (renderQueue 2900, under pawns/walls)
        // =====================================================================

        private static void DrawWorldGroundDisc(
            int keyId,
            Vector3 center,
            float radius,
            Color floorColor,
            Color glowColor,
            float time,
            int slotOffset)
        {
            if (TM_WaylithShaderEngine.UseGpuShaders)
            {
                Material gpuSanctuaryMat = TM_WaylithShaderEngine.GroundSanctuaryMat;
                if (gpuSanctuaryMat != null)
                {
                    float y = AltitudeLayer.Terrain.AltitudeFor() + 0.012f + (slotOffset & 15) * 0.0003f;
                    Vector3 pos = new Vector3(center.x, y, center.z);
                    var sBlock = TM_WaylithShaderEngine.SharedBlock;
                    sBlock.Clear();
                    sBlock.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(center.x, center.z, radius, 0f));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(TM_WaylithShaderEngine.TierShaderValue, 1.0f, time + (keyId & 15) * 0.37f, 1.0f));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(floorColor.r, floorColor.g, floorColor.b, Mathf.Clamp01(floorColor.a * 2.35f)));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(glowColor.r, glowColor.g, glowColor.b, 1.0f));
                    float diam = radius * 2.45f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(diam, 1f, diam)), gpuSanctuaryMat, 0, null, 0, sBlock);
                    return;
                }
            }

            Material floorMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_GroundSanctuary", TM_VfxBlendMode.Lit);
            Material lightMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_GroundSanctuary_glow", TM_VfxBlendMode.Add);
            if (floorMat == null && lightMat == null) return;

            if (Time.frameCount != groundFrame)
            {
                groundFrame = Time.frameCount;
                groundSlotsUsed = 0;
            }

            if (groundSlotsUsed >= 24) return; // safety cap per frame
            int slot = groundSlotsUsed++;
            while (GroundMeshes.Count <= slot)
            {
                GroundMeshes.Add(new Mesh { name = "TM_GroundZone_" + GroundMeshes.Count });
                GroundCache.Add(default);
            }

            Mesh mesh = GroundMeshes[slot];
            CachedGroundSlot prev = GroundCache[slot];
            float qx = Mathf.Round(center.x * 20f) * 0.05f;
            float qz = Mathf.Round(center.z * 20f) * 0.05f;
            float qr = Mathf.Round(radius * 20f) * 0.05f;

            bool hasTris;
            if (prev.KeyId == keyId && Mathf.Approximately(prev.Cx, qx) && Mathf.Approximately(prev.Cz, qz) && Mathf.Approximately(prev.Radius, qr))
            {
                hasTris = prev.HasTris;
            }
            else
            {
                BuildWorldTiledDisc(qx, qz, qr, (uint)keyId, tileSpan: 4f);
                hasTris = Tris.Count > 0;
                mesh.Clear();
                if (hasTris)
                {
                    mesh.SetVertices(Verts);
                    mesh.SetUVs(0, Uvs);
                    mesh.SetColors(Cols);
                    mesh.SetTriangles(Tris, 0);
                    mesh.RecalculateBounds();
                }
                GroundCache[slot] = new CachedGroundSlot { KeyId = keyId, Cx = qx, Cz = qz, Radius = qr, HasTris = hasTris };
            }

            if (!hasTris) return;

            var block = TM_VfxTextureCache.SharedPropBlock;
            int colId = TM_VfxTextureCache.ColorPropId;
            float breath = 0.86f + 0.14f * Mathf.Sin(time * 2.1f + (keyId & 15));

            if (floorMat != null && floorColor.a > 0.004f)
            {
                // Drawn just above terrain (renderQueue 2900) and BELOW buildings, walls & pawns via Z-depth!
                float y = AltitudeLayer.Terrain.AltitudeFor() + 0.012f + (slotOffset & 15) * 0.0003f;
                block.SetColor(colId, floorColor);
                Graphics.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(0f, y, 0f)), floorMat, 0, null, 0, block);
            }

            if (lightMat != null && glowColor.a > 0.004f)
            {
                float y = AltitudeLayer.FloorEmplacement.AltitudeFor() + (slotOffset & 15) * 0.0003f;
                Color gc = glowColor;
                gc.a *= breath;
                block.SetColor(colId, gc);
                Graphics.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(0f, y, 0f)), lightMat, 0, null, 0, block);
            }
        }

        private static void BuildWorldTiledDisc(float cx, float cz, float r, uint seed, float tileSpan)
        {
            Verts.Clear(); Uvs.Clear(); Cols.Clear(); Tris.Clear();
            const float step = 1.0f; // 1-cell world quads lying strictly inside 4-cell UV tiles (0..1 clamped safe)
            float reach = r * 1.08f + step;
            int x0 = Mathf.FloorToInt((cx - reach) / step);
            int x1 = Mathf.CeilToInt((cx + reach) / step);
            int z0 = Mathf.FloorToInt((cz - reach) / step);
            int z1 = Mathf.CeilToInt((cz + reach) / step);
            float du = step / tileSpan;

            for (int iz = z0; iz < z1; iz++)
            {
                float za = iz * step, zb = za + step;
                float v0 = FracTile(za / tileSpan);
                for (int ix = x0; ix < x1; ix++)
                {
                    float xa = ix * step, xb = xa + step;
                    float a00 = DiscAlpha(cx, cz, r, seed, xa, za);
                    float a01 = DiscAlpha(cx, cz, r, seed, xa, zb);
                    float a11 = DiscAlpha(cx, cz, r, seed, xb, zb);
                    float a10 = DiscAlpha(cx, cz, r, seed, xb, za);
                    if (a00 + a01 + a11 + a10 <= 0.004f) continue;

                    float u0 = FracTile(xa / tileSpan);
                    int n = Verts.Count;
                    Verts.Add(new Vector3(xa, 0f, za)); Uvs.Add(new Vector2(u0, v0)); Cols.Add(ToAlpha32(a00));
                    Verts.Add(new Vector3(xa, 0f, zb)); Uvs.Add(new Vector2(u0, v0 + du)); Cols.Add(ToAlpha32(a01));
                    Verts.Add(new Vector3(xb, 0f, zb)); Uvs.Add(new Vector2(u0 + du, v0 + du)); Cols.Add(ToAlpha32(a11));
                    Verts.Add(new Vector3(xb, 0f, za)); Uvs.Add(new Vector2(u0 + du, v0)); Cols.Add(ToAlpha32(a10));

                    Tris.Add(n); Tris.Add(n + 1); Tris.Add(n + 2);
                    Tris.Add(n); Tris.Add(n + 2); Tris.Add(n + 3);
                }
            }
        }

        private static float DiscAlpha(float cx, float cz, float r, uint seed, float x, float z)
        {
            float dx = x - cx, dz = z - cz;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float ang = Mathf.Atan2(dz, dx);
            float p1 = (seed & 1023u) / 1023f * 6.2831853f;
            float wander = 0.05f * (0.6f * Mathf.Sin(3f * ang + p1) + 0.4f * Mathf.Sin(7f * ang - p1));
            float outer = r * (1f + wander);
            float band = Mathf.Min(1.35f, 0.55f * r);
            float t = Mathf.Clamp01((d - (outer - band)) / Mathf.Max(0.01f, band));
            return 1f - t * t * (3f - 2f * t);
        }

        private static float FracTile(float v)
        {
            float f = v - Mathf.Floor(v);
            return f > 0.999f ? 0f : f;
        }

        private static Color32 ToAlpha32(float a)
            => new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));

        // =====================================================================
        // NATIVE WAYLITH PAWN SILHOUETTE AVATAR GLOW (Map/MotePawnBodyGlow)
        // =====================================================================

        private static void DrawPawnAvatarGlow(Pawn pawn, Color glowColor, float alpha, float time)
        {
            if (alpha <= 0.01f || pawn.GetPosture() != PawnPosture.Standing || pawn.IsPsychologicallyInvisible())
                return;

            if (!resolvedAvatarShader)
            {
                resolvedAvatarShader = true;
                avatarGlowShader = ShaderDatabase.LoadShader("Map/MotePawnBodyGlow") ?? ShaderDatabase.MoteGlow;
            }
            if (avatarGlowShader == null) return;

            if (!GlobalTextureAtlasManager.TryGetPawnFrameSet(pawn, out PawnTextureAtlasFrameSet fs, out _))
                return;

            Rot4 facing = pawn.Rotation;
            int index = fs.GetIndex(facing, PawnDrawMode.BodyAndHead);
            if (fs.isDirty[index])
            {
                Find.PawnCacheCamera.rect = fs.uvRects[index];
                Find.PawnCacheRenderer.RenderPawn(pawn, fs.atlas, Vector3.zero, 1f, 0f, facing);
                Find.PawnCacheCamera.rect = new Rect(0f, 0f, 1f, 1f);
                fs.isDirty[index] = false;
            }

            Mesh mesh = fs.meshes[index];
            if (mesh == null) return;

            Material glowMat = MaterialPool.MatFrom(new MaterialRequest(fs.atlas, avatarGlowShader));
            if (glowMat == null) return;

            var block = TM_VfxTextureCache.SharedPropBlock;
            int colId = TM_VfxTextureCache.ColorPropId;
            float pulse = 0.85f + 0.15f * Mathf.Sin(time * 3.4f + (pawn.thingIDNumber & 31));

            Vector3 basePos = pawn.DrawPos;
            basePos.y += 0.08f; // drawn cleanly around pawn layers

            // Two subtle form-fitting halo passes (inner rim + soft outer upward breath)
            Color c1 = glowColor; c1.a = Mathf.Clamp01(alpha * pulse);
            block.SetColor(colId, c1);
            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(basePos + new Vector3(0f, 0f, 0.015f), Quaternion.identity, new Vector3(1.06f, 1f, 1.06f)),
                glowMat, 0, null, 0, block);

            Color c2 = glowColor; c2.a = Mathf.Clamp01(alpha * 0.52f * pulse);
            block.SetColor(colId, c2);
            Graphics.DrawMesh(
                mesh,
                Matrix4x4.TRS(basePos + new Vector3(0f, 0.0004f, 0.045f), Quaternion.identity, new Vector3(1.13f, 1f, 1.13f)),
                glowMat, 0, null, 0, block);
        }
    }
}
