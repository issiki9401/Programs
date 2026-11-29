using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace triangle_tree
{
    /// <summary>
    /// 介面主題模式。
    /// </summary>
    public enum ThemeMode
    {
        Dark,
        Light
    }

    /// <summary>
    /// Shadcn UI / Linear 極簡 Zinc 色系主題定義，結合 Linear Indigo 強調色與 Glassmorphism 毛玻璃層次。
    /// </summary>
    public sealed class AppTheme
    {
        public ThemeMode Mode { get; init; }
        public Color WindowBg { get; init; }
        public Color SidebarBg { get; init; }
        public Color CardBg { get; init; }
        public Color CardBorder { get; init; }
        public Color SurfaceHover { get; init; }
        public Color CanvasBgTop { get; init; }
        public Color CanvasBgBottom { get; init; }

        // 毛玻璃遮罩與高光邊框
        public Color GlassTint { get; init; }
        public Color GlassBorder { get; init; }
        public Color GlassHighlight { get; init; }
        public Color GlassCardBg { get; init; }
        public Color GlassCardBorder { get; init; }

        // 數值徽章與極細捲軸
        public Color BadgeBg { get; init; }
        public Color BadgeBorder { get; init; }
        public Color ScrollbarThumb { get; init; }
        public Color ScrollbarThumbHover { get; init; }

        public Color TextPrimary { get; init; }
        public Color TextSecondary { get; init; }
        public Color TextMuted { get; init; }
        public Color Accent { get; init; }
        public Color AccentHover { get; init; }
        public Color AccentSoft { get; init; }
        public Color AccentSoftStrong { get; init; }
        public Color SliderTrack { get; init; }
        public Color ToggleOff { get; init; }
        public Color ButtonBg { get; init; }
        public Color ButtonHover { get; init; }
        public Color ToastBg { get; init; }
        public Color OverlayBg { get; init; }
        public Color TooltipBg { get; init; }
        public Color TooltipText { get; init; }
        public Color ShadowColor { get; init; }
        public Color OutlineColor { get; init; }

        /// <summary>
        /// Shadcn / Linear 深色 Zinc 主題（低對比中性灰底＋Linear Indigo 強調色＋半透明毛玻璃）。
        /// </summary>
        public static AppTheme Dark { get; } = new()
        {
            Mode = ThemeMode.Dark,
            WindowBg = Color.FromArgb(9, 9, 11),                // Zinc-950
            SidebarBg = Color.FromArgb(24, 24, 27),             // Zinc-900
            CardBg = Color.FromArgb(39, 39, 42),                // Zinc-800
            CardBorder = Color.FromArgb(63, 63, 70),            // Zinc-700
            SurfaceHover = Color.FromArgb(52, 52, 58),
            CanvasBgTop = Color.FromArgb(9, 9, 11),
            CanvasBgBottom = Color.FromArgb(20, 20, 24),

            GlassTint = Color.FromArgb(165, 24, 24, 27),        // 半透明深色遮罩
            GlassBorder = Color.FromArgb(45, 255, 255, 255),    // 1px 微亮高光邊框
            GlassHighlight = Color.FromArgb(18, 255, 255, 255),
            GlassCardBg = Color.FromArgb(118, 39, 39, 42),      // 卡片半透明 Zinc-800
            GlassCardBorder = Color.FromArgb(28, 255, 255, 255),

            BadgeBg = Color.FromArgb(215, 24, 24, 27),
            BadgeBorder = Color.FromArgb(42, 255, 255, 255),
            ScrollbarThumb = Color.FromArgb(115, 113, 113, 122),
            ScrollbarThumbHover = Color.FromArgb(185, 161, 161, 170),

            TextPrimary = Color.FromArgb(250, 250, 250),        // Zinc-50
            TextSecondary = Color.FromArgb(161, 161, 170),      // Zinc-400
            TextMuted = Color.FromArgb(113, 113, 122),          // Zinc-500
            Accent = Color.FromArgb(99, 102, 241),              // Linear Indigo-500 (#6366F1)
            AccentHover = Color.FromArgb(129, 140, 248),        // Indigo-400 (#818CF8)
            AccentSoft = Color.FromArgb(42, 99, 102, 241),
            AccentSoftStrong = Color.FromArgb(72, 99, 102, 241),
            SliderTrack = Color.FromArgb(63, 63, 70),           // Zinc-700
            ToggleOff = Color.FromArgb(63, 63, 70),             // Zinc-700
            ButtonBg = Color.FromArgb(150, 39, 39, 42),
            ButtonHover = Color.FromArgb(195, 63, 63, 70),
            ToastBg = Color.FromArgb(180, 24, 24, 27),
            OverlayBg = Color.FromArgb(165, 24, 24, 27),
            TooltipBg = Color.FromArgb(244, 244, 245),
            TooltipText = Color.FromArgb(24, 24, 27),
            ShadowColor = Color.FromArgb(85, 0, 0, 0),
            OutlineColor = Color.FromArgb(185, 9, 9, 11)
        };

        /// <summary>
        /// Shadcn / Linear 淺色 Zinc 主題（乾淨中性淺灰底＋Indigo-600 強調色＋磨砂玻璃）。
        /// </summary>
        public static AppTheme Light { get; } = new()
        {
            Mode = ThemeMode.Light,
            WindowBg = Color.FromArgb(244, 244, 245),           // Zinc-100
            SidebarBg = Color.FromArgb(250, 250, 250),          // Zinc-50
            CardBg = Color.FromArgb(255, 255, 255),
            CardBorder = Color.FromArgb(228, 228, 231),         // Zinc-200
            SurfaceHover = Color.FromArgb(244, 244, 245),
            CanvasBgTop = Color.FromArgb(250, 250, 250),
            CanvasBgBottom = Color.FromArgb(228, 228, 233),

            GlassTint = Color.FromArgb(175, 250, 250, 250),
            GlassBorder = Color.FromArgb(150, 228, 228, 231),
            GlassHighlight = Color.FromArgb(90, 255, 255, 255),
            GlassCardBg = Color.FromArgb(155, 255, 255, 255),
            GlassCardBorder = Color.FromArgb(145, 228, 228, 231),

            BadgeBg = Color.FromArgb(225, 244, 244, 245),
            BadgeBorder = Color.FromArgb(180, 212, 212, 216),
            ScrollbarThumb = Color.FromArgb(115, 113, 113, 122),
            ScrollbarThumbHover = Color.FromArgb(175, 82, 82, 91),

            TextPrimary = Color.FromArgb(24, 24, 27),           // Zinc-900
            TextSecondary = Color.FromArgb(82, 82, 91),         // Zinc-600
            TextMuted = Color.FromArgb(113, 113, 122),          // Zinc-500
            Accent = Color.FromArgb(79, 70, 229),               // Indigo-600 (#4F46E5)
            AccentHover = Color.FromArgb(99, 102, 241),         // Indigo-500 (#6366F1)
            AccentSoft = Color.FromArgb(30, 79, 70, 229),
            AccentSoftStrong = Color.FromArgb(56, 79, 70, 229),
            SliderTrack = Color.FromArgb(212, 212, 216),        // Zinc-300
            ToggleOff = Color.FromArgb(212, 212, 216),
            ButtonBg = Color.FromArgb(185, 244, 244, 245),
            ButtonHover = Color.FromArgb(220, 228, 228, 231),
            ToastBg = Color.FromArgb(190, 255, 255, 255),
            OverlayBg = Color.FromArgb(175, 250, 250, 250),
            TooltipBg = Color.FromArgb(24, 24, 27),
            TooltipText = Color.FromArgb(250, 250, 250),
            ShadowColor = Color.FromArgb(32, 0, 0, 0),
            OutlineColor = Color.FromArgb(190, 24, 24, 27)
        };

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>
        /// 嘗試套用 Windows 10/11 原生視窗標題列深淺色樣式。
        /// </summary>
        public static void ApplyTitleBarTheme(IntPtr handle, bool isDark)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                int useImmersiveDarkMode = isDark ? 1 : 0;
                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20
                _ = DwmSetWindowAttribute(handle, 20, ref useImmersiveDarkMode, sizeof(int));
            }
            catch
            {
                // 舊版 Windows 或不支援 DWM 屬性時靜默略過
            }
        }
    }

    /// <summary>
    /// GDI+ 繪圖、DPI 像素字型全域快取與共用 StringFormat 輔助工具。
    /// </summary>
    public static class GraphicsExtensions
    {
        private static readonly Dictionary<(string Family, int ScaledPxTenths, FontStyle Style), Font> FontCache = new();

        public static StringFormat SfCenter { get; } = new()
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        public static StringFormat SfLeftCenter { get; } = new()
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center
        };

        public static StringFormat SfTopCenter { get; } = new()
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Near
        };

        /// <summary>
        /// 取得控制項對應的 DPI 縮放倍率（以 96 DPI 為基準）。
        /// </summary>
        public static float GetDpiScale(Control control)
        {
            if (control.IsDisposed) return 1f;
            return Math.Clamp(control.DeviceDpi / 96f, 1f, 2f);
        }

        /// <summary>
        /// 取得快取的像素字型（切勿對回傳的快取 Font 呼叫 Dispose 或包在 using 中）。
        /// </summary>
        public static Font GetCachedPixelFont(string family, float basePx, float dpiScale, FontStyle style = FontStyle.Regular)
        {
            float px = Math.Max(8f, basePx * dpiScale);
            int keyPx = (int)MathF.Round(px * 10f);
            var key = (family, keyPx, style);

            lock (FontCache)
            {
                if (FontCache.TryGetValue(key, out Font? cached))
                {
                    return cached;
                }

                var created = new Font(family, px, style, GraphicsUnit.Pixel);
                FontCache[key] = created;
                return created;
            }
        }

        /// <summary>
        /// 建立以像素為單位的清晰字型，供需要自行管理生命週期之場合使用。
        /// </summary>
        public static Font CreatePixelFont(string family, float basePx, float dpiScale, FontStyle style = FontStyle.Regular)
        {
            return new Font(family, Math.Max(8f, basePx * dpiScale), style, GraphicsUnit.Pixel);
        }

        /// <summary>
        /// 建立圓角矩形路徑，供自訂控制項與毛玻璃面板繪製使用。
        /// </summary>
        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            float r = Math.Clamp(radius, 0f, Math.Min(rect.Width, rect.Height) * 0.5f);
            if (r <= 0.1f)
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
    }
}
