using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 畢達哥拉斯樹底層全視窗雙緩衝畫布（SkiaSharp SIMD 引擎）：
    /// 支援零拷貝樹形繪製、拖曳平移零重繪分層快取（60 FPS）、滾輪縮放與合併式毛玻璃 HUD。
    /// </summary>
    public sealed class TreeCanvas : Control
    {
        private readonly PythagorasRenderer _renderer = new();
        private readonly ToastOverlay _toast = new();
        private readonly Stopwatch _hudBlurWatch = Stopwatch.StartNew();
        private AppTheme _theme = AppTheme.Dark;
        private TreeRenderSettings _settings = new();

        private Bitmap? _cacheBitmap;
        private Bitmap? _panTreeBitmap;
        private Bitmap? _hudUnionBlurredBitmap;
        private Rectangle _lastUnionBounds = Rectangle.Empty;
        private RectangleF _resetBtnHitRect = RectangleF.Empty;

        private bool _cacheDirty = true;
        private bool _hudBlurDirty = true;
        private bool _panComposeDirty;
        private bool _isPainting;
        private bool _resetBtnHovered;
        private bool _isUsingPanCache;
        private PointF _panSnapshotOffset;

        private float _zoom = 1.0f;
        private PointF _panOffset = PointF.Empty;
        private bool _isPanning;
        private Point _lastMousePos;
        private int _fps;

        public event Action<float, PointF>? ViewportChangedByUser;
        public event EventHandler? ResetViewportRequested;
        public event EventHandler? CanvasRedrawn;
        public event EventHandler? CanvasClicked;

        public TreeCanvas()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.SizeAll;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Zoom
        {
            get => _zoom;
            set
            {
                float clamped = Math.Clamp(value, 0.25f, 6.0f);
                if (MathF.Abs(clamped - _zoom) > 1e-4f)
                {
                    _zoom = clamped;
                    MarkCacheDirty();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PointF PanOffset
        {
            get => _panOffset;
            set
            {
                if (MathF.Abs(value.X - _panOffset.X) > 0.05f || MathF.Abs(value.Y - _panOffset.Y) > 0.05f)
                {
                    _panOffset = value;
                    MarkCacheDirty();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Fps
        {
            get => _fps;
            set
            {
                if (_fps != value)
                {
                    _fps = value;
                    Invalidate();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TreeRenderSettings Settings
        {
            get => _settings;
            set
            {
                _settings = value;
                MarkCacheDirty();
            }
        }

        public Bitmap? BackdropBitmap => _cacheBitmap;
        public long BackdropVersion { get; private set; }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            MarkCacheDirty();
        }

        public void ShowToast(string message, float durationSeconds = 2.2f)
        {
            _toast.ShowMessage(message, durationSeconds);
            Invalidate();
        }

        public void StepOverlays(float dt)
        {
            if (_toast.StepAnimation(dt))
            {
                Invalidate();
            }
        }

        public void MarkCacheDirty()
        {
            _cacheDirty = true;
            _hudBlurDirty = true;
            Invalidate();
        }

        /// <summary>
        /// 動畫結束靜止時補算最終精準的 HUD 毛玻璃底圖。
        /// </summary>
        public void FlushGlassBlur()
        {
            if (_hudBlurDirty && _cacheBitmap != null && !_lastUnionBounds.IsEmpty)
            {
                StackBlur.UpdateBlurredRegion(_cacheBitmap, _lastUnionBounds, ref _hudUnionBlurredBitmap, blurRadius: 6, downscale: 0.22f);
                _hudBlurDirty = false;
                _hudBlurWatch.Restart();
                Invalidate();
            }
        }

        public void ExportPng(string filePath)
        {
            Size exportSize = ClientSize.Width > 0 && ClientSize.Height > 0
                ? ClientSize
                : new Size(1280, 800);
            _renderer.ExportToPng(filePath, exportSize, _settings, _zoom, _panOffset);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _isUsingPanCache = false;
            _panComposeDirty = false;
            _cacheDirty = true;
            _hudBlurDirty = true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (!_resetBtnHitRect.IsEmpty && _resetBtnHitRect.Contains(e.Location))
            {
                ResetViewportRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            CanvasClicked?.Invoke(this, EventArgs.Empty);
            _isPanning = true;
            _lastMousePos = e.Location;
            Capture = true;

            // 靜態樹木時建立透明樹層快取，拖曳過程直接平移該圖層實現 60 FPS 零幾何重算
            if (!_settings.WindEnabled &&
                _settings.GrowProgress >= _settings.Depth - 0.01f &&
                ClientSize.Width > 0 &&
                ClientSize.Height > 0)
            {
                EnsurePanTreeBitmap();
                if (_panTreeBitmap != null)
                {
                    _renderer.RenderTreeOnlyToBitmap(_panTreeBitmap, _settings, _zoom, _panOffset);
                    _panSnapshotOffset = _panOffset;
                    _isUsingPanCache = true;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isPanning)
            {
                float dx = e.X - _lastMousePos.X;
                float dy = e.Y - _lastMousePos.Y;
                _lastMousePos = e.Location;

                _panOffset = new PointF(_panOffset.X + dx, _panOffset.Y + dy);
                ViewportChangedByUser?.Invoke(_zoom, _panOffset);

                if (_isUsingPanCache && _panTreeBitmap != null && _cacheBitmap != null)
                {
                    // 僅標記待合成與請求重繪，讓 WinForms 自動合併高頻滑鼠移動事件至 OnPaint 執行
                    _panComposeDirty = true;
                    _hudBlurDirty = true;
                    Invalidate();
                }
                else
                {
                    MarkCacheDirty();
                }
                return;
            }

            bool hovered = !_resetBtnHitRect.IsEmpty && _resetBtnHitRect.Contains(e.Location);
            Cursor = hovered ? Cursors.Hand : Cursors.SizeAll;
            if (hovered != _resetBtnHovered)
            {
                _resetBtnHovered = hovered;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_resetBtnHovered)
            {
                _resetBtnHovered = false;
                Cursor = Cursors.SizeAll;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPanning && e.Button == MouseButtons.Left)
            {
                _isPanning = false;
                Capture = false;
                if (_isUsingPanCache)
                {
                    _isUsingPanCache = false;
                    _panComposeDirty = false;
                    // 放開滑鼠後補畫剛移入可視邊界內的完整分支
                    MarkCacheDirty();
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && (_resetBtnHitRect.IsEmpty || !_resetBtnHitRect.Contains(e.Location)))
            {
                ResetViewportRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            _isUsingPanCache = false;
            float factor = e.Delta > 0 ? 1.12f : 1f / 1.12f;
            float newZoom = Math.Clamp(_zoom * factor, 0.25f, 6.0f);
            float actualFactor = newZoom / _zoom;

            if (MathF.Abs(actualFactor - 1f) < 1e-4f) return;

            float anchorX = ClientSize.Width * 0.5f + _panOffset.X;
            float anchorY = ClientSize.Height * 0.80f + _panOffset.Y;

            float newAnchorX = e.X - (e.X - anchorX) * actualFactor;
            float newAnchorY = e.Y - (e.Y - anchorY) * actualFactor;

            _zoom = newZoom;
            _panOffset = new PointF(
                newAnchorX - ClientSize.Width * 0.5f,
                newAnchorY - ClientSize.Height * 0.80f);

            ViewportChangedByUser?.Invoke(_zoom, _panOffset);
            MarkCacheDirty();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0 || _isPainting) return;

            _isPainting = true;
            bool redrawnTree = false;
            try
            {
                EnsureCacheBitmap();

                if (_cacheDirty && _cacheBitmap != null)
                {
                    _renderer.RenderToBitmap(_cacheBitmap, _settings, _zoom, _panOffset);
                    _cacheDirty = false;
                    _panComposeDirty = false;
                    _hudBlurDirty = true;
                    BackdropVersion++;
                    redrawnTree = true;
                }
                else if (_panComposeDirty && _isUsingPanCache && _panTreeBitmap != null && _cacheBitmap != null)
                {
                    _renderer.ComposePanFrame(
                        _cacheBitmap,
                        _panTreeBitmap,
                        _settings,
                        _panOffset.X - _panSnapshotOffset.X,
                        _panOffset.Y - _panSnapshotOffset.Y);
                    _panComposeDirty = false;
                    _hudBlurDirty = true;
                    BackdropVersion++;
                    redrawnTree = true;
                }

                if (_cacheBitmap != null)
                {
                    // 底層畫布完全不透明，使用 SourceCopy 略過無謂的全螢幕 CPU Alpha 混合
                    e.Graphics.CompositingMode = CompositingMode.SourceCopy;
                    e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    e.Graphics.DrawImageUnscaled(_cacheBitmap, 0, 0);
                    e.Graphics.CompositingMode = CompositingMode.SourceOver;
                }

                float dpi = GraphicsExtensions.GetDpiScale(this);
                DrawFloatingGlassHud(e.Graphics, dpi);
                _toast.Draw(e.Graphics, _cacheBitmap, ClientSize, _theme, dpi);
            }
            catch
            {
                // 避免高頻動畫時因暫時性狀態例外而閃退
            }
            finally
            {
                _isPainting = false;
            }

            if (redrawnTree)
            {
                CanvasRedrawn?.Invoke(this, EventArgs.Empty);
            }
        }

        private void EnsureCacheBitmap()
        {
            if (_cacheBitmap == null ||
                _cacheBitmap.Width != ClientSize.Width ||
                _cacheBitmap.Height != ClientSize.Height)
            {
                _cacheBitmap?.Dispose();
                _cacheBitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
                _cacheDirty = true;
                _hudBlurDirty = true;
            }
        }

        private void EnsurePanTreeBitmap()
        {
            if (_panTreeBitmap == null ||
                _panTreeBitmap.Width != ClientSize.Width ||
                _panTreeBitmap.Height != ClientSize.Height)
            {
                _panTreeBitmap?.Dispose();
                _panTreeBitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
            }
        }

        private void DrawFloatingGlassHud(Graphics g, float dpi)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Font infoFont = GraphicsExtensions.GetCachedPixelFont("Segoe UI", 12f, dpi, FontStyle.Bold);
            Font hintFont = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 11f, dpi, FontStyle.Regular);

            string infoText = $"方塊 {_renderer.LastSquareCount:N0}   ·   {_fps} FPS   ·   縮放 {_zoom * 100f:0}%";
            string hintText = "Space 生長  |  R 隨機  |  滾輪縮放  |  拖曳平移  |  雙擊重設";

            SizeF infoSize = g.MeasureString(infoText, infoFont);
            SizeF hintSize = g.MeasureString(hintText, hintFont);

            float padX = 18f * dpi;
            float padY = 9f * dpi;
            float lineGap = 4f * dpi;
            float pillW = MathF.Max(infoSize.Width, hintSize.Width) + padX * 2f;
            float pillH = infoSize.Height + hintSize.Height + padY * 2f + lineGap;

            float x = Math.Max(12f * dpi, ClientSize.Width - pillW - 18f * dpi);
            float y = Math.Max(12f * dpi, ClientSize.Height - pillH - 18f * dpi);

            var rect = new RectangleF(x, y, pillW, pillH);
            var intRect = Rectangle.Round(rect);

            float btnSize = 36f * dpi;
            var resetRect = new RectangleF(rect.Right - btnSize, Math.Max(10f * dpi, rect.Top - btnSize - 8f * dpi), btnSize, btnSize);
            var resetIntRect = Rectangle.Round(resetRect);
            _resetBtnHitRect = resetRect;

            Rectangle unionRect = Rectangle.Union(intRect, resetIntRect);
            if (_hudUnionBlurredBitmap == null || _lastUnionBounds != unionRect ||
                (_hudBlurDirty && _hudBlurWatch.ElapsedMilliseconds >= 100))
            {
                StackBlur.UpdateBlurredRegion(_cacheBitmap, unionRect, ref _hudUnionBlurredBitmap, blurRadius: 6, downscale: 0.22f);
                _lastUnionBounds = unionRect;
                _hudBlurDirty = false;
                _hudBlurWatch.Restart();
            }

            float radius = 12f * dpi;

            using (var shadowPath = GraphicsExtensions.CreateRoundedRectPath(
                new RectangleF(rect.X, rect.Y + 3f * dpi, rect.Width, rect.Height), radius))
            using (var shadowBrush = new SolidBrush(_theme.ShadowColor))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, radius);
            DrawBlurredSlice(g, path, rect, unionRect);

            using var tintBrush = new SolidBrush(_theme.GlassTint);
            using var borderPen = new Pen(_theme.GlassBorder, 1f);
            using var infoBrush = new SolidBrush(_theme.TextPrimary);
            using var hintBrush = new SolidBrush(_theme.TextMuted);

            g.FillPath(tintBrush, path);
            g.DrawPath(borderPen, path);

            g.DrawString(infoText, infoFont, infoBrush, new RectangleF(x, y + padY, pillW, infoSize.Height + 2f), GraphicsExtensions.SfTopCenter);
            g.DrawString(hintText, hintFont, hintBrush, new RectangleF(x, y + padY + infoSize.Height + lineGap, pillW, hintSize.Height + 2f), GraphicsExtensions.SfTopCenter);

            float btnRadius = 10f * dpi;
            using (var btnShadow = GraphicsExtensions.CreateRoundedRectPath(
                new RectangleF(resetRect.X, resetRect.Y + 2.5f * dpi, resetRect.Width, resetRect.Height), btnRadius))
            using (var shadowBrush = new SolidBrush(_theme.ShadowColor))
            {
                g.FillPath(shadowBrush, btnShadow);
            }

            using var btnPath = GraphicsExtensions.CreateRoundedRectPath(resetRect, btnRadius);
            DrawBlurredSlice(g, btnPath, resetRect, unionRect);

            Color btnTint = _resetBtnHovered
                ? ColorUtils.LerpRgb(_theme.GlassTint, _theme.ButtonHover, 0.45f)
                : _theme.GlassTint;
            Color btnBorder = _resetBtnHovered ? _theme.Accent : _theme.GlassBorder;
            using (var btnTintBrush = new SolidBrush(btnTint))
            using (var btnBorderPen = new Pen(btnBorder, 1f))
            {
                g.FillPath(btnTintBrush, btnPath);
                g.DrawPath(btnBorderPen, btnPath);
            }

            var locateIconRect = new RectangleF(
                resetRect.X + 8f * dpi,
                resetRect.Y + 8f * dpi,
                resetRect.Width - 16f * dpi,
                resetRect.Height - 16f * dpi);
            VectorIcons.Draw(
                g,
                VectorIcon.Locate,
                locateIconRect,
                _resetBtnHovered ? _theme.AccentHover : _theme.TextPrimary,
                1.75f * dpi);

            if (_resetBtnHovered)
            {
                const string label = "重設視角";
                SizeF lblSize = g.MeasureString(label, hintFont);
                float lblW = lblSize.Width + 16f * dpi;
                float lblH = 26f * dpi;
                var lblRect = new RectangleF(resetRect.Left - lblW - 8f * dpi, resetRect.Top + (resetRect.Height - lblH) * 0.5f, lblW, lblH);

                using var lblPath = GraphicsExtensions.CreateRoundedRectPath(lblRect, 8f * dpi);
                using var lblBrush = new SolidBrush(_theme.BadgeBg);
                using var lblBorder = new Pen(_theme.GlassBorder, 1f);
                g.FillPath(lblBrush, lblPath);
                g.DrawPath(lblBorder, lblPath);

                g.DrawString(label, hintFont, infoBrush, lblRect, GraphicsExtensions.SfCenter);
            }
        }

        private void DrawBlurredSlice(Graphics g, GraphicsPath clipPath, RectangleF destRect, Rectangle unionRect)
        {
            if (_hudUnionBlurredBitmap == null || unionRect.Width <= 0 || unionRect.Height <= 0) return;

            float sx = (destRect.X - unionRect.X) / unionRect.Width * _hudUnionBlurredBitmap.Width;
            float sy = (destRect.Y - unionRect.Y) / unionRect.Height * _hudUnionBlurredBitmap.Height;
            float sw = destRect.Width / unionRect.Width * _hudUnionBlurredBitmap.Width;
            float sh = destRect.Height / unionRect.Height * _hudUnionBlurredBitmap.Height;

            GraphicsState state = g.Save();
            g.SetClip(clipPath);
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(
                _hudUnionBlurredBitmap,
                destRect,
                new RectangleF(sx, sy, Math.Max(1f, sw), Math.Max(1f, sh)),
                GraphicsUnit.Pixel);
            g.Restore(state);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _renderer.Dispose();
                _toast.Dispose();
                _cacheBitmap?.Dispose();
                _cacheBitmap = null;
                _panTreeBitmap?.Dispose();
                _panTreeBitmap = null;
                _hudUnionBlurredBitmap?.Dispose();
                _hudUnionBlurredBitmap = null;
            }
            base.Dispose(disposing);
        }
    }
}
