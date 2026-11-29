using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using triangle_tree.Animation;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 固定於視窗右側、不可移動的懸浮毛玻璃自訂選色面板（Shadcn UI / Linear + 1/4 StackBlur Glassmorphism）。
    /// </summary>
    public sealed class GlassColorPickerPanel : Control
    {
        private AppTheme _theme = AppTheme.Dark;
        private Func<Bitmap?>? _backdropProvider;
        private Func<long>? _backdropVersionProvider;

        private Bitmap? _composedGlass;
        private Bitmap? _blurredCache;
        private long _lastBackdropVersion = -1;
        private Point _lastComposedLocation = new(int.MinValue, int.MinValue);
        private Size _lastComposedSize = Size.Empty;
        private bool _backdropDirty = true;

        private Bitmap? _svBitmap;
        private float _lastSvHue = -1f;
        private Size _lastSvSize = Size.Empty;
        private Bitmap? _hueBitmap;

        private string _targetTitle = "樹幹色";
        private float _hue = 10f;
        private float _sat = 0.7f;
        private float _val = 0.6f;
        private Action<Color>? _onColorChanged;

        private bool _draggingSv;
        private bool _draggingHue;
        private bool _closeHovered;
        private int _hoveredPresetIdx = -1;

        private readonly SmoothValue _closeHoverAnim = new(0f, 15f, 0.01f);

        private static readonly Color[] QuickSwatches =
        [
            Color.FromArgb(239, 68, 68),
            Color.FromArgb(249, 115, 22),
            Color.FromArgb(245, 158, 11),
            Color.FromArgb(34, 197, 94),
            Color.FromArgb(6, 182, 212),
            Color.FromArgb(99, 102, 241),
            Color.FromArgb(168, 85, 247),
            Color.FromArgb(228, 228, 231)
        ];

        public event EventHandler? Closed;

        public GlassColorPickerPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = new Size(276, 368);
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color CurrentColor => ColorUtils.HsvToRgb(_hue, _sat, _val);

        public void BindBackdrop(Func<Bitmap?> backdropProvider, Func<long> versionProvider)
        {
            _backdropProvider = backdropProvider;
            _backdropVersionProvider = versionProvider;
            InvalidateBackdrop();
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            _backdropDirty = true;
            Invalidate();
        }

        public void InvalidateBackdrop()
        {
            _backdropDirty = true;
            Invalidate();
        }

        /// <summary>
        /// 開啟或切換目前正在編輯的色彩目標。
        /// </summary>
        public void OpenFor(string targetTitle, Color initialColor, Action<Color> onColorChanged)
        {
            _targetTitle = targetTitle;
            _onColorChanged = onColorChanged;
            var (h, s, v) = ColorUtils.RgbToHsv(initialColor);
            _hue = h;
            _sat = s;
            _val = v;
            _lastSvHue = -1f;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            _closeHoverAnim.Target = _closeHovered ? 1f : 0f;
            bool changed = _closeHoverAnim.Update(dt);
            if (changed) Invalidate();
            return changed;
        }

        private RectangleF GetCloseRect(float dpi)
        {
            float size = 26f * dpi;
            return new RectangleF(Width - size - 14f * dpi, 13f * dpi, size, size);
        }

        private RectangleF GetSvRect(float dpi)
        {
            float pad = 16f * dpi;
            float top = 54f * dpi;
            float h = 154f * dpi;
            return new RectangleF(pad, top, Math.Max(40f, Width - pad * 2f), h);
        }

        private RectangleF GetHueRect(float dpi)
        {
            float pad = 16f * dpi;
            float top = 222f * dpi;
            return new RectangleF(pad, top, Math.Max(40f, Width - pad * 2f), 14f * dpi);
        }

        private RectangleF GetQuickDotRect(int index, float dpi)
        {
            float pad = 16f * dpi;
            float availW = Math.Max(80f, Width - pad * 2f);
            float dotSize = 20f * dpi;
            float step = (availW - dotSize) / Math.Max(1, QuickSwatches.Length - 1);
            float x = pad + index * step;
            float y = 252f * dpi;
            return new RectangleF(x, y, dotSize, dotSize);
        }

        private void UpdateSvFromPoint(Point pt, float dpi)
        {
            RectangleF sv = GetSvRect(dpi);
            _sat = Math.Clamp((pt.X - sv.Left) / sv.Width, 0f, 1f);
            _val = 1f - Math.Clamp((pt.Y - sv.Top) / sv.Height, 0f, 1f);
            NotifyColorChanged();
        }

        private void UpdateHueFromPoint(Point pt, float dpi)
        {
            RectangleF hueRect = GetHueRect(dpi);
            float ratio = Math.Clamp((pt.X - hueRect.Left) / hueRect.Width, 0f, 1f);
            _hue = ratio * 359.9f;
            NotifyColorChanged();
        }

        private void NotifyColorChanged()
        {
            Invalidate();
            _onColorChanged?.Invoke(CurrentColor);
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            _backdropDirty = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _backdropDirty = true;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_closeHovered || _hoveredPresetIdx != -1)
            {
                _closeHovered = false;
                _hoveredPresetIdx = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            float dpi = GraphicsExtensions.GetDpiScale(this);

            RectangleF closeHit = GetCloseRect(dpi);
            closeHit.Inflate(3f * dpi, 3f * dpi);
            if (closeHit.Contains(e.Location))
            {
                Closed?.Invoke(this, EventArgs.Empty);
                return;
            }

            RectangleF sv = GetSvRect(dpi);
            if (sv.Contains(e.Location))
            {
                _draggingSv = true;
                Capture = true;
                UpdateSvFromPoint(e.Location, dpi);
                return;
            }

            RectangleF hueHit = GetHueRect(dpi);
            hueHit.Inflate(4f * dpi, 6f * dpi);
            if (hueHit.Contains(e.Location))
            {
                _draggingHue = true;
                Capture = true;
                UpdateHueFromPoint(e.Location, dpi);
                return;
            }

            for (int i = 0; i < QuickSwatches.Length; i++)
            {
                RectangleF dot = GetQuickDotRect(i, dpi);
                dot.Inflate(3f * dpi, 3f * dpi);
                if (dot.Contains(e.Location))
                {
                    var (h, s, v) = ColorUtils.RgbToHsv(QuickSwatches[i]);
                    _hue = h;
                    _sat = s;
                    _val = v;
                    NotifyColorChanged();
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            float dpi = GraphicsExtensions.GetDpiScale(this);

            if (_draggingSv)
            {
                UpdateSvFromPoint(e.Location, dpi);
                return;
            }
            if (_draggingHue)
            {
                UpdateHueFromPoint(e.Location, dpi);
                return;
            }

            RectangleF closeHit = GetCloseRect(dpi);
            closeHit.Inflate(3f * dpi, 3f * dpi);
            bool closeHover = closeHit.Contains(e.Location);

            int presetHover = -1;
            for (int i = 0; i < QuickSwatches.Length; i++)
            {
                RectangleF dot = GetQuickDotRect(i, dpi);
                dot.Inflate(2f * dpi, 2f * dpi);
                if (dot.Contains(e.Location))
                {
                    presetHover = i;
                    break;
                }
            }

            RectangleF sv = GetSvRect(dpi);
            RectangleF hueHit = GetHueRect(dpi);
            hueHit.Inflate(4f * dpi, 6f * dpi);
            Cursor = (closeHover || presetHover >= 0 || sv.Contains(e.Location) || hueHit.Contains(e.Location))
                ? Cursors.Hand
                : Cursors.Default;

            if (closeHover != _closeHovered || presetHover != _hoveredPresetIdx)
            {
                _closeHovered = closeHover;
                _hoveredPresetIdx = presetHover;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && (_draggingSv || _draggingHue))
            {
                _draggingSv = false;
                _draggingHue = false;
                Capture = false;
            }
        }

        private void EnsureComposedGlass()
        {
            if (Width <= 0 || Height <= 0) return;

            long version = _backdropVersionProvider?.Invoke() ?? 0;
            bool sizeChanged = _composedGlass == null || _lastComposedSize != Size;
            bool locChanged = _lastComposedLocation != Location;
            bool versionChanged = _lastBackdropVersion != version;

            if (!_backdropDirty && !sizeChanged && !locChanged && !versionChanged) return;

            if (sizeChanged)
            {
                _composedGlass?.Dispose();
                _composedGlass = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
                _lastComposedSize = Size;
            }

            if (_composedGlass == null) return;

            using Graphics g = Graphics.FromImage(_composedGlass);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Bitmap? source = _backdropProvider?.Invoke();
            Rectangle region = Bounds;

            if (source != null)
            {
                g.Clear(_theme.WindowBg);
                var srcBounds = new Rectangle(0, 0, source.Width, source.Height);
                var intersect = Rectangle.Intersect(srcBounds, region);
                if (intersect.Width > 0 && intersect.Height > 0)
                {
                    var destRect = new Rectangle(intersect.X - region.X, intersect.Y - region.Y, intersect.Width, intersect.Height);
                    g.DrawImage(source, destRect, intersect, GraphicsUnit.Pixel);
                }
            }
            else
            {
                g.Clear(_theme.WindowBg);
            }

            float dpi = GraphicsExtensions.GetDpiScale(this);
            float radius = 14f * dpi;
            var glassRect = new RectangleF(1f, 1f, Width - 3f, Height - 3f);

            using (var shadowPath = GraphicsExtensions.CreateRoundedRectPath(
                new RectangleF(glassRect.X, glassRect.Y + 4f * dpi, glassRect.Width, glassRect.Height), radius))
            using (var shadowBrush = new SolidBrush(_theme.ShadowColor))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            using var glassPath = GraphicsExtensions.CreateRoundedRectPath(glassRect, radius);
            StackBlur.UpdateBlurredRegion(source, region, ref _blurredCache, blurRadius: 6, downscale: 0.18f);

            GraphicsState clipState = g.Save();
            g.SetClip(glassPath);

            if (_blurredCache != null)
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_blurredCache, new RectangleF(0f, 0f, Width, Height), new RectangleF(0f, 0f, _blurredCache.Width, _blurredCache.Height), GraphicsUnit.Pixel);
            }

            using (var tintBrush = new SolidBrush(_theme.GlassTint))
            {
                g.FillPath(tintBrush, glassPath);
            }

            var topSheenRect = new RectangleF(glassRect.X, glassRect.Y, glassRect.Width, 54f * dpi);
            using (var sheenBrush = new LinearGradientBrush(
                new PointF(topSheenRect.X, topSheenRect.Top),
                new PointF(topSheenRect.X, topSheenRect.Bottom),
                _theme.GlassHighlight,
                Color.FromArgb(0, _theme.GlassHighlight)))
            {
                g.FillRectangle(sheenBrush, topSheenRect);
            }

            using (var dividerPen = new Pen(_theme.GlassCardBorder, 1f))
            {
                g.DrawLine(dividerPen, 14f * dpi, 46f * dpi, Width - 14f * dpi, 46f * dpi);
            }

            g.Restore(clipState);

            using (var borderPen = new Pen(_theme.GlassBorder, 1f))
            {
                g.DrawPath(borderPen, glassPath);
            }

            _lastBackdropVersion = version;
            _lastComposedLocation = Location;
            _backdropDirty = false;
        }

        private void EnsureSvBitmap(int w, int h)
        {
            w = Math.Max(16, w);
            h = Math.Max(16, h);

            if (_svBitmap != null && _lastSvSize.Width == w && _lastSvSize.Height == h && MathF.Abs(_lastSvHue - _hue) < 0.25f)
            {
                return;
            }

            if (_svBitmap == null || _lastSvSize.Width != w || _lastSvSize.Height != h)
            {
                _svBitmap?.Dispose();
                _svBitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                _lastSvSize = new Size(w, h);
            }

            Color pureHue = ColorUtils.HsvToRgb(_hue, 1f, 1f);
            float pr = pureHue.R;
            float pg = pureHue.G;
            float pb = pureHue.B;

            BitmapData data = _svBitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = Math.Abs(data.Stride);
                byte[] raw = new byte[stride * h];
                float invW = 1f / Math.Max(1, w - 1);
                float invH = 1f / Math.Max(1, h - 1);

                for (int y = 0; y < h; y++)
                {
                    float v = 1f - y * invH;
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        float s = x * invW;
                        float r = (255f + (pr - 255f) * s) * v;
                        float g = (255f + (pg - 255f) * s) * v;
                        float b = (255f + (pb - 255f) * s) * v;

                        int p = row + x * 4;
                        raw[p] = (byte)Math.Clamp((int)b, 0, 255);
                        raw[p + 1] = (byte)Math.Clamp((int)g, 0, 255);
                        raw[p + 2] = (byte)Math.Clamp((int)r, 0, 255);
                        raw[p + 3] = 255;
                    }
                }

                Marshal.Copy(raw, 0, data.Scan0, raw.Length);
            }
            finally
            {
                _svBitmap.UnlockBits(data);
            }

            _lastSvHue = _hue;
        }

        private void EnsureHueBitmap()
        {
            if (_hueBitmap != null) return;

            const int w = 256;
            _hueBitmap = new Bitmap(w, 1, PixelFormat.Format32bppArgb);
            BitmapData data = _hueBitmap.LockBits(new Rectangle(0, 0, w, 1), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] raw = new byte[w * 4];
                for (int x = 0; x < w; x++)
                {
                    Color c = ColorUtils.HsvToRgb(x / (float)(w - 1) * 359.9f, 1f, 1f);
                    int p = x * 4;
                    raw[p] = c.B;
                    raw[p + 1] = c.G;
                    raw[p + 2] = c.R;
                    raw[p + 3] = 255;
                }
                Marshal.Copy(raw, 0, data.Scan0, raw.Length);
            }
            finally
            {
                _hueBitmap.UnlockBits(data);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            EnsureComposedGlass();
            if (_composedGlass != null)
            {
                e.Graphics.DrawImageUnscaled(_composedGlass, 0, 0);
            }
            else
            {
                e.Graphics.Clear(_theme.SidebarBg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float dpi = GraphicsExtensions.GetDpiScale(this);

            // 1. 頂部標題與目標膠囊＋關閉按鈕
            Font titleFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 13.5f, dpi, FontStyle.Bold);
            Font badgeFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11f, dpi, FontStyle.Bold);
            using var titleBrush = new SolidBrush(_theme.TextPrimary);

            string heading = "自訂色彩";
            g.DrawString(heading, titleFont, titleBrush, 16f * dpi, 15f * dpi);

            SizeF headingSize = g.MeasureString(heading, titleFont);
            SizeF tagSize = g.MeasureString(_targetTitle, badgeFont);
            var tagRect = new RectangleF(16f * dpi + headingSize.Width + 6f * dpi, 14f * dpi, tagSize.Width + 12f * dpi, 22f * dpi);
            using (var tagPath = GraphicsExtensions.CreateRoundedRectPath(tagRect, 7f * dpi))
            using (var tagBrush = new SolidBrush(_theme.AccentSoftStrong))
            using (var tagTextBrush = new SolidBrush(_theme.TextPrimary))
            {
                g.FillPath(tagBrush, tagPath);
                g.DrawString(_targetTitle, badgeFont, tagTextBrush, tagRect, GraphicsExtensions.SfCenter);
            }

            RectangleF closeRect = GetCloseRect(dpi);
            Color closeBg = ColorUtils.LerpRgb(_theme.ButtonBg, _theme.ButtonHover, _closeHoverAnim.Current);
            Color closeBorder = ColorUtils.LerpRgb(_theme.GlassCardBorder, _theme.Accent, _closeHoverAnim.Current * 0.5f);
            using (var closePath = GraphicsExtensions.CreateRoundedRectPath(closeRect, 7.5f * dpi))
            using (var closeBrush = new SolidBrush(closeBg))
            using (var closePen = new Pen(closeBorder, 1f))
            {
                g.FillPath(closeBrush, closePath);
                g.DrawPath(closePen, closePath);
            }
            var closeIconRect = new RectangleF(closeRect.X + 6f * dpi, closeRect.Y + 6f * dpi, closeRect.Width - 12f * dpi, closeRect.Height - 12f * dpi);
            VectorIcons.Draw(g, VectorIcon.Close, closeIconRect, _theme.TextPrimary, 1.7f * dpi);

            // 2. 2D 飽和度／明度選色區（SV Square）
            RectangleF svRect = GetSvRect(dpi);
            EnsureSvBitmap((int)MathF.Ceiling(svRect.Width), (int)MathF.Ceiling(svRect.Height));

            using (var svPath = GraphicsExtensions.CreateRoundedRectPath(svRect, 10f * dpi))
            {
                if (_svBitmap != null)
                {
                    GraphicsState clipState = g.Save();
                    g.SetClip(svPath);
                    g.DrawImage(_svBitmap, svRect);
                    g.Restore(clipState);
                }

                using var svBorder = new Pen(_theme.GlassCardBorder, 1f);
                g.DrawPath(svBorder, svPath);
            }

            float cursorX = svRect.X + _sat * svRect.Width;
            float cursorY = svRect.Y + (1f - _val) * svRect.Height;
            float cursorR = 6.5f * dpi;
            using (var outerPen = new Pen(Color.FromArgb(200, 0, 0, 0), 2.5f * dpi))
            using (var innerPen = new Pen(Color.White, 1.8f * dpi))
            {
                g.DrawEllipse(outerPen, cursorX - cursorR, cursorY - cursorR, cursorR * 2f, cursorR * 2f);
                g.DrawEllipse(innerPen, cursorX - cursorR, cursorY - cursorR, cursorR * 2f, cursorR * 2f);
            }

            // 3. 全彩圓角色相滑條（Hue Bar）
            RectangleF hueRect = GetHueRect(dpi);
            EnsureHueBitmap();
            using (var huePath = GraphicsExtensions.CreateRoundedRectPath(hueRect, hueRect.Height * 0.5f))
            {
                if (_hueBitmap != null)
                {
                    GraphicsState clipState = g.Save();
                    g.SetClip(huePath);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(_hueBitmap, hueRect, new RectangleF(0f, 0f, _hueBitmap.Width, 1f), GraphicsUnit.Pixel);
                    g.Restore(clipState);
                }
                using var hueBorder = new Pen(_theme.GlassCardBorder, 1f);
                g.DrawPath(hueBorder, huePath);
            }

            float hueRatio = Math.Clamp(_hue / 359.9f, 0f, 1f);
            float hueThumbX = hueRect.X + hueRatio * hueRect.Width;
            float hueThumbY = hueRect.Y + hueRect.Height * 0.5f;
            float hueThumbR = 8.5f * dpi;
            using (var hueThumbBrush = new SolidBrush(ColorUtils.HsvToRgb(_hue, 1f, 1f)))
            using (var hueThumbPen = new Pen(Color.White, 2.2f * dpi))
            {
                g.FillEllipse(hueThumbBrush, hueThumbX - hueThumbR, hueThumbY - hueThumbR, hueThumbR * 2f, hueThumbR * 2f);
                g.DrawEllipse(hueThumbPen, hueThumbX - hueThumbR, hueThumbY - hueThumbR, hueThumbR * 2f, hueThumbR * 2f);
            }

            // 4. 快速預設色票圓點列
            for (int i = 0; i < QuickSwatches.Length; i++)
            {
                RectangleF dot = GetQuickDotRect(i, dpi);
                if (i == _hoveredPresetIdx)
                {
                    dot.Inflate(1.5f * dpi, 1.5f * dpi);
                }
                using var dotBrush = new SolidBrush(QuickSwatches[i]);
                using var dotPen = new Pen(i == _hoveredPresetIdx ? Color.White : Color.FromArgb(140, Color.White), i == _hoveredPresetIdx ? 1.6f : 1f);
                g.FillEllipse(dotBrush, dot);
                g.DrawEllipse(dotPen, dot);
            }

            // 5. 底部顏色預覽＋Hex / RGB 數值膠囊
            Color current = CurrentColor;
            float footerY = 290f * dpi;
            float padX = 16f * dpi;
            float previewSize = 58f * dpi;
            var previewRect = new RectangleF(padX, footerY, previewSize, previewSize);

            using (var previewPath = GraphicsExtensions.CreateRoundedRectPath(previewRect, 11f * dpi))
            using (var previewBrush = new SolidBrush(current))
            using (var previewPen = new Pen(_theme.GlassBorder, 1f))
            {
                g.FillPath(previewBrush, previewPath);
                g.DrawPath(previewPen, previewPath);
            }

            float infoX = previewRect.Right + 10f * dpi;
            float infoW = Math.Max(40f, Width - infoX - padX);
            var hexRect = new RectangleF(infoX, footerY, infoW, 26f * dpi);
            var rgbRect = new RectangleF(infoX, footerY + 32f * dpi, infoW, 26f * dpi);

            Font codeFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 12f, dpi, FontStyle.Bold);
            Font subFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 11f, dpi, FontStyle.Regular);
            using var badgeBgBrush = new SolidBrush(_theme.BadgeBg);
            using var badgeBorderPen = new Pen(_theme.BadgeBorder, 1f);
            using var primaryBrush = new SolidBrush(_theme.TextPrimary);
            using var secondaryBrush = new SolidBrush(_theme.TextSecondary);

            using (var hexPath = GraphicsExtensions.CreateRoundedRectPath(hexRect, 7f * dpi))
            {
                g.FillPath(badgeBgBrush, hexPath);
                g.DrawPath(badgeBorderPen, hexPath);
                g.DrawString($"#{current.R:X2}{current.G:X2}{current.B:X2}", codeFont, primaryBrush, hexRect, GraphicsExtensions.SfCenter);
            }

            using (var rgbPath = GraphicsExtensions.CreateRoundedRectPath(rgbRect, 7f * dpi))
            {
                g.FillPath(badgeBgBrush, rgbPath);
                g.DrawPath(badgeBorderPen, rgbPath);
                g.DrawString($"RGB({current.R}, {current.G}, {current.B})", subFont, secondaryBrush, rgbRect, GraphicsExtensions.SfCenter);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _composedGlass?.Dispose();
                _composedGlass = null;
                _blurredCache?.Dispose();
                _blurredCache = null;
                _svBitmap?.Dispose();
                _svBitmap = null;
                _hueBitmap?.Dispose();
                _hueBitmap = null;
            }
            base.Dispose(disposing);
        }
    }
}
