using System.Drawing.Imaging;
using SkiaSharp;
using triangle_tree.Animation;

namespace triangle_tree
{
    /// <summary>
    /// 畢達哥拉斯樹繪製參數設定。
    /// </summary>
    public sealed class TreeRenderSettings
    {
        public int Depth { get; set; } = 10;
        public float BaseSize { get; set; } = 110f;
        public float ThetaDegrees { get; set; } = 45f;

        public Color TrunkColor { get; set; } = Color.FromArgb(148, 42, 42);
        public Color LeafColor { get; set; } = Color.FromArgb(52, 138, 72);
        public Color BgTopColor { get; set; } = Color.FromArgb(24, 23, 21);
        public Color BgBottomColor { get; set; } = Color.FromArgb(37, 36, 32);
        public Color OutlineColor { get; set; } = Color.FromArgb(175, 22, 20, 18);

        public bool IsRainbow { get; set; }
        public bool ShowOutline { get; set; } = true;
        public bool ShowTriangles { get; set; } = true;
        public bool EnableTileGradient { get; set; } = true;
        public float Opacity { get; set; } = 1.0f;

        /// <summary>
        /// 生長進度（0 到 Depth）；完全顯示時應大於或等於 Depth。
        /// </summary>
        public float GrowProgress { get; set; } = 10f;

        public bool WindEnabled { get; set; }
        public float WindTime { get; set; }
        public float WindStrength { get; set; } = 5.5f;
    }

    /// <summary>
    /// 基於 SkiaSharp SIMD 2D 引擎的畢達哥拉斯樹渲染器：
    /// 不依賴 OpenGL（對 Intel 內顯 100% 相容），透過按深度批次合併 SKPath 與零拷貝 LockBits 實現極速渲染與 60 FPS 平移合成。
    /// </summary>
    public sealed class PythagorasRenderer : IDisposable
    {
        private const int MaxSupportedDepth = 14;

        private struct GradQuad
        {
            public PointF P0;
            public PointF P1;
            public PointF P2;
            public PointF P3;
        }

        private struct DepthStyle
        {
            public SKColor BaseColor;
            public SKColor LightColor;
            public SKColor DarkColor;
            public SKColor TriangleColor;
        }

        private readonly SKPathBuilder[] _fillPaths = new SKPathBuilder[MaxSupportedDepth];
        private readonly SKPathBuilder[] _fastFillPaths = new SKPathBuilder[MaxSupportedDepth];
        private readonly SKPathBuilder[] _triPaths = new SKPathBuilder[MaxSupportedDepth];
        private readonly SKPathBuilder[] _outlinePaths = new SKPathBuilder[MaxSupportedDepth];
        private readonly bool[] _hasFill = new bool[MaxSupportedDepth];
        private readonly bool[] _hasFastFill = new bool[MaxSupportedDepth];
        private readonly bool[] _hasTri = new bool[MaxSupportedDepth];
        private readonly bool[] _hasOutline = new bool[MaxSupportedDepth];
        private readonly List<GradQuad>[] _gradQuads = new List<GradQuad>[MaxSupportedDepth];
        private readonly SKPathBuilder _gradSinglePath = new();
        private bool _disposed;

        public PythagorasRenderer()
        {
            for (int i = 0; i < MaxSupportedDepth; i++)
            {
                _fillPaths[i] = new SKPathBuilder();
                _fastFillPaths[i] = new SKPathBuilder();
                _triPaths[i] = new SKPathBuilder();
                _outlinePaths[i] = new SKPathBuilder();
                _gradQuads[i] = new List<GradQuad>(64);
            }
        }

        /// <summary>
        /// 最近一次繪製實際產生的方塊數量。
        /// </summary>
        public int LastSquareCount { get; private set; }

