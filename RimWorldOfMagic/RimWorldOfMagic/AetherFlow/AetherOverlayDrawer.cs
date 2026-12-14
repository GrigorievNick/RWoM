using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// Native RimWorld CellBoolDrawer heatmap layer for the 1:1 viscous Aether field
    /// (same underlying drawer architecture as vanilla Temperature/Roof/Fertility and AO overlays).
    /// </summary>
    public sealed class AetherOverlayDrawer : ICellBoolGiver
    {
        private const int OverlayRenderQueue = 3610;
        private const float OverlayOpacity = 0.48f;

        private readonly Map map;
        private readonly MapComponent_AetherFlow component;
        private CellBoolDrawer drawer;

        public Color Color => Color.white;

        public AetherOverlayDrawer(Map map, MapComponent_AetherFlow component)
        {
            this.map = map;
            this.component = component;
        }

        private CellBoolDrawer Drawer =>
            drawer ??= new CellBoolDrawer(this, map.Size.x, map.Size.z, OverlayRenderQueue, OverlayOpacity);

        public void MarkForDraw() => Drawer.MarkForDraw();

        public void Update() => Drawer.CellBoolDrawerUpdate();

        public void SetDirty() => drawer?.SetDirty();

        public bool GetCellBool(int index)
        {
            if (map.fogGrid != null && map.fogGrid.IsFogged(index))
                return false;

            var solver = component.Solver;
            if (solver == null || (uint)index >= (uint)solver.CellCount)
                return false;

            AetherOverlaySubMode sub = MapComponent_AetherFlow.OverlaySubMode;
            if (sub == AetherOverlaySubMode.PermeabilityAndDucts)
                return true;

            LocalAetherCellSample s = solver.SampleIndex(index);
            if (s.Permeability <= 0.001f && !s.HasDuct)
                return false;

            if (sub == AetherOverlaySubMode.Impurities)
            {
                s.DominantImpurity(out float impStr);
                return impStr >= 0.025f;
            }

            return true;
        }

        public Color GetCellExtraColor(int index)
        {
            var solver = component.Solver;
            if (solver == null || (uint)index >= (uint)solver.CellCount)
                return Color.clear;

            LocalAetherCellSample s = solver.SampleIndex(index);
            return MapComponent_AetherFlow.OverlaySubMode switch
            {
                AetherOverlaySubMode.Impurities => EvaluateImpurityOverlayColor(s),
                AetherOverlaySubMode.PermeabilityAndDucts => EvaluatePermeabilityColor(s),
                _ => EvaluateCombinedFlowFieldColor(s)
            };
        }

        public static Color EvaluateCombinedFlowFieldColor(LocalAetherCellSample s)
        {
            Color densityCol = EvaluateDensityColor(s.Density);
            int slot = s.DominantImpurity(out float str);
            if (slot < 0 || str < 0.08f) return densityCol;
            Color impCol = TMAetherImpurityRegistry.GetSlot(slot)?.overlayColor ?? densityCol;
            return Color.Lerp(densityCol, impCol, Mathf.Clamp(str * 0.55f, 0f, 0.48f));
        }

        public static Color EvaluateDensityColor(float density)
        {
            // 6-stop high-contrast arcane topography palette:
            // 0.00 (0% Vacuum)          -> Deep obsidian-void    (0.05, 0.07, 0.22)
            // 0.48 (48% Leeward shadow) -> Rich cobalt-sapphire  (0.10, 0.27, 0.70)
            // 0.82 (82% Calm trough)    -> Crisp cerulean-azure  (0.11, 0.56, 0.86)
            // 1.02 (102% Baseline)      -> Luminous emerald-aqua (0.16, 0.86, 0.72)
            // 1.32 (132% Leyline crest) -> Electric orchid-violet(0.68, 0.36, 0.98)
            // 2.05 (205%+ Surge sanctum)-> Radiant solar gold    (1.00, 0.78, 0.26)
            Color c0 = new Color(0.05f, 0.07f, 0.22f);
            Color c1 = new Color(0.10f, 0.27f, 0.70f);
            Color c2 = new Color(0.11f, 0.56f, 0.86f);
            Color c3 = new Color(0.16f, 0.86f, 0.72f);
            Color c4 = new Color(0.68f, 0.36f, 0.98f);
            Color c5 = new Color(1.00f, 0.78f, 0.26f);

            if (density <= 0.48f)
                return Color.Lerp(c0, c1, Mathf.InverseLerp(0f, 0.48f, density));
            if (density <= 0.82f)
                return Color.Lerp(c1, c2, Mathf.InverseLerp(0.48f, 0.82f, density));
            if (density <= 1.02f)
                return Color.Lerp(c2, c3, Mathf.InverseLerp(0.82f, 1.02f, density));
            if (density <= 1.32f)
                return Color.Lerp(c3, c4, Mathf.InverseLerp(1.02f, 1.32f, density));
            return Color.Lerp(c4, c5, Mathf.InverseLerp(1.32f, 2.10f, density));
        }

        public static Color EvaluateImpurityOverlayColor(LocalAetherCellSample s)
        {
            int slot = s.DominantImpurity(out float str);
            if (slot < 0 || str < 0.02f) return new Color(0.14f, 0.18f, 0.24f);
            Color baseCol = TMAetherImpurityRegistry.GetSlot(slot)?.overlayColor ?? new Color(0.6f, 0.8f, 1.0f);
            return Color.Lerp(new Color(0.15f, 0.20f, 0.28f), baseCol, Mathf.Clamp01(str * 1.45f));
        }

        public static Color EvaluatePermeabilityColor(LocalAetherCellSample s)
        {
            if (s.HasPipeConduit)
                return new Color(0.24f, 0.90f, 1.00f); // Pressurized pump pipe conduit
            if (s.HasDuct)
                return new Color(0.98f, 0.78f, 0.26f); // Glowing gold rune duct
            if (s.HasFilterGrate)
                return new Color(0.32f, 0.96f, 0.74f); // Purified filter wall / grate
            if (s.Permeability <= 0.001f)
                return new Color(0.42f, 0.18f, 0.56f); // 100% Sealed anti-magic barrier
            if (s.Permeability < 0.15f)
                return new Color(0.28f, 0.34f, 0.50f); // Heavy stone/metal damping
            if (s.Permeability < 0.60f)
                return new Color(0.76f, 0.54f, 0.28f); // Semi-permeable wood/fabric
            return new Color(0.18f, 0.62f, 0.74f);     // Open conductive channel
        }
    }
}
