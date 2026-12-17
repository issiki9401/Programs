using System.Drawing.Drawing2D;
using System.Drawing.Text;
using gravity.Theme;

namespace gravity.Controls
{
    /// <summary>
    /// 可由主模擬計時器驅動微互動動畫的控制項介面。
    /// </summary>
    internal interface IAnimatableControl
    {
        void StepAnimation(float dt);
    }

    internal enum LinearButtonVariant
    {
        Secondary,
        Primary,
        Accent,
        Danger
    }

    internal readonly record struct SectionCardDef(Rectangle Bounds, string Title);

    /// <summary>
    /// 類圖一風格的左側懸浮實色側邊欄面板（外層容器包覆多張實色圓角分組卡片，支援 DPI 同步與捲動）。
    /// </summary>
    internal sealed class FloatingSidebarPanel : Panel, IAnimatableControl
    {
        private readonly List<(Control Child, int BaseY)> _scrollableChildren = new();
        private int _scrollY;
        private int _headerHeight;

        public string HeaderTitle { get; set; } = "重力模擬";
        public SectionCardDef[] SectionCards { get; set; } = Array.Empty<SectionCardDef>();
        public int TotalContentHeight { get; set; }

        public FloatingSidebarPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.SidebarBg;
            DoubleBuffered = true;
            Padding = new Padding(0);
            _headerHeight = TokyoNightTheme.S(58);
        }

        public void SyncHeaderHeight()
        {
            _headerHeight = TokyoNightTheme.S(58);
        }

        public void RegisterScrollableChild(Control child, int baseY)
        {
            _scrollableChildren.Add((child, baseY));
            child.Top = baseY - _scrollY;
        }

        public void ClearScrollableChildren()
        {
            _scrollableChildren.Clear();
            _scrollY = 0;
        }

        public void ApplyScrollBounds()
        {
            int maxScroll = Math.Max(0, TotalContentHeight - Height);
            _scrollY = Math.Clamp(_scrollY, 0, maxScroll);
            foreach (var (child, baseY) in _scrollableChildren)
            {
                child.Top = baseY - _scrollY;
                // 避免捲動進入 Header 區域造成視覺重疊
                bool insideBody = child.Bottom > _headerHeight + TokyoNightTheme.S(4) && child.Top < Height - TokyoNightTheme.S(4);
                child.Visible = insideBody;
            }
            Invalidate();
        }

        public void StepAnimation(float dt)
        {
            // 保留介面供外部統一推進，面板目前採純實色幾何設計無須高頻重繪
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int maxScroll = Math.Max(0, TotalContentHeight - Height);
            if (maxScroll <= 0) return;

            _scrollY = Math.Clamp(_scrollY - Math.Sign(e.Delta) * TokyoNightTheme.S(28), 0, maxScroll);
            ApplyScrollBounds();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRoundedRegion();
            ApplyScrollBounds();
        }

        private void UpdateRoundedRegion()
        {
            if (Width <= 2 || Height <= 2) return;
            using GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(
                new RectangleF(0f, 0f, Width, Height),
                TokyoNightTheme.Sf(14f));
            Region? oldRegion = Region;
            Region = new Region(path);
            oldRegion?.Dispose();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(TokyoNightTheme.SidebarBg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float radius = TokyoNightTheme.Sf(13.5f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath panelPath = TokyoNightTheme.CreateRoundedRectPath(rect, radius))
            using (SolidBrush bgBrush = new SolidBrush(TokyoNightTheme.SidebarBg))
            using (Pen borderPen = new Pen(TokyoNightTheme.Border, 1f))
            {
                g.FillPath(bgBrush, panelPath);
                g.DrawPath(borderPen, panelPath);
            }

            // 繪製內層圓角分組卡片（限制在 Header 下方裁切區避免捲動時溢出）
            RectangleF bodyClip = new RectangleF(1f, _headerHeight + 1f, Width - 2f, Math.Max(0f, Height - _headerHeight - 2f));
            g.SetClip(bodyClip);
            DrawSectionCards(g);
            g.ResetClip();

            // 最後繪製頂部 Header（確保置頂覆蓋）
            DrawHeader(g);

            // 重繪外框線以確保 Header 交界完整
            using (GraphicsPath outerBorderPath = TokyoNightTheme.CreateRoundedRectPath(rect, radius))
            using (Pen outerBorderPen = new Pen(TokyoNightTheme.Border, 1f))
            {
                g.DrawPath(outerBorderPen, outerBorderPath);
            }
        }

        private void DrawHeader(Graphics g)
        {
            using (SolidBrush headerBg = new SolidBrush(TokyoNightTheme.SidebarBg))
            {
                g.FillRectangle(headerBg, 1f, 1f, Width - 2f, _headerHeight - 1f);
            }

            float pad = TokyoNightTheme.Sf(14f);
            float iconSize = TokyoNightTheme.Sf(30f);
            float iconY = (_headerHeight - iconSize) * 0.5f;
            RectangleF iconRect = new RectangleF(pad, iconY, iconSize, iconSize);

            using (GraphicsPath iconPath = TokyoNightTheme.CreateRoundedRectPath(iconRect, TokyoNightTheme.Sf(8f)))
            using (LinearGradientBrush iconGrad = new LinearGradientBrush(
                iconRect,
                Color.FromArgb(62, TokyoNightTheme.Blue),
                Color.FromArgb(62, TokyoNightTheme.Purple),
                45f))
            using (Pen iconBorder = new Pen(Color.FromArgb(145, TokyoNightTheme.Blue), 1f))
            {
                g.FillPath(iconGrad, iconPath);
                g.DrawPath(iconBorder, iconPath);
            }

            // 幾何軌道徽章圖示
            float cx = iconRect.X + iconSize * 0.5f;
            float cy = iconRect.Y + iconSize * 0.5f;
            float orbitR = iconSize * 0.30f;
            using (Pen orbitPen = new Pen(TokyoNightTheme.Cyan, TokyoNightTheme.Sf(1.4f)))
            using (SolidBrush coreDot = new SolidBrush(TokyoNightTheme.TextPrimary))
            using (SolidBrush satDot = new SolidBrush(TokyoNightTheme.Purple))
            {
                g.DrawEllipse(orbitPen, cx - orbitR, cy - orbitR, orbitR * 2f, orbitR * 2f);
                float cDot = TokyoNightTheme.Sf(4.5f);
                float sDot = TokyoNightTheme.Sf(4f);
                g.FillEllipse(coreDot, cx - cDot * 0.5f, cy - cDot * 0.5f, cDot, cDot);
                g.FillEllipse(satDot, cx + orbitR * 0.55f - sDot * 0.5f, cy - orbitR * 0.72f - sDot * 0.5f, sDot, sDot);
            }

            // 單行清晰主標題
            float titleX = iconRect.Right + TokyoNightTheme.Sf(10f);
            RectangleF titleRect = new RectangleF(titleX, 0f, Width - titleX - TokyoNightTheme.Sf(50f), _headerHeight);
            using (Font titleFont = TokyoNightTheme.CreateTitleFont())
            using (SolidBrush titleBrush = new SolidBrush(TokyoNightTheme.TextPrimary))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(HeaderTitle, titleFont, titleBrush, titleRect, sf);
            }

            // Header 下緣分隔線
            using (Pen sepPen = new Pen(TokyoNightTheme.Border, 1f))
            {
                g.DrawLine(sepPen, 1f, _headerHeight, Width - 1f, _headerHeight);
            }
        }