        /// <summary>
        /// 零拷貝繪製完整背景漸層與畢達哥拉斯樹到指定的 Format32bppPArgb Bitmap。
        /// </summary>
        public void RenderToBitmap(Bitmap targetBitmap, TreeRenderSettings settings, float zoom, PointF panOffset)
        {
            if (targetBitmap == null || targetBitmap.Width <= 0 || targetBitmap.Height <= 0) return;

            var rect = new Rectangle(0, 0, targetBitmap.Width, targetBitmap.Height);
            BitmapData data = targetBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var info = new SKImageInfo(targetBitmap.Width, targetBitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                using SKSurface? surface = SKSurface.Create(info, data.Scan0, data.Stride);
                if (surface == null) return;

                RenderOnCanvas(surface.Canvas, targetBitmap.Size, settings, zoom, panOffset, drawBackground: true);
                surface.Canvas.Flush();
            }
            finally
            {
                targetBitmap.UnlockBits(data);
            }
        }

        /// <summary>
        /// 僅繪製透明底層的畢達哥拉斯樹到快取圖層，供拖曳平移時零幾何重算合成使用。
        /// </summary>
        public void RenderTreeOnlyToBitmap(Bitmap targetBitmap, TreeRenderSettings settings, float zoom, PointF panOffset)
        {
            if (targetBitmap == null || targetBitmap.Width <= 0 || targetBitmap.Height <= 0) return;

            var rect = new Rectangle(0, 0, targetBitmap.Width, targetBitmap.Height);
            BitmapData data = targetBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var info = new SKImageInfo(targetBitmap.Width, targetBitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                using SKSurface? surface = SKSurface.Create(info, data.Scan0, data.Stride);
                if (surface == null) return;

                surface.Canvas.Clear(SKColors.Transparent);
                RenderOnCanvas(surface.Canvas, targetBitmap.Size, settings, zoom, panOffset, drawBackground: false);
                surface.Canvas.Flush();
            }
            finally
            {
                targetBitmap.UnlockBits(data);
            }
        }

