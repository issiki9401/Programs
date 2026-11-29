using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using triangle_tree.Animation;
using triangle_tree.Glass;

namespace triangle_tree.Controls
{
    /// <summary>
    /// 懸浮於畫布上方的毛玻璃側邊欄容器（Shadcn / Linear 風格）：
    /// 使用 1/4 尺寸 StackBlur 底圖、14px 圓角、半透明深色遮罩與 1px 微亮高光邊框，並內建隱藏式極細圓角捲軸。
    /// </summary>
    public sealed class GlassSidebarPanel : Control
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

        private int _headerHeight = 62;
        private int _contentHeight;
        private float _scrollOffset;
        private float _maxScroll;

        private readonly SmoothValue _scrollSmooth = new(0f, 16f, 0.25f);
        private readonly SmoothValue _scrollbarOpacity = new(0f, 10f, 0.01f);
        private float _scrollActivityTimer;
        private bool _pointerInside;

        private readonly GlassViewportPanel _viewport;
        private readonly GlassContentHost _contentHost;
        private readonly GlassScrollbarStrip _scrollbarStrip;

        public GlassSidebarPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;

            _viewport = new GlassViewportPanel(this);
            _contentHost = new GlassContentHost(this);
            _scrollbarStrip = new GlassScrollbarStrip(this);

            _viewport.Controls.Add(_contentHost);
            Controls.Add(_viewport);
            Controls.Add(_scrollbarStrip);

            LayoutSubRegions();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int HeaderHeight
        {
            get => _headerHeight;
            set
            {
                _headerHeight = Math.Max(40, value);
                LayoutSubRegions();
                Invalidate();
            }
        }

        public Control ContentContainer => _contentHost;