        private void DrawSectionCards(Graphics g)
        {
            float cardRadius = TokyoNightTheme.Sf(12f);
            float titlePadX = TokyoNightTheme.Sf(14f);
            float titlePadY = TokyoNightTheme.Sf(12f);
            float titleH = TokyoNightTheme.Sf(24f);

            using (Font secFont = TokyoNightTheme.CreateSectionFont())
            using (SolidBrush secBrush = new SolidBrush(TokyoNightTheme.TextPrimary))
            using (SolidBrush cardBg = new SolidBrush(TokyoNightTheme.CardBg))
            using (Pen cardBorder = new Pen(TokyoNightTheme.Border, 1f))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                foreach (SectionCardDef card in SectionCards)
                {
                    RectangleF r = new RectangleF(
                        card.Bounds.X,
                        card.Bounds.Y - _scrollY,
                        card.Bounds.Width,
                        card.Bounds.Height);

                    using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(r, cardRadius))
                    {
                        g.FillPath(cardBg, path);
                        g.DrawPath(cardBorder, path);
                    }

                    RectangleF titleRect = new RectangleF(r.X + titlePadX, r.Y + titlePadY, r.Width - titlePadX * 2f, titleH);
                    g.DrawString(card.Title, secFont, secBrush, titleRect, sf);
                }
            }
        }
    }

    /// <summary>
    /// 左側工具欄收合後，停靠於左上角的極簡實色懸浮膠囊按鈕（點擊展開側邊欄）。
    /// </summary>
    internal sealed class CollapsedSidebarPill : Control, IAnimatableControl
    {
        private float _hoverT;
        private float _pressT;
        private bool _isHovered;
        private bool _isPressed;

        public CollapsedSidebarPill()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.SidebarBg;
            Size = new Size(TokyoNightTheme.S(142), TokyoNightTheme.S(42));
            Cursor = Cursors.Hand;
        }

        public void StepAnimation(float dt)
        {
            float targetHover = _isHovered ? 1f : 0f;
            float targetPress = _isPressed ? 1f : 0f;
            float nextHover = MoveTowards(_hoverT, targetHover, dt * 10f);
            float nextPress = MoveTowards(_pressT, targetPress, dt * 16f);

            if (Math.Abs(nextHover - _hoverT) > 0.001f || Math.Abs(nextPress - _pressT) > 0.001f)
            {
                _hoverT = nextHover;
                _pressT = nextPress;
                Invalidate();
            }
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width <= 2 || Height <= 2) return;
            using GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(
                new RectangleF(0f, 0f, Width, Height),
                TokyoNightTheme.Sf(12f));
            Region? oldRegion = Region;
            Region = new Region(path);
            oldRegion?.Dispose();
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
            _isPressed = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) _isPressed = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) _isPressed = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(TokyoNightTheme.SidebarBg);

            float inset = _pressT * 0.6f;
            RectangleF rect = new RectangleF(0.5f + inset, 0.5f + inset, Width - 1.5f - inset * 2f, Height - 1.5f - inset * 2f);
            Color fill = TokyoNightTheme.LerpColor(TokyoNightTheme.SidebarBg, TokyoNightTheme.CardBg, _hoverT);
            Color border = TokyoNightTheme.LerpColor(TokyoNightTheme.Border, TokyoNightTheme.Blue, _hoverT * 0.85f);

            using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(rect, TokyoNightTheme.Sf(11.5f)))
            using (SolidBrush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // 左側小圓角幾何徽章
            float iconSize = TokyoNightTheme.Sf(22f);
            float iconX = TokyoNightTheme.Sf(10f);
            float iconY = (Height - iconSize) * 0.5f;
            RectangleF iconRect = new RectangleF(iconX, iconY, iconSize, iconSize);
            using (GraphicsPath iPath = TokyoNightTheme.CreateRoundedRectPath(iconRect, TokyoNightTheme.Sf(6f)))
            using (SolidBrush iFill = new SolidBrush(Color.FromArgb(65, TokyoNightTheme.Blue)))
            using (Pen iBorder = new Pen(Color.FromArgb(145, TokyoNightTheme.Blue), 1f))
            using (Pen orbitPen = new Pen(TokyoNightTheme.Cyan, 1.2f))
            {
                g.FillPath(iFill, iPath);
                g.DrawPath(iBorder, iPath);
                float r = iconSize * 0.28f;
                g.DrawEllipse(orbitPen, iconX + iconSize * 0.5f - r, iconY + iconSize * 0.5f - r, r * 2f, r * 2f);
            }

            // 標籤文字
            Color textColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.TextPrimary, _hoverT);
            using (Font font = TokyoNightTheme.CreateControlFont(true))
            using (SolidBrush textBrush = new SolidBrush(textColor))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                float textX = iconRect.Right + TokyoNightTheme.Sf(8f);
                g.DrawString("控制面板", font, textBrush, new RectangleF(textX, 0f, Width - textX - TokyoNightTheme.Sf(26f), Height), sf);
            }

            // 右側單線展開箭頭 ›
            float ax = Width - TokyoNightTheme.Sf(16f);
            float ay = Height * 0.5f;
            float arm = TokyoNightTheme.Sf(4.5f);
            Color arrowColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextMuted, TokyoNightTheme.Blue, _hoverT);
            using (Pen arrowPen = new Pen(arrowColor, TokyoNightTheme.Sf(1.8f)))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;
                PointF[] pts =
                {
                    new PointF(ax - arm * 0.5f, ay - arm),
                    new PointF(ax + arm * 0.5f, ay),
                    new PointF(ax - arm * 0.5f, ay + arm)
                };
                g.DrawLines(arrowPen, pts);
            }
        }
    }

    /// <summary>
    /// 致敬圖一的幾何細滑桿控制項：上排左標籤＋右深底膠囊數值框，下排漸層軌道＋白色圓滑塊。
    /// </summary>
    internal sealed class LinearSlider : Control, IAnimatableControl
    {
        private float _value;
        private float _hoverT;
        private float _dragT;
        private bool _isHovered;
        private bool _isDragging;

        public event EventHandler? ValueChanged;

        public string LabelText { get; set; } = "數值";
        public string DisplayBadgeText { get; set; } = "0";
        public float Minimum { get; set; } = 0f;
        public float Maximum { get; set; } = 20f;
        public Color BackSurfaceColor { get; set; } = TokyoNightTheme.CardBg;

        public float Value
        {
            get => _value;
            set
            {
                float clamped = Math.Clamp(value, Minimum, Maximum);
                if (Math.Abs(_value - clamped) > 0.0001f)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public LinearSlider()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.CardBg;
            Font = TokyoNightTheme.CreateControlFont(false);
            Size = new Size(TokyoNightTheme.S(248), TokyoNightTheme.S(54));
            Cursor = Cursors.Hand;
        }

        public void StepAnimation(float dt)
        {
            float targetHover = (_isHovered || _isDragging) ? 1f : 0f;
            float targetDrag = _isDragging ? 1f : 0f;
            float nextHover = MoveTowards(_hoverT, targetHover, dt * 12f);
            float nextDrag = MoveTowards(_dragT, targetDrag, dt * 14f);

            if (Math.Abs(nextHover - _hoverT) > 0.001f || Math.Abs(nextDrag - _dragT) > 0.001f)
            {
                _hoverT = nextHover;
                _dragT = nextDrag;
                Invalidate();
            }
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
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
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                Capture = true;
                UpdateValueFromMouse(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                UpdateValueFromMouse(e.X);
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

        private void UpdateValueFromMouse(int mouseX)
        {
            float pad = TokyoNightTheme.Sf(8f);
            float trackW = Math.Max(10f, Width - pad * 2f);
            float t = Math.Clamp((mouseX - pad) / trackW, 0f, 1f);
            float raw = Minimum + (Maximum - Minimum) * t;
            float snapped = MathF.Round(raw * 10f) * 0.1f;

            if (Math.Abs(snapped - _value) > 0.0001f)
            {
                _value = snapped;
                ValueChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackSurfaceColor);

            float topRowH = TokyoNightTheme.Sf(26f);

            // 上排左側標籤
            using (SolidBrush labelBrush = new SolidBrush(TokyoNightTheme.TextSecondary))
            using (StringFormat leftSf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(LabelText, Font, labelBrush, new RectangleF(0f, 0f, Width - TokyoNightTheme.Sf(90f), topRowH), leftSf);
            }

            // 上排右側深底圓角數值膠囊徽章
            using (Font badgeFont = TokyoNightTheme.CreateBadgeFont())
            using (StringFormat centerSf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                SizeF textSize = g.MeasureString(DisplayBadgeText, badgeFont);
                float badgeW = Math.Max(TokyoNightTheme.Sf(54f), textSize.Width + TokyoNightTheme.Sf(16f));
                float badgeH = TokyoNightTheme.Sf(24f);
                RectangleF badgeRect = new RectangleF(Width - badgeW - 1f, 1f, badgeW, badgeH);

                using (GraphicsPath bPath = TokyoNightTheme.CreateRoundedRectPath(badgeRect, TokyoNightTheme.Sf(6f)))
                using (SolidBrush bBg = new SolidBrush(TokyoNightTheme.SectionBg))
                using (Pen bPen = new Pen(TokyoNightTheme.LerpColor(TokyoNightTheme.Border, TokyoNightTheme.Blue, _dragT * 0.7f), 1f))
                using (SolidBrush bText = new SolidBrush(TokyoNightTheme.TextPrimary))
                {
                    g.FillPath(bBg, bPath);
                    g.DrawPath(bPen, bPath);
                    g.DrawString(DisplayBadgeText, badgeFont, bText, badgeRect, centerSf);
                }
            }

            // 下排滑桿軌道與滑塊
            float pad = TokyoNightTheme.Sf(8f);
            float trackH = TokyoNightTheme.Sf(5f);
            float trackY = topRowH + (Height - topRowH - trackH) * 0.5f;
            float trackW = Math.Max(10f, Width - pad * 2f);
            RectangleF trackRect = new RectangleF(pad, trackY, trackW, trackH);

            using (GraphicsPath trackPath = TokyoNightTheme.CreateRoundedRectPath(trackRect, trackH * 0.5f))
            using (SolidBrush trackBg = new SolidBrush(TokyoNightTheme.SurfaceActive))
            {
                g.FillPath(trackBg, trackPath);
            }

            float ratio = Maximum > Minimum ? Math.Clamp((_value - Minimum) / (Maximum - Minimum), 0f, 1f) : 0f;
            float thumbX = pad + trackW * ratio;
            float fillW = Math.Max(0f, thumbX - pad);

            if (fillW > 1f)
            {
                RectangleF fillRect = new RectangleF(pad, trackY, fillW, trackH);
                using (GraphicsPath fillPath = TokyoNightTheme.CreateRoundedRectPath(fillRect, trackH * 0.5f))
                using (LinearGradientBrush fillGrad = new LinearGradientBrush(
                    new RectangleF(pad, trackY, trackW, trackH),
                    TokyoNightTheme.Blue,
                    TokyoNightTheme.Purple,
                    0f))
                {
                    g.FillPath(fillGrad, fillPath);
                }
            }

            // 白色滑塊與拖曳柔光
            float baseThumb = TokyoNightTheme.Sf(15f);
            float thumbSize = baseThumb + _dragT * TokyoNightTheme.Sf(2f);
            float thumbCenterY = trackY + trackH * 0.5f;

            if (_hoverT > 0.02f)
            {
                float glowR = thumbSize * 0.5f + TokyoNightTheme.Sf(4f) * _hoverT;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb((int)(55 * _hoverT), TokyoNightTheme.Blue)))
                {
                    g.FillEllipse(glow, thumbX - glowR, thumbCenterY - glowR, glowR * 2f, glowR * 2f);
                }
            }

            using (SolidBrush thumbBrush = new SolidBrush(Color.White))
            using (Pen thumbRing = new Pen(Color.FromArgb(140, TokyoNightTheme.Blue), 1f))
            {
                RectangleF thumbRect = new RectangleF(
                    thumbX - thumbSize * 0.5f,
                    thumbCenterY - thumbSize * 0.5f,
                    thumbSize,
                    thumbSize);
                g.FillEllipse(thumbBrush, thumbRect);
                g.DrawEllipse(thumbRing, thumbRect);
            }
        }
    }

    /// <summary>
    /// 類 Shadcn UI / Linear 實色幾何極簡按鈕，支援彩色圓點徽標、收合純箭頭與點擊光暈。
    /// </summary>
    internal sealed class LinearButton : Control, IAnimatableControl
    {
        private float _hoverT;
        private float _pressT;
        private float _flashT;
        private bool _isHovered;
        private bool _isPressed;

        public LinearButtonVariant Variant { get; set; } = LinearButtonVariant.Secondary;
        public bool IsActive { get; set; }
        public Color? CustomAccent { get; set; }
        public float CornerRadius { get; set; } = 8f;
        public bool IsCollapseIcon { get; set; }
        public Color BackSurfaceColor { get; set; } = TokyoNightTheme.CardBg;
        public Color? LeadingDotColor { get; set; }
        public bool LeadingRainbowDot { get; set; }

        public LinearButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.CardBg;
            ForeColor = TokyoNightTheme.TextPrimary;
            Font = TokyoNightTheme.CreateControlFont(false);
            Cursor = Cursors.Hand;
            Size = new Size(TokyoNightTheme.S(248), TokyoNightTheme.S(38));
        }

        public void TriggerClickFlash()
        {
            _flashT = 1f;
            Invalidate();
        }

        public void StepAnimation(float dt)
        {
            float targetHover = _isHovered ? 1f : 0f;
            float targetPress = _isPressed ? 1f : 0f;

            bool changed = false;
            float nextHover = MoveTowards(_hoverT, targetHover, dt * 10f);
            if (Math.Abs(nextHover - _hoverT) > 0.001f) { _hoverT = nextHover; changed = true; }

            float nextPress = MoveTowards(_pressT, targetPress, dt * 16f);
            if (Math.Abs(nextPress - _pressT) > 0.001f) { _pressT = nextPress; changed = true; }

            if (_flashT > 0f)
            {
                _flashT = Math.Max(0f, _flashT - dt * 3.4f);
                changed = true;
            }

            if (changed)
            {
                Invalidate();
            }
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) return target;
            return current + Math.Sign(target - current) * maxDelta;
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
            _isPressed = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _isPressed = true;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPressed && e.Button == MouseButtons.Left)
            {
                _isPressed = false;
                if (ClientRectangle.Contains(e.Location))
                {
                    TriggerClickFlash();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackSurfaceColor);

            float radius = TokyoNightTheme.Sf(CornerRadius);

            // Header 右上角極簡收合箭頭：平常無框底，Hover 時浮現淡底框
            if (IsCollapseIcon)
            {
                float iconInset = _pressT * 0.6f;
                RectangleF iconRect = new RectangleF(0.5f + iconInset, 0.5f + iconInset, Width - 1.5f - iconInset * 2f, Height - 1.5f - iconInset * 2f);
                if (_hoverT > 0.02f)
                {
                    Color hFill = TokyoNightTheme.LerpColor(BackSurfaceColor, TokyoNightTheme.Surface, _hoverT);
                    Color hBorder = TokyoNightTheme.LerpColor(BackSurfaceColor, TokyoNightTheme.BorderHover, _hoverT);
                    using (GraphicsPath hPath = TokyoNightTheme.CreateRoundedRectPath(iconRect, radius))
                    using (SolidBrush hb = new SolidBrush(hFill))
                    using (Pen hp = new Pen(hBorder, 1f))
                    {
                        g.FillPath(hb, hPath);
                        g.DrawPath(hp, hPath);
                    }
                }

                float cx = iconRect.X + iconRect.Width * 0.5f;
                float cy = iconRect.Y + iconRect.Height * 0.5f + _pressT * 0.3f;
                float arm = TokyoNightTheme.Sf(4.5f);
                Color arrowCol = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.TextPrimary, _hoverT);
                using (Pen arrowPen = new Pen(arrowCol, TokyoNightTheme.Sf(1.8f)))
                {
                    arrowPen.StartCap = LineCap.Round;
                    arrowPen.EndCap = LineCap.Round;
                    arrowPen.LineJoin = LineJoin.Round;
                    PointF[] pts =
                    {
                        new PointF(cx + arm * 0.45f, cy - arm),
                        new PointF(cx - arm * 0.55f, cy),
                        new PointF(cx + arm * 0.45f, cy + arm)
                    };
                    g.DrawLines(arrowPen, pts);
                }
                return;
            }

            Color accent = CustomAccent ?? Variant switch
            {
                LinearButtonVariant.Primary => TokyoNightTheme.Blue,
                LinearButtonVariant.Accent => TokyoNightTheme.Purple,
                LinearButtonVariant.Danger => TokyoNightTheme.Red,
                _ => TokyoNightTheme.Cyan
            };

            Color baseFill;
            Color hoverFill;
            Color baseBorder;
            Color hoverBorder;
            Color textColor;

            if (Variant == LinearButtonVariant.Primary)
            {
                baseFill = TokyoNightTheme.LerpColor(BackSurfaceColor, accent, 0.24f);
                hoverFill = TokyoNightTheme.LerpColor(BackSurfaceColor, accent, 0.38f);
                baseBorder = TokyoNightTheme.LerpColor(TokyoNightTheme.Border, accent, 0.60f);
                hoverBorder = TokyoNightTheme.Cyan;
                textColor = TokyoNightTheme.TextPrimary;
            }
            else if (Variant == LinearButtonVariant.Accent)
            {
                baseFill = IsActive
                    ? TokyoNightTheme.LerpColor(BackSurfaceColor, accent, 0.28f)
                    : TokyoNightTheme.Surface;
                hoverFill = TokyoNightTheme.SurfaceHover;
                baseBorder = IsActive ? accent : TokyoNightTheme.Border;
                hoverBorder = accent;
                textColor = TokyoNightTheme.TextPrimary;
            }
            else if (Variant == LinearButtonVariant.Danger)
            {
                baseFill = TokyoNightTheme.Surface;
                hoverFill = TokyoNightTheme.LerpColor(TokyoNightTheme.Surface, TokyoNightTheme.Red, 0.22f);
                baseBorder = TokyoNightTheme.Border;
                hoverBorder = TokyoNightTheme.Red;
                textColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.Red, _hoverT);
            }
            else
            {
                baseFill = IsActive ? TokyoNightTheme.SurfaceActive : TokyoNightTheme.Surface;
                hoverFill = TokyoNightTheme.SurfaceHover;
                baseBorder = IsActive ? accent : TokyoNightTheme.Border;
                hoverBorder = IsActive ? accent : TokyoNightTheme.BorderHover;
                textColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.TextPrimary, Math.Max(_hoverT, IsActive ? 1f : 0f));
            }

            Color fill = TokyoNightTheme.LerpColor(baseFill, hoverFill, _hoverT);
            Color border = TokyoNightTheme.LerpColor(baseBorder, hoverBorder, _hoverT);

            if (_pressT > 0f)
            {
                fill = TokyoNightTheme.LerpColor(fill, BackSurfaceColor, _pressT * 0.25f);
            }

            if (_flashT > 0f)
            {
                fill = TokyoNightTheme.LerpColor(fill, accent, _flashT * 0.28f);
                border = TokyoNightTheme.LerpColor(border, accent, _flashT * 0.85f);
            }

            float inset = _pressT * 0.8f;
            RectangleF rect = new RectangleF(0.5f + inset, 0.5f + inset, Width - 1.5f - inset * 2f, Height - 1.5f - inset * 2f);

            using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(rect, radius))
            using (Pen borderPen = new Pen(border, 1f))
            {
                if (Variant == LinearButtonVariant.Primary)
                {
                    Color gradEnd = TokyoNightTheme.LerpColor(fill, TokyoNightTheme.Purple, 0.25f + _hoverT * 0.12f);
                    using (LinearGradientBrush gradBrush = new LinearGradientBrush(rect, fill, gradEnd, 15f))
                    {
                        g.FillPath(gradBrush, path);
                    }
                }
                else
                {
                    using (SolidBrush fillBrush = new SolidBrush(fill))
                    {
                        g.FillPath(fillBrush, path);
                    }
                }
                g.DrawPath(borderPen, path);
            }

            if (_flashT > 0.02f)
            {
                using (Pen flashPen = new Pen(Color.FromArgb((int)(_flashT * 120), accent), 1.5f))
                using (GraphicsPath glowPath = TokyoNightTheme.CreateRoundedRectPath(rect, radius))
                {
                    g.DrawPath(flashPen, glowPath);
                }
            }

            // 若有左側彩色圓點／七彩圓點，靠左對齊排版（對齊圖一預設色盤鈕質感）
            bool hasDot = LeadingRainbowDot || LeadingDotColor.HasValue;
            if (hasDot)
            {
                float dotSize = TokyoNightTheme.Sf(14f);
                float dotX = rect.X + TokyoNightTheme.Sf(14f);
                float dotY = rect.Y + (rect.Height - dotSize) * 0.5f + _pressT * 0.4f;
                RectangleF dotRect = new RectangleF(dotX, dotY, dotSize, dotSize);

                if (LeadingRainbowDot)
                {
                    using (LinearGradientBrush rainbow = new LinearGradientBrush(dotRect, TokyoNightTheme.Red, TokyoNightTheme.Cyan, 45f))
                    {
                        ColorBlend cb = new ColorBlend
                        {
                            Colors = new[] { TokyoNightTheme.Red, TokyoNightTheme.Amber, TokyoNightTheme.Green, TokyoNightTheme.Cyan, TokyoNightTheme.Purple },
                            Positions = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }
                        };
                        rainbow.InterpolationColors = cb;
                        g.FillEllipse(rainbow, dotRect);
                    }
                }
                else if (LeadingDotColor.HasValue)
                {
                    using (SolidBrush dotBrush = new SolidBrush(LeadingDotColor.Value))
                    {
                        g.FillEllipse(dotBrush, dotRect);
                    }
                }

                RectangleF textRect = new RectangleF(dotRect.Right + TokyoNightTheme.Sf(10f), rect.Y + _pressT * 0.4f, rect.Right - dotRect.Right - TokyoNightTheme.Sf(18f), rect.Height);
                using (SolidBrush textBrush = new SolidBrush(textColor))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(Text, Font, textBrush, textRect, sf);
                }
            }
            else
            {
                RectangleF textRect = new RectangleF(rect.X, rect.Y + _pressT * 0.4f, rect.Width, rect.Height);
                using (SolidBrush textBrush = new SolidBrush(textColor))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(Text, Font, textBrush, textRect, sf);
                }
            }
        }
    }

    /// <summary>
    /// 致敬圖一的無外框清爽開關列（直接貼合分組卡片底色，右側藍紫漸層膠囊滑塊）。
    /// </summary>
    internal sealed class LinearToggle : Control, IAnimatableControl
    {
        private bool _checked;
        private float _checkT;
        private float _hoverT;
        private bool _isHovered;

        public event EventHandler? CheckedChanged;

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    CheckedChanged?.Invoke(this, EventArgs.Empty);
                    Invalidate();
                }
            }
        }

        public Color ActiveColor { get; set; } = TokyoNightTheme.Blue;
        public Color BackSurfaceColor { get; set; } = TokyoNightTheme.CardBg;

        public LinearToggle()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.CardBg;
            ForeColor = TokyoNightTheme.TextSecondary;
            Font = TokyoNightTheme.CreateControlFont(false);
            Cursor = Cursors.Hand;
            Size = new Size(TokyoNightTheme.S(248), TokyoNightTheme.S(36));
        }

        public void SetCheckedSilent(bool value)
        {
            _checked = value;
            _checkT = value ? 1f : 0f;
            Invalidate();
        }

        public void StepAnimation(float dt)
        {
            float targetCheck = _checked ? 1f : 0f;
            float targetHover = _isHovered ? 1f : 0f;
            bool changed = false;

            if (Math.Abs(_checkT - targetCheck) > 0.001f)
            {
                float step = dt * 8.5f;
                _checkT = Math.Abs(targetCheck - _checkT) <= step
                    ? targetCheck
                    : _checkT + Math.Sign(targetCheck - _checkT) * step;
                changed = true;
            }

            if (Math.Abs(_hoverT - targetHover) > 0.001f)
            {
                float step = dt * 10f;
                _hoverT = Math.Abs(targetHover - _hoverT) <= step
                    ? targetHover
                    : _hoverT + Math.Sign(targetHover - _hoverT) * step;
                changed = true;
            }

            if (changed) Invalidate();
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

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
            {
                Checked = !Checked;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackSurfaceColor);

            float eased = TokyoNightTheme.EaseOutCubic(_checkT);

            // 平常無外框、Hover 時浮現極淡圓角底色
            if (_hoverT > 0.02f)
            {
                Color hoverBg = TokyoNightTheme.LerpColor(BackSurfaceColor, TokyoNightTheme.Surface, _hoverT * 0.75f);
                RectangleF rowRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath rowPath = TokyoNightTheme.CreateRoundedRectPath(rowRect, TokyoNightTheme.Sf(7f)))
                using (SolidBrush rowBrush = new SolidBrush(hoverBg))
                {
                    g.FillPath(rowBrush, rowPath);
                }
            }

            float trackW = TokyoNightTheme.Sf(40f);
            float trackH = TokyoNightTheme.Sf(22f);
            float trackX = Width - trackW - TokyoNightTheme.Sf(4f);
            float trackY = (Height - trackH) * 0.5f;
            RectangleF trackRect = new RectangleF(trackX, trackY, trackW, trackH);

            // 左側標籤文字
            Color labelColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.TextPrimary, Math.Max(eased, _hoverT * 0.7f));
            RectangleF textRect = new RectangleF(TokyoNightTheme.Sf(4f), 0f, trackX - TokyoNightTheme.Sf(10f), Height);
            using (SolidBrush textBrush = new SolidBrush(labelColor))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(Text, Font, textBrush, textRect, sf);
            }

            // 飽滿漸層膠囊軌道
            using (GraphicsPath trackPath = TokyoNightTheme.CreateRoundedRectPath(trackRect, trackH * 0.5f))
            {
                if (eased > 0.02f)
                {
                    Color startCol = TokyoNightTheme.LerpColor(TokyoNightTheme.SurfaceActive, ActiveColor, eased);
                    Color endCol = TokyoNightTheme.LerpColor(TokyoNightTheme.SurfaceActive, TokyoNightTheme.TogglePurple, eased);
                    using (LinearGradientBrush grad = new LinearGradientBrush(trackRect, startCol, endCol, 0f))
                    {
                        g.FillPath(grad, trackPath);
                    }
                }
                else
                {
                    using (SolidBrush offBrush = new SolidBrush(TokyoNightTheme.SurfaceActive))
                    {
                        g.FillPath(offBrush, trackPath);
                    }
                }
            }

            // 白色滑塊（16×16 縮放比例）
            float thumbSize = TokyoNightTheme.Sf(16f);
            float pad = (trackH - thumbSize) * 0.5f;
            float minThumbX = trackX + pad;
            float maxThumbX = trackX + trackW - thumbSize - pad;
            float thumbX = TokyoNightTheme.Lerp(minThumbX, maxThumbX, eased);
            float thumbY = trackY + pad;

            Color thumbColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, Color.White, eased);
            using (SolidBrush thumbBrush = new SolidBrush(thumbColor))
            {
                g.FillEllipse(thumbBrush, thumbX, thumbY, thumbSize, thumbSize);
            }
        }
    }

    /// <summary>
    /// 類 Shadcn UI 圓角數值輸入框：左側獨立 ±N 前綴槽、內建 3px 震動餘裕且絕不裁切邊框或字體。
    /// </summary>
    internal sealed class LinearInputBox : UserControl, IAnimatableControl
    {
        private readonly TextBox _innerBox;
        private float _focusT;
        private float _errorShakeT;
        private float _confirmFlashT;
        private bool _isHovered;

        public event EventHandler? SubmitRequested;

        public string InputText
        {
            get => _innerBox.Text;
            set => _innerBox.Text = value;
        }

        public bool IsInputFocused => _innerBox.Focused;
        public Color BackSurfaceColor { get; set; } = TokyoNightTheme.CardBg;

        public LinearInputBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = TokyoNightTheme.CardBg;
            Size = new Size(TokyoNightTheme.S(168), TokyoNightTheme.S(38));
            Cursor = Cursors.IBeam;

            _innerBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = TokyoNightTheme.CanvasBg,
                ForeColor = TokyoNightTheme.TextPrimary,
                Font = TokyoNightTheme.CreateInputFont(),
                Text = "0",
                TextAlign = HorizontalAlignment.Right
            };

            _innerBox.GotFocus += (_, _) => Invalidate();
            _innerBox.LostFocus += (_, _) => Invalidate();
            _innerBox.MouseEnter += (_, _) => _isHovered = true;
            _innerBox.MouseLeave += (_, _) => _isHovered = false;
            _innerBox.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    SubmitRequested?.Invoke(this, EventArgs.Empty);
                }
            };

            Controls.Add(_innerBox);
            LayoutInnerTextBox();
        }

        public void TriggerErrorShake()
        {
            _errorShakeT = 1f;
            Invalidate();
        }

        public void TriggerConfirmFlash()
        {
            _confirmFlashT = 1f;
            Invalidate();
        }

        public void BlurInput()
        {
            if (_innerBox.Focused)
            {
                Parent?.Focus();
            }
        }

        public void StepAnimation(float dt)
        {
            float targetFocus = _innerBox.Focused ? 1f : 0f;
            bool changed = false;

            if (Math.Abs(_focusT - targetFocus) > 0.001f)
            {
                float step = dt * 10f;
                _focusT = Math.Abs(targetFocus - _focusT) <= step
                    ? targetFocus
                    : _focusT + Math.Sign(targetFocus - _focusT) * step;
                changed = true;
            }

            if (_errorShakeT > 0f)
            {
                _errorShakeT = Math.Max(0f, _errorShakeT - dt * 3.2f);
                changed = true;
            }

            if (_confirmFlashT > 0f)
            {
                _confirmFlashT = Math.Max(0f, _confirmFlashT - dt * 2.8f);
                changed = true;
            }

            if (changed) Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInnerTextBox();
        }

        private void LayoutInnerTextBox()
        {
            if (_innerBox == null) return;
            int slotRight = TokyoNightTheme.S(45);
            int padRight = TokyoNightTheme.S(12);
            int textH = _innerBox.PreferredHeight;
            _innerBox.Location = new Point(slotRight + TokyoNightTheme.S(6), Math.Max(2, (Height - textH) / 2));
            _innerBox.Width = Math.Max(24, Width - slotRight - TokyoNightTheme.S(6) - padRight);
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
            _innerBox.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackSurfaceColor);

            float pad = TokyoNightTheme.Sf(3f);
            float shakeOffset = _errorShakeT > 0f
                ? MathF.Sin(_errorShakeT * MathF.PI * 6f) * (pad * 0.85f) * _errorShakeT
                : 0f;

            RectangleF rect = new RectangleF(pad + shakeOffset, 1f, Width - pad * 2f, Height - 2f);

            Color borderColor = TokyoNightTheme.LerpColor(
                _isHovered ? TokyoNightTheme.BorderHover : TokyoNightTheme.Border,
                TokyoNightTheme.BorderFocus,
                _focusT);

            if (_confirmFlashT > 0f)
            {
                borderColor = TokyoNightTheme.LerpColor(borderColor, TokyoNightTheme.Green, _confirmFlashT);
            }
            if (_errorShakeT > 0f)
            {
                borderColor = TokyoNightTheme.LerpColor(borderColor, TokyoNightTheme.Red, _errorShakeT);
            }

            float slotW = TokyoNightTheme.Sf(42f);
            using (GraphicsPath path = TokyoNightTheme.CreateRoundedRectPath(rect, TokyoNightTheme.Sf(8f)))
            using (SolidBrush bgBrush = new SolidBrush(TokyoNightTheme.CanvasBg))
            using (Pen borderPen = new Pen(borderColor, _focusT > 0.3f || _errorShakeT > 0.1f ? 1.5f : 1f))
            {
                g.FillPath(bgBrush, path);

                g.SetClip(path);
                RectangleF prefixSlot = new RectangleF(rect.X, rect.Y, slotW, rect.Height);
                using (SolidBrush slotBrush = new SolidBrush(TokyoNightTheme.SectionBg))
                using (Pen slotDivider = new Pen(TokyoNightTheme.Border, 1f))
                {
                    g.FillRectangle(slotBrush, prefixSlot);
                    g.DrawLine(slotDivider, prefixSlot.Right, rect.Y, prefixSlot.Right, rect.Bottom);
                }
                g.ResetClip();

                g.DrawPath(borderPen, path);
            }

            Color prefixColor = TokyoNightTheme.LerpColor(TokyoNightTheme.TextSecondary, TokyoNightTheme.Blue, _focusT);
            using (Font prefixFont = TokyoNightTheme.CreateBadgeFont())
            using (SolidBrush prefixBrush = new SolidBrush(prefixColor))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                RectangleF prefixRect = new RectangleF(pad + shakeOffset, 1f, slotW, Height - 2f);
                g.DrawString("±N", prefixFont, prefixBrush, prefixRect, sf);
            }
        }
    }
}
