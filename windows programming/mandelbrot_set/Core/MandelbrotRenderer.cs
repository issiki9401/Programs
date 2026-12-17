using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace mandelbrot_set.Core
{
    /// <summary>
    /// 曼德博集合著色模式。
    /// </summary>
    internal enum FractalPalette
    {
        TokyoNight,
        Classic,
        WhiteCore
    }

    /// <summary>
    /// 單一複數座標點的疊代檢測結果。
    /// </summary>
    internal readonly record struct MandelbrotPointResult(
        double Real,
        double Imaginary,
        int Iterations,
        int MaxIterations,
        bool IsConvergent);

    /// <summary>
    /// 複數平面視口範圍（採視窗Y軸向下為正之反轉虛數軸）。
    /// </summary>
    internal readonly record struct ComplexViewport(
        double XMin,
        double XMax,
        double YMin,
        double YMax)
    {
        // 簡報定義的曼德博精華區域基準寬度（-2.5 到 1.0）
        private const double BaseSpanX = 3.5;
        private const double BaseCenterX = -0.75;
        private const double BaseCenterY = 0.0;
        private const double BaseMinSpanX = 3.5;
        private const double BaseMinSpanY = 2.0;

        /// <summary>
        /// 依畫布長寬比建立預設視口，完整涵蓋 [-2.5, 1.0] × [-1.0, 1.0] 且不變形。
        /// </summary>
        public static ComplexViewport CreateDefault(int width, int height)
        {
            int safeW = Math.Max(1, width);
            int safeH = Math.Max(1, height);
            double aspect = (double)safeW / safeH;

            double spanX = BaseMinSpanX;
            double spanY = spanX / aspect;
            if (spanY < BaseMinSpanY)
            {
                spanY = BaseMinSpanY;
                spanX = spanY * aspect;
            }

            return new ComplexViewport(
                BaseCenterX - spanX * 0.5,
                BaseCenterX + spanX * 0.5,
                BaseCenterY - spanY * 0.5,
                BaseCenterY + spanY * 0.5);
        }

        /// <summary>
        /// 將畫布像素座標轉換為複數 c = x0 + y0 * i。
        /// </summary>
        public void ScreenToComplex(int px, int py, int width, int height, out double x0, out double y0)
        {
            int denomX = Math.Max(1, width - 1);
            int denomY = Math.Max(1, height - 1);
            x0 = XMin + (XMax - XMin) * px / denomX;
            y0 = YMin + (YMax - YMin) * py / denomY;
        }

        /// <summary>
        /// 依框選矩形與畫布比例計算不變形的新視口範圍。
        /// </summary>
        public ComplexViewport ZoomToRect(Rectangle rect, int screenW, int screenH)
        {
            if (rect.Width < 5 || rect.Height < 5 || screenW <= 1 || screenH <= 1)
            {
                return this;
            }

            double targetAspect = (double)screenW / screenH;
            double rectAspect = (double)rect.Width / rect.Height;

            int cx = rect.Left + rect.Width / 2;
            int cy = rect.Top + rect.Height / 2;

            int newW = rect.Width;
            int newH = rect.Height;

            if (rectAspect > targetAspect)
            {
                newH = Math.Max(1, (int)Math.Round(newW / targetAspect));
            }
            else
            {
                newW = Math.Max(1, (int)Math.Round(newH * targetAspect));
            }

            double left = cx - newW * 0.5;
            double top = cy - newH * 0.5;
            double right = left + newW;
            double bottom = top + newH;

            double dx = XMax - XMin;
            double dy = YMax - YMin;

            double newXMin = XMin + dx * left / (screenW - 1);
            double newXMax = XMin + dx * right / (screenW - 1);
            double newYMin = YMin + dy * top / (screenH - 1);
            double newYMax = YMin + dy * bottom / (screenH - 1);

            return new ComplexViewport(newXMin, newXMax, newYMin, newYMax);
        }

        /// <summary>
        /// 計算相對於初始寬度的縮放倍率。
        /// </summary>
        public double GetZoomFactor()
        {
            double span = XMax - XMin;
            return span > 0 ? BaseSpanX / span : 1.0;
        }
    }

    /// <summary>
    /// 曼德博集合核心數學運算與非同步點陣圖渲染器。
    /// </summary>
    internal static class MandelbrotRenderer
    {
        private static readonly (byte R, byte G, byte B)[] TokyoStops =
        {
            (20, 22, 36),    // #141624 深夜底色
            (36, 40, 59),    // #24283b
            (61, 89, 161),   // #3d59a1
            (122, 162, 247), // #7aa2f7 東京藍
            (125, 207, 255), // #7dcfff 青藍
            (187, 154, 247), // #bb9af7 紫羅蘭
            (247, 118, 142), // #f7768e 玫瑰紅
            (224, 175, 104), // #e0af68 琥珀金
            (20, 22, 36)     // #141624 循環銜接
        };

        private static readonly (byte R, byte G, byte B)[] WhiteCoreStops =
        {
            (48, 28, 74),
            (130, 50, 145),
            (225, 82, 118),
            (248, 156, 78),
            (245, 232, 128),
            (138, 222, 208),
            (108, 126, 240),
            (48, 28, 74)
        };

        /// <summary>
        /// 評估單一點 c = x0 + y0i 的逃逸疊代次數與收斂狀態。
        /// </summary>
        public static MandelbrotPointResult EvaluatePoint(double x0, double y0, int maxIterations)
        {
            int safeMax = Math.Max(1, maxIterations);
            double x = 0.0;
            double y = 0.0;
            int iter = 0;

            while (x * x + y * y <= 4.0 && iter < safeMax)
            {
                double xt = x * x - y * y + x0;
                y = 2.0 * x * y + y0;
                x = xt;
                iter++;
            }

            bool isConvergent = iter == safeMax;
            return new MandelbrotPointResult(x0, y0, iter, safeMax, isConvergent);
        }

        /// <summary>
        /// 以 Parallel.For + LockBits 非同步渲染曼德博集合影像。
        /// </summary>
        public static Task<Bitmap?> RenderBitmapAsync(
            int width,
            int height,
            ComplexViewport viewport,
            int maxIterations,
            FractalPalette palette,
            CancellationToken ct)
        {
            if (width <= 0 || height <= 0)
            {
                return Task.FromResult<Bitmap?>(null);
            }

            int safeMax = Math.Max(1, maxIterations);

            return Task.Run(() =>
            {
                if (ct.IsCancellationRequested)
                {
                    return null;
                }

                byte[] pixels = new byte[width * height * 4];
                double denomX = Math.Max(1, width - 1);
                double denomY = Math.Max(1, height - 1);
                double spanX = viewport.XMax - viewport.XMin;
                double spanY = viewport.YMax - viewport.YMin;
                double log2 = Math.Log(2.0);

                var options = new ParallelOptions
                {
                    CancellationToken = ct
                };

                try
                {
                    Parallel.For(0, height, options, py =>
                    {
                        double y0 = viewport.YMin + spanY * py / denomY;
                        int rowOffset = py * width * 4;

                        for (int px = 0; px < width; px++)
                        {
                            if ((px & 63) == 0 && ct.IsCancellationRequested)
                            {
                                return;
                            }

                            double x0 = viewport.XMin + spanX * px / denomX;
                            double x = 0.0;
                            double y = 0.0;
                            int iter = 0;
                            double x2 = 0.0;
                            double y2 = 0.0;

                            while (x2 + y2 <= 4.0 && iter < safeMax)
                            {
                                y = 2.0 * x * y + y0;
                                x = x2 - y2 + x0;
                                x2 = x * x;
                                y2 = y * y;
                                iter++;
                            }

                            byte r, g, b;
                            if (iter == safeMax)
                            {
                                switch (palette)
                                {
                                    case FractalPalette.Classic:
                                        r = 0; g = 0; b = 0;
                                        break;
                                    case FractalPalette.WhiteCore:
                                        r = 255; g = 255; b = 255;
                                        break;
                                    default:
                                        r = 15; g = 16; b = 24; // #0f1018
                                        break;
                                }
                            }
                            else
                            {
                                switch (palette)
                                {
                                    case FractalPalette.Classic:
                                        int c = (int)(255.0 * iter / safeMax);
                                        r = (byte)(c % 256);
                                        g = (byte)((c * 5) % 256);
                                        b = (byte)((c * 13) % 256);
                                        break;

                                    case FractalPalette.WhiteCore:
                                    {
                                        double magSq = Math.Max(4.000001, x2 + y2);
                                        double smooth = iter + 1.0 - Math.Log(Math.Log(Math.Sqrt(magSq))) / log2;
                                        double t = Math.Abs(smooth * 0.045) % 1.0;
                                        (r, g, b) = SamplePalette(WhiteCoreStops, t);
                                        break;
                                    }

                                    default:
                                    {
                                        double magSq = Math.Max(4.000001, x2 + y2);
                                        double smooth = iter + 1.0 - Math.Log(Math.Log(Math.Sqrt(magSq))) / log2;
                                        double t = Math.Abs(smooth * 0.032) % 1.0;
                                        (r, g, b) = SamplePalette(TokyoStops, t);
                                        break;
                                    }
                                }
                            }

                            int idx = rowOffset + px * 4;
                            pixels[idx] = b;
                            pixels[idx + 1] = g;
                            pixels[idx + 2] = r;
                            pixels[idx + 3] = 255;
                        }
                    });
                }
                catch (OperationCanceledException)
                {
                    return null;
                }

                if (ct.IsCancellationRequested)
                {
                    return null;
                }

                var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                BitmapData? bmpData = null;
                try
                {
                    var rect = new Rectangle(0, 0, width, height);
                    bmpData = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

                    int stride = bmpData.Stride;
                    int rowBytes = width * 4;
                    if (stride == rowBytes)
                    {
                        Marshal.Copy(pixels, 0, bmpData.Scan0, pixels.Length);
                    }
                    else
                    {
                        for (int py = 0; py < height; py++)
                        {
                            IntPtr destPtr = IntPtr.Add(bmpData.Scan0, py * stride);
                            Marshal.Copy(pixels, py * rowBytes, destPtr, rowBytes);
                        }
                    }

                    bmp.UnlockBits(bmpData);
                    bmpData = null;

                    if (ct.IsCancellationRequested)
                    {
                        bmp.Dispose();
                        return null;
                    }

                    return bmp;
                }
                catch
                {
                    if (bmpData != null)
                    {
                        try { bmp.UnlockBits(bmpData); } catch { }
                    }
                    bmp.Dispose();
                    throw;
                }
            }, ct);
        }

        private static (byte R, byte G, byte B) SamplePalette((byte R, byte G, byte B)[] stops, double t)
        {
            double scaled = Math.Clamp(t, 0.0, 1.0) * (stops.Length - 1);
            int i0 = (int)Math.Floor(scaled);
            int i1 = Math.Min(stops.Length - 1, i0 + 1);
            double frac = scaled - i0;

            var c0 = stops[i0];
            var c1 = stops[i1];

            byte r = (byte)Math.Clamp((int)Math.Round(c0.R + (c1.R - c0.R) * frac), 0, 255);
            byte g = (byte)Math.Clamp((int)Math.Round(c0.G + (c1.G - c0.G) * frac), 0, 255);
            byte b = (byte)Math.Clamp((int)Math.Round(c0.B + (c1.B - c0.B) * frac), 0, 255);
            return (r, g, b);
        }
    }
}
