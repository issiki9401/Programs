using System.Drawing.Imaging;
using SkiaSharp;

namespace triangle_tree.Glass
{
    /// <summary>
    /// 基於 SkiaSharp SIMD 原生高斯濾鏡的高效能毛玻璃模糊引擎：
    /// 透過 LockBits 零拷貝與約 1/4.5 降採樣同時完成縮圖與高斯模糊，兼顧滑順效能與高品質霧面質感。
    /// </summary>
    public static class StackBlur
    {
        /// <summary>
        /// 對指定的 32bpp 點陣圖原地套用 Skia 原生高斯模糊。
        /// </summary>
        public static void Apply(Bitmap bitmap, int radius)
        {
            if (bitmap == null || bitmap.Width <= 1 || bitmap.Height <= 1) return;

            int w = bitmap.Width;
            int h = bitmap.Height;
            float sigma = Math.Max(1.0f, Math.Clamp(radius, 1, 64) * 0.65f);

            PixelFormat lockFmt = bitmap.PixelFormat == PixelFormat.Format32bppPArgb
                ? PixelFormat.Format32bppPArgb
                : PixelFormat.Format32bppArgb;
            SKAlphaType alphaType = lockFmt == PixelFormat.Format32bppPArgb
                ? SKAlphaType.Premul
                : SKAlphaType.Unpremul;

            var rect = new Rectangle(0, 0, w, h);
            BitmapData data = bitmap.LockBits(rect, ImageLockMode.ReadWrite, lockFmt);
            try
            {
                var info = new SKImageInfo(w, h, SKColorType.Bgra8888, alphaType);
                using SKSurface? surface = SKSurface.Create(info, data.Scan0, data.Stride);
                if (surface == null) return;

                using SKImage snapshot = surface.Snapshot();
                using var blurFilter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp);
                using var paint = new SKPaint { ImageFilter = blurFilter };

                surface.Canvas.Clear(SKColors.Transparent);
                surface.Canvas.DrawImage(snapshot, 0f, 0f, new SKSamplingOptions(SKFilterMode.Linear), paint);
                surface.Canvas.Flush();
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        /// <summary>
        /// 重用目標 Bitmap，以 SkiaSharp 單一步驟完成來源局部區域的降採樣與原生高斯模糊。
        /// </summary>
        public static void UpdateBlurredRegion(
            Bitmap? source,
            Rectangle regionInSource,
            ref Bitmap? reusableTarget,
            int blurRadius = 6,
            float downscale = 0.22f)
        {
            if (source == null || regionInSource.Width <= 0 || regionInSource.Height <= 0)
            {
                reusableTarget?.Dispose();
                reusableTarget = null;
                return;
            }

            float scale = Math.Clamp(downscale, 0.125f, 1.0f);
            int targetW = Math.Max(8, (int)MathF.Round(regionInSource.Width * scale));
            int targetH = Math.Max(8, (int)MathF.Round(regionInSource.Height * scale));

            if (reusableTarget == null ||
                reusableTarget.Width != targetW ||
                reusableTarget.Height != targetH ||
                reusableTarget.PixelFormat != PixelFormat.Format32bppPArgb)
            {
                reusableTarget?.Dispose();
                reusableTarget = new Bitmap(targetW, targetH, PixelFormat.Format32bppPArgb);
            }

            var srcBounds = new Rectangle(0, 0, source.Width, source.Height);
            var intersect = Rectangle.Intersect(srcBounds, regionInSource);
            if (intersect.Width <= 0 || intersect.Height <= 0)
            {
                return;
            }

            PixelFormat srcLockFmt = source.PixelFormat == PixelFormat.Format32bppPArgb
                ? PixelFormat.Format32bppPArgb
                : PixelFormat.Format32bppArgb;
            SKAlphaType srcAlphaType = srcLockFmt == PixelFormat.Format32bppPArgb
                ? SKAlphaType.Premul
                : SKAlphaType.Unpremul;

            // 讀取交集邊緣像素作為外框基底色，防止面板滑出視窗邊界時出現黑邊
            Color edge = source.GetPixel(intersect.X, intersect.Y);
            var skEdge = new SKColor(edge.R, edge.G, edge.B, 255);

            var targetRect = new Rectangle(0, 0, targetW, targetH);
            BitmapData srcData = source.LockBits(srcBounds, ImageLockMode.ReadOnly, srcLockFmt);
            BitmapData dstData = reusableTarget.LockBits(targetRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var srcInfo = new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, srcAlphaType);
                var dstInfo = new SKImageInfo(targetW, targetH, SKColorType.Bgra8888, SKAlphaType.Premul);

                using SKImage? srcImg = SKImage.FromPixels(srcInfo, srcData.Scan0, srcData.Stride);
                using SKSurface? dstSurface = SKSurface.Create(dstInfo, dstData.Scan0, dstData.Stride);
                if (srcImg == null || dstSurface == null) return;

                float rx = (intersect.X - regionInSource.X) / (float)regionInSource.Width;
                float ry = (intersect.Y - regionInSource.Y) / (float)regionInSource.Height;
                float rw = intersect.Width / (float)regionInSource.Width;
                float rh = intersect.Height / (float)regionInSource.Height;

                var srcSkRect = new SKRect(intersect.Left, intersect.Top, intersect.Right, intersect.Bottom);
                var dstSkRect = new SKRect(rx * targetW, ry * targetH, (rx + rw) * targetW, (ry + rh) * targetH);

                float sigma = Math.Max(1.5f, Math.Clamp(blurRadius, 1, 64) * 0.65f);
                using var blurFilter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp);
                using var paint = new SKPaint { ImageFilter = blurFilter };

                dstSurface.Canvas.Clear(skEdge);
                dstSurface.Canvas.DrawImage(srcImg, srcSkRect, dstSkRect, new SKSamplingOptions(SKFilterMode.Linear), paint);
                dstSurface.Canvas.Flush();
            }
            finally
            {
                reusableTarget.UnlockBits(dstData);
                source.UnlockBits(srcData);
            }
        }

        /// <summary>
        /// 從來源畫布截取重疊區域並縮小執行 Skia 高斯模糊，回傳新建的模糊 Bitmap。
        /// </summary>
        public static Bitmap? CreateBlurredRegion(
            Bitmap? source,
            Rectangle regionInSource,
            int blurRadius = 6,
            float downscale = 0.22f)
        {
            Bitmap? result = null;
            UpdateBlurredRegion(source, regionInSource, ref result, blurRadius, downscale);
            return result;
        }
    }
}