        /// <summary>
        /// 高速合成拖曳平移幀：繪製背景漸層並將已渲染好的樹層圖位移貼上（零幾何遞迴，穩跑 60 FPS）。
        /// </summary>
        public void ComposePanFrame(Bitmap targetBitmap, Bitmap treeLayerBitmap, TreeRenderSettings settings, float deltaX, float deltaY)
        {
            if (targetBitmap == null || treeLayerBitmap == null) return;
            if (targetBitmap.Width <= 0 || targetBitmap.Height <= 0) return;

            var targetRect = new Rectangle(0, 0, targetBitmap.Width, targetBitmap.Height);
            var treeRect = new Rectangle(0, 0, treeLayerBitmap.Width, treeLayerBitmap.Height);

            BitmapData targetData = targetBitmap.LockBits(targetRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            BitmapData treeData = treeLayerBitmap.LockBits(treeRect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var targetInfo = new SKImageInfo(targetBitmap.Width, targetBitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                var treeInfo = new SKImageInfo(treeLayerBitmap.Width, treeLayerBitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);

                using SKSurface? surface = SKSurface.Create(targetInfo, targetData.Scan0, targetData.Stride);
                using SKImage? treeImage = SKImage.FromPixels(treeInfo, treeData.Scan0, treeData.Stride);
                if (surface == null || treeImage == null) return;

                DrawSkBackground(surface.Canvas, targetBitmap.Size, settings.BgTopColor, settings.BgBottomColor);
                surface.Canvas.DrawImage(
                    treeImage,
                    MathF.Round(deltaX),
                    MathF.Round(deltaY),
                    new SKSamplingOptions(SKFilterMode.Nearest));
                surface.Canvas.Flush();
            }
            finally
            {
                treeLayerBitmap.UnlockBits(treeData);
                targetBitmap.UnlockBits(targetData);
            }
        }

        /// <summary>
        /// 相容 GDI+ Graphics 介面的繪製方法（供離屏測試或直接繪至 GDI+ 表面時使用）。
        /// </summary>
        public void Render(Graphics g, Size canvasSize, TreeRenderSettings settings, float zoom, PointF panOffset)
        {
            if (canvasSize.Width <= 0 || canvasSize.Height <= 0) return;
            using var bmp = new Bitmap(canvasSize.Width, canvasSize.Height, PixelFormat.Format32bppPArgb);
            RenderToBitmap(bmp, settings, zoom, panOffset);
            g.DrawImageUnscaled(bmp, 0, 0);
        }

        /// <summary>
        /// 使用 SkiaSharp 離屏渲染並匯出高畫質 PNG 圖片至指定路徑。
        /// </summary>
        public void ExportToPng(string filePath, Size size, TreeRenderSettings settings, float zoom, PointF panOffset)
        {
            int w = Math.Max(1, size.Width);
            int h = Math.Max(1, size.Height);
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using SKSurface surface = SKSurface.Create(info);
            RenderOnCanvas(surface.Canvas, new Size(w, h), settings, zoom, panOffset, drawBackground: true);
            surface.Canvas.Flush();

            using SKImage snapshot = surface.Snapshot();
            using SKData encoded = snapshot.Encode(SKEncodedImageFormat.Png, 100);
            using FileStream fs = File.Open(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
            encoded.SaveTo(fs);
        }

        private void RenderOnCanvas(SKCanvas canvas, Size canvasSize, TreeRenderSettings settings, float zoom, PointF panOffset, bool drawBackground)
        {
            if (drawBackground)
            {
                DrawSkBackground(canvas, canvasSize, settings.BgTopColor, settings.BgBottomColor);
            }

            int maxDepth = Math.Clamp(settings.Depth, 1, MaxSupportedDepth);
            float growProgress = Math.Clamp(settings.GrowProgress, 0f, maxDepth);
            if (growProgress <= 0.001f)
            {
                LastSquareCount = 0;
                return;
            }

            for (int i = 0; i < maxDepth; i++)
            {
                _fillPaths[i].Reset();
                _fastFillPaths[i].Reset();
                _triPaths[i].Reset();
                _outlinePaths[i].Reset();
                _hasFill[i] = false;
                _hasFastFill[i] = false;
                _hasTri[i] = false;
                _hasOutline[i] = false;
                _gradQuads[i].Clear();
            }

            int alpha = Math.Clamp((int)MathF.Round(settings.Opacity * 255f), 20, 255);
            DepthStyle[] styles = BuildDepthStyles(maxDepth, settings, alpha);

            float safeZoom = float.IsFinite(zoom) ? Math.Clamp(zoom, 0.25f, 6.0f) : 1.0f;
            float safePanX = float.IsFinite(panOffset.X) ? panOffset.X : 0f;
            float safePanY = float.IsFinite(panOffset.Y) ? panOffset.Y : 0f;

            float scaledSize = Math.Max(4f, settings.BaseSize * safeZoom);
            float centerX = canvasSize.Width * 0.5f + safePanX;
            float baseY = canvasSize.Height * 0.80f + safePanY;

            PointF p0 = new(centerX - scaledSize * 0.5f, baseY);
            PointF p1 = new(centerX + scaledSize * 0.5f, baseY);

            float baseTheta = Math.Clamp(settings.ThetaDegrees, 8f, 82f);
            float baseRad = baseTheta * (MathF.PI / 180f);
            float baseCos = MathF.Cos(baseRad);
            float baseSin = MathF.Sin(baseRad);
            float baseCos2 = baseCos * baseCos;
            float baseCosSin = baseCos * baseSin;

            float safeWindTime = settings.WindEnabled && float.IsFinite(settings.WindTime)
                ? (settings.WindTime % (MathF.PI * 200f))
                : 0f;

            int squareCount = 0;
            CollectNode(
                p0,
                p1,
                depth: 0,
                maxDepth: maxDepth,
                growProgress: growProgress,
                baseThetaDeg: baseTheta,
                baseCos2: baseCos2,
                baseCosSin: baseCosSin,
                safeWindTime: safeWindTime,
                branchPhase: 0f,
                settings: settings,
                canvasSize: canvasSize,
                squareCount: ref squareCount);

            LastSquareCount = squareCount;

            using var fillPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            using var fastFillPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                IsAntialias = false
            };
            using var gradPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            using var triPaint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            using var outlinePaint = settings.ShowOutline
                ? new SKPaint
                {
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 1.0f,
                    IsAntialias = true,
                    Color = new SKColor(
                        settings.OutlineColor.R,
                        settings.OutlineColor.G,
                        settings.OutlineColor.B,
                        (byte)Math.Clamp((int)(settings.OutlineColor.A * settings.Opacity), 25, 255))
                }
                : null;

            // 依深度由樹幹至樹葉逐層批次繪製，兼顧正確遮擋順序與極致批次效能
            for (int d = 0; d < maxDepth; d++)
            {
                DepthStyle style = styles[d];

                List<GradQuad> grads = _gradQuads[d];
                if (grads.Count > 0)
                {
                    SKColor[] gradColors = [style.LightColor, style.DarkColor];
                    for (int i = 0; i < grads.Count; i++)
                    {
                        GradQuad q = grads[i];
                        _gradSinglePath.Reset();
                        _gradSinglePath.MoveTo(q.P0.X, q.P0.Y);
                        _gradSinglePath.LineTo(q.P1.X, q.P1.Y);
                        _gradSinglePath.LineTo(q.P2.X, q.P2.Y);
                        _gradSinglePath.LineTo(q.P3.X, q.P3.Y);
                        _gradSinglePath.Close();

                        using var shader = SKShader.CreateLinearGradient(
                            new SKPoint(q.P3.X, q.P3.Y),
                            new SKPoint(q.P1.X, q.P1.Y),
                            gradColors,
                            SKShaderTileMode.Clamp);
                        gradPaint.Shader = shader;
                        using SKPath gradPath = _gradSinglePath.Detach();
                        canvas.DrawPath(gradPath, gradPaint);
                        gradPaint.Shader = null;
                    }
                }

                if (_hasFill[d])
                {
                    fillPaint.Color = style.BaseColor;
                    using SKPath fillPath = _fillPaths[d].Detach();
                    canvas.DrawPath(fillPath, fillPaint);
                }

                if (_hasFastFill[d])
                {
                    fastFillPaint.Color = style.BaseColor;
                    using SKPath fastPath = _fastFillPaths[d].Detach();
                    canvas.DrawPath(fastPath, fastFillPaint);
                }

                if (settings.ShowTriangles && _hasTri[d])
                {
                    triPaint.Color = style.TriangleColor;
                    using SKPath triPath = _triPaths[d].Detach();
                    canvas.DrawPath(triPath, triPaint);
                }

                if (outlinePaint != null && _hasOutline[d])
                {
                    using SKPath outlinePath = _outlinePaths[d].Detach();
                    canvas.DrawPath(outlinePath, outlinePaint);
                }
            }
        }

        private static void DrawSkBackground(SKCanvas canvas, Size size, Color top, Color bottom)
        {
            var skTop = new SKColor(top.R, top.G, top.B, top.A);
            var skBottom = new SKColor(bottom.R, bottom.G, bottom.B, bottom.A);

            if (size.Height >= 2 && top != bottom)
            {
                using var bgPaint = new SKPaint { Style = SKPaintStyle.Fill };
                using var shader = SKShader.CreateLinearGradient(
                    new SKPoint(0f, 0f),
                    new SKPoint(0f, size.Height),
                    [skTop, skBottom],
                    SKShaderTileMode.Clamp);
                bgPaint.Shader = shader;
                canvas.DrawRect(0f, 0f, size.Width, size.Height, bgPaint);
                bgPaint.Shader = null;
            }
            else
            {
                canvas.Clear(skTop);
            }
        }

        private static DepthStyle[] BuildDepthStyles(int maxDepth, TreeRenderSettings settings, int alpha)
        {
            var styles = new DepthStyle[maxDepth];
            float denom = Math.Max(1, maxDepth - 1);

            for (int d = 0; d < maxDepth; d++)
            {
                float t = d / denom;
                Color baseColor;
                if (settings.IsRainbow)
                {
                    float hue = (t * 300f + 350f) % 360f;
                    baseColor = ColorUtils.HsvToRgb(hue, 0.78f, 0.92f, alpha);
                }
                else
                {
                    baseColor = ColorUtils.LerpHsv(settings.TrunkColor, settings.LeafColor, t, alpha);
                }

                Color light = ColorUtils.AdjustBrightness(baseColor, 1.22f);
                Color dark = ColorUtils.AdjustBrightness(baseColor, 0.78f);
                Color triColor = ColorUtils.AdjustBrightness(baseColor, 0.90f);
                int triAlpha = Math.Clamp((int)(alpha * 0.75f), 20, 255);

                styles[d] = new DepthStyle
                {
                    BaseColor = new SKColor(baseColor.R, baseColor.G, baseColor.B, baseColor.A),
                    LightColor = new SKColor(light.R, light.G, light.B, light.A),
                    DarkColor = new SKColor(dark.R, dark.G, dark.B, dark.A),
                    TriangleColor = new SKColor(triColor.R, triColor.G, triColor.B, (byte)triAlpha)
                };
            }

            return styles;
        }

        private static bool IsFinitePoint(PointF p) => float.IsFinite(p.X) && float.IsFinite(p.Y);

        private void CollectNode(
            PointF p0,
            PointF p1,
            int depth,
            int maxDepth,
            float growProgress,
            float baseThetaDeg,
            float baseCos2,
            float baseCosSin,
            float safeWindTime,
            float branchPhase,
            TreeRenderSettings settings,
            Size canvasSize,
            ref int squareCount)
        {
            if (depth >= maxDepth) return;
            if (depth >= growProgress) return;
            if (!IsFinitePoint(p0) || !IsFinitePoint(p1)) return;

            float vx = p1.X - p0.X;
            float vy = p1.Y - p0.Y;
            float sideLenSq = vx * vx + vy * vy;

            if (!float.IsFinite(sideLenSq) || sideLenSq < 1.4f) return;

            float levelDelta = growProgress - depth;
            float growthScale = levelDelta >= 1f ? 1f : Easing.EaseOutCubic(levelDelta);
            if (growthScale <= 0.01f) return;

            float ux = vy * growthScale;
            float uy = -vx * growthScale;

            PointF p2 = new(p1.X + ux, p1.Y + uy);
            PointF p3 = new(p0.X + ux, p0.Y + uy);

            if (!IsFinitePoint(p2) || !IsFinitePoint(p3)) return;

            float minX = MathF.Min(MathF.Min(p0.X, p1.X), MathF.Min(p2.X, p3.X));
            float maxX = MathF.Max(MathF.Max(p0.X, p1.X), MathF.Max(p2.X, p3.X));
            float minY = MathF.Min(MathF.Min(p0.Y, p1.Y), MathF.Min(p2.Y, p3.Y));
            float maxY = MathF.Max(MathF.Max(p0.Y, p1.Y), MathF.Max(p2.Y, p3.Y));

            bool visible = maxX >= -20f && minX <= canvasSize.Width + 20f &&
                           maxY >= -20f && minY <= canvasSize.Height + 20f;

            if (visible)
            {
                float gradDx = p1.X - p3.X;
                float gradDy = p1.Y - p3.Y;
                float gradDistSq = gradDx * gradDx + gradDy * gradDy;

                // 邊長 >= 14px（sideLenSq >= 196）使用立體漸層；6..14px 使用抗鋸齒填色；< 6px 末梢葉片採高速非抗鋸齒填色
                if (settings.EnableTileGradient && sideLenSq >= 196f && gradDistSq >= 9f && float.IsFinite(gradDistSq))
                {
                    _gradQuads[depth].Add(new GradQuad { P0 = p0, P1 = p1, P2 = p2, P3 = p3 });
                }
                else if (sideLenSq >= 36f)
                {
                    SKPathBuilder fill = _fillPaths[depth];
                    fill.MoveTo(p0.X, p0.Y);
                    fill.LineTo(p1.X, p1.Y);
                    fill.LineTo(p2.X, p2.Y);
                    fill.LineTo(p3.X, p3.Y);
                    fill.Close();
                    _hasFill[depth] = true;
                }
                else
                {
                    SKPathBuilder fast = _fastFillPaths[depth];
                    fast.MoveTo(p0.X, p0.Y);
                    fast.LineTo(p1.X, p1.Y);
                    fast.LineTo(p2.X, p2.Y);
                    fast.LineTo(p3.X, p3.Y);
                    fast.Close();
                    _hasFastFill[depth] = true;
                }

                if (settings.ShowOutline && sideLenSq >= 16f)
                {
                    SKPathBuilder outline = _outlinePaths[depth];
                    outline.MoveTo(p0.X, p0.Y);
                    outline.LineTo(p1.X, p1.Y);
                    outline.LineTo(p2.X, p2.Y);
                    outline.LineTo(p3.X, p3.Y);
                    outline.Close();
                    _hasOutline[depth] = true;
                }
            }

            squareCount++;

            if (levelDelta < 1f || depth + 1 >= maxDepth) return;

            float cos2 = baseCos2;
            float cosSin = baseCosSin;
            if (settings.WindEnabled)
            {
                float heightRatio = (depth + 1f) / maxDepth;
                float sway = MathF.Sin(safeWindTime * 2.1f + branchPhase * 1.35f + depth * 0.45f);
                float thetaDeg = Math.Clamp(baseThetaDeg + sway * settings.WindStrength * (0.25f + 0.75f * heightRatio), 8f, 82f);
                float rad = thetaDeg * (MathF.PI / 180f);
                float cos = MathF.Cos(rad);
                float sin = MathF.Sin(rad);
                cos2 = cos * cos;
                cosSin = cos * sin;
            }

            PointF p4 = new(
                p3.X + vx * cos2 + ux * cosSin,
                p3.Y + vy * cos2 + uy * cosSin);

            if (!IsFinitePoint(p4)) return;

            if (settings.ShowTriangles && visible && sideLenSq >= 16f)
            {
                SKPathBuilder tri = _triPaths[depth];
                tri.MoveTo(p3.X, p3.Y);
                tri.LineTo(p4.X, p4.Y);
                tri.LineTo(p2.X, p2.Y);
                tri.Close();
                _hasTri[depth] = true;

                if (settings.ShowOutline)
                {
                    SKPathBuilder outline = _outlinePaths[depth];
                    outline.MoveTo(p3.X, p3.Y);
                    outline.LineTo(p4.X, p4.Y);
                    outline.LineTo(p2.X, p2.Y);
                    outline.Close();
                    _hasOutline[depth] = true;
                }
            }

            CollectNode(p3, p4, depth + 1, maxDepth, growProgress, baseThetaDeg, baseCos2, baseCosSin, safeWindTime, branchPhase - 0.7f, settings, canvasSize, ref squareCount);
            CollectNode(p4, p2, depth + 1, maxDepth, growProgress, baseThetaDeg, baseCos2, baseCosSin, safeWindTime, branchPhase + 0.7f, settings, canvasSize, ref squareCount);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < MaxSupportedDepth; i++)
            {
                _fillPaths[i].Dispose();
                _fastFillPaths[i].Dispose();
                _triPaths[i].Dispose();
                _outlinePaths[i].Dispose();
                _gradQuads[i].Clear();
            }
            _gradSinglePath.Dispose();
        }
    }
}
