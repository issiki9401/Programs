namespace triangle_tree
{
    /// <summary>
    /// 色彩空間轉換與漸層插值工具。
    /// </summary>
    public static class ColorUtils
    {
        /// <summary>
        /// 將 RGB 顏色轉換為 HSV（H: 0~360, S: 0~1, V: 0~1）。
        /// </summary>
        public static (float H, float S, float V) RgbToHsv(Color c)
        {
            float r = c.R / 255f;
            float g = c.G / 255f;
            float b = c.B / 255f;

            float max = MathF.Max(r, MathF.Max(g, b));
            float min = MathF.Min(r, MathF.Min(g, b));
            float delta = max - min;

            float h = 0f;
            if (delta > 1e-5f)
            {
                if (MathF.Abs(max - r) < 1e-5f)
                {
                    h = 60f * (((g - b) / delta) % 6f);
                }
                else if (MathF.Abs(max - g) < 1e-5f)
                {
                    h = 60f * (((b - r) / delta) + 2f);
                }
                else
                {
                    h = 60f * (((r - g) / delta) + 4f);
                }

                if (h < 0f) h += 360f;
            }

            float s = max <= 1e-5f ? 0f : delta / max;
            return (h, s, max);
        }

        /// <summary>
        /// 將 HSV 色彩轉換為 RGB Color。
        /// </summary>
        public static Color HsvToRgb(float h, float s, float v, int alpha = 255)
        {
            h = ((h % 360f) + 360f) % 360f;
            s = Math.Clamp(s, 0f, 1f);
            v = Math.Clamp(v, 0f, 1f);
            alpha = Math.Clamp(alpha, 0, 255);

            float c = v * s;
            float x = c * (1f - MathF.Abs((h / 60f) % 2f - 1f));
            float m = v - c;

            float r, g, b;
            if (h < 60f) { r = c; g = x; b = 0f; }
            else if (h < 120f) { r = x; g = c; b = 0f; }
            else if (h < 180f) { r = 0f; g = c; b = x; }
            else if (h < 240f) { r = 0f; g = x; b = c; }
            else if (h < 300f) { r = x; g = 0f; b = c; }
            else { r = c; g = 0f; b = x; }

            return Color.FromArgb(
                alpha,
                Math.Clamp((int)MathF.Round((r + m) * 255f), 0, 255),
                Math.Clamp((int)MathF.Round((g + m) * 255f), 0, 255),
                Math.Clamp((int)MathF.Round((b + m) * 255f), 0, 255));
        }

        /// <summary>
        /// 在 HSV 空間沿最短色相路徑進行平滑插值，過渡比直接 RGB 更自然。
        /// </summary>
        public static Color LerpHsv(Color a, Color b, float t, int alpha = 255)
        {
            t = Math.Clamp(t, 0f, 1f);
            var (h1, s1, v1) = RgbToHsv(a);
            var (h2, s2, v2) = RgbToHsv(b);

            if (s1 < 0.03f) h1 = h2;
            if (s2 < 0.03f) h2 = h1;

            float dh = h2 - h1;
            if (dh > 180f) dh -= 360f;
            else if (dh < -180f) dh += 360f;

            float h = h1 + dh * t;
            float s = s1 + (s2 - s1) * t;
            float v = v1 + (v2 - v1) * t;

            return HsvToRgb(h, s, v, alpha);
        }

        /// <summary>
        /// 在 RGB 空間線性插值，常用於 UI 微動畫過渡。
        /// </summary>
        public static Color LerpRgb(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return Color.FromArgb(
                (int)MathF.Round(a.A + (b.A - a.A) * t),
                (int)MathF.Round(a.R + (b.R - a.R) * t),
                (int)MathF.Round(a.G + (b.G - a.G) * t),
                (int)MathF.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>
        /// 調整顏色亮度倍率，供方塊內部立體漸層產生高光與陰影。
        /// </summary>
        public static Color AdjustBrightness(Color c, float factor)
        {
            var (h, s, v) = RgbToHsv(c);
            float newV = Math.Clamp(v * factor, 0f, 1f);
            float newS = factor > 1f ? Math.Clamp(s * (1f - (factor - 1f) * 0.35f), 0f, 1f) : s;
            return HsvToRgb(h, newS, newV, c.A);
        }
    }

    /// <summary>
    /// 預設調色盤項目，包含樹幹、樹葉與深淺主題對應的畫布背景漸層。
    /// </summary>
    public sealed class PalettePreset
    {
        public string Name { get; init; } = string.Empty;
        public Color TrunkColor { get; init; }
        public Color LeafColor { get; init; }
        public bool IsRainbow { get; init; }
        public Color DarkBgTop { get; init; }
        public Color DarkBgBottom { get; init; }
        public Color LightBgTop { get; init; }
        public Color LightBgBottom { get; init; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// 內建精選調色盤集合，搭配 Zinc 中性深灰與磨砂毛玻璃質感調校。
    /// </summary>
    public static class PalettePresets
    {
        public static IReadOnlyList<PalettePreset> All { get; } = new List<PalettePreset>
        {
            new PalettePreset
            {
                Name = "經典森林",
                TrunkColor = Color.FromArgb(153, 44, 44),
                LeafColor = Color.FromArgb(52, 168, 83),
                IsRainbow = false,
                DarkBgTop = Color.FromArgb(9, 9, 11),
                DarkBgBottom = Color.FromArgb(20, 20, 24),
                LightBgTop = Color.FromArgb(250, 250, 250),
                LightBgBottom = Color.FromArgb(232, 232, 236)
            },
            new PalettePreset
            {
                Name = "秋楓落葉",
                TrunkColor = Color.FromArgb(124, 52, 28),
                LeafColor = Color.FromArgb(245, 158, 11),
                IsRainbow = false,
                DarkBgTop = Color.FromArgb(14, 11, 11),
                DarkBgBottom = Color.FromArgb(26, 20, 18),
                LightBgTop = Color.FromArgb(252, 248, 244),
                LightBgBottom = Color.FromArgb(242, 230, 218)
            },
            new PalettePreset
            {
                Name = "粉櫻春色",
                TrunkColor = Color.FromArgb(120, 82, 72),
                LeafColor = Color.FromArgb(244, 114, 182),
                IsRainbow = false,
                DarkBgTop = Color.FromArgb(13, 11, 15),
                DarkBgBottom = Color.FromArgb(25, 20, 28),
                LightBgTop = Color.FromArgb(253, 247, 250),
                LightBgBottom = Color.FromArgb(244, 229, 237)
            },
            new PalettePreset
            {
                Name = "賽博靛青",
                TrunkColor = Color.FromArgb(99, 102, 241),
                LeafColor = Color.FromArgb(34, 211, 238),
                IsRainbow = false,
                DarkBgTop = Color.FromArgb(9, 10, 18),
                DarkBgBottom = Color.FromArgb(19, 20, 36),
                LightBgTop = Color.FromArgb(244, 246, 254),
                LightBgBottom = Color.FromArgb(228, 232, 248)
            },
            new PalettePreset
            {
                Name = "深海珊瑚",
                TrunkColor = Color.FromArgb(30, 64, 175),
                LeafColor = Color.FromArgb(45, 212, 191),
                IsRainbow = false,
                DarkBgTop = Color.FromArgb(9, 14, 20),
                DarkBgBottom = Color.FromArgb(15, 26, 34),
                LightBgTop = Color.FromArgb(242, 250, 252),
                LightBgBottom = Color.FromArgb(222, 238, 244)
            },
            new PalettePreset
            {
                Name = "極光彩虹",
                TrunkColor = Color.FromArgb(244, 63, 94),
                LeafColor = Color.FromArgb(99, 102, 241),
                IsRainbow = true,
                DarkBgTop = Color.FromArgb(9, 9, 12),
                DarkBgBottom = Color.FromArgb(20, 20, 26),
                LightBgTop = Color.FromArgb(248, 248, 250),
                LightBgBottom = Color.FromArgb(230, 230, 238)
            }
        };
    }
}
