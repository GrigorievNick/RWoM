using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Compatibility;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    // Subtle, zero-allocation ground aura around magical/martial pawns:
    // - Player colonists: visible only while Drafted.
    // - Hostile & neutral pawns: always visible while standing & un-fogged.
    // - Built-in RWoM classes use distinct per-class colors; Kure / custom classes
    //   use clean Mage / Warrior / Hybrid domain colors.
    public static class ClassAuraRenderer
    {
        [StaticConstructorOnStartup]
        private static class AuraAssets
        {
            internal static readonly int ColorId = Shader.PropertyToID("_Color");
            internal static readonly Texture2D AuraTex;
            internal static readonly Material AuraMat;
            internal static readonly MaterialPropertyBlock PropBlock;

            static AuraAssets()
            {
                const int size = 128;
                AuraTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "TM_ClassAura",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float haze = Mathf.Pow(Mathf.Clamp01(1f - r), 2.0f) * 0.40f;
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.12f);
                        ring = ring * ring * 0.95f;
                        float alpha = Mathf.Clamp01(haze + ring);
                        AuraTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                AuraTex.Apply(false, true);
                AuraMat = MaterialPool.MatFrom(AuraTex, ShaderDatabase.MoteGlow, Color.white);
                PropBlock = new MaterialPropertyBlock();
            }
        }

        private static readonly Color DomainMage = new Color(0.46f, 0.52f, 1.00f);
        private static readonly Color DomainWarrior = new Color(0.92f, 0.36f, 0.24f);
        private static readonly Color DomainHybrid = new Color(0.96f, 0.74f, 0.28f);

        private static readonly Dictionary<string, Color> BuiltInColors = new Dictionary<string, Color>(StringComparer.Ordinal)
        {
            // Magic disciplines (Beta profileId + Classic trait defName)
            ["rwom.fire"] = new Color(1.00f, 0.42f, 0.14f),
            ["InnerFire"] = new Color(1.00f, 0.42f, 0.14f),
            ["rwom.ice"] = new Color(0.38f, 0.85f, 1.00f),
            ["HeartOfFrost"] = new Color(0.38f, 0.85f, 1.00f),
            ["rwom.lightning"] = new Color(0.45f, 0.68f, 1.00f),
            ["StormBorn"] = new Color(0.45f, 0.68f, 1.00f),
            ["rwom.arcanist"] = new Color(0.68f, 0.36f, 1.00f),
            ["Arcanist"] = new Color(0.68f, 0.36f, 1.00f),
            ["rwom.paladin"] = new Color(1.00f, 0.88f, 0.38f),
            ["Paladin"] = new Color(1.00f, 0.88f, 0.38f),
            ["rwom.priest"] = new Color(1.00f, 0.96f, 0.68f),
            ["Priest"] = new Color(1.00f, 0.96f, 0.68f),
            ["rwom.necromancer"] = new Color(0.28f, 0.88f, 0.42f),
            ["Necromancer"] = new Color(0.28f, 0.88f, 0.42f),
            ["Lich"] = new Color(0.24f, 0.94f, 0.50f),
            ["rwom.bloodmage"] = new Color(0.86f, 0.14f, 0.22f),
            ["BloodMage"] = new Color(0.86f, 0.14f, 0.22f),
            ["rwom.druid"] = new Color(0.26f, 0.82f, 0.34f),
            ["Druid"] = new Color(0.26f, 0.82f, 0.34f),
            ["rwom.geomancer"] = new Color(0.86f, 0.62f, 0.24f),
            ["Geomancer"] = new Color(0.86f, 0.62f, 0.24f),
            ["rwom.chronomancer"] = new Color(0.24f, 0.86f, 0.84f),
            ["Chronomancer"] = new Color(0.24f, 0.86f, 0.84f),
            ["rwom.enchanter"] = new Color(0.84f, 0.48f, 1.00f),
            ["Enchanter"] = new Color(0.84f, 0.48f, 1.00f),
            ["rwom.summoner"] = new Color(0.48f, 0.34f, 1.00f),
            ["Summoner"] = new Color(0.48f, 0.34f, 1.00f),
            ["rwom.technomancer"] = new Color(0.20f, 0.92f, 0.96f),
            ["Technomancer"] = new Color(0.20f, 0.92f, 0.96f),
            ["rwom.brightmage"] = new Color(1.00f, 0.95f, 0.56f),
            ["TM_Brightmage"] = new Color(1.00f, 0.95f, 0.56f),
            ["rwom.shaman"] = new Color(0.28f, 0.92f, 0.68f),
            ["TM_Shaman"] = new Color(0.28f, 0.92f, 0.68f),
            ["rwom.golemancer"] = new Color(0.90f, 0.56f, 0.22f),
            ["TM_Golemancer"] = new Color(0.90f, 0.56f, 0.22f),
            ["rwom.empath"] = new Color(0.96f, 0.54f, 0.78f),
            ["TM_Empath"] = new Color(0.96f, 0.54f, 0.78f),
            ["rwom.bard"] = new Color(1.00f, 0.70f, 0.34f),
            ["TM_Bard"] = new Color(1.00f, 0.70f, 0.34f),
            ["rwom.chaos"] = new Color(0.92f, 0.30f, 0.88f),
            ["ChaosMage"] = new Color(0.92f, 0.30f, 0.88f),
            ["rwom.warlock"] = new Color(0.76f, 0.16f, 0.54f),
            ["Warlock"] = new Color(0.76f, 0.16f, 0.54f),
            ["rwom.succubus"] = new Color(0.92f, 0.24f, 0.56f),
            ["Succubus"] = new Color(0.92f, 0.24f, 0.56f),
            ["rwom.weather"] = new Color(0.46f, 0.78f, 0.98f),
            ["TM_WeatherMage"] = new Color(0.46f, 0.78f, 0.98f),
            ["rwom.shadow"] = new Color(0.46f, 0.22f, 0.68f),
            ["rwom.shadowwalker"] = new Color(0.46f, 0.22f, 0.68f),
            ["TM_TheShadow"] = new Color(0.46f, 0.22f, 0.68f),

            // Martial disciplines (Beta profileId + Classic trait defName)
            ["rwom.gladiator"] = new Color(0.90f, 0.34f, 0.24f),
            ["Gladiator"] = new Color(0.90f, 0.34f, 0.24f),
            ["rwom.bladedancer"] = new Color(0.62f, 0.82f, 0.98f),
            ["Bladedancer"] = new Color(0.62f, 0.82f, 0.98f),
            ["rwom.sniper"] = new Color(0.74f, 0.84f, 0.34f),
            ["TM_Sniper"] = new Color(0.74f, 0.84f, 0.34f),
            ["rwom.ranger"] = new Color(0.36f, 0.76f, 0.32f),
            ["Ranger"] = new Color(0.36f, 0.76f, 0.32f),
            ["rwom.commander"] = new Color(0.96f, 0.78f, 0.26f),
            ["TM_Commander"] = new Color(0.96f, 0.78f, 0.26f),
            ["rwom.deathknight"] = new Color(0.72f, 0.14f, 0.18f),
            ["DeathKnight"] = new Color(0.72f, 0.14f, 0.18f),
            ["rwom.psionic"] = new Color(0.26f, 0.62f, 1.00f),
            ["TM_Psionic"] = new Color(0.26f, 0.62f, 1.00f),
            ["rwom.monk"] = new Color(1.00f, 0.78f, 0.24f),
            ["TM_Monk"] = new Color(1.00f, 0.78f, 0.24f),
            ["rwom.faceless"] = new Color(0.70f, 0.68f, 0.84f),
            ["Faceless"] = new Color(0.70f, 0.68f, 0.84f),
            ["rwom.supersoldier"] = new Color(0.34f, 0.74f, 0.88f),
            ["TM_SuperSoldier"] = new Color(0.34f, 0.74f, 0.88f),
            ["rwom.apothecary"] = new Color(0.34f, 0.86f, 0.48f),
            ["TM_Apothecary"] = new Color(0.34f, 0.86f, 0.48f),
        };

        internal static bool TryGetBuiltInColor(string key, out Color color)
        {
            color = default;
            return !string.IsNullOrEmpty(key) && BuiltInColors.TryGetValue(key, out color);
        }

        internal static Color GetDomainColor(Vocation vocation) => DomainColor(vocation);

        internal static void InvalidateCache(Pawn pawn)
        {
            int id = pawn?.thingIDNumber ?? -1;
            if (id > 0)
                AuraCache.Remove(id);
        }

        public static bool ShouldDraw(Pawn pawn)
        {
            if (ModOptions.Settings.Instance?.showClassAura != true) return false;
            if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Destroyed || pawn.Downed) return false;
            if (ClassAuraPreference.IsHidden(pawn)) return false;
            if (pawn.Map == null || pawn.Position.Fogged(pawn.Map)) return false;
            // Player colonists & slaves show the aura only while Drafted; calm colony prisoners hide it
            // unless actively hostile/aggro (e.g. prison break or berserk).
            if ((pawn.Faction == Faction.OfPlayer || pawn.IsSlaveOfColony) && !pawn.Drafted) return false;
            if (pawn.IsPrisonerOfColony && !pawn.HostileTo(Faction.OfPlayer) && !pawn.InAggroMentalState) return false;
            return true;
        }

        public static bool TryResolveColor(Pawn pawn, out Color color)
        {
            color = default;
            if (pawn == null) return false;
            if (ClassAuraPreference.IsHidden(pawn)) return false;
            if (ClassAuraPreference.TryResolveSelectedColor(pawn, out color)) return true;

            // 1. Beta progression disciplines first
            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                foreach (var path in state.Disciplines)
                {
                    if (path == null) continue;
                    // Built-in RWoM class gets its own signature color
                    if (BuiltInColors.TryGetValue(path.ClassId, out color))
                        return true;
                    // Custom / Kure class or Wanderer uses Mage / Warrior / Hybrid domain color
                    if (CustomClassProgression.IsCustomProfileId(path.ClassId) || path.ClassId == "rwom.wanderer")
                    {
                        color = DomainColor(path.Domain == DisciplineDomain.WarriorMage ? Vocation.WarriorMage
                            : path.Domain == DisciplineDomain.Magic ? Vocation.Mage : Vocation.Warrior);
                        return true;
                    }
                }
                if (state.Vocation != Vocation.None)
                {
                    color = DomainColor(state.Vocation);
                    return true;
                }
            }

            // 2. Classic traits (built-in RWoM classes get their per-class color)
            var traits = pawn.story?.traits?.allTraits;
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    var defName = traits[i]?.def?.defName;
                    if (defName != null && BuiltInColors.TryGetValue(defName, out color))
                        return true;
                }
            }

            // 3. Classic Kure / custom classes & generic mages/fighters use Mage / Warrior / Hybrid
            bool isMage = pawn.GetCompAbilityUserMagic()?.IsMagicUser == true;
            bool isFighter = pawn.GetCompAbilityUserMight()?.IsMightUser == true;
            if (isMage || isFighter)
            {
                color = DomainColor((isMage ? Vocation.Mage : Vocation.None) | (isFighter ? Vocation.Warrior : Vocation.None));
                return true;
            }

            return false;
        }

        private static Color DomainColor(Vocation vocation)
        {
            if (vocation == Vocation.WarriorMage) return DomainHybrid;
            if ((vocation & Vocation.Mage) != 0) return DomainMage;
            return DomainWarrior;
        }

        private struct AuraCacheEntry
        {
            public int ExpiresTick;
            public bool HasAura;
            public Color Color;
        }

        private static readonly Dictionary<int, AuraCacheEntry> AuraCache = new Dictionary<int, AuraCacheEntry>();
        private static int nextAuraCachePruneTick;
        private static int cachedGameHash;

        private static bool TryGetCachedAuraColor(Pawn pawn, out Color color)
        {
            int gameHash = Current.Game != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Current.Game) : 0;
            if (gameHash != cachedGameHash)
            {
                AuraCache.Clear();
                nextAuraCachePruneTick = 0;
                cachedGameHash = gameHash;
            }
            int now = Find.TickManager?.TicksGame ?? -1;
            int id = pawn.thingIDNumber;
            if (now >= 0 && id > 0 && AuraCache.TryGetValue(id, out AuraCacheEntry entry)
                && now <= entry.ExpiresTick && now >= entry.ExpiresTick - 60)
            {
                color = entry.Color;
                return entry.HasAura;
            }
            bool hasAura = TryResolveColor(pawn, out color);
            if (now >= 0 && id > 0)
            {
                if (now < nextAuraCachePruneTick - 600)
                {
                    nextAuraCachePruneTick = 0;
                }
                if (now >= nextAuraCachePruneTick && AuraCache.Count > 512)
                {
                    AuraCache.Clear();
                    nextAuraCachePruneTick = now + 600;
                }
                AuraCache[id] = new AuraCacheEntry
                {
                    ExpiresTick = now + 60,
                    HasAura = hasAura,
                    Color = color
                };
            }
            return hasAura;
        }

        public static void DrawFor(Pawn pawn)
        {
            if (!ShouldDraw(pawn)) return;
            if (!TryGetCachedAuraColor(pawn, out Color baseColor)) return;

            float phase = Time.realtimeSinceStartup * 2.1f + (pawn.thingIDNumber % 97) * 0.37f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
            float alpha = 0.42f + 0.10f * pulse; // Subtle, noticeable on dark & light terrain, never glaring
            float diameter = 1.48f + 0.06f * pulse;

            Vector3 pos = pawn.DrawPos;
            pos.y = AltitudeLayer.MoteLow.AltitudeFor();

            if (TM_WaylithShaderEngine.UseGpuShaders)
            {
                Material gpuAuraMat = TM_WaylithShaderEngine.GroundSanctuaryMat;
                if (gpuAuraMat != null)
                {
                    float r = diameter * 0.52f;
                    Vector3 gPos = new Vector3(pos.x, AltitudeLayer.Terrain.AltitudeFor() + 0.014f, pos.z);
                    var sBlock = TM_WaylithShaderEngine.SharedBlock;
                    sBlock.Clear();
                    sBlock.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(pos.x, pos.z, r, 0f));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(TM_WaylithShaderEngine.TierShaderValue, 2.0f, Time.realtimeSinceStartup + (pawn.thingIDNumber % 97) * 0.37f, 0f));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(alpha * 1.45f)));
                    sBlock.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(baseColor.r, baseColor.g, baseColor.b, 1f));
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(gPos, Quaternion.identity, new Vector3(r * 2.45f, 1f, r * 2.45f)), gpuAuraMat, 0, null, 0, sBlock);
                    return;
                }
            }

            AuraAssets.PropBlock.SetColor(AuraAssets.ColorId, new Color(baseColor.r, baseColor.g, baseColor.b, alpha));
            var matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(diameter, 1f, diameter));
            Graphics.DrawMesh(MeshPool.plane10, matrix, AuraAssets.AuraMat, 0, null, 0, AuraAssets.PropBlock);
        }
    }
}
