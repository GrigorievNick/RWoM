using TorannMagic.ModOptions;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// 3-Tier Local Map Aether Field Renderer:
    /// - Classic: Native RimWorld CellBoolDrawer discrete cell heatmap.
    /// - Enhanced: Smooth bilinearly interpolated GPU field contours & isolines (TM_Shader_AetherField, tier=1).
    /// - Ultra: Live velocity-advected Navier-Stokes mana caustics, swirling impurity clouds & pipe pulses (tier=2).
    /// </summary>
    public sealed class AetherOverlayDrawer : ICellBoolGiver
    {
        private const int OverlayRenderQueue = 3610;
        private const float OverlayOpacity = 0.48f;

        private readonly Map map;
        private readonly MapComponent_AetherFlow component;
        private CellBoolDrawer drawer;

        // GPU Shader Field resources (lazily allocated only when Enhanced/Ultra overlay is opened)
        private Texture2D gpuFieldTex;
        private Texture2D gpuImpurityTex;
        private Color32[] fieldPixels;
        private Color32[] impurityPixels;
        private Material gpuFieldMat;
        private bool gpuDirty = true;
        private bool markedThisFrame;
        private bool lastColorblindState;

        public Color Color => Color.white;

        public AetherOverlayDrawer(Map map, MapComponent_AetherFlow component)
        {
            this.map = map;
            this.component = component;
        }

        private CellBoolDrawer Drawer =>
            drawer ??= new CellBoolDrawer(this, map.Size.x, map.Size.z, OverlayRenderQueue, OverlayOpacity);

        public void MarkForDraw()
        {
            bool cbNow = TMAetherImpurityRegistry.UseColorblindPalette;
            if (cbNow != lastColorblindState)
            {
                lastColorblindState = cbNow;
                SetDirty();
            }
            markedThisFrame = true;
            if (!CanUseGpuField())
                Drawer.MarkForDraw();
        }

        public void Update()
        {
            if (CanUseGpuField())
            {
                if (markedThisFrame)
                {
                    markedThisFrame = false;
                    DrawGpuField();
                }
                return;
            }

            markedThisFrame = false;
            Drawer.CellBoolDrawerUpdate();
        }

        public void SetDirty()
        {
            gpuDirty = true;
            drawer?.SetDirty();
        }

        private bool CanUseGpuField()
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || !UnityData.IsInMainThread)
                return false;
            return TM_WaylithShaderEngine.TryGetShader("TM_Shader_AetherField") != null;
        }

        private void EnsureGpuResources(int w, int h)
        {
            int count = w * h;
            if (gpuFieldTex == null || gpuFieldTex.width != w || gpuFieldTex.height != h)
            {
                if (gpuFieldTex != null) Object.Destroy(gpuFieldTex);
                if (gpuImpurityTex != null) Object.Destroy(gpuImpurityTex);
                if (gpuFieldMat != null) Object.Destroy(gpuFieldMat);

                gpuFieldTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "TM_AetherGpuFieldTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                gpuImpurityTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "TM_AetherGpuImpurityTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                fieldPixels = new Color32[count];
                impurityPixels = new Color32[count];
                gpuFieldMat = TM_WaylithShaderEngine.CreateAetherFieldMaterial(gpuFieldTex, gpuImpurityTex);
                gpuDirty = true;
            }
            else if (gpuFieldMat == null)
            {
                gpuFieldMat = TM_WaylithShaderEngine.CreateAetherFieldMaterial(gpuFieldTex, gpuImpurityTex);
                gpuDirty = true;
            }
        }

        private void UploadGpuTexturesIfDirty(ViscousAetherSolver solver)
        {
            if (!gpuDirty) return;
            gpuDirty = false;

            int total = solver.CellCount;
            if (fieldPixels == null || fieldPixels.Length != total)
            {
                fieldPixels = new Color32[total];
                impurityPixels = new Color32[total];
            }

            FogGrid fog = map.fogGrid;
            AetherOverlaySubMode sub = MapComponent_AetherFlow.OverlaySubMode;

            for (int i = 0; i < total; i++)
            {
                if (fog != null && fog.IsFogged(i))
                {
                    fieldPixels[i] = new Color32(0, 128, 128, 0);
                    impurityPixels[i] = new Color32(0, 0, 0, 0);
                    continue;
                }

                LocalAetherCellSample s = solver.SampleIndex(i);
                bool visible = sub == AetherOverlaySubMode.PermeabilityAndDucts
                    || s.Permeability > 0.001f
                    || s.HasDuct
                    || s.HasPipeConduit;

                byte rRho = (byte)Mathf.Clamp(Mathf.RoundToInt((s.Density / 2.55f) * 255f), 0, 255);
                byte gVx = (byte)Mathf.Clamp(Mathf.RoundToInt((Mathf.Clamp(s.VelocityX, -1f, 1f) * 0.5f + 0.5f) * 255f), 0, 255);
                byte bVz = (byte)Mathf.Clamp(Mathf.RoundToInt((Mathf.Clamp(s.VelocityZ, -1f, 1f) * 0.5f + 0.5f) * 255f), 0, 255);
                fieldPixels[i] = new Color32(rRho, gVx, bVz, visible ? (byte)255 : (byte)0);

                int slot = s.DominantImpurity(out float impStr);
                byte rSlot = slot switch
                {
                    0 => 64,
                    1 => 128,
                    2 => 191,
                    3 => 255,
                    _ => 0
                };
                byte gImp = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(impStr) * 255f), 0, 255);
                byte bEng = EncodeEngineeringMask(s);
                impurityPixels[i] = new Color32(rSlot, gImp, bEng, 255);
            }

            gpuFieldTex.SetPixels32(fieldPixels);
            gpuFieldTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            gpuImpurityTex.SetPixels32(impurityPixels);
            gpuImpurityTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private static byte EncodeEngineeringMask(LocalAetherCellSample s)
        {
            if (s.HasPipeConduit) return 242;       // 0.95
            if (s.HasDuct) return 204;              // 0.80
            if (s.HasFilterGrate) return 166;       // 0.65
            if (s.Permeability <= 0.001f) return 115; // 0.45
            if (s.Permeability < 0.15f) return 77;  // 0.30
            if (s.Permeability < 0.60f) return 38;  // 0.15
            return 0;                               // 0.00
        }

        private void DrawGpuField()
        {
            var solver = component.Solver;
            if (solver == null) return;

            int w = map.Size.x;
            int h = map.Size.z;
            EnsureGpuResources(w, h);
            if (gpuFieldMat == null)
            {
                Drawer.MarkForDraw();
                Drawer.CellBoolDrawerUpdate();
                return;
            }

            UploadGpuTexturesIfDirty(solver);

            float tierVal = TM_WaylithShaderEngine.TierShaderValue;
            float subVal = MapComponent_AetherFlow.OverlaySubMode switch
            {
                AetherOverlaySubMode.Impurities => 1.0f,
                AetherOverlaySubMode.PermeabilityAndDucts => 2.0f,
                _ => 0.0f
            };

            var block = TM_WaylithShaderEngine.SharedBlock;
            block.Clear();
            float effectiveOpacity = (component.IsPlacementPreviewRequestedNow && !MapComponent_AetherFlow.ShowManaFlowOverlay)
                ? 0.30f // Lighter transparency during construction so terrain & blueprints remain crystal clear
                : OverlayOpacity;
            float cbFlag = TMAetherImpurityRegistry.UseColorblindPalette ? 1.0f : 0.0f;
            block.SetVector(TM_WaylithShaderEngine.PropMapParams, new Vector4(w, h, Time.realtimeSinceStartup, tierVal));
            block.SetVector(TM_WaylithShaderEngine.PropSubParams, new Vector4(subVal, effectiveOpacity, cbFlag, 0f));

            float y = AltitudeLayer.MetaOverlays.AltitudeFor() + 0.01f;
            Matrix4x4 matrix = Matrix4x4.TRS(new Vector3(w * 0.5f, y, h * 0.5f), Quaternion.identity, new Vector3(w, 1f, h));
            Graphics.DrawMesh(TM_WaylithShaderEngine.UnitUvQuad, matrix, gpuFieldMat, 0, null, 0, block);
        }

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
            Color impCol = TMAetherImpurityRegistry.GetEffectiveOverlayColor(slot);
            return Color.Lerp(densityCol, impCol, Mathf.Clamp(str * 0.58f, 0f, 0.52f));
        }

        public static Color EvaluateDensityColor(float density)
            => EvaluateDensityColor(density, TMAetherImpurityRegistry.UseColorblindPalette);

        public static Color EvaluateDensityColor(float density, bool colorblind)
        {
            if (colorblind)
            {
                // Monotonic-luminance Cividis-inspired ramp (zero red-green ambiguity: Deep Navy -> Cobalt -> Cerulean -> Ice-Silver -> Sand-Gold -> Ivory-Yellow)
                Color b0 = new Color(0.04f, 0.06f, 0.20f);
                Color b1 = new Color(0.10f, 0.26f, 0.58f);
                Color b2 = new Color(0.24f, 0.50f, 0.78f);
                Color b3 = new Color(0.56f, 0.74f, 0.88f);
                Color b4 = new Color(0.90f, 0.84f, 0.50f);
                Color b5 = new Color(1.00f, 0.97f, 0.72f);

                if (density <= 0.48f)
                    return Color.Lerp(b0, b1, Mathf.InverseLerp(0f, 0.48f, density));
                if (density <= 0.82f)
                    return Color.Lerp(b1, b2, Mathf.InverseLerp(0.48f, 0.82f, density));
                if (density <= 1.02f)
                    return Color.Lerp(b2, b3, Mathf.InverseLerp(0.82f, 1.02f, density));
                if (density <= 1.32f)
                    return Color.Lerp(b3, b4, Mathf.InverseLerp(1.02f, 1.32f, density));
                return Color.Lerp(b4, b5, Mathf.InverseLerp(1.32f, 2.10f, density));
            }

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
            Color baseCol = TMAetherImpurityRegistry.GetEffectiveOverlayColor(slot);
            return Color.Lerp(new Color(0.15f, 0.20f, 0.28f), baseCol, Mathf.Clamp01(str * 1.45f));
        }

        public static Color EvaluatePermeabilityColor(LocalAetherCellSample s)
        {
            bool cb = TMAetherImpurityRegistry.UseColorblindPalette;
            if (s.HasPipeConduit)
                return cb ? new Color(0.88f, 0.96f, 1.00f) : new Color(0.24f, 0.90f, 1.00f);
            if (s.HasDuct)
                return cb ? new Color(1.00f, 0.90f, 0.34f) : new Color(0.98f, 0.78f, 0.26f);
            if (s.HasFilterGrate)
                return cb ? new Color(0.36f, 0.78f, 1.00f) : new Color(0.32f, 0.96f, 0.74f);
            if (s.Permeability <= 0.001f)
                return cb ? new Color(0.10f, 0.12f, 0.20f) : new Color(0.42f, 0.18f, 0.56f);
            if (s.Permeability < 0.15f)
                return new Color(0.28f, 0.34f, 0.50f);
            if (s.Permeability < 0.60f)
                return cb ? new Color(0.86f, 0.52f, 0.12f) : new Color(0.76f, 0.54f, 0.28f);
            return cb ? new Color(0.22f, 0.52f, 0.82f) : new Color(0.18f, 0.62f, 0.74f);
        }
    }
}
