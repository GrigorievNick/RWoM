using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TorannMagic.Visuals
{
    public enum TM_VfxEase
    {
        Linear = 0,
        InQuad = 1,
        OutQuad = 2,
        InOutQuad = 3,
        OutCubic = 4,
        OutBack = 5,
        OutExpo = 6,
        Spring = 7
    }

    public readonly struct TM_VfxKeyframe
    {
        public readonly float Time;
        public readonly float Value;
        public readonly TM_VfxEase Ease;

        public TM_VfxKeyframe(float time, float value, TM_VfxEase ease)
        {
            Time = time;
            Value = value;
            Ease = ease;
        }
    }

    /// <summary>
    /// Declarative keyframe track ("0:0.2 outBack, 0.12:1.0, 0.45:0.0 inQuad").
    /// Pure value math — safe in headless tests, UI preview, and world-space rendering.
    /// </summary>
    public sealed class TM_VfxTrack
    {
        private readonly TM_VfxKeyframe[] keys;
        private readonly float constantValue;

        public bool IsConstant => keys == null || keys.Length == 0;

        public TM_VfxTrack(float constant)
        {
            constantValue = constant;
            keys = null;
        }

        public TM_VfxTrack(TM_VfxKeyframe[] keyframes)
        {
            if (keyframes == null || keyframes.Length == 0)
            {
                constantValue = 0f;
                keys = null;
            }
            else if (keyframes.Length == 1)
            {
                constantValue = keyframes[0].Value;
                keys = null;
            }
            else
            {
                Array.Sort(keyframes, (a, b) => a.Time.CompareTo(b.Time));
                keys = keyframes;
                constantValue = keyframes[0].Value;
            }
        }

        public static TM_VfxTrack Parse(string raw, float fallback = 1f)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new TM_VfxTrack(fallback);

            string trimmed = raw.Trim();
            if (trimmed.IndexOf(':') < 0)
            {
                if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float single))
                    return new TM_VfxTrack(single);
                return new TM_VfxTrack(fallback);
            }

            string[] parts = trimmed.Split(',');
            var parsed = new List<TM_VfxKeyframe>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string seg = parts[i].Trim();
                if (seg.Length == 0) continue;

                int colon = seg.IndexOf(':');
                if (colon <= 0) continue;

                string tStr = seg.Substring(0, colon).Trim();
                string rest = seg.Substring(colon + 1).Trim();

                string vStr = rest;
                string eStr = string.Empty;
                int space = rest.IndexOf(' ');
                if (space > 0)
                {
                    vStr = rest.Substring(0, space).Trim();
                    eStr = rest.Substring(space + 1).Trim();
                }

                if (float.TryParse(tStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float t) &&
                    float.TryParse(vStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                {
                    parsed.Add(new TM_VfxKeyframe(t, v, ParseEase(eStr)));
                }
            }

            return parsed.Count == 0 ? new TM_VfxTrack(fallback) : new TM_VfxTrack(parsed.ToArray());
        }

        public float Evaluate(float time)
        {
            if (keys == null || keys.Length == 0)
                return constantValue;

            if (time <= keys[0].Time)
                return keys[0].Value;

            int last = keys.Length - 1;
            if (time >= keys[last].Time)
                return keys[last].Value;

            for (int i = 0; i < last; i++)
            {
                TM_VfxKeyframe a = keys[i];
                TM_VfxKeyframe b = keys[i + 1];
                if (time <= b.Time)
                {
                    float span = b.Time - a.Time;
                    if (span <= 1e-5f) return b.Value;
                    float u = Mathf.Clamp01((time - a.Time) / span);
                    float e = ApplyEase(a.Ease, u);
                    return a.Value + (b.Value - a.Value) * e;
                }
            }

            return keys[last].Value;
        }

        public static float ApplyEase(TM_VfxEase ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case TM_VfxEase.InQuad:
                    return t * t;
                case TM_VfxEase.OutQuad:
                    return 1f - (1f - t) * (1f - t);
                case TM_VfxEase.InOutQuad:
                    return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
                case TM_VfxEase.OutCubic:
                    return 1f - Mathf.Pow(1f - t, 3f);
                case TM_VfxEase.OutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    float m = t - 1f;
                    return 1f + c3 * m * m * m + c1 * m * m;
                }
                case TM_VfxEase.OutExpo:
                    return t >= 0.999f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
                case TM_VfxEase.Spring:
                    return 1f - Mathf.Cos(t * Mathf.PI * 2.5f) * Mathf.Exp(-5f * t);
                default:
                    return t;
            }
        }

        private static TM_VfxEase ParseEase(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return TM_VfxEase.Linear;
            if (raw.StartsWith("inQuad", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.InQuad;
            if (raw.StartsWith("outQuad", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.OutQuad;
            if (raw.StartsWith("inOutQuad", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.InOutQuad;
            if (raw.StartsWith("outCubic", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.OutCubic;
            if (raw.StartsWith("outBack", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.OutBack;
            if (raw.StartsWith("outExpo", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.OutExpo;
            if (raw.StartsWith("spring", StringComparison.OrdinalIgnoreCase)) return TM_VfxEase.Spring;
            return TM_VfxEase.Linear;
        }

        public static Color ParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string s = hex.Trim();
            if (s[0] == '#') s = s.Substring(1);
            if (s.Length == 6 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                return new Color(
                    ((rgb >> 16) & 0xFF) / 255f,
                    ((rgb >> 8) & 0xFF) / 255f,
                    (rgb & 0xFF) / 255f,
                    1f);
            }
            if (s.Length == 8 && uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgba))
            {
                return new Color(
                    ((rgba >> 24) & 0xFF) / 255f,
                    ((rgba >> 16) & 0xFF) / 255f,
                    ((rgba >> 8) & 0xFF) / 255f,
                    (rgba & 0xFF) / 255f);
            }
            return fallback;
        }

        public static Color EvaluateThreeStopColor(Color start, Color mid, Color end, float life01)
        {
            life01 = Mathf.Clamp01(life01);
            return life01 < 0.45f
                ? Color.Lerp(start, mid, life01 / 0.45f)
                : Color.Lerp(mid, end, (life01 - 0.45f) / 0.55f);
        }
    }
}
