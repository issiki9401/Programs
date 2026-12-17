using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace gravity.Theme
{
    /// <summary>
    /// Tokyo Night 純實色色彩系統、統一 DPI 縮放比例尺與 GraphicsUnit.Pixel 字體工廠。
    /// </summary>
    internal static class TokyoNightTheme
    {
        /// <summary>
        /// 目前視窗相對於 96 DPI 的縮放倍率（確保所有幾何尺寸與像素字體在高 DPI 下 100% 同步）。
        /// </summary>
        public static float UiScale { get; private set; } = 1f;

        public static void UpdateScale(float dpi)
        {
            UiScale = Math.Clamp(dpi / 96f, 1f, 2.5f);
        }

        public static int S(float px) => (int)MathF.Round(px * UiScale);
        public static float Sf(float px) => px * UiScale;

        // 純實色背景與階層卡片色（無玻璃透明，對齊幾何極簡層次）
        public static readonly Color CanvasBg = Color.FromArgb(19, 20, 31);         // #13141f 純淨深色畫布
        public static readonly Color SidebarBg = Color.FromArgb(26, 27, 38);        // #1a1b26 外層側邊欄底
        public static readonly Color ToolbarBg = SidebarBg;                         // 相容別名
        public static readonly Color CardBg = Color.FromArgb(32, 35, 51);           // #202333 內層分組卡片底
        public static readonly Color SectionBg = Color.FromArgb(23, 25, 37);        // #171925 數值膠囊與前綴槽深底
        public static readonly Color Surface = Color.FromArgb(38, 42, 62);          // #262a3e 按鈕與輸入框底
        public static readonly Color SurfaceHover = Color.FromArgb(49, 55, 80);     // #313750
        public static readonly Color SurfaceActive = Color.FromArgb(60, 68, 98);    // #3c4462
        public static readonly Color GridDot = Color.FromArgb(34, 38, 56);          // 畫布極淡點陣

        // 邊框與分隔線
        public static readonly Color Border = Color.FromArgb(48, 54, 78);           // #30364e
        public static readonly Color BorderHover = Color.FromArgb(75, 84, 120);     // #4b5478
        public static readonly Color BorderFocus = Color.FromArgb(122, 162, 247);   // #7aa2f7

        // 文字階層
        public static readonly Color TextPrimary = Color.FromArgb(208, 216, 250);   // #d0d8fa 亮主文字
        public static readonly Color TextSecondary = Color.FromArgb(154, 165, 206); // #9aa5ce
        public static readonly Color TextMuted = Color.FromArgb(106, 117, 162);     // #6a75a2

        // Tokyo Night 霓虹強調色
        public static readonly Color Blue = Color.FromArgb(122, 162, 247);          // #7aa2f7
        public static readonly Color Cyan = Color.FromArgb(125, 207, 255);          // #7dcfff
        public static readonly Color Purple = Color.FromArgb(187, 154, 247);        // #bb9af7
        public static readonly Color TogglePurple = Color.FromArgb(157, 124, 216);  // #9d7cd8
        public static readonly Color Green = Color.FromArgb(158, 206, 106);         // #9ece6a
        public static readonly Color Teal = Color.FromArgb(115, 218, 202);          // #73daca
        public static readonly Color Amber = Color.FromArgb(224, 175, 104);         // #e0af68
        public static readonly Color Orange = Color.FromArgb(255, 158, 100);        // #ff9e64
        public static readonly Color Red = Color.FromArgb(247, 118, 142);           // #f7768e

        // 統一 GraphicsUnit.Pixel 放大字體工廠（由呼叫端 using 釋放）
        public static Font CreateTitleFont() =>
            new("Microsoft JhengHei UI", Sf(16f), FontStyle.Bold, GraphicsUnit.Pixel);

        public static Font CreateSectionFont() =>
            new("Microsoft JhengHei UI", Sf(14f), FontStyle.Bold, GraphicsUnit.Pixel);

        public static Font CreateControlFont(bool bold = false) =>
            new("Microsoft JhengHei UI", Sf(13.5f), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

        public static Font CreateSmallFont(bool bold = false) =>
            new("Microsoft JhengHei UI", Sf(12f), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);

        public static Font CreateInputFont() =>
            new("Consolas", Sf(14f), FontStyle.Bold, GraphicsUnit.Pixel);

        public static Font CreateBadgeFont() =>
            new("Consolas", Sf(12.5f), FontStyle.Bold, GraphicsUnit.Pixel);

        public static Font CreateHudTitleFont() =>
            new("Microsoft JhengHei UI", Sf(13.5f), FontStyle.Bold, GraphicsUnit.Pixel);

        public static Font CreateHudSubFont() =>
            new("Microsoft JhengHei UI", Sf(11.5f), FontStyle.Regular, GraphicsUnit.Pixel);

        public static Font CreateToastFont() =>
            new("Microsoft JhengHei UI", Sf(13.5f), FontStyle.Regular, GraphicsUnit.Pixel);

        /// <summary>
        /// 小球隨機高對比霓虹色盤（8 色）。
        /// </summary>
        public static readonly Color[] ParticlePalette =
        {
            Red,     // #f7768e 櫻紅
            Orange,  // #ff9e64 暖橘
            Amber,   // #e0af68 琥珀金
            Green,   // #9ece6a 青檸綠
            Teal,    // #73daca 薄荷青
            Cyan,    // #7dcfff 冰藍
            Blue,    // #7aa2f7 電光藍
            Purple   // #bb9af7 薰衣草紫
        };

        /// <summary>
        /// 從調色盤隨機挑選一個色彩，可指定盡量避開的顏色以提升視覺差異度。
        /// </summary>
        public static Color PickRandomParticleColor(Random rng, Color? avoid = null)
        {
            if (avoid.HasValue && ParticlePalette.Length > 1)
            {
                Color picked;
                int guard = 0;
                do
                {
                    picked = ParticlePalette[rng.Next(ParticlePalette.Length)];
                    guard++;
                }
                while (picked.ToArgb() == avoid.Value.ToArgb() && guard < 8);
                return picked;
            }

            return ParticlePalette[rng.Next(ParticlePalette.Length)];
        }

        /// <summary>
        /// 建立圓角矩形路徑，並保護矩形尺寸過小或半徑異常的邊界情況。
        /// </summary>
        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return path;
            }

            float maxRadius = Math.Min(rect.Width, rect.Height) * 0.5f;
            float r = Math.Clamp(radius, 0f, maxRadius);
            if (r <= 0.01f)
            {
                path.AddRectangle(rect);
                return path;
            }

            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);

        public static float Lerp(float a, float b, float t)
        {
            t = Clamp01(t);
            return a + (b - a) * t;
        }

        public static Color LerpColor(Color a, Color b, float t)
        {
            t = Clamp01(t);
            int alpha = (int)Math.Round(a.A + (b.A - a.A) * t);
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(alpha, r, g, bl);
        }

        public static float EaseOutCubic(float t)
        {
            t = Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float EaseInOutCubic(float t)
        {
            t = Clamp01(t);
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - MathF.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        public static float EaseOutBack(float t)
        {
            t = Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>
        /// 透過 DWM API 套用 Windows 原生深色標題列與對應 #1a1b26 底色。
        /// </summary>
        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;

            try
            {
                int useDark = 1;
                const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
                const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
                const int DWMWA_CAPTION_COLOR = 35;

                if (DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
                }

                // COLORREF 格式為 0x00BBGGRR，對應 #1a1b26
                int captionColor = 0x00261B1A;
                DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));
            }
            catch
            {
                // 舊版 Windows 或不支援的環境忽略即可
            }
        }
    }
}
