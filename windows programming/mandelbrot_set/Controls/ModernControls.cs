using System.Drawing.Drawing2D;
using mandelbrot_set.Core;
using mandelbrot_set.Theme;

namespace mandelbrot_set.Controls
{
    /// <summary>
    /// Linear / Shadcn 風格按鈕變體。
    /// </summary>
    internal enum LinearButtonVariant
    {
        Primary,
        Secondary,
        Ghost
    }

    /// <summary>
    /// 具備 Hover / Press 平滑顏色插值動畫的幾何極簡按鈕。
    /// </summary>
    internal sealed class LinearButton : Control
    {
        private bool _isHovered;
        private bool _isPressed;
        private float _hoverProgress;
        private float _pressProgress;

        public LinearButtonVariant Variant { get; set; } = LinearButtonVariant.Secondary;
        public bool GlassBackdrop { get; set; }

        public LinearButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;
            ForeColor = TokyoNightTheme.TextPrimary;
            Font = TokyoNightTheme.UiFontBold;
            Cursor = Cursors.Hand;
            Size = new Size(80, 32);
        }

        /// <summary>
        /// 推進按鈕動畫狀態，回傳是否需要重繪。
        /// </summary>
        public bool StepAnimation(float dt)
        {
            float targetHover = _isHovered ? 1f : 0f;
            float targetPress = _isPressed ? 1f : 0f;
            float speed = Math.Clamp(dt * 14f, 0f, 1f);

            float nextHover = TokyoNightTheme.Lerp(_hoverProgress, targetHover, speed);
            float nextPress = TokyoNightTheme.Lerp(_pressProgress, targetPress, Math.Clamp(dt * 20f, 0f, 1f));

            if (MathF.Abs(nextHover - targetHover) < 0.005f) nextHover = targetHover;
            if (MathF.Abs(nextPress - targetPress) < 0.005f) nextPress = targetPress;

            bool changed = nextHover != _hoverProgress || nextPress != _pressProgress;
            _hoverProgress = nextHover;
            _pressProgress = nextPress;

            if (changed)
            {
                Invalidate();
            }

            return changed;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Focus();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = false;
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent is FractalCanvas canvas)
            {
                canvas.DrawBackdropForOverlay(e.Graphics, Bounds);
            }
            else
            {
                base.OnPaintBackground(e);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float radius = TokyoNightTheme.ScaleF(this, 7f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using GraphicsPath path = TokyoNightTheme.CreateRoundedRect(rect, radius);

            Color bg;
            Color border;
            Color fg;

            switch (Variant)
            {
                case LinearButtonVariant.Primary:
                    bg = TokyoNightTheme.LerpColor(
                        TokyoNightTheme.AccentBlue,
                        TokyoNightTheme.AccentBlueHover,
                        _hoverProgress);
                    bg = TokyoNightTheme.LerpColor(bg, TokyoNightTheme.AccentBluePressed, _pressProgress);
                    border = bg;
                    fg = Color.FromArgb(20, 22, 32);
                    break;

                case LinearButtonVariant.Ghost:
                    bg = TokyoNightTheme.LerpColor(
                        Color.FromArgb(0, 41, 46, 66),
                        Color.FromArgb(190, 41, 46, 66),
                        _hoverProgress);
                    bg = TokyoNightTheme.LerpColor(bg, Color.FromArgb(230, 52, 59, 88), _pressProgress);
                    border = TokyoNightTheme.LerpColor(
                        Color.FromArgb(0, 52, 59, 88),
                        TokyoNightTheme.BorderSubtle,
                        _hoverProgress);
                    fg = TokyoNightTheme.LerpColor(
                        TokyoNightTheme.TextSecondary,
                        TokyoNightTheme.TextPrimary,
                        _hoverProgress);
                    break;

                default: // Secondary
                    bg = TokyoNightTheme.LerpColor(
                        TokyoNightTheme.SurfaceElevated,
                        TokyoNightTheme.SurfaceHover,
                        _hoverProgress);
                    bg = TokyoNightTheme.LerpColor(bg, TokyoNightTheme.BorderSubtle, _pressProgress);
                    if (GlassBackdrop)
                    {
                        bg = Color.FromArgb(228, bg);
                    }
                    border = TokyoNightTheme.LerpColor(
                        TokyoNightTheme.Border,
                        TokyoNightTheme.BorderSubtle,
                        _hoverProgress);
                    fg = TokyoNightTheme.TextPrimary;
                    break;
            }

            if (bg.A > 0)
            {
                using var fillBrush = new SolidBrush(bg);
                g.FillPath(fillBrush, path);
            }

            if (border.A > 0)
            {
                using var borderPen = new Pen(border, 1f);
                g.DrawPath(borderPen, path);
            }

            TextFormatFlags flags =
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix;

            int padX = TokyoNightTheme.Scale(this, 6);
            Rectangle textRect = new Rectangle(padX, 0, Math.Max(1, Width - padX * 2), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);
        }
    }

    /// <summary>
    /// 內嵌無邊框 TextBox 的 Linear 圓角輸入框，支援 Focus 高亮與驗證錯誤閃紅動畫。
    /// </summary>
    internal sealed class LinearInputBox : Control
    {
        private readonly TextBox _innerBox;
        private float _focusProgress;
        private float _errorProgress;
        private bool _isFocused;

        public string PrefixText { get; set; } = "ITER";

        public string InputText
        {
            get => _innerBox.Text;
            set => _innerBox.Text = value;
        }

        public TextBox InnerTextBox => _innerBox;

        public event EventHandler? SubmitRequested;

        public LinearInputBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;

            _innerBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = TokyoNightTheme.CanvasBg,
                ForeColor = TokyoNightTheme.TextPrimary,
                Font = TokyoNightTheme.MonoFont,
                TextAlign = HorizontalAlignment.Right,
                MaxLength = 6
            };

