using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 介面內建向量圖示類型，取代在 GDI+ 下容易變成方塊的彩色 Emoji。
    /// </summary>
    public enum VectorIcon
    {
        None,
        TreeLogo,
        Sun,
        Moon,
        CollapseLeft,
        ExpandMenu,
        Play,
        Shuffle,
        Reset,
        Download,
        Locate,
        Close,
        InfoExclamation
    }

    /// <summary>
    /// 純 GDI+ 抗鋸齒幾何向量圖示繪製工具，可隨 DPI 任意縮放且絕不缺字，並支援產生應用程式視窗圖示。
    /// </summary>
    public static class VectorIcons
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        /// <summary>
        /// 產生高解析度畢達哥拉斯樹視窗與工作列圖示（Zinc 深炭圓角底＋Indigo 樹 Logo）。
        /// </summary>
        public static Icon CreateAppIcon()
        {
            const int size = 64;
            using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                var bgRect = new RectangleF(3f, 3f, size - 6f, size - 6f);
                using var bgPath = GraphicsExtensions.CreateRoundedRectPath(bgRect, 15f);
                using var bgBrush = new SolidBrush(Color.FromArgb(24, 24, 27));
                using var borderPen = new Pen(Color.FromArgb(150, 99, 102, 241), 1.8f);

                g.FillPath(bgBrush, bgPath);
                g.DrawPath(borderPen, bgPath);

                var logoRect = new RectangleF(11f, 11f, size - 22f, size - 22f);
                Draw(g, VectorIcon.TreeLogo, logoRect, Color.FromArgb(129, 140, 248), 3.3f);
            }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using Icon temp = Icon.FromHandle(hIcon);
                return (Icon)temp.Clone();
            }
            finally
            {
                _ = DestroyIcon(hIcon);
            }
        }

        public static void Draw(
            Graphics g,
            VectorIcon icon,
            RectangleF bounds,
            Color color,
            float strokeWidth = 1.8f,
            float rotationDegrees = 0f)
        {
            if (icon == VectorIcon.None || bounds.Width <= 2f || bounds.Height <= 2f) return;

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float cx = bounds.X + bounds.Width * 0.5f;
            float cy = bounds.Y + bounds.Height * 0.5f;

            if (MathF.Abs(rotationDegrees) > 0.01f)
            {
                g.TranslateTransform(cx, cy);
                g.RotateTransform(rotationDegrees);
                g.TranslateTransform(-cx, -cy);
            }

            float size = MathF.Min(bounds.Width, bounds.Height);
            float r = size * 0.40f;

            using var pen = new Pen(color, strokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            switch (icon)
            {
                case VectorIcon.TreeLogo:
                    DrawTreeLogo(g, pen, brush, cx, cy, size);
                    break;

                case VectorIcon.Sun:
                    g.DrawEllipse(pen, cx - r * 0.46f, cy - r * 0.46f, r * 0.92f, r * 0.92f);
                    for (int i = 0; i < 8; i++)
                    {
                        float ang = i * MathF.PI * 0.25f;
                        float inner = r * 0.72f;
                        float outer = r * 1.02f;
                        g.DrawLine(
                            pen,
                            cx + MathF.Cos(ang) * inner,
                            cy + MathF.Sin(ang) * inner,
                            cx + MathF.Cos(ang) * outer,
                            cy + MathF.Sin(ang) * outer);
                    }
                    break;

                case VectorIcon.Moon:
                    using (var path = new GraphicsPath())
                    {
                        float mr = r * 0.92f;
                        path.AddArc(cx - mr, cy - mr, mr * 2f, mr * 2f, 40f, 250f);
                        path.AddArc(cx - mr * 0.2f, cy - mr * 1.05f, mr * 1.45f, mr * 1.45f, 225f, -150f);
                        path.CloseFigure();
                        g.DrawPath(pen, path);
                    }
                    break;

                case VectorIcon.CollapseLeft:
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx + r * 0.28f, cy - r * 0.65f),
                        new PointF(cx - r * 0.35f, cy),
                        new PointF(cx + r * 0.28f, cy + r * 0.65f)
                    });
                    break;

                case VectorIcon.ExpandMenu:
                    float lineHalf = r * 0.85f;
                    g.DrawLine(pen, cx - lineHalf, cy - r * 0.55f, cx + lineHalf, cy - r * 0.55f);
                    g.DrawLine(pen, cx - lineHalf, cy, cx + lineHalf, cy);
                    g.DrawLine(pen, cx - lineHalf, cy + r * 0.55f, cx + lineHalf, cy + r * 0.55f);
                    break;

                case VectorIcon.Play:
                    PointF[] tri =
                    [
                        new PointF(cx - r * 0.45f, cy - r * 0.68f),
                        new PointF(cx + r * 0.72f, cy),
                        new PointF(cx - r * 0.45f, cy + r * 0.68f)
                    ];
                    g.FillPolygon(brush, tri);
                    break;

                case VectorIcon.Shuffle:
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - r * 0.9f, cy - r * 0.48f),
                        new PointF(cx - r * 0.2f, cy - r * 0.48f),
                        new PointF(cx + r * 0.25f, cy + r * 0.48f),
                        new PointF(cx + r * 0.88f, cy + r * 0.48f)
                    });
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - r * 0.9f, cy + r * 0.48f),
                        new PointF(cx - r * 0.2f, cy + r * 0.48f),
                        new PointF(cx + r * 0.25f, cy - r * 0.48f),
                        new PointF(cx + r * 0.88f, cy - r * 0.48f)
                    });
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx + r * 0.58f, cy - r * 0.76f),
                        new PointF(cx + r * 0.92f, cy - r * 0.48f),
                        new PointF(cx + r * 0.58f, cy - r * 0.20f)
                    });
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx + r * 0.58f, cy + r * 0.20f),
                        new PointF(cx + r * 0.92f, cy + r * 0.48f),
                        new PointF(cx + r * 0.58f, cy + r * 0.76f)
                    });
                    break;

                case VectorIcon.Reset:
                    // 精確幾何對稱的逆時針迴轉箭頭（225° 左上起點順時針掃過 285°）
                    float arcR = r * 0.78f;
                    g.DrawArc(pen, cx - arcR, cy - arcR, arcR * 2f, arcR * 2f, 225f, 285f);
                    const float invSqrt2 = 0.70710678f;
                    float tipX = cx - arcR * invSqrt2;
                    float tipY = cy - arcR * invSqrt2;
                    float arrowLen = r * 0.44f;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(tipX, tipY - arrowLen),
                        new PointF(tipX, tipY),
                        new PointF(tipX + arrowLen, tipY)
                    });
                    break;

                case VectorIcon.Download:
                    g.DrawLine(pen, cx, cy - r * 0.78f, cx, cy + r * 0.32f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - r * 0.46f, cy - r * 0.06f),
                        new PointF(cx, cy + r * 0.38f),
                        new PointF(cx + r * 0.46f, cy - r * 0.06f)
                    });
                    g.DrawLines(pen, new[]
                    {
                        new PointF(cx - r * 0.82f, cy + r * 0.45f),
                        new PointF(cx - r * 0.82f, cy + r * 0.78f),
                        new PointF(cx + r * 0.82f, cy + r * 0.78f),
                        new PointF(cx + r * 0.82f, cy + r * 0.45f)
                    });
                    break;

                case VectorIcon.Locate:
                    float ringR = r * 0.64f;
                    g.DrawEllipse(pen, cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
                    float tickIn = r * 0.62f;
                    float tickOut = r * 1.02f;
                    g.DrawLine(pen, cx, cy - tickOut, cx, cy - tickIn);
                    g.DrawLine(pen, cx, cy + tickIn, cx, cy + tickOut);
                    g.DrawLine(pen, cx - tickOut, cy, cx - tickIn, cy);
                    g.DrawLine(pen, cx + tickIn, cy, cx + tickOut, cy);
                    float centerDot = r * 0.22f;
                    g.FillEllipse(brush, cx - centerDot, cy - centerDot, centerDot * 2f, centerDot * 2f);
                    break;

                case VectorIcon.Close:
                    float arm = r * 0.58f;
                    g.DrawLine(pen, cx - arm, cy - arm, cx + arm, cy + arm);
                    g.DrawLine(pen, cx + arm, cy - arm, cx - arm, cy + arm);
                    break;

                case VectorIcon.InfoExclamation:
                    float infoR = r * 0.88f;
                    g.DrawEllipse(pen, cx - infoR, cy - infoR, infoR * 2f, infoR * 2f);
                    g.DrawLine(pen, cx, cy - r * 0.44f, cx, cy + r * 0.08f);
                    float dotR = MathF.Max(1.05f, strokeWidth * 0.58f);
                    g.FillEllipse(brush, cx - dotR, cy + r * 0.38f - dotR, dotR * 2f, dotR * 2f);
                    break;
            }

            g.Restore(state);
        }

        private static void DrawTreeLogo(Graphics g, Pen pen, SolidBrush brush, float cx, float cy, float size)
        {
            float s = size * 0.26f;
            var trunk = new RectangleF(cx - s * 0.52f, cy + s * 0.35f, s * 1.04f, s * 1.04f);
            using (var trunkPath = GraphicsExtensions.CreateRoundedRectPath(trunk, s * 0.2f))
            {
                g.FillPath(brush, trunkPath);
            }

            g.DrawLine(pen, cx - s * 0.15f, cy + s * 0.28f, cx - s * 0.95f, cy - s * 0.42f);
            g.DrawLine(pen, cx + s * 0.15f, cy + s * 0.28f, cx + s * 0.95f, cy - s * 0.42f);
            g.DrawLine(pen, cx, cy + s * 0.25f, cx, cy - s * 0.95f);

            float dotR = s * 0.38f;
            g.FillEllipse(brush, cx - s * 1.05f - dotR, cy - s * 0.52f - dotR, dotR * 2f, dotR * 2f);
            g.FillEllipse(brush, cx + s * 1.05f - dotR, cy - s * 0.52f - dotR, dotR * 2f, dotR * 2f);
            g.FillEllipse(brush, cx - dotR * 1.15f, cy - s * 1.08f - dotR * 1.15f, dotR * 2.3f, dotR * 2.3f);
        }
    }
}
