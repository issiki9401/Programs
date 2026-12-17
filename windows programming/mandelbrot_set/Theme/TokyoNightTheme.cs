using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace mandelbrot_set.Theme
{
    /// <summary>
    /// Tokyo Night 調色盤、字體與 Linear / Shadcn 幾何極簡繪圖工具。
    /// </summary>
    internal static class TokyoNightTheme
    {
        // 背景與表面層級（Tokyo Night Dark）
        public static readonly Color CanvasBg = Color.FromArgb(26, 27, 38);         // #1a1b26
        public static readonly Color Surface = Color.FromArgb(22, 22, 30);          // #16161e
        public static readonly Color SurfaceElevated = Color.FromArgb(31, 35, 53);  // #1f2335
        public static readonly Color SurfaceHover = Color.FromArgb(41, 46, 66);     // #292e42

        // 1px 極細邊框層級
        public static readonly Color Border = Color.FromArgb(41, 46, 66);           // #292e42
        public static readonly Color BorderSubtle = Color.FromArgb(52, 59, 88);     // #343b58

        // 文字層級
        public static readonly Color TextPrimary = Color.FromArgb(192, 202, 245);   // #c0caf5
        public static readonly Color TextSecondary = Color.FromArgb(169, 177, 214); // #a9b1d6
        public static readonly Color TextMuted = Color.FromArgb(86, 95, 137);       // #565f89

        // 強調色與語意色
        public static readonly Color AccentBlue = Color.FromArgb(122, 162, 247);      // #7aa2f7
        public static readonly Color AccentBlueHover = Color.FromArgb(147, 180, 252); // #93b4fc
        public static readonly Color AccentBluePressed = Color.FromArgb(95, 135, 224);// #5f87e0
        public static readonly Color AccentPurple = Color.FromArgb(187, 154, 247);    // #bb9af7
        public static readonly Color AccentCyan = Color.FromArgb(125, 207, 255);      // #7dcfff
        public static readonly Color SuccessGreen = Color.FromArgb(158, 206, 106);    // #9ece6a
        public static readonly Color DangerRed = Color.FromArgb(247, 118, 142);       // #f7768e
        public static readonly Color WarningAmber = Color.FromArgb(224, 175, 104);    // #e0af68

        // 字體定義（搭配系統安全回退字體）
        public static readonly Font TitleFont = CreateSafeFont("Segoe UI", 12.5f, FontStyle.Bold);
        public static readonly Font SectionFont = CreateSafeFont("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font UiFont = CreateSafeFont("Segoe UI", 9.5f, FontStyle.Regular);
        public static readonly Font UiFontBold = CreateSafeFont("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font UiFontSmall = CreateSafeFont("Segoe UI", 8.25f, FontStyle.Regular);
        public static readonly Font MonoFont = CreateSafeFont("Consolas", 9.5f, FontStyle.Regular);
        public static readonly Font MonoFontLarge = CreateSafeFont("Consolas", 16f, FontStyle.Bold);
        public static readonly Font MonoFontHero = CreateSafeFont("Consolas", 20f, FontStyle.Bold);
        public static readonly Font MonoFontSmall = CreateSafeFont("Consolas", 8.5f, FontStyle.Regular);

        /// <summary>
        /// 依控制項目前 DPI 將邏輯像素換算為實際像素。
        /// </summary>
        public static int Scale(Control control, int logicalPx)
        {
            float factor = control.DeviceDpi > 0 ? control.DeviceDpi / 96f : 1f;
            return Math.Max(1, (int)Math.Round(logicalPx * factor));
        }

        /// <summary>
        /// 依控制項目前 DPI 將邏輯浮點尺寸換算為實際浮點尺寸。
        /// </summary>
        public static float ScaleF(Control control, float logicalPx)
        {
            float factor = control.DeviceDpi > 0 ? control.DeviceDpi / 96f : 1f;
            return logicalPx * factor;
        }

        private static Font CreateSafeFont(string familyName, float emSize, FontStyle style)
        {
            try
            {
                return new Font(familyName, emSize, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font(SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericSansSerif, emSize, style, GraphicsUnit.Point);
            }
        }

        /// <summary>
        /// 建立圓角矩形路徑，安全處理過小矩形與零半徑邊界條件。
        /// </summary>
        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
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

        /// <summary>
        /// 線性插值兩組 RGBA 顏色。
        /// </summary>
        public static Color LerpColor(Color from, Color to, float t)
        {
            float k = Math.Clamp(t, 0f, 1f);
            int a = (int)Math.Round(from.A + (to.A - from.A) * k);
            int r = (int)Math.Round(from.R + (to.R - from.R) * k);
            int g = (int)Math.Round(from.G + (to.G - from.G) * k);
            int b = (int)Math.Round(from.B + (to.B - from.B) * k);
            return Color.FromArgb(
                Math.Clamp(a, 0, 255),
                Math.Clamp(r, 0, 255),
                Math.Clamp(g, 0, 255),
                Math.Clamp(b, 0, 255));
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Math.Clamp(t, 0f, 1f);
        }

        public static float EaseOutCubic(float t)
        {
            float x = Math.Clamp(t, 0f, 1f);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        public static float EaseOutExpo(float t)
        {
            float x = Math.Clamp(t, 0f, 1f);
            return x >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * x);
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>
        /// 啟用 Windows 10/11 原生深色視窗標題列與 Tokyo Night 邊框配色。
        /// </summary>
        public static void ApplyDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            try
            {
                int useImmersiveDarkMode = 1;
                const int DwmwaUseImmersiveDarkMode = 20;
                const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
                const int DwmwaBorderColor = 34;
                const int DwmwaCaptionColor = 35;
                const int DwmwaTextColor = 36;

                if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useImmersiveDarkMode, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref useImmersiveDarkMode, sizeof(int));
                }

                // Windows 11 標題列與邊框配色（COLORREF: 0x00BBGGRR）
                int borderColor = 0x00422E29;  // #292e42
                int captionColor = 0x001E1616; // #16161e
                int textColor = 0x00F5CAC0;    // #c0caf5

                DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref borderColor, sizeof(int));
                DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColor, sizeof(int));
                DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textColor, sizeof(int));
            }
            catch
            {
                // 舊版 Windows 若不支援 DWM 屬性則略過，不影響程式執行
            }
        }
    }
}