            _innerBox.GotFocus += (_, _) => _isFocused = true;
            _innerBox.LostFocus += (_, _) => _isFocused = false;
            _innerBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    SubmitRequested?.Invoke(this, EventArgs.Empty);
                }
            };

            Controls.Add(_innerBox);
            Size = new Size(134, 32);
            LayoutInnerBox();
        }

        public void TriggerErrorFlash()
        {
            _errorProgress = 1f;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            float targetFocus = _isFocused ? 1f : 0f;
            float nextFocus = TokyoNightTheme.Lerp(_focusProgress, targetFocus, Math.Clamp(dt * 14f, 0f, 1f));
            if (MathF.Abs(nextFocus - targetFocus) < 0.005f) nextFocus = targetFocus;

            float nextError = MathF.Max(0f, _errorProgress - dt * 2.4f);

            bool changed = nextFocus != _focusProgress || nextError != _errorProgress;
            _focusProgress = nextFocus;
            _errorProgress = nextError;

            if (changed)
            {
                Invalidate();
            }

            return changed;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInnerBox();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            LayoutInnerBox();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _innerBox.Focus();
        }

        private int MeasurePrefixAreaWidth()
        {
            int padX = TokyoNightTheme.Scale(this, 10);
            if (string.IsNullOrEmpty(PrefixText))
            {
                return padX;
            }

            Size prefixSize = TextRenderer.MeasureText(
                PrefixText,
                TokyoNightTheme.MonoFontSmall,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding);

            return padX + prefixSize.Width + TokyoNightTheme.Scale(this, 10);
        }

        private void LayoutInnerBox()
        {
            if (_innerBox == null)
            {
                return;
            }

            int prefixArea = MeasurePrefixAreaWidth();
            int padRight = TokyoNightTheme.Scale(this, 10);
            int boxWidth = Math.Max(20, Width - prefixArea - padRight);
            int boxHeight = _innerBox.PreferredHeight;
            int boxTop = Math.Max(2, (Height - boxHeight) / 2);
            _innerBox.SetBounds(prefixArea, boxTop, boxWidth, boxHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float radius = TokyoNightTheme.ScaleF(this, 7f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using GraphicsPath path = TokyoNightTheme.CreateRoundedRect(rect, radius);

            using var bgBrush = new SolidBrush(TokyoNightTheme.CanvasBg);
            g.FillPath(bgBrush, path);

            Color borderColor = TokyoNightTheme.LerpColor(
                TokyoNightTheme.Border,
                TokyoNightTheme.AccentBlue,
                _focusProgress);

            if (_errorProgress > 0f)
            {
                borderColor = TokyoNightTheme.LerpColor(borderColor, TokyoNightTheme.DangerRed, _errorProgress);
            }

            using var borderPen = new Pen(borderColor, _focusProgress > 0.5f || _errorProgress > 0.1f ? 1.25f : 1f);
            g.DrawPath(borderPen, path);

            if (!string.IsNullOrEmpty(PrefixText))
            {
                int padX = TokyoNightTheme.Scale(this, 10);
                int prefixWidth = Math.Max(1, MeasurePrefixAreaWidth() - padX);
                Rectangle prefixRect = new Rectangle(padX, 0, prefixWidth, Height);
                TextRenderer.DrawText(
                    g,
                    PrefixText,
                    TokyoNightTheme.MonoFontSmall,
                    prefixRect,
                    TokyoNightTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>
    /// 支援非同步影像淡入、框選放大補間、右鍵波紋準星與頂部載入流光的滿版雙緩衝畫布。
    /// </summary>
    internal sealed class FractalCanvas : Control
    {
        private Bitmap? _currentBmp;
        private Bitmap? _previousBmp;
        private float _fadeProgress = 1f;

        // 縮放補間動畫狀態
        private Bitmap? _zoomSnapshot;
        private Rectangle _zoomSourceRect;
        private float _zoomProgress = 1f;
        private bool _zoomAnimating;

        // 左鍵框選狀態
        private bool _isDragging;
        private Point _dragStart;
        private Point _dragEnd;

        // 右鍵探測準星與波紋動畫
        private Point? _probePoint;
        private bool _probeConvergent;
        private float _rippleTime;
        private bool _rippleActive;

        // 頂部載入流光條
        private bool _isRendering;
        private float _loadingPhase;

        public bool IsRendering
        {
            get => _isRendering;
            set
            {
                if (_isRendering != value)
                {
                    _isRendering = value;
                    if (!value) _loadingPhase = 0f;
                    Invalidate();
                }
            }
        }

        public event Action<Rectangle>? SelectionCompleted;
        public event Action<Point>? RightClickProbed;

        public FractalCanvas()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);

            BackColor = TokyoNightTheme.CanvasBg;
            Cursor = Cursors.Cross;
        }

        /// <summary>
        /// 更新最新渲染結果並啟動柔和淡入過渡。
        /// </summary>
        public void SetFractalBitmap(Bitmap bmp)
        {
            _previousBmp?.Dispose();
            _previousBmp = _currentBmp;
            _currentBmp = bmp;

            if (_previousBmp != null && _previousBmp.Size == _currentBmp.Size && !_zoomAnimating)
            {
                _fadeProgress = 0f;
            }
            else
            {
                _fadeProgress = 1f;
                _previousBmp?.Dispose();
                _previousBmp = null;
            }

            if (_zoomAnimating)
            {
                _zoomAnimating = false;
                _zoomSnapshot?.Dispose();
                _zoomSnapshot = null;
            }

            InvalidateCanvasAndOverlays();
        }

        /// <summary>
        /// 左鍵放大前啟動舊畫面的平滑縮放過渡補間。
        /// </summary>
        public void StartZoomTransition(Rectangle sourceRect)
        {
            if (_currentBmp == null || sourceRect.Width < 5 || sourceRect.Height < 5)
            {
                return;
            }

            _zoomSnapshot?.Dispose();
            _zoomSnapshot = (Bitmap)_currentBmp.Clone();
            _zoomSourceRect = sourceRect;
            _zoomProgress = 0f;
            _zoomAnimating = true;
            InvalidateCanvasAndOverlays();
        }

        /// <summary>
        /// 觸發右鍵點擊點的擴散波紋與準星標記。
        /// </summary>
        public void TriggerProbeRipple(Point location, bool isConvergent)
        {
            _probePoint = location;
            _probeConvergent = isConvergent;
            _rippleTime = 0f;
            _rippleActive = true;
            InvalidateCanvasAndOverlays();
        }

        /// <summary>
        /// 清除右鍵探測標記（於視角變更或重置時呼叫）。
        /// </summary>
        public void ClearProbe()
        {
            if (_probePoint.HasValue || _rippleActive)
            {
                _probePoint = null;
                _rippleActive = false;
                InvalidateCanvasAndOverlays();
            }
        }

        /// <summary>
        /// 供上層浮動工具欄繪製半透明毛玻璃背景，確保圓角邊緣與畫布無縫融合。
        /// </summary>
        public void DrawBackdropForOverlay(Graphics g, Rectangle overlayBoundsInCanvas)
        {
            using var bgBrush = new SolidBrush(TokyoNightTheme.CanvasBg);
            g.FillRectangle(bgBrush, new Rectangle(0, 0, overlayBoundsInCanvas.Width, overlayBoundsInCanvas.Height));

            GraphicsState state = g.Save();
            g.TranslateTransform(-overlayBoundsInCanvas.X, -overlayBoundsInCanvas.Y);
            DrawFractalLayer(g);
            g.Restore(state);
        }

        /// <summary>
        /// 推進畫布所有動畫（淡入、縮放轉場、探測波紋、頂部載入流光）。
        /// </summary>
        public bool StepAnimation(float dt)
        {
            bool changed = false;

            if (_fadeProgress < 1f)
            {
                _fadeProgress = MathF.Min(1f, _fadeProgress + dt / 0.18f);
                if (_fadeProgress >= 1f)
                {
                    _previousBmp?.Dispose();
                    _previousBmp = null;
                }
                changed = true;
            }

            if (_zoomAnimating)
            {
                _zoomProgress = MathF.Min(1f, _zoomProgress + dt / 0.22f);
                if (_zoomProgress >= 1f && !_isRendering)
                {
                    _zoomAnimating = false;
                    _zoomSnapshot?.Dispose();
                    _zoomSnapshot = null;
                }
                changed = true;
            }

            if (_rippleActive)
            {
                _rippleTime += dt;
                if (_rippleTime >= 0.7f)
                {
                    _rippleActive = false;
                }
                changed = true;
            }

            if (_isRendering)
            {
                _loadingPhase = (_loadingPhase + dt * 1.45f) % 1f;
                changed = true;
            }

            if (changed)
            {
                InvalidateCanvasAndOverlays();
            }

            return changed;
        }

        private void InvalidateCanvasAndOverlays()
        {
            Invalidate(false);
            foreach (Control child in Controls)
            {
                if (child.Visible)
                {
                    child.Invalidate(false);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                _dragStart = e.Location;
                _dragEnd = e.Location;
                Capture = true;
                Invalidate();
            }
            else if (e.Button == MouseButtons.Right)
            {
                RightClickProbed?.Invoke(e.Location);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                _dragEnd = new Point(
                    Math.Clamp(e.X, 0, Math.Max(0, Width - 1)),
                    Math.Clamp(e.Y, 0, Math.Max(0, Height - 1)));
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _isDragging)
            {
                _isDragging = false;
                Capture = false;
                Rectangle rect = GetDragRect();
                Invalidate();

                if (rect.Width >= 5 && rect.Height >= 5)
                {
                    SelectionCompleted?.Invoke(rect);
                }
            }
        }

        private Rectangle GetDragRect()
        {
            int x = Math.Min(_dragStart.X, _dragEnd.X);
            int y = Math.Min(_dragStart.Y, _dragEnd.Y);
            int w = Math.Abs(_dragEnd.X - _dragStart.X);
            int h = Math.Abs(_dragEnd.Y - _dragStart.Y);
            return new Rectangle(x, y, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            DrawFractalLayer(g);

            // 繪製左鍵幾何框選矩形
            if (_isDragging)
            {
                Rectangle rect = GetDragRect();
                if (rect.Width > 1 && rect.Height > 1)
                {
                    DrawSelectionOverlay(g, rect);
                }
            }

            // 繪製右鍵探測準星與波紋
            if (_probePoint.HasValue)
            {
                DrawProbeOverlay(g, _probePoint.Value);
            }

            // 繪製頂部 2px Linear 載入流光條
            if (_isRendering)
            {
                DrawTopProgressBar(g);
            }
        }

        private void DrawFractalLayer(Graphics g)
        {
            g.Clear(TokyoNightTheme.CanvasBg);

            if (_zoomAnimating && _zoomSnapshot != null)
            {
                float ease = TokyoNightTheme.EaseOutCubic(_zoomProgress);
                RectangleF full = new RectangleF(0, 0, Width, Height);
                RectangleF src = new RectangleF(
                    TokyoNightTheme.Lerp(0f, _zoomSourceRect.X, ease),
                    TokyoNightTheme.Lerp(0f, _zoomSourceRect.Y, ease),
                    MathF.Max(1f, TokyoNightTheme.Lerp(Width, _zoomSourceRect.Width, ease)),
                    MathF.Max(1f, TokyoNightTheme.Lerp(Height, _zoomSourceRect.Height, ease)));

                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(_zoomSnapshot, full, src, GraphicsUnit.Pixel);
                return;
            }

            if (_previousBmp != null && _fadeProgress < 1f)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(_previousBmp, 0, 0, Width, Height);

                if (_currentBmp != null)
                {
                    using var ia = new System.Drawing.Imaging.ImageAttributes();
                    var matrix = new System.Drawing.Imaging.ColorMatrix
                    {
                        Matrix33 = TokyoNightTheme.EaseOutCubic(_fadeProgress)
                    };
                    ia.SetColorMatrix(matrix);
                    g.DrawImage(
                        _currentBmp,
                        new Rectangle(0, 0, Width, Height),
                        0, 0, _currentBmp.Width, _currentBmp.Height,
                        GraphicsUnit.Pixel,
                        ia);
                }
                return;
            }

            if (_currentBmp != null)
            {
                g.InterpolationMode = _currentBmp.Size == ClientSize
                    ? InterpolationMode.NearestNeighbor
                    : InterpolationMode.Bilinear;
                g.DrawImage(_currentBmp, 0, 0, Width, Height);
            }
        }

        private static void DrawSelectionOverlay(Graphics g, Rectangle rect)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var fillBrush = new SolidBrush(Color.FromArgb(38, 122, 162, 247));
            g.FillRectangle(fillBrush, rect);

            using var borderPen = new Pen(TokyoNightTheme.AccentBlue, 1f);
            g.DrawRectangle(borderPen, rect);

            // 四角 L 型幾何角標
            int cornerLen = Math.Min(10, Math.Min(rect.Width, rect.Height) / 2);
            if (cornerLen >= 3)
            {
                using var cornerPen = new Pen(TokyoNightTheme.AccentBlueHover, 2f);
                // 左上
                g.DrawLine(cornerPen, rect.Left, rect.Top + cornerLen, rect.Left, rect.Top);
                g.DrawLine(cornerPen, rect.Left, rect.Top, rect.Left + cornerLen, rect.Top);
                // 右上
                g.DrawLine(cornerPen, rect.Right - cornerLen, rect.Top, rect.Right, rect.Top);
                g.DrawLine(cornerPen, rect.Right, rect.Top, rect.Right, rect.Top + cornerLen);
                // 左下
                g.DrawLine(cornerPen, rect.Left, rect.Bottom - cornerLen, rect.Left, rect.Bottom);
                g.DrawLine(cornerPen, rect.Left, rect.Bottom, rect.Left + cornerLen, rect.Bottom);
                // 右下
                g.DrawLine(cornerPen, rect.Right - cornerLen, rect.Bottom, rect.Right, rect.Bottom);
                g.DrawLine(cornerPen, rect.Right, rect.Bottom - cornerLen, rect.Right, rect.Bottom);
            }

            // 選取框右下角尺寸提示
            if (rect.Width > 48 && rect.Height > 24)
            {
                string sizeText = $"{rect.Width} × {rect.Height}";
                Size sz = TextRenderer.MeasureText(sizeText, TokyoNightTheme.MonoFontSmall);
                Rectangle pill = new Rectangle(rect.Right - sz.Width - 10, rect.Bottom - sz.Height - 6, sz.Width + 6, sz.Height + 2);
                using var pillBrush = new SolidBrush(Color.FromArgb(200, 22, 22, 30));
                using var pillPath = TokyoNightTheme.CreateRoundedRect(pill, 4f);
                g.FillPath(pillBrush, pillPath);
                TextRenderer.DrawText(g, sizeText, TokyoNightTheme.MonoFontSmall, pill, TokyoNightTheme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawProbeOverlay(Graphics g, Point pt)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color semanticColor = _probeConvergent ? TokyoNightTheme.SuccessGreen : TokyoNightTheme.DangerRed;

            // 雙層波紋擴散動畫
            if (_rippleActive)
            {
                DrawRippleRing(g, pt, semanticColor, _rippleTime / 0.58f, 32f);
                if (_rippleTime > 0.1f)
                {
                    DrawRippleRing(g, pt, semanticColor, (_rippleTime - 0.1f) / 0.6f, 46f);
                }
            }

            // 持續保留的極簡十字準星
            using var haloPen = new Pen(Color.FromArgb(140, 22, 22, 30), 3f);
            using var crossPen = new Pen(semanticColor, 1.5f);

            g.DrawLine(haloPen, pt.X - 8, pt.Y, pt.X - 3, pt.Y);
            g.DrawLine(haloPen, pt.X + 3, pt.Y, pt.X + 8, pt.Y);
            g.DrawLine(haloPen, pt.X, pt.Y - 8, pt.X, pt.Y - 3);
            g.DrawLine(haloPen, pt.X, pt.Y + 3, pt.X, pt.Y + 8);

            g.DrawLine(crossPen, pt.X - 8, pt.Y, pt.X - 3, pt.Y);
            g.DrawLine(crossPen, pt.X + 3, pt.Y, pt.X + 8, pt.Y);
            g.DrawLine(crossPen, pt.X, pt.Y - 8, pt.X, pt.Y - 3);
            g.DrawLine(crossPen, pt.X, pt.Y + 3, pt.X, pt.Y + 8);

            using var dotBrush = new SolidBrush(semanticColor);
            g.FillEllipse(dotBrush, pt.X - 2f, pt.Y - 2f, 4f, 4f);
        }

        private static void DrawRippleRing(Graphics g, Point center, Color color, float progress, float maxRadius)
        {
            if (progress < 0f || progress > 1f)
            {
                return;
            }

            float eased = TokyoNightTheme.EaseOutExpo(progress);
            float radius = 4f + eased * maxRadius;
            int alpha = (int)Math.Clamp((1f - progress) * 210f, 0f, 255f);

            using var pen = new Pen(Color.FromArgb(alpha, color), 1.5f);
            g.DrawEllipse(pen, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        }

        private void DrawTopProgressBar(Graphics g)
        {
            int barWidth = Math.Max(140, Width / 4);
            float travel = Width + barWidth;
            float x = -barWidth + travel * _loadingPhase;

            RectangleF barRect = new RectangleF(x, 0f, barWidth, 2.5f);
            using var brush = new LinearGradientBrush(
                barRect,
                Color.FromArgb(0, TokyoNightTheme.AccentBlue),
                Color.FromArgb(0, TokyoNightTheme.AccentPurple),
                LinearGradientMode.Horizontal);

            var blend = new ColorBlend(4)
            {
                Colors = new[]
                {
                    Color.FromArgb(0, TokyoNightTheme.AccentBlue),
                    TokyoNightTheme.AccentBlue,
                    TokyoNightTheme.AccentPurple,
                    Color.FromArgb(0, TokyoNightTheme.AccentPurple)
                },
                Positions = new[] { 0f, 0.35f, 0.65f, 1f }
            };
            brush.InterpolationColors = blend;
            g.FillRectangle(brush, barRect);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _currentBmp?.Dispose();
                _previousBmp?.Dispose();
                _zoomSnapshot?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 固定於左側、支援高 DPI 放大排版與平滑滑動收納的幾何極簡側邊面板。
    /// </summary>
    internal sealed class CollapsibleSidePanel : Panel
    {
        public const int LogicalWidth = 340;

        private readonly Label _lblTitle;
        private readonly Label _lblSubtitle;
        private readonly LinearButton _collapseBtn;

        // 卡片 1：疊代與渲染設定
        private readonly Label _lblSectionParams;
        private readonly Label _lblIterHint;
        private readonly LinearInputBox _iterInput;
        private readonly LinearButton _refreshBtn;
        private readonly LinearButton _resetBtn;
        private readonly LinearButton _paletteBtn;

        // 卡片 2：右鍵點位檢測
        private readonly Label _lblSectionProbe;
        private readonly Label _lblConvergenceStatus;
        private readonly Label _lblEscapeCaption;
        private readonly Label _lblEscapeIterations;
        private readonly Label _lblComplexCoord;

        // 卡片 3：視口資訊與操作指南
        private readonly Label _lblSectionViewport;
        private readonly Label _lblViewportMeta;
        private readonly Label _lblGuideOrError;

        private Rectangle _card1Rect;
        private Rectangle _card2Rect;
        private Rectangle _card3Rect;
        private Rectangle _escapeBoxRect;
        private Rectangle _progressTrackRect;
        private bool _layoutInitialized;

        // 左側滑動收納動畫狀態
        private bool _isExpanded = true;
        private float _slideProgress = 1f;

        // 邊框脈衝高亮動畫（右鍵檢測回饋）
        private Color _pulseColor = TokyoNightTheme.AccentBlue;
        private float _pulseAlpha;

        // 逃逸疊代次數數字滾動動畫 & 比例條
        private int _displayEscapeIter;
        private int _startEscapeIter;
        private int _targetEscapeIter;
        private int _maxIterForRatio = 500;
        private float _countAnimProgress = 1f;
        private bool _hasProbeResult;
        private bool _lastProbeConvergent;

        public bool IsExpanded => _isExpanded;
        public bool IsCollapsedFully => !_isExpanded && _slideProgress <= 0.01f;

        public event Action<string>? RefreshRequested;
        public event Action? PaletteCycleRequested;
        public event Action? ResetRequested;

        public CollapsibleSidePanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,
                true);

            BackColor = Color.Transparent;

            _lblTitle = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextPrimary,
                Font = TokyoNightTheme.TitleFont,
                Text = "星際漫遊"
            };

            _lblSubtitle = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextMuted,
                Font = TokyoNightTheme.MonoFontSmall,
                Text = "MANDELBROT SET"
            };

            _collapseBtn = new LinearButton
            {
                Text = "◂ 收合",
                Variant = LinearButtonVariant.Ghost,
                Font = TokyoNightTheme.UiFontBold
            };
            _collapseBtn.Click += (_, _) => Collapse();

            // 卡片 1 控制項
            _lblSectionParams = CreateSectionLabel("參數設定");
            _lblIterHint = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextSecondary,
                Font = TokyoNightTheme.UiFontSmall,
                Text = "最大疊代次數 (10 – 20000)"
            };

            _iterInput = new LinearInputBox
            {
                PrefixText = "ITER",
                InputText = "500"
            };
            _iterInput.SubmitRequested += (_, _) => RefreshRequested?.Invoke(_iterInput.InputText);

            _refreshBtn = new LinearButton
            {
                Text = "套用刷新",
                Variant = LinearButtonVariant.Primary
            };
            _refreshBtn.Click += (_, _) => RefreshRequested?.Invoke(_iterInput.InputText);

            _resetBtn = new LinearButton
            {
                Text = "重置視角",
                Variant = LinearButtonVariant.Secondary
            };
            _resetBtn.Click += (_, _) => ResetRequested?.Invoke();

            _paletteBtn = new LinearButton
            {
                Text = "配色：Tokyo Night",
                Variant = LinearButtonVariant.Secondary
            };
            _paletteBtn.Click += (_, _) => PaletteCycleRequested?.Invoke();

            // 卡片 2 控制項
            _lblSectionProbe = CreateSectionLabel("右鍵點位檢測");
            _lblConvergenceStatus = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextSecondary,
                Font = TokyoNightTheme.UiFontBold,
                Text = "○ 右鍵點擊畫布檢測該點"
            };

            _lblEscapeCaption = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextMuted,
                Font = TokyoNightTheme.UiFontSmall,
                Text = "逃逸疊代次數"
            };

            _lblEscapeIterations = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextPrimary,
                Font = TokyoNightTheme.MonoFontHero,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "--"
            };

            _lblComplexCoord = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextMuted,
                Font = TokyoNightTheme.MonoFontSmall,
                Text = "c = 待右鍵選取複數平面點位"
            };

            // 卡片 3 控制項
            _lblSectionViewport = CreateSectionLabel("視口資訊");
            _lblViewportMeta = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextSecondary,
                Font = TokyoNightTheme.MonoFontSmall,
                Text = "縮放倍率：1.00×\n渲染耗時：-- ms"
            };

            _lblGuideOrError = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.TextMuted,
                Font = TokyoNightTheme.UiFontSmall,
                Text = "左鍵拖曳：框選區域放大\n右鍵點擊：判斷收斂並輸出疊代次數"
            };

            Controls.AddRange(new Control[]
            {
                _lblTitle,
                _lblSubtitle,
                _collapseBtn,
                _lblSectionParams,
                _lblIterHint,
                _iterInput,
                _refreshBtn,
                _resetBtn,
                _paletteBtn,
                _lblSectionProbe,
                _lblConvergenceStatus,
                _lblEscapeCaption,
                _lblEscapeIterations,
                _lblComplexCoord,
                _lblSectionViewport,
                _lblViewportMeta,
                _lblGuideOrError
            });

            _layoutInitialized = true;
            Width = TokyoNightTheme.Scale(this, LogicalWidth);
            ApplyLayout();
        }

        private static Label CreateSectionLabel(string text)
        {
            return new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = TokyoNightTheme.AccentBlue,
                Font = TokyoNightTheme.SectionFont,
                Text = text
            };
        }

        private int S(int logicalPx) => TokyoNightTheme.Scale(this, logicalPx);
        private float SF(float logicalPx) => TokyoNightTheme.ScaleF(this, logicalPx);

        /// <summary>
        /// 同步貼齊父畫布左側高度與目前滑動位置，並套用高 DPI 排版。
        /// </summary>
        public void SyncToParent(int parentHeight)
        {
            int targetWidth = S(LogicalWidth);
            bool sizeChanged = Width != targetWidth || Height != parentHeight;
            if (sizeChanged)
            {
                SetBounds(Left, 0, targetWidth, Math.Max(1, parentHeight));
            }

            UpdateSlideBounds();
            ApplyLayout();
        }

        private void UpdateSlideBounds()
        {
            float eased = TokyoNightTheme.EaseOutCubic(_slideProgress);
            int targetLeft = -(int)Math.Round(Width * (1f - eased));
            if (Left != targetLeft)
            {
                Left = targetLeft;
            }

            bool shouldBeVisible = _slideProgress > 0.01f;
            if (Visible != shouldBeVisible)
            {
                Visible = shouldBeVisible;
            }
        }

        private void ApplyLayout()
        {
            if (!_layoutInitialized || Width <= 0)
            {
                return;
            }

            int pad = S(16);
            int innerW = Math.Max(120, Width - pad * 2);
            int cPad = S(14);
            int cW = Math.Max(80, innerW - cPad * 2);

            // 若視窗較矮，自動微幅壓縮垂直間距以確保 3 張卡片全部容納
            bool compact = Height > 0 && Height < S(660);
            int cardGap = compact ? S(8) : S(12);
            int rowGap = compact ? S(6) : S(8);

            // 標頭列
            int titleH = Math.Max(S(24), _lblTitle.Font.Height + S(2));
            int subH = Math.Max(S(16), _lblSubtitle.Font.Height + S(2));
            int btnCollapseW = S(84);
            int btnCollapseH = S(34);

            _lblTitle.SetBounds(pad, S(14), innerW - btnCollapseW - S(8), titleH);
            _lblSubtitle.SetBounds(pad, _lblTitle.Bottom + S(2), innerW - btnCollapseW - S(8), subH);
            _collapseBtn.SetBounds(Width - pad - btnCollapseW, S(16), btnCollapseW, btnCollapseH);

            int y = Math.Max(_lblSubtitle.Bottom, _collapseBtn.Bottom) + (compact ? S(10) : S(14));

            // 卡片 1：參數設定
            int card1Top = y;
            int cy = card1Top + cPad;
            int secH1 = Math.Max(S(20), _lblSectionParams.Font.Height + S(2));
            _lblSectionParams.SetBounds(pad + cPad, cy, cW, secH1);
            cy += secH1 + rowGap;

            int hintH = Math.Max(S(18), _lblIterHint.Font.Height + S(2));
            _lblIterHint.SetBounds(pad + cPad, cy, cW, hintH);
            cy += hintH + S(4);

            int inputH = S(38);
            _iterInput.SetBounds(pad + cPad, cy, cW, inputH);
            cy += inputH + rowGap + S(2);

            int btnGap = S(10);
            int halfW = (cW - btnGap) / 2;
            int btnH = S(38);
            _refreshBtn.SetBounds(pad + cPad, cy, halfW, btnH);
            _resetBtn.SetBounds(pad + cPad + halfW + btnGap, cy, cW - halfW - btnGap, btnH);
            cy += btnH + rowGap;

            int paletteH = S(36);
            _paletteBtn.SetBounds(pad + cPad, cy, cW, paletteH);
            cy += paletteH + cPad;

            _card1Rect = new Rectangle(pad, card1Top, innerW, cy - card1Top);

            // 卡片 2：右鍵點位檢測
            int card2Top = _card1Rect.Bottom + cardGap;
            cy = card2Top + cPad;
            int secH2 = Math.Max(S(20), _lblSectionProbe.Font.Height + S(2));
            _lblSectionProbe.SetBounds(pad + cPad, cy, cW, secH2);
            cy += secH2 + rowGap;

            int statusH = Math.Max(S(22), _lblConvergenceStatus.Font.Height + S(4));
            _lblConvergenceStatus.SetBounds(pad + cPad, cy, cW, statusH);
            cy += statusH + rowGap;

            // 深色逃逸次數數值盒
            int boxPadX = S(12);
            int boxPadY = S(10);
            int capH = Math.Max(S(16), _lblEscapeCaption.Font.Height + S(2));
            int heroH = Math.Max(S(32), _lblEscapeIterations.Font.Height + S(4));
            int barH = S(5);
            int boxH = boxPadY * 2 + capH + S(2) + heroH + S(6) + barH;

            _escapeBoxRect = new Rectangle(pad + cPad, cy, cW, boxH);
            _lblEscapeCaption.SetBounds(_escapeBoxRect.X + boxPadX, _escapeBoxRect.Y + boxPadY, cW - boxPadX * 2, capH);
            _lblEscapeIterations.SetBounds(_escapeBoxRect.X + boxPadX, _lblEscapeCaption.Bottom + S(2), cW - boxPadX * 2, heroH);
            _progressTrackRect = new Rectangle(_escapeBoxRect.X + boxPadX, _lblEscapeIterations.Bottom + S(6), cW - boxPadX * 2, barH);
            cy = _escapeBoxRect.Bottom + rowGap;

            int coordH = Math.Max(S(20), _lblComplexCoord.Font.Height + S(4));
            _lblComplexCoord.SetBounds(pad + cPad, cy, cW, coordH);
            cy += coordH + cPad;

            _card2Rect = new Rectangle(pad, card2Top, innerW, cy - card2Top);

            // 卡片 3：視口資訊與操作指南
            int card3Top = _card2Rect.Bottom + cardGap;
            cy = card3Top + cPad;
            int secH3 = Math.Max(S(20), _lblSectionViewport.Font.Height + S(2));
            _lblSectionViewport.SetBounds(pad + cPad, cy, cW, secH3);
            cy += secH3 + rowGap;

            int metaH = _lblViewportMeta.Font.Height * 3 + S(6);
            _lblViewportMeta.SetBounds(pad + cPad, cy, cW, metaH);
            cy += metaH + rowGap;

            int guideH = _lblGuideOrError.Font.Height * 2 + S(6);
            _lblGuideOrError.SetBounds(pad + cPad, cy, cW, guideH);
            cy += guideH + cPad;

            _card3Rect = new Rectangle(pad, card3Top, innerW, cy - card3Top);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyLayout();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            if (Parent != null)
            {
                SyncToParent(Parent.Height);
            }
            else
            {
                ApplyLayout();
            }
        }

        public void Expand()
        {
            _isExpanded = true;
            Visible = true;
            BringToFront();
        }

        public void Collapse()
        {
            _isExpanded = false;
        }

        public void SetPaletteLabel(string text)
        {
            _paletteBtn.Text = text;
        }

        public void SetIterationInput(int value)
        {
            _iterInput.InputText = value.ToString();
        }

        public void TriggerInvalidIterationFeedback()
        {
            _iterInput.TriggerErrorFlash();
            _lblGuideOrError.ForeColor = TokyoNightTheme.DangerRed;
            _lblGuideOrError.Text = "輸入無效：請輸入 10 至 20000 的正整數\n按 Enter 或點擊「套用刷新」重繪";
        }

        public void UpdateViewportMeta(ComplexViewport viewport, long renderMs)
        {
            double zoomFactor = viewport.GetZoomFactor();
            string zoomText = zoomFactor >= 1000 ? $"{zoomFactor:E2}×" : $"{zoomFactor:F2}×";
            _lblViewportMeta.Text =
                $"倍率：{zoomText}  ·  耗時：{renderMs} ms\n" +
                $"Re：[{viewport.XMin:F4}, {viewport.XMax:F4}]\n" +
                $"Im：[{viewport.YMin:F4}, {viewport.YMax:F4}]";

            _lblGuideOrError.ForeColor = TokyoNightTheme.TextMuted;
            _lblGuideOrError.Text = "左鍵拖曳：框選區域放大\n右鍵點擊：判斷收斂並輸出疊代次數";
        }

        /// <summary>
        /// 更新右鍵檢測結果至收斂狀態與逃逸疊代次數 Label，並觸發面板展開、數字滾動與脈衝高亮動畫。
        /// </summary>
        public void ShowProbeResult(double real, double imag, int iterations, int maxIterations, bool isConvergent)
        {
            Expand();

            _hasProbeResult = true;
            _lastProbeConvergent = isConvergent;
            _maxIterForRatio = Math.Max(1, maxIterations);

            if (isConvergent)
            {
                _lblConvergenceStatus.ForeColor = TokyoNightTheme.SuccessGreen;
                _lblConvergenceStatus.Text = "● 屬於曼德博集合（收斂）";
                _lblEscapeCaption.Text = $"逃逸疊代次數（收斂回傳上限 {maxIterations}）";
                _lblEscapeIterations.ForeColor = TokyoNightTheme.SuccessGreen;
                _pulseColor = TokyoNightTheme.SuccessGreen;
            }
            else
            {
                _lblConvergenceStatus.ForeColor = TokyoNightTheme.DangerRed;
                _lblConvergenceStatus.Text = "● 不屬於曼德博集合（發散）";
                _lblEscapeCaption.Text = $"逃逸疊代次數（最大上限 {maxIterations}）";
                _lblEscapeIterations.ForeColor = TokyoNightTheme.DangerRed;
                _pulseColor = TokyoNightTheme.DangerRed;
            }

            string sign = imag >= 0 ? "+" : "-";
            _lblComplexCoord.ForeColor = TokyoNightTheme.TextSecondary;
            _lblComplexCoord.Text = $"c = {real:F6} {sign} {Math.Abs(imag):F6}i";

            // 啟動逃逸疊代次數 Label 數字滾動動畫
            _startEscapeIter = 0;
            _targetEscapeIter = iterations;
            _displayEscapeIter = 0;
            _countAnimProgress = 0f;
            _lblEscapeIterations.Text = "0";

            _pulseAlpha = 1f;
            Invalidate();
        }

        public void ResetProbeDisplay()
        {
            _hasProbeResult = false;
            _countAnimProgress = 1f;
            _lblConvergenceStatus.ForeColor = TokyoNightTheme.TextSecondary;
            _lblConvergenceStatus.Text = "○ 右鍵點擊畫布檢測該點";
            _lblComplexCoord.ForeColor = TokyoNightTheme.TextMuted;
            _lblComplexCoord.Text = "c = 待右鍵選取複數平面點位";
            _lblEscapeCaption.Text = "逃逸疊代次數";
            _lblEscapeIterations.ForeColor = TokyoNightTheme.TextPrimary;
            _lblEscapeIterations.Text = "--";
            Invalidate();
        }

        /// <summary>
        /// 推進面板內所有互動控制項、左側滑動收納、脈衝與數字滾動動畫。
        /// </summary>
        public bool StepAnimation(float dt)
        {
            bool changed = false;

            changed |= _collapseBtn.StepAnimation(dt);
            changed |= _iterInput.StepAnimation(dt);
            changed |= _refreshBtn.StepAnimation(dt);
            changed |= _resetBtn.StepAnimation(dt);
            changed |= _paletteBtn.StepAnimation(dt);

            // 左側面板滑動展開/收納動畫
            float targetSlide = _isExpanded ? 1f : 0f;
            float nextSlide = TokyoNightTheme.Lerp(_slideProgress, targetSlide, Math.Clamp(dt * 12f, 0f, 1f));
            if (MathF.Abs(nextSlide - targetSlide) < 0.004f)
            {
                nextSlide = targetSlide;
            }

            if (nextSlide != _slideProgress)
            {
                _slideProgress = nextSlide;
                UpdateSlideBounds();
                Invalidate(false);
                changed = true;
            }

            // 邊框脈衝高亮淡出
            if (_pulseAlpha > 0f)
            {
                _pulseAlpha = MathF.Max(0f, _pulseAlpha - dt * 1.9f);
                Invalidate(false);
                changed = true;
            }

            // 逃逸疊代次數數字滾動遞增動畫
            if (_countAnimProgress < 1f)
            {
                _countAnimProgress = MathF.Min(1f, _countAnimProgress + dt / 0.24f);
                float eased = TokyoNightTheme.EaseOutCubic(_countAnimProgress);
                int nextVal = (int)Math.Round(TokyoNightTheme.Lerp(_startEscapeIter, _targetEscapeIter, eased));
                if (nextVal != _displayEscapeIter || _countAnimProgress >= 1f)
                {
                    _displayEscapeIter = _countAnimProgress >= 1f ? _targetEscapeIter : nextVal;
                    _lblEscapeIterations.Text = _displayEscapeIter.ToString();
                }
                Invalidate(false);
                changed = true;
            }

            return changed;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent is FractalCanvas canvas)
            {
                canvas.DrawBackdropForOverlay(e.Graphics, Bounds);
            }
            else
            {
                e.Graphics.Clear(TokyoNightTheme.CanvasBg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 半透明深色玻璃底板
            using (var glassBrush = new SolidBrush(Color.FromArgb(234, 22, 22, 30)))
            {
                g.FillRectangle(glassBrush, ClientRectangle);
            }

            // 右側 1px 細邊線（搭配脈衝高亮）
            Color sideLineColor = TokyoNightTheme.LerpColor(TokyoNightTheme.Border, _pulseColor, _pulseAlpha * 0.7f);
            using (var sidePen = new Pen(sideLineColor, 1f))
            {
                g.DrawLine(sidePen, Width - 1f, 0f, Width - 1f, Height);
            }

            float cardRadius = SF(8f);
            DrawSectionCard(g, _card1Rect, cardRadius, TokyoNightTheme.Border);

            Color card2Border = TokyoNightTheme.LerpColor(TokyoNightTheme.Border, _pulseColor, _pulseAlpha);
            DrawSectionCard(g, _card2Rect, cardRadius, card2Border, _pulseAlpha > 0.15f ? 1.35f : 1f);

            DrawSectionCard(g, _card3Rect, cardRadius, TokyoNightTheme.Border);

            // 卡片 2 內嵌深色逃逸次數盒與比例進度條
            if (_escapeBoxRect.Width > 0 && _escapeBoxRect.Height > 0)
            {
                using var boxPath = TokyoNightTheme.CreateRoundedRect(_escapeBoxRect, SF(7f));
                using var boxBrush = new SolidBrush(TokyoNightTheme.CanvasBg);
                using var boxPen = new Pen(TokyoNightTheme.Border, 1f);
                g.FillPath(boxBrush, boxPath);
                g.DrawPath(boxPen, boxPath);
            }

            if (_progressTrackRect.Width > 0 && _progressTrackRect.Height > 0)
            {
                float barRadius = _progressTrackRect.Height * 0.5f;
                using var trackPath = TokyoNightTheme.CreateRoundedRect(_progressTrackRect, barRadius);
                using var trackBrush = new SolidBrush(TokyoNightTheme.SurfaceHover);
                g.FillPath(trackBrush, trackPath);

                if (_hasProbeResult)
                {
                    float ratio = Math.Clamp((float)_displayEscapeIter / Math.Max(1, _maxIterForRatio), 0.04f, 1f);
                    RectangleF fillRect = new RectangleF(
                        _progressTrackRect.X,
                        _progressTrackRect.Y,
                        MathF.Max(_progressTrackRect.Height, _progressTrackRect.Width * ratio),
                        _progressTrackRect.Height);

                    Color barColor = _lastProbeConvergent ? TokyoNightTheme.SuccessGreen : TokyoNightTheme.DangerRed;
                    using var fillPath = TokyoNightTheme.CreateRoundedRect(fillRect, barRadius);
                    using var fillBrush = new SolidBrush(barColor);
                    g.FillPath(fillBrush, fillPath);
                }
            }
        }

        private static void DrawSectionCard(Graphics g, Rectangle rect, float radius, Color borderColor, float borderWidth = 1f)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            RectangleF rf = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f);
            using var path = TokyoNightTheme.CreateRoundedRect(rf, radius);
            using var fillBrush = new SolidBrush(Color.FromArgb(208, 31, 35, 53));
            using var borderPen = new Pen(borderColor, borderWidth);
            g.FillPath(fillBrush, path);
            g.DrawPath(borderPen, path);
        }
    }
}