        /// <summary>
        /// 綁定底層畫布點陣圖與版本提供者，以實現即時背景模糊。
        /// </summary>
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
            Invalidate(true);
        }

        /// <summary>
        /// 標記毛玻璃底圖已過期，並僅針對標題區、捲軸條與目前在視埠內可見的子卡片觸發重繪。
        /// </summary>
        public void InvalidateBackdrop()
        {
            _backdropDirty = true;
            Invalidate();
            foreach (Control ctrl in Controls)
            {
                if (ctrl != _viewport)
                {
                    ctrl.Invalidate();
                }
            }
            _viewport.Invalidate();
            _contentHost.Invalidate();

            int hostTop = _contentHost.Top;
            int viewH = _viewport.Height;
            foreach (Control card in _contentHost.Controls)
            {
                if (card.Bottom + hostTop >= 0 && card.Top + hostTop <= viewH)
                {
                    card.Invalidate(true);
                }
            }
        }

        /// <summary>
        /// 設定捲動內容總高度。
        /// </summary>
        public void SetContentHeight(int totalHeight)
        {
            _contentHeight = Math.Max(0, totalHeight);
            _contentHost.Height = Math.Max(_viewport.Height, _contentHeight);
            UpdateScrollBounds();
        }

        /// <summary>
        /// 由外層訊息過濾器呼叫，以慣性動畫捲動側邊欄內容。
        /// </summary>
        public void ScrollByWheel(int wheelDelta)
        {
            if (_maxScroll <= 0.5f) return;

            float step = -(wheelDelta / 120f) * 54f * GraphicsExtensions.GetDpiScale(this);
            _scrollSmooth.Target = Math.Clamp(_scrollSmooth.Target + step, 0f, _maxScroll);
            _scrollActivityTimer = 1.25f;
            _scrollbarOpacity.Target = 1f;
        }

        internal void ScrollToRatio(float ratio)
        {
            if (_maxScroll <= 0.5f) return;
            float clamped = Math.Clamp(ratio, 0f, 1f);
            _scrollSmooth.Snap(clamped * _maxScroll);
            ApplyScrollPosition(_scrollSmooth.Current);
            _scrollActivityTimer = 1.25f;
        }

        /// <summary>
        /// 檢查螢幕座標是否落在本側邊欄可見範圍內。
        /// </summary>
        public bool ContainsScreenPoint(Point screenPoint)
        {
            if (!Visible || Width <= 0 || Height <= 0) return false;
            Point local = PointToClient(screenPoint);
            return local.X >= 0 && local.Y >= 0 && local.X < Width && local.Y < Height;
        }

        /// <summary>
        /// 推進慣性捲動與極細捲軸淡入淡出動畫。
        /// </summary>
        public bool StepAnimation(float dt)
        {
            bool changed = false;

            if (_scrollSmooth.Update(dt))
            {
                ApplyScrollPosition(_scrollSmooth.Current);
                changed = true;
            }

            // 檢查游標是否懸停在側邊欄內（不依賴子控制項 Leave 事件）
            bool hoveredNow = ContainsScreenPoint(Cursor.Position);
            if (hoveredNow != _pointerInside)
            {
                _pointerInside = hoveredNow;
            }

            if (_scrollActivityTimer > 0f)
            {
                _scrollActivityTimer = Math.Max(0f, _scrollActivityTimer - dt);
            }

            bool showBar = _maxScroll > 1f && (_pointerInside || _scrollActivityTimer > 0f || _scrollbarStrip.IsDragging);
            _scrollbarOpacity.Target = showBar ? 1f : 0f;

            if (_scrollbarOpacity.Update(dt))
            {
                _scrollbarStrip.Invalidate();
                changed = true;
            }

            if (_scrollbarStrip.StepAnimation(dt))
            {
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// 為任何層級的子控制項繪製其背後已合成的毛玻璃底圖，避免透明子控制項閃爍。
        /// </summary>
        public void DrawGlassBackgroundFor(Control child, Graphics g)
        {
            EnsureComposedGlass();
            if (_composedGlass == null)
            {
                g.Clear(_theme.SidebarBg);
                return;
            }

            int dx = 0;
            int dy = 0;
            Control? cur = child;
            while (cur != null && cur != this)
            {
                dx += cur.Left;
                dy += cur.Top;
                cur = cur.Parent;
            }

            var destRect = new Rectangle(0, 0, child.Width, child.Height);
            var srcRect = new Rectangle(dx, dy, child.Width, child.Height);
            CompositingMode prev = g.CompositingMode;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(_composedGlass, destRect, srcRect, GraphicsUnit.Pixel);
            g.CompositingMode = prev;
        }

        internal AppTheme Theme => _theme;
        internal float ScrollOffset => _scrollOffset;
        internal float MaxScroll => _maxScroll;
        internal int ViewportHeight => _viewport.Height;
        internal int ContentHeight => _contentHeight;
        internal float ScrollbarAlpha => _scrollbarOpacity.Current;

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            _backdropDirty = true;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutSubRegions();
            _backdropDirty = true;
        }

        private void LayoutSubRegions()
        {
            if (Width <= 0 || Height <= 0) return;
            float dpi = GraphicsExtensions.GetDpiScale(this);
            int stripW = Math.Max(8, (int)MathF.Round(10f * dpi));
            int padBottom = Math.Max(6, (int)MathF.Round(8f * dpi));
            int viewH = Math.Max(10, Height - _headerHeight - padBottom);

            _viewport.Bounds = new Rectangle(1, _headerHeight, Math.Max(10, Width - stripW - 2), viewH);
            _contentHost.Width = _viewport.Width;
            _contentHost.Height = Math.Max(_viewport.Height, _contentHeight);

            _scrollbarStrip.Bounds = new Rectangle(Math.Max(1, Width - stripW - 2), _headerHeight + 2, stripW, Math.Max(10, viewH - 4));
            UpdateScrollBounds();
        }

        private void UpdateScrollBounds()
        {
            _maxScroll = Math.Max(0f, _contentHeight - _viewport.Height);
            if (_scrollSmooth.Target > _maxScroll)
            {
                _scrollSmooth.Snap(_maxScroll);
            }
            ApplyScrollPosition(_scrollSmooth.Current);
        }

        private void ApplyScrollPosition(float offset)
        {
            float clamped = Math.Clamp(offset, 0f, _maxScroll);
            _scrollOffset = clamped;
            int targetTop = -(int)MathF.Round(clamped);
            if (_contentHost.Top != targetTop)
            {
                _contentHost.Top = targetTop;
                _contentHost.Invalidate(true);
            }
            _scrollbarStrip.Invalidate();
        }

        private void EnsureComposedGlass()
        {
            if (Width <= 0 || Height <= 0) return;

            long version = _backdropVersionProvider?.Invoke() ?? 0;
            bool sizeChanged = _composedGlass == null || _lastComposedSize != Size;
            bool locChanged = _lastComposedLocation != Location;
            bool versionChanged = _lastBackdropVersion != version;

            if (!_backdropDirty && !sizeChanged && !locChanged && !versionChanged)
            {
                return;
            }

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
            var region = Bounds;

            // 1. 先將底層未模糊畫布原樣貼在整張底圖上，確保圓角外側邊緣與畫布無縫接軌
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

            // 2. 柔和圓角外陰影
            using (var shadowPath = GraphicsExtensions.CreateRoundedRectPath(
                new RectangleF(glassRect.X + 1f, glassRect.Y + 4f * dpi, glassRect.Width, glassRect.Height), radius))
            using (var shadowBrush = new SolidBrush(_theme.ShadowColor))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            // 3. 約 1/5.5 尺寸 StackBlur 離屏模糊（重用 _blurredCache）並放大貼進圓角裁切路徑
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

            // 4. 疊加半透明深色遮罩（Color.FromArgb(165, 24, 24, 27)）
            using (var tintBrush = new SolidBrush(_theme.GlassTint))
            {
                g.FillPath(tintBrush, glassPath);
            }

            // 頂部極淡玻璃高光折射層
            var topSheenRect = new RectangleF(glassRect.X, glassRect.Y, glassRect.Width, 64f * dpi);
            using (var sheenBrush = new LinearGradientBrush(
                new PointF(topSheenRect.X, topSheenRect.Top),
                new PointF(topSheenRect.X, topSheenRect.Bottom),
                _theme.GlassHighlight,
                Color.FromArgb(0, _theme.GlassHighlight)))
            {
                g.FillRectangle(sheenBrush, topSheenRect);
            }

            // 標題區下方極細分隔線
            using (var dividerPen = new Pen(_theme.GlassCardBorder, 1f))
            {
                g.DrawLine(dividerPen, 14f * dpi, _headerHeight - 1f, Width - 14f * dpi, _headerHeight - 1f);
            }

            g.Restore(clipState);

            // 5. 1px 微亮高光邊框（Color.FromArgb(45, 255, 255, 255)）
            using (var borderPen = new Pen(_theme.GlassBorder, 1f))
            {
                g.DrawPath(borderPen, glassPath);
            }

            _lastBackdropVersion = version;
            _lastComposedLocation = Location;
            _backdropDirty = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            EnsureComposedGlass();
            if (_composedGlass != null)
            {
                CompositingMode prev = e.Graphics.CompositingMode;
                e.Graphics.CompositingMode = CompositingMode.SourceCopy;
                e.Graphics.DrawImageUnscaled(_composedGlass, 0, 0);
                e.Graphics.CompositingMode = prev;
            }
            else
            {
                e.Graphics.Clear(_theme.SidebarBg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // 背景已於 OnPaintBackground 完整合成繪製
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _composedGlass?.Dispose();
                _composedGlass = null;
                _blurredCache?.Dispose();
                _blurredCache = null;
            }
            base.Dispose(disposing);
        }

        private sealed class GlassViewportPanel : Panel
        {
            private readonly GlassSidebarPanel _owner;

            public GlassViewportPanel(GlassSidebarPanel owner)
            {
                _owner = owner;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                _owner.DrawGlassBackgroundFor(this, e.Graphics);
            }
        }

        private sealed class GlassContentHost : Panel
        {
            private readonly GlassSidebarPanel _owner;

            public GlassContentHost(GlassSidebarPanel owner)
            {
                _owner = owner;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                _owner.DrawGlassBackgroundFor(this, e.Graphics);
            }
        }

        /// <summary>
        /// 隱藏式極細深色圓角捲軸條：平時完全透明融入毛玻璃，僅在滑鼠懸停或捲動時淡入。
        /// </summary>
        private sealed class GlassScrollbarStrip : Control
        {
            private readonly GlassSidebarPanel _owner;
            private bool _isHovered;
            private bool _isDragging;
            private float _dragStartY;
            private float _dragStartOffset;
            private readonly SmoothValue _thicknessAnim = new(0f, 16f, 0.01f);

            public bool IsDragging => _isDragging;

            public GlassScrollbarStrip(GlassSidebarPanel owner)
            {
                _owner = owner;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
            }

            public bool StepAnimation(float dt)
            {
                _thicknessAnim.Target = (_isHovered || _isDragging) ? 1f : 0f;
                bool changed = _thicknessAnim.Update(dt);
                if (changed) Invalidate();
                return changed;
            }

            private RectangleF GetThumbRect(float dpi)
            {
                if (_owner.MaxScroll <= 0.5f || _owner.ContentHeight <= 0) return RectangleF.Empty;

                float trackH = Math.Max(20f, Height - 8f * dpi);
                float visibleRatio = Math.Clamp(_owner.ViewportHeight / (float)_owner.ContentHeight, 0.12f, 1f);
                float thumbH = Math.Max(28f * dpi, trackH * visibleRatio);
                float travel = Math.Max(1f, trackH - thumbH);
                float scrollRatio = Math.Clamp(_owner.ScrollOffset / _owner.MaxScroll, 0f, 1f);

                float thumbW = (4f + _thicknessAnim.Current * 2f) * dpi;
                float x = Width - thumbW - 2f * dpi;
                float y = 4f * dpi + travel * scrollRatio;
                return new RectangleF(x, y, thumbW, thumbH);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _isHovered = true;
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _isHovered = false;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || _owner.MaxScroll <= 0.5f) return;

                float dpi = GraphicsExtensions.GetDpiScale(this);
                RectangleF thumb = GetThumbRect(dpi);
                if (thumb.Contains(e.X, e.Y))
                {
                    _isDragging = true;
                    _dragStartY = e.Y;
                    _dragStartOffset = _owner.ScrollOffset;
                    Capture = true;
                }
                else
                {
                    float ratio = Math.Clamp((e.Y - thumb.Height * 0.5f) / Math.Max(1f, Height - thumb.Height), 0f, 1f);
                    _owner.ScrollToRatio(ratio);
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (_isDragging && _owner.MaxScroll > 0.5f)
                {
                    float dpi = GraphicsExtensions.GetDpiScale(this);
                    RectangleF thumb = GetThumbRect(dpi);
                    float travel = Math.Max(1f, Height - 8f * dpi - thumb.Height);
                    float dy = e.Y - _dragStartY;
                    float ratio = (_dragStartOffset + (dy / travel) * _owner.MaxScroll) / _owner.MaxScroll;
                    _owner.ScrollToRatio(ratio);
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_isDragging && e.Button == MouseButtons.Left)
                {
                    _isDragging = false;
                    Capture = false;
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                _owner.DrawGlassBackgroundFor(this, e.Graphics);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                float alphaFactor = Math.Clamp(_owner.ScrollbarAlpha, 0f, 1f);
                if (alphaFactor <= 0.02f || _owner.MaxScroll <= 0.5f) return;

                float dpi = GraphicsExtensions.GetDpiScale(this);
                RectangleF thumb = GetThumbRect(dpi);
                if (thumb.IsEmpty) return;

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color baseColor = (_isHovered || _isDragging)
                    ? _owner.Theme.ScrollbarThumbHover
                    : _owner.Theme.ScrollbarThumb;

                int alpha = Math.Clamp((int)(baseColor.A * alphaFactor), 0, 255);
                using var path = GraphicsExtensions.CreateRoundedRectPath(thumb, thumb.Width * 0.5f);
                using var brush = new SolidBrush(Color.FromArgb(alpha, baseColor));
                g.FillPath(brush, path);
            }
        }
    }

    /// <summary>
    /// 側邊欄內部 12px 圓角半透明卡片容器：先透射父側欄的毛玻璃底圖，再疊加統一的半透明卡片面與邊框。
    /// </summary>
    public sealed class GlassCard : Panel
    {
        private AppTheme _theme = AppTheme.Dark;
        private string _title = string.Empty;
        private GlassSidebarPanel? _sidebar;

        public GlassCard()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Title
        {
            get => _title;
            set { _title = value; Invalidate(); }
        }

        public void BindSidebar(GlassSidebarPanel sidebar)
        {
            _sidebar = sidebar;
        }

        public void ApplyTheme(AppTheme theme)
        {
            _theme = theme;
            Invalidate(true);
        }

        /// <summary>
        /// 為卡片內部的子控制項繪製完整合成底圖（毛玻璃底圖 + 12px 圓角半透明卡片層），確保零閃爍。
        /// </summary>
        public void DrawCardBackdropFor(Control child, Graphics g)
        {
            if (_sidebar != null)
            {
                _sidebar.DrawGlassBackgroundFor(child, g);
            }
            else
            {
                g.Clear(_theme.SidebarBg);
            }

            float dpi = GraphicsExtensions.GetDpiScale(this);
            var rect = new RectangleF(-child.Left + 0.5f, -child.Top + 0.5f, Width - 1.5f, Height - 1.5f);
            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, 12f * dpi);
            using var bgBrush = new SolidBrush(_theme.GlassCardBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(bgBrush, path);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_sidebar != null)
            {
                _sidebar.DrawGlassBackgroundFor(this, e.Graphics);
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
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using var path = GraphicsExtensions.CreateRoundedRectPath(rect, 12f * dpi);
            using var bgBrush = new SolidBrush(_theme.GlassCardBg);
            using var borderPen = new Pen(_theme.GlassCardBorder, 1f);

            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            if (!string.IsNullOrEmpty(_title))
            {
                Font font = GraphicsExtensions.GetCachedPixelFont("Microsoft JhengHei UI", 13f, dpi, FontStyle.Bold);
                using var brush = new SolidBrush(_theme.TextPrimary);
                g.DrawString(_title, font, brush, 14f * dpi, 12f * dpi);
            }
        }
    }
}
