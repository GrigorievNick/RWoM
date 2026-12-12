using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    public enum TM_VfxBlendMode
    {
        Lit = 0,
        Post = 1,
        Add = 2
    }

    public enum TM_VfxPlane
    {
        Ground = 0,
        Standing25D = 1,
        Overhead = 2
    }

    /// <summary>
    /// Reusable sprite-sheet element with paired wide glow pass (*_glow.png).
    /// glowScale (~1.85x) ensures additive Gaussian bloom fades to zero well inside the quad edge.
    /// </summary>
    public class TM_VfxElementDef : Def
    {
        public string texPath;
        public string glowTexPath;
        public int gridCols = 1;
        public int gridRows = 1;
        public int frames = 1;
        public Vector2 baseSize = new Vector2(1.4f, 1.4f);
        public float glowScale = 1.85f;
        public Vector2 pivot = new Vector2(0.5f, 0.5f);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;

            if (string.IsNullOrWhiteSpace(texPath))
                yield return $"TM_VfxElementDef '{defName}' is missing <texPath>.";
            if (gridCols <= 0 || gridRows <= 0 || frames <= 0)
                yield return $"TM_VfxElementDef '{defName}' requires positive gridCols/gridRows/frames.";
            if (glowScale <= 0f)
                yield return $"TM_VfxElementDef '{defName}' requires positive glowScale.";
        }
    }

    public class TM_VfxEmitterDef
    {
        public float rate = 18f;
        public float emitDuration = 0.35f;
        public float spreadRadius = 0.14f;
        public float speedMin = 0.6f;
        public float speedMax = 2.2f;
        public float drag = 3.0f;
        public float lifeMin = 0.18f;
        public float lifeMax = 0.42f;
        public float sizeMin = 0.10f;
        public float sizeMax = 0.22f;
        public string colorStart = "#ffffff";
        public string colorMid = "#ffd166";
        public string colorEnd = "#ef476f";

        [Unsaved] internal Color ParsedStart = Color.white;
        [Unsaved] internal Color ParsedMid = new Color(1f, 0.82f, 0.4f);
        [Unsaved] internal Color ParsedEnd = new Color(0.94f, 0.28f, 0.44f);

        public void Resolve()
        {
            ParsedStart = TM_VfxTrack.ParseHexColor(colorStart, Color.white);
            ParsedMid = TM_VfxTrack.ParseHexColor(colorMid, ParsedStart);
            ParsedEnd = TM_VfxTrack.ParseHexColor(colorEnd, ParsedMid);
        }
    }

    public class TM_VfxLayerDef
    {
        public string name;
        public string element;
        public TM_VfxBlendMode mode = TM_VfxBlendMode.Post;
        public TM_VfxPlane plane = TM_VfxPlane.Overhead;
        public string color = "#ffffff";
        public string glowColor = "#ffffff";
        public string scale = "1";
        public string opacity = "1";
        public string glow = "0.65";
        public float spin = 0f;
        public float fps = 24f;
        public bool loop = false;
        public bool alignToDirection = false;
        public int fromRank = 0;
        public float perRankScale = 0.12f;
        public bool usePrimaryTint = true;
        public bool useGlowTint = true;
        public TM_VfxEmitterDef emitter;

        [Unsaved] internal TM_VfxElementDef ResolvedElement;
        [Unsaved] internal TM_VfxTrack ScaleTrack;
        [Unsaved] internal TM_VfxTrack OpacityTrack;
        [Unsaved] internal TM_VfxTrack GlowTrack;
        [Unsaved] internal Color ParsedColor = Color.white;
        [Unsaved] internal Color ParsedGlowColor = Color.white;

        public void Resolve()
        {
            ResolvedElement = string.IsNullOrEmpty(element)
                ? null
                : DefDatabase<TM_VfxElementDef>.GetNamedSilentFail(element);
            ScaleTrack = TM_VfxTrack.Parse(scale, 1f);
            OpacityTrack = TM_VfxTrack.Parse(opacity, 1f);
            GlowTrack = TM_VfxTrack.Parse(glow, 0.65f);
            ParsedColor = TM_VfxTrack.ParseHexColor(color, Color.white);
            ParsedGlowColor = TM_VfxTrack.ParseHexColor(glowColor, Color.white);
            emitter?.Resolve();
        }
    }

    /// <summary>
    /// Multi-layer declarative spell/reaction VFX composition (Lit -> Post -> Add).
    /// </summary>
    public class TM_VfxDef : Def
    {
        public float duration = 0.6f;
        public float loopStart = -1f;
        public float loopEnd = -1f;
        public List<TM_VfxLayerDef> layers = new List<TM_VfxLayerDef>();

        public override void ResolveReferences()
        {
            base.ResolveReferences();
            if (layers == null) return;
            for (int i = 0; i < layers.Count; i++)
                layers[i]?.Resolve();
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string err in base.ConfigErrors())
                yield return err;

            if (duration <= 0f)
                yield return $"TM_VfxDef '{defName}' requires duration > 0.";

            if (layers == null || layers.Count == 0)
            {
                yield return $"TM_VfxDef '{defName}' has no <layers>.";
                yield break;
            }

            for (int i = 0; i < layers.Count; i++)
            {
                var l = layers[i];
                if (l == null) continue;
                if (string.IsNullOrWhiteSpace(l.element))
                    yield return $"TM_VfxDef '{defName}' layer #{i} is missing <element>.";
                else if (DefDatabase<TM_VfxElementDef>.GetNamedSilentFail(l.element) == null)
                    yield return $"TM_VfxDef '{defName}' layer '{l.name ?? i.ToString()}' references unknown element '{l.element}'.";
            }
        }
    }
}
